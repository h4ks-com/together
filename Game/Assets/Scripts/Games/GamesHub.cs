using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Net;
using Together.Player;
using UnityEngine;
using UnityEngine.UI;

namespace Together.Games
{
    /// <summary>
    /// Gives catalogue things their games when they appear (a pool table its balls, a cue or gun its use, a rack its
    /// stock, a chess board its pieces, a mirror ball its lights, a bath its washing), and looks after what they share:
    /// messages between games, what the host keeps for anyone arriving (the mess, how full each gun is, which mirror
    /// balls are on, how each pool table stands), saving that with the house, and the little line of text and the dot
    /// in the middle of the screen while you hold a gun.
    /// </summary>
    [DefaultExecutionOrder(-100)]      // (its LateUpdate poses the tool in hand before the body's arms reach for it)
    public class GamesHub : MonoBehaviour
    {
        public static GamesHub Instance { get; private set; }
        NetGame _net;
        bool _wasGuest;
        static float _saveAt = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] static void AheadOfBoot() => Together.GameScene.WhenIn(Boot);
        static void Boot()
        {
            if (Instance != null) return;
            var go = new GameObject("Games");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<GamesHub>();
        }

        void Start()
        {
            LoadMine();
            gameObject.AddComponent<Together.Build.Flush>();      // flat things never lie level with what they are against (that flickers)
            if (!NetGame.Headless) { gameObject.AddComponent<GunHud>(); gameObject.AddComponent<FightHud>(); }
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-gametest") >= 0) gameObject.AddComponent<GamesTest>();
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-drawertest") >= 0) StartCoroutine(DrawerTest());
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-mahjongtest") >= 0) gameObject.AddComponent<MahjongTest>();
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-streettest") >= 0) gameObject.AddComponent<Together.Build.StreetTest>();
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-hedgetest") >= 0) gameObject.AddComponent<Together.Build.HedgeTest>();
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-jackettest") >= 0) gameObject.AddComponent<Together.World.JacketTest>();
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-flickertest") >= 0) gameObject.AddComponent<Together.Build.FlickerTest>();
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-opentest") >= 0) gameObject.AddComponent<Together.Build.OpenTest>();
        }

        System.Collections.IEnumerator DrawerTest()
        {
            yield return new WaitForSecondsRealtime(20f);
            while (Together.Build.BuildMode.Instance == null) yield return null;
            yield return Together.Build.BuildMode.Instance.TestDrawer();
        }

        // ------------------------------------------------------------------ catalogue things come to life

        /// <summary>Called for every catalogue thing as it is made (HouseLayout.Spawn).</summary>
        public static void Attach(GameObject go, string catalogueId)
        {
            string id = GunSpec.BaseId(catalogueId);
            Glow.Attach(go, id); Together.World.LampLights.Attach(go, id);      // lamps and fires that light the room
            if (id == "pool_table") { if (go.GetComponent<PoolTable>() == null) go.AddComponent<PoolTable>(); return; }
            if (Together.Animals.FishTank.Kinds.ContainsKey(id)) { Together.Animals.FishTank.Attach(go, id); return; }
            if (id == "fishing_rod") { if (go.GetComponent<Tool>() == null) go.AddComponent<Tool>().rod = true; return; }
            if (id == "pool_cue") { if (go.GetComponent<Tool>() == null) go.AddComponent<Tool>(); return; }
            var gun = GunSpec.For(id);
            if (gun != null) { if (go.GetComponent<Tool>() == null) go.AddComponent<Tool>().gun = gun; return; }
            if (id == "cue_rack" || id == "gun_rack") { var r = go.GetComponent<Rack>() ?? go.AddComponent<Rack>(); r.Init(id == "gun_rack"); return; }
            if (id == "chess_board") { if (go.GetComponent<ChessBoard>() == null) go.AddComponent<ChessBoard>(); return; }
            if (id == "mahjong_table") { if (go.GetComponent<MahjongTable>() == null) go.AddComponent<MahjongTable>(); return; }
            if (id.StartsWith("chess_")) { if (go.GetComponent<ChessPiece>() == null) go.AddComponent<ChessPiece>(); return; }
            if (id == "disco_ball") { if (go.GetComponent<DiscoBall>() == null) go.AddComponent<DiscoBall>(); return; }
            if (id == "smoke_machine") { if (go.GetComponent<SmokeMachine>() == null) go.AddComponent<SmokeMachine>(); return; }
            if (id == "laser_machine") { if (go.GetComponent<LaserMachine>() == null) go.AddComponent<LaserMachine>(); return; }
            if (Together.Fireworks.FireThings.Attach(go, id)) return;
            if (id == "hot_tub") Together.World.Seats.TubBench(go);      // somewhere to sit, under the water
            if (id.StartsWith("bathtub") || id == "shower_cubicle" || id == "hot_tub") { if (go.GetComponent<Washer>() == null) go.AddComponent<Washer>(); return; }
        }

