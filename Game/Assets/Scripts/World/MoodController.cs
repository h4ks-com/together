using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Together.World
{
    /// <summary>
    /// Switches the apartment between its baked moods (day, dusk, night, eerie). The change dips through
    /// darkness over about two seconds so the swap of baked lighting is never seen as a cut.
    /// While testing: F1 day, F2 dusk, F3 night, F4 eerie.
    /// </summary>
    public class MoodController : MonoBehaviour
    {
        public MoodLibrary library;
        public Volume look;
        public string startMood = "day";
        public float fadeSeconds = 1.1f;
        [Tooltip("Things that are only there in the eerie mood: the small wrong details.")]
        public GameObject[] eerieOnly;
        [Tooltip("Things only there by day: the shafts of sunlight at the windows.")]
        public GameObject[] dayOnly;
        /// <summary>Off for guests in a shared room: there the host sets the time of day.</summary>
        public bool keysEnabled = true;
        /// <summary>Raised when the person at this computer changes the mood with the keys.</summary>
        public static event System.Action<string> UserChanged;

        public string Current { get; private set; }
        ColorAdjustments _grade;
        bool _busy;
        string _pending;

        void Start()
        {
            if (look != null) look.profile.TryGet(out _grade);
            var m = library.Find(startMood);
            if (m != null) ApplyNow(m);
        }

        void Update()
        {
            if (!keysEnabled) return;
            if (Together.Player.Controls.Down("mood_day")) Pick("day");
            if (Together.Player.Controls.Down("mood_dusk")) Pick("dusk");
            if (Together.Player.Controls.Down("mood_night")) Pick("night");
            if (Together.Player.Controls.Down("mood_eerie")) Pick("eerie");
        }

        public void Pick(string mood)
        {
            Set(mood);
            UserChanged?.Invoke(mood);
        }

        public void Set(string mood)
        {
            var m = library.Find(mood);
            if (m == null) return;
            if (_busy) { _pending = mood; return; }
            if (mood == Current) return;
            StartCoroutine(Fade(m));
        }

        void ApplyNow(Mood m)
        {
            Current = m.name;
            if (eerieOnly != null) foreach (var go in eerieOnly) if (go != null) go.SetActive(m.name == "eerie");
            if (dayOnly != null) foreach (var go in dayOnly) if (go != null) go.SetActive(m.name == "day");
            library.ApplyColours(m);
            if (m.lightmaps != null && m.lightmaps.Length > 0)
            {
                var maps = new LightmapData[m.lightmaps.Length];
                for (int i = 0; i < maps.Length; i++) maps[i] = new LightmapData { lightmapColor = m.lightmaps[i] };
                LightmapSettings.lightmaps = maps;
            }
            if (LightmapSettings.lightProbes != null && m.probes != null && m.probes.Length == LightmapSettings.lightProbes.count)
                LightmapSettings.lightProbes.bakedProbes = m.probes;
            if (_grade != null) _grade.postExposure.Override(m.exposure);
        }

        IEnumerator Fade(Mood to)
        {
            _busy = true;
            float from = _grade != null ? _grade.postExposure.value : 0f;
            for (float t = 0; t < 1f; t += Time.deltaTime / fadeSeconds)
            {
                if (_grade != null) _grade.postExposure.Override(Mathf.Lerp(from, -7f, Mathf.SmoothStep(0, 1, t)));
                yield return null;
            }
            ApplyNow(to);
            for (float t = 0; t < 1f; t += Time.deltaTime / fadeSeconds)
            {
                if (_grade != null) _grade.postExposure.Override(Mathf.Lerp(-7f, to.exposure, Mathf.SmoothStep(0, 1, t)));
                yield return null;
            }
            if (_grade != null) _grade.postExposure.Override(to.exposure);
            _busy = false;
            if (_pending != null && _pending != Current)      // another change arrived while this one was fading
            {
                var next = library.Find(_pending);
                _pending = null;
                if (next != null) StartCoroutine(Fade(next));
            }
            else _pending = null;
        }
    }
}
