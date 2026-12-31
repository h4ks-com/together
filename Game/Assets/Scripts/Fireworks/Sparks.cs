using System.Collections.Generic;
using Together.Net;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.Fireworks
{
    /// <summary>Small warm lights near by, all drawn in one go: whoever has one says each frame (in a LateUpdate, before this one's) where it is and how
    /// bright. What it is handed is already eased: a light comes up over at least Burst.Softest seconds and goes slowly, as everything in the sky does.</summary>
    [DefaultExecutionOrder(960)]
    public sealed class Sparks : MonoBehaviour
    {
        static Sparks _me; static Material _mat; static Mesh _mesh;
        static readonly List<Vector3> _v = new List<Vector3>(4096), _n = new List<Vector3>(4096); static readonly List<Color> _c = new List<Color>(4096); static readonly List<Vector2> _k = new List<Vector2>(4096), _s = new List<Vector2>(4096); static readonly List<int> _t = new List<int>(8192);
        static bool Off => NetGame.Headless || Application.isBatchMode && !Sky.Drawn;

        static void Point(Vector3 at, Vector3 way, Color c, float x, float y, float size, float head) { _v.Add(at); _n.Add(way); _c.Add(c); _k.Add(new Vector2(x, y)); _s.Add(new Vector2(size, head)); }
        static bool Begin() { if (Off || _v.Count > 60000) return false; if (_me == null) { var g = new GameObject("Sparks"); DontDestroyOnLoad(g); _me = g.AddComponent<Sparks>(); } return true; }

        /// <summary>A round light (c in linear light, times how bright).</summary>
        public static void Light(Vector3 at, float size, Color c)
        {
            if (c.maxColorComponent < 0.002f || !Begin()) return; int o = _v.Count; Point(at, Vector3.up, c, -1, -1, size, 1); Point(at, Vector3.up, c, 1, -1, size, 1); Point(at, Vector3.up, c, -1, 1, size, 1); Point(at, Vector3.up, c, 1, 1, size, 1);
            _t.Add(o); _t.Add(o + 2); _t.Add(o + 1); _t.Add(o + 1); _t.Add(o + 2); _t.Add(o + 3);
        }
        /// <summary>A spark with the short line it draws behind it.</summary>
        public static void Spark(Vector3 at, Vector3 tail, float size, Color c) { Light(at, size, c); if (tail.sqrMagnitude > 1e-6f) { Line(at, tail, size * 0.5f, c * 0.6f, true); Line(at + tail, tail, 0f, Color.clear, false); } }

        /// <summary>The next point of a line of light: which way it runs there, half its width, its light. first: a new line begins here.</summary>
        public static void Line(Vector3 at, Vector3 way, float half, Color c, bool first)
        {
            if (!Begin()) return; int o = _v.Count; Point(at, way, c, -1, 0, half, 0); Point(at, way, c, 1, 0, half, 0); if (first || o < 2) return; _t.Add(o - 2); _t.Add(o - 1); _t.Add(o); _t.Add(o - 1); _t.Add(o + 1); _t.Add(o);
        }

        void LateUpdate()
        {
            if (_t.Count > 0)
            {
                if (_mat == null) _mat = new Material(Resources.Load<Shader>("Shaders/Sparks")) { name = "sparks" };
                if (_mesh == null) { _mesh = new Mesh { name = "sparks", indexFormat = IndexFormat.UInt32 }; _mesh.MarkDynamic(); }
                _mesh.Clear(); _mesh.SetVertices(_v); _mesh.SetNormals(_n); _mesh.SetColors(_c); _mesh.SetUVs(0, _k); _mesh.SetUVs(1, _s); _mesh.SetTriangles(_t, 0, false); var cam = Camera.main; var all = new Bounds(cam != null ? cam.transform.position : Vector3.zero, Vector3.one * 8000f); _mesh.bounds = all;
                Graphics.RenderMesh(new RenderParams(_mat) { shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false, worldBounds = all, lightProbeUsage = LightProbeUsage.Off }, _mesh, 0, Matrix4x4.identity);
            }
            _v.Clear(); _n.Clear(); _c.Clear(); _k.Clear(); _s.Clear(); _t.Clear();
        }

        public static float Smooth(float a, float b, float x) { x = Mathf.Clamp01((x - a) / Mathf.Max(0.0001f, b - a)); return x * x * (3 - 2 * x); }
    }
}
