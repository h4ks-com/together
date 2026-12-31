using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Fly;
using Together.Media;
using Together.Net;
using UnityEngine;

namespace Together.Town
{
    /// <summary>
    /// A train of the railway over the ground (World/Rail.cs): The Valeyard, a steam engine with her tender and four coaches, or The
    /// Swift, which goes the other way round on the other track. Like a train of the Deep Road it is one craft of several vehicles that
    /// bend with the line, keeps its timetable or is driven, and is walked into at the platforms, which are always on its left (each
    /// way has its own track, the left-hand one). Its vehicles differ: each kind says how long it is, on which two points it sits on
    /// the rails, where one can walk in it and where its doors are; seats are read from the marks its model was made with.
    /// </summary>
    public partial class Round
    {
        public bool Rail => route.kind == "rail"; public bool Steam => Rail && route.id.EndsWith("steam");
        struct Area { public float x0, x1, z0, z1, y; public Area(float x0, float x1, float z0, float z1, float y) { this.x0 = x0; this.x1 = x1; this.z0 = z0; this.z1 = z1; this.y = y; } }
        sealed class Kind { public string id; public float len, front, rear, floor = World.Rail.Platform; public Area[] walk = new Area[0]; public float[] doors = new float[0]; public bool cab; public float wheel = 0.457f; }
        /// <summary>A door at the end of a coach, into the next one: it opens before whoever walks up to it and shuts behind them.</summary>
        sealed class EndDoor { public Transform t; public Quaternion rest; public Vector3 axis; public float open, z, at, was = -1, held; }
        sealed class Wagon
        {
            public readonly List<EndDoor> ends = new List<EndDoor>();
            public Kind k; public float mid; public bool turned; public Transform t; public GameObject go; public Vector3 at; public Quaternion rot = Quaternion.identity; public Light lamp; public Body_ body; public Vector3 up = Vector3.up;
            public readonly List<(Transform t, Quaternion rest, Vector3 axis, float r)> wheels = new List<(Transform, Quaternion, Vector3, float)>();
            public readonly List<(Transform t, Quaternion rest, float z)> bogies = new List<(Transform, Quaternion, float)>();
            public readonly List<(Transform t, Quaternion rest, Vector3 axis, float open)> doors = new List<(Transform, Quaternion, Vector3, float)>();
            public readonly Dictionary<string, (Transform t, Vector3 pos, Quaternion rot)> parts = new Dictionary<string, (Transform, Vector3, Quaternion)>();
        }
        readonly List<Wagon> _wagons = new List<Wagon>(); readonly List<Area> _walk = new List<Area>(); readonly List<(float z, float y, bool cab)> _doorAt = new List<(float, float, bool)>(); double _roll; float _sWas; bool _rollSet; int _dressing;

        static Kind[] _kinds;
        static Kind KindOf(string id)
        {
            if (_kinds == null)
            {
                const float F = World.Rail.Platform; var vest = new[] { new Area(-1.15f, 1.15f, 8.8f, 9.75f, F), new Area(-1.15f, 1.15f, -9.75f, -8.8f, F), new Area(-0.3f, 0.3f, 9.7f, 10.02f, F), new Area(-0.3f, 0.3f, -10.02f, -9.7f, F) };
                var comp = new List<Area> { new Area(0.62f, 1.2f, -8.85f, 8.85f, F) }; for (int n = 0; n < 8; n++) { float z = -7.35f + 1.9f * n; comp.Add(new Area(-1.1f, 0.7f, z - 0.22f, z + 0.22f, F)); }
                _kinds = new[]
                {
                    new Kind { id = "valeyard_engine", len = 11.9f, front = 3.34f, rear = -1.664f, floor = 1.55f, cab = true, walk = new[] { new Area(-0.8f, 0.8f, -5.75f, -4.4f, 1.55f) }, doors = new[] { -5.1f }, wheel = 0.502f },
                    new Kind { id = "valeyard_tender", len = 7.5f, front = 2.44f, rear = -2.132f, wheel = 0.648f },
                    new Kind { id = "valeyard_coach_open", len = 20f, front = 7.1f, rear = -7.1f, walk = new[] { new Area(-0.3f, 0.3f, -8.85f, 8.85f, F) }.Concat(vest).ToArray(), doors = new[] { 9.424f, -9.424f } },
                    new Kind { id = "valeyard_coach_compartment", len = 20f, front = 7.1f, rear = -7.1f, walk = comp.Concat(vest).ToArray(), doors = new[] { 9.424f, -9.424f } },
                    // (Art/trains/bullet_progress.md: the nose's doors behind the cab and at its rear, the car's at both ends)
                    new Kind { id = "bullet_nose", len = 26f, front = 8.25f, rear = -9.25f, walk = new[] { new Area(-0.3f, 0.3f, -13.02f, 7.2f, F), new Area(-1.2f, 1.2f, 2.0f, 3.3f, F), new Area(-1.2f, 1.2f, -12.45f, -11.15f, F), new Area(-0.6f, 0.6f, 6.2f, 8.0f, F) }, doors = new[] { 2.65f, -11.8f }, wheel = 0.46f },
                    new Kind { id = "bullet_car", len = 25f, front = 8.75f, rear = -8.75f, walk = new[] { new Area(-0.3f, 0.3f, -12.52f, 12.52f, F), new Area(-1.2f, 1.2f, 10.65f, 11.95f, F), new Area(-1.2f, 1.2f, -11.95f, -10.65f, F) }, doors = new[] { 11.3f, -11.3f }, wheel = 0.46f },
                };
            }
            foreach (var k in _kinds) if (k.id == id) return k; return null;
        }
        static readonly Dictionary<string, JObject> _files = new Dictionary<string, JObject>();
        internal static JObject FileOf(string id) { if (_files.TryGetValue(id, out var j)) return j; var t = Resources.Load<TextAsset>("Trains/" + id + "_marks"); j = null; if (t != null) try { j = JObject.Parse(t.text); } catch (System.Exception e) { Debug.LogWarning("[Rail] " + id + ": " + e.Message); } return _files[id] = j; }
        /// <summary>Is a train's model in the game (The Swift is made after The Valeyard)?</summary>
        public static bool HasTrain(bool steam) => FileOf(steam ? "valeyard_engine" : "bullet_nose") != null;

