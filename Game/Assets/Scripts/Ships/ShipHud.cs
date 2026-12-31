using System;
using System.Collections.Generic;
using System.Linq;
using Together.Net;
using Together.Player;
using Together.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Together.Ships
{
    /// <summary>What whoever has the wheel wants to see at a glance, on a small plum panel at the lower right: the ship from above with her bow up, the wind that meets her, how her
    /// yards stand, the wheel; and in words how fast and where to. Everything on it moves as smoothly as the ship does.</summary>
    public sealed class ShipHud : MonoBehaviour
    {
        static ShipHud _it; public static void Ensure() { if (_it != null || NetGame.Headless || Application.isBatchMode && !Look.Testing) return; _it = new GameObject("Ship panel").AddComponent<ShipHud>(); DontDestroyOnLoad(_it.gameObject); _it.Make(); }
        GameObject _all; CanvasGroup _see; float _seen; RectTransform _wind, _north, _rud; readonly List<RectTransform> _yards = new List<RectTransform>(); Text _speed, _course, _sails, _windSaid, _state; int[] _was = new int[8]; string _wasState; float _next; float _windAt;

        static Sprite _hull; static Sprite Hull
        {
            get
            {
                if (_hull != null) return _hull; const int W = 64, H = 160; var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; var px = new Color32[W * H]; for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { float v = (y + 0.5f) / H, half = v < 0.62f ? Mathf.Lerp(0.33f, 0.46f, Mathf.SmoothStep(0, 1, v / 0.45f)) : 0.46f * Mathf.Sqrt(Mathf.Max(0, 1 - Mathf.Pow((v - 0.62f) / 0.37f, 2.2f))); float d = (half - Mathf.Abs((x + 0.5f) / W - 0.5f)) * W; if (v < 0.02f) d = 0; px[y * W + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(d) * 255)); }
                t.SetPixels32(px); t.Apply(); return _hull = Sprite.Create(t, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f));
            }
        }
        static Image Pic(Transform on, string name, Sprite s, Color c, float w, float h) { var g = new GameObject(name, typeof(RectTransform)).AddComponent<Image>(); g.transform.SetParent(on, false); g.sprite = s; g.color = c; g.raycastTarget = false; g.rectTransform.sizeDelta = new Vector2(w, h); return g; }
        void Make()
        {
            var c = gameObject.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 39; var sc = gameObject.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 1f;
            var back = Look.Panel(transform, "Panel"); _all = back.gameObject; var r = back.rectTransform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(1, 0); r.anchoredPosition = new Vector2(-26, 26); r.sizeDelta = new Vector2(430, 218);
            var dial = Pic(r, "Dial", ToastArt.Get("disc"), new Color(Look.Deep.r, Look.Deep.g, Look.Deep.b, 0.9f), 186, 186).rectTransform; dial.anchorMin = dial.anchorMax = new Vector2(0, 0.5f); dial.anchoredPosition = new Vector2(108, 0);
            Pic(dial, "Hull", Hull, new Color(Look.Tile.r, Look.Tile.g, Look.Tile.b, 1), 46, 118); for (int i = 0; i < 3; i++) { var y = Pic(dial, "Yard", null, Look.Bright, 58 - i * 8, 5).rectTransform; _yards.Add(y); }
            var rp = new GameObject("Rudder", typeof(RectTransform)).GetComponent<RectTransform>(); rp.SetParent(dial, false); rp.anchoredPosition = new Vector2(0, -58); rp.sizeDelta = Vector2.zero; _rud = rp; var blade = Pic(rp, "Blade", null, Look.Edge, 5, 20).rectTransform; blade.anchoredPosition = new Vector2(0, -10);
            _wind = new GameObject("Wind", typeof(RectTransform)).GetComponent<RectTransform>(); _wind.SetParent(dial, false); _wind.sizeDelta = Vector2.zero; var arrow = Pic(_wind, "Arrow", ToastArt.Get("arrow"), Look.Hot, 34, 40).rectTransform; arrow.anchoredPosition = new Vector2(0, -74);
            _north = new GameObject("North", typeof(RectTransform)).GetComponent<RectTransform>(); _north.SetParent(dial, false); _north.sizeDelta = Vector2.zero; var n = Look.Words(_north, "N", 20, Look.Bright); n.text = "N"; n.rectTransform.sizeDelta = new Vector2(30, 26); n.rectTransform.anchoredPosition = new Vector2(0, 82);
            Text T(string name, int size, float y, Color col) { var t = Look.Words(r, name, size, col, TextAnchor.MiddleLeft); var q = t.rectTransform; q.anchorMin = q.anchorMax = new Vector2(0, 1); q.pivot = new Vector2(0, 1); q.anchoredPosition = new Vector2(214, -y); q.sizeDelta = new Vector2(204, 30); return t; }
            _speed = T("Speed", 30, 14, Look.Bright); _course = T("Course", 22, 50, Look.Ink); _sails = T("Sails", 22, 78, Look.Ink); _windSaid = T("Wind", 20, 106, Look.Ink); _state = T("State", 20, 134, Look.Bright); _state.rectTransform.sizeDelta = new Vector2(206, 72); _state.alignment = TextAnchor.UpperLeft; _see = _all.AddComponent<CanvasGroup>(); _see.alpha = 0; _see.blocksRaycasts = false; _all.SetActive(false);
        }
        static bool Busy => (MainMenu.Instance != null && MainMenu.Instance.IsOpen) || Build.BuildMode.Active || LoadingScreen.Up || FramePicker.IsOpen;

        void LateUpdate()
        {
            using var tookHere = Hitches.Took("ship screens");
            var me = Media.Radio.LocalPlayer(); var s = Ship.Under; bool on = me != null && s != null && (me.AtHelm || s.Job != null) && !Busy; _seen = Mathf.MoveTowards(_seen, on ? 1 : 0, ShipOrders.Step); float a = ShipOrders.Ease(_seen); if (_see.alpha != a) _see.alpha = a; if (_all.activeSelf != _seen > 0) _all.SetActive(_seen > 0); if (!on) { _next = 0; return; }
            var w = s.Wind; float yaw = s.Yaw, to = Mathf.Atan2(w.x, w.z) * Mathf.Rad2Deg - yaw; _windAt = _next == 0 ? to : Mathf.LerpAngle(_windAt, to, 1 - Mathf.Exp(-3 * Time.deltaTime)); _wind.localRotation = Quaternion.Euler(0, 0, -_windAt); _north.localRotation = Quaternion.Euler(0, 0, yaw); _north.GetChild(0).rotation = Quaternion.identity;
            int k = 0; foreach (var r in s.rigs) { if (!r.square || k >= _yards.Count) continue; var y = _yards[k++]; float z = r.m?.foot != null ? r.m.foot[2] / (s.plan.length * 0.5f) : 0; if (!y.gameObject.activeSelf) y.gameObject.SetActive(true); y.anchoredPosition = new Vector2(0, z * 52); y.localRotation = Quaternion.Euler(0, 0, -r.brace); var c = Color.Lerp(Look.Faint, Look.Bright, r.set); y.GetComponent<Image>().color = c; y.sizeDelta = new Vector2(y.sizeDelta.x, 3 + 5 * r.set); }
            for (; k < _yards.Count; k++) if (_yards[k].gameObject.activeSelf) _yards[k].gameObject.SetActive(false); _rud.localRotation = Quaternion.Euler(0, 0, s.Rudder * 38);
            if (Time.unscaledTime < _next) return; _next = Time.unscaledTime + 0.25f; if (me.AtHelm && !me.aiDriven) Hint(s); bool New(int i, int v) { if (_was[i] == v + 1) return false; _was[i] = v + 1; return true; }
            int kn = Mathf.RoundToInt(Mathf.Abs(s.Ahead) * 19.44f); if (New(0, s.Ahead < -0.15f ? -kn - 9 : kn)) _speed.text = $"{kn / 10}.{kn % 10} knots{(s.Ahead < -0.15f ? " back" : "")}";
            int deg = Mathf.RoundToInt(Mathf.Repeat(yaw, 360)) % 360; if (New(1, deg)) _course.text = $"Heading {deg:000}° {Short(deg)}"; int set = Mathf.RoundToInt(s.SailSet * 20), want = Mathf.RoundToInt(s.SailWant * 2); if (New(2, set * 10 + want)) _sails.text = set == 0 && want == 0 ? "Sails rolled up" : Mathf.Abs(set - s.SailWant * 20) > 1.5f ? $"Sails {set * 5}%, {(want * 10 > set ? "opening" : "closing")}" : $"Sails {set * 5}%";
            int force = Mathf.RoundToInt(w.magnitude * 1.944f), off = Mathf.RoundToInt(Mathf.Abs(Mathf.DeltaAngle(yaw, Mathf.Atan2(-w.x, -w.z) * Mathf.Rad2Deg)) / 5) * 5; if (New(3, force * 1000 + off)) _windSaid.text = $"Wind {force} knots, from {(off < 40 ? "ahead" : off < 75 ? "the front side" : off < 110 ? "the side" : off < 160 ? "the back side" : "behind")}";
            string st; if (s.Flying) st = Units.Text($"{s.High:0} m up. ") + Dust(s); else if (s.Tied) st = "Tied up"; else if (s.Aground) st = "Stuck on the bottom"; else if (s.Anchored) st = "Anchor down"; else if (s.PilotOn) st = "Autopilot " + s.PilotWords; else st = s.DustLeft > 0 ? Dust(s) : ""; if (st.Length == 0) st = $"{Controls.Describe(Controls.Get("power")[0])}: orders"; else if (s.PilotOn && s.Flying) st += "\nAutopilot on"; if (st != _wasState) { _wasState = st; _state.text = st; }
        }
        // ---- first-time hints at the wheel, each when it is of use (Hints keeps them apart and shows none twice)
        static int _hint; static float _hintAt, _way;
        static void Hint(Ship s)
        {
            if (_hint == 63 || Time.unscaledTime < _hintAt) return; _hintAt = Time.unscaledTime + 1f; _way = s.Ahead > 1.5f && !s.Flying ? _way + 1 : 0; string K(string a) => Hints.K(a);
            void Say(int bit, string id, string title, string body, string page) { if ((_hint & bit) == 0 && Hints.Once(id, title, body, page)) _hint |= bit; }
            if (s.Flying) { Say(1, "ship-air", "In the air", $"{K("jump")} climbs, {K("dive")} goes down, {K("left")} and {K("right")} bank, {K("run")} with {K("forward")} is full speed. Fairy Dust is used up only while you fly. She comes down softly, on water only.", "shipfly"); return; }
            if (s.Tied) { Say(2, "ship-tied", "At the wheel", $"She is tied to the pier. {K("power")} opens the orders: pick Untie, then {K("forward")} opens the sails. {K("left")} and {K("right")} turn the wheel once she moves.", "ships"); return; }
            Say(4, "ship-wheel", "At the wheel", $"{K("forward")} and {K("back")} open and close the sails, {K("left")} and {K("right")} turn the wheel. No ship sails straight into the wind: the small panel shows where it comes from.", "ships");
            if (s.SailSet > 0.3f && s.Ahead < 0.7f && !s.Anchored && !s.Aground && Mathf.Abs(Mathf.DeltaAngle(s.Yaw, Mathf.Atan2(-s.Wind.x, -s.Wind.z) * Mathf.Rad2Deg)) < 38) Say(8, "ship-irons", "Pointing into the wind", $"The wind comes from straight ahead, so she can't sail this way. Hold {K("left")} or {K("right")} until it comes from the side.", "ships");
            if (_way > 25) Say(16, "ship-pilot", "Autopilot", $"{K("autopilot")} lets her keep this heading by herself, and in the orders ({K("power")}) you can send her to a harbor. Touch the wheel and she is yours again.", "shippilot");
            if (_way > 5 && s.DustLeft > 0) Say(32, "ship-dust", "Fairy Dust", $"There is Fairy Dust in the sockets. On open water hold {K("jump")} at the wheel: she gathers speed and lifts off.", "shipfly");
        }
        static string Dust(Ship s) { int d = Mathf.CeilToInt(s.DustLeft); return d <= 0 ? "No dust left" : $"Dust for {d / 60}:{d % 60:00}"; }
        static readonly string[] Points = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" }; internal static string Short(float deg) => Points[Mathf.RoundToInt(Mathf.Repeat(deg, 360) / 45) % 8];
    }

    /// <summary>The list of orders, over the game: what one calls out from the wheel. Click one, and what is answered stands at the foot of it.</summary>
    public sealed class ShipOrders : MonoBehaviour
    {
        /// <summary>How far a panel comes in or goes out in this picture: over nearly half a second, and never all at once after a long picture.</summary>
        internal static float Step => Mathf.Min(Time.unscaledDeltaTime, 1f / 30f) / 1f;
        /// <summary>How much of a panel is there when so much of its second has gone (row upon panel upon sky: each covers what is under it, so it begins gently).</summary>
        internal static float Ease(float t) => t * (0.5f + 0.5f * t);
        CanvasGroup _see; float _up; bool _leaving; readonly Dictionary<int, Color> _shown = new Dictionary<int, Color>(); readonly List<(int key, Image img, Color[] to)> _tiles = new List<(int, Image, Color[])>();
        static ShipOrders _open; static int _shut = -10; public static bool IsOpen => _open != null || Time.frameCount - _shut <= 1;
        FirstPersonController _me; Ship _ship; Text _note; RectTransform _page; string _sig; float _look; float _y; int _opened;

        public static void Open(FirstPersonController me, Ship s)
        {
            if (_open != null || NetGame.Headless || me == null || s == null) return; _open = new GameObject("Ship's orders").AddComponent<ShipOrders>(); _open._me = me; _open._ship = s; _open._opened = Time.frameCount; _open.Make();
        }
        public static void Shut() { if (_open != null) _open.Close(); }
        void Close() { _shut = Time.frameCount; _open = null; if (_me != null) { _me.inputCaptured = false; Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; } _leaving = true; _see.interactable = _see.blocksRaycasts = false; }
        void OnDestroy() { if (_open == this) { _open = null; if (_me != null) _me.inputCaptured = false; } }

        void Make()
        {
            _me.inputCaptured = true; Cursor.lockState = CursorLockMode.None; Cursor.visible = true; var canvas = gameObject.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 93; _see = gameObject.AddComponent<CanvasGroup>(); _see.alpha = 0; var sc = gameObject.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 1f; gameObject.AddComponent<GraphicRaycaster>();
            if (FindFirstObjectByType<EventSystem>() == null) { var es = new GameObject("EventSystem"); es.AddComponent<EventSystem>(); es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>(); }
            var fill = Look.Panel(transform, "Orders", Look.Solid, true); var r = (RectTransform)fill.transform.parent; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f); r.anchoredPosition = Vector2.zero; r.sizeDelta = new Vector2(1240, 800); fill.raycastTarget = true;
            var t = Look.Words(r, "Title", 44, Look.Bright, TextAnchor.MiddleLeft); t.text = "Orders"; At(t.rectTransform, 40, 18, 500, 60); var n = Look.Words(r, "Name", 26, Look.Ink, TextAnchor.MiddleRight); n.text = string.IsNullOrEmpty(_ship.state.name) ? "The " + _ship.label : _ship.state.name; At(n.rectTransform, 640, 26, 560, 44);
            _page = new GameObject("Page", typeof(RectTransform)).GetComponent<RectTransform>(); _page.SetParent(r, false); At(_page, 40, 92, 1160, 620); _note = Look.Words(r, "Answer", 24, Look.Bright, TextAnchor.MiddleLeft); At(_note.rectTransform, 40, 730, 1160, 48); _note.text = $"{Controls.Describe(Controls.Get("power")[0])} or Escape closes the list."; Fill();
        }
        static void At(RectTransform r, float x, float y, float w, float h) { r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1); r.anchoredPosition = new Vector2(x, -y); r.sizeDelta = new Vector2(w, h); }

        string Sig() { var s = _ship; string m = ""; foreach (var r in s.rigs) m += (int)(r.want * 10); return $"{m}|{s.AutoTrim}|{s.PilotGoal}|{s.state.anchored}|{s.state.harbor}|{s.state.boat}|{s.GateOpen}|{s.PlankOut}|{s.state.blackFlag}|{s.Flying}|{s.state.crew > 0}|{s.state.holes.Count}|{s.Grappled != null}|{Waypoints.Current != null}"; }
        void LateUpdate()
        {
            using var tookHere = Hitches.Took("ship screens");
            _up = Mathf.MoveTowards(_up, _leaving ? 0 : 1, Step); _see.alpha = Ease(_up); if (_leaving && _up <= 0) { Destroy(gameObject); return; }
            foreach (var (key, img, to) in _tiles) if (img != null && img.color != to[0]) { var c = img.color; float s = Step * 0.8f; img.color = new Color(Mathf.MoveTowards(c.r, to[0].r, s), Mathf.MoveTowards(c.g, to[0].g, s), Mathf.MoveTowards(c.b, to[0].b, s), Mathf.MoveTowards(c.a, to[0].a, s)); _shown[key] = img.color; }
        }
        void Update()
        {
            using var tookHere = Hitches.Took("ship screens");
            if (_leaving) return; if (_ship == null || _me == null || _me.Aboard != _ship || !_me.AtHelm) { Close(); return; } if (Time.frameCount > _opened + 1 && (Controls.Down("power") || UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame)) { Close(); return; }
            if (Time.unscaledTime > _look) { _look = Time.unscaledTime + 0.4f; if (Sig() != _sig) Fill(); }
        }

        void Fill()
        {
            _sig = Sig(); _tiles.Clear(); for (int i = _page.childCount - 1; i >= 0; i--) Destroy(_page.GetChild(i).gameObject); var s = _ship;
            // ---- sails
            Column(0, "Sails"); float w = s.SailWant; Row(0, ("Open", "sails", "full", w > 0.9f), ("Half", "sails", "half", w > 0.4f && w < 0.6f), ("Close", "sails", "furled", w < 0.05f)); if (s.rigs.Count > 1) foreach (var r in s.rigs.OrderByDescending(q => q.m?.foot != null ? q.m.foot[2] : 0)) { string id = r.m?.id ?? ""; Line(0, char.ToUpper(s.MastName(r)[0]) + s.MastName(r).Substring(1)); Row(0, ("Open", "sails", "full " + id, r.want > 0.9f), ("Half", "sails", "half " + id, r.want > 0.4f && r.want < 0.6f), ("Close", "sails", "furled " + id, r.want < 0.05f)); }
            Row(0, (s.AutoTrim ? "Sails turn by themselves" : "Turn the sails for me", "trim", "", s.AutoTrim)); _y += 10; Column(0, "Anchor and pier", false); if (s.Tied) Row(0, ("Untie from the pier", "cast off", "", false)); else { Row(0, (s.state.anchored ? "Pull up anchor" : "Drop anchor", "anchor", s.state.anchored ? "up" : "down", false), ("Tie to the pier", "tie up", "", false)); }
            Row(0, (s.PlankOut ? "Plank in" : "Plank out", "plank", s.PlankOut ? "in" : "out", s.PlankOut), ("Ring the bell", "bell", "", false)); if (s.HasPool) Row(0, (s.GateOpen ? "Shut the pool's gate" : "Open the pool's gate", "gate", s.GateOpen ? "shut" : "open", s.GateOpen));
            var yard = s.Tied && s.HasPool ? ShipHarbor.Of(s.state.harbor) : null; if (yard != null && yard.shipyard) Row(0, SmallCraft.AllKinds.Where(k => k != s.state.boat).Select(k => ($"A {k}, {Cooking.Food.Money(SmallCraft.Price(k))}", "buy boat", k, false)).ToArray());
            // ---- the course
            Column(1, "Where to"); Row(1, (s.PilotOn ? "Autopilot off" : "Autopilot: keep going this way", s.PilotOn ? "stop" : "hold", "", s.PilotOn)); string[] p = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" }; Row(1, Enumerable.Range(0, 4).Select(i => (p[i], "heading", (i * 45).ToString(), false)).ToArray()); Row(1, Enumerable.Range(4, 4).Select(i => (p[i], "heading", (i * 45).ToString(), false)).ToArray());
            if (Waypoints.Current != null) Row(1, ("To my waypoint", "waypoint", "", s.PilotGoal == "spot")); Line(1, "Autopilot: sail to"); var at = s.transform.position; foreach (var h in ShipHarbor.All.Where(q => q.id != s.state.harbor).OrderBy(q => ShipHarbor.Flat(q.At, at)).Take(9)) Row(1, ($"{h.name}  {Units.Text($"{ShipHarbor.Flat(h.At, at) / 1000f:0.0} km")}", "harbor", h.id, s.PilotGoal == "harbor:" + h.id));
            // ---- guns and harm
            Column(2, "Guns"); bool crew = s.state.crew > 0; if (s.plan.cannons.Count > 0) { Row(2, ("Fire left side", "fire", "port", false), ("Fire right side", "fire", "starboard", false)); Row(2, ("Stop firing", "hold", "fire", false), ("Open gun hatches", "ports", "open", false)); Line(2, "Load with"); Row(2, ("Round", "load", "round", false), ("Chain", "load", "chain", false), ("Salute", "load", "salute", false)); }
            Row(2, (s.state.blackFlag ? "Fly her own flag" : "Raise the black flag", "flag", s.state.blackFlag ? "own" : "black", s.state.blackFlag)); Row(2, (s.Grappled != null ? "Let go of the hooks" : "Throw the hooks", s.Grappled != null ? "cast" : "grapple", s.Grappled != null ? "off hooks" : "", s.Grappled != null)); _y += 10; Column(2, "Damage", false); Row(2, (s.state.holes.Count > 0 ? $"Patch the holes ({s.state.holes.Count})" : "Patch the holes", "patch", "", false)); Row(2, ("Pump the water out", "pump", "", false)); _y += 6; Line(2, crew ? $"Crew: {s.state.crew} hired" + (s.Helpers > 0 ? $", {s.Helpers} aboard with you" : "") : s.Helpers > 0 ? $"Crew: {s.Helpers} aboard with you" : "No hired crew: guns and pumps need one. Sails and anchor work without, only slower.", crew ? 30 : 84);
        }
        const float Wide = 366, Gap = 31; void Column(int c, string title, bool top = true) { if (top) _y = 0; var t = Look.Words(_page, title, 28, Look.Edge, TextAnchor.MiddleLeft); t.text = title; At(t.rectTransform, c * (Wide + Gap), _y, Wide, 38); _y += 44; }
        void Line(int c, string words, float high = 28) { var t = Look.Words(_page, "Line", 21, Look.Ink, TextAnchor.MiddleLeft); t.text = words; At(t.rectTransform, c * (Wide + Gap), _y, Wide, high); _y += high + 3; }
        void Row(int c, params (string words, string what, string arg, bool on)[] l)
        {
            float w = (Wide - 8 * (l.Length - 1)) / l.Length, x = c * (Wide + Gap); int n = 0; foreach (var (words, what, arg, on) in l)
            {
                int key = c * 100000 + Mathf.RoundToInt(_y) * 10 + n++; var to = new[] { on ? Look.Hot : Look.Row }; var img = Look.Panel(_page, words, _shown.TryGetValue(key, out var was) ? was : to[0]); _shown[key] = img.color; _tiles.Add((key, img, to)); img.raycastTarget = true; At(img.rectTransform, x, _y, w, 40); x += w + 8; var t = Look.Words(img.transform, "Words", l.Length > 3 ? 22 : 21, Look.Bright); t.text = words; t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one; t.rectTransform.offsetMin = t.rectTransform.offsetMax = Vector2.zero; t.resizeTextForBestFit = true; t.resizeTextMinSize = 15; t.resizeTextMaxSize = t.fontSize; t.verticalOverflow = VerticalWrapMode.Truncate;
                var b = img.gameObject.AddComponent<Button>(); b.transition = Selectable.Transition.None; string a1 = what, a2 = arg; b.onClick.AddListener(() => { if (a1 == "buy boat") { ShipAsk.Send("boat", new Newtonsoft.Json.Linq.JObject { ["ship"] = _ship.key, ["harbor"] = _ship.state.harbor, ["what"] = a2 }, (ok, said) => { if (this != null && _note != null) _note.text = said; }); return; } string s = _ship.Order(a1, a2); if (!string.IsNullOrEmpty(s)) _note.text = Units.Text(s); Fill(); }); var over = img.gameObject.AddComponent<EventTrigger>(); void On(EventTriggerType k, Color col) { var e = new EventTrigger.Entry { eventID = k }; e.callback.AddListener(_ => { to[0] = col; }); over.triggers.Add(e); } On(EventTriggerType.PointerEnter, on ? Look.Edge * new Color(0.86f, 0.7f, 0.86f, 1) : Look.Hot); On(EventTriggerType.PointerExit, on ? Look.Hot : Look.Row);
            }
            _y += 46;
        }
    }
}
