using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Cooking;
using Together.Games;
using Together.Net;
using Together.Player;
using Together.World;
using UnityEngine;

namespace Together.Animals
{
    /// <summary>Somewhere fish live: a tank, a bowl, the lotus jar (FishTank, with its own Use), or a pool or pond.</summary>
    public class FishHome : MonoBehaviour
    {
        public static readonly List<FishHome> All = new List<FishHome>();
        public string key, what = "fish tank"; public int room = 6; public Pool pool;
        /// <summary>The water inside, in the thing's own space (tanks; a pool's water is asked of the pool).</summary>
        public Vector3 lo, hi;
        public readonly List<Swimmer> swim = new List<Swimmer>();
        public string shown = "";

        public class Swimmer
        {
            public string id; public Transform t, tail; public Vector3 pos, vel, target, mid, fwd, up; public float len, scale, phase, until, speed; public Quaternion fix, tailHome;
            public float Wag;      // (for checking)
        }

        /// <summary>Its fish are put away: nobody is near.</summary>
        [NonSerialized] public bool away;
        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }

        public static FishHome ByKey(string key) { foreach (var h in All) if (h != null && h.key == key) return h; return null; }

        public Vector3 Middle => pool != null ? pool.World(Vector2.zero, pool.spec.Level - 0.3f) : transform.TransformPoint((lo + hi) * 0.5f);
        /// <summary>The longest a fish can be drawn in here.</summary>
        public float MostLength => pool != null ? 1f : Mathf.Min(Mathf.Max(hi.x - lo.x, hi.z - lo.z) * 0.32f, Mathf.Min(hi.x - lo.x, hi.z - lo.z) * 0.55f);

