using System;
using System.Collections.Generic;
using UnityEngine;

namespace Together.Ships
{
    /// <summary>How the autopilot sails: along a way over the chart, straight where the wind lets her, there and back across it where it doesn't, never at the land; through the wind
    /// with way on her and round before it without; and her sails off in good time at the end. (Only numbers and the chart in here: Art/ships/sailtry, run.sh pilot, sends it over the
    /// real sea hundreds of times.)</summary>
    public sealed class PilotModel
    {
        // what it is told
        public float length = 50, need = 6, now; public Vector3 at, wind; public float yaw, vF, vL, rate;
        /// <summary>A heading only (else: a way).</summary>
        public bool hold; public float heading; public Vector3 line; public List<Vector3> way; public List<bool> tows;
        // what it says
        public float steer, turn, sails; public bool towed, wearing, arriving, done, lost, shy; public int leg = 1, side, fear; public string told;
        float _sideAt, _lookAt, _lostAt, _tackAt; bool _tacking;

        /// <summary>As near the wind as she is sailed (degrees off it).</summary>
        public const float Close = 51f, Track = 58f, Towed = 2.8f;
        static readonly float[] Paces = { 5.6f, 7.0f, 7.8f, 8.4f, 9.1f, 8.8f, 8.4f, 7.6f, 6.8f, 6.0f, 5.3f, 4.9f, 4.6f, 4.5f };      // (from 50 degrees off the wind, every ten, in a fresh breeze: run.sh polar)
        /// <summary>How fast she gets on in a direction so many degrees off the wind.</summary>
        public static float Pace(float off) { off = Mathf.Max(50, Mathf.Abs(off)); float k = (off - 50) / 10; int i = Mathf.Min(12, (int)k); return Mathf.Lerp(Paces[i], Paces[i + 1], k - i); }

        public void Begin() { leg = 1; side = 0; _shyTill = 0; wearing = arriving = done = lost = _tacking = false; sails = 1; line = at; _lookAt = 0; _lostAt = 0; told = null; }

        static Vector3 To(float h) { float r = h * Mathf.Deg2Rad; return new Vector3(Mathf.Sin(r), 0, Mathf.Cos(r)); }
        static float Bearing(Vector3 d) => Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        static float Flat(Vector3 a, Vector3 b) { float x = a.x - b.x, z = a.z - b.z; return Mathf.Sqrt(x * x + z * z); }
        public float Rest => way == null || way.Count == 0 ? 0 : Flat(way[way.Count - 1], at);

        // along the way: towards a spot of the leg some way ahead of her, so that she keeps to the line it was found on
        float Legs(float from)
        {
            int n = way.Count; leg = Mathf.Clamp(leg, Mathf.Min(1, n - 1), n - 1); Vector3 a = way[Mathf.Max(0, leg - 1)], b = way[leg], d = b - a; float l = Mathf.Max(1, d.magnitude), on = Vector3.Dot(at - a, d) / l;
            while (leg < n - 1 && (Flat(b, at) < 30 + vF * 4 || on > l - 5)) { leg++; a = way[leg - 1]; b = way[leg]; d = b - a; l = Mathf.Max(1, d.magnitude); on = Vector3.Dot(at - a, d) / l; }
            var aim = leg == n - 1 && l - on < 200 ? b : a + d * (Mathf.Clamp(on + 100 + vF * 12, 0, l) / l);
            if (now >= _lookAt)
            {
                _lookAt = now + 2; bool bad = false; if (!arriving && !towed) { float aside = (at - a - d * (Mathf.Clamp(on, 0, l) / l)).magnitude; if (Rest > 250) for (int i = leg; i < n && !bad; i++) { var q = way[i] - (i == leg ? at : way[i - 1]); if (q.magnitude > 60 && !tows[i] && Mathf.Abs(Mathf.DeltaAngle(from, Bearing(q))) < Close - 1) bad = true; } if (aside > 140 && leg > 1 || !ShipChart.Clear(at, aim, need) && ShipChart.Open(at.x, at.z, need)) bad = true; }
                if (!bad) _lostAt = 0; else if (_lostAt == 0) _lostAt = now; lost = _lostAt > 0 && now - _lostAt > 5;
            }
            return Bearing(aim - at);
        }

