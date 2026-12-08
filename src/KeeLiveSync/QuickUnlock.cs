using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using KeePass.Forms;
using KeePass.UI;
using KeePassLib;
using KeePassLib.Keys;
using KeePassLib.Serialization;

namespace KeeLiveSync
{
    /// <summary>
    /// Entsperren mit Windows Hello und Öffnen beim Start für verknüpfte Datenbanken.
    /// Fragt KeePass den Hauptschlüssel einer Datenbank ab, für die ein Windows-Hello-Schlüssel gespeichert ist, beantwortet
    /// KeeLiveSync die Abfrage nach einer Windows-Hello-Bestätigung und entsperrt danach alle gesperrten verknüpften
    /// Datenbanken mit gespeichertem Schlüssel; beim ersten Entsperren nach dem Start öffnet es außerdem die Datenbanken mit „Beim
    /// Start von KeePass öffnen“. Lokale, nicht verknüpfte Datenbanken bleiben unberührt.
    /// </summary>
    internal sealed class QuickUnlock
    {
        private const string WinHelloPrefix = "KeePassWinHello_";

        private readonly MainForm _main;
        private readonly SyncEngine _engine;
        private readonly FieldInfo _promptIoc = typeof(KeyPromptForm).GetField("m_ioInfo", BindingFlags.Instance | BindingFlags.NonPublic);
        private readonly FieldInfo _promptKey = typeof(KeyPromptForm).GetField("m_pKey", BindingFlags.Instance | BindingFlags.NonPublic);

        /// <summary>KeeLiveSync öffnet gerade selbst eine Datenbank (eigene Abfragen nicht abfangen)</summary>
        private volatile bool _opening;
        /// <summary>Datenbanken mit „Beim Start öffnen“ wurden in dieser Sitzung noch nicht geöffnet</summary>
        private bool _startPending = true;
        private bool _shown;
        /// <summary>Abgefangene Abfrage, bevor das Hauptfenster sichtbar war (Start von KeePass)</summary>
        private Link _startTrigger;
        private bool _busy;
        /// <summary>Aktives Fenster, als KeePass den Hauptschlüssel abfragte; bestimmt den Bildschirm der Windows-Hello-Abfrage</summary>
        private IntPtr _activeWindow;
        /// <summary>Datenbank, deren Abfrage mit dem gespeicherten Schlüssel beantwortet wurde und die noch nicht offen ist</summary>
        private string _answered;
        /// <summary>Datenbank, die sich mit dem gespeicherten Schlüssel nicht öffnen ließ</summary>
        private string _rejected;

        internal QuickUnlock(MainForm main, SyncEngine engine)
        {
            _main = main;
            _engine = engine;
            if (_promptIoc == null) Log.Warn("KeyPromptForm.m_ioInfo nicht gefunden – Windows Hello und Öffnen beim Start sind aus");
            SetStartDefaults();
            GlobalWindowManager.WindowAdded += OnWindowAdded;
            _main.FileOpened += OnFileOpened;
            _main.FileClosed += OnFileClosed;
            _main.FileSaved += OnFileSaved;
            _main.Shown += (s, e) =>
            {
                _shown = true;
                _main.BeginInvoke(new Action(OnStarted));
            };
        }

        #region Ereignisse

        private void OnWindowAdded(object sender, GwmWindowEventArgs e)
        {
            var form = e.Form as KeyPromptForm;
            if (form == null || _opening || _promptIoc == null) return;
            try
            {
                var ioc = _promptIoc.GetValue(form) as IOConnectionInfo;
                var link = ioc != null ? Links.ByPath(ioc.Path) : null;
                if (link == null || !link.HelloUnlock || !WindowsHello.Available || !WindowsHello.Has(link)) return;
                // geöffnete Datenbank: KeePass lässt sich den Hauptschlüssel bestätigen (z. B. vor dem Exportieren)
                if (Document(link) != null) return;
                // nicht auf dem sicheren Desktop (eigener Thread) und nicht beim Start, bevor das Hauptfenster steht
                if (_shown && _promptKey != null && !_main.InvokeRequired)
                {
                    Answer(form, link);
                    return;
                }
                Log.Debug("Hauptschlüssel-Abfrage für „" + link.Name + "“ übernommen (Windows Hello)");
                _activeWindow = HelloOwner.ActiveWindow;
                CloseForm(form, DialogResult.Cancel);
                _main.BeginInvoke(new Action(() => Triggered(link)));
            }
            catch (Exception ex)
            {
                Log.Error("Hauptschlüssel-Abfrage nicht übernommen", ex);
            }
        }