        /// <summary>A spot in the water (in my own space) with this much room round it.</summary>
        public Vector3 Sample(float margin)
        {
            if (pool == null)
            {
                Vector3 m = new Vector3(margin, margin * 0.3f, margin), a = lo + m, b = hi - m, c = (lo + hi) * 0.5f;
                return new Vector3(a.x < b.x ? UnityEngine.Random.Range(a.x, b.x) : c.x, a.y < b.y ? UnityEngine.Random.Range(a.y, b.y) : c.y, a.z < b.z ? UnityEngine.Random.Range(a.z, b.z) : c.z);
            }
            var s = pool.spec; float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
            foreach (var p in s.points) { x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x); z0 = Mathf.Min(z0, p.y); z1 = Mathf.Max(z1, p.y); }
            // (somewhere with water enough over and under it: a pond is shallow all round its bank, a pool at its steps)
            for (int i = 0; i < 48; i++)
            {
                var l = new Vector2(UnityEngine.Random.Range(x0, x1), UnityEngine.Random.Range(z0, z1));
                if (!Clear(l, margin)) continue;
                float top = s.Level - 0.12f - margin * 0.3f, bed = -s.Depth(l) + 0.1f + margin * 0.3f;
                if (bed > top) continue;
                return new Vector3(l.x, UnityEngine.Random.Range(bed, top), l.y);
            }
            // (nowhere found: its middle, half way down)
            var most = s.Inmost; return new Vector3(most.x, (s.Level - s.Depth(most)) * 0.5f, most.y);
        }
        bool Clear(Vector2 l, float margin)
        {
            var s = pool.spec;
            return s.Inside(l) && s.Inside(l + new Vector2(margin, 0)) && s.Inside(l - new Vector2(margin, 0)) && s.Inside(l + new Vector2(0, margin)) && s.Inside(l - new Vector2(0, margin));
        }
        /// <summary>Is this spot (in my own space) in the water? slack: this far outside still counts; negative: it must be that far inside (less up and down).</summary>
        public bool Holds(Vector3 l, float slack = 0f)
        {
            float v = slack < 0 ? slack * 0.3f : slack;
            if (pool == null)
            {
                Vector3 c = (lo + hi) * 0.5f;
                bool Axis(float x, float a, float b, float mid, float s) => a - s < b + s ? x >= a - s && x <= b + s : Mathf.Abs(x - mid) < 0.004f;      // (too narrow for the margin: its middle line)
                return Axis(l.x, lo.x, hi.x, c.x, slack) && Axis(l.y, lo.y, hi.y, c.y, v) && Axis(l.z, lo.z, hi.z, c.z, slack);
            }
            var q = new Vector2(l.x, l.z);
            return (slack < 0 ? Clear(q, -slack) : pool.spec.Inside(q)) && l.y <= pool.spec.Level + v && l.y >= -pool.spec.Depth(q) - v;
        }
    }

    /// <summary>A tank, a bowl or a jar: Use with a whole fish in the hand puts it in; Use with empty hands lifts one out.</summary>
    public class FishTank : FishHome, IUsable
    {
        public static readonly Dictionary<string, (string what, int room)> Kinds = new Dictionary<string, (string, int)>
        {
            ["fish_tank"] = ("fish tank", 6), ["fish_tank_big"] = ("big fish tank", 16), ["fishbowl"] = ("goldfish bowl", 2), ["fish_jar_lotus"] = ("fish jar", 4),
        };

        public static void Attach(GameObject go, string id)
        {
            if (!Kinds.TryGetValue(id, out var k) || go.GetComponent<FishTank>() != null) return;
            var placed = go.GetComponent<Placed>(); var t = go.AddComponent<FishTank>();
            t.what = k.what; t.room = k.room; t.key = placed != null ? placed.key : null;
            var root = go.transform; bool marks = false; Vector3 a = default, b = default;
            foreach (var c in root.GetComponentsInChildren<Transform>(true))
            {
                if (c.name.EndsWith("__at_water_lo")) { a = root.InverseTransformPoint(c.position); marks = true; }
                else if (c.name.EndsWith("__at_water_hi")) b = root.InverseTransformPoint(c.position);
            }
            if (marks) { t.lo = Vector3.Min(a, b); t.hi = Vector3.Max(a, b); }
            else
            {
                // (older models have no marks: the bowl's water is its middle; the jar's is a shallow round of it near the top)
                var bb = Tool.LocalBounds(root); bool jar = id == "fish_jar_lotus";
                var c0 = new Vector3(bb.center.x, bb.min.y + bb.size.y * (jar ? 0.74f : 0.42f), bb.center.z);
                var half = new Vector3(bb.size.x * (jar ? 0.22f : 0.24f), bb.size.y * (jar ? 0.05f : 0.16f), bb.size.z * (jar ? 0.22f : 0.24f));
                t.lo = c0 - half; t.hi = c0 + half;
            }
        }

        void Start() { if (key == null) { var p = GetComponent<Placed>(); if (p != null) key = p.key; } }

        public void Use(FirstPersonController by)
        {
            var held = FishKeep.Holding(); var f = Fish.OfItem(held != null ? held.catalogueId : null);
            if (f != null) { FishKeep.Put(this, held); return; }
            if (held != null || Holder.Current != null) { UI.Toasts.Say("hand", $"Only a whole fish goes in the {what}.", "fishkeep"); return; }
            FishKeep.Take(this, by);
        }

        public string Word()
        {
            var held = FishKeep.Holding(); var f = Fish.OfItem(held != null ? held.catalogueId : null);
            if (f != null) return "put the " + f.name + " in";
            return held == null && Holder.Current == null && FishKeep.In(key).Count > 0 ? "lift a fish out" : null;
        }
    }

    /// <summary>
    /// Fish kept alive. Which fish live in which tank, bowl, jar, pool or pond is the host's to say (kept in fishkeep.json
    /// on their computer, told to everyone when it changes and to whoever arrives); every game draws them swimming
    /// for itself. A caught fish in the hand goes in with Use; from a tank one is lifted out again with empty hands;
    /// from a pool or a pond it is fished out with the rod. Into open water, Use lets it go.
    /// </summary>
    public class FishKeep : MonoBehaviour
    {
        public static FishKeep One { get; private set; }
        public static void Ensure()
        {
            if (One != null) return;
            One = new GameObject("FishKeep").AddComponent<FishKeep>(); DontDestroyOnLoad(One.gameObject);
            Fishing.InPool = (pool, at) => In(KeyOf(pool));
            Fishing.TakenFromPool = (pool, id) => One.Took(KeyOf(pool), id);
        }

        readonly Dictionary<string, List<string>> _homes = new Dictionary<string, List<string>>();
        static readonly List<string> _none = new List<string>();
        public static List<string> In(string key) => One != null && key != null && One._homes.TryGetValue(key, out var l) ? l : _none;
        public static int RoomFor(Fish f) => f.max < 25 ? 1 : f.max < 60 ? 2 : 3;
        public static int Used(string key) => In(key).Sum(id => Fish.Get(id) is Fish f ? RoomFor(f) : 1);
        public static Placed Holding() { var h = Hands.Instance; return h == null ? null : h.Held != null ? h.Held : h.Carried; }
        public static string KeyOf(Pool p)
        {
            if (p == null) return null;
            var placed = p.GetComponent<Placed>(); if (placed != null && placed.key != null) return placed.key;
            var at = p.transform.position; return $"pool@{Mathf.RoundToInt(at.x)},{Mathf.RoundToInt(at.z)}";
        }
        public static string Count(IEnumerable<string> ids) => string.Join(", ", ids.GroupBy(x => x).Select(g => { var f = Fish.Get(g.Key); string n = f != null ? f.name : g.Key; return g.Count() == 1 ? "a " + n : g.Count() + " " + n; }));

        // ------------------------------------------------------------------ kept on the host's computer
        [Serializable] class Entry { public string key; public List<string> fish = new List<string>(); }
        [Serializable] class Saved { public List<Entry> homes = new List<Entry>(); public List<string> ponds = new List<string>(); }
        static string PathOf => Path.Combine(Application.persistentDataPath, "fishkeep.json");
        bool _loaded;
        void Load()
        {
            _homes.Clear(); _ponds.Clear(); _arrive.Clear(); _loaded = true;
            if (Wildlife.Testing) return;
            try
            {
                if (File.Exists(PathOf))
                {
                    var saved = JsonUtility.FromJson<Saved>(File.ReadAllText(PathOf));
                    foreach (var e in saved.homes) if (e.key != null && e.fish.Count > 0) _homes[e.key] = e.fish;
                    if (saved.ponds != null) foreach (var k in saved.ponds) _ponds.Add(k);
                }
            }
            catch (Exception e) { Debug.LogWarning("[Fish] could not read fishkeep.json: " + e.Message); }
        }
        void Save()
        {
            if (Wildlife.Testing || !Kitchen.Decides) return;
            using var savingHere = Hitches.Took("saving", "the fish"); try { var s = new Saved(); foreach (var kv in _homes) if (kv.Value.Count > 0) s.homes.Add(new Entry { key = kv.Key, fish = kv.Value }); s.ponds.AddRange(_ponds); File.WriteAllText(PathOf, JsonUtility.ToJson(s)); }
            catch (Exception e) { Debug.LogWarning("[Fish] could not write fishkeep.json: " + e.Message); }
        }

        string Pack() { var o = new JObject(); foreach (var kv in _homes) if (kv.Value.Count > 0) o[kv.Key] = new JArray(kv.Value); return o.ToString(Newtonsoft.Json.Formatting.None); }
        void Changed(byte to = NetGame.Everyone)
        {
            if (to == NetGame.Everyone) Save();
            var net = NetGame.Instance; if (net != null && net.InRoom && net.IsHost) net.SendEnvelope(to, "fish.keep", Pack());
            var hub = Together.Phone.PhoneHub.Instance; if (hub != null) hub.Changed();
        }

        // ------------------------------------------------------------------ asking and deciding
        NetGame _net; bool _wasGuest;

        public static void Put(FishHome home, Placed food)
        {
            if (home == null || food == null || One == null) return;
            var net = NetGame.Instance;
            if (Kitchen.Decides) One.DoPut(net != null ? (byte)net.MyId : (byte)0, home.key, food.key);
            else net.SendEnvelope(RelayProtocol.HostId, "fish.put", home.key + "\n" + food.key);
        }
        public static void Take(FishHome home, FirstPersonController by)
        {
            if (home == null || One == null) return;
            var net = NetGame.Instance; var at = Spot(by);
            if (Kitchen.Decides) One.DoTake(net != null ? (byte)net.MyId : (byte)0, home.key, at, by.Yaw);
            else net.SendEnvelope(RelayProtocol.HostId, "fish.take", $"{home.key}\n{at.x:R}\n{at.y:R}\n{at.z:R}\n{by.Yaw:R}".Replace(',', '.'));
        }
        /// <summary>The rod took one out of a pool or a pond.</summary>
        public void Took(string key, string id)
        {
            var net = NetGame.Instance;
            if (Kitchen.Decides) { if (_homes.TryGetValue(key ?? "", out var l) && l.Remove(id)) Changed(); }
            else net.SendEnvelope(RelayProtocol.HostId, "fish.took", key + "\n" + id);
        }
        /// <summary>Let go into open water (the sea, a canal): it is gone.</summary>
        public static void Free(Placed food)
        {
            var net = NetGame.Instance; var f = Fish.OfItem(food.catalogueId); if (f == null) return;
            Water.Splash(food.transform.position, 0.3f); World.Shrines.FishBack(food.transform.position);
            UI.Toasts.Say("heart", $"You let the {f.name} go. It is off like a shot.", "fishkeep");
            if (Kitchen.Decides) { Hands.Instance?.LeaveBe(food); Fishing.Fresh.Remove(food.key); Kitchen.Remove(food); }
            else net.SendEnvelope(RelayProtocol.HostId, "fish.free", food.key);
        }

        static Vector3 Spot(FirstPersonController me)
        {
            var spot = me.transform.position + Quaternion.Euler(0, me.Yaw, 0) * new Vector3(0.3f, 0, 0.4f) * Mathf.Clamp(me.Size, 0.3f, 1f);
            if (Physics.Raycast(spot + Vector3.up * 0.8f, Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore) && !hit.collider.transform.IsChildOf(me.transform) && hit.collider.GetComponentInParent<FishTank>() == null) return hit.point + Vector3.up * 0.01f;
            return me.transform.position + Vector3.up * 0.01f;
        }

        void Tell(byte who, string line, string icon = "heart")
        {
            var net = NetGame.Instance;
            if (net == null || who == net.MyId) { UI.Toasts.Say(icon, line, "fishkeep"); LastSaid = line; Debug.Log("[Fish] " + line); }
            else net.SendEnvelope(who, "fish.say", line);
        }
        public string LastSaid { get; private set; } = "";

        void DoPut(byte from, string key, string foodKey)
        {
            var home = FishHome.ByKey(key); var net = NetGame.Instance;
            if (home == null || !Kitchen.Thing(foodKey, out var food)) return;
            var f = Fish.OfItem(food.catalogueId); if (f == null) return;
            if (Used(key) + RoomFor(f) > home.room) { Tell(from, In(key).Count == 0 ? $"The {home.what} is too small for {f.A}." : $"There is no room left in the {home.what} for {f.A}.", "hand"); return; }
            if (net == null || from == net.MyId) Hands.Instance?.LeaveBe(food); else net.LetGoOf(from, foodKey);
            Fishing.Fresh.Remove(foodKey); Kitchen.Remove(food);
            if (!_homes.TryGetValue(key, out var l)) _homes[key] = l = new List<string>();
            l.Add(f.id);
            Debug.Log($"[Fish] {f.A} into the {home.what} {key}: now {Count(l)}");
            Changed();
            Tell(from, $"The {f.name} swims off into the {home.what}.");
        }

        void DoTake(byte from, string key, Vector3 at, float yaw)
        {
            var home = FishHome.ByKey(key); var net = NetGame.Instance;
            if (home == null) return;
            if (!_homes.TryGetValue(key, out var l) || l.Count == 0) { Tell(from, $"There are no fish in the {home.what}. Put one in with a fish from the rod in your hand.", "hand"); return; }
            var f = Fish.Get(l[l.Count - 1]); l.RemoveAt(l.Count - 1);
            if (f != null)
            {
                var st = new HouseLayout.State { key = HouseLayout.NewKey(), id = f.Item, present = true, pos = at, rot = Quaternion.Euler(0, yaw + 90f, 0) };
                if (net != null) net.SendHandPlace(st); else HouseLayout.Apply(st, true);
                Fishing.Fresh[st.key] = at; LastKey = st.key;
                Tell(from, $"You lift the {f.name} out. It is at your feet.");
            }
            Changed();
        }
        public string LastKey { get; private set; }

        void OnEnvelope(byte from, string kind, string header, byte[] data)
        {
            if (kind == null || !kind.StartsWith("fish.")) return;
            var net = NetGame.Instance; if (net == null || (net.InRoom && from == net.MyId)) return;
            try
            {
                string[] p = (header ?? "").Split('\n');
                switch (kind)
                {
                    case "fish.keep":
                        if (from != RelayProtocol.HostId || net.IsHost) break;
                        _homes.Clear();
                        foreach (var kv in JObject.Parse(header)) _homes[kv.Key] = ((JArray)kv.Value).Select(x => (string)x).ToList();
                        { var hub = Together.Phone.PhoneHub.Instance; if (hub != null) hub.Changed(); }
                        break;
                    case "fish.say": if (from == RelayProtocol.HostId) { UI.Toasts.Say("heart", header, "fishkeep"); LastSaid = header; } break;
                    case "fish.put": if (net.IsHost && p.Length >= 2) DoPut(from, p[0], p[1]); break;
                    case "fish.take": if (net.IsHost && p.Length >= 5) DoTake(from, p[0], new Vector3(F(p[1]), F(p[2]), F(p[3])), F(p[4])); break;
                    case "fish.took": if (net.IsHost && p.Length >= 2 && _homes.TryGetValue(p[0], out var l) && l.Remove(p[1])) Changed(); break;
                    case "fish.free": if (net.IsHost && Kitchen.Thing(p[0], out var food) && Fish.OfItem(food.catalogueId) != null) { net.LetGoOf(from, p[0]); Fishing.Fresh.Remove(p[0]); Kitchen.Remove(food); } break;
                }
            }
            catch (Exception e) { Debug.LogWarning($"[Fish] bad '{kind}' from {from}: {e.Message}"); }
        }
        static float F(string s) => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture);

        // ------------------------------------------------------------------ a fish in the hand and water looked at
        /// <summary>What Use would do with the whole fish in my hand, looking where I am: "pool" (into that pool or pond), "free" (open water), or null.</summary>
        public static string HeldOver(FirstPersonController me, out Pool pool, out Placed held)
        {
            pool = null; held = Holding();
            if (me == null || me.head == null || held == null || Fish.OfItem(held.catalogueId) == null) return null;
            Vector3 from = me.head.position, dir = me.head.forward; float far = 3.2f * Mathf.Clamp(me.Size, 0.4f, 2f) + (me.ThirdPerson ? Vector3.Distance(from, me.transform.position) : 0f);
            if (me.LookingAt(out var hit, far) && hit.collider.GetComponentInParent<FishTank>() != null) return null;      // (the tank's own Use)
            for (float d = 0.2f; d <= far; d += 0.1f)
            {
                var q = from + dir * d;
                if (!Water.Over(q, out float s, out float bed) || q.y > s + 0.02f || s - bed < 0.1f) continue;
                if (Fishing.KindAt(q, out pool) == "pool") return "pool";
                return "free";
            }
            return null;
        }
        /// <summary>Use, with a whole fish in my hand: into the pool or pond I am looking at, or let go into open water. False if neither.</summary>
        public static bool UseHeld(FirstPersonController me)
        {
            string what = HeldOver(me, out var pool, out var held);
            if (what == null) return false;
            Ensure();
            if (what == "pool") Put(One.HomeOf(pool), held); else Free(held);
            return true;
        }
        public static string WordHeld(FirstPersonController me)
        {
            string what = HeldOver(me, out _, out var held); if (what == null) return null;
            var f = Fish.OfItem(held.catalogueId);
            return what == "pool" ? "put the " + f.name + " in" : "let the " + f.name + " go";
        }

        // ------------------------------------------------------------------ ponds: fish come to live in them

        readonly HashSet<string> _ponds = new HashSet<string>();      // the ponds whose fish have come once already (kept with the rest)
        readonly Dictionary<string, float> _arrive = new Dictionary<string, float>();
        /// <summary>A pond that has been fished gets one fish back this often, until it has what it began with.</summary>
        public const float ArrivesEvery = 20 * 60f;
        /// <summary>For tests: a fish comes back to a pond in three seconds.</summary>
        public static bool TestQuick;

        /// <summary>The fish a pond comes to hold by itself: goldfish, with koi in a pond of some size and a carp in a big one.</summary>
        public static List<string> PondFish(FishHome h)
        {
            var l = new List<string>(); if (h == null || h.pool == null || h.pool.spec == null) return l;
            float area = Mathf.Abs(PoolSpec.Area(h.pool.spec.Outline));
            int n = Mathf.Clamp(Mathf.RoundToInt(area / 3.5f), 2, 8), used = 0;
            for (int i = 0; i < n; i++)
            {
                string id = area >= 30 && i == 0 ? "carp" : area >= 10 && i % 3 == 1 ? "koi" : "goldfish";
                int room = RoomFor(Fish.Get(id));
                if (used + room > h.room) { id = "goldfish"; room = 1; if (used + room > h.room) break; }
                l.Add(id); used += room;
            }
            return l;
        }

        /// <summary>The host's, once a second: a new pond has its fish from the start (unless fish are kept in it
        /// already); a pond fished below what it began with gets them back one at a time.</summary>
        void PondsTick()
        {
            if (!Kitchen.Decides) return;
            bool changed = false;
            foreach (var h in FishHome.All)
            {
                if (h == null || h.pool == null || h.pool.spec == null || !h.pool.spec.pond || h.key == null) continue;
                var want = PondFish(h); var have = In(h.key);
                if (_ponds.Add(h.key))
                {
                    if (have.Count == 0 && want.Count > 0) { _homes[h.key] = new List<string>(want); Debug.Log($"[Fish] a new pond ({h.key}): {Count(want)} live in it"); }
                    changed = true; continue;
                }
                if (have.Count >= want.Count) { _arrive.Remove(h.key); continue; }
                if (!_arrive.TryGetValue(h.key, out float at)) { _arrive[h.key] = Time.time + (TestQuick ? 3f : ArrivesEvery); continue; }
                if (Time.time < at) continue;
                _arrive.Remove(h.key);
                // (the kind it is shortest of)
                string id = want.GroupBy(x => x).OrderByDescending(g => g.Count() - have.Count(y => y == g.Key)).First().Key;
                if (Used(h.key) + RoomFor(Fish.Get(id)) > h.room) continue;
                if (!_homes.TryGetValue(h.key, out var l)) _homes[h.key] = l = new List<string>();
                l.Add(id); changed = true;
                Debug.Log($"[Fish] the pond ({h.key}) has another {Fish.Get(id).name}: {Count(l)} now");
            }
            if (changed) Changed();
        }

        public FishHome HomeOf(Pool p)
        {
            if (p == null) return null;
            var h = p.GetComponent<FishHome>();
            if (h != null && p.spec != null) h.what = p.spec.pond ? "pond" : "pool";      // (its design can change from one to the other)
            if (h == null)
            {
                h = p.gameObject.AddComponent<FishHome>(); h.pool = p; h.key = KeyOf(p);
                bool pond = p.spec != null && p.spec.pond; h.what = pond ? "pond" : "pool";
                float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
                foreach (var q in p.spec.points) { x0 = Mathf.Min(x0, q.x); x1 = Mathf.Max(x1, q.x); z0 = Mathf.Min(z0, q.y); z1 = Mathf.Max(z1, q.y); }
                h.room = Mathf.Clamp(Mathf.RoundToInt((x1 - x0) * (z1 - z0) * 1.2f), 4, 40);
            }
            return h;
        }

        // ------------------------------------------------------------------ every frame: who decides, and the swimming
        float _nextScan;
        void Update() { using (Hitches.Took("fish")) Every(); }
        void Every()
        {
            var net = NetGame.Instance;
            if (_net == null && net != null) { _net = net; net.EnvelopeReceived += OnEnvelope; net.PlayerJoined += (id, _) => { if (net.IsHost) Changed(id); }; }
            bool guest = net != null && net.InRoom && !net.IsHost;
            if (!_loaded || (!guest && _wasGuest)) Load();
            if (guest && !_wasGuest) _homes.Clear();
            _wasGuest = guest;

            if (Time.time >= _nextScan)
            {
                _nextScan = Time.time + 1f;
                foreach (var p in Pool.All) if (p != null && p.spec != null) HomeOf(p);
                PondsTick();
            }
            var cam = Camera.main; Vector3 eye = cam != null ? cam.transform.position : (Hands.Instance != null ? Hands.Instance.transform.position : Vector3.zero);
            float dt = Time.deltaTime;
            for (int i = FishHome.All.Count - 1; i >= 0; i--)
            {
                var h = FishHome.All[i]; if (h == null) continue;
                if (h.key == null) { var pl = h.GetComponent<Placed>(); if (pl != null) h.key = pl.key; else continue; }
                var want = In(h.key); string sig = string.Join(",", want);
                // (a pool or pond made again from a changed design takes everything in it away: its fish are put back)
                if (h.swim.Count > 0 && h.swim.Exists(s => s.t == null)) { h.swim.RemoveAll(s => s.t == null); h.shown = h.swim.Count == 0 ? "" : null; }
                if (sig != h.shown) { Stock(h, want, sig); if (h.away) foreach (var s in h.swim) if (s.t != null) s.t.gameObject.SetActive(false); }
                // (nobody near enough to see them: put away, not only left still)
                float off = (h.Middle - eye).sqrMagnitude; bool away = off > 110f * 110f;
                if (away != h.away) { h.away = away; foreach (var s in h.swim) if (s.t != null) s.t.gameObject.SetActive(!away); }
                if (h.swim.Count == 0 || off > 70f * 70f) continue;
                foreach (var s in h.swim) Swim(h, s, dt);
            }
        }

        /// <summary>The fish drawn in a home are made to match who lives there (a plop for one more, a splash for one fewer).</summary>
        void Stock(FishHome h, List<string> want, string sig)
        {
            int before = h.swim.Count;
            // keep the ones that are still there swimming on as they were
            var left = new List<FishHome.Swimmer>(h.swim); h.swim.Clear();
            foreach (string id in want)
            {
                var old = left.Find(x => x.id == id);
                if (old != null) { left.Remove(old); h.swim.Add(old); continue; }
                var s = Make(h, id); if (s != null) h.swim.Add(s);
            }
            foreach (var s in left) if (s.t != null) Destroy(s.t.gameObject);
            if (h.shown != "" || before > 0 || want.Count == 1)
            {
                if (h.swim.Count > before) { Sounds.Play("plop", h.Middle, 0.5f); if (h.pool != null) Water.Ring(h.Middle, 0.4f); }
                else if (h.swim.Count < before) Sounds.Play("plash", h.Middle, 0.4f);
            }
            h.shown = sig;
        }

        FishHome.Swimmer Make(FishHome h, string id)
        {
            var f = Fish.Get(id); var prefab = f != null ? Resources.Load<GameObject>("Catalogue/" + f.Item) : null;
            if (prefab == null) { Debug.LogWarning("[Fish] no model for " + id); return null; }
            var go = Instantiate(prefab, h.transform); go.name = "Fish " + id;
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
            foreach (var r in go.GetComponentsInChildren<Rigidbody>(true)) Destroy(r);
            var root = go.transform; root.localPosition = Vector3.zero; root.localRotation = Quaternion.identity; root.localScale = Vector3.one;
            Vector3 At(string n, Vector3 or) { foreach (var c in root.GetComponentsInChildren<Transform>(true)) if (c.name.EndsWith("__at_" + n)) return root.InverseTransformPoint(c.position); return or; }
            var bb = Tool.LocalBounds(root);
            var s = new FishHome.Swimmer { id = id, t = root };
            Vector3 nose = At("nose", bb.center + Vector3.forward * bb.extents.z), tailroot = At("tailroot", bb.center - Vector3.forward * bb.extents.z * 0.6f), mid = At("mid", bb.center), dorsal = At("dorsal", mid + Vector3.up * 0.05f);
            s.mid = mid; s.fwd = (nose - tailroot).normalized; s.up = Vector3.ProjectOnPlane(dorsal - mid, s.fwd).normalized; if (s.up.sqrMagnitude < 0.5f) s.up = Vector3.up;
            s.fix = Quaternion.Inverse(Quaternion.LookRotation(s.fwd, s.up));
            float modelLen = Mathf.Max(0.02f, Mathf.Max(bb.size.x, Mathf.Max(bb.size.y, bb.size.z)));
            var rnd = new System.Random((h.key + id + h.swim.Count).GetHashCode());
            s.len = Mathf.Min(Mathf.Lerp(f.min, f.max, 0.25f + 0.3f * (float)rnd.NextDouble()) / 100f, h.MostLength);
            s.scale = s.len / modelLen; root.localScale = Vector3.one * s.scale;
            foreach (var c in root.GetComponentsInChildren<Transform>(true)) if (c.name.EndsWith("__tail")) { s.tail = c; s.tailHome = c.localRotation; }
            s.pos = h.Sample(s.len * 0.6f); s.target = h.Sample(s.len * 0.6f); s.phase = (float)rnd.NextDouble() * 6f;
            s.vel = (s.target - s.pos).normalized * 0.01f; s.speed = Mathf.Max(0.025f, s.len * (0.45f + 0.3f * (float)rnd.NextDouble()));
            Place(h, s);
            return s;
        }

        void Swim(FishHome h, FishHome.Swimmer s, float dt)
        {
            if (s.t == null) return;
            float now = Time.time; var to = s.target - s.pos;
            if (new Vector2(to.x, to.z).magnitude < s.len * 0.5f + 0.01f || now > s.until) { s.target = h.Sample(s.len * 0.6f); s.until = now + UnityEngine.Random.Range(4f, 9f); to = s.target - s.pos; }
            // (mostly level: fish don't swim nose up)
            // (never steeper than about fifteen degrees up or down)
            var level = new Vector3(to.x, 0, to.z); float flat = level.magnitude;
            if (flat < 1e-4f) { level = new Vector3(s.vel.x, 0, s.vel.z); if (level.sqrMagnitude < 1e-12f) level = Vector3.forward; flat = 1e-4f; }
            var want = level.normalized + Vector3.up * Mathf.Clamp(to.y / flat, -0.27f, 0.27f);
            float glide = 0.75f + 0.25f * Mathf.Sin(now * 0.7f + s.phase);
            // it turns about its own upright (a turn right round never goes over the top), and tips its nose separately
            var was = s.vel.sqrMagnitude > 1e-12f ? s.vel.normalized : want.normalized; var wn = want.normalized;
            float yaw = Mathf.Atan2(was.x, was.z) * Mathf.Rad2Deg, wantYaw = Mathf.Atan2(wn.x, wn.z) * Mathf.Rad2Deg, off = Mathf.DeltaAngle(yaw, wantYaw);
            yaw += Mathf.Clamp(off, -1f, 1f) * Mathf.Min(Mathf.Abs(off), (40f + Mathf.Abs(off) * 1.6f) * dt);
            float pitch = Mathf.Asin(Mathf.Clamp(was.y, -1f, 1f)) * Mathf.Rad2Deg, wantPitch = Mathf.Asin(Mathf.Clamp(wn.y, -1f, 1f)) * Mathf.Rad2Deg;
            pitch = Mathf.Clamp(Mathf.MoveTowards(pitch, wantPitch, 30f * dt), -16f, 16f);
            s.vel = Quaternion.Euler(-pitch, yaw, 0) * Vector3.forward * (s.speed * glide * Mathf.Lerp(1f, 0.45f, Mathf.Clamp01(Mathf.Abs(off) / 120f)));
            var next = s.pos + s.vel * dt;
            // (its middle keeps half its length from the glass or the bank, so neither nose nor tail ever passes through)
            // (one that finds itself where it shouldn't be, its pond made shallower round it, swims on to where it should)
            if (h.Holds(next, -s.len * 0.5f) || !h.Holds(s.pos, -s.len * 0.5f)) s.pos = next; else { s.target = h.Sample(s.len * 0.6f); s.until = now + 6f; s.vel *= 0.3f; }
            Place(h, s);
            if (s.tail != null)
            {
                s.Wag = Mathf.Sin(now * (5f + 6f * s.speed / Mathf.Max(0.05f, s.len)) + s.phase) * 24f;
                s.tail.localRotation = Quaternion.AngleAxis(s.Wag, s.up) * s.tailHome;
            }
        }

        static void Place(FishHome h, FishHome.Swimmer s)
        {
            var dir = s.vel.sqrMagnitude > 1e-10f ? s.vel.normalized : Vector3.forward;
            if (new Vector2(dir.x, dir.z).sqrMagnitude < 0.5f) dir = new Vector3(dir.x, 0, dir.z).sqrMagnitude > 1e-8f ? new Vector3(dir.x, 0, dir.z).normalized : Vector3.forward;
            var rot = Quaternion.LookRotation(dir, Vector3.up) * s.fix;
            s.t.localRotation = rot; s.t.localPosition = s.pos - rot * (s.mid * s.scale);
        }

        // ------------------------------------------------------------------ for the phone and the companions
        public static IEnumerable<(string what, string fish, Vector3 at)> Kept(bool wild = true)
        {
            foreach (var h in FishHome.All)
            {
                if (h == null || h.key == null) continue;
                // (the island's own ponds: their fish are nobody's, so the phone's list of what is kept leaves them out)
                bool islands = h.pool != null && Together.Build.WildPonds.Is(h.pool); if (islands && !wild) continue;
                var l = In(h.key); if (l.Count > 0) yield return (islands ? (Together.Build.WildPonds.NameOf(h.pool) ?? "the pond").Replace("the ", "") : h.what, Count(l), h.Middle);
            }
        }
    }
}
