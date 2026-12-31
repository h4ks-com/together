using System;
using System.Collections.Generic;
using UnityEngine;

namespace Together.Town
{
    /// <summary>
    /// How the Shorefolk of the Downs build: low cottages under thick swept thatch, rows and gables of plaster, brick and flint
    /// under old tiles. Every house has its own length, depth, height and roof (TownPlan.Building.l, t, hi, pitch).
    /// Worked in the house's own frame: x to the right as one looks at its front, y back from the front, z up (P).
    /// </summary>
    public partial class ShoreHouse : Fitter
    {
        // what its rooms are laid out by (ShoreHouse.Rooms.cs): which end its door is at, how high the underside of its roof is, where its chimneys go up
        int hand = 1; Func<float, float, float> under, beneath; readonly List<(float x, float y, float w, float d)> stacks = new List<(float, float, float, float)>(); int facing;
        bool hollow; HashSet<(int side, int x, int y)> real; static (int, int, int) Mark(int side, Hole h) => (side, Mathf.RoundToInt(h.Cx * 200), Mathf.RoundToInt(h.y0 * 200)); bool Real(Hole h) => hollow && real != null && (Round(b) || real.Contains(Mark(facing, h)));
        readonly TownPlan.Building b; readonly float[] hid; readonly float L, W, hx, hy, H, rise; readonly bool two; Look look; byte rooms; int pane;
        /// <summary>Every opening in the walls: which side (0 front, 1 its left end as one faces it, 2 back, 3 right end), which floor, where on that side's face.</summary>
        public readonly List<(int side, int floor, Hole h, bool door)> openings = new List<(int, int, Hole, bool)>();
        /// <summary>Where smoke comes out (in the building's own space).</summary>
        public readonly List<Vector3> flues = new List<Vector3>();
        /// <summary>The measures people are at home in: how high the upper floor lies, how wide and high the ways in are, how wide a landing is (the stairwell and a passage beside it), and how far from the wall a stair begins.</summary>
        public const float Upstairs = 2.95f, Foot = 1.7f, DoorW = 1.2f, DoorH = 2.32f, BackW = 1.1f, BackH = 2.28f, StairHalf = 0.5f, Landing = 2.15f, StairAt = 1.35f, Storey = 2.6f;

        ShoreHouse(TownPlan.Building b, int det, float[] hid, Mason m)
        {
            this.b = b; this.det = det; this.hid = hid ?? new float[4]; this.m = m; dice = new Dice(b.seed + 191); L = b.W; W = b.D; hx = L / 2; hy = W / 2; H = b.Eaves; rise = b.Ridge; two = b.floors > 1; livelyCats = true; age = AgeOf(b.era); if (age != Age.Old) { cloths = ClothsBy[Era]; inside = S("F2EEE4", Stuff.Render); } if (!Old) warp = age == Age.Fifties ? 0.012f : age == Age.Now ? 0.002f : 0.006f;      // (its glass and its curtains)
            m.edges = true; m.coat = (byte)(new Dice(b.seed + 9001).P(Old ? 0.65f : age == Age.Fifties ? 0.25f : 0) ? 0 : 64); leaded = Old && b.shop == false && new Dice(b.seed + 9007).P(0.4f);
            look = new Look { casement = true, cols = 2, up = 3, frame = White, sash = White, sill = Slab, head = Oak, top = 4 };
        }
        /// <summary>real: made to be gone into, with these openings looking into its rooms (null: closed, with painted rooms behind its windows).</summary>
        public static ShoreHouse Make(TownPlan.Building b, int det, float[] hid, Mason m, bool solid = false, HashSet<(int, int, int)> real = null)
        {
            var h = new ShoreHouse(b, det, hid, m) { solids = solid, hollow = real != null, real = real, dark = HomeLights.Empty(b) }; if (h.hollow) h.deep = Band; m.shift = new Vector2(h.dice.R(0, 2), h.dice.R(0, 2));
            switch (b.kind)
            {
                case "row": h.Row(); break; case "gable": h.GableHouse(); break; case "cottage": h.Cottage(); break; case "flintcot": h.Flintcot(); break; case "tallhouse": h.Tallhouse(); break; case "bakehouse": h.Bakehouse(); break;
                case "inn": h.Inn(); break; case "hall": h.Hall(); break; case "smithy": h.Smithy(); break; case "long": h.LongRoom(); break; case "boathouse": h.Boathouse(); break; case "roundbarn": h.Roundbarn(); break; case "windmill": h.Windmill(); break; case "cartshed": h.Cartshed(); break; default: h.Row(); break;
            }
            h.Kitted(); return h;
        }
        /// <summary>How high it reaches over its floor.</summary>
        public static float High(TownPlan.Building b) => b.kind == "windmill" ? 13.5f : b.kind == "hall" ? b.Eaves + b.Ridge + 2.9f : b.kind == "roundbarn" ? 7.6f : b.Eaves + b.Ridge + 0.6f;
        /// <summary>What people call one.</summary>
        public static string Called(TownPlan.Building b) => b.kind switch { "cottage" => "The cottage", "flintcot" => "The flint cottage", "tallhouse" => "The tall house", "inn" => "The inn", "hall" => "The market hall", "smithy" => "The repair shop", "long" => "The village hall", "bakehouse" => "The bakehouse", "boathouse" => "The boathouse", "roundbarn" => "The round barn", "windmill" => "The windmill", "cartshed" => "The cart shed", _ => b.shop ? "The shop" : "The house" };
        /// <summary>Its eaves and its roof's rise, when it has none of its own written down.</summary>
        public static float EavesOf(string kind, int floors, int seed) { var d = new Dice(seed + 9); return kind switch { "cottage" => 2.75f, "flintcot" => 3.05f, "tallhouse" => 5.5f, "inn" => 5.75f, "hall" => 5.7f, "smithy" => 3.2f, "long" => 3.4f, "boathouse" => 3.2f, "roundbarn" => 2.9f, "windmill" => 8.4f, "cartshed" => 2.6f, _ => floors > 1 ? d.R(4.95f, 5.35f) + (floors - 2) * Storey : d.R(2.95f, 3.2f) }; }
        public static float RiseOf(string kind, int seed) { var d = new Dice(seed + 10); return kind switch { "cottage" => 3.3f, "flintcot" => 3.1f, "tallhouse" => 2.9f, "inn" => 3.6f, "hall" => 2.9f, "smithy" => 3.0f, "long" => 3.6f, "boathouse" => 3.0f, "roundbarn" => 4.6f, "cartshed" => 2.3f, "gable" => d.R(3.1f, 3.7f), _ => d.R(3.0f, 3.4f) }; }

        // ------------------------------------------------------------------ what things are made of

