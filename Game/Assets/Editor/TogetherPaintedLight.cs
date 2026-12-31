using System.Collections.Generic;
using System.Linq;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Painted light: as a model of a thing for a room comes in, soft shade and light are painted onto its points, the way
/// a painter would lay them into the picture of it: creases and corners darker, edges and tops a little lighter, the
/// low parts and undersides falling into shade. The model's own file is left as it is. Painted.shader reads it:
///   red         how open the point is (1: open, less: down in a crease)
///   green       red less the light on its edge:  edge = (red - green) / red
///   blue        red less the shade low down:     low  = (red - blue) / red
///   alpha       1 (held still: the wind has no hold on it)
/// So white, and any grey, means just what it always did. A model that brings colors of its own keeps them.
/// </summary>
public class TogetherPaintedLight : AssetPostprocessor
{
    static bool Tells => System.Environment.GetEnvironmentVariable("TG_PAINTED_TELLS") == "1";
    const string Root = "Assets/Art/Catalogue/";
    /// <summary>What stands or hangs in rooms. (Things of the towns are painted by the town's own shaders.) True: it stands on something, and is shaded toward its foot.</summary>
    static readonly Dictionary<string, bool> Kinds = new Dictionary<string, bool>
    {
        ["seating"] = true, ["tables"] = true, ["storage"] = true, ["beds"] = true, ["bathroom"] = true, ["kitchen"] = true, ["electronics"] = true, ["plants"] = true, ["fitness"] = true,
        ["toys"] = true, ["games"] = true, ["food"] = true, ["decor"] = false, ["lights"] = false, ["frames"] = false, ["seasonal"] = false,
    };
    public override uint GetVersion() => 1;
    // after every other step that turns or moves a model's parts
    public override int GetPostprocessOrder() => 100;

    static string KindOf(string path) { if (!path.StartsWith(Root)) return null; var rest = path.Substring(Root.Length); int s = rest.IndexOf('/'); return s < 0 ? null : rest.Substring(0, s); }

    void OnPostprocessModel(GameObject g)
    {
        var kind = KindOf(assetPath); if (kind == null || !Kinds.TryGetValue(kind, out bool stands)) return;
        var parts = new List<Part>();
        foreach (var mf in g.GetComponentsInChildren<MeshFilter>(true)) if (mf.sharedMesh != null && parts.All(p => p.mesh != mf.sharedMesh)) parts.Add(new Part { mesh = mf.sharedMesh, to = g.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix });
        if (parts.Count == 0 || parts.Any(p => p.mesh.colors32.Any(c => c.r < 255 || c.g < 255 || c.b < 255 || c.a < 255))) return;
        int had = parts.Sum(p => p.mesh.vertexCount); var clock = System.Diagnostics.Stopwatch.StartNew(); Paint(parts, stands);
        if (Tells) Debug.Log($"[PaintedLight] cost {assetPath}: {had} -> {parts.Sum(p => p.mesh.vertexCount)} points, {clock.ElapsedMilliseconds} ms");
    }

    public sealed class Part { public Mesh mesh; public Matrix4x4 to; public Vector3[] v, n; }

    // ------------------------------------------------------------------ the painting

    const int Rays = 64, MostPoints = 9000;

