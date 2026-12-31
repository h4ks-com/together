using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Net;
using Together.Town;
using UnityEngine;
using PlanDoc = Together.Build.PlanDoc;

namespace Together.World
{
    /// <summary>-tg-insidetest [part of a house's id or kind]: every house of the big land's towns gone into by a body's own size: through its doors, into
    /// every room, up its stairs and ladders; and looked at from inside, for faces that show their back and gaps with the sky in them. Silent; nothing of hers read or saved.</summary>
    public partial class InsideTest : MonoBehaviour
    {
        public static bool Asked => Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-insidetest") >= 0;
        int _bad; void Say(bool ok, string s) { if (!ok) _bad++; Debug.Log($"[InsideTest] {(ok ? "ok" : "WRONG")}: {s}"); }
        const float Step = 0.15f; static readonly RaycastHit[] _hits = new RaycastHit[24]; static readonly Collider[] _cols = new Collider[24];
        static bool Mine(Collider c) => c.GetComponentInParent<Player.FirstPersonController>() != null || c.GetComponentInParent<Door>() != null || c.name.StartsWith("Hatch_");
        static bool Clear(Vector3 foot, out string by) { int n = Physics.OverlapCapsuleNonAlloc(foot + Vector3.up * 0.66f, foot + Vector3.up * 1.42f, 0.23f, _cols, ~0, QueryTriggerInteraction.Ignore); by = null; for (int i = 0; i < n; i++) if (!Mine(_cols[i])) { by = _cols[i].name; return false; } return true; }
        static bool Floor(Vector3 near, out float y) { int n = Physics.RaycastNonAlloc(near + Vector3.up * 0.52f, Vector3.down, _hits, 1.2f, ~0, QueryTriggerInteraction.Ignore); float best = -1e9f; for (int i = 0; i < n; i++) if (!Mine(_hits[i].collider) && _hits[i].normal.y > 0.3f && _hits[i].point.y > best) best = _hits[i].point.y; y = best; return best > -1e8f; }