        /// <summary>The host has just built this (it's new to the house): a rack gets its cues or guns, a chess board its pieces.</summary>
        public static void Built(Placed p)
        {
            if (p == null) return;
            var rack = p.GetComponent<Rack>();
            if (rack != null) rack.Stock();
            var board = p.GetComponent<ChessBoard>();
            if (board != null) board.Stock();
        }

        /// <summary>The host took this away: a chess board's pieces go with it.</summary>
        public static void Removed(string key, string catalogueId)
        {
            if (GunSpec.BaseId(catalogueId) != "chess_board") return;
            foreach (var (code, _, _, _, _) in ChessBoard.Set())
            {
                var k = key + "/" + code;
                if (Placed.All.ContainsKey(k)) HouseLayout.Apply(new HouseLayout.State { key = k, present = false }, true);
            }
        }

        // ------------------------------------------------------------------ every frame

        void Update()
        {
            using var tookHere = Hitches.Took("games");
            if (_net == null && NetGame.Instance != null)
            {
                _net = NetGame.Instance;
                _net.EnvelopeReceived += OnEnvelope;
                _net.PlayerJoined += OnJoined;
                _net.PlayerLeft += (id, _) => { Fight.Left(id); Mess.Forget(id); foreach (var t in PoolTable.All) t.Forget(id); foreach (var m in MahjongTable.All.ToArray()) m.Forget(id); };
            }
            if (Hands.Instance != null && Hands.Instance.GetComponent<Pusher>() == null) Hands.Instance.gameObject.AddComponent<Pusher>();

            // arriving in someone's room: their mess replaces mine (they send it); leaving: mine comes back
            bool guest = _net != null && _net.InRoom && !_net.IsHost;
            if (guest && !_wasGuest)
            {
                Fight.Reset();
                Mess.Unpack(null, false); PaintGuns.Ammo.Clear(); DiscoBall.States.Clear(); SmokeMachine.States.Clear(); LaserMachine.States.Clear(); Glow.States.Clear();
                _helloAt = Time.unscaledTime + 1f;      // then ask the host how everything stands
            }
            if (_helloAt > 0 && Time.unscaledTime > _helloAt && guest)
            {
                _helloAt = -1;
                Debug.Log("[Games] asking the host how the games stand");
                _net.SendEnvelope(RelayProtocol.HostId, "gameshello", "{}");
            }
            if (!guest && _wasGuest) { Fight.Reset(); LoadMine(); }
            _wasGuest = guest;

            PaintGuns.Tick();
            Fight.Tick();
            Disguise.Tick();
            Fishing.Tick();
            PaintGuns.Fly(Time.deltaTime);
            Confetti.Fly(Time.deltaTime);
            Mess.Tick();
            DiscoBall.TickRooms();
            SmokeMachine.TickRooms();
            if (_saveAt > 0 && Time.unscaledTime > _saveAt) { _saveAt = -1; Save(); }
            Hud();
        }

        void LateUpdate() => Holder.Tick();

        // ------------------------------------------------------------------ messages

