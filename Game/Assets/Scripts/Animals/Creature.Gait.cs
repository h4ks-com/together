using System.Collections.Generic;
using UnityEngine;

namespace Together.Animals
{
    /// <summary>
    /// How an animal goes on its feet. The wish, 2026-12-24: "your animals running animation is just flicking legs back
    /// and forth on a still and unnaturally consistent speeds... ducks don't peck at the floor, they tilt completely and
    /// headsmack into the floor, with their legs straight the whole time", "the birds walking animation seems to consist
    /// of two legged jumping vibration, that is not how birds walk. deer seem to have flicking legs while their bodies
    /// slide along", "dogs... it's just legs swinging, nothing natural about that".
    ///
    /// So: each leg has a hip, a knee and an ankle (Limb), and a foot that is ON the ground while it is down: put down
    /// ahead of the animal, left where it is while the body goes over it, picked up behind and carried forward in an arc,
    /// the leg bending to do it. Which feet are down when is the gait, and it changes with the pace: four legs walk (each
    /// foot in turn), trot (opposite corners together) and gallop (hind pair, then fore pair, then all four off the
    /// ground); two legs walk foot by foot; a small bird, a rabbit or a squirrel hops (down together, a push, a real leap
    /// through the air, the body hardly moving while the feet are down). The body rides it: it sinks a little as legs
    /// bend, dips as a foot comes down and rises over it, rocks at a gallop, rolls from foot to foot (a duck waddles),
    /// leans into a turn, noses down setting off and sits back pulling up. A pigeon's head stays where it is while a foot
    /// is down and darts forward for the next step. Standing, feet shuffle back under it when it has turned on the spot.
    /// Eating, a bird tips forward from the hips with its legs bending, only as far as brings its bill to the ground: a
    /// quick jab or two and up again to look about; a four-legged one lowers its head and its shoulders and nibbles.
    /// </summary>
    public partial class Creature
    {
        bool _away;
        class Leg
        {
            public string name; public Limb limb; public bool front; public float side, off;
            /// <summary>In the animal's space, as modelled: its hip; the spot on the ground under its ankle; how high the ankle is.</summary>
            public Vector3 hip, home; public float ankleUp;
            /// <summary>In the world: where the foot is on (or over) the ground; where it last left it.</summary>
            public Vector3 at, from; public bool down = true, placed; public float step = -1f, lift, u;
            public Vector3 last; public bool lastDown; public float slid;
        }
        Leg[] _legs;
        float _legL, _gaitPhase, _cycle = 0.3f, _duty = 0.6f, _lead = 0.25f, _pair = 0.5f, _accel, _lastSpeed, _stoodFor = 1f;
        float _gy, _gz, _gx, _gPitch, _gRoll, _gYaw, _headZ, _trot, _gallop;
        bool _hopping; float _hopShare = 0.12f;
        float _peckBody, _peckHead, _peckDrop, _peckT, _peckWait = 0.5f, _depth; int _peckTaps = 1, _peckN; Vector3 _peckPivot;
        readonly Dictionary<string, float> _slid = new Dictionary<string, float>();
        static readonly Dictionary<string, float> NoFeet = new Dictionary<string, float>();

        /// <summary>For checking: each foot that is on the ground this frame, and how far it slid over it since the last.</summary>
        public Dictionary<string, float> FeetDown() => _legs == null ? NoFeet : _slid;
        string GaitSaid() => _legs == null ? "" : (_tail != null ? "tail " : "") + $"{_legs.Length} legs (a leg {_legL * size * 100f:0} cm; {(_hopping ? "hopping" : _gallop > 0.5f ? "galloping" : _trot > 0.5f ? "trotting" : "walking")}, a round of its feet every {_cycle * 100f:0} cm, each down {_duty * 100f:0}% of it); bill to the ground: body {_peckBody:0}, head {_peckHead:0} degrees";
        /// <summary>For tests: whether its legs have joints and its feet are planted.</summary>
        public bool JointedLegs => _legs != null;
        public bool Hopping => _hopping; public float Trotting => _trot; public float Galloping => _gallop;
        /// <summary>How far down it has its mouth to eat just now (0 up, 1 at the ground).</summary>
        public float Depth => _depth;

        static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

