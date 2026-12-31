using System;
using System.Collections.Generic;
using System.Linq;
using UniVRM10;
using UnityEngine;

namespace Together.Avatars
{
    /// <summary>
    /// A face that moves, on every model. Each thing a face does here (blink, the mouth opening to speak, happy, angry,
    /// sad, surprised, relaxed, the eyes looking to a side) is got by the best means the model has, in this order:
    ///   1. the model's own expression, when its file declares one (models made in VRoid Studio do);
    ///   2. a shape the model's mesh carries under a name that says what it is ("Blink", "SmileMiddle", "A"), which
    ///      many models have without declaring them;
    ///   3. made here from the model's own geometry (FaceRig), for models whose face is one fixed piece with no shapes
    ///      at all (Cappie's): the eye openings, the iris discs, the eyebrows and the mouth are found in the mesh and a
    ///      shape is built for each movement;
    ///   4. the face's own bones, for models rigged with them (a jaw, eyelids, eyebrows, mouth corners, found by name);
    ///   5. for speaking only, when no mouth of any kind was found (a face painted on a plain head): the chin drops.
    /// </summary>
    public class AvatarFace : MonoBehaviour
    {
        public static readonly string[] Keys = { "blink", "aa", "happy", "angry", "sad", "surprised", "relaxed", "lookleft", "lookright", "lookup", "lookdown" };

        class Bind { public SkinnedMeshRenderer smr; public int index; public float scale = 100f; }
        readonly Dictionary<string, List<Bind>> _binds = new Dictionary<string, List<Bind>>();
        readonly HashSet<string> _own = new HashSet<string>();      // what the model's own expressions do
        readonly Dictionary<string, float> _now = new Dictionary<string, float>();
        public string Report = "";
        // (for the measuring test) where a point of one iris is in the world right now, skinned by hand
        SkinnedMeshRenderer _probe; int _probeAt = -1;
        public bool Iris(out Vector3 world)
        {
            world = default;
            if (_probe == null || _probeAt < 0) return false;
            var mesh = _probe.sharedMesh; var bw = mesh.boneWeights[_probeAt]; var b = _probe.bones; var bind = mesh.bindposes; var v = mesh.vertices[_probeAt];
            Vector3 P(int i, float w) => w <= 0 || b[i] == null ? Vector3.zero : (b[i].localToWorldMatrix * bind[i]).MultiplyPoint3x4(v) * w;
            world = P(bw.boneIndex0, bw.weight0) + P(bw.boneIndex1, bw.weight1) + P(bw.boneIndex2, bw.weight2) + P(bw.boneIndex3, bw.weight3);

            return true;
        }

        /// <summary>This is moved here (not by the model's own expressions).</summary>
        public bool Moves(string key) => _binds.ContainsKey(key) || _boneBinds.ContainsKey(key);

        // face bones: each is put back where it rests and moved by what is asked, every frame
        class Driven { public Transform t; public Vector3 restPos, accPos; public Quaternion restRot; public Vector3 accTurn; }
        class BoneMove { public Driven d; public Vector3 slide; public Vector3 turn; }      // slide: in the bone's parent's space; turn: degrees about the bone's own axes
        readonly Dictionary<string, List<BoneMove>> _boneBinds = new Dictionary<string, List<BoneMove>>();
        readonly Dictionary<Transform, Driven> _driven = new Dictionary<Transform, Driven>();
        readonly Dictionary<string, float> _boneNow = new Dictionary<string, float>();

        void LateUpdate()
        {
            using var tookHere = Hitches.Took("faces");
            if (_driven.Count == 0) return;
            foreach (var d in _driven.Values) { d.accPos = Vector3.zero; d.accTurn = Vector3.zero; }
            foreach (var kv in _boneBinds)
            {
                if (!_boneNow.TryGetValue(kv.Key, out float w) || Mathf.Abs(w) < 0.001f) continue;
                foreach (var m in kv.Value) { m.d.accPos += m.slide * w; m.d.accTurn += m.turn * w; }
            }
            foreach (var d in _driven.Values)
            {
                if (d.t == null) continue;
                d.t.localPosition = d.restPos + d.accPos;
                d.t.localRotation = d.restRot * Quaternion.Euler(d.accTurn);
            }
        }

        Driven Drive(Transform t)
        {
            if (!_driven.TryGetValue(t, out var d)) _driven[t] = d = new Driven { t = t, restPos = t.localPosition, restRot = t.localRotation };
            return d;
        }

        /// <summary>The face's own bones, found by name under the head, for what is still not moving.</summary>
        void BonesTier(Transform root, Transform head, SkinnedMeshRenderer[] smrs, List<string> missing, List<string> notes)
        {
            // only bones that carry some of the mesh
            var carries = new Dictionary<Transform, int>();
            foreach (var s in smrs)
            {
                var bones = s.bones; var mesh = s.sharedMesh;
                if (bones == null || bones.Length == 0 || !mesh.isReadable) continue;
                foreach (var q in mesh.boneWeights)
                {
                    void Count(int i, float w) { if (w > 0.15f && i < bones.Length && bones[i] != null) { carries.TryGetValue(bones[i], out int n); carries[bones[i]] = n + 1; } }
                    Count(q.boneIndex0, q.weight0); Count(q.boneIndex1, q.weight1); Count(q.boneIndex2, q.weight2); Count(q.boneIndex3, q.weight3);
                }
            }
            var under = head.GetComponentsInChildren<Transform>(true).Where(t => t != head && carries.TryGetValue(t, out int n) && n >= 3)
                .Select(t => (t, n: Plain(t.name), at: root.InverseTransformPoint(t.position))).ToList();
            if (under.Count == 0) return;
            bool Has(string n, params string[] any) => any.Any(n.Contains);
            var jaw = under.Where(b => b.n.Contains("jaw") && !Has(b.n, "upper", "half", "end")).OrderByDescending(b => carries[b.t]).Select(b => b.t).FirstOrDefault();
            var lidsTop = under.Where(b => b.n.Contains("lid") && Has(b.n, "top", "upper", "up") && !Has(b.n, "bottom", "lower")).ToList();
            var lidsLow = under.Where(b => b.n.Contains("lid") && Has(b.n, "bottom", "lower", "low", "down")).ToList();
            var brows = under.Where(b => b.n.Contains("brow")).ToList();
            var corners = under.Where(b => b.n.Contains("mouth") && b.n.Contains("corner")).ToList();
            // a size to move by: the distance between the eyes (or what stands in for it)
            float io = 0.065f * root.lossyScale.x;
            if (lidsTop.Count >= 2) io = Mathf.Abs(lidsTop.Max(b => b.at.x) - lidsTop.Min(b => b.at.x));
            else if (brows.Count >= 2) io = Mathf.Abs(brows.Max(b => b.at.x) - brows.Min(b => b.at.x)) * 0.6f;
            float mid = lidsTop.Count >= 2 ? (lidsTop.Max(b => b.at.x) + lidsTop.Min(b => b.at.x)) / 2f : brows.Count >= 2 ? (brows.Max(b => b.at.x) + brows.Min(b => b.at.x)) / 2f : root.InverseTransformPoint(head.position).x;
            Vector3 InParent(Transform t, Vector3 modelVector) => t.parent.InverseTransformVector(root.TransformVector(modelVector));

            var moves = new Dictionary<string, List<BoneMove>>();
            void Add(string key, Transform t, Vector3 slideModel, Vector3 turn, float k)
            {
                if (!moves.TryGetValue(key, out var l)) moves[key] = l = new List<BoneMove>();
                l.Add(new BoneMove { d = Drive(t), slide = InParent(t, slideModel) * k, turn = turn * k });
            }
            void Blink(string key, float k)
            {
                foreach (var top in lidsTop)
                {
                    // down to its lower lid (the nearest one on its side); with no lower lid bone, down by what an eye's height usually is
                    var low = lidsLow.OrderBy(b => (b.at - top.at).sqrMagnitude).FirstOrDefault();
                    Vector3 down = low.t != null && (low.at - top.at).magnitude < io ? (low.at - top.at) * 0.9f : Vector3.down * io * 0.3f;
                    Add(key, top.t, down, Vector3.zero, k);
                }
            }
            void Jaw(string key, float k)
            {
                // the jaw turns about the line through the ears: found in the bone's own axes
                var axis = Quaternion.Inverse(jaw.rotation) * root.right;
                Add(key, jaw, Vector3.zero, axis.normalized * 15f, k);
            }
            void Brows(string key, float inner, float outer)
            {
                float reach = Mathf.Max(0.001f, brows.Max(b => Mathf.Abs(b.at.x - mid)));
                foreach (var b in brows)
                {
                    float t = Mathf.Abs(b.at.x - mid) / reach;      // 0 by the nose, 1 at the temple
                    Add(key, b.t, Vector3.up * io * Mathf.Lerp(inner, outer, t), Vector3.zero, 1f);
                }
            }
            void Corners(string key, float up, float outwards)
            {
                foreach (var c in corners) Add(key, c.t, Vector3.up * io * up + Vector3.right * Mathf.Sign(c.at.x - mid) * io * outwards, Vector3.zero, 1f);
            }
            foreach (var key in missing)
            {
                switch (key)
                {
                    case "blink": if (lidsTop.Count > 0) Blink(key, 1f); break;
                    case "aa": if (jaw != null) Jaw(key, 1f); break;
                    case "happy": if (corners.Count > 0) Corners(key, 0.16f, 0.08f); if (corners.Count > 0 && lidsTop.Count > 0) Blink(key, 0.12f); break;
                    case "angry": if (brows.Count > 0) Brows(key, -0.2f, 0.08f); if (corners.Count > 0) Corners(key, -0.08f, 0f); break;
                    case "sad": if (brows.Count > 0) Brows(key, 0.18f, -0.06f); if (corners.Count > 0) Corners(key, -0.12f, 0f); break;
                    case "surprised": if (brows.Count > 0) Brows(key, 0.22f, 0.2f); if (jaw != null) Jaw(key, 0.55f); break;
                    case "relaxed": if (lidsTop.Count > 0) Blink(key, 0.3f); if (corners.Count > 0) Corners(key, 0.07f, 0.03f); break;
                }
            }
            foreach (var kv in moves) _boneBinds[kv.Key] = kv.Value;
            if (moves.Count > 0)
                notes.Add($"by the face's own bones ({(jaw != null ? "a jaw, " : "")}{lidsTop.Count} upper lids, {brows.Count} brow bones, {corners.Count} mouth corners): " + string.Join(", ", moves.Keys.OrderBy(k => k)));
        }
        /// <summary>The model's own expressions do this.</summary>
        public bool OwnHas(string key) => _own.Contains(key);
        public bool CanLook => Moves("lookleft") && Moves("lookright");

