using System;
using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Town;
using Together.World;
using UnityEngine;
using UnityEngine.AI;

namespace Together.AI
{
    /// <summary>
    /// The town's buildings that have been opened up (Town/Opened.cs): each has a map of its own for her feet (its floors,
    /// stairs and doorways, and the ground round it a few steps out), drawn again whenever it is opened, closed or changed
    /// inside. Out in the town she goes by the streets to the step before one of its doors, then by its map to the room;
    /// and out again the same way. Its rooms are places she knows by name.
    /// </summary>
    public partial class AiAgent
    {
        readonly Dictionary<string, NavMeshDataInstance> _openNav = new Dictionary<string, NavMeshDataInstance>();
        bool _openHooked, _openStale = true;

        void OpenedHook()
        {
            if (_openHooked) return; _openHooked = true;
            Town.Town.OpenedChanged += () => { if (this == null) return; _openStale = true; _named.Clear(); _navDirtyAt = Mathf.Max(_navDirtyAt, Time.time + 1f); };
        }

        /// <summary>Draws the opened buildings' maps again if anything about them changed.</summary>
        void OpenedNav()
        {
            OpenedHook();
            if (!_openStale || !Town.Town.Ready || Town.Town.One == null) return;
            _openStale = false;
            foreach (var inst in _openNav.Values) if (inst.valid) NavMesh.RemoveNavMeshData(inst);
            _openNav.Clear();
            foreach (var (b, m) in Town.Town.One.OpenedUp())
            {
                try { var data = OpenNav(b, m); if (data != null) _openNav[b.id] = NavMesh.AddNavMeshData(data); }
                catch (Exception e) { Debug.LogWarning($"[AI] couldn't draw a map of {Opened.NameOf(b)}: {e.Message}"); }
            }
        }

        NavMeshData OpenNav(TownPlan.Building b, Opened.Made m)
        {
            var sources = new List<NavMeshBuildSource>();
            if (!OpenNavSources(m, sources, out var round)) return null;
            var settings = NavMesh.GetSettingsByID(0);
            settings.agentRadius = 0.22f; settings.agentHeight = 1.5f; settings.agentClimb = 0.38f; settings.agentSlope = 60f;
            float t0 = Time.realtimeSinceStartup;
            var data = NavMeshBuilder.BuildNavMeshData(settings, sources, round, Vector3.zero, Quaternion.identity);
            Debug.Log($"[AI] drew a map of {Opened.NameOf(b)}: {sources.Count} shapes, {(Time.realtimeSinceStartup - t0) * 1000f:0} ms");
            return data;
        }

        /// <summary>What a map of an opened building is drawn from (its floors, stairs, walls and what stands in it, and the
        /// ground a few steps out from every side), and the box it fills. The street's people draw theirs from the same
        /// (People/Npc.Town.cs). False: nothing of it stands.</summary>
        internal static bool OpenNavSources(Opened.Made m, List<NavMeshBuildSource> sources, out Bounds round)
        {
            round = default;
            if (m == null || m.root == null) return false;
            Bounds box = default; bool any = false;
            void Take(GameObject root)
            {
                if (root == null) return;
                foreach (var c in root.GetComponentsInChildren<Collider>(true))
                {
                    if (c == null || c.isTrigger || !c.enabled) continue;
                    if (c.GetComponentInParent<Door>() != null || c.name.StartsWith("Hatch_", StringComparison.Ordinal)) continue;      // doors open; nobody walks on a ladder
                    if (c.GetComponentInParent<LiftCar>() != null && !c.name.StartsWith("Lift_shaft_wall", StringComparison.Ordinal)) continue;
                    var s = new NavMeshBuildSource { area = 0, component = c, transform = c.transform.localToWorldMatrix };
                    if (c is MeshCollider mc && mc.sharedMesh != null)
                    {
                        if (mc.sharedMesh.isReadable) { s.shape = NavMeshBuildSourceShape.Mesh; s.sourceObject = mc.sharedMesh; }
                        else { var mb = mc.sharedMesh.bounds; s.shape = NavMeshBuildSourceShape.Box; s.size = mb.size; s.transform = c.transform.localToWorldMatrix * Matrix4x4.Translate(mb.center); }
                    }
                    else if (c is BoxCollider bc) { s.shape = NavMeshBuildSourceShape.Box; s.size = bc.size; s.transform = c.transform.localToWorldMatrix * Matrix4x4.Translate(bc.center); }
                    else continue;
                    sources.Add(s);
                    if (!any) { box = c.bounds; any = true; } else box.Encapsulate(c.bounds);
                }
            }
            Take(m.root);
            if (m.root.transform.parent != null) foreach (Transform t in m.root.transform.parent) if (t.gameObject != m.root && t.GetComponentInChildren<Collider>() != null) Take(t.gameObject);      // (its outside walls round it, and its roof)
            var own = m.root.transform.parent != null ? m.root.transform.parent.GetComponents<Collider>() : new Collider[0];
            foreach (var c in own) if (c != null && c.enabled && !c.isTrigger && c is BoxCollider bc) { sources.Add(new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Box, size = bc.size, transform = c.transform.localToWorldMatrix * Matrix4x4.Translate(bc.center), area = 0, component = c }); if (!any) { box = c.bounds; any = true; } else box.Encapsulate(c.bounds); }
            if (!any) return false;
            // the ground round it, a few steps out from every side: where the town's own way meets its doors
            round = box; round.Expand(new Vector3(9f, 4f, 9f));
            var ground = new Bounds(new Vector3(round.center.x, box.min.y, round.center.z), new Vector3(round.size.x, 8f, round.size.z));
            Ground.NavSources(sources, ground);
            round.Encapsulate(ground);
            return true;
        }

