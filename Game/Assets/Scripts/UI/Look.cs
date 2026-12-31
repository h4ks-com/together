using UnityEngine;
using UnityEngine.UI;

namespace Together.UI
{
    /// <summary>
    /// The game's one look (her choice of 2026-12-22: "plum everywhere"): plum panels, pale pink writing, a hot pink
    /// for what is chosen or pressed. Every screen, card, hint and label takes its colours and its panels from here,
    /// so no part of the game can drift into a look of its own. Nothing is drawn as bare writing over the world:
    /// writing always sits on a panel (Look.Panel, Look.Line). The phone's own screens are the phone's (her choice).
    /// </summary>
    public static class Look
    {
        /// <summary>A panel over the game: plum, a little of the world showing through.</summary>
        public static readonly Color Plate = new Color(0.42f, 0.17f, 0.40f, 0.90f);
        /// <summary>A row or a button on a backdrop of the menu's own (lighter, so rows read as rows).</summary>
        public static readonly Color Row = new Color(0.42f, 0.17f, 0.40f, 0.78f);
        /// <summary>A panel that must hide what is behind it (a picker over the game, a box asking a question).</summary>
        public static readonly Color Solid = new Color(0.36f, 0.12f, 0.34f, 0.97f);
        /// <summary>Behind a whole page: the menu's own deep plum, never black.</summary>
        public static readonly Color Deep = new Color(0.30f, 0.07f, 0.27f, 0.97f);
        /// <summary>A card to pick with a picture on it (a thing in the builder, a tool): lighter, so the picture reads.</summary>
        public static readonly Color Tile = new Color(0.53f, 0.28f, 0.51f, 1f);
        /// <summary>Chosen, pressed, pointed at; a key's cap.</summary>
        public static readonly Color Hot = new Color(0.80f, 0.20f, 0.56f, 0.97f);
        /// <summary>The thin pink line round a card, and small marks.</summary>
        public static readonly Color Edge = new Color(1.00f, 0.47f, 0.74f);
        /// <summary>Writing.</summary>
        public static readonly Color Ink = new Color(1.00f, 0.84f, 0.96f);
        /// <summary>Writing that matters most: headings, values, what a key does.</summary>
        public static readonly Color Bright = new Color(1.00f, 0.93f, 0.98f);
        /// <summary>Writing that matters least.</summary>
        public static readonly Color Faint = new Color(1.00f, 0.82f, 0.94f, 0.62f);
        /// <summary>The soft shadow under a panel and behind writing.</summary>
        public static readonly Color Shade = new Color(0.16f, 0.03f, 0.14f, 0.90f);
        /// <summary>Something is wrong (the words must say what, as well).</summary>
        public static readonly Color Warn = new Color(1.00f, 0.80f, 0.42f);

        /// <summary>A test wants the on-screen pieces made even in a game run with no window.</summary>
        public static bool Testing;

        static float Lin(float c) => c <= 0.04045f ? c / 12.92f : Mathf.Pow((c + 0.055f) / 1.055f, 2.4f);
        public static float Light(Color c) => 0.2126f * Lin(c.r) + 0.7152f * Lin(c.g) + 0.0722f * Lin(c.b);
        /// <summary>How well one colour reads on another (1: not at all; 4.5 and up: comfortably).</summary>
        public static float Contrast(Color a, Color b) { float x = Light(a), y = Light(b); return (Mathf.Max(x, y) + 0.05f) / (Mathf.Min(x, y) + 0.05f); }

        /// <summary>Where a line of writing's words really are, inside its rectangle (its own space).</summary>
        public static Rect WordsRect(Text t)
        {
            var r = t.rectTransform.rect;
            float w = Mathf.Min(r.width, t.preferredWidth), h = t.verticalOverflow == VerticalWrapMode.Overflow ? t.preferredHeight : Mathf.Min(r.height, t.preferredHeight);
            int col = (int)t.alignment % 3, row = (int)t.alignment / 3;
            float x = col == 0 ? r.xMin : col == 2 ? r.xMax - w : r.center.x - w / 2;
            float y = row == 0 ? r.yMax - h : row == 2 ? r.yMin : r.center.y - h / 2;
            return new Rect(x, y, w, h);
        }

