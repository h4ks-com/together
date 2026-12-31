using System;
using System.Collections.Generic;
using System.Linq;
using Together.Build;
using UnityEngine;

namespace Together.Town
{
    /// <summary>
    /// What a carpenter and a mason put into the Shorefolk's houses: joists under the floors, rafters, collars and a ridge under the
    /// roof with lime between them, chimney breasts with their hearths, the baker's oven, and doors of planks. Worked in the house's frame, off the game's own thread; what stands in the way comes back as boxes, what burns as fires.
    /// </summary>
    public partial class ShoreHouse
    {
        /// <summary>A fire that burns: where (in the building's own space), which way it looks, how wide its hearth is.</summary>
        public struct Fire { public Vector3 at, look; public float wide; }
        public sealed class Timbers { public Mason m; public List<Bounds> solid = new List<Bounds>(); public List<Fire> fires = new List<Fire>(); public List<Climb> climbs = new List<Climb>(); public List<Glim> lamps = new List<Glim>(); }

        /// <summary>Everything of wood, brick and lime inside a house that its floor plan doesn't make.</summary>
        public static Timbers Carpentry(TownPlan.Building b, Within w)
        {
            if (Round(b)) return RoundCarpentry(b, w); var t = new Timbers { m = new Mason() }; var h = new ShoreHouse(b, 3, null, t.m) { beneath = w.over }; t.m.coat = 255; h.Roofs(w); h.Joists(w); foreach (var q in w.hearths) h.Chimney(q, w, t); return t;
        }
        static readonly Stuff LimeWash = S("EFE6D4", Stuff.Plaster), Sooty = S("574B48", Stuff.Brick, 90), Joist = S("8F745F", Stuff.Wood), Rafter = S("957A64", Stuff.Wood), Warm = S("C7A07A", Stuff.Boards), Ash = S("A59C95", Stuff.Plaster);
        bool RidgeAcross => b.kind == "gable";
        /// <summary>The roof's underside at a place given along its ridge and across it.</summary>
        float Over(float along, float across) => RidgeAcross ? beneath(across, along) : beneath(along, across);
        Vector3 Pa(float along, float across, float z) => RidgeAcross ? P(across, along, z) : P(along, across, z);

        // ------------------------------------------------------------------ under the roof