        private static void CloseForm(Form form, DialogResult result)
        {
            form.Visible = false;
            form.Opacity = 0;
            form.DialogResult = result;
            form.Close();
        }

        /// <summary>
        /// Abfrage von KeePass mit dem gespeicherten Schlüssel beantworten. Sie bleibt bis zur Bestätigung offen: Wer das
        /// Entsperren angestoßen hat (z. B. KeePassFerry für einen Passkey), wartet darauf und hält es nicht für abgebrochen.
        /// Ohne Bestätigung erscheint die Abfrage wie gewohnt. Ausnahme: Wurde das Entsperren aus einem anderen Programm
        /// angestoßen (Browser, Auto-Type) und Windows Hello abgebrochen, gilt das ganze Entsperren als abgebrochen; der
        /// Browser bietet dann z. B. gleich die Passkeys von Windows an. Die übrigen Datenbanken folgen in OnFileOpened.
        /// </summary>
        private void Answer(KeyPromptForm form, Link link)
        {
            if (_busy) return;
            if (_answered != null)
            {
                // der letzte Versuch führte zu keiner geöffneten Datenbank: normale Abfrage
                if (_answered == link.Key) _rejected = link.Key;
                _answered = null;
                ForgetIfAllClosed();
                return;
            }
            CompositeKey key = null;
            bool cancelled = false;
            var window = HelloOwner.ActiveWindow;
            bool otherProgram = HelloOwner.IsOtherProgram(window);
            _busy = true;
            try
            {
                var hello = Links.Ordered.Where(l => l.HelloUnlock && WindowsHello.Has(l) && (l.Key == link.Key || Locked(l) != null ||
                    (_startPending && l.StartOpen == true && !IsOpen(l) && File.Exists(l.CachePath)))).ToList();
                Confirm(hello, window);
                key = WindowsHello.Load(link);
            }
            catch (HelloException ex)
            {
                LogFailure(ex);
                cancelled = ex.Cancelled;
            }
            finally
            {
                _busy = false;
            }
            if (key == null)
            {
                ForgetIfAllClosed();
                if (cancelled && otherProgram)
                {
                    Log.Info("Entsperren aus einem anderen Programm abgebrochen");
                    CloseForm(form, DialogResult.Cancel);
                }
                return;
            }
            _answered = link.Key;
            _promptKey.SetValue(form, key);
            CloseForm(form, DialogResult.OK);
        }

        /// <summary>Windows-Hello-Bestätigung für diese Datenbanken (entfällt, solange der Tresor offen ist)</summary>
        private void Confirm(List<Link> hello, IntPtr active)
        {
            using (var owner = new HelloOwner(_main, active))
                WindowsHello.Unlock(owner, hello.Count == 1
                    ? Text.T("KeeLiveSync: „{0}“ entsperren", "KeeLiveSync: unlock \"{0}\"", hello[0].Name)
                    : Text.Plural(hello.Count, "KeeLiveSync: {0} Datenbank entsperren", "KeeLiveSync: {0} Datenbanken entsperren",
                        "KeeLiveSync: unlock {0} database", "KeeLiveSync: unlock {0} databases"));
        }

        private static void LogFailure(HelloException ex)
        {
            if (ex.Cancelled) Log.Info("Windows Hello abgebrochen");
            else Log.Warn("Windows Hello fehlgeschlagen: " + ex.Message);
        }

