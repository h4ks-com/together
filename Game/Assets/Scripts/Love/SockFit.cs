using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Together.Avatars;
using UnityEngine;

namespace Together.Love
{
    /// <summary>
    /// Makes a wedding sock for one leg of one body, whoever made that body. A sock is not a model that is stretched
    /// to fit: it is cut from the wearer's own leg. Everything of theirs that hangs on the leg below the knee is read
    /// as they stand at rest and sorted by what it is: what is on the foot and stops below the knee is footwear;
    /// what lies close on the leg (skin, tights) is what the sock is pulled over; what hangs loose round it (trouser
    /// legs) is tucked into the sock; what goes round both legs at once (a long skirt, a kimono, a robe) hangs over
    /// the sock as it does over the leg. The sock is that close surface, a little way out from it, from the toes up to
    /// the calf: under the shoe wherever there is a shoe, and its top always above the top of a boot. It hangs on
    /// the wearer's own bones with the wearer's own weights, so it bends exactly as the leg does.
    /// Everything is measured by the shin's own length, so a small body gets a small sock.
    /// </summary>
    public static class SockFit
    {
        /// <summary>How far up the shin a sock reaches (0 the ankle, 1 the knee): calf-high (her answer of 2026-12-24).</summary>
        public const float Calf = 0.58f;
        /// <summary>A sock always shows this far above the top of whatever is on the foot (her answer), up to just under the knee.</summary>
        public const float AboveBoot = 0.14f, Highest = 0.93f;
        // the knit's thickness, the cuff's more, how long the cuff is; how far off the leg still counts as lying close on it
        const float Thick = 0.009f, CuffThick = 0.004f, Close = 0.016f, Under = 0.003f;
        /// <summary>The cuff (in the wearer's own color) is this long, and never more than this share of the sock that shows above a boot.</summary>
        public const float CuffLong = 0.10f, CuffShare = 0.4f;
        const int NS = 96, NT = 64;

        /// <summary>What happens to a trouser leg: tucked into the sock (so the sock is seen), the sock drawn over it as
        /// it hangs, or the sock under it like any sock.</summary>
        public enum Trousers { Tucked, Over, Under }
        /// <summary>The way when a wearer hasn't said otherwise (tests set it).</summary>
        public static Trousers Way = Trousers.Tucked;

        /// <summary>Where things are along a sock, for whoever paints it (lengths in shins, from the toe end).</summary>
        public struct Layout { public float total, toe, heelAt, heelLong, cuffFrom, around; }

        /// <summary>A trouser leg's points moved in under the sock: which mesh, which points, where to (in that mesh's own space).</summary>
        public sealed class Tuck { public SkinnedMeshRenderer smr; public int[] index; public Vector3[] to; }

        public sealed class Fitted
        {
            public Mesh mesh; public Transform[] bones; public SkinnedMeshRenderer like;
            public Layout layout;
            public List<Tuck> tucks = new List<Tuck>();
            // what was found (the log and the tests read these)
            public string note = ""; public float ms, top, shoeTop = float.NaN, shoeHigh = float.NaN, shin;      // (shoeTop: where what is on the foot stops, most of the way round; shoeHigh: its highest point)
            public int points, faces, under, through, tucked, thin;
            /// <summary>Of what is on the foot, how much of it above the ankle isn't drawn at all (a cut-out picture: laces, straps).</summary>
            public float clear;
            public bool foot;
            public Trousers way;
            public List<string> footwear = new List<string>(), close = new List<string>(), loose = new List<string>(), hangs = new List<string>();
            /// <summary>Everything of the body that is on this lower leg alone and that the sock isn't under by intent: which mesh, which of its
            /// materials, and its triangles there (by the mesh's own points). (Not what hangs round both legs at once, a long
            /// skirt: that is in <see cref="hangs"/> by name. Nor a trouser leg that is left to hang over the sock.)</summary>
            public List<(SkinnedMeshRenderer smr, int sub, int[] tris)> used = new List<(SkinnedMeshRenderer, int, int[])>();
        }

        internal sealed class Part
        {
            public string name; public SkinnedMeshRenderer smr; public int sub;
            public int kind;                       // 0 goes on up the leg (skin, tights, trousers), 1 footwear, 2 something round the leg only
            public bool tight, loose;
            public bool both;                      // of something that goes round both legs at once (a long skirt, a kimono, a robe): never the leg's own, never tucked in
            public int[] index;                    // the mesh's own point for each of mine
            public Vector3[] p, n, at;             // in the fitting space; at = (along, round, out) by the leg's middle line
            public float[] leg, foot;              // how much of each point hangs on this leg below the knee; on the foot
            public BoneWeight[] w;
            public int[] tri;                      // the triangles on this leg, by my points
            public int[] orig;                     // …and by the mesh's own
            public int onLeg, onFoot, elsewhere;
            public float[] far, near;              // by cell: its outermost and its innermost (-1: none of it there)
            public List<int>[] bucket;             // by cell: which of its triangles are there
            public float excess;
            public Matrix4x4 toFit, fromFit; public int[] boneMap;
            public Vector2[] uv; public Clear clear;      // where its picture is cut out (null: nowhere)
            public bool[] whole;                          // by triangle: all of it drawn
            public int clearUp, solidUp;                  // above the ankle: bits of it not drawn, and drawn
        }

        /// <summary>Where a material's picture is cut out or clear as glass. What isn't drawn is in nobody's way: a boot's
        /// shaft that is all holes but for its laces is laces, and a sock shows between them.</summary>
        internal sealed class Clear
        {
            public int w, h; public byte[] a; public float cut, tint; public Vector2 scale = Vector2.one, offset;
            public bool At(Vector2 uv)
            {
                float u = uv.x * scale.x + offset.x, v = uv.y * scale.y + offset.y;
                u -= Mathf.Floor(u); v -= Mathf.Floor(v);
                int x = Mathf.Min(w - 1, (int)(u * w)), y = Mathf.Min(h - 1, (int)(v * h));
                return a[y * w + x] * (1f / 255f) * tint < cut;
            }
        }
        static readonly Dictionary<int, (int w, int h, byte[] a)> _pictures = new Dictionary<int, (int, int, byte[])>();

