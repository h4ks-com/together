using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Together.Build
{
    /// <summary>
    /// The terrace outside the living room's sliding door came from the old flat's balcony as one fixed set: its bench,
    /// table, stools, potted plants and the planters on the rail could not be picked or moved in build mode, and the
    /// bench stood right across the sliding door. Here each becomes a piece of the house's own furniture (key
    /// "F:Balcony_..."), movable like the sofa, and the bench and the table with its stools stand along the terrace
    /// clear of the door. The deck, the railing and the string lights stay part of the house.
    /// </summary>
    public static class BalconyPieces
    {
        // which meshes make each piece, and how far (in plan metres, x along the terrace) it stands from where it was
        static readonly (string key, string label, string[] parts, float dx, float dy)[] Pieces =
        {
            ("Balcony_Bench", "terrace bench", new[] { "Balcony_Bench", "Balcony_BenchCushion", "Balcony_Pillow_1", "Balcony_Pillow_2" }, -4.75f, 0f),
            ("Balcony_Table", "terrace table", new[] { "Balcony_Table" }, -5.4f, 0f),
            ("Balcony_Stool_1", "terrace stool", new[] { "Balcony_Stool_1" }, -5.4f, 0f),
            ("Balcony_Stool_2", "terrace stool", new[] { "Balcony_Stool_2" }, -5.4f, 0f),
            ("Balcony_Plant_1", "potted plant", new[] { "Balcony_Plant_1" }, 0f, 0f),
            ("Balcony_Plant_2", "potted plant", new[] { "Balcony_Plant_2" }, 0f, 0f),
            ("Balcony_Plant_3", "potted plant", new[] { "Balcony_Plant_3" }, 3.2f, 0f),
            ("Planter_1", "planter box", new[] { "Planter_1" }, 0f, 0f),
            ("Planter_2", "planter box", new[] { "Planter_2" }, 0f, 0f),
            ("Planter_3", "planter box", new[] { "Planter_3" }, 0f, 0f),
            ("Planter_4", "planter box", new[] { "Planter_4" }, 0f, 0f),
        };

        static bool _done;

        public static void Make()
        {
            // (the string lights are nothing to bump your head on when you jump the railing)
            foreach (var c in Object.FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (c.name.StartsWith("Balcony_Lights")) c.enabled = false;
            if (_done) return;
            _done = true;
            var byName = new Dictionary<string, Transform>();
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (!byName.ContainsKey(r.name) && r.GetComponentInParent<Placed>() == null) byName[r.name] = r.transform;
            var holder = GameObject.Find("Furniture") ?? new GameObject("Furniture");
            int made = 0;
            foreach (var (key, label, parts, dx, dy) in Pieces)
            {
                if (Placed.All.ContainsKey("F:" + key)) continue;
                var members = parts.Where(byName.ContainsKey).Select(n => byName[n]).ToList();
                if (members.Count == 0) continue;
                var rs = members.Select(m => m.GetComponent<Renderer>()).Where(r => r != null).ToList();
                var b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                var parent = new GameObject("Furn_" + key);
                parent.SetActive(false);      // (Placed reads its home in Awake: only once it stands where it belongs)
                parent.transform.SetParent(holder.transform, false);
                parent.transform.position = new Vector3(b.center.x, b.min.y, b.center.z);
                foreach (var m in members) m.SetParent(parent.transform, true);
                var shift = PlanDoc.World(dx, dy, 0) - PlanDoc.World(0, 0, 0);
                parent.transform.position += shift;
                // something to hold on to for picking it in build mode, sitting on it and walking into it
                foreach (var m in members)
                    if (m.GetComponent<Collider>() == null && m.GetComponent<MeshFilter>() != null)
                        m.gameObject.AddComponent<MeshCollider>();
                var placed = parent.AddComponent<Placed>();
                placed.key = "F:" + key;
                placed.label = label;
                parent.SetActive(true);
                made++;
            }
            Debug.Log($"[House] the terrace's furniture can be moved in build mode ({made} pieces); the bench and the table stand clear of the sliding door");
        }
    }
}
