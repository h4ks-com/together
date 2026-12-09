using System.Collections.Generic;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// Dresses a body in a jacket. The jacket was tailored on a standard fitting body; whoever wears it is another shape and
    /// has clothes on. So, once, when it goes on: the jacket is laid over the wearer as they stand at rest (each part of it
    /// brought to the matching part of them), then eased outwards wherever the wearer's own surface (skin, cardigan, bust,
    /// skirt) would come through it, the cloth round about going with it so it stays one smooth piece. Then it is hung
    /// straight on the wearer's own bones, so it moves exactly as they do. Nothing is stretched bone by bone.
    /// </summary>
    public class WornGarment : MonoBehaviour
    {
        static readonly (string name, HumanBodyBones bone, string child, HumanBodyBones bodyChild)[] Map =
        {
            ("Hips", HumanBodyBones.Hips, "Spine", HumanBodyBones.Spine),
            ("Spine", HumanBodyBones.Spine, "Chest", HumanBodyBones.Chest),
            ("Chest", HumanBodyBones.Chest, "Neck", HumanBodyBones.Neck),
            ("Neck", HumanBodyBones.Neck, null, HumanBodyBones.Head),
            ("LeftUpperArm", HumanBodyBones.LeftUpperArm, "LeftLowerArm", HumanBodyBones.LeftLowerArm),
            ("LeftLowerArm", HumanBodyBones.LeftLowerArm, null, HumanBodyBones.LeftHand),
            ("RightUpperArm", HumanBodyBones.RightUpperArm, "RightLowerArm", HumanBodyBones.RightLowerArm),
            ("RightLowerArm", HumanBodyBones.RightLowerArm, null, HumanBodyBones.RightHand),
        };
        const int Hips = 0, Spine = 1, Chest = 2, Neck = 3, LUA = 4, LLA = 5, RUA = 6, RLA = 7;
        const int Fields = 6;       // the body's surface is read in six parts: trunk, the four halves of the arms, and the neck

        // the fitting body's forearm against its upper arm (see Art/Jackets/fitting_body.json): a sleeve's forearm has no
        // bone after it to measure by
        const float FitUpperArm = 0.287f, FitLowerArm = 0.276f;

        /// <summary>What the last fitting found and did (tests read it).</summary>
        public string Sizing { get; private set; } = "";
        /// <summary>True once the jacket is on the wearer's own bones.</summary>
        public bool Dressed { get; private set; }
        /// <summary>Of the jacket's points, how many the wearer still comes through after fitting (at rest).</summary>
        public int Short { get; private set; }
        public int Points { get; private set; }

        // the jacket as it was cut (kept from the first fitting, so it can be fitted again to a changed body)
        class Cut
        {
            public SkinnedMeshRenderer smr; public Mesh original;
            public Vector3[] verts, normals; public BoneWeight[] weights; public int[] part;      // jacket bone -> Map index
        }
        List<Cut> _cuts;
        readonly Vector3[] _cutBone = new Vector3[8];
        readonly List<Mesh> _made = new List<Mesh>();

        void OnDestroy() { foreach (var m in _made) if (m != null) Destroy(m); }

        void Fail(string why)
        {
            Sizing = "not measured (" + why + ")"; Dressed = false;
            Debug.LogWarning($"[Jacket] {name} could not be fitted: {why}");
        }

        /// <summary>The jacket as cut, in its own space, standing at rest.</summary>
        bool Capture()
        {
            var cuts = new List<Cut>();
            var named = new Dictionary<string, int>();
            for (int m = 0; m < Map.Length; m++) named[Map[m].name] = m;
            var found = new bool[8];
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (named.TryGetValue(t.name, out int m)) { _cutBone[m] = transform.InverseTransformPoint(t.position); found[m] = true; }
            foreach (bool f in found) if (!f) return false;
            foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = smr.sharedMesh;
                if (mesh == null || !mesh.isReadable) return false;
                var vs = mesh.vertices; var ns = mesh.normals; var bw = mesh.boneWeights; var bind = mesh.bindposes; var rb = smr.bones;
                if (bw.Length != vs.Length || bind.Length != rb.Length || ns.Length != vs.Length) return false;
                var to = new Matrix4x4[rb.Length]; var part = new int[rb.Length];
                for (int k = 0; k < rb.Length; k++)
                {
                    part[k] = Chest;
                    if (rb[k] == null) { to[k] = transform.worldToLocalMatrix * smr.transform.localToWorldMatrix; continue; }
                    to[k] = transform.worldToLocalMatrix * rb[k].localToWorldMatrix * bind[k];
                    for (var t = rb[k]; t != null && t != transform; t = t.parent) if (named.TryGetValue(t.name, out int m)) { part[k] = m; break; }
                }
                var c = new Cut { smr = smr, original = mesh, verts = new Vector3[vs.Length], normals = new Vector3[vs.Length], weights = bw, part = part };
                for (int i = 0; i < vs.Length; i++)
                {
                    var w = bw[i]; Vector3 p = Vector3.zero, n = Vector3.zero;
                    void Add(int k, float wt) { if (wt <= 0f || k < 0 || k >= to.Length) return; p += to[k].MultiplyPoint3x4(vs[i]) * wt; n += to[k].MultiplyVector(ns[i]) * wt; }
                    Add(w.boneIndex0, w.weight0); Add(w.boneIndex1, w.weight1); Add(w.boneIndex2, w.weight2); Add(w.boneIndex3, w.weight3);
                    float sum = w.weight0 + w.weight1 + w.weight2 + w.weight3;
                    c.verts[i] = sum > 1e-5f ? p / sum : transform.InverseTransformPoint(smr.transform.TransformPoint(vs[i]));
                    c.normals[i] = n.normalized;
                }
                cuts.Add(c);
            }
            if (cuts.Count == 0) return false;
            _cuts = cuts;
            return true;
        }

        /// <summary>The wearer's surface read as a height round a line: for a trunk or an arm, how far out the outermost thing
        /// on them is, at each height and each way round; over the shoulders, how far out from the middle of the chest each
        /// way up and round.</summary>
        class Shell
        {
            public Vector3 origin, axis, e1, e2;
            public float h0, h1, margin;
            public bool dome;                   // above h1 the surface is read from one point (shoulders, neck)
            public Vector3[] line; public float[] lineH;        // the middle line by height (a spine bends); none: straight
            const int A = 64, C = 20; const float Bin = 0.015f;
            float[,] _round, _over, _top; int _h;
            // over the shoulders the surface is read a second way, as a height seen from above: a point under the top of a
            // shoulder is best lifted onto it, not sent out along it. (Not by the neck, which is read round itself.)
            public Vector3 avoid, avoidAxis; public float avoidR;
            // what lies out past the shoulder joints is the arms' to go round, not the trunk's to be pushed out along
            public Vector3 sideFrom, sideAxis; public float sideLimit;
            const float TopCell = 0.0125f;

            bool Top(Vector3 p, out float x, out float y, out float above)
            {
                var d = p - Centre(h1);
                above = Vector3.Dot(d, axis);
                x = Vector3.Dot(d, e1) / TopCell + A * 0.5f; y = Vector3.Dot(d, e2) / TopCell + A * 0.5f;
                return x >= 1f && y >= 1f && x < A - 1 && y < A - 1;
            }

            public void Open()
            {
                _h = Mathf.Max(2, Mathf.CeilToInt((EndRound - h0) / Bin));
                _round = new float[A, _h];
                if (dome) { _over = new float[A, C]; _top = new float[A, A]; }
            }

            Vector3 Centre(float h)
            {
                if (line == null) return origin + axis * h;
                if (h <= lineH[0]) return line[0] + axis * (h - lineH[0]);
                for (int i = 1; i < line.Length; i++)
                    if (h <= lineH[i]) { float t = (h - lineH[i - 1]) / Mathf.Max(1e-5f, lineH[i] - lineH[i - 1]); return Vector3.Lerp(line[i - 1], line[i], t); }
                int last = line.Length - 1;
                return line[last] + axis * (h - lineH[last]);
            }

            public float h2;                    // with a dome: how high the surface is still read round the line as well
            float EndRound => dome ? Mathf.Max(h1, h2) : h1;

            float Angle(Vector3 v)
            {
                float a = Mathf.Atan2(Vector3.Dot(v, e2), Vector3.Dot(v, e1)) / (Mathf.PI * 2f) * A;
                return a < 0f ? a + A : a;
            }

            bool Round(Vector3 p, out float a, out float b, out float r, out Vector3 dir)
            {
                float h = Vector3.Dot(p - origin, axis); a = b = r = 0f; dir = Vector3.zero;
                if (h < h0 || h > EndRound) return false;
                var v = p - Centre(h); v -= axis * Vector3.Dot(v, axis); r = v.magnitude;
                if (r < 1e-5f) return false;
                dir = v / r; b = (h - h0) / Bin; a = Angle(v);
                return true;
            }

            bool Over(Vector3 p, out float a, out float b, out float r, out Vector3 dir)
            {
                a = b = r = 0f; dir = Vector3.zero;
                if (!dome || Vector3.Dot(p - origin, axis) <= h1) return false;
                var v = p - Centre(h1); r = v.magnitude;
                if (r < 1e-5f) return false;
                dir = v / r; b = Mathf.Asin(Mathf.Clamp01(Vector3.Dot(dir, axis))) / (Mathf.PI * 0.5f) * C; a = Angle(v);
                return true;
            }

            bool High(Vector3 p) => dome && Vector3.Dot(p - origin, axis) > h1;
            bool ByNeck(Vector3 p)
            {
                if (avoidR <= 0f) return false;
                var d = p - avoid; float along = Vector3.Dot(d, avoidAxis);
                if (along < -0.02f) return false;       // (below where the neck begins it is back and chest, not neck)
                d -= avoidAxis * along;
                return d.magnitude < avoidR;
            }

            static void Put(float[,] g, float a, float b, float r)
            {
                int ia = Mathf.Clamp((int)a, 0, A - 1), ib = Mathf.Clamp((int)b, 0, g.GetLength(1) - 1);
                if (r > g[ia, ib]) g[ia, ib] = r;
            }

            public void Add(Vector3 p)
            {
                bool high = High(p), byNeck = high && ByNeck(p);
                bool aside = sideLimit > 0f && Mathf.Abs(Vector3.Dot(p - sideFrom, sideAxis)) > sideLimit;
                if (!aside && !byNeck && Round(p, out float a, out float b, out float r, out _)) Put(_round, a, b, r);
                if (!aside && Over(p, out a, out b, out r, out _)) Put(_over, a, b, r);
                if (high && !byNeck && Top(p, out float x, out float y, out float above) && above > _top[(int)x, (int)y]) _top[(int)x, (int)y] = above;
            }

            static float[,] Spread(float[,] g, bool onlyHoles)
            {
                int n = g.GetLength(1); var o = new float[A, n];
                for (int a = 0; a < A; a++) for (int b = 0; b < n; b++)
                    {
                        float best = g[a, b];
                        if (!(onlyHoles && best > 0f))
                            for (int da = -1; da <= 1; da++) for (int db = -1; db <= 1; db++)
                                {
                                    int bb = b + db; if (bb < 0 || bb >= n) continue;
                                    float v = g[(a + da + A) % A, bb]; if (v > best) best = v;
                                }
                        o[a, b] = best;
                    }
                return o;
            }

            public void Close()
            {
                _round = Spread(Spread(Spread(_round, true), true), false);
                if (_over != null) _over = Spread(Spread(Spread(_over, true), true), false);
                if (_top != null) _top = Spread(Spread(_top, true), false);
            }

            static float Read(float[,] g, float a, float b)
            {
                int n = g.GetLength(1);
                a -= 0.5f; b = Mathf.Clamp(b - 0.5f, 0f, n - 1f);
                int a0 = Mathf.FloorToInt(a), b0 = Mathf.Min((int)b, n - 1), b1 = Mathf.Min(b0 + 1, n - 1);
                float fa = a - a0, fb = b - b0;
                int x0 = (a0 % A + A) % A, x1 = (x0 + 1) % A;
                return Mathf.Lerp(Mathf.Lerp(g[x0, b0], g[x1, b0], fa), Mathf.Lerp(g[x0, b1], g[x1, b1], fa), fb);
            }

            /// <summary>How far short of clearing the wearer this point is (0: clear), and which way is out. Up by the
            /// shoulders there are three ways to ask (out level, out from the middle of the chest, up): clear by any is clear,
            /// and if by none, the shortest way out is taken.</summary>
            public float Need(Vector3 p, out Vector3 dir)
            {
                dir = Vector3.zero;
                bool high = High(p), byNeck = high && ByNeck(p);
                float best = -1f;
                if (!byNeck && Round(p, out float a, out float b, out float r, out var level))
                {
                    float s = Read(_round, a, b);
                    best = s > 0f ? Mathf.Max(0f, s + margin - r) : 0f; dir = level;
                }
                if (!high) return Mathf.Max(best, 0f);
                if (Over(p, out a, out b, out r, out var ray) && b <= C * 0.6f)
                {
                    float s = Read(_over, a, b);
                    float need = s > 0f ? Mathf.Max(0f, s + margin - r) : 0f;
                    if (best < 0f || need < best) { best = need; dir = ray; }
                }
                if (!byNeck && Top(p, out float x, out float y, out float above))
                {
                    float t = Read(_top, x + 0.5f, y + 0.5f);
                    float lift = t > 0f ? Mathf.Max(0f, t + margin - above) : 0f;
                    if (lift <= 0.05f && (best < 0f || lift < best)) { best = lift; dir = axis; }
                }
                // (cloth lying deep under a shoulder with no short way out is an inside layer, a lining or a folded hood: it
                // is left where it is, unseen, and only goes along with the cloth round it; sent out on its own account it
                // would come out as a wing)
                if (best > 0.07f) return 0f;
                return Mathf.Max(best, 0f);
            }
        }

        static string By(float[] most)
        {
            string s = "";
            for (int m = 0; m < 8; m++) s += $" {Map[m].name} {most[m] * 100f:0}";
            return s;
        }

        static long Key(Vector3 p, float cell)
        {
            long x = Mathf.FloorToInt(p.x / cell) + 1048576, y = Mathf.FloorToInt(p.y / cell) + 1048576, z = Mathf.FloorToInt(p.z / cell) + 1048576;
            return (x << 42) | (y << 21) | z;
        }

        /// <summary>Fits it to this body, whatever the body is doing just now (walking, sitting, turned any way): all of it is
        /// worked out on the body as it was made, at rest.</summary>
        public void Fit(Animator body)
        {
            float began = Time.realtimeSinceStartup;
            Dressed = false; Short = 0; Points = 0;
            if (body == null || !body.isHuman) { Fail("no body"); return; }
            if (_cuts == null && !Capture()) { Fail("the jacket's own model can't be read"); return; }

            // ---- the wearer at rest: where their bones were when their surface was made, and the surface itself ----
            var holder = body.GetComponentInParent<Together.Avatars.AvatarBody>();
            var top = holder != null ? holder.transform : body.transform;
            var rest = new Dictionary<Transform, Matrix4x4>();
            var stop = new HashSet<Transform>(); var field = new Dictionary<Transform, int>();
            foreach (var s in new[] { HumanBodyBones.Head, HumanBodyBones.LeftHand, HumanBodyBones.RightHand }) { var t = body.GetBoneTransform(s); if (t != null) stop.Add(t); }
            for (int m = LUA; m <= RLA; m++) { var t = body.GetBoneTransform(Map[m].bone); if (t != null) field[t] = m - 3; }
            { var t = body.GetBoneTransform(HumanBodyBones.Neck); if (t != null) field[t] = 5; }
            var surface = new List<Vector3>[Fields]; for (int f = 0; f < Fields; f++) surface[f] = new List<Vector3>();
            int unread = 0;
            foreach (var r in top.GetComponentsInChildren<SkinnedMeshRenderer>(false))
            {
                if (!r.enabled || r.GetComponentInParent<WornGarment>() != null) continue;
                var mesh = r.sharedMesh;
                if (mesh == null) continue;
                if (!mesh.isReadable) { unread++; continue; }
                var bind = mesh.bindposes; var rb = r.bones;
                if (bind.Length != rb.Length || rb.Length == 0) continue;
                // (every part of a body was made in one space, but that is not promised: each is brought into the first one's
                // by a bone they share)
                var into = Matrix4x4.identity;
                if (rest.Count > 0)
                    for (int k = 0; k < rb.Length; k++) if (rb[k] != null && rest.TryGetValue(rb[k], out var known)) { into = known * bind[k]; break; }
                var of = new int[rb.Length];
                for (int k = 0; k < rb.Length; k++)
                {
                    of[k] = -1;
                    if (rb[k] == null) continue;
                    if (!rest.ContainsKey(rb[k])) rest[rb[k]] = into * bind[k].inverse;
                    int f = 0;
                    for (var t = rb[k]; t != null && t != top; t = t.parent)
                    {
                        if (stop.Contains(t)) { f = -1; break; }
                        if (field.TryGetValue(t, out int arm)) { f = arm; break; }
                    }
                    of[k] = f;
                }
                var vs = mesh.vertices; var bw = mesh.boneWeights;
                if (bw.Length != vs.Length) continue;
                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                {
                    if (mesh.GetTopology(sub) != MeshTopology.Triangles) continue;
                    var tris = mesh.GetTriangles(sub);
                    for (int i = 0; i + 2 < tris.Length; i += 3)
                    {
                        int k = bw[tris[i]].boneIndex0;
                        if (k < 0 || k >= of.Length || of[k] < 0) continue;
                        Vector3 a = into.MultiplyPoint3x4(vs[tris[i]]), b = into.MultiplyPoint3x4(vs[tris[i + 1]]), c = into.MultiplyPoint3x4(vs[tris[i + 2]]);
                        float edge = Mathf.Max((b - a).magnitude, (c - a).magnitude, (c - b).magnitude);
                        int n = Mathf.Clamp(Mathf.CeilToInt(edge / 0.006f), 1, 16);
                        var list = surface[of[k]];
                        for (int u = 0; u <= n; u++) for (int v = 0; u + v <= n; v++)
                                list.Add(a + (b - a) * (u / (float)n) + (c - a) * (v / (float)n));
                    }
                }
            }
            if (surface[0].Count < 200) { Fail(unread > 0 ? "the wearer's model can't be read" : "the wearer has no surface to fit to"); return; }

            // where a bone of theirs was at rest (one that carries no surface is placed from the nearest one that does)
            bool At(Transform t, out Matrix4x4 m)
            {
                m = Matrix4x4.identity;
                if (t == null) return false;
                if (rest.TryGetValue(t, out m)) return true;
                for (var p = t.parent; p != null && p != top.parent; p = p.parent)
                    if (rest.TryGetValue(p, out var pm)) { m = pm * (p.worldToLocalMatrix * t.localToWorldMatrix); return true; }
                foreach (Transform c in t) if (rest.TryGetValue(c, out var cm)) { m = cm * (c.worldToLocalMatrix * t.localToWorldMatrix); return true; }
                return false;
            }
            var theirs = new Transform[8]; var at = new Matrix4x4[8]; var pos = new Vector3[8];
            for (int m = 0; m < 8; m++)
            {
                theirs[m] = body.GetBoneTransform(Map[m].bone);
                if (theirs[m] == null && m > 0 && m <= Neck) theirs[m] = theirs[m - 1];      // (a body need not have a chest or a neck)
                if (!At(theirs[m], out at[m])) { Fail("the wearer has no " + Map[m].name); return; }
                pos[m] = at[m].GetColumn(3);
            }
            Vector3 End(HumanBodyBones b, Vector3 otherwise) => At(body.GetBoneTransform(b), out var m) ? (Vector3)m.GetColumn(3) : otherwise;
            Vector3 head = End(HumanBodyBones.Head, pos[Neck] + (pos[Neck] - pos[Hips]) * 0.2f);
            Vector3 handL = End(HumanBodyBones.LeftHand, pos[LLA] + (pos[LLA] - pos[LUA])), handR = End(HumanBodyBones.RightHand, pos[RLA] + (pos[RLA] - pos[RUA]));

            // ---- the jacket laid over them: each part of it brought to the matching part of them ----
            Vector3 up = (pos[Neck] - pos[Hips]).normalized, across = pos[RUA] - pos[LUA];
            Vector3 cutUp = (_cutBone[Neck] - _cutBone[Hips]).normalized, cutAcross = _cutBone[RUA] - _cutBone[LUA];
            if (across.sqrMagnitude < 1e-6f || cutAcross.sqrMagnitude < 1e-6f) { Fail("no shoulders to go by"); return; }
            var facing = Quaternion.LookRotation(Vector3.Cross(across, up), up) * Quaternion.Inverse(Quaternion.LookRotation(Vector3.Cross(cutAcross, cutUp), cutUp));
            float size = across.magnitude / cutAcross.magnitude;        // by the shoulders
            float unit = (_cutBone[LLA] - _cutBone[LUA]).magnitude / FitUpperArm;
            var lay = new Matrix4x4[8]; var turnOf = new Quaternion[8];
            for (int m = 0; m < 8; m++)
            {
                Vector3 cutWay, way; float s = size;
                switch (m)
                {
                    // (a collar and a hood sit as the chest under them runs up to the neck: not as the neck itself leans, which would
                    // swing a hood into the back)
                    case Neck: cutWay = _cutBone[Neck] - _cutBone[Chest]; way = pos[Neck] - pos[Chest]; break;
                    case LLA: cutWay = _cutBone[LLA] - _cutBone[LUA]; way = handL - pos[LLA]; s = way.magnitude / (FitLowerArm * unit); break;
                    case RLA: cutWay = _cutBone[RLA] - _cutBone[RUA]; way = handR - pos[RLA]; s = way.magnitude / (FitLowerArm * unit); break;
                    default:
                        int child = m == Hips ? Spine : m == Spine ? Chest : m == Chest ? Neck : m + 1;
                        cutWay = _cutBone[child] - _cutBone[m]; way = pos[child] - pos[m];
                        if (m >= LUA && cutWay.sqrMagnitude > 1e-8f) s = way.magnitude / cutWay.magnitude;
                        break;
                }
                var turn = facing;
                if (cutWay.sqrMagnitude > 1e-8f && way.sqrMagnitude > 1e-8f) turn = Quaternion.FromToRotation(facing * cutWay, way) * facing;
                turnOf[m] = turn;
                lay[m] = Matrix4x4.TRS(pos[m], turn, Vector3.one * Mathf.Max(0.01f, s)) * Matrix4x4.Translate(-_cutBone[m]);
            }

            // ---- their surface, read round the trunk and round each half of each arm ----
            float build = across.magnitude / 0.34f;
            var e1 = Vector3.Cross(across, up).normalized; var e2 = Vector3.Cross(up, e1);
            var shells = new Shell[Fields];
            {
                var pts = new List<(float h, Vector3 p)>();
                foreach (var p in new[] { pos[Hips], pos[Spine], pos[Chest], pos[Neck], head }) pts.Add((Vector3.Dot(p - pos[Hips], up), p));
                pts.Sort((x, y) => x.h.CompareTo(y.h));
                var line = new List<Vector3>(); var lineH = new List<float>();
                foreach (var (h, p) in pts) if (lineH.Count == 0 || h > lineH[lineH.Count - 1] + 0.005f) { line.Add(p); lineH.Add(h); }
                float shoulders = Mathf.Min(Vector3.Dot(pos[LUA] - pos[Hips], up), Vector3.Dot(pos[RUA] - pos[Hips], up));
                shells[0] = new Shell { h2 = Vector3.Dot(pos[Neck] - pos[Hips], up) + 0.03f * build, sideFrom = (pos[LUA] + pos[RUA]) * 0.5f, sideAxis = across.normalized, sideLimit = across.magnitude * 0.5f - 0.01f * build, avoid = pos[Neck], avoidAxis = (head - pos[Neck]).normalized, avoidR = 0.085f * build, origin = pos[Hips], axis = up, e1 = e1, e2 = e2, h0 = -0.8f * build, h1 = shoulders - 0.05f * build, dome = true, margin = 0.014f * build, line = line.ToArray(), lineH = lineH.ToArray() };
            }
            Shell Arm(Vector3 from, Vector3 to)
            {
                var ax = (to - from).normalized; var a1 = Vector3.Cross(ax, Mathf.Abs(Vector3.Dot(ax, up)) < 0.9f ? up : e1).normalized;
                return new Shell { origin = from, axis = ax, e1 = a1, e2 = Vector3.Cross(ax, a1), h0 = 0.015f * build, h1 = (to - from).magnitude + 0.03f * build, margin = 0.010f * build };
            }
            shells[1] = Arm(pos[LUA], pos[LLA]); shells[2] = Arm(pos[LLA], handL); shells[3] = Arm(pos[RUA], pos[RLA]); shells[4] = Arm(pos[RLA], handR);
            // (the neck is read on its own, round its own line: read from the chest it is a tall thin thing straight overhead,
            // and a collar would be sent up it)
            shells[5] = Arm(pos[Neck], head); shells[5].h0 = 0f; shells[5].h1 = (head - pos[Neck]).magnitude; shells[5].margin = 0.008f * build;
            // (and whatever of the trunk stands up beside the neck, a shirt's collar, is read with it)
            Vector3 mid = (pos[LUA] + pos[RUA]) * 0.5f, side = across.normalized; float joint = across.magnitude * 0.5f - 0.01f * build;
            for (int f = 0; f < Fields; f++) { shells[f].Open(); foreach (var p in surface[f]) shells[f].Add(p);
                if (f == 1 || f == 3) foreach (var p in surface[0]) { float x = Vector3.Dot(p - mid, side); if (!(f == 1 ? x < -joint : x > joint)) continue; var d = p - shells[f].origin; d -= shells[f].axis * Vector3.Dot(d, shells[f].axis); if (d.magnitude < 0.075f * build) shells[f].Add(p); } if (f == 5) { float near = 0.085f * build; var nk = (head - pos[Neck]).normalized; foreach (var p in surface[0]) { var d = p - pos[Neck]; d -= nk * Vector3.Dot(d, nk); if (d.magnitude < near) shells[f].Add(p); } } shells[f].Close(); }

            // ---- every point of the jacket: laid over, then eased out until it clears ----
            const float Cell = 0.025f, Reach = 0.06f, Most = 0.14f;
            float pushed = 0f, most = 0f; int moved = 0, far = 0; var mostBy = new float[8]; string where = "";
            var bindposes = new Matrix4x4[8];
            for (int m = 0; m < 8; m++) bindposes[m] = at[m].inverse;
            foreach (var cut in _cuts)
            {
                int n = cut.verts.Length; Points += n;
                var p = new Vector3[n]; var nrm = new Vector3[n]; var share = new float[n * Fields]; var weights = new BoneWeight[n];
                for (int i = 0; i < n; i++)
                {
                    var w = cut.weights[i];
                    var acc = new float[8];
                    void Add(int k, float wt) { if (wt > 0f) acc[k >= 0 && k < cut.part.Length ? cut.part[k] : Chest] += wt; }
                    Add(w.boneIndex0, w.weight0); Add(w.boneIndex1, w.weight1); Add(w.boneIndex2, w.weight2); Add(w.boneIndex3, w.weight3);
                    float sum = 0f; for (int m = 0; m < 8; m++) sum += acc[m];
                    if (sum < 1e-5f) { acc[Chest] = 1f; sum = 1f; }
                    Vector3 q = Vector3.zero, qn = Vector3.zero;
                    for (int m = 0; m < 8; m++)
                    {
                        if (acc[m] <= 0f) continue;
                        acc[m] /= sum;
                        q += lay[m].MultiplyPoint3x4(cut.verts[i]) * acc[m];
                        qn += (turnOf[m] * cut.normals[i]) * acc[m];
                        share[i * Fields + (m <= Neck ? 0 : m - 3)] += acc[m];
                        if (m <= Neck) share[i * Fields + 5] += acc[m];      // what is up by the neck clears the shoulders and the neck both
                    }
                    p[i] = q; nrm[i] = qn.normalized;
                    // (cloth of the jacket's body that lies out past a shoulder joint goes round the arm there too)
                    { float x = Vector3.Dot(q - mid, side); if (x < -joint) share[i * Fields + 1] += share[i * Fields]; else if (x > joint) share[i * Fields + 3] += share[i * Fields]; }
                    // (the four strongest of them, for the cloth to hang by)
                    var bw = new BoneWeight(); float kept = 0f;
                    for (int slot = 0; slot < 4; slot++)
                    {
                        int best = -1; for (int m = 0; m < 8; m++) if (acc[m] > 0f && (best < 0 || acc[m] > acc[best])) best = m;
                        if (best < 0) break;
                        float wt = acc[best]; acc[best] = 0f; kept += wt;
                        if (slot == 0) { bw.boneIndex0 = best; bw.weight0 = wt; } else if (slot == 1) { bw.boneIndex1 = best; bw.weight1 = wt; }
                        else if (slot == 2) { bw.boneIndex2 = best; bw.weight2 = wt; } else { bw.boneIndex3 = best; bw.weight3 = wt; }
                    }
                    if (kept > 0f) { bw.weight0 /= kept; bw.weight1 /= kept; bw.weight2 /= kept; bw.weight3 /= kept; }
                    weights[i] = bw;
                }
                var laid = (Vector3[])p.Clone();
                var need = new float[n]; var dirs = new Vector3[n * Fields]; var step = new Vector3[n];
                var vox = new Dictionary<long, float>();
                for (int pass = 0; pass < 6; pass++)
                {
                    System.Array.Clear(step, 0, n);
                    for (int f = 0; f < Fields; f++)
                    {
                        vox.Clear();
                        for (int i = 0; i < n; i++)
                        {
                            need[i] = 0f;
                            if (share[i * Fields + f] < 0.02f) continue;
                            need[i] = shells[f].Need(p[i], out dirs[i * Fields + f]);
                            if (need[i] <= 0f) continue;
                            long key = Key(p[i], Cell);
                            if (!vox.TryGetValue(key, out float had) || need[i] > had) vox[key] = need[i];
                        }
                        if (vox.Count == 0) continue;
                        // (the cloth round a point that must move goes with it, less the further off it is: a lining stays
                        // inside its shell, a pocket stays on its front, and nothing is left as a dent or a spike)
                        for (int i = 0; i < n; i++)
                        {
                            float sh = share[i * Fields + f];
                            if (sh < 0.02f || dirs[i * Fields + f] == Vector3.zero) continue;
                            float best = need[i];
                            int cx = Mathf.FloorToInt(p[i].x / Cell), cy = Mathf.FloorToInt(p[i].y / Cell), cz = Mathf.FloorToInt(p[i].z / Cell);
                            for (int dx = -2; dx <= 2; dx++) for (int dy = -2; dy <= 2; dy++) for (int dz = -2; dz <= 2; dz++)
                                    {
                                        long key = ((long)(cx + dx + 1048576) << 42) | ((long)(cy + dy + 1048576) << 21) | (long)(cz + dz + 1048576);
                                        if (!vox.TryGetValue(key, out float v) || v <= best) continue;
                                        var centre = new Vector3((cx + dx + 0.5f) * Cell, (cy + dy + 0.5f) * Cell, (cz + dz + 0.5f) * Cell);
                                        float off = (centre - p[i]).magnitude / Reach;
                                        if (off >= 1f) continue;
                                        float got = v * (1f - off * off);
                                        if (got > best) best = got;
                                    }
                            if (best > 0f) step[i] += dirs[i * Fields + f] * (best * sh);
                        }
                    }
                    bool any = false;
                    for (int i = 0; i < n; i++)
                    {
                        if (step[i] == Vector3.zero) continue;
                        var gone = p[i] + step[i] - laid[i];
                        if (gone.magnitude > Most * build) gone = gone.normalized * Most * build;
                        p[i] = laid[i] + gone; any = true;
                    }
                    if (!any) break;
                }
                for (int i = 0; i < n; i++)
                {
                    float d = (p[i] - laid[i]).magnitude;
                    if (d > 0.001f) { moved++; pushed += d; if (d > most) { most = d; var rel = laid[i] - pos[Hips]; where = $"{Vector3.Dot(rel, up) / Vector3.Dot(pos[Neck] - pos[Hips], up) * 100f:0}% of the way from hips to neck, {Vector3.Dot(rel, e1) * 100f:0} cm to the front, {Vector3.Dot(rel, across.normalized) * 100f:0} cm to the right, moved {Vector3.Dot(p[i] - laid[i], up) * 100f:0} up {Vector3.Dot(p[i] - laid[i], e1) * 100f:0} front"; } if (d > 0.07f * build) far++; int by = weights[i].boneIndex0; if (d > mostBy[by]) mostBy[by] = d; }
                    float left = 0f;
                    for (int f = 0; f < Fields; f++) if (share[i * Fields + f] >= 0.02f) left += shells[f].Need(p[i], out _) * share[i * Fields + f];
                    if (left > 0.006f * build) Short++;
                }

                // ---- and hung on the wearer's own bones ----
                var mesh = Instantiate(cut.original);
                mesh.name = cut.original.name + " (fitted)";
                mesh.ClearBlendShapes();
                mesh.vertices = p; mesh.normals = nrm; mesh.boneWeights = weights; mesh.bindposes = bindposes;
                mesh.RecalculateBounds();
                _made.Add(mesh);
                var old = cut.smr.sharedMesh;
                cut.smr.sharedMesh = mesh;
                cut.smr.bones = theirs;
                cut.smr.rootBone = theirs[Hips];
                cut.smr.updateWhenOffscreen = true;
                if (old != null && old != cut.original && _made.Remove(old)) Destroy(old);
            }
            Dressed = true;
            float ms = (Time.realtimeSinceStartup - began) * 1000f;
            Sizing = $"{Points} points laid at x{size:0.00} by the shoulders; {moved} eased out, {(moved > 0 ? pushed / moved * 100f : 0f):0.0} cm on average, {most * 100f:0.0} cm at most ({far} over 7 cm; most by part:{By(mostBy)}; the most: {where}); the wearer still comes through at {Short}; surface read: trunk {surface[0].Count}, arms {surface[1].Count}/{surface[2].Count}/{surface[3].Count}/{surface[4].Count}{(unread > 0 ? $", {unread} part(s) of the wearer unreadable" : "")}; {ms:0} ms";
            Debug.Log($"[Jacket] {name} fitted: {Sizing}");
        }
    }
}
