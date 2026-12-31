using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Single things of the house's own model, made again finer: the lampshades (seams, an opening, a bulb's light in them), the beanbag, and pictures whose
/// hills no longer run out past their edge. They come in a model of their own (Assets/Art/Remade/House_Remade.fbx, made by Art/overhaul/matter/models/soft.py)
/// under the same names, and are hung on the very objects that stand in the scene: same place, same size, same collider, same everything else. A mesh that
/// isn't as big as the one it stands in for is refused. Safe to run again.
/// </summary>
public static class TogetherRemade
{
    const string Model = "Assets/Art/Remade/House_Remade.fbx", House = "Assets/Art/Apartment/Apartment.fbx", Mats = "Assets/Art/Materials/";
    // (what it is called, the paint whose light is laid on by its points; a flat picture may be smaller than it was: what ran out past its edge is gone)
    static readonly (string name, string lit, bool flat)[] Plan =
    {
        ("Beanbag", null, false), ("Bedroom_Pendant_1_Shade", "lamp_shade_pink", false), ("Bedroom_Pendant_2_Shade", "lamp_shade_pink", false), ("CeilingLamp_Living_Shade", "lamp_shade", false),
        ("Poster_5", null, true), ("Art_E1", null, true), ("Art_N1", null, true), ("PC_Wallpaper", null, true),
    };

    /// <summary>Brings the models in: the remade things, and the house's own once more, so that its furniture has its shade painted on (TogetherPieces). Before a scene is opened.</summary>
    public static void Prepare()
    {
        if (AssetImporter.GetAtPath(Model) is ModelImporter m)
        {
            m.isReadable = true; m.generateSecondaryUV = false; m.importCameras = m.importLights = m.importAnimation = false; m.animationType = ModelImporterAnimationType.None; m.materialImportMode = ModelImporterMaterialImportMode.None; m.SaveAndReimport();
        }
        else Debug.LogError("[Together] remade: no " + Model);
        AssetDatabase.ImportAsset(House, ImportAssetOptions.ForceUpdate);
    }

    /// <summary>In the scene that is open.</summary>
    public static void Swap()
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(Model); var made = model == null ? new MeshFilter[0] : model.GetComponentsInChildren<MeshFilter>(true); if (made.Length == 0) { Debug.LogError("[Together] remade: nothing in " + Model); return; }
        var all = Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None); int n = 0;
        foreach (var (name, lit, flat) in Plan)
        {
            var mesh = made.FirstOrDefault(x => x.name == name)?.sharedMesh; var there = all.Where(x => x.name == name && x.sharedMesh != null).ToArray();
            if (mesh == null || there.Length == 0) { Debug.LogError($"[Together] remade: {name} is not in the {(mesh == null ? "model" : "house")}"); continue; }
            foreach (var f in there)
            {
                Bounds a = f.sharedMesh.bounds, b = mesh.bounds; Vector3 lo = b.min - a.min, hi = a.max - b.max; float past = -Mathf.Min(lo.x, lo.y, lo.z, hi.x, hi.y, hi.z), less = Mathf.Max(lo.x, lo.y, lo.z, hi.x, hi.y, hi.z);
                var r = f.GetComponent<MeshRenderer>(); if (past > 0.004f || less > (flat ? 0.2f : 0.004f) || r == null || r.sharedMaterials.Length != mesh.subMeshCount)
                { Debug.LogError($"[Together] remade: {name} does not fit and is left as it was: {a} and {b}, {(r == null ? 0 : r.sharedMaterials.Length)} paints and {mesh.subMeshCount}"); continue; }
                f.sharedMesh = mesh; if (lit != null) { var paint = Lit(lit); if (paint != null) r.sharedMaterials = new[] { paint }; }
                EditorUtility.SetDirty(f); EditorUtility.SetDirty(r); n++;
            }
        }
        Debug.Log($"[Together] remade: {n} of {Plan.Length} things of the house made finer");
    }

    /// <summary>The shade's own paint, but its color and its glow come from its points: bright round the bulb, deeper in its folds. The hour lights it with the other lamps.</summary>
    static Material Lit(string of)
    {
        string path = Mats + of + "_lit.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            var from = AssetDatabase.LoadAssetAtPath<Material>(Mats + of + ".mat"); if (from == null) { Debug.LogError("[Together] remade: no paint " + of); return null; }
            m = new Material(from) { name = of + "_lit" }; m.SetFloat("_VertexPaint", 1); AssetDatabase.CreateAsset(m, path);
        }
        foreach (var id in AssetDatabase.FindAssets("t:MoodLibrary"))
        {
            var lib = AssetDatabase.LoadAssetAtPath<Together.World.MoodLibrary>(AssetDatabase.GUIDToAssetPath(id)); if (lib == null || lib.lampMaterials != null && lib.lampMaterials.Contains(m)) continue;
            lib.lampMaterials = (lib.lampMaterials ?? new Material[0]).Append(m).ToArray(); EditorUtility.SetDirty(lib);
        }
        return m;
    }
}
