using Together.World;
using UnityEngine;

namespace Together.Player
{
    /// <summary>
    /// Carried by the air of the town in the sky (World/SkyTown.Air). Step into the light where a stream begins and it takes you along; the
    /// mouse looks round as always, the movement keys shift you about in it, Use steps out at the next ledge, Jump lets go. In the Hall the
    /// air goes up along the glass and down in the middle, and you go where you like in it. Whoever falls off the town without anything to
    /// fly with is caught in the cloud below and brought back to the Landing.
    /// </summary>
    public partial class FirstPersonController
    {
        SkyTown.Way _way; float _wayAt, _wayV, _setDown = -9f, _offGround; Vector3 _wayOff, _wayShift, _airV; bool _afloat, _askedOut; string _saidStop;
        /// <summary>The air has me.</summary>
        public bool Carried => _way != null || _afloat;
        /// <summary>How the air moves me just now, meters a second.</summary>
        public Vector3 CarriedV => Carried ? _airV : Vector3.zero;
        /// <summary>For tests and companions: where the air is taking me (null: nowhere, or about in the Hall).</summary>
        public string CarriedTo => _way?.to;
        /// <summary>The next place to step out of the stream I am in; how far along it I am, and how far it still goes.</summary>
        public SkyTown.Stop WayNext => _way?.Next(_wayAt);
        public float WayGone => _way != null ? _wayAt : 0;
        public float WayLeft => _way != null ? _way.length - _wayAt : 0;
        /// <summary>For companions: step out at the next ledge.</summary>
        [System.NonSerialized] public bool aiStepOut;

        bool CarriedStep(Vector3 wish, bool active)
        {
            if (!Carried)
            {
                if (!SkyTown.Up || Seated || OnRide || Aboard != null || Winging || Soaring || Handstanding || OnToy != null || Swimming || Hurled || Fainting) return false;
                if (Vector3.Distance(transform.position, SkyTown.Middle) > 1100f) return false;
                if (_cc.isGrounded) _offGround = 0; else _offGround += Time.deltaTime;
                if (Time.time - _setDown > 1.6f && SkyTown.Begins(transform.position, Size) is SkyTown.Stream s) Board(s);
                else if (_offGround > 0.1f && !(Airborne && _fall > -0.5f) && SkyTown.InHall(transform.position, out _, out _, out _)) { Lifted(); _afloat = true; _airV = new Vector3(_velocity.x, Mathf.Max(_fall, -4f), _velocity.z); }
                else if (!CanCatchMyself && SkyTown.Falls(transform.position, -_fall)) { var v = new Vector3(_velocity.x, _fall, _velocity.z); Lifted(); _way = SkyTown.Catch(transform.position, v); _wayAt = 0; _wayV = v.magnitude; _airV = v; _wayOff = _wayShift = Vector3.zero; _cc.enabled = false; if (Mine) UI.Toasts.Say("sparkle", "The air has you", "carried"); }
                else return false;
            }
            if (!SkyTown.Up || Seated || OnRide || Aboard != null) { LetGo(); return false; }
            bool keys = active && !aiDriven; if (keys && Controls.Down("jump")) { LetGo(); _velocity = new Vector3(_airV.x, 0, _airV.z) * 0.6f; _fall = Mathf.Max(_airV.y * 0.5f, 2.5f); return false; }
            return _afloat ? HallStep(wish) : WayStep(wish, keys);
        }
        /// <summary>Wings or flying shoes on, that open when I fall.</summary>
        bool CanCatchMyself => (Feet != null && Feet.kind != null && Feet.kind.flies || Worn != null) && transform.position.y > SkyTown.At.y - 95f;
        bool Mine => !aiDriven && !Net.NetGame.Headless && !Application.isBatchMode;

        /// <summary>Off my feet: whatever I was doing with them stops.</summary>
        void Lifted() { StopSwim(); StopTumbling(); _velocity = Vector3.zero; _fall = 0; _jumpAsked = -9f; _askedOut = aiStepOut = false; _saidStop = null; _bodyYaw = transform.eulerAngles.y; }
        /// <summary>For companions too: into a stream, wherever its beginning is reached from.</summary>
        public void Board(SkyTown.Stream s, float along = 0)
        {
            Lifted(); _way = s.way; _wayAt = along; _wayV = 1.5f; _wayOff = transform.position - s.way.At(along); _wayShift = Vector3.zero; _airV = Vector3.zero; _cc.enabled = false;
            if (Mine) UI.Hints.Once("stream", "Carried by the wind", $"Look round as you like; your movement keys shift you about in it. {UI.Hints.K("use")} steps out at the next door, {UI.Hints.K("jump")} lets go. If you fall, the air brings you back.", "skytown", 0f);
        }
        /// <summary>For companions: along a way of air of their own, from door to door of the Hall.</summary>
        public void Glide(SkyTown.Way w) { Lifted(); _way = w; _wayAt = 0; _wayV = 1.5f; _wayOff = transform.position - w.At(0); _wayShift = _airV = Vector3.zero; _cc.enabled = false; }
        void LetGo() { _way = null; _afloat = false; _cc.enabled = true; _setDown = Time.time; _askedOut = false; _offGround = 0; }

