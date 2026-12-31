using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using Together.Net;
using Together.World;
using UnityEngine;

namespace Together.Build
{
    /// <summary>
    /// The street that is standing: its map, the ground and edgings built from it, and the houses on its plots (each
    /// built from a floor plan of its own, by the same builder as "your house"). The map is kept on the host's
    /// computer (street.json). In a room the host's street is everyone's: each change is sent to all, someone arriving
    /// is handed it, and a guest's own street comes back when they leave. What is far off is not lit.
    /// </summary>
    public static class Street
    {
        public static StreetDoc Doc { get; private set; }
        /// <summary>The street was rebuilt.</summary>
        public static event Action Changed;

        class House { public string sig; public GameObject go; public Light[] lights; public Vector3 centre; public bool lit = true; }
        static readonly Dictionary<string, House> _houses = new Dictionary<string, House>();
        static GameObject _root;
        public static GameObject Root => _root;

        static string FilePath => Path.Combine(Application.persistentDataPath, "street.json");

        public static StreetDoc.Plot Plot(string id) => Doc?.plots.FirstOrDefault(p => p.id == id);
        public static PlanDoc PlotDoc(string id) => Plot(id)?.Doc;
        /// <summary>The plot a point on the map is on, or null.</summary>
        public static StreetDoc.Plot PlotAt(Vector2 p) => Doc?.plots.FirstOrDefault(x => x.Contains(p));
        public static StreetDoc.Plot PlotAt(Vector3 world) => PlotAt(PlanDoc.Plan(world));
        public static GameObject HouseOf(string plotId) => _houses.TryGetValue(plotId, out var h) ? h.go : null;

        /// <summary>A fresh copy of the map, to change.</summary>
        public static StreetDoc Editable() => Doc != null ? StreetDoc.FromJson(Doc.ToJson()) : StreetDoc.Default();

        // ------------------------------------------------------------------ showing a map

        /// <summary>Makes the street be this map. Houses whose plan and colours are as they were are left standing.</summary>
        public static void Show(StreetDoc doc)
        {
            Doc = doc;
            var keep = new HashSet<string>();
            var rooms = new List<PlanDoc.Rect4>();
            if (doc != null)
                foreach (var p in doc.plots)
                {
                    var plan = p.shop ? Supermarket.Plan(p) : p.Doc;
                    if (plan == null || plan.rooms.Count == 0) continue;
                    keep.Add(p.id);
                    string sig = (p.shop ? plan.ToJson() : p.house) + "|" + p.wall + "|" + p.roof + "|" + p.name + "|" + p.door;
                    if (!_houses.TryGetValue(p.id, out var h) || h.sig != sig || h.go == null)
                    {
                        if (h != null && h.go != null) UnityEngine.Object.DestroyImmediate(h.go);
                        ColorUtility.TryParseHtmlString("#" + p.wall, out var wall);
                        ColorUtility.TryParseHtmlString("#" + p.roof, out var roof);
                        // (a house called "Number 6" has a 6 by its door)
                        var digits = p.shop ? "" : new string((p.name ?? "").Where(char.IsDigit).ToArray());
                        HouseBuilder.DoorNumber = digits.Length > 0 && digits.Length <= 4 ? digits : null;
                        // (its front door: the paint chosen for the plot, or one of its own until somebody chooses)
                        HouseBuilder.FrontDoor = p.shop ? null : string.IsNullOrEmpty(p.door) ? HouseBuilder.DoorPaintFor(p.id, p.wall) : p.door;
                        var go = HouseBuilder.Make(plan, "House " + p.id, wall, roof);
                        if (go == null) { _houses.Remove(p.id); keep.Remove(p.id); continue; }
                        var b = new Bounds(PlanDoc.World(p.Centre.x, p.Centre.y, 1.3f), Vector3.one);
                        _houses[p.id] = new House { sig = sig, go = go, lights = go.GetComponentsInChildren<Light>(true), centre = b.center };
                        HousePlan.Also(p.id, plan, p.name);
                    }
                    var ground = plan.storeys.OrderBy(s => Mathf.Abs(s.z)).First();
                    foreach (var r in plan.RoomsOn(ground.id)) if (!r.Outdoor) rooms.Add(new PlanDoc.Rect4(r.x0 - 0.01f, r.y0 - 0.01f, r.x1 + 0.01f, r.y1 + 0.01f));
                }
            foreach (var id in _houses.Keys.Where(k => !keep.Contains(k)).ToList())
            {
                if (_houses[id].go != null) UnityEngine.Object.DestroyImmediate(_houses[id].go);
                _houses.Remove(id);
                HousePlan.Also(id, null, null);
            }
            if (_root != null) { UnityEngine.Object.DestroyImmediate(_root); _root = null; }
            if (doc == null) Together.World.Ground.StreetBuilt(null, null);      // (its land back to the island's own)
            if (doc != null)
            {
                try { _root = StreetBuilder.Build(doc, rooms); }
                catch (Exception e) { Debug.LogError("[Street] couldn't build the street: " + e); }
                if (_root != null)
                    foreach (var p in doc.plots.Where(x => x.shop))
                    {
                        try { Supermarket.Build(p, _root.transform); }
                        catch (Exception e) { Debug.LogError("[Street] couldn't build the store: " + e); }
                    }
                StreetKeeper.Ensure();
                var cam = Camera.main;
                if (cam != null && cam.farClipPlane < 700f) cam.farClipPlane = 700f;
            }
            if (Door.All.Count > 250) Debug.LogWarning($"[Street] {Door.All.Count} doors: past 255 the furthest ones are not shared in a room");
            Coverings.FindSurfaces(true);
            Changed?.Invoke();
        }

