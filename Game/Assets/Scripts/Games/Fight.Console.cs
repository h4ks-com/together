using System.Collections.Generic;
using System.Linq;
using Together.Net;
using Together.Player;
using Together.Wear;
using UnityEngine;

namespace Together.Games
{
    /// <summary>The host console's words for paint fights, for the numbers of every paint and confetti gun, and for the
    /// twenty things to wear. Registered with the console's own list, so they are on its guide page and Tab finishes them.</summary>
    static class FightConsole
    {
        static string Short(string gunId) => gunId.Replace("paint_", "").Replace("confetti_", "").Replace("party_", "");

        static string Status()
        {
            if (Fight.Now == Fight.Phase.None) return "No paint fight is open. 'fight open [game] [place]' opens a lobby; 'fight games' and 'fight places' list them.";
            var mode = Fight.ModeNow; string where = Fight.ArenaOf(Fight.R.arena).name;
            string who = Fight.In.Count == 0 ? "nobody" : string.Join(", ", Fight.In.Select(f => f.name));
            if (Fight.Now == Fight.Phase.Lobby) return $"A lobby is open: {mode.name}, {where}, {Fight.R.minutes} minutes. Waiting: {who}. 'fight start' begins it.";
            if (Fight.Now == Fight.Phase.Over) return "The paint fight is over. " + Fight.Result;
            double left = Fight.EndAt - Fight.Clock;
            return $"{mode.name}, {where}, {Mathf.Max(0, (int)left / 60)}:{Mathf.Max(0, (int)left % 60):00} left. " + string.Join("; ", Fight.In.Select(f => f.name + ": " + Fight.ScoreWords(f))) + ".";
        }

        static readonly string[] Rules = { "minutes", "goal", "lives", "guns", "crates", "fly", "powers" };

