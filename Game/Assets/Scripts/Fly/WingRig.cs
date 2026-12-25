using System.Collections.Generic;
using System.Linq;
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
            float[] _u, _part, _peak;
            void Lay()
            {
                if (_u != null) return; int n = t.Length; _u = new float[n]; _part = new float[n]; _peak = new float[n];
                float t0 = t.Min(), t1 = t.Max(), a0 = oa.Min(), a1 = oa.Max(); bool along = t1 - t0 > 0.3f;      // (feathers stand along an arm; a fairy's ribs all grow from one spot, and fan)
                var rows = row.Distinct().OrderBy(x => x).ToList();
                for (int i = 0; i < n; i++)
                {
                    _u[i] = along ? Mathf.InverseLerp(t0, t1, t[i]) : Mathf.InverseLerp(a0, a1, oa[i]);
                    if (along) { _part[i] = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.35f, 0.75f, t[i])); _peak[i] = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.55f, 1f, t[i])) * 2 - 0.6f; }
                    else
                    {      // two leaves, an upper and a lower: each comes to its point in its middle
                        _part[i] = row[i] == rows[0] ? 1 : 0; var mine = Enumerable.Range(0, n).Where(k => row[k] == row[i]).ToList(); int at = mine.IndexOf(i);
                        _peak[i] = mine.Count < 2 ? 0 : (1 - Mathf.Abs(2f * at / (mine.Count - 1) - 1)) * 2 - 1;
                    }
                }
            }
            /// <summary>Where rib i stands across the wing: 0 by the body to 1 at the far tip (for a fan: its top edge to its bottom).</summary>
            public float U(int i) { Lay(); return _u[i]; }
            /// <summary>How much of rib i belongs to the upper (outer) half: 1, or to the lower (inner): 0.</summary>
            public float Part(int i) { Lay(); return _part[i]; }
            /// <summary>How far rib i stands towards the wing's point: about 1 there, below 0 away from it.</summary>
            public float Peak(int i) { Lay(); return _peak[i]; }
            /// <summary>For drawing it flat (the phone shows the wings being designed).</summary>
            public Newtonsoft.Json.Linq.JObject Flat()
            {
                Lay(); Newtonsoft.Json.Linq.JArray A(IEnumerable<float> f) => new Newtonsoft.Json.Linq.JArray(f.Select(x => (float)System.Math.Round(x, 3)));
                return new Newtonsoft.Json.Linq.JObject { ["id"] = id, ["lens"] = A(lens), ["open"] = new Newtonsoft.Json.Linq.JArray(open.Select(o => A(o))), ["t"] = A(t), ["oa"] = A(oa), ["len"] = A(len), ["row"] = new Newtonsoft.Json.Linq.JArray(row), ["u"] = A(_u), ["part"] = A(_part), ["peak"] = A(_peak) };
            }
        }
        static readonly Dictionary<string, Shape> Shapes = new Dictionary<string, Shape>();
        public static Shape Of(string id)
        {
            if (Shapes.TryGetValue(id, out var s)) return s;
            var t = Resources.Load<TextAsset>("Wings/" + id);
            return Shapes[id] = t != null ? JsonConvert.DeserializeObject<Shape>(t.text) : null;
        }

        /// <summary>How a wing is held. out_: 0 folded, 1 spread. elbow, wrist: how far each is drawn in while it is spread (0 to 1), as
        /// on the way up of a beat. bend: long feathers (or finger bones) curved towards the back of the wing, at their ends, degrees.
        /// belly: skin filled with air (1) or hanging slack (below 0). raise: degrees up. back: degrees backwards. twist: its leading
        /// edge turned down. lagUp, lagBack: how far the tips trail the beat (degrees). splay: long feathers turned open on the way up.</summary>
        public struct Hold { public float out_, raise, back, twist, lagUp, lagBack, splay, elbow, wrist, bend, belly; }

        readonly Shape _s; readonly Transform _root; readonly Transform[] _bones; readonly MeshRenderer _still; readonly SkinnedMeshRenderer _skin;
        readonly Vector3[] _fold = new Vector3[3], _open = new Vector3[3], _joint = new Vector3[4];
        readonly float _whole; readonly int[] _ends; readonly bool _skinned;
        readonly float[] _vu, _vr, _shade, _long; readonly int[] _vrib; readonly Mesh _mesh; readonly Material[] _made; float _span = 1f, _lift, _sweep; readonly bool _mirror; Material[] _mine; bool _ownOn;      // (_ends: the bone for the outer half of each long rib)
        const float Half = 0.42f;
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
            _mirror = Vector3.Dot(Vector3.Cross(u, b), o) < 0; if (_mirror) _root.localScale = new Vector3(-1, 1, 1);      // (the other side is its mirror)
            _ends = new int[s.t.Length]; int count = 3 + s.t.Length; for (int i = 0; i < s.t.Length; i++) _ends[i] = s.len[i] > 0.28f ? count++ : -1;
            _bones = new Transform[count]; _long = new float[s.t.Length]; for (int i = 0; i < _long.Length; i++) _long[i] = 1f;
            for (int i = 0; i < _bones.Length; i++) { _bones[i] = new GameObject("b" + i).transform; _bones[i].SetParent(_root, false); }
            Pose(default);

            _still = piece.GetComponent<MeshRenderer>();
            var mesh = Object.Instantiate(piece.GetComponent<MeshFilter>().sharedMesh); mesh.name = piece.name + " worn";
            var uv = mesh.uv; var v = mesh.vertices; var w = new BoneWeight[v.Length];
            bool turned = false; for (int i = 0; i < uv.Length && !turned; i++) if (uv[i].x < 2.5f && uv[i].y > 0.5f) turned = true;      // (some importers count the second number from the other end)
            var belly = new Vector3[v.Length]; _vu = new float[v.Length]; _vr = new float[v.Length]; _vrib = new int[v.Length]; _shade = new float[v.Length];
            for (int i = 0; i < w.Length; i++)
            {
                int k = Mathf.Clamp(Mathf.RoundToInt(uv[i].x), 0, 2 + s.t.Length); float f = Mathf.Clamp01(turned ? 1 - uv[i].y : uv[i].y);
                if (k < 3 || k + 1 >= 3 + s.t.Length) f = 0;
                w[i] = new BoneWeight { boneIndex0 = k, weight0 = 1 - f, boneIndex1 = f > 0 ? k + 1 : k, weight1 = f };
                _vrib[i] = k - 3; if (k < 3) { _vu[i] = (k + 0.5f) / 3f * 0.9f; continue; }
                var p = _bones[k].InverseTransformPoint(piece.TransformPoint(v[i])); float l = f > 0 ? Mathf.Max(s.len[k - 3], s.len[k - 2]) : s.len[k - 3];
                _vu[i] = f > 0 ? Mathf.Lerp(s.U(k - 3), s.U(k - 2), f) : s.U(k - 3); _vr[i] = Mathf.Clamp01(p.z / Mathf.Max(l, 1e-4f));
                Worst = Mathf.Max(Worst, -0.04f - p.z, p.z - l * 1.12f, f > 0 ? 0 : Mathf.Abs(p.x) - 0.12f, f > 0 ? 0 : Mathf.Abs(p.y) - 0.12f);
                int e0 = _ends[k - 3], e1 = f > 0 ? _ends[k - 2] : -1; float g = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.12f, 0.9f, p.z / l));
                w[i].weight0 = (1 - f) * (e0 < 0 ? 1 : 1 - g); w[i].weight1 = f * (e1 < 0 ? 1 : 1 - g);
                if (e0 >= 0) { w[i].boneIndex2 = e0; w[i].weight2 = (1 - f) * g; }
                if (e1 >= 0) { w[i].boneIndex3 = e1; w[i].weight3 = f * g; }
                w[i] = Sorted(w[i]);
                if (f > 0.01f) { _skinned = true; belly[i] = piece.InverseTransformVector(_bones[k].TransformVector(Vector3.up)) * (4 * f * (1 - f) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(p.z / l) * 0.8f) * 0.11f); }
            }
            mesh.boneWeights = w;
            var bind = new Matrix4x4[_bones.Length]; for (int i = 0; i < bind.Length; i++) bind[i] = _bones[i].worldToLocalMatrix * piece.localToWorldMatrix;
            mesh.bindposes = bind; if (_skinned) mesh.AddBlendShapeFrame("belly", 100, belly, null, null);
            var go = new GameObject("worn " + piece.name); go.layer = piece.gameObject.layer; go.transform.SetParent(piece, false);
            _skin = go.AddComponent<SkinnedMeshRenderer>(); _skin.sharedMesh = mesh; _skin.bones = _bones; _skin.rootBone = _root; _skin.sharedMaterials = _still.sharedMaterials;
            _skin.shadowCastingMode = _still.shadowCastingMode; _skin.localBounds = new Bounds(Vector3.zero, Vector3.one * 9f); _skin.quality = SkinQuality.Bone4;
            // each part's own light and dark (a wing is made of several close colours), kept when it is painted another colour
            _mesh = mesh; _made = _still.sharedMaterials; float most = 0.01f; var lum = new float[_made.Length];
            for (int m = 0; m < _made.Length; m++) { var c = Made(_made[m]); lum[m] = 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b; most = Mathf.Max(most, lum[m]); }
            for (int i = 0; i < _shade.Length; i++) _shade[i] = 1f;
            for (int m = 0; m < Mathf.Min(mesh.subMeshCount, _made.Length); m++) { float sh = Mathf.Lerp(1f, Mathf.Clamp(lum[m] / most, 0.6f, 1f), 0.6f); foreach (int i in mesh.GetTriangles(m)) _shade[i] = sh; }
            _skin.enabled = false;
        }

        static BoneWeight Sorted(BoneWeight w)      // (largest share first, as the engine wants them)
        {
            var a = new[] { (w.boneIndex0, w.weight0), (w.boneIndex1, w.weight1), (w.boneIndex2, w.weight2), (w.boneIndex3, w.weight3) };
            System.Array.Sort(a, (x, y) => y.Item2.CompareTo(x.Item2));
            return new BoneWeight { boneIndex0 = a[0].Item1, weight0 = a[0].Item2, boneIndex1 = a[1].Item1, weight1 = a[1].Item2, boneIndex2 = a[2].Item1, weight2 = a[2].Item2, boneIndex3 = a[3].Item1, weight3 = a[3].Item2 };
        }
        static Vector3 V(float[] a) => new Vector3(a[0], a[1], a[2]);
        static Color Made(Material m) => m == null ? Color.white : m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.HasProperty("_Tint") ? m.GetColor("_Tint") : Color.white;

        /// <summary>For checking: worn in its wearer's own materials, and how many different colours its points carry.</summary>
        public bool Own => _ownOn;
        public int Colours { get { var c = _mesh.colors32; var seen = new HashSet<int>(); foreach (var k in c) seen.Add(k.r >> 3 << 10 | k.g >> 3 << 5 | k.b >> 3); return seen.Count; } }
        public float Lit { get { float most = 0; if (_mine != null && _ownOn) foreach (var m in _mine) if (m != null) { var e = m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor") : m.HasProperty("_Glow") ? m.GetColor("_Glow") : Color.black; most = Mathf.Max(most, e.maxColorComponent); } return most; } }
        /// <summary>The colour most of it was made in.</summary>
        public Color MadeColour => _made.Length > 0 ? Made(_made[0]) : Color.white;
        /// <summary>Worn in copies of what it is made of, each point painted as that look says and glowing as it says; with no look,
        /// or one that changes neither, as it was made.</summary>
        public void Wear(WingLook look)
        {
            if (_skin == null) return; bool own = look != null && (look.Painted || look.glow > 0.004f);
            if (!own) { _skin.sharedMaterials = _made; _mesh.colors = null; _ownOn = false; return; }
            if (_mine == null) { _mine = new Material[_made.Length]; for (int i = 0; i < _made.Length; i++) _mine[i] = _made[i] != null ? new Material(_made[i]) : null; }
            for (int i = 0; i < _mine.Length; i++)
            {
                var m = _mine[i]; if (m == null) continue;
                if (m.HasProperty("_VertexPaint")) m.SetFloat("_VertexPaint", look.Painted ? look.glowOwn ? 1 : 2 : 0);
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", look.Painted ? Color.white : _made[i].GetColor("_BaseColor"));
            }
            _skin.sharedMaterials = _mine; _ownOn = true; Glow(look, 1f);
            if (!look.Painted) { _mesh.colors = null; return; }
            var c = new Color[_vu.Length];
            for (int i = 0; i < c.Length; i++) { int rib = _vrib[i]; var k = look.At(_vu[i], _vr[i], Mathf.Max(rib, 0), rib < 0 ? 0 : _s.row[rib]).linear * _shade[i]; k.a = 1; c[i] = k; }
            _mesh.colors = c;
        }
        /// <summary>How much light they give just now (k: the pulse of it, about 1).</summary>
        public void Glow(WingLook look, float k)
        {
            if (_mine == null || _skin == null || !_ownOn) return;
            float g = look.glow * k * 1.2f;
            for (int i = 0; i < _mine.Length; i++)
            {
                var m = _mine[i]; if (m == null) continue; var made = _made[i];
                Color light = look.Painted ? look.glowOwn ? Color.white : look.glowColour.linear : look.glowOwn ? Made(made).linear : look.glowColour.linear; light *= g; light.a = Mathf.Min(0.45f, look.glow * k * 0.16f);
                if (m.HasProperty("_EmissionColor")) { var e = made.GetColor("_EmissionColor") + light; e.a = 1; m.SetColor("_EmissionColor", e); }
                else if (m.HasProperty("_Glow")) m.SetColor("_Glow", light);
            }
        }
        /// <summary>Longer or shorter feathers, a sharper or rounder outline, a bigger upper or lower half, a wider reach, and how
        /// they are carried when spread.</summary>
        public void Reshape(WingLook look)
        {
            for (int i = 0; i < _long.Length; i++)
                _long[i] = look == null ? 1f : Mathf.Clamp(look.feather * Mathf.Lerp(look.lower, look.upper, _s.Part(i)) * (1f + look.tip * 0.32f * _s.Peak(i)), 0.3f, 3f);
            _span = look == null ? 1f : look.span; _lift = look == null ? 0 : look.lift; _sweep = look == null ? 0 : look.sweep;
        }
        /// <summary>For the wings' wearer's flurry: some spot on it, in the world.</summary>
        public Vector3 Somewhere()
        {
            int i = Random.Range(0, _s.t.Length); return _bones[i + 3].TransformPoint(0, 0, _s.len[i] * Random.Range(0.15f, 1f));
        }

        public void Show(bool worn) { _skin.enabled = worn; _still.enabled = !worn; }
        /// <summary>While they are on, the pair that stands still stays away (build mode may have brought it back).</summary>
        public void Keep() { if (_still.enabled) _still.enabled = false; }
        public void Gone() { if (_skin != null) { Object.Destroy(_skin.sharedMesh); Object.Destroy(_skin.gameObject); } if (_root != null) Object.Destroy(_root.gameObject); if (_mine != null) foreach (var m in _mine) if (m != null) Object.Destroy(m); }

        Vector3 Arm(float t)
        {
            float s = t * _whole;
            for (int i = 0; i < 3; i++) { if (s <= _s.lens[i] || i == 2) return Vector3.LerpUnclamped(_joint[i], _joint[i + 1], s / _s.lens[i]); s -= _s.lens[i]; }
            return _joint[3];
        }

        public void Pose(Hold h)
        {
            // it opens from the shoulder outwards: upper arm, then forearm, then the hand with its long feathers
            float whole = Mathf.Clamp01(h.out_) * 1.4f, s0 = Mathf.Clamp01(whole), s1 = Mathf.Clamp01((whole - 0.1f) / 1.1f), s2 = Mathf.Clamp01((whole - 0.25f) / 1.15f);
            float ps = Mathf.Lerp(_s.psi, 0, s0) * Mathf.Deg2Rad, el = h.elbow * s1, wr = h.wrist * s2;
            _root.localScale = new Vector3((_mirror ? -1 : 1) * Mathf.Lerp(1f, _span, s0), 1, 1); h.raise += _lift * s0; h.back += _sweep * s0;
            Vector3 A = new Vector3(Mathf.Cos(ps), 0, Mathf.Sin(ps)), N = new Vector3(-Mathf.Sin(ps), 0, Mathf.Cos(ps)), D = Vector3.down;
            var all = Quaternion.AngleAxis(-h.back, Vector3.up) * Quaternion.AngleAxis(h.raise, Vector3.forward) * Quaternion.AngleAxis(h.twist, Vector3.right);
            for (int i = 0; i < 3; i++)
            {
                var d = Quaternion.AngleAxis(i == 0 ? -46f * el : i == 1 ? 50f * el : -64f * wr, Vector3.forward) * Vector3.Slerp(_fold[i], _open[i], i == 0 ? s0 : i == 1 ? s1 : s2);
                if (i > 0) d = Quaternion.AngleAxis(-h.lagBack * 0.35f * i, Vector3.up) * Quaternion.AngleAxis(h.lagUp * 0.35f * i, Vector3.forward) * d;      // (the hand comes after the elbow)
                _joint[i + 1] = _joint[i] + d * _s.lens[i];
                var n = Vector3.ProjectOnPlane(N, d); if (n.sqrMagnitude < 1e-6f) n = Vector3.forward;
                _bones[i].localPosition = all * _joint[i]; _bones[i].localRotation = all * Quaternion.LookRotation(d, n);
            }
            for (int i = 0; i < _s.t.Length; i++)
            {
                float t = _s.t[i], far = t * Mathf.Clamp01(_s.len[i]);
                float s = t < 0.5f ? Mathf.Lerp(s0, s1, t * 2) : Mathf.Lerp(s1, s2, t * 2 - 1), ang = Mathf.Lerp(_s.fa[i], _s.oa[i], s);
                ang = Mathf.Lerp(ang, 92f, wr * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.45f, 0.85f, t)) * (_s.row[i] == 5 ? 0.6f : 0.84f));      // (the hand swings in and its fan closes)
                float a = (ang - h.lagUp * far) * Mathf.Deg2Rad, lag = h.lagBack * far * Mathf.Deg2Rad;
                var L = A * Mathf.Cos(a) + D * Mathf.Sin(a);
                var n = Quaternion.AngleAxis(Mathf.Lerp(_s.rf[i], _s.ro[i], s) + (_s.row[i] == 0 ? h.splay : _s.row[i] == 1 ? h.splay * 0.4f : 0), L) * N;
                var l = (L * Mathf.Cos(lag) + N * Mathf.Sin(lag)).normalized;
                _bones[i + 3].localPosition = all * (Arm(t) + N * Mathf.Lerp(_s.of[i], _s.oo[i], s));
                var rot = _bones[i + 3].localRotation = all * Quaternion.LookRotation(l, n); var grown = new Vector3(1, 1, _long[i]); _bones[i + 3].localScale = grown;
                if (_ends[i] < 0) continue;
                var end = _bones[_ends[i]]; end.localPosition = _bones[i + 3].localPosition + rot * new Vector3(0, 0, Half * _s.len[i] * _long[i]); end.localScale = grown;
                end.localRotation = rot * Quaternion.AngleAxis(-h.bend * Mathf.Clamp01(_s.len[i]) * (0.45f + 0.55f * t), Vector3.right);
            }
            if (_skinned && _skin != null) _skin.SetBlendShapeWeight(0, h.belly * 100f);
        }

        /// <summary>For checking: where the tip of its longest rib is, in the model's space.</summary>
        public Vector3 Tip(Transform model)
        {
            int best = 0; for (int i = 1; i < _s.len.Length; i++) if (_s.len[i] * (0.4f + _s.t[i]) > _s.len[best] * (0.4f + _s.t[best])) best = i;
            return model.InverseTransformPoint(TipWorld(best));
        }
        Vector3 TipWorld(int best) => _ends[best] < 0 ? _bones[best + 3].TransformPoint(Vector3.forward * _s.len[best]) : _bones[_ends[best]].TransformPoint(Vector3.forward * (_s.len[best] * (1 - Half)));
        /// <summary>Its far tip, in the world.</summary>
        public Vector3 TipWorld()
        {
            int best = 0; for (int i = 1; i < _s.len.Length; i++) if (_s.len[i] * (0.4f + _s.t[i]) > _s.len[best] * (0.4f + _s.t[best])) best = i;
            return TipWorld(best);
        }
        /// <summary>For checking: from its root to that tip (metres, before the wearer's size).</summary>
        public float Reach(Transform model) => (Tip(model) - _root.localPosition).magnitude;
    }
}
