using System;
using System.Collections.Generic;
using System.Linq;
using Together.Build;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.Town
{
    /// <summary>
    /// A town building opened up, to go into. Its outside stays as it was, but its glass is real glass and its doors
    /// open. Inside is a house like hers: a floor plan (Build/PlanDoc.cs) with a storey for each of the building's
    /// floors and a window wherever its front has one. It is built by the same builder as her house, turned to stand
    /// along its street, and it can be changed with the same floor plan tools. The plan is kept with the building in
    /// the island's changes (TownEdits), so it is saved and every guest has it.
    ///
    /// Between the face of the front and the rooms lies the wall's depth (Band): the front's window openings carry on
    /// through it (their reveals), the glass stands where the front had it, and the rooms' own walls start behind.
    /// </summary>
    public static class Opened
    {
        /// <summary>How deep the outside walls are: from the face of the front to the rooms' wall line.</summary>
        public const float Band = 0.40f;

        /// <summary>Plan to world for a building: where it stands, turned to its street (the same as Town.Where).</summary>
        public static Matrix4x4 Frame(TownPlan.Building b) { var o = b.Out; return Matrix4x4.TRS(PlanDoc.World(b.x, b.y, b.z), Quaternion.LookRotation(new Vector3(-o.x, 0, -o.y)), Vector3.one); }
        /// <summary>Where floor f of a kit building starts, above its doorstep.</summary>
        public static float FloorAt(int f) => f == 0 ? 0 : 4f + (f - 1) * 3.2f;
        static float FloorHigh(int f) => f == 0 ? 4f : 3.2f;
        /// <summary>The key its rooms and its owner go by: "town:b123", or "town:b123/1" for the second house on a plot of several.</summary>
        public static string Key(string id, int i, int of) => of > 1 ? $"town:{id}/{i}" : "town:" + id;
        /// <summary>Both opened up, and the same outside (only their insides or names differ).</summary>
        public static bool SameOutside(TownPlan.Building a, TownPlan.Building b) => a != null && b != null && (a.Open && b.Open || ShoreHouse.Roomy(a) && ShoreHouse.Roomy(b)) && a.id == b.id && a.style == b.style && a.x == b.x && a.y == b.y && a.ang == b.ang && a.w == b.w && a.d == b.d && a.floors == b.floors && a.wall == b.wall && a.accent == b.accent && a.seed == b.seed && a.shop == b.shop && a.kind == b.kind && a.l == b.l && a.t == b.t && a.hi == b.hi && a.pitch == b.pitch && a.roof == b.roof && a.form == b.form && a.trade == b.trade;

        // ------------------------------------------------------------------ the openings in its front

        /// <summary>An opening in the front: which side (0 front, 1 left as you face it... as TownKit.Walls), which floor,
        /// its outline along the wall (u) and up (h, above the doorstep), how deep its glass or door stands, and the door
        /// in it if there is one.</summary>
        public class Gap
        {
            public int side, floor; public List<Vector2> hull; public float depth, u0, u1, h0, h1;
            public bool door; public float du0, du1, dtop;
            public bool glass = true;
        }

        class PartGaps { public readonly List<(List<Vector2> hull, float depth)> glass = new List<(List<Vector2>, float)>(); public List<Vector2> door; public float doorDepth; }
        static readonly Dictionary<string, PartGaps> _parts = new Dictionary<string, PartGaps>();
        static readonly object _gate = new object();
        static int _mainThread = -1;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Main0() => _mainThread = System.Threading.Thread.CurrentThread.ManagedThreadId;

        /// <summary>The panes and the door of one wall piece, read from its model: its glass by the triangles that join, the
        /// door as all of its door.</summary>
        static PartGaps Of(string id)
        {
            lock (_gate) if (_parts.TryGetValue(id, out var got)) return got;
            // (a game with no screen, a host with nobody's eyes on it, never read the kit's shapes for drawing: read here,
            // on the game's own thread; elsewhere wait for it rather than remember a wall with no openings)
            var p = TownKit.Get(id); bool main = System.Threading.Thread.CurrentThread.ManagedThreadId == _mainThread;
            if (p == null && main) p = TownKit.Read(id);
            var r = new PartGaps();
            if (p != null)
            {
                int n = p.v.Length; var up = new int[n]; for (int i = 0; i < n; i++) up[i] = i;
                int Find(int i) { while (up[i] != i) { up[i] = up[up[i]]; i = up[i]; } return i; }
                void Join(int a, int b) { a = Find(a); b = Find(b); if (a != b) up[a] = b; }
                var same = new Dictionary<Vector3Int, int>();
                for (int i = 0; i < n; i++)
                {
                    if (p.s[i] != TownKit.Slot.Glass) continue;
                    var k = Vector3Int.RoundToInt(p.v[i] * 1000f); if (same.TryGetValue(k, out int j)) Join(i, j); else same[k] = i;
                }
                for (int t = 0; t + 2 < p.t.Length; t += 3) if (p.s[p.t[t]] == TownKit.Slot.Glass && p.s[p.t[t + 1]] == TownKit.Slot.Glass && p.s[p.t[t + 2]] == TownKit.Slot.Glass) { Join(p.t[t], p.t[t + 1]); Join(p.t[t], p.t[t + 2]); }
                var groups = new Dictionary<int, List<int>>();
                for (int i = 0; i < n; i++) if (p.s[i] == TownKit.Slot.Glass) { int g = Find(i); if (!groups.TryGetValue(g, out var l)) groups[g] = l = new List<int>(); l.Add(i); }
                foreach (var l in groups.Values)
                {
                    float dmin = float.MaxValue, dmax = float.MinValue; foreach (int i in l) { dmin = Mathf.Min(dmin, -p.v[i].z); dmax = Mathf.Max(dmax, -p.v[i].z); }
                    if (dmax - dmin > 0.03f || dmin < 0.04f) continue;      // (not a pane in the wall: a lamp's glass, standing out)
                    var hull = Hull(l.Select(i => new Vector2(p.v[i].x, p.v[i].y)));
                    if (Area(hull) < 0.08f) continue;
                    r.glass.Add((hull, dmax));
                }
                var door = new List<Vector2>(); float dd = 0;
                for (int i = 0; i < n; i++) if (p.s[i] == TownKit.Slot.Door && -p.v[i].z > 0.02f) { door.Add(new Vector2(p.v[i].x, p.v[i].y)); dd = Mathf.Max(dd, -p.v[i].z); }
                if (door.Count >= 3) { r.door = Hull(door); r.doorDepth = dd; }
                // a doorway piece whose doors are glass in a metal frame (the tall and the deco buildings): its door is the
                // biggest pane standing on the step, door-sized
                else if (id.EndsWith("_g_door"))
                {
                    var best = r.glass.Where(gl => { Bounds2(gl.hull, out var lo, out var hi); return lo.y < 0.4f && hi.x - lo.x > 0.8f && hi.y - lo.y > 1.9f; }).OrderByDescending(gl => Area(gl.hull)).FirstOrDefault();
                    if (best.hull != null) { r.door = best.hull; r.doorDepth = best.depth; }
                }
            }
            if (p != null || main) lock (_gate) _parts[id] = r;
            return r;
        }

        /// <summary>Every opening in a kit building's walls, floor by floor, as TownKit.Walls lays its pieces (sides a
        /// neighbour stands against have none).</summary>
        public static List<Gap> Gaps(TownPlan.Building b, float[] hid)
        {
            hid = hid ?? new float[4]; var l = new List<Gap>(); string st = "city_" + b.style + "_";
            for (int f = 0; f < b.floors; f++)
            {
                float y = FloorAt(f), top = y + FloorHigh(f);
                for (int side = 0; side < 4; side++)
                {
                    if (hid[side & 3] >= top - 0.05f) continue;
                    int n = side % 2 == 0 ? b.w : b.d; float half = n * 1.5f;
                    for (int k = 0; k < n; k++)
                    {
                        var pg = Of(st + TownKit.PieceId(b, f, side, k)); float cx = half - 1.5f - k * 3;
                        List<Vector2> Shift(List<Vector2> h) => h.Select(q => new Vector2(q.x + cx, q.y + y)).ToList();
                        var door = pg.door != null ? Shift(pg.door) : null; bool used = false;
                        foreach (var (hull, depth) in pg.glass)
                        {
                            var g = Make(side, f, Shift(hull), depth);
                            if (door != null)
                            {
                                Bounds2(door, out var a, out var c);
                                if (a.x < g.u1 && c.x > g.u0) { g.door = true; g.du0 = a.x; g.du1 = c.x; g.dtop = c.y; used = true; }
                            }
                            l.Add(g);
                        }
                        if (door != null && !used)
                        {
                            var g = Make(side, f, door, pg.doorDepth); g.glass = false; g.door = true; g.du0 = g.u0; g.du1 = g.u1; g.dtop = Spring(door);
                            l.Add(g);
                        }
                    }
                }
            }
            return l;
        }
        static Gap Make(int side, int f, List<Vector2> hull, float depth)
        {
            Bounds2(hull, out var a, out var c);
            return new Gap { side = side, floor = f, hull = hull, depth = depth, u0 = a.x, u1 = c.x, h0 = a.y, h1 = c.y };
        }
        static void Bounds2(List<Vector2> p, out Vector2 lo, out Vector2 hi) { lo = p[0]; hi = p[0]; foreach (var q in p) { lo = Vector2.Min(lo, q); hi = Vector2.Max(hi, q); } }
        /// <summary>Where an arched head springs from its straight sides (the top, for a square one).</summary>
        static float Spring(List<Vector2> hull)
        {
            Bounds2(hull, out var a, out var c); float s = a.y;
            foreach (var q in hull) if (Mathf.Abs(q.x - a.x) < 0.02f || Mathf.Abs(q.x - c.x) < 0.02f) s = Mathf.Max(s, q.y);
            return s < a.y + 0.5f ? c.y : s;
        }

        // ------------------------------------------------------------------ plan geometry

        /// <summary>A side's line in the plan: which side of the rooms it is, its axis, where the line is, and where along it u is.</summary>
        static (char side, char axis, float pos, float at) Line(int side, float u, float x0, float x1, float y0, float y1) =>
            side == 0 ? ('S', 'y', y0, -u) : side == 1 ? ('W', 'x', x0, u) : side == 2 ? ('N', 'y', y1, u) : ('E', 'x', x1, -u);
        /// <summary>A point of a side (u along it, h up, depth in from its face) in the building's own space.</summary>
        static Vector3 OnSide(TownPlan.Building b, int side, float u, float h, float depth)
        {
            float o = (side % 2 == 0 ? b.D : b.W) / 2; return TownKit.Turn(new Vector3(u, h, o - depth), side);
        }
        static Vector3 SideNormal(int side, Vector2 d) => TownKit.Turn(new Vector3(d.x, d.y, 0), side);

        public static string StoreyName(int f) => Floors.Name(f);

        /// <summary>The rooms' outline: the building inside its walls.</summary>
        public static PlanDoc.Rect4 Inner(TownPlan.Building b) => ShoreHouse.Roomy(b) ? ShoreLand(b) : new PlanDoc.Rect4(-b.W / 2 + Band, -b.D / 2 + Band, b.W / 2 - Band, b.D / 2 - Band);

        // ------------------------------------------------------------------ the plan it starts with

        /// <summary>What a kit building is inside when it is first opened up: a room filling each floor, the front's
        /// windows and doors, stairs up through every floor (a ladder through a hatch where a building is too small for a
        /// flight), and a lift in a building of six floors or more.</summary>
        public static PlanDoc Shell(TownPlan.Building b, float[] hid)
        {
            string tag = "T" + b.id + "_";
            var d = new PlanDoc { tag = tag, shaftStoreys = 0, shaftFrom = 0, shaft = new[] { 0f, 0f, 0f, 0f }, next = 1 };
            d.frame = Frame(b);
            var r = Inner(b);
            for (int f = 0; f < b.floors; f++)
            {
                var s = new PlanDoc.Storey { id = tag + "F" + f, name = StoreyName(f), z = FloorAt(f), h = FloorHigh(f) - 0.3f };
                d.storeys.Add(s);
                d.rooms.Add(new PlanDoc.Room { id = d.NewId("room"), name = f == 0 && b.shop ? "Store" : StoreyName(f), storey = s.id, x0 = r.x0, y0 = r.y0, x1 = r.x1, y1 = r.y1 });
            }
            Fronts(d, b, hid);
            Ways(d, b);
            return d;
        }

        /// <summary>The plans a building starts with when it is opened up (one for each house it holds).</summary>
        public static List<string> Shells(TownPlan.Building b, float[] hid)
        {
            if (b.style == TownPlan.Style.canal || b.style == TownPlan.Style.church || b.style == TownPlan.Style.shore) return null;
            return new List<string> { Shell(b, hid).ToJson() };
        }

        /// <summary>The front's windows and doors as the plan's openings (those it had before are replaced: the front decides them).</summary>
        public static void Fronts(PlanDoc d, TownPlan.Building b, float[] hid)
        {
            d.openings.RemoveAll(o => o.facade);
            var r = Inner(b);
            foreach (var g in Gaps(b, hid))
            {
                if (g.floor >= d.storeys.Count) continue;
                var st = d.storeys[g.floor];
                void Add(string kind, float u0, float u1, float zb, float zt)
                {
                    var (side, axis, pos, _) = Line(g.side, 0, r.x0, r.x1, r.y0, r.y1);
                    float a = Line(g.side, u0, r.x0, r.x1, r.y0, r.y1).at, c = Line(g.side, u1, r.x0, r.x1, r.y0, r.y1).at;
                    float lo = Mathf.Min(a, c), hi = Mathf.Max(a, c);
                    float spanLo = axis == 'y' ? r.x0 : r.y0, spanHi = axis == 'y' ? r.x1 : r.y1;
                    lo = Mathf.Max(lo, spanLo + 0.1f); hi = Mathf.Min(hi, spanHi - 0.1f);
                    if (hi - lo < 0.3f) return;
                    zb = Mathf.Max(0, zb - st.z); zt = Mathf.Min(st.h - 0.05f, zt - st.z);
                    if (zt - zb < 0.4f) return;
                    var o = new PlanDoc.Opening { id = d.NewId(kind == "door" ? "door" : "win"), storey = st.id, kind = kind, axis = axis, pos = pos, at = (lo + hi) / 2, w = hi - lo, zb = kind == "door" ? 0 : zb, zt = zt, facade = true, leaf = "door_cream" };
                    if (d.Collides(o)) return;
                    d.openings.Add(o);
                }
                if (g.door)
                {
                    Add("door", g.du0, g.du1, 0, g.dtop + st.z);
                    if (g.glass) { Add("window", g.u0, g.du0 - 0.08f, g.h0, g.h1); Add("window", g.du1 + 0.08f, g.u1, g.h0, g.h1); }
                }
                else Add("window", g.u0, g.u1, g.h0, g.h1);
            }
        }

        /// <summary>Stairs from each floor to the next (two flights side by side, back and forth), or a ladder through a
        /// hatch where no flight fits; and a lift in a tall building.</summary>
        static void Ways(PlanDoc d, TownPlan.Building b)
        {
            if (d.storeys.Count < 2) return;
            var r = Inner(b);
            float Run(int i) { float rise = d.storeys[i + 1].z - d.storeys[i].z; return Mathf.Max(8, Mathf.RoundToInt(rise / 0.19f)) * PlanDoc.Stair.Tread; }
            var doors = d.openings.Where(o => o.kind == "door" && o.storey == d.storeys[0].id).ToList();
            bool Blocks(PlanDoc.Rect4 f) => doors.Any(o => { var q = o.axis == 'y' ? new PlanDoc.Rect4(o.at - o.w / 2 - 0.5f, o.pos - 1.2f, o.at + o.w / 2 + 0.5f, o.pos + 1.2f) : new PlanDoc.Rect4(o.pos - 1.2f, o.at - o.w / 2 - 0.5f, o.pos + 1.2f, o.at + o.w / 2 + 0.5f); return q.Overlaps(f); });
            // along the depth on the left or the right, or along the width at the back or the front
            foreach (var (along, at) in new[] { (true, 0), (true, 1), (false, 0), (false, 1) })
            {
                var flights = Lay(d, r, along, at, Run);
                if (flights == null || flights.Any(s => Blocks(d.Footprint(s)) && s.storey == d.storeys[0].id)) continue;
                d.stairs.AddRange(flights);
                Lift(d, r);
                return;
            }
            // too small for a flight: a ladder up through a hatch in each floor, in a back corner
            for (int i = 1; i < d.storeys.Count; i++) d.hatches.Add(new PlanDoc.Hatch { id = d.NewId("hatch"), storey = d.storeys[i].id, x = r.x0 + 0.75f, y = r.y1 - 0.75f });
        }

        static List<PlanDoc.Stair> Lay(PlanDoc d, PlanDoc.Rect4 r, bool along, int at, Func<int, float> Run)
        {
            const float Wall = PlanDoc.T + 0.04f, W = PlanDoc.Stair.Width, Gap = 0.1f, Land = 1.0f;
            float lo = along ? r.y0 : r.x0, hi = along ? r.y1 : r.x1;
            float laneA = along ? (at == 0 ? r.x0 + Wall + W / 2 : r.x1 - Wall - W / 2) : (at == 0 ? r.y1 - Wall - W / 2 : r.y0 + Wall + W / 2);
            float laneB = laneA + (at == 0 == along ? 1 : -1) * (W + Gap);
            if (!along) laneB = laneA + (at == 0 ? -1 : 1) * (W + Gap);
            var l = new List<PlanDoc.Stair>(); float foot = lo + Land + 0.2f; bool forward = true;
            for (int i = 0; i + 1 < d.storeys.Count; i++)
            {
                float run = Run(i), top = forward ? foot + run : foot - run;
                if (Mathf.Min(foot, top) < lo + Land - 0.1f || Mathf.Max(foot, top) > hi - Land) return null;
                float lane = forward ? laneA : laneB;
                int dir = along ? (forward ? 0 : 2) : (forward ? 1 : 3);
                l.Add(new PlanDoc.Stair { id = d.NewId("stairs"), storey = d.storeys[i].id, x = along ? lane : foot, y = along ? foot : lane, dir = dir });
                foot = top; forward = !forward;
            }
            return l;
        }

        static void Lift(PlanDoc d, PlanDoc.Rect4 r)
        {
            if (d.storeys.Count < 6) return;
            var l = new PlanDoc.Lift { id = d.NewId("lift"), from = d.storeys[0].id, to = d.storeys[d.storeys.Count - 1].id, x = PlanDoc.Snap((r.x0 + r.x1) / 2), y = PlanDoc.Snap((r.y0 + r.y1) / 2 + 0.5f), kind = "steel", music = "lift" };
            foreach (var s in d.storeys) l.doors[s.id] = 'S';
            var f = PlanDoc.Footprint(l); var fr = PlanDoc.Front(l, 'S', 1.2f);
            if (d.stairs.Any(s => { var q = d.Footprint(s); return q.Overlaps(new PlanDoc.Rect4(f.x0 - 0.3f, f.y0 - 0.3f, f.x1 + 0.3f, f.y1 + 0.3f)) || q.Overlaps(fr); })) return;
            if (f.x0 < r.x0 + 0.3f || f.x1 > r.x1 - 0.3f || f.y0 < r.y0 + 1.5f || f.y1 > r.y1 - 0.3f) return;
            d.lifts.Add(l);
        }

        // ------------------------------------------------------------------ in the world

        /// <summary>What an opened building stands with: its rooms (one house each), the front's glass and the depth of its
        /// window openings, its walls and roof to stand on, and the ground cut away under its floor.</summary>
        public class Made
        {
            public GameObject root; public List<GameObject> houses = new List<GameObject>(); public List<PlanDoc> plans = new List<PlanDoc>(); public List<string> keys = new List<string>();
            public Renderer[] shown; public Light[] lights; public bool seen = true, lit = true;
            /// <summary>What stands in it now and is big enough to be in somebody's way.</summary>
            public List<Placed> Things()
            {
                var l = new List<Placed>(); if (root == null || plans.Count == 0) return l; var c = plans[0].frame.MultiplyPoint3x4(Vector3.zero);
                foreach (var p in Placed.All.Values) { if (p == null || !p.gameObject.activeInHierarchy || (p.transform.position - c).sqrMagnitude > 60 * 60) continue; var b = p.Bounds; if (Mathf.Max(b.size.x, b.size.z) > 0.28f && plans.Any(d => YourHouse.RoomHolding(d, b) != null)) l.Add(p); }
                return l;
            }
        }

        public static string NameOf(TownPlan.Building b)
        {
            if (!string.IsNullOrEmpty(b.name)) return b.name; if (b.style != TownPlan.Style.shore) return "A building in the town";
            var l = Together.World.TownLays.At(-b.x, -b.y); return l != null ? ShoreHouse.Called(b) + " in " + l.name : ShoreHouse.Called(b);
        }
        /// <summary>Can one go into it: a building of the city that was opened up, or any house of the big land's towns with rooms?</summary>
        public static bool Enterable(TownPlan.Building b) => b != null && (b.Open || ShoreHouse.Roomy(b));

        /// <summary>The plans a building's inside is (with where it stands set; with hid, its front's windows and doors
        /// as the front is now: the front decides them).</summary>
        public static List<PlanDoc> Plans(TownPlan.Building b, float[] hid = null)
        {
            var l = new List<PlanDoc>(); if (ShoreHouse.Roomy(b)) { l.Add(ShoreDoc(b)); return l; } if (!b.Open) return l;
            foreach (var j in b.inside) { PlanDoc d; try { d = PlanDoc.FromJson(j); } catch (Exception e) { Debug.LogWarning($"[Opened] {b.id}: its plan can't be read: {e.Message}"); d = null; } if (d != null) { d.frame = Frame(b); if (hid != null && b.inside.Count == 1) { Fronts(d, b, hid); d.DropStrays(); } l.Add(d); } }
            return l;
        }

        // ------------------------------------------------------------------ the houses of the big land's towns

        // (their rooms are thought out from the house as it stands, ShoreHouse.Rooms.cs, until somebody changes them; the last one asked about is kept)
        static TownPlan.Building _shoreOf, _shoreLandOf; static string _shoreJson; static PlanDoc _shorePlain;
        static PlanDoc ShoreDoc(TownPlan.Building b)
        {
            if (!ReferenceEquals(_shoreOf, b)) { _shoreJson = ShoreHouse.Inside(b, Town.Ready ? Town.One.Hidden(b) : null).plan.ToJson(); _shoreOf = b; }
            var d = PlanDoc.FromJson(_shoreJson); d.frame = Frame(b); return d;
        }
        static PlanDoc ShorePlain(TownPlan.Building b)
        {
            if (!ReferenceEquals(_shoreLandOf, b)) { var c = b.Copy(); c.inside = null; _shorePlain = ShoreHouse.Inside(c, null).plan; _shoreLandOf = b; } return _shorePlain;
        }
        static PlanDoc.Rect4 ShoreLand(TownPlan.Building b) { var r = ShorePlain(b).rooms; return new PlanDoc.Rect4(r.Min(q => q.x0), r.Min(q => q.y0), r.Max(q => q.x1), r.Max(q => q.y1)); }

        /// <summary>Makes it, under the building's own object (go, standing where the building does).</summary>
        public static Made Build(TownPlan.Building b, GameObject go, float[] hid, Material town)
        {
            var m = new Made { root = new GameObject("Opened up") };
            m.root.transform.SetParent(go.transform, false);
            var plans = Plans(b, hid);
            for (int i = 0; i < plans.Count; i++)
            {
                var d = plans[i]; string key = Key(b.id, i, plans.Count);
                var house = HouseBuilder.MakeInside(d, "Inside " + key);
                if (house == null) continue;
                house.transform.SetParent(m.root.transform, true);
                m.houses.Add(house); m.plans.Add(d); m.keys.Add(key);
                HousePlan.Also(key, d, NameOf(b) + (plans.Count > 1 ? $", house {i + 1}" : ""));
            }
            if (!Town.Blind) Front(b, m.root, hid, town);
            Solids(b, m.root, hid);
            m.shown = m.root.GetComponentsInChildren<Renderer>(true); m.lights = m.root.GetComponentsInChildren<Light>(true);
            Holes(b, plans);
            Coverings.FindSurfaces(true);
            return m;
        }

        /// <summary>Taken down or closed up again: its rooms are no longer anybody's rooms, and the ground under it is whole.</summary>
        public static void Gone(TownPlan.Building b, Made m)
        {
            if (m != null) foreach (var k in m.keys) HousePlan.Also(k, null, null);
            NoHoles(b.id);
        }

        /// <summary>The reveals of the front's openings through the wall's depth, the glass where the front had it (and a
        /// fanlight over a door with an arched head), and where a square window inside meets an arched one outside, the
        /// corners in between.</summary>
        static void Front(TownPlan.Building b, GameObject root, float[] hid, Material town)
        {
            var reveal = new TownMesh(); var gv = new List<Vector3>(); var gn = new List<Vector3>(); var gt = new List<int>();
            var wall = TownKit.WallPaint(b); var plaster = new Color32(236, 228, 214, 0);
            foreach (var g in Gaps(b, hid))
            {
                var h = g.hull; Vector2 c = Vector2.zero; foreach (var q in h) c += q; c /= h.Count;
                // the reveal: on round the outline from the glass to the rooms' wall line (not along the floor of a doorway)
                for (int i = 0; i < h.Count; i++)
                {
                    Vector2 a = h[i], e = h[(i + 1) % h.Count];
                    if (g.door && Mathf.Abs(a.y - g.h0) < 0.02f && Mathf.Abs(e.y - g.h0) < 0.02f) continue;
                    var mid = (a + e) / 2; var inward = (c - mid); var along = (e - a).normalized; var nrm = new Vector2(-along.y, along.x); if (Vector2.Dot(nrm, inward) < 0) nrm = -nrm;
                    var nn = SideNormal(g.side, nrm);
                    reveal.Quad(OnSide(b, g.side, a.x, a.y, g.depth - 0.005f), OnSide(b, g.side, e.x, e.y, g.depth - 0.005f), OnSide(b, g.side, e.x, e.y, Band + 0.01f), OnSide(b, g.side, a.x, a.y, Band + 0.01f), wall, nn);
                }
                // what is behind the opening where the room's square hole is bigger than the arch: the wall seen from the room
                // (a door's square hole stops at its head's spring: the wall inside stands over it)
                if (!g.door)
                {
                    var inn = TownKit.Turn(new Vector3(0, 0, -1), g.side); var upper = Chain(h, true);
                    for (int i = 0; i + 1 < upper.Count; i++)
                    {
                        Vector2 a = upper[i], e = upper[i + 1]; if (Mathf.Abs(e.x - a.x) < 0.005f) continue;
                        if (g.h1 - a.y < 0.004f && g.h1 - e.y < 0.004f) continue;
                        reveal.Quad(OnSide(b, g.side, a.x, a.y, Band), OnSide(b, g.side, e.x, e.y, Band), OnSide(b, g.side, e.x, g.h1, Band), OnSide(b, g.side, a.x, g.h1, Band), plaster, inn);
                    }
                }
                // the glass: the outline, less the door (and what is under its head)
                var panes = new List<List<Vector2>>();
                if (!g.door) panes.Add(h);
                else
                {
                    if (g.glass) { panes.Add(Clip(h, new Vector2(1, 0), g.du0 - 0.001f, true)); panes.Add(Clip(h, new Vector2(1, 0), g.du1 + 0.001f, false)); }
                    var head = Clip(Clip(Clip(h, new Vector2(0, 1), g.dtop + 0.02f, false), new Vector2(1, 0), g.du0, false), new Vector2(1, 0), g.du1, true);
                    panes.Add(head);
                }
                foreach (var p in panes)
                {
                    if (p == null || p.Count < 3 || Area(p) < 0.01f) continue;
                    var nOut = TownKit.Turn(new Vector3(0, 0, 1), g.side);
                    foreach (bool back in new[] { false, true })
                    {
                        int k0 = gv.Count; Vector2 pc = Vector2.zero; foreach (var q in p) pc += q; pc /= p.Count;
                        gv.Add(OnSide(b, g.side, pc.x, pc.y, g.depth)); gn.Add(back ? -nOut : nOut);
                        foreach (var q in p) { gv.Add(OnSide(b, g.side, q.x, q.y, g.depth)); gn.Add(back ? -nOut : nOut); }
                        for (int i = 0; i < p.Count; i++)
                        {
                            int a = k0 + 1 + i, e = k0 + 1 + (i + 1) % p.Count;
                            var f = Vector3.Cross(gv[a] - gv[k0], gv[e] - gv[k0]);
                            if (Vector3.Dot(f, back ? -nOut : nOut) >= 0) { gt.Add(k0); gt.Add(a); gt.Add(e); } else { gt.Add(k0); gt.Add(e); gt.Add(a); }
                        }
                    }
                }
            }
            if (reveal.v.Count > 0)
            {
                var go = new GameObject("Its openings"); go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = reveal.Make("openings"); var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = town; r.shadowCastingMode = ShadowCastingMode.On;
            }
            if (gv.Count > 0)
            {
                var go = new GameObject("Its glass"); go.transform.SetParent(root.transform, false);
                var mesh = new Mesh { name = "glass" }; if (gv.Count > 65000) mesh.indexFormat = IndexFormat.UInt32; mesh.SetVertices(gv); mesh.SetNormals(gn); mesh.SetUVs(0, new Vector2[gv.Count]); mesh.SetTriangles(gt, 0); mesh.RecalculateBounds();
                go.AddComponent<MeshFilter>().sharedMesh = mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = HouseBuilder.GlassMaterial; r.shadowCastingMode = ShadowCastingMode.Off;
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
            }
        }

        /// <summary>What is stood on and walked into: the depth of the walls (whole but for the doorways), the roof as a block, a step at each door.</summary>
        static void Solids(TownPlan.Building b, GameObject root, float[] hid)
        {
            var gaps = Gaps(b, hid).Where(g => g.door && g.floor == 0).ToList(); float top = b.Height, roof = TownKit.RoofHigh(b);
            for (int side = 0; side < 4; side++)
            {
                float len = side % 2 == 0 ? b.W : b.D, half = len / 2;
                var cuts = gaps.Where(g => g.side == side).OrderBy(g => g.du0).ToList();
                void Box(float u0, float u1, float h0, float h1, float d0, float d1, string name)
                {
                    if (u1 - u0 < 0.01f || h1 - h0 < 0.01f) return;
                    var a = OnSide(b, side, u0, h0, d0); var c = OnSide(b, side, u1, h1, d1);
                    var go = new GameObject(name); go.transform.SetParent(root.transform, false);
                    var bc = go.AddComponent<BoxCollider>(); bc.center = (a + c) / 2; var s = c - a; bc.size = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
                }
                float u = -half;
                foreach (var g in cuts)
                {
                    Box(u, g.du0, 0, top, 0, Band, "Its wall");
                    Box(g.du0, g.du1, g.dtop, top, 0, Band, "Its wall");
                    u = g.du1;
                }
                Box(u, half, 0, top, 0, Band, "Its wall");
            }
            var rb = new GameObject("Its roof"); rb.transform.SetParent(root.transform, false);
            var box = rb.AddComponent<BoxCollider>(); box.center = new Vector3(0, (top + roof) / 2, 0); box.size = new Vector3(b.W, Mathf.Max(0.3f, roof - top), b.D);
        }

        // ------------------------------------------------------------------ the ground under it

        static readonly Dictionary<string, List<Vector2[]>> _holes = new Dictionary<string, List<Vector2[]>>();
        /// <summary>The ground cut away under each opened building's ground floor (World/Ground.cs asks), in the world's x and z.</summary>
        public static IEnumerable<Vector2[]> GroundHoles() { foreach (var l in _holes.Values) foreach (var p in l) yield return p; }
        static void Holes(TownPlan.Building b, List<PlanDoc> plans)
        {
            var l = new List<Vector2[]>();
            foreach (var d in plans)
            {
                var ground = d.storeys.OrderBy(s => Mathf.Abs(s.z)).FirstOrDefault(); if (ground == null || Mathf.Abs(ground.z) > 0.5f) continue;
                foreach (var r in d.RoomsOn(ground.id))
                {
                    if (r.Outdoor) continue;
                    l.Add(new[] { d.ToWorld(r.x0, r.y0, 0), d.ToWorld(r.x1, r.y0, 0), d.ToWorld(r.x1, r.y1, 0), d.ToWorld(r.x0, r.y1, 0) }.Select(w => new Vector2(w.x, w.z)).ToArray());
                }
            }
            bool same = _holes.TryGetValue(b.id, out var was) && was.Count == l.Count && was.Zip(l, (x, y) => x.Zip(y, (p, q) => (p - q).sqrMagnitude < 1e-6f).All(t => t)).All(t => t);
            if (same) return;
            if (l.Count == 0) _holes.Remove(b.id); else _holes[b.id] = l;
            Together.World.Ground.OpenedChanged();
        }
        static void NoHoles(string id) { if (_holes.Remove(id)) Together.World.Ground.OpenedChanged(); }

        // ------------------------------------------------------------------ as a site for the floor plan tools

        /// <summary>Every plan knows where it stands by its tag ("T" + the building's id + "_", and the house's number
        /// on a plot of several).</summary>
        public static void Hook() => PlanDoc.FrameOf = FrameOfTag;
        static Matrix4x4? FrameOfTag(string tag)
        {
            var (id, _) = OfTag(tag); var b = Town.Ready ? Town.One.Building(id) : null; return b != null ? Frame(b) : (Matrix4x4?)null;
        }
        static (string id, int i) OfTag(string tag) { var p = tag.Substring(1).TrimEnd('_').Split('_'); return (p[0], p.Length > 1 && int.TryParse(p[1], out int i) ? i : 0); }
        static (TownPlan.Building b, int i) OfSite(string site)
        {
            if (site == null || !site.StartsWith("town:") || !Town.Ready) return (null, 0);
            var s = site.Substring(5); int slash = s.IndexOf('/'); int i = 0; if (slash >= 0) { int.TryParse(s.Substring(slash + 1), out i); s = s.Substring(0, slash); }
            var b = Town.One.Building(s); return b != null && (ShoreHouse.Roomy(b) ? i == 0 : b.Open && i < b.inside.Count) ? (b, i) : (null, 0);
        }
        static string _frameSite, _frameId;
        /// <summary>Where a site's plan stands in the world. The floor plan tools ask this for every point they draw and
        /// every thing they measure, so no plan is read for it (reading one takes milliseconds: a tall building's is
        /// tens of thousands of letters).</summary>
        public static Matrix4x4 SiteFrame(string site)
        {
            if (site == null || !Town.Ready) return Matrix4x4.identity;
            if (!ReferenceEquals(site, _frameSite))
            {
                _frameSite = site; _frameId = null;
                if (site.StartsWith("town:")) { var s = site.Substring(5); int slash = s.IndexOf('/'); _frameId = slash >= 0 ? s.Substring(0, slash) : s; }
            }
            var b = _frameId != null ? Town.One.Building(_frameId) : null;
            return Enterable(b) ? Frame(b) : Matrix4x4.identity;
        }
        /// <summary>The plan of a site ("town:b123" or "town:b123/1"), as it stands now; null if there is none.</summary>
        public static PlanDoc SiteDoc(string site)
        {
            var (b, i) = OfSite(site); if (b == null) return null;
            var l = Plans(b, Town.One.Hidden(b)); return i < l.Count ? l[i] : null;
        }
        /// <summary>The ground a site's rooms may stand on: the building inside its walls.</summary>
        public static PlanDoc.Rect4? SiteLand(string site) { var (b, _) = OfSite(site); return b != null ? Inner(b) : (PlanDoc.Rect4?)null; }
        public static TownPlan.Building SiteBuilding(string site) => OfSite(site).b;
        /// <summary>The host changes a site's plan: the building with it is the island's (saved, and sent to everyone).</summary>
        public static bool SetPlan(string site, PlanDoc d)
        {
            var (b, i) = OfSite(site); if (b == null || d == null) return false;
            var c = b.Copy(); if (c.inside == null || c.inside.Count == 0) c.inside = new List<string> { null }; c.inside[i] = d.ToJson();
            return TownEdits.Commit(TownEdits.With(b.id, c));
        }
        /// <summary>Whether a wall line of a site's plan is the building's outside wall (it can't be moved: the front stands there).</summary>
        public static bool OutsideWall(string site, char axis, float pos)
        {
            var land = SiteLand(site); if (land == null) return false; var r = land.Value; var sb = SiteBuilding(site);
            if (ShoreHouse.Roomy(sb)) { var p = ShorePlain(sb); foreach (var q in p.rooms) foreach (char c in axis == 'x' ? "WE" : "SN") if (Mathf.Abs(q.Side(c) - pos) < 0.02f && p.OutsideStretches(q, c).Any()) return true; return false; }
            return axis == 'x' ? Mathf.Abs(pos - r.x0) < 0.02f || Mathf.Abs(pos - r.x1) < 0.02f : Mathf.Abs(pos - r.y0) < 0.02f || Mathf.Abs(pos - r.y1) < 0.02f;
        }

        /// <summary>A name for a building as it is opened: what it is and where.</summary>
        public static string NameFor(TownPlan.Building b, TownPlan plan)
        {
            string kind = b.style switch { TownPlan.Style.deco => "The hotel", TownPlan.Style.canal => "The canal house", TownPlan.Style.port => "The warehouse", TownPlan.Style.tall => "The tower", TownPlan.Style.church => "The church", TownPlan.Style.shore => ShoreHouse.Called(b), _ => b.shop ? "The store" : "The old town house" };
            TownPlan.Place near = null; float bd = 1e9f; foreach (var p in plan.places) { float e = (p.at - b.Centre).magnitude; if (e < bd) { bd = e; near = p; } }
            string n = near != null ? $"{kind} {(bd < 40 ? "on" : "near")} {near.name}" : kind;
            var taken = new HashSet<string>(plan.buildings.Where(x => x.Open && x.id != b.id).Select(x => x.name ?? ""));
            if (!taken.Contains(n)) return n;
            for (int k = 2; ; k++) if (!taken.Contains($"{n} ({k})")) return $"{n} ({k})";
        }

        // ------------------------------------------------------------------ the building changed outside

        /// <summary>Its inside fitted to the building as it is to be: storeys added at the top (a room each, the stairs
        /// carried on up, a lift taken higher) or taken off, and the rooms that met the outside walls meeting them again.
        /// Null if it can be done (inside is the new plans); else why not.</summary>
        public static string Refit(TownPlan.Building was, TownPlan.Building now, float[] hid, out List<string> inside)
        {
            inside = null;
            if (ShoreHouse.Roomy(was))
            {
                // (made for the house as it is: another size or kind has other rooms; rooms somebody drew stay as they are, where it goes)
                bool same = was.kind == now.kind && was.l == now.l && was.t == now.t && was.floors == now.floors && was.form == now.form && was.hi == now.hi && was.pitch == now.pitch && was.shop == now.shop && was.roof > 0 == now.roof > 0; inside = was.inside; if (same) return null;
                if (was.Open) return "Its rooms were changed by hand: put them back as they were first.";
                var next = ShoreHouse.Roomy(now) ? ShoreHouse.Inside(now, hid).plan : null; if (next != null) next.frame = Frame(was); int out_ = ThingsInside(was, hid).Count(p => next == null || YourHouse.RoomHolding(next, p.Bounds) == null);
                return out_ > 0 ? $"{out_} thing{(out_ == 1 ? " stands" : "s stand")} where no room would be: take {(out_ == 1 ? "it" : "them")} out first." : null;
            }
            if (!was.Open) return null;
            var plans = Plans(was, hid); if (plans.Count != 1) return "Close it up first: its houses are made from its front.";
            var d = PlanDoc.FromJson(plans[0].ToJson()); d.frame = Frame(now);
            while (d.storeys.Count < now.floors) Top(d, now);
            if (d.storeys.Count > now.floors)
            {
                var gone = d.storeys.Skip(now.floors).Select(s => s.id).ToHashSet(); var top = d.storeys[now.floors - 1].id;
                d.storeys.RemoveAll(s => gone.Contains(s.id)); d.rooms.RemoveAll(r => gone.Contains(r.storey)); d.openings.RemoveAll(o => gone.Contains(o.storey));
                d.stairs.RemoveAll(s => gone.Contains(s.storey) || s.storey == top); d.hatches.RemoveAll(h => gone.Contains(h.storey));
                foreach (var l in d.lifts) if (gone.Contains(l.to)) l.to = top;
                d.lifts.RemoveAll(l => d.IndexOf(l.from) < 0 || d.IndexOf(l.to) <= d.IndexOf(l.from));
            }
            var o = Inner(was); var n = Inner(now);
            foreach (var r in d.rooms)
            {
                if (Mathf.Abs(r.x0 - o.x0) < 0.02f) r.x0 = n.x0; if (Mathf.Abs(r.x1 - o.x1) < 0.02f) r.x1 = n.x1;
                if (Mathf.Abs(r.y0 - o.y0) < 0.02f) r.y0 = n.y0; if (Mathf.Abs(r.y1 - o.y1) < 0.02f) r.y1 = n.y1;
                r.x0 = Mathf.Max(r.x0, n.x0); r.x1 = Mathf.Min(r.x1, n.x1); r.y0 = Mathf.Max(r.y0, n.y0); r.y1 = Mathf.Min(r.y1, n.y1);
                if (r.W < 0.99f || r.D < 0.99f) return $"{r.name} would be too small: make it smaller inside first.";
            }
            bool In(PlanDoc.Rect4 f) => f.x0 >= n.x0 - 0.01f && f.y0 >= n.y0 - 0.01f && f.x1 <= n.x1 + 0.01f && f.y1 <= n.y1 + 0.01f;
            if (!d.stairs.All(s => In(d.Footprint(s))) || !d.lifts.All(l => In(PlanDoc.Footprint(l))) || !d.hatches.All(h => In(PlanDoc.Footprint(h)))) return "Its stairs or lift would be outside it: move them inside first.";
            var land = PlanDoc.SiteLand; PlanDoc.SiteLand = n; string no = d.Problem(); PlanDoc.SiteLand = land;
            if (no != null) return no;
            Fronts(d, now, hid); d.DropStrays();
            // (nothing may be left standing where a room no longer is)
            var after = PlanDoc.FromJson(d.ToJson()); after.frame = Frame(now);
            int lost = ThingsInside(was, hid).Count(p => YourHouse.RoomHolding(after, p.Bounds) == null && !Moved(was, now));
            if (lost > 0) return $"{lost} thing{(lost == 1 ? " stands" : "s stand")} where no room would be: take {(lost == 1 ? "it" : "them")} out first.";
            inside = new List<string> { d.ToJson() };
            return null;
        }
        static bool Moved(TownPlan.Building a, TownPlan.Building b) => a.x != b.x || a.y != b.y || a.ang != b.ang;

        /// <summary>A storey more on top: a room filling it, the stairs carried on up (or a hatch, or the lift taken higher).</summary>
        static void Top(PlanDoc d, TownPlan.Building b)
        {
            int f = d.storeys.Count; var r = Inner(b); var below = d.storeys[f - 1];
            var s = new PlanDoc.Storey { id = d.tag + "F" + f, name = StoreyName(f), z = FloorAt(f), h = FloorHigh(f) - 0.3f };
            while (d.IndexOf(s.id) >= 0) s.id += "x";
            d.storeys.Add(s);
            d.rooms.Add(new PlanDoc.Room { id = d.NewId("room"), name = StoreyName(f), storey = s.id, x0 = r.x0, y0 = r.y0, x1 = r.x1, y1 = r.y1 });
            foreach (var l in d.lifts) if (l.to == below.id) { l.to = s.id; l.doors[s.id] = l.DoorOn(below.id); }
            // the flight that came up to the storey below: the next one goes back the other way, in the other lane
            var last = f >= 2 ? d.stairs.LastOrDefault(x => x.storey == d.storeys[f - 2].id) : null;
            if (last != null)
            {
                var fp = d.Footprint(last); bool alongY = last.dir == 0 || last.dir == 2;
                var prev = f >= 3 ? d.stairs.LastOrDefault(x => x.storey == d.storeys[f - 3].id) : null;
                float arrive = last.dir == 0 ? fp.y1 : last.dir == 2 ? fp.y0 : last.dir == 1 ? fp.x1 : fp.x0;
                var lanes = new List<float>(); float own = alongY ? last.x : last.y, step = PlanDoc.Stair.Width + 0.1f;
                if (prev != null && (prev.dir == 0 || prev.dir == 2) == alongY) lanes.Add(alongY ? prev.x : prev.y); else { lanes.Add(own + step); lanes.Add(own - step); }
                foreach (float lane in lanes)
                {
                    var st = new PlanDoc.Stair { id = d.NewId("stairs"), storey = below.id, x = alongY ? lane : arrive, y = alongY ? arrive : lane, dir = (last.dir + 2) % 4 };
                    var q = d.Footprint(st);
                    if (q.x0 < r.x0 || q.x1 > r.x1 || q.y0 < r.y0 || q.y1 > r.y1 || q.Overlaps(fp)) continue;
                    d.stairs.Add(st); return;
                }
            }
            var h = d.hatches.LastOrDefault();
            d.hatches.Add(new PlanDoc.Hatch { id = d.NewId("hatch"), storey = s.id, x = h != null ? h.x : r.x0 + 0.75f, y = h != null ? h.y : r.y1 - 0.75f });
        }

        /// <summary>The things standing in a building's rooms.</summary>
        public static List<Placed> ThingsInside(TownPlan.Building b, float[] hid)
        {
            var l = new List<Placed>(); if (!Enterable(b)) return l; var plans = Plans(b, hid);
            foreach (var p in Placed.All.Values)
                if (p != null && p.gameObject.activeInHierarchy && plans.Any(d => YourHouse.RoomHolding(d, p.Bounds) != null)) l.Add(p);
            return l;
        }

        /// <summary>The things in a building go with it when it is moved or turned on the map.</summary>
        public static void Carry(List<Placed> things, Matrix4x4 from, Matrix4x4 to)
        {
            var m = to * from.inverse; var turn = to.rotation * Quaternion.Inverse(from.rotation);
            foreach (var p in things)
            {
                if (p == null || p.key == null || p.key.Contains("/") || !Placed.All.ContainsKey(p.key)) continue;      // (what hangs on a thing goes with the thing)
                var s = HouseLayout.Current(p.key); s.pos = m.MultiplyPoint3x4(s.pos); s.rot = turn * s.rot; HouseLayout.Do(s);
            }
        }

        // ------------------------------------------------------------------ shapes

        static List<Vector2> Hull(IEnumerable<Vector2> pts)
        {
            var p = pts.Distinct().OrderBy(q => q.x).ThenBy(q => q.y).ToList(); if (p.Count < 3) return p;
            float Cross(Vector2 o, Vector2 a, Vector2 c) => (a.x - o.x) * (c.y - o.y) - (a.y - o.y) * (c.x - o.x);
            var h = new List<Vector2>();
            foreach (var q in p) { while (h.Count >= 2 && Cross(h[h.Count - 2], h[h.Count - 1], q) <= 1e-7f) h.RemoveAt(h.Count - 1); h.Add(q); }
            int lower = h.Count + 1;
            for (int i = p.Count - 2; i >= 0; i--) { var q = p[i]; while (h.Count >= lower && Cross(h[h.Count - 2], h[h.Count - 1], q) <= 1e-7f) h.RemoveAt(h.Count - 1); h.Add(q); }
            h.RemoveAt(h.Count - 1); return h;
        }
        static float Area(List<Vector2> p) { float a = 0; for (int i = 0; i < p.Count; i++) { var u = p[i]; var v = p[(i + 1) % p.Count]; a += u.x * v.y - v.x * u.y; } return Mathf.Abs(a) / 2; }
        /// <summary>The upper (or lower) edge of a convex outline, left to right.</summary>
        static List<Vector2> Chain(List<Vector2> hull, bool upper)
        {
            Bounds2(hull, out var lo, out var hi); float mid = (lo.y + hi.y) / 2;
            var l = hull.Where(q => upper ? q.y >= mid - 1e-4f : q.y <= mid + 1e-4f).OrderBy(q => q.x).ToList();
            return l;
        }
        /// <summary>A convex outline cut by a line: what lies on one side of dot(p, n) = at (keepBelow: the side below).</summary>
        static List<Vector2> Clip(List<Vector2> p, Vector2 n, float at, bool keepBelow)
        {
            if (p == null || p.Count < 3) return null;
            float S(Vector2 q) => keepBelow ? at - Vector2.Dot(q, n) : Vector2.Dot(q, n) - at;
            var o = new List<Vector2>();
            for (int i = 0; i < p.Count; i++)
            {
                Vector2 a = p[i], c = p[(i + 1) % p.Count]; float sa = S(a), sc = S(c);
                if (sa >= 0) o.Add(a);
                if (sa >= 0 != sc >= 0) o.Add(a + (c - a) * (sa / (sa - sc)));
            }
            return o.Count >= 3 ? o : null;
        }
    }
}
