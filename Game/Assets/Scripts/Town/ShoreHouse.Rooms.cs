using System;
using System.Collections.Generic;
using System.Linq;
using Together.Build;
using UnityEngine;

namespace Together.Town
{
    /// <summary>
    /// What the Shorefolk's houses are inside: rooms, stairs and lofts laid out for the way each house stands (its door, its windows,
    /// its chimney and its roof decide them), as a floor plan (Build/PlanDoc.cs) in the house's own measures: x to the right as one looks at
    /// its front, y back from the front, z up. With it what a floor plan has no word for: hearths, rafters and beams (ShoreHouse.Beams.cs).
    /// </summary>
    public partial class ShoreHouse
    {
        /// <summary>How deep the outside walls are, from their face to the rooms.</summary>
        public const float Band = 0.30f;
        /// <summary>How high the ground floor lies (the ground under a house is made level a hand under this).</summary>
        public const float Floor0 = 0.03f;
        static readonly HashSet<string> _roomy = new HashSet<string> { "row", "gable", "cottage", "flintcot", "tallhouse", "bakehouse", "inn", "hall", "smithy", "long", "boathouse", "roundbarn", "windmill" };
        /// <summary>Can one go into it?</summary>
        public static bool Roomy(TownPlan.Building b) => b.style == TownPlan.Style.shore && _roomy.Contains(b.kind);

        /// <summary>A chimney breast on a wall. (x, y): the middle of its front; dir: the way it looks (0 back, 1 right, 2 the front, 3 left); d: how deep it stands; z to top.</summary>
        public struct Hearth { public float x, y, w, d, z, top; public int dir; public bool fire, big, oven; public PlanDoc.Rect4 Foot => dir switch { 0 => new PlanDoc.Rect4(x - w / 2, y - d, x + w / 2, y), 2 => new PlanDoc.Rect4(x - w / 2, y, x + w / 2, y + d), 1 => new PlanDoc.Rect4(x - d, y - w / 2, x, y + w / 2), _ => new PlanDoc.Rect4(x, y - w / 2, x + d, y + w / 2) }; }

        /// <summary>A house's inside, thought out: its plan, how high the underside of its roof is, its hearths, and which of its windows and doors look into it.</summary>
        public sealed class Within { public PlanDoc plan; public Func<float, float, float> over; public List<Hearth> hearths; public HashSet<(int, int, int)> real; /* where the ceiling under the roof is folded: at these places along the ridge, and at these across it */ public List<float> foldX = new List<float>(), foldY = new List<float>(); public List<(string id, Hole h, int side)> doors = new List<(string, Hole, int)>();
            /// <summary>Doors no wall of the plan has a place for (a mill's, out to the walk round it).</summary>
            public List<PlanDoc.Opening> more = new List<PlanDoc.Opening>(); }

        /// <summary>Works out the inside of a house as it stands (hid: how far up its neighbors hide its sides).</summary>
        public static Within Inside(TownPlan.Building b, float[] hid)
        {
            var h = Make(b, 2, hid, new Mason { dry = true }); var w = h.LayOut();
            if (Round(b)) { w.plan.frame = Opened.Frame(b); h.RoundWays(w); return w; } if (b.Open) try { var d = PlanDoc.FromJson(b.inside[0]); d.openings.RemoveAll(o => o.facade); w.plan = h._d = d; } catch (Exception e) { Debug.LogWarning($"[Town] {b.id}: its plan can't be read: {e.Message}"); }
            w.plan.frame = Opened.Frame(b); h.Through(w); w.plan.DropStrays(); return w;
        }

        // ------------------------------------------------------------------ laying it out

        PlanDoc _d; readonly List<Hearth> _hearths = new List<Hearth>(); Dice _pick;
        bool Halled => b.kind == "row" && !b.shop && two && L >= 8.6f;
        /// <summary>A shop with a home over it: behind the shop the family's kitchen, and beside the stair a hall that leads to the back door.</summary>
        bool Backed => b.kind == "row" && b.shop && two;
        /// <summary>How wide the hall of a longer house is: its stair and a passage beside it.</summary>
        const float HallW = 2.3f;
        /// <summary>How wide the bathroom beside the kitchen of a low house is: with its eaves on the lane, and with its gable on it.</summary>
        const float BathW = 2.3f, LowBath = 2.1f;
        /// <summary>Where the wall between the two bedrooms of a longer house runs: clear of its chimney, which then stands in the bigger one.</summary>
        float BedsCut(float chimney) => chimney > 0 ? chimney - 0.65f : chimney + 0.65f;
        /// <summary>A house with its gable on the lane: where the wall between its front room and its kitchen is (its chimney stands in it).</summary>
        float Midwall => two ? -hy + 6.35f : hy - Band - Mathf.Max(3.2f, 0.36f * W);

