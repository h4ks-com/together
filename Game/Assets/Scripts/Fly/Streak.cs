using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Together.Talk;
using UnityEngine;

namespace Together.Fly
{
    /// <summary>How somebody's streak looks: any colours (side by side as stripes, or running into each other along it), any
    /// emoji scattered on it, how wide it is and how long it lasts. As text it is "colours|way|emoji|width|seconds|how many".</summary>
    public class StreakLook
    {
        public const string Plain = "ff8fb8|side|❤️|0.6|2.4|1";
        public List<Color> colours = new List<Color>(); public bool along; public string emoji = ""; public float width = 0.6f, seconds = 2.4f, many = 1f;
        public List<char> bits = new List<char>(); public string code;

        public static StreakLook Read(string code)
        {
            var s = new StreakLook(); var p = (string.IsNullOrWhiteSpace(code) ? Plain : code).Split('|');
            foreach (var c in p[0].Split(',', '.')) if (s.colours.Count < 7 && ColorUtility.TryParseHtmlString("#" + c.Trim().TrimStart('#'), out var k)) { k.a = 1; s.colours.Add(k); }
            if (s.colours.Count == 0) s.colours.Add(new Color(1f, 0.56f, 0.72f));
            s.along = p.Length > 1 && p[1] == "along";
            if (p.Length > 2) { s.bits = Emoji.In(p[2]).Distinct().Take(6).ToList(); s.emoji = string.Concat(s.bits.Select(Emoji.Plain)); }
            float F(int i, float or, float lo, float hi) => p.Length > i && float.TryParse(p[i], NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? Mathf.Clamp(v, lo, hi) : or;
            s.width = F(3, 0.6f, 0.2f, 1.6f); s.seconds = F(4, 2.4f, 0.8f, 5f); s.many = F(5, 1f, 0.3f, 3f);
            s.code = s.Write(); return s;
        }
        public string Write() => string.Join(",", colours.Select(c => ColorUtility.ToHtmlStringRGB(c).ToLowerInvariant())) + "|" + (along ? "along" : "side") + "|" + emoji + "|"
            + width.ToString("0.##", CultureInfo.InvariantCulture) + "|" + seconds.ToString("0.##", CultureInfo.InvariantCulture) + "|" + many.ToString("0.##", CultureInfo.InvariantCulture);

        /// <summary>In words, for companions and for whoever reads what is about.</summary>
        public string Words()
        {
            string Name(Color c) { Color.RGBToHSV(c, out float h, out float s, out float v); h *= 360; return v < 0.2f ? "black" : s < 0.14f ? v > 0.85f ? "white" : "grey" : h < 14 || h > 345 ? s < 0.55f && v > 0.8f ? "pink" : "red" : h < 42 ? "orange" : h < 68 ? "yellow" : h < 165 ? "green" : h < 198 ? "turquoise" : h < 255 ? "blue" : h < 290 ? "violet" : "pink"; }
            return string.Join(" and ", colours.Select(Name).Distinct()) + (bits.Count > 0 ? " with " + emoji : "");
        }

        static string _mine; static float _at;
        /// <summary>Mine: kept on my phone (each companion has a phone of its own).</summary>
        public static string Mine
        {
            get { var d = Phone.PhoneHub.Instance?.Data; return d != null && !string.IsNullOrEmpty(d.S.settings.streak) ? d.S.settings.streak : _mine ?? Plain; }
            set { _mine = Read(value).code; var d = Phone.PhoneHub.Instance?.Data; if (d != null) { d.S.settings.streak = _mine; d.Dirty(); } }
        }
        static readonly Dictionary<string, StreakLook> Known = new Dictionary<string, StreakLook>();
        public static StreakLook Of(string code)
        {
            code = string.IsNullOrEmpty(code) ? Plain : code; if (Known.TryGetValue(code, out var s)) return s;
            if (Known.Count > 60) Known.Clear(); return Known[code] = Read(code);
        }
    }

