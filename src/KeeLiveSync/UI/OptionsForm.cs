using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace KeeLiveSync.UI
{
    /// <summary>Extras → KeeLiveSync-Optionen: Konten, verknüpfte Datenbanken, Hinweise, Protokoll</summary>
    internal sealed class OptionsForm : Form
    {
        private readonly SyncEngine _engine;
        private readonly ListView _accounts;
        private readonly ListView _links;
        private readonly Button _signOut;
        private readonly Button _unlink;
        private readonly CheckBox _notify;
        private readonly CheckBox _autoSave;
        private readonly CheckBox _debug;
        private readonly Label _debugInfo;
        private readonly CheckBox _checkUpdates;
        private readonly Button _checkNow;
        private readonly Label _helloInfo;
        private readonly Button _helloRemove;
        private readonly QuickUnlock _quickUnlock;
        private readonly Label _linkHelp;
        private readonly Button _moveUp;
        private readonly Button _moveDown;

        /// <summary>Gewähltes Update; KeeLiveSync startet das Setup erst nach dem Schließen der Optionen</summary>
        internal UpdateInfo InstallRequested { get; private set; }

        internal static void OpenLogFolder()
        {
            Process.Start(new ProcessStartInfo(Log.Folder) { UseShellExecute = true });
        }

        /// <param name="select">Diese Datenbank auf dem Reiter „Datenbanken“ markieren (null: Reiter „Konten“)</param>
        internal OptionsForm(SyncEngine engine, QuickUnlock quickUnlock, Link select = null)
        {
            _engine = engine;
            _quickUnlock = quickUnlock;
            Text = Text_("KeeLiveSync – Optionen", "KeeLiveSync – Options");
            Icon = Theme.LogoIcon(32);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96F, 96F);
            ClientSize = new Size(760, 572);
            Font = Theme.UiFont(9.75f);
            BackColor = Color.White;

            var logo = new PictureBox { Location = new Point(22, 18), Size = new Size(42, 42), SizeMode = PictureBoxSizeMode.Zoom, Image = Theme.Logo(Theme.ScaleScreen(42)) };
            var title = new Label { AutoSize = true, Location = new Point(76, 16), Font = Theme.SemiboldFont(13f), ForeColor = Theme.Ink, Text = "KeeLiveSync" };
            var subtitle = new Label
            {
                AutoSize = true, Location = new Point(78, 44), ForeColor = Theme.Muted,
                Text = Text_("Live-Synchronisation für KeePass · works with Microsoft OneDrive", "Live synchronization for KeePass · works with Microsoft OneDrive")
            };

            var hAccounts = Section(Text_("Microsoft-Konten", "Microsoft accounts"), 84);
            _accounts = NewList(new Point(22, 112), new Size(460, 92));
            int avatarPx = Theme.ScaleScreen(28);
            _accounts.SmallImageList = new ImageList { ImageSize = new Size(avatarPx, avatarPx), ColorDepth = ColorDepth.Depth32Bit };
            _accounts.Columns.Add(Text_("Konto", "Account"), 440);
            _accounts.SelectedIndexChanged += (s, e) => _signOut.Enabled = _accounts.SelectedItems.Count == 1;
            var addAccount = new Button { Location = new Point(494, 112), Size = new Size(104, 32), Text = Text_("Anmelden …", "Sign in …") };
            Theme.Secondary(addAccount);
            addAccount.Click += async (s, e) =>
            {
                string address;
                using (var pick = new AccountPickForm(Accounts.KnownAddresses(), null))
                {
                    if (pick.ShowDialog(this) != DialogResult.OK) return;
                    address = pick.Address;
                }
                addAccount.Enabled = false;
                try
                {
                    using (var cts = new CancellationTokenSource(TimeSpan.FromMinutes(5))) await Accounts.SignIn(cts.Token, address);
                    if (!IsDisposed) Activate();
                }
                catch (OperationCanceledException)
                {
                    // Anmeldung im Browser nicht abgeschlossen (z. B. Tab geschlossen) – kein Fehler, kein Fenster
                    Log.Info("Anmeldung nicht abgeschlossen (nach 5 Minuten beendet)");
                }
                catch (Exception ex)
                {
                    Log.Error("Anmeldung fehlgeschlagen", ex);
                    Accounts.FinishBrowserFailed();
                    if (!IsDisposed) MessageBox.Show(this, ex.Message, "KeeLiveSync", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                if (IsDisposed) return;
                addAccount.Enabled = true;
                Fill();
            };
            _signOut = new Button { Location = new Point(494, 150), Size = new Size(104, 32), Text = Text_("Abmelden", "Sign out"), Enabled = false };
            Theme.Secondary(_signOut);
            _signOut.Click += (s, e) => SignOut();
            // Knopfbreite nach dem längsten Text (Übersetzungen sind oft länger), Liste rückt entsprechend
            int buttonWidth = Math.Max(104, Math.Max(TextRenderer.MeasureText(addAccount.Text, addAccount.Font).Width,
                TextRenderer.MeasureText(_signOut.Text, _signOut.Font).Width) + 32);
            addAccount.Width = _signOut.Width = buttonWidth;
            addAccount.Left = _signOut.Left = 598 - buttonWidth;
            _accounts.Width = addAccount.Left - 12 - 22;
            _accounts.Columns[0].Width = _accounts.Width - 20;

            var hLinks = Section(Text_("Verknüpfte Datenbanken", "Linked databases"), 222);
            _links = NewList(new Point(22, 250), new Size(576, 130));
            // Reihenfolge der Liste = Reihenfolge der Tabs beim Start
            _links.ShowItemToolTips = true;
            _links.Columns.Add(Text_("Datenbank", "Database"));
            _links.Columns.Add(Text_("Konto", "Account"));
            _links.Columns.Add(Text_("Automatisch entsperren", "Unlock automatically"));
            _links.Columns.Add("Windows Hello");
            _links.Columns.Add(Text_("Abgeglichen", "Synced"), 100);
            _links.SelectedIndexChanged += (s, e) => UpdateLinkButtons();
            // Spalten „Automatisch entsperren“ und „Windows Hello“: Kästchen, ein Klick schaltet um
            _links.OwnerDraw = true;
            _links.DrawColumnHeader += (s, e) => e.DrawDefault = true;
            _links.DrawItem += (s, e) => e.DrawDefault = false;
            _links.DrawSubItem += DrawLinkCell;
            _links.GotFocus += (s, e) => _links.Invalidate();
            _links.LostFocus += (s, e) => _links.Invalidate();
            _links.MouseClick += (s, e) =>
            {
                var hit = _links.HitTest(e.Location);
                var l = hit.Item != null ? hit.Item.Tag as Link : null;
                if (e.Button != MouseButtons.Left || l == null) return;
                int column = hit.Item.SubItems.IndexOf(hit.SubItem);
                if (column == AutoUnlockColumn) ToggleAutoUnlock(l);
                else if (column == HelloColumn && (l.HelloUnlock || WindowsHello.Available)) ChangeHello(l, !l.HelloUnlock);
            };
            // Leertaste: „Automatisch entsperren“ der markierten Datenbank
            _links.KeyDown += (s, e) =>
            {
                if (e.KeyCode != Keys.Space || SelectedLink == null) return;
                e.Handled = true;
                ToggleAutoUnlock(SelectedLink);
            };
            _unlink = new Button { Location = new Point(22, 388), Size = new Size(170, 32), Text = Text_("Verknüpfung lösen …", "Unlink …"), Enabled = false };
            Theme.Secondary(_unlink);
            _unlink.Click += (s, e) => Unlink();
            _moveUp = new Button { Size = new Size(32, 32), Text = "▲", AccessibleName = Text_("Nach oben", "Move up"), Enabled = false };
            Theme.Secondary(_moveUp);
            _moveUp.Click += (s, e) => MoveLink(-1);
            _moveDown = new Button { Size = new Size(32, 32), Text = "▼", AccessibleName = Text_("Nach unten", "Move down"), Enabled = false };
            Theme.Secondary(_moveDown);
            _moveDown.Click += (s, e) => MoveLink(1);
            _moveUp.Font = _moveDown.Font = Theme.UiFont(8f);
            _moveUp.Padding = _moveDown.Padding = Padding.Empty;
            var tips = new ToolTip();
            tips.SetToolTip(_moveUp, _moveUp.AccessibleName);
            tips.SetToolTip(_moveDown, _moveDown.AccessibleName);
            Disposed += (s, e) => tips.Dispose();

            var hNotify = Section(Text_("Abgleich", "Sync"), 436);
            _autoSave = new CheckBox
            {
                AutoSize = true, Location = new Point(24, 464), Checked = Settings.AutoSave,
                Text = Text_("Änderungen sofort speichern und hochladen", "Save and upload changes immediately")
            };
            _autoSave.CheckedChanged += (s, e) => Settings.AutoSave = _autoSave.Checked;
            _notify = new CheckBox
            {
                AutoSize = true, Location = new Point(24, 492), Checked = Settings.NotifyRemoteChanges,
                Text = Text_("Einblenden, wenn Änderungen von anderen übernommen wurden", "Show a notice when changes from others were applied")
            };
            _notify.CheckedChanged += (s, e) => Settings.NotifyRemoteChanges = _notify.Checked;

            var hHello = Section("Windows Hello", 532);
            _helloInfo = new Label { AutoSize = false, Location = new Point(24, 560), Size = new Size(410, 44), ForeColor = Theme.Muted };
            _helloRemove = new Button { Location = new Point(448, 560), Size = new Size(150, 32), Text = Text_("Schlüssel löschen …", "Remove keys …") };
            Theme.Secondary(_helloRemove);
            _helloRemove.Click += (s, e) => RemoveHelloKeys();

            var hUpdates = Section(Text_("Updates", "Updates"), 616);
            _checkUpdates = new CheckBox
            {
                AutoSize = true, Location = new Point(24, 644), Checked = Settings.CheckForUpdates,
                Text = Text_("Automatisch nach neuen Versionen suchen", "Check for new versions automatically")
            };
            _checkUpdates.CheckedChanged += (s, e) =>
            {
                Settings.CheckForUpdates = _checkUpdates.Checked;
                Log.Info("Automatische Update-Suche " + (_checkUpdates.Checked ? "eingeschaltet" : "ausgeschaltet"));
            };
            var updateInfo = new Label
            {
                AutoSize = false, Location = new Point(42, 668), Size = new Size(400, 20), ForeColor = Theme.Muted,
                Text = Text_("Beim Start und einmal täglich.", "At startup and once a day.")
            };
            _checkNow = new Button { Location = new Point(448, 650), Size = new Size(150, 32), Text = Text_("Jetzt suchen", "Check now") };
            Theme.Secondary(_checkNow);
            _checkNow.Click += (s, e) => CheckNow();

            var hDebug = Section(Text_("Fehlersuche", "Troubleshooting"), 700);
            _debug = new CheckBox
            {
                AutoSize = true, Location = new Point(24, 728), Checked = Log.DebugEnabled,
                Text = Text_("Ausführliches Protokoll (schaltet sich nach 24 Stunden selbst ab)", "Detailed log (switches itself off after 24 hours)")
            };
            _debug.CheckedChanged += (s, e) =>
            {
                Settings.DebugUntil = _debug.Checked ? DateTime.UtcNow.AddHours(24) : DateTime.MinValue;
                Log.Info("Ausführliches Protokoll " + (_debug.Checked ? "eingeschaltet" : "ausgeschaltet"));
                UpdateDebugInfo();
            };
            _debugInfo = new Label { AutoSize = false, Location = new Point(42, 752), Size = new Size(400, 20), ForeColor = Theme.Muted };
            var openLog = new Button { Location = new Point(448, 734), Size = new Size(150, 32), Text = Text_("Protokollordner", "Log folder") };
            Theme.Secondary(openLog);
            openLog.Click += (s, e) => OpenLogFolder();

            var footer = new Panel { Location = new Point(0, 518), Size = new Size(760, 54), BackColor = Theme.Surface };
            var version = new Label
            {
                AutoSize = true, Location = new Point(22, 18), ForeColor = Theme.Muted,
                Text = "Version " + Updater.Current.ToString(3)
            };
            var notes = new LinkLabel
            {
                AutoSize = true, Location = new Point(22 + TextRenderer.MeasureText(version.Text, Font).Width + 8, 18),
                Text = Text_("Neuerungen", "What's new"), LinkColor = Theme.Accent, ActiveLinkColor = Theme.AccentLight,
                LinkBehavior = LinkBehavior.HoverUnderline
            };
            notes.LinkClicked += (s, e) => Updater.OpenReleaseNotes(Updater.Current);
            var close = new Button { Location = new Point(630, 10), Size = new Size(108, 34), Text = Text_("Schließen", "Close"), DialogResult = DialogResult.OK };
            Theme.Primary(close);
            footer.Controls.AddRange(new Control[] { version, notes, close });
            AcceptButton = close;
            CancelButton = close;

            // Reiter: Konten · Datenbanken · Einstellungen (Positionen relativ zum Reiter)
            var tabs = new TabControl { Location = new Point(12, 76), Size = new Size(736, 430), Padding = new Point(14, 5) };
            var pAccounts = Page(Text_("Konten", "Accounts"));
            var pLinks = Page(Text_("Datenbanken", "Databases"));
            var pSettings = Page(Text_("Einstellungen", "Settings"));
            tabs.TabPages.AddRange(new[] { pAccounts, pLinks, pSettings });

            hAccounts.Location = new Point(10, 12);
            addAccount.Location = new Point(720 - addAccount.Width, 40);
            _signOut.Location = new Point(720 - _signOut.Width, 78);
            _accounts.Location = new Point(12, 40);
            _accounts.Size = new Size(addAccount.Left - 12 - 12, 344);
            _accounts.Columns[0].Width = _accounts.Width - 24;
            pAccounts.Controls.AddRange(new Control[] { hAccounts, _accounts, addAccount, _signOut });

            hLinks.Location = new Point(10, 12);
            _links.Location = new Point(12, 40);
            _moveUp.Location = new Point(720 - _moveUp.Width, 40);
            _moveDown.Location = new Point(720 - _moveDown.Width, 78);
            _links.Size = new Size(_moveUp.Left - 8 - 12, 170);
            // Kästchen-Spalten so breit wie ihre Überschrift, Datenbank und Konto teilen sich den Rest (ohne Bildlaufleiste)
            foreach (int c in new[] { AutoUnlockColumn, HelloColumn })
                _links.Columns[c].Width = TextRenderer.MeasureText(_links.Columns[c].Text, Font).Width + 12;
            int free = _links.Width - 22 - _links.Columns[AutoUnlockColumn].Width - _links.Columns[HelloColumn].Width - _links.Columns[4].Width;
            _links.Columns[0].Width = free * 11 / 20;
            _links.Columns[1].Width = free - _links.Columns[0].Width;
            _unlink.Location = new Point(12, 218);
            var hLinkHelp = Section(Text_("So wirken die Einstellungen", "How the settings work"), 264);
            hLinkHelp.Left = 10;
            _linkHelp = new Label { AutoSize = false, Location = new Point(12, 292), Size = new Size(708, 104), ForeColor = Theme.Muted };
            pLinks.Controls.AddRange(new Control[] { hLinks, _links, _moveUp, _moveDown, _unlink, hLinkHelp, _linkHelp });

            Place(hNotify, 12); Place(_autoSave, 40); Place(_notify, 68);
            Place(hHello, 108); Place(_helloInfo, 136); Place(_helloRemove, 136);
            Place(hUpdates, 192); Place(_checkUpdates, 220); Place(updateInfo, 244); Place(_checkNow, 226);
            Place(hDebug, 276); Place(_debug, 304); Place(_debugInfo, 328); Place(openLog, 310);
            _helloRemove.Left = _checkNow.Left = openLog.Left = 720 - _checkNow.Width;
            updateInfo.Width = _debugInfo.Width = _checkNow.Left - updateInfo.Left - 8;
            _helloInfo.Width = _helloRemove.Left - _helloInfo.Left - 8;
            pSettings.Controls.AddRange(new Control[]
            {
                hNotify, _autoSave, _notify, hHello, _helloInfo, _helloRemove, hUpdates, _checkUpdates, updateInfo, _checkNow,
                hDebug, _debug, _debugInfo, openLog
            });

            Controls.AddRange(new Control[] { logo, title, subtitle, tabs, footer });
            if (select != null)
            {
                tabs.SelectedTab = pLinks;
                _selectKey = select.Key;
            }
            Fill();
            UpdateDebugInfo();
            UpdateHelloInfo();
        }

        /// <summary>Beim Öffnen zu markierende Datenbank</summary>
        private string _selectKey;

        private Link SelectedLink
        {
            get { return _links.SelectedItems.Count == 1 ? _links.SelectedItems[0].Tag as Link : null; }
        }

        private Session OpenSession(Link l)
        {
            return _engine.Sessions.FirstOrDefault(s => s.Link.Key == l.Key && s.Db.IsOpen);
        }

        private const int AutoUnlockColumn = 2;
        private const int HelloColumn = 3;

        private void ToggleAutoUnlock(Link l)
        {
            QuickUnlock.SetOpenAtStart(l, l.StartOpen != true);
            RefreshLinks();
        }

        /// <summary>Zellen der Datenbankliste; „Automatisch entsperren“ und „Windows Hello“ zeigen ein Kästchen in der Mitte</summary>
        private void DrawLinkCell(object sender, DrawListViewSubItemEventArgs e)
        {
            var l = e.Item.Tag as Link;
            if ((e.ColumnIndex != HelloColumn && e.ColumnIndex != AutoUnlockColumn) || l == null)
            {
                e.DrawDefault = true;
                return;
            }
            bool selected = e.Item.Selected;
            bool focused = selected && _links.Focused;
            Color back = focused ? SystemColors.Highlight : selected ? SystemColors.Control : _links.BackColor;
            using (var b = new SolidBrush(back)) e.Graphics.FillRectangle(b, e.Bounds);
            bool on = e.ColumnIndex == HelloColumn ? l.HelloUnlock : l.StartOpen == true;
            if (e.ColumnIndex == HelloColumn && !on && !WindowsHello.Available)
            {
                TextRenderer.DrawText(e.Graphics, "–", _links.Font, e.Bounds, focused ? SystemColors.HighlightText : _links.ForeColor,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
                return;
            }
            var size = CheckBoxRenderer.GetGlyphSize(e.Graphics, System.Windows.Forms.VisualStyles.CheckBoxState.UncheckedNormal);
            var at = new Point(e.Bounds.Left + (e.Bounds.Width - size.Width) / 2, e.Bounds.Top + (e.Bounds.Height - size.Height) / 2);
            CheckBoxRenderer.DrawCheckBox(e.Graphics, at, on
                ? System.Windows.Forms.VisualStyles.CheckBoxState.CheckedNormal
                : System.Windows.Forms.VisualStyles.CheckBoxState.UncheckedNormal);
        }

        /// <summary>Einschalten bei geöffneter Datenbank sofort, sonst beim nächsten Entsperren mit dem Hauptschlüssel</summary>
        private void ChangeHello(Link l, bool on)
        {
            if (!on) QuickUnlock.Disable(l);
            else
            {
                var s = OpenSession(l);
                if (s == null) QuickUnlock.EnableOnNextOpen(l);
                else if (!_quickUnlock.Enable(l, s.Db)) Log.Info("Windows Hello nicht eingeschaltet: " + l.Name);
            }
            RefreshLinks();
            UpdateHelloInfo();
        }

        private void MoveLink(int delta)
        {
            var l = SelectedLink;
            if (l == null) return;
            Links.Move(l, delta);
            RefreshLinks();
            if (_links.SelectedItems.Count == 1) _links.SelectedItems[0].EnsureVisible();
        }

        private void UpdateLinkButtons()
        {
            int i = _links.SelectedIndices.Count == 1 ? _links.SelectedIndices[0] : -1;
            _unlink.Enabled = i >= 0;
            _moveUp.Enabled = i > 0;
            _moveDown.Enabled = i >= 0 && i < _links.Items.Count - 1;
        }

        private void UpdateLinkHelp()
        {
            _linkHelp.Text = (_links.Items.Count > 1
                    ? Text_("Automatisch entsperren: Angehakte Datenbanken werden beim Start von KeePass und nach dem Sperren gemeinsam entsperrt. Alle anderen bleiben als gesperrter Tab verfügbar, ein Klick auf den Tab entsperrt sie. Die oberste angehakte Datenbank wird immer zuerst entsperrt.",
                        "Unlock automatically: checked databases are unlocked together when KeePass starts and after it was locked. All others remain available as locked tabs; click a tab to unlock it. The top checked database is always unlocked first.")
                    : Text_("Automatisch entsperren: Ist die Datenbank angehakt, wird sie beim Start von KeePass und nach dem Sperren mit entsperrt. Andernfalls bleibt sie als gesperrter Tab verfügbar, ein Klick auf den Tab entsperrt sie.",
                        "Unlock automatically: if checked, the database is unlocked when KeePass starts and after it was locked. Otherwise it remains available as a locked tab; click the tab to unlock it.")) + Environment.NewLine +
                Text_("Windows Hello: Gesicht, Fingerabdruck oder PIN ersetzen die Eingabe des Hauptschlüssels. Eine Bestätigung genügt für alle Datenbanken, die gemeinsam entsperrt werden.",
                    "Windows Hello: face, fingerprint or PIN instead of the master key; one confirmation is enough for all databases that are unlocked together.");
        }

        /// <summary>Liste neu füllen, Markierung behalten</summary>
        private void RefreshLinks()
        {
            var l = SelectedLink;
            _selectKey = l != null ? l.Key : null;
            Fill();
        }

        private void UpdateHelloInfo()
        {
            int n = Links.All.Count(l => l.HelloUnlock && WindowsHello.Has(l));
            string state = !WindowsHello.Available
                ? Text_("Auf diesem Gerät nicht verfügbar.", "Not available on this device.")
                : n == 0 ? Text_("Für keine Datenbank eingeschaltet.", "Not turned on for any database.")
                : KeeLiveSync.Text.Plural(n, "Für {0} Datenbank eingeschaltet.", "Für {0} Datenbanken eingeschaltet.",
                    "Turned on for {0} database.", "Turned on for {0} databases.");
            _helloInfo.Text = state + " " + Text_("Ein- und ausschalten je Datenbank auf dem Reiter „Datenbanken“.",
                "Turn it on or off per database on the Databases tab.");
            _helloRemove.Enabled = n > 0;
        }

        private void RemoveHelloKeys()
        {
            if (MessageBox.Show(this, Text_("Alle gespeicherten Windows-Hello-Schlüssel von KeeLiveSync löschen? Die Datenbanken entsperrst du danach wieder mit dem Hauptschlüssel.",
                        "Remove all Windows Hello keys saved by KeeLiveSync? You then unlock the databases with the master key again."),
                    "KeeLiveSync", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            QuickUnlock.RemoveAll();
            UpdateHelloInfo();
        }

        private async void CheckNow()
        {
            _checkNow.Enabled = false;
            UseWaitCursor = true;
            UpdateInfo info;
            try
            {
                info = await Updater.Check();
            }
            catch (UpdateException ex)
            {
                if (IsDisposed) return;
                UseWaitCursor = false;
                _checkNow.Enabled = true;
                MessageBox.Show(this, ex.Message, "KeeLiveSync", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            catch (Exception ex)
            {
                Log.Error("Update-Suche fehlgeschlagen", ex);
                if (IsDisposed) return;
                UseWaitCursor = false;
                _checkNow.Enabled = true;
                MessageBox.Show(this, Text_("Die Suche nach Updates ist fehlgeschlagen: {0}", "The update check failed: {0}", Log.Describe(ex)),
                    "KeeLiveSync", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (IsDisposed) return;
            UseWaitCursor = false;
            _checkNow.Enabled = true;
            if (info == null)
            {
                MessageBox.Show(this, Text_("KeeLiveSync {0} ist die neueste Version.", "KeeLiveSync {0} is the latest version.", Updater.Installed.ToString(3)),
                    "KeeLiveSync", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (MessageBox.Show(this, Text_("KeeLiveSync {0} ist verfügbar (installiert: {1}). Jetzt aktualisieren?\n\nDas Setup wird geladen und geprüft. Es beendet KeePass nach Rückfrage, ersetzt das Plugin und bietet an, KeePass wieder zu starten.",
                        "KeeLiveSync {0} is available (installed: {1}). Update now?\n\nThe setup is downloaded and verified. It closes KeePass after asking, replaces the plugin and offers to start KeePass again.",
                        info.Version.ToString(3), Updater.Installed.ToString(3)),
                    "KeeLiveSync", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            InstallRequested = info;
            DialogResult = DialogResult.OK;
            Close();
        }

        private static string Text_(string de, string en, params object[] args)
        {
            if (args.Length > 0) return KeeLiveSync.Text.T(de, en, args);
            return KeeLiveSync.Text.T(de, en);
        }

        private static TabPage Page(string text)
        {
            return new TabPage(text) { BackColor = Color.White, UseVisualStyleBackColor = false };
        }

        /// <summary>Auf den Reiter „Einstellungen“ setzen: senkrecht an top, waagerecht wie bisher um 10 px eingerückt</summary>
        private static void Place(Control c, int top)
        {
            c.Location = new Point(c.Left - 10, top);
        }

        private static Label Section(string text, int top)
        {
            return new Label { AutoSize = true, Location = new Point(20, top), Font = Theme.SemiboldFont(10.5f), ForeColor = Theme.Accent, Text = text };
        }

        private static ListView NewList(Point location, Size size)
        {
            return new ListView
            {
                Location = location, Size = size, View = View.Details, FullRowSelect = true, HideSelection = false,
                MultiSelect = false, HeaderStyle = ColumnHeaderStyle.Nonclickable, BorderStyle = BorderStyle.FixedSingle
            };
        }

        private void UpdateDebugInfo()
        {
            _debugInfo.Text = Log.DebugEnabled
                ? Text_("aktiv bis {0}", "active until {0}", KeeLiveSync.Text.DateAndTime(Settings.DebugUntil.ToLocalTime()))
                : Text_("Fehler und wichtige Ereignisse werden immer protokolliert.", "Errors and important events are always logged.");
        }

        private void Fill()
        {
            _accounts.Items.Clear();
            _accounts.SmallImageList.Images.Clear();
            foreach (var a in Accounts.All)
            {
                _accounts.SmallImageList.Images.Add(a.Id, Theme.Avatar(a.Initials, _accounts.SmallImageList.ImageSize.Width));
                _accounts.Items.Add(new ListViewItem(a.Name + "  ·  " + a.Display + (a.DriveType == "business" ? "  ·  Business" : ""), a.Id) { Tag = a });
            }
            _links.Items.Clear();
            foreach (var l in Links.Ordered)
            {
                var acc = Accounts.Find(l.AccountId);
                var lvi = new ListViewItem(l.Name) { Tag = l };
                lvi.SubItems.Add(acc != null ? acc.Display : Text_("(abgemeldet)", "(signed out)"));
                lvi.ToolTipText = l.Name + Environment.NewLine + lvi.SubItems[1].Text;
                lvi.SubItems.Add(l.StartOpen == true ? Text_("an", "On") : Text_("aus", "Off"));
                lvi.SubItems.Add(l.HelloUnlock ? Text_("an", "On") : WindowsHello.Available ? Text_("aus", "Off") : "–");
                lvi.SubItems.Add(l.LocalDirty ? Text_("Upload ausstehend", "Upload pending") : KeeLiveSync.Text.Ago(l.LastSync));
                _links.Items.Add(lvi);
                if (l.Key == _selectKey) lvi.Selected = true;
            }
            _selectKey = null;
            UpdateLinkHelp();
            _signOut.Enabled = false;
            UpdateLinkButtons();
        }

        private void SignOut()
        {
            var a = _accounts.SelectedItems.Count == 1 ? _accounts.SelectedItems[0].Tag as Account : null;
            if (a == null) return;
            if (MessageBox.Show(this, Text_("„{0}“ abmelden? Verknüpfte Datenbanken dieses Kontos werden erst wieder abgeglichen, wenn du dich erneut anmeldest.",
                        "Sign out \"{0}\"? Linked databases of this account will sync again after you sign in again.", a.Email),
                    "KeeLiveSync", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            Accounts.Remove(a.Id);
            Fill();
        }

        private void Unlink()
        {
            var l = _links.SelectedItems.Count == 1 ? _links.SelectedItems[0].Tag as Link : null;
            if (l == null) return;
            bool open = _quickUnlock.HasTab(l);
            string warn = l.LocalDirty
                ? Text_("\n\nAchtung: Die lokale Kopie enthält Änderungen, die noch nicht hochgeladen sind. Sie bleibt als Datei erhalten.",
                    "\n\nNote: the local copy contains changes that have not been uploaded yet. It is kept as a file.")
                : "";
            string question = open
                ? Text_("„{0}“ ist geöffnet. Datenbank schließen und Verknüpfung lösen? Die Datei in OneDrive bleibt unverändert.",
                    "\"{0}\" is open. Close the database and unlink it? The file in OneDrive stays unchanged.", l.Name)
                : Text_("Verknüpfung zu „{0}“ lösen? Die Datei in OneDrive bleibt unverändert.",
                    "Unlink \"{0}\"? The file in OneDrive stays unchanged.", l.Name);
            if (MessageBox.Show(this, question + warn, "KeeLiveSync", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            if (open)
            {
                if (!_quickUnlock.Close(l))
                {
                    Log.Info("Verknüpfung nicht gelöst, Datenbank blieb geöffnet: " + l.Name);
                    return;
                }
                // Stand nach dem Schließen (beim Schließen gespeichert: Upload kann noch ausstehen)
                l = Links.All.FirstOrDefault(x => x.Key == l.Key) ?? l;
            }
            Links.Remove(l);
            if (!l.LocalDirty)
            {
                try
                {
                    Directory.Delete(Path.GetDirectoryName(l.CachePath), true);
                }
                catch (Exception ex)
                {
                    Log.Warn("Cache-Ordner nicht gelöscht: " + Log.Describe(ex));
                }
            }
            Log.Info("Verknüpfung gelöst: " + l.Name);
            Fill();
        }
    }
}
