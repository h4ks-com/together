using System.Collections.Generic;
using System.Linq;
using System.Linq;
using Together.Build;
using Together.Fly;
using Together.Media;
using Together.Moving;
using Together.Net;
using Together.Player;
using Together.World;
using UnityEngine;

namespace Together.Town
{
    /// <summary>
    /// A train of the Deep Road: a tram like the others as far as its timetable, its controls and who is in it go, but of
    /// several cars that bend with the track, with doors that open by themselves at the platforms (on the platform's side)
    /// and that one walks in and out by. Whoever is aboard has a place in the train's own space (across, up, along the
    /// whole train); this says where that is in the world, in whichever car it is.
    /// </summary>
    public partial class Round
    {
        /// <summary>A train of the underground line.</summary>
        public bool Under => route.kind == "deep";
        const float CarL = Deep.CarLong, Bogie = 4.5f, DoorAt = 3.5f, DoorHalf = 0.70f, Leaf = 0.72f, Sill = 1.27f, Edge = 1.56f;
        const float DoorsOpen = 1.1f, DoorsShut = 1.3f;      // seconds
        sealed class Car { public Transform t; public GameObject near, far; public readonly List<(Transform leaf, Vector3 shut, Vector3 by, int side)> leaves = new List<(Transform, Vector3, Vector3, int)>(); public readonly List<TextMesh> boards = new List<TextMesh>(); public readonly List<Light> lamps = new List<Light>(); public bool turned; public Vector3 at; public Quaternion rot = Quaternion.identity; public Body_ body; public Spring bank; public bool banked; }
        readonly List<Car> _cars = new List<Car>(); float _doors, _doorsWas = -1; bool _shown; string _boardSaid; Light _head; float _along; int _playersIn;
        /// <summary>How far its doors stand open (0 shut, 1 wide).</summary>
        public float Doors => _doors;
        public float TrainLong => Deep.Cars * CarL;

        void BeginUnder()
        {
            label = "train"; _half = Deep.Cars * CarL / 2f; _lead = Bogie; floor = Deep.Platform; _model = null; SendEvery = 0.12f;
            deck = new Rect(-0.62f, -_half + 1.0f, 1.24f, _half * 2 - 2.0f);
            // (its places are the same in every game, whether its cars are being drawn there or not)
            spots.Add(new Spot { at = new Vector3(0, floor, _half - 1.3f), helm = true });
            for (int c = 0; c < Deep.Cars; c++) foreach (var (at, yaw) in Seats(c)) spots.Add(new Spot { at = at, yaw = yaw, seat = true });
            for (int c = 0; c < Deep.Cars; c++) { var t = new GameObject("Car " + (c + 1)).transform; t.SetParent(transform, false); _cars.Add(new Car { t = t, turned = c == Deep.Cars - 1 }); }
        }
        // (Art/world/towns/deep_train.py: benches along both sides, their middles 0.99 m out, the seat 0.45 over the floor; a head's cab takes the first ones)
        static readonly float[] Bench = { 0.24f, 0.73f, 1.21f, 1.69f, 2.18f }, End = { 4.84f, 5.38f, 5.91f, 6.43f };
        static IEnumerable<(Vector3, float)> Seats(int car)
        {
            float mid = Middle(car); bool head = car == 0, tail = car == Deep.Cars - 1;
            foreach (int side in new[] { -1, 1 })
            {
                foreach (float z in Bench) foreach (int s in new[] { -1, 1 }) yield return (new Vector3(side * 0.99f, 1.40f, mid + s * z), side < 0 ? 90 : -90);
                foreach (float z in End) foreach (int s in new[] { -1, 1 }) if (!(head && s > 0) && !(tail && s < 0)) yield return (new Vector3(side * 0.99f, 1.40f, mid + s * z), side < 0 ? 90 : -90);
            }
        }
        /// <summary>Where along the train a car's middle is (the first car leads).</summary>
        static float Middle(int car) => ((Deep.Cars - 1) / 2f - car) * CarL;

        // ------------------------------------------------------------------ where things of its own space are

