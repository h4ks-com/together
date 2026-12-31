using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Together.Net;
using Together.Town;
using UnityEngine;
using PlanDoc = Together.Build.PlanDoc;

namespace Together.World
{
    /// <summary>-tg-laytest: the laid-out towns of the big land, stood in and walked through by a body's own size: every lane from end
    /// to end, the ground before every door, what is solid and what is not, things inside other things. Silent; nothing of hers read or saved.</summary>
    public class LayTest : MonoBehaviour
    {
        public static bool Asked => Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-laytest") >= 0;
        int _bad; void Say(bool ok, string s) { if (!ok) _bad++; Debug.Log($"[LayTest] {(ok ? "ok" : "WRONG")}: {s}"); }
        static bool Clear(Vector3 foot, out string by) { var c = Physics.OverlapCapsule(foot + Vector3.up * 0.75f, foot + Vector3.up * 1.45f, 0.26f, ~0, QueryTriggerInteraction.Ignore).FirstOrDefault(q => q.GetComponentInParent<Player.FirstPersonController>() == null); by = c == null ? null : c.GetComponentInParent<TownHouse>() is TownHouse h ? h.b.id + " (" + h.b.kind + ")" : c.name + " of " + c.transform.parent?.name; return c == null; }
        IEnumerator Start()
        {
            Build.HouseLayout.SaveEnabled = false; Finds.TestFresh(); var me = Media.Radio.LocalPlayer(); while (me == null) { yield return null; me = Media.Radio.LocalPlayer(); } NetGame.AutoWalkPaused = true; me.scripted = true;
            float t0 = Time.time; while ((!Town.Town.Ready || !Ground.HasBig || !Flora.Ready) && Time.time - t0 < 240) yield return null; var town = Town.Town.One; t0 = Time.time; while ((town.Shaping > 0 || TownYards.One == null || !TownYards.One.Solid) && Time.time - t0 < 60) yield return null;
            Say(TownLays.All.Length > 0, $"{TownLays.All.Length} towns laid out: {string.Join(", ", TownLays.All.Select(l => l.name))}; walls solid after {Time.time - t0:0.0} s; {TownYards.One?.Lengths} lengths of fence and wall in {TownYards.One?.Squares} squares");
            foreach (var l in TownLays.All)
            {
                // ---- not on the maps before one has been there
                Finds.TestFresh(); Say(!TownLays.Known(l.at.x, l.at.y), "its houses are not on the map yet"); var place = Finds.All.Find(q => q.name.Equals(l.name, StringComparison.OrdinalIgnoreCase)); Say(place != null, "it is one of the places to find"); if (place != null) { Finds.Add(place); Say(TownLays.Known(l.at.x, l.at.y), "found: now they are"); Finds.TestFresh(); }
                var mid = new Vector3(l.at.x, 0, l.at.y); mid.y = Ground.Field.At(mid.x, mid.z) + 0.2f; me.Warp(mid); Ground.FirmNow(mid); yield return new WaitForSeconds(3f); var F = Ground.Field; var hs = town.Plan.buildings.Where(b => b.style == TownPlan.Style.shore && l.Has(-b.x, -b.y)).ToList(); Say(hs.Count == l.houses.Length, $"{l.name}: {hs.Count} of {l.houses.Length} houses stand");
                int trees = 0, inHouse = 0, onLane = 0; foreach (var (it, sp) in Flora.Near(mid, 330)) { if (!l.Has(it.at.x, it.at.z)) continue; trees++; if (l.Under(it.at.x, it.at.z, 0.1f)) inHouse++; if (l.LaneOut(it.at.x, it.at.z) < 0) onLane++; } Say(inHouse == 0 && onLane == 0, $"{trees} trees, bushes and hedge plants; in a house {inHouse}, on a lane {onLane}");
                var bad = new List<string>(); foreach (var p in town.Plan.props) { if (!l.Has(-p.x, -p.y)) continue; foreach (var b in hs) if (b.Contains(p.P, 0.05f)) bad.Add($"{p.id} {p.kind} in {b.id} {b.kind}"); } Say(bad.Count == 0, $"no thing stands in a house{(bad.Count > 0 ? ": " + string.Join("; ", bad.Take(12)) : "")}");
                // ---- the way down to the trains: nothing stands in its hood, and whoever comes up gets to a lane
                foreach (var s in Deep.Stations.Where(q => l.Has(q.Front.x, q.Front.z)))
                {
                    var into = new HashSet<string>(); for (float u = 30.4f; u <= 41.9f; u += 0.5f) for (float v = -4.2f; v <= 4.21f; v += 0.6f) { var w = s.W(u, v, 0); var p = new Vector2(-w.x, -w.z); foreach (var b in hs) if (b.Contains(p, 0.3f)) into.Add($"{b.id} {b.kind} {b.name}"); foreach (var q in town.Plan.props) if ((q.P - p).sqrMagnitude < 0.5f) into.Add($"{q.id} {q.kind}"); if (l.LaneOut(w.x, w.z) < -0.3f) into.Add("a lane"); }
                    var f = s.Front; me.Warp(f + Vector3.up); Ground.FirmNow(f); yield return new WaitForSeconds(1.5f); f.y = F.At(f.x, f.z); var ahead = s.W(28.6f, -1.1f, 0); ahead.y = F.At(ahead.x, ahead.z); bool stood = Clear(ahead, out var who), way = Reach(l, F, ahead); Say(into.Count == 0 && stood && way, $"the way down to the trains: {(into.Count == 0 ? "nothing in its hood" : "in its hood " + string.Join(", ", into.Take(8)))}; before it {(stood ? "one can stand" : who + " is in the way")}, {(way ? "and walk to a lane" : "with no way to a lane")}");
                }
                // ---- the ground, as far as one can stand on it: level under the houses, no holes
                var odd = new List<string>(); foreach (var b in hs) { float worst = 0; foreach (float u in new[] { -0.45f, 0, 0.45f }) { var p = b.Centre + b.Out * (b.D / 2 + 0.9f) + b.Side * (b.W * u * 0.6f); worst = Mathf.Max(worst, Mathf.Abs(F.At(-p.x, -p.y) - b.z)); } if (worst > 0.55f) odd.Add($"{b.id} {b.kind} {worst:0.00} m"); } Say(odd.Count <= 4, $"the ground before the houses is at their doorstep (more than half a meter off at {odd.Count}{(odd.Count > 0 ? ": " + string.Join(", ", odd.Take(10)) : "")})");
                // ---- before each house's front there is room to stand, and it is not walled in: some way from there to a lane is open
                int open = 0; var shut = new List<string>(); foreach (var b in hs)
                {
                    bool got = false; string by = null; Ground.FirmNow(PlanDoc.World(b.x, b.y, b.z)); if ((b.at() - mid).sqrMagnitude > 1) { me.Warp(b.at() + Vector3.up * 3); yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate(); }
                    for (float o = 0.7f; o < 2.2f && !got; o += 0.5f) for (float u = -0.35f; u <= 0.36f && !got; u += 0.175f) { var p = b.Centre + b.Out * (b.D / 2 + o) + b.Side * (b.W * u); var w = PlanDoc.World(p.x, p.y, 0); w.y = F.At(w.x, w.z); if (!Clear(w, out var q)) { by ??= q; continue; } if (Reach(l, F, w)) got = true; else by ??= "no way to a lane"; }
                    if (got) open++; else shut.Add($"{b.id} {b.kind} {b.name}: {by}");
                }
                Say(shut.Count == 0, $"{open} of {hs.Count} houses can be walked up to from a lane{(shut.Count > 0 ? "; not: " + string.Join("; ", shut.Take(16)) : "")}");
                // ---- the lanes
                foreach (var way in l.ways)
                {
                    float len = 0, step = 0, steep = 0, was = float.NaN; int stuck = 0; string first = null; for (int i = 0; i + 1 < way.pts.Length; i++)
                    {
                        Vector2 a = way.pts[i], b = way.pts[i + 1]; float d = (b - a).magnitude; if (d < 0.01f) continue; int n = Mathf.Max(1, Mathf.CeilToInt(d / 0.5f)); if (i % 6 == 0) { var q = new Vector3(a.x, F.At(a.x, a.y) + 2, a.y); me.Warp(q); Ground.FirmNow(q); yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate(); }
                        for (int k = 0; k < n; k++) { var p = Vector2.Lerp(a, b, k / (float)n); var foot = new Vector3(p.x, F.At(p.x, p.y), p.y); if (foot.y < l.water - 0.3f) continue; if (Physics.Raycast(foot + Vector3.up * 0.6f, Vector3.down, out var h, 3, ~0, QueryTriggerInteraction.Ignore)) foot.y = h.point.y; if (!float.IsNaN(was)) { float up = Mathf.Abs(foot.y - was); step = Mathf.Max(step, up); steep = Mathf.Max(steep, up / (d / n)); } was = foot.y;
                            if (!Clear(foot, out var by)) { bool round = false; var side = new Vector2(-(b - a).y, (b - a).x).normalized; for (float o = 0.5f; o <= way.pts[i].z && !round; o += 0.35f) for (int e = -1; e <= 1; e += 2) { var q = p + side * (o * e); var f2 = new Vector3(q.x, F.At(q.x, q.y), q.y); if (Clear(f2, out _)) round = true; } if (!round) { stuck++; first ??= $"{by} at {p.x - l.at.x:0},{p.y - l.at.y:0}"; } } }
                        len += d;
                    }
                    Say(stuck == 0 && step < 0.42f, $"{way.name}: {len:0} m, the biggest step {step:0.00} m, the steepest {steep * 100:0} %{(stuck > 0 ? $"; blocked at {stuck} spots, first by {first}" : "")}");
                }
                // ---- the jetties carry, over the water
                int dry = 0; float low = 9, high = -9; foreach (var j in l.jetties) for (int i = 1; i < 8; i++) { var p = Vector2.Lerp(j.a, j.b, i / 8f) + l.at; if (Physics.Raycast(new Vector3(p.x, l.water + 3, p.y), Vector3.down, out var h, 6, ~0, QueryTriggerInteraction.Ignore)) { low = Mathf.Min(low, h.point.y - l.water); high = Mathf.Max(high, h.point.y - l.water); if (h.point.y > l.water + 0.5f) dry++; } } Say(dry == l.jetties.Length * 7, $"one stands dry on {dry} of {l.jetties.Length * 7} spots of its {l.jetties.Length} jetties ({low:0.00} to {high:0.00} m over the water)");
                // ---- walls are walls, all of them
                int thin = 0; foreach (var b in hs) { var c = b.at() + Vector3.up * 1.2f; var o = new Vector3(-b.Out.x, 0, -b.Out.y); if (b.kind == "hall" || b.kind == "cartshed" || b.kind == "smithy" || b.kind == "boathouse") continue; if (!Physics.Raycast(c - o * (b.D / 2 + 4), o, out var h, b.D + 6, ~0, QueryTriggerInteraction.Ignore)) { thin++; } } Say(thin == 0, $"nobody walks through a back wall ({thin} without)");
                // ---- changed in build mode: one house gone, the ground under it a slope again; and put back as it was
                {
                    var b = hs.First(q => q.kind == "row"); var at = b.at(); float g0 = F.At(at.x, at.z); var keep = TownEdits.Now; bool did = TownEdits.Commit(TownEdits.With(b.id, (TownPlan.Building)null)); yield return new WaitForSeconds(2f); float g1 = Ground.Field.At(at.x, at.z); bool gone = town.Building(b.id) == null; TownEdits.Commit(keep); yield return new WaitForSeconds(2f); float g2 = Ground.Field.At(at.x, at.z); Say(did && gone && town.Building(b.id) != null && Mathf.Abs(g2 - g0) < 0.02f, $"{b.id} taken down and put back: the ground {g0:0.00}, {g1:0.00}, {g2:0.00} m");
                }
            }
            // ---- one shape asked for by several at a time, and needed at once (the physics dies of two threads at one shape, and the game with it)
            {
                int was = Together.World.Solids.Shared, now = Together.World.Solids.Hurried, stood = 0; var from = new[] { "kitchen_sink_unit", "fridge_retro", "sideboard", "trunk_vintage", "record_cabinet_fitted", "nightstand_round", "modern_coffee_table_01", "kitchen_base_single", "trash_can", "shore_barrel", "shore_well" }.Select(q => Resources.Load<GameObject>("Catalogue/" + q)).Where(q => q != null).SelectMany(q => q.GetComponentsInChildren<MeshFilter>(true)).Select(q => q.sharedMesh).Where(q => q != null && q.isReadable && q.vertexCount > 1500).Distinct().Take(12).ToList();
                for (int round = 0; round < 12; round++)
                {
                    var fresh = from.Select(q => Instantiate(q)).ToList(); var a = Together.World.Solids.Ready(fresh); var b2 = Together.World.Solids.Ready(fresh); var c2 = Together.World.Solids.Ready(fresh.Take(5)); var made = new List<GameObject>();
                    foreach (var m in fresh) { Together.World.Solids.Now(m); var g = new GameObject("a shape"); g.transform.position = Vector3.down * 900; g.AddComponent<MeshCollider>().sharedMesh = m; made.Add(g); if (g.GetComponent<MeshCollider>().bounds.size.sqrMagnitude > 0) stood++; }
                    while (!a.IsCompleted || !b2.IsCompleted || !c2.IsCompleted) yield return null; foreach (var g in made) Destroy(g); foreach (var m in fresh) Destroy(m); yield return null;
                }
                Say(from.Count > 5 && stood == from.Count * 12 && Together.World.Solids.Shared - was >= from.Count * 12, $"{from.Count} shapes asked for by three at a time, twelve times over, and used at once: {stood} stand, {Together.World.Solids.Shared - was} were in hand already, {Together.World.Solids.Hurried - now} waited for");
            }
            Debug.Log($"[LayTest] done: {_bad} wrong");
        }
        /// <summary>From a spot, is there an open way to a lane (over the ground, half a meter at a time, no more than so far)?</summary>
        static bool Reach(TownLay l, GroundField F, Vector3 from)
        {
            var seen = new HashSet<(int, int)>(); var q = new Queue<(int, int, float)>(); q.Enqueue((0, 0, from.y)); seen.Add((0, 0)); while (q.Count > 0 && seen.Count < 60000)
            {
                var (i, j, y) = q.Dequeue(); float x = from.x + i * 0.5f, z = from.z + j * 0.5f; if (l.LaneOut(x, z) < -0.2f) return true;
                foreach (var (a, b) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }) { var k = (i + a, j + b); if (seen.Contains(k)) continue; float nx = from.x + k.Item1 * 0.5f, nz = from.z + k.Item2 * 0.5f, ny = F.At(nx, nz); if (Mathf.Abs(ny - y) > 0.45f || ny < l.water - 0.5f) continue; seen.Add(k); if (!Clear(new Vector3(nx, ny, nz), out _)) continue; q.Enqueue((k.Item1, k.Item2, ny)); }
            }
            return false;
        }
    }
    static class LayTestX { public static Vector3 at(this TownPlan.Building b) => PlanDoc.World(b.x, b.y, b.z); }
}
