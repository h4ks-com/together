using System.Collections.Generic;
using Together.Moving;
using Together.Player;
using UnityEngine;

namespace Together.Build
{
    /// <summary>
    /// A ride somebody jumped off while it was going. It rolls on by itself, slower and slower, sways, tips over away from whoever left it and lies there; a board only
    /// rolls to a stop. Where it will end is worked out the moment it is left (not on the rails, not in the water, not through a wall, not over an edge, not into a
    /// house), and that is its place from then on, for everybody and in what is saved: what is seen on the way is only the way there, in every game alike.
    /// Got on again, it is lifted upright under its rider.
    /// </summary>
    public partial class Ride
    {
        const float Slows = 2.1f, Furthest = 9f;
        Vector3? _leaves; bool _free, _tips, _hit; float _freeFor, _freeTime, _freeWay, _go0, _go1, _tipTo, _tipSide, _crankTo, _freeLook, _trF, _trB; Vector3 _wayA, _wayB, _wayDa, _wayDb; Quaternion _wayEnd = Quaternion.identity, _wayRot; Spring _tip;

        /// <summary>It is about to be left going so fast (said just before the getting off).</summary>
        public void LeavesGoing(Vector3 v) { v.y = 0; _leaves = v; }
        /// <summary>For checking: rolling on with nobody on it; lying on its side.</summary>
        public bool Alone => _free;
        public bool Lying => kind != null && Lies(transform.rotation);
        static bool Lies(Quaternion q) => (q * Vector3.up).y < 0.75f;
        Quaternion Own => Quaternion.Inverse(Quaternion.LookRotation(_fwd, Vector3.up));

        bool RollOn()
        {
            var v = _leaves ?? Vector3.zero; _leaves = null; float s = v.magnitude; var me = Me;
            if (s < 1.6f || kind.fly || !_going || _load.Count > 0 || placed == null || me == null || me.Aboard != null || Taken(Passenger) || Taken(Third)) return false;
            var p = transform.position; p.y -= Lift; if (!Floor(p, out p, out var up) || !Outside(p)) return false; bool rails = World.RailSafe.On(p);
            float side = Vector3.Dot(me.transform.position - p, transform.rotation * _right) > 0 ? -1f : 1f, yaw = HeadingNow, gone = 0; _wayA = p; var dir = Quaternion.Euler(0, yaw, 0) * Vector3.forward; var first = dir; bool falls = !kind.board, hit = false; const float ds = 0.25f; float slows = Mathf.Max(Slows, s * s / (2f * Furthest));
            for (int i = 0; i < 100; i++)
            {
                if (rails) s = Mathf.Max(s, 2.4f); else if (s < (falls ? 1.1f : 0.4f) || gone > Furthest) break;
                var q = p + dir * ds; if (Wall(p, dir, ds)) { hit = true; break; }
                if (!Floor(q, out q, out var n) || Mathf.Abs(q.y - p.y) > 0.17f || Wet(q) || !Outside(q)) { hit = s > 2f; break; }
                bool on = World.RailSafe.On(q); if (!rails && (on || World.RailSafe.On(q + dir * 1.4f))) { hit = s > 2f; break; }      // (it doesn't go onto the rails; left on them, it rolls clear)
                rails = on; p = q; up = n; gone += ds; s = Mathf.Sqrt(Mathf.Max(0, s * s - 2f * slows * ds)); if (falls) { yaw += side * ds * 2.4f; dir = Quaternion.Euler(0, yaw, 0) * Vector3.forward; }
            }
            if (rails) return false;
            if (falls)
            {
                // it needs a bike's height of clear ground beside it to lie on, on the one side or the other
                bool Clear(float to) { var r = Vector3.Cross(Vector3.up, dir) * to; var there = p + r * 0.95f; return !Wall(p, r, 0.35f) && Floor(there, out var g, out _) && Mathf.Abs(g.y - p.y) < 0.4f && !Wet(g) && !World.RailSafe.On(there + r * 0.3f) && Outside(there); }
                if (!Clear(side)) { side = -side; if (!Clear(side)) falls = false; }
            }
            up = Vector3.Slerp(Vector3.up, up, 0.9f); var level = Quaternion.LookRotation(Vector3.ProjectOnPlane(dir, up), up); var rot = (falls ? level * Quaternion.Euler(0, 0, -side * LiesAt(side)) : level) * Own; if (falls) p += up * 0.018f;
            var end = new HouseLayout.State { key = placed.key, id = placed.catalogueId, present = true, pos = p, rot = rot };
            _speed = v.magnitude; Free(Rider); Free(Wheeled); SetOff(first, p, rot, hit);
            var net = Net.NetGame.Instance; if (net != null) net.SendHandPlace(end); else HouseLayout.Apply(end, true);
            transform.SetPositionAndRotation(_wayA, _wayRot); return true;
        }

