using UnityEngine;

namespace Together.Avatars
{
    /// <summary>What is done aboard: hand over hand at a rope, both hands on the wheel, leaning on a bar of the winch, serving a gun, working the pump, a hammer, a mop, a look out
    /// over the sea. The same for whoever does it: me, a friend, a companion, one of the crew.</summary>
    public partial class AvatarBody
    {
        const int BHaul = 1, BLoad = 2, BHammer = 3, BSwab = 4, BRest = 5, BDig = 6;

        /// <summary>At a rope that hangs or runs there: at the height of the chest it goes through this point, and it comes from up there or out there (come: a direction).
        /// Hand over hand, the back and the legs in every pull. idle: nothing to pull just now, the hands rest on it.</summary>
        public void Haul(Vector3 rope, Vector3 come, bool idle = false)
        {
            if (!CanWork) return; float size = Size, u = Beat(BHaul, 1.55f, 7, 1.7f, out float rest, idle), tall = Mathf.Max(0f, come.y); var side = Stands * Vector3.right; var st = new Stance();
            float near = Mathf.Lerp(-0.12f, -0.3f, tall), far = Mathf.Lerp(0.34f, 0.44f, tall);
            for (int i = 0; i < 2; i++)
            {
                // each hand: a pull for most of its round, slow to begin with, and quickly back up the rope with the fingers open
                float q = Mathf.Repeat(u + i * 0.5f, 1f), pull = Ramp(q, 0f, 0.6f), back = Ramp(q, 0.62f, 0.98f), d = Mathf.Lerp(far, near, pull * (1f - back)), off = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(0.62f, 0.98f, q));
                float hold = i == 1 ? 0.1f : -0.06f; d = Mathf.Lerp(d, hold, rest); off *= 1f - rest;
                Send(i == 1, rope + come * (d * size) + side * ((i == 1 ? 1f : -1f) * (0.012f + 0.05f * off) * size), Mathf.Lerp(0.95f, 0.35f, off), along: come, bend: false);
                float work = Mathf.Sin(Mathf.PI * Mathf.Clamp01(q / 0.62f)) * (1f - rest), sg = i == 1 ? 1f : -1f;
                st.side += sg * 0.035f * work; st.yaw += sg * 9f * work; st.roll += sg * 3f * work; st.low += 0.055f * work * tall + 0.02f * work; st.bend += (tall > 0.5f ? 9f : -7f) * work; st.fore -= (tall > 0.5f ? 0.02f : 0.07f) * work;
            }
            st.wide = 0.14f; st.ahead = (tall > 0.5f ? 0.16f : 0.3f) * (BeatCount % 5 < 3 ? 1f : 0.7f); st.fore -= tall > 0.5f ? 0f : 0.03f; st.bend += Breath(rest) * (0.4f + rest); st.low += 0.02f; Stand(st);
        }

        /// <summary>At a wheel: its middle, the line it turns about (towards whoever steers), how big it is to its handles, and how far it is turned (degrees, + clockwise as they see it).
        /// Each hand goes round with its handle, and takes the next one when that has gone too far.</summary>
        public void Steer(Vector3 middle, Vector3 toMe, float round, float turned)
        {
            if (!CanWork) return; float size = Size, d = turned - _steerWas; if (Mathf.Abs(d) > 90f) d = 0; _steerWas = turned; _steerRate = Mathf.Lerp(_steerRate, d / Mathf.Max(1e-3f, Time.deltaTime), 1f - Mathf.Exp(-6f * Time.deltaTime));
            var up = Vector3.ProjectOnPlane(Vector3.up, toMe).normalized; var right = Vector3.Cross(toMe, up); if (Vector3.Dot(right, Stands * Vector3.right) < 0) right = -right; float lift = 0, high = Mathf.Clamp((EyesWorld.y - 0.28f * size - middle.y) / Mathf.Max(0.1f, round), -0.5f, 0.9f);
            for (int i = 0; i < 2; i++)
            {
                const float W = 33f; float sg = i == 1 ? 1f : -1f, at = Mathf.Repeat(turned + W + (i == 1 ? 0 : W), 2f * W) - W, a = (sg * (78f - 14f * high) + at) * Mathf.Deg2Rad; lift += at * sg;
                var way = up * Mathf.Cos(a) + right * Mathf.Sin(a); Send(i == 1, middle + way * round + toMe * (0.012f * size), 0.92f, along: Vector3.Cross(toMe, way) * -sg, bend: false);
            }
            float push = Mathf.Clamp(_steerRate / 90f, -1f, 1f), shift = Drift(0.13f, 0);
            Stand(new Stance { side = push * 0.045f + shift * 0.022f, roll = push * 4f, yaw = push * 5f, fore = 0.015f + 0.03f * Mathf.Abs(push), low = 0.015f + 0.03f * Mathf.Abs(push), bend = 3f + 5f * Mathf.Abs(push) + Breath(0) * 0.4f, wide = 0.17f, ahead = 0.06f * Mathf.Sign(shift + 0.2f) });
        }
        float _steerWas, _steerRate;