        static Rect OnScreen(RectTransform rt, Rect local)
        {
            Vector3 a = rt.TransformPoint(new Vector3(local.xMin, local.yMin)), b = rt.TransformPoint(new Vector3(local.xMax, local.yMax));
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        static string PathOf(Transform t) { string s = t.name; for (int i = 0; i < 3 && t.parent != null; i++) { t = t.parent; s = t.name + "/" + s; } return s; }

        /// <summary>
        /// Looks at every piece of writing now on the screen (the phone's own screens aside) and says what is not of the
        /// game's look: writing with no panel behind it, a panel that is black or pale, writing that reads badly on its
        /// panel, writing in another hand. Returns how many pieces of writing it looked at.
        /// </summary>
        public static int Faults(System.Action<string> wrong)
        {
            var panels = new System.Collections.Generic.List<(Rect r, Graphic g, Canvas c)>();
            foreach (var g in Object.FindObjectsByType<Graphic>(FindObjectsSortMode.None))
            {
                if (g is Text || !g.isActiveAndEnabled || g.color.a < 0.3f || g.canvas == null) continue;
                var root = g.canvas.rootCanvas; if (root.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                panels.Add((OnScreen(g.rectTransform, g.rectTransform.rect), g, root));
            }
            int seen = 0;
            foreach (var t in Object.FindObjectsByType<Text>(FindObjectsSortMode.None))
            {
                if (!t.isActiveAndEnabled || string.IsNullOrWhiteSpace(t.text) || t.color.a < 0.05f || t.canvas == null) continue;
                var root = t.canvas.rootCanvas; if (root.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                if (t.GetComponentInParent<Together.Phone.PhoneDevice>() != null) continue;      // (the phone's screens are the phone's: her choice)
                var wr = OnScreen(t.rectTransform, WordsRect(t));
                // what a scrolling window cuts off isn't on the screen: only the part of the words inside it is looked at
                foreach (var m in t.GetComponentsInParent<RectMask2D>())
                {
                    if (!m.isActiveAndEnabled) continue;
                    var mr = OnScreen(m.rectTransform, m.rectTransform.rect);
                    wr = Rect.MinMaxRect(Mathf.Max(wr.xMin, mr.xMin), Mathf.Max(wr.yMin, mr.yMin), Mathf.Min(wr.xMax, mr.xMax), Mathf.Min(wr.yMax, mr.yMax));
                }
                if (wr.width < 2 || wr.height < 2) continue;
                seen++;
                string what = PathOf(t.transform) + " \"" + (t.text.Length > 28 ? t.text.Substring(0, 28).Replace('\n', ' ') + "…" : t.text.Replace('\n', ' ')) + "\"";
                if (t.font != Font) wrong(what + ": not in the game's hand (" + (t.font != null ? t.font.name : "no font") + ")");
                Graphic best = null; float bestArea = float.MaxValue;
                foreach (var (r, g, c) in panels)
                {
                    if (c != root || g.transform.IsChildOf(t.transform)) continue;
                    float ox = Mathf.Min(r.xMax, wr.xMax) - Mathf.Max(r.xMin, wr.xMin), oy = Mathf.Min(r.yMax, wr.yMax) - Mathf.Max(r.yMin, wr.yMin);
                    if (ox <= 0 || oy <= 0 || ox * oy < 0.85f * wr.width * wr.height) continue;
                    float area = r.width * r.height; if (area < bestArea) { bestArea = area; best = g; }
                }
                if (best == null) { wrong(what + ": bare writing, no panel behind it"); continue; }
                if (best is RawImage || (best is Image im && im.sprite != null && im.sprite != MenuArt.Plate && im.type != Image.Type.Sliced)) continue;      // (on a picture: a plan, a map, a photograph)
                var pc = best.color;
                if (Mathf.Max(pc.r, Mathf.Max(pc.g, pc.b)) < 0.14f) wrong(what + ": on a black panel (" + PathOf(best.transform) + ")");
                else if (Light(pc) > 0.6f && Contrast(pc, Color.white) < 1.6f) wrong(what + ": on a pale panel (" + PathOf(best.transform) + ")");
                else if (Contrast(t.color, pc) < 3f) wrong(what + $": hard to read, {Contrast(t.color, pc):0.0} to 1 on its panel (" + PathOf(best.transform) + ")");
            }
            return seen;
        }

        static Font _font;
        public static Font Font => _font != null ? _font : _font = Resources.Load<Font>("Fredoka") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        /// <summary>A rounded plum panel.</summary>
        public static Image Panel(Transform parent, string name, Color? colour = null, bool edge = false)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            if (edge)
            {
                var line = new GameObject("Edge", typeof(RectTransform)); line.transform.SetParent(go.transform, false);
                var li = line.AddComponent<Image>(); li.sprite = MenuArt.Plate; li.type = Image.Type.Sliced; li.pixelsPerUnitMultiplier = 1.2f; li.color = Edge; li.raycastTarget = false;
                var lr = li.rectTransform; lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one; lr.offsetMin = new Vector2(-2.5f, -2.5f); lr.offsetMax = new Vector2(2.5f, 2.5f);
                var fill = new GameObject("Fill", typeof(RectTransform)); fill.transform.SetParent(go.transform, false);
                var fi = fill.AddComponent<Image>(); fi.sprite = MenuArt.Plate; fi.type = Image.Type.Sliced; fi.pixelsPerUnitMultiplier = 1.2f; fi.color = colour ?? Solid; fi.raycastTarget = false;
                var fr = fi.rectTransform; fr.anchorMin = Vector2.zero; fr.anchorMax = Vector2.one; fr.offsetMin = fr.offsetMax = Vector2.zero;
                return fi;
            }
            var img = go.AddComponent<Image>();
            img.sprite = MenuArt.Plate; img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 1.2f; img.color = colour ?? Plate; img.raycastTarget = false;
            return img;
        }

        /// <summary>Writing in the game's hand.</summary>
        public static Text Words(Transform parent, string name, int size, Color? colour = null, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = Font; t.fontSize = size; t.color = colour ?? Ink; t.alignment = anchor; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        /// <summary>Puts a panel of the game's look behind writing that already exists, kept as big as its words and
        /// gone whenever they are (for a line that many places write to; new things use Look.Line).</summary>
        public static Behind Back(Text words, float padX = 18f, float padY = 10f)
        {
            var img = Panel(words.transform.parent, words.name + " panel");
            img.transform.SetSiblingIndex(words.transform.GetSiblingIndex());      // (just under the words)
            var b = img.gameObject.AddComponent<Behind>(); b.words = words; b.padX = padX; b.padY = padY;
            var le = img.gameObject.AddComponent<LayoutElement>(); le.ignoreLayout = true;
            return b;
        }

        public class Behind : MonoBehaviour
        {
            public Text words; public float padX, padY;
            Image _img; RectTransform _rt; string _was; Vector3 _at; Vector2 _size; int _font;
            void Awake() { _img = GetComponent<Image>(); _rt = (RectTransform)transform; _rt.anchorMin = _rt.anchorMax = _rt.pivot = new Vector2(0.5f, 0.5f); }
            void LateUpdate()
            {
                using var tookHere = Hitches.Took("screens on top");
                bool on = words != null && words.enabled && words.gameObject.activeInHierarchy && !string.IsNullOrWhiteSpace(words.text) && words.color.a > 0.02f;
                if (_img.enabled != on) _img.enabled = on;
                if (!on) { _was = null; return; }
                var c = _img.color; float a = Plate.a * Mathf.Clamp01(words.color.a); if (!Mathf.Approximately(c.a, a)) _img.color = new Color(Plate.r, Plate.g, Plate.b, a);
                var wr = words.rectTransform; var r = wr.rect;
                if (words.text == _was && wr.position == _at && r.size == _size && words.fontSize == _font) return;
                _was = words.text; _at = wr.position; _size = r.size; _font = words.fontSize;
                float w = Mathf.Min(r.width, words.preferredWidth), h = words.verticalOverflow == VerticalWrapMode.Overflow ? words.preferredHeight : Mathf.Min(r.height, words.preferredHeight);
                int col = (int)words.alignment % 3, row = (int)words.alignment / 3;      // (left, middle, right; top, middle, bottom)
                float x = col == 0 ? r.xMin + w / 2 : col == 2 ? r.xMax - w / 2 : r.center.x;
                float y = row == 0 ? r.yMax - h / 2 : row == 2 ? r.yMin + h / 2 : r.center.y;
                _rt.localPosition = transform.parent.InverseTransformPoint(wr.TransformPoint(new Vector3(x, y, 0)));
                _rt.sizeDelta = new Vector2(w + padX * 2, h + padY * 2);
            }
        }

        /// <summary>
        /// One or more lines of writing on a panel that is always exactly as big as its words (the panel is never
        /// there without them, and they are never there without it). Set what it says with Line.Say.
        /// </summary>
        public class Line
        {
            public readonly RectTransform rt; readonly Image _plate; readonly Text _main, _under; readonly float _most;
            string _saidMain, _saidUnder; Color _saidColour;

            /// <summary>anchor: where on the screen (0..1), which is also the point of the panel that stays put.</summary>
            public Line(Transform canvas, string name, Vector2 anchor, Vector2 offset, int size, int underSize = 0, float mostWide = 900f)
            {
                _plate = Panel(canvas, name); rt = _plate.rectTransform; _most = mostWide;
                rt.anchorMin = rt.anchorMax = anchor; rt.pivot = anchor; rt.anchoredPosition = offset;
                _main = Words(rt, "Words", size, Bright, TextAnchor.UpperCenter);
                if (underSize > 0) _under = Words(rt, "Under", underSize, Ink, TextAnchor.UpperCenter);
                rt.gameObject.SetActive(false);
            }

            public bool Shown => rt.gameObject.activeSelf;
            public void Hide() { if (rt.gameObject.activeSelf) rt.gameObject.SetActive(false); }

            public void Say(string main, string under = null, bool warn = false, float alpha = 1f)
            {
                main = Units.Text(main ?? ""); under = _under != null ? Units.Text(under ?? "") : "";      // (measurements as this player reads them)
                if (main.Length == 0 && under.Length == 0) { Hide(); return; }
                if (!rt.gameObject.activeSelf) rt.gameObject.SetActive(true);
                var colour = warn ? Warn : Bright;
                if (main != _saidMain || under != _saidUnder || colour != _saidColour)
                {
                    _saidMain = main; _saidUnder = under; _saidColour = colour;
                    _main.text = main; _main.color = colour; if (_under != null) _under.text = under;
                    const float padX = 26f, padY = 13f, gap = 4f;
                    float w = 0, hMain = 0, hUnder = 0;
                    if (main.Length > 0) { Size(_main, out float mw, out hMain); w = mw; }
                    if (under.Length > 0) { Size(_under, out float uw, out hUnder); w = Mathf.Max(w, uw); }
                    _main.gameObject.SetActive(main.Length > 0); if (_under != null) _under.gameObject.SetActive(under.Length > 0);
                    float h = hMain + hUnder + (hMain > 0 && hUnder > 0 ? gap : 0);
                    rt.sizeDelta = new Vector2(w + padX * 2, h + padY * 2);
                    Put(_main.rectTransform, padX, padY, w, hMain);
                    if (_under != null) Put(_under.rectTransform, padX, padY + hMain + (hMain > 0 ? gap : 0), w, hUnder);
                }
                var pc = new Color(Plate.r, Plate.g, Plate.b, Plate.a * alpha); if (_plate.color != pc) _plate.color = pc;
                var mc = new Color(colour.r, colour.g, colour.b, alpha); if (_main.color != mc) _main.color = mc;
                if (_under != null) { var uc = new Color(Ink.r, Ink.g, Ink.b, alpha); if (_under.color != uc) _under.color = uc; }
            }

            void Size(Text t, out float w, out float h)
            {
                t.rectTransform.sizeDelta = new Vector2(_most, 10);
                w = Mathf.Min(_most, Mathf.Ceil(t.preferredWidth) + 2); h = Mathf.Ceil(t.preferredHeight) + 2;
            }

            static void Put(RectTransform r, float left, float top, float w, float h)
            {
                r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0, 1);
                r.anchoredPosition = new Vector2(left, -top); r.sizeDelta = new Vector2(w, h);
            }
        }
    }
}
