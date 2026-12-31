using System.Collections.Generic;
using UnityEngine;

namespace Together.Town
{
    /// <summary>
    /// The tall narrow houses of the canal quarter. Each is thought out from its own number: how many it is (a wide plot is
    /// two houses), its gable (stepped, necked, belled, spouted, a flat cornice or a warehouse with its loading doors), how
    /// high its floors are (lower the higher up), its windows, its door and how one gets up to it, and what it is dressed with.
    /// </summary>
    public class CanalHouse : Fitter
    {
        public enum Gable : byte { Step, Neck, Bell, Spout, Cornice, Ware }
        public class Front { public float cx, w, e, hb, lean; public float hr; public int seed, n, axes, door, tint; public Gable gable; public bool shop; public float[] lv; public float Left => cx - w / 2; }
        readonly TownPlan.Building b; readonly float[] hid;
        CanalHouse(TownPlan.Building b, int det, float[] hid, Mason m) { this.b = b; this.det = det; this.hid = hid ?? new float[4]; this.m = m; dice = new Dice(b.seed + 77); m.edges = true; m.coat = (byte)(new Dice(b.seed + 9001).P(0.6f) ? 0 : 64); }

        /// <summary>Builds the whole house into m. With solid: also the steps and landings one can stand on.</summary>
        public static CanalHouse Make(TownPlan.Building b, int det, float[] hid, Mason m, bool solid = false)
        {
            var h = new CanalHouse(b, det, hid, m) { solids = solid }; var fs = Fronts(b); for (int i = 0; i < fs.Count; i++) h.Build(fs[i], i > 0 ? fs[i - 1].e : h.hid[1], i + 1 < fs.Count ? fs[i + 1].e : h.hid[3]); return h;
        }
        /// <summary>How high it reaches, gable and all.</summary>
        public static float High(TownPlan.Building b) { float h = 0; foreach (var f in Fronts(b)) h = Mathf.Max(h, f.e + (f.gable == Gable.Cornice ? 2.6f : 4.2f)); return h; }
        /// <summary>Which house each plot holds: the same everywhere it is asked, near or far. The fronts go from left to right as you face them.</summary>
        public static List<Front> Fronts(TownPlan.Building b)
        {
            var d = new Dice(b.seed * 7 + 3); float W = b.W; var ws = new List<float>(); if (b.w <= 2) ws.Add(W); else if (b.w == 3) { if (d.P(0.45f)) ws.Add(W); else { float a = d.P(0.5f) ? 4.2f : 4.8f; ws.Add(a); ws.Add(W - a); } } else if (b.w == 4) { if (d.P(0.22f)) ws.Add(W); else { float a = d.Of(new[] { 5.4f, 6f, 6.6f }); ws.Add(a); ws.Add(W - a); } } else { int n = Mathf.RoundToInt(W / 5.8f); for (int i = 0; i < n; i++) ws.Add(W / n); }
            var r = new List<Front>(); float x = -W / 2; int was = -1; int shopAt = d.I(ws.Count); for (int i = 0; i < ws.Count; i++)
            {
                var f = new Front { w = ws[i], cx = x + ws[i] / 2, seed = b.seed * 31 + i * 977 + 11 }; x += ws[i]; var p = new Dice(f.seed); f.shop = b.shop && (i == shopAt || p.P(0.5f)); f.n = Mathf.Max(2, b.floors + (i > 0 && b.floors > 3 && p.P(0.4f) ? -1 : 0));
                int g = f.w > 7.4f ? (p.P(0.6f) ? (int)Gable.Cornice : (int)Gable.Neck) : Pick(p.F()); if (f.shop && g == (int)Gable.Ware) g = (int)Gable.Spout; if (g == was) g = (g + 1 + p.I(3)) % 5; was = g; f.gable = (Gable)g; f.tint = i == 0 ? b.wall % 9 : (b.wall + 2 + p.I(6)) % 9;
                f.axes = f.gable == Gable.Ware ? 3 : f.w < 4.9f ? 2 : f.w < 7.4f ? 3 : f.w < 10f ? 4 + p.I(2) : 5; f.door = f.w > 7.4f && f.axes == 5 ? 2 : p.P(0.5f) ? 0 : f.axes - 1; f.hb = f.shop ? 0.15f : f.gable == Gable.Ware ? p.R(0.3f, 0.5f) : f.w < 4.9f ? p.R(0.5f, 0.8f) : p.R(0.66f, 1.22f); f.lean = p.R(0.004f, 0.016f);
                f.lv = new float[f.n + 1]; f.lv[0] = f.hb; float[] hs = { f.shop ? 3.72f : f.gable == Gable.Ware ? 3.3f : 3.70f, 3.28f, 2.92f, 2.55f, 2.30f, 2.2f, 2.2f, 2.2f }; float k = p.R(0.96f, 1.05f); for (int j = 0; j < f.n; j++) f.lv[j + 1] = f.lv[j] + hs[Mathf.Min(j, 7)] * (j == 0 && f.shop ? 1 : k); f.e = f.lv[f.n] + 0.12f; r.Add(f);
            }
            return r;
        }
        static int Pick(float f) => f < 0.20f ? 0 : f < 0.45f ? 1 : f < 0.66f ? 2 : f < 0.79f ? 3 : f < 0.92f ? 4 : 5;

        // ------------------------------------------------------------------ colours

        struct Paint { public Stuff wall, trim, sash, frame, foot, sill, door, shut, roof; public bool painted; }
        static readonly (string c, byte skin, byte par)[] Tints = { ("B5614C", Stuff.Brick, 170), ("8F4B40", Stuff.Brick, 140), ("EBDCC0", Stuff.Brick, 0), ("7E8F9C", Stuff.Brick, 0), ("C98A63", Stuff.Brick, 175), ("F1E6D2", Stuff.Plaster, 0), ("6F5148", Stuff.Brick, 125), ("A9B79A", Stuff.Brick, 0), ("D3A274", Stuff.Brick, 165) };
        static readonly string[] Doors = { "1F4B45", "8E2F2A", "24405E", "2E3A33", "6E2E4A", "B9822F", "1D2A33", "2F6F6A" }, Sashes = { "F5F0E4", "F5F0E4", "F5F0E4", "2C463C", "F5F0E4", "3C2F28" }, Shuts = { "2F5A48", "8A2F2B", "34506E", "5B7A52", "C9BFA8", "6B3A34" }, Roofs = { "C9613F", "B9563A", "4E5358", "D07A50", "5C4A48" };
        Paint Colours(Front f, ref Dice p)
        {
            var t = Tints[f.tint]; var c = new Paint { wall = S(t.c, t.skin, t.par), painted = t.par == 0 }; c.trim = c.painted && p.P(0.6f) ? White.As(Stuff.Stone) : p.P(0.5f) ? Cream : p.P(0.5f) ? Sand : White.As(Stuff.Stone); string s = p.Of(Sashes); c.sash = S(s, Stuff.Wood); c.frame = s == "F5F0E4" || p.P(0.7f) ? White : S("E6D9B8", Stuff.Wood);
            c.foot = p.P(0.7f) ? Blue : c.trim.Dark(0.86f); c.sill = p.P(0.6f) ? Blue : c.trim; c.door = S(Doors[(b.accent + f.seed) % 8], Stuff.Wood); c.shut = S(p.Of(Shuts), Stuff.Boards); int r = p.I(Roofs.Length); c.roof = S(Roofs[r], r == 2 && p.P(0.5f) ? Stuff.Slate : Stuff.Pantile); return c;
        }

        // ------------------------------------------------------------------ one house