        void OnEnvelope(byte from, string kind, string header, byte[] data)
        {
            if (_net != null && _net.InRoom && from == _net.MyId) return;      // my own, passed back round by the host: already done here
            try { Handle(from, kind, header, data); }
            catch (System.Exception e) { Debug.LogWarning($"[Games] bad '{kind}' message from {from}: {e.Message}"); }
        }

        void Handle(byte from, string kind, string header, byte[] data)
        {
            switch (kind)
            {
                case "pool":
                {
                    var h = JObject.Parse(header);
                    var key = (string)h["t"];
                    bool found = false;
                    foreach (var t in PoolTable.All) if (t.Key == key) { t.OnMessage(from, h); found = true; }
                    if (!found && (string)h["op"] != "pick" && key != null) PendingPool[key] = (from, h);      // its table isn't built here yet
                    break;
                }
                case "chess":
                {
                    var h = JObject.Parse(header);
                    if ((string)h["reset"] != null) { foreach (var b in ChessBoard.All) if (b.Key == (string)h["reset"]) b.MovedBy.Clear(); break; }
                    if (Placed.All.TryGetValue((string)h["k"] ?? "", out var p) && p != null)
                    {
                        if (h["by"] != null) ChessBoard.Played(p.transform.position, from);      // (everyone knows who is playing)
                        var cp = p.GetComponent<ChessPiece>();
                        var at = new Vector3((float)h["x"], (float)h["y"], (float)h["z"]);
                        if (cp != null && (at - p.transform.position).sqrMagnitude < 400f) cp.Remote(at);
                    }
                    break;
                }
                case "mahjong": MahjongTable.OnMessage(from, JObject.Parse(header)); break;
                case "glow":
                    if (_net != null && !_net.IsHost && from != RelayProtocol.HostId) break;      // a guest hears only the host
                    Glow.Heard(JObject.Parse(header));
                    break;
                case "shot": PaintGuns.OnShot(from, JObject.Parse(header)); break;
                case "fight": Fight.OnMessage(from, JObject.Parse(header)); break;
                case "painted": Mess.OnPainted(JObject.Parse(header)); break;
                case "splats": Mess.OnSplats(data); break;
                case "washed":
                {
                    var h = JObject.Parse(header);
                    byte who = (byte)(int)h["p"];
                    if (who == from || (Together.Build.NpcDoc.IsPerson(who) && from == RelayProtocol.HostId)) Mess.Wash(who, false);      // nobody washes someone else
                    break;
                }
                case "refill": PaintGuns.Refill((string)JObject.Parse(header)["k"] ?? "", false); break;
                case "wipe": if (from == RelayProtocol.HostId) Mess.WipeHouse(); break;
                case "disco":
                {
                    if (from != RelayProtocol.HostId) break;      // only the host sets the mirror balls
                    var h = JObject.Parse(header);
                    string k = (string)h["k"] ?? "";
                    DiscoBall.Heard(k, h["s"] ?? h["on"]);
                    break;
                }
                case "smoke":
                {
                    if (from != RelayProtocol.HostId) break;      // only the host sets the smoke machines
                    var h = JObject.Parse(header);
                    SmokeMachine.Heard((string)h["k"] ?? "", h["s"], h["puff"] != null && (bool)h["puff"]);
                    break;
                }
                case "laser":
                {
                    if (from != RelayProtocol.HostId) break;      // and the laser machines
                    var h = JObject.Parse(header);
                    LaserMachine.Heard((string)h["k"] ?? "", h["s"]);
                    break;
                }
                case "open": Together.Build.Openable.Heard(JObject.Parse(header)); break;      // a cupboard door, a drawer, the fridge
                case "covers":
                    if (from != RelayProtocol.HostId) break;      // only the host paints the house
                    Together.Build.Coverings.Heard(JObject.Parse(header));
                    break;
                case "plan":
                    if (from != RelayProtocol.HostId) break;      // only the host changes the house
                    Together.Build.YourHouse.Heard(header, data);
                    break;
                case "street":
                    if (from != RelayProtocol.HostId) break;      // and the street
                    Together.Build.Street.Heard(header, data);
                    break;
                case "town":
                    if (from != RelayProtocol.HostId) break;      // and what is changed on the island
                    Together.Town.TownEdits.Heard(data);
                    break;
                case "gamesall":
                    if (from != RelayProtocol.HostId) break;
                    ReadExtras(JObject.Parse(header));
                    Mess.Unpack(data, true);
                    Debug.Log($"[Games] the host's house: {Mess.PaintMarks} splashes, {Mess.Flakes} bits of confetti");
                    break;
                case "gameshello": if (_net != null && _net.IsHost) SendAll(from); break;
            }
        }

