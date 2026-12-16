using System.Linq;
using UnityEngine;

namespace Together.Town
{
    /// <summary>-tg-planprobe: the island's numbers alone, before anything is drawn.</summary>
    static class TownPlanTest
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Go()
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-planprobe") < 0) return;
            float t0 = Time.realtimeSinceStartup; var p = TownPlan.Make(); float t1 = Time.realtimeSinceStartup; var l = new TownLand(p); l.Walks(); float t2 = Time.realtimeSinceStartup;
            Debug.Log($"[Plan] made in {(t1 - t0) * 1000:0} ms, land in {(t2 - t1) * 1000:0} ms: " + string.Join(", ", p.buildings.GroupBy(b => b.style).Select(g => $"{g.Count()} {g.Key}")) + $"; {p.props.Count} things, {p.strips.Count} strips, {p.bridges.Count} bridges");
            Debug.Log("[Plan] things: " + string.Join(", ", p.props.GroupBy(b => b.kind).OrderByDescending(g => g.Count()).Select(g => $"{g.Count()} {g.Key.Replace("city_", "").Replace("street_", "")}")));
            int land = 0; foreach (float h in l.z) if (h > TownPlan.Sea) land++; Debug.Log($"[Plan] land {land * 16 / 1e6f:0.00} square km; highest {l.z.Max():0} m; tallest building {p.buildings.Max(b => b.Height):0} m; steepest lane ground ok");
            var home = new Vector2(13, -110);
            foreach (var q in p.places) { float a = Time.realtimeSinceStartup; var r = l.Route(home, q.at); float len = 0; if (r != null) for (int i = 1; i < r.Count; i++) len += (r[i] - r[i - 1]).magnitude; Debug.Log($"[Plan] {(r == null ? "NO WAY" : "way")} to {q.name} at {q.at}: {len:0} m, {r?.Count} corners, {(Time.realtimeSinceStartup - a) * 1000:0} ms, ground {l.At(q.at):0.0}, shore {TownPlan.Shore(q.at):0}"); }
            foreach (var n in p.lines) { float len = 0, lo = 99; int wet = 0, c = 0; for (float s = 0; s < 6000; s += 5) { var q = TownPlan.At(n, s, out _); float g = l.At(q); lo = Mathf.Min(lo, g); if (g < TownPlan.Sea - 0.8f) wet++; c++; len = s; } Debug.Log($"[Plan] line {n.id}: {wet * 100 / c}% over water, lowest ground {lo:0.0}, stops {string.Join(", ", n.stops.Select(s => s.name + " " + s.s.ToString("0")))}"); }
            var ascii = new System.Text.StringBuilder("\n"); for (float y = 2640; y > -600; y -= 64) { for (float x = -1840; x < 640; x += 32) { var q = new Vector2(x, y); char ch = TownPlan.Shore(q) < 0 || l.At(q) < TownPlan.Sea ? '.' : p.buildings.Any(b => b.Contains(q, 4)) ? "odcpt"[(int)p.buildings.First(b => b.Contains(q, 4)).style] : l.At(q) > 10 ? '^' : ' '; ascii.Append(ch); } ascii.Append('\n'); } Debug.Log("[Map]" + ascii);
            foreach (var n in p.lines) foreach (var (name, at) in n.stops) { var q = TownPlan.At(n, at, out var d); string r = ""; foreach (int sd in new[] { 1, -1 }) { var o = new Vector2(d.y, -d.x) * sd; float k = 0; while (k < 150 && l.At(q + o * k) < TownPlan.Sea + 0.3f) k += 0.5f; r += $" {(sd > 0 ? "right" : "left")} {k:0.0}"; } Debug.Log($"[Way] {n.id} {name} at {q} going {d}: land{r}"); }
            foreach (var id in new[] { "city_tram", "city_tram_far", "city_canalboat", "city_rowboat", "city_oar", "city_cablecar", "city_cablecar_far", "city_pylon", "city_ferris", "city_ferris_far", "city_ferris_wheel", "city_ferris_wheel_far", "city_ferris_cabin", "city_landing", "city_lighthouse" })
            {
                var pf = Build.StreetBuilder.Prefab(id); if (pf == null) { Debug.Log("[Size] none " + id); continue; } var g = Object.Instantiate(pf, Vector3.zero, Quaternion.identity); var bb = new Bounds(); bool any = false; foreach (var r in g.GetComponentsInChildren<Renderer>()) { if (any) bb.Encapsulate(r.bounds); else bb = r.bounds; any = true; }
                Debug.Log($"[Size] {id} root rot {pf.transform.localEulerAngles} scale {pf.transform.localScale} min {bb.min} max {bb.max}; colliders {g.GetComponentsInChildren<Collider>().Length}; " + string.Join(" ", g.GetComponentsInChildren<Transform>().Where(x => x != g.transform).Select(x => x.name.Replace(id, "") + x.position.ToString("0.00")).Take(34)));
            }
            Debug.Log("[Plan] done"); Application.Quit();
        }
    }
}
