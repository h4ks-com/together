using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.Build
{
    /// <summary>
    /// Builds the street's hedges. Every straight run of the lattice becomes one or more pieces of hedge whose ends are
    /// worked out from what meets them (a free end is rounded, a corner or a junction is covered once, the through hedge
    /// owns the junction), then cut into 2 m modules. Near the camera each module is the street's own street_hedge model
    /// (turned, stretched and jostled a little so a run does not repeat); further off, and in the map view, a hedge body
    /// is drawn as noise-lumped extruded mesh, one mesh for each 6 m of street, about twenty times lighter. Arches are
    /// leafy lintels, gates the street's garden gate. Each piece is solid (one box, so the AI's map of where it can
    /// walk takes it in with the rest of the street).
    /// </summary>
    public static class HedgeBuilder
    {
        public const float ChunkSize = 6f, NearIn = 9f, NearOut = 12f, ModuleLength = 2f, ArchRise = 2.1f;
        const float T = HedgeDoc.Thick, Overlap = 0.12f;

        /// <summary>One straight length of hedge in plan: from a to b, each end with its own shape.</summary>
        public struct Piece
        {
            public Vector2 a, b; public int axis, h; public bool roundA, roundB;
            public float Length => Vector2.Distance(a, b);
            public PlanDoc.Rect4 Footprint => new PlanDoc.Rect4(Mathf.Min(a.x, b.x) - (axis == 1 ? T / 2 : 0), Mathf.Min(a.y, b.y) - (axis == 0 ? T / 2 : 0), Mathf.Max(a.x, b.x) + (axis == 1 ? T / 2 : 0), Mathf.Max(a.y, b.y) + (axis == 0 ? T / 2 : 0));
        }

        public struct Measured { public int pieces, modules, chunks, boxes, archs, gates, trisFar, trisNear, drawsFar, drawsNear; public float ms; }
        public static Measured Last;

        // ------------------------------------------------------------------ how hedges end

        /// <summary>
        /// How far past (or short of) a node a run reaches at its end there, and whether the end is rounded. A node is
        /// owned by one direction: the horizontal runs own it unless a vertical hedge goes right through it and no
        /// horizontal does. The owner covers the node's square (a lone end reaches half a hedge past the node, a pair meet at
        /// its middle); the other direction stops at the owner's face, a hand's width inside it.
        /// </summary>
        public static (float ext, bool round) EndOf(HedgeDoc doc, int i, int j, int axis)
        {
            int h = (doc.HedgeLeaving(i, j, 0) ? 1 : 0) + (doc.HedgeLeaving(i, j, 2) ? 1 : 0);
            int v = (doc.HedgeLeaving(i, j, 1) ? 1 : 0) + (doc.HedgeLeaving(i, j, 3) ? 1 : 0);
            bool ownerH = h > 0 && !(v == 2 && h < 2);
            if (axis == 0)
            {
                if (!ownerH) return (0, false);
                return h == 1 ? (T / 2, v == 0) : (0, false);
            }
            if (ownerH) return (-(T / 2 - Overlap), false);
            return v == 1 ? (T / 2, h == 0) : (0, false);
        }

        /// <summary>The pieces of hedge (real hedge, not arches or gates) the lattice makes.</summary>
        public static List<Piece> Pieces(HedgeDoc doc)
        {
            var list = new List<Piece>();
            foreach (var r in doc.Runs())
            {
                if (r.kind != HedgeDoc.KHedge) continue;
                var dir = r.axis == 0 ? Vector2.right : Vector2.up;
                var (e0, r0) = EndOf(doc, r.i, r.j, r.axis);
                var (e1, r1) = EndOf(doc, r.EndI, r.EndJ, r.axis);
                var a = HedgeDoc.Pos(r.i, r.j) - dir * e0; var b = HedgeDoc.Pos(r.EndI, r.EndJ) + dir * e1;
                if (Vector2.Distance(a, b) < 0.08f) continue;
                list.Add(new Piece { a = a, b = b, axis = r.axis, h = r.h, roundA = r0, roundB = r1 });
            }
            return list;
        }

        // ------------------------------------------------------------------ noise, for the lumps in a hedge

        static float Hash(int x, int y, int z)
        {
            uint h = (uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)(z * 83492791);
            h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
            return (h & 0xFFFF) / 65535f;
        }

        /// <summary>Smooth value noise, -1 to 1.</summary>
        static float Noise(Vector3 p)
        {
            int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y), z = Mathf.FloorToInt(p.z);
            float fx = p.x - x, fy = p.y - y, fz = p.z - z;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy); fz = fz * fz * (3 - 2 * fz);
            float L(float a, float b, float t) => a + (b - a) * t;
            float c00 = L(Hash(x, y, z), Hash(x + 1, y, z), fx), c10 = L(Hash(x, y + 1, z), Hash(x + 1, y + 1, z), fx);
            float c01 = L(Hash(x, y, z + 1), Hash(x + 1, y, z + 1), fx), c11 = L(Hash(x, y + 1, z + 1), Hash(x + 1, y + 1, z + 1), fx);
            return L(L(c00, c10, fy), L(c01, c11, fy), fz) * 2f - 1f;
        }

        static float Rand(int a, int b, int c, int salt) => Hash(a * 31 + salt, b * 17 - salt, c + salt * 7);

        // ------------------------------------------------------------------ the far (and map) look: an extruded, lumpy body

        public sealed class Acc
        {
            public readonly List<Vector3> v = new List<Vector3>(); public readonly List<Vector2> uv = new List<Vector2>(); public readonly List<Color32> c = new List<Color32>();
            public readonly List<int>[] t = { new List<int>(), new List<int>(), new List<int>() };
            public int Tris => (t[0].Count + t[1].Count + t[2].Count) / 3;
            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name };
                if (v.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetColors(c);
                int subs = t[1].Count + t[2].Count == 0 ? 1 : 3; mesh.subMeshCount = subs;
                for (int i = 0; i < subs; i++) mesh.SetTriangles(t[i], i);
                mesh.RecalculateNormals(); mesh.RecalculateBounds();
                return mesh;
            }
        }

        /// <summary>A length of hedge body from p0 to p1 (plan), width across, its bottom and top given along it (0..1).</summary>
        internal static void Body(Acc acc, int sub, Vector2 p0, Vector2 p1, float width, Func<float, Vector2> zr, bool round0, bool round1, float noiseAmp)
        {
            float len = Vector2.Distance(p0, p1);
            if (len < 0.04f) return;
            var dir = (p1 - p0) / len; var perp = new Vector2(-dir.y, dir.x);
            float R = Mathf.Min(0.22f, len / 2);
            var st = new List<float>();
            int n = Mathf.Max(1, Mathf.RoundToInt(len / 0.28f));
            for (int k = 0; k <= n; k++) { float s = len * k / n; if ((round0 && s < R - 0.01f) || (round1 && s > len - R + 0.01f)) continue; st.Add(s); }
            if (round0) foreach (float d in new[] { 0f, 0.03f, 0.08f, 0.15f, R }) st.Add(Mathf.Min(d, R));
            if (round1) foreach (float d in new[] { 0f, 0.03f, 0.08f, 0.15f, R }) st.Add(len - Mathf.Min(d, R));
            st.Sort();
            for (int k = st.Count - 1; k > 0; k--) if (st[k] - st[k - 1] < 0.004f) st.RemoveAt(k);
            int ringN = -1; int firstV = acc.v.Count;
            var rings = new List<int>();
            var cw = new Vector3(); // (unused)
            for (int si = 0; si < st.Count; si++)
            {
                float s = st[si], frac = s / len;
                var zz = zr(frac); float zb = zz.x, zt = zz.y, H = zt - zb;
                float f = 1f;
                if (round0 && s < R) f = Mathf.Min(f, Mathf.Sqrt(Mathf.Max(0, 1 - (R - s) * (R - s) / (R * R))));
                if (round1 && len - s < R) f = Mathf.Min(f, Mathf.Sqrt(Mathf.Max(0, 1 - (R - (len - s)) * (R - (len - s)) / (R * R))));
                float W2 = width / 2, rc = Mathf.Min(0.18f, H * 0.4f, W2 * 0.9f);
                int ns = Mathf.Max(1, Mathf.RoundToInt(H / 0.7f));
                var prof = new List<(float u, float z, float nu, float nz)>();
                for (int k = 0; k < ns; k++) prof.Add((-W2, zb + (H - rc) * k / ns, -1, 0));
                for (int k = 0; k <= 3; k++) { float th = (180 - 30 * k) * Mathf.Deg2Rad; prof.Add((-W2 + rc + rc * Mathf.Cos(th), zt - rc + rc * Mathf.Sin(th), Mathf.Cos(th), Mathf.Sin(th))); }
                for (int k = 0; k <= 3; k++) { float th = (90 - 30 * k) * Mathf.Deg2Rad; prof.Add((W2 - rc + rc * Mathf.Cos(th), zt - rc + rc * Mathf.Sin(th), Mathf.Cos(th), Mathf.Sin(th))); }
                for (int k = ns - 1; k >= 0; k--) prof.Add((W2, zb + (H - rc) * k / ns, 1, 0));
                if (ringN < 0) ringN = prof.Count;
                float cz = (zb + zt) / 2;
                var along = p0 + dir * s;
                rings.Add(acc.v.Count);
                for (int k = 0; k < prof.Count; k++)
                {
                    var (u, z, nu, nz) = prof[k];
                    float uu = u * f, zq = cz + (z - cz) * f;
                    var plan = along + perp * uu;
                    float zrel = Mathf.Clamp01((z - zb) / Mathf.Max(0.01f, H));
                    var probe = new Vector3(plan.x, zq, plan.y);
                    float bump = (Noise(probe * 3.3f) * 0.65f + Noise(probe * 8.1f + new Vector3(5.2f, 1.3f, 9.1f)) * 0.35f) * 0.07f * noiseAmp * Mathf.SmoothStep(0.04f, 0.22f, zrel) * f;
                    plan += perp * (nu * bump); zq += nz * bump;
                    acc.v.Add(PlanDoc.World(plan.x, plan.y, zq));
                    float shade = (0.8f + 0.2f * (Noise(probe * 2.1f + new Vector3(3, 7, 1)) * 0.5f + 0.5f)) * (0.72f + 0.28f * Mathf.SmoothStep(0f, 0.35f, zrel));
                    byte sb = (byte)(Mathf.Clamp01(shade) * 255);
                    acc.c.Add(new Color32(sb, sb, sb, 255));
                    acc.uv.Add(new Vector2(s * 0.5f, k * 0.4f));
                }
            }
            // faces between neighbouring rings, wound outward whichever way the map turns the world
            var tri = acc.t[sub];
            int m = ringN;
            bool flip = false;
            {
                int sMid = Mathf.Max(1, rings.Count / 2), kTop = m / 2;
                int a = rings[sMid - 1] + kTop, b = rings[sMid - 1] + kTop + 1, c = rings[sMid] + kTop + 1;
                var nrm = Vector3.Cross(acc.v[b] - acc.v[a], acc.v[c] - acc.v[a]);
                var centre = acc.v[rings[sMid] + 0] * 0.5f + acc.v[rings[sMid] + m - 1] * 0.5f; centre.y = (acc.v[rings[sMid] + kTop].y + centre.y) / 2 - 0.2f;
                flip = Vector3.Dot(nrm, acc.v[a] - centre) < 0;
            }
            for (int si = 1; si < rings.Count; si++)
                for (int k = 0; k + 1 < m; k++)
                {
                    int a = rings[si - 1] + k, b = rings[si - 1] + k + 1, c = rings[si] + k + 1, d = rings[si] + k;
                    if (flip) { tri.Add(a); tri.Add(c); tri.Add(b); tri.Add(a); tri.Add(d); tri.Add(c); }
                    else { tri.Add(a); tri.Add(b); tri.Add(c); tri.Add(a); tri.Add(c); tri.Add(d); }
                }
        }

        // ------------------------------------------------------------------ the near look: the street's own hedge model

        struct Part { public Mesh mesh; public int sub; public Material mat; public Matrix4x4 local; }
        static readonly Dictionary<string, Part[]> _parts = new Dictionary<string, Part[]>();

        static Part[] PartsOf(string id)
        {
            if (_parts.TryGetValue(id, out var have) && (have.Length == 0 || have[0].mesh != null)) return have;
            var prefab = StreetBuilder.Prefab(id);
            var list = new List<Part>();
            if (prefab != null)
                foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>())
                {
                    var r = mf.GetComponent<MeshRenderer>();
                    if (r == null || mf.sharedMesh == null || mf.name.Contains("__at_")) continue;
                    for (int sub = 0; sub < mf.sharedMesh.subMeshCount && sub < r.sharedMaterials.Length; sub++)
                        if (r.sharedMaterials[sub] != null) list.Add(new Part { mesh = mf.sharedMesh, sub = sub, mat = r.sharedMaterials[sub], local = prefab.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix });
                }
            return _parts[id] = list.ToArray();
        }

        /// <summary>The model's triangles for one placement.</summary>
        public static int ModelTris(string id) => PartsOf(id).Sum(p => (int)p.mesh.GetIndexCount(p.sub) / 3);

        static GameObject Combine(string name, Transform parent, string id, List<Matrix4x4> placements, bool shadows)
        {
            var parts = PartsOf(id);
            if (parts.Length == 0 || placements.Count == 0) return null;
            var by = new Dictionary<Material, List<CombineInstance>>();
            foreach (var pl in placements)
                foreach (var p in parts)
                {
                    if (!by.TryGetValue(p.mat, out var list)) by[p.mat] = list = new List<CombineInstance>();
                    list.Add(new CombineInstance { mesh = p.mesh, subMeshIndex = p.sub, transform = pl * p.local });
                }
            var combos = new List<CombineInstance>(); var mats = new List<Material>();
            foreach (var kv in by)
            {
                var one = new Mesh { indexFormat = IndexFormat.UInt32 };
                one.CombineMeshes(kv.Value.ToArray(), true, true);
                combos.Add(new CombineInstance { mesh = one, transform = Matrix4x4.identity }); mats.Add(kv.Key);
            }
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            mesh.CombineMeshes(combos.ToArray(), false, false);
            foreach (var c in combos) UnityEngine.Object.Destroy(c.mesh);
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var rend = go.AddComponent<MeshRenderer>();
            rend.sharedMaterials = mats.ToArray();
            rend.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        static float YawAlong(Vector2 mapDir) => Mathf.Atan2(mapDir.y, -mapDir.x) * Mathf.Rad2Deg;

        // ------------------------------------------------------------------ one chunk of hedge

        public class Chunk
        {
            public Vector3 centre;
            public GameObject far, near;
            public readonly List<Matrix4x4> mods = new List<Matrix4x4>();
            public Acc acc = new Acc();
        }

        static Material[] _leaves;
        static Material[] Leaves()
        {
            if (_leaves != null && _leaves.All(m => m != null)) return _leaves;
            var found = PartsOf("street_hedge").Select(p => p.mat).Distinct().ToList();
            Material Pick(string key, string hex) => found.FirstOrDefault(m => m.name.Contains(key)) ?? found.FirstOrDefault() ?? HouseBuilder.Material("plant_street_" + key, hex);
            _leaves = new[] { Pick("leaf_a", "5E9A56"), Pick("leaf_b", "4C8750"), Pick("leaf_c", "7DB567") };
            return _leaves;
        }

        static int LeafFor(float r) => r < 0.55f ? 1 : r < 0.8f ? 0 : 2;

        // ------------------------------------------------------------------ all of it

        public static Transform Build(StreetDoc d, StreetBuilder.Land land, Transform parent)
        {
            Last = default;
            var doc = d.hedges;
            if (doc == null || doc.Count == 0) return null;
            float t0 = Time.realtimeSinceStartup;
            var holder = new GameObject("Hedges").transform;
            holder.SetParent(parent, false);
            // (with real leaves over it the body lies a little under them, all of one color: World/Hedges.cs)
            bool leafy = Together.World.Hedges.Body != null; float under = leafy ? Together.World.Hedges.Under : 0; var row = new List<Together.World.Hedges.Line>();
            var chunks = new Dictionary<(int, int), Chunk>();
            var solids = new Dictionary<(int, int), GameObject>();
            var fixedAcc = new Acc();
            var gates = new List<Matrix4x4>();
            Chunk ChunkOf(Vector2 p)
            {
                var key = (Mathf.FloorToInt(p.x / ChunkSize), Mathf.FloorToInt(p.y / ChunkSize));
                if (!chunks.TryGetValue(key, out var c))
                    chunks[key] = c = new Chunk { centre = PlanDoc.World((key.Item1 + 0.5f) * ChunkSize, (key.Item2 + 0.5f) * ChunkSize, land.Z(new Vector2((key.Item1 + 0.5f) * ChunkSize, (key.Item2 + 0.5f) * ChunkSize)) + 1f) };
                return c;
            }
            void Solid(Vector2 a, Vector2 b, float z0, float z1, float across)
            {
                var mid = (a + b) / 2;
                var key = (Mathf.FloorToInt(mid.x / ChunkSize), Mathf.FloorToInt(mid.y / ChunkSize));
                if (!solids.TryGetValue(key, out var go)) { go = new GameObject($"Solid_{key.Item1}_{key.Item2}"); go.transform.SetParent(holder, false); solids[key] = go; }
                var box = go.AddComponent<BoxCollider>();
                float alongX = Mathf.Abs(b.x - a.x), alongY = Mathf.Abs(b.y - a.y);
                box.center = PlanDoc.World(mid.x, mid.y, (z0 + z1) / 2);
                box.size = new Vector3(Mathf.Max(alongX, across), z1 - z0, Mathf.Max(alongY, across));
            }
            var pieces = Pieces(doc);
            int modules = 0, pi = 0;
            foreach (var p in pieces)
            {
                float len = p.Length; var dir = (p.b - p.a) / len;
                float H = HedgeDoc.Heights[p.h];
                if (leafy) { var pc = p; row.Add(new Together.World.Hedges.Line { a = p.a, b = p.b, wide = T, z = t => { float g = land.Z(Vector2.Lerp(pc.a, pc.b, t)); return new Vector2(g, g + H); }, endA = p.roundA, endB = p.roundB }); }
                int n = Mathf.Max(1, Mathf.RoundToInt(len / ModuleLength));
                float each = len / n;
                int seedA = Mathf.RoundToInt(p.a.x * 2), seedB = Mathf.RoundToInt(p.a.y * 2);
                for (int k = 0; k < n; k++)
                {
                    var q0 = p.a + dir * (each * k); var q1 = p.a + dir * (each * (k + 1)); var mid = (q0 + q1) / 2;
                    float r1 = Rand(seedA, seedB, k, 1), r2 = Rand(seedA, seedB, k, 2), r3 = Rand(seedA, seedB, k, 3), r4 = Rand(seedA, seedB, k, 4);
                    var ch = ChunkOf(mid);
                    // far: a lumpy body, its own green
                    Func<float, Vector2> zr = t => { float g = land.Z(Vector2.Lerp(q0, q1, t)); return new Vector2(g - 0.12f, leafy ? g + H - under : g + H * (0.97f + 0.05f * r2)); };
                    Body(ch.acc, leafy ? 0 : LeafFor(r1), q0, q1, leafy ? T - under * 2 : T * (1.02f + 0.06f * r3), zr, k == 0 && p.roundA, k == n - 1 && p.roundB, leafy ? 0.45f : 1f);
                    // near: the street's model, this way or that, a little taller or thinner
                    float left = k > 0 ? 0.08f : 0, right = k < n - 1 ? 0.08f : 0;
                    var c = mid + dir * ((right - left) / 2);
                    float span = each + left + right;
                    var scale = new Vector3(span / 2.32f * (0.98f + 0.04f * r3), H / 1.2f * (0.96f + 0.08f * r2), (1.0f + 0.14f * r4) * (T / 0.6f));
                    float gz = land.Z(c) - 0.06f;
                    ch.mods.Add(Matrix4x4.TRS(PlanDoc.World(c.x, c.y, gz), Quaternion.Euler(0, YawAlong(dir) + (r1 > 0.5f ? 180 : 0), 0), scale));
                    modules++;
                }
                float gm = Mathf.Min(land.Z(p.a), land.Z(p.b), land.Z((p.a + p.b) / 2));
                Solid(p.a, p.b, gm - 0.4f, gm + H, T);
                pi++;
            }
            // arches and gates
            int archs = 0, gateN = 0;
            foreach (var r in doc.Runs())
            {
                if (r.kind == HedgeDoc.KHedge) continue;
                var dir = r.axis == 0 ? Vector2.right : Vector2.up;
                var a = HedgeDoc.Pos(r.i, r.j); var b = HedgeDoc.Pos(r.EndI, r.EndJ);
                float g = land.Z((a + b) / 2), span = Vector2.Distance(a, b);
                if (r.kind == HedgeDoc.KGate)
                {
                    var mid = (a + b) / 2;
                    var across = new Vector2(-dir.y, dir.x);
                    float yaw = Mathf.Atan2(-across.x, -across.y) * Mathf.Rad2Deg;
                    var prefab = StreetBuilder.Prefab("street_gate");
                    float front = 0;
                    if (prefab != null) foreach (var tr in prefab.GetComponentsInChildren<Transform>(true)) if (tr.name.EndsWith("__at_front")) { var l = prefab.transform.InverseTransformPoint(tr.position); l.y = 0; if (l.sqrMagnitude > 1e-6f) front = Mathf.Atan2(l.x, l.z) * Mathf.Rad2Deg; }
                    gates.Add(Matrix4x4.TRS(PlanDoc.World(mid.x, mid.y, g), Quaternion.Euler(0, yaw - front, 0), Vector3.one));
                    gateN++;
                    continue;
                }
                // an arch: a lintel curving over the opening, springing from the hedge ends (columns first, if the hedge is low)
                var lo = a - dir * 0.3f; var hi = b + dir * 0.3f;
                Func<float, Vector2> arch = t => { float u = t * 2 - 1; float zb = g + ArchRise + 0.32f * (1 - u * u); return new Vector2(zb, zb + 0.5f); };
                if (leafy) row.Add(new Together.World.Hedges.Line { a = lo, b = hi, wide = T, z = arch, endA = false, endB = false });
                Body(fixedAcc, leafy ? 0 : 1, lo, hi, T - under * 2, t => { var z = arch(t); z.y -= under; return z; }, false, false, leafy ? 0.45f : 0.8f);
                float top = g + ArchRise + 0.85f;
                Solid(lo, hi, g + ArchRise, top, T);
                if (r.h < 2)
                    foreach (var node in new[] { a, b })
                    {
                        if (leafy) row.Add(new Together.World.Hedges.Line { a = node - dir * 0.3f, b = node + dir * 0.3f, wide = T, z = t => new Vector2(g, g + ArchRise + 0.4f), endA = true, endB = true });
                        Body(fixedAcc, leafy ? 0 : 1, node - dir * 0.3f, node + dir * 0.3f, T - under * 2, t => new Vector2(g - 0.12f, g + ArchRise + 0.4f - under), true, true, leafy ? 0.45f : 0.8f);
                        Solid(node - dir * 0.3f, node + dir * 0.3f, g - 0.3f, g + ArchRise + 0.4f, T);
                    }
                archs++;
            }
            // the meshes
            var leaves = leafy ? new[] { Together.World.Hedges.Body } : Leaves();
            if (leafy && row.Count > 0) { var hr = holder.gameObject.AddComponent<Together.World.Hedgerow>(); hr.leavesOnly = true; hr.lines.AddRange(row); }
            foreach (var kv in chunks)
            {
                var ch = kv.Value;
                var go = new GameObject($"Far_{kv.Key.Item1}_{kv.Key.Item2}");
                go.transform.SetParent(holder, false);
                go.AddComponent<MeshFilter>().sharedMesh = ch.acc.ToMesh(go.name);
                var rend = go.AddComponent<MeshRenderer>();
                rend.sharedMaterials = leaves;
                rend.shadowCastingMode = ShadowCastingMode.On;
                ch.far = go;
            }
            if (fixedAcc.v.Count > 0)
            {
                var go = new GameObject("Arches");
                go.transform.SetParent(holder, false);
                go.AddComponent<MeshFilter>().sharedMesh = fixedAcc.ToMesh("Arches");
                var rend = go.AddComponent<MeshRenderer>();
                rend.sharedMaterials = leaves; rend.shadowCastingMode = ShadowCastingMode.On;
            }
            if (gates.Count > 0) Combine("Gates", holder, "street_gate", gates, true);
            var lod = holder.gameObject.AddComponent<HedgeLod>();
            lod.chunks = chunks.Values.ToList();
            Last = new Measured { pieces = pieces.Count, modules = modules, chunks = chunks.Count, boxes = holder.GetComponentsInChildren<BoxCollider>().Length, archs = archs, gates = gateN, ms = (Time.realtimeSinceStartup - t0) * 1000f };
            var m = Measure(holder);
            Last.trisFar = m.trisFar; Last.drawsFar = m.drawsFar;
            Debug.Log($"[Hedges] built in {Last.ms:0} ms: {Last.pieces} pieces, {modules} modules in {Last.chunks} chunks, {Last.boxes} solid boxes, {archs} arches, {gateN} gates; far look {Last.trisFar} triangles in {Last.drawsFar} draws");
            return holder;
        }

        /// <summary>What is drawn now: triangles and draw calls of the far look (all chunks), and of the near look built so far.</summary>
        public static Measured Measure(Transform holder)
        {
            var m = new Measured();
            if (holder == null) return m;
            foreach (var mf in holder.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                int tris = 0, draws = 0; for (int s = 0; s < mf.sharedMesh.subMeshCount; s++) { int n = (int)mf.sharedMesh.GetIndexCount(s) / 3; tris += n; if (n > 0) draws++; }
                if (mf.name.StartsWith("Near")) { m.trisNear += tris; m.drawsNear += draws; }
                else { m.trisFar += tris; m.drawsFar += draws; }
            }
            return m;
        }

        /// <summary>Builds the near look of a chunk (and hides its far look).</summary>
        public static void MakeNear(Transform holder, Chunk ch)
        {
            if (ch.near != null) { ch.near.SetActive(true); if (ch.far != null) ch.far.SetActive(false); return; }
            ch.near = Combine("Near_" + ch.far.name.Substring(4), holder, "street_hedge", ch.mods, true);
            if (ch.near != null && ch.far != null) ch.far.SetActive(false);
        }

        public static void DropNear(Chunk ch)
        {
            if (ch.near != null)
            {
                var mf = ch.near.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null) UnityEngine.Object.Destroy(mf.sharedMesh);
                UnityEngine.Object.Destroy(ch.near); ch.near = null;
            }
            if (ch.far != null) ch.far.SetActive(true);
        }
    }

    /// <summary>Swaps each chunk of hedge between its far look and the street's model as the camera comes and goes.</summary>
    public class HedgeLod : MonoBehaviour
    {
        public List<HedgeBuilder.Chunk> chunks = new List<HedgeBuilder.Chunk>();
        /// <summary>Every chunk shows the model (for measuring the worst case).</summary>
        public bool allNear;
        float _next;

        void Update()
        {
            using var tookHere = Hitches.Took("gardens and pools");
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.25f;
            var cam = Camera.main;
            if (cam == null && !allNear) return;
            var eye = cam != null ? cam.transform.position : Vector3.zero;
            int built = 0;
            foreach (var ch in chunks)
            {
                float d = allNear ? 0 : Vector3.Distance(eye, ch.centre);
                bool has = ch.near != null && ch.near.activeSelf;
                if (!has && (allNear || Together.World.Hedges.Body == null) && d < HedgeBuilder.NearIn && (built < 1 || allNear)) { HedgeBuilder.MakeNear(transform, ch); built++; }
                else if (has && d > HedgeBuilder.NearOut && !allNear) HedgeBuilder.DropNear(ch);
            }
        }

        void OnDestroy()
        {
            foreach (var ch in chunks) if (ch.near != null) { var mf = ch.near.GetComponent<MeshFilter>(); if (mf != null && mf.sharedMesh != null) Destroy(mf.sharedMesh); }
            foreach (var ch in chunks) if (ch.far != null) { var mf = ch.far.GetComponent<MeshFilter>(); if (mf != null && mf.sharedMesh != null) Destroy(mf.sharedMesh); }
        }
    }
}