        void BeginRail()
        {
            label = "train"; SendEvery = 0.12f; _model = null;
            var ids = Steam ? new[] { "valeyard_engine", "valeyard_tender", "valeyard_coach_open", "valeyard_coach_compartment", "valeyard_coach_open", "valeyard_coach_compartment" } : new[] { "bullet_nose", "bullet_car", "bullet_car", "bullet_car", "bullet_nose" };
            float total = 0; foreach (var id in ids) total += KindOf(id).len; _half = total / 2; float at = _half;
            for (int i = 0; i < ids.Length; i++)
            {
                var k = KindOf(ids[i]); var w = new Wagon { k = k, mid = at - k.len / 2, turned = !Steam && i == ids.Length - 1, t = new GameObject("Wagon " + (i + 1) + " " + k.id).transform }; at -= k.len; w.t.SetParent(transform, false); _wagons.Add(w);
                foreach (var a in k.walk) _walk.Add(w.turned ? new Area(-a.x1, -a.x0, w.mid - a.z1, w.mid - a.z0, a.y) : new Area(a.x0, a.x1, w.mid + a.z0, w.mid + a.z1, a.y));
                foreach (float z in k.doors) _doorAt.Add((w.mid + (w.turned ? -z : z), k.floor, k.cab));
            }
            _lead = 8f; floor = World.Rail.Platform; deck = new Rect(-0.3f, -_half + 1f, 0.6f, _half * 2 - 2f);
            // (its places are the same in every game, whether its vehicles are being drawn there or not: the driver's first, then every seat)
            var head = _wagons[0]; var hj = FileOf(head.k.id); Vector3 helm = new Vector3(Steam ? -0.32f : 0f, head.k.floor, head.mid + (Steam ? -5.3f : 9f));
            if (hj != null && hj["marks"] is JObject hm) foreach (var name in new[] { "driver_stand", "seat_driver" }) if (hm[name] != null) { var q = hm[name]["at"]; helm = new Vector3((float)q[0], Steam ? head.k.floor : (float)q[2], head.mid + (float)q[1]); break; }
            spots.Add(new Spot { at = helm, helm = true });
            foreach (var w in _wagons)
            {
                var j = FileOf(w.k.id); if (j == null || !(j["marks"] is JObject marks)) continue;
                foreach (var kv in marks.Properties().OrderBy(p => p.Name, System.StringComparer.Ordinal))
                {
                    if (!kv.Name.StartsWith("seat_") || kv.Name == "seat_driver" && w == head) continue; var q = kv.Value["at"]; float x = (float)q[0], y = (float)q[1], up = (float)q[2], yaw = (float?)kv.Value["yaw"] ?? 0;
                    spots.Add(new Spot { at = new Vector3(w.turned ? -x : x, up, w.mid + (w.turned ? -y : y)), yaw = w.turned ? yaw + 180 : yaw, seat = true });
                }
            }
        }

        // ------------------------------------------------------------------ where things of its own space are