        /// <summary>From where it is now, facing so, to where it will lie or stand.</summary>
        void SetOff(Vector3 dir, Vector3 to, Quaternion rot, bool hit)
        {
            _free = true; _going = false; _parked = false; _alone = 0; _hit = false; _freeFor = _freeLook = 0; _wayRot = transform.rotation; _wayA = transform.position; _wayA.y -= Lift; _wayB = to; _wayEnd = rot;
            var frame = rot * Quaternion.Inverse(Own); var f = frame * Vector3.forward; f.y = 0; f = f.sqrMagnitude > 1e-4f ? f.normalized : dir; _tips = !kind.board && Lies(rot);
            float way = Vector3.Distance(_wayA, to); _freeWay = way; _wayDa = dir * way; _wayDb = f * way; _go0 = Mathf.Max(0.6f, _speed); _go1 = hit ? Mathf.Sqrt(Mathf.Max(0.2f, _go0 * _go0 - 2f * Slows * way)) : 0.3f;
            _freeTime = Mathf.Clamp(2f * way / (_go0 + _go1), 0.25f, 7f);
            // which way over it lies, and how far; and a pedal that would be under it goes to the top
            var r = Vector3.Cross(Vector3.up, f); float over = Mathf.Asin(Mathf.Clamp(Vector3.Dot(frame * Vector3.up, r), -1f, 1f)) * Mathf.Rad2Deg; _tipSide = _tips ? Mathf.Sign(over) : 1f; _tipTo = _tips ? LiesAt(_tipSide) : 0; _tip.x = -_lean.x; _tip.v = 0; _wasOn = false;
        }

        /// <summary>How far over it goes until the end of its handlebar, or a pedal, is on the ground (degrees).</summary>
        float LiesAt(float side)
        {
            float a = 78f; foreach (var m in _marks) if (m.Key.StartsWith("grip")) { float x = Vector3.Dot(m.Value, _right) * side; if (x > 0.05f) a = Mathf.Min(a, Mathf.Atan2(m.Value.y, x + 0.03f) * Mathf.Rad2Deg); }
            _crankTo = _crank; if (!_pieces.TryGetValue("crank", out var c)) return a;
            foreach (var kv in _pieces)
            {
                if (!kv.Key.StartsWith("pedal_")) continue; float x = Vector3.Dot(kv.Value.at, _right) * side; if (x <= 0) continue;
                var arm = kv.Value.at - c.at; float best = -9f; for (int d = 0; d < 360; d += 10) { float h = (Quaternion.AngleAxis(_crank + d, _right) * arm).y; if (h > best) { best = h; _crankTo = _crank + d; } }
                a = Mathf.Min(a, Mathf.Atan2(c.at.y + best, x + 0.045f) * Mathf.Rad2Deg);
            }
            return a;
        }

