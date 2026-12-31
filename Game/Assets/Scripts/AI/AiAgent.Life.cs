using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Net;
using Together.Player;
using Together.World;
using UnityEngine;

namespace Together.AI
{
    /// <summary>
    /// Her inner life: how she feels (rested or tired, glad of company or lonely, bored, curious), what she notices
    /// people doing, what she decides to do when left to herself, sleeping, following, and what she remembers from one
    /// visit to the next.
    /// </summary>
    public partial class AiAgent
    {
        // ------------------------------------------------------------------ how she feels

        float _energy = 0.9f, _lonely = 0.15f, _bored = 0.25f;
        readonly List<string> _curious = new List<string>();      // things she means to look into
        bool _asleep;
        float _lastEventAt, _lastThinkEnd, _lastUnpromptedSay = -999f, _nextInitiative = 40f, _obsAt;
        int _urgency;            // of what is waiting to be thought about: 0 nothing, 1 can wait, 2 soon, 3 now
        bool _speechWaiting, _selfTurn;

        string Feeling()
        {
            var parts = new List<string>();
            string mood = _net.MoodNow;
            parts.Add(_energy > 0.6f ? "rested" : _energy > 0.3f ? "a bit tired" : _energy > 0.14f ? "sleepy: you would like your bed soon" : "exhausted: you can hardly keep your eyes open and want to go to sleep right now (use sleep)");
            if (_lonely > 0.7f) parts.Add("lonely, wanting company");
            else if (_lonely < 0.25f && People().Any(p => p.dist < 8f && InSight(p))) parts.Add("glad of the company");
            if (_bored > 0.7f) parts.Add("bored, wanting something to do");
            else if (_bored < 0.3f) parts.Add("content");
            if ((mood == "night" || mood == "eerie") && _energy < 0.45f) parts.Add("it is night and your bed (in Her bedroom) is calling");
            var s = "You feel " + string.Join("; ", parts) + ".";
            if (_curious.Count > 0) s += " You are curious about: " + string.Join("; ", _curious.Take(4)) + ".";
            return s;
        }

        // ------------------------------------------------------------------ what she notices people doing

        class Seen
        {
            public bool known, seated, near, seen; public float size = 1f;
            public string room, carrying;
            public float lookT, lookSaidAt = -99f, nearSaidAt = -99f, movedAt = -99f;
            public Vector3 pos;
        }

        readonly Dictionary<byte, Seen> _seen = new Dictionary<byte, Seen>();
        readonly Dictionary<Together.Media.Radio, int> _radioWas = new Dictionary<Together.Media.Radio, int>();
        readonly Dictionary<string, float> _roomVisited = new Dictionary<string, float>();
        readonly Dictionary<string, HashSet<string>> _roomHad = new Dictionary<string, HashSet<string>>();
        readonly Dictionary<string, float> _layoutSaid = new Dictionary<string, float>();
        string _tvWas = "", _ytWas, _moodWas, _myRoom = "";
        float _senseAt, _myRadioAt = -99f, _joinedAt;
        Target _follow;
        float _followPlanAt;
        int _followFails;

        void LifeStart()
        {
            _joinedAt = Time.time;
            _nextInitiative = Time.time + 45f;
            LoadMemory();
            HouseLayout.Applied += OnLayout;
            // the host can wipe her memory while she is here (World Settings): she is told by name
            _net.EnvelopeReceived += (from, kind, header, data) =>
            {
                if (kind == "ai.forget" && from == Together.Net.RelayProtocol.HostId && this != null && string.Equals((header ?? "").Trim(), Name, StringComparison.OrdinalIgnoreCase)) ForgetEverything();
            };
        }

        /// <summary>Something she noticed (not said to her). matters: 1 can wait for a quiet moment, 2 worth a thought
        /// soon, 3 react now.</summary>
        void Observe(string what, int matters)
        {
            if (_asleep && matters < 3) return;
            _events.Add("[" + what + "]");
            if (_events.Count > 14) _events.RemoveAt(0);
            _urgency = Mathf.Max(_urgency, matters);
            _obsAt = Time.time;
            _lastEventAt = Time.time;
            _bored = Mathf.Max(0f, _bored - 0.08f * matters);
            Debug.Log($"[AI] noticed ({matters}): {what}");
        }

        /// <summary>A player did something (from the game): she notices if she could see or hear it.</summary>
        public void Saw(string who, Transform from, string what, int matters)
        {
            if (from == null) return;
            bool sees = from.GetComponent<RemotePlayer>() is RemotePlayer rp ? InSight(rp.id) && Vector3.Distance(from.position, _me.transform.position) < 40f : CanSee(from.position);
            if (!sees && !System.Text.RegularExpressions.Regex.IsMatch(what, @"\byou\b")) return;      // (what is done to her she notices, whoever it was)
            Observe(sees ? $"{who} {what}" : $"Somebody you didn't see {what}", matters);
            if (sees && matters >= 2 && _corners == null) _lookAt = from;
        }