        void Build(Front f, float hidL, float hidR)
        {
            var p = new Dice(f.seed + 5); var c = Colours(f, ref p); float w = f.w, hw = w / 2, E = f.e, D = b.D; int trade = (f.seed / 3 + b.accent) & 1023; m.shift = new Vector2(p.R(0, 2), p.I(8) * 0.25f); m.Face(new Vector3(-f.cx, 0, D / 2), 0); m.lean = f.lean;
            float y0 = f.shop ? f.lv[1] : f.hb, pitch = (w - 0.66f) / f.axes, ww = Mathf.Clamp(pitch * 0.68f, 0.82f, 1.28f); float Ax(int i) => -hw + 0.33f + pitch * (i + 0.5f); bool old = f.gable == Gable.Step || f.gable == Gable.Ware || f.gable == Gable.Spout && p.P(0.5f);
            // what kind of windows this house has
            int style = old ? (p.P(0.55f) ? 0 : 1) : 1 + p.I(3); var k = new Look { frame = c.frame, sash = c.sash, wall = c.wall, sill = c.sill, head = c.trim, meet = 0.5f, top = old ? (p.P(0.6f) ? 0 : 1) : f.gable == Gable.Cornice ? (p.P(0.6f) ? 1 : 3) : p.I(2) };
            if (style == 0) { k.casement = true; k.cols = 4; k.up = 5; } else if (style == 1) { k.cols = 3; k.up = 3; k.down = 3; } else if (style == 2) { k.cols = 2; k.up = 2; k.down = 2; k.meet = 0.52f; } else { k.cols = 2; k.up = 1; k.down = 1; k.meet = 0.56f; }
            bool arched = old ? p.P(0.6f) : p.P(0.14f); float bow = f.gable == Gable.Ware ? ww / 2 * 0.9f : ww / 2 * p.R(0.25f, 0.5f);
            // the openings
            var holes = new List<Hole>(); var wins = new List<(Hole h, int f, int a)>(); Hole door = default; bool hasDoor = !f.shop; float dy = f.hb + (f.lv[1] - f.hb) - 0.46f;
            for (int i = f.shop ? 1 : 0; i < f.n; i++)
            {
                float lo = f.lv[i], hi = f.lv[i + 1]; for (int a = 0; a < f.axes; a++)
                {
                    float x = Ax(a); if (i == 0 && a == f.door) { float dw = Mathf.Min(0.66f, pitch / 2 - 0.04f); door = new Hole(x - dw, x + dw, f.hb, dy, f.gable == Gable.Ware ? dw * 0.8f : p.P(0.2f) ? dw : 0); holes.Add(door); continue; }
                    if (f.gable == Gable.Ware && a == 1) { var g = new Hole(x - 0.72f, x + 0.72f, lo + 0.06f, hi - 0.34f, 0.5f); holes.Add(g); wins.Add((g, i, 100)); continue; }
                    var h = new Hole(x - ww / 2, x + ww / 2, lo + (i == 0 ? 0.72f : 0.60f), hi - (i == 0 ? 0.46f : 0.42f), arched ? bow : 0); if (f.gable == Gable.Ware) { h.x0 += ww * 0.12f; h.x1 -= ww * 0.12f; h.rise = h.W / 2; } holes.Add(h); wins.Add((h, i, a));
                }
            }
            var cellar = new List<Hole>(); if (!f.shop && f.hb > 0.82f) for (int a = 0; a < f.axes; a++) if (a != f.door) cellar.Add(new Hole(Ax(a) - 0.40f, Ax(a) + 0.40f, 0.2f, f.hb - 0.22f));
            // the wall, with its gable
            var edge = new List<(float y, float x0, float x1)> { (y0, -hw, hw) }; var line = Outline(f, ref p, out float nw, out float tall); foreach (var (y, h) in line) edge.Add((y, -h, h)); var loft = Loft(f, ref p, nw, tall, holes, wins);
            m.Shade = (x, y) => y < f.hb + 0.35f ? 0.80f + 0.2f * Mathf.Clamp01((y - f.hb) / 0.35f) : y > E - 0.5f && f.gable == Gable.Cornice ? Mathf.Lerp(1, 0.68f, (y - E + 0.5f) / 0.5f) : 1; m.Wall(edge, 0, det > 1 ? holes : null, c.wall, f.hb + 0.35f, E - 0.5f, E); m.Shade = null;
            if (!f.shop) { m.Shade = (x, y) => Mathf.Lerp(0.72f, 1, y / 0.4f); m.Wall(-hw, hw, 0, f.hb, 0, det > 1 ? cellar : null, c.foot, 0.4f); m.Shade = null; if (det > 0) m.Cornice(-hw, hw, f.hb - 0.10f, 0, Mason.Ledge(0.10f, 0.045f), c.foot, 0.01f, 0.01f); foreach (var h in cellar) Cellar(h, c); }
            // the windows, each looking into its floor's room
            int per = f.axes > 3 ? 2 : f.axes; var ids = new Dictionary<int, (byte id, byte pic, int veil)>(); foreach (var (h, i, a) in wins)
            {
                deep = i >= f.n ? 0.262f : 0.32f; if (a >= 100) { Hatch(h, c, k, a == 101, f, (byte)(1 + (f.seed * 7 + i * 13) % 250)); continue; } int key = i * 10 + a / per; if (!ids.TryGetValue(key, out var r)) { var q = new Dice(f.seed + key * 131); r = ids[key] = (HomeLights.Late(q.F()), (byte)(i == 0 ? q.Of(Down) : q.Of(Upst)), q.Of(i == 0 ? VeilDown : VeilUp)); }
                int g0 = a / per * per, g1 = Mathf.Min(f.axes, g0 + per) - 1; var room = new Hole(Ax(g0) - pitch / 2, Ax(g1) + pitch / 2, f.lv[Mathf.Min(i, f.n - 1)], f.lv[Mathf.Min(i, f.n - 1)] + 2.9f); if (i >= f.n) room = new Hole(-1.6f, 1.6f, h.y0 - 0.5f, h.y0 + 2.2f); var kk = k; if (i == 0 && k.top != 0 && f.gable != Gable.Step) kk.top = 2; if (h.H < 1.5f && !k.casement) { kk.up = Mathf.Min(2, k.up); kk.down = Mathf.Min(1, k.down); }
                var dd = new Dice(f.seed + i * 71 + a * 17); Window(h, kk, r.id, room, r.pic, r.veil, dd.P(0.36f) ? dd.I(17) switch { 0 => 4, 1 or 2 or 3 => 2, 4 or 5 or 6 => 3, 7 or 8 => 5, 9 or 10 => 6, _ => 1 } : 0);
            }
            deep = 0.32f; if (hasDoor) Entrance(f, door, c, k, ref p); else { float at = _shopDoor = Shopfront(-hw + 0.34f, hw - 0.34f, f.lv[1] - 0.17f, trade, f.seed, (byte)(1 + f.seed % 249)); if (det > 0) foreach (float s in new[] { -1f, 1f }) { float x = s * (hw - 0.17f); float xo = x + s * 0.17f; m.Box(x - 0.17f, x + 0.17f, 0, f.lv[1], -0.01f, 0.012f, c.wall, 0, s < 0 ? Mason.R : Mason.L); m.Quad(new Vector3(xo, 0, 0), new Vector3(xo, f.lv[1], 0), new Vector3(xo, f.lv[1], 0.012f), new Vector3(xo, 0, 0.012f), new Vector3(s, 0, 0), c.wall); } m.Wall(-hw, hw, 0, f.lv[1], det > 1 ? -0.9f : -0.02f, null, c.foot.Dark(0.5f)); }
            if (det > 0) Street(f, hasDoor, trade); Dress(f, c, k, holes, wins, Ax, pitch, ww, old, ref p); Top(f, c, k, line, nw, tall, loft, ref p); f.hr = Ridge(f, line); Roof(f, c, ref p); Sides(f, c, hidL, hidR, ref p); Behind(f, c, k, ref p);
        }
        static readonly int[] Down = { 0, 1, 2, 4, 0, 3 }, Upst = { 5, 1, 4, 6, 0, 5, 2 }, VeilDown = { 0, 1, 0, 2, 1, 0, 4 }, VeilUp = { 1, 2, 3, 1, 0, 4, 2, 3 };

        /// <summary>The outline above the eaves: (height, half width) going up.</summary>
        List<(float y, float h)> Outline(Front f, ref Dice p, out float nw, out float tall)
        {
            float hw = f.w / 2, E = f.e; var r = new List<(float, float)> { (E, hw) }; nw = Mathf.Clamp(f.w * 0.215f, 0.98f, 1.5f); tall = 0; int k = det == 0 ? 4 : det == 1 ? 6 : det == 2 ? 9 : 14;
            switch (f.gable)
            {
                case Gable.Step: { int n = Mathf.Max(2, Mathf.RoundToInt((hw - 0.55f) / 0.56f)); float sw = (hw - 0.55f) / n, sh = sw * p.R(1.15f, 1.35f), y = E; for (int i = 0; i < n; i++) { y += i == 0 ? sh * 0.5f : sh; r.Add((y, hw - i * sw)); r.Add((y, hw - (i + 1) * sw)); } y += 0.95f; r.Add((y, 0.55f)); tall = y - E; nw = 0.55f; break; }
                case Gable.Neck: { float hc = 1.75f + f.w * 0.07f, hn = hc + p.R(0.8f, 1.15f); for (int i = 1; i <= k; i++) { float s = i / (float)k; r.Add((E + hc * s, nw + (hw - 0.10f - nw) * Mathf.Pow(1 - s, 2.1f))); } r[0] = (E, hw - 0.10f); r.Insert(0, (E, hw)); r.Add((E + hn, nw)); tall = hn; break; }
                case Gable.Bell: { float h = 2.7f + f.w * 0.16f, tw = 0.52f; for (int i = 1; i <= k; i++) { float s = i / (float)k; s = 1 - (1 - s) * (1 - s) * 0.4f - (1 - s) * 0.6f; float g = 0.62f * Mathf.Pow(1 - s, 3) + 0.38f * Mathf.Sqrt(Mathf.Max(0, 1 - Mathf.Pow(s, 2.6f))); r.Add((E + h * s, tw + (hw - tw - 0.06f) * g)); } r[0] = (E, hw - 0.06f); r.Insert(0, (E, hw)); tall = h; nw = tw; break; }
                case Gable.Spout: case Gable.Ware: { float h = (hw - 0.75f) * p.R(1.15f, 1.35f) + 0.3f; r.Add((E + 0.28f, hw)); r.Add((E + 0.28f, hw - 0.26f)); r.Add((E + 0.28f + h, 0.50f)); r.Add((E + 0.28f + h + 0.62f, 0.50f)); tall = h + 0.9f; nw = 0.5f; break; }
                default: tall = 0.86f; nw = hw; break;
            }
            return r;
        }
        /// <summary>The openings up in the gable. Returns the one the beam hangs over.</summary>
        Hole Loft(Front f, ref Dice p, float nw, float tall, List<Hole> holes, List<(Hole, int, int)> wins)
        {
            float E = f.e, hw = f.w / 2; Hole h = default; if (f.gable == Gable.Cornice) return h;
            if (f.gable == Gable.Ware || f.gable == Gable.Spout && p.P(0.6f)) { float t = Mathf.Min(E + tall - 1.05f, E + 2.05f); h = new Hole(-0.60f, 0.60f, E + 0.16f, t, 0.42f); holes.Add(h); wins.Add((h, f.n, 101)); }
            else if (f.gable == Gable.Step) { h = new Hole(-0.46f, 0.46f, E + 0.30f, E + 1.72f, 0.46f); if (tall < 2.6f) h.y1 = E + tall - 0.75f; holes.Add(h); wins.Add((h, f.n, 0)); if (hw > 2.7f) for (int s = -1; s <= 1; s += 2) { var q = new Hole(s * 1.35f - 0.30f, s * 1.35f + 0.30f, E + 0.30f, E + 1.12f, 0.30f); if (Half(f, E + 1.3f, tall) > 1.85f) { holes.Add(q); wins.Add((q, f.n, 0)); } } if (tall > 3.4f) { var q = new Hole(-0.27f, 0.27f, E + 2.42f, E + 3.02f, 0.27f); holes.Add(q); wins.Add((q, f.n, 0)); } }
            else if (f.gable == Gable.Neck) { float a = Mathf.Min(0.50f, nw - 0.38f); h = new Hole(-a, a, E + 0.42f, E + 0.42f + a * 3.1f, p.P(0.5f) ? a : 0); holes.Add(h); wins.Add((h, f.n, 0)); }
            else { h = new Hole(-0.44f, 0.44f, E + 0.36f, E + 1.66f, p.P(0.6f) ? 0.44f : 0); holes.Add(h); wins.Add((h, f.n, 0)); }
            return h;
        }
        float Half(Front f, float y, float tall) { float n = Mathf.Max(2, Mathf.RoundToInt((f.w / 2 - 0.55f) / 0.56f)), q = Mathf.Clamp01((y - f.e) / Mathf.Max(0.1f, tall - 0.95f)); return Mathf.Lerp(f.w / 2, 0.55f, q); }