        void MakeLegs()
        {
            if (species.frog || species.crab || species.seal || species.shell) return;      // (bellies on the ground: they go their own ways)
            string[] names = species.bird ? new[] { "leg_l", "leg_r" } : new[] { "leg_fl", "leg_fr", "leg_bl", "leg_br" };
            var list = new List<Leg>();
            foreach (string n in names)
            {
                if (!_p.TryGetValue(n, out var pc) || pc.pos.y < 0.012f) return;
                var hip = pc.pos;
                var line = Limb.MiddleLine(_rig, pc.t, hip, Vector3.down, new[] { species.bird ? 0.45f : 0.5f, species.bird ? 0.9f : 0.86f }, 0.08f, out var far);
                if (line == null) return;
                float len = hip.y;
                var limb = Limb.Make(_rig, pc.t, new[] { hip, line[0], line[1] }, far, new[] { 0f, len * 0.14f, len * 0.06f });
                if (limb == null) return;
                list.Add(new Leg { name = n, limb = limb, front = species.bird || n.Contains("_f"), side = hip.x >= 0 ? 1f : -1f, hip = hip, home = new Vector3(line[1].x, 0, line[1].z), ankleUp = Mathf.Max(0.002f, line[1].y) });
            }
            _legs = list.ToArray(); _legL = _legs[0].hip.y;
            foreach (var g in _legs) { g.limb.Show(true); _legL = Mathf.Min(_legL, g.hip.y); }
            PeckSolve();
        }

        /// <summary>How far it has to tip (and its head to go down) for its mouth to come just to the ground.</summary>
        void PeckSolve()
        {
            if (!_m.TryGetValue("mouth", out var mouth) || !_p.TryGetValue("head", out var head)) return;
            Vector3 hp = _p.TryGetValue("neck", out var neck) ? neck.pos : head.pos;
            float bodyMax, headMax, drop;
            if (species.bird) { _peckPivot = new Vector3(0, _legs[0].hip.y, _legs[0].hip.z); bodyMax = 70f; headMax = species.neck ? 62f : 50f; drop = _legL * 0.25f; }
            else { _peckPivot = new Vector3(0, _hipY, _hipZ); bodyMax = 13f; headMax = 80f; drop = 0f; }
            var pivot = _peckPivot;
            float Y(float q)
            {
                var b = Quaternion.AngleAxis(q * bodyMax, Vector3.right); var h = Quaternion.AngleAxis(q * headMax, Vector3.right);
                var m = hp + h * (mouth - hp); return (pivot + Vector3.down * (drop * q) + b * (m - pivot)).y;
            }
            float lo = 0, hi = 1; const float floor = 0.004f;
            if (Y(1) > floor) lo = 1; else for (int i = 0; i < 18; i++) { float mid = (lo + hi) * 0.5f; if (Y(mid) > floor) lo = mid; else hi = mid; }
            _peckBody = lo * bodyMax; _peckHead = lo * headMax; _peckDrop = lo * drop;
        }

        // ---- a tail that is long enough to have a way of its own: it hangs behind what the body does, swings with the
        //      steps, streams at a gallop, curls round a body lying down; a dog's wag runs down it, a cat's is never still
        Limb _tail; float _tailYaw, _tailPitch;
        void MakeTail()
        {
            if (species.bird || !_p.TryGetValue("tail", out var pc) || !Limb.Middle(_rig, pc.t, out var mid)) return;
            var along = mid - pc.pos; if (along.magnitude < 0.02f) return;
            var line = Limb.MiddleLine(_rig, pc.t, pc.pos, along, new[] { 0.34f, 0.67f }, 0.1f, out var far);
            if (line == null) return; float len = (far - pc.pos).magnitude; if (len < 0.07f) return;
            _tail = Limb.Make(_rig, pc.t, new[] { pc.pos, line[0], line[1] }, far, new[] { 0f, len * 0.16f, len * 0.16f });
            if (_tail != null) _tail.Show(true);
        }
        void TailPose(Quaternion root, float dt, float t, float yawRate, float pace)
        {
            _tailYaw = _tailY.To(Mathf.Clamp(-yawRate * 0.08f, -30f, 30f), 1.5f, 0.5f, dt);
            float ph = _gaitPhase * 2f * Mathf.PI;
            _tailPitch = _tailP.To(-Mathf.Clamp(_accel * 2f, -12f, 12f) + 7f * Mathf.Sin(ph - 1.2f) * _gallop * pace - Mathf.Clamp(_nod.x, -10f, 10f), 2.2f, 0.55f, dt);
            float wag = species.dog ? Mathf.Max(_happy, 0.25f * (state == Sit ? 1 : 0)) : 0f, cat = species.cat ? 1f : 0f, curl = 28f * _lie + 16f * _sit;
            float y1 = _tailYaw + Mathf.Sin(ph - 0.8f) * 6f * pace + Mathf.Sin(t * 15f - 0.9f) * 16f * wag + Mathf.Sin(t * 1.6f - 0.9f) * 12f * cat + curl;
            float y2 = _tailYaw * 1.3f + Mathf.Sin(ph - 1.6f) * 8f * pace + Mathf.Sin(t * 15f - 1.8f) * 20f * wag + (Mathf.Sin(t * 1.6f - 1.8f) * 16f + Mathf.Sin(t * 7f) * 7f * Mathf.Clamp01(Mathf.PerlinNoise(t * 0.4f, 5f) * 3f - 1.7f)) * cat + curl * 1.3f;
            var e1 = Quaternion.AngleAxis(y1, Vector3.up) * Quaternion.AngleAxis(_tailPitch, Vector3.right);
            var e2 = Quaternion.AngleAxis(y2, Vector3.up) * Quaternion.AngleAxis(_tailPitch * 1.3f, Vector3.right);
            _tail.Turn(0, root); _tail.Turn(1, root * e1); _tail.Turn(2, root * e1 * e2);
        }

