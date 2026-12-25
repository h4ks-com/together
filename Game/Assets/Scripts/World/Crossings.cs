using System.Collections.Generic;
using UnityEngine;
using Together.Town;

namespace Together.World
{
    /// <summary>
    /// The bridges of the big land's roads. Each is put together from its two ends and as many bays as its brook, river or
    /// gorge is wide, stretched the little it takes to fit exactly from bank to bank: stone in the farm country, timber in
    /// the snow, the woods and the fen, ropes and planks over the gorges of the canyons and the jungle, old flat stones over
    /// the smallest brooks.
    /// </summary>
    public class Crossings : MonoBehaviour
    {
        public static Crossings One { get; private set; }
        public sealed class Crossing { public string kind; public Vector3 a, b; public float wide, stretch; public int bays; public GameObject go; }
        public readonly List<Crossing> All = new List<Crossing>();
        // (as the models were made: Art/catalogue_gen/wildbridges.py)
        struct Make { public string end, bay; public float endLong, bayLong, wide, rail; }
        static readonly Dictionary<string, Make> Kinds = new Dictionary<string, Make>
        {
            ["stone"] = new Make { end = "wild_bridge_stone_end", bay = "wild_bridge_stone_span", endLong = 3.65f, bayLong = 6f, wide = 5f, rail = 0.42f }, ["timber"] = new Make { end = "wild_bridge_timber_end", bay = "wild_bridge_timber_span", endLong = 2.9f, bayLong = 4f, wide = 4.4f, rail = 0.14f },
            ["rope"] = new Make { end = "wild_bridge_rope_end", bay = "wild_bridge_rope_span", endLong = 2.9f, bayLong = 4f, wide = 2.4f, rail = 0.10f }, ["slab"] = new Make { bay = "wild_bridge_slab", bayLong = 6f, wide = 4.2f },
        };

        public static void Begin(Transform under, Material paint)
        {
            if (One != null || !BigLand.There) return; BigLand.Warm(); var g = new GameObject("Bridges of the roads"); g.transform.SetParent(under, false); One = g.AddComponent<Crossings>(); foreach (var b in BigLand.Bridges) One.Build(b, paint);
        }

        /// <summary>How many bays fit, and by how much everything is stretched for it.</summary>
        static float Fit(Make m, float len, out int bays)
        {
            bays = 0; float best = 99f, got = 1; bool ends = m.end != null; for (int n = ends ? 0 : 1; n < 40; n++) { float r = len / ((ends ? 2 * m.endLong : 0) + n * m.bayLong), off = Mathf.Abs(Mathf.Log(r)); if (off < best) { best = off; got = r; bays = n; } } return got;
        }