        void Roofs(Within w)
        {
            // (later on the ceiling under the roof is smooth: no rafters to be seen, except where a hall or a shed shows them)
            bool rough = b.kind is "boathouse", plain = !Old && b.kind is not ("boathouse" or "long" or "smithy" or "cartshed"); foreach (var r in w.plan.rooms)
            {
                if (!r.Open) continue; var st = w.plan.StoreyOf(r.storey); Home(); float a0 = RidgeAcross ? r.y0 : r.x0, a1 = RidgeAcross ? r.y1 : r.x1, c0 = RidgeAcross ? r.x0 : r.y0, c1 = RidgeAcross ? r.x1 : r.y1;
                // the lime (or the boards) between the rafters
                var cs = new List<float> { c0, c1 }; if (c0 < -0.05f && c1 > 0.05f) cs.Add(0); for (float c = Mathf.Ceil(c0 / 0.55f) * 0.55f; c < c1; c += 0.55f) if (Mathf.Abs(c) > 0.2f && c > c0 + 0.1f && c < c1 - 0.1f) cs.Add(c); foreach (float e in w.foldY) if (e > c0 + 0.01f && e < c1 - 0.01f) cs.Add(e); cs.Sort(); int n = Mathf.Max(1, Mathf.CeilToInt((a1 - a0) / 0.6f)); var al = new List<float>(); for (int i = 0; i <= n; i++) al.Add(Mathf.Lerp(a0, a1, i / (float)n)); foreach (float e in w.foldX) if (e > a0 + 0.01f && e < a1 - 0.01f) al.Add(e); al.Sort(); var lime = rough ? Warm : Old ? LimeWash : S("F5F2EA", Stuff.Plaster);
                for (int i = 0; i + 1 < al.Count; i++) for (int j = 0; j + 1 < cs.Count; j++)
                {
                    float p = al[i], q = al[i + 1], u = cs[j], v = cs[j + 1]; if (q - p < 0.002f || v - u < 0.002f) continue; m.Free(Pa(p, u, Over(p, u)), Pa(q, u, Over(q, u)), Pa(q, v, Over(q, v)), Pa(p, v, Over(p, v)), Vector3.down, lime, Mathf.Lerp(0.98f, 0.84f, Mathf.InverseLerp(2.6f, 0.2f, Mathf.Abs((u + v) / 2))));
                }
                if (plain) continue;
                // rafters, in pairs
                float top = Over((a0 + a1) / 2, Mathf.Clamp(0, c0, c1)), floor = st.z; int k = Mathf.Max(1, Mathf.RoundToInt((a1 - a0 - 0.3f) / 0.92f)); for (int i = 0; i <= k; i++)
                {
                    float a = Mathf.Lerp(a0 + PlanDoc.T + 0.06f, a1 - PlanDoc.T - 0.06f, i / (float)k); for (int s = -1; s <= 1; s += 2)
                    {
                        float from = s < 0 ? c0 + 0.03f : c1 - 0.03f, to = s < 0 ? Mathf.Min(c1, -0.03f) : Mathf.Max(c0, 0.03f); if (s < 0 ? from > to - 0.2f : from < to + 0.2f) continue; int cut = Thatched ? 5 : 1;
                        for (int j = 0; j < cut; j++) { float u = Mathf.Lerp(from, to, j / (float)cut), v = Mathf.Lerp(from, to, (j + 1f) / cut); Beam(Pa(a, u, Over(a, u) - 0.05f), Pa(a, v, Over(a, v) - 0.05f), 0.10f, 0.13f, Rafter, 0.010f); }
                    }
                    // a collar to every second pair where there is the height for it, the tie of the walls in a room as high as the house
                    if (i % 2 == 1 || k < 2 && i == 0)
                    {
                        float zc = floor < 1 && top - floor > 3.6f ? H + 0.02f : floor + 2.12f; if (zc > top - 0.30f || zc < floor + 1.95f) continue; float l = Mathf.Min(0, c1), g = Mathf.Max(0, c0); while (l > c0 && Over(a, l) > zc + 0.02f) l -= 0.05f; while (g < c1 && Over(a, g) > zc + 0.02f) g += 0.05f; l = Mathf.Max(l, c0 + 0.02f); g = Mathf.Min(g, c1 - 0.02f); if (g - l < 0.5f || Chimneyed(w, a, l, g, zc)) continue;
                        bool tie = zc > H - 0.1f && floor < 1; Beam(Pa(a, l, zc), Pa(a, g, zc), tie ? 0.17f : 0.10f, tie ? 0.20f : 0.13f, tie ? Oak : Rafter, 0.012f); if (tie && c0 < 0 && c1 > 0) { Beam(Pa(a, 0, zc), Pa(a, 0, Over(a, 0) - 0.1f), 0.13f, 0.13f, Oak); for (int s = -1; s <= 1; s += 2) { float e = s * 0.62f; Beam(Pa(a, s * 0.05f, zc + 0.55f * (top - zc)), Pa(a, e, zc + 0.08f), 0.09f, 0.09f, Oak); } }
                    }
                }
                // the ridge and, under tiles, a purlin halfway down each slope
                void Along(float c, float down, float wide, float high) { if (c < c0 + 0.05f || c > c1 - 0.05f) return; int cut = Mathf.Max(2, Mathf.CeilToInt((a1 - a0) / 1.6f)); for (int i = 0; i < cut; i++) { float p = Mathf.Lerp(a0, a1, i / (float)cut), q = Mathf.Lerp(a0, a1, (i + 1f) / cut); Beam(Pa(p, c, Over(p, c) - down), Pa(q, c, Over(q, c) - down), high, wide, Oak, 0.014f); } }
                Along(0, 0.15f, 0.12f, 0.20f); float half = (RidgeAcross ? hx : hy) * 0.52f; if (!Thatched) { Along(-half, 0.17f, 0.13f, 0.15f); Along(half, 0.17f, 0.13f, 0.15f); }
            }
        }
        bool Chimneyed(Within w, float along, float c0, float c1, float z) => w.hearths.Any(q => { var f = q.Foot; float lo = RidgeAcross ? f.y0 : f.x0, hi = RidgeAcross ? f.y1 : f.x1; return z > q.z && z < q.top && along > lo - 0.12f && along < hi + 0.12f && (RidgeAcross ? f.x1 > c0 && f.x0 < c1 : f.y1 > c0 && f.y0 < c1); });