        public void Set(string key, float weight)
        {
            weight = Mathf.Clamp(weight, -0.5f, 1.5f);
            if (_boneBinds.ContainsKey(key)) _boneNow[key] = weight;
            if (!_binds.TryGetValue(key, out var list)) return;
            if (_now.TryGetValue(key, out float was) && Mathf.Abs(was - weight) < 0.002f) return;
            _now[key] = weight;
            foreach (var b in list) if (b.smr != null) b.smr.SetBlendShapeWeight(b.index, weight * b.scale);
        }

        // names models give such shapes (compared without spaces, underscores or capitals)
        static readonly Dictionary<string, string[]> Named = new Dictionary<string, string[]>
        {
            ["blink"] = new[] { "blink", "eyesclosed", "eyeclose", "eyesclose", "eyeclosed", "fcleyeclose", "closeeyes", "まばたき" },
            ["aa"] = new[] { "a", "aa", "vaa", "vrcvaa", "moutha", "mouthopen", "jawopen", "あ" },
            ["happy"] = new[] { "happy", "joy", "smile", "smilemiddle", "fun", "fclalljoy", "笑い", "にこり" },
            ["angry"] = new[] { "angry", "anger", "eyesangry", "fclallangry", "怒り" },
            ["sad"] = new[] { "sad", "sorrow", "fclallsorrow", "悲しい", "困る" },
            ["surprised"] = new[] { "surprised", "surprise", "eyeswonder", "fclallsurprised", "びっくり" },
            ["relaxed"] = new[] { "relaxed", "relax", "cozyblink", "fclallfun" },
        };

        static string Plain(string s) => new string(s.ToLowerInvariant().Where(c => !char.IsWhiteSpace(c) && c != '_' && c != '.' && c != '-').ToArray());

        /// <summary>Works out how this model's face is to be moved. The model must be standing in its rest pose (as it
        /// has just loaded).</summary>
        public static AvatarFace Build(Vrm10Instance vrm, Transform head, bool eyesTurnOnBones = false)
        {
            var face = vrm.gameObject.AddComponent<AvatarFace>();
            var notes = new List<string>();
            try
            {
                // 1. what the model's own expressions do
                var ex = vrm.Vrm != null ? vrm.Vrm.Expression : null;
                if (ex != null)
                {
                    void Own(string key, VRM10Expression clip)
                    {
                        if (clip != null && ((clip.MorphTargetBindings != null && clip.MorphTargetBindings.Length > 0) || (clip.MaterialUVBindings != null && clip.MaterialUVBindings.Length > 0)))
                            face._own.Add(key);
                    }
                    Own("blink", ex.Blink); Own("aa", ex.Aa); Own("happy", ex.Happy); Own("angry", ex.Angry); Own("sad", ex.Sad);
                    Own("surprised", ex.Surprised); Own("relaxed", ex.Relaxed);
                    Own("lookleft", ex.LookLeft); Own("lookright", ex.LookRight); Own("lookup", ex.LookUp); Own("lookdown", ex.LookDown);
                }
                if (face._own.Count > 0) notes.Add("the model's own expressions: " + string.Join(", ", face._own.OrderBy(k => k)));

                // 2. shapes the mesh has under telling names
                var smrs = vrm.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(s => s.sharedMesh != null).ToArray();
                var byName = new List<string>();
                foreach (var kv in Named)
                {
                    if (face._own.Contains(kv.Key)) continue;
                    foreach (var want in kv.Value)
                    {
                        var found = new List<Bind>();
                        foreach (var s in smrs)
                            for (int i = 0; i < s.sharedMesh.blendShapeCount; i++)
                                if (Plain(s.sharedMesh.GetBlendShapeName(i)) == want) { found.Add(new Bind { smr = s, index = i }); break; }
                        if (found.Count == 0) continue;
                        face._binds[kv.Key] = found;
                        byName.Add($"{kv.Key} (\"{found[0].smr.sharedMesh.GetBlendShapeName(found[0].index)}\")");
                        break;
                    }
                }
                if (byName.Count > 0) notes.Add("shapes the mesh already had, by name: " + string.Join(", ", byName));

                // 3. made from the geometry, for whatever is still missing
                // (eyes that already turn on their own bones need no made looking)
                bool Wanted(string k) => !(eyesTurnOnBones && k.StartsWith("look"));
                if (eyesTurnOnBones) notes.Add("the eyes turn on their own bones");
                var missing = Keys.Where(k => Wanted(k) && !face._own.Contains(k) && !face._binds.ContainsKey(k)).ToList();
                // (eyes that already turn on bones, or by the model's own means, need no made looking)
                if (missing.Count > 0 && head != null)
                {
                    var made = FaceRig.Make(vrm.transform, head, smrs, missing, notes);
                    foreach (var kv in made)
                        face._binds[kv.Key] = kv.Value.Select(t => new Bind { smr = t.smr, index = t.index }).ToList();
                    if (made.Count > 0) notes.Add("made from the model's own geometry: " + string.Join(", ", made.Keys.OrderBy(k => k)));
                }
                // 4. the face's own bones
                missing = Keys.Where(k => Wanted(k) && !face._own.Contains(k) && !face._binds.ContainsKey(k)).ToList();
                if (missing.Count > 0 && head != null) face.BonesTier(vrm.transform, head, smrs, missing, notes);
                // 5. speaking, with no mouth of any kind: the chin
                if (head != null && !face._own.Contains("aa") && !face.Moves("aa"))
                {
                    var chin = FaceRig.Chin(vrm.transform, head, smrs, notes);
                    if (chin.Count > 0) face._binds["aa"] = chin.Select(t => new Bind { smr = t.smr, index = t.index }).ToList();
                }
                var none = Keys.Where(k => Wanted(k) && !face._own.Contains(k) && !face.Moves(k)).ToList();
                if (none.Count > 0) notes.Add("NOT moving on this model: " + string.Join(", ", none));
            }
            catch (Exception e)
            {
                notes.Add("failed: " + e.Message + " @ " + (e.StackTrace ?? "").Split('\n').FirstOrDefault());
            }
            face.Report = string.Join("; ", notes);
            face._probe = FaceRig.ProbeIn; face._probeAt = FaceRig.ProbeAt; FaceRig.ProbeIn = null; FaceRig.ProbeAt = -1;
            Debug.Log($"[Face] {vrm.gameObject.name}: {face.Report}");
            return face;
        }
    }

