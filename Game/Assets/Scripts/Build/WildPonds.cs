using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Together.Net;
using Together.Town;

namespace Together.Build
{
    /// <summary>
    /// The ponds of the island: eight garden ponds (Build/Ponds.cs) that are simply there, three within a walk of the
    /// street and five further off, each on open level grass clear of buildings, trees, lamps, benches, paths, the
    /// lines and the water. They are part of the world, not of anybody's house: nothing of them is saved (the same
    /// island gives the same ponds every time), they can't be moved or filled in, and the pool tools don't see them.
    /// The host's game chooses where they are and tells the others. Each is a named place ("the lily pond"), so a
    /// companion can be asked the way to one. Fish live in them as in any pond (Animals/FishKeep).
    /// </summary>
    public class WildPonds : MonoBehaviour
    {
        public static WildPonds One { get; private set; }
        public static void Ensure()
        {
            if (One != null) return;
            One = new GameObject("Wild ponds").AddComponent<WildPonds>(); DontDestroyOnLoad(One.gameObject);
        }

        public class Site { public string id, name; public Vector3 at; public float yaw; }
        public static readonly List<Site> Sites = new List<Site>();
        readonly List<GameObject> _made = new List<GameObject>();
        readonly List<TownPlan.Place> _places = new List<TownPlan.Place>();
        static readonly string[] Names = { "the lily pond", "the reed pond", "the stone pond", "the koi pond", "the iris pond", "the long pond", "the round pond", "the far pond" };
        bool _chosen, _wasGuest; NetGame _net; float _next;
        /// <summary>What the choosing came to (for tests).</summary>
        public static string Chose { get; private set; } = "";

        void Update()
        {
            using var tookHere = Hitches.Took("gardens and pools");
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 1f;
            var net = NetGame.Instance;
            if (_net == null && net != null) { _net = net; net.EnvelopeReceived += OnEnvelope; net.PlayerJoined += (id, _) => { if (net.IsHost && _chosen) Tell(id); }; }
            bool guest = net != null && net.InRoom && !net.IsHost;
            if (guest != _wasGuest) { _wasGuest = guest; Clear(); }      // (into somebody's room: their ponds; out of it: my own again)
            if (guest || _chosen) return;
            if (!Town.Town.Ready || Town.Town.One == null || float.IsNaN(Together.World.Ground.Height(new Vector2(TownPlan.Keep.x1 + 40, 0)))) return;
            Choose(); Make(); _chosen = true; Tell(NetGame.Everyone);
        }

        void Clear()
        {
            foreach (var g in _made) if (g != null) { g.SetActive(false); Destroy(g); }
            _made.Clear(); Sites.Clear(); _chosen = false; _rounds = new Vector2[0];
            if (Town.Town.One != null && Town.Town.One.Plan != null) foreach (var p in _places) Town.Town.One.Plan.places.Remove(p);
            _places.Clear();
            PoolDigger.Dirty();
        }

        // ------------------------------------------------------------------ where they go

        /// <summary>Is this a place for a pond (a round of open, level, dry grass this far across, with room about it)?
        /// lift: the height of the ground at its highest there.</summary>
        public static bool Fits(Vector2 p, float R, out float lift, out string why)
        {
            lift = 0; why = null;
            var plan = Town.Town.One.Plan; var grass = StreetBuilder.Grass;
            if (TownPlan.Ours(p, -(R + 12f))) { why = "the street"; return false; }
            if (Together.World.BigLand.There && Together.World.BigLand.Own(-p.x, -p.y) < 0.98f) { why = "the big land"; return false; }      // (it has its own waters)
            float h0 = Together.World.Ground.Height(p);
            if (float.IsNaN(h0)) { why = "no ground"; return false; }
            float lo = h0, hi = h0;
            for (int ring = 0; ring < 4; ring++)
            {
                float r = ring == 0 ? R * 0.45f : ring == 1 ? R * 0.8f : ring == 2 ? R + 0.6f : R + 3f;
                for (int k = 0; k < 10; k++)
                {
                    float a = (k + ring * 0.5f) * Mathf.PI * 2 / 10; var q = p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                    float h = Together.World.Ground.Height(q);
                    if (float.IsNaN(h)) { why = "no ground"; return false; }
                    if (h < TownPlan.Sea + 0.8f) { why = "water"; return false; }
                    if (Together.World.Ground.MaterialAt(PlanDoc.World(q.x, q.y, h)) != grass) { why = "paving or sand"; return false; }
                    if (plan.At(q, 3f) != null) { why = "a building"; return false; }
                    if (ring < 3) { lo = Mathf.Min(lo, h); hi = Mathf.Max(hi, h); }
                }
            }
            if (hi - lo > 0.2f) { why = "a slope"; return false; }
            float clear = (R + 2.2f) * (R + 2.2f);
            foreach (var prop in plan.props) if ((prop.P - p).sqrMagnitude < clear) { why = "a tree, a lamp or a bench"; return false; }
            foreach (var place in plan.places) if ((place.at - p).sqrMagnitude < (R + 10f) * (R + 10f)) { why = "a place"; return false; }
            foreach (var line in plan.lines)
            {
                if (line.kind == "boat" || line.kind == "cable") continue;
                for (int i = 0; i + 1 < line.pts.Count; i++)
                {
                    Vector2 a = line.pts[i], e = line.pts[i + 1] - a; float k = Mathf.Clamp01(Vector2.Dot(p - a, e) / Mathf.Max(1e-6f, e.sqrMagnitude));
                    if ((a + e * k - p).sqrMagnitude < (R + 7f) * (R + 7f)) { why = "a line"; return false; }
                }
            }
            foreach (var pool in Pool.All) if (pool != null && (PlanDoc.Plan(pool.transform.position) - p).sqrMagnitude < (R + 14f) * (R + 14f)) { why = "a pool"; return false; }
            lift = hi;
            return true;
        }

