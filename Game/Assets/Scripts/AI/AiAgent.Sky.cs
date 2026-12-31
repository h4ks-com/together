using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Net;
using Together.World;
using UnityEngine;

namespace Together.AI
{
    /// <summary>
    /// The town in the clouds, for a companion: she knows its footways and its streams of air as one net, walks where one can walk, steps into
    /// the stream where it begins (or from the ledge of the home she is at), out of it at the right door, and through the Hall from door to door.
    /// Up there she comes flying, or in a balloon with somebody; whoever has nothing to fly with is told so. Down again by the stream to the mountain.
    /// </summary>
    public partial class AiAgent
    {
        struct SkyEdge { public int to; public float cost; public SkyTown.Stream by; public float along; public SkyTown.Stop stop; public bool hall; }
        sealed class SkyNode { public Vector3 at; public int path; public readonly List<SkyEdge> on = new List<SkyEdge>(); }
        static List<SkyNode> _skyNet; static int _skyOut = -1;
        /// <summary>What she walks to first, to be carried on from there: a stream (from how far along it, out where), or the air of the Hall.</summary>
        SkyEdge? _ride; Vector3 _rideTo, _skyDest; bool _blown, _askedStop; static bool _beenUp;

        /// <summary>One can walk straight from here to there: floor under every step, nowhere a drop.</summary>
        static bool SkyFloor(Vector3 a, Vector3 b)
        {
            int n = Mathf.Max(1, Mathf.CeilToInt(Flat(b - a).magnitude / 0.6f)); float y = a.y;
            for (int i = 0; i <= n; i++) { var p = Vector3.Lerp(a, b, i / (float)n); if (!Physics.Raycast(new Vector3(p.x, y + 1.3f, p.z), Vector3.down, out var h, 2.6f, ~0, QueryTriggerInteraction.Ignore) || h.normal.y < 0.6f) return false; y = h.point.y; }
            return Mathf.Abs(y - b.y) < 1.3f;
        }
        static bool SkyClear(Vector3 a, Vector3 b) { var d = b - a; return !Physics.SphereCast(a + Vector3.up * 0.9f, 0.25f, d.normalized, out var h, d.magnitude, ~0, QueryTriggerInteraction.Ignore) || h.collider is CharacterController; }

