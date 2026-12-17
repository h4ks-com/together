using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;

namespace Together.Fly
{
    /// <summary>The bones of one wing to wear, laid out the way Art/catalogue_gen/wings.py modelled it: an arm of three parts,
    /// and ribs on it (feathers, or the bones and folds of a skin). Its own space: x outwards, y up, z backwards from the body.
    /// The model is made folded; Pose() lays the bones anywhere from folded to spread, beating, and the skin follows.</summary>
    public class WingRig
    {
        public class Shape
        {
            public string id; public float psi; public float[] lens; public float[][] fold, open;
            public float[] t, oa, fa, of, oo, rf, ro, len; public int[] row;
        }
        static readonly Dictionary<string, Shape> Shapes = new Dictionary<string, Shape>();
        public static Shape Of(string id)
        {
            if (Shapes.TryGetValue(id, out var s)) return s;
            var t = Resources.Load<TextAsset>("Wings/" + id);
            return Shapes[id] = t != null ? JsonConvert.DeserializeObject<Shape>(t.text) : null;
        }

        /// <summary>How a wing is held. out_: 0 folded, 1 spread. raise: degrees up. back: degrees backwards. twist: its leading
        /// edge turned down. lagUp, lagBack: how far the tips trail the beat (degrees). splay: long feathers turned open on the way up.</summary>
        public struct Hold { public float out_, raise, back, twist, lagUp, lagBack, splay; }

        readonly Shape _s; readonly Transform _root; readonly Transform[] _bones; readonly MeshRenderer _still; readonly SkinnedMeshRenderer _skin;
        readonly Vector3[] _fold = new Vector3[3], _open = new Vector3[3], _joint = new Vector3[4];
        readonly float _whole;
        /// <summary>For checking: the furthest any point lies from the bone it belongs to, beyond what it should (metres).</summary>
        public float Worst { get; private set; }
        public int Bones => _bones.Length;

        /// <param name="piece">the modelled wing</param>
        /// <param name="at">where it grows from, in the model's space; o, u, b: its own directions there</param>
        public WingRig(Shape s, Transform model, Transform piece, Vector3 at, Vector3 o, Vector3 u, Vector3 b)
        {
            _s = s;
            for (int i = 0; i < 3; i++) { _fold[i] = V(s.fold[i]); _open[i] = V(s.open[i]); _whole += s.lens[i]; }
            _root = new GameObject("bones " + piece.name).transform;
            _root.SetParent(model, false); _root.localPosition = at; _root.localRotation = Quaternion.LookRotation(b, u);
            if (Vector3.Dot(Vector3.Cross(u, b), o) < 0) _root.localScale = new Vector3(-1, 1, 1);      // (the other side is its mirror)
            _bones = new Transform[3 + s.t.Length];
            for (int i = 0; i < _bones.Length; i++) { _bones[i] = new GameObject("b" + i).transform; _bones[i].SetParent(_root, false); }
            Pose(default);

            _still = piece.GetComponent<MeshRenderer>();
            var mesh = Object.Instantiate(piece.GetComponent<MeshFilter>().sharedMesh); mesh.name = piece.name + " worn";
            var uv = mesh.uv; var v = mesh.vertices; var w = new BoneWeight[v.Length];
            bool turned = false; for (int i = 0; i < uv.Length && !turned; i++) if (uv[i].x < 2.5f && uv[i].y > 0.5f) turned = true;      // (some importers count the second number from the other end)
            for (int i = 0; i < w.Length; i++)
            {
                int k = Mathf.Clamp(Mathf.RoundToInt(uv[i].x), 0, _bones.Length - 1); float f = Mathf.Clamp01(turned ? 1 - uv[i].y : uv[i].y);
                if (k < 3 || k + 1 >= _bones.Length) f = 0;
                w[i] = new BoneWeight { boneIndex0 = k, weight0 = 1 - f, boneIndex1 = f > 0 ? k + 1 : k, weight1 = f };
                if (k < 3) continue;
                var p = _bones[k].InverseTransformPoint(piece.TransformPoint(v[i])); float l = f > 0 ? Mathf.Max(s.len[k - 3], s.len[k - 2]) : s.len[k - 3];
                Worst = Mathf.Max(Worst, -0.04f - p.z, p.z - l * 1.12f, f > 0 ? 0 : Mathf.Abs(p.x) - 0.12f, f > 0 ? 0 : Mathf.Abs(p.y) - 0.12f);
            }
            mesh.boneWeights = w;
            var bind = new Matrix4x4[_bones.Length]; for (int i = 0; i < bind.Length; i++) bind[i] = _bones[i].worldToLocalMatrix * piece.localToWorldMatrix;
            mesh.bindposes = bind;
            var go = new GameObject("worn " + piece.name); go.layer = piece.gameObject.layer; go.transform.SetParent(piece, false);
            _skin = go.AddComponent<SkinnedMeshRenderer>(); _skin.sharedMesh = mesh; _skin.bones = _bones; _skin.rootBone = _root; _skin.sharedMaterials = _still.sharedMaterials;
            _skin.shadowCastingMode = _still.shadowCastingMode; _skin.localBounds = new Bounds(Vector3.zero, Vector3.one * 5f); _skin.quality = SkinQuality.Bone2;
            _skin.enabled = false;
        }

