using Together.Net;
using Together.Player;
using Together.UI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Together.World
{
    /// <summary>
    /// Puts the chosen look (Looks) on the game: its grade (a volume over the game's own grade), the sun, the fill light,
    /// the air, the shaders' dials, and the sky of the moment for glass and water to mirror (they work it out themselves,
    /// for the direction they reflect, with the sky's own sums: Resources/Shaders/SkyCommon.hlsl); and the NEXT LOOK key,
    /// which shows the new look's name in the corner. Painted puts every one of these back exactly as the scene had it.
    /// </summary>
    public class LookRig : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (NetGame.Headless || Instance != null) return;
            var go = new GameObject("Look");
            DontDestroyOnLoad(go);
            go.AddComponent<LookRig>();
        }

        public static LookRig Instance { get; private set; }

        Volume _volume; VolumeProfile _profile;
        Tonemapping _tone; ColorAdjustments _adjust; Bloom _bloom; WhiteBalance _white; LiftGammaGain _lgg; ShadowsMidtonesHighlights _smh; Vignette _vig;
        MoodController _moods; float _lookedForMoods = -9;
        Light _sun; UniversalAdditionalLightData _sunData;
        // the sun as the scene had it (Painted puts it back)
        float _sunIntensity, _sunStrength; Color _sunColour; Quaternion _sunTurn; SoftShadowQuality _sunSoft;
        string _mood; bool _dirty = true; int _skyFrame = -1;
        static readonly int LookId = Shader.PropertyToID("_TgLook"), Look2Id = Shader.PropertyToID("_TgLook2");
        static readonly int CelId = Shader.PropertyToID("_TgCel"), InkId = Shader.PropertyToID("_TgInk"), Ink2Id = Shader.PropertyToID("_TgInk2"), SkyAnimeId = Shader.PropertyToID("_TgSkyAnime");
        static readonly (string from, int to)[] SkyColours =
        {
            ("_Zenith", Shader.PropertyToID("_TgSkyZenith")), ("_Horizon", Shader.PropertyToID("_TgSkyHorizon")), ("_Ground", Shader.PropertyToID("_TgSkyGround")),
            ("_SunColor", Shader.PropertyToID("_TgSkySunColor")), ("_CloudColor", Shader.PropertyToID("_TgSkyCloudColor")), ("_CloudShade", Shader.PropertyToID("_TgSkyCloudShade")),
            ("_CityNear", Shader.PropertyToID("_TgSkyCityNear")), ("_CityFar", Shader.PropertyToID("_TgSkyCityFar")), ("_WindowColor", Shader.PropertyToID("_TgSkyWindowColor")),
        };
        static readonly int SkySunDir = Shader.PropertyToID("_TgSkySunDir"), SkyMore = Shader.PropertyToID("_TgSkyMore");

        /// <summary>For the test: the sun as the scene had it.</summary>
        public (float intensity, Color colour, Quaternion turn, float strength, SoftShadowQuality soft) SceneSun => (_sunIntensity, _sunColour, _sunTurn, _sunStrength, _sunSoft);
        public Light Sun => _sun;
        public Volume Grade => _volume;
        /// <summary>The mood of the moment (day, dusk, night, eerie), or null before the moods are found.</summary>
        public string MoodNow => _mood;
        /// <summary>The light of the world (the looks, and the clock that turns the day), once found.</summary>
        public MoodController Moods => _moods;
        /// <summary>Glass and water have this frame's sky to mirror.</summary>
        public bool SkyLive => Looks.Now.liveSky && _skyFrame >= Time.frameCount - 1 && RenderSettings.skybox != null && RenderSettings.skybox.HasProperty("_Zenith")
            && Vector4.Distance(Shader.GetGlobalColor("_TgSkyZenith"), RenderSettings.skybox.GetColor("_Zenith")) < 2e-3f;
        /// <summary>For tuning: the look's numbers were changed; put it on again.</summary>
        public void Refresh() { Looks.Forget(); _dirty = true; }

        void Awake()
        {
            Instance = this;
            Looks.Changed += OnChanged;
            MakeGrade();
            gameObject.AddComponent<SunRays>();
        }

        void OnDestroy() { Looks.Changed -= OnChanged; if (Instance == this) Instance = null; }
        void OnChanged() => _dirty = true;

        void MakeGrade()
        {
            var go = new GameObject("Look grade");
            go.transform.SetParent(transform, false);
            _volume = go.AddComponent<Volume>();
            _volume.isGlobal = true; _volume.priority = 50; _volume.weight = 0; _volume.enabled = false;
            _profile = ScriptableObject.CreateInstance<VolumeProfile>(); _profile.name = "Look grade";
            _volume.sharedProfile = _profile;
            // (only what a look sets is overridden: everything else, the mood's exposure fade above all, stays the game's own)
            _tone = _profile.Add<Tonemapping>(); _adjust = _profile.Add<ColorAdjustments>(); _bloom = _profile.Add<Bloom>();
            _white = _profile.Add<WhiteBalance>(); _lgg = _profile.Add<LiftGammaGain>(); _smh = _profile.Add<ShadowsMidtonesHighlights>(); _vig = _profile.Add<Vignette>();
        }

        void FindSun()
        {
            _sun = RenderSettings.sun;
            if (_sun == null) return;
            _sunData = _sun.GetComponent<UniversalAdditionalLightData>();
            if (_sunData == null) _sunData = _sun.gameObject.AddComponent<UniversalAdditionalLightData>();
            _sunIntensity = _sun.intensity; _sunColour = _sun.color; _sunTurn = _sun.transform.rotation; _sunStrength = _sun.shadowStrength; _sunSoft = _sunData.softShadowQuality;
            _dirty = true;
        }

        void Update()
        {
            if (_moods == null && Time.unscaledTime - _lookedForMoods > 1f) { _lookedForMoods = Time.unscaledTime; _moods = FindFirstObjectByType<MoodController>(); if (_moods != null) _dirty = true; }
            if (_sun == null) FindSun();
            string m = _moods != null ? _moods.Current : null;
            if (m != _mood) { _mood = m; _dirty = true; }
            if (_dirty) Apply();
            else if (_moods != null && _moods.Cycling) SunNow(Looks.Now, _moods.Live);      // (the day turning: the sun moves every frame)
            Eyes();
        }

        // the eyes adjusting: a little more exposure indoors, eased into over a second or so as you step in or out
        float _eyesAt; bool _inside;
        void Eyes()
        {
            var L = Looks.Now; float target = 0;
            if (L.indoors != 0)
            {
                if (Time.unscaledTime > _eyesAt)
                {
                    _eyesAt = Time.unscaledTime + 0.2f; var cam = Camera.main;
                    _inside = cam != null && !Build.Ride.Outside(cam.transform.position);
                }
                target = _inside ? L.indoors : 0;
            }
            if (Looks.Adapt == target) return;
            Looks.Adapt = Mathf.MoveTowards(Looks.Adapt, target, Time.unscaledDeltaTime * Mathf.Max(0.3f, Mathf.Abs(L.indoors)) / 1.2f);
            if (_moods != null) _moods.Regrade();
        }

        void LateUpdate()
        {
            // the sky of the moment, for glass and water to mirror (the moods, the island and flying all change it)
            if (!Looks.Now.liveSky) return;
            var sky = RenderSettings.skybox;
            if (sky == null || !sky.HasProperty("_Zenith")) return;
            foreach (var (from, to) in SkyColours) Shader.SetGlobalColor(to, sky.GetColor(from));
            Shader.SetGlobalVector(SkySunDir, sky.GetVector("_SunDir"));
            Shader.SetGlobalVector(SkyMore, new Vector4(sky.GetFloat("_SunSize"), sky.GetFloat("_CloudAmount"), sky.GetFloat("_WindowLit"), sky.GetFloat("_Stars")));
            _skyFrame = Time.frameCount;
        }

        void Apply()
        {
            _dirty = false;
            var L = Looks.Now;
            var mood = _moods != null && _moods.library != null ? _moods.Live : null;

            // ---- the grade
            _volume.enabled = true; _volume.weight = 1;
            {
                _tone.mode.Override(L.tonemap);
                _adjust.contrast.Override(L.contrast); _adjust.saturation.Override(L.saturation);
                _bloom.intensity.Override(L.bloom); _bloom.threshold.Override(L.bloomThreshold); _bloom.scatter.Override(L.bloomScatter); _bloom.tint.Override(L.bloomTint);
                _white.temperature.Override(L.temperature); _white.tint.Override(L.tint);
                _lgg.lift.Override(L.lift); _lgg.gamma.Override(L.gamma); _lgg.gain.Override(L.gain);
                _smh.shadows.Override(L.shadows); _smh.midtones.Override(L.midtones); _smh.highlights.Override(L.highlights);
                _vig.intensity.Override(L.vignette); _vig.smoothness.Override(0.45f); _vig.color.Override(Color.black); _vig.center.Override(new Vector2(0.5f, 0.5f)); _vig.rounded.Override(false);
            }

            // ---- the shaders' dials
            Shader.SetGlobalVector(LookId, L.shade);
            Shader.SetGlobalVector(Look2Id, L.surface);
            Shader.SetGlobalVector(CelId, L.cel);
            Shader.SetGlobalVector(InkId, L.ink);
            Shader.SetGlobalVector(Ink2Id, new Vector4(L.inkOneSide ? 1 : 0, 0, 0, 0));
            Shader.SetGlobalFloat(SkyAnimeId, L.skyAnime);

            // ---- the sun
            SunNow(L, mood);

            // ---- the fill light and the exposure: the mood's own, through this look
            if (_moods != null) _moods.Relight();
            LateUpdate();
        }

        /// <summary>The one light that casts shadows: the sun, or by night the moon, where the moment has it.</summary>
        void SunNow(Looks.Look L, Mood mood)
        {
            if (_sun == null) return;
            if (L.sun == null)
            {
                _sun.intensity = _sunIntensity; _sun.color = _sunColour; _sun.transform.rotation = _sunTurn; _sun.shadowStrength = _sunStrength;
                if (_sunData != null) _sunData.softShadowQuality = _sunSoft;
                return;
            }
            Color c = mood != null && _moods != null && _moods.LightColour.maxColorComponent > 1e-3f ? _moods.LightColour : mood != null ? mood.sunColor : _sunColour;
            c /= Mathf.Max(1e-3f, c.maxColorComponent); c = Color.Lerp(c, Color.white, L.sunWhite); c.a = 1;
            _sun.color = c; _sun.intensity = _moods != null ? _moods.SunIn(L) : L.SunIn(null); _sun.shadowStrength = L.shadowStrength;
            Vector3 to = mood != null && _moods != null ? _moods.LightDir : Vector3.zero;
            if (to.sqrMagnitude > 0.01f) _sun.transform.rotation = Quaternion.LookRotation(-to.normalized, Vector3.up);
            if (_sunData != null) _sunData.softShadowQuality = L.soft;
        }
    }
}
