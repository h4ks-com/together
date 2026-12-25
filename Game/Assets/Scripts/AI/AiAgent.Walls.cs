using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Games;
using Together.World;
using UnityEngine;
using UnityEngine.AI;

namespace Together.AI
{
    /// <summary>
    /// Walls are walls to a companion's hands as they are to a player's: a thing is only within reach from the same side
    /// of the walls, floors and shut doors as it is. (Before, only the distance counted: guns were taken and a chair sat
    /// on through the wall of a locked room.)
    /// </summary>
    public partial class AiAgent
    {
        static Vector3 EyesAt(Vector3 feet) => feet + Vector3.up * 1.45f;

        /// <summary>Is it something hands must get to (not a person to walk towards, a way out of doors or an open room)?</summary>
        bool NeedsReach(Target t) => t.kind == "room" ? RoomStruct(t.point + Vector3.up * 0.5f) is Room r && r.kind == "locked" : t.kind != "person" && t.kind != "place";

        static readonly RaycastHit[] _between = new RaycastHit[64];

        /// <summary>Do the building's walls, floors or shut doors stand between these eyes and the thing? (Not if any of it
        /// can be seen past them: its middle, its top, or its nearest side.)</summary>
        static bool Walled(Vector3 eye, Target t) => WalledBy(eye, t) != null;

        static string WalledBy(Vector3 eye, Target t)
        {
            var b = t.placed != null ? t.placed.Bounds : t.col != null ? t.col.bounds : new Bounds(t.point, Vector3.zero);
            string by = null;
            foreach (var at in new[] { t.point, new Vector3(b.center.x, b.max.y, b.center.z), b.ClosestPoint(eye) })
            {
                by = Wall(eye, at, t.transform);
                if (by == null) return null;
            }
            return by;
        }

        static string Wall(Vector3 from, Vector3 to, Transform notThis)
        {
            var d = to - from;
            float dist = d.magnitude - 0.07f;      // (what hangs on a wall or lies on a floor touches it; less than a wall is thick)
            if (dist < 0.05f) return null;
            d.Normalize();
            return Wall(from, d, dist, notThis) ?? Wall(from + d * dist, -d, dist, notThis);      // (a one-sided surface only stops a ray one way)
        }

        static string Wall(Vector3 from, Vector3 dir, float dist, Transform notThis)
        {
            int n = Physics.RaycastNonAlloc(from, dir, _between, dist, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = _between[i].collider;
                if (c is CharacterController || c.GetComponentInParent<Placed>() != null || c.GetComponentInParent<Jacket>() != null) continue;
                if (notThis != null && (c.transform.IsChildOf(notThis) || notThis.IsChildOf(c.transform))) continue;
                var door = c.GetComponentInParent<Door>();
                if (door != null && door.Target.Ajar) continue;      // (an open one is no wall, wherever it has swung to)
                string what = c.name.ToLowerInvariant();
                if (what.Contains("wall") || what.Contains("floor") || what.Contains("ceiling") || what.Contains("roof") || what.Contains("door") || what.Contains("window") || what.Contains("glass") || what.Contains("facade")) return c.name;
            }
            return null;
        }

        /// <summary>What she is told about a thing she can't get to.</summary>
        string OutOfReach(Target t)
        {
            string where = t.kind == "room" ? t.name : RoomOf(t.point);
            if (InShutRoom(t.point + Vector3.up * 0.1f))
                return t.kind == "room" ? $"{t.name} is locked: you can't get in unless someone unlocks it" : $"{t.name} is in {where}, which is locked: you can't get in or reach it unless someone unlocks the door";
            return $"there is a wall between you and {t.name} (it is in the {where}), and you can't see a way around to it";
        }

        readonly Dictionary<string, (float at, bool shut)> _shutRooms = new Dictionary<string, (float, bool)>();

        /// <summary>In a locked room she has no way into (and isn't in already)?</summary>
        bool InShutRoom(Vector3 at)
        {
            if (!_navBuilt || !(RoomStruct(at) is Room r) || r.kind != "locked") return false;
            if (_shutRooms.TryGetValue(r.id, out var known) && Time.time - known.at < 3f) return known.shut;
            bool shut = !(RoomStruct(_me.transform.position) is Room mine && mine.kind == "locked") && !Walkable(r);
            _shutRooms[r.id] = (Time.time, shut);
            return shut;
        }

        bool Walkable(Room r)
        {
            if (!NavMesh.SamplePosition(_me.transform.position, out var a, 2f, NavMesh.AllAreas)) return false;
            var path = new NavMeshPath();
            for (float u = 0.2f; u < 0.9f; u += 0.3f)
                for (float v = 0.2f; v < 0.9f; v += 0.3f)
                {
                    var c = ToWorld(Mathf.Lerp(r.x0, r.x1, u), Mathf.Lerp(r.y0, r.y1, v), r.z + 0.1f);
                    if (!NavMesh.SamplePosition(c, out var z, 0.8f, NavMesh.AllAreas) || RoomStruct(z.position + Vector3.up * 0.1f)?.id != r.id) continue;
                    if (NavMesh.CalculatePath(a.position, z.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete) return true;
                }
            return false;
        }

        // ---------------------------------------------------------------- test

        /// <summary>Test (-tg-ai-wallprobe, a silent copy that saves nothing): in the player's own house, what each thing's
        /// walls do to reaching it; then the locked room's chair, guns and radio from outside it, locked and unlocked.</summary>
        System.Collections.IEnumerator WallProbe()
        {
            HouseLayout.SaveEnabled = false;
            yield return new WaitForSeconds(4f);
            try
            {
                var j = JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(Application.persistentDataPath, "your_house.json")));
                if (((bool?)j["on"] ?? false) && !HouseBuilder.Yours) HouseBuilder.Show(PlanDoc.FromJson(j["plan"].ToString()), true);
            }
            catch (Exception e) { Debug.Log("[Walls] couldn't show the player's house: " + e.Message); }
            yield return new WaitForSeconds(12f);
            Together.Net.NetGame.AutoWalkPaused = true;
            var cc = _me.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = true;
            int wrong = 0;
            void Say(bool ok, string what) { if (!ok) wrong++; Debug.Log($"[Walls] {(ok ? "ok" : "WRONG")}: {what}"); }

