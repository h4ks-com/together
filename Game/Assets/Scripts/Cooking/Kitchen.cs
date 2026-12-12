using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Cooking
{
    /// <summary>Something that says what Use will do to it, in words, for the centre pointer (null: nothing).</summary>
    public interface IWorded { string Word(FirstPersonController me); }

    /// <summary>
    /// Cooking, by hand. Ingredients are things like any other (carried, kept in the fridge, thrown). On a chopping
    /// board, Use chops one; Use on an ingredient beside a pan, pot, oven dish, plate or bowl puts it in (letting go of
    /// it over one does the same). A pan on a lit ring fries, a pot with water in it boils, a dish in the shut oven
    /// bakes; things cook as time passes, catch if nobody stirs, and burn if left. What went in decides what it is
    /// (Food.DishName). Use on a pan off the heat serves a helping onto the nearest empty plate, Use on a plate eats a
    /// bite, and an empty plate is dirty until it is scrubbed at a sink.
    ///
    /// One game decides for the room (the host's, or yours alone): everyone else asks it to do things and is told how
    /// every pan and plate stands. It is saved with the house.
    /// </summary>
    [DefaultExecutionOrder(-90)]
    public partial class Kitchen : MonoBehaviour
    {
        public static Kitchen Instance { get; private set; }

        /// <summary>What every pan, pot, dish, plate and bowl has in it, by its key.</summary>
        public static readonly Dictionary<string, VesselState> States = new Dictionary<string, VesselState>();
        /// <summary>Which rings are lit, by the cooker's key (bit n = ring n).</summary>
        public static readonly Dictionary<string, int> Rings = new Dictionary<string, int>();
        /// <summary>Which taps are running, by the sink's key.</summary>
        public static readonly HashSet<string> Taps = new HashSet<string>();
        /// <summary>How much of a thing has been used: knife strokes ("chop:key"), measures poured or bites taken ("use:key").</summary>
        public static readonly Dictionary<string, int> Used = new Dictionary<string, int>();

        /// <summary>Someone took the last bite of something: who (id, name), what it was, how good (0..1), whether it was burnt, who cooked it.</summary>
        public static event System.Action<int, string, string, float, bool, string> Finished;
        /// <summary>Something happened in the kitchen that others may notice: kind ("serve", "ready", "burning", "add", "chop"), key, words.</summary>
        public static event System.Action<string, string, string> Happened;

        static readonly HashSet<string> _changed = new HashSet<string>();
        static bool _othersChanged;
        NetGame _net;
        bool _wasGuest;
        float _helloAt = -1, _saveAt = -1, _stockAt = -1;

        public static bool Decides { get { var n = NetGame.Instance; return n == null || !n.InRoom || n.IsHost; } }
        static string FilePath => Path.Combine(Application.persistentDataPath, "kitchen.json");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Instance != null) return;
            var go = new GameObject("Kitchen");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<Kitchen>();
        }

        void Start()
        {
            LoadMine();
            HouseLayout.Applied += OnApplied;
            HouseSink.Find();
            _stockAt = Time.unscaledTime + 4f;
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-cooktest") >= 0) gameObject.AddComponent<KitchenTest>();
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-sinktest") >= 0) gameObject.AddComponent<SinkTest>();
        }

        public static VesselState Of(string key)
        {
            if (key == null) return new VesselState();
            if (!States.TryGetValue(key, out var s)) States[key] = s = new VesselState();
            return s;
        }

        // ------------------------------------------------------------------ catalogue things come to life

        /// <summary>Called for every catalogue thing as it is made, and for the house's own fitted pieces.</summary>
        public static void Attach(GameObject go, string id)
        {
            if (id == null) return;
            if (id.StartsWith("food_")) { if (go.GetComponent<FoodItem>() == null) go.AddComponent<FoodItem>(); return; }
            Vessel.Kind? kind = id == "cook_pan" || id == "wok" ? Vessel.Kind.Pan : id == "cook_pot" || id == "panela_barro" || id == "chugunok" || id == "cuscuzeira" ? Vessel.Kind.Pot : id == "cook_dish" ? Vessel.Kind.Dish
                : id == "cook_plate" ? Vessel.Kind.Plate : id == "cook_bowl" ? Vessel.Kind.Bowl : (Vessel.Kind?)null;
            if (kind != null) { var v = go.GetComponent<Vessel>() ?? go.AddComponent<Vessel>(); v.kind = kind.Value; return; }
            if (id == "cook_board") { if (go.GetComponent<ChopBoard>() == null) go.AddComponent<ChopBoard>(); return; }
            if (id == "cooker_house" || id == "stove_retro" || id == "bbq_grill" || id == "fogao_lenha" || id == "pechka") { if (go.GetComponent<Cooker>() == null) go.AddComponent<Cooker>(); return; }
            if (IsBin(id)) { if (go.GetComponent<Bin>() == null) go.AddComponent<Bin>(); return; }
            if (id.Contains("sink")) { if (go.GetComponent<Sink>() == null) go.AddComponent<Sink>(); return; }
        }

        /// <summary>What a kitchen thing is called ("chopped tomato", "frying pan"), or null if it isn't one.</summary>
        public static string Label(string catalogueId)
        {
            if (catalogueId == null) return null;
            if (catalogueId.StartsWith("food_"))
            {
                var i = Food.Get(catalogueId);
                return i == null ? null : Food.IsChopped(catalogueId) ? "chopped " + i.name : i.name;
            }
            switch (catalogueId)
            {
                case "cook_pan": return "frying pan";
                case "cook_pot": return "saucepan";
                case "cook_dish": return "oven dish";
                case "cook_plate": return "plate";
                case "cook_bowl": return "bowl";
                case "cook_board": return "chopping board";
                case "wok": return "wok";
                case "panela_barro": return "clay pot";
                case "chugunok": return "chugunok";
                case "cuscuzeira": return "cuscuzeira";
            }
            return null;
        }

        /// <summary>A key for something in the kitchen: a placed thing's own, or a fitted piece's (as its doors use).</summary>
        public static string KeyOf(Component c)
        {
            if (c == null) return null;
            var p = c.GetComponent<Placed>();
            if (p != null) return p.key;
            var o = c.GetComponent<Openable>();
            if (o != null) return o.Key;
            var group = c.GetComponentInParent<Placed>();
            return "H:" + c.name + "@" + (group != null ? group.key : "");
        }

        // ------------------------------------------------------------------ doing things

        /// <summary>I do something (add, chop, stir, serve, bite, scrub, ring, tap, eatraw): done here if this game
        /// decides, else the host is asked.</summary>
        public static void Do(string act, JObject a = null)
        {
            a = a ?? new JObject();
            a["a"] = act;
            var net = NetGame.Instance;
            a["by"] = net != null ? net.MyId : 0;
            a["who"] = net != null ? net.playerName : "Player";
            if (Decides) { if (Instance != null) Instance.Execute(a); }
            else net.SendEnvelope(RelayProtocol.HostId, "cookdo", a.ToString(Formatting.None));
        }

        /// <summary>The same, done by somebody who is not a player with a game of their own (the shopkeeper): only where the kitchen is decided.</summary>
        public static void DoAs(string act, JObject a, int by, string who)
        {
            if (!Decides || Instance == null) return;
            a = a ?? new JObject();
            a["a"] = act; a["by"] = by; a["who"] = who;
            Instance.Execute(a);
        }

        static void Changed(string key) { if (key != null) _changed.Add(key); if (Instance != null) Instance._saveAt = Time.unscaledTime + 2f; }
        static void OthersChanged() { _othersChanged = true; if (Instance != null) Instance._saveAt = Time.unscaledTime + 2f; }

        /// <summary>A moment everyone sees or hears (a knife stroke, a stir, a bite).</summary>
        static void Fx(string kind, string key, string text = null, int by = -1)
        {
            var j = new JObject { ["t"] = kind, ["k"] = key, ["by"] = by };
            if (text != null) j["text"] = text;
            var net = NetGame.Instance;
            if (net != null && net.InRoom) net.SendEnvelope(NetGame.Everyone, "cook", new JObject { ["fx"] = j }.ToString(Formatting.None));
            PlayFx(j);
        }

        void Execute(JObject a)
        {
            string act = (string)a["a"];
            int by = (int?)a["by"] ?? 0;
            string who = (string)a["who"] ?? "Someone";
            string k = (string)a["k"], f = (string)a["f"];
            switch (act)
            {
                case "add": AddTo(f, k, by, who); break;
                case "chop": Chop(f, by); break;
                case "eatraw": EatRaw(f, by, who); break;
                case "stir":
                {
                    var s = Of(k);
                    if (s.bits.Count == 0) break;
                    s.sinceStir = 0; s.stirs++;
                    float mean = s.bits.Average(b => b.cook);
                    foreach (var b in s.bits) b.cook = Mathf.Lerp(b.cook, mean, 0.3f);
                    s.cookId = by; s.cookName = who;
                    Changed(k); Fx("stir", k, null, by);
                    break;
                }
                case "serve": Serve(k, (string)a["to"], by, who); break;
                case "bite": Bite(k, by, who); break;
                case "scrub":
                {
                    var s = Of(k);
                    if (!s.dirty) break;
                    s.scrubs++;
                    if (s.scrubs >= 3)
                    {
                        s.dirty = false; s.scrubs = 0;
                        Wallet.Earn(who, 0.5f, "washing up");
                        Fx("clean", k, null, by);
                    }
                    else Fx("scrub", k, null, by);
                    Changed(k);
                    break;
                }
                case "ring":
                {
                    string c = (string)a["c"];
                    int i = (int?)a["i"] ?? 0;
                    bool on = (bool?)a["on"] ?? false;
                    Rings.TryGetValue(c ?? "", out int mask);
                    mask = on ? mask | (1 << i) : mask & ~(1 << i);
                    if (mask != 0) Rings[c] = mask; else Rings.Remove(c);
                    Cooker.LitAt[c + "/" + i] = Time.time;
                    OthersChanged(); Fx(on ? "ringon" : "ringoff", c, null, by);
                    break;
                }
                case "binin": case "tip": case "bag": case "bagin": Rubbish(act, a, by, who); break;
                case "tap":
                {
                    string s = (string)a["s"];
                    if ((bool?)a["on"] ?? false) { Taps.Add(s); Sink.RunningSince[s] = Time.time; } else Taps.Remove(s);
                    OthersChanged(); Fx("tap", s, null, by);
                    break;
                }
            }
        }

        static bool Thing(string key, out Placed p) { p = null; return key != null && Placed.All.TryGetValue(key, out p) && p != null; }

        static void Remove(Placed p)
        {
            Used.Remove("chop:" + p.key); Used.Remove("use:" + p.key);
            HouseLayout.Apply(new HouseLayout.State { key = p.key, id = p.catalogueId, present = false }, true);
        }

        /// <summary>One measure of this thing is taken (a whole tomato goes; a bag of pasta has several).</summary>
        static void UseUp(Placed food, Ingredient ing)
        {
            if (ing.uses > 1 && !Food.IsChopped(food.catalogueId))
            {
                Used.TryGetValue("use:" + food.key, out int n);
                n++;
                if (n >= ing.uses) Remove(food);
                else { Used["use:" + food.key] = n; OthersChanged(); }
            }
            else Remove(food);
        }

        void AddTo(string f, string k, int by, string who)
        {
            if (!Thing(f, out var food) || !Thing(k, out var vp)) return;
            var ing = Food.Get(food.catalogueId);
            var v = vp.GetComponent<Vessel>();
            if (ing == null || v == null) return;
            var s = Of(k);
            if (s.bits.Count >= v.Room) { Fx("full", k, null, by); return; }
            s.bits.Add(new Bit { id = ing.id, cut = Food.IsChopped(food.catalogueId) || !ing.chops || ing.uses > 1 });
            s.dish = null; s.bites = s.bitesOf = 0;
            s.dirty = false; s.scrubs = 0; s.rang = false;
            s.cookId = by; s.cookName = who;
            UseUp(food, ing);
            Changed(k);
            Fx("add", k, ing.name, by);
            Happened?.Invoke("add", k, who + " put " + ing.name + " in the " + (Label(vp.catalogueId) ?? "pan"));
        }

        void Chop(string f, int by)
        {
            if (!Thing(f, out var food)) return;
            var ing = Food.Get(food.catalogueId);
            if (ing == null || !ing.chops || Food.IsChopped(food.catalogueId)) return;
            Used.TryGetValue("chop:" + f, out int n);
            n++;
            Fx("chop", f, null, by);
            if (n < 4) { Used["chop:" + f] = n; return; }
            Used.Remove("chop:" + f);
            var pos = food.transform.position;
            var rot = Quaternion.Euler(0, food.transform.eulerAngles.y, 0);
            if (ing.uses > 1)
            {
                // a piece comes off the loaf, the wedge, the bar: the rest stays, the chopped piece lies beside it
                var b = food.Bounds;
                pos = new Vector3(b.center.x, b.min.y, b.center.z) + rot * Vector3.right * (b.extents.x + 0.06f);
                UseUp(food, ing);
            }
            else Remove(food);
            HouseLayout.Apply(new HouseLayout.State { key = HouseLayout.NewKey(), id = "food_bits~" + ing.id, present = true, pos = pos, rot = rot }, true);
            Happened?.Invoke("chop", f, "chopped " + ing.name);
        }

        void EatRaw(string f, int by, string who)
        {
            if (!Thing(f, out var food)) return;
            var ing = Food.Get(food.catalogueId);
            if (ing == null || !ing.rawOk) return;
            Fx("bite", f, null, by);
            if (ing.uses > 1 && !Food.IsChopped(food.catalogueId)) { UseUp(food, ing); return; }
            Used.TryGetValue("use:" + f, out int n);
            n++;
            if (n >= 3) { Remove(food); Finished?.Invoke(by, who, ing.name, 0.75f, false, null); }
            else { Used["use:" + f] = n; OthersChanged(); }
        }

        void Serve(string k, string to, int by, string who)
        {
            if (k == null || to == null || k == to) return;
            var s = Of(k); var p = Of(to);
            if (s.bits.Count == 0 || p.bits.Count > 0) return;
            if (s.bitesOf == 0) { s.bitesOf = Mathf.Clamp((s.bits.Count + 1) / 2, 1, 4); s.bites = s.bitesOf; }
            var c = s.Copy();
            p.bits = c.bits;
            p.water = s.water > 0.05f ? 0.5f : 0f;
            p.method = Food.Doneness(s) < 0 ? "raw" : s.method;
            p.stirs = s.stirs;
            p.dish = Food.DishName(s);
            p.quality = Food.Quality(s);
            p.bites = p.bitesOf = 5;
            p.dirty = false; p.scrubs = 0;
            p.cookId = s.cookId; p.cookName = s.cookName;
            s.bites--;
            if (s.bites <= 0) Empty(s);
            Changed(k); Changed(to);
            Fx("serve", to, p.dish, by);
            Happened?.Invoke("serve", to, who + " served " + p.dish);
        }

        static void Empty(VesselState s)
        {
            s.bits.Clear();
            s.water = 0; s.bites = s.bitesOf = 0; s.method = ""; s.stirs = 0; s.sinceStir = 0; s.rang = false; s.dish = null;
            s.dirty = true; s.scrubs = 0;
        }

        void Bite(string k, int by, string who)
        {
            var s = Of(k);
            if (s.bits.Count == 0) return;
            if (s.dish == null || s.bitesOf == 0)
            {
                // put together on the plate, or eaten straight from the pan
                s.dish = Food.DishName(s);
                s.quality = Food.Quality(s);
                s.bites = s.bitesOf = Mathf.Clamp(2 + s.bits.Count, 3, 6);
            }
            if (s.bites == s.bitesOf && s.cookName != null && s.cookName != who && Food.Doneness(s) >= 0)
                Wallet.Earn(s.cookName, 2f, "cooking " + s.dish + " for " + who);
            s.bites--;
            if (s.bites <= 0)
            {
                bool burnt = Food.Doneness(s) == 2;
                string dish = s.dish, cook = s.cookName;
                float q = s.quality;
                Empty(s);
                Changed(k);
                Fx("ate", k, dish + ". " + Food.Verdict(q, burnt), by);
                Finished?.Invoke(by, who, dish, q, burnt, cook);
            }
            else { Changed(k); Fx("bite", k, null, by); }
        }

        // ------------------------------------------------------------------ letting go of something over a pan puts it in; a pan let go by a ring sits on it

        void OnApplied(HouseLayout.State st)
        {
            if (!Decides || !st.present || st.key == null || !st.key.StartsWith("P:")) return;
            if (!Placed.All.TryGetValue(st.key, out var p) || p == null) return;
            if (IntoBin(p, st)) return;
            if (p.GetComponent<FoodItem>() != null)
            {
                Vector3 c = p.Bounds.center;
                foreach (var v in Vessel.All)
                {
                    if (v == null || !v.gameObject.activeInHierarchy || v.Key == null || !v.Catches(c)) continue;
                    StartCoroutine(Later(() => AddTo(st.key, v.Key, v.LastBy, v.LastWho)));
                    return;
                }
            }
            var vessel = p.GetComponent<Vessel>();
            if (vessel != null && (vessel.kind == Vessel.Kind.Pan || vessel.kind == Vessel.Kind.Pot))
            {
                foreach (var cooker in Cooker.All)
                {
                    if (cooker == null) continue;
                    int i = cooker.RingNear(p.transform.position, 0.16f);
                    if (i < 0) continue;
                    Vector3 on = cooker.RingPoint(i);
                    if ((on - p.transform.position).sqrMagnitude < 0.0004f) return;
                    var rot = p.transform.rotation;
                    string key = st.key, id = p.catalogueId;
                    StartCoroutine(Later(() => HouseLayout.Apply(new HouseLayout.State { key = key, id = id, present = true, pos = on, rot = Quaternion.Euler(0, rot.eulerAngles.y, 0) }, true)));
                    return;
                }
            }
        }

        static System.Collections.IEnumerator Later(System.Action what) { yield return null; what(); }

        // ------------------------------------------------------------------ every frame: heat

        void Update()
        {
            if (_net == null && NetGame.Instance != null)
            {
                _net = NetGame.Instance;
                _net.EnvelopeReceived += OnEnvelope;
                _net.PlayerJoined += (id, _) => { if (_net.IsHost) { _net.SendEnvelope(id, "cook", new JObject { ["all"] = Snapshot() }.ToString(Formatting.None)); Wallet.Tell(id); } };
            }
            bool guest = _net != null && _net.InRoom && !_net.IsHost;
            if (guest && !_wasGuest) { ReadAll(null); _helloAt = Time.unscaledTime + 1.5f; }
            if (_helloAt > 0 && Time.unscaledTime > _helloAt && guest) { _helloAt = -1; _net.SendEnvelope(RelayProtocol.HostId, "cookhello", "{}"); }
            if (!guest && _wasGuest) LoadMine();
            _wasGuest = guest;

            if (Decides)
            {
                float dt = Mathf.Min(Time.deltaTime, 0.25f);
                foreach (var c in Cooker.All) if (c != null && c.isActiveAndEnabled) c.Heat(dt);
                foreach (var s in Sink.All) if (s != null && s.isActiveAndEnabled) s.Run(dt);
                if (_stockAt > 0 && Time.unscaledTime > _stockAt) { _stockAt = -1; Stock.IfNew(); }
                BinTick();
                Flush();
                if (_saveAt > 0 && Time.unscaledTime > _saveAt) { _saveAt = -1; Save(); }
            }
            Steam.Draw();
        }

        float _sentAt;

        /// <summary>The cooker says this pan had heat this frame (so everyone is kept up with how it is doing).</summary>
        public static void Heated(string key) { if (key != null) _heated.Add(key); }
        static readonly HashSet<string> _heated = new HashSet<string>();

        void Flush()
        {
            // what is on the heat is sent once a second; what someone did, at once
            if (_heated.Count > 0 && Time.unscaledTime - _sentAt > 1f) { foreach (var k in _heated) _changed.Add(k); _heated.Clear(); _sentAt = Time.unscaledTime; _saveAt = Time.unscaledTime + 5f; }
            if (_changed.Count == 0 && !_othersChanged) return;
            if (_net != null && _net.InRoom)
            {
                var j = new JObject();
                if (_changed.Count > 0)
                {
                    var v = new JObject();
                    foreach (var k in _changed) if (States.TryGetValue(k, out var s)) v[k] = JObject.FromObject(s);
                    j["v"] = v;
                }
                if (_othersChanged) { j["rings"] = JObject.FromObject(Rings); j["taps"] = new JArray(Taps.ToArray()); j["used"] = JObject.FromObject(Used); }
                _net.SendEnvelope(NetGame.Everyone, "cook", j.ToString(Formatting.None));
            }
            _changed.Clear();
            _othersChanged = false;
        }

        // ------------------------------------------------------------------ messages

        void OnEnvelope(byte from, string kind, string header, byte[] data)
        {
            if (kind != "cook" && kind != "cookdo" && kind != "cookhello" && kind != "wallet") return;
            if (_net != null && _net.InRoom && from == _net.MyId) return;
            try
            {
                if (kind == "wallet") { Wallet.Heard(from, JObject.Parse(header)); return; }
                if (kind == "cookhello") { if (_net.IsHost) { _net.SendEnvelope(from, "cook", new JObject { ["all"] = Snapshot() }.ToString(Formatting.None)); Wallet.Tell(from); } return; }
                if (kind == "cookdo") { if (_net.IsHost) { var a = JObject.Parse(header); a["by"] = (int)from; a["who"] = _net.NameOf(from) ?? (string)a["who"]; Execute(a); } return; }
                var h = JObject.Parse(header);
                if (h["fx"] is JObject fx) { PlayFx(fx); return; }
                if (from != RelayProtocol.HostId) return;      // only the host says how the kitchen stands
                if (h["all"] is JObject all) { ReadAll(all); return; }
                if (h["v"] is JObject v) foreach (var p in v.Properties()) States[p.Name] = p.Value.ToObject<VesselState>();
                if (h["rings"] is JObject r) { Rings.Clear(); foreach (var p in r.Properties()) Rings[p.Name] = (int)p.Value; }
                if (h["taps"] is JArray t) { Taps.Clear(); foreach (var x in t) Taps.Add((string)x); }
                if (h["used"] is JObject u) { Used.Clear(); foreach (var p in u.Properties()) Used[p.Name] = (int)p.Value; }
            }
            catch (System.Exception e) { Debug.LogWarning($"[Cook] bad '{kind}' message from {from}: {e.Message}"); }
        }

        public static JObject Snapshot() => new JObject
        {
            ["v"] = JObject.FromObject(States.Where(kv => kv.Value.bits.Count > 0 || kv.Value.dirty || kv.Value.water > 0).ToDictionary(kv => kv.Key, kv => kv.Value)),
            ["rings"] = JObject.FromObject(Rings), ["taps"] = new JArray(Taps.ToArray()), ["used"] = JObject.FromObject(Used),
        };

        public static void ReadAll(JObject j)
        {
            States.Clear(); Rings.Clear(); Taps.Clear(); Used.Clear();
            if (j == null) return;
            if (j["v"] is JObject v) foreach (var p in v.Properties()) States[p.Name] = p.Value.ToObject<VesselState>();
            if (j["rings"] is JObject r) foreach (var p in r.Properties()) Rings[p.Name] = (int)p.Value;
            if (j["taps"] is JArray t) foreach (var x in t) Taps.Add((string)x);
            if (j["used"] is JObject u) foreach (var p in u.Properties()) Used[p.Name] = (int)p.Value;
        }

        // ------------------------------------------------------------------ what everyone sees and hears of it

        static void PlayFx(JObject fx)
        {
            string t = (string)fx["t"], k = (string)fx["k"], text = (string)fx["text"];
            int by = (int?)fx["by"] ?? -1;
            var net = NetGame.Instance;
            bool mine = by >= 0 && by == (net != null ? net.MyId : 0);
            Vector3 at = Vector3.zero;
            Placed p = null;
            if (k != null && Placed.All.TryGetValue(k, out p) && p != null) at = p.Bounds.center;
            else
            {
                foreach (var c in Cooker.All) if (c != null && c.Key == k) at = c.transform.position + Vector3.up * 0.9f;
                foreach (var s in Sink.All) if (s != null && s.Key == k) at = s.Spout;
            }
            var vessel = p != null ? p.GetComponent<Vessel>() : null;
            switch (t)
            {
                case "chop":
                    Games.Sounds.Play("chop", at, 0.5f);
                    foreach (var b in ChopBoard.All) if (b != null && p != null && b.Holds(p)) b.Stroke(at);
                    break;
                case "stir": Games.Sounds.Play("stir", at, 0.4f); if (vessel != null) vessel.StirShow(); break;
                case "add": Games.Sounds.Play(vessel != null && vessel.Hot ? "sizzle" : "plop", at, 0.45f); break;
                case "serve": Games.Sounds.Play("plate", at, 0.4f); break;
                case "bite": Games.Sounds.Play("bite", at, 0.5f); break;
                case "ate": Games.Sounds.Play("bite", at, 0.5f); if (mine && text != null) Games.GamesHub.Hint("That was " + text, 4f); break;
                case "scrub": Games.Sounds.Play("wash", at, 0.5f, 1.3f); if (vessel != null) vessel.ScrubShow(); break;
                case "clean": Games.Sounds.Play("plate", at, 0.5f, 1.2f); if (mine) Games.GamesHub.Hint("Sparkling.", 2f); break;
                case "ringon": Games.Sounds.Play("ring", at, 0.4f); break;
                case "ringoff": Games.Sounds.Play("click", at, 0.25f, 0.6f); break;
                case "tap": Games.Sounds.Play("click", at, 0.2f, 0.7f); break;
                case "full": if (mine) Games.GamesHub.Hint("There's no more room in that.", 2.5f); break;
                case "ready": Games.Sounds.Play("ding", at, 0.6f); break;
                case "hint": if (mine && text != null) Games.GamesHub.Hint(text, 3.5f); break;
                case "binin": Games.Sounds.Play("flap", at, 0.45f, 0.7f); LidFlap(k); break;
                case "bag": Games.Sounds.Play("flap", at, 0.5f, 0.55f); if (mine) Games.GamesHub.Hint("Bag tied. It goes out in the wheelie bin at the front.", 3.5f); break;
                case "pour": Games.Sounds.Play("wash", at, 0.55f, 0.8f); foreach (var s in Sink.All) if (s != null && s.Key == k) s.Splash(); if (mine && text != null) Games.GamesHub.Hint(text, 2f); break;
                case "news": if (text != null) Together.UI.Toasts.Say("home", text, "binday"); break;
            }
        }

        /// <summary>The cooker found a pan just done, or just starting to burn (the game that decides calls this).</summary>
        public static void Moment(string kind, string key, string words)
        {
            Fx(kind, key, words);
            Happened?.Invoke(kind, key, words);
        }

        // ------------------------------------------------------------------ saving

        [System.Serializable] class SavedVessel { public string key; public VesselState state; }
        [System.Serializable] class SavedUse { public string key; public int n; }
        [System.Serializable] class Saved { public List<SavedVessel> vessels = new List<SavedVessel>(); public List<SavedUse> used = new List<SavedUse>(); public bool stocked; }

        public static bool Stocked;

        static void Save()
        {
            if (!HouseLayout.SaveEnabled || !Decides) return;
            var net = NetGame.Instance;
            if (net != null && net.InRoom && !net.IsHost) return;
            try
            {
                var s = new Saved { stocked = Stocked };
                foreach (var kv in States) if (kv.Value.bits.Count > 0 || kv.Value.dirty || kv.Value.water > 0) s.vessels.Add(new SavedVessel { key = kv.Key, state = kv.Value });
                foreach (var kv in Used) s.used.Add(new SavedUse { key = kv.Key, n = kv.Value });
                File.WriteAllText(FilePath, JsonUtility.ToJson(s, true));
            }
            catch (System.Exception e) { Debug.LogWarning("[Cook] couldn't save the kitchen: " + e.Message); }
        }

        public static void SaveSoon() { if (Instance != null) Instance._saveAt = Time.unscaledTime + 1f; }

        static void LoadMine()
        {
            ReadAll(null);
            Stocked = false;
            if (!HouseLayout.SaveEnabled || !File.Exists(FilePath)) return;
            try
            {
                var s = JsonUtility.FromJson<Saved>(File.ReadAllText(FilePath));
                foreach (var v in s.vessels) if (v.key != null && v.state != null) States[v.key] = v.state;
                foreach (var u in s.used) Used[u.key] = u.n;
                Stocked = s.stocked;
            }
            catch (System.Exception e) { Debug.LogWarning("[Cook] couldn't read the saved kitchen: " + e.Message); }
        }
    }
}
