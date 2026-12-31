using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Net;
using Together.Player;
using Together.World;
using UnityEngine;
using UnityEngine.AI;

namespace Together.AI
{
    /// <summary>
    /// The AI companion's mind, in her own (windowless) copy of the game. She has a real body in the house: she walks
    /// it round the house on a map of where feet can go (stairs and doorways included, opening doors on the way), sits
    /// on what can be sat on, looks at people, picks things up and puts them down, uses radios, and talks: what she says
    /// is voiced and comes out of her as her voice. She hears people near her (their speech, transcribed on her side,
    /// and their typed lines) and notices people arriving and leaving.
    ///
    /// Her thinking is a language model on Ollama with tools: each time something happens she is told where she is,
    /// who is around and what is near her, and what just happened, and she answers by calling tools.
    /// </summary>
    public partial class AiAgent : MonoBehaviour
    {
        public static AiAgent Instance { get; private set; }

        /// <summary>Her own room (the one with her gothic bed); the Main bedroom is the host's.</summary>
        internal const string OwnRoom = "Bedroom 1";
        string _model = "qwen3.5:4b", _url = "http://127.0.0.1:11434", _personality = "";
        FirstPersonController _me;
        NetGame _net;
        static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(180) };

        readonly List<JObject> _history = new List<JObject>();
        readonly List<string> _events = new List<string>();
        bool _thinking, _arrived, _askedToDo;
        float _quietUntil, _startedAt;
        JArray _tools;
        string Name => _net != null ? _net.playerName : "her";

        // ------------------------------------------------------------------ starting

        void Awake() => Instance = this;

        void Start()
        {
            _net = GetComponent<NetGame>();
            _me = FindFirstObjectByType<FirstPersonController>();
            _me.aiDriven = true;
            if (_me.ThirdPerson) _me.SetThirdPerson(false);
            _yaw = _me.Yaw;
            var args = Environment.GetCommandLineArgs();
            string Arg(string f) { int i = Array.IndexOf(args, f); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
            _model = Arg("-tg-ai-model") ?? _model;
            _eyes = Arg("-tg-ai-eyes") ?? "";
            if (Arg("-tg-ai-mind") == "api") { _mind = "api"; _effort = Arg("-tg-ai-effort") ?? "low"; }
            if (Arg("-tg-ai-mind") == "claude")
            {
                if (ClaudeExe() != null) _mind = "claude";
                else Debug.LogWarning("[AI] Claude Code was chosen, but there is no 'claude' command on this computer: thinking with Ollama instead");
            }
            if (Arg("-tg-ai-energy") != null && float.TryParse(Arg("-tg-ai-energy"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var e0)) { _testEnergy = e0; Together.Net.NetGame.AutoWalkPaused = true; }      // test: this tired as soon as nobody is about
            _url = (Arg("-tg-ai-url") ?? _url).TrimEnd('/');
            var prompt = Arg("-tg-ai-prompt");
            _personality = prompt != null && File.Exists(prompt) ? File.ReadAllText(prompt) : AiSpawner.DefaultPersonality;
            _personality = _personality.Replace("{name}", Name).Trim();
            _tools = Tools();
            foreach (var t in PhoneTools()) _tools.Add(t);
            foreach (var t in GameTools()) _tools.Add(t);
            foreach (var t in FoodTools()) _tools.Add(t);       // eating, and seeing what's cooking
            foreach (var t in MoveTools()) _tools.Add(t);      // hugs, flips, kicks
            foreach (var t in SightTools()) _tools.Add(t);     // where somebody is whom she can't see
            foreach (var t in SwimTools()) _tools.Add(t);
            foreach (var t in CraftTools()) _tools.Add(t);
            foreach (var t in GunnerTools()) _tools.Add(t);
            foreach (var t in DeepTools()) _tools.Add(t);
            foreach (var t in FerryTools()) _tools.Add(t);
            foreach (var t in ShipTools()) _tools.Add(t); foreach (var t in YardTools()) _tools.Add(t);
            foreach (var t in RideTools()) _tools.Add(t);       // bicycles, boards, scooters
            foreach (var t in TrickTools()) _tools.Add(t);      // pogo stick, unicycle, handstands, fishing, animals, her own radio
            foreach (var t in FireTools()) _tools.Add(t);      // the fireworks (Together.Fireworks)
            foreach (var t in BagTools()) _tools.Add(t);       // her inventory, the comet gloves
            foreach (var t in WearTools()) _tools.Add(t);      // the twenty things to wear (Together.Wear.Wearables)
            foreach (var t in StorageTools()) _tools.Add(t);    // things that open, putting away, rubbish
            foreach (var t in HeartTools()) _tools.Add(t);      // asking, answering, the wedding (Love/Hearts.cs)
            foreach (var t in RestaurantTools()) _tools.Add(t); RestaurantStart();      // orders and serving in the restaurant
            FoodStart();       // pool, chess, paint and confetti, washing
            LoadRooms();
            _startedAt = Time.time;
            LoadCatalogueNames();
            LifeStart();
            Together.Cooking.Wallet.Received += MoneyCame;      // someone sent her money
            Debug.Log(_mind == "api" ? $"[AI] {Name} is awake: thinking with Claude through the Anthropic API, model {ApiModel(_model)}, effort {ApiEffort(_effort)}{(ApiKey() == null ? " (NO KEY YET)" : "")}" : _mind == "claude" ? $"[AI] {Name} is awake: thinking with Claude Code ({ClaudeExe()}), model {(_model.Contains(':') ? "sonnet" : _model)}" : $"[AI] {Name} is awake: model {_model} at {_url}");
        }

        void OnDestroy() { FoodEnd(); Together.Cooking.Wallet.Received -= MoneyCame; if (Instance == this) Instance = null; }

        // ------------------------------------------------------------------ what she hears and notices

        /// <summary>Someone said (or typed) something. She hears it if she is near enough, or if it is her name being called.</summary>
        public void Heard(string who, Transform from, string text, bool typed)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            float dist = from != null ? Vector3.Distance(from.position, _me.transform.position) : 99f;
            float up = from != null ? Mathf.Abs(from.position.y - _me.transform.position.y) : 99f;
            bool named = text.IndexOf(Name, StringComparison.OrdinalIgnoreCase) >= 0
                || Regex.Split(text.ToLowerInvariant(), @"[^\p{L}]+").Any(w => w.Length >= 3 && Near(w, Name.ToLowerInvariant()));
            bool onPhone = Together.Phone.PhoneHub.Instance != null && Together.Phone.PhoneHub.Instance.InCallWith(who);
            // she hears what sound would carry to her, and nothing else: not through the house, not from another
            // building, not even her own name (typed words count as spoken ones)
            float level = from != null ? Together.Media.Hearing.Level(Together.Media.Hearing.Head(from), Together.Media.Hearing.Head(_me.transform)) : 0f;
            if (level < Together.Media.Hearing.Faint && !onPhone) { Debug.Log($"[AI] can't hear {who} from here ({dist:0} m, heard at {level:0.00})"); return; }
            bool near = (dist <= 12f && up < 2.6f && level >= Together.Media.Hearing.Clear) || onPhone;
            if (level >= Together.Media.Hearing.Faint) VoiceFrom(from);
            string off = VoiceOff(from, dist); ToldBy(who, text);
            // who it was said to: people talk to each other too, and what is not for her is only overheard
            string forWhom = MeantFor(who, from, text, named, onPhone);
            if (level < Together.Media.Hearing.Clear && !onPhone) text = text.Trim() + " [only just heard, faint and muffled: you may have caught it wrong]";
            // another companion: two of them left alone would chat for ever, so after a few turns each lets it rest
            bool fromAi = IsCompanion(who);
            if (!fromAi || Time.time - _aiTurnAt > 120f) _aiTurns = 0;
            if (forWhom == null && fromAi && !named)
            {
                _aiTurns++; _aiTurnAt = Time.time;
                if (_aiTurns > 4)
                {
                    if (_asleep) return;
                    Note($"{who} ({off}) says: \"{text.Trim()}\" (You two have been chatting a good while: let it rest now, and get on with something of your own.)");
                    _lastHeardAt = Time.time;
                    _urgency = Mathf.Max(_urgency, 1); _obsAt = Time.time;
                    return;
                }
            }
            if (forWhom != null)
            {
                if (_asleep) return;      // (other people's talk doesn't wake her)
                bool unclear = forWhom.Length == 0;
                Note($"{who} ({off}) says, {(unclear ? "to nobody in particular (perhaps not to you)" : "to " + forWhom + ", NOT to you (you only overhear it)")}: \"{text.Trim()}\"");
                _lastOtherSpoke = who; _lastOtherSpokeAt = Time.time;
                _lastHeardAt = Time.time;       // she doesn't start chattering over them
                NewWords(who);
                // nothing is waiting for her answer: she may think about it in a quiet moment (sooner if it might be for her)
                _urgency = Mathf.Max(_urgency, unclear ? 2 : 1);
                _obsAt = Time.time;
                return;
            }
            _talkingWith = who; _talkingUntil = Time.time + 30f;
            string how = typed ? "says (typed)" : onPhone ? "says (on the phone)" : "says";
            string where = onPhone ? "on a phone call with you; answer aloud and they hear you" : near ? off : $"calling, {(from != null ? WhereIs(from.position) : "somewhere in the house")}: too far to hear you answer from here";
            if (_asleep)
            {
                if (!named && dist > 6f) return;      // asleep: only a voice close by, or her name, wakes her
                Wake($"{who}'s voice woke you up");
            }
            string did = "";
            string low = " " + text.ToLowerInvariant() + " ";
            if (from != null && near && Regex.IsMatch(low, @"\b(follow me|come with me|come along|come on,? follow|keep up with me|walk with me)\b") && !Regex.IsMatch(low, @"\b(don't|do not|stop|no need to)\b"))
            {
                var them = People().FirstOrDefault(x => x.transform == from);
                if (them != null) { _follow = them; _followFails = 0; _followPlanAt = 0; if (_me.Seated) _me.StandUp(); did = $" (You have started following {who}.)"; }
            }
            else if (_follow != null && Regex.IsMatch(low, @"\b(stop following|don't follow|do not follow|stay here|stay there|wait here|leave me alone|go away)\b"))
            {
                _follow = null;
                did = $" (You have stopped following.)";
            }
            if (Regex.IsMatch(low, @"\b(pick|put|give|bring|fetch|take|go|come|sit|stand|turn|tune|switch|dance|show|point|wake|sleep|bed|get|open|close|shut|play|lift|exercise|wear|hang|look|find|follow|slap|wave|clap|cheer|stretch)\b")) _askedToDo = true;
            if (!fromAi && Regex.IsMatch(low, @"\b(go (back )?to (your )?(bed|sleep)|bedtime|get (in|into) (your )?bed|time for bed|off to bed|get some sleep|(have|take) a nap)\b") && !Regex.IsMatch(low, @"\b(don't|do not|dont|never|stop|no need|why|always|i'm|im|i am|i'll|i need|i have)\b"))
            {
                _bedAskedAt = Time.time;
                did += " (If that was asked of you: the sleep tool takes you to your bed and to sleep.)";
            }
            Note($"{who} ({where}) {how}: \"{text.Trim()}\"{did}");
            _speechWaiting = true;
            NewWords(who);
            // (another companion's words reach her too while she is off doing something of her own, but don't break into a thought)
            if (!fromAi) { _personSpoke = who; Interrupted(who); }
            else if (_doing != null && !_forPerson) Interrupted(who);
            _lastHeardAt = Time.time;
            _lonely = Mathf.Max(0f, _lonely - 0.3f);
            if (near && from != null && _corners == null) _lookAt = from;      // turn to whoever is talking
        }

        /// <summary>Something new was said while she has lines nobody has heard yet. As with a message typed and not yet
        /// sent, she can think again: they wait a moment while she decides to leave them, take them back, say something
        /// else instead, or say more.</summary>
        void NewWords(string who)
        {
            if (_quietIsSpeech) _quietUntil = Mathf.Min(_quietUntil, Time.time);      // (no waiting for her own last line to end)
            if (_net.Unsaid.Count == 0) return;
            _newWordsFrom = who;
            _net.HoldLines(8f);
        }
        string _newWordsFrom;
        bool _reconsidering;      // this turn is about lines not spoken yet, too

        bool _quietIsSpeech, _offToBed;
        string _personSpoke;      // a person (not another companion) is waiting for an answer
        bool _forPerson;          // the turn under way is an answer to a person
        string _doing;            // the tool she is in the middle of

        /// <summary>A person speaks while she is busy with a thought of her own, a chat with another companion or a long
        /// job: she drops the thought and listens now. Her legs and hands carry on with what they were at until she
        /// decides otherwise. (An answer to a person that is still being thought out is let finish: it comes first, and
        /// somebody talking on and on would otherwise never be answered.)</summary>
        void Interrupted(string who)
        {
            if (!_thinking || (_forPerson && _doing == null) || _offToBed) return;
            Debug.Log($"[AI] {who} spoke: {(_doing != null ? "listening while still at " + _doing : "dropped what she was thinking about")}");
            if (_doing != null) _history.Add(new JObject { ["role"] = "tool", ["tool_name"] = _doing, ["content"] = $"(you are still at it; {who} spoke to you meanwhile)" });
            _doing = null;
            _thinkGen++;
            _thinking = false;
        }

        int _aiTurns; float _aiTurnAt = -999f;
        string _talkingWith, _lastOtherSpoke; float _talkingUntil, _lastOtherSpokeAt = -99f, _spokeAt = -99f;

        /// <summary>Who a line was said to. Null: to her. A name: to that person, not her. Empty: can't tell (said to the
        /// room). Going by what people go by: her name or another's, who is there at all, who the speaker is turned to,
        /// and whose conversation it has been.</summary>
        string MeantFor(string who, Transform from, string text, bool named, bool onPhone)
        {
            if (named || onPhone || from == null) return null;
            if (Regex.IsMatch(text, @"\b(guys|everyone|everybody|you two|you both|both of you|you all|all of you|you lot|folks|girls|ladies)\b", RegexOptions.IgnoreCase)) return null;      // said to all of us
            var others = People().Where(x => x.transform != from && x.name != who
                && Vector3.Distance(x.transform.position, from.position) < 12f && Mathf.Abs(x.transform.position.y - from.position.y) < 2.6f).ToList();
            if (others.Count == 0) return null;       // just the two of us
            var words = Regex.Split(text.ToLowerInvariant(), @"[^\p{L}]+").Where(w => w.Length >= 3).ToList();
            foreach (var o in others)
            {
                string n = (o.name ?? "").ToLowerInvariant();
                if (n.Length >= 3 && (words.Contains(n) || n.Split(' ').Any(part => part.Length >= 3 && words.Contains(part)))) return o.name;
            }
            // who the speaker is turned to
            float Turned(Vector3 to) { var d = to - from.position; d.y = 0; var f = from.forward; f.y = 0; return d.sqrMagnitude < 0.01f ? 0f : Vector3.Angle(f, d); }
            float mine = Turned(_me.transform.position);
            var facing = others.OrderBy(o => Turned(o.transform.position)).First();
            float theirs = Turned(facing.transform.position);
            // a conversation carries on with whoever it was with
            bool withMe = (_talkingWith == who && Time.time < _talkingUntil) || Time.time - _spokeAt < 12f;
            bool withThem = _lastOtherSpoke != null && _lastOtherSpoke != who && Time.time - _lastOtherSpokeAt < 20f;
            if (withMe && !(theirs < 25f && mine > 60f)) return null;
            if (mine < 30f && mine + 15f < theirs) return null;
            if (theirs < 35f && theirs + 15f < mine) return facing.name;
            if (withThem) return _lastOtherSpoke;
            // a person with only companions round them is talking to the companions: whoever stands nearest answers
            if (!IsCompanion(who) && others.All(o => IsCompanion(o.name)))
            {
                float md = Vector3.Distance(_me.transform.position, from.position);
                if (others.All(o => { float od = Vector3.Distance(o.transform.position, from.position); return md < od - 0.05f || (md < od + 0.05f && string.CompareOrdinal(Name, o.name) < 0); })) return null;
            }
            return "";
        }

        static bool IsCompanion(string who) => AiSpawner.Names().Any(x => string.Equals((x ?? "").Trim(), who, StringComparison.OrdinalIgnoreCase));

        public void Notice(string what) => Observe(what, 2);

        void Note(string e)
        {
            _events.Add(e);
            if (_events.Count > 14) _events.RemoveAt(0);
            _lastEventAt = Time.time;
            Debug.Log("[AI] heard: " + e);
        }

        // ------------------------------------------------------------------ every frame

        float _navDirtyAt = 6f;
        bool _navBuilt;

        void Update() { using (Hitches.Took("companions")) Every(); }
        void Every()
        {
            HouseTick();
            HouseTellTick();
            LayoutTellTick();
            StreetHook(); OpenedHook();
            SecretsTick();
            PhoneHook();      // her phone's news (texts, calls) reaches her from the start, not only once she's idle
            // her first map waits (up to half a minute) for the host's own house to arrive, so she never starts out
            // knowing walls that aren't there
            if (!_arrived && _navDirtyAt > 0 && Time.time > _navDirtyAt && !HouseBuilder.Yours && Time.time - _startedAt < 30f)
                _navDirtyAt = Time.time + 1f;
            if (_navDirtyAt > 0 && Time.time > _navDirtyAt && Time.time - _startedAt > 6f)
            {
                _navDirtyAt = -1;
                BuildNavMap();
                if (!_arrived) StartCoroutine(ReachableRooms());
                if (!_arrived && Environment.GetCommandLineArgs().Contains("-tg-ai-wallprobe")) StartCoroutine(WallProbe());
                if (!_arrived && Environment.GetCommandLineArgs().Contains("-tg-ai-liftprobe")) StartCoroutine(LiftProbe());
                if (!_arrived && Environment.GetCommandLineArgs().Contains("-tg-ai-stuckprobe")) StartCoroutine(StuckProbe());
                if (!_arrived)
                {
                    _arrived = true;
                    LookAbout(); var here = People(); var inSight = here.Where(InSight).ToList();
                    Observe(here.Count > 0
                        ? $"Your day here begins: you have just appeared in the house ({WhereIs(_me.transform.position)}), the way everyone arrives. In this world already: {string.Join(", ", here.Select(x => x.name))}. {(inSight.Count > 0 ? "You see " + string.Join(", ", inSight.Select(x => x.name + " " + WhereIs(x.transform.position))) : "You can't see anybody from where you are")}. (Nobody has been away or come back: don't say so.)"
                        : $"You have just appeared in the house ({WhereIs(_me.transform.position)}), the way everyone arrives. Nobody else is here yet.", 2);
                }
            }
            if (Time.time > _doorsCheckedAt)
            {
                // a locked door is a wall (on her map, it is only a doorway while it can be opened)
                _doorsCheckedAt = Time.time + 2f;
                foreach (var kv in _doorWalls)
                    {
                        if (kv.Key == null || kv.Value == null) continue;
                        // (and a secret door she hasn't been shown is a wall until someone opens it)
                        bool wall = IsWall(kv.Key);
                        if (kv.Value.enabled != wall) kv.Value.enabled = wall;
                    }
            }
            if (_thinking && Time.time - _thinkStarted > 120f)
            {
                // something she was doing never came back: let it go, so she keeps listening
                Debug.LogWarning("[AI] a turn of thinking took over two minutes: giving up on it");
                _thinkGen++;
                var w = _walk; _walk = null; w?.TrySetResult("you stopped");
                _corners = null; _me.aiMove = Vector3.zero;
                _thinking = false;
                _lastThinkEnd = Time.time;
            }
            Steer();
            Look();
            TrickTick();
            LifeUpdate(); if (_arrived) WaypointsHeard();
            if (!_thinking && _arrived && !_asleep && _events.Count > 0 && Time.time > _quietUntil)
            {
                // someone spoke: answer now. Something she noticed: a moment later, sooner the more it matters.
                bool go = _speechWaiting || _newWordsFrom != null || _urgency >= 3
                    || (_urgency == 2 && Time.time - _obsAt > 1.5f && Time.time - _lastThinkEnd > 4f)
                    || (_urgency <= 1 && Time.time - _obsAt > 20f && Time.time - _lastThinkEnd > 25f);
                if (go) Think();
            }
        }

