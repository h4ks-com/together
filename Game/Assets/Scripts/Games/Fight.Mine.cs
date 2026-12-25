using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Games
{
    /// <summary>My own side of a paint fight: what my game does when the referee says how things stand.</summary>
    public static partial class Fight
    {
        /// <summary>The fight's own guns are placed things whose keys begin so (taken away again when it is over).</summary>
        public const string GunKey = "P:fight";

        /// <summary>What the fight last said to me (tests and companions read it).</summary>
        public static string LastSaid { get; private set; } = "";
        /// <summary>Lines the fight has told everyone, newest last (the feed).</summary>
        public static readonly List<(string line, float at)> Feed = new List<(string, float)>();

        static void Say(string line)
        {
            if (string.IsNullOrEmpty(line)) return;
            LastSaid = line;
            Feed.Add((line, Time.unscaledTime)); if (Feed.Count > 30) Feed.RemoveAt(0);
            if (NetGame.Headless) Log("said: " + line);
            if (NetGame.Headless && Together.AI.AiAgent.Instance != null && Me != null) Together.AI.AiAgent.Instance.Notice("Paint fight: " + line);
        }

        /// <summary>The referee's word, heard by every game (own: this is the referee's own game, which already knows).</summary>
        static void Heard(byte from, JObject h, bool own)
        {
            switch ((string)h["op"] ?? "")
            {
                case "state":
                    if (!own) Read(h);
                    Mine.StateChanged();
                    break;
                case "say":
                    if (((int?)h["skip"] ?? 255) != MyId) Say((string)h["t"] ?? "");
                    break;
                case "tag": Mine.Tagged((byte)((int?)h["who"] ?? 0), (int?)h["by"] ?? 255, (string)h["g"] ?? "", (float?)h["m"] ?? 0f); break;
                case "hit":
                {
                    var f = Of((int?)h["who"] ?? -1); float m = (float?)h["m"] ?? 0; int w = (int?)h["w"] ?? 1;
                    if (f != null) Say(f.id == MyId ? $"A hit at {m:0} m: {w} point{(w == 1 ? "" : "s")}" : $"{f.name} hit a target at {m:0} m");
                    break;
                }
                case "peep":
                {
                    var f = Of(from);
                    if (f == null || R.mode != "props") break;
                    var t = NetGame.Instance != null ? NetGame.Instance.TransformOfPlayer(from) : null;
                    if (t != null) Sounds.Play("ding", t.position + Vector3.up * 0.5f, 0.9f, 1.5f, 70f);
                    break;
                }
                case "gone":
                {
                    string k = (string)h["k"] ?? "";
                    if (!k.StartsWith(GunKey)) break;
                    var s = HouseLayout.Current(k);
                    if (s.present) { s.present = false; HouseLayout.Apply(s, Referee); }
                    break;
                }
            }
        }

        /// <summary>Every frame (GamesHub).</summary>
        public static void Tick()
        {
            Mine.Tick();
            RefereeTick();
            Things.Tick();
        }

        // ------------------------------------------------------------------ what I ask for

        public static void Open(FightRules r) => Ask(new JObject { ["op"] = "open", ["r"] = r.ToJson() });
        public static void Join() => Ask(new JObject { ["op"] = "join" });
        public static void Leave() => Ask(new JObject { ["op"] = "leave" });
        public static void Start() => Ask(new JObject { ["op"] = "start" });
        public static void Stop() => Ask(new JObject { ["op"] = "stop" });
        public static void SetRules(FightRules r) => Ask(new JObject { ["op"] = "rules", ["r"] = r.ToJson() });
        public static void PickGun(string id) => Ask(new JObject { ["op"] = "gun", ["g"] = id });

        /// <summary>My own paint landed on something in the world (not a person): was it a target?</summary>
        public static void WorldHit(Collider c, Vector3 from, Vector3 at)
        {
            if (Now != Phase.Playing || R.mode != "range" || c == null) return;
            var t = c.GetComponentInParent<FightTarget>();
            if (t == null || t.down) return;
            t.down = true;
            Ask(new JObject { ["op"] = "target", ["i"] = t.index, ["m"] = Vector3.Distance(from, at) });
        }

        /// <summary>Things somebody hiding in prop hunt starts as (they may become anything they look at after).</summary>
        public static readonly string[] Props = { "wheelie_bin", "street_postbox", "street_bench", "street_bush_box", "street_bush_hydrangea", "mailbox", "garden_gnome", "garden_bench", "city_planter", "city_crates", "plant_palm", "bush_round", "deck_chair", "delivery_crate", "trash_can", "armchair_wingback" };

        internal static class Mine
        {
            static int _seq = -1, _n;
            static string _gun, _gunKey;
            static Vector3? _back;
            static bool _in, _captured, _dryTold;
            static float _outside, _aloft, _peepAt, _noGunUntil; static bool _banned;
            static readonly Dictionary<int, float> _crateAt = new Dictionary<int, float>();
            /// <summary>What to warn of on the screen right now (the field's edge, flying), and for how many more seconds.</summary>
            public static string Warning = ""; public static float WarningLeft;
            /// <summary>I was tagged: by whom, with what, how far (shown until I am back).</summary>
            public static string OutLine = "";
            /// <summary>A hunter in prop hunt, waiting unseeing while the others hide.</summary>
            public static bool Blind { get; private set; }

            static FirstPersonController Player => Hands.Instance != null ? Hands.Instance.GetComponent<FirstPersonController>() : null;

            public static void Forget() { _seq = -1; _gun = null; _gunKey = null; _back = null; _in = false; _crateAt.Clear(); Warning = ""; OutLine = ""; Release(); }

            static void Release()
            {
                var p = Player;
                if (_captured && p != null) p.inputCaptured = false;
                _captured = false;
                PaintGuns.Locked = false; PaintGuns.ForcedColour = -1; PaintGuns.Limited = false;
            }

            public static void StateChanged()
            {
                var me = Me; var p = Player;
                bool inNow = me != null && Now != Phase.None && Now != Phase.Lobby;
                if (inNow && !_in) { _in = true; _seq = -1; _crateAt.Clear(); _dryTold = false; OutLine = ""; Log("I am in the fight"); }
                else if (!inNow && _in) { Ended(true); return; }
                if (!inNow || p == null) return;
                if (Now == Phase.Over) { Disguise.Off(); Arm(null); return; }
                if (me.spawnSeq != _seq) { _seq = me.spawnSeq; Arrive(me, p); }
                // which gun is mine just now (none for someone clean in paint tag, hiding in prop hunt, or out for good)
                string want = me.gone || (R.mode == "tag" && me.team == 0) || (R.mode == "props" && me.team == 0) ? null : me.gun;
                if (want != _gun) Arm(want);
                if (R.mode == "props" && me.team == 0 && me.gone && Disguise.On) Disguise.Off();
                if (me.Alive) OutLine = "";
            }

            /// <summary>The referee has put me down somewhere: go there, clean, with a full gun and pouch.</summary>
            static void Arrive(Fighter me, FirstPersonController p)
            {
                if (_back == null) _back = p.transform.position;
                if (p.Seated) p.StandUp();
                p.Warp(me.spawn + Vector3.up * 0.08f);
                p.Face(me.spawnYaw);
                Mess.Wash((byte)MyId, true);
                PaintGuns.Pouch.Clear();
                if (R.mode == "props") foreach (var g in GunSpec.All.Values) PaintGuns.Pouch[g.id] = 2;
                var t = Holder.Current;
                if (t != null && t.gun != null) PaintGuns.Refill(t.placed.key, true, false);
                _outside = _aloft = 0; _dryTold = false;
                if (R.mode == "props" && me.team == 0 && !me.gone) Disguise.Become(Props[Random.Range(0, Props.Length)]);
                else Disguise.Off();
                Log($"put down at {me.spawn} ({Vector3.Distance(me.spawn, FieldMid):0} m from the middle of the field)");
            }

            /// <summary>The fight's gun in my hand: this kind (null: none). The one I had is taken away.</summary>
            static void Arm(string id)
            {
                var p = Player; var net = NetGame.Instance;
                if (_gunKey != null)
                {
                    var gone = new JObject { ["op"] = "gone", ["k"] = _gunKey };
                    Heard((byte)MyId, gone, true);
                    if (net != null && net.InRoom) net.SendEnvelope(NetGame.Everyone, "fight", Text(gone));
                    _gunKey = null;
                }
                _gun = id;
                if (id == null || p == null) return;
                if (Holder.Current != null) Holder.PutDownAhead(p, null);      // (whatever else I was holding stays where I stood)
                if (Resources.Load<GameObject>("Catalogue/" + id) == null) { Log($"no model for {id}"); id = "paint_rifle"; }
                string key = GunKey + MyId + "_" + (_n++) + "_" + Random.Range(1000, 9999);
                var s = new HouseLayout.State { key = key, id = id, present = true, pos = p.transform.position + Vector3.up * 1.2f, rot = Quaternion.identity };
                if (net != null) net.SendHandPlace(s, false); else HouseLayout.Apply(s, true);
                if (!Placed.All.TryGetValue(key, out var placed) || placed == null) { Log($"could not make a {id}"); return; }
                var tool = placed.GetComponent<Tool>();
                if (tool == null) { Log($"{id} is no gun"); return; }
                _gunKey = key;
                Holder.Take(tool);
                PaintGuns.Ammo.Remove(key);
                Log($"armed with {tool.gun.name}");
            }

            public static void Tagged(byte who, int by, string gun, float metres)
            {
                var fw = Of(who); var fb = Of(by);
                string with = GunSpec.All.TryGetValue(gun, out var spec) ? spec.name : gun;
                string far = metres >= 25f ? $" from {metres:0} m" : "";
                if (who == MyId)
                {
                    OutLine = fb != null ? $"{fb.name} tagged you{(spec != null ? " with the " + with : "")}{far}" : gun == "left the field" ? "You left the field" : gun == "flew" ? "No flying in this fight" : "You are out";
                    Say(OutLine);
                    Sounds.Play("splat", Player != null ? Player.EyePoint : Vector3.zero, 0.8f, 0.8f);
                }
                else if (by == MyId) { Say($"You tagged {(fw != null ? fw.name : "someone")}{far}"); Sounds.Play("ding", Player != null ? Player.EyePoint : Vector3.zero, 0.5f, 1.3f); }
                else if (fw != null) Say(fb != null ? $"{fb.name} tagged {fw.name}{far}" : $"{fw.name} is out");
            }

            /// <summary>It is over for me (ended: the fight closed; else I left it or the room).</summary>
            public static void Ended(bool ended)
            {
                var p = Player;
                Disguise.Off();
                Release();
                if (_gunKey != null) Arm(null);
                _in = false; _gun = null; _gunKey = null; _seq = -1; Warning = ""; OutLine = "";
                if (p != null && _back != null)
                {
                    if (p.Seated) p.StandUp();
                    p.Warp(_back.Value + Vector3.up * 0.05f);
                    Log("back where I was");
                }
                _back = null;
            }

            public static void Tick()
            {
                var p = Player;
                var me = Me;
                bool fighting = Fighting && me != null;
                bool ban = fighting && !R.powers;      // (worn things' powers stay out of a fight unless its rules let them in)
                if (ban != _banned) { _banned = ban; Together.Wear.Wearables.Banned = ban; }
                if (p != null && !p.aiDriven && !NetGame.Headless) FightHud.Keys(p);
                if (!_in) { Blind = false; return; }
                if (p == null) return;
                bool noGun = me == null || me.gone || (R.mode == "tag" && me.team == 0) || (R.mode == "props" && me.team == 0);
                bool blind = fighting && R.mode == "props" && me.team == 1 && Clock < SeekAt;
                Blind = blind;
                PaintGuns.Locked = me != null && (Now != Phase.Playing || !me.Alive || noGun || blind);
                PaintGuns.ForcedColour = me != null ? me.colour : -1;
                PaintGuns.Limited = fighting && (R.crates || R.mode == "props");
                // a hunter waits where they were put, seeing nothing, until the hiders have hidden
                if (blind && !p.aiDriven) { if (!_captured) { _captured = true; p.inputCaptured = true; } }
                else if (_captured) { _captured = false; p.inputCaptured = false; }
                Warning = "";
                if (!fighting || Now != Phase.Playing || !me.Alive) { _outside = _aloft = 0; return; }

                // my gun was taken out of my hand somehow (I put it down, build mode): after a moment I have it again
                if (!noGun && _gun != null && (Holder.Current == null || Holder.Current.placed == null || Holder.Current.placed.key != _gunKey))
                {
                    if (_noGunUntil <= 0) _noGunUntil = Time.time + 1.5f;
                    else if (Time.time > _noGunUntil) { _noGunUntil = 0; Arm(_gun); }
                }
                else _noGunUntil = 0;

                // the field's edge
                var d = p.transform.position - FieldMid; d.y = 0;
                if (d.magnitude > FieldReach)
                {
                    _outside += Time.deltaTime;
                    Warning = "You have left the field: turn back"; WarningLeft = 6f - _outside;
                    if (_outside >= 6f) { _outside = 0; Ask(new JObject { ["op"] = "self", ["why"] = "left the field" }); }
                }
                else _outside = 0;
                // no flying, unless the rules allow it
                if (!R.fly && (p.Soaring || p.Winging || p.Flying || p.Aboard != null))
                {
                    _aloft += Time.deltaTime;
                    Warning = "No flying in this fight: come down"; WarningLeft = 4f - _aloft;
                    if (_aloft >= 4f) { _aloft = 0; Ask(new JObject { ["op"] = "self", ["why"] = "flew" }); }
                }
                else _aloft = 0;

                // paint crates fill my pouch (each one again after twenty seconds)
                if (PaintGuns.Limited && !noGun)
                    for (int i = 0; i < Crates.Count; i++)
                    {
                        var c = Crates[i] - p.transform.position;
                        if (c.x * c.x + c.z * c.z > 1.6f * 1.6f || Mathf.Abs(c.y) > 2.5f) continue;
                        if (_crateAt.TryGetValue(i, out float until) && Time.time < until) continue;
                        _crateAt[i] = Time.time + 20f;
                        PaintGuns.Restock(2);
                        Sounds.Play("pour", Crates[i] + Vector3.up * 0.4f, 0.6f);
                        GamesHub.Hint("Paint from the crate: your gun is full and your pouch has more", 2.5f);
                    }

                if (R.mode == "props")
                {
                    if (me.team == 0 && !p.aiDriven)
                    {
                        // hiding: click becomes what I look at (or the next thing on the list); Aim holds me still as I am
                        bool free = Cursor.lockState == CursorLockMode.Locked && !p.inputCaptured && !FirstPersonController.PointerMode;
                        if (free && Controls.Down("fire"))
                        {
                            string id = Disguise.LookedAtId(p);
                            if (id == null) { int at = System.Array.IndexOf(Props, Disguise.Mine); id = Props[(at + 1 + Props.Length) % Props.Length]; }
                            Disguise.Become(id);
                        }
                        if (free && Controls.Down("aim")) { Disguise.Still = !Disguise.Still; GamesHub.Hint(Disguise.Still ? "Holding still: you keep facing this way" : "Turning with you again", 1.5f); }
                        // every half minute a hider gives a little ring, so the hunters have something to go by
                        if (Clock > SeekAt && Time.time > _peepAt)
                        {
                            _peepAt = Time.time + 30f;
                            var net = NetGame.Instance; var peep = new JObject { ["op"] = "peep" };
                            Heard((byte)MyId, peep, true);
                            if (net != null && net.InRoom) net.SendEnvelope(NetGame.Everyone, "fight", Text(peep));
                        }
                    }
                    else if (me.team == 1 && !_dryTold && Clock > SeekAt)
                    {
                        var t = Holder.Current;
                        if (t != null && t.gun != null && PaintGuns.Left(t) == 0 && PaintGuns.Pods(t.gun) == 0 && PaintGuns.Flying == 0)
                        {
                            _dryTold = true;
                            Ask(new JObject { ["op"] = "dry" });
                            GamesHub.Hint("You have no paint left", 3f);
                        }
                    }
                }
            }
        }
    }
}
