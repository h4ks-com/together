using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Together.World
{
    /// <summary>
    /// The light of the world. Left to itself the clock turns the day (DayCycle: one day in each real hour): the looks
    /// the house was made with, day, dusk and night, are mixed by the minute, the sun goes across the sky and the moon
    /// comes up, with no cut anywhere. A look can also be held (the host's keys: F1 day, F2 dusk, F3 night, F4 eerie; the
    /// console; a companion; a test): then it stays until it is let go (the same key again, or "auto"), and a change
    /// to or from a held look dips through darkness over about two seconds, so the swap of baked lighting is never
    /// seen as a cut. With day and night switched off in World settings a look is always held, as it used to be.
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
        /// <summary>Raised when the person at this computer changes the mood with the keys ("auto": let go, back to the clock).</summary>
        public static event System.Action<string> UserChanged;

        /// <summary>The look there is most of now: day, dusk, night or eerie. What animals, lamps and companions go by.</summary>
        public string Current { get; private set; }
        /// <summary>The look that is held, or null while the clock turns the day.</summary>
        public string Held { get; private set; }
        public bool Cycling => Held == null && _live != null;
        /// <summary>What a room is told: the look held, or "auto".</summary>
        public string Wire => Held ?? "auto";
        /// <summary>Every colour of this moment: a held look's own, or the day's mix.</summary>
        public Mood Live => Cycling ? _live : (Current != null ? library.Find(Current) : null);

        /// <summary>What lights the world now, the sun or the moon: the way to it, its colour, and how much of it there
        /// is (none while the sun is just under and the moon not yet up).</summary>
        public Vector3 LightDir { get; private set; }
        public Color LightColour { get; private set; }
        public float LightPower { get; private set; } = 1f;
        public bool MoonLit { get; private set; }
        /// <summary>How much of the sun itself is to be seen in the sky (1 while it is up, going to 0 as it sinks under;
        /// 0 while what is in the sky is the moon). Sun rays and lens flares go by it.</summary>
        public float SunInSky { get; private set; } = 1f;

        ColorAdjustments _grade;
        bool _busy;
        string _pending;
        Mood _live, _day, _dusk, _night;
        Vector3 _sets, _peak;
        float _wDay = 1f, _wDusk, _wNight, _nextMix;

        /// <summary>How much of a look there is now (0 to 1).</summary>
        public float Share(string mood) => !Cycling ? (mood == Current ? 1f : 0f) : mood == "day" ? _wDay : mood == "dusk" ? _wDusk : mood == "night" ? _wNight : 0f;
        /// <summary>A number that each look has its own of, as it is at this moment.</summary>
        public float Blend(System.Func<string, float> of) => Cycling ? of("day") * _wDay + of("dusk") * _wDusk + of("night") * _wNight : of(Current);
        /// <summary>The sun's road, for whoever draws along it: towards where it sets, towards its highest.</summary>
        public void Road(out Vector3 sets, out Vector3 peak) { sets = _sets; peak = _peak; }

        void Start()
        {
            if (look != null) look.profile.TryGet(out _grade);
            _day = library.Find("day"); _dusk = library.Find("dusk"); _night = library.Find("night");
            if (_day != null && _dusk != null && _night != null)
            {
                DayCycle.Road(_day.sunDir, _dusk.sunDir, out _sets, out _peak);
                _live = new Mood { name = "day" };
            }
            // how dark it is, for whatever sees by it (the moon hood): by how much of each look there is
            Together.Wear.Wearables.Darkness = () => this == null ? 0f : Blend(m => m == "night" ? 1f : m == "eerie" ? 0.85f : m == "dusk" ? 0.45f : 0f);
            if (DayCycle.On && _live != null) { Held = null; ApplyLive(true); return; }
            Held = startMood;
            var m = library.Find(startMood);
            if (m != null) ApplyNow(m);
        }

        void Update() { using (Hitches.Took("light")) Every(); }
        void Every()
        {
            if (keysEnabled)
            {
                if (Together.Player.Controls.Down("mood_day")) Pick("day", true);
                if (Together.Player.Controls.Down("mood_dusk")) Pick("dusk", true);
                if (Together.Player.Controls.Down("mood_night")) Pick("night", true);
                if (Together.Player.Controls.Down("mood_eerie")) Pick("eerie", true);
            }
            if (Cycling && !_busy) ApplyLive(false);
        }

        /// <summary>The person at this computer chooses a look, which is then held; by its key a second time (where the
        /// clock turns the day) it is let go again.</summary>
        public void Pick(string mood, bool keyLetsGo = false)
        {
            if (keyLetsGo && Held == mood && DayCycle.On && _live != null) mood = "auto";
            // (said on screen when it is done by a key: a held look stays until the same key again, and nothing else says so)
            if (keyLetsGo && library.Find(mood == "auto" ? "day" : mood) != null)
            {
                bool clock = DayCycle.On && _live != null;
                string key = mood == "auto" ? null : Together.Player.Controls.Name("mood_" + mood), word = mood == "auto" ? null : char.ToUpperInvariant(mood[0]) + mood.Substring(1);
                if (mood == "auto") Together.UI.Toasts.Tell("sparkle", "The clock turns the day again", "Nothing is held: morning, evening and night come by themselves.", "mood", 5f);
                else if (clock) Together.UI.Toasts.Tell("sparkle", word + ", held for everyone", $"It stays like this until you press {key} again: then the clock turns the day once more.", "mood", 8f);
            }
            Set(mood);
            UserChanged?.Invoke(mood);
        }

        /// <summary>Hold a look, or with "auto" let the clock turn the day again.</summary>
        public void Set(string mood)
        {
            bool auto = mood == "auto";
            if (auto ? _live == null : library.Find(mood) == null) return;
            if (_busy) { _pending = mood; return; }
            if (auto ? Held == null : Held == mood && Current == mood) return;
            StartCoroutine(Fade(mood));
        }

        void ApplyNow(Mood m)
        {
            Current = m.name;
            _wDay = m.name == "day" ? 1f : 0f; _wDusk = m.name == "dusk" ? 1f : 0f; _wNight = m.name == "night" ? 1f : 0f;
            LightDir = m.sunDir.sqrMagnitude > 0.01f ? m.sunDir.normalized : Vector3.up; LightColour = m.sunColor; LightPower = 1f; MoonLit = m.name == "night" || m.name == "eerie";
            DayCycle.DawnNow = false; SunInSky = 1f;
            if (eerieOnly != null) foreach (var go in eerieOnly) if (go != null) go.SetActive(m.name == "eerie");
            if (dayOnly != null) foreach (var go in dayOnly) if (go != null) go.SetActive(m.name == "day");
            library.ApplyColours(m);
            Baked(m);
            if (_grade != null) _grade.postExposure.Override(m.exposure + Looks.ExposureFor(m.name));
        }

        /// <summary>The colors put on once more (what gets through to the eyes has changed: deep water).</summary>
        public void Again() { if (Cycling && _live != null) library.ApplyColours(_live); else { var m = library.Find(Current); if (m != null) library.ApplyColours(m); } }

        /// <summary>A look's baked light (it can't be mixed: it is the one of whichever look there is most of).</summary>
        void Baked(Mood m)
        {
            if (m.lightmaps != null && m.lightmaps.Length > 0)
            {
                var maps = new LightmapData[m.lightmaps.Length];
                for (int i = 0; i < maps.Length; i++) maps[i] = new LightmapData { lightmapColor = m.lightmaps[i] };
                LightmapSettings.lightmaps = maps;
            }
            if (LightmapSettings.lightProbes != null && m.probes != null && m.probes.Length == LightmapSettings.lightProbes.count)
                LightmapSettings.lightProbes.bakedProbes = Looks.Probes(m.probes);
        }

        /// <summary>The day as the clock has it now. Where the sun and moon are, and which of them lights the world, every
        /// frame (it is what moves the shadows); the colours ten times a second, or at once when asked for all of it.</summary>
        void ApplyLive(bool all)
        {
            float min = DayCycle.Minute;
            DayCycle.Weights(min, out _wDay, out _wDusk, out _wNight);
            string name = _wNight >= _wDay && _wNight >= _wDusk ? "night" : _wDusk > _wDay ? "dusk" : "day";
            Vector3 sun = DayCycle.Sun(min, _sets, _peak), moon = DayCycle.Moon(min, _night.sunDir, _sets, _peak);
            float el = DayCycle.Elevation(sun);
            Color sunCol = (_day.sunColor * _wDay + _dusk.sunColor * _wDusk) / Mathf.Max(1e-4f, _wDay + _wDusk);
            sunCol = DayCycle.SunTint(sunCol, min);      // (dawn's peach, the gold of late afternoon)
            float moonUp = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 1f, _wNight));
            if (el > 0f)
            {
                Vector3 d = sun; float low = Mathf.Sin(3f * Mathf.Deg2Rad);
                if (d.y < low) { d.y = low; d.Normalize(); }      // (a light skimming the ground casts shadows of no use)
                LightDir = d; LightColour = sunCol; LightPower = Mathf.SmoothStep(0f, 1f, el / 6f); MoonLit = false;
            }
            else { LightDir = moon; LightColour = _night.sunColor; LightPower = moonUp; MoonLit = true; }
            SunInSky = el > -7f ? Mathf.SmoothStep(0f, 1f, (el + 7f) / 6f) : 0f;

            bool renamed = name != Current;
            if (!all && !renamed && Time.unscaledTime < _nextMix && DayCycle.TestMinute < 0) return;      // (a test's minute is mixed at once)
            _nextMix = Time.unscaledTime + 0.1f;
            _live.name = name; DayCycle.DawnNow = name == "dusk" && DayCycle.IsDawn(min);
            _live.Mix(_day, _wDay, _dusk, _wDusk, _night, _wNight); DayCycle.Tint(_live, min);
            // in the sky: the sun until it is well under, its glow going down with it; then the moon, out of nothing
            if (el > -7f) { _live.sunDir = sun; _live.sunColor = sunCol * Mathf.SmoothStep(0f, 1f, (el + 7f) / 6f); }
            else { _live.sunDir = moon; _live.sunColor = _night.sunColor * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 0.9f, _wNight)); }
            if (renamed || all)
            {
                Current = name;
                if (eerieOnly != null) foreach (var go in eerieOnly) if (go != null) go.SetActive(false);
                if (dayOnly != null) foreach (var go in dayOnly) if (go != null) go.SetActive(name == "day");
                Baked(name == "night" ? _night : name == "dusk" ? _dusk : _day);
            }
            library.ApplyColours(_live);
            if (_grade != null && !_busy) _grade.postExposure.Override(Exposure());
        }

        /// <summary>The exposure of this moment: the looks' own, each through the look on this computer.</summary>
        float Exposure()
        {
            if (Cycling)
                return (_day.exposure + Looks.ExposureFor("day")) * _wDay + (_dusk.exposure + Looks.ExposureFor("dusk")) * _wDusk + (_night.exposure + Looks.ExposureFor("night")) * _wNight + Gifts.Sight;
            var m = Current != null ? library.Find(Current) : null;
            return m != null ? m.exposure + Looks.ExposureFor(m.name) + Gifts.Sight : 0f;
        }

        /// <summary>How strong the look's sun (or the moon) is at this moment.</summary>
        public float SunIn(Looks.Look L)
        {
            if (!Cycling) return L.SunIn(Current);
            if (MoonLit) return L.SunIn("night") * LightPower;
            return (L.SunIn("day") * _wDay + L.SunIn("dusk") * _wDusk) / Mathf.Max(1e-4f, _wDay + _wDusk) * LightPower;
        }

        /// <summary>The look changed (Looks): the mood's fill light, baked light and exposure again, through it, at once.</summary>
        public void Relight()
        {
            var m = Live;
            if (m == null) return;
            library.ApplyColours(m);
            var baked = Current != null ? library.Find(Current) : null;
            if (baked != null && LightmapSettings.lightProbes != null && baked.probes != null && baked.probes.Length == LightmapSettings.lightProbes.count)
                LightmapSettings.lightProbes.bakedProbes = Looks.Probes(baked.probes);
            if (_grade != null && !_busy) _grade.postExposure.Override(Exposure());
        }

        /// <summary>Only the exposure again (the eyes adjusting, indoors and out: LookRig).</summary>
        public void Regrade()
        {
            if (Live != null && _grade != null && !_busy) _grade.postExposure.Override(Exposure());
        }

        IEnumerator Fade(string mood)
        {
            _busy = true;
            float from = _grade != null ? _grade.postExposure.value : 0f;
            for (float t = 0; t < 1f; t += Time.deltaTime / fadeSeconds)
            {
                if (_grade != null) _grade.postExposure.Override(Mathf.Lerp(from, -7f, Mathf.SmoothStep(0, 1, t)));
                yield return null;
            }
            if (mood == "auto") { Held = null; ApplyLive(true); }
            else { Held = mood; ApplyNow(library.Find(mood)); }
            float to = Exposure();
            for (float t = 0; t < 1f; t += Time.deltaTime / fadeSeconds)
            {
                if (_grade != null) _grade.postExposure.Override(Mathf.Lerp(-7f, to, Mathf.SmoothStep(0, 1, t)));
                yield return null;
            }
            if (_grade != null) _grade.postExposure.Override(Exposure());
            _busy = false;
            if (_pending != null && _pending != Wire)      // another change arrived while this one was fading
            {
                string next = _pending;
                _pending = null;
                Set(next);
            }
            else _pending = null;
        }
    }
}
