using UnityEditor;

/// <summary>The walls of the railway's cutting are cut off along the ground when the game puts them up (World/DeepCross.cs): their meshes have to be readable there.</summary>
public class TogetherRailImport : AssetPostprocessor
{
    void OnPreprocessModel()
    {
        if (assetPath.Contains("Resources/Trains/great_cutting.") || assetPath.Contains("Resources/Trains/great_cutting_mid.") || assetPath.Contains("Resources/Trains/sgl_cutting.") || assetPath.Contains("Resources/Trains/sgl_cutting_mid.")) ((ModelImporter)assetImporter).isReadable = true;
    }
}
