using System;
using System.Collections.Generic;
using UnityEngine;

namespace Together.Town
{
    /// <summary>
    /// The time a village lives in. The same people build all of the Shorefolk's villages, but each has gone on to a year of its own
    /// (TownPlan.Building.era), and its houses are kept the way people kept them then: what the walls are painted with and the roofs laid
    /// with, what the windows and doors are, what lights the step, what stands on the roof. No room moves for it: the walls stand where they stood.
    /// </summary>
    public partial class ShoreHouse
    {
        public enum Age : byte { Old, Fifties, Seventies, Nineties, Now }
        public static Age AgeOf(int year) => year < 1940 ? Age.Old : year < 1965 ? Age.Fifties : year < 1985 ? Age.Seventies : year < 2010 ? Age.Nineties : Age.Now;
        Age age;
        /// <summary>It stands as it was built: everything in the oldest village, and in the others whatever kept its thatch. An inn, a market hall and a mill are looked after, never rebuilt.</summary>
        bool Old => age == Age.Old || Thatched || b.kind is "inn" or "hall" or "windmill";
        int Era => (int)age;
        /// <summary>Something smooth that came out of a factory (plastic, enamel, lacquer, powder-coated metal): how much it shines, 0 to 1.</summary>
        static Stuff Sm(string hex, float shine = 0.35f) => new Stuff(Stuff.Hex(hex), Stuff.Smooth, (byte)(shine * 255));
        /// <summary>Glass one can't see through, with the light of the rooms behind it.</summary>
        Stuff Frost(string hex, float shine = 0.6f) => new Stuff(Stuff.Hex(hex), Stuff.Frost, (byte)(shine * 255), HomeLights.Id(b, false));

        // ------------------------------------------------------------------ paint, tiles, frames

        // (nothing here may ask for a paint that ShoreHouse.cs names: which file's come first is nobody's promise)
        static readonly Stuff[][] WallsBy =
        {
            null,
            // painted boards in the colors of ice cream, and red brick
            new[] { S("F7F3E8", Stuff.Siding), S("CFE3D5", Stuff.Siding), S("F3E1AE", Stuff.Siding), S("F0CFC8", Stuff.Siding), S("B97F6C", Stuff.Brick, 175), S("B0B3B8", Stuff.Flint), S("C6BFB6", Stuff.Rubble), S("C2D6E4", Stuff.Siding) },
            // rough render in cream, ochre and sand, brown brick, stained planks
            new[] { S("EFE5CF", Stuff.Render), S("E2C28B", Stuff.Render), S("F3ECDC", Stuff.Render), S("D7A67C", Stuff.Render), S("9A6A55", Stuff.Brick, 120), S("B0B3B8", Stuff.Flint), S("C6BFB6", Stuff.Rubble), S("85593F", Stuff.Boards) },
            // new plaster: white, lemon, peach, mint
            new[] { S("F8F5EC", Stuff.Render), S("F6DE9F", Stuff.Render), S("F3C7A6", Stuff.Render), S("D9E6D8", Stuff.Render), S("C27E62", Stuff.Brick, 175), S("B0B3B8", Stuff.Flint), S("C6BFB6", Stuff.Rubble), S("DCCBAE", Stuff.Boards) },
            // white, pale grays, light brick, charred boards
            new[] { S("F5F4F0", Stuff.Render), S("DDDBD5", Stuff.Render), S("EEE8DB", Stuff.Render), S("C9CFCB", Stuff.Render), S("B3A496", Stuff.Brick, 160), S("B0B3B8", Stuff.Flint), S("C6BFB6", Stuff.Rubble), S("45413F", Stuff.Boards) },
        };
        static readonly string[][] DoorsBy =
        {
            null,
            new[] { "9CCFB8", "F08A78", "8CBFDC", "F2CE74", "B5323B", "F3EAD6", "4FA7A3", "F7F4EC" },
            new[] { "D9752F", "7F8545", "D8A036", "9A6238", "5F4030", "EFE3C8", "93A04F", "A8492B" },
            new[] { "F7F7F3", "1F5A44", "7A2230", "27406E", "F4F4F0", "B07B45", "2E6B4C", "F7F7F3" },
            new[] { "3B4247", "2F5F68", "D29B35", "B98A58", "8FA38D", "F2F1EC", "26292B", "B8664A" },
        };
        /// <summary>What its doors and gates are painted (which of eight).</summary>
        string Paint(int i) { var d = Old ? Doors : DoorsBy[Era]; return d[(i % d.Length + d.Length) % d.Length]; }
        static readonly Stuff[][] Covers =
        {
            null,
            new[] { S("8A9A83", Stuff.Flat), S("AF6E5E", Stuff.Flat), S("7A8894", Stuff.Flat), S("94A08F", Stuff.Flat) },
            new[] { S("74564A", Stuff.Pantile), S("965F4A", Stuff.Pantile), S("63504A", Stuff.Pantile) },
            new[] { S("C0705A", Stuff.Pantile), S("A9614D", Stuff.Pantile), S("86615A", Stuff.Pantile) },
            new[] { S("5C6369", Stuff.Flat), S("70787D", Stuff.Slate), S("4F555A", Stuff.Flat), S("5F676C", Stuff.Seam), S("646B70", Stuff.Slate) },
        };
        Stuff Cover(int i) { if (Old) return i % 2 == 0 ? TileRed : TileBrown; var c = Covers[Era]; return c[i % c.Length]; }
        /// <summary>One of the eight walls (Walls), as this village has them.</summary>
        Stuff WallAt(int i) => Old ? Walls[i % Walls.Length] : WallsBy[Era][i % WallKinds];
        Stuff Tile => Cover(Old ? 0 : b.seed >> 4 & 63); Stuff TileOld => Cover(Old ? 1 : b.seed >> 4 & 63);
        /// <summary>The wood about the outside: boards along a gable, the beam over a door, a porch's posts.</summary>
        Stuff Trim => Old ? Oak : age switch { Age.Fifties => S("F7F3E8", Stuff.Wood), Age.Seventies => S("5E3F2E", Stuff.Wood), Age.Nineties => Sm("F7F7F2"), _ => Sm("3B4146", 0.25f) };
        /// <summary>What its windows are framed with: one choice for the whole house.</summary>
        Stuff Framed { get { int d = (b.seed >> 2) % 20; return Old ? White : age switch { Age.Fifties => d < 16 ? S("F9F6EE", Stuff.Wood) : S(Paint(b.accent), Stuff.Wood), Age.Seventies => d < 13 ? S("7B5239", Stuff.Wood) : S("F2EDE2", Stuff.Wood), Age.Nineties => d < 17 ? Sm("F9F9F5", 0.45f) : Sm("7A4F33", 0.4f), _ => d < 13 ? Sm("3E454A", 0.28f) : d < 16 ? Sm("F4F3EF", 0.3f) : S("BC8F5E", Stuff.Wood) }; } }
        /// <summary>What its curtains are cut from.</summary>
        static readonly Color32[][] ClothsBy = { null, Stuff.Hexes("F4B8B0 BFE0D2 F6E6A8 BCD6EA F7F3E6 E9A2A2"), Stuff.Hexes("D98A3C B5651D 8A8F3C C9A227 7A4B32 E6C27A"), Stuff.Hexes("F3EFE4 C9D3E6 E9C9B8 DDE3C8 B9A3C9 F0E2B6"), Stuff.Hexes("E8E6E1 B9BEC0 8F989C D9CDBD F4F3EF 6F7A7E") };
        static readonly Stuff Chrome = S("D6DCDF", Stuff.Metal), Steel = S("AEB5B8", Stuff.Metal), Zinc = S("9AA3A8", Stuff.Metal), Coal = Sm("2B3033", 0.25f), PlinthGray = S("8F8C86", Stuff.Render), PlinthDark = S("5F6467", Stuff.Render), Smoked = S("4A4644", Stuff.Boards), Larch = S("B98F66", Stuff.Boards), Cedar = S("7E553D", Stuff.Boards), Vinyl = S("EFEBDD", Stuff.Siding);
        /// <summary>What an upper floor is clad with where the lower one is of something else.</summary>
        Stuff Clad => Old ? Wall : age switch { Age.Seventies => Cedar, Age.Nineties => Vinyl, Age.Now => (b.seed & 1) == 0 ? Smoked : Larch, _ => Wall };
        /// <summary>The walls of an upper floor (lower: the floor under it is of something else).</summary>
        Stuff Above(bool lower) => Old || !lower || (b.seed >> 3 & 3) == 0 ? Wall : Clad;
        /// <summary>The foot of the walls: flints and stones once, painted smooth later.</summary>
        Stuff FootOf(in Stuff s) => Old || age < Age.Seventies || s.skin != Stuff.Flint || b.wall % WallKinds == 5 ? s : age == Age.Now ? PlinthDark : age == Age.Nineties ? PlinthGray : S("7A5A4A", Stuff.Brick, 120);
        /// <summary>A low wall under plaster: flint once, brick or plain render later.</summary>
        Stuff LowOf(in Stuff s) => Old || age < Age.Seventies || s.skin == Stuff.Brick ? s : age == Age.Seventies ? S("9A6A55", Stuff.Brick, 120) : age == Age.Nineties ? S("C27E62", Stuff.Brick, 175) : S("F5F4F0", Stuff.Render);

        // ------------------------------------------------------------------ which way things look

        /// <summary>A way on the land (east, north), in the building's own space.</summary>
        Vector3 Way(float east, float north) { float fx = -b.Out.x, fz = -b.Out.y; return new Vector3(east * fz - north * fx, 0, east * fx + north * fz); }
        /// <summary>A way in the building's own space, in the frame of the moment.</summary>
        Vector3 InFrame(Vector3 v) { var h = m.Here; return new Vector3(Vector3.Dot(v, h.r), Vector3.Dot(v, h.u), Vector3.Dot(v, h.n)); }
        /// <summary>Room on a wall for something w wide, between two heights: a place along it clear of every opening, as near to `want` as there is one.</summary>
        float? Spare(int side, float w, float y0, float y1, float want, float half = -1)
        {
            if (half < 0) half = side % 2 == 0 ? hx : hy; float? best = null; for (float x = -half + w / 2 + 0.16f; x <= half - w / 2 - 0.16f; x += 0.05f)
            {
                bool ok = true; foreach (var o in openings) if (o.side == side && x + w / 2 > o.h.x0 - 0.14f && x - w / 2 < o.h.x1 + 0.14f && y1 > o.h.y0 - 0.14f && y0 < o.h.y1 + 0.2f) { ok = false; break; }
                if (ok && (best == null || Mathf.Abs(x - want) < Mathf.Abs(best.Value - want))) best = x;
            }
            return best;
        }

        // ------------------------------------------------------------------ windows

