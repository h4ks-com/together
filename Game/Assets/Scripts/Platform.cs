using System;
using System.Diagnostics;
using System.IO;
using UnityEngine;

namespace Together
{
    /// <summary>
    /// The differences between Windows and Mac in one place: where the game's own folder is (beside Together.exe, or
    /// beside Together.app), where helper programs are found (bundled with the game, or installed with Homebrew on a
    /// Mac), and the file picker.
    /// </summary>
    public static class Platform
    {
        public static bool IsMac => Application.platform == RuntimePlatform.OSXPlayer || Application.platform == RuntimePlatform.OSXEditor;
        public static bool IsWindows => Application.platform == RuntimePlatform.WindowsPlayer || Application.platform == RuntimePlatform.WindowsEditor;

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
            if (File.Exists(bundled)) return bundled;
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

        /// <summary>Asks the player to pick a file. Windows: the usual Open dialog. Mac: the Finder's chooser.</summary>
        public static string PickFile(string title, string windowsFilter, string macExtension, string startIn)
        {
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
