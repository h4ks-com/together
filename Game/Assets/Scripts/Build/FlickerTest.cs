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
        struct Tri { public Vector3 a, b, c, n; public float d; public Renderer r; public Material m; public bool box; public Vector3 lo, hi; }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false;
            yield return new WaitForSeconds(3f);
            // the house she really plays in: her own floor plan, if that is what is showing in her game (read, never written)
            try
            {
                string f = System.IO.Path.Combine(Application.persistentDataPath, "your_house.json");
                if (System.IO.File.Exists(f))
                {
                    var j = Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(f));
                    if (((bool?)j["on"] ?? false) && !HouseBuilder.Yours)
                    {
                        HouseBuilder.Show(PlanDoc.FromJson(j["plan"].ToString()), true);
                        Debug.Log("[Flicker] her own house (from her floor plan) is showing");
                    }
                }
            }
            catch (System.Exception e) { Debug.Log("[Flicker] couldn't show her house: " + e.Message); }
            yield return new WaitForSeconds(6f);
            Flush.All();
            // (where is the sliding door?)
            foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
            {
                if (!t.name.Contains("Balcony_Door") && !t.name.Contains("Curtain_Rod")) continue;
                if (!t.gameObject.scene.IsValid()) continue;
                var rr = t.GetComponent<Renderer>(); var mf2 = t.GetComponent<MeshFilter>();
                var pl = t.GetComponentInParent<Placed>(true);
                Debug.Log($"[Flicker] door: {PathOf(t)} active {t.gameObject.activeSelf}/{t.gameObject.activeInHierarchy} at {t.position} scale {t.lossyScale} renderer {(rr != null ? rr.enabled + " bounds " + rr.bounds.min + ".." + rr.bounds.max : "none")} mesh {(mf2 != null && mf2.sharedMesh != null ? mf2.sharedMesh.name + " v" + mf2.sharedMesh.vertexCount + " readable " + mf2.sharedMesh.isReadable : "none")} placed {(pl != null ? pl.key + " active " + pl.gameObject.activeInHierarchy : "none")} door {t.GetComponent<Together.World.Door>() != null}");
            }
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
            // shapes of the models that can't be read in the built game, written out by the editor (TogetherDump.Meshes)
            var dump = new Dictionary<string, (Vector3[] v, int[][] t)>();
            var wears = new Dictionary<string, string>();
            try
            {
                string f = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", "..", "nettest", "meshes.bin"));
                if (System.IO.File.Exists(f))
                    using (var rd = new System.IO.BinaryReader(System.IO.File.OpenRead(f)))
                        while (true)
                        {
                            string key = rd.ReadString();
                            if (key == "") break;
                            var vv = new Vector3[rd.ReadInt32()];
                            for (int i = 0; i < vv.Length; i++) vv[i] = new Vector3(rd.ReadSingle(), rd.ReadSingle(), rd.ReadSingle());
                            var tt = new int[rd.ReadInt32()][];
                            for (int s = 0; s < tt.Length; s++) { tt[s] = new int[rd.ReadInt32()]; for (int i = 0; i < tt[s].Length; i++) tt[s][i] = rd.ReadInt32(); }
                            dump[key] = (vv, tt);
                        }
                if (System.IO.File.Exists(f))
                    using (var rd = new System.IO.BinaryReader(System.IO.File.OpenRead(f)))
                    {
                        // (skip the shapes again, to the list of which thing wears which)
                        while (true) { string key = rd.ReadString(); if (key == "") break; int nv = rd.ReadInt32(); rd.BaseStream.Seek(nv * 12L, System.IO.SeekOrigin.Current); int ns = rd.ReadInt32(); for (int s = 0; s < ns; s++) { int ni = rd.ReadInt32(); rd.BaseStream.Seek(ni * 4L, System.IO.SeekOrigin.Current); } }
                        int np = rd.ReadInt32();
                        for (int i = 0; i < np; i++) { string a = rd.ReadString(), b = rd.ReadString(); wears[a] = b; }
                    }
            }
            catch (System.Exception e) { Debug.Log("[Flicker] couldn't read the written-out shapes: " + e.Message); }
            int fromDump = 0;
            string Full(Transform t) { string s = t.name; for (t = t.parent; t != null; t = t.parent) s = t.name + "/" + s; return s; }
            var unreadNames = new List<string>();
            int unread = 0, boxes = 0, renderers = 0;
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy || r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly) continue;
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                var mat = r.sharedMaterial;
                var mats = r.sharedMaterials;
                if (r.transform.root.name.StartsWith("House plot")) continue;      // (the other houses of the street: built by the same builder)
                renderers++;
                var mesh = mf.sharedMesh;
                var m = r.transform.localToWorldMatrix;
                (Vector3[] v, int[][] t) known = default;
                bool written = !mesh.isReadable && dump.TryGetValue(mesh.name + "#" + mesh.vertexCount, out known);
                if (!mesh.isReadable && !written && wears.TryGetValue(Full(r.transform), out var worn) && dump.TryGetValue(worn, out known)) written = true;
                if (written) fromDump++;
                if (mesh.isReadable || written)
                {
                    var v = written ? known.v : mesh.vertices;
                    int subs = written ? Mathf.Min(known.t.Length, Mathf.Max(1, mats.Length)) : mesh.subMeshCount;
                    for (int s = 0; s < subs; s++)
                    {
                        if (!written && mesh.GetTopology(s) != MeshTopology.Triangles) continue;
                        var sm = mats.Length > 0 ? mats[Mathf.Min(s, mats.Length - 1)] : null;
                        if (sm != null && sm.renderQueue >= 2450 + 501 && (sm.name.ToLowerInvariant().Contains("glass") || r.bounds.size.sqrMagnitude < 0.05f)) continue;      // (glass and small see-through things: left out)
                        var t = written ? known.t[s] : mesh.GetTriangles(s);
                        for (int i = 0; i + 2 < t.Length; i += 3)
                        {
                            Vector3 a = m.MultiplyPoint3x4(v[t[i]]), b = m.MultiplyPoint3x4(v[t[i + 1]]), c = m.MultiplyPoint3x4(v[t[i + 2]]);
                            var n = Vector3.Cross(b - a, c - a);
                            float area = n.magnitude * 0.5f;
                            if (area < 0.004f) continue;
                            n.Normalize();
                            tris.Add(new Tri { a = a, b = b, c = c, n = n, d = Vector3.Dot(n, a), r = r, m = sm });
                        }
                    }
                    continue;
                }
                unread++;
                if (log && unreadNames.Count < 120) unreadNames.Add(PathOf(r.transform) + " <" + mesh.name + ">");
                if (mat != null && mat.renderQueue >= 2450 + 501) continue;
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
                    tris.Add(new Tri { a = p0, b = p1, c = p2, n = n, d = Vector3.Dot(n, p0), r = r, m = mat, box = true });
                    tris.Add(new Tri { a = p0, b = p2, c = p3, n = n, d = Vector3.Dot(n, p0), r = r, m = mat, box = true });
                }
            }

            // same plane: the same facing (to a hundredth) and the same distance (to under a millimetre)
            for (int i = 0; i < tris.Count; i++) { var T = tris[i]; T.lo = Vector3.Min(T.a, Vector3.Min(T.b, T.c)); T.hi = Vector3.Max(T.a, Vector3.Max(T.b, T.c)); tris[i] = T; }
            var buckets = new Dictionary<(int, int, int, int), List<int>>();
            (int, int, int) NKey(Vector3 n) => (Mathf.RoundToInt(n.x * 200), Mathf.RoundToInt(n.y * 200), Mathf.RoundToInt(n.z * 200));
            for (int i = 0; i < tris.Count; i++)
            {
                var k = NKey(tris[i].n);
                var key = (k.Item1, k.Item2, k.Item3, Mathf.RoundToInt(tris[i].d * 1000f));
                if (!buckets.TryGetValue(key, out var list)) buckets[key] = list = new List<int>();
                list.Add(i);
            }
            var pairs = new Dictionary<string, (float area, Vector3 at, float gap, int n)>();
            var seenPair = new Dictionary<(int, int, int, int), int>();
            bool In(Tri T, Vector3 p)
            {
                Vector3 v0 = T.b - T.a, v1 = T.c - T.a, v2 = p - T.a;
                float d00 = Vector3.Dot(v0, v0), d01 = Vector3.Dot(v0, v1), d11 = Vector3.Dot(v1, v1), d20 = Vector3.Dot(v2, v0), d21 = Vector3.Dot(v2, v1);
                float den = d00 * d11 - d01 * d01;
                if (Mathf.Abs(den) < 1e-12f) return false;
                float bv = (d11 * d20 - d01 * d21) / den, bw = (d00 * d21 - d01 * d20) / den;
                return bv >= -0.001f && bw >= -0.001f && bv + bw <= 1.001f;
            }
            // can it be seen at all? "pressed": another solid's face lies against it; "inside": it is within something
            // solid; "gap": something stands under 25 cm in front of it; "open": nothing of the kind
            string Class(Vector3 at, Vector3 n)
            {
                var nk = NKey(-n); int dk = Mathf.RoundToInt(Vector3.Dot(-n, at) * 1000f);
                for (int o = -1; o <= 1; o++)
                    if (buckets.TryGetValue((nk.Item1, nk.Item2, nk.Item3, dk + o), out var l))
                        foreach (int i in l) if (In(tris[i], at)) return "pressed";
                var p = at + n * 0.004f; const float L = 0.6f;
                var fwd = Physics.RaycastAll(p, n, L, ~0, QueryTriggerInteraction.Ignore);
                var back = Physics.RaycastAll(p + n * L, -n, L, ~0, QueryTriggerInteraction.Ignore);
                foreach (var h in back) { bool also = false; foreach (var f in fwd) if (f.collider == h.collider) also = true; if (!also) return "inside"; }
                foreach (var f in fwd) if (f.distance < 0.25f) return "gap";
                return "open";
            }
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
                            if ((A.r == B.r && A.m == B.m) || Vector3.Dot(A.n, B.n) < 0.9995f) continue;      // (one piece in one paint, doubled on itself: nothing to see)
                            if (A.lo.x > B.hi.x || B.lo.x > A.hi.x || A.lo.y > B.hi.y || B.lo.y > A.hi.y || A.lo.z > B.hi.z || B.lo.z > A.hi.z) continue;
                            float gap = Mathf.Abs(Vector3.Dot(A.n, B.a) - A.d);
                            if (gap > 0.0008f) continue;
                            // (enough seen of one pair of things: finely divided ground against finely divided ground would take hours)
                            var sk = (A.r.GetInstanceID(), B.r.GetInstanceID(), A.m != null ? A.m.GetInstanceID() : 0, B.m != null ? B.m.GetInstanceID() : 0);
                            seenPair.TryGetValue(sk, out int times);
                            if (times >= 24) continue;
                            float over = Overlap(A, B, out var at);
                            if (over <= 0.002f) continue;
                            seenPair[sk] = times + 1;
                            string na = PathOf(A.r.transform) + " [" + (A.m != null ? A.m.name : "-") + "]", nb = PathOf(B.r.transform) + " [" + (B.m != null ? B.m.name : "-") + "]";
                            var pk = Class(at, A.n) + " " + (A.m == B.m ? "(same paint) " : "") + (string.CompareOrdinal(na, nb) < 0 ? na + "  AND  " + nb : nb + "  AND  " + na);
                            pairs.TryGetValue(pk, out var p);
                            pairs[pk] = (p.area + over, p.n == 0 ? at : p.at, Mathf.Max(p.gap, gap), p.n + 1);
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
                Debug.Log($"[Flicker] {renderers} things drawn, {tris.Count} big flat faces looked at ({unread} models can't be read here, {fromDump} read from the written-out shapes; {boxes} of them thin enough to take as a slab); {pairs.Count} pairs lie in the same plane, about {total:0.0} m2 doubled");
                Debug.Log("[Flicker] can't be read: " + string.Join(" | ", unreadNames));
                int plots = 0;
                Debug.Log($"[Flicker] in the open (can be seen): {pairs.Count(k => k.Key.StartsWith("open"))} pairs, {pairs.Where(k => k.Key.StartsWith("open")).Sum(k => k.Value.area):0.00} m2; of those in different paint: {pairs.Count(k => k.Key.StartsWith("open") && !k.Key.Contains("(same paint)"))}");
                foreach (var kv in pairs.OrderBy(k => k.Key.StartsWith("open") ? 0 : 1).ThenByDescending(k => k.Value.area))
                {
                    if (++plots > 700) break;
                    Debug.Log($"[Flicker] {kv.Value.area:0.000} m2 x{kv.Value.n} at {kv.Value.at} (apart {kv.Value.gap * 1000f:0.00} mm): {kv.Key}");
                }
            }
            return total;
        }

        static readonly Dictionary<int, Renderer> _names = new Dictionary<int, Renderer>();

        /// <summary>How much of two triangles lying in one plane (facing n) lies one over the other.</summary>
        public static float Over(Vector3 a0, Vector3 a1, Vector3 a2, Vector3 b0, Vector3 b1, Vector3 b2, Vector3 n)
        {
            return Overlap(new Tri { a = a0, b = a1, c = a2, n = n, d = Vector3.Dot(n, a0) }, new Tri { a = b0, b = b1, c = b2, n = n, d = Vector3.Dot(n, b0) }, out _);
        }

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
