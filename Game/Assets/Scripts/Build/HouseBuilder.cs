using System;
using System.Collections.Generic;
using System.Linq;
using Together.Player;
using Together.World;
using UnityEngine;

namespace Together.Build
{
    /// <summary>
    /// Builds "your house" from its floor plan while the game runs: floors, ceilings, each room's walls with their
    /// doorways and windows cut out, skirting and cornices, the outside walls, doors that open, windows, added stairs,
    /// and the secret doors. The house as it was built (with its baked light) is only hidden, never changed, and comes
    /// back whole when you return to it. Your house is lit live: a lamp's worth of light in every room, the mood's
    /// own light and sun. The built stairwell and all the furniture stay as they are.
    /// </summary>
    public static partial class HouseBuilder
    {
        public const float FT = 0.25f;      // outside wall
        public static PlanDoc Doc { get; private set; }
        public static bool Yours { get; private set; }
        /// <summary>The plan in use changed (your house was rebuilt, or the built house came back).</summary>
        public static event Action Changed;

        static GameObject _root;
        static readonly List<GameObject> _hidden = new List<GameObject>();
        static Dictionary<string, Material> _mats;

        // ------------------------------------------------------------------ materials

        /// <summary>One of the house's own materials by name (made in that colour if the house has none).</summary>
        public static Material Material(string name, string fallbackHex) => Mat(name, fallbackHex);

        // (set while a house on the street is being made: its own wall and roof colours, and a pitched roof)
        static Material _facadeNow, _roofNow;
        static bool _pitched;

        /// <summary>Builds another house from its plan and leaves the first one be: a house on a plot of the street,
        /// with its own outside wall and roof colours and a pitched roof. Nothing is put away for it.</summary>
        public static GameObject Make(PlanDoc d, string name, Color wall, Color roof)
        {
            var keep = _root;
            GameObject made = null;
            try
            {
                _facadeNow = new Material(Mat("facade_render", "F1DCC6")) { name = "facade_" + name };
                _facadeNow.SetColor("_BaseColor", wall);
                _roofNow = new Material(Mat("roof_tile", "9A5B4E")) { name = "roof_" + name };
                _roofNow.SetColor("_BaseColor", roof);
                _pitched = true;
                Build(d);
                made = _root;
                made.name = name;
            }
            catch (Exception e) { Debug.LogError("[House] couldn't build " + name + ": " + e); if (_root != keep && _root != null) UnityEngine.Object.Destroy(_root); }
            finally { _root = keep; _facadeNow = null; _roofNow = null; _pitched = false; DoorNumber = null; FrontDoor = null; }
            return made;
        }

        // (set while the inside of a town building is being made: its outside walls and roof are the building's own, so
        // only the rooms are built, and a doorway or window in an outside wall reaches only this far out of the room)
        static bool _inside;
        /// <summary>For the inside being made: how high the underside of the building's roof is over a spot of its plan (rooms open to the roof reach up to it).</summary>
        static Func<float, float, float> _over;
        static float _outerT = FT;
        /// <summary>For the inside being made: how high in the world the floor of the storey being made is (papers with a rail are measured from it).</summary>
        static float _floorY;

        /// <summary>Builds the inside of a town building that has been opened up (Town/Opened.cs): the rooms only, no outside
        /// walls or roof (the building has its own), turned and set where the building stands (d.frame).</summary>
        public static GameObject MakeInside(PlanDoc d, string name, Func<float, float, float> over = null)
        {
            var keep = _root;
            GameObject made = null;
            try
            {
                _inside = true; _outerT = 0.04f; _over = over;
                Build(d);
                made = _root;
                made.name = name;
                var f = d.frame;
                made.transform.SetPositionAndRotation(f.GetPosition(), f.rotation);
                // (what was worked out in the world while it stood at the origin goes with it)
                foreach (var door in made.GetComponentsInChildren<Door>(true)) door.Carry(f);
                foreach (var l in made.GetComponentsInChildren<Ladder>(true)) { l.bottom = f.MultiplyPoint3x4(l.bottom); l.top = f.MultiplyPoint3x4(l.top); }
            }
            catch (Exception e) { Debug.LogError("[House] couldn't build the inside of " + name + ": " + e); if (_root != keep && _root != null) UnityEngine.Object.Destroy(_root); made = null; }
            finally { _root = keep; _inside = false; _outerT = FT; _over = null; }
            return made;
        }