        /// <summary>Lights in houses nobody is near are not reckoned.</summary>
        public static void Cull(Vector3 eye)
        {
            foreach (var h in _houses.Values)
            {
                if (h.go == null) continue;
                bool lit = (eye - h.centre).sqrMagnitude < 38f * 38f;
                if (lit == h.lit) continue;
                h.lit = lit;
                foreach (var l in h.lights) if (l != null) l.enabled = lit;
            }
        }

        // ------------------------------------------------------------------ changing it

        /// <summary>The host (or someone alone) sets the street. Everyone is told; it is saved.</summary>
        public static bool Commit(StreetDoc doc)
        {
            var net = NetGame.Instance;
            if (net != null && net.InRoom && !net.IsHost) return false;
            Show(doc);
            if (net != null && net.InRoom) SendTo(NetGame.Everyone);
            Save();
            return true;
        }

        /// <summary>Sets (or with null, takes away) the house on a plot.</summary>
        public static void SetHouse(string plotId, PlanDoc plan)
        {
            if (Doc == null) return;
            var doc = Editable();
            var p = doc.plots.FirstOrDefault(x => x.id == plotId);
            if (p == null) return;
            p.house = plan != null && plan.rooms.Count > 0 ? plan.ToJson() : null;
            Commit(doc);
        }

        static void Save()
        {
            if (!HouseLayout.SaveEnabled || Doc == null) return;
            try { File.WriteAllText(FilePath, Doc.ToJson()); }
            catch (Exception e) { Debug.LogWarning("[Street] couldn't save the street: " + e.Message); }
        }

        /// <summary>My own street back (at the start, and after leaving someone else's room).</summary>
        public static void LoadMine()
        {
            StreetDoc doc = null;
            if (HouseLayout.SaveEnabled)
                try { if (File.Exists(FilePath)) doc = StreetDoc.FromJson(File.ReadAllText(FilePath)); }
                catch (Exception e) { Debug.LogWarning("[Street] couldn't read the street: " + e.Message); }
            Show(doc ?? StreetDoc.Default());
        }

        // ------------------------------------------------------------------ in a room

        /// <summary>The host hands the street to someone (or everyone): the map, and how the doors of its houses stand.</summary>
        public static void SendTo(byte to)
        {
            var net = NetGame.Instance;
            if (net == null || !net.InRoom || !net.IsHost || Doc == null) return;
            var doors = new JObject();
            foreach (var h in _houses.Values)
                if (h.go != null)
                    foreach (var d in h.go.GetComponentsInChildren<Door>())
                        if (d.State != 0 || d.locked) doors[d.name] = new JArray(d.State, d.locked);
            Debug.Log($"[Street] handed to {(to == NetGame.Everyone ? "everyone" : "player " + to)}: {Fingerprint()}");
            net.SendEnvelope(to, "street", new JObject { ["doors"] = doors }.ToString(Newtonsoft.Json.Formatting.None), Encoding.UTF8.GetBytes(Doc.ToJson()));
        }

        /// <summary>How many times the host's street has come (the loading screen waits for it on coming into their house).</summary>
        public static int HeardCount { get; private set; }

        /// <summary>A guest hears what the host's street is.</summary>
        public static void Heard(string header, byte[] data)
        {
            if (data == null) return;
            HeardCount++;
            var h = JObject.Parse(header);
            if (BuildMode.Active) BuildMode.Instance.Toggle();
            var doc = StreetDoc.FromJson(Encoding.UTF8.GetString(data));
            Show(doc);
            if (h["doors"] is JObject doors)
                foreach (var d in Door.All)
                {
                    if (d == null || !(doors[d.name] is JArray a) || a.Count < 2) continue;
                    d.SetLocked((bool)a[1]);
                    d.Set((int)a[0]);
                }
            Debug.Log($"[Street] the host's street: {Fingerprint()}");
        }

        /// <summary>A short mark of the street that is standing, the same on every game that shows the same street.</summary>
        public static string Fingerprint()
        {
            if (Doc == null) return "none";
            uint hash = 2166136261;
            foreach (char c in Doc.ToJson()) { hash ^= c; hash *= 16777619; }
            return $"{hash:x8}: {Doc.roads.Count} roads, {Doc.plots.Count} plots, {_houses.Count} houses, {Door.All.Count} doors";
        }
    }

    /// <summary>Looks after the standing street while the game runs (what is near enough to light).</summary>
    public class StreetKeeper : MonoBehaviour
    {
        static StreetKeeper _one;
        float _next;
        public static void Ensure()
        {
            if (_one != null) return;
            _one = new GameObject("Street keeper").AddComponent<StreetKeeper>();
            DontDestroyOnLoad(_one.gameObject);
            Clouds.Ensure();
            Together.Town.Town.Ensure();
            SkyTown.Ensure(); SeaTown.Ensure();
        }

        void Update() { using (Hitches.Took("street")) Every(); }
        void Every()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.4f;
            var cam = Camera.main;
            if (cam == null) return;
            { float far = Together.World.BigLand.There ? 13000f : 5000f; if (cam.farClipPlane < far && !Together.Fly.Drone.Full) cam.farClipPlane = far; }
            Street.Cull(Together.Fly.Drone.Eye);
        }
    }
}