        bool WayStep(Vector3 wish, bool keys)
        {
            float dt = Time.deltaTime; var w = _way; var before = transform.position; var next = w.Next(_wayAt); bool last = next == null || next.along > w.length - 2f;
            if (w.stream != null && (keys && Controls.Down("use") || aiStepOut)) { _askedOut = true; aiStepOut = false; }
            if (Mine && w.stream != null && !last && next.name != _saidStop && next.along - _wayAt < 22f) { _saidStop = next.name; if (!_askedOut) UI.Toasts.Say("door", $"{UI.Hints.K("use")}: step out at {next.name}", "carried"); }
            // faster and faster at the beginning, slower at the end and where I step out
            float end = _askedOut && next != null ? next.along - 5f - _wayAt : w.length - _wayAt, want = Mathf.Min(w.speed, Mathf.Sqrt(Mathf.Max(0, end) * 2f * 7f) + (w.stream == null ? 1.6f : 2.2f)); _wayV = Mathf.MoveTowards(_wayV, want, (want > _wayV ? 6f : 16f) * dt);
            _wayAt = Mathf.Min(w.length, _wayAt + _wayV * dt); var dir = w.Along(_wayAt);
            // about in it with my keys
            var side = Vector3.Cross(Vector3.up, dir); side = side.sqrMagnitude > 0.01f ? side.normalized : Quaternion.Euler(0, _yaw, 0) * Vector3.right; var up = Vector3.Cross(dir, side); var go = Quaternion.Euler(0, _yaw, 0) * new Vector3(Mathf.Clamp(wish.x, -1, 1), 0, Mathf.Clamp(wish.z, -1, 1)); var shift = w.stream == null ? Vector3.zero : (side * Vector3.Dot(go, side) + up * Vector3.Dot(Quaternion.Euler(_pitch, _yaw, 0) * new Vector3(0, 0, Mathf.Clamp(wish.z, -1, 1)), up)) * (w.r * 0.62f);
            _wayShift = Vector3.Lerp(_wayShift, shift * Mathf.Clamp01(end / 8f), 1f - Mathf.Exp(-1.8f * dt)); _wayOff *= Mathf.Exp(-1.5f * dt);
            transform.position = w.At(_wayAt) + _wayOff * Mathf.Clamp01((w.length - _wayAt) / 2f) + _wayShift; _airV = Vector3.Lerp(_airV, (transform.position - before) / Mathf.Max(dt, 1e-4f), 1f - Mathf.Exp(-9f * dt)); FaceWind(dir, dt);
            if (_askedOut && next != null && !last && _wayAt >= next.along - 5.2f) { _way = SkyTown.Out(transform.position, dir, next); _wayAt = 0; _wayOff = _wayShift = Vector3.zero; _askedOut = false; }
            else if (_wayAt >= w.length - 0.02f) { LetGo(); _lastSafe = transform.position; _fall = -1f; _velocity = new Vector3(_airV.x, 0, _airV.z) * 0.3f; return false; }
            return true;
        }

        /// <summary>In the Hall: up along the glass, down in the middle, across as I like.</summary>
        bool HallStep(Vector3 wish)
        {
            float dt = Time.deltaTime; if (!SkyTown.InHall(transform.position, out var from, out float room, out float high)) { LetGo(); _fall = Mathf.Min(0, _airV.y); return false; }
            var v = Quaternion.Euler(0, MoveYaw, 0) * Vector3.ClampMagnitude(wish, 2.8f); v.y = SkyTown.HallAir(from.magnitude, high); if (room < 1.1f * Size) v -= from.normalized * ((1.1f * Size - room) * 3f); if (transform.position.y < SkyTown.HallFloor - 1.5f) v -= from.normalized * 0.4f;
            _airV = Vector3.Lerp(_airV, v, 1f - Mathf.Exp(-2.2f * dt)); if (!_cc.enabled) _cc.enabled = true; _cc.Move(_airV * dt); _eye = Mathf.Lerp(_eye, eyeHeight, 1f - Mathf.Exp(-9f * dt)); PlaceHead(FaceBody(wish, true));
            if (_cc.isGrounded && _airV.y < 0) { LetGo(); _lastSafe = transform.position; _fall = -1f; return false; }
            return true;
        }

        /// <summary>My body goes the way the wind does; the view stays mine, all the way round.</summary>
        void FaceWind(Vector3 dir, float dt)
        {
            var flat = new Vector2(dir.x, dir.z); if (flat.sqrMagnitude > 0.05f) _bodyYaw = Mathf.LerpAngle(_bodyYaw, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, 1f - Mathf.Exp(-2.6f * dt)); transform.rotation = Quaternion.Euler(0, _bodyYaw, 0); _eye = Mathf.Lerp(_eye, eyeHeight, 1f - Mathf.Exp(-9f * dt)); PlaceHead(Mathf.DeltaAngle(_bodyYaw, _yaw));
        }
    }
}
