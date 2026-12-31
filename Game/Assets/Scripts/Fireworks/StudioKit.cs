using System;
using System.Collections.Generic;
using System.Globalization;
using Together.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Together.Fireworks
{
    /// <summary>The studio's own pieces: plates, buttons, sliders, switches, places to type, small pictures for tools. All of the game's plum, rounded, in its hand; everything
    /// that answers to the pointer does so softly and says what it is for when one stays on it.</summary>
    static class Kit
    {
        public static readonly Color Panel = new Color(0.25f, 0.095f, 0.26f, 0.95f), Well = new Color(0.135f, 0.05f, 0.16f, 1f), Idle = new Color(0.42f, 0.19f, 0.43f, 1f), Hot = Look.Hot, Ink = Look.Bright, Soft = Look.Ink, Dim = new Color(0.93f, 0.76f, 0.90f, 1f), Gold = new Color(1f, 0.82f, 0.45f), Quiet = new Color(0.33f, 0.14f, 0.35f, 1f);

        // ------------------------------------------------------------------ places

        public static RectTransform Rect(Transform p, string n) { var r = new GameObject(n, typeof(RectTransform)).GetComponent<RectTransform>(); r.SetParent(p, false); return r; }
        public static RectTransform Box(Transform p, string n, float x, float top, float w, float h) { var r = Rect(p, n); Place(r, x, top, w, h); return r; }
        public static void Place(RectTransform r, float x, float top, float w, float h) { r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1); r.anchoredPosition = new Vector2(x, -top); r.sizeDelta = new Vector2(w, h); }
        public static void Fill(RectTransform r, float in_ = 0) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = new Vector2(in_, in_); r.offsetMax = new Vector2(-in_, -in_); }
        public static void Empty(Transform t) { for (int i = t.childCount - 1; i >= 0; i--) { var c = t.GetChild(i).gameObject; c.SetActive(false); c.transform.SetParent(null, false); UnityEngine.Object.Destroy(c); } }

        public static Image Img(Transform p, string n, Color c, Sprite s = null, bool hit = false) { var i = Rect(p, n).gameObject.AddComponent<Image>(); i.color = c; i.sprite = s; i.raycastTarget = hit; return i; }
        public static Image Plate(Transform p, string n, Color c, float x, float top, float w, float h, bool hit = false, float round = 1.2f) { var i = Img(p, n, c, MenuArt.Plate, hit); i.type = Image.Type.Sliced; i.pixelsPerUnitMultiplier = round; Place(i.rectTransform, x, top, w, h); return i; }
        public static RawImage Pic(Transform p, string n, Texture t, float x, float top, float w, float h, bool hit = false) { var i = Rect(p, n).gameObject.AddComponent<RawImage>(); i.texture = t; i.raycastTarget = hit; Place(i.rectTransform, x, top, w, h); if (t == null) i.color = new Color(1, 1, 1, 0); return i; }
        public static Text Say(Transform p, string words, int size, float x, float top, float w, float h, Color? c = null, TextAnchor a = TextAnchor.MiddleLeft)
        {
            var t = Look.Words(p, "Words", size, c ?? Soft, a); t.supportRichText = false; t.text = words ?? ""; Place(t.rectTransform, x, top, w, h); return t;
        }
        /// <summary>One line, made smaller when it would not fit (never under 18).</summary>
        public static Text Fit(Text t) { t.resizeTextForBestFit = true; t.resizeTextMaxSize = t.fontSize; t.resizeTextMinSize = Mathf.Min(18, t.fontSize); t.verticalOverflow = VerticalWrapMode.Truncate; return t; }
        public static float WideOf(string s, int size) { if (string.IsNullOrEmpty(s)) return 0; Look.Font.RequestCharactersInTexture(s, size); float w = 0; foreach (char c in s) if (Look.Font.GetCharacterInfo(c, out var i, size)) w += i.advance; return w; }

        // ------------------------------------------------------------------ to press

        /// <summary>A button: an icon, words, or both (the icon before the words; "over": above them).</summary>
        public static Tap Press(Transform p, string words, string icon, float x, float top, float w, float h, Color c, Action act, string hint = null, int size = 24, bool over = false)
        {
            var i = Plate(p, words ?? icon ?? "Button", c, x, top, w, h, true); var b = i.gameObject.AddComponent<Tap>(); b.back = i; b.calm = c; b.act = act; b.hint = hint; bool say = !string.IsNullOrEmpty(words);
            float s = over ? Mathf.Min(h * 0.42f, 48) : say ? Mathf.Min(h * 0.56f, 40) : Mathf.Min(w, h) * 0.56f;
            if (icon != null)
            {
                float wide = say && !over ? WideOf(words, size) + s + 12 : s, ix = over || !say ? (w - s) / 2 : Mathf.Max(14, (w - wide) / 2); b.icon = Img(i.transform, "Icon", Ink, Icons.Of(icon)); Place(b.icon.rectTransform, ix, over ? h * 0.12f : (h - s) / 2, s, s);
                if (say) { b.words = Fit(over ? Say(i.transform, words, size, 4, h * 0.56f, w - 8, h * 0.38f, Ink, TextAnchor.MiddleCenter) : Say(i.transform, words, size, ix + s + 12, 0, w - ix - s - 20, h, Ink)); }
            }
            else b.words = Fit(Say(i.transform, words, size, 10, 0, w - 20, h, Ink, TextAnchor.MiddleCenter));
            return b;
        }

        // ------------------------------------------------------------------ to choose

        /// <summary>A few words side by side, one of them chosen.</summary>
        public static Choice Choose(Transform p, string[] words, int at, float x, float top, float w, float h, Action<int> chosen, string[] hints = null, int size = 22)
        {
            var well = Plate(p, "Choice", Well, x, top, w, h); var c = well.gameObject.AddComponent<Choice>(); c.chosen = chosen; float each = (w - 8) / words.Length; for (int i = 0; i < words.Length; i++) { int k = i; var b = Press(well.transform, words[i], null, 4 + i * each, 4, each, h - 8, Well, () => c.Set(k, true), hints != null && i < hints.Length ? hints[i] : null, size); c.taps.Add(b); } c.Set(at, false); return c;
        }

        /// <summary>On or off, with its words beside it; the whole row is the target.</summary>
        public static Flip Switch(Transform p, string words, bool on, float x, float top, float w, float h, Action<bool> turned, string hint = null, int size = 23)
        {
            var row = Img(p, words, new Color(0, 0, 0, 0.004f), null, true); Place(row.rectTransform, x, top, w, h); Fit(Say(row.transform, words, size, 0, 0, w - 92, h, Soft)); var well = Plate(row.transform, "Track", Well, w - 78, (h - 38) / 2, 78, 38, false, 0.95f); var knob = Img(well.transform, "Knob", Ink, Icons.Disc); Place(knob.rectTransform, 5, 5, 28, 28);
            var f = row.gameObject.AddComponent<Flip>(); f.track = well; f.knob = knob.rectTransform; f.turned = turned; f.hint = hint; f.Set(on, false); return f;
        }

        /// <summary>A slider with its words above and its value at the right. say: how the value is told.</summary>
        public static Slide Slider(Transform p, string words, float from, float to, float at, float x, float top, float w, Action<float> moved, Func<float, string> say, string hint = null, Action<float> done = null, float step = 0)
        {
            var row = Img(p, words ?? "Slider", new Color(0, 0, 0, 0.004f), null, true); Place(row.rectTransform, x, top, w, 74); var s = row.gameObject.AddComponent<Slide>(); if (words != null) Say(row.transform, words, 22, 0, 0, w - 130, 34, Soft); s.value = Say(row.transform, "", 22, w - 170, 0, 170, 34, Gold, TextAnchor.MiddleRight);
            var well = Plate(row.transform, "Track", Well, 0, 46, w, 14, false, 3f); s.fill = Plate(well.transform, "Fill", Hot, 0, 0, 20, 14, false, 3f).rectTransform; s.knob = Img(row.transform, "Knob", Ink, Icons.Disc).rectTransform; Place(s.knob, 0, 38, 30, 30); s.wide = w; s.from = from; s.to = to; s.step = step; s.moved = moved; s.done = done; s.say = say; s.hint = hint; s.Set(at); return s;
        }

        public static InputField Field(Transform p, string text, string hint, float x, float top, float w, float h, int most, Action<string> done, Action<string> typing = null, int size = 25)
        {
            var well = Plate(p, "Field", Well, x, top, w, h, true); var clip = Rect(well.transform, "Clip"); Fill(clip); clip.offsetMin = new Vector2(16, 0); clip.offsetMax = new Vector2(-14, 0); clip.gameObject.AddComponent<RectMask2D>(); var t = Look.Words(clip, "Typed", size, Ink, TextAnchor.MiddleLeft); Fill(t.rectTransform); t.supportRichText = false; t.horizontalOverflow = HorizontalWrapMode.Overflow; var ph = Look.Words(clip, "Hint", size, new Color(1f, 0.82f, 0.94f, 0.6f), TextAnchor.MiddleLeft); Fill(ph.rectTransform); ph.text = hint ?? ""; ph.horizontalOverflow = HorizontalWrapMode.Overflow;
            var f = well.gameObject.AddComponent<InputField>(); f.textComponent = t; f.placeholder = ph; f.targetGraphic = well; f.transition = Selectable.Transition.None; f.characterLimit = most; f.customCaretColor = true; f.caretColor = Color.white; f.caretWidth = 2; f.caretBlinkRate = 0f; f.selectionColor = new Color(1f, 0.6f, 0.85f, 0.5f); f.text = text ?? ""; var nav = f.navigation; nav.mode = Navigation.Mode.None; f.navigation = nav;
            if (typing != null) f.onValueChanged.AddListener(v => typing(v)); if (done != null) f.onEndEdit.AddListener(v => done(v)); return f;
        }

        /// <summary>A window on something taller than itself: the wheel moves it, and so does pulling; a pink thread at the side shows where it is. Tell it how tall with Tall.</summary>
        public static Roll Scroll(Transform p, float x, float top, float w, float h)
        {
            var v = Img(p, "Window", new Color(0, 0, 0, 0.004f), null, true); Place(v.rectTransform, x, top, w, h); v.gameObject.AddComponent<RectMask2D>(); var r = v.gameObject.AddComponent<Roll>(); r.inside = Box(v.transform, "Inside", 0, 0, w - 16, h); r.high = h; r.thread = Plate(v.transform, "Thread", new Color(1f, 0.55f, 0.8f, 0.7f), w - 8, 0, 6, h, false, 6f).rectTransform; r.Tall(h); return r;
        }

        public static string Clock(float s) { s = Mathf.Max(0, s); int m = (int)(s / 60); return m + ":" + (s - m * 60 < 10 ? "0" : "") + ((int)(s - m * 60)).ToString(CultureInfo.InvariantCulture); }
        public static string Hex(Color32 c) => "#" + c.r.ToString("X2") + c.g.ToString("X2") + c.b.ToString("X2");
        public static bool Typing { get { var e = EventSystem.current; var o = e != null ? e.currentSelectedGameObject : null; return o != null && o.TryGetComponent<InputField>(out var f) && f.isFocused; } }
    }

    // ------------------------------------------------------------------ what answers to the pointer

    /// <summary>The one card that says what the thing under the pointer is for.</summary>
    sealed class HintCard : MonoBehaviour
    {
        static HintCard _me; Image _plate; Text _words; CanvasGroup _g; string _want; float _since; RectTransform _root;
        public static void Make(RectTransform root) { var r = Kit.Rect(root, "Hint"); _me = r.gameObject.AddComponent<HintCard>(); _me._root = root; _me._plate = Kit.Plate(r, "Card", new Color(0.36f, 0.12f, 0.34f, 1f), 0, 0, 100, 50); _me._words = Look.Words(_me._plate.transform, "Words", 21, Look.Bright, TextAnchor.MiddleLeft); _me._words.supportRichText = false; Kit.Fill(_me._words.rectTransform); _me._g = r.gameObject.AddComponent<CanvasGroup>(); _me._g.alpha = 0; _me._g.blocksRaycasts = false; r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0, 1); }
        public static void Say(string s) { if (_me == null || _me._want == s) return; _me._want = s; _me._since = Time.unscaledTime; }
        public static void Hush(string s) { if (_me != null && (_me._want == s || s == null)) _me._want = null; }
        void Update()
        {
            float dt = Time.unscaledDeltaTime; bool on = _want != null && Time.unscaledTime - _since > 0.45f; if (on && _g.alpha < 0.02f || on && _words.text != _want)
            {
                _words.text = _want; float w = Mathf.Min(440, Kit.WideOf(_want, 21) + 6); var tr = _words.rectTransform; tr.sizeDelta = Vector2.zero; int lines = Mathf.Max(1, Mathf.CeilToInt((Kit.WideOf(_want, 21) + 6) * (w >= 440 ? 1.08f : 1f) / w)); float h = lines * 27 + 24; Kit.Place(_plate.rectTransform, 0, 0, w + 36, h); tr.offsetMin = new Vector2(18, 0); tr.offsetMax = new Vector2(-18, 0);
                var m = UnityEngine.InputSystem.Mouse.current; if (m != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, m.position.ReadValue(), null, out var p)) { var r = _root.rect; float x = Mathf.Clamp(p.x - r.xMin + 18, 12, r.width - w - 50), top = r.yMax - p.y + 30; if (top + h > r.height - 10) top = r.yMax - p.y - h - 16; ((RectTransform)transform).anchoredPosition = new Vector2(x, -Mathf.Max(8, top)); } transform.SetAsLastSibling();
            }
            _g.alpha = Mathf.MoveTowards(_g.alpha, on ? 1 : 0, dt * (on ? 6 : 9));
        }
        void OnDestroy() { if (_me == this) _me = null; }
    }

    abstract class Over : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public string hint; protected bool over;
        public virtual void OnPointerEnter(PointerEventData e) { over = true; if (hint != null) HintCard.Say(hint); Wake(); }
        public virtual void OnPointerExit(PointerEventData e) { over = false; HintCard.Hush(hint); Wake(); }
        protected virtual void OnDisable() { over = false; if (hint != null) HintCard.Hush(hint); }
        protected virtual void Wake() { }
    }

    /// <summary>A button. Its color goes over softly, it comes a little nearer under the pointer and gives when pressed.</summary>
    sealed class Tap : Over, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
    {
        public Image back, icon; public Text words; public Color calm; public Action act, twice; bool _down, _off, _on, _live; float _s = 1, _v; Color? _chosen;
        public bool Off { get => _off; set { if (_off == value) return; _off = value; if (value) _down = false; Wake(); } }
        /// <summary>Chosen: it wears the hot color.</summary>
        public bool On { get => _on; set { if (_on == value) return; _on = value; Wake(); } }
        public Color Calm { set { calm = value; Wake(); } }
        protected override void Wake() { _live = true; enabled = true; }
        void OnEnable() { if (back != null) { back.color = Aim(); Fade(); } }
        public void OnPointerDown(PointerEventData e) { if (e.button == PointerEventData.InputButton.Left && !_off) { _down = true; Wake(); } }
        public void OnPointerUp(PointerEventData e) { _down = false; Wake(); }
        public void OnPointerClick(PointerEventData e) { if (_off || e.button != PointerEventData.InputButton.Left || e.dragging) return; HintCard.Hush(null); if (e.clickCount == 2 && twice != null) twice(); else act?.Invoke(); }
        Color Aim() { var c = _on ? Kit.Hot : calm; if (_off) return new Color(c.r * 0.72f, c.g * 0.72f, c.b * 0.72f, c.a * 0.6f); return over ? new Color(Mathf.Min(1, c.r * 1.12f + 0.07f), Mathf.Min(1, c.g * 1.12f + 0.05f), Mathf.Min(1, c.b * 1.12f + 0.07f), Mathf.Max(c.a, 0.9f)) : c; }
        void Fade() { float a = _off ? 0.45f : 1; if (icon != null) { var c = icon.color; c.a = a; icon.color = c; } if (words != null) { var c = words.color; c.a = a; words.color = c; } }
        void Update()
        {
            if (!_live || back == null) return; float dt = Mathf.Min(0.05f, Time.unscaledDeltaTime); var aim = Aim(); var c = Color.Lerp(back.color, aim, 1 - Mathf.Exp(-dt * 16)); float s = _down ? 0.965f : over && !_off ? 1.025f : 1f; _s = Moving.Springs.To(_s, s, ref _v, 7f, 0.72f, dt); bool rest = Mathf.Abs(_s - s) < 0.0008f && Mathf.Abs(_v) < 0.01f && Mathf.Abs(c.r - aim.r) + Mathf.Abs(c.g - aim.g) + Mathf.Abs(c.b - aim.b) + Mathf.Abs(c.a - aim.a) < 0.01f;
            if (rest) { c = aim; _s = s; _live = false; } back.color = c; Fade(); Scale();
        }
        // (it grows about its middle, though it is placed by its corner)
        Vector2 _shifted; void Scale() { var r = (RectTransform)transform; r.localScale = new Vector3(_s, _s, 1); if (r.pivot != new Vector2(0, 1)) return; var z = r.rect.size * ((_s - 1) * 0.5f); var want = new Vector2(-z.x, z.y); r.anchoredPosition += want - _shifted; _shifted = want; }
    }

    sealed class Choice : MonoBehaviour
    {
        public readonly List<Tap> taps = new List<Tap>(); public Action<int> chosen; public int At { get; private set; } = -1;
        public void Set(int i, bool tell) { bool same = i == At; At = i; for (int k = 0; k < taps.Count; k++) taps[k].On = k == i; if (tell && !same) chosen?.Invoke(i); }
    }

    sealed class Flip : Over, IPointerClickHandler
    {
        public Image track; public RectTransform knob; public Action<bool> turned; public bool On { get; private set; } float _x; bool _live;
        public void Set(bool on, bool tell) { On = on; if (!tell) { _x = on ? 1 : 0; Show(); } _live = true; if (tell) turned?.Invoke(on); }
        public void OnPointerClick(PointerEventData e) { if (e.button == PointerEventData.InputButton.Left) Set(!On, true); }
        void Show() { float s = _x * _x * (3 - 2 * _x); knob.anchoredPosition = new Vector2(5 + 40 * s, -5); track.color = Color.Lerp(Kit.Well, Kit.Hot, s); }
        void Update() { if (!_live) return; _x = Mathf.MoveTowards(_x, On ? 1 : 0, Time.unscaledDeltaTime * 6); Show(); if (_x == (On ? 1 : 0)) _live = false; }
    }

    sealed class Slide : Over, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public RectTransform fill, knob; public Text value; public float wide, from, to, step; public Action<float> moved, done; public Func<float, string> say; public float At { get; private set; }
        public bool Held { get; private set; }
        public void Set(float v) { if (step > 0) v = Mathf.Round(v / step) * step; At = Mathf.Clamp(v, Mathf.Min(from, to), Mathf.Max(from, to)); float k = to == from ? 0 : (At - from) / (to - from), x = 15 + (wide - 30) * k; fill.sizeDelta = new Vector2(Mathf.Max(14, x), 14); knob.anchoredPosition = new Vector2(x - 15, -38); if (value != null && say != null) { var s = say(At); if (value.text != s) value.text = s; } }
        void To(PointerEventData e) { if (!RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, e.position, e.pressEventCamera, out var p)) return; float was = At; Set(from + (to - from) * Mathf.Clamp01((p.x - 15) / (wide - 30))); if (At != was) moved?.Invoke(At); }
        public void OnPointerDown(PointerEventData e) { if (e.button != PointerEventData.InputButton.Left) return; Held = true; HintCard.Hush(null); To(e); }
        public void OnDrag(PointerEventData e) { if (Held) To(e); }
        public void OnPointerUp(PointerEventData e) { if (!Held) return; Held = false; done?.Invoke(At); }
    }

    sealed class Roll : MonoBehaviour, IScrollHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public RectTransform inside, thread; public float high, at, want; float _tall; Vector2 _from; float _was;
        public Action moved;
        public void Tall(float h) { _tall = h; inside.sizeDelta = new Vector2(inside.sizeDelta.x, h); To(want, true); }
        public void To(float a, bool now = false) { want = Mathf.Clamp(a, 0, Mathf.Max(0, _tall - high)); if (now) { at = want; Put(); } }
        public void OnScroll(PointerEventData e) => To(want - Mathf.Clamp(e.scrollDelta.y, -3, 3) * 90f);
        public void OnBeginDrag(PointerEventData e) { RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, e.position, e.pressEventCamera, out _from); _was = want; }
        public void OnDrag(PointerEventData e) { if (RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, e.position, e.pressEventCamera, out var p)) To(_was + p.y - _from.y); }
        public void OnEndDrag(PointerEventData e) { }
        void Put() { inside.anchoredPosition = new Vector2(inside.anchoredPosition.x, at); bool need = _tall > high + 2; if (thread.gameObject.activeSelf != need) thread.gameObject.SetActive(need); if (need) { float part = Mathf.Max(40, high * high / _tall); thread.sizeDelta = new Vector2(6, part); thread.anchoredPosition = new Vector2(thread.anchoredPosition.x, -(high - part) * at / (_tall - high)); } moved?.Invoke(); }
        void Update() { if (Mathf.Abs(at - want) < 0.3f) { if (at != want) { at = want; Put(); } return; } at = Mathf.Lerp(at, want, 1 - Mathf.Exp(-Time.unscaledDeltaTime * 18)); Put(); }
    }

    /// <summary>Whatever the pointer does on a thing, handed on: pressed, pulled, let go, wheel.</summary>
    sealed class Pull : Over, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler, IInitializePotentialDragHandler
    {
        public Action<PointerEventData> down, up, click, begin, drag, end, wheel, enter, exit; public bool eager;
        public override void OnPointerEnter(PointerEventData e) { base.OnPointerEnter(e); enter?.Invoke(e); }
        public override void OnPointerExit(PointerEventData e) { base.OnPointerExit(e); exit?.Invoke(e); }
        public void OnInitializePotentialDrag(PointerEventData e) { if (eager) e.useDragThreshold = false; }
        public void OnPointerDown(PointerEventData e) { HintCard.Hush(null); down?.Invoke(e); } public void OnPointerUp(PointerEventData e) => up?.Invoke(e); public void OnPointerClick(PointerEventData e) { if (!e.dragging) click?.Invoke(e); }
        public void OnBeginDrag(PointerEventData e) => begin?.Invoke(e); public void OnDrag(PointerEventData e) => drag?.Invoke(e); public void OnEndDrag(PointerEventData e) => end?.Invoke(e);
        public void OnScroll(PointerEventData e) { if (wheel != null) wheel(e); else if (transform.parent != null) ExecuteEvents.ExecuteHierarchy(transform.parent.gameObject, e, ExecuteEvents.scrollHandler); }
    }

    // ------------------------------------------------------------------ small pictures

    /// <summary>The tools' little pictures, drawn from lines on a sheet of 24 by 24 (M: go to, L: line, C: curve, O: ring, D: dot, Z: close, F at the front: filled).</summary>
    static class Icons
    {
        static readonly Dictionary<string, string> Lines = new Dictionary<string, string>
        {
            ["brush"] = "M20 3 L10.5 12.5 M14 9 L16.5 11 M9.5 12 C5 12 6 17 3 19 C7 21 13 20 12.5 14.5", ["eraser"] = "M8 20 L3.5 15.5 L14 5 L20 11 L11 20 Z M8.7 10.3 L14.8 16.3 M11 20 L20 20", ["line"] = "M5 19 L19 5 D5 19 1.8 D19 5 1.8", ["circle"] = "O12 12 8", ["square"] = "M4.5 5.5 L19.5 5.5 L19.5 18.5 L4.5 18.5 Z",
            ["heart"] = "M12 20 C4 14 3 10.5 3.4 8.2 C4.2 4 10 3.4 12 7.4 C14 3.4 19.8 4 20.6 8.2 C21 10.5 20 14 12 20 Z", ["star"] = "M12 3 L14.6 9 L21 9.6 L16.2 14 L17.6 20.4 L12 17 L6.4 20.4 L7.8 14 L3 9.6 L9.4 9 Z", ["fill"] = "M5 11 L12 4 L19 11 L12 18 Z M12 4 L9.5 1.8 M5 11 L19 11 M20.5 15 C22.5 18 21.8 20 20.5 20 C19.2 20 18.5 18 20.5 15 Z", ["move"] = "M12 3 L12 21 M3 12 L21 12 M9.5 5.5 L12 3 L14.5 5.5 M9.5 18.5 L12 21 L14.5 18.5 M5.5 9.5 L3 12 L5.5 14.5 M18.5 9.5 L21 12 L18.5 14.5",
            ["pick"] = "M14 7 L17 10 L8 19 L4.5 19.5 L5 16 Z M12.5 5.5 L18.5 11.5 M16 8 L18.5 5.5", ["undo"] = "M8.5 4.5 L4 9 L8.5 13.5 M4 9 L14 9 C21 9 21 19 14 19 L9 19", ["redo"] = "M15.5 4.5 L20 9 L15.5 13.5 M20 9 L10 9 C3 9 3 19 10 19 L15 19", ["clear"] = "M4.5 6.5 L19.5 6.5 M9 6.5 L9.5 3.5 L14.5 3.5 L15 6.5 M6.5 6.5 L7.5 20.5 L16.5 20.5 L17.5 6.5 M10 10 L10.4 17 M14 10 L13.6 17",
            ["plus"] = "M12 4 L12 20 M4 12 L20 12", ["minus"] = "M4 12 L20 12", ["close"] = "M5.5 5.5 L18.5 18.5 M18.5 5.5 L5.5 18.5", ["play"] = "F M7 4 L20 12 L7 20 Z", ["pause"] = "F M6 4 L10 4 L10 20 L6 20 Z M14 4 L18 4 L18 20 L14 20 Z", ["stop"] = "F M5.5 5.5 L18.5 5.5 L18.5 18.5 L5.5 18.5 Z", ["start"] = "M6 4.5 L6 19.5 M19 5 L9.5 12 L19 19 Z", ["paste"] = "M8 4.5 L5 4.5 L5 21 L19 21 L19 4.5 L16 4.5 M8.5 3 L15.5 3 L15.5 7 L8.5 7 Z M8.5 12 L15.5 12 M8.5 16 L13.5 16",
            ["folder"] = "M3 19.5 L3 5 L9.5 5 L11.5 8 L21 8 L21 19.5 Z", ["phone"] = "M7 2.5 L17 2.5 L17 21.5 L7 21.5 Z M10.5 18.5 L13.5 18.5", ["stack"] = "M12 3 L21 8 L12 13 L3 8 Z M3 12 L12 17 L21 12 M3 16 L12 21 L21 16", ["copy"] = "M8.5 8.5 L20 8.5 L20 20 L8.5 20 Z M15.5 8.5 L15.5 4 L4 4 L4 15.5 L8.5 15.5", ["pen"] = "M4 20 L5 15.5 L16 4.5 L19.5 8 L8.5 19 Z M13.5 7 L17 10.5",
            ["sliders"] = "M4 7 L20 7 M4 17 L20 17 D9 7 3 D15 17 3", ["moon"] = "M14 3 C6 4 4.5 14 10 18.5 C13.5 21 18.5 20 20.5 16 C13 17.5 9.5 9.5 14 3 Z", ["music"] = "M9 18 L9 5 L19.5 3 L19.5 16 O6.6 18 2.5 O17.1 16 2.5", ["box"] = "M3.5 8 L12 4 L20.5 8 L20.5 17 L12 21 L3.5 17 Z M3.5 8 L12 12 L20.5 8 M12 12 L12 21", ["rocket"] = "M12 2.5 C16.5 6 16.5 11 15 16 L9 16 C7.5 11 7.5 6 12 2.5 Z M8.3 11 L5 15 L5.5 18.5 L9 16 M15.7 11 L19 15 L18.5 18.5 L15 16 M12 18.5 L12 21.5 O12 9 1.6",
            ["picture"] = "M3 4.5 L21 4.5 L21 19.5 L3 19.5 Z M3 16 L8.5 10.5 L13 15 L16 12 L21 17 O15.8 8.6 1.4", ["search"] = "O10.5 10.5 6.5 M15.4 15.4 L21 21", ["send"] = "M12 15 L12 3 M7.5 7.5 L12 3 L16.5 7.5 M4 13 L4 20.5 L20 20.5 L20 13", ["bring"] = "M12 3 L12 15 M7.5 10.5 L12 15 L16.5 10.5 M4 13 L4 20.5 L20 20.5 L20 13", ["left"] = "M15 4.5 L7.5 12 L15 19.5", ["right"] = "M9 4.5 L16.5 12 L9 19.5", ["check"] = "M4 12.5 L9.5 18 L20 6",
            ["mirror"] = "M12 2.5 L12 21.5 M9 6 L3 18 L9 18 Z M15 6 L21 18 L15 18 Z", ["around"] = "M12 12 L12 3 M12 12 L19.8 7.5 M12 12 L19.8 16.5 M12 12 L12 21 M12 12 L4.2 16.5 M12 12 L4.2 7.5", ["onion"] = "O9.5 12 6 O14.5 12 6", ["spark"] = "M12 2.5 L12 8 M12 16 L12 21.5 M2.5 12 L8 12 M16 12 L21.5 12 M5.5 5.5 L8.8 8.8 M15.2 15.2 L18.5 18.5 M18.5 5.5 L15.2 8.8 M8.8 15.2 L5.5 18.5", ["hand"] = "M7 12 L7 6 M10.3 11 L10.3 4 M13.6 11 L13.6 4.6 M17 12 L17 7 M7 12 L4.5 10.5 M4.5 10.5 C5 16 7 21 12 21 C16 21 17 17 17 12",
            ["flipside"] = "M12 3 L12 21 M8 7 L3.5 12 L8 17 M16 7 L20.5 12 L16 17", ["up"] = "M4.5 15 L12 7.5 L19.5 15", ["down"] = "M4.5 9 L12 16.5 L19.5 9", ["glide"] = "M3 8 C8 3 12 13 21 7 M3 16 C8 11 12 21 21 15", ["clock"] = "O12 12 8.5 M12 7 L12 12 L15.5 14",
        };
        static readonly Dictionary<string, Sprite> _made = new Dictionary<string, Sprite>(); static Sprite _disc, _glow;
        const int N = 80;

        public static Sprite Of(string n)
        {
            if (_made.TryGetValue(n, out var s) && s != null) return s; var a = Lines.TryGetValue(n, out var l) ? Paint(l) : new byte[N * N]; var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "icon " + n, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear }; var px = new Color32[N * N]; for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, a[i]); t.SetPixels32(px); t.Apply(true); return _made[n] = Sprite.Create(t, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect);
        }
        /// <summary>The lines as a mask, rows from the bottom up.</summary>
        public static byte[] Paint(string l)
        {
            bool full = l[0] == 'F'; var seg = new List<Vector4>(); var dots = new List<Vector3>(); var f = l.Replace("M", " M ").Replace("L", " L ").Replace("C", " C ").Replace("O", " O ").Replace("D", " D ").Replace("Z", " Z ").Replace("F", " ").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); int i = 0; float X() => float.Parse(f[i++], CultureInfo.InvariantCulture); Vector2 at = default, first = default; void To(Vector2 p) { seg.Add(new Vector4(at.x, at.y, p.x, p.y)); at = p; }
            while (i < f.Length) switch (f[i++])
                {
                    case "M": at = first = new Vector2(X(), X()); break; case "L": To(new Vector2(X(), X())); break; case "Z": To(first); break; case "D": dots.Add(new Vector3(X(), X(), X())); break;
                    case "C": { var a = at; var b = new Vector2(X(), X()); var c = new Vector2(X(), X()); var d = new Vector2(X(), X()); for (int k = 1; k <= 10; k++) { float t = k / 10f, u = 1 - t; To(a * (u * u * u) + b * (3 * u * u * t) + c * (3 * u * t * t) + d * (t * t * t)); } break; }
                    case "O": { var c = new Vector2(X(), X()); float r = X(); at = c + new Vector2(r, 0); for (int k = 1; k <= 28; k++) { float g = k / 28f * Mathf.PI * 2; To(c + new Vector2(Mathf.Cos(g), Mathf.Sin(g)) * r); } break; }
                    default: return new byte[N * N];
                }
            var o = new byte[N * N]; const float z = 24f / N, half = 1.0f; for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                var p = new Vector2((x + 0.5f) * z, 24 - (y + 0.5f) * z); float d = 99; bool into = false; foreach (var s in seg) { float dx = s.z - s.x, dy = s.w - s.y, ll = dx * dx + dy * dy, t = ll > 0 ? Mathf.Clamp01(((p.x - s.x) * dx + (p.y - s.y) * dy) / ll) : 0, ex = p.x - s.x - dx * t, ey = p.y - s.y - dy * t; d = Mathf.Min(d, Mathf.Sqrt(ex * ex + ey * ey)); if (full && s.y > p.y != s.w > p.y && p.x < s.x + (p.y - s.y) / (s.w - s.y) * (s.z - s.x)) into = !into; }
                float a = Mathf.Clamp01((half - d) / z + 0.5f); if (into) a = 1; foreach (var q in dots) a = Mathf.Max(a, Mathf.Clamp01((q.z - Vector2.Distance(p, new Vector2(q.x, q.y))) / z + 0.5f)); o[y * N + x] = (byte)(a * 255);
            }
            return o;
        }
        static Sprite Round(Func<float, float> a) { const int n = 64; var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; var px = new Color32[n * n]; for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) px[y * n + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(a(new Vector2(x + 0.5f - n / 2f, y + 0.5f - n / 2f).magnitude / (n / 2f))))); t.SetPixels32(px); t.Apply(); return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100); }
        public static Sprite Disc => _disc != null ? _disc : _disc = Round(d => (0.97f - d) * 32);
        public static Sprite Glow => _glow != null ? _glow : _glow = Round(d => { d = Mathf.Clamp01(1 - d); return d * d * (3 - 2 * d); });
    }
}