        public override Vector3 ToWorld(Vector3 l)
        {
            if (Rail) return ToWorldRail(l); if (!Under || _cars.Count == 0) return base.ToWorld(l);
            int i = Mathf.Clamp(Mathf.RoundToInt((Deep.Cars - 1) / 2f - l.z / CarL), 0, _cars.Count - 1); float z = l.z - Middle(i); var p = In(i, new Vector3(l.x, l.y, z));
            // (between two cars it is a little of both: one walks through without a jolt)
            int o = z > 0 ? i - 1 : i + 1; if (Mathf.Abs(z) > CarL / 2 - 0.5f && o >= 0 && o < _cars.Count) p = Vector3.Lerp(p, In(o, new Vector3(l.x, l.y, l.z - Middle(o))), Mathf.Clamp01((Mathf.Abs(z) - CarL / 2 + 0.5f) / 1.0f));
            return p;
        }
        Vector3 In(int car, Vector3 l) => _cars[car].at + _cars[car].rot * l;
        public override Vector3 ToLocal(Vector3 w)
        {
            if (Rail) return ToLocalRail(w); if (!Under || _cars.Count == 0) return base.ToLocal(w); var best = Vector3.zero; float bd = 1e9f;
            for (int i = 0; i < _cars.Count; i++) { var l = Quaternion.Inverse(_cars[i].rot) * (w - _cars[i].at); float d = Mathf.Max(0, Mathf.Abs(l.z) - CarL / 2) + l.sqrMagnitude * 1e-5f; if (d < bd) { bd = d; best = new Vector3(l.x, l.y, l.z + Middle(i)); } }
            return best;
        }
        public override float TurnAt(Vector3 l)
        {
            if (Rail) return TurnAtRail(l); if (!Under || _cars.Count == 0) return base.TurnAt(l); int i = Mathf.Clamp(Mathf.RoundToInt((Deep.Cars - 1) / 2f - l.z / CarL), 0, _cars.Count - 1); float z = l.z - Middle(i), y = _cars[i].rot.eulerAngles.y;
            int o = z > 0 ? i - 1 : i + 1; if (Mathf.Abs(z) > CarL / 2 - 0.5f && o >= 0 && o < _cars.Count) y = Mathf.LerpAngle(y, _cars[o].rot.eulerAngles.y, Mathf.Clamp01((Mathf.Abs(z) - CarL / 2 + 0.5f) / 1.0f)); return y;
        }

        void StandUnder(float dt)
        {
            if (_cars.Count > 0) Feel(_cars[0].rot.eulerAngles.y, dt);
            for (int i = 0; i < _cars.Count; i++)
            {
                var c = _cars[i]; float s = _s + Middle(i); Vector3 a = route.At(s + Bogie), b = route.At(s - Bogie), f = (a - b).normalized; Vector3 u = route.At(s + 14f) - route.At(s), v = route.At(s) - route.At(s - 14f);
                // (it leans into a bend a little, as the rails do)
                float bend = Mathf.Atan2(u.x * v.z - u.z * v.x, u.x * v.x + u.z * v.z) * Mathf.Rad2Deg; c.rot = Quaternion.LookRotation(f, Vector3.up); c.at = (a + b) / 2;
                float bank = Mathf.Clamp(-bend * 0.75f, -3.6f, 3.6f); if (!c.banked || dt <= 0) { c.banked = true; c.bank.Set(bank); } else c.bank.To(bank, 1.1f, 0.8f, dt); c.body.Step(c.rot.eulerAngles.y, _v, _acc, s, 0.3f, 0.6f, 0.9f, dt, _doors, out float roll, out float nose); c.rot *= Quaternion.Euler(-nose, 0, c.bank.x + roll);
            }
            int m = (_cars.Count - 1) / 2; transform.SetPositionAndRotation(_cars[m].at, _cars[m].rot); foreach (var c in _cars) c.t.SetPositionAndRotation(c.at, c.rot);
        }

