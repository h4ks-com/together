using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;

namespace Together.Ships
{
    /// <summary>What a ship's model says about itself (Resources/Ships/{id}_marks.json, written by Art/ships/ship.py): where one can walk, its places, its masts,
    /// sails, cannons, rooms. Its own space in meters: +x starboard, +y up from the waterline, +z the bow.</summary>
    public class ShipPlan
    {
        public string id, name; public float length, beam, draft, height, mass;
        /// <summary>The floors to walk on: a grid each of heights in cm (-32768: no floor). Stairs are cells of rising height that meet the floors at both ends.</summary>
        public class Level { public string id, name; public float cell, x0, z0; public int nx, nz; public int[] rows; public float roof;
            [JsonIgnore] public short[] h;
            /// <summary>rows is run-length: value, count, value, count... along x first, then z.</summary>
            public void Unpack() { h = new short[nx * nz]; int k = 0; for (int i = 0; i + 1 < rows.Length; i += 2) for (int n = 0; n < rows[i + 1] && k < h.Length; n++) h[k++] = (short)rows[i]; while (k < h.Length) h[k++] = None; }
            public const short None = -32768;
            public bool At(float x, float z, out float y) { int i = Mathf.FloorToInt((x - x0) / cell), j = Mathf.FloorToInt((z - z0) / cell); y = 0; if (i < 0 || j < 0 || i >= nx || j >= nz) return false; short v = h[j * nx + i]; if (v == None) return false; y = v / 100f; return true; } }
        public class Place { public string id, kind, room, mast, side, node; public float[] at; public float yaw; public bool seat; public float size; [JsonIgnore] public Vector3 At => V(at); }
        public class Room { public string id, name, level; public float[] min, max; }
        public class Door { public string id, node; public float[] at; public float angle, width; public float[] slide; }
        public class Mast { public string id, node, broken; public float[] foot, top; public float breaks; }
        public class Sail { public string id, mast, node, furled, yard, kind; public float area, low, high; }
        public class Cannon { public string id, side, level, socket, port; public float[] at; public float yaw; }
        public class Hole { public string id, room, node, patch; public float[] at, normal; public bool below; }
        public class Box { public float[] c, s; public float yaw; }
        public List<Level> levels = new List<Level>(); public List<Place> places = new List<Place>(); public List<Room> rooms = new List<Room>(); public List<Door> doors = new List<Door>();
        public List<Mast> masts = new List<Mast>(); public List<Sail> sails = new List<Sail>(); public List<Cannon> cannons = new List<Cannon>(); public List<Hole> holes = new List<Hole>(); public List<Box> hull = new List<Box>();
        /// <summary>The boat pool: the water inside when it is open, and the node of its gate.</summary>
        public class Well { public float[] min, max, inside, outside; public string gate; public float open; }
        public Well well; public Dictionary<string, string> materials = new Dictionary<string, string>();

        public static Vector3 V(float[] a) => a == null || a.Length < 3 ? Vector3.zero : new Vector3(a[0], a[1], a[2]);
        public IEnumerable<Place> Of(string kind) => places.Where(p => p.kind == kind);
        /// <summary>The floor under a foot that was at height y: the one nearest to it, a step up or down at the most.</summary>
        public bool Floor(float x, float y, float z, out float floor, float step = 0.45f)
        {
            floor = y; float best = step; bool any = false; foreach (var l in levels) if (l.At(x, z, out float f) && Mathf.Abs(f - y) <= best) { best = Mathf.Abs(f - y); floor = f; any = true; } return any;
        }
        static readonly Dictionary<string, ShipPlan> _all = new Dictionary<string, ShipPlan>();
        public static ShipPlan Get(string id)
        {
            if (_all.TryGetValue(id, out var p)) return p; var t = Resources.Load<TextAsset>("Ships/" + id + "_marks"); if (t == null) { Debug.LogWarning("[Ships] no plan called " + id); return _all[id] = null; }
            p = JsonConvert.DeserializeObject<ShipPlan>(t.text); foreach (var l in p.levels) l.Unpack(); return _all[id] = p;
        }
    }

    /// <summary>All that is kept of a ship: whose, how she looks, what she carries, how she fares. The room's host keeps it (Ships/ShipBook.cs) and tells the others.</summary>
    public class ShipState
    {
        public string key, plan, owner, name = ""; public ShipLook look = new ShipLook();
        /// <summary>Where she lies (the world), and the harbor she is tied up at (null: at sea).</summary>
        public float x, z, yaw; public string harbor;
        public List<Cargo> cargo = new List<Cargo>(); public List<string> dust = new List<string>(); public float dustLeft;
        /// <summary>The harm done: water in her (0..1; at 1 she goes down), holes open and patched by id, torn sails 0..1 by id, masts gone by id, hull 0..1.</summary>
        public float water, hull = 1; public List<string> holes = new List<string>(), patched = new List<string>(), fallen = new List<string>(); public Dictionary<string, float> torn = new Dictionary<string, float>();
        public bool blackFlag, sunk, anchored = true; public string boat;      // (boat: the kind of small craft in her pool, null: none)
        public int crew;      // hired hands
        /// <summary>Furnishings, as the house builder keeps them, in the ship's own space.</summary>
        public List<string> things = new List<string>();
        /// <summary>Her beds and hammocks have been put aboard (once: after that they are furniture like any other, to be moved, swapped or sold).</summary>
        public bool beds;
        public class Cargo { public string id; public int n; public float paid; }
        /// <summary>(shipyard and trade) What is still owed on her to the yard; spare parts aboard ("plank", "canvas", "spar", "tar"); furniture stowed in the hold, by its catalog id.</summary>
        public float owed; public Dictionary<string, int> spares = new Dictionary<string, int>(); public List<string> stowed = new List<string>();
    }
    public class ShipLook
    {
        public string wood = "oak", paint = "black", trim = "gold", deck = "teak", sails = "cream", pattern = "plain", figurehead = "mermaid", stern = "windows", lantern = "brass", wheel = "classic", flag = "skull", cannon = "iron";
        public string sailPicture, flagPicture; public float wear, tatters;      // (pictures: ids in the ship picture store)
        public Dictionary<string, string> guns = new Dictionary<string, string>();      // (cannon place id -> kind; "" none; absent: look.cannon)
        public Dictionary<string, string> more = new Dictionary<string, string>();
    }
}
