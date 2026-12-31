using Together.Net;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// The Deep Road sounds like what it is: steps, doors and trains ring a little under the ground, longest in the tunnels
    /// and in the ice of Kello, hardly in the timber of Alderhall. It goes by where one's ears are. Voices, words read out,
    /// music and telephones never ring (Dry): what somebody says stays as clear down here as anywhere.
    /// </summary>
    public sealed class DeepEcho : MonoBehaviour
    {
        AudioReverbZone _zone; AudioListener _ear; float _look, _much, _long = 1.6f, _bright = 0.5f;
        /// <summary>How much of it one hears now, 0 to 1 (for the test).</summary>
        public static float Much { get; private set; }

        /// <summary>A sound that is never to ring: a voice, music, a telephone.</summary>
        public static void Dry(AudioSource s) { if (s != null) { s.bypassReverbZones = true; s.reverbZoneMix = 0; } }

        void Awake()
        {
            var g = new GameObject("echo"); g.transform.SetParent(transform, false); _zone = g.AddComponent<AudioReverbZone>(); _zone.minDistance = 60; _zone.maxDistance = 70; _zone.reverbPreset = AudioReverbPreset.User; _zone.reflections = -1900; _zone.reflectionsDelay = 0.018f; _zone.reverb = -700; _zone.reverbDelay = 0.028f; _zone.diffusion = 100; _zone.density = 100; _zone.room = -10000; _zone.enabled = false;
        }
        void OnDestroy() { Much = 0; }

        // how long it rings and how bright, by what a hall is made of
        static (float secs, float bright) Of(string id) => id switch { "kello" => (2.3f, 0.75f), "stillmere" => (2.1f, 0.7f), "canalside" => (1.7f, 0.65f), "alderhall" => (0.9f, 0.35f), "tolo" => (1.4f, 0.45f), "halfway" => (1.4f, 0.5f), "dornhal" => (1.9f, 0.4f), "tockhollow" => (1.5f, 0.45f), _ => (1.7f, 0.55f) };

        void Update()
        {
            using var tookHere = Hitches.Took("underground line");
            if (NetGame.Headless) return; if (_ear == null || !_ear.isActiveAndEnabled) { if (Time.unscaledTime < _look) return; _look = Time.unscaledTime + 1; _ear = FindFirstObjectByType<AudioListener>(); if (_ear == null) return; }
            var p = _ear.transform.position; var s = Deep.StationAt(p); float want = 0; if (s != null) { want = Mathf.SmoothStep(0, 1, (s.ground - p.y - 0.5f) / 7f); (_long, _bright) = Of(s.id); } else if (Deep.TunnelAt(p, out _, out _)) { want = 1; _long = Mathf.MoveTowards(_long, 2.4f, Time.unscaledDeltaTime); _bright = 0.4f; }
            if (want <= 0 && _much <= 0) { if (_zone.enabled) _zone.enabled = false; Much = 0; return; }
            _much = Mathf.MoveTowards(_much, want, Time.unscaledDeltaTime * 1.2f); Much = _much; _zone.enabled = true; _zone.transform.position = p;
            _zone.room = Mathf.RoundToInt(Mathf.Lerp(-5000, -1300, Mathf.Sqrt(_much))); _zone.roomHF = Mathf.RoundToInt(Mathf.Lerp(-2200, -300, _bright)); _zone.decayTime = _long; _zone.decayHFRatio = Mathf.Lerp(0.35f, 0.9f, _bright);
        }
    }
}
