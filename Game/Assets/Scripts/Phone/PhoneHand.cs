using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Together.Avatars;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.Phone
{
    /// <summary>
    /// The hand I see holding my phone, through my own eyes: my own hand, sleeve and all, taken from my own body and closed round the phone as PhoneGrip works it out, one still thing together with it.
    /// It stands eight times as far from the eye and is eight times as big, which looks exactly the same: right before the eye, and far out on the map, the places of things are only known to half a
    /// millimeter, and there half a millimeter shows as shaking. Mirrors, cameras and friends go on seeing the phone and the arm of the body itself.
    /// </summary>
    public class PhoneHand
    {
        const float Far = 8f; const int Queue = 2490;      // (after all that is solid, before what can be seen through: PhoneFront.shader has cleared the way at 2480)
        static readonly HumanBodyBones[] Need =
        {
            HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, HumanBodyBones.RightIndexProximal, HumanBodyBones.RightIndexIntermediate, HumanBodyBones.RightIndexDistal, HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleIntermediate, HumanBodyBones.RightMiddleDistal,
            HumanBodyBones.RightRingProximal, HumanBodyBones.RightRingIntermediate, HumanBodyBones.RightRingDistal, HumanBodyBones.RightLittleProximal, HumanBodyBones.RightLittleIntermediate, HumanBodyBones.RightLittleDistal, HumanBodyBones.RightThumbProximal, HumanBodyBones.RightThumbIntermediate, HumanBodyBones.RightThumbDistal,
        };

        class Piece { public SkinnedMeshRenderer r; public Mesh mesh; public int[] own; public bool[] arm; public Matrix4x4 to; public BoneWeight[] w; public int[] use; public List<int[]> tris = new List<int[]>(); public bool some, rest; }
        class Hand { public List<Piece> pieces = new List<Piece>(); public Vector3 wrist, t, l, n; public PhoneGrip grip; }

        static AvatarBody _of; static PhoneGrip _grip; static int _count; static float _size, _lookAt; static bool _none;

        /// <summary>Every frame with a body: has it a grip worked out yet? (Once for each body, beside the game; again when it has another sleeve on.)</summary>
        public static void Ready(AvatarBody body, bool now = false)
        {
            if (body == null || !body.Split || body.Animator == null || !body.Animator.isHuman || !now && Time.unscaledTime < _lookAt) return; _lookAt = Time.unscaledTime + 2f; if (_of == body && (_none || !now)) { Take(body); return; }
            Hand h; try { h = Read(body); } catch (System.Exception e) { Debug.LogWarning("[Phone] no hand of this body to hold it with: " + e.Message); h = null; }
            bool other = _of != body; _of = body; _none = h == null; if (other) { _grip = null; body.grip = null; } if (h == null) return;
            int n = h.grip.points.Length; if (_grip != null && n == _count && Mathf.Abs(h.grip.size - _size) < 0.02f * _size) { Take(body); return; }
            _count = n; _size = h.grip.size; var g = _grip = h.grip; Task.Run(() => { try { g.Solve(); } catch (System.Exception e) { g.said = "failed: " + e.Message; } });
        }
        static void Take(AvatarBody body) { if (_grip != null && _grip.done && body.grip != _grip) { body.grip = _grip; Debug.Log("[Phone] the hand round it: " + _grip.said); } }

        static Hand Read(AvatarBody body)
        {
            var an = body.Animator; var need = Need.Select(b => an.GetBoneTransform(b)).ToArray(); var upper = an.GetBoneTransform(HumanBodyBones.RightUpperArm); if (upper == null || need.Any(t => t == null)) return null;
            var known = new Dictionary<Transform, int>(); for (int i = 0; i < need.Length; i++) known[need[i]] = i; int Own(Transform t) { if (t == null) return -1; if (known.TryGetValue(t, out int k)) return k; return known[t] = t == body.transform ? -1 : t == upper ? -2 : Own(t.parent); }      // (-2: the upper arm)
            var h = new Hand(); Piece best = null; int most = 0;
            foreach (var r in body.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var m = r.sharedMesh; if (!r.enabled || m == null || !m.isReadable || r.gameObject.layer == AvatarBody.OtherViewsLayer) continue; var bones = r.bones; var own = new int[bones.Length]; bool any = false; for (int i = 0; i < bones.Length; i++) { own[i] = Own(bones[i]); any |= own[i] != -1; } if (!any || m.bindposes.Length < bones.Length) continue;
                var p = new Piece { r = r, mesh = m, own = own, w = m.boneWeights }; if (p.w.Length != m.vertexCount) continue; h.pieces.Add(p); int have = need.Count(t => System.Array.IndexOf(bones, t) >= 0); if (have > most) { most = have; best = p; }
            }
            if (best == null || most < need.Length) return null;
            // the joints, as the model was made
            var bb = best.r.bones; var bind = best.mesh.bindposes; var at = need.Select(t => (Vector3)bind[System.Array.IndexOf(bb, t)].inverse.GetColumn(3)).ToArray();
            h.wrist = at[1]; h.l = (at[5] - at[1]).normalized; var across = at[2] - at[11]; h.t = Vector3.ProjectOnPlane(across, h.l).normalized; h.n = -Vector3.Cross(h.t, h.l); if (h.n.sqrMagnitude < 0.5f) return null;
            Vector3 In(Vector3 v) { v -= h.wrist; return new Vector3(Vector3.Dot(v, h.t), Vector3.Dot(v, h.l), Vector3.Dot(v, h.n)); }
            var g = h.grip = new PhoneGrip(); for (int i = 0; i < need.Length; i++) g.joints[i] = In(at[i]); g.size = body.PhoneSize * (at[5] - at[1]).magnitude / Mathf.Max(1e-5f, (need[5].position - need[1].position).magnitude);
            var pts = new List<Vector3>(); var bn = new List<int>(); var wt = new List<float>(); h.pieces.RemoveAll(p => !Sort(p, best, bb, bind)); foreach (var p in h.pieces) if (p.some) { var v = p.mesh.vertices; foreach (int i in p.use) { pts.Add(In(p.to.MultiplyPoint3x4(v[i]))); Four(p, i, bn, wt); } }
            if (pts.Count < 50) return null; g.points = pts.ToArray(); g.bone = bn.ToArray(); g.weight = wt.ToArray(); return h;
        }
        /// <summary>Which triangles of a part are forearm and hand (seen with the phone), which are the arm at all (not seen where the body has it).</summary>
        static bool Sort(Piece p, Piece best, Transform[] bb, Matrix4x4[] bind)
        {
            var bones = p.r.bones; int shared = -1, there = -1; for (int i = 0; i < bones.Length && shared < 0; i++) if (p.own[i] != -1 && bones[i] != null) { there = System.Array.IndexOf(bb, bones[i]); if (there >= 0) shared = i; } if (shared < 0) return false;
            p.to = bind[there].inverse * p.mesh.bindposes[shared]; int n = p.mesh.vertexCount; var low = new bool[n]; p.arm = new bool[n];
            for (int i = 0; i < n; i++) { var w = p.w[i]; float a = 0, b = 0; void Add(int k, float x) { if (x <= 0) return; int o = p.own[k]; if (o >= 0) a += x; if (o != -1) b += x; } Add(w.boneIndex0, w.weight0); Add(w.boneIndex1, w.weight1); Add(w.boneIndex2, w.weight2); Add(w.boneIndex3, w.weight3); low[i] = a > 0.5f; p.arm[i] = b > 0.5f; }
            var used = new bool[n]; bool arm = false; for (int s = 0; s < p.mesh.subMeshCount; s++) { var t = p.mesh.GetTriangles(s); var l = new List<int>(); for (int i = 0; i < t.Length; i += 3) { if (p.arm[t[i]] && p.arm[t[i + 1]] && p.arm[t[i + 2]]) arm = true; else p.rest = true; if (low[t[i]] && low[t[i + 1]] && low[t[i + 2]]) { l.Add(t[i]); l.Add(t[i + 1]); l.Add(t[i + 2]); used[t[i]] = used[t[i + 1]] = used[t[i + 2]] = true; } } p.tris.Add(l.ToArray()); p.some |= l.Count > 0; }
            p.use = Enumerable.Range(0, n).Where(i => used[i]).ToArray(); return arm;
        }
        static void Four(Piece p, int i, List<int> bn, List<float> wt)
        {
            var w = p.w[i]; var k = new[] { w.boneIndex0, w.boneIndex1, w.boneIndex2, w.boneIndex3 }; var x = new[] { w.weight0, w.weight1, w.weight2, w.weight3 }; float all = 0; for (int q = 0; q < 4; q++) if (x[q] > 0 && p.own[k[q]] >= 0) all += x[q]; else x[q] = 0;
            int first = System.Array.FindIndex(x, a => a > 0); if (first > 0) { x[0] = x[first]; k[0] = k[first]; x[first] = 0; } for (int q = 0; q < 4; q++) { bn.Add(x[q] > 0 ? p.own[k[q]] : 1); wt.Add(x[q] / Mathf.Max(1e-6f, all)); }
        }

        // ------------------------------------------------------------------ what is seen

        GameObject _root; readonly List<Object> _made = new List<Object>(); readonly List<(SkinnedMeshRenderer r, ShadowCastingMode was, GameObject stand)> _hid = new List<(SkinnedMeshRenderer, ShadowCastingMode, GameObject)>(); MeshRenderer[] _real; Camera _eye;
        public Transform Glass { get; private set; } public bool On => _root != null; public AvatarBody Body { get; private set; } PhoneGrip _shown;
        /// <summary>It holds the phone the way it should by now (else: show it anew).</summary>
        public bool Right(AvatarBody b) => On && Body == b && _shown == b.grip;

        /// <summary>The phone and my hand round it, before my eyes. False: this body has no such hand (yet).</summary>
        public bool Show(PhoneDevice phone, AvatarBody body, Transform glass, Camera eye)
        {
            Hide(); if (body == null || body.grip == null) return false; var h = Read(body); if (h == null) return false; var g = body.grip; Body = body; _shown = g; _eye = eye; var clear = Shader.Find("Together/PhoneFront") ?? Resources.Load<Shader>("Shaders/PhoneFront");
            _root = new GameObject("my phone, before my eyes"); var way = Make(new Material(clear) { name = "in front" }); _real = phone.GetComponentsInChildren<MeshRenderer>(true);
            foreach (var r in _real) { if (!r.TryGetComponent<MeshFilter>(out _)) continue; var go = Under(r.name, r.GetComponent<MeshFilter>().sharedMesh, r.sharedMaterials); go.transform.localPosition = r.transform.localPosition; go.transform.localRotation = r.transform.localRotation; if (r.transform == glass) Glass = go.transform; if (r.name == "Body" || r.name == "Camera bump" || r.name == "Power" || r.name == "Volume") { var c = Under("clear", r.GetComponent<MeshFilter>().sharedMesh, new[] { way }); c.transform.localPosition = go.transform.localPosition; c.transform.localRotation = go.transform.localRotation; } }
            foreach (var p in h.pieces)
            {
                if (p.some)
                {
                    var no = new int[p.mesh.vertexCount]; for (int i = 0; i < p.use.Length; i++) no[p.use[i]] = i; var v = p.mesh.vertices; var nn = p.mesh.normals; var tg = p.mesh.tangents; int c = p.use.Length; var v2 = new Vector3[c]; var n2 = new Vector3[c]; var t2 = new Vector4[c]; var bn = new List<int>(); var wt = new List<float>();
                    for (int i = 0; i < c; i++)
                    {
                        int q = p.use[i]; bn.Clear(); wt.Clear(); Four(p, q, bn, wt); var a = p.to.MultiplyPoint3x4(v[q]) - h.wrist; a = g.Put(new Vector3(Vector3.Dot(a, h.t), Vector3.Dot(a, h.l), Vector3.Dot(a, h.n)), bn[0], wt[0], bn[1], wt[1], bn[2], wt[2], bn[3], wt[3]); v2[i] = new Vector3(a.x, a.y, -a.z) / g.size;
                        Vector3 Way(Vector3 d) { d = p.to.MultiplyVector(d); d = new Vector3(Vector3.Dot(d, h.t), Vector3.Dot(d, h.l), Vector3.Dot(d, h.n)); var o = Vector3.zero; for (int k = 0; k < 4; k++) if (wt[k] > 0) o += wt[k] * (g.turn[bn[k]] * d); return new Vector3(o.x, o.y, -o.z).normalized; }
                        n2[i] = nn.Length > 0 ? Way(nn[q]) : Vector3.back; if (tg.Length > 0) { var o = Way(tg[q]); t2[i] = new Vector4(o.x, o.y, o.z, tg[q].w); }
                    }
                    var m = Make(new Mesh { name = "hand round the phone", indexFormat = IndexFormat.UInt32 }); m.vertices = v2; m.normals = n2; if (tg.Length > 0) m.tangents = t2; var uv = p.mesh.uv; if (uv.Length > 0) m.uv = p.use.Select(i => uv[i]).ToArray(); var col = p.mesh.colors; if (col.Length > 0) m.colors = p.use.Select(i => col[i]).ToArray();
                    m.subMeshCount = p.tris.Count; for (int s = 0; s < p.tris.Count; s++) m.SetTriangles(p.tris[s].Select(i => no[i]).ToArray(), s); m.RecalculateBounds();
                    var from = p.r.sharedMaterials; var mats = new Material[from.Length]; var clears = new Material[from.Length];
                    for (int s = 0; s < from.Length; s++)
                    {
                        if (from[s] == null) { clears[s] = way; continue; } var k = mats[s] = Make(new Material(from[s])); bool solid = k.renderQueue <= 2500; if (solid) k.renderQueue = Queue; if (k.HasProperty("_OutlineWidthMode") && k.HasProperty("_OutlineWidth") && Mathf.RoundToInt(k.GetFloat("_OutlineWidthMode")) == 1) k.SetFloat("_OutlineWidth", k.GetFloat("_OutlineWidth") * Far);      // (its drawn outline is counted in meters)
                        var u = clears[s] = Make(new Material(clear)); bool holes = from[s].IsKeywordEnabled("_ALPHATEST_ON") || !solid; if (holes && from[s].HasProperty("_MainTex")) { u.SetTexture("_MainTex", from[s].GetTexture("_MainTex")); u.SetTextureScale("_MainTex", from[s].GetTextureScale("_MainTex")); u.SetTextureOffset("_MainTex", from[s].GetTextureOffset("_MainTex")); u.SetFloat("_Cutoff", !solid ? 0.6f : from[s].HasProperty("_Cutoff") ? from[s].GetFloat("_Cutoff") : 0.5f); }
                    }
                    var hand = Under("hand", m, mats).GetComponent<MeshRenderer>(); if (p.r.HasPropertyBlock()) { var pb = new MaterialPropertyBlock(); p.r.GetPropertyBlock(pb); hand.SetPropertyBlock(pb); } Under("clear", m, clears);
                }
                // my body's own arm isn't drawn for my own eyes meanwhile (its shadow is)
                GameObject stand = null;
                if (p.rest)
                {
                    var m = Make(Object.Instantiate(p.mesh)); for (int s = 0; s < p.mesh.subMeshCount; s++) { var t = p.mesh.GetTriangles(s); var l = new List<int>(t.Length); for (int i = 0; i < t.Length; i += 3) if (!(p.arm[t[i]] && p.arm[t[i + 1]] && p.arm[t[i + 2]])) { l.Add(t[i]); l.Add(t[i + 1]); l.Add(t[i + 2]); } m.SetTriangles(l, s, false); }
                    stand = new GameObject("without its arm") { layer = AvatarBody.OwnEyesLayer }; stand.transform.SetParent(p.r.transform, false); var r = stand.AddComponent<SkinnedMeshRenderer>(); r.sharedMesh = m; r.bones = p.r.bones; r.rootBone = p.r.rootBone; r.localBounds = p.r.localBounds; r.updateWhenOffscreen = true; r.sharedMaterials = p.r.sharedMaterials; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = p.r.receiveShadows; r.lightProbeUsage = p.r.lightProbeUsage; r.probeAnchor = p.r.probeAnchor;
                    for (int i = 0; i < m.blendShapeCount; i++) r.SetBlendShapeWeight(i, p.r.GetBlendShapeWeight(i)); if (p.r.HasPropertyBlock()) { var pb = new MaterialPropertyBlock(); p.r.GetPropertyBlock(pb); r.SetPropertyBlock(pb); }
                }
                _hid.Add((p.r, p.r.shadowCastingMode, stand));
            }
            RenderPipelineManager.beginCameraRendering += Before; RenderPipelineManager.endCameraRendering += After; _open = false; return true;
        }
        T Make<T>(T o) where T : Object { _made.Add(o); return o; }
        GameObject Under(string name, Mesh m, Material[] mats)
        {
            var go = new GameObject(name) { layer = AvatarBody.OwnEyesLayer }; go.transform.SetParent(_root.transform, false); go.AddComponent<MeshFilter>().sharedMesh = m; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterials = mats; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.probeAnchor = _eye.transform; return go;
        }
        // (a mirror may be drawn in the midst of my own view: after it, mine goes on as it was)
        bool _open; void Before(ScriptableRenderContext _, Camera cam) { bool eyes = cam == _eye; if (eyes) _open = true; Mine(eyes); }
        void After(ScriptableRenderContext _, Camera cam) { if (cam == _eye) _open = false; Mine(_open); }
        void Mine(bool eyes)
        {
            foreach (var (r, was, _) in _hid) if (r != null) { if (was == ShadowCastingMode.Off) r.forceRenderingOff = eyes; else r.shadowCastingMode = eyes ? ShadowCastingMode.ShadowsOnly : was; } if (_real != null) foreach (var r in _real) if (r != null) r.forceRenderingOff = eyes;
        }
        /// <summary>Before the eye, where the phone is held.</summary>
        public void Place(Vector3 eye, Vector3 at, Quaternion rot, float size) { if (_root != null) { _root.transform.SetPositionAndRotation(eye + (at - eye) * Far, rot); _root.transform.localScale = Vector3.one * (size * Far); } }
        public void Hide()
        {
            if (_root == null) return; RenderPipelineManager.beginCameraRendering -= Before; RenderPipelineManager.endCameraRendering -= After; Mine(false); foreach (var q in _hid) if (q.stand != null) { q.stand.SetActive(false); Object.Destroy(q.stand); } _hid.Clear(); _real = null; _root.SetActive(false); Object.Destroy(_root); _root = null; Glass = null; Body = null; _shown = null; foreach (var o in _made) if (o != null) Object.Destroy(o); _made.Clear();
        }
    }
}