        Vector3 WalkableUnder(Vector3 p, bool me)
        {
            p.z = Mathf.Clamp(p.z, -_half + 1.0f, _half - 1.0f); p.y = floor;
            if (me) foreach (var a in Aboard()) { if (a.name == null) continue; var d = p - a.local; d.y = 0; float l = d.magnitude; if (l < 0.42f) p += (l > 0.01f ? d / l : Vector3.right) * (0.42f - l) * 0.3f; }
            int i = Mathf.Clamp(Mathf.RoundToInt((Deep.Cars - 1) / 2f - p.z / CarL), 0, Deep.Cars - 1); float z = p.z - Middle(i), door = Mathf.Abs(Mathf.Abs(z) - DoorAt), most = 0.60f, least = -0.60f;
            if (door < DoorHalf + 0.35f) { float w = door < DoorHalf - 0.22f ? 1.02f : 0.60f; most = w; least = -w; if (door < DoorHalf - 0.22f && _doors > 0.75f) { least = -1.95f; if (BothSides) most = 1.95f; } }      // (the platforms are on its left)
            // (already in the doorway: its two posts hold one)
            if (p.x < -1.05f && _doors > 0.4f) { float c = Mathf.Sign(z) * DoorAt; p.z = Middle(i) + Mathf.Clamp(z, c - DoorHalf + 0.24f, c + DoorHalf - 0.24f); least = -1.95f; }
            if (BothSides && p.x > 1.05f && _doors > 0.4f) { float c = Mathf.Sign(z) * DoorAt; p.z = Middle(i) + Mathf.Clamp(z, c - DoorHalf + 0.24f, c + DoorHalf - 0.24f); most = 1.95f; }
            if (Mathf.Abs(z) > CarL / 2 - 0.75f) { bool outer = i == 0 && z > 0 || i == Deep.Cars - 1 && z < 0; if (!outer) { most = 0.22f; least = -0.22f; } }
            // (the cabs at both ends: through the opening in their wall, and about in them)
            if (i == 0 && z > 4.75f || i == Deep.Cars - 1 && z < -4.75f) { float o = Mathf.Abs(z); most = o < 5.25f ? 0.24f : 0.5f; least = -most; p.z = Mathf.Clamp(p.z, -_half + 1.15f, _half - 1.15f); }
            p.x = Mathf.Clamp(p.x, least, most); return p;
        }
        /// <summary>Used from outside: in by the nearest door.</summary>
        public override Vector3 Enter(Vector3 l)
        {
            if (Rail) return EnterRail(l); if (!Under) return base.Enter(l); float best = 1e9f, at = 0; for (int i = 0; i < Deep.Cars; i++) foreach (int s in new[] { -1, 1 }) { float z = Middle(i) + s * DoorAt; if (Mathf.Abs(z - l.z) < best) { best = Mathf.Abs(z - l.z); at = z; } } return new Vector3(BothSides && l.x > 0 ? 0.85f : -0.85f, floor, at);
        }
        public override bool Leapable => !Under && !Rail;
        /// <summary>Out through an open door, over the platform's edge.</summary>
        public override bool WalkedOut(Vector3 l) => Rail ? WalkedOutRail(l) : Under && _doors > 0.4f && (l.x < -Edge || BothSides && l.x > Edge);

