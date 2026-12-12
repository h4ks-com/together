using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Together.Cooking;
using Together.Net;
using Together.Talk;
using Together.World;
using UnityEngine;

namespace Together.Build
{
    /// <summary>
    /// The co-worker's mind: asked only when someone speaks to them (or opens their door to someone). A short prompt (who
    /// they are, the shop's layout, their jobs just now, what they remember, who is near) and a few actions: speaking, a
    /// face, a gesture, walking someone to a shelf, finding where something is and what it costs, ringing up at their
    /// till, remembering. Through Ollama their answers are held to a few sentences.
    /// </summary>
    public partial class ShopMate
    {
        static readonly string[] Feelings = { "happy", "sad", "angry", "surprised", "relaxed", "neutral" };
        static readonly string[] Gestures = { "wave", "nod", "shake head", "chat away" };

        static JObject Fn(string name, string what, params (string name, string what)[] args)
        {
            var props = new JObject();
            foreach (var a in args) props[a.name] = new JObject { ["type"] = "string", ["description"] = a.what };
            return new JObject
            {
                ["type"] = "function",
                ["function"] = new JObject { ["name"] = name, ["description"] = what, ["parameters"] = new JObject { ["type"] = "object", ["properties"] = props, ["required"] = new JArray(args.Select(a => a.name)) } },
            };
        }

        JArray Tools() => new JArray
        {
            Fn("say", "Say something aloud to whoever is near you.", ("text", "one or two short sentences")),
            Fn("find", "Look up something the shop sells: exactly where it is and its price.", ("thing", "what they asked for")),
            Fn("go_to", "Walk somewhere in the shop (a till, the deli counter, an aisle, the stock room), to the shelf of something sold (to show a customer), or up to someone.", ("place", "the place, the thing sold, or the person")),
            Fn("ring_up", "Ring up a customer's shopping at your till (you walk to a till first if you aren't at one). Only when they ask to pay.", ("customer", "their name")),
            Fn("face", "Show a feeling on your face.", ("feeling", string.Join(", ", Feelings))),
            Fn("gesture", "Make a gesture.", ("which", string.Join(", ", Gestures))),
            Fn("remember", "Write something down to know on other days (a regular's usual, a promise).", ("note", "one plain sentence")),
        };

        // ------------------------------------------------------------------ hearing

        string _talkingWith;
        float _talkingUntil, _spokeAt = -99f;
        readonly List<string> _events = new List<string>();
        readonly List<JObject> _history = new List<JObject>();
        bool _thinking, _answer, _go;
        float _quietUntil, _mindDownUntil;
        readonly List<string> _lastSaid = new List<string>();

        /// <summary>Would they hear someone standing there (the same reckoning as for anyone)?</summary>
        public bool Hears(Transform t) => t != null && _body != null && _placed && !_offStreet && Media.Hearing.Heard(Media.Hearing.Head(t), _pos + Vector3.up * 1.5f);
        public bool HearsAt(Vector3 mouth) => _body != null && _placed && !_offStreet && Media.Hearing.Heard(mouth, _pos + Vector3.up * 1.5f);
        /// <summary>Have they been talking with this person just now?</summary>
        public bool TalkingWith(string who) => _talkingWith == who && Time.time < _talkingUntil;
        public float SpokeAgo => Time.time - _spokeAt;

        void Note(string e)
        {
            _events.Add(e);
            if (_events.Count > 10) _events.RemoveAt(0);
            Debug.Log($"[Shop] {Name} heard: {e}");
        }

        void Notice(string what, bool worthAThought)
        {
            Note("[" + what + "]");
            if (worthAThought) _go = true;
        }

        /// <summary>Somebody said something meant for them.</summary>
        public void HeardFrom(string who, string text)
        {
            if (!Present) return;
            _talkingWith = who; _talkingUntil = Time.time + 30f;
            Note($"{who} says to you: \"{text.Trim()}\"");
            _answer = true; _go = true;
        }

        /// <summary>Somebody said something near them that was for someone else.</summary>
        public void Overheard(string who, string to, string text) => Note($"{who} says, to {to}, NOT to you: \"{text.Trim()}\"");

