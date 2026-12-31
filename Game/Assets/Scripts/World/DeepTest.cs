using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Fly;
using Together.Net;
using Together.Player;
using Together.Town;
using UnityEngine;

namespace Together.World
{
    /// <summary>-tg-deeptest: the underground line. Its trains' timetable (no two ever near each other, every platform served,
    /// the boards right); every station walked from the street down its stairs to the platform and up again; the lift ridden;
    /// a train met, walked into by its door, walked through from end to end, ridden through its bends, left at the next stop;
    /// tunnels closed all round and there in time; somebody on the rails stops a train and can climb out again.
    /// With pictures allowed ("seen") also: nothing to be seen through any wall, and what a picture costs.
    /// Silent; nothing of hers read or saved.</summary>
    public class DeepTest : MonoBehaviour
    {
        public static bool Asked() => Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-deeptest") >= 0;
        static bool Has(string a) => Array.IndexOf(Environment.GetCommandLineArgs(), a) >= 0;
        int _good, _bad; void Say(bool ok, string s) { if (ok) _good++; else _bad++; Debug.Log($"[DeepTest] {(ok ? "ok" : "WRONG")}: {s}"); }
        static void Log(string s) => Debug.Log("[DeepTest] " + s);
        FirstPersonController _me; float _lowest; string _stuck;

        void Update() { if (_me != null) _lowest = Mathf.Min(_lowest, _me.transform.position.y); }

        /// <summary>Walks to a spot; how long it took, or under 0 when it did not get there.</summary>
        IEnumerator Go(Vector3 to, float within, float near = 0.3f, float pace = 2.6f)
        {
            _stuck = null; float t = Time.time; while (Time.time - t < within)
            {
                var d = to - _me.transform.position; float up = d.y; d.y = 0; if (d.magnitude < near) { _me.aiMove = Vector3.zero; yield break; }
                _me.SetLook(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 0); _me.aiMove = new Vector3(0, 0, Mathf.Clamp(d.magnitude * 2.5f, 0.6f, pace)); yield return null;
            }
            _me.aiMove = Vector3.zero; _stuck = $"stuck at {_me.transform.position:0.00}, wanted {to:0.00}";
        }
        /// <summary>The way up a station's stairs, in its own frame (along, left, up), from its platform to the street.</summary>
        static List<Vector3> Stairs(Deep.Station s)
        {
            var l = new List<Vector3> { new Vector3(20, -1.3f, 0.95f), new Vector3(25.4f, -1.3f, 0.95f), new Vector3(33.9f, -1.3f, 5.2f), new Vector3(34.8f, -5.4f, 5.2f), new Vector3(41.9f, -5.4f, 5.2f), new Vector3(41.9f, -2.2f, 5.2f), new Vector3(33.4f, -2.2f, 8.6f) }; float d = Deep.Low;
            for (int k = 0; k < s.turns; k++, d += Deep.Turn) { l.Add(new Vector3(33.2f, -5.4f, d)); l.Add(new Vector3(41.9f, -5.4f, d + 3.4f)); l.Add(new Vector3(41.9f, -2.2f, d + 3.4f)); l.Add(new Vector3(33.4f, -2.2f, d + 6.8f)); }
            return l;
        }
        static void Clock(double at) => Craft.ClockHeard(at - 0.04);

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; Finds.TestFresh(); _me = Media.Radio.LocalPlayer(); while (_me == null) { yield return null; _me = Media.Radio.LocalPlayer(); } NetGame.AutoWalkPaused = true; _me.aiDriven = true;
            float t0 = Time.realtimeSinceStartup; while ((!Town.Town.Ready || !Ground.HasBig || DeepRoad.One == null) && Time.realtimeSinceStartup - t0 < 300) yield return null; yield return new WaitForSeconds(2); var road = DeepRoad.One;
            if (road == null) { Say(false, "the line is not there"); Log("done: WRONG"); yield break; }
            Say(road.houses.Count == 11 && road.trains.Count == Deep.Services.Sum(v => v.trains), $"{road.houses.Count} stations, {road.trains.Count} trains, " + string.Join("; ", road.routes.Select(r => $"{r.id}: {string.Join(", ", r.stops.Select(q => q.name))} ({r.length / 1000:0.0} km in {r.Period / 60:0.0} min)")));
            if (Has("-tg-cross") || !Has("-tg-seen") && !Has("-tg-pets") && !Has("-tg-ride")) yield return Cross(); if (Has("-tg-cross")) { Log($"done: {_good} right, {_bad} wrong"); yield break; }
            if (Has("-tg-pets")) { yield return PetsRide(); Log($"done: {_good} right, {_bad} wrong"); yield break; }
            if (!Has("-tg-seen")) { Timetable(road); yield return null; Off(road); yield return Way(road); } if (!Has("-tg-seen") && !Has("-tg-ride")) { yield return Halls(road); yield return LiftRide(road, "halfway"); yield return LiftRide(road, "kello"); }
            if (!Has("-tg-seen")) { yield return Journey(road); yield return OnTheRails(road); yield return Back(); }
            else { if (Has("-tg-door")) ShrineLife.TestOn = true; if (!Has("-tg-sheet")) yield return Holes(road); yield return Sheet(road); }
            Log($"done: {_good} right, {_bad} wrong");
        }

        // ------------------------------------------------------------------ the way to a waypoint, and a neighbor's ride

        readonly List<string> _guides = new List<string>(); bool _guiding;
        IEnumerator Way(DeepRoad road)
        {
            UI.Waypoints.Silent = true; var a = Deep.Of("halfway"); var b = Deep.Of("dornhal"); var from = a.Front + new Vector3(0, 0.3f, 0); Ground.FirmNow(from); _me.Warp(from); yield return new WaitForSeconds(1.5f); var land = Town.Town.One.Land; var to = b.Front; for (int k = 0; k < 24; k++) { var q = b.Front + Quaternion.Euler(0, k * 15, 0) * Vector3.forward * 60f; if (FarWays.Plain(land, PlanDoc.Plan(q))) { to = q; to.y = land.At(PlanDoc.Plan(q)); break; } }
            var w = UI.Waypoints.OnSpot(to, "a test", false); _guiding = true; float t = Time.time; while (Time.time - t < 60 && UI.Waypoints.Route == null) yield return null; var r = UI.Waypoints.Route; var legs = UI.Waypoints.Legs; float took = Time.time - t;
            float off = 1e9f, start = r == null ? 99 : (r[0] - new Vector2(from.x, from.z)).magnitude, end = r == null ? 99 : (r[r.Count - 1] - new Vector2(to.x, to.z)).magnitude, step = 0; if (r != null) { var track = Deep.Tracks[a.name.Length > 0 && legs.Count > 0 && legs[0].train != null ? legs[0].train.rides[0].line.legs[legs[0].train.rides[0].onStop] : Deep.TrackNames[0]]; var mid = track[track.Length / 2]; foreach (var q in r) off = Mathf.Min(off, (q - new Vector2(mid.x, mid.z)).magnitude); for (int i = 1; i < r.Count; i++) step = Mathf.Max(step, (r[i] - r[i - 1]).magnitude); }
            Say(r != null && legs.Count == 1 && legs[0].train != null && legs[0].train.On == a && legs[0].train.Off == b && start < 15 && end < 6 && off < 6, $"the way to a waypoint at Dornhal, {(to - from).magnitude:0} m off, goes by {(legs.Count == 0 ? "foot" : string.Join(", ", legs.Select(l => l.Words)))}: worked out in {took:0.0} s, {(r == null ? 0 : r.Count)} points, begins {start:0} m from me, ends {end:0} m from it, comes {off:0.0} m from the middle of the track, steps of {step:0} m at most");
            // (a short way is walked)
            UI.Waypoints.Remove(w, null); yield return null; var near = a.Front; for (int k = 0; k < 24; k++) { var q = a.Front + Quaternion.Euler(0, k * 15, 0) * Vector3.forward * 150f; if (FarWays.Plain(land, PlanDoc.Plan(q)) && land.Route(PlanDoc.Plan(a.Front), PlanDoc.Plan(q), null) != null) { near = q; near.y = land.At(PlanDoc.Plan(q)); break; } }
            w = UI.Waypoints.OnSpot(near, "near", false); t = Time.time; yield return null; while (Time.time - t < 30 && UI.Waypoints.Route == null) yield return null; Say(UI.Waypoints.Route != null && UI.Waypoints.Legs.Count == 0, $"a waypoint {(near - a.Front).magnitude:0} m off is walked to: {UI.Waypoints.Legs.Count} trains, {(UI.Waypoints.Route == null ? "no way" : UI.Waypoints.Route.Count + " points")}"); UI.Waypoints.Remove(w, null);
            _target = to; w = UI.Waypoints.OnSpot(to, "Dornhal", false); yield return new WaitForSeconds(3); _guides.Clear();
        }
        Vector3 _target;
        void LateUpdate()
        {
            if (!_guiding || _me == null) return; UI.Waypoints.Tick(_me.transform.position, false); var cam = Camera.main; string g = UI.Waypoints.Guide(_me, cam); int k = g.LastIndexOf(':'); if (k > 0 && g.StartsWith("Train")) g = g.Substring(0, k); if (g.Length > 0 && (_guides.Count == 0 || _guides[_guides.Count - 1] != g)) _guides.Add(g);
        }

