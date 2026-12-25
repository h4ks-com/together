using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Together.Talk;
using UnityEngine;

namespace Together.Fly
{
    /// <summary>
    /// How somebody's wings look and move: theirs to design on their phone (the Wings app). It goes with the person, not the
    /// pair: whichever wings they put on take it, and every game draws them the same. Written "name:value|name:value"; whatever
    /// is left out is as the wings were made, so nothing at all ("") is a pair just as it came.
    /// </summary>
    public class WingLook
    {
        public static readonly string[] Patterns = { "plain", "fade", "span", "tips", "bars", "feathers", "rows", "speckle" };
        public static readonly string[] Styles = { "own", "steady", "flutter", "grand" };
        public static readonly string[] Pulses = { "steady", "breathe", "beat", "twinkle" };
        public static readonly string[] Drifts = { "fall", "rise", "float", "swirl" };

        // shape: how big, how wide, how long the feathers (or fingers), the outline, the two halves, and how they are carried
        public float size = 1f, span = 1f, feather = 1f, tip = 0f, upper = 1f, lower = 1f, lift = 0f, sweep = 0f;
        // colours: none, as made
        public List<Color> colours = new List<Color>(); public string pattern = "plain"; public float fine = 1f;
        // light
        public float glow = 0f; public bool glowOwn = true; public Color glowColour = Color.white; public string pulse = "steady";
        // what they leave in the air: a ribbon from each tip in flight, and emoji that come off them
        public bool trail; public float trailWidth = 0.5f, trailSecs = 1.6f;
        public string emoji = ""; public List<char> bits = new List<char>(); public float many = 1f; public string drift = "fall"; public bool shedAlways = true;
        // how they beat, how loud, and how they are held on the ground (0 folded, 1 spread)
        public float beat = 1f, swing = 1f, sound = 1f, rest = 0f; public string style = "own";
        public string code = "";

        public bool Painted => colours.Count > 0;
        public bool Changed => code.Length > 0;

        static float F(string v, float or, float lo, float hi) => float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out float f) && !float.IsNaN(f) ? Mathf.Clamp(f, lo, hi) : or;
        static string Pick(string v, string[] of) => System.Array.IndexOf(of, v) >= 0 ? v : of[0];
        static bool Hex(string v, out Color c) { bool ok = ColorUtility.TryParseHtmlString("#" + v.Trim().TrimStart('#'), out c); c.a = 1; return ok; }

        public static WingLook Read(string code)
        {
            var w = new WingLook();
            foreach (var part in (code ?? "").Split('|'))
            {
                int cut = part.IndexOf(':'); if (cut <= 0) continue; string k = part.Substring(0, cut).Trim(), v = part.Substring(cut + 1).Trim();
                switch (k)
                {
                    case "sz": w.size = F(v, 1, 0.3f, 4f); break;
                    case "sp": w.span = F(v, 1, 0.6f, 1.6f); break;
                    case "fl": w.feather = F(v, 1, 0.6f, 1.6f); break;
                    case "tp": w.tip = F(v, 0, -1f, 1f); break;
                    case "up": w.upper = F(v, 1, 0.6f, 1.5f); break;
                    case "lo": w.lower = F(v, 1, 0.6f, 1.5f); break;
                    case "li": w.lift = F(v, 0, -20f, 30f); break;
                    case "sw": w.sweep = F(v, 0, -20f, 30f); break;
                    case "c": foreach (var h in v.Split(',', '.')) if (w.colours.Count < 5 && Hex(h, out var c)) w.colours.Add(c); break;
                    case "p": w.pattern = Pick(v, Patterns); break;
                    case "f": w.fine = F(v, 1, 0.4f, 3f); break;
                    case "g": w.glow = F(v, 0, 0f, 3f); break;
                    case "gc": if (Hex(v, out var g)) { w.glowColour = g; w.glowOwn = false; } break;
                    case "pu": w.pulse = Pick(v, Pulses); break;
                    case "t": w.trail = v == "1"; break;
                    case "tw": w.trailWidth = F(v, 0.5f, 0.2f, 1.6f); break;
                    case "ts": w.trailSecs = F(v, 1.6f, 0.8f, 5f); break;
                    case "e": w.bits = Emoji.In(v).Distinct().Take(6).ToList(); w.emoji = string.Concat(w.bits.Select(Emoji.Plain)); break;
                    case "m": w.many = F(v, 1, 0.3f, 3f); break;
                    case "d": w.drift = Pick(v, Drifts); break;
                    case "w": w.shedAlways = v != "fly"; break;
                    case "b": w.beat = F(v, 1, 0.5f, 2f); break;
                    case "s": w.swing = F(v, 1, 0.5f, 1.5f); break;
                    case "v": w.sound = F(v, 1, 0f, 1.5f); break;
                    case "r": w.rest = F(v, 0, 0f, 1f); break;
                    case "st": w.style = Pick(v, Styles); break;
                }
            }
            w.code = w.Write(); return w;
        }