        /// <summary>Would she notice something there (it: the thing itself, which is not in its own way)?</summary>
        bool CanSee(Vector3 where, Transform it = null)
        {
            var me = _me.transform.position;
            if (Mathf.Abs(where.y - me.y) > 2.4f || Vector3.Distance(where, me) > 16f) return false;
            return Indoors(me) && RoomOf(where) == RoomOf(me) || Clear(_me.EyePoint, where + Vector3.up * 0.3f, null, it);
        }

        bool CanHear(Vector3 where) => Mathf.Abs(where.y - _me.transform.position.y) < 2.6f && Vector3.Distance(where, _me.transform.position) < 13f;

        void Sense()
        {
            var me = _me.transform.position;
            // where she is: rooms she has been in, and what has changed in them since
            string room = RoomOf(me);
            if (room != _myRoom)
            {
                _myRoom = room;
                _roomVisited[room] = Time.time;
                _bored = Mathf.Max(0f, _bored - 0.12f);
                var here = new HashSet<string>(ThingsIn(room).Where(t => t.placed != null && !t.placed.CameWith).Select(t => t.placed.key));
                if (_roomHad.TryGetValue(room, out var before))
                {
                    var fresh = ThingsIn(room).Where(t => t.placed != null && !t.placed.CameWith && !before.Contains(t.placed.key) && t.placed.key != _myLastHeld).Select(t => t.name).Take(4).ToList();
                    if (fresh.Count > 0) Observe($"Since you were last in the {room}, there is something new here: {string.Join(", ", fresh)}", 1);
                }
                _roomHad[room] = here;
                _curious.RemoveAll(c => c.Contains(room));
            }

            LookAbout();
            foreach (var rp in _net.Others)
            {
                if (rp == null) continue;
                if (!_seen.TryGetValue(rp.id, out var s)) _seen[rp.id] = s = new Seen();
                string name = _net.NameOf(rp.id) ?? rp.playerName;
                var pos = rp.transform.position;
                bool see = InSight(rp.id), saw = s.seen;
                string theirRoom = see ? RoomOf(pos) : s.room;      // (where somebody goes whom she doesn't see, she doesn't know)
                s.seen = see;
                float dist = Vector3.Distance(pos, me);
                if (s.known)
                {
                    if (rp.Seated != s.seated && see)
                        Observe(rp.Seated ? $"{name} sat down{SeatUnder(pos)}" : $"{name} stood up", 1);
                    if (theirRoom != s.room)
                    {
                        // (rooms only: out of doors somebody comes into sight, LookAbout)
                        if (theirRoom == _myRoom) { if (Indoors(pos)) Observe($"{name} came into the {theirRoom}", 2); }
                        else if (s.room == _myRoom && saw && Indoors(me)) Observe($"{name} left the {s.room}, and is {WhereIs(pos)} now", _follow != null && _follow.transform == rp.transform ? 1 : 2);
                    }
                    if (rp.carrying != s.carrying && see)
                    {
                        if (!string.IsNullOrEmpty(rp.carrying)) Observe($"{name} picked up {LabelOf(rp.carrying)}{(IsWeight(rp.carrying) ? " (lifting weights)" : "")}", 2);
                        else if (!string.IsNullOrEmpty(s.carrying)) Observe($"{name} put down {LabelOf(s.carrying)}", 1);
                    }
                    if ((pos - s.pos).magnitude > 0.12f) s.movedAt = Time.time;
                    bool near = see && dist < 1.5f && Mathf.Abs(pos.y - me.y) < 1.5f;
                    // (only when it is they who walked up: not when she has just walked over to them)
                    if (near && !s.near && _corners == null && Time.time - _lastWalkedAt > 3f && Time.time - s.movedAt < 1.5f && Time.time - s.nearSaidAt > 30f) { s.nearSaidAt = Time.time; Observe($"{name} came right up to you", 2); }
                    s.near = near;
                    if (see && rp.size > s.size * 1.8f) { Observe(rp.size > 1.9f * 4f ? $"{name} has grown again: they are {rp.size:0} times their own size now, {rp.size * 1.6f:0} meters tall" : $"{name} ate a moonring mushroom and has grown to {rp.size:0} times their own size", 2); s.size = rp.size; }
                    else if (rp.size < 1.05f) s.size = 1f;
                    // looking at her for a while
                    var eyes = rp.HeadAnchor.position;
                    var gaze = Quaternion.Euler(rp.LookPitch, rp.transform.eulerAngles.y, 0) * Vector3.forward;
                    var toMe = (me + Vector3.up * 1.3f) - eyes;
                    bool looking = see && dist < 7f && dist > 0.6f && Vector3.Angle(gaze, toMe) < 10f;
                    s.lookT = looking ? s.lookT + 0.5f : 0f;
                    if (s.lookT > 3f && Time.time - s.lookSaidAt > 60f) { s.lookSaidAt = Time.time; Observe($"{name} is looking at you", 2); }
                }
                s.known = true; s.seated = rp.Seated; s.room = theirRoom; s.carrying = rp.carrying; s.pos = pos;
            }

            // radios she can hear
            foreach (var radio in Together.Media.Radio.All)
            {
                if (radio == null) continue;
                bool had = _radioWas.TryGetValue(radio, out var was);
                if (had && was != radio.Station && Time.time - _myRadioAt > 4f && CanHear(radio.transform.position))
                {
                    string st = radio.Station >= 0 && radio.Station < _net.Stations.Count ? _net.Stations[radio.Station].name : null;
                    Observe(st != null ? $"The {radio.label.ToLowerInvariant()} started playing {st}" : $"The {radio.label.ToLowerInvariant()} went quiet", 2);
                }
                _radioWas[radio] = radio.Station;
            }
            // what's on the screens
            string tv = _net.TvStatus ?? "";
            if (tv != _tvWas) { _tvWas = tv; if (tv.Length > 0 && Time.time - _joinedAt > 8f) Observe(tv, 2); }
            if (_net.YtNow != _ytWas)
            {
                _ytWas = _net.YtNow;
                if (_ytWas != null) LookUpVideo(_ytWas, _net.YtFrom);
            }
            string mood = _net.MoodNow;
            if (mood != _moodWas) { if (_moodWas != null) Observe("The light has changed: it is now " + TimeWord(mood), 1); _moodWas = mood; }
        }

