using UnityEngine;

namespace Together.Fireworks
{
    /// <summary>The fireworks' sounds, made in code: the booms with their echoes from all round, the rest soft and round. (Stand-in list of names: lift, climb, open.)</summary>
    public static partial class FireSounds
    {
        /// <summary>How loud the fireworks are, the player's own setting (0 to 1).</summary>
        public static float Loud { get => PlayerPrefs.GetFloat("tg.fireworks.loud", 0.9f); set => PlayerPrefs.SetFloat("tg.fireworks.loud", Mathf.Clamp01(value)); }
        public static void Play(Noise n) { if (Loud <= 0.001f) return; Sound(n); }
        static partial void Sound(Noise n);
    }
}
