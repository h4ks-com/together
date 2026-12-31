// Together: the four moods. Each one sets up its own lights, sky and glow colours, bakes, takes review
// screenshots and stores its baked lighting so the game can switch between them.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Together.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class TogetherMoods
{
    const string LibraryPath = "Assets/Settings/Together_Moods.asset";
    const string MatDir = "Assets/Art/Materials";

    static Color Hex(string hex, float mul = 1f)
    {
        ColorUtility.TryParseHtmlString(hex, out var c);
        return new Color(c.r * mul, c.g * mul, c.b * mul, 1);
    }

    static Color Hdr(string hex, float strength)
    {
        var c = Hex(hex).linear * strength;
        return new Color(c.r, c.g, c.b, 1);
    }

    static Vector3 B(float x, float y, float z) => TogetherBuild.B(x, y, z);

    class Def
    {
        public string name;
        public string ambient; public float ambientMul; public float exposure;
        public string sun; public float sunI; public Vector3 sunTravel;   // Blender-space direction the light travels
        public float lamps;            // how bright the room lamps are (0 = off)
        public string fill; public float fillI;   // daylight (or moonlight) spilling in at the windows
        public float single;           // the one small pool of light in the eerie mood
        public float ceil = 1f;        // how much of the big ceiling lights is on (low at night so lamp pools carry the room)
        public Color cloth;            // light floor for curtains
        public Color flat;             // fill that reaches everywhere, walls or not (MiSide's flat ambient), so no shadow goes black
        public Color lampE, fairyE, windowE, screenE, tvE;
        public string zenith, horizon, ground, cloud, cloudShade, cityNear, cityFar;
        public Color sunSky; public float clouds, windowLit, stars;
    }

    static readonly Def[] Defs =
    {
        new Def {
            name = "eerie", flat = Hdr("#3E6E68", 0.12f), ambient = "#030211", ambientMul = 1f, exposure = 0f, cloth = Hdr("#5E8F88", 0.2f),
            sun = "#2160BE", sunI = 0.0f, sunTravel = new Vector3(0.3f, -0.8f, -0.5f),
            lamps = 0f, fill = "#4E7F78", fillI = 0.13f, single = 0.4f,
            lampE = Color.black, fairyE = Color.black, windowE = Hdr("#16302C", 0.3f), screenE = Hdr("#D8C8FF", 0.85f), tvE = Hdr("#E6D2FF", 1.25f),
            zenith = "#06100F", horizon = "#1E3A36", ground = "#050A0A", cloud = "#21403B", cloudShade = "#0B1716",
            cityNear = "#050908", cityFar = "#0C1A18", sunSky = Hdr("#C8FFE8", 0.6f), clouds = 0.6f, windowLit = 0.02f, stars = 0.2f },
        new Def {
            name = "night", flat = Hdr("#6A73B8", 0.45f), ambient = "#1D2031", ambientMul = 1f, exposure = 0f, ceil = 0.8f, cloth = Hdr("#FFD3A8", 0.3f),
            sun = "#2160BE", sunI = 0.12f, sunTravel = new Vector3(0.3f, -0.8f, -0.55f),
            lamps = 0.85f, fill = "#35509A", fillI = 0.16f, single = 0f,
            lampE = Hdr("#FFC37A", 2.6f), fairyE = Hdr("#FFC866", 7.0f), windowE = Hdr("#223A78", 0.5f), screenE = Hdr("#9FB8FF", 0.9f), tvE = Color.black,
            zenith = "#070B22", horizon = "#2A2A5E", ground = "#0A0A1A", cloud = "#2B2F5C", cloudShade = "#12142E",
            cityNear = "#0E1028", cityFar = "#1B1E44", sunSky = Hdr("#DCE6FF", 1.4f), clouds = 0.35f, windowLit = 0.42f, stars = 1f },
        new Def {
            name = "dusk", flat = Hdr("#8068AD", 1.0f), ambient = "#8068AD", ambientMul = 1f, exposure = 0f, ceil = 0.7f, cloth = Hdr("#FFB088", 0.55f),
            sun = "#FF8200", sunI = 0.45f, sunTravel = new Vector3(0.25f, -0.9f, -0.2f),
            lamps = 0.7f, fill = "#FF9B6B", fillI = 0.5f, single = 0f,
            lampE = Hdr("#FFC37A", 2.2f), fairyE = Hdr("#FFC866", 5.5f), windowE = Hdr("#FF8A5C", 1.5f), screenE = Hdr("#9FB8FF", 0.9f), tvE = Color.black,
            zenith = "#3D3A86", horizon = "#FF8E5A", ground = "#5A3F66", cloud = "#FFB38A", cloudShade = "#8A5C9E",
            cityNear = "#4A356E", cityFar = "#8E5F86", sunSky = Hdr("#FFB060", 2.4f), clouds = 0.5f, windowLit = 0.22f, stars = 0.12f },
        new Def {
            name = "day", flat = Hdr("#E5CABA", 0.45f), ambient = "#E5CABA", ambientMul = 1f, exposure = 0f, cloth = Hdr("#FFF2E6", 0.85f),
            sun = "#FFDECB", sunI = 0.35f, sunTravel = new Vector3(0.35f, -0.75f, -0.5f),
            lamps = 0f, fill = "#E6EEFF", fillI = 1.05f, single = 0f,
            lampE = Hdr("#FFCA79", 0.1f), fairyE = Hdr("#FFD27A", 0.3f), windowE = Hdr("#FFE7C4", 1.15f), screenE = Hdr("#9FB8FF", 0.7f), tvE = Color.black,
            zenith = "#4F93E6", horizon = "#DDEBFA", ground = "#C9BFC9", cloud = "#FFF8F2", cloudShade = "#D9CDE6",
            cityNear = "#9C8FB5", cityFar = "#C9BCD3", sunSky = Hdr("#FFF0DC", 1.8f), clouds = 0.5f, windowLit = 0f, stars = 0f },
    };

    static Light AddLight(Transform parent, string name, LightType type, Vector3 pos, Color color, float intensity, float range, bool shadows = true)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var l = go.AddComponent<Light>();
        l.type = type;
        l.color = color;
        l.intensity = intensity;
        l.range = range;
        l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        l.lightmapBakeType = LightmapBakeType.Baked;
        l.shadowRadius = 0.12f;
        return l;
    }

    static readonly Dictionary<string, Renderer> _found = new Dictionary<string, Renderer>();

    static Renderer Find(string name)
    {
        if (_found.TryGetValue(name, out var r) && r != null) return r;
        r = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(x => x.name == name);
        _found[name] = r;
        return r;
    }

    /// <summary>A light at a lamp object (its shade, bulbs or screen). down shifts it below the shade; outward pushes a
    /// screen's glow out into the room (towards the middle of the room it is in).</summary>
    static void Lamp(Transform root, string objectName, Color colour, float intensity, float range, float down, bool shadows = true, float outward = 0f)
    {
        var r = Find(objectName);
        if (r == null) { Debug.LogWarning("[Together] no lamp object " + objectName); return; }
        var p = r.bounds.center + Vector3.up * down;
        if (outward > 0)
        {
            var room = HouseData.Rooms().Where(x => !x.Outdoor && x.Bounds.Contains(p)).OrderBy(x => x.W * x.D).FirstOrDefault();
            if (room != null)
            {
                var toMiddle = room.Centre(p.y - TogetherBuild.B(0, 0, room.z).y) - p;
                toMiddle.y = 0;
                p += toMiddle.normalized * outward;
            }
        }
        AddLight(root, "Lamp_" + objectName, LightType.Point, p, colour, intensity, range, shadows);
    }

    static MoodLibrary Library()
    {
        var lib = AssetDatabase.LoadAssetAtPath<MoodLibrary>(LibraryPath);
        if (lib == null)
        {
            lib = ScriptableObject.CreateInstance<MoodLibrary>();
            AssetDatabase.CreateAsset(lib, LibraryPath);
        }
        Material M(string n) => AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/{n}.mat");
        lib.lampMaterials = new[] { "lamp_shade", "lamp_shade_pink", "lamp_bulb", "lamp_shade_lit", "lamp_shade_pink_lit" }.Select(M).Where(x => x != null).ToArray();
        lib.fairyMaterials = new[] { "fairy_light" }.Select(M).Where(x => x != null).ToArray();
        lib.windowMaterials = new[] { "glass_window", "glass_skylight" }.Select(M).Where(x => x != null).ToArray();
        lib.screenMaterials = new[] { "pc_screen" }.Select(M).Where(x => x != null).ToArray();
        lib.tvMaterials = new[] { "tv_screen" }.Select(M).Where(x => x != null).ToArray();
        lib.sky = M("_Sky");
        if (lib.moods == null || lib.moods.Length != Defs.Length)
            lib.moods = Defs.Select(d => new Mood { name = d.name }).ToArray();
        return lib;
    }

    static void Fill(Mood m, Def d)
    {
        m.name = d.name;
        m.ambient = Hex(d.ambient, d.ambientMul);
        m.exposure = d.exposure;
        m.lampEmission = d.lampE; m.fairyEmission = d.fairyE; m.windowEmission = d.windowE; m.screenEmission = d.screenE; m.tvEmission = d.tvE; m.clothLight = d.cloth; m.flatLight = d.flat;
        m.zenith = Hex(d.zenith); m.horizon = Hex(d.horizon); m.ground = Hex(d.ground);
        m.cloudColor = Hex(d.cloud); m.cloudShade = Hex(d.cloudShade); m.cityNear = Hex(d.cityNear); m.cityFar = Hex(d.cityFar);
        m.sunColor = d.sunSky;
        m.sunDir = -B(d.sunTravel.x, d.sunTravel.y, d.sunTravel.z).normalized;
        m.cloudAmount = d.clouds; m.windowLit = d.windowLit; m.stars = d.stars;
    }

    /// <summary>Rebuilds the scene's lights and colours for one mood.</summary>
    static void Apply(Def d, MoodLibrary lib)
    {
        var old = GameObject.Find("Lighting");
        if (old != null) Object.DestroyImmediate(old);
        var root = new GameObject("Lighting").transform;

        if (d.sunI > 0)
        {
            var sun = AddLight(root, "Sun", LightType.Directional, Vector3.up * 10, Hex(d.sun), d.sunI, 0);
            sun.lightmapBakeType = LightmapBakeType.Mixed;      // baked on the house, live on furniture: moved things cast real sun shadows
            sun.transform.rotation = Quaternion.LookRotation(B(d.sunTravel.x, d.sunTravel.y, d.sunTravel.z).normalized);
            sun.shadowAngle = d.name == "day" ? 1.2f : 4f;
            RenderSettings.sun = sun;
        }

        var rooms = HouseData.Rooms();
        Color warm = Hex("#FFDDB8"), amber = Hex("#FFC37A"), pink = Hex("#FFD3CC"), fairy = Hex("#FFC866"), cool = Hex("#F2F6FF");
        float k = d.lamps;

        // the house's own ceiling lights: a few across every big room, one in each small one. With no daylight down
        // there, the basement, the stairs and the inner halls keep theirs on by day too (not in the eerie mood).
        foreach (var r in rooms)
        {
            if (r.Outdoor) continue;
            bool windowless = r.storey == "B" || r.kind == "hall" || r.kind == "stair";
            float on = d.name == "eerie" ? 0f : k > 0 ? k * Mathf.Max(d.ceil, windowless ? 0.6f : 0.35f) : windowless ? 0.75f : 0f;
            if (r.kind == "locked") on *= 0.35f;
            if (on <= 0) continue;
            var colour = r.id == "U_Her" ? pink : r.id.Contains("Bath") || r.id.Contains("Laundry") ? Hex("#F6FFF9") : r.id == "B_Cinema" ? Hex("#FFC9A8") : warm;
            if (r.kind == "stair")
            {
                StairLights(root, r, warm, 0.9f * Mathf.Max(on, 0.6f));
                continue;
            }
            // the ambient lights the room; ceiling lights are a soft lift, one per 9 m or so (MiSide lights a whole room with
            // one); the basement has no daylight at all, so one per 6 m there
            float every = r.storey == "B" ? 6f : 9f;
            int nx = Mathf.Max(1, Mathf.RoundToInt(r.W / every)), ny = Mathf.Max(1, Mathf.RoundToInt(r.D / every));
            float each = 1.0f;
            float up = r.kind == "attic" ? 2.7f : r.h - 0.45f;
            for (int ix = 0; ix < nx; ix++)
                for (int iy = 0; iy < ny; iy++)
                    AddLight(root, $"{r.id}_Ceiling_{ix}{iy}", LightType.Point, r.At((ix + 0.5f) / nx, (iy + 0.5f) / ny, up), colour, each * on, 10f, true);
        }

        // the lamps that came from the flat, wherever their furniture now stands
        if (k > 0)
        {
            Lamp(root, "FloorLamp_Shade", amber, 1.1f * k, 5.5f, -0.1f);
            Lamp(root, "ChestLamp_Shade", amber, 0.6f * k, 3.5f, 0.1f);
            Lamp(root, "DeskLamp_Shade", amber, 0.6f * k, 3f, -0.1f);
            Lamp(root, "Hall_TableLamp_Shade", amber, 0.6f * k, 3.5f, 0f);
            Lamp(root, "Bedroom_FloorLamp_Shade", amber, 0.8f * k, 4.5f, -0.1f);
            Lamp(root, "Kitchen_Pendant_1_Shade", warm, 1.1f * k * Mathf.Max(d.ceil, 0.6f), 8f, -0.25f);
            Lamp(root, "Kitchen_Pendant_2_Shade", warm, 0.7f * k, 6f, -0.25f);
            Lamp(root, "Bedroom_Pendant_1_Shade", pink, 0.9f * k * Mathf.Max(d.ceil, 0.5f), 8f, -0.25f);
            Lamp(root, "Bedroom_Pendant_2_Shade", pink, 0.75f * k * Mathf.Max(d.ceil, 0.5f), 8f, -0.25f);
            Lamp(root, "CeilingLamp_Living_Shade", warm, 1.0f * k * d.ceil, 9f, -0.3f);
            Lamp(root, "Hall_CeilingLamp_Shade", warm, 0.6f * k, 6f, -0.3f);
            Lamp(root, "Bath_MirrorLamp_Shade", Hex("#F6FFF9"), 0.5f * k, 3f, -0.1f);
            Lamp(root, "FairyLights_Nook_Bulbs", fairy, 0.9f * k, 4.5f, -0.2f, false);
            Lamp(root, "FairyLights_Wall_Bulbs", fairy, 0.6f * k, 4.5f, -0.2f, false);
            Lamp(root, "TV_Screen", Hex("#B9C8FF"), 0.5f * k, 4.5f, 0f, true, 0.6f);
            var string_ = Find("Balcony_Lights_Bulbs");
            if (string_ != null)
            {
                var b = string_.bounds;
                for (int i = 0; i < 4; i++)
                    AddLight(root, "Terrace_String_" + i, LightType.Point, new Vector3(Mathf.Lerp(b.min.x, b.max.x, (i + 0.5f) / 4), b.center.y - 0.2f, b.center.z), fairy, 0.55f * k, 4.5f, false);
            }
        }

        // light spilling in at every window, and down from the roof windows
        var fill = Hex(d.fill);
        var byId = rooms.ToDictionary(r => r.id);
        foreach (var w in HouseData.Windows())
        {
            if (!byId.TryGetValue(w.room, out var r)) continue;
            // a weak, wide wash from each window, set well into the room (not against the wall, which made bright circles)
            float strength = Mathf.Clamp(w.Area / 2.4f, 0.5f, 1.5f);
            AddLight(root, "Fill_" + (w.name ?? w.room + w.side + w.at.ToString("0")), LightType.Point, w.Inside(r, 2.5f), fill, 0.15f * strength * d.fillI, 11f, false);
        }
        int n = 0;
        foreach (var (c, inward, area) in HouseData.RoofWindows())
            AddLight(root, "Fill_RoofWindow_" + n++, LightType.Point, c + inward * 2.0f, fill, 0.15f * d.fillI, 10f, false);
        var sliding = Find("Balcony_DoorLeaf_1");
        if (sliding != null)
            AddLight(root, "Fill_TerraceDoor", LightType.Point, sliding.bounds.center + TogetherBuild.B(0, -2.5f, 0), fill, 0.2f * d.fillI, 12f, false);

        if (d.single > 0)   // eerie: one small pool of light by the sofa, the PC left on in her room, the TV, and the locked door
        {
            var sofa = Find("Sofa_U");
            if (sofa != null) AddLight(root, "Single", LightType.Point, sofa.bounds.center + Vector3.up * 0.9f, Hex("#F2F0FF"), 0.5f, 1.5f);
            Lamp(root, "PC_Screen", Hex("#9FB8FF"), 0.35f, 3.0f, 0f, true, 0.4f);
            Lamp(root, "TV_Screen", Hex("#D9C2FF"), 0.7f, 5f, 0f, true, 0.6f);
            var locked = Find("Door_Locked_Leaf");
            if (locked != null)
            {
                var b = locked.bounds;
                AddLight(root, "LockedDoor_Glow", LightType.Point, new Vector3(b.center.x + 0.35f, b.min.y + 0.12f, b.center.z), Hex("#FF1F3D"), 0.42f, 1.7f);
            }
            var hers = Find("Door_Bedroom_Leaf");
            if (hers != null)
            {
                var b = hers.bounds;
                AddLight(root, "Bedroom_Wrong", LightType.Point, new Vector3(b.center.x - 0.3f, b.min.y + 0.2f, b.center.z), Hex("#FF2A6A"), 0.3f, 2.2f);
            }
        }
        else
        {
            Lamp(root, "PC_Screen", Hex("#9FB8FF"), 0.15f, 2.5f, 0f, false, 0.4f);
        }

        foreach (var go in EerieObjects()) go.SetActive(d.name == "eerie");
        var mood = lib.Find(d.name);
        Fill(mood, d);
        lib.ApplyColours(mood);
        RenderSettings.skybox = lib.sky;
        RenderSettings.fog = false;
        EditorUtility.SetDirty(lib);
    }

    /// <summary>Lights all the way up the stairwell: over each foyer, over the middle of both flights and over each
    /// landing, so no stretch of the stairs is left in the dark. The layout follows h01_house.py's staircase (stair
    /// section of house_plan.json): flight 1 climbs north up the west lane to a landing, flight 2 climbs south up the
    /// east lane to the next storey's foyer.</summary>
    static void StairLights(Transform root, HouseData.Room r, Color colour, float intensity)
    {
        const float foyer = 2.4f, tread = 0.28f, wall = 0.1f;
        const int risers = 18;
        float[] storeys = { -3.3f, 0f, 3.3f, 6.4f };
        float yF = r.y0 + foyer, yL = yF + (risers / 2 - 1) * tread, yTop = r.y1 - wall;
        float spine = (r.x0 + r.x1) / 2, west = (r.x0 + wall + spine) / 2, east = (spine + r.x1 - wall) / 2;
        for (int i = 0; i < storeys.Length; i++)
        {
            float z0 = storeys[i];
            AddLight(root, $"Stair_Foyer_{i}", LightType.Point, TogetherBuild.B(spine, (r.y0 + yF) / 2, z0 + 2.3f), colour, intensity, 5f);
            if (i == storeys.Length - 1) break;
            float H = storeys[i + 1] - z0, zl = z0 + H / 2;
            float midY = (yF + yL) / 2;
            AddLight(root, $"Stair_Flight1_{i}", LightType.Point, TogetherBuild.B(west, midY, z0 + H / 4 + 1.9f), colour, intensity, 4.5f);
            AddLight(root, $"Stair_Landing_{i}", LightType.Point, TogetherBuild.B(spine, (yL + yTop) / 2, zl + 2.0f), colour, intensity, 4.5f);
            AddLight(root, $"Stair_Flight2_{i}", LightType.Point, TogetherBuild.B(east, midY, zl + H / 4 + 1.9f), colour, intensity, 4.5f);
        }
    }

    /// <summary>Reflection probes so mirrors show the room.</summary>
    static void BuildReflectionProbes()
    {
        if (GameObject.Find("ReflectionProbes") != null) return;
        var root = new GameObject("ReflectionProbes").transform;
        var rooms = HouseData.Rooms().Where(r => !r.Outdoor && r.kind != "stair")
            .Select(r => (r.id, r.Centre(Mathf.Min(1.5f, r.h / 2)), new Vector3(r.W, r.h, r.D))).ToList();
        foreach (var (name, pos, size) in rooms)
        {
            var go = new GameObject("Probe_" + name);
            go.transform.SetParent(root, false);
            go.transform.position = pos;
            var p = go.AddComponent<ReflectionProbe>();
            p.mode = ReflectionProbeMode.Baked;
            p.size = size;
            p.boxProjection = true;
            p.resolution = 256;
            p.hdr = true;
            p.clearFlags = ReflectionProbeClearFlags.Skybox;
            p.nearClipPlane = 0.05f;
        }
    }

    public static void ApplyDayInScene()
    {
        var lib = Library();
        BuildReflectionProbes();
        Apply(Defs.Last(), lib);
    }

    /// <summary>Bakes every mood (day last, so the saved scene is the day scene), with screenshots of each.</summary>
    public static void BakeAll()
    {
        var lib = Library();
        BuildReflectionProbes();
        var scenePath = SceneManagerPath();
        foreach (var d in Defs)
        {
            Apply(d, lib);
            TogetherBuild.Bake();
            Store(lib.Find(d.name));
            TogetherBuild.Screenshots(d.name);
        }

        var ctl = Object.FindFirstObjectByType<MoodController>();
        if (ctl == null) ctl = new GameObject("Moods").AddComponent<MoodController>();
        ctl.library = lib;
        ctl.look = GameObject.Find("Look").GetComponent<Volume>();
        ctl.startMood = "day";
        ctl.eerieOnly = EerieObjects();
        ctl.dayOnly = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(t => t.name.StartsWith("DayOnly_")).Select(t => t.gameObject).ToArray();
        EditorUtility.SetDirty(lib);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkAllScenesDirty();
        EditorSceneManager.SaveOpenScenes();
        Debug.Log($"[Together] moods baked: {string.Join(", ", lib.moods.Select(m => $"{m.name}({m.lightmaps.Length} maps, {m.probes.Length} probes)"))}");
    }

    static GameObject[] EerieObjects()
    {
        // the whole scene: some eerie things now sit inside furniture groups, not under the house
        return Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(t => t.name.StartsWith("Eerie_")).Select(t => t.gameObject).ToArray();
    }

    static string SceneManagerPath() => UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;

    static void Store(Mood m)
    {
        var dir = $"Assets/Lighting/{m.name}";
        Directory.CreateDirectory(dir);
        AssetDatabase.Refresh();
        var maps = new List<Texture2D>();
        var src = LightmapSettings.lightmaps;
        for (int i = 0; i < src.Length; i++)
        {
            var from = AssetDatabase.GetAssetPath(src[i].lightmapColor);
            var to = $"{dir}/Lightmap-{i}{Path.GetExtension(from)}";
            AssetDatabase.DeleteAsset(to);
            if (!AssetDatabase.CopyAsset(from, to)) throw new System.Exception($"could not copy {from} to {to}");
            maps.Add(AssetDatabase.LoadAssetAtPath<Texture2D>(to));
        }
        m.lightmaps = maps.ToArray();
        m.probes = LightmapSettings.lightProbes != null ? LightmapSettings.lightProbes.bakedProbes.ToArray() : new SphericalHarmonicsL2[0];
    }
}
