using Together.Avatars;
using Together.Build;
using Together.Net;
using Together.World;
using UnityEngine;

namespace Together.Player
{
    /// <summary>
    /// Swimming. Wade in until it is up to your chest and you float off the bottom; jump or fall in and you go under and
    /// come back up. Swimming goes the way you look: look down and swim to dive, along the bottom or up again; Jump
    /// rises, Swim down sinks, and left alone you drift up and float with your eyes above the water. Push against the
    /// side (or press Jump there) to climb out.
    /// </summary>
    public partial class FirstPersonController
    {
        public bool Swimming { get; private set; }
        /// <summary>Climbing out over the edge.</summary>
        public bool ClimbingOut => _climbT > 0f;
        /// <summary>How fast I go through the water, m/s.</summary>
        public float SwimSpeed => Swimming ? _swimV.magnitude : 0f;
        /// <summary>For companions: -1 sink, 1 rise, and dive the way they look.</summary>
        [System.NonSerialized] public float aiRise;
        [System.NonSerialized] public bool aiDive;

        const float Float = 0.13f;      // eyes this far over the water when floating
        Vector3 _swimV, _climbFrom, _climbTo;
        float _climbT, _climbTakes = 0.75f, _climbPush, _ccHeight, _strokeAt, _lastOut = -9f;
        Vector3 _ccCentre;

        void StartSwim(float surface)
        {
            Swimming = true;
            float down = Airborne || _fall < -1.5f ? Mathf.Max(0f, -_fall) : 0f;
            _swimV = new Vector3(_velocity.x, 0, _velocity.z) * 0.6f + Vector3.down * Mathf.Min(down * 0.62f, 4.2f);
            var at = transform.position; at.y = surface;
            if (!float.IsNaN(surface)) Water.Splash(at, Mathf.Clamp01(0.12f + down / 8f));      // (out of the Bell one is deep in it at once: nothing splashes up there)
            if (Airborne)
            {
                string trick = Trick(out _);      // (a somersault into the water counts)
                Airborne = _jumped = _boosting = false; _airFor = 0; _spin = _turned = Vector3.zero; Tuck = 0;
                if (_stepOffset >= 0) { _cc.stepOffset = _stepOffset; _stepOffset = -1f; }
                if (trick != null) NetGame.Instance?.LandedWell(0.5f, trick, false);
            }
            _fall = 0; _lastFall = 0; _velocity = Vector3.zero;
            // swimming, I am as long as I am tall but lying down: only the space round my head and shoulders has to be free
            _ccHeight = _cc.height; _ccCentre = _cc.center;
            float small = Mathf.Min(1f, _ccHeight / 1.6f);      // (a small body is small in the water too)
            _cc.height = Mathf.Max(0.6f * small, _cc.radius * 2f);
            _cc.center = new Vector3(0, eyeHeight - 0.22f * small, 0);
            if (Water.Testing) Debug.Log($"[Water] swimming at {transform.position}, in at {down:0.0} m/s");
        }

        void StopSwim()
        {
            if (!Swimming) return;
            Swimming = false;
            _cc.height = _ccHeight; _cc.center = _ccCentre;
            _swimV = Vector3.zero; _climbPush = 0; _lastOut = Time.time;
            if (Water.Testing) Debug.Log($"[Water] out of the water at {transform.position}");
        }

