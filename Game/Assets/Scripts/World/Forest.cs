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
    /// the next in a fine dither. The trees' shapes are the grown ones (TreeShapes). Trunks and rocks are solid round everybody who is about (as the ground is: Ground.Feet).
    /// </summary>
    [DefaultExecutionOrder(9000)]
    public sealed class Forest : MonoBehaviour
    {
        public static Forest One { get; private set; }
        public static void Begin(Transform under) { if (One != null || !BigLand.There) return; var go = new GameObject("Wild trees and rocks"); go.transform.SetParent(under, false); One = go.AddComponent<Forest>(); }

        /// <summary>What a kind looks like.</summary>
        sealed class Look
        {
            public Flora.Sp sp; public string model, grownAs; public Mesh full, mid; public int trisFull, trisMid; public float sway, size, whole, card, trunk; public Vector2 stem; public Vector4 middle; public int layer = -1; public bool small, grown; public MaterialPropertyBlock pFull, pMid;
            public readonly List<Matrix4x4> at = new List<Matrix4x4>(); public readonly List<Vector4> ball = new List<Vector4>();      // near ones: where, and the ball it fits in
            public Matrix4x4[] a = new Matrix4x4[64], b = new Matrix4x4[64], s = new Matrix4x4[64]; public int na, nb, ns;
        }
        readonly List<Look> _looks = new List<Look>(); Material _mat; Material _big, _little; bool _ready;
        /// <summary>The pictures are made and the cards of the whole land are up (the loading screen waits for it).</summary>
        public bool Baked { get; private set; }
        static bool Blind => Town.Town.Blind;

        // ------------------------------------------------------------------ getting ready

        IEnumerator Start() => Hitches.Each("forest, getting ready", MakeReady());
        IEnumerator MakeReady()
        {
            var placed = Flora.Warm(); var sw = System.Diagnostics.Stopwatch.StartNew(); var coming = new Dictionary<string, TreeShapes.Coming>();
            // (the trees' files are unpacked on other threads, a few ahead of the one in hand)
            void Ahead(int k) { for (int j = k; j < Flora.All.Count && j < k + 6; j++) { var a = Flora.All[j]; string id = a.shape ?? a.id; if (!Blind && !coming.ContainsKey(id) && TreeShapes.Has(id) && StreetBuilder.Prefab(a.shape != null ? a.stand : id) != null) coming[id] = TreeShapes.Ask(id); } }
            for (int k = 0; k < Flora.All.Count; k++)
            {
                var sp = Flora.All[k]; string model = sp.shape == null && StreetBuilder.Prefab(sp.id) != null ? sp.id : sp.stand; var l = new Look { sp = sp, model = model, grownAs = sp.shape ?? model, small = sp.small }; _looks.Add(l); if (string.IsNullOrEmpty(model)) continue;
                Ahead(k); TreeShapes.Tree tree = null; if (coming.TryGetValue(l.grownAs, out var c) && c != null) { while (!c.Done) yield return null; tree = TreeShapes.Finish(c); c.job = null; }
                Bounds b; bool has = StreetBuilder.Prefab(model + "_mid") != null;
                // (how big it is and how thick its trunk stays what the model says: where one can walk, and from where on it is drawn how, are as they were)
                if (tree != null) { l.grown = true; l.full = tree.full; l.mid = tree.mid; l.trisFull = tree.trisFull; l.trisMid = tree.trisMid; l.trunk = Girth(sp, model, out l.stem); b = Box(Read(model)); Parts.Remove(model); has = true; }
                else { l.full = Shape(model, out l.trisFull); if (l.full == null) { l.model = null; continue; } l.trunk = Girth(sp, model, out l.stem); l.mid = has ? Shape(model + "_mid", out l.trisMid) : l.full; if (!has) l.trisMid = l.trisFull; b = l.full.bounds; }
                l.size = Mathf.Max(b.size.y, 0.6f * Mathf.Max(b.size.x, b.size.z)); l.whole = has ? Mathf.Clamp(l.size * 2f, 9f, 34f) : 0; l.card = Mathf.Clamp(l.size * (sp.small ? 14f : 7f), 26f, 96f);
                if (l.trisMid > 3000) l.card = Mathf.Min(l.card, 46f); l.middle = new Vector4(b.center.x, b.center.y, b.center.z, Mathf.Max(0.05f, b.extents.magnitude * 1.03f)); if (tree != null) l.middle = tree.ball;
                if (!Blind) yield return null;
            }
            if (Blind) { Baked = _ready = true; yield break; }
            _mat = Town.Town.Instanced("Shaders/FloraInstanced", "Shaders/Flora"); _mat.name = "wild trees";
            foreach (var l in _looks)
            {
                if (l.full == null) continue; float sway = l.sway = Sways(l.sp, l.size);
                MaterialPropertyBlock P(Vector4 band) { var p = new MaterialPropertyBlock(); p.SetVector("_Band", band); p.SetFloat("_Sway", sway); if (l.grown) TreeShapes.Dress(l.grownAs, p); return p; }
                l.pFull = P(new Vector4(-2, -1, l.whole - Over, l.whole + Over)); l.pMid = P(new Vector4(l.whole <= 0 ? -2 : l.whole - Over, l.whole <= 0 ? -1 : l.whole + Over, l.card - 1.5f, l.card));
            }
            _ready = true;
            // ---- pictures, one kind a frame
            yield return Hitches.Each("forest, pictures of trees", Trees(m => _big = m)); yield return Hitches.Each("forest, pictures of bushes", Pictures(true, 96, m => _little = m));
            while (placed != null && !placed.IsCompleted) yield return null;
            if (placed == null || placed.IsFaulted) { Debug.LogError("[Forest] " + placed?.Exception?.GetBaseException()); Baked = true; yield break; }
            yield return Hitches.Each("forest, far cards", Cards());
            // (the city's gardens are up, and what players built among them has its room, before anybody looks)
            float asked = Time.realtimeSinceStartup; while (!Vistas.CityUp && Time.realtimeSinceStartup - asked < 60f) yield return null; _carded = true; while (_anew.Count > 0 || _sheet != null) { Anew(); yield return null; } Baked = true;
            Debug.Log($"[Forest] {_looks.Count(l => l.full != null)} of {_looks.Count} kinds have a shape ({_looks.Count(l => l.full != null && l.model == l.sp.id)} their own), {_tiles.Count} squares of far cards, {_cards} cards; ready after {sw.ElapsedMilliseconds} ms");
        }

        /// <summary>Half the way over which the whole shape goes into the simpler one (meters).</summary>
        const float Over = 3f;
        static Bounds Box(Part p) { var b = new Bounds(p.v[0], Vector3.zero); foreach (var q in p.v) b.Encapsulate(q); return b; }

        /// <summary>How far a kind's top goes in a gust (meters): broad trees and palms most, firs and thorns little, cactus and stone not at all.</summary>
        static float Sways(Flora.Sp sp, float size)
        {
            if (sp.rock || sp.id.Contains("saguaro") || sp.id.Contains("pricklypear")) return 0;
            bool stiff = sp.id.Contains("spruce") || sp.id.Contains("larch") || sp.id.Contains("juniper") || sp.id.Contains("charred") || sp.id.Contains("baobab"), palm = sp.id.Contains("palm") || sp.id.Contains("fern") || sp.id.Contains("banana") || sp.id.Contains("willow") || sp.id.Contains("birch");
            return stiff ? Mathf.Clamp(size * 0.016f, 0.02f, 0.28f) : palm ? Mathf.Clamp(size * 0.045f, 0.04f, 0.60f) : Mathf.Clamp(size * 0.034f, 0.03f, 0.55f);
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
                    bool own = mat.HasProperty("_VertexPaint") && mat.GetFloat("_VertexPaint") > 0.5f, leaf = Leaf(mat.name, id), lamp = mat.name.StartsWith("lamp") || mat.name.Contains("glow");
                    for (int q = 0; q < tr.Length; q++)
                    {
                        int i = tr[mirror ? (q % 3 == 1 ? q + 1 : q % 3 == 2 ? q - 1 : q) : q];
                        if (!at.TryGetValue(i, out int k))
                        {
                            at[i] = k = v.Count; v.Add(mx.MultiplyPoint3x4(mv[i])); n.Add(mn.Length > i ? mx.MultiplyVector(mn[i]).normalized : Vector3.up); uv.Add(new Vector2(leaf ? 1 : mat.name.StartsWith("stone_wild") ? 0.2f : 0, 0));
                            Color32 pc = mc.Length > i ? mc[i] : new Color32(255, 255, 255, 255); Color tint = pc.r == pc.g && pc.g == pc.b || wild ? Color.Lerp(new Color(0.60f, 0.50f, 0.72f), Color.white, pc.r / 255f) : (Color)pc; Color32 o = own ? ((Color)pc).gamma : col * tint; o.a = lamp ? (byte)255 : (byte)0; c.Add(o);
                        }
                        t.Add(k);
                    }
                }
            }
            float tall = 0.01f; foreach (var q in v) tall = Mathf.Max(tall, q.y); for (int i = 0; i < uv.Count; i++) uv[i] = new Vector2(uv[i].x, Mathf.Clamp01(v[i].y / tall));
            if (tall > 1.5f) Crown(id, v, n, uv, c, tall);
            return Parts[kept] = v.Count == 0 ? null : new Part { v = v.ToArray(), n = n.ToArray(), uv = uv.ToArray(), c = c.ToArray(), t = t.ToArray(), tall = tall };
        }

        // ------------------------------------------------------------------ a crown as a painter sees it

        /// <summary>How much of the way a leaf faces is its bough's, and how much its own; how deep the shade inside a crown is, and its color.</summary>
        const float Rounded = 0.86f, Shade = 0.42f; static readonly Color Inside = new Color(0.62f, 0.74f, 0.92f);
        static readonly Dictionary<string, Vector4[]> Boughs = new Dictionary<string, Vector4[]>();
        /// <summary>Single leaves each facing its own way are all glitter and no shape. Here a crown is a few big round masses: every leaf faces out from the
        /// middle of its own, so each mass has a light side and a shaded side and stands clear of the next; and it is deeper and cooler in color toward
        /// the inside and underneath. The simpler shape and the far-off pictures take the same masses, so nothing changes as one comes nearer.</summary>
        static void Crown(string id, List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<Color32> c, float tall)
        {
            var on = new List<int>(); for (int i = 0; i < v.Count; i++) if (uv[i].x > 0.5f) on.Add(i); if (on.Count < 60) return; string sort = id.EndsWith("_mid") ? id.Substring(0, id.Length - 4) : id; int bar = sort.IndexOf('|'); if (bar > 0) sort = sort.Substring(0, bar);
            bool cone = sort.Contains("spruce") || sort.Contains("larch") || sort.Contains("cypress") || sort.Contains("poplar") || sort.Contains("juniper"), one = sort.Contains("palm") || sort.Contains("fern") || sort.Contains("banana");
            if (!Boughs.TryGetValue(sort, out var ball))
            {
                // the masses: some middles spread over the crown, each drawn to the leaves nearest it (the same ones every time)
                Vector3 lo = Vector3.one * 1e9f, hi = -lo, mid = Vector3.zero; foreach (int i in on) { lo = Vector3.Min(lo, v[i]); hi = Vector3.Max(hi, v[i]); mid += v[i]; } mid /= on.Count; var size = hi - lo;
                int many = cone || one ? 1 : Mathf.Clamp(Mathf.RoundToInt(3 + size.magnitude * 0.45f), 4, 10); var at = new Vector3[many]; int step = Mathf.Max(1, on.Count / 900);
                if (many == 1) at[0] = one ? new Vector3(mid.x, Mathf.Lerp(lo.y, mid.y, 0.6f), mid.z) : mid;
                else
                {
                    at[0] = v[on[0]]; for (int k = 1; k < many; k++) { float far = -1; for (int a = 0; a < on.Count; a += step) { var p = v[on[a]]; float d = 1e9f; for (int b = 0; b < k; b++) d = Mathf.Min(d, (p - at[b]).sqrMagnitude); if (d > far) { far = d; at[k] = p; } } }
                    var sum = new Vector3[many]; var got = new int[many]; for (int turn = 0; turn < 7; turn++) { Array.Clear(sum, 0, many); Array.Clear(got, 0, many); for (int a = 0; a < on.Count; a += step) { var p = v[on[a]]; int best = 0; float d = 1e9f; for (int b = 0; b < many; b++) { float e = (p - at[b]).sqrMagnitude; if (e < d) { d = e; best = b; } } sum[best] += p; got[best]++; } for (int b = 0; b < many; b++) if (got[b] > 0) at[b] = sum[b] / got[b]; }
                }
                ball = new Vector4[many + 1]; var wide = new float[many]; var count = new int[many]; for (int a = 0; a < on.Count; a += step) { var p = v[on[a]]; int best = 0; float d = 1e9f; for (int b = 0; b < many; b++) { float e = (p - at[b]).sqrMagnitude; if (e < d) { d = e; best = b; } } wide[best] += Mathf.Sqrt(d); count[best]++; }
                for (int b = 0; b < many; b++) ball[b] = new Vector4(at[b].x, at[b].y, at[b].z, Mathf.Max(0.15f, 1.35f * wide[b] / Mathf.Max(1, count[b]))); ball[many] = new Vector4(mid.x, mid.y, mid.z, Mathf.Max(0.3f, size.y)); Boughs[sort] = ball;
            }
            int m = ball.Length - 1; Vector4 all = ball[m]; float under = all.y - all.w * 0.5f;
            foreach (int i in on)
            {
                var p = v[i]; Vector3 round; float deep;
                if (cone) { var o = new Vector3(p.x - all.x, 0, p.z - all.z); float wide = Mathf.Max(0.2f, all.w * 0.24f * (1.15f - Mathf.Clamp01((p.y - under) / all.w))); round = o.normalized + Vector3.up * 0.55f; deep = 1 - Mathf.Clamp01(o.magnitude / wide); }
                else
                {
                    // (between two masses it faces between the two ways: the soft edge of a brush, not a cut)
                    Vector3 dir = Vector3.zero; float sum = 0, near = 0; for (int b = 0; b < m; b++) { var o = p - (Vector3)ball[b]; float r = o.magnitude / ball[b].w, w = Mathf.Exp(-r * r * 2.6f) + 1e-5f; dir += o / Mathf.Max(0.05f, ball[b].w) * w; near += r * w; sum += w; }
                    dir /= sum; near /= sum; round = dir.normalized * 0.80f + (p - (Vector3)all).normalized * 0.35f + Vector3.up * 0.22f; deep = 1 - Mathf.Clamp01((near - 0.25f) / 0.75f);
                }
                n[i] = Vector3.Lerp(n[i], round.normalized, Rounded).normalized;
                float low = 1 - Mathf.Clamp01((p.y - under) / (all.w * 0.55f)), dark = Mathf.Clamp01(0.70f * deep * deep * (3 - 2 * deep) + 0.45f * low * low) * Shade; Color col = c[i]; float a1 = col.a; col *= Color.Lerp(Color.white, Inside * 0.62f, dark); col.a = a1; c[i] = col;
            }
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
                RenderTexture seen, faces; if (kinds[k].grown) { if (!TreeShapes.Picture(kinds[k].mid, kinds[k].middle, kinds[k].pMid, px, Impostor.Cols, Impostor.Rows, 20f, true, out seen, out faces)) continue; }      // (bushes of real leaves)
                else { var im = Impostor.Make(kinds[k].mid != null && kinds[k].trisFull > 12000 ? kinds[k].mid : kinds[k].full, px); if (im == null) continue; seen = im.colour; faces = im.facing; }
                var a = Take(seen, false); if (!Blind) yield return null; var n = Take(faces, true);      // (read back and packed one at a time: the two together were felt)
                if (albedo == null)
                {
                    albedo = new Texture2DArray(w, h, kinds.Count, a.format, true, false) { filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, name = "wild things from far off: color" };
                    normal = new Texture2DArray(w, h, kinds.Count, n.format, true, true) { filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, name = "wild things from far off: facing" };
                }
                Graphics.CopyTexture(a, 0, albedo, k); Graphics.CopyTexture(n, 0, normal, k); kinds[k].layer = k; seen.Release(); faces.Release(); Destroy(seen); Destroy(faces); Destroy(a); Destroy(n);
                yield return null;
            }
            var m = new Material(shader) { name = small ? "small wild things from far off" : "trees from far off" }; m.SetTexture("_Albedos", albedo); m.SetTexture("_Normals", normal); m.SetFloat("_Px", px); m.SetFloat("_MaxLod", Mathf.Max(0, Mathf.Log(px, 2) - 3)); m.SetVector("_Grid", new Vector4(Impostor.Cols, Impostor.Rows, 20, 0));
            Table(); done(m);
        }

        // (one table of all the kinds, trees and small ones, the same for both materials: see the shader)
        void Table()
        {
            var cards = new Vector4[64]; var what = new Vector4[64]; for (int k = 0; k < 64; k++) what[k] = new Vector4(-1, 0, 1, 1);
            foreach (var l in _looks) if (l.layer >= 0) { cards[l.sp.index] = l.middle; what[l.sp.index] = new Vector4(l.layer, l.card, l.sp.lo, l.sp.hi); }
            var sway = new float[64]; foreach (var l in _looks) sway[l.sp.index] = l.sway; Shader.SetGlobalFloatArray("_TgFloraSway", sway); Shader.SetGlobalVectorArray("_TgFloraCards", cards); Shader.SetGlobalVectorArray("_TgFloraKinds", what);
        }

        /// <summary>The pictures of the trees (and of the tors, which are as big): TreeShapes.Picture, all of a size in one stack.</summary>
        IEnumerator Trees(Action<Material> done)
        {
            var kinds = _looks.Where(l => l.full != null && !l.small).ToList(); var shader = Resources.Load<Shader>("Shaders/FloraCard"); if (kinds.Count == 0 || shader == null) yield break;
            int w = TreeShapes.Px * TreeShapes.Round, h = TreeShapes.Px * TreeShapes.Rows; Texture2DArray color = null, facing = null; bool packed = SystemInfo.SupportsTextureFormat(TextureFormat.DXT5);
            Texture2D Take(RenderTexture from, bool linear) { var was = RenderTexture.active; RenderTexture.active = from; var tx = new Texture2D(from.width, from.height, TextureFormat.RGBA32, true, linear); tx.ReadPixels(new Rect(0, 0, from.width, from.height), 0, 0, false); RenderTexture.active = was; tx.Apply(true); if (packed) tx.Compress(false); tx.Apply(false); return tx; }
            for (int k = 0; k < kinds.Count; k++)
            {
                var l = kinds[k]; if (!TreeShapes.Picture(l.grown || l.trisFull > 12000 ? l.mid : l.full, l.middle, l.grown ? l.pMid : null, out var c, out var f)) continue;
                var a = Take(c, false); RenderTexture.ReleaseTemporary(c); if (!Blind) yield return null; var n = Take(f, true); RenderTexture.ReleaseTemporary(f);
                if (color == null)
                {
                    color = new Texture2DArray(w, h, kinds.Count, a.format, true, false) { filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, name = "trees from far off: color" };
                    facing = new Texture2DArray(w / 2, h / 2, kinds.Count, n.format, true, true) { filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, name = "trees from far off: facing" };
                }
                Graphics.CopyTexture(a, 0, color, k); Graphics.CopyTexture(n, 0, facing, k); l.layer = k; Destroy(a); Destroy(n); yield return null;
            }
            var m = new Material(shader) { name = "trees from far off" }; m.SetTexture("_Albedos", color); m.SetTexture("_Normals", facing); m.SetFloat("_Px", TreeShapes.Px); m.SetFloat("_MaxLod", Mathf.Log(TreeShapes.Px, 2) - 3); m.SetVector("_Grid", new Vector4(TreeShapes.Round, TreeShapes.Rows, TreeShapes.Step, 1));
            Table(); done(m);
        }

        struct CardV { public Vector3 p; public Color32 c; }
        static readonly VertexAttributeDescriptor[] CardLayout = { new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3), new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4) };
        sealed class Tile { public MeshRenderer r; public Vector2 mid; public float half; public bool small; public int n, a, b; }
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
                    jobs.Enqueue((a, b, Task.Run(() => Sheet(ta * per, tb * per, per, has, !small))));
                }
                float began = Time.realtimeSinceStartup;
                while (jobs.Count > 0)
                {
                    var (a, b, t) = jobs.Dequeue(); while (!t.IsCompleted) yield return null; if (t.IsFaulted) { Debug.LogError("[Forest] " + t.Exception.GetBaseException()); continue; }
                    var (v, box) = t.Result; Put(small, a, b, v, box);
                    if (Time.realtimeSinceStartup - began > 0.004f) { yield return null; began = Time.realtimeSinceStartup; }
                }
            }
        }
        /// <summary>One square of cards put up, in place of what was there.</summary>
        void Put(bool small, int a, int b, CardV[] v, Bounds box)
        {
            var mat = small ? _little : _big; int per = small ? 4 : 8, n = v.Length / 4; var old = _tiles.Find(t => t.small == small && t.a == a && t.b == b); if (old != null) { _tiles.Remove(old); _cards -= old.n; Destroy(old.r.GetComponent<MeshFilter>().sharedMesh); old.r.enabled = false; Destroy(old.r.gameObject); } if (n == 0) return;
            var m = new Mesh { name = "far cards" }; m.SetVertexBufferParams(v.Length, CardLayout); m.SetVertexBufferData(v, 0, 0, v.Length, 0, MeshUpdateFlags.DontRecalculateBounds);
            bool wide = v.Length > 65000; if (wide) { var ix = new uint[n * 6]; for (uint q = 0; q < n; q++) { ix[q * 6] = q * 4; ix[q * 6 + 1] = q * 4 + 1; ix[q * 6 + 2] = q * 4 + 2; ix[q * 6 + 3] = q * 4; ix[q * 6 + 4] = q * 4 + 2; ix[q * 6 + 5] = q * 4 + 3; } m.SetIndexBufferParams(ix.Length, IndexFormat.UInt32); m.SetIndexBufferData(ix, 0, 0, ix.Length); }
            else { var ix = new ushort[n * 6]; for (int q = 0; q < n; q++) { ix[q * 6] = (ushort)(q * 4); ix[q * 6 + 1] = (ushort)(q * 4 + 1); ix[q * 6 + 2] = (ushort)(q * 4 + 2); ix[q * 6 + 3] = (ushort)(q * 4); ix[q * 6 + 4] = (ushort)(q * 4 + 2); ix[q * 6 + 5] = (ushort)(q * 4 + 3); } m.SetIndexBufferParams(ix.Length, IndexFormat.UInt16); m.SetIndexBufferData(ix, 0, 0, ix.Length); }
            m.subMeshCount = 1; m.SetSubMesh(0, new SubMeshDescriptor(0, n * 6), MeshUpdateFlags.DontRecalculateBounds); m.bounds = box; m.UploadMeshData(true);
            var go = new GameObject(small ? "far rocks and bushes" : "far trees"); go.transform.SetParent(transform, false); go.AddComponent<MeshFilter>().sharedMesh = m; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; r.motionVectorGenerationMode = MotionVectorGenerationMode.Camera; if (_rests) r.enabled = false;
            float half = per * Flora.Cell / 2; _tiles.Add(new Tile { r = r, small = small, half = half, n = n, a = a, b = b, mid = new Vector2(BigLand.X0 + a * per * Flora.Cell + half, BigLand.Z0 + b * per * Flora.Cell + half) }); _cards += n;
        }

        // ---- a player built among the trees (Vistas.City.cs): the squares it touches get their cards anew, one at a time, thought out on another thread
        readonly List<(bool small, int a, int b)> _anew = new List<(bool, int, int)>(); (bool small, int a, int b) _of; Task<(CardV[] v, Bounds box)> _sheet; bool _carded; bool[] _hasBig, _hasSmall;
        /// <summary>What stands in these cells of Flora's has changed.</summary>
        public void Again(IEnumerable<(int i, int j)> cells)
        {
            foreach (var (i, j) in cells)
            {
                _gone.Clear(); int cell = j * Flora.Cells + i; foreach (var k in _solid.Keys) if (k.Item1 == cell) _gone.Add(k); foreach (var k in _gone) { Destroy(_solid[k].go); _solid.Remove(k); }
                if (Blind) continue; foreach (var q in new[] { (true, i / 4, j / 4), (false, i / 8, j / 8) }) if (!_anew.Contains(q)) _anew.Add(q);
            }
            _next = 0; _solidNext = 0;
        }
        void Anew()
        {
            if (!_carded) return;
            if (_sheet != null) { if (!_sheet.IsCompleted) return; if (_sheet.IsFaulted) Debug.LogError("[Forest] " + _sheet.Exception.GetBaseException()); else { Put(_of.small, _of.a, _of.b, _sheet.Result.v, _sheet.Result.box); _next = 0; } _sheet = null; }
            if (_anew.Count == 0) return; _of = _anew[0]; _anew.RemoveAt(0); if ((_of.small ? _little : _big) == null) return; bool woods = !_of.small; int per = woods ? 8 : 4, i0 = _of.a * per, j0 = _of.b * per;
            var has = woods ? _hasBig ??= _looks.Select(l => l.layer >= 0 && !l.small).ToArray() : _hasSmall ??= _looks.Select(l => l.layer >= 0 && l.small).ToArray(); _sheet = Task.Run(() => Sheet(i0, j0, per, has, woods));
        }
        /// <summary>How thick the wood stands round a tree, 0 to 63: how many others are within a dozen meters.</summary>
        static int Thick(Vector3 at, int i, int j, bool[] has)
        {
            const float r = 13f; float x0 = BigLand.X0 + i * Flora.Cell, z0 = BigLand.Z0 + j * Flora.Cell, n = 0; int a0 = at.x - r < x0 ? -1 : 0, a1 = at.x + r > x0 + Flora.Cell ? 1 : 0, b0 = at.z - r < z0 ? -1 : 0, b1 = at.z + r > z0 + Flora.Cell ? 1 : 0;
            for (int b = b0; b <= b1; b++) for (int a = a0; a <= a1; a++) foreach (var o in Flora.In(i + a, j + b)) { if (!has[o.kind]) continue; float dx = o.at.x - at.x, dz = o.at.z - at.z, d = dx * dx + dz * dz; if (d < r * r && d > 0.01f) n += 1 - d / (r * r) * 0.5f; }
            return Mathf.Clamp(Mathf.RoundToInt(n / 4f * 63f), 0, 63);
        }
        static (CardV[], Bounds) Sheet(int i0, int j0, int per, bool[] has, bool woods)
        {
            var v = new List<CardV>(); Vector3 lo = Vector3.one * 1e9f, hi = -lo;
            for (int j = 0; j < per; j++) for (int i = 0; i < per; i++) foreach (var it in Flora.In(i0 + i, j0 + j))
            {
                if (!has[it.kind]) continue; lo = Vector3.Min(lo, it.at); hi = Vector3.Max(hi, it.at); int thick = woods ? Thick(it.at, i0 + i, j0 + j, has) : 0; for (int q = 0; q < 4; q++) v.Add(new CardV { p = it.at, c = new Color32(it.kind, it.turn, it.size, (byte)(q | thick << 2)) });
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
        void LateUpdate() { using (Hitches.Took("forest")) After(); }
        void After()
        {
            if (!_ready) return; Solid(); if (Baked) Anew(); if (Blind || !Flora.Ready) return;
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
                    if (d < l.whole + Over) l.a[l.na++] = m; if (d > l.whole - Over && d < l.card) l.b[l.nb++] = m;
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