        int WagonAt(float z) { int b = 0; float bd = 1e9f; for (int i = 0; i < _wagons.Count; i++) { float d = Mathf.Abs(z - _wagons[i].mid) - _wagons[i].k.len / 2; if (d < bd) { bd = d; b = i; } } return b; }
        Vector3 InRail(int i, Vector3 l) => _wagons[i].at + _wagons[i].rot * new Vector3(l.x, l.y, l.z - _wagons[i].mid);
        Vector3 ToWorldRail(Vector3 l)
        {
            int i = WagonAt(l.z); var w = _wagons[i]; float z = l.z - w.mid; var p = InRail(i, l);
            int o = z > 0 ? i - 1 : i + 1; if (Mathf.Abs(z) > w.k.len / 2 - 0.5f && o >= 0 && o < _wagons.Count) p = Vector3.Lerp(p, InRail(o, l), Mathf.Clamp01((Mathf.Abs(z) - w.k.len / 2 + 0.5f) / 1.0f));
            return p;
        }
        Vector3 ToLocalRail(Vector3 world)
        {
            var best = Vector3.zero; float bd = 1e9f;
            foreach (var w in _wagons) { var l = Quaternion.Inverse(w.rot) * (world - w.at); float d = Mathf.Max(0, Mathf.Abs(l.z) - w.k.len / 2) + l.sqrMagnitude * 1e-5f; if (d < bd) { bd = d; best = new Vector3(l.x, l.y, l.z + w.mid); } }
            return best;
        }
        float TurnAtRail(Vector3 l)
        {
            int i = WagonAt(l.z); var w = _wagons[i]; float z = l.z - w.mid, y = w.rot.eulerAngles.y;
            int o = z > 0 ? i - 1 : i + 1; if (Mathf.Abs(z) > w.k.len / 2 - 0.5f && o >= 0 && o < _wagons.Count) y = Mathf.LerpAngle(y, _wagons[o].rot.eulerAngles.y, Mathf.Clamp01((Mathf.Abs(z) - w.k.len / 2 + 0.5f) / 1.0f)); return y;
        }

        void StandRail(float dt)
        {
            Feel(_wagons[0].rot.eulerAngles.y, dt); foreach (var w in _wagons)
            {
                float s = _s + w.mid, f = w.turned ? -w.k.rear : w.k.front, r = w.turned ? -w.k.front : w.k.rear; Vector3 a = route.At(s + f), b = route.At(s + r), dir = (a - b).normalized;
                w.rot = Quaternion.LookRotation(dir, Vector3.up); w.at = a - dir * f; w.up = w.rot * Vector3.up;
                // (the steam train's coaches lean outward in a bend, the engine less; the quick one is made to lean into it)
                w.body.Step(w.rot.eulerAngles.y, _v, _acc, s, Steam ? 0.7f : -0.7f, !Steam ? 1.8f : w.k.cab ? 0.4f : 0.9f, Steam ? 0.8f : 0.7f, dt, _doors, out float roll, out float nose); w.rot *= Quaternion.Euler(-nose, 0, roll); w.t.SetPositionAndRotation(w.at, w.rot);
            }
            int m = WagonAt(0); transform.position = InRail(m, Vector3.zero); transform.rotation = _wagons[m].rot;
            // (the wagons are its children: put them back where they stand after it moved)
            foreach (var w in _wagons) w.t.SetPositionAndRotation(w.at, w.rot);
        }

        bool MeInCab() { var me = Radio.LocalPlayer(); return Steam && me != null && ToLocalRail(me.transform.position).y > World.Rail.Platform + 0.15f; }
        bool DoorOpen(float z, bool cab) => cab ? Mathf.Abs(_v) < 0.3f : _doors > 0.75f;
        Vector3 WalkableRail(Vector3 p, bool me)
        {
            float best = 1e9f; var q = p;
            void Try(float x0, float x1, float z0, float z1, float y) { float cx = Mathf.Clamp(p.x, x0, x1), cz = Mathf.Clamp(p.z, z0, z1), d = (cx - p.x) * (cx - p.x) + (cz - p.z) * (cz - p.z); if (d < best) { best = d; q = new Vector3(cx, y, cz); } }
            // (where one is now decides which floor: the cab's is apart from the coaches')
            foreach (var a in _walk) if (Mathf.Abs(a.y - p.y) < 0.9f || _walk.Count == 1) Try(a.x0, a.x1, a.z0, a.z1, a.y);
            foreach (var (z, y, cab) in _doorAt) if (DoorOpen(z, cab) && Mathf.Abs(y - p.y) < 0.9f) Try(-1.98f, cab ? -0.7f : -1.0f, z - 0.36f, z + 0.36f, y);
            return q;
        }
        (float z, float y) DoorNear(Vector3 l) { float best = 1e9f; (float, float) at = (0, floor); foreach (var (z, y, cab) in _doorAt) { float d = Mathf.Abs(z - l.z) + (Mathf.Abs(y - l.y) > 0.9f ? 1000 : 0); if (d < best) { best = d; at = (z, y); } } return at; }
        Vector3 EnterRail(Vector3 l) { float best = 1e9f; var to = Vector3.zero; foreach (var (z, y, cab) in _doorAt) { float d = Mathf.Abs(z - l.z); if (d < best) { best = d; to = new Vector3(cab ? -0.5f : -0.85f, y, z); } } return to; }
        bool WalkedOutRail(Vector3 l) { if (l.x >= -World.Rail.Edge - 0.02f) return false; foreach (var (z, y, cab) in _doorAt) if (Mathf.Abs(z - l.z) < 0.6f && DoorOpen(z, cab)) return true; return false; }
        /// <summary>The spot on the platform before the nearest door.</summary>
        public Vector3 DoorOutRail(Vector3 local) { var (z, y) = DoorNear(local); return ToWorldRail(new Vector3(-2.3f, World.Rail.Platform, z)); }
        /// <summary>Where along it one of its passengers' doors is (whichever number: round and round).</summary>
        public float DoorZ(int n) { var l = _doorAt.Where(d => !d.cab).ToList(); return l.Count == 0 ? 0 : l[((n % l.Count) + l.Count) % l.Count].z; }
        /// <summary>How far to the side its aisle is at a spot of its length: in the middle, but along the windows past compartments.</summary>
        public float AisleAt(float z) { var w = _wagons[WagonAt(z)]; float l = z - w.mid; return w.k.id == "valeyard_coach_compartment" && Mathf.Abs(l) < 8.75f ? (w.turned ? -0.9f : 0.9f) : 0; }
        Vector3? OffRail(Vector3 local)
        {
            var (z, y) = DoorNear(local); bool cab = Mathf.Abs(y - World.Rail.Platform) > 0.1f; if (!DoorOpen(z, cab)) return null; var w = DoorOutRail(local); return Ground(w + Vector3.up * 1.2f, 3.2f, out var g) ? g + Vector3.up * 0.04f : w;
        }

