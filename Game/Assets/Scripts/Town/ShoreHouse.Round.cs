using System;
using System.Collections.Generic;
using Together.Build;
using UnityEngine;

namespace Together.Town
{
    /// <summary>
    /// The two of the Shorefolk's buildings that are round, from inside: the barn, one great room under a cone of thatch round an old
    /// ship's mast, with stalls and a hayloft over them; and the windmill, three floors one over the other: a stair that winds up along the
    /// wall from the meal floor to the stones, a ladder from there into the cap, and the wheels that turn as the sails do. A floor plan
    /// has only rooms with corners, so these make their floors, stairs and walls themselves; the plan says what the rooms are and how far
    /// they reach. Directions are in degrees round from the front, on through the left end as one looks at it (90) to the back (180).
    /// </summary>
    public partial class ShoreHouse
    {
        static readonly HashSet<string> _round = new HashSet<string> { "roundbarn", "windmill" };
        /// <summary>A round building: its rooms go with its walls and can't be laid out anew.</summary>
        public static bool Round(TownPlan.Building b) => b.style == TownPlan.Style.shore && _round.Contains(b.kind);

        /// <summary>A ladder: the ends of its rails, and where one stands below and above it (all in the building's own space).</summary>
        public struct Climb { public string id; public Vector3 foot, head, bottom, top; }
        /// <summary>A lantern's light: where, how far it reaches, in which room.</summary>
        public struct Glim { public Vector3 at; public float far; public string room; }

        static Vector3 C(float a, float r, float z) { float q = a * Mathf.Deg2Rad; return P(-Mathf.Sin(q) * r, -Mathf.Cos(q) * r, z); }
        /// <summary>From the space of a house's front (x to the right as one looks at it) into the building's own.</summary>
        static Vector3 Own(Vector3 p) => new Vector3(-p.x, p.y, p.z);

        // ------------------------------------------------------------------ their measures

        const int MillSides = 16, BarnSides = 22;
        const float StoneFloor = 3.33f, CapFloor = 6.10f, StageAt = 292.5f, StonesAt = 330f, BinAt = 306f, HatchAt = 215f, HoistX = 1.13f, HoistY = 0.42f;
        const float StairFrom = 60f, StairStep = 7.5f, WellFrom = 98f, StairIn = 1.42f; const int StairSteps = 17;
        const float LoftFloor = 2.55f, LoftEdge = 0.37f;
        /// <summary>By how much a mill's walls lean in, a metre up.</summary>
        static float MillLean(TownPlan.Building b) => -(b.W / 2) * (1 - 0.66f) * Mathf.Cos(Mathf.PI / MillSides) / b.Eaves;
        /// <summary>From the middle of a mill to its inside walls, at a height.</summary>
        static float MillIn(TownPlan.Building b, float z) => b.W / 2 * Mathf.Cos(Mathf.PI / MillSides) - Band + z * MillLean(b);
        static float BarnIn(TownPlan.Building b) => b.W / 2 * Mathf.Cos(Mathf.PI / BarnSides) - Band;
        /// <summary>How high a cone of thatch lies (q: how far out, 0 to 1; a: round from the front, where it lifts over the doors).</summary>
        static float ConeAt(float z, float up, float brow, float q, float a) { float t = 1 - q, d = Mathf.DeltaAngle(a, 0) / 24f; return z + up * (t + 0.14f * Mathf.Sin(t * Mathf.PI) * -0.5f) + brow * Mathf.Exp(-d * d) * Ease(0.55f, 1, q); }
        float BarnOver(float r, float a) => ConeAt(H - 0.5f, rise + 0.45f, 0.75f, r / (hx + 0.75f), a) - 0.47f;
        /// <summary>A mill's windows and the door to its walk, by the side of the wall they are in (0 the front, on round by the left).</summary>
        static Dictionary<int, List<(float z, bool door)>> MillHoles() => new Dictionary<int, List<(float, bool)>> { [14] = L1(1.35f), [10] = L1(1.35f), [0] = L1(4.5f), [4] = L1(4.7f), [8] = L1(4.9f), [1] = L1(6.75f), [11] = L1(6.55f), [13] = new List<(float, bool)> { (StoneFloor, true) } };
        static List<(float, bool)> L1(float z) => new List<(float, bool)> { (z, false) };
        static readonly Hole MillDoor = new Hole(-0.55f, 0.55f, 0, 2.18f);
        static Hole MillHole(float z, bool door) => door ? new Hole(-0.43f, 0.43f, z, z + 2.06f) : new Hole(-0.31f, 0.31f, z, z + 0.82f);

        // ------------------------------------------------------------------ their rooms

        void RoundRooms()
        {
            PlanDoc.Room All(PlanDoc.Storey s, string name, float r, float from, bool bare) { var q = Room(s, name, -r, r, from, r, "plaster@white", "boards_wide@oak"); q.round = r; if (bare) q.ceil = "none"; return q; }
            if (b.kind == "roundbarn")
            {
                float r = BarnIn(b); All(Up(Floor0, LoftFloor - Floor0 - 0.06f), "Threshing floor", r, -r, true); All(Up(LoftFloor, 3.4f), "Hayloft", r, LoftEdge, true);
                beneath = (x, y) => BarnOver(Mathf.Sqrt(x * x + y * y), Mathf.Atan2(x, -y) * Mathf.Rad2Deg); return;
            }
            float r0 = MillIn(b, Floor0), r1 = MillIn(b, StoneFloor), r2 = MillIn(b, CapFloor); All(Up(Floor0, StoneFloor - Floor0 - 0.06f), "Meal floor", r0, -r0, false); All(Up(StoneFloor, CapFloor - StoneFloor - 0.06f), "Stone floor", r1, -r1, false); All(Up(CapFloor, 4.2f), "Cap floor", r2, -r2, true);
            beneath = (x, y) => H + 0.6f;
        }
        /// <summary>The ways into them: the barn's gate, the mill's door, and the door from the stones out to the walk (which no floor plan has a wall for).</summary>
        void RoundWays(Within w)
        {
            w.real = new HashSet<(int, int, int)>(); var d = w.plan; var g = d.storeys[0];
            if (b.kind == "roundbarn") { d.openings.Add(new PlanDoc.Opening { id = d.tag + "gate0", storey = g.id, kind = "open", axis = 'y', pos = -BarnIn(b), at = 0, w = 2.4f, zt = 2.42f, facade = true }); return; }
            var o = new PlanDoc.Opening { id = d.tag + "front0", storey = g.id, kind = "door", axis = 'y', pos = -MillIn(b, Floor0), at = 0, w = 1.09f, zt = 2.145f, facade = true, leaf = "door_" + Doors[b.accent % Doors.Length] }; d.openings.Add(o); w.doors.Add((o.id, MillDoor, 0));
            w.more.Add(new PlanDoc.Opening { id = d.tag + "stage0", storey = d.storeys[1].id, kind = "door", axis = 'y', pos = 0, at = 0, w = 0.85f, zt = 2.055f, facade = true, leaf = "door_" + Doors[0] });
        }
        /// <summary>Which way round from the front a round building's door is.</summary>
        static float TurnOf(PlanDoc.Opening o) => o.id.EndsWith("stage0", StringComparison.Ordinal) ? StageAt : 0;

        // ------------------------------------------------------------------ a door that stands upright in a wall that leans

        /// <summary>A doorcase of oak in a leaning wall: upright, so that the door hangs true, with cheeks back to the wall and a little hood of boards over it.</summary>
        void Case(Hole h, float lean, in Stuff paint, bool stone)
        {
            float t = 0.13f, z0 = lean * h.y0, zf = z0 + 0.035f, yt = h.y1 + t, zl = z0 - 0.142f; float W(float y) => lean * Mathf.Max(0, y); var was = m.lean; m.lean = 0; pane++;
            if (det == 0) { m.Quad(new Vector3(h.x0, h.y0, W(h.y0) + 0.02f), new Vector3(h.x0, h.y1, W(h.y1) + 0.02f), new Vector3(h.x1, h.y1, W(h.y1) + 0.02f), new Vector3(h.x1, h.y0, W(h.y0) + 0.02f), Out, paint); m.lean = was; return; }
            float e = det == 3 ? 0.012f : 0, low = h.y0 - (stone ? 0.3f : 0.06f); m.Box(h.x0 - t, h.x0, low, yt, zf - 0.06f, zf, Oak, e); m.Box(h.x1, h.x1 + t, low, yt, zf - 0.06f, zf, Oak, e); m.Box(h.x0, h.x1, h.y1, yt, zf - 0.06f, zf, Oak, e, Mason.Up | Mason.Dn);
            for (int s = -1; s <= 1; s += 2)
            {
                float xo = s < 0 ? h.x0 - t : h.x1 + t, xi = s < 0 ? h.x0 - 0.003f : h.x1 + 0.003f; m.Free(new Vector3(xo, low, W(low) - 0.02f), new Vector3(xo, yt, W(yt) - 0.02f), new Vector3(xo, yt, zf - 0.06f), new Vector3(xo, low, zf - 0.06f), new Vector3(s, 0, 0), Oak, 0.9f);
                m.Free(new Vector3(xi, h.y0, W(h.y0) - Band - 0.02f), new Vector3(xi, h.y1, W(h.y1) - Band - 0.02f), new Vector3(xi, h.y1, zf - 0.058f), new Vector3(xi, h.y0, zf - 0.058f), new Vector3(-s, 0, 0), Oak, 0.8f);
            }
            m.Free(new Vector3(h.x0, h.y1 + 0.003f, W(h.y1) - Band - 0.02f), new Vector3(h.x1, h.y1 + 0.003f, W(h.y1) - Band - 0.02f), new Vector3(h.x1, h.y1 + 0.003f, zf - 0.058f), new Vector3(h.x0, h.y1 + 0.003f, zf - 0.058f), Vector3.down, Oak, 0.65f);
            // the hood: boards that throw the rain off
            { float a = h.x0 - t - 0.07f, c = h.x1 + t + 0.07f, y1 = yt + 0.24f, y0 = yt + 0.03f, zo = zf + 0.20f, zi = W(y1) - 0.02f; Vector3 A = new Vector3(a, y1, zi), B = new Vector3(c, y1, zi), Q = new Vector3(c, y0, zo), D = new Vector3(a, y0, zo), dn = Upw * 0.035f; m.Free(A, B, Q, D, Upw, Tar); m.Free(A - dn, B - dn, Q - dn, D - dn, Vector3.down, Shade, 0.7f); m.Free(D, Q, Q - dn, D - dn, Out, Tar, 0.9f); m.Free(A, D, D - dn, A - dn, Vector3.left, Tar, 0.85f); m.Free(B, Q, Q - dn, B - dn, Vector3.right, Tar, 0.85f); if (det == 3) for (int s = -1; s <= 1; s += 2) { float x = s < 0 ? h.x0 - t / 2 : h.x1 + t / 2; Rib(0.022f, Oak, new Vector3(x, yt - 0.24f, zf + 0.01f), new Vector3(x, yt - 0.10f, zf + 0.05f), new Vector3(x, yt + 0.03f, zf + 0.16f)); } }
            m.Box(h.x0, h.x1, h.y0 - 0.06f, h.y0 + 0.004f, W(h.y0) - Band - 0.03f, zf + 0.02f, stone ? Slab : Oak, e); if (stone) m.Box(h.Cx - h.W * 0.85f, h.Cx + h.W * 0.85f, -0.3f, 0.02f, 0, 0.66f, Slab, det == 3 ? 0.025f : 0, Mason.L | Mason.R | Mason.Up);
            if (!hollow) { if (det > 1) Leaf(h.x0 + 0.005f, h.x1 - 0.005f, h.y0 + 0.014f, h.y1 - 0.005f, zl, 0, paint, true, (byte)(1 + (b.seed * 5 + pane * 37) % 249)); else m.Quad(new Vector3(h.x0, h.y0, zl), new Vector3(h.x0, h.y1, zl), new Vector3(h.x1, h.y1, zl), new Vector3(h.x1, h.y0, zl), Out, paint); }
            m.lean = was;
        }