        // ------------------------------------------------------------------ under a floor

        void Joists(Within w)
        {
            var d = w.plan; for (int si = 0; si + 1 < d.storeys.Count; si++)
            {
                var st = d.storeys[si]; if (!d.storeys[si + 1].thin) continue; float zt = st.z + st.h + 0.002f; var holes = d.HolesInFloor(d.storeys[si + 1].id);
                foreach (var r in d.RoomsOn(st.id))
                {
                    if (r.Bare || r.Outdoor) continue; Home(); const float T = PlanDoc.T; float x0 = r.x0 + T, x1 = r.x1 - T, y0 = r.y0 + T, y1 = r.y1 - T; bool ny = r.W >= r.D; float len = ny ? x1 - x0 : y1 - y0, span = ny ? y1 - y0 : x1 - x0; var gone = holes.Select(q => new PlanDoc.Rect4(q.x0 - 0.06f, q.y0 - 0.06f, q.x1 + 0.06f, q.y1 + 0.06f)).ToList(); gone.AddRange(w.hearths.Where(q => q.z < zt && q.top > zt - 0.3f).Select(q => { var f = q.Foot; return new PlanDoc.Rect4(f.x0 - 0.01f, f.y0 - 0.01f, f.x1 + 0.01f, f.y1 + 0.01f); }));
                    void Lay(PlanDoc.Rect4 q, float deep, in Stuff s) { foreach (var p in PlanDoc.Cut(q, gone)) if (p.x1 - p.x0 > 0.04f && p.y1 - p.y0 > 0.04f && Mathf.Max(p.x1 - p.x0, p.y1 - p.y0) > 0.15f) m.Box(p.x0, p.x1, zt - deep, zt, -p.y1, -p.y0, s, 0.010f, Mason.All | Mason.Bk); }
                    int n = Old ? Mathf.Max(2, Mathf.RoundToInt(len / 0.58f)) : 0; for (int i = 0; i < n; i++) { float a = (ny ? x0 : y0) + len * (i + 0.5f) / n; Lay(ny ? new PlanDoc.Rect4(a - 0.042f, y0, a + 0.042f, y1) : new PlanDoc.Rect4(x0, a - 0.042f, x1, a + 0.042f), 0.105f, Joist.Dark(0.94f + 0.06f * ((i * 5) % 4) / 3f)); }
                    if (span > 3.3f && Old) { float c = ((ny ? y0 + y1 : x0 + x1) / 2); Lay(ny ? new PlanDoc.Rect4(x0, c - 0.09f, x1, c + 0.09f) : new PlanDoc.Rect4(c - 0.09f, y0, c + 0.09f, y1), 0.20f, Oak); }
                    foreach (var q in holes) { if (q.x1 < x0 || q.x0 > x1 || q.y1 < y0 || q.y0 > y1) continue; const float e = 0.09f; foreach (var t in new[] { new PlanDoc.Rect4(q.x0 - e, q.y0 - e, q.x1 + e, q.y0), new PlanDoc.Rect4(q.x0 - e, q.y1, q.x1 + e, q.y1 + e), new PlanDoc.Rect4(q.x0 - e, q.y0, q.x0, q.y1), new PlanDoc.Rect4(q.x1, q.y0, q.x1 + e, q.y1) }) { float ax = Mathf.Max(t.x0, x0), bx = Mathf.Min(t.x1, x1), ay = Mathf.Max(t.y0, y0), by = Mathf.Min(t.y1, y1); if (bx - ax > 0.02f && by - ay > 0.02f) m.Box(ax, bx, zt - 0.13f, zt + 0.09f, -by, -ay, Old ? Oak : White, 0.008f, Mason.All | Mason.Bk); } }
                }
            }
        }

