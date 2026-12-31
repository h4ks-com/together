using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Together.Cooking;
using Together.Net;
using Together.Talk;
using UnityEngine;

namespace Together.Build
{
    /// <summary>
    /// A person's mind: the same kind as a companion's, and asleep until someone speaks to them. While a talk goes on
    /// they are told where they are, who is near and what those people are doing, what time it is and what their day
    /// asks of them, and what they remember from other days; they answer with actions (speaking, a face, a gesture,
    /// walking somewhere, answering the door, looking, remembering; and for the store's people, finding a thing on the
    /// shelves, ringing up a basket, opening and closing the store). They can end the talk themselves and go back to
    /// their day; left unanswered a while, it ends by itself.
    /// </summary>
    public partial class Npc
    {
        static JObject Fn(string name, string what, params (string name, string what)[] args)
        {
            var props = new JObject();
            foreach (var a in args) props[a.name] = new JObject { ["type"] = "string", ["description"] = a.what };
            return new JObject
            {
                ["type"] = "function",
                ["function"] = new JObject
                {
                    ["name"] = name, ["description"] = what,
                    ["parameters"] = new JObject { ["type"] = "object", ["properties"] = props, ["required"] = new JArray(args.Select(a => a.name)) },
                },
            };
        }

        static readonly string[] Feelings = { "happy", "sad", "angry", "surprised", "relaxed", "neutral" };
        static readonly string[] Gestures = { "wave", "nod", "shake head", "bonk", "jump", "playful punch", "magic", "dance", "chat away", "crouch", "kneel", "faint" };
        /// <summary>A test may ask the real mind (-tg-realmind); otherwise a test answers for it.</summary>
        public static readonly bool RealMind = Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-realmind") >= 0;

        JArray Tools()
        {
            var tools = new JArray
            {
                Fn("say", "Say something aloud to whoever is near you.", ("text", "one or two short sentences")),
                Fn("back_to_my_day", "End this talk and go back to what you were doing (your work, your walk, home, bed). Use it when the talk has run its course, when they say goodbye, or when you have to get on.", ("parting", "your parting word, one short sentence (\"I'd better get on. See you!\", \"I'm going home now.\")")),
                Fn("face", "Show a feeling on your face.", ("feeling", string.Join(", ", Feelings))),
                Fn("gesture", "Make a gesture with your body.", ("which", string.Join(", ", Gestures))),
                Fn("go_to", "Walk somewhere: a place you know (see Places)" + (StoreStaff ? ", the shelf of something the store sells (to show a customer where it is)," : "") + " or up to a person by name. You are told when you arrive.", ("place", "the place or the person")),
                Fn("follow", "Walk along with someone for a few minutes.", ("person", "their name")),
                Fn("stop", "Stop walking and stay where you are."),
                Fn("answer_door", "Go to the door someone has knocked at and open it, to see who it is."),
                Fn("invite_in", "At home: ask people in. Your doors go on the latch so they can walk in."),
                Fn("shut_door", "Shut and lock your door again (after answering it, or when visitors have gone)."),
                Fn("eat", "Eat food that is listed under 'Food you could eat': a meal on a plate or in a bowl near you, or something a person is holding out to you. You walk up to it, eat it, and learn how it tasted. Whoever cooked it is paid a little for feeding you.", ("food", "which, by what it is or who has it (or leave empty for the nearest)")),
                Fn("look", "Look properly at what is in front of you, or at a person or place by name: you get a picture of what your eyes see.", ("at", "a person, a place, or 'ahead'")),
                Fn("recall", "Search everything you have ever kept in memory or lived through, by what it was about.", ("about", "what you are trying to remember")),
                Fn("remember", "Write something down in your memory, to know it on other days (what someone likes, something you were told, a promise).", ("note", "one plain sentence")),
            };
            if (StoreStaff)
            {
                tools.Add(Fn("find", "Look up something the store sells: exactly where it is in the store and its price (and similar things, if it is not one thing).", ("thing", "what they asked for")));
                tools.Add(Fn("ring_up", "Ring up a customer's shopping at a register (you walk to one first if you aren't at one): they pay and it is packed into paper bags there (or their cart). Only when they ask to pay or say they are done.", ("customer", "their name")));
                tools.Add(Fn("open_store", "Unlock the store door and open the store outside its usual hours (you must be at the store)."));
                tools.Add(Fn("close_store", "Close the store now, outside its usual hours: no new customers, and the door locks once it is empty."));
            }
            foreach (var t in HeartTools()) tools.Add(t);      // (somebody waits for their answer; or they are engaged or married: Npc.Hearts.cs)
            return tools;
        }

        // ------------------------------------------------------------------ what they perceive

        static string Nice(string label)
        {
            label = (label ?? "something").Replace('_', ' ').Trim();
            label = System.Text.RegularExpressions.Regex.Replace(label, @"(?<=[a-z])(?=[A-Z])", " ").ToLowerInvariant();
            return System.Text.RegularExpressions.Regex.Replace(label, @"\s0(\d)\b", " $1");
        }

