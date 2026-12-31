using Together.Media;
using Together.Net;
using Together.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Together.Phone
{
    /// <summary>
    /// The in-game web on the house's big screens.
    ///  - The TV: the host can put a page of an in-game site on it (a party game, a video page); every game opens that
    ///    same page itself, so everyone sees it, and the party games use their phones as controllers.
    ///  - The house computers: look at a computer or monitor and press Use to sit at it; its screen becomes a web
    ///    browser and the mouse a pointer on it (right button or Alt to look around; Use again, or walking off, to stop).
    /// </summary>
    public class WebDisplays : MonoBehaviour
    {
        static WebDisplays _i;
        /// <summary>I am at a computer: the mouse and its wheel are the computer's.</summary>
        public static bool UsingComputer => _i != null && _i._pcScreen != null;
        NetGame _net;
        WebScreen _tv, _pc;
        string _tvPath;
        Material _pcMat;
        ScreenMirror _pcScreen;
        Vector3 _pcAt;
        bool _pressed;
        Vector2 _last;
        FirstPersonController _me;

        public static void Begin(NetGame net)
        {
            if (_i != null || NetGame.Headless) return;
            var go = new GameObject("Web displays");
            DontDestroyOnLoad(go);
            _i = go.AddComponent<WebDisplays>();
            _i._net = net;
            net.TvWebChanged += _i.OnTvWeb;
            WebSafety.Changed += () => { if (_i != null && _i._tvPath != null) _i.OnTvWeb(_i._tvPath); };      // the lock just went on
        }

        void Awake() => _me = FindFirstObjectByType<FirstPersonController>();

        // ------------------------------------------------------------------ the TV

        void OnTvWeb(string path)
        {
            _tvPath = path;
            var hub = PhoneHub.Instance;
            var tv = TvScreen.Main;
            if (path == null)
            {
                if (_tv != null) _tv.Load("about:blank");
                tv?.ShowTexture(null, false);
                return;
            }
            if (hub == null) return;
            // the address comes from the host: only a plain path on the in-game sites ("/party/tv.html"), nothing that
            // could turn it into another address ("@somewhere", "//somewhere", backslashes)
            if (!SafeSitePath(path)) { Debug.LogWarning("[Web] the TV was sent an address that isn't an in-game page; ignored"); return; }
            if (!WebSafety.Safe)
            {
                Debug.Log("[Web] a web page for the TV wasn't shown: the web safety lock is off");
                NetGame.Instance?.Notice("The host put a web page on the TV, but it can't show here: " + WebSafety.Why + " The App Store on the phone can add it.");
                return;
            }
            // the TV shows the game's own frame page, which holds the site in a boxed-in frame
            string url = $"http://127.0.0.1:{hub.OsPort}/os/tvframe.html?p={System.Uri.EscapeDataString(path)}";
            if (_tv == null) _tv = WebScreen.Create("tv", 1280, 720, url, $"http://127.0.0.1:{hub.OsPort}/os/");
            else _tv.Load(url);
            _tvShown = false;
        }

        bool _tvShown;

        /// <summary>A path on the in-game sites and nothing else: starts with one slash, plain characters only.</summary>
        public static bool SafeSitePath(string p) =>
            !string.IsNullOrEmpty(p) && p.Length < 600 && p[0] == '/' && (p.Length == 1 || p[1] != '/') && !p.Contains("\\") && !p.Contains("@")
            && !p.Contains("..") && System.Text.RegularExpressions.Regex.IsMatch(p, @"^[A-Za-z0-9/_\-.~%?=&+#,]*$");

        void Update()
        {
            using var tookHere = Hitches.Took("phone");
            if (_tvPath != null && _tv != null && _tv.Texture != null && !_tvShown && TvScreen.Main != null)
            {
                TvScreen.Main.ShowTexture(_tv.Texture, true);
                _tvShown = true;
            }
            PcUpdate();
        }

        // ------------------------------------------------------------------ the house computers

        static bool IsComputer(ScreenMirror m)
        {
            var p = m != null ? m.GetComponentInParent<Together.Build.Placed>() : null;
            string n = ((p != null ? p.catalogueId : null) ?? m.name).ToLowerInvariant();
            return n.Contains("pc") || n.Contains("monitor") || n.Contains("laptop") || n.Contains("computer") || n.Contains("desk_setup") || n.Contains("imac") || n.Contains("display");
        }

        void PcUpdate()
        {
            var cam = Camera.main;
            if (cam == null || _me == null) return;
            bool using_ = _pcScreen != null;
            if (!using_)
            {
                if (!Controls.Down("use") || (PhoneDevice.Local != null && PhoneDevice.Local.Up)) return;
                if (!_me.LookingAt(out var hit, 2.2f)) return;      // (as far from ME as that, wherever the camera is)
                var m = hit.collider.GetComponentInParent<ScreenMirror>();
                if (m == null || !IsComputer(m)) return;
                Open(m);
                return;
            }
            // stop: Use again, walking away, or the phone coming up
            if (Controls.Down("use") || Vector3.Distance(_me.transform.position, _pcAt) > 2.6f || (PhoneDevice.Local != null && PhoneDevice.Local.Up)) { Close(); return; }
            if (_pc.Texture != null && _pcMat.GetTexture("_BaseMap") != _pc.Texture)
            {
                _pcMat.SetTexture("_BaseMap", _pc.Texture);
                _pcMat.SetTextureScale("_BaseMap", new Vector2(1, -1));
                _pcMat.SetTextureOffset("_BaseMap", new Vector2(0, 1));
            }
            // the mouse on the screen
            var mouse = Mouse.current;
            if (mouse == null || FirstPersonController.PointerTurning) return;
            var ray = cam.ScreenPointToRay(mouse.position.ReadValue());
            var plane = new Plane(_pcScreen.transform.forward, _pcScreen.Centre);
            if (!plane.Raycast(ray, out float dist) || !_pcScreen.PictureUv(ray.GetPoint(dist), out var uv)) return;
            if ((uv - _last).sqrMagnitude > 1e-7f) { _pc.PointerMove(uv); _last = uv; }
            if (mouse.leftButton.wasPressedThisFrame) { _pc.PointerButton(uv, true); _pressed = true; }
            if (_pressed && mouse.leftButton.wasReleasedThisFrame) { _pc.PointerButton(uv, false); _pressed = false; }
            float wheel = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(wheel) > 0.01f) _pc.Scroll(uv, wheel);
            bool typing = _pc.InputFocused;
            PhoneHub.KeyboardTaken = typing;
            _pc.Listen(typing);
            _me.inputCaptured = typing;
            if (typing) _pc.PumpKeys();
        }

        void Open(ScreenMirror m)
        {
            var hub = PhoneHub.Instance;
            if (hub == null) return;
            if (!WebSafety.Safe) { NetGame.Instance?.Notice(WebSafety.Why + " The App Store on the phone can add it."); return; }
            string desk = $"http://127.0.0.1:{hub.OsPort}/os/pc.html?t={hub.Token}";
            // the desktop is the game's own page; sites only ever open inside its boxed-in frame
            if (_pc == null) _pc = WebScreen.Create("computer", 1440, 900, desk, $"http://127.0.0.1:{hub.OsPort}/os/");
            if (_pc == null) return;
            if (_pcMat == null)
            {
                _pcMat = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "computer screen" };
                _pcMat.SetColor("_BaseColor", Color.white);
            }
            _pcScreen = m;
            _pcAt = _me != null ? _me.transform.position : Camera.main.transform.position;      // (where I stand: walking away from here leaves it; the camera may swing and draw back as it likes)
            m.Override = _pcMat;
            FirstPersonController.PointerMode = true;
            NetGame.Instance?.Notice("Using the computer. Use again (or walk away) to stop; hold the right mouse button to look around.");
        }

        void Close()
        {
            if (_pcScreen != null) _pcScreen.Override = null;
            _pcScreen = null;
            FirstPersonController.PointerMode = PhoneDevice.Local != null && PhoneDevice.Local.Up;
            PhoneHub.KeyboardTaken = false;
            _pc?.Listen(false);
            if (_me != null) _me.inputCaptured = false;
        }
    }
}
