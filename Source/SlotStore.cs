using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace WuKong_Saved_Backup_Recover
{
    public sealed class SlotFile
    {
        internal string Source, Digest;
        internal DateTime Modified;
        internal long Size;
        internal int Number;
        public string Name { get { return Path.GetFileName(Source); } }
        public override string ToString()
        {
            return String.Format("第 {0} 档    {1:yyyy-MM-dd HH:mm:ss}    {2:N0} KB",
                Number, Modified.ToLocalTime(), Math.Ceiling(Size / 1024.0));
        }
    }

    public sealed class BackupSet
    {
        internal DateTime Modified;
        public string Name { get; internal set; }
        public string Path { get; internal set; }
        public string Kind { get; internal set; }
        public string SlotLabel { get; internal set; }
        // The displayed label may collapse a long list to a count. Keep the numeric key separately.
        internal int[] SlotNumbers = new int[0];
        public bool IsUserBackup { get { return Kind == "Manual" || Kind == "Legacy"; } }
        public override string ToString()
        {
            return (Kind == "Auto" ? "［还原前］" : "") + Name;
        }
    }

    // Each operation is bound to one existing account and one explicit slot name.
    // No restore operation deletes a file or enumerates a target directory for copying.
    public sealed partial class SlotStore
    {
        const string Root = "SBR_SingleSlot", Legacy = "SBR_SaveGamesBackup";
        const string Metadata = "slot.txt";
        const int MaxSize = 128 * 1024 * 1024;
        static readonly Regex Filename = new Regex(@"\AArchiveSaveFile\.([0-9]{1,6})\.sav\z",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly StringComparison Same = StringComparison.OrdinalIgnoreCase;
        readonly string saved, live;
        public string Account { get; private set; }
        public string Home { get { return Path.Combine(saved, Root); } }

        public SlotStore(string savedRoot, string account)
        {
            if (String.IsNullOrWhiteSpace(savedRoot) || !Path.IsPathRooted(savedRoot))
                throw new IOException("请先选择游戏的 Saved 目录。");
            saved = Path.GetFullPath(savedRoot);
            CheckAccount(account);
            Account = account;
            live = Path.Combine(saved, "SaveGames", account);
            RequireDirectory(live);
        }

        static void CheckAccount(string account)
        {
            // Steam, WeGame and Epic account folder names are single path components.
            if (String.IsNullOrEmpty(account) ||
                !Regex.IsMatch(account, @"\A[A-Za-z0-9_-]{1,96}\z"))
                throw new IOException("账号目录名称异常，请重新选择账号。");
        }

        static void RequireDirectory(string path)
        {
            for (DirectoryInfo dir = new DirectoryInfo(path); dir != null; dir = dir.Parent)
            {
                FileAttributes attr = File.GetAttributes(dir.FullName);
                if ((attr & FileAttributes.Directory) == 0 || (attr & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("目录不存在或包含链接，已停止操作。\r\n" + dir.FullName);
            }
        }

        static void RequireFile(string path)
        {
            RequireDirectory(Path.GetDirectoryName(path));
            if ((File.GetAttributes(path) & (FileAttributes.ReparsePoint | FileAttributes.Directory | FileAttributes.Device)) != 0)
                throw new IOException("文件类型异常，已停止操作。\r\n" + path);
        }

        static string CreateChild(string parent, string child)
        {
            RequireDirectory(parent);
            string path = Path.Combine(parent, child);
            Directory.CreateDirectory(path);
            RequireDirectory(path);
            return path;
        }

        string Area(string kind)
        {
            if (kind == "Legacy") return Path.Combine(saved, Legacy);
            if (kind != "Manual" && kind != "Auto") throw new IOException("备份类型无效。");
            return Path.Combine(Home, kind);
        }

        string EnsureArea(string kind)
        {
            return CreateChild(CreateChild(saved, Root), kind);
        }

        static string Hash(byte[] bytes)
        {
            using (var hash = SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", "");
        }

        static byte[] Read(string path, int max)
        {
            RequireFile(path);
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (stream.Length <= 0 || stream.Length > max)
                    throw new IOException("存档为空或大小异常，已停止操作。\r\n" + path);
                byte[] data = new byte[(int)stream.Length];
                int pos = 0;
                while (pos < data.Length)
                {
                    int n = stream.Read(data, pos, data.Length - pos);
                    if (n == 0) throw new IOException("文件在读取期间发生了变化。");
                    pos += n;
                }
                if (stream.Length != data.Length) throw new IOException("请等待游戏保存完成后重试。");
                return data;
            }
        }

        static void WriteNew(string path, byte[] data)
        {
            using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                output.Write(data, 0, data.Length);
                output.Flush(true);
            }
        }

        static SlotFile Inspect(string path)
        {
            var match = Filename.Match(Path.GetFileName(path));
            if (!match.Success) throw new IOException("请选择单个编号存档。");
            var time = File.GetLastWriteTimeUtc(path);
            byte[] bytes = Read(path, MaxSize);
            if (time != File.GetLastWriteTimeUtc(path)) throw new IOException("存档正在更新，请稍后重试。");
            return new SlotFile { Source = path, Modified = time, Digest = Hash(bytes),
                Number = Int32.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture), Size = bytes.Length };
        }

        static byte[] ReadSelected(string folder, SlotFile file)
        {
            if (file == null || !Filename.IsMatch(file.Name) || !String.Equals(file.Source, Path.Combine(folder, file.Name), Same))
                throw new IOException("存档与当前账号或备份不匹配。");
            byte[] data = Read(file.Source, MaxSize);
            if (file.Modified != File.GetLastWriteTimeUtc(file.Source) || file.Size != data.Length || file.Digest != Hash(data))
                throw new IOException("所选存档已变化。请重新打开窗口，确认最新进度。");
            return data;
        }

        static List<SlotFile> Scan(string dir)
        {
            RequireDirectory(dir);
            var result = new List<SlotFile>();
            foreach (string path in Directory.GetFiles(dir))
            {
                if (!Filename.IsMatch(Path.GetFileName(path))) continue;
                try { result.Add(Inspect(path)); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            return result.OrderBy(s => s.Number).ToList();
        }

        public List<SlotFile> Live() { return Scan(live); }

        // The listing only inspects file names and metadata for this account.
        // Read and verify the selected save separately in Slots / Restore.
        static string ReadSlotLabel(string accountDirectory, out int[] slots)
        {
            slots = new int[0];
            try
            {
                var numbers = new List<int>();
                foreach (var file in new DirectoryInfo(accountDirectory).GetFiles())
                {
                    var match = Filename.Match(file.Name);
                    if (!match.Success ||
                        (file.Attributes & (FileAttributes.ReparsePoint | FileAttributes.Device)) != 0 ||
                        file.Length <= 0 || file.Length > MaxSize) continue;
                    numbers.Add(Int32.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture));
                }
                if (numbers.Count == 0) return "无档位";
                numbers.Sort();
                slots = numbers.ToArray();
                string digits = String.Join("、", numbers.Select(n => n.ToString(CultureInfo.InvariantCulture)));
                return digits.Length <= 8 ? "第" + digits + "档" : "共 " + numbers.Count + " 档";
            }
            catch (IOException) { return "待核对"; }
            catch (UnauthorizedAccessException) { return "待核对"; }
        }

        BackupSet Describe(string dir, string kind)
        {
            string accountDirectory = Path.Combine(dir, Account);
            RequireDirectory(accountDirectory);
            int[] slots;
            string label = ReadSlotLabel(accountDirectory, out slots);
            return new BackupSet { Path = dir, Kind = kind, Name = Path.GetFileName(dir),
                SlotLabel = label, SlotNumbers = slots,
                Modified = Directory.GetLastWriteTimeUtc(dir) };
        }

        public List<BackupSet> Backups()
        {
            var result = new List<BackupSet>();
            foreach (var kind in new [] { "Manual", "Auto", "Legacy" })
            {
                string parent = Area(kind);
                if (!Directory.Exists(parent)) continue;
                RequireDirectory(parent);
                foreach (string dir in Directory.GetDirectories(parent))
                {
                    try
                    {
                        RequireDirectory(dir);
                        string accountDir = Path.Combine(dir, Account);
                        if (!Directory.Exists(accountDir)) continue;
                        result.Add(Describe(dir, kind));
                    }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
            return result.OrderByDescending(x => x.Modified).ThenByDescending(x => x.Name).ToList();
        }

        string SourceFolder(BackupSet set)
        {
            if (set == null || String.IsNullOrEmpty(set.Name) || set.Name != Path.GetFileName(set.Name)
                || set.Name == "." || set.Name == ".." || set.Name.EndsWith(".") || set.Name.EndsWith(" ")
                || !String.Equals(set.Path, Path.Combine(Area(set.Kind), set.Name), Same))
                throw new IOException("备份目录无效。");
            string dir = Path.Combine(set.Path, Account);
            RequireDirectory(dir);
            return dir;
        }

        string Manifest(SlotFile file)
        {
            return String.Join("\n", "SBR1", Account, file.Name, file.Size.ToString(CultureInfo.InvariantCulture), file.Digest);
        }

        void Validate(BackupSet set, SlotFile file)
        {
            if (set.Kind == "Legacy") return;
            string metadata = Encoding.UTF8.GetString(Read(Path.Combine(set.Path, Metadata), 2048));
            if (metadata != Manifest(file))
                throw new IOException("备份内容与校验记录不一致，已停止操作。");
        }

        public List<SlotFile> Slots(BackupSet set)
        {
            var files = Scan(SourceFolder(set));
            if (set.Kind == "Manual" && files.Count > 1)
            {
                CheckMembers(set, files);
            }
            else if (set.Kind != "Legacy")
            {
                if (files.Count != 1) throw new IOException("单档备份为空、不可读或包含额外档位。");
                Validate(set, files[0]);
            }
            return files;
        }

        public static string Clean(string note)
        {
            string value = Regex.Replace(note ?? "", @"[\x00-\x1f\\/:*?""<>|]", "").Trim(' ', '.');
            if (value.Length > 48) value = value.Substring(0, Char.IsHighSurrogate(value[47]) ? 47 : 48).TrimEnd(' ', '.');
            return value.Length == 0 ? "未命名" : value;
        }

        public static string DisplayName(SlotFile slot, string note, DateTime date)
        {
            return "第" + slot.Number + "档_" + Clean(note) + "_" +
                date.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture);
        }

        static string UniquePath(string parent, string name)
        {
            string path = Path.Combine(parent, name);
            for (int i = 2; Directory.Exists(path) || File.Exists(path); i++)
                path = Path.Combine(parent, name + " (" + i + ")");
            return path;
        }

        static void CheckLength(string folder, string account, string name)
        {
            // Prevent the directory move from producing unreachable .NET Framework paths.
            if (Path.Combine(folder, account).Length >= 248 || Path.Combine(folder, account, name).Length >= 260 ||
                Path.Combine(folder, Metadata).Length >= 260)
                throw new PathTooLongException("存档路径过长，请缩短备注或使用更短的游戏安装路径。");
        }

        // Never recursively remove a folder. Only remove our own unpublished staging files.
        static void Cleanup(string path, bool directory)
        {
            try
            {
                if (directory) Directory.Delete(path, false);
                else File.Delete(path);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        // Stage outside both the live account and the published backup lists.
        BackupSet Publish(string kind, SlotFile file, byte[] data, string note)
        {
            string parent = EnsureArea(kind);
            string final = UniquePath(parent, DisplayName(file, note, DateTime.Now));
            CheckLength(final, Account, file.Name);
            string stage = CreateChild(EnsureArea("Work"), Guid.NewGuid().ToString("N"));
            string owner = Path.Combine(stage, Account);
            string output = Path.Combine(owner, file.Name);
            try
            {
                CreateChild(stage, Account);
                WriteNew(output, data);
                File.SetLastWriteTimeUtc(output, file.Modified);
                if (Hash(Read(output, MaxSize)) != file.Digest)
                    throw new IOException("写入备份后校验失败，未执行还原。");
                WriteNew(Path.Combine(stage, Metadata), Encoding.UTF8.GetBytes(Manifest(file)));
                Validate(Describe(stage, kind), file);
                Directory.Move(stage, final);
            }
            catch
            {
                Cleanup(output, false);
                Cleanup(Path.Combine(stage, Metadata), false);
                Cleanup(owner, true);
                Cleanup(stage, true);
                throw;
            }
            return Describe(final, kind);
        }

        public BackupSet Backup(SlotFile file, string note)
        {
            return Publish("Manual", file, ReadSelected(live, file), note);
        }

        public SlotFile Current(SlotFile file)
        {
            RequireDirectory(live);
            if (file == null || !Filename.IsMatch(file.Name)) throw new IOException("请选择有效档位。");
            string path = Path.Combine(live, file.Name);
            try { File.GetAttributes(path); }
            catch (FileNotFoundException) { return null; }
            return Inspect(path);
        }

        static bool Equal(SlotFile a, SlotFile b)
        {
            return a == null || b == null ? a == b : String.Equals(a.Source, b.Source, Same)
                && a.Digest == b.Digest && a.Modified == b.Modified;
        }

        public BackupSet Restore(BackupSet set, SlotFile file)
        {
            return Restore(set, file, Current(file));
        }

        public BackupSet Restore(BackupSet set, SlotFile file, SlotFile expected)
        {
            byte[] incoming = ReadSelected(SourceFolder(set), file);
            if (set.Kind == "Manual")
            {
                // Revalidate the entire set and its manifest, including after confirmation.
                if (!Slots(set).Any(member => Equal(member, file)))
                    throw new IOException("备份中的所选档位发生了变化，请重新确认。");
            }
            else Validate(set, file);
            string dest = Path.Combine(live, file.Name);
            SlotFile before = Current(file);
            if (!Equal(before, expected)) throw new IOException("当前进度有变化，请重新确认。");
            BackupSet undo = null;
            if (before != null)
            {
                undo = Publish("Auto", before, ReadSelected(live, before), "还原前");
                // The original save remains in place until its backup can be read back.
                if (Slots(undo).Single().Digest != before.Digest) throw new IOException("还原前备份校验失败。");
            }

            string temp = Path.Combine(EnsureArea("Work"), Guid.NewGuid().ToString("N") + ".tmp");
            string displaced = temp + ".previous";
            try
            {
                WriteNew(temp, incoming);
                if (Hash(Read(temp, MaxSize)) != file.Digest) throw new IOException("待写入的存档未通过校验。");
                if (!Equal(before, Current(file))) throw new IOException("存档已发生变化，请停止游戏写入并重试。");
                // A same-volume replace/move never clears the directory. No fallback to delete/copy.
                if (before == null) File.Move(temp, dest);
                else
                {
                    // Keep the displaced bytes if a sync client wrote in the final instant.
                    File.Replace(temp, dest, displaced);
                    if (Hash(Read(displaced, MaxSize)) != before.Digest)
                        throw new IOException("替换时检测到另外一次写入。请停止云同步，并保留额外的原文件。");
                    Cleanup(displaced, false);
                }
                if (Hash(Read(dest, MaxSize)) != file.Digest)
                    throw new IOException("还原后的文件与备份不符，请检查游戏和云同步状态。");
                return undo;
            }
            catch (Exception error)
            {
                string hint = undo == null ? "" : "\r\n原进度已留存于“还原前”列表。\r\n" + undo.Path;
                if (File.Exists(displaced)) hint += "\r\n替换时保留的原始文件位于\r\n" + displaced;
                throw new IOException(error.Message + hint, error);
            }
            finally
            {
                // Only the temporary file created by this call is eligible for cleanup.
                if (File.Exists(temp)) Cleanup(temp, false);
            }
        }

        List<SlotFile> CheckManageable(BackupSet set, bool allowAuto = false)
        {
            if (set == null || (set.Kind != "Manual" && !(allowAuto && set.Kind == "Auto")))
                throw new IOException("这份备份不支持此操作。");
            var files = Slots(set);
            if (Directory.GetFileSystemEntries(set.Path).Length != 2 ||
                Directory.GetFileSystemEntries(SourceFolder(set)).Length != files.Count)
                throw new IOException("备份中有额外文件，不能重命名或移除。");
            return files;
        }

        // A shared backup may include multiple accounts, other slots and unrelated files.
        // Check the length of each path before moving the whole backup as a unit.
        static void CheckRenameTree(string current, string target)
        {
            if (target.Length >= 248)
                throw new PathTooLongException("目标目录路径过长，请缩短备份名称。");
            RequireDirectory(current);
            foreach (var path in Directory.GetFileSystemEntries(current))
            {
                var flags = File.GetAttributes(path);
                if ((flags & (FileAttributes.ReparsePoint | FileAttributes.Device)) != 0)
                    throw new IOException("这份备份中含有链接或特殊文件，已停止操作。");
                string next = Path.Combine(target, Path.GetFileName(path));
                if ((flags & FileAttributes.Directory) != 0) CheckRenameTree(path, next);
                else if (next.Length >= 260)
                    throw new PathTooLongException("移动后有文件路径过长，请缩短备份名称。");
            }
        }

        [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode,
            SetLastError = true, ExactSpelling = true)]
        static extern bool MoveFileW(string existingName, string newName);

        BackupSet RenameLegacy(BackupSet set, string note)
        {
            SourceFolder(set);
            var row = new BackupList.Row(set);
            if (String.Equals(row.Note, note, StringComparison.Ordinal)) return set;
            // Legacy names were not restricted to the 48-character manual note field.
            string title = Regex.Replace(note ?? "", @"[\x00-\x1f\\/:*?""<>|]", "").Trim(' ', '.');
            if (String.IsNullOrWhiteSpace(title))
                throw new IOException("请填写有效的备份名称。");
            string name = title + row.TimestampSuffix;
            if (Regex.IsMatch(name, @"\A(?:CON|PRN|AUX|NUL|CONIN\$|CONOUT\$|COM[1-9¹²³]|LPT[1-9¹²³]) *(?:\.|\z)",
                    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                throw new IOException("该名称是 Windows 保留名称，请换一个名称。");
            if (name == set.Name) return set;

            string parent = Area("Legacy");
            string final = Path.Combine(parent, name);
            bool caseChange = String.Equals(set.Name, name, Same);
            if (!caseChange && (Directory.Exists(final) || File.Exists(final)))
            {
                // Keep just one numeric copy suffix, so that the original timestamp stays parseable.
                string baseName = row.TimestampSuffix.Length > 20 ? title + row.TimestampSuffix.Substring(0, 20) : name;
                for (int copy = Math.Max(2, row.Copy + 1); Directory.Exists(final) || File.Exists(final); copy++)
                    final = Path.Combine(parent, baseName + " (" + copy.ToString(CultureInfo.InvariantCulture) + ")");
            }
            CheckRenameTree(set.Path, final);
            // .NET Framework rejects case-only Directory.Move on Windows. MoveFileW does
            // not overwrite an existing destination and requires no temporary directory.
            if (caseChange && Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                if (!MoveFileW(set.Path, final))
                    throw new IOException("无法重命名备份目录。", new System.ComponentModel.Win32Exception(
                        System.Runtime.InteropServices.Marshal.GetLastWin32Error()));
            }
            else Directory.Move(set.Path, final);
            return Describe(final, "Legacy");
        }

        public BackupSet Rename(BackupSet set, string note)
        {
            if (set != null && set.Kind == "Legacy") return RenameLegacy(set, note);
            var files = CheckManageable(set);
            string suffix = Regex.Match(set.Name, @"_\d{4}-\d\d-\d\d_\d\d-\d\d-\d\d( \([0-9]+\))?$").Value;
            string prefix = files.Count > 1 ? AllPrefix : "第" + files[0].Number + "档_";
            string name = prefix + Clean(note) + suffix;
            if (String.Equals(set.Name, name, Same)) return set;
            string parent = Area("Manual");
            string final = Path.Combine(parent, name);
            if (Directory.Exists(final) || File.Exists(final))
            {
                // Avoid two copy suffixes that would hide the original timestamp.
                string stem = Regex.Replace(name, @" \([0-9]+\)$", "");
                final = UniquePath(parent, stem);
            }
            foreach (var file in files) CheckLength(final, Account, file.Name);
            Directory.Move(set.Path, final);
            return Describe(final, "Manual");
        }

        // A soft removal is one directory move, never a per-account copy or delete.
        public string Remove(BackupSet set)
        {
            if (set == null) throw new IOException("请选择要移除的备份。");
            List<SlotFile> files = null;
            if (set.Kind == "Legacy") SourceFolder(set);
            else files = CheckManageable(set, true);

            string parent = EnsureArea("Removed");
            if (set.Kind != "Manual") parent = CreateChild(parent, set.Kind);
            string final = UniquePath(parent, set.Name);
            if (set.Kind == "Legacy") CheckRenameTree(set.Path, final);
            else foreach (var file in files) CheckLength(final, Account, file.Name);
            Directory.Move(set.Path, final);
            return final;
        }

        // Use only the exact two-file layout produced by Publish. Verify it again after
        // isolating the directory, without relaxing SourceFolder for the Work area.
        SlotFile InspectAutoForDeletion(string folder)
        {
            string owner = Path.Combine(folder, Account);
            RequireDirectory(owner);
            string[] entries = Directory.GetFileSystemEntries(owner);
            if (Directory.GetFileSystemEntries(folder).Length != 2 || entries.Length != 1)
                throw new IOException("自动副本内有额外或缺失的文件，已停止删除。");
            var file = Inspect(entries[0]);
            Validate(Describe(folder, "Auto"), file);
            if (((File.GetAttributes(file.Source) | File.GetAttributes(Path.Combine(folder, Metadata))) &
                    FileAttributes.ReadOnly) != 0)
                throw new IOException("自动副本中有只读文件，已停止删除。");
            return file;
        }

        public void DeleteAuto(BackupSet set, SlotFile expected = null)
        {
            bool deleted;
            DeleteAutoCore(set, expected, out deleted);
        }

        void DeleteAutoCore(BackupSet set, SlotFile expected, out bool saveDeleted)
        {
            saveDeleted = false;
            CheckAutoPath(set);
            string location = set.Path;
            try
            {
                var original = VerifyAutoCandidate(set);
                if (expected != null && !Equal(original, expected))
                    throw new IOException("选中的自动副本已变化，请重新确认。");

                string stage = Path.Combine(EnsureArea("Work"), "D_" + Guid.NewGuid().ToString("N").Substring(0, 24));
                CheckLength(stage, Account, original.Name);
                Directory.Move(location, stage);
                location = stage;
                var checkedFile = InspectAutoForDeletion(stage);
                if (checkedFile.Name != original.Name || checkedFile.Size != original.Size ||
                    checkedFile.Modified != original.Modified || checkedFile.Digest != original.Digest)
                    throw new IOException("自动副本在操作期间发生了变化，已停止删除。");

                // A newly appearing file must never be deleted along with the backup.
                RequireFile(checkedFile.Source);
                File.Delete(checkedFile.Source);
                saveDeleted = true;
                Directory.Delete(Path.Combine(stage, Account), false);
                string metadata = Path.Combine(stage, Metadata);
                if (Encoding.UTF8.GetString(Read(metadata, 2048)) != Manifest(checkedFile))
                    throw new IOException("校验记录已变化，已停止清理。");
                File.Delete(metadata);
                Directory.Delete(stage, false);
            }
            catch (Exception error)
            {
                // If isolation succeeded but verification/deletion failed, put the untouched
                // folder back when possible. Never replace a newly-created backup.
                if (!saveDeleted && location != set.Path)
                {
                    try
                    {
                        RequireDirectory(location);
                        RequireDirectory(Area("Auto"));
                        if (!File.Exists(set.Path) && !Directory.Exists(set.Path))
                        {
                            Directory.Move(location, set.Path);
                            location = set.Path;
                        }
                    }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                    catch (System.Security.SecurityException) { }
                }
                string status = saveDeleted ? "存档副本已删除，剩余内容请检查" : "删除未完成，请检查副本位置";
                throw new IOException(error.Message + "\r\n" + status + "\r\n" + location, error);
            }
        }
    }
}
