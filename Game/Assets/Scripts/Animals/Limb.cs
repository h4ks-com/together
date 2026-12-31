using System.Collections.Generic;
using UnityEngine;

namespace Together.Animals
{
    /// <summary>
    /// Joints for one piece of an animal that was modelled as a single stiff shape: a wing (shoulder, elbow, wrist, the
    /// long feathers), a leg (hip, knee, ankle), a tail. The piece's own shape is kept: each of its points is given to the
    /// joint it lies beyond, shared smoothly between two joints where they meet, and the shape then bends where an
    /// animal bends. Everything is said in the animal's own space (x across, y up, z to its front), as it was modelled.
    /// One animal's bones are its own; the shape with its shares is made once for every animal of that model.
    /// </summary>
    public class Limb
    {
        static readonly Dictionary<string, Mesh> Shapes = new Dictionary<string, Mesh>();
        /// <summary>For checking: how many were given joints, how many could not be.</summary>
        public static int Made, Refused;

        /// <summary>Each joint (a transform that turns everything beyond it), where each lay as modelled, which way the
        /// part beyond each ran, and how long that part is.</summary>
        public readonly Transform[] bones; public readonly Vector3[] joints, rest; public readonly float[] lens;
        public readonly Vector3 tip;
        readonly Transform _rig; readonly MeshRenderer _still; readonly SkinnedMeshRenderer _skin; bool _on; readonly Vector3[] _restAt;
        /// <summary>How its second part was last turned by Reach (in the animal's space).</summary>
        public Quaternion Lower { get; private set; } = Quaternion.identity;

        /// <param name="joints">where it bends, from its root outwards, in the animal's space</param>
        /// <param name="tip">its far end</param>
        /// <param name="soft">how far either side of each joint the bend is shared (metres)</param>
        public static Limb Make(Transform rig, Transform piece, Vector3[] joints, Vector3 tip, float[] soft)
        {
            var mf = piece != null ? piece.GetComponent<MeshFilter>() : null; var mr = piece != null ? piece.GetComponent<MeshRenderer>() : null;
            if (mf == null || mr == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) { Refused++; return null; }
            var to = rig.worldToLocalMatrix * piece.localToWorldMatrix;
            if (to.determinant <= 0) { Refused++; return null; }      // (a piece that is another's mirror image by its transform)
            Made++;
            return new Limb(rig, piece, mf.sharedMesh, mr, joints, tip, soft, to);
        }

        Limb(Transform rig, Transform piece, Mesh src, MeshRenderer still, Vector3[] at, Vector3 end, float[] soft, Matrix4x4 to)
        {
            _rig = rig; _still = still; joints = at; tip = end; int n = at.Length;
            bones = new Transform[n]; rest = new Vector3[n]; lens = new float[n];
            for (int i = 0; i < n; i++)
            {
                var d = (i + 1 < n ? at[i + 1] : end) - at[i]; lens[i] = Mathf.Max(1e-4f, d.magnitude); rest[i] = d / lens[i];
                var b = new GameObject("joint " + i).transform; b.SetPositionAndRotation(rig.TransformPoint(at[i]), rig.rotation);
                b.SetParent(i == 0 ? piece : bones[i - 1], true); bones[i] = b;
            }
            _restAt = new Vector3[n]; for (int i = 0; i < n; i++) _restAt[i] = bones[i].localPosition;
            var go = new GameObject("jointed " + piece.name); go.layer = piece.gameObject.layer; go.transform.SetParent(piece, false);
            string key = src.GetInstanceID() + "/" + n + "/" + piece.name;
            if (!Shapes.TryGetValue(key, out var mesh) || mesh == null)
            {
                mesh = Object.Instantiate(src); mesh.name = src.name + " jointed";
                var v = src.vertices; var w = new BoneWeight[v.Length];
                for (int i = 0; i < v.Length; i++) w[i] = Share(to.MultiplyPoint3x4(v[i]), at, end, soft);
                mesh.boneWeights = w;
                var bind = new Matrix4x4[n]; for (int i = 0; i < n; i++) bind[i] = bones[i].worldToLocalMatrix * go.transform.localToWorldMatrix;
                mesh.bindposes = bind; Shapes[key] = mesh;
            }
            _skin = go.AddComponent<SkinnedMeshRenderer>(); _skin.sharedMesh = mesh; _skin.bones = bones; _skin.rootBone = bones[0];
            _skin.sharedMaterials = still.sharedMaterials; _skin.shadowCastingMode = still.shadowCastingMode; _skin.receiveShadows = still.receiveShadows;
            _skin.quality = SkinQuality.Bone2; _skin.updateWhenOffscreen = false;
            float far = 0; foreach (float l in lens) far += l;
            _skin.localBounds = new Bounds(Vector3.zero, Vector3.one * far * 2.6f);
            _skin.enabled = false;
        }

