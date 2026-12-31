using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Together.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Together.Fireworks
{
    /// <summary>The studio's second page: the whole show on a line of time. On the left all there is to send up, in the middle the sky at the cursor, on the right what can be
    /// chosen for the thing one has picked, and below a lane for each box with the music and the light under it.</summary>
    public sealed partial class Studio
    {
        const float LineX = 236, LineW = 1636, LanesTop = 100, LanesH = 236; float RowH = 36;
        float _pxs = 24, _from0; float _lanesAt; float _cursor; bool _play; int _lane; int _snap = 1; readonly HashSet<string> _sel = new HashSet<string>();
        readonly Making _whole = new Making(); SkyView _sky; SongPlayer _song; bool _lineDirty, _drawDirty; static List<Item> _clip = new List<Item>();
        RectTransform _line, _lanes, _heads, _over2, _curs, _drop, _flag, _knob, _insp, _marq, _ghost, _side2, _thumb; Text _clock, _songSay, _empty; Tap _playTap; Roll _inspRoll;
        RawImage _grid, _wave, _lightPic; Texture2D _gridT, _waveT, _lightT; readonly List<Text> _marks = new List<Text>();

        sealed class Blok { public Item item; public RectTransform r; public Image back, climb, dot; public RawImage pic; public Text name; public float y, want; public bool fresh; }
        readonly Dictionary<string, Blok> _bloks = new Dictionary<string, Blok>(); readonly Stack<Blok> _spare = new Stack<Blok>();
        sealed class Lane { public float top, high; public int rows; }
        readonly List<Lane> _rows = new List<Lane>(); readonly Dictionary<string, int> _rowOf = new Dictionary<string, int>();

        static bool Speaks(Kind k) => k.words || k.id == "flyingwords";
        string NameOf(Item i) { if (!string.IsNullOrEmpty(i.frame)) return Library.FrameOf(i.frame)?.name ?? "Missing"; var k = Kinds.Of(i.kind); return Speaks(k) && !string.IsNullOrWhiteSpace(i.words) ? "\"" + i.words.Trim() + "\"" : k.name; }
        /// <summary>Seconds from its lighting until it opens: what one sees fall on a beat.</summary>
        static float OpensAfter(Item i) { var k = Kinds.Of(i.kind); return i.glide || k.ground ? 0 : k.rise; }

        // ------------------------------------------------------------------ putting the page together

        void LinePage()
        {
            _bloks.Clear(); _spare.Clear(); _marks.Clear(); _heads = null; _shownC = _shownLen = -1; _shownPlay = false; _drag = null; _pan = false; if (_lane >= _show.boxes.Count) _lane = 0; _sel.RemoveWhere(s => !_show.items.Any(i => i.id == s)); Palette();
            // the sky
            var sky = Kit.Plate(_page, "Sky", Kit.Well, 464, 104, 984, 412, true); _sky = SkyView.Make(Kit.Pic(sky.transform, "Stars", null, 10, 10, 964, 392), 760, 309, true); _views.Add(_sky); LookOn(); _sky.Show(_whole.bursts); _sky.at = _cursor;
            // playing
            var bar = Kit.Plate(_page, "Playing", Kit.Panel, 464, 526, 984, 62); var b = bar.transform; Kit.Press(b, null, "start", 8, 5, 56, 52, Kit.Idle, () => { Cursor_(0); _from0 = 0; _drawDirty = true; }, "Back to the beginning (Home)"); _playTap = Kit.Press(b, null, "play", 70, 5, 74, 52, Kit.Hot, PlayPause, "Watch it here, from the cursor (Space)");
            _clock = Kit.Say(b, "", 25, 160, 0, 210, 62, Kit.Gold); Kit.Press(b, null, "undo", 372, 5, 56, 52, Kit.Idle, () => Back(_steps, _ahead), "One step back (Ctrl+Z)"); Kit.Press(b, null, "redo", 434, 5, 56, 52, Kit.Idle, () => Back(_ahead, _steps), "One step forward again (Ctrl+Y)");
            Kit.Press(b, "Practice", "moon", 506, 5, 190, 52, Kit.Idle, Practice, "From the cursor on, in the real sky, for you alone", 25); Kit.Press(b, "Go", "rocket", 706, 5, 270, 52, Kit.Hot, Go, "Night comes, and the whole show goes up for everybody here", 30);
            // what can be chosen
            _insp = Kit.Plate(_page, "Chosen", Kit.Panel, 1460, 104, 436, 484, true).rectTransform; Inspect();
            // the line
            var p = Kit.Plate(_page, "Line", Kit.Panel, 24, 600, 1872, 464, true); _line = p.rectTransform; Tools(); var t = p.transform;
            _gridT = Fresh(_gridT, (int)LineW, 1); _waveT = Fresh(_waveT, (int)LineW, 44); _lightT = Fresh(_lightT, (int)LineW, 50); Kit.Plate(t, "Under", Kit.Well, LineX - 6 - 24, 60, LineW + 12, 402); float x0 = LineX - 24;
            var rule = Kit.Img(t, "Ruler", new Color(0, 0, 0, 0.004f), null, true); Kit.Place(rule.rectTransform, x0, 62, LineW, 36); rule.gameObject.AddComponent<RectMask2D>(); var rp = rule.gameObject.AddComponent<Pull>(); rp.eager = true; rp.hint = "Drag to move the cursor. The wheel makes the line longer or shorter."; rp.down = e => { _play = false; Cursor_(TimeAt(e)); }; rp.drag = e => Cursor_(TimeAt(e)); rp.wheel = Zoom; for (int i = 0; i < 26; i++) { var m = Kit.Say(rule.transform, "", 20, 0, 0, 90, 34, Kit.Dim); _marks.Add(m); }
            // the lanes
            var hw = Kit.Img(t, "Boxes", new Color(0, 0, 0, 0.004f), null, true); Kit.Place(hw.rectTransform, 8, LanesTop, x0 - 18, LanesH); hw.gameObject.AddComponent<RectMask2D>(); hw.gameObject.AddComponent<Pull>().wheel = Up; _heads = Kit.Box(hw.transform, "All", 0, 0, x0 - 18, LanesH);
            var win = Kit.Img(t, "Time", new Color(0, 0, 0, 0.004f), null, true); Kit.Place(win.rectTransform, x0, LanesTop, LineW, LanesH); win.gameObject.AddComponent<RectMask2D>(); _grid = Kit.Pic(win.transform, "Grid", _gridT, 0, 0, LineW, LanesH); _lanes = Kit.Box(win.transform, "Lanes", 0, 0, LineW, LanesH); var wp = win.gameObject.AddComponent<Pull>(); wp.wheel = Zoom; wp.click = e => { if (e.button != PointerEventData.InputButton.Left) return; if (!Ctrl) { _sel.Clear(); Inspect(); _drawDirty = true; } int l = LaneAt(e); if (l >= 0) Current(l); _play = false; Cursor_(TimeAt(e)); }; wp.begin = e => { if (e.button == PointerEventData.InputButton.Middle) { _panAt = _from0 + TimeRaw(e) - _from0; _pan = true; } else Marquee(e, 0); }; wp.drag = e => { if (_pan) { _from0 = Mathf.Max(0, _from0 - (TimeRaw(e) - _panAt)); _drawDirty = true; } else Marquee(e, 1); }; wp.end = e => { if (_pan) _pan = false; else Marquee(e, 2); };
            _empty = Kit.Say(win.transform, "", 26, 200, 60, LineW - 400, 110, Kit.Soft, TextAnchor.MiddleCenter);
            // music and light
            var mb = Kit.Press(t, "Music", "music", 8, 342, x0 - 22, 42, Kit.Idle, MusicCard, "Choose a song from this computer, where it begins and how loud it is", 22); _wave = Kit.Pic(t, "Wave", _waveT, x0, 341, LineW, 44, true); var wv = _wave.gameObject.AddComponent<Pull>(); wv.hint = "The music, with its beats. Drag it to have it begin earlier or later."; wv.wheel = Zoom; float grabbed = 0, was0 = 0; bool moved = false; wv.begin = e => { grabbed = TimeRaw(e); was0 = _show.musicFrom; moved = false; }; wv.drag = e => { if (string.IsNullOrEmpty(_show.music)) return; float to = Mathf.Round((was0 - (TimeRaw(e) - grabbed)) * 20) / 20f; if (!moved) { moved = true; Edit(() => { }); } _show.musicFrom = Mathf.Clamp(to, -120, Mathf.Max(0, (SongHere?.seconds ?? 900) - 1)); _drawDirty = true; }; wv.end = _ => { if (moved) Touched(); }; wv.click = _ => { if (string.IsNullOrEmpty(_show.music)) MusicCard(); };
            _songSay = Kit.Fit(Kit.Say(_wave.transform, "", 21, 16, 0, LineW - 32, 44, Kit.Soft)); Kit.Say(t, "Light", 22, 24, 392, 160, 46, Kit.Soft); _lightPic = Kit.Pic(t, "Light", _lightT, x0, 390, LineW, 50, true); var lp = _lightPic.gameObject.AddComponent<Pull>(); lp.hint = "How much light is in the sky. Above the line everything is softened a little, so that the sky stays even."; lp.wheel = Zoom; lp.down = e => { _play = false; Cursor_(TimeAt(e)); }; lp.drag = e => Cursor_(TimeAt(e));
            // the length of it all, to pull along
            var rail = Kit.Plate(t, "Rail", Kit.Well, x0, 444, LineW, 14, true, 3f); var rl = rail.gameObject.AddComponent<Pull>(); void Rail(PointerEventData e) { float k = (TimeRaw(e) - _from0) * _pxs / LineW; _from0 = Mathf.Clamp(k * All - Span / 2, 0, Mathf.Max(0, All - Span * 0.5f)); _drawDirty = true; } rl.down = Rail; rl.drag = Rail; rl.eager = true; rl.hint = "Pull to go along the show"; _knob = Kit.Plate(rail.transform, "Knob", Kit.Hot, 0, 0, 60, 14, false, 3f).rectTransform;
            _side2 = Kit.Plate(t, "Up and down", Kit.Well, 1854, LanesTop, 12, LanesH, true, 3f).rectTransform; var sp = _side2.gameObject.AddComponent<Pull>(); void Side2(PointerEventData e) { _lanesAt = Mathf.Clamp((Down(e) - LanesTop) / LanesH * Tall - LanesH / 2, 0, Mathf.Max(0, Tall - LanesH)); _drawDirty = true; } sp.down = Side2; sp.drag = Side2; sp.eager = true; sp.wheel = Up; sp.hint = "Pull to see the other boxes"; _thumb = Kit.Plate(_side2, "Knob", Kit.Hot, 0, 0, 12, 60, false, 3f).rectTransform;
            // over it: the cursor, where a thing will fall, midnight
            var veil = Kit.Box(t, "Over the line", x0, 62, LineW, 378); veil.gameObject.AddComponent<RectMask2D>(); _over2 = veil; _drop = Kit.Img(veil, "Falls here", new Color(1f, 0.8f, 0.45f, 0.5f)).rectTransform; Kit.Place(_drop, 0, 36, 3, 242); _drop.gameObject.SetActive(false); _marq = Kit.Plate(veil, "Chosen", new Color(1f, 0.6f, 0.85f, 0.22f), 0, 0, 10, 10).rectTransform; _marq.gameObject.SetActive(false);
            _flag = Kit.Plate(veil, "Midnight", new Color(0.36f, 0.33f, 0.72f, 1f), 0, 0, 128, 32, true).rectTransform; var fi = Kit.Img(_flag, "Moon", Kit.Ink, Icons.Of("moon")); Kit.Place(fi.rectTransform, 6, 4, 24, 24); Kit.Say(_flag, "Midnight", 20, 34, 0, 92, 32, Kit.Ink); var post = Kit.Img(_flag, "Post", new Color(0.62f, 0.58f, 1f, 0.9f)); Kit.Place(post.rectTransform, 0, 16, 3, 364); _flag.gameObject.AddComponent<Pull>(); var fp = _flag.GetComponent<Pull>(); fp.hint = "This second falls on midnight. Drag it."; bool on = false; fp.drag = e => { if (!on) { on = true; Edit(() => { }); } _show.midnight = Mathf.Round(Snapped(TimeAt(e)) * 10) / 10f; _drawDirty = true; }; fp.end = _ => { on = false; Touched(); }; fp.wheel = Zoom;
            _curs = Kit.Img(veil, "Cursor", Kit.Ink).rectTransform; Kit.Place(_curs, 0, 0, 2, 378); var head = Kit.Img(_curs, "Head", Kit.Ink, Icons.Disc); Kit.Place(head.rectTransform, -8, 24, 18, 18);
            if (_firstLook) { _firstLook = false; Fit(); } _lineDirty = _drawDirty = true;
        }
        float _len; bool _firstLook = true, _pan; float _panAt;
        Texture2D Fresh(Texture2D t, int w, int h) { if (t != null) return t; t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; _own.Add(t); return t; }

        static bool Ctrl { get { var k = Keyboard.current; return k != null && (k.leftCtrlKey.isPressed || k.rightCtrlKey.isPressed || k.leftCommandKey.isPressed || k.rightCommandKey.isPressed); } }
        static bool Shift { get { var k = Keyboard.current; return k != null && (k.leftShiftKey.isPressed || k.rightShiftKey.isPressed); } }

        void Tools()
        {
            var t = _line; Kit.Say(t, "Snap to", 22, 20, 6, 90, 48, Kit.Soft); Kit.Choose(t, new[] { "Nothing", "Seconds", "Beats" }, _snap, 112, 6, 350, 48, i => { _snap = i; if (i == 2 && (SongHere == null || SongHere.beats.Length == 0)) Note(string.IsNullOrEmpty(_show.music) ? "Choose a song first; its beats are found by themselves." : "The song is still being listened to, or has no clear beat."); _drawDirty = true; }, new[] { "Things stay exactly where you put them", "Things open on whole seconds", "Things open on the beats of the music" });
            Kit.Press(t, null, "minus", 482, 6, 52, 48, Kit.Idle, () => ZoomBy(0.7f, _cursor), "See more of the show at once"); Kit.Press(t, "All", null, 540, 6, 74, 48, Kit.Idle, () => { Fit(); _drawDirty = true; }, "See all of the show"); Kit.Press(t, null, "plus", 620, 6, 52, 48, Kit.Idle, () => ZoomBy(1.4f, _cursor), "See it closer");
            Kit.Press(t, "Copy", "copy", 696, 6, 130, 48, Kit.Idle, () => { CopyItems(); PasteItems(); }, "The things you picked once more, right after them (Ctrl+C and Ctrl+V put them at the cursor)", 22); Kit.Press(t, "Take out", "clear", 834, 6, 164, 48, Kit.Idle, OutItems, "Take the things you picked out of the show (Delete)", 22); Kit.Press(t, "Pick all", "hand", 1006, 6, 150, 48, Kit.Idle, PickAll, "Pick everything (Ctrl+A). Drag over an empty place to pick what lies there.", 22);
            bool set = StudioRunner.Armed == _show.id; Kit.Press(t, "Add a box", "box", 1400, 6, 200, 48, Kit.Idle, AddBox, "Let another box that stands in the world join in", 22); var m = Kit.Press(t, set ? "Midnight: set" : "Midnight", "moon", 1610, 6, 244, 48, set ? Kit.Hot : Kit.Idle, MidnightCard, "Have the show start by itself, so that the best of it falls on midnight", 22);
        }

        // ------------------------------------------------------------------ time and place

        float All => Mathf.Max(20, Mathf.Max(_show.Length, _show.midnight) + 12); float Span => LineW / _pxs;
        void Fit() { _pxs = Mathf.Clamp(LineW / Mathf.Max(30, _show.Length * 1.06f + 4), 0.6f, 160f); _from0 = 0; }
        float TimeRaw(PointerEventData e) { RectTransformUtility.ScreenPointToLocalPointInRectangle(_line, e.position, null, out var p); return _from0 + (p.x - _line.rect.xMin - (LineX - 24)) / _pxs; }
        float TimeAt(PointerEventData e) => Mathf.Max(0, TimeRaw(e));
        float Down(PointerEventData e) { RectTransformUtility.ScreenPointToLocalPointInRectangle(_line, e.position, null, out var p); return _line.rect.yMax - p.y; }
        int LaneAt(PointerEventData e, bool near = false) { float y = Down(e) - LanesTop + _lanesAt; if (!near && (Down(e) < LanesTop || Down(e) > LanesTop + LanesH)) return -1; for (int i = 0; i < _rows.Count; i++) if (y < _rows[i].top + _rows[i].high) return i; return near ? _rows.Count - 1 : -1; }
        float X(float t) => (t - _from0) * _pxs;
        void Cursor_(float t) { _cursor = Mathf.Clamp(t, 0, All); }
        void ZoomBy(float k, float about) { float x = X(about); if (x < 0 || x > LineW) { x = LineW / 2; about = _from0 + Span / 2; } _pxs = Mathf.Clamp(_pxs * k, 0.6f, 240f); _from0 = Mathf.Max(0, about - x / _pxs); _drawDirty = true; }
        void Zoom(PointerEventData e) { float d = Mathf.Clamp(e.scrollDelta.y, -3, 3); if (Shift) { _from0 = Mathf.Clamp(_from0 - d * Span * 0.08f, 0, Mathf.Max(0, All - Span * 0.3f)); _drawDirty = true; } else ZoomBy(Mathf.Pow(1.18f, d), TimeAt(e)); }
        void Up(PointerEventData e) { _lanesAt = Mathf.Clamp(_lanesAt - Mathf.Clamp(e.scrollDelta.y, -3, 3) * 40, 0, Mathf.Max(0, Tall - LanesH)); _drawDirty = true; } float Tall => _rows.Count == 0 ? 0 : _rows[_rows.Count - 1].top + _rows[_rows.Count - 1].high;
        Song SongHere { get { if (string.IsNullOrEmpty(_show.music)) return null; var s = Song.Of(_show.music); return s != null && s.ready ? s : null; } }

        /// <summary>The nearest second, half second or beat, if it is near on the screen.</summary>
        float Snapped(float t)
        {
            if (_snap == 0) return t; if (_snap == 2) { var s = SongHere; if (s != null && s.beats.Length > 0) { float want = t + _show.musicFrom; int i = Array.BinarySearch(s.beats, want); if (i < 0) i = ~i; float best = float.MaxValue; for (int k = Mathf.Max(0, i - 1); k < Mathf.Min(s.beats.Length, i + 2); k++) if (Mathf.Abs(s.beats[k] - want) < Mathf.Abs(best - want)) best = s.beats[k]; if (Mathf.Abs(best - want) < 1f) return Mathf.Max(0, best - _show.musicFrom); } return t; }
            float grid = _pxs > 70 ? 0.5f : _pxs > 7 ? 1f : 5f; return Mathf.Round(t / grid) * grid;
        }

        void PlayPause() { if (_show.items.Count == 0) { Note("Put something on the line first."); return; } _play = !_play; if (_play && _cursor > _show.Length - 0.2f) Cursor_(0); }

        /// <summary>The sky in the middle: from where I stand, or as if I stood a good way off when I am near.</summary>
        void LookOn()
        {
            var st = Stands(); var mid = Vector3.zero; foreach (var s in st) mid += s.at; mid /= Mathf.Max(1, st.Length); float wide = 0; foreach (var s in st) wide = Mathf.Max(wide, Vector3.Distance(s.at, mid)); var cam = Camera.main; var to = cam != null ? cam.transform.position - mid : Vector3.back; to.y = 0; float far = to.magnitude; if (far < 1f) { to = Quaternion.Euler(0, _box.yaw, 0) * Vector3.back; far = 1; } else to /= far;
            var p = _sky.painter; p.eye = mid + to * Mathf.Clamp(far, 250 + wide * 1.6f, 700 + wide * 2) + Vector3.up * 12; p.look = mid + Vector3.up * 118; p.open = 292f / Vector3.Distance(p.eye, mid);
        }

        // ------------------------------------------------------------------ the lanes and what lies on them

        void Rows()
        {
            _len = _show.Length; _rowOf.Clear(); while (_rows.Count < _show.boxes.Count) _rows.Add(new Lane()); if (_rows.Count > _show.boxes.Count) _rows.RemoveRange(_show.boxes.Count, _rows.Count - _show.boxes.Count); var ends = new List<float>[_rows.Count]; for (int i = 0; i < ends.Length; i++) ends[i] = new List<float>();
            foreach (var i in _show.items.OrderBy(i => i.at)) { int b = Mathf.Clamp(i.box, 0, _rows.Count - 1); var l = ends[b]; float end = i.at + Mathf.Max(Kinds.Lasts(i), 44 / _pxs); int k = l.FindIndex(e => e <= i.at + 0.02f); if (k < 0) { k = l.Count; l.Add(0); } l[k] = end; _rowOf[i.id] = k; }
            float y = 0; for (int i = 0; i < _rows.Count; i++) { _rows[i].rows = ends[i].Count; _rows[i].top = y; _rows[i].high = 0; } float tall(float h) { float all = 0; foreach (var l in ends) all += Mathf.Max(74, l.Count * h + 12) + 4; return all; } RowH = tall(36) - 4 > LanesH ? 28 : 36; for (int i = 0; i < _rows.Count; i++) { _rows[i].top = y; _rows[i].high = Mathf.Max(74, ends[i].Count * RowH + 12); y += _rows[i].high + 4; } _lanesAt = Mathf.Clamp(_lanesAt, 0, Mathf.Max(0, Tall - LanesH));
        }

        void Heads()
        {
            Kit.Empty(_heads); for (int i = _lanes.childCount - 1; i >= 0; i--) if (_lanes.GetChild(i).name == "Bed") Destroy(_lanes.GetChild(i).gameObject);
            for (int i = 0; i < _rows.Count; i++)
            {
                int k = i; var bed = Kit.Plate(_lanes, "Bed", i == _lane ? new Color(0.40f, 0.17f, 0.42f, 0.42f) : new Color(0.33f, 0.14f, 0.35f, 0.26f), 0, _rows[i].top, LineW, _rows[i].high); bed.transform.SetAsFirstSibling(); var b = Kit.Press(_heads, _show.boxes[i].name, "box", 0, _rows[i].top, LineX - 24 - 18, _rows[i].high, i == _lane ? new Color(0.56f, 0.20f, 0.50f, 1f) : Kit.Quiet, () => { if (_lane == k) BoxCard(k); else Current(k); }, i == _lane ? "Click to name it and see where it stands" : "Click to work with this box; once more to name it", 22);
                if (FireBox.ByKey(_show.boxes[i].key) == null && _rows[i].high >= 74) if (i > 0) { b.words.rectTransform.anchoredPosition += new Vector2(0, 13); b.icon.rectTransform.anchoredPosition += new Vector2(0, 13); Kit.Fit(Kit.Say(b.transform, "beside box 1", 20, 6, _rows[i].high / 2 + 8, LineX - 54, 26, Kit.Dim, TextAnchor.MiddleCenter)); }
            }
        }
        void Current(int l) { if (l == _lane) return; _lane = l; Heads(); _drawDirty = true; }

        static Color Tint(Kind k) { switch (k.group) { case "Pictures": return new Color(0.55f, 0.22f, 0.50f); case "Words": return new Color(0.52f, 0.25f, 0.42f); case "From the ground": return new Color(0.46f, 0.27f, 0.26f); case "Water": return new Color(0.22f, 0.30f, 0.52f); case "Creatures": return new Color(0.24f, 0.36f, 0.42f); case "Gold": return new Color(0.48f, 0.34f, 0.22f); case "Shapes": return new Color(0.44f, 0.22f, 0.56f); default: return new Color(0.36f, 0.24f, 0.56f); } }

        Blok NewBlok()
        {
            var b = new Blok(); b.back = Kit.Plate(_lanes, "Thing", Kit.Idle, 0, 0, 60, RowH - 4, true); b.r = b.back.rectTransform; b.r.gameObject.AddComponent<RectMask2D>(); b.climb = Kit.Plate(b.r, "Climbs", new Color(0.05f, 0.01f, 0.08f, 0.45f), 0, 0, 10, RowH - 4); b.pic = Kit.Pic(b.r, "Picture", null, 4, 3, 26, 26); b.dot = Kit.Img(b.r, "Color", Color.white, Icons.Disc); Kit.Place(b.dot.rectTransform, 8, 7, 18, 18); b.name = Kit.Say(b.r, "", 20, 34, 0, 300, RowH - 4, Kit.Ink);
            var p = b.r.gameObject.AddComponent<Pull>(); p.enter = _ => { p.hint = NameOf(b.item) + ", opens at " + Tenths(b.item.at + OpensAfter(b.item)) + ". Drag it; Ctrl+click picks several."; HintCard.Say(p.hint); }; p.wheel = Zoom; p.down = e => { if (e.button != PointerEventData.InputButton.Left) return; if (!_sel.Contains(b.item.id) && !Ctrl) { _sel.Clear(); _sel.Add(b.item.id); Inspect(); _drawDirty = true; } };
            p.click = e => { var id = b.item.id; if (e.clickCount == 2 && !string.IsNullOrEmpty(b.item.frame)) { Draw(b.item); return; } if (Ctrl) { if (!_sel.Remove(id)) _sel.Add(id); } else { _sel.Clear(); _sel.Add(id); } Current(Mathf.Clamp(b.item.box, 0, _show.boxes.Count - 1)); Inspect(); _drawDirty = true; };
            p.begin = e => { if (!_sel.Contains(b.item.id)) { if (!Ctrl) _sel.Clear(); _sel.Add(b.item.id); Inspect(); } Grab(b.item, e); }; p.drag = e => _dragE = e; p.end = _ => Drop(); return b;
        }

        /// <summary>Everything that has changed place on the line is put there. Only what can be seen has a block of its own.</summary>
        void PutLine()
        {
            var seen = new HashSet<string>(); foreach (var i in _show.items)
            {
                float x = X(i.at), w = Mathf.Max(44, Kinds.Lasts(i) * _pxs - 2); if ((x > LineW || x + w < 0) && !(_drag != null && _sel.Contains(i.id))) continue; seen.Add(i.id); if (!_bloks.TryGetValue(i.id, out var b)) { b = _spare.Count > 0 ? _spare.Pop() : NewBlok(); b.fresh = true; b.r.gameObject.SetActive(true); _bloks[i.id] = b; }
                bool other = b.item != i; b.item = i; var k = Kinds.Of(i.kind); var l = _rows[Mathf.Clamp(i.box, 0, _rows.Count - 1)]; b.want = l.top + 6 + _rowOf[i.id] * RowH; if (b.fresh) { b.fresh = false; b.y = b.want; other = true; } b.r.anchoredPosition = new Vector2(x, -b.y); float high = RowH - 4; b.r.sizeDelta = new Vector2(w, high); b.dot.rectTransform.anchoredPosition = new Vector2(8, (18 - high) / 2); if (b.name.rectTransform.sizeDelta.y != high) { b.name.rectTransform.sizeDelta = new Vector2(300, high); b.pic.rectTransform.sizeDelta = new Vector2(high - 4, high - 4); b.pic.rectTransform.anchoredPosition = new Vector2(4, -2); } float up = OpensAfter(i) * _pxs; b.climb.gameObject.SetActive(up > 3); b.climb.rectTransform.sizeDelta = new Vector2(Mathf.Min(up, w), RowH - 4); bool on = _sel.Contains(i.id); b.back.color = on ? Kit.Hot : Tint(k); bool pic = !string.IsNullOrEmpty(i.frame); if (b.dot.gameObject.activeSelf == pic) b.dot.gameObject.SetActive(!pic); if (!pic) { b.dot.color = Kinds.Paint(i.a, k.a); b.pic.color = Color.clear; } else if (other) { var f = Library.FrameOf(i.frame); b.pic.color = Color.clear; if (f != null) Thumb(b.pic, f); }
                var in_ = new Vector2(Mathf.Max(34, 10 - x), 0); if (b.name.rectTransform.anchoredPosition != in_) b.name.rectTransform.anchoredPosition = in_; var n = w < 84 || x + w < 70 ? "" : NameOf(i) + (i.count > 1 ? "  x" + i.count : ""); if (b.name.text != n) b.name.text = n;
            }
            if (_bloks.Count > seen.Count) foreach (var id in _bloks.Keys.Where(id => !seen.Contains(id)).ToList()) { var b = _bloks[id]; _bloks.Remove(id); b.item = null; b.r.gameObject.SetActive(false); _spare.Push(b); }
            foreach (var s in _sel) if (_bloks.TryGetValue(s, out var b)) b.r.SetAsLastSibling(); _heads.anchoredPosition = new Vector2(0, _lanesAt); _lanes.anchoredPosition = new Vector2(0, _lanesAt);
            // the ruler
            float step = 300; foreach (var s in new[] { 0.5f, 1f, 2f, 5f, 10f, 15f, 30f, 60f, 120f }) if (s * _pxs >= 88) { step = s; break; } int m = 0; for (float t = Mathf.Ceil(_from0 / step - 0.001f) * step; m < _marks.Count && X(t) < LineW; t += step) { _marks[m].text = step < 1 ? Tenths(t) : Kit.Clock(t + 0.01f); _marks[m].rectTransform.anchoredPosition = new Vector2(X(t) + 6, 0); m++; } for (; m < _marks.Count; m++) if (_marks[m].text != "") _marks[m].text = "";
            float all = Mathf.Max(All, _from0 + Span); _knob.anchoredPosition = new Vector2(_from0 / all * LineW, 0); _knob.sizeDelta = new Vector2(Mathf.Max(40, Mathf.Min(1, Span / all) * LineW), 14); bool more = Tall - 4 > LanesH + 1; if (_side2.gameObject.activeSelf != more) _side2.gameObject.SetActive(more); if (more) { float part = Mathf.Max(36, LanesH * LanesH / Tall); _thumb.sizeDelta = new Vector2(12, part); _thumb.anchoredPosition = new Vector2(0, -(LanesH - part) * _lanesAt / Mathf.Max(1, Tall - LanesH)); } bool has = _show.midnight >= 0; if (_flag.gameObject.activeSelf != has) _flag.gameObject.SetActive(has); if (has) _flag.anchoredPosition = new Vector2(X(_show.midnight), 0); string say = _show.items.Count == 0 ? "Drag a firework from the left to here, or click it.\nThe pictures from your pile are here by themselves." : ""; if (_empty.text != say) _empty.text = say;
            Threads(step);
        }
        static string Tenths(float t) { t = Mathf.Max(0, Mathf.Round(t * 10) / 10f); int m = (int)(t / 60); float s = t - m * 60; return m + ":" + (s < 9.95f ? "0" : "") + s.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture); }

        /// <summary>The thin lines of the seconds, the music's wave with its beats, and the light, each drawn onto its strip.</summary>
        void Threads(float step)
        {
            int w = (int)LineW; var g = new Color32[w]; for (float t = Mathf.Ceil(_from0 / step - 0.001f) * step; X(t) < w; t += step) { int x = (int)X(t); if (x >= 0 && x < w) g[x] = new Color32(255, 200, 240, 46); float half = X(t + step / 2); if (half >= 0 && half < w) g[(int)half] = new Color32(255, 200, 240, 18); } _gridT.SetPixels32(g); _gridT.Apply(false);
            var px = new Color32[w * 44]; for (int i = 0; i < px.Length; i++) px[i] = new Color32(20, 7, 26, 255); var song = SongHere; string say = ""; if (string.IsNullOrEmpty(_show.music)) say = "No music yet. Click here to choose a song."; else if (song == null) { var s = Song.Of(_show.music); say = s?.no ?? "Listening to the song..."; }
            else
            {
                var l = song.loud; float per = 100f / _pxs; for (int x = 0; x < w; x++) { float t = _from0 + x / _pxs + _show.musicFrom; int a = (int)(t * 100), b = Mathf.Max(a + 1, (int)(t * 100 + per)); if (a < 0 || a >= l.Length) continue; float v = 0; for (int i = a; i < Mathf.Min(b, l.Length); i++) v = Mathf.Max(v, l[i]); int h = Mathf.Clamp((int)(v * 20), 1, 20); for (int y = 22 - h; y < 22 + h; y++) px[y * w + x] = new Color32(214, 96, 176, 255); }
                if (_pxs > 9) foreach (var bt in song.beats) { float x = X(bt - _show.musicFrom); if (x < 0 || x >= w) continue; for (int y = 0; y < 44; y++) { int o = y * w + (int)x; var c = px[o]; px[o] = new Color32((byte)Math.Min(255, c.r + 70), (byte)Math.Min(255, c.g + 60), (byte)Math.Min(255, c.b + 40), 255); } }
            }
            _waveT.SetPixels32(px); _waveT.Apply(false); if (_songSay.text != say) _songSay.text = say;
            var lp = new Color32[w * 50]; const float top = 3.6f; int bar = (int)(Making.Full / top * 50); var li = _whole.light; for (int x = 0; x < w; x++) { float t = (_from0 + x / _pxs) * 10; int i = (int)t; float v = i + 1 < li.Length ? Mathf.Lerp(li[i], li[i + 1], t - i) : 0; int h = Mathf.Min(50, (int)(v / top * 50 + 0.5f)); for (int y = 0; y < 50; y++) { bool lit = y < h; lp[y * w + x] = lit ? y < bar ? new Color32(236, 178, 92, 255) : new Color32(230, 96, 150, 255) : new Color32(20, 7, 26, 255); } if (x % 12 < 7) lp[bar * w + x] = new Color32(255, 214, 236, 255); } _lightT.SetPixels32(lp); _lightT.Apply(false);
        }

        // ------------------------------------------------------------------ dragging, picking

        sealed class Drag { public Item held; public float t; public int lane; public List<(Item i, float at, int box)> was = new List<(Item, float, int)>(); public bool moved; }
        Drag _drag; PointerEventData _dragE; Vector2 _marq0;
        void Grab(Item i, PointerEventData e) { _play = false; _drag = new Drag { held = i, t = TimeRaw(e), lane = LaneAt(e, true) }; foreach (var x in _show.items) if (_sel.Contains(x.id)) _drag.was.Add((x, x.at, x.box)); _dragE = e; }
        void Dragging(float dt)
        {
            if (_drag == null || _dragE == null) return; var d = _drag; float x = X(TimeRaw(_dragE)); if (x > LineW - 30) { _from0 += Span * 0.5f * dt; _drawDirty = true; } else if (x < 20 && _from0 > 0) { _from0 = Mathf.Max(0, _from0 - Span * 0.5f * dt); _drawDirty = true; }
            float by = TimeRaw(_dragE) - d.t, at0 = d.was.First(w => w.i == d.held).at, open = OpensAfter(d.held); by = Snapped(at0 + open + by) - open - at0; by = Mathf.Max(by, -d.was.Min(w => w.at)); int lanes = LaneAt(_dragE, true) - d.lane; lanes = Mathf.Clamp(lanes, -d.was.Min(w => Mathf.Max(0, w.box)), _show.boxes.Count - 1 - d.was.Max(w => Mathf.Min(w.box, _show.boxes.Count - 1)));
            bool any = false; foreach (var (i, at, box) in d.was) { float t = Mathf.Round((at + by) * 100) / 100f; int b = Mathf.Clamp(box, 0, _show.boxes.Count - 1) + lanes; if (Mathf.Abs(i.at - t) < 0.001f && i.box == b) continue; if (!d.moved) { d.moved = true; Edit(() => { }); } i.at = Mathf.Max(0, t); i.box = b; any = true; } if (any) { _lineDirty = true; Again(); }
            _drop.gameObject.SetActive(true); _drop.anchoredPosition = new Vector2(X(d.held.at + open) - 1, -36);
        }
        void Drop() { bool moved = _drag != null && _drag.moved; _drag = null; _dragE = null; _drop.gameObject.SetActive(false); if (moved) { Touched(); Inspect(); } _drawDirty = true; }

        void Marquee(PointerEventData e, int what)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_over2, e.position, null, out var p); p.x -= _over2.rect.xMin; p.y = _over2.rect.yMax - p.y; if (what == 0) { _marq0 = p; _marq.gameObject.SetActive(true); } var a = new Vector2(Mathf.Min(p.x, _marq0.x), Mathf.Min(p.y, _marq0.y)); var b = new Vector2(Mathf.Max(p.x, _marq0.x), Mathf.Max(p.y, _marq0.y)); Kit.Place(_marq, a.x, a.y, b.x - a.x, b.y - a.y); if (what != 2) return;
            _marq.gameObject.SetActive(false); if (!Ctrl) _sel.Clear(); float t0 = _from0 + a.x / _pxs, t1 = _from0 + b.x / _pxs, y0 = a.y - 38 + _lanesAt, y1 = b.y - 38 + _lanesAt; foreach (var i in _show.items) { float y = _rows[Mathf.Clamp(i.box, 0, _rows.Count - 1)].top + 6 + _rowOf[i.id] * RowH; if (i.at < t1 && i.at + Kinds.Lasts(i) > t0 && y < y1 && y + RowH - 4 > y0) _sel.Add(i.id); } Inspect(); _drawDirty = true;
        }
        void PickAll() { foreach (var i in _show.items) _sel.Add(i.id); Inspect(); _drawDirty = true; }
        List<Item> Picked => _show.items.Where(i => _sel.Contains(i.id)).OrderBy(i => i.at).ToList();

        void CopyItems() { var l = Picked; if (l.Count == 0) { Note("Pick something on the line first."); return; } _clip = l.Select(i => i.Copy()).ToList(); _clipFrom = _show.id; _copiedAt = l.Max(i => i.at + Kinds.Lasts(i)); }
        static string _clipFrom; float _copiedAt = -1;
        bool PasteItems()
        {
            if (_clip.Count == 0) return false; float first = _clip.Min(i => i.at), to = _copiedAt >= 0 ? _copiedAt : _cursor; _copiedAt = -1; Edit(() => { _sel.Clear(); foreach (var c in _clip) { var i = c.Copy(); i.at = i.at - first + to; i.box = Mathf.Min(i.box, _show.boxes.Count - 1); _show.items.Add(i); _sel.Add(i.id); } }); Cursor_(to); Show_(to); _lineDirty = true; Inspect(); return true;
        }
        /// <summary>That second is brought into the picture if it isn't there.</summary>
        void Show_(float t) { if (t < _from0 || t > _from0 + Span * 0.94f) { _from0 = Mathf.Max(0, t - Span * 0.3f); _drawDirty = true; } }
        void OutItems()
        {
            var l = Picked; if (l.Count == 0) { Note("Pick something on the line first."); return; } void Do() { Edit(() => { foreach (var i in l) _show.items.Remove(i); _sel.Clear(); }); _lineDirty = true; Inspect(); Note("Taken out. One step back (Ctrl+Z) brings it again."); }
            if (l.Count == 1 && string.IsNullOrEmpty(l[0].frame)) Do(); else Ask(l.Count == 1 ? "Take \"" + NameOf(l[0]) + "\" out of this show?" : "Take these " + l.Count + " things out of this show?", "Your pictures stay in your library.", "Take it out", "Keep it", Do);
        }

        Item Add(string kind, string frame, float opens, int lane, bool pick = true)
        {
            var i = new Item { kind = kind, frame = frame, box = Mathf.Clamp(lane, 0, _show.boxes.Count - 1) }; i.at = Mathf.Max(0, Mathf.Round((opens - OpensAfter(i)) * 100) / 100f); Edit(() => _show.items.Add(i)); if (pick) { _sel.Clear(); _sel.Add(i.id); Current(i.box); Inspect(); } _lineDirty = true; return i;
        }

        // ------------------------------------------------------------------ all there is to send up

        sealed class Looks { public Texture2D tex; public List<Burst> bursts; public Vector3 look; public Vector3[] way; public float open, first, last; public bool asked; public SkyPainter made; }
        static readonly Dictionary<string, Looks> _looks = new Dictionary<string, Looks>(); static Task _looking; static readonly Queue<(string id, Item item)> _toLook = new Queue<(string, Item)>(); static readonly Queue<(string, Looks)> _looked = new Queue<(string, Looks)>();
        string _group; RectTransform _pal; SkyView _moving; readonly List<(string id, RawImage pic)> _waits = new List<(string, RawImage)>(); string _over3; float _overAt;

        void Palette()
        {
            _waits.Clear(); _moving = null; _over3 = null; var p = Kit.Plate(_page, "All there is", Kit.Panel, 24, 104, 428, 484, true); _pal = p.rectTransform; var groups = new List<string> { "Your pictures" }; groups.AddRange(Kinds.All.Where(k => !k.picture).Select(k => k.group).Distinct()); if (_group == null || !groups.Contains(_group)) _group = groups.Contains("Rounds") ? "Rounds" : groups[0];
            float x = 12, y = 12; foreach (var g in groups) { string was = g; float w = Kit.WideOf(g, 21) + 30; if (x + w > 418) { x = 12; y += 46; } var b = Kit.Press(p.transform, g, null, x, y, w, 40, Kit.Quiet, () => { _group = was; var old = _pal; Palette(); _pal.SetSiblingIndex(old.GetSiblingIndex()); old.gameObject.SetActive(false); Destroy(old.gameObject); }, null, 21); b.On = g == _group; x += w + 6; }
            y += 52; var r = Kit.Scroll(p.transform, 12, y, 410, 484 - y - 10); const float cw = 126, ch = 124; int n = 0; void One(string kind, Frame f, string name, string about)
            {
                float cx = n % 3 * (cw + 6), cy = n / 3 * (ch + 6); n++; var c = Kit.Press(r.inside, null, null, cx, cy, cw, ch, Kit.Well, () => { float at = _play ? _cursor : Snapped(_cursor); var i = Add(kind, f?.id, at, _lane); if (!_play) { Cursor_(Mathf.Max(i.at + OpensAfter(i) + 2.5f, at)); } Show_(i.at); }, about); var pic = Kit.Pic(c.transform, "Looks", null, 4, 4, cw - 8, 86); Kit.Fit(Kit.Say(c.transform, name, 20, 4, 91, cw - 8, 30, Kit.Ink, TextAnchor.MiddleCenter));
                if (f != null) { pic.uvRect = new Rect(0, 0.14f, 1, 0.72f); Thumb(pic, f); } else { var had = Looked(kind); if (had?.tex != null) { pic.texture = had.tex; pic.color = Color.white; } else _waits.Add((kind, pic)); }
                var pl = c.gameObject.AddComponent<Pull>(); pl.enter = _ => { if (f == null) { _over3 = kind; _overAt = Time.unscaledTime; _movingOn = pic; } }; pl.exit = _ => { if (_over3 == kind) _over3 = null; }; pl.begin = e => Ghost(pic, name, e); pl.drag = e => Ghosted(e, kind, f); pl.end = e => { if (_ghost != null) { Destroy(_ghost.gameObject); _ghost = null; } _drop.gameObject.SetActive(false); int l = LaneAt(e); float t = TimeRaw(e); if (l < 0 && Down(e) > 56 && Down(e) < 440) l = _lane; if (l >= 0 && t >= _from0 - 0.5f && t < _from0 + Span) Add(kind, f?.id, Snapped(Mathf.Max(0, t)), l); };
            }
            if (_group == "Your pictures") { foreach (var f in Library.Frames.Take(300)) One("picture", f, f.name, "Click to add it at the cursor, or drag it to the line"); if (n == 0) Kit.Say(r.inside, "Pictures you draw or paste will be here.", 23, 20, 30, 350, 90, Kit.Soft, TextAnchor.MiddleCenter); } else foreach (var k in Kinds.All.Where(k => k.group == _group && !k.picture)) One(k.id, null, k.name, k.about + " Click to add it at the cursor, or drag it to the line.");
            r.Tall((n + 2) / 3 * (ch + 6));
        }
        RawImage _movingOn;

        void Ghost(RawImage pic, string name, PointerEventData e) { HintCard.Hush(null); var g = Kit.Plate(_root, "In hand", new Color(0.56f, 0.20f, 0.50f, 0.95f), 0, 0, 150, 128); var q = Kit.Pic(g.transform, "Looks", pic.texture, 6, 6, 138, 88); if (pic.texture != null) { q.color = Color.white; q.uvRect = pic.uvRect; } Kit.Fit(Kit.Say(g.transform, name, 20, 6, 96, 138, 28, Kit.Ink, TextAnchor.MiddleCenter)); var cg = g.gameObject.AddComponent<CanvasGroup>(); cg.blocksRaycasts = false; cg.alpha = 0.92f; _ghost = g.rectTransform; Follow(e); }
        void Follow(PointerEventData e) { if (_ghost == null) return; RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, e.position, null, out var p); _ghost.anchoredPosition = new Vector2(p.x - _root.rect.xMin - 75, p.y - _root.rect.yMax + 140); }
        void Ghosted(PointerEventData e, string kind, Frame f) { Follow(e); int l = LaneAt(e); float t = TimeRaw(e); bool on = l >= 0 && t >= _from0; if (_drop.gameObject.activeSelf != on) _drop.gameObject.SetActive(on); if (on) _drop.anchoredPosition = new Vector2(X(Snapped(t)) - 1, -36); }

        /// <summary>How a kind looks, worked out once behind the scenes and then kept.</summary>
        static Looks Looked(string kind)
        {
            if (_looks.TryGetValue(kind, out var l)) return l; l = _looks[kind] = new Looks(); lock (_toLook) { _toLook.Enqueue((kind, new Item { kind = kind, seed = 7, hold = 3f })); if (_looking == null) _looking = Task.Run(Look_); } return l;
        }
        static void Look_()
        {
            while (true)
            {
                string id; Item i; lock (_toLook) { if (_toLook.Count == 0) { _looking = null; return; } (id, i) = _toLook.Dequeue(); }
                try { var b = Kinds.Make(i, Vector3.zero, 0, null, null).SelectMany(s => s.bursts).ToList(); var p = new SkyPainter(172, 126, false); float best = p.Frame(b, out float t0, out float t1, out var way); p.gain = 1.15f; p.Paint(b, best); var l = new Looks { bursts = b, look = p.look, way = way, open = p.open, first = t0, last = t1, made = p }; lock (_toLook) _looked.Enqueue((id, l)); } catch (Exception e) { Debug.LogWarning("[Fireworks] how " + id + " looks: " + e.Message); }
            }
        }
        void Looking()
        {
            (string id, Looks l) got = default; lock (_toLook) if (_looked.Count > 0) got = _looked.Dequeue(); if (got.l != null) { var l = _looks[got.id]; var t = new Texture2D(172, 126, TextureFormat.RGBA32, false) { name = "looks " + got.id, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; t.SetPixels32(got.l.made.px); t.Apply(false, true); l.tex = t; l.bursts = got.l.bursts; l.look = got.l.look; l.way = got.l.way; l.open = got.l.open; l.first = got.l.first; l.last = got.l.last; foreach (var (id, pic) in _waits) if (id == got.id && pic != null) { pic.texture = t; pic.color = Color.white; } }
            // under the pointer it moves
            if (_over3 != null && Time.unscaledTime - _overAt > 0.15f && _looks.TryGetValue(_over3, out var o) && o.bursts != null && _movingOn != null) { if (_moving == null) { _moving = SkyView.Make(Kit.Pic(_movingOn.transform, "Moving", null, 0, 0, 118, 86), 172, 126, false); _views.Add(_moving); _movingId = null; } if (_movingId != _over3) { _movingId = _over3; _moving.transform.SetParent(_movingOn.transform, false); Kit.Fill((RectTransform)_moving.transform); _moving.painter.look = o.look; _moving.painter.open = o.open; _moving.Show(o.bursts); _movingAt = o.first; _moving.image.color = new Color(1, 1, 1, 0); } _movingAt += Time.unscaledDeltaTime; if (_movingAt > o.last + 0.4f) _movingAt = o.first; _moving.at = _movingAt; if (o.way != null) _moving.painter.look = SkyPainter.Along(o.way, (_movingAt - o.first) / (o.last - o.first)); }
            if (_moving != null) { var c = _moving.image.color; float a = Mathf.MoveTowards(c.a, _over3 == _movingId ? 1 : 0, Time.unscaledDeltaTime * 3f); if (a != c.a) { c.a = a; _moving.image.color = c; } }
        }
        string _movingId; float _movingAt;

        // ------------------------------------------------------------------ what can be chosen for the picked things

        void Inspect()
        {
            if (_insp == null) return; Kit.Empty(_insp); var l = Picked; const float w = 392; var r = _inspRoll = Kit.Scroll(_insp, 20, 12, w + 10, 460); var t = r.inside; float y = 0; var pan = r.gameObject;
            if (l.Count == 0)
            {
                Kit.Say(t, "The whole show", 28, 0, y, w, 44, Kit.Ink); y += 48; var about = Kit.Say(t, "Click a thing on the line to change it. Drag things to move them.", 22, 0, y, w, 62, Kit.Dim); y += 72; Kit.Slider(t, "How bright all of it is", 0.3f, 1, _show.bright, 0, y, w, v => Edit(() => _show.bright = v, "bright"), v => Mathf.RoundToInt(v * 100) + "%", "For everybody who sees it"); y += 84; Kit.Switch(t, "Night comes for it", _show.night, 0, y, w, 50, v => Edit(() => _show.night = v), "The evening comes over within a minute, and goes again after the show"); y += 64;
                Kit.Say(t, _show.items.Count == 0 ? "" : (_show.items.Count == 1 ? "1 thing" : _show.items.Count + " things") + " from " + (_show.boxes.Count == 1 ? "one box" : _show.boxes.Count + " boxes") + ", " + Kit.Clock(_show.Length) + " long.", 22, 0, y, w, 40, Kit.Gold); y += 44; r.Tall(y); return;
            }
            var i = l[0]; var k = Kinds.Of(i.kind); bool pic = l.All(x => !string.IsNullOrEmpty(x.frame)), one = l.Count == 1; var key = string.Join(",", l.Select(x => x.id)).GetHashCode().ToString(); void All(string what, Action<Item> a) => Edit(() => { foreach (var x in l) a(x); _lineDirty = true; }, what + key);
            Kit.Fit(Kit.Say(t, one ? NameOf(i) : l.Count + " things picked", 28, 0, y, w, 44, Kit.Ink)); y += 46; if (one) { int lines = Mathf.Clamp(Mathf.CeilToInt(Kit.WideOf(k.about, 21) * 1.12f / w), 1, 3); Kit.Say(t, k.about, 21, 0, y, w, lines * 27 + 4, Kit.Dim); y += lines * 27 + 12; } else { Kit.Say(t, "A change here changes all of them.", 21, 0, y, w, 34, Kit.Dim); y += 42; }
            if (one && pic) { Kit.Press(t, "Draw on it", "pen", 0, y, 190, 50, Kit.Idle, () => Draw(i), "Open the picture on the night sheet", 22); if (Making.Before(_show, i) != null) Kit.Choose(t, new[] { "Rocket", "Glides" }, i.glide ? 1 : 0, 200, y, 192, 50, v => All("glide", x => x.glide = v == 1), new[] { "A rocket climbs and opens as this picture", "The stars of the picture before it glide into this one" }, 21); y += 60; }
            if (one && Speaks(k)) { Kit.Say(t, "What it says", 22, 0, y, w, 34, Kit.Soft); y += 36; Kit.Field(t, i.words, k.id == "newyear" ? "2027" : "HELLO", 0, y, w, 52, 60, v => { if (v != i.words) { All("words", x => x.words = v); } }); y += 64; }
            if (!pic)
            {
                Kit.Say(t, "Colors", 22, 0, y, 90, 50, Kit.Soft); string[] now = { i.a, i.b, i.c }, own = { k.a, k.b, k.c }; for (int c = 0; c < 3; c++) { int q = c; Kit.Press(t, null, null, 96 + c * 66, y, 58, 48, Kinds.Paint(now[c], own[c]), () => Colors(q == 0 ? "First color" : q == 1 ? "Second color" : "Third color", string.IsNullOrEmpty(now[q]) ? own[q] : now[q], hex => { All("color" + q, x => { if (q == 0) x.a = hex; else if (q == 1) x.b = hex; else x.c = hex; }); Inspect(); }), q == 0 ? "The color it opens in" : q == 1 ? "The color it goes over to" : "Its tails, hearts and sparks"); }
                Kit.Press(t, "Its own", null, 300, y, 92, 48, Kit.Idle, () => { All("own", x => x.a = x.b = x.c = ""); Inspect(); }, "The colors it came with", 21); y += 60;
            }
            Kit.Slider(t, "Size", 0.3f, 2.5f, i.size, 0, y, w, v => All("size", x => x.size = v), v => Mathf.RoundToInt(v * 100) + "%", "How large it opens", null, 0.05f); y += 78; bool water = l.All(x => Kinds.Of(x.kind).group == "Water"), flies = l.All(x => Flies(Kinds.Of(x.kind))), climbs = l.Any(x => !Kinds.Of(x.kind).ground); if (water || flies || climbs) { Kit.Slider(t, water ? "How far out" : flies ? "How high it flies" : "Height", 0.4f, 1.6f, i.height, 0, y, w, v => All("height", x => x.height = v), v => !water && !flies && !k.ground ? Mathf.RoundToInt(v * k.height) + " m" : Mathf.RoundToInt(v * 100) + "%", water ? "How far from the box it plays on the water" : flies ? "How high above the box it goes its round" : "How high it climbs", null, 0.05f); y += 78; }
            if (l.All(x => Kinds.Of(x.kind).picture || Kinds.Of(x.kind).words)) { Kit.Slider(t, "It hangs there for", 1, 12, i.hold, 0, y, w, v => All("hold", x => x.hold = v), v => v.ToString("0.0") + " s", null, null, 0.5f); y += 78; }
            if (!pic) { Kit.Slider(t, "How many", 1, 20, i.count, 0, y, w, v => All("count", x => x.count = Mathf.RoundToInt(v)), v => Mathf.RoundToInt(v).ToString(), "One after another from the same box", null, 1); y += 78; Kit.Slider(t, "Seconds between them", 0.2f, 6, i.gap, 0, y, w, v => All("gap", x => x.gap = v), v => v.ToString("0.0") + " s", "Only when there is more than one", null, 0.1f); y += 78; }
            if (!water && !flies) { Kit.Slider(t, "Leans over", 0, 40, i.lean, 0, y, w, v => All("lean", x => x.lean = v), v => v < 0.5f ? "straight up" : Mathf.RoundToInt(v) + " degrees", "Tilts the tube in its box", null, 1); y += 78; } Kit.Slider(t, water || flies ? "Which way it goes" : "To which side", 0, 360, Mathf.Repeat(i.way, 360), 0, y, w, v => All("way", x => x.way = v), Side_, "Counted from the front of the box", null, 5); y += 78;
            if (_show.boxes.Count > 1) { Kit.Say(t, "Comes from", 22, 0, y, 130, 50, Kit.Soft); Kit.Press(t, _show.boxes[Mathf.Clamp(i.box, 0, _show.boxes.Count - 1)].name, "box", 136, y, w - 136, 50, Kit.Idle, () => { int to = (i.box + 1) % _show.boxes.Count; All("box", x => x.box = to); Inspect(); }, "Click for the next box", 22); y += 62; }
            r.Tall(y);
        }
        static bool Flies(Kind k) => k.group == "Creatures" || k.id == "flyingwords";
        static string Side_(float v) { string[] n = { "to the front", "front right", "to the right", "back right", "to the back", "back left", "to the left", "front left" }; return n[Mathf.RoundToInt(v / 45f) % 8]; }

        // ------------------------------------------------------------------ boxes, music, midnight

        /// <summary>Where a box stands, as seen from me: how far and in which direction.</summary>
        static string WhereIs(Vector3 at) { var cam = Camera.main; if (cam == null) return ""; var d = at - cam.transform.position; float up = d.y; d.y = 0; float far = d.magnitude; if (far < 2) return "right beside you"; var f = cam.transform.forward; f.y = 0; float a = Mathf.Repeat(Vector3.SignedAngle(f, d, Vector3.up), 360); string[] n = { "ahead of you", "ahead, to the right", "to your right", "behind you, to the right", "behind you", "behind you, to the left", "to your left", "ahead, to the left" }; return Units.Text(Mathf.RoundToInt(far) + " m") + " " + n[Mathf.RoundToInt(a / 45f) % 8] + (up > 6 ? ", higher up" : up < -6 ? ", lower down" : ""); }

        void AddBox()
        {
            var l = FireBox.All.Where(b => b != null && b.gameObject.activeInHierarchy && !string.IsNullOrEmpty(b.Key) && !_show.boxes.Any(x => x.key == b.Key)).OrderBy(b => Vector3.Distance(b.Position, _box.at)).Take(60).ToList(); var c = Pop(760, 640); Kit.Say(c.transform, "Which box joins in?", 30, 36, 20, 520, 54, Kit.Ink); Kit.Press(c.transform, "Close", "close", 576, 22, 150, 52, Kit.Idle, () => Popped(null), null, 22);
            if (l.Count == 0) { Kit.Say(c.transform, "No other box stands in the world yet. Buy one and set it down anywhere, on the beach or a roof, and it is offered here.", 25, 70, 200, 620, 160, Kit.Soft, TextAnchor.MiddleCenter); } var r = Kit.Scroll(c.transform, 30, 92, 700, 440); for (int i = 0; i < l.Count; i++) { var b = l[i]; Kit.Press(r.inside, Cap(b.Called) + ", " + WhereIs(b.Position), "box", 0, i * 66, 680, 58, Kit.Idle, () => { Popped(null); Join(b); }, "It gets a lane of its own", 23); } r.Tall(l.Count * 66);
            Kit.Press(c.transform, "One beside box 1, that isn't there", "plus", 30, 556, 700, 58, Kit.Quiet, () => { Popped(null); Edit(() => _show.boxes.Add(new BoxOf { key = "", name = "Box " + (_show.boxes.Count + 1) })); _lane = _show.boxes.Count - 1; _lineDirty = true; }, "Its fireworks come up a few steps beside the first box", 23);
        }
        static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0]) + s.Substring(1);
        void Join(FireBox b) { Edit(() => _show.boxes.Add(new BoxOf { key = b.Key, name = "Box " + (_show.boxes.Count + 1) })); _lane = _show.boxes.Count - 1; _lineDirty = true; LookOn(); Heads(); Note("It has a lane of its own now."); }

        void BoxCard(int n)
        {
            if (n < 0 || n >= _show.boxes.Count) return; var o = _show.boxes[n]; var c = Pop(700, 420); var there = FireBox.ByKey(o.key); Kit.Press(c.transform, null, "left", 30, 28, 60, 60, Kit.Idle, () => { int k = (n + _show.boxes.Count - 1) % _show.boxes.Count; Current(k); BoxCard(k); }, "The box before"); Kit.Press(c.transform, null, "right", 610, 28, 60, 60, Kit.Idle, () => { int k = (n + 1) % _show.boxes.Count; Current(k); BoxCard(k); }, "The next box"); Kit.Field(c.transform, o.name, "Its name", 104, 30, 492, 56, 24, v => { if (v.Trim().Length > 0 && v.Trim() != o.name) { Edit(() => o.name = v.Trim()); _lineDirty = true; } });
            int things = _show.items.Count(i => Mathf.Clamp(i.box, 0, _show.boxes.Count - 1) == n); Kit.Say(c.transform, there != null ? Cap(there.Called) + ", " + WhereIs(there.Position) + "." : n == 0 ? "The box this show is lit at." : "It isn't in the world now. Its fireworks come up a few steps beside the first box.", 25, 40, 110, 620, 80, Kit.Soft, TextAnchor.MiddleCenter); Kit.Say(c.transform, things == 0 ? "Nothing goes up from it yet." : things == 1 ? "1 thing goes up from it." : things + " things go up from it.", 23, 40, 196, 620, 40, Kit.Dim, TextAnchor.MiddleCenter);
            if (_show.boxes.Count > 1) Kit.Press(c.transform, "Take this box out", "clear", 40, 324, 300, 62, Kit.Idle, () => Ask("Take \"" + o.name + "\" out of this show?", things == 0 ? "The box itself stays where it stands." : "What goes up from it moves to the first box that is left.", "Take it out", "Keep it", () => { Edit(() => { _show.boxes.RemoveAt(n); foreach (var i in _show.items) if (i.box == n) i.box = 0; else if (i.box > n) i.box--; }); _lane = 0; _lineDirty = true; LookOn(); }), null, 23); Kit.Press(c.transform, "Done", null, 440, 324, 220, 62, Kit.Hot, () => Popped(null));
        }

        void MusicCard()
        {
            var c = Pop(740, 520); var t = c.transform; Kit.Say(t, "Music", 32, 36, 20, 400, 54, Kit.Ink); bool has = !string.IsNullOrEmpty(_show.music); var s = has ? Song.Of(_show.music) : null; Kit.Fit(Kit.Say(t, has ? System.IO.Path.GetFileNameWithoutExtension(_show.music) : "A song from this computer: mp3, ogg, wav and others.", 24, 36, 74, 668, 40, Kit.Gold)); Kit.Say(t, "It plays in step with the show for whoever starts it. Others see the show with its own sounds.", 22, 36, 114, 668, 62, Kit.Dim);
            Kit.Press(t, has ? "Another song" : "Choose a song", "folder", 36, 186, 330, 62, has ? Kit.Idle : Kit.Hot, () => Files.Open("Choose a song", Files.MusicKinds, "public.audio", Environment.SpecialFolder.MyMusic, p => { if (this == null || _show == null) return; Edit(() => { _show.music = p; _show.musicFrom = 0; }); Popped(null); _drawDirty = true; Note("Listening to the song. Its beats show up in a moment."); }), null, 24); if (has) Kit.Press(t, "No music", "close", 380, 186, 324, 62, Kit.Idle, () => { Edit(() => _show.music = ""); _song?.Stop(); Popped(null); _drawDirty = true; }, "The show without a song. The file stays where it is.", 24);
            if (has) { float most = s != null && s.ready ? Mathf.Max(1, s.seconds - 1) : 300; Kit.Slider(t, "The show begins at this place of the song", 0, most, Mathf.Clamp(_show.musicFrom, 0, most), 36, 268, 668, v => { Edit(() => _show.musicFrom = v, "from"); _drawDirty = true; }, v => Tenths(v), "You can also drag the song along on the line", null, 0.1f); Kit.Slider(t, "How loud", 0, 1, _show.musicLoud, 36, 350, 668, v => Edit(() => _show.musicLoud = v, "loud"), v => Mathf.RoundToInt(v * 100) + "%"); }
            Kit.Press(t, "Done", null, 504, 440, 200, 60, has ? Kit.Hot : Kit.Idle, () => Popped(null));
        }

        void MidnightCard()
        {
            var c = Pop(760, 480); var t = c.transform; bool set = StudioRunner.Armed == _show.id; void Shut_() { Popped(null); if (_again3) { _again3 = false; Whole(); } } _overEsc = Shut_; Kit.Say(t, "Midnight", 32, 36, 20, 400, 54, Kit.Ink); float m = _show.midnight; Kit.Say(t, m < 0 ? "Set the mark on the moment that should fall on midnight: the big picture, the last heart. Then let the show start by itself." : "The mark stands at " + Tenths(m) + ". So the show begins at " + DateTime.Today.AddDays(1).AddSeconds(-m).ToString("h:mm:ss tt", System.Globalization.CultureInfo.InvariantCulture) + " and that moment falls on midnight.", 24, 36, 80, 688, 100, Kit.Soft);
            Kit.Press(t, "Mark at the cursor (" + Tenths(_cursor) + ")", "moon", 36, 196, 410, 62, m < 0 ? Kit.Hot : Kit.Idle, () => { Edit(() => _show.midnight = Mathf.Round(_cursor * 10) / 10f); _drawDirty = true; MidnightCard(); }, "You can also drag the mark on the line", 24); var cd = m < 0 ? _show.items.Where(i => i.kind == "countdown").OrderBy(i => i.at).FirstOrDefault() : null; if (cd != null) Kit.Press(t, "At zero", "clock", 460, 196, 264, 62, Kit.Hot, () => { Edit(() => _show.midnight = cd.at + Kinds.ToZero); _drawDirty = true; MidnightCard(); }, "The countdown in this show reaches zero at midnight", 24); else { var no = Kit.Press(t, "No mark", "close", 460, 196, 264, 62, Kit.Idle, () => { Edit(() => _show.midnight = -1); if (set) StudioRunner.Disarm(); Whole(); }, null, 24); no.Off = m < 0; }
            var sw = Kit.Switch(t, "Start by itself at midnight", set, 36, 280, 688, 58, v => { if (v && (_show.items.Count == 0 || _show.midnight < 0)) { Note(_show.items.Count == 0 ? "Put something in the show first." : "Set the mark first."); MidnightCard(); return; } if (v && FireBox.ByKey(_box.key) is FireBox here && !here.Open(out var no)) { Note(no); MidnightCard(); return; }
                if (v) { var had = StudioRunner.Armed != null && StudioRunner.Armed != _show.id ? Library.ShowOf(StudioRunner.Armed) : null; _dirty = true; Save(); StudioRunner.Arm(_show, _box.at, _box.yaw); Note("Set: " + StudioRunner.Waits + (had != null ? ", instead of \"" + had.name + "\"." : ".")); } else { StudioRunner.Disarm(); Note("It won't start by itself now."); } _again3 = true; }, "Tonight, on this computer's clock, whether this screen is open or not", 25);
            Kit.Say(t, "Keep the game open and be in this world with your boxes.", 22, 36, 342, 688, 40, Kit.Dim); Kit.Press(t, "Done", null, 524, 400, 200, 60, Kit.Hot, Shut_);
        }
        bool _again3;

        void Practice()
        {
            if (_pending > 0 || _turning.Count > 0) { Note("One moment: the last picture is still becoming stars."); return; } if (_show.items.Count == 0) { Note("Put something on the line first."); return; } float from = _cursor >= _show.Length - 1 ? 0 : _cursor; if (!_show.items.Any(i => i.at >= from)) from = 0; if (Display.Playing != null && !Display.Alone) { Note("A show is on now. Practice when it is over."); return; } _dirty = true; Save(); if (!Display.Practice(_show, _box.at, _box.yaw, from)) { Note("It would not start. Try once more."); return; } StudioRunner.From(from); StudioRunner.Started(true); Close();
        }

        // ------------------------------------------------------------------ every frame, and the keys

        float _shownC = -1, _shownLen = -1; bool _shownPlay, _songWas; string _shownSong;
        void LineTick()
        {
            float dt = Mathf.Min(0.1f, Time.unscaledDeltaTime); if (_again && Time.unscaledTime > _againAt) { _again = false; _whole.Ask(_show, Stands()); _lineDirty = true; } if (_whole.Take()) { _sky.Show(_whole.bursts); _drawDirty = true; } Dragging(dt); Looking();
            var song = SongHere; bool ready = song != null || !string.IsNullOrEmpty(_show.music) && Song.Of(_show.music)?.no != null; if (ready != _songWas || _shownSong != _show.music) { _songWas = ready; _shownSong = _show.music; _drawDirty = true; }
            if (_play) { _cursor += dt; float len = _len + 0.5f; if (_cursor > len) { _cursor = len; _play = false; } if (X(_cursor) > LineW * 0.92f && _drag == null) { _from0 = _cursor - Span * 0.12f; _drawDirty = true; } } if (_play || _song != null) { _song ??= new SongPlayer(gameObject); _song.Follow(_play && !FramePlaying ? song : null, _cursor + _show.musicFrom, _show.musicLoud); }
            if (_lineDirty) { _lineDirty = false; int had = _rows.Count; float tall = Tall; Rows(); if (_heads.childCount != _rows.Count || Tall != tall || had != _rows.Count || _headsFor != Boxes_) { _headsFor = Boxes_; Heads(); } _drawDirty = true; } if (_drawDirty) { _drawDirty = false; PutLine(); }
            foreach (var b in _bloks.Values) if (Mathf.Abs(b.y - b.want) > 0.2f) { b.y = Mathf.Lerp(b.y, b.want, 1 - Mathf.Exp(-dt * 16)); b.r.anchoredPosition = new Vector2(b.r.anchoredPosition.x, -b.y); }
            _sky.at = _cursor; float cx = X(_cursor) - 1; if (_curs.anchoredPosition.x != cx) _curs.anchoredPosition = new Vector2(cx, 0); float l = _len; if (Mathf.Abs(_shownC - _cursor) > 0.049f || l != _shownLen) { _shownC = _cursor; _shownLen = l; _clock.text = Tenths(_cursor) + " / " + Kit.Clock(l); } if (_play != _shownPlay) { _shownPlay = _play; _playTap.icon.sprite = Icons.Of(_play ? "pause" : "play"); }
        }
        string _headsFor; string Boxes_ => string.Join("|", _show.boxes.Select(b => b.name + b.key)) + _lane;
        static bool FramePlaying => Display.Playing != null && Display.Into > -1;
        void LineKeys(Keyboard kb, bool ctrl, bool shift)
        {
            if (kb.spaceKey.wasPressedThisFrame) PlayPause(); if (kb.homeKey.wasPressedThisFrame) { Cursor_(0); _from0 = 0; _drawDirty = true; } if (kb.endKey.wasPressedThisFrame) { Cursor_(_show.Length); Show_(_cursor); } if (kb.deleteKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame) OutItems();
            if (ctrl && kb.aKey.wasPressedThisFrame) PickAll(); if (ctrl && kb.cKey.wasPressedThisFrame && _sel.Count > 0) { CopyItems(); _copiedAt = -1; Note(_clip.Count == 1 ? "Copied. Ctrl+V puts it at the cursor." : _clip.Count + " things copied. Ctrl+V puts them at the cursor."); } if (ctrl && kb.dKey.wasPressedThisFrame && _sel.Count > 0) { CopyItems(); PasteItems(); }
            float by = kb.leftArrowKey.wasPressedThisFrame ? -1 : kb.rightArrowKey.wasPressedThisFrame ? 1 : 0; if (by != 0) { by *= shift ? 1f : 0.1f; var l = Picked; if (l.Count == 0) Cursor_(_cursor + by); else { by = Mathf.Max(by, -l.Min(i => i.at)); Edit(() => { foreach (var i in l) i.at = Mathf.Round((i.at + by) * 100) / 100f; }, "nudge"); _lineDirty = true; } }
        }
        void LineGone() { _song?.Stop(); if (Display.Playing == null || Display.Playing != _show) Song.Forget(); }
    }
}