        static string TimeWord(string mood) => mood == "day" ? "daytime" : mood == "dusk" ? (Together.World.DayCycle.DawnNow ? "early morning, the sun just coming up" : "evening") : mood == "night" ? "night" : mood == "eerie" ? "a strange, eerie night" : "daytime";

        string _ytTitle;

        /// <summary>The title of a YouTube video someone put on (asked of YouTube by the video's id), so she knows what is on.</summary>
        async void LookUpVideo(string id, string who)
        {
            string title = null;
            try
            {
                var json = await Http.GetStringAsync("https://www.youtube.com/oembed?format=json&url=" + Uri.EscapeDataString("https://www.youtube.com/watch?v=" + id));
                var j = JObject.Parse(json);
                title = $"\"{(string)j["title"]}\" by {(string)j["author_name"]}";
            }
            catch (Exception) { }
            if (this == null) return;
            _ytTitle = title;
            Observe($"{who} put a YouTube video on the screen{(title != null ? ": " + title : "")}", 2);
        }

        string LabelOf(string key)
        {
            if (key != null && Placed.All.TryGetValue(key, out var p) && p != null) return "the " + Nice(p.label ?? p.catalogueId ?? "thing");
            return "something";
        }

        static bool IsWeight(string key)
        {
            if (key == null || !Placed.All.TryGetValue(key, out var p) || p == null) return false;
            string id = p.catalogueId ?? "";
            return id.StartsWith("dumbbell_neoprene") || id.StartsWith("dumbbell_iron") || id.StartsWith("kettlebell") || id.StartsWith("barbell") || id.StartsWith("weight_plate");
        }

        string SeatUnder(Vector3 pos)
        {
            var seat = AllThings().Where(t => t.kind == "seat").OrderBy(t => Vector3.Distance(t.point, pos)).FirstOrDefault();
            return seat != null && Vector3.Distance(seat.point, pos) < 1.6f ? " on the " + seat.name : "";
        }

        /// <summary>What a person is doing, as she would see it.</summary>
        string Activity(RemotePlayer rp)
        {
            var parts = new List<string>();
            var rides = RidingWords(rp) ?? CraftWords(rp) ?? SwimmingWords(rp) ?? TrickWords(rp);
            if (rides != null) parts.Add(rides);
            else if (rp.Seated) parts.Add("sitting" + SeatUnder(rp.transform.position));
            else parts.Add("standing");
            if (!string.IsNullOrEmpty(rp.carrying)) parts.Add((IsWeight(rp.carrying) ? "lifting " : "holding ") + LabelOf(rp.carrying));
            else if (rp.HandsOut) parts.Add("doing something with their hands");
            var game = GamesActivity(rp);      // playing pool or chess, holding a paint gun, covered in paint
            if (game != null) parts.Add(game);
            var eyes = rp.HeadAnchor.position;
            var gaze = Quaternion.Euler(rp.LookPitch, rp.transform.eulerAngles.y, 0) * Vector3.forward;
            var toMe = (_me.transform.position + Vector3.up * 1.3f) - eyes;
            if (Vector3.Angle(gaze, toMe) < 10f && toMe.magnitude < 8f) parts.Add("looking at you");
            else if (Physics.Raycast(eyes + gaze * 0.3f, gaze, out var hit, 9f, ~0, QueryTriggerInteraction.Ignore))
            {
                var p = hit.collider.GetComponentInParent<Placed>();
                if (p != null && p.key != rp.carrying) parts.Add("looking at the " + Nice(p.label ?? p.catalogueId ?? "thing"));
            }
            return string.Join(", ", parts);
        }