        void Mind()
        {
            if (!Present || _thinking || !_go || _events.Count == 0 || Time.time < _quietUntil || Time.time < _mindDownUntil) return;
            Think();
        }

        // ------------------------------------------------------------------ speaking

        void Say(string text)
        {
            text = Shopkeeper.Clean(text);
            if (text.Length == 0) return;
            _lastSaid.Add(text);
            if (_lastSaid.Count > 6) _lastSaid.RemoveAt(0);
            _spokeAt = Time.time;
            if (_talkingWith != null) _talkingUntil = Time.time + 30f;
            _quietUntil = Time.time + 1.5f + text.Length * 0.055f;
            Debug.Log($"[Shop] {Name} says: {text}");
            Show(text);
            if (Net.InRoom) Net.SendEnvelope(NetGame.Everyone, "mate.say", Name + "|" + text);
            var a = Accessibility.Instance;
            if (a == null || Application.isBatchMode || Time.time < _voiceDownUntil) return;
            string voice = ShopMateSettings.Current.voice;
            if (_voiceClipOf != voice) { _voiceClipOf = voice; _voiceClip = AI.AiSpawner.VoiceClipOf(voice, "shopmate"); }
            a.SpeakAs(text, _voiceClip ?? "", samples =>
            {
                if (this == null) return;
                if (samples == null) { _voiceDownUntil = Time.time + 300f; return; }
                samples = Media.Leveller.Whole(samples);
                Play(samples);
                if (Net.InRoom) Net.SendEnvelope(NetGame.Everyone, "mate.voice", "", Shopkeeper.Encode(samples));
            });
        }

        float _voiceDownUntil;
        string _voiceClip, _voiceClipOf;

        /// <summary>A word to the shopkeeper while the jobs are shared out: aloud only if a customer is near to hear it.</summary>
        public void SayAside(string text)
        {
            if (!Present || _thinking) return;
            bool someone = Shopkeeper.Everybody().Any(b => b.at != null && Hears(b.at));
            if (someone) Say(text);
            else Debug.Log($"[Shop] {Name} (to {Shopkeeper.NameNow}, nobody else near): {text}");
        }

        public string LastSaid => _lastSaid.Count > 0 ? _lastSaid[_lastSaid.Count - 1] : "";
        public int SaidCount => _lastSaid.Count;

        void Show(string text)
        {
            float level = RootNow == null || Testing ? 1f : Net.HearingOf(RootNow.position + Vector3.up * 1.5f);
            if (level < Media.Hearing.Faint) return;
            bool faint = level < Media.Hearing.Clear;
            if (!NetGame.Headless) Net.ChatLine($"{Name}: {text}", faint);
            if (_speech == null) return;
            _speech.Rename(Name);
            _speech.Say(text, faint);
        }

        void Play(float[] samples)
        {
            if (_voice == null || samples == null || samples.Length == 0 || Application.isBatchMode) return;
            var clip = AudioClip.Create("shopmate", samples.Length, 1, 16000, false);
            clip.SetData(samples, 0);
            _speaking = samples;
            _voice.Stop();
            _voice.clip = clip;
            _voice.volume = UI.Settings.VoiceVolume;
            _voice.Play();
        }

        // ------------------------------------------------------------------ the prompt

        string PeopleNow()
        {
            var near = new List<string>();
            foreach (var b in Shopkeeper.Everybody())
            {
                if (b.at == null || !Hears(b.at)) continue;
                var c = Shopkeeper.Customers().FirstOrDefault(x => x.name == b.name);
                string basket = c.basket > 0 ? $", {c.basket} thing{(c.basket == 1 ? "" : "s")} in their basket" : "";
                near.Add($"- {b.name} ({Knows(b.name)}): {WhereIs(b.at.position)}, {FlatDistance(b.at.position, _pos):0} m from you{basket}");
            }
            if (Testing) foreach (var c in Shopkeeper.Customers().Where(c => !c.at.HasValue)) near.Add($"- {c.name}: in the shop");
            if (Shopkeeper.RootNow != null && FlatDistance(Shopkeeper.RootNow.position, _pos) < 20f) near.Add($"- {Shopkeeper.NameNow} (who keeps the shop): {WhereIs(Shopkeeper.RootNow.position)}");
            return near.Count == 0 ? "Nobody is near you.\n" : "Near you:\n" + string.Join("\n", near) + "\n";
        }

