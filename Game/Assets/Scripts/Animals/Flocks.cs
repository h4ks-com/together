using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Net;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.Animals
{
    /// <summary>
    /// Birds in the sky, to fly past: starlings in a band (and in their hundreds at dusk, a murmuration), geese in a V,
    /// gulls wheeling over the shore, swallows darting over the ponds, pigeons circling over the roofs, crows crossing
    /// (and streaming home to roost at dusk), a buzzard turning high over the hills.
    ///
    /// Where every bird is comes from the clock all the games share and nothing else, so everyone sees the same bird in
    /// the same place with nothing sent. They part round whoever flies into them. They are drawn many at once: near, the
    /// real model with its wings at one of eight points of a beat; far off, a few flat shapes in its colours.
    /// </summary>
    public class Flocks : MonoBehaviour
    {
        public static Flocks One { get; private set; }

        public class Kind
        {
            public string id, name, model, shape;
            public int min, max;
            /// <summary>Metres a second; wing beats a second; how much of the time it glides; metres over the roofs, lowest and highest.</summary>
            public float speed, flap, glide, lo, hi;
            /// <summary>How far off it is still drawn; how wide the flock is; how many seconds long; how big its round is.</summary>
            public float far, spread, lag, loopLo, loopHi;
            public bool day = true, dusk = true;
            /// <summary>The noise one of them makes as they go (a sound's name), and seconds between, somewhere in the flock.</summary>
            public string call; public float callEvery = 6f;
            internal Species like; internal Mesh[] near = new Mesh[Poses], low = new Mesh[Poses]; internal int baked; internal Vector3 mid; internal float span = 0.5f, length = 0.25f;
            internal Matrix4x4[][] a = new Matrix4x4[Poses][], b = new Matrix4x4[Poses][]; internal int[] na = new int[Poses], nb = new int[Poses];
            public bool Made => baked >= Poses;
        }

        public class Flock
        {
            public Kind kind; public int seed, count; public string where;
            /// <summary>The middle of where it flies, and the height its birds' own heights are counted from.</summary>
            public Vector3 at; public float y;
            internal float R, rate, dir, ph0, ph1, ph2, wave, reach, shown; internal bool low;
            public bool Shown => shown > 0.01f;
            internal long slot = long.MinValue; internal double callAt; internal bool called;
            /// <summary>How many times one of its birds has called (for tests).</summary>
            public int Said { get; internal set; }
        }

        const int Poses = 13;                        // 0: wings held out, gliding; 1 to 12: round one beat
        const float Span = 2048f, W = 2f * Mathf.PI / Span;      // every turning here comes round in a whole number of these: the clock can wrap
        public static readonly List<Kind> Kinds = new List<Kind>
        {
            new Kind { id = "starlings", call = "starling", callEvery = 3.5f, name = "starlings", model = "animal_starling", shape = "band", min = 18, max = 40, speed = 13f, flap = 11f, glide = 0.1f, lo = 14f, hi = 30f, far = 420f, spread = 5f, lag = 1.6f, loopLo = 50f, loopHi = 110f, dusk = false },
            new Kind { id = "murmuration", call = "starling", callEvery = 1.2f, name = "starlings, hundreds of them, turning as one before they roost", model = "animal_starling", shape = "murmur", min = 240, max = 320, speed = 13f, flap = 11f, glide = 0.1f, lo = 42f, hi = 78f, far = 900f, spread = 13f, lag = 6.5f, day = false },
            new Kind { id = "geese", call = "honk", callEvery = 1.6f, name = "geese in a V", model = "animal_goose", shape = "vee", min = 7, max = 15, speed = 16f, flap = 3.6f, glide = 0f, lo = 0f, hi = 0f, far = 1200f, spread = 1.7f, loopLo = 350f, loopHi = 650f },
            new Kind { id = "gulls", call = "gull", callEvery = 5f, name = "gulls", model = "animal_gull", shape = "wheel", min = 5, max = 11, speed = 9f, flap = 3f, glide = 0.8f, lo = 10f, hi = 55f, far = 800f, spread = 45f },
            new Kind { id = "swallows", call = "twitter", callEvery = 5f, name = "swallows", model = "animal_swallow", shape = "dart", min = 5, max = 12, speed = 11f, flap = 9f, glide = 0.45f, lo = 0.7f, hi = 7f, far = 320f, spread = 11f },
            new Kind { id = "pigeons", name = "pigeons", model = "animal_pigeon", shape = "band", min = 12, max = 28, speed = 15f, flap = 7f, glide = 0.15f, lo = 8f, hi = 18f, far = 520f, spread = 3.5f, lag = 1f, loopLo = 35f, loopHi = 70f, dusk = false },
            new Kind { id = "crows", call = "caw", callEvery = 12f, name = "crows", model = "animal_crow", shape = "band", min = 3, max = 7, speed = 10f, flap = 4.2f, glide = 0.1f, lo = 12f, hi = 30f, far = 600f, spread = 7f, lag = 2.5f, loopLo = 80f, loopHi = 160f, dusk = false },
            new Kind { id = "roost", call = "caw", callEvery = 2f, name = "crows on their way to roost", model = "animal_crow", shape = "band", min = 25, max = 45, speed = 10f, flap = 4.2f, glide = 0.1f, lo = 14f, hi = 34f, far = 800f, spread = 12f, lag = 14f, loopLo = 180f, loopHi = 300f, day = false },
            new Kind { id = "buzzard", call = "mew", callEvery = 18f, name = "a buzzard", model = "animal_buzzard", shape = "wheel", min = 1, max = 2, speed = 8f, flap = 2.4f, glide = 0.96f, lo = 55f, hi = 130f, far = 1100f, spread = 60f, dusk = false },
        };
        public static Kind KindOf(string id) => Kinds.Find(k => k.id == id);

        public readonly List<Flock> All = new List<Flock>();
        public bool Laid { get; private set; }
        Material _mat; float _readyAt = -1f;

        void Awake() { One = this; }

        // ------------------------------------------------------------------ numbers that are the same in every game

        static float H(int a, int b, int c)
        {
            unchecked { uint h = (uint)a * 374761393u + (uint)b * 668265263u + (uint)c * 2246822519u; h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16; return (h & 0xffffff) / 16777216f; }
        }
        /// <summary>A rate of turning, made to come round in a whole number of the clock's spans.</summary>
        static float Q(float radiansASecond) => Mathf.Max(1f, Mathf.Round(Mathf.Abs(radiansASecond) / W)) * W * (radiansASecond < 0 ? -1f : 1f);
        /// <summary>The clock every game shares, in seconds, wrapped (a float can't hold a year of seconds finely enough).</summary>
        /// <summary>For a test: every flock calls at each of its moments (in play it takes one in ten: Calls.Rare).</summary>
        public static bool Chatty;
        public static float Clock => (float)(Together.Fly.Craft.Now % Span);

        static float Ground(Vector2 map) => Mathf.Max(Together.Town.TownLand.Bare(map), Together.Town.TownPlan.Sea);

        // ------------------------------------------------------------------ where the flocks are

        void Lay()
        {
            Laid = true; All.Clear();
            var rnd = new System.Random(20261222); int n = 0;
            var plan = Together.Town.Town.One != null ? Together.Town.Town.One.Plan : null;
            Flock Add(string kind, Vector2 map, string where, float reach = -1f)
            {
                var k = KindOf(kind); int seed = 7001 + 131 * n++;
                var f = new Flock { kind = k, seed = seed, where = where, count = k.min + (int)(H(seed, 0, 1) * (k.max - k.min + 1)) };
                f.R = Mathf.Lerp(k.loopLo, k.loopHi, H(seed, 0, 2)); f.dir = H(seed, 0, 3) < 0.5f ? 1f : -1f;
                f.rate = f.R > 1f ? Q(k.speed / f.R) : W; f.ph0 = H(seed, 0, 4) * 6.2832f; f.ph1 = H(seed, 0, 5) * 6.2832f; f.ph2 = H(seed, 0, 6) * 6.2832f;
                f.reach = reach > 0 ? reach : k.shape == "murmur" ? 150f : k.shape == "wheel" ? k.spread + 70f : k.shape == "dart" ? k.spread * 2f + 8f : f.R * 1.25f + k.spread;
                f.wave = k.shape == "vee" ? 12f : (k.hi - k.lo) * 0.5f;
                f.at = PlanDoc.World(map.x, map.y, 0); f.at.y = 0;
                // the height its birds are counted from: clear of the ground and trees, and of every roof under where it flies
                float top = -99f, land = 0f;
                for (int i = 0; i < 17; i++)
                {
                    float a = i * Mathf.PI / 8f, r = i == 16 ? 0f : i % 2 == 0 ? f.reach : f.reach * 0.55f; var p = map + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                    float g = Ground(p); top = Mathf.Max(top, g); if (Together.World.Lie.Shore(p) > 0) land = 1f;
                }
                // (over the big land's hills and mountains: looked at all the way round and across, every sixty metres or so)
                if (Together.World.BigLand.There)
                    for (float r = 0; r <= f.reach + 60f; r += 60f) for (float a = 0, n1 = Mathf.Max(1, Mathf.Ceil(r * 6.2832f / 60f)); a < n1; a++) { var p = map + new Vector2(Mathf.Cos(a / n1 * 6.2832f), Mathf.Sin(a / n1 * 6.2832f)) * r; if (Together.World.Lie.Wild(p)) top = Mathf.Max(top, Ground(p)); }
                if (k.shape == "dart") { f.y = top; f.low = true; }      // (over the highest ground they cross: lower still over the water)
                else if (k.shape == "vee") f.y = Mathf.Max(140f, top + 70f) + 30f * H(seed, 0, 7);
                else
                {
                    f.y = top + land * 14f;
                    if (plan != null) foreach (var b in plan.buildings) if ((b.Centre - map).sqrMagnitude < (f.reach + 30f) * (f.reach + 30f)) f.y = Mathf.Max(f.y, Ground(b.Centre) + b.Height + 4f);
                    var keep = Together.Town.TownPlan.Keep;
                    if (map.x > keep.x0 - f.reach - 40f && map.x < keep.x1 + f.reach + 40f && map.y > keep.y0 - f.reach - 40f && map.y < keep.y1 + f.reach + 40f) f.y = Mathf.Max(f.y, Together.Town.TownPlan.Street + 24f);
                }
                All.Add(f); return f;
            }

            // across the whole map, a place every 320 m: what flies there goes by what is under it
            for (float gx = Together.Town.TownPlan.X0 + 160f; gx < Together.Town.TownPlan.X1; gx += 320f)
                for (float gy = Together.Town.TownPlan.Y0 + 160f; gy < Together.Town.TownPlan.Y1; gy += 320f)
                {
                    var p = new Vector2(gx + ((float)rnd.NextDouble() - 0.5f) * 200f, gy + ((float)rnd.NextDouble() - 0.5f) * 200f);
                    double gulls = rnd.NextDouble(), buzzard = rnd.NextDouble(), crows = rnd.NextDouble(), starlings = rnd.NextDouble(), pigeons = rnd.NextDouble();
                    if (Together.World.Lie.Wild(p)) continue;      // (the big land's own, below)
                    float shore = Together.Town.TownPlan.Shore(p), country = Together.Town.TownPlan.Country(p), hill = Together.Town.TownPlan.Hill(p);
                    if (shore < -350f) continue;      // (far out to sea: nothing)
                    if (shore < -15f) { if (gulls < 0.55) Add("gulls", p, "over the sea"); continue; }
                    if (Together.Town.TownPlan.Beach(p) > 0.5f && shore < 80f) { if (gulls < 0.85) Add("gulls", p, "over the beach"); continue; }
                    if (hill > 12f) { if (buzzard < 0.5) Add("buzzard", p, "over the hills"); if (crows < 0.4) Add("crows", p, "over the hills"); continue; }
                    if (country > 0.5f)
                    {
                        if (starlings < 0.5) Add("starlings", p, "over the fields"); if (buzzard < 0.2) Add("buzzard", p, "over the fields"); if (crows < 0.35) Add("crows", p, "over the fields");
                        continue;
                    }
                    if (pigeons < 0.6) Add("pigeons", p, "over the roofs"); if (starlings < 0.35) Add("starlings", p, "over the town");
                    if (crows < 0.25) Add("crows", p, "over the town"); if (gulls < 0.15) Add("gulls", p, "over the town");
                }
            // out on the big land, a place every 480 m, by its kind of country
            if (Together.World.BigLand.There)
            {
                var far = new System.Random(20261225);
                for (float gx = Together.World.BigLand.OldX + 240f; gx < Together.World.BigLand.OldX + Together.World.BigLand.OldSize; gx += 480f)
                    for (float gz = Together.World.BigLand.OldZ + 240f; gz < Together.World.BigLand.OldZ + Together.World.BigLand.OldSize; gz += 480f)
                    {
                        var p = new Vector2(-(gx + ((float)far.NextDouble() - 0.5f) * 300f), -(gz + ((float)far.NextDouble() - 0.5f) * 300f)); double a = far.NextDouble(), b = far.NextDouble(), c = far.NextDouble();
                        if (!Together.World.Lie.Wild(p)) continue; float shore = Together.World.Lie.Shore(p); if (shore < -350f) continue; var k = Together.World.Lie.Kind(p);
                        if (shore < -15f) { if (a < 0.45) Add("gulls", p, "over the sea"); continue; }
                        if (shore < 80f) { if (a < 0.7) Add("gulls", p, "over the shore"); continue; }
                        switch (k)
                        {
                            case Together.World.BigLand.Kind.farm: case Together.World.BigLand.Kind.city: if (a < 0.45) Add("starlings", p, "over the fields"); if (b < 0.35) Add("crows", p, "over the fields"); if (c < 0.2) Add("buzzard", p, "over the fields"); break;
                            case Together.World.BigLand.Kind.moor: case Together.World.BigLand.Kind.canyon: case Together.World.BigLand.Kind.savanna: if (a < 0.5) Add("buzzard", p, "over the hills"); if (b < 0.25) Add("crows", p, "over the hills"); break;
                            case Together.World.BigLand.Kind.wood: if (a < 0.4) Add("crows", p, "over the woods"); if (b < 0.25) Add("buzzard", p, "over the woods"); break;
                            case Together.World.BigLand.Kind.marsh: if (a < 0.4) Add("starlings", p, "over the marshes"); if (b < 0.2) Add("geese", p, "high over the marshes"); break;
                            case Together.World.BigLand.Kind.isle: if (a < 0.6) Add("gulls", p, "over the islands"); break;
                            case Together.World.BigLand.Kind.frost: if (a < 0.12) Add("geese", p, "high over the snow"); if (b < 0.15) Add("crows", p, "over the snow"); break;
                        }
                    }
            }
            foreach (var s in Together.World.BigLand.Isles) { var c = -s.land.center; Add("gulls", c + new Vector2(s.land.width * 0.42f, 0), "over the shore"); Add("gulls", c - new Vector2(0, s.land.height * 0.42f), "over the shore"); Add("gulls", c, "over " + s.name); }
            // swallows over every pond, low over the water
            foreach (var s in Together.Build.WildPonds.Sites) Add("swallows", PlanDoc.Plan(s.at), "over " + s.name);
            // geese: three skeins that go the round of the island
            Add("geese", new Vector2(-600, 900), "high over the island"); Add("geese", new Vector2(-750, 1500), "high over the island"); Add("geese", new Vector2(-150, 350), "high over the fields");
            // at dusk: the starlings gather (over the fields by our street, over the lagoon, over the town), and the crows go home to the hills
            Add("murmuration", new Vector2(70, 330), "over the fields by the street"); Add("murmuration", new Vector2(-560, 1180), "over the lagoon"); Add("murmuration", new Vector2(-1000, 820), "over the town");
            Add("roost", new Vector2(-1150, 1900), "over the hills"); Add("roost", new Vector2(-200, 420), "over the fields");
            var by = new Dictionary<string, int>(); foreach (var f in All) { by.TryGetValue(f.kind.id, out int c); by[f.kind.id] = c + 1; }
            var said = new List<string>(); foreach (var kv in by) said.Add(kv.Value + " of " + kv.Key);
            Debug.Log($"[Flocks] {All.Count} flocks in the sky: {string.Join(", ", said)}");
        }

        // ------------------------------------------------------------------ where each bird is, by the clock alone

        static Vector3 Path(Flock f, float t)
        {
            float th = f.dir * f.rate * t + f.ph0, r = f.R * (1f + 0.22f * Mathf.Sin(3f * th + f.ph1));
            return new Vector3(f.at.x + Mathf.Cos(th) * r, f.y + f.kind.lo + f.wave * (1f + Mathf.Sin(2f * th + f.ph2)), f.at.z + Mathf.Sin(th) * r);
        }

        /// <summary>Where bird i of this flock is at this moment of the shared clock (nobody in its way).</summary>
        public static Vector3 Where(Flock f, int i, float t)
        {
            var k = f.kind; int s = f.seed;
            float h1 = H(s, i, 11), h2 = H(s, i, 12), h3 = H(s, i, 13), h4 = H(s, i, 14), h5 = H(s, i, 15), h6 = H(s, i, 16);
            switch (k.shape)
            {
                case "vee":
                {
                    // one leads; the rest in two lines back from it, each a little to the side of the one in front
                    Vector3 c = Path(f, t), fwd = Path(f, t + 0.2f) - c; fwd.y = 0; fwd.Normalize(); var right = Vector3.Cross(Vector3.up, fwd);
                    int row = (i + 1) / 2; float side = i == 0 ? 0f : i % 2 == 1 ? 1f : -1f;
                    return c - fwd * (row * k.spread * 1.25f) + right * (side * row * k.spread) + Vector3.up * (0.3f * Mathf.Sin(Q(0.9f) * t + i * 1.7f) - row * 0.12f);
                }
                case "wheel":
                {
                    // each on its own circle, drifting, at its own height
                    float r = Mathf.Lerp(10f, 26f, h1) * (k.max <= 2 ? 2.2f : 1f), th = Q(k.speed / r) * (h2 < 0.5f ? 1f : -1f) * t + h3 * 6.2832f;
                    float cx = (h4 - 0.5f) * 2f * k.spread + 22f * Mathf.Sin(Q(0.05f) * t + f.ph0), cz = (h5 - 0.5f) * 2f * k.spread + 22f * Mathf.Cos(Q(0.037f) * t + f.ph1);
                    float y = f.y + Mathf.Lerp(k.lo, k.hi, h6) + 5f * Mathf.Sin(Q(0.11f) * t + h1 * 6.2832f);
                    return new Vector3(f.at.x + cx + Mathf.Cos(th) * r, y, f.at.z + cz + Mathf.Sin(th) * r);
                }
                case "dart":
                {
                    // quick, low, never straight for long
                    float a1 = Q(Mathf.Lerp(0.3f, 0.55f, h1)), a2 = Q(Mathf.Lerp(1.2f, 2f, h2)), a3 = Q(Mathf.Lerp(0.28f, 0.5f, h3)), a4 = Q(Mathf.Lerp(1.1f, 1.9f, h4)), a5 = Q(Mathf.Lerp(0.2f, 0.5f, h5));
                    float x = k.spread * Mathf.Sin(a1 * t + 6.2832f * h2) + 3.5f * Mathf.Sin(a2 * t + 6.2832f * h3), z = k.spread * Mathf.Cos(a3 * t + 6.2832f * h4) + 3.5f * Mathf.Cos(a4 * t + 6.2832f * h5);
                    float up = 0.5f + 0.5f * Mathf.Sin(a5 * t + 6.2832f * h6);
                    return new Vector3(f.at.x + x, f.y + k.lo + (k.hi - k.lo) * up * up, f.at.z + z);
                }
                case "murmur":
                {
                    // hundreds strung along one writhing line through the air, thick at its head, swelling and thinning
                    float u = t - k.lag * h1 * h1;
                    var c = new Vector3(f.at.x + 60f * Mathf.Sin(Q(0.07f) * t + f.ph0), f.y + Mathf.Lerp(k.lo, k.hi, 0.5f + 0.5f * Mathf.Sin(Q(0.045f) * t + f.ph1)), f.at.z + 40f * Mathf.Sin(Q(0.11f) * t + f.ph2));
                    var line = new Vector3(45f * Mathf.Sin(Q(0.22f) * u + f.ph0) + 18f * Mathf.Sin(Q(0.51f) * u + f.ph1), 20f * Mathf.Sin(Q(0.37f) * u + f.ph2), 45f * Mathf.Cos(Q(0.29f) * u + f.ph1) + 18f * Mathf.Sin(Q(0.16f) * u));
                    float rho = (3f + k.spread * Mathf.Sqrt(h2)) * (1f + 0.45f * Mathf.Sin(Q(0.19f) * t + f.ph2)), al = 6.2832f * h3 + Q(0.25f) * t * (h4 < 0.5f ? 1f : -1f);
                    return c + line + new Vector3(Mathf.Cos(al) * rho, Mathf.Sin(al) * rho * 0.6f, Mathf.Sin(al + 1.3f) * rho);
                }
                default:
                {
                    // a band: each follows the same way through the air a little behind the first, and a little to one side
                    float back = k.lag * Mathf.Pow(h1, 1.4f);
                    Vector3 c = Path(f, t - back), fwd = Path(f, t - back + 0.15f) - c; fwd.y = 0; fwd.Normalize(); var right = Vector3.Cross(Vector3.up, fwd);
                    float ox = (h2 - 0.5f) * 2f * k.spread + k.spread * 0.25f * Mathf.Sin(Q(0.7f) * t + h3 * 6.2832f), oy = (h4 - 0.5f) * k.spread * 0.9f + k.spread * 0.15f * Mathf.Sin(Q(0.5f) * t + h5 * 6.2832f);
                    return c + right * ox + Vector3.up * oy;
                }
            }
        }

        // whoever is in the air among them: the birds go round
        readonly List<Vector3> _bodies = new List<Vector3>();
        Vector3 Parted(Vector3 p, float room)
        {
            foreach (var b in _bodies)
            {
                var d = p - b; float m = d.sqrMagnitude;
                if (m >= room * room) continue;
                float dist = Mathf.Sqrt(m); if (dist < 0.01f) { d = Vector3.up; dist = 1f; }
                p += d / dist * ((room - dist) * 0.85f);
            }
            return p;
        }
        static float Room(Kind k) => 3.5f + k.span * 2.5f;

        /// <summary>Where bird i is now, with everybody who is in its way gone round; which way it faces; which point of its
        /// wing beat it is at (0: gliding).</summary>
        public void Bird(Flock f, int i, float t, out Vector3 pos, out Quaternion rot, out int pose)
        {
            var k = f.kind; const float dt = 0.08f;
            Vector3 p0 = Where(f, i, t), p1 = Where(f, i, t + dt), p2 = Where(f, i, t + 2f * dt);
            Vector3 v0 = p1 - p0, v1 = p2 - p1;
            if (v0.sqrMagnitude < 1e-8f) v0 = Vector3.forward;
            float turn = Vector3.SignedAngle(new Vector3(v0.x, 0, v0.z), new Vector3(v1.x, 0, v1.z), Vector3.up) * Mathf.Deg2Rad / dt;      // radians a second
            float bank = Mathf.Clamp(Mathf.Atan(turn * (v0.magnitude / dt) / 9.81f) * Mathf.Rad2Deg, -58f, 58f);
            rot = Quaternion.LookRotation(v0, Vector3.up) * Quaternion.AngleAxis(-bank, Vector3.forward);
            pos = _bodies.Count > 0 ? Parted(p0, Room(k)) : p0;
            float h = H(f.seed, i, 21), g = H(f.seed, i, 22);
            // (it stops beating, and begins again, only as its wings come by level in the push: they are never seen to jump)
            float pace = k.flap * (0.92f + 0.16f * h), beat = t * pace + h * 7f, level = (Mathf.Floor(beat - 0.53f) + 0.53f - h * 7f) / Mathf.Max(0.1f, pace);
            bool gliding = k.glide > 0f && 0.5f + 0.5f * Mathf.Sin(Q(0.9f) * level + g * 6.2832f) < k.glide;
            pose = gliding ? 0 : 1 + (int)((beat - Mathf.Floor(beat)) * (Poses - 1)) % (Poses - 1);
        }

        /// <summary>For a test: where bird i would be with somebody at this spot.</summary>
        public Vector3 PartedBy(Flock f, int i, float t, Vector3 body) { _bodies.Clear(); _bodies.Add(body); var p = Parted(Where(f, i, t), Room(f.kind)); _bodies.Clear(); return p; }
        public static float RoomOf(Kind k) => Room(k);
        /// <summary>Nearer than this a bird is drawn as its real shape.</summary>
        public static float NearTo(Kind k) => k.span * 110f;

        /// <summary>Is this kind about in this light? (Nothing flies by night.)</summary>
        public static bool About(Kind k, string mood) => mood == "night" || mood == "eerie" ? false : mood == "dusk" && !Together.World.DayCycle.DawnNow ? k.dusk : k.day;      // (at dawn the day's birds are up; the evening gatherings are the evening's)

        /// <summary>The flocks whose birds are within this far of here now, nearest first (for a companion's eyes, and the tests).</summary>
        public List<(Flock flock, float metres)> Near(Vector3 from, float within)
        {
            var found = new List<(Flock, float)>(); float t = Clock;
            foreach (var f in All)
            {
                if (!f.Shown) continue;
                var flat = f.at - from; flat.y = 0; if (flat.magnitude > within + f.reach + 80f) continue;
                float best = float.MaxValue; int step = Mathf.Max(1, f.count / 12);
                for (int i = 0; i < f.count; i += step) best = Mathf.Min(best, (Where(f, i, t) - from).magnitude);
                if (best <= within) found.Add((f, best));
            }
            found.Sort((a, b) => a.Item2.CompareTo(b.Item2));
            return found;
        }

        // ------------------------------------------------------------------ their shapes

        /// <summary>The next of a kind's shapes that isn't made yet (one a frame: nobody sees the game stop for it).</summary>
        public void MakeNext(Kind k)
        {
            if (k.Made) return;
            if (k.like == null)
            {
                var s = Species.All.FirstOrDefault(x => x.model == k.model || (x.models != null && System.Array.IndexOf(x.models, k.model) >= 0));
                k.like = new Species { id = k.id, name = k.name, model = k.model, bird = true, tilt = s != null ? s.tilt : 0f, stretch = s != null ? s.stretch : 0f, flap = s != null ? s.flap : 4f };
            }
            int n = k.baked; float wing = n == 0 ? 7f : 14f + 46f * Mathf.Sin((n - 1) / (float)(Poses - 1) * 2f * Mathf.PI);
            // (round a beat as a bird near by beats its wings: pushed down wide open, drawn in on the way up)
            var m = Creature.Baked(k.like, k.model, wing, n == 0 ? -1f : Mathf.Repeat((n - 1) / (float)(Poses - 1) - 0.25f, 1f));      // (wings at the top of the beat a quarter of the way round, as they always were)
            if (!float.IsNaN(Creature.BakedWing)) wing = Creature.BakedWing;
            if (m == null) { k.baked = Poses; Debug.LogWarning("[Flocks] no shape for " + k.id); return; }
            if (n == 0) { var b = m.bounds; k.mid = b.center; k.span = Mathf.Max(0.1f, b.size.x); k.length = Mathf.Max(0.05f, b.size.z); Colours(k, m); }
            k.near[n] = m; k.low[n] = Low(k, wing); k.baked++;
        }

        /// <summary>For a test: one of a kind's shapes (0 gliding, the rest round a beat), near or far off.</summary>
        public Mesh ShapeOf(Kind k, int pose, bool farOff) => farOff ? k.low[pose] : k.near[pose];

        Color _body, _wing;
        void Colours(Kind k, Mesh m)
        {
            var vs = m.vertices; var cs = m.colors; Vector3 body = Vector3.zero, wing = Vector3.zero; int nb = 0, nw = 0;
            for (int i = 0; i < vs.Length && i < cs.Length; i++)
            {
                float x = Mathf.Abs(vs[i].x - k.mid.x);
                if (x < k.span * 0.1f) { body += new Vector3(cs[i].r, cs[i].g, cs[i].b); nb++; } else if (x > k.span * 0.25f) { wing += new Vector3(cs[i].r, cs[i].g, cs[i].b); nw++; }
            }
            _body = nb > 0 ? new Color(body.x / nb, body.y / nb, body.z / nb) : Color.grey; _wing = nw > 0 ? new Color(wing.x / nw, wing.y / nw, wing.z / nw) : _body;
            _bodyOf[k] = _body; _wingOf[k] = _wing;
        }
        readonly Dictionary<Kind, Color> _bodyOf = new Dictionary<Kind, Color>(), _wingOf = new Dictionary<Kind, Color>();

        /// <summary>The far-off shape: a body, a tail and two wings as a few flat faces in the bird's own colours (a bird a
        /// hundred metres off is a few dots of the screen).</summary>
        Mesh Low(Kind k, float wing)
        {
            var vs = new List<Vector3>(); var ns = new List<Vector3>(); var cs = new List<Color>(); var ts = new List<int>();
            void Tri(Vector3 a, Vector3 b, Vector3 c, Color col, bool both)
            {
                var n = Vector3.Cross(b - a, c - a).normalized;
                int at = vs.Count; vs.Add(a); vs.Add(b); vs.Add(c); ns.Add(n); ns.Add(n); ns.Add(n); cs.Add(col); cs.Add(col); cs.Add(col); ts.Add(at); ts.Add(at + 1); ts.Add(at + 2);
                if (both) { at = vs.Count; vs.Add(a); vs.Add(c); vs.Add(b); ns.Add(-n); ns.Add(-n); ns.Add(-n); cs.Add(col); cs.Add(col); cs.Add(col); ts.Add(at); ts.Add(at + 1); ts.Add(at + 2); }
            }
            float L = k.length, s = k.span * 0.5f; Color cb = _bodyOf[k], cw = _wingOf[k]; var o = k.mid;
            Vector3 nose = o + new Vector3(0, 0, L * 0.5f), tail = o + new Vector3(0, 0, -L * 0.3f), top = o + new Vector3(0, L * 0.11f, L * 0.05f), bot = o + new Vector3(0, -L * 0.1f, L * 0.05f), le = o + new Vector3(-L * 0.1f, 0, L * 0.05f), ri = o + new Vector3(L * 0.1f, 0, L * 0.05f);
            Tri(nose, top, ri, cb, false); Tri(nose, ri, bot, cb, false); Tri(nose, bot, le, cb, false); Tri(nose, le, top, cb, false);
            Tri(tail, ri, top, cb, false); Tri(tail, bot, ri, cb, false); Tri(tail, le, bot, cb, false); Tri(tail, top, le, cb, false);
            Tri(tail, o + new Vector3(-L * 0.12f, 0, -L * 0.5f), o + new Vector3(L * 0.12f, 0, -L * 0.5f), cw, true);
            float a = wing * Mathf.Deg2Rad;
            foreach (float side in new[] { 1f, -1f })
            {
                Vector3 rf = o + new Vector3(side * L * 0.08f, 0, L * 0.2f), rb = o + new Vector3(side * L * 0.08f, 0, -L * 0.12f);
                Vector3 mf = o + new Vector3(side * s * 0.55f * Mathf.Cos(a), s * 0.55f * Mathf.Sin(a), L * 0.22f), tip = o + new Vector3(side * s * Mathf.Cos(a), s * Mathf.Sin(a), -L * 0.05f);
                if (side > 0) { Tri(rf, rb, mf, cw, true); Tri(mf, rb, tip, cw, true); } else { Tri(rf, mf, rb, cw, true); Tri(mf, tip, rb, cw, true); }
            }
            var m = new Mesh { name = k.id + " far off, wings " + wing.ToString("0") };
            m.SetVertices(vs); m.SetNormals(ns); m.SetColors(cs); m.SetTriangles(ts, 0); m.RecalculateBounds();
            return m;
        }

        // ------------------------------------------------------------------ every frame

        void Update() { using (Hitches.Took("flocks")) Every(); }
        void Every()
        {
            if (!Together.Town.Town.Ready) return;
            if (!Laid)
            {
                // (the ponds are dug a moment after the town stands: the swallows wait for them)
                if (_readyAt < 0) _readyAt = Time.unscaledTime;
                if (Together.Build.WildPonds.Sites.Count == 0 && Time.unscaledTime - _readyAt < 6f) return;
                Lay();
            }
            var net = NetGame.Instance; string mood = net != null ? net.MoodNow : null;
            float dt = Mathf.Min(Time.deltaTime, 1f);
            foreach (var f in All) f.shown = Mathf.MoveTowards(f.shown, About(f.kind, mood) ? 1f : 0f, dt / 4f);      // (they come and go over four seconds)
            Voices();
            if ((Application.isBatchMode && !DrawAnyway) || NetGame.Headless || Hidden) return;      // (no window: nothing to draw; where they are is still there to ask)

            var me = Media.Radio.LocalPlayer(); if (me == null) return;
            Vector3 eye = EyeForTest ?? Together.Fly.Drone.Eye; float t = Clock;
            _bodies.Clear(); _bodies.Add(me.transform.position + Vector3.up * 0.9f);
            // (my drone when it is up. Not the eye: with the camera behind my head that is a point in the air some way off
            // me, and the birds went round it as if somebody flew there)
            var drone = Together.Fly.Drone.Mine; if (drone != null && drone.State != Together.Fly.Drone.Doing.Off) _bodies.Add(drone.transform.position);
            if (net != null) foreach (var o in net.Others) if (o != null) _bodies.Add(o.transform.position + Vector3.up * 0.9f);
            if (_mat == null)
            {
                var saved = Resources.Load<Material>("Shaders/PaintedInstanced");
                if (saved == null) { Debug.LogWarning("[Flocks] no saved material Shaders/PaintedInstanced: no birds in the sky"); enabled = false; return; }
                _mat = new Material(saved) { enableInstancing = true, name = "flock birds" };
            }
            foreach (var k in Kinds) for (int p = 0; p < Poses; p++) k.na[p] = k.nb[p] = 0;
            bool making = false;
            foreach (var f in All)
            {
                if (f.shown <= 0f) continue;
                var k = f.kind; var flat = f.at - eye; flat.y = 0;
                if (flat.magnitude > k.far + f.reach) continue;
                if (!k.Made) { if (!making) { MakeNext(k); making = true; } continue; }
                float size = Mathf.SmoothStep(0f, 1f, f.shown), nearTo = NearTo(k), gone = k.far;
                var back = Matrix4x4.Translate(-k.mid);
                // (hundreds turning as one: each bird's whole model only for the nearer half of that reach; the models are fine
                // enough now that three hundred of them at once would be two million faces)
                if (f.count > 120) nearTo *= 0.5f;
                for (int i = 0; i < f.count; i++)
                {
                    Bird(f, i, t, out var pos, out var rot, out int pose);
                    float d = (pos - eye).magnitude; if (d > gone) continue;
                    var m = Matrix4x4.TRS(pos, rot, Vector3.one * size) * back;
                    if (d < nearTo) Put(ref k.a[pose], ref k.na[pose], m); else Put(ref k.b[pose], ref k.nb[pose], m);
                }
            }
            var near = new RenderParams(_mat) { worldBounds = new Bounds(eye, Vector3.one * 2600f), shadowCastingMode = ShadowCastingMode.On, receiveShadows = true };
            var far = near; far.shadowCastingMode = ShadowCastingMode.Off; far.receiveShadows = false;
            Drawn = 0;
            foreach (var k in Kinds)
            {
                if (!k.Made) continue;
                for (int p = 0; p < Poses; p++)
                {
                    if (k.near[p] != null) for (int s = 0; s < k.na[p]; s += 500) Graphics.RenderMeshInstanced(near, k.near[p], 0, k.a[p], Mathf.Min(500, k.na[p] - s), s);
                    if (k.low[p] != null) for (int s = 0; s < k.nb[p]; s += 500) Graphics.RenderMeshInstanced(far, k.low[p], 0, k.b[p], Mathf.Min(500, k.nb[p] - s), s);
                    Drawn += k.na[p] + k.nb[p];
                }
            }
        }
        /// <summary>For a test: draw them in a game that has no window but does have a graphics card; and draw none.</summary>
        public static bool DrawAnyway, Hidden;
        // ------------------------------------------------------------------ what they sound like
        // Their calls come from the shared clock too: the same honk at the same moment in every game, from the same
        // bird. The sound of wings is the nearest flock's, at its nearest bird; a murmuration has its own soft roar.
        AudioSource _flutter, _rush; float _wallsAt; float _flutterWall = 1f, _rushWall = 1f;
        /// <summary>For tests: whose wings are heard now and from how far (nobody's: "" and -1), and the same for a murmuration's roar.</summary>
        public string WingsOf { get; private set; } = ""; public float WingsFar { get; private set; } = -1f;
        public float RushFar { get; private set; } = -1f;

        void Voices()
        {
            var earN = Calls.Ear; if (earN == null) return;
            Vector3 ear = earN.Value; double now = Together.Fly.Craft.Now; float t = Clock;
            float wingsReach = Calls.Get("flutter").reach, rushReach = Calls.Get("rush").reach;
            Flock nearest = null, murmur = null; float nearD = wingsReach, murD = rushReach; Vector3 nearAt = default, murAt = default;
            foreach (var f in All)
            {
                if (f.shown < 0.5f) continue;
                var k = f.kind; var flat = f.at - ear; flat.y = 0; float off = flat.magnitude - f.reach;
                if (off > 520f) continue;
                if (k.call != null)
                {
                    float own = H(f.seed, 3, 41);
                    long slot = (long)System.Math.Floor(now / k.callEvery - own);
                    if (slot != f.slot) { f.slot = slot; f.callAt = (slot + own + 0.9 * H(f.seed, (int)slot, 42)) * k.callEvery; f.called = false; }
                    if (!f.called && now >= f.callAt)
                    {
                        f.called = true;
                        if (now - f.callAt < 1.0 && (Chatty || H(f.seed, (int)slot, 46) < Calls.Rare))      // (one in ten of its moments: Calls.Rare)
                        {
                            int i = Mathf.Min(f.count - 1, (int)(H(f.seed, (int)slot, 43) * f.count));
                            f.Said++;
                            Calls.Play(k.call, f.seed + (int)slot, Where(f, i, t), 1f, 0.94f + 0.12f * H(f.seed, i, 44));
                        }
                    }
                }
                // (wings: a bird that mostly glides makes no noise with them)
                bool roar = k.shape == "murmur";
                if (off > (roar ? rushReach : wingsReach) || (!roar && k.glide > 0.7f)) continue;
                int step = Mathf.Max(1, f.count / 12); float best = float.MaxValue; Vector3 bestAt = default;
                for (int i = 0; i < f.count; i += step) { var p = Where(f, i, t); float d = (p - ear).sqrMagnitude; if (d < best) { best = d; bestAt = p; } }
                best = Mathf.Sqrt(best);
                if (roar && best < murD) { murD = best; murmur = f; murAt = bestAt; }
                if (best < nearD) { nearD = best; nearest = f; nearAt = bestAt; }
            }
            WingsOf = nearest != null ? nearest.kind.id : ""; WingsFar = nearest != null ? nearD : -1f; RushFar = murmur != null ? murD : -1f;
            if (Application.isBatchMode || NetGame.Headless) return;
            if (Time.unscaledTime > _wallsAt)
            {
                // (indoors their wings are duller and fainter, as any sound from outside is)
                _wallsAt = Time.unscaledTime + 0.5f;
                _flutterWall = nearest != null ? Media.Hearing.WallGain(Media.Hearing.Walls(nearAt, ear)) : 1f;
                _rushWall = murmur != null ? Media.Hearing.WallGain(Media.Hearing.Walls(murAt, ear)) : 1f;
            }
            Wings(ref _flutter, "flutter", nearest != null, nearAt, nearest != null ? Mathf.Clamp01(nearest.count / 20f) * nearest.shown * _flutterWall : 0f, nearest != null ? Mathf.Clamp(0.55f / nearest.kind.span, 0.6f, 1.4f) : 1f);
            Wings(ref _rush, "rush", murmur != null, murAt, murmur != null ? murmur.shown * _rushWall : 0f, 1f);
        }

        static void Wings(ref AudioSource s, string name, bool on, Vector3 at, float loud, float pitch)
        {
            if (s == null) { if (!on) return; s = Calls.Loop(name); if (s == null) return; }
            float dt = Time.unscaledDeltaTime, want = on ? Calls.Get(name).loud * Mathf.Clamp01(loud) * UI.Settings.Volume : 0f;
            if (on)
            {
                // (it follows the nearest bird; from silence it starts where that bird is)
                s.transform.position = s.volume < 0.01f ? at : Vector3.Lerp(s.transform.position, at, 1f - Mathf.Exp(-5f * dt));
                s.pitch = Mathf.Lerp(s.pitch, pitch, 1f - Mathf.Exp(-2f * dt));
            }
            s.volume = Mathf.MoveTowards(s.volume, want, dt * 0.7f);
            if (s.volume > 0.001f) { if (!s.isPlaying) s.Play(); }
            else if (s.isPlaying) s.Stop();
        }

        /// <summary>For a test: where the eye is taken to be (which birds are near enough for their real shape).</summary>
        public static Vector3? EyeForTest;
        /// <summary>How many birds were drawn this frame.</summary>
        public int Drawn { get; private set; }

        static void Put(ref Matrix4x4[] to, ref int n, Matrix4x4 m)
        {
            if (to == null) to = new Matrix4x4[64]; else if (n >= to.Length) System.Array.Resize(ref to, to.Length * 2);
            to[n++] = m;
        }
    }
}
