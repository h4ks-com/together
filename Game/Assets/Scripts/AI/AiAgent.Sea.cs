using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Fly;
using Together.Net;
using Together.World;
using UnityEngine;

namespace Together.AI
{
    /// <summary>
    /// The town under the sea, for a companion. She walks into the water at the beach nearest to it, swims out over the brink and down, keeps clear of the cliff,
    /// goes in and out of homes by their round doors, comes up under the Bell's rim into its dry air, and swims back to that beach when where she is going is on land.
    /// </summary>
    public partial class AiAgent
    {
        /// <summary>Her way through the water: places for her head to be, one after another (null: not on such a way), and which is next.</summary>
        List<Vector3> _seaWay; int _seaAt, _seaFails; Vector3 _seaDest; bool _seaAshore, _toBeach; float _seaBest, _seaBestAt, _seaSince, _bellOut; static bool _beenDown; static Vector3? _beach;
        static readonly RaycastHit[] SeaHits = new RaycastHit[24];
        static bool SeaDown(Vector3 p) => SeaTown.Holds(p) || SeaTown.InBell(p);

        /// <summary>The nearest place to the town where one can walk into the sea: sand that goes on up behind it, and gets deep before it.</summary>
        static Vector3 SeaBeach()
        {
            if (_beach.HasValue) return _beach.Value; var mid = SeaTown.At + new Vector3(-60, 0, 0); float sea = Town.TownPlan.Sea;
            for (float r = 120; r < 1200; r += 8) for (int k = 0; k < 72; k++)
            {
                float a = k * Mathf.PI / 36, cx = Mathf.Cos(a), cz = Mathf.Sin(a), x = mid.x + cx * r, z = mid.z + cz * r, y = BigLand.At(x, z); if (y < sea + 0.6f || y > sea + 2.4f) continue;
                float up = BigLand.At(x + cx * 24, z + cz * 24), down = BigLand.At(x - cx * 16, z - cz * 16); if (up < sea + 1f || up > y + 9f || down > sea - 0.5f || down < sea - 7f) continue; _beach = new Vector3(x, y, z); return _beach.Value;
            }
            _beach = mid; return mid;
        }

        /// <summary>Nothing solid between two places in the water, for a swimmer's head and shoulders.</summary>
        bool SeaFree(Vector3 a, Vector3 b)
        {
            var d = b - a; float l = d.magnitude; if (l < 0.1f) return true; int n = Physics.SphereCastNonAlloc(a, 0.4f, d / l, SeaHits, l, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) { var c = SeaHits[i].collider; if (SeaHits[i].distance <= 0 || c is CharacterController || c.transform.IsChildOf(_me.transform) || c.GetComponentInParent<Craft>() != null) continue; return false; } return true;
        }
        /// <summary>On to a place in open water: straight, or out from the cliff, along it, and in again.</summary>
        void SeaLine(List<Vector3> l, Vector3 to)
        {
            var a = l[l.Count - 1];
            if (a.y > -12f) { var over = new Vector3(to.x, Mathf.Min(a.y, -3.2f), Mathf.Max(to.z + 12f, SeaTown.At.z + 26f)); l.Add(over); a = over; }      // (from the top of the water: out over the brink first, then down)
            if (SeaFree(a, to)) { l.Add(to); return; }
            foreach (float k in new[] { 3f, 6f, 10f, 15f, 21f, 28f, 38f })
            {
                Vector3 p = a + new Vector3(0, 0, k), q = to + new Vector3(0, 0, k); if (!SeaFree(a, p) || !SeaFree(p, q) || !SeaFree(q, to)) continue; l.Add(p); l.Add(q); l.Add(to); return;
            }
            float z = SeaTown.At.z + 54f; l.Add(new Vector3(a.x, a.y, z)); l.Add(new Vector3(to.x, to.y, z)); l.Add(to);
        }
        /// <summary>Out of a home by its way in, from the corner of it that can be reached from here.</summary>
        void SeaOut(List<Vector3> l, SeaTown.Home h) { var w = h.into; int i = 0; while (i < w.Length - 1 && !SeaFree(l[l.Count - 1], w[i])) i++; for (; i >= 0 && w.Length > 0; i--) l.Add(w[i]); }