    public static void Paint(List<Part> parts, bool stands)
    {
        Bounds all = default; bool any = false;
        foreach (var p in parts) { var mv = p.mesh.vertices; foreach (var q in mv) { var w = p.to.MultiplyPoint3x4(q); if (!any) { all = new Bounds(w, Vector3.zero); any = true; } else all.Encapsulate(w); } }
        float size = all.size.magnitude; if (!any || size < 1e-4f) return;
        // a big flat board has points only at its corners: it gets some between, so that shade can lie along an edge without running over all of it
        float step = Mathf.Clamp(size / 16f, size * 0.02f, 0.11f); foreach (var p in parts) Finer(p, step);

        var tri = new List<float3>(); foreach (var p in parts)
        {
            p.v = p.mesh.vertices.Select(q => p.to.MultiplyPoint3x4(q)).ToArray(); var mn = p.mesh.normals; if (mn.Length != p.v.Length) { p.mesh.RecalculateNormals(); mn = p.mesh.normals; }
            var nm = p.to.inverse.transpose; p.n = mn.Select(q => nm.MultiplyVector(q).normalized).ToArray();
            for (int s = 0; s < p.mesh.subMeshCount; s++) { if (p.mesh.GetTopology(s) != MeshTopology.Triangles) continue; var t = p.mesh.GetTriangles(s); foreach (int i in t) tri.Add(p.v[i]); }
        }
        if (tri.Count < 3) return; float reach = Mathf.Clamp(size * 0.3f, 0.02f, 0.3f);
        using var tree = new Tree(tri);
        foreach (var p in parts) p.mesh.SetColors(Shade(p, tree, all, reach, stands));
    }

    static List<Color32> Shade(Part p, Tree tree, Bounds all, float reach, bool stands)
    {
        int n = p.v.Length; var weld = new int[n]; var ids = new Dictionary<Vector3Int, int>(n); float cell = Mathf.Max(1e-5f, all.size.magnitude * 1e-4f);
        for (int i = 0; i < n; i++) { var k = Vector3Int.RoundToInt((p.v[i] - all.min) / cell); if (!ids.TryGetValue(k, out int id)) ids[k] = id = ids.Count; weld[i] = id; }
        int m = ids.Count; var at = new Vector3[m]; var nor = new Vector3[m]; for (int i = 0; i < n; i++) { at[weld[i]] = p.v[i]; nor[weld[i]] += p.n[i]; } for (int i = 0; i < m; i++) nor[i] = nor[i].sqrMagnitude > 1e-6f ? nor[i].normalized : Vector3.up;

        // who lies next to whom, and toward the middle of its own faces for every point (a point in a corner looks out from just inside its face, not from within the wall beside it)
        var next = new HashSet<int>[m]; for (int i = 0; i < m; i++) next[i] = new HashSet<int>(); var mid = new Vector3[n]; var hits = new int[n];
        for (int s = 0; s < p.mesh.subMeshCount; s++)
        {
            if (p.mesh.GetTopology(s) != MeshTopology.Triangles) continue; var t = p.mesh.GetTriangles(s);
            for (int i = 0; i < t.Length; i += 3) { var c = (p.v[t[i]] + p.v[t[i + 1]] + p.v[t[i + 2]]) / 3f; for (int k = 0; k < 3; k++) { int a = t[i + k], b = t[i + (k + 1) % 3]; mid[a] += c; hits[a]++; if (weld[a] != weld[b]) { next[weld[a]].Add(weld[b]); next[weld[b]].Add(weld[a]); } } }
        }

        // how open each point is
        var from = new NativeArray<float3>(n, Allocator.TempJob); var dir = new NativeArray<float3>(n, Allocator.TempJob); var open = new NativeArray<float>(n, Allocator.TempJob);
        for (int i = 0; i < n; i++) { var q = p.v[i]; if (hits[i] > 0) { var d = mid[i] / hits[i] - q; float l = d.magnitude; if (l > 1e-6f) q += d / l * Mathf.Min(l * 0.25f, reach * 0.05f); } from[i] = q + p.n[i] * (reach * 0.006f); dir[i] = p.n[i]; }
        new Look { from = from, dir = dir, tri = tree.tri, node = tree.node, reach = reach, floor = stands ? all.min.y - reach * 0.004f : -1e9f, open = open }.Schedule(n, 32).Complete();
        var seen = new float[m]; var count = new int[m]; var own = open.ToArray(); from.Dispose(); dir.Dispose(); open.Dispose();

        // brushed in, not speckled: each point's shade is blended with that of the points beside it on the same face
        var sum = new float[n]; var num = new int[n]; for (int pass = 0; pass < 2; pass++)
        {
            System.Array.Clear(sum, 0, n); System.Array.Clear(num, 0, n);
            for (int s = 0; s < p.mesh.subMeshCount; s++) { if (p.mesh.GetTopology(s) != MeshTopology.Triangles) continue; var t = p.mesh.GetTriangles(s); for (int i = 0; i < t.Length; i += 3) { float v = (own[t[i]] + own[t[i + 1]] + own[t[i + 2]]) / 3f; for (int k = 0; k < 3; k++) { sum[t[i + k]] += v; num[t[i + k]]++; } } }
            for (int i = 0; i < n; i++) if (num[i] > 0) own[i] = Mathf.Lerp(own[i], sum[i] / num[i], 0.5f);
        }

        // how much of an edge it is: the points around it lie behind its face
        var edge = new float[m]; for (int i = 0; i < m; i++) { if (next[i].Count == 0) continue; float e = 0; foreach (int j in next[i]) e += Vector3.Dot(nor[i], (at[i] - at[j]).normalized); edge[i] = Mathf.Clamp01((e / next[i].Count - 0.08f) / 0.42f); }

        var glow = Glow(p);
        var c32 = new List<Color32>(n); float high = Mathf.Max(1e-4f, all.size.y); for (int i = 0; i < n; i++)
        {
            float o = Mathf.Clamp01(own[i]), r = 0.42f + 0.58f * Mathf.Pow(o, 0.8f), up = Mathf.Clamp01((p.v[i].y - all.min.y) / high);
            float e = edge[weld[i]] * o * Mathf.Lerp(0.45f, 1f, Mathf.Clamp01(p.n[i].y * 0.5f + 0.5f)), low = Mathf.Clamp01((stands ? (1 - up) * 0.6f : 0) + Mathf.Clamp01(-p.n[i].y) * 0.7f); e = Mathf.Clamp01(e + Mathf.Max(0, glow[i]) * 5.3f); low = Mathf.Clamp01(low + Mathf.Max(0, -glow[i]) * 6.5f);
            byte B(float x) => (byte)Mathf.RoundToInt(Mathf.Clamp01(x) * 255); c32.Add(new Color32(B(r), B(r * (1 - 0.5f * e)), B(r * (1 - 0.5f * low)), 255));
        }
        return c32;
    }

