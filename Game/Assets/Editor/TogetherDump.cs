// Together: writes out the shape of every model in the scene that can't be read in the built game, so the
// flicker test (-tg-flickertest) can look at them too. Only tests use the file (nettest/meshes.bin).
using System.Collections.Generic;
using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class TogetherDump
{
    public static string Full(Transform t)
    {
        string s = t.name;
        for (t = t.parent; t != null; t = t.parent) s = t.name + "/" + s;
        return s;
    }

    public static void Meshes()
    {
        EditorSceneManager.OpenScene(TogetherBuild.ScenePath);
        var done = new HashSet<string>();
        var paths = new Dictionary<string, string>();
        string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "nettest", "meshes.bin"));
        int n = 0, skipped = 0;
        using (var w = new BinaryWriter(File.Create(path)))
        {
            foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var m = mf.sharedMesh;
                if (m == null) continue;
                string key = m.name + "#" + m.vertexCount;
                paths[Full(mf.transform)] = key;
                if (!done.Add(key)) continue;
                if (m.vertexCount > 60000) { skipped++; continue; }
                Vector3[] v;
                try { v = m.vertices; } catch { skipped++; continue; }
                if (v == null || v.Length == 0) { skipped++; continue; }
                w.Write(key);
                w.Write(v.Length);
                foreach (var p in v) { w.Write(p.x); w.Write(p.y); w.Write(p.z); }
                w.Write(m.subMeshCount);
                for (int s = 0; s < m.subMeshCount; s++)
                {
                    var t = m.GetTopology(s) == MeshTopology.Triangles ? m.GetTriangles(s) : new int[0];
                    w.Write(t.Length);
                    foreach (int i in t) w.Write(i);
                }
                n++;
            }
            w.Write("");
            // which thing wears which shape (in the built game, things that never move are joined into one unreadable model)
            w.Write(paths.Count);
            foreach (var kv in paths) { w.Write(kv.Key); w.Write(kv.Value); }
        }
        Debug.Log($"[Together] mesh shapes written for the flicker test: {n} ({skipped} left out) to {path}");
    }
}