        /// <summary>How long till it stands at one of its stops (seconds; 0 while it does), as it is running now.</summary>
        public float Until(int stop)
        {
            if (_at == stop) return 0; if (_driven) { float d = Mathf.Repeat(route.stops[stop].s - _s, route.length); return d / (route.speed * 0.7f); }
            double t = Clock % route.Period; if (t < 0) t += route.Period; double w = route.Arrives(stop) - t; if (w < 0) w += route.Period; return (float)w;
        }
        /// <summary>Is any of it at that spot of its way now, or will it be within so many seconds?</summary>
        public bool Passes(float s, float within)
        {
            float room = _half + 7f, d = Mathf.Repeat(s - _s + route.length / 2, route.length) - route.length / 2; if (Mathf.Abs(d) < room) return true; if (_driven || _blocked) { if (_v < -0.3f) return d < 0 && -d < room - _v * within; return d > 0 && d < room + Mathf.Max(route.speed * 0.3f, _v) * within; }
            double t = Clock % route.Period; if (t < 0) t += route.Period; double w = route.When(s) - t; if (w < 0) w += route.Period; if (w > within + 60f) return false;
            for (float k = 0; k < within; k += 0.5f) { float a = route.S(t + k, out _, out _, out _), b = route.S(t + k + 0.5f, out _, out _, out _), from = Mathf.Repeat(s - a + route.length / 2, route.length) - route.length / 2, run = Mathf.Repeat(b - a, route.length); if (from > -room && from < run + room) return true; }
            return false;
        }
        // something on the rails ahead: another train (whatever its line), or somebody who climbed down there
        bool InWayUnder(int dir, out bool person)
        {
            person = false; float stop = _v * _v / 3.0f + 3f, far = stop + _half * 2 + 20f;
            foreach (var o in All)
            {
                if (o == this || !o.Under || o._cars.Count == 0 || (o.transform.position - transform.position).sqrMagnitude > (far + o._half) * (far + o._half)) continue;
                for (float k = _half + 1f; k < _half + 5f + stop; k += 4f) { var q = route.At(_s + k * dir); foreach (var c in o._cars) { var l = Quaternion.Inverse(c.rot) * (q - c.at); if (Mathf.Abs(l.z) < CarL / 2 + 2f && Mathf.Abs(l.x) < 2f && Mathf.Abs(l.y) < 3f) return true; } }
            }
            bool Near(Vector3 p)
            {
                if ((p - transform.position).sqrMagnitude > far * far) return false; for (float k = _half + 0.3f; k < _half + 3f + stop; k += 1.5f) { var q = route.At(_s + k * dir) - p; if (Mathf.Abs(q.y) < 2.2f && q.x * q.x + q.z * q.z < 2.6f) return true; } return false;
            }
            var me = Radio.LocalPlayer(); if (me != null && me.Aboard == null && Near(me.transform.position)) return person = true;
            var net = NetGame.Instance; if (net != null) foreach (var o in net.Others) if (o != null && o.aboard == null && Near(o.transform.position)) return person = true; return false;
        }

        // ------------------------------------------------------------------ its doors, who walks in

        /// <summary>Do its doors open on both sides where it stands, or stood last? (Valeyard Cross: a platform either side of the one track. Everywhere else the platform is on its left.)</summary>
        bool BothSides;
        void DoorsNow(float dt)
        {
            int here = _at >= 0 ? _at : _driven && Mathf.Abs(_v) < 0.02f ? route.StopHere(_s, 1.3f) : -1; float want = 0;
            if (here >= 0) want = _driven ? 1 : _left > DoorsShut + 0.5f || _blocked ? 1 : 0;
            if (here >= 0 && _doors <= 0) { var st = Deep.Named(route.stops[here].name); BothSides = st != null && st.open; }
            if (want == 0 && _doors > 0.02f && InDoorway()) want = 1;
            _doors = Mathf.MoveTowards(_doors, want, dt / (want > _doors ? DoorsOpen : DoorsShut));
            if (_doors > 0 && _doorsWas <= 0 && _doorsWas > -1) Say("chime", 0.5f, 1.12f); else if (_doors < 1 && _doorsWas >= 1) Say("ding", 0.45f, 0.9f);
            if (_doors != _doorsWas && _shown) { float e = _doors * _doors * (3 - 2 * _doors); foreach (var c in _cars) foreach (var (leaf, shut, by, side) in c.leaves) if (leaf != null) leaf.localPosition = side < 0 || BothSides ? shut + by * e : shut; }
            _doorsWas = _doors;
        }
        void Say(string what, float loud, float pitch) { if (!NetGame.Headless && !Application.isBatchMode && _shown) Together.Games.Sounds.Play(what, transform.position + Vector3.up * 2.2f, loud, pitch); }
        /// <summary>Is somebody between the door's posts (neither in nor out)?</summary>
        bool InDoorway()
        {
            bool At(Vector3 w) { if ((w - transform.position).sqrMagnitude > 900) return false; var l = ToLocal(w); if (BothSides) l.x = -Mathf.Abs(l.x); if (l.x > -1.02f || l.x < -1.75f || Mathf.Abs(l.y - floor) > 1.2f) return false; int i = Mathf.Clamp(Mathf.RoundToInt((Deep.Cars - 1) / 2f - l.z / CarL), 0, Deep.Cars - 1); return Mathf.Abs(Mathf.Abs(l.z - Middle(i)) - DoorAt) < DoorHalf + 0.1f; }
            var me = Radio.LocalPlayer(); if (me != null && At(me.transform.position)) return true; var net = NetGame.Instance; if (net != null) foreach (var o in net.Others) if (o != null && At(o.transform.position)) return true; return false;
        }
        /// <summary>I walked in by an open door: from here on I go with it.</summary>
        void WalkIn()
        {
            var me = Radio.LocalPlayer(); if (me == null || me.Aboard != null || _doors < 0.6f || me.Down || (me.transform.position - transform.position).sqrMagnitude > 700f) return; var l = ToLocal(me.transform.position);
            if (Mathf.Abs(l.y - floor) > 0.7f || Mathf.Abs(l.x) > Sill || Mathf.Abs(l.z) > _half - 0.5f) return; me.WalkAboard(this, l);
        }
        /// <summary>The nearest open door from inside, and the spot on the platform before it (what a companion walks by).</summary>
        public Vector3 DoorOut(Vector3 local) { float best = 1e9f; var to = Vector3.zero; for (int i = 0; i < Deep.Cars; i++) foreach (int s in new[] { -1, 1 }) { float z = Middle(i) + s * DoorAt; if (Mathf.Abs(z - local.z) < best) { best = Mathf.Abs(z - local.z); to = new Vector3(BothSides && local.x > 0 ? 2.2f : -2.2f, floor, z); } } return ToWorld(to); }

