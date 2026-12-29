using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace WuKong_Saved_Backup_Recover
{
    // Only an ordered list of identifiers is persisted. A saved identifier is never
    // used as a filesystem path or as a source for a restore or delete operation.
    public sealed class ManualOrder
    {
        static readonly StringComparer Same = StringComparer.OrdinalIgnoreCase;
        const long MaxBytes = 32L * 1024 * 1024;
        readonly string scope;
        List<string> saved = new List<string>();
        public string FilePath { get; private set; }
        public bool HasSavedOrder { get { return saved.Count != 0; } }

        public ManualOrder(SlotStore store, string directory) : this(store, directory, true) { }

        internal ManualOrder(SlotStore store, string directory, bool read)
        {
            if (store == null) throw new ArgumentNullException("store");
            if (String.IsNullOrEmpty(directory) || !Path.IsPathRooted(directory))
                throw new IOException("找不到本机排序设置目录。");
            string id = Path.GetFullPath(store.Home).ToUpperInvariant() + "\n" + store.Account.ToUpperInvariant();
            using (var hash = SHA256.Create())
                scope = BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(id))).Replace("-", "");
            FilePath = Path.Combine(directory, scope + ".xml");
            if (read) Load();
        }

        // The folder name contains the original timestamp and any duplicate suffix.
        // Kind disambiguates identical folder names in the three backup areas.
        static string Key(BackupSet item) { return item.Kind + "/" + item.Name; }

        void Load()
        {
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null, MaxCharactersInDocument = MaxBytes };
            XElement root;
            try
            {
                using (var stream = new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    if (stream.Length > MaxBytes) throw new InvalidDataException("排序文件过大。");
                    using (var reader = XmlReader.Create(stream, settings)) root = XElement.Load(reader);
                }
            }
            catch (FileNotFoundException) { return; }
            catch (DirectoryNotFoundException) { return; }
            if (root.Name != "ManualOrder" || (string)root.Attribute("version") != "1" ||
                (string)root.Attribute("scope") != scope)
                throw new InvalidDataException("手动顺序的版本、目录或账号不符。");
            var seen = new HashSet<string>(Same);
            foreach (var entry in root.Elements())
            {
                string id = entry.Value;
                if (entry.Name != "Item" || entry.HasElements || id.Length > 1024 ||
                    !(id.StartsWith("Manual/", StringComparison.Ordinal) ||
                      id.StartsWith("Legacy/", StringComparison.Ordinal) ||
                      id.StartsWith("Auto/", StringComparison.Ordinal)) || !seen.Add(id))
                    throw new InvalidDataException("手动顺序中含有重复或无效的记录。");
                saved.Add(id);
            }
        }

        // Stage beside the destination. Do not change the live order until the
        // temporary file has been flushed and atomically committed.
        void Commit(List<string> next)
        {
            string folder = Path.GetDirectoryName(FilePath);
            Directory.CreateDirectory(folder);
            string temp = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".tmp");
            var root = new XElement("ManualOrder", new XAttribute("version", "1"),
                new XAttribute("scope", scope), next.Select(id => new XElement("Item", id)));
            bool created = false;
            try
            {
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    created = true;
                    root.Save(stream, SaveOptions.DisableFormatting);
                    if (stream.Length > MaxBytes) throw new IOException("手动排序记录过多，未覆盖原顺序。");
                    stream.Flush(true);
                }
                if (File.Exists(FilePath)) File.Replace(temp, FilePath, null);
                else File.Move(temp, FilePath);
                created = false;
                saved = next;
            }
            finally
            {
                if (created) try { File.Delete(temp); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }

        public void Reset()
        {
            // An empty, valid profile is also a way to replace a damaged profile after confirmation.
            Commit(new List<string>());
        }

        public void Rename(BackupSet before, BackupSet after)
        {
            int index = saved.FindIndex(id => Same.Equals(id, Key(before)));
            if (index < 0 || Key(before) == Key(after)) return;
            var next = new List<string>(saved);
            // The new name may previously have belonged to a removed folder.
            next[index] = Key(after);
            for (int i = next.Count - 1; i >= 0; --i)
                if (i != index && Same.Equals(next[i], Key(after))) next.RemoveAt(i);
            Commit(next);
        }

        internal void Forget(BackupSet item)
        {
            var next = saved.Where(id => !Same.Equals(id, Key(item))).ToList();
            if (next.Count != saved.Count) Commit(next);
        }

        internal List<BackupList.Row> Rows(IEnumerable<BackupSet> catalog)
        {
            var route = BackupList.OrderedRows(catalog, BackupOrder.Route);
            if (saved.Count == 0 || route.Count < 2) return route;

            // Preserve the relative order of surviving rows. Attach new runs to
            // their preceding route neighbour, or just before the first neighbour.
            var known = new HashSet<string>(saved, Same);
            var runs = new Dictionary<string, List<BackupList.Row>>(Same);
            var run = new List<BackupList.Row>();
            foreach (var row in route)
            {
                string id = Key(row.Set);
                if (known.Contains(id))
                {
                    if (runs.Count > 0) run = new List<BackupList.Row>();
                    // A case-sensitive volume can expose conflicting Windows keys.
                    // Keep both rows visible. MoveRows will refuse an ambiguous save.
                    if (runs.ContainsKey(id)) return route;
                    runs.Add(id, run);
                }
                run.Add(row);
            }
            if (runs.Count == 0) return route;
            var result = new List<BackupList.Row>(route.Count);
            foreach (string key in saved)
                if (runs.TryGetValue(key, out run)) result.AddRange(run);
            return result;
        }

        public List<BackupSet> Arrange(IEnumerable<BackupSet> catalog, string kind, string query)
        {
            return BackupList.FilterRows(Rows(catalog), kind, query).Select(r => r.Set).ToList();
        }

        // Return the final index after removing the source row and inserting
        // above or below the hovered row. Both inputs are visible-list indices.
        public static int DropIndex(int from, int target, bool after)
        {
            int insert = target + (after ? 1 : 0);
            return insert > from ? insert - 1 : insert;
        }

        public void Move(IEnumerable<BackupSet> catalog, string kind, string query, int from, int to)
        {
            var rows = Rows(catalog);
            MoveRows(rows, BackupList.FilterRows(rows, kind, query), from, to);
        }

        // Replace only visible positions in the complete order. Hidden rows keep
        // their exact indices, even when a search and a category are both active.
        internal List<BackupList.Row> MoveRows(List<BackupList.Row> full, List<BackupList.Row> visible, int from, int to)
        {
            if (from < 0 || from >= visible.Count) throw new ArgumentOutOfRangeException("from");
            if (to < 0 || to >= visible.Count) throw new ArgumentOutOfRangeException("to");
            if (from == to) return full;
            var changed = new List<BackupList.Row>(visible);
            var moving = changed[from];
            changed.RemoveAt(from);
            changed.Insert(to, moving);
            var next = new List<BackupList.Row>(full);
            int index = 0;
            for (int i = 0; i < full.Count && index < visible.Count; i++)
                if (Object.ReferenceEquals(full[i], visible[index])) next[i] = changed[index++];
            if (index != visible.Count) throw new InvalidOperationException("列表已变化，请重新选择备份。");
            var keys = next.Select(r => Key(r.Set)).ToList();
            if (new HashSet<string>(keys, Same).Count != keys.Count)
                throw new InvalidDataException("存在无法区分的同名备份，未更改顺序。");
            Commit(keys);
            return next;
        }
    }
}