        // ------------------------------------------------------------------ what both are made with

        /// <summary>The inside of one, for the eye.</summary>
        static Timbers RoundCarpentry(TownPlan.Building b, Within w)
        {
            var t = new Timbers { m = new Mason() }; var h = new ShoreHouse(b, 3, null, t.m) { beneath = w.over }; t.m.coat = 255; if (b.kind == "roundbarn") h.BarnInside(t); else h.MillInside(t); return t;
        }
        /// <summary>The inside of one, for the feet: floors, stairs, walls and what stands fast.</summary>
        public static Mason Treads(TownPlan.Building b)
        {
            var m = new Mason(); var h = new ShoreHouse(b, 1, null, m); if (b.kind == "roundbarn") h.BarnInside(null); else h.MillInside(null); return m;
        }

        /// <summary>Four corners of something sawn from a plank: its grain runs along `along`.</summary>
        void Sawn(Vector3 a, Vector3 b1, Vector3 c, Vector3 d, Vector3 n, Vector3 along, in Stuff s, float shade = -1) { var x = Mason.Cross(n, along).normalized; Vector2 U(Vector3 p) => new Vector2(Vector3.Dot(p, x), Vector3.Dot(p, along)); m.Quad(a, b1, c, d, n, n, n, n, U(a), U(b1), U(c), U(d), s, shade); }

        /// <summary>The wall of a round room seen from inside, one flat after the other. (holes: what is cut in it, seen from outside)</summary>
        void RoundWall(int n, float r, float lean, Func<int, float> top, Func<int, List<Hole>> holes, in Stuff s, float dado, in Stuff low)
        {
            for (int i = 0; i < n; i++)
            {
                float a = i * 360f / n, q = a * Mathf.Deg2Rad, k = Mathf.Tan(Mathf.PI / n), up = top(i); m.Face(new Vector3(Mathf.Sin(q) * r, 0, Mathf.Cos(q) * r), a + 180); m.lean = -lean; float Hw(float y) => (r + lean * y) * k; List<Hole> l = null; var cut = holes(i); if (cut != null) { l = new List<Hole>(); foreach (var h in cut) l.Add(new Hole(-h.x1, -h.x0, h.y0, h.y1)); }
                m.Shade = (x, y) => y < 0.5f ? Mathf.Lerp(0.74f, 1, y / 0.5f) : y > up - 0.7f ? Mathf.Lerp(1, 0.72f, (y - up + 0.7f) / 0.7f) : 1; int at = i; float whole = 2 * Hw(up * 0.4f); m.Over = (x, y) => new Vector2((at + x / (2 * Hw(y))) * whole, y);   /* (the pattern goes on from side to side) */ if (dado > 0) m.Wall(new List<(float, float, float)> { (0, -Hw(0), Hw(0)), (dado, -Hw(dado), Hw(dado)) }, 0, l, low, 0.5f); m.Wall(new List<(float, float, float)> { (dado, -Hw(dado), Hw(dado)), (up, -Hw(up), Hw(up)) }, 0, l, s, up - 0.7f); m.Over = null; m.lean = 0; m.Shade = null;
            }
            Home();
        }

        /// <summary>A floor of planks over the round (they run along x), from wall to wall round whatever is left open in it.</summary>
        void Deck(float z, float r, float wide, in Stuff top, in Stuff under, float thick, Func<float, (float a, float b)?> hole = null, float from = -99, float shade = 1)
        {
            Home(); var below = under; var j = new Dice(b.seed + (int)(z * 100)); float y = Mathf.Max(from, -r + 0.01f), to = r - 0.01f; float X(float v) => Mathf.Sqrt(Mathf.Max(0, r * r - v * v)); if (det < 3) wide *= 2;
            while (y < to - 0.001f)
            {
                float e = Mathf.Min(to, y + wide); var c = top.Dark(j.R(0.88f, 1f) * shade); bool cut = false; if (hole != null) for (int i = 0; i <= 4; i++) if (hole(Mathf.Lerp(y, e, i / 4f)) != null) cut = true; int n = cut ? (det == 3 ? 6 : 4) : r - Mathf.Abs(y) < 0.6f || r - Mathf.Abs(e) < 0.6f ? 3 : 1; float seam = det == 3 ? 0.006f : 0;
                for (int i = 0; i < n; i++) { float a = Mathf.Lerp(y, e, i / (float)n), q = Mathf.Lerp(y, e, (i + 1f) / n); var h = cut ? hole((a + q) / 2) : null; if (h == null) Strip(a, q, -X(a), -X(q), X(a), X(q), c, i == n - 1); else { var ha = hole(a) ?? h.Value; var hq = hole(q) ?? h.Value; Strip(a, q, -X(a), -X(q), ha.a, hq.a, c, i == n - 1); Strip(a, q, ha.b, hq.b, X(a), X(q), c, i == n - 1); } }
                y = e;
                void Strip(float a, float q, float l0, float l1, float r0, float r1, in Stuff s, bool last) { r0 = Mathf.Max(l0, r0); r1 = Mathf.Max(l1, r1); if (r0 - l0 < 0.004f && r1 - l1 < 0.004f) return; float g = last ? q - seam : q; Sawn(P(l0, a, z), P(l1, g, z), P(r1, g, z), P(r0, a, z), Upw, Rt, s); if (last && seam > 0) Sawn(P(l1, g - 0.005f, z - 0.0015f), P(l1, q + 0.005f, z - 0.0015f), P(r1, q + 0.005f, z - 0.0015f), P(r1, g - 0.005f, z - 0.0015f), Upw, Rt, s.Dark(0.42f)); if (thick > 0) Sawn(P(l0, a, z - thick), P(l1, q, z - thick), P(r1, q, z - thick), P(r0, a, z - thick), Vector3.down, Rt, below, 0.72f); }
            }
        }
        /// <summary>What a shape with straight sides (its corners in order) leaves open of a floor, plank by plank.</summary>
        static Func<float, (float, float)?> Gap(params Vector2[] p) => y => { float a = 99, c = -99; for (int i = 0; i < p.Length; i++) { Vector2 q = p[i], r = p[(i + 1) % p.Length]; if (q.y > y == r.y > y) continue; float x = q.x + (r.x - q.x) * (y - q.y) / (r.y - q.y); a = Mathf.Min(a, x); c = Mathf.Max(c, x); } return c > a ? (a, c) : ((float, float)?)null; };
        /// <summary>Flat ground of stones, laid round.</summary>
        void Paved(float z, float r, in Stuff s, float shade = 1) { Home(); int n = det == 3 ? 44 : 22, k = det == 3 ? 4 : 1; for (int i = 0; i < n; i++) for (int j = 0; j < k; j++) { float a0 = i * 360f / n, a1 = (i + 1) * 360f / n, r0 = r * j / k, r1 = r * (j + 1) / k; float D(float q) => q > r - 0.7f ? 0.78f : 1; Vector3 A = C(a0, r0, z), B = C(a1, r0, z), E = C(a1, r1, z), F = C(a0, r1, z); if (j == 0) m.Tri(A, E, F, Upw, s, D(r1) * shade); else m.Quad(A, B, E, F, Upw, s, (D(r0) + D(r1)) / 2 * shade); } }
        /// <summary>A box of boards standing at a wall, open at the top, full of something. w along the wall, d out from it.</summary>
        /// <summary>Corn, seen close: the grains that lie uppermost, one by one. at: a place on it, from -1 to 1 either way.</summary>
        void Grains(Func<float, float, Vector3> at, int n, in Stuff s) { var j = new Dice(b.seed + n); for (int i = 0; i < n; i++) { float a = j.F() * 6.283f; m.Leaf(at(j.R(-0.98f, 0.98f), j.R(-0.98f, 0.98f)) + Upw * 0.002f, new Vector3(Mathf.Cos(a), j.R(-0.1f, 0.25f), Mathf.Sin(a)).normalized, Upw, j.R(0.012f, 0.017f), 0.0032f, s.Dark(j.R(0.70f, 1.12f))); } }
        void Bin(float a, float r, float z, float w, float d, float high, float full, in Stuff wood, in Stuff what, bool corn = false)
        {
            Home(); var was = m.Here; m.Onto(C(a, r, z), Tangent(a), Upw); float t = 0.032f, x = w / 2, y = d / 2, e = det == 3 ? 0.006f : 0; int n = det == 3 ? 4 : 1; for (int i = 0; i < n; i++) { float y0 = high * i / n + (i > 0 ? 0.004f : 0), y1 = high * (i + 1) / n; var c = wood.Dark(0.92f + 0.08f * ((i * 3 + (int)a) % 4) / 3f); int s = Mason.All | Mason.Bk; m.Box(-x, x, y0, y1, y - t, y, c, e, s); m.Box(-x, x, y0, y1, -y, -y + t, c, e, s); m.Box(-x, -x + t, y0, y1, -y + t, y - t, c, 0, s); m.Box(x - t, x, y0, y1, -y + t, y - t, c, 0, s); }
            if (det == 3) { int k = 8; Vector3 Q(int i, int j) { float u = i / (float)k * 2 - 1, v = j / (float)k * 2 - 1; return new Vector3(u * (x - t), full + 0.10f * (1 - u * u) * (1 - v * v) + 0.012f * Mathf.Sin(u * 9 + v * 5), v * (y - t)); } for (int i = 0; i < k; i++) for (int j = 0; j < k; j++) m.Free(Q(i, j), Q(i + 1, j), Q(i + 1, j + 1), Q(i, j + 1), Upw, what, 0.95f); if (corn) Grains((u, v) => Q0(u, v), 900, what); Vector3 Q0(float u, float v) => new Vector3(u * (x - t), full + 0.10f * (1 - u * u) * (1 - v * v) + 0.012f * Mathf.Sin(u * 9 + v * 5), v * (y - t)); foreach (float sx in new[] { -1f, 1f }) m.Box(sx * (x + 0.012f) - 0.03f, sx * (x + 0.012f) + 0.03f, 0, high + 0.02f, y, y + 0.025f, Oak, 0.006f, Mason.All | Mason.Bk); }
            else m.Quad(new Vector3(-x, high, -y), new Vector3(-x, high, y), new Vector3(x, high, y), new Vector3(x, high, -y), Upw, wood); m.Here = was;
        }
        /// <summary>Along the wall at a place round it, to the right of whoever looks at the wall from the middle.</summary>
        static Vector3 Tangent(float a) { float q = a * Mathf.Deg2Rad; return new Vector3(-Mathf.Cos(q), 0, -Mathf.Sin(q)); }
        /// <summary>A ladder of two rails and its rungs, from the floor to over the edge of the one above.</summary>
        void LadderAt(Timbers t, string id, Vector3 foot, Vector3 head, Vector3 bottom, Vector3 top)
        {
            if (t != null) t.climbs.Add(new Climb { id = id, foot = Own(foot), head = Own(head), bottom = Own(bottom), top = Own(top) }); if (det < 3) return; Home(); var d = (head - foot).normalized; var s = Mason.Cross(d, new Vector3(d.x, 0, d.z).normalized).normalized * 0.21f; float len = (head - foot).magnitude;
            foreach (float k in new[] { -1f, 1f }) Beam(foot + s * k, head + s * k, 0.05f, 0.075f, Pale, 0.012f); for (float u = 0.26f; u < len - 0.12f; u += 0.27f) { m.Bar(foot + d * u - s * 1.12f, foot + d * u + s * 1.12f, 0.018f, 8, Pale.Dark(0.94f), true); }
        }

