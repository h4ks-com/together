using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace Together.Build
{
    /// <summary>
    /// Flat things never lie in the same plane as what they are against. A tiled splashback pushed back until its
    /// face is level with the wall, a rug laid over another at the same height, a picture sunk into the plaster: two
    /// surfaces in one plane flicker as the view moves, since neither is in front. Each thin, flat part of a thing
    /// (a panel, a rug, a mat) is checked when the house is ready and whenever the thing is moved; one found level
    /// with, or a little behind, the surface in front of it is brought out to stand a few millimetres proud.
    /// Only where it is drawn moves: where the thing "is" (and is saved) stays as it was.
    /// </summary>
    public class Flush : MonoBehaviour
    {
        const float Proud = 0.004f;
        static readonly Dictionary<int, Vector3> _rest = new Dictionary<int, Vector3>();      // each part's own place in its thing, before any bringing out
        readonly HashSet<string> _again = new HashSet<string>();
        /// <summary>How many parts were brought out the last time everything was checked (tests read it).</summary>
        public static int Fixed { get; private set; }
        public static readonly List<string> Said = new List<string>();

        IEnumerator Start()
        {
            HouseLayout.Applied += s => { if (s.present && s.key != null) _again.Add(s.key); };
            yield return new WaitForSeconds(4f);
            All();
            // anything that had already sunk into a floor (thrown or dropped through it before this was caught) comes back up
            foreach (var p in new List<Placed>(Placed.All.Values))
            {
                if (p == null || !p.gameObject.activeInHierarchy || p.GetComponent<Rigidbody>() != null) continue;
                var was = p.transform.position;
                if (!Unbury(p)) continue;
                var s = new HouseLayout.State { key = p.key, id = p.catalogueId, present = true, pos = p.transform.position, rot = p.transform.rotation };
                var net = Together.Net.NetGame.Instance;
                if (net != null) net.SendHandPlace(s, false); else HouseLayout.Apply(s, true);
                Debug.Log($"[Flush] {p.label ?? p.key} ({p.key}) had sunk into the floor at {was}: brought up to {s.pos}");
            }
        }

        void LateUpdate()
        {
            using var tookHere = Hitches.Took("toilets");
            if (_again.Count == 0 || Time.frameCount % 20 != 0) return;
            // (not while it is in someone's hand or in the air)
            var done = new List<string>();
            foreach (var key in _again)
            {
                if (!Placed.All.TryGetValue(key, out var p) || p == null) { done.Add(key); continue; }
                if (p.GetComponent<Rigidbody>() != null) continue;
                Check(p);
                done.Add(key);
            }
            foreach (var k in done) _again.Remove(k);
        }

        public static void All()
        {
            Fixed = 0; Said.Clear();
            Physics.SyncTransforms();
            // the street's own things and the shop's (not "placed" things, but models all the same)
            foreach (var mf in FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
            {
                string root = mf.transform.root.name;
                if (mf.sharedMesh != null && (root.StartsWith("Street") || root.StartsWith("Supermarket")) && mf.GetComponentInParent<Placed>() == null) Layers(mf.sharedMesh, mf.transform.lossyScale);
            }
            foreach (var p in new List<Placed>(Placed.All.Values)) if (p != null && p.gameObject.activeInHierarchy) Fixed += Check(p);
            if (Fixed > 0) Debug.Log($"[Flush] {Fixed} flat part(s) lay level with what they are against and were brought out: {string.Join("; ", Said)}");
        }

        /// <summary>A thing that has ended up inside one of the house's own floors (it went through the top of the slab and
        /// came to rest on the ceiling under it, where nobody can see it) is brought up to stand on that floor. True if it was.</summary>
        public static bool Unbury(Placed p)
        {
            if (p == null) return false;
            var b = p.Bounds; var c = b.center; const float L = 0.6f;
            var down = Physics.RaycastAll(c + Vector3.up * L, Vector3.down, L, ~0, QueryTriggerInteraction.Ignore);
            if (down.Length == 0) return false;
            var up = Physics.RaycastAll(c, Vector3.up, L, ~0, QueryTriggerInteraction.Ignore);
            float top = float.MinValue;
            foreach (var h in down)
            {
                if (h.normal.y < 0.7f || h.collider.transform.IsChildOf(p.transform)) continue;
                if (h.collider.GetComponentInParent<Placed>() != null || h.collider.GetComponentInParent<Together.Player.FirstPersonController>() != null) continue;
                // (a floor: a flat slab of the house with the thing's middle inside it, whose underside isn't over the thing)
                var cb = h.collider.bounds;
                if (cb.size.y > 0.5f || !cb.Contains(c) || !h.collider.name.EndsWith("_floor")) continue;
                // (not something fixed to the ceiling underneath, like a hanging lamp's rose)
                if (p.transform.position.y < cb.min.y - 0.02f) continue;
                // (wholly under the floor's top; or, for a loose thing, its middle and at least 3 cm of it)
                if (!(b.max.y <= h.point.y + 0.01f || (!p.IsHouseFurniture && h.point.y - b.min.y > 0.03f))) continue;
                bool also = false;
                foreach (var u in up) if (u.collider == h.collider) also = true;
                if (also) continue;
                top = Mathf.Max(top, h.point.y);
            }
            if (top == float.MinValue) return false;
            p.transform.position += Vector3.up * (top + 0.002f - b.min.y);
            Physics.SyncTransforms();
            return true;
        }

        static readonly HashSet<int> _meshDone = new HashSet<int>();

        /// <summary>A model whose paints lie layered in the very same plane (a rug's stripes over its ground, the inlay
        /// of a board, a picture's hills over its sky) flickers by itself. Once for each model, the layer covering less
        /// is raised a millimetre over the one it lies on (a third, two). True if anything was moved.</summary>
        public static bool Layers(Mesh mesh, Vector3 scale)
        {
            if (mesh == null) return false;
            if (_working.TryGetValue(mesh.GetInstanceID(), out var w)) return Finish(w);      // (it is being worked out already: waited for)
            var p = Read(mesh, scale); return p != null && Raise(p, Lifts(p));
        }

        static readonly Dictionary<int, Paints> _working = new Dictionary<int, Paints>(); static readonly HashSet<int> _modelDone = new HashSet<int>(); static readonly List<MeshFilter> _parts = new List<MeshFilter>();
        /// <summary>The same for all of a model that is not put up yet, without holding up the picture (for a station's hall it takes a third of
        /// a second and more): worked out on other threads from the first time it is asked, one part put in each time after that. True once all is
        /// done: only then is the model put up, so nothing else has hold of its shapes while they change.</summary>
        public static bool Ready(GameObject model)
        {
            if (model == null || _modelDone.Contains(model.GetInstanceID())) return true; bool all = true, one = false; model.GetComponentsInChildren(true, _parts);
            foreach (var f in _parts)
            {
                var m = f.sharedMesh; if (m == null) continue;
                if (_working.TryGetValue(m.GetInstanceID(), out var w)) { if (one || !w.work.IsCompleted) all = false; else { Finish(w); one = true; } continue; }
                var p = Read(m, f.transform.lossyScale); if (p == null) continue; p.work = Task.Run(() => Lifts(p)); _working[m.GetInstanceID()] = p; all = false;
            }
            _parts.Clear(); if (all) _modelDone.Add(model.GetInstanceID()); return all;
        }
        static bool Finish(Paints p)
        {
            _working.Remove(p.id); try { return Raise(p, p.work.Result); } catch (System.Exception e) { Debug.LogException(e); return false; }
        }

        /// <summary>A model's shape as it is worked on: its points and its triangles, paint by paint.</summary>
        sealed class Paints { public Mesh mesh; public int id; public float k; public Vector3[] v; public int[][] t; public Task<Dictionary<(int, int), (float by, Vector3 n)>> work; }
        static Paints Read(Mesh mesh, Vector3 scale)
        {
            if (!_meshDone.Add(mesh.GetInstanceID()) || !mesh.isReadable || mesh.subMeshCount < 2 || mesh.vertexCount > 40000) return null;
            var p = new Paints { mesh = mesh, id = mesh.GetInstanceID(), k = Mathf.Max(1e-4f, (Mathf.Abs(scale.x) + Mathf.Abs(scale.y) + Mathf.Abs(scale.z)) / 3f), v = mesh.vertices, t = new int[mesh.subMeshCount][] };
            for (int s = 0; s < p.t.Length; s++) if (mesh.GetTopology(s) == MeshTopology.Triangles) p.t[s] = mesh.GetTriangles(s); return p;
        }

        /// <summary>Which corner points of which paint are to be raised, how far and which way (on any thread).</summary>
        static Dictionary<(int, int), (float by, Vector3 n)> Lifts(Paints p)
        {
            float k = p.k; var v = p.v;
            var tris = new List<(int s, int a, int b, int c, Vector3 n, float d, float area)>();
            for (int s = 0; s < p.t.Length; s++)
            {
                var t = p.t[s]; if (t == null) continue;
                for (int i = 0; i + 2 < t.Length; i += 3)
                {
                    var n = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                    float area = n.magnitude * 0.5f * k * k;
                    if (area < 0.0002f) continue;
                    n.Normalize();
                    tris.Add((s, t[i], t[i + 1], t[i + 2], n, Vector3.Dot(n, v[t[i]]) * k, area));
                }
            }
            var lift = new Dictionary<(int, int), (float by, Vector3 n)>();      // (which paint, which corner point): how far, which way
            // (twice, with the planes sorted half a millimetre apart, so two faces a hair apart always meet in one sorting)
            for (int pass = 0; pass < 2; pass++)
            {
                var buckets = new Dictionary<(int, int, int, int), List<int>>();
                for (int i = 0; i < tris.Count; i++)
                {
                    var n = tris[i].n;
                    var key = (Mathf.RoundToInt(n.x * 200), Mathf.RoundToInt(n.y * 200), Mathf.RoundToInt(n.z * 200), Mathf.RoundToInt(tris[i].d * 500f + pass * 0.5f));
                    if (!buckets.TryGetValue(key, out var l)) buckets[key] = l = new List<int>();
                    l.Add(i);
                }
                foreach (var l in buckets.Values)
                {
                    if (l.Count < 2 || l.Count > 700) continue;
                    var area = new Dictionary<int, float>(); var depth = new Dictionary<int, float>();
                    foreach (int i in l) { area.TryGetValue(tris[i].s, out float a); area[tris[i].s] = a + tris[i].area; depth.TryGetValue(tris[i].s, out float dd); depth[tris[i].s] = dd + tris[i].d * tris[i].area; }
                    if (area.Count < 2) continue;
                    var over = new HashSet<(int, int)>();
                    foreach (int i in l)
                        foreach (int j in l)
                        {
                            var A = tris[i]; var B = tris[j];
                            if (A.s >= B.s || over.Contains((A.s, B.s))) continue;
                            if (Vector3.Dot(A.n, B.n) < 0.9995f || Mathf.Abs(A.d - B.d) > 0.0009f) continue;
                            if (FlickerTest.Over(v[A.a], v[A.b], v[A.c], v[B.a], v[B.b], v[B.c], A.n) * k * k < 0.00005f) continue;
                            over.Add((A.s, B.s)); over.Add((B.s, A.s));
                        }
                    if (over.Count == 0) continue;
                    foreach (int i in l)
                    {
                        var T = tris[i];
                        int rank = 0;
                        foreach (var q in area.Keys)
                        {
                            if (q == T.s || !over.Contains((T.s, q))) continue;
                            float aq = area[q], am = area[T.s];
                            // (one already a hair in front stays in front; level with each other, the one covering less goes on top)
                            int lq = Mathf.RoundToInt(depth[q] / aq / 0.00015f), lm = Mathf.RoundToInt(depth[T.s] / am / 0.00015f);
                            if (lq < lm || (lq == lm && (aq > am * 1.001f || (aq >= am * 0.999f && q < T.s)))) rank++;
                        }
                        if (rank == 0) continue;
                        float by = rank * 0.001f / k;
                        foreach (int idx in new[] { T.a, T.b, T.c })
                            if (!lift.TryGetValue((T.s, idx), out var had) || had.by < by) lift[(T.s, idx)] = (by, T.n);
                    }
                }
            }
            return lift;
        }

        static bool Raise(Paints p, Dictionary<(int, int), (float by, Vector3 n)> lift)
        {
            var mesh = p.mesh; var v = p.v; if (mesh == null || lift.Count == 0 || mesh.blendShapeCount > 0) return false;
            // the raised paint gets corner points of its own (layers often share the very same points, and would rise together)
            int n0 = v.Length;
            var verts = new List<Vector3>(v);
            var normals = new List<Vector3>(); mesh.GetNormals(normals);
            var tangents = new List<Vector4>(); mesh.GetTangents(tangents);
            var colours = new List<Color32>(); mesh.GetColors(colours);
            var uvs = new List<Vector4>[4];
            for (int c = 0; c < 4; c++) { uvs[c] = new List<Vector4>(); mesh.GetUVs(c, uvs[c]); }
            bool hasN = normals.Count == n0, hasT = tangents.Count == n0, hasC = colours.Count == n0;
            var hasUv = new bool[4]; for (int c = 0; c < 4; c++) hasUv[c] = uvs[c].Count == n0;
            var tri = p.t;
            var map = new Dictionary<(int, int), int>();
            foreach (var kv in lift)
            {
                int idx = kv.Key.Item2;
                map[kv.Key] = verts.Count;
                verts.Add(v[idx] + kv.Value.n * kv.Value.by);
                if (hasN) normals.Add(normals[idx]);
                if (hasT) tangents.Add(tangents[idx]);
                if (hasC) colours.Add(colours[idx]);
                for (int c = 0; c < 4; c++) if (hasUv[c]) uvs[c].Add(uvs[c][idx]);
            }
            if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            if (hasN) mesh.SetNormals(normals);
            if (hasT) mesh.SetTangents(tangents);
            if (hasC) mesh.SetColors(colours);
            for (int c = 0; c < 4; c++) if (hasUv[c]) mesh.SetUVs(c, uvs[c]);
            for (int s = 0; s < tri.Length; s++)
            {
                if (tri[s] == null) continue;
                bool changed = false;
                for (int i = 0; i < tri[s].Length; i++) if (map.TryGetValue((s, tri[s][i]), out int to)) { tri[s][i] = to; changed = true; }
                if (changed) mesh.SetTriangles(tri[s], s, false);
            }
            mesh.RecalculateBounds();
            return true;
        }

        /// <summary>Checks one thing's flat parts. Gives how many were brought out.</summary>
        public static int Check(Placed p)
        {
            int n = 0;
            var mine = p.Bounds;
            float myVolume = mine.size.x * mine.size.y * mine.size.z;
            var slabs = new List<(Transform t, Bounds b, int axis)>();
            foreach (var r in p.GetComponentsInChildren<MeshRenderer>())
            {
                if (!r.enabled) continue;
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                var t = r.transform;
                if (Layers(mf.sharedMesh, t.lossyScale)) { n++; if (Said.Count < 40) Said.Add($"{p.label ?? p.key}/{r.name}: its paints lay layered in one plane, the upper ones raised"); }
                // (a cupboard's door, a drawer front, a door leaf: those move by themselves and stand where they are hung)
                if (t.GetComponentInParent<OpenPart>() != null || t.GetComponentInParent<Together.World.Door>() != null) continue;
                var owner = t.GetComponentInParent<Placed>();
                if (owner != p) continue;
                int id = t.GetInstanceID();
                if (t != p.transform)
                {
                    if (_rest.TryGetValue(id, out var rest)) t.localPosition = rest; else _rest[id] = t.localPosition;
                }
                var lb = mf.sharedMesh.bounds;
                var size = Vector3.Scale(lb.size, t.lossyScale);
                size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
                int thin = size.x <= size.y && size.x <= size.z ? 0 : size.y <= size.z ? 1 : 2;
                int u = (thin + 1) % 3, w = (thin + 2) % 3;
                if (size[thin] > 0.03f || size[u] * size[w] < 0.04f) continue;
                var axis = Vector3.zero; axis[thin] = 1;
                var normal = t.TransformDirection(axis).normalized;
                var centre = t.TransformPoint(lb.center);
                float half = size[thin] * 0.5f;
                Vector3 along = t.TransformDirection(new Vector3(u == 0 ? 1 : 0, u == 1 ? 1 : 0, u == 2 ? 1 : 0)).normalized * (size[u] * 0.5f);
                Vector3 across = t.TransformDirection(new Vector3(w == 0 ? 1 : 0, w == 1 ? 1 : 0, w == 2 ? 1 : 0)).normalized * (size[w] * 0.5f);
                float push = 0; int sign = 0; string against = null;
                for (int side = -1; side <= 1; side += 2)
                {
                    var n3 = normal * side;
                    // from a little way in front of this face, looking back at it: what is the first thing there, and how deep?
                    foreach (var (a, b) in new[] { (0f, 0f), (0.6f, 0.6f), (-0.6f, 0.6f), (0.6f, -0.6f), (-0.6f, -0.6f) })
                    {
                        var from = centre + along * a + across * b + n3 * (half + 0.2f);
                        float nearest = float.MaxValue; Collider first = null;
                        foreach (var h in Physics.RaycastAll(from, -n3, 0.2f + size[thin] + 0.02f, ~0, QueryTriggerInteraction.Ignore))
                        {
                            if (h.collider.transform.IsChildOf(p.transform) || h.distance >= nearest) continue;
                            if (h.collider.GetComponentInParent<Together.Player.FirstPersonController>() != null) continue;
                            // (only what it lies against counts: the house itself, or something much bigger. Not the bread on the plate.)
                            var other = h.collider.GetComponentInParent<Placed>();
                            if (other != null) { var ob = other.Bounds; if (ob.size.x * ob.size.y * ob.size.z < myVolume * 4f) continue; }
                            nearest = h.distance; first = h.collider;
                        }
                        if (first == null) continue;
                        // how far that surface stands in front of my face (+: it covers me; 0: level; -: I am proud of it)
                        float over = 0.2f - nearest;
                        // (only level counts: proud of it is right, and well behind it is a plate on a shelf or a thing in a cupboard, hidden and no trouble)
                        if (Mathf.Abs(over) > 0.0025f) continue;
                        if (over + Proud > push) { push = over + Proud; sign = side; against = first.name; }
                    }
                }
                { var wb = r.bounds; int wa = wb.size.x <= wb.size.y && wb.size.x <= wb.size.z ? 0 : wb.size.y <= wb.size.z ? 1 : 2; if (wb.size[wa] <= 0.035f) slabs.Add((t, wb, wa)); }
                if (sign == 0) continue;
                t.position += normal * (sign * push);
                n++;
                if (Said.Count < 40) Said.Add($"{p.label ?? p.key}/{r.name} against {against}, out {push * 1000f:0.0} mm");
            }
            // two flat parts of the one thing lying level, one over the other (a small rug on a big one): the smaller is raised
            for (int i = 0; i < slabs.Count; i++)
                for (int j = 0; j < slabs.Count; j++)
                {
                    if (i == j) continue;
                    var (ta, a, ax) = slabs[i]; var (_, b, bx) = slabs[j];
                    if (ax != bx || ta == p.transform) continue;
                    int u = (ax + 1) % 3, w = (ax + 2) % 3;
                    if (a.size[u] * a.size[w] > b.size[u] * b.size[w] || (a.size[u] * a.size[w] == b.size[u] * b.size[w] && i < j)) continue;      // the smaller one moves
                    if (a.min[u] > b.max[u] - 0.01f || a.max[u] < b.min[u] + 0.01f || a.min[w] > b.max[w] - 0.01f || a.max[w] < b.min[w] + 0.01f) continue;
                    bool top = Mathf.Abs(a.max[ax] - b.max[ax]) < 0.0015f, bottom = Mathf.Abs(a.min[ax] - b.min[ax]) < 0.0015f;
                    if (!top && !bottom) continue;
                    var step = Vector3.zero; step[ax] = top ? Proud : -Proud;
                    if (ax == 1) step = Vector3.up * Proud;      // (lying flat: up, never down into the floor)
                    ta.position += step;
                    n++;
                    if (Said.Count < 40) Said.Add($"{p.label ?? p.key}/{ta.name} over {slabs[j].t.name}, out {Proud * 1000f:0.0} mm");
                }
            // a thing with glass in it (a glass-sided computer, a tank, a lantern) shows its own floor through the glass:
            // standing with that floor level with the top it is on, the two flicker. It is drawn a hair higher.
            bool glass = false;
            var all = p.GetComponentsInChildren<MeshRenderer>();
            foreach (var r in all)
            {
                if (glass) break;
                foreach (var m in r.sharedMaterials) if (m != null && m.name.ToLowerInvariant().Contains("glass")) { glass = true; break; }
            }
            if (glass && p.transform.childCount > 0 && p.GetComponentInChildren<OpenPart>() == null)
            {
                var kids = new List<Transform>();
                foreach (Transform k in p.transform)
                {
                    if (k.GetComponentInParent<OpenPart>() != null) continue;
                    int id = k.GetInstanceID();
                    if (_rest.TryGetValue(id, out var rest)) { if (!slabs.Exists(s => s.t == k)) k.localPosition = rest; } else _rest[id] = k.localPosition;
                    kids.Add(k);
                }
                bool any = false; var box = new Bounds();
                foreach (var r in all) { if (!r.enabled || r.transform == p.transform) continue; if (!any) { box = r.bounds; any = true; } else box.Encapsulate(r.bounds); }
                if (any && box.size.y > 0.06f)
                {
                    var from = new Vector3(box.center.x, box.min.y + 0.05f, box.center.z);
                    float nearest = float.MaxValue; string on = null;
                    foreach (var h in Physics.RaycastAll(from, Vector3.down, 0.06f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        if (h.collider.transform.IsChildOf(p.transform) || h.distance >= nearest) continue;
                        if (h.collider.GetComponentInParent<Together.Player.FirstPersonController>() != null) continue;
                        // (only on another thing's top: a floor is never seen through a thing's own base)
                        if (h.collider.GetComponentInParent<Placed>() == null) continue;
                        nearest = h.distance; on = h.collider.name;
                    }
                    if (on != null && Mathf.Abs(0.05f - nearest) <= 0.0025f)
                    {
                        foreach (var k in kids) k.position += Vector3.up * 0.002f;
                        n++;
                        if (Said.Count < 40) Said.Add($"{p.label ?? p.key} (glass) standing level on {on}, up 2.0 mm");
                    }
                }
            }
            return n;
        }
    }
}