        public string Write()
        {
            var p = new List<string>(); string N(float f) => f.ToString("0.##", CultureInfo.InvariantCulture);
            void Num(string k, float v, float plain) { if (Mathf.Abs(v - plain) > 0.004f) p.Add(k + ":" + N(v)); }
            Num("sz", size, 1); Num("sp", span, 1); Num("fl", feather, 1); Num("tp", tip, 0); Num("up", upper, 1); Num("lo", lower, 1); Num("li", lift, 0); Num("sw", sweep, 0);
            if (colours.Count > 0) { p.Add("c:" + string.Join(",", colours.Select(c => ColorUtility.ToHtmlStringRGB(c).ToLowerInvariant()))); if (pattern != "plain") p.Add("p:" + pattern); Num("f", fine, 1); }
            if (glow > 0.004f) { Num("g", glow, 0); if (!glowOwn) p.Add("gc:" + ColorUtility.ToHtmlStringRGB(glowColour).ToLowerInvariant()); if (pulse != "steady") p.Add("pu:" + pulse); }
            if (trail) { p.Add("t:1"); Num("tw", trailWidth, 0.5f); Num("ts", trailSecs, 1.6f); }
            if (emoji.Length > 0) { p.Add("e:" + emoji); Num("m", many, 1); if (drift != "fall") p.Add("d:" + drift); if (!shedAlways) p.Add("w:fly"); }
            Num("b", beat, 1); Num("s", swing, 1); Num("v", sound, 1); Num("r", rest, 0); if (style != "own") p.Add("st:" + style);
            return string.Join("|", p);
        }

        // ------------------------------------------------------------------ painting

        Color Ramp(float x)
        {
            int n = colours.Count; if (n == 1) return colours[0];
            float f = Mathf.Clamp01(x) * (n - 1); int i = Mathf.Min((int)f, n - 2); return Color.Lerp(colours[i], colours[i + 1], f - i);
        }
        static float Hash(int a, int b) { uint h = (uint)(a * 374761393 + b * 668265263); h = (h ^ (h >> 13)) * 1274126177u; return ((h ^ (h >> 16)) & 0xffff) / 65535f; }

        /// <summary>The colour of one spot on a wing. u: 0 at the body to 1 at the far tip. r: 0 where a feather grows to 1 at its
        /// end. feather: which feather (or fold of skin). row: which row of them (long ones first, then each row covering them).</summary>
        public Color At(float u, float r, int feather, int row)
        {
            int n = colours.Count; if (n == 0) return Color.white; var first = colours[0];
            switch (pattern)
            {
                case "fade": return Ramp(r);
                case "span": return Ramp(u);
                case "tips":
                {
                    if (n == 1) return first; var c = Color.Lerp(first, colours[1], Mathf.SmoothStep(0.45f, 0.75f, r));
                    return n > 2 ? Color.Lerp(c, colours[2], Mathf.SmoothStep(0.8f, 0.97f, r)) : c;
                }
                case "bars": { int bands = Mathf.Clamp(Mathf.RoundToInt(3 * fine), 2, 8); return colours[Mathf.Min((int)(Mathf.Clamp01(r) * bands), bands - 1) % n]; }
                case "feathers": return colours[Mathf.Abs(feather) / Mathf.Max(1, Mathf.RoundToInt(1.5f / fine)) % n];
                case "rows": return colours[Mathf.Abs(row) % n];
                case "speckle":
                {
                    if (n == 1) return first; int cell = (int)(Mathf.Clamp01(r) * Mathf.Clamp(Mathf.RoundToInt(5 * fine), 2, 12));
                    float h = Hash(feather, cell); return h < 0.34f ? colours[1 + (int)(h / 0.34f * (n - 1) * 0.999f)] : first;
                }
                default: return first;
            }
        }

