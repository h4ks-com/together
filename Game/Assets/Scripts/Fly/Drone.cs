using System.Collections.Generic;
using System.Linq;
using Together.Net;
using Together.Phone;
using Together.Player;
using Together.World;
using UnityEngine;

namespace Together.Fly
{
    /// <summary>
    /// The phone's camera drone. The Drone app sends it up; from then on the phone's camera is the drone's (photos, films
    /// and the TV all see through it). Flown with the walking keys while its pilot stands still: steady by itself (it
    /// hovers, slows and stops before walls, comes back, follows somebody), or in sport mode, where it leans, flips and
    /// can be crashed. Everyone in the room sees it and hears it.
    /// </summary>
    public class Drone : MonoBehaviour
    {
        public enum Doing { Off, Flying, Returning, Following, Landing, Crashed }

        public static Drone Mine { get; private set; }
        static readonly Dictionary<byte, Drone> Others = new Dictionary<byte, Drone>();
        public static IEnumerable<(Drone drone, string owner)> All()
        {
            if (Mine != null) yield return (Mine, null);
            foreach (var d in Others.Values) if (d != null) yield return (d, d._owner);
        }

        /// <summary>My keys fly the drone (and my feet stay where they are).</summary>
        public static bool Steering => Mine != null && Mine._steer && Mine.State != Doing.Off;
        /// <summary>The drone's picture fills my screen.</summary>
        public static bool Full => Mine != null && Mine._full;

        public Doing State { get; private set; }
        public bool Sport { get; private set; }
        public string Follows { get; private set; }
        public Vector3 Velocity => _v;

        bool _steer, _full, _mine;
        string _owner; byte _ownerId;
        Moving.SpringTurn _lie = new Moving.SpringTurn(Quaternion.identity); int _lay = -9; Vector3 _wasV, _feltV, _wantLie; readonly Moving.NetGlide _far = new Moving.NetGlide(0.08f); float _lookV;
        Vector3 _v, _spin, _tilt; float _yaw, _look = 8f, _crashFor, _stuck, _sendAt, _bump;
        Quaternion _rot = Quaternion.identity;      // how it lies in sport mode
        Vector3 _best; float _since, _heard;
        Vector3 _wantPos; Quaternion _wantRot = Quaternion.identity; float _wantLook;      // (someone else's, as last heard)
        Transform _body, _gimbal; readonly List<Transform> _props = new List<Transform>();
        AudioSource _hum; Camera _cam; float _power;

        const float R = 0.24f;      // as wide as it is for bumping into things

        // ------------------------------------------------------------------ up and away

        static Vector3 Pilot => Media.Radio.LocalPlayer() is var me && me != null ? me.transform.position : Vector3.zero;

        /// <summary>The app's buttons. Says what happened, in a few words.</summary>
        public static string Do(string act, string what)
        {
            var me = Media.Radio.LocalPlayer();
            switch (act)
            {
                case "launch":
                    if (Mine != null && Mine.State != Doing.Off) { Mine._steer = true; return "it is up already"; }
                    if (me == null) return "nobody to fly it";
                    if (Mine == null) { Mine = Make(null, 0, true); }
                    return Mine.Launch(me);
                case "steer": if (Mine == null || Mine.State == Doing.Off) return "send it up first"; Mine.Steer(what != "0"); return null;
                case "full": if (Mine == null || Mine.State == Doing.Off) return "send it up first"; Mine.Steer(true); Mine.Fill(what != "0"); return null;
            }
            if (Mine == null || Mine.State == Doing.Off) return "the drone is put away: send it up first";
            switch (act)
            {
                case "return": Mine.Sport = false; Mine.State = Doing.Returning; Mine._stuck = 0; Mine._best = Vector3.one * 1e6f; return "it's on its way back to you";
                case "land": Mine.Sport = false; Mine.State = Doing.Landing; return "coming down";
                case "stop": Mine.State = Doing.Flying; Mine.Follows = null; return null;
                case "follow":
                    Mine.Sport = false; Mine.State = Doing.Following; Mine.Follows = string.IsNullOrWhiteSpace(what) ? "" : what;
                    return Mine.Follows == "" ? "following you" : "following " + what;
                case "sport":
                    Mine.SetSport(what != "0"); return Mine.Sport ? "sport mode: nothing stops it now" : "steady again";
            }
            return null;
        }