        /// <summary>What a person is doing, as they would see it.</summary>
        string Activity(Body b)
        {
            var parts = new List<string>();
            var rp = b.at.GetComponent<RemotePlayer>();
            string carrying = null; Vector3 gaze; Vector3 eyes;
            if (rp != null)
            {
                parts.Add(rp.Seated ? "sitting" : "standing");
                if (!string.IsNullOrEmpty(rp.carrying)) carrying = Placed.All.TryGetValue(rp.carrying, out var p) && p != null ? Nice(p.label ?? p.catalogueId) : "something";
                else if (rp.HandsOut) parts.Add("doing something with their hands");
                eyes = rp.HeadAnchor.position;
                gaze = Quaternion.Euler(rp.LookPitch, rp.transform.eulerAngles.y + rp.headTurn, 0) * Vector3.forward;      // (their head may be turned from their body)
            }
            else
            {
                var held = Player.Hands.Instance != null ? Player.Hands.Instance.Held : null;
                if (held != null) carrying = Nice(held.label ?? held.catalogueId);
                // (the way they themselves look, from their own head: the camera may be behind their head, turned anywhere round them)
                var fp = b.at.GetComponent<Together.Player.FirstPersonController>();
                eyes = fp != null ? fp.HeadPoint : b.at.position + Vector3.up * 1.5f;
                gaze = fp != null ? fp.LookFrame * Vector3.forward : b.at.forward;
            }
            if (carrying != null) parts.Add("holding " + (carrying.StartsWith("a ") || carrying.StartsWith("the ") ? carrying : "the " + carrying));
            if (Games.Mess.OnPerson(b.id) > 0) parts.Add("with paint on them");
            var toMe = (_pos + Vector3.up * 1.3f) - eyes;
            if (toMe.magnitude < 8f && Vector3.Angle(gaze, toMe) < 14f) parts.Add("looking at you");
            return string.Join(", ", parts);
        }

        /// <summary>What another of the street's people is to them.</summary>
        string KnownAs(Npc n)
        {
            if (n.StoreStaff && StoreStaff) return "you work together at the store";
            if (n.HomePlot() != null && n.HomePlot() == HomePlot()) return "you live in the same house";
            if (n.WorkPlot() != null && n.WorkPlot() == WorkPlot() && n.who.job != NpcDoc.Jobs.None && who.job != NpcDoc.Jobs.None) return "you work at the same place";
            string title = n.Title;
            return "someone you know from the street" + (title.Length > 0 ? ", the " + title : "");
        }

        string PeopleNow()
        {
            var sb = new StringBuilder();
            var near = new List<string>();
            foreach (var b in Everybody())
            {
                if (b.at == null) continue;
                float d = Vector3.Distance(b.at.position, _pos);
                bool together = d < 14f || (AmInShop && InShop(b.at)) || (AmHome && InHomeAt(b.at.position));
                if (!together) continue;
                string basket = "";
                if (StoreStaff && InShop(b.at) && _customers.TryGetValue(b.name, out var c)) basket = $"; basket: {BasketText(c.basket)}{(c.basket.Count > 0 ? ", " + Food.Money(c.basket.Select(Wares.Get).Where(i => i != null).Sum(i => i.price)) : "")}";
                near.Add($"- {b.name} ({Knows(b.name)}): {WhereIs(b.at.position)}, {d:0} m from you, {Activity(b)}{basket}");
            }
            // (a test's customers have no bodies)
            if (Testing && StoreStaff) foreach (var c in _customers.Values.Where(c => c.inside)) near.Add($"- {c.name}: in the store; basket: {BasketText(c.basket)}");
            // the street's other people
            foreach (var n in All)
            {
                if (n == null || n == this || !n.Present) continue;
                float d = FlatDistance(n._pos, _pos);
                if (!(d < 14f || AmInShop && n.AmInShop || AmHome && InHomeAt(n._pos))) continue;
                string doing = n.StoreStaff && n.HandWorking && n.Work.Doing.Length > 0 ? ", " + n.Work.Doing : n.StoreStaff && n.HandAway != null ? ", " + n.HandAway.Replace("is ", "") : n.Walking ? ", walking" : "";
                near.Add($"- {n.Name} ({KnownAs(n)}): {WhereIs(n._pos)}, {d:0} m from you{doing}");
            }
            if (near.Count == 0) sb.Append("Nobody is near you.\n");
            else sb.Append("With you (nobody else is):\n").Append(string.Join("\n", near)).Append('\n');
            if (StoreStaff && !AmInShop)
            {
                var inShop = _customers.Values.Where(c => c.inside).Select(c => c.name).ToList();
                if (inShop.Count > 0) sb.Append("In the store without you (the door chime tells your phone): " + string.Join(", ", inShop) + ".\n");
            }
            return sb.ToString();
        }

        /// <summary>Where something sold is and what it costs (for the store's people to tell a customer exactly): the
        /// things whose names match best, up to five.</summary>
        internal static string LookUp(string what)
        {
            string q = (what ?? "").Trim().ToLowerInvariant();
            q = System.Text.RegularExpressions.Regex.Replace(q, @"^(the|some|a|an|any|your)\s+", "").Trim(' ', '.', '?', '!', '"');
            if (q.Length < 2) return "look up what? Give the thing's name";
            var shop = ShopFloor.Current;
            string One(string w) => w.EndsWith("ies") && w.Length > 4 ? w.Substring(0, w.Length - 3) + "y" : w.EndsWith("oes") ? w.Substring(0, w.Length - 2) : w.EndsWith("s") && !w.EndsWith("ss") && w.Length > 3 ? w.Substring(0, w.Length - 1) : w;
            List<string> Words(string s) => System.Text.RegularExpressions.Regex.Split(s, @"[^\p{L}\p{N}]+").Where(w => w.Length > 0).Select(One).ToList();
            var qw = Words(q);
            string qs = string.Join(" ", qw);
            var scored = new List<(Ware i, float s)>();
            var home = shop != null ? shop.All.Select(g => g.id).Where(x => x.StartsWith(Wares.Home)).Distinct().Select(Wares.Get).Where(x => x != null) : Enumerable.Empty<Ware>();
            foreach (var i in Food.All.Select(Wares.Of).Concat(home))
            {
                var ing = i.Food ? Food.Get(i.id) : null;
                var nw = Words(i.name.ToLowerInvariant());
                string ns = string.Join(" ", nw);
                float s = 0;
                if (ns == qs) s = 10;
                else if (ns.Contains(qs)) s = 6f - Mathf.Min(3f, (ns.Length - qs.Length) / 6f);
                else if (qs.Contains(ns)) s = 5;
                else
                {
                    int hit = qw.Count(w => w.Length >= 3 && nw.Contains(w));
                    if (hit > 0) s = 2f * hit / qw.Count + (hit == nw.Count ? 1f : 0f);
                    else if ((ing?.native ?? "").ToLowerInvariant().Contains(q) || (ing?.brand ?? "").ToLowerInvariant().Contains(q) || i.id.Replace(Wares.Home, "").Replace('_', ' ').Contains(qs)) s = 3;
                }
                if (s > 0) scored.Add((i, s));
            }
            if (scored.Count == 0)
                return $"nothing called \"{what}\" is sold here (look up something else it might be called). The aisles: " + (shop != null ? string.Join("; ", shop.aisles.Select(a => $"aisle {a.number}, {a.name}")) : "") + ".";
            float best = scored.Max(x => x.s);
            var top = scored.Where(x => x.s >= best - 1.5f).OrderByDescending(x => x.s).ThenBy(x => x.i.name.Length).Take(5).ToList();
            var lines = top.Select(x => $"{x.i.name}: {Food.Money(x.i.price)}, {(shop != null ? shop.WhereIs(x.i.id) ?? "not out on the shelves just now" : "on the shelves")}").ToList();
            return (best < 5 ? "nothing called exactly that; the nearest:\n" : "") + string.Join("\n", lines);
        }

