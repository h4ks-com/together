using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Net;
using Together.World;
using UnityEngine;

namespace Together.AI
{
    /// <summary>-tg-ai-sightprobe: whom a companion sees and whom she doesn't. The other game (-tg-sighthost) puts its person in the
    /// same room, behind walls, on open land, behind hills, far off, behind her back, out in the night and in the town in the clouds;
    /// each time what she is told about people is read, and what her tools answer.</summary>
    public partial class AiAgent
    {
        IEnumerator SightProbe()
        {
            if (_probing) yield break; _probing = true; HouseLayout.SaveEnabled = false; NetGame.AutoWalkPaused = true; _me.GetComponent<CharacterController>().enabled = true; int bad = 0;
            void Say(bool ok, string s) { if (!ok) bad++; Debug.Log("[SightTest] " + (ok ? "ok: " : "WRONG: ") + s); }
            float t0 = Time.time; while ((!Town.Town.Ready || !_navBuilt || _navStale || !_net.Others.Any()) && Time.time - t0 < 200) yield return null; yield return new WaitForSeconds(4);
            var ann = _net.Others.First(o => o != null); string name = _net.NameOf(ann.id) ?? "Ann"; string said = ""; string N(float v) => v.ToString("0.00", CultureInfo.InvariantCulture);
            IEnumerator Try(string tool, JObject a, float limit) { var job = Do(tool, a); float b = Time.time; while (!job.IsCompleted && Time.time - b < limit) yield return null; said = job.IsCompleted ? job.IsFaulted ? "FAULT " + job.Exception.InnerException : job.Result : "(still busy)"; if (!job.IsCompleted) { var w = _walk; _walk = null; _corners = null; w?.TrySetResult("you stopped"); } }
            // Ann somewhere, Bee somewhere, facing her or away from her; nothing remembered of before
            IEnumerator Set(Vector3 hers, Vector3 mine, bool facing = true)
            {
                _net.SendEnvelope(NetGame.Everyone, "sighttest", $"{N(hers.x)}|{N(hers.y)}|{N(hers.z)}"); _follow = null; _corners = null; _lookAt = null; _lookPoint = Vector3.zero;
                if (Vector3.Distance(_me.transform.position, mine) > 0.3f) _me.Warp(mine); float b = Time.time; while (Time.time - b < 12f && Vector3.Distance(ann.transform.position, hers) > 0.6f) yield return null;
                void Turn() { var d = Flat(ann.transform.position - _me.transform.position); _yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg + (facing ? 0 : 180); _me.SetLook(_yaw, 0); }
                Turn(); yield return new WaitForSeconds(2.2f); Turn(); _whereabouts.Remove(ann.id); yield return new WaitForSeconds(1.3f);
            }
            string Told() { _named.Clear(); var all = Perception().Split('\n').ToList(); int i = all.FindIndex(l => l.StartsWith("- " + name)); return i < 0 ? "(not a word of her)" : (all.Take(i).Last(l => !l.StartsWith("- ")).StartsWith("People you can see") ? "SEEN " : "UNSEEN ") + all[i]; }

            // ---- in the house: the same room, and every other
            var rooms = _rooms.Where(r => r.storey != "*" && r.id != "B_Locked").ToList(); Vector3 Mid(Room r, float u = 0.5f, float v = 0.5f) => ToWorld(Mathf.Lerp(r.x0, r.x1, u), Mathf.Lerp(r.y0, r.y1, v), r.z + 0.05f);
            bool Stand(Room r, out Vector3 at, Vector3 off)      // (a free spot on its floor)
            {
                for (float u = 0.2f; u < 0.9f; u += 0.15f) for (float v = 0.2f; v < 0.9f; v += 0.15f) if (UnityEngine.AI.NavMesh.SamplePosition(Mid(r, u, v), out var z, 0.4f, UnityEngine.AI.NavMesh.AllAreas) && RoomStruct(z.position + Vector3.up * 0.1f)?.id == r.id && Vector3.Distance(z.position, off) > 1.6f) { at = z.position + Vector3.up * 0.03f; return true; }
                at = default; return false;
            }
            var big = rooms.OrderByDescending(r => (r.x1 - r.x0) * (r.y1 - r.y0)).First(); Stand(big, out var here, Vector3.one * 999); int seen = 0, told = 0, through = 0;
            if (Stand(big, out var beside, here)) { yield return Set(beside, here); string t = Told(); Say(t.StartsWith("SEEN") && t.Contains("in the " + big.name), $"in one room, {Vector3.Distance(beside, here):0.0} m apart: {t}"); }
            foreach (var r in rooms)
            {
                if (r.id == big.id || !Stand(r, out var there, here)) continue; yield return Set(there, here); string t = Told(); bool open = t.StartsWith("SEEN"); told++;
                // (seen: then it must be true, by a ray of the test's own from head to head that meets no wall)
                bool free = !Physics.Linecast(_me.EyePoint, ann.HeadAnchor.position, out var w, ~0, QueryTriggerInteraction.Ignore) || w.collider is CharacterController || w.collider.GetComponentInParent<RemotePlayer>() != null || w.collider.GetComponentInParent<Placed>() != null;
                if (open) { seen++; if (!free) { through++; Debug.Log($"[SightTest]   through {w.collider.name}: {t}"); } } else if (t.Contains(r.name)) { through++; Debug.Log("[SightTest]   told the room of somebody she doesn't see: " + t); }
            }
            Say(told > 3 && through == 0 && seen < told, $"from the {big.name} into {told} other rooms: seen in {seen} (open to it), {through} wrongly");

            // ---- on her own where nobody is known to be: what her tools say
            var other = rooms.Where(r => Mathf.Abs(r.z - big.z) > 2f).FirstOrDefault(r => Stand(r, out _, here)); Stand(other, out var away, here); yield return Set(away, here); _named.Clear();
            yield return Try("walk_to", new JObject { ["target"] = name }, 20); Say(said.StartsWith("you can't go to " + name) && said.Contains("don't know where"), $"walk_to somebody she knows nothing of: \"{said}\"");
            yield return Try("follow", new JObject { ["person"] = name }, 20); Say(_follow == null && said.StartsWith("you can't go to"), $"follow: \"{said}\"");
            yield return Try("look_at", new JObject { ["target"] = name }, 20); Say(said.StartsWith("you can't see"), $"look_at: \"{said}\"");
            ToldBy(name, "I'm hiding, come and find me!"); yield return Try("find_on_map", new JObject { ["person"] = name }, 20); Say(said.Contains("cheating"), $"find_on_map while they hide: \"{said}\"");
            yield return Try("walk_to", new JObject { ["target"] = name }, 20); Say(said.Contains("hiding from you"), $"walk_to while they hide: \"{said}\"");
            ToldBy(name, "okay I give up"); _calledBy = null; yield return Try("find_on_map", new JObject { ["person"] = name }, 20); Say(said.StartsWith("on the map") && said.Contains(other.name), $"find_on_map when they don't: \"{said}\""); Say(Told().StartsWith("UNSEEN") && Told().Contains("the map on your phone"), Told());
            yield return Set(away, here); int e0 = _events.Count; Heard(name, ann.transform, "hello?", false); string ear = _events.Count > e0 ? _events.Last() : "(heard nothing: too far)"; Say(e0 == _events.Count || ear.Contains("out of your sight") || ear.Contains("calling"), $"a voice from another floor: {ear}");
            yield return Set(away, here); ToldBy(name, "come here please"); yield return Try("walk_to", new JObject { ["target"] = name }, 60); Say(said.StartsWith("you are") && Vector3.Distance(_me.transform.position, ann.transform.position) < 3f && Told().StartsWith("SEEN"), $"asked to come: \"{said}\", {Vector3.Distance(_me.transform.position, ann.transform.position):0.0} m from her; {Told()}");

            // ---- on the land: open ground, hills, distance, her back, the night
            float High(float x, float z) => Ground.Height(PlanDoc.Plan(new Vector3(x, 0, z))); var mid = new Vector3(2900f, 0, -900f); var r0 = new System.Random(11); float R(float a, float b) => a + (float)r0.NextDouble() * (b - a);
            // how far the ground stays under (+) or rises over (-) the line from head to head, a meter at a time
            float Gap(Vector3 a, Vector3 b) { float g = 1e9f; int n = Mathf.CeilToInt(Vector3.Distance(a, b)); for (int i = 1; i < n; i++) { var p = Vector3.Lerp(a, b, i / (float)n); g = Mathf.Min(g, p.y + 1.5f - High(p.x, p.z)); } return g; }
            (Vector3, Vector3)? Pair(float far, System.Func<float, bool> gap)
            {
                for (int i = 0; i < 4000; i++) { float x = mid.x + R(-130, 130), z = mid.z + R(-130, 130), a = R(0, 6.283f); var p = new Vector3(x, High(x, z), z); float u = x + Mathf.Cos(a) * far, v = z + Mathf.Sin(a) * far; var q = new Vector3(u, High(u, v), v); if (!float.IsNaN(p.y) && !float.IsNaN(q.y) && gap(Gap(p, q))) return (p + Vector3.up * 0.05f, q + Vector3.up * 0.05f); }
                return null;
            }
            DayCycle.On = true; IEnumerator Hour(float m, string mood) { DayCycle.TestMinute = m; FindFirstObjectByType<MoodController>()?.Set("auto"); _net.SendEnvelope(NetGame.Everyone, "sighttest", N(m)); float b = Time.time; while (Time.time - b < 15f && _net.MoodNow != mood) yield return null; Say(_net.MoodNow == mood, $"it is {_net.MoodNow} (minute {m:0})"); }
            yield return Hour(24, "day"); _me.Warp(new Vector3(mid.x, High(mid.x, mid.z) + 0.1f, mid.z)); yield return new WaitForSeconds(14);
            IEnumerator Count(string what, int n, float far, System.Func<float, bool> gap, System.Func<int, bool> right, bool facing = true)
            {
                int s = 0, tried = 0; string last = ""; for (int i = 0; i < n; i++) { var pq = Pair(far, gap); if (pq == null) continue; tried++; yield return Set(pq.Value.Item2, pq.Value.Item1, facing); last = Told(); if (last.StartsWith("SEEN")) s++; }
                Say(tried > 0 && right(s), $"{what}: seen {s} of {tried} times; {last}");
            }
            yield return Count("open ground, 60 m off, by day", 8, 60, g => g > 1.0f, s => s >= 5);
            yield return Count("a hill between, 60 m off", 8, 60, g => g < -1.5f, s => s == 0);
            yield return Count("open ground, 170 m off", 4, 170, g => g > 0.5f, s => s == 0);
            yield return Count("open ground, 30 m off, behind her back", 4, 30, g => g > 1.0f, s => s == 0, false);
            yield return Hour(49, "night"); yield return Count("open ground, 60 m off, at night", 4, 60, g => g > 1.0f, s => s == 0); yield return Count("open ground, 20 m off, at night", 4, 20, g => g > 1.0f, s => s >= 2); yield return Hour(24, "day");
            // coming into sight: she notices it
            { var pq = Pair(60, g => g < -1.5f); if (pq != null) { yield return Set(pq.Value.Item2, pq.Value.Item1); Of(ann.id).seenAt = Time.time - 300f; Of(ann.id).knownAt = Time.time - 300f; Of(ann.id).how = "saw"; Of(ann.id).at = here; Say(Told().Contains("you last saw them 5 minutes ago"), "after a while without her: " + Told()); _events.Clear(); var close = pq.Value.Item1 + (_me.transform.forward * 4f); close.y = High(close.x, close.z) + 0.05f; _net.SendEnvelope(NetGame.Everyone, "sighttest", $"{N(close.x)}|{N(close.y)}|{N(close.z)}"); float told0 = Time.time; yield return new WaitForSeconds(4); Say(Of(ann.id).saidAt >= told0, $"she comes near and is noticed; {Told()}"); } }

            // ---- the town in the clouds
            if (SkyTown.There)
            {
                Vector3 J(JToken q) => SkyTown.At + new Vector3((float)q[0], (float)q[1], (float)q[2]); var homes = (JArray)SkyTown.Told["homes"]; var inside = J(homes[0]["stand"]) + Vector3.up * 1.5f; SkyTown.Through(inside, inside + Vector3.right * 40f); yield return new WaitForSeconds(6);
                float a0 = SkyTown.Through(inside, inside + Vector3.forward * -400f), a1 = SkyTown.Through(SkyTown.At + new Vector3(20, 0, -20), SkyTown.At + new Vector3(-20, 0, 20)); Say(a0 < 0.02f && a1 > 0.9f, $"its cloud lets {a0:0.000} of the light out and {a1:0.00} across its hollow");
                _whereabouts.Remove(ann.id); yield return Set(J(homes[0]["stand"]) + Vector3.up * 0.05f, new Vector3(mid.x, High(mid.x, mid.z) + 0.1f, mid.z)); string t = Told(); Say(t.StartsWith("UNSEEN") && t.Contains("don't know where"), "she is in a home up there, Bee on the land: " + t);
            }
            _net.SendEnvelope(NetGame.Everyone, "sighttest", "done"); Debug.Log($"[SightTest] done: {bad} wrong"); yield return new WaitForSeconds(1); Application.Quit();
        }
    }
}