        // ------------------------------------------------------------------ hearths

        static Vector3 Looks(int dir) => dir == 0 ? Vector3.back : dir == 1 ? Vector3.right : dir == 2 ? Vector3.forward : Vector3.left;
        void Chimney(Hearth q, Within w, Timbers t)
        {
            Home(); var o = Looks(q.dir); m.Onto(P(q.x, q.y, q.z), Mason.Cross(Upw, o), Upw); bool roof = q.top > 90; float hw = q.w / 2;
            // how high it goes at a place on it: to the ceiling, or to the slope of the roof
            float Top(float x, float z) { if (!roof) return q.top - q.z; float px = q.x, py = q.y; Vector3 r = Mason.Cross(Upw, o); px += r.x * x + o.x * z; py += -(r.z * x + o.z * z); return Mathf.Max(0.05f, beneath(px, py) - q.z + 0.03f); }
            void Tall(float x0, float x1, float from, float z, in Stuff s, float sides) { int n = roof ? 6 : 1; for (int i = 0; i < n; i++) { float a = Mathf.Lerp(x0, x1, i / (float)n), c = Mathf.Lerp(x0, x1, (i + 1f) / n); float ta = Mathf.Max(from, Top(a, z)), tc = Mathf.Max(from, Top(c, z)); m.Free(new Vector3(a, from, z), new Vector3(a, ta, z), new Vector3(c, tc, z), new Vector3(c, from, z), Out, s); } if (sides <= 0) return; for (int e = -1; e <= 1; e += 2) { float x = e < 0 ? x0 : x1; m.Free(new Vector3(x, from, z), new Vector3(x, Mathf.Max(from, Top(x, z)), z), new Vector3(x, Mathf.Max(from, Top(x, z - sides)), z - sides), new Vector3(x, from, z - sides), new Vector3(e, 0, 0), s, 0.93f); } }
            void Block(float x0, float x1, float y0, float y1, float z0, float z1) { Vector3 a = m.At(new Vector3(x0, y0, z0)), c = m.At(new Vector3(x1, y1, z1)); var bb = new Bounds((a + c) / 2, Vector3.zero); bb.Encapsulate(a); bb.Encapsulate(c); t.solid.Add(bb); }
            Block(-hw, hw, 0, Mathf.Min(roof ? 3f : q.top - q.z, 3f), -q.d, 0); if (q.oven) { Oven(q, Tall, t); return; }
            if (!q.fire) { hw += 0.004f; Tall(-hw, hw, 0, 0.004f, LimeWash, q.d + 0.008f); m.Box(-hw - 0.02f, hw + 0.02f, 0, 0.11f, -q.d - 0.02f, 0.02f, Old ? Pale : White, 0.008f, Mason.All | Mason.Bk); int n = roof ? 6 : 1; for (int i = 0; i < n; i++) { float a = Mathf.Lerp(-hw, hw, i / (float)n), c = Mathf.Lerp(-hw, hw, (i + 1f) / n); float back = -q.d - 0.004f; m.Free(new Vector3(a, 0, back), new Vector3(a, Top(a, back), back), new Vector3(c, Top(c, back), back), new Vector3(c, 0, back), -Out, LimeWash); } return; }      // (its back too: in a loft it may stand free; the lime lies round the bricks of the stack)
            if (!Old) { HearthNow(q, Tall, t); return; }
            var dc = new Dice(b.seed + (int)(q.x * 40) + (int)(q.z * 7)); var body = q.big ? dc.Of(new[] { Fields, Bricks, Flints, Bricks }) : Bricks; float ow = q.big ? Mathf.Min(hw - 0.24f, 0.66f) : 0.37f, oh = q.big ? 1.12f : 0.80f, dp = Mathf.Min(q.d - 0.10f, 0.55f), ml = oh + 0.21f;
            // the jambs, the beam over the fire and its shelf; lime above
            for (int e = -1; e <= 1; e += 2) { float a = e < 0 ? -hw : ow, c = e < 0 ? -ow : hw; m.Box(a, c, 0, oh, -q.d, 0, body, 0.014f); } Tall(-hw, hw, oh, -0.012f, LimeWash, q.d - 0.012f); m.Box(-ow - 0.20f, ow + 0.20f, oh - 0.01f, oh + 0.20f, -0.10f, 0.035f, Oak, 0.016f, Mason.All | Mason.Bk); m.Box(-Mathf.Min(hw, ow + 0.34f), Mathf.Min(hw, ow + 0.34f), ml, ml + 0.05f, -0.03f, 0.19f, Oak, 0.010f, Mason.All | Mason.Bk); for (int e = -1; e <= 1; e += 2) m.Box(e * (ow + 0.10f) - 0.035f, e * (ow + 0.10f) + 0.035f, ml - 0.10f, ml, 0.02f, 0.13f, Oak, 0.008f, Mason.All | Mason.Bk);
            // the box the fire is in: bricks black with it, narrowing back, the flue dark
            float bw = ow * 0.78f; m.Free(new Vector3(-bw, 0, -dp), new Vector3(-bw, oh, -dp), new Vector3(bw, oh, -dp), new Vector3(bw, 0, -dp), Out, Sooty, 0.72f); for (int e = -1; e <= 1; e += 2) m.Free(new Vector3(e * (ow + 0.004f), 0, -0.03f), new Vector3(e * (ow + 0.004f), oh, -0.03f), new Vector3(e * bw, oh, -dp), new Vector3(e * bw, 0, -dp), new Vector3(-e, 0, 0.3f), Sooty, 0.86f); m.Free(new Vector3(-ow, oh, 0), new Vector3(ow, oh, 0), new Vector3(bw, oh, -dp), new Vector3(-bw, oh, -dp), Vector3.down, Dark, 0.3f); m.Quad(new Vector3(-ow, 0.03f, 0), new Vector3(ow, 0.03f, 0), new Vector3(bw, 0.03f, -dp), new Vector3(-bw, 0.03f, -dp), Upw, Ash, 0.8f);
            m.Box(-ow - 0.26f, ow + 0.26f, 0, 0.045f, 0, 0.42f, Slab, 0.016f);
            // two irons and the logs on them
            float fz = -dp * 0.52f, fy = 0.13f; for (int e = -1; e <= 1; e += 2) { float x = e * ow * 0.42f; m.Bar(new Vector3(x, fy - 0.02f, fz - 0.16f), new Vector3(x, fy - 0.02f, fz + 0.18f), 0.012f, 5, Iron, true); m.Bar(new Vector3(x, 0.03f, fz + 0.18f), new Vector3(x, 0.30f, fz + 0.18f), 0.014f, 6, Iron, true); m.Ball(new Vector3(x, 0.315f, fz + 0.18f), 0.026f, Brass, 8, 5); m.Bar(new Vector3(x, 0.03f, fz - 0.16f), new Vector3(x, fy, fz - 0.16f), 0.012f, 5, Iron, true); }
            foreach (var (y, z, r, yaw) in new[] { (fy + 0.05f, fz - 0.08f, 0.055f, 4f), (fy + 0.05f, fz + 0.06f, 0.050f, -6f), (fy + 0.14f, fz - 0.01f, 0.052f, 11f) }) { float l = ow * 0.72f, a = yaw * Mathf.Deg2Rad; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * l; var c = new Vector3(dc.R(-0.03f, 0.03f), y, z); m.Bar(c - d, c + d, r, 9, Bark.Dark(q.big ? 0.72f : 0.95f), true); }
            if (q.big) { var glow = new Stuff(Stuff.Hex("FF8A3C"), Stuff.Lamp); for (int i = 0; i < 16; i++) m.Ball(new Vector3(dc.R(-ow * 0.55f, ow * 0.55f), 0.055f + dc.R(0, 0.03f), fz + dc.R(-0.13f, 0.12f)), dc.R(0.020f, 0.036f), i % 3 == 0 ? Dark : glow, 6, 4); t.fires.Add(new Fire { at = m.At(new Vector3(0, fy + 0.10f, fz)), look = m.At(Out) - m.At(Vector3.zero), wide = ow * 1.25f }); }
            if (q.big && dp > 0.4f) { m.Bar(new Vector3(-ow * 0.9f, oh - 0.16f, fz), new Vector3(ow * 0.9f, oh - 0.16f, fz), 0.013f, 6, Iron, true); m.Bar(new Vector3(0.05f, oh - 0.16f, fz), new Vector3(0.05f, 0.62f, fz), 0.007f, 5, Iron, true); var pot = new Vector3(0.05f, 0.40f, fz); m.Turned(pot, Mason.Cut(0, 0, 0.10f, 0.012f, 0.145f, 0.07f, 0.150f, 0.13f, 0.125f, 0.19f, 0.135f, 0.205f, 0.115f, 0.206f, 0.11f, 0.15f, 0, 0.14f), 14, Iron); var arch = new List<Vector3>(); for (int i = 0; i <= 10; i++) { float a = Mathf.PI * i / 10; arch.Add(pot + new Vector3(Mathf.Cos(a) * 0.13f, 0.195f + Mathf.Sin(a) * 0.05f, 0)); } m.Bar(arch, 0.006f, 5, Iron, true); }
        }
        delegate void TallFn(float x0, float x1, float from, float z, in Stuff s, float sides);
        /// <summary>The baker's oven from inside: an arched mouth in a wall of bricks, its iron door swung open, the glow far in.</summary>
        void Oven(Hearth q, TallFn tall, Timbers t)
        {
            float hw = q.w / 2, dz = q.d - 0.10f; tall(-hw, hw, 1.75f, 0, LimeWash, q.d); var o = new Hole(-0.36f, 0.36f, 0.86f, 1.36f, 0.22f); m.Wall(-hw, hw, 0, 1.75f, 0, new List<Hole> { o }, Bricks); for (int e = -1; e <= 1; e += 2) m.Quad(new Vector3(e * hw, 0, 0), new Vector3(e * hw, 1.75f, 0), new Vector3(e * hw, 1.75f, -q.d), new Vector3(e * hw, 0, -q.d), new Vector3(e, 0, 0), Bricks);
            var ring = o.Edge(12); ring.RemoveAt(0); ring.RemoveAt(ring.Count - 1); m.swap = true; m.Band(ring, 0.13f, 0.03f, BrickDark, 0.008f); m.swap = false; m.Reveal(o, 0, dz, Sooty, 12); m.Quad(new Vector3(-0.36f, 0.86f, -dz), new Vector3(-0.36f, 1.36f, -dz), new Vector3(0.36f, 1.36f, -dz), new Vector3(0.36f, 0.86f, -dz), Out, Dark, 0.4f); var glow = new Stuff(Stuff.Hex("FF8A3C"), Stuff.Lamp); var dc = new Dice(b.seed + 7); for (int i = 0; i < 18; i++) m.Ball(new Vector3(dc.R(-0.30f, 0.30f), 0.88f + dc.R(0, 0.03f), dc.R(-dz + 0.04f, -dz * 0.5f)), dc.R(0.022f, 0.045f), i % 3 == 0 ? Dark : glow, 6, 4);
            m.Box(-0.52f, 0.52f, 0.80f, 0.86f, 0, 0.26f, Slab, 0.012f, Mason.All | Mason.Bk); m.Box(-hw - 0.02f, hw + 0.02f, 1.74f, 1.80f, -q.d, 0.06f, Oak, 0.01f); var was = m.Here; m.Onto(new Vector3(0.40f, 0.87f, 0.02f), new Vector3(0.42f, 0, 0.9f), Upw); m.Plate(new[] { new Vector2(0, 0), new Vector2(0, 0.28f), new Vector2(0.12f, 0.42f), new Vector2(0.36f, 0.48f), new Vector2(0.60f, 0.42f), new Vector2(0.70f, 0.28f), new Vector2(0.70f, 0) }, 0, 0.022f, Iron, -1, true); m.Bar(new Vector3(0.58f, 0.16f, 0.05f), new Vector3(0.58f, 0.30f, 0.05f), 0.010f, 6, Brass, true); m.Here = was;
            t.fires.Add(new Fire { at = m.At(new Vector3(0, 0.90f, -dz * 0.7f)), look = m.At(Out) - m.At(Vector3.zero), wide = 0.42f });
        }