        /// <summary>Some times a second: the heading to steer.</summary>
        public void Look()
        {
            float from = Bearing(-wind), blow = Mathf.Sqrt(wind.x * wind.x + wind.z * wind.z), to, left = 1500; shy = false;
            if (hold)
            {
                if (towed) { steer = _shyTo; shy = true; sails = 0; if (Mathf.Abs(Mathf.DeltaAngle(yaw, steer)) > 15 || now < _save) return; towed = false; side = 0; } sails = 1; to = heading; if (Mathf.Abs(Mathf.DeltaAngle(from, heading)) < Close) { var f = To(heading); to = Bearing(line + f * (Vector3.Dot(at - line, f) + 1200) - at); }
            }
            else { heading = to = Legs(from); left = Flat(way[leg], at); Come(to); if (Tow()) return; }
            float off = Mathf.DeltaAngle(from, to), nowOff = Mathf.DeltaAngle(from, yaw), want = to, lee = vF > 1 ? Mathf.Min(9, Mathf.Atan2(Mathf.Abs(vL), vF) * Mathf.Rad2Deg) : 0; _from = blow > 1 ? from : float.NaN; _here = Mathf.Min(need, ShipChart.Deep(at.x, at.z)); float ahead = 24 + (length * 0.5f + 60) / Mathf.Max(3, vF);
            if (!hold)
            {
                // (every leg can be sailed: only never nearer the wind than she goes, and a little up against the way she slips sideways)
                if (blow > 1 && Mathf.Abs(off) < 150) { int s = off >= 0 ? 1 : -1; side = s; want = from + s * Mathf.Max(Close, Mathf.Abs(off) - lee); } else side = off >= 0 ? 1 : -1;
            }
            else if (blow > 1 && Mathf.Abs(off) < Close + (side != 0 && off * side < 0 ? 7 : 0))
            {
                if (side == 0) { side = nowOff >= 0 ? 1 : -1; _sideAt = now; if (Mathf.Abs(nowOff) > 130 && off * side < 0) side = -side; if (Free(from + side * (Close + 1), ahead) < ahead && Free(from - side * (Close + 1), ahead) >= ahead) side = -side; }
                // the other way across when that way she makes a good deal more towards the place, or when there is land ahead
                float on = Mathf.Cos((Close + 8 - off * side) * Mathf.Deg2Rad), other = Mathf.Cos((Close + 8 + off * side) * Mathf.Deg2Rad), since = now - _sideAt; float free = Free(from + side * (Close + 1), ahead);
                if (left > 500 && other > on * Ratio && since > Board || free < ahead && since > 14 && Free(from - side * (Close + 1), ahead) > free + 6) { side = -side; _sideAt = now; }
                want = from + side * (Close + 1);
            }
            else if (blow > 1 && Mathf.Abs(off) < 150) { int s = off >= 0 ? 1 : -1; if (s != side) { side = s; _sideAt = now; } want = from + s * Mathf.Max(Close, Mathf.Abs(off) - lee); }      // (a little nearer the wind than the place lies: she slips sideways)
            else side = 0;
            if (arriving) want = to;
            else if (!hold)
            {
                // land in the way after all: the boats take her at once, and a new way is looked for from here
                float far = Mathf.Min(13, Mathf.Max(length, left) / Mathf.Max(3, vF)); if (Free(want, far) < far) { towed = true; lost = true; fear++; _save = now + 20; steer = to; sails = 0; wearing = _tacking = false; side = 0; return; }
            }
            else
            {
                float far = length * 0.5f / Mathf.Max(3, vF) + 20, best = Free(want, far), w0 = want;
                if (best < far && now < _shyTill) { float f = Free(_shyTo, far); if (f > best && f > 9) { best = f; want = _shyTo; shy = true; } }
                if (best < far && !shy) { for (int a = 12; a <= 168 && best < far; a += 12) for (int s = 1; s >= -1; s -= 2) { float h = w0 + a * s; if (blow > 1 && Mathf.Abs(Mathf.DeltaAngle(from, h)) < Close - 1) continue; float f = Free(h, far); if (f <= best + 1) continue; best = f; want = h; shy = true; if (f >= far) break; } if (shy) { _shyTo = want; _shyTill = now + 12; } }
                // too near already to turn away under sail: her way is taken off her and she is turned where she lies, to the heading nearest to the wished one that has room before it
                if (best < 13) { float most = -1; for (int i = 0; i < 24; i++) { float h = heading + (i % 2 == 0 ? 1 : -1) * ((i + 1) / 2) * 15; if (blow > 1 && Mathf.Abs(Mathf.DeltaAngle(from, h)) < Close + 2) continue; float f = Straight(h, 900); if (f <= most + 60) continue; most = f; _shyTo = h; } towed = shy = true; _save = now + 6; _shyTill = now + 75; steer = _shyTo; sails = 0; wearing = _tacking = false; return; }
            }
            steer = want;
            // round to it the short way; but where that is through the wind, only with way enough on her, else the other way about
            float h2 = Mathf.DeltaAngle(from, steer); bool across = blow > 1 && nowOff * h2 < 0 && Mathf.Abs(nowOff) + Mathf.Abs(h2) < 180;
            if (!across) { if (wearing && nowOff * h2 > 0 || !wearing) { wearing = false; _tacking = false; } }
            else if (!wearing)
            {
                if (!_tacking) { if (Tacks(nowOff, h2)) { _tacking = true; _tackAt = now; } else wearing = true; }
                else if (now - _tackAt > 45 && vF < 1) { _tacking = false; wearing = true; }
            }
            turn = h2 >= 0 ? -1 : 1;
        }