        static Drone Make(string owner, byte id, bool mine)
        {
            var go = new GameObject(mine ? "My drone" : "Drone of " + owner);
            var d = go.AddComponent<Drone>();
            d._mine = mine; d._owner = owner; d._ownerId = id;
            if (mine) DontDestroyOnLoad(go);
            var body = Resources.Load<GameObject>("Catalogue/drone_body");
            if (body != null) { d._body = Instantiate(body, go.transform).transform; d._body.localPosition = Vector3.zero; }
            else { d._body = new GameObject("body").transform; d._body.SetParent(go.transform, false); }
            foreach (var (x, y) in new[] { (0.145f, 0.140f), (-0.145f, 0.140f), (0.145f, -0.140f), (-0.145f, -0.140f) })
            {
                var p = Resources.Load<GameObject>("Catalogue/drone_prop");
                if (p == null) break;
                var t = Instantiate(p, d._body).transform; t.localPosition = new Vector3(-x, 0.108f, -y); d._props.Add(t);
            }
            var g = Resources.Load<GameObject>("Catalogue/drone_gimbal");
            if (g != null) { d._gimbal = Instantiate(g, d._body).transform; d._gimbal.localPosition = new Vector3(0, 0.046f, 0.088f); }
            foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
            // (like the phone, its own pilot's drone is never in the picture it takes)
            if (mine) foreach (var t in go.GetComponentsInChildren<Transform>()) t.gameObject.layer = PhoneCamera.PhoneLayer;
            if (!NetGame.Headless && !Application.isBatchMode)
            {
                d._hum = go.AddComponent<AudioSource>();
                d._hum.clip = Hum(); d._hum.loop = true; d._hum.spatialBlend = 1; d._hum.minDistance = 1.5f; d._hum.maxDistance = 45f; d._hum.rolloffMode = AudioRolloffMode.Linear; d._hum.dopplerLevel = 0.5f; d._hum.volume = 0;
                d._hum.Play();
            }
            return d;
        }

        string Launch(FirstPersonController me)
        {
            var fwd = Quaternion.Euler(0, me.Yaw, 0) * Vector3.forward;
            var from = me.transform.position + Vector3.up * 1.15f;
            float room = Physics.SphereCast(from, R, fwd, out var h, 0.9f, ~0, QueryTriggerInteraction.Ignore) && !h.collider.transform.IsChildOf(me.transform) ? h.distance : 0.9f;
            if (room < 0.35f) return "there's no room in front of you to send it up";
            transform.position = from + fwd * room;
            _yaw = me.Yaw; _rot = Quaternion.Euler(0, _yaw, 0); _look = 8; _v = Vector3.up * 1.2f; Sport = false; Follows = null;
            State = Doing.Flying; _steer = true;
            gameObject.SetActive(true);
            PhoneCamera.Use(PhoneCamera.Mode.Drone, "preview");
            Debug.Log("[Drone] up");
            return "up it goes: W A S D fly it, Space and Ctrl go up and down";
        }

        void PutAway(string said)
        {
            State = Doing.Off; Steer(false);
            foreach (var u in new[] { "preview", "live", "record" }) PhoneCamera.Drop(PhoneCamera.Mode.Drone, u);
            gameObject.SetActive(false);
            Send(true);
            if (said != null) Tell(said);
            PhoneHub.Instance?.Changed();
            Debug.Log("[Drone] put away");
        }

        static void Tell(string s) { if (!NetGame.Headless) UI.Toasts.Say("star", s, "drone"); }

        void Steer(bool on)
        {
            _steer = on;
            if (!on) Fill(false);
        }

        void SetSport(bool on)
        {
            if (State == Doing.Crashed) return;
            Sport = on; State = Doing.Flying; Follows = null; _spin = Vector3.zero;
            _rot = on && _body != null ? _body.rotation : Quaternion.Euler(0, _yaw, 0);      // (from how it lies)
        }

