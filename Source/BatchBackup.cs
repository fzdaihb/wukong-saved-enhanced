using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace WuKong_Saved_Backup_Recover
{
    public sealed partial class SlotStore
    {
        const string AllPrefix = "全部档位_";

        public static string DisplayAllName(string note, DateTime date)
        {
            return AllPrefix + Clean(note) + "_" +
                date.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture);
        }

        // A complete selection cannot be inferred just from Scan(), which intentionally
        // lets the user pick other readable slots if a particular file is unreadable.
        static bool MatchesNumberedFiles(string folder, IList<SlotFile> slots)
        {
            RequireDirectory(folder);
            var paths = new HashSet<string>(Directory.GetFileSystemEntries(folder)
                .Where(p => Filename.IsMatch(Path.GetFileName(p))), StringComparer.Ordinal);
            if (paths.Count != slots.Count) return false;
            var numbers = new HashSet<int>();
            foreach (var file in slots)
                if (file == null || !paths.Remove(file.Source) || !numbers.Add(file.Number)) return false;
            return true;
        }

        internal bool IsFullLiveList(IList<SlotFile> slots)
        {
            return MatchesNumberedFiles(live, slots);
        }

        static void CheckNumberedFiles(string folder, IList<SlotFile> slots)
        {
            if (slots == null || slots.Count < 2)
                throw new IOException("请选择至少两个有效档位。只有一个档位时请使用单档操作。");
            if (!MatchesNumberedFiles(folder, slots))
                throw new IOException("编号存档不完整、重复或已变化。请确认账号，等游戏保存完成后重新打开窗口核对。");
        }

        // Only register files actually created by this operation, including a partially
        // written file if a subsequent Write or Flush fails. Never remove a name collision.
        static void WriteBatchFile(string path, byte[] bytes, List<string> created)
        {
            RequireDirectory(Path.GetDirectoryName(path));
            using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                created.Add(path);
                file.Write(bytes, 0, bytes.Length);
                file.Flush(true);
            }
        }

        static void CleanupBatchPath(string path, bool directory)
        {
            try
            {
                if (directory) RequireDirectory(path);
                else RequireFile(path);
                Cleanup(path, directory);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        // SBR1 stays unchanged for single-slot and automatic backups. SBR2 records
        // every member of ONE multi-slot manual backup, independent of its folder name.
        byte[] GroupManifest(IList<SlotFile> files)
        {
            var result = new StringBuilder("SBR2\n").Append(Account).Append('\n')
                .Append(files.Count.ToString(CultureInfo.InvariantCulture));
            foreach (var file in files.OrderBy(f => f.Number))
                result.Append('\n').Append(file.Name).Append('\t')
                    .Append(file.Size.ToString(CultureInfo.InvariantCulture)).Append('\t').Append(file.Digest);
            return Encoding.UTF8.GetBytes(result.ToString());
        }

        void CheckGroupManifest(string folder, IList<SlotFile> files)
        {
            var expected = GroupManifest(files);
            var actual = Read(Path.Combine(folder, Metadata), expected.Length);
            if (!actual.SequenceEqual(expected))
                throw new IOException("多档备份与校验记录不符，请检查是否有档位缺失、增加或损坏。");
        }

        public BackupSet BackupAll(IList<SlotFile> selected, string note, Action<int> progress = null)
        {
            if (selected == null) throw new IOException("请先选择全部档位。");
            var files = new List<SlotFile>(selected);
            CheckNumberedFiles(live, files);
            files.Sort((a, b) => a.Number.CompareTo(b.Number));
            string parent = EnsureArea("Manual");
            string final = UniquePath(parent, DisplayAllName(note, DateTime.Now));
            foreach (var file in files) CheckLength(final, Account, file.Name);

            // Stage in a private directory on the same volume. Only the final directory
            // move publishes the backup. No game file is written or renamed here.
            string stage = CreateChild(EnsureArea("Work"), Guid.NewGuid().ToString("N"));
            string owner = Path.Combine(stage, Account);
            string metadata = Path.Combine(stage, Metadata);
            var staged = new List<string>();
            try
            {
                CreateChild(stage, Account);
                foreach (var file in files)
                {
                    CheckLength(stage, Account, file.Name);
                    string output = Path.Combine(owner, file.Name);
                    byte[] bytes = ReadSelected(live, file);
                    WriteBatchFile(output, bytes, staged);
                    File.SetLastWriteTimeUtc(output, file.Modified);
                    if (progress != null) progress(staged.Count);
                }
                WriteBatchFile(metadata, GroupManifest(files), staged);

                // Independently read every staged file back. This also catches a missing
                // or unexpectedly added slot, including a zero-length numbered file.
                var copied = Scan(owner);
                CheckNumberedFiles(owner, copied);
                CheckGroupManifest(stage, copied);
                if (Directory.GetFileSystemEntries(stage).Length != 2 ||
                    Directory.GetFileSystemEntries(owner).Length != files.Count)
                    throw new IOException("临时目录中发现额外文件，已停止备份。");

                // Recheck original bytes, not just length or write time. A save may
                // change after its turn in the copy loop, or a new slot may appear.
                foreach (var file in files) ReadSelected(live, file);
                CheckNumberedFiles(live, files);
                foreach (var file in files)
                    if (File.GetLastWriteTimeUtc(file.Source) != file.Modified)
                        throw new IOException("游戏正在保存，请稍后重新打开备份窗口。");
                RequireDirectory(parent);
                RequireDirectory(stage);
                Directory.Move(stage, final);
            }
            catch
            {
                // Never delete a tree recursively, even when a write is interrupted.
                foreach (string path in staged) CleanupBatchPath(path, false);
                CleanupBatchPath(owner, true);
                CleanupBatchPath(stage, true);
                throw;
            }
            return Describe(final, "Manual");
        }
    }
}
