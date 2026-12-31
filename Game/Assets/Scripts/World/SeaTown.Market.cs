using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Cooking;
using Together.Net;
using Together.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.World
{
    /// <summary>The market: open clams, each with a pearl of light in it, and what they sell lying in them (Use buys it). What there is to hear in the
    /// town, where somebody is in it as people there say it, the light that a swimmer's strokes make, and the Bell's light on the water at night.</summary>
    public sealed partial class SeaTown
    {
        /// <summary>What each of the five clams has: the tails lie in the one in the middle.</summary>
        static readonly string[][] Stall =
        {
            new[] { "home:sea_lamp_shell", "home:sea_lamp_jar", "home:sea_lamp_shell" }, new[] { "sea_grapes", "kelp_chips", "sea_grapes", "kelp_chips" }, new[] { "home:" + Wear.Wearables.TailTeal, "home:" + Wear.Wearables.TailCoral, "home:" + Wear.Wearables.TailViolet, "home:" + Wear.Wearables.TailGold },
            new[] { "home:sea_coral_pot", "home:sea_pearl_dish", "home:sea_coral_pot" }, new[] { "home:sea_sheep_plush", "home:sea_lamp_jar", "home:sea_sheep_plush" },
        };
        /// <summary>For checking: how many things lie there for sale.</summary>
        public static int ForSale { get; private set; }

        IEnumerator Stalls(Whole w, Transform under)
        {
            ForSale = 0; int m = System.Array.FindIndex(w.models, q => q.name.StartsWith("clam")); if (m < 0) yield break; float unit = Mathf.Max(w.models[m].box.extents.x, w.models[m].box.extents.z); int k = 0;
            foreach (var c in _told["clams"])
            {
                var ids = Stall[k++ % Stall.Length]; var q = Q(c["q"]); var way = V(c["way"]).normalized; Vector3 p = At + V(c["p"]), up = q * Vector3.up, side = Vector3.Cross(up, way).normalized; float r = unit * (float)c["s"]; var eye = p + up * (0.16f * r) + way * (0.55f * r);
                for (int i = 0; i < ids.Length; i++)
                {
                    var ware = Wares.Get(ids[i]); if (ware == null) { Debug.LogWarning("[SeaTown] nothing is known of " + ids[i]); continue; } string model = ids[i].StartsWith("home:") ? ids[i].Substring(5) : "food_" + ids[i]; if (!StreetBuilder.Known(model)) { var l = Resources.LoadAsync<GameObject>("Catalogue/" + model); while (!l.isDone) yield return null; if (!StreetBuilder.Known(model)) StreetBuilder.Keep(model, l.asset as GameObject); }
                    var pre = StreetBuilder.Prefab(model); if (pre == null) { Debug.LogWarning("[SeaTown] no model for " + model); continue; }
                    float a = ids.Length == 1 ? 0 : (i / (ids.Length - 1f) - 0.5f) * 1.7f; bool tail = Wear.Wearables.IsTail(model); var to = p + side * (Mathf.Sin(a) * 0.62f * r) + way * ((tail ? 0.50f : 0.34f + 0.16f * Mathf.Cos(a)) * r) - up * (0.6f * r); var d = (to - eye).normalized;
                    RaycastHit hit = default; foreach (var q_ in Physics.RaycastAll(eye, d, 2f * r, 1, QueryTriggerInteraction.Ignore)) if (q_.collider.name == "shell" && (hit.collider == null || q_.distance < hit.distance)) hit = q_;      // (not on what lies there already)
                    if (hit.collider == null) { Debug.LogWarning($"[SeaTown] nowhere in clam {k} for {model}"); continue; }
                    var o = Instantiate(pre, under); o.name = model; var see = Vector3.ProjectOnPlane(way + side * (Mathf.Sin(a) * 0.35f), hit.normal).normalized; if (tail) see = Vector3.Cross(hit.normal, see); o.transform.SetPositionAndRotation(hit.point - hit.normal * 0.01f, Quaternion.LookRotation(see, hit.normal)); foreach (var b in o.GetComponentsInChildren<Rigidbody>()) Destroy(b);
                    var good = o.AddComponent<SkyGood>(); good.id = ids[i]; good.bag = "the market in " + Name; if (o.GetComponentInChildren<Collider>() == null) { var f = o.GetComponentsInChildren<MeshFilter>().Where(x => x.sharedMesh != null).ToArray(); if (f.Length > 0) { var box = o.AddComponent<BoxCollider>(); box.center = o.transform.InverseTransformPoint(f[0].transform.TransformPoint(f[0].sharedMesh.bounds.center)); box.size = Vector3.Max(f[0].sharedMesh.bounds.size, Vector3.one * 0.12f); } }
                    ForSale++; yield return null;
                }
            }
        }

        // ------------------------------------------------------------------ what there is to hear

        /// <summary>Under water there, the shore and the weather are far away: the deep hums, small things crackle on the reef, the Bell breathes. From outside: nothing.</summary>
        public static void Hear(Vector3 ear, ref LandSounds.Heard h)
        {
            if (!There) return; bool dry = InBell(ear); float near = dry ? 1 : ear.y > -6f ? 0 : Mathf.Clamp01(1 - (Away(ear) - 30f) / 120f); if (near <= 0) return;
            h.surf *= 1 - near; h.lap = h.leaves = h.air = h.crickets = h.insects = h.brook = h.fall = h.fall2 = 0; h.deep = (dry ? 0.35f : 0.9f) * near; h.reef = (dry ? 0.12f : 0.7f) * near * Mathf.Clamp01(1 - Away(ear) / 60f); float d = Vector3.Distance(ear, BellNow + Vector3.up * 5f); h.bell = Mathf.Clamp01(1 - (d - 8f) / 70f); h.bellAt = BellNow + Vector3.up * 5f;
        }

        // ------------------------------------------------------------------ where somebody is

        /// <summary>In words, for whoever thinks or tells ("in Twenty-Two Rooms, a home in Undertow, the town under the sea"); null: not here.</summary>
        public static string Where(Vector3 p)
        {
            if (!There) return null; string town = $"{Name}, the town under the sea"; if (InBell(p)) return $"in the Bell, the great jelly with dry air under it, {(BellHigh(DayCycle.Minute) > 0.5f ? $"high up over {Name}" : "down in " + Name)}"; if (!Holds(p)) return null;
            var h = HomeAt(p); if (h != null) return $"in {h.Called}, a shell somebody lives in, in {town}"; if (Vector3.Distance(p, Market) < 16f) return $"at the market of {town}, before the open clams"; foreach (var s in _told["sheep"]) if (Vector3.Distance(p, At + V(s["p"])) < 9f) return $"on the ledge of the leaf sheep in {town}"; if (Vector3.Distance(p, Village) < 30f) return $"among the drowned houses at the foot of {town}";
            Home best = null; float d = 1e9f; foreach (var q in Homes) { float e = Vector3.Distance(q.place, p) - q.size / 2; if (e < d) { d = e; best = q; } } return best != null && d < 25f ? $"by {best.Called} on the cliff of {town}" : $"in the open water before {town}";
        }

        // ------------------------------------------------------------------ strokes light the water

        float _strokeNext;
        /// <summary>Everybody who swims: down in the town always, and by night in the sea round about, more the nearer the town is.</summary>
        void Strokes()
        {
            if (!Draws || Time.time < _strokeNext) return; _strokeNext = Time.time + 0.1f; var net = NetGame.Instance; if (net == null) return; if (net.MyBody != null) Stroke(net.MyBody); foreach (var o in net.Others) if (o != null && o.body != null) Stroke(o.body);
        }
        void Stroke(Avatars.AvatarBody b)
        {
            if (!b.swimming || b.swimSpeed < 0.3f) return; var p = b.transform.position; if (p.y > -0.3f || p.y < -90f) return; float glow = Holds(p) ? 0.35f + 0.5f * Night : Night * Ease(700f, 160f, Away(p)); if (glow < 0.06f) return; var ahead = b.transform.forward; var at = b.HeadBone != null ? b.HeadBone.position : p + Vector3.up; float side = Mathf.Sin(Time.time * 5f) > 0 ? 0.42f : -0.42f; Stirred(at + ahead * 0.35f + b.transform.right * side - Vector3.up * 0.12f, -ahead * 0.6f, glow * Mathf.Clamp01(b.swimSpeed / 1.6f) * 1.7f); if (b.GetComponent<Wear.TailBody>() == null) Stirred(p + Vector3.up * 0.35f - ahead * 0.9f, -ahead * 0.5f, glow * 0.8f);
        }

        // ------------------------------------------------------------------ the Bell from above: its light on the water at night

        readonly MeshRenderer[] _glowOn = new MeshRenderer[3]; static readonly int IdMuch = Shader.PropertyToID("_Much");
        void Glow(Vector3 eye)
        {
            float much = Night * Ease(0.55f, 1f, BellHigh(DayCycle.Minute)); bool see = Draws && much > 0.01f && eye.y > Town.TownPlan.Sea && Vector3.Distance(eye, BellNow) < 2600f; if (!see) { foreach (var q in _glowOn) if (q != null && q.enabled) q.enabled = false; return; }
            for (int k = 0; k < 3; k++) if (_glowOn[k] == null)      // (on the water; over it, seen from far off; the path of light towards whoever looks)
            {
                var g = new GameObject("the Bell's light on the water"); g.transform.SetParent(transform, false); var m = new Mesh { name = "light on the water" }; m.vertices = new[] { new Vector3(-1, 0, -1), new Vector3(1, 0, -1), new Vector3(-1, 0, 1), new Vector3(1, 0, 1) }; m.uv = new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) }; m.triangles = new[] { 0, 2, 1, 1, 2, 3 }; m.bounds = new Bounds(Vector3.zero, Vector3.one * (k == 0 ? 2.2f : 16f)); g.AddComponent<MeshFilter>().sharedMesh = m;
                var r = _glowOn[k] = g.AddComponent<MeshRenderer>(); r.sharedMaterial = new Material(Resources.Load<Shader>("Shaders/SeaGlow")); r.sharedMaterial.SetFloat("_Stand", k); r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            }
            foreach (var q in _glowOn) { if (!q.enabled) q.enabled = true; q.transform.position = new Vector3(BellNow.x, Town.TownPlan.Sea + 0.05f, BellNow.z); q.transform.localScale = new Vector3(27, 27, 27); q.sharedMaterial.SetFloat(IdMuch, much); }
        }
    }
}