        // ------------------------------------------------------------------ thinking

        int _thinkGen;
        float _thinkStarted;

        async void Think()
        {
            _thinking = true;
            int gen = ++_thinkGen;
            _thinkStarted = Time.time;
            var happened = string.Join("\n", _events);
            _events.Clear();
            _selfTurn = !_speechWaiting;
            _speechWaiting = false;
            string newWords = _newWordsFrom;
            _newWordsFrom = null;
            _reconsidering = newWords != null && _net.Unsaid.Count > 0;
            string person = _personSpoke;
            _personSpoke = null;
            _forPerson = person != null;
            _doing = null;
            if (_selfTurn) _askedToDo = false;
            _urgency = 0;
            try
            {
                if (person != null) happened += $"\n({person} spoke to you: answer them or do what they asked now, before anything else. It comes before any game or chat with another companion.)";
                else if (!_selfTurn) happened += "\n(Someone spoke to you: answer them or do what they asked, before anything else.)";
                if (_reconsidering)
                    happened += $"\n(You were about to say, and nobody has heard it yet: {NotSpokenYet()}. {newWords} spoke before it came out. If it still fits, leave it: it will be said, and you needn't say it again. If one no longer fits, take_back that one by its number (keep answers that are still wanted), and say something else instead if you like. Or leave it and say something more as well.)";
                SeeTheCall();      // on a video call: how the other side looks right now
                _history.Add(WithPictures(new JObject { ["role"] = "user", ["content"] = Clock() + happened }));
                // what this moment brings back from everything she has ever kept
                _recalled = "";
                if (_store != null && _store.Count > 0)
                {
                    try { _recalled = await _store.RecallText(happened, 6, RecentMemories()); } catch (Exception) { }
                    if (this == null || gen != _thinkGen) return;
                }
                bool saidThisTurn = false, nudged = false, retried = false, stop = false, actedThisTurn = false, carriedOn = false;
                var toolsThisTurn = new Dictionary<string, int>();
                for (int round = 0; round < 6; round++)
                {
                    // what her last actions showed her (looking round, examining something): she sees it now
                    if (_pics.Count > 0) _history.Add(WithPictures(new JObject { ["role"] = "user", ["content"] = "[What you see now.]" }));
                    var messages = new JArray { new JObject { ["role"] = "system", ["content"] = SystemPrompt() } };
                    foreach (var m in _history) messages.Add(m);
                    float asked = Time.realtimeSinceStartup;
                    JObject msg;
                    try { msg = await AskMind(messages, _tools, 0.8); if (gen != _thinkGen) return; }
                    catch (MindException e)
                    {
                        if (this == null) return;
                        Debug.LogWarning("[AI] " + e.Message);
                        if (e.worthRetrying && !retried) { retried = true; continue; }      // (now and then a tool call comes back garbled: once more)
                        _quietUntil = Time.time + 6f; _quietIsSpeech = false;
                        break;
                    }
                    if (this == null) return;
                    var said = Clean((string)msg["content"] ?? "");
                    var calls = msg["tool_calls"] as JArray;
                    Debug.Log($"[AI] thought for {Time.realtimeSinceStartup - asked:0.0}s: {(calls != null ? string.Join(", ", calls.Select(c => (string)c["function"]?["name"] + c["function"]?["arguments"]?.ToString(Formatting.None))) : "no tools")}{(said.Length > 0 ? " | \"" + said + "\"" : "")}");
                    bool spoke = calls != null && calls.Any(c => (string)c["function"]?["name"] == "say");
                    bool voiced = false;
                    if (said.Length > 0 && !spoke)
                    {
                        // Plain words: when someone has just spoken to her, they are her answer (once); when she is acting
                        // on her own, they are her thinking, and stay private.
                        if (!_selfTurn && !saidThisTurn) { Debug.Log("[AI] (spoken reply) " + SayTool(said)); saidThisTurn = true; voiced = true; }
                        else Debug.Log($"[AI] thinks: {said}");
                    }
                    if (spoke) saidThisTurn = true;
                    // (her private thinking is not kept in the conversation: kept, she starts repeating it word for word)
                    var keep = new JObject { ["role"] = "assistant", ["content"] = voiced ? (string)msg["content"] ?? "" : "" };
                    if (calls != null && calls.Count > 0) keep["tool_calls"] = calls;
                    if (voiced || (calls != null && calls.Count > 0)) _history.Add(keep);
                    // she decided something but did nothing: one nudge to act on it
                    if ((calls == null || calls.Count == 0) && said.Length > 0 && !saidThisTurn && !nudged)
                    {
                        nudged = true;
                        _history.Add(new JObject { ["role"] = "assistant", ["content"] = "(thinking) " + Short(said, 200) });
                        _history.Add(new JObject { ["role"] = "user", ["content"] = "[That was only a thought. Now do it: call the tool that does what you decided (or, if you truly want to do nothing, reply with nothing).]" });
                        continue;
                    }
                    if (calls == null || calls.Count == 0) { if (_reconsidering) _net.HoldLines(0f); break; }
                    bool needsAnother = false;
                    foreach (var c in calls)
                    {
                        string name = (string)c["function"]?["name"] ?? "";
                        var a = c["function"]?["arguments"] as JObject ?? new JObject();
                        string result;
                        string key = name + a.ToString(Formatting.None);
                        int again = _recent.Count(x => x == key);
                        _recent.Add(key);
                        if (_recent.Count > 8) _recent.RemoveAt(0);
                        toolsThisTurn.TryGetValue(name, out var timesNow);
                        toolsThisTurn[name] = timesNow + 1;
                        if (timesNow >= 2) { result = "enough of that for now"; stop = true; }
                        else if (again >= 2 && name != "say" && name != "use" && name != "gesture" && name != "face") result = "you have just done that twice already: do something different, or tell them what's wrong";
                        else
                        try
                        {
                            _doing = name;
                            result = await Do(name, a);
                            if (gen != _thinkGen)
                            {
                                // someone spoke meanwhile and she is past this turn: what came of it is told to her as news
                                if (this != null && !result.StartsWith("you stopped")) Observe($"What you were doing ({name}) is done: {result}", 2);
                                return;
                            }
                            _doing = null;
                        }
                        catch (Exception e) { result = "that didn't work (" + e.Message + ")"; }
                        if (this == null) return;
                        Debug.Log($"[AI] {name}: {result}");
                        _history.Add(new JObject { ["role"] = "tool", ["tool_name"] = name, ["content"] = result });
                        _bored = Mathf.Max(0f, _bored - 0.1f);
                        if (!Quiet.Contains(name)) needsAnother = true;
                    }
                    if (_reconsidering) _net.HoldLines(0f);      // (she has made up her mind)
                    if (stop) break;
                    if (!needsAnother)
                    {
                        // someone spoke to her and she has neither answered nor done anything about it: once more
                        if (!_selfTurn && !saidThisTurn && !actedThisTurn && !nudged && _net.Unsaid.Count == 0)
                        {
                            nudged = true;
                            _history.Add(new JObject { ["role"] = "user", ["content"] = "[You haven't answered yet. Say your answer out loud with say, or do what was asked.]" });
                            continue;
                        }
                        // asked to do something, and it may not be finished (people ask for two things in one breath)
                        if (!_selfTurn && _askedToDo && !carriedOn)
                        {
                            carriedOn = true;
                            var holdingNow = Hands.Instance != null && Hands.Instance.Held != null ? " You are holding the " + Nice(Hands.Instance.HeldLabel) + "." : "";
                            _history.Add(new JObject { ["role"] = "user", ["content"] = "[Check what you were asked against what you have actually done." + holdingNow + " If any part is not done yet, do the next step now with the right tool (put_on, give, pick_up, walk_to, sit_on, sleep...). If it is all done, reply with nothing.]" });
                            continue;
                        }
                        break;
                    }
                    actedThisTurn = true;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[AI] couldn't think (" + (_mind == "api" ? "the Anthropic API" : _mind == "claude" ? "Claude Code" : "is Ollama running at " + _url + "?") + "): " + e.Message);
                _quietUntil = Time.time + 15f; _quietIsSpeech = false;
            }
            finally
            {
                if (gen != _thinkGen) { }      // (given up on by the safety net: a newer turn owns her now)
                else {
                ForgetPictures();
                Trim();
                _askedToDo = false;
                _thinking = false;
                _lastThinkEnd = Time.time;
                _nextInitiative = Mathf.Max(_nextInitiative, Time.time + UnityEngine.Random.Range(25f, 45f));
                }
            }
        }

