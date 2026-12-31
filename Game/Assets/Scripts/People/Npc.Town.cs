using System;
using System.Collections.Generic;
using System.Linq;
using Together.Town;
using Together.World;
using UnityEngine;
using UnityEngine.AI;
using TownHub = Together.Town.Town;

namespace Together.Build
{
    /// <summary>
    /// People who live or work in the town: in one of its buildings that has been opened up (Town/Opened.cs). The game
    /// that decides draws a map of each such building (its floors and stairs, and the ground a few steps out from every
    /// side) and they live their day in it as people on the street do in theirs: from room to room at home, to the
    /// bedroom at night, about its rooms or out in front of it at work. Between the street and the town, or one building
    /// and another, they are away for the length of the journey: they walk out of sight here and walk up to the door
    /// there. (Her report of 2026-12-24: somebody given a home and a job in a town building was nowhere to be found.)
    /// </summary>
    public partial class Npc
    {
        // ------------------------------------------------------------------ which building

        /// <summary>The opened town building a place is ("town:b12"), or null (not one, closed up again, or gone).</summary>
        internal static TownPlan.Building TownOf(string place)
        {
            if (place == null || !place.StartsWith("town:", StringComparison.Ordinal) || !TownHub.Ready || TownHub.One == null) return null;
            string id = place.Substring(5); int slash = id.IndexOf('/'); if (slash >= 0) id = id.Substring(0, slash);
            var b = TownHub.One.Building(id);
            return b != null && b.Open ? b : null;
        }

        TownPlan.Building _town;        // the town building they are at just now (in it, or on the ground round it)
        float _townDueAt;               // on the way between the street and the town, or across it: when they get there
        bool _townLeaving, _townFirst = true;
        readonly List<Door> _townUnlocked = new List<Door>();

        /// <summary>At a building in the town just now (in it or just outside).</summary>
        public bool InTown => _town != null;
        /// <summary>For a test and the map: the name of the town building they are at, or null.</summary>
        public string TownName => _town != null ? Opened.NameOf(_town) : null;

        bool TownHomeIs(TownPlan.Building b) { var h = TownOf(who.home); return b != null && h != null && h.id == b.id; }
        bool TownWorkIs(TownPlan.Building b) { var w = StoreStaff ? null : TownOf(who.work); return b != null && w != null && w.id == b.id; }
        /// <summary>At home in the town (for sleep: they are in their own building, off work).</summary>
        bool TownHome => _town != null && TownHomeIs(_town);
        /// <summary>Does any of their day belong in the town?</summary>
        bool TownPerson => TownOf(who.home) != null || !StoreStaff && TownOf(who.work) != null;

        /// <summary>The town building the day has them at just now: where they work in working hours, else where they
        /// live. Null: the day has them on the street, or nowhere.</summary>
        TownPlan.Building TownWanted(bool work) => work ? (StoreStaff ? null : TownOf(who.work)) : TownOf(who.home);

        /// <summary>How long the way between the street and the town takes (they are out of sight for it).</summary>
        static float TownJourney => 40f / Hurry;

        // ------------------------------------------------------------------ the maps

        class TownMap { public NavMeshData data; public NavMeshDataInstance inst; public AsyncOperation op; public bool ready, stale = true; public float staleAt, asked; public int shapes; }
        static readonly Dictionary<string, TownMap> _townMaps = new Dictionary<string, TownMap>();
        static bool _townHooked;
        static float _townMapsAt;

        /// <summary>Is the map of a town building drawn (so somebody can walk in it)?</summary>
        internal static bool TownMapReady(TownPlan.Building b) => b != null && _townMaps.TryGetValue(b.id, out var m) && m.ready;

