using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Together.Build;
using Together.Net;
using Together.World;

namespace Together.Town
{
    /// <summary>Pictures of the big land for somebody to look at (-tg-landshots "folder"): for each part of it, from a place
    /// that shows it well (tried by the lie of the land: near ground, far ground, the most skyline). Silent, nothing saved
    /// but the pictures.</summary>
    [DefaultExecutionOrder(10000)]
    public class LandShots : MonoBehaviour
    {
        public static string Role() { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-tg-landshots"); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        Vector3? _hold; Quaternion _look;
        void LateUpdate()
        {
            if (_hold == null) return; var me = Media.Radio.LocalPlayer(); var cam = Camera.main; if (me == null || cam == null) return;
            me.transform.position = _hold.Value - (cam.transform.position - me.transform.position); cam.transform.SetPositionAndRotation(_hold.Value, _look);
        }
        static float Top(float x, float z) => Mathf.Max(BigLand.At(x, z), TownPlan.Sea);

        /// <summary>The best of many places within some way of a spot, a little over the ground, to see the land from.</summary>
        static (Vector3 eye, Vector3 at) Best(Vector3 near, float reach, float lift, System.Random rnd)
        {
            float best = -1e9f; Vector3 eye = near, to = near + Vector3.forward;
            for (int k = 0; k < 70; k++)
            {
                float a = (float)rnd.NextDouble() * 6.2832f, r = Mathf.Sqrt((float)rnd.NextDouble()) * reach; float x = near.x + Mathf.Cos(a) * r, z = near.z + Mathf.Sin(a) * r; var e = new Vector3(x, Top(x, z) + lift, z);
                for (int d = 0; d < 12; d++)
                {
                    float dir = d * Mathf.PI / 6f, score = 0, low = 1e9f, high = -1e9f;
                    for (int f = -2; f <= 2; f++)
                    {
                        float b = dir + f * 0.22f, cx = Mathf.Cos(b), cz = Mathf.Sin(b), up = -9f, seen = 0; int steps = 0;
                        for (float s = 20; s < 5200; s *= 1.16f) { float t = (Top(x + cx * s, z + cz * s) - e.y) / s; if (t > up) { up = t; seen = s; steps++; } }
                        low = Mathf.Min(low, up); high = Mathf.Max(high, up); score += Mathf.Min(up, 0.3f) * 5f + Mathf.Log(seen / 200f) * 0.35f + steps * 0.05f - (up > 0.42f ? 4f : 0f);
                    }
                    score += (high - low) * 6f; if (score > best) { best = score; eye = e; to = e + new Vector3(Mathf.Cos(dir), Mathf.Clamp((high + low) * 0.25f - 0.05f, -0.25f, 0.12f), Mathf.Sin(dir)) * 100f; }
                }
            }
            return (eye, to);
        }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; string folder = Role(); float t0 = Time.realtimeSinceStartup;
            while (!Town.Ready && Time.realtimeSinceStartup - t0 < 300) yield return null;
            if (!Town.Ready || !Ground.HasBig) { Debug.Log("[LandShots] done: no land"); yield break; }
            System.IO.Directory.CreateDirectory(folder); yield return new WaitForSeconds(5f);
            var me = Media.Radio.LocalPlayer(); NetGame.AutoWalkPaused = true; me.aiDriven = true; var cc = me.GetComponent<CharacterController>(); if (cc != null) cc.enabled = false; me.enabled = false;
            Camera.main.transform.SetParent(null, true); DayCycle.TestMinute = Minute(); { var av = System.Environment.GetCommandLineArgs(); int wi = System.Array.IndexOf(av, "-tg-weather"); if (wi >= 0 && wi + 1 < av.Length && float.TryParse(av[wi + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float wh)) Weather.Hold = wh; } Camera.main.fieldOfView = 60; yield return new WaitForSeconds(3f);
            var rnd = new System.Random(5); var views = new List<(string, Vector3, Vector3)>();
            void See(string name, float u, float v, float reach, float lift) { var (e, a) = Best(new Vector3(u * 1000, 0, -v * 1000), reach, lift, rnd); views.Add((name, e, a)); }
            views.Add(("01_over_your_street_to_the_mountains", new Vector3(-250, 210, -420), new Vector3(4230, 420, 200)));
            views.Add(("02_the_whole_land_from_the_sky", new Vector3(-1700, 3000, 1900), new Vector3(3000, 0, -2600)));
            See("03_the_Downs", 2.21f, 0.76f, 700, 14); See("04_the_Teeth", 4.23f, -0.45f, 1300, 18); See("05_the_High_Moor", 3.17f, 1.6f, 700, 12); See("06_the_Red_Land", 4.59f, 2.18f, 800, 16);
            See("07_the_Singing_Sands", 5.33f, 2.97f, 600, 9); See("08_the_Fen", 2.68f, 3.51f, 600, 9); See("09_the_Great_Wood", 0.83f, 4.41f, 800, 22); See("10_the_Steam", 3.08f, 4.77f, 800, 22); See("11_the_Kiln", 5.22f, 5.0f, 1000, 18); See("12_the_Out_Isles", -1.82f, 1.71f, 700, 26);
            // ---- and from where somebody stands in each kind of country
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-stand") >= 0)
            {
                views.Clear();
                foreach (var (name, kind) in new[] { ("a_farm", BigLand.Kind.farm), ("b_moor", BigLand.Kind.moor), ("c_frost", BigLand.Kind.frost), ("d_canyon", BigLand.Kind.canyon), ("e_dunes", BigLand.Kind.dunes), ("f_savanna", BigLand.Kind.savanna), ("g_jungle", BigLand.Kind.jungle), ("h_wood", BigLand.Kind.wood), ("i_marsh", BigLand.Kind.marsh), ("j_fire", BigLand.Kind.fire) })
                {
                    float best = -1e9f; Vector3 eye = default, to = default; var w = new float[BigLand.Kinds];
                    for (int n = 0; n < 60000; n++)
                    {
                        float x = BigLand.X0 + (float)rnd.NextDouble() * BigLand.Size, z = BigLand.Z0 + (float)rnd.NextDouble() * BigLand.Size; if (BigLand.KindOf(x, z) != kind) continue; BigLand.Shares(x, z, w); if (w[(int)kind] < 0.9f || BigLand.At(x, z) < TownPlan.Sea + 0.4f || BigLand.RiverOut(x, z) < 1f) continue;
                        float score = 0; int many = 0; var e = new Vector3(x, BigLand.At(x, z) + 1.65f, z); Vector3 sum = Vector3.zero; bool close = false; foreach (var (it, sp) in Flora.Near(e, 45f)) { var d = it.at - e; d.y = 0; float m = d.magnitude; if (m < 3.5f) close = true; if (m > 5f) { many++; sum += d.normalized; } } if (close) continue;
                        score = Mathf.Min(many, 26) + sum.magnitude * 0.6f; if (score > best) { best = score; eye = e; var dir = sum.sqrMagnitude > 0.1f ? sum.normalized : Vector3.forward; to = e + dir * 20f; to.y = Mathf.Lerp(e.y, BigLand.At(to.x, to.z) + 2.4f, 0.8f); }
                    }
                    if (best > -1e8f) views.Add((name, eye, to));
                }
                var done = new HashSet<string>(); if (Crossings.One != null) foreach (var c in Crossings.One.All) if (done.Add(c.kind)) { var d = (c.b - c.a).normalized; var side = Vector3.Cross(d, Vector3.up); var mid = (c.a + c.b) / 2; float far = Mathf.Max(7f, (c.b - c.a).magnitude * 0.7f); var e = c.a - d * far * 0.5f + side * far * 0.7f; e.y = Mathf.Max(Top(e.x, e.z) + 1.7f, mid.y + 1.4f); views.Add(("k_bridge_" + c.kind, e, mid)); }
            }
            foreach (var (name, eye, at) in views)
            {
                _hold = eye; _look = Quaternion.LookRotation(at - eye); yield return new WaitForSeconds(3f); float s0 = Time.realtimeSinceStartup; int calm = 0; string was = null;
                while (calm < 3 && Time.realtimeSinceStartup - s0 < 25f) { yield return new WaitForSeconds(0.7f); string now = Ground.Shown() + (Forest.One != null ? "; " + Forest.One.Shown() : "") + (Meadow.One != null ? "; " + Meadow.One.Shown() : ""); calm = now == was ? calm + 1 : 0; was = now; }
                var cam = Camera.main; var rt = new RenderTexture(1920, 1080, 24) { antiAliasing = 4 }; yield return new WaitForEndOfFrame(); cam.targetTexture = rt; cam.Render();
                RenderTexture.active = rt; var tx = new Texture2D(1920, 1080, TextureFormat.RGB24, false); tx.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tx.Apply(); RenderTexture.active = null; cam.targetTexture = null;
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, name + ".jpg"), tx.EncodeToJPG(90)); Destroy(tx); Destroy(rt);
                Debug.Log($"[LandShots] {name}: from {eye}; {Lie.Words(PlanDoc.Plan(eye)) ?? "on the island"}; {was}");
            }
            Debug.Log("[LandShots] done");
        }
        static float Minute() { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-tg-minute"); return i >= 0 && i + 1 < a.Length && float.TryParse(a[i + 1], out float m) ? m : 24f; }
    }
}