        internal float Long => _half;
        const float KeepOff = 150f;
        /// <summary>How far ahead of it the next train on its track is (from the front of this one to the end of that).</summary>
        public float Gap { get { float g = 1e9f; foreach (var o in All) if (o != this && o.route == route) g = Mathf.Min(g, Mathf.Repeat(o._s - _s, route.length) - _half - o._half); return g; } }
        bool InWayRail(int dir, out bool person)
        {
            person = false; float stop = _v * _v / (Steam ? 2.4f : 6f) + 3f, far = stop + _half * 2 + 20f;
            // (the next train on its own track: never nearer behind it than KeepOff and what it takes to stop)
            foreach (var o in All) { if (o == this || o.route != route) continue; float d = Mathf.Repeat((o._s - _s) * dir, route.length); if (d > 0.01f && d < _half + o._half + KeepOff + stop) return true; }
            if (!Steam) return false;
            bool Near(Vector3 p) { if ((p - transform.position).sqrMagnitude > far * far) return false; for (float k = _half + 0.3f; k < _half + 3f + stop; k += 1.5f) { var q = route.At(_s + k * dir) - p; if (Mathf.Abs(q.y) < 2.2f && q.x * q.x + q.z * q.z < 2.6f) return true; } return false; }
            var me = Radio.LocalPlayer(); if (me != null && me.Aboard == null && Near(me.transform.position)) return person = true;
            var net = NetGame.Instance; if (net != null) foreach (var o in net.Others) if (o != null && o.aboard == null && Near(o.transform.position)) return person = true; return false;
        }

        // ------------------------------------------------------------------ its doors, who walks in

        void DoorsRail(float dt)
        {
            int here = _at >= 0 ? _at : _driven && Mathf.Abs(_v) < 0.02f ? route.StopHere(_s, 2.5f) : -1; float want = 0;
            if (here >= 0) want = _driven ? 1 : _left > DoorsShut + 1.5f || _blocked ? 1 : 0;
            if (want == 0 && _doors > 0.02f && InDoorwayRail()) want = 1;
            _doors = Mathf.MoveTowards(_doors, want, dt / (Steam ? 1.6f : want > _doors ? DoorsOpen : DoorsShut));
            if (!Steam) { if (_doors > 0 && _doorsWas <= 0 && _doorsWas > -1) Say("chime", 0.5f, 1.12f); else if (_doors < 1 && _doorsWas >= 1) Say("ding", 0.45f, 0.9f); }
            if (_doors != _doorsWas && _shown) { float e = _doors * _doors * (3 - 2 * _doors); foreach (var w in _wagons) foreach (var (t, rest, axis, open) in w.doors) if (t != null) { if (axis == Vector3.zero) t.localPosition = _slideRest[t] + t.parent.InverseTransformVector(w.t.forward * open * e - w.t.right * 0.075f * Mathf.Clamp01(e * 5f)); else t.localRotation = rest * Quaternion.AngleAxis(open * e, axis); } }
            _doorsWas = _doors;
        }
        readonly Dictionary<Transform, Vector3> _slideRest = new Dictionary<Transform, Vector3>();
        bool InDoorwayRail()
        {
            bool At(Vector3 w) { if ((w - transform.position).sqrMagnitude > 4900) return false; var l = ToLocalRail(w); if (l.x > -1.02f || l.x < -1.8f) return false; foreach (var (z, y, cab) in _doorAt) if (!cab && Mathf.Abs(z - l.z) < 0.5f && Mathf.Abs(l.y - y) < 1.2f) return true; return false; }
            var me = Radio.LocalPlayer(); if (me != null && At(me.transform.position)) return true; var net = NetGame.Instance; if (net != null) foreach (var o in net.Others) if (o != null && At(o.transform.position)) return true; return false;
        }
        void WalkInRail()
        {
            var me = Radio.LocalPlayer(); if (me == null || me.Aboard != null || me.Down || (me.transform.position - transform.position).sqrMagnitude > (_half + 12) * (_half + 12)) return; var l = ToLocalRail(me.transform.position);
            foreach (var (z, y, cab) in _doorAt) if (DoorOpen(z, cab) && Mathf.Abs(z - l.z) < 0.5f && Mathf.Abs(l.y - y) < 0.7f && l.x > -1.5f && l.x < 1.3f) { me.WalkAboard(this, new Vector3(l.x, y, l.z)); return; }
        }