        static readonly string[] LimeWas = { "plaster@cream", "plaster@white", "plaster@cream", "plaster@sage", "plaster@white", "plaster@sky" }, FlaggedWas = { "flags@sandstone", "flags@limestone", "floor_tiles@terracotta", "flags@limestone" }, PlankedWas = { "boards_wide@oak", "boards_wide@honey", "boards@oak", "boards_wide@oak" },
            PapersWas = { "ditsy@blue_on_white", "rosebuds@pink_on_cream", "shiplap@cream", "plaster@white", "vines@sage_on_white", "shiplap@white", "plaster@sky", "daisies@on_butter", "plaster@cream" }, UpperWas = { "boards_wide@honey", "boards_wide@oak", "boards_wide@white-washed", "boards_wide@oak" }, Leaves = { "C2A07C", "E2CBA4", "A9B8A6", "F0E6D2", "B08F70" };
        static readonly string[] Selling3 = { "shiplap@cream", "wood_panel@oak", "plaster@cream" }; string Pick(string[] a) => _pick.Of(a);

        PlanDoc.Storey Up(float z, float h) { int f = _d.storeys.Count; var s = new PlanDoc.Storey { id = _d.tag + "F" + f, name = Opened.StoreyName(f), z = z, h = h, thin = f > 0 }; _d.storeys.Add(s); return s; }
        PlanDoc.Room Room(PlanDoc.Storey s, string name, float x0, float x1, float y0, float y1, string wall, string floor, bool open = false)
        {
            var r = new PlanDoc.Room { id = _d.NewId("room"), name = name, storey = s.id, x0 = Mathf.Min(x0, x1), x1 = Mathf.Max(x0, x1), y0 = y0, y1 = y1, wall = wall, floor = floor, ceil = open ? "open" : "ceiling@cream", trim = true }; _d.rooms.Add(r); return r;
        }
        /// <summary>A door between two rooms: in a wall that stands at x (ax 'x') or at y, its middle at `at` along it.</summary>
        void Between(PlanDoc.Storey s, char ax, float pos, float at, float w = 0.92f, bool hinge = false) => _d.openings.Add(new PlanDoc.Opening { id = _d.NewId("door"), storey = s.id, axis = ax, pos = pos, at = at, w = w, zt = 2.12f, leaf = "door_" + _leaf, hingeB = hinge });
        string _leaf;
        void Stairs(PlanDoc.Storey s, float x, float y, int dir) => _d.stairs.Add(new PlanDoc.Stair { id = _d.NewId("stairs"), storey = s.id, x = x, y = y, dir = dir, narrow = true });
        void Loft(PlanDoc.Storey s, float x, float y, int dir) => _d.hatches.Add(new PlanDoc.Hatch { id = _d.NewId("hatch"), storey = s.id, x = x, y = y, dir = dir });
        void Breast(float x, float y, int dir, float w, float d, float z, float top, bool fire = true, bool big = false) => _hearths.Add(new Hearth { x = x, y = y, dir = dir, w = w, d = d, z = z, top = top, fire = fire, big = big });
        const float ToRoof = 99;
        static readonly string[] SellingWas = { "shiplap@cream", "wood_panel@oak", "plaster@cream", "shiplap@white" }, SplashWas = { "tile_half@white_under_sky", "square_tile@white", "tile_half@white_under_mint", "subway@white", "square_tile@mint", "tile_half@white_under_blush", "square_tile@sky", "subway@sage" }, WetWas = { "checker@black_and_white", "hex@white_and_grey", "floor_tiles@white", "checker@blue_and_white", "hex@white_and_mint", "floor_tiles@seafoam", "floor_tiles@sky" };
        /// <summary>Where a wall between two rooms may meet the outside walls (sides: 0 the front, 1 the left end, 2 the back, 3 the right end): as near to `want` as the windows and doors of that floor let it.</summary>
        float Past(float want, float lo, float hi, int floor, params int[] sides)
        {
            if (lo > hi) (lo, hi) = (hi, lo); float best = Mathf.Clamp(want, lo, hi), off = 99;
            for (float p = lo; p <= hi + 0.001f; p += 0.04f)
            {
                if (Mathf.Abs(p - want) >= off) continue; bool ok = true; foreach (var (side, fl, o, _) in openings) if (fl == floor && sides.Contains(side) && Mathf.Abs((side == 0 || side == 3 ? o.Cx : -o.Cx) - p) < o.W / 2 + 0.13f) { ok = false; break; }
                if (ok) { off = Mathf.Abs(p - want); best = p; }
            }
            return best;
        }
        void Bath(PlanDoc.Storey s, float x0, float x1, float y0, float y1, bool open) => Room(s, "Bathroom", x0, x1, y0, y1, Pick(Splash), Pick(Wet), open);
        /// <summary>A way through without a door: a frame of wood where one goes from a landing into a passage, or as good as no wall at all between two parts of one room.</summary>
        void Gap(PlanDoc.Storey s, char ax, float pos, float at, float w, bool frame) => _d.openings.Add(new PlanDoc.Opening { id = _d.NewId("way"), storey = s.id, kind = frame ? "arch" : "open", axis = ax, pos = pos, at = at, w = w, zt = frame ? 2.12f : 2.3f });

