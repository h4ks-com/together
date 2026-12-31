using System;
using System.Collections.Generic;
using UnityEngine;

namespace Together.Town
{
    /// <summary>What a village's later years put on and into its houses besides paint (ShoreHouse.Era.cs): dormer windows standing up out of
    /// a tiled slope, boards at the corners and between the floors, a cupola on a barn, and the fireplaces of each time.</summary>
    public partial class ShoreHouse
    {
        // ------------------------------------------------------------------ dormers

        /// <summary>Where a dormer stands in the front slope: from x0 to x1, and how far up the slope (0 its eave, 1 the ridge) the tiles begin again over it.</summary>
        readonly List<(float x0, float x1, float from)> _gaps = new List<(float, float, float)>();
        /// <summary>Where the ceiling under the roof has its folds: at these places along the ridge, and at these across it.</summary>
        readonly List<float> _foldX = new List<float>(), _foldY = new List<float>();
        /// <summary>How high over the eaves the ceiling in a dormer is: one stands up in it, and looks out of its window.</summary>
        const float DormCeil = 2.02f;
        Hole Eye(float x) => Win(0, x, H + (age == Age.Now ? 0.42f : 0.66f), age switch { Age.Seventies => 1.5f, Age.Now => 1.2f, Age.Nineties => 1.0f, _ => 0.95f }, age switch { Age.Seventies => 1.05f, Age.Now => 1.35f, _ => 1.10f }, 1);
        /// <summary>The windows in the roof of a low house: one, or two where it is long enough; away: the end they keep off (its chimney's).</summary>
        List<Hole> Eyes(float away) { var l = new List<Hole>(); if (L > 7.4f) { l.Add(Eye(-0.235f * L)); l.Add(Eye(0.235f * L)); } else l.Add(Eye(away)); return l; }
        /// <summary>How far back in the plan (y, from the ridge at 0 to the wall at -hy) the front slope's tiles have come up to a height.</summary>
        float Reaches(float z) => -hy * (1 - Mathf.Clamp01((z - H - 0.10f) / rise));