        /// <summary>The house being rearranged (only the host can): she notices what appears, moves or goes near her, and
        /// grows curious about new things elsewhere.</summary>
        void OnLayout(HouseLayout.State s)
        {
            if (this == null || s == null || s.key == null) return;
            if (!_arrived || Time.time - _joinedAt < 30f) { _knownKeys.Add(s.key); _navDirtyAt = Mathf.Max(_navDirtyAt, Time.time + 3f); return; }      // the house as it is when she arrives is not news
            if (_layoutSaid.TryGetValue(s.key, out var at) && Time.time - at < 4f) return;
            if (Hands.Instance != null && Hands.Instance.Held != null && Hands.Instance.Held.key == s.key) return;      // her own doing
            if (Time.time - _myPlacedAt < 6f || s.key == _myLastHeld) return;
            foreach (var rp in _net.Others) if (rp != null && rp.carrying == s.key) return;                               // carried by hand: seen as that
            _layoutSaid[s.key] = Time.time;
            _navDirtyAt = Time.time + 3f;
            byte by = HouseLayout.By;
            if (by == MyNetId) { _knownKeys.Add(s.key); return; }      // her own doing
            Placed.All.TryGetValue(s.key, out var p);
            string label = p != null ? Nice(p.label ?? p.catalogueId ?? "thing") : Nice((s.id ?? "thing").Replace("clone:F:", ""));
            string room = WhereIs(s.pos);
            bool here = s.present ? CanSee(s.pos, p != null ? p.transform : null) : (p != null && CanSee(p.transform.position, p.transform));
            bool isNew = s.present && !_knownKeys.Contains(s.key) && !Placed.CameWithAHouse(s.key);
            _knownKeys.Add(s.key);
            // gathered up and told in one go once the rearranging pauses (moving a room's worth of things is one
            // piece of news, not twenty)
            if (!s.present) { if (here) Gather(by, $"took the {label} away", $"the {label} has gone"); return; }
            if (here) Gather(by, isNew ? $"put a {label} {room}" : $"moved the {label}", isNew ? $"there is now a {label} {room}" : $"the {label} has moved");
            else if (isNew)
            {
                string c = $"a new {label} {room}";
                if (!_curious.Contains(c)) { _curious.Add(c); if (_curious.Count > 6) _curious.RemoveAt(0); }
            }
        }

        readonly List<(byte by, string what)> _layoutNews = new List<(byte, string)>();
        float _layoutTellAt = -1f;

        /// <summary>News of something changed near her, and whose doing it was. Nobody's: told as it is, without a name.</summary>
        void Gather(byte by, string what, string byNobody)
        {
            var news = (by, by == HouseLayout.Nobody ? byNobody : what);
            if (!_layoutNews.Contains(news)) _layoutNews.Add(news);
            _layoutTellAt = Time.time + 8f;
        }

        void LayoutTellTick()
        {
            if (_layoutTellAt < 0 || Time.time < _layoutTellAt) return;
            _layoutTellAt = -1f;
            if (_layoutNews.Count == 0) return;
            foreach (var g in _layoutNews.GroupBy(x => x.by))
            {
                var all = g.Select(x => x.what).ToList();
                string list = string.Join(", ", all.Take(4)) + (all.Count > 4 ? $" and {all.Count - 4} more things" : "");
                Observe(g.Key == HouseLayout.Nobody ? $"Near you, {list} (you didn't see anyone do it: don't blame anybody)" : $"{_net.NameOf(g.Key) ?? "Someone"}, near you, {list}", 1);
            }
            _layoutNews.Clear();
        }

        readonly HashSet<string> _knownKeys = new HashSet<string>();
        Placed _mapHeld;
        float _fpsAt, _fpsWorst;
        int _fpsFrames;
        float _letGoAt = -99f;
        float _myPlacedAt = -99f, _lastWalkedAt = -99f;
        string _myLastHeld;

        // ------------------------------------------------------------------ her own time, following, sleep

