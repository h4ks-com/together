using System.Collections.Generic;
using Together.Fly;
using Together.Media;
using Together.Town;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// Where a road of the town meets the railway on the level: a crossing for people on foot (railway.json "crossings", drawn by Art/world/rail_roads.py). A deck of
    /// boards between the rails, a white fence either side, a sign, and on each side an arm that comes down in good time before a train and goes up when the last of it
    /// has gone by. Its lamp is red and steady while the arm is down, white-green and steady while it is up: nothing on it blinks. Everybody who walks by
    /// themselves (companions, neighbors) waits behind the arm; whoever is on the rails when it comes down walks on out.
    /// </summary>
    public sealed class RailCross : MonoBehaviour
    {
        const float Arm = 6.3f, Fence = 6.65f, Lie = -0.66f, Open = 82f, Warn = 11f;
        sealed class Cross
        {
            public string name; public float s; public Vector3 at; public Quaternion rot; public GameObject go; public bool shut; public float angle = Open; public Moving.Spring seen; public float[] on;
            public readonly List<Hinge> arms = new List<Hinge>(); public readonly List<(Renderer r, int i, bool red)> lamps = new List<(Renderer, int, bool)>();
        }
        sealed class Hinge { public Transform t; public Quaternion rest; public GameObject solid; public readonly List<(Transform t, Quaternion rest, bool turns)> skirt = new List<(Transform, Quaternion, bool)>(); }
        static readonly List<Cross> _all = new List<Cross>(); static RailCross _one; float _next, _look; Material _red, _redOff, _go, _goOff;
        public static int Count => _all.Count;
        /// <summary>For a test: where the crossings are, whether each is shut, and how its arm stands (0 down).</summary>
        public static IEnumerable<(string name, Vector3 at, Quaternion rot, bool shut, float angle, GameObject go)> Now() { foreach (var c in _all) yield return (c.name, c.at, c.rot, c.shut, c.angle, c.go); }

        public static void Begin(Transform under)
        {
            if (_one != null || !Rail.Go || Rail.Crossings.Length == 0) return; _all.Clear(); var g = new GameObject("Crossings"); g.transform.SetParent(under, false); _one = g.AddComponent<RailCross>(); var lp = Rail.Loops[0];
            foreach (var (name, s) in Rail.Crossings) { var d = lp.Dir(s); _all.Add(new Cross { name = name, s = s, at = lp.At(s), rot = Quaternion.LookRotation(new Vector3(d.x, 0, d.z).normalized) }); }
            Debug.Log($"[Rail] {_all.Count} crossings on the level: {string.Join(", ", _all.ConvertAll(c => c.name))}");
        }
        void OnDestroy() { if (_one == this) { _one = null; _all.Clear(); } }

        const float DeckHalf = 2.0f;
        /// <summary>Is that on the boards of a crossing, or just before them?</summary>
        public static bool Deck(Vector3 p) { foreach (var c in _all) { float dx = p.x - c.at.x, dz = p.z - c.at.z; if (dx * dx + dz * dz > 100f || Mathf.Abs(p.y - c.at.y) > 2f) continue; var l = Quaternion.Inverse(c.rot) * new Vector3(dx, 0, dz); if (Mathf.Abs(l.z) < DeckHalf && Mathf.Abs(l.x) < 7.4f) return true; } return false; }
        /// <summary>To the other side of the rails by the nearest crossing (none within reach: null): the spot before its arm on this side, or, from there, the one beyond the other arm.</summary>
        public static Vector3? Over(Vector3 from, float side, float reach)
        {
            Cross best = null; float bd = reach * reach; foreach (var c in _all) { float dx = from.x - c.at.x, dz = from.z - c.at.z, d = dx * dx + dz * dz; if (d < bd) { bd = d; best = c; } } if (best == null) return null;
            var l = Quaternion.Inverse(best.rot) * (from - best.at); float s = l.x >= 0 ? 1 : -1; Vector3 W(float x) { var p = best.at + best.rot * new Vector3(x, 0, 0); p.y = Rail.GroundAt(p.x, p.z); return p; }
            return Mathf.Abs(l.z) < 1.2f && Mathf.Abs(l.x) < 9.5f ? W(-8.6f * s) : W(8.6f * s);
        }

        /// <summary>Somebody walking there that way by themselves: do they have to stand and wait for a train? (Behind the arm only; once between the arms, on they go.)</summary>
        public static bool Waits(Vector3 p, Vector3 way)
        {
            foreach (var c in _all)
            {
                if (!c.shut) continue; float dx = p.x - c.at.x, dz = p.z - c.at.z; if (dx * dx + dz * dz > 144f || Mathf.Abs(p.y - c.at.y) > 4f) continue; var l = Quaternion.Inverse(c.rot) * new Vector3(dx, 0, dz); var w = Quaternion.Inverse(c.rot) * way; float x = Mathf.Abs(l.x);
                if (x > Arm - 0.2f && x < Arm + 1.6f && Mathf.Abs(l.z) < 4.5f && w.x * l.x < -0.01f) return true;
            }
            return false;
        }

        void Update()
        {
            using var tookHere = Hitches.Took("the railway");
            if (!Town.Town.Ready) return; var rt = RailTrack.One; if (rt == null) return;
            if (Time.unscaledTime >= _look)
            {
                _look = Time.unscaledTime + 0.7f; var eye = Drone.Eye;
                Cross next = null; float near = 700f; foreach (var c in _all) { float d = (c.at - eye).magnitude; if (c.go == null && d < near && rt.trains.Count > 0) { near = d; next = c; } if (c.go != null && d > 950f) { Destroy(c.go); c.go = null; c.arms.Clear(); c.lamps.Clear(); } } if (next != null) Build(next);      // (the nearest first)
            }
            if (Time.unscaledTime >= _next)
            {
                _next = Time.unscaledTime + 0.2f;
                foreach (var c in _all)
                {
                    if (c.on == null || c.on.Length != rt.trains.Count) { c.on = new float[rt.trains.Count]; for (int i = 0; i < c.on.Length; i++) c.on[i] = rt.trains[i].route.Near(c.at); }
                    bool shut = false; for (int i = 0; i < c.on.Length && !shut; i++) shut = rt.trains[i] != null && rt.trains[i].Passes(c.on[i], Warn); if (shut != c.shut) { c.shut = shut; Lamps(c); }
                }
            }
            foreach (var c in _all)
            {
                float to = c.shut ? 0 : Open; if (c.go == null) { c.angle = to; continue; } if (c.angle != to || Mathf.Abs(c.seen.x - to) > 0.01f || Mathf.Abs(c.seen.v) > 0.05f) { bool was = c.angle != to; c.angle = Mathf.MoveTowards(c.angle, to, Open / 3.5f * Time.deltaTime); if (was && c.angle == to) c.seen.Push(to == 0 ? 6f : -5f); Turn(c, Time.deltaTime); }
                // (whoever is still between the arms can walk out under them)
                var me = Radio.LocalPlayer(); bool inside = false; if (me != null) { var l = Quaternion.Inverse(c.rot) * (me.transform.position - c.at); inside = Mathf.Abs(l.x) < Arm - 0.1f && Mathf.Abs(l.z) < 8f; }
                foreach (var h in c.arms) if (h.solid != null && h.solid.activeSelf == inside) h.solid.SetActive(!inside);
            }
        }

        // an arm as it stands: the bars of its skirt hang straight down whatever its angle, and so fold up against it as it rises
        static void Turn(Cross c, float dt)
        {
            // (a long arm: it gives once as it comes to rest, less than a degree, and is still)
            float a = Mathf.SmoothStep(0, 1, c.angle / Open) * Open; if (dt > 0) a = c.seen.To(a, 0.9f, 0.5f, dt); else c.seen.Set(a); if (a < 0) { a = 0; c.seen.Set(0); }
            foreach (var h in c.arms) { var was = h.rest; h.t.localRotation = was * Quaternion.Euler(0, 0, a); var still = h.t.parent.rotation * was; foreach (var (t, rest, turns) in h.skirt) t.rotation = (turns ? h.t.rotation : still) * rest; }
        }

        void Lamps(Cross c)
        {
            if (_red == null) return; foreach (var (r, i, red) in c.lamps) { if (r == null) continue; var ms = r.sharedMaterials; ms[i] = red ? (c.shut ? _red : _redOff) : (c.shut ? _goOff : _go); r.sharedMaterials = ms; }
        }
        static Material Lit(string name, float dim, float glow) { var from = Round.Paint(name, Round.FileOf("xing_lamp")); var m = new Material(from) { name = name + (glow > 0 ? " on" : " off") }; var c = from.GetColor("_BaseColor"); m.SetColor("_BaseColor", c * dim); if (glow > 0) { var e = c.linear * glow; m.SetColor("_EmissionColor", new Color(e.r, e.g, e.b, 1)); m.EnableKeyword("_EMISSION"); } return m; }

        void Build(Cross c)
        {
            var g = c.go = new GameObject("Crossing " + c.name); g.transform.SetParent(transform, false); g.transform.SetPositionAndRotation(c.at, c.rot); var t = g.transform; RailStations.Piece("xing_deck", t, Vector3.zero, 0);
            if (Town.Town.Blind && !RailStations.Always) return;      // (a companion's own game draws nothing: she needs the boards under her feet, and to know when the arms are down)
            float Floor(float x, float z) { var w = t.TransformPoint(new Vector3(x, 0, z)); return Rail.GroundAt(w.x, w.z) - c.at.y; }
            if (_red == null) { _red = Lit("xing_lamp_red", 1f, 1.1f); _redOff = Lit("xing_lamp_red", 0.32f, 0); _go = Lit("xing_lamp_go", 1f, 0.7f); _goOff = Lit("xing_lamp_go", 0.35f, 0); }
            foreach (int s in new[] { 1, -1 })
            {
                float yaw = -90 * s, foot = Mathf.Min(Floor(Arm * s, -1.75f * s), Lie + 0.3f);
                var post = RailStations.Piece("xing_post", t, new Vector3(Arm * s, foot, -1.75f * s), yaw); var arm = RailStations.Piece("xing_arm", t, new Vector3(Arm * s, foot + 1f, -1.75f * s), yaw);
                if (arm != null)
                {
                    var h = new Hinge { t = arm.transform, rest = arm.transform.localRotation, solid = arm.transform.Find("solid")?.gameObject }; var back = Quaternion.Inverse(arm.transform.rotation);
                    var bars = new List<(Transform, Quaternion, bool)>(); foreach (var q in arm.GetComponentsInChildren<Transform>(true)) { string n = Round.Plain(q.name); if (n.StartsWith("skirt_bar_")) h.skirt.Insert(0, (q, back * q.rotation, false)); else if (n.StartsWith("skirt_rail_")) bars.Add((q, back * q.rotation, true)); }
                    h.skirt.AddRange(bars); c.arms.Add(h);      // (the rails after the bars they hang on)
                }
                var lamp = RailStations.Piece("xing_lamp", t, new Vector3(7.5f * s, Floor(7.5f * s, 2.0f * s), 2.0f * s), yaw); if (lamp != null)
                {
                    foreach (var r in lamp.GetComponentsInChildren<Renderer>(true)) { var ms = r.sharedMaterials; for (int i = 0; i < ms.Length; i++) if (ms[i] != null && ms[i].name.StartsWith("xing_lamp_")) c.lamps.Add((r, i, ms[i].name.Contains("red"))); }
                    var m = RailStations.Mark(lamp, "xing_lamp", "text"); if (m != null) DeepSigns.Set(DeepSigns.Words(m, m.forward, 0.075f, new Color(1f, 0.95f, 0.86f)), "Wait here\nwhile red", 0.4f);
                }
                var sign = RailStations.Piece("xing_sign", t, new Vector3(8.6f * s, Floor(8.6f * s, -2.0f * s), -2.0f * s), yaw); if (sign != null) { var m = RailStations.Mark(sign, "xing_sign", "text"); if (m != null) DeepSigns.Set(DeepSigns.Words(m, m.forward, 0.07f, new Color(1f, 0.95f, 0.86f)), "Look both ways\n" + c.name, 0.6f); }
                // the fence: from the post and the lamp's side outward along the line
                foreach (int e in new[] { 1, -1 })
                {
                    const int long_ = 7; for (int k = 0; k < long_; k++) { float z = e * (3.05f + k * 2f); RailStations.Piece("xing_fence", t, new Vector3(Fence * s, Floor(Fence * s, z), z), yaw); }
                    foreach (float z in new[] { 2.05f, 2.05f + long_ * 2f }) RailStations.Piece("xing_fence_end", t, new Vector3(Fence * s, Floor(Fence * s, e * z), e * z), 0);
                }
            }
            Turn(c, 0); Lamps(c);
        }
    }
}