        // ------------------------------------------------------------------ the round barn

        void BarnInside(Timbers t)
        {
            float R = BarnIn(b); var straw = Old ? S("BFAA80", Stuff.Thatch) : S("B79A78", Stuff.Boards); var j = new Dice(b.seed + 5); string nm = b.name ?? ""; bool press = nm.Contains("press"), goose = nm.Contains("goose"), hay = nm.Contains("hay"); float U(float r, float a) => BarnOver(r, a);
            Paved(Floor0, R + 0.06f, Cob); { var o = C(0, 0, 0); float f = hx * Mathf.Cos(Mathf.PI / BarnSides); m.Quad(new Vector3(-1.2f, Floor0 - 0.004f, R - 0.3f), new Vector3(1.2f, Floor0 - 0.004f, R - 0.3f), new Vector3(1.2f, Floor0 - 0.004f, f + 0.02f), new Vector3(-1.2f, Floor0 - 0.004f, f + 0.02f), Upw, Cob, 0.95f); }
            // where the corn is threshed: boards round the mast, a hoop of iron about them
            Deck(0.055f, 1.75f, 0.19f, Plank.As(Stuff.Wood), Shade, 0, null, -99, 0.92f); if (det == 3) m.Turned(P(0, 0, Floor0), Mason.Cut(1.80f, 0, 1.80f, 0.030f, 1.785f, 0.034f, 1.735f, 0.034f, 1.735f, 0), 48, Iron); else m.Turned(P(0, 0, 0), Mason.Cut(1.80f, 0, 1.80f, 0.055f, 1.74f, 0.055f), 24, Iron);
            // the wall, with its gate and its slits
            RoundWall(BarnSides, R, 0, i => { float a = i * 360f / BarnSides, k = 180f / BarnSides; return Mathf.Max(U(R, a - k), Mathf.Max(U(R, a), U(R, a + k))) + 0.10f; }, i => i == 0 ? new List<Hole> { new Hole(-5, 5, -1, 2.45f) } : i == 1 ? new List<Hole> { new Hole(0, 5, -1, 2.45f) } : i == BarnSides - 1 ? new List<Hole> { new Hole(-5, 0, -1, 2.45f) } : det == 3 && i % 5 == 3 ? new List<Hole> { new Hole(-0.10f, 0.10f, 1.1f, 1.9f) } : null, Old ? S("C9C4BC", Stuff.Flint) : S("C8AE8C", Stuff.Boards), 0, Old ? Fields : S("C8AE8C", Stuff.Boards));
            // under the thatch: straw, held by hazel rods on the rafters
            int sides = det == 3 ? 44 : 22, rings = det == 3 ? 9 : 3; for (int i = 0; i < sides; i++) for (int k = 0; k < rings; k++) { float a0 = i * 360f / sides, a1 = (i + 1) * 360f / sides, r0 = Mathf.Lerp(0.14f, R + 0.05f, k / (float)rings), r1 = Mathf.Lerp(0.14f, R + 0.05f, (k + 1f) / rings); Vector3 A = C(a0, r0, U(r0, a0)), B = C(a1, r0, U(r0, a1)), E = C(a1, r1, U(r1, a1)), F = C(a0, r1, U(r1, a0)); var g = Mason.Cross(E - A, F - B).normalized; if (g.y > 0) g = -g; m.Quad(A, B, E, F, g, g, g, g, new Vector2(a0 * 0.05f, r0 * 1.3f), new Vector2(a1 * 0.05f, r0 * 1.3f), new Vector2(a1 * 0.05f, r1 * 1.3f), new Vector2(a0 * 0.05f, r1 * 1.3f), straw, Mathf.Lerp(0.62f, 0.86f, r0 / R)); }
            // the mast of some ship, on a stone, with its bands of iron
            m.Turned(P(0, 0, 0), Mason.Cut(0.36f, 0, 0.36f, 0.17f, 0.32f, 0.21f, 0.15f, 0.21f), det == 3 ? 8 : 6, Slab); m.Turned(P(0, 0, 0.2f), Mason.Cut(0.185f, 0, 0.190f, 1.2f, 0.165f, 4.4f, 0.13f, U(0, 90) - 0.24f), det == 3 ? 20 : 6, Ship.As(Stuff.Wood));
            if (det == 3)
            {
                foreach (float z in new[] { 0.42f, 1.55f, 3.45f, 5.9f }) { float r = z < 1.4f ? 0.190f : Mathf.Lerp(0.190f, 0.165f, (z - 1.4f) / 3.2f); if (z > 4.6f) r = Mathf.Lerp(0.165f, 0.13f, (z - 4.6f) / 2.2f); m.Turned(P(0, 0, z), Mason.Cut(r + 0.001f, 0, r + 0.010f, 0.004f, r + 0.010f, 0.066f, r + 0.001f, 0.07f), 20, Iron); }
                m.Turned(P(0, 0, U(0, 90) - 0.46f), Mason.Cut(0.14f, 0, 0.30f, 0.06f, 0.30f, 0.26f, 0.2f, 0.32f), 11, Oak);
                for (int i = 0; i < BarnSides; i++) { float a = (i + 0.5f) * 360f / BarnSides; int n = 6; for (int k = 0; k < n; k++) { float r0 = Mathf.Lerp(R - 0.02f, 0.22f, k / (float)n), r1 = Mathf.Lerp(R - 0.02f, 0.22f, (k + 1f) / n); if (i % 2 == 1 && k >= 4) break; Beam(C(a, r0, U(r0, a) - 0.075f), C(a, r1, U(r1, a) - 0.075f), 0.09f, 0.12f, Rafter, 0.010f); } }
                if (Old) foreach (float r in new[] { 3.55f, 3.05f, 2.55f, 2.05f, 1.55f, 1.05f, 0.6f }) { var l = new List<Vector3>(); int n = r > 2 ? 44 : 22; for (int i = 0; i <= n; i++) { float a = i * 360f / n; l.Add(C(a, r, U(r, a) - 0.010f)); } m.Bar(l, 0.013f, 5, Bark, false); }
                // the plate on the wall that the rafters stand on, and seven of the ship's ribs from the mast up under them
                { var l = new List<Vector3>(); for (int i = 0; i <= 44; i++) { float a = i * 360f / 44; l.Add(C(a, R - 0.06f, U(R - 0.06f, a) - 0.20f)); } m.Bar(l, 0.075f, 6, Oak, false); }
                for (int i = 0; i < 7; i++) { float a = (i + 0.5f) * 360f / 7; Rib(0.055f, Oak, C(a, 0.12f, 3.75f), C(a, 0.55f, 4.02f), C(a, 1.15f, 4.60f), C(a, 1.75f, U(1.75f, a) - 0.17f)); }
            }
            // the gate from inside: its posts and the beam over it
            for (int s = -1; s <= 1; s += 2) Beam(P(s * 1.20f, -R + 0.13f, 0), P(s * 1.20f, -R + 0.13f, 2.45f), 0.20f, 0.18f, Oak, 0.016f); Beam(P(-1.62f, -R + 0.19f, 2.55f), P(1.62f, -R + 0.19f, 2.55f), 0.18f, 0.22f, Oak, 0.016f);

            // the hayloft over the back half: a beam from wall to wall past the mast, joists back to the wall, boards
            float zb = LoftFloor - 0.15f, yb = LoftEdge + 0.09f, X = Mathf.Sqrt(R * R - yb * yb); Beam(P(-X - 0.1f, yb, zb), P(X + 0.1f, yb, zb), 0.19f, 0.20f, Oak, 0.018f);
            for (int s = -1; s <= 1; s += 2) { float x = s * 1.95f; Beam(P(x, yb, 0), P(x, yb, zb - 0.09f), 0.18f, 0.18f, Oak, 0.018f); if (det == 3) { m.Box(x - 0.16f, x + 0.16f, 0, 0.14f, -yb - 0.16f, -yb + 0.16f, Slab, 0.02f, Mason.All | Mason.Bk); for (int q = -1; q <= 1; q += 2) Rib(0.050f, Oak, P(x + q * 0.07f, yb, 1.62f), P(x + q * 0.17f, yb, 2.02f), P(x + q * 0.52f, yb, zb - 0.07f)); } }
            if (det == 3) { for (float x = -3.6f; x < 3.61f; x += 0.6f) Beam(P(x, yb, LoftFloor - 0.105f), P(x, Mathf.Sqrt(R * R - x * x) + 0.05f, LoftFloor - 0.105f), 0.09f, 0.11f, Joist, 0.010f); m.Box(-X, X, LoftFloor - 0.055f, LoftFloor - 0.001f, -LoftEdge - 0.02f, -LoftEdge, Plank.As(Stuff.Wood).Dark(0.9f), 0.004f); }
            Deck(LoftFloor, R + 0.05f, 0.21f, Plank.As(Stuff.Wood), Joist, 0.05f, null, LoftEdge);
            // its rail, open where the ladder comes up and where the hay is thrown down
            void Rail(float x0, float x1) { float y = LoftEdge + 0.06f; int n = Mathf.Max(1, Mathf.RoundToInt((x1 - x0) / 0.95f)); for (int i = 0; i <= n; i++) { float x = Mathf.Lerp(x0, x1, i / (float)n); Beam(P(x, y, LoftFloor), P(x, y, LoftFloor + 0.98f), 0.07f, 0.07f, Oak); } foreach (float z in new[] { 0.5f, 0.92f }) Beam(P(x0, y, LoftFloor + z), P(x1, y, LoftFloor + z), 0.055f, 0.075f, Pale); }
            Rail(-3.45f, -1.42f); Rail(-0.58f, 0.75f); Rail(2.15f, 3.45f);
            LadderAt(t, "loft", P(-1.0f, -0.42f, 0.03f), P(-1.0f, LoftEdge - 0.07f, LoftFloor + 0.98f), P(-1.0f, -0.85f, 0.06f), P(-1.0f, LoftEdge + 0.62f, LoftFloor + 0.05f));
            Heap(1.45f, 2.30f, 1.35f, 0.95f, 0.95f, LoftFloor); Heap(-2.15f, 2.15f, 0.95f, 0.85f, 0.75f, LoftFloor, 7);

            // three stalls under it, each with its manger and its bedding
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * 1.30f, y1 = Mathf.Sqrt(R * R - x * x) + 0.03f, y0 = 1.30f; int n = det == 3 ? 5 : 1; for (int i = 0; i < n; i++) m.Box(x - 0.022f, x + 0.022f, 0.06f + 1.15f * i / n, 0.06f + 1.15f * (i + 1) / n - (det == 3 ? 0.012f : 0), -y1, -y0, Plank.As(Stuff.Wood).Dark(j.R(0.82f, 0.98f)), det == 3 ? 0.008f : 0, Mason.All | Mason.Bk);
                Beam(P(x, y0, 0), P(x, y0, 1.42f), 0.13f, 0.13f, Oak, 0.014f); if (det == 3) { m.Ball(P(x, y0, 1.47f), 0.075f, Oak, 10, 6); Home(); var was = m.Here; m.Onto(P(x, y0 - 0.068f, 0.95f), Rt, Upw); Ring(new Vector3(0, -0.05f, 0.012f), 0.05f, 0.007f, Iron, 14); m.Here = was; Beam(P(x, 2.45f, 0), P(x, 2.45f, 1.25f), 0.09f, 0.09f, Oak, 0.010f); }
            }
            foreach (float a in new[] { 180f, 126f, 234f })
            {
                float w = a == 180 ? 1.55f : 1.25f, r = R - 0.30f; Bin(a, r, 0.28f, w, 0.42f, 0.42f, 0.30f, Plank.As(Stuff.Wood), Hay); Home(); var was = m.Here; m.Onto(C(a, r, 0), Tangent(a), Upw); foreach (float x in new[] { -w / 2 + 0.1f, w / 2 - 0.1f }) m.Box(x - 0.05f, x + 0.05f, 0, 0.28f, -0.18f, 0.18f, Oak, det == 3 ? 0.008f : 0, Mason.All | Mason.Bk);
                if (det == 3) for (int i = 0; i < 90; i++) { var p = new Vector3(j.R(-w / 2 + 0.06f, w / 2 - 0.06f), 0.62f + j.F() * 0.12f, j.R(-0.17f, 0.17f)); m.Leaf(p, new Vector3(j.R(-1, 1), j.R(-0.5f, 0.6f), j.R(-0.8f, 0.8f)).normalized, Upw, 0.26f, 0.009f, Hay.Dark(j.R(0.84f, 1f))); } m.Here = was;
            }
            if (det == 3) { foreach (var (x, y) in new[] { (0f, 2.30f), (-2.25f, 1.75f), (2.25f, 1.75f) }) Strewn(x, y, 0.95f, 0.72f, Floor0, 150, j); Strewn(1.3f, -0.45f, 0.8f, 0.6f, 0.056f, 90, j); Strewn(0.3f, -2.6f, 1.2f, 0.7f, Floor0, 60, j); }