        static Clear ClearOf(Material m)
        {
            if (m == null || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return null;
            int q = m.renderQueue;
            bool cutOut = m.IsKeywordEnabled("_ALPHATEST_ON") || (q >= 2450 && q <= 2500), glass = m.IsKeywordEnabled("_ALPHABLEND_ON") || m.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT") || q > 2500;
            if (!cutOut && !glass) return null;
            string texName = m.HasProperty("_MainTex") ? "_MainTex" : m.HasProperty("_BaseMap") ? "_BaseMap" : null;
            var tex = texName != null ? m.GetTexture(texName) : null;
            float tint = m.HasProperty("_Color") ? m.GetColor("_Color").a : m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor").a : 1f;
            var c = new Clear { tint = tint, cut = cutOut ? (m.HasProperty("_Cutoff") ? Mathf.Clamp(m.GetFloat("_Cutoff"), 0.01f, 0.99f) : 0.5f) : 0.2f };
            if (tex == null) { c.w = c.h = 1; c.a = new byte[] { 255 }; return c.At(Vector2.zero) ? c : null; }
            c.scale = m.GetTextureScale(texName); c.offset = m.GetTextureOffset(texName);
            int id = tex.GetInstanceID();
            if (!_pictures.TryGetValue(id, out var pic))
            {
                int w = Mathf.Clamp(tex.width, 1, 512), h = Mathf.Clamp(tex.height, 1, 512);
                var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
                var was = RenderTexture.active;
                Texture2D read = null;
                try
                {
                    Graphics.Blit(tex, rt);
                    RenderTexture.active = rt;
                    read = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
                    read.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                    var px = read.GetPixels32(); var a = new byte[w * h]; bool any = false;
                    for (int i = 0; i < a.Length; i++) { a[i] = px[i].a; any |= a[i] < 250; }
                    pic = (w, h, any ? a : null);
                }
                catch (Exception) { pic = (1, 1, null); }
                finally { RenderTexture.active = was; RenderTexture.ReleaseTemporary(rt); if (read != null) UnityEngine.Object.Destroy(read); }
                if (_pictures.Count > 96) _pictures.Clear();
                _pictures[id] = pic;
            }
            if (pic.a == null) return tint < c.cut ? new Clear { w = 1, h = 1, a = new byte[] { 255 }, tint = tint, cut = c.cut } : null;      // (nothing of the picture is clear)
            c.w = pic.w; c.h = pic.h; c.a = pic.a;
            return c;
        }

        /// <summary>The leg's middle line: along the foot from the toe end, round under the ankle, and up the shin.
        /// Any point near the leg has a place by it: how far along, which way round, how far out.</summary>
        struct Tube
        {
            public Vector3 C, g, u, side, ng, nu, O, b1, b2;
            public float R, t, alpha, footLong, turnFrom, legFrom;
            public void At(Vector3 p, out float s, out float th, out float r, out Vector3 mid)
            {
                Vector3 d = p - C, q = p - O;
                float z = Vector3.Dot(d, side), xg = Vector3.Dot(d, g), yu = Vector3.Dot(d, u);
                float qa = Vector3.Dot(q, b1), qb = Vector3.Dot(q, b2), phi = Mathf.Atan2(qb, qa), inw;
                int where = qa < 0f && qb < 0f ? (yu > xg ? 2 : 0) : phi <= 0f && xg >= t ? 0 : phi >= alpha && yu >= t ? 2 : 1;
                if (where == 0) { s = footLong - xg; inw = Vector3.Dot(d, ng); mid = C + g * xg; }
                else if (where == 2) { s = legFrom + (yu - t); inw = Vector3.Dot(d, nu); mid = C + u * yu; }
                else
                {
                    phi = Mathf.Clamp(phi, 0f, alpha);
                    s = turnFrom + R * phi; inw = R - Mathf.Sqrt(qa * qa + qb * qb);
                    mid = O + (b1 * Mathf.Cos(phi) + b2 * Mathf.Sin(phi)) * R;
                }
                th = Mathf.Atan2(z, inw); r = Mathf.Sqrt(z * z + inw * inw);
            }
        }

        static readonly Regex ShoeName = new Regex(@"shoe|boot|sandal|sneaker|heel|pump|loafer|slipper|footwear|clog|skate|geta|zori|kutsu(?!shita)", RegexOptions.IgnoreCase);
        static readonly Regex SockName = new Regex(@"sock|stocking|tights|pantyhose|panty.hose|legging|legwear|leg.wear|nylon|kutsushita|\bhose\b", RegexOptions.IgnoreCase);

        /// <summary>Which of a mesh's triangles are of something that goes round both legs at once below the knee: a long
        /// skirt, a kimono, a robe. Such a thing is one piece from one leg across to the other down there; a trouser
        /// leg, a stocking or the leg itself is joined to the other leg only above the knee. (low: the triangles that
        /// hang mostly on either lower leg. By triangle; null if there is no such thing.)</summary>
        static bool[] RoundBoth(int[] t, List<int> low, Vector3[] vs, float[] legW, float[] otherW, float size)
        {
            if (low.Count < 8) return null;
            // (points in the same place are one point: a mesh is cut along its picture's seams)
            float q = 20000f / Mathf.Max(1e-6f, size);
            var place = new Dictionary<(int, int, int), int>(); var of = new Dictionary<int, int>();
            int Id(int v)
            {
                if (of.TryGetValue(v, out int k)) return k;
                var p = vs[v]; var key = (Mathf.RoundToInt(p.x * q), Mathf.RoundToInt(p.y * q), Mathf.RoundToInt(p.z * q));
                if (!place.TryGetValue(key, out k)) { k = place.Count; place[key] = k; }
                return of[v] = k;
            }
            // pieces: triangles that have an edge in common. (Not a point in common: a pair of shoes that touch at one
            // point where the feet meet are still two shoes.)
            var parent = new int[low.Count];
            for (int k = 0; k < parent.Length; k++) parent[k] = k;
            int Find(int x) { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; }
            var edge = new Dictionary<(int, int), int>();
            for (int k = 0; k < low.Count; k++)
            {
                int i = low[k], a = Id(t[i]), b = Id(t[i + 1]), c = Id(t[i + 2]);
                void Edge(int x, int y)
                {
                    if (x == y) return;
                    var key = x < y ? (x, y) : (y, x);
                    if (edge.TryGetValue(key, out int other)) { int ra = Find(k), rb = Find(other); if (ra != rb) parent[ra] = rb; }
                    else edge[key] = k;
                }
                Edge(a, b); Edge(b, c); Edge(c, a);
            }
            var mine = new Dictionary<int, int>(); var others = new Dictionary<int, int>();
            for (int k = 0; k < low.Count; k++)
            {
                int i = low[k], r = Find(k);
                float l = legW[t[i]] + legW[t[i + 1]] + legW[t[i + 2]], o = otherW[t[i]] + otherW[t[i + 1]] + otherW[t[i + 2]];
                if (l > 1.5f) { mine.TryGetValue(r, out int n); mine[r] = n + 1; }
                else if (o > 1.5f) { others.TryGetValue(r, out int n); others[r] = n + 1; }
            }
            bool[] both = null;
            for (int k = 0; k < low.Count; k++)
            {
                int r = Find(k);
                // (a fair share of it on each leg: a leg with a stray point or two hung on the other one is still a leg)
                if (!mine.TryGetValue(r, out int m) || !others.TryGetValue(r, out int o2) || m < 4 || o2 < 4 || Mathf.Min(m, o2) * 12 < Mathf.Max(m, o2)) continue;
                both ??= new bool[t.Length / 3];
                both[low[k] / 3] = true;
            }
            return both;
        }

        static int Cell(float s, float th, float ds) => Mathf.Clamp((int)(s / ds), 0, NS - 1) * NT + (((int)Mathf.Floor((th + Mathf.PI) / (2f * Mathf.PI) * NT) % NT) + NT) % NT;

        /// <summary>A sock being made. Reading the body is done at once (Prepare); the cutting is nothing but sums on what
        /// was read, so it can be done on another thread and the game never waits for it (Cut); the mesh itself is
        /// made back in the game's own thread (Finish).</summary>
        public sealed class Job
        {
            internal bool left; internal Trousers way; internal List<Part> parts; internal Part likePart; internal SkinnedMeshRenderer like;
            internal List<Transform> bones; internal List<Matrix4x4> bind;
            internal Vector3 K, A, toes, other; internal bool hasToes, hasOther;
            internal Fitted fit; internal string why; internal float ms;
            internal List<Vector3> fv, fn; internal List<Vector2> fuv; internal List<BoneWeight> fw; internal List<int> ft;
        }

        /// <summary>Makes the sock for one leg, all at once. Null (and why) if this body has no leg to put one on.</summary>
        public static Fitted Make(AvatarBody body, bool left, out string why)
        {
            var job = Prepare(body, left, out why);
            if (job == null) return null;
            Cut(job);
            return Finish(job, out why);
        }

        /// <summary>The sums, on any thread. Nothing of the game is touched.</summary>
        public static void Cut(Job job)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            try { CutNow(job); }
            catch (Exception e) { job.fit = null; job.fv = null; job.why = "the cutting went wrong: " + e.Message; }
            job.ms += (float)clock.Elapsed.TotalMilliseconds;
        }