        Within LayOut()
        {
            _d = new PlanDoc { tag = "T" + b.id + "_", shaftStoreys = 0, shaftFrom = 0, shaft = new[] { 0f, 0f, 0f, 0f }, next = 1 }; _pick = new Dice(b.seed + 411); _leaf = RoomDoor(Pick(Leaves));
            switch (b.kind) { case "gable": GableRooms(); break; case "cottage": CottageRooms(); break; case "flintcot": FlintRooms(); break; case "tallhouse": TallRooms(); break; case "inn": InnRooms(); break; case "hall": HallRooms(); break; case "smithy": SmithyRooms(); break; case "long": LongRooms(); break; case "boathouse": BoatRooms(); break; case "roundbarn": case "windmill": RoundRooms(); break; default: RowRooms(); break; }
            return new Within { plan = _d, over = beneath, hearths = _hearths, foldX = _foldX, foldY = _foldY };
        }

        void RowRooms()
        {
            float X = hx - Band, Y = hy - Band, s = hand, cy = stacks[0].y, end = -s * X; string lime = Pick(Lime), stone = Pick(Flagged), wood = Pick(Planked), paper = Pick(Papers), up = Pick(Upper); int look = s > 0 ? 1 : 3, on = s > 0 ? 1 : 3;
            float z1 = two ? Upstairs + 0.03f : H + 0.02f; var g = Up(Floor0, z1 - Floor0 - 0.10f); bool bakes = b.kind == "bakehouse"; if (!bakes || s > 0) Breast(end + s * 0.55f, cy, look, 1.5f, 0.55f, Floor0, g.z + g.h, true, true); if (bakes) _hearths.Add(new Hearth { x = X - 0.52f, y = 0.95f, w = 1.45f, d = 0.52f, z = Floor0, top = g.z + g.h, dir = 3, fire = true, oven = true });
            if (Halled) { Room(g, "Kitchen", end, s * (X - HallW), -Y, Y, lime, stone); Room(g, "Hall", s * (X - HallW), s * X, -Y, Y, lime, stone).kind = "hall"; Between(g, 'x', s * (X - HallW), -Y + 0.75f); }
            else if (b.shop && !two)
            {
                float xb = s * (X - BathW); Room(g, bakes ? "Bakery" : "Shop", -X, X, -Y, 0.1f, Pick(Selling), wood);
                if (bakes) { Room(g, "Bakehouse", -X, X, 0.1f, Y, lime, stone); Between(g, 'y', 0.1f, s * (X - 1.35f)); }
                else { Room(g, "Kitchen", end, xb, 0.1f, Y, lime, stone); Bath(g, xb, s * X, 0.1f, Y, false); Between(g, 'x', xb, Y - 0.8f); Between(g, 'y', 0.1f, xb - s * 0.66f); }
            }
            else if (!two)
            {
                // (low: the room with the fire in front, the kitchen behind it as good as open to it, and the bathroom in the corner beside the kitchen)
                float xb = s * (X - BathW), c = Mathf.Max(Y - 2.2f, cy + 0.86f); Room(g, "Living room", -X, X, -Y, c, lime, stone); Room(g, "Kitchen", end, xb, c, Y, lime, stone); Bath(g, xb, s * X, c, Y, false); Between(g, 'x', xb, c + 0.58f, 0.90f); Gap(g, 'y', c, (end + xb) / 2, Mathf.Abs(xb - end) - 0.5f, false);
            }
            else if (b.shop)
            {
                // (the stair stands in a hall that runs from the front door to the back one, open to the shop along its whole side; behind the shop the kitchen)
                float c = Mathf.Max(Y - 2.6f, cy + 0.86f), xs = s * (X - HallW); string panel = Pick(Selling); Room(g, "Shop", end, xs, -Y, c, panel, wood); Room(g, "Kitchen", end, xs, c, Y, lime, stone); Room(g, "Hall", xs, s * X, -Y, Y, panel, wood).kind = "hall";
                Gap(g, 'x', xs, (c - Y) / 2, c + Y - 0.5f, false); Between(g, 'x', xs, Y - 0.72f, 0.90f);
            }
            else Room(g, "Kitchen", -X, X, -Y, Y, lime, stone);
            if (!two)
            {
                var l = Up(z1, 1.9f); Room(l, "Loft", -X, X, -Y, Y, paper, up, true); if (bakes) Loft(l, -s * 0.2f, 0.58f, s > 0 ? 3 : 1); else if (b.shop) Loft(l, -s * 1.1f, 0.58f, s > 0 ? 3 : 1); else Loft(l, s * (X - 0.42f), 0.45f, on); Breast(end + s * 0.50f, cy, look, 0.95f, 0.50f, z1, ToRoof, false); return;
            }
            Stairs(g, s * (X - StairHalf - 0.02f), -Y + StairAt, 0); var t = Up(z1, 2.1f); float ln = s * (X - Landing); Room(t, "Landing", ln, s * X, -Y, Y, lime, up, true).kind = "hall"; Breast(end + s * 0.50f, cy, look, 0.95f, 0.50f, z1, ToRoof, false);
            // (every room has a door of its own from the landing or its passage: none is a way through to another)
            int far = s > 0 ? 1 : 3;
            if (Mathf.Abs(ln - end) < 5.9f) { float c = cy + 0.62f > Y - 1.8f ? cy - 0.62f : Past(Y - 2.3f, cy + 0.62f, Y - 1.8f, 1, far); Room(t, "Bedroom", end, ln, -Y, c, paper, up, true); Bath(t, end, ln, c, Y, true); Between(t, 'x', ln, -Y + 0.75f); Between(t, 'x', ln, Y - 0.75f); return; }
            // (a longer one: the big bedroom at the chimney, reached by a passage between a smaller one and the bathroom)
            float m = Past(ln - s * 2.85f, ln - s * 3.2f, ln - s * 2.35f, 1, 0, 2), p1 = Y - 2.15f, p0 = p1 - 1.08f, mid = (m + ln) / 2; Room(t, "Bedroom", end, m, -Y, Y, paper, up, true); Room(t, "Passage", m, ln, p0, p1, lime, up, true).kind = "hall"; Room(t, "Back bedroom", m, ln, -Y, p0, Pick(Papers), up, true); Bath(t, m, ln, p1, Y, true);
            Gap(t, 'x', ln, (p0 + p1) / 2, 0.92f, true); Between(t, 'x', m, (p0 + p1) / 2, 0.90f); Between(t, 'y', p0, mid, 0.90f); Between(t, 'y', p1, mid, 0.90f);
        }

