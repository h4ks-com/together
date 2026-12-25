using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Games
{
    /// <summary>How a paint fight is to be played (chosen in the lobby by whoever opened it).</summary>
    public class FightRules
    {
        public string mode = "ffa", arena = "home", guns = "any";
        public int minutes = 8, goal = 15, lives = 3;
        /// <summary>The pouch of paint can run out, and paint crates stand about to fill it (else there is always more).</summary>
        public bool crates = true;
        /// <summary>Flying (wings, shoes, anything that leaves the ground) is allowed.</summary>
        public bool fly;
        /// <summary>The powers of things worn (the blink ring, the fox ring and the rest) work in the fight.</summary>
        public bool powers;

        public JObject ToJson() => new JObject { ["m"] = mode, ["a"] = arena, ["g"] = guns, ["t"] = minutes, ["n"] = goal, ["l"] = lives, ["c"] = crates, ["f"] = fly, ["p"] = powers };
        public static FightRules From(JToken j)
        {
            var r = new FightRules();
            if (j == null) return r;
            r.mode = Fight.ModeOf((string)j["m"]).id; r.arena = Fight.ArenaOf((string)j["a"]).id; r.guns = Fight.GunsOf((string)j["g"]).id;
            r.minutes = Mathf.Clamp((int?)j["t"] ?? 8, 1, 60); r.goal = Mathf.Clamp((int?)j["n"] ?? 15, 0, 500); r.lives = Mathf.Clamp((int?)j["l"] ?? 3, 1, 20);
            r.crates = (bool?)j["c"] ?? true; r.fly = (bool?)j["f"] ?? false; r.powers = (bool?)j["p"] ?? false;
            return r;
        }
        public FightRules Copy() => From(ToJson());
    }

    /// <summary>Somebody in a paint fight (or waiting in its lobby).</summary>
    public class Fighter
    {
        public byte id; public string name = "someone";
        /// <summary>-1 none. Teams: 0 pink, 1 teal. Paint tag: 0 clean, 1 a painter. Prop hunt: 0 hiding, 1 hunting.</summary>
        public int team = -1;
        public int tags, outs, points, lives, rung, colour, spawnSeq;
        public string gun = "paint_rifle";
        /// <summary>Out of the fight for good (no lives left, found in prop hunt).</summary>
        public bool gone;
        /// <summary>A hunter with no paint left.</summary>
        public bool dry;
        /// <summary>Tagged: back in the fight at this moment of the shared clock (0: in it now).</summary>
        public double outUntil;
        /// <summary>Just arrived: paint does not count on them until this moment.</summary>
        public double safeUntil;
        public Vector3 spawn; public float spawnYaw;
        /// <summary>Who tagged them last, with what, from how far (for what their screen says).</summary>
        public byte lastBy; public string lastGun = ""; public float lastFar;
        /// <summary>Their longest shot that counted, in meters.</summary>
        public float best;

        public bool Alive => !gone && outUntil <= 0;

        public JObject ToJson() => new JObject
        {
            ["i"] = id, ["n"] = name, ["tm"] = team, ["tg"] = tags, ["o"] = outs, ["p"] = points, ["l"] = lives, ["r"] = rung, ["c"] = colour, ["s"] = spawnSeq,
            ["g"] = gun, ["x"] = gone, ["d"] = dry, ["ou"] = outUntil, ["sa"] = safeUntil, ["sp"] = new JArray(spawn.x, spawn.y, spawn.z, spawnYaw),
            ["lb"] = lastBy, ["lg"] = lastGun, ["lf"] = lastFar, ["bf"] = best,
        };
        public static Fighter From(JToken j)
        {
            var f = new Fighter
            {
                id = (byte)((int?)j["i"] ?? 0), name = (string)j["n"] ?? "someone", team = (int?)j["tm"] ?? -1, tags = (int?)j["tg"] ?? 0, outs = (int?)j["o"] ?? 0,
                points = (int?)j["p"] ?? 0, lives = (int?)j["l"] ?? 0, rung = (int?)j["r"] ?? 0, colour = Mathf.Clamp((int?)j["c"] ?? 0, 0, PaintGuns.Colours.Length - 1),
                spawnSeq = (int?)j["s"] ?? 0, gun = (string)j["g"] ?? "paint_rifle", gone = (bool?)j["x"] ?? false, dry = (bool?)j["d"] ?? false,
                outUntil = (double?)j["ou"] ?? 0, safeUntil = (double?)j["sa"] ?? 0, lastBy = (byte)((int?)j["lb"] ?? 0), lastGun = (string)j["lg"] ?? "", lastFar = (float?)j["lf"] ?? 0, best = (float?)j["bf"] ?? 0,
            };
            if (j["sp"] is JArray a && a.Count >= 4) { f.spawn = new Vector3((float)a[0], (float)a[1], (float)a[2]); f.spawnYaw = (float)a[3]; }
            return f;
        }
    }

    /// <summary>
    /// Paint fights. Anyone opens a lobby (the Paint fight key), choosing the game, where it is played and its rules;
    /// everyone else is told and joins with the same key, and they wait in the lobby until whoever opened it starts.
    /// Then each fighter is given a gun and put down somewhere different in the place chosen, far from the others.
    /// While it lasts nobody in it has a name over their head: you have to find each other. One splash of paint
    /// tags you out; you wait three seconds and come back somewhere else, clean, as far from the others as there is.
    /// The games: free for all, sharpshooters (sniper rifles, a wide field), team fight, capture the flag, last one
    /// standing, paint tag, hold the hill, up the rack, prop hunt, target practice. The host's game is the referee
    /// (it alone decides who is tagged, the score, where people come back and when it ends) and tells everyone how
    /// things stand; alone, your own game is. See Fight.Referee.cs, Fight.Mine.cs, Fight.Hud.cs, Fight.Things.cs.
    /// </summary>
    public static partial class Fight
    {
        public enum Phase { None, Lobby, Countdown, Playing, Over }

        public class Mode
        {
            public string id, name, about, goalWord = "tags";
            public bool teams, hasGoal = true, respawn = true;
            public int goal = 15, minutes = 8, least = 2;
            /// <summary>The guns this game is always played with (null: as the rules say).</summary>
            public string guns;
            /// <summary>The field is this many times as wide as usual.</summary>
            public float wide = 1f;
        }

        public static readonly Mode[] Modes =
        {
            new Mode { id = "ffa", name = "Free for all", about = "Everyone against everyone. First to the goal wins, or whoever has tagged the most when time is up." },
            new Mode { id = "sharp", name = "Sharpshooters", about = "Free for all with sniper rifles only, on a field twice as wide. Find them through the scope before they find you.", guns = "sniper", goal = 10, minutes = 10, wide = 2f },
            new Mode { id = "teams", name = "Team fight", about = "Two teams, pink and teal. Your own team's paint does nothing to you. The team that reaches the goal first wins.", teams = true, goal = 25 },
            new Mode { id = "flag", name = "Capture the flag", about = "Two teams, each with a flag at its base. Carry the other team's flag home while yours stands there. Tag whoever carries your flag and it drops; touch it to send it home.", teams = true, goal = 3, goalWord = "captures", minutes = 12 },
            new Mode { id = "last", name = "Last one standing", about = "Everyone has a few lives. Tagged with none left, you are out. The last one in wins.", hasGoal = false, minutes = 12 },
            new Mode { id = "tag", name = "Paint tag", about = "One painter has a gun; everyone else has none and runs. Whoever is painted becomes a painter too. The last clean one wins.", hasGoal = false, respawn = false, minutes = 6, least = 2 },
            new Mode { id = "hill", name = "Hold the hill", about = "A ring of light marks the hill, and it moves now and then. Stand in it with nobody against you and you score every second.", goal = 60, goalWord = "seconds on the hill", minutes = 10 },
            new Mode { id = "rack", name = "Up the rack", about = "Everyone starts with the sniper rifle. Each tag gives you the next gun on the rack, down to the grenades. First to tag with every gun wins.", hasGoal = false, guns = "rack", minutes = 12 },
            new Mode { id = "props", name = "Prop hunt", about = "Hiders turn into things and hide among the real ones; hunters come looking after half a minute, with only so much paint. Hiders win if any of them is still unfound when time is up.", hasGoal = false, respawn = false, minutes = 5, least = 2, guns = "pistols" },
            new Mode { id = "range", name = "Target practice", about = "Targets stand up near and far. Hit as many as you can; the further off, the more each is worth. Alone or together.", hasGoal = false, minutes = 5, least = 1, goalWord = "points" },
        };
        public static Mode ModeOf(string id) => Modes.FirstOrDefault(m => m.id == id) ?? Modes[0];

        /// <summary>Which guns a fight is played with.</summary>
        public class Guns { public string id, name; public string[] choice; }
        public static readonly string[] Rack = { "paint_sniper", "paint_rifle", "paint_smg", "paint_shotgun", "paint_revolver", "paint_pistol", "paint_grenades" };
        public static readonly Guns[] GunSets =
        {
            new Guns { id = "any", name = "Each picks their own", choice = new[] { "paint_rifle", "paint_sniper", "paint_smg", "paint_shotgun", "paint_revolver", "paint_pistol" } },
            new Guns { id = "sniper", name = "Sniper rifles", choice = new[] { "paint_sniper" } },
            new Guns { id = "rifle", name = "Rifles", choice = new[] { "paint_rifle" } },
            new Guns { id = "pistols", name = "Pistols", choice = new[] { "paint_pistol", "paint_revolver" } },
            new Guns { id = "shotgun", name = "Shotguns", choice = new[] { "paint_shotgun" } },
            new Guns { id = "smg", name = "SMGs", choice = new[] { "paint_smg" } },
            new Guns { id = "rack", name = "Up the rack", choice = new[] { "paint_sniper" } },
        };
        public static Guns GunsOf(string id) => GunSets.FirstOrDefault(g => g.id == id) ?? GunSets[0];
        /// <summary>The guns of the fight as its game and rules have them.</summary>
        public static Guns GunsNow => GunsOf(ModeOf(R.mode).guns ?? R.guns);

        /// <summary>A place a fight is played in: a round field on the map (plan coordinates).</summary>
        public class Arena { public string id, name, place; public Vector2 centre; public float radius; }
        public static readonly Arena[] Arenas =
        {
            new Arena { id = "home", name = "Around our street", centre = new Vector2(25, -20), radius = 150 },
            new Arena { id = "canals", name = "The canals", place = "the canals", centre = new Vector2(-77, 890), radius = 170 },
            new Arena { id = "beach", name = "The beach", place = "the beach", centre = new Vector2(120, 1300), radius = 220 },
            new Arena { id = "oldtown", name = "The old town", place = "the old town", centre = new Vector2(-1230, 2060), radius = 180 },
            new Arena { id = "towers", name = "The towers", place = "the towers", centre = new Vector2(-1060, 1200), radius = 200 },
            new Arena { id = "harbor", name = "The harbor", place = "the harbor", centre = new Vector2(-884, 250), radius = 180 },
            new Arena { id = "island", name = "The whole island", centre = new Vector2(-600, 1050), radius = 1500 },
        };
        public static Arena ArenaOf(string id) => Arenas.FirstOrDefault(a => a.id == id) ?? Arenas[0];
        /// <summary>The middle of the field in the world, and how far it reaches, as this fight has it.</summary>
        public static Vector3 FieldMid { get; private set; }
        public static float FieldReach { get; private set; } = 150f;

        // ------------------------------------------------------------------ how things stand (the same in every game)

        public static Phase Now { get; private set; } = Phase.None;
        public static FightRules R { get; private set; } = new FightRules();
        public static readonly List<Fighter> In = new List<Fighter>();
        public static byte Organizer { get; private set; }
        /// <summary>When play begins and ends, on the clock every game shares (Craft.Now).</summary>
        public static double StartAt { get; private set; }
        public static double EndAt { get; private set; }
        /// <summary>Prop hunt: the hunters may look from this moment.</summary>
        public static double SeekAt { get; private set; }
        public static readonly int[] TeamPoints = new int[2];
        /// <summary>When it is over: who won, in words.</summary>
        public static string Result { get; private set; } = "";
        /// <summary>Hold the hill: where the hill is now (y is the ground), and until when.</summary>
        public static Vector3 Hill { get; private set; }
        public static double HillUntil { get; private set; }
        public class Flag { public Vector3 home, at; public int carrier = -1; public double downAt; }
        public static readonly Flag[] Flags = { new Flag(), new Flag() };
        public static readonly List<Vector3> Crates = new List<Vector3>();
        public static readonly Dictionary<int, Vector3> Targets = new Dictionary<int, Vector3>();

        public static double Clock => Together.Fly.Craft.Now;
        public static Mode ModeNow => ModeOf(R.mode);
        public static bool Running => Now == Phase.Countdown || Now == Phase.Playing;
        public static Fighter Of(int id) { foreach (var f in In) if (f.id == id) return f; return null; }
        public static int MyId => NetGame.Instance != null ? NetGame.Instance.MyId : 0;
        public static Fighter Me => Of(MyId);
        /// <summary>I am in a fight that has begun (counting down or being played).</summary>
        public static bool Fighting => Running && Me != null;
        /// <summary>My game decides how the fight goes (the host's, or mine alone).</summary>
        public static bool Referee { get { var net = NetGame.Instance; return net == null || !net.InRoom || net.IsHost; } }
        public static bool TeamsNow => ModeNow.teams;
        public static readonly string[] TeamNames = { "Pink", "Teal" };
        public static readonly int[] TeamColours = { 0, 6 };

        /// <summary>Is this person's name kept off their head in my game right now? (Everyone in the fight, to everyone
        /// in it; a teammate's name stays.)</summary>
        public static bool HidesName(byte id)
        {
            if (!Running) return false;
            var me = Me; var them = Of(id);
            if (me == null || them == null) return false;
            if (TeamsNow && me.team == them.team) return false;
            return true;
        }
        /// <summary>The color a teammate's name is written in (null: as ever).</summary>
        public static Color? NameTint(byte id)
        {
            if (!Running || !TeamsNow) return null;
            var me = Me; var them = Of(id);
            return me != null && them != null && me.team == them.team && them.team >= 0 ? PaintGuns.Colours[TeamColours[them.team & 1]] : (Color?)null;
        }

        /// <summary>What a fighter has to show for themselves in this game, as a number and in words.</summary>
        public static int ScoreOf(Fighter f)
        {
            switch (R.mode)
            {
                case "last": return f.gone ? 0 : f.lives;
                case "hill": case "range": return f.points;
                case "rack": return f.rung;
                case "flag": return f.points;
                default: return f.tags;
            }
        }
        public static string ScoreWords(Fighter f)
        {
            switch (R.mode)
            {
                case "last": return f.gone ? "out" : f.lives == 1 ? "1 life" : f.lives + " lives";
                case "hill": return f.points + " s";
                case "range": return f.points + " pts";
                case "rack": return f.rung >= Rack.Length ? "done" : (PaintGuns.Cap(GunSpec.All[Rack[Mathf.Clamp(f.rung, 0, Rack.Length - 1)]].name));
                case "tag": return f.team == 1 ? "painter" : "clean";
                case "props": return f.team == 1 ? (f.dry ? "hunter, no paint" : "hunter") : f.gone ? "found" : "hiding";
                case "flag": return f.points == 1 ? "1 capture" : f.points + " captures";
                default: return f.tags == 1 ? "1 tag" : f.tags + " tags";
            }
        }

        // ------------------------------------------------------------------ messages

        static JObject Snapshot()
        {
            var fs = new JArray(); foreach (var f in In) fs.Add(f.ToJson());
            var flags = new JArray(); foreach (var g in Flags) flags.Add(new JArray(g.home.x, g.home.y, g.home.z, g.at.x, g.at.y, g.at.z, g.carrier, g.downAt));
            var crates = new JArray(); foreach (var c in Crates) crates.Add(new JArray(c.x, c.y, c.z));
            var targets = new JArray(); foreach (var kv in Targets) targets.Add(new JArray(kv.Key, kv.Value.x, kv.Value.y, kv.Value.z));
            return new JObject
            {
                ["op"] = "state", ["ph"] = (int)Now, ["r"] = R.ToJson(), ["org"] = Organizer, ["t0"] = StartAt, ["t1"] = EndAt, ["ts"] = SeekAt, ["f"] = fs,
                ["tp"] = new JArray(TeamPoints[0], TeamPoints[1]), ["res"] = Result, ["hill"] = new JArray(Hill.x, Hill.y, Hill.z, HillUntil), ["flags"] = flags,
                ["crates"] = crates, ["targets"] = targets, ["mid"] = new JArray(FieldMid.x, FieldMid.y, FieldMid.z, FieldReach),
            };
        }

        static void Read(JObject h)
        {
            Now = (Phase)Mathf.Clamp((int?)h["ph"] ?? 0, 0, 4);
            R = FightRules.From(h["r"]);
            Organizer = (byte)((int?)h["org"] ?? 0);
            StartAt = (double?)h["t0"] ?? 0; EndAt = (double?)h["t1"] ?? 0; SeekAt = (double?)h["ts"] ?? 0;
            In.Clear();
            if (h["f"] is JArray fs) foreach (var j in fs) { if (In.Count >= 64) break; In.Add(Fighter.From(j)); }
            if (h["tp"] is JArray tp && tp.Count >= 2) { TeamPoints[0] = (int)tp[0]; TeamPoints[1] = (int)tp[1]; }
            Result = (string)h["res"] ?? "";
            if (h["hill"] is JArray hl && hl.Count >= 4) { Hill = new Vector3((float)hl[0], (float)hl[1], (float)hl[2]); HillUntil = (double)hl[3]; }
            if (h["flags"] is JArray fl)
                for (int i = 0; i < 2 && i < fl.Count; i++)
                {
                    var a = (JArray)fl[i];
                    Flags[i].home = new Vector3((float)a[0], (float)a[1], (float)a[2]); Flags[i].at = new Vector3((float)a[3], (float)a[4], (float)a[5]);
                    Flags[i].carrier = (int)a[6]; Flags[i].downAt = (double)a[7];
                }
            Crates.Clear();
            if (h["crates"] is JArray cr) foreach (var c in cr) { if (Crates.Count >= 64) break; var a = (JArray)c; Crates.Add(new Vector3((float)a[0], (float)a[1], (float)a[2])); }
            Targets.Clear();
            if (h["targets"] is JArray tg) foreach (var c in tg) { if (Targets.Count >= 64) break; var a = (JArray)c; Targets[(int)a[0]] = new Vector3((float)a[1], (float)a[2], (float)a[3]); }
            if (h["mid"] is JArray md && md.Count >= 4) { FieldMid = new Vector3((float)md[0], (float)md[1], (float)md[2]); FieldReach = Mathf.Clamp((float)md[3], 10f, 5000f); }
        }

        static string Text(JObject h) => h.ToString(Newtonsoft.Json.Formatting.None);

        /// <summary>Something I ask of the referee (open, join, leave, start...).</summary>
        static void Ask(JObject h)
        {
            var net = NetGame.Instance;
            if (Referee) Asked((byte)MyId, h);
            else net.SendEnvelope(RelayProtocol.HostId, "fight", Text(h));
        }

        /// <summary>The referee tells everyone (its own game first).</summary>
        static void Tell(JObject h)
        {
            Heard((byte)MyId, h, true);
            var net = NetGame.Instance;
            if (net != null && net.InRoom) net.SendEnvelope(NetGame.Everyone, "fight", Text(h));
        }

        static bool _dirty;
        /// <summary>The referee: how things stand has changed (everyone is told at the end of this frame, once).</summary>
        static void Changed() => _dirty = true;

        /// <summary>A "fight" message arrived (GamesHub).</summary>
        public static void OnMessage(byte from, JObject h)
        {
            var net = NetGame.Instance;
            string op = (string)h["op"] ?? "";
            bool fromHost = net != null && from == RelayProtocol.HostId;
            if (op == "state" || op == "tag" || op == "say" || op == "end" || op == "hit")
            {
                if (!fromHost || Referee) return;      // (only the referee says how things stand)
                Heard(from, h, false);
            }
            else if (op == "peep" || op == "prop" || op == "gone") Heard(from, h, false);
            else if (op == "call") { if (Now == Phase.Lobby && Of(from) != null) Called?.Invoke(from); }      // (somebody in the lobby asks the companions in)
            else if (Referee) Asked(from, h);
        }

        /// <summary>Somebody waiting in the lobby has asked the companions in (a companion's own game hears it and joins).</summary>
        public static event System.Action<byte> Called;
        public static void CallCompanions()
        {
            var net = NetGame.Instance;
            if (net != null && net.InRoom && Now == Phase.Lobby && Me != null) net.SendEnvelope(NetGame.Everyone, "fight", Text(new JObject { ["op"] = "call" }));
        }

        /// <summary>Somebody new has arrived: the referee tells them how the fight stands.</summary>
        public static void Greet(byte id)
        {
            var net = NetGame.Instance;
            if (net == null || !net.InRoom || !net.IsHost || Now == Phase.None) return;
            net.SendEnvelope(id, "fight", Text(Snapshot()));
        }

        /// <summary>Somebody left the room.</summary>
        public static void Left(byte id)
        {
            Disguise.Forget(id);
            if (Referee && Of(id) != null) Asked(id, new JObject { ["op"] = "leave" });
        }

        /// <summary>I have just become a guest somewhere (or come back to my own game): no fight here until told of one.</summary>
        public static void Reset()
        {
            bool was = Fighting;
            Now = Phase.None; In.Clear(); Result = "";
            Targets.Clear(); Crates.Clear();
            if (was) Mine.Ended(false);
            Mine.Forget();
        }

        static void Log(string s) => Debug.Log("[Fight] " + s);
    }
}
