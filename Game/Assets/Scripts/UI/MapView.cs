using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Together.UI
{
    /// <summary>A line on a map, through points of the world (x, z): the way to a waypoint. It lies in the map's own
    /// space, so it turns and slides with the picture under it.</summary>
    public class MapLine : MaskableGraphic
    {
        readonly List<Vector2> _pts = new List<Vector2>(); float _wide = 1f, _dash;
        public int Count => _pts.Count;
        public void Set(IList<Vector2> pts, float wide, float dash = 0)
        {
            bool same = pts != null && pts.Count == _pts.Count && Mathf.Abs(wide - _wide) < _wide * 0.04f && dash == _dash;
            if (same) for (int i = 0; i < _pts.Count && same; i++) same = (pts[i] - _pts[i]).sqrMagnitude < 0.01f;
            if (same) return;
            _pts.Clear(); if (pts != null) _pts.AddRange(pts); _wide = wide; _dash = dash; SetVerticesDirty();
        }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear(); Color32 c = color; int n = 0;
            void Quad(Vector2 a, Vector2 b)
            {
                var d = b - a; float l = d.magnitude; if (l < 1e-4f) return; var s = new Vector2(-d.y, d.x) / l * (_wide / 2);
                vh.AddVert(a - s, c, Vector2.zero); vh.AddVert(a + s, c, Vector2.zero); vh.AddVert(b + s, c, Vector2.zero); vh.AddVert(b - s, c, Vector2.zero);
                vh.AddTriangle(n, n + 1, n + 2); vh.AddTriangle(n, n + 2, n + 3); n += 4;
            }
            for (int i = 1; i < _pts.Count && n < 60000; i++)
            {
                Vector2 a = _pts[i - 1], b = _pts[i];
                if (_dash <= 0) { Quad(a, b); if (i + 1 < _pts.Count) { var h = Vector2.one * (_wide / 2); Quad(b - new Vector2(h.x, 0), b + new Vector2(h.x, 0)); } continue; }      // (a square at each corner closes the gap)
                float l = (b - a).magnitude; var u = (b - a) / Mathf.Max(l, 1e-4f);
                for (float s = 0; s < l && n < 60000; s += _dash * 2) Quad(a + u * s, a + u * Mathf.Min(l, s + _dash));
            }
        }
    }

    /// <summary>
    /// A window onto the map: the island's picture (and a closer piece of it round the middle), turned and slid so a
    /// chosen spot of the world is at its middle; a line for the way; and marks put on it each frame (people, places,
    /// waypoints), which stay upright and the same size however the picture is turned or drawn in. The minimap and
    /// the big map are both one of these.
    /// </summary>
    public class MapView
    {
        public readonly RectTransform window; public readonly MapLine line;
        readonly RectTransform _turn, _world, _marks; readonly RawImage _far, _near; readonly Image _back;
        readonly MapPictures.Tile _tile = new MapPictures.Tile();
        /// <summary>The spot of the world (x, z) at the window's middle; how many of the screen's units a metre is; how far round the picture is turned (degrees; 0: north up).</summary>
        public Vector2 centre; public float zoom = 2f, turn;
        public bool round { get; private set; }
        public MapPictures.Tile Tile => _tile;
        /// <summary>For checking: the island's picture is in the window.</summary>
        public bool HasPicture => _far.enabled && _far.texture != null;

        class Mark { public RectTransform rt; public Image img; public Text words; public Look.Behind plate; public int frame; public string shape, said; }
        readonly Dictionary<string, Mark> _made = new Dictionary<string, Mark>(); int _frame, _late;

        public MapView(Transform parent, string name, bool round)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false); window = (RectTransform)go.transform;
            _back = go.AddComponent<Image>(); _back.color = MapPaint.Deep; _back.raycastTarget = false;
            go.AddComponent<Mask>().showMaskGraphic = true;
            Shape(round);
            _turn = Rt("Turn", window); _world = Rt("World", _turn);
            _far = new GameObject("Island", typeof(RectTransform)).AddComponent<RawImage>(); _far.transform.SetParent(_world, false); _far.raycastTarget = false; _far.enabled = false;
            var fr = _far.rectTransform; fr.anchorMin = fr.anchorMax = fr.pivot = new Vector2(0.5f, 0.5f); fr.anchoredPosition = MapPaint.World.center; fr.sizeDelta = MapPaint.World.size;
            _near = new GameObject("Near", typeof(RectTransform)).AddComponent<RawImage>(); _near.transform.SetParent(_world, false); _near.raycastTarget = false; _near.enabled = false;
            var nr = _near.rectTransform; nr.anchorMin = nr.anchorMax = nr.pivot = new Vector2(0.5f, 0.5f);
            line = new GameObject("Way", typeof(RectTransform)).AddComponent<MapLine>(); line.transform.SetParent(_world, false); line.raycastTarget = false; line.color = Look.Hot;
            var lr = line.rectTransform; lr.anchorMin = lr.anchorMax = lr.pivot = new Vector2(0.5f, 0.5f); lr.anchoredPosition = Vector2.zero; lr.sizeDelta = Vector2.zero;
            _marks = Rt("Marks", window); _marks.anchorMin = Vector2.zero; _marks.anchorMax = Vector2.one; _marks.offsetMin = _marks.offsetMax = Vector2.zero;
        }

        static RectTransform Rt(string name, Transform parent)
        {
            var r = (RectTransform)new GameObject(name, typeof(RectTransform)).transform; r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f); r.anchoredPosition = Vector2.zero; r.sizeDelta = Vector2.zero; return r;
        }

        /// <summary>Round, or a rectangle with round corners.</summary>
        public void Shape(bool isRound)
        {
            round = isRound;
            if (isRound) { _back.sprite = ToastArt.Get("disc"); _back.type = Image.Type.Simple; }
            else { _back.sprite = MenuArt.Plate; _back.type = Image.Type.Sliced; _back.pixelsPerUnitMultiplier = 1.2f; }
        }

        /// <summary>Where a spot of the world is in the window (from its middle, in the screen's units).</summary>
        public Vector2 ToWindow(Vector2 xz)
        {
            var v = (xz - centre) * zoom; float a = turn * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }
        /// <summary>The spot of the world under a point of the window.</summary>
        public Vector2 ToWorld(Vector2 local)
        {
            float a = -turn * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
            return centre + new Vector2(local.x * c - local.y * s, local.x * s + local.y * c) / Mathf.Max(zoom, 1e-4f);
        }
        public bool Inside(Vector2 local, float margin = 0)
        {
            var h = window.rect.size / 2;
            return round ? local.magnitude <= Mathf.Min(h.x, h.y) - margin : Mathf.Abs(local.x) <= h.x - margin && Mathf.Abs(local.y) <= h.y - margin;
        }
        /// <summary>The point of the window's rim towards a spot outside it.</summary>
        public Vector2 ToRim(Vector2 local, float margin)
        {
            var h = window.rect.size / 2;
            if (round) return local.normalized * (Mathf.Min(h.x, h.y) - margin);
            float k = Mathf.Min((h.x - margin) / Mathf.Max(Mathf.Abs(local.x), 1e-3f), (h.y - margin) / Mathf.Max(Mathf.Abs(local.y), 1e-3f));
            return local * Mathf.Min(1f, k);
        }
        /// <summary>How many metres of the world the window shows from corner to corner.</summary>
        public float Across => window.rect.size.magnitude / Mathf.Max(zoom, 1e-4f);

        /// <summary>Each frame, before the marks are put: the picture goes where centre, zoom and turn say.</summary>
        public void Begin()
        {
            _frame++;
            _turn.localScale = new Vector3(zoom, zoom, 1); _turn.localEulerAngles = new Vector3(0, 0, turn); _world.anchoredPosition = -centre;
            var far = MapPictures.Far; if (far != null && _far.texture != far) { _far.texture = far; _far.enabled = true; }
            // a closer piece where the island's own picture would show its dots (two metres each)
            float dot = MapPictures.Res * zoom;
            if (dot > 1.4f)
            {
                _tile.Want(centre, Across);
                if (_tile.Has) { if (_near.texture != _tile.tex) _near.texture = _tile.tex; _near.rectTransform.anchoredPosition = _tile.centre; _near.rectTransform.sizeDelta = new Vector2(_tile.span, _tile.span); }
                _near.enabled = _tile.Has;
            }
            else _near.enabled = false;
        }

        /// <summary>A mark at a spot of the world: a little picture (ToastArt's name for it; null: none), and words
        /// under it on a panel (null: none). rim: kept at the window's edge when its spot is outside. Returns where it
        /// was put, in the window.</summary>
        public Vector2 Put(string key, Vector2 xz, string shape, Color colour, float size, float spin = 0, string words = null, bool rim = false, int wordSize = 20, float lift = 0)
        {
            var at = ToWindow(xz); bool outside = !Inside(at, size * 0.5f);
            if (outside && rim) at = ToRim(at, size * 0.62f); else at.y += lift;      // (a pin stands with its point on the spot)
            if (!_made.TryGetValue(key, out var m))
            {
                bool place = key.StartsWith("sp", System.StringComparison.Ordinal); if (place && outside && !rim) return at;      // (a place's is made when it is first to be seen: the whole land has more than a screen holds)
                m = new Mark { rt = Rt(key, _marks) }; _made[key] = m; if (place && _frame > 1) m.rt.SetSiblingIndex(_late++);      // (under the people and me, as if it had been there from the start)
                m.img = m.rt.gameObject.AddComponent<Image>(); m.img.raycastTarget = false;
            }
            m.frame = _frame;
            bool show = !outside || rim; if (m.rt.gameObject.activeSelf != show) m.rt.gameObject.SetActive(show);
            if (!show) { if (m.words != null && m.words.gameObject.activeSelf) { m.words.gameObject.SetActive(false); m.said = null; } return at; }
            m.rt.anchoredPosition = at; m.rt.sizeDelta = new Vector2(size, size); m.rt.localEulerAngles = new Vector3(0, 0, spin);
            if (m.shape != shape) { m.shape = shape; m.img.enabled = shape != null; if (shape != null) m.img.sprite = ToastArt.Get(shape); }
            if (m.img.color != colour) m.img.color = colour;
            if (words != m.said)
            {
                m.said = words;
                if (words != null && m.words == null)
                {
                    m.words = Look.Words(_marks, key + " words", wordSize, Look.Bright, TextAnchor.UpperCenter); m.words.rectTransform.sizeDelta = new Vector2(420, 28); m.words.rectTransform.pivot = new Vector2(0.5f, 1f); m.plate = Look.Back(m.words, 9f, 4f);
                }
                if (m.words != null) { m.words.text = words ?? ""; m.words.gameObject.SetActive(words != null); }
            }
            if (m.words != null && words != null) { if (m.words.fontSize != wordSize) m.words.fontSize = wordSize; m.words.rectTransform.anchoredPosition = at + new Vector2(0, -size * 0.5f - 7f); }
            return at;
        }

        /// <summary>After the marks: those not put this frame go.</summary>
        public void End()
        {
            foreach (var m in _made.Values)
            {
                if (m.frame == _frame) continue;
                if (m.rt.gameObject.activeSelf) m.rt.gameObject.SetActive(false);
                if (m.words != null && m.words.gameObject.activeSelf) { m.words.gameObject.SetActive(false); m.said = null; }
            }
        }
        /// <summary>For checking: is a mark of this name showing?</summary>
        public bool Shows(string key) => _made.TryGetValue(key, out var m) && m.frame == _frame && m.rt.gameObject.activeSelf;
        public Vector2 WhereIs(string key) => _made.TryGetValue(key, out var m) ? m.rt.anchoredPosition : Vector2.zero;
    }
}