        /// <summary>The way down to the town, about in it, or back to land. False: neither here nor there has to do with it.</summary>
        bool SeaPlanned(Vector3 from, Vector3 dest, Target t, out Vector3[] corners, out string lost)
        {
            corners = null; lost = null; _seaWay = null; _toBeach = _seaAshore = false; if (!SeaTown.There) return false; bool down = SeaDown(from), there = SeaDown(dest); if (!down && !there) return false; var tall = Vector3.up * _me.eyeHeight; var eye = from + tall;
            if (_me.InFlight) { lost = $"{t.name} is down in the sea, in {SeaTown.Name}: come down to the water first, take off what you fly with, and dive"; return true; }
            if (!down && !(_me.Swimming && SeaTown.Away(from) < 900f) && Flat(SeaBeach() - from).magnitude > 6f)
            {
                // on dry land: to the beach first, and from there on through the water
                if (!TownPlanned(from, SeaBeach(), t, out corners, out lost)) return false; if (lost != null) { lost = $"{t.name} is down in the sea, in {SeaTown.Name}, and you can't find a way to the beach it is swum to from"; return true; } _toBeach = true; _seaDest = dest; return true;
            }
            if (_me.Steering) StopRiding(); if (_me.Seated) _me.StandUp(); var l = new List<Vector3> { eye }; var h = SeaTown.HomeAt(from + tall * 0.7f); bool person = t.kind == "person" && t.transform != null;
            if (there && SeaTown.InBell(dest))
            {
                if (h != null && h.wide > 0) SeaOut(l, h); var b = SeaTown.BellNow; var way = Flat(l[l.Count - 1] - b); way = way.sqrMagnitude > 1 ? way.normalized : Vector3.forward; if (_me.Aboard is SeaBell) l.Add(eye); else { SeaLine(l, b + way * 10f + Vector3.down * 4.6f); l.Add(b + way * 10f + Vector3.up * 1.7f); }
            }
            else if (there)
            {
                var to = person ? dest + tall * 0.85f : dest; var g = SeaTown.HomeAt(to);
                if (g != null && g == h) { if (!SeaFree(eye, to)) l.Add(g.Room); l.Add(to); }
                else
                {
                    if (h != null && h.wide > 0) SeaOut(l, h);
                    if (g != null && g.wide >= 0.45f) { SeaLine(l, g.into[0]); for (int i = 1; i < g.into.Length; i++) l.Add(g.into[i]); if ((to - g.Room).magnitude > 0.8f && SeaFree(g.Room, to)) l.Add(to); }
                    else if (g != null) SeaLine(l, g.wide > 0 ? g.door + g.way * 1.3f : g.place + Vector3.forward * (g.size * 0.5f + 1.5f));
                    else SeaLine(l, to);
                }
            }
            else
            {
                // up out of the town and in to the beach
                if (h != null && h.wide > 0) SeaOut(l, h); var a = l[l.Count - 1]; var c = new Vector3(a.x, -2.4f, Mathf.Max(a.z, SeaTown.At.z + 30f)); if (!SeaFree(a, c)) { var p = new Vector3(a.x, a.y, Mathf.Max(a.z, SeaTown.At.z + 46f)); l.Add(p); c = new Vector3(p.x, -2.4f, p.z); } l.Add(c); l.Add(SeaBeach() + Vector3.up * 0.3f); _seaAshore = true;
            }
            _seaWay = l; _seaAt = 1; _seaDest = dest; _seaBest = float.MaxValue; _seaBestAt = _seaSince = Time.time; corners = l.ToArray(); _wayLong = 0; for (int i = 1; i < l.Count; i++) _wayLong += (l[i] - l[i - 1]).magnitude; _walkLimit = 45f + _wayLong / 1.1f; return true;
        }
        void SeaOver() { _seaWay = null; _seaFails = 0; _toBeach = _seaAshore = false; _me.aiDive = false; _me.aiRise = 0; _me.aiMove = Vector3.zero; }
        void SeaAgain() { var no = Plan(_walkTarget, _arrive); if (no != null) { SeaOver(); Finish(no); } }

