using UnityEngine;

namespace Together.Avatars
{
    /// <summary>
    /// How light falls on people. Their faces, colors and clothes are as whoever made them meant them; only the light is
    /// kinder: the step from light to shade is a soft one, the light of the place reaches every side of a face alike, and
    /// along the outline of hair and shoulders lies a faint edge of whatever light there is (gold at dusk, blue by the moon).
    /// What the maker set themselves (an edge light, an outline's color) is left alone.
    /// </summary>
    public static class AvatarLight
    {
        static readonly int Toony = Shader.PropertyToID("_ShadingToonyFactor"), Even = Shader.PropertyToID("_GiEqualization"), Rim = Shader.PropertyToID("_RimColor"), RimPower = Shader.PropertyToID("_RimFresnelPower"),
            RimLift = Shader.PropertyToID("_RimLift"), RimMix = Shader.PropertyToID("_RimLightingMix"), Matcap = Shader.PropertyToID("_MatcapColor"), Alpha = Shader.PropertyToID("_AlphaMode"), Line = Shader.PropertyToID("_OutlineColor");

        public static void Soften(GameObject body)
        {
            if (body == null) return;
            foreach (var r in body.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null || !m.HasProperty(Toony) || !m.HasProperty(Even)) continue;
                    m.SetFloat(Even, Mathf.Max(m.GetFloat(Even), 0.9f)); m.SetFloat(Toony, Mathf.Min(m.GetFloat(Toony), 0.82f));
                    if (m.HasProperty(Line) && m.GetColor(Line).maxColorComponent < 0.03f) m.SetColor(Line, new Color(0.24f, 0.07f, 0.12f, 1));      // (a black line is a hard one on skin: a very dark wine color instead)
                    // eyes, brows, lashes and mouths have no edge of light, nor has anything see-through
                    string n = m.name.ToLowerInvariant(); if (m.GetInt(Alpha) == 2 || n.Contains("eye") || n.Contains("brow") || n.Contains("lash") || n.Contains("mouth") || n.Contains("iris")) continue;
                    if (m.GetColor(Rim).maxColorComponent > 0.02f || m.GetColor(Matcap).maxColorComponent > 0.02f) continue;
                    bool hair = n.Contains("hair"); m.SetColor(Rim, hair ? new Color(0.34f, 0.31f, 0.30f, 1) : new Color(0.24f, 0.21f, 0.20f, 1)); m.SetFloat(RimPower, hair ? 3.5f : 4.5f); m.SetFloat(RimLift, 0); m.SetFloat(RimMix, 1);
                }
        }
    }
}
