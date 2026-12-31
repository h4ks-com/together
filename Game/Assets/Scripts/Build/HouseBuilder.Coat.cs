using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Together.Build
{
    /// <summary>
    /// The house as it was built (the scene's own model), dressed on the outside like the ones made from a plan (HouseBuilder.Outside.cs): its walls, foot, stone and roof in the
    /// town's sheets, and on them what a builder would have added: squared stones up the corners, a capped foot, deep sills, a stone frame round every window with a hood that throws
    /// shade, a corbel under the eaves, gutters and their pipes. Looks only: nothing of it is solid, and no wall, opening or color moves. Its pieces are named as the outside's are
    /// ("Facade_"), so that they go when the rest of it is put away. Made once, when the scene stands.
    /// </summary>
    public static partial class HouseBuilder
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void CoatAtStart() { SceneManager.sceneLoaded += (s, m) => Coat(); Coat(); }

        static void Coat()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null || GameObject.Find("House coat") != null) return; var roof = GameObject.Find("Roof_N"); if (roof == null) return;
            Mat(null);      // (what the house is painted with is gathered before any of it changes)
            foreach (var r in roof.transform.root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!(r.name.StartsWith("Facade_") || r.name.StartsWith("Roof_") || r.name.StartsWith("Porch_") || r.name == "Garden_Step")) continue; var ms = r.sharedMaterials; bool any = false;
                for (int i = 0; i < ms.Length; i++)
                {
                    string n = ms[i] != null ? ms[i].name : ""; var m = n.StartsWith("facade_render") ? Weathered(ms[i], "coat", 0, 1f) : n.StartsWith("facade_plinth") ? Weathered(ms[i], "coat_foot", 0, 1f) : n.StartsWith("facade_stone") ? Weathered(ms[i], "coat_stone", 2, 1f) : n.StartsWith("roof_tiles") ? Weathered(ms[i], "coat_roof", 7, 1f) : null;
                    if (m == null) continue; m.SetFloat("_Own", 1f); m.SetFloat("_Cull", 0f); ms[i] = m; any = true;      // (its north side is made inside out)
                }
                if (any) r.sharedMaterials = ms;
            }
            var d = PlanDoc.Built(); if (d.storeys.Count == 0) return; float W = 0, D = 0; foreach (var r in d.rooms) if (!r.Outdoor && !d.Underground(d.storeys.FirstOrDefault(s => s.id == r.storey))) { W = Mathf.Max(W, r.x1); D = Mathf.Max(D, r.y1); } if (W < 5 || D < 5) return;
            var b = new Boxes(); var pipes = new Sweep(); const float Ground = -0.34f; float top = 7.02f; var up = GameObject.Find("Facade_S"); if (up != null) top = Mathf.Min(top, up.GetComponent<Renderer>().bounds.max.y - 0.38f);
            foreach (char side in "NSEW")
            {
                bool x = side == 'N' || side == 'S'; float len = x ? W : D, line = side == 'N' ? D : side == 'E' ? W : 0, sign = side == 'N' || side == 'E' ? 1 : -1;
                // (a, b: along the side; d0, d1: how far out from the wall's face)
                void B(float a, float e, float d0, float d1, float z0, float z1, int sub = 0) { float p = line + sign * (FT + d0), q = line + sign * (FT + d1); if (x) b.Add(a, Mathf.Min(p, q), z0, e, Mathf.Max(p, q), z1, sub); else b.Add(Mathf.Min(p, q), a, z0, Mathf.Max(p, q), e, z1, sub); }
                var ops = new List<(float a, float b, float zb, float zt)>(); foreach (var o in d.openings) { var st = d.storeys.FirstOrDefault(s => s.id == o.storey); if (st == null || d.Underground(st) || o.kind == "walkthrough" || (o.axis == 'y') != x || Mathf.Abs(o.pos - line) > 0.3f) continue; ops.Add((o.at - o.w / 2, o.at + o.w / 2, st.z + o.zb, st.z + o.zt)); }
                var gaps = ops.Select(o => (o.a - 0.16f, o.b + 0.16f, o.zb - 0.35f, o.zt + 0.3f)).ToList();
                void Run(float z0, float z1, float out_, int sub) { foreach (var s in Solid(-FT - out_, len + FT + out_, z0, z1, gaps)) B(s.a, s.b, -0.01f, out_, s.z0, s.z1, sub); }
                Run(Ground, 0.50f, 0.055f, 1); Run(0.50f, 0.565f, 0.085f, 0);      // the foot and its cap
                Run(3.055f, 3.115f, 0.062f, 0); Run(3.115f, 3.215f, 0.080f, 0); Run(3.215f, 3.25f, 0.105f, 0);      // the band between the floors
                if (x) { Run(top, top + 0.10f, 0.045f, 2); Run(top + 0.10f, top + 0.20f, 0.090f, 2); }      // the corbel
                float qTop = top - 0.01f; int k = 0; for (float z = 0.575f; z < qTop - 0.1f; z += 0.29f, k++)
                {
                    float z1 = Mathf.Min(z + 0.278f, qTop); if (z1 > 3.04f && z < 3.26f) continue; bool wide = (k & 1) == 0 == x; float l = wide ? 0.46f : 0.27f;
                    foreach (bool low in new[] { true, false }) { float a = low ? -FT - 0.032f : len + FT - l, e = low ? -FT + l : len + FT + 0.032f; if (gaps.Any(g => g.Item1 < e && g.Item2 > a && g.Item3 < z1 && g.Item4 > z)) continue; B(a, e, -0.01f, 0.032f, z, z1, 0); }
                }
                foreach (var o in ops)
                {
                    if (o.zb % 3.3f < 0.3f && o.zb < 6f) continue;      // (doorways have their own)
                    B(o.a - 0.15f, o.b + 0.15f, -0.16f, 0.125f, o.zb - 0.095f, o.zb + 0.006f, 0); B(o.a - 0.12f, o.b + 0.12f, -0.01f, 0.085f, o.zb - 0.145f, o.zb - 0.095f, 0);      // the sill, and what carries it
                    B(o.a - 0.13f, o.a + 0.004f, -0.12f, 0.036f, o.zb, o.zt, 0); B(o.b - 0.004f, o.b + 0.13f, -0.12f, 0.036f, o.zb, o.zt, 0);      // the stones up its sides, round into the opening
                    B(o.a - 0.17f, o.b + 0.17f, -0.12f, 0.050f, o.zt - 0.004f, o.zt + 0.20f, 0); B(o.a - 0.21f, o.b + 0.21f, -0.01f, 0.115f, o.zt + 0.20f, o.zt + 0.25f, 0);      // the lintel and its hood
                }
                if (!x) continue; var fa = GameObject.Find("Roof_Fascia_" + side); if (fa == null) continue; var box = fa.GetComponent<Renderer>().bounds;      // the gutter hangs before the fascia
                float gz = box.min.y + 0.13f, gw = side == 'N' ? box.min.z - 0.062f : box.max.z + 0.062f; pipes.Gutter(new Vector3(box.min.x, gz, gw), new Vector3(box.max.x, gz, gw), 0.075f);
                float wall = -(line + sign * (FT + 0.135f)); foreach (float at in new[] { -0.05f, -box.min.x - 0.75f })
                {
                    if (gaps.Any(g => g.Item1 - 0.05f < at && g.Item2 + 0.05f > at)) continue; pipes.Pipe(new List<Vector3> { new Vector3(-at, gz - 0.06f, gw), new Vector3(-at, gz - 0.16f, gw), new Vector3(-at, gz - 0.52f, wall), new Vector3(-at, 0.02f, wall), new Vector3(-at, -0.12f, wall - sign * 0.10f) }, 0.042f);
                    for (float z = 1.2f; z < gz - 0.8f; z += 1.6f) pipes.Pipe(new[] { new Vector3(-at, z, wall + sign * 0.13f), new Vector3(-at, z + 0.001f, wall) }, 0.018f, 4);
                }
            }
            var hold = new GameObject("House coat"); var tone = Mat("facade_render", "F1DCC6"); var foot = Mat("facade_plinth", "B79F95"); var go = b.Make("Facade_coat", hold.transform, false, Stone(), Weathered(foot, "coat_foot", 0, 1f) ?? foot, Weathered(tone, "coat", 0, 1f) ?? tone); if (go != null) go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            var gu = pipes.Make("Roof_coat_gutters", hold.transform, Leadwork()); Debug.Log($"[House] the built house has its coat ({(go == null ? 0 : go.GetComponent<MeshFilter>().sharedMesh.vertexCount)} points)");
        }
    }
}
