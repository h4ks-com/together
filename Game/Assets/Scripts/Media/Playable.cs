using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Together.Media
{
    /// <summary>
    /// Videos as the phone and the in-game pages can play them. Their browser has no H.264 (what an .mp4 nearly always
    /// is): such a video was a blank box. Anything like that is turned into WebM (VP8 and Opus) the first time it is
    /// looked at and kept in the temporary folder; the file itself is never touched.
    /// </summary>
    public static class Playable
    {
        static readonly Dictionary<string, object> Locks = new Dictionary<string, object>();

        static bool Foreign(string path)
        {
            var e = System.IO.Path.GetExtension(path).ToLowerInvariant();
            return e == ".mp4" || e == ".m4v" || e == ".mov" || e == ".mkv" || e == ".avi";
        }

        /// <summary>The file to hand to a page in place of this one. Blocking the first time (call off the main thread).</summary>
        public static string For(string path)
        {
            if (path == null || !Foreign(path) || !Ffmpeg.Available || !File.Exists(path)) return path;
            try
            {
                var fi = new FileInfo(path);
                string key;
                using (var md5 = MD5.Create())
                    key = BitConverter.ToString(md5.ComputeHash(Encoding.UTF8.GetBytes($"{fi.FullName}|{fi.Length}|{fi.LastWriteTimeUtc.Ticks}"))).Replace("-", "").ToLowerInvariant();
                var folder = Path.Combine(Path.GetTempPath(), "Together", "videos");
                var made = Path.Combine(folder, key + ".webm");
                object l;
                lock (Locks) if (!Locks.TryGetValue(key, out l)) Locks[key] = l = new object();
                lock (l)
                {
                    if (File.Exists(made)) return made;
                    Directory.CreateDirectory(folder);
                    var part = made + ".part";
                    bool ok = Run($"-i \"{path}\" -map 0:v:0? -map 0:a:0? {Video} {Sound} -f webm \"{part}\"", 180000) && File.Exists(part) && new FileInfo(part).Length > 0;
                    if (ok) { File.Move(part, made); UnityEngine.Debug.Log($"[Media] made {Path.GetFileName(path)} playable in pages ({new FileInfo(made).Length / 1024} KB)"); return made; }
                    try { if (File.Exists(part)) File.Delete(part); } catch (Exception) { }
                }
            }
            catch (Exception e) { UnityEngine.Debug.LogWarning("[Media] couldn't make that video playable: " + e.Message); }
            return path;
        }

        public const string Video = "-c:v libvpx -deadline realtime -cpu-used 5 -threads 4 -b:v 2500k -maxrate 4000k -bufsize 4000k -g 30 -pix_fmt yuv420p";
        public const string Sound = "-c:a libopus -b:a 96k";

        /// <summary>Runs ffmpeg to the end. True if it was happy.</summary>
        public static bool Run(string arguments, int patience)
        {
            using (var p = Process.Start(new ProcessStartInfo
            {
                FileName = Ffmpeg.Path, Arguments = "-hide_banner -loglevel error -nostdin -y " + arguments,
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true,
            }))
            {
                var err = p.StandardError.ReadToEndAsync();
                if (!p.WaitForExit(patience)) { Ffmpeg.Kill(p); return false; }
                if (p.ExitCode != 0) UnityEngine.Debug.LogWarning("[Media] ffmpeg: " + err.Result);
                return p.ExitCode == 0;
            }
        }
    }
}
