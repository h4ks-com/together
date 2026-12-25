using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Together.UI
{
    // The People screen's own pieces: everything on it is drawn here in the game's look (plum plates, pink edges,
    // the game's hand), nothing borrowed from the computer.
    public partial class PeopleScreen
    {
        static readonly Color Ink = Look.Bright, Faint = Look.Faint, Hot = Look.Hot, Soft = Look.Plate, Gold = Look.Warn;
        static readonly Color Well = new Color(0.20f, 0.04f, 0.18f, 0.92f);      // (where writing goes: darker than the plate it sits in)

        // ------------------------------------------------------------------ laying out

        static RectTransform Rect(Transform p, string n) { var r = new GameObject(n, typeof(RectTransform)).GetComponent<RectTransform>(); r.SetParent(p, false); return r; }
        static RectTransform Box(Transform p, string n, float x, float top, float w, float h) { var r = Rect(p, n); Place(r, x, top, w, h); return r; }
        static void Place(RectTransform r, float x, float top, float w, float h) { r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1); r.anchoredPosition = new Vector2(x, -top); r.sizeDelta = new Vector2(w, h); }
        static void Fill(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }
        static void Clear(Transform t) { for (int i = t.childCount - 1; i >= 0; i--) Destroy(t.GetChild(i).gameObject); }

        static Image Img(Transform p, string n, Color c, Sprite s, bool hit = false)
        {
            var i = new GameObject(n, typeof(RectTransform)).AddComponent<Image>(); i.transform.SetParent(p, false); i.color = c; i.sprite = s; i.raycastTarget = hit;
            return i;
        }

        /// <summary>A rounded plate of the game's.</summary>
        static Image Plate(Transform p, string n, Color c, float x, float top, float w, float h, bool hit = false)
        {
            var i = Img(p, n, c, MenuArt.Plate, hit); i.type = Image.Type.Sliced; i.pixelsPerUnitMultiplier = 1.2f; Place(i.rectTransform, x, top, w, h);
            return i;
        }

        static Text Say(Transform p, string words, int size, Color c, TextAnchor a, float x, float top, float w, float h)
        {
            var t = Look.Words(p, "Words", size, c, a); t.text = words ?? ""; Place(t.rectTransform, x, top, w, h);
            t.verticalOverflow = VerticalWrapMode.Truncate;
            return t;
        }

        /// <summary>A small heading over a group of things.</summary>
        static Text Head(Transform p, string words, float x, float top, float w = 730) => Say(p, words, 20, Faint, TextAnchor.MiddleLeft, x, top, w, 28);

        // ------------------------------------------------------------------ things to press

        /// <summary>Anything that can be pressed: it lightens under the pointer and does its thing on a click.</summary>
        public class Tap : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler, IPointerDownHandler, IPointerUpHandler
        {
            public Action act; public Image plate; public Color rest; public bool dead;
            bool _over, _down;
            void Show() { if (plate != null) plate.color = dead ? new Color(rest.r, rest.g, rest.b, rest.a * 0.45f) : _down ? Color.Lerp(rest, Color.black, 0.18f) : _over ? Color.Lerp(rest, Color.white, 0.16f) : rest; }
            public void Paint(Color c) { rest = c; Show(); }
            public void OnPointerEnter(PointerEventData e) { _over = true; Show(); }
            public void OnPointerExit(PointerEventData e) { _over = false; _down = false; Show(); }
            public void OnPointerDown(PointerEventData e) { _down = true; Show(); }
            public void OnPointerUp(PointerEventData e) { _down = false; Show(); }
            public void OnPointerClick(PointerEventData e) { if (!dead && e.button == PointerEventData.InputButton.Left) act?.Invoke(); }
        }

        static Tap Press(Transform p, string label, float x, float top, float w, float h, Color c, Action act, int size = 22, bool dead = false)
        {
            var plate = Plate(p, label, c, x, top, w, h, true);
            var tap = plate.gameObject.AddComponent<Tap>(); tap.plate = plate; tap.rest = c; tap.act = act; tap.dead = dead; tap.Paint(c);
            var t = Look.Words(plate.transform, "Words", size, dead ? Faint : Ink, TextAnchor.MiddleCenter); t.text = label; Fill(t.rectTransform);
            t.rectTransform.offsetMin = new Vector2(10, 0); t.rectTransform.offsetMax = new Vector2(-10, 0);
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 12; t.resizeTextMaxSize = size; t.verticalOverflow = VerticalWrapMode.Truncate;
            return tap;
        }

        /// <summary>A pill that is on or off; as wide as its word. Returns how wide it came out.</summary>
        static float Chip(Transform p, string label, bool on, float x, float top, Action act, int size = 20, float h = 40)
        {
            var probe = Look.Words(p, "Probe", size, Ink); probe.text = label; float w = Mathf.Ceil(probe.preferredWidth) + 30; DestroyImmediate(probe.gameObject);
            var tap = Press(p, label, x, top, w, h, on ? Hot : Soft, act, size);
            if (on) Ring(tap.transform, w, h);
            return w;
        }

        static void Ring(Transform plate, float w, float h)
        {
            var ring = Img(plate, "Chosen", Look.Edge, MenuArt.Plate); ring.type = Image.Type.Sliced; ring.pixelsPerUnitMultiplier = 1.2f;
            var r = ring.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = new Vector2(-3, -3); r.offsetMax = new Vector2(3, 3);
            ring.transform.SetAsFirstSibling();
            // (the plate itself is the parent, so the ring would be drawn over it: a copy of the plate goes back on top)
            var over = Img(plate, "Face", plate.GetComponent<Image>().color, MenuArt.Plate); over.type = Image.Type.Sliced; over.pixelsPerUnitMultiplier = 1.2f; Fill(over.rectTransform);
            over.transform.SetSiblingIndex(1);
        }

        /// <summary>A round paint to pick (empty: "as they are", drawn as a ring with a stroke through it).</summary>
        static void Swatch(Transform p, string hex, bool on, float x, float top, float d, Action act)
        {
            if (on) { var ring = Img(p, "Chosen", Look.Edge, Disc()); Place(ring.rectTransform, x - 5, top - 5, d + 10, d + 10); }
            Color c = hex.Length > 0 && ColorUtility.TryParseHtmlString("#" + hex, out var got) ? got : new Color(1, 1, 1, 0.14f);
            var dot = Img(p, "Paint " + hex, c, Disc(), true); Place(dot.rectTransform, x, top, d, d);
            var tap = dot.gameObject.AddComponent<Tap>(); tap.plate = dot; tap.rest = c; tap.act = act;
            if (hex.Length == 0) { var no = Img(dot.transform, "None", Ink, null); Place(no.rectTransform, d * 0.18f, d * 0.47f, d * 0.64f, d * 0.06f); no.rectTransform.pivot = new Vector2(0.5f, 0.5f); no.rectTransform.anchoredPosition = new Vector2(d / 2, -d / 2); no.rectTransform.localRotation = Quaternion.Euler(0, 0, 45); }
        }

        /// <summary>A bar to drag: the game's own (a well, a pink fill, a round knob).</summary>
        public class Slide : MonoBehaviour, IPointerDownHandler, IDragHandler
        {
            public Action<float> set; public RectTransform fill, knob; public float wide;
            public void Show(float t) { t = Mathf.Clamp01(t); fill.sizeDelta = new Vector2(Mathf.Max(18, wide * t), fill.sizeDelta.y); knob.anchoredPosition = new Vector2(wide * t - knob.sizeDelta.x / 2, knob.anchoredPosition.y); }
            void At(PointerEventData e)
            {
                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, e.position, e.pressEventCamera, out var local)) return;
                float t = Mathf.Clamp01(local.x / wide); Show(t); set?.Invoke(t);      // (the bar's pivot is its top left: x runs 0..wide)
            }
            public void OnPointerDown(PointerEventData e) => At(e);
            public void OnDrag(PointerEventData e) => At(e);
        }

        static Slide Slider(Transform p, float x, float top, float w, float at, Action<float> set)
        {
            var well = Plate(p, "Bar", Well, x, top, w, 18, true);
            var hit = Img(well.transform, "Reach", new Color(0, 0, 0, 0.004f), null, true); Place(hit.rectTransform, -14, -16, w + 28, 50);
            var fill = Plate(well.transform, "Fill", Hot, 0, 0, 20, 18);
            var knob = Img(well.transform, "Knob", Look.Bright, Disc()); Place(knob.rectTransform, 0, -9, 36, 36);
            var s = well.gameObject.AddComponent<Slide>(); s.set = set; s.fill = fill.rectTransform; s.knob = knob.rectTransform; s.wide = w; s.Show(at);
            return s;
        }

        /// <summary>Somewhere to type, in the game's hand.</summary>
        static InputField Field(Transform p, string text, string hint, float x, float top, float w, float h, int most, bool lines, Action<string> typing, Action<string> done)
        {
            var well = Plate(p, "Field", Well, x, top, w, h, true);
            var t = Look.Words(well.transform, "Typed", lines ? 21 : 26, Ink, lines ? TextAnchor.UpperLeft : TextAnchor.MiddleLeft); Fill(t.rectTransform);
            t.rectTransform.offsetMin = new Vector2(16, lines ? 10 : 2); t.rectTransform.offsetMax = new Vector2(-16, lines ? -10 : -2); t.supportRichText = false;
            t.verticalOverflow = VerticalWrapMode.Truncate; t.horizontalOverflow = lines ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            var ph = Look.Words(well.transform, "Hint", lines ? 21 : 24, new Color(1f, 0.82f, 0.94f, 0.40f), lines ? TextAnchor.UpperLeft : TextAnchor.MiddleLeft); Fill(ph.rectTransform);
            ph.rectTransform.offsetMin = t.rectTransform.offsetMin; ph.rectTransform.offsetMax = t.rectTransform.offsetMax; ph.text = hint ?? ""; ph.verticalOverflow = VerticalWrapMode.Truncate;
            if (!lines) well.gameObject.AddComponent<RectMask2D>();
            var f = well.gameObject.AddComponent<InputField>();
            f.textComponent = t; f.placeholder = ph; f.targetGraphic = well; f.transition = Selectable.Transition.None;
            f.lineType = lines ? InputField.LineType.MultiLineNewline : InputField.LineType.SingleLine; f.characterLimit = most;
            f.customCaretColor = true; f.caretColor = Color.white; f.caretWidth = 2; f.selectionColor = new Color(1f, 0.6f, 0.85f, 0.5f);
            f.text = text ?? "";
            if (typing != null) f.onValueChanged.AddListener(v => typing(v));
            if (done != null) f.onEndEdit.AddListener(v => done(v));
            return f;
        }

        /// <summary>A window on a long list: the wheel moves it, and a thin pink thread at the side shows where it is.</summary>
        public class Wheel : MonoBehaviour, IScrollHandler
        {
            public RectTransform inside, thread; public float tall, high; public bool across; public Action<float> moved;
            public float at;
            public void OnScroll(PointerEventData e) { Go(at - e.scrollDelta.y * 60f); }
            public void Go(float to)
            {
                at = Mathf.Clamp(to, 0, Mathf.Max(0, tall - high));
                inside.anchoredPosition = across ? new Vector2(-at, 0) : new Vector2(0, at);
                if (thread != null) { bool need = tall > high + 1; thread.gameObject.SetActive(need); if (need) { float part = high / tall; thread.sizeDelta = new Vector2(thread.sizeDelta.x, high * part); thread.anchoredPosition = new Vector2(thread.anchoredPosition.x, -(high - high * part) * (at / (tall - high))); } }
                moved?.Invoke(at);
            }
        }

        static Wheel Window(Transform p, float x, float top, float w, float h, bool across = false)
        {
            var view = Img(p, "Window", new Color(0, 0, 0, 0.004f), null, true); Place(view.rectTransform, x, top, w, h);
            view.gameObject.AddComponent<RectMask2D>();
            var inside = Box(view.transform, "Inside", 0, 0, w, h);
            var wheel = view.gameObject.AddComponent<Wheel>(); wheel.inside = inside; wheel.high = across ? w : h; wheel.across = across;
            if (!across) { var thread = Plate(p, "Thread", Look.Edge, x + w + 6, top, 5, h); thread.rectTransform.pivot = new Vector2(0, 1); wheel.thread = thread.rectTransform; }
            return wheel;
        }

        // ------------------------------------------------------------------ drawn by hand

        static readonly Dictionary<string, Sprite> _art = new Dictionary<string, Sprite>();

        /// <summary>A shape drawn from a yes/no rule over the unit square (y up), smoothed at the edges.</summary>
        static Sprite Draw(string name, int px, Func<float, float, bool> inside)
        {
            if (_art.TryGetValue(name, out var had) && had != null) return had;
            var t = new Texture2D(px, px, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; var c = new Color32[px * px];
            for (int y = 0; y < px; y++) for (int x = 0; x < px; x++)
            {
                int n = 0;
                for (int j = 0; j < 4; j++) for (int i = 0; i < 4; i++) if (inside((x + (i + 0.5f) / 4f) / px, (y + (j + 0.5f) / 4f) / px)) n++;
                c[y * px + x] = new Color32(255, 255, 255, (byte)(n * 255 / 16));
            }
            t.SetPixels32(c); t.Apply();
            return _art[name] = Sprite.Create(t, new Rect(0, 0, px, px), new Vector2(0.5f, 0.5f), 100);
        }

        static bool In(float x, float y, float cx, float cy, float r) => (x - cx) * (x - cx) + (y - cy) * (y - cy) < r * r;
        static bool Sq(float x, float y, float x0, float y0, float x1, float y1) => x > x0 && x < x1 && y > y0 && y < y1;
        static float Far(float x, float y, float cx, float cy) => Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));

        static Sprite Disc() => Draw("disc", 96, (x, y) => In(x, y, 0.5f, 0.5f, 0.49f));

        /// <summary>The picture on a category's tile.</summary>
        static Sprite Icon(string kind) => kind switch
        {
            // a head and shoulders
            "who" => Draw("who", 128, (x, y) => In(x, y, 0.5f, 0.66f, 0.19f) || (y < 0.42f && y > 0.10f && (x - 0.5f) * (x - 0.5f) / (0.34f * 0.34f) + (y - 0.10f) * (y - 0.10f) / (0.32f * 0.32f) < 1f)),
            // a shirt: body, sleeves, a scooped neck
            "looks" => Draw("looks", 128, (x, y) => (Sq(x, y, 0.30f, 0.10f, 0.70f, 0.80f) || (y > 0.50f && y < 0.80f && Mathf.Abs(x - 0.5f) < 0.20f + (y - 0.40f) * 0.62f && Mathf.Abs(x - 0.5f) < 0.44f)) && !In(x, y, 0.5f, 0.84f, 0.12f)),
            // a mouth of sound: a dot and three arcs
            "voice" => Draw("voice", 128, (x, y) =>
            {
                float d = Far(x, y, 0.20f, 0.5f); if (d < 0.11f) return true;
                if (Mathf.Abs(Mathf.Atan2(y - 0.5f, x - 0.20f)) > 0.82f) return false;
                return Mathf.Abs(d - 0.28f) < 0.04f || Mathf.Abs(d - 0.47f) < 0.04f || Mathf.Abs(d - 0.66f) < 0.04f;
            }),
            // a house: walls, a roof, a door cut out
            "home" => Draw("home", 128, (x, y) => (Sq(x, y, 0.22f, 0.10f, 0.78f, 0.52f) && !Sq(x, y, 0.42f, 0.10f, 0.58f, 0.36f)) || (y >= 0.50f && y < 0.90f && Mathf.Abs(x - 0.5f) < (0.90f - y) * 1.12f)),
            // a case with a handle
            "work" => Draw("work", 128, (x, y) => (Sq(x, y, 0.12f, 0.14f, 0.88f, 0.64f) && !Sq(x, y, 0.12f, 0.385f, 0.88f, 0.42f)) || Sq(x, y, 0.44f, 0.34f, 0.56f, 0.47f) || (Sq(x, y, 0.34f, 0.64f, 0.66f, 0.82f) && !Sq(x, y, 0.41f, 0.64f, 0.59f, 0.75f))),
            // a clock at ten past ten or so
            "day" => Draw("day", 128, (x, y) =>
            {
                float d = Far(x, y, 0.5f, 0.5f); if (d > 0.34f && d < 0.42f) return true;
                return Sq(x, y, 0.47f, 0.47f, 0.53f, 0.76f) || Sq(x, y, 0.47f, 0.47f, 0.70f, 0.53f);
            }),
            // a speech bubble with its tail
            "lines" => Draw("lines", 128, (x, y) =>
            {
                float bx = Mathf.Max(Mathf.Abs(x - 0.5f) - 0.26f, 0), by = Mathf.Max(Mathf.Abs(y - 0.58f) - 0.14f, 0);
                if (bx * bx + by * by < 0.12f * 0.12f) return true;
                return y < 0.34f && y > 0.10f && x > 0.26f && x < 0.26f + (y - 0.10f) * 0.75f;
            }),
            // dice: a tilted square with pips cut out
            "dice" => Draw("dice", 128, (x, y) =>
            {
                float c = 0.9659f, s = 0.2588f, u = (x - 0.5f) * c + (y - 0.5f) * s, v = -(x - 0.5f) * s + (y - 0.5f) * c;
                float bx = Mathf.Max(Mathf.Abs(u) - 0.25f, 0), by = Mathf.Max(Mathf.Abs(v) - 0.25f, 0); if (bx * bx + by * by > 0.09f * 0.09f) return false;
                return !(In(u, v, 0, 0, 0.055f) || In(u, v, -0.17f, 0.17f, 0.055f) || In(u, v, 0.17f, -0.17f, 0.055f) || In(u, v, 0.17f, 0.17f, 0.055f) || In(u, v, -0.17f, -0.17f, 0.055f));
            }),
            // a plus, for somebody new
            "plus" => Draw("plus", 128, (x, y) => Sq(x, y, 0.44f, 0.18f, 0.56f, 0.82f) || Sq(x, y, 0.18f, 0.44f, 0.82f, 0.56f)),
            _ => Disc(),
        };

        static Sprite _glow;
        /// <summary>A soft round light, for behind the person on the stand.</summary>
        static Sprite Glow()
        {
            if (_glow != null) return _glow;
            const int px = 128; var t = new Texture2D(px, px, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; var c = new Color32[px * px];
            for (int y = 0; y < px; y++) for (int x = 0; x < px; x++) { float d = Mathf.Clamp01(1 - new Vector2((x + 0.5f) / px * 2 - 1, (y + 0.5f) / px * 2 - 1).magnitude); c[y * px + x] = new Color32(255, 255, 255, (byte)(d * d * (3 - 2 * d) * 255)); }
            t.SetPixels32(c); t.Apply();
            return _glow = Sprite.Create(t, new Rect(0, 0, px, px), new Vector2(0.5f, 0.5f), 100);
        }
    }
}
