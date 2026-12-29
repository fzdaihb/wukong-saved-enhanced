using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace WuKong_Saved_Backup_Recover
{
    // These values also identify the options in the restore window.
    public enum BackupOrder { Newest, Oldest, NameAscending, NameDescending, Route, Manual }

    // Sorting has no file I/O. All operations still use the original BackupSet object.
    public static class BackupList
    {
        static readonly Regex Timestamp = new Regex(
            @"_(?<stamp>[0-9]{4}-[0-9]{2}-[0-9]{2}_[0-9]{2}-[0-9]{2}-[0-9]{2})(?: \((?<copy>[0-9]{1,9})\))?\z",
            RegexOptions.CultureInvariant);
        static readonly Regex SlotPrefix = new Regex(@"\A(?:第[0-9]{1,6}档|全部档位)_", RegexOptions.CultureInvariant);
        static readonly Regex Runs = new Regex(@"([0-9]+)", RegexOptions.CultureInvariant);
        static readonly CompareInfo Chinese = CultureInfo.GetCultureInfo("zh-CN").CompareInfo;

        internal sealed class Row
        {
            internal readonly BackupSet Set;
            internal readonly string Note, SlotLabel, TimestampSuffix;
            internal readonly DateTime When;
            internal readonly bool Fallback;
            internal readonly int Copy, RouteRank;
            internal readonly string[] Parts;
            // Per catalog row, never persisted. Sorting and file operations continue to use Set.
            int[] searchNodes;
            internal bool HasAlias(bool[] wanted)
            {
                if (wanted == null) return false;
                if (searchNodes == null) searchNodes = AliasSearch.InNote(Note);
                foreach (int id in searchNodes) if (wanted[id]) return true;
                return false;
            }

            internal Row(BackupSet set, bool matchRoute = false)
            {
                Set = set;
                string name = set.Name;
                TimestampSuffix = String.Empty;
                var ending = Timestamp.Match(name);
                DateTime dt;
                if (ending.Success && DateTime.TryParseExact(ending.Groups["stamp"].Value,
                        "yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out dt))
                {
                    // The original tools wrote a local wall-clock timestamp, not UTC.
                    When = DateTime.SpecifyKind(dt, DateTimeKind.Local);
                    TimestampSuffix = ending.Value;
                    name = name.Substring(0, ending.Index);
                    Copy = ending.Groups["copy"].Success ?
                        Int32.Parse(ending.Groups["copy"].Value, CultureInfo.InvariantCulture) : 1;
                }
                else
                {
                    When = set.Modified.ToLocalTime();
                    Copy = 1;
                    Fallback = true;
                }
                SlotLabel = (set.Kind == "Auto" ? "还原前 · " : "") + (set.SlotLabel ?? "待核对");
                // For a legacy folder, even "第2档_" may be part of the user-entered name.
                if (set.Kind != "Legacy")
                {
                    Match prefix = SlotPrefix.Match(name);
                    if (prefix.Success)
                    {
                        name = name.Substring(prefix.Length);
                    }
                }
                Note = String.IsNullOrWhiteSpace(name) ? "未命名" : name;
                Parts = Runs.Split(Note);
                RouteRank = matchRoute ? RouteOrder.Rank(Note) : Int32.MaxValue;
            }

            internal string DisplayTitle
            {
                get { return Copy > 1 ? Note + " (" + Copy + ")" : Note; }
            }

            internal string DisplayTime
            {
                get { return When.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + (Fallback ? " *" : ""); }
            }
        }

        public static string Title(BackupSet set) { return new Row(set).Note; }
        public static DateTime Time(BackupSet set) { return new Row(set).When; }

        // Split the text into alternating strings and digit runs. No integer parsing of user text.
        static int CompareNames(Row left, Row right)
        {
            string[] x = left.Parts, y = right.Parts;
            int limit = Math.Min(x.Length, y.Length);
            for (int i = 0; i < limit; ++i)
            {
                int delta;
                if (i % 2 == 0)
                {
                    delta = Chinese.Compare(x[i], y[i], CompareOptions.IgnoreCase);
                }
                else
                {
                    string a = x[i].TrimStart('0'), b = y[i].TrimStart('0');
                    delta = a.Length.CompareTo(b.Length);
                    if (delta == 0) delta = String.CompareOrdinal(a, b);
                }
                if (delta != 0) return delta;
            }
            return x.Length.CompareTo(y.Length);
        }

        // A multi-slot backup is still one selectable row. Group identical slot sets together.
        static int SlotGroup(int[] slots)
        {
            return slots.Length == 1 ? 0 : slots.Length > 1 ? 1 : 2;
        }

        static int CompareSlots(int[] x, int[] y)
        {
            int cmp = SlotGroup(x).CompareTo(SlotGroup(y));
            if (cmp != 0) return cmp;
            int limit = Math.Min(x.Length, y.Length);
            for (int i = 0; i < limit; i++)
            {
                cmp = x[i].CompareTo(y[i]);
                if (cmp != 0) return cmp;
            }
            return x.Length.CompareTo(y.Length);
        }

        static int CompareRows(Row x, Row y, BackupOrder order)
        {
            bool byName = order == BackupOrder.NameAscending || order == BackupOrder.NameDescending;
            int cmp;
            if (order == BackupOrder.Route)
            {
                cmp = CompareSlots(x.Set.SlotNumbers, y.Set.SlotNumbers);
                if (cmp != 0) return cmp;
                cmp = x.RouteRank.CompareTo(y.RouteRank);
                if (cmp != 0) return cmp;
                // Same slot and encounter: use the ascending timestamp and copy rules.
                // The unmatched tail is also chronological before merging.
                order = BackupOrder.Oldest;
            }
            if (byName)
            {
                cmp = order == BackupOrder.NameAscending ? CompareNames(x, y) : CompareNames(y, x);
                if (cmp != 0) return cmp;
                // Keep the latest progress first when the same note was used repeatedly.
                cmp = y.When.CompareTo(x.When);
            }
            else
            {
                cmp = order == BackupOrder.Oldest ? x.When.CompareTo(y.When) : y.When.CompareTo(x.When);
                if (cmp != 0) return cmp;
                cmp = CompareNames(x, y);
            }
            if (cmp != 0) return cmp;
            cmp = order == BackupOrder.Oldest ? x.Copy.CompareTo(y.Copy) : y.Copy.CompareTo(x.Copy);
            if (cmp != 0) return cmp;
            return String.CompareOrdinal(x.Set.Path, y.Set.Path);
        }

        // Process a single slot combination. On the timeline, a known encounter
        // is active from its first backup through its last. Prefer a gap inside
        // an encounter, then fall back to the furthest route step already reached.
        static void WeaveSlot(List<Row> rows, int start, int end)
        {
            const int unknown = Int32.MaxValue;
            if (rows[start].RouteRank == unknown || rows[end - 1].RouteRank != unknown)
                return;

            var group = rows.GetRange(start, end - start);
            var last = new Dictionary<int, DateTime>();
            foreach (var row in group)
            {
                if (row.RouteRank == unknown) break;
                last[row.RouteRank] = row.When; // already ascending within each encounter
            }

            var active = new SortedSet<int>();
            var ordered = new SortedDictionary<int, List<Row>>();
            int reached = 0; // before the first known encounter
            // Stable ordering retains known-before-unknown ties and the existing
            // name, duplicate number and path order within each second.
            foreach (var row in group.OrderBy(r => r.When))
            {
                int rank = row.RouteRank;
                if (rank != unknown)
                {
                    reached = Math.Max(reached, rank);
                    active.Add(rank);
                }
                else
                {
                    // Overlapping intervals use the furthest active route step.
                    while (active.Count > 0 && last[active.Max] < row.When)
                        active.Remove(active.Max);
                    rank = active.Count > 0 ? active.Max : reached;
                }
                List<Row> bucket;
                if (!ordered.TryGetValue(rank, out bucket))
                    ordered.Add(rank, bucket = new List<Row>());
                bucket.Add(row);
            }

            int write = start;
            foreach (var bucket in ordered.Values)
                foreach (var row in bucket) rows[write++] = row;
        }

        static void WeaveByTime(List<Row> rows)
        {
            int start = 0;
            while (start < rows.Count)
            {
                int end = start + 1;
                int[] slots = rows[start].Set.SlotNumbers;
                while (end < rows.Count && CompareSlots(slots, rows[end].Set.SlotNumbers) == 0)
                    ++end;
                WeaveSlot(rows, start, end);
                start = end;
            }
        }

        // Sort and parse titles only when the catalog or order changes.
        internal static List<Row> OrderedRows(IEnumerable<BackupSet> items, BackupOrder order)
        {
            // Without a saved profile the manual view starts from the existing route.
            if (order == BackupOrder.Manual) order = BackupOrder.Route;
            var rows = items.Select(item => new Row(item, order == BackupOrder.Route)).ToList();
            rows.Sort((x, y) => CompareRows(x, y, order));
            if (order == BackupOrder.Route) WeaveByTime(rows);
            return rows;
        }

        internal static List<Row> FilterRows(IEnumerable<Row> ordered, string kind, string query)
        {
            // Keep literal matches. Expand only recognized search terms, once per keystroke.
            string term = (query ?? String.Empty).Trim();
            bool[] wanted = AliasSearch.ForQuery(term);
            return ordered.Where(row =>
                (String.IsNullOrEmpty(kind) || row.Set.Kind == kind ||
                    (kind == "User" && row.Set.IsUserBackup)) &&
                (term.Length == 0 || row.DisplayTitle.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    row.HasAlias(wanted)))
                .ToList();
        }

        public static List<BackupSet> Arrange(IEnumerable<BackupSet> items, string kind, BackupOrder order)
        {
            return Arrange(items, kind, order, String.Empty);
        }

        public static List<BackupSet> Arrange(IEnumerable<BackupSet> items, string kind, BackupOrder order, string query)
        {
            return FilterRows(OrderedRows(items, order), kind, query).Select(row => row.Set).ToList();
        }

        public static int FindIndex(IList<BackupSet> items, string path)
        {
            if (String.IsNullOrEmpty(path)) return -1;
            for (int i = 0; i < items.Count; i++)
                if (String.Equals(items[i].Path, path, StringComparison.Ordinal)) return i;
            return -1;
        }

        public static BackupOrder ParseOrder(string value)
        {
            BackupOrder order;
            return Enum.TryParse<BackupOrder>(value, false, out order) && Enum.IsDefined(typeof(BackupOrder), order)
                ? order : BackupOrder.Route;
        }

        public static BackupOrder Toggle(BackupOrder order, int column)
        {
            if (column == 0)
                return order == BackupOrder.NameAscending ? BackupOrder.NameDescending : BackupOrder.NameAscending;
            if (column == 1)
                return order == BackupOrder.Newest ? BackupOrder.Oldest : BackupOrder.Newest;
            return order;
        }
    }
}
