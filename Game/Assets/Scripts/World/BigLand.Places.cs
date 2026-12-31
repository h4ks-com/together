using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Together.World
{
    /// <summary>The places of the big land, as the map she said yes to has them: the towns of its peoples and the ground each
    /// stands on, the seven Seats, the names of its regions (Resources/World/places.json).</summary>
    public static partial class BigLand
    {
        /// <summary>A town or a village: whose it is, how big (1 village, 2 town), the ground kept for it.</summary>
        public sealed class TownSite { public string name, people; public int size; public Vector3 at; public bool station; public Vector2[] area; public float reach; }
        public sealed class Named { public string name; public Vector3 at; public bool under; public float size, yaw, level; public Vector2[] way = new Vector2[0]; }      // (under: it is under the ground and has no trail over it; yaw, level: a Seat's; which way whoever comes to it looks, how far round it the ground is level)
        public static TownSite[] Towns { get; private set; } = new TownSite[0];
        public static Named[] Seats { get; private set; } = new Named[0];
        /// <summary>A ferry's line over the open sea: its way through deep water (x, z), and the places it calls at (at: which point of the way).</summary>
        public sealed class Ferry { public string name; public Vector2[] pts; public (string name, float x, float z, int at)[] stops; }
        public static Ferry[] Ferries { get; private set; } = new Ferry[0];
        public static Named[] Regions { get; private set; } = new Named[0];
        /// <summary>The tops worth climbing: the highest mountain, the rim of the fire mountain.</summary>
        public static Named[] Tops { get { if (_tops == null) _tops = There ? FindTops() : new Named[0]; return _tops; } }
        static Named[] _tops; static Named _peak; static Vector2? _fire;      // (looked up in the heights the first time they are asked for: not while the land is still being read)

        static void ReadPlaces(string text)
        {
            if (string.IsNullOrEmpty(text)) return; var j = JObject.Parse(text); float F(JToken t) => t == null ? 0 : (float)t;
            var towns = new List<TownSite>();
            foreach (var t in j["towns"] ?? new JArray())
            {
                var s = new TownSite { name = (string)t["name"], people = (string)t["people"], size = (int?)t["size"] ?? 1, at = new Vector3(F(t["x"]), F(t["y"]), F(t["z"])), station = (bool?)t["station"] ?? false }; var a = new List<Vector2>();
                foreach (var p in t["area"] ?? new JArray()) { var q = new Vector2((float)p[0], (float)p[1]); a.Add(q); s.reach = Mathf.Max(s.reach, (q - new Vector2(s.at.x, s.at.z)).magnitude); } s.area = a.ToArray(); towns.Add(s);
            }
            Towns = towns.ToArray(); Named[] Read(string key) { var l = new List<Named>(); foreach (var t in j[key] ?? new JArray()) l.Add(new Named { name = (string)t["name"], at = new Vector3(F(t["x"]), F(t["y"]), F(t["z"])), under = (bool?)t["under"] ?? false, size = F(t["size"]), yaw = F(t["yaw"]), level = F(t["level"]), way = (t["way"] as JArray ?? new JArray()).Select(q => new Vector2((float)q[0], (float)q[1])).ToArray() }); return l.ToArray(); }
            Seats = Read("seats"); Regions = Read("regions");
            var boats = new List<Ferry>(); foreach (var t in j["ferries"] ?? new JArray()) { var f = new Ferry { name = (string)t["name"] }; var p = new List<Vector2>(); foreach (var q in t["pts"]) p.Add(new Vector2((float)q[0], (float)q[1])); f.pts = p.ToArray(); var st = new List<(string, float, float, int)>(); foreach (var q in t["stops"]) st.Add(((string)q["name"], F(q["x"]), F(q["z"]), Mathf.Clamp((int)q["at"], 0, p.Count - 1))); f.stops = st.ToArray(); if (f.stops.Length > 1) boats.Add(f); } Ferries = boats.ToArray();
            HotLakes = (j["hot"] as JArray ?? new JArray()).Select(t => new Hot { name = (string)t["name"], at = new Vector3(F(t["x"]), F(t["y"]), F(t["z"])), r = F(t["r"]), shore = ((JArray)t["pts"]).Select(q => new Vector2(F(q[0]), F(q[1]))).ToArray() }).Where(t => t.shore.Length > 5).ToArray();
            _tops = null; _peak = j["peak"] is JObject pk ? new Named { name = (string)pk["name"], at = new Vector3(F(pk["x"]), F(pk["y"]), F(pk["z"])) } : null; _fire = j["volcano"] is JObject vo ? new Vector2(F(vo["x"]), F(vo["z"])) : (Vector2?)null;
        }
        /// <summary>The middle of the fire mountain's crater, on its floor (or on the hot lake): where its smoke comes from.</summary>
        public static Vector3? Fire { get { if (!(_fire is Vector2 v)) return null; if (HotLakes.Length > 0) return HotLakes[0].at; return new Vector3(v.x, Node(Mathf.RoundToInt((v.x - X0) / Cell), Mathf.RoundToInt((v.y - Z0) / Cell)), v.y); } }
        /// <summary>A lake of the hot kind: its level, and its shore round about.</summary>
        public sealed class Hot { public string name; public Vector3 at; public float r; public Vector2[] shore; }
        public static Hot[] HotLakes { get; private set; } = new Hot[0];
        static Named[] FindTops()
        {
            var tops = new List<Named>(); if (_peak != null) tops.Add(_peak);
            // (of the crater's rim, its highest place)
            if (_fire is Vector2 v)
            {
                float by = -1e9f, cx = v.x, cz = v.y;
                for (int a = 0; a < 72; a++) for (float r = 40; r < 420; r += 8) { float x = v.x + Mathf.Cos(a * 0.0873f) * r, z = v.y + Mathf.Sin(a * 0.0873f) * r, y = Node(Mathf.RoundToInt((x - X0) / Cell), Mathf.RoundToInt((z - Z0) / Cell)); if (y > by) { by = y; cx = x; cz = z; } }
                tops.Add(new Named { name = "the rim of the Kiln", at = new Vector3(cx, by, cz) });
            }
            return tops.ToArray();
        }
        /// <summary>On the ground kept for a town (or within some way of it), or right at one of the Seats.</summary>
        public static bool InTown(float x, float z, float room = 0)
        {
            foreach (var s in Seats) { if (s.under) continue; float dx = x - s.at.x, dz = z - s.at.z, r = 24f + room; if (dx * dx + dz * dz < r * r) return true; }
            return TownAt(x, z, room) != null || TownLays.Used(x, z, room);
        }
        public static TownSite TownAt(float x, float z, float room = 0)
        {
            foreach (var t in Towns)
            {
                float dx = x - t.at.x, dz = z - t.at.z, r = t.reach + room; if (dx * dx + dz * dz > r * r) continue; var a = t.area; if (a.Length < 3) continue; bool inside = false; float near = 1e9f;
                for (int i = 0, j = a.Length - 1; i < a.Length; j = i++)
                {
                    if (a[i].y > z != a[j].y > z && x < (a[j].x - a[i].x) * (z - a[i].y) / (a[j].y - a[i].y) + a[i].x) inside = !inside;
                    if (room > 0) { var e = a[i] - a[j]; float k = Mathf.Clamp01(((x - a[j].x) * e.x + (z - a[j].y) * e.y) / Mathf.Max(1e-4f, e.sqrMagnitude)); float px = x - a[j].x - e.x * k, pz = z - a[j].y - e.y * k; near = Mathf.Min(near, px * px + pz * pz); }
                }
                if (inside || near < room * room) return t;
            }
            return null;
        }
    }
}