    /// <summary>The broad, soft light a painter gives a big flat face: brightest along its middle, falling off toward both its ends, and on a top leaning a little to one
    /// side. How much it shows is for the shader to say: much on wood, next to nothing on white. (More or less than none, in brightness as the eye has it.)</summary>
    static float[] Glow(Part p)
    {
        int n = p.v.Length; var g = new float[n]; var up = new int[n]; for (int i = 0; i < n; i++) up[i] = i; int Top(int i) { while (up[i] != i) i = up[i] = up[up[i]]; return i; }
        // the faces: points joined by triangles that lie the way the points themselves look (a rounded thing has none)
        var flat = new bool[n]; for (int s = 0; s < p.mesh.subMeshCount; s++)
        {
            if (p.mesh.GetTopology(s) != MeshTopology.Triangles) continue; var t = p.mesh.GetTriangles(s); for (int i = 0; i < t.Length; i += 3)
            {
                int a = t[i], b = t[i + 1], c = t[i + 2]; var q = Vector3.Cross(p.v[b] - p.v[a], p.v[c] - p.v[a]); if (q.sqrMagnitude < 1e-16f) continue; q.Normalize(); if (Mathf.Abs(Vector3.Dot(q, p.n[a])) < 0.996f || Mathf.Abs(Vector3.Dot(q, p.n[b])) < 0.996f || Mathf.Abs(Vector3.Dot(q, p.n[c])) < 0.996f) continue;
                flat[a] = flat[b] = flat[c] = true; up[Top(a)] = Top(b); up[Top(b)] = Top(c);
            }
        }
        foreach (var face in Enumerable.Range(0, n).Where(i => flat[i]).GroupBy(Top))
        {
            var l = face.ToList(); if (l.Count < 4) continue; var nn = p.n[l[0]]; var side = Mathf.Abs(nn.y) > 0.9f ? Vector3.right : Vector3.up; var u = Vector3.ProjectOnPlane(side, nn).normalized; var w = Vector3.Cross(nn, u); float ua = 1e9f, ub = -1e9f, wa = 1e9f, wb = -1e9f;
            foreach (int i in l) { float x = Vector3.Dot(p.v[i], u), y = Vector3.Dot(p.v[i], w); ua = Mathf.Min(ua, x); ub = Mathf.Max(ub, x); wa = Mathf.Min(wa, y); wb = Mathf.Max(wb, y); } float lu = ub - ua, lw = wb - wa; if (Mathf.Min(lu, lw) < 0.12f) continue;
            bool top = nn.y > 0.9f; float lean = top ? (Mathf.RoundToInt((ua + wa + lu * 3 + lw * 7) * 100) & 1) == 0 ? 0.05f : -0.05f : 0;
            foreach (int i in l) { float a = (Vector3.Dot(p.v[i], u) - ua) / lu, b = (Vector3.Dot(p.v[i], w) - wa) / lw; if (lw > lu) (a, b) = (b, a); float m = 2 * a - 1; g[i] = 0.06f * (0.6f - m * m) + lean * (b - 0.5f); }
        }
        return g;
    }