        /// <summary>The sock itself, from what was cut. Null (and why) if there was nothing to make one of.</summary>
        public static Fitted Finish(Job job, out string why)
        {
            why = job.why;
            var fit = job.fit;
            if (fit == null || job.fv == null) return null;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var sock = new Mesh { name = "wedding sock " + (job.left ? "L" : "R") };
            if (job.fv.Count > 65000) sock.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            sock.SetVertices(job.fv); sock.SetNormals(job.fn); sock.SetUVs(0, job.fuv); sock.boneWeights = job.fw.ToArray(); sock.bindposes = job.bind.ToArray();
            sock.SetTriangles(job.ft, 0); sock.RecalculateBounds();
            fit.mesh = sock; fit.bones = job.bones.ToArray();
            fit.ms = job.ms + (float)clock.Elapsed.TotalMilliseconds;
            fit.note = Note(fit);
            return fit;
        }

        /// <summary>Reads the body: everything of it that hangs on this leg below the knee. Null (and why) if it has no such leg.</summary>
        public static Job Prepare(AvatarBody body, bool left, out string why, Trousers? way = null)
        {
            why = null;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var anim = body != null ? body.Animator : null;
            if (anim == null || anim.avatar == null || !anim.avatar.isHuman) { why = "no humanoid skeleton"; return null; }
            Transform lower = anim.GetBoneTransform(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg), foot = anim.GetBoneTransform(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
            Transform toes = anim.GetBoneTransform(left ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes), otherLower = anim.GetBoneTransform(left ? HumanBodyBones.RightLowerLeg : HumanBodyBones.LeftLowerLeg);
            Transform otherFoot = anim.GetBoneTransform(left ? HumanBodyBones.RightFoot : HumanBodyBones.LeftFoot);
            if (lower == null || foot == null) { why = "no lower leg or foot bone"; return null; }

            // ---- everything that hangs on this leg below the knee, a part for each material of each mesh
            var parts = new List<Part>();
            foreach (var smr in body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr == null || smr.name.StartsWith("_headless_", StringComparison.Ordinal) || smr.GetComponent<SockPart>() != null) continue;
                var mesh = smr.sharedMesh; var bones = smr.bones;
                if (mesh == null || !mesh.isReadable || bones == null || bones.Length == 0) continue;
                bool any = false;
                var onLeg = new bool[bones.Length]; var onFoot = new bool[bones.Length]; var onOther = new bool[bones.Length];
                for (int k = 0; k < bones.Length; k++)
                {
                    if (bones[k] == null) continue;
                    onLeg[k] = bones[k].IsChildOf(lower); onFoot[k] = bones[k].IsChildOf(foot); onOther[k] = otherLower != null && bones[k].IsChildOf(otherLower);
                    any |= onLeg[k];
                }
                if (!any) continue;
                var bw = mesh.boneWeights; int vc = mesh.vertexCount;
                if (bw.Length != vc) continue;
                var legW = new float[vc]; var footW = new float[vc]; var otherW = new float[vc];
                for (int i = 0; i < vc; i++)
                {
                    var w = bw[i];
                    void Add(int k, float wt) { if (wt <= 0f || k < 0 || k >= onLeg.Length) return; if (onLeg[k]) legW[i] += wt; if (onFoot[k]) footW[i] += wt; if (onOther[k]) otherW[i] += wt; }
                    Add(w.boneIndex0, w.weight0); Add(w.boneIndex1, w.weight1); Add(w.boneIndex2, w.weight2); Add(w.boneIndex3, w.weight3);
                }
                Vector3[] vs = null, ns = null; Vector2[] uvs = null;
                var mats = smr.sharedMaterials;
                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                {
                    if (mesh.GetTopology(sub) != MeshTopology.Triangles) continue;
                    var t = mesh.GetTriangles(sub);
                    var mineAt = new List<int>(); var low = new List<int>(); int elsewhere = 0;
                    for (int i = 0; i + 2 < t.Length; i += 3)
                    {
                        int a = t[i], b = t[i + 1], c = t[i + 2];
                        float l = legW[a] + legW[b] + legW[c], o = otherW[a] + otherW[b] + otherW[c];
                        if (l > 1.5f) mineAt.Add(i); else if (o <= 1.5f) elsewhere++;
                        if (l + o > 1.5f) low.Add(i);
                    }
                    if (mineAt.Count == 0) continue;
                    if (vs == null) { vs = mesh.vertices; ns = mesh.normals; if (ns == null || ns.Length != vc) { var copy = UnityEngine.Object.Instantiate(mesh); copy.RecalculateNormals(); ns = copy.normals; UnityEngine.Object.Destroy(copy); } }
                    // (a long skirt, a kimono, a robe is one piece across from leg to leg down here: not the leg's own, and no trouser leg)
                    var round = RoundBoth(t, low, vs, legW, otherW, mesh.bounds.size.magnitude);
                    string mat = sub < mats.Length && mats[sub] != null ? mats[sub].name : "";
                    for (int pass = 0; pass < 2; pass++)
                    {
                        var mine = new List<int>(); int nFoot = 0;
                        foreach (int i in mineAt)
                        {
                            if ((round != null && round[i / 3]) != (pass == 1)) continue;
                            int a = t[i], b = t[i + 1], c = t[i + 2];
                            mine.Add(a); mine.Add(b); mine.Add(c); if (footW[a] + footW[b] + footW[c] > 1.5f) nFoot++;
                        }
                        if (mine.Count == 0) continue;
                        var part = new Part { smr = smr, sub = sub, onLeg = mine.Count / 3, onFoot = nFoot, elsewhere = elsewhere, both = pass == 1 };
                        part.name = (smr.name + " / " + mat).Replace(" (Instance)", "");
                        var map = new Dictionary<int, int>(); var index = new List<int>(); part.tri = new int[mine.Count];
                        for (int i = 0; i < mine.Count; i++)
                        {
                            if (!map.TryGetValue(mine[i], out int m)) { m = index.Count; map[mine[i]] = m; index.Add(mine[i]); }
                            part.tri[i] = m;
                        }
                        part.index = index.ToArray(); part.orig = mine.ToArray(); int n = part.index.Length;
                        part.p = new Vector3[n]; part.n = new Vector3[n]; part.leg = new float[n]; part.foot = new float[n]; part.w = new BoneWeight[n];
                        for (int i = 0; i < n; i++) { int v = part.index[i]; part.p[i] = vs[v]; part.n[i] = ns[v]; part.leg[i] = legW[v]; part.foot[i] = footW[v]; part.w[i] = bw[v]; }
                        part.clear = sub < mats.Length ? ClearOf(mats[sub]) : null;
                        if (part.clear != null)
                        {
                            if (uvs == null) uvs = mesh.uv;
                            if (uvs == null || uvs.Length != vc) part.clear = null;
                            else { part.uv = new Vector2[n]; for (int i = 0; i < n; i++) part.uv[i] = uvs[part.index[i]]; }
                        }
                        // what it is: by its name if that says so; else footwear is on the foot and goes no higher than the knee
                        bool shoe = ShoeName.IsMatch(part.name), hose = SockName.IsMatch(part.name);
                        bool legOnly = elsewhere * 50 <= part.onLeg;
                        part.kind = part.both || hose ? 0 : shoe && legOnly ? 1 : legOnly ? (nFoot > 0 ? 1 : 2) : 0;
                        parts.Add(part);
                    }
                }
            }
            var likePart = parts.Where(x => x.kind == 0 && !x.both).OrderByDescending(x => x.onLeg).FirstOrDefault();
            if (likePart == null && parts.Any(x => x.both))
            {
                // (no leg of its own at all, only the skirt, or legs that are one piece: then that is what there is to put a sock on)
                foreach (var x in parts) x.both = false;
                likePart = parts.Where(x => x.kind == 0).OrderByDescending(x => x.onLeg).FirstOrDefault();
            }
            if (likePart == null)
            {
                // (a body whose whole lower leg is one thing with the foot, and nothing else: a boot of a leg; the sock goes over it)
                likePart = parts.OrderByDescending(x => x.onLeg).FirstOrDefault();
                if (likePart == null) { why = "nothing of this body hangs on the lower leg"; return null; }
                foreach (var x in parts) if (x.smr == likePart.smr) x.kind = 0;
            }
            var like = likePart.smr; var likeBind = like.sharedMesh.bindposes; var likeBones = like.bones;
            var myBones = new List<Transform>(likeBones); var myBind = new List<Matrix4x4>(likeBind);
            if (myBind.Count != myBones.Count) { why = "the leg's mesh has no rest pose"; return null; }
            var boneAt = new Dictionary<Transform, int>();
            for (int k = 0; k < likeBones.Length; k++) if (likeBones[k] != null && !boneAt.ContainsKey(likeBones[k])) boneAt[likeBones[k]] = k;

            // ---- every part into one space: the leg's own mesh as it stands at rest
            foreach (var smrParts in parts.GroupBy(x => x.smr))
            {
                var smr = smrParts.Key; Matrix4x4 toFit = Matrix4x4.identity; var bones = smr.bones; var bind = smr.sharedMesh.bindposes;
                if (smr != like)
                {
                    int shared = -1;
                    foreach (var want in new[] { lower, foot }) { int k = Array.IndexOf(bones, want); if (k >= 0 && boneAt.ContainsKey(want) && k < bind.Length) { shared = k; break; } }
                    if (shared < 0) for (int k = 0; k < bones.Length && k < bind.Length; k++) if (bones[k] != null && boneAt.ContainsKey(bones[k])) { shared = k; break; }
                    toFit = shared >= 0 ? likeBind[boneAt[bones[shared]]].inverse * bind[shared] : like.transform.worldToLocalMatrix * smr.transform.localToWorldMatrix;
                }
                var map = new int[bones.Length];
                for (int k = 0; k < bones.Length; k++)
                {
                    if (bones[k] != null && boneAt.TryGetValue(bones[k], out int known)) { map[k] = known; continue; }
                    map[k] = myBones.Count; myBones.Add(bones[k]); myBind.Add(k < bind.Length ? bind[k] * toFit.inverse : Matrix4x4.identity);
                    if (bones[k] != null) boneAt[bones[k]] = map[k];
                }
                foreach (var part in smrParts)
                {
                    part.toFit = toFit; part.fromFit = toFit.inverse; part.boneMap = map;
                    if (smr == like) continue;
                    for (int i = 0; i < part.p.Length; i++) { part.p[i] = toFit.MultiplyPoint3x4(part.p[i]); part.n[i] = toFit.MultiplyVector(part.n[i]).normalized; }
                }
            }
            Matrix4x4 Rest(Transform bone)
            {
                if (bone == null) return Matrix4x4.identity;
                if (boneAt.TryGetValue(bone, out int k) && k < myBind.Count) return myBind[k].inverse;
                return Rest(bone.parent) * Matrix4x4.TRS(bone.localPosition, bone.localRotation, bone.localScale);
            }
            var job = new Job { left = left, way = way ?? Way, parts = parts, likePart = likePart, like = like, bones = myBones, bind = myBind, K = Rest(lower).MultiplyPoint3x4(Vector3.zero), A = Rest(foot).MultiplyPoint3x4(Vector3.zero) };
            if (Vector3.Distance(job.K, job.A) < 1e-4f) { why = "the shin has no length"; return null; }
            if (toes != null) { job.hasToes = true; job.toes = Rest(toes).MultiplyPoint3x4(Vector3.zero); }
            if (otherFoot != null) { job.hasOther = true; job.other = Rest(otherFoot).MultiplyPoint3x4(Vector3.zero); }
            job.ms = (float)clock.Elapsed.TotalMilliseconds;
            return job;
        }