        public override Vector3? Off(Vector3 local, float yaw)
        {
            if (Rail) return OffRail(local); if (!Under) return base.Off(local, yaw); if (_doors < 0.4f) return null; var w = DoorOut(local); return Ground(w + Vector3.up * 1.2f, 2.6f, out var g) ? g + Vector3.up * 0.04f : w;
        }

        // ------------------------------------------------------------------ what is seen of it

        static bool _missing;
        /// <summary>Its cars are there (to see, and to bump into) only near whoever is down there.</summary>
        void ShowUnder()
        {
            var eye = Drone.Eye; float d = (eye - transform.position).magnitude; bool on = d < (_shown ? 330f : 300f) && (Down.EyeUnder || d < 60f || Deep.InOpen(transform.position)); if (on == _shown) return; _shown = on;
            for (int i = 0; i < _cars.Count; i++)
            {
                var c = _cars[i]; if (c.near == null && on) { var w = System.Diagnostics.Stopwatch.StartNew(); Dress(c, i); Together.World.DeepRoad.Took("a car of a train", w); } if (c.near != null) c.near.SetActive(on);
            }
            _doorsWas = -1; _boardSaid = null;
        }
        void Dress(Car c, int i)
        {
            string id = i == 0 || c.turned ? "deep_car_head" : "deep_car_mid"; var p = StreetBuilder.Prefab(id); if (p == null) { if (!_missing) { _missing = true; Debug.LogWarning("[Deep] no " + id); } return; }
            // (a car's nose is at its model's +x here; turned back a quarter it looks along +z. The last car looks the other way)
            var go = Object.Instantiate(p, c.t); go.name = id; go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.Euler(0, Nose(p) + (c.turned ? 180 : 0), 0); c.near = go;
            foreach (var q in go.GetComponentsInChildren<Collider>()) Object.Destroy(q);
            foreach (var f in go.GetComponentsInChildren<MeshFilter>()) if (f.sharedMesh != null) { Flush.Layers(f.sharedMesh, f.transform.lossyScale); if (!f.sharedMesh.name.Contains("glass")) f.gameObject.AddComponent<MeshCollider>(); }
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
            {
                int k = t.name.IndexOf("__leaf_", System.StringComparison.Ordinal);
                if (k >= 0) { var at = c.t.InverseTransformPoint(t.position); var r = t.GetComponent<Renderer>(); if (r != null) at = c.t.InverseTransformPoint(r.bounds.center); float z = at.z, mid = Mathf.Sign(z) * DoorAt; c.leaves.Add((t, t.localPosition, t.parent.InverseTransformVector(c.t.TransformVector(new Vector3(0, 0, Mathf.Sign(z - mid) * Leaf))), at.x < 0 ? -1 : 1)); }
                else if (t.name.Contains("__at_board")) c.boards.Add(DeepSigns.Words(t, c.t.TransformDirection(new Vector3(0, 0, -Mathf.Sign(c.t.InverseTransformPoint(t.position).z))), 0.062f, new Color(1f, 0.80f, 0.45f)));
                else if (t.name.Contains("__at_lamp")) { var l = new GameObject("lamp light").AddComponent<Light>(); l.transform.SetParent(c.t, false); l.transform.position = t.position + Vector3.down * 0.35f; l.type = LightType.Point; l.range = 7.5f; l.intensity = 2.4f; l.color = new Color(1f, 0.83f, 0.60f); l.shadows = LightShadows.None; c.lamps.Add(l); }
                else if (i == 0 && t.name.Contains("__at_front")) { _head = new GameObject("headlight").AddComponent<Light>(); _head.transform.SetParent(c.t, false); _head.transform.SetPositionAndRotation(t.position + c.rot * Vector3.forward * 0.3f, c.rot); _head.type = LightType.Spot; _head.range = 48f; _head.spotAngle = 62f; _head.innerSpotAngle = 24f; _head.intensity = 9f; _head.color = new Color(1f, 0.93f, 0.78f); _head.shadows = LightShadows.None; }
            }
            // (a simpler one further off)
            var far = StreetBuilder.Prefab(id + "_mid"); if (far != null && go.GetComponentsInChildren<Renderer>().Length > 0)
            {
                var g = Object.Instantiate(far, go.transform); g.transform.localPosition = Vector3.zero; g.transform.localRotation = Quaternion.identity; foreach (var q in g.GetComponentsInChildren<Collider>()) { q.enabled = false; Object.Destroy(q); }
                var a = go.GetComponentsInChildren<Renderer>().Where(r => !r.transform.IsChildOf(g.transform)).ToArray(); var lod = go.AddComponent<LODGroup>(); lod.SetLODs(new[] { new LOD(0.09f, a), new LOD(0.003f, g.GetComponentsInChildren<Renderer>()) }); lod.RecalculateBounds();
            }
        }
        static readonly Dictionary<string, float> _nose = new Dictionary<string, float>();
        // which way a model's nose looks is read from its own marks: from the middle to where its driver stands
        static float Nose(GameObject p)
        {
            if (_nose.TryGetValue(p.name, out float y)) return y; y = -90; foreach (var t in p.GetComponentsInChildren<Transform>(true)) if (t.name.Contains("__at_drive")) { var at = p.transform.InverseTransformPoint(t.position); y = -Mathf.Atan2(at.x, at.z) * Mathf.Rad2Deg; }
            return _nose[p.name] = y;
        }

        /// <summary>The stop it comes to next.</summary>
        public int NextStop => _nextStop;
        string NextWords() => route.stops[_nextStop].name;
        void BoardsNow()
        {
            if (!_shown) return; string said = _at >= 0 ? $"{route.stops[_at].name}   next: {NextWords()}" : "Next: " + NextWords(); if (said == _boardSaid) return; _boardSaid = said; foreach (var c in _cars) foreach (var b in c.boards) if (b != null) DeepSigns.Set(b, said, 0.84f);
        }

        void UpdateUnder(float dt)
        {
            ShowUnder(); DoorsNow(dt); WalkIn(); BoardsNow();
            // (a light in each car, for as many as are near; the rest of its glow is in its lamps)
            if (_shown) { var eye = Drone.Eye; foreach (var c in _cars) foreach (var l in c.lamps) { bool on = (l.transform.position - eye).sqrMagnitude < 34 * 34; if (l.enabled != on) l.enabled = on; } }
        }
    }
}