        string SystemPrompt()
        {
            var floor = ShopFloor.Current;
            var shopPlot = Street.Doc?.plots.FirstOrDefault(p => p.shop);
            string shopName = shopPlot != null ? shopPlot.name : "the shop";
            var home = HomePlot();
            int t = Shopkeeper.NowMinute;
            string doing = Walking ? "walking to " + (_goingTo ?? _errand ?? "somewhere") + ", now " + WhereAmI() : WhereAmI() + (Work.Doing.Length > 0 && _working ? ", " + Work.Doing : "");
            return ShopMateSettings.Personality() + @"

WHO AND WHERE YOU ARE
- You are " + Name + ", a real person: you work at " + shopName + " with " + Shopkeeper.NameNow + ", who keeps it, and you live " + (home != null ? "at " + home.name + " on the same street" : "off the street") + @".
- The two of you share the jobs and do them without needing to talk about it. Just now " + (_working ? ShopBoard.SaidFor(Name) : "you are not at work (" + (_away ?? "off") + ")") + @".
- The shop:
" + (floor != null ? floor.Guide() : "") + @"
- Everything sold is on the shelves with its price on the shelf edge. To tell someone where a thing is or what it costs, use find first: never guess an aisle or a price. go_to takes you to its shelf, to show them.
- Customers pay at a till (ring_up, when they ask to pay) or at the self-checkouts. Opening, closing, the hours and the keys are " + Shopkeeper.NameNow + @"'s to answer.
- Your words are heard aloud by those near you, shown beside your head, and written in the chat feed.

HOW TO BE
- Lines in [square brackets] are things that happen. 'Name says to you' is someone speaking to you: answer with say, one or two short natural sentences. No emojis, no lists, no narrating.
- Talk marked NOT to you is someone else's: leave it. Most moments need nothing from you.

WHAT YOU REMEMBER
" + MemoryText() + (_recalled.Length > 0 ? "What comes back to you just now:\n" + _recalled + "\n" : "") + @"
RIGHT NOW (" + DateTime.Now.ToString("dddd") + " " + Shopkeeper.Clock(t) + @")
You are " + doing + @".
" + PeopleNow();
        }

        // ------------------------------------------------------------------ thinking

