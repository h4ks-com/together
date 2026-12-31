using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Together.Net;
using Together.Town;
using Together.World;
using UnityEngine;

namespace Together.Ships
{
    /// <summary>
    /// What stands on the nine isles away from their villages: wrecks, arches, stacks, ruins, lights, hollows and mine doors with room to walk in (Resources/Ships/isle_things.json and isle/*,
    /// made by Art/ships/isles/isle_models.py and hide.py). Rock is as solid as it is seen: its shape is read from {id}_solid.bytes and made ready on another thread before one comes near,
    /// in a game that draws nothing too. The big trees among them are planted with all the others (Flora). Lights are steady.
    /// </summary>
    public sealed class IslesThings : MonoBehaviour
    {
        public sealed class Thing
        {
            public string id, isle, name; public Vector3 at; public float yaw, r, high; public bool inside, solid; internal JArray boxes; internal Vector4[] lamps; internal Vector3[] clear; internal (string id, Vector3 at, float yaw, float size)[] trees;
            internal GameObject go, near, far; internal ResourceRequest nearAsk, farAsk, solidAsk; internal Task<(Vector3[] v, int[] t)> reading; internal Mesh shape; internal Task baking; internal readonly List<Light> lit = new List<Light>(); internal bool on;
            public Quaternion Turn => Quaternion.Euler(0, yaw, 0); public bool Stands => go != null && (!solid || shape != null && baking == null);
        }
        const float Near = 120f, Seen = 2200f, Solid = 260f;

        static List<Thing> _all; static Dictionary<long, List<Thing>> _cells; static readonly object Lock = new object(); static float F(JToken t) => (float)t;
        static long Key(int i, int j) => ((long)i << 32) ^ (uint)j;
        /// <summary>All of them. (First asked for on the main thread, with the land.)</summary>
        public static List<Thing> All
        {
            get
            {
                if (_all != null) return _all; lock (Lock)
                {
                    if (_all != null) return _all; var l = new List<Thing>(); var file = Resources.Load<TextAsset>("Ships/isle_things"); var cells = new Dictionary<long, List<Thing>>();
                    if (file != null) foreach (var q in JObject.Parse(file.text)["things"])
                    {
                        var t = new Thing { id = (string)q["id"], isle = (string)q["isle"], name = (string)q["name"], at = new Vector3(F(q["at"][0]), F(q["at"][1]), F(q["at"][2])), yaw = F(q["yaw"]), r = F(q["r"]), high = F(q["high"]), inside = (bool)q["inside"], solid = (bool)q["solid"], boxes = (JArray)q["boxes"] };
                        t.lamps = q["lamps"].Select(a => new Vector4(F(a[0]), F(a[1]), F(a[2]), F(a[3]))).ToArray(); t.trees = q["trees"].Select(a => ((string)a[0], new Vector3(F(a[1]), F(a[3]), F(a[2])), F(a[4]), F(a[5]))).ToArray();
                        t.clear = q["clear"].Select(a => { var w = t.at + t.Turn * new Vector3(F(a[0]), 0, F(a[1])); return new Vector3(w.x, w.z, F(a[2])); }).ToArray(); l.Add(t);
                        float e = t.r + 8; for (int i = Mathf.FloorToInt((t.at.x - e) / 32f); i <= Mathf.FloorToInt((t.at.x + e) / 32f); i++) for (int j = Mathf.FloorToInt((t.at.z - e) / 32f); j <= Mathf.FloorToInt((t.at.z + e) / 32f); j++) { long k = Key(i, j); if (!cells.TryGetValue(k, out var c)) cells[k] = c = new List<Thing>(); c.Add(t); }
                    }
                    _cells = cells; return _all = l;
                }
            }
        }

        /// <summary>Is this where something of theirs stands? (No tree grows there and nothing lies there to pick; for grass, asked with less than no room, only the floors count.)</summary>
        public static bool On(float x, float z, float room)
        {
            if (_all == null) { if (All.Count == 0) return false; } if (!_cells.TryGetValue(Key(Mathf.FloorToInt(x / 32f), Mathf.FloorToInt(z / 32f)), out var l)) return false;
            foreach (var t in l)
            {
                if (room < -0.5f) { foreach (var c in t.clear) { float ax = x - c.x, az = z - c.y; if (ax * ax + az * az < c.z * c.z) return true; } continue; }
                if (t.trees.Length > 0 && t.boxes.Count == 0) continue; float dx = x - t.at.x, dz = z - t.at.z, r = Mathf.Min(t.r, 14f) + Mathf.Min(room, 8f); if (dx * dx + dz * dz < r * r) return true;
            }
            return false;
        }

