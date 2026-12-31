using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Fly;
using Together.Net;
using Together.Town;
using Together.World;
using UnityEngine;
using UnityEngine.AI;

namespace Together.AI
{
    public partial class AiAgent
    {
        // ------------------------------------------------------------------ for checking (-tg-ai-deepprobe: by herself; -tg-ai-deepfollow: after somebody who rides)

        static bool _deepProbing;
        IEnumerator DeepProbe()
        {
            if (_deepProbing) yield break; _deepProbing = true; HouseLayout.SaveEnabled = false; NetGame.AutoWalkPaused = true; _me.GetComponent<CharacterController>().enabled = true; int bad = 0; void Say(bool ok, string s) { if (!ok) bad++; Debug.Log("[DeepAi] " + (ok ? "ok: " : "WRONG: ") + s); }
            float t0 = Time.time; while ((!Town.Town.Ready || !_navBuilt || _navStale || DeepRoad.One == null) && Time.time - t0 < 90) yield return null; yield return new WaitForSeconds(5); Application.targetFrameRate = 60;
            IEnumerator Trip(Deep.Station at, string tool, JObject a, Deep.Station to, bool up, float limit)
            {
                var job = Do(tool, a); float b = Time.time; while (!job.IsCompleted && Time.time - b < 30 && _tube == null) yield return null; string said = job.IsCompleted && !job.IsFaulted ? job.Result : "(going)"; Debug.Log($"[DeepAi]   {tool} {a.ToString(Newtonsoft.Json.Formatting.None)}: {said}"); var steps = new List<string>(); float skipped = 0, waits = 0; var trains = new List<string>(); bool sat = false;
                bool There() { var s = StationOf(_me.transform.position); return up ? s == null && Flat(to.Front - _me.transform.position).magnitude < 6f : s == to && to.L(_me.transform.position).z < 2f; }
                float traced = 0; while (Time.time - b < limit && !(There() && _tube == null && _me.Aboard == null))
                {
                    if (Time.time > traced && _corners != null) { traced = Time.time + 2; var p = _me.transform.position; var st = Deep.StationAt(p + Vector3.up * 0.6f); Debug.Log($"[DeepAi]   at {(st != null ? st.L(p).ToString("0.0") + " of " + st.name : p.ToString("0.0"))}, corner {_corner} of {_corners.Length}{(_corner < _corners.Length ? $" {(st != null ? st.L(_corners[_corner]) : _corners[_corner]):0.0}" : "")}, move {_me.aiMove:0.0}"); }
                    if (_tube != null) { string s = _tube.step.ToString(); if (steps.Count == 0 || steps[steps.Count - 1] != s) steps.Add(s); if (_tube.step == At.Wait) { waits += Time.deltaTime; var r = _tube.Now; var n = r == null ? null : DeepRoad.Next(r.on, 60).Where(q => q.train.route.id == "deep-" + r.line.id && q.stop == r.onStop).Select(q => (float?)q.secs).FirstOrDefault(); if (waits > 2f && n > 12f) { Craft.ClockHeard(Craft.Now + n.Value - 8f - 0.04); skipped += n.Value - 8; waits = 0; } } else waits = 0; if (_tube.step == At.Ride && _me.Aboard is Round q2) { sat |= _me.AboardSeated; if (!trains.Contains(q2.route.id)) trains.Add(q2.route.id); if (_tube.Now != null && q2.Until(_tube.Now.offStop) > 40 && Time.time - _tube.since > 6) { float d = q2.Until(_tube.Now.offStop) - 25; Craft.ClockHeard(Craft.Now + d - 0.04); skipped += d; _tube.since = Time.time + 20; } } }
                    else if (Time.time - b > 8 && _corners == null && _walk == null && _me.Aboard == null && Time.time - b > limit - 5) break; yield return null;
                }
                Say(There() && _me.Aboard == null, $"{at.name} to {to.name} ({tool}): {string.Join(" ", steps)}; trains {string.Join(", ", trains)}{(sat ? ", sat down" : "")}; {Time.time - b:0} s and {skipped:0} s skipped; now at {_me.transform.position:0.0}{(StationOf(_me.transform.position) is Deep.Station s2 ? $", {s2.L(_me.transform.position):0.0} of {s2.name}" : "")}, {Flat(to.Front - _me.transform.position).magnitude:0} m from its way down");
            }
            var from = Deep.Of("stillmere"); Ground.FirmNow(from.Front); _me.Warp(from.Front + Vector3.up * 0.3f); yield return new WaitForSeconds(3);
            yield return Trip(from, "take_underground", new JObject { ["to"] = "Dornhal" }, Deep.Of("dornhal"), true, 700);      // (a change of trains on the way)
            yield return Trip(Deep.Of("dornhal"), "walk_to", new JObject { ["target"] = "Dornhal station" }, Deep.Of("dornhal"), false, 300);
            yield return Trip(Deep.Of("dornhal"), "take_underground", new JObject { ["to"] = "Tolo station" }, Deep.Of("tolo"), true, 500);
            Debug.Log(bad == 0 ? "[DeepAi] done: everything right" : $"[DeepAi] done: {bad} WRONG");
        }