        static void CutNow(Job job)
        {
            var parts = job.parts; var likePart = job.likePart; var like = job.like; bool left = job.left; var way = job.way;
            Vector3 K = job.K, A = job.A;
            float L = Vector3.Distance(K, A);
            Vector3 up = (K - A) / L;

            // ---- the foot: which way it points, how long, how far the sole is under the ankle
            var footPts = new List<Vector3>();
            foreach (var part in parts) if (part.kind == 0 && !part.both) for (int i = 0; i < part.p.Length; i++) if (part.foot[i] > 0.5f) footPts.Add(part.p[i]);
            if (footPts.Count < 12) foreach (var part in parts) if (!part.both) for (int i = 0; i < part.p.Length; i++) if (part.foot[i] > 0.5f) footPts.Add(part.p[i]);
            Vector3 fwd = job.hasToes ? job.toes - A : Vector3.zero;
            fwd -= up * Vector3.Dot(fwd, up);
            if (fwd.magnitude < 0.02f * L && footPts.Count > 0) { Vector3 mean = Vector3.zero; foreach (var q in footPts) mean += q; fwd = mean / footPts.Count - A; fwd -= up * Vector3.Dot(fwd, up); }
            if (fwd.magnitude < 1e-5f) { fwd = Vector3.Cross(up, Vector3.right); if (fwd.magnitude < 0.1f) fwd = Vector3.Cross(up, Vector3.forward); }
            fwd.Normalize();
            float xMax = 0.3f * L, heelLow = 0f, allLow = 0f;
            foreach (var q in footPts) xMax = Mathf.Max(xMax, Vector3.Dot(q - A, fwd));
            foreach (var q in footPts) { float x = Vector3.Dot(q - A, fwd), y = Vector3.Dot(q - A, up); allLow = Mathf.Min(allLow, y); if (x < 0.25f * xMax) heelLow = Mathf.Min(heelLow, y); }
            float h = Mathf.Clamp(-(heelLow < 0f ? heelLow : allLow), 0.06f * L, 0.6f * L);
            var tube = new Tube { u = up, C = A - up * (0.5f * h) };
            Vector3 toeEnd = tube.C + fwd * xMax;
            if (footPts.Count >= 12)
            {
                var far = footPts.OrderByDescending(q => Vector3.Dot(q - A, fwd)).Take(Mathf.Max(3, footPts.Count / 16)).ToList();
                Vector3 mean = Vector3.zero; foreach (var q in far) mean += q;
                toeEnd = mean / far.Count;
            }
            tube.g = (toeEnd - tube.C).normalized;
            if (Vector3.Dot(tube.g, fwd) < 0.45f) tube.g = fwd;                                 // (a foot that points down more than along: taken as flat)
            tube.footLong = 0.2f * L;
            foreach (var q in footPts) tube.footLong = Mathf.Max(tube.footLong, Vector3.Dot(q - tube.C, tube.g));
            tube.nu = (tube.g - up * Vector3.Dot(tube.g, up)).normalized;
            tube.ng = (up - tube.g * Vector3.Dot(up, tube.g)).normalized;
            tube.side = Vector3.Cross(up, tube.nu).normalized;
            if (job.hasOther) { Vector3 away = A - job.other; if (Vector3.Dot(away, tube.side) < 0f) tube.side = -tube.side; }
            tube.alpha = Mathf.Acos(Mathf.Clamp(-Vector3.Dot(tube.g, up), -1f, 1f));
            tube.R = Mathf.Max(0.62f * h, 0.07f * L);
            float half = Mathf.Tan(tube.alpha * 0.5f);
            if (tube.R * half > 0.5f * tube.footLong) tube.R = 0.5f * tube.footLong / Mathf.Max(0.05f, half);
            tube.t = tube.R * half;
            tube.O = tube.C + tube.g * tube.t + tube.ng * tube.R;
            tube.b1 = -tube.ng; tube.b2 = -tube.g;
            tube.turnFrom = tube.footLong - tube.t; tube.legFrom = tube.turnFrom + tube.R * tube.alpha;
            float ankleY = 0.5f * h;                                                              // (the ankle joint, up the shin's line from under it)
            float Along(float share) => tube.legFrom + (ankleY + share * L - tube.t);
            float Share(float s) => (s - tube.legFrom + tube.t - ankleY) / L;
            float sMax = Along(1.06f), ds = sMax / NS, sAnkle = Along(0f);

            // ---- where each part is round the leg: its outermost and innermost by cell
            foreach (var part in parts)
            {
                int n = part.p.Length; part.at = new Vector3[n];
                for (int i = 0; i < n; i++) { tube.At(part.p[i], out float s, out float th, out float r, out _); part.at[i] = new Vector3(s, th, r); }
                part.far = new float[NS * NT]; part.near = new float[NS * NT]; part.bucket = new List<int>[NS * NT];
                for (int i = 0; i < part.far.Length; i++) { part.far[i] = -1f; part.near[i] = -1f; }
                float fine = 0.6f * ds; var clear = part.clear; var uv = part.uv;
                part.whole = new bool[part.tri.Length / 3];
                for (int ti = 0; ti + 2 < part.tri.Length; ti += 3)
                {
                    int tri = ti / 3; bool drawn = false, holes = false;
                    void Leaf(Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc, int depth)
                    {
                        float e = Mathf.Max((a - b).sqrMagnitude, Mathf.Max((b - c).sqrMagnitude, (c - a).sqrMagnitude));
                        if (e > fine * fine && depth < 5)
                        {
                            Vector3 ab = (a + b) * 0.5f, bc = (b + c) * 0.5f, ca = (c + a) * 0.5f;
                            Vector2 uab = (ua + ub) * 0.5f, ubc = (ub + uc) * 0.5f, uca = (uc + ua) * 0.5f;
                            Leaf(a, ab, ca, ua, uab, uca, depth + 1); Leaf(ab, b, bc, uab, ub, ubc, depth + 1); Leaf(ca, bc, c, uca, ubc, uc, depth + 1); Leaf(ab, bc, ca, uab, ubc, uca, depth + 1);
                            return;
                        }
                        tube.At((a + b + c) / 3f, out float s, out float th, out float r, out _);
                        if (s > sMax + ds) return;
                        if (clear != null)
                        {
                            bool gone = clear.At((ua + ub + uc) / 3f);
                            if (s > sAnkle) { if (gone) part.clearUp++; else part.solidUp++; }
                            if (gone) { holes = true; return; }
                        }
                        drawn = true;
                        int cell = Cell(s, th, ds);
                        if (part.far[cell] < 0f || r > part.far[cell]) part.far[cell] = r;
                        if (part.near[cell] < 0f || r < part.near[cell]) part.near[cell] = r;
                        var list = part.bucket[cell] ?? (part.bucket[cell] = new List<int>(4));
                        if (list.Count == 0 || list[list.Count - 1] != tri) list.Add(tri);
                    }
                    int i0 = part.tri[ti], i1 = part.tri[ti + 1], i2 = part.tri[ti + 2];
                    if (uv != null) Leaf(part.p[i0], part.p[i1], part.p[i2], uv[i0], uv[i1], uv[i2], 0);
                    else Leaf(part.p[i0], part.p[i1], part.p[i2], Vector2.zero, Vector2.zero, Vector2.zero, 0);
                    part.whole[tri] = drawn && !holes;
                }
            }

            var fit = new Fitted { like = like, shin = L, way = way };
            // (a thing that is on the foot and never on the shin is in the sock's way like a shoe, whatever else it is part of: slippers painted with the dress)
            foreach (var part in parts)
            {
                if (part.kind == 1 || part == likePart || part.both) continue;
                bool onShin = false;
                for (int c = (int)(Along(0.08f) / ds) * NT; c < NS * NT && !onShin; c++) onShin = part.far[c] >= 0f;
                if (!onShin && (part.kind == 2 || part.onFoot * 2 > part.onLeg)) part.kind = 1;
            }
            // ---- the top of what is on the foot, and so the top of the sock
            var tops = new List<float>(); var shoeAt = new float[NT];
            int cutOut = 0, drawnUp = 0;
            for (int tcol = 0; tcol < NT; tcol++)
            {
                int high = -1;
                foreach (var part in parts) if (part.kind == 1) for (int si = NS - 1; si > high; si--) if (part.far[si * NT + tcol] >= 0f) { high = si; break; }
                shoeAt[tcol] = high >= 0 ? (high + 1) * ds : -1f;
                if (high >= 0) tops.Add((high + 1) * ds);
            }
            foreach (var part in parts) if (part.kind == 1) { cutOut += part.clearUp; drawnUp += part.solidUp; }
            fit.clear = cutOut + drawnUp > 0 ? cutOut / (float)(cutOut + drawnUp) : 0f;
            if (tops.Count >= NT / 4) { tops.Sort(); fit.shoeTop = Share(tops[tops.Count / 2]); fit.shoeHigh = Share(tops[tops.Count - 1]); }
            fit.top = Mathf.Clamp(Mathf.Max(Calf, float.IsNaN(fit.shoeTop) ? 0f : fit.shoeTop + AboveBoot), Calf, Highest);
            float sTop = Along(fit.top), sShin = Along(0.08f);

            // ---- what lies close on the leg (the sock goes over it) and what hangs loose round it
            var inner = new float[NS * NT];
            for (int i = 0; i < inner.Length; i++) { inner[i] = -1f; foreach (var part in parts) if (part.kind != 1 && !part.both && part.far[i] >= 0f && (inner[i] < 0f || part.far[i] < inner[i])) inner[i] = part.far[i]; }
            foreach (var part in parts)
            {
                if (part.kind == 1) { fit.footwear.Add(part.name); continue; }
                if (part.both) { fit.hangs.Add(part.name); continue; }      // (round both legs: the sock is on the leg, under it)
                var over = new List<float>(); int cols = 0;
                for (int tcol = 0; tcol < NT; tcol++)
                {
                    bool here = false;
                    for (int si = (int)(sShin / ds); si <= (int)(sTop / ds) && si < NS; si++) { int c = si * NT + tcol; if (part.far[c] >= 0f) { over.Add(part.far[c] - inner[c]); here = true; } }
                    if (here) cols++;
                }
                if (over.Count < 6 && part != likePart) continue;      // (not where the sock is: left alone)
                over.Sort(); part.excess = over.Count > 0 ? over[over.Count / 2] : 0f;
                part.tight = part == likePart || way == Trousers.Over || part.excess < Close * L;
                part.loose = !part.tight && cols * 10 >= NT * 6 && part.excess < 0.3f * L;     // (goes most of the way round: a trouser leg, not a ribbon)
                (part.tight ? fit.close : fit.loose).Add(part.name);
            }
            // (what is on this leg alone and is not meant to hang over the sock: a skirt round both legs always does, a trouser leg when it isn't tucked in)
            foreach (var part in parts) if (!part.both && !(part.loose && way == Trousers.Under)) fit.used.Add((part.smr, part.sub, part.orig));
            var owner = new Part[NS * NT]; var nearBase = new float[NS * NT]; var farBase = new float[NS * NT];
            for (int i = 0; i < owner.Length; i++)
            {
                nearBase[i] = -1f; farBase[i] = -1f;
                foreach (var part in parts)
                {
                    if (!part.tight || part.far[i] < 0f) continue;
                    if (part.far[i] > farBase[i]) { farBase[i] = part.far[i]; owner[i] = part; }
                    if (nearBase[i] < 0f || part.near[i] < nearBase[i]) nearBase[i] = part.near[i];
                }
            }
            bool Deep(Part part, int cell)      // is this part under another close layer here, and all round here?
            {
                int si = cell / NT, tc = cell % NT;
                for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++)
                {
                    int s2 = si + a; if (s2 < 0 || s2 >= NS) continue;
                    var o = owner[s2 * NT + (tc + b + NT) % NT];
                    if (o == null || o == part) return false;
                }
                return true;
            }

