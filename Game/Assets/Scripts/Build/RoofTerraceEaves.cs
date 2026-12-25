using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Together.Build
{
    /// <summary>
    /// Where the house's roof hangs out over the roof terrace (its edge past the attic's end wall, low at the terrace's
    /// two ends), the space between the deck (and the parapet's top) and the roof's underside is too low to stand in:
    /// someone landing there was wedged in it, every jump knocked their head on the roof and there was no walking out.
    /// That space is filled, unseen, up to the roof's own top: nobody gets in under it, and landing there is landing
    /// on the roof's edge. Worked out from the shapes themselves, every 10 cm, so it follows the roof wherever it is.
    /// </summary>
    public static class RoofTerraceEaves
    {
        const float Cell = 0.1f, Room = 2.0f, Reach = 0.26f;      // (room to stand: a person and a hand; reach: a person's half-width and a little)

        static bool IsRoof(Collider c) => c != null && c.name.StartsWith("Roof") && !c.name.StartsWith("RoofTerrace") && !c.name.StartsWith("RoofTerraceEaves");

        public static void Make()
        {
            var deck = Object.FindObjectsByType<Collider>(FindObjectsSortMode.None).FirstOrDefault(c => c.name == "RoofTerrace_Deck" && c.enabled);
            if (deck == null || GameObject.Find("RoofTerraceEaves") != null) return;
            Physics.SyncTransforms();
            var b = deck.bounds; float floor = b.max.y;
            var hold = new GameObject("RoofTerraceEaves"); hold.transform.SetParent(deck.transform.parent, true);
            int boxes = 0; float area = 0;
            var hits = new RaycastHit[16];
            // the roof's top straight down at a spot (NaN: no roof there)
            float RoofTop(float x, float z)
            {
                float t = float.NaN; int m = Physics.RaycastNonAlloc(new Vector3(x, floor + 30f, z), Vector3.down, hits, 30f, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < m; i++) if (IsRoof(hits[i].collider)) t = float.IsNaN(t) ? hits[i].point.y : Mathf.Max(t, hits[i].point.y);
                return t;
            }
            // 1. every 10 cm of the terrace: is something of the roof's within a standing person's height over it, or beside them?
            var cells = new List<(int row, float x, float z, bool under)>(); var rows = new List<float>();
            for (float z = b.min.z + Cell / 2 - Reach; z < b.max.z + Reach; z += Cell)
            {
                int row = rows.Count; rows.Add(z);
                for (float x = b.min.x + Cell / 2 - Reach; x < b.max.x + Reach; x += Cell)
                {
                    int n = Physics.SphereCastNonAlloc(new Vector3(x, floor + Reach + 0.02f, z), Reach, Vector3.up, hits, Room - 2 * Reach, ~0, QueryTriggerInteraction.Ignore);
                    bool near = false; for (int i = 0; i < n; i++) if (IsRoof(hits[i].collider)) { near = true; break; }
                    if (!near) continue;
                    // only where the terrace (its deck, or the parapet on it) is what is under: not the garden, not the attic
                    bool terrace = false; int d = Physics.RaycastNonAlloc(new Vector3(x, floor + 1.25f, z), Vector3.down, hits, 1.5f, ~0, QueryTriggerInteraction.Ignore);
                    for (int i = 0; i < d; i++) if (hits[i].collider.name.StartsWith("RoofTerrace_")) { terrace = true; break; }
                    if (!terrace) continue;
                    cells.Add((row, x, z, !float.IsNaN(RoofTop(x, z))));
                }
            }
            // 2. how high the roof is along each line (the slopes run north-south: one height all along a line east-west)
            var line = new float[rows.Count]; for (int r = 0; r < rows.Count; r++) line[r] = float.NaN;
            foreach (var c in cells) if (c.under && float.IsNaN(line[c.row])) line[c.row] = RoofTop(c.x, c.z);
            var inRoof = cells.Where(c => c.under).Select(c => c.x).DefaultIfEmpty(float.NaN).First();
            if (!float.IsNaN(inRoof)) for (int r = 0; r < rows.Count; r++) if (float.IsNaN(line[r])) line[r] = RoofTop(inRoof, rows[r]);
            // 3. the fill's top: under the roof, the roof's own top; beside it, the highest the roof gets within a person's
            // width (it climbs beside them: a shoulder would be under it), so whoever stands there stands clear of it
            int reachRows = Mathf.CeilToInt((Reach + 0.05f) / Cell);
            float TopOf((int row, float x, float z, bool under) c)
            {
                if (c.under) return line[c.row];
                float t = float.NaN;
                for (int r = Mathf.Max(0, c.row - reachRows); r <= Mathf.Min(rows.Count - 1, c.row + reachRows); r++) if (!float.IsNaN(line[r])) t = float.IsNaN(t) ? line[r] : Mathf.Max(t, line[r]);
                return t;
            }
            // 4. runs of one height along each line, a box each
            foreach (var g in cells.GroupBy(c => c.row))
            {
                var l = g.OrderBy(c => c.x).Select(c => (c.x, top: TopOf(c))).Where(c => !float.IsNaN(c.top) && c.top - floor > 0.1f).ToList();
                int s0 = 0;
                for (int i = 1; i <= l.Count; i++)
                {
                    if (i < l.Count && l[i].x - l[i - 1].x < Cell * 1.5f && Mathf.Abs(l[i].top - l[s0].top) < 0.005f) continue;
                    float x0 = l[s0].x - Cell / 2, x1 = l[i - 1].x + Cell / 2, top = l[s0].top;
                    var box = new GameObject("RoofTerraceEaves_fill");
                    box.transform.SetParent(hold.transform, false);
                    box.transform.SetPositionAndRotation(new Vector3((x0 + x1) / 2, (floor + top) / 2, rows[g.Key]), Quaternion.identity); box.transform.localScale = Vector3.one;
                    var bc = box.AddComponent<BoxCollider>(); bc.size = new Vector3(x1 - x0, top - floor, Cell);
                    boxes++; area += (x1 - x0) * Cell;
                    s0 = i;
                }
            }
            Physics.SyncTransforms();
            Debug.Log($"[House] the roof's low edge over the terrace is filled, unseen, up to the roof: {boxes} pieces over {area:0.00} m² of deck");
        }
    }
}
