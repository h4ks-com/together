using System.Collections.Generic;
using System.Linq;
using Together.Build;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.Town
{
    /// <summary>Everything along the town's streets. Within a stone's throw each is the real thing (to sit on, lean on,
    /// be lit by); further off it is drawn from its painted copy, many at a time; small things far off not at all.</summary>
    public class TownThings : MonoBehaviour
    {
        class Kind { public string id; public Mesh near, far; public float farAt, gone; public bool solid, park; public Impostor imp; public float size = 1, nearTo; public int tris, nd; public Matrix4x4[] d = new Matrix4x4[0]; public readonly List<Item> items = new List<Item>(); public Matrix4x4[] a = new Matrix4x4[0], b = new Matrix4x4[0], c = new Matrix4x4[0]; public int na, nb, nc; }      // (a whole, c the plain copy near enough to throw a shadow, b further)
        class Item { public TownPlan.Prop p; public Vector3 at; public Quaternion q; public Matrix4x4 m; public GameObject real; public Kind k; public int seen = -1; public float again; }
        readonly Dictionary<string, Kind> _kinds = new Dictionary<string, Kind>(); readonly List<Item> _all = new List<Item>();
        Town _town; Material _mat; Transform _root; float _next; bool _more; Vector3 _last = Vector3.one * 1e6f; bool _moved;
        readonly List<Kind> _unbaked = new List<Kind>();
        /// <summary>How small on the screen a thing may get before it is left out: under this many pixels high.</summary>
        public static float SmallestPx = 1.5f;
        static float PxPerRadian() { var c = Camera.main; return Screen.height / Mathf.Max(0.1f, (c != null ? c.fieldOfView : 60f) * Mathf.Deg2Rad); }
        /// <summary>Pictures for the next two kinds still without (a frame's work each, after the island stands).</summary>
        void Bake()
        {
            for (int n = 0; n < 2 && _unbaked.Count > 0; n++)
            {
                var k = _unbaked.OrderByDescending(x => x.items.Count).First(); _unbaked.Remove(k);
                k.imp = Together.World.StreetTrees.Far(k.id, k.size >= 12 ? 256 : 128) ?? Impostor.Make(k.near, k.size >= 12 ? 256 : k.size >= 4.5f ? 128 : 64); _moved = true;
            }
            if (_unbaked.Count == 0 && !_toldBaked) { _toldBaked = true; Debug.Log($"[Town] far-off pictures made for {_kinds.Values.Count(k => k.imp != null)} kinds of thing"); }
        }
        bool _toldBaked;
        /// <summary>Every kind has its far-off pictures (the loading screen waits for them: without, things far off pop in).</summary>
        public bool Baked => _unbaked.Count == 0;
        public static float RealAt = 42f;

        public void Begin(Town t, Material m) { _town = t; _mat = m; _root = new GameObject("Things").transform; _root.SetParent(transform, false); if (!Town.Blind) _lampsFar = new LampGlows(_root); foreach (var p in t.Plan.props) Put(p); }
        LampGlows _lampsFar;

        /// <summary>The turn that points a model's front (its +z) along a direction on the map; long things lie along it instead.</summary>
        public static Quaternion Turn(TownPlan.Prop p)
        {
            float r = p.rot * Mathf.Deg2Rad; var d = new Vector3(-Mathf.Cos(r), 0, -Mathf.Sin(r)); var q = Quaternion.LookRotation(d);
            return p.kind == "city_footbridge_span" || p.kind == "city_bridge_arch" || p.kind == "city_lamp_prom" ? q * Quaternion.Euler(0, 90, 0) : q;      // (their x runs along the way)
        }
        void Put(TownPlan.Prop p)
        {
            if (!_kinds.TryGetValue(p.kind, out var k))
            {
                _kinds[p.kind] = k = new Kind { id = p.kind, solid = p.kind.StartsWith("shore_") && !p.kind.StartsWith("shore_lamp") || p.kind.Contains("bridge") || p.kind == "city_landing" || p.kind == "city_lighthouse" || p.kind == "city_ferris" || p.kind == "city_crane" || Together.Park.ParkPiece.Is(p.kind), park = Together.Park.ParkPiece.Is(p.kind) };
                if (!Town.Blind)
                {
                    k.near = TownKit.Thing(p.kind); if (Resources.Load<GameObject>("Catalogue/" + p.kind + "_far") != null) k.far = TownKit.Thing(p.kind + "_far");
                    float size = k.near != null ? k.near.bounds.size.magnitude : 1; if (p.kind == "city_footbridge_span") k.far = Plank();
                    k.farAt = k.far != null ? Mathf.Clamp(size * 9f, 60, 130) : 1e6f; k.gone = size > 14 ? 1e6f : k.far != null ? Mathf.Clamp(size * 170f, 260, 2600) : Mathf.Clamp(size * 55f, 70, 330);
                    // once its pictures are made (Impostor), the real shape to here and its pictures beyond, until it is under a pixel or two
                    if (k.near != null) { k.size = Mathf.Max(k.near.bounds.size.y, 0.5f * k.near.bounds.size.magnitude); k.tris = (int)(k.near.GetIndexCount(0) / 3); }
                    k.nearTo = Mathf.Clamp(k.size * 12f, 40f, 160f); if (k.tris > 20000) k.nearTo = Mathf.Min(k.nearTo, 70f); else if (k.tris > 8000) k.nearTo = Mathf.Min(k.nearTo, 110f);
                    if (k.near != null) _unbaked.Add(k);
                }
            }
            float up = p.afloat ? p.up : _town.Land.At(p.P) + p.up; var it = new Item { p = p, at = PlanDoc.World(p.x, p.y, up), q = Turn(p), k = k }; it.m = Matrix4x4.TRS(it.at, it.q, Vector3.one); k.items.Add(it); _all.Add(it);
            if (k.solid) Real(it); _moved = true; if (_lampsFar != null && k.id.Contains("lamp")) _lampsFar.Changed();
        }
        static Mesh Plank() { var m = new TownMesh(); var c = new Color32(168, 124, 92, 0); void Box(float y0, float y1, float z0, float z1) { m.Quad(new Vector3(-3, y1, z0), new Vector3(3, y1, z0), new Vector3(3, y1, z1), new Vector3(-3, y1, z1), c, Vector3.up); m.Quad(new Vector3(-3, y0, z0), new Vector3(3, y0, z0), new Vector3(3, y1, z0), new Vector3(-3, y1, z0), c, Vector3.back); m.Quad(new Vector3(-3, y0, z1), new Vector3(3, y0, z1), new Vector3(3, y1, z1), new Vector3(-3, y1, z1), c, Vector3.forward); } Box(0.2f, 0.42f, -0.9f, 0.9f); Box(1.3f, 1.42f, 0.84f, 0.92f); Box(1.3f, 1.42f, -0.92f, -0.84f); return m.Make("span far"); }

        void Real(Item i)
        {
            var prefab = StreetBuilder.Prefab(i.k.id); if (prefab == null) return;
            i.real = Instantiate(prefab, i.at, i.q, _root); i.real.name = i.k.id; i.seen = -1; var t = i.real.AddComponent<TownThing>(); t.p = i.p; t.id = i.k.id; if (StreetSeller.Is(i.k.id)) i.real.AddComponent<StreetSeller>().kind = i.k.id;
            // a skate park's piece: what is ridden is its own made surface (smooth curves, lines to grind), always there
            if (i.k.park) { Together.Park.ParkPiece.Attach(i.real, i.k.id); foreach (var r in i.real.GetComponentsInChildren<Renderer>()) r.enabled = false; }
            else if (i.k.solid) { foreach (var c in i.real.GetComponentsInChildren<Collider>()) { c.enabled = false; Destroy(c); } foreach (var mf in i.real.GetComponentsInChildren<MeshFilter>()) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;      // (its real shape: one walks over a bridge and boats go under)
                 foreach (var r in i.real.GetComponentsInChildren<Renderer>()) r.enabled = false; }
            else if (i.k.id.Contains("tree") || i.k.id.Contains("palm") || i.k.id == "city_pine" || i.k.id == "city_cypress") StreetBuilder.Slim(i.real, 0.24f, 2.4f);
            else if (i.k.id.Contains("lamp")) StreetBuilder.Slim(i.real, 0.13f, 3.2f);
            if (i.k.id.Contains("lamp") && !Town.Blind) i.real.AddComponent<StreetLamp>().reach = 40f;      // (gone by the time the lamp is no longer a real one: LampGlows has it from there)
            foreach (var r in i.real.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.On; Together.World.StreetTrees.Dress(i.real, i.k.id);
        }
        /// <summary>For the view test: per kind, how many are drawn from this eye, the furthest drawn and the nearest not drawn
        /// (where things pop in), within the camera's reach.</summary>
        public string Census(Vector3 eye, Vector3 body, float reach, float pxPerRad)
        {
            var lines = new List<string>();
            foreach (var k in _kinds.Values.OrderBy(k => k.id))
            {
                int all = 0, drawn = 0; float far = 0, gap = 1e9f; float size = k.near != null ? Mathf.Max(k.near.bounds.size.y, 0.5f * k.near.bounds.size.magnitude) : 1;
                foreach (var i in k.items)
                {
                    float de = (i.at - eye).magnitude, d = Mathf.Min(de, (i.at - body).magnitude); if (de > reach) continue; all++;
                    bool real = d < RealAt && i.real != null;
                    bool on = real ? i.real.GetComponentsInChildren<Renderer>().Any(r => r.enabled)
                        : k.imp != null ? de < k.nearTo ? k.near != null : de < k.size * pxPerRad / SmallestPx
                        : de < k.farAt ? de < k.gone && k.near != null : de < k.gone && k.far != null;
                    if (on) { drawn++; far = Mathf.Max(far, de); } else gap = Mathf.Min(gap, de);
                }
                int tn = k.near != null ? (int)(k.near.GetIndexCount(0) / 3) : 0, tf = k.far != null ? (int)(k.far.GetIndexCount(0) / 3) : 0;
                if (all > 0) lines.Add($"{k.id}{(k.imp != null ? $" [pictures from {k.nearTo:0} m, {k.imp.px} px: {k.imp.Check()}]" : "")}: {drawn}/{all} drawn, furthest {far:0} m{(gap < 1e8f ? $", VANISHES at {gap:0} m while {size / gap * pxPerRad:0.0} px tall" : "")} (size {size:0.0} m; near {tn} tris to {Mathf.Min(k.farAt, 99999):0} m, far {(k.far == null ? "none" : tf + " tris")}, gone at {Mathf.Min(k.gone, 99999):0} m)");
            }
            return string.Join("\n", lines);
        }

        // (looked at again every few seconds even so, for what has been added to it since)
        static void Seen(Item i, bool on) { if (i.real == null || i.seen == (on ? 1 : 0) && Time.unscaledTime < i.again) return; i.seen = on ? 1 : 0; i.again = Time.unscaledTime + UnityEngine.Random.Range(2f, 5f); foreach (var r in i.real.GetComponentsInChildren<Renderer>()) if (r.enabled != on) r.enabled = on; }

        /// <summary>For the test: leave the far-off pictures (NoPictures) or the close copies drawn many at once (NoCopies) out,
        /// to count what they add to the screen.</summary>
        public static bool NoPictures, NoCopies;
        /// <summary>For the test: how near a kind is drawn as its close copy, and whether it has far-off pictures.</summary>
        public (float nearTo, bool picture)? KindOf(string id) => _kinds.TryGetValue(id, out var k) ? (k.nearTo, k.imp != null) : ((float, bool)?)null;
        void Update() { using (Hitches.Took("things of the street")) Every(); }
        void Every()
        {
            if (!Town.Ready) return;
            if (!Town.Blind && _unbaked.Count > 0) Bake();
            var me = Media.Radio.LocalPlayer(); Vector3 body = me != null ? me.transform.position : Vector3.zero, eye = Town.Blind ? body : Together.Fly.Drone.Eye; float ppr = PxPerRadian();
            if (_more || Time.unscaledTime > _next && (_moved || (eye - _last).sqrMagnitude > 9f || Time.unscaledTime > _next + 1.5f))
            {
                _more = false; _next = Time.unscaledTime + 0.15f; _last = eye; _moved = false; float until = Time.realtimeSinceStartup + (UI.LoadingScreen.Up ? 0.03f : 0.002f); bool made = false;
                foreach (var k in _kinds.Values) { k.na = k.nb = k.nc = k.nd = 0; if (!Town.Blind && k.a.Length < k.items.Count) { k.a = new Matrix4x4[k.items.Count]; k.b = new Matrix4x4[k.items.Count]; k.c = new Matrix4x4[k.items.Count]; k.d = new Matrix4x4[k.items.Count]; } }
                foreach (var i in _all)
                {
                    float de = (i.at - eye).magnitude, d = Mathf.Min(de, (i.at - body).magnitude); bool real = d < RealAt;
                    if (i.k.solid) { if (!Town.Blind) Seen(i, real); }
                    else if (real && i.real == null) { if (!made || Time.realtimeSinceStartup < until) { made = true; using (Hitches.Took("a thing of the street put up", i.k.id)) Real(i); } else { real = false; _more = true; } }
                    else if (!real && i.real != null) { if (d > RealAt + 8) { Destroy(i.real); i.real = null; } else real = true; }
                    if (Town.Blind || real) continue;
                    if (i.k.imp != null) { if (de < i.k.nearTo) { if (i.k.near != null) i.k.a[i.k.na++] = i.m; } else if (de < i.k.size * ppr / SmallestPx) i.k.d[i.k.nd++] = i.m; continue; }
                    if (de < i.k.farAt) { if (de < i.k.gone && i.k.near != null) i.k.a[i.k.na++] = i.m; } else if (de < i.k.gone && i.k.far != null) if (de < 180) i.k.c[i.k.nc++] = i.m; else i.k.b[i.k.nb++] = i.m;
                }
            }
            if (Town.Blind) return;
            if (_lampsFar != null && _lampsFar.Due) _lampsFar.Make(_all.Where(i => i.k.id.Contains("lamp")).Select(i => (i.k.id, i.at, i.q)));
            var rp = new RenderParams(_mat) { worldBounds = new Bounds(eye, Vector3.one * 12000), shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true };
            var rs = rp; rs.shadowCastingMode = ShadowCastingMode.On; rs.worldBounds = new Bounds(eye, Vector3.one * 420);
            foreach (var k in _kinds.Values)
            {
                if (NoCopies) continue;
                if (!Together.World.StreetTrees.Draw(k.id, k.a, k.na, rs.worldBounds)) for (int s = 0; s < k.na; s += 500) Graphics.RenderMeshInstanced(k.gone > 1e5f ? new RenderParams(_mat) { worldBounds = rp.worldBounds, shadowCastingMode = ShadowCastingMode.On, receiveShadows = true } : rs, k.near, 0, k.a, Mathf.Min(500, k.na - s), s);
                for (int s = 0; s < k.nc; s += 500) Graphics.RenderMeshInstanced(rs, k.far, 0, k.c, Mathf.Min(500, k.nc - s), s);
                for (int s = 0; s < k.nb; s += 500) Graphics.RenderMeshInstanced(rp, k.far, 0, k.b, Mathf.Min(500, k.nb - s), s);
                if (k.nd > 0 && !NoPictures) { var ri = new RenderParams(Impostor.Material) { worldBounds = rp.worldBounds, matProps = k.imp.props, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false }; for (int s = 0; s < k.nd; s += 500) Graphics.RenderMeshInstanced(ri, Impostor.Card, 0, k.d, Mathf.Min(500, k.nd - s), s); }
            }
        }

        /// <summary>More things that came with the city, put out later than the rest (the benches of its gardens). What a player did with one of them holds.</summary>
        public void Also(List<TownPlan.Prop> more) { foreach (var p in more) if (TownEdits.Also(p)) { _town.Plan.props.Add(p); Put(p); } }

        /// <summary>One thing put down, moved (same id) or taken away (null).</summary>
        public void Set(string id, TownPlan.Prop p)
        {
            foreach (var i in _all.Where(x => x.p.id == id).ToList()) { if (i.real != null) Destroy(i.real); _all.Remove(i); i.k.items.Remove(i); if (_lampsFar != null && i.k.id.Contains("lamp")) _lampsFar.Changed(); }
            _town.Plan.props.RemoveAll(x => x.id == id); if (p != null) { _town.Plan.props.Add(p); Put(p); } _moved = true;
        }
        public string Shown() { long t = 0; int n = 0; foreach (var k in _kinds.Values) { n += k.na + k.nb + k.nc; if (k.near != null) t += k.na * (long)k.near.GetIndexCount(0) / 3; if (k.far != null) t += (k.nb + k.nc) * (long)k.far.GetIndexCount(0) / 3; } return $"{_all.Count(i => i.real != null)} real, {n} drawn ({t / 1000}k triangles)"; }
    }
}
