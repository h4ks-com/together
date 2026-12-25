using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Together.Build;
using Together.World;
using UnityEngine;

namespace Together.Town
{
    /// <summary>-tg-landdump "folder": the island as it really stands, written down for the tool that draws the big world
    /// (Art/world/world.py), so that the new land is drawn to fit this coast and this ground and not a guess at them.
    /// island_land.bin: every 4 m from (Z0, X0) up, row by row (z going north, x going east), four numbers a spot (32-bit):
    /// the ground as it stands (bed, in a canal), the land before anything was built on it, metres from the natural shore
    /// (over 0 on land), and what it is (1 canal, 2 paved, 4 sand, 8 under a building's level ground).
    /// island.json: where that is, and the buildings, streets, bridges, places, lines and canals. Silent, nothing saved.</summary>
    public class LandDump : MonoBehaviour
    {
        public static string Role()
        {
            var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-tg-landdump");
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
        }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; string to = Role(); float t0 = Time.realtimeSinceStartup;
            while (!Town.Ready && Time.realtimeSinceStartup - t0 < 180) yield return null;
            if (!Town.Ready) { Debug.Log("[LandDump] done: the island never stood"); yield break; }
            var land = Town.One.Land; var plan = Town.One.Plan; const float C = TownLand.C;
            int nx = Mathf.RoundToInt((TownPlan.X1 - TownPlan.X0) / C) + 1, nz = Mathf.RoundToInt((TownPlan.Y1 - TownPlan.Y0) / C) + 1;
            float x0 = -TownPlan.X1, z0 = -TownPlan.Y1, low = float.MaxValue, high = float.MinValue; int dry = 0;
            Directory.CreateDirectory(to);
            using (var f = new BinaryWriter(File.Create(Path.Combine(to, "island_land.bin"))))
                for (int j = 0; j < nz; j++)
                    for (int i = 0; i < nx; i++)
                    {
                        var p = new Vector2(-(x0 + i * C), -(z0 + j * C));
                        float at = land.At(p), wild = TownPlan.Wild(p), shore = TownPlan.Shore(p);
                        int what = 0, ci = Mathf.FloorToInt((p.x - TownPlan.X0) / C), cj = Mathf.FloorToInt((p.y - TownPlan.Y0) / C);
                        if (ci >= 0 && cj >= 0 && ci < land.nx && cj < land.ny && land.cut[cj * land.nx + ci]) what |= 1;
                        int mx = Mathf.FloorToInt((p.x - TownPlan.X0) / TownLand.MapScale.x), my = Mathf.FloorToInt((p.y - TownPlan.Y0) / TownLand.MapScale.y);
                        if (mx >= 0 && my >= 0 && mx < TownLand.MW && my < TownLand.MH) { var c = land.map[my * TownLand.MW + mx]; if (c.a <= 127 && (c.r > 127 || c.g > 127)) what |= 2; if (c.a <= 127 && c.b > 127) what |= 4; }
                        if (Mathf.Abs(at - wild) > 0.02f && at > TownPlan.Sea) what |= 8;
                        f.Write(at); f.Write(wild); f.Write(shore); f.Write((float)what);
                        low = Mathf.Min(low, at); high = Mathf.Max(high, at); if (at > TownPlan.Sea) dry++;
                    }
            float[] V(Vector2 q) => new[] { q.x, q.y };
            var all = new Dictionary<string, object>
            {
                ["x0"] = x0, ["z0"] = z0, ["step"] = C, ["nx"] = nx, ["nz"] = nz, ["sea"] = TownPlan.Sea, ["street"] = TownPlan.Street,
                ["keep"] = new[] { TownPlan.Keep.x0, TownPlan.Keep.y0, TownPlan.Keep.x1, TownPlan.Keep.y1 },
                ["buildings"] = plan.buildings.Select(b => new { b.id, style = b.style.ToString(), b.x, b.y, b.ang, b.W, b.D, b.Height, b.z }).ToList(),
                ["strips"] = plan.strips.Select(s => new { s.ax, s.ay, s.bx, s.by, s.w, cover = s.cover.ToString() }).ToList(),
                ["bridges"] = plan.bridges.Select(b => new { a = V(b.a), b = V(b.b), b.w, b.deck, b.arch }).ToList(),
                ["places"] = plan.places.Select(q => new { q.name, q.alias, at = V(q.at) }).ToList(),
                ["lines"] = plan.lines.Select(l => new { l.id, l.kind, l.name, l.loop, pts = l.pts.Select(V).ToList(), stops = l.stops.Select(s => new { s.name, s.s }).ToList() }).ToList(),
                ["cuts"] = plan.cuts.Select(q => new[] { q.x0, q.y0, q.x1, q.y1 }).ToList(),
                ["flats"] = plan.flats.Select(q => new[] { q.p.x, q.p.y, q.r, q.z }).ToList(),
                ["pads"] = plan.pads.Select(q => new[] { q.c.x, q.c.y, q.Reach, q.z }).ToList(),
            };
            File.WriteAllText(Path.Combine(to, "island.json"), JsonConvert.SerializeObject(all));
            Debug.Log($"[LandDump] done: {nx} by {nz} spots every {C} m, from {low:0.0} to {high:0.0} m, {dry * C * C / 1e6f:0.00} km2 dry; {plan.buildings.Count} buildings, {plan.strips.Count} strips of paving");
        }
    }
}
