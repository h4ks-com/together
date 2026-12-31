using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Together.Net;
using Together.Phone;
using Together.Player;
using Together.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Together.Ships
{
    /// <summary>What the harbor's screens have in common: a plum panel over the game, the pointer free, Esc shuts it. One at a time.</summary>
    public abstract class ShipScreen : MonoBehaviour
    {
        protected static ShipScreen Up; static int _shut = -10; public static bool IsOpen => Up != null || Time.frameCount - _shut <= 1;
        protected FirstPersonController me; protected RectTransform panel; protected float W, H; protected bool _typing;
        protected static T Begin<T>(float w, float h) where T : ShipScreen
        {
            if (Up != null || FramePicker.IsOpen || (NetGame.Headless && !Look.Testing)) return null; var p = Media.Radio.LocalPlayer(); if (p == null) return null; var s = new GameObject(typeof(T).Name).AddComponent<T>(); Up = s; s.me = p; s.W = w; s.H = h; s.Frame(); return s;
        }
        void Frame()
        {
            me.inputCaptured = true; Cursor.lockState = CursorLockMode.None; Cursor.visible = true; var canvas = gameObject.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 95; var sc = gameObject.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 1f; gameObject.AddComponent<GraphicRaycaster>();
            if (FindFirstObjectByType<EventSystem>() == null) { var es = new GameObject("EventSystem"); es.AddComponent<EventSystem>(); es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>(); }
            var shade = Img(transform, "Shade", new Color(Look.Shade.r, Look.Shade.g, Look.Shade.b, 0.45f), false); Stretch(shade.rectTransform, 0, 0, 0, 0); panel = Img(transform, "Panel", Look.Deep, true).rectTransform; panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f); panel.sizeDelta = new Vector2(W, H);
        }
        protected virtual void Update()
        {
            using var tookHere = Hitches.Took("ship screens");
            if (me == null) { Close(); return; } me.inputCaptured = true; if (_pickDone) { _pickDone = _picking = false; string p = _picked; _picked = null; var f = _then; if (!string.IsNullOrEmpty(p)) try { f?.Invoke(File.ReadAllBytes(p)); } catch (Exception e) { ShipAsk.Say("That file wouldn't open: " + e.Message); } }
            var kb = Keyboard.current; bool typing = EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null && EventSystem.current.currentSelectedGameObject.GetComponent<InputField>() is InputField i && i != null && i.isFocused; if (kb != null && kb.escapeKey.wasPressedThisFrame && !_picking && !_typing) Esc(); _typing = typing;
        }
        protected virtual void Esc() => Close();
        public virtual void Close() { if (Up == this) Up = null; _shut = Time.frameCount; if (me != null) { me.inputCaptured = false; Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; } Destroy(gameObject); }
        protected virtual void OnDestroy() { if (Up == this) Up = null; foreach (var t in _own) if (t != null) Destroy(t); }
        protected readonly List<UnityEngine.Object> _own = new List<UnityEngine.Object>();

        // a picture file on this computer, by the computer's own window (as FramePicker does)
        volatile string _picked; volatile bool _picking, _pickDone; Action<byte[]> _then;
        protected void PickFile(string title, Action<byte[]> then)
        {
            if (_picking) return; _picking = true; _pickDone = false; _then = then; FilePicker.Owner = !Platform.IsWindows ? IntPtr.Zero : FilePicker.GameWindow(); string start = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
            var th = new Thread(() => { string got = null; try { got = Platform.PickFile(title, "Pictures (jpg, png)\0*.jpg;*.jpeg;*.png\0\0", "public.image", start); } catch (Exception) { } _picked = got; _pickDone = true; }) { IsBackground = true }; if (Platform.IsWindows) th.SetApartmentState(ApartmentState.STA); th.Start();
        }

        // ------------------------------------------------------------------ pieces

        public static void Place(RectTransform r, float x, float top, float w, float h) { r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1); r.anchoredPosition = new Vector2(x, -top); r.sizeDelta = new Vector2(w, h); }
        public static void Stretch(RectTransform r, float left, float bottom, float right, float top) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = new Vector2(left, bottom); r.offsetMax = new Vector2(-right, -top); }
        public static Image Img(Transform parent, string name, Color c, bool rounded) { var i = new GameObject(name).AddComponent<Image>(); i.transform.SetParent(parent, false); i.color = c; if (rounded) { i.sprite = MenuArt.Plate; i.type = Image.Type.Sliced; } return i; }
        protected static Image Card(Transform parent, float x, float top, float w, float h, Color? c = null) { var i = Img(parent, "Card", c ?? Look.Solid, true); Place(i.rectTransform, x, top, w, h); return i; }
        protected static Text Txt(Transform parent, string words, int size, float x, float top, float w, float h, TextAnchor a = TextAnchor.MiddleLeft, Color? c = null) { var t = Look.Words(parent, "Text", size, c ?? Look.Ink, a); t.text = Units.Text(words ?? ""); Place(t.rectTransform, x, top, w, h); return t; }
        protected static Button Btn(Transform parent, string words, Color c, Action click, float x, float top, float w, float h, int size = 22)
        {
            var i = Img(parent, words, c, true); Place(i.rectTransform, x, top, w, h); var t = Look.Words(i.transform, "Words", size, Look.Bright); t.text = words; Stretch(t.rectTransform, 6, 0, 6, 0); t.verticalOverflow = VerticalWrapMode.Truncate; t.resizeTextForBestFit = true; t.resizeTextMinSize = 13; t.resizeTextMaxSize = size; var b = i.gameObject.AddComponent<Button>(); var cs = b.colors; cs.highlightedColor = new Color(1f, 0.86f, 0.95f); cs.pressedColor = new Color(1f, 0.7f, 0.86f); cs.disabledColor = new Color(1, 1, 1, 0.35f); b.colors = cs; b.onClick.AddListener(() => click()); return b;
        }
        protected static RawImage Pic(Transform parent, Texture t, float x, float top, float w, float h) { var r = new GameObject("Picture").AddComponent<RawImage>(); r.transform.SetParent(parent, false); r.texture = t; r.raycastTarget = false; Place(r.rectTransform, x, top, w, h); return r; }
        /// <summary>A window that scrolls; what goes into it is placed from its top left corner, Tall(content, h) says how high it is.</summary>
        protected static RectTransform Scroller(Transform parent, float x, float top, float w, float h)
        {
            var v = new GameObject("List", typeof(RectTransform)).GetComponent<RectTransform>(); v.SetParent(parent, false); Place(v, x, top, w, h); v.gameObject.AddComponent<RectMask2D>(); v.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.001f); var s = v.gameObject.AddComponent<ScrollRect>(); s.horizontal = false; s.scrollSensitivity = 45; s.movementType = ScrollRect.MovementType.Clamped; var c = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>(); c.SetParent(v, false); c.anchorMin = new Vector2(0, 1); c.anchorMax = new Vector2(1, 1); c.pivot = new Vector2(0.5f, 1); c.offsetMin = c.offsetMax = Vector2.zero; s.content = c; s.viewport = v; return c;
        }
        protected static void Tall(RectTransform c, float h) => c.sizeDelta = new Vector2(0, h);
        protected static Slider Slide(Transform parent, float value, Action<float> moved, float x, float top, float w)
        {
            var bar = Img(parent, "Slider", Look.Tile, true); Place(bar.rectTransform, x, top, w, 16); var s = bar.gameObject.AddComponent<Slider>(); var area = new GameObject("Area", typeof(RectTransform)).GetComponent<RectTransform>(); area.SetParent(bar.transform, false); Stretch(area, 12, 0, 12, 0); var knob = Img(area, "Knob", Look.Edge, true); knob.rectTransform.sizeDelta = new Vector2(24, 14); s.handleRect = knob.rectTransform; s.targetGraphic = knob; s.minValue = 0; s.maxValue = 1; s.value = value; s.onValueChanged.AddListener(v => moved(v)); return s;
        }
        protected static InputField Field(Transform parent, string value, string hint, int most, float x, float top, float w, float h, int size = 28)
        {
            var i = Img(parent, "Field", Look.Tile, true); Place(i.rectTransform, x, top, w, h); var t = Look.Words(i.transform, "Words", size, Look.Bright, TextAnchor.MiddleLeft); Stretch(t.rectTransform, 18, 4, 18, 4); t.supportRichText = false; t.horizontalOverflow = HorizontalWrapMode.Overflow; var ph = Look.Words(i.transform, "Hint", size, Look.Faint, TextAnchor.MiddleLeft); Stretch(ph.rectTransform, 18, 4, 18, 4); ph.text = hint; var f = i.gameObject.AddComponent<InputField>(); f.textComponent = t; f.placeholder = ph; f.characterLimit = most; f.text = value ?? ""; f.targetGraphic = i; return f;
        }
        protected static void Empty(Transform t) { for (int i = t.childCount - 1; i >= 0; i--) { var c = t.GetChild(i).gameObject; c.SetActive(false); Destroy(c); } }
    }

    /// <summary>A treasure map unrolled: the isle as somebody drew it by hand long ago, with a cross, a compass and a riddle. No waypoint and no scale: one has to look about.</summary>
    public class TreasureChart : ShipScreen
    {
        static readonly Dictionary<string, Texture2D> _drawn = new Dictionary<string, Texture2D>();
        public static void Open(string spot)
        {
            var s = ShipTreasure.Of(spot); var c = Begin<TreasureChart>(1180, 960); if (c == null) return; Games.Sounds.Play("rustle", c.me.transform.position, 0.4f); if (s == null) { Txt(c.panel, ShipTreasure.Riddle(spot), 30, 60, 60, 1060, 80); Btn(c.panel, "Roll it up", Look.Tile, c.Close, 490, 880, 200, 54); return; }
            var pic = Pic(c.panel, Draw(s), 180, 28, 820, 820); pic.transform.localRotation = Quaternion.Euler(0, 0, -0.8f);
            var ink = new Color(0.27f, 0.15f, 0.09f); var name = Txt(pic.transform, ShipTreasure.IsleName(s.isle), 44, 60, 44, 480, 60, TextAnchor.MiddleLeft, ink); name.fontStyle = FontStyle.Italic; var r = Txt(pic.transform, "\"" + s.hint + "\"", 25, 90, 672, 640, 100, TextAnchor.MiddleCenter, ink); r.fontStyle = FontStyle.Italic; r.resizeTextForBestFit = true; r.resizeTextMaxSize = 25; r.resizeTextMinSize = 15; r.verticalOverflow = VerticalWrapMode.Truncate;
            Btn(c.panel, "Roll it up", Look.Tile, c.Close, 490, 880, 200, 54);
        }
        static float Hash(int x, int y) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263); h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffff) / 65535f; } }
        static float Noise(float x, float y) { int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(y); float u = Mathf.SmoothStep(0, 1, x - i), v = Mathf.SmoothStep(0, 1, y - j); return Mathf.Lerp(Mathf.Lerp(Hash(i, j), Hash(i + 1, j), u), Mathf.Lerp(Hash(i, j + 1), Hash(i + 1, j + 1), u), v); }
        const int N = 640;
        /// <summary>The sheet: old paper with torn edges, the coast in ink with water lines along it, hills as little strokes down their slopes, the cross in red.</summary>
        public static Texture2D Draw(ShipTreasure.Spot s)
        {
            if (_drawn.TryGetValue(s.id, out var had) && had != null) return had; Vector2 mid = new Vector2(s.At.x, s.At.z); float half = 700; if (s.isle != null && ShipTreasure.Isles.TryGetValue(s.isle, out var isle) && isle.half > 0) { mid = isle.at; half = isle.half * 1.08f; }
            // the land, coarse: heights over the sea on a grid
            float Land(float x, float z) => World.BigLand.There ? World.BigLand.At(x, z) - Ship.World_Sea : -5; { float x0 = 1e9f, x1 = -1e9f, z0 = 1e9f, z1 = -1e9f; for (int j = 0; j < 64; j++) for (int i = 0; i < 64; i++) { float x = mid.x + (i / 63f * 2 - 1) * half, z = mid.y + (j / 63f * 2 - 1) * half; if (Land(x, z) > 0) { x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x); z0 = Mathf.Min(z0, z); z1 = Mathf.Max(z1, z); } } if (x1 > x0) { half = Mathf.Max(Mathf.Max(x1 - x0, z1 - z0) * 0.5f + 60f, 120f); mid = new Vector2((x0 + x1) * 0.5f, (z0 + z1) * 0.5f); } }
            const int G = 161; var h = new float[G, G]; for (int j = 0; j < G; j++) for (int i = 0; i < G; i++) h[i, j] = Land(mid.x + (i / (G - 1f) * 2 - 1) * half, mid.y + (j / (G - 1f) * 2 - 1) * half);
            float At(float u, float v) { float x = Mathf.Clamp01(u) * (G - 1.001f), y = Mathf.Clamp01(v) * (G - 1.001f); int i = (int)x, j = (int)y; x -= i; y -= j; return Mathf.Lerp(Mathf.Lerp(h[i, j], h[i + 1, j], x), Mathf.Lerp(h[i, j + 1], h[i + 1, j + 1], x), y); }
            // the isle takes the upper part of the sheet, the riddle stands under it
            var px = new Color[N * N]; Color paper = new Color(0.87f, 0.77f, 0.57f), ink = new Color(0.30f, 0.17f, 0.10f), red = new Color(0.66f, 0.13f, 0.10f); const float X0 = 0.10f, Y0 = 0.20f, S = 0.80f; float wob(float a, float b) => (Noise(a, b) - 0.5f) * 0.012f;
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float u = (x + 0.5f) / N, v = (y + 0.5f) / N; float edge = Mathf.Min(Mathf.Min(u, 1 - u), Mathf.Min(v, 1 - v)) - 0.012f - 0.016f * Noise(u * 26, v * 26); if (edge < 0) { px[y * N + x] = new Color(0.5f, 0.36f, 0.2f, 0); continue; }
                var c = paper * (0.90f + 0.10f * Noise(u * 7, v * 7) + 0.05f * Noise(u * 90, v * 90)); c = Color.Lerp(new Color(0.52f, 0.36f, 0.19f), c, Mathf.SmoothStep(0, 1, edge / 0.05f) * 0.8f + 0.2f); foreach (float f in Folds) { float d = Mathf.Min(Mathf.Abs(u - f), Mathf.Abs(v - f)); if (d < 0.004f) c *= 0.93f; }
                float mu = (u - X0) / S + wob(u * 40, v * 40), mv = (v - Y0) / S * 1.0f + wob(u * 40 + 9, v * 40 + 5); if (mu > -0.02f && mu < 1.02f && mv > -0.02f && mv < 1.0f && v > Y0)
                {
                    float q = 2f / G / S * 0.35f, a = At(mu, mv), gx = (At(mu + q, mv) - At(mu - q, mv)) / (2 * q), gy = (At(mu, mv + q) - At(mu, mv - q)) / (2 * q), g = Mathf.Max(30f, Mathf.Sqrt(gx * gx + gy * gy)), shore = Mathf.Abs(a) / g * S * N; float pen = 1.6f + Noise(u * 60, v * 60) * 1.4f; bool land = a > 0;
                    if (land) c = Color.Lerp(c, new Color(0.80f, 0.68f, 0.44f), 0.45f); if (shore < pen) c = Color.Lerp(ink, c, Mathf.Clamp01(shore - pen + 1)); else if (!land) { float away = -a / g * S * N; if (away < 26) { float k = Mathf.Abs(Mathf.Repeat(away, 8.5f) - 4.2f); c = Color.Lerp(c, ink, 0.34f * (1 - away / 26) * Mathf.Clamp01(1.4f - k)); } }
                    else if (a > 5)
                    {
                        // hills: short strokes down the slope, laid cell by cell as a hand would
                        const float C = 17f; int ci = Mathf.FloorToInt(x / C), cj = Mathf.FloorToInt(y / C); for (int o = 0; o < 9; o++)
                        {
                            int qi = ci + o % 3 - 1, qj = cj + o / 3 - 1; float hx = (qi + 0.3f + 0.4f * Hash(qi, qj)) * C, hy = (qj + 0.3f + 0.4f * Hash(qj + 90, qi)) * C, su = (hx / N - X0) / S, sv = (hy / N - Y0) / S; const float e = 0.022f; float sx = (At(su + e, sv) - At(su - e, sv)) / (2 * e), sy = (At(su, sv + e) - At(su, sv - e)) / (2 * e), sg = Mathf.Sqrt(sx * sx + sy * sy), steep = sg * 0.5f / half; if (steep < 0.27f || At(su, sv) < 6) continue;
                            float dx = (x - hx), dy = (y - hy), al = (dx * sx + dy * sy) / sg, ac = (-dx * sy + dy * sx) / sg, len = 5f + 5f * Mathf.Clamp01(steep * 1.6f); float k = Mathf.Abs(Mathf.Repeat(ac + 2.6f, 5.2f) - 2.6f); if (Mathf.Abs(ac) < 7.6f && Mathf.Abs(al) < len) c = Color.Lerp(c, ink, 0.62f * Mathf.Clamp01(1.25f - k) * Mathf.Clamp01((len - Mathf.Abs(al)) / 2f));
                        }
                    }
                }
                c.a = Mathf.Clamp01(edge / 0.004f); px[y * N + x] = c;
            }
            void Dot(float cx, float cy, float r, Color k) { for (int y = Mathf.Max(0, (int)(cy - r - 1)); y <= Mathf.Min(N - 1, cy + r + 1); y++) for (int x = Mathf.Max(0, (int)(cx - r - 1)); x <= Mathf.Min(N - 1, cx + r + 1); x++) { float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r; if (d < 1) { var o = px[y * N + x]; var n = Color.Lerp(o, k, Mathf.Clamp01(1 - d) * 0.85f); n.a = o.a; px[y * N + x] = n; } } }
            void Line(Vector2 a, Vector2 b, float r, Color k) { int n = Mathf.Max(2, (int)(Vector2.Distance(a, b) / 1.2f)); var side = new Vector2(-(b - a).y, (b - a).x).normalized; for (int i = 0; i <= n; i++) { float t = i / (float)n; var p = Vector2.Lerp(a, b, t) + side * (Noise(a.x + t * 5, b.y + 3) - 0.5f) * 5f; Dot(p.x, p.y, r * (0.7f + 0.5f * Noise(t * 9 + a.x, a.y)), k); } }
            // trees, here and there on the gentle land
            for (int k = 0; k < 170; k++) { float u = Hash(k, 3), v = Hash(k, 8), a = At(u, v), dh = Mathf.Abs(At(u + 0.02f, v) - At(u - 0.02f, v)) + Mathf.Abs(At(u, v + 0.02f) - At(u, v - 0.02f)); if (a < 5 || dh / (0.08f * half) > 0.27f) continue; var p = new Vector2((X0 + u * S) * N, (Y0 + v * S) * N); if (p.y > N * 0.97f) continue; Line(p, p + Vector2.up * 5, 0.7f, ink); Line(p + new Vector2(-4, 5), p + new Vector2(0, 12), 0.8f, ink); Line(p + new Vector2(4, 5), p + new Vector2(0, 12), 0.8f, ink); Line(p + new Vector2(-4, 5), p + new Vector2(4, 5), 0.6f, ink); }
            // the way: a few dashes from the harbor's side, and the cross
            var X = new Vector2((X0 + ((s.At.x - mid.x) / half * 0.5f + 0.5f) * S) * N, (Y0 + ((s.At.z - mid.y) / half * 0.5f + 0.5f) * S) * N); X.y = Mathf.Min(X.y, N * 0.95f); var hb = ShipHarbor.All.Find(q => q.isle == s.isle); if (hb != null) { var H = new Vector2((X0 + ((hb.At.x - mid.x) / half * 0.5f + 0.5f) * S) * N, (Y0 + ((hb.At.z - mid.y) / half * 0.5f + 0.5f) * S) * N); Dot(H.x, H.y, 4, ink); }
            Line(X + new Vector2(-11, -10), X + new Vector2(11, 11), 2.6f, red); Line(X + new Vector2(-10, 11), X + new Vector2(11, -11), 2.6f, red);
            // a compass
            var o0 = new Vector2(N * 0.865f, N * 0.27f); for (int i = 0; i < 8; i++) { float a = i * Mathf.PI / 4; var d = new Vector2(Mathf.Sin(a), Mathf.Cos(a)); Line(o0, o0 + d * (i % 2 == 0 ? 27 : 14), i == 0 ? 1.8f : 0.9f, i == 0 ? red : ink); } for (int i = 0; i < 40; i++) { float a = i / 40f * Mathf.PI * 2; Dot(o0.x + Mathf.Sin(a) * 18, o0.y + Mathf.Cos(a) * 18, 0.6f, ink); } var nn = o0 + new Vector2(0, 42); for (int i = 0; i <= 16; i++) { float t = i / 16f; Dot(nn.x - 6, nn.y - 8 + 16 * t, 1.1f, ink); Dot(nn.x + 6, nn.y - 8 + 16 * t, 1.1f, ink); Dot(nn.x - 6 + 12 * t, nn.y + 8 - 16 * t, 1.1f, ink); }
            var t2 = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "old map", wrapMode = TextureWrapMode.Clamp }; t2.SetPixels(px); t2.Apply(false, true); return _drawn[s.id] = t2;
        }
        static readonly float[] Folds = { 0.34f, 0.67f };
    }

    /// <summary>Drawing a flag or a sail by hand: colors, a brush in three sizes, filling, undoing.</summary>
    public class DrawPad : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public const int PW = 384; public int PH = 256; public Texture2D sheet; public Color32 color = new Color32(20, 18, 22, 255); public float brush = 7; public bool fill, touched; Color32[] _px; readonly List<Color32[]> _undo = new List<Color32[]>(); Vector2 _last; RectTransform _rt;
        public void Set(int high, Texture2D from)
        {
            PH = high; _rt = (RectTransform)transform; sheet = new Texture2D(PW, PH, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; _px = new Color32[PW * PH]; for (int i = 0; i < _px.Length; i++) _px[i] = new Color32(240, 232, 214, 255); if (from != null && from.isReadable) for (int y = 0; y < PH; y++) for (int x = 0; x < PW; x++) _px[y * PW + x] = from.GetPixelBilinear((x + 0.5f) / PW, (y + 0.5f) / PH); Show(); GetComponent<RawImage>().texture = sheet;
        }
        void Show() { sheet.SetPixels32(_px); sheet.Apply(false); }
        bool Spot(PointerEventData e, out Vector2 p) { p = default; if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_rt, e.position, e.pressEventCamera, out var l)) return false; var r = _rt.rect; p = new Vector2((l.x - r.xMin) / r.width * PW, (l.y - r.yMin) / r.height * PH); return true; }
        public void OnPointerDown(PointerEventData e) { if (!Spot(e, out var p)) return; _undo.Add((Color32[])_px.Clone()); if (_undo.Count > 30) _undo.RemoveAt(0); touched = true; _last = p; if (fill) Fill((int)p.x, (int)p.y); else Stroke(p, p); Show(); }
        public void OnDrag(PointerEventData e) { if (fill || !Spot(e, out var p)) return; Stroke(_last, p); _last = p; Show(); }
        public void OnPointerUp(PointerEventData e) { }
        public void Undo() { if (_undo.Count == 0) return; _px = _undo[_undo.Count - 1]; _undo.RemoveAt(_undo.Count - 1); Show(); }
        public void Clear() { _undo.Add((Color32[])_px.Clone()); touched = true; for (int i = 0; i < _px.Length; i++) _px[i] = color; Show(); }
        void Stroke(Vector2 a, Vector2 b)
        {
            int x0 = Mathf.Max(0, (int)(Mathf.Min(a.x, b.x) - brush - 1)), x1 = Mathf.Min(PW - 1, (int)(Mathf.Max(a.x, b.x) + brush + 1)), y0 = Mathf.Max(0, (int)(Mathf.Min(a.y, b.y) - brush - 1)), y1 = Mathf.Min(PH - 1, (int)(Mathf.Max(a.y, b.y) + brush + 1)); var d = b - a; float l = Mathf.Max(1e-4f, d.sqrMagnitude);
            for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { var p = new Vector2(x + 0.5f, y + 0.5f); float t = Mathf.Clamp01(Vector2.Dot(p - a, d) / l), k = brush + 0.5f - Vector2.Distance(p, a + d * t); if (k > 0) _px[y * PW + x] = Color32.Lerp(_px[y * PW + x], color, Mathf.Clamp01(k)); }
        }
        void Fill(int x, int y)
        {
            if (x < 0 || y < 0 || x >= PW || y >= PH) return; var from = _px[y * PW + x]; bool Like(Color32 c) => Mathf.Abs(c.r - from.r) + Mathf.Abs(c.g - from.g) + Mathf.Abs(c.b - from.b) < 60; if (Mathf.Abs(color.r - from.r) + Mathf.Abs(color.g - from.g) + Mathf.Abs(color.b - from.b) < 4) return; var seen = new bool[_px.Length]; var q = new Stack<int>(); q.Push(y * PW + x);
            while (q.Count > 0) { int i = q.Pop(); if (seen[i] || !Like(_px[i])) continue; seen[i] = true; _px[i] = color; int cx = i % PW; if (cx > 0) q.Push(i - 1); if (cx < PW - 1) q.Push(i + 1); if (i >= PW) q.Push(i - PW); if (i < _px.Length - PW) q.Push(i + PW); }
        }
        void OnDestroy() { if (sheet != null) Destroy(sheet); }
    }
}