        async void Think()
        {
            _thinking = true;
            bool answering = _answer;
            _answer = false; _go = false;
            string happened = string.Join("\n", _events);
            _events.Clear();
            if (answering) happened += "\n(Someone spoke to you: answer them, or do what they asked.)";
            _history.Add(new JObject { ["role"] = "user", ["content"] = happened });
            int tokens = 0;
            try
            {
                _recalled = "";
                if (_store != null && _store.Count > 0 && !Testing)
                {
                    try { _recalled = await _store.RecallText(happened, 4); } catch (Exception) { }
                    if (this == null) return;
                }
                bool said = false;
                for (int round = 0; round < 3; round++)
                {
                    var messages = new JArray { new JObject { ["role"] = "system", ["content"] = SystemPrompt() } };
                    foreach (var m in _history) messages.Add(m);
                    float asked = Time.realtimeSinceStartup;
                    JObject msg;
                    if (Testing && !ShopMind.Real) msg = TestMind(happened, round);
                    else { var r = await ShopMind.Talk(messages, Tools(), 200, "shopmate-mind.txt"); msg = r.msg; tokens += r.tokens; }
                    if (this == null) return;
                    string words = ((string)msg["content"] ?? "").Trim();
                    var calls = msg["tool_calls"] as JArray;
                    Debug.Log($"[Shop] {Name} thought for {Time.realtimeSinceStartup - asked:0.0}s: {(calls != null ? string.Join(", ", calls.Select(c => (string)c["function"]?["name"] + c["function"]?["arguments"]?.ToString(Formatting.None))) : "no actions")}{(words.Length > 0 ? " | \"" + words + "\"" : "")}");
                    var keep = new JObject { ["role"] = "assistant", ["content"] = "" };
                    if (calls != null && calls.Count > 0) keep["tool_calls"] = calls;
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
                        if (name == "find" || name == "ring_up") again = true;
                        Debug.Log($"[Shop] {Name} {name}: {result}");
                        _history.Add(new JObject { ["role"] = "tool", ["tool_name"] = name, ["content"] = result });
                    }
                    if (!again) break;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Shop] {Name} couldn't think: " + e.Message);
                _mindDownUntil = Time.time + 30f;
            }
            finally
            {
                if (tokens > 0) Debug.Log($"[Shop] {Name}'s thought took {tokens} tokens");
                // (a short memory of the talk: they think only when spoken to)
                while (_history.Count > 16) _history.RemoveAt(0);
                while (_history.Count > 0 && (string)_history[0]["role"] != "user") _history.RemoveAt(0);
                _thinking = false;
                _quietUntil = Mathf.Max(_quietUntil, Time.time + 1f);
            }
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
                    if (!Testing && !Shopkeeper.Everybody().Any(b => Hears(b.at))) return "nobody is near enough to hear, so you kept it to yourself";
                    if (_lastSaid.Any(x => string.Equals(x, text, StringComparison.OrdinalIgnoreCase))) return "you have already said that";
                    Say(text);
                    return "said";
                }
                case "find": return Shopkeeper.LookUp((string)a["thing"]);
                case "go_to":
                {
                    string r = GoToPlace((string)a["place"]);
                    if (r.StartsWith("you set off", StringComparison.Ordinal)) _ownUntil = Time.time + 120f;
                    return r;
                }
                case "face":
                {
                    string f = ((string)a["feeling"] ?? "").Trim().ToLowerInvariant();
                    if (!Feelings.Contains(f)) return "no such feeling";
                    if (_body != null) _body.SetFace(f, 4f);
                    if (Net.InRoom) Net.SendEnvelope(NetGame.Everyone, "mate.face", f);
                    return "done";
                }
                case "gesture":
                {
                    string g = ((string)a["which"] ?? "").Trim().ToLowerInvariant().Replace('_', ' ');
                    if (!Gestures.Contains(g)) return "no such gesture; you can: " + string.Join(", ", Gestures);
                    if (Walking) return "not while you are walking";
                    if (_body != null) _body.PlayEmote(g);
                    if (Net.InRoom) Net.SendEnvelope(NetGame.Everyone, "mate.emote", g);
                    return "done";
                }
                case "ring_up":
                {
                    string who = ((string)a["customer"] ?? "").Trim();
                    var floor = ShopFloor.Current;
                    var till = Work.Till ?? floor?.tills.FirstOrDefault(t => t != null && !t.self && string.IsNullOrEmpty(t.staffed))
                        ?? floor?.tills.FirstOrDefault(t => t != null && !t.self && t.number == 2);
                    if (till == null) return "there is no till to ring it up on";
                    string can = Shopkeeper.CanRingUp(who);
                    if (can != null) return can;
                    if (FlatDistance(_pos, till.cashier) > 0.7f)
                    {
                        if (!Route(till.cashier, true, out _)) return "you can't get to a till from here; they can use the self-checkout";
                        _goingTo = null; _errand = "till " + till.number; _lookAfter = till.cashier + till.faces * 2f; _ownUntil = Time.time + 90f;
                        float until = Time.time + 60f;
                        while (Walking && Time.time < until) await Task.Delay(100);
                        if (this == null) return "";
                        if (FlatDistance(_pos, till.cashier) > 1.2f) return "you didn't get to the till; ask them to use the self-checkout, or try again";
                    }
                    till.staffed = Name;
                    return await Shopkeeper.RingUp(who, till.number);
                }
                case "remember": return Remember((string)a["note"]);
            }
            return "you can't do that";
        }

        // ------------------------------------------------------------------ what they remember

        JObject _memory = new JObject { ["people"] = new JObject(), ["notes"] = new JArray() };
        AI.MemoryStore _store;
        string _recalled = "";
        readonly HashSet<string> _metThisTime = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, string> _knownAs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        static string MemoryPath => Testing ? Path.Combine(Application.temporaryCachePath, "shopmate-memory-test.json") : Path.Combine(AI.AiSpawner.Folder, "shopmate-memory.json");

        void LoadMemory()
        {
            try
            {
                if (Testing && File.Exists(MemoryPath)) File.Delete(MemoryPath);
                if (File.Exists(MemoryPath)) _memory = JObject.Parse(File.ReadAllText(MemoryPath));
                if (_memory["people"] == null) _memory["people"] = new JObject();
                if (_memory["notes"] == null) _memory["notes"] = new JArray();
                _store = AI.MemoryStore.For("shopmate", Testing ? Application.temporaryCachePath : null);
                if (Testing) _store.Clear();
                _store.Import(_memory);
            }
            catch (Exception e) { Debug.LogWarning("[Shop] couldn't read the co-worker's memory: " + e.Message); }
        }

        void SaveMemory()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(MemoryPath));
                File.WriteAllText(MemoryPath, _memory.ToString(Formatting.Indented));
            }
            catch (Exception e) { Debug.LogWarning("[Shop] couldn't save the co-worker's memory: " + e.Message); }
        }

        /// <summary>Back to nothing: people, notes and the talk so far. Name, body, house: settings, kept.</summary>
        public static void ForgetEverything()
        {
            var m = Instance;
            if (m == null) return;
            m._memory = new JObject { ["people"] = new JObject(), ["notes"] = new JArray() };
            m.SaveMemory();
            m._store?.Clear();
            m._history.Clear(); m._events.Clear(); m._metThisTime.Clear(); m._knownAs.Clear(); m._lastSaid.Clear();
            m._talkingWith = null; m._recalled = "";
            Debug.Log("[Shop] the co-worker's memory has been wiped");
        }

        string Knows(string name)
        {
            if (_knownAs.TryGetValue(name, out var kept)) return kept;
            var people = (JObject)_memory["people"];
            var p = people[name] as JObject;
            string today = DateTime.Now.ToString("yyyy-MM-dd");
            string line = p == null ? "new to you" : $"you know them: seen on {(int?)p["visits"] ?? 1} day(s), last {(string)p["last"] ?? today}";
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
            while (notes.Count > 40) notes.RemoveAt(0);
            SaveMemory();
            _store?.Add("note", note);
            return "you will remember that";
        }

        string MemoryText()
        {
            var notes = (JArray)_memory["notes"];
            if (notes.Count == 0) return "Nothing written down yet.\n";
            var sb = new StringBuilder("Things you chose to remember:\n");
            foreach (var n in notes.Skip(Math.Max(0, notes.Count - 10))) sb.Append($"- {(string)n["text"]}\n");
            return sb.ToString();
        }

        // ------------------------------------------------------------------ test (no real mind)

        /// <summary>Stands in for the mind: asked where something is, finds it and says so; asked to pay, rings up.</summary>
        JObject TestMind(string happened, int round)
        {
            var calls = new JArray();
            JObject Call(string n, JObject a) => new JObject { ["function"] = new JObject { ["name"] = n, ["arguments"] = a } };
            var m = Regex.Match(happened, @"(\S+) says to you: ""([^""]*)""");
            string lastTool = _history.Count > 0 && (string)_history[_history.Count - 1]["role"] == "tool" ? (string)_history[_history.Count - 1]["content"] : null;
            if (m.Success && round == 0)
            {
                var w = Regex.Match(m.Groups[2].Value, @"(?:where(?:'s| is| are)(?: the)?|how much (?:is|are)(?: the)?)\s+([^?]+)", RegexOptions.IgnoreCase);
                if (m.Groups[2].Value.Contains("pay")) calls.Add(Call("ring_up", new JObject { ["customer"] = m.Groups[1].Value }));
                else if (w.Success) calls.Add(Call("find", new JObject { ["thing"] = w.Groups[1].Value.Trim() }));
                else calls.Add(Call("say", new JObject { ["text"] = "Hello, " + m.Groups[1].Value + "." }));
            }
            else if (round == 1 && lastTool != null) calls.Add(Call("say", new JObject { ["text"] = lastTool.Split('\n')[0] }));
            else if (round == 0 && happened.Contains("opened it")) calls.Add(Call("say", new JObject { ["text"] = "Oh, hello!" }));
            var msg = new JObject { ["role"] = "assistant", ["content"] = "" };
            if (calls.Count > 0) msg["tool_calls"] = calls;
            return msg;
        }
    }
}
