using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Net;
using Together.Player;
using Together.World;
using UnityEngine;
using UnityEngine.AI;

namespace Together.AI
{
    /// <summary>
    /// Not getting on though the way looks free: something stands there that her map does not know (a chair pulled out, a bike left on the walk, a gap a
    /// finger too narrow). She does what anybody does: a step back or aside, that spot noted as shut for a while, and another way to where she was going.
    /// </summary>
    public partial class AiAgent
    {
        int _detours; readonly List<GameObject> _shut = new List<GameObject>(); float _roundUntil; Vector3 _roundWay; readonly RaycastHit[] _roundHits = new RaycastHit[16];

        Vector3[] _seenWay, _gainWay; int _seenCorner = -1, _gainCorner = -1, _noGain; float _gainBest, _gainAt;
        /// <summary>A way through the town is worked out from afar, when the bridges on it are not there yet to be measured: such a corner lies on the water under the bridge, and on the hump of an
        /// arch she never came to it and went to and fro there for good. So each is measured again as she comes near.</summary>
        void CornerAsItIs(Vector3 pos)
        {
            while (_corner < _corners.Length && (_seenWay != _corners || _seenCorner != _corner))
            {
                var c = _corners[_corner]; if (Isle == null || !InTown(c) || Flat(c - pos).magnitude > 9f) return; _seenWay = _corners; _seenCorner = _corner;
                var p = PlanDoc.Plan(c); if (Mathf.Abs(c.y - Mathf.Max(Isle.At(p), Town.TownPlan.Sea)) < 0.2f) { float y = TownAt(p).y; if (y > c.y) _corners[_corner].y = y; }
            }
        }
        /// <summary>Eight seconds and no nearer to the next corner, though she moves: past it if she is all but there, else round what holds her; and if that is no use either, she says so.</summary>
        bool NoNearer(Vector3 pos, Vector3 to)
        {
            float d = to.magnitude; if (_gainWay != _corners) { _gainWay = _corners; _gainCorner = -1; }
            if (_corner != _gainCorner || d < _gainBest - 0.25f) { if (_corner != _gainCorner || _gainBest - d > 1f) _noGain = 0; _gainCorner = _corner; _gainBest = d; _gainAt = Time.time; return false; }
            if (Time.time - _gainAt < 8f) return false; _gainAt = Time.time; _gainBest = d + 0.3f; _noGain++;
            Debug.Log($"[AI] no nearer to corner {_corner} of {_corners.Length} on the way to {_walkTarget?.name}: at {PlanDoc.Plan(pos)} {pos.y:0.00}, it is at {PlanDoc.Plan(_corners[_corner])} {_corners[_corner].y:0.00}");
            if (d < 1.8f && _corner < _corners.Length - 1) { _corner++; return true; }
            if (d < 1.3f && _corner >= _corners.Length - 1) { Finish(_walkTarget != null ? Arrived(_walkTarget) : "you are at the place"); return true; }
            if (_noGain >= 4) { Finish("you got stuck on the way to " + (_walkTarget != null ? _walkTarget.name : "it")); return true; }
            return GoRound(pos, to);
        }

        /// <summary>In the middle of a step back or aside.</summary>
        bool GoingRound(Vector3 pos)
        {
            if (_roundUntil <= 0) return false;
            if (Time.time < _roundUntil && !_me.OnRide && !_me.InFlight) { _me.aiMove = Quaternion.Inverse(Quaternion.Euler(0, _me.transform.eulerAngles.y, 0)) * _roundWay * 1.3f; return true; }
            _roundUntil = 0; _me.aiMove = Vector3.zero; _lastPos = pos; _stuckFor = 0; if (_walkTarget == null) return false;
            var t = _walkTarget; string no = Plan(t, _arrive); if (no == null) return true;
            // (what was noted as shut was the only way: forget it, and squeeze past there the next time)
            _shut.RemoveAll(s => s == null); if (_shut.Count == 0 || _corners == null) { Finish(no); return true; }
            foreach (var s in _shut) Destroy(s); _shut.Clear(); _detours = Mathf.Max(_detours, 3); _roundWay = Vector3.zero; _roundUntil = Time.time + 0.4f; return true;
        }