        /// <summary>In the water: true when it has moved me (nothing else does).</summary>
        bool SwimStep(ref Vector3 wish, bool active)
        {
            float dt = Time.deltaTime;
            if (LadderStep(wish, active)) return true;
            if (ChuteStep(dt)) return true;
            if (_climbT > 0f) { ClimbStep(dt); return true; }
            if (Seated || OnRide) { StopSwim(); return false; }
            if (UpFromRails(wish)) return true;
            bool wet = Water.At(transform.position, out float surface, out float bed);
            float upTo = wet ? surface - transform.position.y : 0f;
            if (!Swimming)
            {
                if (!wet) return false;
                if (upTo > eyeHeight * Size * 0.77f && Time.time - _lastOut > 0.3f) StartSwim(surface);
                else
                {
                    if (Airborne && _fall < -2f && upTo > 0.05f && Time.time - _strokeAt > 0.5f) { _strokeAt = Time.time; Water.Splash(new Vector3(transform.position.x, surface, transform.position.z), Mathf.Clamp01(-_fall / 12f)); }
                    wish *= Mathf.Lerp(1f, 0.45f, Mathf.Clamp01(upTo / (eyeHeight * Size)));      // wading
                    return false;
                }
            }
            if (!wet) { StopSwim(); return false; }
            bed = Bottom(surface, bed);
            if (surface - bed < eyeHeight * 0.64f && _swimV.y > -1.5f)      // shallow enough to stand
            {
                _cc.enabled = false;
                transform.position = new Vector3(transform.position.x, bed + 0.02f, transform.position.z);
                _cc.enabled = true;
                StopSwim();
                return false;
            }

            float turned = FaceBody(wish, active);      // (as on the ground: floating, the mouse turns my head; swimming, my body comes round to the way I look)
            _eye = Mathf.Lerp(_eye, eyeHeight, 1f - Mathf.Exp(-9f * dt));
            PlaceHead(turned);

            float under = surface - (transform.position.y + eyeHeight);      // how far my eyes are under (below 0: over)
            bool up = aiDriven ? aiRise > 0.1f : active && Controls.Held("jump"), down = aiDriven ? aiRise < -0.1f : active && Controls.Held("dive");
            bool diving = aiDriven ? aiDive : under > 0.2f || (_pitch > 24f && wish.z > 0.1f);
            var go = (diving ? Quaternion.Euler(_pitch, MoveYaw, 0) : Quaternion.Euler(0, MoveYaw, 0)) * wish * (0.64f * WearSwim);      /* Together.Wear.Wearables: mermaid's pearl */
            if (!diving) go.y = 0;
            // (Jump and Dive alone: slowly in a pool, faster where it is deep, and with a tail or a pearl as fast as those make one)
            float much = 1.3f * Mathf.Lerp(1f, (!aiDriven && active && Controls.Held("run") ? 2.6f : 1.9f) * Mathf.Sqrt(WearSwim), Mathf.InverseLerp(1.5f, 5f, down ? transform.position.y - bed : under));
            if (up) go.y = Mathf.Max(go.y, much);
            if (down) go.y = Mathf.Min(go.y, -much);
            bool steer = Mathf.Abs(go.y) > 0.25f;
            float bob = Mathf.Sin(Time.time * 1.7f) * 0.018f;
            if (!steer || (up && under < 0.1f)) go.y = under < 0.6f ? Mathf.Clamp((under + Float + bob) * 3.2f, -0.6f, 0.9f) : go.y + (RedCap ? 0f : 0.55f);      // (left alone one drifts up; with the red cap on one hangs where one stops)
            go = UpForAir(go);
            _swimV = Vector3.Lerp(_swimV, go, 1f - Mathf.Exp(-(_swimV.magnitude > 3.4f ? 2.4f : 3.6f) * dt));
            if (under < -Float - 0.05f && _swimV.y > 0) _swimV.y = 0;

            float before = under;
            var hit = _cc.enabled ? _cc.Move(_swimV * dt) : CollisionFlags.None;
            under = surface - (transform.position.y + eyeHeight);
            if (before > 0.12f && under <= 0.12f && _swimV.y > 0.5f) Water.Splash(new Vector3(transform.position.x, surface, transform.position.z), 0.14f);      // coming up

            // strokes are heard and seen at the surface
            float speed = new Vector2(_swimV.x, _swimV.z).magnitude;
            if (under < 0.3f && speed > 0.5f && Time.time - _strokeAt > Mathf.Lerp(1.15f, 0.62f, speed / 2.7f))
            {
                _strokeAt = Time.time;
                Water.Splash(new Vector3(transform.position.x, surface, transform.position.z) + transform.forward * 0.4f, Mathf.Lerp(0.06f, 0.2f, speed / 2.7f));
            }

            // the ball of water in the clouds: a jump at its skin throws me well out of it (World/SkyTown.cs)
            if (up && under < 0.2f && World.SkyTown.InBall(transform.position))
            {
                Water.Splash(new Vector3(transform.position.x, surface, transform.position.z), 0.5f); StopSwim(); _fall = 10.5f; _lastFall = 0; _jumped = true; _boosting = false; Airborne = true; _airFor = 0; if (_stepOffset < 0) { _stepOffset = _cc.stepOffset; _cc.stepOffset = 0.03f; }
                NetGame.Instance?.Leapt(); return false;
            }

            // out over the side
            bool wants = wish.sqrMagnitude > 0.3f;
            _climbPush = (hit & CollisionFlags.Sides) != 0 && wants && under < 0.45f ? _climbPush + dt : Mathf.MoveTowards(_climbPush, 0, dt * 2f);
            bool ask = up && under < 0.2f && wants;
            if ((_climbPush > 0.16f || ask) && ClimbOut(wants ? (Quaternion.Euler(0, MoveYaw, 0) * wish).normalized : transform.forward, surface)) _climbPush = 0;
            return true;
        }