        // ------------------------------------------------------------------ the whole screen

        float _mainFar; Rect _mainRect; Camera _main;
        void Fill(bool on)
        {
            if (on == _full) return;
            _full = on;
            if (on)
            {
                _main = Camera.main;
                if (_main == null) { _full = false; return; }
                if (_cam == null)
                {
                    _cam = new GameObject("Drone view").AddComponent<Camera>();
                    DontDestroyOnLoad(_cam.gameObject);
                }
                _cam.CopyFrom(_main);
                _cam.targetTexture = null; _cam.depth = _main.depth + 1; _cam.fieldOfView = 68f; _cam.nearClipPlane = 0.04f; _cam.rect = new Rect(0, 0, 1, 1);
                _cam.cullingMask = Avatars.AvatarBody.Mask(~(1 << PhoneCamera.PhoneLayer) & ~(1 << 31), false);
                _cam.enabled = true;
                // (my own eyes rest meanwhile: a speck of the screen, seeing nothing)
                _mainFar = _main.farClipPlane; _mainRect = _main.rect;
                _main.rect = new Rect(0, 0, 0.002f, 0.002f); _main.farClipPlane = _main.nearClipPlane + 0.5f;
                PhoneDevice.Local?.Raise(false);
                PhoneCamera.Use(PhoneCamera.Mode.Drone, "preview");
                _steer = true;
            }
            else
            {
                if (_cam != null) _cam.enabled = false;
                if (_main != null) { _main.rect = _mainRect; _main.farClipPlane = _mainFar; }
                _main = null;
            }
            PhoneHub.Instance?.Changed();
        }

        /// <summary>Where the picture is being looked at from: the drone when it fills my screen, else my eyes. (What is far off is
        /// left undrawn by how far it is from here.)</summary>
        public static Vector3 Eye => Full ? Mine.transform.position : Camera.main != null ? Camera.main.transform.position : Vector3.zero;

        /// <summary>Where the lens is and which way it points.</summary>
        public void Lens(out Vector3 at, out Quaternion way)
        {
            var b = _body.rotation;
            at = _body.position + b * new Vector3(0, 0.02f, 0.14f);
            way = Sport || State == Doing.Crashed ? b * Quaternion.Euler(-14f, 0, 0) : Quaternion.Euler(_look, _yaw, 0);
        }

        // ------------------------------------------------------------------ flying it

        Vector3 _push; float _lift; Vector2 _mouse; bool _fast;
        /// <summary>The pilot's hands, this frame: keys across and ahead, up and down, the mouse (or a test's).</summary>
        public void Hands(Vector2 keys, float lift, Vector2 mouse, bool fast) { _push = new Vector3(keys.x, 0, keys.y); _lift = lift; _mouse += mouse; _fast = fast; }

        void Update()
        {
            using var tookHere = Hitches.Took("flying things");
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (!_mine) { Heard(dt); Looks(dt); return; }
            if (State == Doing.Off) return;
            if (State == Doing.Crashed) Tumbling(dt);
            else if (Sport) Acro(dt);
            else Steady(dt);
            _push = Vector3.zero; _lift = 0; _mouse = Vector2.zero;
            Looks(dt);
            if (Time.unscaledTime > _sendAt) { _sendAt = Time.unscaledTime + 0.08f; Send(false); }
        }

        void LateUpdate()
        {
            using var tookHere = Hitches.Took("flying things");
            if (_full && _cam != null) { Lens(out var at, out var way); _cam.transform.SetPositionAndRotation(at, way); }
        }