            // ---- the sock's own points: the close layers' points, joined where they are the same place
            float quantum = L / 6000f;
            var weld = new Dictionary<(int, int, int, int), int>();
            var pos = new List<Vector3>(); var nrm = new List<Vector3>(); var wts = new List<BoneWeight>(); var at = new List<Vector3>();
            var tris = new List<int>();
            for (int pi = 0; pi < parts.Count; pi++)
            {
                var part = parts[pi];
                if (!part.tight) continue;
                var mine = new int[part.p.Length];
                for (int i = 0; i < mine.Length; i++) mine[i] = -1;
                int Point(int i)
                {
                    if (mine[i] >= 0) return mine[i];
                    var p = part.p[i]; var key = (Mathf.RoundToInt(p.x / quantum), Mathf.RoundToInt(p.y / quantum), Mathf.RoundToInt(p.z / quantum), pi);
                    if (!weld.TryGetValue(key, out int v))
                    {
                        v = pos.Count; weld[key] = v; pos.Add(p); nrm.Add(Vector3.zero); at.Add(part.at[i]);
                        var w = part.w[i]; var m = part.boneMap;
                        int B(int k) => k >= 0 && k < m.Length ? m[k] : 0;
                        wts.Add(new BoneWeight { boneIndex0 = B(w.boneIndex0), boneIndex1 = B(w.boneIndex1), boneIndex2 = B(w.boneIndex2), boneIndex3 = B(w.boneIndex3), weight0 = w.weight0, weight1 = w.weight1, weight2 = w.weight2, weight3 = w.weight3 });
                    }
                    nrm[v] += part.n[i];
                    return mine[i] = v;
                }
                for (int ti = 0; ti + 2 < part.tri.Length; ti += 3)
                {
                    int a = part.tri[ti], b = part.tri[ti + 1], c = part.tri[ti + 2];
                    Vector3 ta = part.at[a], tb = part.at[b], tc = part.at[c];
                    if (ta.x > sTop && tb.x > sTop && tc.x > sTop) continue;
                    tube.At((part.p[a] + part.p[b] + part.p[c]) / 3f, out float cs, out float cth, out _, out _);
                    if (Deep(part, Cell(ta.x, ta.y, ds)) && Deep(part, Cell(tb.x, tb.y, ds)) && Deep(part, Cell(tc.x, tc.y, ds)) && Deep(part, Cell(cs, cth, ds))) continue;
                    int va = Point(a), vb = Point(b), vc = Point(c);
                    if (va == vb || vb == vc || vc == va) continue;
                    tris.Add(va); tris.Add(vb); tris.Add(vc);
                }
            }
            if (tris.Count < 9) { job.why = "nothing lies close on this leg to pull a sock over"; return; }
            for (int i = 0; i < nrm.Count; i++) nrm[i] = nrm[i].sqrMagnitude > 1e-12f ? nrm[i].normalized : up;

