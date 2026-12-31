using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Net;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.World
{
    /// <summary>
    /// Overmorrow, the town in the sky. It hangs inside one cloud that never moves, high over the tallest mountain: its parts at different
    /// heights from long white arcs, joined by footways and by streams of air. What it looks like, what is solid and where everything is
    /// comes from Art/world/towns/overmorrow_out.py (Resources/World/sky/shape.bytes and town.json), its cloud from overmorrow_cloud.py.
    /// The town is read when somebody comes near and let go of when nobody is; reading and unpacking happen on other threads, and it is put
    /// up one part a frame, so that nothing halts while one flies toward it.
    /// Parts of this class: .Cloud (its cloud and the others up there), .Socks (the odd socks, drawn by the card), .Air (streams that carry).
    /// </summary>
    public sealed partial class SkyTown : MonoBehaviour
    {
        const float Come = 1600f, Go = 2600f, Seen = 750f;
        static SkyTown _one;
        public static SkyTown One => _one;
        public const string Name = "Overmorrow";
        /// <summary>Where it hangs: its own measures count from here (x east, y up, z north). Known as soon as There was asked.</summary>
        public static Vector3 At { get; private set; }
        /// <summary>There is such a town in this game, and the land it hangs over. Worked out when it is first asked.</summary>
        public static bool There
        {
            get
            {
                if (_told != null) return true; if (_looked || !BigLand.There) return false; BigLand.Warm(); if (!BigLand.Tops.Any()) return false; _looked = true;
                var j = Resources.Load<TextAsset>("World/sky/town"); if (j == null) return false; var told = JObject.Parse(j.text); Resources.UnloadAsset(j); At = BigLand.Tops.OrderByDescending(t => t.at.y).First().at - V(told["summit"]); _told = told; return true;
            }
        }
        static JObject _told; static bool _looked;
        /// <summary>What its own file says of it: ledges, homes, footways, lights (town.json).</summary>
        public static JObject Told => There ? _told : null;
        /// <summary>It stands: drawn and solid.</summary>
        public static bool Up => _one != null && _one._up;
        /// <summary>The middle of it all.</summary>
        public static Vector3 Middle => At + new Vector3(0, 5f, -20f);
        /// <summary>Is a place inside the town's hollow (in its cloud's middle, where the air is clear)?</summary>
        public static bool Holds(Vector3 p) { if (!There) return false; var q = p - At; q.y *= 1.5f; q.z += 20f; return q.sqrMagnitude < 190f * 190f; }

        public static void Ensure()
        {
            if (_one != null) return; var g = new GameObject("Sky town"); DontDestroyOnLoad(g); _one = g.AddComponent<SkyTown>();
        }

        GameObject _town; bool _coming, _up; Material _solid, _grass, _glass, _core, _fall, _ball, _line; float _clockAt;
        static bool Draws => !NetGame.Headless && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;
        static Vector3 V(JToken t) => new Vector3((float)t[0], (float)t[1], (float)t[2]);

        IEnumerator Start()
        {
            while (!Town.Town.Ready || !BigLand.There) yield return null;
            if (!There) { enabled = false; yield break; } ReadStreams();
            if (!Draws) yield break;
            Material M(string shader) { var s = Resources.Load<Shader>("Shaders/" + shader); if (s == null) { Debug.LogWarning("[SkyTown] no shader " + shader); return null; } return new Material(s) { name = shader }; }
            _solid = M("OmSolid"); if ((_grass = M("OmSolid")) != null) { _grass.name = "grass"; _grass.SetFloat("_InkRef", 64); } _glass = M("OmGlass"); _core = M("OmCore"); _fall = M("OmFall"); _ball = M("OmBall"); _line = M("OmLine");
            yield return Gather();
        }

        void Update() { using (Hitches.Took("Sky town")) Every(); }
        void Every()
        {
            if (_streams.Count == 0) return; var eye = Fly.Drone.Eye; var me = Media.Radio.LocalPlayer(); float d = Vector3.Distance(eye, Middle); if (me != null) d = Mathf.Min(d, Vector3.Distance(me.transform.position, Middle));
            if (_town == null) { if (d < Come && !_coming) StartCoroutine(Hitches.Each("Sky town", Fetch())); }
            else if (d > Go && _up) Drop();
        }

        void LateUpdate() { using (Hitches.Took("Sky town")) After(); }
        void After()
        {
            if (_streams.Count == 0) return; SkyMist.Listen(); if (!Draws) { if (TestStray && Media.Radio.LocalPlayer() is Player.FirstPersonController who) StrayStep(who.transform.position); return; } var eye = Fly.Drone.Eye; Colors(); CloudStep(eye); var mine = Media.Radio.LocalPlayer(); StrayStep(mine != null ? mine.transform.position : eye); if (_town == null) return;
            bool seen = SeenFrom(eye); if (_seen != seen || _seenOf != _drawn.Count) { _seen = seen; _seenOf = _drawn.Count; foreach (var r in _drawn) if (r != null) r.enabled = seen; foreach (var l in _lights) if (l.light != null) l.light.enabled = seen; }      // (only the drawing: what is solid stays)
            if (!seen) return; Turn(); SocksStep(eye); DriftStep(eye);
        }
        bool _seen = true; int _seenOf;
        /// <summary>From outside its cloud nothing of it is seen, save on the last stretch up through the hole over the mountain.</summary>
        static bool SeenFrom(Vector3 eye)
        {
            var q = eye - At; if (q.sqrMagnitude > Seen * Seen && q.y > -140f) return false; if (q.y > -140f) return true; float side = new Vector2(q.x, q.z + 30f).magnitude; return side < 60f + -q.y * 0.42f && q.y > -330f;
        }

        // ------------------------------------------------------------------ reading it

        [StructLayout(LayoutKind.Sequential)] struct Corner { public Vector3 p; public uint n, c, k; }
        static readonly VertexAttributeDescriptor[] Row = { new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3), new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.UNorm8, 4) };
        const MeshUpdateFlags Quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers | MeshUpdateFlags.DontResetBoneBounds;
        sealed class Shape { public Corner[] corners; public ushort[] few; public int[] many; }
        sealed class Part { public string name; public int move; public Vector3 at; public float yaw; public Bounds box; public readonly Shape[] shapes = new Shape[5]; public Vector3[] solid; public int[] faces; }
        sealed class Whole { public readonly List<Part> parts = new List<Part>(); public Vector3[] linePoints, lineWays; public Vector4[] lineU; public Vector2[] lineW; public int[] lineFaces; public Vector4[] hues; public Sock[] socks; }

        /// <summary>On another thread: the file unpacked and made ready to be handed to the card.</summary>
        static Whole Read(byte[] file)
        {
            var b = Packed.Open(file); if (b.Int() != 0x31544D4F) throw new InvalidDataException("not the sky town"); var w = new Whole(); int parts = b.Int();
            for (int i = 0; i < parts; i++)
            {
                var p = new Part { name = b.Word(), move = b.Small(), at = b.Three(), yaw = b.Float() }; Vector3 lo = b.Three(), size = b.Three(); p.box = new Bounds(lo + size / 2, size); var step = size / 65535f;
                for (int s = 0; s < 5; s++)
                {
                    int nv = b.Int(), ni = b.Int(); if (nv == 0) continue; ushort[] x = b.Many<ushort>(nv, 2), y = b.Many<ushort>(nv, 2), z = b.Many<ushort>(nv, 2); byte[] nx = b.Raw(nv), ny = b.Raw(nv), nz = b.Raw(nv), r = b.Raw(nv), g = b.Raw(nv), l = b.Raw(nv), a = b.Raw(nv), kind = b.Raw(nv), par = b.Raw(nv); var c = new Corner[nv];
                    for (int q = 0; q < nv; q++) c[q] = new Corner { p = new Vector3(lo.x + x[q] * step.x, lo.y + y[q] * step.y, lo.z + z[q] * step.z), n = nx[q] | (uint)ny[q] << 8 | (uint)nz[q] << 16, c = r[q] | (uint)g[q] << 8 | (uint)l[q] << 16 | (uint)a[q] << 24, k = kind[q] | (uint)par[q] << 8 };
                    var o = new Shape { corners = c }; if (nv < 65536) o.few = b.Many<ushort>(ni, 2); else o.many = b.Many<int>(ni, 4); p.shapes[s] = o;
                }
                int sv = b.Int(), si = b.Int();
                if (sv > 0)
                {
                    ushort[] x = b.Many<ushort>(sv, 2), y = b.Many<ushort>(sv, 2), z = b.Many<ushort>(sv, 2); p.solid = new Vector3[sv]; for (int q = 0; q < sv; q++) p.solid[q] = new Vector3(lo.x + x[q] * step.x, lo.y + y[q] * step.y, lo.z + z[q] * step.z);
                    // (the threads are hair: nobody bumps into them, least of all a balloon as wide as a house)
                    // (each face both ways round: a skin of the drawing has no inside, and physics only feels a face from its front)
                    p.faces = new int[si * 2]; if (sv < 65536) { var f = b.Many<ushort>(si, 2); for (int q = 0; q < si; q++) p.faces[q] = f[q]; } else { var f = b.Many<int>(si, 4); Array.Copy(f, p.faces, si); }
                    for (int q = 0; q < si; q += 3) { p.faces[si + q] = p.faces[q]; p.faces[si + q + 1] = p.faces[q + 2]; p.faces[si + q + 2] = p.faces[q + 1]; }
                }
                w.parts.Add(p);
            }
            // hairs of light: a flat ribbon each, two corners a point; the shader turns it to whoever looks
            int hairs = b.Int(); var lp = new List<Vector3>(); var lt = new List<Vector3>(); var lu = new List<Vector4>(); var lw = new List<Vector2>(); var li = new List<int>();
            for (int i = 0; i < hairs; i++)
            {
                int kind = b.Small(), stream = b.Small(), n = b.Int(); float wide = b.Float(); float[] x = b.Many<float>(n, 4), y = b.Many<float>(n, 4), z = b.Many<float>(n, 4), clear = b.Many<float>(n, 4), along = b.Many<float>(n, 4); int at = lp.Count;
                for (int q = 0; q < n; q++)
                {
                    int e = Mathf.Max(0, q - 1), f = Mathf.Min(n - 1, q + 1); var p = new Vector3(x[q], y[q], z[q]); var t = (new Vector3(x[f], y[f], z[f]) - new Vector3(x[e], y[e], z[e])).normalized;
                    for (int s = -1; s < 2; s += 2) { lp.Add(p); lt.Add(t); lu.Add(new Vector4(s, along[q], wide, clear[q])); lw.Add(new Vector2(kind, stream)); }
                    if (q > 0) { int k = at + q * 2; li.Add(k - 2); li.Add(k - 1); li.Add(k); li.Add(k); li.Add(k - 1); li.Add(k + 1); }
                }
            }
            w.linePoints = lp.ToArray(); w.lineWays = lt.ToArray(); w.lineU = lu.ToArray(); w.lineW = lw.ToArray(); w.lineFaces = li.ToArray();
            int hues = b.Int(); w.hues = new Vector4[24]; for (int i = 0; i < hues; i++) { var c = b.Raw(3); if (i < 24) w.hues[i] = (Vector4)new Color32(c[0], c[1], c[2], 255).Linear(); }
            w.socks = ReadSocks(b); return w;
        }

        // ------------------------------------------------------------------ putting it up

        readonly List<Renderer> _drawn = new List<Renderer>(); readonly List<Mesh> _meshes = new List<Mesh>(); readonly List<(Transform t, bool wheel, Quaternion was, float seed)> _turning = new List<(Transform, bool, Quaternion, float)>(); readonly List<(Light light, float power)> _lights = new List<(Light, float)>();

        IEnumerator Fetch()
        {
            _coming = true; float t0 = Time.realtimeSinceStartup; var q = Resources.LoadAsync<TextAsset>("World/sky/shape"); while (!q.isDone) yield return null; var a = q.asset as TextAsset; if (a == null) { enabled = false; yield break; } var file = a.bytes; Resources.UnloadAsset(a); yield return null;
            var read = Task.Run(() => Read(file)); while (!read.IsCompleted) yield return null; if (read.IsFaulted) { Debug.LogException(read.Exception); _coming = false; enabled = false; yield break; }
            var w = read.Result; var root = new GameObject("Overmorrow"); root.transform.SetParent(transform, false); root.transform.position = At; _town = root; var solids = new List<(GameObject, Mesh)>();
            foreach (var p in w.parts)
            {
                var g = new GameObject(p.name); g.transform.SetParent(root.transform, false); g.transform.localPosition = p.at; g.transform.localRotation = Quaternion.Euler(0, -p.yaw, 0);
                if (Draws) for (int s = 0; s < 5; s++) if (p.shapes[s] != null) { Draw(g, p, s); if (p.shapes[s].corners.Length > 30000) yield return null; }
                if (p.move != 0) _turning.Add((g.transform, p.move == 1, g.transform.localRotation, solids.Count * 1.7f + _turning.Count * 2.3f));
                if (p.solid != null && p.name != "threads") { var m = new Mesh { name = p.name + " solid", indexFormat = p.solid.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; m.SetVertices(p.solid); m.SetIndices(p.faces, MeshTopology.Triangles, 0, false); m.bounds = p.box; _meshes.Add(m); solids.Add((g, m)); }
                yield return null;
            }
            if (Draws) { Hairs(w, root.transform); SetSocks(w); SetDrift(); Lamps(root.transform); }
            yield return null; var ready = Solids.Ready(solids.Select(s => s.Item2)); while (!ready.IsCompleted) yield return null;
            foreach (var (g, m) in solids) { Solids.Now(m); g.AddComponent<MeshCollider>().sharedMesh = m; yield return null; }
            yield return Trees(root.transform); yield return Stand(root.transform);
            _up = true; _coming = false; Debug.Log($"[SkyTown] the town stands: {w.parts.Count} parts, {w.socks.Length} socks, {Time.realtimeSinceStartup - t0:0.0} s");
        }

        void Draw(GameObject g, Part p, int s)
        {
            var sh = p.shapes[s]; int n = sh.corners.Length, k = sh.few != null ? sh.few.Length : sh.many.Length; var m = new Mesh { name = p.name }; m.SetVertexBufferParams(n, Row); m.SetVertexBufferData(sh.corners, 0, 0, n, 0, Quiet);
            m.SetIndexBufferParams(k, sh.few != null ? IndexFormat.UInt16 : IndexFormat.UInt32); if (sh.few != null) m.SetIndexBufferData(sh.few, 0, 0, k, Quiet); else m.SetIndexBufferData(sh.many, 0, 0, k, Quiet); m.subMeshCount = 1; m.SetSubMesh(0, new SubMeshDescriptor(0, k) { bounds = p.box, vertexCount = n }, Quiet); m.bounds = p.box; m.UploadMeshData(true);
            var mat = s == 0 ? (g.name.StartsWith("grass") ? _grass : _solid) : s == 1 ? _glass : s == 2 ? _core : s == 3 ? _fall : _ball; if (mat == null) return; Show(g.transform, s == 0 ? "body" : s == 1 ? "glass" : s == 2 ? "light" : s == 3 ? "falling water" : "water", m, mat, s == 0);
        }
        MeshRenderer Show(Transform under, string name, Mesh m, Material mat, bool shades)
        {
            _meshes.Add(m); var g = new GameObject(name); g.transform.SetParent(under, false); g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = shades ? ShadowCastingMode.On : ShadowCastingMode.Off; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion; _drawn.Add(r); return r;
        }
        void Hairs(Whole w, Transform under)
        {
            if (_line == null || w.linePoints.Length == 0) return; var m = new Mesh { name = "hairs of light", indexFormat = IndexFormat.UInt32 }; m.SetVertices(w.linePoints); m.SetNormals(w.lineWays); m.SetUVs(0, w.lineU); m.SetUVs(1, w.lineW); m.SetIndices(w.lineFaces, MeshTopology.Triangles, 0, false); m.bounds = new Bounds(new Vector3(0, -300, 0), new Vector3(900, 1500, 900)); m.UploadMeshData(true); Show(under, "air and threads", m, _line, false);
        }
        void Lamps(Transform under)
        {
            foreach (var l in _told["lights"]) { var g = new GameObject("light"); g.transform.SetParent(under, false); g.transform.localPosition = V(l["at"]); var u = g.AddComponent<Light>(); u.type = LightType.Point; u.shadows = LightShadows.None; float p = (float)l["power"]; ColorUtility.TryParseHtmlString((string)l["color"], out var c); u.color = c; bool room = p < 150f; u.range = room ? 9f : 6f + Mathf.Sqrt(p) * 1.35f; u.intensity = 0; _lights.Add((u, p * (room ? 0.034f : 0.011f))); }      // (a home's lamp, a stall's: near what it shines on, and strong enough there)
        }
        IEnumerator Trees(Transform under)
        {
            foreach (var id in new[] { "wild_birch", "wild_birch_mid" }) if (!StreetBuilder.Known(id)) { var q = Resources.LoadAsync<GameObject>("Catalogue/" + id); while (!q.isDone) yield return null; if (!StreetBuilder.Known(id)) StreetBuilder.Keep(id, q.asset as GameObject); }
            var near = StreetBuilder.Prefab("wild_birch"); var mid = StreetBuilder.Prefab("wild_birch_mid"); if (near == null) yield break;
            foreach (var b in _told["birches"])
            {
                var g = new GameObject("birch"); g.transform.SetParent(under, false); g.transform.localPosition = V(b["at"]); g.transform.localRotation = Quaternion.Euler(0, (float)b["yaw"], 0); g.transform.localScale = Vector3.one * (float)b["size"];
                Renderer[] Of(GameObject p) { var o = Instantiate(p, g.transform); o.transform.localPosition = Vector3.zero; o.transform.localRotation = Quaternion.identity; foreach (var c in o.GetComponentsInChildren<Collider>()) { c.enabled = false; Destroy(c); } return o.GetComponentsInChildren<Renderer>(); }
                var a = Of(near); if (mid != null) { var c = Of(mid); var lod = g.AddComponent<LODGroup>(); lod.SetLODs(new[] { new LOD(0.22f, a), new LOD(0.004f, c) }); lod.RecalculateBounds(); _drawn.AddRange(c); } _drawn.AddRange(a);
                var trunk = g.AddComponent<CapsuleCollider>(); trunk.radius = 0.13f; trunk.height = 4f; trunk.center = Vector3.up * 2f; yield return null;
            }
        }
        void Drop()
        {
            _up = false; Destroy(_town); _town = null; _drawn.Clear(); _turning.Clear(); _lights.Clear(); foreach (var m in _meshes) Destroy(m); _meshes.Clear(); FreeSocks(); FreeDrift();
        }

        // ------------------------------------------------------------------ what moves, and its light

        void Turn()
        {
            float t = Time.time; foreach (var (o, wheel, was, seed) in _turning) if (o != null) o.localRotation = wheel ? was * Quaternion.AngleAxis(t * (9f + seed % 3f) + seed * 40f, Vector3.forward) : was * Quaternion.Euler(0, Mathf.Sin(t * 0.31f + seed) * 14f + Mathf.Sin(t * 0.83f + seed * 2) * 5f, 0);
            float night = _night; foreach (var (l, p) in _lights) if (l != null) l.intensity = p * (0.35f + 0.95f * night);
        }

        static readonly int IdLight = Shader.PropertyToID("_OmLight"), IdShade = Shader.PropertyToID("_OmShade"), IdDeep = Shader.PropertyToID("_OmDeep"), IdSun = Shader.PropertyToID("_OmSun"), IdFar = Shader.PropertyToID("_OmFar"), IdDir = Shader.PropertyToID("_OmSunDir"), IdClock = Shader.PropertyToID("_OmClock"), IdLoud = Shader.PropertyToID("_OmLoud"), IdLoud2 = Shader.PropertyToID("_OmLoud2"), IdGlow = Shader.PropertyToID("_TgTownGlow");
        float _night; Vector3 _sun = Vector3.up;
        /// <summary>The colors of the moment: the cloud takes them from the sky, as the low clouds do, a little lighter because it is up in the open.</summary>
        void Colors()
        {
            var sky = RenderSettings.skybox; if (sky == null || !sky.HasProperty("_CloudColor")) return; Vector4 L(string n) => (Vector4)sky.GetColor(n).linear;
            Vector4 light = L("_CloudColor"), shade = L("_CloudShade"), sun = L("_SunColor"), far = (Vector4)Looks.Far(sky.GetColor("_Horizon"), sky.GetColor("_Zenith")).linear; float big = Mathf.Max(sun.x, sun.y, sun.z, 1f); sun /= big; _sun = ((Vector3)sky.GetVector("_SunDir")).normalized; var lamp = Shader.GetGlobalColor(IdGlow); _night = Mathf.Clamp01(Mathf.Max(lamp.r, lamp.g, lamp.b) * 0.85f);
            Shader.SetGlobalVector(IdLight, light); Shader.SetGlobalVector(IdShade, Vector4.Lerp(shade, light, 0.22f)); Shader.SetGlobalVector(IdDeep, Vector4.Scale(shade, new Vector4(0.62f, 0.64f, 0.74f, 1))); Shader.SetGlobalVector(IdSun, sun); Shader.SetGlobalVector(IdFar, far); Shader.SetGlobalVector(IdDir, _sun);
            Shader.SetGlobalFloat(IdClock, Time.time % 7200f); Shader.SetGlobalVector(IdLoud, new Vector4(1, 1, WindDay ? 1 : 0, 0.8f)); Shader.SetGlobalVector(IdLoud2, Vector4.one);
        }
    }

    static class Hue { public static Color Linear(this Color32 c) => ((Color)c).linear; }
}