    /// <summary>
    /// Finds the parts of a face in a mesh that has no face shapes, and builds shapes for it. Everything is measured in
    /// the model's own space as it stands at rest (+z the way it faces, +y up, +x its right), and every size is counted
    /// against the head's own width or the iris's radius, so small and large heads both work.
    ///
    /// What it relies on, all usual for a modelled face:
    ///   - each iris is its own small flat round piece, one each side of the face, with its highlights lying on it;
    ///   - each eye's white is its own island (joined to nothing by its edges) lying behind the iris;
    ///   - the lids and lashes lie in front of the iris, round an opening;
    ///   - the mouth is a slit in the skin with a hollow behind it (skin that the lips hide from the front).
    /// Where one of these is not found, the movements that need it are left out (and said so in the log).
    /// </summary>
    public static class FaceRig
    {
        public struct Made { public SkinnedMeshRenderer smr; public int index; }

        class Eye
        {
            public int piece; public Vector3 c, n, a, b; public float r;
            public HashSet<int> content = new HashSet<int>(), bowl = new HashSet<int>();
            public float[] U, V, D;
            public bool ok; public float cell, half, u0, u1, hmax, top;
            public float[] us, lo, hi;
        }

        class Rig
        {
            public Vector3[] P, N; public int[] T;      // as given (points not yet joined)
            public int[] w; public Vector3[] W, WN; public int nw; public int[] wt;      // points in the same place joined
            public int[] piece; public Dictionary<int, List<int>> pieces = new Dictionary<int, List<int>>(); public int skin;
            public int[] isl; public Dictionary<int, List<int>> islands = new Dictionary<int, List<int>>(); public HashSet<int>[] wisl;
            public List<int>[] adj;
            public float wd;
            public List<Eye> eyes = new List<Eye>(); public bool okEyes, eyesFound, okMouth;
            public HashSet<int> cavity; public List<int> ring; public float mx, hw, zlip; public float[] slitCo;
            public Dictionary<int, string> inmouth = new Dictionary<int, string>();
            public string why = "";
            public float Slit(float x) { float t = x - mx; return slitCo[0] * t * t + slitCo[1] * t + slitCo[2]; }
        }

        static int Find(int[] par, int x) { while (par[x] != x) { par[x] = par[par[x]]; x = par[x]; } return x; }
        static float Smooth(float t) { t = Mathf.Clamp01(t); return t * t * (3 - 2 * t); }

        // ------------------------------------------------------------------ from the renderers

        // A face is looked for with the head as the shoulders say it faces; if nothing is found, once more from behind
        // (some models' head meshes are bound facing the other way from their skeleton).
        public static Dictionary<string, List<Made>> Make(Transform root, Transform head, SkinnedMeshRenderer[] smrs, List<string> wanted, List<string> notes)
        {
            var mine = new List<string>();
            var made = MakeFacing(root, head, smrs, wanted, mine, false, out bool found);
            if (!found)
            {
                var again = new List<string>();
                var back = MakeFacing(root, head, smrs, wanted, again, true, out bool foundBack);
                if (foundBack)
                {
                    made = back; mine = again; mine.Add("(its head's meshes face the other way from its skeleton)");
                    // left and right are the skeleton's, which is what the looking is worked out from
                    made.TryGetValue("lookleft", out var ll); made.TryGetValue("lookright", out var lr);
                    made.Remove("lookleft"); made.Remove("lookright");
                    if (lr != null) made["lookleft"] = lr;
                    if (ll != null) made["lookright"] = ll;
                }
            }
            notes.AddRange(mine);
            return made;
        }

        public static SkinnedMeshRenderer ProbeIn; public static int ProbeAt = -1;
        /// <summary>For a head with no mouth to be found (a face painted on): a shape that drops the chin, so speaking
        /// still shows.</summary>
        public static List<Made> Chin(Transform root, Transform head, SkinnedMeshRenderer[] smrs, List<string> notes)
        {
            var made = MakeFacing(root, head, smrs, new List<string> { "aa" }, notes, false, out _, true);
            return made.TryGetValue("aa", out var l) ? l : new List<Made>();
        }

