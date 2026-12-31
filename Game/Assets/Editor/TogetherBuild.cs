// Together: builds the apartment scene from the Blender export, sets up the render pipeline and look,
// bakes lighting and takes review screenshots. Run from the menu (Together/...) or in batch mode.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class TogetherBuild
{
    const string ArtDir = "Assets/Art/Apartment";
    const string MatDir = "Assets/Art/Materials";
    const string SettingsDir = "Assets/Settings";
    public const string ScenePath = "Assets/Scenes/Apartment.unity";

    // Blender (x east, y north, z up) -> Unity
    public static Vector3 B(float x, float y, float z) => new Vector3(-x, z, -y);

    static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString(hex, out var c);
        return c;
    }

    // ------------------------------------------------------------------ entry points

    public static void Batch()
    {
        try
        {
            SetupPipeline();
            BuildScene();
            TogetherNet.AddToScene();          // doors, door colliders, chair and cushion fixes, the session: before baking
            TogetherMoods.BakeAll();
            TogetherExtras.BuildGame();
            Debug.Log("[Together] Batch finished OK");
        }
        catch (Exception e)
        {
            Debug.LogError("[Together] Batch FAILED: " + e);
            EditorApplication.Exit(1);
        }
    }

    /// <summary>Only writes the game, from the house and lighting already saved: for changes to code and web pages,
    /// a few minutes instead of the 40 or so a full Batch takes (which rebuilds the house and redoes all the lighting).</summary>
    public static void Quick()
    {
        try
        {
            // build mode's list of things: new catalogue items show up without rebuilding the house
            if (System.IO.File.Exists("Assets/Art/Catalogue/catalogue.json"))
            {
                System.IO.File.Copy("Assets/Art/Catalogue/catalogue.json", "Assets/Resources/catalogue.json", true);
                AssetDatabase.Refresh();
            }
            // the house's own furniture must be readable in the game (Flush.Layers lifts paints that lie layered in one plane)
            var house = AssetImporter.GetAtPath(ArtDir + "/Apartment.fbx") as ModelImporter;
            if (house != null && !house.isReadable) { house.isReadable = true; house.SaveAndReimport(); Debug.Log("[Together] the house model is now readable in the game"); }
            // the worn jackets must be readable too (a jacket is measured against whoever puts it on: WornGarment)
            foreach (var guid in AssetDatabase.FindAssets("_Worn t:Model", new[] { "Assets/Art/Jackets" }))
            {
                var worn = AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid)) as ModelImporter;
                if (worn != null && !worn.isReadable) { worn.isReadable = true; worn.SaveAndReimport(); }
            }
            TogetherExtras.BuildGame();
            Debug.Log("[Together] Quick build finished OK");
        }
        catch (Exception e)
        {
            Debug.LogError("[Together] Quick build FAILED: " + e);
            EditorApplication.Exit(1);
        }
    }

    /// <summary>Everything Batch does except writing the game (so a copy of the game that is running is left alone).</summary>
    public static void BatchScene()
    {
        try
        {
            SetupPipeline();
            BuildScene();
            TogetherNet.AddToScene();
            TogetherMoods.BakeAll();
            Debug.Log("[Together] BatchScene finished OK");
        }
        catch (Exception e)
        {
            Debug.LogError("[Together] BatchScene FAILED: " + e);
            EditorApplication.Exit(1);
        }
    }

    public static void BatchShots()
    {
        try
        {
            EditorSceneManager.OpenScene(ScenePath);
            Screenshots("day");
            Debug.Log("[Together] Shots finished OK");
        }
        catch (Exception e)
        {
            Debug.LogError("[Together] Shots FAILED: " + e);
            EditorApplication.Exit(1);
        }
    }

    // ------------------------------------------------------------------ pipeline

    [MenuItem("Together/1. Set up render pipeline")]
    public static void SetupPipeline()
    {
        Directory.CreateDirectory(SettingsDir);
        PlayerSettings.colorSpace = ColorSpace.Linear;

        var rendererPath = SettingsDir + "/Together__Renderer.asset";   // the name URP gives it: "<asset>_<suffix>"
        var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
        if (data == null)
        {
            var create = typeof(UniversalRenderPipelineAsset).GetMethod("CreateRendererAsset", BindingFlags.NonPublic | BindingFlags.Static);
            data = (UniversalRendererData)create.Invoke(null, new object[] { SettingsDir + "/Together.asset", RendererType.UniversalRenderer, true, "_Renderer" });
            rendererPath = AssetDatabase.GetAssetPath(data);
        }

        // remove old features, then add SSAO + ink outline
        var so = new SerializedObject(data);
        foreach (var f in data.rendererFeatures.ToArray())
            if (f != null) UnityEngine.Object.DestroyImmediate(f, true);
        so.FindProperty("m_RendererFeatures").ClearArray();
        so.FindProperty("m_RendererFeatureMap").ClearArray();
        so.FindProperty("m_RenderingMode").intValue = 2;   // Forward+
        so.ApplyModifiedPropertiesWithoutUndo();

        var ssao = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>();
        ssao.name = "SSAO";
        AddFeature(data, ssao);
        var sso = new SerializedObject(ssao);
        sso.FindProperty("m_Settings.Intensity").floatValue = 0.3f;      // soft, not dirty
        sso.FindProperty("m_Settings.Radius").floatValue = 0.07f;
        sso.FindProperty("m_Settings.AOMethod").intValue = 1;       // (a pattern that stays the same from frame to frame)
        sso.FindProperty("m_Settings.Falloff").floatValue = 40f;
        sso.FindProperty("m_Settings.DirectLightingStrength").floatValue = 0.6f;
        sso.FindProperty("m_Settings.Samples").intValue = 0;        // high
        sso.FindProperty("m_Settings.AfterOpaque").boolValue = false;
        sso.ApplyModifiedPropertiesWithoutUndo();

        Directory.CreateDirectory(MatDir);
        var inkMat = new Material(Shader.Find("Together/InkOutline"));
        AssetDatabase.CreateAsset(inkMat, MatDir + "/_InkOutline.mat");
        var ink = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
        ink.name = "InkOutline";
        ink.passMaterial = inkMat;
        ink.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.BeforeRenderingPostProcessing;
        ink.requirements = ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal;
        ink.fetchColorBuffer = true;
        ink.bindDepthStencilAttachment = true;
        AddFeature(data, ink);
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssets();
        TogetherNet.UseInkFeature();      // our own outline pass replaces the stock one (hidden behind avatars)

        var assetPath = SettingsDir + "/Together_URP.asset";
        var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(assetPath);
        if (asset == null)
        {
            asset = UniversalRenderPipelineAsset.Create(data);
            AssetDatabase.CreateAsset(asset, assetPath);
        }
        asset.supportsHDR = true;
        asset.msaaSampleCount = 4;
        asset.shadowDistance = 170;      // (TogetherTown.Shadows: four steps)
        asset.supportsCameraDepthTexture = true;
        asset.supportsCameraOpaqueTexture = false; { var o = new SerializedObject(asset); o.FindProperty("m_OpaqueDownsampling").intValue = 0; o.ApplyModifiedPropertiesWithoutUndo(); }      // (what is seen through water is whole, where water asks for it)
        var aso = new SerializedObject(asset);
        var renderers = aso.FindProperty("m_RendererDataList");
        renderers.arraySize = 1;
        renderers.GetArrayElementAtIndex(0).objectReferenceValue = data;
        aso.FindProperty("m_DefaultRendererIndex").intValue = 0;
        aso.FindProperty("m_MainLightShadowmapResolution").intValue = 4096;
        aso.FindProperty("m_AdditionalLightsRenderingMode").intValue = 1;   // per pixel
        aso.FindProperty("m_AdditionalLightShadowsSupported").boolValue = true;
        aso.FindProperty("m_AdditionalLightsShadowmapResolution").intValue = 2048;
        aso.FindProperty("m_SoftShadowsSupported").boolValue = true;
        aso.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(asset);

        GraphicsSettings.defaultRenderPipeline = asset;
        for (int i = 0; i < QualitySettings.names.Length; i++)
        {
            QualitySettings.SetQualityLevel(i, false);
            QualitySettings.renderPipeline = asset;
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[Together] pipeline ready");
    }

    static void AddFeature(ScriptableRendererData data, ScriptableRendererFeature feature)
    {
        AssetDatabase.AddObjectToAsset(feature, data);
        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long localId);
        var so = new SerializedObject(data);
        var list = so.FindProperty("m_RendererFeatures");
        var map = so.FindProperty("m_RendererFeatureMap");
        list.arraySize++;
        list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = feature;
        map.arraySize++;
        map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // ------------------------------------------------------------------ materials

    static readonly string[] DoubleSided = { "fabric_duvet_pink", "fabric_lilac" };   // real cloth now has thickness; only leftovers need both faces

    static Dictionary<string, Material> BuildMaterials(JObject manifest)
    {
        Directory.CreateDirectory(MatDir);
        var painted = Shader.Find("Together/Painted");
        var result = new Dictionary<string, Material>();
        foreach (var kv in (JObject)manifest["materials"])
        {
            var name = kv.Key;
            var d = (JObject)kv.Value;
            var path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(painted);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = painted;
            m.SetColor("_BaseColor", Hex((string)d["hex"]));
            m.SetFloat("_Paint", (float)d["paint"]);
            TogetherExtras.ApplyPattern(m, name);
            m.SetFloat("_Cull", DoubleSided.Contains(name) ? 0 : 2);
            m.doubleSidedGI = DoubleSided.Contains(name);
            m.SetFloat("_SelfLight", DoubleSided.Contains(name) ? 1f : 0f);
            var emit = (string)d["emit"];
            if (!string.IsNullOrEmpty(emit))
            {
                float s = (float)d["emitStrength"] * 0.3f;
                var e = Hex(emit).linear * s;
                m.SetColor("_EmissionColor", new Color(e.r, e.g, e.b, 1));
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            }
            else
            {
                m.SetColor("_EmissionColor", Color.black);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            }
            if (name == "mirror")
            {
                m.shader = Shader.Find("Universal Render Pipeline/Lit");
                m.SetColor("_BaseColor", new Color(0.92f, 0.95f, 0.97f));
                m.SetFloat("_Metallic", 1f);
                m.SetFloat("_Smoothness", 0.96f);
            }
            EditorUtility.SetDirty(m);
            result[name] = m;
        }

        // see-through glass for the balcony doors
        var gpath = MatDir + "/glass_clear.mat";
        AssetDatabase.DeleteAsset(gpath);
        var g = new Material(Shader.Find("Together/Glass"));
        AssetDatabase.CreateAsset(g, gpath);
        g.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(g);

        // glowing window panes: the glow carries the colour, so the pane itself is dark
        foreach (var n in new[] { "glass_window", "glass_skylight" })
            if (result.TryGetValue(n, out var pane)) pane.SetColor("_BaseColor", new Color(0.05f, 0.06f, 0.1f));
        result["glass_clear"] = g;
        return result;
    }

    // ------------------------------------------------------------------ scene

    static readonly string[] MovingParts =
    {
        "_Leaf", "Balcony_DoorLeaf", "Fridge_Door", "Wardrobe_Door", "RecordPlayer_Disc", "Hand", "TV_Screen", "PC_Screen", "Eerie_", "Jacket_", "ShoeCabinet_Door"
    };

    static bool IsMoving(string n) => MovingParts.Any(n.Contains);

    /// <summary>How much lightmap detail a surface gets: big plain surfaces (walls, floors, the outside, the lawn)
    /// get less, so the much bigger house still bakes in a sensible time; furniture keeps full detail.</summary>
    /// <summary>Bake settings for the house's surfaces: the walls, floors and ceilings are separate pieces that meet and
    /// overlap, and the hidden faces inside those joins were bleeding dark blotches into the corners. Counting texels
    /// that see a few hidden faces as fine, and starting rays a little off the surface, stops that.</summary>
    static LightmapParameters CleanJoins()
    {
        const string path = SettingsDir + "/Together_CleanJoins.giparams";
        var p = AssetDatabase.LoadAssetAtPath<LightmapParameters>(path);
        if (p == null) { p = new LightmapParameters(); AssetDatabase.CreateAsset(p, path); }
        p.backFaceTolerance = 0.6f;
        p.pushoff = 0.003f;
        EditorUtility.SetDirty(p);
        return p;
    }

    static float LightmapScale(string n, bool tiny)
    {
        if (n.StartsWith("Garden_")) return 0.06f;
        if (n.StartsWith("Facade") || n.StartsWith("Roof") || n.StartsWith("Porch")) return 0.25f;
        if (n.Contains("_wall_") || n.EndsWith("_floor") || n.EndsWith("_ceiling") || n.StartsWith("Attic_") || n.StartsWith("Stair_Wall")) return 0.9f;
        return tiny ? 0.5f : 1f;
    }

    [MenuItem("Together/2. Rebuild apartment scene")]
    public static void BuildScene()
    {
        var fbxPath = ArtDir + "/Apartment.fbx";
        var importer = (ModelImporter)AssetImporter.GetAtPath(fbxPath);
        importer.generateSecondaryUV = true;
        importer.secondaryUVPackMargin = 8;
        importer.importCameras = false;
        importer.importLights = false;
        importer.importAnimation = false;
        importer.animationType = ModelImporterAnimationType.None;
        importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
        importer.isReadable = true;          // (the game straightens out paints layered in one plane when it starts: Flush.Layers)
        importer.SaveAndReimport();

        // draped cloth comes as its own model: far too dense to unwrap for lightmaps, and it does not need them
        var softPath = ArtDir + "/Apartment_Soft.fbx";
        var softImporter = AssetImporter.GetAtPath(softPath) as ModelImporter;
        if (softImporter != null)
        {
            softImporter.generateSecondaryUV = false;
            softImporter.importCameras = false;
            softImporter.importLights = false;
            softImporter.importAnimation = false;
            softImporter.animationType = ModelImporterAnimationType.None;
            softImporter.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            softImporter.materialLocation = ModelImporterMaterialLocation.InPrefab;
            softImporter.SaveAndReimport();
        }

        var manifest = JObject.Parse(File.ReadAllText(ArtDir + "/apartment.json"));
        var mats = BuildMaterials(manifest);

        Directory.CreateDirectory("Assets/Scenes");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        var root = (GameObject)PrefabUtility.InstantiatePrefab(model);
        root.name = "Apartment";
        PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        var softModel = AssetDatabase.LoadAssetAtPath<GameObject>(softPath);
        if (softModel != null)
        {
            var softRoot = (GameObject)PrefabUtility.InstantiatePrefab(softModel);
            PrefabUtility.UnpackPrefabInstance(softRoot, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            foreach (var t in softRoot.transform.Cast<Transform>().ToArray()) t.SetParent(root.transform, true);
            UnityEngine.Object.DestroyImmediate(softRoot);
        }

        // regroup by Blender collection, assign materials, flag static geometry
        var groups = new Dictionary<string, Transform>();
        Transform Group(IEnumerable<string> path)
        {
            Transform parent = root.transform;
            string key = "";
            foreach (var p in path)
            {
                key += "/" + p;
                if (!groups.TryGetValue(key, out var t))
                {
                    t = new GameObject(p).transform;
                    t.SetParent(parent, false);
                    groups[key] = t;
                }
                parent = t;
            }
            return parent;
        }

        var objects = (JObject)manifest["objects"];
        foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            var go = r.gameObject;
            objects.TryGetValue(go.name, out var softInfo);
            if (softInfo != null)
                go.transform.SetParent(Group(softInfo["path"].Select(x => (string)x)), true);

            var shared = r.sharedMaterials;
            for (int i = 0; i < shared.Length; i++)
            {
                var n = shared[i] != null ? shared[i].name : "";
                if (n == "glass_window") n = "glass_clear";   // every window is real glass with the city behind it
                if (mats.TryGetValue(n, out var m)) shared[i] = m;
                else Debug.LogWarning($"[Together] no material '{n}' for {go.name}");
            }
            r.sharedMaterials = shared;

            // the invisible ramps up the stairs: walked on, never seen
            if (go.name.StartsWith("Ramp_"))
            {
                r.enabled = false;
                r.shadowCastingMode = ShadowCastingMode.Off;
                GameObjectUtility.SetStaticEditorFlags(go, 0);
                go.AddComponent<MeshCollider>();
                continue;
            }

            bool glass = shared.Any(m => m != null && (m.name.StartsWith("glass_")));
            bool moving = IsMoving(go.name);
            bool tiny = r.bounds.size.magnitude < 0.25f;
            // steps and handrails would make the walk up the stairs judder: the ramp under them is what you walk on
            bool noCollider = go.name.StartsWith("Stair_") && (go.name.Contains("_Flight") || go.name.Contains("_Tread") || go.name.Contains("_Rail"));
            if (!moving)
            {
                var flags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic;
                bool cloth = softInfo != null && softInfo["soft"] != null && (bool)softInfo["soft"];   // draped cloth: lit from probes plus its own fold shading
                // Furniture can be moved in build mode: it stays out of the baked light (so it leaves no shadow behind
                // when it moves) and is lit live from the light probes wherever it stands. The house itself is baked.
                var where = softInfo != null ? softInfo["path"] as JArray : null;
                bool furniture = where != null && where.Count > 0 && (string)where[0] == "Furniture";
                if (furniture) flags = StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic;
                bool probeLit = cloth || furniture;
                if (!glass && !probeLit && !go.name.EndsWith("_Glass")) flags |= StaticEditorFlags.ContributeGI | StaticEditorFlags.OccluderStatic;
                GameObjectUtility.SetStaticEditorFlags(go, flags);
                r.receiveGI = probeLit ? ReceiveGI.LightProbes : ReceiveGI.Lightmaps;
                var rso = new SerializedObject(r);
                rso.FindProperty("m_ScaleInLightmap").floatValue = LightmapScale(go.name, tiny);
                var gp = rso.FindProperty("m_LightmapParameters");
                if (gp != null) gp.objectReferenceValue = CleanJoins();
                rso.ApplyModifiedPropertiesWithoutUndo();
                if ((!cloth || go.name.StartsWith("Sofa_Seat") || go.name.StartsWith("Sofa_Back") || go.name.StartsWith("Bed_")) && !noCollider)
                    go.AddComponent<MeshCollider>();
            }
            if (glass || go.name.EndsWith("_Glass") || go.name.EndsWith("_Bulbs") || go.name.Contains("_Shade") || go.name.Contains("Bulb"))
                r.shadowCastingMode = ShadowCastingMode.Off;
            if (go.name.EndsWith("_ceiling"))
                r.shadowCastingMode = ShadowCastingMode.TwoSided;
        }

        var tv = root.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(x => x.name == "TV_Screen");
        if (tv != null) Debug.Log($"[Together] TV_Screen centre {tv.bounds.center} (expected {B(0.337f, 7.7f, 1.117f)}) size {tv.bounds.size}");

        // lights come from the mood (TogetherMoods)
        BuildProbes();
        BuildLook();

        // review camera
        var camGo = new GameObject("ReviewCamera");
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 54;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 200;
        cam.allowHDR = true;
        cam.clearFlags = CameraClearFlags.Skybox;
        cam.enabled = false;   // only rendered on demand for review screenshots
        cam.backgroundColor = Hex("#CFE6F5");
        var extra = camGo.AddComponent<UniversalAdditionalCameraData>();
        extra.renderPostProcessing = true;
        extra.stopNaN = true;
        extra.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        extra.antialiasingQuality = AntialiasingQuality.High;
        camGo.transform.position = B(13.0f, 2.0f, 1.6f);
        camGo.transform.LookAt(B(13.0f, 7.0f, 1.0f));

        TogetherExtras.BuildSky();
        TogetherMoods.ApplyDayInScene();
        TogetherExtras.BuildPlayer();
        TogetherWardrobe.Build();
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = TogetherMenu.Scenes.Select(p => new EditorBuildSettingsScene(p, true)).ToArray();      // (the start menu first)
        AssetDatabase.SaveAssets();
        Debug.Log("[Together] scene built");
    }

    static Light AddLight(Transform parent, string name, LightType type, Vector3 pos, string hex, float intensity, float range, bool shadows = true)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var l = go.AddComponent<Light>();
        l.type = type;
        l.color = Hex(hex);
        l.intensity = intensity * 0.72f;
        l.range = range;
        l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        l.lightmapBakeType = LightmapBakeType.Baked;
        l.shadowRadius = 0.12f;
        return l;
    }

    static void BuildLights()
    {
        var root = new GameObject("Lighting").transform;

        var sun = AddLight(root, "Sun", LightType.Directional, Vector3.up * 10, "#FFDECB", 2.2f, 0);
        sun.transform.rotation = Quaternion.LookRotation(B(0.35f, -0.75f, -0.5f).normalized);
        sun.shadowAngle = 4f;

        const string warm = "#FFE2C4", pinkish = "#FFDCD6";
        // ceiling and pendant lamps
        AddLight(root, "Living_Ceiling", LightType.Point, B(4.0f, 7.7f, 2.2f), warm, 1.5f, 10);
        AddLight(root, "Living_FloorLamp", LightType.Point, B(7.55f, 10.05f, 1.35f), "#FFCF9A", 1.1f, 5);
        AddLight(root, "Kitchen_Pendant_1", LightType.Point, B(2.55f, 2.4f, 1.55f), warm, 1.3f, 8);
        AddLight(root, "Kitchen_Pendant_2", LightType.Point, B(4.1f, 4.0f, 1.85f), warm, 0.8f, 6);
        AddLight(root, "Bedroom_Pendant_1", LightType.Point, B(9.55f, 5.95f, 1.9f), pinkish, 1.2f, 9);
        AddLight(root, "Bedroom_Pendant_2", LightType.Point, B(12.0f, 5.6f, 2.2f), pinkish, 1.0f, 9);
        AddLight(root, "Bedroom_DeskLamp", LightType.Point, B(12.6f, 6.55f, 1.0f), "#FFC9A8", 0.6f, 3);
        AddLight(root, "Bedroom_FairyGlow", LightType.Point, B(10.36f, 9.45f, 2.2f), "#FFD27A", 0.7f, 4, false);
        AddLight(root, "Bedroom_PCGlow", LightType.Point, B(12.4f, 7.25f, 1.1f), "#9FB8FF", 0.25f, 2.5f, false);
        AddLight(root, "Hall_Ceiling", LightType.Point, B(7.0f, 2.3f, 2.5f), warm, 1.0f, 7);
        AddLight(root, "Hall_TableLamp", LightType.Point, B(6.3f, 0.72f, 1.2f), "#FFCF9A", 0.6f, 3.5f);
        AddLight(root, "Bath_Ceiling", LightType.Point, B(10.5f, 3.0f, 2.35f), "#F6FFF9", 1.2f, 8);
        // daylight spilling in at the windows the sun does not reach
        AddLight(root, "Fill_Kitchen_W", LightType.Point, B(0.45f, 2.2f, 1.8f), "#FFE9D6", 1.2f, 7);
        AddLight(root, "Fill_Kitchen_S", LightType.Point, B(2.8f, 0.45f, 1.8f), "#FFE9D6", 0.9f, 6);
        AddLight(root, "Fill_Bedroom_E", LightType.Point, B(12.55f, 7.2f, 1.7f), "#FFE9D6", 1.0f, 7);
        AddLight(root, "Fill_Bath_E", LightType.Point, B(12.6f, 2.95f, 1.9f), "#FFE9D6", 0.6f, 5);
        AddLight(root, "Fill_Skylight", LightType.Point, B(10.6f, 7.5f, 3.9f), "#FFF3E6", 1.0f, 9);

        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = Hex("#E5CABA") * 0.45f;
        RenderSettings.fog = false;
        RenderSettings.sun = sun;
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
    }

    static void BuildProbes()
    {
        var go = new GameObject("LightProbes");
        var group = go.AddComponent<LightProbeGroup>();
        var pts = new List<Vector3>();
        // a grid in every room of every storey (from the house layout), at floor, sitting/standing and ceiling height
        foreach (var r in HouseData.Rooms())
        {
            float step = r.Outdoor ? 2.5f : r.kind == "stair" ? 0.9f : 1.4f;
            float[] heights = r.kind == "stair"
                ? Enumerable.Range(0, Mathf.CeilToInt(r.h / 0.8f)).Select(i => 0.3f + i * 0.8f).ToArray()
                : r.Outdoor ? new[] { 0.4f, 1.6f } : new[] { 0.25f, 1.2f, Mathf.Max(1.8f, r.h - 0.4f) };
            for (float x = r.x0 + 0.4f; x < r.x1 - 0.2f; x += step)
                for (float y = r.y0 + 0.4f; y < r.y1 - 0.2f; y += step)
                    foreach (var z in heights)
                        pts.Add(B(x, y, r.z + z));
        }
        // the garden round the house, sparser
        for (float x = -6f; x <= 32f; x += 3f)
            for (float y = -6f; y <= 27f; y += 3f)
                if (x < -0.5f || x > 26.5f || y < -0.5f || y > 21.5f)
                    foreach (var z in new[] { 0.3f, 1.8f })
                        pts.Add(B(x, y, z));
        group.probePositions = pts.ToArray();
        Debug.Log($"[Together] {pts.Count} light probes");
    }

    static void BuildLook()
    {
        var path = SettingsDir + "/Together_Look.asset";
        AssetDatabase.DeleteAsset(path);
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, path);

        T Add<T>() where T : VolumeComponent
        {
            var c = profile.Add<T>(true);
            AssetDatabase.AddObjectToAsset(c, profile);
            return c;
        }

        var bloom = Add<Bloom>();
        // MiSide-like (from YeastMode's reading of its settings): only bright things glow, but they glow a lot
        bloom.threshold.Override(1.2f);
        bloom.intensity.Override(1.6f);
        bloom.scatter.Override(0.7f);
        bloom.tint.Override(Hex("#FFE9DC"));
        bloom.highQualityFiltering.Override(true);

        // no tonemapper and no contrast or saturation push: pale warm colours stay pale and warm instead of going grey-brown
        var tone = Add<Tonemapping>();
        tone.mode.Override(TonemappingMode.None);

        var grade = Add<ColorAdjustments>();
        grade.postExposure.Override(0.0f);
        grade.contrast.Override(0f);
        grade.saturation.Override(0f);

        var lgg = Add<LiftGammaGain>();
        lgg.lift.Override(new Vector4(0.973f, 0.973f, 1.0f, -0.01f));   // blacks pulled faintly toward blue-violet


        EditorUtility.SetDirty(profile);
        var go = new GameObject("Look");
        var vol = go.AddComponent<Volume>();
        vol.isGlobal = true;
        vol.sharedProfile = profile;
    }

    // ------------------------------------------------------------------ bake

    [MenuItem("Together/3. Bake lighting")]
    public static void Bake()
    {
        var ls = new LightingSettings
        {
            name = "Together_Lighting",
            bakedGI = true,
            realtimeGI = false,
            // on the CPU: the GPU lightmapper pushed the graphics driver into resets, which took other programs (Prism) down with it
            lightmapper = LightingSettings.Lightmapper.ProgressiveCPU,
            mixedBakeMode = MixedLightingMode.Shadowmask,
            directionalityMode = LightmapsMode.NonDirectional,
            // CPU-sized: few samples, cleaned up by the denoiser, so a bake takes minutes rather than hours
            lightmapResolution = 24,
            lightmapMaxSize = 2048,
            lightmapPadding = 4,
            directSampleCount = 16,
            indirectSampleCount = 64,
            environmentSampleCount = 32,
            lightProbeSampleCountMultiplier = 1,
            maxBounces = 2,
            ao = false,      // no baked corner shading: soft dark corners come from the screen-space AO instead
            aoMaxDistance = 0.25f,      // gentle: strong baked corner shading crept over walls and ceilings
            aoExponentIndirect = 0.6f,
            aoExponentDirect = 0.15f,
            // heavy blur on bounced light: smooth and clean instead of blotchy
            filteringMode = LightingSettings.FilterMode.Advanced,
            denoiserTypeIndirect = LightingSettings.DenoiserType.OpenImage,
            denoiserTypeDirect = LightingSettings.DenoiserType.OpenImage,
            filterTypeIndirect = LightingSettings.FilterType.Gaussian,
            filteringGaussianRadiusIndirect = 2,
            filterTypeDirect = LightingSettings.FilterType.Gaussian,
            filteringGaussianRadiusDirect = 1,
            filterTypeAO = LightingSettings.FilterType.Gaussian,
            lightmapCompression = LightmapCompression.HighQuality,
        };
        AssetDatabase.DeleteAsset(SettingsDir + "/Together_Lighting.lighting");
        AssetDatabase.CreateAsset(ls, SettingsDir + "/Together_Lighting.lighting");
        Lightmapping.lightingSettings = ls;
        var t = DateTime.Now;
        bool ok = Lightmapping.Bake();
        Debug.Log($"[Together] bake ok={ok} in {(DateTime.Now - t).TotalSeconds:0}s, lightmaps={LightmapSettings.lightmaps.Length}");
        EditorSceneManager.SaveOpenScenes();
    }

    // ------------------------------------------------------------------ screenshots

    static readonly (string name, Vector3 pos, Vector3 look)[] Shots =
    {
        ("01_living_from_hall", B(7.3f, 5.3f, 1.6f), B(2.2f, 8.3f, 0.8f)),
        ("02_living_from_tv", B(1.0f, 9.8f, 1.6f), B(6.0f, 6.6f, 0.8f)),
        ("03_kitchen", B(5.5f, 4.1f, 1.6f), B(1.8f, 1.4f, 0.8f)),
        ("04_bedroom_nook", B(8.5f, 5.0f, 1.6f), B(11.2f, 9.6f, 1.1f)),
        ("05_bedroom_floor", B(12.5f, 9.3f, 1.6f), B(9.6f, 5.6f, 0.7f)),
        ("06_hall", B(7.3f, 4.3f, 1.6f), B(6.6f, 0.6f, 0.9f)),
        ("07_bathroom", B(8.4f, 2.0f, 1.6f), B(11.8f, 3.8f, 0.7f)),
        ("08_balcony", B(1.0f, 11.2f, 1.6f), B(9.0f, 11.6f, 0.9f)),
        ("09_hall_rail", B(7.6f, 3.1f, 1.45f), B(6.15f, 2.85f, 1.2f)),
        ("10_hall_rail_close", B(7.0f, 2.2f, 1.4f), B(6.15f, 2.55f, 1.25f)),
        ("11_hall_cabinet", B(7.2f, 1.8f, 1.4f), B(6.2f, 1.05f, 1.0f)),
        ("12_hall_shoes", B(6.95f, 1.15f, 0.6f), B(6.9f, 0.5f, 0.05f)),
        ("13_sofa_close", B(3.5f, 7.9f, 1.05f), B(5.1f, 8.7f, 0.6f)),
        ("14_curtain", B(3.2f, 7.6f, 1.5f), B(1.0f, 10.4f, 1.4f)),
        ("15_bed_close", B(9.3f, 7.3f, 1.4f), B(10.6f, 9.6f, 0.6f)),
        ("16_bath_towels", B(8.9f, 2.4f, 1.5f), B(10.3f, 4.4f, 0.95f)),
    };

    /// <summary>One view of every room of the house (from a corner, across to the far corner), the stairs and the outside.</summary>
    static List<(string name, Vector3 pos, Vector3 look)> ShotList()
    {
        var list = new List<(string, Vector3, Vector3)>();
        int i = 0;
        foreach (var r in HouseData.Rooms())
        {
            if (r.kind == "hall" && r.W < 3) continue;
            if (r.kind == "stair") continue;
            i++;
            list.Add(($"{i:00}_{r.id}", r.At(0.06f, 0.06f, 1.6f), r.At(0.85f, 0.85f, 0.8f)));
        }
        list.Add(("90_outside_front", B(13f, -9f, 1.6f), B(13f, 5f, 4f)));
        list.Add(("91_outside_terrace", B(30f, 28f, 2f), B(18f, 20f, 3f)));
        return list;
    }

    [MenuItem("Together/4. Take review screenshots")]
    public static void MenuShots() => Screenshots("day");

    public static void Screenshots(string prefix)
    {
        var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Shots"));
        Directory.CreateDirectory(dir);
        var cam = GameObject.Find("ReviewCamera").GetComponent<Camera>();
        const int W = 1920, H = 1080;
        var extraData = cam.GetComponent<UniversalAdditionalCameraData>();
        extraData.stopNaN = true;
        extraData.renderPostProcessing = System.Environment.GetEnvironmentVariable("TG_NOPOST") != "1";
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        foreach (var s in ShotList())
        {
            cam.transform.position = s.pos;
            cam.transform.LookAt(s.look);
            cam.targetTexture = rt;
            for (int i = 0; i < 3; i++) cam.Render();   // let temporal effects and exposure settle
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(dir, $"{prefix}_{s.name}.png"), tex.EncodeToPNG());
        }
        cam.targetTexture = null;
        RenderTexture.active = null;
        UnityEngine.Object.DestroyImmediate(rt);
        Debug.Log("[Together] screenshots written to " + dir);
    }
}

public static class TogetherBatchExtra
{
    // pipeline + screenshots without rebuilding or re-baking the scene
    public static void PipelineAndShots()
    {
        try
        {
            TogetherBuild.SetupPipeline();
            TogetherBuild.BatchShots();
        }
        catch (System.Exception e)
        {
            UnityEngine.Debug.LogError("[Together] FAILED: " + e);
            UnityEditor.EditorApplication.Exit(1);
        }
    }
}
