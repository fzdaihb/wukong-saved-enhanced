using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace WuKong_Saved_Backup_Recover
{
    public sealed partial class SlotStore
    {
        internal sealed class DeleteEntry
        {
            internal BackupSet Set;
            internal SlotFile Snapshot;
        }

        // Keep the exact candidates and their verified slot identities, never a query
        // to be executed again after the user has confirmed the operation.
        public sealed class AutoDeletePlan
        {
            internal readonly SlotStore Owner;
            internal readonly List<DeleteEntry> Entries = new List<DeleteEntry>();
            internal readonly List<string> Errors = new List<string>();
            internal int Started;
            internal AutoDeletePlan(SlotStore owner) { Owner = owner; }

            public int Count { get { return Entries.Count; } }
            public int Skipped { get { return Errors.Count; } }
            public DateTime Earliest { get; internal set; }
            public DateTime Latest { get; internal set; }
            public long TotalBytes { get; internal set; }
            public string Details { get { return String.Join("\r\n\r\n", Errors); } }
        }

        public sealed class AutoDeleteResult
        {
            internal readonly List<string> Notes = new List<string>();
            internal AutoDeleteResult(AutoDeletePlan plan)
            {
                Notes.AddRange(plan.Errors);
                Skipped = plan.Skipped;
            }
            public int Deleted { get; internal set; }
            public int Skipped { get; internal set; }
            public int CleanupWarnings { get; internal set; }
            public string Details { get { return String.Join("\r\n\r\n", Notes); } }
        }

        void CheckAutoPath(BackupSet set)
        {
            if (set == null || set.Kind != "Auto" || String.IsNullOrEmpty(set.Name) ||
                set.Name != Path.GetFileName(set.Name) || set.Name == "." || set.Name == ".." ||
                !String.Equals(set.Path, Path.Combine(Area("Auto"), set.Name), StringComparison.Ordinal))
                throw new IOException("只能永久删除当前账号“还原前”目录内的自动副本。");
        }

        SlotFile VerifyAutoCandidate(BackupSet set)
        {
            CheckAutoPath(set);
            SourceFolder(set);
            var file = InspectAutoForDeletion(set.Path);
            var row = new BackupList.Row(set);
            if (row.Fallback || set.Name != "第" + file.Number + "档_还原前" + row.TimestampSuffix)
                throw new IOException("自动副本名称与存档不符，已停止删除。");
            return file;
        }

        static void CheckFolderStamp(BackupSet set)
        {
            if (Directory.GetLastWriteTimeUtc(set.Path) != set.Modified)
                throw new IOException("副本目录已变化，请刷新后重新勾选。");
        }

        // Read-only phase. Reject mixed or ambiguous requests before inspecting any data.
        public AutoDeletePlan PrepareAutoDeletion(IList<BackupSet> selected, Action<int> progress = null)
        {
            if (selected == null || selected.Count == 0)
                throw new IOException("请勾选要删除的还原前副本。");
            var selectedRows = new List<BackupSet>(selected);
            var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var set in selectedRows)
            {
                CheckAutoPath(set);
                if (!paths.Add(set.Path)) throw new IOException("勾选的副本有重复项，请重新选择。");
            }

            var plan = new AutoDeletePlan(this);
            int count = 0;
            foreach (var set in selectedRows)
            {
                try
                {
                    var file = VerifyAutoCandidate(set);
                    CheckFolderStamp(set);
                    DateTime time = BackupList.Time(set);
                    if (plan.Count == 0 || time < plan.Earliest) plan.Earliest = time;
                    if (plan.Count == 0 || time > plan.Latest) plan.Latest = time;
                    plan.TotalBytes += file.Size;
                    plan.Entries.Add(new DeleteEntry { Set = set, Snapshot = file });
                }
                catch (Exception ex)
                {
                    if (!(ex is IOException || ex is UnauthorizedAccessException ||
                        ex is System.Security.SecurityException)) throw;
                    plan.Errors.Add("已跳过    " + set.Name + "\r\n" + ex.Message);
                }
                count++;
                if (progress != null) progress(count);
            }
            return plan;
        }

        // The plan belongs to one account and one confirmation. A stale record can
        // never be replaced by another item or cause a rescan of all backups.
        public AutoDeleteResult DeleteSelectedAuto(AutoDeletePlan plan, Action<int> progress = null)
        {
            if (plan == null || !Object.ReferenceEquals(this, plan.Owner) ||
                Interlocked.Exchange(ref plan.Started, 1) != 0)
                throw new IOException("删除清单无效或已使用，请重新勾选。");

            var result = new AutoDeleteResult(plan);
            int count = 0;
            foreach (var entry in plan.Entries)
            {
                bool deleted = false;
                try
                {
                    CheckFolderStamp(entry.Set);
                    DeleteAutoCore(entry.Set, entry.Snapshot, out deleted);
                    result.Deleted++;
                }
                catch (Exception ex)
                {
                    if (!(ex is IOException || ex is UnauthorizedAccessException ||
                        ex is System.Security.SecurityException)) throw;
                    if (deleted) { result.Deleted++; result.CleanupWarnings++; }
                    else result.Skipped++;
                    result.Notes.Add((deleted ? "已删除，目录需检查    " : "已跳过    ") +
                        entry.Set.Name + "\r\n" + ex.Message);
                }
                count++;
                if (progress != null) progress(count);
            }
            return result;
        }
    }
}
