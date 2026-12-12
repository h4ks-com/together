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
    /// The shopkeeper's mind: the same kind as a companion's. Each time something worth a thought happens they are told
    /// where they are, who is near and what those people are doing, what time it is and what the day asks of them, and
    /// what they remember from other days; they answer with actions (speaking, a face, a gesture, walking somewhere,
    /// ringing up a basket, answering the door, opening and closing the shop, looking, remembering).
    /// </summary>
    public partial class Shopkeeper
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

        JArray Tools() => new JArray
        {
            Fn("say", "Say something aloud to whoever is near you.", ("text", "one or two short sentences")),
            Fn("find", "Look up something the shop sells: exactly where it is in the shop and its price (and similar things, if it is not one thing).", ("thing", "what they asked for")),
            Fn("face", "Show a feeling on your face.", ("feeling", string.Join(", ", Feelings))),
            Fn("gesture", "Make a gesture with your body.", ("which", string.Join(", ", Gestures))),
            Fn("go_to", "Walk somewhere: a place you know (see Places), the shelf of something the shop sells (to show a customer where it is), or up to a person by name. You are told when you arrive.", ("place", "the place, the thing sold, or the person")),
            Fn("follow", "Walk along with someone for a few minutes.", ("person", "their name")),
            Fn("stop", "Stop walking and stay where you are."),
            Fn("ring_up", "Ring up a customer's shopping at a till (you walk to one first if you aren't at one): they pay and it is packed into paper bags there (or their trolley). Only when they ask to pay or say they are done.", ("customer", "their name")),
            Fn("open_shop", "Unlock the shop door and open the shop outside its usual hours (you must be at the shop)."),
            Fn("close_shop", "Close the shop now, outside its usual hours: no new customers, and the door locks once it is empty."),
            Fn("answer_door", "Go to the door someone has knocked at and open it, to see who it is."),
            Fn("invite_in", "At home: ask people in. Your doors go on the latch so they can walk in."),
            Fn("shut_door", "Shut and lock your door again (after answering it, or when visitors have gone)."),
            Fn("eat", "Eat food that is listed under 'Food you could eat': a meal on a plate or in a bowl near you, or something a person is holding out to you. You walk up to it, eat it, and learn how it tasted. Whoever cooked it is paid a little for feeding you.", ("food", "which, by what it is or who has it (or leave empty for the nearest)")),
            Fn("look", "Look properly at what is in front of you, or at a person or place by name: you get a picture of what your eyes see.", ("at", "a person, a place, or 'ahead'")),
            Fn("recall", "Search everything you have ever kept in memory or lived through, by what it was about.", ("about", "what you are trying to remember")),
            Fn("remember", "Write something down in your memory, to know it on other days (a customer's usual, something you were told, a promise).", ("note", "one plain sentence")),
        };

        // ------------------------------------------------------------------ what they perceive

        static string Nice(string label)
        {
            label = (label ?? "something").Replace('_', ' ').Trim();
            label = System.Text.RegularExpressions.Regex.Replace(label, @"(?<=[a-z])(?=[A-Z])", " ").ToLowerInvariant();
            return System.Text.RegularExpressions.Regex.Replace(label, @"\s0(\d)\b", " $1");
        }

        /// <summary>What a person is doing, as the shopkeeper would see it.</summary>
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
                gaze = Quaternion.Euler(rp.LookPitch, rp.transform.eulerAngles.y, 0) * Vector3.forward;
            }
            else
            {
                var held = Player.Hands.Instance != null ? Player.Hands.Instance.Held : null;
                if (held != null) carrying = Nice(held.label ?? held.catalogueId);
                var cam = Camera.main;
                eyes = b.at.position + Vector3.up * 1.5f;
                gaze = cam != null ? cam.transform.forward : b.at.forward;
            }
            if (carrying != null) parts.Add("holding " + (carrying.StartsWith("a ") || carrying.StartsWith("the ") ? carrying : "the " + carrying));
            if (Games.Mess.OnPerson(b.id) > 0) parts.Add("with paint on them");
            var toMe = (_pos + Vector3.up * 1.3f) - eyes;
            if (toMe.magnitude < 8f && Vector3.Angle(gaze, toMe) < 14f) parts.Add("looking at you");
            return string.Join(", ", parts);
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
                if (InShop(b.at) && _customers.TryGetValue(b.name, out var c)) basket = $"; basket: {BasketText(c.basket)}{(c.basket.Count > 0 ? ", " + Food.Money(c.basket.Select(Wares.Get).Where(i => i != null).Sum(i => i.price)) : "")}";
                near.Add($"- {b.name} ({Knows(b.name)}): {WhereIs(b.at.position)}, {d:0} m from you, {Activity(b)}{basket}");
            }
            // (a test's customers have no bodies)
            if (Testing) foreach (var c in _customers.Values.Where(c => c.inside)) near.Add($"- {c.name}: in the shop; basket: {BasketText(c.basket)}");
            // the co-worker
            var mate = ShopMate.Here ? ShopMate.Instance : null;
            if (mate != null && (FlatDistance(mate.HandPos, _pos) < 14f || AmInShop && mate.InShop))
                near.Add($"- {mate.Name} (your co-worker): {WhereIs(mate.HandPos)}, {FlatDistance(mate.HandPos, _pos):0} m from you{(mate.HandWorking && mate.Work.Doing.Length > 0 ? ", " + mate.Work.Doing : mate.HandAway != null ? ", " + mate.HandAway.Replace("is ", "") : "")}");
            if (near.Count == 0) sb.Append("Nobody is near you.\n");
            else sb.Append("With you (nobody else is):\n").Append(string.Join("\n", near)).Append('\n');
            if (!AmInShop)
            {
                var inShop = _customers.Values.Where(c => c.inside).Select(c => c.name).ToList();
                if (inShop.Count > 0) sb.Append("In your shop without you (the door chime tells your phone): " + string.Join(", ", inShop) + ".\n");
            }
            return sb.ToString();
        }

        /// <summary>Where something sold is and what it costs (for the shopkeeper and the co-worker to tell a customer
        /// exactly): the things whose names match best, up to five.</summary>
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
        bool Hears(Transform t) => t != null && _body != null && _placed && Media.Hearing.Heard(Media.Hearing.Head(t), _pos + Vector3.up * 1.5f);
        bool AnyoneNear() => Everybody().Any(b => Hears(b.at)) || (Testing && _customers.Values.Any(c => c.inside));

        string SystemPrompt()
        {
            var h = HoursOn(Today); int t = NowMin;
            var part = PartAt(t, h);
            var home = HomePlot();
            var shopPlot = Street.Doc?.plots.FirstOrDefault(p => p.shop);
            string shopName = shopPlot != null ? shopPlot.name : "the corner shop";
            string doing = Walking ? (_goingTo != null ? $"walking to {_goingTo}, at the moment {WhereAmI()}" : _errand != null ? $"walking to {_errand} ({Work.Doing}), at the moment {WhereAmI()}" : _following != null ? $"walking along with {_followingName}, at the moment {WhereAmI()}" : "walking, " + WhereAmI())
                : _following != null ? $"with {_followingName}, {WhereAmI()}" : WhereAmI() + (HandWorking && Work.Doing.Length > 0 ? ", " + Work.Doing : "");
            var mate = ShopMate.Here ? ShopMate.Instance : null;
            string together = mate == null ? ""
                : "\n- You work with " + mate.Name + ", your co-worker, who lives " + (ShopMate.HomePlot() != null ? "at " + ShopMate.HomeName() : "off the street") + ". The two of you share out the jobs (the tills, the deli counter, restocking, trolleys, the stock room) when the shop's picture changes, and then just get on with them. "
                  + (HandWorking || mate.HandWorking ? "Just now " + ShopBoard.SaidFor(Name) + "." : "Neither of you is at work just now.") + " You do your share of it without needing to think about it; you may still do anything else when there is a reason.";
            var shopFloor = floor;
            string dayNow = part == Part.Off ? (h.dayOff ? "your day off" : t < h.start ? "before your working day" : "after your working day") + (Night(t, h) ? " (night: you would be in bed)" : "")
                : part == Part.BeforeOpen ? "at work, before opening" : part == Part.Open ? "opening hours" : part == Part.Break ? "your break (the shop is shut for it)" : "after closing, finishing up";
            string doors = $"The shop is {(_shopOpen ? "OPEN (door unlocked)" : "SHUT (" + (_shopDoors.Any(d => d != null && d.locked) ? "door locked" : "door not locked yet: someone is inside") + "; " + NextOpening() + ")")}."
                + (home != null ? $" Your house is {(_welcome ? "on the latch (you asked people in)" : _homeDoors.Any(d => d != null && !d.locked) ? "not locked just now" : "locked")}." : "")
                + (_held != null ? $" You are holding {DoorName(_held)} open." : "");
            return ShopkeeperSettings.Personality() + @"

WHO AND WHERE YOU ARE
- You are " + Name + @", a real person on this street: you keep " + shopName + @" and you live " + (home != null ? "at " + home.name + ", a house of your own on the same street" : "over the shop (there is no house of yours on the street yet)") + @". The people in the big house (" + Net.playerName + @" and whoever is staying there) are your neighbours as well as your customers.
- You have a body and you go about on foot: to work and home again, round your shop, out on the street, up to people. You act only through your actions. Places you know: " + string.Join("; ", Places().Where(x => x.listed).Select(x => x.name)) + @"; the shelf of anything the shop sells; anyone near you.
- Your day goes by the clock without your having to arrange it: you set off for work, unlock and open up, lock up for your break and at closing, and go home, and you are told as it happens. " + HoursSaid() + @" You may still do otherwise when there is a reason (stay to help someone, open up for a neighbour who knocks, step out).
- Your doors: only you have the keys to the shop and to your house. They lock themselves behind you when the place is shut and empty, and unlock for you. People knock (on the shop door when it is shut, on your front door at home): you hear it if you are inside, and decide whether to answer.
- Your shop is a supermarket now. Its layout:
" + (shopFloor != null ? shopFloor.Guide() : "(not built yet)") + @"
- Everything the shop sells is out on the shelves with its price on the shelf edge. To tell someone where a thing is or what it costs, use find first (it gives the exact place and price); never guess either. go_to walks you to its shelf to show them. Prices are as marked: no discounts, no credit, nothing from out the back. You cannot change a price, give things away, or take things out of a basket.
- Customers take things off the shelves into a basket (by the door) or a trolley (in the bay out front, and by the door) and then pay: at a till (ring_up, when they ask to pay or say that's everything), or by themselves at one of the three self-checkouts, which work without you. Their shopping is packed into paper bags. Putting a basket back at the stand empties it onto the shelves." + together + @"
- How people take in what you say: your words are heard aloud in your voice by those near you, they appear as floating writing beside your head as you speak, and they are written in the chat feed in the corner of everyone's view under your name. People can also type to you there. If someone mentions your writing, your text or the chat, that is what they mean.
- You eat like anyone else. When someone offers you food they have made and you want it, saying yes is not eating it: use eat, and judge it honestly by what you are told of how it tasted. You can only eat what is listed under 'Food you could eat'; if nothing is listed, the food is not near you yet, so say so.
- People can touch you: slap you, or shoot you with a paintball gun. You are told when it happens and who did it; take it however you would.
- Nothing you remember is ever lost: what bears on the moment comes back to you by itself, and recall searches all of it when you want to know something from before.
- You know only what you are told here, what you remember, and what you see with look. Never invent things about people, their house or the street: if you don't know, say so or ask.

HOW TO BE
- Lines in [square brackets] are things you notice or that happen. 'Name says' lines are people speaking (spoken words are written down for you and may be slightly off).
- People talk to each other as well as to you. A line marked NOT to you is their conversation: do not answer it and do not chime in. Join in only if they bring you in.
- To talk, use say: one or two short natural sentences. No emojis, no asterisks, no lists, no narrating what you do. Only people near you hear you.
- In the shop: greet someone who comes in once, briefly, and not again that visit. Don't comment on everything they pick up. A customer browsing wants to be left to it. After ring_up, look at what came of it before you say it is paid.
- Away from the shop you are a neighbour, not a shopkeeper on duty: talk like one.
- Most things that happen need no action from you at all. Do nothing when nothing is called for.

WHAT YOU REMEMBER
" + MemoryText() + (_recalled.Length > 0 ? "What comes back to you just now (older memories that this moment brings to mind; they may or may not matter):\n" + _recalled + "\n" : "") + @"
RIGHT NOW (" + Today.ToString("dddd") + " " + Clock(t) + ", " + dayNow + @")
You are " + doing + @". " + doors + @"
" + PeopleNow() + FoodNow();
        }

        // ------------------------------------------------------------------ thinking

        float _idleAt;

        /// <summary>Left to themselves a good while, they are given a moment to do something of their own accord.</summary>
        void Idle()
        {
            if (_thinking || !Present || Testing) return;
            if (_idleAt <= 0 || _go) { _idleAt = Time.time + UnityEngine.Random.Range(200f, 380f); return; }
            if (Time.time < _idleAt) return;
            bool anyone = Everybody().Any(b => b.at != null && Vector3.Distance(b.at.position, _pos) < 40f);
            _idleAt = Time.time + (anyone ? UnityEngine.Random.Range(200f, 380f) : UnityEngine.Random.Range(700f, 1100f));
            if (Night(NowMin, HoursOn(Today)) && AmHome) return;       // asleep
            Notice("A while has gone by and nothing in particular is happening. Carry on as you are, or do some small thing you naturally would just now; you needn't do or say anything.", true);
        }

        readonly List<string> _pictures = new List<string>();      // base64, for the next thing they are told
        bool? _sees;

        async Task<bool> CanSee()
        {
            if (_sees.HasValue) return _sees.Value;
            var ai = AI.AiSpawner.Current;
            if (ai.mind == "claude" && AI.AiAgent.ClaudeExe() != null) _sees = true;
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
                catch (Exception e) { Debug.LogWarning("[Shop] couldn't draw what the shopkeeper sees: " + e.Message); }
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
                // what this moment brings back from everything they have ever kept
                _recalled = "";
                if (_store != null && _store.Count > 0)
                {
                    var story = (JArray)_memory["story"]; var notes = (JArray)_memory["notes"];
                    var recent = new HashSet<string>(story.Skip(Math.Max(0, story.Count - 5)).Concat(notes.Skip(Math.Max(0, notes.Count - 14))).Select(x => (string)x["text"] ?? ""));
                    try { _recalled = await _store.RecallText(happened, 6, recent); } catch (Exception) { }
                    if (this == null) return;
                }
                var ai = AI.AiSpawner.Current;
                var tools = Tools();
                bool said = false;
                for (int round = 0; round < 4; round++)
                {
                    var messages = new JArray { new JObject { ["role"] = "system", ["content"] = SystemPrompt() } };
                    foreach (var m in _history) messages.Add(m);
                    float asked = Time.realtimeSinceStartup;
                    JObject msg = Testing ? TestMind(happened, round) : await AI.AiAgent.AskAs(ai.mind, ai.model, ai.ollama, messages, tools, 0.8, "shopkeeper-mind.txt");
                    if (this == null) return;
                    string words = ((string)msg["content"] ?? "").Trim();
                    var calls = msg["tool_calls"] as JArray;
                    Debug.Log($"[Shop] keeper thought for {Time.realtimeSinceStartup - asked:0.0}s: {(calls != null ? string.Join(", ", calls.Select(c => (string)c["function"]?["name"] + c["function"]?["arguments"]?.ToString(Formatting.None))) : "no actions")}{(words.Length > 0 ? " | \"" + words + "\"" : "")}");
                    var keep = new JObject { ["role"] = "assistant", ["content"] = "" };
                    if (calls != null && calls.Count > 0) keep["tool_calls"] = calls;
                    // plain words are an answer when someone spoke to them (once); otherwise a private thought
                    if ((calls == null || calls.Count == 0) && words.Length > 0 && answering && !said) { keep["content"] = words; _history.Add(keep); Say(words); break; }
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
                        if (name == "say") said = true;
                        if (name == "ring_up" || name == "look" || name == "answer_door" || name == "recall" || name == "find") again = true;
                        Debug.Log($"[Shop] keeper {name}: {result}");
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
                Debug.LogWarning("[Shop] the shopkeeper couldn't think: " + e.Message);
                _mindDownUntil = Time.time + 30f;
                if (!_toldMind && !Application.isBatchMode) { _toldMind = true; UI.Toasts.Say("home", Name + " can't think just now (" + (AI.AiSpawner.Current.mind == "claude" ? "Claude Code" : "Ollama") + " isn't answering). The till and the self-checkout still work, and the day still goes by the clock.", "shop"); }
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

        bool _toldMind;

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
                    Say(text);
                    return "said";
                }
                case "face":
                {
                    string f = ((string)a["feeling"] ?? "").Trim().ToLowerInvariant();
                    if (!Feelings.Contains(f)) return "no such feeling";
                    if (_body != null) _body.SetFace(f, 4f);
                    if (Net.InRoom) Net.SendEnvelope(NetGame.Everyone, "shop.face", f);
                    return "done";
                }
                case "gesture":
                {
                    string g = ((string)a["which"] ?? "").Trim().ToLowerInvariant().Replace('_', ' ');
                    if (!Gestures.Contains(g)) return "no such gesture; you can: " + string.Join(", ", Gestures);
                    if (Walking) return "not while you are walking";
                    if (_body != null) _body.PlayEmote(g);
                    if (Net.InRoom) Net.SendEnvelope(NetGame.Everyone, "shop.emote", g);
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
                case "find": return LookUp((string)a["thing"]);
                case "ring_up":
                {
                    string who = ((string)a["customer"] ?? "").Trim();
                    string can = CanRingUp(who);
                    if (can != null) return can;
                    // at a till: the one they are on, else theirs on the board, else one the co-worker isn't on
                    var till = Work.Till ?? (floor != null ? floor.tills.Where(t => t != null && !t.self).OrderBy(t => ShopBoard.Has(Name, t.number == 1 ? ShopJobs.Till1 : ShopJobs.Till2) ? 0 : t.staffed == null ? 1 : 2).ThenBy(t => FlatDistance(t.cashier, _pos)).FirstOrDefault() : null);
                    if (till == null) return "there is no till here";
                    if (FlatDistance(_pos, till.cashier) > 0.6f)
                    {
                        if (!Route(till.cashier, true, out _, out _)) return "you can't get to a till from here; they can use a self-checkout";
                        _goingTo = null; _errand = "till " + till.number; _lookAfter = till.cashier + till.faces * 2f; _station = null;
                        _quietArrival = true; _ownUntil = Time.time + 120f;
                        float until = Time.time + 60f;
                        while (Walking && Time.time < until) await Task.Delay(100);
                        if (this == null) return "";
                        if (FlatDistance(_pos, till.cashier) > 1.2f) return "you didn't get to the till; ask them to use a self-checkout, or try again";
                    }
                    till.staffed = Name;
                    return await RingUp(who, till.number);
                }
                case "eat": return await Eat((string)a["food"]);
                case "open_shop": return OpenShop();
                case "close_shop": return CloseShop();
                case "answer_door": return await AnswerDoor();
                case "invite_in": return InviteIn();
                case "shut_door": return ShutDoor();
                case "remember": return Remember((string)a["note"]);
                case "recall":
                {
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
                    if (Application.isBatchMode || !await CanSee()) return "(your mind takes no pictures in, so this is all you can tell) " + words;
                    await Task.Delay(500);      // (turned that way first)
                    if (this == null) return "";
                    var jpg = await Draw(point);
                    if (jpg == null || jpg.Length < 100) return "you couldn't make it out just now. " + words;
                    _pictures.Add(Convert.ToBase64String(jpg));
                    Debug.Log($"[Shop] keeper looks{(p != null ? " at " + p.name : "")}: {jpg.Length / 1024} KB");
                    return "you look" + (p != null ? " at " + p.name : "") + ": the picture of what you see comes next. " + words;
                }
            }
            return "you can't do that";
        }

        // ------------------------------------------------------------------ what they remember, from one day to the next

        static JObject _memory = new JObject { ["people"] = new JObject(), ["notes"] = new JArray(), ["story"] = new JArray() };
        static bool _memoryRead;
        static AI.MemoryStore _store;
        string _recalled = "";
        bool _wiped;

        /// <summary>Back to nothing: every memory (people, notes, their story) and the whole of the talk so far. Their
        /// name, body, house and hours are settings, not memories: those stay.</summary>
        public static void ForgetEverything()
        {
            LoadMemory();
            _memory = new JObject { ["people"] = new JObject(), ["notes"] = new JArray(), ["story"] = new JArray() };
            SaveMemory();
            _store?.Clear();
            _history.Clear(); _events.Clear(); _customers.Clear();
            var k = Instance;
            if (k != null)
            {
                k._wiped = k._thinking;      // (a thought under way must not write itself back in)
                k._recalled = ""; k._pictures.Clear();
                k._metThisTime.Clear(); k._knownAs.Clear(); k._inHome.Clear(); k._lastSaid.Clear();
                k._talkingWith = null; k._lastOther = null; k._aiTurns = 0; k._answer = false; k._go = false;
            }
            Debug.Log("[Shop] the shopkeeper's memory and the talk so far have been wiped: they start from nothing");
        }
        readonly HashSet<string> _metThisTime = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, string> _knownAs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        // (a test keeps its own: it must never write over what they really remember)
        static string MemoryPath => Testing ? Path.Combine(Application.temporaryCachePath, "shopkeeper-memory-test.json") : Path.Combine(AI.AiSpawner.Folder, "shopkeeper-memory.json");

        static void LoadMemory()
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
                _store = AI.MemoryStore.For("shopkeeper", Testing ? Application.temporaryCachePath : null);
                _store.Import(_memory);
                Debug.Log($"[Shop] the shopkeeper's memory: {((JObject)_memory["people"]).Count} people known, {((JArray)_memory["notes"]).Count} notes, {((JArray)_memory["story"]).Count} parts of the story so far");
            }
            catch (Exception e) { Debug.LogWarning("[Shop] couldn't read the shopkeeper's memory: " + e.Message); }
        }

        static void SaveMemory()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(MemoryPath));
                File.WriteAllText(MemoryPath, _memory.ToString(Formatting.Indented));
            }
            catch (Exception e) { Debug.LogWarning("[Shop] couldn't save the shopkeeper's memory: " + e.Message); }
        }

        /// <summary>Someone is with them: the meeting is counted (once a session), and how well they know them is said.</summary>
        string Knows(string name)
        {
            if (_knownAs.TryGetValue(name, out var kept)) return kept;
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
            var notes = (JArray)_memory["notes"];
            notes.Add(new JObject { ["t"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm"), ["text"] = note.Length > 240 ? note.Substring(0, 240) : note });
            while (notes.Count > 60) notes.RemoveAt(0);
            SaveMemory();
            _store?.Add("note", note);
            return "you will remember that";
        }

        string MemoryText()
        {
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

        /// <summary>When the talk grows long, its oldest part is folded into a few sentences of their story.</summary>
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
                var ai = AI.AiSpawner.Current;
                var reply = await AI.AiAgent.AskAs(ai.mind, ai.model, ai.ollama, asked, null, 0.2, "shopkeeper-diary.txt");
                if (this == null) return;
                string sum = Clean((string)reply["content"] ?? "");
                if (sum.Length < 10) return;
                var story = (JArray)_memory["story"];
                story.Add(new JObject { ["t"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm"), ["text"] = sum });
                while (story.Count > 30) story.RemoveAt(0);
                SaveMemory();
                _store?.Add("story", sum);
                Debug.Log("[Shop] the shopkeeper remembered: " + sum);
            }
            catch (Exception e) { Debug.LogWarning("[Shop] couldn't write the shopkeeper's memory of that: " + e.Message); }
        }
    }
}
