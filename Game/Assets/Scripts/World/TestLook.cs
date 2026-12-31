using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.World
{
    /// <summary>For tests that run with the picture card: -tg-look [folder] keeps what the player's camera sees at the moments a test names. Without it: nothing.</summary>
    public static class TestLook
    {
        static readonly string To = ((Func<string>)(() => { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-tg-look"); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }))();
        public static bool On => To != null && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;

        /// <summary>before: run right before the picture (who else moves the camera has done so by then).</summary>
        public static IEnumerator Take(string name, Action before = null)
        {
            if (!On) yield break; yield return new WaitForSeconds(0.8f); yield return new WaitForEndOfFrame(); var cam = Camera.main; if (cam == null) yield break;
            var rt = new RenderTexture(1600, 900, 24) { antiAliasing = 4 }; before?.Invoke(); cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt; var tx = new Texture2D(1600, 900, TextureFormat.RGB24, false); tx.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); tx.Apply(); RenderTexture.active = null; cam.targetTexture = null;
            Directory.CreateDirectory(To); File.WriteAllBytes(Path.Combine(To, name + ".jpg"), tx.EncodeToJPG(90)); UnityEngine.Object.Destroy(tx); UnityEngine.Object.Destroy(rt); Debug.Log($"[TestLook] {name}");
        }
    }
}
