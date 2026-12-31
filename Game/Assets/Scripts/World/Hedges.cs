using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Together.Build;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.World
{
    /// <summary>
    /// Clipped hedges of real leaves: round the first house's garden (the plain boxes that came with the house are no longer drawn, only walked into), round the
    /// street's gardens, and the ones laid in the street editor (HedgeBuilder). A dark lumpy body, one mesh for all of a garden's, casts the shadow; over it lie
    /// pieces of privet a third of a meter wide, sides, edges and tops (Blossoms draws them with the flowers: no draw calls of their own), each a little moved,
    /// so that no row is seen. Where the leaves end far off the body takes on their color.
    /// </summary>
    public static class Hedges
    {
        /// <summary>One straight length on the map: from a to b, how wide, its foot and its top along it (0 to 1), and whether its ends are seen.</summary>
        public struct Line { public Vector2 a, b; public float wide; public Func<float, Vector2> z; public bool endA, endB; }
        /// <summary>How far under the leaves the body lies; how far off leaves are seen (meters).</summary>
        public const float Under = 0.055f, Reach = 78f; const float Tile = 0.30f, Bow = 0.10f;

        static Material _body;
        /// <summary>What a hedge's body is painted with (null: there is none, keep what was).</summary>
        public static Material Body { get { if (_body == null) { var sh = Resources.Load<Shader>("Shaders/Hedge"); if (sh != null && sh.isSupported) _body = new Material(sh) { name = "plant_hedge_body" }; } return _body; } }

        /// <summary>Adds a length to the hedges under this object (made together, once, before the next frame).</summary>
        public static bool Along(Transform under, Vector2 a, Vector2 b, float wide, float foot, float high)
        {
            if (Body == null || under == null) return false; var row = under.GetComponent<Hedgerow>(); if (row == null) row = under.gameObject.AddComponent<Hedgerow>(); var d = (b - a).normalized * (wide * 0.45f);
            row.lines.Add(new Line { a = a - d, b = b + d, wide = wide, z = t => new Vector2(foot, foot + high), endA = true, endB = true }); return true;
        }

        /// <summary>The leaves of some lengths of hedge (on any thread, once Blossoms is ready).</summary>
        public static Blossoms.Bed Leaves(List<Line> lines)
        {
            int side = Blossoms.Shapes("hedge_side", out int sides), top = Blossoms.Shapes("hedge_top", out int tops), edge = Blossoms.Shapes("hedge_edge", out int edges); if (side < 0 || top < 0 || edge < 0) return null;
            var bed = new Blossoms.Sowing(); var white = new Color32(255, 255, 255, 255); int n = 0, seed = 0;
            void Put(int first, int many, Vector2 at, float z, float yaw)
            {
                n++; float R(uint w) => Flora.Rnd(n, seed, w); var p = PlanDoc.World(at.x, at.y, z); float slow = 0.5f + 0.5f * BigLand.Noise((p.x + p.y * 0.7f) / 1.9f, (p.z - p.y * 0.6f) / 1.9f, 6101);
                bed.Add(first + Mathf.Min(many - 1, (int)(R(6102) * many)), p, yaw, Mathf.Lerp(0.98f, 1.16f, R(6103)), 0, slow, white, 0.90f + 0.18f * slow + 0.05f * (R(6104) - 0.5f), 0, 0, Reach);
            }
            foreach (var l in lines)
            {
                float len = (l.b - l.a).magnitude; if (len < 0.1f) continue; n = 0; seed = Mathf.RoundToInt(l.a.x * 40) * 7919 + Mathf.RoundToInt(l.a.y * 40) * 104729 + (Mathf.Abs(l.b.x - l.a.x) > Mathf.Abs(l.b.y - l.a.y) ? 13 : 0);      // (by where it stands: the same leaves each time the garden is made anew)
                var d = (l.b - l.a) / len; var o = new Vector2(-d.y, d.x); float J(uint w, float much) => (Flora.Rnd(n, seed + 7, w) - 0.5f) * 2 * much; float Way(Vector2 v) => Mathf.Atan2(-v.x, -v.y);
                // (grown a little since it was clipped: its sides swell outward here and there, its top rises and sinks, by a few centimeters)
                float Swell(Vector2 p, float z) => 0.022f + 0.022f * BigLand.Noise(p.x / 0.8f + z * 0.6f, p.y / 0.8f - z * 0.7f, 6107); float Rise(Vector2 p) => 0.022f + 0.030f * BigLand.Noise(p.x / 0.9f, p.y / 0.9f, 6108);
                // a face: from p along u, so wide, seen from f; the edge goes over the top of it
                void Face(Vector2 p, Vector2 u, float wide, Vector2 f, Func<float, Vector2> z)
                {
                    int c = Mathf.Max(1, Mathf.RoundToInt(wide / Tile)); float yaw = Way(f);
                    for (int i = 0; i < c; i++)
                    {
                        float q = (i + 0.5f) / c; var zz = z(q); int rows = Mathf.Max(1, Mathf.RoundToInt((zz.y - zz.x - Bow) / Tile)); float step = (zz.y - Bow - zz.x) / rows;
                        for (int j = 0; j < rows; j++) { var s = p + u * (q * wide + J(6111, 0.06f)); float h = zz.x + (j + 0.5f) * step + J(6113, 0.05f); Put(side, sides, s + f * (Swell(s, h) + J(6112, 0.014f)), h, yaw + J(6114, 0.16f)); }
                        { var s = p + u * (q * wide + J(6115, 0.05f)); Put(edge, edges, s + f * (Swell(s, zz.y) * 0.7f - Bow), zz.y - Bow + Rise(s) + J(6116, 0.018f), yaw + J(6117, 0.12f)); }
                    }
                }
                Face(l.a + o * (l.wide / 2), d, len, o, l.z); Face(l.a - o * (l.wide / 2), d, len, -o, l.z);
                if (l.endA) { var z = l.z(0); Face(l.a - o * (l.wide / 2), o, l.wide, -d, t => z); } if (l.endB) { var z = l.z(1); Face(l.b - o * (l.wide / 2), o, l.wide, d, t => z); }
                int m = Mathf.Max(1, Mathf.RoundToInt(len / Tile)), k = Mathf.Max(1, Mathf.RoundToInt((l.wide - Bow) / Tile));
                for (int i = 0; i < m; i++) for (int j = 0; j < k; j++) { float t = (i + 0.5f) / m; var s = l.a + d * (t * len + J(6121, 0.06f)) + o * (((j + 0.5f) / k - 0.5f) * (l.wide - Bow) + J(6122, 0.04f)); Put(top, tops, s, l.z(t).y + Rise(s) + J(6123, 0.018f), Flora.Rnd(n, seed, 6124) * 6.2832f); }
            }
            return Blossoms.Lay(bed, 4f);
        }

        /// <summary>The body of some lengths of hedge.</summary>
        public static Mesh BodyOf(List<Line> lines)
        {
            var acc = new HedgeBuilder.Acc(); foreach (var l in lines) HedgeBuilder.Body(acc, 0, l.a, l.b, l.wide - Under * 2, t => { var z = l.z(t); return new Vector2(z.x - 0.12f, z.y - Under); }, l.endA, l.endB, 0.45f); return acc.ToMesh("hedge");
        }

        // ------------------------------------------------------------------ the first house's garden

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin() { if (Town.Town.Blind) return; var g = new GameObject("Home hedge finder"); UnityEngine.Object.DontDestroyOnLoad(g); g.AddComponent<Finder>(); }
        sealed class Finder : MonoBehaviour
        {
            IEnumerator Start()
            {
                for (int tries = 0; tries < 40; tries++)
                {
                    var box = GameObject.Find("Garden_Hedge"); var r = box != null ? box.GetComponent<Renderer>() : null; if (r == null) { yield return new WaitForSecondsRealtime(2f); continue; }
                    if (Body == null) break; var b = r.bounds; float x0 = -b.max.x, x1 = -b.min.x, y0 = -b.max.z, y1 = -b.min.z, z0 = b.min.y, z1 = b.max.y, w = 0.8f, gate = StreetBuilder.HomeGate.x; if (x1 - x0 < 4 || y1 - y0 < 4) break;
                    // (as the house's own plan has them: two in front with a gap for the gate, one along the back, one down each side between those)
                    var row = new GameObject("Garden hedge leaves").AddComponent<Hedgerow>(); row.transform.SetParent(box.transform.parent, false); row.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); Func<float, Vector2> z = t => new Vector2(z0, z1);
                    void L(float ax, float ay, float bx, float by, bool ea, bool eb) => row.lines.Add(new Line { a = new Vector2(ax, ay), b = new Vector2(bx, by), wide = w, z = z, endA = ea, endB = eb });
                    L(x0, y0 + w / 2, gate - 1, y0 + w / 2, true, true); L(gate + 1, y0 + w / 2, x1, y0 + w / 2, true, true); L(x0, y1 - w / 2, x1, y1 - w / 2, true, true); L(x0 + w / 2, y0 + w - 0.1f, x0 + w / 2, y1 - w + 0.1f, false, false); L(x1 - w / 2, y0 + w - 0.1f, x1 - w / 2, y1 - w + 0.1f, false, false);
                    r.forceRenderingOff = true; break;
                }
                Destroy(gameObject);
            }
        }
    }

    /// <summary>The hedges of one garden: their body, and their leaves while they are there to be seen.</summary>
    public sealed class Hedgerow : MonoBehaviour
    {
        public readonly List<Hedges.Line> lines = new List<Hedges.Line>(); /// <summary>Somebody else draws the body (HedgeBuilder).</summary>
        public bool leavesOnly; Blossoms.Bed _bed; Mesh _mesh; static int _growing; bool _busy;
        void OnEnable() { if (_bed != null) { if (Blossoms.One != null) Blossoms.One.Show(_bed, true); } else StartCoroutine(Grow()); }
        void Done() { if (_busy) { _busy = false; _growing--; } }
        void OnDisable() { if (_busy) { _busy = false; _growing--; } if (_bed != null && Blossoms.One != null) Blossoms.One.Show(_bed, false); }
        // (a street made anew while one builds: the old leaves stay until the new ones are up, so that the hedge isn't bare in between)
        void OnDestroy() { if (_bed != null && Blossoms.One != null) Blossoms.One.StartCoroutine(Leave(_bed)); if (_mesh != null) Destroy(_mesh); }
        static IEnumerator Leave(Blossoms.Bed bed)
        {
            Blossoms.One.Show(bed, true); yield return null; yield return null; float till = Time.realtimeSinceStartup + 3f; while (_growing > 0 && Time.realtimeSinceStartup < till) yield return null; if (Blossoms.One != null) Blossoms.One.Remove(bed);
        }
        IEnumerator Grow()
        {
            _busy = true; _growing++; yield return null; if (lines.Count == 0) { Done(); yield break; }
            if (_mesh == null && !leavesOnly && Hedges.Body != null)
            {
                _mesh = Hedges.BodyOf(lines); var g = new GameObject("body"); g.transform.SetParent(transform, false); g.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); var s = transform.lossyScale; if (s != Vector3.one && s.x * s.y * s.z != 0) g.transform.localScale = new Vector3(1 / s.x, 1 / s.y, 1 / s.z);
                g.AddComponent<MeshFilter>().sharedMesh = _mesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = Hedges.Body; r.shadowCastingMode = ShadowCastingMode.On; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
            while (!Blossoms.Ready) { if (!Blossoms.Works && Time.realtimeSinceStartup > 60f) { Done(); yield break; } yield return null; }
            var all = lines.ToArray(); var job = Task.Run(() => Hedges.Leaves(new List<Hedges.Line>(all))); while (!job.IsCompleted) yield return null; Done();
            if (job.IsFaulted) { Debug.LogError("[Hedges] " + job.Exception.GetBaseException()); yield break; } if (job.Result == null || Blossoms.One == null) yield break; _bed = job.Result; Blossoms.One.Add(_bed); Debug.Log($"[Hedges] {name}: {all.Length} lengths, {_bed.Count} pieces of leaves");
        }
    }
}
