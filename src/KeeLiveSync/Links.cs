using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace KeeLiveSync
{
    /// <summary>Verknüpfung einer Cloud-Datei mit ihrer lokalen Cache-Kopie</summary>
    internal sealed class Link
    {
        public string AccountId { get; set; }
        public string DriveId { get; set; }
        public string ItemId { get; set; }
        public string Name { get; set; }
        public string OwnerName { get; set; }
        /// <summary>cTag der Cloud-Fassung, die in der Cache-Datei steckt</summary>
        public string CacheCTag { get; set; }
        /// <summary>Änderungszeit (UTC) der Cloud-Fassung, die CacheCTag beschreibt; Grundlage für übersprungene Versionen</summary>
        public DateTime CacheModified { get; set; }
        /// <summary>Cache enthält eigene Änderungen, die noch nicht hochgeladen sind</summary>
        public bool LocalDirty { get; set; }
        public DateTime LastSync { get; set; }
        public string LastRemoteBy { get; set; }
        /// <summary>Mit Windows Hello entsperren (Schlüssel liegt im Windows-Hello-Tresor)</summary>
        public bool HelloUnlock { get; set; }
        /// <summary>Nach Windows Hello wurde schon gefragt (oder es wurde ein- bzw. ausgeschaltet)</summary>
        public bool HelloAsked { get; set; }
        /// <summary>Änderungszeit des Hauptschlüssels beim Speichern für Windows Hello (neuer Hauptschlüssel → neu speichern)</summary>
        public DateTime HelloKeyChanged { get; set; }
        /// <summary>Automatisch entsperren, beim Start von KeePass und nach dem Sperren; sonst bleibt ihr Tab gesperrt (neue Verknüpfungen: an; null: noch nicht festgelegt, siehe QuickUnlock)</summary>
        public bool? StartOpen { get; set; }
        /// <summary>Platz in der Reihenfolge beim Start (kleiner = weiter vorne; die vorderste ist im Vordergrund)</summary>
        public int StartOrder { get; set; }

        public string Key
        {
            get { return Accounts.Hash(DriveId + "|" + ItemId); }
        }

        public string CachePath
        {
            get { return Path.Combine(Paths.Sub(Path.Combine("cache", Key)), Name); }
        }
    }

    /// <summary>Alle Verknüpfungen, gespeichert in %APPDATA%\KeeLiveSync\links.json</summary>
    internal static class Links
    {
        private static readonly object Sync = new object();
        private static List<Link> _list;

        private static string File_
        {
            get { return Path.Combine(Paths.Root, "links.json"); }
        }

        internal static List<Link> All
        {
            get
            {
                lock (Sync)
                {
                    if (_list == null)
                    {
                        try
                        {
                            _list = File.Exists(File_) ? Json.Parse<List<Link>>(File.ReadAllText(File_)) : new List<Link>();
                        }
                        catch (Exception ex)
                        {
                            Log.Error("Verknüpfungen nicht lesbar", ex);
                            _list = new List<Link>();
                        }
                    }
                    return _list.ToList();
                }
            }
        }

        /// <summary>Alle Verknüpfungen in der Reihenfolge beim Start</summary>
        internal static List<Link> Ordered
        {
            get { return All.OrderBy(l => l.StartOrder).ThenBy(l => l.Name, StringComparer.CurrentCultureIgnoreCase).ToList(); }
        }

        /// <summary>Verknüpfung in der Reihenfolge um delta Plätze verschieben</summary>
        internal static void Move(Link link, int delta)
        {
            var list = Ordered;
            int i = list.FindIndex(l => l.Key == link.Key);
            int j = i + delta;
            if (i < 0 || j < 0 || j >= list.Count) return;
            var item = list[i];
            list.RemoveAt(i);
            list.Insert(j, item);
            for (int n = 0; n < list.Count; n++)
            {
                if (list[n].StartOrder == n) continue;
                list[n].StartOrder = n;
                Upsert(list[n]);
            }
        }

        internal static Link ByPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            string full;
            try
            {
                full = Path.GetFullPath(path);
            }
            catch (Exception)
            {
                return null;
            }
            return All.FirstOrDefault(l => string.Equals(Path.GetFullPath(l.CachePath), full, StringComparison.OrdinalIgnoreCase));
        }

        internal static Link Get(string driveId, string itemId)
        {
            return All.FirstOrDefault(l => l.DriveId == driveId && l.ItemId == itemId);
        }

        internal static void Upsert(Link link)
        {
            lock (Sync)
            {
                All.ToString();
                _list.RemoveAll(l => l.Key == link.Key);
                _list.Add(link);
                Save();
            }
        }

        /// <summary>Verknüpfungen eines Kontos auf ein anderes umschreiben (neu eingeladener Gast hat eine neue ID)</summary>
        internal static int ReplaceAccount(string oldId, string newId)
        {
            int n = 0;
            lock (Sync)
            {
                foreach (var l in All.Where(l => l.AccountId == oldId))
                {
                    l.AccountId = newId;
                    n++;
                }
            }
            if (n > 0) Save();
            return n;
        }

        internal static void Save()
        {
            lock (Sync)
            {
                if (_list == null) return;
                string tmp = File_ + ".tmp";
                File.WriteAllText(tmp, Json.Write(_list));
                if (File.Exists(File_)) File.Replace(tmp, File_, null);
                else File.Move(tmp, File_);
            }
        }

        internal static void Remove(Link link)
        {
            lock (Sync)
            {
                All.ToString();
                _list.RemoveAll(l => l.Key == link.Key);
                Save();
            }
            WindowsHello.Remove(link);
        }
    }
}