        /// <summary>A window as it was made in the house's time.</summary>
        void Glaze(ref Look k, Hole h)
        {
            var f = Framed; k.frame = f; k.sash = f; k.down = 0; switch (age)
            {
                // two leaves, each with one bar across; a painted board round it
                case Age.Fifties: k.casement = h.W > 0.72f; k.cols = k.casement ? 2 : 1; k.up = h.H > 0.75f ? 2 : 1; k.sill = White; k.head = White; k.top = 3; break;
                // as much glass as there is wall: one big pane, and a narrow light beside it that opens
                case Age.Seventies: k.casement = false; k.cols = 1; k.up = 1; k.vent = h.W > 0.78f ? 1 : h.H > 0.95f ? 2 : 3; k.sill = S("5E3F2E", Stuff.Wood); k.top = 5; break;
                // white plastic: two leaves, or one with a light over it
                case Age.Nineties: k.casement = h.W > 0.86f && (b.seed & 4) == 0; k.cols = k.casement ? 2 : 1; k.up = 1; k.vent = k.casement ? 0 : h.H > 0.85f ? 2 : 3; k.sill = Sm("F9F9F5", 0.45f); k.top = Plastered && (b.seed & 32) != 0 ? 3 : 5; k.head = Sm("FBFAF5", 0.12f); break;
                // thin dark metal and clear glass
                default: k.casement = false; k.cols = 1; k.up = 1; k.vent = h.W > 1.25f ? 1 : 3; k.slim = true; k.sill = Sm("4A5156", 0.3f); k.top = 5; break;
            }
        }
        /// <summary>How much wall there is beside a window for a shutter: to the end of the wall, to a door, or half the way to the next window, which has one as well (e: -1 its left, 1 its right).</summary>
        float Beside(Hole h, int e, float off)
        {
            float half = facing % 2 == 0 ? hx : hy, free = e < 0 ? h.x0 + half : half - h.x1; foreach (var o in openings) { if (o.side != facing || o.h.y1 < h.y0 + 0.05f || o.h.y0 > h.y1 - 0.05f || Mathf.Abs(o.h.Cx - h.Cx) < 0.01f) continue; float g = e < 0 ? h.x0 - o.h.x1 : o.h.x0 - h.x1; if (g > -0.01f) free = Mathf.Min(free, o.door ? g - 0.20f : g / 2); } return free - off - 0.02f;
        }
        /// <summary>A pair of shutters folded back, each half as wide as the window; where the wall beside it is too short for that, each is folded over once more. off: how far from the opening they hang.</summary>
        void Shutters(Hole h, Stuff s, float off)
        {
            float w = h.W / 2 + 0.02f, free = Mathf.Min(Beside(h, -1, off), Beside(h, 1, off)); bool fold = free < w; if (fold) w /= 2; if (free < w) return;
            if (!Old) s = age == Age.Fifties ? S(Paint(b.accent % 8 is 5 or 7 ? 2 : b.accent), Stuff.Wood) : Sm(new[] { "2F5E4E", "6E2B35", "35507A" }[(b.seed >> 4) % 3], 0.3f);
            void One(float a, bool right) { if (Old) Leaf(a, a + w, h.y0 - 0.02f, h.y1 + 0.02f, s, right); else Louvre(a, a + w, h.y0 - 0.02f, h.y1 + 0.02f, s); }
            for (int e = -1; e <= 1; e += 2)
            {
                float a = e < 0 ? h.x0 - w - off : h.x1 + off; if (!fold) { One(a, e > 0); continue; }
                m.Box(a + 0.003f, a + w - 0.003f, h.y0 - 0.016f, h.y1 + 0.016f, 0.008f, 0.040f, s, det == 3 ? 0.004f : 0); var was = m.Here; m.Onto(Out * 0.034f, Rt, Upw); One(a, e > 0); m.Here = was;
            }
        }
        /// <summary>A shutter with slats, in a frame of its own.</summary>
        void Louvre(float x0, float x1, float y0, float y1, in Stuff s)
        {
            float n = det < 2 ? 0 : 0.004f; m.Box(x0 + n, x1 - n, y0 + n, y1 - n, 0.008f, 0.020f, s.Dark(0.72f), 0); if (det < 2) return; const float f = 0.045f; m.Box(x0, x0 + f, y0, y1, 0.012f, 0.044f, s, 0.004f); m.Box(x1 - f, x1, y0, y1, 0.012f, 0.044f, s, 0.004f); float mid = Mathf.Lerp(y0, y1, 0.52f);
            foreach (float y in new[] { y0, mid - f / 2, y1 - f }) m.Box(x0 + f, x1 - f, y, y + f, 0.012f, 0.044f, s, 0.004f); if (det < 3) return;
            foreach (var (a, c) in new[] { (y0 + f, mid - f / 2), (mid + f / 2, y1 - f) }) { int k = Mathf.Max(3, Mathf.RoundToInt((c - a) / 0.052f)); for (int i = 0; i < k; i++) { float p = Mathf.Lerp(a, c, i / (float)k), q = Mathf.Lerp(a, c, (i + 1f) / k); m.Quad(new Vector3(x0 + f, p, 0.038f), new Vector3(x0 + f, q, 0.021f), new Vector3(x1 - f, q, 0.021f), new Vector3(x1 - f, p, 0.038f), new Vector3(0, 0.4f, 0.9f), s); } }
        }

        // ------------------------------------------------------------------ doors