        // ------------------------------------------------------------------ what is seen of it

        static readonly Dictionary<string, Material> _paints = new Dictionary<string, Material>(); static Shader _painted, _glassy;
        internal static Material Paint(string name, JObject file)
        {
            if (_paints.TryGetValue(name, out var m) && m != null) return m;
            if (_painted == null) { var p = StreetBuilder.Prefab("street_bench"); var r = p != null ? p.GetComponentInChildren<Renderer>() : null; _painted = r != null ? r.sharedMaterial.shader : Shader.Find("Together/Painted"); _glassy = Shader.Find("Together/Glass"); }
            var q = file != null ? file["materials"]?[name] : null; Color c = Color.gray; if (q != null) ColorUtility.TryParseHtmlString((string)q["color"], out c); float glow = q != null ? (float?)q["glow"] ?? 0 : 0;
            bool glass = name.Contains("glass") && !name.Contains("frost");
            if (glass && _glassy != null) { m = new Material(_glassy) { name = name }; m.SetColor("_Tint", new Color(c.r, c.g, c.b, Mathf.Min((float?)q?["alpha"] ?? 0.06f, 0.1f))); m.SetFloat("_Plain", 1); m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent; }
            else
            {
                m = new Material(_painted) { name = name }; m.SetColor("_BaseColor", c); m.SetFloat("_Paint", 0.03f);
                bool wood = name.Contains("wood") || name.Contains("oak"), cloth = name.Contains("moquette") || name.Contains("carpet") || name.Contains("linen") || name.Contains("fabric") || name.Contains("seat");
                m.SetFloat("_Pattern", wood ? 5 : cloth ? 3 : 0); m.SetFloat("_PatternScale", cloth ? 1f : 0.14f); m.SetFloat("_PatternStrength", wood ? 0.8f : 1f); if (cloth) m.SetFloat("_PaintScale", 5f);
                if (glow > 0) { var e = c.linear * Mathf.Min(1.2f, glow * 0.4f); m.SetColor("_EmissionColor", new Color(e.r, e.g, e.b, 1)); m.EnableKeyword("_EMISSION"); }
            }
            m.enableInstancing = true; return _paints[name] = m;
        }
        internal static string Plain(string n) { int k = n.IndexOf(" (", System.StringComparison.Ordinal); if (k > 0) n = n.Substring(0, k); k = n.LastIndexOf('.'); if (k > 0 && k >= n.Length - 4 && n.Substring(k + 1).All(char.IsDigit)) n = n.Substring(0, k); return n; }