        static readonly Stuff Oak = S("8A7160", Stuff.Wood), Bark = S("715B4E", Stuff.Wood), Ship = S("AC9A85", Stuff.Boards), Plank = S("C2A07C", Stuff.Boards), Pale = S("E2CBA4", Stuff.Wood), Shade = S("5D4A45", Stuff.Boards), Slab = S("BDB7B1", Stuff.Stone), Cob = S("B4ABA2", Stuff.Rubble),
            Flints = S("B0B3B8", Stuff.Flint), Fields = S("C6BFB6", Stuff.Rubble), Bricks = S("B8897A", Stuff.Brick, 165), BrickDark = S("956E66", Stuff.Brick, 130), Straw = S("DACDAF", Stuff.Thatch), StrawOld = S("BDB29C", Stuff.Thatch), RidgeStraw = S("BFA582", Stuff.Thatch), Cut = S("DDD1B3", Stuff.Thatch), TileRed = S("B47F70", Stuff.Flat), TileBrown = S("A27468", Stuff.Flat), Clays = S("BA8873", Stuff.Plaster), Hay = S("DACBA0", Stuff.Thatch), Dark = S("2C2523", Stuff.Boards), Tar = S("6E625B", Stuff.Boards);
        /// <summary>What walls can be: painted plaster (cream, white, butter, rose), brick, flint, field stone, a ship's old boards.</summary>
        static readonly Stuff[] Walls = { S("F1E9DA", Stuff.Plaster), S("F6F3EC", Stuff.Plaster), S("EBDCB4", Stuff.Plaster), S("E9CFC4", Stuff.Plaster), Bricks, Flints, Fields, Ship };
        public const int WallKinds = 8;
        static readonly string[] Doors = { "6F98AE", "6F957D", "BA5A50", "D0A24A", "7A4763", "8E7462", "4F7F86", "F0E6D2" };
        Stuff Wall => WallAt(b.wall); Stuff DoorPaint => S(Paint(b.accent), Stuff.Wood); bool Plastered => b.wall % Walls.Length < 4;
        static Vector3 P(float x, float y, float z) => new Vector3(x, z, -y);
        static float Ease(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }
        static float Smin(float a, float b, float k) { float h = Mathf.Clamp01(0.5f + 0.5f * (b - a) / k); return Mathf.Lerp(b, a, h) - k * h * (1 - h); }
        /// <summary>The whole house's frame, and one side's (its middle at the foot).</summary>
        void Home() => m.Face(Vector3.zero, 0);
        void Side(int q, float out_ = 0) { facing = q; m.Face(q == 0 ? new Vector3(0, 0, hy + out_) : q == 1 ? new Vector3(hx + out_, 0, 0) : q == 2 ? new Vector3(0, 0, -hy - out_) : new Vector3(-hx - out_, 0, 0), q); }
        bool Free(int q, float upTo = 2.4f) => hid[q] < upTo;      // (nobody's wall against it)

        /// <summary>A timber from one place to another, in the frame of the moment.</summary>
        void Beam(Vector3 a, Vector3 c, float w, float t, in Stuff s, float ease = 0.014f)
        {
            var d = c - a; float len = d.magnitude; if (len < 0.02f) return; d /= len; var side = Mathf.Abs(d.y) > 0.96f ? Rt : Mason.Cross(d, Upw).normalized; var was = m.Here; m.Onto(a, side, d);
            // (uprights are a hair thicker than what lies along the house, that than what lies across it, and braces are the thinnest: where two are joined, no face of the one lies in the plane of the other's)
            float o = Mathf.Min(w, t) < 0.05f ? 0 : Mathf.Abs(d.y) > 0.96f ? 0.002f : Mathf.Abs(d.x) > 0.96f ? 0 : Mathf.Abs(d.z) > 0.96f ? -0.002f : -0.004f; m.Box(-w / 2 - o, w / 2 + o, 0, len, -t / 2 - o, t / 2 + o, s, det == 3 ? ease : 0, Mason.All | Mason.Bk); m.Here = was;
        }
        /// <summary>A bent timber (a ship's rib, a knee).</summary>
        void Rib(float r, in Stuff s, params Vector3[] p) { var l = new List<Vector3>(); if (det < 2) { m.Bar(p, r, 4, s, false); return; } int k = det == 3 ? 4 : 2; for (int i = 0; i + 1 < p.Length; i++) for (int j = 0; j < k; j++) { Vector3 a = p[Mathf.Max(0, i - 1)], b1 = p[i], c = p[i + 1], d = p[Mathf.Min(p.Length - 1, i + 2)]; float t = j / (float)k; l.Add(0.5f * (2 * b1 + (c - a) * t + (2 * a - 5 * b1 + 4 * c - d) * t * t + (3 * b1 - a - 3 * c + d) * t * t * t)); } l.Add(p[p.Length - 1]); m.Bar(l, r, det == 3 ? 7 : 5, s, true); }

        // ------------------------------------------------------------------ roofs