        static float Hash(int a, int b, int salt) { unchecked { uint h = (uint)(a * 73856093) ^ (uint)(b * 19349663) ^ (uint)(salt * 83492791); h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15; return (h & 0xFFFFFF) / (float)0x1000000; } }

        /// <summary>Where the ponds will lie (map), before there are any: what is planted leaves them room.</summary>
        public static List<Vector2> Ahead() => Sites.Count > 0 ? Sites.Select(s => PlanDoc.Plan(s.at)).ToList() : Picks(out _, out _).Select(p => p.p).ToList();
        /// <summary>The spots for them, the nearest good ones by the street first and then across the island.</summary>
        static List<(Vector2 p, float lift)> Picks(out int nearBy, out int tried)
        {
            var plan = Town.Town.One.Plan; var keep = TownPlan.Keep; tried = 0;
            var picked = new List<(Vector2 p, float lift)>();
            const float R = 5.2f;      // (room for the biggest of them)
            // near the street first: the nearest good spots outside it, apart from one another
            var near = new List<(Vector2 p, float d)>();
            for (float x = keep.x0 - 320; x <= keep.x1 + 320; x += 22)
                for (float y = keep.y0 - 320; y <= keep.y1 + 320; y += 22)
                {
                    int i = Mathf.RoundToInt(x), j = Mathf.RoundToInt(y);
                    var p = new Vector2(x + (Hash(i, j, 1) - 0.5f) * 14, y + (Hash(i, j, 2) - 0.5f) * 14);
                    float d = Mathf.Max(Mathf.Max(keep.x0 - p.x, p.x - keep.x1), Mathf.Max(keep.y0 - p.y, p.y - keep.y1));
                    if (d < 20) continue;
                    near.Add((p, d));
                }
            foreach (var (p, d) in near.OrderBy(c => c.d))
            {
                if (picked.Count >= 3) break;
                if (picked.Any(q => (q.p - p).sqrMagnitude < 130f * 130f)) continue;
                tried++;
                if (Fits(p, R, out float lift, out _)) picked.Add((p, lift));
            }
            nearBy = picked.Count;
            // then across the island: by the places people go, well apart
            var far = new List<(Vector2 p, float d)>();
            for (float x = TownPlan.X0 + 60; x < TownPlan.X1 - 60; x += 64)
                for (float y = TownPlan.Y0 + 60; y < TownPlan.Y1 - 60; y += 64)
                {
                    int i = Mathf.RoundToInt(x), j = Mathf.RoundToInt(y);
                    var p = new Vector2(x + (Hash(i, j, 3) - 0.5f) * 40, y + (Hash(i, j, 4) - 0.5f) * 40);
                    float d = 1e9f; foreach (var place in plan.places) if (!place.late) d = Mathf.Min(d, (place.at - p).sqrMagnitude);
                    far.Add((p, Mathf.Sqrt(d)));
                }
            foreach (var (p, d) in far.OrderBy(c => c.d))
            {
                if (picked.Count >= 8) break;
                if (picked.Any(q => (q.p - p).sqrMagnitude < 300f * 300f)) continue;
                tried++;
                if (Fits(p, R, out float lift, out _)) picked.Add((p, lift));
            }
            return picked;
        }