        /// <summary>A roof of tiles, its ridge along x, with a dormer over each of these windows (in the seventies one long one over them all). Gives how high the gable walls go.</summary>
        Func<float, float, float> Dormered(List<Hole> eyes, float gab)
        {
            float zc = H + Mathf.Min(DormCeil, rise - 0.95f), zt = zc + 0.12f; const float eave = 0.36f, t = 0.13f, fold = 0.12f; var at = new List<(float a, float c)>();
            if (age == Age.Seventies && eyes.Count > 0) { float a = 99, c = -99; foreach (var e in eyes) { a = Mathf.Min(a, e.x0 - 0.42f); c = Mathf.Max(c, e.x1 + 0.42f); } at.Add((Mathf.Max(a, -hx + 0.3f), Mathf.Min(c, hx - 0.3f))); }
            else foreach (var e in eyes) { float g = e.W / 2 + (age == Age.Now ? 0.20f : 0.32f); at.Add((e.Cx - g, e.Cx + g)); }
            foreach (var (a, c) in at) { _gaps.Add((a, c, 1 + Reaches(zt) / (hy + eave))); _foldX.AddRange(new[] { a + t - fold, a + t, c - t, c - t + fold }); } if (at.Count > 0) _foldY.Add(-hy * (1 - (zc + 0.19f - H) / rise));
            float H0 = H, r0 = rise, h0 = hy; beneath = under = (x, y) => { float z = H0 + r0 * (1 - Mathf.Abs(y) / h0) - 0.19f; if (y < 0) foreach (var (a, c) in at) { float e = Mathf.Min(x - a - t, c - t - x); if (e > -fold) z = Mathf.Max(z, zc + Mathf.Min(0, e) * (2.4f / fold)); } return z; };
            Home(); Tiled(0, L, W, H, rise, eave, gab, TileOf, 0.12f, 0.10f, _gaps); foreach (var (a, c) in at) OneDormer(a, c, zt, eyes); Home(); return (x, y) => H0 + r0 * (1 - Mathf.Abs(y) / h0) + 0.03f;
        }
        void OneDormer(float a, float c, float zt, List<Hole> eyes)
        {
            var wall = age switch { Age.Fifties => Wall.skin == Stuff.Siding ? Wall : S("F7F3E8", Stuff.Siding), Age.Seventies => Cedar, Age.Nineties => (b.seed & 6) != 0 && Plastered ? Wall : Vinyl, Age.Now => HomeLights.City(b) ? (b.seed & 3) switch { 0 => Smoked, 1 => Larch, 2 => Plastered ? Wall : Cedar, _ => S("7E958C", Stuff.Boards) } : (b.seed & 1) == 0 ? Smoked : Coal, _ => Wall }; var tile = TileOf; bool pitched = age is Age.Fifties or Age.Nineties or Age.Old || HomeLights.City(b) && (b.seed & 12) != 0;      // (three in four of the city's have a little roof of their own, not a box's lid)
            float cx = (a + c) / 2, g = (c - a) / 2, up = pitched ? age == Age.Fifties ? 0.44f : 0.52f : 0, from = age == Age.Now ? H - 0.25f : H, proud = age == Age.Now ? 0.006f : 0;
            // its front, flush with the wall under it
            Side(0); var holes = new List<Hole>(); foreach (var e in eyes) if (e.Cx > a && e.Cx < c) holes.Add(e); var edge = new List<(float, float, float)> { (from, a, c), (zt, a, c) }; if (pitched) edge.Add((zt + up, cx, cx)); m.swap = LevelBoards(wall); m.Wall(edge, proud, det > 1 || hollow ? holes : null, wall); m.swap = false;
            if (age == Age.Now && det > 0) { foreach (float x in new[] { a - 0.09f, c }) m.Box(x, x + 0.09f, from - 0.08f, zt, 0, 0.12f, Coal, det == 3 ? 0.006f : 0); m.Box(a, c, from - 0.08f, from, 0, 0.12f, Coal, det == 3 ? 0.006f : 0, Mason.Up | Mason.Dn); }
            // its cheeks, and the eave beside it cut off square
            Home(); float Y = hy + 0.36f, ze = H - 0.36f * rise / hy + 0.10f; foreach (int s in new[] { -1, 1 })
            {
                float x = s < 0 ? a : c, yb = Reaches(zt) + 0.10f; m.swap = LevelBoards(wall); m.Tri(P(x, -hy, H - 0.06f), P(x, -hy, zt), P(x, yb, zt), new Vector3(s, 0, 0), wall, 0.92f); m.swap = false;
                if (det > 0) { float xe = x + s * 0.003f; m.Quad(P(xe, -Y, ze), P(xe, -hy, H + 0.10f), P(xe, -hy, H + 0.005f), P(xe, -Y, ze - 0.095f), new Vector3(-s, 0, 0), Trim, 0.85f); }
            }
            if (!pitched)
            {
                float over = age == Age.Now ? 0.09f : 0.16f, front = age == Age.Now ? 0.12f : 0.28f, thick = age == Age.Now ? 0.10f : 0.20f; var edgeOf = age == Age.Now ? Coal : S("F2EDE2", Stuff.Wood); m.Box(a - over, c + over, zt, zt + thick, -Reaches(zt + thick) - 0.12f, hy + front, edgeOf, det == 3 ? 0.008f : 0); if (det > 1 && age != Age.Now) m.Box(a - over - 0.015f, c + over + 0.015f, zt + thick - 0.05f, zt + thick + 0.012f, -Reaches(zt + thick) - 0.12f, hy + front + 0.015f, S("5E3F2E", Stuff.Wood), 0.004f); return;
            }
            const float o1 = 0.14f, o2 = 0.20f; float k = up / g, zr = zt + 0.05f + up, zE = zt + 0.05f - k * o1, yE = Reaches(zE) + 0.08f, yR = Reaches(zr) + 0.08f, l = (g + o1) * Mathf.Sqrt(1 + k * k); foreach (int s in new[] { -1, 1 })
            {
                Vector3 A = P(cx + s * (g + o1), -hy - o2, zE), T = P(cx, -hy - o2, zr), U = P(cx, yR, zr), D = P(cx + s * (g + o1), yE, zE), n = new Vector3(s * k, 1, 0).normalized, dn = Upw * 0.06f; m.Quad(A, T, U, D, n, n, n, n, new Vector2(A.z, 0), new Vector2(T.z, l), new Vector2(U.z, l), new Vector2(D.z, 0), tile); if (det == 0) continue;
                m.Free(A - dn, T - dn, U - dn, D - dn, Vector3.down, Trim, 0.72f); m.Quad(A, D, D - dn, A - dn, new Vector3(s, 0, 0), Trim, 0.9f); Beam(A - Upw * 0.07f, T - Upw * 0.07f, 0.045f, 0.17f, Trim, 0.006f);
            }
            if (det > 1) m.Bar(P(cx, -hy - o2 - 0.01f, zr - 0.035f), P(cx, yR, zr - 0.035f), 0.075f, det == 3 ? 9 : 6, tile.Dark(0.92f), true);
        }