        /// <summary>What is really under me there: the bottom, or a step or a rock standing on it.</summary>
        float Bottom(float surface, float bed)
        {
            float from = Mathf.Max(surface, transform.position.y + eyeHeight) - 0.05f;
            int n = Physics.RaycastNonAlloc(new Vector3(transform.position.x, from, transform.position.z), Vector3.down, _ledges, Mathf.Min(from - bed, 2.5f), ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (!_ledges[i].collider.transform.IsChildOf(transform) && _ledges[i].normal.y > 0.5f) bed = Mathf.Max(bed, _ledges[i].point.y);
            return bed;
        }

        static readonly RaycastHit[] _ledges = new RaycastHit[12];

        /// <summary>Is there an edge ahead I can get up onto? Then up I go.</summary>
        bool ClimbOut(Vector3 way, float surface, bool wet = true)
        {
            way.y = 0; way.Normalize(); float brink = -1f;
            for (float d = 0.4f; d <= 1.05f; d += 0.15f)
            {
                var from = new Vector3(transform.position.x, surface + 1.25f, transform.position.z) + way * d;
                int n = Physics.RaycastNonAlloc(from, Vector3.down, _ledges, 1.3f, ~0, QueryTriggerInteraction.Ignore);
                float top = float.MinValue; bool steep = false;
                for (int i = 0; i < n; i++)
                {
                    if (_ledges[i].collider.transform.IsChildOf(transform)) continue;
                    if (_ledges[i].point.y > top) { top = _ledges[i].point.y; steep = _ledges[i].normal.y < 0.6f; }
                }
                if (top < surface - 0.04f || top > surface + 0.95f || steep) continue;
                if (brink < 0) brink = Mathf.Max(0.2f, d - 0.07f);      // (between the last place it wasn't and the first it was)
                var at = new Vector3(from.x, top + 0.03f, from.z);
                // room to stand there?
                bool free = true;
                foreach (var c in Physics.OverlapCapsule(at + Vector3.up * (_cc.radius + 0.05f), at + Vector3.up * (eyeHeight - 0.1f), _cc.radius * 0.8f, ~0, QueryTriggerInteraction.Ignore))
                    if (!c.transform.IsChildOf(transform)) { free = false; break; }
                if (!free) continue;
                _climbFrom = transform.position; _climbTo = at; _climbT = 1f;
                NetGame.Instance?.Hauled(new Vector3(transform.position.x, top, transform.position.z) + way * brink, way, _climbTakes = Mathf.Lerp(0.75f, 1.2f, Mathf.InverseLerp(0.25f, 0.85f, top - surface)));
                if (wet) Water.Splash(new Vector3(transform.position.x, surface, transform.position.z), 0.25f);
                StopSwim();
                _cc.enabled = false;
                return true;
            }
            return false;
        }

        /// <summary>Down on the rails of the underground, walking at the platform's edge (it is over a meter up): up onto it.</summary>
        bool UpFromRails(Vector3 wish)
        {
            if (!Deep.There || Aboard != null || Down || wish.sqrMagnitude < 0.04f || !_cc.enabled) return false; var s = Deep.StationAt(transform.position + Vector3.up * 0.5f); if (s == null) return false; var l = s.L(transform.position);
            if (Mathf.Abs(l.x) > Deep.Half || l.z > Deep.Platform - 0.45f || Mathf.Abs(l.y) < Deep.Edge - 0.1f || Mathf.Abs(l.y) > Deep.Edge + _cc.radius + 0.4f) return false;
            var to = s.y * -Mathf.Sign(l.y); return Vector3.Dot((Quaternion.Euler(0, _yaw, 0) * wish).normalized, to) > 0.5f && ClimbOut(to, s.at.y + Deep.Platform - 0.3f, false);
        }

        void ClimbStep(float dt)
        {
            _climbT = Mathf.MoveTowards(_climbT, 0f, dt / _climbTakes);
            float k = 1f - _climbT;
            // up first, then in over the edge
            float rise = AvatarBody.HaulRise(k, _climbTakes), over = Mathf.SmoothStep(0, 1, Mathf.Clamp01((k - 0.25f) / 0.75f));
            transform.position = new Vector3(Mathf.Lerp(_climbFrom.x, _climbTo.x, over), Mathf.LerpUnclamped(_climbFrom.y, _climbTo.y, rise), Mathf.Lerp(_climbFrom.z, _climbTo.z, over));
            transform.rotation = Quaternion.Euler(0, _yaw, 0);
            _eye = Mathf.Lerp(_eye, eyeHeight, 1f - Mathf.Exp(-9f * dt));
            PlaceHead(0);
            if (_climbT > 0f) return;
            _cc.enabled = true;
            _velocity = Vector3.zero; _fall = -1f; _lastFall = 0;
        }

        Vector3[] _chute, _chuteWalk; float _chuteAt, _chuteWent, _chuteLong, _chuteK, _chuteYaw; Rungs _chuteRungs; int _chuteIs; Vector3 _chuteFrom;
        /// <summary>On the steps of a slide: what my hands and feet are on.</summary>
        internal Rungs SlideRungs => _chute != null && _chuteAt < 1f && _chuteIs == 1 ? _chuteRungs : null;
        /// <summary>Down a slide: round to its steps, up them hand over hand, then along it faster and faster and off its end.</summary>
        /// <param name="to">The way round to the foot of the steps, on the ground.</param>
        public void SlideDown(Vector3[] way, Rungs steps = null, Vector3[] to = null)
        {
            if (Seated || OnRide || Down || way == null || way.Length < 3) return;
            StopSwim(); StopTumbling();
            _cc.enabled = false; _chute = way; _chuteAt = 0; _swimV = Vector3.zero;
            _climbFrom = transform.position; _chuteRungs = to != null && to.Length > 0 ? steps : null; _chuteWalk = to; _chuteIs = 0; _chuteWent = _chuteK = 0; _chuteYaw = transform.eulerAngles.y;
            if (_chuteRungs != null) { _chuteLong = 0; var p = _climbFrom; foreach (var q in to) { _chuteLong += new Vector2(q.x - p.x, q.z - p.z).magnitude; p = q; } _ladV.Set(new Vector2(_velocity.x, _velocity.z).magnitude); }
        }

        /// <summary>To the steps, up them and onto the top; true until I am there.</summary>
        bool SlideSteps(float dt)
        {
            var r = _chuteRungs; Vector3 at; float yaw, s = Mathf.Sqrt(Size), top = r.at[r.at.Length - 1].y - 0.12f * Size; float up = Mathf.Atan2(r.face.x, r.face.z) * Mathf.Rad2Deg;
            if (_chuteIs == 0)
            {
                _chuteWent = Mathf.Min(_chuteLong, _chuteWent + _ladV.To(3f * s, 2.2f, 1f, dt) * dt); float left = _chuteWent; Vector3 a = _climbFrom, b = _chuteWalk[0]; for (int i = 0; ; i++)
                { b = _chuteWalk[i]; float d = new Vector2(b.x - a.x, b.z - a.z).magnitude; if (left <= d || i == _chuteWalk.Length - 1) { at = Vector3.Lerp(a, b, d < 0.01f ? 1f : left / d); break; } left -= d; a = b; }
                at.y = Mathf.Lerp(_climbFrom.y, r.floor.y, Mathf.SmoothStep(0, 1, _chuteWent / Mathf.Max(0.05f, Mathf.Min(1.2f, _chuteLong)))); var go = b - a; float toGo = _chuteLong - _chuteWent;
                yaw = toGo < 0.35f || go.sqrMagnitude < 0.01f ? up : Mathf.Atan2(go.x, go.z) * Mathf.Rad2Deg; if (toGo <= 0.001f) { _chuteIs = 1; _ladV.Set(0); _ladY = at.y; }
            }
            else if (_chuteIs == 1)
            {
                _ladY = Mathf.Min(top, _ladY + _ladV.To(1.7f * s, 4f, 1f, dt) * dt); yaw = up; var p = r.at[0]; var q = r.at[r.at.Length - 1]; at = Vector3.LerpUnclamped(p, q, (_ladY - p.y) / (q.y - p.y)) - r.face * (0.32f * Mathf.Clamp(Size, 0.6f, 1.6f)); at.y = _ladY;
                float k = Mathf.Clamp01((_ladY - r.floor.y) / 0.4f); if (k < 1f) { var foot = _chuteWalk[_chuteWalk.Length - 1]; at.x = Mathf.Lerp(foot.x, at.x, k); at.z = Mathf.Lerp(foot.z, at.z, k); }
                _chuteFrom = at; if (_ladY >= top) { _chuteIs = 2; _chuteK = 0; }
            }
            else { _chuteK = Mathf.Min(1f, _chuteK + dt / 0.5f); yaw = up; at = Vector3.Lerp(_chuteFrom, _chute[0], Mathf.SmoothStep(0, 1, (_chuteK - 0.15f) / 0.85f)); at.y = Mathf.Lerp(_chuteFrom.y, _chute[0].y, Mathf.SmoothStep(0, 1, _chuteK / 0.6f)); }
            transform.position = at; _chuteYaw = Mathf.MoveTowardsAngle(_chuteYaw, yaw, 420f * dt); if (_chuteIs > 0) _yaw = Mathf.LerpAngle(_yaw, up, 1f - Mathf.Exp(-3f * dt));
            float turn = Mathf.DeltaAngle(_chuteYaw, _yaw); if (!ThirdPerson && Mathf.Abs(turn) > 115f) { turn = Mathf.Clamp(turn, -115f, 115f); _yaw = _chuteYaw + turn; }
            transform.rotation = Quaternion.Euler(0, _chuteYaw, 0); _bodyYaw = _chuteYaw; _eye = Mathf.Lerp(_eye, eyeHeight, 1f - Mathf.Exp(-9f * dt)); PlaceHead(turn);
            if (_chuteIs == 2 && _chuteK >= 1f) _chuteAt = 1f; return true;
        }

        bool ChuteStep(float dt)
        {
            if (_chute == null) return false;
            if (_chuteAt < 1f && _chuteRungs != null) return SlideSteps(dt);
            transform.rotation = Quaternion.Euler(0, _yaw, 0);
            if (_chuteAt < 1f)      // up the steps
            {
                _chuteAt = Mathf.Min(1f, _chuteAt + dt / 1.4f);
                float k = Mathf.SmoothStep(0, 1, _chuteAt);
                var at = Vector3.Lerp(_climbFrom, _chute[0], k); at.y = Mathf.Lerp(_climbFrom.y, _chute[0].y, Mathf.Sqrt(k));
                transform.position = at;
                var d = _chute[2] - _chute[0]; _yaw = Mathf.LerpAngle(_yaw, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 1f - Mathf.Exp(-6f * dt));
                _eye = Mathf.Lerp(_eye, eyeHeight, 1f - Mathf.Exp(-9f * dt));
                PlaceHead(0);
                return true;
            }
            _swimV.x = Mathf.Min(4.2f, _swimV.x + (2f + (_chuteAt > 2f ? 3.2f : 0f)) * dt);      // (x: how fast along it)
            _chuteAt = Mathf.Min(_chuteAt, _chute.Length);
            int i = Mathf.Clamp(Mathf.FloorToInt(_chuteAt) - 1, 0, _chute.Length - 2);
            float len = Mathf.Max(0.1f, (_chute[i + 1] - _chute[i]).magnitude);
            _chuteAt += Mathf.Max(0.8f, _swimV.x) * dt / len;
            i = Mathf.FloorToInt(_chuteAt) - 1;
            if (i >= _chute.Length - 1)
            {
                var off = (_chute[_chute.Length - 1] - _chute[_chute.Length - 2]).normalized * Mathf.Clamp(_swimV.x * 0.5f, 1.2f, 2f);
                transform.position = _chute[_chute.Length - 1] + Vector3.up * 0.05f;
                _chute = null; _cc.enabled = true; _velocity = new Vector3(off.x, 0, off.z); _fall = 0.4f; _groundAt = -9f;
                Airborne = true; _airFor = 0; if (_stepOffset < 0) { _stepOffset = _cc.stepOffset; _cc.stepOffset = 0.03f; }
                return false;
            }
            // (sitting: the body goes down by the length of its legs)
            transform.position = Vector3.Lerp(_chute[i], _chute[i + 1], _chuteAt - 1 - i);
            _eye = Mathf.Lerp(_eye, seatedEyeHeight, 1f - Mathf.Exp(-7f * dt));
            PlaceHead(0);
            return true;
        }
        /// <summary>Sitting on a slide, on the way down.</summary>
        public bool Sliding => _chute != null && _chuteAt >= 1f;

        /// <summary>Is it cloud I come down on? It gives, and throws me up again, a little less each time.</summary>
        bool OnCloud()
        {
            int n = Physics.RaycastNonAlloc(transform.position + Vector3.up * 0.3f, Vector3.down, _ledges, 0.6f, ~0, QueryTriggerInteraction.Ignore); for (int i = 0; i < n; i++) if (_ledges[i].collider.name.StartsWith("puff_")) return true; return false;
        }
        /// <summary>What I stand on throws me higher: a diving board, a bank of cloud.</summary>
        float Bounce()
        {
            int n = Physics.RaycastNonAlloc(transform.position + Vector3.up * 0.3f, Vector3.down, _ledges, 0.6f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (_ledges[i].collider.name.StartsWith("puff_")) { Together.Games.Sounds.Play("rustle", transform.position, 0.3f, 0.7f); return 1.65f; }      // (a bank of cloud: World/SkyTown.cs)
                var p = _ledges[i].collider.GetComponentInParent<Placed>();
                if (p != null && (p.catalogueId ?? "").StartsWith("pool_board")) { Together.Games.Sounds.Play("board", transform.position, 0.7f); return 1.6f; }
            }
            return 1f;
        }
    }
}