        // ------------------------------------------------------------------ in words

        public static string Name(Color c)
        {
            Color.RGBToHSV(c, out float h, out float s, out float v); h *= 360;
            return v < 0.2f ? "black" : s < 0.14f ? v > 0.85f ? "white" : "grey" : h < 14 || h > 345 ? s < 0.55f && v > 0.8f ? "pink" : "red" : h < 42 ? "orange" : h < 68 ? "yellow" : h < 165 ? "green" : h < 198 ? "turquoise" : h < 255 ? "blue" : h < 290 ? "violet" : "pink";
        }
        /// <summary>For companions and for whoever reads what is about; nothing when they are as made.</summary>
        public string Words()
        {
            var w = new List<string>();
            if (size > 1.6f) w.Add("huge"); else if (size > 1.15f) w.Add("large"); else if (size < 0.6f) w.Add("tiny"); else if (size < 0.87f) w.Add("small");
            if (Painted) w.Add(string.Join(" and ", colours.Select(Name).Distinct()) + (pattern == "plain" || colours.Count == 1 ? "" : pattern == "fade" ? ", fading along each feather" : pattern == "span" ? ", fading from the body to the tips" : pattern == "tips" ? " at the tips" : pattern == "bars" ? " in bars" : pattern == "speckle" ? " speckles" : " by turns"));
            if (glow > 0.15f) w.Add(glow > 1.5f ? "glowing brightly" : "softly glowing");
            if (trail) w.Add("a ribbon of light from each tip in flight");
            if (bits.Count > 0) w.Add(emoji + " drifting off them");
            return string.Join(", ", w);
        }

        // ------------------------------------------------------------------ mine, and everyone's

