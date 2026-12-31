using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>The start menu's scene: a camera with nothing to see, and what puts the menu up (UI/Front.cs). It comes first in every build;
/// the game's scene is the second, opened when somebody plays.</summary>
public static class TogetherMenu
{
    public const string ScenePath = "Assets/Scenes/Menu.unity";
    /// <summary>Every build's scenes, in order.</summary>
    public static string[] Scenes { get { Ensure(); return new[] { ScenePath, TogetherBuild.ScenePath }; } }

    static void Ensure()
    {
        if (!File.Exists(ScenePath)) Make();
        var want = new[] { new EditorBuildSettingsScene(ScenePath, true), new EditorBuildSettingsScene(TogetherBuild.ScenePath, true) }; var now = EditorBuildSettings.scenes;
        if (now.Length != 2 || now[0].path != ScenePath || now[1].path != TogetherBuild.ScenePath) EditorBuildSettings.scenes = want;
    }

    [MenuItem("Together/Make the start menu's scene")]
    public static void Make()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        // the light my avatar stands in beside the menu: the warm, even fill of the house by day, and no sky
        RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.898f, 0.792f, 0.729f); RenderSettings.skybox = null; RenderSettings.fog = false; RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom; RenderSettings.sun = null;
        var cam = new GameObject("Camera").AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.16f, 0.10f, 0.20f); cam.cullingMask = 0; cam.useOcclusionCulling = false; cam.gameObject.AddComponent<AudioListener>();
        var data = cam.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); data.renderPostProcessing = false; data.renderShadows = false;
        new GameObject("Front").AddComponent<Together.UI.Front>();
        EditorSceneManager.SaveScene(scene, ScenePath); AssetDatabase.SaveAssets(); Debug.Log("[Together] the start menu's scene is made");
    }
}
