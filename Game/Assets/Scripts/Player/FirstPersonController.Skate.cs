using System.Collections.Generic;
using Together.Build;
using Together.Net;
using Together.Park;
using UnityEngine;

namespace Together.Player
{
    /// <summary>What everyone is shown of somebody on a ramp or doing a trick (mine; the others send theirs).</summary>
    public struct SkateShow
    {
        /// <summary>on: wheels follow a ramp, the air or a rail (not the ground as a walker's feet do).</summary>
        public bool on, air, grind;
        public Vector3 up, fwd;
        /// <summary>Degrees: the board rolled over, turned under the feet, the bars spun, the frame whipped round, the whole
        /// thing laid flat in the air, the nose lifted; knees bent (0 to 1); leaning on a rail; the board across a rail.</summary>
        public float flip, shove, bar, whip, lean, nose, crouch, roll, turn;
        public byte grab;
    }

    /// <summary>One trick: what turns, how far, how long it takes, what it is worth.</summary>
    public class SkateTrick
    {
        public string id, name; public float flip, shove, bar, whip, lean, time = 0.5f; public int points;
        public bool board, bars, bike;      // who can do it: boards; a BMX or a scooter; any bicycle
    }

    /// <summary>
    /// Ramps and tricks (her asks of 2026-12-23: a skate park "so bikes and skateboards and unicycles can do it", and
    /// "make it so I can do tricks on the skateboard").
    ///
    /// On the ground a ride is moved as a walker is (FirstPersonController.Ride.cs). On a piece of the skate park, in
    /// the air off one, or on a rail, it is moved here instead: a point on the surface with a speed, which gravity adds
    /// to going down a slope and takes from going up; the surface's own curve turns it, so it goes up a quarter pipe to
    /// straight up and comes back down; past a lip it is in the air with the speed and the way it had, and comes down
    /// wherever that takes it. The body stands out from the surface, the head with it.
    ///
    /// Jump hops (an ollie on a board): held longer, higher. In the air the step keys do tricks (a board: kickflip,
    /// heelflip, shove-it, 360 flip, and two at once a varial; a BMX or a scooter: barspins, a tailwhip, a tabletop),
    /// the mouse turns me round (and turns further than on the ground, so a 360 fits in a jump), the mouse buttons grab
    /// the board. Run held near a rail, a ledge or a ramp's steel lip locks onto it and grinds along; held on the flat it
    /// is a manual (a wheelie). Left and Right keep the balance. Landing a trick half done, or sideways, is a fall.
    /// Tricks done one after another without rolling plainly in between add up and multiply.
    /// </summary>
    public partial class FirstPersonController
    {
        public enum SkateSet { None, Board, Bmx, Scooter, Bike, Heavy, Uni }
        /// <summary>Off: rides move as they always did, everywhere (Jump gets off one).</summary>
        public static bool SkateOn = true;

        public SkateSet SkateKind
        {
            get
            {
                if (!SkateOn) return SkateSet.None;
                if (OnUni) return SkateSet.Uni;
                if (!Steering || Riding.kind == null || Riding.kind.fly) return SkateSet.None;
                var k = Riding.kind;
                return k.board ? SkateSet.Board : k.scooter ? SkateSet.Scooter : k.id == "bike_bmx" ? SkateSet.Bmx
                    : k.id == "bike_tandem" || k.id == "bike_cargo" ? SkateSet.Heavy : SkateSet.Bike;
            }
        }

        public static readonly SkateTrick[] SkateTricks =
        {
            new SkateTrick { id = "kickflip", name = "Kickflip", flip = 360, time = 0.5f, points = 100, board = true },
            new SkateTrick { id = "heelflip", name = "Heelflip", flip = -360, time = 0.5f, points = 100, board = true },
            new SkateTrick { id = "shove", name = "Pop Shove-it", shove = 180, time = 0.42f, points = 90, board = true },
            new SkateTrick { id = "treflip", name = "360 Flip", flip = 360, shove = 360, time = 0.62f, points = 250, board = true },
            new SkateTrick { id = "varial", name = "Varial Kickflip", flip = 360, shove = 180, time = 0.55f, points = 180, board = true },
            new SkateTrick { id = "varialheel", name = "Varial Heelflip", flip = -360, shove = -180, time = 0.55f, points = 180, board = true },
            new SkateTrick { id = "barspin", name = "Barspin", bar = 360, time = 0.45f, points = 120, bars = true },
            new SkateTrick { id = "barspin_left", name = "Barspin", bar = -360, time = 0.45f, points = 120, bars = true },
            new SkateTrick { id = "tailwhip", name = "Tailwhip", whip = 360, time = 0.58f, points = 200, bars = true },
            new SkateTrick { id = "tabletop", name = "Tabletop", lean = 78, time = 0.75f, points = 110, bars = true, bike = true },
        };

        public static SkateTrick TrickNamed(string id) { foreach (var t in SkateTricks) if (t.id == id) return t; return null; }

        bool Can(SkateTrick t)
        {
            var k = SkateKind;
            return t != null && (k == SkateSet.Board ? t.board : k == SkateSet.Bmx || k == SkateSet.Scooter ? t.bars : k == SkateSet.Bike && t.bike);
        }

        // ------------------------------------------------------------------ what others can read

        /// <summary>My own mover has me (a ramp, the air, a rail), not the ground.</summary>
        public bool Skating => _sk;
        public bool SkateAir => _sk && !_skGround && !_skGrind;
        public bool Grinding => _sk && _skGrind;
        public bool OnRamp => _sk && _skGround && _skPiece != null;
        public bool Manualing => _manual;
        public SkateShow Skate => _show;
        /// <summary>How fast along the board (below 0: rolling backwards), and how fast in all.</summary>
        public float SkateSpeed => _sk ? (_skGround ? _skS : _skGrind ? _grS : _skV.magnitude) : 0f;
        public Vector3 SkateVelocity => _sk ? (_skGrind ? _grAlong * _grS : _skV) : Vector3.zero;
        /// <summary>Tricks: everything banked since I got on, the best run of them, how many falls.</summary>
        public int SkateScore { get; private set; }
        public int SkateBest { get; private set; }
        public int SkateBails { get; private set; }
        /// <summary>The run being put together now, and the last one finished ("Kickflip + 360: 600").</summary>
        public string SkateRun => string.Join(" + ", _combo);
        public string SkateLast { get; private set; } = "";
        /// <summary>The last thing that happened, in a few words (tests read it).</summary>
        public string LastSkate { get; private set; } = "";
        /// <summary>How high the last time in the air went above where it left (meters), and how long it lasted.</summary>
        public float LastAirHigh { get; private set; }
        public float LastAirFor { get; private set; }
        /// <summary>A fall for a bad landing (her choice on the card; the console's skate.falls turns it off: then only the run is lost).</summary>
        public static bool SkateFalls = true;
        /// <summary>What is written on the screen: 2 names and points, 1 names, 0 nothing.</summary>
        public static int SkateHud = 2;

        // ------------------------------------------------------------------ what tests and companions press
        /// <summary>Hop as soon as the wheels are down: held this long (seconds). Below 0: nothing asked.</summary>
        [System.NonSerialized] public float skHop = -1f;
        /// <summary>Do this trick as soon as there is air under the wheels.</summary>
        [System.NonSerialized] public string skTrick;
        /// <summary>The balance key (grind, manual), and leaning left (-1) or right (1) on it.</summary>
        [System.NonSerialized] public bool skBalance;
        [System.NonSerialized] public int skLean;
        /// <summary>Turn this many degrees while in the air (a spin).</summary>
        [System.NonSerialized] public float skSpin;