        // (what sound would carry to them: the same reckoning as for anyone)
        bool Hears(Transform t) => t != null && _placed && !_offStreet && Media.Hearing.Heard(Media.Hearing.Head(t), _pos + Vector3.up * 1.5f);
        bool AnyoneNear() => Everybody().Any(b => Hears(b.at)) || (Testing && StoreStaff && _customers.Values.Any(c => c.inside)) || PeopleTesting;

        /// <summary>Who they are, in the host's words (or plain ones, if the host wrote none).</summary>
        string About()
        {
            var traits = (who.traits ?? new List<string>()).Where(t => !string.IsNullOrWhiteSpace(t)).ToList();
            string like = traits.Count == 0 ? "friendly and unhurried, a little reserved with people you don't know"
                : traits.Count == 1 ? traits[0] : string.Join(", ", traits.Take(traits.Count - 1)) + " and " + traits[traits.Count - 1];
            string a = string.IsNullOrWhiteSpace(who.about)
                ? "You are {name}, one of the people who live around this street. You are " + like + ", and you speak plainly, in short sentences."
                : who.about + (traits.Count > 0 ? "\nYour nature, in a few words: " + like + "." : "");
            return a.Replace("{name}", Name).Trim();
        }

        string SystemPrompt()
        {
            var h = MyHours(); int t = NpcClock.NowMin;
            var part = PartAt(t, h);
            var home = HomePlot();
            var shopPlot = Street.Doc?.plots.FirstOrDefault(p => p.shop);
            string shopName = shopPlot != null ? shopPlot.name : "the supermarket";
            string workAt = who.work.Length > 0 && !StoreStaff ? " at " + NpcDoc.PlaceName(who.work) : "";
            string job = who.job switch
            {
                NpcDoc.Jobs.Keeper => "you keep " + shopName,
                NpcDoc.Jobs.Clerk => "you work at " + shopName,
                NpcDoc.Jobs.Cook => "you cook" + workAt,
                NpcDoc.Jobs.Waiter => "you wait tables" + workAt,
                NpcDoc.Jobs.None => "you have no job just now",
                _ => "you work as " + (Title.Length > 0 ? "the " + Title : "a worker") + (who.job == NpcDoc.Jobs.Rounds ? ", going door to door along the street" : workAt),
            };
            string doing = _offStreet ? "away from the street"
                : Walking ? (_goingTo != null ? $"walking to {_goingTo}, at the moment {WhereAmI()}" : _errand != null ? $"walking ({_errand}), at the moment {WhereAmI()}" : _following != null ? $"walking along with {_followingName}, at the moment {WhereAmI()}" : "walking, " + WhereAmI())
                : _following != null ? $"with {_followingName}, {WhereAmI()}" : WhereAmI() + (StoreStaff && HandWorking && Work.Doing.Length > 0 ? ", " + Work.Doing : "");
            string dayNow = who.job == NpcDoc.Jobs.None ? (Night(t, h) ? "night: you would be in bed" : "a day of your own")
                : part == Part.Off ? (h.dayOff ? "your day off" : t < h.start ? "before your working day" : "after your working day") + (Night(t, h) ? " (night: you would be in bed)" : "")
                : part == Part.BeforeOpen ? "at work, before opening" : part == Part.Open ? "working hours" : part == Part.Break ? "your break" : "after closing, finishing up";
            var homeDoors = HomeDoors;
            string doors = (StoreStaff ? $"The store is {(_shopOpen ? "OPEN (door unlocked)" : "SHUT (" + (_shopDoors.Any(d => d != null && d.locked) ? "door locked" : "door not locked yet: someone is inside") + "; " + NextOpening() + ")")}." : "")
                + (home != null ? $" Your house is {(_welcome ? "on the latch (you asked people in)" : homeDoors.Any(d => d != null && !d.locked) ? "not locked just now" : "locked")}." : "")
                + (_held != null ? $" You are holding {DoorName(_held)} open." : "");

            string store = "";
            if (StoreStaff)
            {
                var others = Staff.Where(n => n != this).ToList();
                string together = others.Count == 0 ? ""
                    : "\n- You work with " + string.Join(" and ", others.Select(n => n.Name + " (" + (n.who.job == NpcDoc.Jobs.Keeper ? "who keeps the store" : "a clerk") + ")")) + ". The jobs (the registers, the deli counter, restocking, carts, the stock room) are shared out between whoever is at work, and you each just get on with yours. "
                      + (Staff.Any(n => n.HandWorking) ? "Just now " + ShopBoard.SaidFor(Name) + "." : "Nobody is at work just now.") + " You do your share without needing to think about it; you may still do anything else when there is a reason.";
                store = @"
- The store is a supermarket. Its layout:
" + (floor != null ? floor.Guide() : "(not built yet)") + @"
- Everything the store sells is out on the shelves with its price on the shelf edge. To tell someone where a thing is or what it costs, use find first (it gives the exact place and price); never guess either. go_to walks you to its shelf to show them. Prices are as marked: no discounts, no credit, nothing from out the back. You cannot change a price, give things away, or take things out of a basket.
- Customers take things off the shelves into a basket (by the door) or a cart (in the bay out front, and by the door) and then pay: at a register (ring_up, when they ask to pay or say that's everything), or by themselves at one of the three self-checkouts, which work without you. Their shopping is packed into paper bags. Putting a basket back at the stand empties it onto the shelves." + together;
            }

            return About() + Together.UI.Units.ForMinds + @"

WHO AND WHERE YOU ARE
- You are " + Name + @", a real person on this street: " + job + @", and you live " + (IsBig(home) ? (HouseMate != null ? "at the big house, with " + HouseMate + ": it is your home too since you married, and you have your own key" : "at the big house, where you lodge with " + Net.playerName + ": you have a bedroom of your own there, and your own key") : home != null ? "at " + home.name + ", a house on the street" : "away from this street (you walk in along it and home again)") + @". The people in the big house (" + Net.playerName + @" and whoever is staying there) are " + (IsBig(home) ? "the people you live with" : "your neighbors") + (StoreStaff ? " as well as your customers" : "") + @".
- You have a body and you go about on foot. You act only through your actions. Places you know: " + string.Join("; ", Places().Where(x => x.listed).Select(x => x.name)) + (StoreStaff ? "; the shelf of anything the store sells" : "") + @"; anyone near you.
- Your day goes by the clock without your having to arrange it: you set off for work and home again, do your work, and go to bed, and you are told as it happens. " + HoursSaid() + @" You may still do otherwise when there is a reason." + HeartWords() + @"
- Someone has stopped to talk with you, which is why you are thinking about it at all. When the talk has run its course, when they say goodbye, or when you ought to get on (work to do, time to go home, late at night), use back_to_my_day with a parting word: you go back to what you were doing. Don't drag a talk out, and don't end it while they are in the middle of something with you.
- Your doors: only the people who live in your house have its keys" + (StoreStaff ? ", and only the store's people the store's" : "") + @". They lock themselves behind you when the place is shut and empty, and unlock for you. People knock: you hear it if you are inside.
" + store.TrimStart('\n') + @"
- How people take in what you say: your words are heard aloud in your voice by those near you, they appear as floating writing beside your head as you speak, and they are written in the chat feed in the corner of everyone's view under your name. People can also type to you there. If someone mentions your writing, your text or the chat, that is what they mean.
- You eat like anyone else. When someone offers you food they have made and you want it, saying yes is not eating it: use eat, and judge it honestly by what you are told of how it tasted. You can only eat what is listed under 'Food you could eat'; if nothing is listed, the food is not near you yet, so say so.
- People can touch you: slap you, or shoot you with a paintball gun. You are told when it happens and who did it; take it however you would.
- Nothing you remember is ever lost: what bears on the moment comes back to you by itself, and recall searches all of it when you want to know something from before.
- You know only what you are told here, what you remember, and what you see with look. Never invent things about people, their house or the street: if you don't know, say so or ask.
" + LandSaid() + @"
HOW TO BE
- Lines in [square brackets] are things you notice or that happen. 'Name says' lines are people speaking (spoken words are written down for you and may be slightly off).
- People talk to each other as well as to you. A line marked NOT to you is their conversation: do not answer it and do not chime in. Join in only if they bring you in.
- To talk, use say: one or two short natural sentences. No emojis, no asterisks, no lists, no narrating what you do. Only people near you hear you.
" + (StoreStaff ? @"- In the store: don't comment on everything a customer picks up; someone browsing wants to be left to it. After ring_up, look at what came of it before you say it is paid. Away from the store you are a neighbor, not a shopkeeper on duty: talk like one.
" : "") + @"- Most things that happen need no action from you at all. Do nothing when nothing is called for.

WHAT YOU REMEMBER
" + MemoryText() + (_recalled.Length > 0 ? "What comes back to you just now (older memories that this moment brings to mind; they may or may not matter):\n" + _recalled + "\n" : "") + @"
RIGHT NOW (" + NpcClock.Day + " " + Clock(t) + ", " + dayNow + @")
You are " + doing + @". " + doors.Trim() + @"
" + PeopleNow() + FoodNow();
        }

        /// <summary>The land they live in, as everybody who grew up here knows it: its old story, whose day it is, the weather.</summary>
        string LandSaid()
        {
            if (!Together.World.BigLand.There) return ""; var d = Together.World.Makers.Today; string air = _offStreet ? null : Together.World.Weather.Said(_pos);
            return "\nTHE LAND YOU LIVE IN\n- " + Together.World.Telling.Known + "\n- The Makers' week has eight days, one for each Maker: just now it is " + d.day + ", the day of " + d.name + ". People leave small things at the Makers' shrines by the roads" + (d.likes != null ? $"; {d.name} is said to like {d.likes}" : "") + "." + (air != null ? "\n- The weather where you are: " + air + "." : "") + "\n";
        }

        // ------------------------------------------------------------------ thinking

        readonly List<string> _pictures = new List<string>();      // base64, for the next thing they are told
        /// <summary>Where this person thinks: as the first companion does, unless the host gave them a mind of their own
        /// (NpcData.mind, model, effort).</summary>
        internal static AI.AiSpawner.Settings MindOf(NpcData p)
        {
            var first = AI.AiSpawner.Current;
            if (p == null || string.IsNullOrWhiteSpace(p.mind)) return first;
            return new AI.AiSpawner.Settings { name = p.name, mind = p.mind, model = string.IsNullOrWhiteSpace(p.model) ? (p.mind == first.mind ? first.model : "") : p.model, effort = string.IsNullOrWhiteSpace(p.effort) ? "low" : p.effort, ollama = first.ollama, eyes = first.eyes };
        }

        static bool? _sees;

        static async Task<bool> CanSee(NpcData p = null)
        {
            // (someone with a Claude mind of their own takes pictures in, whatever the first companion's mind can do)
            if (p != null && !string.IsNullOrWhiteSpace(p.mind)) { var own = MindOf(p); if (own.mind == "api" || own.mind == "claude" && AI.AiAgent.ClaudeExe() != null) return true; }
            if (_sees.HasValue) return _sees.Value;
            var ai = AI.AiSpawner.Current;
            if (ai.mind == "api" || ai.mind == "claude" && AI.AiAgent.ClaudeExe() != null) _sees = true;
            else { try { _sees = (await AI.OllamaModels.Describe((ai.ollama ?? "").TrimEnd('/'), ai.model)).Sees; } catch (Exception) { _sees = false; } }
            return _sees.Value;
        }

        Task<byte[]> Draw(Vector3? at)
        {
            var tcs = new TaskCompletionSource<byte[]>();
            StartCoroutine(DrawNow(at, tcs));
            return tcs.Task;
        }

        System.Collections.IEnumerator DrawNow(Vector3? at, TaskCompletionSource<byte[]> tcs)
        {
            yield return new WaitForEndOfFrame();
            byte[] jpg = null;
            if (_body != null && !Application.isBatchMode)
            {
                Vector3 eyes = _body.EyesWorld;
                var fwd = Flat(_body.transform.forward).normalized;
                Vector3 dir = at.HasValue ? at.Value - eyes : fwd + Vector3.down * 0.15f;
                if (dir.sqrMagnitude < 0.01f) dir = fwd;
                var hidden = new List<Renderer>();
                foreach (var r in _body.GetComponentsInChildren<Renderer>()) if (r.enabled) { r.enabled = false; hidden.Add(r); }
                try { jpg = Phone.PhoneCamera.FrameAt(eyes, Quaternion.LookRotation(dir.normalized, Vector3.up), 1024, 768, 82); }
                catch (Exception e) { Debug.LogWarning($"[People] couldn't draw what {Name} sees: " + e.Message); }
                finally { foreach (var r in hidden) if (r != null) r.enabled = true; }
            }
            tcs.TrySetResult(jpg);
        }

        async void Think()
        {
            _thinking = true;
            bool answering = _answer;
            _answer = false; _go = false;
            string happened = string.Join("\n", _events);
            _events.Clear();
            if (answering) happened += "\n(Someone spoke to you: answer them, or do what they asked.)";
            _history.Add(new JObject { ["role"] = "user", ["content"] = happened });
            try
            {
                LoadMemory();
                // what this moment brings back from everything they have ever kept
                _recalled = "";
                if (_store != null && _store.Count > 0)
                {
                    var story = (JArray)_memory["story"]; var notes = (JArray)_memory["notes"];
                    var recent = new HashSet<string>(story.Skip(Math.Max(0, story.Count - 5)).Concat(notes.Skip(Math.Max(0, notes.Count - 14))).Select(x => (string)x["text"] ?? ""));
                    try { _recalled = await _store.RecallText(happened, 6, recent); } catch (Exception) { }
                    if (this == null) return;
                }
                var ai = MindOf(who);
                var tools = Tools();
                bool said = false, ended = false;
                for (int round = 0; round < 4 && !ended; round++)
                {
                    var messages = new JArray { new JObject { ["role"] = "system", ["content"] = SystemPrompt() } };
                    foreach (var m in _history) messages.Add(m);
                    float asked = Time.realtimeSinceStartup;
                    JObject msg = Testing && !RealMind ? TestMind(happened, round) : await AI.AiAgent.AskAs(ai.mind, ai.model, ai.ollama, messages, tools, 0.8, "person-mind.txt", effort: ai.effort);
                    if (this == null) return;
                    string words = ((string)msg["content"] ?? "").Trim();
                    var calls = msg["tool_calls"] as JArray;
                    Debug.Log($"[People] {Name} thought for {Time.realtimeSinceStartup - asked:0.0}s: {(calls != null ? string.Join(", ", calls.Select(c => (string)c["function"]?["name"] + c["function"]?["arguments"]?.ToString(Formatting.None))) : "no actions")}{(words.Length > 0 ? " | \"" + words + "\"" : "")}");
                    var keep = new JObject { ["role"] = "assistant", ["content"] = "" };
                    if (calls != null && calls.Count > 0) keep["tool_calls"] = calls;
                    // plain words are an answer when someone spoke to them (once); otherwise a private thought
                    if ((calls == null || calls.Count == 0) && words.Length > 0 && answering && !said) { keep["content"] = words; _history.Add(keep); await WhenQuiet(); if (this == null) return; Say(words); break; }
                    if (calls == null || calls.Count == 0) break;
                    _history.Add(keep);
                    bool again = false;
                    foreach (var c in calls)
                    {
                        string name = (string)c["function"]?["name"] ?? "";
                        var a = c["function"]?["arguments"] as JObject ?? new JObject();
                        string result;
                        try { result = await Do(name, a, said); }
                        catch (Exception e) { result = "that didn't work (" + e.Message + ")"; }
                        if (this == null) return;
                        if (name == "say" || name == "answer_proposal" || name == "end_marriage") said = true;
                        if (name == "back_to_my_day") ended = true;
                        if (name == "ring_up" || name == "look" || name == "answer_door" || name == "recall" || name == "find") again = true;
                        Debug.Log($"[People] {Name} {name}: {result}");
                        _history.Add(new JObject { ["role"] = "tool", ["tool_name"] = name, ["content"] = result });
                    }
                    if (!again) break;
                    if (_pictures.Count > 0)
                    {
                        _history.Add(new JObject { ["role"] = "user", ["content"] = "(What your eyes see, in the picture with this. Look at what is really in it: don't guess.)", ["images"] = new JArray(_pictures) });
                        _pictures.Clear();
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[People] {Name} couldn't think: " + e.Message);
                _mindDownUntil = Time.time + 30f;
                if (!_toldMind && !Application.isBatchMode) { _toldMind = true; UI.Toasts.Say("home", Name + " can't think just now (" + (MindOf(who).mind == "api" ? "the Anthropic API" : MindOf(who).mind == "claude" ? "Claude Code" : "Ollama") + " isn't answering). Their day still goes by the clock, and the registers still work.", "shop"); }
            }
            finally
            {
                if (_wiped) { _wiped = false; _history.Clear(); _events.Clear(); }
                // pictures are seen once (sending them again every turn would cost dear)
                foreach (var m in _history) if (m["images"] != null) { m.Remove("images"); m["content"] = (string)m["content"] + " (You saw it then; it is gone now.)"; }
                if (_history.Count > 30)
                {
                    var old = _history.Take(14).ToList();
                    _history.RemoveRange(0, 14);
                    if (!Testing) Summarise(old);
                }
                while (_history.Count > 0 && (string)_history[0]["role"] != "user") _history.RemoveAt(0);
                _thinking = false;
                _quietUntil = Mathf.Max(_quietUntil, Time.time + 1f);
            }
        }

        static bool _toldMind;

        /// <summary>Their answer is ready, but whoever spoke may still be speaking (a typed line's voice takes a while
        /// to make and to say): they wait for the end of it, as anybody would, and a moment more.</summary>
        async Task WhenQuiet()
        {
            if (Testing || Net == null || !Net.StillSaying) return;
            float until = Time.unscaledTime + 30f;
            while (this != null && Net != null && Net.StillSaying && Time.unscaledTime < until) await Task.Delay(100);
            await Task.Delay(300);
        }

        async Task<string> Do(string name, JObject a, bool saidAlready)
        {
            switch (name)
            {
                case "say":
                {
                    if (saidAlready) return "you have just spoken; that is enough for now";
                    string text = ((string)a["text"] ?? "").Trim();
                    if (text.Length == 0) return "you said nothing";
                    if (!AnyoneNear()) return "nobody is near enough to hear, so you kept it to yourself";
                    if (_lastSaid.Any(x => string.Equals(x, text, StringComparison.OrdinalIgnoreCase))) return "you have already said that";
                    await WhenQuiet();
                    if (this == null) return "said";
                    Say(text);
                    return "said";
                }
                case "back_to_my_day": return EndTalk(saidAlready ? "" : (string)a["parting"], saidAlready);
                case "answer_proposal": return DoProposal(a);
                case "end_marriage": return DoEndMarriage(a);
                case "face":
                {
                    string f = ((string)a["feeling"] ?? "").Trim().ToLowerInvariant();
                    if (!Feelings.Contains(f)) return "no such feeling";
                    if (_body != null) _body.SetFace(f, 4f);
                    if (Net.InRoom) Net.SendEnvelope(NetGame.Everyone, "npc.face", who.num + "|" + f);
                    return "done";
                }
                case "gesture":
                {
                    string g = ((string)a["which"] ?? "").Trim().ToLowerInvariant().Replace('_', ' ');
                    if (!Gestures.Contains(g)) return "no such gesture; you can: " + string.Join(", ", Gestures);
                    if (Walking) return "not while you are walking";
                    Emote(g);
                    return "done";
                }
                case "go_to":
                {
                    string r = GoToPlace((string)a["place"]);
                    if (r.StartsWith("you set off", StringComparison.Ordinal)) { _ownUntil = Time.time + 300f; _quietArrival = false; }
                    return r;
                }
                case "follow":
                {
                    string r = Follow((string)a["person"]);
                    if (r.StartsWith("you walk", StringComparison.Ordinal)) _ownUntil = Time.time + 200f;
                    return r;
                }
                case "stop": return StopWalking();
                case "find": return StoreStaff ? LookUp((string)a["thing"]) : "you can't do that";
                case "ring_up":
                {
                    if (!StoreStaff) return "you don't work at the store";
                    string w = ((string)a["customer"] ?? "").Trim();
                    string can = CanRingUp(w);
                    if (can != null) return can;
                    // at a till: the one they are on, else theirs on the board, else one nobody is on
                    var till = Work.Till ?? (floor != null ? floor.tills.Where(t => t != null && !t.self).OrderBy(t => ShopBoard.Has(Name, t.number == 1 ? ShopJobs.Till1 : ShopJobs.Till2) ? 0 : t.staffed == null ? 1 : 2).ThenBy(t => FlatDistance(t.cashier, _pos)).FirstOrDefault() : null);
                    if (till == null) return "there is no register here";
                    if (FlatDistance(_pos, till.cashier) > 0.6f)
                    {
                        if (!Route(till.cashier, true, out _, out _)) return "you can't get to a register from here; they can use a self-checkout";
                        _goingTo = null; _errand = "till " + till.number; _lookAfter = till.cashier + till.faces * 2f; _station = null;
                        _quietArrival = true; _ownUntil = Time.time + 120f;
                        float until = Time.time + 60f;
                        while (Walking && Time.time < until) await Task.Delay(100);
                        if (this == null) return "";
                        if (FlatDistance(_pos, till.cashier) > 1.2f) return "you didn't get to the register; ask them to use a self-checkout, or try again";
                    }
                    till.staffed = Name;
                    return await RingUp(w, till.number);
                }
                case "eat": return await Eat((string)a["food"]);
                case "open_store": return OpenShop();
                case "close_store": return CloseShop();
                case "answer_door": return await AnswerDoor();
                case "invite_in": return InviteIn();
                case "shut_door": return ShutDoor();
                case "remember": return Remember((string)a["note"]);
                case "recall":
                {
                    LoadMemory();
                    if (_store == null || _store.Count == 0) return "you have nothing kept in memory yet";
                    string found = await _store.RecallText((string)a["about"], 8);
                    return found.Length == 0 ? "nothing comes back to you about that" : "what comes back to you:\n" + found;
                }
                case "look":
                {
                    string at = ((string)a["at"] ?? "").Trim();
                    Vector3? point = null;
                    var p = at.Length == 0 || at.ToLowerInvariant() == "ahead" ? null : FindPlace(at);
                    if (p != null) point = (p.look ?? p.at) + Vector3.up * (p.listed ? 1.0f : 1.3f);
                    if (point.HasValue) _lookAfter = point;
                    string words = "In words: you are " + WhereAmI() + ". " + PeopleNow().Trim();
                    if (Application.isBatchMode || _body == null || !await CanSee(who)) return "(your mind takes no pictures in, so this is all you can tell) " + words;
                    await Task.Delay(500);      // (turned that way first)
                    if (this == null) return "";
                    var jpg = await Draw(point);
                    if (jpg == null || jpg.Length < 100) return "you couldn't make it out just now. " + words;
                    _pictures.Add(Convert.ToBase64String(jpg));
                    Debug.Log($"[People] {Name} looks{(p != null ? " at " + p.name : "")}: {jpg.Length / 1024} KB");
                    return "you look" + (p != null ? " at " + p.name : "") + ": the picture of what you see comes next. " + words;
                }
            }
            return "you can't do that";
        }

        // ------------------------------------------------------------------ what they remember, from one day to the next

        JObject _memory = new JObject { ["people"] = new JObject(), ["notes"] = new JArray(), ["story"] = new JArray() };
        bool _memoryRead;
        AI.MemoryStore _store;
        string _recalled = "";
        bool _wiped;
        readonly HashSet<string> _metThisTime = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, string> _knownAs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>What their files are called: the store's two keep the names they always had; anyone else goes by
        /// their own id.</summary>
        string FileKey => who.was == "shopkeeper" || who.was == "shopmate" ? who.was : "person-" + who.id;
        string VoiceKey => FileKey;
        // (a test keeps its own: it must never write over what they really remember)
        string MemoryPath => Testing ? Path.Combine(Application.temporaryCachePath, FileKey + "-memory-test.json") : Path.Combine(AI.AiSpawner.Folder, FileKey + "-memory.json");

        /// <summary>Back to nothing: every memory (people, notes, their story) and the whole of the talk so far. Their
        /// name, body, house and hours are choices, not memories: those stay.</summary>
        public void ForgetEverything()
        {
            LoadMemory();
            _memory = new JObject { ["people"] = new JObject(), ["notes"] = new JArray(), ["story"] = new JArray() };
            SaveMemory();
            _store?.Clear();
            _history.Clear(); _events.Clear();
            _wiped = _thinking;      // (a thought under way must not write itself back in)
            _recalled = ""; _pictures.Clear();
            _metThisTime.Clear(); _knownAs.Clear(); _inHome.Clear(); _lastSaid.Clear();
            _talkingWith = null; _lastOther = null; _aiTurns = 0; _answer = false; _go = false;
            _engagedWith = null;
            Debug.Log($"[People] {Name}'s memory and the talk so far have been wiped: they start from nothing");
        }

        /// <summary>Has this person anything kept to lose (for the People screen's "forget everything")?</summary>
        public string MemorySaid()
        {
            LoadMemory();
            return $"{((JObject)_memory["people"]).Count} people known, {((JArray)_memory["notes"]).Count} notes, {((JArray)_memory["story"]).Count} parts of their story";
        }

        /// <summary>Their memory is read the first time it is wanted (a talk, a meeting), not before: most of the
        /// street's people go a whole day without a thought.</summary>
        void LoadMemory()
        {
            if (_memoryRead) return;
            _memoryRead = true;
            try
            {
                if (Testing && File.Exists(MemoryPath)) File.Delete(MemoryPath);
                if (File.Exists(MemoryPath)) _memory = JObject.Parse(File.ReadAllText(MemoryPath));
                if (_memory["people"] == null) _memory["people"] = new JObject();
                foreach (var k in new[] { "notes", "story" }) if (_memory[k] == null) _memory[k] = new JArray();
                // everything kept, for good, to come back by meaning (the file above holds who they know and the latest of it)
                _store = AI.MemoryStore.For(FileKey, Testing ? Application.temporaryCachePath : null);
                _store.Import(_memory);
                Debug.Log($"[People] {Name}'s memory: {((JObject)_memory["people"]).Count} people known, {((JArray)_memory["notes"]).Count} notes, {((JArray)_memory["story"]).Count} parts of the story so far");
            }
            catch (Exception e) { Debug.LogWarning($"[People] couldn't read {Name}'s memory: " + e.Message); }
        }

        void SaveMemory()
        {
            if (!Testing && !HouseLayout.SaveEnabled) return;
            using var savingHere = Hitches.Took("saving", "a neighbor's memory"); try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(MemoryPath));
                File.WriteAllText(MemoryPath, _memory.ToString(Formatting.Indented));
            }
            catch (Exception e) { Debug.LogWarning($"[People] couldn't save {Name}'s memory: " + e.Message); }
        }