        /// <summary>Thatch over a length and a depth, its ridge along x: hips slope the ends (0: a gable), and over a bedroom window the eave swoops up.</summary>
        Func<float, float, float> ThatchShape(float len, float dep, float h, float up, float hipL, float hipR, float over, float gab, float thick, List<(float x, float up)> dorm, float sag = 0.14f)
        {
            float ox = len / 2 + gab, oy = dep / 2 + over, k = up / (dep / 2), zr = h + up + thick * 0.85f; return (x, y) =>
            {
                float z = zr - k * (Mathf.Sqrt(y * y + 0.05f) - 0.12f) - sag * (1 - x * x / (ox * ox)) + 0.16f * Ease(dep * 0.32f, oy, Mathf.Abs(y));
                if (hipL > 0) z = Smin(z, zr + 0.12f - (up + 0.1f) / hipL * Mathf.Max(-0.6f, -x - (len / 2 - hipL)), 0.3f); if (hipR > 0) z = Smin(z, zr + 0.12f - (up + 0.1f) / hipR * Mathf.Max(-0.6f, x - (len / 2 - hipR)), 0.3f);
                if (dorm != null) foreach (var (x0, by) in dorm) { float q = (x - x0) / 0.85f; z += by * Mathf.Exp(-q * q) * Ease(0.30f, 0.95f, -y / oy); } return z;
            };
        }
        void Thatch(Func<float, float, float> top, float cx, float len, float dep, float hipL, float hipR, float over, float gab, float thick, in Stuff straw)
        {
            float ox = len / 2 + gab, oy = dep / 2 + over; int nx = det == 3 ? Mathf.Clamp(Mathf.RoundToInt(len * 3.4f), 14, 44) : det == 2 ? Mathf.Clamp(Mathf.RoundToInt(len * 1.6f), 8, 20) : det == 1 ? 8 : 4, ny = det == 3 ? 22 : det == 2 ? 12 : det == 1 ? 6 : 4; var st = straw;
            Vector3 At(float x, float y, float down = 0) => P(cx + x, y, top(x, y) - down); Vector3 N(float x, float y) { const float e = 0.12f; return new Vector3(-(top(x + e, y) - top(x - e, y)) / (2 * e), 1, (top(x, y + e) - top(x, y - e)) / (2 * e)).normalized; }
            // (straws run down whichever slope they lie on)
            Vector2 U(Vector3 p, Vector3 n, bool end) => end ? new Vector2(p.z, p.y * 1.25f) : new Vector2(p.x, p.y * 1.22f);
            float inset = det > 1 ? 0.10f : 0.02f; float X(int i) { float u = i / (float)nx * 2 - 1; return u * (ox - inset); } float Y(int j) { float v = j / (float)ny * 2 - 1; return Mathf.Sign(v) * Mathf.Pow(Mathf.Abs(v), 0.92f) * (oy - inset); }
            for (int i = 0; i < nx; i++) for (int j = 0; j < ny; j++)
            {
                float x0 = X(i), x1 = X(i + 1), y0 = Y(j), y1 = Y(j + 1); Vector3 a = At(x0, y0), b1 = At(x0, y1), c = At(x1, y1), d = At(x1, y0), na = N(x0, y0), nb = N(x0, y1), nc = N(x1, y1), nd = N(x1, y0); var mid = na + nb + nc + nd; bool end = Mathf.Abs(mid.x) > Mathf.Abs(mid.z); m.Quad(a, b1, c, d, na, nb, nc, nd, U(a, na, end), U(b1, nb, end), U(c, nc, end), U(d, nd, end), st);
            }
            // its edge: rounded over, the cut ends of the straw showing, and the dark underneath
            var ring = new List<(float x, float y, Vector3 o)>(); int kx = det == 3 ? nx : Mathf.Max(3, nx / 2), ky = det == 3 ? 10 : 4; for (int i = 0; i < kx; i++) ring.Add((Mathf.Lerp(-ox, ox, i / (float)kx), -oy, new Vector3(0, 0, 1))); for (int i = 0; i < ky; i++) ring.Add((ox, Mathf.Lerp(-oy, oy, i / (float)ky), new Vector3(1, 0, 0))); for (int i = 0; i < kx; i++) ring.Add((Mathf.Lerp(ox, -ox, i / (float)kx), oy, new Vector3(0, 0, -1))); for (int i = 0; i < ky; i++) ring.Add((-ox, Mathf.Lerp(oy, -oy, i / (float)ky), new Vector3(-1, 0, 0)));
            (float o, float dn)[] prof = det > 1 ? new[] { (inset, 0f), (0.035f, 0.045f), (0f, 0.13f), (0.015f, thick * 0.75f), (0.09f, thick) } : new[] { (inset, 0f), (0.04f, thick) }; int n = ring.Count; float along = 0;
            Vector3 Q(int i, int k) { var r = ring[i % n]; float sx = Mathf.Abs(r.x) >= ox - 1e-3f ? Mathf.Sign(r.x) : 0, sy = Mathf.Abs(r.y) >= oy - 1e-3f ? Mathf.Sign(r.y) : 0; float x = r.x - sx * prof[k].o, y = r.y - sy * prof[k].o; return At(x, y, prof[k].dn); }
            for (int i = 0; i < n; i++) { var o = ring[i].o; float step = (Q(i + 1, 0) - Q(i, 0)).magnitude; for (int k = 0; k + 1 < prof.Length; k++) { var face = (o * (k == 0 ? 0.6f : 1) + Upw * (k == 0 ? 0.8f : k == 1 ? 0.35f : k == prof.Length - 2 ? -0.5f : 0)).normalized; m.Quad(Q(i, k), Q(i, k + 1), Q(i + 1, k + 1), Q(i + 1, k), face, face, face, face, new Vector2(along, -prof[k].dn * 1.2f), new Vector2(along, -prof[k + 1].dn * 1.2f), new Vector2(along + step, -prof[k + 1].dn * 1.2f), new Vector2(along + step, -prof[k].dn * 1.2f), k == 0 ? st : Cut, k == prof.Length - 2 ? 0.7f : -1); } along += step; }
            if (det > 0) { int ux = det == 3 ? nx : 5, uy = det == 3 ? 9 : 3; /* (as round as the coat over it, or it would hang below the ceiling of a room under it) */ float ix = ox - 0.09f, iy = oy - 0.09f; for (int i = 0; i < ux; i++) for (int s = -1; s <= 1; s += 2) for (int j = 0; j < uy; j++) { float x0 = Mathf.Lerp(-ix, ix, i / (float)ux), x1 = Mathf.Lerp(-ix, ix, (i + 1f) / ux), y0 = s * Mathf.Lerp(iy, 0, j / (float)uy), y1 = s * Mathf.Lerp(iy, 0, (j + 1f) / uy); m.Free(At(x0, y0, thick), At(x1, y0, thick), At(x1, y1, thick), At(x0, y1, thick), Vector3.down, Shade, 0.55f); } }
            // the ridge: a second coat, its edge cut in scallops, pegged down with hazel
            float a0 = -len / 2 + (hipL > 0 ? hipL * 0.85f : -gab - 0.02f), a1 = len / 2 - (hipR > 0 ? hipR * 0.85f : -gab - 0.02f); if (det == 0) return; int rn = det == 3 ? Mathf.Max(6, Mathf.RoundToInt((a1 - a0) / 0.22f) / 2 * 2) : det == 2 ? Mathf.Max(4, Mathf.RoundToInt((a1 - a0) / 0.44f) / 2 * 2) : 2;
            (float y, float up)[] row = { (-1, 0.005f), (-1, 0.075f), (-0.4f, 0.095f), (0, 0.11f), (0.4f, 0.095f), (1, 0.075f), (1, 0.005f) }; float E(int i) => det == 1 ? 0.5f : (i & 1) == 0 ? 0.40f : 0.64f; Vector3 R(int i, int k) { float x = Mathf.Lerp(a0, a1, i / (float)rn), y = row[k].y * E(i); return P(cx + x, y, top(Mathf.Clamp(x, -ox, ox), y) + row[k].up); }
            for (int i = 0; i < rn; i++) for (int k = 0; k + 1 < row.Length; k++) { Vector3 a = R(i, k), b1 = R(i + 1, k), c = R(i + 1, k + 1), d = R(i, k + 1); var g = Mason.Cross(c - a, d - b1).normalized; if (g.y < 0) g = -g; if (k == 0) g = Out; if (k == row.Length - 2) g = Vector3.back; m.Quad(a, b1, c, d, g, g, g, g, new Vector2(a.x, a.y * 1.2f), new Vector2(b1.x, b1.y * 1.2f), new Vector2(c.x, c.y * 1.2f), new Vector2(d.x, d.y * 1.2f), RidgeStraw); }
            for (int e = 0; e < 2; e++) { int i = e == 0 ? 0 : rn; for (int k = 0; k + 1 < row.Length; k++) { float x = e == 0 ? a0 : a1; Vector3 a = R(i, k), c = R(i, k + 1); m.Quad(a, c, c - Upw * 0.09f, a - Upw * 0.09f, e == 0 ? Vector3.left : Rt, RidgeStraw); } }
            if (det == 3) for (int s = -1; s <= 1; s += 2) { var run = new List<Vector3>(); for (int i = 0; i <= rn; i++) { float x = Mathf.Lerp(a0 + 0.05f, a1 - 0.05f, i / (float)rn), y = s * ((i & 1) == 0 ? 0.13f : 0.36f); run.Add(P(cx + x, y, top(x, y) + 0.105f)); } m.Bar(run, 0.009f, 4, Bark, false); foreach (float y in new[] { 0.13f, 0.36f }) { var l = new List<Vector3>(); for (int i = 0; i <= 8; i++) { float x = Mathf.Lerp(a0 + 0.05f, a1 - 0.05f, i / 8f); l.Add(P(cx + x, s * y, top(x, y) + 0.108f)); } m.Bar(l, 0.010f, 4, Bark, false); } }
        }

