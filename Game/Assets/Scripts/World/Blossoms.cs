using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.World
{
    /// <summary>
    /// The flowers and small plants of the land, each one of them whole: petals, veins, stamens, leaves (Art/overhaul/flowers makes them; Resources/Blossoms).
    /// Every kind is there a few times over, no two alike, and each of those four times: for an arm's length, for across the path, for across a field, for far off. All of
    /// them lie in one mesh, and where each plant stands lies in one list on the graphics card; the card draws them by itself from a short list of which are
    /// near enough and in view, made anew only when one has walked a step or looked around. Each plant goes over from one shape to the next in its own time,
    /// and stands at its full height as long as it is there; where the last of them end, Sprays goes on. Who wants plants somewhere makes a Bed of them (on any thread) and adds it:
    /// Meadow does, for the wild ones, Vistas.Fields, for the drifts along the railway, and Hedges, for the leaves of clipped hedges.
    /// </summary>
    [DefaultExecutionOrder(9003)]
    public sealed class Blossoms : MonoBehaviour
    {
        /// <summary>THE SWITCH: false, and Meadow draws its older, plainer plants as it did before (the drifts are then their soft far shape only).</summary>
        public static bool On = Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-noblossoms") < 0;

        // ---- what it costs: where one shape gives way to the next, in meters, for a plant half a meter tall (taller ones later, smaller ones sooner)
        const float FullTo = 3.0f, FullGone = 3.5f, MidTo = 8.8f, MidGone = 11.2f, FarTo = 22f, FarGone = 27f;
        /// <summary>How many plants there can be at once, all beds together; how many can be in one picture.</summary>
        const int Room = 1 << 18, Shown_ = 1 << 17;

        public static Blossoms One { get; private set; }
        /// <summary>It is there, or will be in a moment.</summary>
        public static bool Works { get; private set; }
        public static bool Ready => One != null && One._ready;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (!On || One != null || Town.Town.Blind || !SystemInfo.supportsIndirectArgumentsBuffer || SystemInfo.maxComputeBufferInputsVertex < 2) return; var sh = Resources.Load<Shader>("Shaders/Blossom"); if (sh == null || !sh.isSupported) { Debug.LogWarning("[Blossoms] its shader is missing or not for this graphics card: the meadows stay as they were"); return; }
            var g = new GameObject("Blossoms"); DontDestroyOnLoad(g); Works = true; One = g.AddComponent<Blossoms>(); One._shader = sh;
        }

        // ------------------------------------------------------------------ the kinds

        struct Look { public int v, nv, i, ni; }
        sealed class Kind { public string name; public float tall, wide, far; public int first, many; }
        static readonly Dictionary<string, Kind> _kinds = new Dictionary<string, Kind>(); static Look[] _looks; static float[] _far;      // (looks: four to a shape; far: by shape, how much later than others it turns plainer)

        /// <summary>The first shape of a kind and how many there are of it; -1 where there is none by that name. Only once this is Ready.</summary>
        public static int Shapes(string kind, out int many) { if (_kinds.TryGetValue(kind, out var k)) { many = k.many; return k.first; } many = 0; return -1; }

        [StructLayout(LayoutKind.Sequential)] struct Corner { public Vector3 p; public uint n, c, k; public ushort hx, hy, hz, hw; }
        static readonly VertexAttributeDescriptor[] Layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3), new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.UNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float16, 4),
        };
        sealed class Book { public byte[] all; public List<Kind> kinds = new List<Kind>(); public Look[] looks; public int corners, ends, vAt, iAt; }
        static Book Open(byte[] packed)
        {
            var o = new Book(); using (var from = new DeflateStream(new MemoryStream(packed), CompressionMode.Decompress)) using (var to = new MemoryStream(packed.Length * 2)) { from.CopyTo(to, 1 << 18); o.all = to.ToArray(); }
            var b = o.all; int k = 4; int N() { int v = BitConverter.ToInt32(b, k); k += 4; return v; } float F() { float v = BitConverter.ToSingle(b, k); k += 4; return v; }
            if (b[0] != 'B' || b[3] != '2') throw new Exception("not one of ours"); int kinds = N(); o.corners = N(); o.ends = N(); var looks = new List<Look>();
            for (int q = 0; q < kinds; q++)
            {
                int l = b[k++]; var d = new Kind { name = System.Text.Encoding.ASCII.GetString(b, k, l) }; k += l; d.tall = F(); d.wide = F(); d.many = N(); d.first = looks.Count / 4; d.far = Mathf.Clamp(Mathf.Sqrt(Mathf.Max(d.tall, d.wide * 1.4f) / 0.5f), 0.75f, 1.2f); o.kinds.Add(d);
                for (int r = 0; r < d.many * 4; r++) looks.Add(new Look { v = N(), nv = N(), i = N(), ni = N() });
            }
            o.looks = looks.ToArray(); o.vAt = k; o.iAt = k + o.corners * 32; if (o.iAt + o.ends * 2 != b.Length) throw new Exception("it is cut short"); return o;
        }

        // ------------------------------------------------------------------ beds

        /// <summary>One plant, as the graphics card has it (Blossom.shader: the same, in the same order).</summary>
        [StructLayout(LayoutKind.Sequential)] public struct Plant { public Vector3 at; public uint own, tint, slope; public float born, reach; }
        /// <summary>Plants being put together for a bed (on any thread).</summary>
        public sealed class Sowing
        {
            internal readonly List<Plant> plants = new List<Plant>(); internal readonly List<int> shape = new List<int>(); public int Count => plants.Count;
            /// <param name="rank">0 to 1: those near 1 are only there close by, those near 0 as far as there are any.</param>
            /// <param name="sx">How much the ground rises to a meter in x (sz: in z).</param>
            /// <param name="reach">How far off they can be seen (meters).</param>
            public void Add(int shape, Vector3 at, float yaw, float size, float rank, float luck, Color32 petals, float tone, float sx, float sz, float reach, bool afloat = false)
            {
                uint B(float f) => (uint)Mathf.Clamp(Mathf.RoundToInt(f * 255f), 0, 255); uint H(float f) => (uint)Mathf.Clamp(Mathf.RoundToInt((f * 0.125f + 0.5f) * 65535f), 0, 65535);
                plants.Add(new Plant { at = at, own = B(Mathf.Repeat(yaw / 6.2831853f, 1f)) | B(size * 0.5f) << 8 | B(rank) << 16 | B(luck) << 24, tint = (uint)(petals.r | petals.g << 8 | petals.b << 16) | B(tone * 0.5f) << 24, slope = H(sx) | H(sz) << 16, born = 0, reach = afloat ? -reach : reach }); this.shape.Add(shape);
            }
        }
        internal struct Part { public int shape, from, n; public Vector3 mid; public float r, reach; }
        /// <summary>Plants that come and go together; within it they lie sorted by kind, by small squares, and in each of those by rank: the ones that stay longest come first.</summary>
        public sealed class Bed { internal Plant[] plants; internal Part[] parts; internal int at = -1; internal Vector3 mid; internal float r, reach; public bool Shown = true; public int Count => n; internal int n; internal Vector3[] spot; internal byte[] rank; }

        /// <summary>Makes a bed of what was sown, in squares of so many meters (on any thread).</summary>
        public static Bed Lay(Sowing s, float square)
        {
            int n = s.plants.Count; if (n == 0) return null; var key = new long[n]; var ix = new int[n]; var sort = new long[n]; for (int i = 0; i < n; i++) { var p = s.plants[i].at; key[i] = (long)s.shape[i] << 40 | (long)((Mathf.FloorToInt(p.x / square) + (1 << 18)) & 0xfffff) << 20 | (long)((Mathf.FloorToInt(p.z / square) + (1 << 18)) & 0xfffff); ix[i] = i; sort[i] = i; }
            Array.Sort(sort, (a, b) => { int c = key[a].CompareTo(key[b]); return c != 0 ? c : (s.plants[(int)a].own >> 16 & 255).CompareTo(s.plants[(int)b].own >> 16 & 255); }); var old = key; key = new long[n]; for (int i = 0; i < n; i++) { ix[i] = (int)sort[i]; key[i] = old[ix[i]]; } var bed = new Bed { plants = new Plant[n], n = n }; var parts = new List<Part>(); Vector3 lo = Vector3.one * 1e9f, hi = -lo; for (int i = 0; i < n; i++) { var p = bed.plants[i] = s.plants[ix[i]]; lo = Vector3.Min(lo, p.at); hi = Vector3.Max(hi, p.at); bed.reach = Mathf.Max(bed.reach, Mathf.Abs(p.reach)); }
            for (int i = 0; i < n;) { int j = i; float most = 0; Vector3 a = bed.plants[i].at, b = a; while (j < n && key[j] == key[i]) { most = Mathf.Max(most, Mathf.Abs(bed.plants[j].reach)); a = Vector3.Min(a, bed.plants[j].at); b = Vector3.Max(b, bed.plants[j].at); j++; } parts.Add(new Part { shape = (int)(key[i] >> 40), from = i, n = j - i, mid = (a + b) / 2 + Vector3.up * 0.4f, r = (b - a).magnitude / 2 + 1.3f, reach = most }); i = j; }
            bed.spot = new Vector3[n]; bed.rank = new byte[n]; for (int i = 0; i < n; i++) { bed.spot[i] = bed.plants[i].at; bed.rank[i] = (byte)(bed.plants[i].own >> 16); } bed.parts = parts.ToArray(); bed.mid = (lo + hi) / 2; bed.r = (hi - lo).magnitude / 2 + 1.5f; return bed;
        }

        readonly List<Bed> _beds = new List<Bed>(); readonly List<(int at, int n)> _free = new List<(int, int)> { (0, Room) }; bool _changed; float _told = -1e9f;
        /// <summary>Plants it. They are all there in half a second, each in its place.</summary>
        public void Add(Bed b)
        {
            if (b == null || !_ready || b.at >= 0) return; int best = -1; for (int i = 0; i < _free.Count; i++) if (_free[i].n >= b.n && (best < 0 || _free[i].n < _free[best].n)) best = i;
            if (best < 0) { if (Time.unscaledTime > _told + 60f) { _told = Time.unscaledTime; Debug.LogWarning("[Blossoms] no more room for flowers"); } return; }
            var f = _free[best]; b.at = f.at; if (f.n == b.n) _free.RemoveAt(best); else _free[best] = (f.at + b.n, f.n - b.n); float now = Clock; for (int i = 0; i < b.n; i++) b.plants[i].born = now; _list.SetData(b.plants, 0, b.at, b.n); b.plants = Array.Empty<Plant>(); _beds.Add(b); _changed = true;
        }
        public void Remove(Bed b)
        {
            if (b == null || b.at < 0 || !_beds.Remove(b)) return; int at = b.at, n = b.n; b.at = -1; _changed = true;
            for (int i = _free.Count - 1; i >= 0; i--) { var f = _free[i]; if (f.at + f.n == at) { at = f.at; n += f.n; _free.RemoveAt(i); } else if (at + n == f.at) { n += f.n; _free.RemoveAt(i); } } _free.Add((at, n));
        }
        public void Show(Bed b, bool on) { if (b != null && b.Shown != on) { b.Shown = on; _changed = true; } }

        // ------------------------------------------------------------------ getting ready

        Shader _shader; Material _mat; Mesh _mesh; bool _ready; GraphicsBuffer _list, _show, _args; RenderParams _rp; uint[] _pick; int[] _count, _start; GraphicsBuffer.IndirectDrawIndexedArgs[] _go;
        static readonly int EyeId = Shader.PropertyToID("_TgFloraEye"), NowId = Shader.PropertyToID("_BlNow"); static float Clock => Time.unscaledTime;

        IEnumerator Start() => Hitches.Each("blossoms, getting ready", MakeReady());
        IEnumerator MakeReady()
        {
            var sw = System.Diagnostics.Stopwatch.StartNew(); var ask = Resources.LoadAsync<TextAsset>("Blossoms/blossoms"); yield return ask; if (!(ask.asset is TextAsset ta)) { Stop("there are no shapes"); yield break; }
            var packed = ta.bytes; Resources.UnloadAsset(ta); var job = Task.Run(() => Open(packed)); while (!job.IsCompleted) yield return null; if (job.IsFaulted) { Stop(job.Exception.GetBaseException().Message); yield break; }
            const MeshUpdateFlags Fast = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers; var b = job.Result; _mesh = new Mesh { name = "blossoms" }; _mesh.SetVertexBufferParams(b.corners, Layout); _mesh.SetIndexBufferParams(b.ends, IndexFormat.UInt16);
            // (a few megabytes a frame, so that nothing stands still for it)
            const int Some = 1 << 16; for (int i = 0; i < b.corners; i += Some) { int n = Mathf.Min(Some, b.corners - i); _mesh.SetVertexBufferData(b.all, b.vAt + i * 32, i * 32, n * 32, 0, Fast); if ((i / Some & 1) == 1) yield return null; }
            for (int i = 0; i < b.ends; i += Some * 8) { int n = Mathf.Min(Some * 8, b.ends - i); _mesh.SetIndexBufferData(b.all, b.iAt + i * 2, i * 2, n * 2, Fast); yield return null; }
            _mesh.subMeshCount = 1; _mesh.SetSubMesh(0, new SubMeshDescriptor(0, b.ends), Fast); _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1000f); _mesh.UploadMeshData(true);
            _looks = b.looks; _far = new float[_looks.Length / 4]; foreach (var k in b.kinds) { _kinds[k.name] = k; for (int i = 0; i < k.many; i++) _far[k.first + i] = k.far; }
            _list = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Room, 32); _show = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Shown_, 4); _args = new GraphicsBuffer(GraphicsBuffer.Target.IndirectArguments, _looks.Length, GraphicsBuffer.IndirectDrawIndexedArgs.size); _go = new GraphicsBuffer.IndirectDrawIndexedArgs[_looks.Length]; _pick = new uint[Shown_]; _count = new int[_looks.Length]; _start = new int[_looks.Length];
            _mat = new Material(_shader) { name = "blossoms" }; _mat.SetBuffer("_Plants", _list); _mat.SetBuffer("_Pick", _show); _mat.SetVector("_BlBand", new Vector4(FullTo, FullGone, MidTo, MidGone)); _mat.SetVector("_BlFar", new Vector4(FarTo, FarGone));
            _rp = new RenderParams(_mat) { shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true, lightProbeUsage = LightProbeUsage.Off, reflectionProbeUsage = ReflectionProbeUsage.Off }; _ready = true; Debug.Log($"[Blossoms] {_kinds.Count} kinds, {_far.Length} shapes, {b.ends / 3000}k triangles; ready after {sw.ElapsedMilliseconds} ms");
        }
        void Stop(string why) { Works = false; Debug.LogWarning("[Blossoms] " + why + ": the meadows stay as they were"); enabled = false; }
        void OnDestroy() { _list?.Dispose(); _show?.Dispose(); _args?.Dispose(); if (_mesh != null) Destroy(_mesh); if (_mat != null) Destroy(_mat); if (One == this) { One = null; Works = false; } }

        // ------------------------------------------------------------------ which of them are drawn

        struct Hit { public int key, from, n; }
        readonly List<Hit> _hits = new List<Hit>(16384); readonly Plane[] _view = new Plane[6]; Vector3 _eye = Vector3.one * 1e7f, _way; float _lens; bool _others; int _calls, _drawn; long _tris;
        void LateUpdate() { using (Hitches.Took("blossoms")) After(); }
        void After()
        {
            if (!_ready || _beds.Count == 0 && _drawn == 0 || Down.Shut) return; var cam = Camera.main; if (cam == null) return; var eye = Fly.Drone.Eye; var way = cam.transform.forward; bool others = Fly.Drone.Full || Camera.allCamerasCount > 1;
            // (the list is good for a step and a small turn of the head: what is just out of view is in it too)
            if (_changed || (eye - _eye).sqrMagnitude > 0.25f || Vector3.Dot(way, _way) < 0.9945f || Mathf.Abs(cam.fieldOfView - _lens) > 2f || others != _others) { _changed = false; _eye = eye; _way = way; _lens = cam.fieldOfView; _others = others; Choose(cam, eye, others); }
            if (_drawn == 0) return; Shader.SetGlobalVector(EyeId, eye); _mat.SetFloat(NowId, Clock); _rp.worldBounds = new Bounds(eye, new Vector3(240, 400, 240)); Graphics.RenderMeshIndirect(_rp, _mesh, _args, _calls);
        }

        void Choose(Camera cam, Vector3 eye, bool others)
        {
            GeometryUtility.CalculateFrustumPlanes(cam, _view); _hits.Clear(); Array.Clear(_count, 0, _count.Length); const float Step = 0.6f; int all = 0;
            for (int b = 0; b < _beds.Count; b++)
            {
                var bed = _beds[b]; if (!bed.Shown || (bed.mid - eye).magnitude - bed.r > bed.reach + Step || !Seen(bed.mid, bed.r, eye, others)) continue; var parts = bed.parts;
                for (int i = 0; i < parts.Length; i++)
                {
                    ref var p = ref parts[i]; float d = (p.mid - eye).magnitude, near = d - p.r - Step, f = _far[p.shape]; if (near > p.reach || !Seen(p.mid, p.r, eye, others)) continue;
                    // (those the shader would leave out at that distance anyway aren't even asked for; it says how few in the same way: Blossom.shader, "few")
                    float t = Mathf.Clamp01((near / p.reach - 0.55f) / 0.37f), few = (1f - 0.72f * t * t * (3f - 2f * t)) * 1.10f * 255f; int n = p.n; if (few < 255f) { int lo = 0; while (lo < n) { int m = (lo + n) / 2; if (bed.rank[p.from + m] > few) n = m; else lo = m + 1; } }
                    if (near < MidGone * f)
                    {
                        // (close by, each by itself: the full shapes cost the most)
                        for (int q = p.from; q < p.from + n; q++)
                        {
                            float e = (bed.spot[q] - eye).magnitude; if (!Seen(bed.spot[q] + Vector3.up * 0.4f, 0.7f, eye, others)) continue;
                            if (e - Step < FullGone * f) Hits(p.shape * 4, bed.at + q, 1); if (e + Step > FullTo * f && e - Step < MidGone * f) Hits(p.shape * 4 + 1, bed.at + q, 1); if (e + Step > MidTo * f) Hits(p.shape * 4 + 2, bed.at + q, 1);
                        }
                    }
                    else { if (near < FarGone * f) Hits(p.shape * 4 + 2, bed.at + p.from, n); if (d + p.r + Step > FarTo * f) Hits(p.shape * 4 + 3, bed.at + p.from, n); }
                }
            }
            void Hits(int key, int from, int n) { if (all + n > Shown_) return; all += n; _count[key] += n; _hits.Add(new Hit { key = key, from = from, n = n }); }
            _calls = 0; _tris = 0; int at = 0; for (int k = 0; k < _count.Length; k++) { _start[k] = at; if (_count[k] == 0) continue; var l = _looks[k]; _go[_calls++] = new GraphicsBuffer.IndirectDrawIndexedArgs { indexCountPerInstance = (uint)l.ni, instanceCount = (uint)_count[k], startIndex = (uint)l.i, baseVertexIndex = (uint)l.v, startInstance = (uint)at }; at += _count[k]; _tris += (long)(l.ni / 3) * _count[k]; }
            // (what a number says: which plant, which of its four shapes, and how much later than others it turns plainer)
            for (int i = 0; i < _hits.Count; i++) { var h = _hits[i]; uint mark = (uint)(h.key % 4) << 24 | (uint)Mathf.Clamp(Mathf.RoundToInt(_far[h.key / 4] * 32f), 1, 63) << 26; int to = _start[h.key]; for (int q = 0; q < h.n; q++) _pick[to + q] = (uint)(h.from + q) | mark; _start[h.key] = to + h.n; }
            _drawn = all; if (all == 0) return; _show.SetData(_pick, 0, 0, all); _args.SetData(_go, 0, 0, _calls);
        }
        bool Seen(Vector3 p, float r, Vector3 eye, bool others)
        {
            float d = (p - eye).magnitude; if (others && d < 60f + r) return true; r += 1f + d * 0.13f; for (int k = 0; k < 4; k++) if (_view[k].GetDistanceToPoint(p) < -r) return false; return true;
        }
        /// <summary>For the tests.</summary>
        public string Shown() => $"{_beds.Count} beds of flowers, {_drawn} plants in the picture's list, at most {_tris / 1000}k triangles in {_calls} lots";
    }
}
