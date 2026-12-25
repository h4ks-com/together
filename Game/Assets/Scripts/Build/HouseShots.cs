using System;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace Together.Build
{
    /// <summary>
    /// -tg-houseshots (file) (how many): pictures of the street's houses from outside as the game draws them: each from
    /// across its front corner, and close at its front wall, on one sheet. Counts what each house is made of. For looking
    /// at; silent like every test; nothing is saved but the picture.
    /// </summary>
    public class HouseShots : MonoBehaviour
    {
        public static bool Asked() => Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-houseshots") >= 0;

        Vector3? _hold; Quaternion _look;
        void LateUpdate()
        {
            if (_hold == null) return; var me = Together.Media.Radio.LocalPlayer(); var cam = Camera.main; if (me == null || cam == null) return;
            me.transform.position = _hold.Value - (cam.transform.position - me.transform.position); cam.transform.rotation = _look;
        }

        IEnumerator Start()
        {
            var a = Environment.GetCommandLineArgs(); int ai = Array.IndexOf(a, "-tg-houseshots");
            string file = ai + 1 < a.Length ? a[ai + 1] : null;
            int many = 3; if (ai + 2 < a.Length) int.TryParse(a[ai + 2], out many);
            // (with "only words" after the number: the plots whose name has those words in it)
            int oi = Array.IndexOf(a, "only"); string only = oi > ai && oi + 1 < a.Length ? a[oi + 1].ToLowerInvariant() : null;
            yield return new WaitForSeconds(14f);
            // (with "minute N" after the number: the day's clock held at that minute of its hour; 47 is night)
            int mi = Array.IndexOf(a, "minute");
            if (mi > ai && mi + 1 < a.Length && float.TryParse(a[mi + 1], out float minute))
            {
                Together.World.DayCycle.TestMinute = minute; Together.World.DayCycle.On = true;
                var moods = FindFirstObjectByType<Together.World.MoodController>(); if (moods != null) moods.Set("auto");
                yield return new WaitForSeconds(3f);
            }
            var plots = Street.Doc == null ? new System.Collections.Generic.List<StreetDoc.Plot>() : Street.Doc.plots.Where(p => Street.HouseOf(p.id) != null && (only == null || p.name.ToLowerInvariant().Contains(only))).Take(many).ToList();
            // (with "home" after the number: the first house too, seen from its street side)
            var home = Array.IndexOf(a, "home") > ai ? GameObject.Find("Your house") : null;
            if (home != null)
            {
                var hb = new Bounds(); bool any = false;
                foreach (var r in home.GetComponentsInChildren<MeshRenderer>()) { if (!any) hb = r.bounds; else hb.Encapsulate(r.bounds); any = true; }
                Vector2 c = PlanDoc.Plan(hb.center);
                plots.Insert(0, new StreetDoc.Plot { id = "(home)", name = "The first house", x0 = c.x - 1, x1 = c.x + 1, y0 = c.y - 1, y1 = c.y + 1, face = 'S' });
            }
            if (file == null || plots.Count == 0) { Debug.Log("[HouseShots] done: no file, or no houses on the street"); yield break; }
            const int TW = 640, TH = 480;
            var sheet = new Texture2D(TW * 2, TH * plots.Count, TextureFormat.RGB24, false);
            for (int i = 0; i < plots.Count; i++)
            {
                var p = plots[i]; var house = p.id == "(home)" ? home : Street.HouseOf(p.id);
                var rs = house.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled).ToArray();
                var outside = rs.Where(r => (r.name.StartsWith("Facade") || r.name.StartsWith("Roof")) && r.bounds.max.y > 0.5f).ToArray();      // (what stands above the ground)
                if (outside.Length == 0) { Debug.Log("[HouseShots] " + p.name + ": nothing of its outside is drawn"); continue; }
                var b = outside[0].bounds; foreach (var r in outside) b.Encapsulate(r.bounds);
                b.SetMinMax(new Vector3(b.min.x, Mathf.Max(b.min.y, -0.2f), b.min.z), b.max);
                int tris = rs.Sum(r => { var m = r.GetComponent<MeshFilter>()?.sharedMesh; return m != null ? (int)(m.GetIndexCount(0) / 3) : 0; });
                Debug.Log($"[HouseShots] {p.name} ({p.id}): wall {p.wall}, roof {p.roof}, {b.size.x:0.0} x {b.size.z:0.0} m, {b.size.y:0.0} m tall, {rs.Length} pieces, about {tris} triangles; " +
                          $"dressings {rs.Count(r => r.name.EndsWith("_dressing"))}, stone at openings {rs.Count(r => r.name.StartsWith("Facade_stone_"))}, gutters {rs.Count(r => r.name == "Roof_gutters")}, chimney {rs.Count(r => r.name == "Roof_chimney")}, " +
                          $"materials outside: {string.Join(", ", outside.SelectMany(r => r.sharedMaterials).Where(m => m != null).Select(m => m.name + ":" + m.GetFloat("_Pattern")).Distinct())}");
                Vector3 outW = PlanDoc.World(p.Out.x, p.Out.y, 0) - PlanDoc.World(0, 0, 0), sideW = Vector3.Cross(Vector3.up, outW);
                float halfOut = Mathf.Abs(Vector3.Dot(b.extents, new Vector3(Mathf.Abs(outW.x), 0, Mathf.Abs(outW.z)))), halfSide = Mathf.Abs(Vector3.Dot(b.extents, new Vector3(Mathf.Abs(sideW.x), 0, Mathf.Abs(sideW.z))));
                for (int v = 0; v < 2; v++)
                {
                    Vector3 aim, from;
                    if (v == 0) { aim = b.center; from = b.center + outW * (halfOut + b.size.magnitude * 0.85f) + sideW * (halfSide + 3f) + Vector3.up * (1.7f - b.center.y + b.min.y + 1.2f); }
                    else
                    {
                        // at the front door (the gate is in line with it), from the path, a little to one side
                        Vector3 gate = PlanDoc.World(p.Gate.x, p.Gate.y, 0);
                        aim = gate - outW * (Vector3.Dot(gate - b.center, outW) - halfOut); aim.y = b.min.y + 1.55f; aim -= sideW * 0.9f;
                        from = aim + outW * 5.2f - sideW * 2.4f + Vector3.up * 0.25f;
                        if (Array.IndexOf(a, "near") > ai) { aim += sideW * 0.9f; from = aim + outW * 2.6f + Vector3.up * 0.1f; }      // (close at the door itself)
                    }
                    var look = Quaternion.LookRotation(aim - from);
                    _hold = from; _look = look;
                    yield return new WaitForSeconds(i == 0 && v == 0 ? 5f : 1.5f);
                    var cam = Camera.main; var was = cam.targetTexture; float fov = cam.fieldOfView; var rt = new RenderTexture(TW * 2, TH * 2, 24);
                    cam.transform.SetPositionAndRotation(from, look); cam.fieldOfView = v == 0 ? 46f : 55f; cam.targetTexture = rt; cam.Render(); cam.targetTexture = was; cam.fieldOfView = fov;
                    RenderTexture.active = rt; var tx = new Texture2D(TW * 2, TH * 2, TextureFormat.RGB24, false); tx.ReadPixels(new Rect(0, 0, TW * 2, TH * 2), 0, 0); tx.Apply(); RenderTexture.active = null;
                    var big = tx.GetPixels(); var small = new Color[TW * TH];
                    for (int y = 0; y < TH; y++) for (int x = 0; x < TW; x++)
                        small[y * TW + x] = (big[(y * 2) * TW * 2 + x * 2] + big[(y * 2) * TW * 2 + x * 2 + 1] + big[(y * 2 + 1) * TW * 2 + x * 2] + big[(y * 2 + 1) * TW * 2 + x * 2 + 1]) * 0.25f;
                    sheet.SetPixels(v * TW, (plots.Count - 1 - i) * TH, TW, TH, small);
                    Destroy(rt); Destroy(tx);
                }
            }
            sheet.Apply();
            System.IO.File.WriteAllBytes(file, sheet.EncodeToPNG());
            _hold = null;
            Debug.Log($"[HouseShots] done: {plots.Count} houses pictured to {file}");
        }
    }
}