        // ------------------------------------------------------------------ how it is
        bool _sk, _skGround, _skGrind, _skSteep, _manual;
        Vector3 _skV, _skN = Vector3.up, _skF = Vector3.forward, _skUp = Vector3.up, _skAway;
        float _skS, _skAirFor, _skSpun, _skYawWas, _skCharge = -1f, _skViewTurn, _skFromY, _skTopY, _skKappa, _skPlain, _skNoRail, _skShown, _skLanded = -9f;
        ParkPiece _skPiece;
        SkateShow _show;
        // what is seen of it has weight: the nose comes up and goes down on a spring, a rail is stepped round to, and a landing is taken in the knees
        Moving.Spring _seeNose, _seeRoll, _seeTurn, _seeCrouch; Vector3 _skUpV;
        float SeeCrouch(float aim, float dt) { _seeCrouch.To(aim, 2.4f, 0.75f, dt); return Mathf.Clamp01(_seeCrouch.x); }
        SkateTrick _trick; float _trickT; int _trickSign = 1;
        string _keyPending; float _keyAt;
        byte _grab; float _grabFor;
        float _manBal, _manFor, _manSeed;
        readonly List<string> _combo = new List<string>(); int _comboPoints;
        // a rail
        ParkPiece.OnRail _rl; float _grS, _grBal, _grFor, _grYaw, _grSeed; Vector3 _grAlong; string _grName; int _grRate; bool _grStall;

        static readonly RaycastHit[] _skHits = new RaycastHit[32];

        /// <summary>The nearest thing a ray meets that is not me, what I ride, or somebody else.</summary>
        bool SkRay(Vector3 from, Vector3 dir, float far, out RaycastHit best)
        {
            best = default; float near = float.MaxValue, nearPark = float.MaxValue; RaycastHit park = default;
            int n = Physics.RaycastNonAlloc(from, dir, _skHits, far, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var h = _skHits[i];
                if (h.distance >= near && h.distance >= nearPark) continue;
                var t = h.collider.transform;
                if (t.IsChildOf(transform) || h.collider is CharacterController) continue;
                if (Riding != null && t.IsChildOf(Riding.transform)) continue;
                if (OnToy != null && t.IsChildOf(OnToy.transform)) continue;
                if (h.collider.GetComponentInParent<RemotePlayer>() != null || h.collider.GetComponentInParent<FirstPersonController>() != null) continue;
                if (h.distance < nearPark && ParkPiece.Of(h.collider) != null) { nearPark = h.distance; park = h; }
                if (h.distance < near) { near = h.distance; best = h; }
            }
            // (a ramp's flat lies in the same plane as the ground it stands on: of the two, the ramp is what wheels are on)
            if (nearPark <= near + 0.03f) best = park;
            return near < float.MaxValue;
        }

        static Vector3 OnPlane(Vector3 v, Vector3 n) => v - Vector3.Dot(v, n) * n;

        // ------------------------------------------------------------------ keys

        struct SkKeys { public bool push, brake, left, right, leftDown, rightDown, fwdDown, backDown, jumpHeld, jumpDown, balance, grabA, grabB; }

        SkKeys SkateKeys(bool active)
        {
            var k = new SkKeys();
            if (aiDriven || scripted)
            {
                k.push = aiMove.z > Mathf.Abs(_skS) + 0.2f || aiMove.z > 0.2f && !_sk; k.brake = aiMove.z < -0.1f;
                k.balance = skBalance; k.left = skLean < 0; k.right = skLean > 0;
                return k;
            }
            if (!active) return k;
            k.push = Controls.Held("forward"); k.brake = Controls.Held("back");
            k.left = Controls.Held("left"); k.right = Controls.Held("right");
            k.leftDown = Controls.Down("left"); k.rightDown = Controls.Down("right"); k.fwdDown = Controls.Down("forward"); k.backDown = Controls.Down("back");
            k.jumpHeld = Controls.Held("jump"); k.jumpDown = Controls.Down("jump");
            k.balance = Controls.Held("run");
            k.grabA = Controls.Held("fire"); k.grabB = Controls.Held("aim");
            return k;
        }

        /// <summary>In the air the mouse turns me further than it does on the ground (a whole turn fits in a jump).</summary>
        float SkateLookGain => SkateAir && SkateKind != SkateSet.None ? 2.2f : 1f;

        // ------------------------------------------------------------------ getting in and out of it

        float SkSpeedNow => OnUni ? _uniV : RideSpeed;
        float SkYawNow => OnUni ? _uniYaw : _rideYaw;

        /// <summary>For finding faults: every change of how I am moving is written to the log.</summary>
        public static bool SkateTrace;
        void Trace(string what) { if (SkateTrace) Debug.Log($"[SkTrace] {Time.time:0.00} {what} at {transform.position.x:0.00} {transform.position.y:0.00} {transform.position.z:0.00} s {_skS:0.0} n.y {_skN.y:0.00} piece {(_skPiece != null ? _skPiece.def.id : "none")}"); }

        void SkateEnter(bool ground, Vector3 n, float pop)
        {
            if (SkateTrace) Debug.Log($"[SkTrace] {Time.time:0.00} enter ground {ground} pop {pop:0.0} speed {SkSpeedNow:0.0} yaw {SkYawNow:0} at {transform.position.x:0.00} {transform.position.y:0.00} {transform.position.z:0.00}");
            var f = Quaternion.Euler(0, SkYawNow, 0) * Vector3.forward;
            _sk = true; _skGround = ground; _skGrind = false; _skSteep = false; _manual = false;
            _seeNose.Set(0); _seeRoll.Set(0); _seeTurn.Set(0); _skUpV = Vector3.zero;
            _skN = n; _skUp = Vector3.up; _skF = OnPlane(f, n).normalized; _skS = SkSpeedNow; _skV = _skF * _skS + Vector3.up * pop;
            _skPiece = null; _skKappa = 0; _skPlain = 0; _skYawWas = _yaw;
            if (!ground) AirBegins(false);
            _cc.enabled = false;
            _velocity = Vector3.zero; _fall = 0;
        }

        /// <summary>Back to the ground's own way of moving, where I am.</summary>
        void SkateLeave()
        {
            if (!_sk) return;
            Trace("leave");
            float s = _skGround ? _skS : _skGrind ? _grS : Vector3.Dot(_skV, Quaternion.Euler(0, SkYawNow, 0) * Vector3.forward);
            _sk = _skGround = _skGrind = _manual = false; _skPiece = null; _skCharge = -1f;
            _trick = null; _trickT = 0; _grab = 0; _show = default; _skViewTurn = 0;
            if (OnUni) _uniV = s; else RideSpeed = Mathf.Max(0f, s);
            if ((Riding != null && RideSeat == Ride.Rider) || OnUni) _cc.enabled = true;
            _fall = 0; _velocity = Vector3.zero;
        }

        /// <summary>Is there a ramp under the wheels, or right in front of them?</summary>
        bool RampHere(Vector3 p, Vector3 fwd, float speed, out RaycastHit under, out bool isUnder)
        {
            isUnder = false;
            if (SkRay(p + Vector3.up * 0.5f, Vector3.down, 0.68f, out under) && ParkPiece.Ridden(under, out _, out _)) { isUnder = true; return true; }
            float far = Mathf.Max(0.35f, Mathf.Abs(speed) * 0.12f + 0.3f);
            if (Mathf.Abs(speed) > 0.2f && SkRay(p + Vector3.up * 0.1f, fwd * Mathf.Sign(speed), far, out var ahead) && ParkPiece.Ridden(ahead, out _, out _)) return true;
            return false;
        }

