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
            var go = new GameObject("Web screen: " + name);
            DontDestroyOnLoad(go);
            go.SetActive(false);                       // configure before Awake/Start run
            var ws = go.AddComponent<WebScreen>();
            ws.Home = home;
            ws.Kind = name;
            ByKind[name] = ws;
            ws.Allowed = allowed;
            ws.Size = new Vector2Int(width, height);
            ws.Configure();
            go.SetActive(true);
            return ws;
        }

        void Configure()
        {
            browserClient.engine = Resources.Load<Engine>("Cef Engine Configuration");
            var tcp = ScriptableObject.CreateInstance<TCPCommunicationLayer>();
            tcp.inPort = FreePort();
            tcp.outPort = FreePort();
            browserClient.communicationLayer = tcp;
            browserClient.cache = false;
            var cache = Path.Combine(Application.temporaryCachePath, "browser-" + Process.GetCurrentProcess().Id + "-" + gameObject.name.GetHashCode().ToString("x"));
            Directory.CreateDirectory(cache);
            browserClient.CachePath = new FileInfo(cache);
            browserClient.backgroundColor = new Color32(0, 0, 0, 255);
            browserClient.popupAction = PopupAction.Ignore;
            browserClient.remoteDebugging = false;
            browserClient.webRtc = false;                         // no camera or microphone for pages
            browserClient.noSandbox = false;                      // the browser's own process sandbox stays on
            browserClient.ignoreSslErrors = false;
            browserClient.jsMethodManager.jsMethodsEnable = false; // pages can't call into the game
            browserClient.localStorage = true;
            browserClient.engineStartupTimeout = 30000;
            browserClient.initialUrl = Home;
            // the size is set before the browser starts (changing it later can upset the browser)
            var f = typeof(WebBrowserClient).GetField("resolution", BindingFlags.NonPublic | BindingFlags.Instance);
            f?.SetValue(browserClient, new VoltstroStudios.UnityWebBrowser.Shared.Resolution((uint)Size.x, (uint)Size.y));
        }

        protected override void OnStart()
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
            var kb = Keyboard.current;
            if (kb == null || on == _listening) return;
            _listening = on;
            if (on) kb.onTextInput += OnChar; else kb.onTextInput -= OnChar;
            _typed = "";
        }

        void OnChar(char c) => _typed += c;

        static readonly System.Collections.Generic.List<WindowsKey> Down = new System.Collections.Generic.List<WindowsKey>(), Up = new System.Collections.Generic.List<WindowsKey>();

        public void PumpKeys()
        {
            if (!Live || !_listening) return;
            var kb = Keyboard.current;
            if (kb == null) return;
            Down.Clear(); Up.Clear();
            foreach (KeyControl k in kb.allKeys)
            {
                if (k == null) continue;      // the keyboard's list has empty slots
                try
                {
                    if (k.wasPressedThisFrame) Down.Add(k.keyCode.UnityKeyToWindowKey());
                    else if (k.wasReleasedThisFrame) Up.Add(k.keyCode.UnityKeyToWindowKey());
                }
                catch (Exception) { }      // a key the browser has no code for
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