        void AloneStep(float dt)
        {
            if (Time.time > _freeLook)
            {
                // (somebody has put it somewhere else meanwhile: that is where it is)
                _freeLook = Time.time + 0.2f; var now = HouseLayout.Current(placed.key); if ((now.pos - _wayB).sqrMagnitude > 1e-4f) { Ends(); transform.SetPositionAndRotation(now.pos, now.rot); _rest = _settled = now.pos; return; }
            }
            _freeFor += dt; float t = Mathf.Min(_freeFor, _freeTime), go = _freeFor < _freeTime ? Mathf.Lerp(_go0, _go1, t / _freeTime) : 0, gone = _go0 * t + (_go1 - _go0) * t * t / (2f * _freeTime), u = Mathf.Clamp01(gone * 2f / Mathf.Max(0.01f, (_go0 + _go1) * _freeTime)), u2 = u * u, u3 = u2 * u;
            var at = _wayA * (2 * u3 - 3 * u2 + 1) + _wayDa * (u3 - 2 * u2 + u) + _wayB * (3 * u2 - 2 * u3) + _wayDb * (u3 - u2);
            var f = _wayA * (6 * u2 - 6 * u) + _wayDa * (3 * u2 - 4 * u + 1) + _wayB * (6 * u - 6 * u2) + _wayDb * (3 * u2 - 2 * u); f.y = 0; f = f.sqrMagnitude > 1e-6f ? f.normalized : (_wayDb.sqrMagnitude > 1e-6f ? _wayDb.normalized : _wayEnd * _fwd);
            float moved = go * dt; _speed = go; _rolled += moved; _accel = _yawRate = 0; at.y = OnWheels(at, f, 0, dt, out _trF, out _trB); var level = Quaternion.LookRotation(f, Vector3.up) * Quaternion.Euler(_pitch, 0, 0);
            float w = 0; if (_tips)
            {
                // swaying more and more as it slows, until it doesn't come back
                float until = Mathf.Max(0.05f, _freeTime - 1f);
                if (_freeFor < until) { float k = _freeFor / until; _tip.To(Mathf.Sin(_freeFor * 5.2f) * Mathf.Lerp(0.8f, 6f, k * k) * _tipSide, 1.6f, 0.8f, dt); }
                else if (!_hit)
                {
                    for (float left = dt; left > 0; left -= 0.01f) { float h = Mathf.Min(0.01f, left), way = _tip.x * _tipSide; _tip.v += _tipSide * (30f + 620f * Mathf.Sin(Mathf.Clamp(way, 0f, 90f) * Mathf.Deg2Rad)) * h; _tip.x += _tip.v * h; }
                    if (_tip.x * _tipSide >= _tipTo) { _hit = true; _tip.x = _tipTo * _tipSide; _tip.v *= -0.16f; Games.Sounds.Play("clang", at, 0.16f, 0.8f); }
                }
                else { _tip.v += _tipSide * 420f * dt; _tip.x += _tip.v * dt; if (_tip.x * _tipSide >= _tipTo) { _tip.x = _tipTo * _tipSide; _tip.v = Mathf.Abs(_tip.v) > 25f ? _tip.v * -0.16f : 0; } }
                w = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(12f, _tipTo * 0.95f, _tip.x * _tipSide)); if (_freeFor > until) _crank = Mathf.MoveTowards(_crank, _crankTo, 460f * dt);
            }
            else { _tip.To(0, 1.6f, 0.8f, dt); w = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(_freeTime, _freeTime + 0.4f, _freeFor)); }
            // (its front wheel falls to the side it leans to, and lies straight in the end)
            _bars.To(Mathf.Clamp(_tip.x * 1.6f, -16f, 16f) * (1f - w), 1.8f, 0.8f, dt); _stand.To(_tips ? 1f : 0f, 0.45f, dt); _lean.Set(-_tip.x);
            var end = _wayEnd * Quaternion.Inverse(Own); if (_tips) end = end * Quaternion.Euler(0, 0, _tipTo * _tipSide); level = Quaternion.Slerp(level, end, w); at.y = Mathf.Lerp(at.y, _wayB.y, w); _trF *= 1f - w; _trB *= 1f - w;
            if (kind.hover) { _float = Mathf.MoveTowards(_float, 1f, dt * 2.2f); _crank = (_crank + dt * 1200f) % 360f; at += Vector3.up * Lift; Under(); }
            // (jumped off in a bend or on a slope: from the way it was)
            var frame = level * Quaternion.Euler(0, 0, -_tip.x); transform.SetPositionAndRotation(at, Quaternion.Slerp(_wayRot, frame * Own, Mathf.SmoothStep(0, 1, _freeFor / 0.18f))); AtRest(); Noise(go > 0.35f, false, false);
            if (_freeFor > _freeTime + 0.4f && (!_tips || _hit && _tip.v == 0) || _freeFor > _freeTime + 4f) Ends();
        }

        /// <summary>It lies, or stands, where it was going to: a thing in the world like any other again.</summary>
        void Ends()
        {
            if (!_free) return; _free = false; _going = false; _parked = true; _trF = _trB = 0; _speed = _pitch = _accel = _yawRate = _lastSpeed = _pedal = 0; _nose.Set(0); _lean.Set(0); _axled = false; _over.Set(Quaternion.identity); _wasOn = false; _footDown.Set(1); if (_noise != null) _noise.Stop();
            if (kind.hover) { _rest = _wayB; transform.rotation = _wayEnd; transform.position = _settled = _wayB + Vector3.up * Lift; } else { transform.SetPositionAndRotation(_wayB, _wayEnd); _rest = _settled = _wayB; }
            foreach (var c in _off) if (c != null) c.enabled = true; _off.Clear();
        }

        bool Floor(Vector3 at, out Vector3 on, out Vector3 up)
        {
            int n = Physics.RaycastNonAlloc(at + Vector3.up * 0.7f, Vector3.down, _hits, 1.6f, ~0, QueryTriggerInteraction.Ignore); float best = float.MaxValue; on = at; up = Vector3.up;
            for (int i = 0; i < n; i++) if (_hits[i].distance < best && !Ignored(_hits[i].collider)) { best = _hits[i].distance; on.y = _hits[i].point.y; up = _hits[i].normal; }
            if (up.y < 0.6f) up = Vector3.up; if (kind.hover && World.Water.Over(at, out float sea, out _) && sea > on.y && sea < at.y + 0.7f) { on.y = sea; up = Vector3.up; return true; } return best < 9f;
        }
        bool Wet(Vector3 at) => !kind.hover && World.Water.Over(at, out float sea, out _) && sea > at.y - 0.05f;
        bool Wall(Vector3 at, Vector3 dir, float far)
        {
            int n = Physics.SphereCastNonAlloc(at + Vector3.up * 0.62f, 0.24f, dir, _hits, far + Mathf.Max(0.35f, _front * 0.8f), ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (_hits[i].distance > 0 && _hits[i].normal.y < 0.7f && !Ignored(_hits[i].collider)) return true; return false;
        }
    }
}