        /// <summary>Whose a point is: the joint it lies beyond, and near where two meet, some of each.</summary>
        static BoneWeight Share(Vector3 p, Vector3[] at, Vector3 end, float[] soft)
        {
            int n = at.Length, best = 0; float d0 = float.MaxValue, along = 0, len0 = 1;
            for (int i = 0; i < n; i++)
            {
                var a = at[i]; var d = (i + 1 < n ? at[i + 1] : end) - a; float len = Mathf.Max(1e-4f, d.magnitude); d /= len;
                float u = Vector3.Dot(p - a, d), c = Mathf.Clamp(u, i == 0 ? -1e6f : 0f, i == n - 1 ? 1e6f : len);
                float off = (p - (a + d * c)).sqrMagnitude;
                if (off < d0) { d0 = off; best = i; along = u; len0 = len; }
            }
            var w = new BoneWeight { boneIndex0 = best, weight0 = 1f };
            if (best > 0 && soft[best] > 1e-5f && along < soft[best])
            {
                float b = Mathf.SmoothStep(0, 1, Mathf.Clamp01(0.5f + 0.5f * along / soft[best]));
                w = b >= 0.5f ? new BoneWeight { boneIndex0 = best, weight0 = b, boneIndex1 = best - 1, weight1 = 1 - b } : new BoneWeight { boneIndex0 = best - 1, weight0 = 1 - b, boneIndex1 = best, weight1 = b };
            }
            else if (best + 1 < n && soft[best + 1] > 1e-5f && len0 - along < soft[best + 1])
            {
                float b = Mathf.SmoothStep(0, 1, Mathf.Clamp01(0.5f - 0.5f * (len0 - along) / soft[best + 1]));
                w = b <= 0.5f ? new BoneWeight { boneIndex0 = best, weight0 = 1 - b, boneIndex1 = best + 1, weight1 = b } : new BoneWeight { boneIndex0 = best + 1, weight0 = b, boneIndex1 = best, weight1 = 1 - b };
            }
            return w;
        }

        /// <summary>The middle of all of a piece's points, in the animal's space.</summary>
        public static bool Middle(Transform rig, Transform piece, out Vector3 mid)
        {
            mid = default; var mf = piece.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) return false;
            var to = rig.worldToLocalMatrix * piece.localToWorldMatrix; var v = mf.sharedMesh.vertices; if (v.Length == 0) return false;
            foreach (var p in v) mid += to.MultiplyPoint3x4(p); mid /= v.Length; return true;
        }
        /// <summary>For making one fixed shape of it as it is bent now: its points and which way each faces, in the piece's own space.</summary>
        public bool Bake(out Vector3[] points, out Vector3[] normals)
        {
            var m = new Mesh(); bool was = _skin.enabled; _skin.enabled = true; _skin.BakeMesh(m, true); _skin.enabled = was;
            points = m.vertices; normals = m.normals; Object.Destroy(m);
            return points.Length == _skin.sharedMesh.vertexCount;
        }
        public Transform Piece => _still.transform;

        /// <summary>Drawn bending (its joints used), or as the stiff piece it was modelled as.</summary>
        public void Show(bool jointed) { if (jointed == _on) return; _on = jointed; _skin.enabled = jointed; _still.enabled = !jointed; }
        public bool Jointed => _on;
        /// <summary>Not drawn at all (a leg folded away among the feathers of a bird a few dots high), or as it was.</summary>
        public void Away(bool away) { bool on = _on && !away; if (_skin.enabled != on) _skin.enabled = on; }

