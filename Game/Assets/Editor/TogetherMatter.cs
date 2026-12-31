using System.IO;
using System.Linq;
using Together.Build;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Tells every painted material of the game what it is made of (Scripts/Build/Matters.cs reads it off the name), and brings in the drawn
/// matters (Resources/Matter) as they have to be. Runs by itself before every build, only when there are new materials or new rules;
/// by hand: menu Together / What things are made of, or -executeMethod TogetherMatter.All
/// </summary>
public class TogetherMatter : IPreprocessBuildWithReport
{
    const string Maps = "Assets/Resources/Matter/", Note = "Library/TogetherMatter.txt";
    static readonly string[] Where = { "Assets/Art/Materials", "Assets/Art/Catalogue/Materials" };

    public int callbackOrder => -50;
    public void OnPreprocessBuild(BuildReport report) => Sweep(false);
    [MenuItem("Together/What things are made of")] public static void Again() => Sweep(true);
    public static void All()
    {
        try { Sweep(true); Debug.Log("[Matter] finished OK"); if (Application.isBatchMode) EditorApplication.Exit(0); }
        catch (System.Exception e) { Debug.LogError("[Matter] FAILED: " + e); if (Application.isBatchMode) EditorApplication.Exit(1); }
    }

    static void Sweep(bool all)
    {
        Drawn();
        var files = Where.Where(Directory.Exists).SelectMany(d => Directory.GetFiles(d, "*.mat")).Select(f => f.Replace('\\', '/')).OrderBy(f => f, System.StringComparer.Ordinal).ToList();
        uint h = 2166136261; foreach (var f in files) foreach (char c in f) h = (h ^ c) * 16777619; string now = $"{Matters.Version} {files.Count} {h}";
        if (!all && File.Exists(Note) && File.ReadAllText(Note) == now) return;
        int changed = 0, unknown = 0, painted = 0; var clock = System.Diagnostics.Stopwatch.StartNew(); AssetDatabase.StartAssetEditing();
        try
        {
            foreach (var f in files)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(f); if (m == null || m.shader == null || m.shader.name != "Together/Painted") continue; painted++;
                if (Matters.Of(m.name).id == 0) unknown++; if (Matters.Say(m)) { EditorUtility.SetDirty(m); changed++; }
            }
        }
        finally { AssetDatabase.StopAssetEditing(); }
        AssetDatabase.SaveAssets(); File.WriteAllText(Note, now);
        Debug.Log($"[Matter] {painted} painted materials, {changed} told what they are made of, {unknown} left as they are, {clock.ElapsedMilliseconds / 1000f:0.0} s");
    }

    // ------------------------------------------------------------------ the drawn matters: numbers, not colors; every size kept; all alike, so that they stack

    // (told to each of the sixteen, not by a hook on every import: that would bring in every picture of the game anew)
    static void Drawn()
    {
        if (!Directory.Exists(Maps)) { Debug.LogWarning("[Matter] no " + Maps + ": things stay plain"); return; } int n = 0;
        foreach (var f in Directory.GetFiles(Maps, "*.png").Select(f => f.Replace('\\', '/')).OrderBy(f => f, System.StringComparer.Ordinal))
        {
            var t = AssetImporter.GetAtPath(f) as TextureImporter; if (t == null) { AssetDatabase.ImportAsset(f); t = AssetImporter.GetAtPath(f) as TextureImporter; } if (t == null) { Debug.LogError("[Matter] can't bring in " + f); continue; }
            if (t.userData == Told) continue; Set(t); t.userData = Told; t.SaveAndReimport(); n++;
        }
        if (n > 0) Debug.Log($"[Matter] {n} drawn matters brought in");
    }
    const string Told = "matter 1";

    static void Set(TextureImporter t)
    {
        t.textureType = TextureImporterType.Default; t.sRGBTexture = false; t.alphaSource = TextureImporterAlphaSource.FromInput; t.alphaIsTransparency = false; t.npotScale = TextureImporterNPOTScale.None;
        t.mipmapEnabled = true; t.mipmapFilter = TextureImporterMipFilter.BoxFilter; t.streamingMipmaps = false; t.ignoreMipmapLimit = true; t.isReadable = false;
        t.wrapMode = TextureWrapMode.Repeat; t.filterMode = FilterMode.Trilinear; t.anisoLevel = 8; t.maxTextureSize = 1024;
        var p = t.GetPlatformTextureSettings("Standalone"); p.overridden = true; p.maxTextureSize = 1024; p.format = TextureImporterFormat.BC7; p.textureCompression = TextureImporterCompression.CompressedHQ; t.SetPlatformTextureSettings(p);
    }
}
