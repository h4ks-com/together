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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] static void AheadOfBoot() => Together.GameScene.WhenIn(Boot);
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
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-stovetest") >= 0) gameObject.AddComponent<StoveTest>();
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-sinktest") >= 0) gameObject.AddComponent<SinkTest>();
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-drinktest") >= 0) gameObject.AddComponent<DrinksTest>();
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-appliancetest") >= 0) gameObject.AddComponent<AppliancesTest>();
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-storetest") >= 0) gameObject.AddComponent<StoreTest>();
            if (Together.Fly.WingsTest.Role() != null) gameObject.AddComponent<Together.Fly.WingsTest>();
            if (Together.Town.SeaTest.Role() != null) gameObject.AddComponent<Together.Town.SeaTest>();
            if (Together.Fly.WornTest.Role() != null) gameObject.AddComponent<Together.Fly.WornTest>();
            if (Together.Fly.ShoesTest.Role() != null) gameObject.AddComponent<Together.Fly.ShoesTest>();
            if (Together.Player.TradeTest.Role() != null) gameObject.AddComponent<Together.Player.TradeTest>();
            if (Together.Tricks.TrickHost.Role() != null) gameObject.AddComponent<Together.Tricks.TrickHost>();
            if (Together.Player.RewearTest.Role() != null) gameObject.AddComponent<Together.Player.RewearTest>();
            if (Together.Town.ViewTest.Role() != null) gameObject.AddComponent<Together.Town.ViewTest>();
            if (Together.World.LookTest.Role() != null) gameObject.AddComponent<Together.World.LookTest>();
            if (Together.Town.GroundTest.Role() != null) gameObject.AddComponent<Together.Town.GroundTest>();
            if (Together.Town.LandDump.Role() != null) gameObject.AddComponent<Together.Town.LandDump>();
            if (Together.Town.LandBake.Role() != null) gameObject.AddComponent<Together.Town.LandBake>();
            if (Together.Town.BigLandTest.Role() != null) gameObject.AddComponent<Together.Town.BigLandTest>();
            if (Together.Town.FloraTest.Role() != null) gameObject.AddComponent<Together.Town.FloraTest>();
            if (Together.Town.LandShots.Role() != null) gameObject.AddComponent<Together.Town.LandShots>();
            if (LiftTest.Role() != null) gameObject.AddComponent<LiftTest>();
            if (Together.Player.OrbTest.Role() != null) gameObject.AddComponent<Together.Player.OrbTest>();
            if (Together.Player.JumpOutTest.Role() != null) gameObject.AddComponent<Together.Player.JumpOutTest>();
            if (Together.Player.FloatTest.Role() != null) gameObject.AddComponent<Together.Player.FloatTest>();
            if (Together.Town.OpenedTest.Role() != null) gameObject.AddComponent<Together.Town.OpenedTest>();
            if (Together.Town.EditCostTest.Role() != null) gameObject.AddComponent<Together.Town.EditCostTest>();
            if (Together.Player.RoofTest.Role() != null) gameObject.AddComponent<Together.Player.RoofTest>();
            if (Together.Build.SecretTest.Role() != null) gameObject.AddComponent<Together.Build.SecretTest>();
            if (Together.Ships.ShipSailTest.On) gameObject.AddComponent<Together.Ships.ShipSailTest>();
            if (Together.Player.CameraTest.Role() != null) gameObject.AddComponent<Together.Player.CameraTest>();
            if (Together.Player.CineTest.Role() != null) gameObject.AddComponent<Together.Player.CineTest>();
            if (Together.Media.RadioTest.Role() != null) gameObject.AddComponent<Together.Media.RadioTest>();
            if (Together.Fly.PlaneTest.Role() != null) gameObject.AddComponent<Together.Fly.PlaneTest>();
            if (Together.Fly.HeliTest.Role() != null) gameObject.AddComponent<Together.Fly.HeliTest>();
            if (Together.Tricks.ToyTest.Role() != null) gameObject.AddComponent<Together.Tricks.ToyTest>();
            if (Together.Animals.AnimalTest.Role() != null) gameObject.AddComponent<Together.Animals.AnimalTest>();
            if (Together.Animals.FindTest.Role() != null) gameObject.AddComponent<Together.Animals.FindTest>();
            if (Together.World.GatherTest.Role() != null) gameObject.AddComponent<Together.World.GatherTest>();
            if (Together.World.SeatTest.Asked) gameObject.AddComponent<Together.World.SeatTest>();
            if (Together.World.ShrineTest.Role() != null) gameObject.AddComponent<Together.World.ShrineTest>();
            if (Together.World.LayTest.Asked) gameObject.AddComponent<Together.World.LayTest>();
            if (Together.World.TowerTest.Asked) gameObject.AddComponent<Together.World.TowerTest>();
            if (Together.World.SkyTest.Asked) gameObject.AddComponent<Together.World.SkyTest>();
            if (Together.World.FlyTest.Asked) gameObject.AddComponent<Together.World.FlyTest>();
            if (Together.AI.SightTest.Asked) gameObject.AddComponent<Together.AI.SightTest>();
            if (Together.World.InsideTest.Asked) gameObject.AddComponent<Together.World.InsideTest>();
            if (Together.World.FacesTest.Asked) gameObject.AddComponent<Together.World.FacesTest>();
            if (Together.Animals.KeptTest.Asked) gameObject.AddComponent<Together.Animals.KeptTest>();
            if (Together.World.SeaLineTest.Asked()) gameObject.AddComponent<Together.World.SeaLineTest>();
            if (Together.World.DeepTest.Asked()) gameObject.AddComponent<Together.World.DeepTest>();
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-raillife") >= 0) gameObject.AddComponent<Together.World.RailLifeTest>();
            if (Together.Animals.PondLifeTest.Role() != null) gameObject.AddComponent<Together.Animals.PondLifeTest>();
            if (Together.Animals.FlockTest.Asked()) gameObject.AddComponent<Together.Animals.FlockTest>();
            if (Together.Animals.CallTest.Asked()) gameObject.AddComponent<Together.Animals.CallTest>();
