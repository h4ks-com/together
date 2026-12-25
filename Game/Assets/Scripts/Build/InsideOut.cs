using System.Collections.Generic;
using UnityEngine;

namespace Together.Build
{
    /// <summary>
    /// Pieces of the house model made inside out (its north roof slope and what lies in it: the tiles, the fascia, the
    /// barge boards, the roof windows, the attic's lining: built in a mirrored frame, so every face looked inwards).
    /// To the physics an inside-out roof is a ceiling seen from below: whoever landed on the north side of the roof
    /// was held there as if under it, and every jump knocked their head. Each closed piece whose faces look inwards
    /// is stood on through a copy that looks outwards (only what is solid: how it is drawn is left be).
    /// </summary>
    public static class InsideOut
    {
        public static void Fix(GameObject root)
        {
            if (root == null) return;
            var watch = System.Diagnostics.Stopwatch.StartNew(); int looked = 0; var fixedOnes = new List<string>();
            foreach (var mc in root.GetComponentsInChildren<MeshCollider>(true))
            {
                var m = mc.sharedMesh; if (m == null || !m.isReadable || mc.convex) continue;
                looked++;
                bool mirrored = mc.transform.localToWorldMatrix.determinant < 0f;      // (a mirrored piece's faces turn round with it)
                if (!Inward(m, mirrored)) continue;
                var copy = new Mesh { name = m.name + " (outwards)", indexFormat = m.indexFormat };
                copy.SetVertices(m.vertices);
                var tris = m.triangles;
                for (int i = 0; i + 2 < tris.Length; i += 3) { int k = tris[i + 1]; tris[i + 1] = tris[i + 2]; tris[i + 2] = k; }
                copy.SetTriangles(tris, 0); copy.RecalculateBounds();
                mc.sharedMesh = null; mc.sharedMesh = copy;
                fixedOnes.Add(mc.name);
            }
            if (fixedOnes.Count > 0) Physics.SyncTransforms();
            Debug.Log($"[House] inside-out pieces: {fixedOnes.Count} of {looked} solid shapes now face outwards ({string.Join(", ", fixedOnes)}) in {watch.ElapsedMilliseconds} ms");
        }

        /// <summary>Do a closed shape's faces look inwards (its volume comes out below nought)? Only a shape closed all
        /// round (every edge met by its twin going the other way) has an inside to judge by: others are left be. The
        /// volume first (quick), the closing only for the few that come out inwards.</summary>
        public static bool Inward(Mesh m, bool mirrored)
        {
            var v = m.vertices; var t = m.triangles; if (t.Length < 12) return false;
            double vol = 0;
            for (int i = 0; i + 2 < t.Length; i += 3) vol += Vector3.Dot(v[t[i]], Vector3.Cross(v[t[i + 1]], v[t[i + 2]]));
            if (mirrored) vol = -vol;
            if (vol / 6.0 > -1e-6) return false;
            // the same corner is often several points (one per face for hard edges): weld by place
            var id = new int[v.Length]; var at = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < v.Length; i++) { var k = Vector3Int.RoundToInt(v[i] * 2000f); if (!at.TryGetValue(k, out int j)) at[k] = j = at.Count; id[i] = j; }
            var edges = new Dictionary<long, int>();
            for (int i = 0; i + 2 < t.Length; i += 3)
            {
                int p = id[t[i]], q = id[t[i + 1]], r = id[t[i + 2]];
                void E(int x, int y) { if (x == y) return; long key = (long)x << 32 | (uint)y; edges[key] = edges.TryGetValue(key, out int n) ? n + 1 : 1; }
                E(p, q); E(q, r); E(r, p);
            }
            int open = 0; foreach (var kv in edges) { long back = (kv.Key & 0xffffffffL) << 32 | (uint)(kv.Key >> 32); if (!edges.ContainsKey(back)) open++; }
            return open <= edges.Count * 0.02f;
        }
    }
}
