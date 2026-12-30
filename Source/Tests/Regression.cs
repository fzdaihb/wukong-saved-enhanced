// Compile as a console program referencing the actual WukongSingle.exe and System.Core.
// Uses an isolated, randomly named mock Saved tree. No installed game is required.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace WuKong_Saved_Backup_Recover
{
    internal static class Regression
    {
        const string A = "76561199999990001", B = "76561199999990002";
        const string One = "ArchiveSaveFile.1.sav", Two = "ArchiveSaveFile.2.sav";
        const string Three = "ArchiveSaveFile.3.sav";
        static string root, live;
        static SlotStore store;
        static int passed, failed;

        static string FileOf(BackupSet set) { return Path.Combine(set.Path, A, Two); }
        static string Current(string name) { return Path.Combine(live, A, name); }
        static SlotFile Second() { return store.Live().Single(f => f.Name == Two); }
        static SlotFile Second(BackupSet set) { return store.Slots(set).Single(f => f.Name == Two); }
        static string Legacy(string name, string user, string file)
        {
            return Path.Combine(root, "SBR_SaveGamesBackup", name, user, file);
        }
        static BackupSet Find(string name)
        {
            return store.Backups().Single(s => s.Kind == "Legacy" && s.Name == name);
        }
        static void Put(string path, string value)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, System.Text.Encoding.UTF8.GetBytes(value));
        }
        static void Check(bool ok, string why)
        {
            if (!ok) throw new Exception(why);
        }
        static void Reject(Action action)
        {
            try { action(); }
            catch (Exception e)
            {
                if (e is NullReferenceException || e is IndexOutOfRangeException) throw;
                return;
            }
            throw new Exception("unsafe request was accepted");
        }

        // Check byte contents and relative paths, including empty subfolders and other accounts.
        static string Snapshot(string omit) { return TreeSnapshot(live, omit); }
        static string TreeSnapshot(string folder, string omit, params string[] others)
        {
            return String.Join("\n", Directory.GetFileSystemEntries(folder, "*", SearchOption.AllDirectories)
                .Where(p => p != omit && !others.Contains(p)).OrderBy(p => p, StringComparer.Ordinal)
                .Select(p => p.Substring(folder.Length) + (Directory.Exists(p) ? "/" :
                    "=" + Convert.ToBase64String(File.ReadAllBytes(p)))).ToArray());
        }
        static void Unchanged(Action action)
        {
            string before = Snapshot(null);
            action();
            Check(before == Snapshot(null), "unexpected change in SaveGames");
        }
        static BackupSet RestoreSecond(BackupSet set, string expected, bool replacing)
        {
            string target = Current(Two), before = Snapshot(target);
            string old = File.Exists(target) ? File.ReadAllText(target) : null;
            BackupSet undo = store.Restore(set, Second(set));
            Check(before == Snapshot(target), "an unrelated save, setting or directory changed");
            Check(File.ReadAllText(target) == expected, "incorrect restored data");
            if (replacing)
            {
                Check(undo != null && undo.Kind == "Auto", "missing undo backup");
                Check(File.ReadAllText(FileOf(undo)) == old, "incorrect undo data");
            }
            else Check(undo == null, "unexpected undo when target was absent");
            return undo;
        }
        static BackupSet Pair(string name)
        {
            Put(Legacy(name, A, One), "old one");
            Put(Legacy(name, A, Two), "old two");
            return Find(name);
        }
        static List<BackupSet> AutoCopies(int count)
        {
            var source = Pair("batch source");
            var copies = new List<BackupSet>();
            for (int i = 0; i < count; i++)
            {
                Put(Current(Two), "progress " + i);
                copies.Add(RestoreSecond(source, "old two", true));
            }
            return copies;
        }
        static void CheckRestoredPair(string untouched)
        {
            Check(File.ReadAllText(Current(One)) == "old one" && File.ReadAllText(Current(Two)) == "old two",
                "batch restore wrote the wrong slots");
            Check(TreeSnapshot(live, Current(One), Current(Two)) == untouched,
                "batch restore touched unrelated slots, accounts or settings");
        }
        static void NoPartialBackup()
        {
            Check(!store.Backups().Any(), "unexpected backup visible after failure");
            foreach (string area in new[] { "Manual", "Work" })
            {
                string path = Path.Combine(store.Home, area);
                Check(!Directory.Exists(path) || Directory.GetFileSystemEntries(path).Length == 0,
                    "incomplete backup left in " + area);
            }
        }
        static void Setup()
        {
            live = Path.Combine(root, "SaveGames");
            Put(Current(One), "first");
            Put(Current(Two), "second-new");
            Put(Current(Three), "third");
            Put(Current("ShareArchiveSaveFile.sav"), "shared");
            Put(Current("UserSettingSaveGame.sav"), "settings");
            Put(Current("steam_autocloud.vdf"), "cloud");
            Put(Current("ArchiveSaveFile.2.sav.bak"), "other");
            Put(Current("ArchiveSaveFile.foo.sav"), "other");
            Put(Current(Path.Combine("nested", Two)), "nested");
            Directory.CreateDirectory(Current("empty"));
            Put(Path.Combine(live, B, Two), "other account");
            store = new SlotStore(root, A);
        }
        static void Run(string title, Action test)
        {
            root = Path.Combine(Path.GetTempPath(), "SBR-Test-" + Guid.NewGuid().ToString("N"), "Saved");
            try
            {
                Setup();
                test();
                Console.WriteLine("PASS " + title);
                passed++;
            }
            catch (Exception e)
            {
                Console.Error.WriteLine("FAIL " + title + ": " + e);
                failed++;
            }
            finally
            {
                string fixture = Path.GetDirectoryName(root);
                if (Directory.Exists(fixture)) Directory.Delete(fixture, true);
            }
        }

        // Use UTC offsets instead of sleeps so ordering does not depend on test speed.
        static void SetSlotTimes(int oneMs, int twoMs, int threeMs)
        {
            var origin = new DateTime(2025, 8, 20, 12, 34, 56, DateTimeKind.Utc);
            File.SetLastWriteTimeUtc(Current(One), origin.AddMilliseconds(oneMs));
            File.SetLastWriteTimeUtc(Current(Two), origin.AddMilliseconds(twoMs));
            File.SetLastWriteTimeUtc(Current(Three), origin.AddMilliseconds(threeMs));
        }

        static void TestBackupSlotChoices()
        {
            const string ten = "ArchiveSaveFile.10.sav";
            Run("backup picker marks slot 10 and sorts by descending save time", delegate {
                SetSlotTimes(0, 2000, 4000);
                Put(Current(ten), "tenth");
                File.SetLastWriteTimeUtc(Current(ten), File.GetLastWriteTimeUtc(Current(Three)).AddSeconds(2));
                bool complete;
                var rows = BackupSlotChoice.Read(store, out complete);
                Check(complete && rows.Select(r => r.File.Name).SequenceEqual(new[] { ten, Three, Two, One }),
                    "picker did not sort by actual modification time");
                Check(rows[0].IsCurrent && rows[0].Label == "第10档（当前）" && rows[1].Label == "第3档" &&
                    !rows.Skip(1).Any(r => r.IsCurrent) && !rows.Any(r => r.IsTiedLatest), "wrong current label");
                var text = rows[0].ToString();
                Check(text.StartsWith(rows[0].Label, StringComparison.Ordinal) &&
                    text.Contains(File.GetLastWriteTime(Current(ten)).ToString("yyyy-MM-dd HH:mm:ss")) &&
                    text.Contains("KB"), "missing slot, local time or size");
            });
            Run("reopening the backup picker tracks a newer low-numbered slot in this account only", delegate {
                SetSlotTimes(0, 2000, 4000);
                bool complete;
                var first = BackupSlotChoice.Read(store, out complete);
                Check(complete && first[0].File.Name == Three && first[0].IsCurrent, "initial slot");
                var next = File.GetLastWriteTimeUtc(Current(Three)).AddSeconds(10);
                File.SetLastWriteTimeUtc(Current(One), next);
                File.SetLastWriteTimeUtc(Path.Combine(live, B, Two), next.AddMinutes(1));
                File.SetLastWriteTimeUtc(Current("ShareArchiveSaveFile.sav"), next.AddMinutes(2));
                var rows = BackupSlotChoice.Read(store, out complete);
                Check(complete && rows.Select(r => r.File.Name).SequenceEqual(new[] { One, Three, Two }) &&
                    rows[0].Label == "第1档（当前）" && rows.Single(r => r.IsCurrent).File.Name == One,
                    "stale or unrelated file selected");
            });
            Run("backup picker compares sub-second timestamps before formatting them", delegate {
                SetSlotTimes(100, 900, 500);
                bool complete;
                var rows = BackupSlotChoice.Read(store, out complete);
                Check(complete && rows.Select(r => r.File.Name).SequenceEqual(new[] { Two, Three, One }) &&
                    rows.Single(r => r.IsCurrent).File.Name == Two && !rows.Any(r => r.IsTiedLatest),
                    "formatted second used instead of exact timestamp");
            });
            Run("tied newest slots are labeled together and ordered numerically", delegate {
                SetSlotTimes(0, 2000, 0);
                Put(Current(ten), "tenth");
                File.SetLastWriteTimeUtc(Current(ten), File.GetLastWriteTimeUtc(Current(Two)));
                bool complete;
                var rows = BackupSlotChoice.Read(store, out complete);
                Check(complete && rows.Select(r => r.File.Name).SequenceEqual(new[] { Two, ten, One, Three }),
                    "unstable order for equal timestamps");
                Check(!rows.Any(r => r.IsCurrent) && rows.Where(r => r.IsTiedLatest).Select(r => r.Label)
                    .SequenceEqual(new[] { "第2档（并列最新）", "第10档（并列最新）" }) &&
                    rows[2].Label == "第1档" && rows[3].Label == "第3档", "wrong tie marking");
            });
            Run("a single valid slot keeps its number and receives the current label", delegate {
                File.Delete(Current(One));
                File.Delete(Current(Three));
                bool complete;
                var row = BackupSlotChoice.Read(store, out complete).Single();
                Check(complete && row.File.Name == Two && row.IsCurrent && !row.IsTiedLatest &&
                    row.Label == "第2档（当前）", "single slot mislabeled");
            });
            Run("an account without numbered saves has no current slot", delegate {
                foreach (string name in new[] { One, Two, Three }) File.Delete(Current(name));
                bool complete;
                var rows = BackupSlotChoice.Read(store, out complete);
                Check(!complete && rows.Count == 0, "phantom current slot");
            });
            Run("an unreadable slot suppresses the current label without hiding valid saves", delegate {
                SetSlotTimes(0, 2000, 4000);
                Put(Current(Three), "");
                bool complete;
                var rows = BackupSlotChoice.Read(store, out complete);
                Check(!complete && rows.Select(r => r.File.Name).SequenceEqual(new[] { Two, One }) &&
                    rows.All(r => !r.IsCurrent && !r.IsTiedLatest) && rows[0].Label == "第2档",
                    "incomplete account incorrectly marked");
            });
            Run("duplicate slot numbers suppress current and tied-latest marks", delegate {
                SetSlotTimes(0, 2000, 0);
                string duplicate = Current("ArchiveSaveFile.02.sav");
                Put(duplicate, "duplicate");
                File.SetLastWriteTimeUtc(duplicate, File.GetLastWriteTimeUtc(Current(Two)));
                bool complete;
                var rows = BackupSlotChoice.Read(store, out complete);
                Check(!complete && rows.Count == 4 && rows.All(r => !r.IsCurrent && !r.IsTiedLatest),
                    "ambiguous slot numbers were marked");
            });
            Run("choosing an older row backs up only that row, not the newest file", delegate {
                SetSlotTimes(2000, 0, 4000);
                bool complete;
                var rows = BackupSlotChoice.Read(store, out complete);
                Check(complete && rows[0].IsCurrent && rows[2].File.Name == Two, "wrong backup choice");
                Unchanged(delegate {
                    var manual = store.Backup(rows[2].File, "older");
                    Check(store.Slots(manual).Single().Name == Two &&
                        File.ReadAllText(FileOf(manual)) == "second-new" && manual.Name.StartsWith("第2档_older_"),
                        "backup used list position as slot number");
                });
            });
            Run("current labels are confined to the backup picker and leave full restore order unchanged", delegate {
                SetSlotTimes(0, 4000, 2000);
                bool complete;
                var rows = BackupSlotChoice.Read(store, out complete);
                Check(complete && rows[0].IsCurrent && rows[0].File.Name == Two, "latest not shown");
                var manual = store.Backup(rows[0].File, "manual");
                Check(manual.Name.StartsWith("第2档_manual_") && !rows[0].File.ToString().Contains("当前"),
                    "current label leaked into a filename or common slot display");
                var group = store.BackupAll(rows.Select(r => r.File).ToList(), "all");
                var restored = store.Slots(group);
                Check(restored.Select(f => f.Name).SequenceEqual(new[] { One, Two, Three }) &&
                    store.Live().Select(f => f.Name).SequenceEqual(new[] { One, Two, Three }) &&
                    restored.All(f => !f.ToString().Contains("当前") && !f.ToString().Contains("并列最新")),
                    "picker sorting or labels affected other lists");
            });
        }

        static void TestRouteOrder()
        {
            Run("route matches all 142 PDF positions and 54 spirit entries", delegate {
                // Independent reference order. The two identical Erlang titles need a place for the second visit.
                string[] titles = (
                    "二郎显圣真君|牯护院|广智|幽魂|灵虚子|波里个浪|广谋|白衣秀士|金池长老|黑风大王|" +
                    "狼刺客|黑熊精|浪里个波|地狼|鼠弩手|沙国王＋沙二郎|石双双|石母|石中人|骨悚然|" +
                    "石先锋|石敢当|鼠司空|百目真人|沙大郎|疾蝠|虎先锋|狸侍长|黄袍员外|“虎先锋”|" +
                    "蝜蝂|小骊龙|赤髯龙|鼠禁卫|虎伥|疯虎|黄风大圣|赤尻马猴（一）|巡山鬼|亢金龙|" +
                    "魔将·莲眼|鼠都尉|夜叉奴|菇男|戒刀僧|魔将·妙音|隼居士|赤尻马猴（二）|亢金星君|青背龙|" +
                    "无量蝠|辰龙|寅虎|赤发鬼|不白（一）|不白（二）|浪里个浪|老人参精|不能|鸦香客|" +
                    "翠笠武师|魔将·妄相|魔将·劫波|海上僧|泥塑金刚|不空|不净|黄眉（一）|赤尻马猴（三）|黄眉（二）|" +
                    "二姐|幽灯鬼|怪茧|黑手道人（一）|虫校尉|琴螂仙|蝎太子|傀蛛士|百足虫|右手虫|" +
                    "小黄龙|儡蜱士|波里个波|猪八戒（一）|猪八戒（二）|蜻蜓精|紫蛛儿|虫总兵|蛇捕头|王灵官（初遇）|" +
                    "蘑女|黑手道人（二）|青冉冉|毒敌大王|蛇司药|靡道人|晦月魔君|百眼魔君|皓斧力士|褐铁战车|" +
                    "石父|黑脸鬼|灰铜战车|急如火＋快如风|鳖宝|燧统领|损坏的五行战车|地罗刹|雾里云＋云里雾|火焰山土地|" +
                    "阴阳鱼|红银战车|九叶灵芝精|兴烘掀·掀烘兴|燧先锋|火灵元母|赤金战车|波浪浪|兴烘掀＋掀烘兴|牯都督|" +
                    "璧水金睛兽|红孩儿|夜叉王|王灵官（决战）|跳浪蛟|毒统领（一）|毒统领（二）|金甲犀|浪波波|步云鹿|" +
                    "毒统领（三）|毒统领（四）|水木兽|凤翅将军|碧臂螂|石子|大石敢当|梅山二郎显圣真君|四大天王|二郎神|" +
                    "石猿|大圣残躯").Split('|');
                int[] spirits = {
                    4, 6, 7, 11, 14, 15, 16, 17, 20, 23, 24, 26, 28, 34, 35, 36, 39, 43,
                    44, 45, 47, 51, 54, 56, 58, 59, 60, 65, 66, 67, 72, 75, 76, 77, 78, 79,
                    82, 86, 88, 89, 91, 93, 95, 101, 102, 105, 106, 108, 109, 113, 114, 115, 116, 120
                };
                Check(titles.Length == 142 && spirits.Length == 54, "incomplete route fixture");
                for (int i = 0; i < titles.Length; i++)
                    Check(RouteOrder.Rank(titles[i]) == i + 1, "wrong route position for " + titles[i]);
                foreach (int rank in spirits)
                    Check(RouteOrder.Rank("精魄_" + titles[rank - 1]) == rank, "wrong spirit position " + rank);
            });
            Run("decorated notes distinguish overlaps, repeat encounters and unknown names", delegate {
                Check(RouteOrder.Rank("第二回_石敢当_战前") == 22 &&
                    RouteOrder.Rank("第六回_大石敢当_战前") == 137, "shorter name masked longer name");
                Check(RouteOrder.Rank("赤尻马猴（二）战前") == 48 &&
                    RouteOrder.Rank("精魄不白") == 56 &&
                    RouteOrder.Rank("梅山二郎显圣真君") == 138, "ambiguous encounter");
                Check(RouteOrder.Rank("日常练习") == Int32.MaxValue &&
                    RouteOrder.Rank("第2档_2025-01-01") == Int32.MaxValue, "unknown title assigned a rank");
            });
            Run("route recognizes alternate names, paired opponents, visits and common separators", delegate {
                Check(RouteOrder.Rank("大头") == 4 && RouteOrder.Rank("波波浪浪") == 6 &&
                    RouteOrder.Rank("波浪浪") == 118 && RouteOrder.Rank("斗笠和尚") == 61 &&
                    RouteOrder.Rank("蝎驸马") == 77, "alias");
                Check(RouteOrder.Rank("沙二郎") == 16 && RouteOrder.Rank("沙国王") == 16 &&
                    RouteOrder.Rank("快如风") == 104 && RouteOrder.Rank("雾里云") == 109 &&
                    RouteOrder.Rank("云里雾") == 109 && RouteOrder.Rank("多闻天王") == 139, "duo");
                Check(RouteOrder.Rank("魔将 - 莲眼") == 41 && RouteOrder.Rank("魔将妙音") == 46 &&
                    RouteOrder.Rank("毒统领_４") == 132 && RouteOrder.Rank("毒统领③") == 131 &&
                    RouteOrder.Rank("见鹿林右侧毒统领") == 132 &&
                    RouteOrder.Rank("第2次黑手道人") == 92 && RouteOrder.Rank("再战猪八戒") == 85 &&
                    RouteOrder.Rank("不白（一）精魄路线") == 55 && RouteOrder.Rank("王灵官_花果山") == 124 &&
                    RouteOrder.Rank("斯哈里国虎先锋") == 30 && RouteOrder.Rank("虎先锋_卧虎寺") == 27 &&
                    RouteOrder.Rank("兴烘掀 + 掀烘兴") == 119 && RouteOrder.Rank("兴烘掀·掀烘兴+备份") == 114,
                    "location, punctuation or visit");
                Check(RouteOrder.Rank("不能删除这个存档") == Int32.MaxValue &&
                    RouteOrder.Rank("精魄·不能") == 59 && RouteOrder.Rank("大石敢当战前_石敢当复习") == 137 &&
                    RouteOrder.Rank("第2回黄眉") == 68 && RouteOrder.Rank("黄眉2026年") == 68,
                    "incidental words, multiple names or dates");
            });
            Run("route groups real slots numerically and inserts unmatched titles into the timeline", delegate {
                const string ten = "ArchiveSaveFile.10.sav";
                Put(Legacy("牯护院_2023-07-01_13-00-00", A, ten), "tenth");
                Put(Legacy("第10档_广智_2023-01-01_00-00-00", A, Two), "misleading prefix");
                Put(Legacy("第10档_广智_2023-01-01_00-00-00", B, One), "unrelated");
                Put(Legacy("精魄_幽魂_2024-09-23_12-01-00", A, Two), "spirit");
                Put(Legacy("自由练习A_2022-01-01_00-00-00", A, Two), "older unknown");
                Put(Legacy("自由练习B_2023-06-01_00-00-00", A, Two), "newer unknown");
                store.Backup(Second(), "灵虚子战前");
                store.Backup(store.Live().Single(f => f.Name == One), "大圣残躯");
                var catalog = store.Backups();
                string before = TreeSnapshot(root, null);
                var rows = BackupList.Arrange(catalog, "User", BackupOrder.Route);
                Check(rows.Select(BackupList.Title).SequenceEqual(new[] {
                    "大圣残躯", "自由练习A", "第10档_广智", "自由练习B", "精魄_幽魂", "灵虚子战前", "牯护院"
                }), "incorrect group, route or fallback order");
                Check(before == TreeSnapshot(root, null), "listing modified files");
            });
            Run("route uses backup time, then copy number for the same encounter", delegate {
                const string earlier = "A_广智战前_2024-10-15_09-00-00";
                const string later = "B_广智战后_2024-10-15_10-00-00";
                foreach (string name in new[] { earlier, later + " (2)", later, later + " (10)" })
                    Put(Legacy(name, A, Two), "copy");
                Directory.SetLastWriteTime(Find(earlier).Path, new DateTime(2030, 10, 15));
                var catalog = store.Backups();
                var rows = BackupList.Arrange(catalog, "User", BackupOrder.Route, "广智");
                Check(rows.Select(s => s.Name).SequenceEqual(new[] { earlier, later, later + " (2)", later + " (10)" }),
                    "same encounter was sorted by name, directory time or text suffix");
            });
            Run("spirit saves stay chronological across midnight and after skill or nickname search", delegate {
                string[] names = {
                    "幽魂精魄_2025-12-31_23-59-59", "大头_2026-01-01_00-00-00", "幽魂精魄_2026-01-01_00-00-01"
                };
                foreach (string n in names.Reverse()) Put(Legacy(n, A, Two), n);
                var catalog = store.Backups();
                foreach (string q in new[] { "", "蓝大头", "幽魂", "禅击" })
                {
                    var filtered = BackupList.Arrange(catalog, "User", BackupOrder.Route, q);
                    Check(filtered.Select(x => x.Name).SequenceEqual(names), "incorrect spirit order for " + q);
                }
                var chosen = BackupList.Arrange(catalog, "User", BackupOrder.Route, "蓝大头");
                RestoreSecond(chosen[0], names[0], true);
                RestoreSecond(chosen[2], names[2], true);
            });
            Run("repeated visits to a named boss remain separate and each visit is chronological", delegate {
                string[] names = { "黑手道人（一）_2026-03-01_10-00-00", "黑手道人（一）_2026-03-01_12-00-00",
                    "黑手道人（二）_2026-03-01_08-00-00", "黑手道人（二）_2026-03-01_11-00-00" };
                foreach (string n in names.Reverse()) Put(Legacy(n, A, Two), n);
                var rows = BackupList.Arrange(store.Backups(), "", BackupOrder.Route);
                Check(rows.Select(b => b.Name).SequenceEqual(names), "different visits merged");
            });
            Run("a spirit with missing or invalid timestamps uses folder times inside the encounter", delegate {
                string[] names = { "狼刺客精魄甲", "狼刺客精魄乙_2026-01-02_12-00-00", "狼刺客精魄丙_2026-01-40_12-00-00" };
                foreach (string n in names.Reverse()) Put(Legacy(n, A, Two), n);
                Directory.SetLastWriteTime(Find(names[0]).Path, new DateTime(2026,1,1));
                Directory.SetLastWriteTime(Find(names[1]).Path, new DateTime(2026,1,8));
                Directory.SetLastWriteTime(Find(names[2]).Path, new DateTime(2026,1,3));
                var rows = BackupList.Arrange(store.Backups(), "Legacy", BackupOrder.Route);
                Check(rows.Select(b => b.Name).SequenceEqual(names), "fallback priority or direction");
            });
            Run("unmatched notes interleave repeated multi-slot encounters without migrating to another group", delegate {
                string[] names = { "广智_2026-02-01_09-00-00", "村口_2026-02-01_09-00-00",
                    "林间_2026-02-01_10-00-00", "广智_2026-02-01_11-00-00", "幽魂_2026-02-01_12-00-00",
                    "补给_2026-02-01_12-30-00", "幽魂_2026-02-01_13-00-00" };
                foreach (string n in names.Reverse()) foreach (string f in new[]{ One, Two }) Put(Legacy(n, A, f), n);
                Put(Legacy("广智_2026-02-01_14-00-00", A, Two), "single");
                var rows = BackupList.Arrange(store.Backups(), "User", BackupOrder.Route);
                Check(rows[0].Name.EndsWith("14-00-00", StringComparison.Ordinal) &&
                    rows.Skip(1).Select(x => x.Name).SequenceEqual(names), "bad block or slot order");
            });
            Run("several unmatched rows fill consecutive gaps in the same boss with unchanged paths", delegate {
                string[] names = { "广智战前_2026-01-01_09-00-00", "探路甲_2026-01-01_09-03-00",
                    "探路乙_2026-01-01_09-05-00", "广智重试_2026-01-01_09-10-00",
                    "上香_2026-01-01_09-11-00", "广智战后_2026-01-01_09-12-00" };
                foreach (string n in names.Reverse()) Put(Legacy(n, A, Two), n);
                var all = store.Backups();
                string snapshot = TreeSnapshot(root, null);
                var rows = BackupList.Arrange(all, "User", BackupOrder.Route);
                Check(rows.Select(x=>x.Name).SequenceEqual(names), "wrong gap or time");
                Check(rows.All(x=>all.Contains(x)) && snapshot==TreeSnapshot(root,null), "sort altered files or paths");
                var filtered = BackupList.Arrange(all, "User", BackupOrder.Route, "探路");
                Check(filtered.SequenceEqual(rows.Skip(1).Take(2)), "filter changed order");
                RestoreSecond(filtered[1],names[2],true);
            });
            Run("a midnight gap between a spirit and its alias survives search, clear and restore", delegate {
                string[] names = { "幽魂精魄_2025-12-31_23-59-59", "夜间散步_2026-01-01_00-00-00",
                    "大头_2026-01-01_00-00-01" };
                foreach (string n in names.Reverse()) Put(Legacy(n, A, Two), n);
                var all = store.Backups();
                var rows = BackupList.Arrange(all, "User", BackupOrder.Route);
                Check(rows.Select(x=>x.Name).SequenceEqual(names), "spirit gap");
                foreach (string term in new[]{"蓝大头","幽魂","禅击"})
                    Check(BackupList.Arrange(all,"User",BackupOrder.Route,term).SequenceEqual(new[]{rows[0],rows[2]}), "alias scope");
                var cleared = BackupList.Arrange(all,"User",BackupOrder.Route,"");
                Check(cleared.SequenceEqual(rows) && BackupList.FindIndex(cleared,rows[1].Path)==1, "lost selection");
                RestoreSecond(cleared[1],names[1],true);
            });
            Run("matching timestamps put all known duplicates before unknown duplicate numbers", delegate {
                const string a="虎先锋_2026-01-01_10-00-00", b="练习_2026-01-01_10-00-00";
                string[] names={a,a+" (2)",a+" (10)",b,b+" (2)",b+" (10)",
                    "虎先锋_2026-01-01_10-00-01","补给_2026-01-01_10-00-01"};
                foreach(string n in names.Reverse()) Put(Legacy(n,A,Two),n);
                Check(BackupList.Arrange(store.Backups(),"",BackupOrder.Route).Select(x=>x.Name).SequenceEqual(names),"tie");
            });
            Run("an undated legacy folder fits between spirit copies by folder time", delegate {
                string[] names={"狼刺客_2026-01-01_23-59-59","草丛探索","狼刺客精魄_2026-01-02_00-00-01"};
                foreach (string n in names) Put(Legacy(n,A,Two),n);
                Directory.SetLastWriteTime(Find(names[1]).Path,new DateTime(2026,1,2));
                Check(BackupList.Arrange(store.Backups(),"Legacy",BackupOrder.Route).Select(x=>x.Name).SequenceEqual(names),"directory fallback");
            });
            Run("a unique same-boss gap takes priority over a different out-of-order encounter", delegate {
                string[] names={"广智_2026-01-01_09-00-00","返程_2026-01-01_10-30-00","广智_2026-01-01_11-00-00",
                    "幽魂_2026-01-01_10-00-00","小憩_2026-01-01_11-30-00"};
                foreach(string n in names.Reverse()) Put(Legacy(n,A,Two),n);
                Check(BackupList.Arrange(store.Backups(),"",BackupOrder.Route).Select(x=>x.Name).SequenceEqual(names),"gap priority or fallback");
            });
            Run("overlapping intervals use the furthest active encounter and never duplicate a row", delegate {
                string[] names={"广智_2026-02-01_09-00-00","广智_2026-02-01_12-00-00",
                    "幽魂_2026-02-01_10-00-00","山路探索_2026-02-01_10-30-00","幽魂_2026-02-01_11-00-00",
                    "返回营地_2026-02-01_13-00-00"};
                foreach(string n in names.Reverse()) Put(Legacy(n,A,Two),n);
                var rows=BackupList.Arrange(store.Backups(),"",BackupOrder.Route);
                Check(rows.Select(x=>x.Name).SequenceEqual(names) && rows.Distinct().Count()==names.Length,"overlap resolution");
            });
            Run("renaming into and out of a spirit gap retains the original backup time and contents", delegate {
                string[] names={"狼刺客_2026-02-01_09-00-00","灵虚子_2026-02-01_10-00-00","狼刺客_2026-02-01_11-00-00"};
                foreach(string n in names) Put(Legacy(n,A,Two),n);
                var before=Find(names[1]);
                var renamed=store.Rename(before,"临时练习");
                var rows=BackupList.Arrange(store.Backups(),"User",BackupOrder.Route);
                Check(rows[1].Path==renamed.Path && BackupList.Time(renamed)==BackupList.Time(before),"rename into gap");
                var after=store.Rename(renamed,"灵虚子");
                rows=BackupList.Arrange(store.Backups(),"User",BackupOrder.Route);
                Check(rows[0].Path==after.Path && rows.Count==3,"rename out of gap");
                RestoreSecond(rows[0],names[1],true);
            });
            Run("other sort modes retain their direction for repeated identical boss titles", delegate {
                string early = "虎先锋_2025-01-01_08-00-00", late = "虎先锋_2025-01-01_09-00-00";
                foreach (string n in new[]{ late, early }) Put(Legacy(n, A, Two), n);
                var all = store.Backups();
                foreach (BackupOrder mode in Enum.GetValues(typeof(BackupOrder)))
                {
                    bool ascending = mode == BackupOrder.Route || mode == BackupOrder.Manual || mode == BackupOrder.Oldest;
                    var rows = BackupList.Arrange(all, "User", mode, "虎哥");
                    Check(rows.Select(x => x.Name).SequenceEqual(ascending ? new[]{early, late} : new[]{late, early}),
                        "unexpected time direction " + mode);
                }
            });
            Run("route keeps multi-slot groups distinct even when their summaries match", delegate {
                const string first = "大圣残躯", second = "广智", third = "幽魂";
                foreach (string name in new[] { first, second, third })
                {
                    foreach (string file in new[] { One, Two, Three, "ArchiveSaveFile.4.sav" })
                        Put(Legacy(name, A, file), name);
                    Put(Legacy(name, A, name == third ? "ArchiveSaveFile.10.sav" : "ArchiveSaveFile.5.sav"), name);
                }
                Put(Legacy("单档", A, Three), "single");
                Put(Legacy("牯护院", A, "UserSettingSaveGame.sav"), "unusable");
                var rows = BackupList.Arrange(store.Backups(), "User", BackupOrder.Route);
                Check(rows.Select(s => s.Name).SequenceEqual(new[] { "单档", second, first, third, "牯护院" }),
                    "slot groups interleaved, missing or duplicated");
                Check(rows[1].SlotLabel == rows[3].SlotLabel, "expected an identical summary for this fixture");
            });
            Run("renaming and filtering in route order preserve the chosen restore target", delegate {
                var backup = store.Backup(Second(), "灵虚子战前");
                Put(Legacy("幽魂战前_2024-10-03_11-20-30", A, Two), "wanted second");
                Put(Legacy("牯护院战后", A, Two), "hidden");
                var initial = BackupList.Arrange(store.Backups(), "User", BackupOrder.Route, "战前");
                Check(initial.Count == 2 && initial[0].Kind == "Legacy", "initial route order");
                var chosen = initial[0];
                var renamed = store.Rename(backup, "广智战前");
                var filtered = BackupList.Arrange(store.Backups(), "User", BackupOrder.Route, "战前");
                int index = BackupList.FindIndex(filtered, chosen.Path);
                Check(filtered.Count == 2 && index == 1 && filtered[0].Path == renamed.Path, "stale route after rename");
                RestoreSecond(filtered[index], "wanted second", true);
            });
        }

        static void MockProgram(string saved)
        {
            Put(Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(saved)), "b1.exe"), "mock program");
        }

        static string MockInstall(string parent, bool program, bool account)
        {
            string game = Path.Combine(root, parent, "BlackMythWukong");
            string folder = Path.Combine(game, "b1", "Saved");
            Directory.CreateDirectory(folder);
            if (program) MockProgram(folder);
            if (account) Put(Path.Combine(folder, "SaveGames", A, One), parent);
            return game;
        }

        static string SavedAt(string game) { return Path.Combine(game, "b1", "Saved"); }

        static void TestInstallEvidence()
        {
            Run("the registered game wins over a nearby backup and old cached folder with an identical account", delegate {
                string backup = MockInstall("备份", false, true), game = MockInstall("本地游戏", true, true);
                string before = TreeSnapshot(root, null);
                foreach (string old in new[] { "", SavedAt(backup), backup })
                {
                    var result = GamePaths.Detect(old, backup, new[] { game }, null, new[] { backup });
                    Check(result.Kind == GamePaths.Source.Registered && result.Folder == SavedAt(game), "backup won");
                    Check(result.Usable && result.Binding == "", "automatic selection became manual");
                }
                Check(before == TreeSnapshot(root, null), "discovery wrote files");
            });
            Run("a copy without a program is never enabled even with both SaveGames and backup folders", delegate {
                string backup = MockInstall("副本", false, true);
                Directory.CreateDirectory(Path.Combine(SavedAt(backup), "SBR_SingleSlot", "Manual"));
                var result = GamePaths.Detect(SavedAt(backup), backup, new[]{backup}, null, new[]{backup});
                Check(!result.Usable && result.Folder == "", "directory structure was mistaken for a game");
            });
            Run("a complete copy beside the tool is weaker than the Steam client's app manifest", delegate {
                string copy = MockInstall("完整备份", true, true);
                string steam = Path.Combine(root, "Steam"), apps = Path.Combine(steam, "steamapps");
                string game = MockInstall(Path.Combine(apps, "common"), true, true);
                Put(Path.Combine(apps,"appmanifest_2358720.acf"),"\"appid\" \"2358720\" \"installdir\" \"BlackMythWukong\"");
                var result = GamePaths.Detect(SavedAt(copy), copy, null, new[] {steam}, new[] {copy});
                Check(result.Usable && result.Folder == SavedAt(game), "complete copy won");
            });
            Run("an empty real Saved outranks a recent backup with accounts", delegate {
                string copy = MockInstall("备份", false, true), game = MockInstall("游戏", true, false);
                var result = GamePaths.Detect(SavedAt(copy), copy, new[]{game}, null, null);
                Check(result.Folder == SavedAt(game) && GamePaths.Accounts(result.Folder).Length == 0, "wrong folder");
            });
            Run("a registered game without Saved never falls back to a populated copy or creates Saved", delegate {
                string copy = MockInstall("备份", true, true), game = MockInstall("游戏", true, false);
                Directory.Delete(SavedAt(game));
                var result = GamePaths.Detect(SavedAt(copy), copy, new[]{game}, null, new[]{copy});
                Check(result.Folder == "" && !result.Usable && !Directory.Exists(SavedAt(game)), "fallback or creation");
            });
            Run("two registered installs stay unresolved in either order even with a cached path", delegate {
                string g = MockInstall("游戏1", true, true), h = MockInstall("游戏2", true, false);
                foreach (var roots in new[] {new[] {g,h}, new[] {h,g}})
                {
                    var result = GamePaths.Detect(SavedAt(g), g, roots, null, new[]{g});
                    Check(result.Kind == GamePaths.Source.Ambiguous && result.Folder == "" && !result.Usable, "guessed");
                }
            });
            Run("confirming one of two platform installs retains the registration requirement", delegate {
                string g = MockInstall("游戏1", true, true), h = MockInstall("游戏2", true, true);
                var result = GamePaths.Detect("", "", new[]{g,h}, null, null);
                var chosen = GamePaths.Confirm(h, result);
                Check(chosen.Binding == "installed" && chosen.Folder == SavedAt(h), "lost registration");
                string copy = MockInstall("副本", true, true);
                Check(GamePaths.Confirm(copy, result).Binding == "game", "arbitrary path promoted");
            });
            Run("registry and Steam references to the same install collapse to one", delegate {
                string steam = Path.Combine(root, "Steam"), apps = Path.Combine(steam, "steamapps");
                string game = MockInstall(Path.Combine(apps, "common"), true, true);
                Put(Path.Combine(apps,"appmanifest_2358720.acf"),"\"installdir\" \"BlackMythWukong\"");
                var result = GamePaths.Detect("", game, new[]{game, game + Path.DirectorySeparatorChar}, new[]{steam}, null);
                Check(result.Folder == SavedAt(game) && result.Usable, "false ambiguity");
            });
            Run("a lone unregistered full copy is only a suggestion, including old automatic paths", delegate {
                string copy = MockInstall("完整副本", true, true);
                var result = GamePaths.Detect(SavedAt(copy), copy, null, null, null);
                Check(result.Kind == GamePaths.Source.Suggestion && result.Folder == SavedAt(copy) && !result.Usable,
                    "no confirmation required");
            });
            Run("two portable installs are never distinguished by time, accounts or tool location", delegate {
                string a = MockInstall("一", true, true), b = MockInstall("二", true, true);
                var result = GamePaths.Detect(SavedAt(a), a, null, null, new[] {b,a});
                Check(result.Kind == GamePaths.Source.Ambiguous && !result.Usable && result.Folder == "", "chose one");
            });
            Run("a lone shipping executable is valid evidence at an installation root", delegate {
                string game = MockInstall("游戏", false, true);
                Put(Path.Combine(game, "b1", "Binaries", "Win64", "b1-Win64-Shipping.exe"), "program");
                var result = GamePaths.Detect("", "", new[]{game}, null, null);
                Check(result.Usable && result.Folder == SavedAt(game), "shipping path");
            });
            Run("a mismatched app ID cannot promote the wrong directory to registered", delegate {
                string steam = Path.Combine(root, "Steam"), apps = Path.Combine(steam, "steamapps");
                MockInstall(Path.Combine(apps, "common"), true, true);
                Put(Path.Combine(apps,"appmanifest_2358720.acf"),"\"appid\" \"1234\" \"installdir\" \"BlackMythWukong\"");
                Check(!GamePaths.Detect("", "", null, new[]{steam}, null).Usable, "invalid manifest accepted");
            });
            Run("a confirmed portable install survives a restart and expires when the game is removed", delegate {
                string game = MockInstall("便携", true, true), folder = SavedAt(game);
                var chosen = GamePaths.Confirm(game, null);
                Check(chosen.Usable && chosen.Folder == folder && chosen.Binding == "game", "manual confirmation");
                Check(GamePaths.Recall(folder, folder, chosen.Binding).Folder == folder, "not remembered");
                File.Delete(Path.Combine(game, "b1.exe"));
                Check(GamePaths.Recall(folder, folder, chosen.Binding) == null, "stale copy still trusted");
            });
            Run("a missing, mismatched or unknown marker never counts as confirmation", delegate {
                string g = SavedAt(MockInstall("游戏", true, true)), copy = SavedAt(MockInstall("备份", false, true));
                Check(GamePaths.Recall(copy, null, null) == null, "legacy path was trusted");
                Check(GamePaths.Recall(copy, g, "custom") == null, "marker followed another path");
                Check(GamePaths.Recall(g, g, "other") == null, "unknown marker accepted");
                Check(GamePaths.Recall(copy, copy, "game") == null, "missing program accepted");
                Reject(delegate { GamePaths.Confirm(Path.Combine(g,"not_found"), null); });
            });
            Run("choosing a custom root is remembered only while the same folder exists", delegate {
                string path = Path.Combine(root, "custom");
                Directory.CreateDirectory(Path.Combine(path, "SaveGames"));
                var manual = GamePaths.Confirm(path, null);
                Check(manual.Binding == "custom" && GamePaths.Recall(path, path, manual.Binding).Usable, "custom rejected");
                Directory.Delete(path,true);
                Check(GamePaths.Recall(path, path, manual.Binding) == null, "deleted path remembered");
            });
            Run("backup and restore use only the verified game, leaving the duplicate tree byte-for-byte intact", delegate {
                string copy = MockInstall("备份", false, true), game = MockInstall("游戏", true, true);
                string before = TreeSnapshot(copy, null);
                var result = GamePaths.Detect(SavedAt(copy), copy, new[]{game}, null, null);
                var active = new SlotStore(result.Folder, A);
                var saved = active.Backup(active.Live().Single(), "练习");
                string file = Path.Combine(SavedAt(game), "SaveGames", A, One);
                Put(file, "after");
                active.Restore(saved, active.Slots(saved).Single());
                Check(File.ReadAllText(file) == "游戏" && TreeSnapshot(copy, null) == before, "wrong target");
            });
        }

        static int Main()
        {
            TestBackupSlotChoices();
            TestRouteOrder();
            TestInstallEvidence();
            Run("path finder keeps the field blank when no game Saved folder exists and creates nothing", delegate {
                string game = Path.Combine(root, "Games", "BlackMythWukong");
                Put(Path.Combine(game, "b1.exe"), "program");
                Directory.CreateDirectory(Path.Combine(game, "b1"));
                string before = TreeSnapshot(root, null);
                Check(GamePaths.Find("", game, new[] { game }, new string[0]) == String.Empty,
                    "must not preselect the install root, b1 or an invented folder");
                Check(before == TreeSnapshot(root, null), "discovery wrote to the game tree");
            });
            Run("a file named Saved is not a directory", delegate {
                string game = Path.Combine(root, "BlackMythWukong");
                string file = Path.Combine(game, "b1", "Saved");
                Put(file, "keep me");
                Check(GamePaths.Find(file, game, new[] { game }, new string[0]) == String.Empty &&
                    File.ReadAllText(file) == "keep me", "accepted or changed a file");
            });
            Run("an existing empty Saved folder is preselected even before a first save", delegate {
                string game = Path.Combine(root, "测试 游戏", "BlackMythWukong");
                string savedPath = Path.Combine(game, "b1", "Saved");
                MockProgram(savedPath);
                Directory.CreateDirectory(savedPath);
                Check(GamePaths.Find("", "", new[] { game }, new string[0]) == savedPath,
                    "SaveGames and accounts are not prerequisites for preselection");
                Check(!Directory.EnumerateFileSystemEntries(savedPath).Any(), "finder populated Saved");
            });
            Run("preferred standard location is normalized and retained over a second installed copy", delegate {
                string game = Path.Combine(root, "我的游戏", "BlackMythWukong");
                string b1 = Path.Combine(game, "b1"), savedPath = Path.Combine(b1, "Saved");
                string saves = Path.Combine(savedPath, "SaveGames");
                string other = Path.Combine(root, "Other", "BlackMythWukong");
                Put(Path.Combine(saves, A, One), "chosen");
                Put(Path.Combine(other, "b1", "Saved", "SaveGames", B, Two), "other");
                foreach (string path in new[] { game, b1, savedPath, saves })
                    Check(GamePaths.Confirm(path, null).Folder == savedPath &&
                        GamePaths.Recall(savedPath, savedPath, "custom").Folder == savedPath,
                        "lost existing preference " + path);
            });
            Run("opening the picker again redetects moved and removed installations", delegate {
                string game = Path.Combine(root, "A", "BlackMythWukong");
                string old = Path.Combine(game, "b1", "Saved");
                string next = Path.Combine(root, "B", "BlackMythWukong");
                string moved = Path.Combine(next, "b1", "Saved");
                MockProgram(old);
                Directory.CreateDirectory(old);
                Directory.CreateDirectory(Path.GetDirectoryName(next));
                string[] installs = { game, next };
                Check(GamePaths.Find(old, "", installs, new string[0]) == old, "first location");
                Directory.Move(game, next);
                Check(GamePaths.Find(old, "", installs, new string[0]) == moved, "stale location was reused");
                Directory.Delete(moved);
                Check(GamePaths.Find(moved, "", installs, new string[0]) == String.Empty,
                    "a removed directory remained preselected");
            });
            Run("a portable tool can find a game next to it or above its own subfolder", delegate {
                string parent = Path.Combine(root, "Portable");
                string game = Path.Combine(parent, "BlackMythWukong");
                string savedPath = Path.Combine(game, "b1", "Saved");
                string nested = Path.Combine(game, "tools", "存档工具", "bin");
                MockProgram(savedPath);
                Directory.CreateDirectory(savedPath);
                Directory.CreateDirectory(nested);
                foreach (string tool in new[] { parent, game, nested })
                    Check(GamePaths.Find("", tool, new string[0], new string[0]) == savedPath,
                        "missed portable layout " + tool);
            });
            Run("Steam default library resolves to Saved and not to SaveGames or an account", delegate {
                string steam = Path.Combine(root, "Steam");
                string savedPath = Path.Combine(steam, "steamapps", "common", "BlackMythWukong", "b1", "Saved");
                MockProgram(savedPath);
                Put(Path.Combine(savedPath, "SaveGames", A, Two), "current");
                Check(GamePaths.Find("", "", new string[0], new[] { steam }) == savedPath, "wrong Steam level");
            });
            Run("modern Steam libraries prefer a game with its executable over an empty leftover", delegate {
                string steam = Path.Combine(root, "Steam"), lib = Path.Combine(root, "自定义 库");
                string stale = Path.Combine(steam, "steamapps", "common", "BlackMythWukong", "b1", "Saved");
                string savedPath = Path.Combine(lib, "steamapps", "common", "BlackMythWukong", "b1", "Saved");
                Directory.CreateDirectory(stale);
                MockProgram(savedPath);
                Put(Path.Combine(savedPath, "SaveGames", B, One), "active");
                Put(Path.Combine(steam, "steamapps", "libraryfolders.vdf"),
                    "\"libraryfolders\"\r\n{\r\n\t\"0\"\r\n\t{\r\n\t\t\"path\"\t\"" +
                    steam.Replace("\\", "\\\\") + "\"\r\n\t}\r\n\t\"1\"\r\n\t{\r\n\t\t\"path\"\t\"" +
                    lib.Replace("\\", "\\\\") + "\"\r\n\t\t\"apps\"\r\n\t\t{\r\n\t\t\t\"2358720\"\t\"12345\"\r\n\t\t}\r\n\t}\r\n}");
                string before = TreeSnapshot(root, null);
                Check(GamePaths.Find("", "", new string[0], new[] { steam }) == savedPath, "missed active library");
                Check(before == TreeSnapshot(root, null), "Steam detection modified data");
            });
            Run("legacy numbered Steam library entries work without an app manifest", delegate {
                string steam = Path.Combine(root, "Steam"), lib = Path.Combine(root, "Other Library");
                string savedPath = Path.Combine(lib, "steamapps", "common", "BlackMythWukong", "b1", "Saved");
                MockProgram(savedPath);
                Directory.CreateDirectory(savedPath);
                Put(Path.Combine(steam, "steamapps", "libraryfolders.vdf"),
                    "\"LibraryFolders\"\n{\n\t\"1\"\t\t\"" + lib.Replace("\\", "\\\\") + "\"\n}");
                Check(GamePaths.Find("", "", new string[0], new[] { steam }) == savedPath, "old VDF layout");
            });
            Run("the game's Steam manifest resolves a customized install directory", delegate {
                string steam = Path.Combine(root, "Steam");
                string apps = Path.Combine(steam, "steamapps");
                string savedPath = Path.Combine(apps, "common", "Wukong Custom", "b1", "Saved");
                MockProgram(savedPath);
                Put(Path.Combine(savedPath, "SaveGames", A, Two), "game");
                Put(Path.Combine(apps, "appmanifest_2358720.acf"),
                    "\"AppState\"\n{\n\t\"appid\"\t\"2358720\"\n\t\"installdir\"\t\"Wukong Custom\"\n}");
                Check(GamePaths.Find("", "", new string[0], new[] { steam }) == savedPath, "manifest install path");
            });
            Run("path selection accepts empty Saved without creating an account and refreshes after first save", delegate {
                string game = Path.Combine(root,"游戏目录","BlackMythWukong");
                string savedPath=Path.Combine(game,"b1","Saved");
                MockProgram(savedPath);
                Directory.CreateDirectory(savedPath);
                Check(GamePaths.Confirm(savedPath,null).Folder==savedPath && GamePaths.Accounts(savedPath).Length==0,"empty folder");
                string saves=Path.Combine(savedPath,"SaveGames");
                Check(!Directory.Exists(saves),"wrote SaveGames");
                Directory.CreateDirectory(saves);
                Check(GamePaths.ResolveSelection(saves)==savedPath && GamePaths.Accounts(savedPath).Length==0,"empty account list");
                Put(Path.Combine(saves,B,One),"second"); Put(Path.Combine(saves,A,One),"first");
                Check(GamePaths.Accounts(savedPath).SequenceEqual(new[]{A,B}),"did not refresh account list");
            });
            Run("missing folder, stale path and relative paths never default to a working directory", delegate {
                Check(GamePaths.Find(null,null,null,null)=="" && GamePaths.Accounts("").Length==0,"null inputs");
                Check(GamePaths.ResolveSelection(".")=="" && GamePaths.ResolveSelection("Saved")=="","relative path");
                Check(GamePaths.Find(Path.Combine(root,"missing"),"",null,null)=="","stale folder");
                Check(GamePaths.Find(@"\\host\share\BlackMythWukong\b1\Saved","",null,null)=="","UNC path");
            });
            Run("custom save roots continue to work and the chooser prefers a detected game", delegate {
                string path=Path.Combine(root,"OtherRoot");
                Put(Path.Combine(path,"SaveGames",A,One),"data");
                Check(GamePaths.ResolveSelection(path)==path,"custom root");
                Check(GamePaths.Find(path,null,null,null)=="","unrelated custom path offered as an install");
                Check(GamePaths.ResolveSelection(Path.Combine(path,"SaveGames"))==path,"custom SaveGames");
                string installed=Path.Combine(root,"alt","BlackMythWukong");
                string savedPath=Path.Combine(installed,"b1","Saved");
                MockProgram(savedPath);
                Directory.CreateDirectory(savedPath);
                Check(GamePaths.Find(path,null,new[]{installed},null)==savedPath,"wrong initial selection");
            });
            Run("a broken Steam manifest cannot select another game or escape its library", delegate {
                string steam=Path.Combine(root,"Steam");
                string apps=Path.Combine(steam,"steamapps");
                Directory.CreateDirectory(Path.Combine(apps,"unrelated","b1","Saved"));
                Directory.CreateDirectory(Path.Combine(apps,"common","OtherGame","b1","Saved"));
                Put(Path.Combine(apps,"appmanifest_2358720.acf"),"\"installdir\" \"../unrelated\"");
                Put(Path.Combine(apps,"appmanifest_1234.acf"),"\"installdir\" \"OtherGame\"");
                Put(Path.Combine(apps,"libraryfolders.vdf"),"\"path\" \"unterminated");
                Check(GamePaths.Find("","",null,new[]{steam})=="","wrong game path");
            });
            Run("a library in the older config location works with an app list and inline fields", delegate {
                string steam=Path.Combine(root,"Steam"), lib=Path.Combine(root,"其他 库");
                string savedPath=Path.Combine(lib,"steamapps","common","BlackMythWukong","b1","Saved");
                MockProgram(savedPath);
                Directory.CreateDirectory(savedPath);
                string jsonPath=lib.Replace("\\","\\\\");
                Put(Path.Combine(steam,"config","libraryfolders.vdf"),"\"libraryfolders\" { \"1\" { \"path\" \""+jsonPath+"\" \"apps\" { \"2358720\" \"100\" } } }");
                Check(GamePaths.Find("","",null,new[]{steam})==savedPath,"config libraries");
            });

            Run("manual ordering starts from the route and survives successive moves and a fresh catalog", delegate {
                string[] names = { "广智", "幽魂", "灵虚子", "广谋" };
                foreach (string name in names.Reverse()) Put(Legacy(name, A, Two), name);
                string data = Path.Combine(root, "OrderData");
                var order = new ManualOrder(store, data);
                var all = store.Backups();
                Check(!order.HasSavedOrder && order.Arrange(all, "", "").SequenceEqual(
                    BackupList.Arrange(all, "", BackupOrder.Route)), "unexpected initial order");
                string files = TreeSnapshot(Path.Combine(root, "SBR_SaveGamesBackup"), null);
                Unchanged(delegate {
                    order.Move(all, "", "", 3, 0);
                    order.Move(all, "", "", 1, 3);
                });
                var reopened = new ManualOrder(new SlotStore(root, A), data);
                Check(reopened.HasSavedOrder && File.Exists(reopened.FilePath), "order not persisted");
                Check(reopened.Arrange(store.Backups().AsEnumerable().Reverse(), "", "").Select(x => x.Name)
                    .SequenceEqual(new[] { "广谋", "幽魂", "灵虚子", "广智" }), "wrong order after restart");
                Check(files == TreeSnapshot(Path.Combine(root, "SBR_SaveGamesBackup"), null), "backup files changed");
            });
            Run("manual ordering distinguishes identical names in separate sources and restores by path", delegate {
                var manual = store.Backup(Second(), "幽魂精魄");
                Put(Legacy(manual.Name, A, Two), "legacy bytes");
                string data = Path.Combine(root, "OrderData");
                var order = new ManualOrder(store, data);
                var all = store.Backups();
                var expected = order.Arrange(all, "User", "").Select(x => x.Path).Reverse().ToArray();
                order.Move(all, "User", "", 1, 0);
                var rows = new ManualOrder(store, data).Arrange(store.Backups(), "User", "蓝大头");
                Check(rows.Count == 2 && rows.Select(x => x.Path).SequenceEqual(expected), "same name collision");
                RestoreSecond(rows[0], rows[0].Kind == "Legacy" ? "legacy bytes" : "second-new", true);
                RestoreSecond(rows[1], rows[1].Kind == "Legacy" ? "legacy bytes" : "second-new", true);
            });
            Run("manual moves in alias results preserve the positions of all hidden rows", delegate {
                string[] names = { "幽魂_2026-01-01_09-00-00", "山路_2026-01-01_09-15-00",
                    "幽魂_2026-01-01_09-30-00", "休息_2026-01-01_09-45-00", "幽魂_2026-01-01_10-00-00" };
                foreach (string name in names) Put(Legacy(name, A, Two), name);
                string data = Path.Combine(root, "OrderData");
                new ManualOrder(store, data).Move(store.Backups(), "User", "蓝大头", 2, 0);
                var reopened = new ManualOrder(store, data);
                var all = store.Backups();
                Check(reopened.Arrange(all, "", "").Select(x => x.Name).SequenceEqual(
                    new[] { names[4], names[1], names[0], names[3], names[2] }), "filtered movement displaced hidden rows");
                Check(reopened.Arrange(all, "User", "禅击").Select(x => x.Name).SequenceEqual(
                    new[] { names[4], names[0], names[2] }), "alias search lost the saved order");
            });
            Run("reordering automatic copies does not move hidden manual backups or change their data", delegate {
                AutoCopies(3);
                store.Backup(Second(), "幽魂");
                string data = Path.Combine(root, "OrderData");
                var order = new ManualOrder(store, data);
                var all = store.Backups();
                var before = order.Arrange(all, "", "");
                var automatic = before.Where(x => x.Kind == "Auto").ToList();
                var expected = new Queue<BackupSet>(new[] { automatic[1], automatic[2], automatic[0] });
                var paths = before.Select(x => x.Kind == "Auto" ? expected.Dequeue().Path : x.Path).ToArray();
                string files = TreeSnapshot(store.Home, null);
                order.Move(all, "Auto", "", 0, 2);
                var reopened = new ManualOrder(store, data);
                Check(reopened.Arrange(store.Backups(), "", "").Select(x => x.Path).SequenceEqual(paths), "category leakage");
                Check(files == TreeSnapshot(store.Home, null), "reordering touched backup contents");
            });
            Run("manual ranking tolerates new and removed backups without resurrecting entries", delegate {
                foreach (string name in new[] { "广智", "幽魂", "灵虚子" }) Put(Legacy(name, A, Two), name);
                string data = Path.Combine(root, "OrderData");
                new ManualOrder(store, data).Move(store.Backups(), "", "", 2, 0);
                Put(Legacy("广谋", A, Two), "new");
                store.Remove(Find("幽魂"));
                var rows = new ManualOrder(store, data).Arrange(store.Backups(), "", "");
                Check(rows.Count == 3 && rows.Count(x => x.Name == "广谋") == 1 &&
                    rows.Where(x => x.Name != "广谋").Select(x => x.Name).SequenceEqual(new[] { "灵虚子", "广智" }),
                    "survivor order or new backup lost");
            });
            Run("renaming an already moved multi-slot backup preserves its rank and chosen restore slot", delegate {
                var group = Pair("广智");
                Put(Legacy("幽魂", A, Two), "other backup");
                string data = Path.Combine(root, "OrderData");
                var order = new ManualOrder(store, data);
                order.Move(store.Backups(), "", "", 1, 0);
                var changed = store.Rename(group, "大圣残躯");
                order.Rename(group, changed);
                var rows = new ManualOrder(store, data).Arrange(store.Backups(), "", "");
                Check(rows.Count == 2 && rows[0].Path == changed.Path && rows[1].Name == "幽魂", "renamed group lost rank");
                RestoreSecond(rows[0], "old two", true);
            });
            Run("manual orders are scoped by account and by game root", delegate {
                string data = Path.Combine(root, "OrderData"), otherRoot = Path.Combine(root, "OtherSaved");
                Put(Path.Combine(otherRoot, "SaveGames", A, Two), "other live");
                foreach (string name in new[] { "广智", "幽魂" })
                {
                    Put(Legacy(name, A, Two), name);
                    Put(Legacy(name, B, Two), name);
                    Put(Path.Combine(otherRoot, "SBR_SaveGamesBackup", name, A, Two), name);
                }
                new ManualOrder(store, data).Move(store.Backups(), "", "", 1, 0);
                foreach (var alt in new[] { new SlotStore(root, B), new SlotStore(otherRoot, A) })
                {
                    var other = new ManualOrder(alt, data);
                    Check(!other.HasSavedOrder && other.Arrange(alt.Backups(), "", "").First().Name == "广智", "order leaked");
                    other.Move(alt.Backups(), "", "", 1, 0);
                    other.Reset();
                }
                Check(new ManualOrder(store, data).Arrange(store.Backups(), "", "").First().Name == "幽魂", "cross-scope reset");
            });
            Run("switching sort modes leaves the manual list intact and explicit reset restores route order", delegate {
                foreach (string name in new[] { "广智", "幽魂", "灵虚子" }) Put(Legacy(name, A, Two), name);
                string data = Path.Combine(root, "OrderData");
                var order = new ManualOrder(store, data);
                var all = store.Backups();
                var route = BackupList.Arrange(all, "", BackupOrder.Route);
                order.Move(all, "", "", 0, 2);
                BackupList.Arrange(all, "", BackupOrder.NameDescending);
                Check(BackupList.Arrange(all, "", BackupOrder.Route).SequenceEqual(route), "route changed");
                var reopened = new ManualOrder(store, data);
                Check(reopened.Arrange(all, "", "").Last().Path == route[0].Path, "manual sort lost");
                Unchanged(delegate { reopened.Reset(); });
                var reset = new ManualOrder(store, data);
                Check(!reset.HasSavedOrder && reset.Arrange(all, "", "").SequenceEqual(route), "reset failed");
            });
            Run("out of range and same-row manual moves preserve the last successful order", delegate {
                foreach (string name in new[] { "广智", "幽魂" }) Put(Legacy(name, A, Two), name);
                string data = Path.Combine(root, "OrderData");
                var order = new ManualOrder(store, data);
                var all = store.Backups();
                order.Move(all, "", "", 1, 0);
                order.Move(all, "", "", 1, 1);
                Reject(delegate { order.Move(all, "", "", -1, 1); });
                Reject(delegate { order.Move(all, "", "", 0, 2); });
                Reject(delegate { order.Move(all, "User", "蓝大头", 0, 1); });
                Check(new ManualOrder(store, data).Arrange(all, "", "").Select(x => x.Name)
                    .SequenceEqual(new[] { "幽魂", "广智" }), "saved order changed after invalid move");
            });
            Run("a damaged manual order cannot silently overwrite the saved list or game files", delegate {
                foreach (string name in new[] { "广智", "幽魂" }) Put(Legacy(name, A, Two), name);
                string data = Path.Combine(root, "OrderData");
                var order = new ManualOrder(store, data);
                order.Move(store.Backups(), "", "", 1, 0);
                File.WriteAllText(order.FilePath, "truncated-order");
                string before = TreeSnapshot(root, null);
                Reject(delegate { new ManualOrder(store, data); });
                Check(TreeSnapshot(root, null) == before && store.Backups().Count == 2, "damaged order modified files");
            });
            Run("manual drag indices place rows above or below every target including both edges", delegate {
                for (int n = 1; n <= 20; n++)
                for (int from = 0; from < n; from++)
                for (int target = 0; target < n; target++)
                foreach (bool after in new[] {false,true})
                {
                    var ids = Enumerable.Range(0,n).ToList();
                    ids.Remove(from);
                    int expected = from == target ? from : ids.IndexOf(target) + (after ? 1 : 0);
                    Check(ManualOrder.DropIndex(from,target,after) == expected, "drag offset");
                }
            });
            Run("failed manual save leaves both the committed list and visible rows intact", delegate {
                foreach (string name in new[] { "广智", "幽魂", "灵虚子" }) Put(Legacy(name,A,Two),name);
                var all = store.Backups();
                string data = Path.Combine(root,"OrderData"), held = Path.Combine(root,"HeldOrderData");
                var order = new ManualOrder(store,data);
                order.Move(all,"","",0,2);
                var before = order.Arrange(all,"","");
                Directory.Move(data,held);
                Put(data,"blocked folder");
                Reject(delegate { order.Move(all,"","",2,0); });
                Check(order.Arrange(all,"","").SequenceEqual(before), "failed save changed memory");
                File.Delete(data);
                Directory.Move(held,data);
                Check(new ManualOrder(store,data).Arrange(all,"","").SequenceEqual(before), "failed save changed disk");
            });
            Run("a new unranked note follows its chronological neighbour in the adjusted order", delegate {
                string[] names={"广智_2026-01-01_08-00-00","幽魂_2026-01-01_09-00-00",
                    "幽魂_2026-01-01_10-00-00","灵虚子_2026-01-01_11-00-00"};
                foreach(string name in names) Put(Legacy(name,A,Two),name);
                string data=Path.Combine(root,"OrderData");
                var order=new ManualOrder(store,data);
                order.Move(store.Backups(),"","",3,0);
                const string extra="草地探索_2026-01-01_09-30-00";
                Put(Legacy(extra,A,Two),"exploration");
                var rows=new ManualOrder(store,data).Arrange(store.Backups(),"","");
                Check(rows.Select(x=>x.Name).SequenceEqual(new[] {names[3],names[0],names[1],extra,names[2]}),"new row displaced a saved neighbour");
            });
            Run("renamed enhanced backup with special characters survives restart and an alias search", delegate {
                var item=store.Backup(Second(),"广智");
                Put(Legacy("幽魂",A,Two),"other");
                string data=Path.Combine(root,"OrderData");
                var order=new ManualOrder(store,data);
                order.Move(store.Backups(),"","",0,1);
                var changed=store.Rename(item,"广智 & 火刀狼");
                order.Rename(item,changed);
                var reopened=new ManualOrder(store,data);
                var all=store.Backups();
                Check(reopened.Arrange(all,"","").Last().Path==changed.Path &&
                    reopened.Arrange(all,"User","赤潮").Single().Path==changed.Path,"renamed identity");
            });

            Run("route interleaves all chronological gaps without renaming or touching backup paths", delegate {
                string[] names = {
                    "收尾_2026-01-01_12-00-00", "途中乙_2026-01-01_09-40-00", "幽魂精魄_2026-01-01_10-00-00",
                    "出发_2025-12-31_23-59-59", "广智_2026-01-01_09-00-00", "途中甲_2026-01-01_09-20-00",
                    "灵虚子_2026-01-01_11-00-00", "山间探索_2026-01-01_10-20-00" };
                foreach (string n in names) Put(Legacy(n, A, Two), n);
                var all = store.Backups();
                string snapshot = TreeSnapshot(root, null);
                var rows = BackupList.Arrange(all, "User", BackupOrder.Route);
                Check(rows.Select(BackupList.Title).SequenceEqual(new[] {
                    "出发","广智","途中甲","途中乙","幽魂精魄","山间探索","灵虚子","收尾"
                }), "start, middle, or end");
                Check(rows.Count == all.Count && rows.All(x => all.Contains(x)), "changed row identity");
                Check(TreeSnapshot(root, null) == snapshot, "sort touched disk");
            });
            Run("an earlier practice belongs between replays and later exploration keeps its route position", delegate {
                foreach (string n in new[] {
                    "幽魂_2026-02-01_10-00-00", "广智重打_2026-02-01_11-00-00", "练习一_2026-02-01_09-30-00",
                    "广智初见_2026-02-01_09-00-00", "练习二_2026-02-01_11-30-00", "灵虚子_2026-02-01_12-00-00" })
                    Put(Legacy(n, A, Two), n);
                var rows = BackupList.Arrange(store.Backups(), "", BackupOrder.Route);
                Check(rows.Select(BackupList.Title).SequenceEqual(new[] {
                    "广智初见","练习一","广智重打","幽魂","练习二","灵虚子"
                }), "route or replay position");
            });
            Run("out of order first encounters keep route order and time-ascending inserts", delegate {
                foreach (string n in new[] {
                    "广智_2026-02-01_12-00-00","灵虚子_2026-02-01_13-00-00","幽魂_2026-02-01_09-00-00",
                    "沿路甲_2026-02-01_10-00-00","沿路乙_2026-02-01_12-30-00","入口_2026-02-01_08-00-00" })
                    Put(Legacy(n, A, Two), n);
                var rows = BackupList.Arrange(store.Backups(), "Legacy", BackupOrder.Route);
                Check(rows.Select(BackupList.Title).SequenceEqual(new[] {
                    "入口","广智","幽魂","沿路甲","沿路乙","灵虚子"
                }), "backtracking broke one of the two orders");
            });
            Run("same-second unknowns follow matched titles and use natural name and copy tie breaks", delegate {
                const string suffix = "_2026-01-30_10-10-10";
                string[] names = { "广智" + suffix, "幽魂" + suffix, "进度2" + suffix,
                    "进度2" + suffix + " (2)", "进度2" + suffix + " (10)", "进度10" + suffix };
                foreach (string n in names.Reverse()) Put(Legacy(n, A, Two), n);
                var all = store.Backups();
                foreach (var input in new[] { all.AsEnumerable(), all.AsEnumerable().Reverse() })
                    Check(BackupList.Arrange(input, "", BackupOrder.Route).Select(x => x.Name).SequenceEqual(names), "tie stability");
            });
            Run("unmatched only groups use oldest first including invalid dates and directory fallback", delegate {
                Put(Legacy("笔记_2026-01-01_09-01-02", A, Two), "second");
                Put(Legacy("练习_2026-01-03_09-01-02", A, Two), "last");
                Put(Legacy("开局", A, Two), "first");
                Put(Legacy("记录_2025-13-10_09-01-02", A, Two), "third");
                Directory.SetLastWriteTime(Find("开局").Path, new DateTime(2025,12,31));
                Directory.SetLastWriteTime(Find("记录_2025-13-10_09-01-02").Path, new DateTime(2026,1,2));
                var all = store.Backups();
                var rows = BackupList.Arrange(all, "", BackupOrder.Route);
                Check(rows.Count == 4 && rows.SequenceEqual(BackupList.Arrange(all,"",BackupOrder.Oldest)), "all unknown");
            });
            Run("same number of slots with different combinations maintain independent time gaps", delegate {
                foreach (string name in new[]{"广智_2026-02-02_10-00-00","途中甲_2026-02-02_11-00-00","幽魂_2026-02-02_12-00-00"})
                    foreach (string file in new[]{One, Two}) Put(Legacy(name, A, file), name);
                foreach (string name in new[]{"途中乙_2026-02-02_08-00-00","牯护院_2026-02-02_09-00-00","途中丙_2026-02-02_10-00-00"})
                    foreach (string file in new[]{One, Three}) Put(Legacy(name, A, file), name);
                Put(Legacy("十档练习_2026-02-02_20-00-00", A,"ArchiveSaveFile.10.sav"),"ten");
                Put(Legacy("未识别_2026-02-02_01-00-00", A,"UserSettingSaveGame.sav"),"unknown slot");
                var rows = BackupList.Arrange(store.Backups(), "", BackupOrder.Route);
                Check(rows.Select(BackupList.Title).SequenceEqual(new[]{"十档练习","广智","途中甲","幽魂","途中乙","牯护院","途中丙","未识别"}), "group leak");
            });
            Run("renaming changes insertion position and alias filtering preserves the restore target", delegate {
                Put(Legacy("广智_2026-02-02_10-00-00",A,Two),"before");
                Put(Legacy("幽魂_2026-02-02_12-00-00",A,Two),"after");
                const string n = "灵虚子_2026-02-02_11-00-00";
                Put(Legacy(n,A,Two),"wanted from middle");
                var all = store.Backups();
                Check(BackupList.Arrange(all,"",BackupOrder.Route).Last().Name == n, "expected known title at end");
                var renamed = store.Rename(Find(n),"钓鱼佬练习");
                all = store.Backups();
                var rows = BackupList.Arrange(all,"User",BackupOrder.Route);
                Check(rows.Count == 3 && rows[1].Path == renamed.Path, "timestamp lost during rename");
                var found = BackupList.Arrange(all,"User",BackupOrder.Route,"青背龙");
                Check(found.Count == 1 && found[0] == rows[1] && BackupList.FindIndex(rows,found[0].Path) == 1, "row identity");
                RestoreSecond(found[0],"wanted from middle",true);
            });

            Run("alias search and rename refresh the row without altering live saves", delegate {
                Unchanged(delegate {
                    var saved = store.Backup(Second(), "小西天拳王战前");
                    var first = BackupList.Arrange(store.Backups(), "User", BackupOrder.Newest, "不能");
                    Check(first.Count == 1 && first[0].Path == saved.Path, "reverse lookup");
                    var renamed = store.Rename(first[0], "蓝大头战前");
                    var data = store.Backups();
                    Check(BackupList.Arrange(data, "User", BackupOrder.Route, "老拳").Count == 0, "stale alias");
                    foreach (var q in new[] { "幽魂", "头槌", "禅击", "精魄·大头" })
                    {
                        var matches = BackupList.Arrange(data, "User", BackupOrder.NameDescending, q);
                        Check(matches.Count == 1 && matches[0].Path == renamed.Path, "new alias " + q);
                    }
                });
            });
            Run("alias lookup across legacy folders retains account and original slot paths", delegate {
                const string same = "幽魂精魄_2024-11-11_01-22-33";
                Put(Legacy(same, A, One), "other slot");
                Put(Legacy(same, A, Two), "chosen through alias");
                Put(Legacy(same, B, Two), "other account");
                Put(Legacy("金池长老", A, Two), "wrong encounter");
                var matches = BackupList.Arrange(store.Backups(), "User", BackupOrder.Route, "铁头功");
                Check(matches.Count == 1 && matches[0].Path == Find(same).Path, "filtered mapping");
                RestoreSecond(matches[0], "chosen through alias", true);
            });
            Run("alias search preserves whole backup, exact source identity and single row per group", delegate {
                var manual = store.BackupAll(store.Live(), "青背龙+钓鱼佬");
                Put(Legacy("钓鱼龙", A, Two), "legacy");
                var catalog = store.Backups();
                string before = TreeSnapshot(root, null);
                foreach (BackupOrder order in Enum.GetValues(typeof(BackupOrder)))
                {
                    var matches = BackupList.Arrange(catalog, "User", order, "江渎龙王");
                    int ix = BackupList.FindIndex(matches, manual.Path);
                    Check(matches.Count == 2 && ix >= 0 && store.Slots(matches[ix]).Count == 3, "merged rows");
                    Check(BackupList.Arrange(catalog, "Auto", order, "钓鱼佬").Count == 0, "category leak");
                }
                Check(TreeSnapshot(root, null) == before, "search altered disk");
            });
            Run("live slots only", delegate {
                Check(store.Live().Select(f => f.Name).OrderBy(x => x).SequenceEqual(
                    new[] { One, Two, Three }), "incorrect slot filter");
            });
            Run("manual backup -> restore -> undo", delegate {
                BackupSet manual = null;
                Unchanged(delegate { manual = store.Backup(Second(), "BOSS 战前"); });
                Check(manual.Kind == "Manual" && File.ReadAllText(FileOf(manual)) == "second-new", "backup mismatch");
                Check(Directory.GetFiles(manual.Path, "*.sav", SearchOption.AllDirectories).Length == 1,
                    "manual backup copied other saves");
                Put(Current(Two), "later");
                store = new SlotStore(root, A);
                manual = store.Backups().Single(s => s.Kind == "Manual");
                BackupSet undo = RestoreSecond(manual, "second-new", true);
                store = new SlotStore(root, A);
                undo = store.Backups().Single(s => s.Kind == "Auto");
                RestoreSecond(undo, "later", true);
                Check(File.ReadAllText(FileOf(manual)) == "second-new", "manual backup was modified");
            });
            Run("back up all numbered slots as one verified manual set for just this account", delegate {
                File.WriteAllBytes(Current(Three), new byte[] { 0, 128, 255, 1, 0 });
                Unchanged(delegate {
                    var copy = store.BackupAll(store.Live(), "黄风岭_战前");
                    Check(copy.Kind == "Manual" && copy.Name.StartsWith("全部档位_黄风岭_战前_", StringComparison.Ordinal) &&
                        BackupList.Title(copy) == "黄风岭_战前" && copy.SlotLabel == "第1、2、3档",
                        "wrong title, kind or slot summary");
                    Check(Path.GetDirectoryName(copy.Path) == Path.Combine(store.Home, "Manual") &&
                        store.Backups().Single().Path == copy.Path, "expected one published backup");
                    string owner = Path.Combine(copy.Path, A), manifest = Path.Combine(copy.Path, "slot.txt");
                    Check(Directory.GetFileSystemEntries(copy.Path).Length == 2 && Directory.Exists(owner) &&
                        File.Exists(manifest) && new FileInfo(manifest).Length > 0, "wrong account or manifest layout");
                    Check(Directory.GetFileSystemEntries(owner).Length == 3, "shared, nested or non-slot data copied");
                    foreach (string name in new[] { One, Two, Three })
                        Check(File.ReadAllBytes(Current(name)).SequenceEqual(File.ReadAllBytes(Path.Combine(owner, name))),
                            "wrong data for " + name);
                    Check(store.Slots(copy).Select(f => f.Name).SequenceEqual(new[] { One, Two, Three }),
                        "missing or unordered members");
                    Check(!new SlotStore(root, B).Backups().Any(), "backup leaked to a foreign account");
                });
            });
            Run("one-slot restore from a full manual backup leaves all other progress intact", delegate {
                var copy = store.BackupAll(store.Live(), "小西天");
                string original = TreeSnapshot(copy.Path, null);
                Put(Current(One), "first later");
                Put(Current(Two), "second later");
                Put(Current(Three), "third later");
                store = new SlotStore(root, A);
                var reopened = store.Backups().Single();
                RestoreSecond(reopened, "second-new", true);
                Check(TreeSnapshot(reopened.Path, null) == original, "restore rewrote the multi-slot source");
            });
            Run("restore all from a sparse manual set preserves new slots and backs up only overwrites", delegate {
                const string ten = "ArchiveSaveFile.10.sav";
                File.Delete(Current(Two));
                Put(Current(ten), "ten");
                var copy = store.BackupAll(store.Live(), "第十档");
                Check(store.Slots(copy).Select(s => s.Name).SequenceEqual(new[] { One, Three, ten }),
                    "sparse slots were renumbered");
                string source = TreeSnapshot(copy.Path, null);
                Put(Current(Two), "unrelated new slot");
                Put(Current(One), "updated first");
                Put(Current(ten), "updated tenth");
                File.Delete(Current(Three));
                string unrelated = TreeSnapshot(live, Current(One), Current(Three), Current(ten));
                var plan = store.PrepareAll(copy, store.Slots(copy));
                Check(plan.Count == 3, "restore plan missed a slot");
                var undo = store.RestoreAll(plan);
                Check(File.ReadAllText(Current(One)) == "first" && File.ReadAllText(Current(Three)) == "third" &&
                    File.ReadAllText(Current(ten)) == "ten" &&
                    TreeSnapshot(live, Current(One), Current(Three), Current(ten)) == unrelated, "bad batch restore");
                Check(undo.Count == 2 && undo.All(b => b.Kind == "Auto") && TreeSnapshot(copy.Path, null) == source,
                    "wrong undo count, kind or changed source");
                var prior = undo.ToDictionary(b => store.Slots(b).Single().Name,
                    b => File.ReadAllText(Path.Combine(b.Path, A, store.Slots(b).Single().Name)));
                Check(prior[One] == "updated first" && prior[ten] == "updated tenth", "undo did not match targets");
            });
            Run("manual full backup supports title search, sorting, rename and whole-folder removal", delegate {
                Unchanged(delegate {
                    var copy = store.BackupAll(store.Live(), "第12回_旧名称");
                    var single = store.Backup(Second(), "第10回_战前");
                    string original = TreeSnapshot(copy.Path, null);
                    var renamed = store.Rename(copy, "第2回_战前");
                    Check(!Directory.Exists(copy.Path) && renamed.Name.StartsWith("全部档位_第2回_战前_", StringComparison.Ordinal) &&
                        BackupList.Title(renamed) == "第2回_战前" && BackupList.Time(renamed) == BackupList.Time(copy) &&
                        TreeSnapshot(renamed.Path, null) == original, "rename changed the payload or timestamp");
                    var catalog = store.Backups();
                    var sorted = BackupList.Arrange(catalog, "User", BackupOrder.NameAscending, "战前");
                    Check(sorted.Count == 2 && sorted[0].Path == renamed.Path && sorted[1].Path == single.Path &&
                        BackupList.Arrange(catalog, "", BackupOrder.Newest, "全部档位").Count == 0 &&
                        BackupList.Arrange(catalog, "", BackupOrder.Newest, "旧名称").Count == 0,
                        "generated prefix indexed, stale title, or wrong sort order");
                    Reject(delegate { store.DeleteAuto(renamed); });
                    string moved = store.Remove(renamed);
                    Check(moved == Path.Combine(store.Home, "Removed", renamed.Name) &&
                        TreeSnapshot(moved, null) == original && !Directory.Exists(renamed.Path) &&
                        store.Backups().Single().Path == single.Path, "soft removal lost data or changed another backup");
                });
            });
            Run("two full backups with the same note retain distinct snapshots", delegate {
                var first = store.BackupAll(store.Live(), "同名备份");
                Put(Current(Two), "after");
                var next = store.BackupAll(store.Live(), "同名备份");
                Check(first.Path != next.Path && store.Backups().Count == 2 && BackupList.Title(first) == "同名备份" &&
                    BackupList.Title(next) == "同名备份" && File.ReadAllText(FileOf(first)) == "second-new" &&
                    File.ReadAllText(FileOf(next)) == "after", "same note overwrote a prior snapshot");
            });
            Run("zero or one live slot cannot produce a full backup but normal single backup still works", delegate {
                File.Delete(Current(One));
                File.Delete(Current(Three));
                Unchanged(delegate { Reject(delegate { store.BackupAll(store.Live(), "only one"); }); });
                NoPartialBackup();
                File.Delete(Current(Two));
                Unchanged(delegate { Reject(delegate { store.BackupAll(store.Live(), "none"); }); });
                NoPartialBackup();
                Put(Current(Two), "single");
                var single = store.Backup(Second(), "only");
                Check(single.Name.StartsWith("第2档_", StringComparison.Ordinal) &&
                    store.Slots(single).Single().Name == Two && File.ReadAllText(FileOf(single)) == "single",
                    "existing one-slot behavior changed");
            });
            Run("all-slots backup rejects omitted, duplicated or invalid entries", delegate {
                var slots = store.Live();
                Unchanged(delegate {
                    Reject(delegate { store.BackupAll(slots.Take(2).ToList(), "omitted"); });
                    Reject(delegate { store.BackupAll(new List<SlotFile> { slots[0], slots[1], slots[1] }, "duplicate"); });
                    Reject(delegate { store.BackupAll(new List<SlotFile> { slots[0], slots[1], null }, "null"); });
                });
                NoPartialBackup();
            });
            Run("a zero-byte numbered file cannot silently turn a full backup into a partial backup", delegate {
                Put(Current(Three), "");
                Unchanged(delegate { Reject(delegate { store.BackupAll(store.Live(), "zero"); }); });
                NoPartialBackup();
            });
            Run("all-slots backup rejects ambiguous numbers with different digit padding", delegate {
                Put(Current("ArchiveSaveFile.02.sav"), "ambiguous");
                Unchanged(delegate { Reject(delegate { store.BackupAll(store.Live(), "ambiguous"); }); });
                NoPartialBackup();
            });
            Run("full backup refuses snapshots from other accounts and backup folders", delegate {
                var other = new SlotStore(root, B);
                var slots = store.Live();
                slots[1] = other.Live().Single();
                Unchanged(delegate { Reject(delegate { store.BackupAll(slots, "foreign"); }); });
                NoPartialBackup();
                var prior = store.BackupAll(store.Live(), "legitimate");
                string original = TreeSnapshot(prior.Path, null);
                Unchanged(delegate { Reject(delegate { store.BackupAll(store.Slots(prior), "wrong source"); }); });
                Check(store.Backups().Single().Path == prior.Path && TreeSnapshot(prior.Path, null) == original,
                    "bad snapshot changed published backups");
            });
            Run("full backup rejects an edited live snapshot even at the same length and timestamp", delegate {
                var slots = store.Live();
                DateTime stamp = File.GetLastWriteTimeUtc(Current(Two));
                Put(Current(Two), "second-alt");
                File.SetLastWriteTimeUtc(Current(Two), stamp);
                Unchanged(delegate { Reject(delegate { store.BackupAll(slots, "stale"); }); });
                NoPartialBackup();
            });
            Run("full backup detects slots added to or removed from the selection snapshot", delegate {
                var selected = store.Live();
                string extra = Current("ArchiveSaveFile.9.sav");
                Put(extra, "added");
                Unchanged(delegate { Reject(delegate { store.BackupAll(selected, "appeared"); }); });
                selected = store.Live();
                File.Delete(extra);
                Unchanged(delegate { Reject(delegate { store.BackupAll(selected, "disappeared"); }); });
                NoPartialBackup();
            });
            Run("injected failure after staging slot one leaves nothing published or staged", delegate {
                bool reached = false, visible = false;
                Unchanged(delegate {
                    Reject(delegate { store.BackupAll(store.Live(), "interrupted", delegate(int count) {
                        if (count != 1) return;
                        reached = true;
                        visible = store.Backups().Any();
                        throw new IOException("simulated write failure");
                    }); });
                });
                Check(reached && !visible, "injection missed or partial backup visible during staging");
                NoPartialBackup();
            });
            Run("a game write to an already staged slot aborts publication without losing the game write", delegate {
                string untouched = Snapshot(Current(One));
                DateTime stamp = File.GetLastWriteTimeUtc(Current(One));
                bool injected = false;
                Reject(delegate { store.BackupAll(store.Live(), "racing", delegate(int count) {
                    if (count != 1) return;
                    Put(Current(One), "later");
                    File.SetLastWriteTimeUtc(Current(One), stamp);
                    injected = true;
                }); });
                Check(injected && File.ReadAllText(Current(One)) == "later" && Snapshot(Current(One)) == untouched,
                    "a game update was overwritten or unrelated files changed");
                NoPartialBackup();
            });
            Run("a new live slot during staging cancels the full snapshot", delegate {
                string extra = Current("ArchiveSaveFile.4.sav");
                string untouched = Snapshot(null);
                Reject(delegate { store.BackupAll(store.Live(), "changed list", delegate(int count) {
                    if (count == 1) Put(extra, "new");
                }); });
                Check(File.ReadAllText(extra) == "new" && Snapshot(extra) == untouched, "concurrent addition lost");
                NoPartialBackup();
            });
            Run("full-set integrity rejects modified payload with matching length and time", delegate {
                var set = store.BackupAll(store.Live(), "verified");
                var slots = store.Slots(set);
                var selected = slots.Single(f => f.Name == Two);
                var plan = store.PrepareAll(set, slots);
                DateTime stamp = File.GetLastWriteTimeUtc(FileOf(set));
                Put(FileOf(set), "second-alt");
                File.SetLastWriteTimeUtc(FileOf(set), stamp);
                Unchanged(delegate {
                    Reject(delegate { store.Slots(set); });
                    Reject(delegate { store.Restore(set, selected); });
                    Reject(delegate { store.RestoreAll(plan); });
                });
            });
            Run("missing or additional numbered members invalidate a full manual set", delegate {
                var set = store.BackupAll(store.Live(), "members");
                string path = Path.Combine(set.Path, A, Three);
                string extra = Path.Combine(set.Path, A, "ArchiveSaveFile.4.sav");
                File.Move(path, extra);
                Unchanged(delegate { Reject(delegate { store.Slots(set); }); });
                File.Move(extra, path);
                Put(extra, "extra");
                Unchanged(delegate { Reject(delegate { store.Slots(set); }); });
                File.Delete(extra);
                File.Delete(path);
                Unchanged(delegate { Reject(delegate { store.Slots(set); }); });
            });
            Run("missing or modified full-set manifest blocks reading and confirmed restores", delegate {
                var set = store.BackupAll(store.Live(), "metadata");
                var slots = store.Slots(set);
                var plan = store.PrepareAll(set, slots);
                string metadata = Path.Combine(set.Path, "slot.txt");
                Put(metadata, "invalid");
                Unchanged(delegate {
                    Reject(delegate { store.Slots(set); });
                    Reject(delegate { store.Restore(set, slots[0]); });
                    Reject(delegate { store.RestoreAll(plan); });
                });
                File.Delete(metadata);
                Unchanged(delegate { Reject(delegate { store.Slots(set); }); });
            });
            Run("manual full sets with unexpected attachments cannot be moved by management commands", delegate {
                var set = store.BackupAll(store.Live(), "notes");
                Put(Path.Combine(set.Path, A, "notes.txt"), "keep");
                string before = TreeSnapshot(set.Path, null);
                Unchanged(delegate {
                    Reject(delegate { store.Rename(set, "moved"); });
                    Reject(delegate { store.Remove(set); });
                });
                Check(TreeSnapshot(set.Path, null) == before, "management lost an attachment");
            });
            Run("interrupted group backup never removes a colliding second file or manifest", delegate {
                foreach (string foreign in new[] { Two, "slot.txt" })
                {
                    string collision = null;
                    Unchanged(delegate {
                        Reject(delegate { store.BackupAll(store.Live(), "collision", delegate(int count) {
                            if (count != 1) return;
                            string stage = Directory.GetDirectories(Path.Combine(store.Home, "Work"))
                                .Single(f => File.Exists(Path.Combine(f, A, One)));
                            collision = foreign == Two ? Path.Combine(stage, A, Two) : Path.Combine(stage, foreign);
                            Put(collision, "external");
                        }); });
                    });
                    Check(collision != null && File.ReadAllText(collision) == "external", "unowned file deleted");
                    Check(!store.Backups().Any(), "collision published a partial set");
                }
            });
            Run("all-slots stage verifies the final stored bytes before publishing", delegate {
                bool injected = false;
                Unchanged(delegate {
                    Reject(delegate { store.BackupAll(store.Live(), "staged", delegate(int count) {
                        if (count != 2) return;
                        string path = Directory.GetFiles(Path.Combine(store.Home, "Work"), One,
                            SearchOption.AllDirectories).Single();
                        Put(path, "wrong");
                        injected = true;
                    }); });
                });
                Check(injected, "stage mutation was not exercised");
                NoPartialBackup();
            });
            Run("a note starting with a slot prefix stays intact after a multi-slot backup is renamed", delegate {
                var set = store.BackupAll(store.Live(), "第2档_旧战场");
                Check(BackupList.Title(set) == "第2档_旧战场", "stripped user's prefix");
                var renamed = store.Rename(set, "全部档位_战前");
                Check(BackupList.Title(renamed) == "全部档位_战前" && store.Slots(renamed).Count == 3,
                    "nested label or backup contents changed");
                var original = store.Backup(Second(), "全部档位_只是备注");
                Check(BackupList.Title(original) == "全部档位_只是备注" && store.Slots(original).Count == 1,
                    "single-slot compatibility");
            });
            Run("legacy multi-slot, multiple accounts", delegate {
                Put(Legacy("multi", A, One), "first-old");
                Put(Legacy("multi", A, Two), "second-old");
                Put(Legacy("multi", A, "ShareArchiveSaveFile.sav"), "shared-old");
                Put(Legacy("multi", B, Two), "different user");
                BackupSet set = Find("multi");
                Check(store.Slots(set).Count == 2, "wrong legacy slot count");
                RestoreSecond(set, "second-old", true);
                Check(File.ReadAllText(FileOf(set)) == "second-old", "legacy backup modified");
            });
            Run("legacy trimmed to one slot", delegate {
                Put(Legacy("trimmed", A, Two), "old");
                RestoreSecond(Find("trimmed"), "old", true);
            });
            Run("recover missing slot without overwriting another", delegate {
                Put(Legacy("rescue", A, Two), "saved");
                File.Delete(Current(Two));
                RestoreSecond(Find("rescue"), "saved", false);
            });
            Run("reject foreign account, empty folder, wrong name and empty file", delegate {
                Put(Legacy("foreign", B, Two), "wrong account");
                Directory.CreateDirectory(Path.GetDirectoryName(Legacy("empty", A, Two)));
                Put(Legacy("badname", A, "ArchiveSaveFile.2.sav.bak"), "not a save");
                Put(Legacy("zero", A, Two), "");
                Unchanged(delegate {
                    foreach (BackupSet set in store.Backups().Where(s => s.Kind == "Legacy"))
                        foreach (SlotFile file in store.Slots(set))
                            Reject(delegate { store.Restore(set, file); });
                });
            });
            Run("missing source after selection", delegate {
                Put(Legacy("lost", A, Two), "old");
                BackupSet set = Find("lost");
                SlotFile file = Second(set);
                File.Delete(FileOf(set));
                Unchanged(delegate { Reject(delegate { store.Restore(set, file); }); });
            });
            Run("changed backup after selection", delegate {
                Put(Legacy("changed", A, Two), "old");
                BackupSet set = Find("changed");
                SlotFile file = Second(set);
                Put(FileOf(set), "replaced with other content");
                Unchanged(delegate { Reject(delegate { store.Restore(set, file); }); });
            });
            Run("changed live save after selection", delegate {
                SlotFile file = Second();
                Put(Current(Two), "newer progress has arrived");
                Unchanged(delegate { Reject(delegate { store.Backup(file, "stale"); }); });
            });
            Run("damaged manual backup, same length and timestamp", delegate {
                BackupSet set = store.Backup(Second(), "integrity");
                DateTime stamp = File.GetLastWriteTimeUtc(FileOf(set));
                Put(FileOf(set), "second-bad");
                File.SetLastWriteTimeUtc(FileOf(set), stamp);
                store = new SlotStore(root, A);
                Unchanged(delegate {
                    Reject(delegate {
                        BackupSet saved = store.Backups().Single(b => b.Kind == "Manual");
                        store.Restore(saved, Second(saved));
                    });
                });
            });
            Run("manual rename and soft remove", delegate {
                Unchanged(delegate {
                    BackupSet set = store.Backup(Second(), "before");
                    string oldName = set.Name;
                    set = store.Rename(set, "after");
                    Check(set.Name != oldName && File.ReadAllText(FileOf(set)) == "second-new", "rename failed");
                    store.Remove(set);
                    Check(!store.Backups().Any(b => b.Kind == "Manual"), "removed backup still active");
                    Check(Directory.GetFiles(Path.Combine(root, "SBR_SingleSlot"), Two,
                        SearchOption.AllDirectories).Any(p => File.ReadAllText(p) == "second-new"), "not a soft remove");
                });
            });
            Run("legacy backups allow rename, automatic backups cannot be renamed", delegate {
                Put(Legacy("original", A, Two), "old");
                BackupSet legacy = Find("original");
                BackupSet undo = RestoreSecond(legacy, "old", true);
                Unchanged(delegate {
                    Reject(delegate { store.Rename(undo, "edited"); });
                    var renamed = store.Rename(legacy, "edited");
                    Check(renamed.Name == "edited" && renamed.Kind == "Legacy" &&
                        renamed.Path == Path.Combine(root, "SBR_SaveGamesBackup", "edited") &&
                        !Directory.Exists(legacy.Path), "unexpected legacy rename destination");
                    Check(File.ReadAllText(FileOf(renamed)) == "old" &&
                        File.ReadAllText(FileOf(undo)) == "second-new", "protected backup contents changed");
                });
            });
            Run("soft removal preserves a legacy folder including every account, slot and attachment", delegate {
                var set = Pair("shared");
                Put(Legacy(set.Name, B, Three), "foreign slot");
                Put(Legacy(set.Name, A, "ShareArchiveSaveFile.sav"), "shared settings");
                Put(Path.Combine(set.Path, "extra", "record.txt"), "my notes");
                Directory.CreateDirectory(Path.Combine(set.Path, "empty"));
                string original = TreeSnapshot(set.Path, null);
                Unchanged(delegate { store.Remove(set); });
                string moved = Path.Combine(store.Home, "Removed", "Legacy", set.Name);
                Check(!Directory.Exists(set.Path) && TreeSnapshot(moved, null) == original, "incomplete soft removal");
                Check(!store.Backups().Any() && !new SlotStore(root, B).Backups().Any(),
                    "removed legacy backup still in the catalog");
            });
            Run("soft removing colliding legacy backups never overwrites a previous copy", delegate {
                var first = Pair("same");
                string parent = Path.Combine(store.Home, "Removed", "Legacy");
                Unchanged(delegate {
                    store.Remove(first);
                    Put(Legacy("same", A, Two), "new copy");
                    store.Remove(Find("same"));
                });
                var copies = Directory.GetDirectories(parent);
                Check(copies.Length == 2 && copies.Any(p => File.ReadAllText(Path.Combine(p, A, Two)) == "new copy")
                    && File.ReadAllText(Path.Combine(parent, "same", A, Two)) == "old two",
                    "one of the removed copies was lost");
            });
            Run("soft removed automatic copies retain their payload and validation record", delegate {
                var set = Pair("multi");
                var auto = RestoreSecond(set, "old two", true);
                string original = TreeSnapshot(auto.Path, null);
                Unchanged(delegate { store.Remove(auto); });
                string moved = Path.Combine(store.Home, "Removed", "Auto", auto.Name);
                Check(!Directory.Exists(auto.Path) && TreeSnapshot(moved, null) == original &&
                    store.Backups().Single().Path == set.Path, "automatic backup was not moved intact");
                Unchanged(delegate { Reject(delegate { store.DeleteAuto(auto); }); });
                Check(TreeSnapshot(moved, null) == original, "stale handle deleted a removed copy");
            });
            Run("real deletion removes only the requested valid automatic copy", delegate {
                var set = Pair("multi");
                var first = RestoreSecond(set, "old two", true);
                var second = RestoreSecond(set, "old two", true);
                string remaining = TreeSnapshot(second.Path, null), source = TreeSnapshot(set.Path, null);
                string removed = Path.Combine(store.Home, "Removed", "Auto", first.Name);
                Unchanged(delegate { store.DeleteAuto(first); });
                Check(!Directory.Exists(first.Path) && !Directory.Exists(removed), "delete was a soft removal");
                Check(TreeSnapshot(second.Path, null) == remaining && TreeSnapshot(set.Path, null) == source,
                    "delete changed a different backup");
                Check(store.Backups().Single(b => b.Kind == "Auto").Path == second.Path, "wrong auto deleted");
            });
            Run("real deletion rejects manual and legacy backups", delegate {
                var manual = store.Backup(Second(), "keep");
                var legacy = Pair("keep");
                string before = TreeSnapshot(root, null);
                Reject(delegate { store.DeleteAuto(manual); });
                Reject(delegate { store.DeleteAuto(legacy); });
                Check(TreeSnapshot(root, null) == before, "non-automatic backup changed during deletion");
            });
            Run("automatic deletion refuses unexpected top-level files and account attachments", delegate {
                var auto = RestoreSecond(Pair("old"), "old two", true);
                foreach (string file in new[] { Path.Combine(auto.Path, "note.txt"), Path.Combine(auto.Path, A, "note.txt") })
                {
                    Put(file, "personal");
                    string snapshot = TreeSnapshot(root, null);
                    Reject(delegate { store.DeleteAuto(auto); });
                    Check(TreeSnapshot(root, null) == snapshot, "unexpected files triggered partial deletion");
                    File.Delete(file);
                }
            });
            Run("automatic deletion rejects tampered payload and missing manifest", delegate {
                var auto = RestoreSecond(Pair("old"), "old two", true);
                string payload = FileOf(auto);
                Put(payload, "second-alt");
                string damaged = TreeSnapshot(root, null);
                Reject(delegate { store.DeleteAuto(auto); });
                Check(TreeSnapshot(root, null) == damaged, "tampered backup partially deleted");
                Put(payload, "second-new");
                File.Delete(Path.Combine(auto.Path, "slot.txt"));
                string missing = TreeSnapshot(root, null);
                Reject(delegate { store.DeleteAuto(auto); });
                Check(TreeSnapshot(root, null) == missing, "incomplete backup partially deleted");
            });
            Run("another account cannot remove or permanently delete unrelated copies", delegate {
                var legacy = Pair("onlyA");
                var auto = RestoreSecond(legacy, "old two", true);
                var other = new SlotStore(root, B);
                string snapshot = TreeSnapshot(root, null);
                Reject(delegate { other.Remove(legacy); });
                Reject(delegate { other.Remove(auto); });
                Reject(delegate { other.DeleteAuto(auto); });
                Check(TreeSnapshot(root, null) == snapshot, "foreign account altered stored files");
            });
            Run("batch preview is read-only and freezes noncontiguous checks rather than row positions", delegate {
                var copies = AutoCopies(5);
                var selected = new List<BackupSet> { copies[4], copies[1], copies[3] };
                string original = TreeSnapshot(root, null);
                SlotStore.AutoDeletePlan plan = store.PrepareAutoDeletion(selected);
                Check(plan.Count == 3 && plan.Skipped == 0 && TreeSnapshot(root, null) == original,
                    "preparing or cancelling a deletion must not touch any files");
                selected.Clear();
                selected.Add(copies[0]);
                Unchanged(delegate {
                    SlotStore.AutoDeleteResult result = store.DeleteSelectedAuto(plan);
                    Check(result.Deleted == 3 && result.Skipped == 0, "wrong deletion count");
                });
                Check(!Directory.Exists(copies[1].Path) && !Directory.Exists(copies[3].Path) &&
                    !Directory.Exists(copies[4].Path) && File.ReadAllText(FileOf(copies[0])) == "progress 0" &&
                    File.ReadAllText(FileOf(copies[2])) == "progress 2", "wrong checked paths were deleted");
                Check(!Directory.Exists(Path.Combine(store.Home, "Removed")) &&
                    Directory.GetFileSystemEntries(Path.Combine(store.Home, "Work")).Length == 0,
                    "batch deletion became soft removal or left work files behind");
            });
            Run("select all auto copies leaves live data, removed copies and all manual formats intact", delegate {
                var copies = AutoCopies(5);
                string removed = store.Remove(copies[2]);
                var manual = store.Backup(Second(), "还原前");
                var group = store.BackupAll(store.Live(), "还原前");
                var legacy = Find("batch source");
                var keep = new[] { removed, manual.Path, group.Path, legacy.Path };
                var snapshots = keep.Select(p => TreeSnapshot(p, null)).ToArray();
                var all = BackupList.Arrange(store.Backups(), "Auto", BackupOrder.Newest, "");
                Check(all.Count == 4, "bad auto filter");
                Unchanged(delegate {
                    var result = store.DeleteSelectedAuto(store.PrepareAutoDeletion(all));
                    Check(result.Deleted == 4 && result.Skipped == 0, "failed to remove all four auto copies");
                });
                Check(!store.Backups().Any(x => x.Kind == "Auto") &&
                    keep.Select(p => TreeSnapshot(p, null)).SequenceEqual(snapshots), "non-auto data was touched");
            });
            Run("select all on filtered same-second auto copies uses full paths, never display names", delegate {
                var copies = AutoCopies(4);
                const string name = "第2档_还原前_2024-08-20_12-34-56";
                var paths = new List<string>();
                for (int i = 0; i < copies.Count; i++)
                {
                    string path = Path.Combine(store.Home, "Auto", name + (i == 0 ? "" : " (" + (i + 1) + ")"));
                    Directory.Move(copies[i].Path, path);
                    paths.Add(path);
                }
                var visible = BackupList.Arrange(store.Backups(), "Auto", BackupOrder.Oldest, "前 (");
                Check(visible.Count == 3 && visible.All(x => BackupList.Title(x) == "还原前"), "bad filtered selection");
                var plan = store.PrepareAutoDeletion(visible);
                visible.Reverse();
                Unchanged(delegate {
                    var result = store.DeleteSelectedAuto(plan);
                    Check(result.Deleted == 3 && result.Skipped == 0, "same-second copies were collapsed");
                });
                Check(store.Backups().Single(x => x.Kind == "Auto").Path == paths[0] &&
                    File.ReadAllText(Path.Combine(paths[0], A, Two)) == "progress 0", "filtered-out copy was deleted");
            });
            Run("empty, repeated, null and mixed-type selections cannot create a deletion plan", delegate {
                var copies = AutoCopies(2);
                var same = store.Backups().Single(x => x.Path == copies[0].Path);
                var legacy = Find("batch source");
                var manual = store.Backup(Second(), "还原前");
                var group = store.BackupAll(store.Live(), "还原前");
                string original = TreeSnapshot(root, null);
                Reject(delegate { store.PrepareAutoDeletion(null); });
                Reject(delegate { store.PrepareAutoDeletion(new BackupSet[0]); });
                Reject(delegate { store.PrepareAutoDeletion(new[] { copies[0], null }); });
                Reject(delegate { store.PrepareAutoDeletion(new[] { copies[0], copies[0] }); });
                Reject(delegate { store.PrepareAutoDeletion(new[] { same, copies[0] }); });
                foreach (var other in new[] { legacy, manual, group })
                {
                    Reject(delegate { store.PrepareAutoDeletion(new[] { other }); });
                    Reject(delegate { store.PrepareAutoDeletion(new[] { copies[0], other, copies[1] }); });
                }
                Reject(delegate { store.DeleteSelectedAuto(null); });
                Check(TreeSnapshot(root, null) == original, "rejected plan changed the fixture");
            });
            Run("mixed-account auto backups are skipped outside the current account", delegate {
                var own = AutoCopies(2);
                var other = new SlotStore(root, B);
                var source = other.Backup(other.Live().Single(), "foreign source");
                var foreign = other.Restore(source, other.Slots(source).Single());
                string retained = TreeSnapshot(foreign.Path, null);
                var plan = store.PrepareAutoDeletion(new[] { own[0], foreign, own[1] });
                Check(plan.Count == 2 && plan.Skipped == 1, "foreign account was not skipped at preview");
                Unchanged(delegate {
                    var result = store.DeleteSelectedAuto(plan);
                    Check(result.Deleted == 2 && result.Skipped == 1, "foreign-account count");
                });
                Check(!own.Any(x => Directory.Exists(x.Path)) && TreeSnapshot(foreign.Path, null) == retained,
                    "wrong account affected");
            });
            Run("deletion plans are bound to their issuing store and may be used only once", delegate {
                var copies = AutoCopies(2);
                var plan = store.PrepareAutoDeletion(copies);
                string original = TreeSnapshot(root, null);
                Reject(delegate { new SlotStore(root, B).DeleteSelectedAuto(plan); });
                Reject(delegate { new SlotStore(root, A).DeleteSelectedAuto(plan); });
                Check(TreeSnapshot(root, null) == original, "foreign plan executor touched files");
                var result = store.DeleteSelectedAuto(plan);
                Check(result.Deleted == 2, "valid plan rejected after wrong-store attempts");
                var later = RestoreSecond(Find("batch source"), "old two", true);
                string after = TreeSnapshot(root, null);
                Reject(delegate { store.DeleteSelectedAuto(plan); });
                Check(TreeSnapshot(root, null) == after && Directory.Exists(later.Path), "plan replay deleted new files");
            });
            Run("select-all snapshot excludes auto copies created while confirming", delegate {
                var selected = AutoCopies(3);
                var plan = store.PrepareAutoDeletion(selected);
                var newer = RestoreSecond(Find("batch source"), "old two", true);
                string payload = TreeSnapshot(newer.Path, null);
                Unchanged(delegate {
                    var result = store.DeleteSelectedAuto(plan);
                    Check(result.Deleted == 3 && result.Skipped == 0, "selection expanded during confirmation");
                });
                Check(store.Backups().Single(x => x.Kind == "Auto").Path == newer.Path &&
                    TreeSnapshot(newer.Path, null) == payload, "new automatic copy deleted by a sweeping rescan");
            });
            Run("preview skips missing, damaged and unexpected files without modifying surviving copies", delegate {
                var copies = AutoCopies(5);
                string moved = store.Remove(copies[0]);
                Put(FileOf(copies[1]), "corrupted");
                Put(Path.Combine(copies[2].Path, A, "notes.txt"), "extra");
                File.Delete(Path.Combine(copies[3].Path, "slot.txt"));
                string raw = TreeSnapshot(root, null);
                var keep = new[] { moved, copies[1].Path, copies[2].Path, copies[3].Path };
                var unchanged = keep.Select(f => TreeSnapshot(f, null)).ToArray();
                var plan = store.PrepareAutoDeletion(copies);
                Check(plan.Count == 1 && plan.Skipped == 4 && TreeSnapshot(root, null) == raw, "unsafe preview");
                Unchanged(delegate {
                    var result = store.DeleteSelectedAuto(plan);
                    Check(result.Deleted == 1 && result.Skipped == 4, "incorrect summary for preflight skips");
                });
                Check(!Directory.Exists(copies[4].Path) && keep.Select(f => TreeSnapshot(f, null)).SequenceEqual(unchanged),
                    "damaged or moved backup affected");
            });
            Run("the batch result combines skipped preview rows and changes during confirmation", delegate {
                var copies = AutoCopies(5);
                Put(Path.Combine(copies[1].Path, "personal.txt"), "preexisting");
                var plan = store.PrepareAutoDeletion(copies);
                Check(plan.Count == 4 && plan.Skipped == 1, "preflight count");
                Put(Path.Combine(copies[2].Path, "slot.txt"), "changed after preview");
                Put(Path.Combine(copies[3].Path, A, "extra.txt"), "later");
                var keep = new[] { copies[1], copies[2], copies[3] };
                var unchanged = keep.Select(x => TreeSnapshot(x.Path, null)).ToArray();
                Unchanged(delegate {
                    var result = store.DeleteSelectedAuto(plan);
                    Check(result.Deleted == 2 && result.Skipped == 3, "skipped or deleted count mismatch");
                });
                Check(!Directory.Exists(copies[0].Path) && !Directory.Exists(copies[4].Path) &&
                    keep.Select(x => TreeSnapshot(x.Path, null)).SequenceEqual(unchanged),
                    "batch failed to preserve changed files or continue after a failure");
            });
            Run("another valid auto copy at an approved path is rejected even with the same size and write time", delegate {
                var copies = AutoCopies(3);
                var plan = store.PrepareAutoDeletion(new[] { copies[0], copies[1] });
                DateTime stamp = File.GetLastWriteTimeUtc(FileOf(copies[0]));
                string parked = Path.Combine(root, "parked");
                Directory.Move(copies[0].Path, parked);
                Directory.Move(copies[2].Path, copies[0].Path);
                File.SetLastWriteTimeUtc(FileOf(copies[0]), stamp);
                Check(File.ReadAllText(FileOf(copies[0])) == "progress 2" && store.Slots(copies[0]).Count == 1,
                    "replacement fixture is not valid");
                string preserved = TreeSnapshot(copies[0].Path, null);
                Unchanged(delegate {
                    var result = store.DeleteSelectedAuto(plan);
                    Check(result.Deleted == 1 && result.Skipped == 1, "replaced path was not skipped");
                });
                Check(!Directory.Exists(copies[1].Path) && TreeSnapshot(copies[0].Path, null) == preserved,
                    "same-path replacement deleted");
            });
            Run("a newly locked auto copy is kept and unrelated checks still complete", delegate {
                var copies = AutoCopies(3);
                var plan = store.PrepareAutoDeletion(copies);
                string before = TreeSnapshot(copies[1].Path, null);
                Unchanged(delegate {
                    using (File.Open(FileOf(copies[1]), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                    {
                        var result = store.DeleteSelectedAuto(plan);
                        Check(result.Deleted == 2 && result.Skipped == 1, "locked copy blocked the other deletions");
                    }
                });
                Check(TreeSnapshot(copies[1].Path, null) == before && !Directory.Exists(copies[0].Path) &&
                    !Directory.Exists(copies[2].Path), "locked copy changed or eligible backup retained");
            });
            Run("deleting all undo copies from a full restore preserves every restored slot and its source", delegate {
                var group = store.BackupAll(store.Live(), "all three");
                Put(Current(One), "recent first");
                Put(Current(Two), "recent second");
                Put(Current(Three), "recent third");
                var undo = store.RestoreAll(store.PrepareAll(group, store.Slots(group)));
                string source = TreeSnapshot(group.Path, null);
                Check(undo.Count == 3, "expected one automatic copy per slot");
                Unchanged(delegate {
                    var result = store.DeleteSelectedAuto(store.PrepareAutoDeletion(undo));
                    Check(result.Deleted == 3 && result.Skipped == 0, "did not delete all selected slots");
                });
                Check(TreeSnapshot(group.Path, null) == source && !store.Backups().Any(x => x.Kind == "Auto"),
                    "group backup changed while clearing auto copies");
            });
            Run("restore all replaces only matching numbered slots and preserves one undo per overwrite", delegate {
                var set = Pair("multi");
                Put(Legacy(set.Name, A, "ShareArchiveSaveFile.sav"), "do not copy");
                Put(Legacy(set.Name, A, "UserSettingSaveGame.sav"), "do not copy");
                Put(Legacy(set.Name, A, Three + ".bak"), "ignore");
                Put(Legacy(set.Name, A, Path.Combine("sub", Three)), "not a slot");
                Put(Legacy(set.Name, B, Two), "foreign data");
                Put(Legacy(set.Name, B, Three), "foreign data");
                string untouched = TreeSnapshot(live, Current(One), Current(Two));
                string source = TreeSnapshot(set.Path, null), before = Snapshot(null);
                var plan = store.PrepareAll(set, store.Slots(set));
                Check(Snapshot(null) == before && !store.Backups().Any(s => s.Kind == "Auto"),
                    "preparing the confirmation wrote game or undo data");
                var undo = store.RestoreAll(plan);
                CheckRestoredPair(untouched);
                Check(TreeSnapshot(set.Path, null) == source, "restore changed the backup source");
                Check(undo.Count == 2 && undo.All(b => b.Kind == "Auto") && undo[0].Path != undo[1].Path &&
                    store.Backups().Count(s => s.Kind == "Auto") == 2, "incorrect undo count");
                var copies = undo.ToDictionary(b => store.Slots(b).Single().Name,
                    b => File.ReadAllText(Path.Combine(b.Path, A, store.Slots(b).Single().Name)));
                Check(copies[One] == "first" && copies[Two] == "second-new", "incorrect undo contents");
            });
            Run("restore all fills a missing slot without fabricating its undo", delegate {
                var set = Pair("multi");
                File.Delete(Current(Two));
                string untouched = TreeSnapshot(live, Current(One), Current(Two));
                var undo = store.RestoreAll(store.PrepareAll(set, store.Slots(set)));
                CheckRestoredPair(untouched);
                var only = undo.Single();
                Check(only.Kind == "Auto" && store.Slots(only).Single().Name == One &&
                    File.ReadAllText(Path.Combine(only.Path, A, One)) == "first", "unexpected missing-slot undo");
            });
            Run("restoring two missing slots creates no automatic backup", delegate {
                var set = Pair("rescue");
                File.Delete(Current(One));
                File.Delete(Current(Two));
                string untouched = TreeSnapshot(live, Current(One), Current(Two));
                var undo = store.RestoreAll(store.PrepareAll(set, store.Slots(set)));
                CheckRestoredPair(untouched);
                Check(undo.Count == 0 && !store.Backups().Any(s => s.Kind == "Auto"), "phantom undo");
            });
            Run("batch mode rejects every single-slot format", delegate {
                Put(Legacy("single", A, Two), "old two");
                var single = Find("single");
                var manual = store.Backup(Second(), "manual");
                var auto = RestoreSecond(single, "old two", true);
                Unchanged(delegate {
                    foreach (var item in new[] { single, manual, auto })
                        Reject(delegate { store.PrepareAll(item, store.Slots(item)); });
                });
            });
            Run("batch mode rejects an incomplete list and duplicated or mixed slot objects", delegate {
                var set = Pair("multi");
                var unrelated = Pair("other");
                var slots = store.Slots(set);
                Unchanged(delegate {
                    Reject(delegate { store.PrepareAll(set, slots.Take(1).ToList()); });
                    Reject(delegate { store.PrepareAll(set, new List<SlotFile> { slots[0], slots[0] }); });
                    Reject(delegate { store.PrepareAll(set, new List<SlotFile> { slots[0], Second(unrelated) }); });
                });
            });
            Run("batch mode detects a zero-byte numbered slot omitted by the normal scan", delegate {
                var set = Pair("multi");
                Put(Legacy(set.Name, A, Three), "");
                Unchanged(delegate { Reject(delegate { store.PrepareAll(set, store.Slots(set)); }); });
            });
            Run("batch mode refuses edited source bytes with the original time and size", delegate {
                var set = Pair("multi");
                var plan = store.PrepareAll(set, store.Slots(set));
                DateTime modified = File.GetLastWriteTimeUtc(FileOf(set));
                Put(FileOf(set), "new two");
                File.SetLastWriteTimeUtc(FileOf(set), modified);
                Unchanged(delegate { Reject(delegate { store.RestoreAll(plan); }); });
            });
            Run("batch mode refuses a changed slot list after confirmation", delegate {
                var set = Pair("multi");
                var plan = store.PrepareAll(set, store.Slots(set));
                Put(Legacy(set.Name, A, Three), "new third");
                Unchanged(delegate { Reject(delegate { store.RestoreAll(plan); }); });
                plan = store.PrepareAll(set, store.Slots(set));
                File.Delete(FileOf(set));
                Unchanged(delegate { Reject(delegate { store.RestoreAll(plan); }); });
            });
            Run("batch mode aborts if a later target changed without changing size or time", delegate {
                var set = Pair("multi");
                var plan = store.PrepareAll(set, store.Slots(set));
                DateTime modified = File.GetLastWriteTimeUtc(Current(Two));
                Put(Current(Two), "second-alt");
                File.SetLastWriteTimeUtc(Current(Two), modified);
                Unchanged(delegate { Reject(delegate { store.RestoreAll(plan); }); });
            });
            Run("batch confirmation detects disappearing and newly created targets", delegate {
                var set = Pair("multi");
                var plan = store.PrepareAll(set, store.Slots(set));
                File.Delete(Current(Two));
                Unchanged(delegate { Reject(delegate { store.RestoreAll(plan); }); });
                plan = store.PrepareAll(set, store.Slots(set));
                Put(Current(Two), "cloud save");
                Unchanged(delegate { Reject(delegate { store.RestoreAll(plan); }); });
            });
            Run("restore-all plan cannot be used for another account", delegate {
                var set = Pair("both");
                Put(Legacy(set.Name, B, One), "other one");
                Put(Legacy(set.Name, B, Two), "other two");
                var other = new SlotStore(root, B);
                var plan = store.PrepareAll(set, store.Slots(set));
                Unchanged(delegate {
                    Reject(delegate { other.PrepareAll(set, store.Slots(set)); });
                    Reject(delegate { other.RestoreAll(plan); });
                });
            });
            Run("restore all leaves live files intact when undo storage is blocked", delegate {
                var set = Pair("multi");
                var plan = store.PrepareAll(set, store.Slots(set));
                string obstacle = Path.Combine(store.Home, "Auto");
                Put(obstacle, "blocked");
                Unchanged(delegate { Reject(delegate { store.RestoreAll(plan); }); });
                Check(File.ReadAllText(obstacle) == "blocked", "undo obstacle overwritten");
            });
            Run("all undo copies are ready before the first install, and a later write aborts safely", delegate {
                var set = Pair("multi");
                var plan = store.PrepareAll(set, store.Slots(set));
                string other = Snapshot(Current(Two));
                bool staged = false;
                try
                {
                    store.RestoreAll(plan, delegate(int count) {
                        if (count != 1) return;
                        staged = store.Backups().Count(x => x.Kind == "Auto") == 2 &&
                            File.ReadAllText(Current(One)) == "old one" && File.ReadAllText(Current(Two)) == "second-new";
                        Put(Current(Two), "concurrent game write");
                    });
                    throw new Exception("missed concurrent write");
                }
                catch (IOException ex) { Check(ex.Message.Contains("已回退"), "missing rollback status"); }
                Check(staged, "not all undo files were ready at first install");
                Check(Snapshot(Current(Two)) == other && File.ReadAllText(Current(Two)) == "concurrent game write",
                    "first slot not reverted or later game write lost");
                Check(Directory.GetFileSystemEntries(Path.Combine(store.Home, "Work")).Length == 0, "staging residue");
            });
            Run("late failure rolls back multiple replacements and a newly added slot", delegate {
                var set = Pair("mixed");
                Put(Legacy(set.Name, A, Three), "old three");
                File.Delete(Current(Two));
                var plan = store.PrepareAll(set, store.Slots(set));
                Check(plan.Count == 3 && plan.Summary.Contains("第 1、3 档") && plan.Summary.Contains("第 2 档"),
                    "confirmation does not distinguish additions from replacements");
                int last = 0;
                Unchanged(delegate {
                    try
                    {
                        store.RestoreAll(plan, delegate(int count) {
                            last = count;
                            if (count == 3) throw new IOException("simulated late error");
                        });
                        throw new Exception("a final error was ignored");
                    }
                    catch (IOException ex) { Check(ex.Message.Contains("已回退"), "incomplete rollback"); }
                });
                Check(last == 3 && !File.Exists(Current(Two)), "new file was left behind");
                Check(store.Backups().Count(x => x.Kind == "Auto") == 2, "undo copies lost");
                Check(Directory.GetFileSystemEntries(Path.Combine(store.Home, "Work")).Length == 0, "rollback residue");
            });
            Run("concurrent edit to a completed slot is preserved instead of being overwritten by rollback", delegate {
                var set = Pair("multi");
                var plan = store.PrepareAll(set, store.Slots(set));
                string other = Snapshot(Current(One));
                try
                {
                    store.RestoreAll(plan, delegate(int count) {
                        if (count == 2) Put(Current(One), "sync client");
                    });
                    throw new Exception("second verification missed an external write");
                }
                catch (IOException ex) { Check(ex.Message.Contains(One) && ex.Message.Contains("工作目录"), "missing path"); }
                Check(Snapshot(Current(One)) == other && File.ReadAllText(Current(One)) == "sync client",
                    "external update was lost or unrelated slot changed");
                string previous = Directory.GetFiles(Path.Combine(store.Home, "Work"), One + ".previous",
                    SearchOption.AllDirectories).Single();
                Check(File.ReadAllText(previous) == "first", "original file not preserved");
            });
            Run("tampered rollback file is never copied into the live folder", delegate {
                var set = Pair("multi");
                var plan = store.PrepareAll(set, store.Slots(set));
                string other = Snapshot(Current(One));
                string prior = null;
                try
                {
                    store.RestoreAll(plan, delegate(int count) {
                        if (count == 1) {
                            prior = Directory.GetFiles(Path.Combine(store.Home, "Work"), One + ".previous",
                                SearchOption.AllDirectories).Single();
                            Put(prior, "corrupted rollback");
                        }
                    });
                    throw new Exception("changed previous file was discarded");
                }
                catch (IOException ex) { Check(ex.Message.Contains("工作目录"), "missing manual recovery status"); }
                Check(prior != null && File.Exists(prior) && File.ReadAllText(Current(One)) != "corrupted rollback",
                    "bad recovery data was used");
                Check(Snapshot(Current(One)) == other, "other slots not rolled back");
                var copy = store.Backups().Single(x => x.Kind == "Auto" && store.Slots(x).Single().Name == One);
                Check(File.ReadAllText(Path.Combine(copy.Path, A, One)) == "first", "verified undo missing");
            });
            Run("a damaged pending file aborts before that slot is written", delegate {
                var set = Pair("multi");
                var plan = store.PrepareAll(set, store.Slots(set));
                bool injected = false;
                Unchanged(delegate {
                    Reject(delegate { store.RestoreAll(plan, delegate(int count) {
                        if (count != 1) return;
                        var staged = Directory.GetFiles(Path.Combine(store.Home, "Work"), Two + ".new",
                            SearchOption.AllDirectories).Single();
                        Put(staged, "wrong");
                        injected = true;
                    }); });
                });
                Check(injected, "failed before injection");
            });
            Run("ambiguous slot numbers and a reused batch plan cannot perform a write", delegate {
                var set = Pair("pair");
                string awkward = Legacy(set.Name, A, "ArchiveSaveFile.01.sav");
                Put(awkward, "ambiguous");
                Unchanged(delegate { Reject(delegate { store.PrepareAll(set, store.Slots(set)); }); });
                File.Delete(awkward);
                var plan = store.PrepareAll(set, store.Slots(set));
                store.RestoreAll(plan);
                Unchanged(delegate { Reject(delegate { store.RestoreAll(plan); }); });
                Check(store.Backups().Count(x => x.Kind == "Auto") == 2, "duplicate undo");
            });
            Run("permanent deletion rechecks the exact slot from the confirmation dialog", delegate {
                var set = Pair("pair");
                var first = RestoreSecond(set, "old two", true);
                var second = RestoreSecond(set, "old two", true);
                string snapshot = TreeSnapshot(root, null);
                Reject(delegate { store.DeleteAuto(first, Second(second)); });
                Check(snapshot == TreeSnapshot(root, null), "wrong confirmed backup was deleted");
                Unchanged(delegate { store.DeleteAuto(second, Second(second)); });
                Check(!Directory.Exists(second.Path) && Directory.Exists(first.Path), "wrong backup removed");
            });
            Run("renaming a shared multi-slot backup preserves all accounts, attachments and timestamp", delegate {
                const string stamp = "_2024-09-02_17-25-33";
                const string name = "旧名字" + stamp;
                Put(Legacy(name, A, One), "old first");
                Put(Legacy(name, A, Two), "old second");
                Put(Legacy(name, A, "ShareArchiveSaveFile.sav"), "old shared");
                Put(Legacy(name, B, Three), "other user");
                Put(Legacy(name, B, Path.Combine("extra", "notes.txt")), "attachment");
                var set = Find(name);
                Directory.CreateDirectory(Path.Combine(set.Path, "empty"));
                Put(Path.Combine(set.Path, "info.txt"), "top level note");
                string snapshot = TreeSnapshot(set.Path, null);
                Unchanged(delegate {
                    var changed = store.Rename(set, "新名字_战前");
                    Check(changed.Name == "新名字_战前" + stamp && BackupList.Time(changed) == BackupList.Time(set),
                        "timestamp lost or slot prefix injected");
                    Check(!Directory.Exists(set.Path) && TreeSnapshot(changed.Path, null) == snapshot,
                        "renaming rewrote the backup tree");
                    var other = new SlotStore(root, B).Backups().Single();
                    Check(other.Path == changed.Path && Find(changed.Name).Path == changed.Path,
                        "account views disagree on shared backup");
                });
            });
            Run("renamed multi-slot backup still restores only the chosen slot and creates undo", delegate {
                const string name = "旧档_2024-10-01_18-30-00";
                Put(Legacy(name, A, One), "untouched");
                Put(Legacy(name, A, Two), "old two");
                Put(Legacy(name, B, Two), "other two");
                var original = Find(name);
                var stale = Second(original);
                var renamed = store.Rename(original, "虎先锋战前");
                Unchanged(delegate { Reject(delegate { store.Restore(renamed, stale); }); });
                store = new SlotStore(root, A);
                var target = BackupList.Arrange(store.Backups(), "User", BackupOrder.Newest, "先锋").Single();
                Check(target.Path == renamed.Path, "renamed backup not found on reopening");
                RestoreSecond(target, "old two", true);
            });
            Run("legacy rename resolves duplicate directory names without replacing a backup", delegate {
                const string suffix = "_2024-11-21_09-28-46";
                Put(Legacy("before" + suffix, A, Two), "payload");
                Put(Legacy("after" + suffix, A, Two), "occupied");
                Unchanged(delegate {
                    var renamed = store.Rename(Find("before" + suffix), "after");
                    Check(renamed.Name == "after" + suffix + " (2)" && BackupList.Title(renamed) == "after",
                        "collision did not produce a searchable unique name");
                    Check(File.ReadAllText(FileOf(Find("after" + suffix))) == "occupied" &&
                        File.ReadAllText(FileOf(renamed)) == "payload", "collision damaged a backup");
                });
            });
            Run("legacy rename keeps copy number and accepts a slot-like user label", delegate {
                const string suffix = "_2024-12-10_01-02-03 (3)";
                Put(Legacy("旧档" + suffix, A, Two), "old");
                Unchanged(delegate {
                    var changed = store.Rename(Find("旧档" + suffix), "第1档_自定");
                    Check(changed.Name == "第1档_自定" + suffix && BackupList.Title(changed) == "第1档_自定",
                        "user prefix or copy number changed");
                    Check(Find(changed.Name).SlotLabel == "第2档", "slot came from label instead of actual file");
                });
            });
            Run("one user category includes both backup formats but never undo copies", delegate {
                Put(Legacy("第10回_战前_2024-09-10_10-00-00", A, Two), "ten");
                var manual = store.Backup(Second(), "第2回_战前");
                var original = store.Backups().Single(item => item.Kind == "Legacy");
                var undo = RestoreSecond(original, "ten", true);
                var all = store.Backups();
                var users = BackupList.Arrange(all, "User", BackupOrder.NameAscending, "");
                Check(all.Count == 3 && users.Count == 2 &&
                    users[0].Path == manual.Path && users[1].Path == original.Path, "merged user group mismatch");
                Check(BackupList.Arrange(all, "Auto", BackupOrder.Newest, "").Single().Path == undo.Path,
                    "undo category changed");
                Check(users.All(s => s.SlotLabel == "第2档" && !s.ToString().Contains("原版")),
                    "one-slot display differs by source");
            });
            Run("slot label uses only numbered save files from the current account", delegate {
                const string name = "shared";
                Put(Legacy(name, A, Two), "second");
                Put(Legacy(name, A, One), "first");
                Put(Legacy(name, A, "ShareArchiveSaveFile.sav"), "shared");
                Put(Legacy(name, A, Three + ".bak"), "backup");
                Put(Legacy(name, A, Path.Combine("nested", Three)), "nested");
                Put(Legacy(name, B, Three), "other");
                Check(Find(name).SlotLabel == "第1、2档", "slot summary leaked unrelated entries");
                Check(new SlotStore(root, B).Backups().Single().SlotLabel == "第3档", "other account slots leaked");
                Put(Legacy("empty", A, "UserSettingSaveGame.sav"), "settings");
                Check(Find("empty").SlotLabel == "无档位", "invented a slot for settings");
            });
            Run("renamed legacy entries participate in merged search and all six sort orders", delegate {
                const string suffix = "_2024-10-15_15-45-30";
                Put(Legacy("未修改" + suffix, A, Two), "old");
                var manual = store.Backup(Second(), "第10回_战前");
                var renamed = store.Rename(Find("未修改" + suffix), "第2回_战前");
                var all = store.Backups();
                foreach (BackupOrder order in Enum.GetValues(typeof(BackupOrder)))
                {
                    Check(BackupList.Arrange(all, "User", order, "未修改").Count == 0, "stale title");
                    var rows = BackupList.Arrange(all, "User", order, "战前");
                    bool manualFirst = order == BackupOrder.Newest || order == BackupOrder.NameDescending;
                    Check(rows.Count == 2 && rows[0].Path == (manualFirst ? manual.Path : renamed.Path) &&
                        rows[1].Path == (manualFirst ? renamed.Path : manual.Path), "combined search or sort failed");
                }
            });
            Run("legacy rename rejects unrelated accounts and stale folder references", delegate {
                Put(Legacy("onlyA", A, Two), "old A");
                var original = Find("onlyA");
                var other = new SlotStore(root, B);
                Unchanged(delegate {
                    Reject(delegate { other.Rename(original, "foreign"); });
                    var renamed = store.Rename(original, "newA");
                    Reject(delegate { store.Rename(original, "stale"); });
                    Check(store.Backups().Single().Path == renamed.Path &&
                        File.ReadAllText(FileOf(renamed)) == "old A", "foreign or stale rename altered the wrong folder");
                });
            });
            Run("duplicate of a numbered legacy copy retains a single parseable suffix", delegate {
                const string suffix = "_2024-11-21_09-28-46";
                Put(Legacy("旧" + suffix + " (2)", A, Two), "wanted");
                Put(Legacy("新" + suffix + " (2)", A, Two), "keep");
                Unchanged(delegate {
                    var renamed = store.Rename(Find("旧" + suffix + " (2)"), "新");
                    Check(renamed.Name == "新" + suffix + " (3)" && BackupList.Title(renamed) == "新" &&
                        File.ReadAllText(FileOf(Find("新" + suffix + " (2)"))) == "keep", "lost copy or stamp");
                });
            });
            Run("long legacy titles and case-only renames keep the complete user text", delegate {
                const string stamp = "_2024-08-20_03-02-01";
                string title = "boss" + new string('甲', 51);
                Put(Legacy(title + stamp, A, Two), "unchanged");
                Unchanged(delegate {
                    var original = Find(title + stamp);
                    var same = store.Rename(original, BackupList.Title(original));
                    Check(same.Name == title + stamp, "a long note was truncated");
                    var renamed = store.Rename(same, title.ToUpperInvariant());
                    Check(Find(renamed.Name).Name == title.ToUpperInvariant() + stamp &&
                        File.ReadAllText(FileOf(renamed)) == "unchanged", "case-only change failed");
                });
            });
            Run("reject unsafe legacy names and too-long descendant paths before any move", delegate {
                Put(Legacy("旧档", A, Two), "safe");
                Put(Legacy("旧档", B, Path.Combine(new string('a', 42), new string('x', 30) + ".sav")), "other");
                var old = Find("旧档");
                string snapshot = TreeSnapshot(old.Path, null);
                Unchanged(delegate {
                    foreach (string value in new string[] { null, "", "..", @"\/:*?", "CON", "lpt1.sav", "NUL" })
                        Reject(delegate { store.Rename(old, value); });
                    int chars = 260 - Path.GetDirectoryName(old.Path).Length - 1 - B.Length - 1 - 42 - 1 - 34 - 1;
                    Reject(delegate { store.Rename(old, new string('Z', chars)); });
                    Check(TreeSnapshot(old.Path, null) == snapshot && Find("旧档").Path == old.Path,
                        "failed rename changed the original backup");
                });
            });
            Run("target changes after confirmation, same length and timestamp", delegate {
                Put(Legacy("demo", A, Two), "rollback");
                BackupSet set = Find("demo");
                SlotFile incoming = Second(set), expected = store.Current(incoming);
                DateTime stamp = File.GetLastWriteTimeUtc(Current(Two));
                Put(Current(Two), "second-alt");
                File.SetLastWriteTimeUtc(Current(Two), stamp);
                Unchanged(delegate { Reject(delegate { store.Restore(set, incoming, expected); }); });
            });
            Run("target disappears or appears after confirmation", delegate {
                Put(Legacy("demo", A, Two), "rollback");
                BackupSet set = Find("demo");
                SlotFile incoming = Second(set), expected = store.Current(incoming);
                File.Delete(Current(Two));
                Unchanged(delegate { Reject(delegate { store.Restore(set, incoming, expected); }); });
                expected = store.Current(incoming);
                Check(expected == null, "target should be missing");
                Put(Current(Two), "new cloud save");
                Unchanged(delegate { Reject(delegate { store.Restore(set, incoming, expected); }); });
            });
            Run("auto-backup creation fails", delegate {
                Put(Legacy("demo", A, Two), "rollback");
                BackupSet set = Find("demo");
                SlotFile incoming = Second(set), expected = store.Current(incoming);
                string obstacle = Path.Combine(store.Home, "Auto");
                Put(obstacle, "file prevents directory creation");
                Unchanged(delegate { Reject(delegate { store.Restore(set, incoming, expected); }); });
                Check(File.ReadAllText(obstacle) == "file prevents directory creation", "obstacle overwritten");
            });
            Run("reject slot objects selected for a different account", delegate {
                Put(Legacy("both", A, Two), "backup A");
                Put(Legacy("both", B, Two), "backup B");
                var other = new SlotStore(root, B);
                BackupSet set = Find("both");
                SlotFile foreign = other.Slots(set).Single(), foreignLive = other.Live().Single();
                SlotFile own = Second(set);
                Unchanged(delegate {
                    Reject(delegate { store.Backup(foreignLive, "wrong"); });
                    Reject(delegate { store.Restore(set, foreign); });
                    Reject(delegate { store.Restore(set, own, foreignLive); });
                    Reject(delegate { other.Restore(set, own); });
                });
                Check(!store.Backups().Any(b => b.Kind != "Legacy"), "unexpected cross-account backup");
            });
            Run("Windows filename cleanup and deterministic rename collision", delegate {
                Unchanged(delegate {
                    const string invalid = "..\\/:*?\"<>|\r\n战前 .";
                    BackupSet set = store.Backup(Second(), invalid);
                    Check(set.Name.Contains("战前") && set.Name.IndexOfAny("\\/:*?\"<>|\r\n".ToCharArray()) < 0,
                        "unsafe or missing backup label");
                    string folder = Path.Combine(store.Home, "Manual");
                    Check(Path.GetDirectoryName(set.Path) == folder, "escaped backup area");
                    // Occupy the exact name before renaming, independent of clock resolution.
                    string occupied = Path.Combine(folder, set.Name.Replace("战前", "战后"));
                    string sentinel = Path.Combine(occupied, "keep.txt");
                    Put(sentinel, "do not overwrite");
                    set = store.Rename(set, "..\\战后:*");
                    Check(set.Path != occupied && set.Name.Contains("战后") && Path.GetDirectoryName(set.Path) == folder,
                        "rename failed to resolve collision");
                    Check(File.ReadAllText(sentinel) == "do not overwrite" &&
                        File.ReadAllText(FileOf(set)) == "second-new", "collision caused data loss");
                });
            });
            Run("empty or exclusively locked target stays intact", delegate {
                Put(Legacy("demo", A, Two), "rollback");
                BackupSet set = Find("demo");
                SlotFile incoming = Second(set);
                Unchanged(delegate {
                    using (File.Open(Current(Two), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                        Reject(delegate { store.Restore(set, incoming); });
                });
                Put(Current(Two), "");
                Unchanged(delegate { Reject(delegate { store.Restore(set, incoming); }); });
            });
            Run("unexpected extra files block manual backup management", delegate {
                BackupSet set = store.Backup(Second(), "original");
                string extra = Path.Combine(set.Path, A, "personal-note.txt");
                Put(extra, "keep");
                Unchanged(delegate {
                    Reject(delegate { store.Rename(set, "new"); });
                    Reject(delegate { store.Remove(set); });
                });
                Check(File.ReadAllText(extra) == "keep", "unexpected extra file touched");
            });
            Run("lost manifest blocks a selected backup", delegate {
                BackupSet set = store.Backup(Second(), "verified");
                SlotFile incoming = Second(set);
                File.Delete(Path.Combine(set.Path, "slot.txt"));
                Unchanged(delegate { Reject(delegate { store.Restore(set, incoming); }); });
            });
            Run("embedded resources and the Windows executable entry point", delegate {
                var exe = typeof(SlotStore).Assembly;
                Check(exe.EntryPoint != null && exe.EntryPoint.Name == "Main", "entry point");
                Check(exe.GetName().Version.ToString() == "1.18.0.0", "version");
                Check(exe.GetReferencedAssemblies().All(x => x.Name == "mscorlib" ||
                    x.Name == "System" || x.Name.StartsWith("System.", StringComparison.Ordinal)),
                    "unexpected third party assembly");
                string[] resources = new[] { "LICENSE", "open.wav", "wukong_bg.png", "wukong_monkey.png",
                    "wukong_monkey_light.png", "wukong_title.png", "wukong_title_light.png",
                    "wukong_title_en.png", "wukong_title_light_en.png", "logo_2.png", "logo_2_light.png",
                    "wukong_heishenhua.png", "minimized_btn.png", "minimized_btn_light.png",
                    "quit_btn.png", "quit_btn_light.png" };
                foreach (string resource in resources)
                    using (Stream bytes = exe.GetManifestResourceStream("SBR." + resource))
                        Check(bytes != null && bytes.Length > 100, "missing " + resource);
            });
            Run("binary 3 MiB, Unicode path, two backups and no temporary residue", delegate {
                string folder = Path.Combine(root, "测试 游戏", "b1", "Saved");
                string target = Path.Combine(folder, "SaveGames", A, Two);
                string first = Path.Combine(folder, "SaveGames", A, One);
                Put(first, "first");
                var large = new byte[3 * 1024 * 1024 + 37];
                new Random(528).NextBytes(large);
                File.WriteAllBytes(target, large);
                var local = new SlotStore(folder, A);
                var file = local.Live().Single(s => s.Name == Two);
                var x = local.Backup(file, "黄风大圣 战前");
                var y = local.Backup(file, "黄风大圣 战前");
                Check(x.Path != y.Path && File.Exists(FileOf(x)) && File.Exists(FileOf(y)), "colliding saves");
                Put(target, "changed");
                var undo = local.Restore(x, local.Slots(x).Single());
                Check(large.SequenceEqual(File.ReadAllBytes(target)), "binary changed");
                Check(File.ReadAllText(FileOf(undo)) == "changed", "undo changed");
                Check(File.ReadAllText(first) == "first", "other file changed");
                Check(Directory.GetFileSystemEntries(Path.Combine(local.Home, "Work")).Length == 0, "unexpected residue");
            });
            Run("reject malformed account paths and preserve live data", delegate {
                Unchanged(delegate {
                    foreach (string bad in new [] { "..", ".", "../" + A, "..\\" + A, "a:b", "" })
                        Reject(delegate { new SlotStore(root, bad); });
                });
            });
            Run("time order uses the original backup timestamp, including collision suffixes", delegate {
                string old = "old_2024-12-31_23-59-59", mid = "middle_2025-01-01_00-00-00";
                string recent = "latest_2025-01-01_00-00-01 (2)";
                foreach (var name in new[] { old, mid, recent }) Put(Legacy(name, A, Two), "archive");
                // Force folder modification order to disagree with the embedded backup times.
                Directory.SetLastWriteTime(Find(old).Path, new DateTime(2026, 4, 21, 10, 0, 0));
                Directory.SetLastWriteTime(Find(recent).Path, new DateTime(2023, 4, 21, 10, 0, 0));
                var catalog = store.Backups();
                var newest = BackupList.Arrange(catalog, "", BackupOrder.Newest);
                Check(newest.Select(b => b.Name).SequenceEqual(new[] { recent, mid, old }), "wrong newest-first order");
                Check(BackupList.Time(newest[0]) == new DateTime(2025, 1, 1, 0, 0, 1), "collision time not parsed");
                var oldest = BackupList.Arrange(catalog, "", BackupOrder.Oldest);
                Check(oldest.Select(b => b.Name).SequenceEqual(new[] { old, mid, recent }), "wrong oldest-first order");
            });
            Run("missing and invalid timestamps fall back to folder modification time", delegate {
                const string bad = "edited_2025-02-30_17-35-00", plain = "custom_name";
                Put(Legacy(bad, A, Two), "a");
                Put(Legacy(plain, A, Two), "b");
                Directory.SetLastWriteTime(Find(bad).Path, new DateTime(2025, 5, 1, 12, 0, 0));
                Directory.SetLastWriteTime(Find(plain).Path, new DateTime(2025, 5, 2, 12, 0, 0));
                var rows = BackupList.Arrange(store.Backups(), "Legacy", BackupOrder.Oldest);
                Check(rows.Count == 2 && rows[0].Name == bad, "invalid fallback order");
                var route = BackupList.Arrange(store.Backups(), "Legacy", BackupOrder.Route);
                Check(route.Count == 2 && route[0].Name == bad, "route ignored fallback time");
                foreach (var row in rows)
                    Check(BackupList.Time(row) == Directory.GetLastWriteTime(row.Path), "wrong fallback timestamp");
                Check(BackupList.Title(rows[1]) == plain, "lost unstructured legacy name");
            });
            Run("natural numeric order for Chinese notes in both directions", delegate {
                foreach (string note in new[] { "第10回", "第2回", "第1回" })
                    Put(Legacy(note + "_2025-02-01_12-00-00", A, Two), note);
                var catalog = store.Backups();
                var up = BackupList.Arrange(catalog, "", BackupOrder.NameAscending);
                Check(up.Select(BackupList.Title).SequenceEqual(new[] { "第1回", "第2回", "第10回" }),
                    "name ascending did not sort numbers naturally");
                var down = BackupList.Arrange(catalog, "", BackupOrder.NameDescending);
                Check(down.Select(BackupList.Title).SequenceEqual(new[] { "第10回", "第2回", "第1回" }),
                    "name descending did not sort numbers naturally");
            });
            Run("sort by note across slots and sources, keeping user underscores", delegate {
                Unchanged(delegate {
                    var first = store.Backup(store.Live().Single(s => s.Name == One), "C_战前");
                    var second = store.Backup(Second(), "A_战前");
                    Put(Legacy("B_战前_2024-01-02_12-34-56", A, Two), "legacy");
                    var rows = BackupList.Arrange(store.Backups(), "", BackupOrder.NameAscending);
                    Check(rows.Select(BackupList.Title).SequenceEqual(new[] { "A_战前", "B_战前", "C_战前" }),
                        "slot number, source or timestamp interfered with name sorting");
                    Check(rows.First().Path == second.Path && rows.Last().Path == first.Path, "wrong source mapped to row");
                });
            });
            Run("rename changes name order but preserves the backup timestamp", delegate {
                Unchanged(delegate {
                    var item = store.Backup(Second(), "Zulu");
                    store.Backup(Second(), "Bravo");
                    DateTime stamp = BackupList.Time(item);
                    var renamed = store.Rename(item, "Alpha");
                    var rows = BackupList.Arrange(store.Backups(), "Manual", BackupOrder.NameAscending);
                    Check(rows[0].Path == renamed.Path && BackupList.Title(rows[0]) == "Alpha", "stale name");
                    Check(BackupList.Time(rows[0]) == stamp, "time changed on rename");
                    Check(BackupList.FindIndex(rows, item.Path) == -1, "stale path is still selectable");
                });
            });
            Run("source filters stay isolated in all six orders", delegate {
                var manual = store.Backup(Second(), "manual");
                Put(Legacy("legacy", A, Two), "earlier");
                Put(Legacy("foreign", B, Two), "unrelated");
                var original = Find("legacy");
                var undo = RestoreSecond(original, "earlier", true);
                var catalog = store.Backups();
                Unchanged(delegate {
                    foreach (BackupOrder order in Enum.GetValues(typeof(BackupOrder)))
                    {
                        Check(BackupList.Arrange(catalog, "", order).Count == 3, "missing or extra backup");
                        foreach (var item in new[] { manual, original, undo })
                        {
                            var rows = BackupList.Arrange(catalog, item.Kind, order);
                            Check(rows.Count == 1 && rows[0].Path == item.Path, "source filter drifted");
                        }
                    }
                });
            });
            Run("identically named folders keep their identities across sorting and filtering", delegate {
                var manual = store.Backup(Second(), "same");
                Put(Legacy(manual.Name, A, Two), "different bytes");
                var original = Find(manual.Name);
                Check(manual.Path != original.Path, "bad identity fixture");
                var catalog = store.Backups();
                foreach (BackupOrder order in Enum.GetValues(typeof(BackupOrder)))
                {
                    var rows = BackupList.Arrange(catalog, "", order);
                    int a = BackupList.FindIndex(rows, manual.Path), b = BackupList.FindIndex(rows, original.Path);
                    Check(a >= 0 && b >= 0 && a != b && rows[a].Path == manual.Path && rows[b].Path == original.Path,
                        "selection was matched by name instead of full path");
                    var filtered = BackupList.Arrange(catalog, "Legacy", order);
                    Check(BackupList.FindIndex(filtered, manual.Path) == -1, "unexpected selection after filtering");
                }
            });
            Run("restore exactly the selected slot after resorting a legacy multi-slot backup", delegate {
                string name = "Alpha_2024-09-10_09-00-00";
                Put(Legacy(name, A, One), "unwanted first");
                Put(Legacy(name, A, Two), "wanted second");
                Put(Legacy("Zulu_2024-09-10_10-00-00", A, Two), "wrong backup");
                var catalog = store.Backups();
                var byTime = BackupList.Arrange(catalog, "", BackupOrder.Newest);
                var selected = byTime[1];
                Check(selected.Name == name, "initial selection");
                var slot = Second(selected);
                var byName = BackupList.Arrange(catalog, "", BackupOrder.NameAscending);
                int index = BackupList.FindIndex(byName, selected.Path);
                Check(index == 0, "reordered selection stayed at its old row");
                string otherFiles = Snapshot(Current(Two));
                var undo = store.Restore(byName[index], slot);
                Check(File.ReadAllText(Current(Two)) == "wanted second" && otherFiles == Snapshot(Current(Two)),
                    "resorting changed the restore target");
                Check(undo != null && File.ReadAllText(FileOf(undo)) == "second-new", "undo backup lost");
            });
            Run("empty and single-row lists have safe selection behavior", delegate {
                foreach (BackupOrder order in Enum.GetValues(typeof(BackupOrder)))
                {
                    var rows = BackupList.Arrange(store.Backups(), "Legacy", order);
                    Check(rows.Count == 0 && BackupList.FindIndex(rows, "missing") == -1, "phantom row");
                }
                Put(Legacy("only", A, Two), "single");
                var single = BackupList.Arrange(store.Backups(), "", BackupOrder.NameDescending);
                Check(single.Count == 1 && BackupList.FindIndex(single, single[0].Path) == 0 &&
                    BackupList.FindIndex(single, "missing") == -1, "unexpected single-row selection");
            });
            Run("clicking each sort header toggles direction and ignores the origin column", delegate {
                var order = BackupList.Toggle(BackupOrder.Newest, 0);
                Check(order == BackupOrder.NameAscending, "first name click");
                order = BackupList.Toggle(order, 0);
                Check(order == BackupOrder.NameDescending, "second name click");
                Check(BackupList.Toggle(order, 2) == order, "origin click");
                order = BackupList.Toggle(order, 1);
                Check(order == BackupOrder.Newest, "first time click");
                Check(BackupList.Toggle(order, 1) == BackupOrder.Oldest, "second time click");
                Check(BackupList.Toggle(BackupOrder.Oldest, 1) == BackupOrder.Newest, "third time click");
            });
            Run("sort preferences round-trip and missing or invalid values default to route order", delegate {
                foreach (BackupOrder order in Enum.GetValues(typeof(BackupOrder)))
                    Check(BackupList.ParseOrder(order.ToString()) == order, "order round-trip");
                foreach (var value in new string[] { null, "", "unknown", "77", "-1" })
                    Check(BackupList.ParseOrder(value) == BackupOrder.Route, "invalid setting");
            });
            Run("same-second duplicates sort by their numeric copy suffix in both directions", delegate {
                const string name = "龙_2026-12-26_12-34-56";
                foreach (string suffix in new string[] { " (2)", "", " (10)" })
                    Put(Legacy(name + suffix, A, Two), "copy" + suffix);
                var catalog = store.Backups();
                var newer = BackupList.Arrange(catalog, "Legacy", BackupOrder.Newest);
                var older = BackupList.Arrange(catalog, "Legacy", BackupOrder.Oldest);
                Check(newer.Count == 3 && newer[0].Name == name + " (10)" &&
                      newer[1].Name == name + " (2)" && newer[2].Name == name, "newest first");
                Check(older.Count == 3 && older[0].Name == name &&
                      older[1].Name == name + " (2)" && older[2].Name == name + " (10)", "oldest first");
            });
            Run("search matches a continuous Chinese substring inside the displayed name", delegate {
                var wanted = store.Backup(Second(), "第三回_黄眉战前");
                Put(Legacy("第三回_黄眉二阶段战前", A, Two), "separate words");
                var rows = BackupList.Arrange(store.Backups(), "", BackupOrder.Newest, "黄眉战");
                Check(rows.Count == 1 && rows[0].Path == wanted.Path, "Chinese substring mismatch");
            });
            Run("search trims query edges and ignores English case but preserves internal spaces", delegate {
                Put(Legacy("Chapter 2_BoSs Fight", A, Two), "match");
                Put(Legacy("Chapter 2_BoSsFight", A, Two), "different spacing");
                var rows = BackupList.Arrange(store.Backups(), "", BackupOrder.Oldest, " \tOSS fI  ");
                Check(rows.Count == 1 && rows[0].Name == "Chapter 2_BoSs Fight", "spacing or case mismatch");
            });
            Run("search treats regex punctuation and unmatched brackets literally", delegate {
                Put(Legacy("沙门村[2].+ (A)", A, Two), "literal");
                Put(Legacy("沙门村2abc", A, Two), "decoy");
                var catalog = store.Backups();
                foreach (string query in new[] { "[2].+", "[", ".+", "(A)" })
                {
                    var rows = BackupList.Arrange(catalog, "", BackupOrder.Newest, query);
                    Check(rows.Count == 1 && rows[0].Name == "沙门村[2].+ (A)", "literal query " + query);
                }
            });
            Run("search excludes generated metadata but preserves a user-entered legacy prefix", delegate {
                var manual = store.Backup(Second(), "虎先锋");
                Put(Legacy("第2档_虎先锋_2024-08-26_11-00-00", A, Two), "legacy");
                var catalog = store.Backups();
                var rows = BackupList.Arrange(catalog, "", BackupOrder.Newest, "第2档");
                Check(rows.Count == 1 && rows[0].Kind == "Legacy", "slot prefix visibility");
                foreach (var query in new[] { "2024-08-26", manual.Name.Substring(manual.Name.Length - 19), "单档", "原版" })
                    Check(BackupList.Arrange(catalog, "", BackupOrder.Newest, query).Count == 0,
                        "hidden metadata matched " + query);
            });
            Run("search includes the visible duplicate suffix after removing the timestamp", delegate {
                const string name = "龙_2026-12-26_12-34-56";
                foreach (string suffix in new[] { "", " (2)", " (20)" })
                    Put(Legacy(name + suffix, A, Two), "copy" + suffix);
                var rows = BackupList.Arrange(store.Backups(), "Legacy", BackupOrder.Newest, "龙 (2)");
                Check(rows.Count == 1 && rows[0].Name == name + " (2)", "visible copy number not searchable");
            });
            Run("empty query restores all rows in the same order after a search with no results", delegate {
                store.Backup(Second(), "手动");
                Put(Legacy("第3回", A, Two), "three");
                Put(Legacy("第11回", A, Two), "eleven");
                var catalog = store.Backups();
                foreach (BackupOrder order in Enum.GetValues(typeof(BackupOrder)))
                {
                    var original = BackupList.Arrange(catalog, "", order);
                    var empty = BackupList.Arrange(catalog, "", order, "不存在");
                    Check(original.Count == 3 && empty.Count == 0 &&
                        BackupList.FindIndex(empty, original[0].Path) == -1, "stale search selection");
                    foreach (string query in new string[] { null, "", " \t　" })
                        Check(BackupList.Arrange(catalog, "", order, query).Select(s => s.Path)
                            .SequenceEqual(original.Select(s => s.Path)), "clearing changed the row order or count");
                }
            });
            Run("search combines source filtering with all six sort modes", delegate {
                store.Backup(Second(), "第1回_战前");
                Put(Legacy("第2回_战前_2024-08-21_10-00-00", A, Two), "two");
                Put(Legacy("第10回_战前_2024-08-22_10-00-00", A, Two), "ten");
                Put(Legacy("第6回_战前_2024-08-20_10-00-00", A, Two), "six");
                Put(Legacy("第3回_战后_2024-08-23_10-00-00", A, Two), "unmatched");
                var catalog = store.Backups();
                foreach (BackupOrder order in Enum.GetValues(typeof(BackupOrder)))
                {
                    var rows = BackupList.Arrange(catalog, "Legacy", order, "战前");
                    var expected = order == BackupOrder.NameAscending ? new[] { 2, 6, 10 } :
                        order == BackupOrder.NameDescending ? new[] { 10, 6, 2 } :
                        (order == BackupOrder.Oldest || order == BackupOrder.Route || order == BackupOrder.Manual) ? new[] { 6, 2, 10 } : new[] { 10, 2, 6 };
                    Check(rows.Select(BackupList.Title).SequenceEqual(expected.Select(n => "第" + n + "回_战前")),
                        "source or order mismatch " + order);
                }
            });
            Run("equal matching names from separate sources stay selectable by full path", delegate {
                var manual = store.Backup(Second(), "盘丝洞");
                const string name = "盘丝洞_2024-08-26_20-30-00";
                Put(Legacy(name, A, Two), "legacy");
                var legacy = Find(name);
                var catalog = store.Backups();
                var both = BackupList.Arrange(catalog, "", BackupOrder.NameAscending, "丝洞");
                Check(both.Count == 2 && BackupList.FindIndex(both, manual.Path) >= 0 &&
                    BackupList.FindIndex(both, legacy.Path) >= 0, "matching titles collapsed");
                var filtered = BackupList.Arrange(catalog, "Manual", BackupOrder.NameAscending, "丝洞");
                Check(filtered.Count == 1 && filtered[0].Path == manual.Path &&
                    BackupList.FindIndex(filtered, legacy.Path) == -1, "hidden entry still selectable");
            });
            Run("renaming refreshes search results without changing live saves", delegate {
                Unchanged(delegate {
                    var original = store.Backup(Second(), "黄风岭");
                    var renamed = store.Rename(original, "挟魂崖");
                    var catalog = store.Backups();
                    Check(BackupList.Arrange(catalog, "Manual", BackupOrder.Newest, "黄风").Count == 0, "stale title");
                    var rows = BackupList.Arrange(catalog, "Manual", BackupOrder.Newest, "魂崖");
                    Check(rows.Count == 1 && rows[0].Path == renamed.Path, "renamed item not found");
                });
            });
            Run("search then restore only the requested slot in a matching multi-slot backup", delegate {
                const string name = "小西天_寺门前_2024-09-03_11-00-00";
                Put(Legacy(name, A, One), "unwanted first");
                Put(Legacy(name, A, Two), "wanted second");
                Put(Legacy(name, B, Two), "wrong account");
                Put(Legacy("小西天_寺门后_2024-09-03_12-00-00", A, Two), "wrong backup");
                var catalog = store.Backups();
                var selected = BackupList.Arrange(catalog, "", BackupOrder.Newest)[1];
                var filtered = BackupList.Arrange(catalog, "", BackupOrder.Newest, "门前");
                Check(selected.Name == name && filtered.Count == 1 && BackupList.FindIndex(filtered, selected.Path) == 0,
                    "filtered row does not identify the original backup");
                RestoreSecond(filtered[0], "wanted second", true);
            });
            Console.WriteLine("{0} passed, {1} failed", passed, failed);
            return failed == 0 ? 0 : 1;
        }
    }
}
