using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace WuKong_Saved_Backup_Recover
{
    // Read-only discovery. Never construct an empty save tree or change an install.
    public static class GamePaths
    {
        const string Game = "BlackMythWukong";
        const string App = "2358720";
        const int Limit = 2 * 1024 * 1024;
        const StringComparison Same = StringComparison.OrdinalIgnoreCase;
        // Match whole key/value pairs, including fields we ignore. Otherwise a numeric
        // app ID can consume the next key as its value in an adjacent line.
        static readonly Regex SteamFields = new Regex(
            @"""(?<key>[A-Za-z0-9_.-]+)""\s*""(?<value>(?:\\.|[^""\\])*)""",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex EpicFields = new Regex(
            @"""InstallLocation""\s*:\s*""(?<value>(?:\\.|[^""\\])*)""",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static string Local(string value)
        {
            if (String.IsNullOrWhiteSpace(value)) return "";
            try
            {
                value = value.Trim().Trim('"');
                if (!Path.IsPathRooted(value) || value.StartsWith(@"\\", StringComparison.Ordinal) ||
                    value.StartsWith("//", StringComparison.Ordinal)) return "";
                if (Path.DirectorySeparatorChar == '\\' &&
                    (value.Length < 3 || !Char.IsLetter(value[0]) || value[1] != ':' ||
                    (value[2] != '\\' && value[2] != '/'))) return "";
                string full = Path.GetFullPath(value);
                return full == Path.GetPathRoot(full) ? full :
                    full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            }
            catch (Exception) { return ""; }
        }

        static string Join(string parent, params string[] parts)
        {
            if (String.IsNullOrEmpty(parent)) return "";
            try
            {
                foreach (string part in parts) parent = Path.Combine(parent, part);
                return parent;
            }
            catch (ArgumentException) { return ""; }
        }

        static bool IsGameSaved(string path)
        {
            if (String.IsNullOrEmpty(path)) return false;
            string parent = Path.GetDirectoryName(path);
            return String.Equals(Path.GetFileName(path), "Saved", Same) &&
                   String.Equals(Path.GetFileName(parent), "b1", Same);
        }

        static string ExistingSaved(string installation)
        {
            string target = Join(Local(installation), "b1", "Saved");
            return Directory.Exists(target) ? Local(target) : "";
        }

        // Keep the existing manual choices (game root, b1, Saved, SaveGames or
        // an explicit custom save root). b1/Saved itself need not contain an account.
        public static string ResolveSelection(string selection)
        {
            string folder = Local(selection);
            if (folder.Length == 0 || !Directory.Exists(folder)) return "";
            if (String.Equals(Path.GetFileName(folder), "SaveGames", Same))
                folder = Local(Path.GetDirectoryName(folder));
            if (folder.Length == 0) return "";
            if (IsGameSaved(folder)) return folder;
            string target = ExistingSaved(folder);
            if (target.Length > 0) return target;
            string sub = Join(folder, "Saved");
            if (Directory.Exists(sub) && (IsGameSaved(sub) || Directory.Exists(Join(sub, "SaveGames"))))
                return sub;
            return Directory.Exists(Join(folder, "SaveGames")) ? folder : "";
        }

        public static string[] Accounts(string folder)
        {
            string path = Join(Local(folder), "SaveGames");
            if (!Directory.Exists(path)) return new string[0];
            return Directory.GetDirectories(path).Select(x => Path.GetFileName(x)).OrderBy(s => s).ToArray();
        }

        public enum Source { Missing, Ambiguous, Suggestion, Registered, Manual }

        public sealed class Location
        {
            public readonly string Folder;
            public readonly Source Kind;
            // This binding is assigned only by a user action in the folder picker.
            public readonly string Binding;
            public bool Usable { get { return Kind == Source.Registered || Kind == Source.Manual; } }

            internal readonly string[] RegisteredRoots;

            internal Location(string folder, Source kind, string binding = "", string[] registered = null)
            {
                Folder = folder;
                Kind = kind;
                Binding = binding;
                RegisteredRoots = registered ?? new string[0];
            }
        }

        static bool HasGame(string installation)
        {
            return File.Exists(Join(installation, "b1.exe")) ||
                   File.Exists(Join(installation, "b1", "Binaries", "Win64", "b1-Win64-Shipping.exe"));
        }

        static string InstallOf(string folder)
        {
            if (!IsGameSaved(folder)) return "";
            return Local(Path.GetDirectoryName(Path.GetDirectoryName(folder)));
        }

        // Manual selection can also point at a deliberately chosen custom save root.
        // If it came from an installation, a remaining Saved tree alone must not re-enable it.
        public static Location Confirm(string selection, Location detected)
        {
            string folder = ResolveSelection(selection);
            if (folder.Length == 0) throw new IOException(@"请选择游戏目录下的 b1\Saved 文件夹。");
            string install = InstallOf(folder);
            bool registered = detected != null &&
                detected.RegisteredRoots.Contains(install, StringComparer.OrdinalIgnoreCase);
            bool program = HasGame(install);
            if (registered && !program) throw new IOException("游戏安装位置已变化，请重新选择。");
            return new Location(folder, Source.Manual, registered ? "installed" : program ? "game" : "custom");
        }

        public static Location Recall(string path, string confirmed, string binding)
        {
            // V1.17 Path could have been written by an account/order change. Never use it as consent.
            if (String.IsNullOrEmpty(confirmed) || !String.Equals(Local(path), Local(confirmed), Same)) return null;
            string folder = ResolveSelection(path);
            if (folder.Length == 0 || !String.Equals(folder, Local(confirmed), Same)) return null;
            if (binding != "custom")
            {
                string install = InstallOf(folder);
                if ((binding != "installed" && binding != "game") || !HasGame(install)) return null;
                if (binding == "installed" && !OfficialRoots(RegisteredGames(), SteamRoots())
                    .Contains(install, StringComparer.OrdinalIgnoreCase)) return null;
            }
            return new Location(folder, Source.Manual, binding);
        }

        static string ReadSmall(string file)
        {
            if (!File.Exists(file)) return "";
            try
            {
                using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    if (stream.Length <= 0 || stream.Length > Limit) return "";
                    using (var reader = new StreamReader(stream, Encoding.UTF8, true))
                        return reader.ReadToEnd();
                }
            }
            catch (Exception) { return ""; }
        }

        static string Unescape(Match match)
        {
            return match.Groups["value"].Value.Replace(@"\\", @"\").Replace(@"\/", "/");
        }

        static IEnumerable<string> Libraries(string root)
        {
            yield return root;
            foreach (var file in new[] { Join(root, "steamapps", "libraryfolders.vdf"),
                                         Join(root, "config", "libraryfolders.vdf") })
            {
                foreach (Match m in SteamFields.Matches(ReadSmall(file)))
                {
                    string key = m.Groups["key"].Value;
                    if (!String.Equals(key, "path", Same) && !Char.IsDigit(key[0])) continue;
                    string library = Local(Unescape(m));
                    if (library.Length > 0) yield return library;
                }
            }
        }

        static IEnumerable<string> SteamGames(IEnumerable<string> roots, bool manifests)
        {
            var libraries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string root in roots.Select(Local).Where(x => x.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                foreach (string library in Libraries(root))
                {
                    if (!libraries.Add(library)) continue;
                    string apps = Join(library, "steamapps");
                    if (!manifests)
                    {
                        yield return Join(apps, "common", Game);
                        continue;
                    }
                    string acf = ReadSmall(Join(apps, "appmanifest_" + App + ".acf"));
                    var fields = SteamFields.Matches(acf).Cast<Match>().ToArray();
                    if (fields.Any(m => String.Equals(m.Groups["key"].Value, "appid", Same) &&
                        Unescape(m) != App)) continue;
                    foreach (Match m in fields)
                    {
                        if (!String.Equals(m.Groups["key"].Value, "installdir", Same)) continue;
                        string name = Unescape(m);
                        if (name.Length > 0 && name != "." && name != ".." &&
                            name.IndexOfAny(new[] { '/', '\\', ':', '\0' }) < 0)
                            yield return Join(apps, "common", name);
                    }
                }
            }
        }

        static IEnumerable<string> Nearby(string directory)
        {
            string tool = Local(directory);
            if (tool.Length == 0) yield break;
            // Support a portable copy in the install, its subfolders or beside the game.
            for (string p = tool; !String.IsNullOrEmpty(p); p = Path.GetDirectoryName(p))
            {
                if (String.Equals(Path.GetFileName(p), Game, Same) || HasGame(p))
                    yield return p;
                if (p == tool) yield return Join(p, Game);
            }
        }

        static IEnumerable<string> OfficialRoots(IEnumerable<string> installs, IEnumerable<string> steamRoots)
        {
            return (installs ?? new string[0]).Concat(SteamGames(steamRoots ?? new string[0], true))
                .Select(Local).Where(p => p.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase);
        }

        // A saved path is a hint, never evidence of an install. Rank the evidence BEFORE
        // checking Saved: a fresh install must not fall through to an old copy with accounts.
        public static Location Detect(string previous, string toolDirectory, IEnumerable<string> installs,
            IEnumerable<string> steamRoots, IEnumerable<string> common)
        {
            var roots = (steamRoots ?? new string[0]).ToArray();
            string[] active = OfficialRoots(installs, roots).Where(HasGame).ToArray();
            if (active.Length > 1) return new Location("", Source.Ambiguous, "", active);
            if (active.Length == 1)
            {
                string saved = ExistingSaved(active[0]);
                return new Location(saved, saved.Length == 0 ? Source.Missing : Source.Registered, "", active);
            }

            // Portable and unregistered copies are only suggestions. Even a complete
            // copy can be a backup; never allow a shortcut to write before confirmation.
            var candidates = Nearby(toolDirectory).Concat(SteamGames(roots, false))
                .Concat(common ?? new string[0]).Concat(new[] { InstallOf(ResolveSelection(previous)) })
                .Select(Local).Where(p => p.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase)
                .Where(HasGame).Take(2).ToArray();
            if (candidates.Length > 1) return new Location("", Source.Ambiguous);
            if (candidates.Length == 1)
            {
                string saved = ExistingSaved(candidates[0]);
                if (saved.Length > 0) return new Location(saved, Source.Suggestion);
            }
            return new Location("", Source.Missing);
        }

        public static string Find(string previous, string toolDirectory, IEnumerable<string> installs,
            IEnumerable<string> steamRoots)
        {
            return Detect(previous, toolDirectory, installs, steamRoots, null).Folder;
        }

        static string RegistryValue(RegistryHive hive, RegistryView view, string key, string name)
        {
            try
            {
                using (var baseKey = RegistryKey.OpenBaseKey(hive, view))
                using (var sub = baseKey.OpenSubKey(key, false))
                    return sub == null ? "" : Local(sub.GetValue(name) as string);
            }
            catch (Exception) { return ""; }
        }

        static IEnumerable<string> RegisteredGames()
        {
            const string uninstall = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Steam App " + App;
            foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
            {
                yield return RegistryValue(RegistryHive.LocalMachine, view, uninstall, "InstallLocation");
                yield return RegistryValue(RegistryHive.CurrentUser, view, uninstall, "InstallLocation");
            }
            string epic = Join(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                "Epic", "UnrealEngineLauncher", "LauncherInstalled.dat");
            foreach (Match m in EpicFields.Matches(ReadSmall(epic)))
            {
                string path = Local(Unescape(m));
                if (String.Equals(Path.GetFileName(path), Game, Same) || HasGame(path))
                    yield return path;
            }
        }

        static IEnumerable<string> SteamRoots()
        {
            const string key = @"SOFTWARE\Valve\Steam";
            foreach (var view in new[] { RegistryView.Registry32, RegistryView.Registry64 })
            {
                yield return RegistryValue(RegistryHive.CurrentUser, view, key, "SteamPath");
                yield return RegistryValue(RegistryHive.LocalMachine, view, key, "InstallPath");
            }
        }

        static IEnumerable<string> LocalDisks()
        {
            DriveInfo[] drives;
            try { drives = DriveInfo.GetDrives(); }
            catch (Exception) { yield break; }
            foreach (DriveInfo drive in drives)
            {
                bool ready;
                try { ready = drive.DriveType == DriveType.Fixed && drive.IsReady; }
                catch (Exception) { continue; }
                if (ready) yield return drive.RootDirectory.FullName;
            }
        }

        static IEnumerable<string> CommonInstalls()
        {
            // These disks may include copies of entire Steam libraries. Treat manifests
            // outside the registered Steam client's library list as hints only.
            var disks = LocalDisks().ToArray();
            var games = disks.SelectMany(drive => new[] { Join(drive, Game), Join(drive, "Games", Game),
                Join(drive, "Epic Games", Game), Join(drive, "Program Files", "Epic Games", Game),
                Join(drive, "WeGameApps", Game), Join(drive, "WeGameApps", "rail_apps", Game) });
            var libraries = disks.SelectMany(drive => new[] { Join(drive, "SteamLibrary"), Join(drive, "Steam"),
                Join(drive, "Games", "Steam"), Join(drive, "Games", "SteamLibrary"),
                Join(drive, "Program Files (x86)", "Steam"), Join(drive, "Program Files", "Steam") });
            foreach (string p in games.Concat(SteamGames(libraries, true)).Concat(SteamGames(libraries, false)))
                yield return p;
        }

        public static Location Locate(string previous)
        {
            return Detect(previous, AppDomain.CurrentDomain.BaseDirectory, RegisteredGames(), SteamRoots(), CommonInstalls());
        }

        public static string Default(string previous)
        {
            return Locate(previous).Folder;
        }
    }
}
