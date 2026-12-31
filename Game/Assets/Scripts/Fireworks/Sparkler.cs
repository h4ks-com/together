using System;
using System.Collections.Generic;
using Together.Build;
using Together.Fly;
using Together.Games;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Fireworks
{
    /// <summary>
    /// A sparkler: a tool in the hand (Games/Tools.cs). Lit, it burns a minute and a half with soft gold sparks, and what its tip draws in the air stays
    /// glowing for some four seconds, so a name or a heart can be written. Which are lit, and since when on the clock all games share, everybody knows;
    /// the hand that holds it is sent as with every tool, so each game draws its line by itself. Burnt out, it is a wire.
    /// </summary>
    [DefaultExecutionOrder(60)]      // (after the hands have been posed, mine and those of friends)
    public sealed class Sparkler : MonoBehaviour
    {
        public const float Burn = 90f; const float Stays = 4.4f;
        /// <summary>The key of each that was lit, and when.</summary>
        public static readonly Dictionary<string, double> Lit = new Dictionary<string, double>();
        public static readonly List<Sparkler> All = new List<Sparkler>();

        Placed _placed; public string Key => (_placed != null ? _placed : _placed = GetComponent<Placed>()) != null ? _placed.key : "";
        public double Since => Lit.TryGetValue(Key, out double t) ? t : double.MaxValue;
        public bool Unlit => !Lit.ContainsKey(Key);
        public bool Burning { get { double s = Craft.Now - Since; return s >= 0 && s < Burn; } }
        public static Sparkler Mine => Holder.Current != null && Holder.Current.wand ? Holder.Current.GetComponent<Sparkler>() : null;

        Transform _tip, _low, _grip, _coat; Vector3 _coat0; int _axis; Light _light; System.Random _rng;
        void Awake()
        {
            All.Add(this); foreach (var t in GetComponentsInChildren<Transform>(true)) { if (t.name.EndsWith("__at_tip")) _tip = t; else if (t.name.EndsWith("__at_low")) _low = t; else if (t.name.EndsWith("__at_grip")) _grip = t; else if (t.name.EndsWith("__coat")) _coat = t; }
            if (_coat != null && _tip != null && _low != null) { _coat0 = _coat.localScale; var w = _coat.InverseTransformDirection(_tip.position - _low.position); _axis = Mathf.Abs(w.x) > Mathf.Abs(w.y) ? Mathf.Abs(w.x) > Mathf.Abs(w.z) ? 0 : 2 : Mathf.Abs(w.y) > Mathf.Abs(w.z) ? 1 : 2; }
        }
        void OnDestroy() => All.Remove(this);

        // ------------------------------------------------------------------ lighting it

        public static void Light(Sparkler s)
        {
            if (s == null || !s.Unlit || s.Key == "") return; Craft.Tick(); double at = Craft.Now; Lit[s.Key] = at; FireThings.Send("sparkler", $"{s.Key}\n{at.ToString("R", System.Globalization.CultureInfo.InvariantCulture)}");
            GamesHub.Hint("Move it to write in the air: the line stays for some four seconds.", 5f);
        }
        internal static void Heard(string header) { var p = (header ?? "").Split('\n'); if (p.Length == 2 && Lit.Count < 4000 && double.TryParse(p[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double t) && !double.IsNaN(t) && t < Craft.Now + 60) Lit[p[0]] = t; }

        /// <summary>In the hand: out to the side of my eyes with its tip near the middle of what I see, so it writes where I look.</summary>
        internal static void Pose(Tool t, Vector3 eyes, Quaternion look, out Vector3 hand, out Vector3 along)
        {
            hand = eyes + look * new Vector3(0.21f, -0.19f, 0.42f); along = (look * new Vector3(-0.40f, 0.46f, 0.79f)).normalized; var s = t.GetComponent<Sparkler>(); var tr = t.transform; Vector3 g = Vector3.zero, a = Vector3.right;
            if (s != null && s._tip != null && s._low != null) { var tip = tr.InverseTransformPoint(s._tip.position); g = s._grip != null ? tr.InverseTransformPoint(s._grip.position) : Vector3.zero; a = tip - g; }
            var rot = Quaternion.FromToRotation(a.normalized, along); tr.SetPositionAndRotation(hand - rot * Vector3.Scale(g, tr.localScale), rot);
        }

        // ------------------------------------------------------------------ what one sees

        struct Mark { public Vector3 at; public double t; }
        struct Grain { public Vector3 at, way; public float age, life, size; }
        const int Marks = 320, Grains = 60;
        Mark[] _line; int _first, _n; Grain[] _grains; float _k; float _hissAt;

        void LateUpdate()
        {
            if (NetGame.Headless || _tip == null) return; double now = Craft.Now, t = now - Since; bool burning = t >= 0 && t < Burn;
            if (!burning && _k <= 0 && _n == 0) { if (t >= Burn && t < 1e9 && _coat != null && _coat.gameObject.activeSelf) _coat.gameObject.SetActive(false); return; }
            float dt = Mathf.Min(Time.deltaTime, 0.05f), part = Mathf.Clamp01((float)t / Burn); _k = Mathf.MoveTowards(_k, burning && t < Burn - 3f ? 1 : 0, dt / (burning && t < 5f ? 1.3f : 3f)); float k = Sparks.Smooth(0, 1, _k);
            var cam = Camera.main; if (cam == null) return; var eye = cam.transform.position; var tip = Vector3.Lerp(_tip.position, _low != null ? _low.position : _tip.position, part * 0.98f); float far = Vector3.Distance(eye, tip);
            if (_coat != null) { var s = _coat0; s[_axis] *= Mathf.Max(0.02f, 1 - part); _coat.localScale = s; }
            if (_line == null) { _line = new Mark[Marks]; _grains = new Grain[Grains]; _rng = new System.Random(Key.GetHashCode()); for (int i = 0; i < Grains; i++) _grains[i].age = -Any(0f, 2.4f); }

            // the glowing end: steady
            var gold = new Color(1f, 0.62f, 0.24f); Sparks.Light(tip, 0.011f, new Color(1.6f, 1.15f, 0.62f) * k); Sparks.Light(tip, 0.075f, gold * (0.34f * k)); Sparks.Light(tip, 0.3f, gold * (0.05f * k));
            // its sparks: each comes up softly on its way out and goes slowly
            if (far < 90f) for (int i = 0; i < Grains; i++)
            {
                ref var g = ref _grains[i]; bool young = g.age < 0; g.age += dt; if (g.age < 0) continue;
                if (young || g.age >= g.life) { if (_k < 0.35f || !burning) { g.age = -Any(0.1f, 0.6f); g.life = 0; continue; } g.age = 0.0001f; g.life = Any(1.8f, 2.5f); g.size = Any(0.0032f, 0.0052f); g.at = tip; float y = Any(-1, 1), a = Any(0, 6.2832f), r = Mathf.Sqrt(1 - y * y); g.way = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r) * Any(0.35f, 0.75f); }
                g.way *= Mathf.Exp(-1.9f * dt); g.way.y -= 0.10f * dt; g.at += g.way * dt; float b = Sparks.Smooth(0, Burst.Softest, g.age) * (1 - Sparks.Smooth(g.life * 0.5f, g.life, g.age)) * k * Sparks.Smooth(0.18f, 0.5f, (g.at - eye).magnitude);
                if (b > 0.003f) Sparks.Spark(g.at, g.way * -0.09f, g.size, new Color(1.15f, 0.70f, 0.26f) * b);
            }
            // the line it writes
            if (_k > 0.3f && burning && far < 160f) { var last = _n > 0 ? _line[(_first + _n - 1) % Marks].at : Vector3.one * 1e6f; float gone = (tip - last).sqrMagnitude; if (gone > 4f) _n = 0; if (gone > 0.0065f * 0.0065f) { if (_n == Marks) { _first = (_first + 1) % Marks; _n--; } _line[(_first + _n) % Marks] = new Mark { at = tip, t = now }; _n++; } }
            while (_n > 0 && now - _line[_first].t > Stays) { _first = (_first + 1) % Marks; _n--; }
            if (_n > 1)
            {
                bool first = true; Vector3 P(int i) => _line[(_first + Mathf.Clamp(i, 0, _n - 1)) % Marks].at;
                for (int i = 0; i < _n; i++)
                {
                    Vector3 p0 = P(i - 1), p1 = P(i), p2 = P(i + 1), p3 = P(i + 2); float len = (p2 - p1).magnitude; int cut = i == _n - 1 ? 1 : Mathf.Clamp(Mathf.CeilToInt(len / 0.02f), 1, 6); double t0 = _line[(_first + i) % Marks].t, t1 = _line[(_first + Mathf.Min(i + 1, _n - 1)) % Marks].t;
                    for (int c = 0; c < cut; c++)
                    {
                        float f = c / (float)cut; var at = 0.5f * (2 * p1 + (p2 - p0) * f + (2 * p0 - 5 * p1 + 4 * p2 - p3) * (f * f) + (3 * p1 - p0 - 3 * p2 + p3) * (f * f * f)); var way = i == _n - 1 ? p1 - p0 : p2 - p1; float age = (float)(now - (t0 + (t1 - t0) * f)), left = 1 - Sparks.Smooth(Stays * 0.45f, Stays, age), end = Mathf.Min(1f, (i + f) / 6f);
                        Sparks.Line(at, way, 0.0068f * Mathf.Lerp(0.55f, 1f, left), Color.Lerp(new Color(0.75f, 0.22f, 0.05f), new Color(1.25f, 0.74f, 0.30f), left) * (left * end * Sparks.Smooth(0.12f, 0.35f, (at - eye).magnitude)), first); first = false;
                    }
                }
            }
            // its light on what is round it
            if (_light == null && far < 30f) { var g = new GameObject("Sparkler light"); g.transform.SetParent(transform, false); _light = g.AddComponent<Light>(); _light.type = LightType.Point; _light.range = 3.6f; _light.color = new Color(1f, 0.72f, 0.42f); _light.shadows = LightShadows.None; }
            if (_light != null) { _light.transform.position = tip; _light.intensity = 0.9f * k * (1 - Sparks.Smooth(22f, 30f, far)); _light.enabled = _light.intensity > 0.002f; }
            if (burning && _k > 0.1f && now > _hissAt && far < 12f) { _hissAt = (float)now + 2.4f; FireSounds.Play(new Noise { what = "sparkler", at = tip, loud = 0.16f }); }
        }
        float Any(float a, float b) => a + (b - a) * (float)_rng.NextDouble();
    }
}
