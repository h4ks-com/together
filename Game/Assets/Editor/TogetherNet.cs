// Together: puts the multiplayer session into the apartment scene and rebuilds the game, without re-baking lighting.
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class TogetherNet
{
    public static void AddToScene()
    {
        // components whose scripts moved leave dead links behind: clear them and attach the jackets again
        foreach (var go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            GameObjectUtility.RemoveMonoBehavioursWithMissingScript(go);
        TogetherWardrobe.Build();
        TogetherAiNav.Bake();      // the AI companion's map of the house
        // closed doors are solid: before this you could walk straight through the front door and fall out of the flat
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!(t.name.EndsWith("_Leaf") || t.name.StartsWith("Balcony_DoorLeaf") || t.name.StartsWith("Wardrobe_Door") || t.name.StartsWith("Fridge_Door") || t.name.StartsWith("ShoeCabinet_Door"))) continue;
            if (t.GetComponent<MeshRenderer>() == null || t.GetComponent<Collider>() != null) continue;
            var box = t.gameObject.AddComponent<BoxCollider>();
            var b = t.GetComponent<MeshRenderer>().bounds;
            box.center = t.InverseTransformPoint(b.center);
            var size = t.InverseTransformVector(b.size);
            box.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
        }
        TogetherFixes.Apply();
        var walker = Object.FindFirstObjectByType<Together.Player.FirstPersonController>();
        if (walker != null) { walker.walkSpeed = 2.0f; walker.runSpeed = 4.2f; }      // match the walk and jog animations
        TogetherCatalogue.GroupFurniture();
        // build mode reads the floors and the catalogue while the game runs
        System.IO.Directory.CreateDirectory("Assets/Resources");
        System.IO.File.Copy("Assets/Art/Apartment/house.json", "Assets/Resources/house.json", true);
        if (System.IO.File.Exists("Assets/Art/Catalogue/catalogue.json")) System.IO.File.Copy("Assets/Art/Catalogue/catalogue.json", "Assets/Resources/catalogue.json", true);
        AssetDatabase.Refresh();
        TogetherCatalogue.PlaceRadios();
        TogetherFitted.Swap();          // the solid cupboards give way to ones that open
        TogetherAtmosphere.Build();
        // the TV's screen plays what is cast to it
        foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (r.name != "TV_Screen") continue;
            var screen = r.GetComponent<Together.Media.TvScreen>() ?? r.gameObject.AddComponent<Together.Media.TvScreen>();
            var idle = GameObject.Find("TV_IdleScreen");
            screen.idle = idle;
            var body = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(x => x.name == "TV_Body");
            screen.body = body;
            // lay the picture across the screen now (the built game can't read the model's mesh to do it)
            var mf = r.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null && !mf.sharedMesh.name.EndsWith("_screen"))
            {
                var m = Together.Media.TvScreen.ScreenMesh(mf.sharedMesh, r.transform, r.bounds, body);
                System.IO.Directory.CreateDirectory("Assets/Art/Generated");
                AssetDatabase.DeleteAsset("Assets/Art/Generated/TV_Screen_screen.asset");
                AssetDatabase.CreateAsset(m, "Assets/Art/Generated/TV_Screen_screen.asset");
                mf.sharedMesh = m;
            }
            r.gameObject.isStatic = false;
            Debug.Log($"[Together] TV screen ready at {r.bounds.center} (home screen {(idle != null ? "found" : "missing")})");
        }
        if (Object.FindFirstObjectByType<Together.Net.NetGame>() == null)
            new GameObject("NetGame").AddComponent<Together.Net.NetGame>();
        UseInkFeature();
        AssetDatabase.SaveAssets();
        PlayerSettings.runInBackground = true;      // a player whose window is not in front must still send and receive
        PlayerSettings.visibleInBackground = true;
        IncludeShaders("VRM10/Universal Render Pipeline/MToon10", "VRM10/MToon10", "UniGLTF/UniUnlit", "Universal Render Pipeline/Unlit", "Sprites/Default");
    }

    /// <summary>Swaps the stock full-screen pass for our own outline pass, which is hidden behind avatars.</summary>
    public static void UseInkFeature()
    {
        var data = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.UniversalRendererData>("Assets/Settings/Together__Renderer.asset");
        if (data == null) return;
        Material mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/_InkOutline.mat");
        bool have = false;
        foreach (var feat in data.rendererFeatures)
        {
            if (feat is UnityEngine.Rendering.Universal.FullScreenPassRendererFeature old) { old.SetActive(false); EditorUtility.SetDirty(old); }
            if (feat is Together.World.InkOutlineFeature mine) { mine.material = mat; mine.SetActive(true); EditorUtility.SetDirty(mine); have = true; }
        }
        if (!have)
        {
            var ink = ScriptableObject.CreateInstance<Together.World.InkOutlineFeature>();
            ink.name = "TogetherInk";
            ink.material = mat;
            AssetDatabase.AddObjectToAsset(ink, data);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(ink, out _, out long localId);
            var so = new SerializedObject(data);
            var list = so.FindProperty("m_RendererFeatures");
            var map = so.FindProperty("m_RendererFeatureMap");
            list.arraySize++;
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = ink;
            map.arraySize++;
            map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        EditorUtility.SetDirty(data);
    }

    /// <summary>Avatars are loaded while the game runs, so their shaders must be shipped even though no scene uses them.</summary>
    static void IncludeShaders(params string[] names)
    {
        var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]);
        var list = settings.FindProperty("m_AlwaysIncludedShaders");
        foreach (var n in names)
        {
            var shader = Shader.Find(n);
            if (shader == null) { Debug.LogWarning("[Together] shader not found: " + n); continue; }
            bool have = false;
            for (int i = 0; i < list.arraySize; i++) have |= list.GetArrayElementAtIndex(i).objectReferenceValue == shader;
            if (have) continue;
            list.arraySize++;
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = shader;
        }
        settings.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>Batch entry: as InstallAndBuild, then the Mac version too.</summary>
    public static void InstallAndBuildBoth()
    {
        InstallAndBuild();
        try
        {
            TogetherExtras.BuildMac();
            Debug.Log("[Together] mac build finished OK");
        }
        catch (System.Exception e)
        {
            Debug.LogError("[Together] mac build FAILED: " + e);
            EditorApplication.Exit(1);
        }
    }

    /// <summary>Batch entry (CI): as InstallAndBuild, but only the two Mac apps. CI builds each platform on its own
    /// runner, whose Unity has only that platform's build support.</summary>
    public static void InstallAndBuildMac()
    {
        try
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Apartment.unity");
            AddToScene();
            EditorSceneManager.MarkAllScenesDirty();
            EditorSceneManager.SaveOpenScenes();
            TogetherExtras.BuildMac();
            Debug.Log("[Together] mac build finished OK");
        }
        catch (System.Exception e)
        {
            Debug.LogError("[Together] mac build FAILED: " + e);
            EditorApplication.Exit(1);
        }
    }

    /// <summary>Batch entry (CI): as InstallAndBuild, but the Linux version (Build_Linux/Together), on its own runner like
    /// the Mac one. Needs tools/fetch_linux.sh to have been run (ffmpeg, Node and Whisper for Linux).</summary>
    public static void InstallAndBuildLinux()
    {
        try
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Apartment.unity");
            AddToScene();
            EditorSceneManager.MarkAllScenesDirty();
            EditorSceneManager.SaveOpenScenes();
            TogetherExtras.BuildLinux();      // stops Unity with code 1 itself if it fails
            Debug.Log("[Together] linux build finished OK");
        }
        catch (System.Exception e)
        {
            Debug.LogError("[Together] linux build FAILED: " + e);
            EditorApplication.Exit(1);
        }
    }

    /// <summary>Batch entry: open the baked scene, add what is missing, save, build the player.</summary>
    public static void InstallAndBuild()
    {
        try
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Apartment.unity");
            AddToScene();
            EditorSceneManager.MarkAllScenesDirty();
            EditorSceneManager.SaveOpenScenes();
            TogetherExtras.BuildGame();
            Debug.Log("[Together] net build finished OK");
        }
        catch (System.Exception e)
        {
            Debug.LogError("[Together] net build FAILED: " + e);
            EditorApplication.Exit(1);
        }
    }
}
