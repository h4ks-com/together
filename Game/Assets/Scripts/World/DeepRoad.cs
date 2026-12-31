using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Together.Build;
using Together.Fly;
using Together.Net;
using Together.Town;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// The Deep Road as it stands in the world: its eleven halls with their stairs, lifts, hoods, boards and clocks (each
    /// there only near somebody), the trains, and what being down there does to what one sees. Its numbers are Deep's,
    /// its tunnels DeepTubes', its trains Round's.
    /// </summary>
    [DefaultExecutionOrder(-150)]
    public sealed class DeepRoad : MonoBehaviour
    {
        public static DeepRoad One { get; private set; }
        /// <summary>Its rounds: one for each service.</summary>
        public readonly List<TownRoute> routes = new List<TownRoute>(); public readonly List<Round> trains = new List<Round>();

        public sealed class House
        {
            public Deep.Station s; public Transform root; public GameObject hood, under; public LiftCar lift; public readonly LiftDoors[] doors = { new LiftDoors(), new LiftDoors() };
            public readonly List<Light> lamps = new List<Light>(); public readonly List<Board> boards = new List<Board>(); public readonly List<(Transform h, Transform m)> hands = new List<(Transform, Transform)>();
            public float needed = -99; public Task baking; public bool solid, shown, seen = true, hoodDue; public Renderer[] liftSeen;
        }
        public sealed class Board { public TextMesh[] front = new TextMesh[3], back = new TextMesh[3]; public Vector3 at; public string said; }
        public readonly List<House> houses = new List<House>(); float _next, _tell;

        public static void Begin(Transform under)
        {
            if (One != null || !Deep.There) return; var g = new GameObject("The Deep Road"); g.transform.SetParent(under, false); One = g.AddComponent<DeepRoad>(); One.Build(); g.AddComponent<DeepEcho>(); g.AddComponent<DeepTubes>(); g.AddComponent<Down>();
        }
        void OnDestroy() { if (One == this) One = null; }

        void Build()
        {
            DeepDoor.Begin(); foreach (var s in Deep.Stations)
            {
                var h = new House { s = s, root = new GameObject("Deep station " + s.name).transform }; h.root.SetParent(transform, false); h.root.SetPositionAndRotation(s.at, s.rot); houses.Add(h); Lift(h);
            }
            foreach (var v in Deep.Services) { var r = TownRoute.Under(v); routes.Add(r); for (int i = 0; i < v.trains; i++) trains.Add(Round.Make(r, i, v.trains, transform)); }
            Debug.Log($"[Deep] {houses.Count} stations, {trains.Count} trains; " + string.Join("; ", routes.Select(r => $"{r.id} {r.length / 1000:0.0} km, {r.Period / 60:0.0} min round, waits {r.wait:0.0} s")));
        }

        // ------------------------------------------------------------------ a station

        /// <summary>A model's x, y, z (as it was made: along the platform, to the left, up) in the station's own space.</summary>
        static Vector3 M(float x, float y, float z) => new Vector3(-x, z, -y);

        /// <summary>The lift: there from the start, as the host's game says where it is; its doors come with the rooms they are in.</summary>
        void Lift(House h)
        {
            float top = h.s.Depth + 0.03f; var plan = new PlanDoc.Lift { id = "lift", from = "p", to = "s", x = 35.6f, y = 1.6f, kind = "steel", music = "off" }; plan.doors["p"] = 'W'; plan.doors["s"] = 'W';
            var served = new List<PlanDoc.Storey> { new PlanDoc.Storey { id = "p", name = "platform", z = Deep.Platform, h = 3f }, new PlanDoc.Storey { id = "s", name = "street", z = top, h = 3f } };
            var spec = new LiftSpec { kind = "deep", wall = 0.1f, inner = 1.9f, carWall = 0.05f, height = 2.3f, doorW = 1.3f, doorH = 2.2f, speed = h.s.Depth > 30 ? 3.2f : 1.6f, ease = 2.2f, doorTime = 1.3f, dwell = 5f, centre = true };
            h.lift = HouseBuilder.DeepLift(h.root, plan, spec, served, StreetBuilder.Prefab("deep_lift_car"), h.doors); if (h.lift != null) h.liftSeen = h.lift.GetComponentsInChildren<Renderer>(true);
        }

        GameObject Put(House h, string id, Transform under, Vector3 at)
        {
            var p = StreetBuilder.Prefab(id); if (p == null) return null; var g = Instantiate(p, under); g.name = id; g.transform.localPosition = at; g.transform.localRotation = Quaternion.identity; foreach (var c in g.GetComponentsInChildren<Collider>()) { c.enabled = false; Destroy(c); }
            foreach (var f in g.GetComponentsInChildren<MeshFilter>()) if (f.sharedMesh != null) Flush.Layers(f.sharedMesh, f.transform.lossyScale);
            foreach (var r in g.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = id.StartsWith("deep_hood") ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            foreach (var t in g.GetComponentsInChildren<Transform>(true)) Mark(h, id, t); return g;
        }
        static bool Is(Transform t, string mark) { int k = t.name.IndexOf("__at_", StringComparison.Ordinal); return k >= 0 && t.name.Substring(k + 5).StartsWith(mark, StringComparison.Ordinal); }

        void Mark(House h, string id, Transform t)
        {
            var l = h.root.InverseTransformPoint(t.position); float x = -l.x, y = -l.z;      // (along, to the left)
            if (t.name.Contains("gate_a") || t.name.Contains("gate_b")) { if (t.GetComponentInChildren<Renderer>() != null) HouseBuilder.DeepGate(h.doors[id == "deep_stairs_low" ? 0 : 1], t); }
            else if (Is(t, "lamp"))
            {
                bool hall = id.StartsWith("deep_hall"), hood = id.StartsWith("deep_hood"); var g = new GameObject("lamp light").AddComponent<Light>(); g.transform.SetParent(t, false); g.transform.position = t.position + Vector3.down * 0.12f; g.type = LightType.Point; float high = Mathf.Clamp(l.y - Deep.Platform, 2.4f, 6f); /* (as bright on the platform however high it hangs, and the walls beyond the tracks still in its light) */ g.range = hall ? 20f : hood ? 6f : 7f; g.intensity = hall ? 0.42f * high * high : 1.7f; if (id == DeepDoor.Way && l.y < -3f && l.y > DeepDoor.Floor + 3f && x < -47f) { g.transform.position += Vector3.down * DeepDoor.LampLow; g.range = 15f; g.intensity = DeepDoor.LampLight; } g.color = Glow(h.s.id); g.shadows = LightShadows.None; g.enabled = false; h.lamps.Add(g);
            }
            else if (Is(t, "name"))
            {
                bool hood = id.StartsWith("deep_hood"); var faces = hood ? new Vector3(1, 0, 0) : new Vector3(0, 0, y > 0 ? 1 : -1); var w = DeepSigns.Words(t, h.root.TransformDirection(faces), hood ? 0.26f : 0.42f, new Color(1f, 0.93f, 0.76f)); DeepSigns.Set(w, h.s.name, hood ? 2.6f : 4.2f);
            }
            else if (Is(t, "board"))
            {
                // (it hangs across the platform: read coming down it either way)
                var b = Put(h, "deep_board", h.under.transform, l); if (b == null) return; b.transform.localRotation = Quaternion.Euler(0, 90, 0); var board = new Board { at = t.position };
                foreach (var q in b.GetComponentsInChildren<Transform>(true)) for (int i = 1; i <= 6; i++) if (Is(q, "text" + i)) (i <= 3 ? board.front : board.back)[(i - 1) % 3] = DeepSigns.Words(q, h.root.TransformDirection(new Vector3(i <= 3 ? 1 : -1, 0, 0)), 0.085f, new Color(1f, 0.80f, 0.42f));
                h.boards.Add(board);
            }
            else if (Is(t, "clock"))
            {
                Vector3 faces; float r = 0.1f; if (id.StartsWith("deep_hood")) { faces = new Vector3(Is(t, "clock2") ? -1 : 1, 0, 0); r = 0.43f; } else if (id == "deep_board") faces = Vector3.zero; else faces = new Vector3(1, 0, 0);
                if (id == "deep_stairs_low") r = 0.41f; int k = t.name.IndexOf("__at_clock", StringComparison.Ordinal); string mark = k < 0 ? "" : new string(t.name.Substring(k + 5).TakeWhile(char.IsLetterOrDigit).ToArray());
                // (a hall's own clocks hang on its walls, its posts and its end, each as big as its model says; a mark looks along its own z, once it is in here)
                if (id.StartsWith("deep_hall") && h.s.clocks.TryGetValue(mark, out float big)) { r = big; var d = t.TransformDirection(Vector3.forward); d.y = 0; faces = h.root.InverseTransformDirection(d.sqrMagnitude > 0.2f ? d.normalized : h.root.right); }
                if (id == "deep_board") { var b = t; while (b.parent != null && b.name != "deep_board") b = b.parent; var at = b.InverseTransformPoint(t.position); faces = h.root.InverseTransformDirection(b.TransformDirection(new Vector3(0, 0, Mathf.Sign(at.z)))); }
                h.hands.Add(DeepSigns.Hands(t, h.root.TransformDirection(faces), r));
            }
            else if (Is(t, "call")) HouseBuilder.DeepCall(h.lift, t, h.root.TransformDirection(new Vector3(1, 0, 0)), id == "deep_stairs_low" ? 0 : 1);
        }
        /// <summary>The color of a station's lamps.</summary>
        public static Color Glow(string id) => id switch { "kello" => new Color(0.80f, 0.90f, 1f), "dornhal" => new Color(1f, 0.70f, 0.42f), "tolo" => new Color(0.92f, 1f, 0.70f), "alderhall" => new Color(1f, 0.84f, 0.52f), "stillmere" => new Color(0.80f, 1f, 0.90f), "canalside" => new Color(0.82f, 0.95f, 1f), "tockhollow" => new Color(1f, 0.82f, 0.62f), _ => new Color(1f, 0.87f, 0.66f) };

        /// <summary>Everything of a station that is under the ground, and its hood: made when somebody comes near.</summary>
        void Raise(House h)
        {
            if (h.under != null) return; h.under = new GameObject("under the ground"); h.under.transform.SetParent(h.root, false); var u = h.under.transform; float top = h.s.Depth; string hall = "deep_hall_" + h.s.id;
            void Due(string id, float up) => _due.Add(new Piece { h = h, id = id, under = u, at = new Vector3(0, up, 0) }); Due(hall, 0); Due("deep_stairs_low", 0); for (int k = 0; k < h.s.turns; k++) Due("deep_stairs_turn", Deep.Low + Deep.Turn * k); Due("deep_stairs_cap", top); if (h.s == DeepDoor.At) Due(DeepDoor.Way, 0);
            HoodOf(h); h.shown = true; h.seen = true;
        }
        void HoodOf(House h) { if (h.hoodDue) return; h.hoodDue = true; _due.Add(new Piece { h = h, id = "deep_hood_" + h.s.id, under = h.root, at = new Vector3(0, h.s.Depth, 0), hood = true }); }

        // Its pieces are read from the disk in the background and put up one to a picture, long before a train is there: a
        // hall is a hundred thousand corners, and read in one go it holds up the picture for whoever rides toward it.
        sealed class Piece { public House h; public string id; public Transform under; public Vector3 at; public bool hood; }
        readonly List<Piece> _due = new List<Piece>();
        /// <summary>The longest that putting up one piece has taken so far, and which (for the tests).</summary>
        public static float Longest; public static string LongestWas = "";
        public static void Took(string what, System.Diagnostics.Stopwatch w) { float ms = (float)w.Elapsed.TotalMilliseconds; if (ms > Longest) { Longest = ms; LongestWas = what; } }
        static readonly string[] Cars = { "deep_car_head", "deep_car_mid", "deep_car_head_mid", "deep_car_mid_mid" };
        static bool Here(string id) => StreetBuilder.Here(id) && Flush.Ready(StreetBuilder.Prefab(id));
        /// <summary>All of this station now, whatever it takes (somebody stands there already).</summary>
        void All(House h) { for (int i = 0; i < _due.Count; i++) if (_due[i].h == h) { var p = _due[i]; _due.RemoveAt(i--); PutUp(p); } }
        bool Whole(House h) { foreach (var p in _due) if (p.h == h) return false; return true; }
        void NextPiece()
        {
            for (int i = 0; i < _due.Count; i++) { var p = _due[i]; if (!Here(p.id) || p.id.StartsWith("deep_hall") && !Here("deep_board")) continue; _due.RemoveAt(i); var w = System.Diagnostics.Stopwatch.StartNew(); PutUp(p); Took(p.id, w); return; }
        }
        void PutUp(Piece p)
        {
            if (p.under == null) return; string id = StreetBuilder.Prefab(p.id) != null ? p.id : p.hood ? "deep_hood_halfway" : p.id.StartsWith("deep_hall") ? "deep_hall_halfway" : p.id; var g = Put(p.h, id, p.under, p.at); if (g == null) return;
            if (p.hood) { p.h.hood = g; var lod = g.AddComponent<LODGroup>(); lod.SetLODs(new[] { new LOD(0.004f, g.GetComponentsInChildren<Renderer>()) }); lod.RecalculateBounds(); } else if (!p.h.shown) foreach (var r in g.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
        }

        /// <summary>Solid: worked out on another thread first (a hall is 60,000 triangles), then stood on.</summary>
        void Firm(House h, bool now)
        {
            if (h.solid) return; if (now) All(h); else if (!Whole(h)) return; var f = h.under.GetComponentsInChildren<MeshFilter>(true).Concat(h.hood != null ? h.hood.GetComponentsInChildren<MeshFilter>(true) : new MeshFilter[0]).Where(q => q.sharedMesh != null && q.GetComponent<TextMesh>() == null && !q.name.Contains("gate_") && !q.name.StartsWith("hand") && q.sharedMesh.vertexCount > 3).ToList();
            if (!now) { if (h.baking == null) h.baking = Solids.Ready(f.Select(q => q.sharedMesh)); if (!h.baking.IsCompleted) return; } var watch = System.Diagnostics.Stopwatch.StartNew();
            foreach (var q in f) { Solids.Now(q.sharedMesh); q.gameObject.AddComponent<MeshCollider>().sharedMesh = q.sharedMesh; } float d = Deep.Low;
            // one walks up a smooth slope at the steps' noses
            Slope(h, 26.0f, Deep.Platform, 33.5f, 5.2f, -2.8f, 0.2f); Slope(h, 40.5f, 5.2f, 34.5f, 8.6f, -3.7f, -0.7f);
            for (int k = 0; k < h.s.turns; k++, d += Deep.Turn) { Slope(h, 34.5f, d, 40.5f, d + 3.4f, -6.9f, -3.9f); Slope(h, 40.5f, d + 3.4f, 34.5f, d + 6.8f, -3.7f, -0.7f); }
            if (h.s == DeepDoor.At) { Slope(h, -35.2f, -3.37f, -28f, Deep.Platform, -1.32f, 0.88f, 0.012f); Slope(h, -44.6f, DeepDoor.Floor, -36.8f, -3.37f, -1.1f, 1.1f, 0.012f); }      // (the old way's two flights)
            h.solid = true; Physics.SyncTransforms(); if (!now) Took("making " + h.s.name + " solid", watch);
        }
        static void Slope(House h, float x0, float z0, float x1, float z1, float y0, float y1, float first = 0.085f)
        {
            var c = new GameObject("Stairs_deep_Ramp").AddComponent<BoxCollider>(); c.transform.SetParent(h.under.transform, false); Vector3 a = M(x0, (y0 + y1) / 2, z0 + first), b = M(x1, (y0 + y1) / 2, z1 + 0.012f); var way = (b - a).normalized; var up = Vector3.Cross(way, Vector3.Cross(Vector3.up, way)).normalized;
            c.transform.localRotation = Quaternion.LookRotation(way, up); c.transform.localPosition = (a + b) / 2 - up * 0.1f; c.size = new Vector3(Mathf.Abs(y1 - y0) + 0.04f, 0.2f, (b - a).magnitude);
        }

        // ------------------------------------------------------------------ who is near

        /// <summary>From so high above its street nobody sees into a station, and it takes them longer to fall to it than it takes to be made.</summary>
        const float High = 170f;
        /// <summary>Somebody this computer moves is here: is there a station (or will there be one soon) to stand on?</summary>
        public static void Need(Vector3 p, bool now = false)
        {
            if (One == null) return; foreach (var h in One.houses) { float dx = p.x - h.s.at.x, dz = p.z - h.s.at.z; if (dx * dx + dz * dz > 110f * 110f || p.y - h.s.ground > High) continue; h.needed = Time.unscaledTime; if (now) { One.Raise(h); One.Firm(h, true); } }
        }
        void Everybody()
        {
            void Say(Vector3 p) => Need(p); var me = Media.Radio.LocalPlayer(); if (me != null) { Say(me.transform.position); if (me.Aboard is Round r && r.Under) foreach (var h in houses) if ((h.s.at - me.transform.position).sqrMagnitude < 450f * 450f) h.needed = Time.unscaledTime; }
            var net = NetGame.Instance; if (net != null) foreach (var p in net.Others) if (p != null) Say(p.transform.position); foreach (var n in Npc.All) if (n != null && n.Present) Say(n.transform.position); foreach (var p in Animals.Pets.Mine) if (p.body != null) Say(p.body.transform.position);
        }

        void Update() { using (Hitches.Took("underground line")) Every(); }
        void Every()
        {
            var eye = Drone.Eye; float t = Time.unscaledTime; NextPiece();
            if (t >= _next)
            {
                _next = t + 0.2f; Everybody();
                foreach (var h in houses)
                {
                    float dx = eye.x - h.s.at.x, dz = eye.z - h.s.at.z, flat = Mathf.Sqrt(dx * dx + dz * dz), up = Mathf.Max(0, eye.y - h.s.ground); bool near = flat < 110f && up < High || Down.EyeUnder && flat < 420f;
                    if (flat * flat + up * up < 900f * 900f) { HoodOf(h); foreach (var id in Cars) Here(id); } if ((near || t - h.needed < 5f) && h.under == null) Raise(h); if (h.under == null) continue;
                    if (!h.solid && t - h.needed < 5f) Firm(h, false);
                    if (near != h.shown) { h.shown = near; foreach (var r in h.under.GetComponentsInChildren<Renderer>(true)) r.enabled = near; }
                    if (h.liftSeen != null && near != h.seen) { h.seen = near; foreach (var r in h.liftSeen) if (r != null) r.enabled = near; }
                    foreach (var l in h.lamps) { bool on = (l.transform.position - eye).sqrMagnitude < 52f * 52f && (h.shown || l.transform.position.y > h.s.ground); if (l.enabled != on) l.enabled = on; }
                    // (far away for a good while: taken down again, but for its hood)
                    if (!near && t - h.needed > 90f && flat > 500f) { _due.RemoveAll(q => q.h == h && !q.hood); Destroy(h.under); h.under = null; h.solid = false; h.baking = null; h.boards.Clear(); h.lamps.RemoveAll(l => l == null || l.transform.IsChildOf(h.root) && (h.hood == null || !l.transform.IsChildOf(h.hood.transform))); h.hands.RemoveAll(q => q.h == null); h.doors[0].folds.Clear(); foreach (var c in h.hood != null ? h.hood.GetComponentsInChildren<MeshCollider>() : new MeshCollider[0]) Destroy(c); }
                }
            }
            if (t >= _tell) { _tell = t + 0.5f; foreach (var h in houses) if (h.shown) { Tell(h, eye); Turn(h); } }
        }
        static void Turn(House h) { var now = DateTime.Now; float m = now.Minute + now.Second / 60f, u = (now.Hour % 12) + m / 60f; foreach (var (a, b) in h.hands) { if (a == null) continue; a.localRotation = Quaternion.Euler(0, 0, u * 30f); b.localRotation = Quaternion.Euler(0, 0, m * 6f); } }

        // ------------------------------------------------------------------ what the boards say

        public struct Coming { public Round train; public int stop; public float secs; public bool left; public string toward; }
        /// <summary>The next trains at a station: when, from which side of its platform (its left or its right as one comes from the stairs' far end) and where they go.</summary>
        public static List<Coming> Next(Deep.Station s, int most = 6)
        {
            var l = new List<Coming>(); if (One == null) return l;
            foreach (var r in One.trains) for (int i = 0; i < r.route.stops.Count; i++)
            {
                if (r.route.stops[i].name != s.name) continue; float secs = r.Until(i); if (secs > 1500f) continue; var p = r.route.At(r.route.stops[i].s); l.Add(new Coming { train = r, stop = i, secs = secs, left = s.L(p).y > 0, toward = Toward(r.route, i) });
            }
            return l.OrderBy(c => c.secs).Take(most).ToList();
        }
        /// <summary>Where a train goes from a stop, in the names of its next few.</summary>
        static string Toward(TownRoute r, int stop) { var l = new List<string>(); string here = r.stops[stop].name; for (int k = 1; k < r.stops.Count && l.Count < 3; k++) { string n = r.stops[(stop + k) % r.stops.Count].name; if (n == here) { if (l.Count == 0) continue; break; } if (!l.Contains(n)) l.Add(n); } return string.Join(", ", l); }
        public static string When(float s) => s < 1f ? "now" : s < 60f ? $"{Mathf.CeilToInt(s / 5f) * 5} s" : $"{(int)(s / 60f)}:{(int)(s % 60f):00}";
        void Tell(House h, Vector3 eye)
        {
            List<Coming> next = null; foreach (var b in h.boards)
            {
                if ((b.at - eye).sqrMagnitude > 45f * 45f) continue; if (next == null) next = Next(h.s, 3); string said = string.Join("|", next.Select(c => c.toward + When(c.secs) + c.left)); if (said == b.said) continue; b.said = said;
                for (int i = 0; i < 3; i++) for (int side = 0; side < 2; side++) { var w = (side == 0 ? b.front : b.back)[i]; if (w == null) continue; if (i >= next.Count) { DeepSigns.Set(w, "", 1f); continue; } var c = next[i]; bool toLeft = c.left == (side == 0); DeepSigns.Set(w, (toLeft ? "\u2039  " : "") + c.toward + "   " + When(c.secs) + (toLeft ? "" : "  \u203a"), 1.14f); }
            }
        }
    }

    /// <summary>Words and clock hands on the line's signs.</summary>
    public static class DeepSigns
    {
        /// <summary>Words on a sign at a mark, read from the side it faces.</summary>
        public static TextMesh Words(Transform at, Vector3 faces, float high, Color ink) => Supermarket.Words(at, "", at.position + faces * 0.006f, Quaternion.LookRotation(-faces, Vector3.up), high, ink, "words");
        /// <summary>New words, no wider than this.</summary>
        public static void Set(TextMesh t, string words, float wide)
        {
            if (t == null || t.text == words) return; t.text = words; var p = t.transform.parent; t.transform.localScale = Vector3.one; float now = t.GetComponent<Renderer>().localBounds.size.x * t.transform.lossyScale.x; if (now > wide && now > 0) t.transform.localScale = Vector3.one * (wide / now);
        }
        static Material _hand; static Mesh _long, _short;
        /// <summary>A clock's two hands at a mark (turned by their own z).</summary>
        public static (Transform h, Transform m) Hands(Transform at, Vector3 faces, float r)
        {
            if (_hand == null) _hand = new Material(Shader.Find("Together/Painted")) { name = "clock hand", color = new Color(0.16f, 0.12f, 0.16f) };
            Mesh Make(float l, float w) { var m = new Mesh { name = "hand" }; m.vertices = new[] { new Vector3(-w, -l * 0.18f, 0), new Vector3(w, -l * 0.18f, 0), new Vector3(w * 0.4f, l, 0), new Vector3(-w * 0.4f, l, 0) }; m.triangles = new[] { 0, 1, 2, 0, 2, 3, 0, 2, 1, 0, 3, 2 }; m.RecalculateNormals(); m.normals = Enumerable.Repeat(Vector3.back, 4).ToArray(); return m; }
            if (_long == null) { _long = Make(0.84f, 0.045f); _short = Make(0.56f, 0.065f); }
            Transform Put(bool big) { var g = new GameObject(big ? "hand of minutes" : "hand of hours").transform; g.gameObject.AddComponent<MeshFilter>().sharedMesh = big ? _long : _short; var q = g.gameObject.AddComponent<MeshRenderer>(); q.sharedMaterial = _hand; q.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; var pivot = new GameObject("hands").transform; pivot.SetParent(at, false); pivot.SetPositionAndRotation(at.position + faces * (big ? 0.012f : 0.007f), Quaternion.LookRotation(-faces, Vector3.up)); g.SetParent(pivot, false); g.localScale = Vector3.one * r; return g; }
            return (Put(false), Put(true));
        }
    }

    /// <summary>What being under the ground does to what is seen: the sun does not get there, the fill light is less, and the
    /// land above is not drawn at all once nothing of it can be seen from where one is.</summary>
    [DefaultExecutionOrder(-140)]
    public sealed class Down : MonoBehaviour
    {
        /// <summary>The eye is under the ground (a hall, its stairs, a tunnel); and so far under that no daylight reaches it.</summary>
        public static bool EyeUnder { get; private set; }
        public static bool Shut { get; private set; }
        /// <summary>How much of the open air's fill light there is here.</summary>
        public static float Fill { get; private set; } = 1f;
        float _far, _said = 1f, _next; bool _was, _sky; MoodController _moods;
        const float Dim = 0.40f;

        void OnDestroy() { EyeUnder = Shut = false; Fill = 1f; }
        void Update() { using (Hitches.Took("underground line")) Every(); }
        void Every()
        {
            var eye = Drone.Eye; var s = Deep.StationAt(eye); int tr = -1; float al = 0; EyeUnder = s != null || Deep.TunnelAt(eye, out tr, out al); float deep = !EyeUnder ? 0 : s != null ? s.ground - eye.y : Mathf.Min(99f, Deep.FromMouth(tr, al) / 30f);      // (daylight reaches some 100 m into a tunnel from its mouth) Shut = EyeUnder && deep > 3.6f;
            float want = Mathf.Lerp(1f, Dim, Mathf.SmoothStep(0, 1, (deep + 0.6f) / 4f)); if (!EyeUnder) want = 1; Fill = Mathf.MoveTowards(Fill, want, Time.unscaledDeltaTime * 1.4f);
            if (Mathf.Abs(Fill - _said) > 0.015f || Fill == want && _said != want) { _said = Fill; if (_moods == null) _moods = FindFirstObjectByType<MoodController>(); if (_moods != null) _moods.Relight(); }
            if (Shut != _was) { _was = Shut; var sun = RenderSettings.sun; if (sun != null) sun.enabled = !Shut; }
            // (what is far away is all above the ground; and behind the walls there is rock, not sky)
            var cam = Camera.main; if (cam == null || Drone.Full) return; if (Shut && cam.clearFlags == CameraClearFlags.Skybox) { _sky = true; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.035f, 0.030f, 0.036f); } else if (!Shut && _sky) { _sky = false; cam.clearFlags = CameraClearFlags.Skybox; } if (Shut && cam.farClipPlane > 500f) { _far = cam.farClipPlane; cam.farClipPlane = 480f; } else if (!Shut && _far > 0) { cam.farClipPlane = Mathf.Max(_far, cam.farClipPlane); _far = 0; }
        }
    }
}
