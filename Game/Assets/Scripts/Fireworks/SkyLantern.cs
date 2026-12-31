using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Together.Build;
using Together.Cooking;
using Together.Fly;
using Together.Games;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Fireworks
{
    /// <summary>
    /// A paper lantern for the sky. Use (on it, or with it in the hand) lights it: it fills with a warm, steady glow, rises and drifts off with the wind for
    /// some five minutes. It leaves the house's things as it goes; from then on it is a flight every game works out by itself from the same few numbers.
    /// </summary>
    public sealed class SkyLantern : MonoBehaviour, IUsable, IWorded
    {
        public string Word(FirstPersonController me) => "let it rise";
        public void Use(FirstPersonController by) { string no = Let(GetComponent<Placed>()); if (no != null && by != null && !by.aiDriven) GamesHub.Hint(no, 5f); }

        /// <summary>Lights it and lets it go. What is in the way, in plain words, or null.</summary>
        public static string Let(Placed p)
        {
            if (p == null) return "There is no lantern."; var at = p.transform.position; if (!FireThings.OpenSky(at + Vector3.up * 0.9f, p.transform, Together.Ships.ShipRooms.Aboard(p), "lantern", out var no)) return no;
            Craft.Tick(); var way = new Vector3(World.Winds.Way.x, 0, World.Winds.Way.y).normalized; bool wall = Physics.Raycast(at + Vector3.up * 5f, way, 45f, ~0, QueryTriggerInteraction.Ignore);
            var f = new Flight { key = p.key, at = at, yaw = p.transform.eulerAngles.y, zero = Craft.Now, seed = Random.Range(1, 100000), wait = wall ? 24f : 4f }; FireThings.Send("skylantern", f.Say()); Sky.Take(f, FireThings.MyId); return null;
        }

        public sealed class Flight
        {
            public string key; public Vector3 at; public float yaw, wait; public double zero; public int seed; internal Transform go, flame; internal readonly List<(Renderer r, int i)> paper = new List<(Renderer, int)>(); internal Light light;
            public string Say() => string.Join("\n", new[] { key, N(at.x), N(at.y), N(at.z), N(yaw), N(wait), zero.ToString("R", CultureInfo.InvariantCulture), seed.ToString() });
            static string N(float f) => f.ToString("0.###", CultureInfo.InvariantCulture);
            public static Flight Read(string s)
            {
                var p = (s ?? "").Split('\n'); if (p.Length != 8) return null; float F(int i) => float.TryParse(p[i], NumberStyles.Float, CultureInfo.InvariantCulture, out float v) && !float.IsNaN(v) ? Mathf.Clamp(v, -1e5f, 1e5f) : 0;
                return double.TryParse(p[6], NumberStyles.Float, CultureInfo.InvariantCulture, out double z) && int.TryParse(p[7], out int seed) && System.Math.Abs(z - Craft.Now) < 1000 ? new Flight { key = p[0], at = new Vector3(F(1), F(2), F(3)), yaw = F(4), wait = Mathf.Clamp(F(5), 0, 60), zero = z, seed = seed } : null;
            }
            /// <summary>So long after x, come up from standing in "soft" seconds.</summary>
            static float From(float t, float x, float soft) { float u = Mathf.Max(0, t - x); return u + soft * (Mathf.Exp(-u / soft) - 1); }
            public Vector3 Where(float t)
            {
                float up = 240f * (1 - Mathf.Exp(-From(t, 3f, 4f) * 1.35f / 240f)), d = From(t, 3f + wait, 14f) * 1.7f, r = seed * 0.37f, s = Mathf.Min(1f, up / 12f); var way = new Vector3(World.Winds.Way.x, 0, World.Winds.Way.y); var side = new Vector3(-way.z, 0, way.x);
                return at + Vector3.up * up + way * d + (side * (Mathf.Sin(t * 0.21f + r) - Mathf.Sin(r)) * 2.4f + way * (Mathf.Sin(t * 0.13f + r * 2) - Mathf.Sin(r * 2)) * 1.6f) * s;
            }
            public float Glow(float t) => Sparks.Smooth(0, 2.8f, t) * (1 - Sparks.Smooth(Lasts - 16f, Lasts - 1f, t));
        }
        public const float Lasts = 310f;

        /// <summary>All that fly.</summary>
        [DefaultExecutionOrder(940)]
        public sealed class Sky : MonoBehaviour
        {
            static Sky _me; public static readonly List<Flight> Up = new List<Flight>(); static MaterialPropertyBlock _block; static readonly int Emission = Shader.PropertyToID("_EmissionColor");

            /// <summary>One goes up: out of the world's things (the host sees to that), and into the sky of this game.</summary>
            public static void Take(Flight f, byte by)
            {
                if (f == null || Up.Count >= 300 || Up.Any(x => x.key == f.key)) return; if (_me == null) { var g = new GameObject("Sky lanterns"); DontDestroyOnLoad(g); _me = g.AddComponent<Sky>(); } Up.Add(f);
                if (Placed.All.TryGetValue(f.key, out var p) && p != null && p.GetComponent<SkyLantern>() != null)
                {
                    if (Kitchen.Decides) { var net = NetGame.Instance; if (net != null && net.InRoom) net.LetGoOf(by, f.key); if (Together.Ships.ShipRooms.Aboard(p)) Together.Ships.ShipRooms.TakeAway(f.key); else Kitchen.Remove(p); }
                    else p.gameObject.SetActive(false);
                }
            }

            void LateUpdate()
            {
                double now = Craft.Now; bool seen = !NetGame.Headless; var cam = seen ? Camera.main : null; var eye = cam != null ? cam.transform.position : Vector3.zero;
                for (int i = Up.Count - 1; i >= 0; i--)
                {
                    var f = Up[i]; float t = (float)(now - f.zero); if (t > Lasts || t < -30f) { if (f.go != null) Destroy(f.go.gameObject); Up.RemoveAt(i); continue; } if (!seen) continue;
                    if (f.go == null) { if (!Made(f)) { Up.RemoveAt(i); continue; } }
                    float k = f.Glow(t), r = f.seed * 0.37f, calm = Mathf.Min(1f, Mathf.Max(0, t - 3f) / 12f); var at = f.Where(t); f.go.SetPositionAndRotation(at, Quaternion.Euler(Mathf.Sin(t * 0.5f + r) * 3f * calm, f.yaw + (t * 4f + Mathf.Sin(t * 0.17f) * 20f) * calm, Mathf.Sin(t * 0.43f + r * 2) * 3f * calm));
                    float d = (at - eye).magnitude; _block ??= new MaterialPropertyBlock(); foreach (var (q, j) in f.paper) if (q != null) { q.GetPropertyBlock(_block, j); _block.SetColor(Emission, new Color(0.95f, 0.42f, 0.13f) * (0.85f * k)); q.SetPropertyBlock(_block, j); }
                    var fl = f.flame != null ? f.flame.position : at + Vector3.up * 0.15f; Sparks.Light(fl, 0.05f, new Color(1.3f, 0.75f, 0.32f) * (k * (1 - Sparks.Smooth(40f, 70f, d)))); Sparks.Light(at + Vector3.up * 0.45f, 0.62f, new Color(1f, 0.46f, 0.16f) * (k * Mathf.Lerp(0.10f, 0.9f, Sparks.Smooth(25f, 90f, d))));
                    float near = k * (1 - Sparks.Smooth(6f, 16f, at.y - f.at.y)) * (1 - Sparks.Smooth(35f, 45f, d)); if (f.light == null && near > 0.01f) { var g = new GameObject("Light"); g.transform.SetParent(f.go, false); g.transform.localPosition = Vector3.up * 0.1f; f.light = g.AddComponent<Light>(); f.light.type = LightType.Point; f.light.range = 6f; f.light.color = new Color(1f, 0.66f, 0.36f); f.light.shadows = LightShadows.None; }
                    if (f.light != null) { f.light.intensity = 1.6f * near; f.light.enabled = near > 0.002f; }
                }
            }
            static bool Made(Flight f)
            {
                var pre = StreetBuilder.Prefab("sky_lantern"); if (pre == null) return false; var g = Instantiate(pre); g.name = "Sky lantern in the air"; foreach (var c in g.GetComponentsInChildren<Collider>()) Destroy(c); foreach (var c in g.GetComponentsInChildren<Placed>()) Destroy(c); f.go = g.transform; DontDestroyOnLoad(g); g.SetActive(true);
                foreach (var t in g.GetComponentsInChildren<Transform>()) if (t.name.EndsWith("__at_flame")) f.flame = t; foreach (var r in g.GetComponentsInChildren<Renderer>()) { var m = r.sharedMaterials; for (int i = 0; i < m.Length; i++) if (m[i] != null && (m[i].name.StartsWith("label_fw_rice") || m[i].name.StartsWith("paper_fw_wax"))) f.paper.Add((r, i)); } return true;
            }
        }
    }
}
