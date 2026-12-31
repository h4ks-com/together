using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using VoltstroStudios.UnityWebBrowser.Communication;
using VoltstroStudios.UnityWebBrowser.Core;
using VoltstroStudios.UnityWebBrowser.Core.Engines;
using VoltstroStudios.UnityWebBrowser.Input;
using VoltstroStudios.UnityWebBrowser.Shared;
using VoltstroStudios.UnityWebBrowser.Shared.Events;
using VoltstroStudios.UnityWebBrowser.Shared.Popups;
using Debug = UnityEngine.Debug;

namespace Together.Phone
{
    /// <summary>
    /// A web page drawn into the game: the phone's screen, a house computer's monitor, a page on the TV. A Chromium
    /// browser built into the game draws it into a picture; clicks, scrolling and typing are passed to it from wherever
    /// that picture is on a screen in the world.
    ///
    /// It only ever shows the game's own pages: if the main page goes anywhere else it is sent back (popups are ignored,
    /// there is no debugging port), and every page carries rules that let it load things only from where it came from.
    /// </summary>
    public class WebScreen : BaseUwbClientManager
    {
        public string Home { get; private set; }
        public bool Ready { get; private set; }
        /// <summary>A text box on the page has the cursor: typing goes to the page (not to walking). Either the browser
        /// says so, or the page itself does (the phone's and computer's own pages report it through their bridge).</summary>
        public bool InputFocused => _browserFocus || _pageFocus;
        bool _browserFocus, _pageFocus;
        public string Kind { get; private set; }
        static readonly System.Collections.Generic.Dictionary<string, WebScreen> ByKind = new System.Collections.Generic.Dictionary<string, WebScreen>();

        public static void PageSaysTyping(string kind, bool on)
        {
            if (kind != null && ByKind.TryGetValue(kind, out var ws) && ws != null && ws._pageFocus != on)
            {
                ws._pageFocus = on;
                Debug.Log($"[Web] {kind}: the page says a text box is {(on ? "in use" : "no longer in use")}");
            }
        }
        public Vector2Int Size { get; private set; }
        public Texture2D Texture => browserClient != null ? browserClient.BrowserTexture : null;
        /// <summary>Page addresses this screen may show (prefixes); anything else is sent back home.</summary>
        public string[] Allowed = Array.Empty<string>();
        string _pending;

        public static WebScreen Create(string name, int width, int height, string home, params string[] allowed)
        {
            if (WebSafety.NoBrowser) return null;      // a copy of the game that draws nothing never starts a browser
            MacBrowser.Prepare();                      // on a Mac the browser's helpers must be signed before it can start (once)
            var go = new GameObject("Web screen: " + name);
            DontDestroyOnLoad(go);
            go.SetActive(false);                       // configure before Awake/Start run
            var ws = go.AddComponent<WebScreen>();
            ws.Home = home;
            ws.Kind = name;
            ByKind[name] = ws;
            ws.Allowed = allowed;
            ws.Size = new Vector2Int(width, height);
            ws._mode = MacBrowser.Mode;
            ws.Configure();
            go.SetActive(true);
            return ws;
        }

