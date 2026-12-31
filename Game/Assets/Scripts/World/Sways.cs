using System.Collections.Generic;
using Together.Avatars;
using Together.Build;
using Together.Moving;
using Together.Net;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// What hangs, hangs loose: pendants, chandeliers, lanterns, plants, hammocks, curtains, bunting, washing. Outdoors they go with the
    /// wind that goes through the grass and the trees (Winds), each a little after its own fashion; indoors they hang still, give when
    /// somebody goes by close and come to rest again, and curtains stir by a door that stands open to the outside. Aboard a ship they
    /// hang straight down while she leans. Only what is near moves, and only while something moves it; else the thing is drawn as it
    /// always was. The thing itself is never touched: where it stands, what it is saved as, what one points at and the light it gives
    /// all stay as they are (a lamp's light neither wavers nor wanders). What is seen is a second skin over it, bent by a bone or a few.
    /// </summary>
    [DefaultExecutionOrder(600)]      // (once everybody and every ship is where they are this frame)
    public sealed class Sways : MonoBehaviour
    {
        enum How { Hangs, Rocks, Cloth }      // (from one point, any way; from two, to and fro; from a line, all along it)
        /// <summary>wind, air, most: how many degrees in a full gust, for each meter a second somebody goes by with, and at the very most. still: what of it does not move, by its paint; only: what alone does. wall: it hangs flat before a wall and can't go into it.</summary>
        sealed class Kind { public How how; public float wind, air, most; public string[] still, only; public bool wall, seat; }
        static Kind K(How how, float wind, float air, float most, string[] still = null, string[] only = null, bool wall = false, bool seat = false) => new Kind { how = how, wind = wind, air = air, most = most, still = still, only = only, wall = wall, seat = seat };
        static readonly string[] Metal = { "metal_" }, Curtain = { "fabric_" }, Lines = { "fabric_land_rope", "wood_" };
        static readonly Dictionary<string, Kind> Kinds = new Dictionary<string, Kind>
        {
            ["lamp_pendant_glass"] = K(How.Hangs, 5, 1.5f, 8), ["lamp_pendant_rattan"] = K(How.Hangs, 5, 1.5f, 8), ["modern_ceiling_lamp_01"] = K(How.Hangs, 3, 0.8f, 5), ["hanging_industrial_lamp"] = K(How.Hangs, 3, 0.8f, 5),
            ["chandelier_01"] = K(How.Hangs, 1.6f, 0.4f, 3), ["chandelier_02"] = K(How.Hangs, 1.6f, 0.4f, 3), ["chandelier_03"] = K(How.Hangs, 1.6f, 0.4f, 3), ["chinese_chandelier"] = K(How.Hangs, 2, 0.5f, 3.5f), ["lantern_chandelier_01"] = K(How.Hangs, 2, 0.5f, 4),
            ["lantern_red_silk"] = K(How.Hangs, 7, 2, 9), ["lantern_palace"] = K(How.Hangs, 4, 1.2f, 6), ["plant_hanging"] = K(How.Hangs, 4, 1.3f, 6), ["samambaia"] = K(How.Hangs, 4, 1.3f, 6),
            ["egg_chair_hanging"] = K(How.Hangs, 1.5f, 0.5f, 2.5f, Metal, null, false, true), ["zybka"] = K(How.Hangs, 1.5f, 0.6f, 3, new[] { "wood_birch_pole", "paint_bark_mark", "metal_" }, null, false, true),
            ["caged_hanging_light"] = K(How.Rocks, 2, 0.6f, 3), ["hammock_stand"] = K(How.Rocks, 4, 1, 5, new[] { "wood_" }, null, false, true), ["rede_hammock"] = K(How.Rocks, 4, 1, 6, Metal, null, false, true), ["swing_seat"] = K(How.Rocks, 3, 0.8f, 4, new[] { "wood_porch_beam" }, null, false, true),
            ["shore_washing_a"] = K(How.Cloth, 24, 6, 30, Lines, Curtain), ["shore_washing_b"] = K(How.Cloth, 24, 6, 30, Lines, Curtain), ["bandeirinhas"] = K(How.Cloth, 26, 6, 32, null, new[] { "fabric_tissue" }),
            ["curtains_cloth_closed"] = K(How.Cloth, 6, 2.2f, 7, null, Curtain, true), ["curtains_cloth_closed_small"] = K(How.Cloth, 7, 2.6f, 8, null, Curtain, true), ["curtains_cloth_closed_wide"] = K(How.Cloth, 6, 2.2f, 7, null, Curtain, true),
            ["curtains_cloth_open"] = K(How.Cloth, 6, 2.2f, 7, null, Curtain, true), ["curtains_cloth_open_small"] = K(How.Cloth, 7, 2.6f, 8, null, Curtain, true), ["curtains_cloth_open_wide"] = K(How.Cloth, 6, 2.2f, 7, null, Curtain, true), ["curtains_pair"] = K(How.Cloth, 6, 2.4f, 7, null, Curtain, true),
            ["bathtub_curtain"] = K(How.Cloth, 2, 1.2f, 3, null, new[] { "fabric_curtain" }), ["wall_tapestry"] = K(How.Cloth, 2, 0.8f, 2.5f, new[] { "wood_" }, null, true),
        };

        /// <summary>How near a thing moves (meters), where it has come to rest again, and how many at a time at most.</summary>
        const float Near = 25f, Far = 31f; const int Most = 26, Folds = 4;

        /// <summary>One shape with its bones' shares, for every thing of that model.</summary>
        sealed class Shape { public Mesh[] from, to; public Vector3[] pins; public Vector3 thick; public float tall, half; public Vector3 mid; public Bounds box; }
        sealed class Hung
        {
            public Transform t; public Placed placed; public Kind k; public Shape s; public MeshRenderer[] was; public MeshFilter[] f; public Transform root; public Transform[] bones; public SkinnedMeshRenderer[] skin; public Quaternion upright;
            public Spring3 sway; public readonly Spring[] fold = new Spring[Folds]; public float near, seed, calm, draft, draftWant, still, lookAt, sideAt, paintAt; public int side; public bool on, open, no; public Ships.Ship ship;
        }

        static readonly Dictionary<string, Kind> _byId = new Dictionary<string, Kind>(); static readonly Dictionary<Mesh, Shape> _shapes = new Dictionary<Mesh, Shape>();
        readonly Dictionary<Transform, Hung> _of = new Dictionary<Transform, Hung>(); readonly List<Hung> _all = new List<Hung>(); int _seen = -1, _child, _active, _turn; float _again; Transform _street; bool _made;
        /// <summary>For checking: how many hanging things there are, and how many move now.</summary>
        public static int Count => _one == null ? 0 : _one._all.Count; public static int Moving => _one == null ? 0 : _one._active; static Sways _one;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin() { if (NetGame.Headless || _one != null) return; _one = new GameObject("Sways").AddComponent<Sways>(); DontDestroyOnLoad(_one.gameObject); }

        static Kind Of(string id)
        {
            if (string.IsNullOrEmpty(id)) return null; if (_byId.TryGetValue(id, out var k)) return k; int cut = id.IndexOfAny(Cuts); Kinds.TryGetValue(cut < 0 ? id : id.Substring(0, cut), out k); return _byId[id] = k;
        }
        static readonly char[] Cuts = { '#', '~', '@' };

        // ---- finding them
        void Look()
        {
            // what stands in the houses: gone through when their number has changed, and now and then
            if (Time.unscaledTime > _again && (Placed.All.Count != _seen || Time.unscaledTime > _again + 6f))
            { _again = Time.unscaledTime + 1.5f; _seen = Placed.All.Count; foreach (var p in Placed.All.Values) if (p != null && Of(p.catalogueId) is Kind k && !_of.ContainsKey(p.transform)) Add(p.transform, p, k); }
            // what stands along the streets: a few of them each frame
            if (_street == null) { var town = Town.Town.One; if (town == null || town.things == null) return; _street = town.things.transform.Find("Things"); if (_street == null) return; }
            int n = _street.childCount; for (int i = 0; i < 30 && i < n; i++) { if (++_child >= n) _child = 0; var t = _street.GetChild(_child); if (t.TryGetComponent<Town.TownThing>(out var q) && Of(q.id) is Kind k && !_of.ContainsKey(t)) Add(t, null, k); }
        }
        void Add(Transform t, Placed p, Kind k) { var h = new Hung { t = t, placed = p, k = k, seed = Random.value, calm = 1 }; _of[t] = h; _all.Add(h); }
        void Drop(int i) { var h = _all[i]; Rest(h); if (h.root != null) Destroy(h.root.gameObject); _of.Remove(h.t); _all[i] = _all[_all.Count - 1]; _all.RemoveAt(_all.Count - 1); }

        // ---- its second skin
        bool Make(Hung h)
        {
            var ups = h.t.InverseTransformDirection(Vector3.up); var a = new Vector3(Mathf.Abs(ups.x), Mathf.Abs(ups.y), Mathf.Abs(ups.z)); var up = a.y >= a.x && a.y >= a.z ? Vector3.up * Mathf.Sign(ups.y) : a.z >= a.x ? Vector3.forward * Mathf.Sign(ups.z) : Vector3.right * Mathf.Sign(ups.x);
            h.upright = Quaternion.FromToRotation(Vector3.up, up); var size = h.t.lossyScale; if (size.x <= 0 || size.y <= 0 || size.z <= 0) return false;
            var rs = new List<MeshRenderer>(); var fs = new List<MeshFilter>();
            foreach (var r in h.t.GetComponentsInChildren<MeshRenderer>())
            {
                var f = r.GetComponent<MeshFilter>(); if (f == null || f.sharedMesh == null) continue; if (r.GetComponentInParent<Placed>() is Placed owner && owner.transform != h.t) continue;
                if (!f.sharedMesh.isReadable || r.isPartOfStaticBatch || (r.lightmapIndex >= 0 && r.lightmapIndex < 65534)) return false; rs.Add(r); fs.Add(f);      // (light painted on it where it hangs: it stays as it is)
            }
            if (rs.Count == 0) return false; h.was = rs.ToArray(); h.f = fs.ToArray();
            if (h.root == null) { h.root = new GameObject("sways").transform; h.root.SetParent(transform, false); } h.root.SetPositionAndRotation(h.t.position, h.t.rotation * h.upright); h.root.localScale = size;
            if (!_shapes.TryGetValue(h.f[0].sharedMesh, out h.s) || !Same(h)) { h.s = Weigh(h); if (h.s == null) return false; _shapes[h.f[0].sharedMesh] = h.s; }
            if (h.bones != null) foreach (var b in h.bones) if (b != null && b != h.root) Destroy(b.gameObject); if (h.skin != null) foreach (var q in h.skin) if (q != null) Destroy(q.gameObject);
            h.bones = new Transform[h.s.pins.Length + 1]; h.bones[0] = h.root; for (int i = 0; i < h.s.pins.Length; i++) { var b = new GameObject("bone").transform; b.SetParent(h.root, false); b.localPosition = h.s.pins[i]; h.bones[i + 1] = b; }
            h.skin = new SkinnedMeshRenderer[h.was.Length]; for (int i = 0; i < h.was.Length; i++)
            {
                var r = h.was[i]; var g = new GameObject("skin") { layer = r.gameObject.layer }; g.transform.SetParent(h.root, false); var s = g.AddComponent<SkinnedMeshRenderer>(); s.enabled = false; s.sharedMesh = h.s.to[i]; s.bones = h.bones; s.rootBone = h.root; s.quality = SkinQuality.Bone4; s.updateWhenOffscreen = false; s.skinnedMotionVectors = false;
                s.localBounds = h.s.box; s.shadowCastingMode = r.shadowCastingMode; s.receiveShadows = r.receiveShadows; s.lightProbeUsage = r.lightProbeUsage; s.reflectionProbeUsage = r.reflectionProbeUsage; s.probeAnchor = r.probeAnchor; s.renderingLayerMask = r.renderingLayerMask; h.skin[i] = s;
            }
            return true;
        }
        static bool Same(Hung h) { if (h.s.from.Length != h.f.Length) return false; for (int i = 0; i < h.f.Length; i++) if (h.f[i] == null || h.s.from[i] != h.f[i].sharedMesh) return false; return true; }

        static bool Named(Material m, string[] any) { if (m == null) return false; foreach (var a in any) if (m.name.StartsWith(a, System.StringComparison.Ordinal)) return true; return false; }

        /// <summary>Which of its points move, and with which bone: worked out once for a model.</summary>
        static Shape Weigh(Hung h)
        {
            const int Bins = 48; int n = h.f.Length; var k = h.k; var s = new Shape { from = new Mesh[n], to = new Mesh[n] }; var at = new Vector3[n][]; var loose = new bool[n][]; var into = new Matrix4x4[n]; Bounds all = default, moved = default; bool any = false, anyMoved = false; var toRoot = h.root.worldToLocalMatrix;
            for (int i = 0; i < n; i++)
            {
                var m = s.from[i] = h.f[i].sharedMesh; into[i] = toRoot * h.was[i].transform.localToWorldMatrix; var v = m.vertices; var go = loose[i] = new bool[v.Length]; for (int j = 0; j < v.Length; j++) { v[j] = into[i].MultiplyPoint3x4(v[j]); if (!any) { all = new Bounds(v[j], Vector3.zero); any = true; } else all.Encapsulate(v[j]); } at[i] = v;
                var mats = h.was[i].sharedMaterials; for (int q = 0; q < m.subMeshCount; q++)
                {
                    var mat = q < mats.Length ? mats[q] : null; if (k.still != null && Named(mat, k.still) || k.only != null && !Named(mat, k.only)) continue;
                    foreach (int j in m.GetIndices(q)) { go[j] = true; if (!anyMoved) { moved = new Bounds(v[j], Vector3.zero); anyMoved = true; } else moved.Encapsulate(v[j]); }
                }
            }
            if (!anyMoved) return null; bool wide = moved.size.x >= moved.size.z; s.thick = wide ? Vector3.forward : Vector3.right; float x0 = wide ? moved.min.x : moved.min.z, len = Mathf.Max(0.01f, wide ? moved.size.x : moved.size.z); s.tall = Mathf.Max(0.1f, moved.size.y); s.half = Mathf.Max(moved.extents.x, moved.extents.z); s.mid = moved.center;
            float[] tops = null; float U(Vector3 p) => ((wide ? p.x : p.z) - x0) / len;
            if (k.how == How.Cloth)
            {
                // the line it hangs from, all along it: over each hand's breadth its highest point
                var raw = new float[Bins]; tops = new float[Bins]; for (int b = 0; b < Bins; b++) raw[b] = float.MinValue; for (int i = 0; i < n; i++) for (int j = 0; j < at[i].Length; j++) if (loose[i][j]) { int b = Mathf.Clamp((int)(U(at[i][j]) * Bins), 0, Bins - 1); raw[b] = Mathf.Max(raw[b], at[i][j].y); }
                for (int b = 0; b < Bins; b++) { float top = float.MinValue; for (int r = 1; r < Bins && top == float.MinValue; r++) for (int c = Mathf.Max(0, b - r); c <= Mathf.Min(Bins - 1, b + r); c++) top = Mathf.Max(top, raw[c]); tops[b] = top; }
                s.pins = new Vector3[Folds]; for (int f = 0; f < Folds; f++) { float u = (f + 0.5f) / Folds, w = x0 + u * len, y = tops[Mathf.Clamp((int)(u * Bins), 0, Bins - 1)]; s.pins[f] = wide ? new Vector3(w, y, moved.center.z) : new Vector3(moved.center.x, y, w); }
            }
            else s.pins = new[] { new Vector3(moved.center.x, moved.max.y, moved.center.z) };
            for (int i = 0; i < n; i++)
            {
                var v = at[i]; var w = new BoneWeight[v.Length]; for (int j = 0; j < v.Length; j++)
                {
                    if (!loose[i][j]) { w[j].weight0 = 1; continue; }
                    if (k.how != How.Cloth) { float g = Mathf.SmoothStep(0, 1, (moved.max.y - v[j].y) / 0.05f); w[j] = g >= 0.5f ? new BoneWeight { boneIndex0 = 1, weight0 = g, boneIndex1 = 0, weight1 = 1 - g } : new BoneWeight { boneIndex0 = 0, weight0 = 1 - g, boneIndex1 = 1, weight1 = g }; continue; }
                    // cloth: nothing at the line, more and more below it; and from one fold over into the next
                    float u = U(v[j]), top = tops[Mathf.Clamp((int)(u * Bins), 0, Bins - 1)], down = Mathf.SmoothStep(0, 1, (top - v[j].y) / Mathf.Min(0.7f, s.tall * 0.6f)), at4 = Mathf.Clamp(u * Folds - 0.5f, 0, Folds - 1.001f); int a = (int)at4; float over = Mathf.SmoothStep(0, 1, at4 - a);
                    w[j] = new BoneWeight { boneIndex0 = 1 + a, weight0 = down * (1 - over), boneIndex1 = 2 + a, weight1 = down * over, boneIndex2 = 0, weight2 = 1 - down };
                }
                var m = Instantiate(s.from[i]); m.name = s.from[i].name + " (sways)"; m.boneWeights = w; var bind = new Matrix4x4[s.pins.Length + 1]; bind[0] = into[i]; for (int p = 0; p < s.pins.Length; p++) bind[p + 1] = Matrix4x4.Translate(-s.pins[p]) * into[i]; m.bindposes = bind; m.UploadMeshData(false); s.to[i] = m;
            }
            s.box = new Bounds(all.center, all.size + Vector3.one * (s.tall * 0.5f)); return s;
        }

        // ---- shown bent, or as it was
        void Paint(Hung h)
        {
            h.paintAt = Time.unscaledTime + 0.25f;
            for (int i = 0; i < h.was.Length; i++)
            {
                var r = h.was[i]; var s = h.skin[i]; r.GetSharedMaterials(_mats); s.GetSharedMaterials(_mats2); bool same = _mats.Count == _mats2.Count; for (int m = 0; same && m < _mats.Count; m++) same = _mats[m] == _mats2[m]; if (!same) s.SetSharedMaterials(_mats);
                // (a color chosen for it lies over its paints one by one)
                if (r.HasPropertyBlock()) { r.GetPropertyBlock(_block); s.SetPropertyBlock(_block.isEmpty ? null : _block); for (int m = 0; m < _mats.Count; m++) { r.GetPropertyBlock(_block, m); s.SetPropertyBlock(_block.isEmpty ? null : _block, m); } } else if (s.HasPropertyBlock()) { s.SetPropertyBlock(null); for (int m = 0; m < _mats.Count; m++) s.SetPropertyBlock(null, m); }
            }
        }
        readonly List<Material> _mats = new List<Material>(), _mats2 = new List<Material>(); MaterialPropertyBlock _block;

        void Wake(Hung h)
        {
            if (h.on || h.no || _active >= Most) return; if (h.skin == null || !Same(h)) { if (_made) return; _made = true; if (!Make(h)) { h.no = true; return; } }
            h.on = true; h.still = 0; h.near = 0; h.sway.Set(Vector3.zero); for (int i = 0; i < Folds; i++) h.fold[i].Set(0); _active++; Paint(h);
        }
        void Rest(Hung h)
        {
            if (!h.on) return; h.on = false; _active--; if (h.skin != null) foreach (var s in h.skin) if (s != null) s.enabled = false; if (h.was != null) foreach (var r in h.was) if (r != null) r.forceRenderingOff = false;
        }

        // ---- what moves them
        struct Goer { public AvatarBody who; public Vector3 at, v; public bool seated; }
        readonly List<Goer> _goers = new List<Goer>();
        void People(float dt)
        {
            for (int i = _goers.Count - 1; i >= 0; i--) if (_goers[i].who == null || !_goers[i].who.gameObject.activeInHierarchy) { _goers[i] = _goers[_goers.Count - 1]; _goers.RemoveAt(_goers.Count - 1); }
            var all = AvatarBody.All; for (int i = 0; i < all.Count; i++)
            {
                var b = all[i]; if (b == null || !b.gameObject.activeInHierarchy) continue; int k = -1; for (int j = 0; j < _goers.Count; j++) if (_goers[j].who == b) { k = j; break; }
                var at = b.transform.position; if (k < 0) { _goers.Add(new Goer { who = b, at = at }); continue; }
                var g = _goers[k]; if (dt > 0) { var v = (at - g.at) / dt; v.y = 0; if (v.sqrMagnitude > 144f) v = Vector3.zero; g.v = Vector3.Lerp(g.v, v, 1f - Mathf.Exp(-8f * dt)); } g.at = at; g.seated = b.seated; _goers[k] = g;
            }
        }
        /// <summary>The push of whoever goes by: which way and how hard (degrees for each it gives by), and whether somebody sits in it.</summary>
        Vector3 Passing(Hung h, Vector3 mid, out bool taken)
        {
            taken = false; var sum = Vector3.zero; float reach = 0.85f, low = mid.y - (h.s?.tall ?? 1f) * 0.5f; var thick = h.root != null ? h.root.rotation * (h.s?.thick ?? Vector3.forward) : Vector3.zero; bool flat = h.k.how == How.Cloth && h.s != null;
            for (int i = 0; i < _goers.Count; i++)
            {
                var g = _goers[i]; var d = mid - g.at; float up = d.y; d.y = 0; if (up < -1.5f || up > 4f) continue; float off;
                if (flat) { float across = Vector3.Dot(d, thick), along = (d - thick * across).magnitude; off = Mathf.Max(Mathf.Abs(across), along - h.s.half); } else off = d.magnitude - (h.s != null ? Mathf.Min(h.s.half, 0.6f) : 0.3f);
                if (h.k.seat && g.seated && d.magnitude < 0.8f) taken = true; if (off > reach) continue; float speed = g.v.magnitude; if (speed < 0.15f) continue;
                float c = 1f - Mathf.Clamp01(off / reach), touch = low < g.at.y + 1.8f ? 1f : 0.35f; sum += g.v * (Mathf.Min(1f, 4f / speed) * c * c * touch);
            }
            return sum * h.k.air;
        }

        /// <summary>Is there sky over it?</summary>
        bool Sky(Vector3 at, Transform own)
        {
            int n = Physics.RaycastNonAlloc(at, Vector3.up, _hits, 60f, ~0, QueryTriggerInteraction.Ignore); for (int i = 0; i < n; i++) if (own == null || !_hits[i].collider.transform.IsChildOf(own)) return false; return true;
        }
        readonly RaycastHit[] _hits = new RaycastHit[12];
        /// <summary>A door near it stands open to the outside: how much of the wind comes in.</summary>
        float Draft(Vector3 at)
        {
            float best = 0; var all = Door.All; for (int i = 0; i < all.Count; i++)
            {
                var d = all[i]; if (d == null || !d.Ajar) continue; var o = d.Doorway - at; if (Mathf.Abs(o.y) > 2.4f) continue; o.y = 0; float m = 1f - o.magnitude / 6.5f; if (m <= best) continue; var way = Vector3.Cross(d.Along, Vector3.up).normalized * 1.3f; if (Sky(d.Doorway + way, null) || Sky(d.Doorway - way, null)) best = m;
            }
            return best;
        }
        /// <summary>Which side of a curtain the wall is on: it goes only the other way. (0: no wall, or not to be told.)</summary>
        int Room(Hung h)
        {
            var n = h.root.rotation * h.s.thick; var mid = h.root.TransformPoint(h.s.mid); int a = 0, b = 0; for (int i = -1; i <= 1; i++) { var p = mid + Vector3.up * (h.s.tall * 0.42f * i); if (Wall(p, n, h.t)) a++; if (Wall(p, -n, h.t)) b++; } return a > b ? -1 : b > a ? 1 : 0;
        }
        bool Wall(Vector3 at, Vector3 way, Transform own) { int n = Physics.RaycastNonAlloc(at - way * 0.05f, way, _hits, 0.45f, ~0, QueryTriggerInteraction.Ignore); for (int i = 0; i < n; i++) if (!_hits[i].collider.transform.IsChildOf(own) && _hits[i].collider.GetComponentInParent<AvatarBody>() == null) return true; return false; }

        void LateUpdate()
        {
            using var tookHere = Hitches.Took("cloth and cushions");
            float dt = Mathf.Min(Time.deltaTime, 0.05f); _made = false; if (_block == null) _block = new MaterialPropertyBlock(); if (BuildMode.Active) { for (int i = 0; i < _all.Count; i++) Rest(_all[i]); return; }      // (building: everything is just what it is)
            Look(); People(dt); var eye = Fly.Drone.Eye; float now = Time.time, blow = Mathf.Clamp01(Shader.GetGlobalFloat(Blow)); var me = Media.Radio.LocalPlayer();
            // those at rest: a few of them each frame are asked whether anything moves them
            int ask = Mathf.Max(6, _all.Count / 12); for (int c = 0; c < ask && _all.Count > 0; c++)
            {
                if (++_turn >= _all.Count) _turn = 0; var h = _all[_turn]; if (h.t == null) { Drop(_turn); continue; } if (h.on || h.no) continue; var at = h.t.position; float d = (at - eye).sqrMagnitude; if (d > Near * Near || !h.t.gameObject.activeInHierarchy) continue;
                if (now > h.lookAt) { h.lookAt = now + 1.2f + h.seed; if (h.ship == null) h.ship = h.t.GetComponentInParent<Ships.Ship>(); h.open = h.ship == null && Sky(at + Vector3.up * 0.1f, h.t); h.draftWant = h.open || h.ship != null ? 0 : Draft(at); }
                if (h.skin == null && !_made && d < 100f) { _made = true; if (!Make(h)) { h.no = true; continue; } }      // (its second skin is ready before anybody goes by)
                bool rolls = h.ship != null && me != null && me.Aboard == h.ship; if (h.ship != null && !rolls) continue; if (h.open || h.draftWant > 0.02f || rolls || Passing(h, Mid(h), out _).sqrMagnitude > 0.02f) Wake(h);
            }
            for (int i = _all.Count - 1; i >= 0; i--) { var h = _all[i]; if (!h.on) continue; if (h.t == null) { Drop(i); continue; } Step(h, eye, now, blow, dt, me); }
        }
        static readonly int Blow = Shader.PropertyToID("_TgBlow");
        static Vector3 Mid(Hung h) => h.s != null && h.root != null ? h.t.position + h.t.rotation * h.upright * Vector3.Scale(h.s.mid, h.root.localScale) : h.t.position;

        void Step(Hung h, Vector3 eye, float now, float blow, float dt, Player.FirstPersonController me)
        {
            bool there = h.t.gameObject.activeInHierarchy && Same(h) && (h.ship == null || me != null && me.Aboard == h.ship); for (int i = 0; there && i < h.was.Length; i++) there = h.was[i] != null; if (!there) { Rest(h); return; }
            float far = (h.t.position - eye).magnitude; h.near = Mathf.MoveTowards(h.near, far < Near + 2 ? 1 : 0, dt * 0.7f); if (far > Far + 14) { Rest(h); return; }
            h.root.SetPositionAndRotation(h.t.position, h.t.rotation * h.upright); h.root.localScale = h.t.lossyScale;
            if (now > h.lookAt) { h.lookAt = now + 1.5f + h.seed; h.open = h.ship == null && Sky(h.t.position + Vector3.up * 0.1f, h.t); h.draftWant = h.open || h.ship != null ? 0 : Draft(h.t.position); } if (h.k.wall && now > h.sideAt) { h.sideAt = now + 5f; h.side = Room(h); }
            h.draft = Mathf.MoveTowards(h.draft, h.open ? 1f : h.draftWant * 0.45f, dt * 0.5f); if (now > h.paintAt) Paint(h);
            var mid = h.root.TransformPoint(h.s.mid); var push = Passing(h, mid, out bool taken); h.calm = Mathf.MoveTowards(h.calm, taken ? 0 : 1, dt * 1.2f); float much = h.near * h.calm, hz = Mathf.Clamp(0.5f / Mathf.Sqrt(h.s.tall * 0.8f), 0.4f, 1.1f), least = 0; var way = new Vector3(Winds.Way.x, 0, Winds.Way.y); var side = new Vector3(-way.z, 0, way.x);
            // a gust comes, it leans, and round that it swings a little at its own time (the shaders' sum: Wind.hlsl)
            float Lean(Vector3 at, float own) { float g = Winds.At(at.x, at.z); return (0.12f + 0.70f * g + (0.08f + 0.17f * g) * Mathf.Sin(now * 1.15f + own)) * (1f + 0.5f * blow); }
            if (h.k.how == How.Cloth)
            {
                var n = h.root.rotation * h.s.thick; float across = Vector3.Dot(push, n); across += (h.side != 0 ? h.side : 1) * 0.4f * (push - n * across).magnitude; float wind = Vector3.Dot(way, n); if (h.draft > 0 && !h.open) wind = h.side != 0 ? h.side : 1;      // (a draft lifts a curtain off its wall)
                for (int i = 0; i < Folds; i++)
                {
                    var pin = h.root.TransformPoint(h.s.pins[i]); float own = h.seed * 6.28f + i * 1.1f, aim = across; if (h.draft > 0.001f) aim += h.k.wind * h.draft * (Lean(pin, own) * wind + 0.16f * Mathf.Sin(now * 0.83f + own * 1.7f));
                    if (h.k.wall) { float m = h.side == 0 ? 1.2f : h.k.most; aim = h.side < 0 ? Mathf.Clamp(aim, -m, 0.3f) : h.side > 0 ? Mathf.Clamp(aim, -0.3f, m) : Mathf.Clamp(aim, -m, m); } else aim = Springs.Soft(aim, h.k.most);
                    aim *= much; h.fold[i].To(aim, hz * 1.1f, 0.55f, dt); float x = h.fold[i].x; if (h.k.wall && h.side != 0) x = h.side * Mathf.Max(h.side * x, -0.4f); least = Mathf.Max(least, Mathf.Abs(x), Mathf.Abs(h.fold[i].v) * 0.2f, Mathf.Abs(aim));
                    Bend(h, i, n, x);
                }
            }
            else
            {
                var aim = push; if (h.draft > 0.001f) aim += h.k.wind * h.draft * (way * Lean(mid, h.seed * 6.28f) + side * (0.15f * Mathf.Sin(now * 0.83f + h.seed * 10.7f)));
                if (h.ship != null) { var u = h.root.up; aim += new Vector3(u.x, 0, u.z) * (57.3f * 0.9f); }      // (she leans: it hangs straight down)
                float most = h.ship != null ? Mathf.Max(12f, h.k.most) : h.k.most; if (h.k.how == How.Rocks) { var n = h.root.rotation * h.s.thick; n.y = 0; n.Normalize(); aim = n * Vector3.Dot(aim, n); }
                float a = aim.magnitude; if (a > 1e-4f) aim *= Springs.Soft(a, most) / a; aim *= much; h.sway.To(aim, hz, 0.5f, dt); var x = h.sway.x; x.y = 0; float g = x.magnitude; least = Mathf.Max(g, h.sway.v.magnitude * 0.2f, aim.magnitude); if (g > 1e-4f) Bend(h, 0, x / g, g); else h.bones[1].localRotation = Quaternion.identity;
            }
            for (int i = 0; i < h.was.Length; i++) { bool on = h.was[i].enabled && h.was[i].gameObject.activeInHierarchy; if (h.skin[i].enabled != on) h.skin[i].enabled = on; if (!h.was[i].forceRenderingOff) h.was[i].forceRenderingOff = true; }
            // hanging still again, it is drawn as itself
            h.still = least < 0.02f ? h.still + dt : 0; if (h.still > 0.7f) Rest(h);
        }
        /// <summary>Its lower end goes this way (level, in the world) by so many degrees.</summary>
        static void Bend(Hung h, int bone, Vector3 way, float degrees) { var axis = Quaternion.Inverse(h.root.rotation) * Vector3.Cross(Vector3.down, way); h.bones[bone + 1].localRotation = Quaternion.AngleAxis(degrees, axis); }
    }
}
