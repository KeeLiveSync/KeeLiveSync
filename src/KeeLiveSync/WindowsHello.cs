using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using KeePassLib.Keys;
using KeePassLib.Security;
using Microsoft.Win32.SafeHandles;

namespace KeeLiveSync
{
    /// <summary>Windows Hello steht nicht zur Verfügung oder wurde abgebrochen</summary>
    internal sealed class HelloException : Exception
    {
        internal bool Cancelled { get; private set; }
        /// <summary>Fehlercode von Windows (HRESULT) oder 0</summary>
        internal int Code { get; private set; }

        internal HelloException(string message, bool cancelled = false, int code = 0) : base(message)
        {
            Cancelled = cancelled;
            Code = code;
        }
    }

    /// <summary>
    /// Tresor für Hauptschlüssel verknüpfter Datenbanken, geschützt mit Windows Hello.
    /// Der Windows-Hello-Schlüssel des Windows-Kontos (gerätegebunden, Microsoft Passport Key Storage Provider; Entschlüsseln
    /// verlangt Gesicht, Fingerabdruck oder PIN) verschlüsselt einen zufälligen Tresorschlüssel; der Tresorschlüssel
    /// verschlüsselt die Hauptschlüssel aller Datenbanken (AES-256-CBC + HMAC-SHA256). Eine Windows-Hello-Bestätigung
    /// gibt damit alle Datenbanken frei. Ablage: Windows-Anmeldeinformationsverwaltung („KeeLiveSync/Hello/…“), nur
    /// auf diesem Gerät. Nach dem Vorbild von KeePassWinHello (github.com/sirAndros/KeePassWinHello, MIT-Lizenz).
    /// </summary>
    internal static class WindowsHello
    {
        private const string Prefix = "KeeLiveSync/Hello/";
        private const string VaultTarget = Prefix + "Vault";
        private const int VaultKeySize = 32;

        /// <summary>Tresorschlüssel nach einer Windows-Hello-Bestätigung, solange eine verknüpfte Datenbank entsperrt ist</summary>
        private static ProtectedBinary _vaultKey;

        #region Windows Hello (CNG, Microsoft Passport Key Storage Provider)

        private const string NgcProvider = "Microsoft Passport Key Storage Provider";
        private const string NcryptWindowHandle = "HWND Handle";
        private const string NcryptUseContext = "Use Context";
        private const string NcryptPinCacheIsGestureRequired = "PinCacheIsGestureRequired";
        private const int PadPkcs1 = 0x2;
        private const int NteUserCancelled = unchecked((int)0x80090036);
        private const int NteNoKey = unchecked((int)0x8009000D);
        private const int NteBadData = unchecked((int)0x80090005);
        private const int NteBadKeyset = unchecked((int)0x80090016);
        private const int WinbioInvalidTicket = unchecked((int)0x80098044);
        private const int WinbioDataProtectionFailure = unchecked((int)0x80098046);
        private const int ErrorCancelled = unchecked((int)0x800704C7);

        [DllImport("cryptngc.dll", CharSet = CharSet.Unicode)]
        private static extern int NgcGetDefaultDecryptionKeyName(string sid, int reserved1, int reserved2, out string keyName);

        [DllImport("ncrypt.dll", CharSet = CharSet.Unicode)]
        private static extern int NCryptOpenStorageProvider(out SafeNCryptProviderHandle provider, string providerName, int flags);

        [DllImport("ncrypt.dll", CharSet = CharSet.Unicode)]
        private static extern int NCryptOpenKey(SafeNCryptProviderHandle provider, out SafeNCryptKeyHandle key, string keyName, int legacyKeySpec, CngKeyOpenOptions flags);

        [DllImport("ncrypt.dll", CharSet = CharSet.Unicode)]
        private static extern int NCryptSetProperty(SafeNCryptHandle handle, string property, string input, int inputSize, CngPropertyOptions flags);

        [DllImport("ncrypt.dll", CharSet = CharSet.Unicode)]
        private static extern int NCryptSetProperty(SafeNCryptHandle handle, string property, byte[] input, int inputSize, CngPropertyOptions flags);

        [DllImport("ncrypt.dll")]
        private static extern int NCryptEncrypt(SafeNCryptKeyHandle key, byte[] input, int inputSize, IntPtr padding, byte[] output, int outputSize, out int resultSize, int flags);