        /// <summary>Tiles on two slopes, the ridge hanging a little with age, boards along the gables, round tiles over the top. gaps: where a dormer stands in the front slope (Dormered).</summary>
        void Tiled(float cx, float len, float dep, float h, float up, float eave, float gab, in Stuff tile, float sag = 0.12f, float zAdd = 0.10f, List<(float x0, float x1, float from)> gaps = null)
        {
            float young = Old ? 1 : age == Age.Fifties ? 0.3f : 0.1f; sag *= young;      // (a roof laid later hasn't sunk yet)
            float X = len / 2 + gab, k = up / (dep / 2), Y = dep / 2 + eave, ze = h - eave * k + zAdd, zr = h + up + zAdd; int n = det == 3 ? 10 : det == 2 ? 6 : det == 1 ? 3 : 1, cut = det > 1 ? 3 : 1; float Sag(float x) => sag * (1 - x * x / (X * X)); var t = tile; float slope = Mathf.Sqrt(Y * Y + (zr - ze) * (zr - ze)); var seed = new Dice(b.seed + 71);
            float Hang(float q) { if (det < 2) return 0; int i = Mathf.Min((int)(q * cut), cut - 1); return -0.05f * young * Mathf.Lerp(Mathf.Sin(i * Mathf.PI / cut), Mathf.Sin((i + 1) * Mathf.PI / cut), q * cut - i); }
            for (int s = -1; s <= 1; s += 2)
            {
                var xs = new List<float>(); for (int i = 0; i <= n; i++) xs.Add(Mathf.Lerp(-X, X, i / (float)n)); if (s < 0 && gaps != null) foreach (var g in gaps) { xs.Add(g.x0); xs.Add(g.x1); } xs.Sort(); var nn = new Vector3(0, Y, -s * (zr - ze)).normalized; for (int i = 0; i + 1 < xs.Count; i++)
                {
                    float x0 = xs[i], x1 = xs[i + 1], from = 0; if (x1 - x0 < 0.003f) continue; if (s < 0 && gaps != null) foreach (var g in gaps) if ((x0 + x1) / 2 > g.x0 && (x0 + x1) / 2 < g.x1) from = g.from; Vector3 a = P(cx + x0, s * Y, ze - Sag(x0) * 0.35f), b1 = P(cx + x1, s * Y, ze - Sag(x1) * 0.35f), c = P(cx + x1, 0, zr - Sag(x1)), d = P(cx + x0, 0, zr - Sag(x0));
                    for (int j = 0; j < cut; j++) { float q0 = Mathf.Max(from, j / (float)cut), q1 = (j + 1f) / cut; if (q1 - q0 < 0.004f) continue; Vector3 A = Vector3.Lerp(a, d, q0) + Upw * Hang(q0), B = Vector3.Lerp(b1, c, q0) + Upw * Hang(q0), C = Vector3.Lerp(b1, c, q1) + Upw * Hang(q1), D = Vector3.Lerp(a, d, q1) + Upw * Hang(q1); m.Quad(A, D, C, B, nn, nn, nn, nn, new Vector2(x0, q0 * slope), new Vector2(x0, q1 * slope), new Vector2(x1, q1 * slope), new Vector2(x1, q0 * slope), t); }
                    if (det == 0 || from > 0) continue; var dn = Upw * 0.09f; m.Free(a - dn, b1 - dn, c - dn, d - dn, Vector3.down + new Vector3(0, 0, -s) * 0.3f, Shade, 0.6f); m.Quad(a, b1, b1 - dn, a - dn, new Vector3(0, 0, -s), t, 0.85f);
                }
            }
            if (det == 0) return; bool main = !Old && len > 3; if (main) _slopes.Add((m.Here, cx, X, Y, ze, zr));
            if (t.skin == Stuff.Seam && det > 1)
            {
                // a roof of steel sheets: the seams stand up from it, just where they are painted, and its edge is folded down over the gutter
                float first = Mathf.Repeat(0.25f - m.shift.x + X, 0.5f) - X; for (int s = -1; s <= 1; s += 2)
                {
                    for (float x = first; x < X - 0.04f; x += 0.5f) { if (x < -X + 0.04f) continue; float from = 0; if (s < 0 && gaps != null) foreach (var g in gaps) if (x > g.x0 - 0.02f && x < g.x1 + 0.02f) from = g.from; Vector3 a = P(cx + x, s * Y, ze - Sag(x) * 0.35f + 0.012f), d = P(cx + x, 0, zr - Sag(x) + 0.012f); a = Vector3.Lerp(a, d, from); Beam(a, d, 0.020f, 0.036f, t, det == 3 ? 0.004f : 0); }
                    var bits = new List<(float a, float c)> { (-X, X) }; if (s < 0 && gaps != null) foreach (var g in gaps) for (int i = bits.Count - 1; i >= 0; i--) { var q = bits[i]; if (g.x1 <= q.a || g.x0 >= q.c) continue; bits.RemoveAt(i); if (g.x0 - q.a > 0.05f) bits.Add((q.a, g.x0)); if (q.c - g.x1 > 0.05f) bits.Add((g.x1, q.c)); } foreach (var (a, c) in bits) Beam(P(cx + a, s * (Y + 0.012f), ze - 0.030f), P(cx + c, s * (Y + 0.012f), ze - 0.030f), 0.014f, 0.075f, t.Dark(0.9f), 0.003f);
                }
            }
            // the lowest course, each tile by itself, no two quite level
            else if (det == 3) for (int s = -1; s <= 1; s += 2)
            {
                bool roll = t.skin == Stuff.Pantile; int c = Mathf.RoundToInt(2 * X / (roll ? 0.2f : 0.21f)); for (int i = 0; i < c; i++)
                {
                    float x = Mathf.Lerp(-X, X, (i + 0.5f) / c), z = ze - Sag(x) * 0.35f + seed.R(-0.006f, 0.014f) * young, o = Mathf.Lerp(0.03f, seed.R(0.02f, 0.05f), young); var tt = t.Dark(seed.R(0.84f, 1f)); if (s < 0 && gaps != null) { bool gone = false; foreach (var g in gaps) if (x > g.x0 - 0.06f && x < g.x1 + 0.06f) gone = true; if (gone) continue; }
                    var d = new Vector3(0, zr - ze, s * Y).normalized; Vector3 q = P(cx + x, s * (Y + o), z - o * k); if (roll) m.Bar(q - Upw * 0.018f, q + d * 0.27f - Upw * 0.030f, 0.052f, 8, tt.As(Stuff.Plaster), true); else Beam(q, q + d * 0.27f, Old ? 0.198f : 0.204f, Old ? 0.022f : 0.010f, tt, Old ? 0.004f : 0.002f);
                }
            }
            for (int e = -1; e <= 1; e += 2) for (int s = -1; s <= 1; s += 2) Beam(P(cx + e * (X - 0.02f), s * (Y + 0.03f), ze - 0.10f), P(cx + e * (X - 0.02f), 0, zr - 0.10f), det == 1 ? 0.05f : 0.06f, 0.2f, Trim);
            if (main) Gutters(cx, X, dep, Y, ze, gaps); if (!Old && age is Age.Fifties or Age.Now)
            {
                // (over shingles and slates a folded cap, not round tiles)
                float w = age == Age.Now ? 0.10f : 0.13f; var cap = age == Age.Now ? Coal : t.Dark(0.92f); int r = det == 3 ? 10 : 4; for (int i = 0; i < r; i++) { float x0 = Mathf.Lerp(-X, X, i / (float)r), x1 = Mathf.Lerp(-X, X, (i + 1f) / r); for (int s = -1; s <= 1; s += 2) { Vector3 a = P(cx + x0, 0, zr - Sag(x0) + 0.016f), c = P(cx + x1, 0, zr - Sag(x1) + 0.016f), dn = new Vector3(0, -k * w + 0.004f, -s * w); m.Free(a, c, c + dn, a + dn, new Vector3(0, 1, -s), cap); m.Free(a + dn, c + dn, c + dn - Upw * 0.018f, a + dn - Upw * 0.018f, new Vector3(0, 0, -s), cap, 0.8f); } }
                return;
            }
            if (det == 3) { int r = Mathf.Max(3, Mathf.RoundToInt(2 * X / 0.40f)); for (int i = 0; i < r; i++) { float x0 = Mathf.Lerp(-X, X, i / (float)r), x1 = Mathf.Lerp(-X, X, (i + 1.1f) / r); m.Bar(new[] { P(cx + x0, 0, zr - Sag(x0) - 0.055f), P(cx + Mathf.Min(x1, X + 0.02f), 0, zr - Sag(Mathf.Min(x1, X)) - 0.040f) }, 0.117f, 10, t.Dark(seed.R(0.86f, 1f)), true, -1, 1, 0.133f); } }
            else { var l = new List<Vector3>(); for (int i = 0; i <= 4; i++) { float x = Mathf.Lerp(-X, X, i / 4f); l.Add(P(cx + x, 0, zr - Sag(x) - 0.05f)); } m.Bar(l, 0.12f, det == 2 ? 6 : 4, t.Dark(0.92f), true); }
        }
        /// <summary>A lean-to's one slope of tiles, from its high edge at the wall down.</summary>
        void LeanRoof(Vector3 lowA, Vector3 lowB, Vector3 highB, Vector3 highA, in Stuff tile)
        {
            var n = Mason.Cross(lowB - lowA, highA - lowA).normalized; if (n.y < 0) n = -n; float w = (lowB - lowA).magnitude, h = (highA - lowA).magnitude; m.Quad(lowA, highA, highB, lowB, n, n, n, n, Vector2.zero, new Vector2(0, h), new Vector2(w, h), new Vector2(w, 0), tile); if (det == 0) return; var d = n * 0.08f; m.Quad(lowA - d, lowB - d, highB - d, highA - d, -n, Shade, 0.6f);
            Vector3 mid = (lowA + lowB + highA + highB) / 4; void Rim(Vector3 a, Vector3 c, in Stuff s) { var o = Vector3.ProjectOnPlane((a + c) / 2 - mid, n).normalized; m.Quad(a, c, c - d, a - d, o, s, 0.85f); } Rim(lowA, lowB, tile); Rim(lowA, highA, Trim); Rim(lowB, highB, Trim);
        }

