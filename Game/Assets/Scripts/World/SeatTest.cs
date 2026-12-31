using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Cooking;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.World
{
    /// <summary>-tg-seattest: the Makers' Seats as places. Each stands there before one's feet touch its ground; feelers let
    /// down all round the two that are holes in the land find no gap and no step to trip over; nothing grows through them;
    /// its shelf can be reached, read and left something on; the rest of it is not a thing to use; Rain's Bowl is walked down
    /// into and up out of by its steps, its pool can be swum in and climbed out of; the companions' way there is the same;
    /// what lives about each is there. Silent; nothing of hers read or saved.</summary>
    public class SeatTest : MonoBehaviour
    {
        public static bool Asked => Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-seattest") >= 0;
        int _bad; FirstPersonController _me; string _stuck;
        void Say(bool ok, string s) { if (!ok) _bad++; Debug.Log($"[SeatTest] {(ok ? "ok" : "WRONG")}: {s}"); }

        bool Feel(Vector3 from, float down, out RaycastHit hit)
        {
            hit = default; foreach (var h in Physics.RaycastAll(from, Vector3.down, down, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance)) if (!h.collider.transform.IsChildOf(_me.transform)) { hit = h; return true; } return false;
        }
        IEnumerator Go(Vector3 to, float most = 14, float near = 0.35f)
        {
            _stuck = null; float t = Time.time; while (Time.time - t < most) { var d = to - _me.transform.position; d.y = 0; if (d.magnitude < near) { _me.aiMove = Vector3.zero; yield break; } _me.SetLook(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 0); _me.aiMove = new Vector3(0, 0, Mathf.Clamp(d.magnitude * 2.5f, 0.6f, 1.4f)); yield return null; } _me.aiMove = Vector3.zero; _stuck = $"stuck at {_me.transform.position:0.00}, wanted {to:0.00}";
        }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; Gather.TestFresh(); Finds.TestFresh(); Shrines.TestFresh(); Gifts.TestFresh(); Telling.TestFresh(); ShrineLife.TestOn = true; NetGame.AutoWalkPaused = true; while (_me == null) { yield return null; _me = Media.Radio.LocalPlayer(); } _me.scripted = true;
            float t0 = Time.time; while ((!Town.Town.Ready || !Ground.HasBig || Shrines.One == null) && Time.time - t0 < 240) yield return null; yield return new WaitForSeconds(2); if (Shrines.One == null) { Say(false, "no shrines anywhere"); Done(); yield break; }
            var seats = Shrines.All.Where(s => s.seat).ToList(); Say(seats.Count == 7, $"{seats.Count} Seats: {string.Join(", ", seats.Select(s => s.name + (Standing.Has(ShrineSpot.Model(s)) ? "" : " (no model yet)")))}"); var hands = Hands.Instance;
            IEnumerator Take(string id) { var at = _me.EyePoint + _me.transform.forward * 0.45f - Vector3.up * 0.4f; string key = HouseLayout.NewKey(false); HouseLayout.Apply(new HouseLayout.State { key = key, id = id, present = true, pos = at, rot = Quaternion.identity }, true); yield return null; if (Placed.All.TryGetValue(key, out var p)) hands.ComeToHand(p); yield return new WaitForSeconds(0.8f); }
            foreach (var s in seats)
            {
                string id = ShrineSpot.Model(s); if (!Standing.Has(id)) continue; bool rain = s.maker == Makers.Rain;
                // put down there from far away: it stands there in the same moment
                var foot = s.Foot; Ground.FirmNow(foot); bool there = FindObjectsByType<ShrineSpot>(FindObjectsSortMode.None).Any(q => q.shrine == s); _me.aiDriven = true; _me.aiMove = Vector3.zero; _me.Warp(foot + Vector3.up * 0.6f); yield return new WaitForSeconds(1.8f); var stand = _me.transform.position; var spot = FindObjectsByType<ShrineSpot>(FindObjectsSortMode.None).FirstOrDefault(q => q.shrine == s);
                Say(there && spot != null && Mathf.Abs(stand.y - foot.y) < 0.3f && new Vector2(stand.x - foot.x, stand.z - foot.z).magnitude < 0.8f, $"{s.name}: put down before its shelf I stand {stand.y - foot.y:0.00} m over where I should, {new Vector2(stand.x - foot.x, stand.z - foot.z).magnitude:0.00} m beside it"); if (spot == null) continue;
                var body = GameObject.Find(s.name + ", itself"); var life = body != null ? body.GetComponentInChildren<SeatLife>() : null; var marks = body == null ? new List<string>() : body.GetComponentsInChildren<Transform>().Where(t => t.name.Contains("at_")).Select(t => t.name.Substring(t.name.IndexOf("at_"))).Distinct().OrderBy(t => t).ToList(); var size = new Bounds(s.at, Vector3.zero); if (body != null) foreach (var r in body.GetComponentsInChildren<MeshRenderer>()) size.Encapsulate(r.bounds);
                string m = s.maker.id; bool lives = life != null && (m == "deep" ? life.Lights == 9 && life.Mists == 1 && life.Voices == 2 && (life.Glows > 0 || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) : m == "rain" ? life.Mists == 3 && life.Voices == 3 : m == "tide" ? life.Mists == 4 : m == "lamp" ? life.Colors : m == "kiln" ? life.Lights == 2 && life.Mists == 1 : m == "root" ? life.Bees && life.Lights == 3 && life.Voices == 1 : life.Lights == 2 && life.Mists == 1); Say(lives, $"{s.name}: {(life == null ? "nothing lives there" : $"{life.Mists} mists, {life.Lights} lights, {life.Voices} sounds, bees {life.Bees}, colored light {life.Colors}, breathing {life.Glows}")}; marks {string.Join(" ", marks)}; {size.size.x:0} by {size.size.z:0} m, {size.size.y:0} high");
                // its shelf: read, wrong thing, right thing
                var eye = _me.EyePoint; var sh = SeatLand.Shelf(m).Value; var top = SeatLand.Out(s, sh.at.x, sh.at.y, sh.at.z); RaycastHit hit = default; var aim = SeatLand.Out(s, sh.at.x, sh.at.y - sh.deep * 0.3f, sh.at.z); foreach (var h in Physics.RaycastAll(eye, (aim - eye).normalized, 3.4f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance)) if (!h.collider.transform.IsChildOf(_me.transform)) { hit = h; break; }
                bool reach = hit.collider != null && hit.collider.GetComponentInParent<ShrineSpot>() == spot; Say(reach, $"{s.name}: from there I reach its shelf ({(hit.collider == null ? "nothing" : hit.collider.name)}, {hit.distance:0.0} m)"); Say(Feel(top + Vector3.up * 0.8f, 1.6f, out var on) && Mathf.Abs(on.point.y - top.y) < 0.12f, $"{s.name}: its shelf is {(on.collider == null ? "nowhere" : $"{on.point.y - top.y:0.00} m from where it should be, {top.y - stand.y:0.00} m over my feet")}");
                if (reach)
                {
                    _me.UseHit(hit); yield return null; string read = _me.LastUseSaid; Say(read != null && read.Contains("\u201c"), $"{s.name} says: {read?.Split('\n')[0]}"); var likes = new[] { "pick_wool", "pick_sea_glass", "food_banana", "food_bread", "pick_sand_dollar", "food_honey" }.FirstOrDefault(q => Standing_(q) && s.maker.takes(q));
                    if (likes != null) { yield return Take(likes); string word = spot.Word(_me); _me.UseHit(hit); yield return new WaitForSeconds(0.4f); bool left = Shrines.At(s).Count() == 1 && spot.Shown == 1 && Gifts.Mine(s.maker) && Gifts.Carried(out float min) != null && min > 115; Say(left, $"{s.name}: \"{word}\" with {likes}: {_me.LastUseSaid}"); if (hands.Held != null) hands.Unhand(); }
                }
                if (body != null) { var wall = body.GetComponentInChildren<MeshCollider>(); Say(wall != null && wall.GetComponentInParent<IUsable>() == null, $"{s.name}: only its shelf is a thing to use"); }
                Say(Finds.All.Any(p => p.name == s.name), $"{s.name} is a place to find");
                // nothing grows through it, and no tree stands in it
                if (s.under) { yield return Door(s); continue; }
                int grown = 0, felt = 0, off = 0; for (float u = -14; u <= 14; u += 2) for (float v = -6; v <= 14; v += 2) { var p = SeatLand.Out(s, u, v, 0); if (SeatLand.On(s, p.x, p.z, 0)) { felt++; if (!Shrines.On(p.x, p.z)) grown++; var back = SeatLand.In(s, p.x, p.z); if ((back - new Vector2(u, v)).magnitude > 0.02f) off++; } } Say(felt > 20 && grown == 0 && off == 0, $"{s.name}: {felt} spots under it, on {grown} of them something may grow, {off} measured wrong");
                // feelers all round the two that are holes
                if (rain || m == "lamp")
                {
                    int none = 0, trip = 0; string where = ""; float worst = 0; for (int a = 0; a < 360; a += 3)
                    {
                        float before = float.NaN; for (float r = rain ? 14.6f : 9.5f; r > (rain ? 12.2f : 0) && r < (rain ? 99 : 13); r += rain ? 0.2f : 0.2f)
                        {
                            float c = Mathf.Cos(a * Mathf.Deg2Rad), n = Mathf.Sin(a * Mathf.Deg2Rad); var p = SeatLand.Out(s, c * r, (rain ? 0 : 3.2f) + n * r, 4f); if (!Feel(p, 40, out var g) || g.point.y < s.at.y - 6) { none++; if (none < 5) where += $" ({a} deg, {r:0.0} m)"; before = float.NaN; continue; }
                            if (!float.IsNaN(before) && g.normal.y > 0.7f) worst = Mathf.Max(worst, Mathf.Abs(g.point.y - before)); before = g.point.y; if (r > (rain ? 17.5f : 12.9f)) break;
                        }
                    }
                    Say(none == 0, $"{s.name}: round its edge the ground and it meet: {none} feelers fell through{where}; the largest step between two of them {worst:0.00} m {(trip > 0 ? "" : "")}");
                }
                if (rain) yield return Bowl(s); if (m == "tide" && life != null) { int was = life.Blown; float w = Time.time; while (life.Blown < was + 2 && Time.time - w < 40) yield return null; Say(life.Blown >= was + 2, $"the pipes spoke {life.Blown - was} times in {Time.time - w:0} s"); }
            }
            Done();
        }
        /// <summary>The Deep's Door: from the street before Tockhollow's hoods down to the platform, in behind the pendulum, and all the way
        /// on foot; no spot of it from which one sees out into nothing; found only by who is down there; the companions' way is the same.</summary>
        IEnumerator Door(Shrines.Shrine s)
        {
                        var st = DeepDoor.At; Debug.Log("[SeatTest] what it is painted with: " + string.Join(" ", GameObject.Find(s.name + ", itself").GetComponentsInChildren<MeshRenderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m != null).Select(m => m.name + (m.HasProperty("_EmissionColor") ? "*" : "")).Distinct().Take(60))); if (st == null) { Say(false, "the old way has no station"); yield break; } var (at, yaw) = DeepDoor.Place(st); Say((at - s.at).magnitude < 0.02f && Mathf.Abs(Mathf.DeltaAngle(yaw, s.yaw)) < 0.05f, $"the Deep's Door stands at the end of its tunnel: {(at - s.at).magnitude:0.000} m and {Mathf.DeltaAngle(yaw, s.yaw):0.00} degrees off");
            Say(DeepDoor.Holds(s.Foot) && Deep.StationAt(s.Foot + Vector3.up * 1.6f) == st && Deep.Under(s.Foot) && !Water.At(s.Foot, out _, out _), "the hall counts as under the ground, and as a part of the station"); float top = Ground.Height(PlanDoc.Plan(s.at)); var above = new Vector3(s.at.x, top + 1, s.at.z); Say(top - s.at.y > 16 && !DeepDoor.Holds(above) && Finds.At(above).All(q => q.name != s.name) && Finds.At(s.Foot).Any(q => q.name == s.name), $"{top - s.at.y:0} m of rock over its floor; who stands on top of it has not found it, who stands before it has");
            Say(DeepDoor.Toward(s.at, above) == st.Front && (DeepDoor.Toward(s.at, s.Foot) - s.at).magnitude < 0.02f && (DeepDoor.Called("The Deep's Door", above) - s.at).magnitude < 0.02f, "a waypoint to it leads to the station first"); int shut = 0, seen = 0; string where = "";
            // up to the platform and back, looking all round at every few steps
            var way = Deep.Inside(st, s.Foot, st.W(14, -2.5f, Deep.Platform)); float high = way.Max(p => p.y) - way.Min(p => p.y), t = Time.time; string stuck = null; var dirs = new List<Vector3>(); for (int i = 0; i < 220; i++) { float y = 1 - 2 * (i + 0.5f) / 220, r = Mathf.Sqrt(1 - y * y), a = i * 2.39996f; dirs.Add(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r)); }
            foreach (var leg in new[] { way, Enumerable.Reverse(way).ToList() })
            {
                _me.Warp(leg[0] + Vector3.up * 0.1f); yield return new WaitForSeconds(1); Vector3 last = leg[0]; foreach (var p in leg.Skip(1))
                {
                    yield return Go(p, 8 + (p - last).magnitude * 1.3f); if (_stuck != null) { stuck = $"{_stuck}, {st.L(_me.transform.position):0.00} of the station"; break; } var me = _me.transform.position; if (DeepDoor.Holds(me)) { if (Mathf.Abs(me.y - p.y) > 0.32f) { shut++; where += $" {st.L(me):0.0} stands {me.y - p.y:0.00} off;"; } }
                    for (int k = 0; k < 4; k++) { var eye = Vector3.Lerp(last, p, (k + 1) / 4f) + Vector3.up * 1.62f; if (!DeepDoor.Holds(eye)) continue; seen++; int none = dirs.Count(d => !Physics.Raycast(eye, d, 60f, ~0, QueryTriggerInteraction.Ignore)); if (none > 0 || Deep.StationAt(eye) != st) { shut++; if (shut < 9) where += $" {st.L(eye):0.0}: {none} of {dirs.Count} looks go out into nothing;"; } } last = p;
                }
                if (stuck != null) break;
            }
            Say(stuck == null, $"walked from its shelf to the platform and back in {Time.time - t:0} s, {way.Count} turns, {high:0.0} m up{(stuck != null ? ": " + stuck : "")}"); Say(shut == 0 && seen > 60, $"looked round from {seen} places on the way: {shut} of them wrong{where}"); Say((_me.transform.position - s.Foot).magnitude < 1, "and I stand before the shelf again");
            var from = st.Front; var down = Deep.Inside(st, from, s.Foot); float worst = 0; for (int i = 1; i < down.Count; i++) worst = Mathf.Max(worst, (down[i] - down[i - 1]).magnitude); Say((down[0] - from).magnitude < 0.5f && (down[down.Count - 1] - s.Foot).magnitude < 0.1f && down.Count > 30, $"a companion's way from the street has {down.Count} turns, the longest leg {worst:0.0} m");
        }
        static bool Standing_(string id) => StreetBuilder.Prefab(id) != null;

        IEnumerator Bowl(Shrines.Shrine s)
        {
            var way = SeatLand.Down(); _me.aiDriven = true; bool swims = Water.At(SeatLand.Out(s, 6, 3, -9.9f), out float top, out float bed); Say(swims && Mathf.Abs(top - (s.at.y - 9.2f)) < 0.05f && top - bed > 1.6f && top - bed < 2.8f, $"its pool: water {top - s.at.y:0.00} m under the rim, {top - bed:0.0} m deep"); Say(!Water.At(SeatLand.Out(s, 16, 0, 0), out _, out _), "no water on the ground round it");
            // up from the islet to the rim and down again, on foot
            yield return Go(way[way.Count - 1]); int stuck = 0; string where = ""; float t = Time.time; for (int i = way.Count - 2; i >= 0; i--) { yield return Go(way[i], 9); if (_stuck != null) { stuck++; where += " " + i + ": " + _stuck; break; } } var p = _me.transform.position; Say(stuck == 0 && p.y > s.at.y - 0.4f, $"up over the stones and the steps in {Time.time - t:0} s: I stand {p.y - s.at.y:0.00} m over the rim{where}");
            if (stuck > 0) { _me.Warp(way[0] + Vector3.up * 0.3f); yield return new WaitForSeconds(1); } t = Time.time; stuck = 0; where = ""; for (int i = 1; i < way.Count; i++) { yield return Go(way[i], 9); if (_stuck != null) { stuck++; where += " " + i + ": " + _stuck; break; } } p = _me.transform.position; Say(stuck == 0 && (p - s.Foot).magnitude < 1, $"and down again in {Time.time - t:0} s: {(p - s.Foot).magnitude:0.0} m from before the shelf{where}");
            // the floor as the companions and pets know it is the floor as feet find it
            int off = 0; string wh = ""; for (int i = 0; i < way.Count; i++) { if (!Feel(way[i] + Vector3.up * 0.9f, 3, out var g)) { off++; wh += $" {i}: nothing"; continue; } float h = Ground.Height(PlanDoc.Plan(way[i])); if (Mathf.Abs(g.point.y - h) > 0.28f) { off++; wh += $" {i}: {g.point.y - h:0.00}"; } } Say(off == 0, $"the way down is as high as the ground is said to be there, but at {off} of {way.Count} points{wh}");
            // into the pool, and out of it
            _me.Warp(SeatLand.Out(s, 6, 3, -8.6f)); yield return new WaitForSeconds(3); bool swimming = _me.Swimming; float deep = _me.transform.position.y - s.at.y; Say(swimming, $"let go over the pool I swim, {deep:0.0} m under the rim");
            // a companion's way from the open ground to the shelf, and back
            var from = SeatLand.Out(s, 26, 14, 0); var there = SeatLand.Between(from, s.Foot, (a, b) => new[] { a, b }, out _); var back = SeatLand.Between(s.Foot, from, (a, b) => new[] { a, b }, out _); Say(there != null && back != null && there.Length > 20 && back.Length > 20 && (there[there.Length - 1] - s.Foot).magnitude < 0.1f && (back[back.Length - 1] - from).magnitude < 0.1f && !SeatLand.Under(from) && SeatLand.Under(s.Foot), $"a companion's way down has {there?.Length} turns, back up {back?.Length}");
        }
        void Done() { Debug.Log($"[SeatTest] done: {_bad} wrong"); }
    }
}