        void GableRooms()
        {
            float X = hx - Band, Y = hy - Band, s = hand, mw = Midwall, z1 = two ? Upstairs - 0.05f + 0.03f : H + 0.02f, jut = two && b.form == 1 ? 0.42f : 0; string lime = Pick(Lime), stone = Pick(Flagged), wood = Pick(Planked), paper = Pick(Papers), up = Pick(Upper);
            var g = Up(Floor0, z1 - Floor0 - 0.10f); Room(g, b.shop ? "Shop" : "Living room", -X, X, -Y, mw, b.shop ? Pick(Old ? Selling3 : Selling) : lime, wood); float kx = two ? -s * X : -s * (X - LowBath); Room(g, "Kitchen", kx, s * X, mw, Y, lime, stone); if (!two) { Bath(g, -s * X, kx, mw, Y, false); Between(g, 'x', kx, mw + 1.3f, 0.90f); } Between(g, 'y', mw, two ? -s * (X - 0.7f) : s * (X - 0.7f));
            Breast(s * 0.1f, mw - 0.45f, 2, 1.3f, 0.45f, Floor0, g.z + g.h); Breast(s * 0.1f, mw + 0.45f, 0, 1.3f, 0.45f, Floor0, g.z + g.h, true, true);
            if (!two) { var l = Up(z1, 1.9f); Room(l, "Loft", -X, X, -Y, Y, paper, up, true); Loft(l, -0.05f, Y - 0.45f, 0); Breast(s * 0.1f, mw - 0.36f, 2, 0.9f, 0.72f, z1, ToRoof, false); return; }
            Stairs(g, s * (X - StairHalf - 0.02f), -Y + StairAt, 0); var t = Up(z1, 2.1f); float ln = s * (X - Landing); Room(t, "Landing", ln, s * X, -Y - jut, mw, lime, up, true).kind = "hall"; Room(t, "Front bedroom", -s * X, ln, -Y - jut, mw, paper, up, true); 
            // (behind the landing a passage: on one side the back bedroom, at its end the bathroom)
            float xb = Past(s * (X - 2.45f), s * Mathf.Max(0.62f, X - 2.8f), s * (X - 2.1f), 1, 2), yp = Mathf.Max(mw + 1.1f, Y - 3.2f), px = (xb + s * X) / 2; Room(t, "Back bedroom", -s * X, xb, mw, Y, Pick(Papers), up, true); Room(t, "Passage", xb, s * X, mw, yp, lime, up, true).kind = "hall"; Bath(t, xb, s * X, yp, Y, true);
            Between(t, 'x', ln, mw - 1.05f); Gap(t, 'y', mw, px, 1.0f, true); Between(t, 'x', xb, mw + 0.58f, 0.90f); Between(t, 'y', yp, px, 0.90f); Breast(s * 0.1f, mw - 0.36f, 2, 0.9f, 0.36f, z1, ToRoof, false); Breast(s * 0.1f, mw + 0.36f, 0, 0.9f, 0.36f, z1, ToRoof, false);
        }

