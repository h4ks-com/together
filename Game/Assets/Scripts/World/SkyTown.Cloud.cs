using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace Together.World
{
    /// <summary>
    /// The clouds of the high air, each with a body one can fly into: the town's own, which stands still over the mountain, and a dozen heaps
    /// that go by on the wind. A body is a box of distances to the cloud's skin and a box of light (Art/world/towns/overmorrow_cloud.py);
    /// Shaders/OmBank.shader walks through them. Kept here as well: how much of what is behind the town's cloud one sees, for things that are
    /// drawn after it.
    /// </summary>
    public sealed partial class SkyTown
    {
        sealed class Body { public string name; public int nx, ny, nz, lx, ly, lz; public Vector3 lo; public float step, unit; public byte[] far, lit; public Texture3D farTex, litTex; public Mesh box; public Vector3 Size => new Vector3(nx, ny, nz) * step; public Vector3 Low => lo - Vector3.one * (step / 2); }
        sealed class Heap { public Body body; public Transform t; public MeshRenderer r; public Material m; public float x0, z, y, size, turn; }
        Body _bank; Heap _own, _mist; readonly List<Heap> _heaps = new List<Heap>(); Texture3D _puffs;
        const float Wide = 4200f, Slow = 1.2f;

        static Body ReadBody(string name, byte[] f)
        {
            int I(int at) => BitConverter.ToInt32(f, at); float F(int at) => BitConverter.ToSingle(f, at); if (I(0) != 0x31434D4F) throw new System.IO.InvalidDataException("not a cloud");
            var b = new Body { name = name, nx = I(4), ny = I(8), nz = I(12), lo = new Vector3(F(16), F(20), F(24)), step = F(28), unit = F(32), lx = I(36), ly = I(40), lz = I(44) }; var raw = Packed.Inflate(f, 52, I(48)); int n = b.nx * b.ny * b.nz, k = b.lx * b.ly * b.lz;
            // (written as the steps between neighbors along x)
            b.far = new byte[n]; for (int row = 0; row < n; row += b.nx) { byte v = 128; for (int i = 0; i < b.nx; i++) { v += raw[row + i]; b.far[row + i] = v; } }
            b.lit = new byte[k * 4]; for (int c = 0; c < 4; c++) for (int row = 0; row < k; row += b.lx) { byte v = 0; int from = n + c * k + row; for (int i = 0; i < b.lx; i++) { v += raw[from + i]; b.lit[(row + i) * 4 + c] = v; } }
            return b;
        }
        static Texture3D Block(string name, int x, int y, int z, GraphicsFormat f, byte[] data, TextureWrapMode wrap, bool mips)
        {
            var t = new Texture3D(x, y, z, f, mips ? TextureCreationFlags.MipChain : TextureCreationFlags.None) { name = name, wrapMode = wrap, filterMode = mips ? FilterMode.Trilinear : FilterMode.Bilinear }; t.SetPixelData(data, 0); t.Apply(mips, true); return t;
        }
        static Mesh Box(Vector3 lo, Vector3 size)
        {
            var v = new Vector3[8]; for (int i = 0; i < 8; i++) v[i] = lo + Vector3.Scale(size, new Vector3(i & 1, i >> 1 & 1, i >> 2 & 1)); var m = new Mesh { name = "cloud's box", vertices = v, triangles = new[] { 0, 2, 1, 1, 2, 3, 4, 5, 6, 5, 7, 6, 0, 1, 4, 1, 5, 4, 2, 6, 3, 3, 6, 7, 0, 4, 2, 2, 4, 6, 1, 3, 5, 3, 7, 5 } }; m.RecalculateBounds(); return m;
        }

        IEnumerator Gather()
        {
            var shader = Resources.Load<Shader>("Shaders/OmBank"); if (shader == null) yield break;
            {
                var q = Resources.LoadAsync<TextAsset>("World/sky/puffs"); while (!q.isDone) yield return null; var a = q.asset as TextAsset; if (a == null) yield break; var f = a.bytes; Resources.UnloadAsset(a); int n = BitConverter.ToInt32(f, 0);
                var t = Task.Run(() => Packed.Inflate(f, 8, n * n * n)); while (!t.IsCompleted) yield return null; _puffs = Block("billows", n, n, n, GraphicsFormat.R8_UNorm, t.Result, TextureWrapMode.Repeat, true);
            }
            var bodies = new List<Body>();
            foreach (var name in new[] { "bank", "heap1", "heap2", "heap3" })
            {
                var q = Resources.LoadAsync<TextAsset>("World/sky/" + name); while (!q.isDone) yield return null; var a = q.asset as TextAsset; if (a == null) continue; var f = a.bytes; Resources.UnloadAsset(a); yield return null;
                var t = Task.Run(() => ReadBody(name, f)); while (!t.IsCompleted) yield return null; if (t.IsFaulted) { Debug.LogException(t.Exception); continue; } var b = t.Result;
                b.farTex = Block(name + " shape", b.nx, b.ny, b.nz, GraphicsFormat.R8_UNorm, b.far, TextureWrapMode.Clamp, false); yield return null; b.litTex = Block(name + " light", b.lx, b.ly, b.lz, GraphicsFormat.R8G8B8A8_UNorm, b.lit, TextureWrapMode.Clamp, false); b.lit = null; if (name != "bank") b.far = null; b.box = Box(b.Low, b.Size); bodies.Add(b); yield return null;
            }
            _bank = bodies.Find(b => b.name == "bank"); var small = bodies.FindAll(b => b.name != "bank");
            if (_bank != null)
            {
                _own = Cloud(_bank, shader, "The town's cloud", 1f, 150); _own.t.position = At; _mist = Cloud(_bank, shader, "The mist before one's eyes", 1f, 16); _mist.t.position = At; _mist.r.enabled = false; _mist.m.renderQueue = 3350;
                Shader.SetGlobalTexture("_OmLit", _bank.litTex); Shader.SetGlobalVector("_OmLo", At + _bank.Low); Shader.SetGlobalVector("_OmSize", new Vector3(_bank.lx, _bank.ly, _bank.lz) * (_bank.step * 2));
                // the town's lamps, as its cloud sees them after dark: the Hall, the Market, the homes, the garden
                _own.m.SetFloat("_Home", 1); _mist.m.SetFloat("_Home", 1); Shader.SetGlobalVectorArray(IdGlowAt, new[] { new Vector4(0, 8, -13, 62), new Vector4(46, 4, -2, 40), new Vector4(-68, 14, -58, 46), new Vector4(20, 24, -138, 34) });
            }
            // the others: in lanes north and south of the town's, at every height it reaches down to, so that nobody can tell from below which one it is
            for (int i = 0; i < 13 && small.Count > 0; i++)
            {
                float a = Frac(i * 0.61803f + 0.13f), b = Frac(i * 0.7549f + 0.37f), c = Frac(i * 0.5698f + 0.71f); var h = Cloud(small[i % small.Count], shader, "Heap " + (i + 1), 1.15f + 1.15f * c, 84); h.x0 = a * Wide * 2; h.z = (i % 2 == 0 ? 1 : -1) * (900f + b * 2700f); h.y = 1450f + 620f * Frac(i * 0.3819f + 0.2f); h.turn = c * 360f; h.t.rotation = Quaternion.Euler(0, h.turn, 0); _heaps.Add(h);
            }
        }
        static float Frac(float x) => x - Mathf.Floor(x);
        Heap Cloud(Body b, Shader s, string name, float size, float steps)
        {
            var g = new GameObject(name); g.transform.SetParent(transform, false); g.transform.localScale = Vector3.one * size; g.AddComponent<MeshFilter>().sharedMesh = b.box; var r = g.AddComponent<MeshRenderer>(); var m = new Material(s) { name = name }; r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            m.SetTexture("_Sd", b.farTex); m.SetTexture("_Lit", b.litTex); m.SetTexture("_Puffs", _puffs); m.SetVector("_BoxLo", b.Low); m.SetVector("_BoxSize", b.Size); m.SetVector("_LitScale", new Vector3(b.nx / (b.lx * 2f), b.ny / (b.ly * 2f), b.nz / (b.lz * 2f))); m.SetFloat("_Unit", b.unit); m.SetFloat("_Scale", size); m.SetFloat("_Steps", steps); m.SetFloat("_Clear", 1); m.SetVector(IdSpan, new Vector4(0, 1e7f, 1, 0)); return new Heap { body = b, t = g.transform, r = r, m = m, size = size };
        }
        static readonly int IdSpan = Shader.PropertyToID("_Span"), IdOwn0 = Shader.PropertyToID("_Own0"), IdOwn1 = Shader.PropertyToID("_Own1"), IdOwn2 = Shader.PropertyToID("_Own2"), IdSunOwn = Shader.PropertyToID("_SunOwn"), IdUpOwn = Shader.PropertyToID("_UpOwn"), IdSolid = Shader.PropertyToID("_Clear"), IdGlowAt = Shader.PropertyToID("_OmGlowAt"), IdGlowOf = Shader.PropertyToID("_OmGlowOf"), IdVeil = Shader.PropertyToID("_OmVeil"), IdInk = Shader.PropertyToID("_TgInkFog");
        readonly Vector4[] _glow = new Vector4[4];

        /// <summary>From the ground the painted sky's clouds are the clouds. These, which have a body, come out of nothing over the last stretch as one flies up to them.</summary>
        const float NearFrom = 1150f, NearFull = 750f; static readonly int IdRich = Shader.PropertyToID("_TgSkyRich");
        static float Near(Heap h, Vector3 eye) => Mathf.Lerp(1f, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(NearFrom, NearFull, Vector3.Distance(eye, h.t.position))), Shader.GetGlobalFloat(IdRich));
        void CloudStep(Vector3 eye)
        {
            int queue = Clouds.Queue + (eye.y < (Clouds.Base + Clouds.Top) / 2 ? -10 : 2);      // (from below the low clouds are before these, from above behind them)
            void Place(Heap h) { var w = h.t.worldToLocalMatrix; h.m.SetVector(IdOwn0, w.GetRow(0)); h.m.SetVector(IdOwn1, w.GetRow(1)); h.m.SetVector(IdOwn2, w.GetRow(2)); h.m.SetVector(IdSunOwn, Quaternion.Inverse(h.t.rotation) * _sun); h.m.SetVector(IdUpOwn, Vector3.up); }
            foreach (var h in _heaps)
            {
                float x = Mathf.Repeat(h.x0 + Time.time * Slow, Wide * 2) - Wide; h.t.position = new Vector3(At.x + x, h.y, At.z + h.z); float solid = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(Wide, Wide - 500f, Mathf.Abs(x))) * Near(h, eye); bool on = solid > 0.01f; if (h.r.enabled != on) h.r.enabled = on; if (!on) continue; h.m.SetFloat(IdSolid, solid); if (h.m.renderQueue != queue) h.m.renderQueue = queue; Place(h);
            }
            if (_own == null) { Shader.SetGlobalFloat(IdVeil, 1); return; }
            // (the town's own comes and goes with the distance just as the others do, or it would be the one that is told apart; the town itself is seen from much nearer only)
            float there = Near(_own, eye); bool drawn = there > 0.01f; if (_own.r.enabled != drawn) _own.r.enabled = drawn; _own.m.SetFloat(IdSolid, there);
            if (_own.m.renderQueue != queue) _own.m.renderQueue = queue; Place(_own); Place(_mist);
            // its lamps are seen on it only by somebody who is in there: from outside, by night too, it is a cloud like any other
            float seen = Veil(eye), lamps = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.04f, 0.5f, seen)) * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-190f, -110f, eye.y - At.y)) * (0.06f + 0.50f * _night);      // (never for eyes below it: up through the hole it would give the town away)
            for (int i = 0; i < 4; i++) _glow[i] = new Vector4(1f, 0.62f, 0.34f, 0) * (lamps * (i == 0 ? 1.25f : 0.8f)); Shader.SetGlobalVectorArray(IdGlowOf, _glow);
            // one's eyes are in it: what lies before one's own character is thin mist, drawn last of all
            float deep = Out(eye); bool within = deep < 3f; var me = Media.Radio.LocalPlayer(); float mine = within ? Mathf.Clamp(me != null && !Fly.Drone.Full ? Vector3.Distance(eye, me.transform.position + Vector3.up) + 1.3f : 3.5f, 2.5f, 14f) : 0;
            _own.m.SetVector(IdSpan, new Vector4(mine, 1e7f, 1, 0)); if (_mist.r.enabled != within) _mist.r.enabled = within; if (within) _mist.m.SetVector(IdSpan, new Vector4(0, mine, 0.45f, 1));
            Shader.SetGlobalFloat(IdInk, !within && Holds(eye) ? 0.009f : 0f);      // (in the hollow lines are fainter the further off, as the air there is thick with light)
            Shader.SetGlobalFloat(IdVeil, seen);
        }

        /// <summary>How far a place is from the skin of the town's cloud: below 0 in it. Far from everything: 38.</summary>
        float Out(Vector3 at)
        {
            var b = _bank; if (b == null || b.far == null) return 38f; var q = (at - At - b.lo) / b.step; int x = Mathf.RoundToInt(q.x), y = Mathf.RoundToInt(q.y), z = Mathf.RoundToInt(q.z); if (x < 0 || y < 0 || z < 0 || x >= b.nx || y >= b.ny || z >= b.nz) return 38f; return (b.far[(z * b.ny + y) * b.nx + x] - 128) * b.unit;
        }
        /// <summary>How much of the light gets through the town's cloud from one place to another, 0 to 1.</summary>
        public static float Through(Vector3 a, Vector3 b)
        {
            if (_one == null) return 1;
            if (_one._bank == null)
            {
                if (Draws || !There) return 1; var ab = b - a; if ((a + ab * Mathf.Clamp01(Vector3.Dot(At - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude)) - At).sqrMagnitude > 480f * 480f) return 1;      // (nowhere near it)
                if (!_one._shapeAsked) { _one._shapeAsked = true; _one.StartCoroutine(_one.OnlyShape()); } return 0;      // (until it is known how it lies there, nobody sees anything)
            }
            var d = b - a; float far = d.magnitude, t = 0, T = 1; if (far < 0.1f) return 1; d /= far;
            for (int i = 0; i < 400 && t < far && T > 0.01f; i++) { float s = _one.Out(a + d * t); if (s > 3.4f) { t += s * 0.8f; continue; } float k = Mathf.Clamp01((1 - s) / 2.6f), step = 2.4f; T *= Mathf.Exp(-0.20f * k * k * (3 - 2 * k) * step); t += step; } return T;
        }
        bool _shapeAsked;
        /// <summary>For a copy of the game that draws nothing (a companion's): only how the town's cloud lies, so that it hides from her what it hides from everybody.</summary>
        IEnumerator OnlyShape()
        {
            var q = Resources.LoadAsync<TextAsset>("World/sky/bank"); while (!q.isDone) yield return null; var a = q.asset as TextAsset; if (a == null) yield break; var f = a.bytes; Resources.UnloadAsset(a);
            var t = Task.Run(() => ReadBody("bank", f)); while (!t.IsCompleted) yield return null; if (t.IsFaulted) { Debug.LogException(t.Exception); yield break; } t.Result.lit = null; _bank = t.Result;
        }
        static readonly Vector3[] Marks = { new Vector3(0, 10, -13), new Vector3(46, 4, -2), new Vector3(-68, 14, -58), new Vector3(20, 24, -138), new Vector3(-50, -26, 44) };
        float _veil = -1; static float Veil(Vector3 eye)
        {
            var o = _one; if (o._town == null) return 0; float best = 0; foreach (var m in Marks) best = Mathf.Max(best, Through(eye, At + m)); o._veil = o._veil < 0 ? best : Mathf.Lerp(o._veil, best, 1 - Mathf.Exp(-6f * Time.deltaTime)); return o._veil;
        }
    }
}