        static readonly Collider[] _skyHit = new Collider[24];
        /// <summary>How wide she is, and how high a step she can take.</summary>
        float _skyWide = 0.3f, _skyStep = 0.3f; void SkyBody() { var c = _me.GetComponent<CharacterController>(); if (c == null) return; float s = c.transform.lossyScale.x; _skyWide = Mathf.Clamp((c.radius + c.skinWidth) * s, 0.12f, 0.6f); _skyStep = Mathf.Clamp(c.stepOffset * c.transform.lossyScale.y, 0.12f, 0.5f); }
        /// <summary>Floor to step on here, coming from that height, and room for a body over it.</summary>
        bool SkyRoom(float x, float z, float from, out float y, float wide)
        {
            y = from; if (!Physics.Raycast(new Vector3(x, from + 1.1f, z), Vector3.down, out var h, 1.75f, ~0, QueryTriggerInteraction.Ignore) || h.normal.y < 0.6f || h.point.y - from > 0.38f) return false; y = h.point.y;
            int n = Physics.OverlapCapsuleNonAlloc(new Vector3(x, y + 0.27f + wide, z), new Vector3(x, y + 1.66f - wide, z), wide, _skyHit, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (!(_skyHit[i] is CharacterController) && !_skyHit[i].transform.IsChildOf(_me.transform)) return false; return true;
        }
        /// <summary>Between two spots half a step apart: a step too high to take (and not a slope).</summary>
        bool SkyLedge(Vector3 a, float ya, Vector3 b, float yb)
        {
            if (yb - ya < _skyStep - 0.04f) return false; float last = ya; for (int i = 1; i <= 6; i++) { var p = Vector3.Lerp(a, b, i / 6f); if (!Physics.Raycast(new Vector3(p.x, yb + 0.6f, p.z), Vector3.down, out var h, 1.6f, ~0, QueryTriggerInteraction.Ignore)) return true; if (h.point.y - last > _skyStep - 0.04f) return true; last = h.point.y; } return false;
        }
        static float SkyGround(Vector3 p) => Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, out var h, 2.4f, ~0, QueryTriggerInteraction.Ignore) ? h.point.y : p.y;
        /// <summary>Nothing stands between the two, not even a stool.</summary>
        bool SkyOpen(Vector3 a, Vector3 b)
        {
            int n = Mathf.Max(1, Mathf.CeilToInt(Flat(b - a).magnitude / 0.3f)); float y = SkyGround(a); for (int i = 1; i <= n; i++) { var p = Vector3.Lerp(a, b, i / (float)n); float was = y; if (!SkyRoom(p.x, p.z, y, out y, _skyWide + 0.03f) || SkyLedge(Vector3.Lerp(a, b, (i - 1f) / n), was, p, y)) return false; } return Mathf.Abs(y - b.y) < 1.9f;
        }
        /// <summary>Round what stands between two places: a search over the floor, half a step at a time. Null: no way round within a few meters.</summary>
        List<Vector3> SkyRound(Vector3 a, Vector3 b)
        {
            const float C = 0.42f; float span = Flat(b - a).magnitude; var open = new List<(int x, int z)> { (0, 0) }; var tall = new Dictionary<(int x, int z), float> { [(0, 0)] = SkyGround(a) }; var cost = new Dictionary<(int x, int z), float> { [(0, 0)] = 0 }; var was = new Dictionary<(int x, int z), (int x, int z)>(); var done = new HashSet<(int x, int z)>();
            Vector3 At((int x, int z) c) => new Vector3(a.x + c.x * C, tall.TryGetValue(c, out float q) ? q : a.y, a.z + c.z * C);
            for (int turn = 0; turn < 1500 && open.Count > 0; turn++)
            {
                int k = 0; float low = float.MaxValue; for (int i = 0; i < open.Count; i++) { float f = cost[open[i]] + Flat(b - At(open[i])).magnitude; if (f < low) { low = f; k = i; } }
                var u = open[k]; open.RemoveAt(k); if (!done.Add(u)) continue; var here = At(u);
                if (Flat(b - here).magnitude < C * 1.1f && Mathf.Abs(b.y - here.y) < 1.9f)
                {
                    var l = new List<Vector3> { b }; for (var c = u; c != (0, 0); c = was[c]) l.Add(At(c)); l.Add(a); l.Reverse();
                    for (int i = 0; i + 2 < l.Count; i++) { int j = Mathf.Min(i + 16, l.Count - 1); while (j > i + 1 && !SkyOpen(l[i], l[j])) j--; l.RemoveRange(i + 1, j - i - 1); } return l;
                }
                for (int dx = -1; dx <= 1; dx++) for (int dz = -1; dz <= 1; dz++)
                {
                    var v = (x: u.x + dx, z: u.z + dz); if (dx == 0 && dz == 0 || done.Contains(v)) continue; var p = new Vector3(a.x + v.x * C, 0, a.z + v.z * C); if (Flat(p - a).magnitude + Flat(b - p).magnitude > span + 9f) continue;
                    float c = cost[u] + (dx != 0 && dz != 0 ? 1.414f : 1f) * C; if (cost.TryGetValue(v, out float had) && had <= c || !SkyRoom(p.x, p.z, here.y, out float y, _skyWide + 0.06f) || SkyLedge(here, here.y, p, y)) continue; tall[v] = y; cost[v] = c; was[v] = u; open.Add(v);
                }
            }
            return null;
        }
        /// <summary>The same way, but round the chairs, tables and barrows that stand on it now. True: something was changed.</summary>
        bool SkyMend(List<Vector3> l)
        {
            SkyBody(); int had = l.Count; bool other = false; for (int i = l.Count - 2; i > 0; i--) if (!SkyRoom(l[i].x, l[i].z, SkyGround(l[i]), out _, _skyWide + 0.03f)) { l.RemoveAt(i); other = true; }
            for (int i = 0; i + 1 < l.Count; i++) { if (SkyOpen(l[i], l[i + 1])) continue; var r = SkyRound(l[i], l[i + 1]); if (r == null) { Debug.Log($"[AI] up there: no way round between {l[i] - SkyTown.At:0.0} and {l[i + 1] - SkyTown.At:0.0}"); continue; } if (r.Count < 3) continue; l.InsertRange(i + 1, r.GetRange(1, r.Count - 2)); i += r.Count - 2; other = true; }
            return other || l.Count != had;
        }