            // what each keeps on its open side
            if (press) Press(2.25f, -1.35f); else if (goose) Nests(272); else Tools(272); if (hay || !press && !goose && b.seed % 2 == 1) Heap(-2.35f, -1.55f, 1.15f, 1.05f, 1.45f, Floor0 - 0.02f, 3); else if (!press) Bin(68, R - 0.36f, Floor0, 1.35f, 0.6f, 0.62f, 0.48f, Plank.As(Stuff.Wood), S("D9B56A", Stuff.Plaster), true);
            if (press) Tools(66);
            // a lantern on an arm from the mast
            Home(); if (det == 3) { var p = C(0, 0.62f, 2.12f); m.Bar(new[] { C(0, 0.16f, 2.62f), C(0, 0.40f, 2.70f), C(0, 0.62f, 2.66f), C(0, 0.62f, 2.47f) }, 0.013f, 7, Iron, true); m.Bar(C(0, 0.17f, 2.32f), C(0, 0.45f, 2.68f), 0.010f, 6, Iron, true); Lantern(p, 1.7f, false); }
            if (t != null) { t.lamps.Add(new Glim { at = Own(C(0, 0.75f, 2.05f)), far = 7.5f, room = "Threshing floor" }); t.lamps.Add(new Glim { at = Own(C(180, 1.6f, LoftFloor + 1.55f)), far = 4.6f, room = "Hayloft" }); }
        }
        /// <summary>Straw lying about on a floor.</summary>
        void Strewn(float x, float y, float rx, float ry, float z, int n, Dice j) { Home(); for (int i = 0; i < n; i++) { float a = j.F() * 6.283f, q = Mathf.Sqrt(j.F()); m.Leaf(P(x + Mathf.Cos(a) * rx * q, y + Mathf.Sin(a) * ry * q, z + 0.006f + 0.02f * j.F()), new Vector3(j.R(-1, 1), j.R(-0.03f, 0.08f), j.R(-1, 1)).normalized, Upw, j.R(0.18f, 0.34f), 0.010f, Hay.Dark(j.R(0.80f, 1f))); } }

