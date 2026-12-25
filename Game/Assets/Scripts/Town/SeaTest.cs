using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.World;
using UnityEngine;

namespace Together.Town
{
    /// <summary>-tg-seatest: where the sea's swell can come up through the ground. The sea lies at one height and rises and
    /// falls a little; ground that lies within that little of it, and nearly level, is flooded and drained by turns (her
    /// "puddle that rises up and goes back down"). Measured every half metre round her home and over the whole island.
    /// Silent, nothing saved.</summary>
    public class SeaTest : MonoBehaviour
    {
        public static string Role() => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-seatest") >= 0 ? "on" : null;
        static void Log(string s) => Debug.Log("[SeaTest] " + s);

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; float until = Time.time + 120f;
            while (!(Ground.Ready && Ground.HasIsland) && Time.time < until) yield return null;
            yield return new WaitForSeconds(3f);
            if (!Ground.HasIsland) { Log("done: 1 wrong (no island)"); yield break; }
            var home = StreetDoc.Home; var mid = new Vector2((home.x0 + home.x1) / 2, (home.y0 + home.y1) / 2);
            int wrong = 0; var town = Town.One; if (town == null) { Log("done: 1 wrong (no town)"); yield break; }
            { var away = mid + new Vector2(0, 0); float least = 1, most = 0; for (int i = 0; i < 4000; i++) { var p = mid + new Vector2((i % 80 - 40) * 40f, (i / 80 - 25) * 40f); float c = town.Calm(p); least = Mathf.Min(least, c); most = Mathf.Max(most, c); } Log($"how much of the swell reaches a spot: from {least:0.00} (by the shore) to {most:0.00} (open water) over 3 km around her home"); if (most < 0.99f) wrong++; }
            foreach (var (name, R) in new[] { ("within 300 m of her home", 300f), ("within 1500 m", 1500f) })
            {
                const float S = 0.5f, Cell = 8f; float step = R > 400 ? 1f : S; int n = Mathf.RoundToInt(R / step);
                var cells = new Dictionary<(int, int), (int all, int level, float lo, float hi)>(); long band = 0, level = 0, looked = 0;
                for (int j = -n; j <= n; j++)
                {
                    for (int i = -n; i <= n; i++)
                    {
                        var p = mid + new Vector2(i * step, j * step); float h = Ground.Height(p); if (float.IsNaN(h)) continue; looked++;
                        float reach = Town.Swell * town.Calm(p); if (reach < 0.004f || Mathf.Abs(h - TownPlan.Sea) > reach) continue;      // (under 4 mm: no more than a ripple)
                        float hx = Ground.Height(p + new Vector2(S, 0)), hy = Ground.Height(p + new Vector2(0, S)); if (float.IsNaN(hx) || float.IsNaN(hy)) continue;
                        float slope = Mathf.Sqrt((hx - h) * (hx - h) + (hy - h) * (hy - h)) / S; bool flat = slope < 0.12f;      // (under 7 degrees: the swell's 22 cm runs 2 m and more across it)
                        band++; if (flat) level++;
                        var key = (Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.y / Cell)); cells.TryGetValue(key, out var c);
                        cells[key] = (c.all + 1, c.level + (flat ? 1 : 0), c.all == 0 ? h : Mathf.Min(c.lo, h), c.all == 0 ? h : Mathf.Max(c.hi, h));
                    }
                    if ((j & 63) == 0) yield return null;
                }
                float a = step * step;
                Log($"{name}: {looked * a / 10000f:0.0} hectares of ground looked at; {band * a:0} m² lies within the swell's reach of the sea's height there, of which {level * a:0} m² is nearly level (flooded and drained by turns)");
                foreach (var kv in cells.Where(c => c.Value.level * a >= 4f).OrderBy(c => (new Vector2((c.Key.Item1 + 0.5f) * Cell, (c.Key.Item2 + 0.5f) * Cell) - mid).magnitude).Take(R > 400 ? 6 : 14))
                {
                    var c = new Vector2((kv.Key.Item1 + 0.5f) * Cell, (kv.Key.Item2 + 0.5f) * Cell); var w = PlanDoc.World(c.x, c.y, 0);
                    Log($"  {(c - mid).magnitude:0} m from her home's middle (world {w.x:0}, {w.z:0}): {kv.Value.level * a:0} m² nearly level in an {Cell:0} m square, ground {kv.Value.lo:0.00} to {kv.Value.hi:0.00}");
                }
                if (R < 400 && level * a > 2f) wrong++;
                if (R > 400) Log($"the whole of that: {(level * a > 50f ? "WRONG" : "ok")}: {level * a:0} m² nearly level within the swell's reach");
                if (R > 400 && level * a > 50f) wrong++;
            }
            Log($"done: {wrong} wrong");
        }
    }
}