        static List<SkyNode> SkyNet()
        {
            if (_skyNet != null) return _skyNet; if (!SkyTown.Up || SkyTown.Streams.Count == 0) return null; var n = new List<SkyNode>(); var told = SkyTown.Told; int path = 0; Vector3 W(JToken q) => SkyTown.At + new Vector3((float)q[0], (float)q[1], (float)q[2]);
            int Add(Vector3 p, int of) { n.Add(new SkyNode { at = p, path = of }); return n.Count - 1; }
            void Both(int a, int b, float dear = 1) { float c = Vector3.Distance(n[a].at, n[b].at) * dear; n[a].on.Add(new SkyEdge { to = b, cost = c }); n[b].on.Add(new SkyEdge { to = a, cost = c }); }
            var join = new List<(int node, float far)>(); void Line(IEnumerable<Vector3> pts) { int last = -1; path++; foreach (var p in pts) { int i = Add(p, path); if (last >= 0) Both(last, i); else join.Add((i, 16f)); last = i; } join.Add((last, 16f)); }
            var porch = new List<int>(); foreach (var w in told["ways"]) { if (((string)w["name"]).StartsWith("Hall")) porch.Add(n.Count); Line(w["pts"].Select(W)); } Line(told["landing"]["walk"].Select(W));
            // (through the garden: along its brook, a little to one side of it)
            if (told["water"] is JObject wet) { var b = wet["brook"].Select(W).ToList(); Line(Enumerable.Range(0, b.Count).Select(i => { var d = Flat(b[Mathf.Min(i + 1, b.Count - 1)] - b[Mathf.Max(i - 1, 0)]).normalized; return b[i] + new Vector3(d.z, 0, -d.x) * 2.2f; })); }
            // the homes: ledge, door, the middle of the floor
            var ledge = new Dictionary<string, int>(); var homes = told["homes"].ToDictionary(h => (string)h["name"], h => h);
            foreach (var s in SkyTown.Streams.Where(s => !s.socks && s.day == null))
            {
                int begin = Add(s.way.at[0], ++path); join.Add((begin, 14f)); var ids = new List<int>();
                foreach (var q in s.stops)
                {
                    if (!ledge.TryGetValue(q.name, out int l))
                    {
                        l = Add(q.at, ++path); ledge[q.name] = l; if (q.name == "the summit") _skyOut = l; else join.Add((l, homes.ContainsKey(q.name) ? 5f : 16f)); if (q.name == "the Hall") porch.Add(l);
                        if (homes.TryGetValue(q.name, out var h)) { var stand = W(h["stand"]); var door = W(h["door"]); door.y = stand.y; int a = Add(door, path), b = Add(stand, path); Both(l, a); Both(a, b); }
                    }
                    ids.Add(l); n[begin].on.Add(new SkyEdge { to = l, cost = 9 + q.along * 0.3f, by = s, stop = q });
                }
                for (int i = 0; i < ids.Count; i++) for (int j = i + 1; j < ids.Count; j++) n[ids[i]].on.Add(new SkyEdge { to = ids[j], cost = 9 + (s.stops[j].along - s.stops[i].along) * 0.3f, by = s, along = s.stops[i].along, stop = s.stops[j] });
            }
            // through the Hall: the air has one between its doors and the floor in its middle
            int mid = Add(new Vector3(SkyTown.HallAt.x, SkyTown.HallFloor + 0.05f, SkyTown.HallAt.z), ++path); foreach (int p in porch) if (SkyClear(n[p].at + Vector3.up * 0.4f, n[mid].at + Vector3.up * 0.4f)) { float c = 6 + Vector3.Distance(n[p].at, n[mid].at); n[p].on.Add(new SkyEdge { to = mid, cost = c, hall = true }); n[mid].on.Add(new SkyEdge { to = p, cost = c, hall = true }); }
            // where one of these ends beside another, one walks over
            foreach (var (i, far) in join)
            {
                int most = 3; foreach (int k in Enumerable.Range(0, n.Count).Where(k => n[k].path != n[i].path && Mathf.Abs(n[k].at.y - n[i].at.y) < 2.8f && Flat(n[k].at - n[i].at).magnitude < far && k != _skyOut).OrderBy(k => (n[k].at - n[i].at).sqrMagnitude))
                { if (!SkyFloor(n[i].at, n[k].at)) continue; Both(i, k, SkyClear(n[i].at, n[k].at) ? 1 : 1.7f); if (--most == 0) break; }
            }
            Debug.Log($"[AI] the ways of {SkyTown.Name}: {n.Count} places, {n.Sum(q => q.on.Count)} ways between them, {porch.Count(p => n[p].on.Any(e => e.hall))} doors of the Hall"); return _skyNet = n;
        }