        void Cellar(Hole h, in Paint c)
        {
            if (det < 2) { m.Quad(new Vector3(h.x0, h.y0, 0.02f), new Vector3(h.x0, h.y1, 0.02f), new Vector3(h.x1, h.y1, 0.02f), new Vector3(h.x1, h.y0, 0.02f), Out, Out, Out, Out, Vector2.zero, new Vector2(0, 1), new Vector2(3, 1), new Vector2(3, 0), new Stuff(c.frame.c, Stuff.Glass, 3 | 1 << 3, 9)); return; }
            m.Reveal(h, 0, 0.14f, c.foot, 4); var i = new Hole(h.x0 + 0.03f, h.x1 - 0.03f, h.y0 + 0.03f, h.y1 - 0.03f); Sash(h, -0.10f, 3, 1, c.frame, 4); m.Reveal(i, -0.14f, 0.14f, Inner.Dark(0.7f), 4); Portal(i, -0.28f, new Hole(h.x0 - 0.8f, h.x1 + 0.8f, h.y1 - 2.3f, h.y1 + 0.3f), 6, 9); m.Band(h.Edge(4, 0, 0, true), 0.07f, 0.02f, c.foot.Dark(1), 0.006f);
            int n = det == 3 ? 6 : 4; for (int q = 1; q < n; q++) { float x = Mathf.Lerp(h.x0, h.x1, q / (float)n); m.Bar(new Vector3(x, h.y0, -0.03f), new Vector3(x, h.y1, -0.03f), 0.009f, 4, Iron); } m.Bar(new Vector3(h.x0, (h.y0 + h.y1) / 2, -0.03f), new Vector3(h.x1, (h.y0 + h.y1) / 2, -0.03f), 0.008f, 4, Iron);
        }
        /// <summary>Loading doors: two leaves of planks, standing open against the wall or shut.</summary>
        void Hatch(Hole h, in Paint c, in Look k, bool loft, Front f, byte id)
        {
            var kk = k; kk.top = h.rise > 0 ? 0 : 1; Head(h, kk); if (det > 0) m.Box(h.x0 - 0.08f, h.x1 + 0.08f, h.y0 - 0.09f, h.y0, det > 1 ? -0.1f : 0, 0.09f, c.sill, det == 3 ? 0.012f : 0); bool open = dice.P(0.4f) && !loft; float sp = h.Spring;
            if (det < 2) { m.Quad(new Vector3(h.x0, h.y0, 0.02f), new Vector3(h.x0, h.y1 - h.rise * 0.3f, 0.02f), new Vector3(h.x1, h.y1 - h.rise * 0.3f, 0.02f), new Vector3(h.x1, h.y0, 0.02f), Out, c.shut); return; }
            m.Reveal(h, 0, 0.13f, c.wall, Seg, false); if (open) { var g = new Hole(h.x0, h.x1, h.y0, h.y1, h.rise); var q = k; q.casement = true; q.cols = 4; q.up = 4; q.down = 0; float fw = 0.07f; m.Run(g.Edge(Seg, -fw, -0.12f, true), Out, Mason.Cut(0.07f, 0.05f, 0, 0.05f, 0, -0.06f), c.frame, false, true); var i = new Hole(g.x0 + fw, g.x1 - fw, g.y0 + fw, g.y1 - fw, Mathf.Max(0.02f, g.rise - fw)); Sash(new Hole(i.x0, i.Cx, i.y0, i.Spring), -0.11f, 2, 4, c.sash, 4); Sash(new Hole(i.Cx, i.x1, i.y0, i.Spring), -0.11f, 2, 4, c.sash, 4); Sash(new Hole(i.x0, i.x1, i.Spring, i.y1, i.rise), -0.11f, 4, 1, c.sash, Seg); m.Reveal(i, -0.18f, deep - 0.18f, Inner, Seg); Portal(i, -deep, new Hole(h.x0 - 1, h.x1 + 1, h.y0 - 0.1f, h.y0 + 2.8f), 6, id); }
            for (int s = -1; s <= 1; s += 2)
            {
                float wd = h.W / 2; if (open) { float a = s < 0 ? h.x0 - wd - 0.02f : h.x1 + 0.02f; Board(a, a + wd, h.y0 + 0.02f, sp, 0.012f, 0.045f, c.shut, s > 0); }
                else { float a = s < 0 ? h.x0 + 0.01f : h.Cx + 0.004f, e = s < 0 ? h.Cx - 0.004f : h.x1 - 0.01f; Board(a, e, h.y0 + 0.01f, sp, -0.11f, -0.07f, c.shut, s > 0); }
            }
            if (!open) { m.Quad(new Vector3(h.x0, h.y0, -0.125f), new Vector3(h.x0, h.y1, -0.125f), new Vector3(h.x1, h.y1, -0.125f), new Vector3(h.x1, h.y0, -0.125f), Out, S("1E1A18", Stuff.Wood)); var e = h.Edge(Seg, -0.005f, -0.075f); e.RemoveAt(0); e.RemoveAt(e.Count - 1); for (int i = 0; i + 1 < e.Count; i++) m.Quad(new Vector3(e[i].x, sp, -0.075f), e[i], e[i + 1], new Vector3(e[i + 1].x, sp, -0.075f), Out, c.shut); }
        }
        /// <summary>A shutter of planks with its straps.</summary>
        void Board(float x0, float x1, float y0, float y1, float z0, float z1, in Stuff s, bool right)
        {
            m.Box(x0, x1, y0, y1, z0, z1, s, det == 3 ? 0.008f : 0); if (det < 3) return; for (int i = 0; i < 2; i++) { float y = Mathf.Lerp(y0, y1, 0.14f + 0.7f * i), a = right ? x0 + 0.06f : x0, b2 = right ? x1 : x1 - 0.06f; m.Box(a, b2, y - 0.022f, y + 0.022f, z1, z1 + 0.007f, Iron, 0.003f); for (int q = 0; q < 3; q++) m.Ball(new Vector3(Mathf.Lerp(a + 0.05f, b2 - 0.05f, q / 2f), y, z1 + 0.007f), 0.009f, Iron, 5, 3); }
            float f0 = (x0 + x1) / 2; m.Band(new Hole(x0 + 0.05f, x1 - 0.05f, y0 + 0.05f, y1 - 0.05f).Edge(2, -0.035f, z1, true), 0.035f, 0.008f, s, 0.003f); Ring(new Vector3(right ? x0 + 0.05f : x1 - 0.05f, (y0 + y1) / 2, z1 + 0.012f), 0.028f, 0.005f, Iron, 9);
        }

        // ------------------------------------------------------------------ the way in

        void Entrance(Front f, Hole d, in Paint c, in Look k, ref Dice p)
        {
            float x = d.Cx, hb = f.hb, hw = f.w / 2; int kind = f.gable == Gable.Ware ? 3 : p.Of(new[] { 0, 0, 1, 2 }); byte id = (byte)(1 + (f.seed * 5) % 249); Door(d, kind, c.door, k, id); int num = 1 + (f.seed & 0x7fff) % 248;
            // round the door
            int sur = f.gable == Gable.Ware ? 3 : d.rise > 0 ? 2 : p.I(3); float top = d.y1;
            if (sur == 0) Head(d, new Look { top = 1, head = c.trim, wall = c.wall });
            else if (sur == 1 && det > 0)
            {
                for (int s = -1; s <= 1; s += 2) { float a = x + s * (d.W / 2 + 0.13f); Pilaster(a - 0.11f, a + 0.11f, hb, top + 0.02f, 0.075f, c.trim); }
                m.Box(d.x0 - 0.26f, d.x1 + 0.26f, top + 0.02f, top + 0.24f, 0, 0.085f, c.trim, det == 3 ? 0.008f : 0); if (det == 3) { for (int i = -2; i <= 2; i++) m.Box(x + i * 0.2f - 0.045f, x + i * 0.2f + 0.045f, top + 0.075f, top + 0.185f, 0.085f, 0.098f, c.trim, 0.006f); } m.Cornice(d.x0 - 0.30f, d.x1 + 0.30f, top + 0.24f, 0.07f, det == 3 ? Mason.Crown(0.15f, 0.19f) : Mason.Cut(0, 0, 0.15f, 0.06f, 0.19f, 0.15f, 0, 0.16f), c.trim, 0.07f, 0.07f); m.Box(d.x0 - 0.30f, d.x1 + 0.30f, top + 0.24f, top + 0.398f, 0, 0.071f, c.trim, 0, Mason.Up);
            }
            else if (det > 0) { var e = d.Edge(Seg); m.Band(e, 0.17f, 0.04f, c.trim, 0.012f); if (det > 1) { m.Plate(new[] { new Vector2(x - 0.08f, top - 0.02f), new Vector2(x - 0.12f, top + 0.28f), new Vector2(x + 0.12f, top + 0.28f), new Vector2(x + 0.08f, top - 0.02f) }, 0, 0.085f, c.trim); for (int s = -1; s <= 1; s += 2) m.Box(x + s * (d.W / 2 + 0.085f) - 0.105f, x + s * (d.W / 2 + 0.085f) + 0.105f, hb, hb + 0.3f, 0, 0.06f, c.trim, 0.01f); } }
            // up to it
            int way = hb < 0.5f ? 0 : hb < 0.78f ? (p.P(0.7f) ? 0 : 1) : 1; if (f.w > 7.4f && f.door == 2 && hb > 0.7f) way = 2; var knob = p.P(0.5f) ? Brass : Iron; int rs = p.I(4); float wide = Mathf.Min(d.W + 0.42f, 1.75f); var st = Blue;
            if (det == 0 && !solids) { if (way > 0) m.Box(x - 0.9f, x + 0.9f, 0, hb - 0.03f, 0, 1.0f, st, 0, Mason.L | Mason.R | Mason.Up); }
            else if (way == 0)
            {
                _steps.Add((x - wide / 2 - 0.5f, x + wide / 2 + 0.5f)); float land = 0.55f, go = 0.27f; int n = Mathf.Max(1, Mathf.RoundToInt((hb - 0.02f) / 0.175f)); Steps(x, wide, hb - 0.02f, land, st, go); if (n > 2) for (int s = -1; s <= 1; s += 2) { float rx = x + s * (wide / 2 - 0.05f), rh = (hb - 0.02f) / n; Rail(new[] { new Vector3(rx, hb - 0.02f, 0.05f), new Vector3(rx, hb - 0.02f, land - 0.04f), new Vector3(rx, rh, land + (n - 2) * go + 0.1f) }, 0.86f, rs, knob); }
            }
            else
            {
                // a landing along the front, steps down one side or both
                float deep = 1.12f, y = hb - 0.02f, go = 0.265f; int n = Mathf.RoundToInt(y / 0.175f); float rh = y / n, run = (n - 1) * go; int dir = x > 0 ? -1 : 1; float a = x - wide / 2, e = x + wide / 2; bool bench = way == 1 && p.P(0.5f) && hw + (dir > 0 ? x : -x) > wide / 2 + 1.12f;
                _steps.Add((a - (way == 2 || dir < 0 ? run : 0) - (bench && dir > 0 ? 1.1f : 0.1f), e + (way == 2 || dir > 0 ? run : 0) + (bench && dir < 0 ? 1.1f : 0.1f))); Step(a, e, 0, y, 0, deep, st, Mason.L | Mason.R); for (int s = -1; s <= 1; s += 2) { if (way == 1 && s != dir) continue; for (int i = 1; i < n; i++) { float q0 = run - (i - 1) * go, q1 = q0 - go; float xa = s > 0 ? e + q1 : a - q0, xb = s > 0 ? e + q0 : a - q1; Step(xa, xb, 0, i * rh, 0, deep, st, s > 0 ? Mason.R : Mason.L); } }
                if (det > 1) { var arch = new Hole(x - 0.34f, x + 0.34f, 0.08f, y - 0.22f, 0.2f); if (y > 0.75f) { float z = deep - 0.018f; m.Band(arch.Edge(Seg, 0, z), 0.07f, 0.02f, st.Dark(0.9f), 0.006f); var pl = arch.Edge(Seg, 0, 0); var pts = new List<Vector2>(); foreach (var q in pl) pts.Add(q); m.Plate(pts, z - 0.01f, z + 0.004f, S("3A3530", Stuff.Boards)); for (int q = -1; q <= 1; q++) m.Bar(new Vector3(x + q * 0.16f, arch.y0, z + 0.016f), new Vector3(x + q * 0.16f, arch.TopAt(x + q * 0.16f), z + 0.016f), 0.008f, 4, Iron); } }
                float zr = deep - 0.05f; Vector3 F(float q, int s) { float h = y - q / go * rh; return new Vector3(s > 0 ? e + q : a - q, Mathf.Max(rh, h), zr); }
                if (way == 2) { Rail(new[] { F(run - 0.1f, -1), new Vector3(a + 0.03f, y, zr), new Vector3(e - 0.03f, y, zr), F(run - 0.1f, 1) }, 0.9f, rs, knob); }
                else { float far = dir > 0 ? a + 0.05f : e - 0.05f, near = dir > 0 ? e - 0.03f : a + 0.03f; Rail(new[] { new Vector3(far, y, 0.05f), new Vector3(far, y, zr), new Vector3(near, y, zr), F(run - 0.1f, dir) }, 0.9f, rs, knob); }
                if (bench && det > 1) { float ba = dir > 0 ? a - 1.02f : e + 0.04f, be = ba + 0.98f; for (int q = 0; q < 3; q++) m.Box(ba, be, 0.43f, 0.465f, 0.06f + q * 0.135f, 0.18f + q * 0.135f, c.door, 0.006f, Mason.All | Mason.Bk); for (int q = 0; q < 2; q++) { float bx = q == 0 ? ba + 0.08f : be - 0.13f; m.Box(bx, bx + 0.05f, 0, 0.43f, 0.08f, 0.13f, Iron, 0.005f); m.Box(bx, bx + 0.05f, 0, 0.43f, 0.38f, 0.43f, Iron, 0.005f); m.Box(bx, bx + 0.05f, 0.38f, 0.43f, 0.08f, 0.43f, Iron); } for (int q = 0; q < 2; q++) m.Box(ba, be, 0.60f + q * 0.14f, 0.70f + q * 0.14f, 0.02f, 0.05f, c.door, 0.006f); Solid(ba, be, 0, 0.465f, 0.02f, 0.45f); }
                if (det > 1 && p.P(0.6f)) { float px = dir > 0 ? a + 0.22f : e - 0.22f; Pot(new Vector3(px, y, 0.22f), 0.14f, 0.26f, p.P(0.5f) ? 2 : 1, 34, p.P(0.5f) ? Lead : (Stuff?)null); }
            }
            if (det < 2) return; float side = x > 0 ? -1 : 1; float lx = x + side * (d.W / 2 + (sur == 1 ? 0.42f : 0.36f)); bool room = pitchOk(f, lx, side); if (room && p.P(0.75f)) Lantern(new Vector3(lx, hb + 2.02f, 0.27f), 1.15f, true); Number(new Vector3(lx, hb + 1.62f, 0), num);
            if (det == 3) { var was = m.Here; m.Onto(new Vector3(lx, hb + 1.32f, 0), Rt, Out); m.Turned(Vector3.zero, Mason.Cut(0.036f, 0, 0.033f, 0.008f, 0.014f, 0.012f, 0.014f, 0.02f, 0, 0.023f), 10, Brass); m.Here = was; }
            if (way == 0 && p.P(0.45f)) for (int s = -1; s <= 1; s += 2) { float px = x + s * (wide / 2 + 0.24f); if (Mathf.Abs(px) < hw - 0.15f) Pot(new Vector3(px, 0, 0.24f), 0.17f, 0.32f, 2, 34, S("3E5A52", Stuff.Metal)); }
        }
        float _shopDoor; readonly List<(float a, float b)> _steps = new List<(float, float)>();
        // what stands on the pavement, where nothing else is
        void Street(Front f, bool hasDoor, int trade)
        {
            float hw = f.w / 2 - 0.12f; if (!hasDoor) _steps.Add((_shopDoor - 0.75f, _shopDoor + 0.75f)); _steps.Sort((p, q) => p.a.CompareTo(q.a)); var free = new List<(float, float)>(); float x = -hw; foreach (var (a, b) in _steps) { if (a > x) free.Add((x, Mathf.Min(a, hw))); x = Mathf.Max(x, b); } if (x < hw) free.Add((x, hw)); _steps.Clear(); Pavement(free, !hasDoor, trade % Trades.Length, _shopDoor, f.seed);
        }
        static bool pitchOk(Front f, float x, float side) => Mathf.Abs(x) < f.w / 2 - 0.12f;
        void Pilaster(float x0, float x1, float y0, float y1, float t, in Stuff s)
        {
            if (det < 2) { m.Box(x0, x1, y0, y1, 0, t, s); return; } m.Box(x0 - 0.02f, x1 + 0.02f, y0, y0 + 0.2f, 0, t + 0.025f, s, 0.01f); m.Box(x0, x1, y0 + 0.2f, y1 - 0.14f, 0, t, s, 0.008f, Mason.L | Mason.R); if (det == 3) { float w = (x1 - x0 - 0.05f) / 3; for (int i = 0; i < 3; i++) m.Box(x0 + 0.025f + i * w + 0.012f, x0 + 0.025f + (i + 1) * w - 0.012f, y0 + 0.28f, y1 - 0.24f, t, t + 0.011f, s, 0.006f); } m.Box(x0 - 0.01f, x1 + 0.01f, y1 - 0.14f, y1, 0, t + 0.008f, s); m.Cornice(x0 - 0.01f, x1 + 0.01f, y1 - 0.10f, t + 0.008f, Mason.Ledge(0.10f, 0.045f), s, t, t);
        }