        void LifeUpdate()
        {
            float dt = Time.deltaTime;
            var people = People();
            bool company = people.Any(p => p.dist < 8f && Mathf.Abs(p.transform.position.y - _me.transform.position.y) < 2.4f && InSight(p));
            string mood = _net.MoodNow;
            bool night = mood == "night" || mood == "eerie";
            // tiredness is only for a house with nobody at home: while any person is at their game she is wide awake
            bool quiet = !SomebodyUp(out var up);
            if (quiet != _quiet)
            {
                _quiet = quiet; _saidNight = false;
                Debug.Log(quiet ? "[AI] nobody is at their game: she may get sleepy now" : $"[AI] {up} is here: wide awake");
                if (quiet && _testEnergy >= 0f) _energy = _testEnergy;
            }
            if (!quiet) _energy = 1f;
            else if (_asleep) _energy = Mathf.Min(1f, _energy + dt / 240f);
            else _energy = Mathf.Max(0f, _energy - dt / (_me.Seated ? 4200f : 1800f) * (night ? 4f : 1f));
            if (_corners != null) _lastWalkedAt = Time.time;
            var holding = Hands.Instance != null ? Hands.Instance.Held : null;
            if (holding != null) { _myLastHeld = holding.key; _myPlacedAt = Time.time; _letGoAt = Time.time; }
            // what she carries must not cut the floor out of her own map from under her feet
            if (holding != _mapHeld)
            {
                if (_mapHeld != null) foreach (var o in _mapHeld.GetComponentsInChildren<UnityEngine.AI.NavMeshObstacle>(true)) o.enabled = true;
                if (holding != null) foreach (var o in holding.GetComponentsInChildren<UnityEngine.AI.NavMeshObstacle>(true)) o.enabled = false;
                _mapHeld = holding;
            }
            _lonely = company ? Mathf.MoveTowards(_lonely, 0f, dt / 50f) : Mathf.MoveTowards(_lonely, 1f, dt / (people.Count > 0 ? 600f : 1500f));
            if (Time.time - _lastEventAt > 25f && !_asleep) _bored = Mathf.Min(1f, _bored + dt / 240f);
            if (_knownKeys.Count == 0 && Time.time - _joinedAt > 12f) foreach (var k in Placed.All.Keys) _knownKeys.Add(k);

            if (Time.time > _senseAt && _arrived) { _senseAt = Time.time + 0.5f; Sense(); }
            // how smoothly her copy of the game is running (her voice is sent from it)
            _fpsFrames++;
            if (Time.unscaledDeltaTime > _fpsWorst) _fpsWorst = Time.unscaledDeltaTime;
            if (Time.unscaledTime > _fpsAt)
            {
                if (_fpsAt > 0) Debug.Log($"[AI] her game ran at {_fpsFrames / 30f:0} frames a second over the last half minute; longest single frame {_fpsWorst * 1000f:0} ms");
                _fpsAt = Time.unscaledTime + 30f; _fpsFrames = 0; _fpsWorst = 0;
            }
            FollowTick();
            FireTick();

            if (_asleep)
            {
                // asleep because nobody was about: up again when somebody is. Sent to bed by someone: she has her sleep out.
                if (!quiet && !_sentToBed) Wake($"{up} is about again, and you wake up, wide awake.");
                else if (!quiet && !night && Time.time - _sleptAt > 240f) Wake("You have slept enough and wake up, rested.");
                if (!_me.Seated) _asleep = false;
                if (Time.time > _sleepFaceAt) { _sleepFaceAt = Time.time + 20f; _net.Face("sleep", 30f); }
                return;
            }
            // too tired to stay up: she takes herself to bed, whatever she was saying about not being sleepy
            if (quiet && _energy < 0.07f && !_thinking && _arrived && !_busy && Time.time - _lastHeardAt > 12f && Time.time > _quietUntil) { TakeHerselfToBed(); return; }
            // time to herself: when nothing is asking for her attention, she decides what to do
            if (!_thinking && _arrived && _events.Count == 0 && Time.time > _nextInitiative && Time.time > _quietUntil && Time.time - _lastHeardAt > 10f)
            {
                _nextInitiative = Time.time + (company ? UnityEngine.Random.Range(35f, 70f) : UnityEngine.Random.Range(60f, 110f));
                _events.Add(InitiativeNote(people, company, night));
                _urgency = 2;
                _obsAt = Time.time - 10f;
            }
        }

        bool _quiet, _sentToBed, _saidNight;
        float _sleptAt, _bedAskedAt = -999f, _testEnergy = -1f;

        /// <summary>Is any person (not a companion) here and at their game?</summary>
        bool SomebodyUp(out string who)
        {
            who = null;
            foreach (var p in _net.Others)
            {
                if (p == null || _net.IsAway(p.id)) continue;
                string name = _net.NameOf(p.id) ?? p.playerName;
                if (name == null || IsCompanion(name)) continue;
                who = name;
                return true;
            }
            return false;
        }

        float _sleepFaceAt, _lastHeardAt = -99f;