    /// <summary>The streak itself: a band that hangs in the air where they flew and fades from its far end, with its emoji turning
    /// slowly on it.</summary>
    public class Streak : MonoBehaviour
    {
        struct Dot { public Vector3 at; public float born, run; public bool first; }
        struct Bit { public Vector3 at, drift; public float born, size, spin, angle, phase; public char c; }
        const int Most = 260, MostBits = 150;
        readonly List<Dot> _dots = new List<Dot>(); readonly List<Bit> _bits = new List<Bit>();
        StreakLook _look = StreakLook.Of(null); Mesh _band, _stickers; float _run, _bitAt; bool _was; GameObject _bitsGo;
        readonly List<Vector3> _v = new List<Vector3>(), _n = new List<Vector3>(); readonly List<Vector2> _uv = new List<Vector2>(), _off = new List<Vector2>(); readonly List<Color> _c = new List<Color>(); readonly List<int> _t = new List<int>();
        static Material _mat; public static Material Mat => _mat != null ? _mat : _mat = new Material(Resources.Load<Shader>("Shaders/Streak"));

        public static Streak Make(string who)
        {
            var go = new GameObject("streak of " + who); var s = go.AddComponent<Streak>(); s._band = New(); go.AddComponent<MeshFilter>().sharedMesh = s._band; Show(go, Mat);
            s._bitsGo = new GameObject("stickers"); s._bitsGo.transform.SetParent(go.transform, false); s._stickers = New(); s._bitsGo.AddComponent<MeshFilter>().sharedMesh = s._stickers; Show(s._bitsGo, Emoji.World);
            return s;
        }
        static Mesh New() { var m = new Mesh { name = "streak" }; m.MarkDynamic(); m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32; return m; }
        static void Show(GameObject go, Material m) { var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; }
        void OnDestroy() { if (_band != null) Destroy(_band); if (_stickers != null) Destroy(_stickers); }

        /// <summary>For checking: metres of it there are now, and how many emoji.</summary>
        public float Long { get { float l = 0; for (int i = 1; i < _dots.Count; i++) if (!_dots[i].first) l += (_dots[i].at - _dots[i - 1].at).magnitude; return l; } }
        public int Stickers => _bits.Count;
        public StreakLook Look => _look;
        /// <summary>How wide it is drawn to what its look says (a ribbon from a wing tip is a narrow one).</summary>
        public float Scale = 1f;

        /// <summary>Every frame: from where, whether it is being drawn, and how it looks.</summary>
        public void Tick(Vector3 from, bool on, Vector3 v, string code)
        {
            float now = Time.time, speed = v.magnitude; _look = StreakLook.Of(code);
            if (on)
            {
                if (_was && _dots.Count > 0 && (from - _dots[_dots.Count - 1].at).magnitude > Mathf.Max(8f, speed * 0.6f)) _was = false;      // (put somewhere else at once: a new one begins)
                if (!_was) { _dots.Add(new Dot { at = from, born = now, run = _run, first = true }); _dots.Add(new Dot { at = from, born = now, run = _run }); _was = true; _bitAt = _run + 1.5f; }
                var last = _dots[_dots.Count - 2]; float step = (from - last.at).magnitude;
                var head = _dots[_dots.Count - 1]; _run += (from - head.at).magnitude; head.at = from; head.born = now; head.run = _run; _dots[_dots.Count - 1] = head;      // (its front end goes with the feet)
                if (step > Mathf.Max(0.3f, speed * 0.02f)) _dots.Add(head);
                while (_look.bits.Count > 0 && _run > _bitAt)
                {
                    float big = _look.width * Scale * Random.Range(0.55f, 0.95f); _bitAt += Mathf.Max(0.7f, 1.7f / _look.many) * Random.Range(0.8f, 1.2f) * Mathf.Max(1f, speed / 26f);
                    if (_bits.Count >= MostBits) _bits.RemoveAt(0);
                    _bits.Add(new Bit { at = from + Random.insideUnitSphere * _look.width * Scale * 0.42f, drift = Random.insideUnitSphere * 0.16f, born = now, size = big, spin = Random.Range(-1.1f, 1.1f), angle = Random.Range(-0.5f, 0.5f), phase = Random.value * 6f, c = _look.bits[Random.Range(0, _look.bits.Count)] });
                }
            }
            else _was = false;
            int gone = 0; while (gone < _dots.Count && now - _dots[gone].born > _look.seconds) gone++;
            if (_dots.Count - gone > Most) gone = _dots.Count - Most;
            if (gone > 0) { _dots.RemoveRange(0, gone); if (_dots.Count > 0) { var d = _dots[0]; d.first = true; _dots[0] = d; } }
            _bits.RemoveAll(b => now - b.born > _look.seconds * 0.96f);
            if (_dots.Count == 1 && !_was) _dots.Clear();
            Band(now); Bits(now);
        }

