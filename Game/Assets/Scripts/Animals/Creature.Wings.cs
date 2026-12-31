using UnityEngine;

namespace Together.Animals
{
    /// <summary>
    /// A bird's wings in the air. Each wing has a shoulder, an elbow, a wrist and its long feathers (Limb), and beats the
    /// way the wings people wear do (Fly/Wings.cs, where this was worked out with the game's owner): one beat is a push
    /// down from the top with the wing wide open, a little over half the time, and a way back up drawn in at elbow and
    /// wrist so it meets little air, the hand opening last at the top; the far parts trail what the shoulder does.
    /// How hard it works follows how it is flying: hard when slow, climbing or just off the ground (its body then stands
    /// up in the air and the wings sweep from up behind to down in front), easy when fast and level, not at all coming
    /// down. Big-winged birds glide between runs of beats; small ones shut their wings between bursts and bound along.
    /// </summary>
    public partial class Creature
    {
        readonly Limb[] _wing = new Limb[2];
        float _wingPhase, _effort, _slow = 1f, _vy, _bout, _tuck, _lift, _raise, _stand;
        /// <summary>How far its legs are let down to land on (0: folded away in flight).</summary>
        float _reach = 1f;
        struct Stroke { public float back0, raise0, twist0, back1, raise1, back2, raise2, twist2, back3, raise3; }
        Stroke _stroke;
        /// <summary>How hard its wings are working (0 gliding, about 1 climbing or hovering), for tests.</summary>
        public float Effort => _effort;
        /// <summary>How far its wings are shut in the air (a small bird between bursts), for tests.</summary>
        public float Tucked => _tuck;
        public bool JointedWings => _wing[0] != null && _wing[1] != null;
        /// <summary>For checking: which of its parts have joints.</summary>
        public string JointsSaid() => (JointedWings ? "wings " : "") + GaitSaid();

        // One beat, p from 0 to 1 (the same shape as the wings people wear)
        const float Push = 0.56f;
        static float Height(float p) => p < Push ? Mathf.Cos(Mathf.PI * p / Push) : -Mathf.Cos(Mathf.PI * (p - Push) / (1 - Push));      // 1 top, -1 bottom
        static float Rising(float p) => p < Push ? -Mathf.Sin(Mathf.PI * p / Push) : Mathf.Sin(Mathf.PI * (p - Push) / (1 - Push));       // -1 pushing down, 1 coming up
        static float Drawn(float p)
        {
            p = Mathf.Repeat(p, 1f); const float from = Push * 0.82f, most = Push + (1 - Push) * 0.45f;
            return p < from ? 0 : p < most ? Mathf.SmoothStep(0, 1, (p - from) / (most - from)) : Mathf.SmoothStep(1, 0, (p - most) / (1 - most));
        }

        /// <summary>How a wing is held at one point of a beat (p from 0 to 1), working this hard, standing up in the air this much.</summary>
        static Stroke Beat(float p, float effort, float hover, float stir, bool small)
        {
            float e = Mathf.Clamp01(effort), s = Height(p), v = Rising(p), up = Mathf.Max(0, v), down = Mathf.Max(0, -v);
            var k = new Stroke();
            if (small)
            {
                // little wings whirr: stiff, a wide stroke, only their tips trailing
                float amp = 52f * Mathf.Clamp01(effort * 1.4f);
                k.raise0 = 8f + s * amp; k.back0 = 4f + s * (6f + 16f * hover); k.twist0 = (up * 12f - down * 6f) * e;
                k.raise2 = -v * 8f * e; k.raise3 = -v * 14f * e; k.back3 = v * 5f * e;
            }
            else
            {
                float amp = Mathf.Min(56f, 26f + 28f * effort) * Mathf.Clamp01(effort * 3f), fold = Mathf.Clamp01(e * 1.6f) * Mathf.Lerp(0.8f, 1f, hover);
                float drawn = fold * Drawn(p), hand = fold * Drawn(p - 0.045f), glide = 1f - Mathf.Clamp01(effort * 3f);
                // the shoulder: up and down; standing up in the air the stroke tilts, from up behind to down in front
                k.raise0 = Mathf.Lerp(9f, 7f + stir * 2f, glide) + s * amp;
                k.back0 = 5f + s * (5f + 24f * hover) * Mathf.Clamp01(effort * 2f) + up * e * 5f + drawn * 14f + glide * 3f;
                k.twist0 = (up * (12f + 24f * hover) - down * 7f) * e - 6f * hover * e;
                // elbow and wrist: drawn in on the way up; the far parts hang behind what the shoulder does, and bend up under the push
                k.back1 = -30f * drawn; k.raise1 = -v * 7f * e - 9f * drawn;
                k.back2 = 56f * hand + glide * 6f; k.raise2 = -v * 13f * e - 20f * hand + glide * 3f; k.twist2 = up * 10f * e;
                k.back3 = v * 7f * e + 8f * hand; k.raise3 = -v * 19f * e + glide * (6f + stir * 2f);
            }
            return k;
        }

