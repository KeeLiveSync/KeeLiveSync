using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace KeeLiveSync.UI
{
    /// <summary>
    /// Vor der Anmeldung: Mit welchem Microsoft-Konto? Auf dem PC bekannte Konten zur Auswahl oder eigene Eingabe.
    /// Mit der Adresse schlägt Microsoft genau dieses Konto vor (login_hint).
    /// </summary>
    internal sealed class AccountPickForm : Form
    {
        private readonly ListBox _known;
        private readonly TextBox _other;
        private readonly Button _ok;

        internal string Address { get; private set; }

        internal AccountPickForm(IList<string> known, string preset)
        {
            Text = "KeeLiveSync";
            Icon = Theme.LogoIcon(32);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96F, 96F);
            Font = Theme.UiFont(9.75f);
            BackColor = Color.White;
            KeyPreview = true;

            const int width = 460;
            int y = 20;
            var title = new Label
            {
                AutoSize = true, Location = new Point(22, y), Font = Theme.SemiboldFont(12.5f), ForeColor = Theme.Ink,
                Text = T("Mit welchem Microsoft-Konto anmelden?", "Which Microsoft account do you want to sign in with?")
            };
            y += 34;
            var subtitle = new Label
            {
                AutoSize = false, Location = new Point(22, y), Size = new Size(width - 44, 38), ForeColor = Theme.Muted,
                Text = T("KeeLiveSync verbindet sich mit dem OneDrive dieses Kontos. Microsoft fragt danach nur noch das Kennwort ab.",
                    "KeeLiveSync connects to this account's OneDrive. Microsoft then only asks for the password.")
            };
            y += 48;
            var controls = new List<Control> { title, subtitle };

            int row = Theme.ScaleScreen(46);
            _known = new ListBox
            {
                DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = row, BorderStyle = BorderStyle.None, IntegralHeight = false,
                Location = new Point(23, y + 1), Size = new Size(width - 46, 46 * Math.Min(Math.Max(known.Count, 1), 4)), Visible = known.Count > 0
            };
            if (known.Count > 0)
            {
                controls.Add(new Label
                {
                    AutoSize = true, Location = new Point(22, y), ForeColor = Theme.Muted, Font = Theme.SemiboldFont(9f),
                    Text = T("AUF DIESEM PC VERWENDET", "USED ON THIS PC")
                });
                y += 24;
                _known.Location = new Point(23, y + 1);
                var frame = new Panel { Location = new Point(22, y), Size = new Size(width - 44, _known.Height + 2), BackColor = Theme.Line };
                _known.Items.AddRange(known.Cast<object>().ToArray());
                _known.DrawItem += DrawKnown;
                _known.SelectedIndexChanged += (s, e) =>
                {
                    if (_known.SelectedIndex >= 0 && _other.Text.Length > 0) _other.Text = "";
                    UpdateOk();
                };
                _known.DoubleClick += (s, e) =>
                {
                    if (_known.SelectedIndex >= 0) Accept();
                };
                controls.Add(_known);
                controls.Add(frame);
                y += frame.Height + 18;
            }

            controls.Add(new Label
            {
                AutoSize = true, Location = new Point(22, y), ForeColor = Theme.Muted, Font = Theme.SemiboldFont(9f),
                Text = known.Count > 0 ? T("ANDERES KONTO", "OTHER ACCOUNT") : T("E-MAIL-ADRESSE", "EMAIL ADDRESS")
            });
            y += 24;
            _other = new TextBox { Location = new Point(22, y), Size = new Size(width - 44, 30), Font = Theme.UiFont(10.5f) };
            _other.HandleCreated += (s, e) => OpenForm.SetCueBanner(_other, T("name@beispiel.de", "name@example.com"));
            _other.TextChanged += (s, e) =>
            {
                if (_other.Text.Length > 0) _known.ClearSelected();
                UpdateOk();
            };
            controls.Add(_other);
            y += 46;

            var footer = new Panel { Location = new Point(0, y), Size = new Size(width, 64), BackColor = Theme.Surface };
            footer.Paint += (s, e) =>
            {
                using (var p = new Pen(Theme.Line)) e.Graphics.DrawLine(p, 0, 0, footer.Width, 0);
            };
            _ok = new Button { Location = new Point(width - 130, 14), Size = new Size(108, 36), Text = T("Weiter", "Continue"), Enabled = false };
            Theme.Primary(_ok);
            _ok.Click += (s, e) => Accept();
            var cancel = new Button { Location = new Point(width - 248, 14), Size = new Size(108, 36), Text = T("Abbrechen", "Cancel"), DialogResult = DialogResult.Cancel };
            Theme.Secondary(cancel);
            footer.Controls.AddRange(new Control[] { _ok, cancel });
            controls.Add(footer);

            ClientSize = new Size(width, y + 64);
            Controls.AddRange(controls.ToArray());
            CancelButton = cancel;
            KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter && _ok.Enabled)
                {
                    e.SuppressKeyPress = true;
                    Accept();
                }
            };

            // Vorauswahl: zuletzt verwendete Adresse, sonst das erste bekannte Konto
            int index = preset != null ? known.ToList().FindIndex(a => string.Equals(a, preset, StringComparison.OrdinalIgnoreCase)) : -1;
            if (index >= 0) _known.SelectedIndex = index;
            else if (!string.IsNullOrEmpty(preset)) _other.Text = preset;
            else if (known.Count > 0) _known.SelectedIndex = 0;
            UpdateOk();
            Shown += (s, e) =>
            {
                if (known.Count > 0 && _other.Text.Length == 0) _known.Focus();
                else _other.Focus();
            };
        }

        private static string T(string de, string en)
        {
            return KeeLiveSync.Text.T(de, en);
        }

        private string Current
        {
            get { return _other.Text.Trim().Length > 0 ? _other.Text.Trim() : _known.SelectedItem as string; }
        }

        private static bool Valid(string address)
        {
            return address != null && Regex.IsMatch(address, @"^[^@\s]+@[^@\s]+\.[^@\s]+$");
        }

        private void UpdateOk()
        {
            _ok.Enabled = Valid(Current);
            _ok.BackColor = _ok.Enabled ? Theme.Accent : Color.FromArgb(180, 205, 203);
        }

        private void Accept()
        {
            if (!Valid(Current)) return;
            Address = Current;
            DialogResult = DialogResult.OK;
            Close();
        }

        private void DrawKnown(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            string address = (string)_known.Items[e.Index];
            bool selected = (e.State & DrawItemState.Selected) != 0;
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (var bg = new SolidBrush(selected ? Theme.AccentSoft : Color.White)) g.FillRectangle(bg, e.Bounds);
            if (selected)
                using (var bar = new SolidBrush(Theme.Accent)) g.FillRectangle(bar, e.Bounds.Left, e.Bounds.Top, Theme.ScaleScreen(3), e.Bounds.Height);
            int avatar = Theme.ScaleScreen(30);
            int pad = Theme.ScaleScreen(12);
            using (var img = Theme.Avatar(address.Substring(0, 1).ToUpperInvariant(), avatar))
                g.DrawImage(img, e.Bounds.Left + pad, e.Bounds.Top + (e.Bounds.Height - avatar) / 2, avatar, avatar);
            var textRect = new Rectangle(e.Bounds.Left + pad * 2 + avatar, e.Bounds.Top, e.Bounds.Width - pad * 3 - avatar, e.Bounds.Height);
            TextRenderer.DrawText(g, address, Theme.UiFont(10f), textRect, Theme.Ink,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            if (e.Index < _known.Items.Count - 1)
                using (var p = new Pen(Theme.Line)) g.DrawLine(p, textRect.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
        }
    }
}