        [DllImport("ncrypt.dll")]
        private static extern int NCryptDecrypt(SafeNCryptKeyHandle key, byte[] input, int inputSize, IntPtr padding, byte[] output, int outputSize, out int resultSize, int flags);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string className, string windowName);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        private static readonly Lazy<string> Sid = new Lazy<string>(() => WindowsIdentity.GetCurrent().User.ToString());

        /// <summary>
        /// Name des Windows-Hello-Schlüssels des Windows-Kontos. Ein eigener, dauerhaft angelegter Schlüssel scheitert auf
        /// manchen Geräten mit WINBIO_E_INVALID_TICKET (0x80098044) beim Anlegen oder Entschlüsseln
        /// (KeePassWinHello-Issues #113, #118, #120); der Kontoschlüssel ist davon nicht betroffen.
        /// </summary>
        private static string KeyName
        {
            get
            {
                string name;
                Check(NgcGetDefaultDecryptionKeyName(Sid.Value, 0, 0, out name), "NgcGetDefaultDecryptionKeyName");
                if (string.IsNullOrEmpty(name)) throw new HelloException(Text.T("Windows Hello ist auf diesem Gerät nicht verfügbar.", "Windows Hello is not available on this device."));
                return name;
            }
        }

        private static void Check(int status, string what)
        {
            if (status >= 0) return;
            if (status == NteUserCancelled || status == ErrorCancelled)
                throw new HelloException(Text.T("Windows Hello wurde abgebrochen.", "Windows Hello was cancelled."), true);
            throw new HelloException(what + " 0x" + status.ToString("X8"), code: status);
        }

        /// <summary>Windows Hello ist eingerichtet und nutzbar (nicht in einer Remotedesktop-Sitzung)</summary>
        internal static bool Available
        {
            get
            {
                if (SystemInformation.TerminalServerSession) return false;
                if (Environment.OSVersion.Version.Major < 10) return false;
                try
                {
                    string name;
                    return NgcGetDefaultDecryptionKeyName(Sid.Value, 0, 0, out name) >= 0 && !string.IsNullOrEmpty(name);
                }
                catch (Exception)
                {
                    return false;
                }
            }
        }

        private static SafeNCryptKeyHandle OpenKey(bool silent)
        {
            SafeNCryptProviderHandle provider;
            Check(NCryptOpenStorageProvider(out provider, NgcProvider, 0), "NCryptOpenStorageProvider");
            using (provider)
            {
                SafeNCryptKeyHandle key;
                int status = NCryptOpenKey(provider, out key, KeyName, 0, silent ? CngKeyOpenOptions.Silent : CngKeyOpenOptions.None);
                if (status == NteNoKey) throw new HelloException(Text.T("Windows Hello ist auf diesem Gerät nicht verfügbar.", "Windows Hello is not available on this device."));
                Check(status, "NCryptOpenKey");
                return key;
            }
        }



        private static void SetContext(SafeNCryptKeyHandle key, IWin32Window owner, string message)
        {
            if (owner != null && owner.Handle != IntPtr.Zero)
            {
                byte[] hwnd = IntPtr.Size == 8 ? BitConverter.GetBytes(owner.Handle.ToInt64()) : BitConverter.GetBytes(owner.Handle.ToInt32());
                int status = NCryptSetProperty(key, NcryptWindowHandle, hwnd, hwnd.Length, CngPropertyOptions.None);
                if (status != NteBadData) Check(status, "HWND Handle");
            }
            if (!string.IsNullOrEmpty(message))
                Check(NCryptSetProperty(key, NcryptUseContext, message, (message.Length + 1) * 2, CngPropertyOptions.None), "Use Context");
        }

        /// <summary>Windows-Hello-Abfrage nach vorn holen (sie öffnet sich sonst manchmal hinter KeePass)</summary>
        private static void WithPromptInFront(Action action)
        {
            using (var cts = new CancellationTokenSource())
            {
                var token = cts.Token;
                Task.Run(() =>
                {
                    // bis zu 10 Sekunden: die Abfrage erscheint je nach Gerät mit Verzögerung
                    for (int i = 0; i < 100 && !token.IsCancellationRequested; i++)
                    {
                        var hwnd = FindWindow("Credential Dialog Xaml Host", null);
                        if (hwnd != IntPtr.Zero)
                        {
                            SetForegroundWindow(hwnd);
                            return;
                        }
                        Thread.Sleep(100);
                    }
                }, token);
                try
                {
                    action();
                }
                finally
                {
                    cts.Cancel();
                }
            }
        }