        /// <summary>Pets: called down onto the platform by the stairs; called to a place far away, by train.</summary>
        IEnumerator PetsRide()
        {
            Newtonsoft.Json.Linq.JToken Order(string what, params int[] which) => Phone.PhoneBridge.TestDo("pets", new Newtonsoft.Json.Linq.JObject { ["order"] = what, ["which"] = new Newtonsoft.Json.Linq.JArray(which.Cast<object>().ToArray()) });
            var pets = Animals.Pets.One; if (pets == null) { Say(false, "no pets"); yield break; } Animals.Pets.Trace = true; if (Animals.Wildlife.One != null) { Animals.Wildlife.OnlyPut = true; Animals.Wildlife.One.Clear(); } var a = Deep.Of("halfway"); var land = Town.Town.One.Land;
            Vector3 Near(Deep.Station s, float far) { for (int k = 0; k < 24; k++) { var q = s.Front + Quaternion.Euler(0, k * 15, 0) * Vector3.forward * far; if (FarWays.Plain(land, PlanDoc.Plan(q)) && land.Route(PlanDoc.Plan(s.Front), PlanDoc.Plan(q), null) != null) { q.y = land.At(PlanDoc.Plan(q)); return q; } } return s.Front; }
            var up = Near(a, 25); Ground.FirmNow(up); _me.Warp(up + Vector3.up * 0.3f); yield return new WaitForSeconds(3); pets.Adopt(Animals.Species.Get("village_dog"), 31, up + Vector3.right, 0); pets.Adopt(Animals.Species.Get("crow"), 21, up + Vector3.up * 1.2f - Vector3.right, 0); yield return new WaitForSeconds(4); Order("wait", 0, 1); yield return new WaitForSeconds(1);
            bool With(int i, float within) { var p = Animals.Pets.Mine[i]; return (p.pos - _me.transform.position).magnitude < within; }
            // ---- down the stairs
            DeepRoad.Need(a.at, true); _me.Warp(a.W(-4, 0.4f, 1.3f)); yield return new WaitForSeconds(2); Order("come", 0, 1); float t = Time.time, dog = -1, crow = -1, low = 1e9f; while (Time.time - t < 150 && (dog < 0 || crow < 0)) { if (dog < 0 && With(0, 4)) dog = Time.time - t; if (crow < 0 && With(1, 4)) crow = Time.time - t; low = Mathf.Min(low, a.L(Animals.Pets.Mine[0].pos).z); yield return null; }
            Say(dog > 0 && crow > 0 && low > 0.8f, $"called down to the platform at Halfway: the dog is there in {dog:0} s, the crow in {crow:0} s; the dog {a.L(Animals.Pets.Mine[0].pos):0.0}, the crow {a.L(Animals.Pets.Mine[1].pos):0.0}, never lower than {low:0.0} ({Animals.Pets.TaskOf(Animals.Pets.Mine[0])}; {Animals.Pets.TaskOf(Animals.Pets.Mine[1])})");
            // ---- far away, by train
            Order("wait", 0); yield return new WaitForSeconds(1); var b = Deep.Of("dornhal"); var far = Near(b, 40); Ground.FirmNow(far); _me.Warp(far + Vector3.up * 0.3f); yield return new WaitForSeconds(3); var from = Animals.Pets.Mine[0].pos; Order("come", 0); t = Time.time; var said = new List<string>(); float jump = 0, skipped = 0, next = Time.time + 6;
            while (Time.time - t < 900 && !With(0, 5))
            {
                string s = Animals.Pets.ShortOf(Animals.Pets.Mine[0]) ?? ""; if (said.Count == 0 || said[said.Count - 1] != s) said.Add(s);
                if (Time.time > next) { next = Time.time + 3; if (s.StartsWith("Waiting for the train at ")) { var st = Deep.Named(s.Substring(25)); var n = st == null ? null : DeepRoad.Next(st, 20).Select(q => (float?)q.secs).FirstOrDefault(); if (n.HasValue && n.Value > 14) { Clock(Craft.Now + n.Value - 9); skipped += n.Value - 9; next = Time.time + 16; } } else if (s.StartsWith("In the train")) { Clock(Craft.Now + 7); skipped += 7; } } yield return null;
            }
            Say(With(0, 5) && said.Any(s => s.StartsWith("In the train")), $"called from Halfway to Dornhal, {(from - far).magnitude:0} m: there after {Time.time - t:0} s and {skipped:0} s skipped: {string.Join(" / ", said)}; the dog is {(Animals.Pets.Mine[0].pos - _me.transform.position).magnitude:0.0} m from me");
        }

        Build.Npc _who; float _went; readonly List<string> _trek = new List<string>(); Deep.Trip _their;
        void Off(DeepRoad road)
        {
            _who = Build.Npc.All.FirstOrDefault(n => n != null); _their = Deep.Between(Deep.Of("central"), Deep.Of("halfway")); if (_who == null || !_who.RideForTest(_their)) { Log("nobody of the street here to send for a ride"); _who = null; return; } _went = Time.time; StartCoroutine(Watch());
        }
        IEnumerator Watch() { float far = 0; Vector3 was = Vector3.zero; while (_who != null && _who.OnOuting) { string s = _who.RideStep; if (s == "Look") { if (_looked0 == Vector3.zero) _looked0 = _who.Position; _strayed = Mathf.Max(_strayed, (_who.Position - _looked0).magnitude); } if (_trek.Count == 0 || _trek[_trek.Count - 1] != s) _trek.Add(s); if (s != "Away" && s != "Leaving" && _who.Train == null && was != Vector3.zero && Time.deltaTime < 0.2f) far = Mathf.Max(far, (_who.Position - was).magnitude); was = _who.Train == null && s != "Away" && s != "Leaving" ? _who.Position : Vector3.zero; if (_who.Train != null && Craft.Find(_who.Train) is Round r) _off = Mathf.Max(_off, (r.ToWorld(r.ToLocal(_who.Position)) - _who.Position).magnitude, Mathf.Abs(r.ToLocal(_who.Position).y - r.floor) - 0.6f); yield return null; } _jump = far; _backAt = Time.time - _went; }
        float _jump, _off, _backAt = -1, _strayed; Vector3 _looked0;
        IEnumerator Back()
        {
            if (_who == null) yield break; float t = Time.time; while (_who.OnOuting && Time.time - t < 900) { yield return new WaitForSeconds(5); if (_trek.Count > 0 && _trek[_trek.Count - 1] == "Wait") { var s = Deep.StationAt(_who.Position + Vector3.up * 0.5f); if (s != null) { var n = DeepRoad.Next(s, 40).OrderBy(q => q.secs).FirstOrDefault(); if (n.train != null && n.secs > 25) Clock(Craft.Now + Mathf.Min(60, n.secs - 20)); } } }
            string said = string.Join(" ", _trek); Say(!_who.OnOuting && said.Contains("Away Walk Wait In Ride Out Walk Look Away Walk Wait In Ride Out Walk") && _jump < 0.8f && _off < 0.2f && _strayed > 6, $"{_who.Name} takes a ride by {_their.Words} and comes home after {_backAt:0} s: {said}; up there they went up to {_strayed:0} m about; {_jump:0.00} m in one step at most, {_off:0.00} m off their place in the train");
        }

