using System;

namespace KeeLiveSync
{
    /// <summary>
    /// Für andere Plugins (z. B. KeePassFerry): KeeLiveSync öffnet nach einer Bestätigung gerade mehrere Datenbanken
    /// nacheinander, zuerst die mit gespeichertem Schlüssel, danach die mit Abfrage des Hauptschlüssels.
    /// Busy ist spätestens nach dem FileOpened-Ereignis der ersten gesetzt und endet, wenn die letzte geöffnet oder
    /// ihre Abfrage abgebrochen ist; Datenbanken, die gesperrt bleiben, zählen nicht.
    /// Änderungen nur im UI-Thread von KeePass, dort auch lesen. Zugriff ohne Verweis auf KeeLiveSync per Reflection;
    /// Namen und Typen bleiben deshalb unverändert.
    /// </summary>
    public static class UnlockStatus
    {
        private static int _depth;

        /// <summary>Es werden noch Datenbanken geöffnet</summary>
        public static bool Busy
        {
            get { return _depth > 0; }
        }

        /// <summary>Busy hat sich geändert (im UI-Thread; sender ist null)</summary>
        public static event EventHandler Changed;

        internal static void Begin()
        {
            if (++_depth == 1) Raise();
        }

        internal static void End()
        {
            if (--_depth == 0) Raise();
        }

        private static void Raise()
        {
            Log.Debug(Busy ? "Datenbanken werden geöffnet" : "Öffnen der Datenbanken abgeschlossen");
            var changed = Changed;
            if (changed == null) return;
            // Ein Fehler in einem anderen Plugin stört weder das Entsperren noch die übrigen Empfänger
            foreach (EventHandler handler in changed.GetInvocationList())
            {
                try
                {
                    handler(null, EventArgs.Empty);
                }
                catch (Exception ex)
                {
                    Log.Error("UnlockStatus.Changed", ex);
                }
            }
        }
    }
}