        /// <summary>For the flocks' fixed shapes: its wings laid at this point of a beat (below 0: gliding). Says how far up the
        /// shoulder has them (degrees), or NaN if its wings have no joints.</summary>
        float BakePose(float beat)
        {
            if (_wing[0] == null && _wing[1] == null) MakeWings();
            if (!JointedWings) return float.NaN;
            _air = 1f; _tuck = 0; _bank = 0; _stand = 0; _reach = 0;
            _stroke = Beat(Mathf.Max(0, beat), beat < 0 ? 0f : 0.8f, 0f, 0f, species.flap >= 8f);
            int k = 0;
            foreach (string w in new[] { "wing_l", "wing_r" }) { if (!_p.TryGetValue(w, out var wing)) continue; WingPose(k, wing, w); k++; }
            return _stroke.raise0;
        }

        void MakeWings()
        {
            int k = 0;
            foreach (string w in new[] { "wing_l", "wing_r" })
            {
                if (!_p.TryGetValue(w, out var wing)) continue;
                Vector3 root = wing.pos, tip = _m.TryGetValue("wingtip" + w.Substring(4), out var tp) ? tp : root + Vector3.right * (0.2f * _wingSide[k]);
                var d = tip - root; float span = d.magnitude;
                if (span > 0.02f)
                    _wing[k] = Limb.Make(_rig, wing.t, new[] { root, root + d * 0.24f, root + d * 0.5f, root + d * 0.76f }, tip, new[] { 0f, span * 0.07f, span * 0.07f, span * 0.09f });
                k++;
            }
        }

        /// <summary>What its wings are doing this frame (before its body is placed: the body rides the beat).</summary>
        void Flight(float dt, bool flying)
        {
            bool small = species.flap >= 8f; float glides = species.Glides;
            float cruise = Mathf.Max(1f, species.fly * 0.45f);
            _slow = Ease(_slow, flying ? 1f - Mathf.Clamp01(_speed / cruise) : 1f, 4f, dt);
            // fast and level it does not beat all the time
            bool level = flying && _slow < 0.5f && Mathf.Abs(_vy) < 1.3f;
            _bout = level ? _bout + dt : 0f;
            float load = 1f / Mathf.Max(0.6f, Mathf.Cos(_bank * Mathf.Deg2Rad)) - 1f, want = 0.42f + 0.6f * _slow + Mathf.Clamp(_vy * 0.24f, -0.5f, 0.5f) + load * 0.9f, tuck = 0f;      // (banked round, it carries more than itself)
            if (flying && _vy < -1f && _slow < 0.6f) want = small ? want : 0f;                       // (coming down on spread wings)
            if (small) { if (_bout > 0.25f && Mathf.Repeat(_bout + (seed & 7) * 0.09f, 0.62f) > 0.38f) { want = 0f; tuck = 1f; } }
            else if (glides > 0f && _bout > 0.6f)
            {
                float period = 3.4f + (seed & 3) * 0.5f;
                if (Mathf.Repeat(_bout + (seed & 15) * 0.3f, period) > period * (1f - glides)) want = 0f;
            }
            if (!flying) want = 0f;
            _effort = Ease(_effort, Mathf.Clamp(want, 0f, 1.3f), small ? 22f : 5f, dt);
            _tuck = Mathf.MoveTowards(_tuck, flying ? tuck : 0f, dt * (tuck > _tuck ? 12f : 16f));
            float e = Mathf.Clamp01(_effort), hover = Mathf.SmoothStep(0, 1, _slow);
            _stand = Ease(_stand, flying ? hover : 0f, 5f, dt);
            // (legs down only when it is slow AND coming down: about to land. Off the ground they are down, and fold as it climbs away.)
            _reach = Ease(_reach, flying ? hover * Mathf.Clamp01(-_vy / 0.6f - 0.2f) : 1f, flying ? 6f : 12f, dt);
            float rate = species.flap * Mathf.Lerp(0.82f, 1.28f, e) * Mathf.Clamp01(_effort * 5f);
            _wingPhase = Mathf.Repeat(_wingPhase + rate * dt, 1f);
            float p = _wingPhase, s = Height(p), v = Rising(p), up = Mathf.Max(0, v), down = Mathf.Max(0, -v);
            float stir = Mathf.PerlinNoise(Time.time * 1.3f, (seed & 63) * 0.7f) * 2f - 1f;
            var k = Beat(p, _effort, hover, stir, small);
            float bend = load * 22f * _air * (1f - _stand); k.raise1 += bend * 0.3f; k.raise2 += bend * 0.6f; k.raise3 += bend;      // (and the far parts of its wings bend up under it)
            _stroke = k; _raise = k.raise0;
            // the body rides the beat: lowest in the middle of the push, highest in the middle of the way back
            _lift = v * e * Mathf.Min(0.03f, species.body * (small ? 0.035f : 0.06f));
        }