        [RuntimeInitializeOnLoadMethod]
        static void Commands()
        {
            Console.Register("fight", "fight [open [game] [place] | start | stop | join | leave | companions | set rule value | games | places]",
                "Paint fights. Alone it says how things stand. open: a lobby for a game (see 'fight games') somewhere (see 'fight places'). set: a rule of the open lobby (minutes, goal, lives, guns, crates, fly, powers). companions: asks the companions into the lobby.", c =>
            {
                string what = c.Count > 0 ? c.Arg(0).ToLowerInvariant() : "";
                bool none = Fight.Now == Fight.Phase.None || Fight.Now == Fight.Phase.Over;
                switch (what)
                {
                    case "": case "status": c.Say(Status()); break;
                    case "games": foreach (var m in Fight.Modes) c.Say($"{m.id}: {m.name}. {m.about}"); break;
                    case "places": c.Say(string.Join(", ", Fight.Arenas.Select(a => $"{a.id} ({a.name})")) + "."); break;
                    case "open":
                    {
                        if (!none) { c.Fail("A paint fight is already open: 'fight stop' ends it."); break; }
                        var r = new FightRules();
                        if (c.Count > 1)
                        {
                            string g = c.Arg(1).ToLowerInvariant();
                            var m = Fight.Modes.FirstOrDefault(x => x.id == g) ?? Fight.Modes.FirstOrDefault(x => x.name.ToLowerInvariant().Replace(" ", "").Contains(g));
                            if (m == null) { c.Fail("Which game? " + string.Join(", ", Fight.Modes.Select(x => x.id)) + "."); break; }
                            r.mode = m.id; r.minutes = m.minutes; r.goal = m.goal;
                        }
                        if (c.Count > 2)
                        {
                            string p = c.Arg(2).ToLowerInvariant();
                            var a = Fight.Arenas.FirstOrDefault(x => x.id == p) ?? Fight.Arenas.FirstOrDefault(x => x.name.ToLowerInvariant().Replace(" ", "").Contains(p));
                            if (a == null) { c.Fail("Where? " + string.Join(", ", Fight.Arenas.Select(x => x.id)) + "."); break; }
                            r.arena = a.id;
                        }
                        Fight.Open(r);
                        c.Say($"A lobby is open for {Fight.ModeOf(r.mode).name}, {Fight.ArenaOf(r.arena).name}. Everyone can join with {Controls.Name("fight")}. 'fight start' begins it.");
                        break;
                    }
                    case "start":
                        if (Fight.Now != Fight.Phase.Lobby) { c.Fail(none ? "No lobby is open: 'fight open' first." : "It has already begun."); break; }
                        if (Fight.In.Count < Fight.ModeNow.least) { c.Fail($"{Fight.ModeNow.name} needs {Fight.ModeNow.least} or more; {Fight.In.Count} so far."); break; }
                        Fight.Start(); c.Say("It begins after the count.");
                        break;
                    case "stop": case "end": case "close":
                        if (none) { c.Fail("No paint fight is open."); break; }
                        Fight.Stop(); c.Say("Stopped.");
                        break;
                    case "join": if (Fight.Now != Fight.Phase.Lobby) c.Fail("No lobby is open."); else { Fight.Join(); c.Say("You are in the lobby."); } break;
                    case "leave": if (Fight.Me == null) c.Fail("You aren't in it."); else { Fight.Leave(); c.Say("You left it."); } break;
                    case "companions": case "bots":
                        if (Fight.Now != Fight.Phase.Lobby || Fight.Me == null) c.Fail("Be in an open lobby first.");
                        else { Fight.CallCompanions(); c.Say("Asked: any companion in the house joins the lobby."); }
                        break;
                    case "set": case "rule":
                    {
                        if (Fight.Now != Fight.Phase.Lobby) { c.Fail("Rules are set while the lobby is open."); break; }
                        if (c.Count < 3) { c.Fail("fight set " + string.Join("|", Rules) + " value"); break; }
                        var r = Fight.R.Copy(); string v = c.Arg(2).ToLowerInvariant(); bool on = v == "on" || v == "yes" || v == "true" || v == "1" || v == "allowed";
                        switch (c.Arg(1).ToLowerInvariant())
                        {
                            case "minutes": if (c.Int(2, out int mi)) r.minutes = mi; break;
                            case "goal": if (c.Int(2, out int go)) r.goal = go; break;
                            case "lives": if (c.Int(2, out int li)) r.lives = li; break;
                            case "guns": { var gs = Fight.GunSets.FirstOrDefault(x => x.id == v); if (gs == null) { c.Fail("Which guns? " + string.Join(", ", Fight.GunSets.Select(x => x.id)) + "."); return; } r.guns = gs.id; break; }
                            case "crates": r.crates = on; break;
                            case "fly": case "flying": r.fly = on; break;
                            case "powers": r.powers = on; break;
                            default: c.Fail("Which rule? " + string.Join(", ", Rules) + "."); return;
                        }
                        Fight.SetRules(r);
                        c.Say($"Set. {Fight.ModeOf(r.mode).name}: {r.minutes} minutes, goal {r.goal}, lives {r.lives}, guns {r.guns}, crates {(r.crates ? "on" : "off")}, flying {(r.fly ? "on" : "off")}, worn powers {(r.powers ? "on" : "off")}.");
                        break;
                    }
                    default: c.Fail("fight open|start|stop|join|leave|companions|set|games|places"); break;
                }
            }, Console.Where.Host, (a, t) =>
                a == 0 ? new[] { "open", "start", "stop", "join", "leave", "companions", "set", "games", "places" }
                : a == 1 ? (IEnumerable<string>)Fight.Modes.Select(m => m.id).Concat(Rules)
                : a == 2 ? Fight.Arenas.Select(x => x.id).Concat(Fight.GunSets.Select(x => x.id)) : null).In("Paint fights");

            Console.Var("fight.count", () => Fight.CountFor, v => Fight.CountFor = v, "Seconds counted down before a paint fight begins.", false, 0f, 60f);
            Console.Var("fight.hide", () => Fight.HideFor, v => Fight.HideFor = v, "Prop hunt: seconds the hiders have before the hunters can see.", false, 0f, 600f);
            Console.Var("fight.over", () => Fight.OverFor, v => Fight.OverFor = v, "Seconds the result stays up before everyone is put back.", false, 0f, 120f);
            Console.Var("fight.out", () => Fight.OutFor, v => Fight.OutFor = v, "Seconds somebody tagged is out before coming back.", false, 0f, 60f);
            Console.Var("fight.safe", () => Fight.SafeFor, v => Fight.SafeFor = v, "Seconds paint does nothing to somebody who has just come back.", false, 0f, 30f);
            Console.Var("fight.hill", () => Fight.HillFor, v => Fight.HillFor = v, "Hold the hill: seconds before the hill moves.", false, 5f, 600f);

            // every gun's numbers, the same in everyone's game (each game flies its own copy of every ball of paint)
            foreach (var g0 in GunSpec.All.Values)
            {
                var g = g0; string n = "gun." + Short(g.id) + ".";
                Console.Var(n + "shots", () => g.shots, v => g.shots = Mathf.RoundToInt(v), $"How many shots a full {g.name} holds.", true, 1f, 1000f);
                Console.Var(n + "rate", () => g.rate, v => g.rate = v, $"Shots a second from the {g.name}.", true, 0.1f, 60f);
                Console.Var(n + "speed", () => g.speed, v => g.speed = v, $"How fast the {g.name}'s shot leaves it, in meters a second.", true, 1f, 2000f);
                Console.Var(n + "spread", () => g.spread, v => g.spread = v, $"How wide the {g.name} scatters from the hip, in degrees.", true, 0f, 45f);
                Console.Var(n + "drop", () => g.drop, v => g.drop = v, $"How much the {g.name}'s shot falls as it flies (1 is the world's own pull).", true, 0f, 4f);
                Console.Var(n + "reload", () => g.reload, v => g.reload = v, $"Seconds to load the {g.name} again.", true, 0.1f, 30f);
                Console.Var(n + "splat", () => g.splat, v => g.splat = v, $"How big a splash the {g.name} leaves, in meters.", true, 0.01f, 3f);
            }

            Console.Register("wearable", "wearable who thing|all", "Puts one of the twenty things to wear at somebody's feet (all: every one of them). Alone it lists them.", c =>
            {
                if (c.Count == 0) { foreach (var k in Wearables.All) c.Say($"{k.name} ({k.place}): {k.about}"); return; }
                if (!c.Need(2)) return;
                var who = c.Who(0); if (who.Count == 0) return;
                string words = c.Rest(1).Trim();
                var kinds = words.ToLowerInvariant() == "all" ? Wearables.All.ToList() : new List<Wearables.Kind> { Wearables.Named(words) };
                if (kinds[0] == null) { c.Fail("Which? " + string.Join(", ", Wearables.All.Select(k => k.name)) + "."); return; }
                int made = 0;
                foreach (byte id in who) foreach (var k in kinds) if (Wearables.Give(id, k.id) != null) made++;
                c.Say(made == 0 ? "None could be made (its model is missing)." : kinds.Count == 1 ? $"{kinds[0].name}: put at the feet of {who.Count} {(who.Count == 1 ? "person" : "people")}." : $"{made} things to wear put down.");
            }, Console.Where.Host, (a, t) => a == 1 ? Wearables.All.Select(k => k.name).Concat(new[] { "all" }) : null).Also("wearables").In("Money and things");
        }
    }
}