        /// <summary>Leaning into a bar and walking it round (or holding on to it, when it stands still).</summary>
        public void Bar(Vector3 left, Vector3 right)
        {
            if (!CanWork) return; float go = Mathf.Clamp01(speed / 0.9f), step = Mathf.Sin(Time.time * 5.1f * (0.94f + 0.1f * Drift(0.05f, 3))) * go; Send(true, right, 0.9f, along: (left - right).normalized, bend: false); Send(false, left, 0.9f, along: (right - left).normalized, bend: false);
            Stand(new Stance { fore = -0.07f * go, low = 0.05f + 0.05f * go, bend = 8f + 20f * go, side = step * 0.015f, yaw = step * 4f, nod = -8f * go, wide = 0.12f, ahead = 0.18f });
        }

        /// <summary>Serving a gun. stage 0: a bag of powder from beside it into her mouth; 1: a ball up from the deck; 2: rammed home. mouth: her mouth; out: the way she looks; from: the
        /// deck beside whoever serves her.</summary>
        public void Serve(int stage, Vector3 mouth, Vector3 back, Vector3 from, float seconds)
        {
            if (!CanWork) return; float size = Size, u = Beat(BLoad + 10 * (stage + 1), stage == 2 ? 1.15f : seconds, stage == 2 ? 3 : 1, stage == 2 ? 0.8f : 0.5f, out float rest); var side = Stands * Vector3.right * (size * 0.085f); var st = new Stance { wide = 0.2f, ahead = 0.2f };
            if (stage < 2)
            {
                // down to it, a moment to get hold, up with the legs, and in at the mouth
                float down = Ramp(u, 0f, 0.24f) * (1f - Ramp(u, 0.36f, 0.66f)), into = Ramp(u, 0.6f, 0.8f) * (1f - Ramp(u, 0.9f, 1f)); float deep = stage == 1 ? 1f : 0.65f; var low = from + Vector3.up * ((stage == 1 ? 0.22f : 0.42f) * size); var chest = transform.position + Stands * new Vector3(0.02f, 1.02f, 0.34f) * size;
                var at = Vector3.Lerp(Vector3.Lerp(chest, low, down), mouth + back * (0.05f * size), into); Send(true, at + side, 0.5f, face: -side.normalized, bend: false); Send(false, at - side, 0.5f, face: side.normalized, bend: false);
                st.low = 0.3f * down * deep; st.bend = 38f * down * deep + 14f * into; st.fore = -0.06f * down + 0.07f * into; st.yaw = 16f * down; st.nod = 10f * down; Stand(st); return;
            }
            // the long push home, and a shorter one after; the weight goes from the hind foot to the one in front
            float push = Ramp(u, 0.12f, 0.45f) * (1f - Ramp(u, 0.58f, 0.95f)) * (1f - rest), z = Mathf.Lerp(0.46f, 0.08f, push) * size; Send(true, mouth + back * (z + 0.26f * size), 0.95f, along: -back, bend: false); Send(false, mouth + back * z, 0.95f, along: -back, bend: false);
            st.fore = Mathf.Lerp(-0.07f, 0.12f, push); st.low = 0.05f + 0.05f * push; st.bend = Mathf.Lerp(2f, 19f, push) + Breath(rest) * rest; st.yaw = Mathf.Lerp(14f, -8f, push); st.ahead = 0.34f; Stand(st);
        }
        /// <summary>By a gun that is loaded: one hand on her, looking along her.</summary>
        public void Tend(Vector3 breech, Vector3 back)
        {
            if (!CanWork) return; var side = Vector3.Cross(Vector3.up, back); Send(true, breech + back * 0.02f - side * 0.09f, 0.4f, face: Vector3.down, bend: false); Send(false, breech + back * 0.02f + side * 0.09f, 0.4f, face: Vector3.down, bend: false);
            Stand(new Stance { low = 0.05f, bend = 13f + Breath(0) * 0.5f, side = 0.02f * Drift(0.15f, 1), wide = 0.16f, ahead = 0.2f, nod = -4f });
        }

        /// <summary>At the pump: the hands are on its handle, wherever that is, and the back and the knees go down and up with it.</summary>
        public void Pump(Vector3 left, Vector3 right)
        {
            if (!CanWork) return; float size = Size, y = ((left.y + right.y) * 0.5f - transform.position.y) / size, v = (y - _pumpWas) / Mathf.Max(1e-3f, Time.deltaTime); _pumpWas = y; if (Mathf.Abs(v) > 6f) v = 0; float down = Mathf.Clamp01((1.12f - y) / 0.4f), hard = Mathf.Clamp01(-v / 0.7f);
            Send(true, right, 0.95f, along: (left - right).normalized, bend: false); Send(false, left, 0.95f, along: (right - left).normalized, bend: false);
            Stand(new Stance { low = 0.02f + 0.13f * down, bend = 6f + 24f * down, fore = -0.05f * down + 0.03f * hard, side = 0.012f * Drift(0.3f, 2), wide = 0.18f, ahead = 0.16f, nod = 4f * down });
        }
        float _pumpWas;