        void CottageRooms()
        {
            int fm = b.form % Forms.Length; float X = hx - Band, Y = hy - Band, k = L / 9.2f, z1 = H + 0.02f; bool loft = fm != 2 && fm != 4, endStack = Forms[fm].stack > 5; string lime = Pick(Lime), stone = Pick(Flagged), paper = Pick(Papers), up = Pick(Upper);
            float xp = fm < 2 ? -1.05f * k : fm == 5 ? -1.35f * k : stacks[0].x; var g = Up(Floor0, loft ? z1 - Floor0 - 0.10f : 2.6f); Room(g, "Living room", xp, X, -Y, Y, lime, stone, true); float c = Past(Y - 2.2f, 0.82f, Y - 1.8f, 0, 1); Room(g, "Bedroom", -X, xp, -Y, c, loft ? paper : lime, loft ? up : stone, !loft); Bath(g, -X, xp, c, Y, !loft);
            Between(g, 'x', xp, fm < 2 ? -1.5f : -1.75f); Between(g, 'x', xp, Y - 0.72f, 0.90f);
            if (endStack) Breast(X - 0.6f, 0.1f, 3, 1.9f, 0.6f, Floor0, ToRoof, true, true); else { float cx = stacks[0].x; Breast(cx + 0.5f, 0.1f, 1, 1.5f, fm == 5 ? cx + 0.5f - xp : 0.5f, Floor0, ToRoof, true, true); if (fm != 5) Breast(cx - (loft ? 0.36f : 0.42f), 0.1f, 3, 1.2f, loft ? 0.36f : 0.42f, Floor0, loft ? g.z + g.h : ToRoof, !loft); if (fm == 3) Breast(cx - 0.38f, 0.1f, 3, 1.06f, 0.38f, z1, ToRoof, false); }
            if (!loft) return; var l = Up(z1, 1.9f); Room(l, "Loft", -X, xp, -Y, Y, Pick(Papers), up, true); if (fm < 2) Loft(l, xp - 0.5f, 0.28f, 1); else Loft(l, -X + 0.42f, 0.28f, 3);
        }

