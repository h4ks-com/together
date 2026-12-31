using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Unity.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Together.Fireworks
{
    /// <summary>The studio's drawing sheet: a square of night with glowing paint, tools on the left, colors on the right, and small, at the side, what it will be in stars.</summary>
    public sealed partial class Studio
    {
        enum Tool { Brush, Eraser, Line, Circle, Rectangle, Heart, Star, Fill, Pick, Move }

        sealed class Pad
        {
            public Drawing d = new Drawing(); public Frame f; public Item item, after; public Texture2D tex, before; public RectTransform root, view, sheet, ring; public RawImage pic, onion; public float zoom = 1; public Vector2 off; public int seen, kept, starred; public float changed; public SkyView stars; public CancellationTokenSource turning;
            public bool painting, forming, panning; public Vector2 from, last; public Tap undo, redo; public Text zoomSay; public readonly List<Tap> tools = new List<Tap>(); public Hues hues; public RectTransform right; public Transform memory; public bool used; public string name;
        }
        Pad _pad; Tool _tool = Tool.Brush; static float _wide = 16, _glow = 0.55f; static bool _filled, _steady, _onionOn = true; static Drawing.Mirror _mirror; static int _parts = 6; static Color32 _color = new Color32(255, 92, 168, 255);
        const float ViewSize = 960; float SheetSize => ViewSize * _pad.zoom; float Dot => SheetSize / Drawing.N;

        /// <summary>Opens the sheet: on a picture of the show, or on a new one (next: with the last picture faintly under it).</summary>
        void Draw(Item i, bool next = false)
        {
            Popped(null); var p = _pad = new Pad(); var pics = Pics(); p.item = i; if (i != null) { p.f = Library.FrameOf(i.frame); if (p.f == null) { _pad = null; Note("That picture is missing."); return; } var s = SheetOf(p.f); if (s != null && s.w == Drawing.N && s.h == Drawing.N) p.d.Start(s.px); else if (s != null) p.d.Start(Fitted(s)); p.name = p.f.name; }
            else { p.name = NextName("Drawing"); p.after = next ? _chosen : null; } p.seen = p.kept = p.starred = p.d.Version; p.d.mirror = _mirror; p.d.parts = _parts; p.d.steady = _steady;
            var was = i != null ? pics.ElementAtOrDefault(pics.IndexOf(i) - 1) : p.after ?? pics.LastOrDefault(); if (i != null && pics.IndexOf(i) == 0) was = null;
            _headBar.gameObject.SetActive(false); _page.gameObject.SetActive(false); p.root = Kit.Rect(_root, "Drawing"); Kit.Fill(p.root); p.root.SetSiblingIndex(_over.GetSiblingIndex()); var r = p.root;

            // left: tools
            var left = Kit.Plate(r, "Tools", Kit.Panel, 24, 20, 430, 1040, true).transform; (string ic, string say)[] tools = { ("brush", "Brush (B)"), ("eraser", "Eraser (E)"), ("line", "Line (L). Hold Shift for straight ones"), ("circle", "Circle. Hold Shift for a round one"), ("square", "Rectangle. Hold Shift for a square"), ("heart", "Heart"), ("star", "Star"), ("fill", "Pour color into a place (G)"), ("pick", "Take a color from the picture (I)"), ("move", "Move, turn, size or cut everything that is drawn (M)") };
            for (int k = 0; k < tools.Length; k++) { var t = (Tool)k; p.tools.Add(Kit.Press(left, null, tools[k].ic, 20 + k % 5 * 79, 20 + k / 5 * 79, 72, 72, Kit.Quiet, () => { if (t == Tool.Move) Lift(); else Use(t); }, tools[k].say)); }
            Kit.Slider(left, "How wide", 0, 1, Mathf.Log(_wide / 2f) / Mathf.Log(90f), 20, 190, 390, v => _wide = 2f * Mathf.Pow(90f, v), v => Mathf.RoundToInt(2f * Mathf.Pow(90f, v)).ToString(), "The [ and ] keys do this as well"); Kit.Slider(left, "Glow", 0, 1, _glow, 20, 268, 390, v => _glow = v, v => Mathf.RoundToInt(v * 100) + "%", "Soft light round the line");
            Kit.Switch(left, "Fill circles, hearts and stars", _filled, 20, 350, 390, 46, v => _filled = v); Kit.Switch(left, "Steady hand", _steady, 20, 402, 390, 46, v => p.d.steady = _steady = v, "The line follows a little behind and comes out smoother");
            Kit.Say(left, "Mirror", 22, 20, 456, 200, 34, Kit.Soft); var parts = Kit.Slider(left, "Parts", 2, 12, _parts, 20, 552, 390, v => p.d.parts = _parts = Mathf.RoundToInt(v), v => Mathf.RoundToInt(v).ToString(), "How many times round", null, 1); parts.gameObject.SetActive(_mirror == Drawing.Mirror.Around); Kit.Choose(left, new[] { "Off", "Left, right", "Around" }, (int)_mirror, 20, 492, 390, 52, k => { p.d.mirror = _mirror = (Drawing.Mirror)k; parts.gameObject.SetActive(k == 2); }, new[] { null, "What you draw on one side appears on the other", "What you draw is repeated in a circle" }, 21);
            var small = Kit.Plate(left, "As stars", Kit.Well, 20, 640, 390, 380); Kit.Say(small.transform, "In stars", 21, 16, 6, 200, 34, Kit.Dim); var sp = Kit.Pic(small.transform, "Stars", null, 28, 40, 334, 334); p.stars = SkyView.Make(sp, 340, 340, false); if (p.f != null) Still(p.stars, p.f.Stars);

            // middle: the sheet
            var frame = Kit.Plate(r, "Frame", Kit.Quiet, 474, 14, ViewSize + 12, 1052); p.view = Kit.Box(frame.transform, "View", 6, 6, ViewSize, ViewSize); p.view.gameObject.AddComponent<RectMask2D>(); var pull = Kit.Img(p.view, "Night", new Color(0.030f, 0.016f, 0.058f, 1f), null, true); Kit.Fill(pull.rectTransform); p.sheet = Kit.Rect(p.view, "Sheet"); p.sheet.anchorMin = p.sheet.anchorMax = p.sheet.pivot = new Vector2(0.5f, 0.5f);
            var ground = Kit.Img(p.sheet, "Ground", new Color(0.055f, 0.030f, 0.105f, 1f)); Kit.Fill(ground.rectTransform); p.onion = Kit.Rect(p.sheet, "Before").gameObject.AddComponent<RawImage>(); Kit.Fill(p.onion.rectTransform); p.onion.raycastTarget = false; p.onion.enabled = false; p.pic = Kit.Rect(p.sheet, "Picture").gameObject.AddComponent<RawImage>(); Kit.Fill(p.pic.rectTransform); p.pic.raycastTarget = false; p.tex = new Texture2D(Drawing.N, Drawing.N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; p.pic.texture = p.tex;
            var bf = was != null ? Library.FrameOf(was.frame) : null; if (bf != null) { var s = SheetOf(bf); if (s != null) { p.before = new Texture2D(s.w, s.h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; p.before.SetPixels32(s.px); p.before.Apply(false, true); p.onion.texture = p.before; p.onion.color = new Color(1, 1, 1, 0.24f); p.onion.enabled = _onionOn; } }
            p.ring = Kit.Img(p.view, "Brush", new Color(1, 1, 1, 0.75f), Ring).rectTransform; p.ring.anchorMin = p.ring.anchorMax = p.ring.pivot = new Vector2(0.5f, 0.5f); var h = pull.gameObject.AddComponent<Pull>(); h.eager = true; h.down = SheetDown; h.up = SheetUp; h.wheel = e => Zoom(p.zoom * (e.scrollDelta.y > 0 ? 1.18f : 1 / 1.18f), e.position); h.enter = _ => p.ring.gameObject.SetActive(true); h.exit = _ => p.ring.gameObject.SetActive(false); p.ring.gameObject.SetActive(false);
            float y = ViewSize + 14; p.undo = Kit.Press(frame.transform, "Undo", "undo", 8, y, 138, 64, Kit.Idle, p.d.Undo, "Ctrl+Z"); p.redo = Kit.Press(frame.transform, "Redo", "redo", 154, y, 138, 64, Kit.Idle, p.d.Redo, "Ctrl+Y"); Kit.Press(frame.transform, "Clear", "clear", 300, y, 138, 64, Kit.Idle, p.d.Clear, "An empty sheet. Undo brings it back"); Kit.Press(frame.transform, null, "minus", 672, y, 64, 64, Kit.Idle, () => Zoom(p.zoom / 1.25f, null), "Further away"); p.zoomSay = Kit.Say(frame.transform, "100%", 23, 738, y, 84, 64, Kit.Ink, TextAnchor.MiddleCenter); Kit.Press(frame.transform, null, "plus", 824, y, 64, 64, Kit.Idle, () => Zoom(p.zoom * 1.25f, null), "Nearer. The wheel does it too; pull with the right button to move about"); Kit.Press(frame.transform, null, "square", 896, y, 64, 64, Kit.Idle, () => { p.zoom = 1; p.off = Vector2.zero; Framed(); }, "The whole sheet"); if (bf != null) { var on = Kit.Press(frame.transform, "Before", "onion", 460, y, 190, 64, Kit.Quiet, null, "The picture before this one, faintly under the sheet"); on.On = _onionOn; on.act = () => { _onionOn = !_onionOn; on.On = _onionOn; p.onion.enabled = _onionOn; }; }

            // right: name, colors, pictures
            p.right = Kit.Plate(r, "Right", Kit.Panel, 1466, 20, 430, 1040, true).rectTransform; Right(); Framed(); Use(_tool == Tool.Pick || _tool == Tool.Move ? Tool.Brush : _tool);
        }

        void Right()
        {
            var p = _pad; Kit.Empty(p.right); var t = p.right; Kit.Field(t, p.name, "Its name", 20, 20, 250, 60, 40, v => { if (v.Trim().Length > 0) { p.name = v.Trim(); if (p.f != null) { p.f.name = p.name; Library.Keep(p.f, null, null); } } }); Kit.Press(t, "Done", "check", 282, 20, 128, 60, Kit.Hot, DrawDone, "Back to the pile. Everything is kept (Esc)", 25);
            p.hues = Hues.Make(t, 20, 100, 390, 330, _color, c => { _color = c; if (_tool == Tool.Eraser || _tool == Tool.Pick) Use(Tool.Brush); }); Kit.Say(t, "Bright ones for the night", 21, 20, 500, 390, 34, Kit.Dim);
            string[] fixed_ = { "#FFFFFF", "#FFE08A", "#FFB347", "#FF7A4A", "#FF4D5E", "#FF5CA8", "#D68CFF", "#9B6BFF", "#5C8DFF", "#5CD6FF", "#4DE8B8", "#7DEB5C", "#C8F05A", "#1A1420" }; for (int i = 0; i < fixed_.Length; i++) Swatch(t, fixed_[i], 20 + i % 7 * 56.5f, 538 + i / 7 * 56); Kit.Say(t, "Colors you used", 21, 20, 652, 390, 34, Kit.Dim); p.memory = Kit.Box(t, "Used", 20, 690, 390, 52); Memory();
            Kit.Say(t, "Put a picture on the sheet", 21, 20, 762, 390, 34, Kit.Dim); if (Clip.Can) Kit.Press(t, "Paste", "paste", 20, 802, 190, 66, Kit.Idle, Paste, "Ctrl+V"); Kit.Press(t, "File", "folder", 220, 802, 190, 66, Kit.Idle, FromComputer, "A picture from this computer"); Kit.Press(t, "Phone", "phone", 20, 878, 190, 66, Kit.Idle, FromPhone, "A photo from your phone"); Kit.Press(t, "Library", "stack", 220, 878, 190, 66, Kit.Idle, FromLibrary, "One of your pictures"); Kit.Say(t, "Then move it, and draw over it.", 21, 20, 958, 390, 50, Kit.Dim);
        }
        void Swatch(Transform t, string hex, float x, float y) { var c = (Color)(Color32)Kinds.Paint(hex, "#FFFFFF"); Kit.Press(t, null, null, x, y, 50, 50, c, () => { _color = c; _pad.hues.Set(c); if (_tool == Tool.Eraser || _tool == Tool.Pick) Use(Tool.Brush); }); }
        static List<string> Used { get => PlayerPrefs.GetString("tg.fireworks.colors", "").Split(',').Where(x => x.Length == 7).ToList(); set => PlayerPrefs.SetString("tg.fireworks.colors", string.Join(",", value)); }
        void Memory() { if (_pad.memory == null) return; Kit.Empty(_pad.memory); var l = Used; for (int i = 0; i < Mathf.Min(7, l.Count); i++) Swatch(_pad.memory, l[i], i * 56.5f, 0); }
        void Remember(Color32 c) { var h = Kit.Hex(c); var l = Used; if (l.Count > 0 && l[0] == h) return; l.Remove(h); l.Insert(0, h); if (l.Count > 7) l.RemoveRange(7, l.Count - 7); Used = l; Memory(); }

        void Use(Tool t) { _tool = t; for (int i = 0; i < _pad.tools.Count; i++) _pad.tools[i].On = i == (int)t; }
        Drawing.Brush Now => new Drawing.Brush { wide = _wide, glow = _glow, color = _color, erase = _tool == Tool.Eraser };

        // ------------------------------------------------------------------ the pointer on the sheet

        Vector2 Spot(Vector2 screen) { RectTransformUtility.ScreenPointToLocalPointInRectangle(_pad.sheet, screen, null, out var l); return l / Dot + new Vector2(Drawing.N, Drawing.N) * 0.5f; }
        static bool ShiftHeld { get { var k = Keyboard.current; return k != null && (k.leftShiftKey.isPressed || k.rightShiftKey.isPressed); } }

        void SheetDown(PointerEventData e)
        {
            var p = _pad; if (p == null) return; if (e.button != PointerEventData.InputButton.Left) { p.panning = true; p.last = e.position; return; } if (_laid != null) return; var at = Spot(e.position); switch (_tool)
            {
                case Tool.Brush: case Tool.Eraser: p.painting = true; p.d.Begin(Now, at); if (_tool == Tool.Brush) Remember(_color); break;
                case Tool.Fill: Remember(_color); p.d.Fill(at, _color); break; case Tool.Pick: PickColor(at); break; case Tool.Move: break;
                default: p.forming = true; p.from = at; Remember(_color); break;
            }
        }
        void SheetUp(PointerEventData e) { var p = _pad; if (p == null) return; if (e.button != PointerEventData.InputButton.Left) { p.panning = false; return; } LetGo(); }
        void LetGo() { var p = _pad; if (p.painting) { p.painting = false; p.d.End(); } if (p.forming) { p.forming = false; p.d.FormEnd(); } }
        void PickColor(Vector2 at) { int x = (int)at.x, y = (int)at.y; if (x < 0 || y < 0 || x >= Drawing.N || y >= Drawing.N) return; var c = _pad.d.px[y * Drawing.N + x]; if (c.a < 20) { Note("There is no paint there."); return; } c.a = 255; _color = c; _pad.hues.Set(c); Use(Tool.Brush); }

        void Zoom(float to, Vector2? at)
        {
            var p = _pad; to = Mathf.Clamp(to, 0.5f, 12f); if (Mathf.Abs(to - 1) < 0.06f) to = 1; if (at != null) { RectTransformUtility.ScreenPointToLocalPointInRectangle(p.view, at.Value, null, out var l); l -= p.view.rect.center; p.off = l - (l - p.off) * (to / p.zoom); } else p.off *= to / p.zoom; p.zoom = to; Framed();
        }
        void Framed() { var p = _pad; float room = Mathf.Max(0, (SheetSize - ViewSize) / 2) + 240; p.off = new Vector2(Mathf.Clamp(p.off.x, -room, room), Mathf.Clamp(p.off.y, -room, room)); p.sheet.sizeDelta = new Vector2(SheetSize, SheetSize); p.sheet.anchoredPosition = p.off; p.zoomSay.text = Mathf.RoundToInt(p.zoom * 100) + "%"; if (_laid != null) LaidShow(); }

        void DrawKeys(Keyboard kb, bool ctrl, bool shift)
        {
            var p = _pad; if (_laid != null) { if (kb.enterKey.wasPressedThisFrame) LaidDown(); return; } if (ctrl) { if (kb.zKey.wasPressedThisFrame) { if (shift) p.d.Redo(); else p.d.Undo(); } else if (kb.yKey.wasPressedThisFrame) p.d.Redo(); return; }
            if (kb.bKey.wasPressedThisFrame) Use(Tool.Brush); else if (kb.eKey.wasPressedThisFrame) Use(Tool.Eraser); else if (kb.lKey.wasPressedThisFrame) Use(Tool.Line); else if (kb.gKey.wasPressedThisFrame) Use(Tool.Fill); else if (kb.iKey.wasPressedThisFrame) Use(Tool.Pick); else if (kb.mKey.wasPressedThisFrame) Lift(); else if (kb.leftBracketKey.wasPressedThisFrame) _wide = Mathf.Max(2, _wide / 1.2f); else if (kb.rightBracketKey.wasPressedThisFrame) _wide = Mathf.Min(180, _wide * 1.2f);
        }
        void DrawEsc() { if (_laid != null) LaidOff(); else DrawDone(); }

        void DrawTick()
        {
            var p = _pad; var m = Mouse.current; if (m != null)
            {
                var at = m.position.ReadValue(); if (p.painting) { if (!m.leftButton.isPressed) LetGo(); else { p.d.Move(Spot(at)); p.d.Tick(); } } else if (p.forming) { if (!m.leftButton.isPressed) LetGo(); else p.d.FormTo((Drawing.Form)((int)_tool - (int)Tool.Line), Now, p.from, Spot(at), _filled, ShiftHeld); }
                if (p.panning) { if (!m.rightButton.isPressed && !m.middleButton.isPressed) p.panning = false; else { RectTransformUtility.ScreenPointToLocalPointInRectangle(p.view, at, null, out var a); RectTransformUtility.ScreenPointToLocalPointInRectangle(p.view, p.last, null, out var b); p.last = at; p.off += a - b; Framed(); } }
                if (p.ring.gameObject.activeSelf) { bool show = _laid == null && _tool != Tool.Fill && _tool != Tool.Pick && _tool != Tool.Move; var im = p.ring.GetComponent<Image>(); if (im.enabled != show) im.enabled = show; if (show) { RectTransformUtility.ScreenPointToLocalPointInRectangle(p.view, at, null, out var l); p.ring.anchoredPosition = l - p.view.rect.center; float s = Mathf.Max(8, _wide * Dot + 3); p.ring.sizeDelta = new Vector2(s, s); } }
            }
            // what has changed goes onto the screen's copy, only that part of it
            var d = p.d.TakeDirty(); if (!d.Empty) { var raw = p.tex.GetRawTextureData<Color32>(); int n = d.x1 - d.x0 + 1; for (int y = d.y0; y <= d.y1; y++) NativeArray<Color32>.Copy(p.d.px, y * Drawing.N + d.x0, raw, y * Drawing.N + d.x0, n); p.tex.Apply(false); }
            p.undo.Off = !p.d.CanUndo; p.redo.Off = !p.d.CanRedo; if (p.d.Version != p.seen) { p.seen = p.d.Version; p.changed = Time.unscaledTime; }
            if (p.starred != p.seen && !p.painting && !p.forming && Time.unscaledTime - p.changed > 0.35f) { p.starred = p.seen; Small(p); } if (p.kept != p.seen && !p.painting && !p.forming && _laid == null && Time.unscaledTime - p.changed > 5f) Keep(p);
        }
        /// <summary>The little sky at the side, after a stroke.</summary>
        void Small(Pad p)
        {
            p.turning?.Cancel(); var c = p.turning = new CancellationTokenSource(); var px = (Color32[])p.d.px.Clone(); var how = p.f != null ? HowOf(p.f) : new ToStars.How(); Task.Run(() => { try { var s = ToStars.Make(px, Drawing.N, Drawing.N, how, c.Token); Files.Later(() => { if (this != null && _pad == p && !c.IsCancellationRequested) { if (s.Count > 0) Still(p.stars, s); else p.stars.Show(null); } }); } catch (Exception e) { Debug.LogException(e); } });
        }

        /// <summary>Kept as one goes: the picture, its stars, and, the first time, its place on the pile.</summary>
        void Keep(Pad p)
        {
            if (p.kept == p.d.Version) return; if (p.f == null && p.d.Blank) return; p.kept = p.d.Version; var px = (Color32[])p.d.px.Clone(); if (p.f == null) { p.f = new Frame { name = p.name }; Library.Keep(p.f, null, null); p.item = AddPicture(p.f, p.after); }
            var f = p.f; Hold(f, new Sheet { px = px, w = Drawing.N, h = Drawing.N }); Forget(f); foreach (var t in _turning) if (t.f.id == f.id) t.stop.Cancel(); var how = HowOf(f); int v = _keeping.TryGetValue(f.id, out int was) ? was + 1 : 1; _keeping[f.id] = v; _pending++;
            Task.Run(() => { byte[] png = null; Stars s = null; try { png = Png(px); s = ToStars.Make(px, Drawing.N, Drawing.N, how); } catch (Exception e) { Debug.LogException(e); } Files.Later(() => { if (this != null) { _pending--; } if (_keeping[f.id] == v && png != null) { Library.Keep(f, png, s); if (this != null) { _small.Remove(f.Picture); if (_pad == null && _on == 0) { var c = _cards.Find(k => k.f != null && k.f.id == f.id); if (c != null && c.pic != null) Thumb(c.pic, f); } Again(); } } }); });
        }
        static readonly Dictionary<string, int> _keeping = new Dictionary<string, int>();

        void DrawDone()
        {
            var p = _pad; if (p == null) return; if (_laid != null) LaidDown(); LetGo(); Keep(p); p.turning?.Cancel(); _pad = null; if (p.item != null) _chosen = p.item; p.root.gameObject.SetActive(false); Destroy(p.root.gameObject); Destroy(p.tex); if (p.before != null) Destroy(p.before); _headBar.gameObject.SetActive(true); _page.gameObject.SetActive(true); Whole();
        }

        // ------------------------------------------------------------------ a picture being laid on the sheet

        sealed class Laying { public Sheet s; public Texture2D tex; public Vector2 mid; public float scale, turn; public bool flip, lifted; public Rect crop = new Rect(0, 0, 1, 1); public RectTransform r, in_; public RawImage pic; public readonly RectTransform[] edge = new RectTransform[4]; public Slide size; public float fit; public Vector2 grab, was; }
        Laying _laid;

        /// <summary>Everything drawn, taken up to be moved.</summary>
        void Lift() { if (_laid != null || _pad.d.Blank) { if (_laid == null) Note("There is nothing on the sheet to move yet."); return; } var s = new Sheet { px = (Color32[])_pad.d.px.Clone(), w = Drawing.N, h = Drawing.N }; _pad.d.Clear(); Place(s, true); }

        void Place(Sheet s, bool lifted = false)
        {
            if (_laid != null) LaidDown(); LetGo(); var p = _pad; var l = _laid = new Laying { s = s, lifted = lifted }; l.fit = Mathf.Min(Drawing.N / (float)s.w, Drawing.N / (float)s.h); l.scale = l.fit; l.mid = new Vector2(Drawing.N, Drawing.N) * 0.5f; l.tex = new Texture2D(s.w, s.h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; l.tex.SetPixels32(s.px); l.tex.Apply(false, true);
            l.r = Kit.Rect(p.sheet, "Laying"); l.r.anchorMin = l.r.anchorMax = l.r.pivot = new Vector2(0.5f, 0.5f); l.in_ = Kit.Rect(l.r, "Part"); var rim = Kit.Img(l.in_, "Rim", new Color(1f, 0.55f, 0.8f, 0.9f)); Kit.Fill(rim.rectTransform, -3); l.pic = Kit.Rect(l.in_, "Picture").gameObject.AddComponent<RawImage>(); l.pic.texture = l.tex; Kit.Fill(l.pic.rectTransform); l.pic.raycastTarget = true; var back = Kit.Img(l.in_, "Night", new Color(0.055f, 0.030f, 0.105f, 1f)); Kit.Fill(back.rectTransform); back.transform.SetSiblingIndex(1);
            var pull = l.pic.gameObject.AddComponent<Pull>(); pull.eager = true; pull.down = e => { if (e.button == PointerEventData.InputButton.Left) { l.grab = Spot(e.position); l.was = l.mid; } else SheetDown(e); }; pull.up = SheetUp; pull.drag = e => { if (e.button != PointerEventData.InputButton.Left) return; l.mid = l.was + Spot(e.position) - l.grab; LaidShow(); }; pull.wheel = e => Resize(l.scale * (e.scrollDelta.y > 0 ? 1.06f : 1 / 1.06f));
            for (int k = 0; k < 4; k++) { int at = k; var h = Kit.Img(l.in_, "Edge", Kit.Ink, Icons.Disc, true); h.rectTransform.sizeDelta = new Vector2(30, 30); h.rectTransform.anchorMin = h.rectTransform.anchorMax = k == 0 ? new Vector2(0, 0.5f) : k == 1 ? new Vector2(1, 0.5f) : k == 2 ? new Vector2(0.5f, 0) : new Vector2(0.5f, 1); l.edge[k] = h.rectTransform; var hp = h.gameObject.AddComponent<Pull>(); hp.eager = true; hp.hint = "Pull to cut this side off"; hp.drag = e => Cut(at, e.position); }
            // its own few settings in place of the colors
            Kit.Empty(p.right); var t = p.right; Kit.Say(t, "Lay the picture", 30, 20, 20, 390, 50, Kit.Ink); Kit.Say(t, "Pull it to move it. Pull the dots at its sides to cut it. The wheel makes it larger.", 22, 20, 74, 390, 100, Kit.Soft); l.size = Kit.Slider(t, "Size", -1.6f, 3.4f, 0, 20, 190, 390, v => { l.scale = l.fit * Mathf.Pow(2, v); LaidShow(); }, v => Mathf.RoundToInt(Mathf.Pow(2, v) * 100) + "%"); Kit.Slider(t, "Turn", -180, 180, 0, 20, 276, 390, v => { l.turn = v; LaidShow(); }, v => Mathf.RoundToInt(v) + "°", null, null, 1);
            Kit.Press(t, "Whole", "picture", 20, 372, 190, 66, Kit.Idle, () => { l.mid = new Vector2(Drawing.N, Drawing.N) * 0.5f; Resize(l.fit); }, "As large as it fits"); Kit.Press(t, "Fill", "square", 220, 372, 190, 66, Kit.Idle, () => { l.mid = new Vector2(Drawing.N, Drawing.N) * 0.5f; Resize(Mathf.Max(Drawing.N / (float)l.s.w, Drawing.N / (float)l.s.h)); }, "No empty edge", 22); Kit.Press(t, "Turn over", "flipside", 20, 448, 190, 66, Kit.Idle, () => { l.flip = !l.flip; LaidShow(); }, "Left becomes right", 22); Kit.Press(t, "Uncut", "square", 220, 448, 190, 66, Kit.Idle, () => { l.crop = new Rect(0, 0, 1, 1); LaidShow(); }, "All its sides back");
            Kit.Press(t, "Place it", "check", 20, 860, 390, 78, Kit.Hot, LaidDown, "Onto the sheet (Enter)", 30); Kit.Press(t, lifted ? "Leave it as it was" : "Not this one", null, 20, 952, 390, 66, Kit.Idle, LaidOff, "Esc"); LaidShow();
        }
        void Resize(float s) { var l = _laid; l.scale = Mathf.Clamp(s, l.fit * 0.33f, l.fit * 10.5f); l.size.Set(Mathf.Log(l.scale / l.fit, 2)); LaidShow(); }
        void Cut(int side, Vector2 screen)
        {
            var l = _laid; RectTransformUtility.ScreenPointToLocalPointInRectangle(l.r, screen, null, out var q); var s = l.r.sizeDelta; float u = Mathf.Clamp01(q.x / s.x + 0.5f), v = Mathf.Clamp01(q.y / s.y + 0.5f); const float least = 0.04f; var c = l.crop; if (side == 0) c.xMin = Mathf.Min(u, c.xMax - least); else if (side == 1) c.xMax = Mathf.Max(u, c.xMin + least); else if (side == 2) c.yMin = Mathf.Min(v, c.yMax - least); else c.yMax = Mathf.Max(v, c.yMin + least); l.crop = c; LaidShow();
        }
        void LaidShow()
        {
            var l = _laid; if (l == null) return; float k = Dot; l.r.sizeDelta = new Vector2(l.s.w, l.s.h) * (l.scale * k); l.r.anchoredPosition = (l.mid - new Vector2(Drawing.N, Drawing.N) * 0.5f) * k; l.r.localRotation = Quaternion.Euler(0, 0, l.turn); l.r.localScale = new Vector3(l.flip ? -1 : 1, 1, 1);
            l.in_.anchorMin = l.crop.min; l.in_.anchorMax = l.crop.max; l.in_.offsetMin = l.in_.offsetMax = Vector2.zero; l.pic.uvRect = l.crop;
        }
        void LaidGone() { var l = _laid; _laid = null; if (l == null) return; Destroy(l.r.gameObject); Destroy(l.tex); Right(); Use(_tool); }
        void LaidDown() { var l = _laid; if (l == null) return; _pad.d.Put(l.s.px, l.s.w, l.s.h, l.mid, l.scale, l.turn, l.flip, l.crop); LaidGone(); }
        void LaidOff() { var l = _laid; if (l == null) return; if (l.lifted) _pad.d.Undo(); LaidGone(); }

        static Sprite _ring; static Sprite Ring { get { if (_ring != null) return _ring; const int n = 128; var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; var px = new Color32[n * n]; for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { float d = new Vector2(x + 0.5f - n / 2f, y + 0.5f - n / 2f).magnitude; px[y * n + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(1.6f - Mathf.Abs(d - n / 2f + 2.5f)))); } t.SetPixels32(px); t.Apply(); return _ring = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100); } }

        // ------------------------------------------------------------------ choosing one color, on a card

        void Colors(string title, string at, Action<string> then)
        {
            var c = Pop(520, 620); Color32 now = Kinds.Paint(at, "#FFFFFF"); Kit.Say(c.transform, title, 28, 30, 18, 460, 50, Kit.Ink); var h = Hues.Make(c.transform, 30, 80, 460, 330, now, x => now = x); var l = Used; for (int i = 0; i < Mathf.Min(7, l.Count); i++) { var col = (Color)(Color32)Kinds.Paint(l[i], "#FFFFFF"); Kit.Press(c.transform, null, null, 30 + i * 66, 474, 56, 44, col, () => { now = col; h.Set(col); }); } Kit.Press(c.transform, "Cancel", null, 30, 540, 220, 58, Kit.Idle, () => Popped(null)); Kit.Press(c.transform, "Use it", null, 270, 540, 220, 58, Kit.Hot, () => { Popped(null); then(Kit.Hex(now)); });
        }
    }

    /// <summary>All colors: a field of them (stronger to the right, lighter to the top), under it the rainbow, and the one that is chosen.</summary>
    sealed class Hues : MonoBehaviour
    {
        float _h, _s, _v; Texture2D _field, _bow; RectTransform _knob, _mark; float _w, _high; Image _now; Action<Color32> _picked; readonly Color32[] _px = new Color32[48 * 48];
        public static Hues Make(Transform p, float x, float top, float w, float h, Color32 at, Action<Color32> picked)
        {
            var r = Kit.Box(p, "Colors", x, top, w, h + 60); var u = r.gameObject.AddComponent<Hues>(); u._w = w; u._high = h; u._picked = picked; u._field = new Texture2D(48, 48, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; u._bow = new Texture2D(96, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; var b = new Color32[96]; for (int i = 0; i < 96; i++) b[i] = Color.HSVToRGB(i / 95f, 0.9f, 1f); u._bow.SetPixels32(b); u._bow.Apply();
            var f = Kit.Pic(r, "Field", u._field, 0, 0, w, h, true); u._knob = Kit.Img(f.transform, "Knob", Color.white, Icons.Of("circle")).rectTransform; u._knob.anchorMin = u._knob.anchorMax = Vector2.zero; u._knob.sizeDelta = new Vector2(38, 38); var fp = f.gameObject.AddComponent<Pull>(); fp.eager = true; Action<PointerEventData> go = e => { RectTransformUtility.ScreenPointToLocalPointInRectangle(f.rectTransform, e.position, null, out var q); u._s = Mathf.Clamp01(q.x / w); u._v = Mathf.Clamp01(q.y / h + 1); u.Show(false); u._picked(u.Now); }; fp.down = go; fp.drag = go;
            var bar = Kit.Pic(r, "Rainbow", u._bow, 0, h + 14, w - 66, 46, true); u._mark = Kit.Img(bar.transform, "Mark", Color.white).rectTransform; u._mark.anchorMin = new Vector2(0, 0); u._mark.anchorMax = new Vector2(0, 1); u._mark.sizeDelta = new Vector2(6, 8); var bp = bar.gameObject.AddComponent<Pull>(); bp.eager = true; Action<PointerEventData> slide = e => { RectTransformUtility.ScreenPointToLocalPointInRectangle(bar.rectTransform, e.position, null, out var q); u._h = Mathf.Clamp01(q.x / (w - 66)); if (u._s < 0.05f) u._s = 0.8f; if (u._v < 0.1f) u._v = 1f; u.Show(true); u._picked(u.Now); }; bp.down = slide; bp.drag = slide; u._now = Kit.Plate(r, "Chosen", Color.white, w - 54, h + 14, 54, 46); u.Set(at); return u;
        }
        public Color32 Now => Color.HSVToRGB(_h, _s, _v);
        public void Set(Color32 c) { Color.RGBToHSV(c, out float h, out _s, out _v); if (_s > 0.01f) _h = h; Show(true); }
        void Show(bool field)
        {
            if (field) { for (int y = 0; y < 48; y++) for (int x = 0; x < 48; x++) _px[y * 48 + x] = Color.HSVToRGB(_h, x / 47f, y / 47f); _field.SetPixels32(_px); _field.Apply(false); } _knob.anchoredPosition = new Vector2(_s * _w, _v * _high); _knob.GetComponent<Image>().color = _v > 0.6f && _s < 0.5f ? new Color(0.1f, 0.03f, 0.1f) : Color.white; _mark.anchoredPosition = new Vector2(_h * (_w - 66), 0); _now.color = Now;
        }
        void OnDestroy() { Destroy(_field); Destroy(_bow); }
    }
}