    // ------------------------------------------------------------------ more points on big faces

    /// <summary>Every side longer than the step is halved, in both faces that share it alike, so no gap can open; again until all are short or there are points enough.</summary>
    static void Finer(Part p, float step)
    {
        var m = p.mesh; if (m.blendShapeCount > 0 || m.bindposeCount > 0) return; for (int s = 0; s < m.subMeshCount; s++) if (m.GetTopology(s) != MeshTopology.Triangles) return;
        var v = new List<Vector3>(m.vertices); var n = new List<Vector3>(m.normals); var t4 = new List<Vector4>(m.tangents); var uv = new List<Vector2>[4]; for (int k = 0; k < 4; k++) { uv[k] = new List<Vector2>(); m.GetUVs(k, uv[k]); }
        if (n.Count != v.Count) return; var subs = new List<List<int>>(); for (int s = 0; s < m.subMeshCount; s++) subs.Add(new List<int>(m.GetTriangles(s))); bool any = false; int first = v.Count, most = Mathf.Max(MostPoints, first);
        for (int pass = 0; pass < 5; pass++)
        {
            bool Long(int a, int b) => p.to.MultiplyVector(v[a] - v[b]).sqrMagnitude > step * step;
            var cut = new HashSet<(int, int)>(); foreach (var t in subs) for (int i = 0; i < t.Count; i += 3) for (int k = 0; k < 3; k++) { int a = t[i + k], b = t[i + (k + 1) % 3]; if (Long(a, b)) cut.Add((Mathf.Min(a, b), Mathf.Max(a, b))); }
            if (cut.Count == 0 || v.Count + cut.Count > most) break; any = true; var half = new Dictionary<(int, int), int>(cut.Count);
            foreach (var (a, b) in cut) { half[(a, b)] = v.Count; v.Add((v[a] + v[b]) * 0.5f); var nn = n[a] + n[b]; n.Add(nn.sqrMagnitude > 1e-8f ? nn.normalized : n[a]); if (t4.Count > 0) { var q = (t4[a] + t4[b]) * 0.5f; q.w = t4[a].w; t4.Add(q); } for (int k = 0; k < 4; k++) if (uv[k].Count > 0) uv[k].Add((uv[k][a] + uv[k][b]) * 0.5f); }
            int H(int a, int b) => half.TryGetValue((Mathf.Min(a, b), Mathf.Max(a, b)), out int h) ? h : -1;
            for (int s = 0; s < subs.Count; s++)
            {
                var t = subs[s]; var o = new List<int>(t.Count * 2); void F(int a, int b, int c) { o.Add(a); o.Add(b); o.Add(c); }
                for (int i = 0; i < t.Count; i += 3)
                {
                    int a = t[i], b = t[i + 1], c = t[i + 2], x = H(a, b), y = H(b, c), z = H(c, a); int k = (x >= 0 ? 1 : 0) + (y >= 0 ? 1 : 0) + (z >= 0 ? 1 : 0);
                    if (k == 0) { F(a, b, c); continue; } if (k == 3) { F(a, x, z); F(x, b, y); F(z, y, c); F(x, y, z); continue; }
                    // turned until the first side is a cut one (one cut), or the last is the whole one (two cuts)
                    while (k == 1 ? x < 0 : z >= 0) { (a, b, c) = (b, c, a); (x, y, z) = (y, z, x); }
                    if (k == 1) { F(a, x, c); F(x, b, c); } else { F(x, b, y); F(a, x, y); F(a, y, c); }
                }
                subs[s] = o;
            }
        }
        if (!any) return; var box = m.bounds; m.indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : m.indexFormat; m.SetVertices(v); m.SetNormals(n); if (t4.Count > 0) m.SetTangents(t4); for (int k = 0; k < 4; k++) if (uv[k].Count > 0) m.SetUVs(k, uv[k]);
        for (int s = 0; s < subs.Count; s++) m.SetTriangles(subs[s], s, false); m.bounds = box;
    }