        // ------------------------------------------------------------------ what a front wears

        void Dress(Front f, in Paint c, in Look k, List<Hole> holes, List<(Hole h, int f, int a)> wins, System.Func<int, float> Ax, float pitch, float ww, bool old, ref Dice p)
        {
            float hw = f.w / 2, E = f.e; if (det == 0) return;
            // bands of stone between the bricks; blocks up the corners
            bool bands = f.gable == Gable.Step ? p.P(0.8f) : p.P(0.15f); if (bands && !c.painted) foreach (var lv in Levels(f)) { if (lv > f.hb + 0.3f) Across(lv - 0.10f, lv + 0.02f, -hw, hw, holes, 0.014f, c.trim); } else if (p.P(0.4f)) for (int i = 1; i < f.n; i++) m.Cornice(-hw, hw, f.lv[i] + 0.08f, 0, det == 1 ? Mason.Cut(0, 0, 0.05f, 0.04f, 0.05f, 0.09f, 0, 0.095f) : Mason.Ledge(0.09f, 0.05f), c.trim, 0.01f, 0.01f);
            bool quoins = f.gable == Gable.Cornice ? p.P(0.5f) : p.P(0.18f); if (quoins && det > 1) for (int s = -1; s <= 1; s += 2) { int i = 0; for (float y = f.shop ? f.lv[1] + 0.15f : f.hb + 0.02f; y < E - 0.3f; y += 0.31f, i++) { float l = i % 2 == 0 ? 0.36f : 0.24f; m.Box(s < 0 ? -hw : hw - l, s < 0 ? -hw + l : hw, y, y + 0.285f, 0, 0.022f, c.trim, 0.012f); } }
            // iron ties, a gable stone, flowers, a pipe, something climbing
            if (!quoins && (old || p.P(0.5f))) { int kind = p.I(4); for (int i = f.shop ? 2 : 1; i <= f.n; i++) for (int a = 0; a <= f.axes; a++) { if (a == 0 || a == f.axes ? f.axes < 3 : (a + i) % 2 == 1 && f.axes > 2) continue; float x = a == 0 ? -hw + 0.2f : a == f.axes ? hw - 0.2f : Ax(a) - pitch / 2, y = f.lv[i] - 0.02f; if (i == f.n) y -= 0.25f; bool clear = true; foreach (var h in holes) if (x > h.x0 - 0.16f && x < h.x1 + 0.16f && y > h.y0 - 0.45f && y < h.y1 + 0.45f) clear = false; if (clear || Mathf.Abs(pitch - ww) > 0.5f) Anchor(x, y, kind, 0.9f); } }
            if (p.P(0.42f) && f.axes > 2 && !f.shop) Plaque(new Vector3(Ax(1) , f.lv[1] + 0.12f, 0), p.I(8), p.I(6), c, f);
            int bloom = p.I(7); bool boxes = p.P(0.42f); if (boxes) { int on = p.P(0.5f) ? 1 : 2; var bx = p.P(0.5f) ? S("2F4B40", Stuff.Wood) : S("6A4632", Stuff.Boards); foreach (var (h, i, a) in wins) if (a < 100 && (i == on || i == on + 1 && p.P(0.3f)) && i < f.n) FlowerBox(h.x0 - 0.02f, h.x1 + 0.02f, h.y0 - 0.12f, 0.065f, bx, bloom); }
            if (p.P(0.75f)) { float s = f.door == 0 && !f.shop ? 1 : -1, x = s * (hw - 0.075f), top = f.gable == Gable.Cornice ? E : E - 0.02f; Pipe(x, top, f.shop ? f.lv[1] + 0.1f : 0.06f); }
            if (!f.shop && p.P(0.30f)) { float s = f.door == 0 ? 1 : -1, x = f.axes > 2 && p.P(0.5f) ? s * (hw - 0.35f) : Ax(f.door) - s * 0.95f; x = Mathf.Clamp(x, -hw + 0.3f, hw - 0.3f); Climber(x, 0, Mathf.Min(E - 1, p.R(3.6f, 7.5f)), p.R(0.8f, 1.7f), p.I(3), holes); }
        }
        IEnumerable<float> Levels(Front f) { for (int i = f.shop ? 1 : 0; i < f.n; i++) { float lo = f.lv[i], hi = f.lv[i + 1]; yield return lo + (i == 0 ? 0.72f : 0.60f); yield return (lo + hi) / 2 + 0.1f; yield return hi - 0.30f; } }
        /// <summary>A band across the wall from side to side, leaving out the openings.</summary>
        void Across(float y0, float y1, float x0, float x1, List<Hole> holes, float t, in Stuff s)
        {
            var cut = new List<(float a, float b)>(); foreach (var h in holes) if (h.y0 - 0.09f < y1 && h.y1 + 0.24f > y0) cut.Add((h.x0 - 0.1f, h.x1 + 0.1f)); cut.Sort((p, q) => p.a.CompareTo(q.a)); float x = x0; foreach (var (a, b2) in cut) { if (a > x + 0.03f) m.Box(x, a, y0, y1, 0, t, s, det == 3 ? 0.005f : 0, det > 1 ? Mason.All : Mason.Up); x = Mathf.Max(x, b2); } if (x1 > x + 0.03f) m.Box(x, x1, y0, y1, 0, t, s, det == 3 ? 0.005f : 0, det > 1 ? Mason.All : Mason.Up);
        }
        void Pipe(float x, float top, float foot)
        {
            float z = 0.085f; if (det == 1) { m.Box(x - 0.04f, x + 0.04f, foot, top, 0, 0.08f, Lead, 0, Mason.L | Mason.R); return; }
            int seg = det == 3 ? 9 : 5; m.Bar(new[] { new Vector3(x, top - 0.3f, z), new Vector3(x, foot + 0.2f, z), new Vector3(x, foot + 0.06f, z + 0.05f), new Vector3(x, foot, z + 0.14f) }, 0.042f, seg, Lead, true); m.Box(x - 0.1f, x + 0.1f, top - 0.36f, top - 0.08f, 0.005f, 0.18f, Lead, 0.02f, Mason.All); m.Box(x - 0.115f, x + 0.115f, top - 0.1f, top - 0.07f, 0.005f, 0.195f, Lead, 0.006f); if (det < 3) return; for (float y = foot + 0.6f; y < top - 0.5f; y += 1.9f) { m.Turned(new Vector3(x, y, z), Mason.Cut(0.044f, 0, 0.051f, 0.006f, 0.051f, 0.04f, 0.044f, 0.046f), seg, Lead); m.Box(x - 0.012f, x + 0.012f, y + 0.008f, y + 0.038f, 0, z, Iron, 0.002f); }
        }