        IEnumerator Start()
        {
            Build.HouseLayout.SaveEnabled = false; Finds.TestFresh(); var me = Media.Radio.LocalPlayer(); while (me == null) { yield return null; me = Media.Radio.LocalPlayer(); } NetGame.AutoWalkPaused = true; me.scripted = true;
            float t0 = Time.time; while ((!Town.Town.Ready || !Ground.HasBig || !Flora.Ready) && Time.time - t0 < 240) yield return null; var town = Town.Town.One; t0 = Time.time; while (town.Shaping > 0 && Time.time - t0 < 60) yield return null;
            var args = Environment.GetCommandLineArgs(); int ai = Array.IndexOf(args, "-tg-insidetest"); string only = ai + 1 < args.Length && !args[ai + 1].StartsWith("-") ? args[ai + 1] : null;
            { int di = Array.IndexOf(args, "-tg-insidedump"); if (di >= 0) { System.IO.File.WriteAllText(args[di + 1], town.DumpInsides(System.IO.File.ReadAllLines(args[di + 2]).Select(x => x.Trim()).Where(x => x != ""))); Debug.Log("[InsideTest] done: written"); yield break; } }
            if (only == "host" || only == "guest") { yield return Net2(only == "host", town, me); yield break; }
            var F = Ground.Field; var all = town.Plan.buildings.Where(b => b.style == TownPlan.Style.shore && ShoreHouse.Roomy(b) && (only == null || b.id.Contains(only) || b.kind == only)).ToList(); Say(all.Count > 0, $"{all.Count} houses to go into"); int roomsAll = 0, roomsIn = 0; var kinds = new Dictionary<string, (int n, int bad)>(); var leaks = new Dictionary<string, int>(); long rays = 0;
            int fitted = 0, empty = 0, mapped = 0, mapOk = 0, tries = 0; string moved = null; Vector3 movedTo = default; foreach (var b in all)
            {
                string who = $"{b.id} ({b.kind}, {b.floors} fl, form {b.form}{(b.shop ? ", shop" : "")})"; var wrong = new List<string>(); var front = b.Centre + b.Out * (b.D / 2 + 1.6f); var at = PlanDoc.World(front.x, front.y, 0); at.y = F.At(at.x, at.z) + 0.1f; Ground.FirmNow(at); me.Warp(at); float t1 = Time.realtimeSinceStartup; while (town.RoomsOf(b.id) == null && Time.realtimeSinceStartup - t1 < 12) yield return null; var d = town.RoomsOf(b.id); if (d == null) { Say(false, who + ": its rooms never came"); continue; }
                while (!town.Furnished(b.id) && Time.realtimeSinceStartup - t1 < 30) yield return null; int stand = Placed.All.Keys.Count(k => k.StartsWith(Town.Town.Fitted + b.id + ":", StringComparison.Ordinal)), meant = town.FittingsOf(b.id); fitted += stand; if (meant == 0) empty++; if (stand != meant) wrong.Add($"{stand} of its {meant} things stand in it");
                yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate();
                // the plan itself
                float X0 = d.rooms.Min(r => r.x0), X1 = d.rooms.Max(r => r.x1), Y0 = d.rooms.Min(r => r.y0), Y1 = d.rooms.Max(r => r.y1); var land = PlanDoc.SiteLand; PlanDoc.SiteLand = new PlanDoc.Rect4(X0, Y0, X1, Y1); string no = d.Problem(); PlanDoc.SiteLand = land; if (no != null) wrong.Add("the plan: " + no); int stray = PlanDoc.FromJson(d.ToJson()).DropStrays(); if (stray > 0) wrong.Add($"{stray} openings in no wall"); bool round_ = ShoreHouse.Round(b); if (!d.openings.Any(o => o.facade && (o.kind == "door" || round_ && o.kind == "open"))) wrong.Add("no way in");
                // on foot, from before the door: the ground and floors a body can stand on, in steps
                Vector3 W(float x, float y, float z) => d.ToWorld(x, y, z); var seen = new Dictionary<(int, int, int), Vector3>(); var q = new Queue<Vector3>(); var inv = d.frame.inverse; (int, int, int) K(Vector3 w) { var l = inv.MultiplyPoint3x4(w); return (Mathf.RoundToInt(l.x / Step), Mathf.RoundToInt(l.z / Step), Mathf.RoundToInt(l.y / 0.45f)); }
                void Go(Vector3 w) { var k = K(w); { var l = inv.MultiplyPoint3x4(w); l.x = k.Item1 * Step; l.z = k.Item2 * Step; w = d.frame.MultiplyPoint3x4(l); } if (seen.ContainsKey(k)) return; seen[k] = w; q.Enqueue(w); }
                var ladders = town.OpenedOf(b.id).root.GetComponentsInChildren<Build.Ladder>(true); var climbed = new HashSet<Build.Ladder>(); bool began = false; for (float o = 0.7f; o < 2.4f; o += 0.2f) for (float u = -0.4f; u <= 0.41f; u += 0.1f) { var p = b.Centre + b.Out * (b.D / 2 + o) + b.Side * (b.W * u); var w = PlanDoc.World(p.x, p.y, 0); w.y = F.At(w.x, w.z); if (Floor(w, out float y)) { w.y = y; if (Clear(w, out _)) { Go(w); began = true; } } } if (!began) wrong.Add("nowhere to stand before it");
                var rx = d.frame.MultiplyVector(Vector3.right) * Step; var rz = d.frame.MultiplyVector(Vector3.forward) * Step; float lim = Mathf.Max(b.W, b.D) / 2 + 2.6f; var c0 = PlanDoc.World(b.x, b.y, b.z);
                while (q.Count > 0 && seen.Count < 90000)
                {
                    var w = q.Dequeue(); foreach (var s in new[] { rx, -rx, rz, -rz }) { var v = w + s; if (Mathf.Abs(v.x - c0.x) > lim || Mathf.Abs(v.z - c0.z) > lim || seen.ContainsKey(K(v))) continue; if (!Floor(v, out float y) || y - w.y > 0.40f || w.y - y > 0.55f) continue; v.y = y; if (seen.ContainsKey(K(v)) || !Clear(v, out _)) continue; Go(v); }
                    foreach (var l in ladders) if (!climbed.Contains(l) && Mathf.Abs(w.y - l.bottom.y) < 0.6f && new Vector2(w.x - l.bottom.x, w.z - l.bottom.z).magnitude < 0.75f)
                        { bool up = false; for (float r = 0; r < 1.3f && !up; r += 0.15f) for (int a = 0; a < 16 && !up; a++) { var v = l.top + Quaternion.Euler(0, a * 22.5f, 0) * Vector3.forward * r; if (Floor(v, out float y) && Mathf.Abs(y - l.top.y) < 0.6f) { v.y = y; if (Clear(v, out _)) { Go(v); up = true; } } } if (up) climbed.Add(l); }
                }
                foreach (var l in ladders) if (!climbed.Contains(l)) wrong.Add("a ladder nobody gets up");
                foreach (var r in d.rooms)
                {
                    var st = d.StoreyOf(r.storey); roomsAll++; int n = 0; foreach (var w in seen.Values) { var l = inv.MultiplyPoint3x4(w); float x = -l.x, y = -l.z; if (x > r.x0 && x < r.x1 && y > r.y0 && y < r.y1 && Mathf.Abs(l.y - st.z) < 0.35f && r.Contains(x, y)) n++; } float free = r.W * r.D * (r.round > 0 ? 0.785f : 1) - d.HolesInFloor(st.id).Sum(q0 => Mathf.Max(0, Mathf.Min(q0.x1, r.x1) - Mathf.Max(q0.x0, r.x0)) * Mathf.Max(0, Mathf.Min(q0.y1, r.y1) - Mathf.Max(q0.y0, r.y0))); float share = n * Step * Step / Mathf.Max(0.1f, free); if (n > 0) roomsIn++; if (n * Step * Step < Mathf.Min(0.8f, free * 0.14f) || share < 0.14f) wrong.Add($"{r.name} on {st.name} ({r.W:0.0} x {r.D:0.0}): only {n * Step * Step:0.0} square meters of it can be stood in{InTheWay(seen.Values, inv, r, st.z, rx, rz, K, seen)}");
                }
                foreach (var o in d.openings.Where(o => o.facade && o.kind == "door")) { var st = d.StoreyOf(o.storey); bool ns = o.axis == 'y'; int A = 0, B = 0; foreach (var w in seen.Values) { var l = inv.MultiplyPoint3x4(w); float x = -l.x, y = -l.z, along = ns ? x : y, across = (ns ? y : x) - o.pos; if (Mathf.Abs(along - o.at) > o.w / 2 || Mathf.Abs(l.y - st.z) > 0.7f) continue; if (across > 0.25f && across < 0.8f) A++; if (across < -0.4f && across > -1.1f) B++; } if (A == 0 || B == 0) wrong.Add($"the door {o.id.Substring(d.tag.Length)} ({o.w:0.00} wide) isn't come through ({A}, {B}){By(d, o, st.z)}"); }
                Measures(b, d, wrong, seen.Values); Cameras(d, wrong, seen.Values, me);
                if (b.kind == "windmill") { float ring = b.W / 2 + 0.05f; int out_ = seen.Values.Count(w => { var l = inv.MultiplyPoint3x4(w); return l.y > 3.1f && l.y < 3.6f && l.x * l.x + l.z * l.z > ring * ring; }); if (out_ < 60) wrong.Add($"the walk round it isn't come out on ({out_} places)");
                    // out on the walk, under the sails: they come to rest, none of them hanging where somebody stands; and go on afterwards
                    var sails = MillSails.Of(b.id); if (sails == null) wrong.Add("no sails"); else { float ct = ShoreHouse.CapTurn(b) * Mathf.Deg2Rad; me.Warp(inv.inverse.MultiplyPoint3x4(new Vector3(Mathf.Sin(ct) * 3.2f, ShoreHouse.WalkAt + 0.05f, Mathf.Cos(ct) * 3.2f))); float t2 = Time.realtimeSinceStartup; while (!(sails.Resting && sails.Rpm < 0.001f) && Time.realtimeSinceStartup - t2 < 9) yield return null; float took = Time.realtimeSinceStartup - t2; yield return new WaitForSeconds(0.5f); var sm = ShoreHouse.Sails(b, 3); float Low(float turned) { float l = 99; var by = Matrix4x4.Rotate(Quaternion.Euler(0, 0, turned)); for (int i = 0; i < sm.nv; i++) { var q = inv.MultiplyPoint3x4(sails.transform.TransformPoint(by.MultiplyPoint3x4(sm.v[i].p))); if (q.x * q.x + q.z * q.z < 3.8f * 3.8f) l = Mathf.Min(l, q.y - ShoreHouse.WalkAt); } return l; } float low = Low(0); int best = Enumerable.Range(-45, 90).OrderByDescending(q => Low(q)).First(); Say(true, $"the sails would be highest {best} degrees further on: {Low(best):0.00} m"); if (!sails.Resting || sails.Rpm > 0.001f) wrong.Add($"its sails don't rest for somebody on the walk ({sails.Rpm:0.0} a minute)"); else if (low < 1.9f || low > 90) wrong.Add($"its sails rest {low:0.00} m over the walk"); else Say(true, $"{b.id}: with somebody on the walk the sails rest after {took:0.0} s, {low:0.0} m over it"); me.Warp(at); t2 = Time.realtimeSinceStartup; while (sails.Rpm < 1 && Time.realtimeSinceStartup - t2 < 9) yield return null; if (sails.Rpm < 1) wrong.Add("its sails never go on"); } }
                // the companions' own way: a map drawn as theirs is, and on it a way from before the door into every room that stairs lead to
                {
                    var src = new List<UnityEngine.AI.NavMeshBuildSource>(); bool drawn = AI.AiAgent.OpenNavSources(town.OpenedOf(b.id), src, out var round); if (drawn && Mathf.Max(round.size.x, round.size.z) > b.W + b.D + 30) wrong.Add($"the map of it for companions is {round.size.x:0} by {round.size.z:0} m"); if (!drawn) wrong.Add("no map can be drawn of it");
                    else
                    {
                        var set = UnityEngine.AI.NavMesh.GetSettingsByID(0); set.agentRadius = 0.22f; set.agentHeight = 1.5f; set.agentClimb = 0.38f; set.agentSlope = 60f; var data = UnityEngine.AI.NavMeshBuilder.BuildNavMeshData(set, src, round, Vector3.zero, Quaternion.identity); var inst = UnityEngine.AI.NavMesh.AddNavMeshData(data); var path = new UnityEngine.AI.NavMeshPath();
                        var outP = b.Centre + b.Out * (b.D / 2 + 1.1f); var from = PlanDoc.World(outP.x, outP.y, 0); from.y = F.At(from.x, from.z); var doorO = d.openings.FirstOrDefault(o => o.facade && o.kind != "window"); if (doorO != null) { bool ns = doorO.axis == 'y'; from = ns ? d.ToWorld(doorO.at, doorO.pos + (doorO.pos < 0 ? -0.95f : 0.95f), 0) : d.ToWorld(doorO.pos + (doorO.pos < 0 ? -0.95f : 0.95f), doorO.at, 0); from.y = F.At(from.x, from.z); }
                        if (!UnityEngine.AI.NavMesh.SamplePosition(from, out var h0, 1.0f, -1)) wrong.Add("their map doesn't reach its door");
                        else foreach (var r in d.rooms)
                        {
                            var st = d.StoreyOf(r.storey); if (st.z > 1 && !d.stairs.Any() && !(b.kind == "windmill" && st.z < 4)) continue; mapped++; bool ok = false; foreach (var w in seen.Values) { var l = inv.MultiplyPoint3x4(w); if (-l.x < r.x0 + 0.3f || -l.x > r.x1 - 0.3f || -l.z < r.y0 + 0.3f || -l.z > r.y1 - 0.3f || Mathf.Abs(l.y - st.z) > 0.2f) continue; if (!UnityEngine.AI.NavMesh.SamplePosition(w, out var h1, 0.25f, -1)) continue; if (UnityEngine.AI.NavMesh.CalculatePath(h0.position, h1.position, -1, path) && path.status == UnityEngine.AI.NavMeshPathStatus.PathComplete) { ok = true; break; } if (++tries > 40) break; } tries = 0;
                            if (ok) mapOk++; else wrong.Add($"a companion finds no way to {r.name}");
                        }
                        UnityEngine.AI.NavMesh.RemoveNavMeshData(inst);
                    }
                }
                // from inside: what one sees must be the front of something
                yield return Look(b, d, who, wrong, leaks); rays += _rays;
                foreach (var p in Placed.All.Values) if (p != null && p.key != null && p.key.StartsWith(Town.Town.Fitted + b.id + ":", StringComparison.Ordinal)) foreach (var g in Mirrors.Untold(p.transform)) wrong.Add($"the mirror {g} of {p.catalogueId} would never show anything (nobody told World/Mirrors.cs of it)");
                var kv = kinds.TryGetValue(b.kind, out var kk) ? kk : (0, 0); kinds[b.kind] = (kv.Item1 + 1, kv.Item2 + (wrong.Count > 0 ? 1 : 0)); Say(wrong.Count == 0, $"{who}: {d.rooms.Count} rooms, {d.openings.Count(o => o.facade && o.kind == "window")} windows{(wrong.Count > 0 ? ": " + string.Join("; ", wrong.Take(9)) : "")}");
            }
            Say(roomsIn == roomsAll, $"{roomsIn} of {roomsAll} rooms gone into; kinds: {string.Join(", ", kinds.Select(k => $"{k.Key} {k.Value.n - k.Value.bad}/{k.Value.n}"))}; {rays / 1000}k looks"); foreach (var l in leaks.OrderByDescending(x => x.Value).Take(40)) Debug.Log($"[InsideTest] seen wrong: {l.Value} x {l.Key}");
            MeasuresDone(); var cost = Town.Town.IndoorCost; if (cost.Count > 0) { var by = cost.OrderByDescending(x => x).ToList(); Debug.Log($"[InsideTest] houses coming up: {by.Count} steps, {by.Sum():0} ms in all; the longest {string.Join(", ", by.Take(12).Select(x => x.ToString("0.0")))}; one in twenty over {by[by.Count / 20]:0.0} ms, half over {by[by.Count / 2]:0.0} ms"); }
            Say(mapOk == mapped, $"companions find their way to {mapOk} of {mapped} rooms (lofts with only a ladder not counted)");
            var fc = Town.Town.FurnishCost.OrderByDescending(x => x).ToList(); if (fc.Count > 0) Debug.Log($"[InsideTest] furnishing: {fitted} things, {empty} houses stand empty; {fc.Count} steps, the longest {string.Join(", ", fc.Take(12).Select(x => x.ToString("0.0")))}; one in twenty over {fc[fc.Count / 20]:0.0} ms, half over {fc[fc.Count / 2]:0.0} ms");
            // a thing somebody moved stays where it was put, and the rest of its house comes and goes without it
            { var p = Placed.All.Values.FirstOrDefault(x => x != null && x.key.StartsWith(Town.Town.Fitted, StringComparison.Ordinal)); if (p != null) { moved = p.key; var s = HouseLayout.Current(moved); s.pos += Vector3.up * 0.4f; movedTo = s.pos; HouseLayout.Apply(s, true); } }
            // going away: they come down again, and nothing of them stays
            var far = town.Plan.buildings.First(x => x.style == TownPlan.Style.shore); var l0 = TownLays.All[0]; me.Warp(new Vector3(l0.at.x + 900, 200, l0.at.y + 500)); yield return new WaitForSeconds(9f); Say(town.RoomsUp.up == 0 && !Door.All.Any(x => x != null && x.streamed), $"gone away: {town.RoomsUp.up} houses' rooms still stand, {Door.All.Count(x => x != null && x.streamed)} doors");
            { int left = Placed.All.Keys.Count(k => k.StartsWith(Town.Town.Fitted, StringComparison.Ordinal)); int kept = Placed.All.Values.Count(x => x != null && x.key != null && x.key.StartsWith(Town.Town.Fitted, StringComparison.Ordinal) && HouseLayout.Has(x.key)); Say(left == kept && kept >= (moved != null ? 1 : 0) && kept < 12, $"their things are gone too, but for the one that was moved and what stood on it ({left} left{(left > 1 ? ": " + string.Join(", ", Placed.All.Values.Where(x => x != null && x.key != null && x.key.StartsWith(Town.Town.Fitted, StringComparison.Ordinal)).Take(8).Select(x => $"{x.key} {x.catalogueId}{(HouseLayout.Has(x.key) ? " (kept)" : "")} {Vector3.Distance(x.transform.position, me.transform.position):0} m")) : "")})"); }
            if (moved != null)
            {
                string id = moved.Substring(2, moved.LastIndexOf(':') - 2); var b = town.Building(id); var front = b.Centre + b.Out * (b.D / 2 + 1.6f); var at = PlanDoc.World(front.x, front.y, 0); at.y = F.At(at.x, at.z) + 0.1f; Ground.FirmNow(at); me.Warp(at); float t1 = Time.realtimeSinceStartup; while (!town.Furnished(id) && Time.realtimeSinceStartup - t1 < 30) yield return null;
                int n = Placed.All.Keys.Count(k => k.StartsWith(Town.Town.Fitted + id + ":", StringComparison.Ordinal)); Say(n == town.FittingsOf(id) && (Placed.All[moved].transform.position - movedTo).magnitude < 0.01f, $"back at {id}: {n} of {town.FittingsOf(id)} things, the moved one where it was put");
            }
            Debug.Log($"[InsideTest] done: {_bad} wrong");
        }