        static string _mine;
        /// <summary>Mine: kept on my phone (each companion has a phone of its own).</summary>
        public static string Mine
        {
            get { var d = Phone.PhoneHub.Instance?.Data; return d != null ? d.S.settings.wings ?? "" : _mine ?? ""; }
            set { _mine = Read(value).code; var d = Phone.PhoneHub.Instance?.Data; if (d != null) { d.S.settings.wings = _mine; d.Dirty(); } }
        }
        static readonly Dictionary<string, WingLook> Known = new Dictionary<string, WingLook>();
        public static WingLook Of(string code)
        {
            code = code ?? ""; if (Known.TryGetValue(code, out var w)) return w;
            if (Known.Count > 80) Known.Clear(); return Known[code] = Read(code);
        }
    }

    /// <summary>Emoji that come off a pair of wings and drift: down like feathers, up like sparks, hanging like dust, or round
    /// and round. Drawn as the stickers on a streak are.</summary>
    public class Flurry : MonoBehaviour
    {
        struct Bit { public Vector3 at, v; public float born, life, size, spin, angle, phase; public char c; }
        const int Most = 140;
        readonly List<Bit> _bits = new List<Bit>(); Mesh _mesh; float _owed;
        readonly List<Vector3> _v = new List<Vector3>(), _n = new List<Vector3>(); readonly List<Vector2> _uv = new List<Vector2>(), _off = new List<Vector2>(); readonly List<Color> _c = new List<Color>(); readonly List<int> _t = new List<int>();
        public int Count => _bits.Count;

        public static Flurry Make()
        {
            var go = new GameObject("off the wings"); var f = go.AddComponent<Flurry>(); f._mesh = new Mesh { name = "flurry" }; f._mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = f._mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = Emoji.World;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            return f;
        }

        /// <param name="where">gives a spot on the wings</param>
        /// <param name="big">the wings' size: a small pair sheds small things</param>
        public void Tick(WingLook look, bool on, System.Func<Vector3> where, float big, Vector3 wind, float dt)
        {
            float now = Time.time;
            if (on && look.bits.Count > 0)
            {
                _owed += dt * look.many * 5f * (1f + Mathf.Min(wind.magnitude, 20f) * 0.12f);
                while (_owed >= 1f)
                {
                    _owed -= 1f; if (_bits.Count >= Most) _bits.RemoveAt(0);
                    Vector3 v = look.drift == "rise" ? Vector3.up * Random.Range(0.25f, 0.6f) : look.drift == "fall" ? Vector3.down * Random.Range(0.2f, 0.5f) : Vector3.zero;
                    _bits.Add(new Bit { at = where(), v = (v + Random.insideUnitSphere * 0.14f) * Mathf.Max(big, 0.3f) + wind * 0.08f, born = now, life = Random.Range(1.6f, 2.8f), size = 0.13f * big * Random.Range(0.6f, 1.1f), spin = Random.Range(-1.4f, 1.4f), angle = Random.Range(-0.6f, 0.6f), phase = Random.value * 6.28f, c = look.bits[Random.Range(0, look.bits.Count)] });
                }
            }
            else _owed = 0;
            _bits.RemoveAll(b => now - b.born > b.life);
            _v.Clear(); _n.Clear(); _uv.Clear(); _off.Clear(); _c.Clear(); _t.Clear(); bool swirl = look.drift == "swirl", sway = look.drift == "fall";
            foreach (var d in _bits)
            {
                float t = now - d.born, u = t / d.life, pop = t < 0.16f ? Mathf.Sin(t / 0.16f * Mathf.PI / 2) * 1.15f : 1f, h = d.size * 0.5f * pop * (1f - 0.3f * u), a = d.angle + d.spin * t, cs = Mathf.Cos(a) * h, sn = Mathf.Sin(a) * h;
                var at = d.at + d.v * t; float w = d.size * (swirl ? 2.6f : sway ? 1.1f : 0.4f), q = d.phase + t * (swirl ? 4.2f : 2.1f);
                at += new Vector3(Mathf.Sin(q) * w, swirl ? 0 : Mathf.Sin(q * 0.7f) * w * 0.3f, Mathf.Cos(q) * w * (swirl ? 1f : 0.5f)) * Mathf.Min(1f, t * 2f);
                var c = new Color(1, 1, 1, 1f - Mathf.SmoothStep(0.6f, 1f, u)); var r = Emoji.Uv(d.c); int b = _v.Count;
                for (int k = 0; k < 4; k++) { _v.Add(at); _n.Add(Vector3.up); _c.Add(c); }
                _off.Add(new Vector2(-cs + sn, -sn - cs)); _off.Add(new Vector2(-cs - sn, -sn + cs)); _off.Add(new Vector2(cs - sn, sn + cs)); _off.Add(new Vector2(cs + sn, sn - cs));
                _uv.Add(new Vector2(r.xMin, r.yMin)); _uv.Add(new Vector2(r.xMin, r.yMax)); _uv.Add(new Vector2(r.xMax, r.yMax)); _uv.Add(new Vector2(r.xMax, r.yMin));
                _t.Add(b); _t.Add(b + 1); _t.Add(b + 2); _t.Add(b); _t.Add(b + 2); _t.Add(b + 3);
            }
            _mesh.Clear(); if (_v.Count == 0) return;
            _mesh.SetVertices(_v); _mesh.SetNormals(_n); _mesh.SetUVs(0, _uv); _mesh.SetUVs(1, _off); _mesh.SetColors(_c); _mesh.SetTriangles(_t, 0, true); var bb = _mesh.bounds; bb.Expand(3f); _mesh.bounds = bb;
        }
    }
}
