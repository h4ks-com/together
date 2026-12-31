using UnityEngine;

namespace Together.Animals
{
    /// <summary>
    /// The way of one bird round a sailing ship (Pets.Ship.cs): a ring of its own round the whole of her, in to a place to sit on her rails, yards or mast tops, and out again.
    /// The ring is flown beside her as she goes; in and out is flown in her own space, so that a bird sits still on her however she sails, heels, turns or flies.
    /// (Nothing of the game in here, only its vectors: it can be tried by itself, Art/ships/sailtry/birds.cs.)
    /// </summary>
    public sealed class ShipCourse
    {
        /// <summary>How big she is: her yards' half width, her ends (along her, from her middle), her mastheads' height, how far out the way in begins.</summary>
        public struct Size { public float half, back, front, top, outside; }
        /// <summary>Where she is this frame. sea: the height her rings are measured from (with no swell in it).</summary>
        public struct Frame
        {
            public Vector3 pos; public Quaternion rot; public float yaw, sea;
            public Vector3 Out(Vector3 l) => pos + rot * l; public Vector3 In(Vector3 w) => Quaternion.Inverse(rot) * (w - pos);
            public Vector3 Middle => new Vector3(pos.x, sea, pos.z);
        }
        public const int Leaving = 0, Round = 1, Coming = 2, Sitting = 3;
        public int phase = Round; public Vector3 vel, at; public float over; int _n, _change; float _a, _high, _changeAt, _yaw; readonly Vector3[] _way = new Vector3[2]; int _leg;

        public ShipCourse(int n) { _n = n; }
        static float Part(float x) => x - Mathf.Floor(x);

        // ------------------------------------------------------------------ the ring

        /// <summary>Every other one goes round the other way.</summary>
        public int Way => _n % 2 == 0 ? 1 : -1;
        /// <summary>Some of them go round over her mastheads, the others round the whole ship.</summary>
        public bool Crown => (_n + _change) % 5 == 4;
        /// <summary>A place on this bird's ring, beside her (x across, y over the sea, z along). Each ring has its own width, height and slant, no two alike.</summary>
        public Vector3 Ring(Size s, float a) => Ring(s, a, Crown);
        Vector3 Ring(Size s, float a, bool crown)
        {
            float u = Part(_n * 0.618f + _change * 0.37f + 0.05f), v = Part(_n * 0.414f + _change * 0.23f), w = Part(_n * 0.732f + _change * 0.51f), mid = (s.back + s.front) / 2, x, z, y;
            if (crown) { x = 9f + 7f * v; z = Mathf.Max(x, (s.front - s.back) * (0.2f + 0.1f * w)); y = s.top + 5f + 7f * u; mid *= 0.3f; }
            else { x = s.half + 3.5f + 10f * v; z = (s.front - s.back) / 2 + 3.5f + 9f * v; y = Mathf.Lerp(6f, s.top * 0.88f, Mathf.Pow(u, 1.35f)); }
            float slant = crown ? 1.5f + w : Mathf.Min(2f + 4f * w, y - 3f); return new Vector3(Mathf.Cos(a) * x, y + Mathf.Sin(a + _n * 1.9f) * slant + Mathf.Sin(a * 3f + _n) * 0.6f, mid + Mathf.Sin(a) * z);
        }
        float Nearest(Size s, Vector3 l) { float best = 0, d0 = float.MaxValue; for (int k = 0; k < 48; k++) { float a = k / 48f * Mathf.PI * 2; var r = Ring(s, a) - l; r.y *= 0.2f; float d = r.sqrMagnitude; if (d < d0) { d0 = d; best = a; } } return best; }

        /// <summary>On to the ring from wherever it is. from: beside her, in the world's own directions.</summary>
        public void ToRing(Frame f, Size s, Vector3 world, float now) { var l = Quaternion.Euler(0, -f.yaw, 0) * (world - f.Middle); _a = Nearest(s, l) + Way * 0.15f; _high = l.y; _yaw = f.yaw; phase = Round; if (_changeAt <= 0) _changeAt = now + 20f + 7f * (_n % 6); }
        /// <summary>Put straight on to its ring (nobody sees it come: it was far off, or below).</summary>
        public Vector3 Put(Frame f, Size s, float now) { _a = _n * 2.4f; var l = Ring(s, _a); _high = l.y; _yaw = f.yaw; var on = Ring(s, _a + Way * 0.05f) - l; var turn = Quaternion.Euler(0, f.yaw, 0); vel = turn * on.normalized * 7f; phase = Round; _changeAt = now + 20f + 7f * (_n % 6); return f.Middle + turn * l; }

