using System.Collections.Generic;
using Together.Fly;
using Together.Net;
using UnityEngine;
using UnityEngine.Rendering;
using Together.Cooking;
using Together.Player;

namespace Together.Ships
{
    /// <summary>
    /// A cannon to look at: a barrel with its rings, trunnions and round knob on a stepped oak carriage with four small wheels. It slides in when she fires and runs out again, the
    /// barrel lifts, the whole of it turns in its port. The shipwright's model is used if it is there: Resources/Ships/parts/cannon_{kind}, standing on
    /// the deck with +z to the muzzle, whole size (a brig's are smaller: Ship.GunScale), with a node "barrel" whose origin lies on the trunnions. Else it is turned and cut here.
    /// </summary>
    public sealed class GunView
    {
        Transform _root, _barrel, _slide, _farBarrel; GameObject _close, _far; Quaternion _rest = Quaternion.identity; GameObject _go; float _near, _scale = 1; static readonly ShipLook Plain_ = new ShipLook();
        /// <summary>What one looks at to work her.</summary>
        public sealed class GunUse : MonoBehaviour, IUsable, IWorded
        {
            public Ship ship; public Ship.Gun gun;
            public string Word(FirstPersonController me) => gun.None ? null : ship.Taken(gun.spot) ? me != null && me.Aboard == ship && me.AboardSpot == gun.spot ? null : "help load (stand by her)" : "work the cannon";
            public void Use(FirstPersonController by) { if (!gun.None && by.Aboard == ship && by.AboardSpot != gun.spot && !ship.Taken(gun.spot)) by.TakeSpot(gun.spot); }
        }

        public static GunView Make(Ship ship, Ship.Gun g)
        {
            var v = new GunView(); var go = v._go = new GameObject("cannon " + g.c.id); v._root = go.transform; v._root.SetParent(ship.transform, false); v._root.localPosition = ShipPlan.V(g.c.at); v._root.localRotation = Quaternion.Euler(0, g.c.yaw, 0);
            v._slide = new GameObject("slide").transform; v._slide.SetParent(v._root, false); v._scale = ship.GunScale; v._slide.localScale = Vector3.one * v._scale; var box = v._slide.gameObject.AddComponent<BoxCollider>(); box.center = new Vector3(0, 0.6f, -0.1f); box.size = new Vector3(0.75f, 1.15f, 2.1f); var use = v._slide.gameObject.AddComponent<GunUse>(); use.ship = ship; use.gun = g; if (NetGame.Headless || Town.Town.Blind) return v;
            var pre = Resources.Load<GameObject>("Ships/parts/cannon_" + g.kind);
            if (pre != null)
            {
                v._close = v.Model(pre, ship, out v._barrel); var lite = Resources.Load<GameObject>("Ships/parts/cannon_" + g.kind + "_far"); if (lite != null) { v._far = v.Model(lite, ship, out v._farBarrel); v._far.SetActive(false); } if (v._barrel != null) v._rest = v._barrel.localRotation; return v;
            }
            var s = Shapes(g.kind); var car = new GameObject("carriage"); car.transform.SetParent(v._slide, false); Put(car, s.wood, Wood()); Put(Child(car, "iron"), s.fittings, Iron(new Color(0.15f, 0.15f, 0.17f)));
            v._barrel = new GameObject("barrel").transform; v._barrel.SetParent(v._slide, false); v._barrel.localPosition = Vector3.up * 0.78f * g.K.size; Put(v._barrel.gameObject, s.barrel, Iron(g.K.metal)); return v;
        }
        GameObject Model(GameObject pre, Ship ship, out Transform barrel)
        {
            barrel = null; var m = Object.Instantiate(pre, _slide).transform; m.localRotation = Quaternion.identity; foreach (var c in m.GetComponentsInChildren<Collider>()) Object.Destroy(c); foreach (var t in m.GetComponentsInChildren<Transform>()) if (t != m && t.name.ToLowerInvariant().Contains("barrel")) { barrel = t; break; }
            foreach (var r in m.GetComponentsInChildren<Renderer>(true)) { var l = r.sharedMaterials; for (int i = 0; i < l.Length; i++) l[i] = ShipDress.Mat(l[i] == null ? "wood" : l[i].name.Replace(" (Instance)", ""), ship.state.look ?? Plain_); r.sharedMaterials = l; } return m.gameObject;
        }
        static GameObject Child(GameObject p, string n) { var g = new GameObject(n); g.transform.SetParent(p.transform, false); return g; }
        static void Put(GameObject g, Mesh m, Material mat) { g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.On; }
        public void Show(Ship.Gun g)
        {
            // (kicked in quickly but with weight; out again with a push)
            _root.localRotation = Quaternion.Euler(0, g.c.yaw + g.yaw, 0); _slide.localPosition = new Vector3(0, 0, (Mathf.SmoothStep(0, 1, g.run) - 1) * Ship.Slide * _scale); if (_barrel != null) _barrel.localRotation = Quaternion.Euler(-g.pitch, 0, 0) * _rest; if (_farBarrel != null) _farBarrel.localRotation = Quaternion.Euler(-g.pitch, 0, 0) * _rest;
            if (Time.time < _near) return; _near = Time.time + 0.5f; float d = (Drone.Eye - _root.position).sqrMagnitude; bool on = d < 260f * 260f; if (_far != null) { bool lite = d > (_far.activeSelf ? 42f * 42f : 48f * 48f); if (_far.activeSelf != lite) { _far.SetActive(lite); _close.SetActive(!lite); } } if (_go.activeSelf != on) _go.SetActive(on);
        }
        public void Gone() { if (_go != null) Object.Destroy(_go); _go = null; }

