using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Cooking;
using Together.World;
using UnityEngine;
using UnityEngine.AI;

namespace Together.Restaurant
{
    /// <summary>
    /// The diners' map of the restaurant: its plot, the building and the pavement in front, drawn from what is solid
    /// there (walls, tables, chairs, the counter; not doors, which open, nor plates and food). It is a map of its own (an
    /// agent type of its own), so the shopkeeper's map of the street, which doesn't know where the chairs are, is never
    /// mixed into it. Drawn again a little after anything there moves.
    /// </summary>
    public class WalkMap
    {
        NavMeshData _data;
        NavMeshDataInstance _inst;
        AsyncOperation _op;
        NavMeshBuildSettings _settings;
        bool _made;
        float _dirtyAt = -1, _asked;
        public bool Ready { get; private set; }
        public Bounds Area { get; private set; }
        public NavMeshQueryFilter Filter;

        public WalkMap()
        {
            _settings = NavMesh.CreateSettings();
            _settings.agentRadius = 0.2f;
            _settings.agentHeight = 1.5f;
            _settings.agentClimb = 0.38f;
            _settings.agentSlope = 45f;
            Filter = new NavMeshQueryFilter { agentTypeID = _settings.agentTypeID, areaMask = NavMesh.AllAreas };
        }

        public void Dirty(float soon = 1.5f) { if (_dirtyAt < 0 || Time.time + soon < _dirtyAt) _dirtyAt = Time.time + soon; }

        public void Drop()
        {
            if (_inst.valid) _inst.Remove();
            _data = null; Ready = false; _op = null; _dirtyAt = -1;
        }

        /// <summary>Call every frame: draws the map when it is due.</summary>
        public void Tick(Site site)
        {
            if (_op != null)
            {
                if (!_op.isDone) return;
                _op = null; Ready = true;
                Debug.Log($"[Restaurant] the diners' map of {site?.name} is drawn ({(Time.realtimeSinceStartup - _asked) * 1000f:0} ms)");
                return;
            }
            if (site == null) return;
            if (!_made) { _made = true; Dirty(0.2f); }
            if (_dirtyAt < 0 || Time.time < _dirtyAt) return;
            _dirtyAt = -1;
            Draw(site);
        }

        /// <summary>Draws it now and waits for nothing (tests).</summary>
        public void DrawNow(Site site)
        {
            var (sources, bounds) = Gather(site);
            if (_data == null) _data = new NavMeshData(_settings.agentTypeID);
            if (!_inst.valid) _inst = NavMesh.AddNavMeshData(_data);
            NavMeshBuilder.UpdateNavMeshData(_data, _settings, sources, bounds);
            Area = bounds; Ready = true; _op = null; _dirtyAt = -1;
        }

        void Draw(Site site)
        {
            var (sources, bounds) = Gather(site);
            if (_data == null) _data = new NavMeshData(_settings.agentTypeID);
            if (!_inst.valid) _inst = NavMesh.AddNavMeshData(_data);
            Area = bounds;
            _asked = Time.realtimeSinceStartup;
            _op = NavMeshBuilder.UpdateNavMeshDataAsync(_data, _settings, sources, bounds);
        }

        (List<NavMeshBuildSource>, Bounds) Gather(Site site)
        {
            var l = site.land;
            Vector3 a = PlanDoc.World(l.x0, l.y0, site.floorY - 1.2f), b = PlanDoc.World(l.x1, l.y1, site.floorY + 3.2f);
            var bounds = new Bounds((a + b) / 2, new Vector3(Mathf.Abs(a.x - b.x), Mathf.Abs(a.y - b.y), Mathf.Abs(a.z - b.z)));
            bounds.Encapsulate(site.street + site.outward * 2.5f + Vector3.up * 0.5f);
            bounds.Expand(new Vector3(3f, 0, 3f));
            var sources = new List<NavMeshBuildSource>();
            foreach (var c in Physics.OverlapBox(bounds.center, bounds.extents, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
            {
                if (c == null || c.isTrigger || c is CharacterController) continue;
                if (c.GetComponentInParent<Door>() != null || c.GetComponentInParent<Diner>() != null || c.GetComponentInParent<Avatars.AvatarBody>() != null) continue;
                var placed = c.GetComponentInParent<Placed>();
                if (placed != null)
                {
                    // plates, pans, food and little things on tables aren't in anyone's way
                    if (placed.GetComponent<Vessel>() != null || placed.GetComponent<FoodItem>() != null) continue;
                    var pb = placed.Bounds;
                    if (Mathf.Max(pb.size.x, pb.size.z) < 0.3f && pb.size.y < 0.5f) continue;
                    if (pb.min.y > site.floorY + 1.6f) continue;      // (a lamp hanging from the ceiling)
                }
                var o = c.GetComponentInParent<Openable>();
                if (o != null && o.Parts.Any(p => p.t != null && c.transform.IsChildOf(p.t))) continue;      // (a cupboard door swings)
                var s = new NavMeshBuildSource { area = 0, component = c, transform = c.transform.localToWorldMatrix };
                if (c is MeshCollider mc && mc.sharedMesh != null)
                {
                    if (mc.sharedMesh.isReadable) { s.shape = NavMeshBuildSourceShape.Mesh; s.sourceObject = mc.sharedMesh; }
                    else { var mb = mc.sharedMesh.bounds; s.shape = NavMeshBuildSourceShape.Box; s.size = mb.size; s.transform = c.transform.localToWorldMatrix * Matrix4x4.Translate(mb.center); }
                }
                else if (c is BoxCollider bc) { s.shape = NavMeshBuildSourceShape.Box; s.size = bc.size; s.transform = c.transform.localToWorldMatrix * Matrix4x4.Translate(bc.center); }
                else if (c is SphereCollider sc) { s.shape = NavMeshBuildSourceShape.Box; s.size = Vector3.one * sc.radius * 2f; s.transform = c.transform.localToWorldMatrix * Matrix4x4.Translate(sc.center); }
                else if (c is CapsuleCollider cc)
                {
                    var size = Vector3.one * cc.radius * 2f; size[cc.direction] = Mathf.Max(cc.height, cc.radius * 2f);
                    s.shape = NavMeshBuildSourceShape.Box; s.size = size; s.transform = c.transform.localToWorldMatrix * Matrix4x4.Translate(cc.center);
                }
                else continue;
                sources.Add(s);
            }
            Together.World.Ground.NavSources(sources, bounds);      // (the ground: its own, World/Ground.cs)
            return (sources, bounds);
        }

        // ------------------------------------------------------------------ asking it the way

        public bool Snap(Vector3 p, out Vector3 on, float reach = 1.5f)
        {
            on = p;
            if (!Ready || !NavMesh.SamplePosition(p, out var hit, reach, Filter)) return false;
            on = hit.position;
            return true;
        }

        /// <summary>The way from one spot to another (corners to walk through), or null.</summary>
        public List<Vector3> Route(Vector3 from, Vector3 to)
        {
            if (!Ready) return null;
            if (!NavMesh.SamplePosition(from, out var a, 2.5f, Filter) || !NavMesh.SamplePosition(to, out var b, 2.5f, Filter)) return null;
            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(a.position, b.position, Filter, path) || path.status == NavMeshPathStatus.PathInvalid || path.corners.Length == 0) return null;
            var list = path.corners.ToList();
            if (Vector3.Distance(list[list.Count - 1], to) < 0.9f && Mathf.Abs(list[list.Count - 1].y - to.y) < 0.5f) list.Add(to);
            return list;
        }
    }
}