            // ---- under the shoe: how far out each point may go before it meets what covers it
            var covers = parts.Where(x => !x.tight && !(x.loose && way == Trousers.Tucked)).ToList();
            float thick = Thick * L, reach = 0.16f * L, inside = 0.05f * L, eps = 0.002f * L;
            var limit = new float[pos.Count]; var covered = new bool[pos.Count]; var shod = new bool[pos.Count];
            for (int i = 0; i < limit.Length; i++) limit[i] = float.MaxValue;
            if (covers.Count > 0)
            {
                var seen = new HashSet<int>();
                for (int v = 0; v < pos.Count; v++)
                {
                    if (at[v].x > sTop + ds) continue;
                    int cell = Cell(at[v].x, at[v].y, ds), si = cell / NT, tc = cell % NT;
                    float best = float.MaxValue, bestIn = float.MaxValue; bool bestShoe = false, inShoe = false;
                    foreach (var cover in covers)
                    {
                        seen.Clear();
                        for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++)
                        {
                            int s2 = si + a; if (s2 < 0 || s2 >= NS) continue;
                            var list = cover.bucket[s2 * NT + (tc + b + NT) % NT];
                            if (list == null) continue;
                            foreach (int tri in list)
                            {
                                if (!seen.Add(tri)) continue;
                                Vector3 p0 = cover.p[cover.tri[tri * 3]], p1 = cover.p[cover.tri[tri * 3 + 1]], p2 = cover.p[cover.tri[tri * 3 + 2]];
                                bool shoe = cover.kind == 1 && cover.whole[tri];
                                if (Ray(pos[v] - nrm[v] * eps, nrm[v], p0, p1, p2, out float d) && d < reach && d - eps < best) { best = d - eps; bestShoe = shoe; }
                                // (a skirt that hangs through the leg as it stands is no reason to put the sock inside the leg)
                                if (!cover.both && Ray(pos[v] + nrm[v] * eps, -nrm[v], p0, p1, p2, out float d2) && d2 < inside && d2 - eps < bestIn) { bestIn = d2 - eps; inShoe = shoe; }
                            }
                        }
                    }
                    // (between the leg and what covers it, however little room there is; where the cover is itself inside the leg, under it)
                    if (best < float.MaxValue) { covered[v] = true; shod[v] = bestShoe; limit[v] = Mathf.Max(best - Under * L, best * 0.5f); fit.under++; }
                    else if (bestIn < float.MaxValue) { covered[v] = true; shod[v] = inShoe; limit[v] = -bestIn - Under * L; fit.through++; }
                }
            }