        private void Triggered(Link link)
        {
            if (!_shown)
            {
                // Start von KeePass: erst öffnen, wenn das Fenster steht (Windows Hello braucht ein sichtbares Fenster)
                _startTrigger = link;
                return;
            }
            Run(link);
        }

        private void OnStarted()
        {
            if (!_startPending) return;
            // gestartet mit gesperrten Datenbanken (KeePass-Option „Minimiert und gesperrt starten“): erst beim Entsperren
            if (_startTrigger == null && _main.DocumentManager.Documents.Any(d => _main.IsFileLocked(d))) return;
            var trigger = _startTrigger;
            _startTrigger = null;
            Run(trigger);
        }

        private void OnFileOpened(object sender, FileOpenedEventArgs e)
        {
            if (e.Database == null || e.Database.IOConnectionInfo == null) return;
            var db = e.Database;
            var link = Links.ByPath(db.IOConnectionInfo.Path);
            if (link != null)
            {
                if (_rejected == link.Key)
                {
                    // mit der normalen Abfrage geöffnet: AfterOpened speichert den Schlüssel neu
                    Log.Warn("Gespeicherter Windows-Hello-Schlüssel passt nicht mehr, wird ersetzt: " + link.Name);
                    WindowsHello.Remove(link);
                    _rejected = null;
                }
                Action after = () => AfterOpened(link, db);
                if (_busy) _afterRun.Add(after);
                else _main.BeginInvoke(after);
                if (_answered == link.Key)
                {
                    _answered = null;
                    Log.Info("Mit Windows Hello entsperrt: " + link.Name);
                    _main.BeginInvoke(new Action(() => Run(null, link)));
                    return;
                }
            }
            if (_startPending && _shown && !_opening)
            {
                // Datenbank selbst entsperrt (z. B. nach „Minimiert und gesperrt starten“), Öffnen beim Start steht noch aus
                _main.BeginInvoke(new Action(() => { if (_startPending) Run(null); }));
            }
        }

        /// <summary>Nach dem Öffnen fällige Schritte, die bis zum Ende von Run warten</summary>
        private readonly List<Action> _afterRun = new List<Action>();

        /// <summary>Hauptschlüssel geändert und gespeichert: gespeicherten Windows-Hello-Schlüssel erneuern</summary>
        private void OnFileSaved(object sender, FileSavedEventArgs e)
        {
            var db = e.Database;
            if (!e.Success || db == null || !db.IsOpen || db.IOConnectionInfo == null) return;
            var link = Links.ByPath(db.IOConnectionInfo.Path);
            if (link == null || !link.HelloUnlock || !KeyOutdated(link, db)) return;
            _main.BeginInvoke(new Action(() => AfterOpened(link, db)));
        }

        private static bool KeyOutdated(Link link, PwDatabase db)
        {
            return !WindowsHello.Has(link) || Math.Abs((link.HelloKeyChanged.ToUniversalTime() - db.MasterKeyChanged.ToUniversalTime()).TotalSeconds) > 1;
        }

        private void OnFileClosed(object sender, FileClosedEventArgs e)
        {
            var link = e.IOConnectionInfo != null ? Links.ByPath(e.IOConnectionInfo.Path) : null;
            // KeePassWinHello legt beim Sperren und Schließen erneut einen Schlüssel ab; KeeLiveSync übernimmt diese Datenbank
            if (link != null && link.HelloUnlock) RemoveWinHelloKey(e.IOConnectionInfo.Path, link);
            ForgetIfAllClosed();
        }

        /// <summary>Tresor verschließen, wenn keine verknüpfte Datenbank mehr entsperrt ist</summary>
        private void ForgetIfAllClosed()
        {
            bool anyOpen = _main.DocumentManager.Documents.Any(d =>
                d.Database != null && d.Database.IsOpen && d.Database.IOConnectionInfo != null && Links.ByPath(d.Database.IOConnectionInfo.Path) != null);
            if (!anyOpen) WindowsHello.Forget();
        }

        #endregion

        #region Entsperren und Öffnen