        /// <summary>What hangs on the barn's wall: a fork, a rake, a flail, a sieve, a horse's collar, a coil of rope, each on its peg.</summary>
        void Tools(float a)
        {
            if (det < 3) return; float R = BarnIn(b), q = a * Mathf.Deg2Rad; m.Face(new Vector3(Mathf.Sin(q) * (R - 0.17f), 0, Mathf.Cos(q) * (R - 0.17f)), a + 180); var ash = S("D8BC90", Stuff.Wood); m.Box(-1.05f, 1.05f, 1.70f, 1.82f, -0.02f, 0.02f, Oak, 0.008f, Mason.All | Mason.Bk); foreach (float x in new[] { -0.95f, 0.95f }) m.Box(x - 0.04f, x + 0.04f, 1.66f, 1.86f, -0.10f, -0.02f, Oak, 0.006f); void Peg(float x, float y = 1.76f) => m.Bar(new Vector3(x, y, 0), new Vector3(x, y + 0.02f, 0.11f), 0.013f, 7, ash, true);
            // a hay fork, tines up
            { float x = -0.86f; Peg(x - 0.05f); Peg(x + 0.05f); m.Bar(new Vector3(x, 0.28f, 0.07f), new Vector3(x, 1.86f, 0.07f), 0.017f, 8, ash, true); m.Turned(new Vector3(x, 1.80f, 0.07f), Mason.Cut(0.022f, 0, 0.024f, 0.08f, 0.012f, 0.10f), 8, Iron); foreach (int s in new[] { -1, 0, 1 }) m.Bar(new[] { new Vector3(x, 1.88f, 0.07f), new Vector3(x + s * 0.075f, 1.94f, 0.08f), new Vector3(x + s * 0.095f, 2.08f, 0.10f), new Vector3(x + s * 0.09f, 2.22f, 0.085f) }, 0.0065f, 6, Iron, true); }
            // a wooden rake
            { float x = -0.52f; Peg(x - 0.05f); Peg(x + 0.05f); m.Bar(new Vector3(x, 0.22f, 0.07f), new Vector3(x, 1.90f, 0.07f), 0.015f, 8, ash, true); m.Box(x - 0.27f, x + 0.27f, 1.89f, 1.93f, 0.05f, 0.09f, ash, 0.008f, Mason.All | Mason.Bk); for (int i = 0; i < 10; i++) { float u = Mathf.Lerp(-0.25f, 0.25f, i / 9f); m.Bar(new Vector3(x + u, 1.91f, 0.085f), new Vector3(x + u, 1.90f, 0.165f), 0.006f, 5, ash, true); } for (int s = -1; s <= 1; s += 2) m.Bar(new Vector3(x, 1.68f, 0.07f), new Vector3(x + s * 0.13f, 1.90f, 0.07f), 0.007f, 5, ash); }
            // a flail: two sticks and a thong
            { float x = -0.20f; Peg(x); m.Bar(new Vector3(x - 0.02f, 0.62f, 0.05f), new Vector3(x - 0.02f, 1.84f, 0.05f), 0.014f, 8, ash, true); m.Bar(new[] { new Vector3(x - 0.02f, 1.84f, 0.05f), new Vector3(x + 0.01f, 1.90f, 0.06f), new Vector3(x + 0.05f, 1.86f, 0.06f), new Vector3(x + 0.06f, 1.80f, 0.06f) }, 0.006f, 5, Bark); m.Bar(new Vector3(x + 0.06f, 1.80f, 0.06f), new Vector3(x + 0.075f, 1.12f, 0.06f), 0.021f, 8, ash.Dark(0.9f), true); }
            // a horse's collar
            { float x = 0.18f; Peg(x); var l = new List<Vector3>(); for (int i = 0; i <= 26; i++) { float u = i / 26f * 6.2832f; l.Add(new Vector3(x + Mathf.Sin(u) * 0.17f * (1 - 0.18f * Mathf.Cos(u)), 1.50f + Mathf.Cos(u) * 0.27f, 0.075f)); } m.Bar(l, 0.052f, 9, S("7A4B36", Stuff.Cloth), false); for (int s = -1; s <= 1; s += 2) { var k = new List<Vector3>(); for (int i = 0; i <= 10; i++) { float u = Mathf.Lerp(0.25f, 2.9f, i / 10f) * s; k.Add(new Vector3(x + Mathf.Sin(u) * 0.205f * (1 - 0.18f * Mathf.Cos(u)), 1.50f + Mathf.Cos(u) * 0.31f, 0.105f)); } m.Bar(k, 0.013f, 7, ash, true); } }
            // a sieve, its mesh drawn tight
            { float x = 0.58f, y = 1.52f; Peg(x); var was = m.Here; m.Onto(new Vector3(x, y, 0.02f), Rt, Out); m.Turned(Vector3.zero, Mason.Cut(0.205f, 0, 0.215f, 0, 0.215f, 0.09f, 0.205f, 0.09f, 0.205f, 0), 28, ash); m.Here = was; for (int i = -6; i <= 6; i++) { float u = i * 0.030f, w = Mathf.Sqrt(0.205f * 0.205f - u * u); m.Bar(new Vector3(x + u, y - w, 0.045f), new Vector3(x + u, y + w, 0.045f), 0.0016f, 3, Bark); m.Bar(new Vector3(x - w, y + u, 0.047f), new Vector3(x + w, y + u, 0.047f), 0.0016f, 3, Bark); } }
            // rope, coiled
            { float x = 0.90f; Peg(x); for (int k = 0; k < 5; k++) { var l = new List<Vector3>(); float r = 0.155f + 0.008f * (k % 3); for (int i = 0; i <= 22; i++) { float u = i / 22f * 6.2832f; l.Add(new Vector3(x + Mathf.Sin(u) * r * 0.72f, 1.76f - r * 1.02f + Mathf.Cos(u) * r * 1.15f, 0.035f + k * 0.017f)); } m.Bar(l, 0.010f, 6, Rope, false); } m.Bar(new[] { new Vector3(x + 0.05f, 1.46f, 0.07f), new Vector3(x + 0.06f, 1.30f, 0.06f), new Vector3(x + 0.03f, 1.12f, 0.05f) }, 0.010f, 6, Rope, true); }
            Home();
        }
        /// <summary>Boxes for the geese and hens to lay in, two rows of three against the wall, straw and an egg or two in them.</summary>
        void Nests(float a)
        {
            Home(); var was = m.Here; m.Onto(C(a, BarnIn(b) - 0.42f, Floor0), Tangent(a), Upw); var w = Plank.As(Stuff.Wood); var j = new Dice(b.seed + 23); if (det < 3) { m.Box(-1.05f, 1.05f, 0.18f, 1.36f, -0.24f, 0.24f, w, 0, Mason.All | Mason.Bk); m.Here = was; return; }
            foreach (float x in new[] { -1.03f, -0.345f, 0.345f, 1.03f }) m.Box(x - 0.018f, x + 0.018f, 0, 1.36f, -0.24f, 0.24f, w.Dark(0.92f), 0.005f, Mason.All | Mason.Bk); foreach (float y in new[] { 0.22f, 0.78f, 1.34f }) m.Box(-1.07f, 1.07f, y - 0.018f, y + 0.018f, -0.25f, 0.26f, w, 0.005f, Mason.All | Mason.Bk); m.Box(-1.05f, 1.05f, 0.22f, 1.34f, -0.25f, -0.235f, w.Dark(0.8f), 0, Mason.All | Mason.Bk);
            var egg = S("F6EEDF", Stuff.Plaster); for (int r = 0; r < 2; r++) { float y = 0.24f + r * 0.56f; m.Box(-1.03f, 1.03f, y - 0.01f, y + 0.12f, 0.20f, 0.225f, w.Dark(0.97f), 0.005f, Mason.All | Mason.Bk); for (int i = 0; i < 3; i++) { float x = -0.69f + i * 0.69f; m.Turned(new Vector3(x, y, 0), Mason.Cut(0.27f, 0, 0.25f, 0.10f, 0.15f, 0.085f, 0, 0.06f), 12, Hay); for (int k = 0; k < 46; k++) { float u = j.F() * 6.283f, v = j.R(0.10f, 0.23f); m.Leaf(new Vector3(x + Mathf.Cos(u) * v, y + 0.07f + 0.04f * j.F(), Mathf.Sin(u) * v * 0.85f), new Vector3(-Mathf.Sin(u) + j.R(-0.4f, 0.4f), j.R(-0.1f, 0.35f), Mathf.Cos(u)).normalized, Upw, 0.18f, 0.008f, Hay.Dark(j.R(0.8f, 1f))); } int n = (i + r + b.seed) % 3; for (int k = 0; k < n; k++) { m.Turned(new Vector3(x + (k - 0.5f) * 0.085f, y + 0.065f, 0.02f * k), Mason.Cut(0, 0, 0.022f, 0.006f, 0.034f, 0.026f, 0.030f, 0.052f, 0.016f, 0.074f, 0, 0.080f), 12, egg); } } }
            m.Here = was;
        }
        /// <summary>The cider press: a bed of oak, two posts, the screw between them, a basket of staves full of pulp, and a tub for what runs out.</summary>
        void Press(float x, float y)
        {
            Home(); var was = m.Here; m.Onto(P(x, y, Floor0), new Vector3(0.62f, 0, 0.78f), Upw); float e = det == 3 ? 0.016f : 0; int All = Mason.All | Mason.Bk; foreach (float s in new[] { -0.62f, 0.62f }) { m.Box(s - 0.09f, s + 0.09f, 0, 0.36f, -0.42f, 0.42f, Oak, e, All); m.Box(s - 0.10f, s + 0.10f, 0.36f, 2.18f, -0.10f, 0.10f, Oak, e, All); }
            m.Box(-0.86f, 0.86f, 0.36f, 0.50f, -0.44f, 0.44f, Oak.Dark(0.95f), e, All); m.Box(-0.94f, 0.94f, 1.78f, 2.08f, -0.13f, 0.13f, Oak, e, All);
            if (det < 3) { m.Turned(new Vector3(0, 0.5f, 0), Mason.Cut(0.36f, 0, 0.36f, 0.62f, 0, 0.62f), 12, Pale); m.Turned(new Vector3(0, 1.1f, 0), Mason.Cut(0.09f, 0, 0.09f, 1.3f), 6, Pale); m.Turned(new Vector3(0, 0, 0.72f), Mason.Cut(0.24f, 0, 0.27f, 0.34f, 0, 0.34f), 10, Pale); m.Here = was; return; }
            // the stone tray with its lip, the basket, what is in it, and the board that presses on it
            m.Turned(new Vector3(0, 0.50f, 0), Mason.Cut(0.43f, 0, 0.44f, 0.05f, 0.41f, 0.06f, 0.395f, 0.022f, 0, 0.022f), 30, Slab); m.Box(-0.05f, 0.05f, 0.505f, 0.53f, 0.38f, 0.60f, Slab, 0.006f, All); for (int i = 0; i < 26; i++) { float a = i * 360f / 26 * Mathf.Deg2Rad; var d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)); var w0 = m.Here; m.Onto(d * 0.335f + Upw * 0.53f, Mason.Cross(Upw, d), Upw); m.Box(-0.031f, 0.031f, 0, 0.60f, -0.010f, 0.010f, Pale.Dark(0.86f + 0.14f * ((i * 7) % 5) / 4f), 0.004f, All); m.Here = w0; }
            foreach (float z in new[] { 0.60f, 0.83f, 1.06f }) m.Turned(new Vector3(0, z, 0), Mason.Cut(0.346f, 0, 0.352f, 0.002f, 0.352f, 0.034f, 0.346f, 0.036f), 30, Iron); m.Turned(new Vector3(0, 0.55f, 0), Mason.Cut(0.322f, 0, 0.322f, 0.44f, 0.20f, 0.455f, 0, 0.45f), 24, S("B98A4E", Stuff.Rubble)); m.Turned(new Vector3(0, 1.00f, 0), Mason.Cut(0.30f, 0, 0.31f, 0.01f, 0.31f, 0.055f, 0, 0.06f), 24, Oak); m.Box(-0.26f, 0.26f, 1.06f, 1.16f, -0.07f, 0.07f, Oak, 0.012f, All);
            // the screw, its thread cut round it, and the bar one walks round with
            m.Turned(new Vector3(0, 1.16f, 0), Mason.Cut(0.062f, 0, 0.062f, 1.22f, 0, 1.23f), 14, Pale); { var l = new List<Vector3>(); int n = 15 * 14; for (int i = 0; i <= n; i++) { float a = i / 14f * 6.2832f; l.Add(new Vector3(Mathf.Sin(a) * 0.066f, 1.36f + 0.98f * i / n, Mathf.Cos(a) * 0.066f)); } m.Bar(l, 0.013f, 5, Pale.Dark(0.9f), true); } m.Turned(new Vector3(0, 1.16f, 0), Mason.Cut(0.11f, 0, 0.115f, 0.02f, 0.115f, 0.15f, 0.07f, 0.17f), 12, Oak); m.Bar(new Vector3(-0.62f, 1.24f, 0.26f), new Vector3(0.62f, 1.24f, -0.26f), 0.021f, 9, S("D8BC90", Stuff.Wood), true);
            // the tub under the lip, half full
            m.Turned(new Vector3(0, 0, 0.72f), Mason.Cut(0.225f, 0, 0.25f, 0.30f, 0.25f, 0.33f, 0.225f, 0.33f, 0.205f, 0.02f), 22, Pale); foreach (float z in new[] { 0.06f, 0.24f }) m.Turned(new Vector3(0, z, 0.72f), Mason.Cut(0.229f + z * 0.083f, 0, 0.235f + z * 0.083f, 0.002f, 0.237f + z * 0.083f, 0.026f, 0.231f + z * 0.083f, 0.028f), 22, Iron); m.Turned(new Vector3(0, 0.19f, 0.72f), Mason.Cut(0.216f, 0, 0, 0.001f), 22, S("C98A34", Stuff.Plaster)); m.Here = was;
        }

        // ------------------------------------------------------------------ the windmill

        void MillInside(Timbers t)
        {
            float lean = MillLean(b), r0 = MillIn(b, 0); float R(float z) => r0 + lean * z; var j = new Dice(b.seed + 5); var holes = MillHoles(); var plank = Plank.As(Stuff.Wood); var meal = S("F4ECDA", Stuff.Plaster); int All = Mason.All | Mason.Bk;
            RoundWall(MillSides, r0, lean, i => H - 0.045f, i => { var l = new List<Hole>(); if (i == 0) l.Add(new Hole(MillDoor.x0, MillDoor.x1, -1, MillDoor.y1)); if (holes.TryGetValue(i, out var u)) foreach (var (z, door) in u) if (door) { var h = MillHole(z, true); l.Add(h); } else if (det == 3) { var h = MillHole(z, false); l.Add(new Hole(h.x0 + 0.085f, h.x1 - 0.085f, h.y0 + 0.085f, h.y1 - 0.085f)); } return l; }, LimeWash, 0.9f, S("DDD6CB", Stuff.Flint));
            // (boards round the two doors on the room's side)
            foreach (var (h, a) in new[] { (MillDoor, 0f), (MillHole(StoneFloor, true), StageAt) }) { float q = a * Mathf.Deg2Rad; m.Face(new Vector3(Mathf.Sin(q) * r0, 0, Mathf.Cos(q) * r0), a + 180); m.lean = -lean; float e = det == 3 ? 0.008f : 0; m.Box(h.x0 - 0.09f, h.x0, h.y0, h.y1 + 0.10f, -0.06f, 0.034f, Oak, e); m.Box(h.x1, h.x1 + 0.09f, h.y0, h.y1 + 0.10f, -0.06f, 0.034f, Oak, e); m.Box(h.x0, h.x1, h.y1, h.y1 + 0.10f, -0.06f, 0.034f, Oak, e, Mason.Up | Mason.Dn); m.lean = 0; } Home();
            Paved(Floor0, R(0) + 0.05f, S("C7BEB2", Stuff.Rubble));

            // ---- the stair, winding up along the wall
            float rise1 = (StoneFloor - Floor0) / StairSteps; float Za(float a) => Floor0 + rise1 * (a - StairFrom) / StairStep; var tread = plank; for (int k = 1; k < StairSteps; k++)
            {
                float a0 = StairFrom + (k - 1) * StairStep, a1 = a0 + StairStep, z = Floor0 + rise1 * k, ro = R(z) + 0.05f, an = a0 - (det == 3 ? 1.1f : 0), th = 0.042f; var c = tread.Dark(j.R(0.88f, 1f)); var along = (C((a0 + a1) / 2, 1, 0) - C(0, 0, 0)).normalized; var fw = (C(a0 + 1, 1, 0) - C(a0, 1, 0)).normalized;
                float ab = a1 + (det == 3 ? 0.8f : 0); Sawn(C(an, StairIn, z), C(an, ro, z), C(ab, ro, z), C(ab, StairIn, z), Upw, along, c); Sawn(C(an, StairIn, z - th), C(an, ro, z - th), C(ab, ro, z - th), C(ab, StairIn, z - th), Vector3.down, along, c, 0.7f); Sawn(C(an, StairIn, z - th), C(an, StairIn, z), C(an, ro, z), C(an, ro, z - th), -fw, along, c.Dark(0.94f)); if (det == 3) Sawn(C(ab, StairIn, z - th), C(ab, StairIn, z), C(ab, ro, z), C(ab, ro, z - th), fw, along, c.Dark(0.80f), 0.75f);
                // (the board upright under its edge, seen from both sides)
                Sawn(C(a0, StairIn, z - rise1), C(a0, StairIn, z - th), C(a0, ro, z - th), C(a0, ro, z - rise1), -fw, along, c.Dark(0.82f)); if (det == 3) Sawn(C(a0 + 0.6f, StairIn, z - rise1 - th), C(a0 + 0.6f, StairIn, z - th), C(a0 + 0.6f, ro, z - th), C(a0 + 0.6f, ro, z - rise1 - th), fw, along, c.Dark(0.78f), 0.75f);
            }
            { float a = StairFrom + (StairSteps - 1) * StairStep, ro = R(StoneFloor) + 0.05f; var al = (C(a, 1, 0) - C(0, 0, 0)).normalized; m.Free(C(a, StairIn, StoneFloor - rise1), C(a, StairIn, StoneFloor - 0.004f), C(a, ro, StoneFloor - 0.004f), C(a, ro, StoneFloor - rise1), C(a - 5, 1, 0) - C(a, 1, 0), tread.Dark(0.82f)); }
            // the string it hangs in on its open side, its rail and its balusters
            { int n = StairSteps - 1, cut = det == 3 ? 2 : 1; for (int i = 0; i < n * cut; i++) { float a0 = StairFrom - 1 + (n * StairStep + 1) * i / (n * cut), a1 = StairFrom - 1 + (n * StairStep + 1) * (i + 1f) / (n * cut), z0 = Za(a0) + rise1 + 0.02f, z1 = Za(a1) + rise1 + 0.02f, l0 = Mathf.Max(0, Za(a0) - 0.16f), l1 = Mathf.Max(0, Za(a1) - 0.16f), ri = StairIn - 0.045f, ro = StairIn + 0.005f; Vector3 up = (C(a1, 1, z1) - C(a0, 1, z0)).normalized, mid = (C((a0 + a1) / 2, 1, 0) - C(0, 0, 0)).normalized; Sawn(C(a0, ri, l0), C(a0, ri, z0), C(a1, ri, z1), C(a1, ri, l1), -mid, up, Oak); Sawn(C(a0, ro, l0), C(a0, ro, z0), C(a1, ro, z1), C(a1, ro, l1), mid, up, Oak, 0.8f); m.Free(C(a0, ri, z0), C(a0, ro, z0), C(a1, ro, z1), C(a1, ri, z1), Upw, Oak); m.Free(C(a0, ri, l0), C(a0, ro, l0), C(a1, ro, l1), C(a1, ri, l1), Vector3.down, Oak, 0.6f); } }
            {
                float rr = StairIn - 0.02f, aEnd = StairFrom + (StairSteps - 1) * StairStep; var l = new List<Vector3>(); for (float a = StairFrom + 1; a <= aEnd - 5; a += det == 3 ? 3.75f : 15f) l.Add(C(a, rr, Za(a) + rise1 + 0.88f)); l.Add(C(aEnd - 3, rr, StoneFloor + 0.95f)); m.Bar(l, 0.030f, det == 3 ? 9 : 4, Oak, true);
                if (det == 3) for (int k = 1; k < StairSteps - 1; k++) foreach (float o in new[] { 2.4f, 6.1f }) { float a = StairFrom + (k - 1) * StairStep + o; m.Turned(C(a, rr, Za(a) + rise1 + 0.01f), Mason.Cut(0.013f, 0, 0.013f, 0.18f, 0.021f, 0.24f, 0.013f, 0.31f, 0.012f, 0.86f), 7, Pale); }
                foreach (float a in new[] { StairFrom + 0.5f }) { m.Turned(C(a, rr, 0), Mason.Cut(0.055f, 0, 0.055f, 0.86f, 0.070f, 0.88f, 0.070f, 0.93f, 0.045f, 0.95f, 0.062f, 1.01f, 0.040f, 1.08f, 0, 1.10f), det == 3 ? 12 : 6, Oak); }
                // and round the well on the floor above
                var top = new List<Vector3>(); var low = new List<Vector3>(); void Post(Vector3 p) => m.Turned(p, Mason.Cut(0.036f, 0, 0.036f, 0.97f, 0, 1.0f), det == 3 ? 8 : 4, Oak); for (float a = aEnd - 3; a >= WellFrom - 0.1f; a -= (aEnd - 3 - WellFrom) / 6f) { var p = C(a, rr, StoneFloor); Post(p); top.Add(p + Upw * 0.93f); low.Add(p + Upw * 0.48f); } var w0 = C(WellFrom - 1.5f, (rr + R(StoneFloor)) / 2, StoneFloor); Post(w0); var w1 = C(WellFrom - 1.5f, R(StoneFloor + 0.9f) + 0.02f, StoneFloor); foreach (var (q, z) in new[] { (top, 0.93f), (low, 0.48f) }) { q.Add(w0 + Upw * z); q.Add(w1 + Upw * z); m.Bar(q, 0.026f, det == 3 ? 8 : 4, Oak, true); }
            }

            // ---- the floor of the stones, on its beams
            float wt = -Mathf.Sin(WellFrom * Mathf.Deg2Rad) / Mathf.Cos(WellFrom * Mathf.Deg2Rad); (float, float)? Well(float y) { if (y <= 0) return null; float a = -Mathf.Min(wt * y, 9), c = -Mathf.Sqrt(Mathf.Max(0, StairIn * StairIn - y * y)); a = Mathf.Max(a, -Mathf.Sqrt(Mathf.Max(0, (R(StoneFloor) + 0.06f) * (R(StoneFloor) + 0.06f) - y * y))); return c > a + 0.002f ? (a, c) : ((float, float)?)null; }
            Deck(StoneFloor, R(StoneFloor) + 0.06f, 0.20f, plank, Joist, 0.05f, Well); if (det == 3)
            {
                float zj = StoneFloor - 0.05f - 0.075f, Rj = R(zj) + 0.05f; foreach (float x in new[] { -1.75f, -1.05f, -0.35f, 0.35f, 1.05f, 1.75f }) { float far = Mathf.Sqrt(Rj * Rj - x * x), to = x > 0 ? far : -x < StairIn ? Mathf.Sqrt(StairIn * StairIn - x * x) : -x / wt; Beam(P(x, -far, zj), P(x, to, zj), 0.11f, 0.15f, Joist, 0.012f); }
                for (float a = WellFrom; a < 179; a += 13.67f) Beam(C(a, StairIn - 0.02f, zj), C(a + 13.67f, StairIn - 0.02f, zj), 0.08f, 0.24f, Oak, 0.010f); Beam(C(WellFrom, StairIn - 0.02f, zj), C(WellFrom, Rj, zj), 0.10f, 0.24f, Oak, 0.010f);
                Beam(P(-Rj, -0.02f, zj - 0.20f), P(Rj, -0.02f, zj - 0.20f), 0.22f, 0.26f, Oak, 0.02f); for (int s = -1; s <= 1; s += 2) Rib(0.055f, Oak, P(s * 0.09f, -0.02f, 2.15f), P(s * 0.22f, -0.02f, 2.62f), P(s * 0.62f, -0.02f, zj - 0.32f));
            }
            Beam(P(0, -0.02f, 0), P(0, -0.02f, StoneFloor - 0.45f), 0.24f, 0.24f, Oak, 0.02f); if (det == 3) { m.Box(-0.20f, 0.20f, 0, 0.16f, -0.18f, 0.22f, Slab, 0.02f, All); foreach (float z in new[] { 1.35f, 1.62f }) m.Bar(P(0.12f, -0.02f, z), P(0.22f, -0.02f, z + 0.035f), 0.011f, 6, Iron, true); }

            // ---- the stones: the still one, the hoop of boards round both, the horse with its hopper on it
            {
                float sr = StonesOut; var c0 = C(StonesAt, sr, StoneFloor); m.Turned(c0, Mason.Cut(0.66f, 0, 0.66f, 0.13f, 0.62f, 0.15f, 0, 0.15f), det == 3 ? 30 : 12, Slab); m.Turned(c0 + Upw * 0.15f, Mason.Cut(0.60f, 0, 0.585f, 0.44f, 0.57f, 0.465f, 0.13f, 0.475f, 0.12f, 0.46f, 0.12f, 0.30f), det == 3 ? 30 : 12, Pale.As(Stuff.Boards));
                if (det == 3)
                {
                    foreach (float z in new[] { 0.20f, 0.36f, 0.52f }) { float r = Mathf.Lerp(0.60f, 0.585f, (z - 0.15f) / 0.44f); m.Turned(c0 + Upw * z, Mason.Cut(r + 0.001f, 0, r + 0.007f, 0.003f, r + 0.007f, 0.035f, r + 0.001f, 0.038f), 30, Iron); }
                    var was = m.Here; m.Onto(c0 + Upw * 0.62f, Tangent(StonesAt), Upw); foreach (float x in new[] { -0.33f, 0.33f }) foreach (float z in new[] { -0.33f, 0.33f }) Beam(new Vector3(x * 1.12f, 0, z * 1.12f), new Vector3(x * 0.88f, 0.42f, z * 0.88f), 0.045f, 0.045f, Oak, 0.008f); foreach (int s in new[] { -1, 1 }) { Beam(new Vector3(-0.34f, 0.40f, s * 0.30f), new Vector3(0.34f, 0.40f, s * 0.30f), 0.045f, 0.055f, Oak, 0.008f); Beam(new Vector3(s * 0.30f, 0.44f, -0.34f), new Vector3(s * 0.30f, 0.44f, 0.34f), 0.045f, 0.055f, Oak, 0.008f); }
                    // the hopper, wide at the top, the corn in it, and the shoe that shakes it down
                    float ht = 0.80f, hb = 0.20f, wt2 = 0.36f, wb = 0.07f; var bw = Pale.As(Stuff.Wood); for (int q = 0; q < 4; q++) { var f = q == 0 ? new Vector3(0, 0, 1) : q == 1 ? new Vector3(1, 0, 0) : q == 2 ? new Vector3(0, 0, -1) : new Vector3(-1, 0, 0); var s = new Vector3(f.z, 0, -f.x); Vector3 A = f * wb - s * wb + Upw * hb, B = f * wb + s * wb + Upw * hb, D = f * wt2 + s * wt2 + Upw * ht, E = f * wt2 - s * wt2 + Upw * ht, inn = -f * 0.018f; m.Free(A, B, D, E, f, bw.Dark(0.92f + 0.03f * q)); m.Free(A + inn, B + inn, D + inn, E + inn, -f + Upw * 0.3f, bw.Dark(0.85f), 0.8f); m.Free(D, E, E + inn, D + inn, Upw, bw); }
                    { float y = 0.68f, w = Mathf.Lerp(wb, wt2, (y - hb) / (ht - hb)) - 0.012f; int k = 8; var corn = S("DDB768", Stuff.Plaster); Vector3 Q(int a, int c) { float u = a / (float)k * 2 - 1, v = c / (float)k * 2 - 1; return new Vector3(u * w, y - 0.09f * Mathf.Exp(-(u * u + v * v) * 3) + 0.03f * (u * u + v * v), v * w); } for (int a = 0; a < k; a++) for (int c = 0; c < k; c++) m.Free(Q(a, c), Q(a + 1, c), Q(a + 1, c + 1), Q(a, c + 1), Upw, corn); Grains((u, v) => new Vector3(u * w, y - 0.09f * Mathf.Exp(-(u * u + v * v) * 3) + 0.03f * (u * u + v * v), v * w), 700, corn); }
                    m.Box(-0.09f, 0.09f, 0.10f, 0.16f, -0.12f, 0.26f, bw, 0.006f, All); m.Bar(new[] { new Vector3(0.09f, 0.13f, 0.24f), new Vector3(0.24f, 0.26f, 0.30f), new Vector3(0.30f, 0.42f, 0.32f) }, 0.004f, 5, Rope); m.Here = was;
                }
                else m.Turned(c0 + Upw * 0.6f, Mason.Cut(0.42f, 0, 0.42f, 0.8f, 0, 0.8f), 6, Pale);
                // the runner that was taken out to be dressed, leaning on the wall, its furrows showing
                float al = 38f; Home(); var h0 = m.Here; var lp = C(al, R(StoneFloor + 0.5f) - 0.30f, StoneFloor + 0.485f); m.Onto(lp, Tangent(al), (Upw + (C(al, 1, 0) - C(0, 0, 0)) * 0.30f).normalized); var in_ = m.Here; m.Onto(Vector3.zero, Rt, Out); m.Turned(new Vector3(0, -0.075f, 0), Mason.Cut(0, 0, 0.48f, 0, 0.50f, 0.02f, 0.50f, 0.13f, 0.48f, 0.15f, 0.08f, 0.15f, 0.07f, 0.10f), det == 3 ? 34 : 12, Slab); m.Here = in_;
                if (det == 3) for (int k = 0; k < 10; k++) for (int f = 0; f < 3; f++) { float a = k * 36f * Mathf.Deg2Rad, off = 0.045f + f * 0.075f, from = 0.12f + f * 0.075f, to = Mathf.Sqrt(0.47f * 0.47f - off * off); var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0); var s = new Vector3(-d.y, d.x, 0); Vector3 p = d * from + s * off + Out * 0.0765f, q = d * to + s * off + Out * 0.0765f; m.Quad(p - s * 0.007f, p + s * 0.007f, q + s * 0.007f, q - s * 0.007f, Out, Slab.Dark(0.62f)); } m.Here = h0;
            }
            // ---- the meal comes down a spout into its bin on the floor below
            { Home(); Vector3 a = C(StonesAt, 1.42f, StoneFloor - 0.05f), c = C(BinAt, R(1) - 0.40f, 0.98f); Beam(a, C(StonesAt, 1.42f, StoneFloor - 0.42f), 0.17f, 0.17f, Pale, 0.006f); Beam(C(StonesAt, 1.42f, StoneFloor - 0.36f), c, 0.15f, 0.15f, Pale, 0.006f); Bin(BinAt, R(0.4f) - 0.34f, Floor0, 0.86f, 0.56f, 0.80f, 0.60f, plank, meal); if (det == 3) { var d = (c - C(StonesAt, 1.42f, StoneFloor - 0.36f)).normalized; m.Turned(c - Upw * 0.36f, Mason.Cut(0.03f, 0, 0.045f, 0.20f, 0.055f, 0.36f), 7, meal); } }
            // sacks: full ones by the bin and round the wall, one on its way up on the hoist
            foreach (var (a, r, i) in new[] { (276f, 0.34f, 0), (262f, 0.30f, 1), (250f, 0.36f, 2), (263f, 0.78f, 3), (205f, 0.34f, 4), (192f, 0.38f, 5) }) { var p = C(a, R(0.3f) - r, 0); Sack(p.x, -p.z, i, Floor0); } foreach (var (a, r, i) in new[] { (74f, 0.36f, 1), (258f, 0.36f, 2), (246f, 0.32f, 0) }) { var p = C(a, R(StoneFloor + 0.3f) - r, 0); Sack(p.x, -p.z, i, StoneFloor); }
            Home(); Bin(78, R(StoneFloor + 0.4f) - 0.76f, StoneFloor, 0.8f, 0.5f, 0.66f, 0.50f, plank, S("DDB768", Stuff.Plaster), true);
            {
                Sack(HoistX, HoistY, 2, 1.22f); float zd = H - 0.42f; if (det == 3)
                {
                    m.Bar(P(HoistX, HoistY, 1.80f), P(HoistX, HoistY, zd), 0.011f, 6, Rope); m.Turned(P(HoistX, HoistY, 1.79f), Mason.Cut(0.05f, 0, 0.055f, 0.012f, 0.05f, 0.024f), 9, Rope);
                    // the trap it goes through on either floor: two leaves with a bite cut out of each
                    foreach (float z in new[] { StoneFloor, CapFloor }) { m.Box(HoistX - 0.37f, HoistX + 0.37f, z, z + 0.012f, -HoistY - 0.37f, -HoistY + 0.37f, Oak, 0.004f); for (int s = -1; s <= 1; s += 2) { float x0 = s < 0 ? HoistX - 0.33f : HoistX + 0.004f, x1 = s < 0 ? HoistX - 0.004f : HoistX + 0.33f; m.Box(x0, x1, z + 0.012f, z + 0.026f, -HoistY - 0.33f, -HoistY + 0.33f, plank.Dark(0.9f + 0.05f * s), 0.005f); foreach (float v in new[] { -0.22f, 0.22f }) m.Box(s < 0 ? x0 - 0.03f : x1 - 0.18f, s < 0 ? x0 + 0.18f : x1 + 0.03f, z + 0.026f, z + 0.031f, -HoistY + v - 0.017f, -HoistY + v + 0.017f, Iron, 0.002f); } m.Turned(P(HoistX, HoistY, z + 0.022f), Mason.Cut(0.055f, 0, 0.055f, 0.008f, 0.02f, 0.009f), 14, Dark); }
                    // the drum up under the cap, on two bearers
                    float l = 0.62f; var q0 = P(HoistX, HoistY - l / 2, zd + 0.10f); m.Bar(q0, P(HoistX, HoistY + l / 2, zd + 0.10f), 0.085f, 20, Pale, true); for (int k = 0; k < 7; k++) { var g = new List<Vector3>(); for (int i = 0; i <= 14; i++) { float a = i / 14f * 6.2832f; g.Add(P(HoistX + Mathf.Sin(a) * 0.095f, HoistY - 0.06f + k * 0.021f, zd + 0.10f + Mathf.Cos(a) * 0.095f)); } m.Bar(g, 0.0105f, 5, Rope, false); }
                    foreach (int s in new[] { -1, 1 }) { float y = HoistY + s * (l / 2 + 0.05f), far = Mathf.Sqrt(Mathf.Max(0.1f, R(zd) * R(zd) - y * y)); Beam(P(0.55f, y, zd + 0.10f), P(far + 0.06f, y, zd + 0.10f), 0.09f, 0.11f, Oak, 0.010f); } Beam(P(0.55f, -Mathf.Sqrt(R(zd) * R(zd) - 0.3f), zd + 0.02f), P(0.55f, Mathf.Sqrt(R(zd) * R(zd) - 0.3f), zd + 0.02f), 0.12f, 0.12f, Oak, 0.012f);
                }
                else m.Turned(P(HoistX, HoistY, 1.8f), Mason.Cut(0.03f, 0, 0.03f, 1.4f), 4, Rope);
            }

            // ---- the ladder up into the cap, and the floor there
            {
                float hr = 1.52f, hw = 0.36f; Vector2 H2(float x, float r) { var v = C(HatchAt, r, 0) + Tangent(HatchAt) * x; return new Vector2(v.x, -v.z); } var gap = Gap(H2(-hw, hr - 0.36f), H2(hw, hr - 0.36f), H2(hw, hr + 0.36f), H2(-hw, hr + 0.36f)); Deck(CapFloor, R(CapFloor) + 0.06f, 0.18f, plank, Joist, 0.05f, gap);
                if (det == 3)
                {
                    float zj = CapFloor - 0.05f - 0.065f, Rj = R(zj) + 0.05f; foreach (float y in new[] { -1.55f, -0.95f, -0.35f, 0.35f }) { float far = Mathf.Sqrt(Rj * Rj - y * y); Beam(P(-far, y, zj), P(far, y, zj), 0.10f, 0.13f, Joist, 0.012f); } { float far = Mathf.Sqrt(Rj * Rj - 0.95f * 0.95f); Beam(P(-far, 0.95f, zj), P(0.28f, 0.95f, zj), 0.10f, 0.13f, Joist, 0.012f); far = Mathf.Sqrt(Rj * Rj - 1.55f * 1.55f); Beam(P(-far, 1.55f, zj), P(0.36f, 1.55f, zj), 0.10f, 0.13f, Joist, 0.012f); }
                    var was = m.Here; m.Onto(C(HatchAt, hr, CapFloor), Tangent(HatchAt), Upw); foreach (int s in new[] { -1, 1 }) { m.Box(s * (hw + 0.03f) - 0.035f, s * (hw + 0.03f) + 0.035f, -0.18f, 0.045f, -0.42f, 0.42f, Oak, 0.008f, All); m.Box(-hw, hw, -0.18f, 0.045f, s * 0.39f - 0.035f, s * 0.39f + 0.035f, Oak, 0.008f, All); } m.Here = was; m.Turned(P(0, 0, CapFloor), Mason.Cut(0.24f, 0, 0.24f, 0.03f, 0.22f, 0.04f, 0.135f, 0.04f), 16, Oak);
                }
                LadderAt(t, "cap", C(HatchAt, 1.16f, StoneFloor), C(HatchAt, 1.62f, CapFloor + 0.95f), C(HatchAt, 0.86f, StoneFloor + 0.05f), C(HatchAt, 0.78f, CapFloor + 0.05f));
            }
            // where the great upright shaft stands, and what holds its head
            m.Box(-0.22f, 0.22f, StoneFloor, StoneFloor + 0.13f, -0.22f, 0.22f, Oak, det == 3 ? 0.014f : 0, All); if (det == 3) m.Turned(P(0, 0, StoneFloor + 0.13f), Mason.Cut(0.10f, 0, 0.095f, 0.07f, 0.06f, 0.09f), 14, Iron); else { m.Turned(P(0, 0, StoneFloor), Mason.Cut(0.13f, 0, 0.13f, 5.3f), 6, Oak); }
            Cap(t);
            if (t != null) { t.lamps.Add(new Glim { at = Own(C(20, 1.2f, 2.35f)), far = 5.6f, room = "Meal floor" }); t.lamps.Add(new Glim { at = Own(C(250, 0.9f, StoneFloor + 2.0f)), far = 5.0f, room = "Stone floor" }); t.lamps.Add(new Glim { at = Own(C(60, 0.8f, CapFloor + 1.9f)), far = 4.8f, room = "Cap floor" }); }
            if (det == 3) { Home(); foreach (var (a, z) in new[] { (34f, 2.05f), (258f, StoneFloor + 1.95f), (48f, CapFloor + 1.55f) }) { var o = C(a, R(z) - 0.26f, z); m.Bar(new[] { C(a, R(z + 0.45f), z + 0.45f), C(a, R(z) - 0.16f, z + 0.50f), C(a, R(z) - 0.26f, z + 0.46f), C(a, R(z) - 0.26f, z + 0.27f) }, 0.010f, 6, Iron, true); Lantern(o, 1.25f, false); } }
        }
        const float StonesOut = 1.1625f;

        /// <summary>The mill's cap from inside: the curb it turns on, and the round roof over it with its ribs and its ridge.</summary>
        void Cap(Timbers t)
        {
            const float len = CapLen; float turn = CapTurn(b), rc = MillIn(b, H) + 0.10f; m.Face(new Vector3(0, H + 0.1f, 0), turn + 90); var d = new Dice(b.seed + 17); var wood = Ship.As(Stuff.Wood); int n = det == 3 ? 22 : 8, k = det == 3 ? 9 : 3; float U(int i) => -1 + 2f * i / n; Vector3 At(float u, float v, float o, int s) => Vault(CapTop, CapLen, CapWide, CapDeep, u, v, o, s) - Upw * (o < -0.045f ? 0.06f * (1 - v) : 0);
            for (int s = -1; s <= 1; s += 2) for (int q = 0; q < k; q++) { var c = wood.Dark(d.R(0.78f, 0.95f)); float v0 = q / (float)k, v1 = (q + 1f) / k; for (int i = 0; i < n; i++) { Vector3 a = At(U(i), v0, -0.05f, s), b1 = At(U(i + 1), v0, -0.05f, s), c1 = At(U(i + 1), v1, -0.05f, s), d1 = At(U(i), v1, -0.05f, s); var g = Mason.Cross(c1 - a, d1 - b1).normalized; if (Vector3.Dot(g, new Vector3(0, -0.35f, s)) < 0) g = -g; m.Quad(a, b1, c1, d1, g, g, g, g, new Vector2(v0 * 2, i * len / n), new Vector2(v0 * 2, (i + 1) * len / n), new Vector2(v1 * 2, (i + 1) * len / n), new Vector2(v1 * 2, i * len / n), c, Mathf.Lerp(0.66f, 0.92f, v0)); } }
            foreach (float e in new[] { -0.965f, 0.965f }) for (int q = 0; q < k; q++) m.Free(At(e, q / (float)k, -0.03f, -1), At(e, (q + 1f) / k, -0.03f, -1), At(e, (q + 1f) / k, -0.03f, 1), At(e, q / (float)k, -0.03f, 1), new Vector3(-Mathf.Sign(e), 0, 0), wood.Dark(0.86f), 0.8f);
            // boards that close it from underneath, out past the tower's wall; the wall's top is turned in to meet them
            int nb = det == 3 ? 40 : 14; float Ub(int i) => -0.985f + 1.97f * i / nb; for (int s = -1; s <= 1; s += 2) for (int i = 0; i < nb; i++) { Vector3 a = At(Ub(i), 1, 0.012f, s), b1 = At(Ub(i + 1), 1, 0.012f, s); Vector3 In(Vector3 p) { float h = Mathf.Abs(p.x) < rc ? Mathf.Sqrt(rc * rc - p.x * p.x) : 0; float w = Mathf.Abs(p.z); return new Vector3(p.x, p.y, Mathf.Sign(p.z == 0 ? -s : p.z) * Mathf.Min(h, w)); } var ia = In(a); var ib = In(b1); m.Free(a, b1, ib, ia, Vector3.down, wood.Dark(0.8f), 0.7f); }
            { int nn = 32; float Level(float x) { float u = Mathf.Clamp(x / (len / 2), -0.985f, 0.985f); return At(u, 1, -0.04f, 1).y; } float r1 = MillIn(b, H - 0.05f) - 0.015f; { var l = new List<Vector3>(); for (int i = 0; i <= nn; i++) l.Add(new Vector3(Mathf.Cos(i * 6.2832f / nn) * r1, -0.16f, Mathf.Sin(i * 6.2832f / nn) * r1)); m.Bar(l, 0.055f, det == 3 ? 8 : 4, Oak, false); } for (int i = 0; i < nn; i++) { float a0 = i * 6.2832f / nn, a1 = (i + 1) * 6.2832f / nn; Vector3 A = new Vector3(Mathf.Cos(a0) * r1, -0.15f, Mathf.Sin(a0) * r1), B = new Vector3(Mathf.Cos(a1) * r1, -0.15f, Mathf.Sin(a1) * r1), E = new Vector3(Mathf.Cos(a1) * rc, Level(Mathf.Cos(a1) * rc) + 0.01f, Mathf.Sin(a1) * rc), F = new Vector3(Mathf.Cos(a0) * rc, Level(Mathf.Cos(a0) * rc) + 0.01f, Mathf.Sin(a0) * rc); m.Free(A, B, E, F, -(A + B), Oak, 0.85f); } }
            if (det < 3) return; { var l = new List<Vector3>(); for (int i = 0; i <= 32; i++) { float a = i * 6.2832f / 32; l.Add(new Vector3(Mathf.Cos(a) * (rc - 0.05f), 0.02f, Mathf.Sin(a) * (rc - 0.05f))); } m.Bar(l, 0.06f, 6, Oak, false); }
            for (int i = 0; i < 9; i++) { float u = Mathf.Lerp(-0.88f, 0.84f, i / 8f); for (int s = -1; s <= 1; s += 2) { var l = new List<Vector3>(); for (int q = 0; q <= 9; q++) l.Add(At(u, 1 - q / 9f, -0.085f, s) - (q == 9 ? Upw * 0.05f : Vector3.zero)); m.Bar(l, 0.045f, 6, Oak, true); } } { var l = new List<Vector3>(); for (int i = 1; i < n - 1; i++) l.Add(At(U(i), 0, 0, 1) - Upw * 0.11f); m.Bar(l, 0.065f, 6, Oak, true); }
            // what the wind shaft lies in, before and behind, and the beam that holds the head of the upright one
            foreach (var (x, w) in new[] { (1.62f, 0.24f), (-1.55f, 0.20f) }) { float y = HalfAt(x) - 0.02f; Beam(new Vector3(x, 0.72f, -y), new Vector3(x, 0.72f, y), 0.22f, w, Oak, 0.016f); m.Box(x - 0.13f, x + 0.13f, 0.82f, 0.96f, -0.24f, 0.24f, Slab, 0.02f, Mason.All | Mason.Bk); } { float y = HalfAt(0) - 0.02f; Beam(new Vector3(0, 0.47f, -y), new Vector3(0, 0.47f, y), 0.20f, 0.16f, Oak, 0.016f); }
            Home(); float HalfAt(float x) => Mathf.Abs(At(x / (len / 2), 0.93f, -0.05f, 1).z);
        }

        // ------------------------------------------------------------------ the wheels, which turn

        /// <summary>How high the walk round the mill lies, and how far round the sails are when none of the four hangs over it (every quarter turn).</summary>
        public const float WalkAt = 3.3f, SailsClear = 84f;
        /// <summary>Just inside the door that leads out to the walk (a place in the building's own space).</summary>
        public static bool ByStageDoor(Vector3 q) => (new Vector2(q.x, q.z) - new Vector2(Own(C(StageAt, 2.1f, 0)).x, Own(C(StageAt, 2.1f, 0)).z)).sqrMagnitude < 0.8f * 0.8f;
        /// <summary>How many times round the upright shaft goes for once of the sails, and the stone's spindle for once of the shaft: by their cogs.</summary>
        public const int BrakeCogs = 40, Staves = 14, SpurCogs = 48, NutCogs = 14;
        /// <summary>Where the wind shaft's middle is, and the spindle of the stones (in the building's own space).</summary>
        public static Vector3 ShaftAt(TownPlan.Building b) => new Vector3(0, b.Eaves + 1.23f, 0);
        public static Vector3 SpindleAt => Own(C(StonesAt, StonesOut, 0));
        public static float SpindleTurn => StonesAt - 180;
        /// <summary>The wheels of a mill: 0 the wind shaft with the brake wheel on it (along +z), 1 the upright shaft with the lantern wheel under
        /// the cap and the great wheel over the stones, 2 the spindle of the stones with its nut.</summary>
        public static Mason Wheels(TownPlan.Building b, int which)
        {
            var m = new Mason(); var h = new ShoreHouse(b, 3, null, m); m.Face(Vector3.zero, 0); var ap = S("E0C79C", Stuff.Wood); float turn = CapTurn(b);
            if (which == 0)
            {
                var was = m.Here; m.Onto(new Vector3(0, 0, -2.25f), Rt, Out); m.Turned(Vector3.zero, Mason.Cut(0, 0, 0.09f, 0, 0.09f, 0.10f, 0.15f, 0.12f, 0.17f, 0.4f, 0.20f, 2.4f, 0.20f, 5.30f, 0.17f, 5.45f), 10, Oak); foreach (float z in new[] { 0.16f, 3.72f, 3.95f }) m.Turned(new Vector3(0, z, 0), Mason.Cut(0.17f, 0, 0.207f, 0.002f, 0.207f, 0.07f, 0.17f, 0.072f), 14, Iron);
                m.Turned(new Vector3(0, 2.72f, 0), Mason.Cut(0.87f, 0, 1.08f, 0, 1.08f, 0.16f, 0.87f, 0.16f, 0.87f, 0), 40, Oak); m.Turned(new Vector3(0, 2.77f, 0), Mason.Cut(1.081f, 0, 1.088f, 0.002f, 1.088f, 0.058f, 1.081f, 0.06f), 40, Iron); m.Here = was;
                foreach (int s in new[] { -1, 1 }) { h.Beam(new Vector3(-0.97f, s * 0.265f, 0.53f), new Vector3(0.97f, s * 0.265f, 0.53f), 0.13f, 0.10f, Oak, 0.012f); h.Beam(new Vector3(s * 0.265f, -0.97f, 0.58f), new Vector3(s * 0.265f, 0.97f, 0.58f), 0.13f, 0.10f, Oak, 0.012f); }
                for (int i = 0; i < BrakeCogs; i++) { float a = i * Mathf.PI * 2 / BrakeCogs; var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0); h.Beam(d * 0.98f + Out * 0.48f, d * 0.98f + Out * 0.30f, 0.052f, 0.060f, ap, 0.010f); }
            }
            else if (which == 1)
            {
                float y = b.Eaves + 0.25f; m.Turned(new Vector3(0, StoneFloor + 0.19f, 0), Mason.Cut(0.035f, 0, 0.035f, 0.08f, 0.12f, 0.10f, 0.125f, 0.16f, 0.125f, y + 0.12f - StoneFloor - 0.19f, 0.05f, y + 0.14f - StoneFloor - 0.19f, 0.05f, y + 0.22f - StoneFloor - 0.19f), 8, Oak); foreach (float z in new[] { StoneFloor + 0.42f, 4.9f, 7.4f }) m.Turned(new Vector3(0, z, 0), Mason.Cut(0.12f, 0, 0.133f, 0.002f, 0.133f, 0.05f, 0.12f, 0.052f), 12, Iron);
                foreach (float o in new[] { -0.155f, 0.105f }) m.Turned(new Vector3(0, y + o, 0), Mason.Cut(0.10f, 0, 0.405f, 0, 0.41f, 0.006f, 0.41f, 0.044f, 0.405f, 0.05f, 0.10f, 0.05f), 26, Oak); for (int i = 0; i < Staves; i++) { float a = (i + 0.5f) * Mathf.PI * 2 / Staves; var d = new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a)); m.Bar(d * 0.343f + Upw * (y - 0.12f), d * 0.343f + Upw * (y + 0.12f), 0.026f, 8, ap); }
                y = 5.55f; m.Turned(new Vector3(0, y - 0.07f, 0), Mason.Cut(0.72f, 0, 0.88f, 0, 0.88f, 0.14f, 0.72f, 0.14f, 0.72f, 0), 48, Oak); for (int i = 0; i < 6; i++) { float a = i * Mathf.PI / 3; var d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)); h.Beam(d * 0.09f + Upw * y, d * 0.76f + Upw * y, 0.10f, 0.10f, Oak, 0.012f); } m.Turned(new Vector3(0, y - 0.10f, 0), Mason.Cut(0.12f, 0, 0.20f, 0, 0.20f, 0.20f, 0.12f, 0.20f), 12, Oak);
                for (int i = 0; i < SpurCogs; i++) { float a = (StonesAt - turn + i * 360f / SpurCogs) * Mathf.Deg2Rad; var d = new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a)); h.Beam(d * 0.86f + Upw * y, d * 0.965f + Upw * y, 0.050f, 0.058f, ap, 0.010f); }
            }
            else
            {
                float y = 5.55f; m.Turned(new Vector3(0, StoneFloor + 0.52f, 0), Mason.Cut(0.030f, 0, 0.030f, 1.45f, 0.034f, 1.5f, 0.034f, 1.95f, 0.02f, 2.02f, 0.02f, 2.36f), 8, Iron); m.Turned(new Vector3(0, y - 0.075f, 0), Mason.Cut(0.03f, 0, 0.185f, 0, 0.19f, 0.006f, 0.19f, 0.144f, 0.185f, 0.15f, 0.03f, 0.15f), 20, Oak);
                for (int i = 0; i < NutCogs; i++) { float a = (i + 0.5f) * Mathf.PI * 2 / NutCogs; var d = new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a)); h.Beam(d * 0.17f + Upw * y, d * 0.275f + Upw * y, 0.045f, 0.055f, ap, 0.010f); }
            }
            return m;
        }
    }
}