        static Vector3 V(float[] a) => new Vector3(a[0], a[1], a[2]);

        public void Show(bool worn) { _skin.enabled = worn; _still.enabled = !worn; }
        public void Gone() { if (_skin != null) { Object.Destroy(_skin.sharedMesh); Object.Destroy(_skin.gameObject); } if (_root != null) Object.Destroy(_root.gameObject); }

        Vector3 Arm(float t)
        {
            float s = t * _whole;
            for (int i = 0; i < 3; i++) { if (s <= _s.lens[i] || i == 2) return Vector3.LerpUnclamped(_joint[i], _joint[i + 1], s / _s.lens[i]); s -= _s.lens[i]; }
            return _joint[3];
        }

        public void Pose(Hold h)
        {
            float s = Mathf.Clamp01(h.out_), ps = Mathf.Lerp(_s.psi, 0, s) * Mathf.Deg2Rad;
            Vector3 A = new Vector3(Mathf.Cos(ps), 0, Mathf.Sin(ps)), N = new Vector3(-Mathf.Sin(ps), 0, Mathf.Cos(ps)), D = Vector3.down;
            var all = Quaternion.AngleAxis(-h.back, Vector3.up) * Quaternion.AngleAxis(h.raise, Vector3.forward) * Quaternion.AngleAxis(h.twist, Vector3.right);
            for (int i = 0; i < 3; i++)
            {
                var d = Vector3.Slerp(_fold[i], _open[i], s);
                if (i > 0) d = Quaternion.AngleAxis(-h.lagBack * 0.35f * i, Vector3.up) * Quaternion.AngleAxis(h.lagUp * 0.35f * i, Vector3.forward) * d;      // (the hand comes after the elbow)
                _joint[i + 1] = _joint[i] + d * _s.lens[i];
                var n = Vector3.ProjectOnPlane(N, d); if (n.sqrMagnitude < 1e-6f) n = Vector3.forward;
                _bones[i].localPosition = all * _joint[i]; _bones[i].localRotation = all * Quaternion.LookRotation(d, n);
            }
            for (int i = 0; i < _s.t.Length; i++)
            {
                float t = _s.t[i], far = t * Mathf.Clamp01(_s.len[i]);
                float a = (Mathf.Lerp(_s.fa[i], _s.oa[i], s) - h.lagUp * far) * Mathf.Deg2Rad, lag = h.lagBack * far * Mathf.Deg2Rad;
                var L = A * Mathf.Cos(a) + D * Mathf.Sin(a);
                var n = Quaternion.AngleAxis(Mathf.Lerp(_s.rf[i], _s.ro[i], s) + (_s.row[i] == 0 ? h.splay : _s.row[i] == 1 ? h.splay * 0.4f : 0), L) * N;
                var l = (L * Mathf.Cos(lag) + N * Mathf.Sin(lag)).normalized;
                _bones[i + 3].localPosition = all * (Arm(t) + N * Mathf.Lerp(_s.of[i], _s.oo[i], s));
                _bones[i + 3].localRotation = all * Quaternion.LookRotation(l, n);
            }
        }

        /// <summary>For checking: where the tip of its longest rib is, in the model's space.</summary>
        public Vector3 Tip(Transform model)
        {
            int best = 0; for (int i = 1; i < _s.len.Length; i++) if (_s.len[i] * (0.4f + _s.t[i]) > _s.len[best] * (0.4f + _s.t[best])) best = i;
            return model.InverseTransformPoint(_bones[best + 3].TransformPoint(Vector3.forward * _s.len[best]));
        }
    }
}