        /// <summary>How far there is room to go that way (up to so far), for somebody of her size.</summary>
        float RoomTo(Vector3 pos, Vector3 way, float far)
        {
            var cc = _me.GetComponent<CharacterController>(); float s = Mathf.Max(0.05f, _me.transform.lossyScale.y), r = Mathf.Max(0.05f, cc.radius * s * 0.85f), h = Mathf.Max(cc.height * s, 2 * r + 0.1f), foot = Mathf.Min(cc.stepOffset * s, 0.4f) + 0.03f; float d = far;
            int n = Physics.CapsuleCastNonAlloc(pos + Vector3.up * (foot + r), pos + Vector3.up * Mathf.Max(foot + r + 0.01f, h - r), r, way, _roundHits, far, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (!_roundHits[i].collider.transform.IsChildOf(_me.transform) && _roundHits[i].distance > 0) d = Mathf.Min(d, _roundHits[i].distance);
            return d;
        }

        /// <summary>Held up for a couple of seconds: which way round? False: nothing more to try.</summary>
        bool GoRound(Vector3 pos, Vector3 to)
        {
            if (_me.OnRide || _me.InFlight || _me.Down || _me.Airborne || _hop != null || to.sqrMagnitude < 1e-4f || _detours >= 6) return false;
            to = to.normalized; _detours++; bool inTown = InTown(pos);
            // the spot before her is shut on her map for two minutes
            var shut = new GameObject("No way through"); shut.transform.SetPositionAndRotation(pos + to * 0.5f, Quaternion.LookRotation(to)); var o = shut.AddComponent<NavMeshObstacle>(); o.shape = NavMeshObstacleShape.Box; o.center = Vector3.up * 0.5f; o.size = new Vector3(0.44f, 1.4f, 0.34f); o.carving = true; o.carveOnlyStationary = false; _shut.Add(shut); Destroy(shut, 120f);
            // (out of doors ways are not drawn on that map: there a step aside, first to one side and then the other, further each time)
            float side = _detours % 2 == 0 ? 1 : -1; Vector3 best = Vector3.zero; float most = 0.12f;
            foreach (float a in inTown ? new[] { 75f, 100f, 50f, 130f, 180f } : new[] { 180f, 135f, 90f, 60f })
                foreach (float s in new[] { side, -side }) { var way = Quaternion.Euler(0, a * s, 0) * to; float room = RoomTo(pos, way, 1.1f) - (s == side ? 0 : 0.05f); if (room > most + 0.15f) { most = room; best = way; } }
            if (best == Vector3.zero || _detours >= 4)
            {
                // wedged, or it was no use three times: past it, to the nearest floor along her way
                if (Past(pos, to, out var there)) { Debug.Log($"[AI] held up at {pos} for the {_detours}. time on the way to {_walkTarget?.name}: a squeeze past, to {there}"); _me.Warp(there); _lastPos = there; _stuckFor = 0; if (_walkTarget != null) { var t = _walkTarget; string no = Plan(t, _arrive); if (no != null) Finish(no); } return true; }
                if (best == Vector3.zero) return false;
            }
            string by = Physics.Raycast(pos + Vector3.up * 0.5f, to, out var hit, 1.2f, ~0, QueryTriggerInteraction.Ignore) ? (hit.collider.GetComponentInParent<Placed>() is Placed p ? p.label : hit.collider.name) : "something";
            Debug.Log($"[AI] held up at {pos} by {by} on the way to {_walkTarget?.name}: round it"); _roundWay = best; _roundUntil = Time.time + Mathf.Clamp(most / 1.3f, 0.25f, 0.4f + 0.15f * _detours); _stuckFor = 0; return true;
        }
        /// <summary>A spot on the floor a step or two further along her way, where there is room for her.</summary>
        bool Past(Vector3 pos, Vector3 to, out Vector3 there)
        {
            for (float d = 0.6f; d <= 1.9f; d += 0.2f) foreach (float a in new[] { 0f, 25f, -25f, 50f, -50f })
            {
                var p = pos + Quaternion.Euler(0, a, 0) * to * d; if (!Physics.Raycast(p + Vector3.up * 0.9f, Vector3.down, out var floor, 1.6f, ~0, QueryTriggerInteraction.Ignore) || floor.normal.y < 0.8f || Mathf.Abs(floor.point.y - pos.y) > 0.45f) continue;
                if (!InTown(pos) && !NavMesh.SamplePosition(floor.point, out _, 0.25f, NavMesh.AllAreas)) continue; if (Physics.CheckCapsule(floor.point + Vector3.up * 0.5f, floor.point + Vector3.up * 1.3f, 0.2f, ~0, QueryTriggerInteraction.Ignore)) continue;
                // (never through a wall or a shut door)
                if (Physics.RaycastAll(pos + Vector3.up * 1.15f, floor.point - pos, (floor.point - pos).magnitude, ~0, QueryTriggerInteraction.Ignore).Any(h => !h.collider.transform.IsChildOf(_me.transform) && h.collider.GetComponentInParent<Placed>() == null)) continue;
                there = floor.point + Vector3.up * 0.03f; return true;
            }
            there = pos; return false;
        }

        /// <summary>Test (-tg-ai-stuckprobe with -tg-yourhouse; saves nothing): the player's own house with everything in it where it stands. From the kitchen, where she stood for
        /// hours on 2026-12-30, to every room and back; a chair put down before her that her map does not know; and by bike down the street.</summary>
        IEnumerator StuckProbe()
        {
            if (_probing) yield break; _probing = true; HouseLayout.SaveEnabled = false; NetGame.AutoWalkPaused = true; _me.GetComponent<CharacterController>().enabled = true; int bad = 0; void Say(bool ok, string s) { if (!ok) bad++; Debug.Log("[Stuck] " + (ok ? "ok: " : "WRONG: ") + s); }
            float t0 = Time.time; while ((!Town.Town.Ready || !_navBuilt || _navStale) && Time.time - t0 < 90) yield return null;
            try { var saved = JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(Application.persistentDataPath, "house_layout.json"))); foreach (var s in (JArray)saved["states"]) HouseLayout.Apply(JsonUtility.FromJson<HouseLayout.State>(s.ToString()), false); Debug.Log($"[Stuck] {((JArray)saved["states"]).Count} things put where they stand in the player's house"); } catch (System.Exception e) { Say(false, "the house's things could not be read: " + e.Message); }
            yield return new WaitForSeconds(3); BuildNavMap(); yield return new WaitForSeconds(4); Application.targetFrameRate = 120; Time.timeScale = 2; string said = "";
            IEnumerator To(Vector3 from, string name) { _me.Warp(from + Vector3.up * 0.05f); yield return new WaitForSeconds(0.6f); float b = Time.time; var job = Do("walk_to", new JObject { ["target"] = name }); while (!job.IsCompleted && Time.time - b < 90) yield return null; said = job.IsCompleted && !job.IsFaulted ? job.Result : "(still busy)"; }
            var kitchen = new Vector3(-3.13f, 0.06f, -1.73f); int n0 = 0;
            foreach (var room in _rooms.Select(r => r.name).Distinct().ToList())
            {
                foreach (bool back in new[] { false, true }) { if (back) { var here = _me.transform.position; yield return To(here, "Kitchen and dining room"); } else yield return To(kitchen, room); n0++; if (said.Contains("stuck") || said.Contains("too long") || said.Contains("busy")) Say(false, $"{(back ? "back from" : "to")} {room}: \"{said}\", at {_me.transform.position}"); }
            }
            Say(true, $"{n0} walks between the kitchen and every room, {bad} of them stuck");
            // a thing her map does not know
            _me.Warp(kitchen + Vector3.up * 0.05f); yield return new WaitForSeconds(0.6f); var box = GameObject.CreatePrimitive(PrimitiveType.Cube); box.name = "put there by the test"; box.transform.localScale = new Vector3(0.45f, 1f, 0.45f); { var job = Do("walk_to", new JObject { ["target"] = "Living room" }); yield return new WaitForSeconds(0.4f); if (_corners != null && _corners.Length > 2) { var q = Vector3.MoveTowards(_corners[1], _corners[2], 0.6f); box.transform.position = q + Vector3.up * 0.5f; } float b = Time.time; while (!job.IsCompleted && Time.time - b < 90) yield return null; said = job.IsCompleted ? job.Result : "(still busy)"; Say(!said.Contains("stuck") && !said.Contains("busy"), $"with something put in her way that her map does not know: \"{said}\" after {_detours} ways round"); } Destroy(box);
            // the bike she was held up on
            _me.Warp(new Vector3(-39.0f, 0.1f, 20.8f)); yield return new WaitForSeconds(1.5f);
            { var job = Do("ride", new JObject { ["thing"] = "bicycle" }); float b = Time.time; while (!job.IsCompleted && Time.time - b < 60) yield return null; string rode = job.IsCompleted ? job.Result : "(still busy)"; var at = _me.transform.position; job = Do("walk_to", new JObject { ["target"] = "street" }); b = Time.time; while (!job.IsCompleted && Time.time - b < 90) yield return null; said = job.IsCompleted ? job.Result : "(still busy)"; Say(!said.Contains("stuck") && !said.Contains("busy"), $"on the bike (\"{rode}\") from {at} to the street: \"{said}\", at {_me.transform.position}"); }
            // the boards of a crossing: under her feet, not over them
            foreach (var x in RailCross.Now().Take(2).ToList()) { _me.Warp(x.at + x.rot * new Vector3(9f, 0.4f, 0)); yield return new WaitForSeconds(4f); _me.Warp(x.at + Vector3.up * 0.4f); yield return new WaitForSeconds(2f); float y = _me.transform.position.y - x.at.y; Say(x.go == null && RailCross.Now().Any(q => q.name == x.name && q.go != null) || x.go != null ? Mathf.Abs(y) < 0.12f : false, $"on the crossing at {x.name} she stands {y * 100:0} cm over its boards"); }
            Debug.Log("[Stuck] done: " + (bad == 0 ? "everything as it should be" : bad + " wrong"));
        }
    }
}