        /// <summary>A painted stone in the wall that gave the house its name: 0 a ship, 1 a tulip, 2 a sun, 3 a fish, 4 a crown, 5 a star, 6 an anchor, 7 a windmill.</summary>
        void Plaque(Vector3 p, int what, int tint, in Paint c, Front f)
        {
            float w = 0.27f, h = 0.29f; p.y = f.lv[1] + 0.15f; if (det < 2) { m.Box(p.x - w, p.x + w, p.y - h, p.y + h, 0, 0.05f, c.trim); return; }
            var ground = S(new[] { "4F6F8C", "8A3F36", "5E7D5A", "D9C08A", "3F5A66", "B98A4E" }[tint], Stuff.Plaster); var gold = S("F0C45A", Stuff.Plaster); var white = S("FAF4E6", Stuff.Plaster); var red = S("C9453A", Stuff.Plaster); var brown = S("6E4630", Stuff.Plaster); var leaf = S("4F8A4C", Stuff.Plaster); var sea = S("2F5E80", Stuff.Plaster);
            m.Box(p.x - w, p.x + w, p.y - h, p.y + h, 0, 0.045f, ground, 0); m.Band(new Hole(p.x - w, p.x + w, p.y - h, p.y + h).Edge(2, -0.005f, 0.0f, true), 0.055f, 0.075f, c.trim, det == 3 ? 0.014f : 0); { var q = new List<Vector3> { new Vector3(p.x - w, p.y - h, 0), new Vector3(p.x + w, p.y - h, 0) }; m.Box(p.x - w - 0.05f, p.x + w + 0.05f, p.y - h - 0.05f, p.y - h + 0.005f, 0, 0.075f, c.trim, 0.01f); }
            const float Z = 0.045f; float k = 0.205f; Vector2 V(float x, float y) => new Vector2(p.x + x * k, p.y + y * k); void Pl(Stuff s, float up, params float[] a) { var q = new Vector2[a.Length / 2]; for (int i = 0; i < q.Length; i++) q[i] = V(a[i * 2], a[i * 2 + 1]); m.Plate(q, Z, Z + up, s); } void L(Stuff s, float wide, float up, params float[] a) { var q = new Vector2[a.Length / 2]; for (int i = 0; i < q.Length; i++) q[i] = V(a[i * 2], a[i * 2 + 1]); m.Curl(q, wide * k, wide * k, Z, Z + up, s); } void Dot(Stuff s, float x, float y, float r, float flat = 1) { var v = V(x, y); m.Ball(new Vector3(v.x, v.y, Z + r * k * 0.1f), r * k, s, det == 3 ? 10 : 6, det == 3 ? 6 : 4); }
            switch (what)
            {
                case 0: Pl(brown, 0.030f, -0.8f, -0.30f, 0.85f, -0.18f, 0.62f, -0.66f, -0.58f, -0.66f); L(brown, 0.07f, 0.022f, 0.02f, -0.3f, 0.02f, 1.0f); Pl(white, 0.026f, 0.10f, -0.08f, 0.72f, 0.0f, 0.60f, 0.5f, 0.10f, 0.86f); Pl(white, 0.026f, -0.06f, -0.12f, -0.64f, -0.1f, -0.45f, 0.42f, -0.06f, 0.70f); Pl(red, 0.02f, 0.02f, 0.9f, 0.34f, 1.0f, 0.02f, 1.1f); for (int i = 0; i < 2; i++) L(sea, 0.12f, 0.026f - i * 0.006f, -1.1f, -0.72f - i * 0.2f, -0.75f, -0.62f - i * 0.2f, -0.35f, -0.76f - i * 0.2f, 0.05f, -0.62f - i * 0.2f, 0.45f, -0.76f - i * 0.2f, 0.8f, -0.62f - i * 0.2f, 1.1f, -0.74f - i * 0.2f); break;
                case 1: L(leaf, 0.09f, 0.02f, 0, 0.1f, 0.03f, -1.0f); L(leaf, 0.2f, 0.018f, 0.03f, -0.95f, -0.35f, -0.5f, -0.5f, 0.0f); L(leaf, 0.2f, 0.018f, 0.03f, -0.95f, 0.4f, -0.45f, 0.48f, -0.05f); Pl(red, 0.026f, 0, 0.0f, -0.42f, 0.28f, -0.40f, 0.95f, -0.1f, 0.62f); Pl(red, 0.026f, 0, 0.0f, 0.42f, 0.28f, 0.40f, 0.95f, 0.1f, 0.62f); Pl(gold, 0.034f, 0, 0.02f, -0.2f, 0.45f, 0, 1.0f, 0.2f, 0.45f); break;
                case 2: for (int i = 0; i < 12; i++) { float a = i * Mathf.PI / 6, n = i % 2 == 0 ? 1.05f : 0.82f; Pl(gold, 0.018f, Mathf.Sin(a - 0.16f) * 0.5f, Mathf.Cos(a - 0.16f) * 0.5f, Mathf.Sin(a) * n, Mathf.Cos(a) * n, Mathf.Sin(a + 0.16f) * 0.5f, Mathf.Cos(a + 0.16f) * 0.5f); } Dot(gold, 0, 0, 0.46f); Dot(brown, -0.16f, 0.1f, 0.06f); break;
                case 3: Pl(white, 0.03f, -0.85f, 0.05f, -0.4f, 0.38f, 0.15f, 0.34f, 0.6f, 0.04f, 0.15f, -0.26f, -0.4f, -0.28f); Pl(white, 0.024f, 0.5f, 0.04f, 1.0f, 0.42f, 0.85f, 0.04f, 1.0f, -0.36f); Dot(brown, -0.55f, 0.12f, 0.07f); L(gold, 0.06f, 0.036f, -0.3f, 0.3f, -0.2f, 0.05f, -0.3f, -0.2f); L(sea, 0.1f, 0.02f, -1.0f, -0.7f, -0.5f, -0.58f, 0, -0.72f, 0.5f, -0.58f, 1.0f, -0.7f); L(red, 0.12f, 0.022f, -0.3f, 0.4f, 0.0f, 0.55f, 0.3f, 0.34f); break;
                case 4: Pl(gold, 0.028f, -0.75f, -0.5f, 0.75f, -0.5f, 0.75f, -0.2f, -0.75f, -0.2f); for (int i = -2; i <= 2; i++) { Pl(gold, 0.024f, i * 0.34f - 0.17f, -0.2f, i * 0.38f, 0.55f - Mathf.Abs(i) * 0.08f, i * 0.34f + 0.17f, -0.2f); Dot(i % 2 == 0 ? red : white, i * 0.38f, 0.62f - Mathf.Abs(i) * 0.08f, 0.11f); Dot(i % 2 == 0 ? sea : red, i * 0.3f, -0.35f, 0.075f); } break;
                case 5: for (int i = 0; i < 8; i++) { float a = i * Mathf.PI / 4, n = i % 2 == 0 ? 1.0f : 0.62f; Pl(i % 2 == 0 ? gold : white, i % 2 == 0 ? 0.028f : 0.02f, Mathf.Sin(a - 0.4f) * 0.3f, Mathf.Cos(a - 0.4f) * 0.3f, Mathf.Sin(a) * n, Mathf.Cos(a) * n, Mathf.Sin(a + 0.4f) * 0.3f, Mathf.Cos(a + 0.4f) * 0.3f); } Dot(gold, 0, 0, 0.2f); break;
                case 6: L(white, 0.13f, 0.028f, 0, 0.62f, 0, -0.85f); L(white, 0.12f, 0.026f, -0.38f, 0.4f, 0.38f, 0.4f); { var q = new float[18]; for (int i = 0; i < 9; i++) { float a = Mathf.Lerp(-1.25f, 1.25f, i / 8f); q[i * 2] = Mathf.Sin(a) * 0.72f; q[i * 2 + 1] = -0.12f - Mathf.Cos(a) * 0.72f; } L(white, 0.14f, 0.026f, q); } for (int s = -1; s <= 1; s += 2) Pl(white, 0.026f, s * 0.95f, -0.34f, s * 0.72f, 0.02f, s * 0.48f, -0.38f); { var q = new float[22]; for (int i = 0; i < 11; i++) { float a = i / 10f * Mathf.PI * 2; q[i * 2] = Mathf.Sin(a) * 0.17f; q[i * 2 + 1] = 0.78f + Mathf.Cos(a) * 0.17f; } L(white, 0.08f, 0.024f, q); } break;
                default: Pl(brown, 0.028f, -0.34f, -0.9f, 0.34f, -0.9f, 0.22f, 0.1f, -0.22f, 0.1f); Pl(red, 0.032f, -0.26f, 0.1f, 0.26f, 0.1f, 0.16f, 0.36f, -0.16f, 0.36f); for (int i = 0; i < 4; i++) { float a = i * Mathf.PI / 2 + 0.5f, u = Mathf.Sin(a), v = Mathf.Cos(a); L(white, 0.06f, 0.046f, 0, 0.2f, u * 0.88f, 0.2f + v * 0.8f); Pl(white, 0.042f, u * 0.2f, 0.2f + v * 0.2f, u * 0.86f, 0.2f + v * 0.78f, u * 0.86f + v * 0.2f, 0.2f + v * 0.78f - u * 0.2f, u * 0.2f + v * 0.2f, 0.2f + v * 0.2f - u * 0.2f); } Dot(gold, 0, 0.2f, 0.09f); L(leaf, 0.14f, 0.024f, -1.1f, -0.94f, 0, -0.88f, 1.1f, -0.94f); break;
            }
        }

        // ------------------------------------------------------------------ the gable