        /// <summary>Someone is with them: the meeting is counted (once a session), and how well they know them is said.</summary>
        string Knows(string name)
        {
            if (_knownAs.TryGetValue(name, out var kept)) return kept;
            LoadMemory();
            var people = (JObject)_memory["people"];
            var p = people[name] as JObject;
            string today = DateTime.Now.ToString("yyyy-MM-dd");
            string line;
            if (p == null) line = "new to you: you have not met before";
            else
            {
                int times = (int?)p["visits"] ?? 1;
                int days = DateTime.TryParse((string)p["last"] ?? today, out var d) ? (int)(DateTime.Now.Date - d.Date).TotalDays : 0;
                line = $"you know them: met on {times} day{(times == 1 ? "" : "s")} before, last {(days == 0 ? "earlier today" : days == 1 ? "yesterday" : days + " days ago")}";
            }
            if (_metThisTime.Add(name))
            {
                if (p == null) people[name] = p = new JObject { ["visits"] = 0, ["first"] = today };
                if ((string)p["last"] != today) p["visits"] = ((int?)p["visits"] ?? 0) + 1;
                p["last"] = today;
                SaveMemory();
            }
            _knownAs[name] = line;
            return line;
        }

        string Remember(string note)
        {
            note = (note ?? "").Trim();
            if (note.Length < 3) return "nothing to remember";
            LoadMemory();
            var notes = (JArray)_memory["notes"];
            notes.Add(new JObject { ["t"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm"), ["text"] = note.Length > 240 ? note.Substring(0, 240) : note });
            while (notes.Count > 60) notes.RemoveAt(0);
            SaveMemory();
            _store?.Add("note", note);
            return "you will remember that";
        }

        string MemoryText()
        {
            LoadMemory();
            var sb = new StringBuilder();
            var story = (JArray)_memory["story"];
            var notes = (JArray)_memory["notes"];
            if (story.Count > 0)
            {
                sb.Append("What has happened before:\n");
                foreach (var s in story.Skip(Math.Max(0, story.Count - 5))) sb.Append($"- ({(string)s["t"]}) {(string)s["text"]}\n");
            }
            if (notes.Count > 0)
            {
                sb.Append("Things you chose to remember:\n");
                foreach (var n in notes.Skip(Math.Max(0, notes.Count - 14))) sb.Append($"- {(string)n["text"]}\n");
            }
            if (story.Count == 0 && notes.Count == 0) sb.Append("Nothing written down yet.\n");
            return sb.ToString();
        }

        /// <summary>When a talk grows long, its oldest part is folded into a few sentences of their story (part of the
        /// talk: the mind is only ever asked while one is going on).</summary>
        async void Summarise(List<JObject> old)
        {
            try
            {
                var text = new StringBuilder();
                foreach (var m in old)
                {
                    string role = (string)m["role"], c = (string)m["content"] ?? "";
                    if (role == "user") text.Append(c).Append('\n');
                    else if (role == "assistant" && m["tool_calls"] is JArray calls)
                        foreach (var call in calls) text.Append($"{Name} did: {(string)call["function"]?["name"]} {call["function"]?["arguments"]?.ToString(Formatting.None)}\n");
                    else if (role == "assistant" && c.Length > 0) text.Append(Name + " said: " + c + "\n");
                }
                string log = text.ToString();
                if (log.Length > 6000) log = log.Substring(log.Length - 6000);
                var asked = new JArray
                {
                    new JObject { ["role"] = "system", ["content"] = $"You keep {Name}'s diary. From the log, write two or three plain sentences, in the second person (\"you\"), of what actually happened: who was there, what was said or done that matters, anything promised. Only what the log shows. No preamble." },
                    new JObject { ["role"] = "user", ["content"] = log },
                };
                var ai = MindOf(who);
                Thoughts++;
                var reply = await AI.AiAgent.AskAs(ai.mind, ai.model, ai.ollama, asked, null, 0.2, "person-diary.txt", effort: ai.effort);
                if (this == null) return;
                string sum = Clean((string)reply["content"] ?? "");
                if (sum.Length < 10) return;
                var story = (JArray)_memory["story"];
                story.Add(new JObject { ["t"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm"), ["text"] = sum });
                while (story.Count > 30) story.RemoveAt(0);
                SaveMemory();
                _store?.Add("story", sum);
                Debug.Log($"[People] {Name} remembered: " + sum);
            }
            catch (Exception e) { Debug.LogWarning($"[People] couldn't write {Name}'s memory of that: " + e.Message); }
        }

        // ------------------------------------------------------------------ their own lines, written for them once

        /// <summary>The People screen's "write their lines" button: the mind is asked once, now, for a set of short
        /// lines in this person's own way of talking, one group for each moment they speak at by themselves. Null if
        /// the mind didn't answer with something usable.</summary>
        public static async Task<Dictionary<string, List<string>>> WriteLines(NpcData p)
        {
            var ai = MindOf(p);
            string job = p.job == NpcDoc.Jobs.None ? "no job" : !string.IsNullOrWhiteSpace(p.title) ? p.title : NpcDoc.Jobs.Title(p.job);
            var moments = string.Join("\n", NpcDoc.Moments.Select(m => $"- {m.key}: {m.what}"));
            var asked = new JArray
            {
                new JObject { ["role"] = "system", ["content"] =
                    "You write the short stock lines a character in a cozy life game says by themselves. Reply with one JSON object and nothing else: each key is a moment, each value a list of exactly three different lines. " +
                    "Each line is one short spoken sentence (under 12 words), in this person's own voice and manner, American English, no emojis, no asterisks, no stage directions. " +
                    "In the 'hello', 'bye', 'next', 'sale', 'door' and 'later' lines you may use {name} where the other person's name would go (not in every line). In 'order' lines use {dish} for the dish." },
                new JObject { ["role"] = "user", ["content"] = $"The person: {p.name}, {job}.\nWho they are:\n{(string.IsNullOrWhiteSpace(p.about) ? "(nothing written: a friendly, plain-spoken neighbor)" : p.about.Replace("{name}", p.name))}\n\nThe moments:\n{moments}" },
            };
            var reply = await AI.AiAgent.AskAs(ai.mind, ai.model, ai.ollama, asked, null, 0.9, "person-lines.txt", think: false);
            string text = (string)reply["content"] ?? "";
            int a = text.IndexOf('{'), b = text.LastIndexOf('}');
            if (a < 0 || b <= a) return null;
            JObject j;
            try { j = JObject.Parse(text.Substring(a, b - a + 1)); } catch (Exception) { return null; }
            var lines = new Dictionary<string, List<string>>();
            foreach (var m in NpcDoc.Moments)
            {
                var set = (j[m.key] as JArray)?.Select(x => Clean((string)x ?? "")).Where(x => x.Length > 1 && x.Length <= 120).Distinct().Take(4).ToList();
                if (set != null && set.Count > 0) lines[m.key] = set;
            }
            return lines.Count >= 3 ? lines : null;
        }
    }
}
