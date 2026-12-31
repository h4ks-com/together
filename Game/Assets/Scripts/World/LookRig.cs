using System.Linq;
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
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] static void AheadOfBoot() => Together.GameScene.WhenIn(Boot);
        static void Boot()
        {
            if (NetGame.Headless || Instance != null) return;
            var go = new GameObject("Look");
            DontDestroyOnLoad(go);
            go.AddComponent<LookRig>();
        }

        public static LookRig Instance { get; private set; }

        Volume _volume; VolumeProfile _profile;
        Tonemapping _tone; ColorAdjustments _adjust; Bloom _bloom; WhiteBalance _white; LiftGammaGain _lgg; ShadowsMidtonesHighlights _smh; Vignette _vig; ColorCurves _curves; TextureCurve _rich;
        MoodController _moods; float _lookedForMoods = -9;
        Light _sun; UniversalAdditionalLightData _sunData;
        // the sun as the scene had it (Painted puts it back)
        float _sunIntensity, _sunStrength; Color _sunColour; Quaternion _sunTurn; SoftShadowQuality _sunSoft;
        string _mood; bool _dirty = true; int _skyFrame = -1;
        static readonly int LookId = Shader.PropertyToID("_TgLook"), Look2Id = Shader.PropertyToID("_TgLook2");
        static readonly int RoomId = Shader.PropertyToID("_TgRoom"), CelId = Shader.PropertyToID("_TgCel"), InkId = Shader.PropertyToID("_TgInk"), Ink2Id = Shader.PropertyToID("_TgInk2"), SkyAnimeId = Shader.PropertyToID("_TgSkyAnime");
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
            _white = _profile.Add<WhiteBalance>(); _lgg = _profile.Add<LiftGammaGain>(); _smh = _profile.Add<ShadowsMidtonesHighlights>(); _vig = _profile.Add<Vignette>(); _curves = _profile.Add<ColorCurves>();
            _rich = new TextureCurve(Looks.Look.RichAt.Select(x => new Keyframe(x, 0.5f, 0, 0)).ToArray(), 0.5f, false, new Vector2(0, 1)); _curves.satVsSat.Override(_rich);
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

        void Update() { using (Hitches.Took("looks")) Every(); }
        void Every()
        {
            Turn();
            if (_moods == null && Time.unscaledTime - _lookedForMoods > 1f) { _lookedForMoods = Time.unscaledTime; _moods = FindFirstObjectByType<MoodController>(); if (_moods != null) _dirty = true; }
            if (_sun == null) FindSun();
            string m = _moods != null ? _moods.Current : null;
            if (m != _mood) { _mood = m; _dirty = true; }
            if (_dirty) Apply();
            else if (_moods != null && _moods.Cycling) SunNow(Looks.Now, _moods.Live);      // (the day turning: the sun moves every frame)
            Looks.Dusk = DuskNow(); Eyes(); Rooms();
            if (Mathf.Abs(WaterEyes.Deepened - _deep) > 0.004f || Mathf.Abs(_room - _roomPut) > 0.002f || Mathf.Abs(DuskNow() - _duskPut) > 0.004f || Mathf.Abs(NightNow() - _nightPut) > 0.004f) Softened(Looks.Now);
        }

        // ---------------------------------------------------------------- the richer light

        static readonly int RichId = Shader.PropertyToID("_TgDaz"), DazSky = Shader.PropertyToID("_TgDazSky"), DazSide = Shader.PropertyToID("_TgDazSide"), DazLow = Shader.PropertyToID("_TgDazLow"), DazRim = Shader.PropertyToID("_TgDazRim"), SkyRichId = Shader.PropertyToID("_TgSkyRich");
        static readonly int RmFill = Shader.PropertyToID("_TgRmFill"), RmSun = Shader.PropertyToID("_TgRmSun"), RmShade = Shader.PropertyToID("_TgRmShade");
        float _richTo = 1f, _richAt = 1f; bool _cornersSought; object _corners; System.Reflection.FieldInfo _cornerReach, _cornerMuch;
        /// <summary>The light before 2026-12-31 and the richer one, turn about (F5), for a look at what has changed. It goes from one to the other
        /// over a second and a half, and the key is not heard again until it is there: however it is pressed, nothing flashes.</summary>
        void Turn()
        {
            if (_richAt == _richTo && Controls.Down("light_before"))
            {
                _richTo = _richTo > 0.5f ? 0f : 1f; Toasts.Tell("sparkle", _richTo > 0.5f ? "The new light" : "The old light, to compare", _richTo > 0.5f ? "This is how it stays." : $"{Controls.Name("light_before")} again brings the new light back.", "light", 4f);
            }
            if (_richAt == _richTo) return;
            _richAt = Mathf.MoveTowards(_richAt, _richTo, Time.unscaledDeltaTime / 1.5f); Looks.SetRich(Mathf.SmoothStep(0, 1, _richAt)); _dirty = true;
        }

        static float Lum(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
        /// <summary>A color's own hue at the brightness of white, some of the way.</summary>
        static Color Hue(Color c, float much) { float l = Mathf.Max(1e-4f, Lum(c)); return new Color(Mathf.Lerp(1, Mathf.Min(2.2f, c.r / l), much), Mathf.Lerp(1, Mathf.Min(2.2f, c.g / l), much), Mathf.Lerp(1, Mathf.Min(2.2f, c.b / l), much), 1); }

        /// <summary>Each frame, from the sky of the moment: what colors the shade, what lies along edges, what comes in at the windows.</summary>
        void Shades(Material sky)
        {
            var L = Looks.Now; if (L.rich == Vector4.zero) { Looks.RoomLamp = 1f; RoomLight.Tick(default, default, default, Vector3.up, 0); return; }
            Color z = sky.GetColor("_Zenith").linear, h = sky.GetColor("_Horizon").linear, s = sky.GetColor("_SunColor"); float up = _moods != null ? _moods.LightPower * (_moods.MoonLit ? 0.25f : 1f) : 1f;
            Color a = Hue(z, 0.38f) * 1.06f, b = Hue(h, 0.38f) * 0.93f, g = Hue(new Color(s.r, s.g * 0.86f, s.b * 0.62f), 0.45f * up) * Mathf.Lerp(0.85f, 1.12f, up);
            float rose = (_moods != null ? _moods.Share("dusk") : 0f) * L.duskBlue; a = Color.Lerp(a, new Color(0.72f, 0.92f, 1.24f), rose); b = Color.Lerp(b, new Color(0.96f, 0.93f, 0.98f), rose);
            // Out of doors the flat fill itself is violet, by dusk and by night, and lay over everything as one color. What looks up is turned to where grass stays green in
            // the shade, what stands upright to lilac; by night both to a deep blue, and less of it, so that the moon has a side it lights and one it doesn't.
            float eve = L.sky * (_moods != null ? _moods.Share("dusk") : 0f), late = L.sky * (_moods != null ? _moods.Share("night") : 0f);
            a = Color.Lerp(Color.Lerp(a, new Color(0.74f, 1.20f, 0.92f), eve), new Color(0.84f, 1.28f, 0.80f), late); b = Color.Lerp(Color.Lerp(b, new Color(0.90f, 1.04f, 0.94f), eve), new Color(0.80f, 1.12f, 0.74f), late); g = Color.Lerp(g, new Color(0.84f, 1.04f, 0.78f), late);
            Vector4 V(Color c, float w) => new Vector4(c.r, c.g, c.b, w);
            var cam = Camera.main; float dark = _moods != null ? _moods.Share("night") + 0.6f * _moods.Share("dusk") : 0f;
            Color inSky = Color.Lerp(h, z, 0.3f - 0.18f * (1f - dark)) * L.windowSky, inSun = _sun != null ? _sun.color * _sun.intensity : Color.black; bool moon = _moods != null && _moods.MoonLit; inSun = (moon ? new Color(inSun.r * 0.70f, inSun.g * 0.74f, inSun.b * 0.84f) * (1f / _moonOut) : new Color(inSun.r * 0.95f, inSun.g * 0.74f, inSun.b * 0.52f)) * L.windowSun;
            // the rooms: what is left of the flat fill, how dark their corners are, how strong the sun is in them
            Shader.SetGlobalVector(RmFill, new Vector4(Mathf.Lerp(L.roomFill, L.roomFillNight, Mathf.Clamp01(dark)), L.roomCeiling, L.roomCorners, L.roomFoot)); Shader.SetGlobalVector(RmSun, new Vector4(moon ? L.roomMoon / _moonOut : L.roomSun, L.roomSoft, L.roomSheen, L.lampHold)); Shader.SetGlobalVector(RmShade, Vector4.Lerp(L.roomShade, L.roomShadeNight, dark)); RoomLight.Blind = Mathf.Lerp(L.roomFillBlind / Mathf.Max(0.05f, L.roomFill), 1f, dark);
            Looks.InRoom = _room; Looks.RoomLamp = Mathf.Lerp(1f, Mathf.Lerp(L.roomLampDay, L.roomLampNight, Mathf.Clamp01(dark)), _room);
            RoomLight.Tick(cam != null ? cam.transform.position : default, inSky, inSun, _sun != null ? -_sun.transform.forward : Vector3.up, cam != null ? L.rich.w * _room : 0);
            Shader.SetGlobalVector(DazSky, V(a, L.fillOut * (1f - 0.30f * late))); Shader.SetGlobalVector(DazSide, V(b, Mathf.Lerp(1f, L.fillRoom, RoomLight.Share * Mathf.Clamp01(1f - dark)))); Shader.SetGlobalVector(DazLow, V(g, 0)); Shader.SetGlobalVector(DazRim, V(Color.Lerp(h * 0.34f, new Color(0.10f, 0.15f, 0.24f), late), 0));      // (by night the edges of things have the moon's silver)
        }
        /// <summary>How much stronger the moon is out of doors than the look's own number (rooms were set by that one, and keep it).</summary>
        const float MoonOut = 1.45f; float _moonOut = 1f;

        /// <summary>The soft shade in corners is Unity's own (its settings are not open to scripts: found by name, once).</summary>
        void Corners(Looks.Look L)
        {
            if (!_cornersSought)
            {
                _cornersSought = true; if (Application.isEditor) return;
                if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset asset)
                    foreach (var data in asset.rendererDataList) if (data != null) foreach (var f in data.rendererFeatures) if (f != null && f.GetType().Name == "ScreenSpaceAmbientOcclusion")
                    {
                        const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
                        _corners = f.GetType().GetField("m_Settings", Any)?.GetValue(f); _cornerReach = _corners?.GetType().GetField("Radius", Any); _cornerMuch = _corners?.GetType().GetField("Intensity", Any);
                    }
                if (_cornerReach == null || _cornerMuch == null) { _corners = null; Debug.LogWarning("[Look] the shade in corners stays as it was: its settings were not found"); }
            }
            if (_corners == null) return;
            _cornerReach.SetValue(_corners, L.cornerReach); _cornerMuch.SetValue(_corners, L.corners);
        }

        float _deep, _duskPut, _nightPut; float DuskNow() => _moods != null ? _moods.Share("dusk") : 0f; float NightNow() => _moods != null ? _moods.Share("night") : 0f;
        /// <summary>The picture's own dials. In the deep water round Undertow (World/SeaTown.cs) the look is a softer one: what is dark there is blue-green and not black, and lamps keep their color.</summary>
        void Softened(Looks.Look L)
        {
            _duskPut = DuskNow(); _nightPut = NightNow(); float hour = _duskPut * L.duskRich + _nightPut * L.nightRich;
            float k = _deep = WaterEyes.Deepened, r = _roomPut = _room; float In(float outside, float room) => Mathf.Lerp(outside, room, r); Vector4 To(Vector4 a, float r, float g, float b) => Vector4.Lerp(a, new Vector4(r, g, b, 0), k);
            _adjust.contrast.Override(Mathf.Lerp(In(L.contrast, L.roomContrast), 9f, k)); _adjust.saturation.Override(Mathf.Lerp(In(L.saturation + hour, L.roomSaturation), 24f, k));
            _bloom.intensity.Override(Mathf.Lerp(In(L.bloom, L.roomBloom), 1.0f, k)); _bloom.threshold.Override(Mathf.Lerp(In(L.bloomThreshold, L.roomThreshold), 0.92f, k)); _bloom.scatter.Override(Mathf.Lerp(In(L.bloomScatter, L.roomScatter), 0.66f, k)); _bloom.tint.Override(Color.Lerp(L.bloomTint, Color.white, k));
            if (L.roomRich != null)
            {
                float At(int i) => Mathf.Lerp(In(0.5f, L.roomRich[i]), 0.5f, k); float Slope(int i) { int a = Mathf.Max(0, i - 1), b = Mathf.Min(4, i + 1); return (At(b) - At(a)) / (Looks.Look.RichAt[b] - Looks.Look.RichAt[a]); }
                for (int i = 0; i < 5; i++) _rich.MoveKey(i, new Keyframe(Looks.Look.RichAt[i], At(i), Slope(i), Slope(i)));
            }
            _white.temperature.Override(Mathf.Lerp(L.temperature + L.roomWarmth * r, 0, k)); _white.tint.Override(Mathf.Lerp(L.tint, 0, k));
            _lgg.lift.Override(To(L.lift, 1, 1, 1)); _lgg.gamma.Override(To(L.gamma, 1, 1, 1)); _lgg.gain.Override(To(L.gain, 1, 1, 1));
            _smh.shadows.Override(To(L.shadows, 0.97f, 1.01f, 1.02f)); _smh.midtones.Override(To(L.midtones, 1, 1, 1)); _smh.highlights.Override(To(L.highlights, 1, 1, 1));
        }

        // the eyes adjusting: a little more exposure indoors, eased into over a second or so as you step in or out
        float _eyesAt; bool _inside;
        // in a room or out of doors: over some two seconds, slow at both ends, so that no doorway is a change one sees happen
        float _roomAt, _roomGoes, _room, _roomPut; bool _indoors;
        void Rooms()
        {
            if (Time.unscaledTime > _roomAt) { _roomAt = Time.unscaledTime + 0.25f; var cam = Camera.main; _indoors = cam != null && !Build.Ride.Outside(cam.transform.position); }
            _roomGoes = Mathf.MoveTowards(_roomGoes, _indoors ? 1 : 0, Time.unscaledDeltaTime / 2.2f); _room = Mathf.SmoothStep(0, 1, _roomGoes);
            Shader.SetGlobalVector(RoomId, new Vector4(_room * (1 - WaterEyes.Deepened), Looks.Now.paintedEdge, Looks.Now.paintedLow, 0));
        }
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

        void LateUpdate() { using (Hitches.Took("looks")) After(); }
        void After()
        {
            // the sky of the moment, for glass and water to mirror (the moods, the island and flying all change it)
            if (!Looks.Now.liveSky) return;
            var sky = RenderSettings.skybox;
            if (sky == null || !sky.HasProperty("_Zenith")) return;
            foreach (var (from, to) in SkyColours) Shader.SetGlobalColor(to, sky.GetColor(from));
            Shader.SetGlobalVector(SkySunDir, sky.GetVector("_SunDir"));
            Shader.SetGlobalVector(SkyMore, new Vector4(sky.GetFloat("_SunSize"), sky.GetFloat("_CloudAmount"), sky.GetFloat("_WindowLit"), sky.GetFloat("_Stars")));
            Shades(sky);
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
                Softened(L);
                _vig.intensity.Override(L.vignette); _vig.smoothness.Override(0.45f); _vig.color.Override(Color.black); _vig.center.Override(new Vector2(0.5f, 0.5f)); _vig.rounded.Override(false);
            }

            // ---- the shaders' dials
            Shader.SetGlobalVector(LookId, L.shade);
            Shader.SetGlobalVector(Look2Id, L.surface);
            Shader.SetGlobalVector(CelId, L.cel);
            Shader.SetGlobalVector(InkId, L.ink);
            Shader.SetGlobalVector(Ink2Id, new Vector4(L.inkOneSide ? 1 : 0, 0, 0, 0));
            Shader.SetGlobalFloat(SkyAnimeId, L.skyAnime);
            Shader.SetGlobalVector(RichId, L.rich); Shader.SetGlobalFloat(SkyRichId, L.sky); Corners(L); ReflectionsFeature.Amount = L.gloss;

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
                _sun.intensity = _sunIntensity * WaterEyes.SunShare; _sun.color = _sunColour; _sun.transform.rotation = _sunTurn; _sun.shadowStrength = _sunStrength;
                if (_sunData != null) _sunData.softShadowQuality = _sunSoft;
                return;
            }
            Color c = mood != null && _moods != null && _moods.LightColour.maxColorComponent > 1e-3f ? _moods.LightColour : mood != null ? mood.sunColor : _sunColour;
            c /= Mathf.Max(1e-3f, c.maxColorComponent); c = Color.Lerp(c, Color.white, L.sunWhite); if (_moods != null && !_moods.MoonLit) c = Color.Lerp(c, new Color(1f, 0.83f, 0.56f), DuskNow() * Mathf.Min(1f, L.duskGold * 1.55f)); c.a = 1;      // (a pale gold: an orange one turns every meadow brown)
            bool byMoon = _moods != null && _moods.MoonLit && _moods.Share("night") > 0f; if (byMoon) c = Color.Lerp(c, new Color(0.72f, 0.85f, 1f), 0.8f);
            _sun.color = c; _sun.intensity = (_moods != null ? _moods.SunIn(L) : L.SunIn(null)) * WaterEyes.SunShare * (_moonOut = byMoon ? MoonOut : 1f); _sun.shadowStrength = L.shadowStrength;
            Vector3 to = mood != null && _moods != null ? _moods.LightDir : Vector3.zero;
            // Turned a little at a time (a tenth of a degree, about once a second), not every frame: each turn lays the shadows' grid anew, and with a turn a frame every shadow's edge trembled by a dot.
            if (to.sqrMagnitude > 0.01f && Vector3.Angle(_sun.transform.forward, -to) > 0.1f) _sun.transform.rotation = Quaternion.LookRotation(-to.normalized, Vector3.up);
            if (_sunData != null) _sunData.softShadowQuality = L.soft;
        }
    }
}
