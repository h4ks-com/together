using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Together.Build
{
    /// <summary>
    /// How the house has been rearranged: every piece moved, placed or removed in build mode, as one state per thing
    /// (its key, what it is, whether it is there, where, which way). Applying a state is the same for everyone, so the
    /// host's changes are sent as states and every game shows the same house. The host's (or a solo player's) layout is
    /// saved on their computer and comes back next time.
    /// </summary>
    public static class HouseLayout
    {
        [Serializable]
        public class State
        {
            public string key;          // "F:<group>" for the house's furniture, "P:<number>" for placed things
            public string id;           // catalogue id, for placed things
            public bool present = true;
            public Vector3 pos;
            public Quaternion rot = Quaternion.identity;
        }

        [Serializable] class Saved { public List<State> states = new List<State>(); public int next = 1; }

        static readonly Dictionary<string, State> _states = new Dictionary<string, State>();
        static int _next = 1;
        public static event Action<State> Changed;       // the host's game sends these to everyone
        /// <summary>Every change as it is applied in this game (whoever made it): placed, moved or removed.</summary>
        public static event Action<State> Applied;

        /// <summary>Nobody in particular: the game itself put it there.</summary>
        public const byte Nobody = 255;
        /// <summary>While a change is being applied: the id of whoever made it (Nobody: not a person's doing).</summary>
        public static byte By { get; private set; } = Nobody;

        /// <summary>Applies a change that this person made.</summary>
        public static void ApplyBy(byte who, State s, bool share)
        {
            byte was = By;
            By = who;
            try { Apply(s, share); } finally { By = was; }
        }

        static string FilePath => Path.Combine(Application.persistentDataPath, "house_layout.json");

        public static string NewKey() => "P:" + (_next++) + "_" + UnityEngine.Random.Range(1000, 9999);
        /// <summary>A key that begins so belongs to something picked out in the land (World/Gather.cs: left lying about, it tidies itself away).</summary>
        public const string WildMark = "P:w";
        public static string NewKey(bool wild) => wild ? WildMark + NewKey().Substring(2) : NewKey();

        /// <summary>What a key is right now (for undo), or a state saying "as the house was built" if untouched.</summary>
        public static State Current(string key)
        {
            if (_states.TryGetValue(key, out var s)) return Copy(s);
            if (Placed.All.TryGetValue(key, out var p)) return new State { key = key, id = p.catalogueId, present = true, pos = p.transform.position, rot = p.transform.rotation };
            return new State { key = key, present = false };
        }

        /// <summary>Has this key been placed, moved or removed (not just picked from the builder's list and still in hand)?</summary>
        public static bool Has(string key) => key != null && _states.ContainsKey(key);

        static State Copy(State s) => new State { key = s.key, id = s.id, present = s.present, pos = s.pos, rot = s.rot };

        /// <summary>Makes a thing be as described: placed, moved or removed. share: tell everyone (host) and save.</summary>
        public static void Apply(State s, bool share)
        {
            if (Together.Ships.ShipRooms.Keeps(s, share)) return;      // (a thing aboard a ship, or made over her deck: she keeps it)
            bool isNew = !_states.ContainsKey(s.key) && !Placed.CameWithAHouse(s.key);      // never placed before (just built)
            _states[s.key] = Copy(s);
            Placed.All.TryGetValue(s.key, out var p);
            if (!s.present)
            {
                if (p != null)
                {
                    string was = p.catalogueId;
                    // (what goes along with it in somebody's hands is not taken out with it)
                    Together.Net.NetGame.Instance?.FreeRiders(s.key); Together.Player.Hands.Instance?.Leaving(p);
                    if (p.IsHouseFurniture) p.gameObject.SetActive(false);
                    else Remove(p);
                    if (share) Together.Games.GamesHub.Removed(s.key, was);      // a chess board's pieces go with it
                }
                if (s.key.StartsWith(WildMark)) _states.Remove(s.key);      // (berries come and go by the hundred: nothing needs to remember one that is eaten)
            }
            else
            {
                if (p == null && !string.IsNullOrEmpty(s.id)) p = Spawn(s.id, s.key);
                if (p != null)
                {
                    // the same frame with another photo in it (or none)
                    if (!string.IsNullOrEmpty(s.id) && p.catalogueId != s.id && (s.id.Contains("#photo=") || (p.catalogueId ?? "").Contains("#photo="))
                        && Together.Phone.PhotoPrints.Split(p.catalogueId ?? "", out _) == Together.Phone.PhotoPrints.Split(s.id, out string photo))
                    {
                        p.catalogueId = s.id;
                        Together.Phone.PhotoPrints.Apply(p.gameObject, photo ?? "");
                    }
                    p.transform.SetPositionAndRotation(s.pos, s.rot);
                    // the same pool, made over
                    if (PoolSpec.Is(s.id) && p.catalogueId != s.id && PoolSpec.Read(s.id) is PoolSpec design && p.TryGetComponent<Pool>(out var pool)) { p.catalogueId = s.id; pool.Set(design); }
                    else if (PoolSpec.Is(s.id)) PoolDigger.Dirty();
                    p.gameObject.SetActive(true);
                    p.transform.SetPositionAndRotation(s.pos, s.rot);
                    if (p.IsHouseFurniture && (s.pos != p.homePosition || s.rot != p.homeRotation)) p.LightWhereItIs();
                }
            }
            if (share) { Changed?.Invoke(Copy(s)); SaveSoon(); }
            Applied?.Invoke(Copy(s));
            if (share && isNew && s.present && p != null) Together.Games.GamesHub.Built(p);      // a new rack comes stocked, a chess board with its pieces
        }

        /// <summary>Makes a placed thing from the catalogue, ready to be used (radios play, TVs show casts).</summary>
        public static Placed Spawn(string catalogueId, string key) { using (Hitches.Took("a thing put up", catalogueId)) return Make(catalogueId, key); }
        static Placed Make(string catalogueId, string key)
        {
            GameObject go;
            if (PoolSpec.Is(catalogueId))      // a swimming pool (Build/Pools.cs)
            {
                go = Pool.Make(catalogueId);
                if (go == null) return null;
                go.name = "Pool_" + key.Substring(2);
                var dug = go.AddComponent<Placed>();
                dug.catalogueId = catalogueId;
                dug.label = "swimming pool";
                dug.Register(key);
                return dug;
            }
            if (Together.Ships.ShipSmall.Is(catalogueId)) return Together.Ships.ShipSmall.Thing(catalogueId, key);      // (crates, a treasure map, a shovel)
            if (catalogueId.StartsWith("clone:"))
            {
                // a copy of one of the house's own pieces of furniture
                if (!Placed.All.TryGetValue(catalogueId.Substring(6), out var original)) { Debug.LogWarning("[Build] nothing to copy: " + catalogueId); return null; }
                go = UnityEngine.Object.Instantiate(original.gameObject);
                go.SetActive(true);
                var copied = go.GetComponent<Placed>();
                if (copied != null) UnityEngine.Object.DestroyImmediate(copied);
            }
            else if (Together.Items.UserItems.Is(catalogueId))
                go = Together.Items.UserItems.Make(catalogueId);      // made in Blender with the Together add-on (Items/UserItems.cs)
            else
            {
                // "sofa_02@mint": the sofa, recoloured mint; "fancy_picture_frame#photo=ab12": a frame with a printed photo
                string withoutPhoto = Together.Phone.PhotoPrints.Split(catalogueId, out string photo);
                int sort = withoutPhoto.IndexOf('~');      // "food_bits~tomato": the pile of chopped food, of tomato
                if (sort >= 0) withoutPhoto = withoutPhoto.Substring(0, sort);
                int at = withoutPhoto.IndexOf('@');
                string model = at < 0 ? withoutPhoto : withoutPhoto.Substring(0, at);
                var prefab = model == Together.Cooking.Flatpack.Box ? null : Resources.Load<GameObject>("Catalogue/" + model);
                if (prefab == null && model != Together.Cooking.Flatpack.Box) { Debug.LogWarning("[Build] nothing in the catalog called " + catalogueId); return null; }
                go = model == Together.Cooking.Flatpack.Box ? Together.Cooking.Flatpack.Make(catalogueId) : UnityEngine.Object.Instantiate(prefab);
                if (at >= 0) Colours.Apply(go, withoutPhoto.Substring(at + 1));
                Together.Phone.PhotoPrints.Apply(go, photo, withoutPhoto);      // (any frame can be given a photo: point at it and press Use)
            }
            go.name = (catalogueId.StartsWith("radio_") ? "Radio_P_" : "Placed_") + key.Substring(2);
            var p = go.GetComponent<Placed>() ?? go.AddComponent<Placed>();
            p.catalogueId = catalogueId;
            p.label = catalogueId.StartsWith("clone:") && Placed.All.TryGetValue(catalogueId.Substring(6), out var o) ? o.label
                : Together.Items.UserItems.Is(catalogueId) ? Together.Items.UserItems.Label(catalogueId)
                : catalogueId.Contains("#photo=") ? "printed photo"
                : catalogueId.StartsWith("pick_") ? Together.World.Wild.Of(catalogueId)?.name ?? catalogueId.Substring(5).Replace('_', ' ')
                : catalogueId.Replace('_', ' ').Replace("@", ", ");
            p.Register(key);
            Media.ScreenMirror.AddIfScreen(go);
            World.Mirrors.Look(go);                  // any mirror glass on it reflects
            Media.RgbCycle.Watch(go);                // RGB lighting on keyboards, PCs and monitors drifts through the colours      // placed TVs, monitors and the cinema screen show what the main TV shows
            if (catalogueId.StartsWith("radio_") && go.GetComponent<Media.Radio>() == null) go.AddComponent<Media.Radio>().label = "Radio";
            if (!catalogueId.StartsWith("clone:")) Together.Games.GamesHub.Attach(go, catalogueId);      // pool tables, cues, guns, racks, chess, mirror balls, baths
            if (!catalogueId.StartsWith("clone:")) Together.Cooking.Kitchen.Attach(go, Together.Phone.PhotoPrints.Split(catalogueId, out _).Split('@')[0]);      // food, pans, plates, cookers
            if (!catalogueId.StartsWith("clone:")) Floater.Attach(go, catalogueId);      // lilos, rings, the pool slide
            if (!catalogueId.StartsWith("clone:")) Together.Fly.Balloon.Attach(go, catalogueId);
            if (!catalogueId.StartsWith("clone:")) Together.Fly.Wings.Attach(go, catalogueId);      // wings to wear
            if (!catalogueId.StartsWith("clone:")) Together.Tricks.Toy.Attach(go, catalogueId);      // a pogo stick, a unicycle
            if (!catalogueId.StartsWith("clone:")) Together.Fly.Shoes.Attach(go, catalogueId);      // shoes to wear
            if (!catalogueId.StartsWith("clone:")) Together.Fly.Gloves.Attach(go, catalogueId);
            if (!catalogueId.StartsWith("clone:")) Together.Wear.Wearable.Attach(go, catalogueId);
            if (!catalogueId.StartsWith("clone:")) Ride.Attach(go, catalogueId);      // bicycles, boards and scooters
            if (!catalogueId.StartsWith("clone:")) Together.Park.ParkPiece.Attach(go, catalogueId);      // the skate park's ramps and rails
            if (!catalogueId.StartsWith("clone:")) Openable.Attach(go, Together.Phone.PhotoPrints.Split(catalogueId, out _).Split('@')[0]);      // doors, drawers and lids that open
            if (!catalogueId.StartsWith("clone:")) OpenShapes.Fit(go, Together.Phone.PhotoPrints.Split(catalogueId, out _).Split('@')[0]);      // shelves, tables: things go in and under them
            return p;
        }

        /// <summary>Takes a placed thing away at once. (Unity only destroys at the end of the frame: until then the dying
        /// thing still answered to its key, so a host's house arriving in the same frame moved the dying copy instead of
        /// making a new one, and the guest ended up without it.)</summary>
        static void Remove(Placed p)
        {
            if (p.key != null && Placed.All.TryGetValue(p.key, out var q) && q == p) Placed.All.Remove(p.key);
            p.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(p.gameObject);
        }

        /// <summary>A thing that came with a town's house and that nobody has touched is cleared away with the house's rooms: nothing is kept of it (Town/Town.Furnish.cs).</summary>
        public static void Gone(Placed p) { if (p != null && !Has(p.key)) Remove(p); }

        /// <summary>Everything that differs from the house as built (to send to someone who has just arrived).</summary>
        public static List<State> All() => _states.Values.Select(Copy).ToList();

        /// <summary>Back to the house as it was built (before applying someone else's layout).</summary>
        public static void ResetToBuilt()
        {
            foreach (var s in _states.Values.ToList())
            {
                Placed.All.TryGetValue(s.key, out var p);
                if (p == null) continue;
                if (p.IsHouseFurniture) { p.gameObject.SetActive(true); p.transform.SetPositionAndRotation(p.homePosition, p.homeRotation); }
                else Remove(p);
            }
            _states.Clear();
        }

        // ------------------------------------------------------------------ saving (the host's, or a solo player's)

        /// <summary>Off for runs started from the command line (tests), which must never change the player's saved house.</summary>
        public static bool SaveEnabled = true;
        static float _saveAt = -1;
        public static void SaveSoon() => _saveAt = Time.unscaledTime + 1f;

        public static void Tick()
        {
            if (_saveAt > 0 && Time.unscaledTime > _saveAt) { _saveAt = -1; Save(); }
        }

        public static void Save()
        {
            if (!SaveEnabled) return;
            using var savingHere = Hitches.Took("saving", "the things in the house"); try
            {
                File.WriteAllText(FilePath, JsonUtility.ToJson(new Saved { states = _states.Values.ToList(), next = _next }, true));
            }
            catch (Exception e) { Debug.LogWarning("[Build] couldn't save the house: " + e.Message); }
        }

        /// <summary>Puts my saved layout back (at the start, and after leaving someone else's room).</summary>
        /// <summary>My layout has been put back (so what is owed to it can be).</summary>
        public static bool Loaded { get; private set; }
        public static void LoadMine()
        {
            ResetToBuilt(); Loaded = true;
            if (!File.Exists(FilePath)) { YourHouse.BringBack(); return; }
            try
            {
                var saved = JsonUtility.FromJson<Saved>(File.ReadAllText(FilePath));
                _next = Math.Max(_next, saved.next);
                foreach (var s in saved.states) Apply(s, false);
                Debug.Log($"[Build] house layout loaded: {saved.states.Count} changes");
                Together.UI.StartupClock.Mark("your house's layout is in");
            }
            catch (Exception e) { Debug.LogWarning("[Build] couldn't read the saved house: " + e.Message); }
            YourHouse.BringBack();
        }

        // ------------------------------------------------------------------ undo and redo (the host's own changes)

        static readonly List<(State before, State after)> _undo = new List<(State, State)>();
        static readonly List<(State before, State after)> _redo = new List<(State, State)>();

        /// <summary>The host does something in build mode: remember how it was, then do it and share it.</summary>
        public static void Do(State after)
        {
            var before = Current(after.key);
            _undo.Add((before, Copy(after)));
            if (_undo.Count > 200) _undo.RemoveAt(0);
            _redo.Clear();
            if (Property.AskHost(after)) return;      // an owner, in their own rooms: the host checks and shares it
            ApplyBy(Me, after, true);
        }

        static byte Me => Together.Net.NetGame.Instance != null ? (byte)Together.Net.NetGame.Instance.MyId : Nobody;

        public static bool Undo()
        {
            if (_undo.Count == 0) return false;
            var (before, after) = _undo[_undo.Count - 1];
            _undo.RemoveAt(_undo.Count - 1);
            _redo.Add((before, after));
            if (!Property.AskHost(before)) Apply(before, true);
            return true;
        }

        public static bool Redo()
        {
            if (_redo.Count == 0) return false;
            var (before, after) = _redo[_redo.Count - 1];
            _redo.RemoveAt(_redo.Count - 1);
            _undo.Add((before, after));
            if (!Property.AskHost(after)) Apply(after, true);
            return true;
        }
    }
}
