using System;
using System.Collections.Generic;
using UnityEngine;

namespace Together.Park
{
    /// <summary>
    /// A piece of the skate park (asked for on 2026-12-23: "a skate park with individual buildable ramps that I can make
    /// something cool with, so bikes and skateboards and unicycles can do it"). Thirty-eight of them, each a thing from
    /// the catalog set down in build mode like any other: quarter pipes and their corners, a half pipe, a spine, bowls,
    /// banks, kickers, a fun box, a pyramid, rails, ledges, stairs, decks, a wall ride, a loop.
    ///
    /// What wheels roll on is not the model's own mesh but the piece's description (Art/catalogue_gen/park.py, written
    /// out as Resources/park.json): the same curves the model was made from, with the surface's true direction at every
    /// corner, so a wheel going up a transition feels a curve and not a row of flat boards. Each piece also says which
    /// of its lines can be ground along (rails, the steel pipe on a ramp's lip, hard edges) and, for the loop, the
    /// line wheels are kept along.
    /// </summary>
    public class ParkPiece : MonoBehaviour
    {
        // ------------------------------------------------------------------ what park.json says

        [Serializable] class RailDef { public string k; public float r; public float[] p; }
        [Serializable] class PieceDef { public string id, name, about; public float price; public float[] size, min, v, n, guide; public int[] ride, wall; public RailDef[] rails; }
        [Serializable] class ParkFile { public PieceDef[] pieces; }

        public class Rail
        {
            /// <summary>rail: a tube on legs. coping: the pipe on a ramp's lip. ledge: a hard edge.</summary>
            public string kind; public float radius; public Vector3[] pts;
        }

        public class Def
        {
            public string id, name, about; public float price; public Vector3 size, min;      // (min: the low corner of its footprint, from its own middle)
            public Vector3[] verts, normals; public int[] tris; public int ridden;      // (the first 'ridden' triangles are ridden)
            public Rail[] rails; public Vector3[] guide;
            Mesh _mesh;
            public Mesh Mesh
            {
                get
                {
                    if (_mesh != null) return _mesh;
                    _mesh = new Mesh { name = id, indexFormat = verts.Length > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
                    _mesh.vertices = verts; _mesh.triangles = tris; _mesh.normals = normals; _mesh.RecalculateBounds();
                    return _mesh;
                }
            }
        }

        static Dictionary<string, Def> _defs;
        public static IReadOnlyDictionary<string, Def> Defs
        {
            get
            {
                if (_defs != null) return _defs;
                _defs = new Dictionary<string, Def>();
                var text = Resources.Load<TextAsset>("park");
                if (text == null) { Debug.LogWarning("[Park] no park.json"); return _defs; }
                var file = JsonUtility.FromJson<ParkFile>(text.text);
                foreach (var p in file.pieces)
                {
                    var d = new Def { id = p.id, name = p.name, about = p.about, price = p.price, size = new Vector3(p.size[0], p.size[1], p.size[2]), min = new Vector3(p.min[0], p.min[1], p.min[2]) };
                    d.verts = Vecs(p.v); d.normals = Vecs(p.n);
                    d.ridden = p.ride.Length / 3;
                    d.tris = new int[p.ride.Length + p.wall.Length];
                    p.ride.CopyTo(d.tris, 0); p.wall.CopyTo(d.tris, p.ride.Length);
                    d.rails = new Rail[p.rails != null ? p.rails.Length : 0];
                    for (int i = 0; i < d.rails.Length; i++) d.rails[i] = new Rail { kind = p.rails[i].k, radius = p.rails[i].r, pts = Vecs(p.rails[i].p) };
                    d.guide = p.guide != null && p.guide.Length >= 6 ? Vecs(p.guide) : null;
                    _defs[d.id] = d;
                }
                Debug.Log($"[Park] {_defs.Count} pieces read");
                return _defs;
            }
        }

        static Vector3[] Vecs(float[] f)
        {
            var v = new Vector3[f.Length / 3];
            for (int i = 0; i < v.Length; i++) v[i] = new Vector3(f[i * 3], f[i * 3 + 1], f[i * 3 + 2]);
            return v;
        }

        public static Def DefOf(string catalogueId)
        {
            if (string.IsNullOrEmpty(catalogueId) || !catalogueId.StartsWith("park_")) return null;
            int cut = catalogueId.IndexOfAny(new[] { '@', '#', '~' });
            return Defs.TryGetValue(cut < 0 ? catalogueId : catalogueId.Substring(0, cut), out var d) ? d : null;
        }

        public static bool Is(string catalogueId) => DefOf(catalogueId) != null;

        // ------------------------------------------------------------------ a piece in the world

        public static readonly List<ParkPiece> All = new List<ParkPiece>();
        public Def def { get; private set; }
        MeshCollider _surface;
        Rail[] _world; Vector3[] _guideWorld; Vector3 _at; Quaternion _turn; Vector3 _scale; bool _placed;

        public static void Attach(GameObject go, string catalogueId)
        {
            var d = DefOf(catalogueId);
            if (d != null && go.GetComponent<ParkPiece>() == null) go.AddComponent<ParkPiece>().Set(d);
        }

        /// <summary>A piece that is not a thing from the catalog (the ready-made parks): nothing to look at of its own.</summary>
        public static ParkPiece Bare(string id, Transform parent, Vector3 at, Quaternion turn)
        {
            if (!Defs.TryGetValue(id, out var d)) return null;
            var go = new GameObject(id); go.transform.SetParent(parent, false); go.transform.SetPositionAndRotation(at, turn);
            var p = go.AddComponent<ParkPiece>(); p.Set(d);
            return p;
        }

