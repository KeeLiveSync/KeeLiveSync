using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace KeeLiveSync.UI
{
    /// <summary>
    /// „Aus der Cloud öffnen“: Konto wählen bzw. anmelden, dann eine .kdbx im eigenen OneDrive suchen
    /// oder einen Freigabelink einfügen (Datei eines anderen Kontos).
    /// </summary>
    internal sealed class OpenForm : Form
    {
        private readonly SyncEngine _engine;
        private Account _account;
        private DriveItem _selected;
        private readonly Stack<DriveItem> _path = new Stack<DriveItem>();
        /// <summary>Oberste sichtbare Zeile je Ordner (Ordner-ID, "" = Stammordner), für die Rückkehr mit „Zurück“</summary>
        private readonly Dictionary<string, string> _topByFolder = new Dictionary<string, string>();
        private string _selectAfterLoad;
        private CancellationTokenSource _signInCancel;
        private int _loadToken;

        private readonly Panel _accountBar;
        private readonly PictureBox _avatar;
        private readonly Label _accountName;
        private readonly Label _accountMail;
        private readonly Button _signIn;
        private readonly LinkLabel _switchAccount;
        private readonly Label _tabBrowse;
        private readonly Label _tabLink;
        private readonly Panel _tabLine;
        private readonly Panel _browsePage;
        private readonly Panel _linkPage;
        private readonly Button _up;
        private readonly Button _refresh;
        private readonly Label _crumb;
        private readonly ListView _list;
        private readonly Label _empty;
        private readonly TextBox _linkBox;
        private readonly Button _linkCheck;
        private readonly Panel _linkChip;
        private readonly Label _linkChipText;
        private readonly System.Windows.Forms.Timer _linkPasteTimer;
        private readonly Panel _linkCard;
        /// <summary>Datenbanken im Ordner eines Freigabelinks (bleibt im Reiter „Freigabelink“)</summary>
        private readonly Panel _linkListFrame;
        private readonly Button _linkRefresh;
        /// <summary>Fehlermeldung im Reiter „Freigabelink“ unter dem Link – die Statuszeile ist für längere Texte zu klein</summary>
        private readonly Label _linkError;
        /// <summary>„Als Gast bei … anmelden“ unter der Meldung zu einem Organisations-Link</summary>
        private readonly Button _linkGuest;
        /// <summary>Organisation (Mandanten-ID, Kurzname) für <see cref="_linkGuest"/></summary>
        private Tuple<string, string> _guestTenant;
        private readonly ListView _linkList;
        private readonly Label _linkEmpty;
        /// <summary>Ordner, auf den der geprüfte Freigabelink zeigt (für F5)</summary>
        private DriveItem _linkFolder;
        /// <summary>Statuszeile des gerade nicht sichtbaren Reiters (jeder Reiter hat seine eigene Meldung)</summary>
        private string _otherStatus = "";
        private Color _otherStatusColor = Theme.Muted;
        private bool _onBrowse = true;
        private readonly Label _linkCardTitle;
        private readonly Label _linkCardInfo;
        private readonly ProgressBar _busy;
        private readonly Label _status;
        private readonly Button _open;
        private readonly Button _cancel;

        internal Link ResultLink { get; private set; }

        internal OpenForm(SyncEngine engine)
        {
            _engine = engine;
            Text = "KeeLiveSync";
            Icon = Theme.LogoIcon(32);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96F, 96F);
            ClientSize = new Size(660, 580);
            Font = Theme.UiFont(9.75f);
            BackColor = Color.White;
            KeyPreview = true;

            // Kopf
            var header = new Panel { Location = new Point(0, 0), Size = new Size(660, 78), BackColor = Color.White };
            var logo = new PictureBox { Location = new Point(22, 18), Size = new Size(42, 42), SizeMode = PictureBoxSizeMode.Zoom, Image = Theme.Logo(Theme.ScaleScreen(42)) };
            var title = new Label
            {
                AutoSize = true, Location = new Point(76, 16), Font = Theme.SemiboldFont(13f), ForeColor = Theme.Ink,
                Text = Text_("Datenbank aus der Cloud öffnen", "Open database from the cloud")
            };
            var subtitle = new Label
            {
                AutoSize = false, Location = new Point(78, 44), Size = new Size(560, 22), ForeColor = Theme.Muted, AutoEllipsis = true,
                Text = Text_("Öffnet sofort aus dem Zwischenspeicher und hält die Datei live mit OneDrive abgeglichen.",
                    "Opens instantly from the local cache and keeps the file in sync with OneDrive live.")
            };
            header.Controls.AddRange(new Control[] { logo, title, subtitle });
            _busy = new ProgressBar { Location = new Point(0, 78), Size = new Size(660, 3), Style = ProgressBarStyle.Marquee, Visible = false };

            // Konto
            _accountBar = new Panel { Location = new Point(0, 81), Size = new Size(660, 62), BackColor = Theme.Surface };
            _accountBar.Paint += (s, e) =>
            {
                using (var p = new Pen(Theme.Line)) e.Graphics.DrawLine(p, 0, _accountBar.Height - 1, _accountBar.Width, _accountBar.Height - 1);
            };
            _avatar = new PictureBox { Location = new Point(22, 13), Size = new Size(36, 36), SizeMode = PictureBoxSizeMode.Zoom };
            _accountName = new Label { AutoSize = true, Location = new Point(68, 12), Font = Theme.SemiboldFont(10f), ForeColor = Theme.Ink };
            _accountMail = new Label { AutoSize = true, Location = new Point(68, 32), ForeColor = Theme.Muted };
            _switchAccount = new LinkLabel
            {
                AutoSize = true, Location = new Point(520, 22), LinkColor = Theme.Accent, ActiveLinkColor = Theme.AccentLight,
                LinkBehavior = LinkBehavior.HoverUnderline, Text = Text_("Konto wechseln", "Switch account")
            };
            _switchAccount.LinkClicked += (s, e) => ShowAccountMenu();
            _signIn = new Button { Location = new Point(22, 13), Size = new Size(230, 36), Text = Text_("Mit Microsoft anmelden", "Sign in with Microsoft") };
            Theme.Primary(_signIn);
            _signIn.Click += async (s, e) => await SignIn();
            _accountBar.Controls.AddRange(new Control[] { _avatar, _accountName, _accountMail, _switchAccount, _signIn });

            // Reiter
            _tabBrowse = NewTab(Text_("Mein OneDrive", "My OneDrive"), 22);
            _tabLink = NewTab(Text_("Freigabelink", "Sharing link"), 22 + _tabBrowse.PreferredWidth + 28);
            _tabLine = new Panel { BackColor = Theme.Accent, Size = new Size(10, 3) };
            _tabBrowse.Click += (s, e) => ShowPage(true);
            _tabLink.Click += (s, e) => ShowPage(false);

            // Seite: Durchsuchen
            _browsePage = new Panel { Location = new Point(0, 190), Size = new Size(660, 318) };
            _up = new Button { Location = new Point(22, 4), Size = new Size(30, 28), Image = Theme.UpIcon(Theme.ScaleScreen(18)) };
            Theme.Secondary(_up);
            _up.Click += (s, e) => GoUp();
            var tips = new ToolTip();
            tips.SetToolTip(_up, Text_("Übergeordneter Ordner", "Parent folder"));
            _refresh = new Button { Location = new Point(608, 4), Size = new Size(30, 28), Image = Theme.RefreshIcon(Theme.ScaleScreen(18)) };
            Theme.Secondary(_refresh);
            _refresh.Click += (s, e) => RefreshFolder();
            tips.SetToolTip(_refresh, Text_("Aktualisieren (F5)", "Refresh (F5)"));
            _crumb = new Label { AutoSize = false, Location = new Point(60, 4), Size = new Size(540, 28), TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.Muted, AutoEllipsis = true };
            var listFrame = new Panel { Location = new Point(22, 40), Size = new Size(616, 272), BackColor = Theme.Line, Padding = new Padding(1) };
            _list = new ListView
            {
                Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HideSelection = false, MultiSelect = false,
                BorderStyle = BorderStyle.None, HeaderStyle = ColumnHeaderStyle.Nonclickable
            };
            int iconPx = Theme.ScaleScreen(24);
            var images = new ImageList { ImageSize = new Size(iconPx, iconPx), ColorDepth = ColorDepth.Depth32Bit };
            images.Images.Add("folder", Theme.FolderIcon(iconPx));
            images.Images.Add("kdbx", Theme.KdbxIcon(iconPx));
            _list.SmallImageList = images;
            _list.Columns.Add(Text_("Name", "Name"), 330);
            _list.Columns.Add(Text_("Geändert", "Modified"), 170);
            _list.Columns.Add(Text_("Größe", "Size"), 90, HorizontalAlignment.Right);
            _list.SelectedIndexChanged += (s, e) => OnListSelection();
            _list.ItemActivate += (s, e) => OnListActivate();
            listFrame.Controls.Add(_list);
            _empty = new Label
            {
                AutoSize = false, Location = new Point(23, 120), Size = new Size(614, 60), TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = Theme.Muted, BackColor = Color.White, Visible = false,
                Text = NoDatabasesText
            };
            _browsePage.Controls.AddRange(new Control[] { _empty, _up, _refresh, _crumb, listFrame });
            _empty.BringToFront();

            // Seite: Freigabelink
            _linkPage = new Panel { Location = new Point(0, 190), Size = new Size(660, 318), Visible = false };
            var linkHint = new Label
            {
                AutoSize = false, Location = new Point(22, 6), Size = new Size(616, 40), ForeColor = Theme.Muted,
                Text = Text_("Für eine Datenbank, die dir jemand freigegeben hat: Link aus OneDrive („Teilen“ → „Link kopieren“) hier einfügen.",
                    "For a database someone shared with you: paste the link from OneDrive (\"Share\" → \"Copy link\") here.")
            };
            _linkBox = new TextBox { Location = new Point(22, 52), Size = new Size(462, 30), Font = Theme.UiFont(10.5f) };
            _linkBox.HandleCreated += (s, e) => SetCueBanner(_linkBox, Text_("https://1drv.ms/… hier einfügen", "Paste https://1drv.ms/… here"));
            // eingefügter Link: kurz warten, dann selbst prüfen
            _linkPasteTimer = new System.Windows.Forms.Timer { Interval = 400 };
            _linkPasteTimer.Tick += async (s, e) =>
            {
                _linkPasteTimer.Stop();
                await CheckLink();
            };
            _linkBox.TextChanged += (s, e) =>
            {
                _linkPasteTimer.Stop();
                if (_linkBox.Text.Trim().StartsWith("http", StringComparison.OrdinalIgnoreCase) && _linkBox.Text.Trim().Length > 20) _linkPasteTimer.Start();
            };
            // geprüfter Link kompakt als „Chip“ statt der langen Adresse
            _linkChip = new Panel { Location = new Point(22, 51), Size = new Size(462, 32), BackColor = Theme.Surface, Visible = false };
            _linkChip.Paint += (s, e) =>
            {
                using (var p = new Pen(Theme.Line)) e.Graphics.DrawRectangle(p, 0, 0, _linkChip.Width - 1, _linkChip.Height - 1);
            };
            var chipIcon = new Label { AutoSize = false, Location = new Point(8, 5), Size = new Size(22, 22), Text = "🔗", Font = new Font("Segoe UI Emoji", 10f), TextAlign = ContentAlignment.MiddleCenter, BackColor = Color.Transparent };
            _linkChipText = new Label { AutoSize = false, Location = new Point(34, 7), Size = new Size(418, 20), AutoEllipsis = true, ForeColor = Theme.Ink, BackColor = Color.Transparent };
            _linkChip.Controls.AddRange(new Control[] { chipIcon, _linkChipText });
            _linkCheck = new Button { Location = new Point(492, 50), Size = new Size(108, 32), Text = Text_("Prüfen", "Check") };
            Theme.Secondary(_linkCheck);
            // wie im Reiter „Mein OneDrive“: geprüften Link bzw. dessen Ordner neu laden
            _linkRefresh = new Button { Location = new Point(608, 52), Size = new Size(30, 28), Image = Theme.RefreshIcon(Theme.ScaleScreen(18)), Visible = false };
            Theme.Secondary(_linkRefresh);
            _linkRefresh.Click += async (s, e) => await RefreshLink();
            tips.SetToolTip(_linkRefresh, Text_("Aktualisieren (F5)", "Refresh (F5)"));
            _linkCheck.Click += async (s, e) =>
            {
                if (_linkChip.Visible) EditLink();
                else await CheckLink();
            };
            _linkBox.KeyDown += async (s, e) =>
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                await CheckLink();
            };
            _linkCard = new Panel { Location = new Point(22, 100), Size = new Size(616, 76), BackColor = Theme.AccentSoft, Visible = false };
            var cardIcon = new PictureBox { Location = new Point(16, 18), Size = new Size(40, 40), SizeMode = PictureBoxSizeMode.Zoom, Image = Theme.KdbxIcon(Theme.ScaleScreen(40)) };
            _linkCardTitle = new Label { AutoSize = true, Location = new Point(68, 16), Font = Theme.SemiboldFont(10.5f), ForeColor = Theme.Ink };
            _linkCardInfo = new Label { AutoSize = false, Location = new Point(68, 40), Size = new Size(536, 22), ForeColor = Theme.Muted, AutoEllipsis = true };
            _linkCard.Controls.AddRange(new Control[] { cardIcon, _linkCardTitle, _linkCardInfo });
            _linkListFrame = new Panel { Location = new Point(22, 96), Size = new Size(616, 216), BackColor = Theme.Line, Padding = new Padding(1), Visible = false };
            _linkList = new ListView
            {
                Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HideSelection = false, MultiSelect = false,
                BorderStyle = BorderStyle.None, HeaderStyle = ColumnHeaderStyle.Nonclickable, SmallImageList = images
            };
            _linkList.Columns.Add(Text_("Name", "Name"), 330);
            _linkList.Columns.Add(Text_("Geändert", "Modified"), 170);
            _linkList.Columns.Add(Text_("Größe", "Size"), 90, HorizontalAlignment.Right);
            _linkList.SelectedIndexChanged += (s, e) => SetSelected(_linkList.SelectedItems.Count == 1 ? _linkList.SelectedItems[0].Tag as DriveItem : null);
            _linkList.ItemActivate += async (s, e) => await OpenSelected();
            _linkListFrame.Controls.Add(_linkList);
            _linkEmpty = new Label
            {
                AutoSize = false, Location = new Point(23, 150), Size = new Size(614, 60), TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = Theme.Muted, BackColor = Color.White, Visible = false
            };
            _linkError = new Label { AutoSize = false, Location = new Point(22, 96), Size = new Size(616, 80), ForeColor = Theme.Bad, Visible = false };
            _linkGuest = new Button { Location = new Point(22, 178), Size = new Size(300, 34), Visible = false };
            Theme.Primary(_linkGuest);
            _linkGuest.Click += async (s, e) => await SignInGuest();
            _linkPage.Controls.AddRange(new Control[] { linkHint, _linkChip, _linkBox, _linkCheck, _linkRefresh, _linkError, _linkGuest, _linkCard, _linkEmpty, _linkListFrame });
            _linkEmpty.BringToFront();

            // Fuß
            var footer = new Panel { Location = new Point(0, 516), Size = new Size(660, 64), BackColor = Theme.Surface };
            footer.Paint += (s, e) =>
            {
                using (var p = new Pen(Theme.Line)) e.Graphics.DrawLine(p, 0, 0, footer.Width, 0);
            };
            _status = new Label { AutoSize = false, Location = new Point(22, 14), Size = new Size(370, 36), TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.Muted, AutoEllipsis = true };
            _open = new Button { Location = new Point(530, 14), Size = new Size(108, 36), Text = Text_("Öffnen", "Open"), Enabled = false };
            Theme.Primary(_open);
            _open.BackColor = Color.FromArgb(180, 205, 203);
            _open.Click += async (s, e) => await OpenSelected();
            _cancel = new Button { Location = new Point(412, 14), Size = new Size(108, 36), Text = Text_("Abbrechen", "Cancel") };
            Theme.Secondary(_cancel);
            _cancel.Click += (s, e) =>
            {
                if (_signInCancel != null) _signInCancel.Cancel();
                else Close();
            };
            footer.Controls.AddRange(new Control[] { _status, _open, _cancel });

            Controls.AddRange(new Control[] { header, _busy, _accountBar, _tabBrowse, _tabLink, _tabLine, _browsePage, _linkPage, footer });
            AcceptButton = _open;
            KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape) _cancel.PerformClick();
                if (e.KeyCode == Keys.Back && _browsePage.Visible && !_linkBox.Focused) GoUp();
                if (e.KeyCode == Keys.F5 && _browsePage.Visible) RefreshFolder();
                if (e.KeyCode == Keys.F5 && _linkPage.Visible && _linkChip.Visible) _ = RefreshLink();
            };
        }

        private static string Text_(string de, string en, params object[] args)
        {
            if (args.Length > 0) return KeeLiveSync.Text.T(de, en, args);
            return KeeLiveSync.Text.T(de, en);
        }

        private Label NewTab(string text, int left)
        {
            return new Label
            {
                AutoSize = true, Location = new Point(left, 156), Text = text, Font = Theme.SemiboldFont(10f),
                ForeColor = Theme.Muted, Cursor = Cursors.Hand
            };
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            var last = KeePass.Program.Config.CustomConfig.GetString("KeeLiveSync.LastAccount", "");
            _account = Accounts.Find(last) ?? Accounts.All.FirstOrDefault();
            ShowPage(true);
            UpdateAccount();
        }

        private void ShowPage(bool browse)
        {
            if (_onBrowse != browse)
            {
                _onBrowse = browse;
                string text = _status.Text;
                Color color = _status.ForeColor;
                _status.Text = _otherStatus;
                _status.ForeColor = _otherStatusColor;
                _otherStatus = text;
                _otherStatusColor = color;
            }
            _browsePage.Visible = browse;
            _linkPage.Visible = !browse;
            _tabBrowse.ForeColor = browse ? Theme.Accent : Theme.Muted;
            _tabLink.ForeColor = browse ? Theme.Muted : Theme.Accent;
            var active = browse ? _tabBrowse : _tabLink;
            _tabLine.Location = new Point(active.Left, active.Bottom + 4);
            _tabLine.Width = active.Width;
            SetSelected(null);
            if (!browse && _linkListFrame.Visible && _linkList.SelectedItems.Count == 1) SetSelected(_linkList.SelectedItems[0].Tag as DriveItem);
            if (!browse) _linkBox.Focus();
        }

        private void SetBusy(bool busy, string text)
        {
            _busy.Visible = busy;
            _linkError.Visible = false;
            _linkGuest.Visible = false;
            _status.ForeColor = Theme.Muted;
            _status.Text = text ?? "";
            UseWaitCursor = busy && _signInCancel == null;
        }

        private void ShowError(string text)
        {
            _busy.Visible = false;
            UseWaitCursor = false;
            if (!_onBrowse)
            {
                _linkError.ForeColor = Theme.Bad;
                _linkError.Text = text;
                _linkError.Visible = true;
                _linkError.BringToFront();
                _status.Text = "";
                return;
            }
            _status.ForeColor = Theme.Bad;
            _status.Text = text;
        }

        private void SetSelected(DriveItem item)
        {
            _selected = item != null && item.IsKdbx ? item : null;
            _open.Enabled = _selected != null;
        }

        // ---------- Konto ----------

        private void UpdateAccount()
        {
            bool has = _account != null;
            _signIn.Visible = !has;
            _avatar.Visible = _accountName.Visible = _accountMail.Visible = _switchAccount.Visible = has;
            _tabBrowse.Enabled = _tabLink.Enabled = has;
            _browsePage.Enabled = _linkPage.Enabled = has;
            if (!has)
            {
                _list.Items.Clear();
                _crumb.Text = "";
                SetBusy(false, Text_("Melde dich an, um deine Datenbanken zu sehen.", "Sign in to see your databases."));
                return;
            }
            _avatar.Image = Theme.Avatar(_account.Initials, Theme.ScaleScreen(36));
            _accountName.Text = _account.Name;
            _accountMail.Text = _account.IsGuest ? _account.Display : _account.Email + (_account.DriveType == "business" ? "  ·  OneDrive for Business" : "");
            _switchAccount.Left = _accountBar.ClientSize.Width - _switchAccount.Width - Theme.Scale(this, 22);
            KeePass.Program.Config.CustomConfig.SetString("KeeLiveSync.LastAccount", _account.Id);
            _path.Clear();
            if (string.IsNullOrEmpty(_account.DriveId))
            {
                _list.Items.Clear();
                _crumb.Text = "";
                _up.Enabled = _refresh.Enabled = false;
                _empty.Text = _account.IsGuest
                    ? Text_("Als Gast bei {0} gibt es kein eigenes OneDrive. Freigegebene Datenbanken öffnest du über den Reiter „Freigabelink“.",
                        "As a guest at {0} there is no OneDrive of your own. Open shared databases in the \"Sharing link\" tab.", _account.TenantName)
                    : Text_("„{0}“ hat kein eigenes OneDrive. Eine freigegebene Datenbank öffnest du über den Reiter „Freigabelink“. Hast du dich nur als Administrator zur Zustimmung angemeldet, melde dich mit dem gewünschten Konto an.",
                    "\"{0}\" has no OneDrive of its own. Open a shared database in the \"Sharing link\" tab. If you only signed in as an administrator to give consent, sign in with the account you want to use.", _account.Email);
                _empty.Visible = true;
                SetBusy(false, "");
                return;
            }
            _refresh.Enabled = true;
            LoadFolder(null);
        }

        private static string NoDatabasesText
        {
            get { return Text_("Keine KeePass-Datenbanken (.kdbx) in diesem Ordner.", "No KeePass databases (.kdbx) in this folder."); }
        }

        private void ShowAccountMenu()
        {
            var menu = new ContextMenuStrip { Font = Font, ShowImageMargin = true };
            foreach (var a in Accounts.All)
            {
                var acc = a;
                var item = new ToolStripMenuItem(a.Name + "  <" + a.Display + ">", Theme.Avatar(a.Initials, Theme.ScaleScreen(20)));
                // aktuelles Konto fett (ein Häkchen wäre neben dem Avatar nicht sichtbar)
                if (_account != null && a.Id == _account.Id) item.Font = new Font(Font, FontStyle.Bold);
                item.Click += (s, e) =>
                {
                    _account = acc;
                    UpdateAccount();
                };
                menu.Items.Add(item);
            }
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(Text_("Weiteres Konto anmelden …", "Sign in another account …"), null, async (s, e) => await SignIn());
            var signOut = new ToolStripMenuItem(Text_("Konto abmelden", "Sign out account")) { Enabled = Accounts.All.Count > 0 };
            foreach (var a in Accounts.All)
            {
                var acc = a;
                signOut.DropDownItems.Add(a.Display, Theme.Avatar(a.Initials, Theme.ScaleScreen(20)), (s, e) => SignOutAccount(acc));
            }
            menu.Items.Add(signOut);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(Text_("Für die ganze Organisation freigeben (Administrator) …", "Approve for the whole organization (administrator) …"), null,
                (s, e) => Accounts.OpenAdminConsent());
            menu.Show(_switchAccount, new Point(0, _switchAccount.Height));
        }

        /// <summary>Konto nach Rückfrage abmelden (Anmeldung und Token werden gelöscht; verknüpfte Datenbanken bleiben lokal erhalten)</summary>
        private void SignOutAccount(Account acc)
        {
            if (MessageBox.Show(this, Text_("„{0}“ abmelden? Verknüpfte Datenbanken dieses Kontos werden erst wieder abgeglichen, wenn du dich erneut anmeldest.",
                        "Sign out \"{0}\"? Linked databases of this account will sync again after you sign in again.", acc.Email),
                    "KeeLiveSync", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            Log.Info("Konto abgemeldet: " + acc.Email);
            Accounts.Remove(acc.Id);
            if (_account == null || _account.Id == acc.Id)
            {
                _account = Accounts.All.FirstOrDefault();
                UpdateAccount();
            }
        }

        /// <summary>Konto wählen (auf dem PC bekannte Konten oder eigene Eingabe), dann gezielt dieses Konto anmelden</summary>
        private async Task SignIn()
        {
            string last = KeePass.Program.Config.CustomConfig.GetString("KeeLiveSync.LastAddress", "");
            string address;
            using (var pick = new AccountPickForm(Accounts.KnownAddresses(), last))
            {
                if (pick.ShowDialog(this) != DialogResult.OK) return;
                address = pick.Address;
            }
            KeePass.Program.Config.CustomConfig.SetString("KeeLiveSync.LastAddress", address);
            // zuerst still prüfen: angemeldet ohne Eingabe, oder Microsoft meldet sofort die fehlende Freigabe für die Organisation –
            // dann gleich die Freigabe-Seite statt Microsofts Seite „Administratorgenehmigung erforderlich“
            await SignInAs(address, silent: true);
        }

        /// <summary>
        /// Anmeldung mit vorgegebenem Konto (Microsoft bekommt die Adresse als login_hint). Kommt ein anderes
        /// Konto zurück, wird es nicht gespeichert. Ein Administrator ohne eigenes OneDrive hat sich über Microsofts Link
        /// „… mit Administratorkonto anmelden“ angemeldet: Dann unsichtbar prüfen (prompt=none), ob das gewünschte Konto jetzt
        /// durchkommt – die Freigabe-Seite öffnet sich nur, wenn Microsoft meldet, dass die Freigabe für die Organisation fehlt.
        /// Sonst einmal mit erzwungener Kennworteingabe für das gewünschte Konto.
        /// </summary>
        /// <param name="admin">Administrator, der sich zuvor statt des gewünschten Kontos angemeldet hat (für die stille Prüfung)</param>
        private async Task SignInAs(string address, bool afterApproval = false, bool forceLogin = false, string admin = null, bool silent = false, int attempt = 0)
        {
            silent = silent || admin != null;
            string approveAs = null, nextAdmin = null;
            bool approve = false, retry = false, interactive = false, again = false;
            _signInCancel = new CancellationTokenSource();
            SetBusy(true, afterApproval || silent
                ? Text_("Anmeldung als „{0}“ läuft …", "Signing in as \"{0}\" …", address)
                : forceLogin
                    ? Text_("Im Browser war ein anderes Konto angemeldet – bitte als „{0}“ anmelden …", "Another account was signed in in the browser – please sign in as \"{0}\" …", address)
                    : Text_("Anmeldung als „{0}“ im Browser läuft … (Abbrechen beendet das Warten)", "Signing in as \"{0}\" in your browser … (Cancel stops waiting)", address));
            _signIn.Enabled = false;
            try
            {
                _account = await Accounts.SignIn(_signInCancel.Token, address, forceLogin, silent);
                Activate();
                SetBusy(false, "");
                UpdateAccount();
            }
            catch (OperationCanceledException)
            {
                SetBusy(false, Text_("Anmeldung abgebrochen.", "Sign-in cancelled."));
                Accounts.FinishBrowser(false, Text_("Anmeldung abgebrochen.", "Sign-in cancelled."));
            }
            catch (WrongAccountException ex)
            {
                Activate();
                if (!ex.HasDrive && !afterApproval && !silent)
                {
                    Log.Info("Administrator „" + ex.Email + "“ statt „" + address + "“ zurückgegeben – stille Prüfung der Freigabe");
                    nextAdmin = ex.Email;
                }
                else if (!forceLogin) retry = true;
                else
                {
                    ShowError(Text_("Angemeldet wurde „{0}“ statt „{1}“.", "Signed in as \"{0}\" instead of \"{1}\".", ex.Email, address));
                    // Browserseite nur mit der gewünschten Adresse, nicht mit Daten aus der Ausnahme
                    Accounts.FinishBrowser(false, Text_("Bitte melde dich mit „{0}“ an.", "Please sign in with \"{0}\".", address));
                }
            }
            catch (Exception ex)
            {
                string m = ex.Message ?? "";
                // „Zur Anwendung zurückkehren“ auf Microsofts Seite „Administratorgenehmigung erforderlich“ bzw. consent_required
                // bei der stillen Prüfung (AADSTS65001/65004/90094)
                bool consentMissing = m.IndexOf("consent", StringComparison.OrdinalIgnoreCase) >= 0 || m.Contains("AADSTS65001") || m.Contains("AADSTS90094");
                if (consentMissing && afterApproval && silent && attempt < 10)
                {
                    // Freigabe gerade erteilt: Microsoft braucht oft ein paar Sekunden, bis sie überall gilt
                    Log.Info("Freigabe noch nicht wirksam, neuer Versuch in 3 s");
                    again = true;
                }
                else if (consentMissing && afterApproval)
                {
                    // Freigabe erteilt, deckt die angeforderten Berechtigungen aber nicht ab – nicht auf Microsofts Seite
                    // „Administratorgenehmigung erforderlich“ weiterleiten, sondern klar melden
                    Log.Warn("Freigabe erteilt, aber weiterhin keine Zustimmung: " + m);
                    string notYet = Text_("Die Freigabe wurde erteilt, gilt aber noch nicht für KeeLiveSync. Bitte in einigen Minuten erneut anmelden.",
                        "The approval was granted but does not apply to KeeLiveSync yet. Please sign in again in a few minutes.");
                    ShowError(notYet);
                    Accounts.FinishBrowser(false, notYet);
                }
                else if (consentMissing)
                {
                    Log.Info("Freigabe für die Organisation fehlt: " + m);
                    approve = true;
                    approveAs = admin;
                }
                else if (silent)
                {
                    // stille Prüfung braucht eine Eingabe (z. B. Kennwort) – normal im Browser weiter
                    Log.Info("Stille Anmeldung nicht möglich, weiter im Browser: " + m);
                    interactive = true;
                }
                else
                {
                    Log.Error("Anmeldung fehlgeschlagen", ex);
                    ShowError(Text_("Anmeldung fehlgeschlagen: ", "Sign-in failed: ") + m);
                    Accounts.FinishBrowserFailed();
                }
            }
            finally
            {
                _signInCancel = null;
                _signIn.Enabled = true;
            }
            if (nextAdmin != null) await SignInAs(address, false, false, nextAdmin);
            else if (approve)
            {
                // nach der Freigabe still anmelden: nur die stille Anmeldung hält sich sicher an login_hint – die normale nimmt
                // die gerade aktive Browser-Anmeldung des Administrators
                if (await Approve(approveAs)) await SignInAs(address, true, silent: true);
            }
            else if (again)
            {
                await Task.Delay(3000);
                await SignInAs(address, true, silent: true, attempt: attempt + 1);
            }
            else if (retry) await SignInAs(address, afterApproval, true);
            else if (interactive) await SignInAs(address, afterApproval);
        }

        /// <summary>
        /// Freigabe für die ganze Organisation als eigener Schritt (Microsofts Zustimmungsseite ohne Haken „Im Namen der Organisation“)
        /// </summary>
        /// <param name="admin">bereits im Browser angemeldetes Administratorkonto oder null (Administrator meldet sich erst an)</param>
        private async Task<bool> Approve(string admin)
        {
            _signInCancel = new CancellationTokenSource();
            SetBusy(true, admin != null
                ? Text_("Einmalige Freigabe für deine Organisation: bitte im Browser „Akzeptieren“ wählen …", "One-time approval for your organization: please choose \"Accept\" in the browser …")
                : Text_("Ein Administrator muss KeeLiveSync einmalig für deine Organisation freigeben: im Browser mit dem Administratorkonto anmelden und „Akzeptieren“ wählen …",
                    "An administrator must approve KeeLiveSync once for your organization: sign in with the administrator account in the browser and choose \"Accept\" …"));
            _signIn.Enabled = false;
            try
            {
                await Accounts.AdminConsent(_signInCancel.Token, admin);
                return true;
            }
            catch (OperationCanceledException)
            {
                SetBusy(false, Text_("Freigabe abgebrochen.", "Approval cancelled."));
                Accounts.FinishBrowser(false, Text_("Freigabe abgebrochen.", "Approval cancelled."));
            }
            catch (Exception ex)
            {
                Log.Error("Administratorzustimmung fehlgeschlagen", ex);
                ShowError(ex.Message);
                Accounts.FinishBrowserFailed();
            }
            finally
            {
                _signInCancel = null;
                _signIn.Enabled = true;
            }
            return false;
        }

        // ---------- Durchsuchen ----------

        private async void LoadFolder(DriveItem folder)
        {
            int token = ++_loadToken;
            SetSelected(null);
            _list.Items.Clear();
            _empty.Visible = false;
            _empty.Text = NoDatabasesText;
            _up.Enabled = _path.Count > 0;
            _crumb.Text = "OneDrive" + string.Concat(_path.Reverse().Select(f => "  ›  " + f.Name));
            SetBusy(true, Text_("Lade Ordner …", "Loading folder …"));
            try
            {
                var items = await Graph.Children(_account.Id, _account.DriveId, folder != null ? folder.Id : null);
                if (token != _loadToken) return;
                // Freigegebene Ordner/Verknüpfungen liegen auf einem anderen Laufwerk
                var shown = items.Where(i => i.IsFolder || i.IsKdbx)
                    .OrderBy(i => i.IsFolder ? 0 : 1).ThenBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
                _list.BeginUpdate();
                foreach (var i in shown)
                {
                    var lvi = new ListViewItem(i.Name, i.IsFolder ? "folder" : "kdbx") { Tag = i };
                    lvi.SubItems.Add(i.Modified == DateTime.MinValue ? "" : KeeLiveSync.Text.Ago(i.Modified) +
                        (string.IsNullOrEmpty(i.ModifiedBy) || i.IsFolder ? "" : " · " + i.ModifiedBy.Split(' ')[0]));
                    lvi.SubItems.Add(i.IsFolder ? KeeLiveSync.Text.Plural(i.ChildCount, "{0} Element", "{0} Elemente", "{0} item", "{0} items") : KeeLiveSync.Text.Size(i.Size));
                    if (i.IsKdbx) lvi.Font = Theme.SemiboldFont(9.75f);
                    _list.Items.Add(lvi);
                }
                _list.EndUpdate();
                RestoreScroll(folder != null ? folder.Id : "");
                _empty.Visible = !shown.Any(i => i.IsKdbx) && !shown.Any(i => i.IsFolder);
                int dbs = shown.Count(i => i.IsKdbx);
                SetBusy(false, dbs > 0
                    ? KeeLiveSync.Text.Plural(dbs, "{0} Datenbank in diesem Ordner", "{0} Datenbanken in diesem Ordner", "{0} database in this folder", "{0} databases in this folder")
                    : "");
            }
            catch (SignInRequiredException ex)
            {
                ShowError(ex.Message);
            }
            catch (Exception ex)
            {
                if (token != _loadToken) return;
                Log.Error("Ordner laden fehlgeschlagen", ex);
                ShowError(Text_("Ordner konnte nicht geladen werden: ", "Could not load folder: ") + ex.Message);
            }
        }

        /// <summary>Aktuellen Ordner neu laden; Scrollposition und Markierung bleiben</summary>
        private async void RefreshFolder()
        {
            if (_account == null) return;
            RememberScroll();
            var current = _path.Count > 0 ? _path.Peek() : null;
            var selected = _list.SelectedItems.Count == 1 ? _list.SelectedItems[0].Tag as DriveItem : null;
            if (selected != null) _selectAfterLoad = selected.Id;
            if (current != null && current.DriveId != null && current.DriveId != _account.DriveId)
            {
                // freigegebener Ordner auf fremdem Laufwerk
                _path.Pop();
                await LoadRemoteFolder(current);
            }
            else LoadFolder(current);
        }

        private void GoUp()
        {
            if (_path.Count == 0) return;
            _selectAfterLoad = _path.Pop().Id;
            LoadFolder(_path.Count > 0 ? _path.Peek() : null);
        }

        private void RememberScroll()
        {
            string key = _path.Count > 0 ? _path.Peek().Id : "";
            var top = _list.TopItem != null ? _list.TopItem.Tag as DriveItem : null;
            if (top != null) _topByFolder[key] = top.Id;
        }

        /// <summary>Scrollposition des Ordners wiederherstellen und den Ordner markieren, aus dem man zurückkommt</summary>
        private void RestoreScroll(string key)
        {
            string topId, select = _selectAfterLoad;
            _selectAfterLoad = null;
            _topByFolder.TryGetValue(key, out topId);
            foreach (ListViewItem lvi in _list.Items)
            {
                var item = (DriveItem)lvi.Tag;
                if (topId != null && item.Id == topId) _list.TopItem = lvi;
            }
            foreach (ListViewItem lvi in _list.Items)
            {
                if (select == null || ((DriveItem)lvi.Tag).Id != select) continue;
                lvi.Selected = true;
                lvi.Focused = true;
                lvi.EnsureVisible();
            }
        }

        private void OnListSelection()
        {
            var item = _list.SelectedItems.Count == 1 ? _list.SelectedItems[0].Tag as DriveItem : null;
            SetSelected(item);
        }

        private async void OnListActivate()
        {
            var item = _list.SelectedItems.Count == 1 ? _list.SelectedItems[0].Tag as DriveItem : null;
            if (item == null) return;
            if (item.IsFolder)
            {
                if (item.DriveId != null && item.DriveId != _account.DriveId)
                {
                    // Verknüpfung auf einen freigegebenen Ordner: Inhalt liegt auf dem Laufwerk des Besitzers
                    await LoadRemoteFolder(item);
                    return;
                }
                RememberScroll();
                _path.Push(item);
                LoadFolder(item);
            }
            else if (item.IsKdbx)
            {
                await OpenSelected();
            }
        }

        private async Task LoadRemoteFolder(DriveItem folder)
        {
            SetBusy(true, Text_("Lade freigegebenen Ordner …", "Loading shared folder …"));
            try
            {
                var items = await Graph.Children(_account.Id, folder.DriveId, folder.Id);
                RememberScroll();
                _path.Push(folder);
                // Ordner eines anderen Kontos ganz oben: Besitzer statt „OneDrive“, sonst wirkt er wie ein eigener Ordner
                var bottom = _path.Last();
                string root = bottom.DriveId != null && bottom.DriveId != _account.DriveId
                    ? (bottom.OwnerName ?? Text_("Freigabe", "Shared"))
                    : "OneDrive";
                _crumb.Text = root + string.Concat(_path.Reverse().Select(f => "  ›  " + f.Name));
                _up.Enabled = true;
                _list.Items.Clear();
                foreach (var i in items.Where(i => i.IsKdbx))
                {
                    var lvi = new ListViewItem(i.Name, "kdbx") { Tag = i, Font = Theme.SemiboldFont(9.75f) };
                    lvi.SubItems.Add(KeeLiveSync.Text.Ago(i.Modified));
                    lvi.SubItems.Add(KeeLiveSync.Text.Size(i.Size));
                    _list.Items.Add(lvi);
                }
                _empty.Text = string.IsNullOrEmpty(folder.OwnerName)
                    ? Text_("Dieser freigegebene Ordner enthält noch keine KeePass-Datenbank (.kdbx). Sobald eine darin liegt: ↻ Aktualisieren.",
                        "This shared folder doesn't contain a KeePass database (.kdbx) yet. Once there is one: ↻ Refresh.")
                    : Text_("Dieser freigegebene Ordner enthält noch keine KeePass-Datenbank (.kdbx). Bitte {0}, eine hineinzulegen, dann ↻ Aktualisieren.",
                        "This shared folder doesn't contain a KeePass database (.kdbx) yet. Ask {0} to put one there, then ↻ Refresh.", folder.OwnerName);
                _empty.Visible = _list.Items.Count == 0;
                SetBusy(false, Text_("Freigegeben von {0}", "Shared by {0}", folder.OwnerName ?? "?"));
            }
            catch (Exception ex)
            {
                Log.Error("Freigegebenen Ordner laden fehlgeschlagen", ex);
                ShowError(ex.Message);
            }
        }

        // ---------- Freigabelink ----------

        private async Task CheckLink()
        {
            string link = _linkBox.Text.Trim();
            _linkCard.Visible = false;
            _linkListFrame.Visible = false;
            _linkEmpty.Visible = false;
            _linkFolder = null;
            SetSelected(null);
            if (!link.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            {
                ShowError(Text_("Bitte einen vollständigen Link (https://…) einfügen.", "Please paste a complete link (https://…)."));
                return;
            }
            SetBusy(true, Text_("Prüfe Link …", "Checking link …"));
            try
            {
                var item = await Graph.ResolveLink(_account.Id, link);
                ShowLinkChip(link, item);
                if (item.LinkBlocksDownload)
                {
                    ShowError(Text_("Dieser Link verhindert das Herunterladen („Download nicht möglich“). KeeLiveSync kann die Datenbank darüber nicht öffnen – bitte einen Link mit „Kann bearbeiten“ freigeben lassen.",
                        "This link blocks downloading (\"Can't download\"). KeeLiveSync can't open the database through it – please ask for a link with \"Can edit\"."));
                    return;
                }
                if (item.LinkReadOnly)
                {
                    // ohne Schreibrecht kann KeeLiveSync Änderungen nicht hochladen
                    ShowError(Text_("Dieser Link erlaubt nur Lesen („Kann anzeigen“). KeeLiveSync braucht Schreibrechte, um Änderungen hochzuladen – bitte einen Link mit „Kann bearbeiten“ freigeben lassen.",
                        "This link only allows reading (\"Can view\"). KeeLiveSync needs write access to upload changes – please ask for a link with \"Can edit\"."));
                    return;
                }
                if (item.IsFolder)
                {
                    // Link auf einen freigegebenen Ordner: dessen Datenbanken direkt hier im Reiter „Freigabelink“ zur Auswahl
                    _linkFolder = item;
                    await LoadLinkFolder();
                    return;
                }
                if (!item.IsKdbx)
                {
                    ShowError(Text_("Der Link zeigt nicht auf eine KeePass-Datenbank (.kdbx).", "The link does not point to a KeePass database (.kdbx)."));
                    return;
                }
                _linkCardTitle.Text = item.Name;
                var info = new List<string>();
                if (!string.IsNullOrEmpty(item.OwnerName)) info.Add(Text_("geteilt von {0}", "shared by {0}", item.OwnerName));
                info.Add(string.IsNullOrEmpty(item.ModifiedBy)
                    ? Text_("geändert {0}", "modified {0}", KeeLiveSync.Text.Ago(item.Modified))
                    : Text_("geändert {0} von {1}", "modified {0} by {1}", KeeLiveSync.Text.Ago(item.Modified), item.ModifiedBy));
                info.Add(KeeLiveSync.Text.Size(item.Size));
                _linkCardInfo.Text = string.Join("  ·  ", info);
                _linkCard.Visible = true;
                SetSelected(item);
                SetBusy(false, Text_("Gefunden – mit „Öffnen“ verknüpfen.", "Found – press \"Open\" to link it."));
            }
            catch (OrgLinkException ex)
            {
                await OfferGuest(link, ex.Message);
            }
            catch (SignInRequiredException ex) when (ex.GuestRemoved && _account.IsGuest)
            {
                // Gast bei der Organisation entfernt: Gastkonto abmelden und mit dem privaten Konto neu anbieten
                ShowError(Text_("„{1}“ ist bei {0} nicht mehr als Gast eingetragen – der Link allein gibt keinen Zugriff. {0} muss dich neu einladen: die Datenbank oder ihren Ordner noch einmal für „{1}“ freigeben („Bestimmte Personen“). Danach hier „Erneut als Gast anmelden“.",
                    "\"{1}\" is no longer registered as a guest at {0} – the link alone gives no access. {0} has to invite you again: share the database or its folder with \"{1}\" once more (\"Specific people\"). Then click \"Sign in as a guest again\" here.", _account.TenantName ?? "?", _account.Email));
                _guestTenant = Tuple.Create(_account.Tenant, _account.TenantName);
                _linkGuest.Text = Text_("Erneut als Gast anmelden", "Sign in as a guest again");
                _linkGuest.Visible = true;
                _linkGuest.BringToFront();
            }
            catch (GraphException ex) when (ex.Status == System.Net.HttpStatusCode.NotFound || ex.Status == System.Net.HttpStatusCode.Forbidden)
            {
                ShowError(_account.IsGuest
                    ? Text_("Kein Zugriff: Der Link ist nicht für „{0}“ freigegeben. Links für „Personen in der Organisation“ gelten nicht für Gäste – bitte für diese Adresse freigeben lassen („Bestimmte Personen“).",
                        "No access: the link isn't shared with \"{0}\". Links for \"People in the organization\" don't include guests – please ask to share it with this address (\"Specific people\").", _account.Email)
                    : Text_("Kein Zugriff: Ist die Datei für „{0}“ freigegeben?", "No access: is the file shared with \"{0}\"?", _account.Email));
            }
            catch (Exception ex)
            {
                Log.Error("Freigabelink prüfen fehlgeschlagen", ex);
                ShowError(ex.Message);
            }
        }

        /// <summary>
        /// Organisations-Link mit privatem Konto: vorhandenes Gastkonto bei dieser Organisation nehmen, sonst die Gast-Anmeldung
        /// anbieten. Gast wird man nur, wenn die Organisation genau diese Adresse eingeladen hat („Bestimmte Personen“).
        /// </summary>
        private async Task OfferGuest(string link, string message)
        {
            var personal = _account;
            var tenant = await Accounts.ResolveTenant(link);
            if (tenant == null)
            {
                ShowError(message + " " + Text_("Die Organisation ließ sich aus dem Link nicht ermitteln.", "The organization could not be determined from the link."));
                return;
            }
            var guest = Accounts.All.Where(a => a.Tenant == tenant.Item1).OrderByDescending(a => a.Matches(personal.Email)).FirstOrDefault();
            if (guest != null)
            {
                Log.Info("Organisations-Link: vorhandenes Gastkonto bei " + tenant.Item2 + " verwendet");
                _account = guest;
                UpdateAccount();
                await CheckLink();
                return;
            }
            _guestTenant = tenant;
            ShowError(message);
            _linkGuest.Text = Text_("Als Gast bei {0} anmelden", "Sign in as a guest at {0}", tenant.Item2);
            _linkGuest.Visible = true;
            _linkGuest.BringToFront();
        }

        /// <summary>Privates Konto als Gast bei der Organisation des Links anmelden (Mandanten-Anmeldung), dann den Link erneut prüfen</summary>
        private async Task SignInGuest()
        {
            var tenant = _guestTenant;
            if (tenant == null || _account == null) return;
            string address = _account.Email;
            _signInCancel = new CancellationTokenSource();
            SetBusy(true, Text_("Anmeldung als Gast bei {0} im Browser läuft … (Abbrechen beendet das Warten)", "Signing in as a guest at {0} in your browser … (Cancel stops waiting)", tenant.Item2));
            _linkError.Text = Text_("Melde dich im Browser mit „{0}“ an, wie gewohnt mit dem Kennwort dieses Kontos. Zeigt Microsoft den Fehler AADSTS50020, hat {1} diese Adresse nicht eingeladen: Dann muss der Ordner für genau diese Adresse freigegeben werden („Bestimmte Personen“, „Kann bearbeiten“) – hier „Abbrechen“.",
                "Sign in with \"{0}\" in your browser, as usual with this account's password. If Microsoft shows error AADSTS50020, {1} hasn't invited this address: the folder must be shared with exactly this address (\"Specific people\", \"Can edit\") – then press \"Cancel\" here.", address, tenant.Item2);
            _linkError.ForeColor = Theme.Muted;
            _linkError.Visible = true;
            try
            {
                var guest = await Accounts.SignIn(_signInCancel.Token, address, tenant: tenant.Item1, tenantName: tenant.Item2);
                Activate();
                _account = guest;
                UpdateAccount();
                await CheckLink();
            }
            catch (WrongAccountException ex)
            {
                Activate();
                SetBusy(false, "");
                ShowError(Text_("Angemeldet wurde „{0}“ – für die Gast-Anmeldung bitte in Microsofts Kontoauswahl „{1}“ wählen.",
                    "Signed in as \"{0}\" – for the guest sign-in, please pick \"{1}\" in Microsoft's account selection.", ex.Email, address));
                Accounts.FinishBrowser(false, Text_("Bitte melde dich mit „{0}“ an. Die Gast-Anmeldung ist nur mit diesem Konto möglich.", "Please sign in with \"{0}\". The guest sign-in only works with this account.", address));
            }
            catch (OperationCanceledException)
            {
                SetBusy(false, "");
                ShowError(Text_("Gast-Anmeldung abgebrochen. Gast bei {0} wird „{1}“ nur, wenn {0} den Ordner für genau diese Adresse freigibt („Bestimmte Personen“). Ein Link für „Jeder“ reicht dafür nicht.",
                    "Guest sign-in cancelled. \"{1}\" only becomes a guest at {0} if {0} shares the folder with exactly this address (\"Specific people\"). A link for \"Anyone\" is not enough.", tenant.Item2, address));
                Accounts.FinishBrowser(false, Text_("Anmeldung abgebrochen.", "Sign-in cancelled."));
            }
            catch (Exception ex)
            {
                Log.Error("Gast-Anmeldung fehlgeschlagen", ex);
                ShowError(Text_("Gast-Anmeldung fehlgeschlagen: ", "Guest sign-in failed: ") + ex.Message);
                Accounts.FinishBrowserFailed();
            }
            finally
            {
                _signInCancel = null;
            }
        }

        /// <summary>Geprüften Link neu laden: Ordner neu auflisten, Datei-Link neu prüfen (Stand, Größe, Bearbeiter)</summary>
        private async Task RefreshLink()
        {
            if (_linkFolder != null) await LoadLinkFolder();
            else await CheckLink();
        }

        /// <summary>Datenbanken im Ordner des Freigabelinks in der Liste des Reiters „Freigabelink“ zeigen</summary>
        private async Task LoadLinkFolder()
        {
            var folder = _linkFolder;
            if (folder == null) return;
            SetBusy(true, Text_("Lade freigegebenen Ordner …", "Loading shared folder …"));
            SetSelected(null);
            try
            {
                var items = await Graph.Children(_account.Id, folder.DriveId, folder.Id);
                if (folder != _linkFolder) return;
                _linkList.Items.Clear();
                foreach (var i in items.Where(i => i.IsKdbx).OrderBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase))
                {
                    var lvi = new ListViewItem(i.Name, "kdbx") { Tag = i, Font = Theme.SemiboldFont(9.75f) };
                    lvi.SubItems.Add(KeeLiveSync.Text.Ago(i.Modified) + (string.IsNullOrEmpty(i.ModifiedBy) ? "" : " · " + i.ModifiedBy.Split(' ')[0]));
                    lvi.SubItems.Add(KeeLiveSync.Text.Size(i.Size));
                    _linkList.Items.Add(lvi);
                }
                _linkListFrame.Visible = true;
                _linkEmpty.Text = string.IsNullOrEmpty(folder.OwnerName)
                    ? Text_("Dieser freigegebene Ordner enthält noch keine KeePass-Datenbank (.kdbx). Sobald eine darin liegt: ↻ Aktualisieren.",
                        "This shared folder doesn't contain a KeePass database (.kdbx) yet. Once there is one: ↻ Refresh.")
                    : Text_("Dieser freigegebene Ordner enthält noch keine KeePass-Datenbank (.kdbx). Bitte {0}, eine hineinzulegen, dann ↻ Aktualisieren.",
                        "This shared folder doesn't contain a KeePass database (.kdbx) yet. Ask {0} to put one there, then ↻ Refresh.", folder.OwnerName);
                _linkEmpty.Visible = _linkList.Items.Count == 0;
                if (_linkList.Items.Count == 1)
                {
                    _linkList.Items[0].Selected = true;
                    _linkList.Items[0].Focused = true;
                }
                SetBusy(false, string.IsNullOrEmpty(folder.OwnerName)
                    ? Text_("Freigegebener Ordner", "Shared folder")
                    : Text_("Ordner „{0}“, geteilt von {1}", "Folder \"{0}\" shared by {1}", folder.Name, folder.OwnerName));
            }
            catch (Exception ex)
            {
                Log.Error("Ordner des Freigabelinks laden fehlgeschlagen", ex);
                ShowError(Text_("Ordner konnte nicht geladen werden: ", "Could not load folder: ") + ex.Message);
            }
        }

        /// <summary>Geprüften Link kurz anzeigen: „Freigabelink · 1drv.ms/f/c/e09c…ZPLgm · KeePass-Synctest“</summary>
        private void ShowLinkChip(string link, DriveItem item)
        {
            string shortLink = link;
            Uri uri;
            if (Uri.TryCreate(link, UriKind.Absolute, out uri))
            {
                string path = uri.AbsolutePath.TrimEnd('/');
                if (path.Length > 22) path = path.Substring(0, 12) + "…" + path.Substring(path.Length - 6);
                shortLink = uri.Host + path;
            }
            _linkChipText.Text = Text_("Freigabelink", "Shared link") + "  ·  " + shortLink + "  ·  " + item.Name;
            _linkChip.Visible = true;
            _linkRefresh.Visible = true;
            _linkBox.Visible = false;
            _linkCheck.Text = Text_("Ändern", "Change");
        }

        private void EditLink()
        {
            _linkChip.Visible = false;
            _linkRefresh.Visible = false;
            _linkBox.Visible = true;
            _linkCheck.Text = Text_("Prüfen", "Check");
            _linkCard.Visible = false;
            _linkListFrame.Visible = false;
            _linkEmpty.Visible = false;
            _linkFolder = null;
            SetSelected(null);
            _linkBox.Focus();
            _linkBox.SelectAll();
        }

        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        internal static void SetCueBanner(TextBox box, string text)
        {
            const int EmSetCueBanner = 0x1501;
            SendMessage(box.Handle, EmSetCueBanner, IntPtr.Zero, text);
        }

        // ---------- Öffnen ----------

        private async Task OpenSelected()
        {
            if (_selected == null) return;
            _open.Enabled = false;
            SetBusy(true, Text_("Öffne „{0}“ …", "Opening \"{0}\" …", _selected.Name));
            try
            {
                ResultLink = await _engine.PrepareCache(_account, _selected, text => SetBusy(true, text));
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                Log.Error("Öffnen fehlgeschlagen", ex);
                ShowError(Text_("Öffnen fehlgeschlagen: ", "Open failed: ") + ex.Message);
                _open.Enabled = _selected != null;
            }
        }
    }
}