        static Dictionary<string, List<Made>> MakeFacing(Transform root, Transform head, SkinnedMeshRenderer[] smrs, List<string> wanted, List<string> notes, bool fromBehind, out bool found, bool chinOnly = false)
        {
            found = false;
            var result = new Dictionary<string, List<Made>>();
            var rootInv = root.worldToLocalMatrix;
            // the model's own facing, from its shoulders (some models stand turned round inside their own space):
            // everything below is read with +x the model's left-to-right across the screen, +z out of the face, the middle of the face at x = 0
            {
                var an = root.GetComponentInChildren<Animator>();
                Transform la = an != null && an.isHuman ? an.GetBoneTransform(HumanBodyBones.LeftUpperArm) : null;
                Transform ra = an != null && an.isHuman ? an.GetBoneTransform(HumanBodyBones.RightUpperArm) : null;
                if (la != null && ra != null)
                {
                    Vector3 l = rootInv.MultiplyPoint3x4(la.position), r = rootInv.MultiplyPoint3x4(ra.position);
                    var across = r - l; across.y = 0;
                    if (across.sqrMagnitude > 1e-6f)
                    {
                        var fwd = Vector3.Cross(across.normalized, Vector3.up);
                        var turn = Quaternion.Inverse(Quaternion.LookRotation(fromBehind ? -fwd : fwd, Vector3.up));
                        var mid = turn * rootInv.MultiplyPoint3x4(head.position);
                        rootInv = Matrix4x4.TRS(new Vector3(-mid.x, 0, -mid.z), turn, Vector3.one) * rootInv;
                        if (AvatarBody.Measuring) Debug.Log($"[Face] {root.name}{(fromBehind ? " (from behind)" : "")}: stands turned {Quaternion.Angle(turn, Quaternion.identity):0} degrees in its own space, head at ({mid.x * 1000:0},{mid.z * 1000:0}) mm");
                    }
                }
            }
            // each mesh's points that hang on the head, in the model's space as it stands
            var parts = new List<(SkinnedMeshRenderer smr, int[] used, Vector3[] P, Vector3[] N, int[] T, Matrix4x4[] skin)>();
            foreach (var smr in smrs)
            {
                var mesh = smr.sharedMesh;
                if (mesh == null || !mesh.isReadable || smr.bones == null || smr.bones.Length == 0) continue;
                var bones = smr.bones; var binds = mesh.bindposes; var bw = mesh.boneWeights;
                if (bw == null || bw.Length != mesh.vertexCount || binds.Length != bones.Length) continue;
                var onHead = new bool[bones.Length]; var mats = new Matrix4x4[bones.Length];
                for (int i = 0; i < bones.Length; i++)
                {
                    onHead[i] = bones[i] != null && bones[i].IsChildOf(head);
                    mats[i] = bones[i] != null ? rootInv * bones[i].localToWorldMatrix * binds[i] : Matrix4x4.identity;
                }
                var vs = mesh.vertices; var ns = mesh.normals; var tris = mesh.triangles;
                if (ns == null || ns.Length != vs.Length) continue;
                var hw = new float[vs.Length];
                for (int i = 0; i < vs.Length; i++)
                {
                    var q = bw[i];
                    hw[i] = (onHead[q.boneIndex0] ? q.weight0 : 0) + (onHead[q.boneIndex1] ? q.weight1 : 0) + (onHead[q.boneIndex2] ? q.weight2 : 0) + (onHead[q.boneIndex3] ? q.weight3 : 0);
                }
                var remap = new int[vs.Length]; for (int i = 0; i < remap.Length; i++) remap[i] = -1;
                var used = new List<int>(); var T = new List<int>();
                for (int t = 0; t < tris.Length; t += 3)
                {
                    if (hw[tris[t]] <= 0.5f || hw[tris[t + 1]] <= 0.5f || hw[tris[t + 2]] <= 0.5f) continue;
                    for (int k = 0; k < 3; k++)
                    {
                        int v = tris[t + k];
                        if (remap[v] < 0) { remap[v] = used.Count; used.Add(v); }
                        T.Add(remap[v]);
                    }
                }
                if (used.Count < 60) continue;
                var P = new Vector3[used.Count]; var N = new Vector3[used.Count]; var skin = new Matrix4x4[used.Count];
                for (int i = 0; i < used.Count; i++)
                {
                    int v = used[i]; var q = bw[v];
                    var m = new Matrix4x4();
                    for (int e = 0; e < 16; e++)
                        m[e] = mats[q.boneIndex0][e] * q.weight0 + mats[q.boneIndex1][e] * q.weight1 + mats[q.boneIndex2][e] * q.weight2 + mats[q.boneIndex3][e] * q.weight3;
                    skin[i] = m; P[i] = m.MultiplyPoint3x4(vs[v]); N[i] = m.MultiplyVector(ns[v]).normalized;
                }
                parts.Add((smr, used.ToArray(), P, N, T.ToArray(), skin));
            }
            if (parts.Count == 0) { if (!chinOnly) notes.Add("no readable mesh hangs on the head"); return result; }
            if (chinOnly)
            {
                // the front of the head below where a mouth would be: the chin, lowest in the middle of the front
                float chinY = float.MaxValue, topY = float.MinValue, frontZ = float.MinValue;
                foreach (var p in parts) foreach (var q in p.P) { topY = Mathf.Max(topY, q.y); frontZ = Mathf.Max(frontZ, q.z); }
                float nearMid = 0.02f * root.lossyScale.x;
                foreach (var p in parts) foreach (var q in p.P) if (q.z > 0.3f * frontZ && Mathf.Abs(q.x) < nearMid) chinY = Mathf.Min(chinY, q.y);
                if (chinY == float.MaxValue || frontZ <= 0 || topY - chinY < 0.02f) return result;
                float tall = topY - chinY, mouthY = chinY + 0.17f * tall, zCut = 0.25f * frontZ;
                var list = new List<Made>();
                foreach (var p in parts)
                {
                    var mesh = p.smr.sharedMesh; var dv = new Vector3[mesh.vertexCount]; bool any = false;
                    for (int i = 0; i < p.used.Length; i++)
                    {
                        var q = p.P[i];
                        float w = Smooth((mouthY - q.y) / (0.08f * tall)) * Smooth((q.z - zCut) / (0.3f * frontZ));
                        if (w <= 0.001f) continue;
                        dv[p.used[i]] = p.skin[i].inverse.MultiplyVector(Vector3.down * 0.035f * tall * w); any = true;
                    }
                    if (!any) continue;
                    int at = mesh.GetBlendShapeIndex("tg_chin");
                    if (at < 0) { mesh.AddBlendShapeFrame("tg_chin", 100f, dv, null, null); at = mesh.blendShapeCount - 1; }
                    list.Add(new Made { smr = p.smr, index = at });
                    var m = p.smr.sharedMesh; p.smr.sharedMesh = null; p.smr.sharedMesh = m;
                }
                if (list.Count > 0) { result["aa"] = list; notes.Add("no mouth could be found (the face is painted on): speaking drops the chin"); }
                return result;
            }

            // the face: the mesh in which a pair of eyes is found with their openings; failing that eyes; failing that a mouth
            Rig best = null; int bestAt = -1, bestScore = 0;
            for (int i = 0; i < parts.Count; i++)
            {
                if (parts[i].P.Length < 150) continue;
                Rig rig;
                try { rig = Analyse(parts[i].P, parts[i].N, parts[i].T); }
                catch (Exception e) { notes.Add($"{parts[i].smr.name}: could not be read as a face ({e.Message})"); continue; }
                int score = (rig.okEyes ? 4 : 0) + (rig.okMouth ? 2 : 0) + (rig.eyesFound ? 1 : 0);
                if (AvatarBody.Measuring) Debug.Log($"[Face] looked at {parts[i].smr.name}: {parts[i].P.Length} points on the head, {rig.nw} once joined, {rig.pieces.Count} pieces (skin {rig.pieces[rig.skin].Count}), {rig.islands.Count} islands, {rig.wd * 1000:0} mm wide; iris pair {rig.eyesFound}, openings {rig.okEyes}, mouth {rig.okMouth}{rig.why}");
                if (score > bestScore) { bestScore = score; best = rig; bestAt = i; }
            }
            // a face made of several meshes (the skin in one, each eye in another): all of them read as one
            if (bestScore < 6 && parts.Count > 1)
            {
                var allP = new List<Vector3>(); var allN = new List<Vector3>(); var allT = new List<int>();
                foreach (var p in parts)
                {
                    int at = allP.Count;
                    allP.AddRange(p.P); allN.AddRange(p.N);
                    foreach (int t in p.T) allT.Add(at + t);
                }
                try
                {
                    var rig = Analyse(allP.ToArray(), allN.ToArray(), allT.ToArray());
                    int score = (rig.okEyes ? 4 : 0) + (rig.okMouth ? 2 : 0) + (rig.eyesFound ? 1 : 0);
                    if (AvatarBody.Measuring) Debug.Log($"[Face] looked at all {parts.Count} head meshes together: {rig.nw} points, {rig.pieces.Count} pieces; iris pair {rig.eyesFound}, openings {rig.okEyes}, mouth {rig.okMouth}{rig.why}");
                    if (score > bestScore) { bestScore = score; best = rig; bestAt = -1; }
                }
                catch (Exception e) { notes.Add($"the head's meshes together could not be read as a face ({e.Message})"); }
            }
            if (best == null) { notes.Add("no eyes and no mouth were found in the head's meshes"); return result; }
            found = true;
            string where = bestAt >= 0 ? parts[bestAt].smr.name : $"the head's {parts.Count} meshes taken together";
            if (best.eyesFound && bestAt >= 0)
                for (int i = 0; i < parts[bestAt].used.Length; i++)
                    if (best.piece[best.w[i]] == best.eyes[0].piece) { ProbeIn = parts[bestAt].smr; ProbeAt = parts[bestAt].used[i]; break; }
            {
                var said = new List<string>();
                if (best.okEyes) said.Add($"eyes with openings (iris {best.eyes[0].r * 1000:0.0} mm across the half, opening {(best.eyes[0].u1 - best.eyes[0].u0) * 1000:0.0} by {best.eyes[0].hmax * 1000:0.0} mm, {best.eyes[0].bowl.Count} points of white behind)");
                else if (best.eyesFound) said.Add("iris discs but no clear opening around them");
                else said.Add("no eyes");
                said.Add(best.okMouth ? $"a mouth {best.hw * 2000:0.0} mm wide with {best.cavity.Count} points inside ({string.Join(", ", best.inmouth.Values.OrderBy(x => x))})" : "no mouth");
                notes.Add($"in {where}: " + string.Join(", ", said));
            }

            // the movements, as how far each joined point goes
            var shapes = new Dictionary<string, Vector3[]>();
            Vector3[] Zero() => new Vector3[best.nw];
            Vector3[] Sum(params (Vector3[] d, float k)[] terms)
            {
                var o = Zero();
                foreach (var (d, k) in terms) if (d != null) for (int i = 0; i < o.Length; i++) o[i] += d[i] * k;
                return o;
            }
            Vector3[] blink = best.okEyes ? Blink(best) : null;
            Vector3[] jaw = best.okMouth ? Jaw(best) : null;
            Vector3[] smile = best.okMouth ? Corners(best, 0.18f, 0.25f, 0.08f) : null;
            bool brows = best.eyesFound;
            if (blink != null) shapes["blink"] = blink;
            if (jaw != null) shapes["aa"] = jaw;
            if (best.okEyes)
            {
                shapes["lookright"] = Look(best, 1, 0); shapes["lookleft"] = Look(best, -1, 0);
                shapes["lookup"] = Look(best, 0, 1); shapes["lookdown"] = Look(best, 0, -1);
            }
            if (smile != null || brows)
            {
                shapes["happy"] = Sum((smile, 1f), (blink, 0.12f), (brows ? Brows(best, 0.1f, 0.15f, 0) : null, 1f));
                shapes["angry"] = Sum((brows ? Brows(best, -0.45f, 0.2f, 0.1f) : null, 1f), (blink, 0.15f), (best.okMouth ? Corners(best, -0.03f, -0.12f, 0) : null, 1f));
                shapes["sad"] = Sum((brows ? Brows(best, 0.4f, -0.15f, 0) : null, 1f), (blink, 0.2f), (best.okMouth ? Corners(best, -0.05f, -0.2f, 0) : null, 1f));
                shapes["surprised"] = Sum((brows ? Brows(best, 0.5f, 0.45f, 0) : null, 1f), (jaw, 0.55f), (best.okMouth ? Corners(best, -0.12f, 0, 0) : null, 1f));
                shapes["relaxed"] = Sum((blink, 0.3f), (smile, 0.4f));
            }

            // onto the face's own mesh, and onto any mesh laid over it (a blush layer follows the skin it lies on)
            var lookup = new Dictionary<(long, long, long), int>();
            for (int i = 0; i < best.nw; i++) lookup[Key(best.W[i])] = i;
            foreach (var key in wanted)
            {
                if (!shapes.TryGetValue(key, out var d)) continue;
                float most = 0; foreach (var v in d) most = Mathf.Max(most, v.magnitude);
                if (most < 1e-6f) continue;
                var list = new List<Made>();
                for (int pi = 0; pi < parts.Count; pi++)
                {
                    var p = parts[pi];
                    int[] to;      // each of this part's points -> the joined point of the face it moves with (-1: none)
                    if (pi == bestAt) to = best.w;
                    else
                    {
                        to = new int[p.P.Length]; int hit = 0;
                        for (int i = 0; i < to.Length; i++) { to[i] = lookup.TryGetValue(Key(p.P[i]), out int k) ? k : -1; if (to[i] >= 0) hit++; }
                        if (bestAt >= 0 && hit < 0.6f * to.Length) continue;      // (hair, ears, hats: not laid on the face)
                    }
                    var mesh = p.smr.sharedMesh;
                    var dv = new Vector3[mesh.vertexCount]; bool any = false;
                    for (int i = 0; i < p.used.Length; i++)
                    {
                        if (to[i] < 0) continue;
                        var move = d[to[i]];
                        if (move.sqrMagnitude < 1e-12f) continue;
                        dv[p.used[i]] = p.skin[i].inverse.MultiplyVector(move); any = true;
                    }
                    if (!any) continue;
                    string name = "tg_" + key;
                    int at = mesh.GetBlendShapeIndex(name);
                    if (at < 0) { mesh.AddBlendShapeFrame(name, 100f, dv, null, null); at = mesh.blendShapeCount - 1; }
                    list.Add(new Made { smr = p.smr, index = at });
                }
                if (list.Count > 0) result[key] = list;
            }
            // (a renderer keeps its own list of shape weights: give it the mesh again so the new shapes are in it)
            foreach (var p in parts) { var m = p.smr.sharedMesh; p.smr.sharedMesh = null; p.smr.sharedMesh = m; }
            return result;
        }

