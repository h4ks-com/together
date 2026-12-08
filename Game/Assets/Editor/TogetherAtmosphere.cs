// Together: the air in the house. By day, soft shafts of sunlight drift in at every window; in every room, faint dust
// floats in the light. (The idea, sizes and rates follow what YeastMode read from MiSide's rooms; nothing is copied.)
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class TogetherAtmosphere
{
    const string DotPath = "Assets/Art/Generated/soft_dot.png";
    const string MatPath = "Assets/Art/Generated/_Atmosphere.mat";

    static Material Mat()
    {
        if (!File.Exists(DotPath))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(DotPath));
            var t = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(32, 32)) / 32f;
                    float a = Mathf.Clamp01(1f - d);
                    t.SetPixel(x, y, new Color(1, 1, 1, a * a * (3 - 2 * a)));
                }
            File.WriteAllBytes(DotPath, t.EncodeToPNG());
            AssetDatabase.ImportAsset(DotPath);
            var imp = (TextureImporter)AssetImporter.GetAtPath(DotPath);
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = true;
            imp.SaveAndReimport();
        }
        var m = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        if (m == null) { m = new Material(Shader.Find("Sprites/Default")); AssetDatabase.CreateAsset(m, MatPath); }
        m.shader = Shader.Find("Sprites/Default");
        m.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(DotPath);
        EditorUtility.SetDirty(m);
        return m;
    }

    static ParticleSystem System(Transform parent, string name, Vector3 at, Quaternion rot)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(at, rot);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.playOnAwake = true;
        main.prewarm = true;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = Mat();
        return ps;
    }

    public static void Build()
    {
        var old = GameObject.Find("Atmosphere");
        if (old != null) Object.DestroyImmediate(old);
        var root = new GameObject("Atmosphere").transform;
        var rooms = HouseData.Rooms().ToDictionary(r => r.id);
        int shafts = 0, dust = 0;

        // shafts of daylight at the windows
        foreach (var w in HouseData.Windows())
        {
            if (!rooms.TryGetValue(w.room, out var r) || r.storey == "B") continue;
            var inside = w.Inside(r, 0.45f);
            var outward = w.Inside(r, 0f) - w.Inside(r, 1f);
            outward.y = 0;
            outward.Normalize();
            var into = -outward;
            // the light comes in from high outside, slanting down into the room
            var dir = (into * 1f + Vector3.down * 0.55f).normalized;
            var ps = System(root, "DayOnly_Shaft_" + shafts, inside, Quaternion.LookRotation(dir, Vector3.up));
            var main = ps.main;
            main.startLifetime = 6f;
            main.startSpeed = 0.1f;
            main.startSize3D = false;
            main.startSize = 1f;
            main.startColor = new Color(1f, 0.96f, 0.8f, 0.15f);
            main.maxParticles = 80;
            var em = ps.emission;
            em.rateOverTime = 10f * Mathf.Clamp(w.w / 1.6f, 0.6f, 2f);
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(w.w * 0.9f, (w.zt - w.zb) * 0.8f, 0.2f);
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                      new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.3f), new GradientAlphaKey(1, 0.7f), new GradientAlphaKey(0, 1) });
            col.color = g;
            var rend = ps.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Stretch;
            rend.lengthScale = 3f;
            rend.velocityScale = 0f;
            shafts++;
        }

        // dust floating in every room
        foreach (var r in rooms.Values)
        {
            if (r.Outdoor || r.kind == "stair") continue;
            var ps = System(root, "Dust_" + r.id, r.Centre(Mathf.Min(r.h, 3f) / 2f), Quaternion.identity);
            var main = ps.main;
            float rate = Mathf.Clamp(50f * r.W * r.D / 60f, 10f, 150f);      // (half what it was: Valerie found it too much; Air.cs sets the same at run time)
            main.startLifetime = 6f;
            main.startSpeed = 0f;
            main.startSize = 0.025f;
            main.startColor = new Color(1f, 1f, 1f, 0.2f);
            main.maxParticles = Mathf.CeilToInt(rate * 6.5f);
            var em = ps.emission;
            em.rateOverTime = rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(r.W * 0.95f, Mathf.Min(r.h, 3f) * 0.9f, r.D * 0.95f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.03f;
            noise.frequency = 0.3f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                      new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.2f), new GradientAlphaKey(1, 0.8f), new GradientAlphaKey(0, 1) });
            col.color = g;
            dust++;
        }

        // the mood switches the shafts on by day only
        var ctl = Object.FindFirstObjectByType<Together.World.MoodController>();
        if (ctl != null) ctl.dayOnly = root.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("DayOnly_")).Select(t => t.gameObject).ToArray();
        Debug.Log($"[Together] atmosphere: {shafts} window shafts, dust in {dust} rooms");
    }
}
