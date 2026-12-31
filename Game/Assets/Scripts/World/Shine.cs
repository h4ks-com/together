using System;
using System.Collections.Generic;
using UnityEngine;

namespace Together.World
{
    /// <summary>What shines on a model, made fit to be seen from further away. A glowing spot narrower than a dot of the picture is hit in one picture and missed in the next as the
    /// eye moves, and with the glow round everything bright that becomes a flash. So every corner of a model is told how wide the shining patch is that it belongs to, and how much
    /// light its surroundings give all together; the shaders (seaShine in SeaThing.hlsl) go over from the one to the other before the patch gets that small in the eye.</summary>
    public static class Shine
    {
        /// <summary>Patches wider than this (m) count as this wide.</summary>
        public const float Widest = 0.5f;
        const float Dark = 0.02f;

        static float Most(Vector3 v) => Mathf.Max(v.x, Mathf.Max(v.y, v.z));

        /// <summary>For every corner (its place, its own light): how wide its patch is, and the light of its surroundings.</summary>
        public static void Of(Vector3[] p, Vector3[] light, int[] faces, out float[] wide, out Vector3[] round)
        {
            int n = p.Length; wide = new float[n]; round = new Vector3[n]; var lum = new float[n]; float most = 0; Vector3 lo = p[0], hi = p[0];
            for (int i = 0; i < n; i++) { lum[i] = Most(light[i]); most = Mathf.Max(most, lum[i]); lo = Vector3.Min(lo, p[i]); hi = Vector3.Max(hi, p[i]); }
            if (most < Dark) { for (int i = 0; i < n; i++) { wide[i] = Widest; round[i] = light[i]; } return; }

            // ---- patches: corners next to each other that shine about equally (a corner may be there twice, once for each side of an edge)
            var up = new int[n]; for (int i = 0; i < n; i++) up[i] = i; int Root(int i) { while (up[i] != i) { up[i] = up[up[i]]; i = up[i]; } return i; }
            void Join(int a, int b) { float x = lum[a], y = lum[b], top = Mathf.Max(x, y); if (top < Dark || Mathf.Min(x, y) < top * 0.45f) return; a = Root(a); b = Root(b); if (a != b) up[a] = b; }
            var size = hi - lo; float grid = 1048575f / Mathf.Max(1e-4f, Mathf.Max(size.x, Mathf.Max(size.y, size.z))); var at = new Dictionary<long, int>(n);
            for (int i = 0; i < n; i++) { var q = (p[i] - lo) * grid; long key = (long)(q.x + 0.5f) << 42 | (long)(q.y + 0.5f) << 21 | (long)(q.z + 0.5f); if (at.TryGetValue(key, out int j)) Join(i, j); else at[key] = i; }
            var area = new float[n]; var thin = new float[n];
            for (int t = 0; t + 2 < faces.Length; t += 3)
            {
                int a = faces[t], b = faces[t + 1], c = faces[t + 2]; Vector3 e1 = p[b] - p[a], e2 = p[c] - p[a], e3 = p[c] - p[b]; float two = Vector3.Cross(e1, e2).magnitude, far = Mathf.Sqrt(Mathf.Max(e1.sqrMagnitude, Mathf.Max(e2.sqrMagnitude, e3.sqrMagnitude))), third = two / 6, high = third * (two / Mathf.Max(far, 1e-6f));
                area[a] += third; area[b] += third; area[c] += third; thin[a] += high; thin[b] += high; thin[c] += high; Join(a, b); Join(b, c); Join(a, c);
            }

            // ---- how wide each is: its surface by its length (a stripe is as wide as it is wide, however long), and never much wider than its own facets
            var sum = new float[n]; var slim = new float[n]; var least = new Vector3[n]; var last = new Vector3[n]; for (int i = 0; i < n; i++) { least[i] = Vector3.one * 1e9f; last[i] = Vector3.one * -1e9f; }
            for (int i = 0; i < n; i++) { if (lum[i] < Dark) continue; int r = Root(i); sum[r] += area[i]; slim[r] += thin[i]; least[r] = Vector3.Min(least[r], p[i]); last[r] = Vector3.Max(last[r], p[i]); }
            float all = 0, share = 0; var of = new float[n];
            for (int r = 0; r < n; r++) { if (sum[r] <= 0) continue; float length = Mathf.Max((last[r] - least[r]).magnitude, Mathf.Sqrt(sum[r]) * 0.4f); of[r] = Mathf.Clamp(Mathf.Min(sum[r] / (2 * length), 4 * slim[r] / sum[r]), 0.001f, Widest); all += of[r] * sum[r]; share += sum[r]; }
            float usual = share > 0 ? all / share : Widest; for (int i = 0; i < n; i++) wide[i] = lum[i] < Dark ? -1 : of[Root(i)] > 0 ? of[Root(i)] : usual;
            // (a dark corner beside a shining one goes over together with it)
            for (int t = 0; t + 2 < faces.Length; t += 3)
            {
                float w = 9; for (int k = 0; k < 3; k++) if (lum[faces[t + k]] >= Dark) w = Mathf.Min(w, wide[faces[t + k]]); if (w > 8) continue; for (int k = 0; k < 3; k++) { int i = faces[t + k]; if (lum[i] < Dark) wide[i] = wide[i] < 0 ? w : Mathf.Min(wide[i], w); }
            }
            for (int i = 0; i < n; i++) if (wide[i] < 0) wide[i] = usual;

            // ---- the light of the surroundings: of all the surface there, by how much of it there is
            float cell = Mathf.Clamp(size.magnitude * 0.10f, 0.05f, 0.45f); var box = new Dictionary<long, Vector4>(); long Key(int x, int y, int z) => (long)(x + 1048576) << 42 | (long)(y + 1048576) << 21 | (long)(uint)(z + 1048576);
            for (int i = 0; i < n; i++) { if (area[i] <= 0) continue; var q = (p[i] - lo) / cell; long key = Key((int)q.x, (int)q.y, (int)q.z); box.TryGetValue(key, out var v); float a = area[i]; box[key] = v + new Vector4(light[i].x * a, light[i].y * a, light[i].z * a, a); }
            for (int i = 0; i < n; i++)
            {
                var q = (p[i] - lo) / cell - Vector3.one * 0.5f; int x = Mathf.FloorToInt(q.x), y = Mathf.FloorToInt(q.y), z = Mathf.FloorToInt(q.z); float fx = q.x - x, fy = q.y - y, fz = q.z - z; var v = Vector4.zero;
                for (int k = 0; k < 8; k++) { int dx = k & 1, dy = k >> 1 & 1, dz = k >> 2; if (box.TryGetValue(Key(x + dx, y + dy, z + dz), out var w)) v += w * ((dx == 0 ? 1 - fx : fx) * (dy == 0 ? 1 - fy : fy) * (dz == 0 ? 1 - fz : fz)); }
                round[i] = v.w > 1e-9f ? new Vector3(v.x, v.y, v.z) / v.w : light[i];
            }
        }

        /// <summary>A light as four small numbers, as the files keep them: color squared, times how strong squared, times the hardest there is.</summary>
        public static uint Pack(Vector3 v, float hard)
        {
            float m = Mathf.Min(1, Most(v) / hard); if (m <= 1e-6f) return 0; float a = Mathf.Ceil(Mathf.Sqrt(m) * 255f) / 255f, q = hard * a * a; uint B(float x) => (uint)Mathf.Clamp(Mathf.Sqrt(Mathf.Clamp01(x / q)) * 255f + 0.5f, 0, 255); return B(v.x) | B(v.y) << 8 | B(v.z) << 16 | (uint)(a * 255f + 0.5f) << 24;
        }
        public static Vector3 Unpack(uint c, float hard) { float r = (c & 255) / 255f, g = (c >> 8 & 255) / 255f, b = (c >> 16 & 255) / 255f, a = (c >> 24) / 255f, k = a * a * hard; return new Vector3(r * r * k, g * g * k, b * b * k); }
        /// <summary>How wide, in one small number.</summary>
        public static uint Width(float wide) => (uint)Mathf.Clamp(Mathf.Sqrt(Mathf.Clamp01(wide / Widest)) * 255f + 0.5f, 1, 255);
    }
}
