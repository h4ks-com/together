// Together: brings catalogue models (Art/catalogue -> Assets/Art/Catalogue, see Art/catalogue_gen/to_unity.py) into
// the game as ready-to-place things (Resources/Catalogue/<id>.prefab, painted like the house, with a collider), and
// puts the radios in the house.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

public static class TogetherCatalogue
{
    const string Index = "Assets/Art/Catalogue/catalogue.json";
    const string PrefabDir = "Assets/Resources/Catalogue";
    const string ThumbDir = "Assets/Resources/CatalogueThumbs";
    const string MatDir = "Assets/Art/Materials";

    static JObject _items;

    static JObject Items()
    {
        if (_items != null) return _items;
        _items = new JObject();
        if (!File.Exists(Index)) return _items;
        foreach (var it in (JArray)JObject.Parse(File.ReadAllText(Index))["items"]) _items[(string)it["id"]] = it;
        return _items;
    }

    static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString(string.IsNullOrEmpty(hex) ? "#DDDDDD" : hex, out var c);
        return c;
    }

    /// <summary>A painted material by name: the house's own if it already has one of that name, otherwise a new one.</summary>
    static Material Paint(string name, string hex)
    {
        var path = $"{MatDir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        bool sways = name.Contains("_land_");        // (what stands on the land: the wind moves the points that say so)
        if (m != null) { if (sways && m.HasProperty("_Sway") && m.GetFloat("_Sway") < 0.5f) { m.SetFloat("_Sway", 1); EditorUtility.SetDirty(m); } return m; }
        // film and clear glass new to the house (cling film over a tray, a chiller's glass): see-through, faintly tinted
        if (name.StartsWith("glass_film") || name.StartsWith("glass_foil") || name.StartsWith("glass_sm_") || name.StartsWith("film_"))
        {
            var g = new Material(Shader.Find("Together/Glass"));
            var tint = Hex(hex);
            g.SetColor("_Tint", new Color(tint.r, tint.g, tint.b, name.Contains("film") ? 0.08f : 0.03f));
            g.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            AssetDatabase.CreateAsset(g, path);
            return g;
        }
        if (name.StartsWith("glass_wing_"))      // fairy wings: coloured, and the light comes through
        {
            var w = new Material(Shader.Find("Together/Glass"));
            var tint = Hex(hex);
            w.SetColor("_Tint", new Color(tint.r, tint.g, tint.b, 0.5f));
            w.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            AssetDatabase.CreateAsset(w, path);
            return w;
        }
        m = new Material(Shader.Find("Together/Painted"));
        m.SetColor("_BaseColor", Hex(hex));
        m.SetFloat("_Paint", 0.04f); if (sways) m.SetFloat("_Sway", 1);
        TogetherExtras.ApplyPattern(m, name);
        bool glows = name.StartsWith("lamp_") || name.StartsWith("fairy_") || name == "tv_screen" || name == "pc_screen" || name.StartsWith("rgb_");
        if (glows)
        {
            var e = Hex(hex).linear * 0.6f;
            m.SetColor("_EmissionColor", new Color(e.r, e.g, e.b, 1));
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
        }
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    /// <summary>A material painted with the model's own picture (downloaded models come with one), lit like everything
    /// else in the house. The picture's average brightness is kept so the thing can be recoloured in build mode.</summary>
    static Material Pictured(string name, string texPath, float lum)
    {
        const string dir = "Assets/Art/Catalogue/Materials";
        Directory.CreateDirectory(dir);
        var path = $"{dir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        bool isNew = m == null;
        if (isNew) m = new Material(Shader.Find("Together/Painted"));
        AssetDatabase.ImportAsset(texPath);
        var ti = AssetImporter.GetAtPath(texPath) as TextureImporter;
        if (ti != null && (ti.maxTextureSize != 1024 || !ti.mipmapEnabled))
        {
            ti.maxTextureSize = 1024;
            ti.mipmapEnabled = true;
            ti.SaveAndReimport();
        }
        m.SetColor("_BaseColor", Color.white);
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
        m.SetFloat("_TexLum", lum);
        m.SetFloat("_Paint", 0f);
        m.SetFloat("_Pattern", 0f);
        m.SetFloat("_Recolour", 0f);
        if (isNew) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>Makes (or refreshes) the ready-to-place prefab for one catalogue item. Null if it isn't in the catalogue.</summary>
    public static GameObject Prefab(string id)
    {
        var it = Items()[id];
        if (it == null) { Debug.LogWarning("[Together] not in the catalogue: " + id); return null; }
        string fbx = (string)it["fbx"];
        var imp = AssetImporter.GetAtPath(fbx) as ModelImporter;
        if (imp == null) { AssetDatabase.ImportAsset(fbx); imp = AssetImporter.GetAtPath(fbx) as ModelImporter; }
        if (imp == null) { Debug.LogWarning("[Together] no model for " + id); return null; }
        imp.importAnimation = false;
        imp.animationType = ModelImporterAnimationType.None;
        imp.importCameras = false;
        imp.importLights = false;
        imp.isReadable = true;
        imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        imp.materialLocation = ModelImporterMaterialLocation.InPrefab;
        var pictures = it["textures"] as JObject;
        foreach (var kv in (JObject)it["materials"] ?? new JObject())
        {
            var pic = pictures != null ? pictures[kv.Key] : null;
            var mat = pic != null ? Pictured(kv.Key, (string)pic["tex"], (float)pic["lum"]) : Paint(kv.Key, (string)kv.Value);
            imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), mat);
        }
        imp.SaveAndReimport();

        var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
        var root = new GameObject(id);
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
        PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        inst.transform.SetParent(root.transform, false);
        var rs = root.GetComponentsInChildren<Renderer>();
        if (rs.Length > 0)
        {
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            var box = root.AddComponent<BoxCollider>();
            box.center = b.center - root.transform.position;
            box.size = b.size;
        }
        MarkMirrors(root);
        Directory.CreateDirectory(PrefabDir);
        var path = $"{PrefabDir}/{id}.prefab";
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        // the catalogue panel's picture
        var thumb = (string)it["thumb"];
        // written relative to the project folder (one up from the Unity project, which Unity runs in)
        if (!string.IsNullOrEmpty(thumb) && !Path.IsPathRooted(thumb)) thumb = Path.Combine("..", thumb);
        if (!string.IsNullOrEmpty(thumb) && File.Exists(thumb))
        {
            Directory.CreateDirectory(ThumbDir);
            File.Copy(thumb, $"{ThumbDir}/{id}.png", true);
        }
        return prefab;
    }

    /// <summary>Its mirror glass says that it is some (World/MirrorGlass). True if any was marked.</summary>
    static bool MarkMirrors(GameObject root)
    {
        bool any = false;
        foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
            if (r.GetComponent<Together.World.MirrorGlass>() == null && r.sharedMaterials.Any(m => m != null && (m.name == "mirror" || m.name.StartsWith("cc0_ornate_mirror")))) { r.gameObject.AddComponent<Together.World.MirrorGlass>(); any = true; }
        return any;
    }
    /// <summary>The same for the models that were taken in before there was such a mark.</summary>
    public static void MarkAllMirrors()
    {
        var glass = new[] { $"{MatDir}/mirror.mat", "Assets/Art/Catalogue/Materials/cc0_ornate_mirror_01.mat" }.Select(AssetDatabase.AssetPathToGUID).Where(g => !string.IsNullOrEmpty(g)).ToArray(); int n = 0;
        foreach (var f in Directory.GetFiles(PrefabDir, "*.prefab"))
        {
            var text = File.ReadAllText(f); if (!glass.Any(text.Contains)) continue; var path = f.Replace('\\', '/'); var root = PrefabUtility.LoadPrefabContents(path);
            if (MarkMirrors(root)) { PrefabUtility.SaveAsPrefabAsset(root, path); n++; Debug.Log("[Together] its mirror is marked: " + path); } PrefabUtility.UnloadPrefabContents(root);
        }
        AssetDatabase.SaveAssets(); Debug.Log($"[Together] {n} models with mirror glass marked"); if (Application.isBatchMode) EditorApplication.Exit(0);
    }

    /// <summary>Every catalogue item as a ready-to-place prefab.</summary>
    public static void ImportAll()
    {
        int n = 0;
        foreach (var kv in Items())
            if (Prefab(kv.Key) != null) n++;
        AssetDatabase.Refresh();
        Debug.Log($"[Together] catalogue: {n} items ready to place");
    }

    // ------------------------------------------------------------------ the house's own furniture, as movable pieces

    /// <summary>Puts each furniture group (from house.json) under one parent the host can move in build mode, and lets
    /// it move (no static batching; its baked light stays until it is moved).</summary>
    public static void GroupFurniture()
    {
        var root = GameObject.Find("Apartment");
        if (root == null || HouseData.Json == null || HouseData.Json["groups"] == null) return;
        // the pieces themselves (with a mesh), not the folder objects of the same name that hold them
        var byName = new Dictionary<string, Transform>();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (!byName.ContainsKey(r.name)) byName[r.name] = r.transform;
        var existing = Object.FindObjectsByType<Together.Build.Placed>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(p => p.key != null).ToDictionary(p => p.key, p => p);
        var holder = GameObject.Find("Furniture") ?? new GameObject("Furniture");
        int made = 0;
        foreach (var g in (JArray)HouseData.Json["groups"])
        {
            string key = "F:" + (string)g["key"];
            string name = (string)g["name"];
            var members = ((JArray)g["members"]).Select(x => (string)x).Where(byName.ContainsKey).Select(n => byName[n]).ToList();
            if (members.Count == 0) continue;
            if (existing.TryGetValue(key, out var done))      // grouped on an earlier run: gather any piece left out, make sure all can move
            {
                foreach (var m in members) if (!m.IsChildOf(done.transform)) m.SetParent(done.transform, true);
                LetMove(done.transform);
                made++;
                continue;
            }
            var rs = members.Select(m => m.GetComponent<Renderer>()).Where(r => r != null).ToList();
            if (rs.Count == 0) continue;
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            var parent = new GameObject("Furn_" + name);
            parent.transform.SetParent(holder.transform, false);
            parent.transform.position = new Vector3(b.center.x, b.min.y, b.center.z);
            foreach (var m in members) m.SetParent(parent.transform, true);
            LetMove(parent.transform);
            var placed = parent.AddComponent<Together.Build.Placed>();
            placed.key = key;
            placed.label = name.Replace('_', ' ');
            made++;
        }
        Debug.Log($"[Together] {made} pieces of furniture can be moved in build mode");
    }

    /// <summary>Static batching welds meshes in place; everything in a movable piece must be left out of it.</summary>
    static void LetMove(Transform t)
    {
        foreach (var c in t.GetComponentsInChildren<Transform>(true))
        {
            var flags = GameObjectUtility.GetStaticEditorFlags(c.gameObject);
            if ((flags & StaticEditorFlags.BatchingStatic) != 0) GameObjectUtility.SetStaticEditorFlags(c.gameObject, flags & ~StaticEditorFlags.BatchingStatic);
        }
    }

    // ------------------------------------------------------------------ the radios

    static Vector3 B(float x, float y, float z) => TogetherBuild.B(x, y, z);

    /// <summary>A clear spot on top of a piece of furniture for something of this footprint, as near as possible to
    /// where it is wanted (Unity space). Null if there isn't one.</summary>
    static Vector3? SpotOn(Renderer host, Vector3 near, Vector3 footprint)
    {
        Physics.SyncTransforms();
        var hb = host.bounds;
        Vector3? best = null;
        float bestD = float.MaxValue;
        for (float x = hb.min.x + footprint.x / 2; x <= hb.max.x - footprint.x / 2; x += 0.04f)
            for (float z = hb.min.z + footprint.z / 2; z <= hb.max.z - footprint.z / 2; z += 0.04f)
            {
                var from = new Vector3(x, hb.max.y + 0.5f, z);
                if (!Physics.Raycast(from, Vector3.down, out var hit, 2f)) continue;
                if (hit.collider.GetComponent<Renderer>() != host || hit.normal.y < 0.9f) continue;
                var p = hit.point;
                if (Physics.CheckBox(p + Vector3.up * (footprint.y / 2 + 0.02f), footprint / 2)) continue;      // something else stands there
                float d = (new Vector3(p.x, 0, p.z) - new Vector3(near.x, 0, near.z)).sqrMagnitude;
                if (d < bestD) { bestD = d; best = p; }
            }
        return best;
    }

    public static void PlaceRadios()
    {
        foreach (var old in Object.FindObjectsByType<Together.Media.Radio>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Object.DestroyImmediate(old.gameObject);
        var all = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        Renderer Named(string n) => all.FirstOrDefault(r => r.name == n);
        var parent = GameObject.Find("Radios") ?? new GameObject("Radios");
        // (name, label, model, furniture it stands on or null for the floor, wanted spot in house coordinates, which way it faces in house coordinates)
        var plan = new (string name, string label, string model, string on, Vector3 near, Vector3 facing)[]
        {
            ("Radio_1_Kitchen", "Kitchen radio", "radio_kitchen", "Counter_S_left", new Vector3(1.25f, 0.35f, 0.94f), new Vector3(0, 1, 0)),
            ("Radio_2_Living", "Living room radio", "radio_retro", "Bookcase", new Vector3(25.7f, 14.9f, 2.1f), new Vector3(-1, 0, 0)),
            ("Radio_3_Her", "Her radio", "radio_boombox", "ChestOfDrawers", new Vector3(16.35f, 18.5f, 4.3f), new Vector3(1, 0, 0)),
            ("Radio_4_Attic", "Attic radio", "radio_boombox", null, new Vector3(7.2f, 10.5f, 6.4f), new Vector3(1, 0, 0)),
        };
        foreach (var p in plan)
        {
            var prefab = Prefab(p.model);
            if (prefab == null) continue;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = p.name;
            go.transform.SetParent(parent.transform, true);
            // catalogue models face -z in the game; turn the front the way it should face
            var face = B(p.facing.x, p.facing.y, p.facing.z);
            go.transform.rotation = Quaternion.LookRotation(-face, Vector3.up);
            var size = go.GetComponent<BoxCollider>().size;
            var footprint = go.transform.rotation * size;
            footprint = new Vector3(Mathf.Abs(footprint.x), Mathf.Abs(footprint.y), Mathf.Abs(footprint.z));
            Vector3 at = B(p.near.x, p.near.y, p.near.z);
            if (p.on != null)
            {
                var host = Named(p.on);
                var spot = host != null ? SpotOn(host, at, footprint) : null;
                if (spot == null) Debug.LogWarning($"[Together] {p.name}: no clear spot on {p.on}; put at the planned point");
                else at = spot.Value;
            }
            go.transform.position = at;
            var radio = go.AddComponent<Together.Media.Radio>();
            radio.label = p.label;
            var movable = go.GetComponent<Together.Build.Placed>() ?? go.AddComponent<Together.Build.Placed>();      // movable in build mode
            movable.key = "F:" + p.name;
            movable.label = p.label;
            Debug.Log($"[Together] {p.name} ({p.model}) placed at {at} on {p.on ?? "the floor"}");
        }
    }
}