        /// <summary>Draws (and draws again, a little after anything about it changes) the map of every town building
        /// somebody lives or works in, in the background; a building nobody has to do with any more loses its map.</summary>
        static void TownMaps()
        {
            if (!_townHooked)
            {
                _townHooked = true;
                TownHub.RoomsCame += id => { if (_townMaps.TryGetValue(id, out var m)) { m.stale = true; m.staleAt = Time.time; } };
                TownHub.OpenedChanged += () => { foreach (var m in _townMaps.Values) { m.stale = true; m.staleAt = Time.time + 2.5f; } };
            }
            foreach (var m in _townMaps.Values)
                if (m.op != null && m.op.isDone)
                {
                    m.op = null;
                    if (!m.ready) Debug.Log($"[People] a map of a town building is drawn: {m.shapes} shapes, {(Time.realtimeSinceStartup - m.asked) * 1000f:0} ms");
                    m.ready = true;
                }
            if (Time.time < _townMapsAt || !TownHub.Ready || TownHub.One == null) return;
            _townMapsAt = Time.time + 0.5f;
            var need = new HashSet<string>();
            foreach (var p in NpcDoc.All)
            {
                var h = TownOf(p.home); if (h != null) need.Add(h.id);
                var w = TownOf(p.work); if (w != null) need.Add(w.id);
            }
            foreach (var id in _townMaps.Keys.Where(k => !need.Contains(k)).ToList())
            {
                var m = _townMaps[id];
                if (m.op != null) continue;
                if (m.inst.valid) NavMesh.RemoveNavMeshData(m.inst);
                _townMaps.Remove(id);
            }
            if (need.Count == 0) return;
            foreach (var (b, made) in TownHub.One.OpenedUp())
            {
                if (!need.Contains(b.id)) continue;
                if (!_townMaps.TryGetValue(b.id, out var m)) _townMaps[b.id] = m = new TownMap();
                if (m.op != null || !m.stale || Time.time < m.staleAt) continue;
                var sources = new List<NavMeshBuildSource>();
                if (!Together.AI.AiAgent.OpenNavSources(made, sources, out var round)) continue;
                var settings = NavMesh.GetSettingsByID(0);
                settings.agentRadius = 0.22f; settings.agentHeight = 1.5f; settings.agentClimb = 0.38f; settings.agentSlope = 60f;
                if (m.data == null) m.data = new NavMeshData(settings.agentTypeID);
                if (!m.inst.valid) m.inst = NavMesh.AddNavMeshData(m.data);
                m.stale = false; m.asked = Time.realtimeSinceStartup; m.shapes = sources.Count;
                m.op = NavMeshBuilder.UpdateNavMeshDataAsync(m.data, settings, sources, round);
                _townMapsAt = 0; break;      // (one building a frame)
            }
        }

        // ------------------------------------------------------------------ places there

        static IEnumerable<HousePlan.Room> TownRooms(TownPlan.Building b)
        {
            foreach (var key in new[] { "town:" + b.id }.Concat(Enumerable.Range(0, 8).Select(i => $"town:{b.id}/{i}")))
                foreach (var r in HousePlan.RoomsOf(key))
                    yield return r;
        }

        /// <summary>A room as they say it: its name, and its floor when the building has more than one room of that name
        /// (a shell not yet divided has one room a floor, named after the floor: "first floor" is all there is to say).</summary>
        static string RoomSaid(TownPlan.Building b, HousePlan.Room r)
        {
            string name = (r.name ?? "room").ToLowerInvariant(), floor = (r.storeyName ?? "").ToLowerInvariant();
            if (floor.Length == 0 || name.Contains(floor) || floor.Contains(name) || floor.Contains(Opened.NameOf(b).ToLowerInvariant())) return name;
            return TownRooms(b).Count(x => string.Equals(x.name, r.name, StringComparison.OrdinalIgnoreCase)) > 1 ? name + " on the " + floor : name;
        }

        static Vector3 RoomMiddle(HousePlan.Room r) => r.Point(0.5f, (r.turned ? r.local.min.y : r.Floor) + 0.05f, 0.5f);

        /// <summary>The room of this building a spot is in, or null (outside it).</summary>
        static HousePlan.Room TownRoomAt(TownPlan.Building b, Vector3 world)
        {
            var r = HousePlan.At(world);
            return r != null && r.house != null && (r.house == "town:" + b.id || r.house.StartsWith("town:" + b.id + "/", StringComparison.Ordinal)) ? r : null;
        }