if (Together.Wear.WearTest.Role() != null) gameObject.AddComponent<Together.Wear.WearTest>();
            if (Together.Games.FightTest.Asked()) gameObject.AddComponent<Together.Games.FightTest>();
            if (Together.Park.SkateTest.Asked()) gameObject.AddComponent<Together.Park.SkateTest>();
            if (Together.Games.FishingTest.Role() != null) gameObject.AddComponent<Together.Games.FishingTest>();
            if (Together.Animals.FishKeepTest.Role() != null) gameObject.AddComponent<Together.Animals.FishKeepTest>();
            if (Together.Net.MuteTest.Role() != null) gameObject.AddComponent<Together.Net.MuteTest>();
            if (Together.Build.PondTest.Role() != null) gameObject.AddComponent<Together.Build.PondTest>();
            if (Together.UI.LookTest.Role() != null) gameObject.AddComponent<Together.UI.LookTest>();
            if (Together.UI.ConsoleTest.Role() != null) gameObject.AddComponent<Together.UI.ConsoleTest>();
            if (Together.UI.MapTest.Role() != null) gameObject.AddComponent<Together.UI.MapTest>();
            if (Together.Love.HeartsNetTest.On) gameObject.AddComponent<Together.Love.HeartsNetTest>();
            if (Together.Love.SocksTest.Role() != null) gameObject.AddComponent<Together.Love.SocksTest>();
            if (Together.UI.UpdateTest.Asked()) gameObject.AddComponent<Together.UI.UpdateTest>();
            if (Together.AI.ApiTest.Asked()) gameObject.AddComponent<Together.AI.ApiTest>();
            if (Together.World.DayNightTest.Role() != null) gameObject.AddComponent<Together.World.DayNightTest>();
            if (Together.Animals.AnimalShots.Asked()) gameObject.AddComponent<Together.Animals.AnimalShots>();
            if (Together.Animals.MotionShots.Asked()) gameObject.AddComponent<Together.Animals.MotionShots>();
            if (Together.Build.HouseShots.Asked()) gameObject.AddComponent<Together.Build.HouseShots>();
            if (Together.Player.GrowTest.Role() != null) gameObject.AddComponent<Together.Player.GrowTest>();
            if (RideThree.Role() != null) gameObject.AddComponent<RideThree>();
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-ridetest") >= 0) gameObject.AddComponent<RideTest>();
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-pooltest") >= 0) gameObject.AddComponent<PoolTest>();
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-bodycost") >= 0) gameObject.AddComponent<Together.Avatars.BodyCost>();
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-movetest") >= 0) gameObject.AddComponent<Together.Avatars.MovesTest>();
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
                : id == "cook_plate" || id == "cook_platter" ? Vessel.Kind.Plate : id == "cook_bowl" || id == "cook_gravy_boat" || id == "cook_jug" || id == "rice_bowls_set" || id == "khokhloma_set" ? Vessel.Kind.Bowl
                : id == "cook_roasting_tin" ? Vessel.Kind.Tin : id == "bamboo_steamer" ? Vessel.Kind.Steamer
                : id == "toaster" ? Vessel.Kind.Toaster : id == "rice_cooker" ? Vessel.Kind.RiceCooker : id == "stand_mixer" ? Vessel.Kind.Mixer : id == "pilao" ? Vessel.Kind.Mortar
                : Drinks.Cups.Contains(id) ? Vessel.Kind.Cup : Drinks.Brewers.Contains(id) ? Vessel.Kind.Brewer : (Vessel.Kind?)null;
            if (kind != null) { var v = go.GetComponent<Vessel>() ?? go.AddComponent<Vessel>(); v.kind = kind.Value; return; }
            if (id == "cook_board") { if (go.GetComponent<ChopBoard>() == null) go.AddComponent<ChopBoard>(); return; }
            if (id == "kettle" || id == "samovar") { if (go.GetComponent<Kettle>() == null) go.AddComponent<Kettle>(); return; }
            if (id == "coffee_machine") { if (go.GetComponent<CoffeeMachine>() == null) go.AddComponent<CoffeeMachine>(); return; }
            if (id == "microwave") { if (go.GetComponent<Microwave>() == null) go.AddComponent<Microwave>(); return; }
            if (id == "paper_bag") { if (go.GetComponent<Together.Player.PaperBag>() == null) go.AddComponent<Together.Player.PaperBag>(); return; }
            if (id.StartsWith(Flatpack.Box + "~")) { if (go.GetComponent<FlatpackBox>() == null) go.AddComponent<FlatpackBox>(); return; }
            if (id == "cracker") { if (go.GetComponent<Cracker>() == null) go.AddComponent<Cracker>(); return; }
            if (id == "paper_crown") { if (go.GetComponent<Crown>() == null) go.AddComponent<Crown>(); return; }
            if (id == "sm_trolley") { if (go.GetComponent<Together.Build.ShopTrolley>() == null) go.AddComponent<Together.Build.ShopTrolley>(); return; }
            if (Cooker.Is(id)) { Cooker.Attach(go, id); return; }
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
                case "cook_roasting_tin": return "roasting pan";
                case "cook_platter": return "platter";
                case "cook_gravy_boat": return "gravy boat";
                case "cook_jug": return "jug";
                case "bamboo_steamer": return "bamboo steamer";
                case "kettle": return "kettle";
                case "samovar": return "samovar";
                case "coffee_machine": return "coffee machine";
                case "toaster": return "toaster";
                case "microwave": return "microwave";
                case "rice_cooker": return "rice cooker";
                case "stand_mixer": return "mixer";
                case "pilao": return "pilão";
                case "rice_bowls_set": return "rice bowls";
                case "khokhloma_set": return "Khokhloma bowl";
                case "mug": case "mug_hearts": case "mug_tall": return "mug";
                case "teacup": return "teacup";
                case "glass_tumbler": case "glass_tall": return "glass";
                case "podstakannik": return "tea glass";
                case "chimarrao": return "chimarrão";
                case "teapot_set": case "gzhel_teapot": case "gongfu_tea_tray": return "teapot";
                case "coador_pano": return "coffee filter";
                case "garrafa_termica": return "coffee thermos";
                case "cracker": return "Christmas cracker";
                case "paper_crown": return "paper crown";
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
            else { net.SendEnvelope(RelayProtocol.HostId, "cookdo", a.ToString(Formatting.None)); Ahead(act, a); }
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
        public static void Fx(string kind, string key, string text = null, int by = -1)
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
                case "bite": if (DrinkVessel(k, out var dv)) Sip(k, dv, by, who); else Bite(k, by, who); break;
                case "scrub":
                {
                    var s = Of(k);
                    if (!s.dirty) break;
                    s.scrubs++;
                    if (s.scrubs >= 3)
                    {
                        s.dirty = false; s.scrubs = 0;
                        Wallet.Earn(who, 0.5f, "washing dishes");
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
                case "tipin": TipIn(k, (string)a["to"], by, who); break;
                case "drain":
                {
                    var s = Of(k);
                    if (s.water <= 0.02f) break;
                    s.water = 0; s.warm = 0;
                    Changed(k);
                    Fx("pour", (string)a["to"], "Drained.", by);
                    break;
                }
                case "baste":
                {
                    var s = Of(k);
                    if (Time.unscaledTime - _lastBaste.GetValueOrDefault(k, -99f) < 20f) { Fx("hint", k, "Basted already: give it a while.", by); break; }
                    _lastBaste[k] = Time.unscaledTime;
                    s.bastes++;
                    Changed(k); Fx("baste", k, null, by);
                    break;
                }
                case "carve": Carve(k, by, who); break;
                case "kettle": KettleDo(a, by, who); break;
                case "pourcup": PourCup(k, (string)a["to"], by, who); break;
                case "tapfill":
                {
                    if (!DrinkVessel(k, out var cv) || cv.kind != Vessel.Kind.Cup || cv.Id == Drinks.Gourd) break;
                    var s = Of(k);
                    if (s.dirty) { Fx("hint", k, "It's dirty: wash it first.", by); break; }
                    s.cup = cv.Id; s.water = 1f; s.warm = 0f; s.dish = null; s.bites = s.bitesOf = 0;
                    if (s.bits.Count == 0) { s.cookId = by; s.cookName = who; }
                    Changed(k); Fx("pour", (string)a["s"], null, by);
                    break;
                }
                case "pourin": PourIn(k, (string)a["to"], by, who); break;
                case "coffee": CoffeeDo(a, by, who); break;
                case "toast": ToastDo(a, by, who); break;
                case "ricecook": RiceDo(k, by, who); break;
                case "mix": MixDo(k, by, who); break;
                case "pound": PoundDo(k, by, who); break;
                case "micro": MicroDo(a, by, who); break;
                case "pull": Cracker.Pull(a, by, who); break;
                case "build": Flatpack.Build(a, by, who); break;
                case "cracker":
                {
                    if (!Thing(f, out var box) || Food.Get(box.catalogueId)?.id != "crackers") break;
                    var bb = box.Bounds;
                    var rot = Quaternion.Euler(0, box.transform.eulerAngles.y + 90f, 0);
                    HouseLayout.Apply(new HouseLayout.State { key = HouseLayout.NewKey(), id = "cracker", present = true, pos = new Vector3(bb.center.x, bb.min.y, bb.center.z) + box.transform.right * (bb.extents.x + 0.12f), rot = rot }, true);
                    UseUp(box, Food.Get("crackers"));
                    Fx("hint", f, "A cracker. Hold one end out to someone and pull.", by);
                    break;
                }
                case "tap":
                {
                    string s = (string)a["s"];
                    if ((bool?)a["on"] ?? false) { Taps.Add(s); Sink.RunningSince[s] = Time.time; } else Taps.Remove(s);
                    OthersChanged(); Fx("tap", s, null, by);
                    break;
                }
            }
        }

        public static bool Thing(string key, out Placed p) { p = null; return key != null && Placed.All.TryGetValue(key, out p) && p != null; }

        public static void Remove(Placed p)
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
            if (v.ForDrink) { AddToDrink(food, ing, vp, v, by, who); return; }
            var s = Of(k);
            if (v.kind == Vessel.Kind.Toaster)
            {
                if (!Vessel.Toasts(ing)) { Fx("hint", k, "Only bread goes in the toaster.", by); return; }
                if (_toastLeft.ContainsKey(k)) { Fx("hint", k, "It's toasting.", by); return; }
            }
            if (v.kind == Vessel.Kind.Mixer && _mixLeft.ContainsKey(k)) return;
            if (!ing.Seasoning && v.Full >= v.Room) { Fx("full", k, null, by); return; }
            if (ing.Seasoning && s.bits.Count(b => Food.Get(b.id)?.Seasoning == true) >= 10) { Fx("full", k, null, by); return; }
            var bit = new Bit { id = ing.id, cut = Food.IsChopped(food.catalogueId) || !ing.chops || ing.uses > 1 };
            if (v.kind == Vessel.Kind.RiceCooker && Used.Remove("rice:" + k)) OthersChanged();      // (more in it: it starts again)
            if (v.Dishware && s.bits.Count > 0)
            {
                // a plate that has something on it: this is a helping of its own (cranberry sauce, a dollop of smetana)
                if (s.portions == null) s.portions = new List<Portion>();
                if (s.portions.Count == 0) s.portions.Add(new Portion { dish = s.dish ?? Food.DishName(s), quality = s.quality > 0 ? s.quality : Food.Quality(s), method = s.method, n = s.bits.Count });
                var last = s.portions[s.portions.Count - 1];
                bool same = s.bits.Count > 0 && s.bits[s.bits.Count - 1].id == ing.id;
                if (!same) { s.portions.Add(new Portion { dish = ing.name, quality = 0.8f, method = "raw", n = 0 }); last = s.portions[s.portions.Count - 1]; }
                bit.p = s.portions.Count - 1;
                last.n++;
                s.bits.Add(bit);
                s.dish = Food.DishName(s); s.quality = Food.Quality(s);
                s.bites = s.bitesOf = Mathf.Max(s.bitesOf, 5);
                UseUp(food, ing);
                Changed(k);
                Fx("add", k, ing.name, by);
                return;
            }
            s.bits.Add(bit);
            if (v.OnHob && v.kind != Vessel.Kind.Pot && s.water <= 0.02f && ing.needsWater && Food.Get(food.catalogueId) != null)
                Fx("hint", k, ing.kind == "noodle" ? "Dried noodles want boiling first: boil them in a pot, drain them at the sink, then tip them into the wok." : "Rice wants boiling first: boil it in a pot of water, drain it at the sink, then fry it.", by);
            if (s.water > 0.02f && s.warm > 0 && ing.Soaks) Fx("hint", k, "It softens in the hot water in a minute or two.", by);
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

        /// <summary>The mushroom that makes whoever eats it grow.</summary>
        public const string Grower = "moonring";
        void EatRaw(string f, int by, string who)
        {
            if (!Thing(f, out var food)) return;
            var ing = Food.Get(food.catalogueId);
            if (ing == null || !ing.rawOk) return;
            Fx("bite", f, null, by);
            if (ing.uses > 1 && !Food.IsChopped(food.catalogueId)) { UseUp(food, ing); return; }
            Used.TryGetValue("use:" + f, out int n);
            n++;
            if (n >= 3) { if (ing.id == Grower) Fx("grow", null, null, by); Remove(food); Finished?.Invoke(by, who, ing.name, 0.75f, false, null); }
            else { Used["use:" + f] = n; OthersChanged(); }
        }

        void Serve(string k, string to, int by, string who)
        {
            if (k == null || to == null || k == to) return;
            var s = Of(k); var p = Of(to);
            if (s.bits.Count == 0) return;
            if (DrinkVessel(to, out var cupV)) { ServeCup(k, to, cupV, by, who); return; }
            if (s.bits.Any(b => Food.Get(b.id)?.Joint == true) && !s.carved && Food.Doneness(s) >= 0) { Fx("hint", k, "Carve it first.", by); return; }
            if (s.bitesOf == 0) { s.bitesOf = Mathf.Clamp((Food.Body(s).Count() + 1) / 2, 1, 4); if (s.bits.Any(b => Food.Get(b.id)?.Joint == true)) s.bitesOf = Mathf.Max(s.bitesOf, Food.Get(s.bits.First(b => Food.Get(b.id)?.Joint == true).id).uses); s.bites = s.bitesOf; }
            string dish = Food.DishName(s);
            float quality = Food.Quality(s);
            string method = s.method == "mix" || s.method == "pound" ? s.method : Food.Doneness(s) < 0 ? "raw" : s.method;      // (whipped cream is still whipped cream in the bowl)
            if (p.portions == null) p.portions = new List<Portion>();
            if (p.bits.Count == 0 || p.dirty)
            {
                p.bits = s.Copy().bits;
                foreach (var b in p.bits) b.p = 0;
                p.portions.Clear();
                p.portions.Add(new Portion { dish = dish, quality = quality, method = method, n = p.bits.Count });
                p.water = s.water > 0.05f ? 0.5f : 0f;
                p.method = method;
                p.stirs = s.stirs;
                p.dish = dish;
                p.quality = quality;
                p.carved = s.carved;
            }
            else
            {
                if (p.portions.Count >= 5) { Fx("full", to, null, by); return; }
                if (p.portions.Count == 0) p.portions.Add(new Portion { dish = p.dish ?? Food.DishName(p), quality = p.quality, method = p.method, n = p.bits.Count });
                int idx = p.portions.Count;
                // a helping: a few of each thing in the pan (not the whole pan's worth of pieces)
                var helping = s.Copy().bits.GroupBy(b => b.id).SelectMany(g => g.Take(2)).Take(5).ToList();
                foreach (var b in helping) { b.p = idx; p.bits.Add(b); }
                p.portions.Add(new Portion { dish = dish, quality = quality, method = method, n = helping.Count });
                if (s.carved) p.carved = true;
                p.dish = Food.DishName(p);
                p.quality = Food.Quality(p);
            }
            p.bites = p.bitesOf = Mathf.Clamp(3 + p.portions.Count, 4, 8);
            if (Thing(to, out var setP) && setP.GetComponent<Vessel>() is Vessel set && set.Hollows > 1) p.bites = p.bitesOf = Mathf.Min(16, p.bitesOf * 2);      // (served into each bowl of a set)
            p.dirty = false; p.scrubs = 0;
            p.cookId = s.cookId; p.cookName = s.cookName;
            s.bites--;
            if (s.bites <= 0) { float juice = s.juice; Empty(s); s.juice = juice; if (Crumbless(k)) s.dirty = false; }
            Changed(k); Changed(to);
            Fx("serve", to, p.dish, by);
            Happened?.Invoke("serve", to, who + " served " + dish + (p.portions.Count > 1 ? " (" + p.dish + ")" : ""));
        }

        /// <summary>Everything in the pan I carry goes into another (rice drained from the pot into the wok, the roasting
        /// tin's juices into the gravy pan). Each piece keeps how it was cooked.</summary>
        void TipIn(string from, string to, int by, string who)
        {
            if (from == null || to == null || from == to) return;
            if (!Thing(to, out var tp)) return;
            var target = tp.GetComponent<Vessel>();
            if (target == null) return;
            var s = Of(from); var d = Of(to);
            if (s.bits.Count == 0 && s.water <= 0.02f && s.juice <= 0.05f) return;
            int room = target.Room - target.Full;
            int moved = 0;
            var keep = new List<Bit>();
            foreach (var b in s.bits)
            {
                var i = Food.Get(b.id);
                bool seasoning = i != null && i.Seasoning;
                if (!seasoning && room <= 0) { keep.Add(b); continue; }
                if (!seasoning) room--;
                var c = b.Copy(); c.p = 0;
                d.bits.Add(c); moved++;
            }
            if (target.Cooks || target.Prepares) { d.water = Mathf.Min(1f, d.water + s.water); d.warm = Mathf.Max(d.warm, s.warm); }
            d.juice = Mathf.Min(1f, d.juice + s.juice);
            if (moved == d.bits.Count && (s.method == "mix" || s.method == "pound")) d.method = s.method;      // (a batter poured into an empty tin is still a batter until it's baked)
            if (s.carved) d.carved = true;
            d.dish = null; d.bites = d.bitesOf = 0; d.rang = false; d.dirty = false; d.scrubs = 0;
            d.cookId = by; d.cookName = who;
            s.bits = keep;
            if (keep.Count == 0) { Empty(s); s.dirty = !Crumbless(from); }
            s.water = 0; s.juice = 0; s.warm = 0;
            Changed(from); Changed(to);
            Fx("tipin", to, keep.Count > 0 ? "Not everything fitted." : null, by);
            Happened?.Invoke("add", to, who + " tipped the " + (Label(Placed.All.TryGetValue(from, out var fp) && fp != null ? fp.catalogueId : null) ?? "pan") + " into the " + (Label(tp.catalogueId) ?? "pan"));
        }

        readonly Dictionary<string, float> _lastBaste = new Dictionary<string, float>();

        /// <summary>The roast is carved in its tin: slices to serve. Carved before it rested, it is a little dry.</summary>
        void Carve(string k, int by, string who)
        {
            var s = Of(k);
            var joint = s.bits.FirstOrDefault(b => Food.Get(b.id)?.Joint == true);
            if (joint == null || s.carved) return;
            if (joint.cook < 0.8f) { Fx("hint", k, "It isn't cooked yet.", by); return; }
            s.carved = true;
            s.carvedEarly = joint.rest < 30f;
            foreach (var b in s.bits) if (Food.Get(b.id)?.Joint == true) b.cut = true;
            s.bites = s.bitesOf = Mathf.Max(4, Food.Get(joint.id).uses);
            Changed(k);
            Fx("chop", k, null, by);
            Fx("hint", k, s.carvedEarly ? "Carved. (It would have been juicier left to rest a little first.)" : "Carved, and nicely rested.", by);
            Happened?.Invoke("serve", k, who + " carved the " + Food.Get(joint.id).tag);
        }

        static void Empty(VesselState s)
        {
            s.bits.Clear();
            s.water = 0; s.bites = s.bitesOf = 0; s.method = ""; s.stirs = 0; s.sinceStir = 0; s.rang = false; s.dish = null;
            s.dirty = true; s.scrubs = 0;
            s.warm = 0; s.juice = 0; s.bastes = 0; s.carved = false; s.carvedEarly = false;
            if (s.portions != null) s.portions.Clear();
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
            {
                Wallet.Earn(s.cookName, 2f, "cooking " + s.dish + " for " + who);
                Together.Love.Hearts.Fed(s.cookName, who);      // (and the two are a little closer for it)
            }
            s.bites--;
            if (s.bites <= 0)
            {
                bool burnt = Food.Doneness(s) == 2;
                string dish = s.dish, cook = s.cookName;
                float q = s.quality; bool grower = s.bits.Any(b => b.id == Grower);
                Empty(s);
                if (grower) Fx("grow", null, null, by);
                Changed(k);
                Fx("ate", k, dish + ". " + Food.Verdict(q, burnt), by);
                Finished?.Invoke(by, who, dish, q, burnt, cook);
            }
            else { Changed(k); Fx("bite", k, null, by); }
        }

        // ------------------------------------------------------------------ letting go of something over a pan puts it in; a pan let go by a ring sits on it

        void OnApplied(HouseLayout.State st)
        {
            if (st.present && Food.IsChopped(st.id) && Thing(st.key, out var cut)) Doing.Appeared(cut);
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
            if (vessel != null && vessel.OnHob)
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
            using var tookHere = Hitches.Took("kitchen");
            if (_net == null && NetGame.Instance != null)
            {
                _net = NetGame.Instance;
                _net.EnvelopeReceived += OnEnvelope;
                _net.PlayerJoined += (id, _) => { if (_net.IsHost) { _net.SendEnvelope(id, "cook", new JObject { ["all"] = Snapshot() }.ToString(Formatting.None)); Wallet.Tell(id); } };
            }
            Together.Player.Inventory.Listen(); Together.Player.Trade.Tick(); Together.Love.Hearts.Tick(); Together.Player.WornSave.Tick(); Together.Fly.Orb.Listen();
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
                Tick(dt);
                BinTick();
                Flush();
                if (_saveAt > 0 && Time.unscaledTime > _saveAt) { _saveAt = -1; Save(); }
            }
            Steam.Draw();
        }

        float _sentAt;
        readonly Dictionary<string, float> _kettleOn = new Dictionary<string, float>();
        readonly Dictionary<string, float> _kettleBoiled = new Dictionary<string, float>();

        /// <summary>What happens off the heat: cooked things cool and rest, just-boiled water soaks what is in it and
        /// cools, a kettle comes to the boil.</summary>
        void Tick(float dt)
        {
            foreach (var kv in States)
            {
                var s = kv.Value;
                bool heated = _heated.Contains(kv.Key);
                if (!heated) foreach (var b in s.bits) if (b.cook > 0.5f || b.how.Length > 0) b.rest += dt;
                if (s.warm > 0 && !heated)
                {
                    s.warm -= dt;
                    var v = Vessel.All.FirstOrDefault(x => x != null && x.Key == kv.Key);
                    if (v != null && s.water > 0.02f && s.bits.Count > 0) v.HeatAs(dt, "soak");
                }
            }
            if (_kettleOn.Count > 0)
            {
                foreach (var k in _kettleOn.Keys.ToList())
                {
                    if (Time.time - _kettleOn[k] < Kettle.BoilSecondsOf(k)) continue;
                    _kettleOn.Remove(k);
                    Used["kettle:" + k] = 3;
                    _kettleBoiled[k] = Time.time;
                    OthersChanged();
                    Fx("kettle", k, "done");
                }
            }
            // boiled water left standing goes cold
            if (_kettleBoiled.Count > 0)
                foreach (var k in _kettleBoiled.Keys.ToList())
                {
                    if (!Used.TryGetValue("kettle:" + k, out int st) || st != 3) { _kettleBoiled.Remove(k); continue; }
                    if (Time.time - _kettleBoiled[k] < Kettle.HotFor(k)) continue;
                    _kettleBoiled.Remove(k);
                    Used["kettle:" + k] = 1;
                    OthersChanged();
                }
            DrinksTick();
            AppliancesTick(dt);
        }

        /// <summary>The kettle: fill it at the tap, switch it on, pour the water where it is wanted.</summary>
        void KettleDo(JObject a, int by, string who)
        {
            string k = (string)a["k"], what = (string)a["do"];
            Used.TryGetValue("kettle:" + k, out int st);      // 0 empty, 1 full and cold, 2 boiling, 3 boiled
            switch (what)
            {
                case "fill": if (st != 2) { Used["kettle:" + k] = 1; Used["kettlew:" + k] = Kettle.Measures(k); _kettleBoiled.Remove(k); OthersChanged(); Fx("kettle", k, "fill", by); } break;      // (topped up: full, and cold again)
                case "on": if (st == 1) { Used["kettle:" + k] = 2; _kettleOn[k] = Time.time; OthersChanged(); Fx("kettle", k, "on", by); } break;
                case "pour":
                {
                    string to = (string)a["to"];
                    if (st == 0 || to == null) break;
                    var d = Of(to);
                    int cost = 2;
                    if (DrinkVessel(to, out var dv))
                    {
                        string id = dv.Id;
                        if (dv.kind == Vessel.Kind.Cup && id != Drinks.Gourd) { d.water = 1f; cost = 1; if (st == 3) d.warm = Drinks.CupWarm; }
                        else if (id == Drinks.Gourd) { d.water = 1f; if (st == 3) d.warm = Drinks.GourdWarm; }      // (its thermos)
                        else { d.water = Mathf.Min(1f, d.water + 0.5f); if (st == 3) d.warm = id == Drinks.Flask ? Drinks.FlaskWarm : Drinks.PotWarm; }
                        d.dish = null; d.bites = d.bitesOf = 0;
                        if (d.bits.Count > 0) { d.cookId = by; d.cookName = who; }
                    }
                    else
                    {
                        d.water = Mathf.Min(1f, d.water + 0.6f);
                        if (st == 3) d.warm = 150f;
                        d.dirty = false;
                    }
                    Used.TryGetValue("kettlew:" + k, out int left);
                    left -= cost;
                    if (left <= 0) { Used["kettle:" + k] = 0; Used.Remove("kettlew:" + k); }
                    else Used["kettlew:" + k] = left;
                    Changed(to); OthersChanged();
                    Fx("kettle", to, "pour", by);
                    if (st != 3) Fx("hint", to, Kettle.IsSamovar(k) ? "That water was cold: light the samovar first." : "That water was cold: switch the kettle on first.", by);
                    else if (dv != null && Drinks.Unmade(d) == false && d.bits.Any(b => Food.Get(b.id)?.Brews == true)) Fx("hint", to, "It's brewing.", by);
                    break;
                }
            }
        }

        /// <summary>The cooker says this pan had heat this frame (so everyone is kept up with how it is doing).</summary>
        public static void Heated(string key) { if (key != null) _heated.Add(key); }
        static readonly HashSet<string> _heated = new HashSet<string>();
        /// <summary>Hot water soaked what is in it this frame (noodles softening, tea brewing): told to everyone once a
        /// second, without counting as being on the heat (which would stop the water cooling).</summary>
        public static void Soaked(string key) { if (key != null) _soaked.Add(key); }
        static readonly HashSet<string> _soaked = new HashSet<string>();

        void Flush()
        {
            // what is on the heat is sent once a second; what someone did, at once
            if ((_heated.Count > 0 || _soaked.Count > 0) && Time.unscaledTime - _sentAt > 1f) { foreach (var k in _heated) _changed.Add(k); foreach (var k in _soaked) _changed.Add(k); _heated.Clear(); _soaked.Clear(); _sentAt = Time.unscaledTime; _saveAt = Time.unscaledTime + 5f; }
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
            var p = Where(k, out var at);
            var vessel = p != null ? p.GetComponent<Vessel>() : null;
            // the hands that do it, and the tool in them (a guest's own have done it already)
            bool ahead = mine && !Decides && Foreseen(t);
            bool tool = ahead ? (t == "chop" && vessel == null || t == "pound") && p != null : Tools(t, at, p, vessel, Shown(t, k, text, by, mine, at, p, vessel));
            switch (t)
            {
                case "chop":
                    if (!tool) Games.Sounds.Play("chop", at, 0.5f);      // (the knife makes it as it comes down)
                    break;
                case "stir": Games.Sounds.Play("stir", at, 0.4f); break;
                case "add": Games.Sounds.Play(vessel != null && vessel.Hot ? "sizzle" : "plop", at, 0.45f); break;
                case "serve": Games.Sounds.Play("plate", at, 0.4f); break;
                case "bite": Games.Sounds.Play("bite", at, 0.5f); break;
                case "ate": Games.Sounds.Play("bite", at, 0.5f); if (mine && text != null) Games.GamesHub.Hint("That was " + text, 4f); break;
                case "scrub": Games.Sounds.Play("wash", at, 0.5f, 1.3f); break;
                case "clean": Games.Sounds.Play("plate", at, 0.5f, 1.2f); if (mine) Games.GamesHub.Hint("Sparkling.", 2f); break;
                case "ringon": { var stove = Cooker.All.Find(q => q != null && q.Key == k); var heat = stove != null ? stove.by : Cooker.Heats.Gas; if (heat == Cooker.Heats.Coil) Games.Sounds.Play("click", at, 0.28f, 0.9f); else Games.Sounds.Play("ring", at, 0.4f, heat == Cooker.Heats.Gas ? 1f : 0.62f); break; }
                case "ringoff": Games.Sounds.Play("click", at, 0.25f, 0.6f); break;
                case "tap": Games.Sounds.Play("click", at, 0.2f, 0.7f); break;
                case "full": if (mine) Games.GamesHub.Hint("There's no more room in that.", 2.5f); break;
                case "ready": Games.Sounds.Play("ding", at, 0.6f); break;
                case "built": Games.Sounds.Play("thud", at, 0.5f, 0.9f); if (mine && text != null) Games.GamesHub.Hint(text, 3.5f); break;
                case "grow": if (mine) Media.Radio.LocalPlayer()?.AteMushroom(); break;
                case "hint": if (mine && text != null) Games.GamesHub.Hint(text, 3.5f); break;
                case "binin": Games.Sounds.Play("flap", at, 0.45f, 0.7f); LidFlap(k); break;
                case "bag": Games.Sounds.Play("flap", at, 0.5f, 0.55f); if (mine) Games.GamesHub.Hint("Bag tied. It goes out in the wheeled trash can at the front.", 3.5f); break;
                case "pour": Games.Sounds.Play("wash", at, 0.55f, 0.8f); foreach (var s in Sink.All) if (s != null && s.Key == k) s.Splash(); if (mine && text != null) Games.GamesHub.Hint(text, 2f); break;
                case "news": if (text != null) Together.UI.Toasts.Say("home", text, "binday"); break;
                case "baste": Games.Sounds.Play("sizzle", at, 0.5f, 0.8f); if (mine) Games.GamesHub.Hint("Basted.", 1.5f); break;
                case "tipin": Games.Sounds.Play(vessel != null && vessel.Hot ? "sizzle" : "plop", at, 0.55f, 0.8f); if (mine && text != null) Games.GamesHub.Hint(text, 2.5f); break;
                case "kettle": Games.Sounds.Play(text == "on" ? "click" : text == "done" ? "click" : text == "pour" ? "pour" : "wash", at, text == "on" ? 0.3f : 0.45f, text == "done" ? 1.3f : 1f); if (text == "done") Games.Sounds.Play("bubble", at, 0.3f, 1.4f); break;
                case "sip": Games.Sounds.Play("sip", at, 0.45f); break;
                case "drank": Games.Sounds.Play("sip", at, 0.5f, 0.9f); if (mine && text != null) Games.GamesHub.Hint("That was " + text, 4f); break;
                case "coffee": Games.Sounds.Play(text == "on" ? "hiss" : text == "done" ? "click" : text == "fill" ? "wash" : "plop", at, 0.4f); if (text == "on") CoffeeMachine.Started(k); break;
                case "bang": Games.Sounds.Play("pop", at, 1f, 0.7f); Games.Sounds.Play("burst", at, 0.6f, 1.6f); Cracker.Heard(k, text); break;
                case "toast": if (text == "on") Games.Sounds.Play("clink", at, 0.35f, 0.6f); else Games.Sounds.Play("pop", at, 0.3f, 1.5f); break;
                case "rice": Games.Sounds.Play("click", at, 0.35f, text == "done" ? 0.8f : 1.1f); break;
                case "mix": Games.Sounds.Play("whirr", at, 0.35f, 1.2f); break;
                case "mixed": case "pounded": if (mine && text != null) Games.GamesHub.Hint(text, 3f); break;
                case "pound": if (!tool) Games.Sounds.Play("thud", at, 0.6f, 0.8f); break;
                case "micro":
                    if (text == "spark") { Games.Sounds.Play("burst", at, 0.4f, 2.2f); Microwave.ByKey(k)?.Spark(); }
                    else if (text == "done" && Instance != null) Instance.StartCoroutine(Beeps(at));
                    else Games.Sounds.Play(text == "stop" ? "click" : "tock", at, 0.3f, 1.3f);
                    break;
            }
        }

        /// <summary>The microwave's three beeps when its time is up.</summary>
        static System.Collections.IEnumerator Beeps(Vector3 at)
        {
            for (int i = 0; i < 3; i++) { Games.Sounds.Play("ding", at, 0.35f, 1.9f); yield return new WaitForSeconds(0.32f); }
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
        [System.Serializable] class Saved { public List<SavedVessel> vessels = new List<SavedVessel>(); public List<SavedUse> used = new List<SavedUse>(); public bool stocked, tableware, appliances; }

        public static bool Stocked;
        /// <summary>The mugs, cups, glasses and cutlery have been put in this house's kitchen (once: a kitchen stocked before they existed gets them too).</summary>
        public static bool StockedTable;
        /// <summary>A toaster and a microwave have been put on this house's worktop (once: a kitchen without them gets them).</summary>
        public static bool StockedAppliances;

        static void Save()
        {
            if (!HouseLayout.SaveEnabled || !Decides) return;
            var net = NetGame.Instance;
            if (net != null && net.InRoom && !net.IsHost) return;
            using var savingHere = Hitches.Took("saving", "the kitchen"); try
            {
                var s = new Saved { stocked = Stocked, tableware = StockedTable, appliances = StockedAppliances };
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
            Stocked = false; StockedTable = false; StockedAppliances = false;
            if (!HouseLayout.SaveEnabled || !File.Exists(FilePath)) return;
            try
            {
                var s = JsonUtility.FromJson<Saved>(File.ReadAllText(FilePath));
                foreach (var v in s.vessels) if (v.key != null && v.state != null) States[v.key] = v.state;
                foreach (var u in s.used) Used[u.key] = u.n;
                Stocked = s.stocked; StockedTable = s.tableware; StockedAppliances = s.appliances;
            }
            catch (System.Exception e) { Debug.LogWarning("[Cook] couldn't read the saved kitchen: " + e.Message); }
        }
    }
}