        /// <summary>The way in, about, or out of the town in the clouds. False: not up there, or by her own wings.</summary>
        bool SkyPlanned(Vector3 from, Vector3 dest, Target t, out Vector3[] corners, out string lost)
        {
            corners = null; lost = null; _ride = null; _skyWay = false; if (!SkyTown.There) return false; bool here = SkyTown.Holds(from), there = SkyTown.Holds(dest); if (!here && !there) return false; if (_me.CanFly && (_me.InFlight || !here || !there || Aloft(t) != null)) return false;
            if (!here) { lost = $"{t.name} is far up in the sky, inside a cloud, where nobody can walk to. You could go along with somebody in a hot-air balloon, or put on flying shoes or wings first"; return true; }
            var net = SkyNet(); if (net == null) return false; if (_me.Steering) StopRiding(); int n = net.Count; _skyDest = dest;
            // from where she stands: every place near enough that she can walk over to; if there is none, the nearest
            var cost = new float[n]; var by = new SkyEdge[n]; var was = new int[n]; var done = new bool[n]; for (int i = 0; i < n; i++) { cost[i] = float.MaxValue; was[i] = -1; }
            int Near(Vector3 p) => Enumerable.Range(0, n).Where(i => i != _skyOut).OrderBy(i => (net[i].at - p).sqrMagnitude + Mathf.Pow(net[i].at.y - p.y, 2) * 6).First(); bool any = false; int goal = -1; float best = float.MaxValue;
            for (int i = 0; i < n; i++) { float d = Flat(net[i].at - from).magnitude; if (d < 13f && Mathf.Abs(net[i].at.y - from.y) < 2.8f && i != _skyOut && SkyFloor(from, net[i].at)) { cost[i] = d * (SkyClear(from, net[i].at) ? 1 : 1.7f); any = true; } } if (!any) cost[Near(from)] = 0;
            var ends = new float[n]; for (int i = 0; i < n; i++) ends[i] = -1; bool over = false;
            if (!there) ends[_skyOut] = 0; else { for (int i = 0; i < n; i++) { float d = Flat(net[i].at - dest).magnitude; if (d < 13f && Mathf.Abs(net[i].at.y - dest.y) < 2.8f && i != _skyOut && SkyFloor(net[i].at, dest)) { ends[i] = d * (SkyClear(net[i].at, dest) ? 1 : 1.7f); over = true; } } if (!over) ends[Near(dest)] = 0; }
            if (there && Flat(dest - from).magnitude < 13f && Mathf.Abs(dest.y - from.y) < 2.8f && SkyFloor(from, dest) && SkyOpen(from, dest)) { corners = new[] { from, dest }; _walkLimit = 75f; _wayLong = Flat(dest - from).magnitude; _skyWay = true; _skyCorner = -1; return true; }
            while (true)
            {
                int u = -1; for (int i = 0; i < n; i++) if (!done[i] && cost[i] < float.MaxValue && (u < 0 || cost[i] < cost[u])) u = i; if (u < 0 || cost[u] >= best) break; done[u] = true; if (ends[u] >= 0 && cost[u] + ends[u] < best) { best = cost[u] + ends[u]; goal = u; }
                foreach (var e in net[u].on) if (cost[u] + e.cost < cost[e.to]) { cost[e.to] = cost[u] + e.cost; was[e.to] = u; by[e.to] = e; }
            }
            if (goal < 0) { lost = $"you can't see a way to get to {t.name} from here"; return true; }
            // on foot up to where the air takes her, or all the way; the rest is worked out again from where it sets her down
            var way = new List<int>(); for (int i = goal; i >= 0; i = was[i]) way.Add(i); way.Reverse(); var l = new List<Vector3> { from }; int k = 0; for (; k < way.Count; k++) { if (k > 0 && (by[way[k]].by != null || by[way[k]].hall)) break; l.Add(net[way[k]].at); }
            if (k < way.Count) { _ride = by[way[k]]; _rideTo = net[way[k]].at; } else if (over) l.Add(dest);
            // (not back to a place behind her first)
            while (l.Count > 2 && Flat(l[2] - from).magnitude < 13f && Mathf.Abs(l[2].y - from.y) < 2.5f && SkyFloor(from, l[2]) && SkyOpen(from, l[2])) l.RemoveAt(1);
            SkyMend(l); _skyMends = 0; corners = l.ToArray(); _wayLong = best; _walkLimit = 60f + best / 1.2f; _skyWay = true; _skyCorner = -1; return true;
        }