        /// <summary>
        /// Eine Windows-Hello-Bestätigung für alle Datenbanken, die jetzt zu öffnen oder zu entsperren sind:
        /// die abgefragte (trigger), beim ersten Mal die mit „Beim Start öffnen“ und alle gesperrten verknüpften Datenbanken
        /// mit gespeichertem Schlüssel. Danach ist die abgefragte aktiv, beim Start die vorderste in der Reihenfolge.
        /// </summary>
        /// <param name="front">bereits entsperrte Datenbank, die danach aktiv sein soll</param>
        private void Run(Link trigger, Link front = null)
        {
            if (_busy) return;
            _busy = true;
            var active = _activeWindow != IntPtr.Zero ? _activeWindow : HelloOwner.ActiveWindow;
            _activeWindow = IntPtr.Zero;
            try
            {
                bool start = _startPending;
                _startPending = false;
                var all = Links.Ordered;
                var targets = new List<Link>();
                Action<Link> add = l =>
                {
                    if (l != null && !targets.Any(t => t.Key == l.Key)) targets.Add(l);
                };
                if (start)
                {
                    foreach (var l in all.Where(l => l.StartOpen == true && !IsOpen(l))) add(l);
                    if (trigger != null) add(trigger);
                }
                else add(trigger);
                foreach (var l in all.Where(l => l.HelloUnlock && Locked(l) != null && WindowsHello.Has(l))) add(l);
                targets.RemoveAll(l => !File.Exists(l.CachePath) && Locked(l) == null);
                if (targets.Count == 0) return;

                var keys = new Dictionary<string, CompositeKey>();
                var hello = targets.Where(l => l.HelloUnlock && WindowsHello.Has(l)).ToList();
                if (hello.Count > 0 && WindowsHello.Available)
                {
                    try
                    {
                        Confirm(hello, active);
                        foreach (var l in hello)
                        {
                            var k = WindowsHello.Load(l);
                            if (k != null) keys[l.Key] = k;
                        }
                    }
                    catch (HelloException ex)
                    {
                        LogFailure(ex);
                        // nur die abgefragte Datenbank mit der normalen Abfrage; die übrigen beim nächsten Entsperren
                        _startPending = start;
                        if (trigger != null) Open(trigger, null);
                        return;
                    }
                }

                foreach (var l in targets)
                {
                    CompositeKey key;
                    keys.TryGetValue(l.Key, out key);
                    bool wanted = l.Key == (trigger != null ? trigger.Key : null) || (start && l.StartOpen == true && Locked(l) == null);
                    // gesperrte Datenbanken ohne gespeicherten Schlüssel bleiben gesperrt, bis man sie selbst entsperrt
                    if (key == null && !wanted) continue;
                    Open(l, key);
                }

                if (start)
                {
                    // Tabs entstehen nicht zuverlässig in der Öffnungsreihenfolge (KeePass verwendet z. B. den leeren Start-Tab)
                    SortTabs(_main, true);
                    return;
                }
                var shown = trigger ?? front;
                var doc = shown != null ? Document(shown) : null;
                if (doc != null && _main.DocumentManager.ActiveDocument != doc) _main.MakeDocumentActive(doc);
            }
            catch (Exception ex)
            {
                Log.Error("Entsperren mit Windows Hello fehlgeschlagen", ex);
            }
            finally
            {
                _busy = false;
                foreach (var a in _afterRun) _main.BeginInvoke(a);
                _afterRun.Clear();
            }
        }

        /// <summary>Datenbank öffnen oder entsperren; ohne Schlüssel oder mit ungültigem Schlüssel über die Abfrage von KeePass</summary>
        private void Open(Link link, CompositeKey key)
        {
            var locked = Locked(link);
            var ioc = locked != null ? locked.LockedIoc.CloneDeep() : IOConnectionInfo.FromPath(link.CachePath);
            _opening = true;
            try
            {
                _main.OpenDatabase(ioc, key, false);
                if (key != null && Document(link) == null)
                {
                    Log.Warn("Gespeicherter Windows-Hello-Schlüssel passt nicht mehr, wird entfernt: " + link.Name);
                    WindowsHello.Remove(link);
                    _main.OpenDatabase(ioc, null, false);
                }
                else if (key != null) Log.Info("Mit Windows Hello entsperrt: " + link.Name);
            }
            finally
            {
                _opening = false;
            }
        }

