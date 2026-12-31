using System.Collections.Generic;
using System.Linq;
using Together.World;
using UnityEngine;

namespace Together.Build
{
    /// <summary>
    /// The street's end of the walking trail to Valeyard Cross (the rest of it is laid in the town: Town/grown.json, the way of kind "w"). The street
    /// can be changed by whoever lives there, so its bit is found each time the street is built: from the sidewalk nearest to where the trail
    /// leaves the street's land, round plots, hedges and trees, and laid as a sandy path on the ground.
    /// </summary>
    public static class StreetWalk
    {
        /// <summary>Where the trail begins, on the map (its first point outside the street's own land).</summary>
        public static Vector2? Mouth; public static List<Vector2> Last;
        const float Cell = 1.5f, Wide = 2.2f;
        static Material _sand;

        public static void Lay(StreetDoc d, StreetBuilder.Land land, Transform parent)
        {
            Last = null; if (Mouth == null) Read(); if (Mouth == null) return; var way = Find(d, Mouth.Value); if (way == null || way.Count < 2) { Debug.Log("[Street] there is no way left open from the sidewalk to the station's trail"); return; }
            Last = way; float High(Vector2 p) { bool on = p.x > land.ext.x0 && p.x < land.ext.x1 && p.y > land.ext.y0 && p.y < land.ext.y1; float z = Ground.Height(p); return float.IsNaN(z) ? land.Z(p) : on ? Mathf.Max(z, land.Z(p)) : z; }
            // the path: a ribbon on the ground, its edges a little uneven as a trodden path's are
            var v = new List<Vector3>(); var n = new List<Vector3>(); var c = new List<Color32>(); var t = new List<int>(); const int across = 4; float run = 0;
            for (int i = 0; i < way.Count; i++)
            {
                var dir = (way[Mathf.Min(i + 1, way.Count - 1)] - way[Mathf.Max(i - 1, 0)]).normalized; var side = new Vector2(-dir.y, dir.x); if (i > 0) run += (way[i] - way[i - 1]).magnitude;
                float l = Wide / 2 + (Mathf.PerlinNoise(run * 0.35f, 3.1f) - 0.5f) * 0.5f, r = Wide / 2 + (Mathf.PerlinNoise(run * 0.35f, 9.7f) - 0.5f) * 0.5f;
                for (int k = 0; k <= across; k++) { float a = Mathf.Lerp(-l, r, k / (float)across); var p = way[i] + side * a; bool edge = k == 0 || k == across; v.Add(PlanDoc.World(p.x, p.y, High(p) + (edge ? -0.02f : 0.03f))); n.Add(Vector3.up); byte s = (byte)(edge ? 205 : 255); c.Add(new Color32(s, s, s, 255)); }
                if (i > 0) for (int k = 0; k < across; k++) { int q = (i - 1) * (across + 1) + k, w = q + across + 1; Tri(q, q + 1, w); Tri(q + 1, w + 1, w); }
            }
            void Tri(int a, int b, int e) { if (Vector3.Cross(v[b] - v[a], v[e] - v[a]).y >= 0) { t.Add(a); t.Add(b); t.Add(e); } else { t.Add(a); t.Add(e); t.Add(b); } }
            if (_sand == null) { _sand = HouseBuilder.Material("ground_path_sand", "D9C49A"); }
            var mesh = new Mesh { name = "Station walk" }; mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetColors(c); mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var go = new GameObject("Station walk"); go.transform.SetParent(parent, false); go.AddComponent<MeshFilter>().sharedMesh = mesh; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = _sand; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // a name plate where it leaves the sidewalk, and a lantern
            var from = way[0]; var go1 = (way[Mathf.Min(3, way.Count - 1)] - from).normalized; var o = new Vector2(-go1.y, go1.x);
            var lamp = StreetBuilder.Prefab("street_lamp_lantern"); if (lamp != null) { var p = from + go1 * 1.2f + o * (Wide / 2 + 0.5f); var l = Object.Instantiate(lamp, PlanDoc.World(p.x, p.y, High(p)), Quaternion.identity, go.transform); l.name = "Lamp"; StreetBuilder.Slim(l, 0.13f, 3.2f); l.AddComponent<StreetLamp>(); }
            Debug.Log($"[Street] the walk to the station leaves the sidewalk at ({from.x:0}, {from.y:0}): {run:0} m to the trail");
        }

