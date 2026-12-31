using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.World
{
    /// <summary>
    /// The land's matter close by (Resources/Land: turf, moss, leaves, pebbles, a cliff's beds, asphalt ...; Art/overhaul/land/matter.py) as two stacks on
    /// the graphics card, for Resources/Shaders/LandMatter.hlsl: colors and height, and relief. Read beside the game, a few pictures at a time, and
    /// copied from card to card, once; nothing runs after that. Until all of them are there, the ground has its colors alone, and then they come up softly.
    /// </summary>
    public sealed class LandSkin : MonoBehaviour
    {
        const int Count = 18; static Texture2DArray _a, _b; static LandSkin _me;
        static readonly int A = Shader.PropertyToID("_TgLandA"), B = Shader.PropertyToID("_TgLandB"), There = Shader.PropertyToID("_TgLand");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] static void Begin()
        {
            Shader.SetGlobalVector(There, Vector4.zero); if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || Net.NetGame.Headless) return;
            if (_a != null && _b != null) { Give(1); return; }
            if (_me != null) return; var g = new GameObject("LandSkin") { hideFlags = HideFlags.HideInHierarchy }; DontDestroyOnLoad(g); _me = g.AddComponent<LandSkin>();
        }
        static void Give(float much) { Shader.SetGlobalTexture(A, _a); Shader.SetGlobalTexture(B, _b); Shader.SetGlobalVector(There, new Vector4(much, 0, 0, 0)); }

        IEnumerator Start()
        {
            Texture2DArray a = null, b = null; bool good = true;
            for (int i = 0; i < Count && good; i++)
            {
                var qa = Resources.LoadAsync<Texture2D>($"Land/{i:00}_a"); var qb = Resources.LoadAsync<Texture2D>($"Land/{i:00}_b"); yield return qa; yield return qb;
                good = Into(ref a, qa.asset as Texture2D, i, true) && Into(ref b, qb.asset as Texture2D, i, false);
            }
            if (good)
            {
                _a = a; _b = b; for (float t = 0; t < 1; t += Mathf.Min(Time.unscaledDeltaTime, 0.05f) / 3) { Give(Mathf.SmoothStep(0, 1, t)); yield return null; }      // (it comes up over three seconds, mostly while the picture of loading is still there: nothing springs up)
                Give(1);
            }
            else { Debug.LogWarning("[LandSkin] the land's pictures are not all there, or not all alike: the ground has its colors alone"); if (a != null) Destroy(a); if (b != null) Destroy(b); }
            _me = null; Destroy(gameObject);
        }
        static bool Into(ref Texture2DArray all, Texture2D one, int at, bool color)
        {
            if (one == null) return false;
            if (all == null)
            {
                all = new Texture2DArray(one.width, one.height, Count, one.format, one.mipmapCount, !color) { name = color ? "land colors" : "land relief", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8, hideFlags = HideFlags.HideAndDontSave };
                all.Apply(false, true);
            }
            bool same = one.width == all.width && one.height == all.height && one.format == all.format && one.mipmapCount == all.mipmapCount; if (same) Graphics.CopyTexture(one, 0, all, at); Resources.UnloadAsset(one); return same;
        }
    }
}