        /// <summary>Before the body is placed: which feet are down, and what the body does over them.</summary>
        void Gait(float dt, float went, float yawRate, float land)
        {
            _gy = _gz = _gx = _gPitch = _gRoll = _gYaw = _headZ = 0f;
            // ---- eating
            if (_eat > 0.01f && _legs != null)
            {
                _peckT += dt;
                if (species.bird)
                {
                    // up and looking about; a quick jab or a few at the ground; up again
                    const float tap = 0.2f; float total = _peckWait + _peckTaps * tap + 0.2f;
                    if (_peckT > total) { _peckT = 0; _peckN++; var r = new System.Random(seed * 31 + _peckN); _peckWait = 0.25f + 1.1f * (float)(r.NextDouble() * r.NextDouble()); _peckTaps = 1 + r.Next(3); }
                    float x = _peckT - _peckWait, d = 0;
                    if (x > 0)
                    {
                        if (x >= _peckTaps * tap) d = 1f - Smooth((x - _peckTaps * tap) / 0.2f);
                        else
                        {
                            int k = Mathf.Min(_peckTaps - 1, (int)(x / tap)); float w = (x - k * tap) / tap, low = k == 0 ? 0f : 0.6f;
                            d = w < 0.45f ? Mathf.Lerp(low, 1f, Smooth(w / 0.45f)) : w < 0.7f || k == _peckTaps - 1 ? 1f : Mathf.Lerp(1f, 0.6f, Smooth((w - 0.7f) / 0.3f));
                        }
                    }
                    _depth = d * _eat;
                }
                else
                {
                    // head down, nibbling; up to look about now and then
                    float period = 6f + (seed & 3), x = Mathf.Repeat(_peckT + (seed & 7), period);
                    float look = x > period - 1.7f ? Smooth(Mathf.Min(x - (period - 1.7f), period - x) / 0.35f) : 0f;
                    _depth = (1f - 0.8f * look - 0.035f * (0.5f + 0.5f * Mathf.Sin(Time.time * 23f)) * (1f - look)) * _eat;
                }
            }
            else { _depth = 0; _peckT = 0; }
            if (_legs == null) return;

            float S = size, L = _legL * S, v = _speed;
            _stoodFor = went / dt > 0.02f ? 0f : _stoodFor + dt;
            _accel = Ease(_accel, Mathf.Clamp((v - _lastSpeed) / dt, -30f, 30f), 5f, dt); _lastSpeed = v;
            float walkV = Mathf.Max(0.05f, species.walk * S), runV = Mathf.Max(walkV * 1.6f, species.run * S);
            bool four = _legs.Length == 4, hop = false;
            float fast = Mathf.Clamp01((v - walkV * 1.5f) / Mathf.Max(0.2f, runV - walkV * 1.5f));
            float cycle, duty, lead = 0.25f, pair = 0.5f;
            if (!four)
            {
                // (a crow or a raven walks, and bounds along only in a hurry; the small ones always hop)
                hop = species.hops && !((species.id == "crow" || species.id == "raven") && v < runV * 0.75f);
                if (hop) { cycle = Mathf.Max(3.2f * L, v * 0.26f); duty = 0.34f; pair = 0.06f; }
                else { cycle = L * Mathf.Lerp(1.8f, 2.6f, fast); duty = Mathf.Lerp(0.62f, 0.46f, fast); }
                _trot = _gallop = 0;
            }
            else if (species.hops) { hop = true; cycle = Mathf.Max(4f * L, v * 0.3f); duty = 0.3f; pair = 0.08f; lead = 0.85f; _trot = _gallop = 0; }
            else
            {
                bool can = !species.hog && runV > walkV * 2.6f;
                _trot = Smooth(Mathf.InverseLerp(walkV * 1.25f, walkV * 2.2f, v));
                _gallop = can ? Smooth(Mathf.InverseLerp(runV * 0.5f, runV * 0.8f, v)) : 0f;
                cycle = L * Mathf.Lerp(Mathf.Lerp(1.9f, 2.6f, _trot), 6.5f, _gallop); duty = Mathf.Lerp(Mathf.Lerp(0.62f, 0.5f, _trot), 0.2f, _gallop);
                lead = Mathf.Lerp(Mathf.Lerp(0.25f, 0.5f, _trot), 0.45f, _gallop); pair = Mathf.Lerp(0.5f, 0.1f, _gallop);
            }
            cycle = Mathf.Max(cycle, v / 7f);      // (no legs go round faster than this)
            _hopping = hop;
            float ease = 1f - Mathf.Exp(-8f * dt);
            _cycle = Mathf.Lerp(_cycle, cycle, ease); _duty = Mathf.Lerp(_duty, duty, ease); _lead = Mathf.Lerp(_lead, lead, ease); _pair = Mathf.Lerp(_pair, pair, ease);
            _gaitPhase += went * (land > 0.5f ? 1f : 0f) / Mathf.Max(0.01f, _cycle);
            foreach (var g in _legs) g.off = (four && !g.front ? _lead : 0f) + (g.side > 0 ? _pair : 0f);
            float ph = Mathf.Repeat(_gaitPhase, 1f), pace = Mathf.Clamp01(v / (walkV * 0.6f)) * land;
            if (pace < 0.001f) return;

            // ---- the body over them
            float y = 0f, dip = 0f; bool covered = false; float back = 1f, fwd = 1f;
            foreach (var g in _legs)
            {
                float f = Mathf.Repeat(ph + g.off, 1f);
                if (f < _duty) { covered = true; dip += Mathf.Sin(Mathf.PI * f / _duty); }
                else { back = Mathf.Min(back, f - _duty); fwd = Mathf.Min(fwd, 1f - f); }
            }
            if (!covered && v > 0.05f)
            {
                // every foot off the ground: up and over, as high as the time in the air makes it
                float len = back + fwd, u = back / Mathf.Max(1e-4f, len), T = len * _cycle / v;
                y += Mathf.Min(L * (hop ? 1.4f : 0.5f), 9.81f * T * T / 8f) * 4f * u * (1f - u);
            }
            dip /= _legs.Length;
            y -= L * (hop ? 0.26f : 0.12f * _gallop) * dip * pace;                                  // (sinking onto its legs as they take it, before they push)
            float A = hop ? 0f : L * Mathf.Lerp(0.02f, 0.05f, _trot) * (1f - _gallop) * pace;      // (walk and trot: lowest as a foot comes down, highest over it)
            float ys = -A * Mathf.Cos(4f * Mathf.PI * ph), yh = four ? -A * Mathf.Cos(4f * Mathf.PI * (ph + _lead)) : ys;
            y += (ys + yh) * 0.5f;
            y -= L * Mathf.Lerp(0.09f, 0.13f, Mathf.Max(_trot, _gallop)) * pace;                    // (legs a little bent while it goes)
            _gy = y / S;
            float pitch = four ? Mathf.Atan2(yh - ys, Mathf.Max(0.05f, Mathf.Abs(_shoulderZ - _hipZ)) * S) * Mathf.Rad2Deg : 0f;
            pitch += 7f * _gallop * Mathf.Cos(2f * Mathf.PI * ph) * pace;                           // (a gallop rocks: nose down as the fore feet land)
            pitch += Mathf.Clamp(_accel * (four ? 1.3f : 2.2f), -7f, 9f) * land;                    // (nose down setting off, sat back pulling up)
            _gPitch = pitch;
            bool waddles = species.swims && !four;
            float turn = 2f * Mathf.PI * (ph - _duty * 0.5f), sway = hop ? 0f : Mathf.Cos(turn) * pace;
            _gRoll = (four ? 1.6f * (1f - _gallop) : waddles ? 9f : species.id == "pigeon" ? 3.5f : 2.5f) * sway - Mathf.Clamp(yawRate * v * 0.02f, -12f, 12f) * land;
            _gx = -Mathf.Abs(_legs[0].hip.x) * (waddles ? 0.45f : 0.12f) * sway;
            _gYaw = hop ? 0f : (waddles ? 6f : four ? 1.5f : 2.5f) * Mathf.Sin(turn) * pace;
            // (a hop: the body hardly moves while the feet are down, and goes all the way in the leap)
            // (but never left further behind where it really is than a leg and a half)
            _hopShare = Mathf.Max(Mathf.Min(0.12f, 1.1f * L / Mathf.Max(0.01f, _cycle)), _duty - 1.5f * L / Mathf.Max(0.01f, _cycle));
            if (hop && v > 0.05f) { float g2 = ph < _duty ? _hopShare * ph / _duty : _hopShare + (1f - _hopShare) * (ph - _duty) / (1f - _duty); _gz = _cycle * (g2 - ph) * pace / S; }
            // (a pigeon's head: still in the air while a foot is down, then darted forward)
            float bob = species.id == "pigeon" || species.id == "heron" ? 1f : species.id == "crow" || species.id == "raven" || species.neck || species.swims ? 0.5f : species.bird && !species.hops ? 0.4f : 0f;
            if (bob > 0 && !hop && !four)
            {
                float h = Mathf.Repeat(2f * ph + 0.15f, 1f);
                _headZ = (h < 0.7f ? 0.5f - h / 0.7f : -0.5f + Smooth((h - 0.7f) / 0.3f)) * 0.21f * _cycle * bob * pace / S;
            }
        }