        /// <summary>One step round her: gives back where it is now in the world. fast: m/s. was: where she was a frame ago (what goes round her goes with her).</summary>
        public Vector3 Fly(Frame f, Vector3 was, Size s, Vector3 world, float fast, float now, float dt)
        {
            var turn = Quaternion.Euler(0, f.yaw, 0); var rel = world - was;
            // (she turns: it is taken round with her a good part of the way, or her bow would sweep through them)
            rel = Quaternion.Euler(0, Mathf.DeltaAngle(_yaw, f.yaw) * 0.7f, 0) * rel; _yaw = f.yaw; var l = Quaternion.Inverse(turn) * rel;
            // (up to her mastheads and down from them it goes outside of her sails, never through them)
            bool up_ = Crown && l.y < s.top + 1f, down = !Crown && l.y > s.top - 4f && Mathf.Abs(l.x) < s.half + 1f && l.z > s.back - 1f && l.z < s.front + 1f;
            if (now > _changeAt) { _change++; _changeAt = now + 30f + 11f * (_n % 5); _a = Nearest(s, l) + Way * 0.15f; }
            Vector3 aim = default; for (int k = 0; k < 12; k++) { var r = Ring(s, _a, Crown && !up_); if (up_) r.y = s.top + 4f; if (down) r.y = Mathf.Max(r.y, s.top + 2f); aim = turn * r; var d = aim - rel; d.y = 0; if (d.sqrMagnitude > 6f * 6f && Vector3.Dot(d, vel) > -1f) break; _a += Way * 0.05f; }
            _high = Mathf.MoveTowards(_high, Mathf.Max(aim.y, over), 5f * dt); var to = aim - rel; float up = _high - rel.y; to.y = 0; var want = to.normalized * fast; want.y = Mathf.Clamp(up * 1.2f, -5f, 5f);
            vel = Vector3.MoveTowards(vel, want, 9f * dt); return f.Middle + rel + vel * dt;
        }

        // ------------------------------------------------------------------ in and out, in her own space

        /// <summary>Is it a good moment to go in to a place whose way in begins there (outer, in her space)? Only from outside of her yards and beside it: never across her.</summary>
        public static bool Beside(Size s, Vector3 l, Vector3 outer) => Mathf.Abs(l.x) > s.half + 1f && l.x * outer.x > 0 && Mathf.Abs(l.z - outer.z) < 16f;
        public void Come(Frame f, Vector3 world) { at = f.In(world); vel = Quaternion.Inverse(f.rot) * vel; phase = Coming; _leg = 0; }
        public void Sit(Vector3 perch) { at = perch; vel = Vector3.zero; phase = Sitting; }
        /// <summary>Off, by these two places, and then round her.</summary>
        public void Leave(Vector3 first, Vector3 then) { if (phase != Coming) vel = Vector3.up * 1.2f; _way[0] = first; _way[1] = then; _leg = 0; phase = Leaving; }

        /// <summary>A step in (perch, inner and outer as they are this frame) or out. True: it is there: it sits, or it is out and clear of her.</summary>
        public bool Legs(Vector3 perch, Vector3 inner, Vector3 outer, float fast, float dt)
        {
            if (phase == Coming)
            {
                var to = _leg == 0 ? outer : _leg == 1 ? inner : perch; var d = to - at; float far = d.magnitude;
                if (_leg < 2) { float top = _leg == 0 ? fast : Mathf.Min(fast * 0.75f, 2.2f + far * 1.3f); vel = Vector3.MoveTowards(vel, d / Mathf.Max(far, 1e-3f) * top, 22f * dt); at += vel * dt; if (far < (_leg == 0 ? 1.6f : 0.45f)) _leg++; return false; }
                float go = Mathf.Min(vel.magnitude + 6f * dt, 0.35f + far * 2.4f); vel = d / Mathf.Max(far, 1e-3f) * go; if (go * dt >= far || far < 0.02f) { Sit(perch); return true; } at += vel * dt; return false;
            }
            if (phase != Leaving) return true;
            {
                var d = _way[_leg] - at; float far = d.magnitude; vel = Vector3.MoveTowards(vel, d / Mathf.Max(far, 1e-3f) * (_leg == 0 ? Mathf.Min(fast, 2.5f + far * 1.5f) : fast), 16f * dt); at += vel * dt; if (far > (_leg == 0 ? 0.5f : 1.6f)) return false; if (_leg == 0) { _leg = 1; return false; } return true;
            }
        }
        /// <summary>Out of her own space: how fast it goes beside her, in the world's directions.</summary>
        public void Loose(Frame f) => vel = f.rot * vel;
    }
}