        private static bool Same(IOConnectionInfo ioc, Link link)
        {
            if (ioc == null || string.IsNullOrEmpty(ioc.Path)) return false;
            try
            {
                return string.Equals(Path.GetFullPath(ioc.Path), Path.GetFullPath(link.CachePath), StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>Entsperrter Tab der Datenbank oder null</summary>
        private PwDocument Document(Link link)
        {
            return _main.DocumentManager.Documents.FirstOrDefault(d => d.Database != null && d.Database.IsOpen && Same(d.Database.IOConnectionInfo, link));
        }

        /// <summary>Gesperrter Tab der Datenbank oder null</summary>
        private PwDocument Locked(Link link)
        {
            return _main.DocumentManager.Documents.FirstOrDefault(d => _main.IsFileLocked(d) && Same(d.LockedIoc, link));
        }

        private bool IsOpen(Link link)
        {
            return Document(link) != null || Locked(link) != null;
        }

        /// <summary>Die Datenbank ist in KeePass geöffnet oder gesperrt (hat einen Tab)</summary>
        internal bool HasTab(Link link)
        {
            return IsOpen(link);
        }

        private static readonly MethodInfo CloseDoc = typeof(MainForm).GetMethod("CloseDocument", BindingFlags.Instance | BindingFlags.NonPublic,
            null, new[] { typeof(PwDocument), typeof(bool), typeof(bool), typeof(bool), typeof(bool) }, null);

        /// <summary>
        /// Tab der Datenbank schließen wie Datei → Schließen (mit Rückfrage bei ungespeicherten Änderungen).
        /// false: der Tab ist noch da, z. B. weil die Rückfrage abgebrochen wurde
        /// </summary>
        internal bool Close(Link link)
        {
            if (CloseDoc == null)
            {
                Log.Warn("Datenbank nicht schließbar: KeePass-Interna nicht gefunden");
                return false;
            }
            var doc = Document(link) ?? Locked(link);
            if (doc != null) CloseDoc.Invoke(_main, new object[] { doc, false, false, false, true });
            return !IsOpen(link);
        }

        #endregion

        #region Schlüssel speichern

        /// <summary>
        /// Nach dem Öffnen: Schlüssel für Windows Hello ablegen oder erneuern (neuer Hauptschlüssel), einen Schlüssel von
        /// KeePassWinHello übernehmen oder einmal fragen, ob die Datenbank künftig mit Windows Hello entsperrt werden soll
        /// </summary>
        private void AfterOpened(Link link, PwDatabase db)
        {
            if (!db.IsOpen || db.MasterKey == null || !WindowsHello.Available) return;
            try
            {
                if (link.HelloUnlock)
                {
                    if (KeyOutdated(link, db))
                        Store(link, db, Text.T("KeeLiveSync: Windows Hello für „{0}“ einrichten", "KeeLiveSync: set up Windows Hello for \"{0}\"", link.Name));
                    RemoveWinHelloKey(db.IOConnectionInfo.Path, link);
                    return;
                }
                if (!link.HelloAsked && Credentials.Exists(WinHelloPrefix + db.IOConnectionInfo.Path))
                {
                    // bisher mit KeePassWinHello entsperrt: ohne Rückfrage übernehmen (nicht, wenn Windows Hello hier ausgeschaltet wurde);
                    // dessen Schlüssel erst löschen, wenn der eigene gespeichert ist
                    if (Enable(link, db)) Log.Info("Windows-Hello-Schlüssel von KeePassWinHello übernommen: " + link.Name);
                    return;
                }
                if (link.HelloAsked) return;
                link.HelloAsked = true;
                Links.Upsert(link);
                var answer = MessageBox.Show(_main,
                    Text.T("„{0}“ künftig mit Windows Hello entsperren? Eine Bestätigung genügt dann für alle Datenbanken, die KeeLiveSync so entsperrt.",
                        "Unlock \"{0}\" with Windows Hello from now on? One confirmation then unlocks every database that KeeLiveSync unlocks this way.", link.Name),
                    "KeeLiveSync", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (answer == DialogResult.Yes) Enable(link, db);
            }
            catch (Exception ex)
            {
                Log.Error("Windows Hello nach dem Öffnen", ex);
            }
        }

        /// <summary>Windows Hello für eine geöffnete Datenbank einschalten (Menü oder Rückfrage)</summary>
        internal bool Enable(Link link, PwDatabase db)
        {
            link.HelloUnlock = true;
            link.HelloAsked = true;
            Links.Upsert(link);
            if (Store(link, db, Text.T("KeeLiveSync: Windows Hello für „{0}“ einrichten", "KeeLiveSync: set up Windows Hello for \"{0}\"", link.Name)))
            {
                RemoveWinHelloKey(db.IOConnectionInfo.Path, link);
                return true;
            }
            link.HelloUnlock = false;
            Links.Upsert(link);
            return false;
        }

        /// <summary>Windows Hello für eine Datenbank ausschalten und ihren Schlüssel löschen</summary>
        internal static void Disable(Link link)
        {
            link.HelloUnlock = false;
            Links.Upsert(link);
            WindowsHello.Remove(link);
            Log.Info("Windows Hello ausgeschaltet: " + link.Name);
        }

        /// <summary>Alle Windows-Hello-Schlüssel von KeeLiveSync löschen</summary>
        internal static void RemoveAll()
        {
            WindowsHello.RemoveAll();
            foreach (var l in Links.All.Where(l => l.HelloUnlock))
            {
                l.HelloUnlock = false;
                Links.Upsert(l);
            }
            Log.Info("Alle Windows-Hello-Schlüssel gelöscht");
        }

        private bool Store(Link link, PwDatabase db, string message)
        {
            try
            {
                // Abfrage über dem aktiven Fenster (z. B. den Optionen), sonst erscheint sie dahinter
                using (var owner = new HelloOwner(Form.ActiveForm ?? _main, HelloOwner.ActiveWindow))
                    WindowsHello.Unlock(owner, message);
                WindowsHello.Store(link, db.MasterKey);
                link.HelloKeyChanged = db.MasterKeyChanged;
                Links.Upsert(link);
                Log.Info("Windows-Hello-Schlüssel gespeichert: " + link.Name);
                return true;
            }
            catch (HelloException ex)
            {
                Log.Info("Windows-Hello-Schlüssel nicht gespeichert (" + link.Name + "): " + ex.Message);
                if (!ex.Cancelled)
                    MessageBox.Show(_main, Text.T("Windows Hello konnte nicht eingerichtet werden: {0}", "Windows Hello could not be set up: {0}", ex.Message),
                        "KeeLiveSync", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
        }

        /// <summary>Schlüssel von KeePassWinHello für diese Datenbank löschen (sonst fragen beide Plugins nach Windows Hello)</summary>
        private static void RemoveWinHelloKey(string path, Link link)
        {
            if (string.IsNullOrEmpty(path)) return;
            if (Credentials.Delete(WinHelloPrefix + path)) Log.Debug("Schlüssel von KeePassWinHello entfernt: " + link.Name);
        }

        #endregion

        #region Start

        private static readonly FieldInfo DocList = typeof(DocumentManagerEx).GetField("m_lDocs", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly MethodInfo RecreateTabs = typeof(MainForm).GetMethod("RecreateUITabs", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly MethodInfo SelectTab = typeof(MainForm).GetMethod("SelectUITab", BindingFlags.Instance | BindingFlags.NonPublic);

        /// <summary>
        /// Tabs der verknüpften Datenbanken in die Reihenfolge der Optionen bringen; Tabs anderer Datenbanken behalten
        /// ihren Platz. Hat sich die Reihenfolge geändert, kommt die vorderste in den Vordergrund. KeePass baut die Tabs
        /// aus seiner Dokumentliste neu auf.
        /// </summary>
        /// <param name="activate">auch ohne geänderte Reihenfolge die vorderste in den Vordergrund (Start von KeePass)</param>
        internal static void SortTabs(MainForm main, bool activate = false)
        {
            var docs = DocList != null ? DocList.GetValue(main.DocumentManager) as List<PwDocument> : null;
            if (docs == null || RecreateTabs == null || SelectTab == null)
            {
                Log.Warn("Tabs nicht sortierbar: KeePass-Interna nicht gefunden");
                return;
            }
            var order = Links.Ordered;
            Func<PwDocument, int> rank = d =>
            {
                var ioc = d.Database != null && d.Database.IsOpen ? d.Database.IOConnectionInfo : d.LockedIoc;
                return order.FindIndex(l => Same(ioc, l));
            };
            var slots = Enumerable.Range(0, docs.Count).Where(i => rank(docs[i]) >= 0).ToList();
            var sorted = slots.Select(i => docs[i]).OrderBy(rank).ToList();
            bool changed = !slots.Select(i => docs[i]).SequenceEqual(sorted);
            if (!changed && !activate) return;
            if (changed)
            {
                for (int n = 0; n < slots.Count; n++) docs[slots[n]] = sorted[n];
                RecreateTabs.Invoke(main, null);
                Log.Debug("Tabs nach der Reihenfolge der Optionen sortiert");
            }
            // die vorderste geöffnete verknüpfte Datenbank mit „Beim Start öffnen“ in den Vordergrund
            var front = sorted.FirstOrDefault(d => d.Database != null && d.Database.IsOpen && order[rank(d)].StartOpen == true);
            if (front != null) main.MakeDocumentActive(front);
            else if (changed) SelectTab.Invoke(main, null);
        }

        /// <summary>
        /// Verknüpfungen ohne Festlegung (vor KeeLiveSync 0.6.0): „Beim Start öffnen“ nur für die Datenbank, die KeePass
        /// als zuletzt verwendete ohnehin öffnet; so bleibt der Start wie bisher
        /// </summary>
        private static void SetStartDefaults()
        {
            var last = KeePass.Program.Config.Application.LastUsedFile;
            var lastLink = last != null ? Links.ByPath(last.Path) : null;
            foreach (var l in Links.All.Where(l => l.StartOpen == null))
            {
                l.StartOpen = lastLink != null && l.Key == lastLink.Key;
                Links.Upsert(l);
            }
        }

        /// <summary>
        /// Beim Beenden: KeePass öffnet beim nächsten Start die zuletzt verwendete Datenbank. Ist das eine verknüpfte,
        /// wird dort die vorderste mit „Beim Start öffnen“ eingetragen, sonst keine; so steht sie im ersten Tab, und
        /// KeePass öffnet keine verknüpfte Datenbank, die nicht geöffnet werden soll. Eine lokale bleibt eingetragen.
        /// </summary>
        internal static void RememberFront()
        {
            var config = KeePass.Program.Config.Application;
            var lastLink = config.LastUsedFile != null ? Links.ByPath(config.LastUsedFile.Path) : null;
            if (lastLink == null) return;
            var front = Links.Ordered.FirstOrDefault(l => l.StartOpen == true && File.Exists(l.CachePath));
            config.LastUsedFile = front != null ? IOConnectionInfo.FromPath(front.CachePath) : new IOConnectionInfo();
        }

        /// <summary>Windows Hello für eine geschlossene Datenbank einschalten: Schlüssel beim nächsten Entsperren speichern</summary>
        internal static void EnableOnNextOpen(Link link)
        {
            link.HelloUnlock = true;
            link.HelloAsked = true;
            Links.Upsert(link);
            Log.Info("Windows Hello eingeschaltet, Schlüssel folgt beim nächsten Entsperren: " + link.Name);
        }

        internal static void SetOpenAtStart(Link link, bool on)
        {
            link.StartOpen = on;
            Links.Upsert(link);
        }

        #endregion
    }
}
