using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using KeePass.Forms;

namespace KeeLiveSync.UI
{
    /// <summary>
    /// Anzeige in der KeePass-Statusleiste: für die aktive Datenbank farbige Wolke + kurzer Text
    /// („Live · synchron“, „Lade hoch …“, „Offline“ …), sonst Logo + „KeeLiveSync“; dazu „Update x.y.z“, wenn eine
    /// neuere Version bereitsteht. Klick (▾) öffnet ein kleines Menü.
    /// </summary>
    internal sealed class StatusBadge
    {
        private readonly MainForm _main;
        private readonly SyncEngine _engine;
        private readonly ToolStripStatusLabel _label;
        private readonly Timer _tick;

        internal event Action OptionsRequested;
        internal event Action<string> SignInRequested;
        internal event Action OpenRequested;
        internal event Action UpdateRequested;

        /// <summary>Letzte Änderungen für das Menü: Text und Aktion (neueste zuerst)</summary>
        internal Func<List<KeyValuePair<string, Action>>> History;

        internal StatusBadge(MainForm main, SyncEngine engine)
        {
            _main = main;
            _engine = engine;
            _label = new ToolStripStatusLabel
            {
                Visible = false,
                ImageAlign = ContentAlignment.MiddleLeft,
                TextImageRelation = TextImageRelation.ImageBeforeText,
                Margin = new Padding(8, 3, 4, 2),
                IsLink = false
            };
            _label.Click += (s, e) => ShowMenu();
            var strip = main.Controls.Find("m_statusMain", true).FirstOrDefault() as StatusStrip;
            if (strip != null)
            {
                strip.Items.Add(_label);
                // Hand als Zeiger: die Anzeige ist anklickbar
                _label.MouseEnter += (s, e) => strip.Cursor = Cursors.Hand;
                _label.MouseLeave += (s, e) => strip.Cursor = Cursors.Default;
            }
            else Log.Warn("Statusleiste von KeePass nicht gefunden");
            engine.StateChanged += Update;
            main.UIStateUpdated += (s, e) => Update();
            _tick = new Timer { Interval = 30000 };
            _tick.Tick += (s, e) => Update();
            _tick.Start();
        }

        private Session Active
        {
            get { return _engine.Find(_main.ActiveDatabase); }
        }

        internal void Update()
        {
            var s = Active;
            var update = Updater.Available;
            int px = Theme.ScaleScreen(16);
            var old = _label.Image;
            if (s == null)
            {
                _label.Image = Theme.Logo(px);
                if (old != null) old.Dispose();
                _label.Text = "KeeLiveSync" + UpdateSuffix(update) + "  ▾";
                _label.ToolTipText = "KeeLiveSync" + UpdateTip(update);
                _label.Visible = true;
                return;
            }
            bool push = _engine.PushConnected(s);
            string text;
            switch (s.State)
            {
                case SyncState.Synced:
                    text = push ? Text.T("Live · synchron", "Live · in sync") : Text.T("Synchron · Live-Verbindung wird aufgebaut", "In sync · connecting live");
                    break;
                case SyncState.Syncing:
                    text = s.StateText;
                    break;
                default:
                    text = s.StateText;
                    break;
            }
            _label.Image = Theme.StatusIcon(px, Theme.StateColor(s.State, push), s.State == SyncState.Offline);
            if (old != null) old.Dispose();
            _label.Text = text + UpdateSuffix(update) + "  ▾";
            _label.ToolTipText = "KeeLiveSync – " + s.Link.Name + "\n" +
                                 Text.T("Zuletzt abgeglichen: {0}", "Last synced: {0}", Text.Ago(s.Link.LastSync)) +
                                 (string.IsNullOrEmpty(s.Link.LastRemoteBy) ? "" : "\n" + Text.T("Zuletzt geändert von: {0}", "Last changed by: {0}", s.Link.LastRemoteBy)) +
                                 (string.IsNullOrEmpty(s.Link.OwnerName) ? "" : "\n" + Text.T("Freigegeben von: {0}", "Shared by: {0}", s.Link.OwnerName)) +
                                 "\n" + (push ? Text.T("Live-Verbindung aktiv", "Live connection active") : Text.T("Keine Live-Verbindung", "No live connection")) +
                                 UpdateTip(update);
            _label.Visible = true;
        }

        private static string UpdateSuffix(UpdateInfo update)
        {
            return update == null ? "" : "  ·  " + Text.T("Update {0}", "Update {0}", update.Version.ToString(3));
        }

        private static string UpdateTip(UpdateInfo update)
        {
            return update == null ? "" : "\n" + Text.T("KeeLiveSync {0} ist verfügbar – zum Aktualisieren klicken",
                "KeeLiveSync {0} is available – click to update", update.Version.ToString(3));
        }

        private void ShowMenu()
        {
            var s = Active;
            var menu = new ContextMenuStrip();
            var update = Updater.Available;
            if (update != null)
            {
                var item = menu.Items.Add(Text.T("Auf Version {0} aktualisieren …", "Update to version {0} …", update.Version.ToString(3)), null, (o, e) =>
                {
                    var h = UpdateRequested;
                    if (h != null) h();
                });
                item.Font = Theme.SemiboldFont(9f);
                string page = update.ReleasePage;
                menu.Items.Add(Text.T("Neuerungen in Version {0}", "What's new in version {0}", update.Version.ToString(3)), null,
                    (o, e) => Process.Start(new ProcessStartInfo(page) { UseShellExecute = true }));
                menu.Items.Add(new ToolStripSeparator());
            }
            if (s != null) AddSessionItems(menu, s);
            menu.Items.Add(Text.T("Aus der Cloud öffnen …", "Open from the cloud …"), null, (o, e) =>
            {
                var h = OpenRequested;
                if (h != null) h();
            });
            menu.Items.Add(Text.T("KeeLiveSync-Optionen …", "KeeLiveSync options …"), null, (o, e) =>
            {
                var h = OptionsRequested;
                if (h != null) h();
            });
            if (update == null)
            {
                var current = Updater.Current;
                menu.Items.Add(Text.T("Neuerungen in Version {0}", "What's new in version {0}", current.ToString(3)), null,
                    (o, e) => Updater.OpenReleaseNotes(current));
            }
            var strip = _label.Owner;
            menu.Show(strip, new Point(_label.Bounds.Left, 0), ToolStripDropDownDirection.AboveRight);
        }

        private void AddSessionItems(ContextMenuStrip menu, Session s)
        {
            if (s.State == SyncState.SignInRequired)
            {
                var item = menu.Items.Add(Text.T("Jetzt bei Microsoft anmelden …", "Sign in to Microsoft now …"), null, (o, e) =>
                {
                    var h = SignInRequested;
                    if (h != null) h(s.Link.AccountId);
                });
                item.Font = Theme.SemiboldFont(9f);
            }
            menu.Items.Add(Text.T("Jetzt abgleichen", "Sync now"), null, (o, e) => _engine.Check(s, "manuell"));
            var history = History != null ? History() : new List<KeyValuePair<string, Action>>();
            var recent = new ToolStripMenuItem(Text.T("Letzte Änderungen", "Recent changes")) { Enabled = history.Count > 0 };
            foreach (var h in history)
            {
                var action = h.Value;
                recent.DropDownItems.Add(h.Key, null, (o, e) => action());
            }
            menu.Items.Add(recent);
            menu.Items.Add(Text.T("Protokoll öffnen", "Open log"), null, (o, e) => OptionsForm.OpenLogFolder());
            menu.Items.Add(new ToolStripSeparator());
        }

    }
}
