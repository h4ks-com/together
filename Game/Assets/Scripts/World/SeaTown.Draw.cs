using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.World
{
    /// <summary>Drawing it: some two hundred models, seven thousand times over. Each frame those in view are sorted by how big they are in the eye
    /// (near, in the middle, far), and the card is told in one go what stands where.</summary>
    public sealed partial class SeaTown
    {
        [StructLayout(LayoutKind.Sequential)] struct Stand { public Vector4 at, turn, light, lamp; }

        Model[] _models; Stand[] _stands; ushort[] _of; Vector3[] _mid; float[] _far; byte[] _was; int[] _slot, _count, _begin; uint[] _which; int _still;
        GraphicsBuffer _standsB, _whichB, _argsB; GraphicsBuffer.IndirectDrawIndexedArgs[] _args; MaterialPropertyBlock[] _blocks; RenderParams _solidP, _clearP; Material _solidM, _clearM; readonly Plane[] _planes = new Plane[6]; readonly Vector4[] _pl = new Vector4[6];
        static readonly int IdFirst = Shader.PropertyToID("_First"), IdStands = Shader.PropertyToID("_Stands"), IdWhich = Shader.PropertyToID("_Which"), IdMove = Shader.PropertyToID("_Move"), IdBend = Shader.PropertyToID("_Bend");
        /// <summary>For checking: how many are drawn now, in how many goes, and how many triangles that is.</summary>
        public static int Drawn, Goes; public static long Corners;

        void SetDraw(Whole w)
        {
            FreeDraw(); var a = Resources.Load<Shader>("Shaders/SeaSolid"); var c = Resources.Load<Shader>("Shaders/SeaClear"); if (a == null || c == null || !SystemInfo.supportsIndirectArgumentsBuffer) return; _solidM = new Material(a) { name = "sea" }; _clearM = new Material(c) { name = "sea, see-through" };
            // (behind what stands still: the sheep and the four parts of the Bell, which move)
            _models = w.models; _still = w.stands.Length; _moved = Movers(w); int n = _still + _moved.Length; _stands = new Stand[n]; Array.Copy(w.stands, _stands, _still); _of = new ushort[n]; Array.Copy(w.which, _of, _still); for (int i = 0; i < _still; i++) { _stands[i].at.x += At.x; _stands[i].at.z += At.z; }
            for (int i = 0; i < _moved.Length; i++) { _of[_still + i] = (ushort)_moved[i].model; _stands[_still + i] = _moved[i].stand; }
            _mid = new Vector3[n]; _far = new float[n]; _was = new byte[n]; for (int i = 0; i < n; i++) _was[i] = 3; for (int i = 0; i < n; i++) Measure(i); int slots = _models.Length * 3; _slot = new int[n]; _count = new int[slots]; _begin = new int[slots]; _which = new uint[n]; _args = new GraphicsBuffer.IndirectDrawIndexedArgs[slots * 2]; _blocks = new MaterialPropertyBlock[slots];
            _standsB = new GraphicsBuffer(GraphicsBuffer.Target.Structured, n, Marshal.SizeOf<Stand>()); _standsB.SetData(_stands); _whichB = new GraphicsBuffer(GraphicsBuffer.Target.Structured, n, 4); _argsB = new GraphicsBuffer(GraphicsBuffer.Target.IndirectArguments, slots * 2, GraphicsBuffer.IndirectDrawIndexedArgs.size);
            for (int m = 0; m < _models.Length; m++) for (int l = 0; l < 3; l++) { var b = new MaterialPropertyBlock(); b.SetBuffer(IdStands, _standsB); b.SetBuffer(IdWhich, _whichB); b.SetFloat(IdMove, _models[m].move); b.SetFloat(IdBend, _models[m].bend); _blocks[m * 3 + l] = b; }
            Shader.SetGlobalFloat("_Hard", w.hard); Shader.SetGlobalFloat("_Inner", w.inner); var all = new Bounds(At + new Vector3(-116, -45, 8), new Vector3(700, 140, 500)); _solidP = new RenderParams(_solidM) { worldBounds = all, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false }; _clearP = new RenderParams(_clearM) { worldBounds = all, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false };
        }
        void Measure(int i) { var s = _stands[i]; var b = _models[_of[i]].box; var q = new Quaternion(s.turn.x, s.turn.y, s.turn.z, s.turn.w); _mid[i] = (Vector3)s.at + q * (b.center * s.at.w); _far[i] = b.extents.magnitude * s.at.w * 1.05f + (_models[_of[i]].move == 3 ? 12f : 0f); }
        void FreeDraw() { _standsB?.Dispose(); _whichB?.Dispose(); _argsB?.Dispose(); _standsB = _whichB = _argsB = null; if (_solidM != null) Destroy(_solidM); if (_clearM != null) Destroy(_clearM); _solidM = _clearM = null; _models = null; }

        void DrawStep(Camera cam, Vector3 eye)
        {
            Drawn = Goes = 0; Corners = 0; if (_models == null || Shown < 0.01f) return; int first = Movings(); if (first < _stands.Length) _standsB.SetData(_stands, first, first, _stands.Length - first);
            GeometryUtility.CalculateFrustumPlanes(cam, _planes); for (int k = 0; k < 6; k++) { var q = _planes[k].normal; _pl[k] = new Vector4(q.x, q.y, q.z, _planes[k].distance); }
            // how much nearer things look when one looks through a glass
            float zoom = 1.732f * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad); if (zoom > 0.9f) zoom = 1; int n = _stands.Length; Array.Clear(_count, 0, _count.Length); float ex = eye.x, ey = eye.y, ez = eye.z, most = (Seen / zoom) * (Seen / zoom); Vector4 p0 = _pl[0], p1 = _pl[1], p2 = _pl[2], p3 = _pl[3], p4 = _pl[4];
            for (int i = 0; i < n; i++)
            {
                _slot[i] = -1; var m = _mid[i]; float dx = m.x - ex, dy = m.y - ey, dz = m.z - ez, r = _far[i], d2 = dx * dx + dy * dy + dz * dz; if (d2 > most) continue;
                if (p0.x * m.x + p0.y * m.y + p0.z * m.z + p0.w < -r || p1.x * m.x + p1.y * m.y + p1.z * m.z + p1.w < -r || p2.x * m.x + p2.y * m.y + p2.z * m.z + p2.w < -r || p3.x * m.x + p3.y * m.y + p3.z * m.z + p3.w < -r || p4.x * m.x + p4.y * m.y + p4.z * m.z + p4.w < -r) continue;
                var o = _models[_of[i]]; float size = o.move == 3 ? r - 12f : r, s = d2 < size * size ? 9f : size / (Mathf.Sqrt(d2) * zoom); int old = _was[i];      // (a little further than it took to come: who swims to and fro at the edge doesn't see it change to and fro)
                if (s < (old < 3 ? o.least * 0.88f : o.least)) { _was[i] = 3; continue; } int l = s > (old == 0 ? o.near * 0.88f : o.near) ? 0 : s > (old < 2 ? o.middle * 0.88f : o.middle) ? 1 : 2; _was[i] = (byte)l; if (l >= o.lods) l = o.lods - 1; int at = _of[i] * 3 + l; _slot[i] = at; _count[at]++;
            }
            int sum = 0; for (int s = 0; s < _count.Length; s++) { _begin[s] = sum; sum += _count[s]; } if (sum == 0) return; for (int i = 0; i < n; i++) { int s = _slot[i]; if (s >= 0) _which[_begin[s]++] = (uint)i; }
            _whichB.SetData(_which, 0, 0, sum); int go = 0; for (int s = 0; s < _count.Length; s++) { if (_count[s] == 0) continue; for (int part = 0; part < 2; part++) { var f = _models[s / 3].Of(s % 3, part); if (f == null || f.mesh == null) continue; uint k = f.mesh.GetIndexCount(0); _args[go++] = new GraphicsBuffer.IndirectDrawIndexedArgs { indexCountPerInstance = k, instanceCount = (uint)_count[s] }; Corners += (long)k / 3 * _count[s]; } }
            _argsB.SetData(_args, 0, 0, go); Drawn = sum; Goes = go; go = 0;
            for (int s = 0; s < _count.Length; s++)
            {
                if (_count[s] == 0) continue; var b = _blocks[s]; b.SetFloat(IdFirst, _begin[s] - _count[s]);
                for (int part = 0; part < 2; part++) { var f = _models[s / 3].Of(s % 3, part); if (f == null || f.mesh == null) continue; if (part == 0) { _solidP.matProps = b; Graphics.RenderMeshIndirect(_solidP, f.mesh, _argsB, 1, go++); } else { _clearP.matProps = b; Graphics.RenderMeshIndirect(_clearP, f.mesh, _argsB, 1, go++); } }
            }
        }
    }
}