        string InitiativeNote(List<Target> people, bool company, bool night)
        {
            var me = _me.transform.position;
            var ideas = new List<string>();
            if (night && _energy < 0.3f) return "[You are very sleepy and it is night. Time for bed, unless something better is going on.]";
            var everybody = people; people = everybody.Where(InSight).ToList();      // (what people are doing she knows of those she sees)
            if (_follow != null) return $"[You are still keeping {_follow.name} company. Anything you want to do or ask, seeing what they are doing?]";
            if (company)
            {
                var nearest = people.OrderBy(p => p.dist).First();
                var rp = nearest.transform.GetComponent<RemotePlayer>();
                ideas.Add($"{nearest.name} is near ({(rp != null ? Activity(rp) : "there")}): you could take an interest in what they're doing, join in, or leave them to it");
            }
            else if (everybody.Count > 0 && _lonely > 0.5f)
            {
                var someone = everybody.OrderByDescending(p => InSight(p)).ThenByDescending(p => Of(p.id).knownAt).First();
                ideas.Add(InSight(someone) ? $"you have been on your own for a while, and you can see {someone.name}, {Off(someone.dist)} away: you could go over"
                    : $"you haven't seen anyone for a while: {someone.name} is about somewhere ({LastKnown(someone)}); you could go and look for them, or text them");
            }
            var rideIdea = RideIdea(people);
            if (rideIdea != null) ideas.Add(rideIdea);
            var trickIdea = TrickIdea(people);
            if (trickIdea != null) ideas.Add(trickIdea);
            var swimIdea = SwimIdea(people);
            if (swimIdea != null) ideas.Add(swimIdea);
            if (_curious.Count > 0) ideas.Add("go and look at " + _curious[0]);
            PhoneHook();
            var phoneIdea = PhoneInitiative(people);
            if (phoneIdea != null) ideas.Add(phoneIdea);
            if (UnityEngine.Random.value < 0.25f) ideas.Add("look at what's new in the house's apps on your phone (phone_app_read: forum, news, feed, videos) and join in if something catches your eye");
            var radio = AllThings().Where(t => t.kind == "radio" && Mathf.Abs(t.point.y - me.y) < 2.4f).OrderBy(t => t.dist).FirstOrDefault();
            if (radio != null)
            {
                var r = radio.transform.GetComponentInChildren<Together.Media.Radio>();
                ideas.Add(r != null && r.Station >= 0 ? $"the {radio.name} is playing: you could dance" : $"put some music on the {radio.name}");
            }
            var weight = AllThings().FirstOrDefault(t => t.placed != null && IsWeight(t.placed.key));
            if (weight != null && _energy > 0.5f) ideas.Add($"try the weights ({weight.name}, {WhereIs(weight.point)})");
            var stale = _rooms.Where(r => r.storey != "*" && r.id != "B_Locked" && r.kind != "hall")
                .Select(r => r.name).Distinct().OrderBy(n => _roomVisited.TryGetValue(RoomNameWithStorey(n), out var t) ? t : -UnityEngine.Random.value).FirstOrDefault();
            if (stale != null) ideas.Add($"wander to the {stale}, where you haven't been for a while");
            if (!string.IsNullOrEmpty(_net.TvStatus) || _net.YtNow != null) ideas.Add("go and watch what is on the screen");
            if (_energy < 0.45f) ideas.Add("sit down somewhere comfortable for a rest");
            // a few of them, in a different order each time, so she doesn't always pick the first
            ideas = ideas.OrderBy(_ => UnityEngine.Random.value).Take(4).ToList();
            return "[You have a moment to yourself. " + Feeling() + " Some things you could do: " + string.Join("; ", ideas) +
                   ". Do one thing you feel like (or something else entirely, or nothing). Only talk if someone is near enough to hear and you have something worth saying.]";
        }

        string RoomNameWithStorey(string name)
        {
            foreach (var r in _rooms) if (r.name == name) return r.storey == "*" ? r.name : $"{r.name} ({(_storeyNames.TryGetValue(r.storey, out var s) ? s : r.storey).ToLowerInvariant()})";
            return name;
        }

        void FollowTick()
        {
            if (_follow == null || _follow.transform == null) { _follow = null; return; }
            if (_walk != null || _steppingIn || _busy || Time.time < _followPlanAt) return;
            if (FollowAboard()) return;
            var me = _me.transform.position;
            var them = PlaceOf(_follow);
            float d = Vector3.Distance(Flat(them), Flat(me));
            bool otherFloor = Mathf.Abs(them.y - me.y) > 1.4f;
            if (_corners != null) return;      // on her way
            if (d < (_me.OnRide ? 4f : 2.4f) && !otherFloor) { _lookAt = _follow.transform; return; }
            if (_me.Seated) { if (d < 4.5f && !otherFloor) return; _me.StandUp(); }
            _followPlanAt = Time.time + 0.6f;
            if (_me.OnRide && !_me.Steering) { _lookAt = _follow.transform; return; }      // (on behind them already)
            var why = Plan(_follow, _me.OnRide ? 3f : 1.7f); if (why != null)
            {
                if (++_followFails >= 4) { Observe(why.Contains("up in the sky") ? $"You have stopped following {_follow.name}: {why}" : $"You have lost track of {_follow.name} and stopped following", 1); _follow = null; _followFails = 0; }
            }
            else _followFails = 0;
        }

