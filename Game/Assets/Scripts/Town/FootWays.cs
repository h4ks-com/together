using System.Collections.Generic;
using System.Linq;
using Together.Build;
using UnityEngine;
using UnityEngine.AI;

namespace Together.Town
{
    /// <summary>
    /// The way on foot for showing (the line to a waypoint on the maps), where the town's own ways know nothing: on
    /// the street's land. There it goes round the houses, fences and hedges and through the gates, by a map of the
    /// street of its own. Beyond the street's land the town's streets and bridges take over (TownLand.Route, which
    /// goes round the street's land for this); the two meet at a spot on the street's edge (Exits: the same looking
    /// a companion does to walk out into the town).
    /// The map is drawn from the same shapes as the one the street's people walk by (Npc.StreetShapes), with the big
    /// house and its yard always in it. It is for nobody's feet, and it is kept far under the world (Away): a map put
    /// where it was drawn is found by everybody who asks for the nearest ground to walk on, whatever kind of walker it
    /// was drawn for, and the street's people would have walked by it. It is drawn the first time a way is wanted, and
    /// kept up with the street and the house only while one is.
    /// </summary>
    public static class FootWays
    {
        /// <summary>The ground indoors in the houses on the plots (other people's, and the store): a step there counts
        /// for several, so the way goes through a house only to get into it, or where there is no other way.</summary>
        const int Indoors = 3;
        const float IndoorsCost = 6f;
        /// <summary>Where the map is kept, from where it was drawn.</summary>
        static readonly Vector3 Away = new Vector3(0f, -4096f, 0f);

        static NavMeshQueryFilter _filter;
        static NavMeshData _data;
        static NavMeshDataInstance _inst;
        static AsyncOperation _op;
        static bool _drawn, _hooked, _filtered;
        static float _dirtyAt = -1f, _asked;
        static readonly NavMeshPath _path = new NavMeshPath();

        /// <summary>(A companion's own game has her map, drawn and asked in ways of its own: no second one there.)</summary>
        static bool Never => Together.AI.AiAgent.Instance != null;
        /// <summary>Is there a map of the street to find a way by? (It may be a moment behind the street, being drawn again.)</summary>
        public static bool Ready => _drawn && Street.Doc != null && !Never;
        /// <summary>No map yet, but there will be one: a way that needs it is worth waiting for.</summary>
        public static bool Coming => !_drawn && Street.Doc != null && Street.Root != null && !Never;
        /// <summary>Goes up each time the map has been drawn again: a way worked out before is out of date.</summary>
        public static int Version { get; private set; }
        /// <summary>For checking: how many shapes the map was last drawn from, and how long the gathering of them held
        /// the game up.</summary>
        public static int Shapes { get; private set; }
        public static float GatherMs { get; private set; }

        /// <summary>A way is wanted: the map is drawn if there is none, and kept up from now on (call every frame while one is shown).</summary>
        public static void Want()
        {
            if (Never) return;
            if (!_hooked)
            {
                _hooked = true;
                Street.Changed += Dirty;
                HouseBuilder.Changed += Dirty;
                HouseLayout.Applied += _ => Later(6f);      // (things put down, moved or taken away in the house: once it has been quiet a while)
            }
            if (!_drawn && _op == null && _gathering == null && _dirtyAt < 0) _dirtyAt = Time.unscaledTime;
            Tick();
        }

        /// <summary>The street, a house on it or the big house has changed: the map is drawn again shortly (if anyone wants it).</summary>
        public static void Dirty() => Later(1.5f);
        static void Later(float s) => _dirtyAt = Mathf.Max(_dirtyAt, Time.unscaledTime + s);

        static Npc.Shapes _gathering;
        static void Tick() { using (Hitches.Took("the map for the way on foot")) Ticks(); }
        static void Ticks()
        {
            if (_gathering != null)      // (a little a frame)
            {
                if (_dirtyAt >= 0 || Street.Doc == null || Street.Root == null || BuildMode.Active) { _gathering = null; if (_dirtyAt < 0) _dirtyAt = Time.unscaledTime; }
                else if (_gathering.Go(2f)) { var g = _gathering; _gathering = null; Draw(g); }
                return;
            }
            if (_op != null)
            {
                if (!_op.isDone) return;
                _op = null; _drawn = true; Version++;
                Debug.Log($"[Ways] the map for the way on foot is drawn ({(Time.realtimeSinceStartup - _asked) * 1000f:0} ms)");
                return;
            }
            if (_dirtyAt < 0 || Time.unscaledTime < _dirtyAt || Street.Doc == null || Street.Root == null) return;
            if (BuildMode.Active) return;      // (building: the maps are put away and every change would have it drawn again; once, on coming out)
            if (!Together.World.Ground.NavReady(Npc.StreetBounds())) return;      // (the lawns' shape is being worked out, off to one side: a frame or two more)
            _dirtyAt = -1f;
            _gathering = new Npc.Shapes(true);
        }