        void Choose()
        {
            Sites.Clear(); var watch = System.Diagnostics.Stopwatch.StartNew(); var picked = Picks(out int nearBy, out int tried);
            for (int k = 0; k < picked.Count; k++)
            {
                var (p, lift) = picked[k];
                int i = Mathf.RoundToInt(p.x), j = Mathf.RoundToInt(p.y);
                // the bean, the long kidney and the near-round, in sizes from a little pond to a koi pond
                var shape = PoolSpec.PondShapes[k % PoolSpec.PondShapes.Length];
                float size = k % 4 == 3 ? 1.45f : 0.85f + 0.4f * Hash(i, j, 5);
                var spec = PoolSpec.Pond(shape, size, 0.3f, size > 1.3f ? 1.3f : 0.7f + 0.3f * Hash(i, j, 6));
                Sites.Add(new Site { id = spec.Id, name = Names[k % Names.Length], at = PlanDoc.World(p.x, p.y, lift), yaw = Mathf.Round(Hash(i, j, 7) * 360f) });
            }
            Chose = $"{Sites.Count} ponds ({nearBy} near the street), {tried} spots looked at, in {watch.ElapsedMilliseconds} ms";
            Debug.Log("[Ponds] " + Chose + ": " + string.Join("; ", Sites.Select(s => $"{s.name} at {s.at.x:0},{s.at.z:0} ({(s.at - PlanDoc.World(0, 0, 0)).magnitude:0} m from the house)")));
        }

        void Make()
        {
            Remember();
            foreach (var s in Sites)
            {
                var go = Pool.Make(s.id);
                if (go == null) continue;
                go.name = "Pond (" + s.name + ")";
                go.transform.SetParent(transform, false);
                go.transform.SetPositionAndRotation(s.at, Quaternion.Euler(0, s.yaw, 0));
                _made.Add(go);
                if (Town.Town.One != null && Town.Town.One.Plan != null)
                {
                    var place = new TownPlan.Place { name = s.name, alias = "pond water fish goldfish koi lilies reeds fishing", at = PlanDoc.Plan(s.at) };
                    Town.Town.One.Plan.places.Add(place); _places.Add(place);
                }
            }
            PoolDigger.Dirty(); Together.World.Vistas.CityEdited();      // (the city's gardens make room for them)
        }

        /// <summary>The middle of each (the world's x and z).</summary>
        public static Vector2[] Rounds => _rounds;
        static Vector2[] _rounds = new Vector2[0];      // (x, z of each: a new list every time, so that it can be asked from any thread)
        /// <summary>Does this spot (the world's x and z) lie in one of the island's ponds or on its earth lip? For what grows: no grass there.</summary>
        public static bool On(float x, float z) { var r = _rounds; for (int i = 0; i < r.Length; i++) { float dx = x - r[i].x, dz = z - r[i].y; if (dx * dx + dz * dz < 49f && _shapes[i].EdgeDistance(Turn(new Vector2(dx, dz), _yaws[i])) > -PoolBuilder.PondLip) return true; } return false; }
        static PoolSpec[] _shapes = new PoolSpec[0]; static float[] _yaws = new float[0];
        static Vector2 Turn(Vector2 d, float yaw) { float a = yaw * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a); return new Vector2(d.x * c - d.y * s, d.x * s + d.y * c); }      // (from the world into the pond's own space)
        static void Remember() { _rounds = new Vector2[0]; _shapes = Sites.Select(s => PoolSpec.Read(s.id)).ToArray(); _yaws = Sites.Select(s => s.yaw).ToArray(); if (_shapes.All(s => s != null && s.Outline.Count > 2)) _rounds = Sites.Select(s => new Vector2(s.at.x, s.at.z)).ToArray(); }

        /// <summary>Is this pool one of the island's ponds (not anybody's to change)?</summary>
        public static bool Is(Pool p) => p != null && One != null && One._made.Contains(p.gameObject);
        public static string NameOf(Pool p) { if (One == null || p == null) return null; int i = One._made.IndexOf(p.gameObject); return i >= 0 && i < Sites.Count ? Sites[i].name : null; }

        // ------------------------------------------------------------------ told to the others

        void Tell(byte to)
        {
            var net = NetGame.Instance; if (net == null || !net.InRoom || !net.IsHost) return;
            var a = new JArray();
            foreach (var s in Sites) a.Add(new JObject { ["id"] = s.id, ["name"] = s.name, ["x"] = s.at.x, ["y"] = s.at.y, ["z"] = s.at.z, ["yaw"] = s.yaw });
            net.SendEnvelope(to, "ponds.at", a.ToString(Newtonsoft.Json.Formatting.None));
        }

        void OnEnvelope(byte from, string kind, string header, byte[] data)
        {
            var net = NetGame.Instance;
            if (kind != "ponds.at" || net == null || net.IsHost || from != RelayProtocol.HostId) return;
            try
            {
                Clear(); _wasGuest = true;
                foreach (var j in JArray.Parse(header))
                {
                    string id = (string)j["id"]; if (!PoolSpec.Is(id) || Sites.Count >= 24) continue;
                    Sites.Add(new Site { id = id, name = (string)j["name"] ?? "a pond", at = new Vector3((float)j["x"], (float)j["y"], (float)j["z"]), yaw = (float)j["yaw"] });
                }
                Make();
                Debug.Log($"[Ponds] the host's ponds: {Sites.Count}");
            }
            catch (Exception e) { Debug.LogWarning("[Ponds] couldn't read the host's ponds: " + e.Message); }
        }
    }
}