        // ------------------------------------------------------------------ doors

        /// <summary>A door's leaf as a joiner makes it: planks, ledges on its back, iron straps, a ring to lift the latch. In the building's own
        /// space, shut; where it hangs comes with it. (half: one of a pair, -1 or 1.)</summary>
        public static (Mason m, Vector3 hinge) LeafOf(TownPlan.Building b, PlanDoc d, PlanDoc.Opening o, int half = 0)
        {
            var m = new Mason(); var h = new ShoreHouse(b, 3, null, m); var st = d.StoreyOf(o.storey); bool ns = o.axis == 'y'; var rooms = d.RoomsOn(o.storey).ToList();
            // which way is out (a door between two rooms: either will do)
            float s = 1; if (o.facade) s = ns ? (rooms.Any(r => r.y0 > o.pos - 0.05f && r.x0 < o.at && r.x1 > o.at) ? -1 : 1) : rooms.Any(r => r.x0 > o.pos - 0.05f && r.y0 < o.at && r.y1 > o.at) ? -1 : 1; float dep = o.facade ? (b.kind == "hall" ? 0.20f : 0.14f) : 0; var out_ = ns ? new Vector3(0, 0, -s) : new Vector3(s, 0, 0);
            h.Home(); bool round = Round(b); float turn = round ? TurnOf(o) : 0; if (round) out_ = C(turn, 1, 0); m.Onto(round ? C(turn, MillIn(b, st.z) + dep, st.z) : ns ? P(o.at, o.pos + s * dep, st.z) : P(o.pos + s * dep, o.at, st.z), Mason.Cross(Upw, out_), Upw); var r0 = Mason.Cross(Upw, out_); bool with = round || (ns ? r0.x > 0 : r0.z < 0);      // (does x here run the way the plan's own line does?)
            float a = -o.w / 2 + 0.005f, c = o.w / 2 - 0.005f; bool left = half != 0 ? half < 0 : with != o.hingeB; if (half < 0) c = -0.003f; else if (half > 0) a = 0.003f; float w = c - a, y0 = 0.014f, y1 = o.zt - 0.005f, H = y1 - y0; var hex = o.leaf != null && o.leaf.Length == 11 ? o.leaf.Substring(5) : "C2A07C"; var paint = S(hex, Stuff.Boards); var wood = paint.As(Stuff.Wood); var j = new Dice(b.seed + (int)(o.at * 31) + (int)(o.pos * 17));
            if ((!h.Old || o.facade && ns && s < 0 && Mathf.Abs(st.z) < 0.5f && h.Shopped && h.Fronted) && !round && b.kind is not ("boathouse" or "hall" or "cartshed")) { h.LeafNow(a, c, y0, y1, hex, left, o.facade); return (m, m.At(new Vector3(left ? a - 0.010f : c + 0.010f, 0, 0))); }
            int n = Mathf.Max(3, Mathf.RoundToInt(w / 0.16f)); for (int i = 0; i < n; i++) m.Box(a + w * i / n, a + w * (i + 1) / n, y0, y1, 0, 0.018f, wood.Dark(j.R(0.93f, 1f)), 0.006f, Mason.All); var was = h.Behind(0); for (int i = 0; i < n; i++) m.Box(-(a + w * (i + 1) / n), -(a + w * i / n), y0, y1, 0, 0.018f, wood.Dark(j.R(0.93f, 1f)), 0.006f, Mason.All);
            // (its back)
            foreach (float t in new[] { 0.14f, 0.50f, 0.84f }) { float y = y0 + H * t; m.Box(-c + 0.03f, -a - 0.03f, y - 0.055f, y + 0.055f, 0.018f, 0.036f, wood.Dark(0.95f), 0.006f); } Latch(m, left ? -c + 0.075f : -a - 0.075f, y0 + 0.98f, 0.018f, left ? 1 : -1); m.Here = was;
            foreach (float t in new[] { 0.16f, 0.82f }) { float y = y0 + H * t, x0 = left ? a : c, x1 = left ? c - w * 0.20f : a + w * 0.20f; m.Box(Mathf.Min(x0, x1), Mathf.Max(x0, x1), y - 0.022f, y + 0.022f, 0.018f, 0.025f, Iron, 0.004f); m.Turned(new Vector3(x0, y - 0.045f, 0.022f), Mason.Cut(0.012f, 0, 0.012f, 0.09f, 0, 0.092f), 8, Iron); for (int i = 0; i < 4; i++) m.Ball(new Vector3(Mathf.Lerp(x0, x1, 0.14f + i * 0.25f), y, 0.026f), 0.008f, Iron, 6, 3); } Latch(m, left ? c - 0.075f : a + 0.075f, y0 + 0.98f, 0.018f, left ? -1 : 1);
            var hinge = m.At(new Vector3(left ? a - 0.010f : c + 0.010f, 0, 0)); return (m, hinge);
        }
        static void Latch(Mason m, float x, float y, float z, int to)
        {
            m.Box(x - 0.022f, x + 0.022f, y - 0.06f, y + 0.06f, z, z + 0.005f, Iron, 0.002f); var was = m.Here; m.Onto(new Vector3(x, y, z), Rt, Out); m.Turned(Vector3.zero, Mason.Cut(0.012f, 0, 0.011f, 0.018f, 0, 0.020f), 8, Iron); m.Here = was; var p = new List<Vector3>(); for (int i = 0; i <= 14; i++) { float a = i / 14f * Mathf.PI * 2; p.Add(new Vector3(x + Mathf.Sin(a) * 0.030f, y - 0.030f + Mathf.Cos(a) * 0.030f, z + 0.014f)); } m.Bar(p, 0.0045f, 5, Iron, false);
        }