        void Configure()
        {
            MacBrowser.ReadyLinux();
            browserClient.engine = MacBrowser.EngineFor(Resources.Load<Engine>("Cef Engine Configuration"), _mode);
            var tcp = ScriptableObject.CreateInstance<TCPCommunicationLayer>();
            tcp.inPort = FreePort();
            tcp.outPort = FreePort();
            browserClient.communicationLayer = tcp;
            browserClient.cache = false;
            var cache = Path.Combine(Application.temporaryCachePath, "browser-" + Process.GetCurrentProcess().Id + "-" + gameObject.name.GetHashCode().ToString("x") + (_mode > 0 ? "-" + _mode : ""));
            Directory.CreateDirectory(cache);
            browserClient.CachePath = new FileInfo(cache);
            browserClient.backgroundColor = new Color32(0, 0, 0, 255);
            browserClient.popupAction = PopupAction.Ignore;
            browserClient.remoteDebugging = false;
            browserClient.webRtc = false;                         // no camera or microphone for pages
            // the browser's own process sandbox stays on, except on a Mac where the browser has been found not to come up
            // with it (see MacBrowser): these screens show nothing but the game's own pages
            browserClient.noSandbox = !MacBrowser.Sandboxed(_mode);
            browserClient.ignoreSslErrors = false;
            browserClient.jsMethodManager.jsMethodsEnable = false; // pages can't call into the game
            browserClient.localStorage = true;
            browserClient.engineStartupTimeout = Platform.IsMac || Platform.IsLinux ? 20000 : 30000;
            browserClient.initialUrl = Home;
            // the size is set before the browser starts (changing it later can upset the browser)
            var f = typeof(WebBrowserClient).GetField("resolution", BindingFlags.NonPublic | BindingFlags.Instance);
            f?.SetValue(browserClient, new VoltstroStudios.UnityWebBrowser.Shared.Resolution((uint)Size.x, (uint)Size.y));
        }

        /// <summary>The browser never came up (its program is missing, was stopped by the system, or never answered).</summary>
        public bool Failed { get; private set; }
        int _mode;
        static bool _told;

        bool EngineStopped(out int code)
        {
            code = 0;
            try
            {
                var f = typeof(WebBrowserClient).GetField("engineProcess", BindingFlags.NonPublic | BindingFlags.Instance);
                var ep = f?.GetValue(browserClient);
                if (ep == null) return false;
                bool exited = (bool)ep.GetType().GetProperty("HasExited").GetValue(ep);
                if (exited) code = (int)ep.GetType().GetProperty("ExitCode").GetValue(ep);
                return exited;
            }
            catch (Exception) { return false; }
        }

        /// <summary>Watches the browser come up. Up means: it answered, its first page loaded, and its program was still
        /// there a few seconds later (on a Mac it has been seen to answer and then die as it starts its helpers). If it
        /// doesn't, a Mac tries the next way of starting it, with a new browser in this same screen.</summary>
        System.Collections.IEnumerator WatchStart()
        {
            while (true)
            {
                float until = Time.realtimeSinceStartup + browserClient.engineStartupTimeout / 1000f + 3f;
                bool stopped = false; int code = 0;
                float loadedAt = -1f;
                bool up = false;
                while (Time.realtimeSinceStartup < until)
                {
                    if (browserClient.HasDisposed) break;
                    if (EngineStopped(out code)) { stopped = true; break; }
                    if (Ready && loadedAt < 0f) loadedAt = Time.realtimeSinceStartup;
                    if (loadedAt >= 0f && Time.realtimeSinceStartup - loadedAt > 5f) { up = !(MacBrowser.LadderTest && _mode == 0); break; }
                    yield return null;
                }
                if (up)
                {
                    Debug.Log($"[Web] {Kind}: the browser is up" + (!Platform.IsWindows ? " (" + MacBrowser.ModeNames[_mode] + ")" : ""));
                    MacBrowser.Worked(_mode);
                    yield break;
                }
                if (!stopped) stopped = EngineStopped(out code);
                Debug.LogError($"[Web] {Kind}: the browser did not come up ({(stopped ? "its program stopped, exit code " + code : browserClient.ReadySignalReceived ? "it answered but no page loaded" : "no answer from its program")})"
                    + (!Platform.IsWindows ? ", started " + MacBrowser.ModeNames[_mode] : ""));
                MacBrowser.Diagnose(Kind + ", started " + MacBrowser.ModeNames[_mode], stopped, code);
                int next = MacBrowser.Next(_mode);
                if (next < 0) break;
                // a new browser in this screen, started the next way
                Debug.LogWarning($"[Web] {Kind}: trying again, {MacBrowser.ModeNames[next]}");
                try { browserClient.Dispose(); } catch (Exception e) { Debug.LogWarning("[Web] " + e.Message); }
                yield return new WaitForSecondsRealtime(1f);
                Ready = false;
                _mode = next;
                browserClient = new WebBrowserClient();
                bool started = false;
                try
                {
                    Configure();
                    browserClient.Init();
                    Hook();
                    started = true;
                }
                catch (Exception e) { Debug.LogError($"[Web] {Kind}: the browser could not be started again: {e.Message}"); }
                if (!started) break;
            }
            Failed = true;
            if (!_told)
            {
                _told = true;
                string why = Platform.IsMac
                    ? (MacBrowser.Translocated ? "macOS is running a locked copy of the game. Move Together's folder out of Downloads and run the two lines in READ ME FIRST."
                                               : "Their browser doesn't start on this Mac. The reason is written in Player.log; READ ME FIRST says where that is.")
                    : "Their browser didn't start. The reason is written in Player.log.";
                UI.Toasts.Tell("home", "Phone and screens can't start", why, "web-failed", 20f);
            }
        }