        public enum Kind : byte { Front, Back, Room, Shop }
        /// <summary>One face of a door's leaf as it was made in the house's time: x from a to c, standing at z; to: which side its handle is on (1 right, -1 left).</summary>
        void LeafFace(float a, float c, float y0, float y1, float z, in Stuff paint, Kind kind, int to, bool outside, bool real)
        {
            float w = c - a, H = y1 - y0, cx = (a + c) / 2, hxx = to > 0 ? c - 0.075f : a + 0.075f, hy = y0 + 1.02f; bool wasLeaf = m.leaf; m.leaf = m.edges && outside; m.leafX = hxx; m.leafY = y0; var face = paint; void Slab_(in Stuff s) => m.Box(a, c, y0, y1, 0 + z, 0.018f + z, s, det == 3 ? 0.003f : 0); float f = z + 0.018f;
            // (glass: clear where the door is really there and something is behind it, else as it looks from the street)
            void Pane(float x0, float x1, float p, float q) { if (real) Clear(new Hole(x0, x1, p, q), f - 0.012f, 1, 1); else { byte id = HomeLights.Id(b, false); m.Quad(new Vector3(x0, p, f + 0.0025f), new Vector3(x0, q, f + 0.0025f), new Vector3(x1, q, f + 0.0025f), new Vector3(x1, p, f + 0.0025f), Out, Out, Out, Out, new Vector2(0.02f, 0.02f), new Vector2(0.02f, 0.98f), new Vector2(0.98f, 0.98f), new Vector2(0.98f, 0.02f), new Stuff(new Color32(240, 240, 238, 255), Stuff.Glass, 1 | 1 << 3, id)); } }
            void Milk(float x0, float x1, float p, float q, in Stuff s) => m.Quad(new Vector3(x0, p, f + 0.0025f), new Vector3(x0, q, f + 0.0025f), new Vector3(x1, q, f + 0.0025f), new Vector3(x1, p, f + 0.0025f), Out, s);
            void Bead(float x0, float x1, float p, float q, float wide, float high, in Stuff s) { if (det > 1) m.Run(new Hole(x0, x1, p, q).Edge(2, 0, f, true), Out, Mason.Cut(wide, 0, wide * 0.85f, high, wide * 0.15f, high, 0, 0), s, false, true); }
            void Panel(float x0, float x1, float p, float q, in Stuff s) { if (det > 1) m.Run(new Hole(x0, x1, p, q).Edge(2, -0.030f, f, true), Out, det == 3 ? Mason.Cut(0.030f, 0, 0.026f, 0.009f, 0.016f, 0.010f, 0.007f, 0.003f, 0, 0.0008f) : Mason.Cut(0.030f, 0, 0.018f, 0.010f, 0, 0.0008f), s, false, true); if (det == 3) m.Box(x0 + 0.055f, x1 - 0.055f, p + 0.055f, q - 0.055f, f, f + 0.006f, s, 0.012f); }
            void Lever(in Stuff metal, bool plate) { if (det < 3) return; if (plate) m.Box(hxx - 0.020f, hxx + 0.020f, hy - 0.13f, hy + 0.05f, f, f + 0.006f, metal, 0.002f); else { var was = m.Here; m.Onto(new Vector3(hxx, hy, f), Rt, Out); m.Turned(Vector3.zero, Mason.Cut(0.026f, 0, 0.025f, 0.007f, 0, 0.008f), 12, metal); m.Here = was; } m.Bar(new[] { new Vector3(hxx, hy, f), new Vector3(hxx, hy, f + 0.045f), new Vector3(hxx - to * 0.018f, hy, f + 0.052f), new Vector3(hxx - to * 0.115f, hy - 0.002f, f + 0.050f) }, 0.0085f, 8, metal, true); }
            void Knob(in Stuff metal, float r, float plate) { if (det < 3) return; var was = m.Here; m.Onto(new Vector3(hxx, hy, f), Rt, Out); m.Turned(Vector3.zero, Mason.Cut(plate, 0, plate * 0.94f, 0.006f, 0.011f, 0.010f, 0.010f, 0.026f, r * 0.8f, 0.034f, r, 0.046f, r * 0.72f, 0.060f, 0, 0.064f), 14, metal); m.Here = was; }
            /* frame of a glazed door: stiles, rails, and what fills it (the rails have ends of their own: the stiles' edges are eased, and one would look in between) */
            void Glazed_(in Stuff s, float stile, float foot, float head, bool milk, in Stuff glass, int bars = 0)
            {
                m.Box(a, a + stile, y0, y1, z, f, s, 0.003f, Mason.All); m.Box(c - stile, c, y0, y1, z, f, s, 0.003f, Mason.All); m.Box(a + stile, c - stile, y0, y0 + foot, z, f, s, 0.003f, Mason.All); m.Box(a + stile, c - stile, y1 - head, y1, z, f, s, 0.003f, Mason.All);
                float p = y0 + foot, q = y1 - head; if (milk) m.Quad(new Vector3(a + stile, p, f - 0.012f), new Vector3(a + stile, q, f - 0.012f), new Vector3(c - stile, q, f - 0.012f), new Vector3(c - stile, p, f - 0.012f), Out, glass); else Pane(a + stile, c - stile, p, q); for (int i = 1; i <= bars; i++) { float y = Mathf.Lerp(p, q, i / (bars + 1f)); m.Box(a + stile, c - stile, y - 0.016f, y + 0.016f, z, f, s, 0.003f, Mason.All); }
            }
            switch (age)
            {
                case Age.Old:      // (a shop's: the others are of planks) glass to the waist in one sheet, under it a panel, a kick plate and a handle of brass, a card that says one can come in
                {
                    var s = paint.As(Stuff.Wood); float mid = y0 + H * 0.41f; Glazed_(s, 0.105f, H * 0.41f, 0.12f, false, s); Panel(a + 0.135f, c - 0.135f, y0 + 0.27f, mid - 0.09f, s); if (det < 2) break; Bead(a + 0.105f, c - 0.105f, mid, y1 - 0.12f, 0.016f, 0.008f, s.Dark(0.86f));
                    if (outside) m.Box(a + 0.035f, c - 0.035f, y0 + 0.035f, y0 + 0.185f, f, f + 0.003f, Brass, 0.001f); if (det < 3) break; float px = to > 0 ? c - 0.0525f : a + 0.0525f; m.Box(px - 0.024f, px + 0.024f, y0 + 0.93f, y0 + 1.21f, f, f + 0.005f, Brass, 0.002f);
                    m.Bar(new[] { new Vector3(px, y0 + 1.19f, f + 0.004f), new Vector3(px, y0 + 1.165f, f + 0.040f), new Vector3(px, y0 + 1.07f, f + 0.050f), new Vector3(px, y0 + 0.975f, f + 0.040f), new Vector3(px, y0 + 0.95f, f + 0.004f) }, 0.0085f, 8, Brass, true);
                    if (outside && Letters.Of("abril") is Letters.Hand told)
                    {
                        // (it hangs behind the glass, from a hook on a thread; where the glass is only painted on, before it)
                        float zc = real ? z + 0.0005f : f + 0.0050f, yc = mid + (y1 - mid) * 0.52f; var red = new Stuff(Stuff.Hex("7A2320"), Stuff.Smooth); m.Box(cx - 0.135f, cx + 0.135f, yc - 0.062f, yc + 0.062f, zc, zc + 0.0035f, S("F4EAD2", Stuff.Smooth), 0, Mason.All | Mason.Bk); told.Set(m, "OPEN", cx, yc - 0.028f, told.Fit("OPEN", 0.082f, 0.21f, 0.05f), zc + 0.0041f, zc + 0.0041f, red, red, 0.05f);
                        foreach (int e in new[] { -1, 1 }) m.Bar(new Vector3(cx + e * 0.10f, yc + 0.060f, zc + 0.002f), new Vector3(cx, yc + 0.150f, zc + 0.002f), 0.0014f, 4, Dark, false); m.Ball(new Vector3(cx, yc + 0.152f, zc + 0.002f), 0.005f, Brass, 6, 4);
                    }
                    break;
                }
                case Age.Fifties:
                    if (kind == Kind.Front)
                    {
                        face = new Stuff(paint.c, Stuff.Smooth, 95); Slab_(face); var milk = Frost("E6F1EE"); for (int i = 0; i < 3; i++) { float x = cx + to * (0.20f - i * 0.20f), y = y0 + H * 0.80f - i * 0.235f; Milk(x - 0.082f, x + 0.082f, y - 0.082f, y + 0.082f, milk); Bead(x - 0.082f, x + 0.082f, y - 0.082f, y + 0.082f, 0.020f, 0.010f, Chrome); }
                        if (det > 1) { m.Box(a + 0.03f, c - 0.03f, y0 + 0.03f, y0 + 0.19f, f, f + 0.003f, Chrome, 0.001f); if (outside) m.Box(cx - 0.13f, cx + 0.13f, y0 + 0.72f, y0 + 0.785f, f, f + 0.007f, Chrome, 0.003f); } Knob(Chrome, 0.028f, 0.072f);
                    }
                    else if (kind == Kind.Room) { Slab_(face); Panel(a + 0.13f, c - 0.13f, y0 + 0.16f, y0 + 1.22f, face); Panel(a + 0.13f, c - 0.13f, y0 + 1.36f, y1 - 0.14f, face); Knob(S("5B3524", Stuff.Metal), 0.026f, 0.030f); }
                    else if (kind == Kind.Shop) { Glazed_(Chrome, 0.085f, 0.20f, 0.10f, false, face); Push(a, c, y0 + 1.04f, f, Chrome); }
                    else { var s = S("F9F6EE", Stuff.Wood); Glazed_(s, 0.11f, H * 0.46f, 0.12f, false, s, 1); Panel(a + 0.13f, c - 0.13f, y0 + 0.13f, y0 + H * 0.46f - 0.10f, s); Knob(S("5B3524", Stuff.Metal), 0.026f, 0.030f); }
                    break;
                case Age.Seventies:
                    if (kind == Kind.Front)
                    {
                        Slab_(face); float g0 = to > 0 ? c - 0.46f : a + 0.20f, g1 = g0 + 0.26f, p = y0 + 0.17f, q = y1 - 0.15f; var amber = Frost((b.seed & 8) == 0 ? "E3A23E" : "D9C27A", 0.8f); for (int i = 0; i < 5; i++) { float u = Mathf.Lerp(p, q, i / 5f) + 0.012f, v = Mathf.Lerp(p, q, (i + 1f) / 5f) - 0.012f; Milk(g0, g1, u, v, amber); Bead(g0, g1, u, v, 0.022f, 0.012f, face.Dark(0.86f)); if (det == 3) { float r = Mathf.Min(g1 - g0, v - u) * 0.34f; Ring(new Vector3((g0 + g1) / 2, (u + v) / 2, f + 0.003f), r, 0.006f, amber.Dark(0.82f), 16); Ring(new Vector3((g0 + g1) / 2, (u + v) / 2, f + 0.003f), r * 0.5f, 0.006f, amber.Dark(0.82f), 12); } }
                        if (det == 3) { for (float x = a + 0.09f; x < c - 0.05f; x += 0.105f) if (x < g0 - 0.03f || x > g1 + 0.03f) m.Box(x - 0.003f, x + 0.003f, y0 + 0.02f, y1 - 0.02f, f, f + 0.0025f, face.Dark(0.55f), 0, 0); float px = to > 0 ? c - 0.10f : a + 0.10f; foreach (float y in new[] { 0.80f, 1.24f }) m.Bar(new Vector3(px, y0 + y, f), new Vector3(px, y0 + y, f + 0.05f), 0.009f, 6, Brass, false); m.Bar(new Vector3(px, y0 + 0.74f, f + 0.05f), new Vector3(px, y0 + 1.30f, f + 0.05f), 0.013f, 8, Brass, true); }
                    }
                    else if (kind == Kind.Room) { Slab_(face); Lever(Steel, true); }
                    else if (kind == Kind.Shop) { Glazed_(S("6B4530", Stuff.Wood), 0.10f, 0.24f, 0.11f, false, face); Push(a, c, y0 + 1.04f, f, Brass); }
                    else { var s = S("F2EDE2", Stuff.Wood); Glazed_(s, 0.11f, H * 0.42f, 0.12f, true, Frost("E8E2CC", 0.7f)); Lever(Steel, true); }
                    break;
                case Age.Nineties:
                    if (kind == Kind.Front)
                    {
                        face = new Stuff(paint.c, Stuff.Smooth, 110); Slab_(face); float r = Mathf.Min(0.33f, w * 0.33f), y = y1 - 0.13f - r * 0.92f; var fan = new Hole(cx - r, cx + r, y, y + r * 0.92f, r * 0.90f); var milk = Frost("EDF2F0", 0.75f); int seg = det == 3 ? 14 : 8; var rim = fan.Edge(seg, 0, f + 0.0025f, true);
                        for (int i = 1; i + 1 < rim.Count; i++) m.Tri(new Vector3(cx, y, f + 0.0025f), rim[i], rim[i + 1], Out, milk); if (det > 1) { m.Run(fan.Edge(seg, 0, f, true), Out, Mason.Cut(0.028f, 0, 0.022f, 0.012f, 0.006f, 0.012f, 0, 0), face, false, true); for (int i = 1; i < 5; i++) { float t = Mathf.PI * i / 5; m.Bar(new Vector3(cx, y, f + 0.004f) + new Vector3(Mathf.Cos(t), Mathf.Sin(t), 0) * 0.06f, new Vector3(cx + Mathf.Cos(t) * r, y + Mathf.Sin(t) * r * 0.92f, f + 0.004f), 0.006f, 4, det == 3 ? Brass : face); } }
                        float mid = y0 + 0.92f; foreach (int e in new[] { -1, 1 }) { float x0 = e < 0 ? a + 0.12f : cx + 0.05f, x1 = e < 0 ? cx - 0.05f : c - 0.12f; Panel(x0, x1, y0 + 0.17f, mid - 0.09f, face); Panel(x0, x1, mid + 0.09f, y - 0.10f, face); }
                        if (det == 3) { if (outside) m.Box(cx - 0.13f, cx + 0.13f, mid - 0.030f, mid + 0.030f, f, f + 0.008f, Brass, 0.003f); m.Ball(new Vector3(cx, y0 + 1.50f, f + 0.002f), 0.010f, Brass, 8, 4); } Lever(Brass, true);
                    }
                    else if (kind == Kind.Room) { Slab_(face); float x0 = a + 0.11f, x1 = cx - 0.045f, x2 = cx + 0.045f, x3 = c - 0.11f; foreach (var (p, q) in new[] { (0.16f, 0.80f), (0.94f, 1.58f), (1.69f, H - 0.12f) }) { Panel(x0, x1, y0 + p, y0 + q, face); Panel(x2, x3, y0 + p, y0 + q, face); } Lever(Brass, false); }
                    else if (kind == Kind.Shop) { Glazed_(ShopLeaf(Sm("F4F4F0", 0.45f)), 0.09f, 0.22f, 0.10f, false, face); Push(a, c, y0 + 1.04f, f, Steel); }
                    else { var s = Sm("F9F9F5", 0.45f); Glazed_(s, 0.115f, H * 0.45f, 0.12f, (b.seed & 16) == 0, Frost("E9EFEE", 0.75f)); Panel(a + 0.14f, c - 0.14f, y0 + 0.14f, y0 + H * 0.45f - 0.11f, s); Lever(Sm("F9F9F5", 0.45f), true); }
                    break;
                default:
                    if (kind == Kind.Front)
                    {
                        face = paint.skin == Stuff.Wood && paint.c.r > 150 && paint.c.b < 110 ? paint : new Stuff(paint.c, Stuff.Smooth, 60); Slab_(face); float gx = to > 0 ? c - 0.235f : a + 0.155f; Milk(gx, gx + 0.08f, y0 + 0.36f, y1 - 0.24f, Frost("E3EBEB", 0.85f)); Bead(gx, gx + 0.08f, y0 + 0.36f, y1 - 0.24f, 0.007f, 0.003f, Steel);
                        if (det == 3) { for (int i = 1; i < 5; i++) { float y = y0 + H * i / 5f, x0 = to > 0 ? a + 0.002f : gx + 0.10f, x1 = to > 0 ? gx - 0.02f : c - 0.002f; m.Box(x0, x1, y - 0.0035f, y + 0.0035f, f, f + 0.0025f, face.Dark(0.55f), 0, 0); } float px = to > 0 ? c - 0.075f : a + 0.075f; if (outside) { foreach (float y in new[] { 0.62f, 1.52f }) m.Bar(new Vector3(px, y0 + y, f), new Vector3(px, y0 + y, f + 0.055f), 0.008f, 6, Steel, false); m.Bar(new Vector3(px, y0 + 0.50f, f + 0.055f), new Vector3(px, y0 + 1.64f, f + 0.055f), 0.0135f, 10, Steel, true); m.Box(px - 0.022f, px + 0.022f, y0 + 1.70f, y0 + 1.80f, f, f + 0.010f, Coal, 0.004f); m.Box(px - 0.012f, px + 0.012f, y0 + 1.775f, y0 + 1.781f, f + 0.010f, f + 0.0125f, new Stuff(Stuff.Hex("8FE3FF"), Stuff.Lamp), 0, 0); } else Lever(Steel, false); }
                    }
                    else if (kind == Kind.Room) { Slab_(face); Lever(Coal, false); }
                    else if (kind == Kind.Shop) { Glazed_(ShopLeaf(Coal), 0.06f, 0.10f, 0.07f, false, face); Push(a, c, y0 + 1.04f, f, Steel, true, to); }
                    else { Glazed_(Framed, 0.075f, 0.10f, 0.08f, false, face); Lever(Steel, true); }
                    break;
            }
            m.leaf = wasLeaf;
        }
        /// <summary>A bar one pushes a shop's door open with: across it, or upright at its edge.</summary>
        void Push(float a, float c, float y, float z, in Stuff s, bool upright = false, int to = 1)
        {
            if (det < 3) return; if (upright) { float x = to > 0 ? c - 0.085f : a + 0.085f; foreach (float q in new[] { -0.36f, 0.36f }) m.Bar(new Vector3(x, y + q, z), new Vector3(x, y + q, z + 0.055f), 0.008f, 6, s, false); m.Bar(new Vector3(x, y - 0.46f, z + 0.055f), new Vector3(x, y + 0.46f, z + 0.055f), 0.014f, 10, s, true); return; }
            foreach (float x in new[] { a + 0.05f, c - 0.05f }) m.Bar(new Vector3(x, y, z), new Vector3(x, y, z + 0.045f), 0.010f, 6, s, false); m.Bar(new Vector3(a + 0.03f, y, z + 0.045f), new Vector3(c - 0.03f, y, z + 0.045f), 0.013f, 8, s, true);
        }
        static readonly string[] FlushNow = { "F4F3F0", "F4F3F0", "CBA77C" };
        /// <summary>What the doors between the rooms are painted.</summary>
        string RoomDoor(string was) => Old ? was : age switch { Age.Fifties => "F3EBD8", Age.Seventies => "A9744A", Age.Nineties => "F7F6F2", Age.Now => FlushNow[(b.seed >> 3) % 3], _ => was };
        /// <summary>A leaf's two faces, made in a frame that lies in the door's plane (LeafOf).</summary>
        void LeafNow(float a, float c, float y0, float y1, string hex, bool left, bool facade)
        {
            var kind = !facade ? Kind.Room : hex == "E2CBA4" ? Kind.Back : Shopped ? Kind.Shop : Kind.Front; bool wooden = kind == Kind.Room && (age == Age.Seventies || hex == "CBA77C") || kind == Kind.Front && (age == Age.Seventies || hex == "B98A58"); var p = wooden || age is Age.Fifties or Age.Old ? S(hex, Stuff.Wood) : Sm(hex, 0.22f);
            LeafFace(a, c, y0, y1, 0, p, kind, left ? 1 : -1, true, true); var was = Behind(0); LeafFace(-c, -a, y0, y1, 0, p, kind, left ? -1 : 1, false, true); m.Here = was;
            if (!facade) return; var iron = age == Age.Now ? Steel : age is Age.Nineties or Age.Old ? Brass : Chrome; foreach (float t in new[] { 0.10f, 0.50f, 0.90f }) { float y = Mathf.Lerp(y0, y1, t), x = left ? a : c; m.Bar(new Vector3(x, y - 0.045f, 0.020f), new Vector3(x, y + 0.045f, 0.020f), 0.0075f, 8, iron, true); }
        }
        /// <summary>One goes straight from the street into its shop.</summary>
        bool Shopped => b.shop && b.kind is "row" or "gable" or "bakehouse";
        /// <summary>A shut door's leaf, seen from the street (Fitter.Door asks).</summary>
        protected override bool Leafed(float x0, float x1, float y0, float y1, float z, in Stuff paint, bool knob)
        {
            if (Old && !(facing == 0 && Shopped && _front.c > _front.a)) return false; bool back = paint.c.r == Pale.c.r && paint.c.g == Pale.c.g && paint.c.b == Pale.c.b; LeafFace(x0, x1, y0, y1, z - 0.018f, paint, back ? Kind.Back : facing == 0 && Shopped ? Kind.Shop : Kind.Front, knob ? -1 : 1, true, false); return true;
        }
        /// <summary>What keeps the rain off a front door that has no porch, and its frame's head.</summary>
        void Canopy(Hole d)
        {
            if (det == 0 || d.rise > 0) return; float x0 = d.x0 - 0.26f, x1 = d.x1 + 0.26f, y = d.y1 + 0.16f; switch (age)
            {
                case Age.Fifties:      // an awning of painted aluminum: stripes, two cheeks, a scalloped edge
                {
                    var one = S("F9F6EE", Stuff.Metal); var two = new Stuff(Stuff.Hex(Paint(b.accent == 7 || b.accent == 5 ? 0 : b.accent)), Stuff.Metal); int n = det == 3 ? 9 : 5; const float drop = 0.30f, reach = 0.86f; y += 0.10f + drop; int k = det == 3 ? 5 : 2; Vector3 A(float x, float t) => new Vector3(x, y - drop * (t * 0.55f + t * t * 0.45f), reach * t);
                    for (int i = 0; i < n; i++) { float p = Mathf.Lerp(x0, x1, i / (float)n), q = Mathf.Lerp(x0, x1, (i + 1f) / n); var s = i % 2 == 0 ? one : two; for (int j = 0; j < k; j++) { float t0 = j / (float)k, t1 = (j + 1f) / k; m.Free(A(p, t0), A(p, t1), A(q, t1), A(q, t0), new Vector3(0, 1, 0.4f), s); m.Free(A(p, t0), A(p, t1), A(q, t1), A(q, t0), new Vector3(0, -1, -0.4f), s.Dark(0.86f), 0.8f); } Vector3 a = A(p, 1), c = A(q, 1), mid = (a + c) / 2 - Upw * 0.135f, u = Upw * 0.07f; foreach (int e in new[] { 1, -1 }) { m.Quad(a, a - u, c - u, c, new Vector3(0, 0, e), s, e > 0 ? 1 : 0.8f); m.Tri(a - u, mid, c - u, new Vector3(0, 0, e), s, e > 0 ? 1 : 0.8f); } }
                    foreach (float x in new[] { x0, x1 }) { for (int j = 0; j < k; j++) { float t0 = j / (float)k, t1 = (j + 1f) / k; Vector3 a = A(x, t0), c = A(x, t1); foreach (int e in new[] { -1, 1 }) m.Quad(a, c, new Vector3(x, y - drop - 0.06f, c.z), new Vector3(x, y - drop - 0.06f, a.z), new Vector3(e, 0, 0), one, 0.92f); } if (det == 3) m.Bar(new Vector3(x, y - drop - 0.62f, 0.01f), new Vector3(x, y - drop - 0.05f, reach * 0.86f), 0.009f, 5, one); }
                    break;
                }
                case Age.Seventies:      // a flat slab, a strip of copper along its edge, on two rods
                    y += 0.06f; m.Box(x0, x1, y, y + 0.13f, 0, 0.82f, S("F2EDE2", Stuff.Wood), 0.008f, Mason.All); m.Box(x0 - 0.02f, x1 + 0.02f, y + 0.02f, y + 0.17f, 0.80f, 0.845f, S("5E3F2E", Stuff.Wood), 0.006f, Mason.All | Mason.Bk); foreach (int e in new[] { -1, 1 }) { float x = e < 0 ? x0 - 0.02f : x1 - 0.02f; m.Box(x, x + 0.04f, y + 0.02f, y + 0.17f, 0, 0.80f, S("5E3F2E", Stuff.Wood), 0.004f, Mason.All); if (det > 1) m.Bar(new Vector3(x + 0.02f, y + 0.62f, 0.01f), new Vector3(x + 0.02f, y + 0.15f, 0.70f), 0.009f, 5, Iron); } break;
                case Age.Nineties:      // white, with a little pitched roof of tiles and two brackets
                {
                    var w = Sm("F9F9F5", 0.4f); y += 0.04f; float cx = (x0 + x1) / 2, up = 0.34f; m.Box(x0, x1, y, y + 0.09f, 0, 0.66f, w, 0.01f, Mason.All); foreach (int e in new[] { -1, 1 }) { float xe = e < 0 ? x0 - 0.06f : x1 + 0.06f; Vector3 a = new Vector3(xe, y + 0.07f, 0), c = new Vector3(xe, y + 0.07f, 0.72f), d1 = new Vector3(cx, y + 0.09f + up, 0.72f), f = new Vector3(cx, y + 0.09f + up, 0); m.Free(a, c, d1, f, new Vector3(e, 1, 0), TileOf); m.Free(a - Upw * 0.035f, c - Upw * 0.035f, d1 - Upw * 0.035f, f - Upw * 0.035f, new Vector3(-e, -1, 0), w, 0.8f); if (det > 1) Rib(0.022f, w, new Vector3(e < 0 ? x0 + 0.08f : x1 - 0.08f, y - 0.42f, 0.02f), new Vector3(e < 0 ? x0 + 0.08f : x1 - 0.08f, y - 0.24f, 0.10f), new Vector3(e < 0 ? x0 + 0.08f : x1 - 0.08f, y, 0.42f)); }
                    m.Tri(new Vector3(x0, y + 0.09f, 0.66f), new Vector3(cx, y + 0.07f + up, 0.66f), new Vector3(x1, y + 0.09f, 0.66f), Out, w); break;
                }
                default:      // a thin leaf of dark metal hung from two rods
                    y += 0.08f; m.Box(x0 - 0.06f, x1 + 0.06f, y, y + 0.045f, 0, 0.88f, Coal, 0.004f, Mason.All); if (det > 1) foreach (float x in new[] { x0 + 0.05f, x1 - 0.05f }) { m.Bar(new Vector3(x, y + 0.52f, 0.01f), new Vector3(x, y + 0.045f, 0.74f), 0.006f, 5, Steel); m.Box(x - 0.03f, x + 0.03f, y + 0.48f, y + 0.56f, 0, 0.012f, Steel, 0.003f); }
                    if (det == 3) m.Box(d.Cx - 0.30f, d.Cx + 0.30f, y - 0.006f, y, 0.30f, 0.34f, dark ? Steel : new Stuff(Stuff.Hex("FFF1D2"), Stuff.Lamp), 0, Mason.Dn); break;
            }
        }

