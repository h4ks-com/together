using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Together.Avatars
{
    /// <summary>What things to wear have to know of a body: how its hips stand, how round it is there, how high the top of its head is. All of it is taken
    /// from the model as it was made, so it is right however somebody lies in the water.</summary>
    public partial class AvatarBody
    {
        public Transform HipBone => _hips;
        /// <summary>The way the hips stand now: up along the back, forward out of the belly.</summary>
        public Quaternion HipFrame => _hips != null ? transform.rotation * FromRest(_hips) : transform.rotation;

        /// <summary>The points of the body that hang on some of its bones (that much of them at least), seen from one bone, in the body's own directions:
        /// x to its right, y up, z forward, as it was made.</summary>
        public List<Vector3> PointsOn(Transform from, System.Func<Transform, bool> of, float least)
        {
            var to = new List<Vector3>(); if (from == null || !_rest.TryGetValue(from, out var rest)) return to;
            foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (r.name.StartsWith("_headless_") || r.GetComponent<Together.Love.SockPart>() != null || r.GetComponent<Together.Wear.TailPart>() != null) continue; var mesh = r.sharedMesh; var bones = r.bones; if (mesh == null || !mesh.isReadable || bones == null) continue;
                int at = System.Array.IndexOf(bones, from); if (at < 0) continue; var mine = new bool[bones.Length]; bool any = false; for (int k = 0; k < mine.Length; k++) any |= mine[k] = bones[k] != null && of(bones[k]); if (!any) continue;
                var w = mesh.boneWeights; var v = mesh.vertices; if (w.Length != v.Length) continue; var m = mesh.bindposes[at];
                for (int i = 0; i < v.Length; i++) { var b = w[i]; float s = 0; if (mine[b.boneIndex0]) s += b.weight0; if (mine[b.boneIndex1]) s += b.weight1; if (mine[b.boneIndex2]) s += b.weight2; if (mine[b.boneIndex3]) s += b.weight3; if (s >= least) to.Add(rest * m.MultiplyPoint3x4(v[i])); }
            }
            return to;
        }

        float _crownUp = -1;
        /// <summary>How far the top of the head, hair and all, is above the head's bone (0: this model doesn't say). One hair that stands on end doesn't count.</summary>
        public float CrownUp
        {
            get
            {
                if (_crownUp >= 0 || _head == null) return Mathf.Max(0, _crownUp); float k = Mathf.Max(HipHeight / 0.88f, 0.05f);
                var up = PointsOn(_head, b => b.IsChildOf(_head), 0.5f).Where(p => Mathf.Abs(p.x) < 0.05f * k && Mathf.Abs(p.z - 0.015f * k) < 0.06f * k && p.y > 0.11f * k && p.y < 0.45f * k).Select(p => p.y).OrderBy(y => y).ToList(); _crownUp = up.Count < 4 ? 0 : up[(int)(up.Count * 0.93f)]; return _crownUp;
            }
        }
    }
}