            // ---- cut level at the top; what is wholly under a shoe is left out
            var keep = new List<int>(); var topEdges = new List<(int, int)>();
            var cut = new Dictionary<(int, int), int>();
            int Cut(int a, int b)
            {
                var key = a < b ? (a, b) : (b, a);
                if (cut.TryGetValue(key, out int v)) return v;
                float f = Mathf.Clamp01((sTop - at[a].x) / (at[b].x - at[a].x));
                Vector3 p = Vector3.Lerp(pos[a], pos[b], f);
                tube.At(p, out _, out float th, out float r, out _);
                v = pos.Count; cut[key] = v;
                pos.Add(p); nrm.Add(Vector3.Lerp(nrm[a], nrm[b], f).normalized); at.Add(new Vector3(sTop, th, r)); wts.Add(Blend(wts[a], wts[b], f));
                return v;
            }
            bool WellIn(int v) { float t = shoeAt[Cell(at[v].x, at[v].y, ds) % NT]; return t >= 0f && at[v].x < t - 0.08f * L; }
            var poly = new List<int>(4); var newAt = new List<int>(2);
            for (int ti = 0; ti + 2 < tris.Count; ti += 3)
            {
                int a = tris[ti], b = tris[ti + 1], c = tris[ti + 2];
                // (what is pressed in under the skin isn't there to see, nor what is well down inside a shoe that is all
                // there; just inside a boot's top the sock is seen from above, and through a shaft of laces all of it is)
                if (a < covered.Length && b < covered.Length && c < covered.Length && covered[a] && covered[b] && covered[c])
                {
                    if (limit[a] < 0f && limit[b] < 0f && limit[c] < 0f) continue;
                    if (shod[a] && shod[b] && shod[c] && WellIn(a) && WellIn(b) && WellIn(c)) continue;
                }
                bool ia = at[a].x <= sTop, ib = at[b].x <= sTop, ic = at[c].x <= sTop;
                if (ia && ib && ic) { keep.Add(a); keep.Add(b); keep.Add(c); continue; }
                if (!ia && !ib && !ic) continue;
                poly.Clear(); newAt.Clear();
                void Edge(int from, int to, bool inFrom, bool inTo)
                {
                    if (inFrom) poly.Add(from);
                    if (inFrom != inTo) { newAt.Add(poly.Count); poly.Add(Cut(from, to)); }
                }
                Edge(a, b, ia, ib); Edge(b, c, ib, ic); Edge(c, a, ic, ia);
                if (poly.Count < 3) continue;
                for (int k = 1; k + 1 < poly.Count; k++) { keep.Add(poly[0]); keep.Add(poly[k]); keep.Add(poly[k + 1]); }
                if (newAt.Count == 2)
                {
                    // (the two new points, in the order the triangle goes round)
                    int n0 = newAt[0], n1 = newAt[1];
                    if ((n0 + 1) % poly.Count == n1) topEdges.Add((poly[n0], poly[n1])); else topEdges.Add((poly[n1], poly[n0]));
                }
            }
            if (keep.Count < 9) { job.why = "the sock would be wholly inside what is on the foot"; return; }

            // ---- out from the leg by the knit's thickness (more at the cuff; less under a shoe), and where the picture goes
            float shows = fit.top - Mathf.Max(0f, float.IsNaN(fit.shoeTop) ? 0f : fit.shoeTop);
            float cuffFrom = sTop - Mathf.Clamp(CuffShare * shows, 0.035f, CuffLong) * L;
            var outAt = new Vector3[pos.Count];
            for (int v = 0; v < pos.Count; v++)
            {
                float off = thick + CuffThick * L * Mathf.SmoothStep(0f, 1f, (at[v].x - (cuffFrom - 0.03f * L)) / (0.03f * L));
                if (v < limit.Length && limit[v] < off)
                {
                    off = Mathf.Max(limit[v], -0.06f * L);
                    if (off < 0.3f * thick && !shod[v] && at[v].x > sAnkle + 0.04f * L) fit.thin++;      // (where it could be seen, and there is hardly room for it)
                }
                outAt[v] = pos[v] + nrm[v] * off;
            }
            var fv = new List<Vector3>(); var fn = new List<Vector3>(); var fuv = new List<Vector2>(); var fw = new List<BoneWeight>(); var ft = new List<int>();
            var made = new Dictionary<(int, int), int>();
            float U(int v) => (at[v].y + Mathf.PI) / (2f * Mathf.PI);
            int Final(int v, int shift)
            {
                if (made.TryGetValue((v, shift), out int f)) return f;
                f = fv.Count; made[(v, shift)] = f;
                fv.Add(outAt[v]); fn.Add(nrm[v]); fw.Add(wts[v]); fuv.Add(new Vector2(U(v) + shift, Mathf.Clamp01(at[v].x / sTop)));
                return f;
            }
            for (int ti = 0; ti + 2 < keep.Count; ti += 3)
            {
                int a = keep[ti], b = keep[ti + 1], c = keep[ti + 2];
                float ua = U(a), ub = U(b), uc = U(c);
                bool seam = Mathf.Max(ua, Mathf.Max(ub, uc)) - Mathf.Min(ua, Mathf.Min(ub, uc)) > 0.5f;
                ft.Add(Final(a, seam && ua < 0.5f ? 1 : 0)); ft.Add(Final(b, seam && ub < 0.5f ? 1 : 0)); ft.Add(Final(c, seam && uc < 0.5f ? 1 : 0));
            }
            // the top's edge is turned in to the leg, so nobody looks down into the sock
            foreach (var (a, b) in topEdges)
            {
                float ua = U(a), ub = U(b); bool seam = Mathf.Abs(ua - ub) > 0.5f;
                int i0 = fv.Count;
                foreach (int v in new[] { a, b })
                {
                    float uu = U(v) + (seam && U(v) < 0.5f ? 1 : 0);
                    fv.Add(outAt[v]); fn.Add(up); fw.Add(wts[v]); fuv.Add(new Vector2(uu, 1f));
                    fv.Add(pos[v] - nrm[v] * (0.004f * L)); fn.Add(up); fw.Add(wts[v]); fuv.Add(new Vector2(uu, 1f));
                }
                // (outer a, inner a, outer b, inner b): facing up the leg
                Vector3 face = Vector3.Cross(fv[i0 + 2] - fv[i0], fv[i0 + 1] - fv[i0]);
                if (Vector3.Dot(face, up) >= 0f) { ft.Add(i0); ft.Add(i0 + 2); ft.Add(i0 + 1); ft.Add(i0 + 1); ft.Add(i0 + 2); ft.Add(i0 + 3); }
                else { ft.Add(i0); ft.Add(i0 + 1); ft.Add(i0 + 2); ft.Add(i0 + 1); ft.Add(i0 + 3); ft.Add(i0 + 2); }
            }