        /// <summary>Joint i turned this way (in the animal's space: no turn is how it was modelled). Turning a joint
        /// carries every joint beyond it, so say them from the root outwards.</summary>
        public void Turn(int i, Quaternion r) { bones[i].rotation = _rig.rotation * r; }
        /// <summary>As it was modelled.</summary>
        public void Rest() { for (int i = 0; i < bones.Length; i++) bones[i].rotation = _rig.rotation; }
        /// <summary>Where joint i is now, in the animal's space.</summary>
        public Vector3 Now(int i) => _rig.InverseTransformPoint(bones[i].position);
        /// <summary>Where its far end is now, in the animal's space.</summary>
        public Vector3 End() { int n = bones.Length - 1; return _rig.InverseTransformPoint(bones[n].position + bones[n].rotation * Quaternion.Inverse(_rig.rotation) * (_rig.TransformVector(rest[n]) * lens[n])); }

        /// <summary>Its first two parts reach so that the joint after them (the third, or the far end of a limb of two)
        /// comes to this point of the animal's space, the middle joint bending towards <paramref name="pole"/>. Says how
        /// much too far the point was (0 when it could reach).</summary>
        /// <param name="stretch">how much longer than it is it may be drawn out to get there (1: not at all)</param>
        public float Reach(Vector3 target, Vector3 pole, float stretch = 1f)
        {
            Vector3 hip = joints[0]; float l1 = lens[0], l2 = lens[1];
            var d = target - hip; float full = d.magnitude;
            float k = Mathf.Clamp(full / ((l1 + l2) * 0.9985f), 1f, Mathf.Max(1f, stretch)); l1 *= k; l2 *= k;
            for (int i = 1; i < bones.Length; i++) bones[i].localPosition = _restAt[i] * (i <= 2 ? k : 1f);
            float dist = Mathf.Clamp(full, Mathf.Abs(l1 - l2) + 1e-4f, (l1 + l2) * 0.9985f);
            var n = full > 1e-5f ? d / full : Vector3.down;
            float a = (l1 * l1 - l2 * l2 + dist * dist) / (2 * dist), h = Mathf.Sqrt(Mathf.Max(0, l1 * l1 - a * a));
            var side = Vector3.ProjectOnPlane(pole, n); side = side.sqrMagnitude > 1e-8f ? side.normalized : Vector3.ProjectOnPlane(Vector3.forward, n).normalized;
            Vector3 knee = hip + n * a + side * h, foot = hip + n * dist;
            Turn(0, Quaternion.FromToRotation(rest[0], knee - hip)); Lower = Quaternion.FromToRotation(rest[1], foot - knee); Turn(1, Lower);
            return Mathf.Max(0, full - dist);
        }

        /// <summary>The middle line of a piece: the middle of its points at each of these shares of the way from one end
        /// to the other along <paramref name="along"/> (0 at the root's end).</summary>
        public static Vector3[] MiddleLine(Transform rig, Transform piece, Vector3 from, Vector3 along, float[] shares, float slice, out Vector3 far)
        {
            far = from; var mf = piece.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) return null;
            var to = rig.worldToLocalMatrix * piece.localToWorldMatrix; var v = mf.sharedMesh.vertices; if (v.Length == 0) return null;
            along.Normalize(); float most = 0; var p = new Vector3[v.Length]; var u = new float[v.Length];
            for (int i = 0; i < v.Length; i++) { p[i] = to.MultiplyPoint3x4(v[i]); u[i] = Vector3.Dot(p[i] - from, along); most = Mathf.Max(most, u[i]); }
            if (most < 1e-4f) return null;
            var line = new Vector3[shares.Length];
            for (int s = 0; s < shares.Length; s++)
            {
                float want = shares[s] * most, half = slice * most; Vector3 sum = Vector3.zero; int count = 0;
                for (int i = 0; i < p.Length; i++) if (Mathf.Abs(u[i] - want) <= half) { sum += p[i]; count++; }
                line[s] = count > 0 ? sum / count : from + along * want;
                line[s] += along * (want - Vector3.Dot(line[s] - from, along));      // (exactly that far along)
            }
            {      // its far end: the middle of the last of it
                Vector3 sum = Vector3.zero; int count = 0;
                for (int i = 0; i < p.Length; i++) if (u[i] >= most * (1f - slice)) { sum += p[i]; count++; }
                far = count > 0 ? sum / count : from + along * most; far += along * (most - Vector3.Dot(far - from, along));
            }
            return line;
        }
    }
}