        void Top(Front f, in Paint c, in Look k, List<(float y, float h)> line, float nw, float tall, Hole loft, ref Dice p)
        {
            float hw = f.w / 2, E = f.e; const float B = -0.30f; var t = c.trim; float beam = 0;
            // the back of what stands up above the roof, and its ends
            var was = m.Here; float ln = m.lean; if (f.gable != Gable.Cornice) { var e = new List<(float, float, float)>(); foreach (var (y, h) in line) e.Add((y, -h, h)); m.Face(new Vector3(-f.cx, 0, b.D / 2 + B), 2); m.lean = -ln; m.Wall(e, 0, null, c.wall.Dark(0.92f)); m.Here = was; }
            switch (f.gable)
            {
                case Gable.Step:
                    for (int i = 1; i < line.Count; i++)
                    {
                        var (y, h) = line[i]; var (yp, hp) = line[i - 1]; bool last = i == line.Count - 1; if (y > yp + 0.01f) for (int s = -1; s <= 1; s += 2) m.Quad(new Vector3(s * h, yp, B), new Vector3(s * h, y, B), new Vector3(s * h, y, 0), new Vector3(s * h, yp, 0), new Vector3(s, 0, 0), c.wall);
                        if (h < hp - 0.01f && det > 0) for (int s = -1; s <= 1; s += 2) { float a = s < 0 ? -hp - 0.05f : h - 0.005f, q = s < 0 ? -h + 0.005f : hp + 0.05f; m.Box(a, q, y, y + 0.085f, B - 0.04f, 0.055f, t, det == 3 ? 0.014f : 0, Mason.All | Mason.Bk); if (det > 1) m.Box(s < 0 ? -hp - 0.004f : hp - 0.24f, s < 0 ? -hp + 0.24f : hp + 0.004f, y - 0.24f, y, -0.02f, 0.018f, t, 0.01f, Mason.L | Mason.R | Mason.Dn); if (det == 3 && i < 4) Orb(new Vector3(s * (hp - 0.13f), y + 0.085f, B / 2), 0.10f, t); }
                        else if (h < hp - 0.01f) for (int s = -1; s <= 1; s += 2) m.Quad(new Vector3(s * hp, y, B), new Vector3(s * hp, y, 0), new Vector3(s * h, y, 0), new Vector3(s * h, y, B), Upw, t);
                    }
                    Pediment(E + tall, 0.62f, p.I(2), t, B); if (det > 1) Orb(new Vector3(0, E + tall + (0.62f * 0.55f) + 0.14f, B / 2), 0.13f, t); beam = E + tall - 0.36f; break;
                case Gable.Neck:
                {
                    var r = Rim(line, det == 0 ? 0 : 1); if (det > 0) for (int s = -1; s <= 1; s += 2) { var q = new List<Vector2>(); foreach (var v in r) q.Add(new Vector2(v.x * s, v.y)); Claw(q, s, nw, E, hw, t, B, ref p); }
                    Sidewalls(line, c.wall, B); if (det > 1) for (int s = -1; s <= 1; s += 2) { float y0 = r[r.Count - 1].y - 0.05f; m.Box(s < 0 ? -nw - 0.01f : nw - 0.24f, s < 0 ? -nw + 0.24f : nw + 0.01f, y0, E + tall - 0.02f, -0.02f, 0.045f, t, 0.012f, Mason.L | Mason.R); }
                    m.Box(-nw - 0.05f, nw + 0.05f, E + tall, E + tall + 0.26f, B, 0.07f, t, det == 3 ? 0.01f : 0, Mason.All | Mason.Bk); Pediment(E + tall + 0.26f, nw + 0.05f, p.I(2), t, B); beam = E + tall - 0.34f; if (det > 1 && hw - nw > 1.25f && p.P(0.5f)) for (int s = -1; s <= 1; s += 2) Ox(new Vector3(s * (nw + (hw - nw) * 0.42f), E - 0.02f, 0), t); break;
                }
                case Gable.Bell:
                {
                    if (det > 0) { for (int s = -1; s <= 1; s += 2) { var q = new List<Vector2>(); for (int i = 1; i < line.Count; i++) q.Add(new Vector2(s * (line[i].h - 0.04f), line[i].y)); q[q.Count - 1] = new Vector2(s * 0.3f, E + tall); m.Curl(q, 0.24f, 0.2f, B - 0.02f, 0.05f, t, -1, true); if (det > 1) { Volute(new Vector2(s * (hw - 0.36f), E + 0.26f), 0.24f, s, t); } } m.Box(-hw, hw, E - 0.10f, E + 0.02f, -0.02f, 0.05f, t, 0.01f); } else Sidewalls(line, c.wall, B);
                    Pediment(E + tall, 0.60f, 1, t, B); if (det > 1) { Shell(new Vector3(0, E + tall - 0.30f, 0.045f), 0.26f, t); } beam = E + tall - 0.85f; break;
                }
                case Gable.Spout: case Gable.Ware:
                {
                    Sidewalls(line, c.wall, B); if (det > 0) { var a = line[2]; var q = line[3]; for (int s = -1; s <= 1; s += 2) { var path = s < 0 ? new List<Vector3> { new Vector3(-a.h, a.y, 0), new Vector3(-q.h, q.y, 0) } : new List<Vector3> { new Vector3(q.h, q.y, 0), new Vector3(a.h, a.y, 0) }; m.Run(path, Out, Mason.Cut(0, B - 0.04f, 0.075f, B - 0.04f, 0.075f, 0.045f, 0.02f, 0.045f, -0.13f, 0.03f, -0.13f, 0), t); m.Box(s < 0 ? -hw - 0.005f : a.h - 0.06f, s < 0 ? -a.h + 0.06f : hw + 0.005f, a.y - 0.14f, a.y + 0.09f, B - 0.04f, 0.06f, t, det == 3 ? 0.014f : 0, Mason.All | Mason.Bk); if (det > 1) Orb(new Vector3(s * (hw - 0.14f), a.y + 0.09f, B / 2), 0.1f, t); } m.Box(-0.57f, 0.57f, E + tall, E + tall + 0.12f, B - 0.05f, 0.08f, t, 0.02f, Mason.All | Mason.Bk); m.Box(-0.40f, 0.40f, E + tall + 0.12f, E + tall + 0.2f, B + 0.03f, 0.0f, t, 0.02f, Mason.All | Mason.Bk); }
                    beam = E + tall - 0.42f; break;
                }
                default: Entablature(f, c, ref p); break;
            }
            if (beam > 0 && det > 0) Beam(new Vector3(0, Mathf.Max(beam, loft.y1 + 0.30f), 0), f.gable == Gable.Ware ? 1.35f : 1.05f, c, ref p);
        }
        static List<Vector2> Rim(List<(float y, float h)> line, int from) { var r = new List<Vector2>(); for (int i = from; i < line.Count - 1; i++) r.Add(new Vector2(line[i].h, line[i].y)); return r; }
        void Sidewalls(List<(float y, float h)> line, in Stuff s, float B)
        {
            { var (y, h) = line[line.Count - 1]; m.Quad(new Vector3(-h, y, B), new Vector3(h, y, B), new Vector3(h, y, 0), new Vector3(-h, y, 0), Upw, s); }
            for (int i = 1; i < line.Count; i++) { var (y, h) = line[i]; var (yp, hp) = line[i - 1]; var d = new Vector2(h - hp, y - yp); if (d.sqrMagnitude < 1e-6f) continue; for (int e = -1; e <= 1; e += 2) m.Quad(new Vector3(e * hp, yp, B), new Vector3(e * h, y, B), new Vector3(e * h, y, 0), new Vector3(e * hp, yp, 0), new Vector3(e * d.y, -d.x, 0).normalized, s); }
        }
        /// <summary>The carved stone that fills the corner between a neck and its shoulders: a long scroll with a curl at each end, leaves and fruit.</summary>
        void Claw(List<Vector2> q, int s, float nw, float E, float hw, in Stuff t, float B, ref Dice p)
        {
            m.Curl(q, 0.15f, 0.13f, B - 0.03f, 0.075f, t, -1, true); if (det < 2) return;
            var fill = new List<(float, float, float)>(); for (int i = 0; i < q.Count; i++) { float x = Mathf.Abs(q[i].x) - 0.05f; if (x > nw + 0.02f) fill.Add(s > 0 ? (q[i].y, nw - 0.02f, x) : (q[i].y, -x, -nw + 0.02f)); } if (fill.Count > 1) m.Wall(fill, 0.014f, null, t.Dark(0.96f)); float hc = q[q.Count - 1].y - E; float R = Mathf.Min(0.32f, (hw - nw) * 0.24f); Volute(new Vector2(s * (hw - 0.10f - R * 1.15f), E + R * 1.12f), R, s, t); Volute(new Vector2(s * (nw + 0.17f), E + hc * 0.93f), 0.15f, -s, t); if (det < 3) return;
            // a swag of leaves and fruit down the middle of it
            for (int i = 0; i < 8; i++) { float u = i / 7f, x = nw + 0.17f + (hw - nw - 0.9f) * 0.42f * u * u, y = E + hc * (0.80f - 0.60f * u); m.Ball(new Vector3(s * (x + dice.R(-0.03f, 0.03f)), y, 0.045f), 0.046f + 0.026f * Mathf.Sin(u * Mathf.PI), t, 8, 5); for (int l = -1; l <= 1; l += 2) m.Leaf(new Vector3(s * x, y, 0.03f), new Vector3(l * 0.9f, -0.35f, 0.15f).normalized, Out, 0.15f, 0.045f, t); }
        }
        /// <summary>A stone scroll curled up on the wall, with a button at its heart.</summary>
        void Volute(Vector2 c, float r, int s, in Stuff t)
        {
            int n = det == 3 ? 26 : 12; var q = new List<Vector2>(); for (int i = 0; i <= n; i++) { float u = i / (float)n, a = u * 11f, k = r * Mathf.Pow(1 - u * 0.86f, 1.15f); q.Add(c + new Vector2(s * Mathf.Cos(a - 0.6f) * k, Mathf.Sin(a - 0.6f) * k)); } m.Curl(q, r * 0.34f, r * 0.13f, -0.005f, 0.085f, t, -1, true); m.Ball(new Vector3(c.x, c.y, 0.06f), r * 0.2f, t, 8, 5);
        }
        void Orb(Vector3 p, float r, in Stuff t) { if (det < 2) return; m.Turned(p, Mason.Cut(r * 0.9f, 0, r * 0.9f, r * 0.25f, r * 0.45f, r * 0.45f, r * 0.4f, r * 0.8f, r * 0.75f, r * 1.1f, r, r * 1.6f, r * 0.8f, r * 2.2f, r * 0.35f, r * 2.55f, 0, r * 2.65f), det == 3 ? 14 : 8, t); }
        /// <summary>A round window in a wreath of stone.</summary>
        void Ox(Vector3 c, in Stuff t)
        {
            c.y -= 0.55f; int n = det == 3 ? 22 : 12; float rx = 0.21f, ry = 0.28f; var e = new List<Vector3>(); for (int i = 0; i < n; i++) { float a = -i / (float)n * Mathf.PI * 2; e.Add(new Vector3(c.x + Mathf.Cos(a) * rx, c.y + Mathf.Sin(a) * ry, 0)); } m.Run(e, Out, Mason.Cut(0.12f, 0, 0.11f, 0.035f, 0.06f, 0.05f, 0.015f, 0.035f, 0, 0.004f), t, false, true);
            for (int i = 0; i < n; i++) { var a = e[i]; var q = e[(i + 1) % n]; Vector2 U(Vector3 v) => new Vector2((v.x - c.x) / rx * 0.5f + 0.5f, (v.y - c.y) / ry * 0.5f + 0.5f); var z = Out * 0.006f; m.Quad(new Vector3(c.x, c.y, 0.006f), a + z, q + z, new Vector3(c.x, c.y, 0.006f), Out, Out, Out, Out, new Vector2(0.5f, 0.5f), U(a), U(q), new Vector2(0.5f, 0.5f), new Stuff(White.c, Stuff.Glass, 1 | 1 << 3, 17)); }
            m.Box(c.x - 0.012f, c.x + 0.012f, c.y - ry, c.y + ry, 0.006f, 0.022f, White, 0, Mason.L | Mason.R); m.Box(c.x - rx, c.x + rx, c.y - 0.012f, c.y + 0.012f, 0.006f, 0.0215f, White, 0, Mason.Up | Mason.Dn);
        }
        void Shell(Vector3 c, float r, in Stuff t) { int n = det == 3 ? 9 : 5; for (int i = 0; i < n; i++) { float a = Mathf.Lerp(0.12f, Mathf.PI - 0.12f, i / (n - 1f)); var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a)); m.Curl(new[] { (Vector2)c + d * r * 0.1f, (Vector2)c + d * r * 0.55f, (Vector2)c + d * r }, r * 0.08f, r * 0.34f, c.z - 0.03f, c.z + 0.02f, t); } m.Ball(c + Out * 0.005f, r * 0.2f, t, 8, 5); }
        /// <summary>A small gable on top of a gable: 0 three-cornered, 1 round. y: its foot, h: half its width.</summary>
        void Pediment(float y, float h, int kind, in Stuff t, float B)
        {
            float up = h * (kind == 0 ? 0.52f : 0.46f); var p = new List<Vector3>(); if (kind == 0) { p.Add(new Vector3(-h, y, 0)); p.Add(new Vector3(0, y + up, 0)); p.Add(new Vector3(h, y, 0)); } else { int n = det == 3 ? 14 : det == 0 ? 4 : 7; float R = (h * h + up * up) / (2 * up), a = Mathf.Asin(Mathf.Min(1, h / R)); for (int i = 0; i <= n; i++) { float q = Mathf.Lerp(-a, a, i / (float)n); p.Add(new Vector3(Mathf.Sin(q) * R, y + up - R + Mathf.Cos(q) * R, 0)); } }
            for (int i = 0; i + 1 < p.Count; i++) { m.Quad(new Vector3(p[i].x, y, 0.01f), p[i] + Out * 0.01f, p[i + 1] + Out * 0.01f, new Vector3(p[i + 1].x, y, 0.01f), Out, t.Dark(0.95f)); m.Quad(new Vector3(p[i].x, y, B), p[i] + Out * B, p[i + 1] + Out * B, new Vector3(p[i + 1].x, y, B), Vector3.back, t.Dark(0.9f)); }
            if (det > 1) { m.Run(p, Out, Mason.Cut(0, B - 0.04f, 0.115f, B - 0.04f, 0.115f, 0.15f, 0.105f, 0.155f, 0.075f, 0.15f, 0.045f, 0.12f, 0.035f, 0.06f, 0.012f, 0.05f, 0, 0.01f), t); m.Cornice(-h - 0.01f, h + 0.01f, y - 0.10f, 0.01f, Mason.Ledge(0.10f, 0.12f), t, -B, -B); } else m.Run(p, Out, Mason.Cut(0, B, 0.1f, B, 0.1f, 0.15f, 0, 0.12f, 0, 0.01f), t);
            if (det == 3) { if (kind == 1) Shell(new Vector3(0, y + 0.03f, 0.03f), up * 0.72f, t); else { m.Ball(new Vector3(0, y + up * 0.36f, 0.02f), up * 0.2f, t, 10, 6); for (int s = -1; s <= 1; s += 2) m.Curl(new[] { new Vector2(s * up * 0.26f, y + up * 0.30f), new Vector2(s * up * 0.6f, y + up * 0.44f), new Vector2(s * up * 0.95f, y + up * 0.16f), new Vector2(s * up * 1.25f, y + up * 0.14f) }, 0.05f, 0.015f, 0.005f, 0.035f, t); } }
        }
        /// <summary>The beam furniture is hauled up by: painted wood, a wheel and a hook, sometimes a rope.</summary>
        void Beam(Vector3 p, float reach, in Paint c, ref Dice d)
        {
            var w = d.P(0.5f) ? White : S("4A3A30", Stuff.Wood); m.Box(p.x - 0.075f, p.x + 0.075f, p.y, p.y + 0.19f, -0.02f, reach, w, det > 1 ? 0.012f : 0); if (det < 2) return; m.Box(p.x - 0.10f, p.x + 0.10f, p.y + 0.19f, p.y + 0.215f, 0, reach + 0.03f, Lead, 0.005f); var was = m.Here; float z = reach - 0.16f, y = p.y - 0.12f; m.Box(p.x - 0.03f, p.x + 0.03f, y - 0.03f, p.y, z - 0.012f, z + 0.012f, Iron, 0.003f);
            m.Onto(new Vector3(p.x - 0.02f, y, z), new Vector3(0, 0, 1), Rt); m.Turned(Vector3.zero, Mason.Cut(0.0f, 0, 0.066f, 0, 0.07f, 0.006f, 0.054f, 0.014f, 0.054f, 0.026f, 0.07f, 0.034f, 0.066f, 0.04f, 0, 0.04f), 12, Iron); m.Here = was; float drop = d.P(0.25f) ? d.R(1.2f, 3.2f) : 0.22f; if (drop > 0.5f) m.Bar(new Vector3(p.x, y - 0.06f, z + 0.06f), new Vector3(p.x, y - drop, z + 0.06f), 0.011f, 5, Rope); var h = new List<Vector3>(); float hy = drop > 0.5f ? y - drop : y - 0.07f, hz = drop > 0.5f ? z + 0.06f : z; for (int i = 0; i <= 9; i++) { float a = i / 9f * 4.1f; h.Add(new Vector3(p.x, hy - 0.10f - 0.045f * Mathf.Sin(a) - (i == 0 ? -0.10f : 0), hz + 0.045f - 0.045f * Mathf.Cos(a) - 0.0f)); } m.Bar(h, 0.010f, 5, Iron);
        }
        /// <summary>The straight kind: a deep wooden cornice on brackets right across, and a window in the roof behind it.</summary>
        void Entablature(Front f, in Paint c, ref Dice p)
        {
            float hw = f.w / 2, E = f.e, top = E + 0.86f; var t = White; m.Box(-hw, hw, E, top, -0.34f, -0.001f, t, 0, Mason.L | Mason.R | Mason.Up | Mason.Bk); m.Box(-hw, hw, E, E + 0.16f, 0, 0.05f, t, det == 3 ? 0.008f : 0, Mason.All); m.Box(-hw, hw, E + 0.16f, E + 0.52f, 0, 0.03f, t, 0, 0); if (det == 0) { m.Box(-hw, hw, E + 0.5f, top, -0.1f, 0.42f, t, 0, Mason.All); return; }
            int n = Mathf.Max(2, Mathf.RoundToInt(f.w / 1.25f)); for (int i = 0; i <= n; i++) { float x = Mathf.Lerp(-hw + 0.16f, hw - 0.16f, i / (float)n); Console(x, E + 0.55f, 0.15f, 0.40f, 0.30f, t); if (i < n && det > 1) { float x1 = Mathf.Lerp(-hw + 0.16f, hw - 0.16f, (i + 1f) / n); var h = new Hole(x + 0.16f, x1 - 0.16f, E + 0.21f, E + 0.47f); if (i % 2 == 1 && n % 2 == 1 && f.gable == Gable.Cornice && h.W > 0.5f) { m.Run(h.Edge(2, 0, 0.03f, true), Out, Mason.Cut(0.03f, 0, 0.03f, 0.015f, 0, 0.015f, 0, 0.004f), t, false, true); m.Quad(new Vector3(h.x0, h.y0, 0.034f), new Vector3(h.x0, h.y1, 0.034f), new Vector3(h.x1, h.y1, 0.034f), new Vector3(h.x1, h.y0, 0.034f), Out, Out, Out, Out, Vector2.zero, new Vector2(0, 1), new Vector2(3, 1), new Vector2(3, 0), new Stuff(t.c, Stuff.Glass, 3 | 1 << 3, 33)); } else m.Run(h.Edge(2, 0, 0.03f, true), Out, Mason.Cut(0.026f, 0, 0.022f, 0.012f, 0.006f, 0.012f, 0, 0), t, false, true); } }
            m.Cornice(-hw, hw, E + 0.52f, 0.03f, det == 3 ? Mason.Cut(0, 0, 0.05f, 0, 0.05f, 0.05f, 0.08f, 0.07f, 0.30f, 0.07f, 0.30f, 0.16f, 0.33f, 0.18f, 0.37f, 0.25f, 0.43f, 0.30f, 0.43f, 0.345f, -0.35f, 0.36f) : Mason.Cut(0, 0, 0.30f, 0.07f, 0.30f, 0.17f, 0.43f, 0.3f, 0.43f, 0.345f, -0.35f, 0.36f), t, 0.35f, 0.35f);
            if (det == 3) for (float x = -hw + 0.06f; x < hw - 0.05f; x += 0.115f) m.Box(x, x + 0.06f, E + 0.525f, E + 0.585f, 0.03f, 0.135f, t, 0.003f, Mason.L | Mason.R | Mason.Dn);
            if (p.P(0.3f) && f.w > 5) { Pediment(top + 0.04f, Mathf.Min(1.5f, f.w * 0.24f), p.I(2), t, -0.2f); }
        }

        // ------------------------------------------------------------------ roofs, sides and back

        /// <summary>How high the ridge stands over the eaves: as steep as its front gable still hides.</summary>
        static float Ridge(Front f, List<(float y, float h)> line) { float hw = f.w / 2; bool hip = f.gable == Gable.Cornice; float hr = hip ? Mathf.Min(3.1f, f.w * 0.46f) : 9; foreach (var (y, h) in line) if (!hip && h < hw - 0.04f) hr = Mathf.Min(hr, (y - f.e + 0.26f) / (1 - h / hw)); return Mathf.Clamp(hr, 1.1f, f.w * 0.62f); }
        void Roof(Front f, in Paint c, ref Dice p)
        {
            float hw = f.w / 2, E = f.e, D = b.D, z0 = -0.28f, z1 = -D + 0.28f, hr = f.hr; bool hip = f.gable == Gable.Cornice; float ey = E - 0.02f, ry = ey + hr, hx = hw - 0.02f, sl = Mathf.Sqrt(hx * hx + hr * hr); m.lean = 0; float hf = hip ? z0 - Mathf.Min(hr * 0.75f, D * 0.36f) : z0;
            for (int s = -1; s <= 1; s += 2) { var n = new Vector3(s * hr, hx, 0).normalized; m.Quad(new Vector3(s * hx, ey, z0), new Vector3(s * hx, ey, z1), new Vector3(0, ry, z1), new Vector3(0, ry, hf), n, n, n, n, new Vector2(z0, 0), new Vector2(z1, 0), new Vector2(z1, sl), new Vector2(hf, sl), c.roof); }
            if (!hip) m.Tri(new Vector3(-hx, ey, z0 - 0.01f), new Vector3(0, ry, z0 - 0.01f), new Vector3(hx, ey, z0 - 0.01f), Out, c.wall.Dark(0.8f));
            if (hip) { float run = z0 - hf; var n = new Vector3(0, run, hr).normalized; float s2 = Mathf.Sqrt(run * run + hr * hr); m.Tri(new Vector3(-hx, ey, z0), new Vector3(0, ry, hf), new Vector3(hx, ey, z0), n, c.roof); if (det > 0) Dormer(f, c, ey, hr, z0, hf, ref p); }
            if (det == 0) { Chimney(new Vector3(-hw + 0.4f, ey + 0.3f, z1 * 0.42f), ry + 0.85f, c, 1); return; }
            if (det > 1) { var cap = Clay; if (c.roof.skin != Stuff.Pantile || c.roof.c.r < 120) cap = c.roof.As(Stuff.Plaster); int n = Mathf.RoundToInt((hf - z1) / 0.36f); for (int i = 0; i < n && det == 3; i++) { float a = Mathf.Lerp(hf, z1, i / (float)n), e = Mathf.Lerp(hf, z1, (i + 1.12f) / n); m.Bar(new[] { new Vector3(0, ry - 0.02f, a), new Vector3(0, ry - 0.005f, e) }, 0.093f, 9, cap, true, -1, 1, 0.107f); } if (det == 2) m.Bar(new Vector3(0, ry - 0.01f, hf), new Vector3(0, ry - 0.01f, z1), 0.10f, 6, cap); }
            for (int s = -1; s <= 1; s += 2) m.Box(s < 0 ? -hw + 0.004f : hw - 0.16f, s < 0 ? -hw + 0.16f : hw - 0.004f, ey - 0.05f, ey + 0.06f, z1, z0, Lead, 0, Mason.All);
            Chimney(new Vector3(-hw + 0.40f, ey + 0.2f, z1 * p.R(0.35f, 0.5f)), ry + p.R(0.6f, 1f), c, 1 + p.I(3)); if (f.w > 5.5f) Chimney(new Vector3(hw - 0.40f, ey + 0.2f, z1 * p.R(0.6f, 0.75f)), ry + p.R(0.4f, 0.9f), c, 1 + p.I(2));
            // a skylight or two in the slope
            if (det > 1) for (int i = 0; i < 2; i++) { int s = i == 0 ? 1 : -1; if (p.P(0.45f)) continue; float u = p.R(0.35f, 0.55f), z = z1 * p.R(0.3f, 0.7f); var was = m.Here; m.Onto(new Vector3(s * hx * (1 - u), ey + hr * u, z), new Vector3(0, 0, -s), new Vector3(-s * hx, hr, 0)); m.Box(-0.42f, 0.42f, -0.55f, 0.55f, -0.02f, 0.07f, Lead, 0.01f); m.Quad(new Vector3(-0.34f, -0.47f, 0.075f), new Vector3(-0.34f, 0.47f, 0.075f), new Vector3(0.34f, 0.47f, 0.075f), new Vector3(0.34f, -0.47f, 0.075f), Out, Out, Out, Out, Vector2.zero, new Vector2(0, 2), new Vector2(1, 2), new Vector2(1, 0), new Stuff(Lead.c, Stuff.Glass, 1 | 2 << 3, (byte)(1 + p.I(200)))); m.Here = was; }
        }
        void Chimney(Vector3 at, float top, in Paint c, int pots)
        {
            float w = 0.27f, d = 0.22f + pots * 0.14f; var br = c.painted ? S("A8604A", Stuff.Brick, 150) : c.wall; m.Box(at.x - w, at.x + w, at.y, top, at.z - d, at.z + d, br, 0, Mason.L | Mason.R | Mason.Bk | (det == 0 ? Mason.Up : 0)); if (det == 0) return; m.Box(at.x - w - 0.05f, at.x + w + 0.05f, top - 0.16f, top, at.z - d - 0.05f, at.z + d + 0.05f, br.Dark(0.94f), 0.01f, Mason.All | Mason.Bk); m.Box(at.x - w - 0.02f, at.x + w + 0.02f, top, top + 0.06f, at.z - d - 0.02f, at.z + d + 0.02f, Cream, 0.015f, Mason.All | Mason.Bk);
            for (int i = 0; i < pots; i++) { var q = new Vector3(at.x, top + 0.06f, at.z + (i - (pots - 1) / 2f) * 0.29f); m.Turned(q, det == 1 ? Mason.Cut(0.095f, 0, 0.08f, 0.3f, 0.095f, 0.38f, 0, 0.381f) : Mason.Cut(0.10f, 0, 0.085f, 0.06f, 0.075f, 0.30f, 0.10f, 0.33f, 0.10f, 0.38f, 0.075f, 0.385f, 0.065f, 0.3f), det == 3 ? 12 : 5, Clay); if (det > 1) m.Turned(q + Upw * 0.3f, Mason.Cut(0.07f, 0, 0, 0.001f), 6, S("1A1614", Stuff.Plaster)); }
        }
        void Dormer(Front f, in Paint c, float ey, float hr, float z0, float hf, ref Dice p)
        {
            float run = z0 - hf, zf = z0 - 0.32f, yb = ey + hr * 0.32f / run + 0.02f, w = 0.68f, h = Mathf.Min(1.5f, hr - hr * 0.32f / run - 0.75f); if (h < 0.75f) return; float Z(float y) => z0 - (y - ey) / hr * run; var was = m.Here; m.Onto(new Vector3(0, 0, zf), Rt, Upw); float bx = w + 0.1f; float yt = yb + h;
            m.Box(-bx, bx, yb - 0.15f, yt + 0.12f, -0.02f, 0.0f, White, 0, 0); for (int s = -1; s <= 1; s += 2) m.Box(s < 0 ? -bx : bx - 0.14f, s < 0 ? -bx + 0.14f : bx, yb - 0.1f, yt, 0, 0.05f, White, det == 3 ? 0.01f : 0, Mason.L | Mason.R); var g = new Hole(-w + 0.06f, w - 0.06f, yb + 0.05f, yt - 0.05f); var k = new Look { cols = 4, up = 2, down = 0 , sash = White, frame = White }; m.Quad(new Vector3(g.x0, g.y0, 0.008f), new Vector3(g.x0, g.y1, 0.008f), new Vector3(g.x1, g.y1, 0.008f), new Vector3(g.x1, g.y0, 0.008f), Out, Out, Out, Out, Vector2.zero, new Vector2(0, 3), new Vector2(4, 3), new Vector2(4, 0), new Stuff(White.c, Stuff.Glass, 4 | 3 << 3, 41)); if (det > 1) m.Band(g.Edge(2, 0, 0, true), 0.05f, 0.03f, White, 0.006f);
            m.Box(-bx - 0.05f, bx + 0.05f, yt, yt + 0.14f, 0, 0.07f, White, det == 3 ? 0.01f : 0); Pediment(yt + 0.16f, bx + 0.05f, p.I(2), White, -0.05f); m.Here = was; float yr = yt + 0.14f, up = (bx + 0.05f) * 0.5f;
            for (int s = -1; s <= 1; s += 2) { m.Tri(new Vector3(s * bx, yb - 0.1f, zf), new Vector3(s * bx, yr, zf), new Vector3(s * bx, yr, Z(yr)), new Vector3(s, 0, 0), Lead); m.Tri(new Vector3(s * bx, yb - 0.1f, zf), new Vector3(s * bx, yr, Z(yr)), new Vector3(s * bx, yb - 0.1f, Z(yb - 0.1f)), new Vector3(s, 0, 0), Lead); var n = new Vector3(s * up, bx, 0).normalized; m.Quad(new Vector3(s * (bx + 0.06f), yr, zf + 0.06f), new Vector3(0, yr + up, zf + 0.06f), new Vector3(0, yr + up, Z(yr + up)), new Vector3(s * (bx + 0.06f), yr, Z(yr)), n, c.roof); }
            Beam(new Vector3(0, yt - 0.06f + 0.22f, zf), 1.25f - zf, c, ref p);
        }
        void Sides(Front f, in Paint c, float hidL, float hidR, ref Dice p)
        {
            float D = b.D, hw = f.w / 2, E = f.e, ln = f.lean; for (int s = -1; s <= 1; s += 2)
            {
                float hid = s < 0 ? hidL : hidR, lo = hid <= 0.5f ? 0 : Mathf.Max(0, hid - 1.2f); bool left = s < 0; m.Face(new Vector3(-f.cx - s * hw, 0, 0), left ? 1 : 3); float X(float y) => D / 2 + ln * y; if (lo < E)
                {
                    var e = left ? new List<(float, float, float)> { (lo, -D / 2, X(lo)), (E, -D / 2, X(E)) } : new List<(float, float, float)> { (lo, -X(lo), D / 2), (E, -X(E), D / 2) }; var holes = new List<Hole>(); bool open = lo == 0 && det > 0;
                    if (open) { var k = new Look { frame = c.frame, sash = c.sash, wall = c.wall, sill = c.sill, head = c.trim, cols = 2, up = 2, down = 2, meet = 0.5f, top = 0 }; var q = new Dice(f.seed + 900 + s); for (int i = 0; i < f.n; i++) for (int a = -1; a <= 1; a += 2) if (q.P(0.62f)) { float x = a * D * 0.21f + (left ? 0.3f : -0.3f); holes.Add(new Hole(x - 0.48f, x + 0.48f, f.lv[i] + 0.7f, f.lv[i + 1] - 0.5f)); } m.Wall(e, 0, det > 1 ? holes : null, c.wall, f.hb); int j = 0; foreach (var h in holes) { var r = new Dice(f.seed + 33 * ++j + s); Window(h, k, r.Id(), new Hole(h.x0 - 1.2f, h.x1 + 1.2f, h.y0 - 0.7f, h.y0 + 2.2f), (byte)r.Of(Upst), r.Of(VeilUp), r.P(0.2f) ? 1 : 0); } for (int i = 1; i <= f.n; i++) Anchor(0, f.lv[i] - 0.1f, 0, 1.1f); m.Box(-D / 2, D / 2, 0, f.hb, 0, 0.03f, c.foot, 0, Mason.Up); if (q.P(0.5f)) Climber(left ? D * 0.36f : -D * 0.36f, 0, Mathf.Min(E - 1.5f, 8), 2.2f, 0, holes); }
                    else m.Wall(e, 0, null, c.wall);
                }
                lo = Mathf.Min(lo, E); if (lo > 0) { float q = 0.5f; var e = left ? new List<(float, float, float)> { (0, D / 2 - q, X(0)), (lo, D / 2 - q, X(lo)) } : new List<(float, float, float)> { (0, -X(0), -D / 2 + q), (lo, -X(lo), -D / 2 + q) }; m.Wall(e, 0.0f, null, c.wall); }
            }
        }
        void Behind(Front f, in Paint c, in Look k, ref Dice p)
        {
            float hw = f.w / 2, E = f.e, D = b.D, hr = f.hr; m.Face(new Vector3(-f.cx, 0, -D / 2), 2); if (hid[2] >= E) return; int n = f.w < 5 ? 2 : 3; float pitch = (f.w - 0.8f) / n; var holes = new List<Hole>(); var q = new Dice(f.seed + 400); int dr = q.I(n); var edge = new List<(float, float, float)> { (0, -hw, hw), (E, -hw, hw), (E + hr, -0.12f, 0.12f) };
            for (int i = 0; i < f.n; i++) for (int a = 0; a < n; a++) { float x = -hw + 0.4f + pitch * (a + 0.5f); if (i == 0 && a == dr) { holes.Add(new Hole(x - 0.5f, x + 0.5f, f.hb, f.hb + 2.35f)); continue; } if (i > 0 && q.P(0.15f)) continue; holes.Add(new Hole(x - 0.46f, x + 0.46f, f.lv[i] + 0.75f, f.lv[i + 1] - 0.45f)); } if (hr > 2) holes.Add(new Hole(-0.35f, 0.35f, E + 0.3f, E + 1.2f));
            m.Wall(edge, 0, det > 1 ? holes : null, c.wall, f.hb); m.Box(-hw, hw, 0, f.hb, 0, 0.02f, c.foot, 0, 0); var kk = new Look { frame = c.frame, sash = c.sash, wall = c.wall, sill = c.sill, head = c.trim, cols = 2, up = 2, down = 1, meet = 0.45f, top = 0 }; int j = 0; foreach (var h in holes) { j++; if (h.y0 == f.hb) { Door(h, 2, c.door, kk, 5); if (det > 0) Steps(h.Cx, 1.3f, f.hb - 0.02f, 0.4f, Blue); continue; } var r = new Dice(f.seed + 57 * j); Window(h, kk, r.Id(), new Hole(h.x0 - 1.1f, h.x1 + 1.1f, h.y0 - 0.75f, h.y0 + 2.1f), (byte)r.Of(Upst), r.Of(VeilUp), 0); }
            { var path = new List<Vector3> { new Vector3(-hw, E, 0), new Vector3(-0.12f, E + hr, 0), new Vector3(0.12f, E + hr, 0), new Vector3(hw, E, 0) }; m.Run(path, Out, Mason.Cut(-0.06f, -0.31f, 0.09f, -0.31f, 0.09f, 0.03f, 0, 0.03f), c.trim); if (det > 0) Pipe(hw - 0.08f, E, 0.06f); }
        }
    }
}
