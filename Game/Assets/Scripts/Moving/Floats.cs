using UnityEngine;

namespace Together.Moving
{
    /// <summary>
    /// A boat lying on the water, as it is seen: it rises and tips with the swell under it, leans as it is asked to, dips when
    /// somebody steps in, and comes to rest after each of them. Only looks: where it goes on the map is not touched.
    /// </summary>
    public struct Floats
    {
        public Spring y, pitch, roll; bool _on; int _n; float _ahead, _side;
        /// <summary>Set down there as it is, still.</summary>
        public void Set(float at) { y.Set(at); pitch.Set(0); roll.Set(0); _on = true; }
        public void Forget() { _on = false; }

        /// <param name="p">Where it is; its height is put right here.</param>
        /// <param name="top">The height it should float at.</param>
        /// <param name="half">Bow to middle, and wide: middle to side (m).</param>
        /// <param name="nose">Degrees the bow should be up, and heel: over to the right, besides what the water does.</param>
        /// <param name="hz">How quick it is: 1 a rowing boat, 0.35 a ferry.</param>
        public Quaternion Step(ref Vector3 p, float yaw, float top, float half, float wide, float nose, float heel, float hz, float dt)
        {
            if (!_on || Mathf.Abs(y.x - top) > 3f) Set(top);
            float a = yaw * Mathf.Deg2Rad; var f = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)); var r = new Vector3(f.z, 0, -f.x);
            // (the swell is long, and looks steeper from inside a small boat than it is)
            float calm = World.BigWater.One != null ? World.BigWater.One.Calm(p.x, p.z) : 1f, amp = Town.Town.Swell * calm; float up = 0, over = 0;
            if (amp > 0.002f) { up = (World.Water.Swell(p + f * half, amp) - World.Water.Swell(p - f * half, amp)) / (2 * half); over = (World.Water.Swell(p - r * wide, amp) - World.Water.Swell(p + r * wide, amp)) / (2 * wide); }
            float t = World.Water.Clock + p.x * 0.05f + half * 7f, idle = 0.35f + 0.65f * calm;
            p.y = y.To(top, hz, 0.65f, dt);
            pitch.To(nose + up * Mathf.Rad2Deg * 2f + Mathf.Sin(t * 0.83f) * 0.5f * idle, hz * 0.8f, 0.55f, dt);
            roll.To(heel + over * Mathf.Rad2Deg * 2f + (Mathf.Sin(t * 1.07f) * 0.8f + Mathf.Sin(t * 0.61f + 2f) * 0.4f) * idle, hz * 0.7f, 0.5f, dt);
            return Quaternion.Euler(-pitch.x, yaw, -roll.x);
        }

        /// <summary>Who is in it and where: she lies a little lower by them, and rocks once when it changes.</summary>
        /// <param name="ahead">All the weights times how far forward they sit, and side: how far to the right.</param>
        public void Weights(int n, float ahead, float side, float light)
        {
            if (n == _n && Mathf.Abs(ahead - _ahead) < 0.5f && Mathf.Abs(side - _side) < 0.4f) return; float to = side - _side, along = ahead - _ahead; int more = n - _n; _n = n; _ahead = ahead; _side = side;
            y.Push(-0.3f * light * Mathf.Clamp(more, -1, 1)); roll.Push((to >= 0 ? 9f : -9f) * light); pitch.Push(Mathf.Clamp(-along * 4f, -6f, 6f) * light);
        }
    }
}
