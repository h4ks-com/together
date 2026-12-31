using System;
using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Net;
using Together.Player;
using Together.Town;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Together.UI
{
    /// <summary>What the maps mark: the people who may be seen, the places, the waypoints and the way. One list for the
    /// minimap and the big map, so they can never disagree about who is on the map.</summary>
    public static class MapMarks
    {
        public struct Dot { public string key, name, shape; public Vector3 at; public Color colour; public Transform t; public int person; }
        /// <summary>Everybody on the map just now. Nobody whose name is hidden is in it (NameRule): the dots, the big
        /// map's list and what can be clicked all come from here.</summary>
        public static readonly List<Dot> Seen = new List<Dot>();
        public static readonly Color Friend = new Color(1f, 0.95f, 0.99f), Companion = new Color(1f, 0.62f, 0.80f), Person = new Color(1f, 0.82f, 0.40f), Pet = new Color(0.45f, 0.92f, 0.88f), Me = new Color(1f, 0.42f, 0.72f), Rim = new Color(0.20f, 0.05f, 0.18f, 0.95f);

        static readonly Dictionary<int, string> _keys = new Dictionary<int, string>(); static readonly Dictionary<string, string> _rims = new Dictionary<string, string>();
        static string Key(string kind, int n) { int k = kind[1] * 100000 + n; if (!_keys.TryGetValue(k, out var s)) _keys[k] = s = kind + n; return s; }
        static string RimKey(string key) { if (!_rims.TryGetValue(key, out var s)) _rims[key] = s = key + "_"; return s; }

        // (is this player a companion of mine? asked of the spawner every few seconds, not every frame)
        static readonly Dictionary<byte, (float until, bool mine)> _mine = new Dictionary<byte, (float, bool)>();
        static bool Mine(byte id, string name)
        {
            if (_mine.TryGetValue(id, out var m) && Time.unscaledTime < m.until) return m.mine;
            bool is_ = Together.AI.AiSpawner.Brought(name); _mine[id] = (Time.unscaledTime + 3f, is_); return is_;
        }

        public static void Gather()
        {
            Seen.Clear(); var net = NetGame.Instance;
            if (net != null)
                foreach (var p in net.Others)
                {
                    if (p == null || !p.gameObject.activeInHierarchy || NameRule.Hidden(p.id)) continue;
                    string name = net.NameOf(p.id) ?? "Somebody";
                    // (a companion this game brought in has a heart; in a friend's room nothing says who is one, so there they are round like anyone)
                    Seen.Add(new Dot { key = Key("pl", p.id), name = name, shape = Mine(p.id, name) ? "heart" : "disc", at = p.transform.position, colour = Together.Games.Fight.NameTint(p.id) ?? (Mine(p.id, name) ? Companion : Friend), t = p.transform, person = p.id });
                }
            foreach (var n in Npc.All)
            {
                if (n == null || n.who == null || !n.Present || NameRule.Hidden((byte)n.who.num)) continue;
                Seen.Add(new Dot { key = Key("np", n.who.num), name = n.Name, shape = "diamond", at = n.transform.position, colour = Person, t = n.transform, person = n.who.num });
            }
            int k = 0;
            foreach (var pet in Together.Animals.Pets.Mine)
            {
                k++; if (pet == null || pet.body == null || !pet.body.gameObject.activeInHierarchy) continue;
                Seen.Add(new Dot { key = Key("pet", k), name = !string.IsNullOrWhiteSpace(pet.name) ? pet.name : "your " + (pet.body.species != null ? pet.body.species.name : "pet"), shape = "paw", at = pet.body.transform.position, colour = Pet, t = pet.body.transform, person = -1 });
            }
        }

        /// <summary>A mark with a dark rim, so it reads on grass, paving and water alike.</summary>
        public static Vector2 Put(MapView v, string key, Vector2 xz, string shape, Color colour, float size, float spin = 0, string words = null, bool rim = false, float lift = 0)
        {
            v.Put(RimKey(key), xz, shape, Rim, size + 6f, spin, null, rim, 20, lift);
            return v.Put(key, xz, shape, colour, size, spin, words, rim, 20, lift);
        }

        public static void People(MapView v, bool names, float size)
        {
            foreach (var d in Seen) Put(v, d.key, MapPaint.XZ(d.at), d.shape, d.colour, d.shape == "paw" || d.shape == "heart" ? size * 1.15f : size, 0, names ? d.name : null);
        }

        public struct Spot { public string name, shape, key; public Vector2 xz; public bool small, far; public float lift; }
        static List<Spot> _spots; static int _spotsStamp, _spotsFound = -1, _spotsShips;
        /// <summary>The places with names: home, the stores of the street, the island's quarters, squares, stops and landings.</summary>
        public static List<Spot> Spots
        {
            get
            {
                if (_spots != null && _spotsStamp == MapPictures.Stamp && _spotsFound == Together.World.Finds.Version && _spotsShips == Together.Ships.ShipPhone.Stamp) return _spots; _spotsFound = Together.World.Finds.Version; _spotsShips = Together.Ships.ShipPhone.Stamp;
                var l = new List<Spot>(); _spotsStamp = MapPictures.Stamp;
                var h = StreetDoc.Home; l.Add(new Spot { name = "Home", shape = "home", xz = MapPaint.XZ(new Vector2((h.x0 + h.x1) / 2, (h.y0 + h.y1) / 2)) });
                if (Street.Doc != null) foreach (var p in Street.Doc.plots) if (p.shop) l.Add(new Spot { name = string.IsNullOrWhiteSpace(p.name) || p.name == "Plot" ? "The supermarket" : p.name, shape = "coin", xz = MapPaint.XZ(p.Centre) });
                var town = Together.Town.Town.One;
                if (town != null && town.Plan != null)
                    foreach (var q in town.Plan.places)
                    {
                        string a = q.alias ?? ""; bool small = a.Contains("stop") || a.Contains("landing") || a.Contains("bridge") || a.Contains("pier");
                        l.Add(new Spot { name = Cap(q.name), shape = small ? "stop" : "dot", xz = MapPaint.XZ(q.at), small = small });
                    }
                // (the big land: only what I have found)
                foreach (var f in Together.World.Finds.Found) if (f.kind == Together.World.Finds.Kind.Station) l.Add(new Spot { name = Cap(f.name), shape = "station", xz = new Vector2(f.at.x, f.at.z), far = true, small = true }); else if (f.name == Together.World.SkyTown.Name) l.Add(new Spot { name = f.name, shape = "cloud", xz = new Vector2(f.at.x, f.at.z), far = true, lift = 50 }); else if (f.name == Together.World.SeaTown.Name) l.Add(new Spot { name = f.name, shape = "shell", xz = new Vector2(f.at.x, f.at.z), far = true });      // (right over a mountain, whose own name stands under it)
                    else l.Add(new Spot { name = Cap(f.name), shape = f.kind == Together.World.Finds.Kind.Top ? "diamond" : f.kind == Together.World.Finds.Kind.Seat ? "star" : "dot", xz = new Vector2(f.at.x, f.at.z), far = true, small = f.kind == Together.World.Finds.Kind.Shrine || f.kind == Together.World.Finds.Kind.Stone });
                foreach (var d in Together.Ships.ShipPhone.Marked) l.Add(new Spot { name = d.name, shape = "anchor", xz = new Vector2(d.Shop.x, d.Shop.z), far = d.kind != "town" });
                for (int i = 0; i < l.Count; i++) { var q = l[i]; q.key = "sp" + i; l[i] = q; }
                return _spots = l;
            }
        }
        static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        public static void Places(MapView v, bool names)
        {
            foreach (var s in Spots)
            {
                bool home = s.shape == "home";
                if (!names && !home && !(s.small && v.zoom > 1.2f)) continue;      // (the minimap: home, and the stops near by)
                if (names && s.small && v.zoom < 0.75f) { continue; }             // (the big map from far off: the quarters only)
                if (names && !home && !s.far && v.zoom < 0.16f) continue;         // (and from farther still, with the whole land in view, only the lands themselves)
                if (home) Put(v, s.key, s.xz, s.shape, MapPaint.Mine, names ? 26 : 22, 0, names ? s.name : null);
                else if (s.shape == "station") Put(v, s.key, s.xz, s.shape, MapPaint.Below, names ? 24 : 20, 0, names ? s.name : null);
                else if (s.lift > 0) Put(v, s.key, s.xz, s.shape, Color.white, names ? 26 : 20, 0, names ? s.name : null, false, names ? s.lift : 0);
                else v.Put(s.key, s.xz, s.shape, s.small ? MapMarks.Rim : (Color)MapPaint.Edge, s.small ? 13 : 12, 0, names ? s.name : null, false, s.small ? 17 : 20);
            }
        }

        public static void Marks(MapView v, Vector3 me, bool names, float size)
        {
            foreach (var w in Waypoints.All)
            {
                if (w.quiet) continue;
                string words = names ? w.name + "  " + Units.Distance(Waypoints.Far(w, me)) : null;
                Put(v, w.Key, MapPaint.XZ(w.spot), "pin", w.colour, size, 0, words, true, size * 0.42f);
            }
        }

        static readonly List<Vector2> _pts = new List<Vector2>();
        /// <summary>The way to the current waypoint: along the ground when there is a way on foot, else straight (dashes).</summary>
        public static void Way(MapView v, Vector3 me, bool flying)
        {
            var cur = Waypoints.Current; if (cur == null) { v.line.Set(null, 1f); return; }
            Vector2 a = MapPaint.XZ(me), to = MapPaint.XZ(cur.spot); var route = flying ? null : Waypoints.Route; _pts.Clear();
            if (route != null && route.Count >= 2)
            {
                // from where I am now, not from where I was when it was worked out
                int best = 0; float bd = 1e9f; Vector2 on = route[0];
                for (int i = 0; i + 1 < route.Count; i++)
                {
                    Vector2 p = route[i], q = route[i + 1], pq = q - p; float t = Mathf.Clamp01(Vector2.Dot(a - p, pq) / Mathf.Max(1e-6f, pq.sqrMagnitude)); var c = p + pq * t; float d = (c - a).sqrMagnitude;
                    if (d < bd) { bd = d; best = i; on = c; }
                }
                _pts.Add(a); if ((on - a).magnitude > 1.5f) _pts.Add(on);
                for (int i = best + 1; i < route.Count; i++) _pts.Add(route[i]);
                if (cur.moving && (_pts[_pts.Count - 1] - to).magnitude > 2f) _pts.Add(to);
            }
            else { _pts.Add(a); _pts.Add(to); }
            var col = cur.colour; if (v.line.color != col) v.line.color = col;
            v.line.Set(_pts, 5.5f / v.zoom, route != null && route.Count >= 2 ? 0 : 10f / v.zoom);
        }
    }

    /// <summary>
    /// The small map at the bottom left of the screen (asked for on 2026-12-24: "a nice GTA style small map on the left
    /// bottom", "not phone map ... a proper on-screen HUD style minimap", "it should also show NPCs"). It shows the
    /// ground round you, everybody whose name you may see, your waypoints and the way to the newest. It draws back as
    /// you go faster. Settings: turns with you / north stays up / off, and round or a rounded rectangle.
    /// The marker on the screen for each waypoint, and the map key, are here too.
    /// </summary>
    public class MiniMap : MonoBehaviour
    {
        static MiniMap _it;
        public static MiniMap One => _it;
        public const int Turning = 0, NorthUp = 1, Off = 2;
        static int? _modeTest; static bool? _roundTest;
        static readonly bool TestRun = Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-autotest") >= 0;
        /// <summary>A test wants the maps although the game has no window.</summary>
        public static bool ForTest;
        public static int Mode
        {
            get => _modeTest ?? Mathf.Clamp(PlayerPrefs.GetInt("tg.minimap", Turning), 0, 2);
            set { int m = (value % 3 + 3) % 3; if (TestRun) _modeTest = m; else PlayerPrefs.SetInt("tg.minimap", m); }      // (a test never writes her settings)
        }
        public static string ModeName => Mode == Turning ? "On: turns with you" : Mode == NorthUp ? "On: north stays up" : "Off";
        public static bool Round
        {
            get => _roundTest ?? PlayerPrefs.GetInt("tg.minimap.round", 0) == 1;
            set { if (TestRun) _roundTest = value; else PlayerPrefs.SetInt("tg.minimap.round", value ? 1 : 0); }
        }
        /// <summary>How far the chat is lifted to stand over the minimap (in the chat's own units: 720 to the screen's height).</summary>
        public static float ChatLift => _it != null && _it._shown ? (_it._frame.sizeDelta.y + 26f + 46f + (_it._giftSaid.Length > 0 && _it.Says.Length > 0 ? 46f : 0f)) * 720f / 1080f : 0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] static void AheadOfBoot() => Together.GameScene.WhenIn(Boot);
        static void Boot()
        {
            if (NetGame.Headless || _it != null) return;
            var go = new GameObject("Map"); DontDestroyOnLoad(go); _it = go.AddComponent<MiniMap>();
            ToastArt.Ahead("disc", "arrow", "heart", "diamond", "paw", "station", "pin", "home", "coin", "stop", "dot", "cloud", "star", "anchor");
        }

        Canvas _canvas; RectTransform _frame, _north; Image _frameImg; MapView _mini; Look.Line _under, _gift; string _giftSaid = ""; float _giftNext; bool _shown, _round;
        Vector3 _was; bool _had; float _speed, _across = 120f; Waypoint _saidOf; int _saidStep, _saidMore; bool _hinted; float _hintAt, _shownFor;
        public MapView View => _mini;
        public bool Shown => _shown;
        public float Speed => _speed;
        /// <summary>Flying, or high over the ground: no way on foot is drawn, the line goes straight.</summary>
        public bool InTheAir { get; private set; }
        /// <summary>For checking: what the line over the minimap says.</summary>
        public string Says { get; private set; } = "";

        static bool Wanted => !Application.isBatchMode || Look.Testing || ForTest;

        void Make()
        {
            _canvas = new GameObject("Map canvas").AddComponent<Canvas>(); _canvas.transform.SetParent(transform, false);
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay; _canvas.sortingOrder = 37;
            var sc = _canvas.gameObject.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 1f;
            _frame = (RectTransform)new GameObject("Minimap", typeof(RectTransform)).transform; _frame.SetParent(_canvas.transform, false);
            _frame.anchorMin = _frame.anchorMax = _frame.pivot = Vector2.zero; _frame.anchoredPosition = new Vector2(26, 26);
            _frameImg = _frame.gameObject.AddComponent<Image>(); _frameImg.color = Look.Edge; _frameImg.raycastTarget = false;
            _mini = new MapView(_frame, "Window", false);
            _mini.window.anchorMin = Vector2.zero; _mini.window.anchorMax = Vector2.one; _mini.window.offsetMin = new Vector2(3, 3); _mini.window.offsetMax = new Vector2(-3, -3);
            // north, on the rim
            var n = Look.Panel(_frame, "North", Look.Solid); _north = n.rectTransform; n.sprite = ToastArt.Get("disc"); n.type = Image.Type.Simple;
            _north.anchorMin = _north.anchorMax = _north.pivot = new Vector2(0.5f, 0.5f); _north.sizeDelta = new Vector2(30, 30);
            var nt = Look.Words(_north, "N", 20, Look.Bright); nt.text = "N"; nt.rectTransform.anchorMin = Vector2.zero; nt.rectTransform.anchorMax = Vector2.one; nt.rectTransform.offsetMin = nt.rectTransform.offsetMax = Vector2.zero;
            _under = new Look.Line(_canvas.transform, "Waypoint", Vector2.zero, new Vector2(26, 0), 22, 0, 520f);
            _gift = new Look.Line(_canvas.transform, "Gift", Vector2.zero, new Vector2(26, 0), 20, 0, 520f);
            Shape(true);
        }

        void Shape(bool force = false)
        {
            bool r = Round; if (!force && r == _round) return; _round = r;
            _frame.sizeDelta = r ? new Vector2(254, 254) : new Vector2(342, 230);
            if (r) { _frameImg.sprite = ToastArt.Get("disc"); _frameImg.type = Image.Type.Simple; } else { _frameImg.sprite = MenuArt.Plate; _frameImg.type = Image.Type.Sliced; _frameImg.pixelsPerUnitMultiplier = 1.2f; }
            _mini.Shape(r);
            _under.rt.anchoredPosition = new Vector2(26, 26 + _frame.sizeDelta.y + 10);
        }

        void Show(bool on)
        {
            if (on && _canvas == null) Make();
            if (_canvas == null) return;
            _shown = on;
            if (_frame.gameObject.activeSelf != on) _frame.gameObject.SetActive(on);
            if (!on) { _under.Hide(); _gift.Hide(); _giftSaid = ""; Says = ""; }
        }

        static bool Busy => (MainMenu.Instance != null && MainMenu.Instance.IsOpen) || BuildMode.Active || InventoryMenu.IsOpen || PeopleScreen.IsOpen || LoadingScreen.Up || FramePicker.IsOpen;

        void Update() { using (Hitches.Took("map on the screen")) Every(); }
        void Every()
        {
            if (!Wanted) return;
            var me = Together.Media.Radio.LocalPlayer(); var town = Together.Town.Town.One;
            if (me == null || town == null || !Together.Town.Town.Ready || town.Land == null) { Show(false); HidePins(); return; }
            MapPictures.Tick(); Waypoints.Hook();
            var cam = Camera.main; Vector3 pos = me.transform.position;
            float yaw = cam != null ? cam.transform.eulerAngles.y : me.transform.eulerAngles.y;
            float dt = Mathf.Max(Time.deltaTime, 1e-4f), v = _had ? new Vector2(pos.x - _was.x, pos.z - _was.z).magnitude / dt : 0; _was = pos; _had = true;
            if (v > 150f) v = _speed;      // (put somewhere else at a stroke: not a speed)
            _speed = Mathf.Lerp(_speed, v, 1f - Mathf.Exp(-1.3f * dt));
            float ground = Mathf.Max(town.Land.At(PlanDoc.Plan(pos)), TownPlan.Sea);
            bool flying = me.Soaring || me.Winging || me.Flying || pos.y - ground > 9f;
            InTheAir = flying; Waypoints.Tick(pos, flying); Waypoints.Beams(cam);
            bool busy = Busy;
            if (!BigMap.IsOpen && !busy && !me.inputCaptured && !Together.Phone.PhoneHub.KeyboardTaken)
            {
                if (Controls.Down("map")) BigMap.Open(me);
                else if (Controls.Down("waypoint")) Waypoints.MarkLook(me.transform, cam);
                else if (Controls.Down("waypoint_clear")) Waypoints.Clear();
            }
            bool show = Mode != Off && !BigMap.IsOpen && !busy;
            Show(show);
            if (show) Draw(pos, yaw, flying, dt);
            Pins(cam, pos, !BigMap.IsOpen && !busy);
        }

        void Draw(Vector3 pos, float yaw, bool flying, float dt)
        {
            Shape();
            // the faster I go, the more of the island it shows
            float want = Mathf.Lerp(120f, 620f, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(9f, 44f, _speed)));
            _across = Mathf.Lerp(_across, want, 1f - Mathf.Exp(-1.4f * dt));
            var v = _mini; v.centre = MapPaint.XZ(pos); v.zoom = v.window.rect.width / _across; v.turn = Mode == Turning ? yaw : 0f;
            v.Begin(); MapMarks.Gather();
            MapMarks.Way(v, pos, flying);
            MapMarks.Places(v, false); MapMarks.People(v, false, 15f); MapMarks.Marks(v, pos, false, 26f);
            if (Together.World.Shrines.HumAt is Vector3 hum) MapMarks.Put(v, "hum", MapPaint.XZ(hum), "disc", Together.World.Makers.Deep.color, 13f + 4f * Mathf.Sin(Time.unscaledTime * 3f), 0, null, true);      // (where the Deep hums, for eyes as well as ears)
            MapMarks.Put(v, "me", v.centre, "arrow", MapMarks.Me, 26f, Mode == Turning ? 0f : -yaw);
            v.End();
            float a = v.turn * Mathf.Deg2Rad; var up = new Vector2(-Mathf.Sin(a), Mathf.Cos(a));
            var h = _frame.sizeDelta / 2;
            _north.anchoredPosition = _round ? up * (h.x - 4f) : up * Mathf.Min((h.x - 4f) / Mathf.Max(Mathf.Abs(up.x), 1e-3f), (h.y - 4f) / Mathf.Max(Mathf.Abs(up.y), 1e-3f));
            // the first time it has been up a while: what it is, and its keys
            _shownFor += dt;
            if (_shownFor > 25f && !_hinted && Time.unscaledTime > _hintAt) { _hintAt = Time.unscaledTime + 6f; _hinted = Hints.Once("map", "The map", $"The small map shows the ground around you and who is about. {Hints.K("map")} opens the whole island; {Hints.K("waypoint")} puts a waypoint on what you look at.", "map") || !Hints.On || Hints.Given.Contains("map") || Hints.SeenCount > 0 && _shownFor > 240f; }
            var cur = Waypoints.Current;
            if (cur == null) { _under.Hide(); Says = ""; }
            else
            {
                int more = -1; foreach (var w in Waypoints.All) if (!w.quiet) more++;
                float far = Waypoints.Far(cur, pos); int step = far < 30f ? Mathf.RoundToInt(far * 2f) : Mathf.RoundToInt(far) + 100;
                if (cur != _saidOf || step != _saidStep || more != _saidMore || Says.Length == 0) { _saidOf = cur; _saidStep = step; _saidMore = more; Says = Cap(cur.name) + "  " + Units.Distance(far) + (more > 0 ? "   +" + more : ""); }
                string guide = Waypoints.Guide(Together.Media.Radio.LocalPlayer(), Camera.main); _under.Say(Says = guide.Length > 0 ? guide : Says);      // (by the underground: which train, and where to get off)
                if (guide.Length > 0) _saidOf = null;

            }
            Gift(pos, cur != null);
        }
        static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        /// <summary>What the line for the Makers says: whose gift I carry and for how long, and out in the land the day's name.</summary>
        public string GiftSays => _giftSaid;
        void Gift(Vector3 pos, bool second)
        {
            if (Time.unscaledTime > _giftNext)
            {
                _giftNext = Time.unscaledTime + 1f; var m = Together.World.Gifts.Carried(out float min); bool wild = Together.World.BigLand.There && Together.World.BigLand.Own(pos.x, pos.z) < 0.3f;
                _giftSaid = (wild ? Together.World.Makers.Today.day : "") + (m != null ? (wild ? "  ·  " : "") + $"{m.gift}, {Mathf.CeilToInt(min)} min" : "");
            }
            if (_giftSaid.Length == 0) { _gift.Hide(); return; } _gift.Say(_giftSaid); _gift.rt.anchoredPosition = new Vector2(26, 26 + _frame.sizeDelta.y + 10 + (second ? 46 : 0));
        }

        // ------------------------------------------------------------------ each waypoint's marker on the screen itself

        class Pin { public RectTransform rt; public Image rim, img; public Text words; public int step = -1; }
        readonly List<Pin> _pins = new List<Pin>();
        /// <summary>For checking: how many markers are on the screen.</summary>
        public int PinsShown { get; private set; }
        void HidePins() { foreach (var p in _pins) if (p.rt.gameObject.activeSelf) { p.rt.gameObject.SetActive(false); p.words.gameObject.SetActive(false); } PinsShown = 0; }

        void Pins(Camera cam, Vector3 me, bool on)
        {
            if (_canvas == null) { if (!on || Waypoints.All.Count == 0) return; Make(); Show(false); }
            int k = 0;
            if (on && cam != null)
                foreach (var w in Waypoints.All)
                {
                    if (w.quiet) continue;
                    float far = Waypoints.Far(w, me); if (far < (w.moving ? 3.5f : 2f)) continue;
                    var vp = cam.WorldToViewportPoint(w.spot + Vector3.up * (w.moving ? 2.1f : 1.4f));
                    bool behind = vp.z < 0.05f; var c = new Vector2(vp.x - 0.5f, vp.y - 0.5f); if (behind) c = -c;
                    bool outside = behind || Mathf.Abs(c.x) > 0.46f || Mathf.Abs(c.y) > 0.42f;
                    if (outside) { if (c.sqrMagnitude < 1e-6f) c = Vector2.down; c *= Mathf.Min(0.46f / Mathf.Max(Mathf.Abs(c.x), 1e-4f), 0.42f / Mathf.Max(Mathf.Abs(c.y), 1e-4f)); }
                    if (k >= _pins.Count)
                    {
                        var p = new Pin { rt = (RectTransform)new GameObject("Waypoint marker", typeof(RectTransform)).transform }; p.rt.SetParent(_canvas.transform, false); p.rt.sizeDelta = new Vector2(40, 40); p.rt.pivot = new Vector2(0.5f, 0.08f);
                        p.rim = new GameObject("Rim", typeof(RectTransform)).AddComponent<Image>(); p.rim.transform.SetParent(p.rt, false); p.rim.sprite = ToastArt.Get("pin"); p.rim.color = MapMarks.Rim; p.rim.raycastTarget = false; p.rim.rectTransform.sizeDelta = new Vector2(48, 48);
                        p.img = new GameObject("Pin", typeof(RectTransform)).AddComponent<Image>(); p.img.transform.SetParent(p.rt, false); p.img.sprite = ToastArt.Get("pin"); p.img.raycastTarget = false; p.img.rectTransform.sizeDelta = new Vector2(40, 40);
                        p.words = Look.Words(_canvas.transform, "Waypoint far", 20, Look.Bright, TextAnchor.UpperCenter); p.words.rectTransform.sizeDelta = new Vector2(360, 28); p.words.rectTransform.pivot = new Vector2(0.5f, 1f); Look.Back(p.words, 9f, 4f);
                        _pins.Add(p);
                    }
                    var pin = _pins[k++]; if (!pin.rt.gameObject.activeSelf) { pin.rt.gameObject.SetActive(true); pin.words.gameObject.SetActive(true); }
                    var at = new Vector2(c.x + 0.5f, c.y + 0.5f); pin.rt.anchorMin = pin.rt.anchorMax = at; pin.rt.anchoredPosition = Vector2.zero;
                    if (pin.img.color != w.colour) pin.img.color = w.colour;
                    pin.words.rectTransform.anchorMin = pin.words.rectTransform.anchorMax = at; pin.words.rectTransform.anchoredPosition = new Vector2(0, -8);
                    int step = far < 30f ? Mathf.RoundToInt(far * 2f) : Mathf.RoundToInt(far) + 100;
                    if (step != pin.step) { pin.step = step; pin.words.text = Units.Distance(far); }
                }
            PinsShown = k;
            for (; k < _pins.Count; k++) if (_pins[k].rt.gameObject.activeSelf) { _pins[k].rt.gameObject.SetActive(false); _pins[k].words.gameObject.SetActive(false); }
        }

        /// <summary>For a test: the settings as it wants them, kept nowhere.</summary>
        public static void SetForTest(int mode, bool round) { _modeTest = mode; _roundTest = round; }
    }

    /// <summary>A row or a button that lights up under the pointer (and leaves the wheel to the list it is in).</summary>
    public class MapHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public Graphic g; public Color rest, hot;
        public void OnPointerEnter(PointerEventData e) { if (g != null) g.color = hot; }
        public void OnPointerExit(PointerEventData e) { if (g != null) g.color = rest; }
    }

    /// <summary>
    /// The big map (the map key): the whole island, north up. Drag to move it, the wheel to come nearer; click a spot
    /// for a waypoint there, click a person's mark for one that follows them, click a waypoint to take it away. Down
    /// the left: your waypoints, everybody who is on the map, and the places, each a click from being shown or marked.
    /// The game carries on behind it.
    /// </summary>
    public class BigMap : MonoBehaviour
    {
        static BigMap _open; static int _shut = -9;
        public static bool IsOpen => _open != null || Time.frameCount - _shut <= 1;
        public static BigMap Now => _open;

        FirstPersonController _me; MapView _v; RectTransform _content, _mapBox; Canvas _canvas; int _born; string _listed; float _tailsAt, _lookedAt; Text _where; Look.Line _hint;
        // a line of the list: known at once, made when it is to be seen (the whole land has more places than a frame can make lines for)
        class Item { public string key, head, icon, name, said; public Color tint; public Func<string> tail; public Action click; public List<(string word, Action act)> acts; public float y, tall, right, x; public RectTransform rt; public Text far, words; }
        List<Item> _items = new List<Item>();
        public MapView View => _v;
        /// <summary>For checking: the names down the left, in order.</summary>
        public readonly List<string> Rows = new List<string>();

        public static void Open(FirstPersonController me)
        {
            if (_open != null || NetGame.Headless || me == null) return;
            _open = new GameObject("Big map").AddComponent<BigMap>(); _open._me = me; _open.Make();
        }
        public static void Shut() { if (_open != null) _open.Close(); }

        void Make()
        {
            _born = Time.frameCount; _me.inputCaptured = true; Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            _canvas = gameObject.AddComponent<Canvas>(); _canvas.renderMode = RenderMode.ScreenSpaceOverlay; _canvas.sortingOrder = 93;
            var sc = gameObject.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 1f;
            gameObject.AddComponent<GraphicRaycaster>();
            if (FindFirstObjectByType<EventSystem>() == null) { var es = new GameObject("EventSystem"); es.AddComponent<EventSystem>(); es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>(); }

            var dim = Look.Panel(transform, "Behind", Look.Deep); dim.sprite = null; dim.type = Image.Type.Simple; Stretch(dim.rectTransform, 0, 0, 0, 0); dim.raycastTarget = true;
            var side = Look.Panel(transform, "Side", Look.Solid).rectTransform; side.anchorMin = new Vector2(0, 0); side.anchorMax = new Vector2(0, 1); side.pivot = new Vector2(0, 0.5f); side.offsetMin = new Vector2(30, 30); side.offsetMax = new Vector2(470, -30);
            var title = Look.Words(side, "Title", 52, Look.Bright, TextAnchor.MiddleLeft); title.text = "Map"; Top(title.rectTransform, 24, 14, 392, 64);
            _where = Look.Words(side, "Where", 21, Look.Ink, TextAnchor.UpperLeft); Top(_where.rectTransform, 26, 80, 392, 30);

            // the list: waypoints, people, places
            var view = (RectTransform)new GameObject("List", typeof(RectTransform)).transform; view.SetParent(side, false); view.anchorMin = new Vector2(0, 0); view.anchorMax = new Vector2(1, 1); view.offsetMin = new Vector2(14, 233); view.offsetMax = new Vector2(-14, -122);
            view.gameObject.AddComponent<RectMask2D>(); var catcher = view.gameObject.AddComponent<Image>(); catcher.color = new Color(0, 0, 0, 0); catcher.raycastTarget = true;
            _content = (RectTransform)new GameObject("Rows", typeof(RectTransform)).transform; _content.SetParent(view, false); _content.anchorMin = new Vector2(0, 1); _content.anchorMax = new Vector2(1, 1); _content.pivot = new Vector2(0.5f, 1); _content.anchoredPosition = Vector2.zero; _content.sizeDelta = new Vector2(0, 100);
            var scroll = view.gameObject.AddComponent<ScrollRect>(); scroll.content = _content; scroll.viewport = view; scroll.horizontal = false; scroll.vertical = true; scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 46f;

            // what the marks mean (each kind has a shape of its own as well as a colour)
            var key = (RectTransform)new GameObject("Key", typeof(RectTransform)).transform; key.SetParent(side, false); key.anchorMin = new Vector2(0, 0); key.anchorMax = new Vector2(1, 0); key.pivot = new Vector2(0.5f, 0); key.anchoredPosition = new Vector2(0, 16); key.sizeDelta = new Vector2(0, 207);
            (string shape, Color col, string word)[] keys = { ("arrow", MapMarks.Me, "You"), ("disc", MapMarks.Friend, "Friends"), ("heart", MapMarks.Companion, "Your companions"), ("diamond", MapMarks.Person, "People of the street"), ("paw", MapMarks.Pet, "Your pets"), ("station", MapPaint.Below, "Underground stations"), ("pin", Look.Edge, "Waypoints") };
            for (int i = 0; i < keys.Length; i++)
            {
                var im = new GameObject("Mark", typeof(RectTransform)).AddComponent<Image>(); im.transform.SetParent(key, false); im.sprite = ToastArt.Get(keys[i].shape); im.color = keys[i].col; im.raycastTarget = false; Top(im.rectTransform, 22, 4 + i * 29, 22, 22);
                var t = Look.Words(key, "Word", 20, Look.Ink, TextAnchor.MiddleLeft); t.text = keys[i].word; Top(t.rectTransform, 56, 1 + i * 29, 340, 28);
            }

            // the map itself
            var frame = Look.Panel(transform, "Map frame", Look.Edge).rectTransform; Stretch(frame, 487, 27, 27, 27);
            _mapBox = (RectTransform)new GameObject("Map box", typeof(RectTransform)).transform; _mapBox.SetParent(transform, false); Stretch(_mapBox, 490, 30, 30, 30);
            _v = new MapView(_mapBox, "Window", false); Stretch(_v.window, 0, 0, 0, 0);
            var touch = new GameObject("Touch", typeof(RectTransform)).AddComponent<Image>(); touch.transform.SetParent(_mapBox, false); touch.color = new Color(0, 0, 0, 0); touch.raycastTarget = true; Stretch(touch.rectTransform, 0, 0, 0, 0);
            var et = touch.gameObject.AddComponent<EventTrigger>();
            void On(EventTriggerType type, Action<PointerEventData> f) { var en = new EventTrigger.Entry { eventID = type }; en.callback.AddListener(d => f((PointerEventData)d)); et.triggers.Add(en); }
            On(EventTriggerType.Drag, e => { _v.centre -= e.delta / Mathf.Max(_canvas.scaleFactor, 1e-3f) / _v.zoom; Clamp(); });
            On(EventTriggerType.Scroll, e => Zoom(e.scrollDelta.y > 0 ? 1.18f : 1f / 1.18f, Local(e.position)));
            On(EventTriggerType.PointerClick, e => { if (!e.dragging && e.button == PointerEventData.InputButton.Left) Click(Local(e.position)); });
            _hint = new Look.Line(transform, "Hint", new Vector2(0.5f, 0f), new Vector2(230, 44), 21, 0, 1300f);

            var pos = _me.transform.position; _v.centre = MapPaint.XZ(pos); _v.zoom = 1.1f; _v.turn = 0;
            Waypoints.Changed += Stale;
        }
        void Stale() => _listed = null;

        static void Stretch(RectTransform r, float left, float bottom, float right, float top) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = new Vector2(left, bottom); r.offsetMax = new Vector2(-right, -top); }
        static void Top(RectTransform r, float x, float y, float w, float h) { r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0, 1); r.anchoredPosition = new Vector2(x, -y); r.sizeDelta = new Vector2(w, h); }

        Vector2 Local(Vector2 screen) { RectTransformUtility.ScreenPointToLocalPointInRectangle(_v.window, screen, null, out var l); return l; }
        float Least => Mathf.Min(_v.window.rect.width / MapPaint.World.width, _v.window.rect.height / MapPaint.World.height) * 0.96f;
        void Clamp() { var w = MapPaint.World; _v.centre = new Vector2(Mathf.Clamp(_v.centre.x, w.xMin, w.xMax), Mathf.Clamp(_v.centre.y, w.yMin, w.yMax)); }
        void Zoom(float by, Vector2 about)
        {
            var was = _v.ToWorld(about); _v.zoom = Mathf.Clamp(_v.zoom * by, Least, 9f); _v.centre += was - _v.ToWorld(about); Clamp();
        }
        /// <summary>The map shows this spot of the world, near enough to read.</summary>
        public void LookAt(Vector2 xz) { _v.centre = xz; _v.zoom = Mathf.Max(_v.zoom, 1.5f); Clamp(); }

        /// <summary>A click on the map: on a waypoint takes it away; on somebody's mark sets one that follows them; anywhere else sets one on that spot.</summary>
        public void Click(Vector2 local)
        {
            foreach (var w in Waypoints.All.ToList())
                if (!w.quiet && (_v.ToWindow(MapPaint.XZ(w.spot)) + new Vector2(0, 12) - local).magnitude < 22f) { Waypoints.Remove(w); return; }
            foreach (var d in MapMarks.Seen)
                if ((_v.ToWindow(MapPaint.XZ(d.at)) - local).magnitude < 17f) { Waypoints.On(d.t, d.name, d.person); return; }
            var xz = _v.ToWorld(local); if (!MapPaint.World.Contains(xz)) return;
            var land = Together.Town.Town.One != null ? Together.Town.Town.One.Land : null; float h = land != null ? Mathf.Max(land.At(new Vector2(-xz.x, -xz.y)), TownPlan.Sea) : 0;
            Waypoints.OnSpot(new Vector3(xz.x, h, xz.y));
        }

        void Update() { using (Hitches.Took("map on the screen")) Every(); }
        void Every()
        {
            var kb = Together.Console.HasKeys ? null : Keyboard.current;      // (while something is typed in the console its letters are not the map's)
            if (kb != null && Time.frameCount > _born + 1 && (kb.escapeKey.wasPressedThisFrame || Controls.DownAlways("map"))) { Close(); return; }
            if (_me == null) { Close(); return; }
            var pos = _me.transform.position; float dt = Time.unscaledDeltaTime;
            if (kb != null && kb.spaceKey.wasPressedThisFrame) LookAt(MapPaint.XZ(pos));
            var push = Together.Console.HasKeys ? Vector2.zero : new Vector2((Controls.HeldEvenInMenu("right") ? 1 : 0) - (Controls.HeldEvenInMenu("left") ? 1 : 0), (Controls.HeldEvenInMenu("forward") ? 1 : 0) - (Controls.HeldEvenInMenu("back") ? 1 : 0));
            if (push != Vector2.zero) { _v.centre += push.normalized * (620f / _v.zoom) * dt; Clamp(); }
            if (_v.zoom < Least) _v.zoom = Least;
            var cam = Camera.main; float yaw = cam != null ? cam.transform.eulerAngles.y : _me.transform.eulerAngles.y;
            _v.Begin(); MapMarks.Gather();
            MapMarks.Way(_v, pos, MiniMap.One != null && MiniMap.One.InTheAir);
            MapMarks.Places(_v, true); MapMarks.People(_v, true, 17f); MapMarks.Marks(_v, pos, true, 30f);
            MapMarks.Put(_v, "me", MapPaint.XZ(pos), "arrow", MapMarks.Me, 30f, -yaw, null, true);
            _v.End();
            string at = Waypoints.Where(pos), where = at.StartsWith("near ") ? "You are " + at : at == "home" ? "You are at home" : at == "a spot on the island" ? "You are out on the island" : at == "the street" ? "You are on the street" : "You are at " + at;
            if (Together.World.BigLand.There) where += (where.Length > 0 ? "  ·  " : "") + Together.World.Makers.Today.day;      // (whose day it is)
            if (_where.text != where) _where.text = where;
            _hint.Say("Drag: move the map    Wheel: nearer, further    Click: a waypoint there (click one to take it away)    Space: back to you    " + Controls.Describe(Controls.Get("map")[0]) + ": close");
            Fill();
        }

        // ------------------------------------------------------------------ the list down the left

        void Fill()
        {
            var pos = _me.transform.position; var net = NetGame.Instance;
            if (_listed != null && Time.unscaledTime - _lookedAt < 0.1f) { Lines(false); return; } _lookedAt = Time.unscaledTime;
            string now = string.Join(",", Waypoints.All.Select(w => w.Key + (w.quiet ? "q" : ""))) + "|" + string.Join(",", MapMarks.Seen.Select(d => d.key + (Waypoints.Of(d.t) != null ? "*" : ""))) + "|" + MapMarks.Spots.Count + "|" + (net != null && net.InRoom);
            if (now == _listed)
            {
                if (Time.unscaledTime - _tailsAt > 0.5f) { _tailsAt = Time.unscaledTime; foreach (var i in _items) if (i.far != null && InView(i, 60f)) Tail(i); }
                Lines(false); return;
            }
            var m = Mouse.current; if (_listed != null && m != null && m.leftButton.isPressed) { Lines(false); return; }      // (not from under a click)
            bool first = _items.Count == 0; _listed = now; Rows.Clear(); var had = new Dictionary<string, Item>(); foreach (var i in _items) had[i.key] = i; _items = new List<Item>();
            string room = net != null && net.InRoom ? "r" : ""; var used = new HashSet<string>();
            // (a line that says and does the same as one there already is that one, moved)
            void Add(ref float at, Item i, float step) { while (!used.Add(i.key)) i.key += "+"; if (had.TryGetValue(i.key, out var old)) { had.Remove(i.key); i = old; } i.y = at; i.tall = step; if (i.rt != null) i.rt.anchoredPosition = new Vector2(i.rt.anchoredPosition.x, -at - (i.head != null ? 6 : 0)); _items.Add(i); at += step; }
            void Row(ref float at, string key, string icon, Color tint, string name, Func<string> tail, Action click, List<(string, Action)> acts) { Rows.Add(name); Add(ref at, new Item { key = key + "|" + name + "|" + icon + "|" + tint, icon = icon, tint = tint, name = name, tail = tail, click = click, acts = acts }, 48); }
            float y = 0;
            void Head(string words) => Add(ref y, new Item { key = "h|" + words, head = words }, 36);
            if (Waypoints.All.Count > 0)
            {
                Head("WAYPOINTS");
                foreach (var w in Waypoints.All.AsEnumerable().Reverse())
                {
                    var wp = w; var acts = new List<(string, Action)>();
                    if (!wp.quiet && net != null && net.InRoom) acts.Add(("Share", () => Waypoints.Share(wp)));
                    acts.Add(("Remove", () => Waypoints.Remove(wp)));
                    Row(ref y, "w" + room + (wp.quiet ? "q" : "") + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(wp), "pin", wp.colour, Cap(wp.name) + (wp.from != null ? " (from " + wp.from + ")" : ""), () => wp.quiet ? "quiet: " + wp.why : Units.Distance(Waypoints.Far(wp, _me.transform.position)), wp.quiet ? (Action)null : () => LookAt(MapPaint.XZ(wp.spot)), acts);
                }
                Row(ref y, "clear", null, Color.clear, "Clear them all", () => "", () => Waypoints.Clear(), null); y += 10;
            }
            Head("PEOPLE");
            if (MapMarks.Seen.Count == 0) Add(ref y, new Item { key = "nobody", name = "Nobody else is on the map just now." }, 40);
            foreach (var d0 in MapMarks.Seen.OrderBy(d => (d.at - pos).sqrMagnitude))
            {
                var d = d0; bool marked = Waypoints.Of(d.t) != null;
                Row(ref y, "p" + (marked ? "*" : "") + d.key + (d.t != null ? d.t.GetInstanceID() : 0), d.shape, d.colour, d.name, () => d.t != null ? Units.Distance((d.t.position - _me.transform.position).magnitude) : "", () => { if (d.t != null) LookAt(MapPaint.XZ(d.t.position)); },
                    new List<(string, Action)> { (marked ? "Unmark" : "Mark", () => { var had = Waypoints.Of(d.t); if (had != null) Waypoints.Remove(had); else Waypoints.On(d.t, d.name, d.person); }) });
            }
            y += 10; Head("PLACES");
            foreach (var s0 in MapMarks.Spots.OrderBy(s => s.shape == "home" ? 0 : s.small ? 2 : 1).ThenBy(s => s.name))
            {
                var s = s0;
                Row(ref y, "s" + s.xz.x + "," + s.xz.y, s.shape, s.shape == "home" ? (Color)MapPaint.Mine : Look.Ink, s.name, () => Units.Distance((MapPaint.XZ(_me.transform.position) - s.xz).magnitude), () => LookAt(s.xz),
                    new List<(string, Action)> { ("Mark", () => { var land = Together.Town.Town.One.Land; Waypoints.OnSpot(new Vector3(s.xz.x, Mathf.Max(land.At(new Vector2(-s.xz.x, -s.xz.y)), TownPlan.Sea), s.xz.y), s.name); }) });
            }
            _content.sizeDelta = new Vector2(0, y + 8);
            Lines(!first); foreach (var i in had.Values) if (i.rt != null) Destroy(i.rt.gameObject);      // (what comes new in sight is there before what it stands for goes: no gap to see)
        }

        bool InView(Item i, float more)
        {
            float top = _content.anchoredPosition.y, h = Mathf.Max(((RectTransform)_content.parent).rect.height, 100f); return i.y + i.tall > top - more && i.y < top + h + more;
        }
        /// <summary>Makes the lines that are to be seen: from the top, two milliseconds a frame (atOnce: all of them now), then those just outside.</summary>
        void Lines(bool atOnce)
        {
            long until = System.Diagnostics.Stopwatch.GetTimestamp() + System.Diagnostics.Stopwatch.Frequency / 500;
            for (int pass = 0; pass < 2; pass++)
                foreach (var i in _items)
                {
                    if (i.rt != null || !InView(i, pass == 0 ? 0f : 400f)) continue;
                    MakeLine(i); if (!(atOnce && pass == 0) && System.Diagnostics.Stopwatch.GetTimestamp() > until) return;
                }
        }
        void Tail(Item i)
        {
            string s = i.tail(); if (s == i.said) return; bool other = i.said == null || i.said.Length != s.Length; i.said = s; i.far.text = s;
            if (other) i.words.rectTransform.offsetMax = new Vector2(-i.right - Mathf.Min(150f, i.far.preferredWidth + 6f) - 10, -4);
        }
        static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        void Press(Image img, Color rest, Action act)
        {
            img.raycastTarget = true; var b = img.gameObject.AddComponent<Button>(); b.transition = Selectable.Transition.None; b.onClick.AddListener(() => act());
            var h = img.gameObject.AddComponent<MapHover>(); h.g = img; h.rest = rest; h.hot = Look.Hot;
        }

        void MakeLine(Item i)
        {
            if (i.head != null) { var t = Look.Words(_content, "Head", 19, Look.Faint, TextAnchor.MiddleLeft); t.text = i.head; Top(t.rectTransform, 8, i.y + 6, 380, 26); i.rt = t.rectTransform; return; }
            if (i.tail == null) { var t = Look.Words(_content, "Nobody", 20, Look.Ink, TextAnchor.MiddleLeft); t.text = i.name; Top(t.rectTransform, 10, i.y, 390, 30); i.rt = t.rectTransform; return; }
            var p = Look.Panel(_content, "Row", Look.Row); var r = i.rt = p.rectTransform; r.anchorMin = new Vector2(0, 1); r.anchorMax = new Vector2(1, 1); r.pivot = new Vector2(0.5f, 1); r.anchoredPosition = new Vector2(0, -i.y); r.sizeDelta = new Vector2(0, 44);
            if (i.click != null) Press(p, Look.Row, i.click);
            i.x = 12;
            if (i.icon != null) { var im = new GameObject("Mark", typeof(RectTransform)).AddComponent<Image>(); im.transform.SetParent(r, false); im.sprite = ToastArt.Get(i.icon); im.color = i.tint; im.raycastTarget = false; Top(im.rectTransform, 11, 10, 24, 24); i.x = 44; }
            float right = 6;
            if (i.acts != null)
                for (int k = i.acts.Count - 1; k >= 0; k--)
                {
                    var (word, act) = i.acts[k]; float w = 26 + word.Length * 11.5f;
                    var bp = Look.Panel(r, word, Look.Tile); var br = bp.rectTransform; br.anchorMin = br.anchorMax = new Vector2(1, 0.5f); br.pivot = new Vector2(1, 0.5f); br.anchoredPosition = new Vector2(-right, 0); br.sizeDelta = new Vector2(w, 34);
                    var bt = Look.Words(br, "Word", 19, Look.Bright); bt.text = word; bt.rectTransform.anchorMin = Vector2.zero; bt.rectTransform.anchorMax = Vector2.one; bt.rectTransform.offsetMin = bt.rectTransform.offsetMax = Vector2.zero;
                    Press(bp, Look.Tile, act); right += w + 6;
                }
            i.right = right;
            var tt = i.far = Look.Words(r, "Far", 19, Look.Faint, TextAnchor.MiddleRight); tt.rectTransform.anchorMin = tt.rectTransform.anchorMax = new Vector2(1, 0.5f); tt.rectTransform.pivot = new Vector2(1, 0.5f); tt.rectTransform.anchoredPosition = new Vector2(-right - 4, 0); tt.rectTransform.sizeDelta = new Vector2(150, 30);
            tt.horizontalOverflow = HorizontalWrapMode.Overflow;
            var nt = i.words = Look.Words(r, "Name", 21, Look.Bright, TextAnchor.MiddleLeft); nt.text = i.name; nt.horizontalOverflow = HorizontalWrapMode.Wrap; nt.verticalOverflow = VerticalWrapMode.Truncate;
            nt.rectTransform.anchorMin = new Vector2(0, 0); nt.rectTransform.anchorMax = new Vector2(1, 1); nt.rectTransform.offsetMin = new Vector2(i.x, 4); nt.resizeTextForBestFit = true; nt.resizeTextMinSize = 14; nt.resizeTextMaxSize = 21;
            i.said = null; Tail(i);
        }

        void Close()
        {
            if (_open == this) _open = null; _shut = Time.frameCount; Waypoints.Changed -= Stale;
            if (_me != null) { _me.inputCaptured = false; Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
            Destroy(gameObject);
        }
        void OnDestroy() { if (_open == this) _open = null; Waypoints.Changed -= Stale; if (_v != null) _v.Tile.Drop(); }
    }
}