        static void Read()
        {
            var ta = Resources.Load<TextAsset>("Town/grown"); if (ta == null) return;
            try { var j = Newtonsoft.Json.Linq.JObject.Parse(ta.text); foreach (var r in j["roads"]) if ((string)r[0] == "w") { Mouth = new Vector2(-(float)r[3], -(float)r[4]); break; } } catch (System.Exception e) { Debug.LogWarning("[Street] the trail could not be read: " + e.Message); }
            Resources.UnloadAsset(ta);
        }

        /// <summary>From the nearest sidewalk to the trail's mouth, by the shortest way that is free (or null).</summary>
        static List<Vector2> Find(StreetDoc d, Vector2 mouth)
        {
            var keep = TownKeep; float x0 = Mathf.Min(keep.x0, mouth.x - 3), y0 = Mathf.Min(keep.y0, mouth.y - 3), x1 = Mathf.Max(keep.x1, mouth.x + 3), y1 = Mathf.Max(keep.y1, mouth.y + 3); int nx = Mathf.CeilToInt((x1 - x0) / Cell) + 1, ny = Mathf.CeilToInt((y1 - y0) / Cell) + 1;
            var shut = new bool[nx * ny]; var road = new bool[nx * ny]; Vector2 P(int i) => new Vector2(x0 + i % nx * Cell, y0 + i / nx * Cell);
            bool In(PlanDoc.Rect4 r, Vector2 p, float m) => p.x > r.x0 - m && p.x < r.x1 + m && p.y > r.y0 - m && p.y < r.y1 + m;
            for (int i = 0; i < shut.Length; i++)
            {
                var p = P(i); float f = d.Field(p); road[i] = f <= StreetDoc.Walk; if (road[i]) continue;
                shut[i] = In(StreetDoc.Home, p, 1.8f) || d.plots.Any(q => In(q.Rect, p, 1.8f)) || d.props.Any(q => (new Vector2(q.x, q.y) - p).sqrMagnitude < 1.9f * 1.9f) || d.hedges.mazes.Any(q => q.Contains(p, 1.6f)); float z = Ground.Height(p); if (!float.IsNaN(z) && z < -0.75f) shut[i] = true;
            }
            foreach (var (axis, hi, hj, he) in d.hedges.All()) { if (he.kind != HedgeDoc.KHedge) continue; Vector2 a = HedgeDoc.Pos(hi, hj), b = axis == 0 ? HedgeDoc.Pos(hi + 1, hj) : HedgeDoc.Pos(hi, hj + 1); for (float k = 0; k <= 1.001f; k += 1f) { var p = Vector2.Lerp(a, b, k); int cx = Mathf.RoundToInt((p.x - x0) / Cell), cy = Mathf.RoundToInt((p.y - y0) / Cell); for (int u = -1; u <= 1; u++) for (int w = -1; w <= 1; w++) { int e = cx + u, g = cy + w; if (e >= 0 && g >= 0 && e < nx && g < ny && (P(g * nx + e) - p).sqrMagnitude < 1.7f * 1.7f) shut[g * nx + e] = true; } } }
            int start = Mathf.RoundToInt((mouth.y - y0) / Cell) * nx + Mathf.RoundToInt((mouth.x - x0) / Cell); var best = new float[shut.Length]; var back = new int[shut.Length]; for (int i = 0; i < best.Length; i++) { best[i] = 1e9f; back[i] = -1; }
            best[start] = 0; var open = new SortedSet<(float, int)> { (0, start) }; int end = -1;
            while (open.Count > 0)
            {
                var (c, i) = open.Min; open.Remove((c, i)); if (road[i]) { end = i; break; } int x = i % nx, y = i / nx;
                for (int u = -1; u <= 1; u++) for (int w = -1; w <= 1; w++) { if (u == 0 && w == 0) continue; int e = x + u, g = y + w; if (e < 0 || g < 0 || e >= nx || g >= ny) continue; int q = g * nx + e; if (shut[q] && !road[q]) continue; float v = c + Mathf.Sqrt(u * u + w * w); if (v >= best[q] - 1e-4f) continue; if (best[q] < 1e8f) open.Remove((best[q], q)); best[q] = v; back[q] = i; open.Add((v, q)); }
            }
            if (end < 0) return null; var way = new List<Vector2>(); for (int i = end; i >= 0; i = back[i]) way.Add(P(i)); way[way.Count - 1] = mouth;
            for (int pass = 0; pass < 8; pass++) { var s = way.ToList(); for (int i = 1; i + 1 < way.Count; i++) s[i] = (way[i - 1] + 2 * way[i] + way[i + 1]) / 4; way = s; } return way;
        }
        static PlanDoc.Rect4 TownKeep => Together.Town.TownPlan.Keep;
    }
}
