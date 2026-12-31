using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Together.Avatars;
using Together.Build;
using Together.Net;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Together.UI
{
    /// <summary>
    /// The host's people, made and changed: the one being worked on stands on a turntable in the middle (drag to turn
    /// them, the wheel comes closer); picture tiles down the left choose what about them is on the right (who they
    /// are, their looks, voice, home, work, day, and what they say by themselves); the street's people are along the
    /// bottom with a tile for somebody new. Nothing is kept until Save.
    /// Opened for a place ("store", "plot:plot4"), it is about who lives and works there.
    /// </summary>
    public partial class PeopleScreen : MonoBehaviour
    {
        static PeopleScreen _open;
        static int _shut = -10;
        public static bool IsOpen => _open != null || Time.frameCount - _shut <= 1;
        public static PeopleScreen Now => _open;

        const int Layer = 31;
        static readonly Vector3 Corner = new Vector3(60f, -900f, 0);      // (out of the world, and away from the inventory's own corner)
        static readonly (string key, string word)[] Tabs = { ("who", "Who"), ("looks", "Looks"), ("voice", "Voice"), ("home", "Home"), ("work", "Work"), ("day", "Day"), ("lines", "Lines") };

        string _place;                       // the place this visit is about (null: everyone)
        NpcData _draft; string _kept; bool _new;      // the one on the stand, what they were when last saved, and whether they exist yet
        readonly Dictionary<string, PlaceHours> _hours = new Dictionary<string, PlaceHours>();      // places' hours as changed here, by place
        readonly Dictionary<string, string> _hoursKept = new Dictionary<string, string>();
        string _tab = "who", _moment = "hello", _sure, _note; float _noteUntil, _sureUntil;
        Action _after;                       // what was wanted when there were changes to keep or drop first

        RectTransform _root, _tiles, _panel, _strip, _bar, _here;
        Text _name, _under, _standNote, _title, _noteText;
        RawImage _view; Camera _cam, _snap; RenderTexture _tex; Light _key, _rim; Transform _turn;
        AvatarBody _body; string _bodyOf, _want; bool _asking; float _polled, _yaw = 180f, _zoom = 1f, _tall = 1.6f, _rise;
        Player.FirstPersonController _me; bool _wasCaptured; CursorLockMode _wasLock; bool _wasVisible;
        AudioSource _ear;

        public static void Open(string place)
        {
            if (_open != null || NetGame.Headless) return;
            if (!NpcDoc.Decides) { Toasts.Say("people", "The people of the street are the host's to make and change."); return; }
            _open = new GameObject("People screen").AddComponent<PeopleScreen>();
            _open._place = string.IsNullOrEmpty(place) ? null : place;
            _open.Make();
        }

        public static void Shut() { if (_open != null) _open.Close(); }

        // ------------------------------------------------------------------ putting it together

        void Make()
        {
            _me = Media.Radio.LocalPlayer();
            if (_me != null) { _wasCaptured = _me.inputCaptured; _me.inputCaptured = true; }
            _wasLock = Cursor.lockState; _wasVisible = Cursor.visible; Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            var canvas = gameObject.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 130;
            var sc = gameObject.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            gameObject.AddComponent<GraphicRaycaster>();
            if (FindFirstObjectByType<EventSystem>() == null) { var es = new GameObject("EventSystem"); es.AddComponent<EventSystem>(); es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>(); }
            _ear = gameObject.AddComponent<AudioSource>(); Together.World.DeepEcho.Dry(_ear); _ear.spatialBlend = 0; _ear.playOnAwake = false;

            var back = Img(transform, "Back", new Color(Look.Deep.r * 0.72f, Look.Deep.g * 0.72f, Look.Deep.b * 0.72f, 1f), null, true); Fill(back.rectTransform);
            var pattern = new GameObject("Pattern", typeof(RectTransform)).AddComponent<RawImage>(); pattern.transform.SetParent(transform, false); Fill(pattern.rectTransform);
            pattern.texture = MenuArt.Pattern; pattern.color = new Color(1, 1, 1, 0.05f); pattern.raycastTarget = false; pattern.uvRect = new Rect(0, 0, 12, 6.75f);

            _root = Rect(transform, "Root"); _root.anchorMin = _root.anchorMax = _root.pivot = new Vector2(0.5f, 0.5f); _root.sizeDelta = new Vector2(1920, 1080);
            _title = Say(_root, "", 54, Ink, TextAnchor.MiddleLeft, 60, 26, 1300, 72);
            Press(_root, "DONE", 1700, 34, 160, 58, Soft, () => Leave(Close), 24);

            _tiles = Box(_root, "Tiles", 60, 122, 156, 770);

            // the stand, in its own light
            var glow = Img(_root, "Glow", new Color(0.95f, 0.45f, 0.75f, 0.17f), Glow()); Place(glow.rectTransform, 250, 150, 780, 760);
            _view = new GameObject("Stand", typeof(RectTransform)).AddComponent<RawImage>(); _view.transform.SetParent(_root, false); Place(_view.rectTransform, 240, 112, 800, 700);
            var drag = _view.gameObject.AddComponent<EventTrigger>(); var en = new EventTrigger.Entry { eventID = EventTriggerType.Drag };
            en.callback.AddListener(d => { _yaw -= ((PointerEventData)d).delta.x * 0.45f; }); drag.triggers.Add(en);
            var sw = new EventTrigger.Entry { eventID = EventTriggerType.Scroll };
            sw.callback.AddListener(d => { _zoom = Mathf.Clamp01(_zoom - ((PointerEventData)d).scrollDelta.y * 0.12f); }); drag.triggers.Add(sw);
            _standNote = Say(_root, "", 26, Faint, TextAnchor.MiddleCenter, 340, 400, 600, 120); _standNote.verticalOverflow = VerticalWrapMode.Overflow;
            _name = Say(_root, "", 50, Ink, TextAnchor.MiddleCenter, 240, 112, 800, 66);
            _under = Say(_root, "", 22, Faint, TextAnchor.MiddleCenter, 240, 174, 800, 32);
            _here = Box(_root, "Here", 240, 212, 800, 44);
            _bar = Box(_root, "Bar", 240, 818, 800, 64);
            _noteText = Say(_root, "", 21, Gold, TextAnchor.MiddleCenter, 240, 780, 800, 32);

            Look.Panel(_root, "Panel", Look.Solid); var pr = (RectTransform)_root.Find("Panel"); Place(pr, 1070, 112, 790, 770);
            _panel = Box(pr, "Inside", 30, 22, 730, 726);

            Look.Panel(_root, "Shelf", Look.Deep); var sr = (RectTransform)_root.Find("Shelf"); Place(sr, 60, 896, 1800, 166);
            _strip = Box(sr, "Inside", 14, 10, 1772, 146);

            Stage();
            NpcDoc.Changed += Strip;

            // who to begin with: someone of this place, else the first of everyone, else somebody new
            var first = NpcDoc.All.FirstOrDefault(p => _place != null && (p.work == _place || p.home == _place)) ?? NpcDoc.All.FirstOrDefault();
            if (first != null) Take(first); else Fresh(null);
        }

        void Stage()
        {
            _tex = new RenderTexture(1200, 1050, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            Camera Cam(string n)
            {
                var go = new GameObject(n); go.transform.SetParent(transform, false);
                var c = go.AddComponent<Camera>(); c.cullingMask = 1 << Layer; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(0, 0, 0, 0); c.fieldOfView = 28; c.allowHDR = false;
                go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().renderPostProcessing = false;
                return c;
            }
            _cam = Cam("People camera"); _cam.targetTexture = _tex; _view.texture = _tex;
            _snap = Cam("Portrait camera"); _snap.enabled = false; _snap.fieldOfView = 24;
            Light L(string n, Vector3 e, Color c, float i) { var l = new GameObject(n).AddComponent<Light>(); l.transform.SetParent(transform, false); l.transform.rotation = Quaternion.Euler(e); l.type = LightType.Directional; l.color = c; l.intensity = i; l.cullingMask = 1 << Layer; l.shadows = LightShadows.None; return l; }
            _key = L("Key", new Vector3(28, 20, 0), new Color(1f, 0.96f, 0.92f), 1.25f); _rim = L("Rim", new Vector3(18, 205, 0), new Color(1f, 0.60f, 0.84f), 0.9f);
            foreach (var cam in Camera.allCameras) if (cam != _cam && cam != _snap) cam.cullingMask &= ~(1 << Layer);

            // the turntable: a low round stand with a pale rim and studs that show it turning
            _turn = new GameObject("People turntable").transform; _turn.position = Corner;
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            Material M(Color c) { var m = new Material(lit); m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", 0.35f); return m; }
            var round = Round(96);
            GameObject Piece(PrimitiveType kind, Vector3 at, Vector3 size, Material m)
            {
                var g = GameObject.CreatePrimitive(kind); Destroy(g.GetComponent<Collider>()); g.layer = Layer; g.transform.SetParent(_turn, false);
                if (kind == PrimitiveType.Cylinder) g.GetComponent<MeshFilter>().sharedMesh = round;
                g.transform.localPosition = at; g.transform.localScale = size; g.GetComponent<Renderer>().sharedMaterial = m;
                return g;
            }
            var plum = M(new Color(0.42f, 0.17f, 0.40f)); var pale = M(new Color(1f, 0.62f, 0.82f));
            Piece(PrimitiveType.Cylinder, new Vector3(0, -0.03f, 0), new Vector3(1.24f, 0.03f, 1.24f), plum);
            Piece(PrimitiveType.Cylinder, new Vector3(0, -0.075f, 0), new Vector3(1.36f, 0.025f, 1.36f), pale);
            for (int i = 0; i < 16; i++) { float a = i * Mathf.PI / 8f; Piece(PrimitiveType.Sphere, new Vector3(Mathf.Cos(a) * 0.565f, -0.002f, Mathf.Sin(a) * 0.565f), Vector3.one * 0.034f, pale); }
        }

        /// <summary>A drum as Unity's own cylinder is (half a metre across the radius, two high) but with enough sides to be round.</summary>
        static Mesh Round(int n)
        {
            var v = new List<Vector3>(); var nm = new List<Vector3>(); var tri = new List<int>();
            for (int cap = 0; cap < 2; cap++)
            {
                float y = cap == 0 ? 1f : -1f; int c = v.Count; v.Add(new Vector3(0, y, 0)); nm.Add(Vector3.up * y);
                for (int i = 0; i < n; i++) { float a = i * 2f * Mathf.PI / n; v.Add(new Vector3(Mathf.Cos(a) * 0.5f, y, Mathf.Sin(a) * 0.5f)); nm.Add(Vector3.up * y); }
                for (int i = 0; i < n; i++) { int p = c + 1 + i, q = c + 1 + (i + 1) % n; if (cap == 0) { tri.Add(c); tri.Add(q); tri.Add(p); } else { tri.Add(c); tri.Add(p); tri.Add(q); } }
            }
            int s0 = v.Count;
            for (int i = 0; i <= n; i++) { float a = i * 2f * Mathf.PI / n; var r = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); v.Add(r * 0.5f + Vector3.up); nm.Add(r); v.Add(r * 0.5f - Vector3.up); nm.Add(r); }
            for (int i = 0; i < n; i++) { int p = s0 + i * 2; tri.Add(p); tri.Add(p + 2); tri.Add(p + 1); tri.Add(p + 1); tri.Add(p + 2); tri.Add(p + 3); }
            var m = new Mesh { name = "People stand" }; m.SetVertices(v); m.SetNormals(nm); m.SetTriangles(tri, 0); m.RecalculateBounds();
            return m;
        }

        // ------------------------------------------------------------------ who is on the stand

        static string Json(object o) => JsonConvert.SerializeObject(o);
        /// <summary>Everything about them that is the host's to change (their body's fingerprint is worked out, not chosen).</summary>
        static string Sig(NpcData d) { var c = d.Clone(); c.look = ""; foreach (var k in c.lines.Keys.ToList()) c.lines[k] = c.lines[k].Where(l => !string.IsNullOrWhiteSpace(l)).ToList(); return Json(c); }
        bool Changed => _draft != null && (Sig(_draft) != _kept || _hours.Any(h => Json(h.Value) != _hoursKept[h.Key]));

        /// <summary>One of the street's people onto the stand (a copy: they themselves change only on Save).</summary>
        void Take(NpcData p)
        {
            _draft = p.Clone(); _draft.lines ??= new Dictionary<string, List<string>>(); _kept = Sig(_draft); _new = false; _hours.Clear(); _hoursKept.Clear(); _sure = null;
            All();
        }

        /// <summary>Somebody new, not on the street until Save. where: "home" or "work", for a screen that is about a place.</summary>
        void Fresh(string where)
        {
            if (NpcDoc.All.Count >= NpcDoc.Most) { Note($"The street is full: {NpcDoc.Most} people is the most there can be."); return; }
            string[] names = { "Ada", "Tom", "Mina", "Leo", "Iris", "Sam", "Nora", "Felix", "Ruth", "Otto", "Lena", "Hugo", "Wren", "Cal", "Juno", "Abel", "Dot", "Ezra", "Faye", "Gus", "Hana", "Ivo", "Kit", "Lou", "Mabel", "Ned", "Opal", "Pip", "Rosa", "Theo" };
            var free = names.Where(n => NpcDoc.All.All(p => !string.Equals(p.name, n, StringComparison.OrdinalIgnoreCase))).ToList();
            _draft = new NpcData { name = free.Count > 0 ? free[UnityEngine.Random.Range(0, free.Count)] : "Neighbor " + (NpcDoc.All.Count + 1), lines = NpcDoc.StartingLines(), home = NpcDoc.Nearest };
            if (_place != null && where == "home") _draft.home = _place;
            if (_place != null && where == "work") { _draft.work = _place; _draft.job = _place == NpcDoc.Store ? NpcDoc.Jobs.Clerk : NpcDoc.Jobs.Indoors; }
            _kept = ""; _new = true; _hours.Clear(); _hoursKept.Clear(); _sure = null; _tab = "who";
            All();
        }

        /// <summary>Before going to somebody else or away: if this one has changes, they are kept or dropped first.</summary>
        void Leave(Action then)
        {
            if (!Changed) { then(); return; }
            _after = then; Bar();
        }

        void Save()
        {
            _draft.name = string.IsNullOrWhiteSpace(_draft.name) ? "Somebody" : _draft.name.Trim();
            var d = _draft.Clone();
            foreach (var k in d.lines.Keys.ToList()) d.lines[k] = d.lines[k].Where(l => !string.IsNullOrWhiteSpace(l)).Select(l => l.Trim()).ToList();
            d.title = (d.title ?? "").Trim(); d.about = (d.about ?? "").Trim();
            var live = NpcDoc.Get(d.id);
            if (live != null && live.avatar == d.avatar) d.look = live.look;       // (their body's fingerprint is the game's to work out, not this screen's)
            else if (_bodyOf != null && _wantOf == d.avatar) d.look = _bodyOf;
            foreach (var h in _hours.Values) NpcDoc.PutHours(JsonConvert.DeserializeObject<PlaceHours>(Json(h)));
            var kept = NpcDoc.Put(d);
            if (kept == null) { Note($"The street is full: {NpcDoc.Most} people is the most there can be."); return; }
            Note(_new ? $"{kept.name} has moved in." : $"{kept.name}: saved.");
            var then = _after; _after = null;
            Take(kept);
            then?.Invoke();
        }

        void Discard()
        {
            var then = _after; _after = null;
            var was = _new ? null : NpcDoc.Get(_draft.id);
            if (then != null) { _kept = Sig(_draft); _hours.Clear(); _hoursKept.Clear(); then(); return; }
            if (was != null) Take(was); else if (NpcDoc.All.Count > 0) Take(NpcDoc.All[0]); else Fresh(null);
        }

        /// <summary>For good: off the street, and what they remember with them.</summary>
        void MoveAway()
        {
            string id = _draft.id, name = _draft.name;
            if (!_new && !string.IsNullOrEmpty(id))
            {
                var body = Npc.Of(id); if (body != null) body.ForgetEverything();
                NpcDoc.Remove(id); NpcDoc.Commit();
            }
            Note($"{name} has moved away.");
            if (NpcDoc.All.Count > 0) Take(NpcDoc.All[0]); else Fresh(null);
        }

        void Note(string words) { _note = words; _noteUntil = Time.unscaledTime + 5f; if (_noteText != null) _noteText.text = words; }

        /// <summary>Something that can't be taken back is asked twice: the first click arms it for a few seconds.</summary>
        bool Sure(string what) { if (_sure == what && Time.unscaledTime < _sureUntil) { _sure = null; return true; } _sure = what; _sureUntil = Time.unscaledTime + 6f; return false; }

        // ------------------------------------------------------------------ what is shown

        /// <summary>Everything, after who is on the stand has changed.</summary>
        void All() { Titles(); Tiles(); Panel(); Bar(); Strip(); Body(); }

        /// <summary>After something about them was chosen (not typed): the panel is laid out again around it.</summary>
        void Touched() { Titles(); Panel(); Bar(); Body(); }

        void Titles()
        {
            _title.text = _place == null ? "People" : "People · " + Cap(NpcDoc.PlaceName(_place));
            if (_draft == null) return;
            _name.text = string.IsNullOrWhiteSpace(_draft.name) ? "Somebody" : _draft.name;
            string job = _draft.job == NpcDoc.Jobs.None ? "" : !string.IsNullOrWhiteSpace(_draft.title) ? _draft.title : NpcDoc.Jobs.Title(_draft.job);
            string home = _draft.home == NpcDoc.Nearest ? "lives near the store" : string.IsNullOrEmpty(_draft.home) ? "lives out of town" : "lives at " + NpcDoc.PlaceName(_draft.home);
            _under.text = (job.Length > 0 ? Cap(job) + " · " : "") + home + (_new ? " · not on the street yet" : "");
            Here();
        }

        static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        void Tiles()
        {
            Clear(_tiles);
            for (int i = 0; i < Tabs.Length; i++)
            {
                var (key, word) = Tabs[i]; bool on = key == _tab;
                var plate = Plate(_tiles, word, on ? Hot : Soft, 0, i * 110, 156, 102, true);
                var tap = plate.gameObject.AddComponent<Tap>(); tap.plate = plate; tap.rest = plate.color; tap.act = () => { _tab = key; _sure = null; Tiles(); Panel(); };
                if (on) { var edge = Plate(_tiles, "Chosen", Look.Edge, -4, i * 110 - 4, 164, 110); edge.transform.SetSiblingIndex(plate.transform.GetSiblingIndex()); }
                var pic = Img(plate.transform, "Picture", on ? Color.white : Look.Ink, Icon(key)); Place(pic.rectTransform, 48, 8, 60, 60);
                var t = Look.Words(plate.transform, "Word", 22, on ? Color.white : Look.Ink, TextAnchor.MiddleCenter); t.text = word; Place(t.rectTransform, 0, 68, 156, 30);
            }
        }

        /// <summary>Under the stand: a roll of the dice, and keeping or dropping what was changed.</summary>
        void Bar()
        {
            Clear(_bar);
            if (_draft == null) return;
            if (_after != null)
            {
                Say(_bar, $"Keep what you changed about {_draft.name}?", 24, Ink, TextAnchor.MiddleLeft, 0, 0, 380, 64).resizeTextForBestFit = true;
                Press(_bar, "SAVE", 390, 4, 130, 56, Hot, Save, 24);
                Press(_bar, "DROP IT", 530, 4, 130, 56, Soft, Discard, 22);
                Press(_bar, "BACK", 670, 4, 130, 56, Soft, () => { _after = null; Bar(); }, 22);
                return;
            }
            var dice = Press(_bar, "", 0, 4, 316, 56, Soft, Roll);
            var pic = Img(dice.transform, "Dice", Ink, Icon("dice")); Place(pic.rectTransform, 12, 4, 48, 48);
            var dt = Look.Words(dice.transform, "Word", 22, Ink, TextAnchor.MiddleLeft); dt.text = "SOMEBODY AT RANDOM"; Place(dt.rectTransform, 66, 0, 240, 56); dt.horizontalOverflow = HorizontalWrapMode.Overflow; dt.fontSize = 19;
            bool ch = Changed;
            Press(_bar, _new ? "MOVE THEM IN" : "SAVE", 570, 4, 230, 56, ch ? Hot : Soft, Save, 24, !ch);
            if (!_new) Press(_bar, "UNDO CHANGES", 350, 4, 210, 56, Soft, Discard, 21, !ch);
            else Press(_bar, "NEVER MIND", 350, 4, 210, 56, Soft, Discard, 21, NpcDoc.All.Count == 0);
        }

        // ------------------------------------------------------------------ the street's people, along the bottom

        readonly Dictionary<string, RenderTexture> _faces = new Dictionary<string, RenderTexture>();
        readonly Dictionary<string, RawImage> _faceOn = new Dictionary<string, RawImage>();
        Wheel _shelf; float _shelfAt;

        void Strip()
        {
            if (this == null || _strip == null) return;
            if (_shelf != null) _shelfAt = _shelf.at;
            Clear(_strip); _faceOn.Clear();
            var win = Window(_strip, 0, 0, 1772, 146, true); _shelf = win;
            var people = NpcDoc.All.ToList();
            if (_place != null) people = people.OrderBy(p => p.work == _place || p.home == _place ? 0 : 1).ToList();
            float x = 0;
            foreach (var p in people)
            {
                bool on = _draft != null && !_new && p.id == _draft.id, here = _place == null || p.work == _place || p.home == _place;
                var tile = Plate(win.inside, p.name, on ? Hot : here ? Look.Row : new Color(Look.Row.r, Look.Row.g, Look.Row.b, 0.38f), x, 0, 136, 146, true);
                var who = p; var tap = tile.gameObject.AddComponent<Tap>(); tap.plate = tile; tap.rest = tile.color; tap.act = () => Leave(() => Take(NpcDoc.Get(who.id) ?? who));
                var hole = Img(tile.transform, "Face", Well, Disc()); Place(hole.rectTransform, 30, 8, 76, 76); hole.gameObject.AddComponent<Mask>().showMaskGraphic = true;
                var letter = Look.Words(hole.transform, "Letter", 40, Look.Ink, TextAnchor.MiddleCenter); letter.text = p.name.Substring(0, 1).ToUpperInvariant(); Fill(letter.rectTransform);
                var face = new GameObject("Portrait", typeof(RectTransform)).AddComponent<RawImage>(); face.transform.SetParent(hole.transform, false); Fill(face.rectTransform); face.raycastTarget = false;
                string key = p.look + "|" + p.tint;
                if (_faces.TryGetValue(key, out var had) && had != null) { face.texture = had; letter.enabled = false; } else { face.enabled = false; _faceOn[p.id] = face; }
                var nm = Look.Words(tile.transform, "Name", 21, on ? Color.white : Ink, TextAnchor.MiddleCenter); nm.text = p.name; Place(nm.rectTransform, 4, 86, 128, 28); nm.resizeTextForBestFit = true; nm.resizeTextMaxSize = 21; nm.resizeTextMinSize = 12; nm.verticalOverflow = VerticalWrapMode.Truncate;
                string does = p.job == NpcDoc.Jobs.None ? "at home" : !string.IsNullOrWhiteSpace(p.title) ? p.title : NpcDoc.Jobs.Title(p.job);
                if (_place != null && here) does = p.work == _place && p.home == _place ? "lives and works here" : p.work == _place ? "works here" : "lives here";
                var jb = Look.Words(tile.transform, "Does", 16, on ? Color.white : Faint, TextAnchor.MiddleCenter); jb.text = does; Place(jb.rectTransform, 4, 114, 128, 24); jb.resizeTextForBestFit = true; jb.resizeTextMaxSize = 16; jb.resizeTextMinSize = 11; jb.verticalOverflow = VerticalWrapMode.Truncate;
                x += 144;
            }
            // somebody new (for a place: somebody new who works there, and, if it is a house, who lives there)
            void Plus(string words, string where)
            {
                bool on = _new && (where == null || (where == "work" ? _draft.work == _place : _draft.home == _place));
                var tile = Plate(win.inside, words, on ? Hot : Soft, x, 0, 136, 146, true);
                var tap = tile.gameObject.AddComponent<Tap>(); tap.plate = tile; tap.rest = tile.color; tap.act = () => Leave(() => Fresh(where));
                var pic = Img(tile.transform, "Plus", Ink, Icon("plus")); Place(pic.rectTransform, 38, 14, 60, 60);
                var t = Look.Words(tile.transform, "Words", 18, Ink, TextAnchor.MiddleCenter); t.text = words; Place(t.rectTransform, 6, 82, 124, 58);
                x += 144;
            }
            if (_place == null) Plus("New person", null);
            else { Plus("New, works here", "work"); if (_place != NpcDoc.Store) Plus("New, lives here", "home"); }
            win.tall = x; win.Go(_shelfAt);
            if (_facing == null) _facing = StartCoroutine(Faces());
        }

        Coroutine _facing;

        /// <summary>Their faces, one at a time, for the tiles: each body is stood out of sight for a moment and looked at.</summary>
        IEnumerator Faces()
        {
            yield return null;
            var tried = new Dictionary<string, float>();
            while (true)
            {
                var p = NpcDoc.All.FirstOrDefault(q => !string.IsNullOrEmpty(q.look) && !_faces.ContainsKey(q.look + "|" + q.tint) && (!tried.TryGetValue(q.look, out float t) || Time.unscaledTime - t < 25f));
                if (p == null) { yield return new WaitForSecondsRealtime(1f); continue; }
                string key = p.look + "|" + p.tint;
                if (!tried.ContainsKey(p.look)) tried[p.look] = Time.unscaledTime;
                var body = Restaurant.Looks.BodyFor(p.look, "portrait", true);
                if (body == null) { yield return new WaitForSecondsRealtime(0.4f); continue; }
                body.transform.SetPositionAndRotation(Corner + new Vector3(30, 0, 0), Quaternion.identity); body.transform.localScale = Vector3.one; body.gameObject.SetActive(true);
                foreach (var t in body.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
                Npc.TintBody(body.gameObject, p.tint);
                yield return null; yield return null;
                var head = body.Animator != null ? body.Animator.GetBoneTransform(HumanBodyBones.Head) : null;
                Vector3 at = head != null ? head.position + Vector3.up * 0.07f : body.transform.position + Vector3.up * 1.45f;
                var rt = new RenderTexture(192, 192, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                _snap.transform.position = at + body.transform.forward * 1.05f; _snap.transform.LookAt(at); _snap.nearClipPlane = 0.05f; _snap.farClipPlane = 4f;
                _snap.targetTexture = rt; _snap.Render(); _snap.targetTexture = null;
                Destroy(body.gameObject);
                _faces[key] = rt;
                foreach (var q in NpcDoc.All) if (q.look + "|" + q.tint == key && _faceOn.TryGetValue(q.id, out var img) && img != null) { img.texture = rt; img.enabled = true; var l = img.transform.parent.Find("Letter"); if (l != null) l.GetComponent<Text>().enabled = false; }
            }
        }

        // ------------------------------------------------------------------ their body on the stand

        string _wantOf;

        /// <summary>The body the one on the stand wears: read from their file (once), a copy of it stood on the turntable.</summary>
        async void Body()
        {
            if (_draft == null) return;
            string file = _draft.avatar ?? "";
            if (file != _wantOf)
            {
                _wantOf = file; _want = null; _bodyOf = null;
                if (_body != null) { Destroy(_body.gameObject); _body = null; }
                if (file.Length == 0 || !File.Exists(file)) { _standNote.text = file.Length == 0 ? "No body yet.\nChoose a .vrm file under Looks." : "Their .vrm file isn't where it was.\nChoose it again under Looks."; return; }
                _standNote.text = "Fetching their body…";
                string hash = await Restaurant.Looks.Register(file);
                if (this == null || _wantOf != file) return;
                if (string.IsNullOrEmpty(hash)) { _standNote.text = "That file couldn't be read as a body."; return; }
                _want = hash; _draft.look = hash;
                _asked = Time.unscaledTime;
            }
            Dress();
        }

        float _asked;

        void Dress()
        {
            if (_body == null) return;
            _body.transform.localScale = Vector3.one * Mathf.Clamp(_draft.size, 0.6f, 1.4f);
            Npc.TintBody(_body.gameObject, _draft.tint);
        }

        void Fetch()
        {
            if (_body != null || _want == null || Time.unscaledTime - _polled < 0.25f) return;
            _polled = Time.unscaledTime;
            var body = Restaurant.Looks.BodyFor(_want, "on the stand", true);
            if (body == null) { if (Time.unscaledTime - _asked > 30f) _standNote.text = "That file couldn't be read as a body."; return; }
            body.transform.SetParent(_turn, false); body.transform.localPosition = Vector3.zero; body.transform.localRotation = Quaternion.identity; body.gameObject.SetActive(true);
            foreach (var t in body.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
            _body = body; _bodyOf = _want; _standNote.text = ""; _rise = 0f;
            var head = body.Animator != null ? body.Animator.GetBoneTransform(HumanBodyBones.Head) : null;
            _tall = head != null ? Mathf.Clamp((head.position.y - _turn.position.y) / Mathf.Max(0.01f, body.transform.lossyScale.y) + 0.16f, 0.6f, 2.4f) : 1.6f;
            Dress();
        }

        // ------------------------------------------------------------------ every frame

        void Update()
        {
            using var tookHere = Hitches.Took("screens on top");
            if (_me != null) _me.inputCaptured = true;
            if (Cursor.lockState != CursorLockMode.None) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
            var kb = Keyboard.current;
            bool typing = EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null && EventSystem.current.currentSelectedGameObject.GetComponent<InputField>() is InputField f && f.isFocused;
            if (kb != null && kb.escapeKey.wasPressedThisFrame && !typing && Time.frameCount > _born + 1)
            {
                if (_after != null) { _after = null; Bar(); } else Leave(Close);
                if (_open != this) return;
            }
            if (_noteText != null && _note != null && Time.unscaledTime > _noteUntil) { _note = null; _noteText.text = ""; }
            if (_sure != null && Time.unscaledTime > _sureUntil) { _sure = null; Panel(); }
            Fetch();
            float dt = Time.unscaledDeltaTime;
            _rise = Mathf.MoveTowards(_rise, 1f, dt * 3f); float ease = 1f - Mathf.Pow(1f - _rise, 3f);
            _turn.rotation = Quaternion.Euler(0, _yaw, 0);
            if (_body != null) { _body.speed = 0; _body.seated = false; _body.transform.localScale = Vector3.one * Mathf.Clamp(_draft.size, 0.6f, 1.4f) * Mathf.Lerp(0.9f, 1f, ease); }
            float high = _tall * (_draft != null ? Mathf.Clamp(_draft.size, 0.6f, 1.4f) : 1f);
            float lookY = Mathf.Lerp(high * 0.93f, high * 0.60f, _zoom), far = Mathf.Lerp(high * 0.95f, Mathf.Max(high, 1.2f) * 2.95f, _zoom);
            _cam.transform.position = Corner + new Vector3(0, lookY + 0.05f, -far); _cam.transform.rotation = Quaternion.Euler(1.2f, 0, 0);
            _cam.nearClipPlane = 0.05f; _cam.farClipPlane = far + 6f;
        }

        int _born; void Awake() { _born = Time.frameCount; }

        void Close()
        {
            if (_open == this) _open = null; _shut = Time.frameCount;
            NpcDoc.Changed -= Strip;
            if (_me != null) _me.inputCaptured = _wasCaptured;
            Cursor.lockState = _wasLock; Cursor.visible = _wasVisible;
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (_open == this) _open = null; NpcDoc.Changed -= Strip;
            if (_turn != null) Destroy(_turn.gameObject);
            if (_cam != null) _cam.targetTexture = null; if (_snap != null) _snap.targetTexture = null;
            if (_tex != null) { _tex.Release(); Destroy(_tex); }
            foreach (var f in _faces.Values) if (f != null) { f.Release(); Destroy(f); }
        }

        /// <summary>For checking, in a game with no window: the screen drawn into a picture file (through a camera of
        /// its own, since there is no display to take a picture of).</summary>
        public IEnumerator ShotForTest(string path)
        {
            var canvas = GetComponent<Canvas>();
            var go = new GameObject("People shot camera"); var cam = go.AddComponent<Camera>();
            cam.cullingMask = 1 << 5; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; cam.orthographic = true; cam.transform.position = new Vector3(0, -2000f, 0); cam.allowHDR = false;
            go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().renderPostProcessing = false;
            var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32); cam.targetTexture = rt;
            foreach (var t in GetComponentsInChildren<Transform>(true)) if (t.GetComponent<Camera>() == null && t.GetComponent<Light>() == null) t.gameObject.layer = 5;
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 5f;
            yield return null; yield return null;
            // (a game with no window draws nothing by itself: each camera is asked)
            Canvas.ForceUpdateCanvases(); _cam.Render(); cam.Render();
            var was = RenderTexture.active; RenderTexture.active = rt;
            var tx = new Texture2D(1920, 1080, TextureFormat.RGB24, false); tx.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tx.Apply();
            RenderTexture.active = was;
            try { File.WriteAllBytes(path, tx.EncodeToJPG(82)); } catch (Exception e) { Debug.LogWarning("[People] couldn't write a picture: " + e.Message); }
            Destroy(tx);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.worldCamera = null; canvas.sortingOrder = 130;
            foreach (var t in GetComponentsInChildren<Transform>(true)) if (t.gameObject.layer == 5) t.gameObject.layer = 0;
            cam.targetTexture = null; Destroy(go); rt.Release(); Destroy(rt);
        }

        /// <summary>For checking: what is on the screen.</summary>
        public string Report() => $"{(_place ?? "everyone")}: on the stand {(_draft != null ? _draft.name : "nobody")}{(_new ? " (new)" : "")}, tab {_tab}, body {(_body != null ? "there" : "not there")}, {_strip.GetComponentsInChildren<Tap>(true).Length} tiles on the shelf, changed {Changed}";
        public bool HasBody => _body != null;
        public NpcData Draft => _draft;
        public void ForTest(string what, string arg = null)
        {
            switch (what)
            {
                case "tab": _tab = arg; Tiles(); Panel(); break;
                case "new": Fresh(arg); break;
                case "roll": Roll(); break;
                case "save": Save(); break;
                case "take": var p = NpcDoc.All.FirstOrDefault(x => x.name == arg); if (p != null) Take(p); break;
                case "away": MoveAway(); break;
                case "touched": Touched(); break;
            }
        }
    }
}