        /// <summary>A spot on the ground outside the building: k 0 its front, 1 and 3 its sides, 2 its back; u along that
        /// side (-1 to 1), out so many metres from the wall. Null where its map has no ground (water, another building).</summary>
        static Vector3? TownOutside(TownPlan.Building b, int k, float u, float outBy)
        {
            Vector2 o = b.Out, s = new Vector2(-o.y, o.x);
            Vector2 n = k == 0 ? o : k == 1 ? s : k == 2 ? -o : -s;
            float half = k % 2 == 0 ? b.D / 2 : b.W / 2, along = k % 2 == 0 ? b.W / 2 : b.D / 2;
            var side = new Vector2(-n.y, n.x);
            var p = b.Centre + n * (half + outBy) + side * (u * Mathf.Max(0f, along - 0.6f));
            if (!NavMesh.SamplePosition(PlanDoc.World(p.x, p.y, b.z + 0.3f), out var hit, 1.6f, NavMesh.AllAreas)) return null;
            if (Mathf.Abs(hit.position.y - b.z) > 2.5f || TownRoomAt(b, hit.position + Vector3.up * 0.3f) != null) return null;
            return hit.position;
        }

        /// <summary>The ground before the building, where somebody coming to it walks up and somebody leaving it walks
        /// away: before its front if they can get indoors from there, else whichever side they can, else anywhere outside.</summary>
        static Vector3? TownStep(TownPlan.Building b)
        {
            var rooms = TownRooms(b).Select(RoomMiddle).Take(6).ToList();
            var path = new NavMeshPath(); Vector3? any = null;
            for (int k = 0; k < 4; k++)
                foreach (float u in new[] { 0f, -0.5f, 0.5f, -0.9f, 0.9f })
                {
                    var p = TownOutside(b, k, u, 1.5f);
                    if (!p.HasValue) continue;
                    any ??= p;
                    foreach (var r in rooms)
                    {
                        if (!NavMesh.SamplePosition(r, out var hit, 1.6f, NavMesh.AllAreas)) continue;
                        if (NavMesh.CalculatePath(p.Value, hit.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete) return p;
                    }
                }
            return any;
        }

        /// <summary>The places of the building they are at: its rooms and the ground before it.</summary>
        List<Place> TownPlaces()
        {
            var list = new List<Place>();
            var b = _town;
            if (b == null) return list;
            bool home = TownHomeIs(b); string name = Opened.NameOf(b);
            bool first = true;
            foreach (var r in TownRooms(b))
            {
                string room = RoomSaid(b, r);
                list.Add(new Place { name = home ? $"your {room} at home" : $"the {room} of {name}", also = first ? (home ? "home my house my home indoors inside" : "indoors inside work " + name) : "", at = RoomMiddle(r) });
                first = false;
            }
            var step = TownStep(b);
            if (step.HasValue) list.Add(new Place { name = home ? "outside your own front door" : "outside " + name, also = "outside out front doorstep front door the street", at = step.Value, look = step.Value + (step.Value - PlanDoc.World(b.x, b.y, step.Value.y)).normalized * 6f });
            return list;
        }

        /// <summary>Where they are in the town, as they would say it.</summary>
        string TownWhere(Vector3 world)
        {
            var b = _town; string name = Opened.NameOf(b); bool home = TownHomeIs(b);
            var r = TownRoomAt(b, world + Vector3.up * 0.3f);
            if (r != null)
            {
                string room = RoomSaid(b, r);
                return home ? $"at home in the town, in the {room} of {name}" : $"in the {room} of {name}, in the town{(TownWorkIs(b) ? " (where you work)" : "")}";
            }
            return home ? $"outside your home in the town, {name}" : $"outside {name}, in the town{(TownWorkIs(b) ? " (where you work)" : "")}";
        }

        // ------------------------------------------------------------------ coming, being there, going

        /// <summary>They have a key to the doors of a building they live or work in.</summary>
        bool TownKey(Door d)
        {
            var th = d.GetComponentInParent<TownHouse>();
            return th != null && th.b != null && (TownHomeIs(th.b) || TownWorkIs(th.b));
        }

        /// <summary>A door of theirs that they unlocked to get through is locked again once they are through and it has shut.</summary>
        void TownLocks()
        {
            for (int i = _townUnlocked.Count - 1; i >= 0; i--)
            {
                var d = _townUnlocked[i];
                if (d == null || d.locked) { _townUnlocked.RemoveAt(i); continue; }
                if (d.State != 0 || d.Moving || FlatDistance(_pos, d.Doorway) < 1.6f) continue;
                Net.SetDoorLock(d, true);
                _townUnlocked.RemoveAt(i);
            }
        }

        /// <summary>A walk that gets all the way there, or none.</summary>
        bool RouteWhole(Vector3 target, out float length)
        {
            if (!Route(target, false, out length, out _)) return false;
            if (FlatDistance(_route[_route.Count - 1], target) < 1.6f && Mathf.Abs(_route[_route.Count - 1].y - target.y) < 1.2f) return true;
            _route = null;
            return false;
        }

        /// <summary>Where the day has them next at their building: a room (another one than this), the bedroom at
        /// night, or for work done out of doors, somewhere on the ground round it.</summary>
        Vector3? TownSpot(TownPlan.Building b, bool work, bool bed)
        {
            bool outdoors = work && (who.job == NpcDoc.Jobs.Outdoors || who.job == NpcDoc.Jobs.Rounds);
            var rooms = TownRooms(b).ToList();
            if (bed)
            {
                var br = rooms.FirstOrDefault(r => r.name.ToLowerInvariant().Contains("bedroom")) ?? rooms.FirstOrDefault(r => r.name.ToLowerInvariant().Contains("bed"));
                if (br != null) return RoomMiddle(br);
            }
            // (at home by day, a breath of air before the door now and then)
            if (outdoors || rooms.Count == 0 || !work && !bed && UnityEngine.Random.value < 0.15f)
                for (int i = 0; i < 12; i++)
                {
                    var p = TownOutside(b, outdoors ? UnityEngine.Random.Range(0, 4) : 0, UnityEngine.Random.Range(-1f, 1f), UnityEngine.Random.Range(1.2f, outdoors ? 6.5f : 3f));
                    if (p.HasValue && FlatDistance(p.Value, _pos) > 1.5f) return p;
                }
            if (rooms.Count == 0) return null;
            var others = rooms.Where(r => FlatDistance(RoomMiddle(r), _pos) > 1.5f || Mathf.Abs(RoomMiddle(r).y - _pos.y) > 1.5f).ToList();
            if (others.Count == 0) return null;
            // (somewhere in the room, not always its very middle)
            var room = others[UnityEngine.Random.Range(0, others.Count)];
            var at = room.Point(UnityEngine.Random.Range(0.3f, 0.7f), (room.turned ? room.local.min.y : room.Floor) + 0.05f, UnityEngine.Random.Range(0.3f, 0.7f));
            return NavMesh.SamplePosition(at, out var hit, 1.2f, NavMesh.AllAreas) && TownRoomAt(b, hit.position + Vector3.up * 0.3f) == room ? hit.position : RoomMiddle(room);
        }

        /// <summary>They come to the building: walking up to it from out of sight; or, when the world has just started,
        /// already where the day has them. False: not yet (its map is still being drawn, or there is no ground by it).</summary>
        bool TownArrive(TownPlan.Building b, bool work, int t, Hours h)
        {
            if (!TownMapReady(b)) return false;
            var step = TownStep(b);
            Vector3? at = step;
            if (_townFirst)
            {
                var spot = TownSpot(b, work, !work && Night(t, h));
                if (spot.HasValue && NavMesh.SamplePosition(spot.Value, out var hit, 1.6f, NavMesh.AllAreas)) at = hit.position;
            }
            // (a building with no ground of its own round it, walled in by its neighbors: they are simply indoors)
            if (!at.HasValue)
                foreach (var r in TownRooms(b))
                    if (NavMesh.SamplePosition(RoomMiddle(r), out var inside, 1.6f, NavMesh.AllAreas)) { at = inside.position; break; }
            if (!at.HasValue) return false;
            bool first = _townFirst; _townFirst = false;
            _farHoldAt = -100f;
            _pos = at.Value; _offStreet = false; _town = b; _route = null; _leaving = false; _townLeaving = false; _station = null; _following = null;
            var mid = PlanDoc.World(b.x, b.y, _pos.y);
            if (FlatDistance(mid, _pos) > 0.1f) _yaw = Quaternion.LookRotation(Flat(mid - _pos)).eulerAngles.y;
            _potterAt = Time.time + (first ? UnityEngine.Random.Range(20f, 60f) : 1.5f) / Hurry;
            Debug.Log($"[People] {Name} {(first ? "is" : "arrives")} {TownWhere(_pos)}");
            return true;
        }

        /// <summary>They walk out before the building and away, out of sight (to the street, or another building).</summary>
        void TownLeave()
        {
            var step = TownStep(_town);
            if (!step.HasValue || FlatDistance(step.Value, _pos) < 0.5f || !RouteWhole(step.Value, out _)) { TownGone(); return; }
            _goingTo = null; _errand = "off into the town"; _lookAfter = null; _station = null; _following = null;
            _townLeaving = true;
        }

        void TownGone()
        {
            if (Testing || Engaged) Debug.Log($"[People] {Name} has left {(_town != null ? Opened.NameOf(_town) : "the town")}");
            _route = null; _townLeaving = false; _town = null; _offStreet = true;
            _townDueAt = 0; FarHold();      // (and on from the doorstep on foot, wherever the day has them next)
        }

        /// <summary>The part of the day that is in the town. True: the day is seen to (they are there, on the way there,
        /// or leaving); false: the street's day goes on as for anyone.</summary>
        bool TownDay(bool work, int t, Hours h)
        {
            var want = TownWanted(work);
            if (_town != null)
            {
                TownLocks();
                var still = TownOf("town:" + _town.id);
                if (still == null) { TownGone(); _townDueAt = 0; return true; }      // (closed up again, or pulled down)
                _town = still;
                if (want != null && want.id == _town.id) { TownAbout(work, t, h); return true; }
                if (Busy) return true;
                TownLeave();
                return true;
            }
            if (want == null || !_offStreet) return false;      // (on the street: the day walks them off it first)
            if (Time.time < _townDueAt) return true;
            // on foot over the land to its doorstep, from wherever they are (the street's end, another doorstep, a station)
            var door = TownStep(want);
            if (!_townFirst && !FarFailed && door.HasValue && FlatDistance(door.Value, _pos) > 3f && FarBegin(door.Value, Opened.NameOf(want), () => { _offStreet = true; FarHold(); })) return true;
            TownArrive(want, work, t, h);
            return true;
        }

        /// <summary>Being there: nobody stands on one spot all day.</summary>
        void TownAbout(bool work, int t, Hours h)
        {
            if (Busy) { _potterAt = Mathf.Max(_potterAt, Time.time + 20f); return; }
            bool night = !work && Night(t, h);
            if (night)
            {
                if (_bedDone) return;
                _bedDone = true;
                var bed = TownSpot(_town, false, true);
                if (bed.HasValue && FlatDistance(bed.Value, _pos) > 1.5f && RouteWhole(bed.Value, out _)) { _goingTo = null; _errand = "to bed"; _lookAfter = null; }
                return;
            }
            if (Testing && !PeopleTesting) return;
            if (_potterAt <= 0) _potterAt = Time.time + UnityEngine.Random.Range(20f, 60f) / Hurry;
            if (Time.time < _potterAt) return;
            if (!work && UnityEngine.Random.value < 0.06f && CoastDue(t, h)) { CoastOut(); return; }
            if (!work && UnityEngine.Random.value < 0.14f && RideDue(t, h, out var trip)) { RideOut(trip); return; }
            var at = TownSpot(_town, work, false);
            if (!at.HasValue || !RouteWhole(at.Value, out float len)) { _potterAt = Time.time + 20f / Hurry; return; }
            bool outdoors = work && (who.job == NpcDoc.Jobs.Outdoors || who.job == NpcDoc.Jobs.Rounds);
            _goingTo = null; _errand = work ? Title : "about the house"; _station = null; _following = null;
            // (out of doors they stand looking out from the building, not at its wall)
            _lookAfter = outdoors ? at.Value + Flat(at.Value - PlanDoc.World(_town.x, _town.y, at.Value.y)).normalized * 8f : (Vector3?)null;
            float stay = outdoors ? UnityEngine.Random.Range(25f, 70f) : work ? UnityEngine.Random.Range(40f, 120f) : UnityEngine.Random.Range(90f, 240f);
            _potterAt = Time.time + len / Pace + stay / Hurry;
        }
    }
}