        void FlintRooms()
        {
            float X = hx - Band, Y = hy - Band, xp = 1.5f, z1 = H + 0.02f; string lime = Pick(Lime), stone = Pick(Flagged), wood = Pick(Planked), paper = Pick(Papers), up = Pick(Upper); var g = Up(Floor0, z1 - Floor0 - 0.10f); Room(g, "Kitchen", -X, xp, -Y, Y, lime, stone); float c = Past(Y - 2.25f, 0.76f, Y - 1.8f, 0, 3); Room(g, "Parlor", xp, X, -Y, c, paper, wood); Bath(g, xp, X, c, Y, false); Between(g, 'x', xp, -1.95f); Between(g, 'x', xp, Y - 0.72f, 0.90f);
            Breast(0.5f, 0, 3, 1.6f, xp - 0.5f, Floor0, g.z + g.h, true, true); Breast(xp + 0.36f, 0, 1, 1.2f, 0.36f, Floor0, g.z + g.h); var l = Up(z1, 1.9f); Room(l, "Loft", -X, X, -Y, Y, Pick(Papers), up, true); Loft(l, -X + 0.42f, 0, 3); Breast(0.5f, 0, 3, 1.2f, 0.85f, z1, ToRoof, false);
        }

        void TallRooms()
        {
            float X = hx - Band, Y = hy - Band, z1 = Upstairs + 0.03f; string lime = Pick(Lime), stone = Pick(Flagged), wood = Pick(Planked), up = Pick(Upper); var g = Up(Floor0, z1 - Floor0 - 0.10f); const float hw = 1.2f; Room(g, "Hall", -hw, hw, -Y, Y, lime, stone).kind = "hall"; Room(g, "Kitchen", -X, -hw, -Y, Y, lime, stone); Room(g, "Parlor", hw, X, -Y, Y, Pick(Papers), wood);
            Between(g, 'x', -hw, -1.4f); Between(g, 'x', hw, -Y + 0.72f); Stairs(g, hw - StairHalf - 0.07f, -Y + StairAt, 0); var t = Up(z1, 2.1f); Room(t, "Landing", -hw, hw, -Y, Y, lime, up, true).kind = "hall"; float c = Past(Y - 2.25f, 0.72f, Y - 1.8f, 1, 1); Room(t, "Bedroom", -X, -hw, -Y, c, Pick(Papers), up, true); Bath(t, -X, -hw, c, Y, true); Between(t, 'x', -hw, Y - 0.72f, 0.90f); Room(t, "Best bedroom", hw, X, -Y, Y, Pick(Papers), up, true); Between(t, 'x', -hw, -1.4f); Between(t, 'x', hw, Y - 0.65f);
            for (int e = -1; e <= 1; e += 2) { int dir = e < 0 ? 1 : 3; Breast(e * (X - 0.45f), 0, dir, 1.45f, 0.45f, Floor0, g.z + g.h, true, e < 0); Breast(e * (X - 0.42f), 0, dir, 1.15f, 0.42f, z1, ToRoof); }
        }

