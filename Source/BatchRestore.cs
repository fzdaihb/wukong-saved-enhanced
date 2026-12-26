using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace WuKong_Saved_Backup_Recover
{
    public sealed partial class SlotStore
    {
        internal sealed class BatchItem
        {
            internal SlotFile Incoming, Before;
            internal string Target, Staged, Previous, Withdrawn;
            internal bool Installed;
        }

        public sealed class RestorePlan
        {
            internal readonly SlotStore Owner;
            internal readonly BackupSet Set;
            internal readonly List<BatchItem> Items = new List<BatchItem>();
            internal bool Started;
            internal RestorePlan(SlotStore owner, BackupSet set) { Owner = owner; Set = set; }

            public int Count { get { return Items.Count; } }

            public string Summary
            {
                get
                {
                    return "覆盖已有档位    " + Numbers(true) + "\r\n补回缺失档位    " + Numbers(false);
                }
            }

            string Numbers(bool overwrite)
            {
                var numbers = Items.Where(x => (x.Before != null) == overwrite)
                    .Select(x => x.Incoming.Number.ToString()).ToArray();
                return numbers.Length == 0 ? "无" : "第 " + String.Join("、", numbers) + " 档";
            }
        }

        // Check all numbered members and (for grouped manual backups) the saved manifest
        // before confirmation, again before staging, and before installing any file.
        string CheckMembers(BackupSet set, IList<SlotFile> slots)
        {
            if (set == null || !set.IsUserBackup || slots == null || slots.Count < 2)
                throw new IOException("请选择一份包含多个有效档位的备份。");
            string folder = SourceFolder(set);
            CheckNumberedFiles(folder, slots);
            if (set.Kind == "Manual") CheckGroupManifest(set.Path, slots);
            return folder;
        }

        // Read-only snapshot for the confirmation dialog. No backup or live writes here.
        public RestorePlan PrepareAll(BackupSet set, IList<SlotFile> slots)
        {
            string folder = CheckMembers(set, slots);
            var plan = new RestorePlan(this, set);
            foreach (var file in slots.OrderBy(x => x.Number))
            {
                ReadSelected(folder, file);
                plan.Items.Add(new BatchItem { Incoming = file, Before = Current(file),
                    Target = Path.Combine(live, file.Name) });
            }
            return plan;
        }

        void VerifyBefore(BatchItem item)
        {
            if (!Equal(item.Before, Current(item.Incoming)))
                throw new IOException(item.Incoming.Name + " 的当前进度已变化，请重新确认。");
        }

        static void VerifyBytes(string file, string expected)
        {
            if (Hash(Read(file, MaxSize)) != expected)
                throw new IOException("文件在写入或校验时发生变化。\r\n" + file);
        }

        // Keep the actual file displaced by File.Replace until every slot has passed verification.
        static void Install(BatchItem item)
        {
            if (item.Before == null) File.Move(item.Staged, item.Target);
            else File.Replace(item.Staged, item.Target, item.Previous);
            item.Installed = true;
            if (item.Before != null) VerifyBytes(item.Previous, item.Before.Digest);
            VerifyBytes(item.Target, item.Incoming.Digest);
        }

        static void RollBack(BatchItem item)
        {
            // Do not overwrite a save written by the game or cloud sync after our install.
            VerifyBytes(item.Target, item.Incoming.Digest);
            if (item.Before == null)
                File.Move(item.Target, item.Withdrawn);
            else
            {
                VerifyBytes(item.Previous, item.Before.Digest);
                File.Replace(item.Previous, item.Target, item.Withdrawn);
                VerifyBytes(item.Target, item.Before.Digest);
            }
            // If a concurrent write arrived at the last instant, retain it for manual recovery.
            VerifyBytes(item.Withdrawn, item.Incoming.Digest);
            Cleanup(item.Withdrawn, false);
        }

        public List<BackupSet> RestoreAll(RestorePlan plan, Action<int> progress = null)
        {
            if (plan == null || !Object.ReferenceEquals(plan.Owner, this) || plan.Started)
                throw new IOException("还原计划无效，请重新选择备份并确认。");
            plan.Started = true;
            var files = plan.Items.Select(x => x.Incoming).ToList();
            string source = CheckMembers(plan.Set, files);
            var undo = new List<BackupSet>();
            string work = CreateChild(EnsureArea("Work"), Guid.NewGuid().ToString("N"));
            bool complete = false;
            try
            {
                // Prepare all files on the same volume without keeping the entire batch in memory.
                foreach (var item in plan.Items)
                {
                    VerifyBefore(item);
                    item.Staged = Path.Combine(work, item.Incoming.Name + ".new");
                    item.Previous = Path.Combine(work, item.Incoming.Name + ".previous");
                    item.Withdrawn = Path.Combine(work, item.Incoming.Name + ".withdrawn");
                    // This is the longest path used during recovery. Check it before touching any live file.
                    if (item.Withdrawn.Length >= 260)
                        throw new PathTooLongException("批量还原所需的临时路径过长，请使用更短的游戏安装路径。");
                    WriteNew(item.Staged, ReadSelected(source, item.Incoming));
                    VerifyBytes(item.Staged, item.Incoming.Digest);
                }
                // Publish ordinary per-slot undo copies before replacing even the first live file.
                foreach (var item in plan.Items)
                {
                    if (item.Before == null) continue;
                    var copy = Publish("Auto", item.Before, ReadSelected(live, item.Before), "还原前");
                    undo.Add(copy);
                    if (Slots(copy).Single().Digest != item.Before.Digest)
                        throw new IOException("还原前备份未通过校验。");
                }
                CheckMembers(plan.Set, files);
                foreach (var item in plan.Items) VerifyBefore(item);
                int finished = 0;
                foreach (var item in plan.Items)
                {
                    RequireDirectory(work);
                    VerifyBytes(item.Staged, item.Incoming.Digest);
                    VerifyBefore(item);
                    Install(item);
                    finished++;
                    if (progress != null) progress(finished);
                }
                foreach (var item in plan.Items)
                {
                    VerifyBytes(item.Target, item.Incoming.Digest);
                    if (item.Before != null) VerifyBytes(item.Previous, item.Before.Digest);
                }
                complete = true;
                return undo;
            }
            catch (Exception error)
            {
                var unresolved = new List<string>();
                bool changed = false;
                for (int i = plan.Items.Count - 1; i >= 0; i--)
                {
                    var item = plan.Items[i];
                    if (!item.Installed)
                    {
                        if (item.Previous != null && File.Exists(item.Previous)) unresolved.Add(item.Incoming.Name);
                        continue;
                    }
                    changed = true;
                    try { RollBack(item); }
                    catch (Exception) { unresolved.Add(item.Incoming.Name); }
                }
                string status = unresolved.Count > 0 ?
                    "以下文件未能确认已回退，请暂停游戏写入并核对备份。\r\n" +
                    String.Join("、", unresolved) + "\r\n工作目录    " + work :
                    changed ? "本次已写入的档位已回退。" : "本次尚未写入游戏存档。";
                if (undo.Count > 0) status += "\r\n已生成的副本保留在“还原前”。";
                throw new IOException(error.Message + "\r\n\r\n" + status, error);
            }
            finally
            {
                foreach (var item in plan.Items)
                {
                    if (item.Staged != null) Cleanup(item.Staged, false);
                    if (complete && item.Before != null) Cleanup(item.Previous, false);
                }
                // Nonrecursive: never discard a file left by an incomplete rollback.
                Cleanup(work, true);
            }
        }
    }
}