        /// <summary>Up a town's ladders on her own feet (-tg-ai-loftprobe): from before the door of a mill to what stands in its cap and out again, and up into the hay of a round barn.</summary>
        IEnumerator LoftProbe()
        {
            if (_deepProbing) yield break; _deepProbing = true; HouseLayout.SaveEnabled = false; NetGame.AutoWalkPaused = true; _me.GetComponent<CharacterController>().enabled = true; int bad = 0; void Say(bool ok, string s) { if (!ok) bad++; Debug.Log("[LoftAi] " + (ok ? "ok: " : "WRONG: ") + s); }
            float t0 = Time.time; while ((!Town.Town.Ready || !_navBuilt || _navStale) && Time.time - t0 < 120) yield return null; yield return new WaitForSeconds(4); Application.targetFrameRate = 60; var town = Town.Town.One;
            foreach (var id in new[] { "stillmere-5", "stillmere-9", "mill_hollow-0" })
            {
                var b = town.Plan.buildings.FirstOrDefault(q => q.id == id); if (b == null) { Say(false, id + " isn't there"); continue; }
                var front = b.Centre + b.Out * (b.D / 2 + 2.2f); var at = PlanDoc.World(front.x, front.y, 0); at.y = Ground.Field.At(at.x, at.z) + 0.1f; Ground.FirmNow(at); _me.Warp(at); var c0 = PlanDoc.World(b.Centre.x, b.Centre.y, 0); var b0at = new Vector3(c0.x, at.y, c0.z); float b0 = Time.time; while ((town.RoomsOf(id) == null || !town.Furnished(id) || !_rungs.Any(r => r.home == id && r.linked)) && Time.time - b0 < 40) yield return null; yield return new WaitForSeconds(2);
                Say(_rungs.Any(r => r.home == id && r.linked), $"{id}: its ladder is on her map after {Time.time - b0:0} s");
                foreach (var r in _rungs.Where(r => r.home == id)) { string On(Vector3 q) => NavMesh.SamplePosition(q, out var z, 1f, NavMesh.AllAreas) ? $"{(z.position - q).magnitude:0.00} off" : "off her map"; string Way(Vector3 a, Vector3 z) { var w = new NavMeshPath(); return NavMesh.SamplePosition(a, out var u, 1f, NavMesh.AllAreas) && NavMesh.SamplePosition(z, out var v, 1f, NavMesh.AllAreas) && NavMesh.CalculatePath(u.position, v.position, NavMesh.AllAreas, w) ? w.status.ToString() : "none"; } Debug.Log($"[LoftAi]   ladder: foot {r.ladder.bottom - b0at:0.00} {On(r.ladder.bottom)}, head {r.ladder.top - b0at:0.00} {On(r.ladder.top)}; to its foot {Way(at, r.ladder.bottom)}, up it {Way(r.ladder.bottom, r.ladder.top)}"); }
                var things = Placed.All.Where(k => k.Key.StartsWith(Town.Town.Fitted + id + ":", System.StringComparison.Ordinal) && k.Value != null).Select(k => k.Value).OrderByDescending(p => p.transform.position.y).ToList(); if (things.Count == 0) { Say(false, id + ": nothing stands in it"); continue; }
                var top = things.First(p => things[0].transform.position.y - p.transform.position.y < 1.2f && !things.Any(q => q != p && Flat(q.transform.position - p.transform.position).magnitude < 0.5f && q.transform.position.y < p.transform.position.y - 0.05f && p.transform.position.y - q.transform.position.y < 1f)); float up = top.transform.position.y;
                foreach (var (what, goal) in new[] { ("up to " + top.name, top.transform.position), ("out again", at) })
                {
                    var job = Walk(new Target { name = what, kind = "thing", point = goal, transform = what == "out again" ? null : top.transform, placed = what == "out again" ? null : top }, 1.1f); float b1 = Time.time, next = 0; while ((!job.IsCompleted || _corners != null) && Time.time - b1 < 90) { if (Time.time > next) { next = Time.time + (Time.time - b1 < 10 ? 0.4f : 3); var p = _me.transform.position; Debug.Log("[LoftAi]   doors: " + string.Join(", ", Door.All.Where(q => q != null && Flat(q.transform.position - p).magnitude < 3).Select(q => $"{q.name} {q.State} {q.transform.localEulerAngles.y:0}")) + $" move {_me.aiMove:0.0}"); Debug.Log($"[LoftAi]   at {b.Centre.x - 0:0.0} {p:0.00}, corner {_corner} of {_corners?.Length ?? 0}: {(_corners == null ? "" : string.Join(" ", _corners.Select(c => (c - b0at).ToString("0.00"))))}; she {p - b0at:0.00}"); } yield return null; }
                    var e = _me.transform.position; Debug.Log($"[LoftAi]   it stands at {goal - b0at:0.00}"); Say(Mathf.Abs(e.y - goal.y) < 1.3f && Flat(e - goal).magnitude < 2f, $"{id}: {what}: \"{(job.IsCompleted ? job.IsFaulted ? "FAULT " + job.Exception.InnerException : job.Result : "(still busy)")}\" after {Time.time - b1:0} s, {Flat(e - goal).magnitude:0.0} m from it and {e.y - goal.y:0.0} m over it");
                }
            }
            Debug.Log(bad == 0 ? "[LoftAi] done: everything right" : $"[LoftAi] done: {bad} WRONG");
        }