        void InnRooms()
        {
            float X = hx - Band, Y = hy - Band, wall = InnWall, z1 = InnUp + 0.03f, right = hx - 3.9f, q = L / 13f, back = -2.1f * q; string stone = "flags@sandstone"; var g = Up(Floor0, z1 - Floor0 - 0.10f); Room(g, "Taproom", -X, right, -Y, wall, "plaster@cream", "boards_wide@oak"); Room(g, "Inn kitchen", -X, back, wall, Y, "plaster@white", stone); Room(g, "Back hall", back, right, wall, Y, "plaster@cream", stone).kind = "hall";
            Between(g, 'y', wall, -1.65f, 1.0f); Between(g, 'x', back, wall + 0.75f, 0.92f); Stairs(g, -0.55f, Y - StairHalf - 0.05f, 1); var t = Up(z1, 2.1f); float w0 = Past(-6.08f * q / 1.27f, -X + 1.6f, -4.78f * q, 1, 2), w1 = Past(5.9f * q / 1.27f, 4.6f * q, X - 1.6f, 1, 2); Room(t, "Gallery", w0, w1, wall, Y, "plaster@cream", "boards_wide@oak", true).kind = "hall"; Bath(t, -X, w0, wall, Y, true); Bath(t, w1, X, wall, Y, true); Between(t, 'x', w0, wall + 0.62f, 0.90f); Between(t, 'x', w1, wall + 0.62f, 0.90f);
            float[] cut = { -X, -3.95f * q, -1.8f * q, 0.4f * q, 2.9f * q, X }, at = { -4.38f * q, -2.9f * q, -0.7f * q, 2.35f * q, 4.2f * q }; string[] bird = { "The Kingfisher", "The Heron", "The Teal", "The Swan", "The Wren" }, paper = { "plaster@sky", "shiplap@cream", "vines@sage_on_white", "ditsy@blue_on_white", "rosebuds@pink_on_cream" };
            for (int i = 0; i < 5; i++) { Room(t, bird[i], cut[i], cut[i + 1], -Y, wall, paper[i], "boards_wide@honey", true); Between(t, 'y', wall, at[i]); }
            float c1 = stacks[0].x, c2 = stacks[1].x; Breast(c1 + 0.45f, 0.05f, 1, 1.7f, c1 + 0.45f + X, Floor0, g.z + g.h, true, true); Breast(c1, wall + 0.5f, 0, 1.6f, 0.5f, Floor0, g.z + g.h, true, true); Breast(c2, wall - 0.6f, 2, 1.5f, 0.6f, Floor0, g.z + g.h, true, true);
            Breast(c1, wall - 1.39f, 2, 1.0f, 1.39f, z1, ToRoof); Breast(c2, wall - 1.39f, 2, 1.0f, 1.39f, z1, ToRoof);
        }

        const float InnUp = 3.12f, InnWall = 1.2f;
        /// <summary>The market hall: how high the room over the market lies, and where on its end the stair's door is.</summary>
        const float HallUp = 3.32f, HallDoor = 1.9f;
        void HallRooms() { var g = Up(HallUp + 0.02f, 2.2f); g.thin = true; Room(g, "Council room", -hx, hx, -hy - 0.13f, hy + 0.13f, "plaster@cream", "boards_wide@oak", true); }
        void SmithyRooms() { float X = hx - Band, Y = hy - Band; var g = Up(Floor0, 2.8f); Room(g, "Repair shop", -X, RepairWall, -Y, Y, Old ? "shiplap@white" : Selling[0], Old ? "boards_wide@oak" : Planked[0], true); Room(g, "Workshop", RepairWall, X, -Y, Y, "plaster@white", age < Age.Seventies ? "flags@limestone" : "concrete@pale", true); Between(g, 'x', RepairWall, 1.55f, 1.1f); Breast(RepairWall - 0.42f, RepairFire, 3, 1.35f, 0.42f, Floor0, ToRoof, true); Breast(RepairWall + 0.42f, RepairFire, 1, 1.35f, 0.42f, Floor0, ToRoof, true); }
        /// <summary>The wall between the shop and the workshop, and the chimney in the middle of it: a fire on either side.</summary>
        const float RepairWall = -1.0f, RepairFire = -0.35f;
        void LongRooms() { float X = hx - Band, Y = hy - Band, xk = X - LongEnd; var g = Up(Floor0, 2.9f); Room(g, "Village hall", -X, xk, -Y, Y, "plaster@cream", "boards_wide@oak", true); Room(g, "Hall kitchen", xk, X, -0.6f, Y, "plaster@white", Old ? "flags@limestone" : Flagged[0], true); Room(g, "Cloakroom", xk, X, -Y, -0.6f, Old ? "shiplap@white" : Lime[0], Old ? "flags@limestone" : Flagged[0], true); Between(g, 'x', xk, 2.6f, 1.0f); Between(g, 'x', xk, -Y + 0.9f, 0.92f); Breast(xk - 0.6f, 0.4f, 3, 1.8f, 0.6f, Floor0, ToRoof, true, true); }
        /// <summary>How long the end of the village hall with its kitchen and its cloakroom is.</summary>
        const float LongEnd = 3.6f;
        void BoatRooms() { float X = hx - Band, Y = hy - Band; var g = Up(Floor0, 2.6f); Room(g, b.name != null && b.name.Contains("net") ? "Net loft" : "Boathouse", -X, X, -Y, Y, "wood_panel@oak", "boards_wide@grey-washed", true); }

