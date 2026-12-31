using UnityEngine;

namespace Together.Fly
{
    /// <summary>
    /// How high anybody can fly, whatever they fly with: the balloon, the flying shoes, wings, the helicopter hat, the
    /// flying bicycle. One height above the sea for all of them. (It used to be so far above whatever lay under one, so
    /// flying off a mountain one was drawn down with the slope.)
    /// </summary>
    public static class Heights
    {
        /// <summary>The top of the air, meters above the sea: over twice the highest mountain.</summary>
        public const float Top = 2400f;
        /// <summary>How far down to look for what is under somebody: all the way, from the top of the air.</summary>
        public const float Look = Top + 200f;
        /// <summary>The land or the sea under somebody when nothing there can be bumped into (the ground is only solid near the
        /// people on it): never "right under your feet", which made whoever was high up sink as slowly as in a last step down.</summary>
        public static float Land(Vector3 at) => Mathf.Min(at.y, Mathf.Max(World.Ground.Field != null ? World.Ground.Field.At(at.x, at.z) : 0f, Town.TownPlan.Sea));
        /// <summary>The speed upward somebody at this height may still have: as asked, eased to nothing over the last stretch.</summary>
        public static float Climb(float y, float up, float ease = 25f, float k = 0.5f) => y > Top - ease ? Mathf.Min(up, (Top - y) * k) : up;
    }
}
