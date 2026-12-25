using UnityEngine;
using Together.Town;

namespace Together.World
{
    /// <summary>
    /// What a spot of the whole map is like for whoever lives on it or talks about it: how far the shore is, how high it
    /// stands, whether it is open country or a beach, what kind of country, and how to say it. The island goes by its plan,
    /// as it always did; the rest by the true ground.
    /// </summary>
    public static class Lie
    {
        /// <summary>Out on the big land (and its seas), past the island the town is planned on.</summary>
        public static bool Wild(Vector2 map) => BigLand.There && BigLand.Own(-map.x, -map.y) < 0.5f;
        static readonly float[] Rings = { 6f, 14f, 28f, 45f, 80f, 150f, 260f, 360f };
        /// <summary>Metres to the shore: over 0 on land, under 0 out at sea (out to 360 either way; a lake is land here).</summary>
        public static float Shore(Vector2 map)
        {
            if (!Wild(map)) return TownPlan.Shore(map); float x = -map.x, z = -map.y; bool dry = Dry(x, z);
            foreach (float r in Rings) for (int k = 0; k < 12; k++) { float a = k * Mathf.PI / 6f; if (Dry(x + Mathf.Cos(a) * r, z + Mathf.Sin(a) * r) != dry) return dry ? r : -r; }
            return dry ? 400f : -400f;
        }
        /// <summary>By the land's 8 m heights: quick, and near enough for a shore.</summary>
        static bool Dry(float x, float z)
        {
            float u = Mathf.Clamp((x - BigLand.X0) / BigLand.Cell, 0, BigLand.N - 1.001f), v = Mathf.Clamp((z - BigLand.Z0) / BigLand.Cell, 0, BigLand.N - 1.001f); int i = (int)u, j = (int)v; float fu = u - i, fv = v - j;
            return Mathf.Lerp(Mathf.Lerp(BigLand.Node(i, j), BigLand.Node(i + 1, j), fu), Mathf.Lerp(BigLand.Node(i, j + 1), BigLand.Node(i + 1, j + 1), fu), fv) > TownPlan.Sea;
        }
        /// <summary>Open country, 0 to 1.</summary>
        public static float Country(Vector2 map) => Wild(map) ? 1f : TownPlan.Country(map);
        /// <summary>How much of a hill it stands on, in metres.</summary>
        public static float Hill(Vector2 map) => Wild(map) ? Mathf.Max(0, BigLand.At(-map.x, -map.y) - 24f) : TownPlan.Hill(map);
        /// <summary>A sand beach, if the shore is near (1) or not (0).</summary>
        public static bool Beach(Vector2 map) => Wild(map) ? BigLand.CoverAt(-map.x, -map.y).z > 0.4f : TownPlan.Beach(map) > 0.5f;
        /// <summary>The kind of country (the island: city).</summary>
        public static BigLand.Kind Kind(Vector2 map) => Wild(map) ? BigLand.KindOf(-map.x, -map.y) : BigLand.Kind.city;

        /// <summary>Where a spot of the big land is, in words ("in the woods, by the Warm Water"); null on the island.</summary>
        public static string Words(Vector2 map)
        {
            if (SeaLines.PierAt(-map) is SeaLines.Pier pier) return "on the ferry's pier at " + pier.stop; if (!Wild(map)) return null; float x = -map.x, z = -map.y; float h = BigLand.At(x, z);
            var lake = BigLand.LakeAt(x, z); if (lake != null && lake.y > h) return "on " + (string.IsNullOrEmpty(lake.name) ? "a lake" : lake.name) + ", " + Country(Kind(map), h);
            if (h < TownPlan.Sea && !BigLand.RiverAt(x, z, out _, out _, out _)) return Shore(map) > -60f ? "in the sea just off the shore" : "out at sea";
            string where = Country(Kind(map), h);
            if (BigLand.RiverAt(x, z, out _, out _, out string river)) return "in " + (string.IsNullOrEmpty(river) ? "a river" : river) + ", " + where;
            if (Shore(map) < 40f) return (Beach(map) ? "on a beach, " : "on the shore, ") + where;
            if (BigLand.RoadOut(x, z) < 1.5f) return "on the road, " + where; if (BigLand.TrailOut(x, z) < 1f) return "on a trail, " + where;
            if (BigLand.RiverOut(x, z) < 20f) return "by a river, " + where;
            return where;
        }
        static string Country(BigLand.Kind k, float h)
        {
            switch (k)
            {
                case BigLand.Kind.farm: return "in the farm country"; case BigLand.Kind.moor: return "up on the moor"; case BigLand.Kind.frost: return h > 300f ? "high in the snowy mountains" : "in the snow country"; case BigLand.Kind.canyon: return "in the red canyon country";
                case BigLand.Kind.dunes: return "out in the sand dunes"; case BigLand.Kind.savanna: return "on the dry grassland"; case BigLand.Kind.jungle: return "in the jungle"; case BigLand.Kind.wood: return "in the deep woods"; case BigLand.Kind.marsh: return "in the marshes";
                case BigLand.Kind.fire: return h > 200f ? "up on the fire mountain" : "on the black land under the fire mountain"; case BigLand.Kind.isle: return "on one of the small islands"; default: return "in the country outside the city";
            }
        }
    }
}