        // ------------------------------------------------------------------ walls and what is on them

        /// <summary>A wall in the frame of the moment, from one height to another round its openings; top: how high it goes at a place along it (a gable; the same both ways from its middle).</summary>
        void Up(float half, float from, float to, List<Hole> holes, in Stuff s, Func<float, float> top = null, bool foot = true, bool eave = true)
        {
            eave &= !(facing == 0 && _gaps.Count > 0); var h = det > 1 || hollow ? holes : null; m.Shade = (x, y) => foot && y < 0.6f ? Mathf.Lerp(0.80f, 1, y / 0.6f) : eave && top == null && y > to - 0.55f ? Mathf.Lerp(1, 0.72f, (y - to + 0.55f) / 0.55f) : 1;
            var edge = new List<(float y, float x0, float x1)> { (from, -half, half) };
            if (top == null) edge.Add((to, -half, half));
            else { float was = Mathf.Max(from + 0.02f, top(half)); edge.Add((was, -half, half)); int n = det == 0 ? 1 : det == 1 ? 2 : det == 2 ? 5 : 9; for (int i = 1; i <= n; i++) { float t = half * (1 - i / (float)n), y = top(t); if (y > was + 0.004f) { edge.Add((y, -t, t)); was = y; } } }
            m.swap = LevelBoards(s); m.Wall(edge, 0, h, s, 0.6f, to - 0.55f); m.swap = false; m.Shade = null;
        }
        /// <summary>The foot all round: flints, a hand proud of the wall, down into the slope. gaps: doors on the front and the back, where it stops.</summary>
        void FootWall(in Stuff of, List<(int side, float a, float b)> gaps, float high = 0.32f, float half = -1, float half2 = -1)
        {
            bool stony = Wall.skin == Stuff.Flint || Wall.skin == Stuff.Rubble; if (stony) high = Mathf.Max(high, 0.5f);
            var s = FootOf(of); float px = half > 0 ? half : hx, py = half2 > 0 ? half2 : hy; for (int q = 0; q < 4; q++)
            {
                m.Face(q == 0 ? new Vector3(0, 0, py) : q == 1 ? new Vector3(px, 0, 0) : q == 2 ? new Vector3(0, 0, -py) : new Vector3(-px, 0, 0), q); float w = (q % 2 == 0 ? px : py) + 0.05f, x = -w; var g = new List<(float, float)>(); if (gaps != null) foreach (var (side, a, c) in gaps) if (side == q) g.Add((a, c)); g.Sort(); foreach (var (a, c) in g) { if (a > x) Bit(x, a); m.Box(a, c, -Foot, 0, 0, 0.05f, s, 0, Mason.Up); x = c; }
                if (x < w) Bit(x, w);
                // a length of it: its ends show at the doorways only; round the corner the next side goes on, their eased edges one and the same, drawn once; and the top of the corner belongs to the front and the back
                void Bit(float x0, float x1)
                {
                    float e = det == 3 ? 0.03f : 0, z = 0.05f - e; bool first = x0 <= -w + 1e-4f, last = x1 >= w - 1e-4f; m.Box(x0, x1, -Foot, high, 0, 0.05f, s, e, (first ? 0 : Mason.L) | (last ? 0 : Mason.R)); if (e > 0 && last) m.Quad(new Vector3(x1, -Foot, z), new Vector3(x1, high, z), new Vector3(x1 - e, high, 0.05f), new Vector3(x1 - e, -Foot, 0.05f), new Vector3(0.7f, 0, 0.7f), s);
                    float t0 = first && q % 2 == 1 ? x0 + 0.05f : x0, t1 = last && q % 2 == 1 ? x1 - 0.05f : x1; m.Quad(new Vector3(t0, high, 0), new Vector3(t1, high, 0), new Vector3(t1, high, z), new Vector3(t0, high, z), Upw, s); if (e > 0) m.Quad(new Vector3(x0, high, z), new Vector3(x1, high, z), new Vector3(x1 - e, high - e, 0.05f), new Vector3(x0 + e, high - e, 0.05f), new Vector3(0, 0.7f, 0.7f), s);
                }
            }
            // (walls of small stones have squared ones up their corners, from the foot to the eaves, wherever no neighbor stands against them)
            if (stony && det > 0 && !(b.kind is "flintcot" or "smithy" or "boathouse")) { var was = m.Here; int f = facing; Quoins(Fields.As(Stuff.Stone), high, b.kind == "gable" && two && b.form == 1 ? Upstairs - 0.1f : H - 0.03f, 0.44f, 0.27f, true); m.Here = was; facing = f; }
        }
        /// <summary>Ship's timbers in the plaster, between the openings: posts, a rail below (not across a doorway) and above, a brace at each end.</summary>
        void Timber(float half, float y0, float y1, List<Hole> holes, bool braces = true, float gap = 1.15f)
        {
            if (det == 0 || !Old) return; const float z = 0.018f; var j = new Dice(b.seed + (int)(half * 100) + (int)(y0 * 10)); float J(float k = 0.025f) => j.R(-k, k); var at = new List<float> { -half + 0.09f, half - 0.09f }; bool In(float x, float y, float r) { foreach (var h in holes) if (x > h.x0 - r && x < h.x1 + r && y > h.y0 - r && y < h.y1 + r) return true; return false; }
            bool Clear(float x) { for (float y = y0 + 0.2f; y < y1 - 0.1f; y += 0.15f) if (In(x, y, 0.13f)) return false; return true; } int n = Mathf.Max(1, Mathf.RoundToInt(half * 2 / gap)); for (int i = 1; i < n; i++) { float x = Mathf.Lerp(-half, half, i / (float)n); if (!Clear(x)) { float best = 99; for (float o = -0.6f; o <= 0.6f; o += 0.05f) if (Mathf.Abs(o) < Mathf.Abs(best) && Clear(x + o)) best = o; if (best > 9) continue; x += best; } bool near = false; foreach (float q in at) if (Mathf.Abs(q - x) < 0.42f) near = true; if (!near) at.Add(x); }
            foreach (float x in at) Beam(new Vector3(x + J(), y0, z), new Vector3(x + J(), y1, z), 0.17f * j.R(0.85f, 1.15f), 0.09f, Oak);
            float from = -half; var doors = new List<Hole>(); foreach (var h in holes) if (h.y0 < y0 + 0.1f && h.y1 > y0 + 0.2f) doors.Add(h); doors.Sort((a, c) => a.x0.CompareTo(c.x0)); foreach (var h in doors) { Beam(new Vector3(from, y0 + 0.09f + J(0.015f), z), new Vector3(h.x0 - 0.02f, y0 + 0.09f + J(0.015f), z), 0.17f, 0.105f, Oak); from = h.x1 + 0.02f; } Beam(new Vector3(from, y0 + 0.09f + J(0.015f), z), new Vector3(half, y0 + 0.09f + J(0.015f), z), 0.17f, 0.105f, Oak);
            Beam(new Vector3(-half, y1 - 0.09f + J(0.015f), z), new Vector3(half, y1 - 0.09f + J(0.015f), z), 0.18f, 0.11f, Oak);
            if (braces) for (int e = -1; e <= 1; e += 2) { Vector3 a = new Vector3(e * (half - 0.18f), y0 + 0.25f, z), c = new Vector3(e * (half - Mathf.Min(0.95f, half * 0.5f)), y1 - 0.2f, z); bool ok = true; for (int i = 0; i <= 10; i++) { var p = Vector3.Lerp(a, c, i / 10f); if (In(p.x, p.y, 0.12f)) ok = false; } if (ok) Beam(a, c, 0.14f, 0.075f, Oak); }
            if (det == 3) foreach (float x in at) foreach (float y in new[] { y0 + 0.09f, y1 - 0.09f }) { if (In(x, y, 0.05f)) continue; var was = m.Here; m.Onto(new Vector3(x, y, z + 0.05f), Rt, Out); m.Turned(Vector3.zero, Mason.Cut(0.017f, 0, 0.015f, 0.014f, 0, 0.018f), 6, Bark); m.Here = was; }      // (its pegs)
        }
        /// <summary>Timbers in a gable: a post up to the ridge and two that lean on it.</summary>
        void King(float half, float y, float up) { if (det == 0 || !Old) return; const float z = 0.018f; Beam(new Vector3(0, y, z), new Vector3(0, y + up * 0.92f, z), 0.15f, 0.09f, Oak); for (int q = -1; q <= 1; q += 2) Beam(new Vector3(q * 0.08f, y + up * 0.40f, z), new Vector3(q * half * 0.66f, y + 0.08f, z), 0.13f, 0.075f, Oak); }
        /// <summary>Where the plaster came off (bricks or flints show through) or was done again a little lighter.</summary>
        void Mended(float half, float y0, float y1, in Stuff under, int n)
        {
            if (det < 2 || !Plastered || !Old) return; var j = new Dice(b.seed + 37); for (int i = 0; i < n; i++)
            {
                float x = j.R(-half + 0.5f, half - 0.5f), y = j.R(y0 + 0.2f, y1 - 0.4f), s = j.R(0.22f, 0.5f); var p = new List<Vector2>(); for (int q = 0; q < 9; q++) { float a = q * Mathf.PI * 2 / 9, r = s * j.R(0.7f, 1.2f); p.Add(new Vector2(Mathf.Clamp(x + Mathf.Cos(a) * r, -half + 0.03f, half - 0.03f), Mathf.Clamp(y + Mathf.Sin(a) * r * 0.7f, y0, y1))); }
                bool clear = true; foreach (var h in _holes) if (x + s * 1.3f > h.x0 - 0.12f && x - s * 1.3f < h.x1 + 0.12f && y + s > h.y0 - 0.12f && y - s < h.y1 + 0.12f) clear = false; if (!clear) continue; m.Plate(p, 0, 0.004f, j.P(0.5f) ? under : new Stuff(Color32.Lerp(Wall.c, new Color32(255, 252, 240, 255), 0.55f), Stuff.Plaster));
            }
        }
        /// <summary>Squared stones up a corner of the house (which: 0 front left, 1 front right, 2 back right, 3 back left).</summary>
        void Quoins(in Stuff s, float y0, float y1, float big = 0.40f, float small = 0.25f, bool free = false)
        {
            if (det == 0) return; int n = Mathf.Max(2, Mathf.RoundToInt((y1 - y0) / 0.32f)); Home(); for (int c = 0; c < 4; c++)
            {
                float sx = c == 0 || c == 3 ? -1 : 1, sy = c < 2 ? -1 : 1; for (int i = 0; i < n; i++) { float a = (i & 1) == 0 ? big : small, d = (i & 1) == 0 ? small : big, z0 = Mathf.Lerp(y0, y1, i / (float)n), z1 = Mathf.Lerp(y0, y1, (i + 1f) / n) - 0.012f; if (free && !Free(sx < 0 ? 1 : 3, z0 + 0.1f)) continue; float xa = sx * (hx + 0.035f), xb = sx * (hx - a), ya = -sy * (hy + 0.035f), yb = -sy * (hy - d); m.Box(Mathf.Min(xa, xb), Mathf.Max(xa, xb), z0, z1, Mathf.Min(ya, yb), Mathf.Max(ya, yb), s.Dark(0.93f + 0.07f * ((i * 7 + c * 3) % 5) / 4f), det == 3 ? 0.012f : 0, Mason.All | Mason.Bk); }
            }
        }
        readonly List<Hole> _holes = new List<Hole>();
        /// <summary>A window's opening, its sill's middle at (x, y).</summary>
        Hole Win(int side, float x, float y, float w, float h, int floor) { var o = new Hole(x - w / 2, x + w / 2, y, y + h); openings.Add((side, floor, o, false)); return o; }
        Hole Way(int side, float x, float w, float h, bool arch) { arch &= Old || b.kind == "long"; var o = new Hole(x - w / 2, x + w / 2, 0, h + (arch ? w * 0.36f : 0), arch ? w * 0.36f : 0); openings.Add((side, 0, o, true)); return o; }
        void Glazed(Hole h, int cols, int rows, Color32? box = null, Stuff? shutters = null, Stuff? lintel = null, bool sill = true, Stuff? frame = null, float floorAt = 0, bool dressed = true)
        {
            var k = look; k.cols = Mathf.Max(2, cols); k.up = rows; k.wall = Wall; if (frame is Stuff f) { k.frame = f; k.sash = f; } if (!sill) k.sill = Oak; if (!Old) { Glaze(ref k, h); lintel = null; if (age is Age.Seventies or Age.Now) shutters = null; if (_jambed) k.top = 5; } float off = k.top == 3 ? 0.14f : 0.04f; if (_jambed) k.top = 5; _jambed = false;      // (what is set round with bricks has no second frame in the same place)
             pane++; var q = new Dice(b.seed * 3 + pane * 131); bool up = floorAt > 1; q.Id(); byte id = HomeLights.Id(b, up); through = Real(h); honey = HomeLights.City(b) ? (byte)(4 + (b.seed + pane * 7) % 5) : (byte)0;
            Window(h, k, id, new Hole(h.Cx - 1.5f, h.Cx + 1.5f, floorAt + 0.02f, floorAt + 2.45f), (byte)(up ? q.Of(Upst) : q.Of(Down)), dressed ? q.Of(up ? VeilUp : VeilDown) : 0, dressed && q.P(0.42f) ? 1 + q.I(6) : 0); through = false; honey = 0;
            if (det == 3 && !up && dressed) spots.Add(new Spot { what = Spot.Is.Light, at = m.At(new Vector3(h.Cx, Mathf.Lerp(h.y0, h.y1, 0.72f), 0.02f)), c = Stuff.Hex("FFDFA8"), n = 4, yaw = Facing });      // (its light on the ground before it: Town.Evening)
            if (det > 0 && lintel is Stuff l) { float j = det == 3 ? 0.012f : 0; m.Box(h.x0 - 0.17f, h.x1 + 0.17f, h.y1 - 0.003f, h.y1 + 0.17f, 0, 0.045f, l, j); }
            if (shutters is Stuff s && det > 0) Shutters(h, s, off);
            if (box is Color32 c && det > 0) Trough(h, c);
        }
        static readonly int[] Down = { 0, 1, 2, 4, 3, 0, 2 }, Upst = { 5, 6, 5, 4, 5 }, VeilDown = { 1, 2, 1, 0, 4, 1 }, VeilUp = { 1, 2, 4, 1, 3 };
        void Trough(Hole h, Color32 bloom) { int which = bloom.r > 240 && bloom.g < 180 ? 1 : bloom.b > 200 ? 4 : bloom.g > 190 ? 3 : 0; FlowerBox(h.x0 - 0.02f, h.x1 + 0.02f, h.y0 - 0.25f, 0.02f, S("9A806B", Stuff.Wood), which); }
        /// <summary>A shutter: a leaf of planks with two ledges, a heart or a boat cut through it.</summary>
        void Leaf(float x0, float x1, float y0, float y1, in Stuff s, bool right)
        {
            var bd = s.As(Stuff.Boards); m.Box(x0, x1, y0, y1, 0.012f, 0.045f, bd, det == 3 ? 0.006f : 0); if (det < 2) return; foreach (float t in new[] { 0.16f, 0.82f }) { float y = Mathf.Lerp(y0, y1, t); m.Box(x0 + 0.02f, x1 - 0.02f, y - 0.035f, y + 0.035f, 0.045f, 0.062f, s, 0.004f); } if (det < 3) return; float cx = (x0 + x1) / 2, cy = Mathf.Lerp(y0, y1, 0.5f); m.Plate(new[] { new Vector2(cx, cy - 0.055f), new Vector2(cx + 0.05f, cy + 0.01f), new Vector2(cx + 0.026f, cy + 0.045f), new Vector2(cx, cy + 0.025f), new Vector2(cx - 0.026f, cy + 0.045f), new Vector2(cx - 0.05f, cy + 0.01f) }, 0.045f, 0.0465f, Dark); float hx0 = right ? x0 : x1; m.Bar(new Vector3(hx0, y0 + 0.15f, 0.05f), new Vector3(hx0, y0 + 0.27f, 0.05f), 0.012f, 5, Iron); m.Bar(new Vector3(hx0, y1 - 0.27f, 0.05f), new Vector3(hx0, y1 - 0.15f, 0.05f), 0.012f, 5, Iron);
        }
        /// <summary>A door of planks in an oak frame, a worn stone before it, its number beside it.</summary>
        void DoorAt(Hole h, in Stuff paint, bool number = true, bool stone = true, int kind = 3, Stuff? frame = null)
        {
            var k = look; k.frame = Old ? frame ?? Oak : Framed; k.sash = Old ? White : Framed; k.wall = Wall; pane++; through = Real(h); Door(h, kind, paint, k, HomeLights.Id(b, false), h.H + 0.5f); through = false; bool front = facing == 0 && _front.c > _front.a; if (!Old && det > 0 && !front && (age == Age.Fifties || age == Age.Nineties && Plastered && (b.seed & 32) != 0)) m.Band(h.Edge(2), 0.12f, 0.028f, age == Age.Fifties ? White : Sm("FBFAF5", 0.12f), 0.006f);      // (a shop's front frames its door itself)
             if (Old && det > 0 && h.rise <= 0 && !front) m.Box(h.x0 - 0.17f, h.x1 + 0.17f, h.y1 - 0.003f, h.y1 + 0.17f, 0, 0.06f, Oak, det == 3 ? 0.014f : 0);
            if (det > 0 && h.rise > 0) { var e = h.Edge(Seg); e.RemoveAt(0); e.RemoveAt(e.Count - 1); m.Band(e, 0.13f, 0.05f, k.frame, 0.01f); } if (stone) { m.Box(h.Cx - h.W * 0.72f, h.Cx + h.W * 0.72f, -0.3f, 0.035f, 0, 0.62f, Slab, det == 3 ? 0.025f : 0, Mason.L | Mason.R | Mason.Up); }
            if (number && det == 3 && !front) Number(new Vector3(h.x1 + 0.34f, 1.62f, 0.004f), 1 + (b.seed & 63), 0.065f); if (number && !Old && two && !Shopped && (b.kind == "row" || b.kind == "gable" && b.form != 1)) Canopy(h);      // (a low house's eaves are its canopy; a floor that juts out too)
        }
        /// <summary>A stack of bricks (or flints) with its two courses and its pots; smoke comes from here.</summary>
        void Stack(float x, float y, float z0, float z1, float w, float d, in Stuff of, int pots)
        {
            var s = StackOf(of); Home(); if (pots > 0) stacks.Add((x, y, w, d)); float x0 = x - w / 2, x1 = x + w / 2, a = -y - d / 2, c = -y + d / 2; m.Box(x0, x1, z0, z1, a, c, s, 0, Mason.L | Mason.R | Mason.Bk | (det == 0 ? Mason.Up : 0)); if (det == 0) return; if (pots == 0) { m.Box(x0 - 0.02f, x1 + 0.02f, z1 - 0.02f, z1 + 0.05f, a - 0.02f, c + 0.02f, Slab, 0.02f, Mason.All | Mason.Bk); return; }
            if (!Old && age == Age.Now)
            {
                // a smooth box with a lid of metal, and out of it a pipe of steel for each fire, a hat over each
                m.Box(x0 - 0.025f, x1 + 0.025f, z1 - 0.02f, z1 + 0.05f, a - 0.025f, c + 0.025f, Coal, det == 3 ? 0.006f : 0, Mason.All | Mason.Bk); int seg = det == 3 ? 14 : 7; for (int i = 0; i < Mathf.Min(pots, 2); i++)
                {
                    float o = (i - (Mathf.Min(pots, 2) - 1) / 2f) * 0.34f; var q = new Vector3(x + (w >= d ? o : 0), z1 + 0.05f, -y + (w >= d ? 0 : o)); m.Turned(q, Mason.Cut(0.115f, 0, 0.112f, 0.03f, 0.088f, 0.035f, 0.088f, 0.42f, 0.080f, 0.425f, 0.078f, 0.30f), seg, Steel); m.Turned(q + Upw * 0.30f, Mason.Cut(0.080f, 0, 0, 0.001f), seg, Dark); m.Turned(q + Upw * 0.50f, Mason.Cut(0.150f, 0, 0.155f, 0.008f, 0.02f, 0.070f, 0, 0.072f), seg, Steel); if (det == 3) for (int j = 0; j < 3; j++) { float t = j * 2.094f; var v = new Vector3(Mathf.Cos(t), 0, Mathf.Sin(t)) * 0.084f; m.Bar(q + v + Upw * 0.38f, q + v + Upw * 0.53f, 0.006f, 4, Steel); }
                }
                flues.Add(m.At(new Vector3(x, z1 + 0.6f, -y))); return;
            }
            m.Box(x0 - 0.05f, x1 + 0.05f, z1 - 0.30f, z1 - 0.21f, a - 0.05f, c + 0.05f, s.Dark(0.95f), det == 3 ? 0.01f : 0, Mason.All | Mason.Bk); m.Box(x0 - 0.07f, x1 + 0.07f, z1, z1 + 0.11f, a - 0.07f, c + 0.07f, Slab, det == 3 ? 0.014f : 0, Mason.All | Mason.Bk); m.Box(x0 - 0.01f, x1 + 0.01f, z1 + 0.11f, z1 + 0.18f, a - 0.01f, c + 0.01f, BrickDark, 0, Mason.All | Mason.Bk);
            for (int i = 0; i < pots; i++) { bool along = w >= d; float o = (i - (pots - 1) / 2f) * 0.31f; var q = new Vector3(x + (along ? o : 0), z1 + 0.18f, -y + (along ? 0 : o)); m.Turned(q, det == 1 ? Mason.Cut(0.11f, 0, 0.095f, 0.32f, 0.12f, 0.38f, 0, 0.381f) : Mason.Cut(0.12f, 0, 0.105f, 0.05f, 0.095f, 0.30f, 0.125f, 0.33f, 0.125f, 0.39f, 0.09f, 0.395f, 0.08f, 0.3f), det == 3 ? 12 : 6, Clays); if (det > 1) m.Turned(q + Upw * 0.3f, Mason.Cut(0.085f, 0, 0, 0.001f), 6, Dark); }
            flues.Add(m.At(new Vector3(x, z1 + 0.6f, -y)));
        }
        void Bench(float x, float y, float len, in Stuff of, float yaw = 0)
        {
            var s = Seat(of); Home(); if (yaw == 0) _put.Add((x - len / 2, x + len / 2)); if (det == 0) return; var was = m.Here; float a = yaw * Mathf.Deg2Rad; m.Onto(P(x, y, 0), new Vector3(Mathf.Cos(a), 0, -Mathf.Sin(a)), Upw); for (int e = -1; e <= 1; e += 2) m.Box(e * len * 0.38f - 0.06f, e * len * 0.38f + 0.06f, -0.3f, 0.38f, -0.15f, 0.15f, age == Age.Old ? Oak : s.Dark(0.9f), 0.01f, Mason.All | Mason.Bk); m.Box(-len / 2, len / 2, 0.38f, 0.44f, -0.19f, 0.19f, s, det == 3 ? 0.012f : 0, Mason.All | Mason.Bk); Solid(-len / 2, len / 2, 0, 0.44f, -0.19f, 0.19f); m.Here = was;
        }
        void PotAt(float x, float y, float s, int kind = 1) { Home(); _put.Add((x - 0.24f * s, x + 0.24f * s)); if (det < 1) return; if (det == 1) { m.Turned(P(x, y, 0), Mason.Cut(0.13f * s, 0, 0.2f * s, 0.3f * s, 0, 0.301f * s), 5, Clays); return; } Pot(P(x, y, 0), 0.17f * s, 0.3f * s, kind, det == 3 ? 26 : 10, Clays); }
        void BarrelAt(float x, float y, float z = 0, float s = 0.95f, bool water = false)
        {
            if (y < -hy && y > -hy - 1) _put.Add((x - 0.32f * s, x + 0.32f * s));
            if (age != Age.Old && b.kind != "inn") { if (b.kind is "cartshed" or "boathouse" or "roundbarn") DrumAt(x, y, z, s); else CanAt(x, y, z, s); return; }      // (where barrels stood)
            Home(); if (det == 0) return; var at = P(x, y, z); m.Turned(at, Mason.Cut(0.24f * s, 0, 0.30f * s, 0.22f * s, 0.315f * s, 0.42f * s, 0.30f * s, 0.62f * s, 0.245f * s, 0.84f * s, 0.215f * s, 0.84f * s, 0.21f * s, 0.78f * s, 0, 0.781f * s), det == 3 ? 14 : 8, Plank); if (det > 1) foreach (var (z0, r) in new[] { (0.10f, 0.275f), (0.27f, 0.306f), (0.55f, 0.312f), (0.72f, 0.282f) }) m.Turned(at + Upw * (z0 * s), Mason.Cut(r * s, 0, (r + 0.008f) * s, 0.004f, (r + 0.008f) * s, 0.05f * s, r * s, 0.054f * s), det == 3 ? 14 : 8, Iron);
            if (water && det == 3) m.Turned(at + Upw * (0.80f * s), Mason.Cut(0.212f * s, 0, 0, 0.001f), 12, new Stuff(Stuff.Hex("7FA6B0"), Stuff.Metal)); Solid(x - 0.3f * s, x + 0.3f * s, z, z + 0.84f * s, -y - 0.3f * s, -y + 0.3f * s);
        }
        void Logs(float x, float y, float len, bool turned = false)
        {
            Home(); if (det == 0) return; var j = new Dice(b.seed + 53); var was = m.Here; m.Onto(P(x, y, 0), turned ? Vector3.back : Rt, Upw); if (det == 1) { m.Box(-len / 2, len / 2, 0, 0.85f, -0.22f, 0.22f, Bark, 0, Mason.All | Mason.Bk); m.Here = was; return; }
            // thick ones and thin ones, each lying where the ones below let it
            var pile = new List<(float x, float y, float r)>(); for (int row = 0; row < 9; row++) { float a = -len / 2 + (row & 1) * j.R(0, 0.06f); while (true) { float r = j.P(0.22f) ? j.R(0.088f, 0.112f) : j.R(0.048f, 0.084f); a += r; if (a + r > len / 2 + 0.01f) break; float up = r, off = 0; foreach (var o in pile) { float dx = a - o.x, both = r + o.r; if (dx * dx >= both * both) continue; float q = o.y + Mathf.Sqrt(both * both - dx * dx); if (q > up) { up = q; off = Mathf.Abs(dx) / both; } } a += r + 0.003f; if (up + r <= 0.90f && off < 0.72f) pile.Add((a - r - 0.003f, up, r)); } }
            foreach (var o in pile) m.Log(new Vector3(o.x, o.y, 0), o.r, -0.22f + j.R(0, 0.03f), 0.22f + j.R(-0.035f, 0.02f), det == 3 ? 14 : 8, j.R(0, 6.28f), Bark.Dark(j.R(0.66f, 1.02f)), Pale.Dark(j.R(0.84f, 1.03f)));
            m.Here = was; Solid(x - (turned ? 0.22f : len / 2), x + (turned ? 0.22f : len / 2), 0, 0.85f, -y - (turned ? len / 2 : 0.22f), -y + (turned ? len / 2 : 0.22f));
        }
    }
}
