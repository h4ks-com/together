using System.Collections;
using System.Collections.Generic;
using Together.Town;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// Where the Deep Road comes up into the open at Valeyard Cross: its one track (the loop its trains turn round on beyond Canalside) lies
    /// between the great station's first two platforms, 0.30 m higher than the railway's, so that its lower trains meet them. Either way it goes
    /// on level to a little past the platforms, then down 1 in 25 between the walls of a narrow cutting to the headwall its tube begins in. The
    /// walls, their copings and the headwalls are modelled (Art/trains/great, sgl_*); a wall is modelled 8 m high and cut off here along the ground
    /// beside it. The ground itself is opened over the cuttings (Ground's holes).
    /// </summary>
    public static class DeepCross
    {
        /// <summary>From where a ramp begins: its first piece is so long, and so far on stands the headwall.</summary>
        const float Start = 20f, Face = 180f;
        /// <summary>The cutting's walls: their inner faces so far from its middle, and how thick they are.</summary>
        const float Wall = 3.0f, Thick = 0.9f;
        public static Deep.Station Station => Deep.OpenStations.Length > 0 ? Deep.OpenStations[0] : null;

        /// <summary>The holes in the ground over its cuttings (corners in the world's x and z): from where its floor comes down to the ground to the headwalls.</summary>
        public static IEnumerable<Vector2[]> GroundHoles()
        {
            foreach (var s in Deep.OpenStations)
                foreach (int sg in new[] { -1, 1 }) { float half = Wall + Thick / 2; Vector2 P(float a, float b) { var w = s.W(sg * a, b, 0); return new Vector2(w.x, w.z); } yield return new[] { P(s.level + 6f, -half), P(s.level + Face + 0.3f, -half), P(s.level + Face + 0.3f, half), P(s.level + 6f, half) }; }
        }

        /// <summary>Its rails and sleepers through the station and down both ramps, and the two cuttings, a part a frame. Under the great station's own
        /// frame (z along the tracks, x toward the main hall), whose origin is on the coast line's rails.</summary>
        public static IEnumerator Build(Transform t, Material mat, System.Func<bool> gone)
        {
            var s = Station; if (s == null) yield break; var mid = t.InverseTransformPoint(s.at);
            // ---- the track, a hundred meters at a time: the one that comes in, and the one that goes out from where it ends
            foreach (var name in new[] { "in", "out" })
            {
                if (!Deep.Tracks.TryGetValue(name, out var pts)) continue; var line = new List<Vector3>();
                foreach (var p in pts) { var q = t.InverseTransformPoint(p); if (Mathf.Abs(q.x - mid.x) < 0.5f && Mathf.Abs(q.z - mid.z) < s.level + Face + 1.4f) line.Add(q); }
                for (int i = 0; i + 1 < line.Count; i += 20) { Lay(t, mat, line.GetRange(i, Mathf.Min(21, line.Count - i)), name + " " + i / 20); yield return null; if (gone()) yield break; }
            }
            foreach (int sg in new[] { -1, 1 })
            {
                // the cutting's own frame: z down the ramp away from the station, x across it, as its pieces were made; its origin is on the rails where the ramp begins
                var f = new GameObject("The Deep Road's cutting").transform; f.SetParent(t, false); f.localPosition = mid + new Vector3(0, 0, sg * s.level); f.localRotation = Quaternion.Euler(0, sg > 0 ? 0 : 180, 0); float Y(float ks) => -s.ramp * ks;
                RailStations.Piece("sgl_start", f, Vector3.zero, 0); yield return null; if (gone()) yield break;
                float Top(float ks, int sd) { var q = f.TransformPoint(new Vector3(sd * (Wall + Thick + 0.6f), 0, ks)); return Rail.GroundAt(q.x, q.z) + 0.04f - f.position.y; }
                for (float ks = Start + 5f; ks < Face; ks += 10f)
                {
                    float y0 = Y(ks); var piece = RailStations.Piece("sgl_cutting", f, new Vector3(0, y0, ks), 0); if (piece == null) break;
                    // how high the ground stands over this length's own rail level at its two ends, either side
                    float[,] top = new float[2, 2]; for (int e = 0; e < 2; e++) for (int sd = 0; sd < 2; sd++) top[e, sd] = Mathf.Min(8.0f, Top(ks + (e == 0 ? -5f : 5f), sd == 0 ? -1 : 1) - y0);
                    foreach (var mf in piece.GetComponentsInChildren<MeshFilter>(true))
                    {
                        var src = mf.sharedMesh; var tm = mf.transform; if (src == null || !src.isReadable || !(tm.name.Contains("wall") || src.name.Contains("wall"))) continue;
                        float Over(Vector3 v) { var p = piece.transform.InverseTransformPoint(tm.TransformPoint(v)); int sd = p.x < 0 ? 0 : 1; float u = Mathf.Clamp01((p.z + 5f) / 10f); return p.y - Mathf.Lerp(top[0, sd], top[1, sd], u); }
                        mf.sharedMesh = Clip(src, Over);
                    }
                    foreach (var box in piece.GetComponentsInChildren<BoxCollider>(true)) { if (Mathf.Abs(box.center.x) < Wall - 0.5f) continue; int sd = box.center.x < 0 ? 0 : 1; float most = Mathf.Max(top[0, sd], top[1, sd]) + 0.05f, lo = box.center.y - box.size.y / 2, hi = Mathf.Min(box.center.y + box.size.y / 2, most); if (hi - lo < 0.05f) { box.enabled = false; Gone(box); continue; } box.center = new Vector3(box.center.x, (lo + hi) / 2, box.center.z); box.size = new Vector3(box.size.x, hi - lo, box.size.z); }
                    var lod = piece.GetComponent<LODGroup>(); if (lod != null) lod.RecalculateBounds();
                    for (int sd = 0; sd < 2; sd++)
                    {
                        float za = top[0, sd], zb = top[1, sd]; if (Mathf.Max(za, zb) < -0.4f) continue; float tilt = Mathf.Atan2(zb - za, 10f) * Mathf.Rad2Deg;
                        var cope = RailStations.Piece("sgl_cope", f, new Vector3(sd == 0 ? -Wall : Wall, y0 + (za + zb) / 2, ks), 0); if (cope != null) cope.transform.localRotation = sd == 1 ? Quaternion.Euler(-tilt, 0, 0) : Quaternion.Euler(tilt, 180, 0);
                    }
                    yield return null; if (gone()) yield break;
                }
                RailStations.Piece("sgl_portal", f, new Vector3(0, Y(Face), Face), 0); yield return null; if (gone()) yield break;
            }
        }
        static void Gone(Object o) { if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o); }

        /// <summary>The two rails of one track and its sleepers, along a line of points on the tops of its rails (in the frame of `t`).</summary>
        static void Lay(Transform t, Material mat, List<Vector3> line, string name)
        {
            var m = new Mason(); var o = line[0];
            Vector3 Right(Vector3 d) => Vector3.Cross(Vector3.up, new Vector3(d.x, 0, d.z).normalized);
            for (int i = 0; i + 1 < line.Count; i++)
            {
                Vector3 a = line[i] - o, b = line[i + 1] - o, d = b - a; float len = d.magnitude; if (len < 0.01f) continue; var r = Right(d);
                Vector3 ra = Right(i > 0 ? line[i + 1] - line[i - 1] : d), rb = Right(i + 2 < line.Count ? line[i + 2] - line[i] : d);
                foreach (float side in new[] { -Rail.Gauge / 2 - 0.035f, Rail.Gauge / 2 - 0.035f })
                {
                    Vector3 A(float x, float y) => a + ra * x + Vector3.up * y; Vector3 B(float x, float y) => b + rb * x + Vector3.up * y;
                    RailTrack.Q(m, A(side, 0), A(side + 0.07f, 0), B(side + 0.07f, 0), B(side, 0), Vector3.up, RailTrack.Bright);
                    RailTrack.Q(m, A(side, -0.15f), A(side, 0), B(side, 0), B(side, -0.15f), -r, RailTrack.Iron); RailTrack.Q(m, A(side + 0.07f, 0), A(side + 0.07f, -0.15f), B(side + 0.07f, -0.15f), B(side + 0.07f, 0), r, RailTrack.Iron);
                }
                var u = Vector3.Cross(d / len, r);
                for (float k = 0.35f; k < len; k += 0.7f)
                {
                    var c = Vector3.Lerp(a, b, k / len);
                    var was = m.Here; m.Onto(RailTrack.X(c + u * -0.28f), RailTrack.X(r), RailTrack.X(u)); m.Box(-1.3f, 1.3f, 0, 0.135f, -0.125f, 0.125f, RailTrack.Timber); m.Here = was;
                }
            }
            var g = new GameObject("rails " + name); g.transform.SetParent(t, false); g.transform.localPosition = o; g.AddComponent<MeshFilter>().sharedMesh = m.Make("deep road rails " + name); g.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        /// <summary>A mesh without what of it lies over a surface (over: how far a point of the mesh is over it; under it is kept): triangles that
        /// cross it are cut along it.</summary>
        public static Mesh Clip(Mesh src, System.Func<Vector3, float> over)
        {
            var v = src.vertices; var nr = src.normals; var uv = src.uv; bool hasN = nr.Length == v.Length, hasU = uv.Length == v.Length; var d = new float[v.Length]; for (int i = 0; i < v.Length; i++) d[i] = over(v[i]);
            var ov = new List<Vector3>(v.Length); var on = new List<Vector3>(v.Length); var ou = new List<Vector2>(v.Length); var map = new int[v.Length]; for (int i = 0; i < v.Length; i++) map[i] = -1;
            int Old(int i) { if (map[i] < 0) { map[i] = ov.Count; ov.Add(v[i]); on.Add(hasN ? nr[i] : Vector3.up); ou.Add(hasU ? uv[i] : Vector2.zero); } return map[i]; }
            int Cut(int i, int k) { float t = d[i] / (d[i] - d[k]); ov.Add(Vector3.Lerp(v[i], v[k], t)); on.Add(hasN ? Vector3.Lerp(nr[i], nr[k], t).normalized : Vector3.up); ou.Add(hasU ? Vector2.Lerp(uv[i], uv[k], t) : Vector2.zero); return ov.Count - 1; }
            var m = new Mesh { name = src.name + " cut" }; var subs = new List<List<int>>(); var poly = new List<int>(4);
            for (int sub = 0; sub < src.subMeshCount; sub++)
            {
                var tri = src.GetTriangles(sub); var o = new List<int>(tri.Length);
                for (int q = 0; q < tri.Length; q += 3)
                {
                    int a = tri[q], b = tri[q + 1], c = tri[q + 2]; bool ia = d[a] <= 0, ib = d[b] <= 0, ic = d[c] <= 0;
                    if (ia && ib && ic) { o.Add(Old(a)); o.Add(Old(b)); o.Add(Old(c)); continue; }
                    if (!ia && !ib && !ic) continue;
                    poly.Clear(); for (int e = 0; e < 3; e++) { int i = tri[q + e], k = tri[q + (e + 1) % 3]; bool ii = d[i] <= 0, ik = d[k] <= 0; if (ii) poly.Add(Old(i)); if (ii != ik) poly.Add(ii ? Cut(i, k) : Cut(k, i)); }
                    for (int e = 1; e + 1 < poly.Count; e++) { o.Add(poly[0]); o.Add(poly[e]); o.Add(poly[e + 1]); }
                }
                subs.Add(o);
            }
            if (ov.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32; m.SetVertices(ov); m.SetNormals(on); m.SetUVs(0, ou); m.subMeshCount = subs.Count; for (int i = 0; i < subs.Count; i++) m.SetTriangles(subs[i], i); m.RecalculateBounds(); return m;
        }
    }
}