        /// <summary>The big trees of the landmarks that stand in this square of the forest.</summary>
        internal static void Plant(List<Flora.Item> list, float x0, float z0, float cell, Func<string, int> kind)
        {
            foreach (var t in All)
            {
                if (t.trees.Length == 0 || t.at.x < x0 - 60 || t.at.x > x0 + cell + 60 || t.at.z < z0 - 60 || t.at.z > z0 + cell + 60) continue;
                foreach (var q in t.trees) { if (q.at.x < x0 || q.at.x >= x0 + cell || q.at.z < z0 || q.at.z >= z0 + cell) continue; int k = kind(q.id); if (k >= 0) list.Add(new Flora.Item { at = q.at, kind = (byte)k, turn = (byte)Mathf.RoundToInt(Mathf.Repeat(q.yaw, 360) / 360f * 255f), own = (byte)Mathf.Clamp(Mathf.RoundToInt(q.size * 160f), 1, 255) }); }
            }
        }

        // ------------------------------------------------------------------ standing there

        public static IslesThings One { get; private set; }
        public static void Begin(Transform under)
        {
            if (One != null || !BigLand.There || All.Count == 0) return; var g = new GameObject("What stands on the isles"); g.transform.SetParent(under, false); One = g.AddComponent<IslesThings>(); foreach (var t in All) { t.go = t.near = t.far = null; t.nearAsk = t.farAsk = t.solidAsk = null; t.reading = null; t.baking = null; t.shape = null; t.lit.Clear(); }
            Debug.Log($"[Isles] {All.Count} things stand on the isles, {All.Count(q => q.inside)} of them with room inside");
        }
        void OnDestroy() { if (One == this) One = null; foreach (var t in All) if (t.shape != null && t.baking == null) Destroy(t.shape); }