        protected override void OnStart()
        {
            Hook();
            StartCoroutine(WatchStart());
        }

        void Hook()
        {
            browserClient.OnLoadFinish += url =>
            {
                Ready = true;
                if (_pending != null) { var p = _pending; _pending = null; Load(p); }
            };
            browserClient.OnUrlChanged += url => { if (!IsAllowed(url)) { Debug.LogWarning("[Web] a page tried to go outside the game (" + Short(url) + "); sent back"); Load(Home); } };
            browserClient.OnInputFocus += focused => { _browserFocus = focused; Debug.Log($"[Web] {Kind}: the browser says a text box is {(focused ? "in use" : "no longer in use")}"); };
        }

        static string Short(string u) => u == null ? "" : u.Length > 80 ? u.Substring(0, 80) : u;

        bool IsAllowed(string url)
        {
            if (string.IsNullOrEmpty(url) || url == "about:blank") return true;
            foreach (var a in Allowed) if (url.StartsWith(a, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public void Load(string url)
        {
            if (!IsAllowed(url)) return;
            if (!Ready || browserClient == null || !browserClient.ReadySignalReceived) { _pending = url; return; }
            try { browserClient.LoadUrl(url); } catch (Exception e) { Debug.LogWarning("[Web] " + e.Message); _pending = url; }
        }

        public void Js(string js)
        {
            if (!Ready) return;
            try { browserClient.ExecuteJs(js); } catch (Exception) { }
        }

        // ------------------------------------------------------------------ input, from a point on the picture (0..1, top-left origin)

        bool Live => Ready && browserClient != null && browserClient.ReadySignalReceived && browserClient.IsConnected;
        Vector2 Px(Vector2 uv) => new Vector2(Mathf.Clamp01(uv.x) * Size.x, Mathf.Clamp01(uv.y) * Size.y);

        public void PointerMove(Vector2 uv) { if (Live) try { browserClient.SendMouseMove(Px(uv)); } catch (Exception) { } }

        public void PointerButton(Vector2 uv, bool down, bool right = false)
        {
            if (!Live) return;
            try { browserClient.SendMouseClick(Px(uv), 1, right ? MouseClickType.Right : MouseClickType.Left, down ? MouseEventType.Down : MouseEventType.Up); }
            catch (Exception) { }
        }

        public void Scroll(Vector2 uv, float amount)
        {
            if (!Live || Mathf.Abs(amount) < 0.01f) return;
            // about 100 pixels a notch, like a browser (the wheel reports 120 a notch on some systems, 1 on others)
            int notches = Mathf.Max(1, Mathf.RoundToInt(Mathf.Abs(amount) >= 60f ? Mathf.Abs(amount) / 120f : Mathf.Abs(amount)));
            try { browserClient.SendMouseScroll(Px(uv), (int)Mathf.Sign(amount) * notches * 100); } catch (Exception) { }
        }

        // keyboard: what was pressed and typed this frame goes to the page
        string _typed = "";
        bool _listening;

        public void Listen(bool on)
        {
            if (on == _listening) return;
            var kb = on ? Keyboard.current : _heard;
            if (on && kb == null) return;
            _listening = on;
            if (on) { _heard = kb; kb.onTextInput += OnChar; } else { if (kb != null) kb.onTextInput -= OnChar; _heard = null; }
            _typed = "";
            LetGo(on);
        }
        Keyboard _heard;
        // The browser adds up which of Shift, Ctrl and Alt are down from what it is told, and takes no letters while it thinks Ctrl or Alt is. So every key it was
        // told of is let go of again: when it comes up, and also when that was never seen here (I switched to another program, or put the phone away, with it down).
        readonly System.Collections.Generic.HashSet<Key> _held = new System.Collections.Generic.HashSet<Key>();
        static readonly Key[] Shifts = { Key.LeftShift, Key.RightShift, Key.LeftCtrl, Key.RightCtrl, Key.LeftAlt, Key.RightAlt };
        void LetGo(bool shifts)
        {
            var up = new System.Collections.Generic.List<WindowsKey>(); foreach (var k in _held) Add(up, k); if (shifts) foreach (var k in Shifts) if (!_held.Contains(k)) Add(up, k);
            _held.Clear(); if (up.Count == 0 || !Live) return; try { browserClient.SendKeyboardControls(Array.Empty<WindowsKey>(), up.ToArray(), Array.Empty<char>()); } catch (Exception) { }
        }
        static void Add(System.Collections.Generic.List<WindowsKey> to, Key k) { try { to.Add(k.UnityKeyToWindowKey()); } catch (Exception) { } }      // (a key the browser has no code for)
        /// <summary>Keys the page is never told of: Alt and the Windows key are for changing programs, and what AltGr types comes as the letter itself; the locks
        /// are in the letters already.</summary>
        public static bool ToPage(Key k, bool altGr) => !(k is Key.LeftAlt or Key.RightAlt or Key.LeftMeta or Key.RightMeta or Key.CapsLock or Key.NumLock or Key.ScrollLock) && !(altGr && k is Key.LeftCtrl or Key.RightCtrl && altGr);

        void OnChar(char c) => _typed += c;

        static readonly System.Collections.Generic.List<WindowsKey> Down = new System.Collections.Generic.List<WindowsKey>(), Up = new System.Collections.Generic.List<WindowsKey>();

        public void PumpKeys()
        {
            if (!Live || !_listening) return;
            var kb = Keyboard.current;
            if (kb == null) return;
            Down.Clear(); Up.Clear();
            if (!Application.isFocused) { if (_held.Count > 0) LetGo(true); _typed = ""; return; }
            bool altGr = kb.rightAltKey.isPressed; if (altGr && (_held.Contains(Key.LeftCtrl) || _held.Contains(Key.RightCtrl))) LetGo(true);
            foreach (KeyControl k in kb.allKeys)
            {
                if (k == null) continue;      // the keyboard's list has empty slots
                if (k.wasPressedThisFrame && ToPage(k.keyCode, altGr)) { Add(Down, k.keyCode); _held.Add(k.keyCode); }
                else if (!k.isPressed && _held.Remove(k.keyCode)) Add(Up, k.keyCode);
            }
            string chars = _typed;
            _typed = "";
            if (Down.Count == 0 && Up.Count == 0 && chars.Length == 0) return;
            try { browserClient.SendKeyboardControls(Down.ToArray(), Up.ToArray(), chars.ToCharArray()); } catch (Exception) { }
        }

        protected override void OnDestroyed() => Listen(false);

        static int FreePort()
        {
            var l = new TcpListener(IPAddress.Loopback, 0);
            l.Start();
            int p = ((IPEndPoint)l.LocalEndpoint).Port;
            l.Stop();
            return p;
        }
    }
}