        // two games in one room: a door opened and a thing moved in one of them are so in the other, also when the rooms there weren't up at the time
        IEnumerator Net2(bool host, Town.Town town, Player.FirstPersonController me)
        {
            const string id = "stillmere-8"; var net = NetGame.Instance; var b = town.Building(id); var F = Ground.Field; float t = Time.time; while (!net.InRoom && Time.time - t < 90) yield return null; Say(net.InRoom, "in the room"); var front = b.Centre + b.Out * (b.D / 2 + 1.6f); var at = PlanDoc.World(front.x, front.y, 0); at.y = F.At(at.x, at.z) + 0.1f; var away = at + new Vector3(500, 60, 300);
            IEnumerator Go(Vector3 to, bool up) { Ground.FirmNow(to); me.Warp(to); float t1 = Time.time; while ((up ? !(town.RoomsOf(id) != null && town.Furnished(id)) : town.RoomsOf(id) != null) && Time.time - t1 < 40) yield return null; Say(town.RoomsOf(id) != null == up, up ? "its rooms stand" : "its rooms are gone here"); }
            Door D(int i) => Door.All.Where(x => x != null && x.streamed && x.name.Contains("T" + id + "_")).OrderBy(x => x.name, StringComparer.Ordinal).ElementAtOrDefault(i); string Key(int i) => Town.Town.Fitted + id + ":" + i; Vector3 Home(int i) => town.FittingAt(id, i);
            double Now() => DateTime.UtcNow.TimeOfDay.TotalSeconds;      // (both run on one computer: its clock)
            IEnumerator Till(double s) { while (Now() < s) yield return null; } yield return Go(at, true); double t0 = Math.Ceiling((Now() + 20) / 90.0) * 90; Debug.Log($"[InsideTest] begins at {t0:0} (now {Now():0.0}); {Door.All.Count(x => x != null && x.streamed)} doors, first {D(0)?.name}");
            yield return Till(t0); if (host) { net.RequestDoor(D(0), 1, true); Move(0); }
            yield return Till(t0 + 5); Say(D(0).State == 1, $"the door the host opened stands open ({D(0).State})"); Say(Moved(0), "what the host moved is where it was put"); if (!host) { net.RequestDoor(D(1), 1, true); Move(1); }
            yield return Till(t0 + 10); Say(D(1).State == 1, $"the door the guest opened stands open ({D(1).State})"); Say(Moved(1), "what the guest moved is where it was put");
            // (the host goes far off: as long as the guest is there, the house stands in the host's game too)
            if (host) { Ground.FirmNow(away); me.Warp(away); } yield return Till(t0 + 35); Say(town.RoomsOf(id) != null, "its rooms stand while somebody is there"); if (!host) { net.RequestDoor(D(0), 0); net.RequestDoor(D(2), 1, true); Move(2); }
            yield return Till(t0 + 40); if (host) { Say(D(0).State == 0 && D(1).State == 1 && D(2).State == 1, $"from afar: the doors are as the guest left them ({D(0).State}, {D(1).State}, {D(2).State})"); yield return Go(at, true); yield return new WaitForSeconds(2); Say(Moved(2) && Moved(0) && Moved(1), "back: all three things are where they were put"); int n = Placed.All.Keys.Count(k => k.StartsWith(Town.Town.Fitted + id + ":", StringComparison.Ordinal)); Say(n == town.FittingsOf(id), $"back: {n} of {town.FittingsOf(id)} things"); }
            else { yield return Till(t0 + 48); Ground.FirmNow(away); me.Warp(away); yield return Till(t0 + 60); yield return Go(at, true); yield return new WaitForSeconds(2); Say(D(0).State == 0 && D(1).State == 1 && D(2).State == 1, $"away and back: the doors are as they were left ({D(0).State}, {D(1).State}, {D(2).State})"); Say(Moved(2) && Moved(0) && Moved(1), "away and back: all three things are where they were put"); }
            yield return Till(t0 + 80); Debug.Log($"[InsideTest] done: {_bad} wrong");
            void Move(int i) { var s = HouseLayout.Current(Key(i)); s.pos = Home(i) + Vector3.up * 0.5f; net.SendHandPlace(s); }
            bool Moved(int i) => Placed.All.TryGetValue(Key(i), out var p) && p != null && (p.transform.position - Home(i) - Vector3.up * 0.5f).magnitude < 0.02f;
        }
        // what stops one from going further into a room
        static string InTheWay(IEnumerable<Vector3> been, Matrix4x4 inv, PlanDoc.Room r, float z, Vector3 rx, Vector3 rz, Func<Vector3, (int, int, int)> K, Dictionary<(int, int, int), Vector3> seen)
        {
            var by = new Dictionary<string, int>(); foreach (var w in been) { var l = inv.MultiplyPoint3x4(w); if (-l.x < r.x0 || -l.x > r.x1 || -l.z < r.y0 || -l.z > r.y1 || Mathf.Abs(l.y - z) > 0.35f) continue; foreach (var s in new[] { rx, -rx, rz, -rz }) { var v = w + s; if (seen.ContainsKey(K(v))) continue; string b; if (!Floor(v, out float y)) b = "no floor"; else { v.y = y; if (seen.ContainsKey(K(v))) continue; if (y - w.y > 0.4f || w.y - y > 0.55f) b = "a step of " + (y - w.y).ToString("0.0"); else if (Clear(v, out b)) b = "nothing"; } b ??= "?"; by[b] = by.TryGetValue(b, out int n) ? n + 1 : 1; } }
            return ": " + string.Join(", ", by.OrderByDescending(x => x.Value).Take(7).Select(x => $"{x.Key} {x.Value}"));
        }
        // what stands in the way just outside a door
        static string By(PlanDoc d, PlanDoc.Opening o, float z) { var s = new HashSet<string>(); foreach (float a in new[] { -0.9f, -0.5f, 0.5f, 0.9f }) foreach (float u in new[] { -0.2f, 0, 0.2f }) { var w = o.axis == 'y' ? d.ToWorld(o.at + u, o.pos + a, z) : d.ToWorld(o.pos + a, o.at + u, z); if (!Floor(w, out float y)) { s.Add("no floor"); continue; } w.y = y; if (!Clear(w, out var by)) s.Add(by + $" at {a:0.0} up {y:0.00}"); else s.Add($"free at {a:0.0}, up {y:0.00}"); } return " " + string.Join(", ", s.Take(8)); }
        int _rays, _told, _slips; readonly List<string> list = new List<string>();
        IEnumerator Look(TownPlan.Building b, PlanDoc d, string who, List<string> wrong, Dictionary<string, int> leaks)
        {
            // everything of it that is drawn, as shapes a ray meets, each side told from the other
            _rays = 0; list.Clear(); var root = new GameObject("Looked at"); root.transform.position = new Vector3(0, 900, 0); var shapes = new Dictionary<Collider, (string name, Vector3[] v, int[] t)>(); int layer = 2; var sides = new HashSet<(Vector3Int, Vector3Int)>(); (Vector3Int, Vector3Int) Side(Vector3 p, Vector3 n) => (Vector3Int.RoundToInt(p * 500), Vector3Int.RoundToInt(n * 4));
            void Take(string name, Vector3[] v, int[] t, int nt) { if (nt < 3) return; var g = new GameObject(name) { layer = layer }; g.transform.SetParent(root.transform, false); var me = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; me.vertices = v; var tt = new int[nt]; Array.Copy(t, tt, nt); me.triangles = tt; var c = g.AddComponent<MeshCollider>(); c.cookingOptions = MeshColliderCookingOptions.None; c.sharedMesh = me; shapes[c] = (name, v, tt); for (int i = 0; i + 2 < nt; i += 3) { var n = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]).normalized; for (int j = 0; j < 3; j++) sides.Add(Side(v[t[i + j]], n)); } }
            var hid = Town.Town.One.Hidden(b); var w = ShoreHouse.Inside(b, hid); void Mas(string name, Mason m) { var v = new Vector3[m.nv]; for (int i = 0; i < m.nv; i++) v[i] = m.v[i].p; Take(name, v, m.t, m.nt); Take("glass", v, m.t2, m.nt2); }
            { var m = new Mason(); ShoreHouse.Make(b, 3, hid, m, false, w.real); Mas("outside", m); } Mas("timbers", ShoreHouse.Carpentry(b, w).m); foreach (var o in w.plan.openings.Concat(w.more)) if (o.kind == "door") foreach (int half in o.w > 1.45f ? new[] { -1, 1 } : new[] { 0 }) Mas("door", ShoreHouse.LeafOf(b, w.plan, o, half).m);
            var inv = d.frame.inverse; foreach (var mf in Town.Town.One.OpenedOf(b.id).houses[0].GetComponentsInChildren<MeshFilter>()) { if (mf.sharedMesh == null || !mf.sharedMesh.isReadable || mf.GetComponent<Door>() != null) continue; var to = inv * mf.transform.localToWorldMatrix; var v = mf.sharedMesh.vertices; for (int i = 0; i < v.Length; i++) v[i] = to.MultiplyPoint3x4(v[i]); string nm = mf.name; if (nm.StartsWith(d.tag)) nm = nm.Substring(d.tag.Length); nm = System.Text.RegularExpressions.Regex.Replace(nm.Replace(d.tag, ""), "[0-9]+", "#"); Take(nm, v, mf.sharedMesh.triangles, mf.sharedMesh.triangles.Length); }
            yield return new WaitForFixedUpdate(); bool back = Physics.queriesHitBackfaces; Physics.queriesHitBackfaces = true; int gaps = 0, backs = 0; var where = new Dictionary<string, (int n, string first)>(); var off = root.transform.position;
            // what is amiss with what one sees this way: nothing there at all, or the back of a thing that was made to be seen from its front
            string Amiss(Vector3 from, Vector3 dir, float x, float y, float z, out RaycastHit hit)
            {
                if (!Physics.Raycast(from, dir, out hit, 40, 1 << layer, QueryTriggerInteraction.Ignore)) { var lf = inv.MultiplyVector(Vector3.zero); bool gate = false; foreach (var o in d.openings) if (o.kind == "open") { bool ns = o.axis == 'y'; float dp = ns ? -dir.z : -dir.x, t = ((ns ? o.pos - y : o.pos - x)) / (Mathf.Abs(dp) < 1e-4f ? 1e-4f : dp); if (t > 0 && Mathf.Abs((ns ? x - dir.x * t : y - dir.z * t) - o.at) < o.w / 2 + 0.05f) gate = true; } if (b.kind == "roundbarn") { /* (out through one of its slits) */ float px = -dir.x, py = -dir.z, A = px * px + py * py, B = 2 * (x * px + y * py), G = x * x + y * y - 3.96f * 3.96f, t = (-B + Mathf.Sqrt(Mathf.Max(0, B * B - 4 * A * G))) / (2 * Mathf.Max(1e-5f, A)), hx = x + px * t, hy = y + py * t, hz = z + dir.y * t, ang = Mathf.Repeat(Mathf.Atan2(-hx, -hy) * Mathf.Rad2Deg, 360); if (hz > 1f && hz < 2f && new[] { 49.1f, 130.9f, 212.7f, 294.5f }.Any(q => Mathf.Abs(ang - q) < 3f)) gate = true; } if (gate) return null; return "nothing there"; } else { var s = shapes[hit.collider]; if (s.name == "glass") return null; int t = hit.triangleIndex * 3; Vector3 p0 = s.v[s.t[t]], n = Vector3.Cross(s.v[s.t[t + 1]] - p0, s.v[s.t[t + 2]] - p0); if (n.magnitude < 0.008f) return null; n = n.normalized; if (Vector3.Dot(n, dir) > 0.02f) { if (sides.Contains(Side(p0, -n)) && sides.Contains(Side(s.v[s.t[t + 1]], -n)) && sides.Contains(Side(s.v[s.t[t + 2]], -n))) return null; return "the back of " + s.name; } } return null;
            }
            foreach (var r in d.rooms)
            {
                var st = d.StoreyOf(r.storey); for (int i = 0; i < 6; i++)
                {
                    float x = Mathf.Lerp(r.x0, r.x1, new[] { 0.5f, 0.2f, 0.8f, 0.2f, 0.8f, 0.5f }[i]), y = Mathf.Lerp(r.y0, r.y1, new[] { 0.5f, 0.2f, 0.2f, 0.8f, 0.8f, 0.3f }[i]), z = st.z + (i == 5 ? 0.6f : 1.5f); if (r.round > 0) { float far = Mathf.Sqrt(x * x + y * y); if (far > r.round - 0.4f || far < 0.4f) { float q = (far < 0.4f ? 0.9f : r.round - 0.6f) / Mathf.Max(0.01f, far); if (far < 0.01f) { x = 0.4f; y = 0.8f; } else { x *= q; y *= q; } } } if ((r.Open || r.round > 0) && w.over(x, y) < z + 0.15f) z = st.z + 0.5f; if ((r.Open || r.round > 0) && w.over(x, y) < z + 0.15f) continue; if (w.hearths.Any(h => { var f = h.Foot; return x > f.x0 - 0.05f && x < f.x1 + 0.05f && y > f.y0 - 0.05f && y < f.y1 + 0.05f; })) continue; if (d.stairs.Any(h => { var f = d.Footprint(h); return x > f.x0 - 0.05f && x < f.x1 + 0.05f && y > f.y0 - 0.05f && y < f.y1 + 0.05f; })) continue; var from = off + new Vector3(-x, z, -y); from = off + PlanDoc.World(x, y, z); if (r.name == "Hayloft" && (new Vector2((x - 1.45f) / 1.5f, (y - 2.30f) / 1.1f).magnitude < 1 || new Vector2((x + 2.15f) / 1.1f, (y - 2.15f) / 1f).magnitude < 1)) continue; /* (in the hay) */
                    for (int k = 0; k < 420; k++)
                    {
                        float a = k * 2.39996f, up = 1 - 2 * (k + 0.5f) / 420; float fl = Mathf.Sqrt(1 - up * up); var dir = new Vector3(Mathf.Cos(a) * fl, up, Mathf.Sin(a) * fl); _rays++; string what = Amiss(from, dir, x, y, z, out var hit); if (what == null) continue;
                        // (a ray along the very edge between two faces slips between them: what isn't seen a millimeter beside it either is no hole)
                        var q1 = Vector3.Cross(dir, Mathf.Abs(dir.y) < 0.9f ? Vector3.up : Vector3.right).normalized * 0.0015f; var q2 = Vector3.Cross(dir, q1).normalized * 0.0015f; int too = 0; foreach (var o in new[] { q1, -q1, q2, -q2 }) if (Amiss(from + o, dir, x, y, z, out _) != null) too++; if (too < 2) { _slips++; continue; } if (hit.collider == null) gaps++; else backs++;
                        var h2 = hit.collider != null ? hit.point - off : from + dir * 3 - off; string spot = $"from {r.name}/{st.name} at x {-h2.x:0.00} y {-h2.z:0.00} z {h2.y:0.00}"; where[what] = where.TryGetValue(what, out var wn) ? (wn.n + 1, wn.first) : (1, spot); if (hit.collider == null) list.Add($"{what} {spot}, going {-dir.x:0.00} {-dir.z:0.00} up {dir.y:0.00}"); else { var s = shapes[hit.collider]; int t = hit.triangleIndex * 3; list.Add($"{what} {spot}, its corners {string.Join(" ", new[] { 0, 1, 2 }.Select(j => { var p = s.v[s.t[t + j]]; return $"({-p.x:0.000},{-p.z:0.000},{p.y:0.000})"; }))}"); } string key = b.kind + ": " + what; leaks[key] = leaks.TryGetValue(key, out int ln) ? ln + 1 : 1;
                    }
                }
            }
            // the floor of a room is its floor: nothing else lies over it, knee high, all across
            if (!ShoreHouse.Round(b)) foreach (var r in d.rooms)
            {
                float z = d.StoreyOf(r.storey).z; int all = 0, up = 0; string first = null; for (float x = r.x0 + 0.3f; x < r.x1 - 0.2f; x += 0.35f) for (float y = r.y0 + 0.3f; y < r.y1 - 0.2f; y += 0.35f)
                {
                    if (w.hearths.Any(h => { var f = h.Foot; return x > f.x0 - 0.5f && x < f.x1 + 0.5f && y > f.y0 - 0.5f && y < f.y1 + 0.5f; }) || d.stairs.Any(h => { var f = d.Footprint(h); return x > f.x0 - 0.1f && x < f.x1 + 0.1f && y > f.y0 - 0.1f && y < f.y1 + 0.1f; }) || d.hatches.Any(h => Mathf.Abs(h.x - x) < 0.6f && Mathf.Abs(h.y - y) < 0.6f) || r.Bare && w.over(x, y) < z + 1.5f) continue;
                    all++; if (Physics.Raycast(off + PlanDoc.World(x, y, z + 1f), Vector3.down, out var hit, 3, 1 << layer, QueryTriggerInteraction.Ignore) && hit.point.y - off.y - z > 0.06f) { up++; first ??= $"{shapes[hit.collider].name} {hit.point.y - off.y - z:0.00} over the floor at x {x:0.0} y {y:0.0}"; }
                }
                if (all > 6 && up > all / 12) wrong.Add($"{r.name}: {up} of {all} spots of its floor lie under something ({first})");
            }
            var told = new Dictionary<string, int>(); foreach (var s in list) { string k0 = s.Substring(0, s.IndexOf(" at x")); told[k0] = told.TryGetValue(k0, out int tn) ? tn + 1 : 1; if (told[k0] < (ShoreHouse.Round(b) ? 6 : 3) && _told++ < 150) Debug.Log("[InsideTest]   " + who + ": " + s); } Physics.queriesHitBackfaces = back; Destroy(root); foreach (var k in where.OrderByDescending(x => x.Value.n)) wrong.Add($"{k.Value.n} looks at {k.Key} ({k.Value.first})"); yield return null;
        }
    }
}