            fit.points = fv.Count; fit.faces = ft.Count / 3;
            // is the foot in it? (any of the sock below the ankle)
            int low = 0; for (int ti = 0; ti + 2 < keep.Count; ti += 3) if (at[keep[ti]].x < tube.turnFrom) low++;
            fit.foot = low > 20;

            // ---- where things are along it, for the painting
            var rs = new List<float>();
            for (int tcol = 0; tcol < NT; tcol++) { int c = Mathf.Clamp((int)(Along(0.3f) / ds), 0, NS - 1) * NT + tcol; if (farBase[c] > 0f) rs.Add(farBase[c]); }
            rs.Sort();
            float calfR = rs.Count > 0 ? rs[rs.Count / 2] : 0.1f * L;
            fit.layout = new Layout
            {
                total = sTop / L, toe = 0.24f * tube.footLong / L, heelAt = (tube.turnFrom + tube.R * tube.alpha * 0.5f) / L, heelLong = tube.R * tube.alpha * 0.52f / L,
                cuffFrom = cuffFrom / L, around = 2f * Mathf.PI * calfR / L,
            };

            // ---- a trouser leg goes into the sock: its points below the sock's top are drawn in to the leg
            if (way == Trousers.Tucked)
                foreach (var part in parts)
                {
                    if (!part.loose) continue;
                    var index = new List<int>(); var to = new List<Vector3>();
                    for (int i = 0; i < part.p.Length; i++)
                    {
                        Vector3 a3 = part.at[i];
                        if (part.leg[i] <= 0.5f || a3.x >= sTop - 0.006f * L) continue;
                        int cell = Cell(a3.x, a3.y, ds); float r = nearBase[cell];
                        if (r < 0f) { int si = cell / NT, tc = cell % NT; for (int k = 1; k < 6 && r < 0f; k++) foreach (int s2 in new[] { si + k, si - k }) if (s2 >= 0 && s2 < NS && nearBase[s2 * NT + tc] >= 0f) { r = nearBase[s2 * NT + tc]; break; } }
                        float want = r < 0f ? a3.z * 0.5f : r * 0.55f;
                        if (a3.z <= want || a3.z < 1e-6f) continue;
                        tube.At(part.p[i], out _, out _, out float rr, out Vector3 mid);
                        Vector3 moved = mid + (part.p[i] - mid) * (want / Mathf.Max(1e-6f, rr));
                        index.Add(part.index[i]); to.Add(part.fromFit.MultiplyPoint3x4(moved));
                    }
                    if (index.Count > 0) { fit.tucks.Add(new Tuck { smr = part.smr, index = index.ToArray(), to = to.ToArray() }); fit.tucked += index.Count; }
                }

            job.fv = fv; job.fn = fn; job.fuv = fuv; job.fw = fw; job.ft = ft;
            job.fit = fit;
        }

        static string Note(Fitted f) =>
            $"to {f.top:0.00} of the shin{(float.IsNaN(f.shoeTop) ? "" : $" (what is on the foot stops at {f.shoeTop:0.00})")}, {(f.foot ? "the foot in it" : "from the shoe up")}; {f.points} points, {f.faces} faces; over [{string.Join(", ", f.close)}]" +
            $"{(f.footwear.Count > 0 ? $"; on the foot [{string.Join(", ", f.footwear)}]{(f.clear > 0.02f ? $" ({f.clear * 100f:0}% of it above the ankle is cut out)" : "")}" : "")}{(f.under + f.through > 0 ? $"; {f.under} points under something, {f.through} with it inside the leg, {f.thin} squeezed thin where they show" : "")}{(f.loose.Count > 0 ? $"; loose round the leg [{string.Join(", ", f.loose)}]{(f.tucked > 0 ? $" ({f.tucked} points tucked in)" : "")}" : "")}{(f.hangs.Count > 0 ? $"; under what hangs round both legs [{string.Join(", ", f.hangs)}]" : "")}; {f.ms:0} ms";

        static BoneWeight Blend(BoneWeight a, BoneWeight b, float f)
        {
            var sum = new Dictionary<int, float>(8);
            void Add(int k, float w) { if (w <= 0f) return; sum.TryGetValue(k, out float was); sum[k] = was + w; }
            Add(a.boneIndex0, a.weight0 * (1 - f)); Add(a.boneIndex1, a.weight1 * (1 - f)); Add(a.boneIndex2, a.weight2 * (1 - f)); Add(a.boneIndex3, a.weight3 * (1 - f));
            Add(b.boneIndex0, b.weight0 * f); Add(b.boneIndex1, b.weight1 * f); Add(b.boneIndex2, b.weight2 * f); Add(b.boneIndex3, b.weight3 * f);
            var top = sum.OrderByDescending(x => x.Value).Take(4).ToList(); float total = top.Sum(x => x.Value);
            var w4 = new BoneWeight();
            if (total <= 0f) return a;
            if (top.Count > 0) { w4.boneIndex0 = top[0].Key; w4.weight0 = top[0].Value / total; }
            if (top.Count > 1) { w4.boneIndex1 = top[1].Key; w4.weight1 = top[1].Value / total; }
            if (top.Count > 2) { w4.boneIndex2 = top[2].Key; w4.weight2 = top[2].Value / total; }
            if (top.Count > 3) { w4.boneIndex3 = top[3].Key; w4.weight3 = top[3].Value / total; }
            return w4;
        }

        /// <summary>Does a line from a point meet a triangle (either face)? How far along.</summary>
        static bool Ray(Vector3 o, Vector3 d, Vector3 a, Vector3 b, Vector3 c, out float t)
        {
            t = 0f;
            Vector3 e1 = b - a, e2 = c - a, h = Vector3.Cross(d, e2);
            float det = Vector3.Dot(e1, h);
            if (det > -1e-12f && det < 1e-12f) return false;
            float inv = 1f / det; Vector3 s = o - a;
            float u = inv * Vector3.Dot(s, h);
            if (u < -0.001f || u > 1.001f) return false;
            Vector3 q = Vector3.Cross(s, e1);
            float v = inv * Vector3.Dot(d, q);
            if (v < -0.001f || u + v > 1.002f) return false;
            t = inv * Vector3.Dot(e2, q);
            return t > 0f;
        }
    }

    /// <summary>Marks a wedding sock's own renderer (so nothing takes it for part of the body).</summary>
    public sealed class SockPart : MonoBehaviour { }
}