        /// <summary>To where the air takes her along, in it, and on from where it sets her down. True: nothing else moves her.</summary>
        bool SkySteer()
        {
            if (!SkyTown.There) { _ride = null; return false; } var pos = _me.transform.position; if (!_beenUp && SkyTown.Holds(pos)) _beenUp = true;
            if (_me.Carried)
            {
                _me.aiMove = Vector3.zero; _blown = true; var next = _me.WayNext; if (_askedStop || next == null) return true;
                // (out at her door; or, taken along without having meant to, at the next one)
                if (_ride?.stop != null ? next == _ride.Value.stop : _ride == null) { _askedStop = true; if (_ride == null || !IsLast(next)) _me.aiStepOut = true; } return true;
            }
            if (_blown)
            {
                _blown = false; _askedStop = false; _ride = null; _stuckFor = 0; _lastPos = pos; if (_corners == null || _walkTarget == null) return false; var no = Plan(_walkTarget, _arrive); if (no != null) Finish(no); return true;
            }
            if (!_skyWay || _corners == null) return false; if (_me.OwnWay && _me.InFlight || !SkyTown.Holds(pos)) { _ride = null; _skyWay = false; return false; } float now = Time.time;
            if (_walkTarget != null && _walkTarget.kind == "person" && _walkTarget.transform != null && now - _walkStarted > 1f && (PlaceOf(_walkTarget) - _skyDest).magnitude > (_ride != null ? 6f : Mathf.Max(1.5f, (pos - _skyDest).magnitude * 0.25f))) { var no = Plan(_walkTarget, _arrive); if (no != null) Finish(no); return true; }
            var end = _corners[_corners.Length - 1]; float near = Flat(end - pos).magnitude;
            if (_ride != null && _corner >= _corners.Length - 1 && near < 1.1f && Mathf.Abs(end.y - pos.y) < 1.9f)
            {
                var e = _ride.Value; _askedStop = false; _blown = true; _me.aiMove = Vector3.zero; if (e.hall) _me.Glide(new SkyTown.Way(new[] { pos, Vector3.Lerp(pos, _rideTo, 0.33f) + Vector3.up * 0.25f, Vector3.Lerp(pos, _rideTo, 0.67f) + Vector3.up * 0.25f, _rideTo + Vector3.up * 0.1f }, 3.2f, "")); else _me.Board(e.by, e.along); Debug.Log(e.hall ? "[AI] through the Hall" : $"[AI] into the stream \"{e.by.name}\" for {e.stop?.name}"); return true;
            }
            if (_ride == null && _walkTarget != null)
            {
                bool person = _walkTarget.kind == "person" && _walkTarget.transform != null; var goal = person ? PlaceOf(_walkTarget) : _skyDest; if (Flat(goal - pos).magnitude < _arrive + (person ? 0 : 0.35f) && Mathf.Abs(goal.y - pos.y) < 1.4f) { Finish(Arrived(_walkTarget)); return true; }
                if (_corner >= _corners.Length - 1 && near < 0.3f) { Finish((goal - pos).magnitude < 3.5f ? Arrived(_walkTarget) : "you are as near to " + _walkTarget.name + " as you can get"); return true; }
            }
            while (_corner < _corners.Length - 1 && Flat(_corners[_corner] - pos).magnitude < 0.5f && Mathf.Abs(_corners[_corner].y - pos.y) < 1.4f) _corner++;
            // (the footways are clear from place to place: she keeps to them, and only looks for a way round something when she gets no nearer)
            var to = Flat(_corners[_corner] - pos); float d = to.magnitude; if (_corner != _skyCorner || d < _skyNear - 0.1f || now - _skyNearAt > 60) { _skyCorner = _corner; _skyNear = d; _skyNearAt = now; } bool held = now - _skyNearAt > 1.2f;
            // (still no nearer: somebody has put something there since she set off, so she looks again for how to get round)
            if (now - _skyNearAt > 2.5f + _skyMends && _skyMends < 5) { _skyMends++; var again = new List<Vector3> { pos }; for (int i = _corner; i < _corners.Length; i++) again.Add(_corners[i]); if (SkyMend(again)) { _corners = again.ToArray(); _corner = 1; _skyCorner = -1; return true; } }
            float want = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, left = d; for (int i = _corner + 1; i < _corners.Length && left < 30; i++) left += Vector3.Distance(_corners[i - 1], _corners[i]); float pace = held ? TownStep(pos, to, ref want) : left > 25 ? Mathf.Lerp(_me.walkSpeed, _me.RunNow, 0.8f) : _me.walkSpeed;
            _yaw = Mathf.MoveTowardsAngle(_yaw, want, 300f * Time.deltaTime); float off = Mathf.Abs(Mathf.DeltaAngle(_yaw, want)); _me.aiMove = new Vector3(0, 0, off < 50f ? pace * Mathf.Lerp(1f, 0.5f, off / 50f) : 0f); _pitch = Mathf.MoveTowards(_pitch, 8f, 60f * Time.deltaTime); _lookAt = null;
            if (now - _skyNearAt > 14f || now - _walkStarted > _walkLimit) { Debug.Log($"[AI] up there something is in the way at {pos - SkyTown.At:0.0}, before {_corners[_corner] - SkyTown.At:0.0}; near: {string.Join(", ", Physics.OverlapSphere(pos + Vector3.up * 0.8f, 0.95f, ~0, QueryTriggerInteraction.Ignore).Where(c => !c.transform.IsChildOf(_me.transform)).Select(c => $"{c.name} {c.bounds.center - SkyTown.At:0.0} {c.bounds.size:0.0}").Take(6))}"); _ride = null; _skyWay = false; Finish("something is in the way, and you stopped"); } return true;
        }
        bool _skyWay; int _skyCorner, _skyMends; float _skyNear, _skyNearAt;
        bool IsLast(SkyTown.Stop s) { foreach (var q in SkyTown.Streams) if (q.stops.Count > 0 && q.stops[q.stops.Count - 1] == s) return true; return false; }

