using System.Collections.Generic;
using UnityEngine;

namespace Together.Town
{
    /// <summary>
    /// The name plates of the town's roads (TownPlan.signs): a white enamel plate with a dark rim on two short posts, the road's name cut
    /// out of real type on both faces. There are hundreds, each with its own words, so one is made when somebody comes within sight
    /// of it and let go again when they are well away.
    /// </summary>
    public class RoadSigns : MonoBehaviour
    {
        class Sign { public Vector3 at; public Quaternion q; public string name; public GameObject go; public Mesh mesh; }
        readonly List<Sign> _all = new List<Sign>(); Material _mat; float _next;
        public static RoadSigns One;
        public int Count => _all.Count;
        public int Made { get { int n = 0; foreach (var s in _all) if (s.go != null) n++; return n; } }

        public static void Begin(Town t, Material mat)
        {
            if (One != null || t.Plan.signs.Count == 0) return;
            var g = new GameObject("Road names"); g.transform.SetParent(t.transform, false); One = g.AddComponent<RoadSigns>(); One._mat = mat;
            foreach (var (p, rot, name) in t.Plan.signs)
            {
                float r = rot * Mathf.Deg2Rad; var d = new Vector3(-Mathf.Cos(r), 0, -Mathf.Sin(r));
                One._all.Add(new Sign { at = Build.PlanDoc.World(p.x, p.y, t.Land.At(p)), q = Quaternion.LookRotation(d), name = name.ToUpperInvariant() });
            }
        }

        static readonly Stuff Enamel = new Stuff(Stuff.Hex("F6F4EC"), Stuff.Smooth, 120), Ink = new Stuff(Stuff.Hex("1E1F22"), Stuff.Smooth, 60), Post = new Stuff(Stuff.Hex("2A2C2E"), Stuff.Metal, 80);

        /// <summary>One plate with its posts, about the middle of its foot; its faces look along +z and -z.</summary>
        public static Mesh Plate(string name)
        {
            Letters.Ready(); var H = Letters.Of("poppins"); var m = new Mason(); const float high = 0.105f, track = 0.06f;
            float wide = (H != null ? H.Wide(name, track) * high : name.Length * 0.08f) + 0.16f, hw = Mathf.Max(0.3f, wide / 2), y0 = 0.70f, y1 = 0.92f;
            for (int side = 0; side < 2; side++)
            {
                m.Onto(Vector3.zero, side == 0 ? Vector3.right : Vector3.left, Vector3.up);
                if (side == 0)
                {
                    m.Box(-hw - 0.012f, hw + 0.012f, y0 - 0.012f, y1 + 0.012f, -0.009f, 0.009f, Ink, 0.002f); m.Box(-hw, hw, y0, y1, -0.012f, 0.012f, Enamel, 0.002f);
                    foreach (float x in new[] { -hw + 0.09f, hw - 0.09f }) { m.Box(x - 0.025f, x + 0.025f, 0, y0 + 0.02f, -0.045f, -0.012f, Post, 0.004f); m.Box(x - 0.032f, x + 0.032f, -0.25f, 0.02f, -0.052f, -0.005f, Post); }
                }
                if (H != null) H.Set(m, name, 0, (y0 + y1) / 2 - high * 0.36f, high, 0.012f, 0.0135f, Ink, Ink, track);
            }
            return m.Make("road name");
        }

        void Update()
        {
            using var tookHere = Hitches.Took("towns");
            if (_mat == null || Time.unscaledTime < _next || !Town.Ready) return; _next = Time.unscaledTime + 0.4f; var eye = Together.Fly.Drone.Eye; int made = 0;
            foreach (var s in _all)
            {
                float d = (s.at - eye).sqrMagnitude;
                if (s.go == null && d < 70f * 70f && made < 2)
                {
                    made++; s.mesh = Plate(s.name); s.go = new GameObject(s.name); s.go.transform.SetParent(transform, false); s.go.transform.SetPositionAndRotation(s.at, s.q);
                    s.go.AddComponent<MeshFilter>().sharedMesh = s.mesh; s.go.AddComponent<MeshRenderer>().sharedMaterial = _mat;
                }
                else if (s.go != null && d > 95f * 95f) { Destroy(s.go); Destroy(s.mesh); s.go = null; s.mesh = null; }
            }
        }
    }
}