        static (long, long, long) Key(Vector3 v) => ((long)Mathf.Round(v.x / 1e-5f), (long)Mathf.Round(v.y / 1e-5f), (long)Mathf.Round(v.z / 1e-5f));

        // ------------------------------------------------------------------ reading the mesh

        static Rig Analyse(Vector3[] P, Vector3[] N, int[] I)
        {
            var s = new Rig { P = P, N = N, T = I };
            float x0 = float.MaxValue, x1 = float.MinValue;
            foreach (var p in P) { x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x); }
            s.wd = x1 - x0;
            // points in the same place are one point
            var key = new Dictionary<(long, long, long), int>(); s.w = new int[P.Length];
            for (int i = 0; i < P.Length; i++)
            {
                var k = Key(P[i]);
                if (!key.TryGetValue(k, out int id)) { id = key.Count; key[k] = id; }
                s.w[i] = id;
            }
            s.nw = key.Count; s.W = new Vector3[s.nw]; s.WN = new Vector3[s.nw];
            for (int i = 0; i < P.Length; i++) { s.W[s.w[i]] = P[i]; s.WN[s.w[i]] += N[i]; }
            for (int i = 0; i < s.nw; i++) s.WN[i] = s.WN[i].sqrMagnitude > 1e-12f ? s.WN[i].normalized : Vector3.forward;
            var wt = new List<int>();
            for (int t = 0; t < I.Length; t += 3)
            {
                int a = s.w[I[t]], b = s.w[I[t + 1]], c = s.w[I[t + 2]];
                if (a == b || b == c || a == c) continue;
                wt.Add(a); wt.Add(b); wt.Add(c);
            }
            s.wt = wt.ToArray();
            // pieces: what is joined once points in the same place are one
            var par = new int[s.nw]; for (int i = 0; i < s.nw; i++) par[i] = i;
            s.adj = new List<int>[s.nw]; for (int i = 0; i < s.nw; i++) s.adj[i] = new List<int>(6);
            for (int t = 0; t < s.wt.Length; t += 3)
            {
                int a = Find(par, s.wt[t]); par[Find(par, s.wt[t + 1])] = a; par[Find(par, s.wt[t + 2])] = a;
                for (int k = 0; k < 3; k++) { int u = s.wt[t + k], v = s.wt[t + (k + 1) % 3]; if (!s.adj[u].Contains(v)) s.adj[u].Add(v); if (!s.adj[v].Contains(u)) s.adj[v].Add(u); }
            }
            s.piece = new int[s.nw];
            for (int i = 0; i < s.nw; i++) { int r = Find(par, i); s.piece[i] = r; if (!s.pieces.TryGetValue(r, out var l)) s.pieces[r] = l = new List<int>(); l.Add(i); }
            s.skin = s.pieces.OrderByDescending(kv => kv.Value.Count).First().Key;
            // islands: what is joined in the mesh as it was made (the face, each eye's white, the lashes, upper and lower teeth)
            var ip = new int[P.Length]; for (int i = 0; i < ip.Length; i++) ip[i] = i;
            for (int t = 0; t < I.Length; t += 3) { int a = Find(ip, I[t]); ip[Find(ip, I[t + 1])] = a; ip[Find(ip, I[t + 2])] = a; }
            s.isl = new int[P.Length]; s.wisl = new HashSet<int>[s.nw];
            for (int i = 0; i < s.nw; i++) s.wisl[i] = new HashSet<int>();
            for (int i = 0; i < P.Length; i++)
            {
                int r = Find(ip, i); s.isl[i] = r; if (!s.islands.TryGetValue(r, out var l)) s.islands[r] = l = new List<int>(); l.Add(i);
                s.wisl[s.w[i]].Add(r);
            }
            FindEyes(s);
            FindMouth(s);
            return s;
        }

        // ------------------------------------------------------------------ eyes