        void Band(float now)
        {
            _v.Clear(); _n.Clear(); _uv.Clear(); _off.Clear(); _c.Clear(); _t.Clear(); int k = _look.along ? 1 : _look.colours.Count; float end = _dots.Count > 0 ? _dots[_dots.Count - 1].run : 0;
            for (int s = 0; s < k; s++)
                for (int i = 0; i < _dots.Count; i++)
                {
                    var d = _dots[i]; bool next = i + 1 < _dots.Count && !_dots[i + 1].first, before = !d.first && i > 0;
                    var way = (next ? _dots[i + 1].at : d.at) - (before ? _dots[i - 1].at : d.at); if (way.sqrMagnitude < 1e-8f) way = _n.Count > 0 ? _n[_n.Count - 1] : Vector3.forward; way.Normalize();
                    float age = Mathf.Clamp01((now - d.born) / _look.seconds), near = end - d.run;
                    float half = _look.width * Scale * 0.5f * Mathf.Lerp(0.3f, 1f, Mathf.SmoothStep(0, 1, near / (2.2f * Mathf.Min(1f, Scale * 3f)))) * Mathf.Lerp(1f, 0.25f, age * age), a = (1f - Mathf.SmoothStep(0.45f, 1f, age)) * Mathf.Lerp(0.55f, 0.95f, Mathf.Clamp01(near / 1.2f));
                    Color c;
                    if (_look.along) { int m = _look.colours.Count; float u = d.run / 9f % m; int q = (int)u; c = Color.Lerp(_look.colours[q % m], _look.colours[(q + 1) % m], Mathf.SmoothStep(0, 1, (u - q) * 1.6f - 0.3f)); }
                    else c = _look.colours[s];
                    c = c.linear; c.a = a; float lo = -half + 2 * half * s / k, hi = lo + 2 * half / k;
                    int b = _v.Count; _v.Add(d.at); _v.Add(d.at); _n.Add(way); _n.Add(way); _c.Add(c); _c.Add(c); _off.Add(new Vector2(lo, 0)); _off.Add(new Vector2(hi, 0));
                    // (stripes side by side keep a clean join: only the outer edges are soft)
                    float e0 = k == 1 || s == 0 ? 0f : 0.5f, e1 = k == 1 || s == k - 1 ? 1f : 0.5f; _uv.Add(new Vector2(k == 1 ? 0 : e0 == 0 ? 0 : 0.3f, d.run)); _uv.Add(new Vector2(k == 1 ? 1 : e1 == 1f ? 1 : 0.7f, d.run));
                    if (before) { _t.Add(b - 2); _t.Add(b - 1); _t.Add(b); _t.Add(b); _t.Add(b - 1); _t.Add(b + 1); }
                }
            Fill(_band, false);
        }

