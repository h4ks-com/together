using System.Collections.Generic;
using Together.Fly;
using Together.Net;
using UnityEngine;

namespace Together.Ships
{
    /// <summary>The sounds of sailing, made here by sums: timber that creaks, water along the hull, wind in the ropes, the chain, the bell, the soft hum of the dust. Nothing
    /// is ever played in a test or in a game without a window.</summary>
    public static class ShipSounds
    {
        const int Rate = 22050; static readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>(); public static bool Off => NetGame.Headless || Application.isBatchMode;
        delegate float Wave(float t, int i);
        static AudioClip Make(string name, float sec, Wave f, float peak, bool loop = false)
        {
            if (_clips.TryGetValue(name, out var c) && c != null) return c; int n = (int)(sec * Rate), lap = loop ? Rate / 3 : 0; var d = new float[n + lap]; for (int i = 0; i < d.Length; i++) d[i] = f(i / (float)Rate, i); if (loop) for (int i = 0; i < lap; i++) { float k = i / (float)lap; d[i] = d[i] * Mathf.Sqrt(k) + d[n + i] * Mathf.Sqrt(1 - k); }
            float most = 1e-4f; for (int i = 0; i < n; i++) most = Mathf.Max(most, Mathf.Abs(d[i])); var o = new float[n]; for (int i = 0; i < n; i++) o[i] = d[i] / most * peak * (loop ? 1 : Mathf.Clamp01((n - i) / 900f)); c = AudioClip.Create(name, n, 1, Rate, false); c.SetData(o, 0); return _clips[name] = c;
        }
        static float S(float t, float hz) => Mathf.Sin(t % 1000f * hz * Mathf.PI * 2);
        /// <summary>Timber working: a slow stick and slip, heard through the wood.</summary>
        public static AudioClip Creak(int which)
        {
            var r = new System.Random(which * 7 + 3); float from = 34 + (float)r.NextDouble() * 22, to = from * (0.6f + (float)r.NextDouble() * 0.9f), len = 0.7f + (float)r.NextDouble() * 0.9f, ph = 0, a = 0, b = 0, a2 = 0, b2 = 0, f1 = 260 + (float)r.NextDouble() * 220, f2 = f1 * 2.6f;
            return Make("creak" + which, len, (t, i) => { float u = t / len, hz = Mathf.Lerp(from, to, u) * (1 + 0.12f * Mathf.Sin(t * 9)); ph += hz / Rate; float x = 0; if (ph >= 1) { ph -= 1; x = 0.6f + 0.4f * (float)r.NextDouble(); } float w1 = 2 * Mathf.PI * f1 / Rate, w2 = 2 * Mathf.PI * f2 / Rate; float y = x + 2 * 0.985f * Mathf.Cos(w1) * a - 0.985f * 0.985f * b; b = a; a = y; float z = x * 0.5f + 2 * 0.975f * Mathf.Cos(w2) * a2 - 0.975f * 0.975f * b2; b2 = a2; a2 = z; return (y + z * 0.5f) * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp01(u)), 1.3f); }, 0.7f);
        }
        public static AudioClip Chain() { var r = new System.Random(5); float env = 0, next = 0, f = 900, lp = 0; return Make("chain", 2.4f, (t, i) => { if (t >= next) { next = t + 0.07f + (float)r.NextDouble() * 0.06f; env = 0.6f + (float)r.NextDouble() * 0.4f; f = 620 + (float)r.NextDouble() * 700; } env *= 0.9982f; lp += ((float)r.NextDouble() * 2 - 1 - lp) * 0.25f; return env * (S(t, f) * 0.35f + S(t, f * 1.52f) * 0.2f + lp * 0.7f); }, 0.5f, true); }
        public static AudioClip Bell() => Make("shipbell", 4f, (t, i) => { float s = 0; float[] h = { 1, 2.0f, 2.41f, 3.01f, 4.18f }, a = { 0.6f, 1, 0.55f, 0.35f, 0.2f }; for (int k = 0; k < h.Length; k++) s += a[k] * S(t, 610 * h[k]) * Mathf.Exp(-t * (0.9f + k * 0.7f)); return s * Mathf.Clamp01(t * 260); }, 0.75f);
        public static AudioClip Thud() { var r = new System.Random(9); float lp = 0; return Make("hullthud", 1.4f, (t, i) => { lp += ((float)r.NextDouble() * 2 - 1 - lp) * 0.05f; return (S(t, 52 - 12 * t) + lp * 5f) * Mathf.Exp(-t * 4.5f) * Mathf.Clamp01(t * 90); }, 0.85f); }
        /// <summary>Canvas shaking out its folds, soft and low.</summary>
        public static AudioClip Canvas() { var r = new System.Random(21); float lp = 0, l2 = 0; return Make("canvas", 5f, (t, i) => { lp += ((float)r.NextDouble() * 2 - 1 - lp) * 0.12f; l2 += (lp - l2) * 0.3f; float g = Mathf.PerlinNoise(t * 3.1f, 4) * Mathf.PerlinNoise(t * 7.3f, 9); return l2 * g * g; }, 0.6f, true); }
        /// <summary>The dust: a few low notes breathing slowly into each other.</summary>
        public static AudioClip Dust() => Make("dusthum", 12f, (t, i) => { float s = 0; float[] h = { 220, 330, 440, 554.4f, 660 }; for (int k = 0; k < h.Length; k++) s += S(t, h[k] + 0.17f * k) * (0.55f + 0.45f * Mathf.Sin(t * (0.5236f * (1 + k % 3)) + k * 1.9f)) / (1.4f + k); return s; }, 0.4f, true);
        public static AudioClip Motor() { var r = new System.Random(33); float lp = 0; return Make("motor", 1.5f, (t, i) => { lp += ((float)r.NextDouble() * 2 - 1 - lp) * 0.16f; float s = 0; for (int k = 1; k < 9; k++) s += S(t, 44f * k) / (0.7f + k * 0.8f) * (k % 2 == 0 ? 1 : 0.7f); return s * (0.85f + 0.15f * S(t, 22)) + lp * 0.5f; }, 0.55f, true); }

        static AudioSource _one;
        public static void Play(AudioClip c, Vector3 at, float loud, float reach, float pitch = 1)
        {
            if (Off || (Drone.Eye - at).magnitude > reach) return; var go = new GameObject("ship sound"); go.transform.position = at; _one = go.AddComponent<AudioSource>(); _one.clip = c; _one.spatialBlend = 1; _one.minDistance = 5; _one.maxDistance = reach; _one.rolloffMode = AudioRolloffMode.Linear; _one.pitch = pitch; _one.volume = loud * UI.Settings.Volume; _one.Play(); Object.Destroy(go, c.length / Mathf.Max(0.3f, pitch) + 0.2f);
        }
    }

    public partial class Ship
    {
        AudioSource _sWash, _sWind, _sChain, _sCloth, _sDust; float _creakAt, _thudWas = -99, _chainWas; int _creakN;
        void SoundsMade()
        {
            if (ShipSounds.Off) return; AudioSource S(AudioClip c, Vector3 at, float reach, float pitch) { var go = new GameObject("sound"); go.transform.SetParent(transform, false); go.transform.localPosition = at; var a = go.AddComponent<AudioSource>(); a.clip = c; a.loop = true; a.spatialBlend = 0.92f; a.minDistance = plan.length * 0.25f; a.maxDistance = reach; a.rolloffMode = AudioRolloffMode.Linear; a.volume = 0; a.pitch = pitch; a.playOnAwake = false; a.dopplerLevel = 0; return a; }
            _sWash = S(World.LandSounds.Recorded("wash"), new Vector3(0, 0, plan.length * 0.3f), 130, 0.85f); _sWind = S(Balloon.Hiss(0.10f), new Vector3(0, plan.height * 0.35f, 0), 90, 0.75f); _sChain = S(ShipSounds.Chain(), new Vector3(0, 3, plan.length * 0.42f), 90, 0.8f); _sCloth = S(ShipSounds.Canvas(), new Vector3(0, plan.height * 0.4f, 0), 90, 0.8f); _sDust = S(ShipSounds.Dust(), new Vector3(0, 0, -plan.length * 0.2f), 160, 1);
        }
        void SoundsGone() { }
        void SoundsTick(float dt)
        {
            if (_sWash == null) return; float far = (Drone.Eye - transform.position).magnitude, chain = Mathf.Abs(Cable - _chainWas) / Mathf.Max(dt, 1e-4f); _chainWas = Cable; bool sea = High < 1; if (far > 260) return;
            void V(AudioSource a, float v) { v *= UI.Settings.Volume; a.volume = Mathf.MoveTowards(a.volume, v, dt * 0.35f); if (a.volume > 0.003f && !a.isPlaying) a.Play(); else if (a.volume <= 0.003f && a.isPlaying) a.Stop(); }
            float slack = 0; foreach (var s in Air.sheets) slack += s.set * Mathf.Clamp01(1 - Mathf.Abs(s.back) * 2.2f) * s.area; V(_sWash, sea ? Mathf.Clamp01(Mathf.Abs(Air.vF) / 9f) * 0.30f + 0.02f : 0); V(_sWind, Mathf.Clamp01((Flying ? Air.vF : Air.aloft) / 16f) * 0.24f); V(_sChain, chain > 0.004f ? chain > 0.1f ? 0.45f : 0.22f : 0); V(_sCloth, Mathf.Clamp01(slack) * Mathf.Clamp01(Air.aloft / 7f) * 0.4f); V(_sDust, Flying && DustLeft > 0 ? 0.13f : 0);
            float work = Mathf.Abs(Heel) / 8f + Mathf.Abs(Air.vF) / 12f; if (Time.time > _creakAt && far < 70) { _creakAt = Time.time + Random.Range(5f, 13f) / (0.6f + work); ShipSounds.Play(ShipSounds.Creak(_creakN = (_creakN + Random.Range(1, 5)) % 7), transform.TransformPoint(new Vector3(Random.Range(-1f, 1f) * plan.beam * 0.4f, Random.Range(0f, 5f), Random.Range(-0.4f, 0.4f) * plan.length)), 0.10f + 0.12f * Mathf.Clamp01(work), 45, Random.Range(0.85f, 1.1f)); }
            if (ThudAt != _thudWas) { _thudWas = ThudAt; ShipSounds.Play(ShipSounds.Thud(), transform.position, 0.35f + 0.5f * ThudHard, 140); }
        }
        void RingBell() { _bellAt = Now; var p = plan.places.Find(q => q.kind == "bell"); ShipSounds.Play(ShipSounds.Bell(), transform.TransformPoint(p != null ? p.At : new Vector3(0, 6, 5)), 0.7f, 170); }
    }
}
