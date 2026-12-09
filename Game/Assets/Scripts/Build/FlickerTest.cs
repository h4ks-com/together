using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Together.Build
{
    /// <summary>Test (-tg-flickertest): looks through everything that is drawn for two flat surfaces lying in the very
    /// same plane, facing the same way, one over the other. Those are what flicker ("fight") as the view moves, since
    /// neither is in front. Each pair is logged with where it is and how much of it overlaps. Models whose shape
    /// can't be read in the built game are taken as their box when that box is thin (a panel, a rug).</summary>
    public class FlickerTest : MonoBehaviour
    {
        struct Tri { public Vector3 a, b, c, n; public float d; public Renderer r; public bool box; }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false;
            yield return new WaitForSeconds(9f);
            Debug.Log($"[Flicker] flat parts brought out at the start: {Flush.Fixed} ({string.Join("; ", Flush.Said)})");
            // the house's own big furniture that is not where it was built (dragged by hand before hands were stopped from moving it?)
            foreach (var p in Placed.All.Values)
            {
                if (p == null || !p.gameObject.activeInHierarchy || !p.IsHouseFurniture) continue;
                float moved = Vector3.Distance(p.transform.position, p.homePosition), turned = Quaternion.Angle(p.transform.rotation, p.homeRotation);
                if (moved < 0.002f && turned < 0.2f) continue;
                Debug.Log($"[Flicker] moved from where it was built: {p.key} ({p.label}) by {(p.transform.position - p.homePosition)} ({moved:0.000} m), turned {turned:0.0} degrees; too big for hands: {Together.Player.Hands.Fixed(p)}");
            }
            Find(true);
            Debug.Log("[Flicker] done");
        }

        static string PathOf(Transform t)
        {
            var parts = new List<string>();
            for (int i = 0; t != null && i < 4; i++, t = t.parent) parts.Add(t.name);
            parts.Reverse();
            return string.Join("/", parts);
        }

        /// <summary>Finds the pairs. Gives how many square metres (roughly) lie doubled.</summary>
        public static float Find(bool log)
        {
            var tris = new List<Tri>();
            int unread = 0, boxes = 0, renderers = 0;
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy || r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly) continue;
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                var mat = r.sharedMaterial;
                if (mat != null && mat.renderQueue >= 2450 + 501) continue;      // (see-through things are drawn over, they don't fight)
                if (r.transform.root.name.StartsWith("House plot") || r.transform.root.name.StartsWith("Street")) continue;      // (the street has its own test)
                renderers++;
                var mesh = mf.sharedMesh;
                var m = r.transform.localToWorldMatrix;
                if (mesh.isReadable)
                {
                    var v = mesh.vertices;
                    for (int s = 0; s < mesh.subMeshCount; s++)
                    {
                        if (mesh.GetTopology(s) != MeshTopology.Triangles) continue;
                        var t = mesh.GetTriangles(s);
                        for (int i = 0; i + 2 < t.Length; i += 3)
                        {
                            Vector3 a = m.MultiplyPoint3x4(v[t[i]]), b = m.MultiplyPoint3x4(v[t[i + 1]]), c = m.MultiplyPoint3x4(v[t[i + 2]]);
                            var n = Vector3.Cross(b - a, c - a);
                            float area = n.magnitude * 0.5f;
                            if (area < 0.02f) continue;
                            n.Normalize();
                            tris.Add(new Tri { a = a, b = b, c = c, n = n, d = Vector3.Dot(n, a), r = r });
                        }
                    }
                    continue;
                }
                unread++;
                // its box, if that is a thin slab standing square to the world: both big faces
                var lb = mesh.bounds;
                var size = Vector3.Scale(lb.size, r.transform.lossyScale);
                size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
                int thin = size.x <= size.y && size.x <= size.z ? 0 : size.y <= size.z ? 1 : 2;
                if (size[thin] > 0.03f || size[(thin + 1) % 3] * size[(thin + 2) % 3] < 0.05f) continue;
                boxes++;
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 P(float u, float w)
                    {
                        var p = lb.center; p[thin] += side * lb.extents[thin];
                        p[(thin + 1) % 3] += u * lb.extents[(thin + 1) % 3];
                        p[(thin + 2) % 3] += w * lb.extents[(thin + 2) % 3];
                        return m.MultiplyPoint3x4(p);
                    }
                    Vector3 p0 = P(-1, -1), p1 = P(1, -1), p2 = P(1, 1), p3 = P(-1, 1);
                    var axis = Vector3.zero; axis[thin] = side;
                    var n = m.MultiplyVector(axis).normalized;
                    tris.Add(new Tri { a = p0, b = p1, c = p2, n = n, d = Vector3.Dot(n, p0), r = r, box = true });
                    tris.Add(new Tri { a = p0, b = p2, c = p3, n = n, d = Vector3.Dot(n, p0), r = r, box = true });
                }
            }

            // same plane: the same facing (to a hundredth) and the same distance (to under a millimetre)
            var buckets = new Dictionary<(int, int, int, int), List<int>>();
            (int, int, int) NKey(Vector3 n) => (Mathf.RoundToInt(n.x * 200), Mathf.RoundToInt(n.y * 200), Mathf.RoundToInt(n.z * 200));
            for (int i = 0; i < tris.Count; i++)
            {
                var k = NKey(tris[i].n);
                var key = (k.Item1, k.Item2, k.Item3, Mathf.RoundToInt(tris[i].d * 1000f));
                if (!buckets.TryGetValue(key, out var list)) buckets[key] = list = new List<int>();
                list.Add(i);
            }
            var pairs = new Dictionary<(int, int), (float area, Vector3 at, float gap, int n)>();
            foreach (var kv in buckets)
            {
                for (int dd = 0; dd <= 1; dd++)
                {
                    List<int> other;
                    if (dd == 0) other = kv.Value;
                    else if (!buckets.TryGetValue((kv.Key.Item1, kv.Key.Item2, kv.Key.Item3, kv.Key.Item4 + 1), out other)) continue;
                    foreach (int i in kv.Value)
                        foreach (int j in other)
                        {
                            if (dd == 0 && j <= i) continue;
                            var A = tris[i]; var B = tris[j];
                            if (A.r == B.r || Vector3.Dot(A.n, B.n) < 0.9995f) continue;
                            if (A.r.sharedMaterial == B.r.sharedMaterial) continue;      // (the same paint in the same plane: nothing to see)
                            float gap = Mathf.Abs(Vector3.Dot(A.n, B.a) - A.d);
                            if (gap > 0.0008f) continue;
                            float over = Overlap(A, B, out var at);
                            if (over <= 0.002f) continue;
                            int ia = A.r.GetInstanceID(), ib = B.r.GetInstanceID();
                            var pk = ia < ib ? (ia, ib) : (ib, ia);
                            pairs.TryGetValue(pk, out var p);
                            pairs[pk] = (p.area + over, p.n == 0 ? at : p.at, Mathf.Max(p.gap, gap), p.n + 1);
                            _names[ia] = A.r; _names[ib] = B.r;
                        }
                }
            }
            // (looking closely at the kitchen's south wall behind the counter: every big face standing there)
            if (log)
            {
                var seen = new Dictionary<string, (float area, float zmin, float zmax)>();
                foreach (var t in tris)
                {
                    var c = (t.a + t.b + t.c) / 3f;
                    if (Mathf.Abs(t.n.z) < 0.99f || c.x > -0.7f || c.x < -5.2f || c.y < 0.9f || c.y > 1.6f || c.z > 0.05f || c.z < -0.45f) continue;
                    string k = PathOf(t.r.transform) + " [" + (t.r.sharedMaterial != null ? t.r.sharedMaterial.name : "-") + "] facing " + (t.n.z > 0 ? "+z" : "-z") + (t.box ? " (box)" : "");
                    seen.TryGetValue(k, out var s);
                    float area = Vector3.Cross(t.b - t.a, t.c - t.a).magnitude * 0.5f;
                    seen[k] = (s.area + area, s.area == 0 ? c.z : Mathf.Min(s.zmin, c.z), s.area == 0 ? c.z : Mathf.Max(s.zmax, c.z));
                }
                foreach (var kv in seen.OrderBy(k => k.Value.zmin)) Debug.Log($"[Flicker] kitchen wall: z {kv.Value.zmin * 1000f:0.0} to {kv.Value.zmax * 1000f:0.0} mm, {kv.Value.area:0.00} m2: {kv.Key}");
                foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                {
                    var b = r.bounds;
                    if (!r.enabled || !r.gameObject.activeInHierarchy || b.center.x > -0.5f || b.center.x < -5.4f || b.center.z < -0.3f || b.center.z > 0.1f || b.size.z > 0.06f) continue;
                    Debug.Log($"[Flicker] kitchen wall, thin thing: {PathOf(r.transform)} [{(r.sharedMaterial != null ? r.sharedMaterial.name : "-")}] {r.GetType().Name} from {b.min} to {b.max}");
                }
            }
            float total = 0;
            foreach (var p in pairs.Values) total += p.area;
            if (log)
            {
                Debug.Log($"[Flicker] {renderers} things drawn, {tris.Count} big flat faces looked at ({unread} models can't be read here; {boxes} of them thin enough to take as a slab); {pairs.Count} pairs lie in the same plane, about {total:0.0} m2 doubled");
                int plots = 0;
                foreach (var kv in pairs.OrderByDescending(p => p.Value.area))
                {
                    var a = _names[kv.Key.Item1]; var b = _names[kv.Key.Item2];
                    if (PathOf(a.transform).StartsWith("House plot") && ++plots > 12) continue;
                    Debug.Log($"[Flicker] {kv.Value.area:0.00} m2 x{kv.Value.n} at {kv.Value.at} (apart {kv.Value.gap * 1000f:0.00} mm): {PathOf(a.transform)} [{(a.sharedMaterial != null ? a.sharedMaterial.name : "-")}]  AND  {PathOf(b.transform)} [{(b.sharedMaterial != null ? b.sharedMaterial.name : "-")}]");
                }
            }
            return total;
        }

        static readonly Dictionary<int, Renderer> _names = new Dictionary<int, Renderer>();

        /// <summary>How much of two triangles in one plane lies over each other (roughly: 0 when they only touch), and a point there.</summary>
        static float Overlap(Tri A, Tri B, out Vector3 at)
        {
            at = default;
            // flatten onto the plane
            var u = Vector3.Cross(A.n, Mathf.Abs(A.n.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            var w = Vector3.Cross(A.n, u);
            Vector2 F(Vector3 p) => new Vector2(Vector3.Dot(p, u), Vector3.Dot(p, w));
            var pa = new[] { F(A.a), F(A.b), F(A.c) };
            var pb = new[] { F(B.a), F(B.b), F(B.c) };
            // clip A by B's edges (B made to wind the same way as the clipping expects)
            var poly = new List<Vector2>(pa);
            float windB = (pb[1].x - pb[0].x) * (pb[2].y - pb[0].y) - (pb[1].y - pb[0].y) * (pb[2].x - pb[0].x);
            for (int e = 0; e < 3 && poly.Count > 0; e++)
            {
                Vector2 e0 = pb[e], e1 = pb[(e + 1) % 3];
                var next = new List<Vector2>();
                float Side(Vector2 p) => ((e1.x - e0.x) * (p.y - e0.y) - (e1.y - e0.y) * (p.x - e0.x)) * Mathf.Sign(windB);
                for (int i = 0; i < poly.Count; i++)
                {
                    Vector2 p = poly[i], q = poly[(i + 1) % poly.Count];
                    float sp = Side(p), sq = Side(q);
                    if (sp >= 0) next.Add(p);
                    if ((sp >= 0) != (sq >= 0)) next.Add(p + (q - p) * (sp / (sp - sq)));
                }
                poly = next;
            }
            if (poly.Count < 3) return 0;
            float area = 0; Vector2 mid = Vector2.zero;
            for (int i = 0; i < poly.Count; i++) { var p = poly[i]; var q = poly[(i + 1) % poly.Count]; area += p.x * q.y - q.x * p.y; mid += p; }
            mid /= poly.Count;
            at = u * mid.x + w * mid.y + A.n * A.d;
            return Mathf.Abs(area) * 0.5f;
        }
    }
}