        void Set(Def d)
        {
            def = d;
            // whatever the model came with to bump into (a box round a whole ramp) goes: its own surface is what is solid
            foreach (var c in GetComponentsInChildren<Collider>(true)) { c.enabled = false; Destroy(c); }
            var s = new GameObject("ParkSurface"); s.transform.SetParent(transform, false); s.layer = gameObject.layer;
            _surface = s.AddComponent<MeshCollider>(); _surface.sharedMesh = d.Mesh;
        }

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }

        void Place()
        {
            var t = transform;
            if (_placed && t.position == _at && t.rotation == _turn && t.lossyScale == _scale) return;
            _placed = true; _at = t.position; _turn = t.rotation; _scale = t.lossyScale;
            _world = new Rail[def.rails.Length];
            for (int i = 0; i < _world.Length; i++)
            {
                var r = def.rails[i]; var pts = new Vector3[r.pts.Length];
                for (int k = 0; k < pts.Length; k++) pts[k] = t.TransformPoint(r.pts[k]);
                _world[i] = new Rail { kind = r.kind, radius = r.radius, pts = pts };
            }
            _guideWorld = null;
            if (def.guide != null) { _guideWorld = new Vector3[def.guide.Length]; for (int k = 0; k < _guideWorld.Length; k++) _guideWorld[k] = t.TransformPoint(def.guide[k]); }
        }

        /// <summary>The lines to grind, where they are now.</summary>
        public Rail[] Rails { get { Place(); return _world; } }

        /// <summary>The loop's line, where it is now (null: this piece keeps nobody to a line).</summary>
        public Vector3[] Guide { get { Place(); return _guideWorld; } }

        // ------------------------------------------------------------------ asking

        /// <summary>Is what a ray met a surface wheels roll on? Then: which piece, and which way the surface really
        /// faces there (the curve's own direction, not the flat board's).</summary>
        public static bool Ridden(RaycastHit hit, out ParkPiece piece, out Vector3 normal)
        {
            piece = null; normal = hit.normal;
            var mc = hit.collider as MeshCollider;
            if (mc == null || hit.triangleIndex < 0) return false;
            piece = mc.GetComponentInParent<ParkPiece>();
            if (piece == null || piece._surface != mc) { piece = null; return false; }
            var d = piece.def;
            if (hit.triangleIndex >= d.ridden) return false;
            int i = hit.triangleIndex * 3; var b = hit.barycentricCoordinate;
            var n = d.normals[d.tris[i]] * b.x + d.normals[d.tris[i + 1]] * b.y + d.normals[d.tris[i + 2]] * b.z;
            normal = piece.transform.TransformDirection(n).normalized;
            if (Vector3.Dot(normal, hit.normal) < 0.5f) normal = hit.normal;
            return true;
        }

        /// <summary>Any part of a park piece at all (its sides and steps too).</summary>
        public static ParkPiece Of(Collider c) => c is MeshCollider ? c.GetComponentInParent<ParkPiece>() : null;

        public struct OnRail
        {
            public ParkPiece piece; public Rail rail; public int seg; public float t; public Vector3 point, along; public float far;
        }

        /// <summary>The nearest line to grind within reach of a point (by its nearest point), or false.</summary>
        public static bool NearestRail(Vector3 p, float reach, out OnRail best)
        {
            best = default; best.far = reach; bool any = false;
            for (int a = 0; a < All.Count; a++)
            {
                var piece = All[a];
                if (piece == null || piece.def == null || piece.def.rails.Length == 0 || piece._surface == null || !piece._surface.enabled) continue;      // (not one being carried about in build mode)
                float big = piece.def.size.magnitude * 0.5f + reach + 0.5f;
                if ((piece.transform.position + Vector3.up * piece.def.size.y * 0.5f - p).sqrMagnitude > big * big) continue;
                var rails = piece.Rails;
                for (int r = 0; r < rails.Length; r++)
                {
                    var pts = rails[r].pts;
                    for (int s = 0; s < pts.Length - 1; s++)
                    {
                        Vector3 ab = pts[s + 1] - pts[s]; float len2 = ab.sqrMagnitude; if (len2 < 1e-8f) continue;
                        float t = Mathf.Clamp01(Vector3.Dot(p - pts[s], ab) / len2);
                        var q = pts[s] + ab * t; float d = (q - p).magnitude;
                        if (d >= best.far) continue;
                        best = new OnRail { piece = piece, rail = rails[r], seg = s, t = t, point = q, along = ab.normalized, far = d }; any = true;
                    }
                }
            }
            return any;
        }

        /// <summary>Along the loop's line: the way it runs nearest to this point.</summary>
        public bool GuideAt(Vector3 p, out Vector3 along)
        {
            along = Vector3.forward; var g = Guide; if (g == null) return false;
            float best = float.MaxValue;
            for (int s = 0; s < g.Length - 1; s++)
            {
                Vector3 ab = g[s + 1] - g[s]; float len2 = ab.sqrMagnitude; if (len2 < 1e-8f) continue;
                float t = Mathf.Clamp01(Vector3.Dot(p - g[s], ab) / len2);
                float d = (g[s] + ab * t - p).sqrMagnitude;
                if (d < best) { best = d; along = ab.normalized; }
            }
            return true;
        }
    }
}