        // ------------------------------------------------------------------ inside: what the rooms are papered and laid with

        static readonly string[][] LimeBy = { null,
            new[] { "beadboard@white_under_mint", "plaster@cream", "beadboard@white_under_butter", "plaster@blush", "beadboard@white_under_sky", "plaster@white" },
            new[] { "plaster@ochre", "wood_panel@honey", "plaster@cream", "plaster@terracotta", "wood_panel@walnut", "plaster@white" },
            new[] { "plaster@cream", "wash@peach", "plaster@white", "wash@butter", "plaster@sky", "wash@mint" },
            new[] { "plaster@white", "shiplap@white", "plaster@concrete", "plaster@cream", "plaster@white", "plaster@sage" } },
        FlaggedBy = { null, new[] { "checker@mint_and_white", "checker@black_and_white", "floor_tiles@seafoam", "checker@red_and_white", "checker@butter_and_white" }, new[] { "floor_tiles@terracotta", "hex@terracotta", "floor_tiles@sand", "terrazzo@cream" }, new[] { "floor_tiles@cream", "floor_tiles@white", "checker@blue_and_white", "floor_tiles@sand" }, new[] { "concrete@pale", "terrazzo@grey", "floor_tiles@slate", "concrete@warm" } },
        PlankedBy = { null, new[] { "boards@honey", "herringbone@honey", "boards@oak", "boards@redwood" }, new[] { "basket@oak", "herringbone@walnut", "basket@redwood", "carpet@butter" }, new[] { "boards@honey", "carpet@cream", "boards@oak", "carpet@grey" }, new[] { "herringbone@oak", "boards_wide@oak", "boards_wide@white-washed", "chevron@white-washed" } },
        PapersBy = { null,
            new[] { "rosebuds@pink_on_mint", "ditsy@pink_on_cream", "dots@white_on_mint", "trellis@pink_on_white", "rosebuds@pink_on_sky", "gingham@yellow", "cherries@on_cream", "wainscot@white_under_blush", "daisies@on_sky" },
            new[] { "quatrefoil@gold_on_cream", "vines@green_on_cream", "scallops@cream_and_gold", "daisies@on_butter", "wood_panel@oak", "fans@gold_on_cream", "daisies@on_sage", "plaster@ochre" },
            new[] { "regency@duck_egg", "pinstripe@blue_on_white", "vines@sage_on_white", "wash@lilac", "rosebuds@peach_on_butter", "clouds@blue_sky", "ditsy@blue_on_white", "wash@sky", "stars@white_on_sky" },
            new[] { "plaster@sage", "wood_panel@white-washed", "plaster@blush", "plaster@white", "plaster@sky", "paint@navy", "plaster@lilac", "shiplap@charcoal" } },
        UpperBy = { null, new[] { "boards@honey", "boards@oak", "boards@white-washed", "carpet@mint" }, new[] { "carpet@butter", "carpet@sage", "basket@honey", "carpet@cream" }, new[] { "carpet@cream", "boards@honey", "carpet@sky", "carpet@grey" }, new[] { "boards_wide@oak", "carpet@grey", "boards_wide@white-washed", "herringbone@white-washed" } },
        SplashBy = { null, new[] { "square_tile@blush", "tile_half@mint_under_white", "square_tile@mint", "tile_half@pink_under_white", "square_tile@butter", "tile_half@black_under_white" }, new[] { "square_tile@butter", "subway@sage", "square_tile@teal", "subway@butter", "square_tile@rose" }, new[] { "tile_half@white_under_sky", "square_tile@white", "tile_half@white_under_mint", "square_tile@sky", "tile_half@blue_under_white" }, new[] { "subway@white,_dark_grout", "mosaic@pearl", "square_tile@white", "subway@sage", "mosaic@sea" } },
        WetBy = { null, new[] { "hex@white_and_pink", "checker@black_and_white", "penny@white", "checker@pink_and_white", "hex@white_and_black", "penny@mint" }, new[] { "floor_tiles@terracotta", "penny@butter", "floor_tiles@sand", "hex@sage" }, new[] { "floor_tiles@white", "checker@blue_and_white", "floor_tiles@seafoam", "floor_tiles@sky", "hex@white_and_mint" }, new[] { "hex@white_and_grey", "terrazzo@grey", "floor_tiles@slate", "concrete@pale" } },
        SellingBy = { null, new[] { "tile_half@mint_under_white", "beadboard@white_under_butter", "plaster@cream", "tile_half@pink_under_white" }, new[] { "wood_panel@honey", "plaster@ochre", "plaster@cream", "wood_panel@oak" }, new[] { "plaster@white", "plaster@cream", "two_tone@cream_over_sage", "plaster@sky" }, new[] { "plaster@white", "shiplap@white", "plaster@concrete", "wood_panel@white-washed" } };
        // (people paper their rooms in the fashion of the day under a thatched roof as well)
        string[] Of_(string[] was, string[][] by) => age == Age.Old ? was : by[Era];
        string[] Lime => Of_(LimeWas, LimeBy); string[] Flagged => Of_(FlaggedWas, FlaggedBy); string[] Planked => Of_(PlankedWas, PlankedBy); string[] Papers => Of_(PapersWas, PapersBy); string[] Upper => Of_(UpperWas, UpperBy); string[] Splash => Of_(SplashWas, SplashBy); string[] Wet => Of_(WetWas, WetBy); string[] Selling => Of_(SellingWas, SellingBy);