        bool Tacks(float nowOff, float then) => vF > 2.6f && Mathf.Abs(nowOff) + Mathf.Abs(then) < 150;
        public static float Ratio = 3f, Board = 70f; float _from, _here, _shyTo, _shyTill;
        /// <summary>For how many seconds she runs free of the land if she is brought round to this heading now, the way she would turn to it, and sailed on (at the most so many).</summary>
        float Free(float to, float most)
        {
            float y = yaw, v = Mathf.Max(0.6f, vF), left = Mathf.DeltaAngle(y, to), quick = length > 40 ? 8f : 10f, w = rate, bow = length * 0.45f; if (!float.IsNaN(_from)) { float a = Mathf.DeltaAngle(_from, y), b = Mathf.DeltaAngle(_from, to); if (a * b < 0 && Mathf.Abs(a) + Mathf.Abs(b) < 180 && (wearing || !_tacking && !Tacks(a, b))) left = left > 0 ? left - 360 : left + 360; }
            var p = at; const float Step = 3; for (float t = 0; t < most; t += Step) { float can = quick * v / (v + 2.2f) + 1; w += (Mathf.Clamp(left / 6, -can, can) - w) * 0.6f; float by = w * Step; y += by; left -= by; v += (6.5f - v) * 0.2f; var f = To(y); p += f * (v * Step); var q = p + f * bow; if (!Wet(q.x, q.z) || !Wet(p.x, p.z)) return t; } return most;
        }
        // how far it is free that way, in a line
        float Straight(float h, float most) { var f = To(h); for (float d = length * 0.5f; d < most; d += 15) { var q = at + f * d; if (!Wet(q.x, q.z)) return d; } return most; }
        // (from a place shallower than she likes any deeper one will do, if there is water there for her)
        bool Wet(float x, float z) { float d = ShipChart.Deep(x, z); return d > need || _here < need && d >= _here && ShipChart.Depth(x, z) > need - 1; }