        // ------------------------------------------------------------------ made of

        static readonly Dictionary<Color, Material> _irons = new Dictionary<Color, Material>(); static Material _wood;
        static Material New(string name, Color c, float smooth, float metal) { var m = new Material(Resources.Load<Shader>("Shaders/Ship") ?? Shader.Find("Together/Painted") ?? Shader.Find("Universal Render Pipeline/Lit")) { name = name }; m.SetColor("_BaseColor", c); if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth); if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal); return m; }
        public static Material Iron(Color c) { if (_irons.TryGetValue(c, out var m) && m != null) return m; return _irons[c] = New("gun metal", c, 0.42f, 0.35f); }
        static Material Wood() { if (_wood != null) return _wood; _wood = New("gun carriage", new Color(0.46f, 0.20f, 0.13f), 0.28f, 0); return _wood; }

        sealed class Maker
        {
            readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); readonly List<Vector2> uv = new List<Vector2>(); readonly List<int> t = new List<int>();
            /// <summary>Turned on a lathe about a line: (along, radius) from one end to the other; a doubled point is a sharp edge.</summary>
            public void Turn(Vector3 at, Quaternion q, Vector2[] p, int seg)
            {
                int rows = p.Length, b = v.Count; float len = 0; for (int j = 0; j < rows; j++)
                {
                    var a0 = j > 0 && (p[j] - p[j - 1]).sqrMagnitude > 1e-10f ? p[j] - p[j - 1] : Vector2.zero; var a1 = j < rows - 1 && (p[j + 1] - p[j]).sqrMagnitude > 1e-10f ? p[j + 1] - p[j] : Vector2.zero; if (a0 == Vector2.zero) a0 = a1; if (a1 == Vector2.zero) a1 = a0; if (j > 0) len += (p[j] - p[j - 1]).magnitude;
                    var d = (a0.normalized + a1.normalized).normalized; var nn = new Vector2(-d.y, d.x);      // (along, outward)
                    for (int i = 0; i <= seg; i++) { float w = i * Mathf.PI * 2 / seg; var o = new Vector3(Mathf.Cos(w), Mathf.Sin(w), 0); v.Add(at + q * (o * p[j].y + Vector3.forward * p[j].x)); n.Add(q * (o * nn.y + Vector3.forward * nn.x)); uv.Add(new Vector2(len, w * Mathf.Max(0.05f, p[j].y))); }
                }
                for (int j = 0; j < rows - 1; j++) { if ((p[j + 1] - p[j]).sqrMagnitude < 1e-10f) continue; for (int i = 0; i < seg; i++) { int a = b + j * (seg + 1) + i, c = a + seg + 1; Tri(a, a + 1, c); Tri(a + 1, c + 1, c); } }
            }
            void Tri(int a, int b, int c) { var f = Vector3.Cross(v[b] - v[a], v[c] - v[a]); if (f.sqrMagnitude < 1e-14f) return; if (Vector3.Dot(f, n[a] + n[b] + n[c]) < 0) { t.Add(a); t.Add(c); t.Add(b); } else { t.Add(a); t.Add(b); t.Add(c); } }
            /// <summary>A board cut to an outline (z along, y up; going round), so thick across, its edges taken off.</summary>
            public void Board(float x, float thick, Vector2[] o, float bevel)
            {
                int m = o.Length; float area = 0; var mid = Vector2.zero; for (int i = 0; i < m; i++) { var a = o[i]; var b = o[(i + 1) % m]; area += a.x * b.y - b.x * a.y; mid += a / m; } float w = area > 0 ? 1 : -1; var inner = new Vector2[m];
                for (int i = 0; i < m; i++) { var e0 = (o[i] - o[(i + m - 1) % m]).normalized; var e1 = (o[(i + 1) % m] - o[i]).normalized; var n0 = new Vector2(-e0.y, e0.x) * w; var n1 = new Vector2(-e1.y, e1.x) * w; var s = n0 + n1; inner[i] = o[i] + s * (bevel / Mathf.Max(0.35f, 1 + Vector2.Dot(n0, n1))); }
                float h = thick / 2; for (int i = 0; i < m; i++)
                {
                    int k = (i + 1) % m; var e = (o[k] - o[i]).normalized; var outw = new Vector2(e.y, -e.x) * w; var no = new Vector3(0, outw.y, outw.x); Quad(P(x - h + bevel, o[i]), P(x + h - bevel, o[i]), P(x + h - bevel, o[k]), P(x - h + bevel, o[k]), no);
                    foreach (int s in new[] { -1, 1 }) Quad(P(x + s * (h - bevel), o[i]), P(x + s * h, inner[i]), P(x + s * h, inner[k]), P(x + s * (h - bevel), o[k]), (no + new Vector3(s, 0, 0)).normalized);
                }
                foreach (int s in new[] { -1, 1 }) foreach (var q in Ears(inner, w)) Quad3(P(x + s * h, inner[q.a]), P(x + s * h, inner[q.b]), P(x + s * h, inner[q.c]), new Vector3(s, 0, 0));
            }
            static Vector3 P(float x, Vector2 p) => new Vector3(x, p.y, p.x);
            static IEnumerable<(int a, int b, int c)> Ears(Vector2[] p, float w)
            {
                var l = new List<int>(); for (int i = 0; i < p.Length; i++) l.Add(i); float X(Vector2 a, Vector2 b, Vector2 c) => ((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x)) * w; int guard = 0;
                while (l.Count > 2 && guard++ < 200) for (int i = 0; i < l.Count; i++) { int a = l[(i + l.Count - 1) % l.Count], b = l[i], c = l[(i + 1) % l.Count]; if (X(p[a], p[b], p[c]) <= 1e-9f) continue; bool ok = true; foreach (int q in l) if (q != a && q != b && q != c && X(p[a], p[b], p[q]) >= 0 && X(p[b], p[c], p[q]) >= 0 && X(p[c], p[a], p[q]) >= 0) { ok = false; break; } if (!ok) continue; yield return (a, b, c); l.RemoveAt(i); break; }
            }
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 no) { int k = v.Count; foreach (var p in new[] { a, b, c, d }) { v.Add(p); n.Add(no); uv.Add(Mathf.Abs(no.x) > 0.7f ? new Vector2(p.z, p.y) : new Vector2(p.z + p.y * 0.01f, p.x)); } Tri(k, k + 1, k + 2); Tri(k, k + 2, k + 3); }
            void Quad3(Vector3 a, Vector3 b, Vector3 c, Vector3 no) { int k = v.Count; foreach (var p in new[] { a, b, c }) { v.Add(p); n.Add(no); uv.Add(new Vector2(p.z, p.y)); } Tri(k, k + 1, k + 2); }
            public Mesh Done(string name) { var m = new Mesh { name = name }; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateBounds(); m.RecalculateTangents(); m.UploadMeshData(true); return m; }
        }
        static Vector2 V(float a, float r) => new Vector2(a, r);
        public static Mesh Ball() { var m = new Maker(); var p = new Vector2[13]; for (int i = 0; i < 13; i++) { float a = Mathf.PI * i / 12f; p[i] = V(-Mathf.Cos(a) * 0.5f, Mathf.Sin(a) * 0.5f); } m.Turn(Vector3.zero, Quaternion.identity, p, 18); return m.Done("ball"); }

        static readonly Dictionary<Color, Material> _plain = new Dictionary<Color, Material>(); public static Material Plain(Color c) { if (_plain.TryGetValue(c, out var m) && m != null) return m; return _plain[c] = New("ship thing", c, 0.2f, 0); }
        static Mesh _plank, _rope;
        /// <summary>A plank a meter long (made longer by its scale), and a rope.</summary>
        public static Mesh Plank() { if (_plank != null) return _plank; var m = new Maker(); m.Board(0, 0.33f, new[] { V(-0.5f, -0.025f), V(-0.5f, 0.025f), V(0.5f, 0.025f), V(0.5f, -0.025f) }, 0.006f); return _plank = m.Done("plank"); }
        public static Mesh Rope() { if (_rope != null) return _rope; var m = new Maker(); m.Turn(Vector3.zero, Quaternion.identity, new[] { V(-0.5f, 0.018f), V(0.5f, 0.018f) }, 10); return _rope = m.Done("rope"); }

        class Set { public Mesh barrel, wood, fittings; } static readonly Dictionary<string, Set> _sets = new Dictionary<string, Set>();
        static Set Shapes(string kind)
        {
            if (_sets.TryGetValue(kind, out var s)) return s; s = new Set(); float z = ShipGuns.Of(kind).size, L = kind == "long" ? 1.72f : kind == "carronade" ? 0.98f : 1.42f, R = kind == "carronade" ? 0.23f : kind == "long" ? 0.205f : 0.215f, bore = kind == "carronade" ? 0.118f : 0.078f;
            var b = new Maker(); var p = new List<Vector2>(); float back = -0.78f;
            for (int i = 0; i <= 8; i++) { float a = Mathf.PI * i / 8f; if (i < 8) p.Add(V(back - 0.20f - Mathf.Cos(a) * 0.062f, Mathf.Sin(a) * 0.062f)); }      // (the knob, its neck, the breech's rounding)
            p.Add(V(back - 0.125f, 0.040f)); p.Add(V(back - 0.10f, 0.046f)); for (int i = 0; i <= 5; i++) { float a = Mathf.PI / 2 * i / 5f; p.Add(V(back - 0.09f * Mathf.Cos(a), Mathf.Lerp(0.05f, R * 1.02f, Mathf.Sin(a)))); }
            void Ring(float at, float r, float wide, float up) { p.Add(V(at, r)); p.Add(V(at, r)); for (int i = 0; i <= 4; i++) { float a = Mathf.PI * i / 4f; p.Add(V(at + wide * (0.5f - 0.5f * Mathf.Cos(a)), r + up * Mathf.Sin(a) + 0.002f)); } p.Add(V(at + wide, r)); p.Add(V(at + wide, r)); }
            float At(float u) => Mathf.Lerp(back, L, u); float Rad(float u) => u < 0.36f ? Mathf.Lerp(R * 1.02f, R * 0.95f, u / 0.36f) : u < 0.55f ? Mathf.Lerp(R * 0.88f, R * 0.83f, (u - 0.36f) / 0.19f) : Mathf.Lerp(R * 0.77f, R * 0.60f, (u - 0.55f) / 0.45f);
            Ring(At(0.015f), Rad(0), 0.055f, 0.026f); p.Add(V(At(0.20f), Rad(0.20f))); Ring(At(0.355f), Rad(0.355f), 0.04f, 0.016f); p.Add(V(At(0.38f), Rad(0.38f))); Ring(At(0.545f), Rad(0.545f), 0.04f, 0.014f); p.Add(V(At(0.58f), Rad(0.58f))); Ring(At(0.86f), Rad(0.86f), 0.028f, 0.012f);
            for (int i = 0; i <= 6; i++) { float k = i / 6f; p.Add(V(At(0.885f + 0.10f * k), Rad(0.89f) + 0.036f * Mathf.Sin(k * Mathf.PI * 0.62f))); } p.Add(V(L, Rad(0.99f) * 1.02f)); p.Add(V(L + 0.012f, Rad(0.99f) * 0.94f)); p.Add(V(L + 0.012f, bore * 1.1f)); p.Add(V(L + 0.012f, bore * 1.1f)); p.Add(V(L - 0.012f, bore)); p.Add(V(L - 0.012f, bore)); p.Add(V(L - 0.55f, bore)); p.Add(V(L - 0.55f, bore)); p.Add(V(L - 0.56f, 0.001f));
            for (int i = 0; i < p.Count; i++) p[i] *= z; b.Turn(Vector3.zero, Quaternion.identity, p.ToArray(), 32); float tr = 0.075f; foreach (int d in new[] { -1, 1 }) b.Turn(Vector3.zero, Quaternion.Euler(0, 90 * d, 0), new[] { V(R * 0.6f, tr), V(0.36f, tr), V(0.37f, tr), V(0.385f, tr * 0.86f), V(0.385f, tr * 0.86f), V(0.385f, 0.001f) }.Scaled(z), 20); s.barrel = b.Done("barrel " + kind);
            // the carriage: two stepped cheeks, a bed, two axles, four trucks
            var w = new Maker(); var cheek = new[] { V(0.42f, 0.20f), V(0.46f, 0.26f), V(0.46f, 0.70f), V(0.42f, 0.745f), V(0.10f, 0.745f), V(0.075f, 0.715f), V(-0.075f, 0.715f), V(-0.10f, 0.745f), V(-0.20f, 0.745f), V(-0.22f, 0.60f), V(-0.42f, 0.60f), V(-0.44f, 0.47f), V(-0.62f, 0.47f), V(-0.64f, 0.35f), V(-0.82f, 0.35f), V(-0.86f, 0.31f), V(-0.86f, 0.20f), V(-0.52f, 0.20f), V(-0.40f, 0.245f), V(0.02f, 0.245f), V(0.14f, 0.20f) }.Scaled(z);
            foreach (int d in new[] { -1, 1 }) w.Board(d * 0.29f * z, 0.10f * z, cheek, 0.012f); w.Board(0, 0.48f * z, new[] { V(-0.80f, 0.215f), V(-0.80f, 0.285f), V(0.40f, 0.285f), V(0.40f, 0.215f) }.Scaled(z), 0.01f); w.Board(0, 0.44f * z, new[] { V(-0.52f, 0.285f), V(-0.30f, 0.44f), V(-0.24f, 0.44f), V(-0.24f, 0.285f) }.Scaled(z), 0.01f);
            foreach (var (az, r) in new[] { (0.28f, 0.165f), (-0.68f, 0.15f) }) foreach (int d in new[] { -1, 1 }) { var at = new Vector3(0, r, az) * z; w.Turn(at, Quaternion.Euler(0, 90 * d, 0), new[] { V(0, 0.055f), V(0.52f, 0.05f), V(0.53f, 0.05f), V(0.545f, 0.04f), V(0.545f, 0.001f) }.Scaled(z), 16); w.Turn(at, Quaternion.Euler(0, 90 * d, 0), new[] { V(0.355f, 0.05f), V(0.355f, r - 0.02f), V(0.355f, r - 0.02f), V(0.375f, r), V(0.375f, r), V(0.455f, r), V(0.455f, r), V(0.475f, r - 0.02f), V(0.475f, r - 0.02f), V(0.475f, 0.05f) }.Scaled(z), 28); }
            s.wood = w.Done("carriage " + kind);
            // iron: straps over the trunnions, bolts, a ring at each cheek for the tackle
            var f = new Maker(); foreach (int d in new[] { -1, 1 })
            {
                f.Board(d * 0.29f * z, 0.06f * z, new[] { V(-0.15f, 0.747f), V(-0.15f, 0.762f), V(-0.085f, 0.768f), V(-0.06f, 0.845f), V(0, 0.866f), V(0.06f, 0.845f), V(0.085f, 0.768f), V(0.15f, 0.762f), V(0.15f, 0.747f) }.Scaled(z), 0.004f);
                foreach (var q in new[] { V(0.36f, 0.55f), V(0.30f, 0.33f), V(-0.30f, 0.45f), V(-0.55f, 0.33f) }) f.Turn(new Vector3(d * 0.338f, q.y, q.x) * z, Quaternion.Euler(0, 90 * d, 0), new[] { V(0, 0.024f), V(0.008f, 0.024f), V(0.018f, 0.016f), V(0.021f, 0.001f) }.Scaled(z), 14);
                f.Turn(new Vector3(d * 0.29f, 0.41f, 0.462f) * z, Quaternion.identity, new[] { V(0, 0.05f), V(0.012f, 0.05f), V(0.02f, 0.036f), V(0.02f, 0.001f) }.Scaled(z), 18);
                for (int k = 0; k < 16; k++) { float a = k * Mathf.PI / 8, a2 = (k + 1) * Mathf.PI / 8; Vector3 o = new Vector3(d * 0.352f, 0.47f, -0.12f), x = o + new Vector3(0.0f, Mathf.Cos(a), Mathf.Sin(a)) * 0.055f, y = o + new Vector3(0, Mathf.Cos(a2), Mathf.Sin(a2)) * 0.055f; f.Turn(x * z, Quaternion.LookRotation(y - x), new[] { V(0, 0.009f), V((y - x).magnitude, 0.009f) }.Scaled(z), 8); }
            }
            s.fittings = f.Done("fittings " + kind); return _sets[kind] = s;
        }
    }
    static class Scales { public static Vector2[] Scaled(this Vector2[] p, float z) { for (int i = 0; i < p.Length; i++) p[i] *= z; return p; } }
}
