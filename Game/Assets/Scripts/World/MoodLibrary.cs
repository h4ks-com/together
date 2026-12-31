using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.World
{
    /// <summary>One time-of-day / mood: its baked lighting plus every colour that changes with it.</summary>
    [Serializable]
    public class Mood
    {
        public string name;
        public Color ambient;
        public float exposure;
        public Texture2D[] lightmaps;
        public SphericalHarmonicsL2[] probes;

        [ColorUsage(false, true)] public Color lampEmission;
        [ColorUsage(false, true)] public Color fairyEmission;
        [ColorUsage(false, true)] public Color windowEmission;
        [ColorUsage(false, true)] public Color screenEmission;
        [ColorUsage(false, true)] public Color tvEmission;
        [ColorUsage(false, true)] public Color clothLight;
        [ColorUsage(false, true)] public Color flatLight;      // reaches every surface, shadowed or not, so nothing goes black

        /// <summary>The fill in a room of an evening: the violet of dusk and the blue of night are out of doors, and in the lamps' light
        /// a room keeps a quiet, rosier dusk and a softer night (by day, and in the eerie look, it is the mood's own).</summary>
        public Color RoomFill => _mixed ? _roomFill : name == "night" ? NightIn : name == "dusk" ? DuskIn : flatLight;
        [NonSerialized] bool _mixed; [NonSerialized] Color _roomFill; static readonly Color NightIn = Lit(0x6F, 0x74, 0xA0, 0.38f), DuskIn = Lit(0xA0, 0x7C, 0x98, 0.5f);
        static Color Lit(int r, int g, int b, float k) { var c = new Color(r / 255f, g / 255f, b / 255f).linear * k; c.a = 1; return c; }

        public Color zenith, horizon, ground, cloudColor, cloudShade, cityNear, cityFar;
        [ColorUsage(false, true)] public Color sunColor;
        public Vector3 sunDir;
        public float cloudAmount, windowLit, stars;

        /// <summary>This look made of so much of each of three others (day and night's clock: DayCycle). Its baked
        /// light is not mixed: that stays whichever look there is most of.</summary>
        public void Mix(Mood a, float wa, Mood b, float wb, Mood c, float wc)
        {
            Color C(Color x, Color y, Color z) => x * wa + y * wb + z * wc;
            float F(float x, float y, float z) => x * wa + y * wb + z * wc;
            ambient = C(a.ambient, b.ambient, c.ambient); exposure = F(a.exposure, b.exposure, c.exposure);
            lampEmission = C(a.lampEmission, b.lampEmission, c.lampEmission); fairyEmission = C(a.fairyEmission, b.fairyEmission, c.fairyEmission);
            windowEmission = C(a.windowEmission, b.windowEmission, c.windowEmission); screenEmission = C(a.screenEmission, b.screenEmission, c.screenEmission);
            tvEmission = C(a.tvEmission, b.tvEmission, c.tvEmission); clothLight = C(a.clothLight, b.clothLight, c.clothLight); flatLight = C(a.flatLight, b.flatLight, c.flatLight);
            zenith = C(a.zenith, b.zenith, c.zenith); horizon = C(a.horizon, b.horizon, c.horizon); ground = C(a.ground, b.ground, c.ground);
            cloudColor = C(a.cloudColor, b.cloudColor, c.cloudColor); cloudShade = C(a.cloudShade, b.cloudShade, c.cloudShade);
            cityNear = C(a.cityNear, b.cityNear, c.cityNear); cityFar = C(a.cityFar, b.cityFar, c.cityFar);
            cloudAmount = F(a.cloudAmount, b.cloudAmount, c.cloudAmount); windowLit = F(a.windowLit, b.windowLit, c.windowLit); stars = F(a.stars, b.stars, c.stars);
            _mixed = true; _roomFill = C(a.RoomFill, b.RoomFill, c.RoomFill);
            ambient.a = zenith.a = horizon.a = ground.a = 1f;
        }
    }

    public class MoodLibrary : ScriptableObject
    {
        public Mood[] moods;
        public Material[] lampMaterials;
        public Material[] fairyMaterials;
        public Material[] windowMaterials;
        public Material[] screenMaterials;
        public Material[] tvMaterials;
        public Material sky;

        public Mood Find(string name)
        {
            foreach (var m in moods)
                if (m.name == name) return m;
            return null;
        }

        /// <summary>Everything except the lightmaps and exposure, which the controller fades separately.</summary>
        public void ApplyColours(Mood m)
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Looks.Fill(m.ambient) * WaterEyes.Shade;      // (through the look on this computer: Painted leaves it as it is)
            Shader.SetGlobalColor("_TgClothLight", m.clothLight);
            Shader.SetGlobalColor("_TgAmbient", Looks.Fill(m.flatLight) * WaterEyes.Shade);
            Shader.SetGlobalColor("_TgRoomFill", Looks.Fill(m.RoomFill) * WaterEyes.Shade);
            foreach (var x in lampMaterials) x.SetColor("_EmissionColor", m.lampEmission);
            foreach (var x in fairyMaterials) x.SetColor("_EmissionColor", m.fairyEmission);
            foreach (var x in windowMaterials) x.SetColor("_EmissionColor", m.windowEmission);
            foreach (var x in screenMaterials) x.SetColor("_EmissionColor", m.screenEmission);
            if (tvMaterials != null) foreach (var x in tvMaterials) x.SetColor("_EmissionColor", m.tvEmission);
            if (sky == null) return;
            sky.SetColor("_Zenith", m.zenith);
            sky.SetColor("_Horizon", m.horizon);
            sky.SetColor("_Ground", m.ground);
            sky.SetColor("_CloudColor", m.cloudColor);
            sky.SetColor("_CloudShade", m.cloudShade);
            sky.SetColor("_CityNear", m.cityNear);
            sky.SetColor("_CityFar", m.cityFar);
            sky.SetColor("_SunColor", m.sunColor);
            sky.SetVector("_SunDir", m.sunDir);
            sky.SetFloat("_CloudAmount", m.cloudAmount);
            sky.SetFloat("_WindowLit", m.windowLit);
            sky.SetFloat("_Stars", m.stars);
        }
    }
}