        // behind her boats: through places too narrow to sail, and out of trouble. True: so it is now, and she steers for the next corner; under sail again only once she lies the way she is to go
        bool Tow()
        {
            if (arriving && !tows[leg]) { towed = false; return false; } if (tows[leg]) towed = true; else if (towed) { float to = heading; if (Mathf.Abs(Mathf.DeltaAngle(yaw, to)) < 20 && now > _save) { if (Mathf.Abs(Mathf.DeltaAngle(Bearing(-wind), to)) < Close - 1) { tows[leg] = true; if (Flat(way[leg], at) > 350) lost = true; } else towed = false; } } if (!towed) return false; steer = heading; sails = 0; wearing = _tacking = shy = false; side = 0; return true;
        }
        float _save;
        /// <summary>One step in tow: her way ahead and how she turns (she goes where her bow points; turned on the spot first if that is far from where she is to go).</summary>
        public void Haul(float dt, ref float ahead, ref float aside, ref float turns)
        {
            float off = Mathf.DeltaAngle(yaw, steer), to = 0; if (tows != null && leg < tows.Count && tows[leg] && !lost && Mathf.Abs(off) < 25) to = Mathf.Min(Towed, 0.6f + Flat(way[leg], at) * 0.05f);
            float by = (ahead > to ? Mathf.Max(0.6f, ahead * 0.16f) : 0.35f) * dt; ahead = ahead > to ? Mathf.Max(to, ahead - by) : Mathf.Min(to, ahead + by); aside -= aside * Mathf.Min(1, dt); float turn = Mathf.Clamp(off * 0.25f, -4.5f, 4.5f); turns += (turn - turns) * Mathf.Min(1, 1.2f * dt);
        }
        /// <summary>A new place to go to: nothing of the last one counts.</summary>
        public void Fresh() { towed = false; fear = 0; way = null; tows = null; Begin(); }

        // coming in: sail off in good time, and the last of the way on her own momentum
        void Come(float to)
        {
            float rest = Rest; bool last = leg == way.Count - 1; if (last && rest < 40 + vF * 24 && (rest < 90 || Mathf.Abs(Mathf.DeltaAngle(yaw, to)) < 40)) arriving = true; if (arriving && (rest > 130 && vF < 2 || rest > 400)) arriving = false; sails = arriving ? 0 : 1; done = last && rest < 70 && vF < 3.4f; if (last && !done && !towed && rest < 150 && vF < 1.6f && tows != null) { tows[leg] = towed = true; arriving = false; }      // (she has lost her way a little too soon: towed the last of it)
        }

        /// <summary>One line for the log whenever she goes on another board or another leg (else null).</summary>
        public string Tells()
        {
            string s = way == null ? "" : $"leg {leg}/{way.Count - 1}, "; float from = Bearing(-wind), off = Mathf.DeltaAngle(from, steer); s += arriving ? "coming in" : (Mathf.Abs(off) < Close + 3 ? "close to the wind" : Mathf.Abs(off) > 140 ? "before the wind" : "straight for it") + (side == 0 ? "" : side > 0 ? ", port tack" : ", starboard tack") + (towed ? ", in tow" : "") + (wearing ? ", round before the wind" : _tacking ? ", going about" : "") + (shy ? ", clear of land" : ""); if (s == told) return null; told = s;
            return s + $": steering {Mathf.Repeat(steer, 360):000}, heading {Mathf.Repeat(yaw, 360):000}, {vF:0.0} m/s, wind {Mathf.Repeat(from, 360):000} {Mathf.Sqrt(wind.x * wind.x + wind.z * wind.z):0.0}" + (way == null ? "" : $", {Flat(way[leg], at):0} m to the corner, {Rest:0} m left");
        }
    }
}
