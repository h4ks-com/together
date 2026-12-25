using System;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace Together.Animals
{
    /// <summary>
    /// -tg-animalshots (file) (model,model,...): pictures of animal models as the game draws them (its own look and
    /// light), each standing on the ground by the street, seen from the front quarter and from the side, on one sheet.
    /// For looking at, nothing is measured. Silent like every test; nothing is saved but the picture.
    /// </summary>
    public class AnimalShots : MonoBehaviour
    {
        public static bool Asked() => Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-animalshots") >= 0;

        Vector3? _hold; Quaternion _look;
        void LateUpdate()
        {
            if (_hold == null) return; var me = Together.Media.Radio.LocalPlayer(); var cam = Camera.main; if (me == null || cam == null) return;
            me.transform.position = _hold.Value - (cam.transform.position - me.transform.position); cam.transform.rotation = _look;
        }

        IEnumerator Start()
        {
            var a = Environment.GetCommandLineArgs(); int ai = Array.IndexOf(a, "-tg-animalshots");
            string file = ai + 1 < a.Length ? a[ai + 1] : null;
            string[] models = ai + 2 < a.Length ? a[ai + 2].Split(',') : new string[0];
            yield return new WaitForSeconds(12f);
            if (file == null || models.Length == 0) { Debug.Log("[AnimalShots] done: no file or no models named"); yield break; }
            Creature.Always = true;
            const int TW = 512, TH = 384;
            var sheet = new Texture2D(TW * 2, TH * models.Length, TextureFormat.RGB24, false);
            Vector3 spot = Together.Build.PlanDoc.World(13, 34, 0f);
            if (Physics.Raycast(spot + Vector3.up * 30f, Vector3.down, out var hit, 80f, ~0, QueryTriggerInteraction.Ignore)) spot = hit.point;
            for (int i = 0; i < models.Length; i++)
            {
                string id = models[i].Trim();
                var sp = Species.All.FirstOrDefault(s => s.model == id || (s.models != null && s.models.Contains(id)));
                Creature c = null; GameObject plain = null; float tall = 0.4f, longAs = 0.5f;
                if (sp != null)
                {
                    int seed = 0; for (int k = 0; k < 64 && sp.ModelFor(seed) != id; k++) seed++;
                    c = Creature.Make(sp, seed, 1f);
                }
                if (c != null) { c.transform.position = spot; c.transform.rotation = Quaternion.Euler(0, 180f, 0); plain = c.gameObject; }
                else
                {
                    var prefab = Resources.Load<GameObject>("Catalogue/" + id);
                    if (prefab == null) { Debug.Log("[AnimalShots] no model called " + id); continue; }
                    plain = Instantiate(prefab, spot, Quaternion.identity);
                }
                yield return null; yield return null;
                var rs = plain.GetComponentsInChildren<Renderer>();
                if (rs.Length > 0)
                {
                    var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                    tall = Mathf.Max(0.05f, b.max.y - spot.y); longAs = Mathf.Max(b.size.x, b.size.z);
                    int tris = plain.GetComponentsInChildren<MeshFilter>().Sum(m => m.sharedMesh != null ? m.sharedMesh.triangles.Length / 3 : 0);
                    Debug.Log($"[AnimalShots] {id}: {(c != null ? "as the game stands it (" + sp.name + ")" : "the model alone")}, {tall:0.00} m tall, {longAs:0.00} m long, {tris} triangles, {rs.Length} pieces, materials: {string.Join(", ", rs.SelectMany(r => r.sharedMaterials).Where(m => m != null).Select(m => m.name + (m.mainTexture != null ? " (picture)" : "")).Distinct())}");
                }
                float far = Mathf.Max(tall, longAs) * 1.9f + 0.12f;
                Vector3 aim = spot + Vector3.up * tall * 0.5f;
                for (int v = 0; v < 2; v++)
                {
                    // (the animal faces south: the first picture from its front quarter, the second from its side)
                    Vector3 from = aim + Quaternion.Euler(0, v == 0 ? 215f : 270f, 0) * Vector3.forward * far + Vector3.up * tall * 0.35f;
                    var look = Quaternion.LookRotation(aim - from);
                    _hold = from; _look = look;
                    yield return new WaitForSeconds(i == 0 && v == 0 ? 4f : 0.8f);
                    var cam = Camera.main; var was = cam.targetTexture; float fov = cam.fieldOfView; var rt = new RenderTexture(TW * 2, TH * 2, 24);
                    cam.transform.SetPositionAndRotation(from, look); cam.fieldOfView = 34f; cam.targetTexture = rt; cam.Render(); cam.targetTexture = was; cam.fieldOfView = fov;
                    RenderTexture.active = rt; var tx = new Texture2D(TW * 2, TH * 2, TextureFormat.RGB24, false); tx.ReadPixels(new Rect(0, 0, TW * 2, TH * 2), 0, 0); tx.Apply(); RenderTexture.active = null;
                    var big = tx.GetPixels(); var small = new Color[TW * TH];
                    for (int y = 0; y < TH; y++) for (int x = 0; x < TW; x++)
                        small[y * TW + x] = (big[(y * 2) * TW * 2 + x * 2] + big[(y * 2) * TW * 2 + x * 2 + 1] + big[(y * 2 + 1) * TW * 2 + x * 2] + big[(y * 2 + 1) * TW * 2 + x * 2 + 1]) * 0.25f;
                    sheet.SetPixels(v * TW, (models.Length - 1 - i) * TH, TW, TH, small);
                    Destroy(rt); Destroy(tx);
                }
                Destroy(plain);
                yield return null;
            }
            sheet.Apply();
            System.IO.File.WriteAllBytes(file, sheet.EncodeToPNG());
            _hold = null;
            Debug.Log($"[AnimalShots] done: {models.Length} models pictured to {file}");
        }
    }
}