        static void FindEyes(Rig s)
        {
            var W = s.W; float zc = 0; foreach (var p in W) zc += p.z; zc /= s.nw;
            // which triangles belong to which piece (for a piece's facing)
            var pieceNormal = new Dictionary<int, Vector3>();
            for (int t = 0; t < s.wt.Length; t += 3)
            {
                int r = s.piece[s.wt[t]];
                var n = Vector3.Cross(W[s.wt[t + 1]] - W[s.wt[t]], W[s.wt[t + 2]] - W[s.wt[t]]);
                pieceNormal.TryGetValue(r, out var acc); pieceNormal[r] = acc + n;
            }
            var cands = new List<(int r, Vector3 c, Vector3 n, Vector3 ext)>();
            foreach (var kv in s.pieces)
            {
                int r = kv.Key; var vs = kv.Value;
                if (r == s.skin || vs.Count < 8 || vs.Count > 400) continue;
                Vector3 lo = W[vs[0]], hi = W[vs[0]], c = Vector3.zero;
                foreach (int i in vs) { lo = Vector3.Min(lo, W[i]); hi = Vector3.Max(hi, W[i]); c += W[i]; }
                c /= vs.Count; var ext = hi - lo;
                if (c.z < zc || ext.x < 0.06f * s.wd || ext.x > 0.28f * s.wd || ext.y < 0.06f * s.wd || ext.y > 0.28f * s.wd) continue;
                if (ext.y / ext.x < 0.6f || ext.y / ext.x > 1.6f || Mathf.Abs(c.x) < 0.3f * ext.x) continue;
                if (!pieceNormal.TryGetValue(r, out var n) || n.sqrMagnitude < 1e-16f) continue;
                n = n.normalized; if (n.z < 0) n = -n;
                float tlo = float.MaxValue, thi = float.MinValue;
                foreach (int i in vs) { float d = Vector3.Dot(W[i] - c, n); tlo = Mathf.Min(tlo, d); thi = Mathf.Max(thi, d); }
                if (Mathf.Abs(n.z) < 0.6f || thi - tlo > 0.3f * ext.x) continue;
                cands.Add((r, c, n, ext));
            }
            float bestArea = 0; (int r, Vector3 c, Vector3 n, Vector3 ext) ea = default, eb = default; bool got = false;
            foreach (var a in cands)
                foreach (var b in cands)
                {
                    if (a.c.x >= b.c.x) continue;
                    float ar = a.ext.x * a.ext.y;
                    if (Mathf.Abs(a.c.x + b.c.x) < 0.02f * s.wd && Mathf.Abs(a.c.y - b.c.y) < 0.015f * s.wd && Mathf.Abs(ar - b.ext.x * b.ext.y) < 0.2f * ar && ar > bestArea)
                    { bestArea = ar; ea = a; eb = b; got = true; }
                }
            if (!got) { s.why += $"; {cands.Count} round flat pieces but no matching pair: " + string.Join(" ", cands.Select(q => $"({q.c.x * 1000:0},{q.c.y * 1000:0},{q.c.z * 1000:0} {q.ext.x * 1000:0}x{q.ext.y * 1000:0})")); return; }
            s.eyesFound = true;
            foreach (var cand in new[] { ea, eb })
            {
                var e = new Eye { piece = cand.r, c = cand.c, n = cand.n, r = (cand.ext.x + cand.ext.y) / 4f };
                e.a = Vector3.Cross(Vector3.up, e.n).normalized; e.b = Vector3.Cross(e.n, e.a);
                e.U = new float[s.nw]; e.V = new float[s.nw]; e.D = new float[s.nw];
                for (int i = 0; i < s.nw; i++) { var q = W[i] - e.c; e.U[i] = Vector3.Dot(q, e.a); e.V[i] = Vector3.Dot(q, e.b); e.D[i] = Vector3.Dot(q, e.n); }
                // what is in the eye: small pieces lying on the iris, inside it (the iris, its pupil, its highlights)
                foreach (var kv in s.pieces)
                {
                    if (kv.Key == s.skin) continue;
                    bool all = true;
                    foreach (int i in kv.Value)
                        if (Mathf.Sqrt(e.U[i] * e.U[i] + e.V[i] * e.V[i]) >= 1.25f * e.r || Mathf.Abs(e.D[i]) >= 0.25f * e.r) { all = false; break; }
                    if (all) foreach (int i in kv.Value) e.content.Add(i);
                }
                // the eye's own white: an island lying behind the iris, no wider than the eye
                foreach (var kv in s.islands)
                {
                    var ws = new HashSet<int>(); foreach (int i in kv.Value) ws.Add(s.w[i]);
                    if (ws.Count < 8 || ws.Overlaps(e.content)) continue;
                    int inside = 0; float dsum = 0;
                    foreach (int i in ws) { if (Mathf.Sqrt(e.U[i] * e.U[i] + e.V[i] * e.V[i]) < 1.7f * e.r) inside++; dsum += e.D[i]; }
                    if (inside >= 0.9f * ws.Count && dsum / ws.Count < 0.06f * e.r)
                        foreach (int i in ws) if (s.wisl[i].Count == 1) e.bowl.Add(i);
                }
                Opening(s, e);
                e.top = e.ok ? e.hi.Max() : 0.75f * e.r;
                s.eyes.Add(e);
            }
            s.okEyes = s.eyes.All(e => e.ok);
        }

