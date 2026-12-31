using System;
using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Net;
using Together.Player;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Together.UI
{
    /// <summary>What I have with me, over the game: my things down the left, the one I'm on large on the right as the real
    /// thing, turning; the mouse turns it, the wheel brings it nearer. Eat it, wear it, take it out, put away what I hold.</summary>
    public class InventoryMenu : MonoBehaviour
    {
        static InventoryMenu _open;
        static int _shut = -10;
        public static bool IsOpen => _open != null || Time.frameCount - _shut <= 1;
        public static InventoryMenu Now => _open;

        const int Layer = 31;
        static readonly Vector3 Corner = new Vector3(0, -900f, 0);
        static readonly Color Ink = Look.Bright, Faint = Look.Faint, Hot = Look.Hot, Soft = Look.Plate, Gold = new Color(1f, 0.79f, 0.30f);

        class Row { public string kind; public int at; public Placed placed; public Inventory.Entry e; public Image back, tail; public Text name; public RectTransform r; }

        FirstPersonController _me; Font _font;
        readonly List<Row> _rows = new List<Row>(); int _on;
        RectTransform _list, _buttons; Text _count, _title, _about, _note; RawImage _view; Image _dots;
        Camera _cam; RenderTexture _tex; Light _key, _rim; Transform _turn; GameObject _model; float _yaw, _pitch, _zoom = 1f, _far = 1f, _touched = -9f, _rise;
        readonly List<(string word, string key, Action act)> _acts = new List<(string, string, Action)>();
        static Sprite _glow, _fade, _comet;

        public static void Open()
        {
            if (_open != null || NetGame.Headless) return;
            var me = Media.Radio.LocalPlayer(); if (me == null) return;
            _open = new GameObject("Inventory").AddComponent<InventoryMenu>();
            _open._me = me; _open.Make();
        }
        public static void Shut() { if (_open != null) _open.Close(); }

        // ------------------------------------------------------------------ putting it together

        void Make()
        {
            _me.inputCaptured = true; Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            _font = Resources.Load<Font>("Fredoka") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var canvas = gameObject.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 94;
            var sc = gameObject.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 1f;
            gameObject.AddComponent<GraphicRaycaster>();
            if (FindFirstObjectByType<EventSystem>() == null) { var es = new GameObject("EventSystem"); es.AddComponent<EventSystem>(); es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>(); }

            var dim = Img(transform, "Dim", new Color(Look.Shade.r, Look.Shade.g, Look.Shade.b, 0.5f), null); Fill(dim.rectTransform);
            var side = Img(transform, "Side", Look.Deep, Fade()); side.rectTransform.anchorMin = Vector2.zero; side.rectTransform.anchorMax = new Vector2(0, 1); side.rectTransform.pivot = new Vector2(0, 0.5f); side.rectTransform.sizeDelta = new Vector2(980, 0); side.raycastTarget = false;

            var left = Rect(transform, "Left"); left.anchorMin = left.anchorMax = left.pivot = new Vector2(0, 0.5f); left.anchoredPosition = new Vector2(86, 0); left.sizeDelta = new Vector2(640, 1000);
            var t = Txt(left, "Inventory", 62, TextAnchor.MiddleLeft); Place(t.rectTransform, 0, 10, 420, 80);
            _count = Txt(left, "", 26, TextAnchor.MiddleRight); _count.color = Faint; Place(_count.rectTransform, 400, 30, 200, 50);
            _list = Rect(left, "List"); Place(_list, 0, 112, 640, 830);

            // the thing itself, in its own light
            var right = Rect(transform, "Right"); right.anchorMin = new Vector2(0.5f, 0.5f); right.anchorMax = new Vector2(0.5f, 0.5f); right.anchoredPosition = new Vector2(390, 0); right.sizeDelta = new Vector2(1000, 1000);
            var glow = Img(right, "Glow", new Color(0.95f, 0.45f, 0.75f, 0.20f), Glow()); Place(glow.rectTransform, 50, -20, 900, 800); glow.raycastTarget = false;
            _view = new GameObject("Thing").AddComponent<RawImage>(); _view.transform.SetParent(right, false); Place(_view.rectTransform, 100, 0, 800, 720);
            var drag = _view.gameObject.AddComponent<EventTrigger>(); var en = new EventTrigger.Entry { eventID = EventTriggerType.Drag };
            en.callback.AddListener(d => { var p = (PointerEventData)d; _yaw -= p.delta.x * 0.45f; _pitch = Mathf.Clamp(_pitch + p.delta.y * 0.35f, -80f, 80f); _touched = Time.unscaledTime; }); drag.triggers.Add(en);
            _title = Txt(right, "", 50, TextAnchor.MiddleCenter); Place(_title.rectTransform, 0, 716, 1000, 66);
            _about = Txt(right, "", 26, TextAnchor.UpperCenter); _about.color = Faint; Place(_about.rectTransform, 120, 784, 760, 70);
            _buttons = Rect(right, "Buttons"); Place(_buttons, 0, 862, 1000, 64);
            _note = Txt(right, "", 24, TextAnchor.MiddleCenter); _note.color = Gold; Place(_note.rectTransform, 0, 936, 1000, 40);
            Stage(); Fill();
            Inventory.Changed += Fill;
        }

        void Stage()
        {
            _tex = new RenderTexture(1000, 900, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var go = new GameObject("Inventory camera"); go.transform.SetParent(transform, false); go.transform.SetPositionAndRotation(Corner + new Vector3(0, 0, -3), Quaternion.identity);
            _cam = go.AddComponent<Camera>(); _cam.cullingMask = 1 << Layer; _cam.clearFlags = CameraClearFlags.SolidColor; _cam.backgroundColor = new Color(0, 0, 0, 0); _cam.fieldOfView = 28; _cam.targetTexture = _tex; _cam.nearClipPlane = 0.01f; _cam.useOcclusionCulling = false;
            var data = go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); data.renderPostProcessing = false;
            _view.texture = _tex;
            Light L(string n, Vector3 e, Color c, float i) { var l = new GameObject(n).AddComponent<Light>(); l.transform.SetParent(transform, false); l.transform.rotation = Quaternion.Euler(e); l.type = LightType.Directional; l.color = c; l.intensity = i; l.cullingMask = 1 << Layer; return l; }
            _key = L("Key", new Vector3(35, 25, 0), new Color(1f, 0.95f, 0.90f), 1.5f); _rim = L("Rim", new Vector3(15, 205, 0), new Color(1f, 0.55f, 0.82f), 1.1f);
            foreach (var cam in Camera.allCameras) if (cam != _cam) cam.cullingMask &= ~(1 << Layer);
            _turn = new GameObject("Turn").transform; _turn.position = Corner;
        }

        // ------------------------------------------------------------------ the list

        void Fill()
        {
            if (this == null) return;
            string was = _rows.Count > _on && _on >= 0 ? _rows[_on].kind + _rows[_on].at : null;
            foreach (Transform c in _list) Destroy(c.gameObject); _rows.Clear(); float y = 0;
            var all = Inventory.All; _count.text = all.Count == 0 ? "empty" : $"{all.Count} of {Inventory.Most}";
            var tr = Trade.Mine;
            for (int i = 0; i < all.Count; i++) { bool laid = Inventory.OnCloth(i); Add(new Row { kind = laid ? "laid" : "in", at = i, e = all[i] }, Inventory.Cap(all[i].Name), laid ? "on the cloth" : null, y); y += 56; }
            for (int i = all.Count; i < Inventory.Most; i++) { var spot = Img(_list, "Free", new Color(1f, 0.7f, 0.9f, 0.10f), Glow()); Place(spot.rectTransform, 12, y + 14, 28, 28); spot.raycastTarget = false; y += all.Count > 0 ? 34 : 40; }
            y += 16; var h = Hands.Instance != null ? Hands.Instance.Held : null;
            if (h != null) { Add(new Row { kind = "hand", placed = h, e = Of(h) }, Inventory.Cap(Inventory.NameOf(h.catalogueId, h.label)), "in your hand", y); y += 56; }
            int w = 0; foreach (var p in Inventory.Worn(_me)) { Add(new Row { kind = "worn", at = w++, placed = p, e = Of(p) }, Inventory.Cap(Inventory.NameOf(p.catalogueId, p.label)), "on you", y); y += 56; }
            if (tr != null)
            {      // the trade: my coins, my seal, and what is theirs to look at
                Add(new Row { kind = "coins", e = Coins }, "Coins: " + Cooking.Food.Money(tr.My.pence / 100f), "yours", y); y += 56; int n = 0;
                foreach (var raw in tr.Theirs.things) { var e = Inventory.Entry.Read(raw); Add(new Row { kind = "theirs", at = n++, e = e }, Inventory.Cap(e.Name), tr.Theirs.name, y); y += 56; }
                if (tr.Theirs.pence > 0) { Add(new Row { kind = "theirs", at = n, e = Coins }, "Coins: " + Cooking.Food.Money(tr.Theirs.pence / 100f), tr.Theirs.name, y); y += 56; }
                Add(new Row { kind = "seal", e = new Inventory.Entry { id = tr.My.seal != null ? "trade_seal" : "trade_wax", label = "Your seal" } }, "Your seal", tr.My.seal != null ? "pressed" : "not pressed", y); y += 56;
            }
            _list.localScale = Vector3.one * Mathf.Min(1f, 830f / Mathf.Max(1f, y));
            int to = _rows.FindIndex(r => r.kind + r.at == was); Choose(to >= 0 ? to : Mathf.Clamp(_on, 0, Mathf.Max(0, _rows.Count - 1)));
        }
        static Inventory.Entry Coins => new Inventory.Entry { id = "trade_coins", label = "Coins" };
        /// <summary>One of the things the other one has laid out.</summary>
        public void ChooseTheirs(int i) { int k = _rows.FindIndex(r => r.kind == "theirs" && r.at == i); if (k >= 0) Choose(k); }
        string NameOf(Row r) => r.kind == "seal" || r.e.id == "trade_coins" ? r.e.label : Inventory.Cap(r.e.Name);
        string AboutRow(Row r)
        {
            var t = Trade.Mine; if (t == null || r.kind != "seal" && r.e.id != "trade_coins") return Inventory.About(r.e.id); if (r.kind == "coins") return $"What you would give with it. You have {Cooking.Food.Money(Cooking.Wallet.Mine)}."; if (r.kind == "theirs") return $"{t.Theirs.name} would give {Cooking.Food.Money(t.Theirs.pence / 100f)}.";
            return $"You give {Trade.List(t.My.things, t.My.pence)}; you get {Trade.List(t.Theirs.things, t.Theirs.pence)}. {(t.Theirs.seal != null ? t.Theirs.name + " has pressed theirs." : "When both are pressed, it is done. Any change lifts them both.")}";
        }
        static Inventory.Entry Of(Placed p) => new Inventory.Entry { id = p.catalogueId ?? "", key = p.IsHouseFurniture ? p.key : "", label = p.label ?? "" };

        void Add(Row row, string name, string where, float y)
        {
            row.r = Rect(_list, name); Place(row.r, 0, y, 640, 52); int at = _rows.Count;
            row.tail = Img(row.r, "Comet", new Color(0.93f, 0.28f, 0.62f, 0.85f), Comet()); Place(row.tail.rectTransform, -14, 0, 640, 52); row.tail.enabled = false; row.tail.raycastTarget = false;
            row.back = Img(row.r, "Hit", new Color(0, 0, 0, 0.004f), null); Fill(row.back.rectTransform);
            var b = row.back.gameObject.AddComponent<Button>(); b.transition = Selectable.Transition.None; b.onClick.AddListener(() => Choose(at));
            var over = row.back.gameObject.AddComponent<EventTrigger>(); var en = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter }; en.callback.AddListener(_ => { if (_on != at) Choose(at); }); over.triggers.Add(en);
            string bare = (row.e.id ?? "").Split('@', '#', '~')[0]; var pic = bare == "" ? null : Resources.Load<Texture2D>("CatalogueThumbs/" + bare) ?? Together.Build.BuildMode.RestThumb(row.e.id);
            if (pic != null) { var ri = new GameObject("Picture").AddComponent<RawImage>(); ri.transform.SetParent(row.r, false); Place(ri.rectTransform, 6, 4, 44, 44); ri.texture = pic; ri.raycastTarget = false; }
            row.name = Txt(row.r, name, 29, TextAnchor.MiddleLeft); row.name.horizontalOverflow = HorizontalWrapMode.Wrap; row.name.verticalOverflow = VerticalWrapMode.Truncate; Place(row.name.rectTransform, 64, 0, where == null ? 560 : 420, 52);
            if (where != null) { var t = Txt(row.r, where, 22, TextAnchor.MiddleRight); t.color = Gold; Place(t.rectTransform, 470, 0, 150, 52); }
            _rows.Add(row);
        }

        /// <summary>That one: its model on the right, and what can be done with it.</summary>
        public void Choose(int i)
        {
            bool same = i == _on && _model != null && i < _rows.Count && _shown == _rows[i].e.Write() + _rows[i].kind;
            _on = i; for (int k = 0; k < _rows.Count; k++) { _rows[k].tail.enabled = k == i; _rows[k].name.color = k == i ? Color.white : new Color(1f, 0.88f, 0.96f, 0.86f); }
            var row = i >= 0 && i < _rows.Count ? _rows[i] : null;
            _title.text = row == null ? "Nothing here yet" : NameOf(row);
            _about.text = row != null ? AboutRow(row) : $"Hold something and press {K("stow")} to put it in. It stays with you wherever you go, and nobody sees it.";
            if (!same) Show(row);
            Actions(row);
        }
        static string K(string id) => Controls.Describe(Controls.Get(id)[0]);
        string _shown;

        void Show(Row row)
        {
            if (_model != null) Destroy(_model); _model = null; _shown = null; if (row == null) return;
            _shown = row.e.Write() + row.kind;
            if (row.placed != null && row.e.OfTheHouse) { row.placed.gameObject.SetActive(true); }
            _model = Inventory.Model(row.e); if (_model == null) return;
            _model.transform.SetParent(_turn, false); _model.transform.localPosition = Vector3.zero; _model.transform.localRotation = Quaternion.identity; _turn.rotation = Quaternion.identity;
            foreach (var t in _model.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
            var rs = _model.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray(); if (rs.Length == 0) return; var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            _model.transform.position += Corner - b.center; _far = b.extents.magnitude / Mathf.Sin(14f * Mathf.Deg2Rad) * 1.04f; _yaw = 200f; _pitch = 12f; _zoom = 1f; _rise = 0f;
        }

        void Actions(Row row)
        {
            _acts.Clear(); foreach (Transform c in _buttons) Destroy(c.gameObject); if (row == null) return; int i = row.at;
            if (row.kind == "in")
            {
                if (Trade.Mine != null) _acts.Add(("Lay on the cloth", "E", () => Do(Trade.Lay(i), false)));
                else if (Inventory.Edible(row.e.id)) _acts.Add(("Eat", "E", () => Do(Inventory.Eat(i, _me), true)));
                else if (Inventory.Wearable(row.e.id)) _acts.Add(("Put on", "E", () => Do(Inventory.Wear(i, _me), false)));
                _acts.Add(("Take out", _acts.Count == 0 ? "E" : "R", () => Do(Inventory.TakeOut(i, _me) != null ? null : row.e.OfTheHouse ? "it belongs to another house: it can be taken out there" : "it can't be taken out here", true)));
            }
            else if (row.kind == "laid") _acts.Add(("Take back", "E", () => { var t = Trade.Mine; if (t != null) Do(Trade.TakeBack(t.My.things.LastIndexOf(row.e.Write())), false); }));
            else if (row.kind == "coins") { int had = Trade.Mine != null ? Trade.Mine.My.pence : 0; _acts.Add(("¢1 more", "E", () => Do(Trade.Coins(had + 100), false))); _acts.Add(("¢1 less", "R", () => Do(Trade.Coins(had - 100), false))); _acts.Add(("¢10 more", "T", () => Do(Trade.Coins(had + 1000), false))); }
            else if (row.kind == "seal") _acts.Add((Trade.Mine != null && Trade.Mine.My.seal != null ? "Lift it" : "Press it", "E", () => { string no = Trade.Press(); if (no == null && Trade.Mine == null) Close(); else Do(no, false); }));
            else if (row.kind == "theirs") { }
            else if (row.kind == "hand") _acts.Add(("Put in inventory", "E", () => Do(Inventory.PutIn(row.placed), false)));
            else _acts.Add(("Take off", "E", () => Do(Inventory.TakeOff(row.placed, _me), false)));
            float wide = _acts.Count * 270 - 20, x0 = 500 - wide / 2;
            for (int k = 0; k < _acts.Count; k++)
            {
                var a = _acts[k]; var b = Img(_buttons, a.word, k == 0 ? Hot : Soft, MenuArt.Plate); b.type = Image.Type.Sliced; Place(b.rectTransform, x0 + k * 270, 0, 250, 62);
                var cap = Img(b.transform, "Key", new Color(1, 1, 1, 0.18f), MenuArt.Plate); cap.type = Image.Type.Sliced; cap.raycastTarget = false; Place(cap.rectTransform, 12, 11, 42, 40); var ct = Txt(cap.transform, a.key, 24, TextAnchor.MiddleCenter); Fill(ct.rectTransform);
                var t = Txt(b.transform, a.word, 26, TextAnchor.MiddleCenter); Place(t.rectTransform, 50, 0, 196, 62); b.gameObject.AddComponent<Button>().onClick.AddListener(() => a.act());
            }
        }
        void Do(string no, bool done) { if (no != null) { _note.text = Inventory.Cap(no) + "."; return; } _note.text = ""; if (done) Close(); else Fill(); }

        // ------------------------------------------------------------------ every frame

        void Update()
        {
            using var tookHere = Hitches.Took("screens on top");
            if (_me == null) { Close(); return; }
            if (_trading && Trade.Mine == null) { Close(); return; } _trading = Trade.Mine != null;      // (done, or rolled up: out into the room to see it)
            _me.inputCaptured = true; var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.escapeKey.wasPressedThisFrame || Controls.DownAlways("inventory") && Time.frameCount > _born + 1) { Close(); return; }
                int step = kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame ? 1 : kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame ? -1 : 0;
                if (step != 0 && _rows.Count > 0) Choose((_on + step + _rows.Count) % _rows.Count);
                var key = kb.eKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame ? "E" : kb.rKey.wasPressedThisFrame ? "R" : kb.tKey.wasPressedThisFrame ? "T" : null;
                if (key != null) { var a = _acts.FirstOrDefault(x => x.key == key); if (a.act != null) { a.act(); if (_open != this) return; } }
            }
            var m = Mouse.current; float wheel = m != null ? m.scroll.ReadValue().y : 0; if (Mathf.Abs(wheel) > 0.01f) _zoom = Mathf.Clamp(_zoom * (wheel > 0 ? 0.9f : 1.11f), 0.35f, 1.5f);
            float dt = Time.unscaledDeltaTime; if (Time.unscaledTime - _touched > 2.5f) { _yaw += 26f * dt; _pitch = Mathf.Lerp(_pitch, 12f, 1f - Mathf.Exp(-1.5f * dt)); }
            _rise = Mathf.MoveTowards(_rise, 1f, dt * 3.5f); float ease = 1f - Mathf.Pow(1f - _rise, 3f);
            _turn.rotation = Quaternion.Euler(-_pitch, 0, 0) * Quaternion.Euler(0, _yaw, 0); _turn.localScale = Vector3.one * Mathf.Lerp(0.82f, 1f, ease); _view.color = new Color(1, 1, 1, ease);
            float far = _far * _zoom; _cam.transform.position = Corner - Vector3.forward * far; _cam.farClipPlane = far * 3f + 1f; _cam.nearClipPlane = Mathf.Max(0.005f, far * 0.02f);
            foreach (var r in _rows) if (r.tail.enabled) r.tail.color = new Color(0.93f, 0.28f, 0.62f, 0.78f + 0.12f * Mathf.Sin(Time.unscaledTime * 2.4f));
        }
        bool _trading; int _born; void Awake() { _born = Time.frameCount; }

        void Close()
        {
            if (_open == this) _open = null; _shut = Time.frameCount; Inventory.Changed -= Fill;
            if (_me != null) { _me.inputCaptured = false; Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
            Destroy(gameObject);
        }
        void OnDestroy() { if (_open == this) _open = null; Inventory.Changed -= Fill; if (_turn != null) Destroy(_turn.gameObject); if (_tex != null) { if (_cam != null) _cam.targetTexture = null; _tex.Release(); Destroy(_tex); } }

        /// <summary>For checking: what is on the list, what is shown and what can be done with it.</summary>
        public string Report() => $"{_rows.Count} rows, on \"{_title.text}\", model {(_model != null ? _model.name : "none")}, can: {string.Join(", ", _acts.Select(a => a.word))}";
        public int Rows => _rows.Count;
        public bool HasModel => _model != null;

        // ------------------------------------------------------------------ pieces

        static RectTransform Rect(Transform p, string n) { var r = new GameObject(n, typeof(RectTransform)).GetComponent<RectTransform>(); r.SetParent(p, false); return r; }
        static void Place(RectTransform r, float x, float top, float w, float h) { r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1); r.anchoredPosition = new Vector2(x, -top); r.sizeDelta = new Vector2(w, h); }
        static void Fill(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }
        static Image Img(Transform p, string n, Color c, Sprite s) { var i = new GameObject(n).AddComponent<Image>(); i.transform.SetParent(p, false); i.color = c; i.sprite = s; return i; }
        Text Txt(Transform p, string words, int size, TextAnchor a) { var t = new GameObject("Text").AddComponent<Text>(); t.transform.SetParent(p, false); t.font = _font; t.fontSize = size; t.color = Ink; t.alignment = a; t.text = words; t.raycastTarget = false; return t; }

        static Sprite Draw(int w, int h, Func<float, float, float> a)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; var px = new Color32[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) px[y * w + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a((x + 0.5f) / w, (y + 0.5f) / h)) * 255));
            t.SetPixels32(px); t.Apply(); return Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100);
        }
        static Sprite Glow() => _glow != null ? _glow : _glow = Draw(128, 128, (x, y) => { float d = Mathf.Clamp01(1 - new Vector2(x * 2 - 1, y * 2 - 1).magnitude); return d * d * (3 - 2 * d); });
        static Sprite Fade() => _fade != null ? _fade : _fade = Draw(256, 4, (x, y) => 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.55f, 1f, x)));
        // the one I'm on lies on a comet: a round bright head at the left, a tail that streams off to the right
        static Sprite Comet() => _comet != null ? _comet : _comet = Draw(512, 48, (x, y) =>
        {
            float u = x * 512f / 48f, v = y * 2 - 1, half = u < 0.5f ? Mathf.Sqrt(Mathf.Max(0, 1 - (1 - u * 2) * (1 - u * 2))) : Mathf.Lerp(1f, 0.42f, Mathf.Pow(Mathf.InverseLerp(0.5f, 10.6f, u), 0.8f));
            float edge = Mathf.Clamp01((half - Mathf.Abs(v)) * 12f); return edge * Mathf.Pow(1 - Mathf.InverseLerp(0.4f, 10.6f, u), 0.85f);
        });
    }
}
