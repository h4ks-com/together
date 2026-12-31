using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Together.Town
{
    /// <summary>
    /// The letters shop signs are made of: shapes with a thickness, cut out of whatever a sign writer of the time had (gilded wood, enamel, plastic,
    /// sheet brass, a glowing tube), in ten hands. Art/town/letters/letters.py makes them out of real type; a capital is one high here.
    /// </summary>
    public static class Letters
    {
        sealed class Glyph { public float wide; public Vector2[] v, n; public ushort[] t, loops; }
        /// <summary>One way of writing.</summary>
        public sealed class Hand
        {
            internal string name;
            readonly Dictionary<char, Glyph> _g = new Dictionary<char, Glyph>(); readonly Dictionary<int, float> _near = new Dictionary<int, float>();
            internal void Read(BinaryReader r)
            {
                int n = r.ReadUInt16(), k = r.ReadUInt16(); for (int i = 0; i < n; i++)
                {
                    char c = (char)r.ReadUInt16(); var g = new Glyph { wide = r.ReadInt16() / 1000f }; int nv = r.ReadUInt16(), nt = r.ReadUInt16(), nl = r.ReadByte(); g.v = new Vector2[nv]; g.n = new Vector2[nv]; for (int j = 0; j < nv; j++) g.v[j] = new Vector2(r.ReadInt16() / 1000f, r.ReadInt16() / 1000f);
                    g.t = new ushort[nt * 3]; for (int j = 0; j < g.t.Length; j++) g.t[j] = r.ReadUInt16(); g.loops = new ushort[nl]; int at = 0; for (int j = 0; j < nl; j++) { int l = g.loops[j] = r.ReadUInt16(); for (int q = 0; q < l; q++) { Vector2 a = g.v[at + (q + l - 1) % l], b = g.v[at + q], d = g.v[at + (q + 1) % l]; Vector2 e = (b - a).normalized, f = (d - b).normalized, o = new Vector2(e.y + f.y, -e.x - f.x); float m = o.magnitude; o = m > 0.2f ? o / m : new Vector2(e.y, -e.x); g.n[at + q] = o / Mathf.Max(0.5f, Mathf.Abs(o.x * e.y - o.y * e.x)); } at += l; }
                    _g[c] = g;
                }
                for (int i = 0; i < k; i++) { int a = r.ReadUInt16(), b = r.ReadUInt16(); _near[a << 16 | b] = r.ReadInt16() / 1000f; }
            }
            Glyph Of(char c) => _g.TryGetValue(c, out var g) || _g.TryGetValue(c == '\u2019' ? '\'' : char.ToUpperInvariant(c), out g) ? g : null;
            /// <summary>Goes along a text, letter by letter: which one, and where it begins, in heights of a capital.</summary>
            IEnumerable<(Glyph g, float x)> Along(string s, float track)
            {
                float x = 0; char was = '\0'; foreach (char c in s) { var g = Of(c); if (g == null) continue; if (was != 0) { x += track; if (_near.TryGetValue(was << 16 | c, out float q)) x += q; } yield return (g, x); x += g.wide; was = c; }
            }
            /// <summary>How wide a text is, in heights of a capital.</summary>
            public float Wide(string s, float track = 0) { float w = 0; foreach (var (g, x) in Along(s, track)) w = x + g.wide; return w; }
            /// <summary>How high its capitals can be when a text has to fit.</summary>
            public float Fit(string s, float most, float wide, float track = 0) { float w = Wide(s, track); return w <= 0 ? most : Mathf.Min(most, wide / w); }

            /// <summary>Sets a text with its middle (end -1: its left end, 1: its right) at x and its foot at y, h high: faces at z1 out of `face`, and unless it is flat its edges back to z0 out of `edge`.
            /// grow: every letter that much fatter all round (a glow behind it, a border round it).</summary>
            public void Set(Mason m, string s, float x, float y, float h, float z0, float z1, in Stuff face, in Stuff edge, float track = 0, float grow = 0, int end = 0)
            {
                if (m.dry) return; float w = Wide(s, track) * h, from = x - (end == 0 ? w / 2 : end < 0 ? 0 : w), fat = grow / h; bool deep = z1 - z0 > 0.0015f;
                foreach (var (g, at) in Along(s, track))
                {
                    if (g.v.Length == 0) continue; float gx = from + at * h; Vector3 P(int i, float z) { var q = g.v[i] + g.n[i] * fat; return new Vector3(gx + q.x * h, y + q.y * h, z); }
                    int first = -1; for (int i = 0; i < g.v.Length; i++) { var p = P(i, z1); int id = m.V(p, Vector3.forward, p.x, p.y, face); if (first < 0) first = id; } for (int i = 0; i < g.t.Length; i += 3) m.T(first + g.t[i], first + g.t[i + 2], first + g.t[i + 1]);
                    if (!deep) continue; int o = 0; foreach (int l in g.loops) { for (int i = 0; i < l; i++) { int a = o + i, b = o + (i + 1) % l; var d = (g.v[b] - g.v[a]).normalized; m.Quad(P(a, z0), P(a, z1), P(b, z1), P(b, z0), new Vector3(d.y, -d.x, 0), edge); } o += l; }
                }
            }
            /// <summary>The same text as glass tubes bent round its outlines.</summary>
            public void Tubes(Mason m, string s, float x, float y, float h, float z, float r, int seg, in Stuff glass, float track = 0, float grow = 0)
            {
                if (m.dry) return; float w = Wide(s, track) * h, from = x - w / 2, fat = grow / h; foreach (var (g, at) in Along(s, track)) { int o = 0; foreach (int l in g.loops) { var p = new List<Vector3>(); float last = -1; for (int i = 0; i <= l; i++) { int a = o + i % l; var q = g.v[a] + g.n[a] * fat; var v = new Vector3(from + (at + q.x) * h, y + q.y * h, z); if (p.Count > 0 && i < l) { last = (v - p[p.Count - 1]).magnitude; if (last < r * 1.2f) continue; } p.Add(v); } o += l; if (p.Count > 3) m.Bar(p, r, seg, glass, false); } }
            }
        }

        static Dictionary<string, Hand> _hands;
        /// <summary>Reads them, on the game's own thread, before any house is thought out on another.</summary>
        public static void Ready()
        {
            if (_hands != null) return; var all = new Dictionary<string, Hand>(); var a = Resources.Load<TextAsset>("World/letters"); if (a == null) { Debug.LogWarning("[Town] the sign writers' letters are missing (Art/town/letters/letters.py)"); _hands = all; return; }
            try { using (var r = new BinaryReader(new MemoryStream(a.bytes))) { r.ReadBytes(4); int n = r.ReadByte(); for (int i = 0; i < n; i++) { var h = new Hand { name = System.Text.Encoding.ASCII.GetString(r.ReadBytes(r.ReadByte())) }; h.Read(r); all[h.name] = h; } } } catch (Exception e) { Debug.LogWarning("[Town] letters: " + e.Message); }
            _hands = all;
        }
        /// <summary>A hand by its name; any other rather than none; null when there are no letters at all.</summary>
        public static Hand Of(string name) { var h = _hands; if (h == null || h.Count == 0) return null; if (name != null && h.TryGetValue(name, out var got)) return got; return h.TryGetValue("poppins", out got) ? got : null; }
        public static int Count => _hands?.Count ?? 0;
    }
}
