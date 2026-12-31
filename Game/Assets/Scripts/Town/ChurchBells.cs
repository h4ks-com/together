using System;
using System.Collections;
using System.Collections.Generic;
using Together.Net;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.Town
{
    /// <summary>The church clock: hands on all four faces that go with the real time, a tune on the quarters and the hour struck on
    /// the big bell. Heard all over the canal quarter and a little way past it, softer the further off.</summary>
    public class ChurchBells : MonoBehaviour
    {
        readonly List<(Transform h, Transform m)> _hands = new List<(Transform, Transform)>(); readonly AudioSource[] _src = new AudioSource[4]; int _was = -1, _next; static AudioClip _small, _big; float _shown = -1;
        public int Struck { get; private set; }
        public static DateTime? TestTime; static DateTime Now => TestTime ?? DateTime.Now;

        bool _tune = true;
        /// <summary>tune: the quarters too (a church); without, only the hours, on the small bell (a market hall).</summary>
        public void Begin(List<Spot> spots, Material mat, bool tune = true)
        {
            _tune = tune; foreach (var s in spots) if (s.what == Spot.Is.Clock) { Transform Hand(bool big) { var g = new GameObject(big ? "Minute hand" : "Hour hand"); g.transform.SetParent(transform, false); g.transform.localPosition = s.at + Quaternion.Euler(0, s.yaw, 0) * Vector3.forward * (big ? 0.07f : 0.03f); g.AddComponent<MeshFilter>().sharedMesh = HandMesh(s.size.x, big); var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; g.transform.localRotation = Quaternion.Euler(0, s.yaw, 0); return g.transform; } _hands.Add((Hand(false), Hand(true))); _yaw.Add(s.yaw); }
            if (NetGame.Headless || Application.isBatchMode) return; var b = GetComponent<TownHouse>().b; for (int i = 0; i < 4; i++) { var a = gameObject.AddComponent<AudioSource>(); a.playOnAwake = false; a.spatialBlend = 1; a.dopplerLevel = 0; a.rolloffMode = AudioRolloffMode.Custom; a.SetCustomCurve(AudioSourceCurveType.CustomRolloff, new AnimationCurve(new Keyframe(0, 1), new Keyframe(0.12f, 0.62f), new Keyframe(0.35f, 0.26f), new Keyframe(0.7f, 0.07f), new Keyframe(1, 0))); a.minDistance = 10; a.maxDistance = 420; a.priority = 90; _src[i] = a; }
        }
        readonly List<float> _yaw = new List<float>();
        static Mesh HandMesh(float r, bool big)
        {
            var m = new Mason(); var g = new Stuff(Stuff.Hex("F0C65A"), Stuff.Metal); float l = r * (big ? 0.86f : 0.56f), w = r * (big ? 0.045f : 0.065f); m.Plate(new[] { new Vector2(-w, -r * 0.2f), new Vector2(-w * 0.6f, l * 0.55f), new Vector2(-w * 1.5f, l * 0.72f), new Vector2(0, l), new Vector2(w * 1.5f, l * 0.72f), new Vector2(w * 0.6f, l * 0.55f), new Vector2(w, -r * 0.2f) }, 0, 0.025f, g); m.Onto(Vector3.zero, Vector3.right, Vector3.forward); m.Turned(Vector3.zero, Mason.Cut(r * 0.085f, 0, r * 0.085f, 0.03f, r * 0.05f, 0.05f, 0, 0.055f), 14, g); return m.Make("clock hand");
        }
        void Update()
        {
            using var tookHere = Hitches.Took("towns");
            var t = Now; float min = t.Minute + t.Second / 60f; if (Mathf.Abs(min - _shown) > 0.08f) { _shown = min; for (int i = 0; i < _hands.Count; i++) { var q = Quaternion.Euler(0, _yaw[i], 0); _hands[i].m.localRotation = q * Quaternion.Euler(0, 0, min * 6); _hands[i].h.localRotation = q * Quaternion.Euler(0, 0, (t.Hour % 12 + min / 60f) * 30); } }
            int quarter = t.Hour * 4 + t.Minute / 15; if (_was < 0) _was = quarter; if (quarter == _was) return; _was = quarter; StopAllCoroutines(); StartCoroutine(Ring(t.Minute / 15, (t.Hour + 11) % 12 + 1));
        }
        // the quarters (Great St Mary's, Cambridge, 1793): four bells, a longer tune each quarter; then the hour
        static readonly float[] Bell = { 415.3f, 369.99f, 329.63f, 246.94f }; static readonly string[] Changes = { "0123", "2013", "2103", "3102", "3120" }; static readonly int[][] Tune = { new[] { 2, 3, 4, 0 }, new[] { 0 }, new[] { 1, 2 }, new[] { 3, 4, 0 } };
        IEnumerator Ring(int q, int hour)
        {
            if (!_tune) { if (q == 0) for (int i = 0; i < hour; i++) { Strike(false, 1.18f, 0.5f); Struck++; yield return new WaitForSeconds(1.9f); } yield break; }
            foreach (int c in Tune[q]) { for (int i = 0; i < 4; i++) { Strike(false, Bell[Changes[c][i] - '0'] / 329.63f, 0.42f); yield return new WaitForSeconds(i == 3 ? 1.5f : 0.75f); } } if (q != 0) yield break;
            yield return new WaitForSeconds(1.6f); Struck = 0; for (int i = 0; i < hour; i++) { Strike(true, 1, 0.75f); Struck++; yield return new WaitForSeconds(2.7f); }
        }
        void Strike(bool big, float pitch, float vol)
        {
            var a = _src[_next = (_next + 1) % 4]; if (a == null) return; var ear = Together.Fly.Drone.Eye; if ((ear - transform.position).sqrMagnitude > 430 * 430) return; if (_small == null) { _small = Make(329.63f, 4.2f, 0.9f); _big = Make(123.47f, 7f, 0.5f); }
            a.Stop(); a.clip = big ? _big : _small; a.pitch = pitch; a.volume = vol * UI.Settings.Volume; a.Play();
        }
        // a bell's own partials: hum, prime, minor third, fifth, octave and those above, each dying away at its own pace
        static AudioClip Make(float f, float secs, float fade)
        {
            const int R = 32000; int n = (int)(R * secs); var d = new float[n]; (float k, float a, float t)[] ps = { (0.5f, 0.42f, 0.55f), (1f, 0.50f, 0.9f), (1.003f, 0.2f, 0.95f), (1.19f, 0.42f, 1.2f), (1.5f, 0.16f, 1.8f), (2f, 0.55f, 1.7f), (2.01f, 0.18f, 1.9f), (2.52f, 0.16f, 3.2f), (3.01f, 0.2f, 3.8f), (4.17f, 0.12f, 5.5f), (5.43f, 0.07f, 8f) };
            for (int i = 0; i < n; i++) { float t = i / (float)R, v = 0; foreach (var (k, a, q) in ps) v += a * Mathf.Sin(2 * Mathf.PI * f * k * t) * Mathf.Exp(-t * q * fade); d[i] = v * 0.26f * Mathf.Min(1, t * 500) * Mathf.Clamp01((secs - t) * 2); } var c = AudioClip.Create("church bell", n, 1, R, false); c.SetData(d, 0); return c;
        }
    }
}