        // ------------------------------------------------------------------ fire

        /// <summary>One moment of a fire (of `of`): tongues that lean and part, drawn as a painter would, in three colors one in the other.</summary>
        public static Mason Flame(int frame, int of)
        {
            var m = new Mason(); m.Face(Vector3.zero, 0); float t = frame / (float)of * Mathf.PI * 2; var col = new[] { new Stuff(Stuff.Hex("FF7A2E"), Stuff.Lamp), new Stuff(Stuff.Hex("FFB04A"), Stuff.Lamp), new Stuff(Stuff.Hex("FFE9A0"), Stuff.Lamp) }; var d = new Dice(77);
            for (int i = 0; i < 7; i++)
            {
                float x = (i - 3) * 0.135f + d.R(-0.03f, 0.03f), z = d.R(-0.07f, 0.07f), high = (1 - Mathf.Abs(i - 3) * 0.19f) * d.R(0.85f, 1.1f), ph = d.F() * 6.28f; float hh = high * (0.82f + 0.18f * Mathf.Sin(t + ph)), wide = 0.085f + 0.05f * high;
                for (int c = 0; c < 3; c++)
                {
                    float k = 1 - c * 0.30f; int n = 7; Vector3 Edge(int j, int s) { float u = j / (float)n, wd = wide * k * Mathf.Sin(Mathf.PI * Mathf.Pow(Mathf.Clamp01(u * 0.93f + 0.07f), 0.62f)), sway = 0.075f * u * u * Mathf.Sin(t * (c == 0 ? 1 : 1) + ph + u * 3.1f); return new Vector3(x + sway + s * wd, u * hh * k, z + 0.012f * c); }
                    for (int j = 0; j < n; j++) { var a = Edge(j, -1); var b1 = Edge(j + 1, -1); var c1 = Edge(j + 1, 1); var d1 = Edge(j, 1); m.Free(a, b1, c1, d1, Out, col[c]); a.z -= 0.024f * c; b1.z -= 0.024f * c; c1.z -= 0.024f * c; d1.z -= 0.024f * c; m.Free(a, b1, c1, d1, -Out, col[c]); }
                }
            }
            return m;
        }
    }
}
