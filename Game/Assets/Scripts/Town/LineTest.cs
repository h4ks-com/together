using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Fly;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Town
{
    /// <summary>-tg-linetest: trams, boats, cable cars, rowing boats, the big wheel: silent, with numbers.</summary>
    public class LineTest : MonoBehaviour
    {
        int _bad; void Say(bool ok, string what) { if (!ok) _bad++; Debug.Log("[LineTest] " + (ok ? "ok: " : "WRONG: ") + what); }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] static void AheadOfBegin() => Together.GameScene.WhenIn(Begin);
        static void Begin() { if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-linetest") >= 0) new GameObject("Line test").AddComponent<LineTest>(); }
        static void Jump(double by) { if (System.Math.Abs(by) < 1.1) by += 0; Craft.ClockHeard(Craft.Now + by - 0.04); }
        static void To(Round r, int stop, double into) { double T = r.route.Period, want = r.route.Arrives(stop) + into, d = (want - r.Clock) % T; if (d < 2) d += T; Jump(d); }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; float t0 = Time.realtimeSinceStartup; while (!Town.Ready || Media.Radio.LocalPlayer() == null || Time.realtimeSinceStartup - t0 < 14) yield return null;
            var t = Town.One; var me = Media.Radio.LocalPlayer(); NetGame.AutoWalkPaused = true; me.GetComponent<CharacterController>().enabled = true; me.aiDriven = true; Physics.SyncTransforms();
            var rounds = Craft.ByKey.Values.OfType<Round>().ToList(); var rd = t.GetComponentInChildren<TownRounds>();
            foreach (var r in rd.routes.Values)
            {
                int hit = 0, shallow = 0, poke = 0; float low = 99, high = 0; string what = "", where = "", pokes = ""; var b = new Collider[24];
                for (float s = 0; s < r.length; s += 1.5f)
                {
                    var p = r.At(s); var f = r.At(s + 1) - r.At(s - 1); f.y = 0; var q = Quaternion.LookRotation(f); float g = t.Land.At(PlanDoc.Plan(p)); bool end = r.kind == "cable" && r.StopHere(s, 14) >= 0;
                    var (c, h) = r.kind == "tram" ? (p + Vector3.up * 1.95f, new Vector3(1.2f, 1.3f, 0.8f)) : r.kind == "boat" ? (p + Vector3.up * 1.0f, new Vector3(1.24f, 1.2f, 0.8f)) : (p + Vector3.down * 2.6f, new Vector3(1.2f, 1.25f, 1.4f));
                    int n = Physics.OverlapBoxNonAlloc(c, h, b, q, ~0, QueryTriggerInteraction.Ignore);
                    for (int i = 0; i < n; i++) if (b[i].GetComponentInParent<Craft>() == null && b[i].GetComponentInParent<FirstPersonController>() == null && !(end && b[i].transform.root != null && b[i].GetComponentInParent<LODGroup>() != null)) { hit++; string nm = b[i].transform.parent != null ? b[i].transform.parent.name + "/" + b[i].name : b[i].name; if (!what.Contains(nm) && what.Length < 160) { what += nm + " "; where += PlanDoc.Plan(p).ToString("0"); string fan = ""; for (float hx = 0.2f; hx <= 1.01f; hx += 0.2f) { fan += $" w{hx:0.0}:"; for (int lv = 0; lv < 5; lv++) { var cc = c + Vector3.up * h.y * (lv / 2f - 1) * 0.9f; fan += Physics.OverlapBox(cc, new Vector3(h.x * hx, 0.05f, h.z), q).Any(k => k == b[i]) ? "x" : "-"; } } Debug.Log($"[LineTest] dbg {b[i].GetType().Name} convex {(b[i] as MeshCollider)?.convex} bounds {b[i].bounds} at {p} fwd {f} colliders on it {b[i].GetComponents<Collider>().Length} mesh {(b[i] as MeshCollider)?.sharedMesh?.name}{fan}"); } break; }
                    if (n > 0 && r.kind == "boat" && b.Take(n).Any(k => k is TerrainCollider || Together.World.Ground.Is(k)) && hit < 4)
                    {
                        // (the ground across the boat's way here: every 25 cm out to 2 m each side, and whether the map has it as canal)
                        var side = Vector3.Cross(Vector3.up, f.normalized); string across = "";
                        for (float o = -2f; o <= 2.01f; o += 0.25f) { var w = p + side * o; var pl = PlanDoc.Plan(w); across += $" {o:0.00}:{Together.World.Ground.Height(pl):0.00}{(t.Land.At(pl) <= TownPlan.BedCut + 0.01f ? "c" : "")}"; }
                        Debug.Log($"[LineTest] boat at {PlanDoc.Plan(p):0.00} (water {p.y:0.00}, the hull's box from {c.y - h.y:0.00}): the ground across it{across}");
                        // (and what is solid of the ground's own tiles round it, straight down every 25 cm along and across)
                        foreach (var k in b.Take(n).Where(k => k is TerrainCollider))
                        {
                            string grid = "";
                            for (float u = -1.5f; u <= 1.51f; u += 0.25f) { grid += $"\n   along {u:+0.00;-0.00}:"; for (float o = -1.5f; o <= 1.51f; o += 0.25f) { var w = p + side * o + f.normalized * u; grid += k.Raycast(new Ray(w + Vector3.up * 20, Vector3.down), out var hh, 40) ? $" {hh.point.y:0.0}" : "   ."; } }
                            grid += "\n  and small boxes (20 cm, at the ground's height -0.2) that overlap it, by world z:";
                            for (float z = p.z - 1.5f; z <= p.z + 1.51f; z += 0.125f) { grid += $"\n   z {z:0.000}:"; for (float x = p.x - 1f; x <= p.x + 1.01f; x += 0.25f) grid += Physics.OverlapBox(new Vector3(x, -0.2f, z), new Vector3(0.05f, 0.3f, 0.05f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore).Contains(k) ? " x" : " ."; }
                            var tc = (TerrainCollider)k; Debug.Log($"[LineTest] {k.name} at {k.transform.position} size {tc.terrainData.size}; world z here {p.z:0.00}; solid squares around the boat (height, or . for none):{grid}");
                        }
                    }
                    if (r.kind == "boat" && g > TownPlan.Sea - 0.55f) shallow++; if (r.kind == "tram" && g > p.y - 0.01f) { poke++; if (pokes.Length < 60) pokes += $"{PlanDoc.Plan(p):0} {g - p.y:0.00} "; } if (r.kind == "cable" && !end) { low = Mathf.Min(low, p.y - 3.9f - g); high = Mathf.Max(high, p.y - 3.65f - g); }
                }
                Say(hit == 0 && shallow == 0 && poke == 0 && (r.kind != "cable" || low > 0.2f), $"{r.id}: {r.length:0} m, {r.Period / 60:0.0} minutes round, stops {string.Join(", ", r.stops.Select(x => x.name))}; touches {hit} ({what}{where}), shallow {shallow}, ground through the rails {poke} {pokes}" + (r.kind == "cable" ? $"; floor {low:0.0} to {high:0.0} m above the ground" : ""));
            }
            { var a = t.Plan.props.First(x => x.kind == "city_bridge_arch" && x.y > 744 && x.y < 752); var m = PlanDoc.World(a.x, a.y, TownPlan.Sea + 0.1f); Physics.queriesHitBackfaces = true; Physics.Raycast(m, Vector3.up, out var u, 12); var side = TownThings.Turn(a) * Vector3.right; string prof = ""; for (float k = -3.5f; k < 3.6f; k += 0.5f) prof += Physics.Raycast(m + side * k, Vector3.up, out var uu, 12) ? $" {uu.point.y - TownPlan.Sea:0.00}" : " -"; Physics.queriesHitBackfaces = false; Physics.Raycast(m + Vector3.up * 9, Vector3.down, out var dn, 12); Debug.Log($"[LineTest] an arch over a canal, up {a.up:0.0}: clear to {u.point.y - TownPlan.Sea:0.00} m above the water ({u.collider?.name}), crest {dn.point.y - TownPlan.Street:0.00} above the street; along its way:{prof}"); }
            // every stop of every line: in, and off again onto something to stand on
            foreach (var r in rd.routes.Values)
                for (int i = 0; i < r.stops.Count; i++)
                {
                    var v = rounds.First(x => x.route == r); To(v, i, 3); yield return null; yield return null; me.Warp(v.transform.position + Vector3.up * (r.kind == "cable" ? -3.5f : 1f)); yield return new WaitForSeconds(0.6f); if (v.AtStop != i) { Say(false, $"{v.label} isn't at {r.stops[i].name} but {v.AtStop}"); continue; }
                    bool on = me.Board(v, v.First(me.transform.position)); yield return new WaitForSeconds(0.4f); string no = v.Wait(); bool off = me.Disembark(out var why); yield return new WaitForSeconds(1f); float y = me.transform.position.y, g = t.Land.At(PlanDoc.Plan(me.transform.position));
                    Say(on && off && no == null && !me.Swimming && y > -0.9f, $"{v.label} at {r.stops[i].name}: in, and off at {PlanDoc.Plan(me.transform.position):0} {y:0.0} (ground {g:0.0}){(me.Swimming ? " SWIMMING" : "")} {no} {why}"); if (me.Aboard != null) { To(v, i, 3); yield return null; me.Disembark(out _); }
                }
            // a tram: ride, take over, stop, back up, let go, and it makes up its time
            var tram = rounds.First(x => x.Tram); To(tram, 0, 12); yield return null; yield return null; me.Warp(tram.transform.position + Vector3.up); me.Board(tram, -1); float t1 = Time.time; while (tram.AtStop >= 0 && Time.time - t1 < 10) yield return null; yield return new WaitForSeconds(9);
            float worst = 0; var last = tram.transform.position; string wd = tram.Whereabouts(); Say(tram.Velocity.magnitude > 5 && tram.Velocity.magnitude < 8.5f, $"the tram goes {tram.Velocity.magnitude:0.0} m/s, {wd}; stepping off: {tram.NotOff()}");
            me.TakeSpot(tram.HelmSpot); me.aiHelm = Vector3.forward; yield return new WaitForSeconds(5); bool drove = tram.Driven; float v1 = tram.Velocity.magnitude; me.aiHelm = Vector3.zero; tram.Keys = Vector2.zero; yield return new WaitForSeconds(2); me.LeaveSpot();
            t1 = Time.time; while (tram.Driven && Time.time - t1 < 30) { worst = Mathf.Max(worst, (tram.transform.position - last).magnitude / Mathf.Max(Time.deltaTime, 0.001f)); last = tram.transform.position; yield return null; } double lag = tram.Lag; yield return new WaitForSeconds(12); Say(drove && v1 > 5 && !tram.Driven && tram.Velocity.magnitude > 3 && System.Math.Abs(tram.Lag) < System.Math.Abs(lag) + 4, $"driven at {v1:0.0} m/s, let go, came to rest {lag:0.0} s late, going again at {tram.Velocity.magnitude:0.0}, {tram.Lag:0.0} s late");
            To(tram, 2, 2); yield return null; me.Disembark(out _); yield return null;
            // somebody on the rails
            To(tram, 0, 14); yield return null; yield return null; me.Warp(tram.transform.position + tram.transform.forward * 30 + Vector3.up * 0.4f); t1 = Time.time; float close = 99; while (Time.time - t1 < 14) { close = Mathf.Min(close, Vector3.Distance(tram.transform.position, me.transform.position)); yield return null; } bool waits = tram.Blocked && tram.Velocity.magnitude < 0.1f; me.Warp(me.transform.position + tram.transform.right * 6 + Vector3.up * 0.5f); yield return new WaitForSeconds(7);
            Say(waits && close > 7.2f && tram.Velocity.magnitude > 1, $"the tram waits for somebody on the rails ({close - 7.1f:0.0} m away) and goes on when they've gone ({tram.Velocity.magnitude:0.0} m/s)");
            // the ferry, steered aside and let go
            var ferry = rounds.First(x => x.route.id == "ferry"); To(ferry, 0, 20); yield return null; yield return null; me.Warp(ferry.transform.position + Vector3.up); me.Board(ferry, -1); yield return new WaitForSeconds(0.5f); me.aiHelm = Vector3.zero; me.TakeSpot(ferry.HelmSpot); me.aiDriven = true;
            me.aiHelm = Vector3.forward; yield return new WaitForSeconds(12); Say(ferry.Velocity.magnitude > 2, $"the ferry driven at {ferry.Velocity.magnitude:0.0} m/s"); me.aiHelm = Vector3.zero; me.LeaveSpot(); t1 = Time.time; while (ferry.Driven && Time.time - t1 < 30) yield return null; To(ferry, 1, 2); yield return null; me.Disembark(out _);
            // a cable car in the air
            var cab = rounds.First(x => x.Cable && x.route.id == "cable2"); To(cab, 0, 10); yield return null; yield return null; me.Warp(cab.transform.position + Vector3.down * 3.5f); me.Board(cab, -1); yield return new WaitForSeconds(24); string air = cab.NotOff(); Say(air != null && me.transform.position.y > 20, $"in the cable car {me.transform.position.y - t.Land.At(PlanDoc.Plan(me.transform.position)):0} m up: \"{air}\""); To(cab, 1, 2); yield return null; yield return null; me.Disembark(out _); yield return new WaitForSeconds(0.5f);
            // out of the station on foot
            { var l = t.Plan.lines.First(x => x.id == "cable2"); var d = (l.pts[1] - l.pts[0]).normalized; var from = me.transform.position; me.Warp(t.Land.On(l.pts[1] + d * 4.6f, 0.6f)); yield return new WaitForSeconds(0.4f); float py = me.transform.position.y - t.Land.At(l.pts[1]); me.SetLook(Quaternion.LookRotation(new Vector3(-d.x, 0, -d.y)).eulerAngles.y, 0); me.aiMove = new Vector3(0, 0, 2); yield return new WaitForSeconds(3); me.SetLook(Quaternion.LookRotation(new Vector3(d.x, 0, d.y)).eulerAngles.y, 0); float dn = me.transform.position.y - t.Land.At(l.pts[1]); yield return new WaitForSeconds(3); me.aiMove = Vector3.zero; float up = me.transform.position.y - t.Land.At(l.pts[1]); Say(py > 0.4f && dn < 0.2f && up > 0.4f, $"the station: platform {py:0.00}, down the steps {dn:0.00}, up again {up:0.00}"); }
            // a rowing boat
            var row = RowBoat.All[0]; me.Warp(row.transform.position + Vector3.up * 0.5f); me.Board(row, row.HelmSpot); var r0 = row.transform.position; foreach (var dd in new[] { row.transform.forward, -row.transform.forward }) { me.aiHelm = dd; yield return new WaitForSeconds(9); } me.aiHelm = Vector3.zero; float far = (row.transform.position - r0).magnitude; yield return new WaitForSeconds(5); me.LeaveSpot(); bool ro = me.Disembark(out var rw); yield return new WaitForSeconds(1.2f);
            Say(far > 2 && ro, $"rowed {far:0} m; out {(me.Swimming ? "into the water" : "onto the quay")} at {me.transform.position.y:0.0} {rw}");
            // the big wheel
            var stand = t.Plan.props.First(x => x.kind == "city_ferris"); var sq = TownThings.Turn(stand); me.Warp(t.Land.On(stand.P) + sq * new Vector3(0, 1.1f, -0.2f)); yield return new WaitForSeconds(1); float plat = me.transform.position.y - t.Land.At(stand.P); WheelCabin cabin = null; t1 = Time.time; while (cabin == null && Time.time - t1 < 30) { cabin = rd.wheel.cabins.OrderBy(x => x.High).First(); if (cabin.NotIn() != null || cabin.High > 0.15f) cabin = null; yield return null; }
            float gap = cabin == null ? -1 : Vector3.Distance(cabin.transform.TransformPoint(new Vector3(0, -2.51f, 0)), me.transform.position), step = cabin == null ? 0 : cabin.transform.position.y - 2.51f - t.Land.At(stand.P) - plat; bool got = cabin != null && me.Board(cabin, 1); yield return null; Jump(BigWheel.Turn / 2); yield return new WaitForSeconds(1); float top = me.transform.position.y; string wn = cabin?.NotOff(); Jump(BigWheel.Turn / 2); yield return new WaitForSeconds(1); if (me.AboardSpot >= 0) me.LeaveSpot(); bool wo = me.Disembark(out var ww); yield return new WaitForSeconds(0.8f);
            Say(got && wo && top > 20 && Mathf.Abs(step) < 0.35f && me.transform.position.y - t.Land.At(stand.P) > 0.5f, $"the big wheel: platform {plat:0.00} m, the cabin's floor {step:0.00} above it and {gap:0.0} m off; up at {top:0} m (\"{wn}\"); out on the platform at {me.transform.position.y - t.Land.At(stand.P):0.00} {ww}");
            Debug.Log(_bad == 0 ? "[LineTest] done: everything as it should be" : $"[LineTest] done: {_bad} wrong");
        }
    }
}