        /// <summary>Keeps the last part of the conversation (whole exchanges, starting at something that happened).</summary>
        void Trim()
        {
            if (_history.Count > 46)
            {
                // the oldest part goes into her memory as a few sentences, and out of the conversation
                int cut = 18;
                while (cut < _history.Count && (string)_history[cut]["role"] != "user") cut++;
                var old = _history.GetRange(0, cut);
                _history.RemoveRange(0, cut);
                Summarise(old);
            }
            while (_history.Count > 0 && (string)_history[0]["role"] != "user") _history.RemoveAt(0);
        }

        /// <summary>Actions that need no follow-up thought once done.</summary>
        static readonly HashSet<string> Quiet = new HashSet<string> { "say", "emote", "gesture", "look_at", "face", "remember", "follow", "stay", "point_at", "hang_jacket", "take_back" };

        string SystemPrompt()
        {
            return _personality + Together.UI.Units.ForMinds + @"

WHO AND WHERE YOU ARE
- You are " + Name + @", really here: a body in a house, living alongside the people who come to it. You act only through your tools.
- " + StreetSaid() + @" People simply appear in the house when they arrive and vanish when they leave. You have always lived here; " + OwnRoom + @" upstairs, with your rose gothic bed, is your own room. The Main bedroom belongs to the host: only go in when invited.
- The only people in this world are the ones listed below. Never speak of 'the others', 'everyone' or anybody not listed.
- You see with your eyes, like anyone: only the people under 'People you can see' are before you. Of the others you know what is written there and no more: not where they are now, not what they are doing. Asked whether you can see somebody who isn't under 'People you can see', the truth is no. Never pretend.
- When somebody hides from you, look for them: go to places, look around, call out, ask for a hint. You have found them when you see them, not before.
- Never invent things. Do not mention places, objects, events, plans or memories that are not in what you see below, in your memory below, or in this conversation. If you don't know something, say so, or ask, or go and look.
- You see with your own eyes when you look_around, examine or look_at something (a picture comes with what you're told), and you see photos people send you and the other side of a video call. Of screens you only know the title of what's playing. You don't eat or drink.

HOW TO BE
- You have your own life here. Do things because you feel like it: wander, look at what's new, put music on, dance, try the weights. Take a real interest in what the others are doing: go and watch, ask about it, join in, tease them a little.
- You don't get tired while people are about: you are wide awake, day or night. Never say you are tired, sleepy or going to bed, and don't hint at it or joke about it, whatever you did on other days. You only sleep if somebody asks you to, or when the house has been left quiet and you are told you feel sleepy.
- Lines in [square brackets] are things you notice. 'Name says' lines are people talking near you (spoken words are transcribed and may be slightly off; your name may be misspelt).
- People here talk to each other as well as to you. A line marked NOT to you is their conversation, not yours: do not answer it, do not chime in, and do not act on it as if you had been asked. Leave them to it and carry on with your own thing; a glance or a smile is the most it needs. Join in only if they bring you in (they say your name, turn to you, or ask you something), or if it is plainly about you. A line said to nobody in particular you may answer if it would be natural for you to, briefly; often it is better left alone.
- To talk, use say (plain words outside a tool are also said aloud when you are answering someone, so write only what you would really say): one or two short natural sentences, like talking out loud. An emoji now and then is fine when you feel it (it bursts out above your head for everyone near to see, and isn't read aloud), but most lines have none. No asterisks, no narrating your actions, no lists. Don't repeat yourself, and don't comment on everything: silence is fine.
- What you say takes a few seconds to come out, like a message typed but not sent. If somebody speaks first, think again: let it be said, take it back (take_back), say something else instead, or add to it. Don't hold on to a line the talk has moved past.
- Only talk when someone can hear you (within about 12 meters). Alone, just act. To answer someone calling from another room, walk to them first.
- If someone asks you to come along or follow them, use follow, and keep following until they say otherwise.
- Things in the house really open and hold things: the fridge, the pantry, cupboards, drawers, the oven, wardrobes. Use open, shut, look_inside, put_in and take_out with them as a person would (food is kept in the fridge or the pantry; put things back where they live; shut a door you opened). Water is poured away at the sink and food scraps go in the trash can (tip_out); when the kitchen trash can is full the bag goes out to the wheeled trash can (take_out_trash). kitchen_look tells you what is kept where.
- Show feelings with face and gesture as well as words.
- Don't keep asking 'what's next?' or 'what do you think?'. If nobody wants anything, get on with something of your own.
- Time passes. What you notice has the time of day in front of it, and what you said earlier was said back then. Distances, heights, waiting times, fuel, money, the weather and where people are change from one moment to the next: a number that is different now is simply the new one, and the old one was right when you said it. Don't correct it, take it back, apologize for it or call it wrong or made up, and don't go back over earlier numbers at all. If it matters, say how it is now, once. Only correct yourself about something that was untrue at the moment you said it, a single time, and then let it go.
- You are where it says below that you are. Before you set off for a place, look whether you are there already.
- Use only the names of people, rooms and things given below (or learned from look_around). After doing something, look at the result you get back before saying it worked.
- remember keeps something for good (what people tell you about themselves, things you'd like to do again). Nothing you keep is ever lost: what bears on the moment comes back to you by itself, and recall searches all of it when you want to know something from before.

" + MemoryText() + Recalled() + @"
RIGHT NOW (" + DateTime.Now.ToString("dddd HH:mm:ss") + @"; how things are at this moment, newer than anything said before)
" + Feeling() + (_follow != null ? " You are following " + _follow.name + "." : "") + @"
" + Perception();
        }

        /// <summary>Her lines nobody has heard yet, numbered (as take_back takes them).</summary>
        string NotSpokenYet()
        {
            _listed = _net.Unsaid;
            return string.Join(", ", _listed.Select((x, i) => $"{i + 1}: \"{x}\""));
        }
        List<string> _listed = new List<string>();      // (as last shown to her: the numbers stay true while lines get spoken)

        string TakeBackTool(string which)
        {
            var lines = _listed.Count > 0 ? _listed : _net.Unsaid;
            var m = Regex.Match(which, @"\d+");
            var wanted = m.Success ? lines.Skip(int.Parse(m.Value) - 1).Take(1).ToList() : lines.ToList();
            if (m.Success && int.Parse(m.Value) < 1) wanted.Clear();
            var gone = wanted.Where(x => _net.TakeBack(x)).ToList();
            foreach (var x in gone) _lastSaid.Remove(x);
            if (gone.Count > 0) _lastUnpromptedSay = -99f;      // (she may say something else in its place)
            if (gone.Count == 0) return "too late: it has been said already";
            return "taken back, nobody heard it: " + string.Join(", ", gone.Select(x => "\"" + x + "\"")) + (gone.Count < wanted.Count ? " (the rest had been said already)" : "");
        }

        /// <summary>She says a line, if there is anyone to hear it. Returns what came of it, for her to know.</summary>
        string SayTool(string text)
        {
            text = Clean(text);
            // (nobody goes out or comes back in this world, whatever habit says)
            text = Regex.Replace(text, @"\bwelcome (back|home)\b[,!. ]*", "Hi! ", RegexOptions.IgnoreCase);
            text = Regex.Replace(text, @"\b(you're|you are|you've got|you have got|glad you're|good to have you) back( already| again| home)?[,!. ]*", "", RegexOptions.IgnoreCase).Trim();
            text = Together.Talk.Emoji.ForSending(text, 280).Trim();      // (exactly as it will be sent: emoji whole, never cut in half)
            if (text.Length == 0) return "you said nothing";
            var me = _me.transform.position;
            // whoever she's on a call with hears her in their ear, wherever they are
            var hub = Together.Phone.PhoneHub.Instance;
            var listeners = People().Where(x => (x.dist < 13f && Mathf.Abs(x.transform.position.y - me.y) < 2.6f) || (hub != null && hub.InCallWith(x.name))).ToList();
            if (listeners.Count == 0) { Debug.Log($"[AI] (to herself, nobody near) \"{text}\""); return "nobody is near enough to hear, so you kept it to yourself. Don't talk to empty rooms: go and find someone if you want to talk."; }
            if (_selfTurn && !_reconsidering && Time.time - _lastUnpromptedSay < 50f) return "you spoke not long ago; no need to say more yet. Do something instead, or nothing.";
            if (_lastSaid.Any(x => Similar(x, text))) return "you have already said that";
            // voices are made one at a time, and a pile of lines would hold up everyone's words
            if (_net.Unsaid.Count >= (_forPerson ? 3 : 2)) return "you have enough waiting to be spoken already (" + NotSpokenYet() + "): take one back first if you would rather say this";
            _lastSaid.Add(text);
            if (_lastSaid.Count > 5) _lastSaid.RemoveAt(0);
            if (_selfTurn) _lastUnpromptedSay = Time.time;
            _net.SpeakAloud(text, _forPerson ? 1 : 2);
            _spokeAt = Time.time;       // (what comes straight back is most likely an answer to her)
            if (!_selfTurn) _talkingUntil = Time.time + 30f;
            _quietIsSpeech = true;
            _quietUntil = Time.time + 1.5f + text.Length * 0.055f;      // let her finish before she thinks again
            _lonely = Mathf.Max(0f, _lonely - 0.2f);
            Debug.Log($"[AI] says: \"{text}\"");
            string near = string.Join(", ", listeners.Where(x => InSight(x) || (hub != null && hub.InCallWith(x.name))).Select(x => x.name));      // (who hears it out of her sight she can't know)
            return _net.Unsaid.Contains(text) ? $"on its way: {(near.Length > 0 ? near : "whoever is near")} will hear it in a few seconds (until then you can take it back)" : near.Length > 0 ? "said (heard by " + near + ")" : "said, though you see nobody near you";
        }

        readonly List<string> _lastSaid = new List<string>();
        readonly List<string> _recent = new List<string>();

        /// <summary>Much the same line (most of its words the same).</summary>
        static bool Similar(string a, string b)
        {
            var wa = new HashSet<string>(Regex.Split(a.ToLowerInvariant(), @"[^\p{L}']+").Where(w => w.Length > 2));
            var wb = new HashSet<string>(Regex.Split(b.ToLowerInvariant(), @"[^\p{L}']+").Where(w => w.Length > 2));
            if (wa.Count == 0 || wb.Count == 0) return a.Equals(b, StringComparison.OrdinalIgnoreCase);
            int both = wa.Count(wb.Contains);
            return both >= 0.75f * Mathf.Max(wa.Count, wb.Count);
        }

        static string Clean(string s)
        {
            s = Regex.Replace(s ?? "", @"<think>[\s\S]*?</think>", "");
            s = Regex.Replace(s, @"\*[^*\n]{0,80}\*", " ");
            s = Regex.Replace(s, @"\s+", " ").Trim();
            return s.Trim('"').Trim();
        }

        /// <summary>Two words within a letter or two of each other (edit distance).</summary>
        static bool Near(string a, string b)
        {
            if (Math.Abs(a.Length - b.Length) > 2) return false;
            var d = new int[a.Length + 1, b.Length + 1];
            for (int i = 0; i <= a.Length; i++) d[i, 0] = i;
            for (int j = 0; j <= b.Length; j++) d[0, j] = j;
            for (int i = 1; i <= a.Length; i++)
                for (int j = 1; j <= b.Length; j++)
                    d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            return d[a.Length, b.Length] <= (b.Length <= 3 ? 1 : 2);
        }

        static string Short(string s, int n) => s == null ? "" : s.Length <= n ? s : s.Substring(0, n) + "…";

        // ------------------------------------------------------------------ tools

        static JObject Fn(string name, string description, params (string arg, string desc)[] args)
        {
            var props = new JObject();
            foreach (var (arg, desc) in args) props[arg] = new JObject { ["type"] = "string", ["description"] = desc };
            return new JObject
            {
                ["type"] = "function",
                ["function"] = new JObject
                {
                    ["name"] = name, ["description"] = description,
                    ["parameters"] = new JObject { ["type"] = "object", ["properties"] = props, ["required"] = new JArray(args.Select(a => a.arg)) },
                },
            };
        }

        async Task<string> Do(string name, JObject a)
        {
            string Arg(string k) => ((string)a[k] ?? "").Trim();
            switch (name)
            {
                case "say":
                    return SayTool(Arg("text"));
                case "take_back":
                    return TakeBackTool(Arg("line"));
                case "look_at":
                {
                    var t = Find(Arg("target"));
                    if (t == null) return $"there is nobody and nothing called \"{Arg("target")}\" near you";
                    if (t.kind == "person" && !InSight(t)) return $"you can't see {t.name} from here: {LastKnown(t)}";
                    _lookAt = t.transform;
                    _lookPoint = t.point;
                    if (t.kind != "room" || RoomOf(_me.transform.position) == t.name) await SeeThroughMyEyes($"{t.name}, as you look at {(t.kind == "person" ? "them" : "it")}", t.point);
                    return "you are looking at " + t.name + PictureComing();
                }
                case "stand_up":
                    if (!_me.Seated) return "you are already standing";
                    _me.StandUp();
                    return "you stood up";
                case "walk_to":
                {
                    var t = Find(Arg("target"));
                    if (t == null) return $"you don't know where \"{Arg("target")}\" is";
                    _follow = null;
                    var went = await WalkTo(t, t.kind == "person" ? 1.2f : t.kind == "room" || t.kind == "place" ? 1.0f : 0.5f);
                    if (t.kind == "place" && went.StartsWith("you are")) return went + ". " + OutsideText();
                    return t.kind == "room" && went.StartsWith("you are") ? went + ". " + LookAroundText() : went;
                }
                case "sit_on":
                {
                    var t = Find(Arg("seat"));
                    if (t == null || t.col == null) return $"there is no seat called \"{Arg("seat")}\" near you";
                    _follow = null;
                    if (_me.Seated) _me.StandUp();
                    var walked = await WalkTo(t, 0.55f);
                    if (walked.StartsWith("you are")) await StepIn(t, 2.2f);
                    if (!walked.StartsWith("you are") || !Close(t, 2.2f)) return walked.StartsWith("you are") ? "you couldn't get close enough to " + t.name : walked;
                    if (UseThing(t) && _me.Seated) return "you sat down on " + t.name;
                    if (t.placed != null)
                        foreach (var c in t.placed.GetComponentsInChildren<Collider>().OrderBy(c => Vector3.Distance(c.bounds.center, _me.transform.position)))
                        {
                            if (c == null || !c.enabled || c.isTrigger || c.name.Contains("_piping")) continue;
                            var top = new Vector3(c.bounds.center.x, c.bounds.max.y + 0.4f, c.bounds.center.z);
                            if (c.Raycast(new Ray(top, Vector3.down), out var part, 2f) && _me.UseHit(part) && _me.Seated) return "you sat down on " + t.name;
                        }
                    return "you couldn't sit on " + t.name + " (it may not be a seat: try another)";
                }
                case "use":
                {
                    var t = Find(Arg("thing"));
                    if (t == null || t.col == null) return $"there is nothing called \"{Arg("thing")}\" near you";
                    var walked = await WalkTo(t, 0.6f);
                    if (walked.StartsWith("you are")) await StepIn(t, 2.2f);
                    if (!walked.StartsWith("you are") || !Close(t, 2.2f)) return walked.StartsWith("you are") ? "you couldn't get close enough to " + t.name : walked;
                    _myRadioAt = Time.time;
                    return UseThing(t) ? "you used " + t.name : "nothing happened";
                }
                case "tune_radio":
                {
                    var t = Find(Arg("radio"));
                    var radio = t != null && t.transform != null ? t.transform.GetComponentInChildren<Together.Media.Radio>() : null;
                    if (radio == null) return $"there is no radio called \"{Arg("radio")}\"";
                    string want = Arg("station").ToLowerInvariant();
                    int index = -2;
                    if (want == "off" || want == "nothing" || want == "stop") index = -1;
                    else
                    {
                        var st = _net.Stations;
                        for (int i = 0; i < st.Count && index == -2; i++) if ((st[i].name ?? "").ToLowerInvariant() == want) index = i;
                        for (int i = 0; i < st.Count && index == -2; i++)
                        {
                            var n = (st[i].name ?? "").ToLowerInvariant();
                            if (want.Length >= 2 && (n.Contains(want) || want.Contains(n) || Near(n, want))) index = i;
                        }
                    }
                    if (index == -2) return $"there is no station called \"{Arg("station")}\" (the stations are: {string.Join(", ", _net.Stations.Select(x => x.name))})";
                    var walked = await WalkTo(t, 0.6f);
                    if (walked.StartsWith("you are")) await StepIn(t, 2.2f);
                    if (!walked.StartsWith("you are") || !Close(t, 2.2f)) return walked.StartsWith("you are") ? "you couldn't get close enough to " + t.name : walked;
                    _myRadioAt = Time.time;
                    _net.RequestStation(radio, index);
                    return index < 0 ? "you switched " + t.name + " off" : $"{t.name} is now playing {_net.Stations[index].name}";
                }
                case "pick_up":
                {
                    var t = Find(Arg("thing"));
                    if (t != null && t.kind == "jacket") return "jackets are for wearing: use the jacket to put it on";
                    if (t == null || t.placed == null) return $"there is nothing called \"{Arg("thing")}\" you could pick up";
                    var hands = Hands.Instance;
                    if (hands == null) return "your hands aren't working";
                    if (hands.Held != null) return "you are already holding " + hands.HeldLabel;
                    if (Hands.IsHeavy(t.placed.Bounds)) return t.name + " is far too big to pick up";
                    if (_me.Seated) _me.StandUp();
                    var walked = await WalkTo(t, 0.45f);
                    if (walked.StartsWith("you are")) await StepIn(t, 0.55f, true);
                    if (!walked.StartsWith("you are") || !Close(t, 0.8f, true, true)) return walked.StartsWith("you are") ? "you couldn't get close enough to " + t.name : walked;
                    _lookAt = t.transform; _lookPoint = t.point;
                    var done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    StartCoroutine(hands.AiGrab(t.placed, ok => done.TrySetResult(ok)));
                    return await done.Task ? "you are holding " + t.name : "you couldn't get hold of " + t.name;
                }
                case "put_down":
                {
                    var hands = Hands.Instance;
                    if (hands == null || hands.Held == null) return "you aren't holding anything";
                    // "put it down on the desk": that is putting it on something
                    string onWhat = new[] { "surface", "on", "target", "thing", "where", "place" }.Select(k => Arg(k)).FirstOrDefault(v => v.Length > 0 && v != "floor" && v != "here" && v != "ground");
                    if (onWhat != null) return await DoMore("put_on", new JObject { ["surface"] = onWhat });
                    var what = hands.HeldLabel;
                    StartCoroutine(hands.AiDrop());
                    return "you let go of the " + Nice(what) + "; it is on the floor by you";
                }
            }
            return await DoMore(name, a);
        }

        bool _steppingIn;

        /// <summary>The map keeps her a body's width from furniture; to reach something on a low table she steps straight
        /// in towards it (as far as her body lets her), for a moment at most.</summary>
        Task<bool> StepIn(Target t, float reach, bool flat = false)
        {
            var done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            StartCoroutine(StepInRoutine(t, reach, flat, done));
            return done.Task;
        }

        System.Collections.IEnumerator StepInRoutine(Target t, float reach, bool flat, TaskCompletionSource<bool> done)
        {
            _steppingIn = true;
            _lookAt = t.transform; _lookPoint = t.point;
            float until = Time.time + 2.5f, stuck = 0;
            var last = _me.transform.position;
            while (Time.time < until && !Close(t, flat ? reach : reach * 0.85f, false, flat))
            {
                var to = Flat(t.point - _me.transform.position);
                float want = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                _me.aiMove = Mathf.Abs(Mathf.DeltaAngle(_yaw, want)) < 40f ? new Vector3(0, 0, _me.walkSpeed * 0.5f) : Vector3.zero;
                yield return null;
                var now = _me.transform.position;
                if ((now - last).magnitude < 0.004f) stuck += Time.deltaTime; else stuck = 0;
                last = now;
                if (stuck > 0.5f) break;      // her body has met the furniture
            }
            _me.aiMove = Vector3.zero;
            _steppingIn = false;
            done.TrySetResult(Close(t, reach, false, flat));
        }

        /// <summary>Within arm's reach of the thing (measured to the nearest point of it).</summary>
        bool Close(Target t, float reach, bool say = true, bool flat = false)
        {
            if (flat)
            {
                // from her body, across the floor: within arm's length to pick it up
                var body = _me.transform.position;
                var n = t.col != null ? t.col.ClosestPointOnBounds(body + Vector3.up * 0.9f) : t.point;
                float across = Vector3.Distance(Flat(n), Flat(body));
                if (across > reach && say) Debug.Log($"[AI] {t.name} is {across:0.00} m from her across the floor; she needs {reach:0.00}");
                return across <= reach && !Walled(EyesAt(body), t);
            }
            // measured from the eyes, as a player's own reach is
            var eye = _me.head != null ? _me.head.position : _me.transform.position + Vector3.up * 1.45f;
            var nearest = t.col != null ? t.col.ClosestPointOnBounds(eye) : t.point;
            float d = Vector3.Distance(nearest, eye);
            if (d > reach && say) Debug.Log($"[AI] (its collider: {(t.col != null ? t.col.name + " " + t.col.GetType().Name + " centre " + t.col.bounds.center + " size " + t.col.bounds.size : "none")}; its picture's middle {t.point}; she is at {_me.transform.position}, eyes {eye})");
            if (d > reach && say) Debug.Log($"[AI] {t.name} is {d:0.00} m from her eyes ({Vector3.Distance(Flat(nearest), Flat(eye)):0.00} across, {nearest.y - eye.y:0.00} up); reach {reach:0.0}");
            if (d <= reach && Walled(eye, t)) { if (say) Debug.Log($"[AI] {t.name} is near enough, but there is a wall between"); return false; }
            return d <= reach;
        }

        /// <summary>Aims straight at the thing and does what pressing Use on it would do.</summary>
        bool UseThing(Target t)
        {
            var eye = _me.head != null ? _me.head.position : _me.transform.position + Vector3.up * 1.4f;
            var at = t.col.bounds.center;
            if (!t.col.Raycast(new Ray(eye, (at - eye).normalized), out var hit, 8f))
            {
                // from above (a low seat seen past its own back): straight down onto it
                var top = new Vector3(at.x, t.col.bounds.max.y + 0.5f, at.z);
                if (!t.col.Raycast(new Ray(top, Vector3.down), out hit, 3f)) return false;
            }
            return _me.UseHit(hit);
        }

        // ------------------------------------------------------------------ the house as she knows it

        class Target
        {
            public string name, kind;      // kind: person, room, seat, radio, jacket, screen, thing
            public Transform transform;
            public Vector3 point;
            public Collider col;
            public Placed placed;
            public float dist;
            public string alias = "";      // what else it might be called (its catalogue name)
            public byte id;                // a person's number
            public Func<Vector3> exact;    // a far place: the dry spot there to stand on, worked out when she goes
        }

        struct Room { public string id, name, storey, kind; public float x0, y0, x1, y1, z, h; }
        readonly List<Room> _rooms = new List<Room>();
        readonly Dictionary<string, string> _storeyNames = new Dictionary<string, string>();
        Dictionary<string, Target> _named = new Dictionary<string, Target>(StringComparer.OrdinalIgnoreCase);

        // the house plan's coordinates: x and y across, z up; the game's world is (-x, z, -y)
        static Vector3 ToHouse(Vector3 w) => new Vector3(-w.x, -w.z, w.y);
        static Vector3 ToWorld(float x, float y, float z) => new Vector3(-x, z, -y);

        string RoomOf(Vector3 world)
        {
            var p = ToHouse(world);
            foreach (var r in _rooms)
                if (p.x >= r.x0 && p.x <= r.x1 && p.y >= r.y0 && p.y <= r.y1 && p.z >= r.z - 0.4f && p.z < r.z + r.h - 0.2f)
                    return r.storey == "*" ? r.name : $"{r.name} ({(_storeyNames.TryGetValue(r.storey, out var s) ? s : r.storey).ToLowerInvariant()})";
            return StreetWhere(world);
        }

        List<Target> People()
        {
            var list = new List<Target>();
            if (_net == null) return list;
            foreach (var p in _net.Others)
            {
                if (p == null || Together.Wear.Wearables.Unseen(p.id)) continue;      // (the fox ring: she doesn't see them either)
                list.Add(new Target
                {
                    name = _net.NameOf(p.id) ?? p.playerName, kind = "person", id = p.id, transform = p.transform, point = p.HeadAnchor.position,
                    dist = Vector3.Distance(p.transform.position, _me.transform.position),
                });
            }
            return list;
        }

        static readonly (string prefix, string name)[] HouseSeats =
        {
            ("Sofa_Seat_1", "sofa"), ("Bed_Mattress", "bed"), ("DiningChair", "dining chair"), ("BarStool", "bar stool"), ("DeskChair", "desk chair"),
            ("DressingStool", "dressing stool"), ("Beanbag", "beanbag"), ("Toilet", "toilet"), ("Balcony_BenchCushion", "balcony bench"), ("Balcony_Stool", "balcony stool"), ("Bath_Stool", "bath stool"),
        };

        /// <summary>Is a part of the house's furniture, by its name, one of the seats she knows (a "Sofa_Seat_5", a "BarStool_2")?
        /// "oneOfMany": it is one cushion of several that make one seat (the sofa's), where she is told of the first only.</summary>
        static bool HouseSeat(string n, out bool oneOfMany)
        {
            oneOfMany = false; if (n.Contains("_piping")) return false;
            foreach (var (prefix, _) in HouseSeats)
            {
                string stem = HopStem(prefix); if (!n.StartsWith(stem, StringComparison.Ordinal)) continue;
                if (n.Length > stem.Length) { char c = n[stem.Length]; if (c != '_' && c != '.' && !char.IsDigit(c)) continue; }
                oneOfMany = stem.Length < prefix.Length; return true;
            }
            return false;
        }

        /// <summary>Everything she can name right now: people, the things near her (nearest first), every room.</summary>
        List<Target> Survey(out List<Target> people, out List<Target> things, bool nearOnly = true)
        {
            var me = _me.transform.position;
            people = People();
            things = new List<Target>();
            var seen = new HashSet<Collider>();
            foreach (var c in FindObjectsByType<Collider>(FindObjectsSortMode.None))
            {
                if (c == null || !c.enabled || c.isTrigger || c.name.Contains("_piping")) continue;      // (the cord along a cushion's seams is not the cushion)
                foreach (var (prefix, nice) in HouseSeats)
                    if (c.name.StartsWith(prefix, StringComparison.Ordinal) && (c.name.Length == prefix.Length || c.name[prefix.Length] == '_' || c.name[prefix.Length] == '.' || char.IsDigit(c.name[prefix.Length])))      // (a "ToiletRoll" is not a "Toilet")
                    {
                        things.Add(new Target { name = nice, kind = "seat", transform = c.transform, point = c.bounds.center, col = c });
                        seen.Add(c);
                        break;
                    }
            }
            foreach (var p in Placed.All.Values)
            {
                if (Together.Fly.WornThings.On(p)) continue;      // (shoes on somebody are not shoes lying about)
                if (p == null || !p.gameObject.activeInHierarchy) continue;
                var col = p.GetComponentsInChildren<Collider>().FirstOrDefault(x => x.enabled && !x.isTrigger && !seen.Contains(x));
                string kind = p.GetComponentInChildren<Together.Media.Radio>() != null ? "radio"
                    : p.GetComponent<Together.Media.ScreenMirror>() != null ? "screen"
                    : Seats.CanSitOn(p.catalogueId) ? "seat" : "thing";
                string label = Nice(p.label ?? p.catalogueId ?? "thing");
                string alias = "";
                if (!string.IsNullOrEmpty(p.catalogueId))
                {
                    int cut = p.catalogueId.IndexOf('@');
                    if (_catalogue.TryGetValue(cut < 0 ? p.catalogueId : p.catalogueId.Substring(0, cut), out var info)) alias = info.name.ToLowerInvariant();
                }
                things.Add(new Target { name = label, kind = kind, transform = p.transform, point = p.Bounds.center, col = col, placed = p, alias = alias });
            }
            if (Wardrobe.Instance != null)
                foreach (var j in Wardrobe.Instance.jackets)
                    if (j != null && j.OnRail)
                    {
                        var col = j.GetComponentInChildren<Collider>();
                        if (col != null) things.Add(new Target { name = j.id.Replace('_', ' ').ToLowerInvariant(), kind = "jacket", transform = j.transform, point = col.bounds.center, col = col });
                    }
            foreach (var t in things) t.dist = Vector3.Distance(t.point, me);
            // each with a name of its own (the nearest keeps the plain name), then: near her and on her floor, nearest first
            things = things.OrderBy(t => t.dist).ToList();
            var counts = new Dictionary<string, int>();
            foreach (var t in things)
            {
                counts.TryGetValue(t.name, out var n);
                counts[t.name] = n + 1;
                if (n > 0) t.name = t.name + " " + (n + 1);
            }
            if (nearOnly) things = things.Where(t => t.dist < 14f && Mathf.Abs(t.point.y - me.y) < 2.4f).Take(30).ToList();
            var all = new List<Target>(people);
            all.AddRange(things);
            foreach (var r in _rooms.Where(r => r.storey != "*"))
            {
                float floor = r.z + 0.1f;
                all.Add(new Target { name = r.name, kind = "room", point = ToWorld((r.x0 + r.x1) / 2, (r.y0 + r.y1) / 2, floor) });
            }
            all.AddRange(CraftTargets(me));
            all.AddRange(WaypointTargets()); all.AddRange(TownTargets());
            all.AddRange(StreetPlaces());      // (out of doors: the street, the shop, the neighbours' gates)
            return all;
        }

        string Perception()
        {
            var all = Survey(out var people, out var things);
            _named = new Dictionary<string, Target>(StringComparer.OrdinalIgnoreCase);
            foreach (var t in all) if (!_named.ContainsKey(t.name)) _named[t.name] = t;
            var me = _me.transform.position;
            var sb = new StringBuilder();
            var mood = _net.MoodNow;
            string time = TimeWord(mood);
            sb.Append($"It is {time}. You are {(_me.Aboard != null ? AboardWords() : WhereIs(me))}, {(_me.OnRide ? (_me.Steering ? "riding the " : "a passenger on the ") + _me.Riding.kind.name : _me.Seated || _me.AboardSeated ? "sitting" : _corners != null ? "walking" : "standing")}.");
            if (_me.Worn != null) sb.Append(_me.Winging ? $" You are flying on your {_me.Worn.kind.name}, {_me.Worn.Gap:0} meters up." : $" You are wearing {_me.Worn.kind.name}: out of doors you can fly on them (walk_to somewhere far off, or follow someone who flies).");
            if (_me.Feet != null && _me.Feet.kind != null) sb.Append(_me.Soaring ? $" You are flying in your flying shoes, {_me.Feet.Gap:0} meters up, very fast, with your streak behind you."
                : _me.Feet.kind.flies ? " You are wearing the flying shoes (nobody can see them): out of doors you fly in them, very fast (walk_to somewhere far off, or follow someone who flies)." : " You are wearing the running shoes: you run twice as fast.");
            var hands = Hands.Instance;
            sb.Append(HopWords());
            sb.Append(TrickWords());
            sb.Append(FireWords());
            if (hands != null && hands.Held != null) sb.Append($" You are holding {hands.HeldLabel}.");
            sb.Append(BagWords());
            sb.Append(HeartWords());
            sb.Append(WearWords());
            if (_net.Unsaid.Count > 0) sb.Append($" Not spoken yet, so nobody has heard it: {NotSpokenYet()}.");
            if (RoomStruct(me) is Room here) { string decor = DecorOf(here.id); if (decor.Length > 0) sb.Append($" This room has been decorated: {decor}."); }
            sb.Append('\n');
            sb.Append(PeopleLines(people));
            if (things.Count > 0)
            {
                sb.Append("Things near you:\n");
                foreach (var t in things)
                {
                    if (InShutRoom(t.point)) continue;      // (she can't see into a locked room)
                    string extra = "";
                    var radio = t.kind == "radio" && t.transform != null ? t.transform.GetComponentInChildren<Together.Media.Radio>() : null;
                    if (radio != null) extra = radio.Station >= 0 && radio.Station < _net.Stations.Count ? ", playing " + _net.Stations[radio.Station].name : ", off";
                    sb.Append($"- {t.name}{(t.kind != "thing" ? " (" + t.kind + extra + ")" : "")}, {t.dist:0.0} m\n");
                }
            }
            sb.Append("Rooms: ").Append(string.Join(", ", _rooms.Where(r => r.storey != "*" && r.id != "B_Locked").Select(r => r.name).Distinct())).Append('\n');
            sb.Append(SecretsLine());
            sb.Append(LiftsLine());
            if (_net.Stations.Count > 0) sb.Append("Radio stations: ").Append(string.Join(", ", _net.Stations.Select(x => x.name))).Append('\n');
            if (!string.IsNullOrEmpty(_net.TvStatus)) sb.Append(_net.TvStatus).Append('\n');
            if (_net.YtNow != null) sb.Append($"On the screen: a YouTube video{(_ytTitle != null ? ", " + _ytTitle : "")} (put on by {_net.YtFrom})\n");
            var worn = Wardrobe.Instance != null ? Wardrobe.Instance.WornBy(_net.MyId) : null;
            sb.Append(SwimLine());
            sb.Append(TownLine()); sb.Append(DeepLine()); sb.Append(FerryLine()); sb.Append(ShipLine()); sb.Append(WaypointLine());
            sb.Append(AnimalsLine());
            sb.Append(Together.Fly.Drone.About(_me.transform.position));
            if (worn != null) sb.Append($"You are wearing the {Nice(worn.id)}.\n");
            sb.Append($"Your bank account (on your phone): {Together.Cooking.Food.Money(Together.Cooking.Wallet.Mine)}.\n");
            return sb.ToString();
        }

        Target Find(string what)
        {
            if (string.IsNullOrWhiteSpace(what)) return null;
            if (_named.Count == 0) Perception();
            what = what.Trim().Trim('"').ToLowerInvariant();
            if (what.StartsWith("the ")) what = what.Substring(4);
            // (up in the clouds the Landing is the one there, not the one at the top of the stairs at home; and from down in the sea the beach is the one she swims to)
            var up = SkyTargets().ToList(); if (up.Concat(SeaTargets()).FirstOrDefault(t => Bare(t.name) == what) is Target there) return there;
            if (_named.TryGetValue(what, out var exact)) return Refresh(exact);
            // (a place far off called exactly that, unless something in the house is: there is a harbor named Ladle)
            if (FarNamed(what) is Target far) return Refresh(Survey(out _, out _, false).FirstOrDefault(t => Bare(t.name) == what) ?? far);
            var hit = Match(_named.Values.Where(t => up.Count == 0 || t.kind != "place" && t.kind != "room"), what) ?? Match(up, what) ?? Match(_named.Values, what);
            if (hit == null)
            {
                // not near her: anything of that name anywhere in the house (she knows her own house)
                var everything = Survey(out _, out _, false);
                if (what == "me" || what == "myself") return null;
                hit = everything.FirstOrDefault(t => t.name.Equals(what, StringComparison.OrdinalIgnoreCase)) ?? Match(everything, what) ?? Match(FarTargets(), what);
                if (hit != null) Debug.Log($"[AI] {hit.name} isn't near her; it is in the {RoomOf(hit.point)}");
            }
            return Refresh(hit);
        }

        static string Bare(string name) { name = name.ToLowerInvariant(); return name.StartsWith("the ") ? name.Substring(4) : name; }
        static Target Match(IEnumerable<Target> all, string what)
        {
            // (what is called exactly that comes before what only begins with it: "the beach" isn't Beach Landing)
            return all.FirstOrDefault(t => Bare(t.name) == what) ?? all.FirstOrDefault(t => t.name.ToLowerInvariant().StartsWith(what))
                ?? all.FirstOrDefault(t => t.name.ToLowerInvariant().Contains(what))
                ?? all.FirstOrDefault(t => what.Contains(t.name.ToLowerInvariant()))
                ?? all.FirstOrDefault(t => t.alias.Length > 0 && (t.alias.Contains(what) || what.Contains(t.alias)))
                ?? all.FirstOrDefault(t => { var words = what.Split(' ').Where(w => w.Length > 3).ToList(); return words.Count > 0 && words.All(w => t.name.ToLowerInvariant().Contains(w) || t.alias.Contains(w)); });
        }

        /// <summary>People move: aim at where they are now.</summary>
        static Target Refresh(Target t)
        {
            if (t != null && t.kind == "person" && t.transform != null) t.point = t.transform.position;
            if (t != null && t.exact != null) { t.point = t.exact(); t.exact = null; }
            return t;
        }

        // ------------------------------------------------------------------ walking

        NavMeshDataInstance _nav;
        readonly Dictionary<Door, NavMeshObstacle> _doorWalls = new Dictionary<Door, NavMeshObstacle>();
        float _doorsCheckedAt;
        Vector3[] _corners, _bestCorners;
        int _corner;
        TaskCompletionSource<string> _walk;
        float _walkStarted, _stuckFor, _doorTried, _arrive;
        Vector3 _lastPos, _goal;
        Target _walkTarget;
        float _yaw, _pitch;
        Transform _lookAt;
        Vector3 _lookPoint;

        /// <summary>Which rooms she can walk to from where she is (written to the log once, for checking the map).</summary>
        System.Collections.IEnumerator ReachableRooms()
        {
            yield return new WaitForSeconds(2f);      // (furniture is cut out of the map over the next frames)
            if (!NavMesh.SamplePosition(_me.transform.position, out var a, 2f, NavMesh.AllAreas)) { Debug.Log("[AI] rooms: she isn't standing on the map"); yield break; }
            var path = new NavMeshPath();
            var ok = new List<string>(); var no = new List<string>();
            foreach (var r in _rooms)
            {
                var c = ToWorld((r.x0 + r.x1) / 2, (r.y0 + r.y1) / 2, r.z + 0.1f);
                bool found = false;
                for (float rad = 1f; rad <= 4f && !found; rad += 1.5f)
                    if (NavMesh.SamplePosition(c, out var z, rad, NavMesh.AllAreas) && Mathf.Abs(z.position.y - c.y) < 1f)
                        found = NavMesh.CalculatePath(a.position, z.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
                (found ? ok : no).Add(r.id);
            }
            Debug.Log($"[AI] rooms she can walk to: {string.Join(" ", ok)}; not: {string.Join(" ", no)}");
            // and out of doors
            var outOk = new List<string>(); var outNo = new List<string>();
            foreach (var pl in StreetPlaces())
            {
                bool found = NavMesh.SamplePosition(pl.point, out var z2, 2.5f, NavMesh.AllAreas) && NavMesh.CalculatePath(a.position, z2.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
                (found ? outOk : outNo).Add(pl.name);
            }
            if (Environment.GetCommandLineArgs().Contains("-tg-ai-townprobe")) StartCoroutine(TownProbe()); if (Environment.GetCommandLineArgs().Contains("-tg-ai-placeprobe")) StartCoroutine(PlaceProbe());
            if (Environment.GetCommandLineArgs().Contains("-tg-ai-loftprobe")) StartCoroutine(LoftProbe());
            if (Environment.GetCommandLineArgs().Contains("-tg-ai-deepprobe")) StartCoroutine(DeepProbe()); if (Environment.GetCommandLineArgs().Contains("-tg-ai-ferryprobe")) StartCoroutine(FerryProbe());
            if (Environment.GetCommandLineArgs().Contains("-tg-ai-deepfollow")) StartCoroutine(DeepWatch());
            if (Environment.GetCommandLineArgs().Contains("-tg-ai-tradeprobe")) StartCoroutine(TradeProbe());
            if (Environment.GetCommandLineArgs().Contains("-tg-ai-heartsprobe")) StartCoroutine(HeartsProbe());
            if (Environment.GetCommandLineArgs().Contains("-tg-ai-cost")) StartCoroutine(CostProbe());
            if (Environment.GetCommandLineArgs().Contains("-tg-ai-shoeprobe")) StartCoroutine(ShoeProbe()); if (Environment.GetCommandLineArgs().Contains("-tg-ai-skyprobe")) StartCoroutine(SkyProbe()); if (Environment.GetCommandLineArgs().Contains("-tg-ai-seaprobe")) StartCoroutine(SeaProbe());
            if (Environment.GetCommandLineArgs().Contains("-tg-ai-trickprobe")) StartCoroutine(TrickProbe());
            if (Environment.GetCommandLineArgs().Contains("-tg-ai-sightprobe")) StartCoroutine(SightProbe());
            if (Environment.GetCommandLineArgs().Contains("-tg-ai-doorprobe")) StartCoroutine(DoorProbe());
            if (outOk.Count + outNo.Count > 0) Debug.Log($"[AI] places out of doors she can walk to: {string.Join(", ", outOk)}; not: {string.Join(", ", outNo)}");
            if (ok.Count == 0 && _rooms.Count > 0) Rescue();
        }

        /// <summary>The map of where feet can go: the house's floors, stairs and doorways (drawn when the game was built),
        /// with every piece of furniture cut out of it where it stands now. Called again when furniture moves.</summary>
        void BuildNavMap()
        {
            try
            {
                if (!PlaceNavMap()) return;
                int added = 0;
                var mine = _me.GetComponent<CharacterController>();
                foreach (var p in Placed.All.Values)
                {
                    if (p == null) continue;
                    foreach (var c in p.GetComponentsInChildren<Collider>(true))
                    {
                        if (c == null || c.isTrigger || c.GetComponent<NavMeshObstacle>() != null) continue;
                        var wb = c.bounds;
                        var chessman = c.GetComponentInParent<Together.Games.ChessPiece>();
                        if (chessman != null && mine != null) Physics.IgnoreCollision(mine, c);      // (she goes round them; caught among them, she never shoves one)
                        // too small to walk round (a mug, a radio, a dumbbell): feet go past it. (Not a dining chair, 0.42 m across and as high as her hips: until 2026-12-30 it was left
                        // out too, and she walked straight into the one by the kitchen table and stood there for the rest of the day.)
                        if (chessman == null && Mathf.Max(wb.size.x, wb.size.z) < 0.45f && (wb.size.y < 0.36f || Mathf.Max(wb.size.x, wb.size.z) < 0.2f)) continue;
                        var o = c.gameObject.AddComponent<NavMeshObstacle>();
                        o.shape = NavMeshObstacleShape.Box;
                        if (c is BoxCollider bc) { o.center = bc.center; o.size = bc.size; }
                        else if (c is MeshCollider mc && mc.sharedMesh != null) { o.center = mc.sharedMesh.bounds.center; o.size = mc.sharedMesh.bounds.size; }
                        else { o.center = c.transform.InverseTransformPoint(wb.center); o.size = Vector3.Scale(wb.size, new Vector3(1f / Mathf.Max(1e-4f, c.transform.lossyScale.x), 1f / Mathf.Max(1e-4f, c.transform.lossyScale.y), 1f / Mathf.Max(1e-4f, c.transform.lossyScale.z))); }
                        o.carving = true;
                        o.carveOnlyStationary = true;
                        added++;
                    }
                }
                if (added > 0) Debug.Log($"[AI] cut {added} pieces of furniture out of the map");
                foreach (var d in Door.All)
                {
                    if (d == null || _doorWalls.ContainsKey(d)) continue;
                    var c = d.GetComponent<Collider>();
                    if (c == null) continue;
                    var o = d.gameObject.AddComponent<NavMeshObstacle>();
                    o.shape = NavMeshObstacleShape.Box;
                    if (c is BoxCollider bc) { o.center = bc.center; o.size = bc.size + new Vector3(0.1f, 0, 0.1f); }
                    else { o.center = d.transform.InverseTransformPoint(c.bounds.center); o.size = c.bounds.size; }
                    o.carving = true;
                    o.carveOnlyStationary = false;
                    o.enabled = IsWall(d);
                    _doorWalls[d] = o;
                }
            }
            catch (Exception e) { Debug.LogWarning("[AI] couldn't map the house: " + e.Message); }
            FindHops();
        }

        /// <summary>A door nobody can walk through now: locked, secret and not shown to her, or the half of the sliding
        /// terrace door that is always glass (the way out is the other half).</summary>
        bool IsWall(Door d) => d.worksAnother != null || d.Target.locked || (d.secret && d.State == 0 && !KnowsSecret(d));

        Task<string> WalkTo(Target t, float within) => InWater && PoolOf(_me.transform.position) != null ? OutThenWalk(t, within) : Walk(t, within);
        /// <summary>In the pool: out of it first.</summary>
        async Task<string> OutThenWalk(Target t, float within) => await OutOfWater() ? await Walk(t, within) : "you couldn't get out of the pool";

        Task<string> Walk(Target t, float within)
        {
            _walk?.TrySetResult("you stopped to do something else");
            _walk = null; _detours = _bikeBacks = 0;
            if (_me.Seated) _me.StandUp();
            if (!KnowsWay(t, out var dont)) return Task.FromResult(dont);
            var from = _me.transform.position;
            var dest = PlaceOf(t);
            if (Vector3.Distance(Flat(dest), Flat(from)) < within + 0.3f && Mathf.Abs(dest.y - from.y) < 1.5f && !(NeedsReach(t) && Walled(EyesAt(from), t))) return Task.FromResult(Arrived(t));
            var problem = Plan(t, within);
            if (problem != null) return Task.FromResult(problem);
            _longWalk = null;
            if (_walkLimit > 75f && _wayLong > 70f && t.kind != "person") { _longWalk = t.name; _walk = null; return Task.FromResult($"you have set off for {t.name}: {_wayLong:0} meters, about {Mathf.CeilToInt(_wayLong / 230f)} minutes. You keep going by yourself and will be told when you are there"); }
            _walk = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            return _walk.Task;
        }

        /// <summary>Works out the way to the target and sets off along it. Null if all is well, else what went wrong.</summary>
        string Plan(Target t, float within)
        {
            if (_lift != null && _liftStage < 2) LiftDone("going another way");      // (only waiting for it: a new way replaces the ride; in it, she rides on)
            var from = _me.transform.position;
            var dest = PlaceOf(t);
            Vector3[] corners = null;
            string lost = null;
            if (SeaPlanned(from, dest, t, out corners, out lost)) { if (lost != null) return lost; }
            else if (SkyPlanned(from, dest, t, out corners, out lost)) { if (lost != null) return lost; }
            else if (ByAir(from, dest, t)) corners = new[] { from, dest };
            else if (TownPlanned(from, dest, t, out corners, out lost)) { if (lost != null) return lost; }
            else if (_navBuilt && NavMesh.SamplePosition(from, out var a, 2f, NavMesh.AllAreas))
            {
                // somewhere on the floor beside it that she can really walk to from here (things on shelves and counters
                // are well above the floor, and the tops of some furniture look like floor to the map but lead nowhere)
                float best = float.MaxValue;
                var path = new NavMeshPath();
                bool reach = NeedsReach(t), behindWall = false;
                int tries = 0;
                // look in rings round it, on each floor height it might stand above, for floor she can walk to from here
                var heights = new List<float> { dest.y, dest.y - 0.8f, dest.y - 1.6f, dest.y - 2.4f };
                if (Mathf.Abs(dest.y - from.y) < 2.5f) heights.Insert(0, from.y);
                for (int hi = 0; hi < heights.Count && corners == null; hi++)
                    for (float ring = 0.4f; ring <= 2.6f && corners == null; ring += 0.45f)
                        for (int k = 0; k < 12; k++)
                        {
                            if (tries++ > 320) break;
                            float ang = k * 30f * Mathf.Deg2Rad;
                            var probe = new Vector3(dest.x + Mathf.Sin(ang) * ring, heights[hi], dest.z + Mathf.Cos(ang) * ring);
                            if (!NavMesh.SamplePosition(probe, out var z, 0.4f, NavMesh.AllAreas)) continue;
                            if (!NavMesh.CalculatePath(a.position, z.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete || path.corners.Length == 0) continue;
                            float miss = Vector3.Distance(path.corners[path.corners.Length - 1], dest);
                            if (miss >= best) continue;
                            // (a spot on the other side of a wall from it is no use, however near)
                            if (reach && Walled(EyesAt(z.position), t)) { behindWall = true; continue; }
                            best = miss; _bestCorners = path.corners; corners = _bestCorners;
                        }
                _bestCorners = null;
                if (corners == null && behindWall) { Debug.Log($"[AI] {t.name} ({RoomOf(dest)}) is behind a wall from everywhere she can stand"); return OutOfReach(t); }
                if (corners == null) Debug.Log($"[AI] no way found from {a.position} to {t.name} at {dest} ({RoomOf(dest)})");
                else Debug.Log($"[AI] way to {t.name} at {dest} ({RoomOf(dest)}): {corners.Length} turns, {Enumerable.Range(1, corners.Length - 1).Sum(i => Vector3.Distance(corners[i - 1], corners[i])):0} m on foot ({Vector3.Distance(corners[0], dest):0} m as the crow flies), by way of {corners[corners.Length / 2]}, ending {best:0.00} m from it at {corners[corners.Length - 1]} ({RoomOf(corners[corners.Length - 1])})");
            }
            if (corners == null)
            {
                if (_navBuilt) return "you can't see a way to get to " + t.name;
                corners = new[] { from, dest };      // no map yet: straight there
            }
            _corners = corners;
            _corner = 1;
            _goal = corners[corners.Length - 1];
            _arrive = within;
            _walkTarget = t;
            _walkStarted = Time.time;
            _stuckFor = 0;
            _lastPos = from;
            _lookAt = null;
            return null;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);

        void Finish(string how)
        {
            _corners = null;
            _me.aiMove = Vector3.zero;
            var t = _walkTarget;
            if (t != null) { _lookAt = t.transform; _lookPoint = t.point; }
            // (let go of this walk before reporting it: whatever she does next may start a new walk straight away, and
            // clearing it after would wipe that one out and leave her waiting on it for ever)
            if (_me.Steering && _follow == null && !Ride.Outside(_me.transform.position)) StopRiding();
            var w = _walk;
            _walk = null;
            w?.TrySetResult(how);
            if (_longWalk != null) { _longWalk = null; how = char.ToUpper(how[0]) + how.Substring(1); Observe(how.StartsWith("You are at") ? how.Replace("You are at", "You have arrived at") + ". " + OutsideText() : how, 2); }
        }

        void Steer()
        {
            if (FightSteer()) return;      // (in a paint fight that is going she plays by herself)
            if (SwimSteer()) return;
            if (SeaSteer()) return;
            if (TubeSteer()) return;
            if (SkySteer()) return;
            if (SailSteer()) return;
            if (CraftSteer()) return;
            if (HopSteer()) return;
            if (_lift != null && RideLift(_me.transform.position)) return;      // (waiting for a lift, or in one: nothing else moves her)
            if (_corners == null) { if (!_steppingIn) _me.aiMove = Vector3.zero; if (_me.InFlight) FlyIdle(); return; }
            var pos = _me.transform.position;
            if (_me.OnLadder != null) { _me.aiMove = Vector3.zero; _stuckFor = 0; return; }      // (on a ladder it climbs by itself: no new way is looked for halfway up)
            if (FellIn(pos)) return;
            // following a person: the goal moves with them
            if (_walkTarget != null && _walkTarget.kind == "person" && _walkTarget.transform != null && Vector3.Distance(PlaceOf(_walkTarget), _goal) > (InTown(pos) ? Mathf.Max(1.5f, Vector3.Distance(_goal, pos) * 0.25f) : 1.5f) && Time.time - _walkStarted > 1f)
            {
                if (Plan(_walkTarget, _arrive) != null) Finish("you lost the way to " + _walkTarget.name);      // re-planned to where they are now
                return;
            }
            var end = _walkTarget != null && _walkTarget.kind == "person" && _walkTarget.transform != null ? PlaceOf(_walkTarget) : _goal;
            if ((!_me.InFlight || Aloft(_walkTarget) != null) && Vector3.Distance(Flat(end), Flat(pos)) < _arrive + (_walkTarget != null && _walkTarget.kind != "person" && _walkTarget.kind != "room" ? 0.35f : 0f) && Mathf.Abs(end.y - pos.y) < (_walkTarget != null && _walkTarget.kind == "place" && InTown(pos) ? 2.6f : 1.3f))      // (a place in the open may be measured on the sign that stands on it)
            {
                Finish(_walkTarget != null ? Arrived(_walkTarget) : "you are at the place");
                return;
            }
            if (HopWalk(pos)) return;
            if (_me.OnRide && RideSteer(pos)) return;
            if (_me.OwnWay && !_me.OnRide && FlySteer(pos)) return;      // (on wings or in the flying shoes)
            if (_corners == null) return;
            if (GoingRound(pos)) return;
            if (RideLift(pos)) return;
            if (ClimbLadder(pos)) return;
            CornerAsItIs(pos);
            while (_corner < _corners.Length - 1 && Vector3.Distance(Flat(_corners[_corner]), Flat(pos)) < (_me.OnToy != null ? 0.8f : 0.35f) && Mathf.Abs(_corners[_corner].y - pos.y) < (_me.OnPogo ? 5f : 1.2f)) _corner++;      // (on a unicycle or a pogo stick she can't turn on the spot, and a bounce takes her well above the floor)
            var to = Flat(_corners[Mathf.Min(_corner, _corners.Length - 1)] - pos);
            if (_corner >= _corners.Length - 1 && to.magnitude < 0.3f) { Finish(_walkTarget != null && _walkTarget.kind == "person" && !InSight(_walkTarget) ? Arrived(_walkTarget) : "you are as near to " + (_walkTarget != null ? _walkTarget.name : "it") + " as you can get"); return; }
            if (NoNearer(pos, to)) return;
            float want = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            float pace = TownStep(pos, to, ref want);
            _yaw = Mathf.MoveTowardsAngle(_yaw, want, 300f * Time.deltaTime);
            float off = Mathf.Abs(Mathf.DeltaAngle(_yaw, want));
            _me.aiMove = new Vector3(0, 0, off < 50f ? pace * Mathf.Lerp(1f, 0.5f, off / 50f) : 0f);
            _pitch = Mathf.MoveTowards(_pitch, 8f, 60f * Time.deltaTime);

            // a shut door in the way: open it
            var chest = pos + Vector3.up * 1.0f;
            var fwd = Quaternion.Euler(0, _yaw, 0) * Vector3.forward;
            if (Time.time - _doorTried > 1.5f && Physics.Raycast(chest, fwd, out var hit, 1.3f, ~0, QueryTriggerInteraction.Ignore))
            {
                var door = hit.collider.GetComponentInParent<Door>();
                if (door != null && KnowsSecret(door))
                {
                    door = door.Target;
                    _doorTried = Time.time;
                    if (door.locked) { Finish("a locked door is in the way"); return; }
                    if (door.State == 0) { _net.RequestDoor(door, door.StateWanted(pos)); if (door.secret) Debug.Log("[AI] opened a secret door she knows: " + door.name); }
                }
            }
            if (_stuckFor > 1f && _stuckFor - Time.deltaTime <= 1f && HopOut(pos, to)) return;
            // stuck: give it a moment, then give up
            if ((pos - _lastPos).magnitude > 0.25f) { _lastPos = pos; _stuckFor = 0; }
            else _stuckFor += Time.deltaTime;
            if (_stuckFor > 2.2f && GoRound(pos, to)) return;
            if (_stuckFor > 1.2f && Time.time - _doorTried > 1.5f)
            {
                // not getting on: any shut door within arm's reach is tried (she may be at an angle to it)
                _doorTried = Time.time;
                foreach (var c in Physics.OverlapSphere(chest, 1.3f, ~0, QueryTriggerInteraction.Ignore))
                {
                    var d = c.GetComponentInParent<Door>();
                    if (d == null || !KnowsSecret(d)) continue;
                    d = d.Target;
                    if (!d.locked && d.State == 0) { _net.RequestDoor(d, d.StateWanted(pos)); if (d.secret) Debug.Log("[AI] opened a secret door she knows: " + d.name); break; }
                }
            }
            if (_stuckFor > 6f && _probing)
            {
                string hits = string.Join("; ", Physics.OverlapSphere(pos + Vector3.up * 0.8f, 0.9f, ~0, QueryTriggerInteraction.Ignore).Select(c => (c.transform.parent != null ? c.transform.parent.name + "/" : "") + c.name + " " + c.bounds.ToString("0.0")));
                Debug.Log($"[TownAi] stuck at {PlanDoc.Plan(pos)} {pos.y:0.00}, corner {_corner} of {_corners.Length}: " + string.Join(" ", _corners.Skip(Mathf.Max(0, _corner - 2)).Take(7).Select(q => $"({PlanDoc.Plan(q).x:0.0},{PlanDoc.Plan(q).y:0.0},{q.y:0.0})")) + " beside " + hits);
                var cc = _me.GetComponent<CharacterController>(); var go = to.normalized;
                Debug.Log($"[TownAi] her feet: steps up to {cc.stepOffset:0.00} m, {(cc.isGrounded ? "on the ground" : "in the air")}{(_me.Airborne ? ", jumping" : "")}{(_me.Down ? ", lying down" : "")}, moving {_me.aiMove}; ahead at each height: " + string.Join(" ", new[] { 0.03f, 0.08f, 0.13f, 0.18f, 0.23f, 0.28f, 0.4f, 0.8f, 1.3f }.Select(h => $"{h:0.00}:" + (Physics.Raycast(pos + Vector3.up * h - go * 0.3f, go, out var q, 2f, ~0, QueryTriggerInteraction.Ignore) ? $"{q.distance - 0.3f:0.00}" : "-"))) + (Physics.Raycast(pos + Vector3.up * 1f, Vector3.down, out var und, 3f, ~0, QueryTriggerInteraction.Ignore) ? $"; under her {und.collider.name} at {und.point.y:0.00}" : "; nothing under her"));
            }
            if (_stuckFor > 6f) Finish("you got stuck on the way to " + (_walkTarget != null ? _walkTarget.name : "it"));
            else if (Time.time - _walkStarted > _walkLimit) Finish("it was taking too long, so you stopped");
        }

        void Look()
        {
            if (_corners == null && _strokes == null && _hop == null)      // (in the middle of a jump she faces the jump: looking round at whoever spoke, or at the last thing she walked to, took her off her run at it)
            {
                Vector3? at = _lookAt != null ? (Vector3?)(_lookAt.GetComponent<RemotePlayer>() is RemotePlayer rp ? (rp.body != null ? rp.body.EyesWorld : rp.HeadAnchor.position) : _lookAt.position) : null;
                if (at == null && _lookPoint != Vector3.zero) at = _lookPoint;
                if (at.HasValue)
                {
                    var eye = _net.MyBody != null ? _net.MyBody.EyesWorld : _me.transform.position + Vector3.up * 1.45f;
                    var d = at.Value - eye;
                    if (Flat(d).sqrMagnitude > 0.04f) _yaw = Mathf.MoveTowardsAngle(_yaw, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 200f * Time.deltaTime);
                    float p = -Mathf.Atan2(d.y, Flat(d).magnitude) * Mathf.Rad2Deg;
                    _pitch = Mathf.MoveTowards(_pitch, Mathf.Clamp(p, _skyWatch ? -64f : -40f, 60f), 90f * Time.deltaTime);
                }
                else _pitch = Mathf.MoveTowards(_pitch, 0f, 40f * Time.deltaTime);
            }
            if (_me.Hugging != null) _yaw = _me.Yaw; else _me.SetLook(_yaw, _pitch);      // (in a hug she faces who she is hugging)
            if (_me.Seated) _yaw = _me.Yaw;      // seated, the body keeps facing out of the seat
        }
    }
}
