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

        static readonly System.Text.RegularExpressions.Regex HouseSeat = new System.Text.RegularExpressions.Regex("Chair|Stool|Armchair|Beanbag|Toilet", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        static readonly Dictionary<Mesh, Vector3[]> _points = new Dictionary<Mesh, Vector3[]>();
        static readonly Dictionary<Mesh, int[]> _tris = new Dictionary<Mesh, int[]>();

        /// <summary>What a thing's shape says about sitting on it, in its own space.</summary>
        public struct Shape
        {
            public bool ok, hasBack;
            public Vector3 lo, hi, seat;      // its box; the middle of the seat's surface
            public Vector3 front;             // the way a sitter faces (away from the back), if it has one
            public float halfWidth;           // of the seat, across
        }

        /// <summary>
        /// Reads a seat off a thing's shape. The seat is the broad surface facing up at sitting height (found from the
        /// faces that point up, so a back that leans over it, a lumbar cushion or a headrest isn't taken for it). The back
        /// is whatever stands well above the seat: the sitter faces away from where most of that is (arms either side
        /// cancel out). Nothing standing above the seat on one side (a stool, an ottoman): no back.
        /// </summary>
        public static Shape Read(Transform t)
        {
            var sh = new Shape();
            var pts = new List<Vector3>();
            var ups = new List<Vector3>();      // the corners of faces that point up, three at a time
            var upArea = new List<float>();     // and each face's area
            foreach (var mf in t.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = mf.sharedMesh;
                if (mesh == null || !mesh.isReadable) continue;
                if (!_points.TryGetValue(mesh, out var vs)) { _points[mesh] = vs = mesh.vertices; _tris[mesh] = mesh.triangles; }
                var tr = _tris[mesh];
                var m = t.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                int first = pts.Count;
                for (int i = 0; i < vs.Length; i++) pts.Add(m.MultiplyPoint3x4(vs[i]));
                for (int i = 0; i + 2 < tr.Length; i += 3)
                {
                    Vector3 a = pts[first + tr[i]], b = pts[first + tr[i + 1]], d = pts[first + tr[i + 2]];
                    var n = Vector3.Cross(b - a, d - a);
                    float area = n.magnitude * 0.5f;
                    if (area < 1e-8f || n.y / (area * 2f) < 0.75f) continue;
                    ups.Add(a); ups.Add(b); ups.Add(d); upArea.Add(area);
                }
            }
            if (pts.Count == 0) return sh;
            Vector3 lo = pts[0], hi = pts[0];
            foreach (var q in pts) { lo = Vector3.Min(lo, q); hi = Vector3.Max(hi, q); }
            sh.lo = lo; sh.hi = hi; sh.ok = true;
            Vector3 c = (lo + hi) / 2, ext = (hi - lo) / 2;

            // the seat's height: where most of the upward-facing surface is, between knee and hip height (lower
            // for cushions and beanbags), counted in slices 4 cm thick
            float height = hi.y - lo.y;
            float from = lo.y + Mathf.Min(0.26f, height * 0.3f), to = lo.y + Mathf.Min(0.95f, height + 0.01f);
            const float Slice = 0.04f;
            var counts = new Dictionary<int, float>();
            for (int i = 0; i < upArea.Count; i++)
            {
                var q = (ups[i * 3] + ups[i * 3 + 1] + ups[i * 3 + 2]) / 3f;
                if (q.y < from || q.y > to) continue;
                int k = Mathf.FloorToInt((q.y - lo.y) / Slice);
                counts[k] = (counts.TryGetValue(k, out var n0) ? n0 : 0) + upArea[i];
            }
            float seatY;
            if (counts.Count > 0)
            {
                // the lowest height with a broad surface (at least 35% of the broadest: a table top or the top of a
                // back may be broader than the seat below it, and the seat is still the one to sit on)
                float most = 0;
                var both = new Dictionary<int, float>();
                foreach (var kv in counts)
                {
                    float n = kv.Value + (counts.TryGetValue(kv.Key + 1, out var up1) ? up1 : 0);      // a cushion's curve spans two slices
                    both[kv.Key] = n;
                    most = Mathf.Max(most, n);
                }
                int best = int.MaxValue;
                foreach (var kv in both) if (kv.Value >= most * 0.35f && kv.Value > 0.02f && kv.Key < best) best = kv.Key;
                if (best == int.MaxValue) foreach (var kv in both) if (kv.Value >= most * 0.999f) best = kv.Key;
                seatY = lo.y + (best + 1.5f) * Slice;
                // the top of the cushion there
                float top = float.MinValue;
                foreach (var q in ups) if (q.y >= lo.y + best * Slice && q.y <= lo.y + (best + 2) * Slice) top = Mathf.Max(top, q.y);
                if (top > float.MinValue) seatY = top;
            }
            else seatY = lo.y + Mathf.Min(height * 0.45f, 0.45f);

            // the seat's middle: the upward-facing surface at that height
            Vector3 sum = Vector3.zero; int cnt = 0;
            float sMinX = float.MaxValue, sMaxX = float.MinValue, sMinZ = float.MaxValue, sMaxZ = float.MinValue;
            foreach (var q in ups)
            {
                if (Mathf.Abs(q.y - seatY) > 0.07f) continue;
                sum += q; cnt++;
                sMinX = Mathf.Min(sMinX, q.x); sMaxX = Mathf.Max(sMaxX, q.x); sMinZ = Mathf.Min(sMinZ, q.z); sMaxZ = Mathf.Max(sMaxZ, q.z);
            }
            Vector3 mid = cnt > 0 ? new Vector3((sMinX + sMaxX) / 2, seatY, (sMinZ + sMaxZ) / 2) : new Vector3(c.x, seatY, c.z);

            // the back: where what stands well above the seat is, relative to the seat's middle
            // (counted by the ground it covers, in 5 cm squares, so a carved arm with a thousand points weighs no more
            // than a plain back rail)
            Vector3 high = Vector3.zero, highByPoint = Vector3.zero; int highN = 0, highPts = 0;
            var covered = new HashSet<long>();
            foreach (var q in pts)
            {
                if (q.y < seatY + 0.18f) continue;
                highPts++;
                highByPoint += new Vector3(q.x - mid.x, 0, q.z - mid.z);
                long cell = ((long)Mathf.FloorToInt(q.x / 0.05f) << 32) ^ (uint)Mathf.FloorToInt(q.z / 0.05f);
                if (!covered.Add(cell)) continue;
                high += new Vector3(q.x - mid.x, 0, q.z - mid.z); highN++;
            }
            sh.hasBack = false;
            if (highPts > pts.Count * 0.02f && highN > 0 && hi.y - seatY > 0.22f)
            {
                high /= highN; highByPoint /= highPts;
                float least = Mathf.Min(ext.x, ext.z);
                bool byGround = high.magnitude > Mathf.Max(0.04f, least * 0.12f) && Vector3.Dot(high, highByPoint) > 0;
                bool byPoint = highByPoint.magnitude > Mathf.Max(0.05f, least * 0.22f);
                if (byGround || byPoint)
                {
                    // which side it is on: measured against the size that way, as a long sofa's ends are never quite alike
                    var w = byGround ? high : highByPoint;
                    float wx = Mathf.Abs(w.x) / Mathf.Max(0.05f, ext.x), wz = Mathf.Abs(w.z) / Mathf.Max(0.05f, ext.z);
                    // (and the back of something long is along a long side, never across an end)
                    if (ext.x > 0.8f && ext.x > ext.z * 1.6f) wx = 0; else if (ext.z > 0.8f && ext.z > ext.x * 1.6f) wz = 0;
                    sh.hasBack = true;
                    sh.front = wx > wz ? new Vector3(-Mathf.Sign(w.x), 0, 0) : new Vector3(0, 0, -Mathf.Sign(w.z));
                }
            }
            if (sh.hasBack)
            {
                // sit back in the seat: hips a little in front of where the back comes down to the seat
                Vector3 f = sh.front, side = new Vector3(Mathf.Abs(f.z), 0, Mathf.Abs(f.x));
                float backFace = float.MinValue;      // how far forward (along f) the back reaches at lumbar height
                foreach (var q in pts)
                {
                    if (q.y < seatY + 0.15f || q.y > seatY + 0.45f) continue;
                    if (Mathf.Abs(Vector3.Dot(q - mid, side)) > 0.2f) continue;
                    float along = Vector3.Dot(q - mid, f);
                    if (along < 0.05f) backFace = Mathf.Max(backFace, along);
                }
                float frontEdge = Mathf.Abs(Vector3.Dot(f, new Vector3(sMaxX - sMinX, 0, sMaxZ - sMinZ))) / 2f;
                if (cnt == 0) frontEdge = Mathf.Abs(Vector3.Dot(f, ext));
                float hips = backFace > float.MinValue ? backFace + 0.2f : 0f;
                hips = Mathf.Clamp(hips, -frontEdge * 0.5f, Mathf.Max(0f, frontEdge - 0.24f));      // (knees still clear the front edge)
                mid += f * hips;
                sh.halfWidth = Mathf.Abs(Vector3.Dot(side, new Vector3(sMaxX - sMinX, 0, sMaxZ - sMinZ))) / 2f;
            }
            else sh.halfWidth = Mathf.Max(sMaxX - sMinX, sMaxZ - sMinZ) / 2f;
            if (cnt == 0) sh.halfWidth = Mathf.Max(ext.x, ext.z);
            sh.seat = mid;
            return sh;
        }

        /// <summary>
        /// Where to sit on a thing, read from its shape (see Read): in the seat, facing away from its back. On something
        /// wide (a sofa, a bench, a bed) they sit where they looked along it. With no back (a stool, an ottoman) they
        /// keep the way they were facing.
        /// </summary>
        static bool OnPlaced(Together.Build.Placed placed, Vector3 looked, float playerYaw, out Vector3 point, out float yaw)
        {
            var t = placed.transform;
            point = looked;
            yaw = playerYaw;
            var sh = Read(t);
            if (!sh.ok)
            {
                var wb = placed.Bounds;
                point = new Vector3(wb.center.x, wb.min.y + Mathf.Min(wb.size.y * 0.45f, 0.45f), wb.center.z);
                return true;
            }
            Vector3 spot = sh.seat;
            var local = t.InverseTransformPoint(looked);
            if (sh.hasBack)
            {
                Vector3 side = new Vector3(Mathf.Abs(sh.front.z), 0, Mathf.Abs(sh.front.x));
                if (sh.halfWidth > 0.6f) spot += side * Mathf.Clamp(Vector3.Dot(local - sh.seat, side), -(sh.halfWidth - 0.38f), sh.halfWidth - 0.38f);
                var wf = t.TransformDirection(sh.front);
                yaw = Mathf.Atan2(wf.x, wf.z) * Mathf.Rad2Deg;
            }
            else if (sh.halfWidth > 0.6f)
            {
                Vector3 ext = (sh.hi - sh.lo) / 2;
                Vector3 side = ext.x >= ext.z ? Vector3.right : Vector3.forward;
                float half = Mathf.Abs(Vector3.Dot(side, ext));
                spot += side * Mathf.Clamp(Vector3.Dot(local - sh.seat, side), -(half - 0.3f), half - 0.3f);
            }
            point = t.TransformPoint(spot);
            Debug.Log($"[Seats] {(string.IsNullOrEmpty(placed.catalogueId) ? placed.name : placed.catalogueId)}: seat {sh.seat.y - sh.lo.y:0.00} m up of {sh.hi.y - sh.lo.y:0.00}, {(sh.hasBack ? "back found" : "no back")}, facing {yaw:0}");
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
            // the house's own chairs and stools (several pieces grouped as one thing): the same, if their shapes can be read
            if (placed != null && placed.IsHouseFurniture && HouseSeat.IsMatch(placed.name) && Read(placed.transform).ok) return OnPlaced(placed, hit.point, playerYaw, out point, out yaw);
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