        // ------------------------------------------------------------------ the timetable

        void Timetable(DeepRoad road)
        {
            float least = 1e9f; string who = ""; double T = road.routes.Max(r => r.Period); var at = new List<(Vector3 a, Vector3 b, Vector3 c, string n)>(); double now = Craft.Now; float fast = 0;
            for (double t = 0; t < T; t += 1)
            {
                at.Clear(); foreach (var r in road.trains) { float s = r.route.S(now + t + r.Clock - Craft.Now, out _, out _, out _); at.Add((r.route.At(s + 19), r.route.At(s), r.route.At(s - 19), r.key)); }
                for (int i = 0; i < at.Count; i++) for (int j = i + 1; j < at.Count; j++)
                {
                    if ((at[i].b - at[j].b).sqrMagnitude > 3600) continue; float d = 1e9f; foreach (var p in new[] { at[i].a, at[i].b, at[i].c }) foreach (var q in new[] { at[j].a, at[j].b, at[j].c }) d = Mathf.Min(d, (p - q).magnitude); if (d < least) { least = d; who = $"{at[i].n} and {at[j].n} after {t:0} s, at {at[i].b:0}"; }
                }
            }
            Say(least > 3.3f, $"in a whole round no two trains come nearer than {least:0.0} m ({who})");
            // every bit of every round: no jump, no kink
            foreach (var r in road.routes) { float jump = 0, kink = 0, steep = 0; Vector3 was = r.At(0), wf = (r.At(0.5f) - r.At(-0.5f)).normalized; for (float s = 1; s < r.length; s += 1) { var p = r.At(s); var f = (r.At(s + 0.5f) - r.At(s - 0.5f)).normalized; jump = Mathf.Max(jump, (p - was).magnitude); kink = Mathf.Max(kink, Vector3.Angle(f, wf)); steep = Mathf.Max(steep, Mathf.Abs(f.y)); was = p; wf = f; fast = Mathf.Max(fast, 0); } Say(jump < 1.05f && kink < 2.2f && steep < 0.086f, $"{r.id}: its way is whole: steps of 1 m are {jump:0.00} m at most, turn {kink:0.00} degrees at most, {steep * 100:0.0}% at its steepest"); }
            // every platform: how often, and what its board says comes true
            foreach (var h in road.houses)
            {
                var next = DeepRoad.Next(h.s, 40); foreach (bool left in new[] { true, false }) { var l = next.Where(n => n.left == left).Select(n => n.secs).ToList(); float gap = 0; for (int i = 1; i < l.Count; i++) gap = Mathf.Max(gap, l[i] - l[i - 1]); if (l.Count < 2 || l[0] > Deep.Every * 1.3f || gap > Deep.Every * 1.3f) Say(false, $"{h.s.name}, {(left ? "left" : "right")}: {l.Count} trains in the next 25 minutes, the first in {(l.Count > 0 ? l[0] : -1):0} s, {gap:0} s between them at most"); }
            }
            Log("the board at Halfway: " + string.Join("; ", DeepRoad.Next(Deep.Of("halfway"), 6).Select(n => $"{(n.left ? "left" : "right")} {n.toward} {DeepRoad.When(n.secs)}")));
        }

        // ------------------------------------------------------------------ the stations

        IEnumerator Halls(DeepRoad road)
        {
            foreach (var h in road.houses)
            {
                var s = h.s; var front = s.Front; Ground.FirmNow(front); DeepRoad.Need(front, true); _me.Warp(front + Vector3.up * 0.4f); yield return new WaitForSeconds(1.2f); float off = _me.transform.position.y - s.ground;
                int names = h.root.GetComponentsInChildren<TextMesh>(true).Count(t => t.text == s.name); string marks = $"{h.lamps.Count} lamps, {h.boards.Count} boards, {h.hands.Count} clocks, its name {names} times, gates {h.doors[0].folds.Count} below and {h.doors[1].folds.Count} above";
                // (each clock: something behind it to hang on, nothing before it)
                int askew = 0; string which = ""; foreach (var (a, _) in h.hands) { if (a == null) continue; var faces = -a.parent.forward; var at = a.position; bool back = Physics.Raycast(at + faces * 0.25f, -faces, 0.36f, ~0, QueryTriggerInteraction.Ignore), clear = !Physics.Raycast(at + faces * 0.03f, faces, 0.35f, ~0, QueryTriggerInteraction.Ignore); if (!back || !clear) { askew++; if (which.Length < 200) which += $" {a.parent.parent.name} at {s.L(at):0.0} {(back ? "" : "hangs on nothing")}{(clear ? "" : " looks at a wall")};"; } }
                if (askew > 0) Say(false, $"{s.name}: {askew} of {h.hands.Count} clocks:{which}");
                var way = Stairs(s); way.Reverse(); Time.timeScale = 3; _lowest = 1e9f; string bad = Mathf.Abs(off) > 0.25f ? $"stands {off:0.00} m off the ground outside" : null; float t0 = Time.time, worst = 0;
                yield return Go(s.W(33.6f, -2.2f, s.Depth), 8); for (int i = 0; i < way.Count && bad == null; i++) { yield return Go(s.W(way[i].x, way[i].y, way[i].z), 12); if (_stuck != null) { bad = $"down, at {i} of {way.Count}: {_stuck} (its own {s.L(_me.transform.position):0.00}, wanted {way[i]:0.00})"; break; } worst = Mathf.Max(worst, Mathf.Abs(s.L(_me.transform.position).z - way[i].z)); }
                float down = Time.time - t0; bool under = Deep.StationAt(_me.transform.position + Vector3.up * 1.5f) == s; t0 = Time.time; way.Reverse();
                // (to the far end of the platform and back)
                if (bad == null) { yield return Go(s.W(16, -2.5f, 0.95f), 10); if (_stuck == null) yield return Go(s.W(-20, -2.5f, 0.95f), 30); if (_stuck == null) foreach (var q in Deep.Inside(s, s.W(-20, -2.5f, 0.95f), s.W(-20, 2.5f, 0.95f)).Skip(1)) { yield return Go(q, 30); if (_stuck != null) break; } if (_stuck == null) yield return Go(s.W(16, 2.5f, 0.95f), 30); if (_stuck != null) bad = "along the platform: " + _stuck + $" (its own {s.L(_me.transform.position):0.00})"; }
                // (nothing stands before a train's doors or where people wait for it)
                if (bad == null) foreach (float x in new[] { -17.5f, -10.5f, -3.5f, 3.5f, 10.5f, 17.5f }) foreach (float off2 in new[] { -1.15f, 0, 1.15f }) foreach (float y in new[] { -2.7f, -2.4f, 2.4f, 2.7f }) { var hit = Physics.OverlapCapsule(s.W(x + off2, y, 1.4f), s.W(x + off2, y, 2.4f), 0.3f, ~0, QueryTriggerInteraction.Ignore).FirstOrDefault(c => c.GetComponentInParent<FirstPersonController>() == null); if (hit != null && bad == null) bad = $"{hit.name} stands in the way at ({x + off2:0.0}, {y:0.0})"; }
                for (int i = 0; i < way.Count && bad == null; i++) { yield return Go(s.W(way[i].x, way[i].y, way[i].z), i == 0 ? 30 : 12); if (_stuck != null) { bad = $"up, at {i} of {way.Count}: {_stuck} (its own {s.L(_me.transform.position):0.00}, wanted {way[i]:0.00})"; break; } worst = Mathf.Max(worst, Mathf.Abs(s.L(_me.transform.position).z - way[i].z)); }
                if (bad == null) { yield return Go(front, 8); if (_stuck != null || Mathf.Abs(_me.transform.position.y - s.ground) > 0.3f) bad = $"out: {_stuck ?? "at the wrong height"}"; }
                Time.timeScale = 1; if (_lowest < s.at.y + 0.6f) bad = (bad ?? "") + $" fell to {_lowest - s.at.y:0.00} over the rails";
                Say(bad == null && under && worst < 0.4f && names >= 3 && h.boards.Count >= 2 && h.hands.Count >= 2 && h.lamps.Count > 6 && h.doors[0].folds.Count == 2 && h.doors[1].folds.Count == 2, $"{s.name}: {s.Depth:0.0} m deep, down in {down:0} s, off by {worst:0.00} m at most; {marks}{(bad != null ? "; " + bad : "")}");
            }
        }

