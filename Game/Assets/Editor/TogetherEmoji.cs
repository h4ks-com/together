using UnityEditor;
using UnityEngine;

/// <summary>The emoji sheet keeps its full size (the importer would otherwise halve it) and stays sharp when small.</summary>
public class TogetherEmoji : AssetPostprocessor
{
    public override uint GetVersion() => 2;

    void OnPreprocessTexture()
    {
        if (!assetPath.EndsWith("Resources/Emoji/emoji_sheet.png")) return;
        var t = (TextureImporter)assetImporter;
        t.maxTextureSize = 4096;
        t.npotScale = TextureImporterNPOTScale.None;
        t.mipmapEnabled = true;
        t.alphaIsTransparency = true;
        t.wrapMode = TextureWrapMode.Clamp;
        t.filterMode = FilterMode.Trilinear;
        t.textureCompression = TextureImporterCompression.CompressedHQ;
        t.sRGBTexture = true;
    }
}