        void ShowRail()
        {
            var eye = Drone.Eye; float d = (eye - transform.position).magnitude; bool on = !Town.Blind && d < (_shown ? 2300f : 2000f);
            if (on != _shown) { _shown = on; _doorsWas = -1; if (!on) foreach (var w in _wagons) if (w.go != null) w.go.SetActive(false); _dressing = 0; }
            // (one vehicle a frame is brought in, the nearest end first)
            if (on && _dressing < _wagons.Count) { var w = _wagons[_dressing++]; if (w.go == null) DressRail(w); if (w.go != null) w.go.SetActive(true); }
        }
        static bool _noTrain;
        /// <summary>A model of the railway's kits, put up the way its maker measured it: +z along the track, +x to the right. (Unity turns every model
        /// that comes from the modeling tool half round about the upright; the marks and solid boxes written beside it are not turned.)</summary>
        public static GameObject Model(GameObject p, Transform under) { var go = Object.Instantiate(p, under); go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.Euler(0, 180, 0) * p.transform.localRotation; return go; }
        void DressRail(Wagon w)
        {
            var p = Resources.Load<GameObject>("Trains/" + w.k.id); if (p == null) { if (!_noTrain) { _noTrain = true; Debug.LogWarning("[Rail] no model of " + w.k.id); } return; }
            var file = FileOf(w.k.id); var go = Model(p, w.t); go.name = w.k.id; if (w.turned) go.transform.localRotation = Quaternion.Euler(0, 180, 0) * go.transform.localRotation; w.go = go;
            foreach (var c in go.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            foreach (var r in go.GetComponentsInChildren<Renderer>()) { var ms = r.sharedMaterials; for (int i = 0; i < ms.Length; i++) ms[i] = Paint(ms[i] != null ? Plain(ms[i].name) : "valeyard_black", file); r.sharedMaterials = ms; }
            // what one bumps into: the boxes its maker measured (walls, floor, roof, seats)
            if (file != null && file["colliders"] is JArray boxes)
            {
                var solid = new GameObject("solid").transform; solid.SetParent(w.t, false); if (w.turned) solid.localRotation = Quaternion.Euler(0, 180, 0); solid.SetParent(go.transform, true);
                foreach (var b in boxes) { var c = solid.gameObject.AddComponent<BoxCollider>(); float x0 = (float)b[0], y0 = (float)b[1], z0 = (float)b[2], x1 = (float)b[3], y1 = (float)b[4], z1 = (float)b[5]; c.center = new Vector3((x0 + x1) / 2, (z0 + z1) / 2, (y0 + y1) / 2); c.size = new Vector3(Mathf.Abs(x1 - x0), Mathf.Abs(z1 - z0), Mathf.Abs(y1 - y0)); }
            }
            string left = w.turned ? "_R" : "_L";
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name; var inW = w.t.InverseTransformPoint(t.position); var rotW = Quaternion.Inverse(w.t.rotation) * t.rotation;
                if (n.StartsWith("wheel_")) { float r = n.Contains("driver") ? 0.914f : n.Contains("tender") ? 0.648f : w.k.wheel; if (inW.y > 0.2f) r = inW.y; w.wheels.Add((t, t.localRotation, Quaternion.Inverse(t.rotation) * w.t.right, r)); }
                else if (n.StartsWith("bogie_")) w.bogies.Add((t, rotW, inW.z));
                else if (n.StartsWith("door_") && n.EndsWith(left) && !n.Contains("end") && !n.Contains("lav"))
                {
                    if (Steam) { bool front = n.Contains("front"); w.doors.Add((t, t.localRotation, Quaternion.Inverse(t.rotation) * w.t.up, front ? 92f : -92f)); }
                    else { _slideRest[t] = t.localPosition; bool car = w.k.id == "bullet_car"; float modelWay = car ? (n.Contains("front") ? -1f : 1f) : 1f; w.doors.Add((t, Quaternion.identity, Vector3.zero, modelWay * (w.turned ? -1f : 1f))); }
                }
                else if (Steam && n.StartsWith("door_end_")) w.ends.Add(new EndDoor { t = t, rest = t.localRotation, axis = Quaternion.Inverse(t.rotation) * w.t.up, open = n.Contains("front") ? 90f : -90f, z = w.mid + inW.z });      // (the doors between the coaches: shut until somebody walks through)
                else if (!Steam && (n.StartsWith("door_end_") || n.StartsWith("slide_door_") || n.StartsWith("door_cab"))) t.position += w.t.right * (w.turned ? -0.8f : 0.8f);
                else if (n.StartsWith("slide_door_") && Steam)
                {
                    // (the doors inside stand open: the saloon's to one side, a compartment's two leaves apart)
                    float by = n.EndsWith("_A") ? -0.42f : n.EndsWith("_B") ? 0.42f : 0; if (by != 0) t.position += w.t.forward * by; else t.position += w.t.right * 0.8f;
                }
                else if (n.StartsWith("rod_") || n.StartsWith("crosshead") || n.StartsWith("valve_")) w.parts[n] = (t, inW, rotW);
            }
            var far = Resources.Load<GameObject>("Trains/" + w.k.id + "_mid");
            if (far != null)
            {
                var a = go.GetComponentsInChildren<Renderer>(); var g = Object.Instantiate(far, go.transform); g.name = "far"; g.transform.localPosition = Vector3.zero; g.transform.localRotation = p.transform.localRotation; g.transform.rotation = go.transform.rotation;
                foreach (var c in g.GetComponentsInChildren<Collider>()) Object.Destroy(c); foreach (var r in g.GetComponentsInChildren<Renderer>()) { var ms = r.sharedMaterials; for (int i = 0; i < ms.Length; i++) ms[i] = Paint(ms[i] != null ? Plain(ms[i].name) : "valeyard_black", file); r.sharedMaterials = ms; }
                var lod = go.AddComponent<LODGroup>(); lod.SetLODs(new[] { new LOD(0.16f, a), new LOD(0.002f, g.GetComponentsInChildren<Renderer>()) }); lod.RecalculateBounds();
            }
            if (w.k.walk.Length > 0) { w.lamp = new GameObject("lamp light").AddComponent<Light>(); w.lamp.transform.SetParent(w.t, false); w.lamp.transform.localPosition = new Vector3(0, w.k.floor + 1.9f, w.k.cab ? -5f : 0); w.lamp.type = LightType.Point; w.lamp.range = w.k.cab ? 4f : 11f; w.lamp.intensity = w.k.cab ? 1.6f : 2.2f; w.lamp.color = w.k.cab ? new Color(1f, 0.62f, 0.32f) : new Color(1f, 0.84f, 0.62f); w.lamp.shadows = LightShadows.None; w.lamp.enabled = false; }
            _doorsWas = -1;
        }