        /// <summary>One wing laid as the beat says, and shut by this much (1: folded up along its body).</summary>
        void WingPose(int k, Piece wing, string name)
        {
            var limb = _wing[k]; float side = _wingSide[k];
            float open = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.1f, 0.85f, _air)), shut = Mathf.Max(1f - open, 0.88f * Smooth(_tuck));
            // folded on the ground it is the folded wing the model has of its own; in the air this one
            bool spread = _air > 0.1f || !_p.ContainsKey("wingfold" + name.Substring(4));
            if (_p.TryGetValue("wingfold" + name.Substring(4), out var fold))
            {
                if (fold.t.gameObject.activeSelf == spread) fold.t.gameObject.SetActive(!spread);
                fold.t.localScale = fold.scale;
            }
            if (wing.t.gameObject.activeSelf != spread) wing.t.gameObject.SetActive(spread);
            wing.t.rotation = _rig.rotation * wing.rest; wing.t.localScale = wing.scale;
            if (!spread) return;
            limb.Show(true);
            var s = _stroke;
            // (the wing on the inside of a turn dips)
            float lean = Mathf.Clamp(_bank * 0.25f, -9f, 9f) * side * (1f - _stand);
            // shut: the upper arm lies back along the body, the forearm comes forward again, the hand and its feathers lie back over the tail
            float b0 = Mathf.Lerp(s.back0, 78f, shut), r0 = Mathf.Lerp(s.raise0 - lean, -10f, shut), t0 = Mathf.Lerp(s.twist0, 0f, shut);
            float b1 = Mathf.Lerp(s.back1, -158f, shut), r1 = Mathf.Lerp(s.raise1, 0f, shut);
            float b2 = Mathf.Lerp(s.back2, 166f, shut), r2 = Mathf.Lerp(s.raise2, -3f, shut), t2 = Mathf.Lerp(s.twist2, 0f, shut);
            float b3 = Mathf.Lerp(s.back3, 4f, shut), r3 = Mathf.Lerp(s.raise3, 0f, shut);
            Quaternion Q(float back, float raise, float twist) => Quaternion.AngleAxis(side * back, Vector3.up) * Quaternion.AngleAxis(side * raise, Vector3.forward) * Quaternion.AngleAxis(twist, Vector3.right);
            var q = Q(b0, r0, t0); limb.Turn(0, q);
            q *= Q(b1, r1, 0); limb.Turn(1, q);
            q *= Q(b2, r2, t2); limb.Turn(2, q);
            q *= Q(b3, r3, 0); limb.Turn(3, q);
        }
    }
}