    // ------------------------------------------------------------------ what lies round a point: rays against all its faces

    struct Node { public float3 lo, hi; public int left, from, count; }

    sealed class Tree : System.IDisposable
    {
        public NativeArray<float3> tri; public NativeArray<Node> node;
        public Tree(List<float3> t)
        {
            int n = t.Count / 3; var order = Enumerable.Range(0, n).ToArray(); var c = new float3[n]; for (int i = 0; i < n; i++) c[i] = (t[i * 3] + t[i * 3 + 1] + t[i * 3 + 2]) / 3f; var l = new List<Node> { default }; var todo = new Stack<(int at, int a, int b)>(); todo.Push((0, 0, n));
            while (todo.Count > 0)
            {
                var (at, a, b) = todo.Pop(); float3 lo = 1e9f, hi = -1e9f, cl = 1e9f, ch = -1e9f; for (int i = a; i < b; i++) { int q = order[i]; for (int k = 0; k < 3; k++) { lo = math.min(lo, t[q * 3 + k]); hi = math.max(hi, t[q * 3 + k]); } cl = math.min(cl, c[q]); ch = math.max(ch, c[q]); }
                var d = ch - cl; int ax = d.x > d.y && d.x > d.z ? 0 : d.y > d.z ? 1 : 2; if (b - a <= 4 || d[ax] < 1e-7f) { l[at] = new Node { lo = lo, hi = hi, left = -1, from = a, count = b - a }; continue; }
                System.Array.Sort(order, a, b - a, Comparer<int>.Create((p, q) => c[p][ax].CompareTo(c[q][ax]))); int mid = (a + b) / 2, left = l.Count; l.Add(default); l.Add(default); l[at] = new Node { lo = lo, hi = hi, left = left }; todo.Push((left, a, mid)); todo.Push((left + 1, mid, b));
            }
            tri = new NativeArray<float3>(n * 3, Allocator.TempJob); for (int i = 0; i < n; i++) for (int k = 0; k < 3; k++) tri[i * 3 + k] = t[order[i] * 3 + k]; node = new NativeArray<Node>(l.ToArray(), Allocator.TempJob);
        }
        public void Dispose() { tri.Dispose(); node.Dispose(); }
    }

    [BurstCompile(CompileSynchronously = true)]
    struct Look : IJobParallelFor
    {
        [ReadOnly] public NativeArray<float3> from, dir, tri; [ReadOnly] public NativeArray<Node> node; public float reach, floor; [WriteOnly] public NativeArray<float> open;

