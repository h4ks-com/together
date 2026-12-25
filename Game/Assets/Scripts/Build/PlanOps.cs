using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Together.Build
{
    /// <summary>
    /// The changes the floor-plan editor makes to a plan: moving a wall (every room edge along it goes together, with
    /// the doors and windows in it), taking a wall out, dividing a room, adding doors, windows, stairs, hatches and
    /// storeys. Each says why it can't be done, when it can't.
    /// </summary>
    public static class PlanOps
    {
        /// <summary>A wall as the editor sees it: every room edge on one line that joins up end to end.</summary>
        public class Line
        {
            public string storey;
            public char axis;           // 'x': the line x = pos (east and west sides); 'y': the line y = pos
            public float pos, a, b;
            public List<(PlanDoc.Room room, char side)> sides = new List<(PlanDoc.Room, char)>();
        }

        public static Line LineOf(PlanDoc d, PlanDoc.Room room, char side)
        {
            var line = new Line { storey = room.storey, axis = side == 'E' || side == 'W' ? 'x' : 'y', pos = room.Side(side) };
            (line.a, line.b) = room.Span(side);
            line.sides.Add((room, side));
            string both = line.axis == 'x' ? "EW" : "NS";
            bool grew = true;
            while (grew)
            {
                grew = false;
                foreach (var r in d.RoomsOn(room.storey))
                    foreach (char s in both)
                    {
                        if (Mathf.Abs(r.Side(s) - line.pos) > 0.02f || line.sides.Contains((r, s))) continue;
                        var (a, b) = r.Span(s);
                        if (a > line.b + 0.01f || b < line.a - 0.01f) continue;
                        line.sides.Add((r, s));
                        line.a = Mathf.Min(line.a, a); line.b = Mathf.Max(line.b, b);
                        grew = true;
                    }
            }
            return line;
        }

        /// <summary>Just one stretch of a wall: the part between the two joints either side of this point along it (a
        /// joint is where a room's edge starts or ends on the line), with the room edges that run along that stretch.</summary>
        public static Line Segment(PlanDoc d, Line l, float along)
        {
            var cuts = new List<float> { l.a, l.b };
            foreach (var (r, s) in l.sides) { var (a, b) = r.Span(s); cuts.Add(a); cuts.Add(b); }
            float lo = l.a, hi = l.b;
            foreach (var c in cuts)
            {
                if (c <= along + 0.001f && c > lo && c < l.b - 0.01f) lo = c;
                if (c >= along - 0.001f && c < hi && c > l.a + 0.01f) hi = c;
            }
            if (hi - lo < 0.02f) { lo = l.a; hi = l.b; }
            var seg = new Line { storey = l.storey, axis = l.axis, pos = l.pos, a = lo, b = hi };
            foreach (var (r, s) in l.sides)
            {
                var (a, b) = r.Span(s);
                if (a < hi - 0.01f && b > lo + 0.01f) seg.sides.Add((r, s));
            }
            return seg;
        }

        /// <summary>Is this stretch only part of a longer wall (so Alt picking it means something)?</summary>
        public static bool IsPart(Line seg, Line whole) => seg.a > whole.a + 0.01f || seg.b < whole.b - 0.01f;

        /// <summary>Does every room edge on this stretch end at its joints (so it can move on its own)?</summary>
        public static string CantMoveAlone(Line seg)
        {
            foreach (var (r, s) in seg.sides)
            {
                var (a, b) = r.Span(s);
                if (a < seg.a - 0.01f || b > seg.b + 0.01f) return $"The {r.name.ToLowerInvariant()}'s wall runs on past this stretch, and a room has to stay a rectangle: move the whole wall (let go of Alt), or Alt+Delete to open just this stretch up.";
            }
            return null;
        }

        /// <summary>Takes out one stretch of a wall: the rooms either side of it become one there. A room that runs on past
        /// the stretch is first cut in two where the stretch ends (rooms are rectangles), and only its part beside the
        /// stretch joins in. Returns why it can't be done, or null; `cut` names the rooms that were cut.</summary>
        public static string MergeSegment(PlanDoc d, Line seg, List<string> cut)
        {
            var one = seg.sides.Where(x => x.side == (seg.axis == 'x' ? 'E' : 'N')).ToList();
            var two = seg.sides.Where(x => x.side == (seg.axis == 'x' ? 'W' : 'S')).ToList();
            if (one.Count == 0 || two.Count == 0) return "There is no room on the other side of this stretch: it is an outside wall.";
            if (one.Count > 1 || two.Count > 1) return "More than one room meets this stretch on one side.";
            var ends = new List<(PlanDoc.Room room, char side)>();
            foreach (var (r0, s) in new[] { one[0], two[0] })
            {
                var r = r0;
                var (a, b) = r.Span(s);
                bool wallAtX = seg.axis == 'y';      // the cut goes across the room, square to this wall
                if (a < seg.a - 0.01f)
                {
                    var rest = Divide(d, r, wallAtX, seg.a, out var no);
                    if (no != null) return $"The {r.name.ToLowerInvariant()} would have to be cut where this stretch ends, and a piece of it would be less than a meter across.";
                    cut.Add(r.name);
                    r = rest;      // (the part from the cut on)
                }
                (a, b) = r.Span(s);
                if (b > seg.b + 0.01f)
                {
                    Divide(d, r, wallAtX, seg.b, out var no);
                    if (no != null) return $"The {r.name.ToLowerInvariant()} would have to be cut where this stretch ends, and a piece of it would be less than a meter across.";
                    if (!cut.Contains(r.name)) cut.Add(r.name);
                }
                ends.Add((r, s));
            }
            var line = new Line { storey = seg.storey, axis = seg.axis, pos = seg.pos, a = seg.a, b = seg.b };
            line.sides.AddRange(ends);
            return Merge(d, line);
        }

        /// <summary>The same wall on the other storeys (a wall standing on the same line, over or under this one).</summary>
        public static List<Line> OnOtherStoreys(PlanDoc d, Line l)
        {
            var found = new List<Line>();
            foreach (var st in d.storeys)
            {
                if (st.id == l.storey) continue;
                foreach (var r in d.RoomsOn(st.id))
                {
                    bool got = false;
                    foreach (char s in l.axis == 'x' ? "EW" : "NS")
                    {
                        if (Mathf.Abs(r.Side(s) - l.pos) > 0.02f) continue;
                        var (a, b) = r.Span(s);
                        if (a >= l.b - 0.01f || b <= l.a + 0.01f) continue;
                        found.Add(LineOf(d, r, s)); got = true; break;
                    }
                    if (got) break;
                }
            }
            return found;
        }

        /// <summary>Walls against the built stairwell stay where they are.</summary>
        public static string BuiltIn(PlanDoc d, Line l)
        {
            if (!d.ShaftOn(l.storey)) return null;
            var sh = d.shaft;
            bool on = l.axis == 'x'
                ? (Mathf.Abs(l.pos - sh[0]) < 0.02f || Mathf.Abs(l.pos - sh[2]) < 0.02f) && l.a < sh[3] - 0.01f && l.b > sh[1] + 0.01f
                : (Mathf.Abs(l.pos - sh[1]) < 0.02f || Mathf.Abs(l.pos - sh[3]) < 0.02f) && l.a < sh[2] - 0.01f && l.b > sh[0] + 0.01f;
            return on ? "The stairs are built in: the walls against them stay where they are." : null;
        }

        public static void Move(PlanDoc d, Line l, float to)
        {
            foreach (var o in d.openings)
                if (o.storey == l.storey && o.axis == l.axis && Mathf.Abs(o.pos - l.pos) < 0.02f && o.at >= l.a - 0.01f && o.at <= l.b + 0.01f) o.pos = to;
            foreach (var (room, side) in l.sides) room.SetSide(side, to);
        }

        /// <summary>Takes a wall out: the two rooms it stood between become one.</summary>
        public static string Merge(PlanDoc d, Line l)
        {
            if (l.sides.Count != 2 || l.sides[0].room == l.sides[1].room) return "Only a wall between exactly two rooms can be taken out.";
            var (r1, s1) = l.sides[0]; var (r2, s2) = l.sides[1];
            var (a1, b1) = r1.Span(s1); var (a2, b2) = r2.Span(s2);
            if (Mathf.Abs(a1 - a2) > 0.02f || Mathf.Abs(b1 - b2) > 0.02f) return "The two rooms need to be the same width along that wall to become one.";
            if (r1.Outdoor != r2.Outdoor) return "An indoor room and an outdoor one can't become one.";
            r1.x0 = Mathf.Min(r1.x0, r2.x0); r1.y0 = Mathf.Min(r1.y0, r2.y0); r1.x1 = Mathf.Max(r1.x1, r2.x1); r1.y1 = Mathf.Max(r1.y1, r2.y1);
            d.rooms.Remove(r2);
            return null;
        }

        /// <summary>A new wall across a room, at x = c (alongY) or y = c: it becomes two rooms.</summary>
        public static PlanDoc.Room Divide(PlanDoc d, PlanDoc.Room r, bool wallAtX, float c, out string problem)
        {
            problem = null;
            float lo = wallAtX ? r.x0 : r.y0, hi = wallAtX ? r.x1 : r.y1;
            if (c < lo + 0.99f || c > hi - 0.99f) { problem = "Each side needs to be at least a meter across."; return null; }
            var other = new PlanDoc.Room
            {
                id = d.NewId("R"), name = r.name, storey = r.storey, kind = r.kind, x0 = r.x0, y0 = r.y0, x1 = r.x1, y1 = r.y1,
                wall = r.wall, floor = r.floor, ceil = r.ceil, trim = r.trim,
            };
            if (wallAtX) { r.x1 = c; other.x0 = c; } else { r.y1 = c; other.y0 = c; }
            d.rooms.Add(other);
            return other;
        }

        public static PlanDoc.Room NewRoom(PlanDoc d, string storey, float x0, float y0, float x1, float y1)
        {
            var r = new PlanDoc.Room { id = d.NewId("R"), name = "Room", storey = storey, x0 = Mathf.Min(x0, x1), y0 = Mathf.Min(y0, y1), x1 = Mathf.Max(x0, x1), y1 = Mathf.Max(y0, y1) };
            d.rooms.Add(r);
            return r;
        }

        public static readonly (string kind, string name, float w, float zb, float zt)[] Kinds =
        {
            ("door", "Door", 0.9f, 0, 2.1f), ("arch", "Archway", 1.4f, 0, 2.3f), ("window", "Window", 1.4f, 0.95f, 2.25f),
            ("bookcase", "Bookcase door", 1.0f, 0, 2.1f), ("panel", "Hidden panel", 0.9f, 0, 2.1f), ("mirror", "Mirror door", 0.8f, 0, 2.0f),
            ("walkthrough", "Walk-through wall", 1.0f, 0, 2.1f),
        };

        public static string NameOf(string kind)
        {
            foreach (var k in Kinds) if (k.kind == kind) return k.name;
            return kind == "open" ? "Opening" : kind;
        }

        /// <summary>A door, window or secret door of this kind in this side of a room (not yet added to the plan).</summary>
        public static PlanDoc.Opening Make(PlanDoc d, string kind, PlanDoc.Room r, char side, float at, bool flip)
        {
            var k = Kinds.First(x => x.kind == kind);
            var st = d.StoreyOf(r.storey);
            float h = st != null ? st.h : 2.8f;
            return new PlanDoc.Opening
            {
                id = kind + "_" + d.next, storey = r.storey, kind = kind, axis = side == 'E' || side == 'W' ? 'x' : 'y', pos = r.Side(side), at = at,
                w = k.w, zb = k.zb, zt = Mathf.Min(k.zt, h - 0.2f), flip = flip, mullions = kind == "window" ? 1 : 0, leaf = "door_cream",
            };
        }

        public static string CantPlace(PlanDoc d, PlanDoc.Opening o)
        {
            if (!d.OnAWall(o)) return "It needs a stretch of wall wide enough for it.";
            if (o.IsWindow && d.Underground(d.StoreyOf(o.storey))) return "This story is underground: there is nothing for a window to look out on.";
            if (d.Collides(o)) return "There is already a door or window there.";
            return null;
        }

        static PlanDoc.Room OneRoom(PlanDoc d, string storey, PlanDoc.Rect4 f, bool indoorOnly)
        {
            foreach (var r in d.RoomsOn(storey))
                if ((!indoorOnly || !r.Outdoor) && f.x0 >= r.x0 + 0.08f && f.x1 <= r.x1 - 0.08f && f.y0 >= r.y0 + 0.08f && f.y1 <= r.y1 - 0.08f) return r;
            return null;
        }

        public static string StairProblem(PlanDoc d, PlanDoc.Stair s)
        {
            int at = d.IndexOf(s.storey);
            if (at < 0 || at + 1 >= d.storeys.Count) return "There is no story above for stairs to reach. Add one first.";
            var f = d.Footprint(s);
            if (OneRoom(d, s.storey, f, true) == null) return "Stairs need to stand wholly inside one room.";
            string up = d.storeys[at + 1].id;
            if ((d.ShaftOn(s.storey) || d.ShaftOn(up)) && f.Overlaps(d.Shaft)) return "That is where the built stairs are.";
            // at the top there must be floor to step out onto, in the same room the flight comes up in
            var top = f;
            switch (s.dir) { case 0: top.y1 += 0.9f; break; case 1: top.x1 += 0.9f; break; case 2: top.y0 -= 0.9f; break; default: top.x0 -= 0.9f; break; }
            var landing = OneRoom(d, up, top, false);
            if (landing == null) return "At the top they would come up through a wall, or where there is no floor to step onto.";
            if (landing.Outdoor && Mathf.Abs(d.storeys[at + 1].z) < 0.01f) return "They would come up under the garden terrace, which is built in. Bring them up inside a room.";
            foreach (var o in d.stairs) if (o != s && (o.storey == s.storey || d.IndexOf(o.storey) == at - 1 || d.IndexOf(o.storey) == at + 1) && d.Footprint(o).Overlaps(f)) return "They would run into the other stairs.";
            foreach (var h in d.hatches) if ((h.storey == s.storey || h.storey == up) && PlanDoc.Footprint(h).Overlaps(f)) return "They would run into a hatch.";
            if (LiftIn(d, at, at + 1, f) != null) return "They would run into the elevator.";
            return null;
        }

        public static string HatchProblem(PlanDoc d, PlanDoc.Hatch h)
        {
            int at = d.IndexOf(h.storey);
            if (at <= 0) return "There is nothing under the bottom story for a hatch to lead to.";
            var f = PlanDoc.Footprint(h);
            var wide = new PlanDoc.Rect4(f.x0 - 0.1f, f.y0 - 0.6f, f.x1 + 0.1f, f.y1 + 0.1f);      // room to climb out, on its south side
            if (OneRoom(d, h.storey, wide, true) == null) return "A hatch needs floor around it, inside one room.";
            string below = d.storeys[at - 1].id;
            if (OneRoom(d, below, f, true) == null) return "Its ladder needs a room underneath to stand in.";
            if ((d.ShaftOn(h.storey)) && f.Overlaps(d.Shaft)) return "That is where the built stairs are.";
            foreach (var s in d.stairs) if ((s.storey == below || s.storey == h.storey) && d.Footprint(s).Overlaps(wide)) return "It would be in the way of the stairs.";
            foreach (var o in d.hatches) if (o != h && o.storey == h.storey && PlanDoc.Footprint(o).Overlaps(wide)) return "There is a hatch there already.";
            if (LiftIn(d, at - 1, at, wide) != null) return "It would be in the way of the elevator.";
            return null;
        }

        /// <summary>A lift whose shaft stands on any storey from index lo to hi and overlaps this ground, or null.</summary>
        static PlanDoc.Lift LiftIn(PlanDoc d, int lo, int hi, PlanDoc.Rect4 f, PlanDoc.Lift not = null)
        {
            foreach (var l in d.lifts)
            {
                if (l == not) continue;
                int a = d.IndexOf(l.from), b = d.IndexOf(l.to);
                if (d.Outside(l)) a = Mathf.Min(a, d.storeys.FindIndex(s => s.z > -0.5f));      // (outside, its tower stands on the lawn)
                if (a <= hi && b >= lo && PlanDoc.Footprint(l).Overlaps(f)) return l;
            }
            return null;
        }

        /// <summary>Why this lift can't be built where it is, or null.</summary>
        public static string LiftProblem(PlanDoc d, PlanDoc.Lift l)
        {
            var served = d.Served(l);
            if (served.Count < 2) return "An elevator needs at least two stories to go between.";
            var f = PlanDoc.Footprint(l);
            var plot = PlanDoc.Plot;
            if (f.x0 < plot.x0 - 0.01f || f.y0 < plot.y0 - 0.01f || f.x1 > plot.x1 + 0.01f || f.y1 > plot.y1 + 0.01f) return "It would go past the garden hedge.";
            int a = d.IndexOf(l.from), b = d.IndexOf(l.to);
            string Low(string s) => s.ToLowerInvariant();
            if (d.Outside(l))
            {
                if (l.kind != "glass") return "Only a glass elevator can stand out of doors against a wall. The others stand inside a room on every story they serve.";
                if (d.Underground(served[0])) return "Out of doors it can't go down underground: start it at the ground floor or higher.";
                // nothing in its way from the lawn to the top (it may stand on the terrace)
                for (int i = 0; i < d.storeys.Count; i++)
                {
                    var st = d.storeys[i];
                    if (d.Underground(st)) continue;
                    foreach (var r in d.RoomsOn(st.id))
                    {
                        if (!PlanDoc.RectOf(r).Overlaps(f)) continue;
                        if (r.Outdoor && Mathf.Abs(st.z) < 0.01f) continue;
                        return i > b ? $"Its tower would run up into the {r.name} on the {Low(st.name)}." : $"On the {Low(st.name)} it would stand in the {r.name}. Out of doors it stands against an outside wall, its door through the wall.";
                    }
                    if (d.ShaftOn(st.id) && f.Overlaps(d.Shaft)) return "That is where the built stairs are.";
                }
                // each storey's door opens through the house's outside wall, into a room
                foreach (var st in served)
                {
                    char c = l.DoorOn(st.id);
                    var hole = d.LiftDoorways(st.id).FirstOrDefault(o => o.id == l.id + "_door_" + st.id);
                    if (hole == null) return "Its door couldn't be placed.";
                    char wallSide = c == 'N' ? 'S' : c == 'S' ? 'N' : c == 'E' ? 'W' : 'E';      // the room's side the lift stands against
                    PlanDoc.Room into = null;
                    foreach (var r in d.RoomsOn(st.id))
                    {
                        if (r.Outdoor || Mathf.Abs(r.Side(wallSide) - hole.pos) > 0.02f) continue;
                        if (d.OutsideStretches(r, wallSide).Any(s => hole.at - hole.w / 2 >= s.a + 0.1f && hole.at + hole.w / 2 <= s.b - 0.1f)) { into = r; break; }
                    }
                    if (into == null) return $"On the {Low(st.name)} its door would open onto no room. Turn it (R) to face the house, and stand it right against the outside wall.";
                    if (d.HeightOf(into) < 2.3f) return $"The {into.name} is too low for its doorway.";
                    if (d.openings.Any(o => o.storey == st.id && o.axis == hole.axis && Mathf.Abs(o.pos - hole.pos) < 0.02f && Mathf.Abs(o.at - hole.at) < (o.w + hole.w) / 2 + 0.1f))
                        return $"On the {Low(st.name)} there is a door or window in the wall where its doorway would go.";
                    foreach (var s in d.stairs) { int si = d.IndexOf(s.storey); if ((si == d.IndexOf(st.id) || si == d.IndexOf(st.id) - 1) && d.Footprint(s).Overlaps(PlanDoc.Front(l, c, 1.1f))) return $"On the {Low(st.name)} its door would open onto the stairs."; }
                }
            }
            else
            {
                foreach (var st in served)
                {
                    var room = OneRoom(d, st.id, f, true);
                    if (room == null) return $"On the {Low(st.name)} it would not stand wholly inside one room. A elevator's shaft stands in a room on every story it serves (a glass one can stand outside, against a wall).";
                    if (room.kind == "attic") return "The attic's roof slopes too low for an elevator.";
                    if (d.HeightOf(room) < 2.5f) return $"The {room.name} is too low for an elevator's car.";
                    char c = l.DoorOn(st.id);
                    var front = PlanDoc.Front(l, c, 0.9f);
                    if (!(front.x0 >= room.x0 + 0.08f && front.x1 <= room.x1 - 0.08f && front.y0 >= room.y0 + 0.08f && front.y1 <= room.y1 - 0.08f))
                        return $"On the {Low(st.name)} its door would open against a wall. R turns the door to face into the room.";
                    foreach (var s in d.stairs) { int si = d.IndexOf(s.storey); if ((si == d.IndexOf(st.id) || si == d.IndexOf(st.id) - 1) && d.Footprint(s).Overlaps(front)) return $"On the {Low(st.name)} its door would open onto the stairs."; }
                }
                for (int i = a; i <= b; i++) if (d.ShaftOn(d.storeys[i].id) && f.Overlaps(d.Shaft)) return "That is where the built stairs are.";
            }
            foreach (var s in d.stairs) { int si = d.IndexOf(s.storey); if (si >= a - 1 && si <= b && d.Footprint(s).Overlaps(f)) return "It would run into the stairs."; }
            foreach (var h in d.hatches) { int hi = d.IndexOf(h.storey); if (hi >= a && hi <= b + 1 && PlanDoc.Footprint(h).Overlaps(f)) return "It would run into a hatch."; }
            int lo = d.Outside(l) ? Mathf.Min(a, d.storeys.FindIndex(s => !d.Underground(s))) : a;
            if (LiftIn(d, lo, b, f, l) != null) return "It would run into the other lift.";
            return null;
        }

        /// <summary>Why the whole plan can't be built, or null.</summary>
        public static string Problem(PlanDoc d)
        {
            string p = d.Problem();
            if (p != null) return p;
            foreach (var s in d.stairs) { p = StairProblem(d, s); if (p != null) return "The stairs: " + char.ToLowerInvariant(p[0]) + p.Substring(1); }
            foreach (var h in d.hatches) { p = HatchProblem(d, h); if (p != null) return "The hatch: " + char.ToLowerInvariant(p[0]) + p.Substring(1); }
            foreach (var l in d.lifts) { p = LiftProblem(d, l); if (p != null) return "The elevator: " + char.ToLowerInvariant(p[0]) + p.Substring(1); }
            return null;
        }

        /// <summary>A new storey on top, with the same rooms as the one under it (bare, no doors yet).</summary>
        /// <summary>A town building's plan: its storeys and its outside walls are the ones its outside has.</summary>
        public static bool InTown(PlanDoc d) => d != null && d.tag != null && d.tag.StartsWith("T");
        const string TownStoreys = "A town building has the stories its outside has: change them with \"Change its outside\" on the map.";

        public static string AddStorey(PlanDoc d)
        {
            if (InTown(d)) return TownStoreys;
            if (d.storeys.Count >= 8) return "Eight stories is as tall as the house goes.";
            var top = d.storeys[d.storeys.Count - 1];
            int floorNo = d.storeys.Count - d.storeys.FindIndex(s => Mathf.Abs(s.z) < 0.01f);
            var st = new PlanDoc.Storey { id = d.NewId("S"), name = Floors.Name(floorNo), z = top.z + top.h + 0.3f, h = 2.8f };
            var under = d.RoomsOn(top.id).Where(r => !r.Outdoor).ToList();
            if (under.Count == 0) under = d.RoomsOn(top.id).ToList();
            d.storeys.Add(st);
            foreach (var r in under)
                d.rooms.Add(new PlanDoc.Room { id = d.NewId("R"), name = "Room", storey = st.id, x0 = r.x0, y0 = r.y0, x1 = r.x1, y1 = r.y1 });
            return null;
        }

        static readonly string[] Depths = { "Lower basement", "Basement level 3", "Basement level 4", "Basement level 5" };

        /// <summary>A new storey dug underneath the lowest one: empty, for rooms to be drawn in (under the house or
        /// out under the garden).</summary>
        public static string AddStoreyBelow(PlanDoc d)
        {
            if (InTown(d)) return TownStoreys;
            if (d.storeys.Count >= 8) return "Eight stories is as many as the house can have.";
            var low = d.storeys[0];
            float h = 2.8f;
            string name = d.shaftFrom < Depths.Length ? Depths[d.shaftFrom] : "Deep basement";
            d.storeys.Insert(0, new PlanDoc.Storey { id = d.NewId("S"), name = name, z = low.z - h - 0.3f, h = h });
            d.shaftFrom++;
            return null;
        }

        public static string RemoveBottomStorey(PlanDoc d)
        {
            if (InTown(d)) return TownStoreys;
            if (d.shaftFrom <= 0) return "The basement the house was built with stays; only levels you dug can be filled in.";
            var low = d.storeys[0];
            string above = d.storeys[1].id;
            d.rooms.RemoveAll(r => r.storey == low.id);
            d.openings.RemoveAll(o => o.storey == low.id);
            d.stairs.RemoveAll(s => s.storey == low.id);
            d.hatches.RemoveAll(h => h.storey == low.id || h.storey == above);      // (a hatch above led down into it)
            // a lift that came down to it stops one storey higher now (or goes, if that leaves it one storey)
            foreach (var l in d.lifts) if (l.from == low.id) { l.from = above; l.doors.Remove(low.id); }
            d.lifts.RemoveAll(l => l.from == l.to || l.to == low.id);
            d.storeys.RemoveAt(0);
            d.shaftFrom--;
            return null;
        }

        /// <summary>Where a door or window is, in words: "between the Kitchen and the Hall", "in the Kitchen".</summary>
        public static string Where(PlanDoc d, PlanDoc.Opening o)
        {
            var names = new List<string>();
            foreach (var r in d.RoomsOn(o.storey))
                foreach (char side in o.axis == 'x' ? "EW" : "NS")
                {
                    if (Mathf.Abs(r.Side(side) - o.pos) > 0.02f) continue;
                    var (a, b) = r.Span(side);
                    if (o.at > a && o.at < b && !names.Contains(r.name)) names.Add(r.name);
                }
            return names.Count >= 2 && names[0] != names[1] ? $"between the {names[0]} and the {names[1]}" : names.Count >= 1 ? $"in the {names[0]}" : "in the wall";
        }

        public static string RemoveTopStorey(PlanDoc d)
        {
            if (InTown(d)) return TownStoreys;
            if (d.storeys.Count <= d.shaftFrom + d.shaftStoreys) return "The stories the house was built with stay; only ones you added can be taken off.";
            var top = d.storeys[d.storeys.Count - 1];
            string below = d.storeys[d.storeys.Count - 2].id;
            d.rooms.RemoveAll(r => r.storey == top.id);
            d.openings.RemoveAll(o => o.storey == top.id);
            d.hatches.RemoveAll(h => h.storey == top.id);
            d.stairs.RemoveAll(s => s.storey == top.id || s.storey == below);
            foreach (var l in d.lifts) if (l.to == top.id) { l.to = below; l.doors.Remove(top.id); }
            d.lifts.RemoveAll(l => l.from == l.to || l.from == top.id);
            d.storeys.Remove(top);
            return null;
        }
    }
}