        /// <summary>The opened building a spot is in (in one of its rooms), or null.</summary>
        static TownPlan.Building OpenedAt(Vector3 w)
        {
            var r = HousePlan.At(w); if (r == null || r.house == null || !r.house.StartsWith("town:", StringComparison.Ordinal) || Town.Town.One == null) return null;
            string id = r.house.Substring(5); int slash = id.IndexOf('/'); if (slash >= 0) id = id.Substring(0, slash);
            return Town.Town.One.Plan.buildings.FirstOrDefault(x => x.id == id && x.Open);
        }

        /// <summary>From a spot inside an opened building out to the ground before one of its doors, the one that suits
        /// going on towards `toward`: the corners (from inside to the step), and the step. False: no way out.</summary>
        static bool WayOut(TownPlan.Building b, Vector3 inside, Vector3 toward, out Vector3 step, out List<Vector3> corners)
        {
            step = default; corners = null;
            if (!NavMesh.SamplePosition(inside, out var a, 1.6f, NavMesh.AllAreas)) return false;
            // the ground just outside every side, every couple of metres, nearest the way on first
            var c = b.Centre; Vector2 o = b.Out, s = new Vector2(-o.y, o.x); var spots = new List<Vector2>();
            foreach (var (n, half, along) in new[] { (o, b.D / 2, b.W / 2), (-o, b.D / 2, b.W / 2), (s, b.W / 2, b.D / 2), (-s, b.W / 2, b.D / 2) })
            {
                var side = new Vector2(-n.y, n.x);
                for (float u = -along + 0.8f; u <= along - 0.8f; u += 1.5f) spots.Add(c + n * (half + 1.4f) + side * u);
            }
            var tp = PlanDoc.Plan(toward); var path = new NavMeshPath();
            foreach (var p in spots.OrderBy(p => (p - tp).magnitude + (p - c).magnitude * 0.2f).Take(40))
            {
                var w = TownAt(p);
                if (!NavMesh.SamplePosition(w, out var z, 1.2f, NavMesh.AllAreas)) continue;
                if (!NavMesh.CalculatePath(a.position, z.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                corners = path.corners.ToList(); step = z.position; return true;
            }
            return false;
        }

        /// <summary>The rooms of the opened buildings, and the buildings themselves, as places to go.</summary>
        static IEnumerable<Target> OpenedTargets()
        {
            if (Town.Town.One == null || Town.Town.One.Plan == null) yield break;
            foreach (var b in Town.Town.One.Plan.buildings)
            {
                if (!b.Open) continue;
                string name = Opened.NameOf(b), low = name.ToLowerInvariant();
                var front = b.Centre + b.Out * (b.D / 2 + 1.4f);
                yield return new Target { name = name, kind = "place", point = TownAt(front), alias = low + " building house" };
                foreach (var key in new[] { "town:" + b.id }.Concat(Enumerable.Range(0, 8).Select(i => $"town:{b.id}/{i}")))
                    foreach (var r in HousePlan.RoomsOf(key))
                        yield return new Target { name = $"{r.name} in {name}", kind = "place", point = r.Point(0.5f, (r.turned ? r.local.min.y : r.Floor) + 0.05f, 0.5f), alias = (r.name + " " + low).ToLowerInvariant() };
            }
        }
    }
}
