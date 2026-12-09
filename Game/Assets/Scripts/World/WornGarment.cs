using System.Collections.Generic;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// Fits a jacket's small skeleton to an avatar's humanoid bones and keeps it there. The jacket was tailored on a
    /// standard fitting body, so each bone is moved, turned and scaled to the matching bone of whoever wears it.
    /// </summary>
    public class WornGarment : MonoBehaviour
    {
        struct Link
        {
            public Transform garment, body;
            public Quaternion offset;       // garment rotation relative to the body bone, captured at fitting
            public Vector3 scale;
            public Vector3 shift;           // where the garment bone sits from the body bone, in the body bone's own space
        }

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

        // lengths of the fitting body's limbs, in metres (see Art/Jackets/fitting_body.json)
        const float FitUpperArm = 0.287f, FitLowerArm = 0.276f, FitShoulderHalf = 0.17f, FitSpine = 0.28f;

        readonly List<Link> _links = new List<Link>();

        /// <summary>Fits it to this body, whatever the body is doing just now (walking, sitting, turned any way): the fit is
        /// worked out against how the body stood at rest when it was loaded, which the body remembers.</summary>
        public void Fit(Animator body)
        {
            var remembered = body.GetComponentInParent<Together.Avatars.AvatarBody>();
            var mine = Quaternion.Inverse(transform.rotation);
            var bones = new Dictionary<string, Transform>();
            foreach (var t in GetComponentsInChildren<Transform>(true)) bones[t.name] = t;

            float upper = Dist(body, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm);
            float lower = Dist(body, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
            float shoulderHalf = Dist(body, HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm) * 0.5f;
            float spine = Dist(body, HumanBodyBones.Hips, HumanBodyBones.Neck);
            float torso = shoulderHalf > 0 ? shoulderHalf / FitShoulderHalf : 1f;
            float tall = spine > 0 ? spine / (FitSpine + 0.22f) : torso;

            // the jacket was cut close to a bare fitting body; whoever wears it has clothes on (a cardigan, a blouse, a
            // bust). Both are measured, bone by bone, and the jacket is let out until it goes round what is there.
            var cloth = new Dictionary<string, List<Vector3>>();
            var flesh = new Dictionary<Transform, List<Vector3>>();
            bool measured = remembered != null && Measure(bones, body, remembered, mine, cloth, flesh);
            float wide = torso;
            // (a body is not as deep behind its spine as in front of it, a bust least of all: the jacket is let out front
            // and back each by what is needed, which is a size and a step forward)
            var deepOf = new Dictionary<string, float>(); var fwdOf = new Dictionary<string, float>();
            var crossOf = new Dictionary<string, float>();
            Sizing = measured ? "" : "not measured (a model here can't be read)";
            if (measured)
            {
                float w = 0;
                foreach (var (name, bone, child, bodyChild) in Map)
                {
                    if (!bones.TryGetValue(name, out var g)) continue;
                    Transform b = body.GetBoneTransform(bone), bc = body.GetBoneTransform(bodyChild);
                    if (b == null || bc == null || !remembered.RestOf(b, out var rest) || !cloth.TryGetValue(name, out var cl) || !flesh.TryGetValue(b, out var fl)) continue;
                    Vector3 clothWay;
                    if (child != null && bones.TryGetValue(child, out var gc)) clothWay = mine * (gc.position - g.position);
                    // (a forearm's sleeve has no bone after it: it runs on the way the upper sleeve came, for a forearm's length)
                    else if (name.Contains("LowerArm") && bones.TryGetValue(name.Replace("Lower", "Upper"), out var up)) clothWay = (mine * (g.position - up.position)).normalized * FitLowerArm;
                    else continue;
                    Vector3 bodyWay = rest * (Quaternion.Inverse(b.rotation) * (bc.position - b.position));
                    if (name == "Spine" || name == "Chest")
                    {
                        var (nw, front, back, cf, cb) = TorsoNeed(fl, bodyWay, cl, clothWay);
                        w = Mathf.Max(w, nw);
                        float rf = Mathf.Clamp(front, torso, torso * 2.3f), rb = Mathf.Clamp(back, torso * 0.75f, torso * 1.6f);
                        if (cf + cb > 0.02f)
                        {
                            float s = (rf * cf + rb * cb) / (cf + cb);
                            deepOf[name] = s; fwdOf[name] = (rf - s) * cf;
                            Sizing += $" {name}: wide x{nw:0.00}, front x{front:0.00}, back x{back:0.00} (cut {cf * 100f:0} cm front, {cb * 100f:0} cm back) so deep x{s:0.00} and {fwdOf[name] * 100f:0.0} cm forward;";
                        }
                    }
                    else if (name.Contains("Arm"))
                    {
                        float need = SleeveNeed(fl, bodyWay, cl, clothWay);
                        crossOf[name] = need;
                        Sizing += $" {name}: round x{need:0.00};";
                    }
                }
                // (a body is the same both sides: so are its sleeves, by the roomier of the two)
                foreach (string part in new[] { "UpperArm", "LowerArm" })
                {
                    float both = Mathf.Max(crossOf.TryGetValue("Left" + part, out var le) ? le : 0f, crossOf.TryGetValue("Right" + part, out var ri) ? ri : 0f);
                    if (both > 0f) { crossOf["Left" + part] = both; crossOf["Right" + part] = both; }
                }
                wide = Mathf.Clamp(w, torso, torso * 1.7f);
                Sizing = $"shoulders x{torso:0.00}, let out to wide x{wide:0.00};" + Sizing;
            }

            foreach (var (name, bone, child, bodyChild) in Map)
            {
                if (!bones.TryGetValue(name, out var g)) continue;
                var b = body.GetBoneTransform(bone);
                if (b == null) continue;
                g.SetParent(transform, true);          // flat: every jacket bone is driven on its own

                // turn the jacket bone so it points the way the avatar's bone points (the fitting body's arms sit lower)
                var gc = child != null && bones.TryGetValue(child, out var gct) ? gct : null;
                var bc = body.GetBoneTransform(bodyChild);
                Quaternion offset;
                if (remembered != null && remembered.RestOf(b, out var rest))
                {
                    // both seen standing at rest, each in its own space (jacket and body face the same way there): turn the
                    // jacket bone the little way from where the fitting body's limb pointed to where this body's does
                    var turn = Quaternion.identity;
                    if (gc != null && bc != null)
                    {
                        Vector3 bodyWay = rest * (Quaternion.Inverse(b.rotation) * (bc.position - b.position));
                        Vector3 jacketWay = mine * (gc.position - g.position);
                        turn = Quaternion.FromToRotation(jacketWay, bodyWay);
                    }
                    offset = Quaternion.Inverse(rest) * turn * (mine * g.rotation);
                }
                else
                {
                    // (a body that remembers no rest pose: as it stands now, which is only right if it stands at rest)
                    var world = g.rotation;
                    if (gc != null && bc != null)
                        world = Quaternion.FromToRotation(gc.position - g.position, bc.position - b.position) * world;
                    offset = Quaternion.Inverse(b.rotation) * world;
                }

                // each of the jacket bone's own three directions is sized by what it is: across the body, up it, or through it
                // (for a sleeve: along the arm, or round it)
                Vector3 scale = Vector3.one, shift = Vector3.zero;
                var set = mine * g.rotation;
                if (name.Contains("Arm"))
                {
                    float along = name.Contains("UpperArm") ? (upper > 0 ? upper / FitUpperArm : 1f) : (lower > 0 ? lower / FitLowerArm : 1f);
                    float round = crossOf.TryGetValue(name, out var need) ? Mathf.Clamp(need, along, along * 1.9f) : along;
                    var way = gc != null ? (mine * (gc.position - g.position)).normalized : Vector3.zero;
                    // (the lower sleeve has no bone after it: it runs the way the upper one's end pointed to it)
                    if (gc == null && name.Contains("LowerArm") && bones.TryGetValue(name.Replace("Lower", "Upper"), out var up)) way = (mine * (g.position - up.position)).normalized;
                    for (int i = 0; i < 3; i++) { var e = Vector3.zero; e[i] = 1; scale[i] = way != Vector3.zero && Mathf.Abs(Vector3.Dot(set * e, way)) > 0.7f ? along : round; }
                    if (way == Vector3.zero) scale = Vector3.one * along;
                }
                else
                {
                    bool collar = name == "Neck";
                    string like = name == "Hips" ? "Spine" : collar ? "Chest" : name;
                    float deep = deepOf.TryGetValue(like, out var dp) ? dp : torso;
                    float fwd = fwdOf.TryGetValue(like, out var fw) ? fw * (collar ? 0.5f : 1f) : 0f;
                    if (fwd != 0f && remembered != null && remembered.RestOf(b, out var stood)) shift = Quaternion.Inverse(stood) * new Vector3(0, 0, fwd);
                    for (int i = 0; i < 3; i++)
                    {
                        var e = Vector3.zero; e[i] = 1; var a = set * e;
                        float ax = Mathf.Abs(a.x), ay = Mathf.Abs(a.y), az = Mathf.Abs(a.z);
                        scale[i] = ay >= ax && ay >= az ? tall : ax >= az ? (collar ? Mathf.Lerp(torso, wide, 0.5f) : wide) : (collar ? Mathf.Lerp(torso, deep, 0.5f) : deep);
                    }
                }

                _links.Add(new Link { garment = g, body = b, offset = offset, scale = scale, shift = shift });
            }
            LateUpdate();
            Debug.Log($"[Jacket] {name} fitted: {Sizing}");
        }

        /// <summary>What the last fitting found and did (tests read it).</summary>
        public string Sizing { get; private set; } = "";

        /// <summary>Sorts the jacket's cloth and the body's surface by the bone each hangs on: the cloth as tailored (from its
        /// bone, in the jacket's own space), the body as it stood at rest (from its bone, in the model's own space: x across,
        /// y up, z to the front). False if a model can't be read.</summary>
        bool Measure(Dictionary<string, Transform> bones, Animator body, Together.Avatars.AvatarBody remembered, Quaternion mine, Dictionary<string, List<Vector3>> cloth, Dictionary<Transform, List<Vector3>> flesh)
        {
            var names = new HashSet<string>();
            foreach (var m in Map) names.Add(m.name);
            foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = r.sharedMesh;
                if (mesh == null || !mesh.isReadable) return false;
                var vs = mesh.vertices; var bw = mesh.boneWeights; var bind = mesh.bindposes; var rb = r.bones;
                if (bw.Length != vs.Length) return false;
                var owner = new Transform[rb.Length]; var to = new Matrix4x4[rb.Length];
                for (int k = 0; k < rb.Length; k++)
                {
                    if (rb[k] == null) continue;
                    for (var t = rb[k]; t != null && t != transform; t = t.parent) if (names.Contains(t.name)) { owner[k] = t; break; }
                    to[k] = rb[k].localToWorldMatrix * bind[k];
                }
                for (int i = 0; i < vs.Length; i++)
                {
                    int k = bw[i].boneIndex0;
                    if (k < 0 || k >= owner.Length || owner[k] == null) continue;
                    if (!cloth.TryGetValue(owner[k].name, out var l)) cloth[owner[k].name] = l = new List<Vector3>();
                    l.Add(mine * (to[k].MultiplyPoint3x4(vs[i]) - owner[k].position));
                }
            }
            // the body: which of the jacket's bones each of its bones answers to (a breast or skirt bone to the bone it hangs
            // from; an upper chest and the shoulders to the chest), and where it stops (head, hands, legs)
            var link = new Dictionary<Transform, Transform>(); var stop = new HashSet<Transform>();
            foreach (var m in Map) { var t = body.GetBoneTransform(m.bone); if (t != null) link[t] = t; }
            var chest = body.GetBoneTransform(HumanBodyBones.Chest) ?? body.GetBoneTransform(HumanBodyBones.Spine);
            foreach (var extra in new[] { HumanBodyBones.UpperChest, HumanBodyBones.LeftShoulder, HumanBodyBones.RightShoulder }) { var t = body.GetBoneTransform(extra); if (t != null && chest != null) link[t] = chest; }
            foreach (var s in new[] { HumanBodyBones.Head, HumanBodyBones.LeftHand, HumanBodyBones.RightHand, HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg }) { var t = body.GetBoneTransform(s); if (t != null) stop.Add(t); }
            int read = 0;
            foreach (var r in remembered.GetComponentsInChildren<SkinnedMeshRenderer>(false))
            {
                var mesh = r.sharedMesh;
                if (mesh == null || !mesh.isReadable || !r.enabled) continue;
                var vs = mesh.vertices; var bw = mesh.boneWeights; var bind = mesh.bindposes; var rb = r.bones;
                if (bw.Length != vs.Length || bind.Length != rb.Length) continue;
                var owner = new Transform[rb.Length]; var to = new Matrix4x4[rb.Length]; var back = new Quaternion[rb.Length];
                for (int k = 0; k < rb.Length; k++)
                {
                    if (rb[k] == null) continue;
                    for (var t = rb[k]; t != null && t != remembered.transform.parent; t = t.parent)
                    {
                        if (stop.Contains(t)) break;
                        if (link.TryGetValue(t, out var o)) { owner[k] = o; break; }
                    }
                    if (owner[k] == null || !remembered.RestOf(owner[k], out var rest)) { owner[k] = null; continue; }
                    to[k] = rb[k].localToWorldMatrix * bind[k];
                    back[k] = rest * Quaternion.Inverse(owner[k].rotation);
                }
                for (int i = 0; i < vs.Length; i++)
                {
                    int k = bw[i].boneIndex0;
                    if (k < 0 || k >= owner.Length || owner[k] == null) continue;
                    if (!flesh.TryGetValue(owner[k], out var l)) flesh[owner[k]] = l = new List<Vector3>();
                    l.Add(back[k] * (to[k].MultiplyPoint3x4(vs[i]) - owner[k].position));
                    read++;
                }
            }
            return read > 200 && cloth.Count > 0;
        }

        static float Part(List<float> of, float part)
        {
            if (of.Count == 0) return 0f;
            of.Sort();
            return of[Mathf.Clamp(Mathf.RoundToInt((of.Count - 1) * part), 0, of.Count - 1)];
        }

        /// <summary>How much wider and deeper the jacket must be than it was cut, to go round this stretch of the body with
        /// a little room: slice by slice up the bone, the body's own half-width and depth against the cloth's.</summary>
        static (float wide, float front, float back, float clothFront, float clothBack) TorsoNeed(List<Vector3> body, Vector3 bodyUp, List<Vector3> cloth, Vector3 clothUp)
        {
            const int N = 4; const float Ease = 0.022f;
            float wide = 0, front = 0, back = 0, sumF = 0, sumB = 0; int slices = 0;
            for (int s = 0; s < N; s++)
            {
                var bw = new List<float>(); var bf = new List<float>(); var bb = new List<float>();
                foreach (var q in body) { float t = Vector3.Dot(q, bodyUp) / bodyUp.sqrMagnitude; if (t < s / (float)N || t >= (s + 1) / (float)N) continue; bw.Add(Mathf.Abs(q.x)); bf.Add(q.z); bb.Add(-q.z); }
                float cw = 0, cf = 0, cb = 0; int n = 0;
                foreach (var j in cloth) { float t = Vector3.Dot(j, clothUp) / clothUp.sqrMagnitude; if (t < s / (float)N || t >= (s + 1) / (float)N) continue; cw = Mathf.Max(cw, Mathf.Abs(j.x)); cf = Mathf.Max(cf, j.z); cb = Mathf.Max(cb, -j.z); n++; }
                if (bw.Count < 12 || n < 6) continue;
                if (cw > 0.03f) wide = Mathf.Max(wide, (Part(bw, 0.97f) + Ease) / cw);
                if (cf > 0.03f) front = Mathf.Max(front, (Part(bf, 0.97f) + Ease) / cf);
                if (cb > 0.03f) back = Mathf.Max(back, (Part(bb, 0.97f) + Ease) / cb);
                sumF += Mathf.Max(cf, 0f); sumB += Mathf.Max(cb, 0f); slices++;
            }
            if (slices == 0) return (0, 0, 0, 0, 0);
            return (wide, front, back, sumF / slices, sumB / slices);
        }

        /// <summary>How much rounder a sleeve must be than it was cut, to go round this stretch of arm (sleeve of whatever
        /// is worn underneath included).</summary>
        static float SleeveNeed(List<Vector3> body, Vector3 bodyWay, List<Vector3> cloth, Vector3 clothWay)
        {
            const int N = 5; const float Ease = 0.012f;
            float need = 0;
            Vector3 bn = bodyWay.normalized, cn = clothWay.normalized;
            for (int s = 0; s < N; s++)
            {
                var br = new List<float>(); var cr = new List<float>();
                foreach (var q in body) { float t = Vector3.Dot(q, bn) / bodyWay.magnitude; if (t < s / (float)N || t >= (s + 1) / (float)N) continue; br.Add((q - bn * Vector3.Dot(q, bn)).magnitude); }
                foreach (var j in cloth) { float t = Vector3.Dot(j, cn) / clothWay.magnitude; if (t < s / (float)N || t >= (s + 1) / (float)N) continue; cr.Add((j - cn * Vector3.Dot(j, cn)).magnitude); }
                if (br.Count < 8 || cr.Count < 6) continue;
                float c = Part(cr, 0.5f);
                if (c > 0.015f) need = Mathf.Max(need, (Part(br, 0.95f) + Ease) / c);
            }
            return need;
        }

        static float Dist(Animator a, HumanBodyBones x, HumanBodyBones y)
        {
            var p = a.GetBoneTransform(x);
            var q = a.GetBoneTransform(y);
            return p != null && q != null ? Vector3.Distance(p.position, q.position) : 0f;
        }

        void LateUpdate()
        {
            foreach (var l in _links)
            {
                if (l.body == null) continue;
                l.garment.SetPositionAndRotation(l.body.position + l.body.rotation * l.shift, l.body.rotation * l.offset);
                l.garment.localScale = l.scale;
            }
        }
    }
}