        /// <summary>Pool states for tables not built here yet (a newcomer's house is still arriving).</summary>
        public static readonly Dictionary<string, (byte from, JObject h)> PendingPool = new Dictionary<string, (byte, JObject)>();
        float _helloAt = -1;

        /// <summary>Someone has just come in: the host tells them the state of every game (and again when they ask).</summary>
        void OnJoined(byte id, string name)
        {
            if (_net == null || !_net.IsHost) return;
            SendAll(id);
        }

        void SendAll(byte id)
        {
            Debug.Log($"[Games] telling {id} how the games stand ({Mess.PaintMarks} splashes, {PoolTable.All.Count} pool tables)");
            Together.Build.YourHouse.SendTo(id);
            Together.Build.Street.SendTo(id);
            Together.Town.TownEdits.SendTo(id);
            _net.SendEnvelope(id, "gamesall", Extras().ToString(Newtonsoft.Json.Formatting.None), Mess.Pack(true));
            foreach (var t in PoolTable.All) t.SendStateTo(id);
            foreach (var m in MahjongTable.All) m.SendStateTo(id);
            Fight.Greet(id);
        }

        static JObject Extras()
        {
            var ammo = new JObject();
            foreach (var kv in PaintGuns.Ammo) ammo[kv.Key] = kv.Value;
            var disco = new JObject();
            foreach (var kv in DiscoBall.States) disco[kv.Key] = kv.Value.ToJson();
            var smoke = new JObject();
            foreach (var kv in SmokeMachine.States) smoke[kv.Key] = kv.Value.ToJson();
            var laser = new JObject();
            foreach (var kv in LaserMachine.States) laser[kv.Key] = kv.Value.ToJson();
            var radios = new JObject();
            foreach (var r in Together.Media.Radio.All) if (r != null) radios[r.SaveKey] = new JObject { ["url"] = r.Url, ["level"] = r.Level };
            return new JObject { ["ammo"] = ammo, ["disco"] = disco, ["smoke"] = smoke, ["laser"] = laser, ["radios"] = radios, ["covers"] = Together.Build.Coverings.ToJson(), ["open"] = Together.Build.Openable.AllStates(), ["glow"] = Glow.ToJson() };
        }

        static void ReadExtras(JObject h)
        {
            PaintGuns.Ammo.Clear();
            if (h["ammo"] is JObject a) foreach (var p in a.Properties()) PaintGuns.Ammo[p.Name] = Mathf.Clamp((int)p.Value, 0, 1000);
            DiscoBall.States.Clear();
            if (h["disco"] is JObject d) foreach (var p in d.Properties()) DiscoBall.States[p.Name] = DiscoBall.Settings.From(p.Value);
            DiscoBall.RefreshAll();
            SmokeMachine.States.Clear();
            if (h["smoke"] is JObject sm) foreach (var p in sm.Properties()) SmokeMachine.States[p.Name] = SmokeMachine.Settings.From(p.Value);
            SmokeMachine.RefreshAll();
            // (radios: only my own house's are remembered; in someone else's room the host's game says what they play)
            var net = NetGame.Instance;
            if ((net == null || !net.InRoom || net.IsHost) && h["radios"] is JObject ra)
            {
                Together.Media.Radio.Saved.Clear();
                foreach (var p in ra.Properties()) Together.Media.Radio.Saved[p.Name] = ((string)p.Value["url"], Mathf.Clamp01((float?)p.Value["level"] ?? 0.6f));
                foreach (var r in Together.Media.Radio.All) if (r != null) r.ApplySaved();
            }
            Together.Build.Coverings.ReadAll(h["covers"] as JObject);
            if (net != null && net.InRoom && !net.IsHost) Together.Build.Openable.ReadAll(h["open"] as JObject);      // (my own house starts with everything shut)
            Glow.ReadAll(h["glow"] as JObject);
            LaserMachine.States.Clear();
            if (h["laser"] is JObject la) foreach (var p in la.Properties()) LaserMachine.States[p.Name] = LaserMachine.Settings.From(p.Value);
        }