        /// <summary>Along that way. True: nothing else moves her.</summary>
        bool SeaSteer()
        {
            if (!SeaTown.There) return false; var pos = _me.transform.position; if (!_beenDown && SeaTown.Holds(pos)) _beenDown = true; float now = Time.time, dt = Time.deltaTime;
            if (_toBeach) { if (_corners == null || _walkTarget == null) { _toBeach = false; return false; } if (!_me.Swimming && !InWater && Flat(SeaBeach() - pos).magnitude > 4.5f) return false; _toBeach = false; SeaAgain(); return true; }
            if (_seaWay == null) return false; if (_corners == null || _walkTarget == null) { SeaOver(); return false; }
            bool person = _walkTarget.kind == "person" && _walkTarget.transform != null; var goal = person ? PlaceOf(_walkTarget) : _seaDest;
            if (_me.Aboard is SeaBell) { if (SeaTown.InBell(goal)) { SeaOver(); Finish(Arrived(_walkTarget)); } else if (now > _bellOut) { _bellOut = now + 1.5f; if (_me.Disembark(out _)) SeaAgain(); } return true; }
            // whoever she swims after has moved on: again, to where they are now
            if (person && now - _seaSince > 1.5f && (goal - _seaDest).magnitude > Mathf.Max(2f, (pos - _seaDest).magnitude * 0.25f)) { SeaAgain(); return true; }
            var tall = Vector3.up * _me.eyeHeight; var eye = pos + tall; if (person && !_seaAshore && (goal - pos).magnitude < Mathf.Max(_arrive, 1.7f) + 0.7f && SeaFree(eye, goal + tall)) { SeaOver(); Finish(Arrived(_walkTarget)); return true; }
            while (_seaAt < _seaWay.Count - 1 && ((_seaWay[_seaAt] - eye).magnitude < 0.9f || !_me.Swimming && Flat(_seaWay[_seaAt] - eye).magnitude < 1.5f)) _seaAt++;
            var d = _seaWay[_seaAt] - eye; bool last = _seaAt == _seaWay.Count - 1; var flat = Flat(d);
            if (_seaAshore && !_me.Swimming && !_me.ClimbingOut && !InWater) { SeaOver(); SeaAgain(); return true; }
            if (!_seaAshore && last && d.magnitude < 0.8f) { SeaOver(); Finish(Arrived(_walkTarget)); return true; }
            float left = d.magnitude; for (int i = _seaAt + 1; i < _seaWay.Count; i++) left += (_seaWay[i] - _seaWay[i - 1]).magnitude; if (left < _seaBest - 0.3f) { _seaBest = left; _seaBestAt = now; }
            if (now - _seaBestAt > 5f) { if (++_seaFails > 4) { Debug.Log($"[AI] under the sea something is in the way at {pos - SeaTown.At:0.0}, before {_seaWay[_seaAt] - SeaTown.At:0.0}"); SeaOver(); Finish("something is in the way, and you stopped"); } else SeaAgain(); return true; }
            float want = flat.sqrMagnitude > 0.05f ? Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg : _yaw; _yaw = Mathf.MoveTowardsAngle(_yaw, want, 260f * dt); float off = Mathf.Abs(Mathf.DeltaAngle(_yaw, want)); _lookAt = null;
            if (!_me.Swimming) { _pitch = Mathf.MoveTowards(_pitch, 8f, 60f * dt); _me.aiDive = false; _me.aiRise = 0; _me.aiMove = new Vector3(0, 0, off < 50f ? _me.walkSpeed : 0f); return true; }
            bool steep = Mathf.Abs(d.y) > 3f * flat.magnitude; float pitch = Mathf.Clamp(-Mathf.Atan2(d.y, flat.magnitude) * Mathf.Rad2Deg, -80f, 80f); _pitch = Mathf.MoveTowards(_pitch, pitch, 170f * dt); bool aimed = off < 40f && Mathf.Abs(pitch - _pitch) < 30f; float pace = left > 14f && d.magnitude > 5f ? _me.RunNow : _me.walkSpeed;
            _me.aiDive = true; _me.aiRise = steep && Mathf.Abs(d.y) > 0.5f ? Mathf.Sign(d.y) : 0; _me.aiMove = new Vector3(0, 0, steep ? 0.5f : aimed ? pace : pace * 0.2f); return true;
        }

        // ------------------------------------------------------------------ in words

        static IEnumerable<Target> SeaTargets()
        {
            var me = Media.Radio.LocalPlayer(); if (!SeaTown.There || me == null) yield break; Target T(string name, Vector3 at, string alias) => new Target { name = name, kind = "place", point = at, alias = alias.ToLowerInvariant() };
            var stalls = SeaTown.Market + new Vector3(0, 2.4f, 9f); if (!SeaDown(me.transform.position)) { if (_beenDown || Finds.Found.Any(f => f.name == SeaTown.Name)) yield return T(SeaTown.Name, stalls, SeaTown.Name + " town under the sea sea town"); yield break; }
            yield return T("the market in the clams", stalls, "the market clams stalls shops undertow"); yield return T("the Bell", SeaTown.BellNow + new Vector3(0, 0.1f, 3.4f), "the bell jelly jellyfish moon jelly dry air"); yield return T("the drowned houses", SeaTown.Village + Vector3.up * 7f, "the drowned houses village old houses"); yield return T("the beach", SeaBeach(), "the beach shore land dry land");
            var s = SeaTown.Told["sheep"]?.FirstOrDefault(); if (s != null) yield return T("the ledge of the leaf sheep", SeaTown.At + new Vector3((float)s["p"][0], (float)s["p"][1] + 1.9f, (float)s["p"][2] + 1.2f), "the ledge of the leaf sheep slugs");
            foreach (var h in SeaTown.Homes) if (h.wide >= 0.45f && h.name != null) yield return T(h.name, h.Room, h.name + " " + h.at + " home shell undertow");
        }

        // ------------------------------------------------------------------ for checking (-tg-ai-seaprobe)