        // ------------------------------------------------------------------ every frame

        /// <summary>A frame on a ride or the unicycle. True: this has moved me (the ground's way of moving is left out).
        /// accel, turn: the unicycle's own pedalling and twisting (a ride's come from the keys).</summary>
        bool SkateStep(bool active, float uniAccel = 0f, float uniTurn = 0f)
        {
            var kind = SkateKind;
            if (kind == SkateSet.None) { if (_sk) SkateLeave(); return false; }
            float dt = Time.deltaTime; if (dt <= 0f) return _sk;
            var keys = SkateKeys(active);
            bool hops = kind != SkateSet.Heavy;

            // the hop: held, it crouches; let go, it pops (higher the longer it was held)
            float pop = 0f;
            if (hops)
            {
                bool down = !_sk ? _cc.isGrounded : _skGround || _skGrind;
                if (skHop >= 0f && down) { pop = PopOf(kind, skHop); skHop = -1f; }
                else if (keys.jumpDown && down) _skCharge = 0f;
                else if (_skCharge >= 0f)
                {
                    _skCharge += dt;
                    if (!keys.jumpHeld) { if (down || _skAirFor < 0.18f) pop = PopOf(kind, _skCharge); _skCharge = -1f; }
                }
            }

            if (!_sk)
            {
                var p0 = transform.position; var f0 = Quaternion.Euler(0, SkYawNow, 0) * Vector3.forward;
                if (pop > 0f) { SkateEnter(false, Vector3.up, pop); Popped(kind, pop); }
                else if (_cc.isGrounded && RampHere(p0, f0, SkSpeedNow, out var under, out bool isUnder))
                {
                    SkateEnter(true, Vector3.up, 0f);
                    if (isUnder) { ParkPiece.Ridden(under, out _skPiece, out _skN); transform.position = under.point; _skF = OnPlane(_skF, _skN).normalized; }
                }
                else if (keys.balance && _cc.isGrounded && kind != SkateSet.Uni && kind != SkateSet.Heavy && Mathf.Abs(SkSpeedNow) > 1.5f && Time.time > _skManualTry
                         && SkRay(p0 + Vector3.up * 0.5f, Vector3.down, 0.7f, out var level) && level.normal.y > 0.97f)
                {
                    // the balance key while rolling on the level: up on the back wheels, wherever I am
                    _skManualTry = Time.time + 0.4f;
                    SkateEnter(true, Vector3.up, 0f); _skLanded = -1f;
                }
                else
                {
                    _show = default; _show.crouch = SeeCrouch(_skCharge >= 0f ? Mathf.Clamp01(_skCharge / 0.5f) : 0f, dt); if (_show.crouch < 0.004f) _show.crouch = 0;
                    ComboIdle(dt, true);
                    return false;
                }
            }

            if (_skGrind) GrindStep(kind, keys, dt, pop);
            else if (_skGround) GroundStep(kind, keys, dt, pop, uniAccel, uniTurn);
            else AirStep(kind, keys, dt);
            if (!_sk) return true;      // (left it this frame: a fall, or back on the plain ground)

            if (FellOut(transform.position)) { transform.position = _lastSafe + Vector3.up * 0.1f; SkateLeave(); return true; }

            // how it looks
            Vector3 wantUp = _skGrind ? Vector3.up : _skGround ? _skN : _skSteep ? _skN : Vector3.up;
            var tipped = Moving.Springs.To(_skUp, wantUp, ref _skUpV, _skGround ? 4.8f : 1.7f, 0.9f, dt); if (tipped.sqrMagnitude > 0.04f) _skUp = tipped.normalized; else { _skUp = wantUp; _skUpV = Vector3.zero; }
            var fl = new Vector3(_skF.x, 0, _skF.z);
            float yaw = fl.sqrMagnitude > 0.1f ? Mathf.Atan2(fl.x, fl.z) * Mathf.Rad2Deg : SkYawNow;
            if (OnUni) _uniYaw = yaw; else _rideYaw = yaw;
            if (OnUni) _uniV = _skGround ? _skS : _uniV; else RideSpeed = Mathf.Abs(SkateSpeed);
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            if (Mathf.Abs(_skViewTurn) > 0.01f) { float by = Mathf.Sign(_skViewTurn) * Mathf.Min(Mathf.Abs(_skViewTurn), 520f * dt); _yaw += by; _skViewTurn -= by; }
            if (_skGround && !OnUni && _skN.y > 0.6f && Mathf.Abs(_skViewTurn) < 1f) _yaw = yaw + Mathf.Clamp(Mathf.DeltaAngle(yaw, _yaw), -115f, 115f);
            _skYawWas = _yaw;
            Show(kind, dt);
            ComboIdle(dt, _skGround && !_manual && _trick == null);
            _velocity = Vector3.zero; _fall = 0;
            return true;
        }

        /// <summary>How hard a board or a bike hops, times the usual (the console's skate.pop).</summary>
        public static float SkatePop = 1f;

        static float PopOf(SkateSet kind, float held) => PopOf0(kind, held) * Mathf.Sqrt(Mathf.Max(0.05f, SkatePop));

        static float PopOf0(SkateSet kind, float held)
        {
            float t = Mathf.Clamp01((held - 0.08f) / 0.5f);
            switch (kind)
            {
                case SkateSet.Board: return Mathf.Lerp(3.3f, 5.5f, t);
                case SkateSet.Scooter: return Mathf.Lerp(3.0f, 4.8f, t);
                case SkateSet.Bmx: return Mathf.Lerp(3.0f, 4.8f, t);
                case SkateSet.Uni: return Mathf.Lerp(2.3f, 3.3f, t);
                default: return Mathf.Lerp(2.6f, 3.9f, t);
            }
        }

        float _skPopHigh, _skManualTry;

        void Popped(SkateSet kind, float pop)
        {
            _skPopHigh = pop * pop / (2f * Gravity);      // (how high the hop alone takes me)
            Games.Sounds.Play(kind == SkateSet.Board ? "knock" : "tock", transform.position, 0.5f, kind == SkateSet.Board ? 1.5f : 1.1f, 14f);
            Add(kind == SkateSet.Board ? "Ollie" : kind == SkateSet.Uni ? "Hop" : "Bunny Hop", 25);
            LastSkate = $"popped at {pop:0.0} m/s going {SkateSpeed:0.0} m/s";
            if (!aiDriven) Debug.Log("[Skate] " + LastSkate);
        }

        void AirBegins(bool fromLip)
        {
            _skGround = false; _skAirFor = 0; _skSpun = 0; _skFromY = _skTopY = transform.position.y; _manual = false; _skPopHigh = 0;
            if (!fromLip) _skSteep = false;
        }

        // ------------------------------------------------------------------ on a surface