        // ------------------------------------------------------------------ the light beside a door

        void LampNow(float x, float y)
        {
            Side(0); if (det < 2) return; foreach (var o in openings) if (o.door && o.side == 0 && Mathf.Abs(o.h.Cx - x) < 1.15f) { x = o.h.Cx + Mathf.Sign(x - o.h.Cx) * (o.h.W / 2 + 0.27f); break; } var glow = dark ? S("8A867C", Stuff.Metal) : new Stuff(Stuff.Hex("FFE9BE"), Stuff.Lamp); Vector3 at; switch (age)
            {
                case Age.Fifties: { var shade = new Stuff(Stuff.Hex(Paint(b.accent)), Stuff.Smooth, 110); at = new Vector3(x, y + 0.02f, 0.30f); m.Bar(new[] { new Vector3(x, y + 0.02f, 0), new Vector3(x, y + 0.12f, 0.05f), new Vector3(x, y + 0.20f, 0.15f), new Vector3(x, y + 0.19f, 0.26f), new Vector3(x, y + 0.12f, 0.30f) }, 0.010f, det == 3 ? 7 : 4, Chrome); m.Turned(at, Mason.Cut(0.145f, 0, 0.128f, 0.035f, 0.062f, 0.075f, 0.030f, 0.115f, 0, 0.118f), det == 3 ? 18 : 9, shade); m.Turned(at + Upw * 0.002f, Mason.Cut(0.030f, 0.10f, 0.060f, 0.072f, 0.124f, 0.032f, 0.141f, 0), det == 3 ? 18 : 9, White.As(Stuff.Metal)); m.Ball(at + Upw * 0.022f, 0.036f, glow, 10, 6); m.Box(x - 0.045f, x + 0.045f, y - 0.03f, y + 0.07f, 0, 0.012f, Chrome, 0.004f); break; }
                case Age.Seventies: at = new Vector3(x, y, 0.15f); m.Ball(at, 0.105f, glow, det == 3 ? 16 : 9, det == 3 ? 10 : 6); m.Bar(new[] { new Vector3(x, y - 0.12f, 0), new Vector3(x, y - 0.13f, 0.10f), new Vector3(x, y - 0.10f, 0.15f) }, 0.014f, 6, S("3A2A20", Stuff.Metal)); m.Turned(new Vector3(x, y - 0.112f, 0.15f), Mason.Cut(0, 0, 0.055f, 0.002f, 0.050f, 0.030f, 0, 0.034f), 12, S("3A2A20", Stuff.Metal)); m.Box(x - 0.045f, x + 0.045f, y - 0.19f, y - 0.05f, 0, 0.014f, S("3A2A20", Stuff.Metal), 0.004f); break;
                case Age.Nineties: Lantern(new Vector3(x, y - 0.26f, 0.22f), 0.78f, true, 0.22f); return;
                default: at = new Vector3(x, y - 0.12f, 0.085f); m.Turned(at, Mason.Cut(0.036f, 0.004f, 0.045f, 0, 0.045f, 0.20f, 0.036f, 0.196f), det == 3 ? 16 : 8, Coal); foreach (float q in new[] { 0.004f, 0.196f }) m.Turned(at + Upw * q, Mason.Cut(0.036f, 0, 0, q < 0.1f ? 0.0005f : 0.0005f), 12, glow); m.Turned(at + Upw * 0.0038f, Mason.Cut(0, 0, 0.036f, 0), 12, glow); m.Box(x - 0.025f, x + 0.025f, y - 0.08f, y + 0.04f, 0, 0.05f, Coal, 0.004f); break;
            }
            spots.Add(new Spot { what = Spot.Is.Light, at = m.At(at), c = glow.c, n = 1, yaw = Facing }); if (!dark) m.Halo(at, 0.85f, glow.c);
        }

        /// <summary>The light that hangs under a porch, from the place it is screwed to.</summary>
        void Hung(Vector3 p)
        {
            if (age == Age.Nineties) { Lantern(p - Upw * 0.24f, 0.62f, false); return; } var glow = dark ? S("8A867C", Stuff.Metal) : new Stuff(Stuff.Hex("FFE9BE"), Stuff.Lamp); Vector3 at; int n = det == 3 ? 16 : 9;
            if (age == Age.Now) { at = p - Upw * 0.035f; m.Turned(at, Mason.Cut(0.058f, 0.004f, 0.066f, 0, 0.066f, 0.036f), n, Coal); m.Turned(at, Mason.Cut(0, 0.003f, 0.058f, 0.0035f), n, glow); }
            else { var iron = age == Age.Fifties ? Chrome : S("3A2A20", Stuff.Metal); at = p - Upw * 0.155f; m.Turned(p - Upw * 0.02f, Mason.Cut(0.050f, 0, 0.055f, 0.012f, 0.055f, 0.021f), n, iron); m.Bar(p - Upw * 0.01f, at + Upw * 0.10f, 0.007f, 6, iron); m.Turned(at + Upw * 0.082f, Mason.Cut(0.062f, 0, 0.055f, 0.022f, 0.012f, 0.036f), n, iron); m.Ball(at, 0.105f, glow, n, 10); }
            spots.Add(new Spot { what = Spot.Is.Light, at = m.At(at), c = glow.c, n = 1, yaw = Facing }); if (!dark) m.Halo(at, 0.85f, glow.c);
        }