        /// <summary>Flying to the town: up beside its cloud, clear of everything, and in over the Landing. Where to steer for just now, and whether as high as that.</summary>
        static Vector3 SkyDoor(Vector3 pos, Vector3 goal)
        {
            var land = SkyTown.LandingAt; var out_ = Flat(land - SkyTown.Middle).normalized; if (SkyTown.Holds(pos) && Flat(land - pos).magnitude < 170f && pos.y > land.y - 12f || SkyTown.Holds(pos) && pos.y > SkyTown.At.y - 60f && Flat(goal - pos).magnitude < 60f) return Flat(goal - land).magnitude < 14f || Flat(goal - pos).magnitude < 60f ? goal : land;
            // (once before the Landing, on the side of it where nothing is but air: straight in)
            var from = Flat(pos - land); float far = Vector3.Dot(from, out_), aside = (from - out_ * far).magnitude; if (far > -8f && far < 190f && aside < 50f && pos.y > land.y - 10f && pos.y < land.y + 60f) return Flat(goal - land).magnitude < 14f ? goal : land;
            return land + out_ * 130f + Vector3.up * 10f;
        }

        // ------------------------------------------------------------------ in words

        static IEnumerable<Target> SkyTargets()
        {
            var me = Media.Radio.LocalPlayer(); if (!SkyTown.There || me == null) yield break; if (!SkyTown.Holds(me.transform.position))
            {
                // (from below: only who has been there, or was told of it, knows of such a place)
                if (_beenUp && !Finds.Found.Any(f => f.name == SkyTown.Name)) yield return new Target { name = SkyTown.Name, kind = "place", point = SkyTown.LandingAt, alias = SkyTown.Name.ToLowerInvariant() + " town in the clouds sky town" }; yield break;
            }
            var told = SkyTown.Told; Vector3 W(JToken q) => SkyTown.At + new Vector3((float)q[0], (float)q[1], (float)q[2]);
            Target T(string name, Vector3 at, string alias) => new Target { name = name, kind = "place", point = at, alias = alias.ToLowerInvariant() };
            yield return T("the Landing", SkyTown.LandingAt, "the landing jetty platform overmorrow"); if (told["counter"] is JObject c) yield return T("the counter for lost things", SkyTown.LandingAt + Flat(W(c["at"]) - SkyTown.LandingAt) * 0.55f, "the counter lost things lost property found desk");
            foreach (var s in told["shops"]) { float a = (float)s["yaw"] * Mathf.Deg2Rad; yield return T((string)s["name"], W(s["at"]), (string)s["name"] + " " + s["key"] + " shop overmorrow"); }
            foreach (var h in told["homes"]) { string sign = (string)h["sign"]; yield return T($"{h["name"]}, \"{sign}\"", W(h["stand"]), $"{h["name"]} overmorrow cloud" + (sign.Contains("Upstairs") || sign.StartsWith("Could") ? "" : " " + sign)); }
            yield return T("the Hall of Odd Socks", new Vector3(SkyTown.HallAt.x, SkyTown.HallFloor + 0.05f, SkyTown.HallAt.z), "the hall of odd socks sock hall"); if (told["water"] is JObject w) yield return T("the garden in the clouds", W(w["brook"][6]) + Vector3.up * 0.05f, "the garden in the clouds brook birches trees"); if (told["pool"] is JObject p) yield return T("the ball of water", W(p["leaf"]), "the ball of water pool swim");
        }

