using System.Collections.Generic;
using Together.Net;
using UnityEngine;

namespace Together.Games
{
    /// <summary>A target in target practice (my own paint landing on it scores).</summary>
    public class FightTarget : MonoBehaviour
    {
        public int index;
        public bool down;
    }

    /// <summary>A flag's cloth: it flies from its pole, and ripples.</summary>
    public class FlagCloth : MonoBehaviour
    {
        Mesh _mesh; Vector3[] _rest, _now;
        float _gust = 0.4f, _ran;
        const int NX = 10, NY = 6;
        public const float Wide = 0.9f, High = 0.55f;

        public static GameObject Make(Transform parent, Material mat)
        {
            var go = new GameObject("Cloth");
            go.transform.SetParent(parent, false);
            var c = go.AddComponent<FlagCloth>();
            var verts = new Vector3[(NX + 1) * (NY + 1)]; var uv = new Vector2[verts.Length]; var tris = new List<int>();
            for (int y = 0; y <= NY; y++)
                for (int x = 0; x <= NX; x++)
                {
                    verts[y * (NX + 1) + x] = new Vector3(x * Wide / NX, -y * High / NY, 0);
                    uv[y * (NX + 1) + x] = new Vector2(x / (float)NX, 1 - y / (float)NY);
                }
            for (int y = 0; y < NY; y++)
                for (int x = 0; x < NX; x++)
                {
                    int a = y * (NX + 1) + x, b = a + 1, d = a + NX + 1, e = d + 1;
                    tris.AddRange(new[] { a, b, d, b, e, d, a, d, b, b, d, e });      // (both sides)
                }
            c._mesh = new Mesh { name = "Flag" }; c._mesh.MarkDynamic();
            c._rest = verts; c._now = (Vector3[])verts.Clone();
            c._mesh.vertices = verts; c._mesh.uv = uv; c._mesh.triangles = tris.ToArray(); c._mesh.RecalculateNormals();
            go.AddComponent<MeshFilter>().sharedMesh = c._mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        void Update()
        {
            using var tookHere = Hitches.Took("games");
            if (_mesh == null || NetGame.Headless) return;
            // (the wind that goes through the grass: in a gust it stands out and runs quicker, in a lull it hangs and only stirs)
            float g = Together.World.Winds.At(transform.position.x, transform.position.z); _gust = Mathf.Lerp(_gust, g, 1f - Mathf.Exp(-1.5f * Time.deltaTime)); _ran = (_ran + Time.deltaTime * (0.45f + 0.65f * _gust)) % 628.3185f; float t = _ran, wave = 0.45f + 0.75f * _gust, sag = 0.30f * (1f - _gust);
            for (int i = 0; i < _rest.Length; i++)
            {
                var p = _rest[i]; float along = p.x / Wide;
                p.z = (Mathf.Sin(p.x * 7f - t * 5.2f + p.y * 2f) * 0.07f + Mathf.Sin(p.x * 3.1f - t * 3.1f) * 0.05f) * along * wave;
                p.y += Mathf.Sin(p.x * 5f - t * 4.1f) * 0.025f * along * wave - (0.06f + sag) * along * along; p.x *= 1f - 0.35f * sag * along;
                _now[i] = p;
            }
            _mesh.vertices = _now; _mesh.RecalculateNormals(); _mesh.RecalculateBounds();
        }
    }

    public static partial class Fight
    {
        /// <summary>What stands on the field during a fight: paint crates, flags, the hill's ring of light, targets.
        /// Every game makes its own from how the referee says things stand.</summary>
        internal static class Things
        {
            static readonly List<GameObject> _crates = new List<GameObject>();
            static readonly Dictionary<int, GameObject> _targets = new Dictionary<int, GameObject>();
            static readonly GameObject[] _flags = new GameObject[2];
            static readonly GameObject[] _bases = new GameObject[2];
            static GameObject _hill;
            static Transform _root;
            static Material _glowPink, _glowTeal, _glowGold;
            static Mesh _tube;

            public static int TargetsUp => _targets.Count;
            public static int CratesUp => _crates.Count;
            public static bool HillUp => _hill != null && _hill.activeSelf;
            public static Vector3 FlagNow(int i) => _flags[i] != null ? _flags[i].transform.position : Vector3.zero;

            static Transform Root { get { if (_root == null) { var go = new GameObject("Paint fight"); Object.DontDestroyOnLoad(go); _root = go.transform; } return _root; } }

            static Material Glow(ref Material m, Color c)
            {
                if (m != null) return m;
                var sh = Resources.Load<Shader>("Shaders/Beam") ?? Shader.Find("Together/Beam");
                if (sh == null) return m = Mess.PaintMaterial(0);
                m = new Material(sh) { name = "Fight glow" };
                m.SetColor("_Color", c); m.SetFloat("_Strength", 1.4f);
                return m;
            }