        // ------------------------------------------------------------------ what stands by a wall

        /// <summary>What stands before the house already: from where to where along it. And: the next window has bricks set round it.</summary>
        readonly List<(float a, float c)> _put = new List<(float, float)>(); bool _jambed;
        /// <summary>Where a barrel stood: a tin can with its lid, a can on wheels, or two that sort what is thrown away.</summary>
        void CanAt(float x, float y, float z, float s)
        {
            Home(); if (det == 0) return; int n = det == 3 ? 18 : 8, end = Mathf.Abs(x) > hx ? (int)Mathf.Sign(x) : 0; float wide = age == Age.Now ? 0.98f : 0.50f; if (end == 0)
            {
                float? best = null; for (float t = -hx + wide / 2 + 0.12f; t <= hx - wide / 2 - 0.12f; t += 0.05f)
                {
                    bool ok = true; foreach (var o in openings) if (o.side == 0 && o.h.y0 < 1.05f && t + wide / 2 > o.h.x0 - 0.14f && t - wide / 2 < o.h.x1 + 0.14f) { ok = false; break; } foreach (var (a, c) in _put) if (t + wide / 2 > a - 0.05f && t - wide / 2 < c + 0.05f) { ok = false; break; } if (ok && (best == null || Mathf.Abs(t - x) < Mathf.Abs(best.Value - x))) best = t;
                }
                // (no room there: round the corner, if nobody's wall is against it)
                if (best is float at) x = at; else { int e = x < 0 ? -1 : 1; if (!Free(e < 0 ? 1 : 3, 1.2f)) e = -e; if (!Free(e < 0 ? 1 : 3, 1.2f)) return; end = e; y = -hy + 0.6f; }
            }
            if (end != 0) { x = end * (hx + 0.36f); y = Mathf.Max(y, -hy + wide / 2 + 0.14f); }
            if (age < Age.Nineties)
            {
                var tin = Zinc; float r = 0.235f * s, h = 0.62f * s; m.Turned(P(x, y, z), Mason.Cut(r * 0.86f, 0, r, h), n, tin); if (det == 3) foreach (float q in new[] { 0.18f, 0.40f }) m.Turned(P(x, y, z + q * s), Mason.Cut(r * 0.945f, 0, r * 0.985f, 0.010f, r * 0.965f, 0.022f), n, tin); m.Turned(P(x, y, z + h), Mason.Cut(r * 1.05f, -0.03f * s, r * 1.07f, 0.012f, r * 0.75f, 0.055f * s, 0, 0.075f * s), n, tin); if (det == 3) { m.Bar(new[] { P(x - 0.055f, y, z + h + 0.065f * s), P(x - 0.05f, y, z + h + 0.105f * s), P(x + 0.05f, y, z + h + 0.105f * s), P(x + 0.055f, y, z + h + 0.065f * s) }, 0.007f, 6, Steel, true); foreach (int e in new[] { -1, 1 }) m.Bar(new[] { P(x + e * r, y - 0.06f, z + h * 0.74f), P(x + e * (r + 0.045f), y - 0.05f, z + h * 0.68f), P(x + e * (r + 0.045f), y + 0.05f, z + h * 0.68f), P(x + e * r, y + 0.06f, z + h * 0.74f) }, 0.006f, 6, Steel, true); }
                Solid(x - r, x + r, z, z + h, -y - r, -y + r); return;
            }
            var lids = age == Age.Nineties ? new[] { "3E5B43" } : new[] { "4E7FA6", "E2B93B" }; for (int i = 0; i < lids.Length; i++) { float o = (i - (lids.Length - 1) / 2f) * 0.50f; Bin(end == 0 ? x + o : x, end == 0 ? y : y + o, z, age == Age.Nineties ? Sm("3F6247", 0.25f) : Sm("565C60", 0.2f), Sm(lids[i], 0.25f), end); }
        }
        /// <summary>A bin on two wheels, its lid shut, its back to the wall.</summary>
        void Bin(float x, float y, float z, in Stuff body, in Stuff lid, int end = 0)
        {
            Home(); const float w = 0.23f, d = 0.26f, h = 0.92f; var was = m.Here; m.Onto(P(x, y, z), end == 0 ? Rt : Mason.Cross(Upw, new Vector3(end, 0, 0)), Upw); Vector3 B(float sx, float sz, float t) => new Vector3(sx * w * Mathf.Lerp(0.82f, 1f, t), 0.05f + (h - 0.05f) * t, sz * d * Mathf.Lerp(0.80f, 1f, t)); var c = new[] { (-1f, 1f), (1f, 1f), (1f, -1f), (-1f, -1f) };
            for (int i = 0; i < 4; i++) { var p = c[i]; var q = c[(i + 1) % 4]; m.Free(B(p.Item1, p.Item2, 0), B(p.Item1, p.Item2, 1), B(q.Item1, q.Item2, 1), B(q.Item1, q.Item2, 0), new Vector3(p.Item1 + q.Item1, 0, p.Item2 + q.Item2), body); } m.Box(-w - 0.015f, w + 0.015f, h, h + 0.05f, -d - 0.015f, d + 0.03f, lid, 0.02f, Mason.All | Mason.Bk); if (det == 3) { m.Bar(new Vector3(-w * 0.8f, h - 0.02f, -d - 0.05f), new Vector3(w * 0.8f, h - 0.02f, -d - 0.05f), 0.014f, 6, body, true); foreach (int e in new[] { -1, 1 }) { var here = m.Here; m.Onto(new Vector3(e * (w - 0.02f), 0.09f, -d + 0.02f), Upw, new Vector3(e, 0, 0)); m.Turned(Vector3.zero, Mason.Cut(0.09f, -0.02f, 0.09f, 0.03f, 0.03f, 0.034f, 0, 0.034f), 14, Coal); m.Here = here; } }
            m.Here = was; float sx = end == 0 ? w : d, sy = end == 0 ? d : w; Solid(x - sx, x + sx, z, z + h, -y - sy, -y + sy);
        }
        /// <summary>A bench's wood, painted as benches were.</summary>
        Stuff Seat(in Stuff s) => age switch { Age.Fifties => S(b.accent % 2 == 0 ? "F7F3E8" : "9CCFB8", Stuff.Wood), Age.Seventies => S("C9793E", Stuff.Wood), Age.Nineties => S("4F7058", Stuff.Wood), Age.Now => S("BC936A", Stuff.Wood), _ => s };

        // ------------------------------------------------------------------ gutters

        readonly List<(Mason.Frame f, float cx, float X, float Y, float ze, float zr)> _slopes = new List<(Mason.Frame, float, float, float, float, float)>();
        /// <summary>Along a roof's edge from one place to another, open at the top; down: where its pipe goes to the ground (else none).</summary>
        void Gutter(Vector3 a, Vector3 c, float wall, float? down)
        {
            if (det < 2) return; var s = age switch { Age.Seventies => Sm("6A6460", 0.3f), Age.Now => Sm("7E868B", 0.45f), _ => Sm("F4F2EA", 0.35f) }; const float r = 0.062f; var o = new Vector3(0, 0, Mathf.Sign(a.z)); var mid = o * (r + 0.004f) - Upw * 0.028f; int n = det == 3 ? 7 : 4;
            for (int i = 0; i < n; i++) { Vector3 R(int j) { float t = Mathf.PI * j / n; return o * (-Mathf.Cos(t) * r) - Upw * (Mathf.Sin(t) * r); } Vector3 p = R(i), q = R(i + 1), k = (p + q).normalized; m.Quad(a + mid + p, a + mid + q, c + mid + q, c + mid + p, k, s); if (det == 3) m.Quad(a + mid + p * 0.93f, a + mid + q * 0.93f, c + mid + q * 0.93f, c + mid + p * 0.93f, -k, s, 0.8f); }
            foreach (var v in new[] { a, c }) { var e = v == a ? (a - c).normalized : (c - a).normalized; for (int i = 0; i < n; i++) { float t0 = Mathf.PI * i / n, t1 = Mathf.PI * (i + 1) / n; m.Tri(v + mid, v + mid + o * (-Mathf.Cos(t0) * r) - Upw * (Mathf.Sin(t0) * r), v + mid + o * (-Mathf.Cos(t1) * r) - Upw * (Mathf.Sin(t1) * r), e, s); } }
            if (down is float x) { float zw = o.z * (wall + 0.055f), y = Mathf.Lerp(a.y, c.y, Mathf.InverseLerp(a.x, c.x, x)); m.Bar(new[] { new Vector3(x, y - 0.08f, a.z + mid.z), new Vector3(x, y - 0.17f, a.z + mid.z), new Vector3(x, y - 0.42f, zw), new Vector3(x, y - 0.55f, zw), new Vector3(x, 0.16f, zw), new Vector3(x, 0.08f, zw + o.z * 0.10f) }, 0.036f, det == 3 ? 8 : 5, s, true); if (det == 3) for (float q = 0.6f; q < y - 0.8f; q += 1.3f) m.Box(x - 0.055f, x + 0.055f, q, q + 0.03f, Mathf.Min(zw, o.z * wall) - 0.004f, Mathf.Max(zw, o.z * wall) + 0.004f, s, 0.002f, Mason.All | Mason.Bk); }
        }