        // ------------------------------------------------------------------ its windows and doors, from inside

        /// <summary>Finds for every opening in the walls the room behind it, and gives that room its window or its door.</summary>
        void Through(Within w)
        {
            w.real = new HashSet<(int, int, int)>(); var d = w.plan; int n = 0;
            foreach (var (side, floor, h, door) in openings)
            {
                bool gate = !door && h.y0 < 0.01f, bow = !door && !gate && h.W > 1.4f && (Mathf.Abs(h.y0 - 0.52f) < 0.01f || Mathf.Abs(h.y0 - 0.42f) < 0.01f); if (b.kind == "inn" && gate || b.kind == "boathouse" && side == 3 && !door) continue;      // (the way through to the yard; the loading door, boarded)
                bool ns = side % 2 == 0; float at = side == 0 || side == 3 ? h.Cx : -h.Cx, g = gate || bow ? 0 : 0.085f, top = h.rise > 0.001f ? h.Spring - 0.02f : h.y1 - g, low = door || gate ? h.y0 : h.y0 + (bow ? 0.10f : g); char c = side == 0 ? 'S' : side == 1 ? 'W' : side == 2 ? 'N' : 'E'; if (b.kind == "hall" && door) { g = 0; top = h.y1; }
                for (int i = d.storeys.Count - 1; i >= 0; i--)
                {
                    var st = d.storeys[i]; if (low < st.z - 0.32f) continue; var rooms = d.RoomsOn(st.id).Where(q => !q.Outdoor).ToList(); if (rooms.Count == 0) continue; float line = c == 'S' || c == 'W' ? rooms.Min(q => q.Side(c)) : rooms.Max(q => q.Side(c));
                    var r = rooms.FirstOrDefault(q => Mathf.Abs(q.Side(c) - line) < 0.02f && at > q.Span(c).a && at < q.Span(c).b); if (r == null) continue;      // (nothing there under the roof: a room below may go up as far)
                    // (only where the wall there is the house's own: an end that a barn or a workshop goes on behind has none)
                    if (Mathf.Abs(Mathf.Abs(line) - (ns ? b.kind == "hall" ? hy + 0.13f : hy - Band : b.kind == "hall" ? hx : hx - Band)) > 0.45f) continue;
                    var (a0, a1) = r.Span(c); float lo = Mathf.Max(at - h.W / 2 + g, a0 + 0.1f), hi = Mathf.Min(at + h.W / 2 - g, a1 - 0.1f), zb = Mathf.Max(0, low - st.z), zt = Mathf.Min(top - st.z, r.Bare ? 99 : st.h - 0.02f); if (hi - lo < 0.3f || zt - zb < 0.2f || hi - lo < (h.W - 2 * g) * 0.8f) break;
                    if (_hearths.Any(q => { var f = q.Foot; if (q.top < st.z + zb + 0.1f || q.z > st.z + zt) return false; return (ns ? f.x1 > lo + 0.03f && f.x0 < hi - 0.03f : f.y1 > lo + 0.03f && f.y0 < hi - 0.03f) && (c == 'S' ? f.y0 < line + 0.1f : c == 'N' ? f.y1 > line - 0.1f : c == 'W' ? f.x0 < line + 0.1f : f.x1 > line - 0.1f); })) break;      // (a chimney goes up there)
                    var o = new PlanDoc.Opening { id = d.tag + (door ? "front" : "pane") + n++, storey = st.id, kind = door ? "door" : gate ? "open" : "window", axis = ns ? 'y' : 'x', pos = line, at = (lo + hi) / 2, w = hi - lo, zb = door || gate ? 0 : zb, zt = zt, facade = true, leaf = "door_" + (side == 0 || b.kind == "hall" ? Paint(b.accent) : "E2CBA4") };
                    if (d.Collides(o)) break; d.openings.Add(o); w.real.Add(Mark(side, h)); if (door) w.doors.Add((o.id, h, side)); break;
                }
            }
        }
    }
}