        /// <summary>Over the sea by herself, doing just what her own directions say (-tg-ai-ferryprobe): asked to walk to a place on another shore she is told which ferry goes.</summary>
        IEnumerator FerryProbe()
        {
            if (_deepProbing) yield break; _deepProbing = true; HouseLayout.SaveEnabled = false; NetGame.AutoWalkPaused = true; _me.GetComponent<CharacterController>().enabled = true; int bad = 0; void Say(bool ok, string s) { if (!ok) bad++; Debug.Log("[DeepAi] " + (ok ? "ok: " : "WRONG: ") + s); }
            float t0 = Time.time; while ((!Town.Town.Ready || !_navBuilt || _navStale || SeaLines.All.Count == 0 || SeaLines.All.Any(l => l.piers.Count < 2)) && Time.time - t0 < 120) yield return null; yield return new WaitForSeconds(8); Application.targetFrameRate = 60; string said = "";
            // (the clock is put forward to shortly before a ship is due, there or where she gets out)
            void Hurry(string stop, float to) { float best = 1e9f; foreach (var r in Craft.ByKey.Values.OfType<Round>().Where(r => r.Ship)) for (int i = 0; i < r.route.stops.Count; i++) if (r.route.stops[i].name == stop && (_me.Aboard == null || _me.Aboard == r)) { if (r.AtStop == i) return; best = Mathf.Min(best, r.Until(i)); } if (best < 1e8f && best > to + 6) Craft.ClockHeard(Craft.Now + best - to - 0.04); }
            IEnumerator Try(string tool, JObject a, float limit, System.Action each) { var job = Do(tool, a); float b = Time.time, next = 0; while (!job.IsCompleted && Time.time - b < limit) { if (Time.time > next) { next = Time.time + 3; each?.Invoke(); } yield return null; } said = job.IsCompleted ? job.IsFaulted ? "FAULT " + job.Exception.InnerException : job.Result : "(still busy)"; b = Time.time; while ((_corners != null || _walk != null) && Time.time - b < limit) yield return null; Debug.Log($"[DeepAi]   {tool} {a.ToString(Newtonsoft.Json.Formatting.None)}: {said}"); }
            foreach (var line in SeaLines.All)
            {
                var on = line.piers[0]; var off = line.piers[1]; if (on.stop == off.stop) continue; Vector3 W(Vector2 q) => new Vector3(q.x, 0, q.y); var stand = W(on.foot) + Vector3.up * (Isle.At(-on.foot) + 0.3f); Ground.FirmNow(stand); _me.Warp(stand); yield return new WaitForSeconds(2.5f); var goal = W(off.foot);
                string tell = BySea(_me.transform.position, goal); Say(tell.Contains("take_ferry") == (FarWays.Land(on.foot.x, on.foot.y) != FarWays.Land(off.foot.x, off.foot.y)), $"{line.name}, {on.stop} to {off.stop}: told {tell.TrimStart(':', ' ')}");
                // (the whole of it by herself: to the pier, the wait, aboard, off, and told)
                yield return Try("take_ferry", new JObject { ["to"] = off.stop }, 20, null); bool set = _sail != null && _sail.trip.off.stop == off.stop; if (!set) { Say(false, $"{line.name}: didn't set off for {off.stop}: \"{said}\""); continue; } var lineOn = _sail.trip.line; var offAt = _sail.trip.off; float b0 = Time.time, nx = 0, rode = 0; string steps = ""; bool sat = false, wet = false;
                while (_sail != null && Time.time - b0 < 900) { string st = _sail.step.ToString(); if (!steps.EndsWith(st)) steps += (steps.Length > 0 ? ", " : "") + st; wet |= InWater; if (_me.Aboard is Round q && q.Ship) { rode += Time.deltaTime; sat |= _me.AboardSeated; } if (Time.time > nx) { nx = Time.time + 3; if (_sail.step == Sea.Wait) Hurry(_sail.trip.on.stop, 14); else if (_sail.step == Sea.Ride && rode > 20) Hurry(offAt.stop, 16); } yield return null; }
                yield return new WaitForSeconds(3); var p = _me.transform.position; float near = Mathf.Min(Flat(p - W(offAt.head)).magnitude, Flat(p - W(offAt.foot)).magnitude); Say(_me.Aboard == null && near < 12 && !InWater && !wet && rode > 5 && sat, $"by the {lineOn.name} out at {offAt.stop}: {near:0} m from its pier, {(InWater || wet ? "in the water" : "dry")}, after {Time.time - b0:0} s; steps {steps}; {rode:0} s aboard, {(sat ? "sat down" : "never sat down")}");
                // (and up the shore on her own feet)
                _me.Warp(p); yield return Try("walk_to", new JObject { ["target"] = $"the {lineOn.name}'s pier at {offAt.stop}" }, 60, null); var q2 = _me.transform.position; Say(Flat(q2 - W(offAt.head)).magnitude < 5 && said.Contains("on the ferry's pier at " + offAt.stop), $"the pier by its name: \"{said}\", {Flat(q2 - W(offAt.head)).magnitude:0} m from its head");
            }
            Debug.Log(bad == 0 ? "[DeepAi] done: everything right" : $"[DeepAi] done: {bad} WRONG");
        }