        // ------------------------------------------------------------------ boards at the corners and between the floors

        /// <summary>Boards that lie level, one lapping over the other (once, and in our time, they stand).</summary>
        bool LevelBoards(in Stuff s) => s.skin == Stuff.Siding || s.skin == Stuff.Boards && !Old && age == Age.Nineties;
        /// <summary>White boards up a boarded house's corners, from one height to another; q: which sides (their bits).</summary>
        void Corners(in Stuff of, float y0, float y1, float out0 = 0, int sides = 15)
        {
            if (det < 2 || !LevelBoards(of)) return; for (int q = 0; q < 4; q++) { if ((sides >> q & 1) == 0 || !Free(q, y1 - 0.2f)) continue; Side(q, q == 0 ? out0 : 0); float half = q % 2 == 0 ? hx : hy, t = q % 2 == 0 ? 0.022f : 0.019f; foreach (int e in new[] { -1, 1 }) m.Box(e < 0 ? -half - t : half - 0.105f, e < 0 ? -half + 0.105f : half + t, y0, y1, 0, t, Trim, det == 3 ? 0.004f : 0); }      // (the ends' boards are the thinner ones: at the corner the front's lie over them)
        }
        /// <summary>What marks the floor between two storeys on the outside.</summary>
        void Belt(float y, float out0 = 0, int sides = 15)
        {
            if (det == 0) return; float high = age switch { Age.Fifties => 0.17f, Age.Seventies => 0.20f, Age.Nineties => 0.13f, _ => 0.07f }, proud = age == Age.Now ? 0.045f : 0.032f; for (int q = 0; q < 4; q++) { if ((sides >> q & 1) == 0 || !Free(q, y - 0.1f)) continue; Side(q, q == 0 ? out0 : 0); float half = (q % 2 == 0 ? hx : hy) + 0.022f; m.Box(-half, half, y - high / 2, y + high / 2, 0, proud, Trim, det == 3 ? 0.006f : 0); }
        }

        // ------------------------------------------------------------------ barns and sheds