        bool _busy;      // in the middle of something with her hands or body

        async void TakeHerselfToBed()
        {
            _thinking = _offToBed = true;
            try
            {
                Debug.Log("[AI] too tired to stay up: going to bed");
                if (!_saidNight && People().Any(x => x.dist < 10f)) SayTool("It's gone quiet. I'm going to bed. Night!");
                _saidNight = true;
                _net.Face("relaxed", 6f);
                var result = await Do("sleep", new JObject());
                Debug.Log("[AI] sleep: " + result);
                _history.Add(new JObject { ["role"] = "user", ["content"] = "[Nobody was about and it had got late for you, so you took yourself off to bed: " + result + "]" });
                if (!_asleep) _energy = 0.4f;      // no bed to be had: try again in a good while
            }
            catch (Exception e) { Debug.LogWarning("[AI] couldn't get to bed: " + e.Message); _energy = 0.4f; }
            finally { _thinking = _offToBed = false; _lastThinkEnd = Time.time; }
        }

        void Sleep()
        {
            _asleep = true;
            _sentToBed = !_quiet;
            _sleptAt = Time.time;
            _follow = null;
            _sleepFaceAt = 0;
            Debug.Log("[AI] asleep");
        }

        void Wake(string why)
        {
            if (!_asleep) return;
            _asleep = false;
            _net.Face("neutral", 1f);
            _events.Add("[" + why + "]");
            _urgency = 2;
            _obsAt = Time.time;
            Debug.Log("[AI] woke: " + why);
        }

        // ------------------------------------------------------------------ what she remembers, from one visit to the next

        JObject _memory = new JObject { ["people"] = new JObject(), ["notes"] = new JArray(), ["story"] = new JArray() };
        readonly HashSet<string> _metThisTime = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string MemoryPath => Path.Combine(AiSpawner.Folder, new string(Name.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant() + "-memory.json");

        void LoadMemory()
        {
            try
            {
                if (File.Exists(MemoryPath)) _memory = JObject.Parse(File.ReadAllText(MemoryPath));
                foreach (var k in new[] { "people" }) if (_memory[k] == null) _memory[k] = new JObject();
                foreach (var k in new[] { "notes", "story" }) if (_memory[k] == null) _memory[k] = new JArray();
                // everything kept, for good, to come back by meaning (the file above holds who she knows and the latest of it)
                _store = MemoryStore.For(Name);
                _store.Import(_memory);
                Debug.Log($"[AI] memory: {((JObject)_memory["people"]).Count} people known, {((JArray)_memory["notes"]).Count} notes, {((JArray)_memory["story"]).Count} parts of the story so far");
            }
            catch (Exception e) { Debug.LogWarning("[AI] couldn't read her memory: " + e.Message); }
        }

        MemoryStore _store;
        string _recalled = "";

        /// <summary>Back to nothing: every memory (people, notes, her story, what she had found out), and the whole of the
        /// conversation so far. She goes on from here as someone who has only just arrived.</summary>
        public void ForgetEverything()
        {
            _thinkGen++;      // (a thought under way is dropped: it was about what is now forgotten)
            _thinking = false;
            _memory = new JObject { ["people"] = new JObject(), ["notes"] = new JArray(), ["story"] = new JArray() };
            SaveMemory();
            (_store ?? MemoryStore.For(Name)).Clear();
            _history.Clear(); _events.Clear(); _pics.Clear();
            _recalled = "";
            _metThisTime.Clear(); _pendingKnows.Clear();
            _talkingWith = null; _lastOtherSpoke = null; _aiTurns = 0;
            Debug.Log("[AI] her memory and the conversation so far have been wiped: she starts from nothing");
        }

        /// <summary>What is already in front of her from her memory (the latest of it): not to be brought back twice.</summary>
        HashSet<string> RecentMemories()
        {
            var story = (JArray)_memory["story"]; var notes = (JArray)_memory["notes"];
            return new HashSet<string>(story.Skip(Math.Max(0, story.Count - 5)).Concat(notes.Skip(Math.Max(0, notes.Count - 14))).Select(x => (string)x["text"] ?? ""));
        }

        string Recalled() => string.IsNullOrEmpty(_recalled) ? "" : "What comes back to you just now (older memories that this moment brings to mind; they may or may not matter):\n" + _recalled + "\n";

        async System.Threading.Tasks.Task<string> RecallFor(string about)
        {
            if (_store == null || _store.Count == 0) return "you have nothing kept in memory yet";
            string found = await _store.RecallText(about, 8);
            return found.Length == 0 ? "nothing comes back to you about that" : "what comes back to you:\n" + found;
        }

        void SaveMemory()
        {
            using var savingHere = Hitches.Took("saving", "a companion's memory"); try
            {
                Directory.CreateDirectory(AiSpawner.Folder);
                File.WriteAllText(MemoryPath, _memory.ToString(Formatting.Indented));
            }
            catch (Exception e) { Debug.LogWarning("[AI] couldn't save her memory: " + e.Message); }
        }

        /// <summary>Someone is in the house: count the visit (once a session), and say how well she knows them.</summary>
        string Knows(string name)
        {
            var people = (JObject)_memory["people"];
            var p = people[name] as JObject;
            string today = DateTime.Now.ToString("yyyy-MM-dd");
            string line;
            if (p == null) line = "new to you: you have never met before";
            else
            {
                int visits = (int?)p["visits"] ?? 1;
                string last = (string)p["last"] ?? today;
                int days = DateTime.TryParse(last, out var d) ? (int)(DateTime.Now.Date - d.Date).TotalDays : 0;
                line = $"you know them: here {visits} time{(visits == 1 ? "" : "s")} before, last {(days == 0 ? "earlier today" : days == 1 ? "yesterday" : days + " days ago")}";
            }
            if (_metThisTime.Add(name))
            {
                if (p == null) people[name] = p = new JObject { ["visits"] = 0, ["first"] = today };
                p["visits"] = ((int?)p["visits"] ?? 0) + 1;
                p["last"] = today;
                _pendingKnows[name] = line;
                SaveMemory();
            }
            return _pendingKnows.TryGetValue(name, out var kept) ? kept : line;
        }

        readonly Dictionary<string, string> _pendingKnows = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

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
                sb.Append("What has happened before (your memory):\n");
                foreach (var s in story.Skip(Math.Max(0, story.Count - 5))) sb.Append($"- ({(string)s["t"]}) {(string)s["text"]}\n");
            }
            if (notes.Count > 0)
            {
                sb.Append("Things you chose to remember:\n");
                foreach (var n in notes.Skip(Math.Max(0, notes.Count - 14))) sb.Append($"- {(string)n["text"]}\n");
            }
            if (story.Count == 0 && notes.Count == 0) sb.Append("You have no memories written down yet.\n");
            return sb.ToString();
        }

