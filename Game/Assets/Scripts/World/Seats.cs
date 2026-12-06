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

        static readonly string[] Spots = { "BarStool", "DeskChair", "DressingStool", "Balcony_Stool", "Bath_Stool", "Beanbag", "Toilet" };

        // ------------------------------------------------------------------ things placed from the build catalogue

        static Dictionary<string, string> _categories;
        static readonly System.Text.RegularExpressions.Regex Sittable = new System.Text.RegularExpressions.Regex(
            "toilet|bench|chair|sofa|stool|swing_seat|day_?bed|futon|hammock|ottoman|pouf|beanbag|cushion|^bed_|bed_frame|gothicbed|patio_set|picnic|street_seating|hot_tub");

        /// <summary>Whether this catalogue thing is something to sit on: everything under Seating, and toilets, benches,
        /// beds and the like from the other categories.</summary>
        public static bool CanSitOn(string catalogueId)
        {
            if (string.IsNullOrEmpty(catalogueId) || catalogueId.StartsWith("clone:")) return false;
            int at = catalogueId.IndexOf('@');
            string id = at < 0 ? catalogueId : catalogueId.Substring(0, at);
            if (_categories == null)
            {
                _categories = new Dictionary<string, string>();
                var text = Resources.Load<TextAsset>("catalogue");
                if (text != null)
                    foreach (var it in (Newtonsoft.Json.Linq.JArray)Newtonsoft.Json.Linq.JObject.Parse(text.text)["items"])
                        _categories[(string)it["id"]] = (string)it["cat"];
            }
            return (_categories.TryGetValue(id, out var cat) && cat == "seating") || Sittable.IsMatch(id);
        }

        static readonly Dictionary<Mesh, Vector3[]> _points = new Dictionary<Mesh, Vector3[]>();

        /// <summary>
        /// Where to sit on a placed thing, read from its shape. The back is whichever side stands tallest (a chair's back,
        /// a toilet's cistern); the sitter faces away from it, hips a little in from the front edge, at the height of
        /// whatever is really there. On something wide (a sofa, a bench) they sit where they looked. With no back (a
        /// stool, an ottoman) they keep the way they were facing.
        /// </summary>
        static bool OnPlaced(Together.Build.Placed placed, Vector3 looked, float playerYaw, out Vector3 point, out float yaw)
        {
            var t = placed.transform;
            var pts = new List<Vector3>();
            foreach (var mf in placed.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = mf.sharedMesh;
                if (mesh == null || !mesh.isReadable) continue;
                if (!_points.TryGetValue(mesh, out var vs)) _points[mesh] = vs = mesh.vertices;
                var m = t.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                foreach (var v in vs) pts.Add(m.MultiplyPoint3x4(v));
            }
            point = looked;
            yaw = playerYaw;
            if (pts.Count == 0)
            {
                var wb = placed.Bounds;
                point = new Vector3(wb.center.x, wb.min.y + Mathf.Min(wb.size.y * 0.45f, 0.45f), wb.center.z);
                return true;
            }
            Vector3 lo = pts[0], hi = pts[0];
            foreach (var q in pts) { lo = Vector3.Min(lo, q); hi = Vector3.Max(hi, q); }
            Vector3 c = (lo + hi) / 2, ext = (hi - lo) / 2;

            // how tall each of the four sides stands, in the middle half of that side (so arms don't count as a back)
            var dirs = new[] { Vector3.forward, Vector3.back, Vector3.right, Vector3.left };
            var tall = new float[4];
            for (int i = 0; i < 4; i++) tall[i] = lo.y;
            float middle = lo.y;
            foreach (var q in pts)
            {
                float rx = ext.x > 0.001f ? (q.x - c.x) / ext.x : 0, rz = ext.z > 0.001f ? (q.z - c.z) / ext.z : 0;
                if (Mathf.Abs(rx) < 0.5f && rz > 0.6f) tall[0] = Mathf.Max(tall[0], q.y);
                if (Mathf.Abs(rx) < 0.5f && rz < -0.6f) tall[1] = Mathf.Max(tall[1], q.y);
                if (Mathf.Abs(rz) < 0.5f && rx > 0.6f) tall[2] = Mathf.Max(tall[2], q.y);
                if (Mathf.Abs(rz) < 0.5f && rx < -0.6f) tall[3] = Mathf.Max(tall[3], q.y);
                if (Mathf.Abs(rx) < 0.3f && Mathf.Abs(rz) < 0.3f) middle = Mathf.Max(middle, q.y);
            }
            int back = 0;
            for (int i = 1; i < 4; i++) if (tall[i] > tall[back]) back = i;
            float second = lo.y;
            for (int i = 0; i < 4; i++) if (i != back) second = Mathf.Max(second, tall[i]);
            bool hasBack = tall[back] - second > 0.12f;

            Vector3 spot = c;
            if (hasBack)
            {
                Vector3 f = -dirs[back];
                Vector3 s = new Vector3(Mathf.Abs(f.z), 0, Mathf.Abs(f.x));
                float halfDepth = Mathf.Abs(Vector3.Dot(f, ext)), halfWidth = Mathf.Abs(Vector3.Dot(s, ext));
                float along = halfWidth > 0.6f ? Mathf.Clamp(Vector3.Dot(t.InverseTransformPoint(looked) - c, s), -(halfWidth - 0.38f), halfWidth - 0.38f) : 0f;
                spot = c + s * along + f * (halfDepth - Mathf.Min(halfDepth, 0.3f));
                var wf = t.TransformDirection(f);
                yaw = Mathf.Atan2(wf.x, wf.z) * Mathf.Rad2Deg;
            }
            else
            {
                // no back: on something long, sit where they looked along it
                Vector3 s = ext.x >= ext.z ? Vector3.right : Vector3.forward;
                float half = Mathf.Abs(Vector3.Dot(s, ext));
                if (half > 0.6f) spot = c + s * Mathf.Clamp(Vector3.Dot(t.InverseTransformPoint(looked) - c, s), -(half - 0.3f), half - 0.3f);
            }

            // the height of what is under them there: the top of the shape in a hand's width round the spot (not a
            // head-high back that leans over it)
            float y = float.MinValue, cap = lo.y + 1.1f;
            foreach (float radius in new[] { 0.12f, 0.25f })
            {
                foreach (var q in pts)
                {
                    float dx = q.x - spot.x, dz = q.z - spot.z;
                    if (dx * dx + dz * dz < radius * radius && q.y <= cap) y = Mathf.Max(y, q.y);
                }
                if (y > float.MinValue) break;
            }
            if (y == float.MinValue) y = lo.y + Mathf.Min((hi.y - lo.y) * 0.45f, 0.45f);
            point = t.TransformPoint(new Vector3(spot.x, y, spot.z));
            Debug.Log($"[Seats] {placed.catalogueId}: seat {y - lo.y:0.00} m up, {(hasBack ? "back found" : "no back")}, facing {yaw:0}");
            return true;
        }

        /// <summary>True if what was looked at can be sat on. point = where the seat's surface is under the sitter;
        /// yaw = the way they face.</summary>
        public static bool TryFind(RaycastHit hit, Vector3 playerPos, float playerYaw, out Vector3 point, out float yaw)
        {
            point = hit.point;
            yaw = playerYaw;
            string n = hit.collider.name;
            var placed = hit.collider.GetComponentInParent<Together.Build.Placed>();
            if (placed != null && CanSitOn(placed.catalogueId)) return OnPlaced(placed, hit.point, playerYaw, out point, out yaw);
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