        /// <summary>Where that is in the town in the clouds.</summary>
        static string SkyWhere(Vector3 at)
        {
            var told = SkyTown.Told; Vector3 W(JToken q) => SkyTown.At + new Vector3((float)q[0], (float)q[1], (float)q[2]); string In(string s) => $"in {SkyTown.Name}, the town inside a cloud, high up in the sky: {s}";
            int home = SkyTown.HomeAt(at); if (home > 0) foreach (var h in SkyTown.Homes()) if (h.n == home) return In($"in home {home}, \"{h.name}\""); if (SkyTown.InBall(at)) return In("in the ball of water"); if (SkyTown.InHall(at, out _, out _, out _)) return In("in the Hall of Odd Socks");
            string best = "on one of its footways"; float near = 8f; foreach (var s in told["shops"]) { float d = (W(s["at"]) - at).magnitude; if (d < near) { near = d; best = d < 4f ? $"in the shop {s["name"]}" : $"on the lane under the umbrellas, by the shop {s["name"]}"; } } if (near < 8f) return In(best);
            if (told["water"] is JObject w && w["brook"].Any(q => (W(q) - at).magnitude < 16f)) return In("in its garden, among the birches"); if ((SkyTown.LandingAt - at).magnitude < 15f) return In("on the Landing, by the counter for lost things"); foreach (var h in SkyTown.Homes()) if ((h.at - at).magnitude < h.r + 5f) return In($"at the door of home {h.n}, \"{h.name}\""); return In(best);
        }

        // ------------------------------------------------------------------ for checking (-tg-ai-skyprobe)

