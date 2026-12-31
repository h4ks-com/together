using UnityEditor;
using UnityEngine;

/// <summary>How the ships' models and pictures come in (Resources/Ships, made by Art/ships/ship.py and parts.py): nodes kept as they are named, meshes readable where the game
/// moves their points (sails, flags), pictures that repeat and stay calm at a distance.</summary>
public class TogetherShipImport : AssetPostprocessor
{
    bool Mine => assetPath.Contains("Resources/Ships/");
    void OnPreprocessModel()
    {
        if (!Mine) return; var m = (ModelImporter)assetImporter;
        m.preserveHierarchy = true;      // (a cannon's file has one node at its top: "carriage" must not melt into the file's own name)
        m.isReadable = assetPath.EndsWith("/galleon.fbx") || assetPath.EndsWith("/brig.fbx") || m.isReadable; m.importCameras = m.importLights = m.importBlendShapes = m.importVisibility = false; m.animationType = ModelImporterAnimationType.None; m.importAnimation = false; m.addCollider = false;
        m.importNormals = ModelImporterNormals.Import; m.importTangents = ModelImporterTangents.None; m.meshCompression = ModelImporterMeshCompression.Off;
    }
    /// <summary>The files say their front is -z, so they come in turned half round (at the root, or at every node right under it); everything here is built with +z ahead, so
    /// that turn is taken back wherever it was put.</summary>
    void OnPostprocessModel(GameObject g)
    {
        if (!Mine) return; var half = Quaternion.Euler(0, 180, 0); var t = g.transform; var was = t.localRotation; bool atRoot = Quaternion.Angle(was, half) < 1; t.localRotation = Quaternion.identity;
        if (!atRoot) foreach (Transform c in t) { c.localPosition = half * c.localPosition; c.localRotation = half * c.localRotation; }
        var lid = t.Find("lid_gun_s01") ?? t.Find("lid_main_s01"); Debug.Log($"[ShipImport] {assetPath}: root was {was.eulerAngles}, turned back at the {(atRoot ? "root" : "nodes")}{(lid != null ? $"; the first starboard lid is now at {lid.localPosition}, turned {lid.localEulerAngles}" : "")}");
    }
    public override uint GetVersion() => 3;
    void OnPreprocessTexture()
    {
        if (!Mine || !assetPath.Contains("/tex/")) return; var t = (TextureImporter)assetImporter;
        t.wrapMode = TextureWrapMode.Repeat; t.mipmapEnabled = true; t.streamingMipmaps = false; t.filterMode = FilterMode.Trilinear; t.anisoLevel = 8; t.sRGBTexture = true;
    }
}