        // The engine's motion (Art/trains/valeyard.py, motion()): every pin of one side for a crank angle, as (forward, up) in the engine's own space.
        const float YDrv = -1.512f, RDrv = 0.914f, Crank = 0.356f, RodL = 3.353f, Ecc = 0.125f, Tf = 1.10f, Tu = 1.50f, LEcc = 2.57344f, Arm = 0.5f, Die = 0.13f, ZU = 0.60f, ZS = 1.42f, LevUp = 0.08f, LevLow = 0.82f, RadiusRod = 0.98f, Union = 0.24f;
        struct Gear { public Vector2 C, E, H, K, D, S, P, Q, U; public float psi, al; }
        static Gear Motion(float phiDeg)
        {
            float p = phiDeg * Mathf.Deg2Rad; var g = new Gear();
            g.C = new Vector2(YDrv + Crank * Mathf.Cos(p), RDrv + Crank * Mathf.Sin(p)); g.E = new Vector2(YDrv + Ecc * Mathf.Cos(p + Mathf.PI / 2), RDrv + Ecc * Mathf.Sin(p + Mathf.PI / 2));
            g.H = new Vector2(g.C.x + Mathf.Sqrt(RodL * RodL - (g.C.y - RDrv) * (g.C.y - RDrv)), RDrv);
            float dy = Tf - g.E.x, dz = Tu - g.E.y, d = Mathf.Sqrt(dy * dy + dz * dz), armk = Mathf.Sqrt(0.04f * 0.04f + Arm * Arm), a = (LEcc * LEcc - armk * armk + d * d) / (2 * d), h = Mathf.Sqrt(Mathf.Max(0, LEcc * LEcc - a * a));
            g.K = new Vector2(g.E.x + a * dy / d + h * dz / d, g.E.y + a * dz / d - h * dy / d);
            g.psi = Mathf.Atan2(g.K.x - Tf, -(g.K.y - Tu)) - Mathf.Atan2(-0.04f, Arm); g.D = new Vector2(Tf + Die * Mathf.Sin(g.psi), Tu - Die * Mathf.Cos(g.psi)); g.U = new Vector2(g.H.x, ZU);
            float al = 0, S = 0;
            for (int i = 0; i < 40; i++)
            {
                float pz = ZS + LevUp * Mathf.Cos(al); S = g.D.x + Mathf.Sqrt(Mathf.Max(0, RadiusRod * RadiusRod - (pz - g.D.y) * (pz - g.D.y))) - LevUp * Mathf.Sin(al);
                float qz = ZS - LevLow * Mathf.Cos(al), qy = g.U.x + Mathf.Sqrt(Mathf.Max(0, Union * Union - (qz - ZU) * (qz - ZU))); al = 0.5f * al + 0.5f * Mathf.Asin(Mathf.Clamp((S - qy) / LevLow, -1, 1));
            }
            g.al = al; g.S = new Vector2(S, ZS); g.P = new Vector2(S + LevUp * Mathf.Sin(al), ZS + LevUp * Mathf.Cos(al)); g.Q = new Vector2(S - LevLow * Mathf.Sin(al), ZS - LevLow * Mathf.Cos(al)); return g;
        }
        static readonly Gear[] _rest = { Motion(0), Motion(90) };
        static float Aim(Vector2 from, Vector2 to) => Mathf.Atan2(to.y - from.y, to.x - from.x) * Mathf.Rad2Deg;

        void MoveParts(float dt)
        {
            float ds = Mathf.Repeat(_s - _sWas + route.length / 2, route.length) - route.length / 2; _sWas = _s; if (!_rollSet || Mathf.Abs(ds) > 40f) { ds = 0; _rollSet = true; } _roll += ds;
            foreach (var w in _wagons)
            {
                if (w.go == null || !w.go.activeSelf) continue;
                foreach (var (t, rest, z) in w.bogies) { float s = _s + w.mid + z; var tan = (route.At(s + 1.2f) - route.At(s - 1.2f)).normalized; t.rotation = Quaternion.LookRotation(tan, w.up) * rest; }
                foreach (var (t, rest, axis, r) in w.wheels) t.localRotation = rest * Quaternion.AngleAxis((float)(_roll / r % (2 * System.Math.PI)) * Mathf.Rad2Deg, axis);
                if (w.parts.Count == 0) continue;
                for (int side = 0; side < 2; side++)
                {
                    string sfx = side == 0 ? "_R" : "_L"; var r0 = _rest[side]; var g = Motion((side == 0 ? 0 : 90) - (float)(_roll / RDrv % (2 * System.Math.PI)) * Mathf.Rad2Deg);
                    void Put(string name, Vector2 was, Vector2 now, float turn)
                    {
                        if (!w.parts.TryGetValue(name + sfx, out var q) || q.t == null) return;
                        q.t.SetPositionAndRotation(w.t.TransformPoint(q.pos + new Vector3(0, now.y - was.y, now.x - was.x)), w.t.rotation * Quaternion.AngleAxis(-turn, Vector3.right) * q.rot);
                    }
                    Put("rod_coupling", r0.C, g.C, 0); Put("rod_connecting", r0.C, g.C, Aim(g.C, g.H) - Aim(r0.C, r0.H)); Put("crosshead", r0.H, g.H, 0);
                    Put("valve_eccentric_rod", r0.E, g.E, Aim(g.E, g.K) - Aim(r0.E, r0.K)); Put("valve_link", Vector2.zero, Vector2.zero, (g.psi - r0.psi) * Mathf.Rad2Deg);
                    Put("valve_radius_rod", r0.D, g.D, Aim(g.D, g.P) - Aim(r0.D, r0.P)); Put("valve_union_link", r0.U, g.U, Aim(g.U, g.Q) - Aim(r0.U, r0.Q));
                    Put("valve_combination_lever", r0.S, g.S, -(g.al - r0.al) * Mathf.Rad2Deg); Put("valve_spindle", r0.S, g.S, 0);
                }
            }
        }