        /// <summary>A plank held to a hole with one hand and hammered home with the other (kneeling, when that is how they do it).</summary>
        public void Hammer(Vector3 nail, Vector3 back, bool kneels)
        {
            if (!CanWork) return; float size = Size, u = Beat(BHammer, 0.62f, 5, 1.2f, out float rest); float up = Ramp(u, 0.1f, 0.62f) * (1f - Ramp(u, 0.64f, 0.8f)); up = Mathf.Lerp(up, 0.35f, rest);      // (drawn back slowly, down fast)
            Send(false, nail + back * (0.03f * size) + Vector3.up * (0.13f * size) - Stands * Vector3.right * (0.09f * size), 0.25f, face: -back, bend: false); Send(true, nail + back * ((0.07f + 0.2f * up) * size) + Vector3.up * (0.17f * up * size), 0.95f, along: (Vector3.up + back * (0.9f * up)).normalized, bend: false);
            float deep = kneels ? 0f : Mathf.Clamp01((1f - (nail.y - transform.position.y) / size) / 0.55f);
            Stand(new Stance { yaw = 13f * up, bend = 7f - 6f * up + 24f * deep + Breath(rest) * rest, low = 0.3f * deep, roll = 3f * up, nod = 6f, wide = kneels ? 0f : 0.14f, ahead = kneels ? 0f : 0.24f });
        }

        /// <summary>A mop over the deck, from the one side to the other: both hands on its shaft. Says where the shaft is (its top, and its foot on the deck).</summary>
        public void Swab(out Vector3 top, out Vector3 foot)
        {
            float size = Size, u = Beat(BSwab, 2.1f, 6, 2.6f, out float rest), a = Mathf.Cos(u * 2f * Mathf.PI), wipe = Mathf.Sin(u * 2f * Mathf.PI); var q = Stands; Vector3 o = transform.position;
            foot = o + q * new Vector3(Mathf.Lerp(0.42f * a, 0.16f, rest), 0.02f, Mathf.Lerp(0.78f - 0.1f * a * a, 0.42f, rest)) * size; var grip = o + q * new Vector3(Mathf.Lerp(-0.1f * a, 0.12f, rest), Mathf.Lerp(1.1f, 1.18f, rest), Mathf.Lerp(0.26f, 0.3f, rest)) * size; var way = (grip - foot).normalized; top = foot + way * (1.42f * size); if (!CanWork) return;
            Send(true, foot + way * (1.24f * size), 0.95f, along: way, bend: false); Send(false, foot + way * (Mathf.Lerp(0.86f, 1.05f, rest) * size), 0.95f, along: way, bend: false);
            Stand(new Stance { side = 0.055f * a * (1f - rest) + 0.03f * rest, yaw = 13f * a * (1f - rest), roll = 3f * a * (1f - rest), low = 0.05f * (1f - rest), bend = Mathf.Lerp(17f + 3f * Mathf.Abs(wipe), 4f, rest) + Breath(rest) * rest, wide = 0.24f, ahead = BeatCount % 4 < 2 ? 0.14f : -0.1f, nod = 14f * (1f - rest) });
        }

        /// <summary>Looking out: a hand over the eyes, the face going slowly along the edge of the sea, the other hand on the rail (null: there is none).</summary>
        public void LookOut(Vector3? rail)
        {
            if (!CanWork) return; float size = Size, turn = Drift(0.07f, 4) * 46f, u = Mathf.Repeat(Time.time * 0.045f + _beatSeed0 * 0.13f, 1f); headYaw = Mathf.MoveTowards(headYaw, turn, 50f * Time.deltaTime); var face = Quaternion.AngleAxis(turn, Vector3.up) * Stands;      // (the hand comes down again, by and by)
            if (u < 0.62f) Send(true, EyesWorld + face * new Vector3(0.035f, 0.05f, 0.105f) * size, 0.05f, face: Vector3.down, bend: false); if (rail.HasValue) Send(false, rail.Value, 0.55f, face: Vector3.down, bend: false);
            Stand(new Stance { side = -0.035f + 0.02f * Drift(0.11f, 5), fore = 0.03f, bend = 5f + Breath(0) * 0.4f, yaw = turn * 0.2f, wide = 0.1f, ahead = 0.12f });
        }

        /// <summary>Leaning on a rail with both hands, the weight on one leg and by and by on the other.</summary>
        public void LeanOn(Vector3 left, Vector3 right)
        {
            if (!CanWork) return; float a = Drift(0.09f, 6); Send(true, right, 0.55f, face: Vector3.down, bend: false); Send(false, left, 0.55f, face: Vector3.down, bend: false);
            Stand(new Stance { side = 0.05f * a, roll = -3f * a, fore = 0.05f, low = 0.02f, bend = 12f + Breath(0) * 0.5f, wide = 0.06f, ahead = 0.1f * Mathf.Sign(a), nod = -5f });
        }
    }
}
