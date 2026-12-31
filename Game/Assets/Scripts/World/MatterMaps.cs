using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.World
{
    /// <summary>
    /// The sixteen drawn matters (Resources/Matter: grain, thread, glaze ...; Art/overhaul/matter/make_maps.py) as one stack on the graphics
    /// card, for Shaders/Matter.hlsl. Put there once, before the first scene; copied from card to card, so nothing is worked out here.
    /// Without them everything is as plain as it was.
    /// </summary>
    public static class MatterMaps
    {
        const int Count = 16;
        static Texture2DArray _all; static bool _on = true;
        static readonly int Map = Shader.PropertyToID("_TgMatter"), Here = Shader.PropertyToID("_TgMatterOn");

        /// <summary>Off: things as they were before (to look at both).</summary>
        public static bool On { get => _on; set { _on = value; Shader.SetGlobalFloat(Here, _on && _all != null ? 1 : 0); } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] static void Begin() { _on = true; Put(); }
#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod] static void InEditor() => UnityEditor.EditorApplication.delayCall += Put;
#endif

        public static void Put()
        {
            if (_all == null && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
            {
                var one = Resources.LoadAll<Texture2D>("Matter").OrderBy(t => t.name, System.StringComparer.Ordinal).ToArray();
                if (one.Length != Count || one.Any(t => t.width != one[0].width || t.height != one[0].height || t.format != one[0].format || t.mipmapCount != one[0].mipmapCount))
                    Debug.LogWarning($"[Matter] {one.Length} pictures of {Count}, or not all alike ({string.Join(", ", one.Select(t => t.name + " " + t.width + " " + t.format))}): things stay plain");
                else
                {
                    _all = new Texture2DArray(one[0].width, one[0].height, Count, one[0].format, one[0].mipmapCount, true) { name = "matters", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8, hideFlags = HideFlags.HideAndDontSave };
                    _all.Apply(false, true); for (int i = 0; i < Count; i++) Graphics.CopyTexture(one[i], 0, _all, i);
                    foreach (var t in one) Resources.UnloadAsset(t);
                }
            }
            if (_all != null) Shader.SetGlobalTexture(Map, _all); On = _on;
        }
    }
}
