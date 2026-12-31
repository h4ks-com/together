using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Together.Fireworks
{
    // Words and numbers in fire, in a plain rounded hand of its own: every letter is a few strokes, dotted evenly.
    public static partial class Kinds
    {
        /// <summary>The letters: width, then strokes. L: from point to point; C: a part of an oval (middle, half width, half height, from and to in degrees), drawn on from the stroke before it when that is an L or C
        /// with a + ahead; S: a smooth line through points; O: a whole oval; P: a dot. A letter is 1 high.</summary>
        static readonly Dictionary<char, string> Letters = new Dictionary<char, string>
        {
            ['A'] = ".76|L 0 0 .38 1 .76 0|L .14 .36 .62 .36", ['B'] = ".62|L .34 1 0 1 0 0 .34 0|L 0 .53 .34 .53|C .34 .765 .235 .235 90 -90|C .34 .265 .28 .265 90 -90", ['C'] = ".74|C .42 .5 .42 .5 48 312", ['D'] = ".7|L .26 1 0 1 0 0 .26 0|C .26 .5 .44 .5 90 -90",
            ['E'] = ".56|L .56 1 0 1 0 0 .56 0|L 0 .52 .46 .52", ['F'] = ".54|L .54 1 0 1 0 0|L 0 .52 .44 .52", ['G'] = ".82|C .42 .5 .42 .5 48 336|L .81 .3 .81 .47 .5 .47", ['H'] = ".68|L 0 0 0 1|L .68 0 .68 1|L 0 .52 .68 .52", ['I'] = ".04|L .02 0 .02 1", ['J'] = ".48|L .48 1 .48 .25|C .24 .25 .24 .25 0 -170",
            ['K'] = ".64|L 0 0 0 1|L .6 1 0 .4|L .2 .6 .64 0", ['L'] = ".52|L 0 1 0 0 .52 0", ['M'] = ".86|L 0 0 0 1 .43 .36 .86 1 .86 0", ['N'] = ".7|L 0 0 0 1 .7 0 .7 1", ['O'] = ".86|O .43 .5 .43 .5", ['P'] = ".6|L 0 0 0 1 .33 1|C .33 .735 .27 .265 90 -90|L .33 .47 0 .47", ['Q'] = ".88|O .43 .5 .43 .5|L .54 .26 .86 -.07",
            ['R'] = ".64|L 0 0 0 1 .33 1|C .33 .735 .27 .265 90 -90|L .33 .47 0 .47|L .3 .47 .64 0", ['S'] = ".62|C .31 .755 .27 .245 38 270|C .31 .255 .31 .255 90 -142", ['T'] = ".7|L 0 1 .7 1|L .35 1 .35 0", ['U'] = ".68|L 0 1 0 .33|C .34 .33 .34 .33 180 360|L .68 .33 .68 1", ['V'] = ".74|L 0 1 .37 0 .74 1", ['W'] = "1.04|L 0 1 .26 0 .52 .74 .78 0 1.04 1", ['X'] = ".68|L 0 0 .68 1|L 0 1 .68 0", ['Y'] = ".72|L 0 1 .36 .47 .72 1|L .36 .47 .36 0", ['Z'] = ".64|L 0 1 .64 1 0 0 .64 0",
            ['0'] = ".68|O .34 .5 .34 .5", ['1'] = ".46|L .02 .78 .24 1 .24 0|L .02 0 .46 0", ['2'] = ".62|C .31 .7 .3 .3 168 -36|L .55 .52 0 0 .62 0", ['3'] = ".6|C .29 .76 .26 .24 152 -90|C .29 .26 .31 .26 90 -152", ['4'] = ".66|L .48 0 .48 1 0 .3 .66 .3", ['5'] = ".6|L .55 1 .1 1 .06 .56|C .29 .33 .31 .33 138 -146", ['6'] = ".64|O .32 .31 .32 .31|S .5 1 .26 .84 .07 .58 0 .31", ['7'] = ".6|L 0 1 .6 1 .2 0", ['8'] = ".62|O .31 .765 .25 .235|O .31 .265 .31 .265", ['9'] = ".64|O .32 .69 .32 .31|S .64 .69 .57 .42 .38 .16 .14 0",
            ['.'] = ".08|P .04 .02", [','] = ".1|S .07 .05 .06 -.05 0 -.16", ['!'] = ".08|L .04 1 .04 .3|P .04 .02", ['?'] = ".56|C .28 .73 .27 .27 165 -70|S .37 .477 .29 .39 .27 .28|P .27 .02", ['-'] = ".4|L 0 .48 .4 .48", ['+'] = ".52|L 0 .48 .52 .48|L .26 .74 .26 .22", ['\''] = ".06|L .03 1 .03 .76", ['"'] = ".22|L .03 1 .03 .76|L .19 1 .19 .76", [':'] = ".08|P .04 .66|P .04 .12", [';'] = ".1|P .06 .66|S .07 .12 .06 .02 0 -.1",
            ['&'] = ".74|S .74 0 .22 .6 .15 .82 .32 1 .48 .82 .34 .58 .06 .36 .03 .13 .25 0 .5 .12 .7 .42", ['/'] = ".46|L 0 0 .46 1", ['('] = ".24|S .24 1.05 .05 .78 0 .5 .05 .22 .24 -.05", [')'] = ".24|S 0 1.05 .19 .78 .24 .5 .19 .22 0 -.05", ['='] = ".44|L 0 .62 .44 .62|L 0 .36 .44 .36", ['#'] = ".68|L .16 .05 .3 .95|L .4 .05 .54 .95|L .03 .33 .64 .33|L .06 .67 .67 .67", ['*'] = ".4|L .2 .98 .2 .54|L .01 .87 .39 .65|L .39 .87 .01 .65", ['%'] = ".76|O .16 .8 .15 .19|O .6 .2 .15 .19|L .12 0 .64 1", ['$'] = ".62|C .31 .72 .26 .22 38 270|C .31 .26 .29 .24 90 -142|L .31 1.08 .31 -.08", ['¢'] = ".56|C .32 .45 .3 .33 48 312|L .32 .95 .32 -.05", ['@'] = ".96|C .48 .45 .48 .5 -50 285|O .46 .45 .2 .22|S .68 .66 .66 .36 .76 .24 .9 .3 .94 .5", ['_'] = ".5|L 0 0 .5 0",
        };

        /// <summary>One line of writing, its left end at 0; how long it is.</summary>
        static float Line(Pen p, string text, float x0, float y0, float high, Func<float, Color> paint)
        {
            float x = 0; foreach (char ch in text)
            {
                if (ch == ' ') { x += 0.44f; continue; } int from = p.dots.Count; float w;
                if (ch == '\u2665' || ch == '\u2661') { p.Curve(t => { var h = Heart(t, 0.47f); return V(h.x + 0.47f, h.y + 0.5f) * high; }, true); w = 0.94f; }
                else if (ch == '\u2605' || ch == '\u2606') { var v = new Vector3[10]; for (int i = 0; i < 10; i++) { float a = Mathf.PI / 2 + i * Mathf.PI / 5, q = i % 2 == 0 ? 0.52f : 0.22f; v[i] = V(0.5f + Mathf.Cos(a) * q, 0.48f + Mathf.Sin(a) * q) * high; } p.Path(true, v); w = 1f; }
                else
                {
                    if (!Letters.TryGetValue(ch, out var g)) continue; var parts = g.Split('|'); w = Num(parts[0]);
                    for (int i = 1; i < parts.Length; i++)
                    {
                        var n = parts[i].Substring(2).Split(' '); float N(int k) => Num(n[k]); Vector3[] Points() { var v = new Vector3[n.Length / 2]; for (int k = 0; k < v.Length; k++) v[k] = V(N(k * 2), N(k * 2 + 1)) * high; return v; }
                        switch (parts[i][0])
                        {
                            case 'L': p.Path(false, Points()); break;
                            case 'S': p.Path(false, Pen.Smooth(false, 10, Points())); break;
                            case 'O': { float cx = N(0), cy = N(1), rx = N(2), ry = N(3); p.Curve(t => V(cx + Mathf.Sin(t * Tau) * rx, cy + Mathf.Cos(t * Tau) * ry) * high, true); break; }
                            case 'C': { float cx = N(0), cy = N(1), rx = N(2), ry = N(3), a = N(4) * Mathf.Deg2Rad, b = N(5) * Mathf.Deg2Rad; p.Curve(t => V(cx + Mathf.Cos(a + (b - a) * t) * rx, cy + Mathf.Sin(a + (b - a) * t) * ry) * high); break; }
                            case 'P': { float cx = N(0), cy = N(1); p.Path(true, V(cx - 0.035f, cy - 0.02f) * high, V(cx + 0.035f, cy - 0.02f) * high, V(cx, cy + 0.045f) * high); break; }
                        }
                    }
                }
                // (where two strokes meet there would be two dots in one place: one goes)
                for (int i = p.dots.Count - 1; i > from; i--) for (int j = from; j < i; j++) if ((p.dots[i].p - p.dots[j].p).sqrMagnitude < p.step * p.step * 0.2f) { p.dots.RemoveAt(i); break; }
                float at = x; p.Move(from, q => V(q.x + x0 + at * high, q.y + y0)); for (int i = from; i < p.dots.Count; i++) { var d = p.dots[i]; d.c = paint(d.p.x); p.dots[i] = d; } x += w + 0.24f;
            }
            return Mathf.Max(0, x - 0.24f) * high;
        }
        static float Num(string s) => float.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);
        static float Wide(string text) { float x = 0; foreach (char ch in text) x += ch == ' ' ? 0.44f : ch == '\u2665' || ch == '\u2661' ? 1.18f : ch == '\u2605' || ch == '\u2606' ? 1.24f : Letters.TryGetValue(ch, out var g) ? Num(g.Substring(0, g.IndexOf('|'))) + 0.24f : 0; return Mathf.Max(0.05f, x - 0.24f); }

        /// <summary>What can be written of a text: capitals, without the marks over them, in lines (at a line's end, a "|", or where it gets long).</summary>
        static List<string> Lines(string text, int most = 16)
        {
            var b = new StringBuilder(); foreach (char c in (text ?? "").Replace('\u2019', '\'').Replace('\u2018', '\'').Replace('\u201C', '"').Replace('\u201D', '"').Replace('\u2013', '-').Replace('\u2014', '-').Replace("\u00DF", "SS").Normalize(NormalizationForm.FormD)) { if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue; char u = char.ToUpperInvariant(c); if (u == '\n' || u == '|') b.Append('\n'); else if (char.IsWhiteSpace(u)) b.Append(' '); else if (Letters.ContainsKey(u) || u == '\u2665' || u == '\u2661' || u == '\u2605' || u == '\u2606') b.Append(u); if (b.Length >= 90) break; }
            var o = new List<string>(); foreach (var part in b.ToString().Split('\n')) { var line = ""; foreach (var word in part.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)) { if (line.Length > 0 && line.Length + 1 + word.Length > most) { o.Add(line); line = ""; } line += (line.Length > 0 ? " " : "") + word; } if (line.Length > 0) o.Add(line); } if (o.Count > 5) o.RemoveRange(5, o.Count - 5); return o;
        }

        /// <summary>The lines one under the other about the middle, as wide as "wide" at most and no letter higher than "high".</summary>
        static Pen Write(List<string> lines, float wide, float high, float dense, Color a, Color to)
        {
            float w = lines.Max(l => Wide(l)), h = Mathf.Min(high, Mathf.Min(wide / w, wide * 0.72f / (lines.Count * 1.45f))); var p = new Pen(h * dense, a); int count = 0; foreach (var l in lines) foreach (char c in l) if (c != ' ') count++; if (count > 60) p.step *= count / 60f;
            for (int i = 0; i < lines.Count; i++) { float lw = Wide(lines[i]) * h; Line(p, lines[i], -lw / 2, ((lines.Count - 1) / 2f - i) * 1.45f * h - h / 2, h, x => Mix(a, to, Mathf.Clamp01(0.5f + x / Mathf.Max(1f, w * h)))); } return p;
        }

        /// <summary>Climbs, and is written across the sky stroke after stroke, by a small light that runs ahead; hangs there, and then comes down as fine rain.</summary>
        static void Written(Shot s, List<string> lines, float wide, float high)
        {
            if (lines.Count == 0) return; var p = Write(lines, wide * s.size, high * s.size, 0.062f, s.A, s.B); if (p.dots.Count == 0) return; s.Climb(s.top); float hold = Mathf.Clamp(s.item.hold, 1f, 30f), all = Mathf.Max(0.01f, p.dots[p.dots.Count - 1].when), takes = Mathf.Clamp(p.dots.Count / 260f, 1.2f, 3.2f), z = Mathf.Clamp(p.step * 0.62f, 0.42f, 1.15f);
            var b = s.Add(s.top, s.rise - 0.2f); b.faces = true; b.open = 0.8f; b.light = 0.7f; b.glow = Soft(Mix(s.A, s.B, 0.5f)); b.hang = 1.2f + hold; b.keep = (1.2f + hold) / (3.9f + hold); b.joints = 4;
            foreach (var d in p.dots) { float t = d.when / all * takes, back = s.Any(0.6f, 1.8f), left = takes - t; b.stars.Add(new Star { from = d.p + V(back, back * 0.7f), way = V(-back, -back * 0.7f) * 3f, drag = 3f, fall = 0.2f, delay = t, life = 1.2f + hold + left + s.Any(2.2f, 3.2f), size = z, tail = 0.5f, a = d.c, b = Mix(d.c, s.C, 0.45f) }); }
            // (a thin dust of the third color along the writing, that sinks while the words stand)
            for (int i = 0; i < 150; i++) { var d = p.dots[(i * 37) % p.dots.Count]; b.stars.Add(new Star { from = d.p, way = s.Way() * 2.5f, drag = 1.2f, delay = d.when / all * takes + 0.2f, life = s.Any(2.6f, 4.2f), size = z * 0.5f, a = s.C * 0.7f, b = s.C * 0.4f, glide = Vector3.down * s.Any(3f, 9f), glideFor = 4f }); }
            s.Sound("chime", s.rise, s.top, 0.55f); if (takes > 2f) s.Sound("chime", s.rise + 1.5f, s.top, 0.4f, 1.12f);
        }

        /// <summary>Seconds from the lighting of a countdown to its nought (a show that is set to midnight counts on this).</summary>
        public const float ToZero = 12.4f;

        /// <summary>Ten to nought, a second each. The stars of one number glide on into the next: as the old one fades the new one comes up, by the same measure, so that there is as much light all the while.</summary>
        static void Countdown(Shot s)
        {
            const int n = 330; const float pass = 0.7f, glide = 0.68f; float high = 46f * s.size; s.Climb(s.top, 0, s.C, 1.4f); var was = new Vector3[0]; Color old = s.A;
            for (int k = 0; k <= 10; k++)
            {
                string t = (10 - k).ToString(CultureInfo.InvariantCulture); float w = Wide(t); var p = new Pen(high * 0.03f, s.A); Line(p, t, -w * high / 2, -high / 2, high, _ => s.A); p.step *= p.dots.Count / (float)n * 1.02f; p.dots.Clear(); Line(p, t, -w * high / 2, -high / 2, high, _ => s.A);
                var now = new Vector3[n]; for (int i = 0; i < n; i++) now[i] = p.dots[(int)((long)i * p.dots.Count / n)].p; var c = k < 5 ? Mix(s.A, s.B, k / 5f) : Mix(s.B, s.C, (k - 5) / 5f); bool last = k == 10; float start = s.rise + k - 0.55f, thin = Mathf.Clamp(p.step * n / (high * 3f), 0.55f, 1f); int[] from = null;
                c = Mix(Color.black, c, thin); if (k > 0) from = Stay(was, now, high); var b = s.Add(s.top, start); b.faces = true; b.open = pass; b.light = 0.5f; b.glow = Soft(c); float life = last ? 5f : 1f + pass; b.keep = last ? 0.25f : 1f / life; b.hang = last ? 1.6f : 9f; b.joints = 6; b.drawn = 0.16f; b.bright = 0.7f;
                for (int i = 0; i < n; i++)
                {
                    var to = now[i]; var q = new Star { drag = 1f, life = life, size = 0.95f * s.size, a = k > 0 ? Mix(old, c, 0.6f) : c, b = c };
                    if (k == 0) { q.from = to * 0.55f; q.way = to * 0.45f * 6f; q.drag = 6f; } else { q.from = was[from[i]]; q.glide = to - q.from; q.glideFor = glide; }
                    if (last) { q.life = s.Any(3.8f, 5f); q.tail = 0; q.b = s.C; } b.stars.Add(q);
                }
                // (as nought goes, a wide ring runs out from it)
                if (last) { var g = s.Add(s.top, start + 1.1f); g.faces = true; g.light = 0.35f; g.open = 1f; g.joints = 7; g.glow = Soft(s.C); for (int i = 0; i < 130; i++) { float a = i * Tau / 130; g.stars.Add(new Star { from = V(Mathf.Sin(a) * 0.34f, Mathf.Cos(a) * 0.5f) * high, way = V(Mathf.Sin(a), Mathf.Cos(a)) * 62f * s.size, drag = 1.6f, fall = 0.35f, life = s.Any(3.6f, 4.8f), size = 0.8f * s.size, tail = 0.9f, a = s.C, b = s.A }); } }
                was = now; old = c; s.Sound("chime", s.rise + k, s.top, last ? 0.8f : 0.4f, last ? 0.67f : k % 2 == 0 ? 1f : 0.89f);
            }
            // a ring about the numbers, one even line that empties smoothly as a clock runs down (it turns so slowly that nobody sees it: its stars are drawn out that way, each into the next)
            var ring = s.Add(s.top, s.rise - 0.4f); ring.faces = true; ring.light = 0.12f; ring.glow = Soft(s.B); ring.open = 1.4f; ring.keep = 0.6f; ring.spin = new Vector3(0, 0, -0.05f); ring.drawn = 0.9f; for (int i = 0; i < 160; i++) { float f = i / 160f, a = f * Tau, life = 1.8f + 10f * f; ring.stars.Add(new Star { from = V(Mathf.Sin(a), Mathf.Cos(a)) * 39f * s.size, life = life, size = 0.75f * s.size, a = Mix(s.B, s.C, f), b = Mix(s.B, s.C, f) }); }
        }
        /// <summary>From which star of the old number each of the new one comes: where both have a stroke in the same place its stars stay, so that place keeps its light; the others go to what is left, neighbors with neighbors.</summary>
        static int[] Stay(Vector3[] was, Vector3[] now, float high)
        {
            int n = now.Length; var to = new int[n]; var used = new bool[n]; var left = new List<int>(); float near = high * 0.035f; for (int i = 0; i < n; i++) { int best = -1; float d = near * near; for (int j = 0; j < n; j++) { if (used[j]) continue; float e = (was[j] - now[i]).sqrMagnitude; if (e < d) { d = e; best = j; } } if (best >= 0) { used[best] = true; to[i] = best; } else left.Add(i); }
            var free = new List<int>(); for (int j = 0; j < n; j++) if (!used[j]) free.Add(j); if (left.Count == 0) return to; var p = Pairs(Flat(free.Select(j => was[j]).ToArray(), high), Flat(left.Select(i => now[i]).ToArray(), high)); for (int i = 0; i < left.Count; i++) to[left[i]] = free[p[i]]; return to;
        }
        static Stars Flat(Vector3[] v, float high) { var at = new Vector2[v.Length]; for (int i = 0; i < at.Length; i++) at[i] = new Vector2(v[i].x / high, v[i].y / high); return new Stars { at = at }; }

        static void AddWords(List<Kind> to)
        {
            const string G = "Words";
            Make(to, G, "words", "Words", "Whatever you like, written across the sky.", "#FFDF8A", "#FF8FC0", "#FFF0D0", 8f, s => { var l = Lines(string.IsNullOrWhiteSpace(s.item.words) ? "HELLO" : s.item.words); Written(s, l, 150f, 30f); }, 165f).words = true;
            Make(to, G, "newyear", "Happy New Year", "The three words, and under them the year or a name if you give one.", "#FFD977", "#FF9A5C", "#FFF3D6", 8f, s => { var l = new List<string> { "HAPPY", "NEW YEAR" }; if (!string.IsNullOrWhiteSpace(s.item.words)) l.AddRange(Lines(s.item.words).Take(2)); Written(s, l, 140f, 27f); }, 170f).words = true;
            Make(to, G, "countdown", "Countdown", "Ten, nine, eight... each number flows into the next, down to nought.", "#8FC8FF", "#C79CFF", "#FFD98A", 16f, Countdown, 165f);
            Stand(to, G, "flyingwords", "Flying words", "Your words as a long train of letters that flies past from right to left.", "#8AE8FF", "#FFB3E0", "#FFE9B0", 50f, s =>
            {
                var l = string.Join(" ", Lines(string.IsNullOrWhiteSpace(s.item.words) ? "HAPPY NEW YEAR" : s.item.words, 90)); if (l.Length > 40) l = l.Substring(0, 40); if (l.Trim().Length == 0) return; const float high = 20f; const int one = 22; var rows = l.Length > one ? Lines(l, one).Take(2).ToList() : new List<string> { l }; float w = rows.Max(r => Wide(r)) * high, tall = rows.Count == 1 ? high : high * 2.4f; var p = new Pen(high * 0.048f, s.A); for (int r = 0; r < rows.Count; r++) Line(p, rows[r], (w - Wide(rows[r]) * high) / 2, rows.Count == 1 ? -high / 2 : r == 0 ? high * 0.2f : -high * 1.2f, high, x => Mix(s.A, s.B, x / Mathf.Max(1f, w))); int n = p.dots.Count; for (int i = 0; i < n; i++) { var d = p.dots[i]; d.size = 0.74f; d.c *= 0.6f; p.dots[i] = d; }
                foreach (int m in new[] { -1, 1 }) p.With(s.C * 0.8f, 0.5f, 1.3f).Curve(t => V(-6f + (w + 12f) * t, m * (tall / 2 + high * 0.28f + 0.9f * Mathf.Sin(t * w * 0.16f)))); for (int i = 0; i < 24; i++) p.With(s.C, 0.7f).Put(V(-9f, 0) + s.Even(i, 24) * 1.8f);
                var road = Way(s, 100, 78, 64, -Mathf.PI * 0.22f, 0.5f, f => Vector3.up * 6f * Mathf.Sin(f * Tau * 1.5f)); var back = Quaternion.Inverse(Facing(s)); for (int i = 0; i < road.Length; i++) road[i] = back * road[i]; float speed = (Length(road) / s.size + w + 22f) / (49f + Mathf.Clamp(s.item.hold, 1f, 30f)); var b = Beast(s, p, road, speed, 0.5f, Vector3.zero, 0f, 2f, 2f); b.faces = true; b.glow = Soft(s.A); Shed(s, b, 160, -8, 1.5f, s.C, s.A * 0.5f, 0.42f, 3.4f, 0.06f); s.bursts[s.bursts.Count - 1].faces = true;      // (turned to whoever looks: read from behind it would be back to front)
                s.Sound("chime", 1.5f, b.at + b.On(0.1f), 0.45f); s.Sound("wind", 2f, b.at + b.On(0.2f), 0.3f); s.Sound("wind", 14f, b.at + b.On(0.6f), 0.3f); s.Sound("chime", 18f, b.at + b.On(0.6f), 0.35f, 1.12f);
            }).words = true;
        }
    }
}
