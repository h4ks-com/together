using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.World
{
    /// <summary>
    /// The odd socks of the whole land: nine thousand of them hang and drift in the Hall, and more come in on the wind. They are drawn by the
    /// card from a table (Shaders/OmSock.shader), in three grades by how far off they are.
    /// </summary>
    public sealed partial class SkyTown
    {
        [StructLayout(LayoutKind.Sequential)] struct Sock { public Vector3 at; public float turn; public Vector3 leg; public float size; public uint look; public float seed; public Vector2 more; }
        static Sock[] ReadSocks(Packed b)
        {
            int n = b.Int(); var f = new float[8][]; for (int i = 0; i < 8; i++) f[i] = b.Many<float>(n, 4); var c = new byte[4][]; for (int i = 0; i < 4; i++) c[i] = b.Raw(n); var o = new Sock[n]; var r = new System.Random(7);
            for (int i = 0; i < n; i++) o[i] = new Sock { at = new Vector3(f[0][i], f[1][i], f[2][i]), leg = new Vector3(f[3][i], f[4][i], f[5][i]), turn = f[6][i], size = f[7][i], look = c[0][i] | (uint)c[1][i] << 8 | (uint)c[2][i] << 16 | (uint)c[3][i] << 24, seed = (float)r.NextDouble(), more = new Vector2((float)r.NextDouble() - 0.5f, (float)r.NextDouble() - 0.5f) }; return o;
        }

        sealed class Grade { public Mesh mesh; public GraphicsBuffer which, args; public uint[] list; public int n; public RenderParams rp; public float to; public readonly GraphicsBuffer.IndirectDrawIndexedArgs[] one = new GraphicsBuffer.IndirectDrawIndexedArgs[1]; }
        Sock[] _socks; GraphicsBuffer _sockBuf, _wayBuf; readonly List<Grade> _grades = new List<Grade>(); Material _wool; float _sorted = -9; Vector4 _hall;
        /// <summary>How fast the socks in the Hall go round, in turns of a circle a second.</summary>
        const float Round = 0.045f;

        void SetSocks(Whole w)
        {
            var s = Resources.Load<Shader>("Shaders/OmSock"); if (s == null || w.socks.Length == 0 || !SystemInfo.supportsIndirectArgumentsBuffer) return; _socks = w.socks; _wool = new Material(s) { name = "socks" };
            _sockBuf = new GraphicsBuffer(GraphicsBuffer.Target.Structured, _socks.Length, Marshal.SizeOf<Sock>()); _sockBuf.SetData(_socks); var way = new List<Vector4>(); var at = new Vector4[8];
            for (int i = 0; i < _streams.Count && i < 7; i++) { at[i + 1] = new Vector4(way.Count, _streams[i].at.Length, _streams[i].speed, Mathf.Max(1, _streams[i].length)); foreach (var p in _streams[i].at) way.Add(p); }
            _wayBuf = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Mathf.Max(1, way.Count), 16); _wayBuf.SetData(way); var h = V(_told["hall"]["at"]); _hall = new Vector4(h.x, h.z, Round, 0);
            _wool.SetBuffer("_Socks", _sockBuf); _wool.SetBuffer("_Way", _wayBuf); _wool.SetVectorArray("_WayAt", at); _wool.SetVectorArray("_OmHues", w.hues); _wool.SetVector("_OmMid", At); _wool.SetVector("_OmHall", _hall);
            foreach (var (sides, rings, to) in new[] { (9, new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14 }, 14f), (5, new[] { 0, 1, 3, 5, 6, 8, 10, 11, 14 }, 48f), (3, new[] { 0, 1, 6, 8, 11, 14 }, 1e6f) })
            {
                var g = new Grade { mesh = SockMesh(sides, rings), to = to, list = new uint[_socks.Length], which = new GraphicsBuffer(GraphicsBuffer.Target.Structured, _socks.Length, 4), args = new GraphicsBuffer(GraphicsBuffer.Target.IndirectArguments, 1, GraphicsBuffer.IndirectDrawIndexedArgs.size) }; var block = new MaterialPropertyBlock(); block.SetBuffer("_Which", g.which);
                g.rp = new RenderParams(_wool) { worldBounds = new Bounds(At + new Vector3(0, -40, -50), Vector3.one * 700f), matProps = block, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true, layer = 0 }; _grades.Add(g);
            }
            _sorted = -9;
        }
        void FreeSocks()
        {
            _sockBuf?.Dispose(); _wayBuf?.Dispose(); _sockBuf = _wayBuf = null; foreach (var g in _grades) { g.which.Dispose(); g.args.Dispose(); Destroy(g.mesh); } _grades.Clear(); _socks = null; if (_wool != null) Destroy(_wool);
        }
        void OnDestroy() { FreeSocks(); FreeDrift(); }

        /// <summary>A sock's shape, a step a ring from the cuff to the toe: where along it, how far to the front, how thick. Its leg points along z.</summary>
        static readonly Vector3[] Rings = { new Vector3(0, .262f, .050f), new Vector3(0, .238f, .056f), new Vector3(.002f, .200f, .051f), new Vector3(.002f, .160f, .049f), new Vector3(.002f, .120f, .048f), new Vector3(.003f, .082f, .049f), new Vector3(.003f, .046f, .053f), new Vector3(-.002f, .012f, .057f), new Vector3(-.022f, -.018f, .058f), new Vector3(-.055f, -.034f, .053f), new Vector3(-.095f, -.040f, .049f), new Vector3(-.135f, -.042f, .048f), new Vector3(-.172f, -.042f, .044f), new Vector3(-.200f, -.040f, .033f), new Vector3(-.215f, -.038f, .010f) };
        static Mesh SockMesh(int sides, int[] rings)
        {
            // (every stretch between two rings has its own corners, so that its color ends where it ends)
            var v = new List<Vector3>(); var n = new List<Vector3>(); var k = new List<Vector2>(); var t = new List<int>();
            for (int s = 0; s + 1 < rings.Length; s++)
            {
                int at = v.Count; for (int e = 0; e < 2; e++)
                {
                    int i = rings[s + e]; Vector3 c = Rings[i], a = Rings[Mathf.Max(0, i - 1)], b = Rings[Mathf.Min(Rings.Length - 1, i + 1)]; var d = new Vector2(b.x - a.x, b.y - a.y).normalized; var side = new Vector2(-d.y, d.x);
                    for (int j = 0; j <= sides; j++) { float q = j * Mathf.PI * 2 / sides, x = Mathf.Cos(q), y = Mathf.Sin(q); v.Add(new Vector3(x * c.z * .46f, c.x + side.x * y * c.z, c.y + side.y * y * c.z)); n.Add(new Vector3(x / .46f, side.x * y, side.y * y).normalized); k.Add(new Vector2(rings[s], j / (float)sides)); }
                }
                for (int j = 0; j < sides; j++) { int a = at + j, b = at + sides + 1 + j; t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 }); }
            }
            var m = new Mesh { name = "sock" }; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, k); m.SetTriangles(t, 0); m.bounds = new Bounds(Vector3.zero, Vector3.one * 1000); m.UploadMeshData(true); return m;
        }

        void SocksStep(Vector3 eye)
        {
            if (_socks == null || _grades.Count == 0) return;
            if (Time.unscaledTime - _sorted > 0.12f)
            {
                _sorted = Time.unscaledTime; foreach (var g in _grades) g.n = 0; float clock = Time.time % 7200f, c = Mathf.Cos(Round * clock), d = Mathf.Sin(Round * clock); Grade g0 = _grades[0], g1 = _grades[1], g2 = _grades[2]; float a0 = g0.to * g0.to, a1 = g1.to * g1.to; var o = eye - At;
                for (int i = 0; i < _socks.Length; i++)
                {
                    uint what = _socks[i].look >> 24; Vector3 p = _socks[i].at; if (what == 1) { float x = p.x - _hall.x, z = p.z - _hall.y; p.x = x * c - z * d + _hall.x; p.z = x * d + z * c + _hall.y; }
                    else if (what >= 10) { var s = _streams[(int)what - 11]; float m = Frac(p.x + clock * s.speed / s.length) * (s.at.Length - 1); int j = (int)m; p = Vector3.Lerp(s.at[j], s.at[Mathf.Min(j + 1, s.at.Length - 1)], m - j); }
                    float far = (p - o).sqrMagnitude / Mathf.Max(0.2f, _socks[i].size * _socks[i].size); var g = far < a0 ? g0 : far < a1 ? g1 : g2; g.list[g.n++] = (uint)i;
                }
                foreach (var g in _grades) { if (g.n > 0) g.which.SetData(g.list, 0, 0, g.n); g.one[0] = new GraphicsBuffer.IndirectDrawIndexedArgs { indexCountPerInstance = g.mesh.GetIndexCount(0), instanceCount = (uint)g.n, startIndex = 0, baseVertexIndex = 0, startInstance = 0 }; g.args.SetData(g.one); }
            }
            foreach (var g in _grades) if (g.n > 0) Graphics.RenderMeshIndirect(g.rp, g.mesh, g.args, 1);
        }
    }
}