            /// <summary>An open tube standing on the ground, one unit across and one high (the Beam shader fades it upward).</summary>
            static Mesh Tube()
            {
                if (_tube != null) return _tube;
                const int N = 48;
                var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
                for (int i = 0; i <= N; i++)
                {
                    float a = i / (float)N * Mathf.PI * 2f; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    v.Add(d * 0.5f); v.Add(d * 0.5f + Vector3.up); n.Add(d); n.Add(d); uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0));
                }
                for (int i = 0; i < N; i++) { int a = i * 2; t.AddRange(new[] { a, a + 1, a + 2, a + 1, a + 3, a + 2, a, a + 2, a + 1, a + 1, a + 2, a + 3 }); }
                _tube = new Mesh { name = "Fight tube" };
                _tube.SetVertices(v); _tube.SetNormals(n); _tube.SetUVs(0, uv); _tube.SetTriangles(t, 0);
                return _tube;
            }

            static GameObject Light(Transform parent, Material m, float across, float high)
            {
                var go = new GameObject("Light"); go.transform.SetParent(parent, false);
                go.transform.localScale = new Vector3(across, high, across);
                go.AddComponent<MeshFilter>().sharedMesh = Tube();
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                return go;
            }

            /// <summary>A thing from the catalogue as scenery (no placing, no picking up), or null if there is no such model.</summary>
            static GameObject Model(string id, Transform parent, bool solid)
            {
                var prefab = Resources.Load<GameObject>("Catalogue/" + id);
                if (prefab == null) return null;
                var go = Object.Instantiate(prefab, parent);
                go.name = id;
                foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true)) if (mb != null) Object.Destroy(mb);
                if (!solid) foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
                return go;
            }

            static GameObject Shape(PrimitiveType kind, Transform parent, Vector3 at, Vector3 size, int colour, bool solid = false)
            {
                var go = GameObject.CreatePrimitive(kind);
                if (!solid) Object.Destroy(go.GetComponent<Collider>());
                go.transform.SetParent(parent, false); go.transform.localPosition = at; go.transform.localScale = size;
                go.GetComponent<Renderer>().sharedMaterial = Mess.PaintMaterial(colour);
                return go;
            }

            static GameObject MakeCrate(Vector3 at)
            {
                var go = new GameObject("Paint crate"); go.transform.SetParent(Root, false);
                go.transform.SetPositionAndRotation(at, Quaternion.Euler(0, (at.x * 37f + at.z * 91f) % 360f, 0));
                if (Model("paint_crate", go.transform, true) == null)
                {
                    Shape(PrimitiveType.Cube, go.transform, new Vector3(0, 0.2f, 0), new Vector3(0.62f, 0.4f, 0.42f), 10, true);
                    for (int i = 0; i < 6; i++) Shape(PrimitiveType.Sphere, go.transform, new Vector3(-0.2f + (i % 3) * 0.2f, 0.43f, i < 3 ? -0.09f : 0.09f), Vector3.one * 0.15f, (i * 2 + 1) % PaintGuns.Colours.Length);
                }
                if (!NetGame.Headless) Light(go.transform, Glow(ref _glowTeal, new Color(0.3f, 0.9f, 0.85f)), 0.9f, 7f);
                return go;
            }

            static GameObject MakeTarget(int index, Vector3 at)
            {
                var go = new GameObject("Target " + index); go.transform.SetParent(Root, false);
                // it faces the middle of the field (where the shooters mostly are)
                var to = FieldMid - at; to.y = 0;
                go.transform.SetPositionAndRotation(at, to.sqrMagnitude > 1f ? Quaternion.LookRotation(to) : Quaternion.identity);
                if (Model("fight_target", go.transform, false) == null)
                {
                    Shape(PrimitiveType.Cylinder, go.transform, new Vector3(0, 0.45f, 0), new Vector3(0.06f, 0.45f, 0.06f), 11);
                    int[] rings = { 10, 1, 10, 1, 3 };
                    for (int i = 0; i < rings.Length; i++)
                    {
                        float d = 0.9f * (1f - i / (float)rings.Length);
                        var ring = Shape(PrimitiveType.Cylinder, go.transform, new Vector3(0, 1.3f, 0.012f * i), new Vector3(d, 0.012f, d), rings[i]);
                        ring.transform.localRotation = Quaternion.Euler(90, 0, 0);
                    }
                }
                var box = go.AddComponent<BoxCollider>(); box.center = new Vector3(0, 1.3f, 0.02f); box.size = new Vector3(0.92f, 0.92f, 0.12f);
                var ft = go.AddComponent<FightTarget>(); ft.index = index;
                return go;
            }

            static GameObject MakeFlag(int team)
            {
                var go = new GameObject("Flag " + TeamNames[team]); go.transform.SetParent(Root, false);
                var pole = Model("fight_flag", go.transform, false);
                if (pole == null)
                {
                    Shape(PrimitiveType.Cylinder, go.transform, new Vector3(0, 1.15f, 0), new Vector3(0.035f, 1.15f, 0.035f), 10);
                    Shape(PrimitiveType.Sphere, go.transform, new Vector3(0, 2.33f, 0), Vector3.one * 0.08f, 3);
                    Shape(PrimitiveType.Cylinder, go.transform, new Vector3(0, 0.03f, 0), new Vector3(0.36f, 0.03f, 0.36f), 11);
                }
                var cloth = FlagCloth.Make(go.transform, Mess.PaintMaterial(TeamColours[team]));
                cloth.transform.localPosition = new Vector3(0.02f, 2.26f, 0);
                return go;
            }

            static GameObject MakeBase(int team)
            {
                var go = new GameObject("Base " + TeamNames[team]); go.transform.SetParent(Root, false);
                if (!NetGame.Headless) Light(go.transform, Glow(ref team == 0 ? ref _glowPink : ref _glowTeal, team == 0 ? new Color(1f, 0.45f, 0.7f) : new Color(0.3f, 0.9f, 0.85f)), 5f, 0.5f);
                return go;
            }

            static float _polesAt;
            /// <summary>A flag pole somebody has put up at home flies a flag too (its color is the pole's own, from its name).</summary>
            static void HomePoles()
            {
                if (NetGame.Headless || Time.unscaledTime < _polesAt) return;
                _polesAt = Time.unscaledTime + 2f;
                foreach (var pl in Together.Build.Placed.All.Values)
                {
                    if (pl == null || pl.catalogueId != "fight_flag" || pl.GetComponentInChildren<FlagCloth>() != null) continue;
                    int h = 0; foreach (char ch in pl.key ?? "") h = h * 31 + ch;
                    var cloth = FlagCloth.Make(pl.transform, Mess.PaintMaterial((h & 0x7fffffff) % 10));
                    cloth.transform.localPosition = new Vector3(0.02f, 2.26f, 0);
                }
            }

            public static void Tick()
            {
                HomePoles();
                bool on = Running;
                // paint crates
                bool crates = on && Crates.Count > 0;
                if (!crates && _crates.Count > 0) { foreach (var c in _crates) if (c != null) Object.Destroy(c); _crates.Clear(); }
                if (crates && _crates.Count != Crates.Count)
                {
                    foreach (var c in _crates) if (c != null) Object.Destroy(c);
                    _crates.Clear();
                    foreach (var at in Crates) _crates.Add(MakeCrate(at));
                }
                // targets
                if (_targets.Count > 0)
                {
                    List<int> gone = null;
                    foreach (var kv in _targets) if (!on || !Targets.ContainsKey(kv.Key)) (gone ??= new List<int>()).Add(kv.Key);
                    if (gone != null) foreach (int i in gone)
                    {
                        if (_targets[i] != null) { Sounds.Play("tock", _targets[i].transform.position + Vector3.up * 1.3f, 0.8f, 0.7f, 120f); Object.Destroy(_targets[i]); }
                        _targets.Remove(i);
                    }
                }
                if (on) foreach (var kv in Targets) if (!_targets.ContainsKey(kv.Key)) _targets[kv.Key] = MakeTarget(kv.Key, kv.Value);
                // flags and their bases
                bool flags = on && R.mode == "flag";
                for (int i = 0; i < 2; i++)
                {
                    if (!flags) { if (_flags[i] != null) { Object.Destroy(_flags[i]); _flags[i] = null; } if (_bases[i] != null) { Object.Destroy(_bases[i]); _bases[i] = null; } continue; }
                    if (_flags[i] == null) _flags[i] = MakeFlag(i);
                    if (_bases[i] == null) _bases[i] = MakeBase(i);
                    _bases[i].transform.position = Flags[i].home + Vector3.up * 0.03f;
                    var net = NetGame.Instance;
                    var carrier = Flags[i].carrier >= 0 && net != null ? net.TransformOfPlayer((byte)Flags[i].carrier) : null;
                    if (carrier != null) _flags[i].transform.SetPositionAndRotation(carrier.position - carrier.forward * 0.22f + Vector3.up * 0.25f, Quaternion.Euler(0, carrier.eulerAngles.y + 90f, 0));
                    else _flags[i].transform.SetPositionAndRotation(Flags[i].at, Quaternion.Euler(0, i * 180f, 0));
                }
                // the hill
                bool hill = on && R.mode == "hill" && HillUntil > 0;
                if (!hill) { if (_hill != null) { Object.Destroy(_hill); _hill = null; } }
                else
                {
                    if (_hill == null)
                    {
                        _hill = new GameObject("Hill"); _hill.transform.SetParent(Root, false);
                        if (!NetGame.Headless)
                        {
                            Light(_hill.transform, Glow(ref _glowGold, new Color(1f, 0.82f, 0.35f)), HillRadius * 2f, 1.1f);
                            Light(_hill.transform, _glowGold, 0.7f, 40f);
                        }
                    }
                    _hill.transform.position = Hill + Vector3.up * 0.03f;
                }
            }
        }
    }
}