public static class TogetherCatalogueBatch
{
    /// <summary>Logs which way each screen-bearing catalogue prefab's screen faces in its own space (a measurement,
    /// for checking that things hang on walls the right way round).</summary>
    public static void FrontCheck()
    {
        foreach (var id in new[] { "cinema_screen_wall", "tv_flat", "tv_wall_55", "monitor_wall_arm", "monitor_ultrawide_wall", "computer_desk_setup", "frame_wall_landscape", "hanging_picture_frame_01" })
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Catalogue/" + id + ".prefab");
            if (prefab == null) { Debug.Log("[Together] front " + id + ": no prefab"); continue; }
            foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = mf.sharedMesh;
                var mats = mf.GetComponent<Renderer>().sharedMaterials;
                var v = mesh.vertices;
                var nrm = mesh.normals;
                var whole = prefab.transform.InverseTransformPoint(mf.transform.TransformPoint(mesh.bounds.center));
                for (int sub = 0; sub < mesh.subMeshCount && sub < mats.Length; sub++)
                {
                    string n = mats[sub] != null ? mats[sub].name : "";
                    if (!(n.Contains("screen") || n.Contains("photo") || n.Contains("mirror"))) continue;
                    Vector3 c = Vector3.zero, facing = Vector3.zero;
                    var tris = mesh.GetTriangles(sub);
                    foreach (int i in tris) { c += prefab.transform.InverseTransformPoint(mf.transform.TransformPoint(v[i])); facing += prefab.transform.InverseTransformDirection(mf.transform.TransformDirection(nrm[i])); }
                    c /= tris.Length;
                    Debug.Log($"[Together] front {id}: {n} centre z {c.z:0.000} (whole {whole.z:0.000}), summed normal {facing.normalized}");
                }
            }
        }
    }

    /// <summary>Measures how every sittable catalogue thing would be sat on (seat height, whether a back was found, which
    /// way the sitter faces in the thing's own space), for checking the seat-reading against the whole catalogue.</summary>
    public static void SeatCheck()
    {
        var index = (JArray)JObject.Parse(File.ReadAllText("Assets/Art/Catalogue/catalogue.json"))["items"];
        var sb = new System.Text.StringBuilder();
        foreach (var it in index)
        {
            string id = (string)it["id"];
            if (!Together.World.Seats.CanSitOn(id)) continue;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Catalogue/" + id + ".prefab");
            if (prefab == null) continue;
            var go = Object.Instantiate(prefab);
            var sh = Together.World.Seats.Read(go.transform);
            var size = sh.hi - sh.lo;
            sb.AppendLine($"SEAT {id,-34} size {size.x:0.00} x {size.y:0.00} x {size.z:0.00}  seat {sh.seat.y - sh.lo.y:0.00} up at ({sh.seat.x:0.00}, {sh.seat.z:0.00})  {(sh.hasBack ? "back, faces " + (sh.front.z > 0 ? "+z" : sh.front.z < 0 ? "-z" : sh.front.x > 0 ? "+x" : "-x") : "NO BACK")}  half width {sh.halfWidth:0.00}{(sh.ok ? "" : "  UNREADABLE")}");
            Object.DestroyImmediate(go);
        }
        File.WriteAllText("../seat_check.txt", sb.ToString());
        Debug.Log("[Together] seat check written to seat_check.txt");
    }

    /// <summary>Only the catalogue items that have no prefab yet: quicker than importing the whole catalogue again.</summary>
    public static void ImportDownloaded()
    {
        try
        {
            int n = 0;
            var index = (JArray)JObject.Parse(File.ReadAllText("Assets/Art/Catalogue/catalogue.json"))["items"];
            foreach (var it in index)
                if (!File.Exists("Assets/Resources/Catalogue/" + (string)it["id"] + ".prefab") && TogetherCatalogue.Prefab((string)it["id"]) != null) n++;      // only what isn't in yet
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[Together] catalogue: {n} new items ready to place");
            Debug.Log("[Together] catalogue import finished OK");
        }
        catch (System.Exception e) { Debug.LogError("[Together] catalogue import FAILED: " + e); EditorApplication.Exit(1); }
    }

    /// <summary>The catalogue items whose model is newer than their prefab (remodelled since), and any with no prefab yet.</summary>
    public static void ImportNewer()
    {
        try
        {
            int n = 0;
            var index = (JArray)JObject.Parse(File.ReadAllText("Assets/Art/Catalogue/catalogue.json"))["items"];
            foreach (var it in index)
            {
                string prefab = "Assets/Resources/Catalogue/" + (string)it["id"] + ".prefab", fbx = (string)it["fbx"];
                if (File.Exists(prefab) && (!File.Exists(fbx) || File.GetLastWriteTimeUtc(fbx) <= File.GetLastWriteTimeUtc(prefab))) continue;
                if (TogetherCatalogue.Prefab((string)it["id"]) != null) { n++; Debug.Log("[Together] catalogue: " + (string)it["id"] + " made again from its model"); }
            }
            File.Copy("Assets/Art/Catalogue/catalogue.json", "Assets/Resources/catalogue.json", true);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[Together] catalogue: {n} items made again");
            Debug.Log("[Together] catalogue import finished OK");
        }
        catch (System.Exception e) { Debug.LogError("[Together] catalogue import FAILED: " + e); EditorApplication.Exit(1); }
    }

    public static void ImportAll()
    {
        try { TogetherCatalogue.ImportAll(); Debug.Log("[Together] catalogue import finished OK"); }
        catch (System.Exception e) { Debug.LogError("[Together] catalogue import FAILED: " + e); EditorApplication.Exit(1); }
    }
}