        /// <summary>The host wipes every splash and bit of confetti off the house (the phone's Home app).</summary>
        public static bool WipeHouse()
        {
            var net = NetGame.Instance;
            if (net != null && net.InRoom && !net.IsHost) return false;
            Mess.WipeHouse();
            if (net != null && net.InRoom) net.SendEnvelope(NetGame.Everyone, "wipe", "{}");
            return true;
        }

        public static string NameOf(byte id)
        {
            var net = NetGame.Instance;
            if (net == null) return "someone";
            if (id == net.MyId) return net.playerName;
            return net.NameOf(id) ?? "someone";
        }

        // ------------------------------------------------------------------ saving (the host's, or alone)

        static string MessPath => Path.Combine(Application.persistentDataPath, "games_mess.bin");
        static string StatePath => Path.Combine(Application.persistentDataPath, "games_state.json");

        public static void SaveSoon()
        {
            var net = NetGame.Instance;
            if (net != null && net.InRoom && !net.IsHost) return;      // a guest doesn't save the host's house
            if (_saveAt < 0) _saveAt = Time.unscaledTime + 3f;
        }

        static void Save()
        {
            if (!HouseLayout.SaveEnabled) return;
            using var savingHere = Hitches.Took("saving", "the games"); try
            {
                File.WriteAllBytes(MessPath, Mess.Pack(false));
                File.WriteAllText(StatePath, Extras().ToString());
            }
            catch (System.Exception e) { Debug.LogWarning("[Games] couldn't save: " + e.Message); }
        }

        static void LoadMine()
        {
            Together.Build.YourHouse.LoadMine();
            Together.Build.Street.LoadMine();
            Together.Town.TownEdits.LoadMine();
            if (!HouseLayout.SaveEnabled) { Mess.Unpack(null, false); return; }
            try
            {
                Mess.Unpack(File.Exists(MessPath) ? File.ReadAllBytes(MessPath) : null, false);
                if (File.Exists(StatePath)) ReadExtras(JObject.Parse(File.ReadAllText(StatePath)));
            }
            catch (System.Exception e) { Debug.LogWarning("[Games] couldn't load: " + e.Message); }
        }

        // ------------------------------------------------------------------ the line of text, and the aiming dot

        static Together.UI.Look.Line _hint;
        static float _hintUntil;
        static string _hintText;

        /// <summary>A line near the bottom of the screen for a few seconds, on a panel of the game's look.</summary>
        public static void Hint(string text, float seconds)
        {
            _hintText = text;
            _hintUntil = Time.unscaledTime + Mathf.Max(seconds, 1.6f + 0.05f * (text ?? "").Length);      // (long enough to read all of it)
            if (NetGame.Headless) Debug.Log("[Games] hint: " + text);
        }

        void Hud()
        {
            if (NetGame.Headless) return;
            if (_hint == null)
            {
                var canvasGo = new GameObject("Games HUD");
                canvasGo.transform.SetParent(transform, false);
                var canvas = canvasGo.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 40;
                var scaler = canvasGo.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                scaler.matchWidthOrHeight = 1f;
                _hint = new Together.UI.Look.Line(canvasGo.transform, "Hint", new Vector2(0.5f, 0f), new Vector2(0, 132), 28, 0, 1000f);
            }
            if (Time.unscaledTime < _hintUntil) _hint.Say(_hintText, null, false, Mathf.Clamp01((_hintUntil - Time.unscaledTime) / 0.5f));
            else _hint.Hide();
            // (the aiming dot is the centre pointer's: Together.UI.Reticle)
        }
    }
}
