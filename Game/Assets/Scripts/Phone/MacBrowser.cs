using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Together.Phone
{
    /// <summary>
    /// On a Mac, the browser that draws the phone, the computers and the TV pages is a small program inside
    /// Together.app with four helper programs of its own. macOS (and the browser itself, which checks who its helpers
    /// are) only lets them work together when each one is signed as the bundle it is; as shipped they carry only the
    /// signature the compiler's linker gave them, which doesn't cover their Info.plist, and the browser then dies as it
    /// starts and every screen stays black.
    ///
    /// So before the first browser is started the game puts that right itself, once: takes the "downloaded from the
    /// internet" mark off, makes sure the programs can be run, and signs the helpers, the browser's framework and the
    /// browser for this Mac (inside out). Everything it finds and does is written to the log, and if a browser still
    /// doesn't come up the whole picture is written out so the cause can be read from Player.log.
    /// </summary>
    public static class MacBrowser
    {
        static bool _done;
        static string _summary = "";
        /// <summary>One line on what was found, for the on-screen note if the browser doesn't start.</summary>
        public static string Summary => _summary;
        /// <summary>The copy of the game is in the read-only place macOS runs downloads from until they are moved.</summary>
        public static bool Translocated { get; private set; }

        // ------------------------------------------------------------------ ways of starting it
        //
        // If the browser doesn't come up as it is, a screen tries the next way down this list by itself, and the way
        // that worked is remembered for every later start. The later ways give up the wall the browser keeps between
        // its own parts, so they are only ever used for screens that show the game's own pages and nothing else.

        public static readonly string[] ModeNames =
        {
            "as it is",
            "without the browser's sandbox",
            "without the sandbox, drawing inside the browser's main program (no separate graphics helper)",
            "without the sandbox, everything in one program (no helpers at all)",
        };
        static readonly string[] ModeFlags = { "", "", "-disable-gpu -disable-gpu-compositing -in-process-gpu", "-single-process" };
        /// <summary>Where the list is gone down: a Mac, and Linux (some keep programs from making sandboxes of their own).</summary>
        static bool Ladder => Application.platform == RuntimePlatform.OSXPlayer || Application.platform == RuntimePlatform.LinuxPlayer;
        static string Which => Application.platform == RuntimePlatform.LinuxPlayer ? "Linux" : "Mac";
        static int _mode = -1;
        /// <summary>Test (-tg-web-laddertest, any computer): the first way is taken as failed, so the next is tried.</summary>
        public static readonly bool LadderTest = Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-web-laddertest") >= 0;
        static string ModeFile => Path.Combine(Application.persistentDataPath, "mac-browser-mode.txt");

        /// <summary>The way the browser is started on this Mac (0 anywhere else).</summary>
        public static int Mode
        {
            get
            {
                if (_mode >= 0) return _mode;
                _mode = 0;
                if (!Ladder) return 0;
                try
                {
                    var args = Environment.GetCommandLineArgs();
                    int i = Array.IndexOf(args, "-tg-web-mode");
                    if (i >= 0 && i + 1 < args.Length && int.TryParse(args[i + 1], out int forced)) _mode = Mathf.Clamp(forced, 0, ModeNames.Length - 1);
                    else if (File.Exists(ModeFile) && int.TryParse(File.ReadAllText(ModeFile).Trim(), out int saved)) _mode = Mathf.Clamp(saved, 0, ModeNames.Length - 1);
                }
                catch (Exception) { }
                if (_mode > 0) Debug.Log("[Web] " + Which + ": the browser is started " + ModeNames[_mode] + " (the way that worked before)");
                return _mode;
            }
        }

        /// <summary>A screen's browser did not come up in this way: the next one to try, or -1 when there are no more.</summary>
        public static int Next(int failed)
        {
            if ((!Ladder && !LadderTest) || failed + 1 >= ModeNames.Length) return -1;
            if (_mode < failed + 1) _mode = failed + 1;
            return failed + 1;
        }

        /// <summary>A screen's browser came up and stayed up in this way: remembered for the next start.</summary>
        public static void Worked(int mode)
        {
            if (!Ladder) return;
            _mode = mode;
            Debug.Log("[Web] " + Which + ": the browser works " + ModeNames[mode]);
            try { File.WriteAllText(ModeFile, mode.ToString()); } catch (Exception) { }
        }

        /// <summary>Whether this way keeps the browser's sandbox (a page from outside the game may only be shown if so).</summary>
        public static bool Sandboxed(int mode) => mode == 0;

        /// <summary>The engine to hand the browser for this way: the real one, or the real one behind a script that adds switches.</summary>
        public static VoltstroStudios.UnityWebBrowser.Core.Engines.Engine EngineFor(VoltstroStudios.UnityWebBrowser.Core.Engines.Engine real, int mode)
        {
            if (!Ladder || mode <= 0 || mode >= ModeFlags.Length || ModeFlags[mode].Length == 0 || real == null) return real;
            try
            {
                string main = Application.platform == RuntimePlatform.LinuxPlayer ? LinuxEngine : Path.Combine(EngineApp, "Contents", "MacOS", "UnityWebBrowser.Engine.Cef");
                string script = Path.Combine(Application.persistentDataPath, "browser-start-" + mode + ".sh");
                File.WriteAllText(script, "#!/bin/sh\nexec \"" + main.Replace("\"", "\\\"") + "\" \"$@\" " + ModeFlags[mode] + "\n");
                Sh("/bin/chmod", "755 " + Q(script), out _);
                var w = ScriptableObject.CreateInstance<WrappedEngine>();
                w.real = real;
                w.script = script;
                return w;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Web] Mac: couldn't set up the start script: " + e.Message);
                return real;
            }
        }

        static string LinuxEngine => Path.Combine(Application.dataPath, "UWB", "UnityWebBrowser.Engine.Cef");
        static bool _linuxDone;
        /// <summary>Linux: its programs may have lost the mark that lets them be run, on the way here. Before the first browser.</summary>
        public static void ReadyLinux()
        {
            if (_linuxDone || Application.platform != RuntimePlatform.LinuxPlayer) return; _linuxDone = true;
            foreach (var f in new[] { LinuxEngine, Path.Combine(Application.dataPath, "UWB", "chrome-sandbox") }) if (File.Exists(f)) Platform.Runnable(f);
        }
        static string EngineApp => Path.Combine(Application.dataPath, "Frameworks", "UnityWebBrowser.Engine.Cef.app");

        public static void Prepare()
        {
            if (_done) return;
            _done = true;
            if (Application.platform != RuntimePlatform.OSXPlayer) return;
            try { Run(); }
            catch (Exception e) { Debug.LogWarning("[Web] Mac: getting the browser ready failed: " + e); _summary = e.Message; }
        }

        static void Run()
        {
            string engine = EngineApp;
            string app = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            Translocated = app.Contains("/AppTranslocation/");
            Debug.Log($"[Web] Mac: {SystemInfo.operatingSystem}, {SystemInfo.processorType}; the game is at {app}" + (Translocated ? " (a read-only copy macOS made: the app was opened straight from the download)" : ""));
            if (!Directory.Exists(engine)) { _summary = "the browser is missing from the app"; Debug.LogError("[Web] Mac: no browser at " + engine); return; }

            var parts = Parts(engine);
            string main = Path.Combine(engine, "Contents", "MacOS", "UnityWebBrowser.Engine.Cef");
            string stamp = Path.Combine(Application.persistentDataPath, "mac-browser-ready.txt");
            string id = app + "|" + (File.Exists(main) ? File.GetLastWriteTimeUtc(main).Ticks + "|" + new FileInfo(main).Length : "none");
            if (File.Exists(stamp) && File.ReadAllText(stamp) == id) { _summary = "made ready on an earlier start"; Debug.Log("[Web] Mac: the browser was made ready on an earlier start"); return; }

            // 1. the "from the internet" mark (best effort: it is gone already if the READ ME's line was run)
            Sh("/usr/bin/xattr", $"-dr com.apple.quarantine {Q(app)}", out _);

            // 2. every program in it may be run
            var programs = new List<string>();
            foreach (var p in parts)
            {
                var dir = Path.Combine(p, "Contents", "MacOS");
                if (Directory.Exists(dir)) programs.AddRange(Directory.GetFiles(dir));
            }
            programs.Add(Path.Combine(engine, "Contents", "Frameworks", "Chromium Embedded Framework.framework", "Chromium Embedded Framework"));
            var args = new StringBuilder("755");
            foreach (var p in programs) if (File.Exists(p)) args.Append(' ').Append(Q(p));
            int c = Sh("/bin/chmod", args.ToString(), out string chmodSaid);
            if (c != 0) Debug.LogWarning("[Web] Mac: couldn't mark the browser's programs as runnable: " + chmodSaid);

            // 3. signatures: each part must be signed as a bundle (its Info.plist bound in), not just by the linker
            bool allGood = true;
            foreach (var p in parts) if (!SignedWhole(p, out _)) { allGood = false; break; }
            if (allGood) Debug.Log("[Web] Mac: the browser and its helpers are already signed whole");
            else
            {
                Debug.Log("[Web] Mac: the browser's helpers aren't signed as whole programs; signing them for this Mac");
                bool ok = true;
                foreach (var p in parts)      // inside out: helpers and the framework first, the browser last
                {
                    int code = Sh("/usr/bin/codesign", $"--force --sign - {Q(p)}", out string said);
                    if (code != 0) { ok = false; Debug.LogWarning($"[Web] Mac: signing {Path.GetFileName(p)} failed ({code}): {said}"); }
                }
                allGood = ok;
                foreach (var p in parts)
                {
                    bool good = SignedWhole(p, out string why);
                    Debug.Log($"[Web] Mac: {Path.GetFileName(p)}: {(good ? "signed whole" : "NOT right: " + why)}");
                    allGood &= good;
                }
            }
            _summary = allGood ? "signed and ready" : Translocated ? "macOS is running a locked copy of the app" : "its helpers couldn't be signed";
            if (allGood) { try { File.WriteAllText(stamp, id); } catch (Exception) { } }
            else Debug.LogWarning("[Web] Mac: the browser may not start. In Terminal, in the game's folder:  xattr -cr Together.app  then  codesign --force --deep -s - Together.app");
        }

        /// <summary>The browser's parts, innermost first: the four helpers, the Chromium framework, then the browser.</summary>
        static List<string> Parts(string engine)
        {
            var list = new List<string>();
            var fw = Path.Combine(engine, "Contents", "Frameworks");
            if (Directory.Exists(fw))
            {
                foreach (var d in Directory.GetDirectories(fw, "*.app")) list.Add(d);
                foreach (var d in Directory.GetDirectories(fw, "*.framework")) list.Add(d);
            }
            list.Add(engine);
            return list;
        }

        /// <summary>Signed as a bundle and unchanged since: the signature checks out, isn't the linker's own, and covers the Info.plist.</summary>
        static bool SignedWhole(string bundle, out string why)
        {
            int v = Sh("/usr/bin/codesign", $"--verify --strict {Q(bundle)}", out string verify);
            if (v != 0) { why = verify; return false; }
            Sh("/usr/bin/codesign", $"-dv {Q(bundle)}", out string info);
            if (info.Contains("linker-signed")) { why = "signed only by the linker"; return false; }
            if (info.Contains("Info.plist=not bound")) { why = "its Info.plist isn't part of the signature"; return false; }
            why = "";
            return true;
        }

        /// <summary>Everything worth knowing when a browser didn't come up, into the log.</summary>
        public static void Diagnose(string which, bool exited, int exitCode)
        {
            if (Application.platform != RuntimePlatform.OSXPlayer) return;
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine($"[Web] Mac: the browser for {which} did not come up ({(exited ? "its program stopped, exit code " + exitCode : "its program is running but never answered")}). What is there:");
                sb.AppendLine("   " + SystemInfo.operatingSystem + ", " + SystemInfo.processorType + "; " + _summary);
                string engine = EngineApp;
                foreach (var p in Parts(engine))
                {
                    Sh("/usr/bin/codesign", $"--verify --strict {Q(p)}", out string verify);
                    Sh("/usr/bin/codesign", $"-dv {Q(p)}", out string info);
                    sb.AppendLine($"   {Path.GetFileName(p)}: verify [{OneLine(verify)}] details [{OneLine(info)}]");
                }
                Sh("/usr/bin/xattr", $"-l {Q(engine)}", out string marks);
                sb.AppendLine("   marks on the browser: [" + OneLine(marks) + "]");
                Sh("/bin/ls", $"-la {Q(Path.Combine(engine, "Contents", "MacOS"))}", out string ls);
                sb.AppendLine("   its program: [" + OneLine(ls) + "]");
                // the newest crash report of the browser or a helper, if macOS wrote one
                var reports = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal), "Library", "Logs", "DiagnosticReports");
                if (Directory.Exists(reports))
                {
                    string newest = null; DateTime at = DateTime.MinValue;
                    foreach (var f in Directory.GetFiles(reports, "UnityWebBrowser*"))
                    {
                        var t = File.GetLastWriteTimeUtc(f);
                        if (t > at) { at = t; newest = f; }
                    }
                    if (newest != null && (DateTime.UtcNow - at).TotalMinutes < 30)
                    {
                        var text = File.ReadAllText(newest);
                        sb.AppendLine("   macOS's report of it stopping (" + Path.GetFileName(newest) + "): " + OneLine(text.Length > 2500 ? text.Substring(0, 2500) : text));
                    }
                    else sb.AppendLine("   macOS wrote no report of it stopping in the last half hour");
                }
                Debug.LogWarning(sb.ToString());
            }
            catch (Exception e) { Debug.LogWarning("[Web] Mac: couldn't write the diagnosis: " + e.Message); }
        }

        static string OneLine(string s) => string.IsNullOrEmpty(s) ? "" : s.Trim().Replace("\r", "").Replace("\n", " | ");
        static string Q(string path) => "\"" + path.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

        static int Sh(string program, string arguments, out string said)
        {
            said = "";
            try
            {
                using (var p = Process.Start(new ProcessStartInfo
                {
                    FileName = program,
                    Arguments = arguments,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                }))
                {
                    string err = "";
                    p.ErrorDataReceived += (_, e) => { if (e.Data != null) err += e.Data + "\n"; };
                    p.BeginErrorReadLine();
                    string o = p.StandardOutput.ReadToEnd();
                    if (!p.WaitForExit(120000)) { try { p.Kill(); } catch (Exception) { } said = "took too long"; return -1; }
                    p.WaitForExit();
                    said = (o + err).Trim();
                    return p.ExitCode;
                }
            }
            catch (Exception e)
            {
                said = e.Message;
                return -2;
            }
        }
    }
}
