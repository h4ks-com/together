using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Cooking;
using Together.Fly;
using Together.Net;
using Together.Town;
using UnityEngine;
using UnityEngine.AI;

namespace Together.AI
{
    /// <summary>
    /// The whole island on foot. Near the house she has her own map of every step; beyond it she finds her way by the
    /// town's streets and bridges, and goes round what stands in them. The two are joined wherever the street's land can
    /// be left. She knows the places by name, can wait for a tram at its stop, and swims in the sea.
    /// </summary>
    public partial class AiAgent
    {
        string _longWalk; float _walkLimit = 75f; float _dodge, _dodgeUntil;

        static TownLand Isle => Town.Town.Ready ? Town.Town.One.Land : null;
        static bool InTown(Vector3 w)
        {
            if (Isle == null || Street.Doc == null) return false; var e = Street.Doc.Extent(4f); var p = PlanDoc.Plan(w); return p.x < e.x0 + 0.5f || p.x > e.x1 - 0.5f || p.y < e.y0 + 0.5f || p.y > e.y1 - 0.5f;
        }
        static readonly RaycastHit[] Down = new RaycastHit[16];
        /// <summary>The ground (or the bridge) at a spot of the town.</summary>
        static Vector3 TownAt(Vector2 p)
        {
            float g = Mathf.Max(Isle.At(p), TownPlan.Sea); var w = PlanDoc.World(p.x, p.y, g); int n = Physics.RaycastNonAlloc(w + Vector3.up * 4.4f, Vector3.down, Down, 5.5f, ~0, QueryTriggerInteraction.Ignore); float best = g;
            for (int i = 0; i < n; i++) { var c = Down[i].collider; if (c is CharacterController || c.GetComponentInParent<Craft>() != null || c.GetComponentInParent<TownHouse>() != null) continue; if (Down[i].normal.y > 0.6f && Down[i].point.y > best && Down[i].point.y < g + 4f && (c.GetComponentInParent<TownThing>() == null || TownPlan.OnWater(c.GetComponentInParent<TownThing>().id))) best = Down[i].point.y; }
            w.y = best; return w;
        }

