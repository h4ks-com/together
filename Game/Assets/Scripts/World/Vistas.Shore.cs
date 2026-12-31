using System;
using Together.Town;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// What lies and grows at the foot of the grass and along the water's edge: clover in flower with daisies and plantain among it (where the grass itself gives way to
    /// clover: Grass.cs, Kinds); on the beaches the line of weed the last tide left, shells, pebbles, driftwood, marram and sea pinks up where the sand is dry; at the lakes
    /// stones and reeds. It goes into the meadow's own beds (Meadow.Dig), on the meadow's own threads; the same in the same place every time.
    /// </summary>
    public static partial class Vistas
    {
        static Soil _under;
        /// <summary>On the game's own thread, before the first square is asked for.</summary>
        internal static void LookUnder() { if (_under == null && Town.Town.One != null) _under = new Soil { town = Town.Town.One, home = Shader.GetGlobalVector("_TgHomeLand") }; }

        /// <summary>One kind out of Blossoms: its first shape and how many there are.</summary>
        readonly struct Lot { readonly int first, many; public Lot(string kind) { first = Blossoms.Shapes(kind, out many); } public bool There => first >= 0; public int Of(float luck) => first + Mathf.Min(many - 1, (int)(luck * many)); }
        static float Stp(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }

        /// <summary>All of that in one square of the meadow (on another thread).</summary>
        internal static void Underfoot(GroundField F, float x0, float z0, float wide, float reach, Blossoms.Sowing into)
        {
            // (what the square is like, by nine spots of it: most have neither beach nor lake)
            float low = 1e9f, high = -1e9f, sand = 0; bool lake = false, city = false, land = false;
            for (int j = 0; j <= 2; j++) for (int i = 0; i <= 2; i++) { float x = x0 + wide * 0.5f * i, z = z0 + wide * 0.5f * j; bool own = BigLand.Own(x, z) > 0.5f; city |= own; land |= !own; float y = own ? Rail.GroundAt(x, z) : F.At(x, z); low = Mathf.Min(low, y); high = Mathf.Max(high, y); sand = Mathf.Max(sand, own ? y < TownPlan.Sea + 2.5f ? 1 : 0 : BigLand.CoverAt(x, z).z); lake |= !own && BigLand.LakeAt(x, z) != null; }
            if (high < TownPlan.Sea) return; if (city && _under == null) city = false;
            if (low < TownPlan.Sea + 5f && sand > 0.25f) Beach(F, x0, z0, wide, reach, city, into); if (lake && land) Lakeside(F, x0, z0, wide, reach, into); if ((high > TownPlan.Sea + 0.8f || city && TownPlan.Inland(new Vector2(-x0 - wide / 2, -z0 - wide / 2))) && _under != null) { Clover(F, x0, z0, wide, into); if (city) CityMeadow(F, x0, z0, wide, into); }
        }

        static void Put(Blossoms.Sowing into, GroundField F, bool city, int shape, float x, float y, float z, float yaw, float size, float rank, float luck, float reach)
        {
            const float e = 0.6f; float H(float a, float b) => city ? Rail.GroundAt(a, b) : F.At(a, b); float sx = (H(x + e, z) - H(x - e, z)) / (2 * e), sz = (H(x, z + e) - H(x, z - e)) / (2 * e);
            into.Add(shape, new Vector3(x, y - 0.008f, z), yaw, size, rank, luck, new Color32(255, 255, 255, 255), 0.93f + 0.14f * luck, Mathf.Clamp(sx, -1.2f, 1.2f), Mathf.Clamp(sz, -1.2f, 1.2f), reach);
        }

        // ---- the city's own meadows: the drifts its grass is colored in (Grass.cs, Petals: the same noise), as real flowers
        /// <summary>How many of them stand on a square meter where a drift is thickest.</summary>
        const float CityThick = 1.15f;
        /// <summary>How thick a drift stands at a spot of the city's land (0 to 1), of which flower, in which color.</summary>
        static float CityPetals(float x, float z, out string plant, out Color32 tint)
        {
            plant = "daisies"; tint = new Color32(255, 255, 255, 255); var h = _under.home; float px = -x, pz = -z, free = Mathf.Clamp01(Mathf.Max(Mathf.Max(h.x - px, px - h.z), Mathf.Max(h.y - pz, pz - h.w)) / 40f), own = TownGreen.HomeBloom(new Vector2(px, pz), out int ours); if (own > 0.04f || free <= 0) { Paint(ours, ref plant, ref own, ref tint); return own; }      // (round the home street they are laid out by hand: TownGreen.HomeLand)
            float u = x * 0.8645f + z * 0.5026f + 9 * BigLand.Noise(x / 30f, z / 30f, 991), v = -x * 0.5026f + z * 0.8645f + 9 * BigLand.Noise(x / 30f, z / 30f, 992), best = 0; int which = 0; for (int q = 0; q < 6; q++) { float s = Stp(0.20f, 0.66f, BigLand.Noise(u / 52f + 3.7f * q, v / 19f, 1000 + (uint)q) + 0.34f * BigLand.Noise(u / 13f, v / 6f, 1010 + (uint)q)); if (s > best) { best = s; which = q; } }
            Paint(which, ref plant, ref best, ref tint); return best * free;
        }
        static void Paint(int which, ref string plant, ref float best, ref Color32 tint)
        {
            switch (which) { case 1: plant = "buttercups"; break; case 2: plant = "poppies"; best *= 0.7f; break; case 3: plant = "cornflowers"; break; case 4: plant = "lupins"; best *= 0.35f; tint = new Color32(0xf3, 0xa4, 0xde, 255); break; case 5: plant = "lupins"; best *= 0.35f; tint = new Color32(0xb7, 0x9f, 0xf8, 255); break; }
        }
        static void CityMeadow(GroundField F, float x0, float z0, float wide, Blossoms.Sowing into)
        {
            const float Step = 0.62f; int n = Mathf.CeilToInt(wide / Step) + 1, i0 = Mathf.FloorToInt(x0 / Step), j0 = Mathf.FloorToInt(z0 / Step);
            for (int j = 0; j < n; j++) for (int i = 0; i < n; i++)
            {
                int gi = i0 + i, gj = j0 + j; float R(uint k) => Flora.Rnd(gi, gj, k); float x = (gi + R(841)) * Step, z = (gj + R(842)) * Step; if (x < x0 || z < z0 || x >= x0 + wide || z >= z0 + wide) continue; float dice = R(843) / (CityThick * Step * Step); if (dice >= 1 || BigLand.Own(x, z) <= 0.5f) continue; float p = CityPetals(x, z, out string plant, out var tint); if (dice > p || !_under.Free(x, z, 0.2f, out float y)) continue;
                int first = Blossoms.Shapes(plant, out int many); if (first < 0) continue; const float e = 0.6f; float sx = (Rail.GroundAt(x + e, z) - Rail.GroundAt(x - e, z)) / (2 * e), sz = (Rail.GroundAt(x, z + e) - Rail.GroundAt(x, z - e)) / (2 * e), luck = R(844);
                into.Add(first + Mathf.Min(many - 1, (int)(R(845) * many)), new Vector3(x, y - 0.01f, z), R(846) * 6.2832f, Mathf.Lerp(0.66f, 1.08f, R(847)), R(848), luck, tint, 0.93f + 0.14f * luck, Mathf.Clamp(sx, -1.2f, 1.2f), Mathf.Clamp(sz, -1.2f, 1.2f), 58f);
            }
        }

        // ---- clover, and what grows with it
        /// <summary>How much of the grass is clover at a spot (Grass.cs, Kinds: the same noise).</summary>
        static float CloverAt(float x, float z) => Stp(0.16f, 0.40f, BigLand.Noise(x / 14f, z / 14f, 951) + 0.30f * BigLand.Noise(x / 4.5f, z / 4.5f, 952));
        /// <summary>How thick the marram stands so high over the sea.</summary>
        static float Dune(float x, float z, float up) => Stp(-0.02f, 0.40f, BigLand.Noise(x / 11f, z / 11f, 5866) + 0.45f * BigLand.Noise(x / 3.4f, z / 3.4f, 5867)) * Stp(1.25f, 2.0f, up);
        static void Clover(GroundField F, float x0, float z0, float wide, Blossoms.Sowing into)
        {
            var clover = new Lot("clover"); var daisy = new Lot("daisies"); var plantain = new Lot("plantain"); if (!clover.There) return; const float Step = 0.44f; int n = Mathf.CeilToInt(wide / Step) + 1, i0 = Mathf.FloorToInt(x0 / Step), j0 = Mathf.FloorToInt(z0 / Step); var w = new float[BigLand.Kinds];
            for (int j = 0; j < n; j++) for (int i = 0; i < n; i++)
            {
                int gi = i0 + i, gj = j0 + j; float R(uint k) => Flora.Rnd(gi, gj, k); float x = (gi + R(851)) * Step, z = (gj + R(852)) * Step; if (x < x0 || z < z0 || x >= x0 + wide || z >= z0 + wide) continue; float dice = R(853); if (dice > 0.46f) continue;
                // (the grass asks the same noise where it is clover)
                float c = CloverAt(x, z); if (c < 0.05f || dice > 0.46f * c) continue; bool own = BigLand.Own(x, z) > 0.5f;
                if (!own) { BigLand.Shares(x, z, w); float good = w[(int)BigLand.Kind.farm] + w[(int)BigLand.Kind.city] + 0.8f * w[(int)BigLand.Kind.isle] + 0.4f * w[(int)BigLand.Kind.marsh]; if (R(854) > good) continue; var cover = BigLand.CoverAt(x, z); if (cover.x > 0.1f || cover.z > 0.3f || cover.w > 0.5f) continue; }
                if (!_under.Free(x, z, 0.15f, out float y)) continue; if (!own) y = F.At(x, z);
                // (each kind keeps to its own spots of a meter or two)
                float a = BigLand.Noise(x / 2.3f, z / 2.3f, 5851), b = BigLand.Noise(x / 3.1f, z / 3.1f, 5852), pick = R(855); bool isDaisy = daisy.There && pick < 0.10f + 0.55f * Stp(0.05f, 0.40f, a), isPlant = !isDaisy && plantain.There && pick < 0.12f + 0.55f * Stp(0.10f, 0.45f, b);
                float luck = R(856); if (isDaisy) Put(into, F, own, daisy.Of(R(857)), x, y, z, R(858) * 6.2832f, Mathf.Lerp(0.36f, 0.56f, R(859)), R(860), luck, 46f);
                else if (isPlant) Put(into, F, own, plantain.Of(R(857)), x, y, z, R(858) * 6.2832f, Mathf.Lerp(0.70f, 1.15f, R(859)), R(860), luck, 34f);
                else Put(into, F, own, clover.Of(R(857)), x, y, z, R(858) * 6.2832f, Mathf.Lerp(0.85f, 1.30f, R(859)), R(860), luck, 38f);
            }
        }

        // ---- a beach
        static bool Bare(float x, float z, out float y, out float sand, GroundField F)
        {
            y = 0; sand = 0; if (Holds(x, z, -0.6f) || Rail.Near(x, z, 6f) || Shrines.On(x, z, -0.3f)) return false; if (BigLand.Lined(x, z) && (BigLand.RoadOut(x, z) < 0.5f || BigLand.TrailOut(x, z) < 0.1f || BigLand.RiverOut(x, z) < 0.4f || BigLand.UnderBridge(x, z, 0.4f))) return false;
            if (BigLand.Own(x, z) <= 0.5f) { if (BigLand.InTown(x, z, 0.3f)) return false; y = F.At(x, z); sand = BigLand.CoverAt(x, z).z; return sand > 0.2f; }
            // (the city's own sand, as its picture has it: Soil.Free)
            var town = _under.town; if (town == null || town.Land == null) return false; var p = new Vector2(-x, -z); y = town.Land.At(p); if (y > TownPlan.Sea + 2.6f) return false; var sc = TownLand.MapScale; int mx = (int)((p.x - TownPlan.X0) / sc.x), my = (int)((p.y - TownPlan.Y0) / sc.y); if (mx < 0 || my < 0 || mx >= TownLand.MW || my >= TownLand.MH) return false;
            var c = town.Land.map[my * TownLand.MW + mx]; float In(byte b) => (b / 255f - 0.5f) * 16f; if (In(c.b) < 0.5f || In(c.r) > -0.4f || In(c.g) > -0.4f) return false; if (town.Plan.At(p, 0.8f) != null) return false; foreach (var q in town.Plan.pads) if (q.Out(p) < 0.6f) return false; sand = 1; return true;
        }
        static void Beach(GroundField F, float x0, float z0, float wide, float reach, bool city, Blossoms.Sowing into)
        {
            Lot weed = new Lot("seaweed"), shell = new Lot("shells"), stones = new Lot("pebbles"), wood = new Lot("driftwood"), marram = new Lot("marram"), pink = new Lot("thrift"); if (!weed.There) return; const float Step = 0.62f; int n = Mathf.CeilToInt(wide / Step) + 1, i0 = Mathf.FloorToInt(x0 / Step), j0 = Mathf.FloorToInt(z0 / Step);
            for (int j = 0; j < n; j++) for (int i = 0; i < n; i++)
            {
                int gi = i0 + i, gj = j0 + j; float R(uint k) => Flora.Rnd(gi, gj, k); float x = (gi + R(861)) * Step, z = (gj + R(862)) * Step; if (x < x0 || z < z0 || x >= x0 + wide || z >= z0 + wide) continue; bool own = BigLand.Own(x, z) > 0.5f; if (own && !city) continue;
                float y = own ? Rail.GroundAt(x, z) : F.At(x, z), up = y - TownPlan.Sea; if (up < 0.10f || up > 7f || !Bare(x, z, out y, out float sand, F)) continue; up = y - TownPlan.Sea;
                float H(float a, float b) => own ? Rail.GroundAt(a, b) : F.At(a, b); float gx = H(x + 1, z) - H(x - 1, z), gz = H(x, z + 1) - H(x, z - 1), rise = Mathf.Max(Mathf.Sqrt(gx * gx + gz * gz) / 2, 0.012f), along = Mathf.Atan2(-gx, -gz) + 1.5708f + (R(863) < 0.5f ? 3.1416f : 0); if (rise > 0.75f) continue;
                // the two lines of the last tides, wandering, broken here and there: how many meters it is to the nearer one
                float wander = 0.10f * BigLand.Noise(x / 9f, z / 9f, 5861) + 0.05f * BigLand.Noise(x / 2.7f, z / 2.7f, 5862), l1 = Mathf.Abs(up - 0.52f - wander) / rise, l2 = Mathf.Abs(up - 0.88f - wander * 1.4f) / rise, whole = Stp(-0.35f, 0.10f, BigLand.Noise(x / 13f, z / 13f, 5863)), old = Stp(0.0f, 0.35f, BigLand.Noise(x / 17f, z / 17f, 5864));
                float line = Mathf.Max((1 - Stp(0.20f, 0.95f, l1)) * whole, (1 - Stp(0.15f, 0.75f, l2)) * old * 0.8f), dice = R(864), kind = R(865), size = R(866), yaw = R(867) * 6.2832f, rank = R(868), luck = R(869); float bank = Stp(0.02f, 0.45f, BigLand.Noise(x / 6.5f, z / 6.5f, 5865)) * (1 - Stp(1.0f, 1.9f, up));
                if (dice < 0.62f * line) { if (kind < 0.80f) Put(into, F, own, weed.Of(luck), x, y, z, along + (R(870) - 0.5f) * 0.9f, Mathf.Lerp(0.65f, 1.25f, size), rank * 0.7f, luck, reach); else if (kind < 0.93f) Put(into, F, own, shell.Of(luck), x, y, z, yaw, Mathf.Lerp(0.8f, 1.2f, size), rank, luck, 36f); else Put(into, F, own, stones.Of(luck), x, y, z, yaw, Mathf.Lerp(0.6f, 1f, size), rank, luck, 44f); continue; }
                dice = R(871); if (up < 2.6f && dice < 0.030f + 0.36f * bank) { if (kind < 0.62f) Put(into, F, own, stones.Of(luck), x, y, z, yaw, Mathf.Lerp(0.55f, 1.25f, size), rank * 0.9f, luck, 50f); else Put(into, F, own, shell.Of(luck), x, y, z, yaw, Mathf.Lerp(0.75f, 1.2f, size), rank, luck, 36f); continue; }
                if (up > 0.45f && up < 2.2f && R(872) < 0.0045f) { Put(into, F, own, wood.Of(luck), x, y, z, along + (R(870) - 0.5f) * 1.6f, Mathf.Lerp(0.75f, 1.55f, size), rank * 0.2f, luck, reach); continue; }
                // where no wave comes: marram in clumps that grow into one another, sea pinks between them (none on the city's own beach, which is raked)
                if (own || up < 1.25f) continue; float dune = Dune(x, z, up); if (R(873) < 0.34f * dune) { Put(into, F, own, marram.Of(luck), x, y, z, yaw, Mathf.Lerp(0.60f, 1.15f, size) * Mathf.Lerp(0.7f, 1f, dune), rank * 0.8f, luck, reach); continue; }
                float tuft = Stp(0.18f, 0.45f, BigLand.Noise(x / 4.3f, z / 4.3f, 5868)) * Stp(1.3f, 2.1f, up) * (1 - Stp(0.75f, 1f, sand) * 0.6f); if (pink.There && R(874) < 0.28f * tuft) Put(into, F, own, pink.Of(luck), x, y, z, yaw, Mathf.Lerp(0.75f, 1.25f, size), rank, luck, 55f);
            }
        }

        // ---- a lake's shore: up to the water and a hand's breadth into it
        static void Lakeside(GroundField F, float x0, float z0, float wide, float reach, Blossoms.Sowing into)
        {
            Lot stones = new Lot("lakestones"), small = new Lot("pebbles"), reed = new Lot("reeds"), mace = new Lot("bulrush"), iris = new Lot("iris"); if (!stones.There) return; const float Step = 0.70f; int n = Mathf.CeilToInt(wide / Step) + 1, i0 = Mathf.FloorToInt(x0 / Step), j0 = Mathf.FloorToInt(z0 / Step); var w = new float[BigLand.Kinds];
            for (int j = 0; j < n; j++) for (int i = 0; i < n; i++)
            {
                int gi = i0 + i, gj = j0 + j; float R(uint k) => Flora.Rnd(gi, gj, k); float x = (gi + R(881)) * Step, z = (gj + R(882)) * Step; if (x < x0 || z < z0 || x >= x0 + wide || z >= z0 + wide || BigLand.Own(x, z) > 0.5f) continue; var lake = BigLand.LakeAt(x, z); if (lake == null) continue; float y = F.At(x, z), over = lake.y - y; if (over < -1.3f || over > 0.50f) continue;
                if (BigLand.InTown(x, z, 0.3f) || Holds(x, z, -0.6f) || Rail.Near(x, z, 6f) || Shrines.On(x, z, -0.3f) || BigLand.Lined(x, z) && (BigLand.RoadOut(x, z) < 0.6f || BigLand.TrailOut(x, z) < 0.3f || BigLand.UnderBridge(x, z, 0.8f))) continue;
                BigLand.Shares(x, z, w); float cold = Mathf.Clamp01(w[(int)BigLand.Kind.frost] * 1.6f), dry = Mathf.Clamp01(w[(int)BigLand.Kind.dunes] + w[(int)BigLand.Kind.canyon]); float luck = R(883), size = R(884), yaw = R(885) * 6.2832f, rank = R(886);
                // reeds stand together in long beds with open shore between them; the taller the wetter their feet are
                float bed = Stp(0.10f, 0.42f, BigLand.Noise(x / 15f, z / 15f, 5881) + 0.35f * BigLand.Noise(x / 4f, z / 4f, 5882)) * Stp(-0.38f, -0.05f, over) * (1 - cold) * (1 - 0.6f * dry); if (reed.There && R(887) < 0.62f * bed) { float other = BigLand.Noise(x / 7f, z / 7f, 5883); var lot = iris.There && over < 0.10f && other > 0.28f ? iris : mace.There && other < -0.12f ? mace : reed; Put(into, F, false, lot.Of(luck), x, y, z, yaw, Mathf.Lerp(0.62f, 1.05f, size) * Mathf.Lerp(0.72f, 1f, Stp(-0.35f, 0.15f, over)), rank * 0.75f, luck, reach); continue; }
                float heap = Stp(-0.12f, 0.35f, BigLand.Noise(x / 5.5f, z / 5.5f, 5884)) * (1 - Stp(0.45f, 1.25f, -over)); if (R(888) < 0.10f * heap + 0.012f) { Put(into, F, false, stones.Of(luck), x, y - 0.03f, z, yaw, Mathf.Lerp(0.55f, 1.35f, size * size), rank * 0.6f, luck, reach); continue; }
                if (small.There && R(889) < (0.40f * heap + 0.10f) * Stp(-0.60f, -0.15f, over) * (1 - bed)) Put(into, F, false, small.Of(luck), x, y, z, yaw, Mathf.Lerp(0.6f, 1.3f, size), rank, luck, 46f);
            }
        }
    }
}
