using System.Collections.Generic;
using System.Linq;
using Together.Avatars;
using Together.Cooking;
using Together.Moving;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Build
{
    /// <summary>
    /// Something to ride: a bicycle, a board or a scooter. Out of doors, Use gets on; indoors, Use takes it by the
    /// handlebars and you wheel it (a board is picked up like any small thing). Whoever is on it is told to everyone in
    /// their movement, and each game puts the ride under its rider: wheels roll with the road, the front one turns,
    /// pedals go round while they pedal and stay level, it leans into bends, its stand folds up, and the rider's body
    /// sits (or stands) on it. Its moving pieces and where a rider sits, holds and puts their feet come with the model
    /// (Art/catalogue_gen/rides.py). The tandem and the cargo bike take a second person, the flying bicycle a third too.
    /// </summary>
    [DefaultExecutionOrder(-50)]      // (after everybody has moved, before their bodies are posed)
    public partial class Ride : MonoBehaviour, IUsable, IWorded
    {
        public class Kind
        {
            public string id, name;
            public float top = 7.4f;           // metres a second, flat out (walking is 2.4)
            public float lean = 14f;            // how far the rider's back leans forward
            public float gear = 0.42f;          // turns of the pedals for one of the wheels
            public char bar = 'b';              // how the hands hold: b straight bars, s swept back, d the road bike's hoods
            public bool board, scooter, bell, fly;
            /// <summary>It has no wheels and touches nothing: it goes over water as over the ground.</summary>
            public bool hover;
            public bool Foot => board || scooter;
        }

        static readonly Dictionary<string, Kind> Kinds = new[]
        {
            new Kind { id = "bicycle", name = "city bike", top = 7.4f, lean = 6f, bar = 's', bell = true },
            new Kind { id = "bike_road", name = "road bike", top = 9.4f, lean = 38f, gear = 0.36f, bar = 'd' },
            new Kind { id = "bike_mountain", name = "mountain bike", top = 8f, lean = 24f },
            new Kind { id = "bike_bmx", name = "BMX", top = 7.4f, lean = 16f, gear = 0.4f },
            new Kind { id = "bike_kids", name = "children's bike", top = 7.2f, lean = 10f, gear = 0.3f, bar = 's', bell = true },
            new Kind { id = "bike_tandem", name = "tandem", top = 8.4f, lean = 10f, bar = 's', bell = true },
            new Kind { id = "bike_cargo", name = "cargo bike", top = 7.2f, lean = 6f, bar = 's', bell = true },
            new Kind { id = "bike_swallow", name = "flying bicycle", top = 7.6f, lean = 6f, bar = 's', bell = true, fly = true },
            new Kind { id = "skateboard", name = "skateboard", top = 7.4f, board = true },
            new Kind { id = "longboard", name = "longboard", top = 8f, board = true },
            new Kind { id = "hoverboard", name = "hoverboard", top = 9f, board = true, hover = true },
            new Kind { id = "penny_board", name = "penny board", top = 7.2f, board = true },
            new Kind { id = "scooter_kick", name = "scooter", top = 7.2f, scooter = true, lean = 8f },
        }.ToDictionary(k => k.id);

        public static Kind KindOf(string catalogueId)
        {
            if (string.IsNullOrEmpty(catalogueId)) return null;
            int cut = catalogueId.IndexOfAny(new[] { '@', '#', '~' });
            return Kinds.TryGetValue(cut < 0 ? catalogueId : catalogueId.Substring(0, cut), out var k) ? k : null;
        }

        public static void Attach(GameObject go, string catalogueId)
        {
            var k = KindOf(catalogueId);
            if (k != null && go.GetComponent<Ride>() == null) go.AddComponent<Ride>().Set(k);
        }

        public static readonly List<Ride> All = new List<Ride>();
        /// <summary>The places on a ride, as they are sent: the rider, the one behind (or in the box), and somebody on
        /// foot wheeling it along beside them; on the flying bicycle the one behind, and a third in the basket.</summary>
        public const int Rider = 0, Passenger = 1, Wheeled = 2, Third = 3;
        /// <summary>Being carried: sitting behind, or in the box or basket.</summary>
        public static bool Carried(int seat) => seat == Passenger || seat == Third;
        /// <summary>The place for one more nearest to somebody standing here, or 0 when there is none.</summary>
        public int RoomFor(Vector3 from)
        {
            int best = 0; float near = float.MaxValue;
            foreach (int s in new[] { Passenger, Third })
            {
                if (!(s == Third ? HasThird : HasSecond) || Taken(s)) continue;
                float d = (transform.TransformPoint(_marks[SeatMark(s)]) - from).sqrMagnitude;
                if (d < near) { near = d; best = s; }
            }
            return best;
        }
        string SeatMark(int seat) => seat == Rider ? "seat" : seat == Third || !_marks.ContainsKey("seat2") ? "ride" : "seat2";
        static int PoseOf(int seat) => seat == Third ? 2 : seat;

        public static Ride ByKey(string key) => key != null && Placed.All.TryGetValue(key, out var p) && p != null ? p.GetComponent<Ride>() : null;

        /// <summary>Under the open sky: not in any room of any house, or the shop. (A garden or a patio is outside.)</summary>
        public static bool Outside(Vector3 at)
        {
            var room = HousePlan.At(at + Vector3.up * 0.1f);
            return (room == null || room.kind == "outdoor") && !World.Deep.Under(at);
        }

        public Kind kind { get; private set; }
        public Placed placed { get; private set; }
        public bool HasSecond { get; private set; }
        public bool HasThird { get; private set; }

        class Piece { public Transform t; public Vector3 at; public Quaternion rot; }
        readonly Dictionary<string, Piece> _pieces = new Dictionary<string, Piece>();
        readonly Dictionary<string, Vector3> _marks = new Dictionary<string, Vector3>();
        Vector3 _fwd, _right, _headTop, _headAxis, _head2Top, _head2Axis;
        float _front, _back, _base;
        bool _steers, _forked;

        // how it is going, worked out from where its rider is (the same for my own and everyone else's)
        float _speed, _pitch, _rolled, _crank, _push = 9f, _accel;
        Spring _lean, _bars, _nose;      // (how far over it is; how far its front wheel is turned; a hoverboard's nose, down to gather speed)
        Ease01 _stand, _footDown, _busyNow; float _pedal, _wander, _part = 1f;
        float _roll => _lean.x; float _steer => _bars.x;
        float _lastYaw, _yawRate, _lastSpeed;
        SkateShow _sk;
        Vector3 _lastAt, _from; Quaternion _fromRot, _wasRot; bool _lifted;
        bool _going, _parked = true;
        float _alone;
        AudioSource _noise;
        float _float; Vector3 _rest, _settled; Light _under;      // (a hoverboard: how far it has come up, where it lies, the light on the ground beneath it)
        readonly List<Collider> _off = new List<Collider>();
        readonly List<(Placed p, Transform parent)> _load = new List<(Placed, Transform)>();
        readonly AvatarBody[] _posed = new AvatarBody[4];
        readonly AvatarBody.RidingPose[] _poses = { new AvatarBody.RidingPose(), new AvatarBody.RidingPose(), new AvatarBody.RidingPose() };

        void Set(Kind k)
        {
            kind = k;
            placed = GetComponent<Placed>();
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                int cut = t.name.IndexOf("__", System.StringComparison.Ordinal);
                if (cut < 0) continue;
                string n = t.name.Substring(cut + 2);
                var at = transform.InverseTransformPoint(t.position);
                if (n.StartsWith("at_")) _marks[n.Substring(3)] = at;
                else if (t.GetComponent<MeshFilter>() != null) _pieces[n] = new Piece { t = t, at = at, rot = Quaternion.Inverse(transform.rotation) * t.rotation };
            }
            if (!_pieces.ContainsKey("wheel_f") || !_pieces.ContainsKey("wheel_b")) { Debug.LogWarning("[Ride] " + k.id + " has no wheels to turn"); kind = null; return; }
            Vector3 f = _pieces["wheel_f"].at, b = _pieces["wheel_b"].at;
            var d = f - b; d.y = 0;
            _base = d.magnitude; _fwd = d.normalized; _right = Vector3.Cross(Vector3.up, _fwd);
            _front = Vector3.Dot(f, _fwd) + f.y; _back = -Vector3.Dot(b, _fwd) + b.y;      // (a wheel reaches its own radius past its middle)
            _steers = _marks.TryGetValue("head_top", out _headTop) && _marks.TryGetValue("head_bot", out var hb);
            if (_steers) _headAxis = (_headTop - _marks["head_bot"]).normalized;
            _forked = _marks.TryGetValue("head2_top", out _head2Top) && _marks.ContainsKey("head2_bot");
            if (_forked) _head2Axis = (_head2Top - _marks["head2_bot"]).normalized;
            HasSecond = _marks.ContainsKey("seat2") || _marks.ContainsKey("ride");
            HasThird = _marks.ContainsKey("seat2") && _marks.ContainsKey("ride");
            SetFly();
        }

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); if (_free) Ends(); LetBodiesGo(); if (Me != null && Me.Riding == this) Me.GetOff(); }

        static FirstPersonController Me => Media.Radio.LocalPlayer();

        // ------------------------------------------------------------------ who is on it

        /// <summary>Who is in this place (their number, their figure), or false.</summary>
        public bool Who(int seat, out Transform root, out AvatarBody body, out bool mine)
        {
            root = null; body = null; mine = false;
            var net = NetGame.Instance;
            var me = Me;
            if (me != null && me.Riding == this && me.RideSeat == seat) { root = me.transform; body = net != null ? net.MyBody : null; mine = true; return true; }
            if (net != null && placed != null)
                foreach (var o in net.Others)
                    if (o != null && o.rideKey == placed.key && o.rideSeat == seat) { root = o.transform; body = o.body; return true; }
            return false;
        }
        public bool Taken(int seat) => Who(seat, out _, out _, out _);

        public string Word(FirstPersonController me)
        {
            if (kind == null || me == null || me.Riding != null) return null;
            if (Taken(Wheeled)) return null;
            if (Taken(Rider)) return RoomFor(me.transform.position) > 0 && Gap < 0.6f ? "hop on" : null;
            if (Outside(me.transform.position)) return "ride";
            return kind.board ? null : "wheel";
        }

        public void Use(FirstPersonController by)
        {
            if (kind == null || by == null || by.Riding != null || Taken(Wheeled)) return;
            var net = NetGame.Instance;
            if (net != null && placed != null && net.HeldByOther(placed.key) && !Taken(Rider)) return;      // somebody has it in their hands
            if (Taken(Rider))
            {
                int room = RoomFor(by.transform.position);
                if (room == 0) { UI.Toasts.Say("coin", $"There's no room for you on the {kind.name}.", "ride"); return; }
                if (Gap < 0.6f) by.GetOn(this, room);
                return;
            }
            if (Outside(by.transform.position)) { by.GetOn(this, Rider); return; }
            if (kind.board) UI.Toasts.Say("coin", $"The {kind.name} is for outside. Pick it up ({Key("take")}) and take it out.", "ride");
            else by.GetOn(this, Wheeled);
        }

        static string Key(string action) => Controls.Describe(Controls.Get(action)[0]);

        /// <summary>My own game has just put me on it (or I have just got off).</summary>
        public void Took(FirstPersonController me, int seat)
        {
            Ends();
            if (!Carried(seat))
            {
                _load.Clear();
                if (seat == Rider || !kind.board) Hands.TakeRiders(placed, _load);      // what is in the basket comes too
                _off.Clear();
                foreach (var c in GetComponentsInChildren<Collider>()) if (c.enabled) { c.enabled = false; _off.Add(c); }
                NetGame.Instance?.SendHandGrab(placed.key, true, _load);
            }
            if (me.aiDriven) return;
            string use = Key("use");
            if (seat == Wheeled) UI.Toasts.Say("coin", $"You're wheeling the {kind.name}. Outside, {use} gets on; in here, {use} lets go of it.", "ride");
            else if (Carried(seat)) UI.Toasts.Say("coin", $"You're on the {kind.name} with {RiderName()}. {use} gets off.", "ride");
            else if (kind.fly) UI.Toasts.Say("coin", $"{Key("forward")} to pedal, look where you want to go. Space spreads the wings and takes off; in the air, pedal and look up to climb, let go to glide down. {use} gets off on the ground.", "ride");
            else if (kind.hover) UI.Toasts.Say("coin", $"{Key("forward")} and it goes, {Key("back")} brakes, look where you want to turn. Water is as good as a road to it. {Key("jump")} hops (hold it to go higher); in the air {Key("left")}, {Key("right")}, {Key("back")} and {Key("forward")} flip the board and the mouse spins you; hold {Key("run")} to glide along a rail. {use} gets off.", "ride");
            else if (me.SkateKind == FirstPersonController.SkateSet.None || me.SkateKind == FirstPersonController.SkateSet.Heavy) UI.Toasts.Say("coin", $"{Key("forward")} to go, {Key("back")} to brake, look where you want to turn{(kind.bell ? $", {Key("fire")} for the bell" : "")}. {use} or Space gets off.", "ride");
            else if (kind.board) UI.Toasts.Say("coin", $"{Key("forward")} to push, {Key("back")} to brake, look where you want to turn. {Key("jump")} is an ollie (hold it to go higher); in the air {Key("left")}, {Key("right")}, {Key("back")} and {Key("forward")} flip the board and the mouse spins you; hold {Key("run")} to grind a rail or ride a manual. {use} gets off.", "ride");
            else UI.Toasts.Say("coin", $"{Key("forward")} to go, {Key("back")} to brake, look where you want to turn{(kind.bell ? $", {Key("fire")} for the bell" : "")}. {Key("jump")} hops (hold it to go higher). {use} gets off.", "ride");
        }

        string RiderName()
        {
            var net = NetGame.Instance;
            if (net != null) foreach (var o in net.Others) if (o != null && o.rideKey == placed.key && o.rideSeat == Rider) return o.playerName;
            return "them";
        }

        /// <summary>I am off it: it stands where it is, upright, and everyone is told where.</summary>
        public void Left(int seat)
        {
            if (Carried(seat)) return;
            if (seat == Rider && RollOn()) { _load.Clear(); return; }      // (its colliders come back when it lies still: Ride.Alone.cs)
            _leaves = null; Park();
            foreach (var c in _off) if (c != null) c.enabled = true;
            _off.Clear();
            Commit(placed);
            foreach (var (p, parent) in _load) if (p != null) { p.transform.SetParent(parent, true); Commit(p); }
            _load.Clear();
        }

        /// <summary>After a fall off it in the air: it lies where it came down, and everyone is told.</summary>
        public void SetDown(Vector3 at)
        {
            if (kind == null || placed == null) return;
            Ends(); transform.position = at;
            Park();
            Commit(placed);
        }

        static void Commit(Placed p)
        {
            if (p == null) return;
            var s = new HouseLayout.State { key = p.key, id = p.catalogueId, present = true, pos = p.transform.position, rot = p.transform.rotation };
            var net = NetGame.Instance;
            if (net != null) net.SendHandPlace(s); else HouseLayout.Apply(s, true);
        }

        /// <summary>Standing still on its own: upright, its pieces as they were made.</summary>
        void Park()
        {
            var f = transform.rotation * _fwd; f.y = 0;
            if (f.sqrMagnitude > 1e-4f) transform.rotation = Facing(f);
            transform.position = kind.fly ? Down(transform.position) : OnGround(transform.position);
            FlyPark();
            if (!_going) { _bars.Set(0); _stand.Set(0); }
            AtRest();
            _speed = _pitch = _accel = _yawRate = _lastSpeed = _pedal = 0; _push = 9f; _nose.Set(0); _lean.Set(0); _axled = false; _footDown.Set(1); _wasOn = false; _over.Set(Quaternion.identity);
            _going = false; _parked = true;
            _rest = _settled = transform.position;
            if (_noise != null) _noise.Stop();
            LetBodiesGo();
        }

        Quaternion Rolled(Piece wheel) => Quaternion.AngleAxis(_rolled / Mathf.Max(0.02f, wheel.at.y) * Mathf.Rad2Deg % 360f, _right);
        /// <summary>Got off, its stand comes down and its bars come round to the front: nothing else of it moves any more.</summary>
        void AtRest()
        {
            var steer = _steers ? Quaternion.AngleAxis(_steer, _headAxis) : Quaternion.identity; var steer2 = _forked ? Quaternion.AngleAxis(_steer, _head2Axis) : Quaternion.identity;
            foreach (var kv in _pieces)
            {
                var p = kv.Value; Vector3 lp = p.at; Quaternion lr = p.rot;
                switch (kv.Key)
                {
                    case "wheel_b": lp.y += _trB; if (!kind.hover) lr = Rolled(p) * lr; break;
                    case "wheel_f": lp.y += _trF; if (!kind.hover) lr = Rolled(p) * lr; if (_forked) { lp = _head2Top + steer2 * (lp - _head2Top); lr = steer2 * lr; } else if (_steers) { lp = _headTop + steer * (lp - _headTop); lr = steer * lr; } break;
                    case "fork": lp = _head2Top + steer2 * (lp - _head2Top); lr = steer2 * lr; break;
                    case "steer": case "needle": lp = _headTop + steer * (lp - _headTop); lr = steer * lr; break;
                    case "crank": case "crank2": lr = Quaternion.AngleAxis(_crank, _right) * lr; break;
                    case "pedal_l": case "pedal_r": lp = OnCrank("crank", lp); break;
                    case "pedal2_l": case "pedal2_r": lp = OnCrank("crank2", lp); break;
                    case "shaft": lr = Quaternion.AngleAxis(_crank * 1.4f, _right) * lr; break;
                    case "gear_l": case "gear_r": lr = Quaternion.AngleAxis(-_crank * 1.4f * 22f / 15f, _right) * lr; break;
                    case "stand": lr = Quaternion.AngleAxis(_stand * 82f, _right) * lr; break;
                }
                p.t.SetPositionAndRotation(transform.TransformPoint(lp), transform.rotation * lr);
            }
        }

        /// <summary>How far a hoverboard hangs over what is under it: a hand's breadth, breathing a little.</summary>
        public float Lift => kind == null || !kind.hover ? 0 : Mathf.SmoothStep(0, 1, _float) * (0.12f + Mathf.Sin(Time.time * 2.1f) * 0.007f);

        /// <summary>Let go of, a hoverboard sinks to the ground. (Its place is the ground already, for everybody: only what is
        /// seen of it comes down. Taken up or moved meanwhile, it is left to whoever has it.)</summary>
        void Settle()
        {
            bool taken = (transform.position - _settled).sqrMagnitude > 1e-6f && (transform.position - _rest).sqrMagnitude > 1e-6f;
            _float = taken ? 0 : Mathf.MoveTowards(_float, 0, Time.deltaTime * 1.7f);
            if (!taken) transform.position = _settled = _rest + Vector3.up * Lift;
            Under();
        }

        /// <summary>The light its rings throw on the ground.</summary>
        void Under()
        {
            if (_under == null)
            {
                if (_float <= 0) return;
                _under = new GameObject("under").AddComponent<Light>();
                _under.transform.SetParent(transform, false);
                _under.type = LightType.Point; _under.shadows = LightShadows.None; _under.range = 1.7f; _under.color = new Color(0.36f, 0.95f, 0.88f);
            }
            _under.enabled = _float > 0.01f;
            _under.transform.position = transform.position + Vector3.up * 0.1f;
            _under.intensity = _float * 0.055f;
        }

        Quaternion Facing(Vector3 f) => Quaternion.LookRotation(f, Vector3.up) * Quaternion.Inverse(Quaternion.LookRotation(_fwd, Vector3.up));

        void LetBodiesGo() { for (int i = 0; i < _posed.Length; i++) Free(i); }
        void Free(int seat)
        {
            var b = _posed[seat];
            _posed[seat] = null;
            if (b == null) return;
            if (seat != Wheeled && b.riding == _poses[PoseOf(seat)]) b.riding = null;
            foreach (var h in new[] { b.leftHand, b.rightHand }) { h.on = false; h.worldTarget = null; h.along = null; h.noBend = false; }
        }

        // ------------------------------------------------------------------ every frame

        bool Ignored(Collider c) => c.transform.IsChildOf(transform) || c is CharacterController || c.GetComponentInParent<FirstPersonController>() != null || c.GetComponentInParent<RemotePlayer>() != null;

        static readonly RaycastHit[] _hits = new RaycastHit[24];
        Vector3 OnGround(Vector3 at)
        {
            int n = Physics.RaycastNonAlloc(at + Vector3.up * 0.7f, Vector3.down, _hits, 1.6f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue; float y = at.y;
            for (int i = 0; i < n; i++) if (_hits[i].distance < best && !Ignored(_hits[i].collider)) { best = _hits[i].distance; y = _hits[i].point.y; }
            if (kind != null && kind.hover && World.Water.Over(at, out float sea, out _) && sea > y && sea < at.y + 0.7f) y = sea;
            at.y = y;
            return at;
        }

        void LateUpdate()
        {
            using var tookHere = Hitches.Took("bikes");
            if (kind == null || placed == null) return;
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            bool wheeled = false;
            bool on = Who(Rider, out var root, out var body, out bool mine);
            if (!on) on = wheeled = Who(Wheeled, out root, out body, out mine);
            if (_free) { if (!on) { AloneStep(dt); return; } Ends(); }
            if (!on)
            {
                if (_parked) { if (_float > 0) Settle(); if (_stand > 0 || _steer != 0) { _stand.To(0, 0.4f, dt); _bars.To(0, 1.6f, 0.8f, dt); if (Mathf.Abs(_bars.x) < 0.02f && Mathf.Abs(_bars.v) < 0.1f) _bars.Set(0); AtRest(); } return; }
                // whoever had it is gone (their game closed): it stays where it was, and the host keeps that
                if (!_going) return;
                Free(Rider); Free(Wheeled);
                _alone += dt;
                var now = HouseLayout.Current(placed.key);
                if ((now.pos - _from).sqrMagnitude > 1e-6f || Quaternion.Angle(now.rot, _fromRot) > 25f && Lies(now.rot))      // they said where they left it
                {
                    // (jumped off as it went: it rolls there and lies down here too)
                    float way = Vector3.Distance(now.pos, transform.position); if (way < 22f && (Lies(now.rot) || way > 1.2f && _speed > 1.5f && !kind.fly && Outside(now.pos))) { SetOff(transform.rotation * _fwd, now.pos, now.rot, false); AloneStep(dt); return; }
                    transform.SetPositionAndRotation(now.pos, now.rot); Park(); return;
                }
                if (_alone < 1.5f) return;
                Park();
                if (Kitchen.Decides && (now.pos - transform.position).sqrMagnitude > 0.01f) Commit(placed);
                return;
            }
            _alone = 0;
            var f = root.forward; f.y = 0; f.Normalize();
            var r = Vector3.Cross(Vector3.up, f);
            var at = root.position;
            // on a ramp, in the air off one, on a rail (Player/FirstPersonController.Skate.cs): it stands on the surface, not the level
            SkateShow sk = default;
            if (!wheeled) { if (mine && Me != null) sk = Me.Skate; else if (root.TryGetComponent<RemotePlayer>(out var far)) sk = far.skate; }
            Vector3 skUp = Vector3.up, skFwd = f;
            if (sk.on)
            {
                skUp = sk.up.sqrMagnitude > 0.01f ? sk.up.normalized : Vector3.up;
                skFwd = sk.fwd - Vector3.Dot(sk.fwd, skUp) * skUp;
                skFwd = skFwd.sqrMagnitude > 0.01f ? skFwd.normalized : (f - Vector3.Dot(f, skUp) * skUp).normalized;
            }
            _sk = sk;
            if (wheeled) at += r * (kind.fly ? 0.68f : 0.46f) + f * 0.2f;
            if (!_going)
            {
                _going = true; _parked = false;
                { var was = HouseLayout.Current(placed.key); _from = was.pos; _fromRot = was.rot; } _wasRot = transform.rotation; _lifted = Lies(_wasRot);      // (it lay on its side: it is lifted up under whoever gets on)
                _lastAt = at; _lastYaw = root.eulerAngles.y; _speed = _lastSpeed = 0; _axled = false;
            }

            // how fast, which way it is turning
            var step = at - _lastAt; _lastAt = at;
            float moved = Vector3.Dot(step, sk.on ? skFwd : f);
            if (Mathf.Abs(moved) > 2f) moved = 0;      // (jumped from one place to another)
            float yaw = root.eulerAngles.y;
            float turned = Mathf.DeltaAngle(_lastYaw, yaw); _lastYaw = yaw;
            float k = 1f - Mathf.Exp(-10f * dt);
            _speed = Mathf.Lerp(_speed, moved / dt, k);
            _yawRate = Mathf.Lerp(_yawRate, turned / dt, 1f - Mathf.Exp(-16f * dt));
            _accel = Mathf.Lerp(_accel, (_speed - _lastSpeed) / dt, 1f - Mathf.Exp(-5f * dt)); _lastSpeed = _speed;
            if (kind.fly) FlyFirst(at, Mathf.Abs(step.y) > 3f ? 0 : step.y / dt, mine, wheeled, dt);
            bool air = InAir || sk.on && (sk.air || sk.grind);
            _rolled += air ? moved * 0.15f : moved;
            bool rolling = Mathf.Abs(_speed) > 0.35f;
            float quick = Mathf.InverseLerp(1.5f, 5f, Mathf.Abs(_speed));
            // over into a bend by as much as it takes to hold it, a little past, and still. (hz, damp: Moving/Springs.cs)
            float wantRoll = wheeled ? 0 : Springs.Soft(-Mathf.Atan(_speed * _yawRate * Mathf.Deg2Rad / 9.81f) * Mathf.Rad2Deg * 0.95f, 36f) * (kind.hover ? 0.7f : kind.board ? 0.4f : 1f);
            // hardly moving, nobody holds a bicycle quite straight: a slow wander of the bars, gone when it stands and when it goes
            float slow = wheeled || kind.board || air ? 0 : Mathf.InverseLerp(0.3f, 0.7f, _speed) * Mathf.InverseLerp(2.4f, 1.2f, _speed); _wander += dt * 0.75f;
            float off = slow > 0 ? (Mathf.PerlinNoise(_wander, _headTop.x + 3.7f) - 0.5f) * slow : 0;
            _lean.To(wantRoll - off * 2.4f, kind.board ? 2.3f : 1.9f, 0.65f, dt);
            float wantSteer = Mathf.Clamp(Mathf.Atan2(_base * _yawRate * Mathf.Deg2Rad, Mathf.Max(Mathf.Abs(_speed), 0.6f)) * Mathf.Rad2Deg * 1.3f, -38f, 38f);
            // (a bicycle is steered into a bend by a touch the other way first, which lets it fall into its lean; and out of it alike)
            if (!wheeled && !kind.board && !air) wantSteer += Mathf.Clamp(_lean.v * 0.05f, -5f, 5f) * quick;
            _bars.To(Mathf.Clamp(wantSteer + off * 9f, -38f, 38f), 3.4f, 0.75f, dt);
            _stand.To(1f, 0.45f, dt);

            // on the road: both wheels on the ground
            float travelF = 0, travelB = 0;      // (how far each wheel stands from its place on the frame, up)
            if (sk.on) { _pitch = -Mathf.Asin(Mathf.Clamp(skFwd.y, -1f, 1f)) * Mathf.Rad2Deg; _axled = false; }
            else if (air) { _pitch = Mathf.Lerp(_pitch, Mathf.Clamp(-Mathf.Atan2(_vy, Mathf.Max(_speed, 3f)) * Mathf.Rad2Deg * 0.6f, -20f, 16f) - _flare.x * 6f, 1f - Mathf.Exp(-3f * dt)); Axles(at.y); }
            else at.y = OnWheels(at, f, step.y / dt, dt, out travelF, out travelB);
            _nose.To(kind.hover && !air ? Mathf.Clamp(_accel * 1.7f, -8f, 8f) : 0, 1.5f, 0.6f, dt);      // (its nose goes down to gather speed, and up to brake)
            var level = Quaternion.LookRotation(f, Vector3.up) * Quaternion.Euler(_pitch + (sk.on ? 0 : _nose.x), 0, 0);      // the way it faces, along the ground
            if (sk.on)
            {
                // across a rail; its front wheels up in a manual (about the back ones); laid over in a tabletop
                level = Quaternion.LookRotation(skFwd, skUp) * Quaternion.Euler(0, sk.turn, 0) * Quaternion.Euler(-sk.nose, 0, 0);
                if (sk.nose > 0.5f) at += skUp * (Mathf.Sin(sk.nose * Mathf.Deg2Rad) * _base * 0.5f);
            }
            // onto a ramp and off it, up a rail and down: it comes over from the way it stood, it isn't thrown
            if (_wasOn && _wasSk != sk.on) { _over.x = _over.x * _wasLevel * Quaternion.Inverse(level); if (Quaternion.Angle(_over.x, Quaternion.identity) > 60f) _over.Set(Quaternion.identity); }
            if (_lifted) { _lifted = false; _over.Set(_wasRot * Quaternion.LookRotation(_fwd, Vector3.up) * Quaternion.Inverse(level)); }
            _wasSk = sk.on; _wasOn = true; _wasLevel = level;
            _over.To(Quaternion.identity, 2.6f, 1f, dt); level = _over.x * level;
            if (kind.hover)
            {
                _float = Mathf.MoveTowards(_float, wheeled ? 0.4f : 1f, dt * 2.2f);
                _crank = (_crank + dt * Mathf.Lerp(250f, 1500f, _float)) % 360f;
                at += skUp * Lift;
            }
            _part = Mathf.Lerp(_part, sk.on ? 0.5f : 1f, 1f - Mathf.Exp(-8f * dt));
            var frame = level * Quaternion.Euler(0, 0, _roll * _part + (sk.on ? sk.roll - sk.lean : 0));
            var own = Quaternion.Inverse(Quaternion.LookRotation(_fwd, Vector3.up));
            transform.SetPositionAndRotation(at, frame * own);

            // wheels, cranks, pedals, bars, stand
            var flat = sk.on ? frame * own : level * own;      // (a board leans on its trucks: its wheels stay flat on the ground)
            var steer = _steers ? Quaternion.AngleAxis(_steer, _headAxis) : Quaternion.identity;
            var steer2 = _forked ? Quaternion.AngleAxis(_steer, _head2Axis) : Quaternion.identity;
            var hands = steer;      // (where the hands are: the bars as they were before a barspin threw them round)
            if (sk.on && _steers && (Mathf.Abs(sk.bar) > 0.5f || Mathf.Abs(sk.whip) > 0.5f)) steer = Quaternion.AngleAxis(_steer + sk.bar - sk.whip, _headAxis);
            bool pedalling = !wheeled && !kind.Foot && _speed > 0.3f && _accel > -0.7f;
            _pedal = Mathf.MoveTowards(Mathf.Lerp(_pedal, pedalling ? 1f : 0f, 1f - Mathf.Exp(-7f * dt)), pedalling ? 1f : 0f, dt * 0.2f);      // (the legs take the weight up, and ease off)
            float wheelR = Mathf.Max(0.02f, _pieces["wheel_b"].at.y);
            if (air) pedalling = _pedalling;
            else _crank += _pedal * moved / wheelR * Mathf.Rad2Deg * kind.gear;
            foreach (var kv in _pieces)
            {
                var p = kv.Value; Vector3 lp = p.at; Quaternion lr = p.rot;
                switch (kv.Key)
                {
                    case "wheel_f":
                    case "wheel_b":
                        if (!kind.hover) lp.y += kv.Key == "wheel_f" ? travelF : travelB;
                        lr = Quaternion.AngleAxis(_rolled / Mathf.Max(0.02f, p.at.y) * Mathf.Rad2Deg % 360f, _right) * lr;
                        if (kind.hover) { lp = p.at; lr = Quaternion.AngleAxis(kv.Key == "wheel_f" ? _crank : -_crank, Vector3.up) * p.rot; break; }      // (a hoverboard's are fans: they lean with the deck and turn round their own middles)
                        if (kv.Key == "wheel_f" && _forked) { lp = _head2Top + steer2 * (lp - _head2Top); lr = steer2 * lr; }
                        else if (kv.Key == "wheel_f" && _steers) { lp = _headTop + steer * (lp - _headTop); lr = steer * lr; }
                        if (kind.board) { p.t.SetPositionAndRotation(at + flat * lp, flat * lr); continue; }
                        break;
                    case "fork": lp = _head2Top + steer2 * (lp - _head2Top); lr = steer2 * lr; break;
                    case "steer": lp = _headTop + steer * (lp - _headTop); lr = steer * lr; break;
                    case "crank": case "crank2": lr = Quaternion.AngleAxis(_crank, _right) * lr; break;
                    case "pedal_l": case "pedal_r": lp = OnCrank("crank", lp); break;
                    case "pedal2_l": case "pedal2_r": lp = OnCrank("crank2", lp); break;
                    case "needle": lp = _headTop + steer * (lp - _headTop); lr = steer * Needle(dt) * lr; break;
                    case "shaft": lr = Quaternion.AngleAxis(_crank * 1.4f, _right) * lr; break;
                    case "gear_l": case "gear_r": lr = Quaternion.AngleAxis(-_crank * 1.4f * 22f / 15f, _right) * lr; break;
                    case "stand": lr = Quaternion.AngleAxis(_stand * 82f, _right) * lr; break;
                }
                p.t.SetPositionAndRotation(transform.TransformPoint(lp), transform.rotation * lr);
            }

            if (kind.fly) FlyPieces(wheeled);
            if (kind.hover) Under();

            // the people
            if (wheeled) Wheel(body, frame, steer);
            else
            {
                Pose(Rider, body, frame, level, hands, rolling || air || sk.on, dt);
                foreach (int seat in Places)
                if ((seat == Third ? HasThird : HasSecond) && Who(seat, out var root2, out var body2, out _))
                {
                    // (they go where the ride goes: not where their own game last said they were)
                    root2.SetPositionAndRotation(at, Quaternion.LookRotation(f, Vector3.up));
                    Pose(seat, body2, frame, level, hands, rolling || air || sk.on, dt);
                }
                else Free(seat);
            }
            // a trick: the board turns under the feet (the body was posed on it as it stood), a scooter's deck whips round its bars
            if (sk.on && (Mathf.Abs(sk.flip) > 0.5f || Mathf.Abs(sk.shove) > 0.5f))
            {
                var mid = (_pieces["wheel_f"].at + _pieces["wheel_b"].at) * 0.5f; mid.y = Mathf.Max(mid.y, 0.06f);
                var pivot = transform.TransformPoint(mid);
                var q = frame * Quaternion.Euler(0, sk.shove, 0) * Quaternion.Euler(0, 0, sk.flip) * Quaternion.Inverse(frame);
                float under = Mathf.Sin(Mathf.Clamp01(Mathf.Max(Mathf.Abs(sk.flip), Mathf.Abs(sk.shove)) / 360f) * Mathf.PI) * 0.1f;      // (it drops away from the feet as it turns)
                transform.SetPositionAndRotation(pivot + q * (transform.position - pivot) - frame * Vector3.up * under, q * transform.rotation);
            }
            if (sk.on && _steers && Mathf.Abs(sk.whip) > 0.5f)
            {
                var pivot = transform.TransformPoint(_headTop); var axis = transform.TransformDirection(_headAxis);
                var q = Quaternion.AngleAxis(sk.whip, axis);
                transform.SetPositionAndRotation(pivot + q * (transform.position - pivot), q * transform.rotation);
            }
            Noise(kind.hover || rolling && !air || air && pedalling || sk.on && sk.grind, pedalling, !kind.hover && sk.on && sk.grind);
        }
        static readonly int[] Places = { Passenger, Third };

        // Two ends stand on the ground, each on its wheel: the wheels take the ground as it comes, and the frame with everybody on it comes after, a
        // little softer (so a kerb is a give of the knees, not a jump). There is no more way in it than a fork and a tire have.
        Spring _wheelF, _wheelB, _endF, _endB; bool _axled, _wasSk, _wasOn; SpringTurn _over = new SpringTurn(Quaternion.identity); Quaternion _wasLevel = Quaternion.identity;
        /// <summary>Off the ground: both ends are where the frame has them, falling as it falls.</summary>
        void Axles(float y)
        {
            float half = Mathf.Sin(-_pitch * Mathf.Deg2Rad) * _base * 0.5f; float v = Mathf.Clamp(_vy, -4f, 4f);
            _wheelF.x = _endF.x = y + half; _wheelB.x = _endB.x = y - half; _wheelF.v = _wheelB.v = _endF.v = _endB.v = v; _axled = true;
        }
        float OnWheels(Vector3 at, Vector3 f, float vy, float dt, out float travelF, out float travelB)
        {
            travelF = travelB = 0; float half = _base * 0.5f; var ahead = f * Mathf.Clamp(_speed * 0.03f, -0.1f, 0.25f);      // (a wheel is round: it begins to climb a little before)
            float gf = OnGround(at + f * half + ahead).y, gb = OnGround(at - f * half + ahead).y;
            // (over an edge the one ray falls away: no steeper than it can stand)
            float mid = Mathf.Abs((gf + gb) * 0.5f - at.y) < 0.45f ? (gf + gb) * 0.5f : at.y, tip = Mathf.Clamp((gf - gb) * 0.5f, -half * 0.445f, half * 0.445f); gf = mid + tip; gb = mid - tip;
            if (!_axled || Mathf.Abs(mid - (_wheelF.x + _wheelB.x) * 0.5f) > 0.6f) { _wheelF.Set(gf); _wheelB.Set(gb); _endF.Set(gf); _endB.Set(gb); _axled = true; }
            float climb = _speed * Mathf.Clamp((_wheelF.x - _wheelB.x) / _base, -0.4f, 0.4f);      // (up a hill it goes up with it, and doesn't trail)
            float hz = kind.hover ? 2.2f : 8f, damp = kind.hover ? 0.7f : 0.9f;
            _wheelF.x = Follow.To(_wheelF.x, gf, climb, ref _wheelF.v, hz, damp, dt); _wheelB.x = Follow.To(_wheelB.x, gb, climb, ref _wheelB.v, hz, damp, dt);
            if (kind.board) { _endF = _wheelF; _endB = _wheelB; }
            else
            {
                float dive = kind.scooter ? 0 : Mathf.Clamp(_accel * 0.0032f, -0.024f, 0.010f);      // (braking, the fork goes in; pulling away it comes out)
                End(ref _endF, _wheelF, dive, 2.7f, 0.55f, 0.045f, climb, dt); End(ref _endB, _wheelB, 0, 4.5f, 0.75f, 0.014f, climb, dt);
                travelF = _wheelF.x - _endF.x; travelB = _wheelB.x - _endB.x;
            }
            _pitch = -Mathf.Atan2(_endF.x - _endB.x, _base) * Mathf.Rad2Deg;
            return (_endF.x + _endB.x) * 0.5f;
        }
        static void End(ref Spring end, in Spring wheel, float way, float hz, float damp, float most, float climb, float dt)
        {
            end.x = Follow.To(end.x, wheel.x + way, climb, ref end.v, hz, damp, dt); float off = end.x - wheel.x;
            if (Mathf.Abs(off) > most) { end.x = wheel.x + Mathf.Sign(off) * most; end.v = off > 0 ? Mathf.Min(end.v, wheel.v) : Mathf.Max(end.v, wheel.v); }      // (all the way in, or out: the wheel takes it along)
        }

        Vector3 Down(Vector3 at) { at.y = Under(at); return at; }

        Vector3 OnCrank(string crank, Vector3 lp)
        {
            if (!_pieces.TryGetValue(crank, out var c)) return lp;
            var mid = c.at;
            return mid + Quaternion.AngleAxis(_crank, _right) * (lp - mid);
        }

        Vector3 Mark(string name, Quaternion steer, bool turns)
        {
            if (!_marks.TryGetValue(name, out var m)) return transform.position;
            if (turns && _steers) m = _headTop + steer * (m - _headTop);
            return transform.TransformPoint(m);
        }

        void Hand(AvatarBody.HandControl c, Vector3 at, Vector3 along, float grip)
        {
            c.on = true; c.worldTarget = at; c.along = along; c.grip = grip; c.noBend = true;
        }

        void Wheel(AvatarBody body, Quaternion frame, Quaternion steer)
        {
            if (_posed[Wheeled] != body) { Free(Wheeled); _posed[Wheeled] = body; }
            if (body == null || kind.board) return;
            Hand(body.rightHand, Mark("grip_l", steer, true), frame * Vector3.forward, 0.8f);      // (the bike is on their right: its near handlebar)
        }

        void Pose(int seat, AvatarBody body, Quaternion frame, Quaternion level, Quaternion steer, bool rolling, float dt)
        {
            if (_posed[seat] != body) { Free(seat); _posed[seat] = body; }
            if (body == null) return;
            var pose = _poses[PoseOf(seat)];
            body.riding = pose;
            Vector3 fw = frame * Vector3.forward, rt = frame * Vector3.right, up = frame * Vector3.up;
            pose.frame = frame; pose.turn = 0; pose.standing = false; pose.lean = kind.lean; pose.reach = true;
            pose.leftToe = pose.rightToe = 0; pose.leftFrame = pose.rightFrame = frame;

            if (kind.Foot) { Standing(pose, body, frame, level, steer, rolling, dt); return; }

            if (Carried(seat) && SeatMark(seat) == "ride")      // sitting in the box of the cargo bike, or the basket
            {
                pose.seat = Mark("ride", steer, false); pose.lean = 2f; pose.reach = false;
                var feet = Mark("ride_feet", steer, false);
                pose.left = feet - rt * 0.1f; pose.right = feet + rt * 0.1f;
                float size = body.HipHeight / 0.85f;
                Hand(body.leftHand, pose.seat + fw * 0.34f * size - rt * 0.13f + up * 0.2f * size, rt, 0.12f);
                Hand(body.rightHand, pose.seat + fw * 0.34f * size + rt * 0.13f + up * 0.2f * size, -rt, 0.12f);
                return;
            }
            bool second = seat == Passenger;
            pose.seat = Mark(second ? "seat2" : "seat", steer, false);
            string ped = second ? "pedal2_" : "pedal_";
            bool pegs = second && !_pieces.ContainsKey(ped + "l");      // (no pedals of their own: feet on the pegs)
            pose.left = pegs ? Mark("peg2_l", steer, false) : _pieces[ped + "l"].t.position + up * 0.014f;
            pose.right = pegs ? Mark("peg2_r", steer, false) : _pieces[ped + "r"].t.position + up * 0.014f;
            // (standing still, the rider's left foot is on the ground)
            if (!second)
            {
                float down = _footDown.To(rolling ? 0 : 1, 0.38f, dt);
                if (down > 0)
                {
                    var l = OnGround(pose.seat - rt * 0.28f + fw * 0.1f);
                    if (pose.seat.y - l.y < body.HipHeight * 1.12f) { pose.left = Vector3.Lerp(pose.left, l, down) - rt * (Mathf.Sin(down * Mathf.PI) * 0.05f); pose.leftFrame = Quaternion.Slerp(frame, level, down); }
                }
            }
            // braking, the arms take the weight and the back comes up; gathering speed it goes down to it; in a bend the hips go to the inside
            pose.lean = Mathf.Max(0, kind.lean + Springs.Soft(_accel * 1.5f, 7f) + _sk.crouch * 14f); pose.seat -= rt * (_roll * 0.0011f);
            string g = second ? "grip2_" : "grip_";
            Vector3 gl = Mark(g + "l", steer, !second), gr = Mark(g + "r", steer, !second);
            Vector3 al = kind.bar == 's' ? (fw * 0.8f + rt * 0.6f).normalized : kind.bar == 'd' ? (fw + up * 0.5f).normalized : rt;
            Vector3 ar = kind.bar == 's' ? (fw * 0.8f - rt * 0.6f).normalized : kind.bar == 'd' ? (fw + up * 0.5f).normalized : -rt;
            Hand(body.leftHand, gl, al, 0.8f);
            Hand(body.rightHand, gr, ar, 0.8f);
        }

        /// <summary>On a board (sideways, arms out for balance) or a scooter (facing the way they go, holding the bars),
        /// pushing off with the back foot now and then while they are going.</summary>
        void Standing(AvatarBody.RidingPose pose, AvatarBody body, Quaternion frame, Quaternion level, Quaternion steer, bool rolling, float dt)
        {
            Vector3 fw = frame * Vector3.forward, rt = frame * Vector3.right, up = frame * Vector3.up;
            float size = body.HipHeight / 0.85f;
            // a push lasts most of a second; they come quicker while gathering speed, and stop when slowing down
            bool going = _speed > 0.25f && _accel > -0.6f;
            bool busy = _sk.on && (_sk.air || _sk.grind || _sk.nose > 3f || (frame * Vector3.up).y < 0.94f) || _sk.crouch > 0.02f;      // (no foot comes off to push on a ramp, in the air, or crouched to hop)
            if (busy || kind.hover) { going = false; if (_push > 0.8f) _push = 9f; rolling = true; }      // (a hoverboard goes by itself: both feet stay on)
            float held = _busyNow.To(busy ? 1 : 0, 0.16f, dt);      // (a push cut short: the foot comes back on, quickly)
            float gap = _accel > 0.5f ? 0.95f : 2.6f;
            _push += dt;
            if (going && _push > gap) _push = 0;
            float q = Mathf.Clamp01(_push / 0.8f);
            float off = Mathf.SmoothStep(0, 1, Mathf.Clamp01(q / 0.22f)) * Mathf.SmoothStep(0, 1, Mathf.Clamp01((1f - q) / 0.25f)) * (1f - held);      // how far the foot is off the board
            pose.standing = true; pose.reach = kind.scooter;
            pose.turn = kind.scooter ? 12f : Mathf.Lerp(72f, 18f, off);
            pose.lean = kind.scooter ? 8f + off * 8f : kind.hover ? 6f + Mathf.Clamp(_accel * 2.4f, -9f, 13f) : 6f + off * 12f;
            pose.bend = 0.06f + off * 0.06f + Mathf.Abs(_roll) * 0.004f + _sk.crouch * 0.24f;
            Vector3 front = Mark("foot_f", steer, false), back = Mark("foot_b", steer, false);
            var turned = frame * Quaternion.Euler(0, kind.scooter ? 8f : Mathf.Lerp(62f, 12f, off), 0);
            var side = rt * (kind.scooter ? 0.17f : 0.2f);
            var ground = OnGround((front + back) * 0.5f + side);
            float sweep = Mathf.Clamp01((q - 0.18f) / 0.55f);
            var down = ground + fw * Mathf.Lerp(0.26f, -0.42f, sweep) + Vector3.up * (Mathf.Max(0, sweep - 0.85f) * 0.5f);
            pose.left = front; pose.leftFrame = turned;
            pose.right = Vector3.Lerp(back, down, off) + up * (Mathf.Sin(off * Mathf.PI) * 0.06f);
            pose.rightFrame = Quaternion.Slerp(frame * Quaternion.Euler(0, kind.scooter ? 10f : 80f, 0), level, off);
            pose.rightToe = off * Mathf.Lerp(0f, 30f, sweep);
            float down1 = _footDown.To(!rolling && !going ? 1 : 0, 0.38f, dt);
            if (down1 > 0)      // standing still: one foot down beside it
            {
                pose.right = Vector3.Lerp(pose.right, ground, down1) + up * (Mathf.Sin(down1 * Mathf.PI) * 0.05f); pose.rightFrame = Quaternion.Slerp(pose.rightFrame, level, down1); pose.rightToe *= 1f - down1;
                pose.turn = Mathf.Lerp(pose.turn, 10f, down1); pose.leftFrame = Quaternion.Slerp(pose.leftFrame, frame * Quaternion.Euler(0, 10f, 0), down1);
            }
            if (kind.scooter)
            {
                Hand(body.leftHand, Mark("grip_l", steer, true), rt, 0.8f);
                Hand(body.rightHand, Mark("grip_r", steer, true), -rt, 0.8f);
                return;
            }
            var mid = (front + back) * 0.5f + up * (body.HipHeight * 1.12f - _sk.crouch * 0.24f * size);
            float sway = Mathf.Sin(Time.time * 1.7f) * 0.03f + Springs.Soft(_lean.v * 0.0012f, 0.12f);      // (thrown over, the arms go out against it)
            Hand(body.leftHand, mid + (fw * 0.36f + rt * 0.1f) * size + up * (0.06f + sway - _roll * 0.006f), up, 0.1f);
            Hand(body.rightHand, mid + (-fw * 0.33f + rt * 0.14f) * size + up * (0.02f - sway + _roll * 0.006f), up, 0.1f);
            // a grab: a hand down on the board's edge (toe side between the feet, heel side, or the tail)
            var deck = (front + back) * 0.5f;
            if (_sk.grab == 1) Hand(body.rightHand, deck + rt * 0.11f - fw * 0.05f, fw, 0.9f);
            else if (_sk.grab == 2) Hand(body.leftHand, deck - rt * 0.11f + fw * 0.05f, fw, 0.9f);
            else if (_sk.grab == 3) Hand(body.rightHand, back - fw * 0.16f, rt, 0.9f);
        }

        /// <summary>Where my eyes are above the ground while I ride (until my own model says better).</summary>
        public float EyeAbove(float eyeHeight, int seat)
        {
            if (kind.Foot) return eyeHeight + 0.06f + (kind.hover ? 0.12f : 0);
            return _marks.TryGetValue(SeatMark(seat), out var s) ? s.y + eyeHeight * 0.46f : eyeHeight;
        }

        /// <summary>How far ahead of its middle it reaches.</summary>
        public float Front => _front;
        public float HeadingNow { get { var f = transform.rotation * _fwd; return Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg; } }

        /// <summary>How far over it leans (degrees, + to its right).</summary>
        public float LeanNow => -_lean.x;

        /// <summary>For checking: how far the back wheel is off the road (its middle should be its own radius above it): how
        /// far the wheel is from where it was made on the frame, and how far the frame is from the height it is held at on
        /// the road, which is the ground under its two wheels (not the ground under its middle: across a kerb or a hump
        /// that is another height, and a bicycle standing right would read as off the road).</summary>
        public float WheelOff => kind == null ? 0 : WheelLoose + Mathf.Abs(WheelGround + Lift - transform.position.y);
        /// <summary>For checking: how far the back wheel has come from its place on the frame.</summary>
        public float WheelLoose => kind == null ? 0 : Mathf.Abs(Vector3.Dot(_pieces["wheel_b"].t.position - transform.position, transform.up) - _pieces["wheel_b"].at.y);
        /// <summary>For checking: the height of the ground under its two wheels, and under its middle.</summary>
        public float WheelGround { get { var f = transform.rotation * _fwd; f.y = 0; f = f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward; return (OnGround(transform.position + f * _base * 0.5f).y + OnGround(transform.position - f * _base * 0.5f).y) * 0.5f; } }
        public float MiddleGround => OnGround(transform.position).y;

        /// <summary>For checking: what its pieces and rider are doing.</summary>
        public string Report()
        {
            var b = _posed[0];
            string feet = "no body";
            if (b != null && b.Animator != null && b.Animator.isHuman)
            {
                var pose = _poses[0];
                Vector3 hip = b.Animator.GetBoneTransform(HumanBodyBones.Hips).position;
                feet = $"hips {(hip - pose.seat).magnitude:0.00} m from the saddle, feet miss by {b.RideMiss.x:0.00} and {b.RideMiss.y:0.00}, hands by {b.leftHand.miss:0.00} and {b.rightHand.miss:0.00}, back leans {b.RideLean:0}";
            }
            return $"{kind.id}: {_speed:0.0} m/s, steer {_steer:0}, roll {_roll:0}, crank {_crank:0}, rolled {_rolled:0.0} m; {feet}";
        }

        // ------------------------------------------------------------------ its sound

        static AudioClip _tick, _rumble, _scrape, _hum;
        AudioClip Goes() => kind.hover ? _hum != null ? _hum : _hum = Hum() : kind.Foot ? _rumble != null ? _rumble : _rumble = Rumble() : _tick != null ? _tick : _tick = Ticks();
        void Noise(bool rolling, bool pedalling, bool grinding = false)
        {
            if (!rolling) { if (_noise != null && _noise.isPlaying) _noise.volume = Mathf.MoveTowards(_noise.volume, 0, Time.deltaTime * 2f); return; }
            if (_noise == null)
            {
                _noise = gameObject.AddComponent<AudioSource>();
                _noise.clip = Goes();
                _noise.loop = true; _noise.spatialBlend = 1f; _noise.minDistance = 1.2f; _noise.maxDistance = 22f; _noise.rolloffMode = AudioRolloffMode.Linear; _noise.volume = 0;
            }
            // along a rail or a lip: wood and steel on steel, in place of the wheels
            var clip = grinding ? _scrape != null ? _scrape : _scrape = Scrape() : Goes();
            if (_noise.clip != clip) { _noise.clip = clip; _noise.volume *= 0.5f; _noise.Play(); }
            if (!_noise.isPlaying) _noise.Play();
            float v = Mathf.Clamp01(Mathf.Abs(_speed) / kind.top);
            _noise.pitch = grinding ? Mathf.Lerp(0.8f, 1.25f, v) : kind.hover ? Mathf.Lerp(0.86f, 1.32f, v) : Mathf.Lerp(0.6f, 1.5f, v);
            float want = grinding ? (Mathf.Abs(_speed) < 0.3f ? 0f : 0.1f + v * 0.3f) : kind.hover ? 0.045f + v * 0.12f : kind.Foot ? 0.1f + v * 0.3f : pedalling ? 0.03f : 0.05f + v * 0.12f;      // (a freewheel ticks when you stop pedalling; stopped on a lip, a grind is silent)
            _noise.volume = Mathf.MoveTowards(_noise.volume, want, Time.deltaTime);
        }

        /// <summary>A freewheel: small metal clicks, evenly, over the soft hiss of tyres.</summary>
        static AudioClip Ticks()
        {
            const int rate = 44100; int n = rate; var d = new float[n]; var rng = new System.Random(3); float low = 0;
            for (int i = 0; i < n; i++)
            {
                low += ((float)rng.NextDouble() * 2 - 1 - low) * 0.15f;
                float t = i % (rate / 18) / (float)rate;
                d[i] = low * 0.12f + Mathf.Sin(2 * Mathf.PI * 3900f * t) * Mathf.Exp(-t * 900f) * 0.5f + Mathf.Sin(2 * Mathf.PI * 2300f * t) * Mathf.Exp(-t * 600f) * 0.25f;
            }
            return Clip("freewheel", d, rate);
        }

        /// <summary>Two fans in their rings: a soft low chord with air going through it.</summary>
        static AudioClip Hum()
        {
            const int rate = 44100; int n = rate * 2; var d = new float[n]; var rng = new System.Random(17); float a = 0, b = 0;
            for (int i = 0; i < n + 4000; i++)
            {
                float w = (float)rng.NextDouble() * 2 - 1, t = i / (float)rate;
                a += (w - a) * 0.09f; b += (w - b) * 0.012f;      // (a - b: the air)
                float beat = 0.8f + 0.2f * Mathf.Sin(2 * Mathf.PI * 1.5f * t);      // (whole turns in two seconds, as every tone here: its end runs into its start)
                float s = (Mathf.Sin(2 * Mathf.PI * 98f * t) * 0.34f + Mathf.Sin(2 * Mathf.PI * 147f * t) * 0.2f + Mathf.Sin(2 * Mathf.PI * 196.5f * t) * 0.13f + Mathf.Sin(2 * Mathf.PI * 392f * t) * 0.04f) * beat + (a - b) * 0.55f;
                if (i < n) d[i] += s * Mathf.Min(1f, i / 4000f); else d[i - n] += s * (1f - (i - n) / 4000f);
            }
            return Clip("fans", d, rate);
        }

        /// <summary>Hard little wheels on tarmac: a low rumble with a grain to it.</summary>
        static AudioClip Rumble()
        {
            const int rate = 44100; int n = rate * 2; var d = new float[n]; var rng = new System.Random(5); float a = 0, b = 0;
            for (int i = 0; i < n + 4000; i++)
            {
                float w = (float)rng.NextDouble() * 2 - 1;
                a += (w - a) * 0.03f; b += (w - b) * 0.2f;
                float s = a * 2.4f + (b - a) * 0.35f;
                if (i < n) d[i] += s * Mathf.Min(1f, i / 4000f); else d[i - n] += s * (1f - (i - n) / 4000f);      // (its end runs into its start)
            }
            return Clip("wheels", d, rate);
        }

        /// <summary>Wood and steel dragged along steel: a rough hiss with a grain and a faint ring in it.</summary>
        static AudioClip Scrape()
        {
            const int rate = 44100; int n = rate * 2; var d = new float[n]; var rng = new System.Random(11); float a = 0, b = 0;
            for (int i = 0; i < n + 4000; i++)
            {
                float w = (float)rng.NextDouble() * 2 - 1, t = i / (float)rate;
                a += (w - a) * 0.45f; b += (w - b) * 0.06f;      // (a: the hiss; b: its low part, taken away)
                float grain = 0.75f + 0.25f * Mathf.Sin(2 * Mathf.PI * 31f * t) * Mathf.Sin(2 * Mathf.PI * 7f * t);
                float s = (a - b) * 0.55f * grain + Mathf.Sin(2 * Mathf.PI * 2140f * t + a * 0.8f) * 0.05f + Mathf.Sin(2 * Mathf.PI * 3370f * t + b * 2f) * 0.03f;
                if (i < n) d[i] += s * Mathf.Min(1f, i / 4000f); else d[i - n] += s * (1f - (i - n) / 4000f);      // (its end runs into its start)
            }
            return Clip("grind", d, rate);
        }

        static AudioClip Clip(string name, float[] d, int rate)
        {
            var c = AudioClip.Create(name, d.Length, 1, rate, false);
            c.SetData(d, 0);
            return c;
        }

        public void Bell() { if (kind != null && kind.bell) { Games.Sounds.Play("ding", transform.position + Vector3.up, 0.5f, 1.9f); Games.Sounds.Play("ding", transform.position + Vector3.up, 0.35f, 1.92f); } }
    }
}
