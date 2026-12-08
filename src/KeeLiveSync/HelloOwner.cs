using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace KeeLiveSync
{
    /// <summary>
    /// Fenster, über dem Windows die Windows-Hello-Abfrage zeigt. Ein sichtbares KeePass-Fenster wird selbst verwendet.
    /// Liegt KeePass im Infobereich oder ist es minimiert, dient ein durchsichtiges Hilfsfenster in der Mitte des
    /// Bildschirms mit dem aktiven Fenster (z. B. dem Browser), ohne aktives Fenster des Bildschirms mit der Maus.
    /// Dispose schließt das Hilfsfenster.
    /// </summary>
    internal sealed class HelloOwner : IWin32Window, IDisposable
    {
        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

        [DllImport("user32.dll")]
        private static extern bool IsWindowEnabled(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool EnableWindow(IntPtr hWnd, bool enable);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hWnd, StringBuilder name, int max);

        /// <summary>Fensterklassen von Taskleiste, Infobereich und Desktop: zählen nicht als aktives Fenster</summary>
        private static readonly string[] ShellClasses =
        {
            "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "NotifyIconOverflowWindow", "TopLevelWindowForOverflowXamlIsland",
            "XamlExplorerHostIslandWindow", "Progman", "WorkerW"
        };

        private readonly HelperForm _helper;
        /// <summary>KeePass-Fenster war vor der Abfrage deaktiviert (offener KeePass-Dialog)</summary>
        private readonly bool _disabled;

        public IntPtr Handle { get; private set; }

        /// <param name="window">KeePass-Fenster, zu dem die Abfrage gehört</param>
        /// <param name="active">vorher gemerktes aktives Fenster (ActiveWindow)</param>
        internal HelloOwner(Form window, IntPtr active)
        {
            if (IsWindowVisible(window.Handle) && !IsIconic(window.Handle))
            {
                Handle = window.Handle;
                _disabled = !IsWindowEnabled(Handle);
                return;
            }
            bool usable = Usable(active);
            var area = (usable ? Screen.FromHandle(active) : Screen.FromPoint(Cursor.Position)).WorkingArea;
            _helper = new HelperForm(area);
            _helper.Show();
            Handle = _helper.Handle;
            Log.Debug("Windows Hello auf dem Bildschirm " + (usable ? "des aktiven Fensters" : "der Maus") + ": " + area);
        }

        /// <summary>Gerade aktives Fenster (auch anderer Programme)</summary>
        internal static IntPtr ActiveWindow
        {
            get { return GetForegroundWindow(); }
        }

        /// <summary>Fenster eines anderen Programms, z. B. des Browsers (nicht KeePass, Taskleiste oder Desktop)</summary>
        internal static bool IsOtherProgram(IntPtr hWnd)
        {
            if (!Usable(hWnd)) return false;
            uint pid;
            GetWindowThreadProcessId(hWnd, out pid);
            return pid != (uint)Process.GetCurrentProcess().Id;
        }

        private static bool Usable(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero || !IsWindowVisible(hWnd) || IsIconic(hWnd)) return false;
            var name = new StringBuilder(256);
            GetClassName(hWnd, name, name.Capacity);
            return Array.IndexOf(ShellClasses, name.ToString()) < 0;
        }

        public void Dispose()
        {
            if (_helper != null) _helper.Dispose();
            // Windows gibt den Besitzer nach der Abfrage frei; unter einem offenen KeePass-Dialog bleibt er deaktiviert
            else if (_disabled && IsWindowEnabled(Handle)) EnableWindow(Handle, false);
        }

        /// <summary>Durchsichtig, ohne Taskleistensymbol und ohne Eintrag bei Alt+Tab; nimmt dem aktiven Fenster nicht den Fokus</summary>
        private sealed class HelperForm : Form
        {
            private const int WsExToolWindow = 0x80;
            private const int WsExNoActivate = 0x08000000;

            internal HelperForm(Rectangle area)
            {
                FormBorderStyle = FormBorderStyle.None;
                ShowInTaskbar = false;
                StartPosition = FormStartPosition.Manual;
                AutoScaleMode = AutoScaleMode.None;
                Opacity = 0;
                Bounds = new Rectangle(area.Left + area.Width / 2 - 1, area.Top + area.Height / 2 - 1, 2, 2);
            }

            protected override bool ShowWithoutActivation
            {
                get { return true; }
            }

            protected override CreateParams CreateParams
            {
                get
                {
                    var p = base.CreateParams;
                    p.ExStyle |= WsExToolWindow | WsExNoActivate;
                    return p;
                }
            }
        }
    }
}
