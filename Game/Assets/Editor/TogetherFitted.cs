using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// The house was built with solid cupboards: a kitchen run was one block with door shapes on its face. This swaps
/// each of those for the piece of the same size and look that really opens (Art/catalogue_gen/fitted.py, and the
/// fridge), standing exactly where the solid one stood, in the same furniture group, so it moves with the rest of
/// its group in build mode. The solid piece is kept, switched off, so the swap can be made again at any time.
/// No lighting is rebaked: the new pieces are lit like anything placed from the catalogue.
/// </summary>
public static class TogetherFitted
{
    // (the solid pieces it replaces, the catalogue model, which way its front faces in house coordinates)
    static readonly (string[] old, string id, Vector3 front)[] Plan =
    {
        (new[] { "Counter_S_left" }, "kitchen_run_long", new Vector3(0, 1, 0)),
        (new[] { "Counter_S_right" }, "kitchen_base_single", new Vector3(0, 1, 0)),
        (new[] { "Counter_W" }, "kitchen_run_low", new Vector3(1, 0, 0)),
        (new[] { "Counter_Hatch" }, "kitchen_run_bar", new Vector3(0, -1, 0)),
        (new[] { "WallCab_L" }, "kitchen_wall_double", new Vector3(0, 1, 0)),
        (new[] { "WallCab_R" }, "kitchen_wall_single", new Vector3(0, 1, 0)),
        (new[] { "Pantry" }, "pantry_tall", new Vector3(-1, 0, 0)),
        (new[] { "Stove" }, "cooker_house", new Vector3(0, 1, 0)),
        (new[] { "Fridge", "Fridge_Door_Top", "Fridge_Door_Bottom", "Fridge_Trim", "FridgePhotos" }, "fridge_retro", new Vector3(0, 1, 0)),
        (new[] { "Wardrobe", "Wardrobe_Door_1", "Wardrobe_Door_2" }, "wardrobe_fitted", new Vector3(0, -1, 0)),
        (new[] { "ChestOfDrawers" }, "chest_fitted", new Vector3(1, 0, 0)),
        (new[] { "Desk" }, "desk_fitted", new Vector3(-1, 0, 0)),
        (new[] { "DressingTable" }, "dressing_fitted", new Vector3(0, 1, 0)),
        (new[] { "RecordCabinet" }, "record_cabinet_fitted", new Vector3(0, 1, 0)),
        (new[] { "TV_Unit" }, "tv_unit_fitted", new Vector3(1, 0, 0)),
        (new[] { "ShoeCabinet", "ShoeCabinet_Door_1", "ShoeCabinet_Door_2" }, "shoe_cabinet_fitted", new Vector3(1, 0, 0)),
        (new[] { "Vanity" }, "vanity_fitted", new Vector3(0, 1, 0)),
    };

    // Dressing that was only for show, now that there are real ones to cook with: kept, switched off, and where each
    // stood is marked so the real one can start there
    static readonly string[] Retired = { "ChoppingBoard", "Plate_1", "Plate_2", "Plate_3", "Plate_4", "SinkDishes" };

    const string Solid = "Solid_";

