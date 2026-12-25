using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Together.Build;
using Together.Town;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.World
{
    /// <summary>
    /// The trees, bushes and rocks of the big land (Flora says which stands where), drawn and solid. Close by, the whole
    /// shape; a little further, the same with fewer leaves; from there to the horizon a card with its picture, every one of
    /// them always there, so a wood is a wood from wherever it is seen and nothing appears out of nothing. One gives way to
    /// the next in a fine dither. Trunks and rocks are solid round everybody who is about (as the ground is: Ground.Feet).
    /// </summary>
    [DefaultExecutionOrder(9000)]
    public sealed class Forest : MonoBehaviour
    {
        public static Forest One { get; private set; }
        public static void Begin(Transform under) { if (One != null || !BigLand.There) return; var go = new GameObject("Wild trees and rocks"); go.transform.SetParent(under, false); One = go.AddComponent<Forest>(); }

        /// <summary>What a kind looks like.</summary>
        sealed class Look
        {
            public Flora.Sp sp; public string model; public Mesh full, mid; public int trisFull, trisMid; public float size, whole, card, trunk; public Vector2 stem; public Vector4 middle; public int layer = -1; public bool small; public MaterialPropertyBlock pFull, pMid;
            public readonly List<Matrix4x4> at = new List<Matrix4x4>(); public readonly List<Vector4> ball = new List<Vector4>();      // near ones: where, and the ball it fits in
            public Matrix4x4[] a = new Matrix4x4[64], b = new Matrix4x4[64], s = new Matrix4x4[64]; public int na, nb, ns;
        }
        readonly List<Look> _looks = new List<Look>(); Material _mat; Material _big, _little; bool _ready;
        /// <summary>The pictures are made and the cards of the whole land are up (the loading screen waits for it).</summary>
        public bool Baked { get; private set; }
        static bool Blind => Town.Town.Blind;

        // ------------------------------------------------------------------ getting ready

        IEnumerator Start()
        {
            var placed = Flora.Warm(); var sw = System.Diagnostics.Stopwatch.StartNew();
            for (int k = 0; k < Flora.All.Count; k++)
            {
                var sp = Flora.All[k]; string model = StreetBuilder.Prefab(sp.id) != null ? sp.id : sp.stand; var l = new Look { sp = sp, model = model, small = sp.small }; _looks.Add(l); if (string.IsNullOrEmpty(model)) continue;
                l.full = Shape(model, out l.trisFull); if (l.full == null) { l.model = null; continue; } l.trunk = Girth(sp, model, out l.stem);
                bool has = StreetBuilder.Prefab(model + "_mid") != null; l.mid = has ? Shape(model + "_mid", out l.trisMid) : l.full; if (!has) l.trisMid = l.trisFull;
                var b = l.full.bounds; l.size = Mathf.Max(b.size.y, 0.6f * Mathf.Max(b.size.x, b.size.z)); l.whole = has ? Mathf.Clamp(l.size * 2f, 9f, 34f) : 0; l.card = Mathf.Clamp(l.size * (sp.small ? 14f : 7f), 26f, 96f);
                if (l.trisMid > 3000) l.card = Mathf.Min(l.card, 46f); l.middle = new Vector4(b.center.x, b.center.y, b.center.z, Mathf.Max(0.05f, b.extents.magnitude * 1.03f));
                if (!Blind) yield return null;
            }
            if (Blind) { Baked = _ready = true; yield break; }
            _mat = Town.Town.Instanced("Shaders/FloraInstanced", "Shaders/Flora"); _mat.name = "wild trees";
            foreach (var l in _looks)
            {
                if (l.full == null) continue; float sway = l.sp.rock ? 0 : Mathf.Clamp(l.size * 0.012f, 0.02f, 0.16f);
                MaterialPropertyBlock P(Vector4 band) { var p = new MaterialPropertyBlock(); p.SetVector("_Band", band); p.SetFloat("_Sway", sway); return p; }
                l.pFull = P(new Vector4(-2, -1, l.whole - 2, l.whole + 2)); l.pMid = P(new Vector4(l.whole <= 0 ? -2 : l.whole - 2, l.whole <= 0 ? -1 : l.whole + 2, l.card - 1.5f, l.card));
            }
            _ready = true;
            // ---- pictures, one kind a frame
            yield return Pictures(false, 192, m => _big = m); yield return Pictures(true, 96, m => _little = m);
            while (placed != null && !placed.IsCompleted) yield return null;
            if (placed == null || placed.IsFaulted) { Debug.LogError("[Forest] " + placed?.Exception?.GetBaseException()); Baked = true; yield break; }
            yield return Cards(); Baked = true;
            Debug.Log($"[Forest] {_looks.Count(l => l.full != null)} of {_looks.Count} kinds have a shape ({_looks.Count(l => l.full != null && l.model == l.sp.id)} their own), {_tiles.Count} squares of far cards, {_cards} cards; ready after {sw.ElapsedMilliseconds} ms");
        }

        // (made solid, not of single leaves: these are shaded and stand still like wood and stone)
        static readonly string[] SolidParts = { "cactus", "cap", "fungus", "moss", "rush", "berry", "fruit" }, SolidThings = { "wild_mushrooms", "wild_log", "wild_stump", "wild_driftwood", "wild_termites", "wild_pricklypear", "wild_saguaro", "wild_rock", "wild_tor", "wild_standing", "wild_hoodoo", "wild_basalt", "wild_lava", "wild_ice" };
        /// <summary>Is this material of this model leaves or petals (single strips that flutter), not wood, stone or flesh?</summary>
        static bool Leaf(string mat, string id)
        {
            if (!mat.StartsWith("plant_") && !mat.StartsWith("lamp_wild_ember") && !mat.Contains("leaf") && !mat.Contains("petal")) return false;
            foreach (var s in SolidThings) if (id.StartsWith(s)) return false; foreach (var s in SolidParts) if (mat.Contains(s)) return false; return true;
        }

        /// <summary>How thick a tree's trunk is where you would walk into it, and where it stands there, from its own shape.</summary>
        static float Girth(Flora.Sp sp, string model, out Vector2 at)
        {
            at = Vector2.zero; if (sp.rock || sp.trunk <= 0 || model != sp.id) return sp.trunk; var p = Read(model); var l = new List<Vector2>(); for (int i = 0; i < p.v.Length; i++) if (p.uv[i].x < 0.5f && p.v[i].y > 0.4f && p.v[i].y < 1.9f) l.Add(new Vector2(p.v[i].x, p.v[i].z));
            if (l.Count < 6) return sp.trunk; foreach (var q in l) at += q; at /= l.Count; var m = at; var far = l.Select(q => (q - m).magnitude).OrderBy(q => q).ToList(); return Mathf.Clamp(far[(int)(far.Count * 0.7f)], 0.09f, 3.2f);
        }

        /// <summary>A model as one mesh painted by its corners: uv.x 1 on leaves and petals, uv.y how far up it a corner is.</summary>
        static Mesh Shape(string id, out int tris) => Shape(id, null, out tris);
        /// <summary>Of a thing that can be picked: only what goes when it is (its "ripe" parts), or only what stays. Null: nothing.</summary>
        public static Mesh Shape(string id, bool ripe) => Shape(id, ripe, out _);
        static Mesh Shape(string id, bool? ripe, out int tris)
        {
            tris = 0; var p = Read(id, ripe); if (p == null) return null; tris = p.t.Length / 3;
            var m = new Mesh { name = id }; if (p.v.Length > 65000) m.indexFormat = IndexFormat.UInt32; m.SetVertices(p.v); m.SetNormals(p.n); m.SetUVs(0, p.uv); m.SetColors(p.c); m.SetTriangles(p.t, 0, true); return m;
        }
        public sealed class Part { public Vector3[] v, n; public Vector2[] uv; public Color32[] c; public int[] t; public float tall; }
        static readonly Dictionary<string, Part> Parts = new Dictionary<string, Part>();
        /// <summary>A model read into plain arrays (on the game's own thread), its leaves told from its bark by what they are painted with.</summary>
        public static Part Read(string id) => Read(id, null);
        static Part Read(string id, bool? ripe)
        {
            string kept = ripe == null ? id : ripe.Value ? id + "|ripe" : id + "|stays"; if (Parts.TryGetValue(kept, out var got)) return got; var prefab = StreetBuilder.Prefab(id); if (prefab == null) return Parts[kept] = null;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var c = new List<Color32>(); var uv = new List<Vector2>(); var t = new List<int>();
            bool wild = id.StartsWith("wild_") || id.StartsWith("grow_");      // (these keep other things than color in the green and the blue)
            foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>())
            {
                var r = mf.GetComponent<MeshRenderer>(); var m = mf.sharedMesh; if (r == null || m == null || mf.name.Contains("__at_")) continue;
                var mx = prefab.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix; var mv = m.vertices; var mn = m.normals; var mc = m.colors32; bool mirror = mx.determinant < 0;
                for (int sub = 0; sub < m.subMeshCount && sub < r.sharedMaterials.Length; sub++)
                {
                    var mat = r.sharedMaterials[sub]; if (mat == null || ripe != null && mat.name.Contains("ripe") != ripe.Value) continue; var col = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : Color.white; var at = new Dictionary<int, int>(); var tr = m.GetTriangles(sub);
                    bool leaf = Leaf(mat.name, id), lamp = mat.name.StartsWith("lamp") || mat.name.Contains("glow");
                    for (int q = 0; q < tr.Length; q++)
                    {
                        int i = tr[mirror ? (q % 3 == 1 ? q + 1 : q % 3 == 2 ? q - 1 : q) : q];
                        if (!at.TryGetValue(i, out int k))
                        {
                            at[i] = k = v.Count; v.Add(mx.MultiplyPoint3x4(mv[i])); n.Add(mn.Length > i ? mx.MultiplyVector(mn[i]).normalized : Vector3.up); uv.Add(new Vector2(leaf ? 1 : 0, 0));
                            Color32 pc = mc.Length > i ? mc[i] : new Color32(255, 255, 255, 255); Color tint = pc.r == pc.g && pc.g == pc.b || wild ? Color.Lerp(new Color(0.60f, 0.50f, 0.72f), Color.white, pc.r / 255f) : (Color)pc; Color32 o = col * tint; o.a = lamp ? (byte)255 : (byte)0; c.Add(o);
                        }
                        t.Add(k);
                    }
                }
            }
            float tall = 0.01f; foreach (var q in v) tall = Mathf.Max(tall, q.y); for (int i = 0; i < uv.Count; i++) uv[i] = new Vector2(uv[i].x, Mathf.Clamp01(v[i].y / tall));
            return Parts[kept] = v.Count == 0 ? null : new Part { v = v.ToArray(), n = n.ToArray(), uv = uv.ToArray(), c = c.ToArray(), t = t.ToArray(), tall = tall };
        }

        // ------------------------------------------------------------------ from far off

        /// <summary>The pictures of every kind of one size, packed (a quarter of the room) into one stack.</summary>
        IEnumerator Pictures(bool small, int px, Action<Material> done)
        {
            var kinds = _looks.Where(l => l.full != null && l.small == small).ToList(); var shader = Resources.Load<Shader>("Shaders/FloraCard"); if (kinds.Count == 0 || shader == null) yield break;
            int w = px * Impostor.Cols, h = px * Impostor.Rows; Texture2DArray albedo = null, normal = null; bool packed = SystemInfo.SupportsTextureFormat(TextureFormat.DXT5) && w % 4 == 0 && h % 4 == 0;
            Texture2D Take(RenderTexture from, bool linear)
            {
                var was = RenderTexture.active; RenderTexture.active = from; var tx = new Texture2D(w, h, TextureFormat.RGBA32, true, linear); tx.ReadPixels(new Rect(0, 0, w, h), 0, 0, false); RenderTexture.active = was; tx.Apply(true); if (packed) tx.Compress(false); tx.Apply(false); return tx;
            }
            for (int k = 0; k < kinds.Count; k++)
            {
                var im = Impostor.Make(kinds[k].mid != null && kinds[k].trisFull > 12000 ? kinds[k].mid : kinds[k].full, px); if (im == null) continue; var a = Take(im.colour, false); var n = Take(im.facing, true);
                if (albedo == null)
                {
                    albedo = new Texture2DArray(w, h, kinds.Count, a.format, true, false) { filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, name = "wild things from far off: color" };
                    normal = new Texture2DArray(w, h, kinds.Count, n.format, true, true) { filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, name = "wild things from far off: facing" };
                }
                Graphics.CopyTexture(a, 0, albedo, k); Graphics.CopyTexture(n, 0, normal, k); kinds[k].layer = k; im.colour.Release(); im.facing.Release(); Destroy(im.colour); Destroy(im.facing); Destroy(a); Destroy(n);
                yield return null;
            }
            var m = new Material(shader) { name = small ? "small wild things from far off" : "trees from far off" }; m.SetTexture("_Albedos", albedo); m.SetTexture("_Normals", normal); m.SetFloat("_Px", px); m.SetFloat("_MaxLod", Mathf.Max(0, Mathf.Log(px, 2) - 3));
            // (one table of all the kinds, trees and small ones, the same for both materials: see the shader)
            var cards = new Vector4[64]; var what = new Vector4[64]; for (int k = 0; k < 64; k++) what[k] = new Vector4(-1, 0, 1, 1);
            foreach (var l in _looks) if (l.layer >= 0) { cards[l.sp.index] = l.middle; what[l.sp.index] = new Vector4(l.layer, l.card, l.sp.lo, l.sp.hi); }
            Shader.SetGlobalVectorArray("_TgFloraCards", cards); Shader.SetGlobalVectorArray("_TgFloraKinds", what); done(m);
        }

        struct CardV { public Vector3 p; public Color32 c; }
        static readonly VertexAttributeDescriptor[] CardLayout = { new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3), new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4) };
        sealed class Tile { public MeshRenderer r; public Vector2 mid; public float half; public bool small; public int n; }
        readonly List<Tile> _tiles = new List<Tile>(); int _cards;
        const float SmallFar = 1100f;

        /// <summary>The cards of the whole land: trees in squares of 512 m, always there; bushes and rocks in squares of 256 m, there to a kilometre.</summary>
        IEnumerator Cards()
        {
            foreach (bool small in new[] { false, true })
            {
                var mat = small ? _little : _big; if (mat == null) continue; int per = small ? 4 : 8, tiles = Flora.Cells / per; var has = _looks.Select(l => l.layer >= 0 && l.small == small).ToArray();
                var jobs = new Queue<(int a, int b, Task<(CardV[] v, Bounds box)> t)>();
                for (int b = 0; b < tiles; b++) for (int a = 0; a < tiles; a++)
                {
                    int ta = a, tb = b; bool any = false; for (int j = 0; j < per && !any; j++) for (int i = 0; i < per && !any; i++) any = Flora.In(ta * per + i, tb * per + j).Length > 0; if (!any) continue;
                    jobs.Enqueue((a, b, Task.Run(() => Sheet(ta * per, tb * per, per, has))));
                }
                float began = Time.realtimeSinceStartup;
                while (jobs.Count > 0)
                {
                    var (a, b, t) = jobs.Dequeue(); while (!t.IsCompleted) yield return null; if (t.IsFaulted) { Debug.LogError("[Forest] " + t.Exception.GetBaseException()); continue; }
                    var (v, box) = t.Result; if (v.Length == 0) continue; int n = v.Length / 4; var m = new Mesh { name = "far cards" }; m.SetVertexBufferParams(v.Length, CardLayout); m.SetVertexBufferData(v, 0, 0, v.Length, 0, MeshUpdateFlags.DontRecalculateBounds);
                    bool wide = v.Length > 65000; if (wide) { var ix = new uint[n * 6]; for (uint q = 0; q < n; q++) { ix[q * 6] = q * 4; ix[q * 6 + 1] = q * 4 + 1; ix[q * 6 + 2] = q * 4 + 2; ix[q * 6 + 3] = q * 4; ix[q * 6 + 4] = q * 4 + 2; ix[q * 6 + 5] = q * 4 + 3; } m.SetIndexBufferParams(ix.Length, IndexFormat.UInt32); m.SetIndexBufferData(ix, 0, 0, ix.Length); }
                    else { var ix = new ushort[n * 6]; for (int q = 0; q < n; q++) { ix[q * 6] = (ushort)(q * 4); ix[q * 6 + 1] = (ushort)(q * 4 + 1); ix[q * 6 + 2] = (ushort)(q * 4 + 2); ix[q * 6 + 3] = (ushort)(q * 4); ix[q * 6 + 4] = (ushort)(q * 4 + 2); ix[q * 6 + 5] = (ushort)(q * 4 + 3); } m.SetIndexBufferParams(ix.Length, IndexFormat.UInt16); m.SetIndexBufferData(ix, 0, 0, ix.Length); }
                    m.subMeshCount = 1; m.SetSubMesh(0, new SubMeshDescriptor(0, n * 6), MeshUpdateFlags.DontRecalculateBounds); m.bounds = box; m.UploadMeshData(true);
                    var go = new GameObject(small ? "far rocks and bushes" : "far trees"); go.transform.SetParent(transform, false); go.AddComponent<MeshFilter>().sharedMesh = m; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; r.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
                    float half = per * Flora.Cell / 2; _tiles.Add(new Tile { r = r, small = small, half = half, n = n, mid = new Vector2(BigLand.X0 + a * per * Flora.Cell + half, BigLand.Z0 + b * per * Flora.Cell + half) }); _cards += n;
                    if (Time.realtimeSinceStartup - began > 0.004f) { yield return null; began = Time.realtimeSinceStartup; }
                }
            }
        }
        static (CardV[], Bounds) Sheet(int i0, int j0, int per, bool[] has)
        {
            var v = new List<CardV>(); Vector3 lo = Vector3.one * 1e9f, hi = -lo;
            for (int j = 0; j < per; j++) for (int i = 0; i < per; i++) foreach (var it in Flora.In(i0 + i, j0 + j))
            {
                if (!has[it.kind]) continue; lo = Vector3.Min(lo, it.at); hi = Vector3.Max(hi, it.at); for (int q = 0; q < 4; q++) v.Add(new CardV { p = it.at, c = new Color32(it.kind, it.turn, it.size, (byte)(q * 85)) });
            }
            var b = new Bounds(); b.SetMinMax(lo - new Vector3(18, 6, 18), hi + new Vector3(18, 44, 18)); return (v.ToArray(), b);
        }

        // ------------------------------------------------------------------ close by

        Vector3 _from = Vector3.one * 1e7f; float _next; readonly Plane[] _view = new Plane[6]; static readonly int EyeId = Shader.PropertyToID("_TgFloraEye");
        const float Slack = 3f;
        public static bool NoShapes, NoCards;      // (for the tests)

        /// <summary>The place, turn and size of one, as it stands (rocks and logs lie along the ground).</summary>
        static Matrix4x4 Stands(in Flora.Item it, Flora.Sp sp)
        {
            var q = Quaternion.Euler(0, it.Yaw, 0);
            if (sp.lean) { float e = 1.2f, dx = BigLand.At(it.at.x + e, it.at.z) - BigLand.At(it.at.x - e, it.at.z), dz = BigLand.At(it.at.x, it.at.z + e) - BigLand.At(it.at.x, it.at.z - e); q = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, new Vector3(-dx, 2 * e, -dz)), 0.8f) * q; }
            return Matrix4x4.TRS(it.at, q, Vector3.one * it.Size(sp));
        }

        bool _rests;
        void LateUpdate()
        {
            if (!_ready) return; Solid(); if (Blind || !Flora.Ready) return;
            // (down in the underground nothing of it is seen: it rests)
            if (Down.Shut) { if (!_rests) { _rests = true; foreach (var t in _tiles) t.r.enabled = false; } return; } if (_rests) { _rests = false; _next = 0; foreach (var t in _tiles) t.r.enabled = true; }
            var cam = Camera.main; if (cam == null) return; Vector3 eye = Together.Fly.Drone.Eye; Shader.SetGlobalVector(EyeId, eye);
            if ((eye - _from).sqrMagnitude > Slack * Slack * 0.6f || Time.unscaledTime > _next)
            {
                _from = eye; _next = Time.unscaledTime + 1.2f; foreach (var l in _looks) { l.at.Clear(); l.ball.Clear(); } float reach = 100f;
                int i0 = Flora.CellX(eye.x - reach), i1 = Flora.CellX(eye.x + reach), j0 = Flora.CellZ(eye.z - reach), j1 = Flora.CellZ(eye.z + reach);
                for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++) foreach (var it in Flora.In(i, j))
                {
                    var l = _looks[it.kind]; if (l.full == null) continue; float d = l.card + Slack + 0.5f; if ((it.at - eye).sqrMagnitude > d * d) continue;
                    float s = it.Size(l.sp); l.at.Add(Stands(it, l.sp)); l.ball.Add(new Vector4(it.at.x, it.at.y + l.middle.y * s, it.at.z, l.middle.w * s));
                }
                foreach (var t in _tiles) { if (!t.small) continue; float dx = Mathf.Max(0, Mathf.Abs(eye.x - t.mid.x) - t.half), dz = Mathf.Max(0, Mathf.Abs(eye.z - t.mid.y) - t.half); bool on = dx * dx + dz * dz < SmallFar * SmallFar; if (t.r.enabled != on) t.r.enabled = on; }
            }
            foreach (var t in _tiles) if (NoCards && t.r.enabled) t.r.enabled = false;
            if (NoShapes) return;
            GeometryUtility.CalculateFrustumPlanes(cam, _view); near = far = shades = 0; tris = 0;
            var box = new Bounds(eye, Vector3.one * 300f); var rp = new RenderParams(_mat) { worldBounds = box, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true }; var rs = rp; rs.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            foreach (var l in _looks)
            {
                int n = l.at.Count; if (n == 0) continue; if (l.a.Length < n) { int z = Mathf.NextPowerOfTwo(n); l.a = new Matrix4x4[z]; l.b = new Matrix4x4[z]; l.s = new Matrix4x4[z]; } l.na = l.nb = l.ns = 0;
                for (int k = 0; k < n; k++)
                {
                    var b = l.ball[k]; var m = l.at[k]; float dx = m.m03 - eye.x, dy = m.m13 - eye.y, dz = m.m23 - eye.z, d = Mathf.Sqrt(dx * dx + dy * dy + dz * dz); if (d < 62f) l.s[l.ns++] = m;
                    bool seen = true; for (int p = 0; p < 6 && seen; p++) { var q = _view[p]; seen = q.normal.x * b.x + q.normal.y * b.y + q.normal.z * b.z + q.distance > -b.w; } if (!seen) continue;
                    if (d < l.whole + 2f) l.a[l.na++] = m; if (d > l.whole - 2f && d < l.card) l.b[l.nb++] = m;
                }
                rp.matProps = l.pFull; for (int k = 0; k < l.na; k += 500) Graphics.RenderMeshInstanced(rp, l.full, 0, l.a, Mathf.Min(500, l.na - k), k);
                rp.matProps = l.pMid; for (int k = 0; k < l.nb; k += 500) Graphics.RenderMeshInstanced(rp, l.mid, 0, l.b, Mathf.Min(500, l.nb - k), k);
                rs.matProps = l.pMid; if (l.size > 0.7f) for (int k = 0; k < l.ns; k += 500) Graphics.RenderMeshInstanced(rs, l.mid, 0, l.s, Mathf.Min(500, l.ns - k), k); else l.ns = 0;
                near += l.na; far += l.nb; shades += l.ns; tris += (long)l.na * l.trisFull + (long)l.nb * l.trisMid;
            }
        }
        int near, far, shades; long tris;
        /// <summary>For the tests: what is drawn close by, and how many cards there are.</summary>
        public string Shown() => $"{near} whole, {far} simpler, {shades} shadows, {tris / 1000}k triangles; {_cards} cards in {_tiles.Count} squares; {_solid.Count} solid";

        // ------------------------------------------------------------------ to walk into and climb on

        sealed class Body { public GameObject go; public float needed; }
        readonly Dictionary<(int, int), Body> _solid = new Dictionary<(int, int), Body>(); float _solidNext; readonly List<(int, int)> _gone = new List<(int, int)>(); readonly List<Vector3> _feet = new List<Vector3>();
        void Solid()
        {
            if (!Flora.Ready || Time.unscaledTime < _solidNext) return; _solidNext = Time.unscaledTime + 0.2f; float now = Time.unscaledTime;
            _feet.Clear(); Ground.Feet(_feet); const float reach = 20f; int made = 0;
            foreach (var f in _feet)
            {
                int i0 = Flora.CellX(f.x - reach), i1 = Flora.CellX(f.x + reach), j0 = Flora.CellZ(f.z - reach), j1 = Flora.CellZ(f.z + reach);
                for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++)
                {
                    var c = Flora.In(i, j); for (int k = 0; k < c.Length; k++)
                    {
                        float dx = c[k].at.x - f.x, dz = c[k].at.z - f.z; if (dx * dx + dz * dz > reach * reach) continue; var key = (j * Flora.Cells + i, k);
                        if (_solid.TryGetValue(key, out var b)) { b.needed = now; continue; } var l = _looks[c[k].kind]; if (l.sp.trunk <= 0 && !l.sp.rock || l.full == null) continue;
                        if (made++ > 40) continue; _solid[key] = new Body { go = Make(c[k], l), needed = now };
                    }
                }
            }
            _gone.Clear(); foreach (var kv in _solid) if (now - kv.Value.needed > 6f) _gone.Add(kv.Key); foreach (var k in _gone) { Destroy(_solid[k].go); _solid.Remove(k); }
        }
        GameObject Make(in Flora.Item it, Look l)
        {
            var go = new GameObject(l.sp.rock ? "Wild rock" : "Wild tree"); var m = Stands(it, l.sp); go.transform.SetParent(transform, false); go.transform.SetPositionAndRotation(it.at, m.rotation); float s = it.Size(l.sp); go.transform.localScale = Vector3.one * s;
            if (l.sp.rock) { var c = go.AddComponent<MeshCollider>(); c.sharedMesh = l.mid; } else { var c = go.AddComponent<CapsuleCollider>(); c.radius = l.trunk; c.height = Mathf.Min(l.sp.giant ? 14f : 7f, l.size * 0.7f); c.center = new Vector3(l.stem.x, c.height / 2 - 0.4f, l.stem.y); }
            return go;
        }
        void OnDestroy() { if (One == this) One = null; }
    }
}