        /// <summary>The eye's opening as seen from straight in front of it: everything that is not the iris or the white is
        /// drawn onto a grid, and the hole left round the iris is the opening. For each place across it, where its
        /// lower and upper edges are.</summary>
        static void Opening(Rig s, Eye e)
        {
            float rad = e.r; e.cell = rad / 40f; e.half = 2.2f * rad;
            int G = (int)(2 * e.half / e.cell) + 1; var cov = new bool[G, G];      // [v, u]
            float d0 = 0.06f * rad;
            for (int t = 0; t < s.wt.Length; t += 3)
            {
                int i0 = s.wt[t], i1 = s.wt[t + 1], i2 = s.wt[t + 2];
                if (e.content.Contains(i0) || e.content.Contains(i1) || e.content.Contains(i2)) continue;
                float dmin = Mathf.Min(e.D[i0], Mathf.Min(e.D[i1], e.D[i2])), dmax = Mathf.Max(e.D[i0], Mathf.Max(e.D[i1], e.D[i2]));
                if (dmin < -2 * rad || dmax > 2 * rad) continue;      // (the back of the head is not in front of the eye)
                if (e.bowl.Count > 0) { if (e.bowl.Contains(i0) && e.bowl.Contains(i1) && e.bowl.Contains(i2)) continue; }
                else if (dmin < d0 && Mathf.Max(Rad(e, i0), Mathf.Max(Rad(e, i1), Rad(e, i2))) < 1.7f * rad) continue;
                float ux0 = (e.U[i0] + e.half) / e.cell, ux1 = (e.U[i1] + e.half) / e.cell, ux2 = (e.U[i2] + e.half) / e.cell;
                float vy0 = (e.V[i0] + e.half) / e.cell, vy1 = (e.V[i1] + e.half) / e.cell, vy2 = (e.V[i2] + e.half) / e.cell;
                int xa = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(ux0, Mathf.Min(ux1, ux2)))), xb = Mathf.Min(G - 1, Mathf.CeilToInt(Mathf.Max(ux0, Mathf.Max(ux1, ux2))));
                int ya = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(vy0, Mathf.Min(vy1, vy2)))), yb = Mathf.Min(G - 1, Mathf.CeilToInt(Mathf.Max(vy0, Mathf.Max(vy1, vy2))));
                for (int y = ya; y <= yb; y++)
                    for (int x = xa; x <= xb; x++)
                    {
                        float f0 = (ux1 - ux0) * (y - vy0) - (vy1 - vy0) * (x - ux0);
                        float f1 = (ux2 - ux1) * (y - vy1) - (vy2 - vy1) * (x - ux1);
                        float f2 = (ux0 - ux2) * (y - vy2) - (vy0 - vy2) * (x - ux2);
                        if ((f0 >= -0.5f && f1 >= -0.5f && f2 >= -0.5f) || (f0 <= 0.5f && f1 <= 0.5f && f2 <= 0.5f)) cov[y, x] = true;
                    }
            }
            int sy = -1, sx = (int)(e.half / e.cell);
            foreach (float dv in new[] { -0.3f, 0f, -0.6f, -0.15f, -0.45f })
            {
                int iv = (int)((dv * rad + e.half) / e.cell);
                if (!cov[iv, sx]) { sy = iv; break; }
            }
            if (sy < 0) return;
            var op = new bool[G, G]; var st = new Stack<(int, int)>(); st.Push((sy, sx)); int edge = 0, filled = 0;
            while (st.Count > 0)
            {
                var (y, x) = st.Pop();
                if (y < 0 || x < 0 || y >= G || x >= G) { edge++; continue; }
                if (op[y, x] || cov[y, x]) continue;
                op[y, x] = true; filled++;
                st.Push((y + 1, x)); st.Push((y - 1, x)); st.Push((y, x + 1)); st.Push((y, x - 1));
            }
            if (edge > 20 || filled > 0.6f * G * G) return;      // (it runs out of the eye: no closed opening here)
            var us = new List<float>(); var lo = new List<float>(); var hi = new List<float>();
            for (int x = 0; x < G; x++)
            {
                int a = -1, b = -1;
                for (int y = 0; y < G; y++) if (op[y, x]) { if (a < 0) a = y; b = y; }
                if (a < 0) continue;
                us.Add(x * e.cell - e.half); lo.Add(a * e.cell - e.half); hi.Add((b + 1) * e.cell - e.half);
            }
            if (us.Count < 8) return;
            e.us = us.ToArray(); e.lo = Blur(lo, 7); e.hi = Blur(hi, 7);
            e.u0 = e.us[0]; e.u1 = e.us[e.us.Length - 1]; e.hmax = 0;
            for (int i = 0; i < e.us.Length; i++) e.hmax = Mathf.Max(e.hmax, e.hi[i] - e.lo[i]);
            e.ok = true;
        }

        static float Rad(Eye e, int i) => Mathf.Sqrt(e.U[i] * e.U[i] + e.V[i] * e.V[i]);

        static float[] Blur(List<float> a, int k)
        {
            var o = new float[a.Count];
            for (int i = 0; i < o.Length; i++)
            {
                float sum = 0;
                for (int j = -k / 2; j <= k / 2; j++) sum += a[Mathf.Clamp(i + j, 0, a.Count - 1)];
                o[i] = sum / k;
            }
            return o;
        }

        /// <summary>The opening's lower and upper edge at a place across the eye; false outside it.</summary>
        static bool Edges(Eye e, float u, out float lo, out float hi)
        {
            lo = hi = 0;
            if (u < e.u0 || u > e.u1) return false;
            float f = (u - e.u0) / e.cell; int i = Mathf.Clamp((int)f, 0, e.us.Length - 2); float t = Mathf.Clamp01(f - i);
            lo = Mathf.Lerp(e.lo[i], e.lo[i + 1], t); hi = Mathf.Lerp(e.hi[i], e.hi[i + 1], t);
            return true;
        }

        /// <summary>Eyes shut: the upper lid and its lashes come straight down (in the eye's own plane, so they stay in front
        /// of the iris) until their lower edge meets the lower lid; the skin above stretches after them, less and less
        /// up to the brow. The iris, the white and the lower lid stay.</summary>
        static Vector3[] Blink(Rig s)
        {
            var d = new Vector3[s.nw];
            foreach (var e in s.eyes)
            {
                float band = 0.35f * e.r, fall = 1.3f * e.r, d0 = 0.06f * e.r;
                for (int i = 0; i < s.nw; i++)
                {
                    if (e.content.Contains(i) || e.bowl.Contains(i)) continue;
                    if (!Edges(e, e.U[i], out float lo, out float hi)) continue;
                    if (e.V[i] < (lo + hi) / 2) continue;
                    float w = 1f - Smooth((e.V[i] - (hi + band)) / fall);
                    if (e.bowl.Count == 0) w *= Mathf.Clamp01((e.D[i] - 0.5f * d0) / (0.5f * d0));
                    if (Mathf.Abs(e.D[i]) > 2 * e.r) continue;
                    d[i] -= e.b * (w * (hi - lo));
                }
            }
            return d;
        }

        /// <summary>The iris and what lies on it slide across the eye: as far as leaves some white showing.</summary>
        static Vector3[] Look(Rig s, float right, float up)
        {
            var d = new Vector3[s.nw];
            foreach (var e in s.eyes)
            {
                float travel = Mathf.Max(0.15f * e.r, 0.65f * ((e.u1 - e.u0) - 2 * e.r) / 2f);
                var v = e.a * (right * travel * Mathf.Sign(e.a.x)) + e.b * (up * travel * 0.5f);
                foreach (int i in e.content) d[i] = v;
            }
            return d;
        }

        /// <summary>Eyebrows: their inner ends up by 'inner' and their outer ends by 'outer' (in iris radii), and the inner
        /// ends towards the nose by 'towards'. An eyebrow made as its own piece is found; one that is painted is taken
        /// to be where one usually is. The skin under it moves with it, so painted ones move too.</summary>
        static Vector3[] Brows(Rig s, float inner, float outer, float towards)
        {
            var d = new Vector3[s.nw];
            foreach (var e in s.eyes)
            {
                float rad = e.r, top = e.top, vb = top + 0.9f * rad, ub = 0, L = 1.1f * rad; bool found = false;
                foreach (var kv in s.pieces)
                {
                    if (kv.Key == s.skin || e.content.Contains(kv.Value[0])) continue;
                    float umin = float.MaxValue, umax = float.MinValue, vmin = float.MaxValue, vmax = float.MinValue, dmin = float.MaxValue, um = 0, vm = 0;
                    foreach (int i in kv.Value)
                    {
                        umin = Mathf.Min(umin, e.U[i]); umax = Mathf.Max(umax, e.U[i]); vmin = Mathf.Min(vmin, e.V[i]); vmax = Mathf.Max(vmax, e.V[i]);
                        dmin = Mathf.Min(dmin, e.D[i]); um += e.U[i]; vm += e.V[i];
                    }
                    um /= kv.Value.Count; vm /= kv.Value.Count;
                    if (vm > top + 0.2f * rad && vm < top + 2.5f * rad && Mathf.Abs(um) < 2 * rad && dmin > 0 && umax - umin >= 2.5f * (vmax - vmin) && umax - umin > rad && (!found || vm > vb))
                    { vb = vm; ub = um; L = (umax - umin) / 2; found = true; }
                }
                float sgn = -Mathf.Sign(e.c.x);      // the +1 end is the end nearer the nose
                for (int i = 0; i < s.nw; i++)
                {
                    if (e.D[i] <= 0 || e.D[i] > 2.5f * rad || e.content.Contains(i)) continue;
                    float sx = (e.U[i] - ub) / L * sgn;
                    if (Mathf.Abs(sx) > 1.6f) continue;
                    float lin = Mathf.Clamp01((sx + 1) / 2), amt = outer + (inner - outer) * lin;
                    float ends = 1f - Smooth((Mathf.Abs(sx) - 1) / 0.6f);
                    float dv = (e.V[i] - vb) / (0.45f * rad);
                    float g = Mathf.Exp(-dv * dv) * ends;
                    if (g < 1e-4f) continue;
                    d[i] += e.b * (g * amt * rad) + e.a * (g * lin * towards * rad * sgn);
                }
            }
            return d;
        }

        // ------------------------------------------------------------------ mouth

        /// <summary>The mouth: skin that other skin hides from the front, across the middle of the face below the eyes, is
        /// the inside of the mouth; the skin round its edge is the lips, and where they meet is the line of the mouth.</summary>
        static void FindMouth(Rig s)
        {
            var W = s.W; var skin = s.pieces[s.skin];
            float ey, er;
            if (s.eyesFound) { ey = s.eyes.Min(e => e.c.y); er = s.eyes[0].r; }
            else { ey = 0; foreach (var p in W) ey += p.y; ey /= s.nw; er = 0.075f * s.wd; }
            float zc = 0; foreach (int i in skin) zc += W[i].z; zc /= skin.Count;
            var tris = new List<int>();
            for (int t = 0; t < s.wt.Length; t += 3)
            {
                if (s.piece[s.wt[t]] != s.skin) continue;
                bool ok = true;
                for (int k = 0; k < 3; k++) { var p = W[s.wt[t + k]]; if (Mathf.Abs(p.x) >= 0.3f * s.wd || p.y >= ey || p.z <= zc - 0.05f * s.wd) { ok = false; break; } }
                if (ok) tris.Add(t);
            }
            var hid = new HashSet<int>();
            foreach (int i in skin)
            {
                var p = W[i];
                if (Mathf.Abs(p.x) >= 0.25f * s.wd || p.y >= ey - er || p.z <= zc) continue;
                foreach (int t in tris)
                {
                    int ia = s.wt[t], ib = s.wt[t + 1], ic = s.wt[t + 2];
                    if (ia == i || ib == i || ic == i) continue;
                    Vector3 A = W[ia], B = W[ib], C = W[ic];
                    float d1 = (B.x - A.x) * (p.y - A.y) - (B.y - A.y) * (p.x - A.x), d2 = (C.x - B.x) * (p.y - B.y) - (C.y - B.y) * (p.x - B.x), d3 = (A.x - C.x) * (p.y - C.y) - (A.y - C.y) * (p.x - C.x);
                    if (!((d1 > 0 && d2 > 0 && d3 > 0) || (d1 < 0 && d2 < 0 && d3 < 0))) continue;
                    var n = Vector3.Cross(B - A, C - A);
                    if (Mathf.Abs(n.z) < 1e-12f) continue;
                    float z = A.z - ((p.x - A.x) * n.x + (p.y - A.y) * n.y) / n.z;
                    if (z > p.z + 0.0075f * s.wd) { hid.Add(i); break; }
                }
            }
            // the biggest hidden patch lying across the middle
            var seen = new HashSet<int>(); List<int> best = new List<int>();
            foreach (int i in hid)
            {
                if (seen.Contains(i)) continue;
                var cl = new List<int>(); var st = new Stack<int>(); st.Push(i);
                while (st.Count > 0)
                {
                    int x = st.Pop();
                    if (seen.Contains(x) || !hid.Contains(x)) continue;
                    seen.Add(x); cl.Add(x);
                    foreach (int nb in s.adj[x]) st.Push(nb);
                }
                float mxm = 0; foreach (int x in cl) mxm += W[x].x; mxm /= cl.Count;
                if (Mathf.Abs(mxm) < 0.02f * s.wd && cl.Count > best.Count) best = cl;
            }
            if (best.Count < 6) { s.why += $"; mouth: {hid.Count} hidden skin points, biggest patch across the middle {best.Count}"; return; }
            s.cavity = new HashSet<int>(best);
            s.ring = new List<int>();
            foreach (int i in skin) if (!s.cavity.Contains(i) && s.adj[i].Any(n => s.cavity.Contains(n))) s.ring.Add(i);
            if (s.ring.Count < 4) return;
            float xmin = float.MaxValue, xmax = float.MinValue, zmax = float.MinValue, xm = 0;
            foreach (int i in s.ring) { xmin = Mathf.Min(xmin, W[i].x); xmax = Mathf.Max(xmax, W[i].x); zmax = Mathf.Max(zmax, W[i].z); xm += W[i].x; }
            s.mx = xm / s.ring.Count; s.hw = (xmax - xmin) / 2; s.zlip = zmax;
            if (s.hw < 0.03f * s.wd || s.hw > 0.22f * s.wd) { s.why += $"; mouth: what was found is {s.hw * 2000:0} mm wide: not a mouth"; return; }
            // the line the lips meet along: a gentle curve through the ring (least squares, y = a t^2 + b t + c)
            double s0 = 0, s1 = 0, s2 = 0, s3 = 0, s4 = 0, t0 = 0, t1 = 0, t2 = 0;
            foreach (int i in s.ring)
            {
                double t = W[i].x - s.mx, y = W[i].y;
                s0 += 1; s1 += t; s2 += t * t; s3 += t * t * t; s4 += t * t * t * t; t0 += y; t1 += y * t; t2 += y * t * t;
            }
            var co = Solve3(new double[,] { { s4, s3, s2 }, { s3, s2, s1 }, { s2, s1, s0 } }, new[] { t2, t1, t0 });
            if (co == null) return;
            s.slitCo = new[] { (float)co[0], (float)co[1], (float)co[2] };
            // what else is in there: teeth and tongue
            foreach (var kv in s.pieces)
            {
                if (kv.Key == s.skin) continue;
                Vector3 lo = W[kv.Value[0]], hi = lo, c = Vector3.zero;
                foreach (int i in kv.Value) { lo = Vector3.Min(lo, W[i]); hi = Vector3.Max(hi, W[i]); c += W[i]; }
                c /= kv.Value.Count; var ext = hi - lo;
                if (Mathf.Abs(c.x - s.mx) < 1.2f * s.hw && Mathf.Abs(c.y - s.Slit(c.x)) < 1.2f * s.hw && c.z > s.zlip - 4 * s.hw && c.z < s.zlip && hi.z < s.zlip + 0.07f * s.hw)
                    s.inmouth[kv.Key] = ext.y < 0.5f * ext.z ? "tongue" : "teeth";
            }
            s.okMouth = true;
        }

        static double[] Solve3(double[,] m, double[] v)
        {
            int n = 3; var a = new double[n, n + 1];
            for (int i = 0; i < n; i++) { for (int j = 0; j < n; j++) a[i, j] = m[i, j]; a[i, n] = v[i]; }
            for (int c = 0; c < n; c++)
            {
                int p = c; for (int r = c + 1; r < n; r++) if (Math.Abs(a[r, c]) > Math.Abs(a[p, c])) p = r;
                if (Math.Abs(a[p, c]) < 1e-18) return null;
                for (int j = 0; j <= n; j++) { var tmp = a[c, j]; a[c, j] = a[p, j]; a[p, j] = tmp; }
                for (int r = 0; r < n; r++) { if (r == c) continue; double f = a[r, c] / a[c, c]; for (int j = c; j <= n; j++) a[r, j] -= f * a[c, j]; }
            }
            return new[] { a[0, n] / a[0, 0], a[1, n] / a[1, 1], a[2, n] / a[2, 2] };
        }

        /// <summary>The mouth wide open: the lower lip, the chin and the floor of the mouth swing down about where the jaw
        /// hinges, most in the middle and not at all at the corners; the lower teeth and the tongue go with them.</summary>
        static Vector3[] Jaw(Rig s)
        {
            var W = s.W; var d = new Vector3[s.nw]; float hw = s.hw;
            var w = new float[s.nw];
            for (int i = 0; i < s.nw; i++)
            {
                if (s.piece[i] != s.skin) continue;
                float x = W[i].x - s.mx, below = s.Slit(W[i].x) - W[i].y;
                bool incav = s.cavity.Contains(i), near = Mathf.Abs(below) < 0.1f * hw && Mathf.Abs(x) < hw * 1.05f;
                bool lower = incav || near ? s.WN[i].y > 0 : below > 0;
                if (!lower) continue;
                float ehw = incav ? hw : Mathf.Min(hw + 0.9f * Mathf.Max(below, 0), 2.6f * hw);
                float lat = Mathf.Clamp01(1 - (x / ehw) * (x / ehw));
                float down = 1 - Smooth((below - 2.2f * hw) / hw), back = 1 - Smooth(((s.zlip - W[i].z) - 2f * hw) / (1.5f * hw));
                w[i] = lat * down * back;
            }
            foreach (var kv in s.inmouth)
            {
                var vs = s.pieces[kv.Key];
                if (kv.Value == "tongue") { foreach (int i in vs) w[i] = 1; continue; }
                // lower teeth go with the jaw: by island where upper and lower are separate ones, else by height
                float ylo = float.MaxValue, yhi = float.MinValue; foreach (int i in vs) { ylo = Mathf.Min(ylo, W[i].y); yhi = Mathf.Max(yhi, W[i].y); }
                float mid = (ylo + yhi) / 2;
                var islandY = new Dictionary<int, float>();
                foreach (int i in vs)
                {
                    float cy = 0;
                    foreach (int r in s.wisl[i])
                    {
                        if (!islandY.TryGetValue(r, out float y)) { y = 0; foreach (int k in s.islands[r]) y += s.P[k].y; y /= s.islands[r].Count; islandY[r] = y; }
                        cy += y;
                    }
                    cy /= s.wisl[i].Count;
                    w[i] = cy < mid - 0.02f * hw ? 1 : 0;
                }
            }
            var pivot = new Vector3(s.mx, s.Slit(s.mx) + 1.3f * hw, s.zlip - 4.5f * hw);
            var lip = new Vector3(s.mx, s.Slit(s.mx), s.zlip) - pivot;
            float th = 0.45f * hw / lip.magnitude;
            Vector3 Turn(Vector3 q, float a) => new Vector3(q.x, q.y * Mathf.Cos(a) - q.z * Mathf.Sin(a), q.y * Mathf.Sin(a) + q.z * Mathf.Cos(a));
            if (Turn(lip, th).y > lip.y) th = -th;
            for (int i = 0; i < s.nw; i++)
            {
                if (w[i] <= 0) continue;
                var q = W[i] - pivot;
                d[i] = (Turn(q, th) - q) * w[i];
            }
            return d;
        }

        /// <summary>The corners of the mouth move (out, up, back, in half-widths of the mouth), taking the lips and cheek
        /// near them along, less with distance.</summary>
        static Vector3[] Corners(Rig s, float outw, float up, float back)
        {
            var W = s.W; var d = new Vector3[s.nw]; float hw = s.hw;
            var fixedPts = new HashSet<int>();
            foreach (var kv in s.inmouth) foreach (int i in s.pieces[kv.Key]) fixedPts.Add(i);
            foreach (int sg in new[] { -1, 1 })
            {
                float cx = s.mx + sg * hw; float z = 0; int n = 0;
                foreach (int i in s.ring) if (Mathf.Abs(W[i].x - cx) < 0.27f * hw) { z += W[i].z; n++; }
                var c = new Vector3(cx, s.Slit(cx), n > 0 ? z / n : s.zlip - 0.27f * hw);
                var move = new Vector3(sg * outw * hw, up * hw, -back * hw);
                for (int i = 0; i < s.nw; i++)
                {
                    if (fixedPts.Contains(i)) continue;
                    float dist = (W[i] - c).magnitude / (0.6f * hw);
                    if (dist > 3.2f) continue;
                    d[i] += move * Mathf.Exp(-dist * dist);
                }
            }
            return d;
        }
    }
}