        /// <summary>A barn's boards and what they are painted.</summary>
        Stuff BarnBoards => age switch { Age.Fifties => S("A8453C", Stuff.Boards), Age.Seventies => S("7E563D", Stuff.Boards), Age.Nineties => S("A08A72", Stuff.Boards), _ => Smoked };
        /// <summary>A little louvered house on top of a barn's roof that lets the warm air out, with a vane on it.</summary>
        void Cupola(float z)
        {
            Home(); if (det == 0) return; const float r = 0.46f, up = 0.86f; var w = Trim; m.Box(-r, r, z - 0.75f, z + up, -r, r, w, det == 3 ? 0.012f : 0, Mason.All | Mason.Bk); if (det > 1) for (int q = 0; q < 4; q++) { m.Face(q == 0 ? new Vector3(0, 0, r) : q == 1 ? new Vector3(r, 0, 0) : q == 2 ? new Vector3(0, 0, -r) : new Vector3(-r, 0, 0), q); m.Box(-0.30f, 0.30f, z + 0.10f, z + 0.72f, 0, 0.004f, Dark, 0, 0); int n = det == 3 ? 8 : 4; for (int i = 0; i < n; i++) { float y = Mathf.Lerp(z + 0.10f, z + 0.72f, i / (float)n), h = 0.62f / n; m.Quad(new Vector3(-0.30f, y, 0.035f), new Vector3(-0.30f, y + h * 0.9f, 0.006f), new Vector3(0.30f, y + h * 0.9f, 0.006f), new Vector3(0.30f, y, 0.035f), new Vector3(0, 0.5f, 0.9f), w); } }
            Home(); float R = r + 0.16f, zb = z + up; var tip = P(0, 0, zb + 0.58f); Vector3[] c = { P(-R, -R, zb), P(R, -R, zb), P(R, R, zb), P(-R, R, zb) }; for (int i = 0; i < 4; i++) { Vector3 a = c[i], e = c[(i + 1) % 4], n = Mason.Cross(e - a, tip - a).normalized; if (n.y < 0) n = -n; m.Free(a, e, tip, tip, n, Cover(0)); m.Free(a, e, P(0, 0, zb), P(0, 0, zb), Vector3.down, w, 0.6f); }
            m.Bar(tip - Upw * 0.04f, tip + Upw * 0.70f, 0.016f, 6, Iron, true); m.Ball(tip + Upw * 0.10f, 0.055f, Gold, 10, 7); if (det < 2) return; var v = tip + Upw * 0.52f; Beam(v - Rt * 0.36f, v + Rt * 0.30f, 0.022f, 0.012f, Iron, 0.003f); var was = m.Here; m.Onto(v, Rt, Upw); m.Plate(new[] { new Vector2(0.28f, -0.055f), new Vector2(0.42f, 0), new Vector2(0.28f, 0.055f) }, -0.006f, 0.006f, Iron, -1, true); m.Plate(new[] { new Vector2(-0.44f, -0.075f), new Vector2(-0.24f, -0.02f), new Vector2(-0.24f, 0.02f), new Vector2(-0.44f, 0.075f) }, -0.006f, 0.006f, Iron, -1, true); m.Here = was;
        }
        static readonly string[] DrumPaint = { "3F6E8C", "B4532E", "4F6B4A", "C9A13A" };
        /// <summary>A steel drum with its two ribs, as one stands in any shed.</summary>
        void DrumAt(float x, float y, float z, float s) { Home(); if (det == 0) return; var c = S(DrumPaint[((b.seed + Mathf.RoundToInt(x * 10)) % 4 + 4) % 4], Stuff.Metal); m.Turned(P(x, y, z), det == 3 ? Mason.Cut(0.280f * s, 0, 0.292f * s, 0.012f, 0.285f * s, 0.03f, 0.285f * s, 0.28f * s, 0.298f * s, 0.295f * s, 0.285f * s, 0.31f * s, 0.285f * s, 0.58f * s, 0.298f * s, 0.595f * s, 0.285f * s, 0.61f * s, 0.285f * s, 0.86f * s, 0.294f * s, 0.875f * s, 0.282f * s, 0.888f * s, 0.272f * s, 0.870f * s, 0, 0.868f * s) : Mason.Cut(0.285f * s, 0, 0.285f * s, 0.88f * s, 0, 0.881f * s), det == 3 ? 22 : 9, c); if (det == 3) m.Turned(P(x + 0.17f * s, y, z + 0.868f * s), Mason.Cut(0.032f, 0, 0.030f, 0.014f, 0, 0.015f), 9, Steel); Solid(x - 0.29f * s, x + 0.29f * s, z, z + 0.88f * s, -y - 0.29f * s, -y + 0.29f * s); }
        /// <summary>What a chimney is built of: the bricks of the time.</summary>
        Stuff StackOf(in Stuff of) => Old ? of : age switch { Age.Fifties => S("B97F6C", Stuff.Brick, 175), Age.Seventies => S("9A6A55", Stuff.Brick, 120), Age.Nineties => Plastered && (b.seed & 1) == 0 ? Wall : S("C27E62", Stuff.Brick, 175), _ => PlinthDark };

