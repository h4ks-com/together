using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Together.Phone
{
    /// <summary>
    /// The lock on the game's web browser. In-game sites run code written by whoever hosts (or mods) a game, so the
    /// browser program that draws them may only ever talk to this computer itself: a Windows Firewall rule blocks it from
    /// every other address, on every network, in and out. Pages can't reach the home network or the internet, whatever
    /// they try (including ways the page's own rules don't cover, like WebRTC).
    ///
    /// Without the lock, nothing that runs site code is used: the phone's Browser, the house computers, web pages on the
    /// TV and the party games. The phone itself (texts, calls, photos), whose screens are the game's own pages, still
    /// works. The lock is only checked at start (no prompt); it's added when the player asks, with one Windows prompt.
    /// </summary>
    public static class WebSafety
    {
        public enum State { Checking, Safe, Missing, FirewallOff, NotWindows, Failed }

        public static State Now { get; private set; } = State.Checking;
        public static bool Safe => Now == State.Safe;

        /// <summary>This copy of the game draws nothing (the AI's game, background tests): it never runs a browser, so
        /// its sites server can serve its own tools and checks without the lock.</summary>
        public static bool NoBrowser => Net.NetGame.Headless || _noGraphics;

        // read once on the main thread as the game starts (Unity can't be asked from the servers' threads)
        static bool _noGraphics;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ReadGraphics() => _noGraphics = SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null;
        public static event Action Changed;

        /// <summary>A sentence for the player about where things stand.</summary>
        public static string Why
        {
            get
            {
                switch (Now)
                {
                    case State.Safe: return "The web is locked to this computer.";
                    case State.Checking: return "Checking the web safety lock…";
                    case State.FirewallOff: return "Windows Firewall is turned off, so the web safety lock can't work. Turn the firewall on to use the house's apps.";
                    case State.NotWindows: return "The web safety lock only works on Windows so far, so the house's apps are off on this computer.";
                    case State.Failed: return "The web safety lock wasn't added (the Windows prompt was declined or failed).";
                    default: return "The house's apps need the web safety lock: a Windows Firewall rule that keeps the game's browser from reaching anything but this computer.";
                }
            }
        }

        /// <summary>The program that draws web pages (the only one the rule is about).</summary>
        public static string EnginePath => Path.GetFullPath(Path.Combine(Application.dataPath, "UWB", "UnityWebBrowser.Engine.Cef.exe"));

        // one rule name per copy of the game (another copy elsewhere has its own browser program)
        static string RuleName
        {
            get
            {
                uint h = 2166136261;
                foreach (char c in EnginePath.ToLowerInvariant()) { h ^= c; h *= 16777619; }
                return "Together game browser: this computer only (" + h.ToString("x8") + ")";
            }
        }

        // every address except this computer's own (127.x and ::1)
        const string Others = "'0.0.0.0-126.255.255.255','128.0.0.0-255.255.255.255','::2-ffff:ffff:ffff:ffff:ffff:ffff:ffff:ffff'";

        static bool _checking;

        /// <summary>Looks (no prompt) whether the rule is there and Windows Firewall is on. Called at start.</summary>
        public static void Check()
        {
            if (Application.platform != RuntimePlatform.WindowsPlayer) { Set(State.NotWindows); return; }
            if (_checking) return;
            _checking = true;
            string path = EnginePath, name = RuleName;
            Task.Run(() =>
            {
                try
                {
                    string ps =
                        "$ErrorActionPreference='SilentlyContinue';" +
                        "if ((Get-NetFirewallProfile | Where-Object { $_.Enabled -ne $true -and $_.Enabled -ne 'True' }).Count -gt 0) { 'firewall-off'; exit };" +
                        $"$p='{Esc(path)}';" +
                        $"$r=@(Get-NetFirewallRule -DisplayName '{Esc(name)}' | Where-Object {{ ($_.Enabled -eq 'True' -or $_.Enabled -eq $true) -and $_.Action -eq 'Block' }});" +
                        "$dirs=@($r | Where-Object { @($_ | Get-NetFirewallApplicationFilter | Where-Object { $_.Program -eq $p }).Count -gt 0 } | ForEach-Object { [string]$_.Direction });" +
                        "if ($dirs -contains 'Outbound' -and $dirs -contains 'Inbound') { 'safe' } else { 'missing' }";
                    string o = Run("powershell.exe", "-NoProfile -NonInteractive -EncodedCommand " + Encode(ps), false, 30000).Trim();
                    var s = o.Contains("safe") ? State.Safe : o.Contains("firewall-off") ? State.FirewallOff : State.Missing;
                    MainThread.Run(() => { _checking = false; Set(s); Debug.Log("[Web] safety lock: " + s); return 0; });
                }
                catch (Exception e)
                {
                    MainThread.Run(() => { _checking = false; Set(State.Missing); Debug.LogWarning("[Web] couldn't check the safety lock: " + e.Message); return 0; });
                }
            });
        }

        static bool _asking;

        /// <summary>Adds the rule (Windows asks the player to allow it), then checks again.</summary>
        public static void Add()
        {
            if (Application.platform != RuntimePlatform.WindowsPlayer) { Set(State.NotWindows); return; }
            if (_asking) return;
            _asking = true;
            string path = EnginePath, name = RuleName;
            Task.Run(() =>
            {
                bool ran = false;
                try
                {
                    string ps =
                        $"Get-NetFirewallRule -DisplayName '{Esc(name)}' -ErrorAction SilentlyContinue | Remove-NetFirewallRule;" +
                        $"New-NetFirewallRule -DisplayName '{Esc(name)}' -Description 'Keeps the Together game''s web browser to this computer only. In-game sites cannot reach your network or the internet.' -Direction Outbound -Action Block -Program '{Esc(path)}' -RemoteAddress {Others} -Profile Any | Out-Null;" +
                        $"New-NetFirewallRule -DisplayName '{Esc(name)}' -Description 'Keeps the Together game''s web browser to this computer only.' -Direction Inbound -Action Block -Program '{Esc(path)}' -RemoteAddress {Others} -Profile Any | Out-Null";
                    Run("powershell.exe", "-NoProfile -NonInteractive -EncodedCommand " + Encode(ps), true, 120000);
                    ran = true;
                }
                catch (Exception e) { Debug.LogWarning("[Web] the safety lock wasn't added: " + e.Message); }
                MainThread.Run(() => { _asking = false; if (!ran) Set(State.Failed); else Check(); return 0; });
            });
        }

        static void Set(State s)
        {
            if (Now == s) return;
            Now = s;
            try { Changed?.Invoke(); } catch (Exception e) { Debug.LogException(e); }
        }

        static string Esc(string s) => s.Replace("'", "''");
        static string Encode(string ps) => Convert.ToBase64String(Encoding.Unicode.GetBytes(ps));

        static string Run(string exe, string args, bool admin, int timeoutMs)
        {
            var psi = new ProcessStartInfo(exe, args) { CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden };
            if (admin) { psi.UseShellExecute = true; psi.Verb = "runas"; }      // Windows asks the player
            else { psi.UseShellExecute = false; psi.RedirectStandardOutput = true; }
            using (var p = Process.Start(psi))
            {
                string o = admin ? "" : p.StandardOutput.ReadToEnd();
                p.WaitForExit(timeoutMs);
                return o;
            }
        }
    }
}