        IEnumerator SkyProbe()
        {
            if (_probing) yield break; _probing = true; HouseLayout.SaveEnabled = false; NetGame.AutoWalkPaused = true; _me.GetComponent<CharacterController>().enabled = true; int bad = 0; void Say(bool ok, string s) { if (!ok) bad++; Debug.Log("[SkyAi] " + (ok ? "ok: " : "WRONG: ") + s); }
            float t0 = Time.time; while ((!Town.Town.Ready || !_navBuilt || _navStale || SkyTown.Streams.Count == 0) && Time.time - t0 < 200) yield return null; Application.targetFrameRate = 60; Makers.TestDay = (Makers.Wanderer.index + 3) % 8; string said = "";
            string N(Vector3 p) => (p - SkyTown.At).ToString("0.0");
            string only = Environment.GetEnvironmentVariable("TG_SKYAI");
            IEnumerator Go(string to, Vector3 at, float within, float limit)
            {
                if (!string.IsNullOrEmpty(only) && !only.Contains(to)) yield break;
                _named.Clear(); var job = Do("walk_to", new JObject { ["target"] = to }); float b = Time.time, traced = 0; var by = new List<string>(); while (Time.time - b < limit && !((_me.transform.position - at).magnitude < within && !_me.Carried && !_me.InFlight && _corners == null))
                {
                    if (_me.Carried) { string s = _me.WayNext != null ? "air" : "a glide"; if (by.Count == 0 || by[by.Count - 1] != s) by.Add(s); } else if (by.Count > 0 && by[by.Count - 1] != "on foot") by.Add("on foot"); if (job.IsCompleted) said = job.IsFaulted ? "FAULT " + job.Exception.InnerException : job.Result;
                    if (Time.time > traced) { traced = Time.time + 12; Debug.Log($"[SkyAi]   at {N(_me.transform.position)}{(_corners != null ? $", corner {_corner} of {_corners.Length} {N(_corners[Mathf.Min(_corner, _corners.Length - 1)])}" : ", no way")}{(_ride != null ? ", then " + (_ride.Value.hall ? "the Hall" : _ride.Value.by.name + " to " + _ride.Value.stop.name) : "")}{(_me.InFlight ? $", flying, gap {_me.FlyGap:0}" : "")}"); } yield return null; if (_corners == null && _longWalk == null && job.IsCompleted && !_me.Carried && Time.time - b > 6) break;
                }
                Say((_me.transform.position - at).magnitude < within, $"walk_to {to}: {Time.time - b:0} s, {(by.Count == 0 ? "on foot" : string.Join(", ", by))}; {(_me.transform.position - at).magnitude:0.0} m from it, at {N(_me.transform.position)}; {SkyWhere(_me.transform.position)}; \"{said}\""); var w = _walk; _walk = null; _corners = null; _longWalk = null; _ride = null; w?.TrySetResult("enough"); yield return new WaitForSeconds(1);
            }
            // ---- on the ground with nothing to fly with: she is told
            var top = SkyTown.At + new Vector3(0, -866f, -40f); var foot = new Vector3(top.x + 900f, 0, top.z); foot.y = Ground.Field.At(foot.x, foot.z) + 0.3f; Ground.FirmNow(foot); _me.Warp(foot); yield return new WaitForSeconds(2);
            var lost = Plan(new Target { name = "Overmorrow", kind = "place", point = SkyTown.LandingAt }, 2f); Say(lost != null && lost.Contains("up in the sky"), $"from the ground without wings: \"{lost}\"");
            // ---- about in the town
            _me.ConsoleFrozen = true; _me.Warp(SkyTown.LandingAt + Vector3.up * 0.6f); t0 = Time.time; while (!SkyTown.Up && Time.time - t0 < 60) yield return null; yield return new WaitForSeconds(1); _me.ConsoleFrozen = false; yield return new WaitForSeconds(3); Say(SkyNet() != null, "she knows the ways"); Say(OutsideText().Contains("Landing"), OutsideText());
            var told = SkyTown.Told; Vector3 W(JToken q) => SkyTown.At + new Vector3((float)q[0], (float)q[1], (float)q[2]); Vector3 Stand(int h) => W(told["homes"][h - 1]["stand"]);
            yield return Go("Strings Attached", W(told["shops"].First(s => (string)s["key"] == "strings")["at"]), 4.5f, 120); yield return Go("Mostly Air", W(told["shops"].First(s => (string)s["key"] == "bakery")["at"]), 4.5f, 120);
            yield return Go("Home 3", Stand(3), 2.5f, 160); yield return Go("the garden in the clouds", W(told["water"]["brook"][6]), 4f, 200); yield return Go("Home 21", Stand(21), 2.5f, 400); yield return Go("the Hall of Odd Socks", new Vector3(SkyTown.HallAt.x, SkyTown.HallFloor, SkyTown.HallAt.z), 3f, 300); yield return Go("Overmarket", W(told["shops"].First(s => (string)s["key"] == "market")["at"]), 5f, 200);
            // ---- she falls: the air brings her back, and on she goes
            _me.Warp(SkyTown.At + new Vector3(-20, -8, -40)); yield return new WaitForSeconds(1); yield return Go("the Landing", SkyTown.LandingAt, 4f, 120);
            // ---- up from the ground in flying shoes
            Ground.FirmNow(foot); _me.Warp(foot); yield return new WaitForSeconds(2); NetGame.Instance.SendHandPlace(new HouseLayout.State { key = HouseLayout.NewKey(), id = "shoes_comet", present = true, pos = _me.transform.position + Vector3.left, rot = Quaternion.identity }); yield return new WaitForSeconds(3); { var job = Do("wear_shoes", new JObject { ["which"] = "flying" }); float b = Time.time; while (!job.IsCompleted && Time.time - b < 40) yield return null; Say(_me.Feet != null && _me.Feet.kind.flies, "flying shoes on"); }
            Time.timeScale = 2; yield return Go("Overmorrow", SkyTown.LandingAt, 9f, 500); Time.timeScale = 1;
            Debug.Log($"[SkyAi] done: {bad} wrong");
        }
    }
}
