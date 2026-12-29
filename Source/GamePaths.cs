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

        static bool HasAccounts(string folder)
        {
            string path = Join(folder, "SaveGames");
            try { return Directory.Exists(path) && Directory.EnumerateDirectories(path).Any(); }
            catch (Exception) { return false; }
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

        static IEnumerable<string> SteamGames(IEnumerable<string> roots)
        {
            var libraries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string root in roots.Select(Local).Where(x => x.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                foreach (string library in Libraries(root))
                {
                    if (!libraries.Add(library)) continue;
                    string apps = Join(library, "steamapps");
                    string acf = ReadSmall(Join(apps, "appmanifest_" + App + ".acf"));
                    foreach (Match m in SteamFields.Matches(acf))
                    {
                        if (!String.Equals(m.Groups["key"].Value, "installdir", Same)) continue;
                        string name = Unescape(m);
                        if (name.Length > 0 && name != "." && name != ".." &&
                            name.IndexOfAny(new[] { '/', '\\', ':', '\0' }) < 0)
                            yield return Join(apps, "common", name);
                    }
                    yield return Join(apps, "common", Game);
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
                if (String.Equals(Path.GetFileName(p), Game, Same) || File.Exists(Join(p, "b1.exe")))
                    yield return p;
                if (p == tool) yield return Join(p, Game);
            }
        }

        // Separated from machine-specific discovery so tests use only their mock directories.
        public static string Find(string current, string toolDirectory, IEnumerable<string> installs,
            IEnumerable<string> steamRoots)
        {
            string previous = ResolveSelection(current);
            if (IsGameSaved(previous)) return previous;
            string empty = "";
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string source in Nearby(toolDirectory).Concat(installs ?? new string[0])
                .Concat(SteamGames(steamRoots ?? new string[0])))
            {
                string path = ExistingSaved(source);
                if (path.Length == 0 || !seen.Add(path)) continue;
                if (HasAccounts(path)) return path;
                if (empty.Length == 0) empty = path;
            }
            return empty;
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
                if (String.Equals(Path.GetFileName(path), Game, Same) || File.Exists(Join(path, "b1.exe")))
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
            yield return Join(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam");
            yield return Join(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Steam");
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

        public static string Default(string current)
        {
            var previous = ResolveSelection(current);
            if (IsGameSaved(previous)) return previous;
            string located = Find("", AppDomain.CurrentDomain.BaseDirectory, RegisteredGames(), SteamRoots());
            if (HasAccounts(located)) return located;
            // Only fixed names are probed. Do not recursively walk disks or create directories.
            var disks = LocalDisks().ToArray();
            var games = disks.SelectMany(drive => new[] { Join(drive, Game), Join(drive, "Games", Game),
                Join(drive, "Epic Games", Game), Join(drive, "Program Files", "Epic Games", Game),
                Join(drive, "WeGameApps", Game), Join(drive, "WeGameApps", "rail_apps", Game) });
            var libraries = disks.SelectMany(drive => new[] { Join(drive, "SteamLibrary"), Join(drive, "Steam"),
                Join(drive, "Games", "Steam"), Join(drive, "Games", "SteamLibrary"),
                Join(drive, "Program Files (x86)", "Steam"), Join(drive, "Program Files", "Steam") });
            string more = Find("", "", games, libraries);
            if (HasAccounts(more)) return more;
            if (located.Length > 0) return located;
            return more;
        }
    }
}
