using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Together.Build
{
    /// <summary>
    /// The outside of a house, made as a builder makes one: walls of brick laid in courses (painted brick where the
    /// house has a pale color), a plinth of darker brick, a stone band at each upper floor, a corbel under the eaves,
    /// stone sills and lintels at the windows, a surround at an outside door; a roof of tiles in real courses (each
    /// course's lower edge stands proud of the one below), ridge and hip tiles, gutters with their downpipes, and a
    /// chimney with pots. All of it follows the plan, whatever shape the house is, and is made again when it changes.
    /// </summary>
    public static partial class HouseBuilder
    {
        /// <summary>One course of bricks with its joint; how far up the slope a course of tiles shows, a tile's width and
        /// its thickness.</summary>
        public const float Course = 0.09f, TileGauge = 0.27f, TileWide = 0.24f, TileThick = 0.028f;
        const float PlinthUp = 0.45f, PlinthOut = 0.03f, BandOut = 0.025f;
        /// <summary>How steep a pitched roof is (rise for each metre in from the eaves), and the tallest it gets.</summary>
        const float RoofSteep = 0.62f, RoofTallest = 3.4f;

        static readonly Dictionary<string, Material> _outside = new Dictionary<string, Material>();

        static Material Patterned(Material from, string tag, int pattern, float scale, float strength, float darker = 1f)
        {
            Color c = from != null && from.HasProperty("_BaseColor") ? from.GetColor("_BaseColor") : Color.white;
            if (darker < 1f) c = new Color(c.r * darker, c.g * darker, c.b * darker, 1f);
            string key = tag + "#" + ColorUtility.ToHtmlStringRGB(c);
            if (_outside.TryGetValue(key, out var m) && m != null) return m;
            var painted = Shader.Find("Together/Painted");
            m = from != null && from.shader == painted ? new Material(from) : new Material(painted);
            m.name = tag + "_" + ColorUtility.ToHtmlStringRGB(c);
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Pattern", pattern); m.SetFloat("_PatternScale", scale); m.SetFloat("_PatternStrength", strength);
            _outside[key] = m;
            return m;
        }

        /// <summary>This wall color as brickwork; the same a good deal darker for the plinth; this roof color as tiles.</summary>
        static Material Brickwork(Material wall) => Weathered(wall, "brick", 0, 1f) ?? Patterned(wall, "brick", 6, Course, 1f);
        static Material PlinthBrick(Material wall) => Weathered(wall, "brick_plinth", 0, 0.62f) ?? Patterned(wall, "brick_plinth", 6, Course, 1f, 0.62f);
        static Material RoofTiles(Material roof) => Weathered(roof, "tiles", 7, 1f) ?? Patterned(roof, "tiles", 7, TileWide, 1f);
        static Material Stone() { var s = Mat("facade_stone", "E9E1D0"); return Weathered(s, "stone", 2, 1f) ?? s; }

        static Texture2DArray _sheetsA, _sheetsB; static Shader _outer;
        /// <summary>This color as the town's own brick, stone or tiles, with their years on them (Shaders/HouseOuter; the sheets of the town's houses, the
        /// same two pictures in memory). None where they are missing.</summary>
        static Material Weathered(Material from, string tag, int sheet, float darker)
        {
            if (_outer == null) { _outer = Resources.Load<Shader>("Shaders/HouseOuter"); _sheetsA = Resources.Load<Texture2DArray>("Town/skins_a"); _sheetsB = Resources.Load<Texture2DArray>("Town/skins_b"); }
            if (_outer == null || _sheetsA == null || _sheetsB == null) return null;
            Color c = from != null && from.HasProperty("_BaseColor") ? from.GetColor("_BaseColor") : Color.white; c = new Color(c.r * darker, c.g * darker, c.b * darker, 1f);
            string key = tag + "#" + ColorUtility.ToHtmlStringRGB(c); if (_outside.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(_outer) { name = tag + "_" + ColorUtility.ToHtmlStringRGB(c) }; m.SetColor("_BaseColor", c); m.SetFloat("_Sheet", sheet); m.SetTexture("_SkinA", _sheetsA); m.SetTexture("_SkinB", _sheetsB); _outside[key] = m; return m;
        }
        static Material Leadwork() => Mat("metal_gutter", "3B3F45");
        static Material PotClay() => Mat("roof_pot", "C0714C");

        // ------------------------------------------------------------------ the walls' dressings

        /// <summary>Along one stretch of outside wall: the plinth at the ground, a stone band at an upper floor, and a
        /// corbel of two brick courses under a pitched roof's eaves. (sub 0 plinth brick, 1 stone, 2 the wall's brick.)
        /// A stretch that turns the corner at an end (cornerA, cornerB) carries its dressings round it.</summary>
        static void Dress(Boxes b, PlanDoc.Room r, char side, float xa, float xb, bool cornerA, bool cornerB, float z, float bottom, float top,
                          bool ground, bool upper, bool eavesOver, List<(float, float, float, float)> holes)
        {
            // (a dressing stops a hair short of a doorway's or a window's edge: its end is never level with the wall's own
            // cut face there, where two paints in one plane would flicker)
            var shy = holes.Select(h => (h.Item1 - 0.002f, h.Item2 + 0.002f, h.Item3 - 0.002f, h.Item4 + 0.002f)).ToList();
            void Run(float z0, float z1, float proud, int sub)
            {
                foreach (var s in Solid(xa - (cornerA ? proud : 0), xb + (cornerB ? proud : 0), z0, z1, shy))
                    SideBox(b, r, side, s.a, s.b, s.z0, s.z1, -FT - proud, -FT + 0.01f, sub);
                // (the corner's own end face belongs to this stretch: the dressing returns along it)
                if (cornerA) SideBox(b, r, side, xa - proud, xa + 0.01f, z0, z1, -FT - proud, 0, sub);
                if (cornerB) SideBox(b, r, side, xb - 0.01f, xb + proud, z0, z1, -FT - proud, 0, sub);
            }
            if (ground) Run(bottom, z + PlinthUp, PlinthOut, 0);
            if (upper) Run(z - 0.17f, z - 0.05f, BandOut, 1);
            if (eavesOver) { Run(top - 2 * Course, top - Course, 0.02f, 2); Run(top - Course, top + 0.005f, 0.045f, 2); }
            // stone quoins up a corner the house really turns: long and short by turns, the long side of one on this
            // face and of the next on the face round the corner
            float q0 = ground ? z + PlinthUp : bottom + 0.004f, q1 = eavesOver ? top - 2 * Course : top;
            const float QuoinUp = 3 * Course, QuoinLong = 0.36f, QuoinShort = 0.2f, QuoinOut = 0.018f;
            for (int end = 0; end < 2; end++)
            {
                if (!(end == 0 ? cornerA : cornerB)) continue;
                int k = 0;
                for (float qz = q0; qz < q1 - 0.05f; qz += QuoinUp, k++)
                {
                    float here = k % 2 == 0 ? QuoinLong : QuoinShort, round = k % 2 == 0 ? QuoinShort : QuoinLong, qt = Mathf.Min(qz + QuoinUp - 0.012f, q1 - 0.004f);      // (never level with the wall's own top)
                    if (end == 0)
                    {
                        SideBox(b, r, side, xa - QuoinOut, xa + here, qz, qt, -FT - QuoinOut, -FT + 0.01f, 1);
                        SideBox(b, r, side, xa - QuoinOut, xa + 0.01f, qz, qt, -FT - QuoinOut, -FT + round, 1);
                    }
                    else
                    {
                        SideBox(b, r, side, xb - here, xb + QuoinOut, qz, qt, -FT - QuoinOut, -FT + 0.01f, 1);
                        SideBox(b, r, side, xb - 0.01f, xb + QuoinOut, qz, qt, -FT - QuoinOut, -FT + round, 1);
                    }
                }
            }
        }

        /// <summary>A window in an outside wall, from outside: a stone sill under it and a stone lintel over it, both a
        /// little wider than the window and proud of the brick. out: +1 or -1, the way out along the wall's depth; face:
        /// how far the wall's outside face is from its line.</summary>
        static void DressWindow(Boxes b, Action<Boxes, float, float, float, float, float, float, int> box, float a, float w, float zb, float zt, float outSign, float face)
        {
            float f0 = outSign * (face - 0.03f), f1 = outSign * (face + 0.105f), l1 = outSign * (face + 0.046f), h1 = outSign * (face + 0.095f), j1 = outSign * (face + 0.030f);
            box(b, a - 0.07f, a + w + 0.07f, Mathf.Min(f0, f1), Mathf.Max(f0, f1), zb - 0.075f, zb + 0.012f, 0);
            box(b, a - 0.07f, a + w + 0.07f, Mathf.Min(outSign * (face + 0.012f), f1), Mathf.Max(outSign * (face + 0.012f), f1), zb - 0.1f, zb - 0.075f, 0);      // (the drip under the sill's nose)
            box(b, a - 0.11f, a + w + 0.11f, Mathf.Min(f0, l1), Mathf.Max(f0, l1), zt + 0.002f, zt + 0.19f, 0);
            // (stones up its sides, and a hood over the lintel that throws shade)
            box(b, a - 0.10f, a - 0.003f, Mathf.Min(f0, j1), Mathf.Max(f0, j1), zb + 0.013f, zt + 0.001f, 0); box(b, a + w + 0.003f, a + w + 0.10f, Mathf.Min(f0, j1), Mathf.Max(f0, j1), zb + 0.013f, zt + 0.001f, 0);
            box(b, a - 0.14f, a + w + 0.14f, Mathf.Min(f0, h1), Mathf.Max(f0, h1), zt + 0.19f, zt + 0.232f, 0);
        }

        /// <summary>A stone lintel over a doorway or an arch in an outside wall.</summary>
        static void DressLintel(Boxes b, Action<Boxes, float, float, float, float, float, float, int> box, float a, float w, float zt, float outSign, float face)
        {
            float f0 = outSign * (face - 0.03f), l1 = outSign * (face + 0.034f);
            box(b, a - 0.11f, a + w + 0.11f, Mathf.Min(f0, l1), Mathf.Max(f0, l1), zt + 0.05f, zt + 0.24f, 0);
        }

        /// <summary>An outside door: a pilaster each side, a head across them and a little flat hood over it.</summary>
        static void DressDoor(Boxes b, Action<Boxes, float, float, float, float, float, float, int> box, float a, float w, float zt, float outSign, float face)
        {
            float D(float d) => outSign * (face + d);
            void B(float u0, float u1, float d0, float d1, float z0, float z1) => box(b, u0, u1, Mathf.Min(D(d0), D(d1)), Mathf.Max(D(d0), D(d1)), z0, z1, 0);
            B(a - 0.2f, a - 0.06f, -0.03f, 0.04f, -0.2f, zt + 0.08f); B(a + w + 0.06f, a + w + 0.2f, -0.03f, 0.04f, -0.2f, zt + 0.08f);
            B(a - 0.23f, a - 0.055f, -0.03f, 0.06f, -0.2f, 0.16f); B(a + w + 0.055f, a + w + 0.23f, -0.03f, 0.06f, -0.2f, 0.16f);            // their bases
            B(a - 0.24f, a + w + 0.24f, -0.03f, 0.055f, zt + 0.08f, zt + 0.26f);                                                         // the head
            B(a - 0.3f, a + w + 0.3f, -0.03f, 0.34f, zt + 0.26f, zt + 0.33f);                                                           // the hood
            B(a - 0.27f, a + w + 0.27f, -0.03f, 0.3f, zt + 0.33f, zt + 0.355f);
            foreach (float u in new[] { a - 0.2f, a + w + 0.06f }) B(u, u + 0.14f, 0.05f, 0.26f, zt + 0.12f, zt + 0.255f);               // a bracket under each end of it
        }

        /// <summary>A coach lantern on the wall beside a front door, at the latch side: an iron back plate and a curved
        /// arm, the lantern standing on the arm's end (a base, four corner bars, glass, a stepped cap and a finial). It
        /// lights at dusk as the street's lamps do, more softly. u: where along the wall; the other measures as DressDoor's.</summary>
        static void DoorLantern(string id, Transform parent, Action<Boxes, float, float, float, float, float, float, int> box, Func<float, float, float, Vector3> at, float u, float outSign, float face)
        {
            float D(float d) => outSign * (face + d);
            const float Up = 1.78f, Out = 0.17f, Half = 0.052f;
            var go = new GameObject("Facade_lantern_" + id);
            go.transform.SetParent(parent, false);
            var iron = new Boxes(); var glass = new Boxes();
            void B(Boxes b, float u0, float u1, float d0, float d1, float z0, float z1) => box(b, u0, u1, Mathf.Min(D(d0), D(d1)), Mathf.Max(D(d0), D(d1)), z0, z1, 0);
            B(iron, u - 0.035f, u + 0.035f, -0.01f, 0.012f, Up - 0.2f, Up + 0.04f);                              // the back plate
            B(iron, u - 0.02f, u + 0.02f, 0.012f, 0.02f, Up - 0.17f, Up - 0.13f);                                // its boss
            B(iron, u - Half - 0.012f, u + Half + 0.012f, Out - Half - 0.012f, Out + Half + 0.012f, Up, Up + 0.012f);   // the lantern's base
            foreach (float su in new[] { -1f, 1f }) foreach (float sd in new[] { -1f, 1f })                       // four corner bars
                B(iron, u + su * Half - 0.005f, u + su * Half + 0.005f, Out + sd * Half - 0.005f, Out + sd * Half + 0.005f, Up + 0.012f, Up + 0.17f);
            B(glass, u - Half + 0.003f, u + Half - 0.003f, Out - Half + 0.003f, Out + Half - 0.003f, Up + 0.012f, Up + 0.17f);
            for (int k = 0; k < 4; k++)                                                                           // the cap, stepping in to its finial
            {
                float h = Half + 0.016f - k * 0.02f;
                B(iron, u - h, u + h, Out - h, Out + h, Up + 0.17f + k * 0.014f, Up + 0.17f + (k + 1) * 0.014f);
            }
            B(iron, u - 0.006f, u + 0.006f, Out - 0.006f, Out + 0.006f, Up + 0.226f, Up + 0.262f);
            iron.Make("Facade_lantern_iron", go.transform, false, Leadwork());
            glass.Make("Facade_lantern_glass", go.transform, false, Mat("lamp_street_glass_door", "FFE7B0"));
            // the arm: out from the boss, dipping, then up under the lantern
            var arm = new Sweep();
            arm.Pipe(new[] { at(u, D(0.018f), Up - 0.15f), at(u, D(0.07f), Up - 0.165f), at(u, D(0.125f), Up - 0.13f), at(u, D(Out - 0.01f), Up - 0.07f), at(u, D(Out), Up) }, 0.008f, 6);
            arm.Make("Facade_lantern_arm", go.transform, Leadwork());
            var mark = new GameObject("lantern__at_light").transform; mark.SetParent(go.transform, false); mark.position = at(u, D(Out + 0.12f), Up + 0.1f);
            // (its own place is at the lantern, for how far off its light is worth reckoning: the parts were made where they stand)
            var parts = new List<Transform>(); foreach (Transform c in go.transform) parts.Add(c);
            var where = parts.ToDictionary(c => c, c => c.position);
            go.transform.position = at(u, D(Out), Up);
            foreach (var c in parts) c.position = where[c];
            go.AddComponent<StreetLamp>().power = 0.4f;
        }

        /// <summary>The number a street house is known by ("Number 6": 6), for the plate by its front door; none for a
        /// house with no number in its name. Street sets it while it builds that house.</summary>
        public static string DoorNumber;

        /// <summary>The paint a street house's front door wears (six hex digits); none for a door that keeps its own finish.
        /// Street sets it while it builds that house.</summary>
        public static string FrontDoor;

        /// <summary>The paints a front door can have (the street editor's "Front door: next color" goes through them): navy,
        /// red, green, black, lilac, plum, teal, terracotta, white, oak brown, pink, duck-egg blue.</summary>
        public static readonly string[] DoorPaints = { "2F4B7C", "9B2D30", "2E5E4E", "26262C", "A99BD0", "5B3A6B", "2F7F86", "C96A3D", "F3EFE6", "6B4A2F", "D98FA6", "8FB8C9" };

        /// <summary>The paint of a plot's front door while nobody has chosen one: by the plot's id, so it is the same on every
        /// computer, and never one close to the wall's own color (a red door on red brick is no door at all).</summary>
        public static string DoorPaintFor(string plotId, string wallHex)
        {
            uint n = 0; foreach (char ch in plotId ?? "") n = n * 31 + ch;
            int from = (int)(n % 9973);
            ColorUtility.TryParseHtmlString("#" + wallHex, out var wall);
            for (int i = 0; i < DoorPaints.Length; i++)
            {
                string hex = DoorPaints[(from + i) % DoorPaints.Length];
                ColorUtility.TryParseHtmlString("#" + hex, out var c);
                if (Mathf.Abs(c.r - wall.r) + Mathf.Abs(c.g - wall.g) + Mathf.Abs(c.b - wall.b) > 0.6f) return hex;
            }
            return DoorPaints[from % DoorPaints.Length];
        }

        /// <summary>The outer face of a front door, on the leaf itself (it swings with it): six sunk panels between stiles and
        /// rails, each with a raised field, in the door's paint; and its brass: a kick plate, a mail slot, a knocker and a
        /// plate behind the knob. Rails run the whole width and the uprights stand between them, so no two faces share a plane.</summary>
        static void FrontDoorFace(Boxes lb, BoxFn box, List<Material> mats, float L, float R, float top, float outSign, float knobAt)
        {
            Material paint = mats[0]; Color c = paint.HasProperty("_BaseColor") ? paint.GetColor("_BaseColor") : Color.white;
            if (FrontDoor != null && ColorUtility.TryParseHtmlString("#" + FrontDoor, out var chosen)) { c = chosen; paint = Mat("door_paint_" + FrontDoor, FrontDoor); }
            string sunkHex = ColorUtility.ToHtmlStringRGB(new Color(c.r * 0.82f, c.g * 0.82f, c.b * 0.84f));
            int pi = mats.Count; mats.Add(paint); int si = mats.Count; mats.Add(Mat("door_sunk_" + sunkHex, sunkHex));
            const int brass = 1;
            float D(float dd) => outSign * (0.02f + dd);
            void B(float u0, float u1, float d0, float d1, float z0, float z1, int m) => box(lb, u0, u1, Mathf.Min(D(d0), D(d1)), Mathf.Max(D(d0), D(d1)), z0, z1, m);
            const float skin = 0.004f, proud = 0.014f, stile = 0.105f, half = 0.045f, bot = 0.01f, kick = 0.25f, lockLo = 0.86f, lockHi = 1.04f, rail = 0.115f;
            float mid = (L + R) / 2;
            B(L, R, 0f, skin, bot, top, si);                                         // the sunk panels: one skin behind it all
            // rails, the whole width: bottom, lock, frieze (on a door tall enough for six panels), top
            bool six = top > 1.75f;
            float friezeHi = top - rail - 0.30f, friezeLo = friezeHi - 0.085f;
            var rails = new List<(float, float)> { (bot, kick), (lockLo, lockHi) };
            if (six) rails.Add((friezeLo, friezeHi));
            rails.Add((top - rail, top));
            foreach (var (z0, z1) in rails) B(L, R, skin, proud, z0, z1, pi);
            // between each two rails: a stile each side and the one up the middle, and in each panel a raised field
            for (int i = 0; i + 1 < rails.Count; i++)
            {
                float z0 = rails[i].Item2, z1 = rails[i + 1].Item1;
                B(L, L + stile, skin, proud, z0, z1, pi); B(R - stile, R, skin, proud, z0, z1, pi); B(mid - half, mid + half, skin, proud, z0, z1, pi);
                if (z1 - z0 > 0.16f && mid - half - (L + stile) > 0.12f)
                {
                    B(L + stile + 0.04f, mid - half - 0.04f, skin, 0.009f, z0 + 0.04f, z1 - 0.04f, pi);
                    B(mid + half + 0.04f, R - stile - 0.04f, skin, 0.009f, z0 + 0.04f, z1 - 0.04f, pi);
                }
            }
            // brass
            B(L + 0.05f, R - 0.05f, proud, proud + 0.003f, bot + 0.035f, kick - 0.035f, brass);                          // kick plate
            float slot = Mathf.Min(0.14f, (R - L) / 2 - stile - 0.07f);
            if (slot > 0.07f)
            {
                B(mid - slot, mid + slot, proud, proud + 0.004f, 0.912f, 0.988f, brass);                                  // mail slot: its plate
                B(mid - slot + 0.022f, mid + slot - 0.022f, proud + 0.004f, proud + 0.008f, 0.93f, 0.97f, brass);        // and its flap
            }
            B(knobAt - 0.032f, knobAt + 0.032f, proud, proud + 0.004f, 0.915f, 1.095f, brass);                           // the plate behind the knob
            float k = six ? Mathf.Min(1.5f, friezeLo - 0.09f) : top - rail - 0.2f;                                        // knocker, on the middle upright
            B(mid - 0.03f, mid + 0.03f, proud, proud + 0.012f, k - 0.03f, k + 0.03f, brass);                              // (its boss)
            B(mid - 0.04f, mid - 0.027f, proud + 0.006f, proud + 0.016f, k - 0.15f, k - 0.01f, brass);                    // (the ring's two sides)
            B(mid + 0.027f, mid + 0.04f, proud + 0.006f, proud + 0.016f, k - 0.15f, k - 0.01f, brass);
            B(mid - 0.04f, mid + 0.04f, proud + 0.004f, proud + 0.018f, k - 0.17f, k - 0.15f, brass);                     // (and its foot)
            B(mid - 0.015f, mid + 0.015f, proud, proud + 0.004f, k - 0.175f, k - 0.145f, brass);                          // (the stud it strikes)
        }

        /// <summary>An enamel number plate on the wall by a front door: white with a dark blue rim, the number in blue.</summary>
        static void DoorPlate(string id, Transform parent, Action<Boxes, float, float, float, float, float, float, int> box, Func<float, float, float, Vector3> at, float u, float up, float outSign, float face, string number)
        {
            float D(float d) => outSign * (face + d);
            float half = 0.1f + 0.042f * Mathf.Max(0, number.Length - 1);      // (big enough to read from the gate)
            var b = new Boxes();
            void B(float u0, float u1, float d0, float d1, float z0, float z1, int sub) => box(b, u0, u1, Mathf.Min(D(d0), D(d1)), Mathf.Max(D(d0), D(d1)), z0, z1, sub);
            B(u - half, u + half, -0.01f, 0.007f, up - 0.11f, up + 0.11f, 0);
            B(u - half + 0.014f, u + half - 0.014f, 0.007f, 0.0095f, up - 0.096f, up + 0.096f, 1);
            var go = b.Make("Facade_number_" + id, parent, false, Mat("enamel_blue", "2B3A67"), Mat("enamel_white", "FBF7EC"));
            if (go == null) return;
            Vector3 mid = at(u, D(0.0115f), up - 0.004f), into = at(u, D(-1f), up) - at(u, D(0f), up);
            Supermarket.Words(go.transform, number, mid, Quaternion.LookRotation(into.normalized, Vector3.up), 0.2f, new Color(0.17f, 0.23f, 0.40f), "Facade_number_words");
        }

        // ------------------------------------------------------------------ the roof

        class RoofMesh
        {
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<int> t = new List<int>();

            public void Tri(int a, int b, int c, Vector3 toward)
            {
                bool ok = Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), toward) > 0;
                t.Add(a); t.Add(ok ? b : c); t.Add(ok ? c : b);
            }

            static List<Vector2> Clip(List<Vector2> p, float w, bool keepAbove)
            {
                var o = new List<Vector2>();
                for (int i = 0; i < p.Count; i++)
                {
                    Vector2 a = p[i], b = p[(i + 1) % p.Count];
                    bool ia = keepAbove ? a.y >= w : a.y <= w, ib = keepAbove ? b.y >= w : b.y <= w;
                    if (ia) o.Add(a);
                    if (ia != ib) o.Add(Vector2.Lerp(a, b, (w - a.y) / (b.y - a.y)));
                }
                return o;
            }

            /// <summary>One slope of a roof, p[0] to p[1] along its eaves: laid in courses up the slope, each course's
            /// lower edge a tile's thickness proud of the roof with the tiles' butts showing under it, and measured for the
            /// tiles' picture (across in metres, up in courses).</summary>
            public void Slope(params Vector3[] p)
            {
                Vector3 e = p[1] - p[0]; e.y = 0;
                if (e.magnitude < 1e-4f) return;
                e.Normalize();
                Vector3 n = Vector3.Cross(p[1] - p[0], p[2] - p[0]).normalized; if (n.y < 0) n = -n;
                Vector3 up = Vector3.Cross(n, e); if (up.y < 0) up = -up; up.Normalize();
                var q = p.Select(x => new Vector2(Vector3.Dot(x - p[0], e), Vector3.Dot(x - p[0], up))).ToList();
                float top = q.Max(x => x.y);
                int rows = Mathf.Max(1, Mathf.CeilToInt(top / TileGauge - 1e-3f));
                for (int k = 0; k < rows; k++)
                {
                    float w0 = k * TileGauge, w1 = Mathf.Min(top, w0 + TileGauge);
                    var strip = Clip(Clip(q, w0, true), w1, false);
                    if (strip.Count < 3) continue;
                    int b = v.Count;
                    foreach (var s in strip)
                    {
                        float f = Mathf.Clamp01((s.y - w0) / TileGauge);
                        v.Add(p[0] + e * s.x + up * s.y + n * (TileThick * (1f - f)));
                        uv.Add(new Vector2(s.x + 100f, k + Mathf.Clamp(f, 0.004f, 0.996f)));
                    }
                    for (int i = 1; i + 1 < strip.Count; i++) Tri(b, b + i, b + i + 1, n);
                    // the butts of this course's tiles
                    float xa = float.MaxValue, xb = float.MinValue;
                    foreach (var s in strip) if (Mathf.Abs(s.y - w0) < 1e-4f) { xa = Mathf.Min(xa, s.x); xb = Mathf.Max(xb, s.x); }
                    if (xb - xa < 0.002f) continue;
                    b = v.Count;
                    Vector3 a0 = p[0] + e * xa + up * w0, b0 = p[0] + e * xb + up * w0;
                    v.Add(a0); v.Add(b0); v.Add(b0 + n * TileThick); v.Add(a0 + n * TileThick);
                    for (int i = 0; i < 4; i++) uv.Add(new Vector2((i == 0 || i == 3 ? xa : xb) + 100f, k + 0.004f));
                    Tri(b, b + 1, b + 2, -up); Tri(b, b + 2, b + 3, -up);
                }
            }

            /// <summary>A run of half-round tiles along a ridge or down a hip, bedded on the tiles below.</summary>
            public void Capping(Vector3 a, Vector3 b, float radius = 0.095f)
            {
                Vector3 along = b - a; float len = along.magnitude; if (len < 0.05f) return; along /= len;
                Vector3 side = Vector3.Cross(Vector3.up, along); if (side.sqrMagnitude < 1e-6f) side = Vector3.right; side.Normalize();
                Vector3 over = Vector3.Cross(along, side).normalized; if (over.y < 0) over = -over;
                a += over * (TileThick - radius * 0.6f) - along * 0.03f; b += over * (TileThick - radius * 0.6f) + along * 0.03f;
                const int N = 7;
                int b0 = v.Count;
                for (int end = 0; end < 2; end++)
                    for (int i = 0; i <= N; i++)
                    {
                        float ang = Mathf.PI * (-0.12f + 1.24f * i / N);      // a little more than half round
                        Vector3 off = (side * Mathf.Cos(ang) + over * Mathf.Sin(ang)) * radius;
                        v.Add((end == 0 ? a : b) + off);
                        uv.Add(new Vector2((end == 0 ? 0 : len + 0.06f) + 300f, 4000.25f + 0.5f * i / N));
                    }
                for (int i = 0; i < N; i++)
                {
                    Vector3 outw = (v[b0 + i] + v[b0 + i + 1]) * 0.5f - a;
                    Tri(b0 + i, b0 + i + 1, b0 + N + 1 + i + 1, outw); Tri(b0 + i, b0 + N + 1 + i + 1, b0 + N + 1 + i, outw);
                }
                // its two ends, closed
                for (int end = 0; end < 2; end++)
                {
                    int c = v.Count; v.Add(end == 0 ? a : b); uv.Add(new Vector2(300f, 4000.5f));
                    for (int i = 0; i < N; i++) Tri(c, b0 + end * (N + 1) + i, b0 + end * (N + 1) + i + 1, end == 0 ? -along : along);
                }
            }

            public GameObject Make(string name, Transform parent, Material mat, bool solid)
            {
                var mesh = new Mesh { name = name };
                if (v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;
                if (solid) go.AddComponent<MeshCollider>().sharedMesh = mesh;
                return go;
            }
        }

        /// <summary>Pipes and gutters: a shape drawn in the plane across a path and carried along it (round for a
        /// pipe, an open half round for a gutter), with flat-shaded sides so it reads as made metal.</summary>
        class Sweep
        {
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<int> t = new List<int>();

            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 toward)
            {
                int i = v.Count; v.Add(a); v.Add(b); v.Add(c); v.Add(d);
                bool ok = Vector3.Dot(Vector3.Cross(b - a, c - a), toward) > 0;
                if (ok) { t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3); }
                else { t.Add(i); t.Add(i + 2); t.Add(i + 1); t.Add(i); t.Add(i + 3); t.Add(i + 2); }
            }

            /// <summary>A round pipe through these points (mitred where it turns), its ends closed.</summary>
            public void Pipe(IList<Vector3> path, float radius, int sides = 8)
            {
                var rings = new List<Vector3[]>();
                Vector3 refUp = Vector3.up;
                for (int i = 0; i < path.Count; i++)
                {
                    Vector3 dir = ((i + 1 < path.Count ? path[i + 1] - path[i] : Vector3.zero).normalized + (i > 0 ? path[i] - path[i - 1] : Vector3.zero).normalized).normalized;
                    Vector3 x = Vector3.Cross(Mathf.Abs(Vector3.Dot(dir, refUp)) > 0.95f ? Vector3.forward : refUp, dir).normalized, y = Vector3.Cross(dir, x);
                    var ring = new Vector3[sides];
                    for (int s = 0; s < sides; s++) { float a = 2 * Mathf.PI * s / sides; ring[s] = path[i] + (x * Mathf.Cos(a) + y * Mathf.Sin(a)) * radius; }
                    rings.Add(ring);
                }
                for (int i = 0; i + 1 < rings.Count; i++)
                    for (int s = 0; s < sides; s++)
                    {
                        int s1 = (s + 1) % sides;
                        Vector3 outw = (rings[i][s] + rings[i][s1]) * 0.5f - path[i];
                        Quad(rings[i][s], rings[i][s1], rings[i + 1][s1], rings[i + 1][s], outw);
                    }
                for (int end = 0; end < 2; end++)
                {
                    var ring = rings[end == 0 ? 0 : rings.Count - 1]; Vector3 c = path[end == 0 ? 0 : path.Count - 1];
                    Vector3 outw = end == 0 ? path[0] - path[1] : path[path.Count - 1] - path[path.Count - 2];
                    for (int s = 0; s < sides; s++) Quad(c, ring[s], ring[(s + 1) % sides], c, outw);
                }
            }

            /// <summary>A half-round gutter from a to b, open to the sky, with a stop at each end.</summary>
            public void Gutter(Vector3 a, Vector3 b, float radius = 0.062f, float thick = 0.008f)
            {
                Vector3 along = (b - a).normalized, side = Vector3.Cross(Vector3.up, along).normalized;
                const int N = 6;
                Vector3 P(Vector3 at, float ang, float rad) => at + (side * Mathf.Cos(ang) - Vector3.up * Mathf.Sin(ang)) * rad;
                for (int i = 0; i < N; i++)
                {
                    float a0 = Mathf.PI * i / N, a1 = Mathf.PI * (i + 1) / N, am = (a0 + a1) * 0.5f;
                    Vector3 outw = side * Mathf.Cos(am) - Vector3.up * Mathf.Sin(am);
                    Quad(P(a, a0, radius), P(a, a1, radius), P(b, a1, radius), P(b, a0, radius), outw);
                    Quad(P(a, a0, radius - thick), P(a, a1, radius - thick), P(b, a1, radius - thick), P(b, a0, radius - thick), -outw);
                    // the stops
                    Quad(a, P(a, a0, radius), P(a, a1, radius), a, -along); Quad(b, P(b, a0, radius), P(b, a1, radius), b, along);
                    Quad(a + along * thick, P(a + along * thick, a0, radius), P(a + along * thick, a1, radius), a + along * thick, along);
                    Quad(b - along * thick, P(b - along * thick, a0, radius), P(b - along * thick, a1, radius), b - along * thick, -along);
                }
                // the two rims
                foreach (float ang in new[] { 0f, Mathf.PI }) Quad(P(a, ang, radius), P(a, ang, radius - thick), P(b, ang, radius - thick), P(b, ang, radius), Vector3.up);
            }

            public GameObject Make(string name, Transform parent, Material mat)
            {
                if (v.Count == 0) return null;
                var mesh = new Mesh { name = name };
                if (v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(v); mesh.SetUVs(0, new Vector2[v.Count]); mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;
                return go;
            }
        }

        /// <summary>The parts of a stretch (lo to hi along one edge of a roof's rectangle, the edge lying at 'at' on the
        /// other axis) that are not under another of the roof's rectangles.</summary>
        static List<(float, float)> Open(PlanDoc.Rect4 own, List<PlanDoc.Rect4> all, bool alongX, float at, float lo, float hi)
        {
            var parts = new List<(float, float)> { (lo, hi) };
            foreach (var o in all)
            {
                if (o.x0 == own.x0 && o.y0 == own.y0 && o.x1 == own.x1 && o.y1 == own.y1) continue;
                float p0 = alongX ? o.y0 : o.x0, p1 = alongX ? o.y1 : o.x1, c0 = alongX ? o.x0 : o.y0, c1 = alongX ? o.x1 : o.y1;
                if (at <= p0 + 0.001f || at >= p1 - 0.001f) continue;
                var next = new List<(float, float)>();
                foreach (var (a, b) in parts)
                {
                    if (c1 <= a || c0 >= b) { next.Add((a, b)); continue; }
                    if (c0 > a) next.Add((a, c0));
                    if (c1 < b) next.Add((c1, b));
                }
                parts = next;
            }
            return parts.Where(x => x.Item2 - x.Item1 > 0.3f).ToList();
        }

        /// <summary>The roof's metalwork and its chimney: a gutter along every eaves that is open to the sky, a downpipe
        /// from each front and back gutter (out from under the eaves, back to the wall, and down to whatever lies
        /// under it), and on the biggest part of the roof a brick chimney with two pots.</summary>
        static void RoofFittings(PlanDoc d, List<PlanDoc.Rect4> roofs, float over, float zb, Transform parent, Material brick, float topStoreyZ)
        {
            var metal = new Sweep();
            foreach (var r in roofs)
            {
                foreach (char side in "NSEW")
                {
                    bool alongX = side == 'N' || side == 'S';
                    float at = side == 'N' ? r.y1 : side == 'S' ? r.y0 : side == 'E' ? r.x1 : r.x0, outSign = side == 'N' || side == 'E' ? 1f : -1f;
                    float lo = alongX ? r.x0 : r.y0, hi = alongX ? r.x1 : r.y1;
                    foreach (var (a, b) in Open(r, roofs, alongX, at, lo, hi))
                    {
                        float g = at + outSign * 0.068f, gz = zb - 0.012f;
                        Vector3 G(float along, float across, float z) => alongX ? PlanDoc.World(along, across, z) : PlanDoc.World(across, along, z);
                        metal.Gutter(G(a - (a <= lo + 0.001f ? 0.13f : 0f), g, gz), G(b + (b >= hi - 0.001f ? 0.13f : 0f), g, gz));
                        if (!alongX || b - a < 1.6f) continue;
                        // the downpipe: from the gutter's sole, back under the eaves to the wall, and down
                        float u = b - over - 0.3f, wall = at - outSign * (over - 0.055f);
                        float px = alongX ? u : wall, py = alongX ? wall : u;
                        float foot = 0f;
                        foreach (var room in d.rooms)
                        {
                            if (room.Outdoor) continue;
                            var st = d.storeys.FirstOrDefault(s => s.id == room.storey);
                            if (st == null || st.z >= topStoreyZ - 0.01f || d.Underground(st)) continue;
                            if (px > room.x0 - FT && px < room.x1 + FT && py > room.y0 - FT && py < room.y1 + FT) foot = Mathf.Max(foot, st.z + d.HeightOf(room) + 0.34f);
                        }
                        var path = new List<Vector3> { G(u, g, gz - 0.05f), G(u, g, gz - 0.16f), G(u, wall, gz - 0.5f), G(u, wall, foot + 0.2f), G(u, wall + outSign * 0.09f, foot + 0.07f) };
                        metal.Pipe(path, 0.034f);
                        // its brackets to the wall
                        for (float bz = gz - 0.9f; bz > foot + 0.5f; bz -= 1.5f) metal.Pipe(new[] { G(u - 0.06f, wall - outSign * 0.045f, bz), G(u + 0.06f, wall - outSign * 0.045f, bz) }, 0.016f, 4);
                    }
                }
            }
            metal.Make("Roof_gutters", parent, Leadwork());

            if (roofs.Count == 0) return;
            var big = roofs.OrderByDescending(r => (r.x1 - r.x0) * (r.y1 - r.y0)).First();
            float w = big.x1 - big.x0, dd = big.y1 - big.y0, half = Mathf.Min(w, dd) / 2, ridge = zb + Mathf.Min(half * RoofSteep, RoofTallest);
            // on the ridge, a quarter of the way along it (a roof that comes to a point has it just down from the point)
            float cx = w >= dd ? Mathf.Lerp(big.x0 + half, big.x1 - half, 0.25f) + (w - dd < 0.8f ? 0.7f : 0f) : big.x0 + half;
            float cy = w >= dd ? big.y0 + half : Mathf.Lerp(big.y0 + half, big.y1 - half, 0.25f) + (dd - w < 0.8f ? 0.7f : 0f);
            float sx = w >= dd ? 0.33f : 0.24f, sy = w >= dd ? 0.24f : 0.33f, up = ridge + 0.85f;
            var cb = new Boxes();
            cb.Add(cx - sx, cy - sy, zb, cx + sx, cy + sy, up);
            cb.Add(cx - sx - 0.03f, cy - sy - 0.03f, up - 0.27f, cx + sx + 0.03f, cy + sy + 0.03f, up - 0.18f);
            cb.Add(cx - sx - 0.055f, cy - sy - 0.055f, up - 0.18f, cx + sx + 0.055f, cy + sy + 0.055f, up - 0.09f);
            cb.Add(cx - sx - 0.02f, cy - sy - 0.02f, up, cx + sx + 0.02f, cy + sy + 0.02f, up + 0.05f, 1);      // the flaunching the pots stand in
            cb.Make("Roof_chimney", parent, true, brick, Stone());
            var pots = new Sweep();
            foreach (float o in new[] { -0.15f, 0.15f })
            {
                float ax = w >= dd ? cx + o : cx, ay = w >= dd ? cy : cy + o;
                pots.Pipe(new[] { PlanDoc.World(ax, ay, up + 0.03f), PlanDoc.World(ax, ay, up + 0.1f) }, 0.105f, 10);
                pots.Pipe(new[] { PlanDoc.World(ax, ay, up + 0.1f), PlanDoc.World(ax, ay, up + 0.36f) }, 0.085f, 10);
                pots.Pipe(new[] { PlanDoc.World(ax, ay, up + 0.36f), PlanDoc.World(ax, ay, up + 0.41f) }, 0.1f, 10);
            }
            pots.Make("Roof_chimney_pots", parent, PotClay());
        }
    }
}
