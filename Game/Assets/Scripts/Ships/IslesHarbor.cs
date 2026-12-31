using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Net;
using Together.Town;
using Together.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.Ships
{
    /// <summary>
    /// What the harbors stand on: every pier (made as one model, cut to its length, its piles down to the sea's floor), Crook Harbor's shipyard and the Dry Sock
    /// (Resources/Ships/harbor/*.fbx, made by Art/ships/isles/harbor_models.py; marks.json says what is solid there, so that it is the same in a game that draws nothing).
    /// Where they stand comes with the harbors (Ships/harbors.json: piers, houses); so do the crossings the old towns need over the railway to get to their docks, and the signs.
    /// </summary>
    public sealed class IslesHarbor : MonoBehaviour
    {
        public sealed class Thing { public string id, harbor; public Vector3 at; public float yaw, length, reach; public bool pier; internal Vector4[] spots; internal bool on; internal GameObject go, near, far; internal ResourceRequest nearAsk, farAsk; internal readonly List<Light> lamps = new List<Light>(); public Quaternion Turn => Quaternion.Euler(0, yaw, 0); public Vector3 Way => Turn * Vector3.forward; }
        const float Near = 110f, Seen = 1700f; public const float Deck = 0.8f, Half = 2.6f, HeadHalf = 9f;

        static List<Thing> _all; static JToken _file; static readonly object Lock = new object();
        static JToken File_ { get { if (_file == null) { var t = Resources.Load<TextAsset>("Ships/harbors"); _file = t != null ? JToken.Parse(t.text)["harbors"] : new JArray(); } return _file; } }
        static float F(JToken t) => (float)t;
        /// <summary>Everything that stands at the harbors. (First asked for on the main thread, with the land.)</summary>
        public static List<Thing> All
        {
            get
            {
                lock (Lock)
                {
                    if (_all != null) return _all; var l = new List<Thing>();
                    foreach (var h in File_)
                    {
                        string id = (string)h["id"]; int i = 0; foreach (var p in h["piers"] ?? new JArray()) { var a = p["land"]; if (a != null) l.Add(new Thing { id = $"pier_{id}{i}", harbor = (string)h["name"], at = new Vector3(F(a[0]), 0, F(a[2])), yaw = F(p["out"]), length = new Vector2(F(p["head"][0]) - F(a[0]), F(p["head"][2]) - F(a[2])).magnitude, reach = F(a[1]), pier = true }); i++; }
                        foreach (var b in h["houses"] ?? new JArray()) l.Add(new Thing { id = (string)b["id"], harbor = (string)h["name"], at = new Vector3(F(b["at"][0]), F(b["at"][1]), F(b["at"][2])), yaw = F(b["yaw"]), length = F(b["r"]) });
                    }
                    return _all = l;
                }
            }
        }

        /// <summary>With the land, before anything is worked out on it: a crossing on the level where the way from an old town to its dock goes over the rails.</summary>
        internal static void Early() { int n = All.Count + IslesThings.All.Count; if (!Rail.Go) return; foreach (var h in File_) if (h["crossing"] is JObject c) Rail.Cross((string)c["name"], F(c["s"])); }

        /// <summary>Does something of the harbors stand here, or does one step ashore here? (No tree grows there.)</summary>
        public static bool On(float x, float z, float room)
        {
            foreach (var t in All) { float dx = x - t.at.x, dz = z - t.at.z, r = (t.pier ? 7f : t.length) + room; if (dx * dx + dz * dz < r * r) return true; } return false;
        }

        /// <summary>The piers as ways on foot (the world's x and z, from the landfall to the head) with their height at each end.</summary>
        public static IEnumerable<(Vector2 foot, Vector2 head, float a, float b)> Ways() { foreach (var t in All) if (t.pier) { var w = t.Way; var f = new Vector2(t.at.x, t.at.z); yield return (f, f + new Vector2(w.x, w.z) * t.length, t.reach, Deck); } }

        /// <summary>With the ferries' piers: where a pier stands on the island's own ground, it is one of the bridges people walk there.</summary>
        internal static void Bridges(TownPlan plan) { foreach (var (foot, head, a, b) in Ways()) if (BigLand.Own(foot.x, foot.y) >= 0.5f || BigLand.Own(head.x, head.y) >= 0.5f) plan.bridges.Add(new TownPlan.Bridge { a = -head, b = -foot, deck = b }); }

        /// <summary>The signs that lead to the docks, beside the ways out of the old towns.</summary>
        internal static void Signs(List<WaySigns.Sign> l)
        {
            foreach (var h in File_) foreach (var s in h["signs"] ?? new JArray()) { float x = F(s["at"][0]), z = F(s["at"][1]); var q = new WaySigns.Sign { at = new Vector3(x, BigLand.At(x, z), z), where = null }; foreach (var a in s["arms"]) q.arms.Add(new WaySigns.Arm { name = (string)a[0], way = new Vector2(F(a[1]), F(a[2])).normalized, far = F(a[3]) }); l.Add(q); }
        }

        // ------------------------------------------------------------------ standing there

        public static IslesHarbor One { get; private set; }
        public static void Begin(Transform under)
        {
            if (One != null || !BigLand.There || All.Count == 0) return; var g = new GameObject("Harbors' piers and houses"); g.transform.SetParent(under, false); One = g.AddComponent<IslesHarbor>(); var t = Resources.Load<TextAsset>("Ships/harbor/marks"); var marks = t != null ? JObject.Parse(t.text) : new JObject(); int n = 0;
            foreach (var a in All)
            {
                if (marks[a.id + "_lamps"] is JArray lamps) a.spots = lamps.Select(q => new Vector4(F(q[0]), F(q[1]), F(q[2]), F(q[3]))).ToArray(); if (!(marks[a.id] is JArray boxes)) { Debug.LogWarning("[Harbor] nothing is known of what is solid at " + a.id); continue; }
                a.go = new GameObject(a.id); a.go.transform.SetParent(g.transform, false); a.go.transform.SetPositionAndRotation(a.at, a.Turn);
                foreach (var b in boxes)
                {
                    float pitch = F(b[6]), yaw = F(b[7]); var on = a.go; if (pitch != 0 || yaw != 0) { on = new GameObject("solid"); on.transform.SetParent(a.go.transform, false); on.transform.localPosition = new Vector3(F(b[0]), F(b[1]), F(b[2])); on.transform.localRotation = Quaternion.Euler(pitch, yaw, 0); }
                    var c = on.AddComponent<BoxCollider>(); c.center = on == a.go ? new Vector3(F(b[0]), F(b[1]), F(b[2])) : Vector3.zero; c.size = new Vector3(F(b[3]), F(b[4]), F(b[5])); n++;
                }
            }
            Debug.Log($"[Harbor] {All.Count(q => q.pier)} piers and {All.Count(q => !q.pier)} houses stand at the harbors ({n} solid boxes)");
        }
        void OnDestroy() { if (One == this) One = null; }

        static readonly ShipLook Plain = new ShipLook();
        GameObject Put(Thing t, GameObject model, string name)
        {
            var g = Instantiate(model, t.go.transform); g.name = name; g.transform.localPosition = Vector3.zero; g.transform.localRotation = Quaternion.identity; foreach (var c in g.GetComponentsInChildren<Collider>(true)) Destroy(c);
            Paint(g, name != "far"); return g;
        }
        /// <summary>The materials as their names say; a far model throws no shadow.</summary>
        internal static void Paint(GameObject g, bool shadow)
        {
            foreach (var r in g.GetComponentsInChildren<Renderer>(true)) { var l = r.sharedMaterials; for (int i = 0; i < l.Length; i++) { string n = l[i] == null ? "wood" : l[i].name; int k = n.IndexOf(" (Inst", System.StringComparison.Ordinal); if (k > 0) n = n.Substring(0, k); k = n.IndexOf('.'); if (k > 0) n = n.Substring(0, k); l[i] = ShipDress.Mat(n, Plain); } r.sharedMaterials = l; r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off; }
        }

        float _at;
        void Update()
        {
            using var tookHere = Hitches.Took("islands");
            if (Town.Town.Blind || NetGame.Headless || Time.unscaledTime < _at || !Town.Town.Ready) return; _at = Time.unscaledTime + 0.35f; var eye = Fly.Drone.Eye; float lit = HomeLights.Now; bool asked = false;
            foreach (var t in All)
            {
                if (t.go == null) continue; var l = Quaternion.Inverse(t.Turn) * (eye - t.at); float along = t.pier ? Mathf.Clamp(l.z, 0, t.length) : 0, d = new Vector3(l.x, l.y - (t.pier ? Deck : 0), l.z - along).magnitude - (t.pier ? 0 : t.length);
                // (one model is read at a time, off the main thread; the far one stands until the near one is there)
                if (d < Near && t.near == null && !asked) { t.nearAsk = t.nearAsk ?? Resources.LoadAsync<GameObject>("Ships/harbor/" + t.id); asked = true; if (t.nearAsk.isDone && t.nearAsk.asset is GameObject m) t.near = Put(t, m, "near"); }
                if (d < Seen && t.far == null && !asked) { t.farAsk = t.farAsk ?? Resources.LoadAsync<GameObject>("Ships/harbor/" + t.id + "_far"); asked = true; if (t.farAsk.isDone && t.farAsk.asset is GameObject m) t.far = Put(t, m, "far"); }
                bool close = t.near != null && d < (t.near.activeSelf ? Near + 12f : Near); if (t.near != null) { if (t.near.activeSelf != close) t.near.SetActive(close); if (d > 400f) { Destroy(t.near); t.near = null; t.nearAsk = null; foreach (var q in t.lamps) if (q != null) Destroy(q.gameObject); t.lamps.Clear(); } }
                if (t.far != null) { bool far = !close && d < Seen + 60f; if (t.far.activeSelf != far) t.far.SetActive(far); }
                // light, steady: in the evening at a pier's two head lamps and in the yard, always in a house (a little by day)
                var spots = !close || t.lamps.Count > 0 ? null : t.pier ? new[] { new Vector4(0.9f - HeadHalf, Deck + 2.2f, t.length - 2.5f, 11), new Vector4(HeadHalf - 0.9f, Deck + 2.2f, t.length - 2.5f, 11) } : t.spots; t.on = close && (lit > 0.02f || Homely(t));
                if (t.on && t.lamps.Count == 0 && spots != null) foreach (var p in spots) { var g = new GameObject("lamp"); g.transform.SetParent(t.go.transform, false); g.transform.localPosition = p; var q = g.AddComponent<Light>(); q.type = LightType.Point; q.range = p.w; q.color = new Color(1f, 0.80f, 0.55f); q.shadows = LightShadows.None; q.intensity = 0; t.lamps.Add(q); }
            }
        }
        static bool Homely(Thing t) => t.id == "tavern";
        // (they come up and go down slowly, as the evening does)
        void LateUpdate() { using var tookHere = Hitches.Took("islands"); float now = HomeLights.Now, dt = 0.45f * Time.deltaTime; foreach (var t in All) for (int i = 0; i < t.lamps.Count; i++) { var q = t.lamps[i]; if (q == null) continue; float to = !t.on ? 0 : Homely(t) ? Mathf.Lerp(1.1f, 2.4f, now) : 2.4f * now; if (q.intensity != to) q.intensity = Mathf.MoveTowards(q.intensity, to, dt); bool any = q.intensity > 0; if (q.enabled != any) q.enabled = any; } }
    }
}