        /// <summary>For a test: how far the doors between the coaches stand open (0 to 1), and where along the train each is.</summary>
        public List<(float z, float open)> EndDoors() { var l = new List<(float, float)>(); foreach (var w in _wagons) foreach (var e in w.ends) l.Add((e.z, e.at)); return l; }
        readonly Dictionary<int, float> _walkers = new Dictionary<int, float>(); readonly List<(float z, float v)> _by = new List<(float, float)>();
        /// <summary>The doors between the coaches: open for whoever comes up to one along the train, shut again a moment after nobody is in it.</summary>
        void EndsRail(float dt)
        {
            if (!Steam || !_shown || dt <= 0 || (Drone.Eye - transform.position).sqrMagnitude > (_half + 60) * (_half + 60)) return; _by.Clear();
            void By(int id, Vector3 at)
            {
                if ((at - transform.position).sqrMagnitude > (_half + 8) * (_half + 8)) return; var l = ToLocalRail(at); if (Mathf.Abs(l.x) > 0.75f || l.y < World.Rail.Platform - 0.5f || l.y > World.Rail.Platform + 1.2f) { _walkers.Remove(id); return; }
                float v = _walkers.TryGetValue(id, out float z) ? (l.z - z) / dt : 0; _walkers[id] = l.z; _by.Add((l.z, Mathf.Abs(v) > 8f ? 0 : v));
            }
            var me = Radio.LocalPlayer(); if (me != null) By(-1, me.transform.position); var net = NetGame.Instance; if (net != null) foreach (var o in net.Others) if (o != null) By(o.GetInstanceID(), o.transform.position);
            foreach (var n in Npc.All) if (n != null && (n.transform.position - transform.position).sqrMagnitude < (_half + 8) * (_half + 8)) By(n.GetInstanceID(), n.transform.position);
            foreach (var w in _wagons) foreach (var e in w.ends)
            {
                if (e.t == null) continue; bool want = false; foreach (var (z, v) in _by) { float d = e.z - z; if (Mathf.Abs(d) < 0.5f || Mathf.Abs(d) < 1.9f && v * d > 0.05f || e.at > 0 && Mathf.Abs(d) < 0.95f && Mathf.Abs(v) > 0.05f) { want = true; break; } }
                e.held = want ? 0.35f : e.held - dt; e.at = Mathf.MoveTowards(e.at, e.held > 0 ? 1 : 0, dt / (e.held > 0 ? 0.32f : 0.75f));
                if (e.at != e.was) { e.was = e.at; e.t.localRotation = e.rest * Quaternion.AngleAxis(e.open * e.at * e.at * (3 - 2 * e.at), e.axis); }
            }
        }

        void UpdateRail(float dt)
        {
            ShowRail(); DoorsRail(dt); EndsRail(dt); WalkInRail();
            if (_shown) { MoveParts(dt); var eye = Drone.Eye; bool lit = Shader.GetGlobalFloat("_TgTownLit") > 0.05f; foreach (var w in _wagons) if (w.lamp != null) { bool on = lit && (w.lamp.transform.position - eye).sqrMagnitude < 40 * 40; if (w.lamp.enabled != on) w.lamp.enabled = on; } }
        }
        /// <summary>For a test: how many vehicles, how long, how many seats, and (once drawn) how many of its moving parts were found.</summary>
        public string RailCensus() => $"{_wagons.Count} vehicles, {_half * 2:0.0} m, {spots.Count(s => s.seat)} seats, {_doorAt.Count} doors, {_walk.Count} places to walk; drawn {_wagons.Count(w => w.go != null)}: {_wagons.Sum(w => w.wheels.Count)} wheels, {_wagons.Sum(w => w.bogies.Count)} bogies, {_wagons.Sum(w => w.doors.Count)} door leaves, {_wagons.Sum(w => w.parts.Count)} rods";
    }
}
