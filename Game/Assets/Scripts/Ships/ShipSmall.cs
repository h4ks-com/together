using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Cooking;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Ships
{
    /// <summary>The small things: crates and barrels, a shovel, a canister of Fairy Dust, a treasure map, a bottle, a chest (Resources/Ships/small). As things of the game's own
    /// ("ship:cargo~cocoa", "ship:map~{spot}") they are taken in the hand, set down, given and put in the inventory like anything else.</summary>
    public static class ShipSmall
    {
        public const string Dust = "ship:fairy_dust", Shovel = "ship:shovel", Map = "ship:map~", Bottle = "ship:bottle~", Cargo = "ship:cargo~";
        public static bool Is(string id) => id != null && id.StartsWith("ship:");
        static readonly Dictionary<string, GameObject> _pre = new Dictionary<string, GameObject>(); static readonly Dictionary<string, Bounds> _box = new Dictionary<string, Bounds>();
        static GameObject Prefab(string id) { if (_pre.TryGetValue(id, out var p)) return p; p = Resources.Load<GameObject>("Ships/small/" + id); if (p == null) Debug.LogWarning("[Harbor] no model Ships/small/" + id); return _pre[id] = p; }
        /// <summary>A copy of a model in its paint, with nothing solid on it. Null where nothing is drawn, or when there is no such model.</summary>
        public static GameObject Model(string id)
        {
            if (Town.Town.Blind || NetGame.Headless) return null; var p = Prefab(id); if (p == null) return null; var go = Object.Instantiate(p); go.name = id; foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) { var l = r.sharedMaterials; for (int i = 0; i < l.Length; i++) l[i] = ShipDress.Mat(l[i] == null ? "wood" : l[i].name.Replace(" (Instance)", ""), Plain); r.sharedMaterials = l; } return go;
        }
        static readonly ShipLook Plain = new ShipLook();
        /// <summary>How big it is, standing on its foot (also where nothing is drawn).</summary>
        public static Bounds BoxOf(string id) { if (_box.TryGetValue(id, out var b)) return b; var p = Prefab(id); b = p != null ? Games.Tool.LocalBounds(p.transform) : new Bounds(new Vector3(0, 0.25f, 0), Vector3.one * 0.5f); return _box[id] = b; }
        /// <summary>How big one is (null: there is no such model).</summary>
        public static Vector3? SizeOf(string id) { string m = ModelOf(id); return Prefab(m) == null ? (Vector3?)null : BoxOf(m).size; }
        internal static string ModelOf(string id)
        {
            if (id.StartsWith(Cargo)) return ShipTrade.Good(id.Substring(Cargo.Length))?.kind ?? "crate"; if (id == Dust) return "fairy_dust"; if (id == Shovel) return "shovel"; if (id.StartsWith(Map)) return "map"; if (id.StartsWith(Bottle)) return "bottle"; return id.Substring(5).Split('~')[0];
        }
        public static string Label(string id)
        {
            if (id.StartsWith(Cargo)) { var g = ShipTrade.Good(id.Substring(Cargo.Length)); return g == null ? "crate" : g.kind == "timber" || g.kind == "bale" || g.kind == "coil" ? g.name.ToLowerInvariant() : (g.kind.StartsWith("sack") ? "sack of " : g.kind.StartsWith("barrel") ? "barrel of " : g.kind == "chest_small" ? "small chest of " : g.kind == "canister" ? "canister of " : "crate of ") + g.name.ToLowerInvariant(); }
            if (id == Dust) return "Fairy Dust canister"; if (id == Shovel) return "shovel"; if (id.StartsWith(Map)) return ShipTreasure.MapName(id.Substring(Map.Length)); if (id.StartsWith(Bottle)) return "bottle with a paper in it"; if (id == "ship:board") return "notice board"; if (id == "ship:board_yard") return "shipyard board"; if (id == "ship:cross") return "treasure cross"; if (id == "ship:dirt") return "heap of earth"; if (id == "ship:chest") return "treasure chest"; if (id == "ship:chest_small") return "small chest"; if (id == "ship:barrel_small") return "small barrel"; if (id == "ship:coil") return "coil of rope"; if (id == "ship:bell") return "ship's bell"; return id.Substring(5).Split('~')[0].Replace('_', ' ');
        }
        /// <summary>What any thing is called, one of these or one from the catalog.</summary>
        public static string NameOf(string id) => Is(id) ? Label(id) : Inventory.NameOf(id);

        public static Placed Thing(string id, string key)
        {
            var go = new GameObject("Placed_" + key.Substring(2)); string model = ModelOf(id); var m = Model(model); if (m != null) m.transform.SetParent(go.transform, false); var b = BoxOf(model); var box = go.AddComponent<BoxCollider>(); box.center = b.center; box.size = Vector3.Max(b.size, Vector3.one * 0.06f);
            var p = go.AddComponent<Placed>(); p.catalogueId = id; p.label = Label(id); p.Register(key); if (id.StartsWith(Map) || id.StartsWith(Bottle)) go.AddComponent<MapThing>().id = id; return p;
        }
        /// <summary>The host sets things out on free floor near a spot, for everybody.</summary>
        public static List<string> PutOut(string id, int n, Vector3 near)
        {
            var keys = new List<string>(); var size = BoxOf(Is(id) ? ModelOf(id) : "crate").size; var taken = new List<(Vector3, float)>(); Physics.SyncTransforms(); if (Physics.Raycast(near + Vector3.up * 1.2f, Vector3.down, out var f, 4f, ~0, QueryTriggerInteraction.Ignore)) near = f.point;
            for (int i = 0; i < n; i++) { var at = Shop.FreeFloor(near, size, taken); taken.Add((at, Mathf.Max(size.x, size.z) * 0.5f + 0.1f)); string k = HouseLayout.NewKey(); keys.Add(k); HouseLayout.Apply(new HouseLayout.State { key = k, id = id, present = true, pos = at, rot = Quaternion.Euler(0, i * 37 % 20 - 10, 0) }, true); } return keys;
        }
    }

    /// <summary>A treasure map, or a bottle with one in it: Use unrolls it.</summary>
    public class MapThing : MonoBehaviour, IUsable, IWorded
    {
        public string id;
        public string Word(FirstPersonController me) => id.StartsWith(ShipSmall.Bottle) ? "take the paper out" : "look at the map";
        public void Use(FirstPersonController by)
        {
            var p = GetComponent<Placed>(); if (id.StartsWith(ShipSmall.Bottle)) { ShipAsk.Send("uncork", new Newtonsoft.Json.Linq.JObject { ["key"] = p.key }); return; } string spot = id.Substring(ShipSmall.Map.Length); if (by.aiDriven || NetGame.Headless) by.LastUseSaid = ShipTreasure.Riddle(spot); else TreasureChart.Open(spot);
        }
    }
}