        // ------------------------------------------------------------------ hearths

        /// <summary>A fireplace as it was made in the house's time, in the frame of its middle (its front at z 0, looking out): a tiled one with a white
        /// shelf, a stone wall with an iron stove standing in it, a white mantelpiece, a long low window with the fire behind it.</summary>
        void HearthNow(Hearth q, TallFn tall, Timbers t)
        {
            float hw = q.w / 2, dp = Mathf.Min(q.d - 0.08f, 0.44f); var dc = new Dice(b.seed + (int)(q.x * 40) + (int)(q.z * 7)); var lime = age == Age.Now && dc.P(0.45f) ? S("BDBBB6", Stuff.Plaster) : S("F6F3EA", Stuff.Plaster); var black = S("2B2927", Stuff.Metal);
            // the breast with its opening, w to either side of the middle, from one height to another; and what the opening is lined with
            void Body(float w, float y0, float y1, Stuff s, Stuff over, Stuff lining)
            {
                foreach (int e in new[] { -1, 1 }) m.Box(e < 0 ? -hw : w, e < 0 ? -w : hw, 0, y1, -q.d, 0, s, 0, e < 0 ? Mason.L : Mason.R); if (y0 > 0) m.Box(-w, w, 0, y0, -q.d, 0, s, 0, Mason.Up); tall(-hw, hw, y1, 0, over, q.d);
                m.Quad(new Vector3(-w, y0, -dp), new Vector3(-w, y1, -dp), new Vector3(w, y1, -dp), new Vector3(w, y0, -dp), Out, lining, 0.62f); foreach (int e in new[] { -1, 1 }) m.Quad(new Vector3(e * w, y0, 0), new Vector3(e * w, y1, 0), new Vector3(e * w, y1, -dp), new Vector3(e * w, y0, -dp), new Vector3(-e, 0, 0), lining, 0.72f); m.Quad(new Vector3(-w, y1, 0), new Vector3(w, y1, 0), new Vector3(w, y1, -dp), new Vector3(-w, y1, -dp), Vector3.down, lining, 0.45f); if (y0 <= 0) m.Quad(new Vector3(-w, 0.03f, 0), new Vector3(w, 0.03f, 0), new Vector3(w, 0.03f, -dp), new Vector3(-w, 0.03f, -dp), Upw, lining, 0.8f);
            }
            void Burn(float y, float z, float wide) { if (q.big) t.fires.Add(new Fire { at = m.At(new Vector3(0, y, z)), look = m.At(Out) - m.At(Vector3.zero), wide = wide }); }
            void Logs_(float y, float z, float l, Stuff bark) { foreach (var (dy, dz, r, yaw) in new[] { (0f, -0.05f, 0.036f, 5f), (0f, 0.05f, 0.032f, -7f), (0.055f, 0f, 0.034f, 13f) }) { float a = yaw * Mathf.Deg2Rad; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * l; var c = new Vector3(dc.R(-0.02f, 0.02f), y + dy, z + dz); m.Bar(c - d, c + d, r, 9, bark, true); } }
            void Embers(float y, float z, float w, float deep, int n) { if (!q.big) return; var glow = new Stuff(Stuff.Hex("FF8A3C"), Stuff.Lamp); for (int i = 0; i < n; i++) m.Ball(new Vector3(dc.R(-w, w), y + dc.R(0, 0.02f), z + dc.R(-deep, deep)), dc.R(0.016f, 0.030f), i % 3 == 0 ? Dark : glow, 6, 4); }
            switch (age)
            {
                case Age.Fifties:
                {
                    float w = Mathf.Min(hw - 0.26f, q.big ? 0.40f : 0.33f), h = 0.62f; var tile = Sm(new[] { "EADFC6", "A9CBBB", "E8C9B8", "D9DFE2" }[dc.I(4)], 0.6f); Body(w, 0, h, lime, lime, Sooty); const float o = 0.055f; float side = Mathf.Min(0.24f, hw - w - 0.02f), top = h + 0.24f;
                    // tiles round it, stepping up to the middle, the joints between them, and a white shelf
                    foreach (int e in new[] { -1, 1 }) m.Box(e < 0 ? -w - side : w, e < 0 ? -w : w + side, 0, top - 0.09f, 0, o, tile, 0.008f); m.Box(-w - side * 0.55f, w + side * 0.55f, h, top, 0, o + 0.012f, tile, 0.008f); for (int i = 1; i < 6; i++) { float y = i * 0.128f; foreach (int e in new[] { -1, 1 }) m.Box(e < 0 ? -w - side + 0.006f : w + 0.006f, e < 0 ? -w - 0.006f : w + side - 0.006f, y - 0.0015f, y + 0.0015f, o, o + 0.0025f, tile.Dark(0.72f), 0, 0); }
                    foreach (int e in new[] { -1, 1 }) m.Box(e * (w + side / 2) - 0.0015f, e * (w + side / 2) + 0.0015f, 0.05f, top - 0.10f, o, o + 0.0025f, tile.Dark(0.72f), 0, 0); m.Box(-w - side - 0.05f, w + side + 0.05f, top, top + 0.045f, -0.02f, 0.18f, White, 0.012f, Mason.All); m.Box(-w - 0.20f, w + 0.20f, 0, 0.05f, 0, 0.40f, tile, 0.012f);
                    // a basket of iron with coals in it
                    float z = -dp * 0.45f; for (int i = 0; i < 7; i++) { float x = Mathf.Lerp(-w * 0.72f, w * 0.72f, i / 6f); m.Bar(new Vector3(x, 0.09f, z + 0.12f), new Vector3(x, 0.24f, z + 0.13f), 0.007f, 5, Iron, true); m.Bar(new Vector3(x, 0.09f, z + 0.12f), new Vector3(x, 0.09f, z - 0.12f), 0.007f, 5, Iron, true); } foreach (float y in new[] { 0.10f, 0.24f }) m.Bar(new Vector3(-w * 0.76f, y, z + 0.13f), new Vector3(w * 0.76f, y, z + 0.13f), 0.010f, 6, Iron, true); foreach (int e in new[] { -1, 1 }) m.Bar(new Vector3(e * w * 0.72f, 0, z + 0.10f), new Vector3(e * w * 0.72f, 0.10f, z + 0.12f), 0.010f, 6, Iron, true);
                    Embers(0.125f, z, w * 0.62f, 0.09f, 26); if (!q.big) { var paper = S("EFE4CC", Stuff.Cloth); for (int i = 0; i < 9; i++) { float a0 = Mathf.PI * i / 9, a1 = Mathf.PI * (i + 1) / 9; m.Free(new Vector3(0, 0.07f, 0.0f), new Vector3(Mathf.Cos(a0) * w * 0.9f, 0.07f + Mathf.Sin(a0) * 0.42f, i % 2 == 0 ? 0.02f : -0.02f), new Vector3(Mathf.Cos(a1) * w * 0.9f, 0.07f + Mathf.Sin(a1) * 0.42f, i % 2 == 0 ? -0.02f : 0.02f), new Vector3(0, 0.07f, 0), Out, i % 2 == 0 ? paper : paper.Dark(0.9f)); } } Burn(0.14f, z, w * 1.25f); break;
                }
                case Age.Seventies:
                {
                    float w = Mathf.Min(hw - 0.16f, 0.48f), h = 1.02f; var stone = dc.P(0.5f) ? S("B7A48C", Stuff.Rubble) : S("9A6A55", Stuff.Brick, 120); Body(w, 0, h, stone, stone, S("7E5949", Stuff.Brick, 90)); m.Box(-hw - 0.03f, hw + 0.03f, 1.20f, 1.31f, -0.05f, 0.17f, S("6B4632", Stuff.Wood), 0.014f, Mason.All | Mason.Bk); m.Box(-hw + 0.02f, hw - 0.02f, 0, 0.055f, 0, 0.40f, S("6C6866", Stuff.Stone), 0.012f);
                    // the stove: four short legs, a body of iron, its door with the fire behind it, its pipe
                    float sw = Mathf.Min(0.29f, w - 0.10f), z1 = -0.02f, z0 = Mathf.Max(-dp + 0.04f, z1 - 0.38f), zm = (z0 + z1) / 2; foreach (int e in new[] { -1, 1 }) foreach (float z in new[] { z0 + 0.04f, z1 - 0.04f }) m.Bar(new Vector3(e * (sw - 0.05f), 0.03f, z), new Vector3(e * (sw - 0.04f), 0.15f, z), 0.016f, 6, black, true);
                    float gx = sw * 0.68f, y0 = 0.29f, y1 = 0.60f; m.Box(-sw, sw, 0.15f, y0, z0, z1, black, 0.012f, Mason.All); m.Box(-sw, sw, y1, 0.72f, z0, z1, black, 0.012f, Mason.All); foreach (int e in new[] { -1, 1 }) m.Box(e < 0 ? -sw : gx, e < 0 ? -gx : sw, y0, y1, z0, z1, black, 0.006f, Mason.L | Mason.R); m.Quad(new Vector3(-gx, y0, z0 + 0.03f), new Vector3(-gx, y1, z0 + 0.03f), new Vector3(gx, y1, z0 + 0.03f), new Vector3(gx, y0, z0 + 0.03f), Out, Sooty, 0.6f);
                    m.Box(-sw - 0.02f, sw + 0.02f, 0.72f, 0.745f, z0 - 0.01f, z1 + 0.025f, black, 0.008f, Mason.All); m.Run(new Hole(-gx, gx, y0, y1).Edge(2, 0, z1, true), Out, Mason.Cut(0.035f, 0, 0.030f, 0.016f, 0.006f, 0.016f, 0, 0), black, false, true); m.Bar(new[] { new Vector3(gx + 0.055f, y0 + 0.10f, z1 + 0.012f), new Vector3(gx + 0.055f, y0 + 0.10f, z1 + 0.05f), new Vector3(gx + 0.055f, y0 + 0.20f, z1 + 0.05f) }, 0.009f, 6, Steel, true); m.Bar(new Vector3(0, 0.74f, zm), new Vector3(0, h + 0.02f, zm), 0.066f, 14, black); m.Turned(new Vector3(0, 0.745f, zm), Mason.Cut(0.085f, 0, 0.082f, 0.02f, 0.066f, 0.03f), 14, black);
                    Logs_(y0 + 0.05f, zm, gx * 0.80f, Bark); Embers(y0 + 0.025f, zm, gx * 0.8f, 0.07f, 14); Burn(y0 + 0.05f, zm, gx * 1.7f); break;
                }
                case Age.Nineties:
                {
                    float w = Mathf.Min(hw - 0.30f, q.big ? 0.37f : 0.30f), h = 0.68f, slip = 0.10f; var white = S("FBFAF5", Stuff.Wood); var marble = Sm(new[] { "DCD6CC", "6F7F78", "C9B7A6" }[dc.I(3)], 0.75f); Body(w, 0, h, lime, lime, S("3B3533", Stuff.Brick, 60)); float po = Mathf.Min(w + slip + 0.15f, hw + 0.02f), pi = po - 0.14f;
                    foreach (int e in new[] { -1, 1 }) m.Box(e < 0 ? -pi - 0.01f : w, e < 0 ? -w : pi + 0.01f, 0, h + slip, 0, 0.018f, marble, 0); m.Box(-w, w, h, h + slip, 0, 0.018f, marble, 0, Mason.Dn);
                    // pilasters with a panel in each, the board over them, the shelf on its mouldings
                    foreach (int e in new[] { -1, 1 }) { float a = e < 0 ? -po : pi, c = e < 0 ? -pi : po; m.Box(a - 0.012f, c + 0.012f, 0, 0.12f, 0, 0.088f, white, 0.006f); m.Box(a, c, 0.12f, h + slip, 0, 0.070f, white, 0.004f); m.Run(new Hole(a + 0.028f, c - 0.028f, 0.17f, h + slip - 0.05f).Edge(2, 0, 0.070f, true), Out, Mason.Cut(0.014f, 0, 0.012f, 0.007f, 0.003f, 0.007f, 0, 0), white, false, true); } m.Box(-po - 0.01f, po + 0.01f, h + slip, h + slip + 0.20f, 0, 0.076f, white, 0.004f); m.Run(new Hole(-pi + 0.02f, pi - 0.02f, h + slip + 0.045f, h + slip + 0.155f).Edge(2, 0, 0.076f, true), Out, Mason.Cut(0.014f, 0, 0.012f, 0.007f, 0.003f, 0.007f, 0, 0), white, false, true);
                    m.Cornice(-po - 0.01f, po + 0.01f, h + slip + 0.20f, 0.076f, Mason.Crown(0.06f, 0.06f), white, 0.076f, 0.076f); m.Box(-po - 0.09f, po + 0.09f, h + slip + 0.255f, h + slip + 0.29f, -0.02f, 0.17f, white, 0.010f, Mason.All); m.Box(-po - 0.06f, po + 0.06f, 0, 0.045f, 0, 0.40f, marble, 0.010f); float z = -dp * 0.5f; m.Box(-w * 0.8f, w * 0.8f, 0.03f, 0.075f, z - 0.13f, z + 0.13f, black, 0.006f); Logs_(0.115f, z, w * 0.62f, S("9A8470", Stuff.Wood)); Embers(0.080f, z, w * 0.7f, 0.10f, 16); Burn(0.11f, z, w * 1.35f); break;
                }
                default:
                {
                    float w = Mathf.Min(hw - 0.13f, 0.60f), y0 = 0.50f, y1 = 0.92f; Body(w, y0, y1, lime, lime, S("25282A", Stuff.Metal)); m.Run(new Hole(-w, w, y0, y1).Edge(2, 0, 0, true), Out, Mason.Cut(0.026f, 0, 0.026f, 0.010f, -0.006f, 0.010f, -0.006f, -0.03f), Coal, false, true); m.Box(-hw, hw, 0.36f, 0.42f, 0, 0.30f, S("9D9B96", Stuff.Plaster), 0.006f, Mason.All); m.Box(-w, w, y0, y0 + 0.025f, -dp, -0.02f, black, 0, Mason.Up);
                    var j = S("D8D4CB", Stuff.Plaster); for (int i = 0; i < 34; i++) { float x = Mathf.Lerp(-w + 0.05f, w - 0.05f, (i + dc.F()) / 34); m.Ball(new Vector3(x, y0 + 0.030f + (i % 3) * 0.005f, -dp * 0.5f + dc.R(-0.09f, 0.09f)), dc.R(0.016f, 0.028f), j.Dark(dc.R(0.7f, 1f)), 7, 5); } Burn(y0 + 0.045f, -dp * 0.5f, Mathf.Min(0.60f, w * 1.15f)); break;
                }
            }
        }
    }
}
