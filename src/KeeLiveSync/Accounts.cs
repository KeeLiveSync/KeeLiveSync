using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace KeeLiveSync
{
    /// <summary>Ein angemeldetes Microsoft-Konto</summary>
    internal sealed class Account
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Email { get; set; }
        public string DriveId { get; set; }
        public string DriveType { get; set; }
        public string Upn { get; set; }
        /// <summary>Mandanten-ID einer Organisation, bei der das Konto als Gast angemeldet ist; leer = normale Anmeldung</summary>
        public string Tenant { get; set; }
        /// <summary>Kurzname dieser Organisation für die Anzeige (z. B. „contoso“ aus contoso-my.sharepoint.com)</summary>
        public string TenantName { get; set; }

        public bool IsGuest
        {
            get { return !string.IsNullOrEmpty(Tenant); }
        }

        /// <summary>Adresse für die Anzeige, bei Gästen mit Organisation</summary>
        public string Display
        {
            get { return IsGuest ? Text.T("{0} · Gast bei {1}", "{0} · guest at {1}", Email, TenantName ?? "?") : Email; }
        }

        /// <summary>true, wenn die Adresse zu diesem Konto gehört (Mail-Adresse oder Anmeldename)</summary>
        public bool Matches(string address)
        {
            return string.Equals(address, Email, StringComparison.OrdinalIgnoreCase) || string.Equals(address, Upn, StringComparison.OrdinalIgnoreCase);
        }

        public string Initials
        {
            get
            {
                var parts = (Name ?? Email ?? "?").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 0) return "?";
                string s = parts[0].Substring(0, 1);
                if (parts.Length > 1) s += parts[parts.Length - 1].Substring(0, 1);
                return s.ToUpperInvariant();
            }
        }
    }

    /// <summary>Im Browser wurde ein anderes Konto angemeldet als das angegebene</summary>
    internal sealed class WrongAccountException : Exception
    {
        internal WrongAccountException(string email, bool hasDrive) : base(email)
        {
            Email = email;
            HasDrive = hasDrive;
        }

        internal string Email { get; private set; }

        /// <summary>false: Konto ohne eigenes OneDrive – meist ein Administrator, der sich zur Zustimmung angemeldet hat</summary>
        internal bool HasDrive { get; private set; }
    }

    /// <summary>
    /// Anmeldung bei Microsoft (Authorization Code + PKCE über http://localhost, öffentlicher Client ohne Geheimnis)
    /// und Ablage der Konten. Refresh-Tokens liegen DPAPI-verschlüsselt (nur dieser Windows-Benutzer) in accounts\*.bin.
    /// </summary>
    internal static class Accounts
    {
        internal const string ClientId = "d78cc91b-9433-45d9-b126-99ce4fa944ba";

        /// <summary>
        /// Microsoft-Seite zur Administratorzustimmung für die ganze Organisation öffnen (Microsoft 365). Nötig, wenn Benutzer
        /// Apps nicht selbst zustimmen dürfen; ein Administrator meldet sich dort an und bestätigt für alle.
        /// </summary>
        internal static void OpenAdminConsent()
        {
            string url = "https://login.microsoftonline.com/organizations/adminconsent?client_id=" + ClientId;
            Log.Info("Seite zur Administratorzustimmung geöffnet");
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        /// <summary>
        /// Anmeldeadresse: normal „common“ (Microsoft wählt den Heimat-Mandanten des Kontos), für Gäste der Mandant der
        /// Organisation – nur so bekommt ein privates Konto Zugriff auf deren Freigaben (B2B-Gast)
        /// </summary>
        private static string Authority(string tenant)
        {
            return "https://login.microsoftonline.com/" + (string.IsNullOrEmpty(tenant) ? "common" : tenant) + "/oauth2/v2.0/";
        }

        private static string TenantOf(string accountId)
        {
            var acc = Find(accountId);
            return acc != null ? acc.Tenant : null;
        }
        private const string Scopes = "Files.ReadWrite.All offline_access User.Read";

        private static readonly HttpClient Http = new HttpClient();
        private static readonly object Sync = new object();
        private static List<Account> _list;
        private static readonly Dictionary<string, Tuple<string, DateTime>> AccessTokens = new Dictionary<string, Tuple<string, DateTime>>();
        private static readonly Dictionary<string, SemaphoreSlim> RefreshLocks = new Dictionary<string, SemaphoreSlim>();
        private static readonly HashSet<string> RemovedGuests = new HashSet<string>();

        /// <summary>
        /// Altes Konto wurde durch ein neues ersetzt (alte ID, neue ID): Ein entfernter und neu eingeladener Gast bekommt bei der
        /// Organisation eine neue ID, verknüpfte Datenbanken müssen mit umziehen
        /// </summary>
        internal static event Action<string, string> AccountReplaced;

        /// <summary>true, wenn die Organisation dieses Gastkonto entfernt hat (beim letzten Erneuern der Anmeldung festgestellt)</summary>
        internal static bool IsRemovedGuest(string accountId)
        {
            lock (Sync) return RemovedGuests.Contains(accountId);
        }

        private static string ListFile
        {
            get { return Path.Combine(Paths.Root, "accounts.json"); }
        }

        private static string TokenFile(string accountId)
        {
            return Path.Combine(Paths.Sub("accounts"), Hash(accountId) + ".bin");
        }

        internal static string Hash(string value)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(value))).Replace("-", "").Substring(0, 16).ToLowerInvariant();
        }

        internal static List<Account> All
        {
            get
            {
                lock (Sync)
                {
                    if (_list == null)
                    {
                        try
                        {
                            _list = File.Exists(ListFile) ? Json.Parse<List<Account>>(File.ReadAllText(ListFile)) : new List<Account>();
                        }
                        catch (Exception ex)
                        {
                            Log.Error("Kontenliste nicht lesbar", ex);
                            _list = new List<Account>();
                        }
                    }
                    return _list.ToList();
                }
            }
        }

        internal static Account Find(string id)
        {
            return All.FirstOrDefault(a => a.Id == id);
        }

        private static void Save()
        {
            lock (Sync) File.WriteAllText(ListFile, Json.Write(_list));
        }

        internal static void Remove(string id)
        {
            lock (Sync)
            {
                All.ToString();
                _list.RemoveAll(a => a.Id == id);
                AccessTokens.Remove(id);
                Save();
                if (File.Exists(TokenFile(id))) File.Delete(TokenFile(id));
            }
            Log.Info("Konto abgemeldet: " + Log.Short(id));
        }

        private static void SaveRefreshToken(string accountId, string token)
        {
            byte[] data = ProtectedData.Protect(Encoding.UTF8.GetBytes(token), null, DataProtectionScope.CurrentUser);
            File.WriteAllBytes(TokenFile(accountId), data);
        }

        private static string LoadRefreshToken(string accountId)
        {
            string file = TokenFile(accountId);
            if (!File.Exists(file)) return null;
            return Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(file), null, DataProtectionScope.CurrentUser));
        }

        private static string Base64Url(byte[] data)
        {
            return Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        /// <summary>Öffnet den Browser zur Anmeldung und wartet auf die Rückmeldung (abbrechbar)</summary>
        /// <param name="loginHint">bekanntes Konto (erneute Anmeldung): Microsoft schlägt es direkt vor. Meldet sich ein anderes
        /// Konto an, wird es nicht gespeichert (<see cref="WrongAccountException"/>)</param>
        /// <param name="forceLogin">Microsoft fragt das Kennwort neu ab, statt eine bestehende Browser-Anmeldung zu nehmen</param>
        /// <param name="silent">ohne jede Eingabe (prompt=none): Microsoft meldet das Konto aus der Browser-Sitzung an oder
        /// antwortet sofort mit einem Fehler (z. B. consent_required, wenn die Freigabe für die Organisation fehlt)</param>
        /// <param name="tenant">Mandanten-ID einer Organisation: Anmeldung als Gast dort (<see cref="ResolveTenant"/>)</param>
        /// <param name="tenantName">Kurzname der Organisation für die Anzeige</param>
        internal static async Task<Account> SignIn(CancellationToken cancel, string loginHint = null, bool forceLogin = false, bool silent = false,
            string tenant = null, string tenantName = null)
        {
            byte[] buf = new byte[32];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(buf);
            string verifier = Base64Url(buf);
            string challenge;
            using (var sha = SHA256.Create()) challenge = Base64Url(sha.ComputeHash(Encoding.ASCII.GetBytes(verifier)));
            string state = NewState();

            string redirect;
            var listener = StartListener(out redirect);
            Log.Info("Anmeldung gestartet" + (string.IsNullOrEmpty(loginHint) ? "" : " (" + loginHint + ")") + (string.IsNullOrEmpty(tenant) ? "" : ", als Gast bei " + tenantName));
            try
            {
                string url = Authority(tenant) + "authorize?client_id=" + ClientId
                             + "&response_type=code&response_mode=query"
                             + (string.IsNullOrEmpty(loginHint) ? "&prompt=select_account" : "&login_hint=" + Uri.EscapeDataString(loginHint))
                             + (forceLogin ? "&prompt=login" : silent ? "&prompt=none" : "")
                             + "&redirect_uri=" + Uri.EscapeDataString(redirect)
                             + "&scope=" + Uri.EscapeDataString(Scopes)
                             + "&code_challenge=" + challenge + "&code_challenge_method=S256&state=" + state;
                var query = await WaitForAnswer(listener, url, q => q["code"] != null || q["error"] != null, false, cancel);

                if (query["error"] != null)
                    throw new InvalidOperationException(Text.T("Anmeldung abgelehnt: {0}", "Sign-in declined: {0}", query["error_description"]));
                if (query["state"] != state) throw new InvalidOperationException("state mismatch");

                var tokens = await TokenRequest(new Dictionary<string, string>
                {
                    { "client_id", ClientId }, { "grant_type", "authorization_code" }, { "code", query["code"] },
                    { "redirect_uri", redirect }, { "code_verifier", verifier }, { "scope", Scopes }
                }, tenant);
                string access = tokens.Str("access_token");
                var account = await Graph.LoadAccount(access);
                account.Tenant = string.IsNullOrEmpty(tenant) ? null : tenant;
                account.TenantName = string.IsNullOrEmpty(tenant) ? null : (await Graph.OrganizationName(access) ?? tenantName);
                if (account.IsGuest && (account.Upn ?? "").IndexOf("#EXT#", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    // In Microsofts Kontoauswahl wurde ein Mitglied der Organisation gewählt statt des privaten Kontos: kein Gast
                    Log.Warn("Gast-Anmeldung mit einem Konto der Organisation selbst: " + account.Email);
                    throw new WrongAccountException(account.Email, !string.IsNullOrEmpty(account.DriveId));
                }
                if (account.IsGuest && !string.IsNullOrEmpty(loginHint) && !account.Matches(loginHint))
                {
                    // Gast: Graph liefert die eingeladene Adresse, die von der eingegebenen (Alias) abweichen kann
                    Log.Info("Gast mit anderer Adresse angemeldet: " + account.Email + " statt " + loginHint);
                }
                else if (!string.IsNullOrEmpty(loginHint) && !account.Matches(loginHint) && account.DriveType == "personal")
                {
                    // Private Microsoft-Konten haben oft mehrere Adressen (z. B. outlook.de und outlook.com), Graph liefert nur
                    // die Hauptadresse – kein Fehler. Die Prüfung gilt Firmenkonten, bei denen sich ein Administrator anmelden kann.
                    Log.Info("Privates Konto mit anderer Adresse angemeldet (Alias): " + account.Email + " statt " + loginHint);
                }
                else if (!string.IsNullOrEmpty(loginHint) && !account.Matches(loginHint))
                {
                    Log.Warn("Anmeldung mit anderem Konto als erwartet: " + account.Email + " statt " + loginHint);
                    throw new WrongAccountException(account.Email, !string.IsNullOrEmpty(account.DriveId));
                }
                SaveRefreshToken(account.Id, tokens.Str("refresh_token"));
                lock (Sync)
                {
                    All.ToString();
                    _list.RemoveAll(a => a.Id == account.Id);
                    _list.Add(account);
                    Save();
                    AccessTokens[account.Id] = Tuple.Create(access, DateTime.UtcNow.AddSeconds(tokens.Long("expires_in") - 300));
                }
                if (account.IsGuest)
                {
                    // frühere Gastkonten derselben Adresse bei derselben Organisation (vor dem Entfernen) ersetzen
                    foreach (var old in All.Where(a => a.Id != account.Id && a.Tenant == account.Tenant
                                                       && (a.Matches(account.Email) || (!string.IsNullOrEmpty(loginHint) && a.Matches(loginHint)))).ToList())
                    {
                        Log.Info("Früheres Gastkonto ersetzt: " + Log.Short(old.Id) + " → " + Log.Short(account.Id));
                        lock (Sync) RemovedGuests.Remove(old.Id);
                        Remove(old.Id);
                        var h = AccountReplaced;
                        if (h != null) h(old.Id, account.Id);
                    }
                }
                Log.Info("Angemeldet: " + account.Email + " (" + (account.IsGuest ? "Gast bei " + account.TenantName : account.DriveType) + ")");
                FinishBrowser(true, null);
                return account;
            }
            catch
            {
                if (!IsPending(listener)) listener.Close();
                throw;
            }
        }

        /// <summary>
        /// Administratorzustimmung für die ganze Organisation (Microsoft 365) als eigener Schritt: Microsoft meldet sich danach
        /// bei KeeLiveSync zurück, die Anmeldung des eigentlichen Kontos kann direkt folgen. Ohne diesen Weg (Link „Haben Sie
        /// ein Administratorkonto?“ auf Microsofts Seite) gibt Microsoft die Anmeldung des Administrators zurück.
        /// </summary>
        internal static async Task AdminConsent(CancellationToken cancel, string adminHint = null)
        {
            string state = NewState();
            string redirect;
            var listener = StartListener(out redirect);
            Log.Info("Administratorzustimmung gestartet");
            try
            {
                // Bekannter Administrator (gerade im Browser angemeldet): Anmeldeseite mit prompt=admin_consent – beachtet
                // login_hint, die bestehende Anmeldung samt MFA wird übernommen, es bleibt nur „Akzeptieren“ (für die ganze
                // Organisation, ohne Haken). Die Seite /adminconsent ignoriert login_hint und zeigt immer die Kontoauswahl.
                // Unbekannter Administrator: /adminconsent mit Kennworteingabe (in der Kontoauswahl klickt man sonst das
                // eigene, nicht berechtigte Konto an).
                string url = string.IsNullOrEmpty(adminHint)
                    ? "https://login.microsoftonline.com/organizations/v2.0/adminconsent?client_id=" + ClientId
                      + "&scope=" + Uri.EscapeDataString("https://graph.microsoft.com/.default")
                      + "&redirect_uri=" + Uri.EscapeDataString(redirect) + "&state=" + state + "&prompt=login"
                    : "https://login.microsoftonline.com/organizations/oauth2/authorize?client_id=" + ClientId
                      + "&response_type=code&response_mode=query&prompt=admin_consent"
                      + "&resource=" + Uri.EscapeDataString("https://graph.microsoft.com")
                      + "&redirect_uri=" + Uri.EscapeDataString(redirect) + "&state=" + state
                      + "&login_hint=" + Uri.EscapeDataString(adminHint);
                var query = await WaitForAnswer(listener, url, q => q["admin_consent"] != null || q["code"] != null || q["error"] != null, true, cancel);
                if (query["error"] != null)
                    throw new InvalidOperationException(Text.T("Freigabe nicht erteilt: {0}", "Approval not granted: {0}", query["error_description"] ?? query["error"]));
                if (query["state"] != state) throw new InvalidOperationException("state mismatch");
                Log.Info("Administratorzustimmung erteilt (Mandant " + query["tenant"] + ")");
            }
            catch
            {
                if (!IsPending(listener)) listener.Close();
                throw;
            }
        }

        /// <summary>
        /// Microsoft-Konten, die auf diesem PC schon verwendet werden (OneDrive, Office, Windows), als Vorschläge für die
        /// Anmeldung; bereits in KeeLiveSync angemeldete Konten fehlen
        /// </summary>
        internal static List<string> KnownAddresses()
        {
            var found = new List<string>();
            Action<Microsoft.Win32.RegistryKey, string, string> collect = (hive, path, valueName) =>
            {
                try
                {
                    using (var key = hive.OpenSubKey(path))
                    {
                        if (key == null) return;
                        foreach (var name in key.GetSubKeyNames())
                        {
                            if (valueName == null)
                            {
                                found.Add(name);
                                continue;
                            }
                            using (var sub = key.OpenSubKey(name))
                                if (sub != null) found.Add(sub.GetValue(valueName) as string);
                        }
                    }
                }
                catch (Exception ex)
                {
                    Log.Warn("Bekannte Konten nicht lesbar (" + path + "): " + ex.Message);
                }
            };
            var cu = Microsoft.Win32.Registry.CurrentUser;
            collect(cu, @"Software\Microsoft\OneDrive\Accounts", "UserEmail");
            collect(cu, @"Software\Microsoft\Office\16.0\Common\Identity\Identities", "EmailAddress");
            collect(cu, @"Software\Microsoft\Windows NT\CurrentVersion\WorkplaceJoin\JoinInfo", "UserEmail");
            collect(Microsoft.Win32.Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Control\CloudDomainJoin\JoinInfo", "UserEmail");
            collect(cu, @"Software\Microsoft\IdentityCRL\UserExtendedProperties", null);
            // Gastkonten zählen nicht: ihr privates Konto selbst ist damit noch nicht angemeldet
            var own = All.Where(a => !a.IsGuest).ToList();
            var signedIn = own.Select(a => a.Email).Concat(own.Select(a => a.Upn)).Where(x => x != null).ToList();
            return found.Where(a => !string.IsNullOrWhiteSpace(a) && a.Contains("@"))
                .Select(a => a.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Where(a => !signedIn.Contains(a, StringComparer.OrdinalIgnoreCase))
                .ToList();
        }

        private static string NewState()
        {
            byte[] buf = new byte[32];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(buf);
            return Base64Url(buf);
        }

        /// <summary>Lauscht auf http://localhost:&lt;freier Port&gt;/ für Microsofts Rückmeldung</summary>
        private static HttpListener StartListener(out string redirect)
        {
            var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            int port = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();
            redirect = "http://localhost:" + port + "/";
            var listener = new HttpListener();
            listener.Prefixes.Add(redirect);
            listener.Start();
            return listener;
        }

        // Rückmeldung des Browsers, die noch offen gehalten wird: Folgt ein weiterer Schritt (Freigabe, erneute Anmeldung), wird
        // derselbe Tab dorthin umgeleitet statt ein neues Fenster zu öffnen; sonst bekommt er die Abschlussseite
        private static readonly object BrowserSync = new object();
        private static HttpListenerContext _pending;
        private static HttpListener _pendingListener;
        private static bool _pendingConsent;

        private static bool IsPending(HttpListener listener)
        {
            lock (BrowserSync) return _pendingListener == listener;
        }

        /// <summary>Microsoft-Seite öffnen: im wartenden Tab per Umleitung, sonst im Standardbrowser</summary>
        private static void OpenInBrowser(string url)
        {
            lock (BrowserSync)
            {
                if (_pending != null)
                {
                    try
                    {
                        _pending.Response.Redirect(url);
                        _pending.Response.Close();
                    }
                    catch (Exception ex)
                    {
                        Log.Warn("Umleitung im Browser nicht möglich: " + ex.Message);
                        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                    }
                    ClosePending(c =>
                    {
                        c.Response.Redirect(url);
                        c.Response.Close();
                    });
                    return;
                }
            }
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }

        /// <summary>Wartenden Browser-Tab mit der Abschlussseite beantworten (Erfolg oder Fehlermeldung)</summary>
        /// <summary>Browser-Tab nach einem unerwarteten Fehler beantworten: ohne Fehlertext, die Einzelheiten zeigt KeePass</summary>
        internal static void FinishBrowserFailed()
        {
            FinishBrowser(false, Text.T("Die Anmeldung ist fehlgeschlagen. Den Grund zeigt KeePass an.", "Sign-in failed. KeePass shows the reason."));
        }

        internal static void FinishBrowser(bool ok, string error)
        {
            lock (BrowserSync)
            {
                if (_pending == null) return;
                try
                {
                    Respond(_pending, ok, error, _pendingConsent);
                }
                catch (Exception ex)
                {
                    Log.Warn("Browser-Seite nicht beantwortet: " + ex.Message);
                }
                bool consent = _pendingConsent;
                ClosePending(c => Respond(c, ok, error, consent));
            }
        }

        /// <param name="repeat">Antwort auf erneute Aufrufe derselben Adresse (Neuladen, Vorabruf, Umleitungen des
        /// Microsoft-Kontos) – eine Minute lang, sonst sieht der Browser „Verbindung verweigert“</param>
        private static void ClosePending(Action<HttpListenerContext> repeat)
        {
            var listener = _pendingListener;
            _pending = null;
            _pendingListener = null;
            Task.Run(async () =>
            {
                var until = DateTime.UtcNow.AddMinutes(1);
                try
                {
                    while (DateTime.UtcNow < until)
                    {
                        var t = listener.GetContextAsync();
                        if (await Task.WhenAny(t, Task.Delay(until - DateTime.UtcNow)) != t) break;
                        Log.Info("Browser ruft die Rückmeldung erneut auf");
                        try
                        {
                            repeat(t.Result);
                        }
                        catch (Exception ex)
                        {
                            Log.Warn("Erneuter Aufruf nicht beantwortet: " + ex.Message);
                        }
                    }
                }
                catch (Exception)
                {
                    // Listener geschlossen
                }
                finally
                {
                    listener.Close();
                }
            });
        }

        /// <summary>Öffnet die Microsoft-Seite und wartet auf deren Rückmeldung; der Tab bleibt bis zum nächsten Schritt offen</summary>
        private static async Task<System.Collections.Specialized.NameValueCollection> WaitForAnswer(HttpListener listener, string url,
            Func<System.Collections.Specialized.NameValueCollection, bool> isAnswer, bool consent, CancellationToken cancel)
        {
            OpenInBrowser(url);
            while (true)
            {
                var contextTask = listener.GetContextAsync();
                var done = await Task.WhenAny(contextTask, Task.Delay(Timeout.Infinite, cancel));
                if (done != contextTask) throw new OperationCanceledException(cancel);
                var ctx = contextTask.Result;
                var q = System.Web.HttpUtility.ParseQueryString(ctx.Request.Url.Query);
                if (!isAnswer(q))
                {
                    ctx.Response.StatusCode = 404;
                    ctx.Response.Close();
                    continue;
                }
                bool ok = q["error"] == null;
                string error = q["error_description"] ?? q["error"];
                lock (BrowserSync)
                {
                    FinishBrowser(false, null);
                    _pending = ctx;
                    _pendingListener = listener;
                    _pendingConsent = consent;
                }
                // ohne weiteren Schritt spätestens nach 20 Sekunden abschließen
                _ = Task.Delay(20000).ContinueWith(t =>
                {
                    lock (BrowserSync)
                        if (_pending == ctx) FinishBrowser(ok, error);
                });
                return q;
            }
        }

        private static void Respond(HttpListenerContext ctx, bool ok, string error, bool consent)
        {
            string title = !ok ? (consent ? Text.T("Freigabe nicht abgeschlossen", "Approval not completed") : Text.T("Anmeldung nicht abgeschlossen", "Sign-in not completed"))
                : consent ? Text.T("Freigegeben", "Approved") : Text.T("Angemeldet", "Signed in");
            string body = !ok ? WebUtility.HtmlEncode(error ?? "")
                : consent
                    ? Text.T("KeeLiveSync ist jetzt für deine Organisation freigegeben. Du kannst dieses Fenster schließen – die Anmeldung mit deinem Konto folgt gleich.",
                        "KeeLiveSync is now approved for your organization. You can close this window – signing in with your account follows next.")
                    : Text.T("KeeLiveSync ist jetzt mit deinem Microsoft-Konto verbunden. Du kannst dieses Fenster schließen und zu KeePass zurückkehren.",
                        "KeeLiveSync is now connected to your Microsoft account. You can close this window and return to KeePass.");
            string html = "<!doctype html><html><head><meta charset='utf-8'><title>KeeLiveSync</title><style>"
                          + "body{margin:0;font-family:'Segoe UI',system-ui,sans-serif;background:#f3f6f9;color:#1f2933;display:flex;align-items:center;justify-content:center;height:100vh}"
                          + ".card{background:#fff;border-radius:14px;box-shadow:0 8px 30px rgba(15,40,70,.12);padding:36px 44px;max-width:440px;text-align:center}"
                          + ".dot{width:64px;height:64px;border-radius:50%;margin:0 auto 18px;display:flex;align-items:center;justify-content:center;font-size:34px;color:#fff;background:"
                          + (ok ? "#12805c" : "#b3261e") + "}h1{font-size:22px;margin:0 0 10px}p{margin:0;line-height:1.5;color:#52606d}"
                          + "</style></head><body><div class='card'><div class='dot'>" + (ok ? "&#10003;" : "!") + "</div><h1>" + title
                          + "</h1><p>" + body + "</p></div></body></html>";
            byte[] page = Encoding.UTF8.GetBytes(html);
            ctx.Response.ContentType = "text/html; charset=utf-8";
            ctx.Response.OutputStream.Write(page, 0, page.Length);
            ctx.Response.Close();
        }

        private static async Task<Dictionary<string, object>> TokenRequest(Dictionary<string, string> form, string tenant)
        {
            var resp = await Http.PostAsync(Authority(tenant) + "token", new FormUrlEncodedContent(form)).ConfigureAwait(false);
            string body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
            var data = Json.Parse(body);
            if (!resp.IsSuccessStatusCode)
            {
                string err = data.Str("error");
                Log.Warn("Token-Anfrage " + (int)resp.StatusCode + ": " + err + " – " + data.Str("error_description"));
                // AADSTS50020 beim Erneuern: Die Organisation hat den Gast entfernt – eine neue Anmeldung hilft erst nach neuer Einladung
                if (err == "invalid_grant" && !string.IsNullOrEmpty(tenant) && (data.Str("error_description") ?? "").Contains("AADSTS50020"))
                    throw new SignInRequiredException(true);
                if (err == "invalid_grant" || err == "interaction_required")
                    throw new SignInRequiredException();
                throw new HttpRequestException("Token " + (int)resp.StatusCode + " " + err);
            }
            return data;
        }

        /// <summary>
        /// Organisation hinter einem SharePoint-Link: aus contoso-my.sharepoint.com bzw. contoso.sharepoint.com wird
        /// contoso.onmicrosoft.com, die Mandanten-ID steht im „issuer“ der öffentlichen OpenID-Konfiguration.
        /// Null, wenn der Link nicht zu SharePoint gehört oder Microsoft die Organisation nicht kennt.
        /// </summary>
        internal static async Task<Tuple<string, string>> ResolveTenant(string link)
        {
            Uri uri;
            if (!Uri.TryCreate(link, UriKind.Absolute, out uri)) return null;
            string host = uri.Host.ToLowerInvariant();
            if (!host.EndsWith(".sharepoint.com", StringComparison.Ordinal)) return null;
            string name = host.Substring(0, host.Length - ".sharepoint.com".Length);
            if (name.EndsWith("-my", StringComparison.Ordinal)) name = name.Substring(0, name.Length - 3);
            if (name.Length == 0 || name.Contains(".")) return null;
            try
            {
                var resp = await Http.GetAsync("https://login.microsoftonline.com/" + name + ".onmicrosoft.com/v2.0/.well-known/openid-configuration").ConfigureAwait(false);
                if (!resp.IsSuccessStatusCode)
                {
                    Log.Warn("Organisation „" + name + "“ nicht gefunden (" + (int)resp.StatusCode + ")");
                    return null;
                }
                var m = System.Text.RegularExpressions.Regex.Match(Json.Parse(await resp.Content.ReadAsStringAsync().ConfigureAwait(false)).Str("issuer") ?? "",
                    @"^https://login\.microsoftonline\.com/([0-9a-f-]{36})/");
                if (!m.Success) return null;
                string display = await BrandName(name + ".onmicrosoft.com").ConfigureAwait(false) ?? name;
                Log.Info("Organisation „" + display + "“: Mandant " + m.Groups[1].Value);
                return Tuple.Create(m.Groups[1].Value, display);
            }
            catch (Exception ex)
            {
                Log.Warn("Organisation „" + name + "“ nicht ermittelbar: " + ex.Message);
                return null;
            }
        }

        /// <summary>
        /// Anzeigename der Organisation vor der Anmeldung („FederationBrandName“ von Microsofts Anmeldedienst, den auch die
        /// Microsoft-Anmeldeseite nutzt; nicht offiziell dokumentiert, daher nur als Zusatz). Gesendet wird eine
        /// Platzhalteradresse der Domain, keine Benutzerdaten. Null, wenn nicht verfügbar.
        /// </summary>
        private static async Task<string> BrandName(string domain)
        {
            try
            {
                var resp = await Http.GetAsync("https://login.microsoftonline.com/getuserrealm.srf?json=1&login=" + Uri.EscapeDataString("user@" + domain)).ConfigureAwait(false);
                if (!resp.IsSuccessStatusCode) return null;
                string brand = Json.Parse(await resp.Content.ReadAsStringAsync().ConfigureAwait(false)).Str("FederationBrandName");
                return string.IsNullOrWhiteSpace(brand) ? null : brand.Trim();
            }
            catch (Exception ex)
            {
                Log.Info("Name der Organisation nicht abrufbar: " + ex.Message);
                return null;
            }
        }

        internal static void ForgetAccessToken(string accountId)
        {
            lock (Sync) AccessTokens.Remove(accountId);
        }

        /// <summary>Gültiges Zugriffstoken; erneuert es still über den Refresh-Token, wenn es bald abläuft</summary>
        internal static async Task<string> AccessToken(string accountId)
        {
            SemaphoreSlim gate;
            lock (Sync)
            {
                Tuple<string, DateTime> cached;
                if (AccessTokens.TryGetValue(accountId, out cached) && cached.Item2 > DateTime.UtcNow) return cached.Item1;
                if (!RefreshLocks.TryGetValue(accountId, out gate)) RefreshLocks[accountId] = gate = new SemaphoreSlim(1, 1);
            }
            await gate.WaitAsync().ConfigureAwait(false);
            try
            {
                lock (Sync)
                {
                    Tuple<string, DateTime> cached;
                    if (AccessTokens.TryGetValue(accountId, out cached) && cached.Item2 > DateTime.UtcNow) return cached.Item1;
                }
                string rt = LoadRefreshToken(accountId);
                if (rt == null) throw new SignInRequiredException();
                Dictionary<string, object> tokens;
                try
                {
                    tokens = await TokenRequest(new Dictionary<string, string>
                    {
                        { "client_id", ClientId }, { "grant_type", "refresh_token" }, { "refresh_token", rt }, { "scope", Scopes }
                    }, TenantOf(accountId)).ConfigureAwait(false);
                }
                catch (SignInRequiredException ex) when (ex.GuestRemoved)
                {
                    lock (Sync) RemovedGuests.Add(accountId);
                    throw;
                }
                string newRt = tokens.Str("refresh_token");
                if (!string.IsNullOrEmpty(newRt)) SaveRefreshToken(accountId, newRt);
                string at = tokens.Str("access_token");
                lock (Sync) AccessTokens[accountId] = Tuple.Create(at, DateTime.UtcNow.AddSeconds(tokens.Long("expires_in") - 300));
                Log.Debug("Zugriffstoken erneuert für " + Log.Short(accountId) + ", gültig " + tokens.Long("expires_in") + " s");
                return at;
            }
            finally
            {
                gate.Release();
            }
        }
    }

    /// <summary>Refresh-Token fehlt, abgelaufen oder widerrufen: erneute Anmeldung nötig</summary>
    internal sealed class SignInRequiredException : Exception
    {
        /// <summary>Die Organisation hat das Gastkonto entfernt (AADSTS50020)</summary>
        public readonly bool GuestRemoved;

        public SignInRequiredException(bool guestRemoved = false)
            : base(guestRemoved
                ? Text.T("Das Konto ist bei der Organisation nicht mehr als Gast eingetragen.", "The account is no longer registered as a guest at the organization.")
                : Text.T("Bitte erneut bei Microsoft anmelden.", "Please sign in to Microsoft again."))
        {
            GuestRemoved = guestRemoved;
        }
    }
}