        /// <summary>Gutters along both eaves of a roof that was just laid (in its own frame), broken where a dormer stands, each with a pipe down the wall at a place where nothing is in its way.</summary>
        void Gutters(float cx, float X, float dep, float Y, float ze, List<(float x0, float x1, float from)> gaps)
        {
            if (det < 2) return; var roof = m.Here; for (int s = -1; s <= 1; s += 2)
            {
                var o = roof.n * -s; int q = Mathf.Abs(o.x) > Mathf.Abs(o.z) ? o.x > 0 ? 1 : 3 : o.z > 0 ? 0 : 2; if (!Free(q, ze - 0.3f)) continue; var runs = new List<(float a, float c)>(); float from = cx - X + 0.02f;
                if (s < 0 && gaps != null) { var g = new List<(float x0, float x1, float from)>(gaps); g.Sort((a, c) => a.x0.CompareTo(c.x0)); foreach (var d in g) { runs.Add((from, cx + d.x0 - 0.01f)); from = cx + d.x1 + 0.01f; } } runs.Add((from, cx + X - 0.02f));
                // (a place along the roof, as the wall under it has it)
                Side(q); var wall = m.Here; m.Here = roof; float half = q % 2 == 0 ? hx : hy; float On_(float x) => Vector3.Dot(roof.o + roof.r * x - wall.o, wall.r); int home = (b.seed >> 5 & 1) == 0 ? -1 : 1;
                for (int i = 0; i < runs.Count; i++)
                {
                    var (a, c) = runs[i]; if (c - a < 0.3f) continue; float want = runs.Count > 1 && i == 0 ? a : runs.Count > 1 && i == runs.Count - 1 ? c : home < 0 ? a : c; float? down = null; for (int loose = 0; loose < 2 && down == null; loose++) for (float x = a + 0.10f; x <= c - 0.10f; x += 0.04f)
                    {
                        float t = On_(x); if (Mathf.Abs(t) > half - 0.09f || q == 0 && _front.c > _front.a && t > _front.a - 0.07f && t < _front.c + 0.07f) continue; bool ok = true; foreach (var w in openings) if (w.side == q && w.h.y0 < ze - 0.2f && (Mathf.Abs(t - w.h.Cx) < w.h.W / 2 + 0.17f || loose == 0 && w.door && q == 0 && t > w.h.Cx - 0.95f && t < w.h.Cx + 1.12f)) { ok = false; break; } if (ok && (down == null || Mathf.Abs(x - want) < Mathf.Abs(down.Value - want))) down = x;
                    }
                    Gutter(P(a, s * Y, ze), P(c, s * Y, ze), dep / 2, down);
                }
            }
            m.Here = roof;
        }

        // ------------------------------------------------------------------ on the roof and the walls