        /// <summary>When the conversation grows long, its oldest part is folded into a few sentences of her story.</summary>
        async void Summarise(List<JObject> old)
        {
            try
            {
                var text = new StringBuilder();
                foreach (var m in old)
                {
                    string role = (string)m["role"];
                    string c = (string)m["content"] ?? "";
                    if (role == "user") text.Append(c).Append('\n');
                    else if (role == "assistant")
                    {
                        if (c.Length > 0) text.Append(Name + " said: " + c + "\n");
                        if (m["tool_calls"] is JArray calls)
                            foreach (var call in calls) text.Append($"{Name} did: {(string)call["function"]?["name"]} {call["function"]?["arguments"]?.ToString(Formatting.None)}\n");
                    }
                }
                var asked = new JArray
                {
                    new JObject { ["role"] = "system", ["content"] = $"You keep {Name}'s diary. From the log, write two or three plain sentences, in the second person (\"you\"), of what actually happened: who was there, what was said or done that matters, anything they told you about themselves. Only what is in the log. No preamble." },
                    new JObject { ["role"] = "user", ["content"] = Short(text.ToString(), 6000) },
                };
                var reply = await AskMind(asked, null, 0.2);
                if (this == null) return;
                string sum = Clean((string)reply["content"] ?? "");
                if (sum.Length < 10) return;
                var story = (JArray)_memory["story"];
                story.Add(new JObject { ["t"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm"), ["text"] = Short(sum, 500) });
                while (story.Count > 30) story.RemoveAt(0);
                SaveMemory();
                _store?.Add("story", Short(sum, 500));
                Debug.Log("[AI] remembered: " + sum);
            }
            catch (Exception e) { Debug.LogWarning("[AI] couldn't write her memory of that: " + e.Message); }
        }

        static string Nice(string label)
        {
            label = (label ?? "thing").Replace('_', ' ').Trim();
            label = System.Text.RegularExpressions.Regex.Replace(label, @"(?<=[a-z])(?=[A-Z])", " ").ToLowerInvariant();      // RecordCabinet -> record cabinet
            label = System.Text.RegularExpressions.Regex.Replace(label, @"\s0(\d)\b", " $1");
            if (label == "sofa u") label = "corner sofa";
            return label;
        }
    }
}