            var everything = Survey(out _, out _, false).Where(t => NeedsReach(t) && t.kind != "room" && RoomStruct(t.point) != null).ToList();
            int can = 0; var not = new List<string>(); var wrongly = new List<string>();
            float took = 0;
            foreach (var t in everything)
            {
                float t0 = Time.realtimeSinceStartup;
                string problem = Plan(t, 0.6f);
                took = Mathf.Max(took, Time.realtimeSinceStartup - t0);
                var end = _corners != null && _corners.Length > 0 ? _corners[_corners.Length - 1] : _me.transform.position;
                _corners = null; _walkTarget = null;
                if (problem == null) { can++; if (RoomStruct(t.point)?.kind == "locked") wrongly.Add($"{t.name} from {RoomOf(end)}"); }
                else not.Add($"{t.name} [{RoomStruct(t.point)?.id} {RoomOf(t.point)}] {t.point}: {problem}");
                yield return null;
            }
            Debug.Log($"[Walls] {everything.Count} things in the house: {can} within reach, {not.Count} not; the longest took {took * 1000:0} ms to work out");
            foreach (var n in not) Debug.Log("[Walls]   not: " + n);
            Say(wrongly.Count == 0, "nothing in a locked room is within reach from outside it" + (wrongly.Count > 0 ? ": " + string.Join("; ", wrongly.Take(8)) : ""));

            var chair = everything.Where(t => t.kind == "seat" && RoomStruct(t.point)?.kind == "locked").FirstOrDefault();
            var radio = everything.Where(t => t.kind == "radio" && RoomStruct(t.point)?.kind == "locked").FirstOrDefault();
            async Task<string> Try(string tool, JObject a) { try { return await Do(tool, a); } catch (Exception e) { return "threw " + e; } }
            string RoomNow() => RoomStruct(_me.transform.position)?.kind;
            foreach (bool open in new[] { false, true })
            {
                if (open)
                {
                    foreach (var d in Door.All) if (d != null && d.locked && d.name.Contains("Locked")) { d.SetLocked(false); Debug.Log("[Walls] unlocked " + d.name); }
                    yield return new WaitForSeconds(6f);
                }
                if (chair != null)
                {
                    var r = Try("sit_on", new JObject { ["seat"] = chair.name }); while (!r.IsCompleted) yield return null;
                    Say(open ? _me.Seated && RoomNow() == "locked" : !_me.Seated && RoomNow() != "locked", $"{(open ? "unlocked" : "locked")}, sit on {chair.name}: {r.Result}");
                    if (_me.Seated) _me.StandUp();
                }
                if (radio != null)
                {
                    var r = Try("use", new JObject { ["thing"] = radio.name }); while (!r.IsCompleted) yield return null;
                    Say(r.Result.StartsWith("you used") == open, $"{(open ? "unlocked" : "locked")}, use {radio.name}: {r.Result}");
                }
                var g = TakeTool(x => x.gun != null && InShutRoomOrLocked(x), "a paint gun"); while (!g.IsCompleted) yield return null;
                Say((Holder.Current != null) == open, $"{(open ? "unlocked" : "locked")}, take a gun from in there: {g.Result ?? "took it"}");
                if (Holder.Current != null && !Holder.Current.gun.confetti)
                {
                    bool fired = false; string how = "";
                    try { fired = PaintGuns.Fire(_me, _me.transform.position + _me.transform.forward * 2f + Vector3.up); } catch (Exception e) { how = e.Message; }
                    Say(fired, "and it shoots " + how);
                }
                if (Holder.Current != null) Holder.PutDownAhead(_me, null);
                Debug.Log($"[Walls] she is in {RoomOf(_me.transform.position)}");
            }
            // (and somewhere ordinary)
            var sofa = everything.Where(t => t.kind == "seat" && RoomStruct(t.point)?.kind == "room").OrderBy(t => Vector3.Distance(t.point, _me.transform.position)).FirstOrDefault();
            if (sofa != null) { var r = Try("sit_on", new JObject { ["seat"] = sofa.name }); while (!r.IsCompleted) yield return null; Say(_me.Seated, $"an ordinary seat, {sofa.name}: {r.Result}"); }
            Debug.Log($"[Walls] done: {wrong} wrong");
        }

        bool InShutRoomOrLocked(Tool x) => x.placed != null && RoomStruct(x.placed.Bounds.center)?.kind == "locked";
    }
}