        IEnumerator SeaProbe()
        {
            if (_probing) yield break; _probing = true; HouseLayout.SaveEnabled = false; NetGame.AutoWalkPaused = true; _me.GetComponent<CharacterController>().enabled = true; int bad = 0; void Say(bool ok, string s) { if (!ok) bad++; Debug.Log("[SeaAi] " + (ok ? "ok: " : "WRONG: ") + s); }
            float t0 = Time.time; while ((!Town.Town.Ready || !_navBuilt || _navStale || !SeaTown.There) && Time.time - t0 < 200) yield return null; Application.targetFrameRate = 60; DayCycle.TestMinute = 24; string N(Vector3 p) => (p - SeaTown.At).ToString("0.0"); string only = System.Environment.GetEnvironmentVariable("TG_SEAAI") ?? ""; bool Now(string to) => only.Length == 0 || only.Split(',').Contains(to);
            IEnumerator Go(string to, System.Func<Vector3> at, float within, float limit)
            {
                if (!Now(to)) yield break; _named.Clear(); var job = Do("walk_to", new JObject { ["target"] = to }); float b = Time.time, traced = b + 10; string said = ""; while (Time.time - b < limit)
                {
                    if (job.IsCompleted) said = job.IsFaulted ? "FAULT " + job.Exception.InnerException : job.Result; if (_corners == null && _longWalk == null && job.IsCompleted && Time.time - b > 2) break;
                    if (Time.time > traced) { traced = Time.time + 15; Debug.Log($"[SeaAi]   at {N(_me.transform.position)}, {(_seaWay != null ? $"{_seaAt} of {_seaWay.Count} {N(_seaWay[Mathf.Min(_seaAt, _seaWay.Count - 1)])}" : _corners != null ? $"on foot, corner {_corner} of {_corners.Length}" : "no way")}{(_me.Swimming ? ", swimming" : "")}"); } yield return null;
                }
                float off = (_me.transform.position + Vector3.up * _me.eyeHeight * 0.7f - at()).magnitude; Say(off < within, $"walk_to {to}: {Time.time - b:0} s, {off:0.0} m from it, at {N(_me.transform.position)}; {OutsideText().Split('\n')[0]}; \"{said}\""); var w = _walk; _walk = null; _corners = null; _longWalk = null; SeaOver(); w?.TrySetResult("enough"); yield return new WaitForSeconds(1);
            }
            var beach = SeaBeach(); Say(beach != SeaTown.At + new Vector3(-60, 0, 0), $"the beach to swim out from: {beach} ({Flat(beach - SeaTown.At).magnitude:0} m from the town)");
            _me.ConsoleFrozen = true; _me.Warp(SeaTown.Market + new Vector3(0, 3, 12)); t0 = Time.realtimeSinceStartup; while (!SeaTown.Up && Time.realtimeSinceStartup - t0 < 90) yield return null; _me.ConsoleFrozen = false; yield return new WaitForSeconds(2); Say(SeaTown.Up && _me.Swimming && _me.RedCap, $"down in the town{(_me.RedCap ? ", a red cap on" : ", no cap")}"); Debug.Log("[SeaAi]   " + SwimLine().Trim());
            var with = SeaTown.Homes.Where(h => h.wide >= 0.45f && h.name != null).ToList(); foreach (int i in new[] { 0, with.Count / 3, with.Count * 2 / 3, with.Count - 1 }) { var h = with[i]; yield return Go(h.name, () => h.Room, 2.2f, 120); }
            yield return Go("the market in the clams", () => SeaTown.Market + new Vector3(0, 2.4f, 9f), 2.5f, 120); yield return Go("the Bell", () => SeaTown.BellNow + Vector3.up, 11f, 120); if (Now("the Bell")) Say(_me.Aboard is SeaBell, "she stands in the Bell"); yield return Go(with[1].name, () => with[1].Room, 2.2f, 150); yield return Go("the ledge of the leaf sheep", () => SeaTown.At + new Vector3((float)SeaTown.Told["sheep"][0]["p"][0], (float)SeaTown.Told["sheep"][0]["p"][1] + 1.9f, (float)SeaTown.Told["sheep"][0]["p"][2] + 1.2f), 3f, 120);
            yield return Go("the beach", () => beach, 14f, 420); if (Now("the beach")) { Say(!_me.Swimming, "on dry land again"); yield return new WaitForSeconds(13); Say(!_me.RedCap, "the cap has gone back"); } yield return Go(SeaTown.Name, () => SeaTown.Market + new Vector3(0, 2.4f, 9f), 3f, 420); if (Now(SeaTown.Name)) Say(_me.RedCap, "a cap on again");
            Debug.Log($"[SeaAi] done: {bad} wrong");
        }
    }
}