        #endregion

        #region Tresorschlüssel

        /// <summary>Tresorschlüssel bereits freigegeben (keine weitere Windows-Hello-Abfrage nötig)</summary>
        internal static bool Unlocked
        {
            get { return _vaultKey != null; }
        }

        /// <summary>Tresorschlüssel aus dem Speicher entfernen (alle verknüpften Datenbanken gesperrt oder geschlossen)</summary>
        internal static void Forget()
        {
            if (_vaultKey != null) Log.Debug("Windows-Hello-Tresor wieder verschlossen");
            _vaultKey = null;
        }

        /// <summary>
        /// Tresorschlüssel bereitstellen: aus dem Speicher, sonst nach Windows-Hello-Bestätigung. Gibt es noch keinen
        /// Tresor, entsteht ein neuer Tresorschlüssel ohne Abfrage (Verschlüsseln braucht nur den öffentlichen Schlüssel).
        /// </summary>
        internal static void Unlock(IWin32Window owner, string message)
        {
            if (_vaultKey != null) return;
            if (!Available) throw new HelloException(Text.T("Windows Hello ist auf diesem Gerät nicht verfügbar.", "Windows Hello is not available on this device."));
            byte[] stored = Credentials.Read(VaultTarget);
            if (stored == null)
            {
                Create();
                return;
            }
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    Decrypt(stored, owner, message);
                    return;
                }
                catch (HelloException ex) when (ex.Code == WinbioInvalidTicket || ex.Code == WinbioDataProtectionFailure)
                {
                    // vorübergehender Fehler der Windows-Hello-Bestätigung: einmal erneut fragen
                    if (attempt >= 2) throw;
                    Log.Warn("Windows Hello erneut (" + ex.Message + ")");
                }
                catch (HelloException ex) when (ex.Code == NteBadData || ex.Code == NteBadKeyset || ex.Code == NteNoKey)
                {
                    // Windows Hello wurde neu eingerichtet: gespeicherte Schlüssel sind wertlos, neuer Tresor
                    Log.Warn("Windows-Hello-Tresor nicht mehr lesbar, alle gespeicherten Schlüssel werden entfernt (" + ex.Message + ")");
                    Credentials.DeleteAll(Prefix);
                    Create();
                    return;
                }
            }
        }

        private static void Create()
        {
            Credentials.DeleteAll(Prefix);
            var fresh = new byte[VaultKeySize];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(fresh);
            try
            {
                using (var key = OpenKey(true))
                {
                    int size;
                    Check(NCryptEncrypt(key, fresh, fresh.Length, IntPtr.Zero, null, 0, out size, PadPkcs1), "NCryptEncrypt");
                    var encrypted = new byte[size];
                    Check(NCryptEncrypt(key, fresh, fresh.Length, IntPtr.Zero, encrypted, encrypted.Length, out size, PadPkcs1), "NCryptEncrypt");
                    Credentials.Write(VaultTarget, encrypted);
                }
                _vaultKey = new ProtectedBinary(true, fresh);
                Log.Info("Windows-Hello-Tresor angelegt");
            }
            finally
            {
                Array.Clear(fresh, 0, fresh.Length);
            }
        }

        private static void Decrypt(byte[] stored, IWin32Window owner, string message)
        {
            using (var key = OpenKey(false))
            {
                SetContext(key, owner, message);
                byte[] pin = BitConverter.GetBytes(1);
                Check(NCryptSetProperty(key, NcryptPinCacheIsGestureRequired, pin, pin.Length, CngPropertyOptions.None), "PinCacheIsGestureRequired");
                var plain = new byte[stored.Length * 2];
                int size = 0;
                try
                {
                    WithPromptInFront(() => Check(NCryptDecrypt(key, stored, stored.Length, IntPtr.Zero, plain, plain.Length, out size, PadPkcs1), "NCryptDecrypt"));
                    if (size != VaultKeySize) throw new HelloException("Vault key size " + size, code: NteBadData);
                    var vk = new byte[VaultKeySize];
                    Array.Copy(plain, vk, VaultKeySize);
                    _vaultKey = new ProtectedBinary(true, vk);
                    Array.Clear(vk, 0, vk.Length);
                    Log.Debug("Windows-Hello-Tresor geöffnet");
                }
                finally
                {
                    Array.Clear(plain, 0, plain.Length);
                }
            }
        }

        #endregion

        #region Hauptschlüssel je Datenbank

        internal static bool Has(Link link)
        {
            return Credentials.Exists(Prefix + link.Key);
        }

        /// <summary>Hauptschlüssel ablegen; der Tresor muss offen sein (Unlock)</summary>
        internal static void Store(Link link, CompositeKey key)
        {
            if (_vaultKey == null) throw new InvalidOperationException("vault locked");
            byte[] plain = Serialize(key);
            try
            {
                Credentials.Write(Prefix + link.Key, Seal(link.Key, plain));
            }
            finally
            {
                Array.Clear(plain, 0, plain.Length);
            }
        }

        /// <summary>Hauptschlüssel lesen; null, wenn keiner abgelegt ist oder er nicht mehr lesbar ist</summary>
        internal static CompositeKey Load(Link link)
        {
            if (_vaultKey == null) throw new InvalidOperationException("vault locked");
            byte[] sealedData = Credentials.Read(Prefix + link.Key);
            if (sealedData == null) return null;
            byte[] plain = Open(link.Key, sealedData);
            if (plain == null)
            {
                Log.Warn("Gespeicherter Windows-Hello-Schlüssel nicht lesbar, wird entfernt: " + link.Name);
                Remove(link);
                return null;
            }
            try
            {
                return Deserialize(plain);
            }
            finally
            {
                Array.Clear(plain, 0, plain.Length);
            }
        }

        internal static void Remove(Link link)
        {
            Credentials.Delete(Prefix + link.Key);
        }

        /// <summary>Alle Einträge und den Tresor löschen (der Windows-Hello-Schlüssel des Kontos bleibt)</summary>
        internal static void RemoveAll()
        {
            Credentials.DeleteAll(Prefix);
            _vaultKey = null;
        }

        private static byte[] SubKey(string purpose)
        {
            byte[] vk = _vaultKey.ReadData();
            try
            {
                using (var h = new HMACSHA256(vk)) return h.ComputeHash(Encoding.UTF8.GetBytes("KeeLiveSync " + purpose));
            }
            finally
            {
                Array.Clear(vk, 0, vk.Length);
            }
        }

        /// <summary>Aufbau: Version (1) · IV (16) · verschlüsselte Daten · HMAC (32) über Verknüpfung, Version, IV und Daten</summary>
        private static byte[] Seal(string linkKey, byte[] plain)
        {
            byte[] enc = SubKey("enc"), mac = SubKey("mac");
            try
            {
                using (var aes = Aes.Create())
                {
                    aes.Key = enc;
                    aes.GenerateIV();
                    byte[] cipher;
                    using (var t = aes.CreateEncryptor()) cipher = t.TransformFinalBlock(plain, 0, plain.Length);
                    var body = new byte[1 + 16 + cipher.Length];
                    body[0] = 1;
                    Array.Copy(aes.IV, 0, body, 1, 16);
                    Array.Copy(cipher, 0, body, 17, cipher.Length);
                    byte[] tag = Tag(mac, linkKey, body);
                    return body.Concat(tag).ToArray();
                }
            }
            finally
            {
                Array.Clear(enc, 0, enc.Length);
                Array.Clear(mac, 0, mac.Length);
            }
        }

        private static byte[] Open(string linkKey, byte[] data)
        {
            if (data.Length < 1 + 16 + 16 + 32 || data[0] != 1) return null;
            byte[] enc = SubKey("enc"), mac = SubKey("mac");
            try
            {
                var body = new byte[data.Length - 32];
                Array.Copy(data, body, body.Length);
                byte[] tag = Tag(mac, linkKey, body);
                int diff = 0;
                for (int i = 0; i < 32; i++) diff |= tag[i] ^ data[body.Length + i];
                if (diff != 0) return null;
                using (var aes = Aes.Create())
                {
                    aes.Key = enc;
                    var iv = new byte[16];
                    Array.Copy(body, 1, iv, 0, 16);
                    aes.IV = iv;
                    using (var t = aes.CreateDecryptor()) return t.TransformFinalBlock(body, 17, body.Length - 17);
                }
            }
            catch (CryptographicException)
            {
                return null;
            }
            finally
            {
                Array.Clear(enc, 0, enc.Length);
                Array.Clear(mac, 0, mac.Length);
            }
        }

        private static byte[] Tag(byte[] macKey, string linkKey, byte[] body)
        {
            using (var h = new HMACSHA256(macKey))
            {
                byte[] id = Encoding.UTF8.GetBytes(linkKey);
                h.TransformBlock(id, 0, id.Length, null, 0);
                h.TransformFinalBlock(body, 0, body.Length);
                return h.Hash;
            }
        }

        private const byte KindData = 1, KindKeyFile = 2, KindUserAccount = 3;

        /// <summary>
        /// Bestandteile des Hauptschlüssels: Passwort und andere Schlüssel als ihr Schlüsselwert (KeePass bildet daraus
        /// denselben Hauptschlüssel), Schlüsseldatei nur als Pfad (die Datei bleibt nötig), Windows-Benutzerkonto als Merker
        /// </summary>
        private static byte[] Serialize(CompositeKey key)
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms, Encoding.UTF8))
            {
                var parts = key.UserKeys.ToList();
                w.Write((byte)1);
                w.Write(parts.Count);
                foreach (var part in parts)
                {
                    var file = part as KcpKeyFile;
                    if (file != null)
                    {
                        w.Write(KindKeyFile);
                        w.Write(file.Path ?? "");
                    }
                    else if (part is KcpUserAccount)
                    {
                        w.Write(KindUserAccount);
                    }
                    else
                    {
                        byte[] data = part.KeyData.ReadData();
                        var custom = part as KcpCustomKey;
                        w.Write(KindData);
                        // Schlüsselanbieter unter seinem Namen (KeePass merkt ihn sich so je Datenbank), sonst der Typ
                        w.Write(custom != null ? custom.Name : part.GetType().Name);
                        w.Write(data.Length);
                        w.Write(data);
                        Array.Clear(data, 0, data.Length);
                    }
                }
                w.Flush();
                return ms.ToArray();
            }
        }

        private static readonly FieldInfo PasswordKeyData = typeof(KcpPassword).GetField("m_pbKeyData", BindingFlags.Instance | BindingFlags.NonPublic);

        /// <summary>
        /// Hauptpasswort aus seinem Schlüsselwert (SHA-256 des Passworts) als KcpPassword: KeePass erkennt es dann als
        /// Hauptpasswort und merkt sich je Datenbank „Hauptpasswort“ statt eines Schlüsselanbieters. Das Passwort selbst
        /// wird nicht gespeichert und bleibt in diesem Objekt leer.
        /// </summary>
        private static IUserKey PasswordFromKeyData(byte[] keyData)
        {
            if (PasswordKeyData == null)
            {
                Log.Warn("KcpPassword.m_pbKeyData nicht gefunden – Hauptpasswort als Schlüsselwert");
                return new KcpCustomKey(typeof(KcpPassword).Name, keyData, false);
            }
            var password = (KcpPassword)FormatterServices.GetUninitializedObject(typeof(KcpPassword));
            PasswordKeyData.SetValue(password, new ProtectedBinary(true, keyData));
            return password;
        }

        private static CompositeKey Deserialize(byte[] data)
        {
            using (var r = new BinaryReader(new MemoryStream(data), Encoding.UTF8))
            {
                if (r.ReadByte() != 1) return null;
                int count = r.ReadInt32();
                var key = new CompositeKey();
                for (int i = 0; i < count; i++)
                {
                    byte kind = r.ReadByte();
                    if (kind == KindKeyFile) key.AddUserKey(new KcpKeyFile(r.ReadString()));
                    else if (kind == KindUserAccount) key.AddUserKey(new KcpUserAccount());
                    else if (kind == KindData)
                    {
                        string name = r.ReadString();
                        byte[] value = r.ReadBytes(r.ReadInt32());
                        key.AddUserKey(name == typeof(KcpPassword).Name ? PasswordFromKeyData(value) : new KcpCustomKey(name, value, false));
                        Array.Clear(value, 0, value.Length);
                    }
                    else return null;
                }
                return key;
            }
        }

        #endregion
    }

    /// <summary>Generische Einträge in der Windows-Anmeldeinformationsverwaltung (nur dieses Gerät)</summary>
    internal static class Credentials
    {
        private const int CredTypeGeneric = 1;
        private const int CredPersistLocalMachine = 2;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct Credential
        {
            public int Flags;
            public int Type;
            public IntPtr TargetName;
            public IntPtr Comment;
            public long LastWritten;
            public int CredentialBlobSize;
            public IntPtr CredentialBlob;
            public int Persist;
            public int AttributeCount;
            public IntPtr Attributes;
            public IntPtr TargetAlias;
            public IntPtr UserName;
        }

        [DllImport("advapi32.dll", EntryPoint = "CredReadW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CredRead(string target, int type, int flags, out IntPtr credential);

        [DllImport("advapi32.dll", EntryPoint = "CredWriteW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CredWrite(ref Credential credential, int flags);

        [DllImport("advapi32.dll", EntryPoint = "CredDeleteW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CredDelete(string target, int type, int flags);

        [DllImport("advapi32.dll", EntryPoint = "CredEnumerateW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CredEnumerate(string filter, int flags, out int count, out IntPtr credentials);

        [DllImport("advapi32.dll")]
        private static extern void CredFree(IntPtr buffer);

        internal static byte[] Read(string target)
        {
            IntPtr p;
            if (!CredRead(target, CredTypeGeneric, 0, out p)) return null;
            try
            {
                var c = (Credential)Marshal.PtrToStructure(p, typeof(Credential));
                var data = new byte[c.CredentialBlobSize];
                if (data.Length > 0) Marshal.Copy(c.CredentialBlob, data, 0, data.Length);
                return data;
            }
            finally
            {
                CredFree(p);
            }
        }

        internal static bool Exists(string target)
        {
            IntPtr p;
            if (!CredRead(target, CredTypeGeneric, 0, out p)) return false;
            CredFree(p);
            return true;
        }

        internal static void Write(string target, byte[] data)
        {
            var c = new Credential
            {
                Type = CredTypeGeneric,
                Persist = CredPersistLocalMachine,
                TargetName = Marshal.StringToCoTaskMemUni(target),
                UserName = Marshal.StringToCoTaskMemUni("KeeLiveSync"),
                CredentialBlobSize = data.Length,
                CredentialBlob = Marshal.AllocCoTaskMem(data.Length)
            };
            try
            {
                Marshal.Copy(data, 0, c.CredentialBlob, data.Length);
                if (!CredWrite(ref c, 0)) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            }
            finally
            {
                Marshal.Copy(new byte[data.Length], 0, c.CredentialBlob, data.Length);
                Marshal.FreeCoTaskMem(c.CredentialBlob);
                Marshal.FreeCoTaskMem(c.TargetName);
                Marshal.FreeCoTaskMem(c.UserName);
            }
        }

        internal static bool Delete(string target)
        {
            return CredDelete(target, CredTypeGeneric, 0);
        }

        /// <summary>Alle Einträge, deren Name mit prefix beginnt</summary>
        internal static List<string> List(string prefix)
        {
            var list = new List<string>();
            int count;
            IntPtr p;
            if (!CredEnumerate(prefix + "*", 0, out count, out p)) return list;
            try
            {
                for (int i = 0; i < count; i++)
                {
                    var item = Marshal.ReadIntPtr(p, i * IntPtr.Size);
                    var c = (Credential)Marshal.PtrToStructure(item, typeof(Credential));
                    string name = Marshal.PtrToStringUni(c.TargetName);
                    if (name != null && name.StartsWith(prefix, StringComparison.Ordinal)) list.Add(name);
                }
            }
            finally
            {
                CredFree(p);
            }
            return list;
        }

        internal static void DeleteAll(string prefix)
        {
            foreach (string name in List(prefix)) Delete(name);
        }
    }
}
