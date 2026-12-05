using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace KeeLiveSync
{
    /// <summary>Neuere, geprüfte Version aus dem neuesten veröffentlichten Release</summary>
    internal sealed class UpdateInfo
    {
        internal Version Version;
        internal string Tag;
        /// <summary>SHA-256 (klein, hex) von KeeLiveSync-Setup.exe laut signierter SHA256SUMS.txt</summary>
        internal string SetupHash;

        internal string ReleasePage
        {
            get { return Updater.RepoUrl + "/releases/tag/" + Tag; }
        }
    }

    /// <summary>Fehler bei Suche oder Installation; Message ist der Text für den Benutzer</summary>
    internal sealed class UpdateException : Exception
    {
        internal UpdateException(string message) : base(message)
        {
        }
    }

    /// <summary>
    /// Update mit einem Klick: KeeLiveSync-Setup.exe aus dem neuesten GitHub-Release laden und nur starten, wenn
    /// - SHA256SUMS.txt mit dem Release-Schlüssel signiert ist (ReleaseKey, privater Teil nur offline beim Herausgeber),
    /// - die Liste dieselbe Version wie der Tag des Releases nennt und diese neuer als die laufende ist (kein Herabstufen),
    /// - das geladene Setup die dort genannte Prüfsumme hat (im Speicher und noch einmal auf der Platte).
    /// Downloads nur über HTTPS von github.com bzw. *.githubusercontent.com, jede Umleitung wird geprüft.
    /// Das Setup beendet KeePass (mit Rückfrage), ersetzt die DLL und bietet an, KeePass wieder zu starten.
    /// </summary>
    internal static class Updater
    {
        internal const string RepoUrl = "https://github.com/KeeLiveSync/KeeLiveSync";
        private const string LatestUrl = RepoUrl + "/releases/latest";

        /// <summary>Laufende Version des Plugins (Major.Minor.Build)</summary>
        internal static Version Current
        {
            get { var v = typeof(Updater).Assembly.GetName().Version; return new Version(v.Major, v.Minor, v.Build); }
        }

        /// <summary>Release-Seite mit den Neuerungen einer Version im Browser öffnen</summary>
        internal static void OpenReleaseNotes(Version version)
        {
            string page = RepoUrl + "/releases/tag/v" + version.ToString(3);
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(page) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Log.Warn("Neuerungen nicht geöffnet: " + ex.Message);
            }
        }
        private const string SumsName = "SHA256SUMS.txt";
        private const string SignatureName = "SHA256SUMS.txt.sig";
        private const string SetupName = "KeeLiveSync-Setup.exe";
        private const string VersionedSetupPrefix = "KeeLiveSync-Setup-";
        private const string ZipPrefix = "KeeLiveSync-";
        private const int MaxRedirects = 5;
        private const int MaxSize = 50 * 1024 * 1024;

        /// <summary>Merkt die Version vor dem Start des Setups; nach dem Neustart meldet KeeLiveSync einmal das Ergebnis</summary>
        private const string KeyUpdatedFrom = "KeeLiveSync.UpdatedFrom";

        // Bleibt bis zum Ende von KeePass offen: solange kann niemand das geprüfte Setup ändern, ersetzen oder löschen
        private static FileStream _lockedSetup;

        internal static Version Installed
        {
            get
            {
                var v = typeof(Updater).Assembly.GetName().Version;
                return new Version(v.Major, v.Minor, Math.Max(0, v.Build));
            }
        }

        /// <summary>Ergebnis der letzten Suche, solange eine neuere Version bereitsteht (sonst null)</summary>
        internal static UpdateInfo Available { get; private set; }

        internal static event Action AvailableChanged;

        internal static string Folder
        {
            get { return Paths.Sub("update"); }
        }

        /// <summary>Neueste Version suchen; null, wenn keine neuere veröffentlicht ist</summary>
        internal static async Task<UpdateInfo> Check()
        {
            var info = await Task.Run(() => CheckSync());
            Available = info;
            var h = AvailableChanged;
            if (h != null) h();
            return info;
        }

        private static UpdateInfo CheckSync()
        {
            string tag = LatestTag();
            Version tagVersion;
            if (tag == null || !Regex.IsMatch(tag, @"^v\d+\.\d+\.\d+$") || !Version.TryParse(tag.Substring(1), out tagVersion))
            {
                Log.Warn("Update: neuestes Release nicht ermittelt (Tag " + (tag ?? "-") + ")");
                throw new UpdateException(Text.T("Die neueste Version konnte nicht bei GitHub abgefragt werden. Bitte prüfe die Internetverbindung.",
                    "The latest version could not be retrieved from GitHub. Please check the internet connection."));
            }

            string baseUrl = RepoUrl + "/releases/download/" + tag + "/";
            byte[] sums = Download(baseUrl + SumsName);
            byte[] signature = Download(baseUrl + SignatureName);
            if (sums == null || signature == null)
            {
                Log.Warn("Update: " + (sums == null ? SumsName : SignatureName) + " von " + tag + " nicht geladen");
                throw new UpdateException(Text.T("Die Prüfsummen von Version {0} konnten nicht geladen werden. Bitte später erneut versuchen.",
                    "The checksums of version {0} could not be downloaded. Please try again later.", tag.Substring(1)));
            }
            if (!SignatureValid(sums, signature))
            {
                Log.Error("Update: Signatur von " + SumsName + " (" + tag + ") ungültig – Update abgelehnt");
                throw new UpdateException(Text.T("Die Signatur der Version {0} ist ungültig. Aus Sicherheitsgründen wird nichts installiert.",
                    "The signature of version {0} is invalid. For security reasons, nothing is installed.", tag.Substring(1)));
            }

            // Signierte Liste: "<sha256>  KeeLiveSync-Setup.exe", "<sha256>  KeeLiveSync-Setup-1.2.3.exe" (gleiche Datei),
            // "<sha256>  KeeLiveSync-1.2.3.zip" – alle Versionen müssen zum Tag passen
            string setupHash = null, versionedHash = null, setupVersion = null, zipVersion = null;
            foreach (string line in Encoding.ASCII.GetString(sums).Split('\n'))
            {
                string[] parts = line.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length != 2 || !Regex.IsMatch(parts[0], "^[0-9a-fA-F]{64}$")) continue;
                string name = parts[1];
                if (name == SetupName) setupHash = parts[0].ToLowerInvariant();
                else if (name.StartsWith(VersionedSetupPrefix, StringComparison.Ordinal) && name.EndsWith(".exe", StringComparison.Ordinal))
                {
                    setupVersion = name.Substring(VersionedSetupPrefix.Length, name.Length - VersionedSetupPrefix.Length - 4);
                    versionedHash = parts[0].ToLowerInvariant();
                }
                else if (name.StartsWith(ZipPrefix, StringComparison.Ordinal) && name.EndsWith(".zip", StringComparison.Ordinal))
                    zipVersion = name.Substring(ZipPrefix.Length, name.Length - ZipPrefix.Length - 4);
            }
            string expected = tagVersion.ToString(3);
            if (tagVersion <= Installed)
            {
                Log.Debug("Update: neueste Version " + expected + ", installiert " + Installed.ToString(3) + " (Signatur gültig)");
                return null;
            }
            if (setupHash == null || setupHash != versionedHash || setupVersion != expected || zipVersion != expected)
            {
                // z. B. ältere Releases ohne Setup
                Log.Warn("Update: " + tag + " bietet kein passendes Setup (Setup " + (setupVersion ?? "-") + ", Paket " + (zipVersion ?? "-") + ")");
                throw new UpdateException(Text.T("Version {0} enthält kein Setup für das automatische Update. Bitte lade sie von der Release-Seite.",
                    "Version {0} has no setup for the automatic update. Please download it from the release page.", expected));
            }
            Log.Info("Update: Version " + expected + " verfügbar (installiert " + Installed.ToString(3) + ", Signatur gültig)");
            return new UpdateInfo { Version = tagVersion, Tag = tag, SetupHash = setupHash };
        }

        /// <summary>Lädt und prüft das Setup und startet es. Fehler als UpdateException mit Text für den Benutzer.</summary>
        internal static async Task Install(UpdateInfo info, IWin32Window owner)
        {
            string keepassDir = Path.GetDirectoryName(KeePass.Util.WinUtil.GetExecutable());
            string pluginDir = Path.GetDirectoryName(typeof(Updater).Assembly.Location);
            string pluginsRoot = Path.Combine(keepassDir, "Plugins");
            if (!IsInside(pluginDir, pluginsRoot))
            {
                Log.Warn("Update: Plugin liegt nicht im Plugins-Ordner von KeePass (" + pluginDir + ")");
                throw new UpdateException(Text.T("KeeLiveSync liegt nicht im Plugins-Ordner von KeePass ({0}). Bitte aktualisiere es von Hand.",
                    "KeeLiveSync is not in the KeePass Plugins folder ({0}). Please update it manually.", pluginsRoot));
            }

            string path = await Task.Run(() => DownloadSetup(info));
            bool writable = Writable(pluginDir);
            // Ohne Schreibrecht (z. B. Programme-Ordner) fragt Windows nach Administratorrechten (UAC), sonst nicht
            string args = "/SP- /KLSUPDATE /LANG=" + (Text.Language == "de" ? "de" : "en") +
                          " /DIR=\"" + keepassDir + "\"" + (writable ? " /CURRENTUSER" : " /ALLUSERS");
            var start = new ProcessStartInfo(path, args) { UseShellExecute = true };
            if (owner != null)
            {
                start.ErrorDialog = true;
                start.ErrorDialogParentHandle = owner.Handle;
            }
            Log.Info("Update: Setup " + info.Version.ToString(3) + " wird gestartet (Plugins-Ordner " + (writable ? "beschreibbar" : "geschützt, mit UAC") + ")");
            RememberStart();
            try
            {
                Process.Start(start);
            }
            catch (Win32Exception ex)
            {
                ForgetStart();
                // 1223: Windows-Abfrage (UAC) abgelehnt
                Log.Warn("Update: Setup nicht gestartet – " + ex.NativeErrorCode + " " + ex.Message);
                if (ex.NativeErrorCode == 1223)
                    throw new UpdateException(Text.T("Die Windows-Abfrage wurde abgelehnt. KeeLiveSync wurde nicht aktualisiert.",
                        "The Windows prompt was declined. KeeLiveSync was not updated."));
                throw new UpdateException(Text.T("Das Setup konnte nicht gestartet werden: {0}", "The setup could not be started: {0}", ex.Message));
            }
        }

        private static string DownloadSetup(UpdateInfo info)
        {
            string url = RepoUrl + "/releases/download/" + info.Tag + "/" + SetupName;
            byte[] setup = Download(url);
            if (setup == null || setup.Length == 0)
            {
                Log.Warn("Update: " + SetupName + " von " + info.Tag + " nicht geladen");
                throw new UpdateException(Text.T("Das Setup konnte nicht geladen werden. Bitte später erneut versuchen.",
                    "The setup could not be downloaded. Please try again later."));
            }
            if (Sha256(setup) != info.SetupHash)
            {
                Log.Error("Update: Prüfsumme des Setups " + info.Tag + " falsch – Update abgelehnt");
                throw new UpdateException(Text.T("Das geladene Setup stimmt nicht mit der signierten Prüfsumme überein. Aus Sicherheitsgründen wird nichts installiert.",
                    "The downloaded setup does not match the signed checksum. For security reasons, nothing is installed."));
            }

            CleanFolder();
            string path = Path.Combine(Folder, "KeeLiveSync-Setup-" + info.Version.ToString(3) + "-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".exe");
            using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                file.Write(setup, 0, setup.Length);
            // Nur noch lesend geöffnet halten (andere dürfen lesen und ausführen, aber nicht schreiben oder löschen)
            // und die Datei auf der Platte erneut prüfen, denn gestartet wird diese, nicht der Speicherinhalt
            var locked = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            string onDisk;
            using (var sha = SHA256.Create())
                onDisk = Hex(sha.ComputeHash(locked));
            if (onDisk != info.SetupHash)
            {
                locked.Dispose();
                Log.Error("Update: Setup auf der Platte verändert – Update abgelehnt");
                throw new UpdateException(Text.T("Das geladene Setup stimmt nicht mit der signierten Prüfsumme überein. Aus Sicherheitsgründen wird nichts installiert.",
                    "The downloaded setup does not match the signed checksum. For security reasons, nothing is installed."));
            }
            if (_lockedSetup != null) _lockedSetup.Dispose();
            _lockedSetup = locked;
            Log.Info("Update: Setup " + info.Version.ToString(3) + " geladen, Prüfsumme stimmt");
            return path;
        }

        /// <summary>Beim Start: ältere Setups löschen und einmal melden, ob ein Update geklappt hat (neue Version oder null)</summary>
        internal static Version FinishPrevious()
        {
            CleanFolder();
            string from = KeePass.Program.Config.CustomConfig.GetString(KeyUpdatedFrom, "");
            if (string.IsNullOrEmpty(from)) return null;
            ForgetStart();
            Version old;
            if (!Version.TryParse(from, out old)) return null;
            if (Installed > old)
            {
                Log.Info("Update: von " + from + " auf " + Installed.ToString(3) + " aktualisiert");
                return Installed;
            }
            Log.Info("Update: Setup wurde gestartet, Version ist weiterhin " + Installed.ToString(3) + " (abgebrochen oder fehlgeschlagen)");
            return null;
        }

        private static void RememberStart()
        {
            try
            {
                KeePass.Program.Config.CustomConfig.SetString(KeyUpdatedFrom, Installed.ToString(3));
                KeePass.Program.MainForm.SaveConfig();
            }
            catch (Exception ex)
            {
                Log.Warn("Update: Version vor dem Update nicht gespeichert – " + Log.Describe(ex));
            }
        }

        private static void ForgetStart()
        {
            KeePass.Program.Config.CustomConfig.SetString(KeyUpdatedFrom, null);
        }

        private static void CleanFolder()
        {
            foreach (string f in Directory.GetFiles(Folder))
            {
                if (_lockedSetup != null && string.Equals(f, _lockedSetup.Name, StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    File.Delete(f);
                }
                catch (Exception ex)
                {
                    // ein noch laufendes Setup hält seine Datei offen; sie wird beim nächsten Mal gelöscht
                    Log.Debug("Update: " + Path.GetFileName(f) + " nicht gelöscht – " + Log.Describe(ex));
                }
            }
        }

        private static bool IsInside(string dir, string root)
        {
            string d = Path.GetFullPath(dir).TrimEnd('\\') + "\\";
            string r = Path.GetFullPath(root).TrimEnd('\\') + "\\";
            return d.StartsWith(r, StringComparison.OrdinalIgnoreCase);
        }

        private static bool Writable(string dir)
        {
            try
            {
                string probe = Path.Combine(dir, ".keelivesync-write-test-" + Guid.NewGuid().ToString("N"));
                using (new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose))
                {
                }
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>RSA (PKCS#1 v1.5, SHA-256) gegen den eingebauten öffentlichen Release-Schlüssel</summary>
        internal static bool SignatureValid(byte[] data, byte[] signature)
        {
            try
            {
                using (var rsa = new RSACng())
                {
                    rsa.FromXmlString(ReleaseKey.PublicKeyXml);
                    return rsa.VerifyData(data, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                }
            }
            catch (CryptographicException)
            {
                return false;
            }
        }

        private static string Sha256(byte[] data)
        {
            using (var sha = SHA256.Create()) return Hex(sha.ComputeHash(data));
        }

        private static string Hex(byte[] hash)
        {
            return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
        }

        private static bool AllowedHost(Uri uri)
        {
            if (uri.Scheme != Uri.UriSchemeHttps) return false;
            string host = uri.Host.ToLowerInvariant();
            return host == "github.com" || host.EndsWith(".githubusercontent.com", StringComparison.Ordinal);
        }

        /// <summary>Tag des neuesten veröffentlichten Releases aus der Umleitung von /releases/latest (Entwürfe zählen nicht)</summary>
        private static string LatestTag()
        {
            try
            {
                using (var response = Request(new Uri(LatestUrl)))
                {
                    int status = (int)response.StatusCode;
                    string location = response.Headers[HttpResponseHeader.Location];
                    if (status < 300 || status >= 400 || string.IsNullOrEmpty(location)) return null;
                    var target = new Uri(new Uri(LatestUrl), location);
                    const string prefix = "/KeeLiveSync/KeeLiveSync/releases/tag/";
                    if (target.Scheme != Uri.UriSchemeHttps || target.Host != "github.com" ||
                        !target.AbsolutePath.StartsWith(prefix, StringComparison.Ordinal)) return null;
                    return Uri.UnescapeDataString(target.AbsolutePath.Substring(prefix.Length));
                }
            }
            catch (Exception ex)
            {
                Log.Warn("Update: Abfrage des neuesten Release fehlgeschlagen – " + Log.Describe(ex));
                return null;
            }
        }

        /// <summary>Inhalt einer HTTPS-Adresse; Umleitungen werden einzeln geprüft. null bei Fehlern oder fremdem Ziel</summary>
        private static byte[] Download(string url)
        {
            try
            {
                var uri = new Uri(url);
                for (int hop = 0; hop <= MaxRedirects; hop++)
                {
                    if (!AllowedHost(uri))
                    {
                        Log.Warn("Update: Umleitung zu fremdem Ziel abgelehnt (" + uri.Host + ")");
                        return null;
                    }
                    using (var response = Request(uri))
                    {
                        int status = (int)response.StatusCode;
                        if (status >= 300 && status < 400)
                        {
                            string location = response.Headers[HttpResponseHeader.Location];
                            if (string.IsNullOrEmpty(location)) return null;
                            uri = new Uri(uri, location);
                            continue;
                        }
                        if (status != 200) return null;
                        if (response.ContentLength > MaxSize) return null;
                        using (var stream = response.GetResponseStream())
                        using (var buffer = new MemoryStream())
                        {
                            var chunk = new byte[81920];
                            int read;
                            while ((read = stream.Read(chunk, 0, chunk.Length)) > 0)
                            {
                                buffer.Write(chunk, 0, read);
                                if (buffer.Length > MaxSize) return null;
                            }
                            return buffer.ToArray();
                        }
                    }
                }
                return null;
            }
            catch (Exception ex)
            {
                Log.Warn("Update: Download " + new Uri(url).AbsolutePath + " fehlgeschlagen – " + Log.Describe(ex));
                return null;
            }
        }

        private static HttpWebResponse Request(Uri uri)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var request = (HttpWebRequest)WebRequest.Create(uri);
            request.AllowAutoRedirect = false;
            // Klare Grenzen statt der .NET-Vorgaben (100 s bzw. 300 s je Lesevorgang)
            request.Timeout = 30000;
            request.ReadWriteTimeout = 30000;
            request.UserAgent = "KeeLiveSync/" + Installed.ToString(3);
            request.Headers[HttpRequestHeader.CacheControl] = "no-cache";
            try
            {
                return (HttpWebResponse)request.GetResponse();
            }
            catch (WebException ex)
            {
                // 3xx/4xx kommen bei AllowAutoRedirect=false teils als WebException mit Antwort
                var r = ex.Response as HttpWebResponse;
                if (r != null) return r;
                throw;
            }
        }
    }
}