        IEnumerator LiftRide(DeepRoad road, string id)
        {
            var h = road.houses.First(q => q.s.id == id); var s = h.s; var c = h.lift; if (c == null) { Say(false, s.name + " has no lift"); yield break; } var front = s.Front; Ground.FirmNow(front); DeepRoad.Need(front, true); _me.Warp(s.W(33.0f, 1.6f, s.Depth + 0.3f)); yield return new WaitForSeconds(1.5f);
            var calls = h.root.GetComponentsInChildren<LiftButton>(true).Where(b => b.action == LiftButton.Act.Call).ToList(); var go = h.root.GetComponentsInChildren<LiftButton>(true).Where(b => b.action == LiftButton.Act.Go).ToList(); var up = calls.FirstOrDefault(b => b.stop == 1); var low = go.FirstOrDefault(b => b.stop == 0); if (up == null || low == null) { Say(false, $"{s.name}: buttons missing: {calls.Count} to call, {go.Count} inside"); yield break; }
            float t = Time.time; up.Use(_me); while (!(c.At == 1 && c.Open) && Time.time - t < 60) yield return null; float came = Time.time - t; yield return new WaitForSeconds(1.5f); yield return Go(c.InsidePoint(1), 6, 0.25f, 1.4f); bool inside = c.InCar(_me.transform.position); low.Use(_me); t = Time.time; float worst = 0;
            while (!(c.At == 0 && c.Open) && Time.time - t < 90) { if (inside && c.transform.position.y < 1e9f) worst = Mathf.Max(worst, c.InCar(_me.transform.position) ? 0 : 1); yield return null; } float took = Time.time - t; yield return new WaitForSeconds(1.5f); float at = s.L(_me.transform.position).z; yield return Go(s.W(30f, 1.6f, 0.95f), 8); string stuck = _stuck; if (stuck == null) yield return Go(s.W(20f, 0.5f, 0.95f), 10);
            Say(inside && worst == 0 && Mathf.Abs(at - Deep.Platform) < 0.12f && stuck == null && _stuck == null, $"{s.name}: the lift came in {came:0.0} s, {(inside ? "I went in" : "I could not get in, at " + s.L(_me.transform.position))}, down {s.Depth - Deep.Platform:0.0} m in {took:0.0} s, standing at {at:0.00} (platform {Deep.Platform:0.00}){(stuck ?? _stuck ?? "")}");
        }

        // ------------------------------------------------------------------ the great station