        /// <summary>The same, a little at a time: for a house one walks up to, which may cost no moment one would notice. It is put together
        /// asleep (nothing of it is in the world yet, its doors not among the doors) and stands where it belongs once Go says it is done;
        /// whoever asked for it wakes it.</summary>
        public sealed class Slowly
        {
            readonly PlanDoc _d; readonly Func<float, float, float> _roof; readonly string _name; IEnumerator<int> _it; GameObject _made; float _fz; public GameObject Root => _made;
            public Slowly(PlanDoc d, string name, Func<float, float, float> over) { _d = d; _name = name; _roof = over; }
            /// <summary>Goes on with it for about so many milliseconds. True: done (Root is null if it couldn't be done).</summary>
            public bool Go(float ms)
            {
                var keep = _root; float keepZ = _floorY; var clock = System.Diagnostics.Stopwatch.StartNew(); bool done = false;
                try
                {
                    _root = _made; _floorY = _fz; _inside = _asleep = true; _outerT = 0.04f; _over = _roof; _it ??= Steps(_d).GetEnumerator();
                    while (!done && clock.Elapsed.TotalMilliseconds < ms) { double t = clock.Elapsed.TotalMilliseconds; done = !_it.MoveNext(); if (clock.Elapsed.TotalMilliseconds - t > 30) Debug.Log($"[House] {_name}: piece {(done ? -1 : _it.Current)} took {clock.Elapsed.TotalMilliseconds - t:0} ms, {(_made ?? _root)?.GetComponentsInChildren<MeshRenderer>(true).LastOrDefault()?.sharedMaterial?.name}"); }
                    _made = _root; _fz = _floorY;
                    if (done)
                    {
                        var f = _d.frame; _made.name = _name; _made.transform.SetPositionAndRotation(f.GetPosition(), f.rotation);
                        foreach (var door in _made.GetComponentsInChildren<Door>(true)) { door.hinge = f.MultiplyPoint3x4(door.hinge); door.slide = f.MultiplyVector(door.slide); }      // (where it shuts it finds out for itself when it wakes)
                        foreach (var l in _made.GetComponentsInChildren<Ladder>(true)) { l.bottom = f.MultiplyPoint3x4(l.bottom); l.top = f.MultiplyPoint3x4(l.top); }
                    }
                }
                catch (Exception e) { Debug.LogError("[House] couldn't build the inside of " + _name + ": " + e); if (_root != keep && _root != null) UnityEngine.Object.Destroy(_root); _made = null; done = true; }
                finally { _root = keep; _floorY = keepZ; _inside = _asleep = false; _outerT = FT; _over = null; }
                return done;
            }
        }
        static bool _asleep;
        /// <summary>How much room a piece takes up (one that is put together asleep has no place in the world yet: its shape says it).</summary>
        static Bounds Taken(Renderer r)
        {
            if (!_asleep) return r.bounds; var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) return new Bounds(r.transform.position, Vector3.zero);
            var b = mf.sharedMesh.bounds; var m = r.transform.localToWorldMatrix; var w = new Bounds(m.MultiplyPoint3x4(b.center), Vector3.zero); for (int i = 0; i < 8; i++) w.Encapsulate(m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)))); return w;
        }

        /// <summary>The glass the windows of houses have.</summary>
        public static Material GlassMaterial { get { _ = Mat(null); if (_glass == null) { _mats.TryGetValue("glass_window", out _glass); if (_glass == null) _mats.TryGetValue("glass_clear", out _glass); if (_glass == null) _glass = new Material(Shader.Find("Together/Glass")); } return _glass; } }

        static readonly Dictionary<Material, Material> _along = new Dictionary<Material, Material>();
        /// <summary>The same material with its pattern running along the walls of a house that stands at an angle.</summary>
        static Material Along(Material m)
        {
            if (!m.HasProperty("_Turned") || !m.HasProperty("_Pattern") || m.GetFloat("_Pattern") < 0.5f && m.GetFloat("_Cover") < 0.5f) return m;
            if (!_along.TryGetValue(m, out var t) || t == null) { t = new Material(m) { name = m.name }; t.SetFloat("_Turned", 1f); _along[m] = t; } return t;
        }
        static Material Mat(string name, string fallbackHex = "F3E9D7")
        {
            if (_mats == null)
            {
                _mats = new Dictionary<string, Material>();
                foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    foreach (var m in r.sharedMaterials)
                        if (m != null && !_mats.ContainsKey(m.name)) _mats[m.name] = m;
            }
            // (a covering by its own name, "plaster@cream")
            if (name != null && name.IndexOf('@') > 0) { var cover = Coverings.MaterialFor(name, Coverings.FromFloor(name) ? _floorY : 0, _inside); if (cover != null) return cover; }
            if (name != null && _mats.TryGetValue(name, out var found) && found != null) return _inside ? Along(found) : found;
            ColorUtility.TryParseHtmlString("#" + fallbackHex, out var c);
            var made = new Material(Shader.Find("Together/Painted")) { name = name ?? "paint" };
            made.SetColor("_BaseColor", c);
            made.SetFloat("_Paint", 0.03f); Matters.Say(made);
            _mats[made.name] = made;
            return made;
        }

        // ------------------------------------------------------------------ meshes out of boxes

        class Boxes
        {
            readonly List<Vector3> v = new List<Vector3>();
            readonly List<Vector3> n = new List<Vector3>();
            readonly List<List<int>> tris = new List<List<int>>();
            public bool Empty => v.Count == 0;

            /// <summary>A box given in plan measures (x, y across the ground, z up).</summary>
            public void Add(float x0, float y0, float z0, float x1, float y1, float z1, int sub = 0)
            {
                Vector3 a = PlanDoc.World(x0, y0, z0), b = PlanDoc.World(x1, y1, z1);
                AddWorld(Vector3.Min(a, b), Vector3.Max(a, b), sub);
            }

            public void AddWorld(Vector3 lo, Vector3 hi, int sub = 0)
            {
                while (tris.Count <= sub) tris.Add(new List<int>());
                Vector3 P(int x, int y, int z) => new Vector3(x == 0 ? lo.x : hi.x, y == 0 ? lo.y : hi.y, z == 0 ? lo.z : hi.z);
                void Face(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 normal)
                {
                    int i = v.Count;
                    v.Add(p0); v.Add(p1); v.Add(p2); v.Add(p3);
                    n.Add(normal); n.Add(normal); n.Add(normal); n.Add(normal);
                    var t = tris[sub];
                    // wound whichever way faces along the normal
                    if (Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), normal) > 0) { t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3); }
                    else { t.Add(i); t.Add(i + 2); t.Add(i + 1); t.Add(i); t.Add(i + 3); t.Add(i + 2); }
                }
                Face(P(0, 0, 0), P(0, 1, 0), P(0, 1, 1), P(0, 0, 1), Vector3.left);
                Face(P(1, 0, 0), P(1, 1, 0), P(1, 1, 1), P(1, 0, 1), Vector3.right);
                Face(P(0, 0, 0), P(1, 0, 0), P(1, 0, 1), P(0, 0, 1), Vector3.down);
                Face(P(0, 1, 0), P(1, 1, 0), P(1, 1, 1), P(0, 1, 1), Vector3.up);
                Face(P(0, 0, 0), P(1, 0, 0), P(1, 1, 0), P(0, 1, 0), Vector3.back);
                Face(P(0, 0, 1), P(1, 0, 1), P(1, 1, 1), P(0, 1, 1), Vector3.forward);
            }

            /// <summary>A piece of a wall whose top slopes: across its thickness from d0 (its line) to d1, along it from a to b; ns: it runs along x.</summary>
            public void Slant(bool ns, float d0, float d1, float a, float b, float z0, float ta, float tb, int sub = 0)
            {
                Vector3 P(float along, float deep, float z) => ns ? PlanDoc.World(along, deep, z) : PlanDoc.World(deep, along, z); Vector3 N(float along, float deep) => ns ? PlanDoc.World(along, deep, 0) : PlanDoc.World(deep, along, 0); float s = Mathf.Sign(d1 - d0);
                Quad(P(a, d1, z0), P(b, d1, z0), P(b, d1, tb), P(a, d1, ta), N(0, s), sub); Quad(P(a, d0, z0), P(b, d0, z0), P(b, d0, tb), P(a, d0, ta), N(0, -s), sub);
                Quad(P(a, d0, z0), P(a, d1, z0), P(a, d1, ta), P(a, d0, ta), N(-1, 0), sub); Quad(P(b, d0, z0), P(b, d1, z0), P(b, d1, tb), P(b, d0, tb), N(1, 0), sub);
                Quad(P(a, d0, ta), P(b, d0, tb), P(b, d1, tb), P(a, d1, ta), Vector3.up, sub); if (z0 > 0.05f) Quad(P(a, d0, z0), P(b, d0, z0), P(b, d1, z0), P(a, d1, z0), Vector3.down, sub);
            }

            /// <summary>One flat face (mirror glass: a sheet that faces one way).</summary>
            public void Quad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 normal, int sub = 0)
            {
                while (tris.Count <= sub) tris.Add(new List<int>());
                int i = v.Count;
                v.Add(p0); v.Add(p1); v.Add(p2); v.Add(p3);
                n.Add(normal); n.Add(normal); n.Add(normal); n.Add(normal);
                var t = tris[sub];
                if (Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), normal) > 0) { t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3); }
                else { t.Add(i); t.Add(i + 2); t.Add(i + 1); t.Add(i); t.Add(i + 3); t.Add(i + 2); }
            }

            /// <summary>A strip of something rounded: its first two corners look one way, its last two another.</summary>
            public void Bent(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 na, Vector3 nb, int sub) { Quad(p0, p1, p2, p3, (na + nb).normalized, sub); int i = n.Count - 4; n[i] = n[i + 1] = na; n[i + 2] = n[i + 3] = nb; }

            public Mesh Mesh(string name)
            {
                var m = new Mesh { name = name };
                if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.SetVertices(v); m.SetNormals(n);
                m.SetUVs(0, new Vector2[v.Count]);
                m.subMeshCount = tris.Count;
                for (int i = 0; i < tris.Count; i++) m.SetTriangles(tris[i], i);
                m.RecalculateBounds();
                return m;
            }

            /// <summary>Makes the thing: its mesh, its materials (one per kind of box used), and a collider if wanted.</summary>
            public GameObject Make(string name, Transform parent, bool solid, params Material[] mats)
            {
                if (Empty) return null;
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                var mesh = Mesh(name);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                var use = new Material[mesh.subMeshCount];
                for (int i = 0; i < use.Length; i++) use[i] = mats[Mathf.Min(i, mats.Length - 1)];
                r.sharedMaterials = use;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;
                if (solid) go.AddComponent<MeshCollider>().sharedMesh = mesh;
                return go;
            }
        }

        /// <summary>A stretch of one side of a room, some depth in from (or, below zero, out beyond) its wall line.</summary>
        static void SideBox(Boxes b, PlanDoc.Room r, char side, float a0, float a1, float z0, float z1, float d0, float d1, int sub)
        {
            switch (side)
            {
                case 'N': b.Add(a0, r.y1 - d1, z0, a1, r.y1 - d0, z1, sub); break;
                case 'S': b.Add(a0, r.y0 + d0, z0, a1, r.y0 + d1, z1, sub); break;
                case 'E': b.Add(r.x1 - d1, a0, z0, r.x1 - d0, a1, z1, sub); break;
                default: b.Add(r.x0 + d0, a0, z0, r.x0 + d1, a1, z1, sub); break;
            }
        }

        // ---- the joiner's and the plasterer's work: a bead along the skirting, a hollow crown under the ceiling, ribs across it, a surround to every window
        const float SkirtTop = 0.132f;
        static void Along(List<(float a, float b)> run, float a, float b) { int n = run.Count - 1; if (n >= 0 && a <= run[n].b + 0.002f) run[n] = (run[n].a, Mathf.Max(run[n].b, b)); else run.Add((a, b)); }

        // (across: from the wall, and down from the ceiling. A small step, a hollow, a small step. On two walls that meet the same crown runs into itself: a true miter)
        static readonly Vector2[] CrownLine = { new Vector2(0, 0.118f), new Vector2(0.014f, 0.118f), new Vector2(0.014f, 0.100f), new Vector2(0.018f, 0.078f), new Vector2(0.030f, 0.054f), new Vector2(0.050f, 0.034f), new Vector2(0.076f, 0.022f), new Vector2(0.092f, 0.020f), new Vector2(0.092f, 0) };
        static void Crown(Boxes b, PlanDoc.Room r, char side, float a0, float a1, float top, int sub)
        {
            Vector3 P(float a, float d, float down) { d += PlanDoc.T; float z = top - down; return side == 'N' ? PlanDoc.World(a, r.y1 - d, z) : side == 'S' ? PlanDoc.World(a, r.y0 + d, z) : side == 'E' ? PlanDoc.World(r.x1 - d, a, z) : PlanDoc.World(r.x0 + d, a, z); }
            Vector3 into = (P(a0, 1, 0) - P(a0, 0, 0)).normalized, on = (P(a1, 0, 0) - P(a0, 0, 0)).normalized;
            Vector3 N(int i) { var w = (CrownLine[i + 1] - CrownLine[i]).normalized; return (into * -w.y + Vector3.down * w.x).normalized; }
            for (int i = 0; i + 1 < CrownLine.Length; i++)
            {
                // (the hollow is round: no line inside it)
                Vector2 p = CrownLine[i], q = CrownLine[i + 1]; var n = N(i); bool hollow = i >= 2 && i <= 6; var na = hollow && i > 2 ? (N(i - 1) + n).normalized : n; var nb = hollow && i < 6 ? (n + N(i + 1)).normalized : n;
                b.Bent(P(a0, p.x, p.y), P(a1, p.x, p.y), P(a1, q.x, q.y), P(a0, q.x, q.y), na, nb, sub);
                // (its ends, where it stops at an opening)
                if (p.y != q.y) { b.Quad(P(a0, 0, p.y), P(a0, p.x, p.y), P(a0, q.x, q.y), P(a0, 0, q.y), -on, sub); b.Quad(P(a1, 0, p.y), P(a1, p.x, p.y), P(a1, q.x, q.y), P(a1, 0, q.y), on, sub); }
            }
        }

        /// <summary>Flat plaster ribs on a ceiling: a border a little way in from the walls, and across a long room one every three meters or so. Too shallow for
        /// anything that hangs there to be in their way; round a stair's hole they stop.</summary>
        static void Ribs(Boxes b, PlanDoc.Room r, float under, List<PlanDoc.Rect4> holes)
        {
            const float In = 0.42f; float x0 = r.x0 + PlanDoc.T + In, x1 = r.x1 - PlanDoc.T - In, y0 = r.y0 + PlanDoc.T + In, y1 = r.y1 - PlanDoc.T - In; if (x1 - x0 < 1.4f || y1 - y0 < 1.4f) return;
            void Rib(float ax, float ay, float bx, float by) { foreach (var p in PlanDoc.Cut(new PlanDoc.Rect4(ax, ay, bx, by), holes)) b.Add(p.x0, p.y0, under - 0.016f, p.x1, p.y1, under + 0.01f, 1); }
            void Line(bool alongX, float at, float from, float to) { if (alongX) Rib(from, at - 0.045f, to, at + 0.045f); else Rib(at - 0.045f, from, at + 0.045f, to); }
            Line(true, y0, x0 - 0.045f, x1 + 0.045f); Line(true, y1, x0 - 0.045f, x1 + 0.045f); Line(false, x0, y0 + 0.045f, y1 - 0.045f); Line(false, x1, y0 + 0.045f, y1 - 0.045f);
            bool wide = x1 - x0 > y1 - y0; int n = Mathf.RoundToInt((wide ? x1 - x0 : y1 - y0) / 3.3f);
            for (int i = 1; i < n; i++) { float at = Mathf.Lerp(wide ? x0 : y0, wide ? x1 : y1, i / (float)n); if (wide) Line(false, at, y0 + 0.045f, y1 - 0.045f); else Line(true, at, x0 + 0.045f, x1 - 0.045f); }
        }

        /// <summary>Round a window on the side of a room: boards down both sides and over it with a small cornice, white boards lining the wall's depth in to the frame, and an apron under
        /// the sill. face: how far the wall reaches on that side of its line; way: +1 or -1, into the room; frame: how far the frame reaches that way.</summary>
        static void Surround(Boxes bx, BoxFn Box, float a, float b, float zb, float zt, float face, float way, float frame, float high, int sub, int sill)
        {
            void B(float u0, float u1, float d0, float d1, float z0, float z1, int s) => Box(bx, u0, u1, Mathf.Min(d0 * way, d1 * way), Mathf.Max(d0 * way, d1 * way), z0, z1, s); face = Mathf.Abs(face);
            float low = Mathf.Max(zb + 0.008f, 0.0f), head = Mathf.Min(zt + 0.095f, high - 0.13f); if (head < zt + 0.03f) head = zt;
            B(a - 0.075f, a + 0.006f, face - 0.01f, face + 0.018f, low, head > zt ? zt : zt - 0.01f, sub); B(b - 0.006f, b + 0.075f, face - 0.01f, face + 0.018f, low, head > zt ? zt : zt - 0.01f, sub);
            if (head > zt) { B(a - 0.075f, b + 0.075f, face - 0.01f, face + 0.020f, zt - 0.006f, head - 0.022f, sub); B(a - 0.100f, b + 0.100f, face - 0.01f, face + 0.040f, head - 0.022f, head, sub); }
            if (face - frame > 0.03f) { B(a - 0.002f, a + 0.010f, frame, face - 0.002f, low, zt, sub); B(b - 0.010f, b + 0.002f, frame, face - 0.002f, low, zt, sub); B(a, b, frame, face - 0.002f, zt - 0.010f, zt + 0.002f, sub); }
            if (zb > 0.25f) { B(a - 0.105f, b + 0.105f, face - 0.01f, face + 0.049f, zb - 0.034f, zb + 0.007f, sill); B(a - 0.070f, b + 0.070f, face - 0.01f, face + 0.014f, zb - 0.095f, zb - 0.035f, sill); }
        }

        /// <summary>The solid pieces of a wall from a0 to a1 and zlo to zhi, around its openings (a, b, zb, zt).</summary>
        static IEnumerable<(float a, float b, float z0, float z1)> Solid(float a0, float a1, float zlo, float zhi, List<(float a, float b, float zb, float zt)> ops)
        {
            float cursor = a0;
            foreach (var op in ops.OrderBy(o => o.a))
            {
                float oa = Mathf.Max(op.a, a0), ob = Mathf.Min(op.b, a1);
                if (ob <= oa) continue;
                if (oa > cursor + 0.001f) yield return (cursor, oa, zlo, zhi);
                if (oa >= cursor - 0.001f)
                {
                    if (op.zb > zlo + 0.01f) yield return (oa, ob, zlo, Mathf.Min(op.zb, zhi));
                    if (op.zt < zhi - 0.01f) yield return (oa, ob, Mathf.Max(op.zt, zlo), zhi);
                }
                cursor = Mathf.Max(cursor, ob);
            }
            if (cursor < a1 - 0.001f) yield return (cursor, a1, zlo, zhi);
        }

        // ------------------------------------------------------------------ the built house, hidden and brought back

        static bool IsBuiltShell(string n)
        {
            // (a piece the modelling program numbered, "G_KitchenDining_floor.001", is still that room's floor)
            if (n.Length > 4 && n[n.Length - 4] == '.' && char.IsDigit(n[n.Length - 1]) && char.IsDigit(n[n.Length - 2]) && char.IsDigit(n[n.Length - 3])) n = n.Substring(0, n.Length - 4);
            if (n.StartsWith("Stair_") || n.StartsWith("Ramp_")) return false;
            if (n.EndsWith("_wall_N") || n.EndsWith("_wall_S") || n.EndsWith("_wall_E") || n.EndsWith("_wall_W") || n.EndsWith("_floor") || n.EndsWith("_ceiling")) return true;
            if (n.StartsWith("Attic_") || n.StartsWith("Facade_") || n.StartsWith("Roof") || n.StartsWith("Porch_") || n.StartsWith("Win_") || n.StartsWith("Arch_")) return true;
            if (n.StartsWith("Door_") && (n.EndsWith("_Frame") || n.EndsWith("_Leaf") || n.EndsWith("_Charm"))) return true;
            if (n == "Balcony_Door" || n == "Balcony_DoorFrame" || n.StartsWith("Balcony_DoorLeaf")) return true;
            return false;
        }

        static void HideBuilt()
        {
            if (_hidden.Count > 0) return;
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (_root != null && r.transform.IsChildOf(_root.transform)) continue;
                if (!IsBuiltShell(r.name) || r.GetComponentInParent<Placed>() != null || r.GetComponentInParent<SecretLook>() != null) continue;      // (not the things in it, nor the other houses of the street)
                r.gameObject.SetActive(false);
                _hidden.Add(r.gameObject);
            }
            Debug.Log($"[House] the built house's shell is put away ({_hidden.Count} pieces)");
        }

        static void ShowBuilt()
        {
            foreach (var go in _hidden) if (go != null) go.SetActive(true);
            _hidden.Clear();
        }

        // ------------------------------------------------------------------ showing a plan

        /// <summary>Makes the house be this: your plan built live, or (yours false) the house as it was built.</summary>
        public static void Show(PlanDoc doc, bool yours)
        {
            if (_root != null) { UnityEngine.Object.DestroyImmediate(_root); _root = null; }
            Yours = yours && doc != null;
            Doc = Yours ? doc : null;
            if (!Yours)
            {
                ShowBuilt();
                HousePlan.Use(null);
            }
            else
            {
                _ = Mat(null);          // (find the built house's materials before it is put away)
                HideBuilt();
                // the sliding glass door to the terrace is kept (frame, both leaves, still sliding) for as long as its
                // opening in the plan is where and as wide as it was built; moved, resized or taken out, it is put away
                var gs = doc.storeys.FirstOrDefault(s => s.id == "G");
                _keepSliding = gs != null && Mathf.Abs(gs.z) < 0.01f && doc.openings.Any(o => o.id == "Balcony_Door" && o.storey == "G" && o.kind == "arch"
                    && Mathf.Abs(o.pos - 21f) < 0.03f && Mathf.Abs(o.at - 21f) < 0.03f && Mathf.Abs(o.w - 4f) < 0.06f && o.zb <= 0.001f);
                foreach (var go in _hidden)
                    if (go != null && (go.name == "Balcony_DoorFrame" || go.name.StartsWith("Balcony_DoorLeaf"))) go.SetActive(_keepSliding);
                try { Build(doc); }
                catch (Exception e) { Debug.LogError("[House] couldn't build the plan: " + e); }
                HousePlan.Use(doc);
            }
            Door.Recount();      // (the built house's doors are put away with it, and brought back with it: no door that is put away is anybody's door)
            // (how far down is "fell out of the world": well under the lowest floor there is)
            Together.Player.FirstPersonController.FallBelow = Yours && doc.storeys.Count > 0 ? Mathf.Min(-12f, doc.storeys.Min(s => s.z) - 6f) : -12f;
            Coverings.FindSurfaces(true);
            Changed?.Invoke();
        }

        static void Build(PlanDoc d) { foreach (var _ in Steps(d)) { } }
        /// <summary>Building it, piece by piece (each piece whole before it stops).</summary>
        static IEnumerable<int> Steps(PlanDoc d)
        {
            _root = new GameObject("Your house"); if (_asleep) _root.SetActive(false);
            var rootT = _root.transform;
            var white = Mat("paint_white", "F6F0E8");
            var skirt = Mat("trim_wood", "DEAC79");
            var crown = Mat("trim_white", "F6F0E8");
            var facade = _facadeNow ?? Mat("facade_render", "F1DCC6");
            var roofMat = _roofNow ?? Mat("roof_tile", "9A5B4E");
            // the outside as a builder makes it: brick in courses, a darker plinth, stone dressings, tiles (HouseBuilder.Outside.cs)
            Material plinth = null, stone = null;
            if (!_inside) { plinth = PlinthBrick(facade); stone = Stone(); facade = Brickwork(facade); roofMat = RoofTiles(roofMat); }
            var eaves = new List<PlanDoc.Rect4>(); float eavesZ = 0;
            int topIndex = d.storeys.Count - 1;

            for (int si = 0; si < d.storeys.Count; si++)
            {
                var st = d.storeys[si];
                var stT = new GameObject("Storey " + st.name).transform;
                stT.SetParent(rootT, false);
                float z = st.z, sh = st.h; _floorY = _inside ? d.frame.GetPosition().y + z : z;
                float pitchUp = si < topIndex ? d.storeys[si + 1].z - z : sh + 0.3f;
                bool under = d.Underground(st);      // (a basement: earth outside it, no roof over it, nothing to see from the garden)
                var floorHoles = d.HolesInFloor(st.id);
                floorHoles.AddRange(d.PitsIn(st.id));      // (a lift's pit is let into the floor it starts from; the ceiling under it stays)
                var ceilHoles = si < topIndex ? d.HolesInFloor(d.storeys[si + 1].id) : new List<PlanDoc.Rect4>();

                foreach (var r in d.RoomsOn(st.id))
                {
                    var rect = PlanDoc.RectOf(r);
                    float h = d.HeightOf(r);
                    // the floor (an outdoor room on the ground keeps what was built there: the terrace and garden)
                    if (!(r.Outdoor && Mathf.Abs(z) < 0.01f))
                    {
                        var fb = new Boxes();
                        foreach (var p in PlanDoc.Cut(rect, floorHoles)) fb.Add(p.x0, p.y0, z - st.Slab, p.x1, p.y1, z);
                        fb.Make(r.id + "_floor", stT, true, Mat(r.floor, "D9AA74"));
                    }
                    if (r.Outdoor)
                    {
                        // a low wall round a roof terrace, wherever there is a drop
                        if (z > 0.5f)
                        {
                            var pb = new Boxes();
                            foreach (char side in "NSEW")
                                foreach (var (a, b) in d.OutsideStretches(r, side))
                                {
                                    var gaps = d.OpeningsIn(r, side).Select(o => (o.at - o.w / 2, o.at + o.w / 2, 0f, 9f)).ToList();
                                    foreach (var s in Solid(a, b, z, z + 1.0f, gaps.Select(g => (g.Item1, g.Item2, z, z + 9f)).ToList()))
                                        SideBox(pb, r, side, s.a, s.b, s.z0, s.z1, 0, 0.12f, 0);
                                }
                            pb.Make("Parapet_" + r.id, stT, true, facade);
                        }
                        continue;
                    }
                    // the ceiling, and over the top storey a roof
                    var cb = new Boxes();
                    if (!r.Bare) foreach (var p in PlanDoc.Cut(rect, ceilHoles)) cb.Add(p.x0, p.y0, z + h, p.x1, p.y1, z + h + (si < topIndex && d.storeys[si + 1].thin ? 0.04f : 0.1f));
                    if (r.trim && !r.Bare && !(r.Open && _over != null) && !(si < topIndex && d.storeys[si + 1].thin)) Ribs(cb, r, z + h, ceilHoles);
                    cb.Make(r.id + "_ceiling", stT, true, Mat(r.ceil, "F9F4ED"), crown);
                    bool roofed = si == topIndex || !d.RoomsOn(d.storeys[si + 1].id).Any(o => PlanDoc.RectOf(o).Overlaps(rect));
                    if (roofed && !under && !_inside)
                    {
                        var rb = new Boxes();
                        if (si == topIndex && (_pitched || d.roof != "flat")) { eaves.Add(new PlanDoc.Rect4(r.x0 - FT, r.y0 - FT, r.x1 + FT, r.y1 + FT)); eavesZ = Mathf.Max(eavesZ, z + h + 0.1f); }
                        else if (si == topIndex)
                        {
                            // over the room, and out over the outside walls: never over a neighbour's roof (two roofs in one plane flicker)
                            rb.Add(r.x0, r.y0, z + h + 0.1f, r.x1, r.y1, z + h + 0.34f);
                            foreach (char side in "NSEW")
                            {
                                var (ra0, ra1) = r.Span(side);
                                foreach (var (ea, eb2) in d.OutsideStretches(r, side))
                                {
                                    var (xa, xb) = RoundCorner(d, r, side, ea, eb2, ra0, ra1);
                                    SideBox(rb, r, side, xa, xb, z + h + 0.1f, z + h + 0.34f, -FT, 0, 0);
                                }
                            }
                        }
                        else foreach (var p in PlanDoc.Cut(rect, d.RoomsOn(d.storeys[si + 1].id).Select(PlanDoc.RectOf))) rb.Add(p.x0, p.y0, z + h + 0.1f, p.x1, p.y1, z + pitchUp - 0.2f + 0.05f);
                        rb.Make("Rooftop_" + r.id, stT, true, roofMat);
                    }

                    foreach (char side in "NSEW")
                    {
                        var (a0, a1) = r.Span(side);
                        var ops = d.OpeningsIn(r, side);
                        // (the sliding door's hole is a hair bigger than its frame's inside, so the wall's edge is behind the frame, not level with it)
                        var holes = ops.Select(o => { float g = _keepSliding && o.id == "Balcony_Door" ? 0.012f : 0f; return (o.at - o.w / 2 - g, o.at + o.w / 2 + g, z + o.zb, z + o.zt + g); }).ToList();
                        // (a glass lift standing against this wall outside: its doorway goes through)
                        var liftHoles = LiftHolesIn(d, r, side).Select(o => (o.at - o.w / 2, o.at + o.w / 2, z + o.zb, z + o.zt)).ToList();
                        holes.AddRange(liftHoles);
                        var wb = new Boxes(); var foot = new List<(float a, float b)>(); var head = new List<(float a, float b)>();
                        if (r.Open && _over != null) UpToTheRoof(wb, r, side, a0, a1, z, holes);
                        else foreach (var s in Solid(a0, a1, z, z + h, holes))
                        {
                            SideBox(wb, r, side, s.a, s.b, s.z0, s.z1, 0, PlanDoc.T, 0);
                            if (!r.trim) continue;
                            // (one length from doorway to doorway: a joint over and under every window drew a line there)
                            if (s.z0 <= z + 0.001f && s.z1 >= z + SkirtTop) Along(foot, s.a, s.b);
                            if (s.z1 >= z + h - 0.001f && s.z0 <= z + h - 0.07f && !(_inside && si < topIndex && d.storeys[si + 1].thin)) Along(head, s.a, s.b);
                        }
                        foreach (var s in foot) { SideBox(wb, r, side, s.a, s.b, z, z + 0.11f, PlanDoc.T, PlanDoc.T + 0.02f, 1); SideBox(wb, r, side, s.a, s.b, z + 0.11f, z + SkirtTop, PlanDoc.T, PlanDoc.T + 0.012f, 1); }
                        foreach (var s in head) Crown(wb, r, side, s.a, s.b, z + h, 2);
                        var wallMat = Mat(r.wall, "EEE0C9");
                        wb.Make(r.id + "_wall_" + side, stT, true, wallMat, skirt, crown);
                        yield return 0;
                        // a wall you can walk through: it looks like the rest of the wall, and nothing is there
                        foreach (var o in ops.Where(o => o.kind == "walkthrough"))
                        {
                            var gb = new Boxes();
                            SideBox(gb, r, side, o.at - o.w / 2, o.at + o.w / 2, z + o.zb, z + o.zt, 0, PlanDoc.T, 0);
                            if (r.trim) { SideBox(gb, r, side, o.at - o.w / 2, o.at + o.w / 2, z, z + 0.11f, PlanDoc.T, PlanDoc.T + 0.02f, 1); SideBox(gb, r, side, o.at - o.w / 2, o.at + o.w / 2, z + 0.11f, z + SkirtTop, PlanDoc.T, PlanDoc.T + 0.012f, 1); }
                            gb.Make(r.id + "_wall_" + side, stT, false, wallMat, skirt);
                        }
                        // the outside of the house along this side
                        var eb = new Boxes(); var dress = new Boxes();
                        float top = z + (roofed ? h + 0.1f : pitchUp - 0.2f), bottom = z - (si == 0 ? 0.2f : 0.2f);
                        foreach (var (ea, eb2) in d.OutsideStretches(r, side))
                        {
                            var (xa, xb) = RoundCorner(d, r, side, ea, eb2, a0, a1);
                            var outer = new List<(float, float, float, float)>();
                            for (int oi = 0; oi < ops.Count; oi++)
                            {
                                if (ops[oi].kind == "walkthrough") continue;
                                var hl = holes[oi];
                                // (a doorway down to the floor: no strip of outside wall is left under it, level with the floor
                                // or the deck outside and flickering against it; a threshold lies there instead, see Fit)
                                if (ops[oi].zb <= 0.001f && Threshold(ops[oi].kind)) hl.Item3 = bottom - 1f;
                                outer.Add(hl);
                            }
                            foreach (var lh in liftHoles) outer.Add((lh.Item1, lh.Item2, bottom - 1f, lh.Item4));
                            foreach (var s in Solid(xa, xb, bottom, top, outer)) SideBox(eb, r, side, s.a, s.b, s.z0, s.z1, -FT, 0, 0);
                            if (!_inside && !under)
                                Dress(dress, r, side, xa, xb, xa < ea - 0.001f, xb > eb2 + 0.001f, z, bottom, top, Mathf.Abs(z) < 0.3f, z > 0.5f,
                                      roofed && si == topIndex && (_pitched || d.roof != "flat"), outer);
                            foreach (var o in ops.Where(o => o.kind == "walkthrough" && o.at > ea && o.at < eb2))
                            {
                                var gb = new Boxes();
                                SideBox(gb, r, side, o.at - o.w / 2, o.at + o.w / 2, z + o.zb, z + o.zt, -FT, 0, 0);
                                gb.Make("Facade_" + r.id + "_" + side + "_through", stT, false, facade);
                            }
                        }
                        if (!_inside) { eb.Make("Facade_" + r.id + "_" + side, stT, true, facade); dress.Make("Facade_" + r.id + "_" + side + "_dressing", stT, false, plinth, stone, facade); }
                    }

                    // a lamp's worth of light in the room
                    var lamp = new GameObject("Light_" + r.id).AddComponent<Light>();
                    lamp.transform.SetParent(stT, false);
                    lamp.transform.position = PlanDoc.World((r.x0 + r.x1) / 2, (r.y0 + r.y1) / 2, z + h * 0.62f);
                    lamp.type = LightType.Point;
                    lamp.range = Mathf.Max(r.W, r.D) * 0.75f + 2.5f;
                    lamp.color = new Color(1f, 0.87f, 0.72f);
                    lamp.shadows = LightShadows.None;
                    lamp.gameObject.AddComponent<RoomLamp>();
                    yield return 1;
                }

                foreach (var o in d.openings.Where(o => o.storey == st.id)) { Fit(d, o, st, stT, white); yield return 2; }
            }

            if (eaves.Count > 0) Pitched(d, eaves, eavesZ, rootT, roofMat, crown, facade, d.storeys[topIndex].z);
            foreach (var s in d.stairs) { BuildStair(d, s, rootT); yield return 3; }
            foreach (var hch in d.hatches) { BuildHatch(d, hch, rootT); yield return 4; }
            foreach (var l in d.lifts)
            {
                try { BuildLift(d, l, rootT); }
                catch (Exception e) { Debug.LogError("[Lift] couldn't build " + l.id + ": " + e); }
            }
            // pieces of one wall (a hidden panel, a walk-through stretch) take their soft light from the same spot as
            // the wall itself, or they would show as a slightly lighter or darker patch
            var anchors = new Dictionary<string, Transform>();
            foreach (var r in _root.GetComponentsInChildren<MeshRenderer>(true).OrderByDescending(x => Taken(x).size.sqrMagnitude))
            {
                if (r.GetComponentInParent<LiftCar>(true) != null) continue;      // (a lift's car travels: it takes its light from wherever it is)
                if (!anchors.TryGetValue(r.name, out var anchor))
                {
                    anchor = new GameObject("Light from").transform;
                    anchor.SetParent(r.transform.parent != null && r.GetComponentInParent<Door>(true) == null ? r.transform.parent : rootT, false);
                    anchor.position = Taken(r).center;
                    anchors[r.name] = anchor;
                }
                r.probeAnchor = anchor;
            }
            yield return 5;
            foreach (var r in _root.GetComponentsInChildren<Renderer>(true)) Mirrors.Look(r.gameObject);
            if (!_asleep || d.hatches.Count > 0) _root.AddComponent<SecretLook>();
        }

        // ------------------------------------------------------------------ a pitched roof

        /// <summary>A hipped roof over rooms of any outline: every biggest rectangle that fits inside the outline gets
        /// its own hipped roof, and together they are the roof a roofer would build (valleys where wings meet), with
        /// eaves that overhang and a white board under them.</summary>
        static void Pitched(PlanDoc d, List<PlanDoc.Rect4> rects, float z, Transform parent, Material tiles, Material board, Material brick, float topStoreyZ)
        {
            const float Over = 0.32f, Steep = RoofSteep, Board = 0.12f, Tallest = RoofTallest;      // (a wide house has a shallower roof: never a second house of tiles on top of it)
            var xs = rects.SelectMany(r => new[] { r.x0, r.x1 }).Distinct().OrderBy(v => v).ToList();
            var ys = rects.SelectMany(r => new[] { r.y0, r.y1 }).Distinct().OrderBy(v => v).ToList();
            int nx = xs.Count - 1, ny = ys.Count - 1;
            var inside = new bool[nx, ny];
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < ny; j++)
                {
                    float cx = (xs[i] + xs[i + 1]) / 2, cy = (ys[j] + ys[j + 1]) / 2;
                    inside[i, j] = rects.Any(r => cx > r.x0 && cx < r.x1 && cy > r.y0 && cy < r.y1);
                }
            bool Full(int i0, int j0, int i1, int j1)
            {
                if (i0 < 0 || j0 < 0 || i1 >= nx || j1 >= ny) return false;
                for (int i = i0; i <= i1; i++) for (int j = j0; j <= j1; j++) if (!inside[i, j]) return false;
                return true;
            }
            var biggest = new List<PlanDoc.Rect4>();
            for (int i0 = 0; i0 < nx; i0++)
                for (int j0 = 0; j0 < ny; j0++)
                    for (int i1 = i0; i1 < nx; i1++)
                        for (int j1 = j0; j1 < ny; j1++)
                        {
                            if (!Full(i0, j0, i1, j1)) continue;
                            if (Full(i0 - 1, j0, i1, j1) || Full(i0, j0 - 1, i1, j1) || Full(i0, j0, i1 + 1, j1) || Full(i0, j0, i1, j1 + 1)) continue;
                            biggest.Add(new PlanDoc.Rect4(xs[i0] - Over, ys[j0] - Over, xs[i1 + 1] + Over, ys[j1 + 1] + Over));
                        }
            var bb = new Boxes();
            foreach (var r in biggest) bb.Add(r.x0, r.y0, z, r.x1, r.y1, z + Board);
            bb.Make("Roof_eaves", parent, true, board);
            // the tiles: every slope laid in courses (HouseBuilder.Outside.cs), ridge and hip tiles over where the slopes meet
            var rm = new RoofMesh();
            float zb = z + Board;
            foreach (var r in biggest)
            {
                float w = r.x1 - r.x0, dd = r.y1 - r.y0, half = Mathf.Min(w, dd) / 2, top = zb + Mathf.Min(half * Steep, Tallest);
                Vector3 a = PlanDoc.World(r.x0, r.y0, zb), b = PlanDoc.World(r.x1, r.y0, zb), c = PlanDoc.World(r.x1, r.y1, zb), e = PlanDoc.World(r.x0, r.y1, zb);
                Vector3 r0, r1;
                if (w >= dd)
                {
                    r0 = PlanDoc.World(r.x0 + half, r.y0 + half, top); r1 = PlanDoc.World(r.x1 - half, r.y0 + half, top);
                    rm.Slope(a, b, r1, r0); rm.Slope(b, c, r1); rm.Slope(c, e, r0, r1); rm.Slope(e, a, r0);
                    rm.Capping(a, r0); rm.Capping(e, r0); rm.Capping(b, r1); rm.Capping(c, r1);
                }
                else
                {
                    r0 = PlanDoc.World(r.x0 + half, r.y0 + half, top); r1 = PlanDoc.World(r.x0 + half, r.y1 - half, top);
                    rm.Slope(a, b, r0); rm.Slope(b, c, r1, r0); rm.Slope(c, e, r1); rm.Slope(e, a, r0, r1);
                    rm.Capping(a, r0); rm.Capping(b, r0); rm.Capping(c, r1); rm.Capping(e, r1);
                }
                rm.Capping(r0, r1);
            }
            rm.Make("Roof_pitched", parent, tiles, true);
            if (!_inside) RoofFittings(d, biggest, Over, zb, parent, brick, topStoreyZ);
        }

        /// <summary>Is the ground just past this end of a side, and just outside it, clear of every room (so the
        /// outside wall can turn the corner there)?</summary>
        static bool _keepSliding;

        /// <summary>(a door painted any color carries it in its name: "door_6F98AE")</summary>
        static string LeafHex(string leaf) => leaf != null && leaf.Length == 11 && leaf.StartsWith("door_") && leaf.Skip(5).All(Uri.IsHexDigit) ? leaf.Substring(5) : "F3E9D7";
        static bool Threshold(string kind) => kind == "door" || kind == "arch" || kind == "open";

        /// <summary>How far a stretch of outside wall (or the roof's edge over it) runs: round the corner at an end of
        /// the room's side where the house really turns a corner. Only the north and south sides go round, so a corner
        /// is covered once; and never past a neighbour whose wall carries straight on.</summary>
        static (float, float) RoundCorner(PlanDoc d, PlanDoc.Room r, char side, float ea, float eb, float a0, float a1)
        {
            if (side == 'E' || side == 'W') return (ea, eb);
            if (Mathf.Abs(ea - a0) < 0.001f && Free(d, r, side, a0 - FT / 2) && Free(d, r, side, a0 - FT / 2, true)) ea -= FT;
            if (Mathf.Abs(eb - a1) < 0.001f && Free(d, r, side, a1 + FT / 2) && Free(d, r, side, a1 + FT / 2, true)) eb += FT;
            return (ea, eb);
        }

        static bool Free(PlanDoc d, PlanDoc.Room r, char side, float along, bool inner = false)
        {
            float pos = r.Side(side), o = side == 'N' || side == 'E' ? FT / 2 : -FT / 2;
            if (inner) o = -o;
            float x = side == 'N' || side == 'S' ? along : pos + o, y = side == 'N' || side == 'S' ? pos + o : along;
            foreach (var other in d.RoomsOn(r.storey)) if (!other.Outdoor && other.Contains(x, y)) return false;
            return true;
        }

        // ------------------------------------------------------------------ what goes in an opening

        static Material _glass;

        static void Fit(PlanDoc d, PlanDoc.Opening o, PlanDoc.Storey st, Transform parent, Material white)
        {
            if (!d.OnAWall(o)) return;
            float z = st.z, a = o.at - o.w / 2, b = o.at + o.w / 2;
            bool alongX = o.axis == 'y';          // the wall runs along x (it is the line y = pos)
            // is it in an outside wall? then the hole is deeper on the outside
            bool roomLow = d.RoomsOn(st.id).Any(r => !r.Outdoor && (alongX ? Mathf.Abs(r.y1 - o.pos) < 0.02f && r.x0 < o.at && r.x1 > o.at : Mathf.Abs(r.x1 - o.pos) < 0.02f && r.y0 < o.at && r.y1 > o.at));
            bool roomHigh = d.RoomsOn(st.id).Any(r => !r.Outdoor && (alongX ? Mathf.Abs(r.y0 - o.pos) < 0.02f && r.x0 < o.at && r.x1 > o.at : Mathf.Abs(r.x0 - o.pos) < 0.02f && r.y0 < o.at && r.y1 > o.at));
            bool shaftSide = d.ShaftOn(st.id) && (alongX ? (Mathf.Abs(d.shaft[1] - o.pos) < 0.02f || Mathf.Abs(d.shaft[3] - o.pos) < 0.02f) : (Mathf.Abs(d.shaft[0] - o.pos) < 0.02f || Mathf.Abs(d.shaft[2] - o.pos) < 0.02f));
            float lo = roomLow ? -PlanDoc.T : shaftSide ? -0.02f : -_outerT, hi = roomHigh ? PlanDoc.T : shaftSide ? 0.02f : _outerT;      // how far the wall reaches either side of its line
            // a box across the wall: u along it, d through it (from the line), z up
            void Box(Boxes bx, float u0, float u1, float d0, float d1, float z0, float z1, int sub = 0)
            {
                if (alongX) bx.Add(u0, o.pos + d0, z + z0, u1, o.pos + d1, z + z1, sub);
                else bx.Add(o.pos + d0, u0, z + z0, o.pos + d1, u1, z + z1, sub);
            }
            Vector3 At(float u, float dd, float zz) => alongX ? PlanDoc.World(u, o.pos + dd, z + zz) : PlanDoc.World(o.pos + dd, u, z + zz);

            // a doorway in an outside wall: a wooden threshold across the outer part of the wall, a little proud of the floor
            if (o.zb <= 0.001f && Threshold(o.kind) && roomLow != roomHigh && !shaftSide)
            {
                var tb = new Boxes();
                Box(tb, a, b, roomLow ? 0 : lo, roomLow ? hi : 0, -0.2f, 0.006f);
                tb.Make("Threshold_" + o.id, parent, true, Mat("trim_wood", "DEAC79"));
            }
            switch (o.kind)
            {
                case "open": return;
                case "arch":
                case "door":
                {
                    if (o.kind == "arch" && o.id == "Balcony_Door" && _keepSliding) return;      // (the sliding door's own frame stands here)
                    var fb = new Boxes();
                    float j = 0.045f;
                    Box(fb, a - j, a + 0.012f, lo - 0.012f, hi + 0.012f, 0, o.zt + j);
                    Box(fb, b - 0.012f, b + j, lo - 0.012f, hi + 0.012f, 0, o.zt + j);
                    Box(fb, a - j, b + j, lo - 0.012f, hi + 0.012f, o.zt - 0.012f, o.zt + j);
                    fb.Make((o.kind == "arch" ? "Arch_" : "Door_") + o.id + "_Frame2", parent, false, white);
                    if (!_inside && roomLow != roomHigh && !shaftSide && !d.Underground(st))
                    {
                        // from outside: a front door's surround, or over any other doorway a stone lintel
                        var ob = new Boxes();
                        if (o.kind == "door" && o.zb <= 0.001f && Mathf.Abs(z) < 0.3f && o.w <= 1.7f)
                        {
                            DressDoor(ob, Box, a, o.w, o.zt, roomLow ? 1f : -1f, _outerT);
                            // a lantern beside it, at the latch side if the wall is clear there (no window, no corner), else the other
                            foreach (float lu in new[] { o.hingeB ? a - 0.46f : b + 0.46f, o.hingeB ? b + 0.46f : a - 0.46f })
                            {
                                bool clear = !d.openings.Any(x => x != o && x.storey == o.storey && x.axis == o.axis && Mathf.Abs(x.pos - o.pos) < 0.02f && Mathf.Abs(x.at - lu) < x.w / 2 + 0.2f);
                                var home = d.RoomsOn(st.id).FirstOrDefault(r => !r.Outdoor && (alongX ? (Mathf.Abs(r.y1 - o.pos) < 0.02f || Mathf.Abs(r.y0 - o.pos) < 0.02f) && r.x0 < o.at && r.x1 > o.at : (Mathf.Abs(r.x1 - o.pos) < 0.02f || Mathf.Abs(r.x0 - o.pos) < 0.02f) && r.y0 < o.at && r.y1 > o.at));
                                if (home != null) clear &= alongX ? lu > home.x0 - 0.05f && lu < home.x1 + 0.05f : lu > home.y0 - 0.05f && lu < home.y1 + 0.05f;
                                if (!clear) continue;
                                DoorLantern(o.id, parent, Box, At, lu, roomLow ? 1f : -1f, _outerT);
                                // the house's number: on the wall at the door's other side, or under the lantern if a window is there
                                if (!string.IsNullOrEmpty(DoorNumber))
                                {
                                    float pu = lu < o.at ? b + 0.44f : a - 0.44f;
                                    bool free = !d.openings.Any(x => x != o && x.storey == o.storey && x.axis == o.axis && Mathf.Abs(x.pos - o.pos) < 0.02f && Mathf.Abs(x.at - pu) < x.w / 2 + 0.2f);
                                    if (home != null) free &= alongX ? pu > home.x0 - 0.05f && pu < home.x1 + 0.05f : pu > home.y0 - 0.05f && pu < home.y1 + 0.05f;
                                    DoorPlate(o.id, parent, Box, At, free ? pu : lu, free ? 1.6f : 1.4f, roomLow ? 1f : -1f, _outerT, DoorNumber);
                                }
                                break;
                            }
                        }
                        else DressLintel(ob, Box, a, o.w, o.zt, roomLow ? 1f : -1f, _outerT);
                        ob.Make("Facade_stone_" + o.id, parent, false, Stone());
                    }
                    if (o.kind == "arch") return;
                    // (a front door: the way in from outside, at the ground; its outer face is a painted, panelled one with brass)
                    bool frontDoor = !_inside && roomLow != roomHigh && !shaftSide && !d.Underground(st) && o.kind == "door" && o.zb <= 0.001f && Mathf.Abs(z) < 0.3f && o.w <= 1.7f;
                    var lb = new Boxes();
                    Box(lb, a + 0.015f, b - 0.015f, -0.02f, 0.02f, 0.01f, o.zt - 0.015f);
                    // two raised panels a side, and a knob each side
                    foreach (float face in new[] { -0.026f, 0.02f })
                    {
                        if (frontDoor && (face > 0) == roomLow) continue;
                        Box(lb, a + 0.13f, b - 0.13f, face, face + 0.006f, 0.16f, o.zt * 0.44f);
                        Box(lb, a + 0.13f, b - 0.13f, face, face + 0.006f, o.zt * 0.5f, o.zt - 0.16f);
                    }
                    float knobAt = o.hingeB ? a + 0.09f : b - 0.09f;
                    Box(lb, knobAt - 0.025f, knobAt + 0.025f, -0.07f, 0.07f, 0.98f, 1.03f, 1);
                    // (the 2 keeps its name apart from the built house's door of the same name, which is only hidden)
                    var leafMats = new List<Material> { Mat(o.leaf, LeafHex(o.leaf)), Mat("metal_brass", "D9B36A") };
                    if (frontDoor) FrontDoorFace(lb, Box, leafMats, a + 0.015f, b - 0.015f, o.zt - 0.015f, roomLow ? 1f : -1f, knobAt);
                    var leaf = lb.Make((o.id.StartsWith("Door_") ? "" : "Door_") + o.id + "_Leaf2", parent, false, leafMats.ToArray());
                    var swing = Swing(leaf, At(o.hingeB ? b - 0.015f : a + 0.015f, 0, 0), false);
                    if (swing != null) swing.locked = o.locked;
                    return;
                }
                case "window":
                {
                    if (o.facade && _inside)
                    {
                        // a window of a town building's own front: its glass and frame are out in the front (Town/Opened.cs); in here a
                        // sill on the room's side
                        var sb = new Boxes();
                        float sFrom = roomLow ? lo - 0.05f : lo, sTo = roomHigh ? hi + 0.05f : hi;
                        if (o.zb > 0.05f) Box(sb, a - 0.04f, b + 0.04f, sFrom, sTo, o.zb - 0.035f, o.zb + 0.008f);
                        if (roomLow) Surround(sb, Box, a, b, o.zb, o.zt, lo, -1f, 9f, st.h, 1, 0); if (roomHigh) Surround(sb, Box, a, b, o.zb, o.zt, hi, 1f, 9f, st.h, 1, 0);
                        sb.Make("Win_" + o.id, parent, true, Mat("wood_honey", "D9AA74"), white);
                        return;
                    }
                    var fb = new Boxes();
                    float j = 0.05f, mid = (lo + hi) / 2, dz = 0.06f;
                    Box(fb, a, a + j, mid - dz, mid + dz, o.zb, o.zt);
                    Box(fb, b - j, b, mid - dz, mid + dz, o.zb, o.zt);
                    Box(fb, a, b, mid - dz, mid + dz, o.zt - j, o.zt);
                    Box(fb, a, b, mid - dz, mid + dz, o.zb, o.zb + j);
                    for (int m = 1; m <= o.mullions; m++)
                    {
                        float u = Mathf.Lerp(a, b, m / (o.mullions + 1f));
                        Box(fb, u - 0.02f, u + 0.02f, mid - 0.04f, mid + 0.04f, o.zb + j, o.zt - j);
                    }
                    Box(fb, a + j, b - j, mid - 0.03f, mid + 0.03f, o.zb + (o.zt - o.zb) * 0.62f - 0.018f, o.zb + (o.zt - o.zb) * 0.62f + 0.018f);      // a transom bar
                    // a sill on the inside: whichever side has a room
                    // (it stands a little proud of the wall on both sides and its top lies over the bottom of the hole,
                    // never level with it: two faces in one plane flicker)
                    float sillFrom = roomLow ? lo - 0.05f : lo - 0.025f, sillTo = roomHigh ? hi + 0.05f : hi + 0.025f;
                    Box(fb, a - 0.04f, b + 0.04f, sillFrom, sillTo, o.zb - 0.035f, o.zb + 0.008f, 1);
                    if (roomLow) Surround(fb, Box, a, b, o.zb, o.zt, lo, -1f, dz - mid, st.h, 0, 1); if (roomHigh) Surround(fb, Box, a, b, o.zb, o.zt, hi, 1f, mid + dz, st.h, 0, 1);
                    fb.Make("Win_" + o.id, parent, true, white, Mat("wood_honey", "D9AA74"));
                    if (!_inside && roomLow != roomHigh && !shaftSide && !d.Underground(st))
                    {
                        var ob = new Boxes();
                        DressWindow(ob, Box, a, o.w, o.zb, o.zt, roomLow ? 1f : -1f, _outerT);
                        ob.Make("Facade_stone_" + o.id, parent, false, Stone());
                    }
                    var gb = new Boxes();
                    Box(gb, a + j, b - j, mid - 0.004f, mid + 0.004f, o.zb + j, o.zt - j);
                    if (_glass == null)
                    {
                        _mats.TryGetValue("glass_window", out _glass);
                        if (_glass == null) _mats.TryGetValue("glass_clear", out _glass);
                        if (_glass == null) _glass = new Material(Shader.Find("Together/Glass"));
                    }
                    gb.Make("Win_" + o.id + "_Glass", parent, true, _glass);
                    return;
                }
                case "walkthrough": return;      // (drawn with the walls: it is only wall that isn't there)
                case "bookcase": Bookcase(d, o, st, parent, a, b, lo, hi, At, Box); return;
                case "mirror": MirrorDoor(o, parent, a, b, lo, hi, At, Box); return;
                case "panel": Panel(d, o, st, parent, a, b, lo, hi, At, Box, roomLow, roomHigh); return;
            }
        }

        static Door Swing(GameObject leaf, Vector3 hinge, bool secret)
        {
            if (leaf == null) return null;
            var mr = leaf.GetComponent<MeshRenderer>();
            var box = leaf.AddComponent<BoxCollider>();
            var took = Taken(mr); box.center = took.center; box.size = took.size;
            var door = leaf.AddComponent<Door>();
            door.kind = Door.Kind.Swing;
            door.hinge = hinge;
            door.secret = secret;
            return door;
        }

        delegate void BoxFn(Boxes bx, float u0, float u1, float d0, float d1, float z0, float z1, int sub = 0);

        /// <summary>The hidden spot of a secret door: looking right at it and pressing Use works the door.</summary>
        static SecretSpot Spot(Door door, Vector3 centre, Vector3 size, string hint, string hintOpen = null)
        {
            var go = new GameObject("Secret spot");
            go.transform.SetParent(door.transform, false);
            go.transform.position = centre;
            var c = go.AddComponent<BoxCollider>();
            c.size = size;
            var s = go.AddComponent<SecretSpot>();
            s.door = door; s.hint = hint; s.hintOpen = hintOpen;
            return s;
        }

        /// <summary>The back of a one-sided secret door (a bookcase, a mirror). From the room behind, it is plainly a door: the
        /// whole of its back, seen through the doorway, pushes it open and pulls it shut. (Her report: once through, it
        /// couldn't be shut behind you, and once shut, nobody behind it could get out.) From its front nothing of this
        /// can be reached: it lies behind the leaf.</summary>
        static void Behind(Door door, Vector3 c0, Vector3 c1, Vector3 away, string what)
        {
            var s = Spot(door, (c0 + c1) / 2, new Vector3(Mathf.Abs(c1.x - c0.x), Mathf.Abs(c1.y - c0.y), Mathf.Abs(c1.z - c0.z)), "Use: push the " + what + " open", "Use: pull the " + what + " shut");
            s.behind = true; s.away = away.normalized;
        }

        /// <summary>A bookcase that is a door: pull the one red book. It faces the room on the low side of the wall's
        /// line (or the other, flipped); from behind it is a plain board.</summary>
        static void Bookcase(PlanDoc d, PlanDoc.Opening o, PlanDoc.Storey st, Transform parent, float a, float b, float lo, float hi, Func<float, float, float, Vector3> At, BoxFn Box)
        {
            float s = o.flip ? 1f : -1f;                       // which way the shelves face
            float face = o.flip ? hi : lo;                     // the wall's face on that side
            // (all of it stands a hair out from the wall: its back board used to sit in the wall with its front level with
            // the wall's face, and round the doorway the two flickered through each other behind the books)
            float back = face + s * 0.004f;
            var wood = Mat("wood_walnut", "7B5540");
            var bb = new Boxes();
            void B(float u0, float u1, float t0, float t1, float z0, float z1, int sub = 0)
            {
                float d0 = back + s * t0, d1 = back + s * t1;
                Box(bb, u0, u1, Mathf.Min(d0, d1), Mathf.Max(d0, d1), z0, z1, sub);
            }
            float w0 = a - 0.06f, w1 = b + 0.06f, top = o.zt + 0.08f, depth = 0.32f;
            B(w0, w1, 0, 0.02f, 0.0f, top);                      // back board (it covers the doorway)
            B(w0, w0 + 0.03f, 0, depth, 0, top); B(w1 - 0.03f, w1, 0, depth, 0, top);
            B(w0, w1, 0, depth, top - 0.035f, top); B(w0, w1, 0, depth, 0.0f, 0.09f);
            int shelves = 5;
            Vector3 spotAt = Vector3.zero; Vector3 spotSize = Vector3.one * 0.1f;
            for (int k = 0; k < shelves; k++)
            {
                float sz = 0.09f + (top - 0.125f) * k / shelves;
                if (k > 0) B(w0 + 0.03f, w1 - 0.03f, 0.02f, depth - 0.01f, sz - 0.012f, sz + 0.012f);
                // books along the shelf: different heights and thicknesses, a few leaning gaps
                float u = w0 + 0.045f; int n = 0;
                float room = (top - 0.125f) / shelves - 0.05f;
                while (u < w1 - 0.09f)
                {
                    float seed = Mathf.Abs(Mathf.Sin((k * 31 + n * 17 + o.at * 7.3f) * 12.9898f) * 43758.5453f) % 1f;
                    float seed2 = Mathf.Abs(Mathf.Sin((k * 13 + n * 29 + o.pos * 3.1f) * 78.233f) * 12345.678f) % 1f;
                    float tw = 0.022f + 0.03f * seed, th = room * (0.62f + 0.36f * seed2);
                    if (seed > 0.9f) { u += 0.05f; n++; continue; }
                    bool red = k == 2 && spotAt == Vector3.zero && u > (w0 + w1) / 2 - 0.1f;
                    int sub = red ? 2 : 3 + (int)(seed2 * 5.99f);
                    B(u, u + tw, 0.06f, depth - 0.03f - 0.03f * seed, sz + 0.012f, sz + 0.012f + th, sub);
                    if (red)
                    {
                        spotAt = At(u + tw / 2, back + s * (depth - 0.06f), sz + 0.012f + th / 2);
                        spotSize = new Vector3(0.09f, th + 0.02f, 0.09f);
                    }
                    u += tw + 0.003f; n++;
                }
            }
            var mats = new List<Material> { wood, wood, Mat("book_red_secret", "B8323F") };
            foreach (var hex in new[] { "6E8FB5", "D9B36A", "7FA37A", "B58BC2", "E3C9A0", "5E6E8C" }) mats.Add(Mat("book_y_" + hex, hex));
            // a brass pull on its back, by the edge that swings (seen only from the room behind)
            mats.Add(Mat("metal_brass", "D9B36A"));
            float hu = o.hingeB ? a + 0.14f : b - 0.14f, hz = Mathf.Min(1.0f, o.zt * 0.5f);
            B(hu - 0.012f, hu + 0.012f, -0.038f, 0f, hz - 0.07f, hz - 0.046f, 9); B(hu - 0.012f, hu + 0.012f, -0.038f, 0f, hz + 0.046f, hz + 0.07f, 9);
            B(hu - 0.012f, hu + 0.012f, -0.05f, -0.036f, hz - 0.07f, hz + 0.07f, 9);
            var leaf = bb.Make("Secret_" + o.id + "_Leaf", parent, false, mats.ToArray());
            var door = Swing(leaf, At(o.hingeB ? w1 : w0, back, 0), true);
            door.oneWay = true;      // it can only swing out into the room it stands in
            door.opensToward = At(o.at, face + s * 1.5f, 0);
            Spot(door, spotAt, spotSize, "Use: pull this book");
            Behind(door, At(a + 0.01f, back - s * 0.056f, 0.01f), At(b - 0.01f, back, o.zt - 0.01f), At(o.at, face - s, 1) - At(o.at, face, 1), "bookcase");
        }

        /// <summary>A tall mirror in a gilt frame that swings open: press the bottom corner of its frame.</summary>
        static void MirrorDoor(PlanDoc.Opening o, Transform parent, float a, float b, float lo, float hi, Func<float, float, float, Vector3> At, BoxFn Box)
        {
            float s = o.flip ? 1f : -1f, face = o.flip ? hi : lo;
            var bb = new Boxes();
            void B(float u0, float u1, float t0, float t1, float z0, float z1, int sub = 0)
            {
                float d0 = face + s * t0, d1 = face + s * t1;
                Box(bb, u0, u1, Mathf.Min(d0, d1), Mathf.Max(d0, d1), z0, z1, sub);
            }
            float w0 = a - 0.07f, w1 = b + 0.07f, top = o.zt + 0.08f, f = 0.075f;
            B(w0, w1, 0.004f, 0.02f, 0.0f, top, 2);                                   // backing board (covers the doorway)
            B(w0, w0 + f, 0.02f, 0.05f, 0, top); B(w1 - f, w1, 0.02f, 0.05f, 0, top);
            B(w0, w1, 0.02f, 0.05f, top - f, top); B(w0, w1, 0.02f, 0.05f, 0, f);
            // the glass: one sheet, facing the room
            float gd = face + s * 0.024f;
            bb.Quad(At(w0 + f, gd, f), At(w1 - f, gd, f), At(w1 - f, gd, top - f), At(w0 + f, gd, top - f), (At(o.at, face + s, 1) - At(o.at, face, 1)).normalized, 1);
            // a gilt pull on its back, by the edge that swings (seen only from the room behind)
            float hu = o.hingeB ? a + 0.14f : b - 0.14f, hz = Mathf.Min(1.0f, o.zt * 0.5f);
            B(hu - 0.012f, hu + 0.012f, -0.034f, 0.004f, hz - 0.07f, hz - 0.046f); B(hu - 0.012f, hu + 0.012f, -0.034f, 0.004f, hz + 0.046f, hz + 0.07f);
            B(hu - 0.012f, hu + 0.012f, -0.046f, -0.032f, hz - 0.07f, hz + 0.07f);
            var leaf = bb.Make("Secret_" + o.id + "_Leaf", parent, false, Mat("metal_gold", "D9B25A"), Mat("mirror", "E0E8EE"), Mat("wood_walnut", "7B5540"));
            var door = Swing(leaf, At(o.hingeB ? w1 : w0, face, 0), true);
            door.oneWay = true;
            door.opensToward = At(o.at, face + s * 1.5f, 0);
            float cu = o.hingeB ? w0 + f / 2 : w1 - f / 2;
            Spot(door, At(cu, face + s * 0.035f, f / 2), new Vector3(0.12f, 0.12f, 0.12f), "Use: press the frame here");
            Behind(door, At(a + 0.01f, face - s * 0.052f, 0.01f), At(b - 0.01f, face + s * 0.004f, o.zt - 0.01f), At(o.at, face - s, 1) - At(o.at, face, 1), "door");
        }

        /// <summary>A piece of the wall that is a door: the same covering as the wall either side, a hairline round it,
        /// the skirting carried across. Press its top corner.</summary>
        static void Panel(PlanDoc d, PlanDoc.Opening o, PlanDoc.Storey st, Transform parent, float a, float b, float lo, float hi, Func<float, float, float, Vector3> At, BoxFn Box, bool roomLow, bool roomHigh)
        {
            var pivot = new GameObject("Secret_" + o.id + "_Leaf");
            pivot.transform.SetParent(parent, false);
            bool alongX = o.axis == 'y';
            float gap = 0.004f;
            var whole = new Boxes();
            Box(whole, a + gap, b - gap, lo, hi, 0, o.zt - gap);
            // each face is part of the wall of the room it looks into, so it wears whatever that wall wears
            foreach (bool low in new[] { true, false })
            {
                var room = d.RoomsOn(st.id).FirstOrDefault(r => !r.Outdoor && (alongX
                    ? Mathf.Abs((low ? r.y1 : r.y0) - o.pos) < 0.02f && r.x0 < o.at && r.x1 > o.at
                    : Mathf.Abs((low ? r.x1 : r.x0) - o.pos) < 0.02f && r.y0 < o.at && r.y1 > o.at));
                var fb = new Boxes();
                float d0 = low ? lo : 0.001f, d1 = low ? -0.001f : hi;
                Box(fb, a + gap, b - gap, d0, d1, 0, o.zt - gap, 0);
                if (room != null && room.trim)
                {
                    float sk0 = low ? lo - 0.02f : hi, sk1 = low ? lo : hi + 0.02f;
                    Box(fb, a + gap, b - gap, sk0, sk1, 0, 0.11f, 1); Box(fb, a + gap, b - gap, low ? lo - 0.012f : hi, low ? lo : hi + 0.012f, 0.11f, SkirtTop, 1);
                }
                char side = alongX ? (low ? 'N' : 'S') : (low ? 'E' : 'W');
                string name = room != null ? room.id + "_wall_" + side : "Facade_panel_" + o.id;
                fb.Make(name, pivot.transform, false, room != null ? Mat(room.wall, "EEE0C9") : Mat("facade_render", "F1DCC6"), Mat("trim_wood", "DEAC79"));
            }
            var box = pivot.AddComponent<BoxCollider>();
            Vector3 c0 = At(a + gap, lo, 0), c1 = At(b - gap, hi, o.zt - gap);
            box.center = (c0 + c1) / 2; box.size = new Vector3(Mathf.Abs(c1.x - c0.x), Mathf.Abs(c1.y - c0.y), Mathf.Abs(c1.z - c0.z));
            var door = pivot.AddComponent<Door>();
            door.kind = Door.Kind.Swing;
            door.hinge = At(o.hingeB ? b - gap : a + gap, 0, 0);
            door.secret = true;
            float cu = o.hingeB ? a + 0.14f : b - 0.14f;
            Vector3 sc = At(cu, (lo + hi) / 2, o.zt - 0.16f);
            Spot(door, sc, alongX ? new Vector3(0.24f, 0.24f, hi - lo + 0.06f) : new Vector3(hi - lo + 0.06f, 0.24f, 0.24f), "Use: press here");
        }

        // ------------------------------------------------------------------ added stairs and hatches

        static void BuildStair(PlanDoc d, PlanDoc.Stair s, Transform parent)
        {
            int at = d.IndexOf(s.storey);
            if (at < 0 || at + 1 >= d.storeys.Count) return;
            float z0 = d.storeys[at].z, z1 = d.storeys[at + 1].z, rise = z1 - z0;
            int steps = s.Steps(rise);
            float riser = rise / steps, hw = s.Wide / 2, tread = s.Deep;
            var go = new GameObject("Stairs_" + s.id);
            go.transform.SetParent(parent, false);
            // built facing north at the plan's origin, then turned and moved: (x across, y along the climb)
            Vector3 P(float x, float y, float z)
            {
                float px, py;
                switch (s.dir) { case 0: px = x; py = y; break; case 1: px = y; py = -x; break; case 2: px = -x; py = -y; break; default: px = -y; py = x; break; }
                return PlanDoc.World(s.x + px, s.y + py, z);
            }
            var tb = new Boxes();
            void B(float x0, float y0, float za, float x1, float y1, float zb, int sub = 0)
            {
                Vector3 p = P(x0, y0, za), q = P(x1, y1, zb);
                tb.AddWorld(Vector3.Min(p, q), Vector3.Max(p, q), sub);
            }
            for (int i = 0; i < steps; i++)
            {
                float y = i * tread, top = z0 + (i + 1) * riser;
                // (the top tread stands a hair proud of the floor it meets: level with it, its nose would flicker against the floor)
                B(-hw, y, top - 0.045f, hw, y + tread + 0.02f, top + (i == steps - 1 ? 0.004f : 0f));                       // tread
                B(-hw + 0.02f, y, top - riser, hw - 0.02f, y + 0.02f, top - 0.045f, 1);                  // riser
            }
            float run = steps * tread, slope = riser / tread, last = (steps - 1) * tread; float Nose(float y) => z0 + riser + y * slope;      // (the line along the edges of the treads)
            // a bar that climbs, its two ends upright: at ya from the first height to the second, at yb from the third to the fourth
            void Climb(float x0, float x1, float ya, float a0, float a1, float yb, float b0, float b1, int sub)
            {
                Vector3 o = P(0, 0, z0), across = P(1, 0, z0) - o, along = P(0, 1, z0) - o, a = P(x0, ya, a0), b = P(x1, ya, a0), c = P(x1, ya, a1), e = P(x0, ya, a1), f = P(x0, yb, b0), g = P(x1, yb, b0), h = P(x1, yb, b1), k = P(x0, yb, b1);
                Vector3 up = Vector3.Cross(k - e, c - e).normalized, low = Vector3.Cross(f - a, b - a).normalized; if (up.y < 0) up = -up; if (low.y > 0) low = -low;
                tb.Quad(a, f, k, e, -across, sub); tb.Quad(b, g, h, c, across, sub); tb.Quad(e, k, h, c, up, sub); tb.Quad(a, f, g, b, low, sub); tb.Quad(a, b, c, e, -along, sub); tb.Quad(f, g, h, k, along, sub);
            }
            // is there a wall close beside it (then a rail on brackets does, and nobody can fall off that side)?
            float Beside(string storey, float side)
            {
                Vector3 m = P(0, run / 2, 0), q = P(side * hw, run / 2, 0); float mx = -m.x, my = -m.z, qx = -q.x, qy = -q.z; var r = d.RoomAt(storey, mx, my); if (r == null) return 9; return Mathf.Abs(qx - mx) > Mathf.Abs(qy - my) ? (qx < mx ? qx - r.x0 : r.x1 - qx) : qy < my ? qy - r.y0 : r.y1 - qy;
            }
            bool[] open = new bool[2];
            for (int e = 0; e < 2; e++)
            {
                float o = e == 0 ? -1 : 1, x = o * (hw - 0.012f), wall = Beside(s.storey, o); open[e] = Beside(d.storeys[at + 1].id, o) > 0.18f;
                // the board the steps are let into, its foot on the floor, its head under the floor above
                float under = 0.24f, foot = Mathf.Clamp((under - riser) / slope, 0.02f, run), xa = x - 0.018f, xb = x + 0.018f, neck = last + 0.01f; if (wall < 0.18f && wall > 0) { if (o < 0) xa = -hw - wall; else xb = hw + wall; }      // (up to the wall, where there is one)
                Climb(xa, xb, 0.005f, z0, Nose(0.005f) + 0.035f, foot, z0, Nose(foot) + 0.035f, 1); Climb(xa, xb, foot, z0, Nose(foot) + 0.035f, neck, Nose(neck) - under, Nose(neck) + 0.002f, 1); B(xa, neck, z1 - under, xb, run + 0.02f, z1 + 0.002f, 1);
                if (wall < 0.18f)
                {
                    // on the wall's side: a rail on iron-gray brackets
                    float rx = o * (hw - 0.035f); Climb(rx - 0.022f, rx + 0.022f, 0.06f, Nose(0.06f) + 0.84f, Nose(0.06f) + 0.89f, last + 0.06f, Nose(last + 0.06f) + 0.84f, Nose(last + 0.06f) + 0.89f, 0);
                    int brackets = Mathf.Max(2, Mathf.RoundToInt(run / 1.1f)); for (int i = 0; i < brackets; i++) { float y = Mathf.Lerp(0.3f, last - 0.15f, i / (brackets - 1f)), z = Nose(y) + 0.80f, w0 = rx - o * 0.012f, w1 = o * (hw + Mathf.Max(0.002f, wall)); B(Mathf.Min(w0, w1), y - 0.012f, z, Mathf.Max(w0, w1), y + 0.012f, z + 0.022f, 1); B(rx - 0.012f, y - 0.012f, z, rx + 0.012f, y + 0.012f, z + 0.05f, 1); }
                    continue;
                }
                // the open side: a post at the foot and at the head, a rail that climbs between them, two sticks to a step
                void Post(float y, float za, float zb) { B(x - 0.042f, y - 0.042f, za, x + 0.042f, y + 0.042f, zb, 1); B(x - 0.055f, y - 0.055f, zb, x + 0.055f, y + 0.055f, zb + 0.028f, 0); B(x - 0.034f, y - 0.034f, zb + 0.028f, x + 0.034f, y + 0.034f, zb + 0.052f, 0); }
                float p0 = 0.055f, p1 = run - 0.03f, h0 = 0.83f, h1 = 0.885f; Post(p0, z0, Nose(p0) + 0.96f); Post(p1, z1 - under, z1 + 1.0f); float k1 = Mathf.Min(last + 0.02f, p1 - 0.05f);
                Climb(x - 0.028f, x + 0.028f, p0 + 0.042f, Nose(p0 + 0.042f) + h0, Nose(p0 + 0.042f) + h1, k1, Nose(k1) + h0, Nose(k1) + h1, 0); B(x - 0.028f, k1, Nose(k1) + h0, x + 0.028f, p1 - 0.042f, Nose(k1) + h1, 0);
                for (int i = 0; i < steps; i++) for (int t = 0; t < 2; t++) { float y = (i + 0.28f + t * 0.5f) * tread; if (y < p0 + 0.09f || y > p1 - 0.08f) continue; float ys = Mathf.Min(y, k1); B(x - 0.012f, y - 0.012f, Mathf.Min(Nose(y), z1) + 0.0f, x + 0.012f, y + 0.012f, Nose(ys) + h0 + 0.01f, 1); }
            }
            // boarded underneath
            { float under = 0.225f, foot = Mathf.Clamp((under - riser) / slope, 0.02f, run); Climb(-hw + 0.02f, hw - 0.02f, foot, z0 + 0.002f, z0 + 0.02f, last, Nose(last) - under, Nose(last) - under + 0.018f, 1); B(-hw + 0.02f, last, z1 - under, hw - 0.02f, run, z1 - under + 0.018f, 1); }
            Flight.On(go, P(0, 0, z0), P(0, 1, z0) - P(0, 0, z0), hw, steps, tread, riser);      // (feet go on the treads: Avatar/AvatarBody.Ground)
            var made = tb.Make("Stairs_" + s.id + "_Steps", go.transform, false, Mat("wood_honey", "D9AA74"), s.narrow ? Mat("wood_oak_old", "9B7A5C") : Mat("paint_white", "F6F0E8"));
            // you walk up a smooth slope under the treads' noses, and can't step off the sides
            var ramp = new Mesh { name = "ramp" };
            Vector3 r0 = P(-hw, 0, z0), r1 = P(hw, 0, z0), r2 = P(hw, run, z1), r3 = P(-hw, run, z1), r4 = P(-hw, run, z0 - 0.2f), r5 = P(hw, run, z0 - 0.2f);
            Vector3 f0 = P(-hw, -0.02f, z0 - 0.2f), f1 = P(hw, -0.02f, z0 - 0.2f);
            ramp.vertices = new[] { r0, r1, r2, r3, r4, r5, f0, f1 };
            ramp.triangles = new[] { 0, 1, 2, 0, 2, 3, 0, 2, 1, 0, 3, 2, 3, 2, 5, 3, 5, 4, 3, 5, 2, 3, 4, 5 };
            var rampGo = new GameObject("Stairs_" + s.id + "_Ramp");
            rampGo.transform.SetParent(go.transform, false);
            rampGo.AddComponent<MeshCollider>().sharedMesh = ramp;
            foreach (float side in new[] { -hw, hw })
            {
                var wall = new GameObject("Stairs_" + s.id + "_Side").AddComponent<BoxCollider>();
                wall.transform.SetParent(go.transform, false);
                Vector3 p = P(side - 0.02f, 0.3f, z0), q = P(side + 0.02f, run, z1 + 1.0f);
                wall.center = (p + q) / 2; wall.size = new Vector3(Mathf.Abs(q.x - p.x), Mathf.Abs(q.y - p.y), Mathf.Abs(q.z - p.z));
            }
            // a rail round the hole upstairs, open at the top of the flight (none where a wall stands)
            var gb = Balusters(P, hw, run, z1, open[0], open[1]);
            gb.Make("Stairs_" + s.id + "_Guard", go.transform, true, s.narrow ? Mat("wood_oak_old", "9B7A5C") : Mat("paint_white", "F6F0E8"));
        }

        /// <summary>A rail on sticks round the top of a stair, open where one comes up; along its left and right only where it is asked for.</summary>
        static Boxes Balusters(Func<float, float, float, Vector3> P, float hw, float run, float z, bool left, bool right)
        {
            var b = new Boxes(); void G(float x0, float y0, float za, float x1, float y1, float zb) { Vector3 p = P(x0, y0, za), q = P(x1, y1, zb); b.AddWorld(Vector3.Min(p, q), Vector3.Max(p, q)); }
            void Side(float x0, float y0, float x1, float y1) { bool along = Mathf.Abs(y1 - y0) > Mathf.Abs(x1 - x0); G(x0, y0, z + 0.86f, x1, y1, z + 0.92f); G(x0, y0, z + 0.06f, x1, y1, z + 0.10f); float len = along ? y1 - y0 : x1 - x0; int n = Mathf.Max(2, Mathf.RoundToInt(len / 0.13f)); float cx = (x0 + x1) / 2, cy = (y0 + y1) / 2; for (int i = 0; i <= n; i++) { float t = i / (float)n * len, r = i == 0 || i == n ? 0.032f : 0.013f, x = along ? cx : x0 + t, y = along ? y0 + t : cy; G(x - r, y - r, z, x + r, y + r, z + (r > 0.02f ? 0.98f : 0.87f)); } }
            if (left) Side(-hw - 0.04f, -0.03f, -hw, run - 0.075f); if (right) Side(hw, -0.03f, hw + 0.04f, run - 0.075f); Side(-hw - (left ? 0.02f : 0), -0.05f, hw + (right ? 0.02f : 0), -0.01f); return b;
        }

        /// <summary>One side of a room that is open to the roof: up to the roof's underside all along, round its windows and doors.</summary>
        static void UpToTheRoof(Boxes b, PlanDoc.Room r, char side, float a0, float a1, float z, List<(float a, float b, float zb, float zt)> ops)
        {
            bool ns = side == 'N' || side == 'S'; float pos = r.Side(side), inn = side == 'N' || side == 'E' ? -PlanDoc.T : PlanDoc.T; float Top(float a) => Mathf.Max(z + 0.05f, Mathf.Max(ns ? _over(a, pos) : _over(pos, a), ns ? _over(a, pos + inn) : _over(pos + inn, a)) + 0.02f);
            var at = new List<float> { a0, a1 }; for (float a = Mathf.Ceil(a0 / 0.25f) * 0.25f; a < a1; a += 0.25f) at.Add(a); foreach (var o in ops) { at.Add(o.a); at.Add(o.b); } at = at.Where(a => a >= a0 && a <= a1).OrderBy(a => a).ToList();
            // (halved until each piece's top is as straight as the roof over it: beside a dormer the ceiling drops within a hand's breadth)
            for (int i = 0; i + 1 < at.Count;) { float p = at[i], q = at[i + 1], tp = Top(p), tq = Top(q); bool bent = false; if (q - p > 0.012f) for (int j = 1; j < 6 && !bent; j++) bent = Mathf.Abs(Top(Mathf.Lerp(p, q, j / 6f)) - Mathf.Lerp(tp, tq, j / 6f)) > 0.012f; if (bent) at.Insert(i + 1, (p + q) / 2); else i++; }
            for (int i = 0; i + 1 < at.Count; i++)
            {
                float p = at[i], q = at[i + 1]; if (q - p < 0.002f) continue; float mid = (p + q) / 2, from = z; float ta = Top(p), tb = Top(q); bool shut = false;
                foreach (var o in ops.Where(o => mid > o.a && mid < o.b).OrderBy(o => o.zb)) { if (o.zb > from + 0.01f) b.Slant(ns, pos, pos + inn, p, q, from, Mathf.Min(o.zb, ta), Mathf.Min(o.zb, tb)); from = Mathf.Max(from, o.zt); if (from >= Mathf.Max(ta, tb) - 0.005f) shut = true; }
                if (!shut) b.Slant(ns, pos, pos + inn, p, q, from, Mathf.Max(from + 0.001f, ta), Mathf.Max(from + 0.001f, tb));
                if (r.trim && from <= z + 0.001f || r.trim && ops.All(o => mid < o.a || mid > o.b || o.zb > z + 0.11f)) if (Mathf.Min(ta, tb) > z + 0.2f) { SideBox(b, r, side, p, q, z, z + 0.11f, PlanDoc.T, PlanDoc.T + 0.02f, 1); SideBox(b, r, side, p, q, z + 0.11f, z + SkirtTop, PlanDoc.T, PlanDoc.T + 0.012f, 1); }
            }
        }

        static void BuildHatch(PlanDoc d, PlanDoc.Hatch hch, Transform parent)
        {
            int at = d.IndexOf(hch.storey);
            if (at <= 0) return;
            float zTop = d.storeys[at].z, zLow = d.storeys[at - 1].z;
            var room = d.RoomAt(hch.storey, hch.x, hch.y);
            var go = new GameObject("Hatch_" + hch.id);
            go.transform.SetParent(parent, false);
            float hs = PlanDoc.Hatch.Size / 2; Door door = null;
            // (up to a loft of thin boards: an open hole with a ladder standing in it)
            if (!d.storeys[at].thin)
            {
            // the lid: a piece of the floor (it wears what the floor wears), sliding aside under the boards
            var lb = new Boxes();
            lb.Add(hch.x - hs + 0.004f, hch.y - hs + 0.004f, zTop - 0.06f, hch.x + hs - 0.004f, hch.y + hs - 0.004f, zTop - 0.001f);
            var lid = lb.Make(room != null ? room.id + "_floor" : "Hatch_lid", go.transform, false, Mat(room != null ? room.floor : "floor_honey", "D9AA74"));
            var pivot = new GameObject("Secret_" + hch.id + "_Lid");
            pivot.transform.SetParent(go.transform, false);
            lid.transform.SetParent(pivot.transform, true);
            var box = pivot.AddComponent<BoxCollider>();
            box.center = PlanDoc.World(hch.x, hch.y, zTop - 0.03f); box.size = new Vector3(PlanDoc.Hatch.Size, 0.06f, PlanDoc.Hatch.Size);
            door = pivot.AddComponent<Door>();
            door.kind = Door.Kind.Slide;
            door.slide = new Vector3(PlanDoc.Hatch.Size - 0.02f, -0.065f, 0);
            door.secret = true;
            // a little brass ring let into one board
            var rb = new Boxes();
            rb.Add(hch.x - 0.035f, hch.y - hs + 0.07f, zTop - 0.004f, hch.x + 0.035f, hch.y - hs + 0.13f, zTop + 0.006f);
            var ring = rb.Make("Hatch_ring", pivot.transform, false, Mat("metal_brass", "D9B36A"));
            Spot(door, PlanDoc.World(hch.x, hch.y - hs + 0.1f, zTop + 0.01f), new Vector3(0.12f, 0.06f, 0.12f), "Use: lift the ring");
            // open, the lid and its ring are away under the boards: the rim where the ring was still works the hatch from
            // above (her report of the other secret doors: 'once through, it couldn't be shut behind you')
            var rim = Spot(door, PlanDoc.World(hch.x, hch.y - hs + 0.07f, zTop + 0.005f), new Vector3(PlanDoc.Hatch.Size - 0.04f, 0.05f, 0.14f), "Use: lift the ring", "Use: slide the hatch shut");
            rim.transform.SetParent(go.transform, true);
            }
            // the ladder below
            var ld = new Boxes();
            // (worked out as if it leaned on the north side, then turned to the side it is on)
            Vector2 Q(float x, float y) => hch.dir switch { 1 => new Vector2(hch.x + y, hch.y - x), 2 => new Vector2(hch.x - x, hch.y - y), 3 => new Vector2(hch.x - y, hch.y + x), _ => new Vector2(hch.x + x, hch.y + y) };
            void L(float x0, float y0, float za, float x1, float y1, float zb) { Vector2 p = Q(x0, y0), q = Q(x1, y1); ld.Add(Mathf.Min(p.x, q.x), Mathf.Min(p.y, q.y), za, Mathf.Max(p.x, q.x), Mathf.Max(p.y, q.y), zb); }
            float ly = hs - 0.06f, lt = d.storeys[at].thin ? zTop + 0.75f : zTop - 0.2f;      // (a loft's ladder stands up through its floor, to hold on to)
            L(-0.22f, ly - 0.02f, zLow, -0.18f, ly + 0.02f, lt);
            L(0.18f, ly - 0.02f, zLow, 0.22f, ly + 0.02f, lt);
            for (float zz = zLow + 0.28f; zz < lt - 0.05f; zz += 0.28f) L(-0.18f, ly - 0.015f, zz - 0.015f, 0.18f, ly + 0.015f, zz + 0.015f);
            var ladder = ld.Make("Hatch_" + hch.id + "_Ladder", go.transform, true, Mat("wood_honey", "D9AA74"));
            var use = ladder.AddComponent<Ladder>();
            use.lid = door;
            Vector3 On(float x, float y, float z) { var p = Q(x, y); return PlanDoc.World(p.x, p.y, z); }
            use.foot = On(0, ly, zLow); use.head = On(0, ly, lt); use.first = use.step = 0.28f;
            if (lt < zTop) use.hold = On(0, hs + 0.07f, zTop + 0.02f);      // (the floor's edge, for the hands, once the rungs end under it)
            Vector2 foot = Q(0, -0.1f), head = Q(0, -hs - 0.45f);
            use.bottom = PlanDoc.World(foot.x, foot.y, zLow + 0.05f);
            use.top = PlanDoc.World(head.x, head.y, zTop + 0.05f);
            // looking down the open hatch from above, the ladder is what you use; a catch volume in the hole helps
            var hole = new GameObject("Hatch_" + hch.id + "_Hole").AddComponent<BoxCollider>();
            hole.transform.SetParent(go.transform, false);
            hole.isTrigger = true;
            hole.center = PlanDoc.World(hch.x, hch.y, zTop - 0.6f); hole.size = new Vector3(PlanDoc.Hatch.Size, 1.0f, PlanDoc.Hatch.Size);
        }
    }

    /// <summary>The light in one room of your house: its strength follows the time of day.</summary>
    public class RoomLamp : MonoBehaviour
    {
        static MoodController _shared; static int _looked = -1;
        Light _light; MoodController _moods; string _mood; float _full = 0.5f, _now = -1f; Color _tint; bool _tinting;
        /// <summary>Lit (1) or out (0), and how much brighter it seems from out in the dark: the towns set these (Town.Evening).</summary>
        [System.NonSerialized] public float share = 1f, boost = 1f;
        void Update()
        {
            using var tookHere = Hitches.Took("room lamps");
            if (_light == null) _light = GetComponent<Light>();
            if (_moods == null) { if (_shared == null && Time.frameCount != _looked) { _looked = Time.frameCount; _shared = FindFirstObjectByType<MoodController>(); } _moods = _shared; if (_moods == null) return; }      // (looked for once for all the lamps: each by itself went through everything there is)
            float want = _full * share * boost * Looks.RoomLamp; if (_now >= 0 && _now != want) { _now = Mathf.MoveTowards(_now, want, Time.deltaTime * 0.6f); _light.intensity = _now; }
            if (_tinting) { var c = _light.color; c = new Color(Mathf.MoveTowards(c.r, _tint.r, Time.deltaTime * 0.12f), Mathf.MoveTowards(c.g, _tint.g, Time.deltaTime * 0.12f), Mathf.MoveTowards(c.b, _tint.b, Time.deltaTime * 0.12f)); _light.color = c; _tinting = c != _tint; }
            if (_moods.Current == _mood) return;
            _mood = _moods.Current;
            string m = (_mood ?? "").ToLowerInvariant();
            _full = m.Contains("night") ? 1.2f : m.Contains("dusk") ? 1.4f : m.Contains("eerie") ? 0.4f : 0.5f;
            if (_now < 0) _light.intensity = _now = _full * share * boost * Looks.RoomLamp;
            _tint = m.Contains("eerie") ? new Color(0.62f, 0.78f, 0.9f) : m.Contains("night") || m.Contains("dusk") ? new Color(1f, 0.80f, 0.56f) : new Color(1f, 0.87f, 0.72f); _tinting = true;
        }
    }

    /// <summary>Looking right at a secret door's hidden spot (and only then) says what Use will do.</summary>
    public class SecretLook : MonoBehaviour
    {
        float _next;
        void Update()
        {
            using var tookHere = Hitches.Took("room lamps");
            if (Time.unscaledTime < _next || BuildMode.Active || Net.NetGame.Headless) return;
            _next = Time.unscaledTime + 0.15f;
            var me = Together.Media.Radio.LocalPlayer();
            if (me == null || !me.LookingAt(out var hit)) return;
            var spot = hit.collider.GetComponent<SecretSpot>();
            if (spot == null)
            {
                var door = hit.collider.GetComponentInParent<Door>();
                if (door != null && door.secret) spot = SecretSpot.On(door, hit.point);
            }
            string key = Controls.Describe(Controls.Get("use")[0]) + ":";
            if (spot != null) { Together.Games.GamesHub.Hint((spot.Hint ?? "").Replace("Use:", key), 0.4f); return; }
            var ladder = hit.collider.GetComponent<Ladder>();
            if (ladder != null && me.OnLadder != null && !(me.OnLadder == ladder && ladder.Shuts(me, hit.point))) Together.Games.GamesHub.Hint(FirstPersonController.LadderKeys, 0.4f);
            else if (ladder != null) Together.Games.GamesHub.Hint(key + (ladder.lid != null && ladder.lid.State == 0 ? " push the hatch open" : ladder.Shuts(me, hit.point) ? " pull the hatch shut" : ladder.Below(me) ? " climb the ladder (its top rungs: pull the hatch shut)" : " climb the ladder"), 0.4f);
        }
    }

    /// <summary>The hidden spot that works a secret door.</summary>
    public class SecretSpot : MonoBehaviour, IUsable
    {
        public Door door;
        public string hint;
        [Tooltip("What it says while the door stands open (empty: the same).")]
        public string hintOpen;
        [Tooltip("The door's back, for whoever is in the room behind: only its far side counts, towards 'away'.")]
        public bool behind;
        public Vector3 away;
        public string Hint => door != null && door.State != 0 && !string.IsNullOrEmpty(hintOpen) ? hintOpen : hint;
        /// <summary>Is this point (where someone is looking) on the spot?</summary>
        public bool Near(Vector3 point)
        {
            var c = GetComponent<Collider>();
            if (c == null || (c.ClosestPoint(point) - point).sqrMagnitude >= 0.05f * 0.05f) return false;
            return !behind || Vector3.Dot(point - transform.position, transform.TransformDirection(away)) > 0f;
        }
        /// <summary>The spot of this door that the point is on (a door may have its hidden one and its back).</summary>
        public static SecretSpot On(Door door, Vector3 point)
        {
            if (door == null) return null;
            foreach (var s in door.GetComponentsInChildren<SecretSpot>()) if (s.Near(point)) return s;
            return null;
        }
        public void Use(FirstPersonController by)
        {
            if (door == null) return;
            var net = Net.NetGame.Instance;
            int want = door.State != 0 ? 0 : door.kind == Door.Kind.Slide ? 1 : door.StateWanted(by.transform.position);
            if (net != null) net.RequestDoor(door, want); else door.Set(want);
        }
    }

    /// <summary>The ladder under a floor hatch: Use it to climb up through the open hatch, or to go down.</summary>
    public class Ladder : MonoBehaviour, IUsable
    {
        public Door lid;
        public Vector3 bottom, top;
        /// <summary>Its lowest and its highest point, how far up the first rung is and how far apart they are. (Not said: from its box.)</summary>
        public Vector3 foot, head; public float first = 0.26f, step = 0.27f;
        /// <summary>What a hand holds once it is past the last rung (not said: the ladder's own head).</summary>
        public Vector3? hold;
        /// <summary>Every ladder there is.</summary>
        public static readonly List<Ladder> All = new List<Ladder>();
        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        Together.Avatars.Rungs _rungs; bool _looked;
        /// <summary>Its rungs, for hands and feet (null: it has none one could make out).</summary>
        public Together.Avatars.Rungs Rungs { get { if (!_looked) { _looked = true; _rungs = Made(); } return _rungs; } }
        Together.Avatars.Rungs Made()
        {
            if ((head - foot).sqrMagnitude < 0.01f)
            {
                var box = GetComponent<BoxCollider>(); if (box == null) return null; float h = box.size.y / 2;
                foot = transform.TransformPoint(box.center - Vector3.up * h); head = transform.TransformPoint(box.center + Vector3.up * h); if (foot.y > head.y) (foot, head) = (head, foot);
            }
            var d = head - foot; float len = d.magnitude; if (len < 0.8f || d.y < 0.6f * len) return null; d /= len;
            var face = foot + d * ((bottom.y - foot.y) / d.y) - bottom; face.y = 0; if (face.sqrMagnitude < 1e-4f) return null; face.Normalize();
            var at = new Vector3[Mathf.Max(1, Mathf.CeilToInt((len - 0.05f - first) / step))]; for (int i = 0; i < at.Length; i++) at[i] = foot + d * (first + i * step);
            return new Together.Avatars.Rungs { at = at, floor = bottom, hold = hold ?? head, face = face, step = step * d.y, half = 0.18f, lean = Mathf.Clamp(Mathf.Atan2(Vector3.Dot(d, face), d.y) * Mathf.Rad2Deg, 0f, 20f) };
        }
        /// <summary>The point of the ladder at this height (above and below it, in the same line).</summary>
        public Vector3 Line(float y) { var d = head - foot; return foot + d * ((y - foot.y) / Mathf.Max(0.01f, d.y)); }
        /// <summary>Is somebody whose feet are here on it, clear of the floor?</summary>
        public bool Holds(Vector3 at)
        {
            if (at.y < bottom.y + 0.1f || at.y > top.y - 0.12f || Rungs == null) return false;
            var off = Line(at.y) - at; off.y = 0; return off.sqrMagnitude < 0.55f * 0.55f && Vector3.Dot(off, _rungs.face) > 0.1f;
        }
        public bool Below(FirstPersonController by) => by.transform.position.y < (bottom.y + top.y) / 2;
        /// <summary>Standing underneath and looking at the ladder's top rungs (above head height): Use shuts the hatch.</summary>
        public bool Shuts(FirstPersonController by, Vector3 point) => lid != null && lid.State != 0 && Below(by) && point.y > Mathf.Lerp(bottom.y, top.y, 0.62f);
        public void Use(FirstPersonController by)
        {
            bool below = Below(by);
            // from underneath, the top rungs pull the open hatch shut over your head
            if (lid != null && lid.State != 0 && by.LookingAt(out var at) && at.collider != null && at.collider.gameObject == gameObject && Shuts(by, at.point))
            {
                var n = Net.NetGame.Instance;
                if (n != null) n.RequestDoor(lid, 0); else lid.Set(0);
                return;
            }
            if (lid != null && lid.State == 0)
            {
                // from below the hatch pushes open; from above you need its ring
                if (!below) return;
                var net = Net.NetGame.Instance;
                if (net != null) net.RequestDoor(lid, 1); else lid.Set(1);
                return;
            }
            if (by.OnLadder == null) by.TakeLadder(this);
        }
    }
}
