using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Games
{
    /// <summary>
    /// A smoke machine (a party fogger) that stands on the floor or a shelf. While it's on, thick white fog pours out of
    /// its nozzle, then sinks and rolls along the floor, spreading round furniture and stopping at the walls before it
    /// thins away. Its room fills with a thin haze, which is what makes the disco ball's beams and the laser machine's
    /// beams show up properly in the air. The haze clears slowly once the fog stops. With the timer it fogs in bursts
    /// (a few seconds every so often), as real party foggers do. The host switches it and sets it up (E, or the phone's
    /// Smart home app); every game draws the same fog itself.
    /// </summary>
    public class SmokeMachine : MonoBehaviour, IUsable
    {
        public class Settings
        {
            public bool on;
            public float output = 0.7f;      // how much fog: 0.1 a wisp .. 1 a lot
            public float haze = 0.6f;        // how thick its room's haze can get: 0 none .. 1 thick
            public bool timer;               // in bursts rather than all the time
            public float every = 30f;        // seconds from one burst to the next (10..120)
            public float burst = 6f;         // seconds each burst lasts (2..15)

            public JObject ToJson() => new JObject { ["on"] = on, ["output"] = output, ["haze"] = haze, ["timer"] = timer, ["every"] = every, ["burst"] = burst };

            public static Settings From(JToken t)
            {
                var s = new Settings();
                if (t is JObject o) s.Patch(o);
                return s;
            }

            public void Patch(JObject o)
            {
                if (o["on"] != null) on = (bool)o["on"];
                if (o["output"] != null) output = Mathf.Clamp((float)o["output"], 0.1f, 1f);
                if (o["haze"] != null) haze = Mathf.Clamp01((float)o["haze"]);
                if (o["timer"] != null) timer = (bool)o["timer"];
                if (o["every"] != null) every = Mathf.Clamp((float)o["every"], 10f, 120f);
                if (o["burst"] != null) burst = Mathf.Clamp((float)o["burst"], 2f, 15f);
            }
        }

        public static readonly List<SmokeMachine> All = new List<SmokeMachine>();
        public static readonly Dictionary<string, Settings> States = new Dictionary<string, Settings>();

        // the nozzle's mouth, as parts of the model's box (across, up, back to front), from its "nozzle" mark
        static readonly Vector3 NozzleMark = new Vector3(1f - 0.266f, 0.373f, 1f);

        Placed _placed;
        Bounds _local;
        float _onSince, _puffUntil = -1;
        bool _wasOn;
        public string Key => _placed != null ? _placed.key : null;
        public Settings S
        {
            get
            {
                var k = Key ?? "";
                if (!States.TryGetValue(k, out var s)) States[k] = s = new Settings();
                return s;
            }
        }
        public bool On => S.on;

        /// <summary>Pouring fog out right now (on and not between bursts, or puffing because the host pressed Puff).</summary>
        public bool Fogging
        {
            get
            {
                if (Time.time < _puffUntil) return true;
                var s = S;
                if (!s.on) return false;
                if (!s.timer) return true;
                return (Time.time - _onSince) % s.every < s.burst;
            }
        }

        void Awake()
        {
            _placed = GetComponent<Placed>();
            All.Add(this);
            _local = Tool.LocalBounds(transform);
        }

        void OnDestroy()
        {
            All.Remove(this);
            if (_mesh != null) Destroy(_mesh);
        }

        Vector3 NozzleLocal => new Vector3(Mathf.Lerp(_local.min.x, _local.max.x, NozzleMark.x), Mathf.Lerp(_local.min.y, _local.max.y, NozzleMark.y), Mathf.Lerp(_local.min.z, _local.max.z, NozzleMark.z));
        public Vector3 Nozzle => transform.TransformPoint(NozzleLocal);

        // ------------------------------------------------------------------ switching it and setting it up (the host)

        static bool IAmHost
        {
            get { var net = NetGame.Instance; return net == null || !net.InRoom || net.IsHost; }
        }

        public void Use(FirstPersonController by)
        {
            if (!IAmHost) { GamesHub.Hint("Only the host can switch the smoke machine", 2.5f); return; }
            Change(Key, new JObject { ["on"] = !On });
        }

        /// <summary>The host changes a machine's settings (anything left out stays), or makes it puff once ("puff": true).</summary>
        public static bool Change(string key, JObject patch)
        {
            if (!IAmHost || string.IsNullOrEmpty(key)) return false;
            if (!States.TryGetValue(key, out var s)) States[key] = s = new Settings();
            bool puff = patch["puff"] != null && (bool)patch["puff"];
            s.Patch(patch);
            foreach (var m in All) if (m.Key == key) { m.Refresh(); if (puff) m.Puff(); }
            var net = NetGame.Instance;
            var msg = new JObject { ["k"] = key, ["s"] = s.ToJson() };
            if (puff) msg["puff"] = true;
            if (net != null && net.InRoom) net.SendEnvelope(NetGame.Everyone, "smoke", msg.ToString(Newtonsoft.Json.Formatting.None));
            GamesHub.SaveSoon();
            Debug.Log($"[Games] smoke machine {key}: {s.ToJson().ToString(Newtonsoft.Json.Formatting.None)}{(puff ? " (puff)" : "")}");
            return true;
        }

        /// <summary>The host's word on a machine.</summary>
        public static void Heard(string key, JToken settings, bool puff)
        {
            States[key] = Settings.From(settings);
            foreach (var m in All) if (m.Key == key) { m.Refresh(); if (puff) m.Puff(); }
        }

        public static void RefreshAll() { foreach (var m in All) m.Refresh(); }

        void Puff() => _puffUntil = Time.time + Mathf.Max(3f, S.burst);

        void Refresh()
        {
            if (S.on && !_wasOn) _onSince = Time.time;      // a timer starts with a burst
            _wasOn = S.on;
            Together.Phone.PhoneHub.Instance?.Changed();
        }

        // ------------------------------------------------------------------ the fog

        struct Puffy { public Vector3 pos, vel; public float age, life, size0, size1, seed, ground, groundAt; public bool landed; }
        const int MaxPuffs = 280;
        readonly List<Puffy> _puffs = new List<Puffy>();
        float _owed;
        Mesh _mesh;
        static Material _mat;
        static readonly System.Random Rng = new System.Random(5);
        static float R() => (float)Rng.NextDouble();

        /// <summary>The soft-puff material, for anything else that smokes or steams (a hot pan).</summary>
        public static Material SmokeMaterial() => Mat();

        static Material Mat()
        {
            if (_mat != null) return _mat;
            var sh = Resources.Load<Shader>("Shaders/Smoke") ?? Shader.Find("Together/Smoke");
            if (sh == null) { Debug.LogWarning("[Games] the smoke shader isn't in the build"); return null; }
            return _mat = new Material(sh) { name = "Smoke" };
        }

        void Update()
        {
            using var tookHere = Hitches.Took("games");
            if (S.on != _wasOn) Refresh();
            if (NetGame.Headless) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (Fogging)
            {
                _owed += dt * Mathf.Lerp(8f, 30f, S.output);
                while (_owed >= 1f && _puffs.Count < MaxPuffs) { _owed -= 1f; Spawn(); }
                if (_owed > 1f) _owed = 1f;
            }
            Fly(dt);
            Draw();
        }

        void Spawn()
        {
            var fwd = transform.forward;
            var p = Nozzle + fwd * 0.02f + UnityEngine.Random.insideUnitSphere * 0.02f;
            var v = (fwd * Mathf.Lerp(1.6f, 2.6f, R()) + transform.right * (R() - 0.5f) * 0.5f + Vector3.up * (R() - 0.3f) * 0.25f) * Mathf.Lerp(0.75f, 1.1f, S.output);
            _puffs.Add(new Puffy
            {
                pos = p, vel = v, age = 0, life = Mathf.Lerp(9f, 15f, R()), size0 = 0.07f, size1 = Mathf.Lerp(0.55f, 1.15f, R()),
                seed = R() * 10f, ground = GroundBelow(p), groundAt = 0,
            });
        }

        float GroundBelow(Vector3 p)
        {
            if (Physics.Raycast(p, Vector3.down, out var hit, 6f, ~0, QueryTriggerInteraction.Ignore) && !hit.collider.transform.IsChildOf(transform) && hit.collider.GetComponent<CharacterController>() == null)
                return hit.point.y;
            var room = HousePlan.At(p);
            return room != null ? room.Floor : p.y - 1f;
        }

        void Fly(float dt)
        {
            for (int i = _puffs.Count - 1; i >= 0; i--)
            {
                var f = _puffs[i];
                f.age += dt;
                if (f.age >= f.life) { _puffs.RemoveAt(i); continue; }
                float k = f.age / f.life;
                float size = Mathf.Lerp(f.size0, f.size1, 1f - (1f - k) * (1f - k));
                // where the floor is under it now (it may have rolled off a shelf)
                f.groundAt -= dt;
                if (f.groundAt <= 0) { f.groundAt = 0.5f + R() * 0.3f; f.ground = GroundBelow(f.pos + Vector3.up * 0.3f); }
                // the jet slows, then the cold fog sinks and hugs the floor, spreading slowly
                f.vel *= Mathf.Exp(-dt * (f.landed ? 0.35f : 1.1f));
                float rest = f.ground + size * 0.28f;
                if (f.pos.y > rest + 0.01f) f.vel.y = Mathf.Max(f.vel.y - 0.55f * dt, -0.45f);
                else
                {
                    f.landed = true;
                    f.pos.y = Mathf.Lerp(f.pos.y, rest, dt * 3f);
                    if (f.vel.y < 0) f.vel.y = 0;
                    var flat = new Vector3(f.vel.x, 0, f.vel.z);
                    if (flat.magnitude < 0.12f) f.vel += (flat.sqrMagnitude > 1e-6f ? flat.normalized : new Vector3(R() - 0.5f, 0, R() - 0.5f).normalized) * 0.05f * dt * 10f;
                }
                // walls and furniture stop it (staggered: each puff looks ahead every few frames)
                var step = f.vel * dt;
                if (((i + Time.frameCount) & 3) == 0)
                {
                    var flatV = new Vector3(f.vel.x, 0, f.vel.z);
                    float look = flatV.magnitude * dt * 4f + size * 0.3f;
                    if (flatV.sqrMagnitude > 1e-4f && Physics.Raycast(f.pos, flatV.normalized, out var hit, look, ~0, QueryTriggerInteraction.Ignore) && !hit.collider.transform.IsChildOf(transform) && hit.collider.GetComponent<CharacterController>() == null)
                    {
                        var n = hit.normal; n.y = 0;
                        if (n.sqrMagnitude > 1e-4f)
                        {
                            n.Normalize();
                            float into = Vector3.Dot(f.vel, n);
                            if (into < 0) f.vel -= n * into * 1.3f;      // slides along it, turned aside
                            f.vel += Vector3.Cross(Vector3.up, n) * (f.seed > 5 ? 0.06f : -0.06f);
                        }
                    }
                }
                f.pos += step;
                _puffs[i] = f;
            }
        }

        readonly List<Vector3> _v = new List<Vector3>();
        readonly List<Color> _c = new List<Color>();
        readonly List<Vector2> _uv = new List<Vector2>(), _uv1 = new List<Vector2>();
        readonly List<int> _i = new List<int>();
        int[] _order = new int[0];
        float[] _dist = new float[0];

        void Draw()
        {
            if (_puffs.Count == 0) return;
            var cam = Camera.main;
            if (cam == null) return;
            if (Mat() == null) return;
            if (_mesh == null) { _mesh = new Mesh { name = "Smoke", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; _mesh.MarkDynamic(); }
            Vector3 eye = cam.transform.position;
            if ((eye - transform.position).sqrMagnitude > 40f * 40f) return;
            var right = cam.transform.right; var up = cam.transform.up;
            // furthest first, so they layer properly
            int n = _puffs.Count;
            if (_order.Length < n) { _order = new int[n * 2]; _dist = new float[n * 2]; }
            for (int i = 0; i < n; i++) { _order[i] = i; _dist[i] = -(_puffs[i].pos - eye).sqrMagnitude; }
            Array.Sort(_dist, _order, 0, n);
            _v.Clear(); _c.Clear(); _uv.Clear(); _uv1.Clear(); _i.Clear();
            Color lit = LitColour(transform.position);
            foreach (var idx in new ArraySegment<int>(_order, 0, n))
            {
                var f = _puffs[idx];
                float k = f.age / f.life;
                float size = Mathf.Lerp(f.size0, f.size1, 1f - (1f - k) * (1f - k));
                float a = Mathf.Clamp01(f.age / 0.6f) * (1f - Mathf.SmoothStep(0.45f, 1f, k)) * 0.62f;
                float spin = f.seed + f.age * (f.seed > 5 ? 0.12f : -0.12f);
                float cs = Mathf.Cos(spin) * size, sn = Mathf.Sin(spin) * size;
                var rx = right * cs + up * sn;
                var ry = -right * sn + up * cs;
                int b = _v.Count;
                _v.Add(f.pos - rx - ry); _v.Add(f.pos + rx - ry); _v.Add(f.pos + rx + ry); _v.Add(f.pos - rx + ry);
                _uv.Add(new Vector2(-1, -1)); _uv.Add(new Vector2(1, -1)); _uv.Add(new Vector2(1, 1)); _uv.Add(new Vector2(-1, 1));
                var info = new Vector2(f.seed, size);
                _uv1.Add(info); _uv1.Add(info); _uv1.Add(info); _uv1.Add(info);
                var cc = new Color(lit.r, lit.g, lit.b, a);
                _c.Add(cc); _c.Add(cc); _c.Add(cc); _c.Add(cc);
                _i.Add(b); _i.Add(b + 1); _i.Add(b + 2); _i.Add(b); _i.Add(b + 2); _i.Add(b + 3);
            }
            _mesh.Clear();
            _mesh.SetVertices(_v); _mesh.SetColors(_c); _mesh.SetUVs(0, _uv); _mesh.SetUVs(1, _uv1); _mesh.SetTriangles(_i, 0, false);
            var big = new Bounds(transform.position, Vector3.one * 40f);
            _mesh.bounds = big;
            Graphics.RenderMesh(new RenderParams(_mat) { worldBounds = big }, _mesh, 0, Matrix4x4.identity);
        }

        /// <summary>The colour fog takes in its room: a soft white, darker where a mirror ball has dimmed the room, and
        /// tinted by any disco ball or laser lighting it.</summary>
        static Color LitColour(Vector3 at)
        {
            float dim = DiscoBall.DimAt(at);
            var c = new Color(0.86f, 0.86f, 0.9f) * Mathf.Lerp(1f, 0.28f, dim);
            var tint = LaserMachine.GlowAt(at) + DiscoBall.GlowAt(at);
            c += tint * 0.35f;
            c.a = 1;
            return c;
        }

        // ------------------------------------------------------------------ the haze in its room

        static readonly Dictionary<HousePlan.Room, float> _haze = new Dictionary<HousePlan.Room, float>();
        static readonly Vector4[] _hazeMin = new Vector4[4], _hazeMax = new Vector4[4];

        /// <summary>How hazy it is where this point is: 0 clear .. 1 thick.</summary>
        public static float HazeAt(Vector3 p)
        {
            var room = HousePlan.At(p);
            return room != null && _haze.TryGetValue(room, out var h) ? h : 0f;
        }

        /// <summary>Every frame (GamesHub): rooms fill with haze while a machine in them fogs, up to its setting, and
        /// slowly clear when none does. The Painted shader draws it; a few big, faint drifts make it feel like air.</summary>
        public static void TickRooms()
        {
            if (NetGame.Headless) return;
            float dt = Time.deltaTime;
            var fed = new Dictionary<HousePlan.Room, float>();
            foreach (var m in All)
            {
                if (m == null || !m.Fogging) continue;
                var room = HousePlan.At(m.Nozzle);
                if (room == null) continue;
                var s = m.S;
                var vol = room.box.size.x * room.box.size.y * room.box.size.z;
                float rate = 0.045f * s.output * Mathf.Clamp(60f / Mathf.Max(vol, 10f), 0.35f, 2.5f);
                fed[room] = Mathf.Max(fed.TryGetValue(room, out var f0) ? f0 : 0f, s.haze);
                float h = _haze.TryGetValue(room, out var h0) ? h0 : 0f;
                if (h < s.haze) _haze[room] = Mathf.Min(s.haze, h + rate * dt);
            }
            var keys = new List<HousePlan.Room>(_haze.Keys);
            foreach (var r in keys)
            {
                if (fed.ContainsKey(r)) { if (_haze[r] > fed[r]) _haze[r] = Mathf.MoveTowards(_haze[r], fed[r], dt * 0.02f); continue; }
                _haze[r] = Mathf.MoveTowards(_haze[r], 0f, dt * 0.0065f);      // about two and a half minutes to clear
                if (_haze[r] <= 0f) _haze.Remove(r);
            }
            Array.Clear(_hazeMin, 0, 4); Array.Clear(_hazeMax, 0, 4);
            int n = 0;
            foreach (var kv in _haze)
            {
                if (n >= 4 || kv.Value <= 0.001f) continue;
                var mn = kv.Key.box.min; var mx = kv.Key.box.max;
                _hazeMin[n] = new Vector4(mn.x, mn.y, mn.z, kv.Value);
                _hazeMax[n] = new Vector4(mx.x, mx.y, mx.z, 0);
                n++;
            }
            Shader.SetGlobalVectorArray("_TgHazeMin", _hazeMin);
            Shader.SetGlobalVectorArray("_TgHazeMax", _hazeMax);
            Shader.SetGlobalColor("_TgHazeColour", new Color(0.74f, 0.73f, 0.8f));
            DrawDrifts();
        }

        // big, very faint billows drifting through a hazy room
        struct Drift { public Vector3 pos, vel; public float seed, size; }
        static readonly Dictionary<HousePlan.Room, Drift[]> _drifts = new Dictionary<HousePlan.Room, Drift[]>();
        static Mesh _driftMesh;
        static readonly List<Vector3> _dv = new List<Vector3>();
        static readonly List<Color> _dc = new List<Color>();
        static readonly List<Vector2> _duv = new List<Vector2>(), _duv1 = new List<Vector2>();
        static readonly List<int> _di = new List<int>();

        static void DrawDrifts()
        {
            var cam = Camera.main;
            if (cam == null || Mat() == null) return;
            foreach (var r in new List<HousePlan.Room>(_drifts.Keys)) if (!_haze.ContainsKey(r)) _drifts.Remove(r);
            if (_haze.Count == 0) return;
            if (_driftMesh == null) { _driftMesh = new Mesh { name = "Haze" }; _driftMesh.MarkDynamic(); }
            _dv.Clear(); _dc.Clear(); _duv.Clear(); _duv1.Clear(); _di.Clear();
            var right = cam.transform.right; var up = cam.transform.up;
            float dt = Time.deltaTime;
            foreach (var kv in _haze)
            {
                var room = kv.Key;
                if (!_drifts.TryGetValue(room, out var ds))
                {
                    ds = new Drift[22];
                    for (int i = 0; i < ds.Length; i++)
                        ds[i] = new Drift
                        {
                            pos = new Vector3(Mathf.Lerp(room.box.min.x, room.box.max.x, R()), Mathf.Lerp(room.Floor + 0.4f, room.Ceiling - 0.4f, R()), Mathf.Lerp(room.box.min.z, room.box.max.z, R())),
                            vel = new Vector3(R() - 0.5f, (R() - 0.5f) * 0.2f, R() - 0.5f) * 0.12f, seed = R() * 10f, size = Mathf.Lerp(1.2f, 2.2f, R()),
                        };
                    _drifts[room] = ds;
                }
                Color lit = LitColour(room.box.center);
                for (int i = 0; i < ds.Length; i++)
                {
                    var d = ds[i];
                    d.pos += d.vel * dt;
                    // keep inside the room, turning back off its walls
                    for (int ax = 0; ax < 3; ax++)
                    {
                        float lo = ax == 1 ? room.Floor + 0.3f : room.box.min[ax] + 0.3f, hi = ax == 1 ? room.Ceiling - 0.3f : room.box.max[ax] - 0.3f;
                        if (d.pos[ax] < lo && d.vel[ax] < 0 || d.pos[ax] > hi && d.vel[ax] > 0) { var v = d.vel; v[ax] = -v[ax]; d.vel = v; }
                    }
                    ds[i] = d;
                    var rx = right * d.size; var ry = up * d.size;
                    int b = _dv.Count;
                    _dv.Add(d.pos - rx - ry); _dv.Add(d.pos + rx - ry); _dv.Add(d.pos + rx + ry); _dv.Add(d.pos - rx + ry);
                    _duv.Add(new Vector2(-1, -1)); _duv.Add(new Vector2(1, -1)); _duv.Add(new Vector2(1, 1)); _duv.Add(new Vector2(-1, 1));
                    var info = new Vector2(d.seed, d.size);
                    _duv1.Add(info); _duv1.Add(info); _duv1.Add(info); _duv1.Add(info);
                    var cc = new Color(lit.r, lit.g, lit.b, kv.Value * 0.11f);
                    _dc.Add(cc); _dc.Add(cc); _dc.Add(cc); _dc.Add(cc);
                    _di.Add(b); _di.Add(b + 1); _di.Add(b + 2); _di.Add(b); _di.Add(b + 2); _di.Add(b + 3);
                }
            }
            _driftMesh.Clear();
            if (_dv.Count == 0) return;
            _driftMesh.SetVertices(_dv); _driftMesh.SetColors(_dc); _driftMesh.SetUVs(0, _duv); _driftMesh.SetUVs(1, _duv1); _driftMesh.SetTriangles(_di, 0, false);
            var big = new Bounds(cam.transform.position, Vector3.one * 80f);
            _driftMesh.bounds = big;
            Graphics.RenderMesh(new RenderParams(_mat) { worldBounds = big }, _driftMesh, 0, Matrix4x4.identity);
        }
    }
}