        /// <summary>What is solid of it: boxes at once, rock when its shape is ready.</summary>
        void Firm(Thing t)
        {
            if (t.go == null)
            {
                t.go = new GameObject(t.id); t.go.transform.SetParent(transform, false); t.go.transform.SetPositionAndRotation(t.at, t.Turn);
                foreach (var b in t.boxes)
                {
                    float pitch = F(b[6]), yaw = F(b[7]); var on = t.go; var mid = new Vector3(F(b[0]), F(b[1]), F(b[2])); if (pitch != 0 || yaw != 0) { on = new GameObject("solid"); on.transform.SetParent(t.go.transform, false); on.transform.localPosition = mid; on.transform.localRotation = Quaternion.Euler(pitch, yaw, 0); mid = Vector3.zero; }
                    var c = on.AddComponent<BoxCollider>(); c.center = mid; c.size = new Vector3(F(b[3]), F(b[4]), F(b[5]));
                }
            }
            if (!t.solid || t.shape != null && t.baking == null) return;
            if (t.shape == null)
            {
                if (t.solidAsk == null) { t.solidAsk = Resources.LoadAsync<TextAsset>("Ships/isle/" + t.id + "_solid"); return; } if (!t.solidAsk.isDone) return; if (!(t.solidAsk.asset is TextAsset a)) { Debug.LogWarning("[Isles] the rock of " + t.id + " is not there"); t.solid = false; return; }
                if (t.reading == null) { var raw = a.bytes; t.reading = Task.Run(() => Read(raw)); return; } if (!t.reading.IsCompleted) return; if (t.reading.IsFaulted) { Debug.LogException(t.reading.Exception); t.solid = false; return; }
                var (v, i) = t.reading.Result; t.shape = new Mesh { name = t.id + " rock", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; t.shape.vertices = v; t.shape.triangles = i; t.baking = Solids.Ready(t.shape); return;
            }
            if (!t.baking.IsCompleted) return; Solids.Now(t.shape); t.baking = null; t.go.AddComponent<MeshCollider>().sharedMesh = t.shape; Resources.UnloadAsset(t.solidAsk.asset); t.solidAsk = null; t.reading = null;
        }
        static (Vector3[], int[]) Read(byte[] b)
        {
            int n = BitConverter.ToInt32(b, 0), m = BitConverter.ToInt32(b, 4), at = 8; var v = new Vector3[n]; var t = new int[m];
            for (int i = 0; i < n; i++, at += 12) v[i] = new Vector3(BitConverter.ToSingle(b, at), BitConverter.ToSingle(b, at + 4), BitConverter.ToSingle(b, at + 8)); Buffer.BlockCopy(b, at, t, 0, m * 4); return (v, t);
        }

        GameObject Put(Thing t, GameObject model, bool near)
        {
            var g = Instantiate(model, t.go.transform); g.name = near ? "near" : "far"; g.transform.localPosition = Vector3.zero; g.transform.localRotation = Quaternion.identity; foreach (var c in g.GetComponentsInChildren<Collider>(true)) Destroy(c); IslesHarbor.Paint(g, near); return g;
        }

        float _at;
        void Update()
        {
            using var tookHere = Hitches.Took("islands");
            if (Time.unscaledTime < _at || !Town.Town.Ready) return; _at = Time.unscaledTime + 0.3f; float now = Time.unscaledTime; var me = Media.Radio.LocalPlayer(); bool blind = Town.Town.Blind || NetGame.Headless, asked = false; Vector3 body = me != null ? me.transform.position : new Vector3(0, -9999, 0), eye = blind ? body : Fly.Drone.Eye; float lit = HomeLights.Now;
            foreach (var t in All)
            {
                if (me != null) { float bx = body.x - t.at.x, bz = body.z - t.at.z, reach = Solid + t.r; if (bx * bx + bz * bz < reach * reach) Firm(t); } if (blind) continue;
                float d = (eye - (t.at + Vector3.up * t.high * 0.4f)).magnitude - t.r, seen = Mathf.Min(Seen, 260f + 70f * t.high + 24f * t.r);
                if (t.go == null) { if (d < seen) Firm(t); else continue; }
                if (d < Near && t.near == null && !asked) { t.nearAsk = t.nearAsk ?? Resources.LoadAsync<GameObject>("Ships/isle/" + t.id); asked = true; if (t.nearAsk.isDone && t.nearAsk.asset is GameObject m) t.near = Put(t, m, true); }
                if (d < seen && t.far == null && !asked) { t.farAsk = t.farAsk ?? Resources.LoadAsync<GameObject>("Ships/isle/" + t.id + "_far"); asked = true; if (t.farAsk.isDone && t.farAsk.asset is GameObject m) t.far = Put(t, m, false); }
                bool close = t.near != null && d < (t.near.activeSelf ? Near + 12f : Near); if (t.near != null) { if (t.near.activeSelf != close) t.near.SetActive(close); if (d > 420f) { Destroy(t.near); t.near = null; t.nearAsk = null; foreach (var q in t.lit) if (q != null) Destroy(q.gameObject); t.lit.Clear(); } }
                if (t.far != null) { bool far = !close && d < seen + 60f; if (t.far.activeSelf != far) t.far.SetActive(far); }
                t.on = close && d < (t.on ? 85f : 65f) && (t.inside || lit > 0.02f); if (t.on && t.lit.Count == 0) foreach (var p in t.lamps) { var g = new GameObject("lamp"); g.transform.SetParent(t.go.transform, false); g.transform.localPosition = p; var q = g.AddComponent<Light>(); q.type = LightType.Point; q.range = p.w; q.color = new Color(1f, 0.80f, 0.55f); q.shadows = LightShadows.None; q.intensity = 0; t.lit.Add(q); }
            }
        }
        // (they come up and go down slowly)
        void LateUpdate() { using var tookHere = Hitches.Took("islands"); float now = HomeLights.Now, dt = 0.45f * Time.deltaTime; foreach (var t in All) for (int i = 0; i < t.lit.Count; i++) { var q = t.lit[i]; if (q == null) continue; float to = !t.on ? 0 : t.inside ? 2.2f : 2.4f * now; if (q.intensity != to) q.intensity = Mathf.MoveTowards(q.intensity, to, dt); bool any = q.intensity > 0; if (q.enabled != any) q.enabled = any; } }
    }
}