        void GroundStep(SkateSet kind, SkKeys keys, float dt, float pop, float uniAccel, float uniTurn)
        {
            Vector3 p = transform.position, n = _skN;
            var gv = Vector3.down * Gravity;
            float s = _skS;
            float flat = Mathf.Clamp01((n.y - 0.5f) / 0.4f);      // 1 on the level, 0 on a slope of 60 degrees and more
            bool ramp = _skPiece != null;

            // the slope's pull, pushing, braking, what the wheels lose
            s += Vector3.Dot(gv, _skF) * (ramp && _skPiece.Guide != null ? 0.5f : 1f) * dt;
            float top = OnUni ? 6.2f * Pace : Riding.kind.top;
            if (kind == SkateSet.Uni) s += uniAccel * Mathf.Max(flat, 0.25f) * dt;
            else if (_manual) { }
            else if (keys.brake)
            {
                if (Mathf.Abs(s) > 0.15f) s = Mathf.MoveTowards(s, 0f, 7.5f * Mathf.Max(flat, 0.3f) * dt);
                else if (flat > 0.9f) s = Mathf.MoveTowards(s, -1f, 3f * dt);
            }
            else if (keys.push && s > -0.6f)
            {
                // on the level a push or the pedals; in a curve, a pump: it gives a little even going up
                bool bike = kind == SkateSet.Bike || kind == SkateSet.Bmx || kind == SkateSet.Heavy;
                float acc = Mathf.Lerp(2.3f, bike ? 4.2f : 3.6f, flat), most = Mathf.Lerp(11.5f, top, flat);
                if (s < most) s = Mathf.Min(most, s + acc * dt);
            }
            s -= Mathf.Sign(s) * Mathf.Min(Mathf.Abs(s), (0.22f + 0.006f * s * s + (ramp ? 0f : 0.9f)) * dt);
            s = Mathf.Clamp(s, -16f, 16f);

            // rolling back down a slope: round I go (a kickturn), and my eyes with me
            if (s < -0.5f && n.y < 0.93f && kind != SkateSet.Uni)
            {
                _skF = -_skF; s = -s;
                // (my eyes go where I am going to go: down the slope, or on a wall out from it)
                var to = new Vector3(_skF.x, 0, _skF.z); if (to.sqrMagnitude < 0.09f) to = new Vector3(n.x, 0, n.z);
                if (to.sqrMagnitude > 0.01f)
                {
                    float round = Mathf.DeltaAngle(_yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
                    if (aiDriven) _yaw += round; else _skViewTurn = round;
                }
            }

            // steering: towards where I look, as far as wheels hold (the loop keeps me to its own line)
            if (_skPiece != null && _skPiece.GuideAt(p, out var along))
            {
                var want = OnPlane(along * Mathf.Sign(Vector3.Dot(along, _skF * Mathf.Sign(s == 0 ? 1 : s)) + 1e-4f) * Mathf.Sign(s == 0 ? 1 : s), n);
                if (want.sqrMagnitude > 0.01f) _skF = Vector3.Slerp(_skF, want.normalized, 1f - Mathf.Exp(-14f * dt)).normalized;
            }
            else if (kind == SkateSet.Uni) _skF = Quaternion.AngleAxis(uniTurn, n) * _skF;
            else if (s > -0.3f && Mathf.Abs(_skViewTurn) < 1f)
            {
                var look = OnPlane(Quaternion.Euler(0, _yaw, 0) * Vector3.forward, n);
                float lean = look.magnitude;
                if (lean > 0.25f)
                {
                    float speed = Mathf.Abs(s), most = (speed < 0.15f ? 70f : Mathf.Min(125f, 430f / Mathf.Max(speed, 0.1f))) * Mathf.Clamp01(lean * 1.2f);
                    float off = Vector3.SignedAngle(_skF, look / lean, n);
                    _skF = Quaternion.AngleAxis(Mathf.Clamp(off * 3.4f, -most, most) * dt, n) * _skF;
                }
            }
            _skF = OnPlane(_skF, n).normalized;

            // a manual: Run held on the level keeps the front wheels up, as long as the balance lasts
            ManualStep(kind, keys, flat, s, dt);

            if (pop > 0f)
            {
                _skV = _skF * s + Vector3.up * (pop * Mathf.Clamp01(n.y * 1.25f)) + n * (pop * 0.15f * (1f - n.y));
                _skS = s; AirBegins(false); Popped(kind, pop);
                transform.position = p + _skV * dt;
                return;
            }

            // something in the way?
            Vector3 v = _skF * s, step = v * dt;
            float far = step.magnitude;
            if (far > 1e-5f && SkRay(p + n * 0.3f, step / far, far + 0.28f, out var wall))
            {
                bool ridden = ParkPiece.Ridden(wall, out _, out var wn);
                if (Vector3.Angle(n, ridden ? wn : wall.normal) > 58f)
                {
                    var door = wall.collider.GetComponentInParent<World.Door>();
                    if (door != null && !door.secret && !door.Target.locked && door.Target.State == 0 && NetGame.Instance != null && Time.time > _rideDoorAt)
                    { _rideDoorAt = Time.time + 1f; NetGame.Instance.RequestDoor(door.Target, door.Target.StateWanted(p)); }
                    if (Mathf.Abs(s) > 6.5f && door == null) { _skS = s; _skV = v; Bail("ran into " + wall.collider.name); return; }
                    Trace($"stopped by {wall.collider.name} tri {wall.triangleIndex} ridden {ridden} its normal {wall.normal} smooth {wn} angle {Vector3.Angle(n, ridden ? wn : wall.normal):0}");
                    s = -s * 0.12f; step = Vector3.zero;
                }
            }
            p += step;

            // the surface under the wheels now
            if (!SkRay(p + n * 0.5f, -n, 0.5f + 0.34f, out var hit)) { Launch(kind, keys, p, v, s, dt); return; }
            bool isRamp = ParkPiece.Ridden(hit, out var piece, out var nn);
            if (!isRamp) nn = hit.normal;
            float gap = hit.distance - 0.5f;                       // (above 0: the surface has fallen away under me)
            float bend = Vector3.Angle(n, nn) * Mathf.Deg2Rad, vh = Mathf.Abs(s);
            bool away = Vector3.Dot(v, nn) > 0.02f;                 // (I am heading off it: a crest, not a hollow)
            float kappa = far > 1e-4f ? bend / far : 0f;
            _skKappa = Mathf.Lerp(_skKappa, away ? -kappa : kappa, 0.5f);
            float press = vh * vh * _skKappa + Gravity * nn.y;      // what holds the wheels on (below 0: nothing does)
            bool edge = away && bend > 0.3f;                        // (an edge and not a curve: a ramp's lip, the end of a kicker, the side of a deck)
            if (edge && SkateTrace) Trace($"edge: bend {bend * Mathf.Rad2Deg:0} gap {gap:0.000} over {Vector3.Dot(v, nn):0.0} press {press:0.0} onto {(isRamp ? piece.def.id : hit.collider.name)}");
            if (edge && Vector3.Dot(v, nn) > 0.6f) { Launch(kind, keys, p, v, s, dt); return; }                                         // wheels do not go round an edge: off it
            if (gap > 0.03f && away && (Vector3.Dot(v, nn) > 1.3f || press < -4f)) { Launch(kind, keys, p, v, s, dt); return; }      // over a crest too fast to follow it
            if (nn.y < 0.35f && press < -3.5f) { _skN = nn; Launch(kind, keys, p, v, s, dt); return; }                                 // up a wall, or round a loop, too slowly to stay on
            if (!isRamp && nn.y < 0.45f) { _skS = s; _skV = v; Launch(kind, keys, p - step, v * 0.2f, s * 0.2f, dt); return; }        // (a plain wall is not a ramp)

            if (SkateTrace && (isRamp ? piece : null) != _skPiece) Debug.Log($"[SkTrace] {Time.time:0.00} now on {(isRamp ? piece.def.id : hit.collider.name)} at {hit.point} n {nn} s {s:0.0}");
            transform.position = hit.point;
            _skN = nn; _skPiece = isRamp ? piece : null;
            _skF = OnPlane(_skF, nn).normalized; _skS = s; _skV = _skF * s;
            if (nn.y > 0.7f) _lastSafe = hit.point;

            // off the park and rolling plainly: the ground has me again
            if (!isRamp && nn.y > 0.85f && s > -0.25f && !_manual && _skCharge < 0f)
            {
                _skPlain += dt;
                if (_skPlain > 0.06f && !RampHere(hit.point, new Vector3(_skF.x, 0, _skF.z).normalized, s, out _, out _)) SkateLeave();
            }
            else _skPlain = 0;
        }

        /// <summary>Past a lip, or off the surface: in the air with what I had. Off a steep lip I go straight up beside
        /// it and come down into it again; with the brake held, over the lip: onto the deck behind it, or down the far
        /// side where another ramp stands back to back with this one (a spine); with the balance key held at a lip's
        /// steel, onto it.</summary>
        void Launch(SkateSet kind, SkKeys keys, Vector3 p, Vector3 v, float s, float dt)
        {
            var n = _skN;
            _skS = s; _skV = v;
            Trace($"launch v {v}");
            var h = new Vector3(n.x, 0, n.z);
            _skSteep = n.y < 0.55f && h.sqrMagnitude > 0.05f;      // (a quarter pipe's lip; a kicker throws me where it points)
            if (_skSteep)
            {
                h.Normalize(); _skAway = h;
                bool onto = keys.brake && kind != SkateSet.Uni && SkRay(p - h * 0.45f + Vector3.up * 0.4f, Vector3.down, 0.9f, out var deck) && ParkPiece.Ridden(deck, out _, out var dn) && dn.y > 0.9f;
                // (no deck there, but a ramp that falls away on the far side: a spine, or two ramps set back to back)
                bool over = !onto && keys.brake && kind != SkateSet.Uni && SkRay(p - h * 0.3f + Vector3.up * 0.4f, Vector3.down, 2.6f, out var far) && ParkPiece.Ridden(far, out _, out var fn)
                            && fn.y < 0.95f && Vector3.Dot(fn, h) < -0.25f;
                if (over)
                {
                    // up over the two lips and down the other wall: as high as my speed takes me, and only as far
                    // across as puts me on the far wall near its top (so I ride it down, not drop onto its foot)
                    float speed = v.magnitude;
                    var side = v - Vector3.Dot(v, h) * h; side.y = 0;
                    float up = Mathf.Sqrt(Mathf.Max(1f, speed * speed - side.sqrMagnitude));
                    float across = Mathf.Clamp(0.26f / Mathf.Max(0.2f, 2f * up / Gravity), 0.16f, 0.6f);
                    _skV = v = side - h * across + Vector3.up * up * 0.985f;
                    _skAway = -h; _skN = new Vector3(-n.x, n.y, -n.z); _skF = new Vector3(_skF.x, -_skF.y, _skF.z);
                    Trace("over the spine");
                }
                else if (!onto)
                {
                    float speed = v.magnitude, into = -Vector3.Dot(v, h);
                    if (into > 0f) v += h * into;
                    v += h * 0.35f;
                    if (v.sqrMagnitude > 1e-4f) v = v.normalized * speed * 0.985f;
                    _skV = v;
                }
                else
                {
                    // the brake held at a lip with a deck behind it: over the steel and onto the deck, rolling slowly
                    // (most of my speed went into getting up here)
                    _skSteep = false;
                    float speed = v.magnitude;
                    _skV = v = -h * Mathf.Clamp(speed * 0.4f, 1.2f, 2.4f) + Vector3.up * Mathf.Min(1.6f, speed * 0.5f);
                    _skF = -h;
                }
            }
            AirBegins(true);
            transform.position = p;
            _skFromY = _skTopY = p.y;
            if (keys.balance && TryGrind(kind, keys, true)) return;
            LastSkate = $"left the {(_skPiece != null ? _skPiece.def.name : "ground")} going {v.magnitude:0.0} m/s, {v.y:0.0} of it up";
        }

        // ------------------------------------------------------------------ in the air

        void AirStep(SkateSet kind, SkKeys keys, float dt)
        {
            Vector3 p = transform.position;
            _skAirFor += dt;
            _skV += Vector3.down * Gravity * dt;

            // turning: the mouse turns me and what I ride together; a companion (or a test) is turned by what it asked for
            float turned = Mathf.DeltaAngle(_skYawWas, _yaw);
            if (Mathf.Abs(skSpin) > 0.5f) { float by = Mathf.Sign(skSpin) * Mathf.Min(Mathf.Abs(skSpin), 540f * dt); skSpin -= by; turned += by; _yaw += by; }
            if (kind == SkateSet.Uni && !aiDriven) turned = ((keys.right ? 1 : 0) - (keys.left ? 1 : 0)) * 300f * dt;
            if (Mathf.Abs(turned) > 0.001f) { _skF = Quaternion.AngleAxis(turned, _skSteep ? _skN : Vector3.up) * _skF; _skSpun += turned; }      // (beside a wall: round in the wall's own plane, nose up to nose down)
            if (!_skSteep) { var fl = OnPlane(_skF, Vector3.up); if (fl.sqrMagnitude > 0.01f) _skF = Vector3.Slerp(_skF, fl.normalized, 1f - Mathf.Exp(-4f * dt)).normalized; }

            TrickKeys(kind, keys, dt);

            if (keys.balance && Time.time > _skNoRail && TryGrind(kind, keys, false)) return;

            Vector3 step = _skV * dt; float far = step.magnitude;
            RaycastHit hit = default; bool met = false;
            if (far > 1e-5f && SkRay(p - step / far * 0.05f, step / far, far + 0.07f, out var a))
            {
                // (only what I am going into: the surface I have just left lies along my way, and brushing it is not a landing)
                var an = ParkPiece.Ridden(a, out _, out var smooth) ? smooth : a.normal;
                if (_skAirFor > 0.15f || Vector3.Dot(step / far, an) < -0.1f) { hit = a; met = true; }
            }
            if (_skSteep && _skV.y < 1f && SkRay(p + _skAway * 0.5f, -_skAway, 0.62f, out var b) && ParkPiece.Ridden(b, out _, out _) && (!met || b.distance - 0.5f < hit.distance)) { hit = b; met = true; }
            if (!met && _skV.y <= 0f && SkRay(p + Vector3.up * 0.35f, Vector3.down, 0.4f - _skV.y * dt, out var c)) { hit = c; met = true; }
            if (!met)
            {
                transform.position = p + step;
                if (transform.position.y > _skTopY) _skTopY = transform.position.y;
                return;
            }
            Land(kind, keys, hit);
        }

        void Land(SkateSet kind, SkKeys keys, RaycastHit hit)
        {
            bool isRamp = ParkPiece.Ridden(hit, out var piece, out var n);
            if (!isRamp) n = hit.normal;
            Vector3 v = _skV;
            if (!isRamp && n.y < 0.3f)      // a wall: off it, and on down
            {
                if (Vector3.Dot(v, n) < 0f) _skV = Vector3.Reflect(v, n) * 0.25f;
                transform.position = hit.point + n * 0.06f;
                return;
            }
            float vn = Vector3.Dot(v, n); var vt = v - vn * n; float impact = -vn, along = vt.magnitude;
            LastAirHigh = _skTopY - _skFromY; LastAirFor = _skAirFor;

            // how the board (the bike) meets the ground: along the way it goes, backwards, or across
            var fp = OnPlane(_skF, n); float across = along > 1.2f && fp.sqrMagnitude > 0.01f ? Vector3.Angle(fp, vt) : 0f;
            bool backwards = across > 125f, sideways = across > 55f && !backwards && kind != SkateSet.Uni;
            bool half = _trick != null && _trickT < 0.8f;
            string why = half ? "landed in the middle of a " + _trick.name.ToLowerInvariant() : sideways ? $"landed {across:0} degrees across" : impact > 12.5f ? $"came down at {impact:0} m/s" : null;
            transform.position = hit.point;
            if (why != null) { _skV = vt; Bail(why); return; }

            if (_trick != null) FinishTrick();
            EndGrab();
            int halves = Mathf.RoundToInt(Mathf.Abs(_skSpun) / 180f);
            if (halves > 0 && kind != SkateSet.None) Add((halves * 180).ToString(), halves * 100 + (halves > 2 ? (halves - 2) * 100 : 0));
            else if (LastAirHigh > Mathf.Max(1.2f, _skPopHigh + 0.6f)) Add("Air", Mathf.RoundToInt(LastAirHigh * 40f));

            _skGround = true; _skN = n; _skPiece = isRamp ? piece : null; _skKappa = 0; _skPlain = 0; _skLanded = Time.time;
            float keep = 1f - Mathf.Clamp01((impact - 4.5f) / 16f);
            if (along > 0.25f) { _skF = (backwards ? -vt : vt) / along; _skS = (backwards ? -along : along) * keep; }
            else { _skF = fp.sqrMagnitude > 0.01f ? fp.normalized : OnPlane(Quaternion.Euler(0, _yaw, 0) * Vector3.forward, n).normalized; _skS = 0; }
            _skV = _skF * _skS; _skSteep = false; _skCharge = -1f; _seeCrouch.Push(Mathf.Min(15f, impact * 2.6f));
            if (keys.balance && n.y > 0.9f && Mathf.Abs(_skS) > 1.5f) ManualStart(kind);
            Games.Sounds.Play(kind == SkateSet.Board ? "knock" : "thud", hit.point, Mathf.Clamp01(0.25f + impact / 9f), kind == SkateSet.Board ? 1.15f : 0.9f, 16f);
            LastSkate = $"landed on {(isRamp ? "the " + piece.def.name : hit.collider.name)} after {LastAirFor:0.00} s and {LastAirHigh:0.00} m up, {impact:0.0} m/s into it, {(backwards ? "backwards" : "forwards")}, turned {_skSpun:0} degrees";
            if (!aiDriven) Debug.Log("[Skate] " + LastSkate);
        }

        // ------------------------------------------------------------------ tricks

        void TrickKeys(SkateSet kind, SkKeys keys, float dt)
        {
            // a trick under way
            if (_trick != null)
            {
                _trickT += dt / _trick.time;
                if (_trickT >= 1f) FinishTrick();
            }
            // a new one: the key (two keys within a moment of each other are a varial)
            string want = null;
            if (skTrick != null) { want = skTrick; skTrick = null; }
            else if (kind == SkateSet.Board)
            {
                string key = keys.leftDown ? "L" : keys.rightDown ? "R" : keys.backDown ? "B" : keys.fwdDown ? "F" : null;
                if (key != null && _keyPending != null && key != _keyPending)
                {
                    string two = _keyPending + key;
                    want = two == "LB" || two == "BL" ? "varial" : two == "RB" || two == "BR" ? "varialheel" : null;
                    _keyPending = null;
                    if (want == null) want = KeyTrick(key);
                }
                else if (key != null) { _keyPending = key; _keyAt = Time.time; }
                else if (_keyPending != null && Time.time - _keyAt > 0.075f) { want = KeyTrick(_keyPending); _keyPending = null; }
            }
            else if (kind == SkateSet.Bmx || kind == SkateSet.Scooter)
                want = keys.leftDown ? "barspin_left" : keys.rightDown ? "barspin" : keys.backDown ? "tailwhip" : keys.fwdDown ? "tabletop" : null;
            else if (kind == SkateSet.Bike) want = keys.fwdDown ? "tabletop" : null;
            if (want != null && _trick == null)
            {
                var t = TrickNamed(want);
                if (Can(t)) { _trick = t; _trickT = 0; }
            }

            // a grab: a hand on the board for as long as the button is held
            byte grab = kind != SkateSet.Board ? (byte)0 : keys.grabA && keys.grabB ? (byte)3 : keys.grabA ? (byte)1 : keys.grabB ? (byte)2 : (byte)0;
            if (grab != _grab) { EndGrab(); _grab = grab; _grabFor = 0; }
            if (_grab != 0) _grabFor += dt;
        }

        static string KeyTrick(string key) => key == "L" ? "kickflip" : key == "R" ? "heelflip" : key == "B" ? "shove" : "treflip";

        void FinishTrick()
        {
            if (_trick == null) return;
            Add(_trick.name, _trick.points);
            _trick = null; _trickT = 0;
        }

        void EndGrab()
        {
            if (_grab != 0 && _grabFor > 0.22f) Add(_grab == 1 ? "Indy" : _grab == 2 ? "Melon" : "Tail Grab", 80 + Mathf.RoundToInt(_grabFor * 140f));
            _grab = 0; _grabFor = 0;
        }

        /// <summary>For tests and companions: start this trick now (in the air), as its key would.</summary>
        public bool DoTrick(string id)
        {
            var t = TrickNamed(id);
            if (!SkateAir || _trick != null || !Can(t)) return false;
            _trick = t; _trickT = 0; return true;
        }

        // ------------------------------------------------------------------ a manual

        void ManualStart(SkateSet kind)
        {
            if (kind == SkateSet.Uni || kind == SkateSet.Heavy) return;
            _manual = true; _manBal = 0; _manFor = 0; _manSeed = Random.value * 40f;
        }

        void ManualStep(SkateSet kind, SkKeys keys, float flat, float s, float dt)
        {
            if (!_manual)
            {
                if (keys.balance && flat > 0.9f && Mathf.Abs(s) > 1.5f && _trick == null && Time.time - _skLanded > 0.25f && _skCharge < 0f) ManualStart(kind);
                return;
            }
            _manFor += dt;
            float lean = (keys.right ? 1 : 0) - (keys.left ? 1 : 0);
            float live = Mathf.Clamp01(_manFor / 2.5f);
            _manBal += (_manBal * 1.1f * live + (Mathf.PerlinNoise(Time.time * 0.9f, _manSeed) * 2f - 1f) * 22f * live - lean * 60f) * dt;
            bool over = Mathf.Abs(_manBal) > 30f;
            if (!keys.balance || over || flat < 0.8f || Mathf.Abs(s) < 0.8f)
            {
                _manual = false;
                if (_manFor > 0.4f) Add(kind == SkateSet.Board ? "Manual" : "Wheelie", Mathf.RoundToInt(_manFor * 90f));
                if (over) { _skS *= 0.75f; Games.Sounds.Play("knock", transform.position, 0.3f, 0.8f, 10f); }
            }
        }

        // ------------------------------------------------------------------ a rail, a ledge, a ramp's steel lip

        bool TryGrind(SkateSet kind, SkKeys keys, bool lip)
        {
            if (kind == SkateSet.Bike || kind == SkateSet.Heavy || kind == SkateSet.None) return false;
            var p = transform.position;
            if (!ParkPiece.NearestRail(p, lip ? 0.6f : 0.48f, out var r)) return false;
            bool coping = r.rail.kind == "coping";
            if (!coping && _skV.y > 3.2f) return false;                 // (still on my way up past it)
            if (!coping && p.y < r.point.y - 0.22f) return false;       // (it is over my wheels: under a rail is not on it)
            float s = Vector3.Dot(_skV, r.along);
            _rl = r; _grAlong = r.along; _grS = s; _grBal = 0; _grFor = 0; _grSeed = Random.value * 40f;
            _grStall = Mathf.Abs(s) < 0.9f;
            if (_grStall && !coping && _skV.magnitude > 2.5f && Mathf.Abs(s) < 0.3f) { }      // (straight across a rail: a slide that will not go far)
            var fh = OnPlane(_skF, Vector3.up); float a = fh.sqrMagnitude > 0.01f ? Vector3.Angle(fh, r.along) : 0f; if (a > 90f) a = 180f - a;
            bool nose = keys.push, tail = keys.brake;
            if (_grStall && coping) { _grYaw = 90f; _grName = kind == SkateSet.Board ? "Axle Stall" : kind == SkateSet.Uni ? "Pedal Stall" : kind == SkateSet.Bmx ? "Peg Stall" : "Deck Stall"; _grRate = 40; }
            else if (kind != SkateSet.Board) { _grYaw = 0f; _grName = kind == SkateSet.Bmx ? "Peg Grind" : kind == SkateSet.Uni ? "Pedal Grind" : "Deck Grind"; _grRate = 130; }
            else if (a < 30f) { _grYaw = 0f; _grName = nose ? "Nosegrind" : tail ? "5-0 Grind" : "50-50 Grind"; _grRate = nose || tail ? 160 : 120; }
            else if (a > 60f) { _grYaw = 90f; _grName = nose ? "Noseslide" : tail ? "Tailslide" : "Boardslide"; _grRate = nose || tail ? 170 : 150; }
            else { _grYaw = 35f * Mathf.Sign(Vector3.SignedAngle(r.along, fh, Vector3.up)); _grName = _grYaw > 0 ? "Smith Grind" : "Feeble Grind"; _grRate = 170; }
            _skGrind = true; _skGround = false; _manual = false;
            if (_trick != null) FinishTrick(); EndGrab();
            int halves = Mathf.RoundToInt(Mathf.Abs(_skSpun) / 180f); if (halves > 0) Add((halves * 180).ToString(), halves * 100); _skSpun = 0;
            transform.position = r.point;
            Games.Sounds.Play("clang", r.point, 0.35f, 1.5f, 18f);
            LastSkate = $"on the {r.piece.def.name}'s {(coping ? "lip" : r.rail.kind)}: {_grName}, {s:0.0} m/s along it";
            if (!aiDriven) Debug.Log("[Skate] " + LastSkate);
            return true;
        }

        void GrindStep(SkateSet kind, SkKeys keys, float dt, float pop)
        {
            var piece = _rl.piece;
            if (piece == null || !piece.isActiveAndEnabled) { _skGrind = false; AirBegins(false); return; }
            var rails = piece.Rails; ParkPiece.Rail rail = null;
            foreach (var r in rails) if (r.kind == _rl.rail.kind && r.pts.Length == _rl.rail.pts.Length && (r.pts[0] - _rl.rail.pts[0]).sqrMagnitude < 4f) { rail = r; break; }
            if (rail == null) rail = _rl.rail;
            var pts = rail.pts; int i = Mathf.Clamp(_rl.seg, 0, pts.Length - 2); float t = _rl.t;
            bool coping = rail.kind == "coping";
            _grFor += dt;

            var dir = (pts[i + 1] - pts[i]).normalized;
            _grS += Vector3.Dot(Vector3.down * Gravity, dir) * dt;
            _grS = Mathf.MoveTowards(_grS, 0f, (rail.kind == "ledge" ? 1.1f : coping ? 0.9f : 0.55f) * dt);

            // balance: it wanders, Left and Right bring it back
            float lean = (keys.right ? 1 : 0) - (keys.left ? 1 : 0), live = Mathf.Clamp01(_grFor / 1.6f);
            _grBal += (_grBal * 1.3f * live + (Mathf.PerlinNoise(Time.time * 1.1f, _grSeed) * 2f - 1f) * 30f * live - lean * 75f) * dt;

            // along it
            float left = _grS * dt; bool end = false; int guard = 0;
            while (guard++ < 64)
            {
                float len = (pts[i + 1] - pts[i]).magnitude; float pos = t * len + left;
                if (pos > len) { if (i + 1 >= pts.Length - 1) { t = 1f; end = true; break; } left = pos - len; i++; t = 0f; continue; }
                if (pos < 0f) { if (i == 0) { t = 0f; end = true; break; } left = pos; i--; t = 1f; continue; }
                t = len > 1e-5f ? pos / len : 0f; break;
            }
            dir = (pts[i + 1] - pts[i]).normalized;
            var at = Vector3.Lerp(pts[i], pts[i + 1], t);
            _rl.seg = i; _rl.t = t; _rl.rail = rail; _grAlong = dir;
            transform.position = at;
            _skF = dir * (Vector3.Dot(_skF, dir) < 0f ? -1f : 1f);
            if (_grStall && Mathf.Abs(_grS) > 1.2f) _grStall = false;

            var side = Vector3.Cross(Vector3.up, dir).normalized;
            Vector3 off = Vector3.zero; string how = null; float up = 0f;
            if (pop > 0f) { how = "hopped off"; up = pop * 0.92f; off = side * lean * 1.3f; Popped(kind, pop); }
            else if (end) { how = "off its end"; up = 0.4f; }
            else if (Mathf.Abs(_grBal) > 40f) { how = "lost my balance"; }
            else if (_grStall && coping && keys.push && _grFor > 0.25f) { how = "onto the deck"; }
            else if (!keys.balance && _grFor > 0.15f) { how = "let go"; }
            else if (_grStall && _grFor > 4f) { how = "dropped in"; }
            else if (!_grStall && Mathf.Abs(_grS) < 0.45f && _grFor > 0.5f) { how = "came to a stop"; }
            if (how == null) return;

            int pts_ = Mathf.RoundToInt((_grStall ? 60f : 0f) + _grFor * _grRate * (1f + Mathf.Abs(_grS) / 8f));
            if (_grFor > 0.2f) Add(_grName, pts_);
            _skGrind = false; _skNoRail = Time.time + 0.35f;
            var v = dir * _grS + Vector3.up * up + off;
            if (how != "hopped off" && how != "off its end")
            {
                // down off it to one side: a lip's own ramp if it has one, else the side I was leaning to
                var to = side * (Mathf.Abs(_grBal) > 3f ? Mathf.Sign(_grBal) : 1f);
                foreach (var sgn in new[] { 1f, -1f })
                    if (SkRay(at + side * sgn * 0.4f + Vector3.up * 0.3f, Vector3.down, 2.2f, out var under) && ParkPiece.Ridden(under, out _, out var un) && un.y < 0.97f) { to = side * sgn; break; }
                if (how == "onto the deck") { v = -to * 1.6f + Vector3.up * 0.6f; _skF = -to; _skSteep = false; transform.position = at - to * 0.15f + Vector3.up * 0.03f; }
                else
                {
                    v += to * 1.1f; _skAway = to; _skSteep = coping;
                    if (coping && Mathf.Abs(_grS) < 1.5f) _skF = to;      // (from standing on a lip: round to face the way down, and in)
                    transform.position = at + to * 0.12f;
                }
            }
            _skV = v; AirBegins(_skSteep);
            LastSkate = $"{how} after {_grFor:0.0} s on it ({_grName}), going {_grS:0.0} m/s";
            if (!aiDriven) Debug.Log("[Skate] " + LastSkate);
            if (how == "lost my balance" && Mathf.Abs(_grS) > 2.5f) Bail("lost my balance on the " + rail.kind);
        }

        // ------------------------------------------------------------------ a fall

        void Bail(string why)
        {
            var v = _sk ? (_skGrind ? _grAlong * _grS : _skV) : Vector3.zero;
            LastSkate = "fell: " + why;
            Debug.Log("[Skate] " + LastSkate);
            _combo.Clear(); _comboPoints = 0; SkateBails++;
            if (!SkateFalls && _sk && !_skGrind)
            {
                // (no falls: set down as I am, the run lost)
                _trick = null; _trickT = 0; _grab = 0;
                var n = Vector3.up; if (SkRay(transform.position + Vector3.up * 0.5f, Vector3.down, 1.2f, out var h)) { n = h.normal; transform.position = h.point; }
                _skGround = true; _skN = n; var flat = OnPlane(v, n); _skS = flat.magnitude * 0.5f; if (_skS > 0.2f) _skF = flat.normalized; _skV = _skF * _skS;
                Said("Missed it", "", 1.6f);
                return;
            }
            Games.Sounds.Play("thud", transform.position, 0.6f, 1f, 18f);
            bool uni = OnUni; var ride = Riding;
            SkateLeave(); _sk = _skGround = _skGrind = _manual = false; _show = default;
            Vector3 down = transform.position;
            if (SkRay(transform.position + Vector3.up * 0.4f, Vector3.down, 40f, out var g)) down = g.point;
            if (uni) { _cc.enabled = true; ToyOff(true); }
            else if (ride != null) { GetOff(true); ride.SetDown(down); }
            var hv = new Vector3(v.x, 0, v.z);
            Leap(hv * 0.8f, Mathf.Clamp(v.y, 0f, 4f) + 1.3f);
            float rate = 130f + Mathf.Min(hv.magnitude, 9f) * 45f;
            _spin = new Vector3(rate, 0, Random.Range(-60f, 60f));
            if (!aiDriven && !scripted) UI.Toasts.Say("coin", "Off: you " + why + ".", "skate");
        }

        // ------------------------------------------------------------------ the run of tricks, and what is written

        void Add(string name, int points)
        {
            _combo.Add(name); _comboPoints += points; _skPlain = 0; _comboIdle = 0;
        }

        float _comboIdle; string _saidLine, _saidUnder; float _saidUntil;

        void ComboIdle(float dt, bool plain)
        {
            if (_combo.Count > 0)
            {
                _comboIdle = plain ? _comboIdle + dt : 0f;
                if (_comboIdle > 0.7f)
                {
                    int total = _comboPoints * _combo.Count; bool best = total > SkateBest && SkateBest > 0;
                    SkateScore += total; if (total > SkateBest) SkateBest = total;
                    SkateLast = $"{string.Join(" + ", _combo)}: {total}";
                    if (total >= 50) { Said(string.Join(" + ", _combo), $"{total:N0} points{(best ? "   your best yet" : "")}", 2.6f); Debug.Log("[Skate] landed " + SkateLast); }
                    _combo.Clear(); _comboPoints = 0; _comboIdle = 0;
                }
            }
            if (aiDriven || scripted || SkateHud == 0) return;
            if (_combo.Count > 0 && _comboPoints >= 50)
            {
                string doing = _skGrind ? _grName : _manual ? (SkateKind == SkateSet.Board ? "Manual" : "Wheelie") : _trick != null ? _trick.name : null;
                string line = string.Join(" + ", _combo) + (doing != null && (_combo.Count == 0 || _combo[_combo.Count - 1] != doing) ? " + " + doing + "..." : "");
                string bal = _skGrind ? Balance(_grBal / 40f) : _manual ? Balance(_manBal / 30f) : null;
                UI.Readout.Say(line, SkateHud > 1 ? $"{_comboPoints:N0} x {_combo.Count}{(bal != null ? "     " + bal : "")}" : bal, bal != null && Mathf.Abs(_skGrind ? _grBal / 40f : _manBal / 30f) > 0.65f);
            }
            else if (_skGrind || _manual)
            {
                float b = _skGrind ? _grBal / 40f : _manBal / 30f;
                UI.Readout.Say(_skGrind ? _grName : SkateKind == SkateSet.Board ? "Manual" : "Wheelie", Balance(b), Mathf.Abs(b) > 0.65f);
            }
            else if (Time.time < _saidUntil) UI.Readout.Say(_saidLine, SkateHud > 1 || _saidUnder == "" ? _saidUnder : null);
        }

        static string Balance(float b)
        {
            // a little bar: where the balance is between falling left and falling right
            int at = Mathf.Clamp(Mathf.RoundToInt(b * 6f), -6, 6);
            var s = new System.Text.StringBuilder("left ");
            for (int i = -6; i <= 6; i++) s.Append(i == at ? '|' : i == 0 ? '+' : '-');
            return s.Append(" right").ToString();
        }

        void Said(string line, string under, float seconds)
        {
            if (aiDriven || scripted) return;
            _saidLine = line; _saidUnder = under; _saidUntil = Time.time + seconds;
        }

        // ------------------------------------------------------------------ what everyone is shown

        void Show(SkateSet kind, float dt)
        {
            var s = new SkateShow { on = true, air = !_skGround && !_skGrind, grind = _skGrind, up = _skUp, fwd = _skF, grab = _grab };
            if (_trick != null)
            {
                float e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_trickT));
                s.flip = _trick.flip * e; s.shove = _trick.shove * e; s.bar = _trick.bar * e; s.whip = _trick.whip * e;
                s.lean = _trick.lean * Mathf.Sin(Mathf.Clamp01(_trickT) * Mathf.PI);
            }
            s.crouch = SeeCrouch(_skCharge >= 0f ? Mathf.Clamp01(_skCharge / 0.5f) : s.air ? Mathf.Clamp01(0.35f + (_grab != 0 ? 0.5f : 0f) + (_trick != null ? 0.25f : 0f)) : _skGrind ? 0.18f : 0f, dt);
            s.nose = Mathf.Max(0, _seeNose.To(_manual ? 16f + _manBal * 0.35f : 0f, 3f, _manual ? 0.65f : 0.9f, dt));
            s.roll = _seeRoll.To(_skGrind ? _grBal * 0.5f : 0, 3f, 0.8f, dt); s.turn = _seeTurn.To(_skGrind ? _grYaw : 0, 3.6f, 0.8f, dt);
            if (_skGrind) s.up = Vector3.up;
            // (the board's own way in the air: across the surface's up, so a flip turns about its length)
            if (Vector3.Cross(s.up, s.fwd).sqrMagnitude < 0.01f) s.up = Vector3.Cross(s.fwd, transform.right).normalized;
            _show = s;
        }

        /// <summary>For checking: put me in the air here, going this way, as if I had just left a ramp.</summary>
        public void SkateThrowForTest(Vector3 at, Vector3 velocity)
        {
            if (SkateKind == SkateSet.None) return;
            if (!_sk) SkateEnter(false, Vector3.up, 0f);
            _skGround = _skGrind = false; _skSteep = false; transform.position = at; _skV = velocity; AirBegins(false);
            var fl = new Vector3(velocity.x, 0, velocity.z); if (fl.sqrMagnitude > 0.01f) _skF = fl.normalized;
        }

        /// <summary>For checking: what pulls things down just now (the console can change it).</summary>
        public static float SkateGravity => Gravity;

        /// <summary>For checking: set the speed along the board (on a ramp or on the ground).</summary>
        public void SkateSpeedForTest(float speed)
        {
            if (_sk && _skGround) { _skS = speed; _skV = _skF * speed; }
            else if (OnUni) _uniV = speed; else RideSpeed = speed;
        }
    }
}
