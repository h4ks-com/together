using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Together.Net;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.World
{
    /// <summary>
    /// Undertow, the town under the sea. The floor of the bay breaks off there, and a town has grown on the edge: homes are living shells, hung on
    /// the cliff from top to bottom, with their light shining through their walls. Nobody walks, so there are no streets and no stairs; a door is
    /// a round hole on any side of a house. What it looks like and where everything is comes from Art/world/towns/undertow_out.py
    /// (Resources/World/sea/shape.bytes and town.json), the floor it hangs over from undertow_ground.py.
    /// It is read when somebody comes near and let go of when nobody is; reading happens on another thread, and it is put up a little a frame.
    /// Parts of this class: .Draw (thousands of things drawn by the card), .Life (what moves by itself, the lamps, the look of the water), .Bell.
    /// </summary>
    [DefaultExecutionOrder(208)]
    public sealed partial class SeaTown : MonoBehaviour
    {
        const float Come = 520f, Go = 900f, Seen = 340f;
        public const string Name = "Undertow";
        static SeaTown _one; public static SeaTown One => _one;
        /// <summary>Its own measures count from here (x east, y the height in the world, z north). Known as soon as There was asked.</summary>
        public static Vector3 At { get; private set; }
        static JObject _told; static bool _looked;
        public static bool There
        {
            get
            {
                if (_told != null) return true; if (_looked || !BigLand.There) return false; _looked = true; var j = Resources.Load<TextAsset>("World/sea/town"); if (j == null) return false; var t = JObject.Parse(j.text); Resources.UnloadAsset(j); At = new Vector3((float)t["at"][0], 0, (float)t["at"][1]);
                var all = new List<Home>(); foreach (var h in t["homes"]) { var o = new Home { n = (int)h["n"], at = (string)h["at"], name = (string)h["name"], kind = (string)h["kind"], place = At + V(h["p"]), size = (float)h["s"], turn = Q(h["q"]), empty = h["empty"] != null, power = (float)h["power"], lit = h["lit"].Select(q => At + V(q)).ToArray() }; ColorUtility.TryParseHtmlString((string)h["lamp"], out o.lamp); if (h["door"] != null) { o.door = At + V(h["door"]); o.way = V(h["way"]).normalized; o.wide = (float)h["wide"]; o.into = h["into"].Select(q => At + V(q)).ToArray(); } all.Add(o); } Homes = all;
                _lo = At + new Vector3(-262, -80, -28); _hi = At + new Vector3(30, -22, 48); Market = At + V(t["market"]); Village = At + V(t["village"]); BellDown = At + V(t["bell"]["down"]); BellUp = At + V(t["bell"]["up"]); _told = t; return true;
            }
        }
        /// <summary>What its own file says of it (town.json).</summary>
        public static JObject Told => There ? _told : null;
        static Vector3 _lo, _hi;
        public static Vector3 Market { get; private set; } public static Vector3 Village { get; private set; } public static Vector3 BellDown { get; private set; } public static Vector3 BellUp { get; private set; }
        /// <summary>It stands: drawn and solid.</summary>
        public static bool Up => _one != null && _one._up;

        public sealed class Home
        {
            /// <summary>Its number along the cliff; how far down and along it is, as people there say it; the name some have.</summary>
            public int n; public string at, name, kind; public Vector3 place, door, way; public Quaternion turn; public float size, wide, power; public bool empty; public Vector3[] lit; public Color lamp;
            /// <summary>The way in, corner by corner: from open water before the door to where the living room has most room (none: a door for the small only).</summary>
            public Vector3[] into = Array.Empty<Vector3>();
            public string Called => name ?? at;
            /// <summary>The living room: a little way in from the door.</summary>
            public Vector3 Room => into.Length > 0 ? into[into.Length - 1] : lit.Length > 0 ? lit[0] : place;
        }
        public static IReadOnlyList<Home> Homes { get; private set; } = Array.Empty<Home>();
        /// <summary>Deep down, but over the sea's bottom: nothing that is there has fallen out of the world.</summary>
        public static bool OverBottom(Vector3 p) => There && BigLand.There && p.y < Town.TownPlan.Sea && p.y > BigLand.At(p.x, p.z) - 2f;
        /// <summary>Which home a place is in (null: none).</summary>
        public static Home HomeAt(Vector3 p)
        {
            if (!There || Away(p) > 6f) return null; Home best = null; float near = 1; foreach (var h in Homes) { float d = (p - h.place).magnitude / (h.size * 0.5f); if (d < near) { near = d; best = h; } } return best;
        }
        /// <summary>How far a place is from the town.</summary>
        public static float Away(Vector3 p) => There ? Vector3.Distance(p, new Vector3(Mathf.Clamp(p.x, _lo.x, _hi.x), Mathf.Clamp(p.y, _lo.y, _hi.y), Mathf.Clamp(p.z, _lo.z, _hi.z))) : float.MaxValue;
        /// <summary>Is a place in the town's water?</summary>
        public static bool Holds(Vector3 p) => There && p.y < -14f && Away(p) < 45f;

        static Vector3 V(JToken t) => new Vector3((float)t[0], (float)t[1], (float)t[2]);
        static Quaternion Q(JToken t) => new Quaternion((float)t[0], (float)t[1], (float)t[2], (float)t[3]);
        static bool Draws => !NetGame.Headless && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;

        public static void Ensure() { if (_one != null) return; var g = new GameObject("Sea town"); DontDestroyOnLoad(g); _one = g.AddComponent<SeaTown>(); }

        GameObject _town; bool _coming, _up, _ready;
        IEnumerator Start() { while (!Town.Town.Ready || !BigLand.There) yield return null; if (!There) { enabled = false; yield break; } BellStart(); _ready = true; }

        void Update() { using (Hitches.Took("Sea town")) Every(); }
        void Every()
        {
            if (!_ready) return; BellStep(); var eye = Fly.Drone.Eye; var me = Media.Radio.LocalPlayer(); float d = Away(eye); if (me != null) d = Mathf.Min(d, Away(me.transform.position)); d = Mathf.Min(d, Vector3.Distance(eye, BellNow));
            if (_town == null) { if (d < Come && !_coming) StartCoroutine(Hitches.Each("Sea town", Fetch())); } else if (d > Go && _up) Drop();
        }
        void LateUpdate() { using (Hitches.Took("Sea town")) After(); }
        void After()
        {
            if (!_ready) return; var cam = Camera.main; var eye = cam != null ? cam.transform.position : Fly.Drone.Eye; Look(eye); Glow(eye); Strokes(); if (_town == null || !_up) return; LifeStep(eye); if (Draws && cam != null) DrawStep(cam, eye);
        }

        // ------------------------------------------------------------------ reading it

        struct Corner { public Vector3 p; public uint n, c, k, g, e; }      // (e: the light of its surroundings all together, for whoever sees it from far off: Shine.cs)
        static readonly VertexAttributeDescriptor[] Row = { new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3), new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.UNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.UNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord2, VertexAttributeFormat.UNorm8, 4) };
        const MeshUpdateFlags Quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers | MeshUpdateFlags.DontResetBoneBounds;
        sealed class Form { public Corner[] corners; public int[] faces; public Mesh mesh; }
        sealed class Model
        {
            public string name; public int move, lods; public bool solid, rock; public float bend; public Bounds box; public Form[] forms;      // (forms: near, middle, far; each what is solid and what one sees through)
            public Vector3[] hard; public int[] hardFaces;
            /// <summary>From how big in the eye on it is drawn near, in the middle, and at all.</summary>
            public float near, middle, least;
            public Form Of(int lod, int part) => forms[lod * 2 + part];
        }
        sealed class Whole { public Model[] models; public Stand[] stands; public ushort[] which; public float hard, inner; }

        static Whole Read(byte[] file)
        {
            var b = Packed.Open(file); if (b.Int() != 0x31544E55) throw new System.IO.InvalidDataException("not the sea town"); var w = new Whole { hard = b.Float(), inner = b.Float() }; w.models = new Model[b.Int()];
            for (int i = 0; i < w.models.Length; i++)
            {
                var m = w.models[i] = new Model { name = b.Word(), move = b.Small(), solid = b.Small() != 0, bend = b.Float() }; Vector3 lo = b.Three(), size = b.Three(); m.box = new Bounds(lo + size / 2, size); var step = size / 65535f; m.lods = b.Int(); m.forms = new Form[m.lods * 2];
                bool Is(params string[] s) => s.Any(q => m.name.StartsWith(q)); m.rock = Is("cliff", "top", "ledge", "meadow", "deep terrace", "old village");
                (m.near, m.middle, m.least) = Is("kelp") ? (0.75f, 0.25f, 0.045f) : Is("jelly") ? (0.16f, 0.05f, 0.0055f) : Is("inside") ? (0, 0, 0.085f) : Is("fish") ? (0.07f, 0.012f, 0.012f) : Is("tuft") ? (0.07f, 0.02f, 0.02f) : Is("the Bell") ? (0, 0, 0.01f) : m.rock ? (0, 0, 0.02f) : m.solid || Is("cuttle") ? (0.17f, 0.045f, 0.0075f) : (0.17f, 0.05f, 0.013f);
                for (int f = 0; f < m.forms.Length; f++)
                {
                    int nv = b.Int(), ni = b.Int(); if (nv == 0) continue; ushort[] x = b.Steps16(nv), y = b.Steps16(nv), z = b.Steps16(nv); byte[] nx = b.Steps(nv), ny = b.Steps(nv), nz = b.Steps(nv), sway = b.Steps(nv), r = b.Steps(nv), g = b.Steps(nv), l = b.Steps(nv), a = b.Steps(nv), gr = b.Steps(nv), gg = b.Steps(nv), gb = b.Steps(nv), gm = b.Steps(nv), kind = b.Steps(nv), inner = b.Steps(nv), shade = b.Steps(nv);
                    var c = new Corner[nv]; for (int q = 0; q < nv; q++) c[q] = new Corner { p = new Vector3(lo.x + x[q] * step.x, lo.y + y[q] * step.y, lo.z + z[q] * step.z), n = nx[q] | (uint)ny[q] << 8 | (uint)nz[q] << 16 | (uint)(sway[q] >> 1) << 24, c = r[q] | (uint)g[q] << 8 | (uint)l[q] << 16 | (uint)a[q] << 24, k = kind[q] | (uint)inner[q] << 8 | (uint)shade[q] << 16, g = gr[q] | (uint)gg[q] << 8 | (uint)gb[q] << 16 | (uint)gm[q] << 24 };
                    var faces = b.Since(ni); Shine.Of(Array.ConvertAll(c, q => q.p), Array.ConvertAll(c, q => Shine.Unpack(q.g, w.hard)), faces, out var wide, out var round); for (int q = 0; q < nv; q++) { c[q].k |= Shine.Width(wide[q]) << 24; c[q].e = Shine.Pack(round[q], w.hard); }
                    m.forms[f] = new Form { corners = c, faces = faces };
                }
                if (m.solid && m.forms[Mathf.Min(1, m.lods - 1) * 2] is Form s)      // what one bumps into: a shell is felt from the inside as well
                {
                    m.hard = Array.ConvertAll(s.corners, q => q.p); int n = s.faces.Length; m.hardFaces = m.rock ? s.faces : new int[n * 2]; if (!m.rock) for (int q = 0; q < n; q += 3) { int e = n + q; m.hardFaces[q] = m.hardFaces[e] = s.faces[q]; m.hardFaces[q + 1] = m.hardFaces[e + 2] = s.faces[q + 1]; m.hardFaces[q + 2] = m.hardFaces[e + 1] = s.faces[q + 2]; }
                }
            }
            int k = b.Int(); w.which = b.Many<ushort>(k, 2); float[] p = b.Many<float>(k * 3, 4), big = b.Many<float>(k, 4), turn = b.Many<float>(k * 4, 4), light = b.Many<float>(k * 3, 4), lamp = b.Many<float>(k * 3, 4); w.stands = new Stand[k];
            for (int i = 0; i < k; i++) w.stands[i] = new Stand { at = new Vector4(p[3 * i], p[3 * i + 1], p[3 * i + 2], big[i]), turn = new Vector4(turn[4 * i], turn[4 * i + 1], turn[4 * i + 2], turn[4 * i + 3]), light = new Vector4(light[3 * i], light[3 * i + 1], light[3 * i + 2], i * 0.61803f % 1f), lamp = new Vector4(lamp[3 * i], lamp[3 * i + 1], lamp[3 * i + 2], 0) };
            return w;
        }

        // ------------------------------------------------------------------ putting it up

        IEnumerator Fetch()
        {
            _coming = true; float t0 = Time.realtimeSinceStartup; var q = Resources.LoadAsync<TextAsset>("World/sea/shape"); while (!q.isDone) yield return null; var a = q.asset as TextAsset; if (a == null) { enabled = false; yield break; } var file = a.bytes; Resources.UnloadAsset(a); yield return null;
            var read = Task.Run(() => Read(file)); while (!read.IsCompleted) yield return null; if (read.IsFaulted) { Debug.LogException(read.Exception); _coming = false; enabled = false; yield break; }
            var w = read.Result; var root = new GameObject(Name); root.transform.SetParent(transform, false); root.transform.position = At; _town = root; var solid = new Dictionary<int, Mesh>();
            if (Draws) { int since = 0; foreach (var m in w.models) foreach (var f in m.forms) { if (f == null) continue; Upload(m, f); since += f.corners.Length; f.corners = null; f.faces = null; if (since > 45000) { since = 0; yield return null; } } SetDraw(w); yield return null; }
            for (int i = 0; i < w.models.Length; i++) { var m = w.models[i]; if (m.hard == null) continue; var h = new Mesh { name = m.name + " solid", indexFormat = m.hard.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; h.SetVertices(m.hard); h.SetIndices(m.hardFaces, MeshTopology.Triangles, 0, false); h.bounds = m.box; m.hard = null; m.hardFaces = null; _meshes.Add(h); solid[i] = h; if (h.vertexCount > 4000) yield return null; }
            var ready = Solids.Ready(solid.Values); while (!ready.IsCompleted) yield return null; int n = 0;
            for (int i = 0; i < w.stands.Length; i++)
            {
                if (!solid.TryGetValue(w.which[i], out var m)) continue; var s = w.stands[i]; var g = new GameObject(w.models[w.which[i]].rock ? "rock" : "shell"); g.transform.SetParent(root.transform, false); g.transform.localPosition = s.at; g.transform.localRotation = new Quaternion(s.turn.x, s.turn.y, s.turn.z, s.turn.w); g.transform.localScale = Vector3.one * s.at.w; Solids.Now(m); g.AddComponent<MeshCollider>().sharedMesh = m; if (++n % 4 == 0) yield return null;
            }
            yield return LifeStart(w, root.transform); _up = true; _coming = false; Debug.Log($"[SeaTown] the town stands: {w.models.Length} models, {w.stands.Length} of them about, {n} solid, {Time.realtimeSinceStartup - t0:0.0} s");
        }
        readonly List<Mesh> _meshes = new List<Mesh>();
        void Upload(Model m, Form f)
        {
            int n = f.corners.Length, k = f.faces.Length; var o = new Mesh { name = m.name }; o.SetVertexBufferParams(n, Row); o.SetVertexBufferData(f.corners, 0, 0, n, 0, Quiet); if (n < 65536) { var few = Array.ConvertAll(f.faces, q => (ushort)q); o.SetIndexBufferParams(k, IndexFormat.UInt16); o.SetIndexBufferData(few, 0, 0, k, Quiet); } else { o.SetIndexBufferParams(k, IndexFormat.UInt32); o.SetIndexBufferData(f.faces, 0, 0, k, Quiet); }
            o.subMeshCount = 1; o.SetSubMesh(0, new SubMeshDescriptor(0, k) { bounds = m.box, vertexCount = n }, Quiet); o.bounds = m.box; o.UploadMeshData(true); f.mesh = o; _meshes.Add(o);
        }
        void Drop() { _up = false; LifeEnd(); FreeDraw(); Destroy(_town); _town = null; foreach (var m in _meshes) Destroy(m); _meshes.Clear(); }
        void OnDestroy() { FreeDraw(); }
    }
}
