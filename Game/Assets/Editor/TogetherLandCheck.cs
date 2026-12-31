using Together.World;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Before every build: is what is kept about the big land's ground (Resources/World/levels) of the land as it is now? When the
/// land's files change and it isn't worked out again nothing breaks, the game only takes twenty seconds longer to start, on
/// every computer, every time. So a build to play or to give away doesn't get made like that. A test copy (TG_BUILD_DIR)
/// does: it is what works it out (Art/world/bake_levels.sh).
/// </summary>
public class TogetherLandCheck : IPreprocessBuildWithReport
{
    public int callbackOrder => 0;
    public void OnPreprocessBuild(BuildReport report)
    {
        Rail.Load(); BigLand.Load(); BigLand.Warm(); if (!BigLand.There) return;
        uint kept = Ground.KeptLand; if (kept == BigLand.Stamp) { Debug.Log($"[Together] the big land's ground is kept as it is now ({kept:x8})"); return; }
        string say = $"what is kept about the big land's ground is of another land ({kept:x8}, this one is {BigLand.Stamp:x8}): build a test copy, run Art/world/bake_levels.sh, and build again";
        if (!string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("TG_BUILD_DIR"))) { Debug.LogWarning("[Together] " + say); return; }
        throw new BuildFailedException(say);
    }
}