        void Bits(float now)
        {
            _v.Clear(); _n.Clear(); _uv.Clear(); _off.Clear(); _c.Clear(); _t.Clear();
            foreach (var d in _bits)
            {
                float t = now - d.born, u = t / (_look.seconds * 0.96f), pop = t < 0.16f ? Mathf.Sin(t / 0.16f * Mathf.PI / 2) * 1.15f : Mathf.Lerp(1.15f, 1f, (t - 0.16f) / 0.12f), h = d.size * 0.5f * pop * (1f - 0.35f * u), a = d.angle + d.spin * t, cs = Mathf.Cos(a) * h, sn = Mathf.Sin(a) * h;
                var at = d.at + d.drift * t + Vector3.up * (Mathf.Sin(t * 2.2f + d.phase) * 0.05f); var c = new Color(1, 1, 1, 1f - Mathf.SmoothStep(0.6f, 1f, u)); var r = Emoji.Uv(d.c); int b = _v.Count;
                for (int q = 0; q < 4; q++) { _v.Add(at); _n.Add(Vector3.up); _c.Add(c); }
                _off.Add(new Vector2(-cs + sn, -sn - cs)); _off.Add(new Vector2(-cs - sn, -sn + cs)); _off.Add(new Vector2(cs - sn, sn + cs)); _off.Add(new Vector2(cs + sn, sn - cs));
                _uv.Add(new Vector2(r.xMin, r.yMin)); _uv.Add(new Vector2(r.xMin, r.yMax)); _uv.Add(new Vector2(r.xMax, r.yMax)); _uv.Add(new Vector2(r.xMax, r.yMin));
                _t.Add(b); _t.Add(b + 1); _t.Add(b + 2); _t.Add(b); _t.Add(b + 2); _t.Add(b + 3);
            }
            Fill(_stickers, true);
        }

        void Fill(Mesh m, bool _)
        {
            m.Clear(); if (_v.Count == 0) return;
            m.SetVertices(_v); m.SetNormals(_n); m.SetUVs(0, _uv); m.SetUVs(1, _off); m.SetColors(_c); m.SetTriangles(_t, 0, true); var b = m.bounds; b.Expand(3f); m.bounds = b;
        }
    }

    /// <summary>A ring of air: opens out and is gone, when somebody bursts away or comes down hard.</summary>
    public class AirRing : MonoBehaviour
    {
        Mesh _m; float _t, _big, _for; Vector3 _x, _y; Color _c; const int N = 48;
        public static void Puff(Vector3 at, Vector3 way, Color c, float big, float lasts = 0.5f)
        {
            if (Together.Net.NetGame.Headless || Application.isBatchMode) return;
            var go = new GameObject("ring of air"); go.transform.position = at; var r = go.AddComponent<AirRing>(); r._m = new Mesh(); r._m.MarkDynamic(); go.AddComponent<MeshFilter>().sharedMesh = r._m;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = Streak.Mat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            var q = Quaternion.FromToRotation(Vector3.forward, way.sqrMagnitude > 0.01f ? way.normalized : Vector3.up); r._x = q * Vector3.right; r._y = q * Vector3.up; r._c = Color.Lerp(c, Color.white, 0.55f).linear; r._big = big; r._for = lasts; r.Update();
        }
        void Update()
        {
            using var tookHere = Hitches.Took("flying things");
            _t += Time.deltaTime; float u = _t / _for; if (u >= 1) { Destroy(gameObject); return; }
            float R = _big * (1f - Mathf.Pow(1f - u, 2.6f)) + 0.2f, w = _big * 0.16f * (1f - u) + 0.02f;
            var v = new Vector3[(N + 1) * 2]; var n = new Vector3[v.Length]; var uv = new Vector2[v.Length]; var off = new Vector2[v.Length]; var c = new Color[v.Length]; var t = new int[N * 6]; var col = _c; col.a = 0.75f * (1f - u);
            for (int i = 0; i <= N; i++)
            {
                float a = i * 2 * Mathf.PI / N; var p = (_x * Mathf.Cos(a) + _y * Mathf.Sin(a)) * R; var d = -_x * Mathf.Sin(a) + _y * Mathf.Cos(a);
                for (int s = 0; s < 2; s++) { int k = i * 2 + s; v[k] = p; n[k] = d; uv[k] = new Vector2(s, a * 3); off[k] = new Vector2(s == 0 ? -w : w, 0); c[k] = col; }
                if (i < N) { int b = i * 2, q = i * 6; t[q] = b; t[q + 1] = b + 1; t[q + 2] = b + 2; t[q + 3] = b + 2; t[q + 4] = b + 1; t[q + 5] = b + 3; }
            }
            _m.vertices = v; _m.normals = n; _m.uv = uv; _m.uv2 = off; _m.colors = c; _m.triangles = t; _m.bounds = new Bounds(Vector3.zero, Vector3.one * (_big * 2.6f + 2f));
        }
        void OnDestroy() { if (_m != null) Destroy(_m); }
    }
}