        public void Execute(int i)
        {
            float3 o = from[i], n = dir[i], u = math.normalize(math.abs(n.y) < 0.9f ? math.cross(n, new float3(0, 1, 0)) : math.cross(n, new float3(1, 0, 0))), w = math.cross(n, u); float shut = 0;
            for (int k = 0; k < Rays; k++)
            {
                float a = k * 2.39996323f, r = math.sqrt((k + 0.5f) / Rays), h = math.sqrt(math.max(0, 1 - r * r)); var d = u * (r * math.cos(a)) + w * (r * math.sin(a)) + n * h; float t = Hit(o, d);
                if (d.y < -1e-4f && floor > -1e8f) t = math.min(t, math.max(0, (floor - o.y) / d.y)); if (t < reach) { float near = 1 - t / reach; shut += near * (2 - near); }
            }
            open[i] = 1 - shut / Rays;
        }

        float Hit(float3 o, float3 d)
        {
            float best = reach; var inv = 1f / math.select(d, new float3(1e-9f), math.abs(d) < 1e-9f); var stack = new FixedList128Bytes<int>(); stack.Add(0);
            while (stack.Length > 0)
            {
                var q = node[stack[stack.Length - 1]]; stack.Length--; float3 a = (q.lo - o) * inv, b = (q.hi - o) * inv; float near = math.cmax(math.min(a, b)), far = math.cmin(math.max(a, b)); if (far < math.max(near, 0) || near > best) continue;
                if (q.left >= 0) { if (stack.Length < stack.Capacity - 1) { stack.Add(q.left); stack.Add(q.left + 1); } continue; }
                for (int i = q.from; i < q.from + q.count; i++)
                {
                    float3 p0 = tri[i * 3], e1 = tri[i * 3 + 1] - p0, e2 = tri[i * 3 + 2] - p0, pv = math.cross(d, e2); float det = math.dot(e1, pv); if (math.abs(det) < 1e-14f) continue; float id = 1f / det; float3 tv = o - p0; float x = math.dot(tv, pv) * id; if (x < 0 || x > 1) continue;
                    var qv = math.cross(tv, e1); float y = math.dot(d, qv) * id; if (y < 0 || x + y > 1) continue; float t = math.dot(e2, qv) * id; if (t > 1e-6f && t < best) best = t;
                }
            }
            return best;
        }
    }

    // ------------------------------------------------------------------ what came of it, in numbers

    /// <summary>For a trial project: every model under the catalogue folder, how many points it has now and how its shade is spread.</summary>
    public static void Report()
    {
        foreach (var id in AssetDatabase.FindAssets("t:Model", new[] { Root.TrimEnd('/') }))
        {
            var path = AssetDatabase.GUIDToAssetPath(id); int pts = 0, bare = 0; var r = new List<float>(); float e = 0, low = 0;
            foreach (var m in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>()) { var c = m.colors32; pts += m.vertexCount; if (c.Length == 0) { bare += m.vertexCount; continue; } int odd = c.Count(q => Mathf.Abs(q.r - q.g) > 3 || Mathf.Abs(q.r - q.b) > 3), held = c.Count(q => q.a < 254); if (path.Contains("/own_")) Debug.Log($"[PaintedLight] own colors {path}: {odd} of {c.Length} points not grey, {held} sway"); foreach (var q in c) { float x = Mathf.Max(1, q.r); r.Add(q.r / 255f); e = Mathf.Max(e, (q.r - q.g) / x); low = Mathf.Max(low, (q.r - q.b) / x); } }
            r.Sort(); string P(float f) => r.Count == 0 ? "-" : r[Mathf.Min(r.Count - 1, (int)(f * r.Count))].ToString("0.00"); Debug.Log($"[PaintedLight] {path}: {pts} points ({bare} bare), open: darkest {P(0)}, tenth {P(0.1f)}, middle {P(0.5f)}, most {P(0.95f)}; edge up to {e:0.00}, low up to {low:0.00}");
        }
    }
}
