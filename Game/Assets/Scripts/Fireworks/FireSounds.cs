using UnityEngine;

namespace Together.Fireworks
{
    /// <summary>The fireworks' sounds, made in code: soft and round, felt more than sharp. (Stand-in list of names: lift, climb, open.)</summary>
    public static partial class FireSounds
    {
        /// <summary>How loud the fireworks are, the player's own setting (0 to 1).</summary>
        public static float Loud { get => PlayerPrefs.GetFloat("tg.fireworks.loud", 0.7f); set => PlayerPrefs.SetFloat("tg.fireworks.loud", Mathf.Clamp01(value)); }
        public static void Play(Noise n) { if (Loud <= 0.001f) return; Sound(n); }
        static partial void Sound(Noise n);
    }
}