        static void Draw(Npc.Shapes g)
        {
            var sources = g.sources; var bounds = g.bounds; int house = g.house, yard = g.yard;
            // indoors in the houses on the plots
            int rooms = 0;
            foreach (var p in Street.Doc.plots)
            {
                var plan = p.shop ? Supermarket.Plan(p) : p.Doc;
                if (plan == null) continue;
                foreach (var r in plan.rooms)
                {
                    if (r.Outdoor) continue;
                    var st = plan.storeys.FirstOrDefault(s => s.id == r.storey);
                    if (st == null) continue;
                    float h = st.h > 0.5f ? st.h : 2.8f;
                    sources.Add(new NavMeshBuildSource
                    {
                        shape = NavMeshBuildSourceShape.ModifierBox, area = Indoors, size = new Vector3(r.x1 - r.x0, h, r.y1 - r.y0),
                        transform = Matrix4x4.Translate(PlanDoc.World((r.x0 + r.x1) / 2, (r.y0 + r.y1) / 2, st.z + h / 2 - 0.3f))
                    });
                    rooms++;
                }
            }
            if (!_filtered)
            {
                _filtered = true;
                _filter = new NavMeshQueryFilter { agentTypeID = 0, areaMask = NavMesh.AllAreas };
                _filter.SetAreaCost(Indoors, IndoorsCost);
            }
            var settings = NavMesh.GetSettingsByID(0);      // (as the street's people's map is drawn: People/Npc.Walk.cs)
            settings.agentRadius = 0.22f;
            settings.agentHeight = 1.5f;
            settings.agentClimb = 0.38f;
            settings.agentSlope = 50f;
            settings.minRegionArea = 5f;      // (no tops of beds and tables, which lead nowhere: only ground and floors)
            if (_data == null) _data = new NavMeshData(settings.agentTypeID);
            if (!_inst.valid) _inst = NavMesh.AddNavMeshData(_data, Away, Quaternion.identity);
            Shapes = sources.Count; GatherMs = g.Longest;
            _asked = Time.realtimeSinceStartup;
            _op = NavMeshBuilder.UpdateNavMeshDataAsync(_data, settings, sources, bounds);
            Debug.Log($"[Ways] drawing the map for the way on foot: {sources.Count} shapes ({house} of the big house, {yard} of its yard, {rooms} rooms of the plots' houses marked indoors), gathered in {g.Whole:0} ms ({g.took}), {GatherMs:0.0} of them in one frame at most");
        }

        // ------------------------------------------------------------------ the street's land

        /// <summary>Is a spot on the street's land (where the street's maps are), not out in the town?</summary>
        public static bool OnStreet(Vector3 w)
        {
            if (Street.Doc == null) return false;
            var e = Street.Doc.Extent(4f); var p = PlanDoc.Plan(w);
            return !(p.x < e.x0 + 0.5f || p.x > e.x1 - 0.5f || p.y < e.y0 + 0.5f || p.y > e.y1 - 0.5f);
        }

        /// <summary>The land the town's ways go round when a way is shown: the street's own, a little in from its edge
        /// (so that the spots just outside it, where the two kinds of way meet, stay open). None with no street.</summary>
        public static PlanDoc.Rect4? Land
        {
            get
            {
                if (Street.Doc == null) return null;
                var e = Street.Doc.Extent(4f);
                return new PlanDoc.Rect4(e.x0 + 2f, e.y0 + 2f, e.x1 - 2f, e.y1 - 2f);
            }
        }

        // ------------------------------------------------------------------ asking the map (it is Away: every ask goes there and comes back)

        /// <summary>The map's nearest spot to a place of the world, within so far of it.</summary>
        public static bool Near(Vector3 w, float within, out Vector3 on)
        {
            if (_drawn && NavMesh.SamplePosition(w + Away, out var h, within, _filter)) { on = h.position - Away; return true; }
            on = w; return false;
        }

        static bool Path(Vector3 a, Vector3 b, NavMeshPath path, out Vector3[] corners, out bool whole)
        {
            corners = null; whole = false;
            if (!NavMesh.CalculatePath(a + Away, b + Away, _filter, path) || path.status == NavMeshPathStatus.PathInvalid) return false;
            corners = path.corners; whole = path.status == NavMeshPathStatus.PathComplete;
            for (int i = 0; i < corners.Length; i++) corners[i] -= Away;
            return corners.Length > 0;
        }

