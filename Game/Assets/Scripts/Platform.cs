using System;
using System.Diagnostics;
using System.IO;
using UnityEngine;

namespace Together
{
    /// <summary>
    /// The differences between Windows, Mac and Linux in one place: where the game's own folder is (beside Together.exe, or
    /// beside Together.app), where helper programs are found (bundled with the game, or installed with Homebrew on a
    /// Mac), and the file picker.
    /// </summary>
    public static class Platform
    {
        public static bool IsMac => Application.platform == RuntimePlatform.OSXPlayer || Application.platform == RuntimePlatform.OSXEditor;
        public static bool IsWindows => Application.platform == RuntimePlatform.WindowsPlayer || Application.platform == RuntimePlatform.WindowsEditor;

        public static bool IsLinux => Application.platform == RuntimePlatform.LinuxPlayer || Application.platform == RuntimePlatform.LinuxEditor;

        /// <summary>The folder the player sees the game in: next to Together.exe on Windows, next to Together.app on a Mac.</summary>
        public static string GameFolder
        {
            get
            {
                // Windows: <folder>/Together_Data   Mac: <folder>/Together.app/Contents
                var up = IsMac && !Application.isEditor ? Path.Combine(Application.dataPath, "..", "..") : Path.Combine(Application.dataPath, "..");
                return Path.GetFullPath(up);
            }
        }

        /// <summary>A helper program (whisper-server, ffmpeg, node): first the copy that ships with the game in the given
        /// folder under the game folder, then (on a Mac) the usual Homebrew places, then anywhere on the PATH. Null if none.</summary>
        public static string FindTool(string bundledSubfolder, string name)
        {
            string file = IsWindows ? name + ".exe" : name;
            var bundled = Path.Combine(GameFolder, bundledSubfolder, file);
            if (File.Exists(bundled)) { if (IsLinux) Runnable(bundled); return bundled; }
            if (IsMac)
            {
                // the game folder's copy for Macs sits in a "mac" subfolder, so one folder can carry both
                var macCopy = Path.Combine(GameFolder, bundledSubfolder, "mac", file);
                if (File.Exists(macCopy)) return macCopy;
                foreach (var dir in new[] { "/opt/homebrew/bin", "/usr/local/bin" })
                    if (File.Exists(Path.Combine(dir, file))) return Path.Combine(dir, file);
            }
            var path = Environment.GetEnvironmentVariable("PATH") ?? "";
            foreach (var dir in path.Split(Path.PathSeparator))
            {
                try
                {
                    var p = Path.Combine(dir.Trim(), file);
                    if (File.Exists(p)) return p;
                }
                catch (Exception) { }
            }
            return null;
        }

        /// <summary>Linux: a file unpacked by some archive programs has lost the mark that lets it be run; put it back.</summary>
        public static void Runnable(string file)
        {
            try { using var p = Process.Start(new ProcessStartInfo { FileName = "/bin/chmod", Arguments = "u+x \"" + file + "\"", UseShellExecute = false }); p.WaitForExit(3000); }
            catch (Exception) { }
        }

        /// <summary>Linux: the desktop's own chooser, through zenity (Mint, Ubuntu, Gnome) or kdialog (KDE).</summary>
        static string PickLinux(string title, string windowsFilter, string startIn)
        {
            try { Directory.CreateDirectory(startIn); } catch (Exception) { }
            // "Pictures (jpg, png)\0*.jpg;*.png\0..." : its names and patterns in turn
            var parts = (windowsFilter ?? "").Split('\0');
            string q(string x) => "\"" + x.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
            string Any(string pats) => string.Join(" ", System.Linq.Enumerable.Select(pats.Split(';'), p => p == "*.*" ? "*" : p + (p.ToUpperInvariant() == p ? "" : " " + p.ToUpperInvariant())));
            string zen = "--file-selection --title=" + q(title) + " --filename=" + q(startIn.TrimEnd('/') + "/"), kde = "";
            for (int i = 0; i + 1 < parts.Length; i += 2)
            {
                if (parts[i].Length == 0 || parts[i + 1].Length == 0) break;
                zen += " --file-filter=" + q(parts[i] + " | " + Any(parts[i + 1])); kde += (kde.Length > 0 ? "\n" : "") + parts[i].Replace("(", "").Replace(")", "") + " (" + Any(parts[i + 1]) + ")";
            }
            foreach (var (exe, args) in new[] { ("zenity", zen), ("kdialog", "--title " + q(title) + " --getopenfilename " + q(startIn) + " " + q(kde)) })
            {
                var at = FindTool("Tools", exe); if (at == null) continue;
                try
                {
                    using var p = Process.Start(new ProcessStartInfo { FileName = at, Arguments = args, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true });
                    p.ErrorDataReceived += (_, __) => { }; p.BeginErrorReadLine();
                    string got = p.StandardOutput.ReadToEnd().Trim(); p.WaitForExit();
                    return string.IsNullOrEmpty(got) || !File.Exists(got) ? null : got;
                }
                catch (Exception e) { UnityEngine.Debug.LogWarning("[File] " + exe + ": " + e.Message); }
            }
            UnityEngine.Debug.LogWarning("[File] no file chooser found: install zenity");
            return null;
        }

        /// <summary>Asks the player to pick a file. Windows: the usual Open dialog. Mac: the Finder's chooser. Linux: zenity.</summary>
        public static string PickFile(string title, string windowsFilter, string macExtension, string startIn)
        {
            if (IsLinux) return PickLinux(title, windowsFilter, startIn);
            if (!IsMac) return UI.FilePicker.Open(title, windowsFilter, startIn);
            try
            {
                Directory.CreateDirectory(startIn);
                string script = $"POSIX path of (choose file with prompt \"{title}\" of type {{\"{macExtension}\"}} default location (POSIX file \"{startIn}\"))";
                var p = Process.Start(new ProcessStartInfo
                {
                    FileName = "/usr/bin/osascript",
                    Arguments = "-e '" + script.Replace("'", "'\\''") + "'",
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                });
                string result = p.StandardOutput.ReadToEnd().Trim();
                p.WaitForExit();
                return string.IsNullOrEmpty(result) ? null : result;
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