        void Build(BigLand.Bridge b, Material paint)
        {
            var kind = BigLand.KindOf(b.x, b.z); float len = b.len + 0.3f;      // (a hand's breadth into each bank)
            string[] like = kind == BigLand.Kind.jungle || kind == BigLand.Kind.canyon ? (len > 12f ? new[] { "rope", "timber" } : new[] { "timber", "stone" }) : kind == BigLand.Kind.farm || kind == BigLand.Kind.city || kind == BigLand.Kind.fire ? new[] { "stone", "timber", "slab" } : kind == BigLand.Kind.moor ? new[] { "slab", "stone", "timber" } : new[] { "timber", "stone", "slab" };
            string use = null; float r = 1, least = 99f; int bays = 0; foreach (var k in like) { float f = Fit(Kinds[k], len, out int n); if (f >= 0.9f && f <= 1.15f && (k != "slab" || n == 1)) { use = k; r = f; bays = n; break; } }
            if (use == null) foreach (var k in like) { float f = Fit(Kinds[k], len, out int n), off = Mathf.Abs(Mathf.Log(f)); if (off < least && (k != "slab" || n == 1)) { least = off; use = k; r = f; bays = n; } }
            r = Mathf.Max(r, 0.9f); var m = Kinds[use]; float full = r * ((m.end != null ? 2 * m.endLong : 0) + bays * m.bayLong);
            var u = new Vector3(Mathf.Cos(b.dir), 0, Mathf.Sin(b.dir)); var mid = new Vector3(b.x, b.y, b.z); float ya = b.ya, yb = b.yb; mid.y = (ya + yb) / 2; var way = (u * b.len + Vector3.up * (yb - ya)).normalized;
            float broad = Mathf.Clamp(b.w / m.wide, 0.95f, 1.2f); var c = new Crossing { kind = use, a = mid - way * full / 2, b = mid + way * full / 2, wide = m.wide * broad, stretch = r, bays = bays }; All.Add(c);
            var go = c.go = new GameObject($"Bridge ({use}, {b.len:0.0} m, over {b.over})"); go.transform.SetParent(transform, false); go.transform.SetPositionAndRotation(mid, Quaternion.LookRotation(Vector3.Cross(way, Vector3.up).normalized, Vector3.Cross(Vector3.Cross(way, Vector3.up), way).normalized)); if (Vector3.Dot(go.transform.right, way) < 0) go.transform.rotation = Quaternion.AngleAxis(180, go.transform.up) * go.transform.rotation;
            // ---- its pieces, from one bank to the other (the models' bank side is their own right: turned about for the first)
            if (!Town.Town.Blind)
            {
                Mesh Join(string more)
                {
                    var l = new List<CombineInstance>(); float at = -full / 2; void Put(string id, float longAs, bool about) { var one = TownKit.Thing(StreetHas(id + more) ? id + more : id); if (one != null) l.Add(new CombineInstance { mesh = one, transform = Matrix4x4.TRS(new Vector3(at + longAs * r / 2, 0, 0), about ? Quaternion.Euler(0, 180, 0) : Quaternion.identity, new Vector3(r, 1, broad)) }); at += longAs * r; }
                    if (m.end != null) Put(m.end, m.endLong, true); for (int k = 0; k < bays; k++) Put(m.bay, m.bayLong, false); if (m.end != null) Put(m.end, m.endLong, false);
                    if (l.Count == 0) return null; var mesh = new Mesh { name = go.name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; mesh.CombineMeshes(l.ToArray(), true, true); mesh.RecalculateBounds(); foreach (var q in l) Destroy(q.mesh); return mesh;
                }
                MeshRenderer Show(string name, Mesh mesh) { var g = new GameObject(name); g.transform.SetParent(go.transform, false); g.AddComponent<MeshFilter>().sharedMesh = mesh; var q = g.AddComponent<MeshRenderer>(); q.sharedMaterial = paint; return q; }
                var near = Join(""); if (near != null)
                {
                    var n = Show("close by", near); var lod = go.AddComponent<LODGroup>(); Renderer[] far = { n }; if (StreetHas(m.bay + "_mid")) { var f = Join("_mid"); if (f != null) far = new Renderer[] { Show("far off", f) }; }
                    lod.SetLODs(far[0] == n ? new[] { new LOD(0.002f, far) } : new[] { new LOD(0.16f, new Renderer[] { n }), new LOD(0.002f, far) }); lod.RecalculateBounds();
                }
            }
            // ---- what is walked on, and what stops you going over the side
            var deck = go.AddComponent<BoxCollider>(); deck.center = new Vector3(0, -0.25f, 0); deck.size = new Vector3(full, 0.5f, c.wide + 2 * m.rail);
            if (m.rail > 0) foreach (int s in new[] { -1, 1 }) { var side = go.AddComponent<BoxCollider>(); side.center = new Vector3(0, 0.5f, s * (c.wide + m.rail) / 2); side.size = new Vector3(full, 1f, m.rail); }
        }
        static bool StreetHas(string id) => Resources.Load<GameObject>("Catalogue/" + id) != null;
    }
}