        /// <summary>The spot of the map at a place: where it stands, or the floor or ground under it (somebody up in
        /// the air, a mark on a roof).</summary>
        static bool On(Vector3 w, out Vector3 on)
        {
            if (Near(w, 2.5f, out on)) return true;
            for (float y = w.y - 2.5f; y > StreetDoc.GroundZ - 2.5f; y -= 2.5f)
                if (Near(new Vector3(w.x, y, w.z), 2.5f, out on)) return true;
            return Near(new Vector3(w.x, StreetDoc.GroundZ, w.z), 4f, out on);
        }

        /// <summary>The way along the street's land from one spot to another: its corners, and whether it gets all the
        /// way (if not, it ends as near as the map gets). Null when either spot is nowhere near the map.</summary>
        public static Vector3[] Along(Vector3 from, Vector3 to, out bool whole)
        {
            whole = false;
            if (!Ready || !On(from, out var a) || !On(to, out var b)) return null;
            if (!Path(a, b, _path, out var best, out whole)) best = null;
            if (whole) return best;
            // (standing on something with a wide top of its own, the map's nearest spot may be that top, which leads
            // nowhere: when the way gets nowhere at all, the floor beside it is tried, each side)
            float near = best == null ? float.MaxValue : (best[best.Length - 1] - b).sqrMagnitude;
            if (best != null && ((best[best.Length - 1] - a).sqrMagnitude > 4f || (b - a).sqrMagnitude < 16f)) return best;
            for (int k = 0; k < 4; k++)
            {
                var side = from + Quaternion.Euler(0, k * 90, 0) * Vector3.forward * 1.1f + Vector3.down * 0.6f;
                if (!Near(side, 1.2f, out var s) || (s - a).sqrMagnitude < 0.04f) continue;
                if (!Path(s, b, _path, out var c, out bool w)) continue;
                float d = (c[c.Length - 1] - b).sqrMagnitude;
                if (w || d < near - 1f) { best = c; near = d; whole = w; if (w) break; }
            }
            return best;
        }

        // ------------------------------------------------------------------ where the street's land is left

        /// <summary>A spot on the edge of the street's land that a map reaches: the spot on the map there (on), where it
        /// is on the plan (at), a spot a few steps out in the town beyond it, and the corners of the way to it.</summary>
        public struct Exit { public Vector2 at, beyond; public Vector3 on; public Vector3[] corners; }

        /// <summary>The spots on the edge of the street's land that a map reaches from a spot on it (start: on the map),
        /// those nearest the straight way from there (pi) to somewhere out in the town (po) first. A spot the map does
        /// not reach comes as null, so whoever asks can stop looking for a while. own: by this map (the way shown); not:
        /// by the map people and companions walk by.</summary>
        public static IEnumerable<Exit?> Exits(Vector3 start, Vector2 pi, Vector2 po, bool own)
        {
            if (Street.Doc == null) yield break;
            var e = Street.Doc.Extent(4f);
            var edge = new List<(Vector2 at, Vector2 outwards)>();
            for (float x = e.x0 + 3; x < e.x1 - 2; x += 4) { edge.Add((new Vector2(x, e.y0 + 1.6f), Vector2.down)); edge.Add((new Vector2(x, e.y1 - 1.6f), Vector2.up)); }
            for (float y = e.y0 + 3; y < e.y1 - 2; y += 4) { edge.Add((new Vector2(e.x0 + 1.6f, y), Vector2.left)); edge.Add((new Vector2(e.x1 - 1.6f, y), Vector2.right)); }
            var path = new NavMeshPath();
            foreach (var (at, outwards) in edge.OrderBy(q => (q.at - pi).magnitude + (q.at - po).magnitude))
            {
                var spot = PlanDoc.World(at.x, at.y, StreetDoc.GroundZ);
                Vector3 on; Vector3[] corners;
                if (own)
                {
                    if (!Near(spot, 1.6f, out on) || !Path(start, on, path, out corners, out bool whole) || !whole) { yield return null; continue; }
                }
                else
                {
                    if (!NavMesh.SamplePosition(spot, out var z, 1.6f, NavMesh.AllAreas)) { yield return null; continue; }
                    if (!NavMesh.CalculatePath(start, z.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) { yield return null; continue; }
                    on = z.position; corners = path.corners;
                }
                yield return new Exit { at = at, beyond = at + outwards * 5f, on = on, corners = corners };
            }
        }

        /// <summary>The same, from a place that may be anywhere on the street's land: by this map.</summary>
        public static IEnumerable<Exit?> ExitsFrom(Vector3 place, Vector2 towards)
        {
            if (!Ready || !On(place, out var start)) yield break;
            foreach (var x in Exits(start, PlanDoc.Plan(place), towards, true)) yield return x;
        }
    }
}