        /// <summary>The way from one place to another when either is out in the town: corners, or null and why.</summary>
        Vector3[] TownWay(Vector3 from, Vector3 dest, out string why)
        {
            why = null; var isle = Isle; bool a = InTown(from), b = InTown(dest); Vector2 pf = PlanDoc.Plan(from), pd = PlanDoc.Plan(dest);
            List<Vector3> Out(Vector2 s, Vector2 g)
            {
                if ((g - s).magnitude < 40) { bool ok = true; int n = Mathf.CeilToInt((g - s).magnitude / 1.5f); for (int i = 0; i <= n && ok; i++) ok = isle.Walkable(Vector2.Lerp(s, g, n == 0 ? 0 : i / (float)n)); if (ok && isle.At(s) > TownPlan.Sea - 0.2f && isle.At(g) > TownPlan.Sea - 0.2f) return new List<Vector3> { TownAt(s), TownAt(g) }; }
                var r = isle.Route(s, g); if (r == null) return null; var l = r.Select(TownAt).ToList(); if (isle.Walkable(g)) l.Add(TownAt(g)); return l;
            }
            if (a && b) { var l = Out(pf, pd); if (l == null) why = "there is no way there on foot"; return l?.ToArray(); }
            // across the edge of the street's land: the spot on it nearest the straight way that her own map reaches
            var inside = a ? dest : from; Vector2 pi = a ? pd : pf, po = a ? pf : pd; var e = Street.Doc.Extent(4f); var mid = new Vector2((e.x0 + e.x1) / 2, (e.y0 + e.y1) / 2);
            if (!NavMesh.SamplePosition(inside, out var start, 2.6f, NavMesh.AllAreas)) { why = "you can't see a way out of here"; return null; }
            // from the house or its garden it goes by the front gate, like anybody's
            var path = new NavMeshPath(); var yard = new List<Vector3>(); var hm = StreetDoc.Home;
            if (pi.x > Mathf.Min(hm.x0, hm.x1) - 1 && pi.x < Mathf.Max(hm.x0, hm.x1) + 1 && pi.y > Mathf.Min(hm.y0, hm.y1) - 1 && pi.y < Mathf.Max(hm.y0, hm.y1) + 1 && Kitchen.FrontGate(out var gate))
            {
                var mg = (gate - PlanDoc.World((hm.x0 + hm.x1) / 2, (hm.y0 + hm.y1) / 2, gate.y)); mg.y = 0; var outside = Grounded(gate + (Mathf.Abs(mg.z) > Mathf.Abs(mg.x) ? new Vector3(0, 0, Mathf.Sign(mg.z)) : new Vector3(Mathf.Sign(mg.x), 0, 0)) * 1.6f);
                if (NavMesh.SamplePosition(outside, out var og, 1.5f, NavMesh.AllAreas) && NavMesh.CalculatePath(start.position, og.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete) { yard.AddRange(path.corners); start = og; pi = PlanDoc.Plan(og.position); }
            }
            var edge = new List<(Vector2 at, Vector2 outwards)>(); for (float x = e.x0 + 3; x < e.x1 - 2; x += 4) { edge.Add((new Vector2(x, e.y0 + 1.6f), Vector2.down)); edge.Add((new Vector2(x, e.y1 - 1.6f), Vector2.up)); } for (float y = e.y0 + 3; y < e.y1 - 2; y += 4) { edge.Add((new Vector2(e.x0 + 1.6f, y), Vector2.left)); edge.Add((new Vector2(e.x1 - 1.6f, y), Vector2.right)); }
            int tried = 0;
            foreach (var (at, outwards) in edge.OrderBy(q => (q.at - pi).magnitude + (q.at - po).magnitude))
            {
                if (tried++ > 90) break; if (!NavMesh.SamplePosition(PlanDoc.World(at.x, at.y, StreetDoc.GroundZ), out var z, 1.6f, NavMesh.AllAreas)) continue;
                if (!NavMesh.CalculatePath(start.position, z.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                var beyond = at + outwards * 5f; var l = Out(a ? po : beyond, a ? beyond : po); if (l == null) continue;
                var home = new List<Vector3>(yard); home.AddRange(path.corners); if (a) { home.Reverse(); l.AddRange(home); return l.ToArray(); } home.AddRange(l); return home.ToArray();
            }
            why = "you can't find a way between the street and the town"; return null;
        }

        /// <summary>For Plan: a way through the town, if it takes one. True: it did (and corners are set, or why not).</summary>
        bool TownPlanned(Vector3 from, Vector3 dest, Target t, out Vector3[] corners, out string problem)
        {
            corners = null; problem = null; _walkLimit = 75f; if (Isle == null || (!InTown(from) && !InTown(dest))) return false;
            corners = TownWay(from, dest, out var why); if (corners == null) { problem = why + " (" + t.name + ")"; return true; }
            if (corners.Length == 1) corners = new[] { from, corners[0] }; float len = 0; for (int i = 1; i < corners.Length; i++) len += Vector3.Distance(corners[i - 1], corners[i]); _walkLimit = 45f + len / 1.4f; _wayLong = len; return true;
        }
        float _wayLong;

        /// <summary>How fast, and which way round what stands in front of her (out in the town, where her map shows no furniture).</summary>
        float TownStep(Vector3 pos, Vector3 to, ref float want)
        {
            if (!InTown(pos)) return _me.walkSpeed; float left = 0; for (int i = _corner + 1; i < _corners.Length && left < 60; i++) left += Vector3.Distance(_corners[i - 1], _corners[i]); left += to.magnitude;
            var dir = to.normalized; var chest = pos + Vector3.up * 0.75f; float far = Mathf.Min(1.5f, to.magnitude);
            bool Blocked(float by) { var d = Quaternion.Euler(0, by, 0) * dir; int n = Physics.SphereCastNonAlloc(chest, 0.26f, d, Down, far, ~0, QueryTriggerInteraction.Ignore); for (int i = 0; i < n; i++) if (Down[i].distance > 0 && Down[i].collider.transform != _me.transform && Mathf.Abs(Down[i].normal.y) < 0.5f && !(Down[i].collider is CharacterController)) return true; return false; }
            if (Time.time > _dodgeUntil) _dodge = 0;
            if (Blocked(_dodge)) { float sign = _dodge < 0 ? -1 : 1; foreach (float k in new[] { 25f, -25f, 50f, -50f, 80f, -80f, 110f, -110f }) if (!Blocked(k * sign)) { _dodge = k * sign; _dodgeUntil = Time.time + 0.7f; break; } }
            want += _dodge; return left > 25 ? Mathf.Lerp(_me.walkSpeed, _me.runSpeed, 0.8f) : _me.walkSpeed;
        }

        // ------------------------------------------------------------------ places

        static IEnumerable<Target> TownTargets()
        {
            if (Isle == null) yield break; foreach (var p in Town.Town.One.Plan.places) yield return new Target { name = p.name, kind = "place", point = TownAt(p.at), alias = (p.alias + " " + p.name + " town").ToLowerInvariant() };
            foreach (var (name, at, alias) in Quarters) yield return new Target { name = name, kind = "place", point = TownAt(at), alias = alias };
        }
        static readonly (string name, Vector2 at, string alias)[] Quarters = { ("the sea front", new Vector2(330, 1640), "beach sand seaside promenade sea"), ("the canal quarter", new Vector2(-262, 1030), "canals canal houses") };
        static TownPlan.Place Nearest(Vector2 p, out float d) { TownPlan.Place b = null; d = 1e9f; foreach (var q in Town.Town.One.Plan.places) { float e = (q.at - p).magnitude; if (e < d) { d = e; b = q; } } return b; }
        static string Quarter(Vector2 p)
        {
            if (Mathf.Abs(p.x + 560) < 150 && p.y > 380 && Isle.At(p) < TownPlan.Sea) return "on the lagoon"; if (TownPlan.Shore(p) < 0) return "out at sea";
            if (p.x > -100 && p.y > 1400) return "by the beach"; if (p.x > -450 && p.y > 720 && p.y < 1400) return "in the canal quarter"; if (p.x > -450) return "in the fields outside your street"; if (p.y > 1640) return "in the old town on the hill"; if (p.y > 520) return "in the middle of town"; return "by the harbour";
        }
        /// <summary>Where a spot of the town is, in words; null if it isn't in the town.</summary>
        static string TownWhere(Vector3 w)
        {
            if (!InTown(w)) return null; var p = PlanDoc.Plan(w); var n = Nearest(p, out float d); string q = Quarter(p); return d < 14 ? $"at {n.name}, {q}" : d < 90 ? $"{q}, near {n.name}" : q;
        }
        string TownLine()
        {
            if (Isle == null || _me.Aboard != null) return ""; var me = _me.transform.position; var p = PlanDoc.Plan(me);
            if (!InTown(me)) return "Beyond your street lies a whole island town with no cars: the canals, the beach and the big wheel, the towers, the old town, the harbour, the lighthouse, the balloon field, trams, boats and cable cars (walk_to any of them by name; it is a long walk).\n";
            var near = Town.Town.One.Plan.places.Select(q => (q.name, d: (q.at - p).magnitude)).OrderBy(q => q.d).Take(7).Select(q => $"{q.name} ({q.d:0} m)");
            return "You are out in the town. Places near here you can walk_to: " + string.Join(", ", near) + ", or home: the front gate.\n";
        }

        // ------------------------------------------------------------------ trams, boats and cable cars

        static float HullTo(Craft c, Vector3 p) { foreach (var col in c.GetComponentsInChildren<Collider>()) if (col.enabled && (col is BoxCollider || col is MeshCollider m && m.convex)) return Vector3.Distance(Flat(col.ClosestPoint(p + Vector3.up * (c.transform.position.y - p.y))), Flat(p)); return Flat(c.transform.position - p).magnitude; }

        /// <summary>Waits at the stop for the next one. Null: none, and why.</summary>
        async Task<(Craft c, string why)> WaitForOne(Craft like)
        {
            if (like is WheelCabin)
            {
                for (int i = 0; i < 40; i++) { var c = Craft.ByKey.Values.OfType<WheelCabin>().Where(x => x != null && x.NotIn() == null && x.High < 0.3f).OrderBy(x => x.High).FirstOrDefault(); if (c != null) return Flat(c.transform.position - _me.transform.position).magnitude < 14 ? (c, (string)null) : (null, "the big wheel isn't near you: walk_to it first"); await Wait(1f); } return (null, "no cabin came down");
            }
            if (!(like is Round r)) return (like, null); var me = _me.transform.position; if (r.NotIn() == null && HullTo(r, me) < 6f) return (r, null);
            int stop = -1; float bd = 1e9f; TownRoute way = null; foreach (var o in Craft.ByKey.Values.OfType<Round>().Where(x => x != null && x.label == r.label).Select(x => x.route).Distinct()) for (int i = 0; i < o.stops.Count; i++) { float d = Flat(o.At(o.stops[i].s) - me).magnitude; if (d < bd) { bd = d; stop = i; way = o; } }
            if (bd > 25) return (null, $"the nearest stop of the {r.label} is {way.stops[stop].name}, {bd:0} metres off: walk_to it first, then get_aboard");
            float began = Time.time; while (Time.time - began < 280f) { var c = Craft.ByKey.Values.OfType<Round>().FirstOrDefault(x => x != null && x.route == way && x.AtStop == stop && x.NotIn() == null); if (c != null) return (c, null); _lookPoint = way.At(way.stops[stop].s - 15) + Vector3.up; await Wait(0.5f); if (_me.Aboard != null) return (null, "you are aboard already"); }
            return (null, $"no {r.label} came");
        }

        int _offAt = -1; string _wordsAt;
        string GetOffAt(string where)
        {
            if (!(_me.Aboard is Round r)) return null; where = where.Trim().ToLowerInvariant(); int i = where.Length < 2 || where.StartsWith("next") ? -2 : r.route.stops.FindIndex(s => s.name.ToLowerInvariant().Contains(where) || where.Contains(s.name.ToLowerInvariant().Replace("the ", "")));
            if (i == -1) return $"the {r.label} doesn't stop at \"{where}\": it stops at {string.Join(", ", r.route.stops.Select(s => s.name))}"; _offAt = i == -2 ? r.route.NextStop(r.Place) : i; return $"you will get off at {r.route.stops[_offAt].name}";
        }
        void RoundTick(Round r)
        {
            if (_offAt < 0 || r.AtStop != _offAt || r.NotOff() != null) return; string n = r.route.stops[_offAt].name; if (_me.Disembark(out _)) { _offAt = -1; _yaw = _me.Yaw; Observe($"You got off the {r.label} at {n}. You are {StreetWhere(_me.transform.position)}", 1); }
        }

        float _steerUntil; Vector3 _steerTo; bool _steerSpot; int _steerDir;
        async Task<string> DoSteer(JObject a)
        {
            var c = _me.Aboard; if (!(c is Round) && !(c is RowBoat)) return c is Balloon ? "use fly_balloon" : "you aren't in anything you can steer (get_aboard first)";
            string what = ((string)a["do"] ?? "go").ToLowerInvariant(), to = ((string)a["towards"] ?? "").Trim().ToLowerInvariant(); if (what.Contains("let") || what.Contains("leave")) { if (_me.AtHelm) _me.LeaveSpot(); _steerUntil = 0; return $"you let go of the controls; {(c is Round ? "it finds its own way again" : "it drifts to a stop")}"; }
            if (!_me.AtHelm) { if (c.Steered) return "somebody else has the controls"; if (_me.AboardSpot >= 0) _me.LeaveSpot(); _me.TakeSpot(c.HelmSpot); } if (what.Contains("ring") || what.Contains("bell")) { (c as Round)?.Bell(); return "you rang the bell"; }
            float sec = Mathf.Clamp(float.TryParse(((string)a["seconds"] ?? "").Trim(), out float v) ? v : 20, 3, 90); _steerDir = what.Contains("stop") ? 0 : what.Contains("back") ? -1 : 1; _steerSpot = false; _steerTo = Vector3.zero;
            if (c is RowBoat) { if (to.Length == 0 && _steerDir != 0) _steerTo = c.transform.forward; else if (to.StartsWith("north")) _steerTo = Vector3.back; else if (to.StartsWith("south")) _steerTo = Vector3.forward; else if (to.StartsWith("east")) _steerTo = Vector3.left; else if (to.StartsWith("west")) _steerTo = Vector3.right; else if (to.Length > 0) { var t = Find(to); if (t == null) return $"you don't know where {to} is"; _steerTo = t.point; _steerSpot = true; } }
            _steerUntil = Time.time + sec; var from = c.transform.position; await Wait(Mathf.Min(sec, 20), true); float went = Vector3.Distance(from, c.transform.position); string s = c.Whereabouts(); return _steerDir == 0 ? $"you stopped the {c.label}" : $"you {(c is RowBoat ? "rowed" : "drove")} {went:0} metres" + (c is Round && s != null ? "; " + s : went < 2 ? "; something is in the way" : "");
        }
        void SteerTick(Craft c)
        {
            if (Time.time > _steerUntil) { _me.aiHelm = Vector3.zero; return; }
            if (c is Round) _me.aiHelm = c.transform.forward * _steerDir; else { var d = _steerSpot ? Flat(_steerTo - c.transform.position) : _steerTo; if (_steerSpot && d.magnitude < 3) _steerUntil = 0; _me.aiHelm = _steerDir > 0 ? d.normalized : Vector3.zero; }
        }

        // ------------------------------------------------------------------ the sea

        static bool Deep(Vector2 p, float by = 1.75f) => Isle != null && Isle.At(p) < TownPlan.Sea - by;
        static Vector2? Look(Vector2 from, float far, System.Func<Vector2, bool> good) { for (float r = 1; r <= far; r += r < 20 ? 1 : 4) for (int k = 0; k < 24; k++) { var p = from + new Vector2(Mathf.Cos(k * Mathf.PI / 12), Mathf.Sin(k * Mathf.PI / 12)) * r; if (good(p)) return p; } return null; }
        bool AtSea => InWater && PoolOf(_me.transform.position) == null;
        bool SeaNear(float far) => Isle != null && InTown(_me.transform.position) && Look(PlanDoc.Plan(_me.transform.position), far, p => Deep(p)) != null;

        async Task<string> SeaSwim(string how)
        {
            var me = PlanDoc.Plan(_me.transform.position); var to = Look(me, 130, p => Deep(p)); if (to == null) return "there is no deep water near you (walk_to the beach, the sea front or a canal first)"; if (_me.OnRide) StopRiding(); if (_me.Seated) _me.StandUp();
            _inPool = null; _strokes = new Queue<Stroke>(); _strokeFor = 0; void Via(Vector2 a, Vector2 b) { int n = Mathf.Max(1, Mathf.CeilToInt((b - a).magnitude / 12)); for (int i = 1; i <= n; i++) { var p = Vector2.Lerp(a, b, i / (float)n); _strokes.Enqueue(new Stroke { to = PlanDoc.World(p.x, p.y, TownPlan.Sea) }); } }
            Via(me, to.Value); var at = to.Value; int more = how.Contains("length") || how.Contains("far") ? 4 : 2; for (int i = 0; i < more; i++) { for (int k = 0; k < 20; k++) { var p = at + Random.insideUnitCircle * 18; if (!Deep(p) || TownPlan.Shore(p) < -90) continue; Via(at, p); at = p; break; } } if (how.Contains("dive")) _strokes.Enqueue(new Stroke { to = PlanDoc.World(at.x + 4, at.y, TownPlan.Sea), dive = true });
            float began = Time.time; while (_strokes != null && Time.time - began < 100f) await Task.Yield(); _bored = Mathf.Max(0f, _bored - 0.4f); return InWater ? "you are swimming in " + (Quarter(PlanDoc.Plan(_me.transform.position)) == "on the lagoon" ? "the lagoon" : TownPlan.Shore(PlanDoc.Plan(_me.transform.position)) > 20 ? "a canal" : "the sea") + ". Swim again, or get_out_of_water" : "you didn't manage to get into the water";
        }
        async Task<bool> OutOfSea()
        {
            if (Isle == null) return !_me.Swimming;
            for (int tries = 0; tries < 4; tries++)
            {
                var me = PlanDoc.Plan(_me.transform.position); int skip = tries * 5; var to = Look(me, 400, p => Isle.Walkable(p) && Isle.At(p) > TownPlan.Sea + 0.1f && skip-- <= 0); if (to == null) return false; var over = to.Value + (to.Value - me).normalized * 1.2f; _inPool = null; _strokes = new Queue<Stroke>(); _strokeFor = 0; int n = Mathf.Max(1, Mathf.CeilToInt((over - me).magnitude / 12)); for (int i = 1; i <= n; i++) { var p = Vector2.Lerp(me, over, i / (float)n); _strokes.Enqueue(new Stroke { to = PlanDoc.World(p.x, p.y, 0), climb = true }); }
                float began = Time.time, far = 14 * n + 4; while (Time.time - began < far) { if (!_me.Swimming && !_me.ClimbingOut && !InWater) { _strokes = null; _me.aiMove = Vector3.zero; _me.aiRise = 0; return true; } if (_strokes == null) break; await Task.Yield(); }
            }
            _strokes = null; return false;
        }

        // ------------------------------------------------------------------ for checking (-tg-ai-townprobe)

        static bool _probing;
        IEnumerator TownProbe()
        {
            if (_probing) yield break; _probing = true; HouseLayout.SaveEnabled = false; NetGame.AutoWalkPaused = true; _me.GetComponent<CharacterController>().enabled = true;
            int bad = 0; void Say(bool ok, string s) { if (!ok) bad++; Debug.Log("[TownAi] " + (ok ? "ok: " : "WRONG: ") + s); }
            float t0 = Time.time; while ((!Town.Town.Ready || !_navBuilt || _navStale) && Time.time - t0 < 90) yield return null; yield return new WaitForSeconds(5); Application.targetFrameRate = 120; Time.timeScale = 3; Time.maximumDeltaTime = 0.05f; _named.Clear();
            IEnumerator Try(string name, JObject a, float limit, System.Action<string> done) { var job = Do(name, a); float b = Time.time; while (!job.IsCompleted && Time.time - b < limit) yield return null; string r = job.IsCompleted ? job.IsFaulted ? "FAULT " + job.Exception.InnerException : job.Result : "(still busy)"; b = Time.time; while (_corners != null && Time.time - b < limit) yield return null; done(r); }
            float hb = Time.time; while ((_hopFinding != null || _hopLinks.Count == 0) && Time.time - hb < 120) yield return null;
            string said = ""; void Keep(string s) => said = s; var sw = new System.Diagnostics.Stopwatch();
            // only the canal bridge (a quick look): over its steps, and once more straight after a jump
            if (System.Environment.GetCommandLineArgs().Contains("-tg-ai-bridge"))
            {
                for (int go = 0; go < 4; go++)
                {
                    Time.timeScale = go % 2 == 0 ? 1 : 3; _me.Warp(PlanDoc.World(-312, 738, 0.1f)); yield return new WaitForSeconds(1); if (go > 1) { _me.JumpNow(); yield return new WaitForSeconds(1.5f); }
                    var cc = _me.GetComponent<CharacterController>(); string was = $"steps up to {cc.stepOffset:0.00} m, {(cc.isGrounded ? "on the ground" : "in the air")}"; yield return Try("walk_to", new JObject { ["target"] = "Lily Quay" }, 40, Keep); var e = PlanDoc.Plan(_me.transform.position);
                    Say(e.y > 755, $"over the bridge (time x{Time.timeScale:0}{(go > 1 ? ", after a jump" : "")}): at {e} {_me.transform.position.y:0.00}, {was}"); if (_walk != null) { var w = _walk; _walk = null; _corners = null; _me.aiMove = Vector3.zero; w.TrySetResult("the test goes on"); } yield return new WaitForSeconds(0.5f);
                }
                Time.timeScale = 1; Debug.Log("[TownAi] done: " + (bad == 0 ? "everything as it should be" : bad + " wrong")); yield break;
            }
            // only the flying bicycle: there and back through the air
            if (System.Environment.GetCommandLineArgs().Contains("-tg-ai-swallow"))
            {
                Time.timeScale = 1; var big = StreetDoc.Home; _me.Warp(PlanDoc.World((big.x0 + big.x1) / 2, Mathf.Min(big.y0, big.y1) - 4f, 0.3f)); yield return new WaitForSeconds(2);
                var put = _me.transform.position + _me.transform.right * 2f; if (Physics.Raycast(put + Vector3.up * 3, Vector3.down, out var gh, 9f, ~0, QueryTriggerInteraction.Ignore)) put = gh.point;
                string key = HouseLayout.NewKey(); HouseLayout.Apply(new HouseLayout.State { key = key, id = "bike_swallow", present = true, pos = put, rot = Quaternion.identity }, true); yield return new WaitForSeconds(1);
                if (!System.Environment.GetCommandLineArgs().Contains("-tg-ai-wings")) foreach (var to in new[] { "the old bridge", "the front gate" })
                {
                    yield return Try("ride", new JObject { ["thing"] = "flying bicycle" }, 40, Keep); Debug.Log($"[TownAi] \"{said}\""); var ride = _me.Riding; if (ride == null) { Say(false, "not on it"); break; }
                    var t = Find(to); var from = _me.transform.position; float b = Time.time, high = 0, n = 0, air = 0; var job = Do("walk_to", new JObject { ["target"] = to });
                    while ((!job.IsCompleted || _corners != null) && Time.time - b < 220) { if (ride != null) { high = Mathf.Max(high, ride.Gap); n++; if (ride.InAir) air++; } yield return null; }
                    float far = Flat(_me.transform.position - t.point).magnitude; Say(far < 4f && high > 12f && !_me.Flying, $"to {to}, {Flat(t.point - from).magnitude:0} m off, in {Time.time - b:0} s: \"{(job.IsCompleted ? job.Result : "(still going)")}\", ended {far:0.0} m from it, up to {high:0} m high, {100 * air / Mathf.Max(1, n):0}% of the way in the air");
                    yield return Try("get_off", new JObject(), 80, Keep); Say(_me.Riding == null && ride.Gap < 0.3f, $"\"{said}\", it stands {ride.Gap:0.00} m over the ground");
                }
                {      // and on wings
                    var at = _me.transform.position + _me.transform.forward * 3f; if (Physics.Raycast(at + Vector3.up * 3, Vector3.down, out var wh, 9f, ~0, QueryTriggerInteraction.Ignore)) at = wh.point;
                    string wk = HouseLayout.NewKey(); HouseLayout.Apply(new HouseLayout.State { key = wk, id = "wings_dark", present = true, pos = at, rot = Quaternion.identity }, true); yield return new WaitForSeconds(9);
                    yield return Try("wear_wings", new JObject { ["which"] = "dark angel wings" }, 40, Keep); Say(_me.Worn != null, $"\"{said}\"");
                    var t = Find("the old bridge"); var from = _me.transform.position; float b = Time.time, high = 0; var job = Do("walk_to", new JObject { ["target"] = "the old bridge" });
                    while (_me.Worn != null && (!job.IsCompleted || _corners != null) && Time.time - b < 220) { high = Mathf.Max(high, _me.FlyGap); yield return null; }
                    float far = Flat(_me.transform.position - t.point).magnitude; Say(far < 4f && high > 12f && !_me.Winging, $"on wings, {Flat(t.point - from).magnitude:0} m in {Time.time - b:0} s: \"{(job.IsCompleted ? job.Result : "(still going)")}\", ended {far:0.0} m from it, up to {high:0} m high");
                    yield return Try("wear_wings", new JObject { ["which"] = "off" }, 80, Keep); Say(_me.Worn == null, $"\"{said}\"");
                }
                Debug.Log("[TownAi] done: " + (bad == 0 ? "everything as it should be" : bad + " wrong")); yield break;
            }
            foreach (var (to, limit) in new[] { ("Lily Quay", 700f), ("the front gate", 700f) })
            {
                sw.Restart(); var t = Find(to); long ms = sw.ElapsedMilliseconds; var at = _me.transform.position; float b = Time.time; yield return Try("walk_to", new JObject { ["target"] = to }, limit, Keep); float far = t == null ? -1 : Flat(_me.transform.position - t.point).magnitude; Say(t != null && far < 3f, $"walked to {to}: \"{said}\", {_wayLong:0} m in {Time.time - b:0} s, ended {far:0.0} m from it, {StreetWhere(_me.transform.position)}, stuck {_stuckFor:0.0} ({ms} ms to find)");
                if (far > 3) { var e = _me.transform.position; Debug.Log($"[TownAi] she is at {PlanDoc.Plan(e)} {e.y:0.0}, from {PlanDoc.Plan(at)}"); }
            }
            { Time.timeScale = 1; _me.Warp(PlanDoc.World(19, 22, 0.1f)); yield return new WaitForSeconds(1); Debug.Log("[TownAi]" + HopWords() + " outside " + Ride.Outside(_me.transform.position));
              yield return Try("jump", new JObject { ["how"] = "over", ["thing"] = "railing" }, 25, Keep); Say(PlanDoc.Plan(_me.transform.position).y > 22.8f && said.Contains("on your feet"), $"\"{said}\", at {PlanDoc.Plan(_me.transform.position)}"); yield return new WaitForSeconds(1);
              _me.Warp(PlanDoc.World(20.2f, 22, 0.1f)); yield return new WaitForSeconds(1); yield return Try("jump", new JObject { ["how"] = "dive over", ["thing"] = "railing" }, 25, Keep); Say(PlanDoc.Plan(_me.transform.position).y > 22.8f, $"and again: \"{said}\", at {PlanDoc.Plan(_me.transform.position)}"); yield return new WaitForSeconds(4);
              yield return Try("jump", new JObject { ["how"] = "onto", ["thing"] = "bench" }, 60, Keep); Say(said.Contains("standing on it"), $"\"{said}\", at height {_me.transform.position.y:0.00}"); }
            Time.timeScale = 3; var stop = Find("Market Street"); _me.Warp(stop.point + Vector3.up * 0.3f); yield return new WaitForSeconds(1.5f); Say(StreetWhere(_me.transform.position).Contains("Market Street"), "knows where she is: " + StreetWhere(_me.transform.position)); Debug.Log("[TownAi] " + TownLine().Trim());
            yield return Try("get_aboard", new JObject { ["what"] = "tram" }, 320, Keep); Say(_me.Aboard is Round, $"waited for a tram and got in: \"{said}\""); yield return Try("get_out", new JObject { ["at"] = "Lagoon Side" }, 30, Keep); Debug.Log($"[TownAi] \"{said}\"; {(_me.Aboard != null ? AboardWords() : "not aboard")}"); t0 = Time.time; while (_me.Aboard != null && Time.time - t0 < 200) yield return null; Say(_me.Aboard == null && StreetWhere(_me.transform.position).Contains("Lagoon Side"), $"got off by herself: {StreetWhere(_me.transform.position)}");
            _me.Warp(PlanDoc.World(-296, 830, 0.1f) + Vector3.left * 0.6f); yield return new WaitForSeconds(1); yield return Try("swim", new JObject { ["how"] = "get in" }, 120, Keep); Say(_me.Swimming, $"into the canal: \"{said}\""); yield return Try("get_out_of_water", new JObject(), 120, Keep); Say(!_me.Swimming && _me.transform.position.y > -0.5f, $"and out: \"{said}\" at {_me.transform.position.y:0.0}");
            _me.Warp(Find("the sea front").point + Vector3.up * 0.3f); yield return new WaitForSeconds(1); yield return Try("swim", new JObject { ["how"] = "dive" }, 200, Keep); Say(_me.Swimming, $"into the sea: \"{said}\" {SwimLine().Trim()}"); yield return Try("get_out_of_water", new JObject(), 200, Keep); Say(!_me.Swimming && !InWater, $"and out onto the beach: \"{said}\" at {_me.transform.position.y:0.0}");
            var row = RowBoat.All[0]; _me.Warp(PlanDoc.World(PlanDoc.Plan(row.transform.position).x + 2.9f, PlanDoc.Plan(row.transform.position).y, 0.2f)); yield return new WaitForSeconds(1); yield return Try("get_aboard", new JObject { ["what"] = "rowing boat" }, 30, Keep); string in_ = said; yield return Try("steer", new JObject { ["do"] = "go", ["seconds"] = "15" }, 40, Keep); Say(_me.Aboard is RowBoat, $"\"{in_}\"; \"{said}\"");
            Time.timeScale = 1; Debug.Log(bad == 0 ? "[TownAi] done: everything as it should be" : $"[TownAi] done: {bad} wrong");
        }
    }
}
