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
    /// Entsperren mit Windows Hello und gemeinsames Öffnen der verknüpften Datenbanken.
    /// Beim Start von KeePass bekommt jede verknüpfte Datenbank einen Tab; die mit Haken in den Optionen („Automatisch
    /// entsperren“, Link.StartOpen) öffnet KeeLiveSync, die übrigen bleiben gesperrt, bis man ihren Tab anklickt. Entsperrt man
    /// nach dem Sperren eine Datenbank, folgen alle gesperrten mit Haken: zuerst die mit Windows-Hello-Schlüssel nach einer
    /// Bestätigung, danach die übrigen über die Abfrage des Hauptschlüssels. Lokale, nicht verknüpfte Datenbanken bleiben
    /// unberührt.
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
        private bool _shown;
        /// <summary>Abgefangene Abfrage, bevor das Hauptfenster sichtbar war (Start von KeePass)</summary>
        private Link _startTrigger;
        /// <summary>Datenbank, deren Abfrage beim Start von KeePass abgebrochen wurde; nicht gleich noch einmal fragen</summary>
        private string _startCancelled;
        private bool _busy;
        /// <summary>Aktives Fenster, als KeePass den Hauptschlüssel abfragte; bestimmt den Bildschirm der Windows-Hello-Abfrage</summary>
        private IntPtr _activeWindow;
        /// <summary>Datenbank, deren Abfrage mit dem gespeicherten Schlüssel beantwortet wurde und die noch nicht offen ist</summary>
        private string _answered;
        /// <summary>Datenbank, die sich mit dem gespeicherten Schlüssel nicht öffnen ließ</summary>
        private string _rejected;
        /// <summary>Datenbank, für die Windows Hello zuletzt nicht bestätigt wurde; danach erscheint die normale Abfrage</summary>
        private string _declined;
        /// <summary>Datenbank, deren Tab beim Sperren aktiv war, wenn AfterLocking einen anderen aktiviert hat (_lockedFront)</summary>
        private Link _lockedTab;
        private string _lockedFront;
        private bool _lockPending;
        /// <summary>KeePass führt gerade Auto-Type aus</summary>
        private readonly FieldInfo _autoTyping = typeof(MainForm).GetField("m_bIsAutoTyping", BindingFlags.Instance | BindingFlags.NonPublic);

        internal QuickUnlock(MainForm main, SyncEngine engine)
        {
            _main = main;
            _engine = engine;
            if (_promptIoc == null) Log.Warn("KeyPromptForm.m_ioInfo nicht gefunden – Windows Hello ist aus");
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
                if (link == null || !UsesHello(link))
                {
                    WatchCancel(form, ioc);
                    return;
                }
                // geöffnete Datenbank: KeePass lässt sich den Hauptschlüssel bestätigen (z. B. vor dem Exportieren)
                if (Document(link) != null) return;
                // nicht auf dem sicheren Desktop (eigener Thread) und nicht beim Start, bevor das Hauptfenster steht
                if (_shown && _promptKey != null && !_main.InvokeRequired)
                {
                    if (!Answer(form, link)) WatchCancel(form, ioc);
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

        /// <summary>Abfrage von KeePass beobachten: Bricht man sie ab, kommt die nächste Datenbank an die Reihe</summary>
        private void WatchCancel(KeyPromptForm form, IOConnectionInfo ioc)
        {
            if (ioc == null) return;
            form.FormClosed += (s, e) =>
            {
                if (form.DialogResult != DialogResult.Cancel || form.HasClosedWithExit) return;
                // sicherer Desktop: Abfrage läuft in einem eigenen Thread
                if (_main.InvokeRequired) _main.BeginInvoke(new Action(() => AfterCancelled(ioc)));
                else AfterCancelled(ioc);
            };
        }

        /// <summary>
        /// Abfrage abgebrochen: mit den übrigen gesperrten Datenbanken mit Haken weitermachen, wenn KeePass entsperrt werden
        /// sollte, also noch keine offen ist. UnlockStatus gilt schon, bevor KeePass das Entsperren als beendet ansieht.
        /// </summary>
        private void AfterCancelled(IOConnectionInfo ioc)
        {
            try
            {
                var link = Links.ByPath(ioc.Path);
                if (!_shown)
                {
                    _startCancelled = link != null ? link.Key : null;
                    return;
                }
                bool declined = link != null && _declined == link.Key;
                _declined = null;
                var docs = _main.DocumentManager.Documents;
                if (_busy || _opening || docs.Any(d => d.Database != null && d.Database.IsOpen) ||
                    !docs.Any(d => _main.IsFileLocked(d) && string.Equals(d.LockedIoc.Path, ioc.Path, StringComparison.OrdinalIgnoreCase))) return;
                string skip = link != null ? link.Key : null;
                if (IsAnyDue(skip, declined)) RunRest(null, declined, skip);
            }
            catch (Exception ex)
            {
                Log.Error("Nach abgebrochener Abfrage", ex);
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
        /// <returns>false: die Abfrage von KeePass erscheint</returns>
        private bool Answer(KeyPromptForm form, Link link)
        {
            if (_busy) return false;
            if (_answered != null)
            {
                // der letzte Versuch führte zu keiner geöffneten Datenbank: normale Abfrage
                if (_answered == link.Key) _rejected = link.Key;
                _answered = null;
                ForgetIfAllClosed();
                return false;
            }
            _declined = null;
            CompositeKey key = null;
            bool cancelled = false;
            var window = HelloOwner.ActiveWindow;
            bool otherProgram = HelloOwner.IsOtherProgram(window);
            _busy = true;
            try
            {
                Confirm(Links.Ordered.Where(l => UsesHello(l) && (l.Key == link.Key || IsDue(l))).ToList(), window);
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
                _declined = link.Key;
                ForgetIfAllClosed();
                if (!cancelled || !otherProgram) return false;
                Log.Info("Entsperren aus einem anderen Programm abgebrochen");
                CloseForm(form, DialogResult.Cancel);
                return true;
            }
            _answered = link.Key;
            _promptKey.SetValue(form, key);
            CloseForm(form, DialogResult.OK);
            return true;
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
            // gestartet mit gesperrten Datenbanken (KeePass-Option „Minimiert und gesperrt starten“): erst beim Entsperren öffnen
            bool startLocked = _startTrigger == null && _main.DocumentManager.Documents.Any(d => _main.IsFileLocked(d));
            var trigger = _startTrigger;
            _startTrigger = null;
            try
            {
                AddLockedTabs();
                if (!startLocked) Run(trigger, skip: _startCancelled);
                // Tabs entstehen nicht zuverlässig in der Öffnungsreihenfolge (KeePass verwendet z. B. den leeren Start-Tab)
                SortTabs(_main, !startLocked);
            }
            catch (Exception ex)
            {
                Log.Error("Öffnen beim Start von KeePass", ex);
            }
        }

        /// <summary>Gesperrten Tab für jede verknüpfte Datenbank ohne Tab anlegen, wie KeePass mit „Minimiert und gesperrt starten“</summary>
        private void AddLockedTabs()
        {
            var missing = Links.Ordered.Where(l => !IsOpen(l) && File.Exists(l.CachePath)).ToList();
            if (missing.Count == 0) return;
            foreach (var l in missing) _main.DocumentManager.CreateNewDocument(false).LockedIoc = IOConnectionInfo.FromPath(l.CachePath);
            _main.UpdateUI(true, null, true, null, true, null, false);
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
                if (_answered == link.Key)
                {
                    _answered = null;
                    Log.Info("Mit Windows Hello entsperrt: " + link.Name);
                }
            }
            // selbst einen anderen Tab entsperrt: dort bleiben
            if (!_opening && (link == null || link.Key != _lockedFront)) _lockedTab = null;
            bool declined = link != null && _declined == link.Key;
            _declined = null;
            bool rest = _shown && !_opening && !_busy && IsAnyDue(link != null ? link.Key : null, declined);
            if (link != null)
            {
                Action after = () => AfterOpened(link, db);
                if (_busy || rest) _afterRun.Add(after);
                else _main.BeginInvoke(after);
            }
            if (rest) RunRest(db, declined);
        }

        /// <summary>
        /// Übrige Datenbanken öffnen, sobald KeePass mit der ersten fertig ist; UnlockStatus gilt ab sofort. Hat Auto-Type
        /// das Entsperren angestoßen, erst nach dem Tippen, sonst landet der Text in einer Abfrage.
        /// </summary>
        /// <param name="first">gerade geöffnete Datenbank, sie bleibt im Vordergrund; null: ihre Abfrage wurde abgebrochen</param>
        /// <param name="declined">Windows Hello wurde dafür nicht bestätigt: nicht gleich noch einmal fragen</param>
        /// <param name="skip">abgebrochene Datenbank, nicht gleich noch einmal fragen</param>
        private void RunRest(PwDatabase first, bool declined, string skip = null)
        {
            UnlockStatus.Begin();
            Action run = () =>
            {
                if (!_main.IsDisposed && (first == null || first.IsOpen)) Run(null, first, declined, skip, true);
                else
                {
                    UnlockStatus.End();
                    FlushAfterRun();
                }
            };
            try
            {
                _main.BeginInvoke(new Action(() =>
                {
                    if (!IsAutoTyping)
                    {
                        run();
                        return;
                    }
                    EventHandler idle = null;
                    idle = (s, e) =>
                    {
                        if (IsAutoTyping) return;
                        Application.Idle -= idle;
                        run();
                    };
                    Application.Idle += idle;
                }));
            }
            catch (InvalidOperationException)
            {
                // KeePass wird gerade beendet
                UnlockStatus.End();
            }
        }

        private bool IsAutoTyping
        {
            get { return _autoTyping != null && (bool)_autoTyping.GetValue(_main); }
        }

        /// <summary>Nach dem Öffnen fällige Schritte, die bis zum Ende von Run warten</summary>
        private readonly List<Action> _afterRun = new List<Action>();

        private void FlushAfterRun()
        {
            foreach (var a in _afterRun) _main.BeginInvoke(a);
            _afterRun.Clear();
        }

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
            if ((e.Flags & FileEventFlags.Locking) == 0 || _lockPending) return;
            // KeePass markiert die Tabs erst nach diesem Ereignis als gesperrt
            _lockPending = true;
            _main.BeginInvoke(new Action(AfterLocking));
        }

        /// <summary>
        /// KeePass fragt beim Entsperren zuerst nach dem aktiven Tab. Nach dem Sperren deshalb die oberste Datenbank mit Haken
        /// „Automatisch entsperren“ aktivieren; nach dem Entsperren ist wieder der vorherige Tab aktiv, wenn er offen ist.
        /// War eine lokale Datenbank aktiv, bleibt sie es.
        /// </summary>
        private void AfterLocking()
        {
            _lockPending = false;
            _lockedTab = null;
            _lockedFront = null;
            try
            {
                var active = _main.DocumentManager.ActiveDocument;
                if (active == null || !_main.IsFileLocked(active)) return;
                var tab = Links.ByPath(active.LockedIoc.Path);
                var front = Links.Ordered.FirstOrDefault(IsDue);
                if (tab == null || front == null || tab.Key == front.Key) return;
                _main.MakeDocumentActive(Locked(front));
                _lockedTab = tab;
                _lockedFront = front.Key;
            }
            catch (Exception ex)
            {
                Log.Error("Tab nach dem Sperren nicht gewechselt", ex);
            }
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

        /// <summary>Gesperrt und mit Haken „Automatisch entsperren“</summary>
        private bool IsDue(Link l)
        {
            return l.StartOpen == true && Locked(l) != null && File.Exists(l.CachePath);
        }

        /// <param name="except">diese Datenbank zählt nicht</param>
        /// <param name="declined">Windows Hello nicht bestätigt: Datenbanken mit Windows Hello zählen nicht</param>
        private bool IsAnyDue(string except, bool declined)
        {
            return Links.Ordered.Any(l => l.Key != except && IsDue(l) && !(declined && UsesHello(l)));
        }

        private static bool UsesHello(Link l)
        {
            return l.HelloUnlock && WindowsHello.Available && WindowsHello.Has(l);
        }

        /// <summary>
        /// Die abgefragte Datenbank (trigger) und alle gesperrten mit Haken öffnen: zuerst die mit Windows-Hello-Schlüssel
        /// nach einer gemeinsamen Bestätigung, danach die übrigen über die Abfrage von KeePass. Ohne Bestätigung bleiben
        /// die mit Windows Hello gesperrt, die abgefragte öffnet KeePass dann über die normale Abfrage.
        /// </summary>
        /// <param name="first">bereits geöffnete Datenbank, die danach aktiv sein soll</param>
        /// <param name="declined">Windows Hello nicht abfragen</param>
        /// <param name="skip">gerade abgebrochene Datenbank, bleibt gesperrt</param>
        /// <param name="announced">UnlockStatus.Begin ist schon aufgerufen; Run beendet es</param>
        private void Run(Link trigger, PwDatabase first = null, bool declined = false, string skip = null, bool announced = false)
        {
            Action done = () =>
            {
                if (!announced) return;
                announced = false;
                UnlockStatus.End();
            };
            if (_busy)
            {
                done();
                return;
            }
            _busy = true;
            var active = _activeWindow != IntPtr.Zero ? _activeWindow : HelloOwner.ActiveWindow;
            _activeWindow = IntPtr.Zero;
            try
            {
                Func<Link, bool> isTrigger = l => trigger != null && l.Key == trigger.Key;
                var targets = Links.Ordered.Where(l => isTrigger(l) || (l.Key != skip && IsDue(l))).ToList();
                if (targets.Count == 0) return;

                var keys = new Dictionary<string, CompositeKey>();
                var hello = targets.Where(UsesHello).ToList();
                if (hello.Count > 0 && !declined)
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
                        declined = true;
                    }
                }
                if (declined) targets.RemoveAll(l => !isTrigger(l) && hello.Contains(l));

                if (!announced) UnlockStatus.Begin();
                announced = true;
                foreach (var l in targets.Where(l => keys.ContainsKey(l.Key))) Open(l, keys[l.Key]);
                // die abgefragte zuerst; nach einer abgebrochenen Abfrage folgt die nächste
                var ask = targets.Where(l => !keys.ContainsKey(l.Key)).OrderBy(l => isTrigger(l) ? 0 : 1).ToList();
                foreach (var l in ask)
                {
                    Open(l, null);
                    // in der Abfrage „Beenden“ gewählt oder KeePass von außen beendet
                    if (_main.IsDisposed) return;
                }
                done();

                if (trigger != null && trigger.Key != _lockedFront) _lockedTab = null;
                var before = _lockedTab != null ? Document(_lockedTab) : null;
                _lockedTab = null;
                var doc = before ?? (trigger != null ? Document(trigger)
                    : first != null && first.IsOpen ? _main.DocumentManager.FindDocument(first) : null)
                    ?? targets.Select(Document).FirstOrDefault(d => d != null);
                if (doc != null && _main.DocumentManager.ActiveDocument != doc) _main.MakeDocumentActive(doc);
            }
            catch (Exception ex)
            {
                Log.Error("Öffnen der verknüpften Datenbanken fehlgeschlagen", ex);
            }
            finally
            {
                done();
                _busy = false;
                FlushAfterRun();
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
            // die vorderste geöffnete verknüpfte Datenbank mit Haken „Automatisch entsperren“ in den Vordergrund
            var front = sorted.FirstOrDefault(d => d.Database != null && d.Database.IsOpen && order[rank(d)].StartOpen == true);
            if (front != null) main.MakeDocumentActive(front);
            else if (changed) SelectTab.Invoke(main, null);
        }

        /// <summary>
        /// Verknüpfungen ohne Festlegung (vor KeeLiveSync 0.6.0): automatisch entsperren nur die Datenbank, die KeePass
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
        /// wird dort die vorderste mit Haken „Automatisch entsperren“ eingetragen, sonst keine; so steht sie im ersten Tab, und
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

        /// <summary>Haken „Automatisch entsperren“: beim Start von KeePass und nach dem Sperren</summary>
        internal static void SetOpenAtStart(Link link, bool on)
        {
            link.StartOpen = on;
            Links.Upsert(link);
        }

        #endregion
    }
}