        /// <summary>What she does while somebody she follows takes trains: each time it changes.</summary>
        IEnumerator DeepWatch()
        {
            if (_deepProbing) yield break; _deepProbing = true; HouseLayout.SaveEnabled = false; string was = ""; float at = 0; bool met = false; _me.GetComponent<CharacterController>().enabled = true;
            while (true)
            {
                NetGame.AutoWalkPaused = true; var cc = _me.GetComponent<CharacterController>(); if (!cc.enabled && _me.Aboard == null && !_me.Seated) cc.enabled = true;
                var rp = NetGame.Instance != null ? NetGame.Instance.Others.FirstOrDefault(o => o != null) : null; if (rp != null && _follow == null && _tube == null && Time.time > at) { at = Time.time + 5; if (!met && rp.aboard == null && StationOf(rp.transform.position) != null) { met = true; DeepRoad.Need(rp.transform.position, true); yield return new WaitForSeconds(0.5f); _me.Warp(rp.transform.position + new Vector3(1.2f, 0.3f, 0)); } if (met) Do("follow", new JObject { ["person"] = rp.playerName }); }
                string now = (_tube != null ? _tube.step + (_tube.with ? " with" : "") : "no trip") + (_me.Aboard != null ? ", in " + _me.Aboard.key : "") + (StationOf(_me.transform.position) is Deep.Station s ? ", at " + s.name : "") + (rp != null ? "; they are " + (rp.aboard ?? "on foot") + (StationOf(rp.transform.position) is Deep.Station z ? " at " + z.name : "") + (rp.aboard != null && _me.Aboard != null && rp.aboard == _me.Aboard.key ? ", TOGETHER" : "") : "; nobody"); if (now != was) { was = now; Debug.Log("[DeepAi] " + now); } yield return null;
            }
        }
    }
}