    /// <summary>Opens the saved house, swaps, saves it (for running by itself).</summary>
    public static void Batch()
    {
        try
        {
            TogetherCatalogueBatch.ImportNewer();
            TogetherRemade.Prepare();
            EditorSceneManager.OpenScene(TogetherBuild.ScenePath);
            Swap();
            EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());      // (or nothing is written)
            EditorSceneManager.SaveOpenScenes();
            AssetDatabase.SaveAssets();
            Debug.Log("[Together] fitted furniture finished OK");
        }
        catch (System.Exception e) { Debug.LogError("[Together] fitted furniture FAILED: " + e); EditorApplication.Exit(1); }
    }

    /// <summary>Swaps in the scene that is open. Safe to run again: pieces already swapped are made afresh.</summary>
    public static void Swap()
    {
        var all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        int made = 0;
        foreach (var (oldNames, id, front) in Plan)
        {
            // the solid pieces: by their own name, or by the name they were given when swapped before
            var olds = new List<Transform>();
            foreach (string n in oldNames)
            {
                var t = all.FirstOrDefault(x => x != null && x.name == Solid + n && x.GetComponent<Renderer>() != null)
                     ?? all.FirstOrDefault(x => x != null && x.name == n && x.GetComponent<Renderer>() != null);
                if (t != null) olds.Add(t);
            }
            if (olds.Count == 0) { Debug.LogWarning("[Together] fitted: nothing in the house called " + oldNames[0]); continue; }
            // an earlier swap's piece goes
            foreach (var t in all)
                if (t != null && t.name == oldNames[0] && t.GetComponent<Together.Build.HouseOpenable>() != null) Object.DestroyImmediate(t.gameObject);
            foreach (var t in olds) t.gameObject.SetActive(true);
            var b = olds[0].GetComponent<Renderer>().bounds;
            foreach (var t in olds) b.Encapsulate(t.GetComponent<Renderer>().bounds);

            var prefab = TogetherCatalogue.Prefab(id);
            if (prefab == null) { Debug.LogWarning("[Together] fitted: no catalogue model " + id); continue; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = oldNames[0];
            go.transform.SetParent(olds[0].parent, true);
            // catalogue models face +z in the game (measured: BuildMode.FrontOf; it was taken for -z here, and every one of these stood with its front to the wall); turn the front the way the solid piece faced
            Vector3 face = TogetherBuild.B(front.x, front.y, front.z).normalized;
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.LookRotation(face, Vector3.up));
            var rs = go.GetComponentsInChildren<Renderer>();
            var nb = rs[0].bounds;
            foreach (var r in rs) nb.Encapsulate(r.bounds);
            // stand it on the same floor, its back where the old back was, centred across
            Vector3 side = Vector3.Cross(Vector3.up, face);
            float Along(Bounds x, Vector3 axis) => Mathf.Abs(axis.x) * x.extents.x + Mathf.Abs(axis.z) * x.extents.z;
            float oldBack = Vector3.Dot(b.center, face) - Along(b, face), newBack = Vector3.Dot(nb.center, face) - Along(nb, face);
            Vector3 pos = Vector3.up * (b.min.y - nb.min.y) + face * (oldBack - newBack) + side * (Vector3.Dot(b.center, side) - Vector3.Dot(nb.center, side));
            go.transform.position = pos;
            var marker = go.AddComponent<Together.Build.HouseOpenable>();
            marker.model = id;
            marker.key = "H:" + oldNames[0];
            foreach (var t in olds)
            {
                foreach (var d in t.GetComponents<Together.World.Door>()) Object.DestroyImmediate(d);
                if (!t.name.StartsWith(Solid)) t.name = Solid + t.name;
                t.gameObject.SetActive(false);
            }
            made++;
            Debug.Log($"[Together] fitted: {oldNames[0]} is now {id}, at {go.transform.position} facing {face}; was {b.size.x:0.00} x {b.size.y:0.00} x {b.size.z:0.00} m, is {nb.size.x:0.00} x {nb.size.y:0.00} x {nb.size.z:0.00} m");
        }
        foreach (string n in Retired)
        {
            var t = all.FirstOrDefault(x => x != null && x.name == Solid + n && x.GetComponent<Renderer>() != null)
                 ?? all.FirstOrDefault(x => x != null && x.name == n && x.GetComponent<Renderer>() != null);
            if (t == null) continue;
            t.gameObject.SetActive(true);
            var rb = t.GetComponent<Renderer>().bounds;
            foreach (var old in all) if (old != null && old.name == "Spot_" + n) Object.DestroyImmediate(old.gameObject);
            var spot = new GameObject("Spot_" + n);
            spot.transform.SetParent(t.parent, true);
            // long side along the worktop
            spot.transform.SetPositionAndRotation(new Vector3(rb.center.x, rb.min.y, rb.center.z), Quaternion.Euler(0, rb.size.x >= rb.size.z ? 0 : 90, 0));
            if (!t.name.StartsWith(Solid)) t.name = Solid + t.name;
            t.gameObject.SetActive(false);
            Debug.Log($"[Together] fitted: {n} (for show) put away; a real one starts at {spot.transform.position}");
        }
        Debug.Log($"[Together] fitted: {made} of {Plan.Length} solid pieces swapped for ones that open");
        TogetherRemade.Swap();      // (and single things of the house made finer: lampshades, the beanbag, pictures)
    }
}
