using System.Collections.Generic;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// Works out where and which way someone sits when they press E on a piece of furniture: the sofa (any part of
    /// it), the bed, the balcony bench, chairs and stools. Sofas, beds and benches are sat on at the front edge,
    /// facing out; chairs at the table face the table; stools keep the way the person was facing.
    /// </summary>
    public static class Seats
    {
        const float FromEdge = 0.26f;       // hips this far in from the front edge, so the knees clear it

        static Dictionary<string, Renderer> _byName;

        static Renderer Find(string name)
        {
            if (_byName == null)
            {
                _byName = new Dictionary<string, Renderer>();
                foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                    if (!_byName.ContainsKey(r.name)) _byName[r.name] = r;
            }
            return _byName.TryGetValue(name, out var found) && found != null ? found : null;
        }

        static List<Renderer> Numbered(string prefix)
        {
            var list = new List<Renderer>();
            for (int i = 1; i < 40; i++)
            {
                var r = Find(prefix + i);
                if (r == null) break;
                list.Add(r);
            }
            return list;
        }

        static readonly string[] Spots = { "BarStool", "DeskChair", "DressingStool", "Balcony_Stool", "Bath_Stool", "Beanbag" };

        /// <summary>True if what was looked at can be sat on. point = where the seat's surface is under the sitter;
        /// yaw = the way they face.</summary>
        public static bool TryFind(RaycastHit hit, Vector3 playerPos, float playerYaw, out Vector3 point, out float yaw)
        {
            point = hit.point;
            yaw = playerYaw;
            string n = hit.collider.name;
            if (n.StartsWith("Sofa_") || n.StartsWith("ThrowPillow")) return Sofa(hit.point, out point, out yaw);
            if (n.StartsWith("Bed_")) return Edge(Find("Bed_Mattress"), hit.point, playerPos, out point, out yaw);
            if (n.StartsWith("Balcony_Bench") || n.StartsWith("Balcony_Pillow")) return Edge(Find("Balcony_BenchCushion"), hit.point, playerPos, out point, out yaw);
            var own = hit.collider.GetComponent<Renderer>();
            if (own == null) return false;
            if (n.StartsWith("DiningChair"))
            {
                var table = Find("DiningTable");
                point = Top(own.bounds, own.bounds.center);
                if (table != null)
                {
                    Vector3 to = table.bounds.center - own.bounds.center;
                    yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                }
                return true;
            }
            foreach (var s in Spots)
                if (n.StartsWith(s)) { point = Top(own.bounds, own.bounds.center); return true; }
            return false;
        }

        /// <summary>The height of whatever is really there to sit on at this spot.</summary>
        static Vector3 Top(Bounds b, Vector3 at)
        {
            float y = b.max.y;
            var from = new Vector3(at.x, b.max.y + 0.5f, at.z);
            float best = float.MaxValue;
            foreach (var h in Physics.RaycastAll(from, Vector3.down, b.size.y + 0.6f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider is CharacterController || h.distance > best) continue;
                best = h.distance;
                y = h.point.y;
            }
            return new Vector3(at.x, y, at.z);
        }

        static Vector3 Axis(Vector3 v)
        {
            v.y = 0;
            return Mathf.Abs(v.x) >= Mathf.Abs(v.z) ? new Vector3(Mathf.Sign(v.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(v.z));
        }

        static bool InXZ(Bounds b, Vector3 p) => p.x > b.min.x && p.x < b.max.x && p.z > b.min.z && p.z < b.max.z;

        static bool Sofa(Vector3 at, out Vector3 point, out float yaw)
        {
            point = at;
            yaw = 0;
            var seats = Numbered("Sofa_Seat_");
            var backs = Numbered("Sofa_Back_");
            if (seats.Count == 0 || backs.Count == 0) return false;
            Renderer best = null;
            Vector3 bestOut = Vector3.forward;
            float bestD = float.MaxValue;
            foreach (var s in seats)
            {
                // which way this cushion faces: away from the back cushion behind it
                Renderer back = null;
                float bd = float.MaxValue;
                foreach (var k in backs)
                {
                    float d = (k.bounds.center - s.bounds.center).sqrMagnitude;
                    if (d < bd) { bd = d; back = k; }
                }
                Vector3 f = Axis(s.bounds.center - back.bounds.center);
                // a corner cushion has another cushion where the legs would go: sit on the one next to it instead
                Vector3 knees = s.bounds.center + f * (Mathf.Abs(Vector3.Dot(f, s.bounds.extents)) + 0.3f);
                bool corner = false;
                foreach (var o in seats) corner |= o != s && InXZ(o.bounds, knees);
                if (corner) continue;
                float dist = s.bounds.SqrDistance(at);
                if (dist < bestD) { bestD = dist; best = s; bestOut = f; }
            }
            if (best == null) return false;
            point = OnEdge(best.bounds, bestOut, at);
            yaw = Mathf.Atan2(bestOut.x, bestOut.z) * Mathf.Rad2Deg;
            return true;
        }

        /// <summary>Sit on the side of it the person is standing at (bed, bench).</summary>
        static bool Edge(Renderer r, Vector3 at, Vector3 playerPos, out Vector3 point, out float yaw)
        {
            point = at;
            yaw = 0;
            if (r == null) return false;
            var b = r.bounds;
            float outX = Mathf.Max(b.min.x - playerPos.x, playerPos.x - b.max.x);
            float outZ = Mathf.Max(b.min.z - playerPos.z, playerPos.z - b.max.z);
            Vector3 f = outX >= outZ ? new Vector3(Mathf.Sign(playerPos.x - b.center.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(playerPos.z - b.center.z));
            point = OnEdge(b, f, at);
            yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
            return true;
        }

        /// <summary>A spot near the edge of b that faces f, level with where the person looked.</summary>
        static Vector3 OnEdge(Bounds b, Vector3 f, Vector3 at)
        {
            Vector3 side = new Vector3(Mathf.Abs(f.z), 0, Mathf.Abs(f.x));          // along the edge
            float half = Mathf.Abs(Vector3.Dot(side, b.extents));
            float room = Mathf.Max(0f, half - 0.24f);
            float along = Mathf.Clamp(Vector3.Dot(side, at - b.center), -room, room);
            float depth = Mathf.Max(0f, Mathf.Abs(Vector3.Dot(f, b.extents)) - FromEdge);
            Vector3 p = b.center + side * along + f * depth;
            var top = Top(b, p);
            if (top.y > b.max.y + 0.12f || top.y < b.min.y) top.y = b.max.y;     // something lying on it: use the seat itself
            return top;
        }
    }
}