        static readonly RaycastHit[] Hits = new RaycastHit[16];
        static bool Sweep(Vector3 from, Vector3 dir, float far, out RaycastHit hit)
        {
            hit = default; float best = float.MaxValue;
            int n = Physics.SphereCastNonAlloc(from, R, dir, Hits, far, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (Hits[i].distance < best && Hits[i].distance > 0f) { best = Hits[i].distance; hit = Hits[i]; }
            return best < float.MaxValue;
        }

        void Steady(float dt)
        {
            bool hands = _push.sqrMagnitude > 0.01f || Mathf.Abs(_lift) > 0.01f;
            if (hands && State != Doing.Flying) { State = Doing.Flying; Follows = null; PhoneHub.Instance?.Changed(); }      // (taking the sticks ends whatever it was doing by itself)
            _yaw += _mouse.x; _look = Mathf.Clamp(_look - _mouse.y, -30f, 90f);
            var turn = Quaternion.Euler(0, _yaw, 0);
            Vector3 want = turn * Vector3.ClampMagnitude(_push, 1f) * (_fast ? 12f : 6f) + Vector3.up * _lift * (_fast ? 5f : 3f);
            if (State == Doing.Returning) want = Homeward(dt);
            else if (State == Doing.Following) want = Behind(dt);
            else if (State == Doing.Landing)
            {
                want = Vector3.down * 1.3f;
                if (Sweep(transform.position, Vector3.down, 0.12f, out _)) { PutAway("The drone is down and put away."); return; }
            }
            // it sees what is in its way, and slows to nothing before it
            for (int k = 0; k < 2 && want.sqrMagnitude > 0.01f; k++)
            {
                float sp = want.magnitude;
                if (!Sweep(transform.position - want / sp * 0.05f, want / sp, 0.7f + sp * sp / 14f, out var h)) break;
                if (State == Doing.Landing && h.normal.y > 0.5f) break;
                float into = -Vector3.Dot(want, h.normal), may = Mathf.Max(0, h.distance - 0.5f) * 2.2f;
                if (into > may) want += h.normal * (into - may); else break;
            }
            float air = Water.Over(transform.position, out float top, out _) ? transform.position.y - top : 9f;
            if (air < 0.5f) want.y = Mathf.Max(want.y, (0.5f - air) * 3f);
            _v = Vector3.MoveTowards(_v, want, (_v.magnitude > want.magnitude ? 11f : 8f) * dt);
            Move(dt, false);
            var local = Quaternion.Inverse(turn) * _v;
            // it leans into the air it goes through, and further to gather speed; to stop it leans back, and then hangs level
            _feltV = Vector3.Lerp(_feltV, (local - _wasV) / Mathf.Max(dt, 1e-3f), 1 - Mathf.Exp(-9 * dt)); _wasV = local;
            var q = _body.rotation; transform.rotation = turn; _rot = turn; if (_lay != Time.frameCount - 1) { _lie.Set(Quaternion.Inverse(turn) * q); _wasV = local; _feltV = Vector3.zero; } _lay = Time.frameCount;
            float t = Time.time, calm = Mathf.Clamp01(1 - _v.magnitude / 3f);      // (hanging in the air it is never quite still: a finger's breadth, slowly)
            _tilt = new Vector3(Moving.Springs.Soft(local.z * 1.6f + _feltV.z * 1.3f, 26f) + (Mathf.PerlinNoise(t * 0.45f, 4f) - 0.5f) * 1.6f * calm, 0, -Moving.Springs.Soft(local.x * 1.6f + _feltV.x * 1.3f, 26f) + (Mathf.PerlinNoise(9f, t * 0.4f) - 0.5f) * 1.6f * calm);
            _body.localRotation = _lie.To(Quaternion.Euler(_tilt), 2.3f, 0.65f, dt);
            _body.localPosition = new Vector3(Mathf.PerlinNoise(t * 0.33f, 1f) - 0.5f, Mathf.PerlinNoise(t * 0.4f, 6f) - 0.5f, Mathf.PerlinNoise(3f, t * 0.3f) - 0.5f) * (0.05f * calm);
        }

        bool Move(float dt, bool crash)
        {
            float left = _v.magnitude * dt;
            for (int k = 0; k < 3 && left > 1e-4f; k++)
            {
                var dir = _v.normalized;
                if (!Sweep(transform.position, dir, left + 0.02f, out var h)) { transform.position += dir * left; return false; }
                float go = Mathf.Max(0, h.distance - 0.02f);
                transform.position += dir * Mathf.Min(go, left); left -= go;
                float hit = -Vector3.Dot(_v, h.normal);
                if (crash && hit > 4.5f) { Crash(h.normal, hit); return true; }
                if (hit > 1.5f && Time.time - _bump > 0.4f) { _bump = Time.time; Games.Sounds.Play("knock", transform.position, Mathf.Clamp01(hit / 8f), 1.5f); }
                _v += h.normal * hit * (crash ? 1.45f : 1f);
                if (_v.sqrMagnitude < 1e-4f) break;
            }
            return false;
        }

        // ------------------------------------------------------------------ by itself

        static float Headroom(Vector3 at, float far) => Physics.Raycast(at, Vector3.up, out var h, far, ~0, QueryTriggerInteraction.Ignore) ? h.distance : far;

        Vector3 Homeward(float dt)
        {
            var me = Media.Radio.LocalPlayer(); if (me == null) return Vector3.zero;
            var fwd = Quaternion.Euler(0, me.Yaw, 0) * Vector3.forward;
            var home = me.transform.position + Vector3.up * 1.3f + fwd * 0.8f;
            var to = home - transform.position; var flat = new Vector3(to.x, 0, to.z);
            if (to.magnitude < 0.55f) { PutAway("The drone is back in your hands."); return Vector3.zero; }
            // over the roofs if the sky is open above us both; straight back through the rooms if not
            bool open = Headroom(home, 60f) >= 59f && Headroom(transform.position, 60f) >= 59f;
            float high = open && flat.magnitude > 3f ? Mathf.Max(home.y + 7f, Mathf.Min(transform.position.y, home.y + 60f)) : home.y;
            if (open && flat.magnitude > 3f && _stuck > 1.5f) high = transform.position.y + 8f;      // (a tall house in the way: over it)
            var want = Vector3.ClampMagnitude(flat * 0.9f, transform.position.y < high - 2.5f ? 2f : 11f);
            want.y = Mathf.Clamp((high - transform.position.y) * 1.2f, -4f, 5f);
            if (flat.sqrMagnitude > 4f) _yaw = Mathf.MoveTowardsAngle(_yaw, Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg, 120f * dt);
            if (to.magnitude < _best.magnitude - 0.3f) { _best = to; _stuck = 0; } else _stuck += dt;
            if (_stuck > 14f) { State = Doing.Flying; Tell("The drone can't find its way back from there: fly it out yourself."); PhoneHub.Instance?.Changed(); }
            return want;
        }

        Vector3 Behind(float dt)
        {
            Vector3 feet; float eyes = 1.5f;
            if (string.IsNullOrEmpty(Follows)) { var me = Media.Radio.LocalPlayer(); if (me == null) return Vector3.zero; feet = me.transform.position; eyes = me.eyeHeight; }
            else
            {
                var p = NetGame.Instance != null ? NetGame.Instance.Others.FirstOrDefault(x => x != null && x.playerName == Follows) : null;
                if (p == null) { State = Doing.Flying; Tell($"The drone has lost {Follows}."); Follows = null; PhoneHub.Instance?.Changed(); return Vector3.zero; }
                feet = p.transform.position; if (p.body != null) eyes = p.body.EyeHeight;
            }
            var head = feet + Vector3.up * eyes;
            var off = transform.position - head; off.y = 0;
            if (off.sqrMagnitude < 0.04f) off = -(Quaternion.Euler(0, _yaw, 0) * Vector3.forward);
            float roof = Headroom(head, 6f), up = Mathf.Min(1.9f, roof - 0.7f), away = roof < 5f ? 2.2f : 4f;
            var goal = head + off.normalized * away + Vector3.up * up;
            var look = head - transform.position;
            _yaw = Mathf.LerpAngle(_yaw, Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg, 1 - Mathf.Exp(-4 * dt));
            _look = Mathf.Lerp(_look, Mathf.Atan2(-look.y, new Vector2(look.x, look.z).magnitude) * Mathf.Rad2Deg, 1 - Mathf.Exp(-4 * dt));
            return Vector3.ClampMagnitude((goal - transform.position) * 1.6f, 12f);
        }

        // ------------------------------------------------------------------ sport mode

        void Acro(float dt)
        {
            // the mouse tips and rolls it, the side keys turn it, ahead and back are more and less power
            var ask = new Vector3(Mathf.Clamp(-_mouse.y / Mathf.Max(dt, 1e-3f) * 2.2f, -560, 560), _push.x * 150f, Mathf.Clamp(-_mouse.x / Mathf.Max(dt, 1e-3f) * 2.2f, -560, 560));
            _spin = Vector3.Lerp(_spin, ask, 1 - Mathf.Exp(-11 * dt));
            _rot *= Quaternion.Euler(_spin * dt);
            _rot.Normalize();
            float power = 9.81f + Mathf.Clamp(_push.z + _lift, -1, 1) * (_push.z + _lift > 0 ? 17f : 9f);
            // (hands off, it holds its height while it lies near level: power for the lean)
            float upright = (_rot * Vector3.up).y;
            if (Mathf.Abs(_push.z + _lift) < 0.05f && upright > 0.5f) power = 9.81f / upright - _v.y * 1.4f;
            _v += (_rot * Vector3.up * power + Vector3.down * 9.81f - _v * 0.28f - _v * _v.magnitude * 0.012f) * dt;
            if (Move(dt, true)) return;
            if (Water.Over(transform.position, out float top, out _) && transform.position.y < top + 0.02f) { Water.Splash(new Vector3(transform.position.x, top, transform.position.z), Mathf.Clamp01(_v.magnitude / 12f)); Crash(Vector3.up, 6f); return; }
            transform.rotation = Quaternion.identity; _body.rotation = _rot;
            var f = _rot * Vector3.forward; if (new Vector2(f.x, f.z).sqrMagnitude > 0.05f) _yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
        }

        void Crash(Vector3 n, float hard)
        {
            State = Doing.Crashed; _crashFor = 0;
            _v = Vector3.Reflect(_v, n) * 0.35f + n * 1.2f;
            _spin = Random.onUnitSphere * Mathf.Min(900f, hard * 110f);
            Games.Sounds.Play("crack", transform.position, Mathf.Clamp01(hard / 9f), 1.2f);
            Games.Sounds.Play("knock", transform.position, 0.8f, 0.9f);
            Debug.Log($"[Drone] crashed at {hard:0.0} m/s");
            PhoneHub.Instance?.Changed();
        }

        void Tumbling(float dt)
        {
            _crashFor += dt;
            bool wet = Water.Over(transform.position, out float top, out _) && transform.position.y < top + 0.05f;
            if (wet) { _v *= Mathf.Exp(-4 * dt); _v.y += (top + 0.02f - transform.position.y) * 20f * dt; }
            else _v += Vector3.down * 9.81f * dt;
            bool down = Sweep(transform.position, Vector3.down, 0.06f, out _);
            if (down) { _v *= Mathf.Exp(-5 * dt); _spin *= Mathf.Exp(-6 * dt); }
            Move(dt, false);
            _rot *= Quaternion.Euler(_spin * dt); _body.rotation = _rot;
            if (_crashFor < 2.6f) return;
            // it shakes itself, rights itself and hovers
            State = Doing.Flying; Sport = false; _rot = Quaternion.Euler(0, _yaw, 0); _v = Vector3.up * 2f; _tilt = Vector3.zero;
            Tell("The drone picked itself up. Steady again: turn Sport back on when you dare.");
            PhoneHub.Instance?.Changed();
        }

        // ------------------------------------------------------------------ what everyone sees and hears

        void Looks(float dt)
        {
            bool running = State != Doing.Off && !(State == Doing.Crashed && _crashFor > 0.2f);
            _power = Mathf.MoveTowards(_power, running ? 1f : 0f, dt * 3f);
            for (int i = 0; i < _props.Count; i++) if (_props[i] != null) _props[i].Rotate(0, (i == 0 || i == 3 ? 1 : -1) * 2300f * _power * dt, 0, Space.Self);
            if (_gimbal != null) { Lens(out _, out var way); _gimbal.rotation = way; }
            if (_hum != null) { _hum.volume = _power * 0.42f * UI.Settings.Volume * (_mine && _full ? 0.35f : 1f); _hum.pitch = 0.9f + 0.02f * _v.magnitude + (Sport ? 0.12f : 0f) + Mathf.Max(0, _v.y) * 0.02f; }
        }

        static AudioClip _humClip;
        static AudioClip Hum()
        {
            if (_humClip != null) return _humClip;
            const int Rate = 22050; int n = Rate * 2; var d = new float[n]; var rnd = new System.Random(3); float lp = 0;
            // four motors, not quite together (whole turns in two seconds, so it goes round without a click)
            foreach (var (hz, loud) in new[] { (176f, 1f), (181.5f, 0.9f), (186f, 0.85f), (172.5f, 0.9f) })
                for (int i = 0; i < n; i++) { float t = i / (float)Rate; for (int k = 1; k < 7; k++) d[i] += Mathf.Sin(2 * Mathf.PI * hz * k * t + k * hz) * loud * 0.085f / Mathf.Pow(k, 0.75f); }
            for (int i = 0; i < n; i++) { lp += ((float)(rnd.NextDouble() * 2 - 1) - lp) * 0.35f; d[i] = Mathf.Clamp(d[i] + lp * 0.06f, -1, 1); }
            _humClip = AudioClip.Create("drone", n, 1, Rate, false); _humClip.SetData(d, 0);
            return _humClip;
        }

        // ------------------------------------------------------------------ over the network

        void Send(bool gone) => NetGame.Instance?.DroneAt(gone ? (byte)0 : (byte)(1 + (int)State + (Sport ? 16 : 0)), transform.position, _body.rotation, _look, _yaw);

        public static void Hear(byte from, string name, byte state, Vector3 at, Quaternion rot, float look, float yaw)
        {
            Others.TryGetValue(from, out var d);
            if (state == 0) { if (d != null) { Destroy(d.gameObject); } Others.Remove(from); return; }
            if (d == null) { d = Others[from] = Make(name, from, false); d.transform.position = d._wantPos = at; d._body.rotation = rot; }
            d.State = (Doing)((state & 15) - 1); d.Sport = (state & 16) != 0;
            d._far.Hear(at, yaw, Time.time, 20f); d._wantPos = at; d._wantRot = rot; d._wantLook = look; d._yaw = yaw; d._heard = Time.unscaledTime;
        }

        void Heard(float dt)
        {
            if (Time.unscaledTime - _heard > 6f) { Others.Remove(_ownerId); Destroy(gameObject); return; }
            var was = transform.position;
            transform.position = _far.Ahead(Time.time, dt, out _, 1.8f); _v = _far.Velocity;
            _body.rotation = Moving.Springs.To(_body.rotation, _wantRot, ref _wantLie, 2.8f, 1f, dt);
            _look = Moving.Springs.To(_look, _wantLook, ref _lookV, 2f, 1f, dt);
        }

        /// <summary>For companions: whose drones are about, in words.</summary>
        public static string About(Vector3 me)
        {
            string s = "";
            foreach (var (d, owner) in All())
            {
                if (d == null || d.State == Doing.Off || owner == null) continue;
                float far = (d.transform.position - me).magnitude;
                if (far < 30f) s += $"{owner}'s camera drone is buzzing {(far < 4 ? "right by you" : "about, " + Mathf.RoundToInt(far) + " meters off")}{((int)d.State == (int)Doing.Crashed ? " (it has crashed)" : "")}.\n";
            }
            return s;
        }

        public Newtonsoft.Json.Linq.JObject ToJson() => new Newtonsoft.Json.Linq.JObject
        {
            ["up"] = State != Doing.Off, ["doing"] = State.ToString().ToLowerInvariant(), ["sport"] = Sport, ["steer"] = _steer, ["full"] = _full, ["follows"] = Follows,
            ["height"] = Mathf.Round((transform.position.y - Pilot.y) * 10) / 10f, ["away"] = Mathf.Round(Vector3.Distance(transform.position, Pilot)), ["speed"] = Mathf.Round(_v.magnitude * 10) / 10f,
        };
    }
}