        /// <summary>Valeyard Cross on foot from the street on one side to the ocean's side on the other: main hall, platform 1, the bridge over the underground,
        /// platform 2, the bridge over the coast tracks, platform 3, the second lobby. Then its trains: the underground's doors on both sides, The Swift at
        /// platform 2, The Valeyard at platform 3 on the ocean's side.</summary>
        /// <summary>Is the underground's track open all the way, from one tunnel mouth to the other: does anything drawn or solid lie over it or through where its train goes?</summary>
        IEnumerator Bare(Transform at)
        {
            const string Name = "Valeyard Cross"; yield return new WaitForSeconds(6); var tr = DeepRoad.One.trains.FirstOrDefault(q => q.route.stops.Any(p => p.name == Name)); if (tr == null) { Say(false, "no underground train comes to Valeyard Cross"); yield break; }
            float mid = tr.route.stops.First(q => q.name == Name).s; var got = new List<MeshCollider>(); int unread = 0; var b = new Bounds(tr.route.At(mid), new Vector3(3, 12, 3)); for (float s = -290; s <= 290; s += 5) b.Encapsulate(tr.route.At(mid + s));
            foreach (var mf in FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
            {
                var mr = mf.GetComponent<MeshRenderer>(); if (mr == null || !mr.enabled || mf.sharedMesh == null || !mr.bounds.Intersects(b) || mf.GetComponentInParent<Round>() != null) continue; if (!mf.sharedMesh.isReadable) { unread++; Log($"can't be read: {mf.name} {mf.sharedMesh.name}"); continue; }
                var g = new GameObject(mf.transform.parent != null ? mf.transform.parent.name + "/" + mf.name : mf.name); g.layer = 31; g.transform.SetPositionAndRotation(mf.transform.position, mf.transform.rotation); g.transform.localScale = mf.transform.lossyScale; var c = g.AddComponent<MeshCollider>(); c.sharedMesh = mf.sharedMesh; got.Add(c);
            }
            Physics.SyncTransforms(); int tried = 0; var bad = new Dictionary<string, (int n, float lo, float hi, float up)>();
            for (float s = -290; s <= 290; s += 0.5f)
            {
                var p = tr.route.At(mid + s); var d = tr.route.At(mid + s + 0.5f) - tr.route.At(mid + s - 0.5f); d.y = 0; var side = Vector3.Cross(Vector3.up, d.normalized); float z = at.InverseTransformPoint(p).z;
                foreach (float x in new[] { -1.1f, -0.35f, 0.35f, 1.1f })
                {
                    tried++; if (!Physics.Raycast(p + side * x + Vector3.up * 3f, Vector3.down, out var h, 2.7f, 1 << 31, QueryTriggerInteraction.Ignore)) continue;
                    string n = h.collider.name; float up = h.point.y - p.y; bad[n] = bad.TryGetValue(n, out var was) ? (was.n + 1, Mathf.Min(was.lo, z), Mathf.Max(was.hi, z), Mathf.Max(was.up, up)) : (1, z, z, up);
                }
            }
            foreach (var c in got) Destroy(c.gameObject); Say(got.Count > 20 && bad.Count == 0, $"the underground's track lies open from mouth to mouth: {tried} spots over it, {got.Count} drawn things looked at ({unread} can't be), in the way: {(bad.Count == 0 ? "nothing" : string.Join("; ", bad.Select(q => $"{q.Key} {q.Value.n} spots, z {q.Value.lo:0} to {q.Value.hi:0}, up to {q.Value.up:0.0} m over the rails")))}");
        }

        IEnumerator Cross()
        {
            RailStations.Always = true; var home = Rail.Great + new Vector3(0, 2, 0); Ground.FirmNow(home); _me.Warp(home + new Vector3(8, 1, 0)); float t = Time.realtimeSinceStartup; while (RailStations.GreatNow == null && Time.realtimeSinceStartup - t < 120) yield return null; var at = RailStations.GreatNow; if (at == null) { Say(false, "Valeyard Cross does not stand"); yield break; }
            yield return new WaitForSeconds(1); Vector3 W(float x, float z, float up) => at.TransformPoint(new Vector3(x, up, z)); Vector3 L() => at.InverseTransformPoint(_me.transform.position); Say(at.right.x > 0.99f, $"the main hall looks inland: its side is {at.right:0.00}");
            yield return Bare(at);
            if (Has("-tg-crossbare")) yield break;
            if (Has("-tg-crosspic"))
            {
                // (one sheet of six pictures: the name over both street doors, the board in the hall, a ramp's mouth from outside and from inside, and on down the tunnel)
                yield return new WaitForSeconds(12); var main = Camera.main; var cam = new GameObject("test camera").AddComponent<Camera>(); cam.CopyFrom(main); cam.enabled = false; cam.fieldOfView = 62; const int w = 800, h = 450; var rt = new RenderTexture(w, h, 24); cam.targetTexture = rt; var sheet = new Texture2D(w * 2, h * 3, TextureFormat.RGB24, false); int n = 0;
                foreach (var (me, from, look) in new[] { (W(8, 0, 1.3f), W(76, 0, 3), W(50, 0, 13)), (W(8, 0, 1.3f), W(-33, 0, 2), W(-22, 0, 9)), (W(36, 0, 1.3f), W(46, 0, 5), W(31, 0, 8)), (W(13.6f, 215, -3.4f), W(13.6f, 255, -2.5f), W(13.6f, 300, -5)), (W(13.6f, 335, -8.2f), W(13.6f, 335, -6.4f), W(13.6f, 290, -4.6f)), (W(13.6f, 335, -8.2f), W(13.6f, 325, -6f), W(13.6f, 370, -8f)) })
                { _me.Warp(me); yield return new WaitForSeconds(3); cam.transform.position = from; cam.transform.LookAt(look); for (int k = 0; k < 3; k++) { cam.Render(); yield return null; } RenderTexture.active = rt; sheet.ReadPixels(new Rect(0, 0, w, h), n % 2 * w, (2 - n / 2) * h); n++; }
                sheet.Apply(); var file = System.IO.Path.Combine(Application.temporaryCachePath, "cross.png"); System.IO.File.WriteAllBytes(file, sheet.EncodeToPNG()); Log("pictures: " + file); yield break;
            }
            var way = new (string name, float x, float z, float up)[] { ("the street door", 47, 0, 1.25f), ("the hall", 36, 0, 1.25f), ("the door to platform 1", 29, 0, 1.25f), ("platform 1", 17.2f, 0, 1.25f), ("along platform 1", 17.2f, 44, 1.25f), ("the foot of the first bridge", 19.37f, 44, 1.25f), ("up the first bridge", 19.37f, 30, 6), ("over the underground", 7.83f, 30, 6), ("down on platform 2", 7.83f, 44, 1.25f), ("the foot of the second bridge", 7.3f, 47, 1.25f), ("up the second bridge", 7.3f, 60, 6), ("over the coast tracks", -7.3f, 60, 6), ("down on platform 3", -7.3f, 46.5f, 1.25f), ("along platform 3", -5.6f, 44, 1.25f), ("before the second lobby", -5.6f, 0, 1.25f), ("the second lobby", -16.7f, 0, 1.25f), ("its street door", -22, 0, 1.25f), ("the ocean's side", -29, 0, -0.3f) };
            var start = W(60, 0, 0); Ground.FirmNow(start); _me.Warp(start + Vector3.up * 0.6f); yield return new WaitForSeconds(1.5f); string bad = null; float t0 = Time.time, worst = 0; Log($"at the main hall's street front I stand at {L():0.0}");
            foreach (var (name, x, z, up) in way) { yield return Go(W(x, z, up), 25, 0.35f, 3f); var l = L(); float off = up == 6 ? (l.y > 5.5f && l.y < 8 ? 0 : 9) : Mathf.Abs(l.y - up); worst = Mathf.Max(worst, off); if (_stuck != null || off > 0.35f) { bad = $"at {name}: I am at {l:0.00}, wanted ({x}, {up}, {z}) {_stuck}"; break; } }
            Say(bad == null, $"Valeyard Cross on foot, street, hall, platform 1, bridge, platform 2, bridge, platform 3, second lobby, out: {Time.time - t0:0} s, {worst:0.00} m off a floor at most{(bad != null ? "; " + bad : "")}");
            // (the way back up from the ground on the ocean's side)
            if (bad == null) { yield return Go(W(-16.7f, 0, 1.25f), 15); Say(_stuck == null && Mathf.Abs(L().y - 1.25f) < 0.2f, $"and in again from the ocean's side: {_stuck ?? "yes"}"); }
            // ---- the underground: in from platform 1, out on platform 2
            const string Name = "Valeyard Cross"; var deep = DeepRoad.One.trains.Where(r => r.route.stops.Any(q => q.name == Name)).Select(r => (r, stop: r.route.stops.FindIndex(q => q.name == Name))).OrderBy(q => q.r.Until(q.stop)).Where(q => q.r.Until(q.stop) > 10).ToList();
            if (deep.Count == 0) Say(false, "no underground train comes to Valeyard Cross");
            else
            {
                var (r, stop) = deep[0]; _me.Warp(W(16.6f, -3, 1.4f)); yield return new WaitForSeconds(1); float before = r.Until(stop); Clock(Craft.Now + before - 8); t = Time.time; while (r.AtStop != stop && Time.time - t < 25) yield return null; while (r.Doors < 0.95f && Time.time - t < 40) yield return null;
                var mine = r.ToLocal(_me.transform.position); var door = r.DoorOut(mine); var l = at.InverseTransformPoint(door); Say(r.AtStop == stop && r.Doors > 0.9f && l.x > 15.2f && Mathf.Abs(l.x - 15.8f) < 0.6f, $"the underground stops here {Time.time - t:0} s after I was told, a door before me on platform 1 at {l:0.0}, its middle at {at.InverseTransformPoint(r.transform.position):0.0}");
                yield return Go(door, 8, 0.3f, 3f); float dz = r.ToLocal(door).z; yield return Go(r.ToWorld(new Vector3(0, Deep.Platform, dz)), 4, 0.35f, 1.8f); bool aboard = _me.Aboard == r; float sd = -Mathf.Sign(mine.x);
                float t1 = Time.time; while (Time.time - t1 < 6 && _me.Aboard == r) { var p = new Vector3(2.6f * sd, 0, dz); var d = p - new Vector3(_me.AboardAt.x, 0, _me.AboardAt.z); _me.SetLook(r.TurnAt(_me.AboardAt) + Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 0); _me.aiMove = new Vector3(0, 0, 1.8f); yield return null; }
                yield return new WaitForSeconds(0.4f); _me.aiMove = Vector3.zero; yield return new WaitForSeconds(0.6f); var o = L(); Say(aboard && _me.Aboard == null && o.x > 9 && o.x < 12.05f && Mathf.Abs(o.y - 1.25f) < 0.15f, $"in from platform 1 ({(aboard ? "yes" : "no")}) and out by the other side onto platform 2: I stand at {o:0.00}"); if (_me.Aboard != null) _me.Disembark(out _);
            }
            // ---- the two coast trains
            foreach (var (id, x, side) in new[] { ("swift", 2.1f, 1), ("steam", -2.1f, -1) })
            {
                var r = RailTrack.One.trains.FirstOrDefault(q => q.route.id.EndsWith(id)); if (r == null) { Say(false, "no " + id); continue; } int stop = r.route.stops.FindIndex(q => q.name == Name); _me.Warp(W(side * 5.2f, -10, 1.4f)); yield return new WaitForSeconds(1); Clock(Craft.Now + r.Until(stop) - 8); t = Time.time; while (r.AtStop != stop && Time.time - t < 30) yield return null; while (r.Doors < 0.95f && Time.time - t < 45) yield return null;
                var mid = at.InverseTransformPoint(r.transform.position); var door = r.DoorOutRail(r.ToLocal(_me.transform.position)); var l = at.InverseTransformPoint(door); Say(r.AtStop == stop && Mathf.Abs(mid.x - x) < 0.1f && l.x * side > 3.65f && Mathf.Abs(l.y - 1.25f) < 0.15f, $"{r.route.name} stops on its track at {mid:0.0} with a door at {l:0.0} on platform {(side > 0 ? 2 : 3)}");
                yield return Go(door, 12, 0.3f, 3f); var into = r.ToLocal(door); into.x = -0.6f; yield return Go(r.ToWorld(into), 4, 0.3f, 1.6f); Say(_me.Aboard == r, $"I walk in: {(_me.Aboard == r ? "yes" : $"no, I am at {L():0.00}, doors {r.Doors:0.0}, {_stuck}")}"); if (_me.Aboard != null) { t = Time.time; while (r.AtStop == stop && Time.time - t < 70) yield return null; yield return new WaitForSeconds(6); var now = at.InverseTransformPoint(r.transform.position); Say(_me.Aboard == r && (_me.transform.position - r.transform.position).magnitude < 80, $"and it leaves with me, toward {(now.z > mid.z ? "the north" : "the south")}, the ocean on its {(side < 0 ? "left, and nothing between" : "right, beyond the other track")}"); _me.Disembark(out _); }
            }
            _me.Warp(Deep.Of("canalside").Front + Vector3.up * 0.4f); yield return new WaitForSeconds(1);
        }

        // ------------------------------------------------------------------ a journey

        // somebody else in the room (test_deep_ai.sh follow): the next train is taken only once they are here on the platform with me
        RemotePlayer _pal; bool Beside(Deep.Station s) => _pal != null && _pal.aboard == null && Deep.StationAt(_pal.transform.position + Vector3.up) == s && (_pal.transform.position - _me.transform.position).magnitude < 16f;
        IEnumerator Company(Deep.Station s, float most)
        {
            if (!Has("-tg-company")) yield break; float t = Time.time; while (Time.time - t < most) { _pal = NetGame.Instance != null ? NetGame.Instance.Others.FirstOrDefault(o => o != null) : null; if (Beside(s)) break; DeepRoad.Need(_me.transform.position); yield return null; }
            Say(Beside(s), $"{s.name}: {(_pal != null ? _pal.playerName : "nobody")} {(Beside(s) ? $"has come to me in {Time.time - t:0} s" : $"has not come to me within {most:0} s{(_pal != null ? $": {(_pal.aboard ?? "on foot")}, {(_pal.transform.position - _me.transform.position).magnitude:0} m away" : "")}")}"); yield return new WaitForSeconds(3f);
        }

        IEnumerator Journey(DeepRoad road)
        {
            DeepTubes.AllSolid = true;
            foreach (var (from, way) in new[] { ("halfway", 0), ("central", 1), ("stillmere", 0) })
            {
                var s = Deep.Of(from); DeepRoad.Need(s.at, true); _me.Warp(s.W(0, 2.5f, 1.3f)); yield return new WaitForSeconds(1f); yield return Company(s, from == "halfway" ? 300 : 1000); var next = DeepRoad.Next(s, 40).Where(n => n.left == (way == 0) && n.secs > 9 && (from != "halfway" || n.train.route.id == "deep-outer")).ToList(); if (next.Count == 0) { Say(false, s.name + ": no train on that side"); continue; } var n0 = next[0]; var r = n0.train; int stop = n0.stop;
                Clock(Craft.Now + r.Until(stop) - 7); yield return new WaitForSeconds(0.5f); float t = Time.time; bool early = r.AtStop == stop; float said = r.Until(stop); while (r.AtStop != stop && Time.time - t < 20) yield return null; float came = Time.time - t; bool shut = r.Doors < 0.1f; Vector3 door = r.DoorOut(new Vector3(0, Deep.Platform, 3));
                var l = s.L(door); float gap = Mathf.Abs(l.z - Deep.Platform); Say(!early && Mathf.Abs(came - said) < 0.6f && r.Velocity.magnitude < 1.5f && gap < 0.12f && Mathf.Abs(l.y) < Deep.Edge, $"{s.name}: the train the board said in {said:0.0} s came in {came:0.0} s and stands with its doors at the platform (its floor {gap:0.00} m off the platform's, door at {l:0.0})");
                // (nobody walks through a shut door)
                yield return Go(door, 6, 0.35f, 3f); while (r.Doors < 0.95f && Time.time - t < 30) yield return null; var into = r.ToWorld(new Vector3(0, Deep.Platform, r.ToLocal(door).z)); yield return Go(into, 2.5f, 0.35f, 1.8f); bool aboard = _me.Aboard == r; Say(aboard, $"{s.name}: I walk in by the door{(aboard ? "" : $": no, I am at {r.ToLocal(_me.transform.position):0.00} of it, doors {r.Doors:0.0}")}"); if (!aboard) { if (_me.Aboard != null) _me.Disembark(out _); continue; }
                // through the train to its last car and back to its first, while it goes
                while (r.AtStop == stop && Time.time - t < 60) yield return null; bool closed = r.Doors < 0.05f; yield return new WaitForSeconds(1); bool stayed = _me.Aboard == r; float lo = 1e9f, hi = -1e9f, jerk = 0, off = 0; Vector3 was = _me.AboardAt; string at = "";
                foreach (float goal in new[] { -17f, 17f })
                {
                    float t1 = Time.time; while (Time.time - t1 < 30 && _me.Aboard == r && Mathf.Abs(_me.AboardAt.z - goal) > 0.4f) { var d = new Vector3(0, 0, goal) - new Vector3(_me.AboardAt.x, 0, _me.AboardAt.z); _me.SetLook(r.TurnAt(_me.AboardAt) + Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 0); _me.aiMove = new Vector3(0, 0, 2.2f); yield return null; lo = Mathf.Min(lo, _me.AboardAt.z); hi = Mathf.Max(hi, _me.AboardAt.z); jerk = Mathf.Max(jerk, (_me.AboardAt - was).magnitude / Mathf.Max(0.001f, Time.deltaTime)); was = _me.AboardAt; off = Mathf.Max(off, (_me.transform.position - r.ToWorld(_me.AboardAt)).magnitude); }
                    _me.aiMove = Vector3.zero; if (_me.Aboard != r) at = "no longer aboard"; else if (Mathf.Abs(_me.AboardAt.z - goal) > 0.5f) at += $" stuck at {_me.AboardAt:0.0} on the way to {goal}";
                }
                Say(stayed && closed && _me.Aboard == r && lo < -16 && hi > 16 && at == "", $"it left with its doors shut ({closed}); I walk through all its cars, from {lo:0.0} to {hi:0.0}{at}; off my place {off:0.00} m at most, {jerk:0.0} m/s at most");
                // the way: under the ground all the time, closed in all round, near and ahead
                yield return Ahead(r, stop, from); if (_pal != null) Say(_pal.aboard == r.key, $"{_pal.playerName} rides with me: {(_pal.aboard == r.key ? "in the same train" : "no, " + (_pal.aboard ?? "on foot"))}");
                // out at the next stop
                int nx = (stop + 1) % r.route.stops.Count; var to = Deep.Stations.First(q => q.name == r.route.stops[nx].name); if (r.Until(nx) > 12) { Clock(Craft.Now + r.Until(nx) - 9); yield return new WaitForSeconds(1f); } t = Time.time; while (r.AtStop != nx && Time.time - t < 30) yield return null; while (r.Doors < 0.95f && Time.time - t < 40) yield return null;
                float z0 = _me.AboardAt.z; var o = r.ToLocal(r.DoorOut(_me.AboardAt)); foreach (var p in new[] { new Vector3(0, 0, o.z), new Vector3(-2.6f, 0, o.z) }) { float t1 = Time.time; while (Time.time - t1 < 6 && _me.Aboard == r) { var d = p - new Vector3(_me.AboardAt.x, 0, _me.AboardAt.z); d.y = 0; if (d.magnitude < 0.2f) break; _me.SetLook(r.TurnAt(_me.AboardAt) + Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 0); _me.aiMove = new Vector3(0, 0, 1.8f); yield return null; } }
                yield return new WaitForSeconds(0.6f); _me.aiMove = Vector3.zero; var stand = to.L(_me.transform.position); bool outside = _me.Aboard == null; yield return new WaitForSeconds(1f); while (r.AtStop == nx && Time.time - t < 60) yield return null; yield return new WaitForSeconds(3f); var after = to.L(_me.transform.position);
                if (_guiding && from == "halfway") { Say(_guides.Any(g => g.StartsWith("Train to Dornhal")) && _guides.Contains("Get off at Dornhal: 3 stops from here") && _guides.Contains("Get off at Dornhal: 2 stops from here"), "on the way I am told: " + string.Join(" / ", _guides)); _guiding = false; UI.Waypoints.Clear(false); }
                Say(outside && Mathf.Abs(stand.z - Deep.Platform) < 0.15f && (after - stand).magnitude < 0.6f && Deep.StationAt(_me.transform.position + Vector3.up) == to, $"{to.name}: out by the door onto the platform, at {stand:0.00}; when the train has gone I stand at {after:0.00}{(outside ? "" : $"; still aboard at {(_me.Aboard != null ? _me.AboardAt : Vector3.zero)}")}");
                if (_pal != null) { float t2 = Time.time; while (Time.time - t2 < 45 && !Beside(to)) yield return null; Say(Beside(to), $"{to.name}: {_pal.playerName} got out where I did{(Beside(to) ? "" : $": no, {(_pal.aboard ?? "on foot")} at {_pal.transform.position:0}")}"); }
                if (_me.Aboard != null) _me.Disembark(out _);
            }
            DeepTubes.AllSolid = false;
        }

        /// <summary>Riding: wherever the train is, there is a wall to every side of it, and ahead and behind as far as one sees.</summary>
        IEnumerator Ahead(Round r, int stop, string from)
        {
            int looks = 0, open = 0, notUnder = 0, frames = 0, light = 0; string where = ""; float leave = Time.time, bend = 0, lean = 0; DeepRoad.Longest = 0; float hitch = 0; int nx = (stop + 1) % r.route.stops.Count; float len = Mathf.Repeat(r.route.stops[nx].s - r.route.stops[stop].s, r.route.length);
            while (Time.time - leave < 200 && r.AtStop < 0 && r.Until(nx) > 5)
            {
                frames++; if (frames > 2) hitch = Mathf.Max(hitch, Time.unscaledDeltaTime * 1000f); if (!Down.EyeUnder) notUnder++; if (!Down.Shut) light++; bend = Mathf.Max(bend, Mathf.Abs(Mathf.DeltaAngle(r.TurnAt(new Vector3(0, 0, 14)), r.TurnAt(new Vector3(0, 0, -14)))));
                if (frames % 9 == 0)
                {
                    float ds = (frames / 9 % 12 - 4) * 24f; float s = r.Place + ds; var p = r.route.At(s); var f = r.route.At(s + 1) - p; f.y = 0; f.Normalize(); var right = new Vector3(f.z, 0, -f.x); var o = p + Vector3.up * 1.8f; if (!Deep.Under(o)) { yield return null; continue; }
                    bool hall = Deep.StationAt(o) != null; foreach (var (d, far) in new[] { (right, hall ? 22f : 5f), (-right, hall ? 22f : 5f), (Vector3.up, hall ? 14f : 5f), (Vector3.down, 3.5f), ((right + Vector3.up).normalized, hall ? 22f : 6f), ((Vector3.up - right).normalized, hall ? 22f : 6f) }) { looks++; if (!Physics.RaycastAll(o, d, far, ~0, QueryTriggerInteraction.Ignore).Any(q => q.collider.GetComponentInParent<Round>() == null && !(q.collider is CharacterController))) { open++; if (where.Length < 400) where += $" {ds:0} m on at {(hall ? "a hall" : "a tunnel")}, {o:0}, toward {d:0.0};"; } }
                }
                if (frames % 700 == 699 && r.Until(nx) > 45) { Clock(Craft.Now + 20); yield return new WaitForSeconds(2.5f); }      // (not all of it at its own pace)
                yield return null;
            }
            Say(looks > 60 && open == 0 && notUnder == 0, $"on the way ({len / 1000:0.0} km): under the ground in {frames - notUnder} of {frames} pictures, no light from above in {frames - light}; of {looks} looks at the walls {open} went into nothing{where}; its cars bend up to {bend:0.0} degrees against each other"); Say(DeepRoad.Longest < 12f, $"what is made ready ahead of a train holds nothing up: at most {DeepRoad.Longest:0.0} ms at a time ({DeepRoad.LongestWas}); the longest picture on the way took {hitch:0} ms");
        }

        IEnumerator OnTheRails(DeepRoad road)
        {
            var s = Deep.Of("halfway"); DeepRoad.Need(s.at, true); var p = s.W(-6, 6.9f, 0.1f); _me.Warp(p + Vector3.up * 0.2f); yield return new WaitForSeconds(1.5f); var l = s.L(_me.transform.position); var n = DeepRoad.Next(s, 40).First(q => q.left); var r = n.train; float side = s.L(r.route.At(r.route.stops[n.stop].s)).y; _me.Warp(s.W(-6, side, 0.3f)); yield return new WaitForSeconds(1f); l = s.L(_me.transform.position);
            Clock(Craft.Now + r.Until(n.stop) - 14); float t = Time.time, least = 1e9f; bool held = false; while (Time.time - t < 22) { held |= r.Blocked; var q = r.ToLocal(_me.transform.position); least = Mathf.Min(least, Mathf.Abs(q.z) - 21f); yield return null; }
            Say(held && least > 0.2f && l.z < 0.6f, $"standing on the rails (at {l:0.00}) stops the train: {held}, {least:0.0} m before me");
            // climbing out: the platform's edge is over a meter up
            yield return Go(s.W(-6, 1f, 0.95f), 2.5f); yield return new WaitForSeconds(1f); var e = s.L(_me.transform.position); Say(e.z > 0.8f && Mathf.Abs(e.y) < 3.6f, $"walking at the platform's edge I climb up onto it again, at {e:0.00}{(_stuck != null ? "; " + _stuck : "")}");
        }

        // ------------------------------------------------------------------ with pictures: can anything be seen through a wall

        /// <summary>One sheet of small pictures: each hall, the stairs, a hood, a train at the platform, inside it, a tunnel. Beside the log.</summary>
        IEnumerator Sheet(DeepRoad road)
        {
            var cam = Camera.main; _me.enabled = false; var cc = _me.GetComponent<CharacterController>(); if (cc != null) cc.enabled = false; cam.transform.SetParent(null, true); bool door = Has("-tg-door"); int w = door ? 640 : 480, h = door ? 420 : 300, across = door ? 3 : 4; var shots = new List<Color32[]>(); var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); var tx = new Texture2D(w, h, TextureFormat.RGB24, false); float fov = cam.fieldOfView;
            IEnumerator Shot(Vector3 at, Vector3 to, float wait, float wide = 70) { float t = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t < wait) { _me.transform.position = at - Vector3.up * 1.5f; cam.transform.SetPositionAndRotation(at, Quaternion.LookRotation(to - at)); yield return null; } cam.fieldOfView = wide; cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt; tx.ReadPixels(new Rect(0, 0, w, h), 0, 0); RenderTexture.active = null; cam.targetTexture = null; cam.fieldOfView = fov; shots.Add(tx.GetPixels32()); }
            void Lay() { int rows = (shots.Count + across - 1) / across; var all = new Texture2D(w * across, h * rows, TextureFormat.RGB24, false); for (int i = 0; i < shots.Count; i++) all.SetPixels32(i % across * w, (rows - 1 - i / across) * h, w, h, shots[i]); string file = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Application.consoleLogPath), "deep_sheet.png"); System.IO.File.WriteAllBytes(file, all.EncodeToPNG()); Log("the sheet: " + file); }
            if (door && DeepDoor.At is Deep.Station o)
            {
                // (the way to the Deep's Door, from the platform to the hall and back)
                var seat = Shrines.All.Find(q => q.under); Vector3 K(int i, float up) { var q = DeepDoor.Walk[i]; return o.W(q.x, q.y, q.z + up); } Vector3 S(float u, float v, float z) => SeatLand.Out(seat, u, v, z); DeepRoad.Need(o.at, true); Shrines.StandNow(seat.at);
                yield return Shot(o.W(-15.5f, 1.4f, 2.57f), o.W(-24, -0.4f, 2.65f), 4f, 62); yield return Shot(o.W(-22.2f, -0.9f, 2.57f), o.W(-25.4f, -0.6f, 2.2f), 1f, 66); yield return Shot(o.W(-27f, -0.6f, 2.57f), o.W(-34, 0, -2f), 1f, 66); yield return Shot(K(10, 1.65f), K(12, 1.6f), 1f, 66); yield return Shot(K(15, 1.65f), S(0, 0, 3), 1.5f, 60);
                yield return Shot(S(2.2f, -8.5f, 1.7f), S(-0.1f, 6, 4), 2f, 64); yield return Shot(S(2.4f, -0.6f, 1.7f), S(-0.3f, 6, 2.2f), 1f, 58); yield return Shot(S(3.5f, 3.5f, 1.7f), S(-0.6f, -9, 2.6f), 1f, 64); yield return Shot(S(0, -6, 1.7f), S(0, 3, 10), 1f, 70); Lay(); yield break;
            }
            foreach (var h0 in road.houses) { var s = h0.s; DeepRoad.Need(s.at, true); yield return Shot(s.W(-15, 1.6f, 2.7f), s.W(10, -1.2f, 2.6f), 2.5f); }
            var a = Deep.Of("halfway"); yield return Shot(a.W(29, -1.3f, 4.4f), a.W(20, -1.3f, 1.6f), 2f); Ground.FirmNow(a.Front); yield return Shot(a.W(24, -9, a.Depth + 2.2f), a.W(34, -1, a.Depth + 1.2f), 4f);
            var next = DeepRoad.Next(a, 20).First(n => n.secs > 20); Clock(Craft.Now + next.secs - 6); yield return Shot(a.W(-12, 0, 2.7f), a.W(0, next.left ? 4 : -4, 2.2f), 11f); var r = next.train; yield return Shot(r.ToWorld(new Vector3(0.2f, 2.5f, -5)), r.ToWorld(new Vector3(0, 2.2f, 6)), 0.5f);
            float t1 = Time.realtimeSinceStartup; while (r.AtStop >= 0 && Time.realtimeSinceStartup - t1 < 40) yield return null; for (float t = 0; t < 9; t += Time.unscaledDeltaTime) { var at = r.ToWorld(new Vector3(0, 2.4f, 3)); _me.transform.position = at - Vector3.up * 1.5f; cam.transform.SetPositionAndRotation(at, Quaternion.LookRotation(r.ToWorld(new Vector3(-1, 2.3f, 6)) - at)); yield return null; } yield return Shot(r.ToWorld(new Vector3(0, 2.4f, 3)), r.ToWorld(new Vector3(-1, 2.3f, 6)), 0);
            Lay();
        }

        IEnumerator Holes(DeepRoad road)
        {
            var cam = Camera.main; _me.enabled = false; var cc = _me.GetComponent<CharacterController>(); if (cc != null) cc.enabled = false; cam.transform.SetParent(null, true); const int w = 640, h = 480; var rt = new RenderTexture(w, h, 24); var tx = new Texture2D(w, h, TextureFormat.RGB24, false); var said = new List<string>(); int looks = 0, holes = 0; var ms = new List<float>(); var clock = new System.Diagnostics.Stopwatch();
            // (what is behind the walls is painted a color nothing has; a few dots are pinholes where three edges meet, which the rock's own color behind them hides)
            const int Pin = 40; int pins = 0; var worst = new List<(int n, Color32[] px)>();
            int Through(Vector3 at, Quaternion turn, out bool dark)
            {
                cam.transform.SetPositionAndRotation(at, turn); var flags = cam.clearFlags; var back = cam.backgroundColor; float fov = cam.fieldOfView; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(1, 0, 1); cam.fieldOfView = 90; cam.targetTexture = rt; clock.Restart(); cam.Render(); RenderTexture.active = rt; tx.ReadPixels(new Rect(0, 0, w, h), 0, 0); clock.Stop(); ms.Add((float)clock.Elapsed.TotalMilliseconds); RenderTexture.active = null; cam.targetTexture = null; cam.clearFlags = flags; cam.backgroundColor = back; cam.fieldOfView = fov;
                var px = tx.GetPixels32(); int n = 0; float sum = 0; foreach (var c in px) { if (c.r > 235 && c.b > 235 && c.g < 24) n++; sum += c.r + c.g + c.b; } dark = sum / (w * h * 3) < 14; if (n > Pin) { worst.Add((n, px)); if (worst.Count > 12) worst.Remove(worst.OrderBy(q => q.n).First()); } else if (n > 3) pins++; return n;
            }
            IEnumerator Stand(Vector3 at, float wait) { _me.transform.position = at - Vector3.up * 1.5f; cam.transform.position = at; float t = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t < wait) { _me.transform.position = at - Vector3.up * 1.5f; cam.transform.position = at; yield return null; } }
            foreach (var h0 in road.houses)
            {
                if (Has("-tg-door") && h0.s != DeepDoor.At) continue; var s = h0.s; DeepRoad.Need(s.at, true); yield return Stand(s.W(0, 0, 2.6f), 3f); int bad = 0, black = 0, n = 0; string at = ""; if (s == DeepDoor.At) Shrines.StandNow(DeepDoor.Place(s).at);
                foreach (var p in (s == DeepDoor.At ? DeepDoor.Walk.SelectMany((q, i) => i + 1 < DeepDoor.Walk.Count ? new[] { q, (q + DeepDoor.Walk[i + 1]) / 2 } : new[] { q }).Select(q => q + new Vector3(0, 0, 1.6f)).ToArray() : new Vector3[0]).Concat(new[] { new Vector3(0, 0, 2.6f), new Vector3(-18, 1, 2.6f), new Vector3(18, -1, 2.6f), new Vector3(29, -1.3f, 4.6f), new Vector3(31, 1.6f, 2.6f), new Vector3(38, -5.4f, 6.8f), new Vector3(41.8f, -3.8f, 6.8f), new Vector3(33.2f, -3.8f, 10.2f) }))
                {
                    yield return Stand(s.W(p.x, p.y, p.z), 0.4f); for (int k = 0; k < 6; k++) { var turn = k < 4 ? Quaternion.Euler(0, k * 90 + 20, 0) : Quaternion.Euler(k == 4 ? -80 : 80, 0, 0); looks++; n++; int seen = Through(s.W(p.x, p.y, p.z), turn, out bool dark); if (dark) black++; if (seen > Pin) { holes++; bad++; if (at.Length < 900) at += $" {p:0.0} look {k}: {seen} dots;"; } }
                }
                if (bad > 0 || black > 2) said.Add($"{s.name}: {bad} of {n} looks go through a wall, {black} nearly black:{at}");
            }
            Say(holes == 0 && said.Count == 0, $"halls and stairs: {looks} looks, {holes} through a wall{(said.Count > 0 ? "; " + string.Join(" | ", said) : "")}"); said.Clear(); looks = holes = 0; var rnd = new System.Random(5); int blacks = 0;
            foreach (var tr in Has("-tg-door") ? new string[0] : Deep.TrackNames)
            {
                var pts = Deep.Tracks[tr]; foreach (float part in DeepTubes.One.Partings(tr).SelectMany(q => new[] { q - 1.2f, q + 1.2f }).Concat(new[] { 28f / 5, 60f / 5, 140f / 5, pts.Length * 0.5f, pts.Length - 1 - 140f / 5, pts.Length - 1 - 60f / 5, pts.Length - 1 - 28f / 5 }))
                {
                    int i = Mathf.Clamp((int)part, 1, pts.Length - 2); var f = (pts[i + 1] - pts[i]).normalized; var at = pts[i] + Vector3.up * 2.2f; yield return Stand(at, 1.3f); while (DeepTubes.One.Busy) yield return null; yield return null; foreach (var turn in new[] { Quaternion.LookRotation(f), Quaternion.LookRotation(-f), Quaternion.LookRotation(Vector3.Cross(Vector3.up, f)), Quaternion.LookRotation(-Vector3.Cross(Vector3.up, f)), Quaternion.LookRotation(Vector3.up, f), Quaternion.LookRotation(Vector3.down, f) }) { looks++; int seen = Through(at, turn, out bool dark); if (dark) blacks++; if (seen > Pin) { holes++; if (said.Count < 40) said.Add($"{tr} at {i * 5} of {pts.Length * 5} m: {seen} dots"); } }
                }
            }
            Say(holes == 0, $"tunnels: {looks} looks, {holes} through a wall, {blacks} nearly black{(said.Count > 0 ? "; " + string.Join("; ", said) : "")}"); ms.Sort(); Log($"a picture of {w} by {h} in {ms[ms.Count / 2]:0.0} ms, the slowest {ms[ms.Count - 1]:0.0} ms; {DeepTubes.One.Standing} stretches of tunnel stand; {pins} looks with pinholes");
            if (worst.Count > 0) { worst.Sort((p, q) => q.n.CompareTo(p.n)); var all = new Texture2D(w * 4, h * 3, TextureFormat.RGB24, false); for (int i = 0; i < worst.Count; i++) all.SetPixels32(i % 4 * w, (2 - i / 4) * h, w, h, worst[i].px); string file = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Application.consoleLogPath), "deep_holes.png"); System.IO.File.WriteAllBytes(file, all.EncodeToPNG()); Log("the worst of them: " + file + ": " + string.Join(", ", worst.Select(q => q.n))); }
        }
    }
}