        bool MayStep(Leg leg)
        {
            foreach (var o in _legs)
            {
                if (o == leg || o.step < 0) continue;
                if (_legs.Length != 4 || o.front == leg.front || o.side == leg.side) return false;      // (only the opposite corner may be in the air with it)
            }
            return true;
        }

        /// <summary>After the body is placed: each foot where it belongs, and the leg bent to reach it.</summary>
        void LegsPose(float dt)
        {
            float S = size, L = _legL * S; var root = transform;
            bool four = _legs.Length == 4, standing = _stoodFor > 0.12f;
            float free = Mathf.Max(species.bird ? Smooth(_air) : _air, _swim);
            var heading = root.forward;
            _slid.Clear();
            // (high up and small, its feet drawn up in its feathers: there is nothing of them to see)
            bool away = species.bird && !Always && _tall < (_away ? 0.022f : 0.018f) && _air > 0.99f && _reach < 0.02f && !(species.wader || _legL > species.body * 0.75f); if (away != _away) { _away = away; foreach (var leg in _legs) { leg.limb.Away(away); leg.placed = false; } } if (away) { LegSwing = 0; return; }
            foreach (var leg in _legs)
            {
                if (_p.TryGetValue(leg.name, out var pc)) { pc.t.rotation = _rig.rotation * pc.rest; pc.t.localScale = pc.scale * Mathf.Max(0.02f, 1f - _curl); }
                if (_curl > 0.5f) { leg.limb.Rest(); leg.placed = false; continue; }
                var neutral = root.TransformPoint(new Vector3(leg.home.x, 0, leg.home.z) * S); neutral.y = Lay(neutral);
                if (!leg.placed || free > 0.6f || (leg.at - neutral).sqrMagnitude > L * L * 9f + 0.01f) { leg.placed = true; leg.at = neutral; leg.down = true; leg.step = -1f; leg.lift = 0; leg.u = 0; }
                else if (standing)
                {
                    if (leg.step < 0 && !leg.down) { leg.step = 0; leg.from = leg.at; }      // (it stopped with this one in the air: it puts it down)
                    var off = leg.at - neutral; off.y = 0;
                    if (leg.step < 0 && off.sqrMagnitude > L * L * 0.09f && MayStep(leg)) { leg.step = 0; leg.from = leg.at; leg.down = false; }
                    if (leg.step >= 0)
                    {
                        leg.step += dt / 0.17f; leg.u = Mathf.Clamp01(leg.step);
                        leg.at = Vector3.Lerp(leg.from, neutral, Smooth(leg.step)); leg.lift = Mathf.Sin(Mathf.PI * leg.u) * L * 0.16f;
                        if (leg.step >= 1f) { leg.step = -1f; leg.down = true; leg.at = neutral; leg.lift = 0; leg.u = 0; }
                    }
                    if (leg.step < 0) leg.at.y = Ease(leg.at.y, Lay(leg.at), 14f, dt);
                }
                else
                {
                    leg.step = -1f;
                    float f = Mathf.Repeat(_gaitPhase + leg.off, 1f);
                    if (f < _duty) { if (!leg.down) { leg.down = true; leg.at.y = Lay(leg.at); } leg.at.y = Ease(leg.at.y, Lay(leg.at), 14f, dt); leg.lift = 0; leg.u = 0; }
                    else
                    {
                        if (leg.down) { leg.down = false; leg.from = leg.at; }
                        float u = (f - _duty) / (1f - _duty); leg.u = u;
                        // (down again ahead of where it will be standing then, by half of what the body goes over it)
                        var to = neutral + heading * ((1f - u) * (1f - _duty) * _cycle + (_hopping ? _hopShare : _duty) * _cycle * 0.5f); to.y = Lay(to);
                        leg.at = Vector3.Lerp(leg.from, to, Smooth(u));
                        leg.lift = Mathf.Sin(Mathf.PI * u) * L * (_hopping ? 0.3f : Mathf.Lerp(0.14f, 0.3f, Mathf.Max(_trot * 0.6f, _gallop)));
                    }
                }
                var ankle = leg.at + Vector3.up * (leg.ankleUp * S + leg.lift);
                if (_lie > 0) ankle += heading * ((leg.front && four ? 0.55f : 0.12f) * L * _lie);      // (lying down, its fore paws out in front of it)
                var target = _rig.InverseTransformPoint(ankle); float folded = 0f, trailing = 0f;
                if (free > 0.001f)
                {
                    Vector3 loose;
                    if (species.bird && _swim < 0.5f)
                    {
                        // flying: folded right up, the knee in among the belly feathers and the toes lying back under the tail
                        // (the wish, 2026-12-24: "birds don't fly with their feet stuck out"); a long-legged wader trails
                        // them straight out behind instead. Only as it comes down to land do they reach down and forward.
                        bool longLegs = species.wader || _legL > species.body * 0.75f;
                        var tuck = leg.hip + (longLegs ? new Vector3(0, -0.04f * _legL, -0.93f * _legL) : new Vector3(0, -0.05f * _legL, -0.34f * _legL));
                        loose = Vector3.Lerp(tuck, new Vector3(leg.home.x, leg.ankleUp + 0.12f * _legL, leg.home.z + 0.3f * _legL), _reach);
                        folded = free * (1f - _reach) * (longLegs ? 0f : 1f); trailing = free * (1f - _reach);
                    }
                    else
                    {
                        // nothing under its feet (afloat, or in the air in flying gear): it paddles
                        float tp = (Time.time * 2.2f + leg.off) * Mathf.PI * 2f;
                        loose = new Vector3(leg.home.x, leg.ankleUp + _legL * (0.1f + 0.16f * Mathf.Max(0, Mathf.Sin(tp))), leg.home.z + _legL * 0.32f * Mathf.Cos(tp));
                    }
                    target = Vector3.Lerp(target, loose, free);
                }
                var pole = leg.front && four ? Vector3.forward : Vector3.back;
                if (folded > 0.001f) pole = Vector3.Slerp(pole, new Vector3(0, 0.99f, -0.14f), folded);
                leg.limb.Reach(target, pole, free > 0.5f ? 1f : 1.12f);
                // its foot: flat on the ground while it is down, toes hanging as it is carried
                float toe = leg.down ? 0f : Mathf.Sin(Mathf.PI * leg.u) * (species.bird ? 30f : 48f);
                var flat = Quaternion.Inverse(_rig.localRotation) * _lies * Quaternion.AngleAxis(toe, Vector3.right);
                leg.limb.Turn(2, free > 0.01f ? Quaternion.Slerp(flat, leg.limb.Lower * Quaternion.AngleAxis(species.bird ? Mathf.Lerp(25f, 60f, trailing) : 30f, Vector3.right), free) : flat);
                // (for checking: how far a foot that is down has moved over the ground)
                var now = leg.limb.bones[2].position; bool isDown = leg.down && leg.step < 0 && free < 0.01f;
                if (isDown && leg.lastDown) _slid[leg.name] = new Vector2(now.x - leg.last.x, now.z - leg.last.z).magnitude;
                leg.last = now; leg.lastDown = isDown;
            }
            var first = _legs[0]; var a = first.limb.bones[2].position - first.limb.bones[0].position;
            LegSwing = Mathf.Atan2(Vector3.Dot(a, heading), Mathf.Max(1e-4f, -a.y)) * Mathf.Rad2Deg;
        }
    }
}
