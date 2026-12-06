// Together: the AI companion's map of where feet can go in the house (floors, stairs, doorways), drawn when the game
// is built (the house's meshes can't be read in the built game). Furniture and doors are left out: in the game she cuts
// the furniture out of the map wherever it stands now, and opens doors as she reaches them.
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

public static class TogetherAiNav
{
    const string Path = "Assets/Resources/HouseNav.asset";

    public static void Bake()
    {
        var sources = new List<NavMeshBuildSource>();
        Bounds b = default;
        bool any = false;
        foreach (var c in Object.FindObjectsByType<Collider>(FindObjectsSortMode.None))
        {
            if (c == null || !c.enabled || c.isTrigger || c is CharacterController) continue;
            if (c.GetComponentInParent<Together.World.Door>() != null || c.GetComponentInParent<Together.Build.Placed>() != null) continue;
            if (c.GetComponentInParent<Together.World.Jacket>() != null) continue;
            var s = new NavMeshBuildSource { transform = c.transform.localToWorldMatrix, area = 0, component = c };
            if (c is MeshCollider mc && mc.sharedMesh != null) { s.shape = NavMeshBuildSourceShape.Mesh; s.sourceObject = mc.sharedMesh; }
            else if (c is BoxCollider bc) { s.shape = NavMeshBuildSourceShape.Box; s.size = bc.size; s.transform = Matrix4x4.TRS(c.transform.TransformPoint(bc.center), c.transform.rotation, c.transform.lossyScale); }
            else continue;
            if (c.bounds.size.magnitude > 400f) continue;      // the far ground
            sources.Add(s);
            if (!any) { b = c.bounds; any = true; } else b.Encapsulate(c.bounds);
        }
        if (!any) { Debug.LogWarning("[Together] AI map: nothing to map"); return; }
        b.Expand(2f);
        var settings = NavMesh.GetSettingsByID(0);
        settings.agentRadius = 0.22f;
        settings.agentHeight = 1.5f;
        settings.agentClimb = 0.38f;
        settings.agentSlope = 50f;
        var data = NavMeshBuilder.BuildNavMeshData(settings, sources, b, Vector3.zero, Quaternion.identity);
        if (data == null) { Debug.LogWarning("[Together] AI map: building failed"); return; }
        data.name = "HouseNav";
        AssetDatabase.DeleteAsset(Path);
        AssetDatabase.CreateAsset(data, Path);
        AssetDatabase.SaveAssets();
        var inst = NavMesh.AddNavMeshData(data);
        var tri = NavMesh.CalculateTriangulation();
        NavMesh.RemoveNavMeshData(inst);
        Debug.Log($"[Together] AI map of the house: {sources.Count} shapes, {tri.vertices.Length} points, {tri.indices.Length / 3} triangles");
    }
}