        /// <summary>What people put up on a finished house: what brings them pictures and light.</summary>
        void Kitted()
        {
            Trained(); Gabled();
            if (age == Age.Old || det == 0 || b.kind is "roundbarn" or "windmill" or "cartshed" or "hall" or "long" or "boathouse") return; var d = new Dice(b.seed + 1955);
            switch (age)
            {
                case Age.Fifties: if (d.P(0.62f)) Rods(0, d); break;
                case Age.Seventies: if (d.P(0.85f)) Rods(1, d); break;
                case Age.Nineties: if (d.P(0.50f)) Rods(1, d); if (d.P(0.58f)) DishOn(0.36f, Sm("F1F0EA", 0.35f), d); if (d.P(0.5f)) Meter(Sm("E9E8E0", 0.3f)); break;
                default: if (d.P(0.62f) && !Old) Solar(d); if (d.P(0.22f)) DishOn(0.30f, Sm("4A5054", 0.3f), d); if (d.P(0.7f)) Meter(Sm("5A6165", 0.25f)); break;
            }
        }
        /// <summary>A long stretch of wall with nothing on it, behind the house or at a free end: slats screwed to it and something that climbs them.</summary>
        void Trained()
        {
            if (det < 2 || !(b.kind is "row" or "gable" or "cottage" or "tallhouse" or "bakehouse" or "inn")) return; var d = new Dice(b.seed + 2203); var slat = Old ? Pale : age == Age.Now ? Larch : Pale;
            foreach (int q in new[] { 2, 1, 3 })
            {
                if (!Free(q, 2.6f) || b.kind == "cottage" && q != 2 && !HomeLights.City(b) || !d.P(q == 2 ? 0.8f : 0.6f)) continue; float w = d.R(1.5f, 2.1f), half = q % 2 == 0 ? hx : hy; if (Spare(q, w + 0.5f, 0.4f, 2.45f, d.R(-0.6f, 0.6f) * half) is not float x) continue;
                Side(q); const float y0 = 0.62f, y1 = 2.30f; int n = Mathf.RoundToInt(w / 0.36f); for (int i = 0; i <= n; i++) { float a = x - w / 2 + w * i / n; m.Box(a - 0.014f, a + 0.014f, y0 - 0.06f, y1 + 0.05f, 0.012f, 0.030f, slat, 0); } for (int i = 0; i < 5; i++) { float y = Mathf.Lerp(y0, y1, i / 4f); m.Box(x - w / 2 - 0.05f, x + w / 2 + 0.05f, y - 0.014f, y + 0.014f, 0.030f, 0.046f, slat, 0); }
                Climber(x, 0, y1 + 0.15f, w * 0.46f, 1 + d.I(2), On(q)); _trained |= 1 << q;
            }
        }
        int _trained;      // (which sides have something climbing up slats, a bit each)
        /// <summary>The city's gables, each with something of its own: a small window under the roof, a course of stone at the eaves, the irons that tie the wall to its floor, a box for birds, ivy.</summary>
        void Gabled()
        {
            if (!HomeLights.City(b) || beneath == null || !(b.kind is "row" or "gable" or "cottage" or "tallhouse" or "bakehouse")) return; var d = new Dice(b.seed + 4411); bool turned = b.kind == "gable";
            foreach (int q in new[] { 1, 3, 2 })
            {
                bool eye = d.P(0.62f), course = d.P(0.5f), ties = d.P(0.45f), box = d.P(0.4f), ivy = d.P(0.55f); float off = d.R(-0.5f, 0.5f); if (!Free(q, H - 0.3f)) continue; bool end = turned ? q == 2 : q != 2; float half = q % 2 == 0 ? hx : hy;
                float peak = !end ? 0 : turned ? beneath(0, hy - 0.1f) : Mathf.Min(beneath(hx - 0.1f, 0), beneath(0.1f - hx, 0)); bool flue = false; if (end) foreach (var s in stacks) { float x = q == 1 ? s.x : -s.x; if (!turned && x + s.w / 2 > hx - 0.02f) flue = true; }      // (a chimney that stands outside against this end)
                Side(q); bool Over(float y0, float y1, float x0, float x1) { foreach (var o in openings) if (o.side == q && o.h.x1 > x0 && o.h.x0 < x1 && o.h.y1 > y0 && o.h.y0 < y1) return true; return false; }
                if (end && peak > H + 1.7f && !flue)
                {
                    float y = H + Mathf.Min(0.34f * (peak - H), 0.95f), w = 0.30f, h = 0.74f;
                    if (eye && !Over(y - 0.3f, y + h + 0.2f, -w - 0.2f, w + 0.2f))
                    {
                        var k = Framed; if (det > 0) { m.Box(-w - 0.07f, w + 0.07f, y - 0.06f, y + h + 0.07f, 0, 0.035f, k, det == 3 ? 0.006f : 0); m.Box(-w - 0.12f, w + 0.12f, y - 0.11f, y - 0.05f, 0, 0.09f, Trim, det == 3 ? 0.008f : 0); }
                        m.Quad(new Vector3(-w, y, 0.038f), new Vector3(-w, y + h, 0.038f), new Vector3(w, y + h, 0.038f), new Vector3(w, y, 0.038f), Out, Out, Out, Out, Vector2.zero, new Vector2(0, 2), new Vector2(2, 2), new Vector2(2, 0), new Stuff(k.c, Stuff.Glass, (byte)(2 | 2 << 3 | (det == 0 ? 64 : 0)), HomeLights.Id(b, true)));
                    }
                    if (course && det > 0 && !Over(H - 0.12f, H + 0.12f, -half, half)) m.Box(-half, half, H - 0.055f, H + 0.055f, 0, 0.038f, Trim, det == 3 ? 0.006f : 0);
                }
                if (det < 2 || flue) continue;
                if (ties && end) foreach (int e in new[] { -1, 1 })
                {
                    float y = two ? f0() : H - 0.42f, x = e * half * 0.52f; if (Over(y - 0.3f, y + 0.3f, x - 0.3f, x + 0.3f)) continue; const float a = 0.17f; m.Bar(new Vector3(x - a, y - a, 0.055f), new Vector3(x + a, y + a, 0.055f), 0.020f, det == 3 ? 6 : 4, Iron); m.Bar(new Vector3(x - a, y + a, 0.055f), new Vector3(x + a, y - a, 0.055f), 0.020f, det == 3 ? 6 : 4, Iron); m.Ball(new Vector3(x, y, 0.068f), 0.034f, Iron, 8, 5);
                }
                float f0() => Upstairs + 0.32f;
                if (box && Spare(q, 0.6f, H - 1.0f, H - 0.4f, off * half) is float bx)
                {
                    float y = H - 0.92f; m.Box(bx - 0.11f, bx + 0.11f, y, y + 0.29f, 0.02f, 0.18f, Larch, det == 3 ? 0.005f : 0); m.Box(bx - 0.14f, bx + 0.14f, y + 0.29f, y + 0.315f, 0, 0.23f, Coal, det == 3 ? 0.004f : 0, Mason.All); if (det == 3) { m.Ball(new Vector3(bx, y + 0.19f, 0.172f), 0.017f, Dark, 8, 5); m.Bar(new Vector3(bx, y + 0.12f, 0.17f), new Vector3(bx, y + 0.12f, 0.235f), 0.006f, 5, Larch); }
                }
                if (ivy && (_trained >> q & 1) == 0 && Spare(q, 1.7f, 0.1f, Mathf.Min(H - 0.3f, 2.7f), (off < 0 ? -1 : 1) * half) is float ix) Climber(ix, 0, H * 0.86f, 0.85f, 0, On(q));
            }
        }
        /// <summary>An aerial strapped to a chimney, looking toward the city: kind 0 the letter H, 1 a comb of rods.</summary>
        void Rods(int kind, Dice d) { m.thin = true; Aerial(kind, d); m.thin = false; }
        void Aerial(int kind, Dice d)
        {
            if (det < 2 || flues.Count == 0 || stacks.Count == 0) return; int i = Mathf.Min(stacks.Count, flues.Count) - 1; Home(); var st = stacks[i]; var f = flues[i]; float top = f.y - 0.6f; int way = d.P(0.5f) ? -1 : 1; float ex = st.x + way * (st.w / 2 + 0.085f); var foot = P(ex, st.y, top - 0.75f); float up = kind == 0 ? 2.25f : 1.75f + d.R(0, 0.5f); var tip = foot + Upw * up; int seg = det == 3 ? 6 : 3; m.Bar(foot, tip, 0.017f, seg, Zinc, true); if (det == 3) foreach (float q in new[] { 0.12f, 0.52f }) { m.Box(st.x - st.w / 2 - 0.010f, st.x + st.w / 2 + 0.010f, foot.y + q, foot.y + q + 0.03f, -st.y - st.d / 2 - 0.010f, -st.y + st.d / 2 + 0.010f, Zinc, 0, Mason.All | Mason.Bk); m.Box(Mathf.Min(ex, st.x + way * st.w / 2), Mathf.Max(ex, st.x + way * st.w / 2), foot.y + q, foot.y + q + 0.03f, -st.y - 0.015f, -st.y + 0.015f, Zinc, 0, Mason.All | Mason.Bk); }
            var to = InFrame(Way(b.x, b.y)); to.y = 0; to = to.normalized; if (to.sqrMagnitude < 0.5f) to = Out; var side = Mason.Cross(Upw, to).normalized; float rod = det == 3 ? 0.0052f : 0.008f;
            if (kind == 0) { m.Bar(tip - to * 0.36f, tip + to * 0.36f, 0.011f, seg, Zinc, true); foreach (int e in new[] { -1, 1 }) m.Bar(tip + to * (e * 0.36f) - Upw * 0.78f, tip + to * (e * 0.36f) + Upw * 0.78f, 0.010f, seg, Zinc, true); return; }
            m.Bar(tip - to * 0.42f, tip + to * 0.86f, 0.010f, seg, Zinc, true); int n = det == 3 ? 10 : 5; for (int j = 0; j < n; j++) { float t = j / (n - 1f), l = Mathf.Lerp(0.42f, 0.24f, t); var c = tip + to * Mathf.Lerp(-0.40f, 0.84f, t); m.Bar(c - side * l, c + side * l, rod, 4, Zinc); } if (det == 3) foreach (int e in new[] { -1, 1 }) for (int j = 1; j < 3; j++) { var c = tip - to * 0.42f + Upw * (e * j * 0.09f); m.Bar(c - side * 0.40f, c + side * 0.40f, rod, 4, Zinc); }
        }
        /// <summary>A dish on the wall that looks most to the south.</summary>
        void DishOn(float r, in Stuff c, Dice d)
        {
            var south = Way(0, -1); int best = -1; float good = 0.30f; for (int q = 0; q < 4; q++) { if (!Free(q, H - 0.4f)) continue; Side(q); float g = Vector3.Dot(south, m.Here.n) + (q == 2 ? 0.05f : 0); if (g > good) { good = g; best = q; } } if (best < 0) return;
            float y = (b.kind == "gable") == (best % 2 == 0) ? H + 0.25f : H - 0.85f, half = best % 2 == 0 ? hx : hy; if (Spare(best, 0.7f, y - 0.4f, y + 0.45f, (d.P(0.5f) ? -1 : 1) * half) is not float x) return; Side(best); var aim = InFrame(south); aim = (new Vector3(aim.x, 0, aim.z).normalized + Upw * 0.52f).normalized; var at = new Vector3(x, y, 0.34f);
            m.Bar(new[] { new Vector3(x, y - 0.18f, 0), new Vector3(x, y - 0.18f, 0.20f), at - aim * 0.05f }, 0.016f, det == 3 ? 6 : 4, Zinc, true); m.Box(x - 0.05f, x + 0.05f, y - 0.26f, y - 0.10f, 0, 0.012f, Zinc, 0.003f); var was = m.Here; var rt = Mason.Cross(aim, Upw).normalized; m.Onto(at, rt, aim); int n = det == 3 ? 22 : 10; m.Turned(Vector3.zero, Mason.Cut(0, 0.0f, r * 0.45f, r * 0.05f, r * 0.80f, r * 0.17f, r, r * 0.27f, r * 1.015f, r * 0.285f, r * 0.99f, r * 0.295f, r * 0.79f, r * 0.19f, r * 0.45f, r * 0.075f, 0, r * 0.022f), n, c);
            var low = new Vector3(0, r * 0.24f, r * 0.92f); if (Vector3.Dot(was.u, m.Here.r * low.x + m.Here.u * low.y + m.Here.n * low.z) > 0.0f) low.z = -low.z; var eye = new Vector3(0, r * 1.05f, low.z * 0.35f); m.Bar(low, eye, 0.008f, 4, Zinc, true); m.Bar(eye - Upw * (r * 0.10f), eye + Upw * (r * 0.16f), r * 0.085f, det == 3 ? 8 : 5, Sm("D9D8D0", 0.3f), true); m.Here = was;
        }
        /// <summary>The box the electricity comes in at.</summary>
        void Meter(in Stuff c) { int q = Free(1) ? 1 : Free(3) ? 3 : 0; if (Spare(q, 0.46f, 0.55f, 1.35f, q == 0 ? hx : q == 1 ? -hy : hy) is not float x) return; Side(q); m.Box(x - 0.20f, x + 0.20f, 0.62f, 1.20f, 0, 0.12f, c, 0.012f); if (det < 3) return; m.Box(x - 0.185f, x + 0.185f, 0.635f, 1.185f, 0.12f, 0.126f, c, 0.004f); m.Ball(new Vector3(x + 0.15f, 0.90f, 0.126f), 0.012f, Steel, 6, 4); m.Bar(new Vector3(x, -0.05f, 0.05f), new Vector3(x, 0.62f, 0.05f), 0.022f, 8, Sm("8D9295", 0.25f)); }
        /// <summary>Panels on the slope that gets the most sun, as many as fit in one piece clear of the chimneys; on some, a tank with its tubes that warms water.</summary>
        void Solar(Dice d)
        {
            var sun = Way(0.98f, 0.2f); int bi = -1, bs = 1; float good = -0.35f; for (int i = 0; i < _slopes.Count; i++) foreach (int s in new[] { -1, 1 }) { float g = Vector3.Dot(_slopes[i].f.n * -s, sun); if (g > good) { good = g; bi = i; bs = s; } } if (bi < 0) return; var q = _slopes[bi]; var was = m.Here; m.Here = q.f; float len = Mathf.Sqrt(q.Y * q.Y + (q.zr - q.ze) * (q.zr - q.ze)); const float pw = 1.06f, ph = 1.70f; int rows = Mathf.Clamp(Mathf.FloorToInt((len - 0.95f) / (ph + 0.03f)), 0, 2), cols = Mathf.FloorToInt((2 * q.X - 0.9f) / (pw + 0.03f)); if (rows == 0 || cols < 2) { m.Here = was; return; }
            Vector3 At(float x, float up) { float t = up / len; return P(x, bs * q.Y * (1 - t), Mathf.Lerp(q.ze, q.zr, t)); } float x0 = q.cx - (cols * (pw + 0.03f)) / 2; bool Clear_(int c) { float x = x0 + (c + 0.5f) * (pw + 0.03f); foreach (var (a, e, _) in _gaps) if (bs < 0 && x + pw / 2 > a - 0.25f && x - pw / 2 < e + 0.25f) return false; for (int r = 0; r < rows; r++) for (int k = 0; k < 3; k++) { var p = m.At(At(x, 0.55f + r * (ph + 0.03f) + ph * k / 2f)); foreach (var fl in flues) if (new Vector2(p.x - fl.x, p.z - fl.z).magnitude < 1.15f) return false; } return true; }
            int from = 0, n = 0; for (int c = 0, run = 0; c <= cols; c++) { if (c < cols && Clear_(c)) run++; else { if (run > n) { n = run; from = c - run; } run = 0; } } n = Mathf.Min(n, 7); if (n < 2) { m.Here = was; return; } bool water = d.P(0.22f); if (water) n = Mathf.Min(n, 2);
            var o = At(x0 + from * (pw + 0.03f), 0.55f); var e1 = At(x0 + (from + 1) * (pw + 0.03f), 0.55f) - At(x0 + from * (pw + 0.03f), 0.55f); var u = (At(0, 1) - At(0, 0)).normalized; if (bs > 0) { o += e1 * n; e1 = -e1; } m.Onto(o, e1.normalized, u);
            if (water) { Tubes(n * (pw + 0.03f) - 0.1f); m.Here = was; return; } var cell = Sm("1B2A44", 0.85f); var rim = Sm("C6CBCE", 0.5f); var line = Sm("50617E", 0.6f);
            for (int r = 0; r < rows; r++) for (int c = 0; c < n; c++) { float a = c * (pw + 0.03f), y = r * (ph + 0.03f); m.Box(a, a + pw, y, y + ph, 0.07f, 0.108f, det > 1 ? rim : cell, 0, Mason.All); if (det < 2) continue; m.Quad(new Vector3(a + 0.022f, y + 0.022f, 0.1108f), new Vector3(a + 0.022f, y + ph - 0.022f, 0.1108f), new Vector3(a + pw - 0.022f, y + ph - 0.022f, 0.1108f), new Vector3(a + pw - 0.022f, y + 0.022f, 0.1108f), Out, cell); if (det < 3) continue; for (int k = 1; k < 6; k++) { float x = a + 0.022f + (pw - 0.044f) * k / 6; m.Quad(new Vector3(x - 0.002f, y + 0.022f, 0.1134f), new Vector3(x - 0.002f, y + ph - 0.022f, 0.1134f), new Vector3(x + 0.002f, y + ph - 0.022f, 0.1134f), new Vector3(x + 0.002f, y + 0.022f, 0.1134f), Out, line); } for (int k = 1; k < 10; k++) { float v = y + 0.022f + (ph - 0.044f) * k / 10; m.Quad(new Vector3(a + 0.022f, v - 0.002f, 0.1134f), new Vector3(a + 0.022f, v + 0.002f, 0.1134f), new Vector3(a + pw - 0.022f, v + 0.002f, 0.1134f), new Vector3(a + pw - 0.022f, v - 0.002f, 0.1134f), Out, line); } }
            if (det == 3) for (int r = 0; r < rows; r++) foreach (float t in new[] { 0.25f, 0.75f }) { float y = r * (ph + 0.03f) + ph * t; m.Box(-0.06f, n * (pw + 0.03f) + 0.03f, y - 0.02f, y + 0.02f, 0, 0.07f, Steel, 0, Mason.All); } m.Here = was;
        }
        /// <summary>A water heater: a tank lying over a row of dark glass tubes.</summary>
        void Tubes(float w)
        {
            const float h = 1.75f; m.Bar(new Vector3(-0.04f, h + 0.18f, 0.26f), new Vector3(w + 0.04f, h + 0.18f, 0.26f), 0.21f, det == 3 ? 16 : 8, Sm("E4E6E4", 0.5f), true); int n = det == 3 ? Mathf.RoundToInt(w / 0.085f) : 8; for (int i = 0; i < n; i++) { float x = Mathf.Lerp(0.05f, w - 0.05f, i / (n - 1f)); m.Bar(new Vector3(x, 0.06f, 0.09f), new Vector3(x, h, 0.17f), det == 3 ? 0.027f : 0.04f, det == 3 ? 7 : 4, Sm("2A2440", 0.8f)); } foreach (float y in new[] { 0.04f, 0.9f }) m.Box(0, w, y - 0.03f, y + 0.03f, 0, y < 0.1f ? 0.13f : 0.07f, Steel, 0, Mason.All); foreach (float x in new[] { 0.03f, w - 0.03f }) m.Box(x - 0.02f, x + 0.02f, 0, h + 0.05f, 0, 0.05f, Steel, 0, Mason.All);
        }
    }
}
