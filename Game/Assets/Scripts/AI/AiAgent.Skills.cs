using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Net;
using Together.Player;
using Together.World;
using UnityEngine;

namespace Together.AI
{
    /// <summary>
    /// What she can do, as the tools her thinking chooses from: talk, go places, follow and watch people, explore and
    /// examine, gestures and faces, radios, jackets, carrying, giving and placing things, exercise, sleep, memory.
    /// </summary>
    public partial class AiAgent
    {
        static readonly string[] Emotes = { "wave", "nod", "shake_head", "dance", "chat_away", "crouch", "kneel", "faint", "bonk", "jump", "roll", "playful_punch", "magic" };
        static readonly string[] Poses = { "cheer", "clap", "high_five", "shrug", "stretch" };
        static readonly string[] Feelings = { "happy", "sad", "angry", "surprised", "relaxed", "neutral" };

        static JArray Tools() => new JArray
        {
            Fn("say", "Say something out loud to whoever is near.", ("text", "what you say")),
            Fn("take_back", "Take back something you were going to say that nobody has heard yet (it is listed as not spoken yet). It will not be said. Then say something else instead, or nothing.", ("line", "its number in the list (all: only if none of them fit any more)")),
            Fn("walk_to", "Walk to a person, a room, or a thing. Arriving in a room tells you what is in it.", ("target", "a person's, room's or thing's name")),
            Fn("follow", "Follow a person wherever they go, until you stay or go somewhere else.", ("person", "their name")),
            Fn("stay", "Stop following or walking; stay where you are."),
            Fn("watch", "Go near a person and watch what they are doing (tells you what you see).", ("person", "their name")),
            Fn("explore", "Wander to a room (one you haven't visited lately if you don't name one) and look around it.", ("room", "a room's name, or empty to choose for you")),
            Fn("look_around", "Look around the room you are in: everything and everyone in it."),
            Fn("examine", "Look closely at a thing or person: what it is, its size and color, what it's doing.", ("target", "its name")),
            Fn("sit_on", "Walk to a seat (sofa, chair, bed, stool...) and sit on it.", ("seat", "the seat's name")),
            Fn("stand_up", "Stand up."),
            Fn("look_at", "Turn to look at a person or thing.", ("target", "its name")),
            Fn("gesture", "Move your body: " + string.Join(", ", Emotes) + ", " + string.Join(", ", Poses) + ". dance keeps going until you move.", ("kind", "which one")),
            Fn("point_at", "Point at a person or thing.", ("target", "its name")),
            Fn("face", "Show a feeling on your face.", ("feeling", string.Join(", ", Feelings))),
            Fn("use", "Use a thing as a hand would: open or shut a door, put on a jacket, switch a radio to its next station.", ("thing", "its name")),
            Fn("tune_radio", "Put a radio on a station, or switch it off.", ("radio", "the radio's name"), ("station", "a station name from the list, or off")),
            Fn("hang_jacket", "Take off the jacket you are wearing; it goes back on the rail."),
            Fn("pick_up", "Walk to a small thing and pick it up.", ("thing", "its name")),
            Fn("put_down", "Let go of what you hold: it drops to the floor where you stand. (To put it ON something, use put_on.)"),
            Fn("give", "Carry what you hold to a person and hand it over.", ("person", "their name")),
            Fn("put_on", "Set what you hold down on a table, shelf, counter or other surface.", ("surface", "the surface's name")),
            Fn("exercise", "Lift a weight up and down a few times (picks one up first if you hold none).", ("reps", "how many times, 3 to 12")),
            Fn("slap", "Give someone a playful slap (walks up to them first).", ("person", "their name")),
            Fn("sleep", "Go to your bed and sleep. Only when somebody asks you to go to bed, or when nobody is about and you feel sleepy."),
            Fn("remember", "Keep something in memory for good (it will still be there another day).", ("note", "what to remember, as one sentence")),
            Fn("recall", "Search everything you have ever kept in memory or lived through, by what it was about.", ("about", "what you are trying to remember")),
            Fn("how_to", "Look up, in the game's own guide, how something in this world is done (making friends with an animal, fishing, cooking, elevators, building, the store, flying): for when someone asks you how, or you don't know yourself.", ("about", "what you want to know how to do, in a few words")),
        };

        async Task<string> DoMore(string name, JObject a)
        {
            string Arg(string k) => ((string)a[k] ?? "").Trim();
            var hands = Hands.Instance;
            switch (name)
            {
                case "think":
                    Debug.Log($"[AI] thinks: {Arg("thought")}");
                    return "Thinking is not doing. Now call the tool that does what you decided.";

                case "follow":
                {
                    var t = Find(Arg("person"));
                    if (t == null || t.kind != "person") return $"there is nobody called \"{Arg("person")}\" in the house";
                    if (!KnowsWay(t, out var dont)) return dont;
                    _follow = t; _followFails = 0; _followPlanAt = 0;
                    if (_me.Seated) _me.StandUp();
                    return $"you are following {t.name} now, wherever they go, until you stay or go somewhere else{(InSight(t) ? "" : " (you can't see them yet: you go by the map on your phone)")}";
                }
                case "stay":
                    _follow = null; TubeOff("she stays"); SailOff("she stays");
                    var stopping = _walk; _walk = null; _corners = null;
                    stopping?.TrySetResult("you stopped");
                    return "you stay where you are";

                case "watch":
                {
                    var t = Find(Arg("person"));
                    if (t == null || t.kind != "person") return $"there is nobody called \"{Arg("person")}\" in the house";
                    var went = await WalkTo(t, 2.2f);
                    if (!went.StartsWith("you are")) return went;
                    _lookAt = t.transform;
                    var rp = t.transform.GetComponent<RemotePlayer>();
                    _lonely = Mathf.Max(0f, _lonely - 0.3f);
                    return $"you are watching {t.name}: {(rp != null ? Activity(rp) : "standing there")}, {WhereIs(t.transform.position)}";
                }
                case "explore":
                {
                    Target room = Arg("room").Length > 0 ? Find(Arg("room")) : null;
                    if (room == null || room.kind != "room")
                    {
                        var pick = _rooms.Where(r => r.storey != "*" && r.id != "B_Locked" && r.kind != "hall" && RoomNameWithStorey(r.name) != _myRoom)
                            .OrderBy(r => _roomVisited.TryGetValue(RoomNameWithStorey(r.name), out var at) ? at : -UnityEngine.Random.value).First();
                        room = Find(pick.name);
                    }
                    if (room == null) return "you couldn't think where to go";
                    _follow = null;
                    var went = await WalkTo(room, 1.0f);
                    return went.StartsWith("you are") ? went + ". " + LookAroundText() : went;
                }
                case "look_around":
                {
                    if (Time.time - _lookedAt < 25f && _lookedIn == RoomOf(_me.transform.position)) return "you have only just looked around here: nothing has changed. Do something else.";
                    var text = LookAroundText();
                    await SeeThroughMyEyes(Indoors(_me.transform.position) ? $"the {RoomOf(_me.transform.position)}, as you look around it" : $"what lies around you ({WhereIs(_me.transform.position)})", null);
                    return text + PictureComing();
                }

                case "examine":
                {
                    var t = Find(Arg("target"));
                    if (t == null) return $"there is nothing called \"{Arg("target")}\" that you know of";
                    if (t.kind != "room" && t.dist > 5f) { var went = await WalkTo(t, t.kind == "person" ? 2f : 1.2f); if (!went.StartsWith("you are")) return went; }
                    _lookAt = t.transform; _lookPoint = t.point;
                    _curious.RemoveAll(c => c.Contains(t.name));
                    var text = Describe(t);
                    await SeeThroughMyEyes($"{t.name}, close up", t.kind == "room" ? (Vector3?)null : t.point);
                    return text + PictureComing();
                }
                case "emote":
                case "gesture":
                {
                    var g = (Arg("kind").Length > 0 ? Arg("kind") : Arg("gesture")).ToLowerInvariant().Replace(' ', '_').Replace("-", "_");
                    if (g == "shake" || g == "no") g = "shake_head";
                    if (g == "yes") g = "nod";
                    if (g == "punch") g = "playful_punch";
                    if (g == "highfive") g = "high_five";
                    if (g == "stop" || g == "stop_dancing" || g == "still")
                    {
                        // dancing (and the other lasting moves) end with a step
                        _me.aiMove = new Vector3(0, 0, _me.walkSpeed * 0.6f);
                        _steppingIn = true;
                        await Wait(0.35f);
                        _steppingIn = false;
                        _me.aiMove = Vector3.zero;
                        return "you stopped and stand still";
                    }
                    if (g == "smile" || g == "laugh" || g == "grin" || Feelings.Contains(g)) return await DoMore("face", new JObject { ["feeling"] = g == "laugh" || g == "grin" ? "happy" : g });
                    if (Emotes.Contains(g))
                    {
                        if (_me.Seated) { if (g == "nod" || g == "shake_head" || g == "wave") return "stand up first to do that"; _me.StandUp(); await Wait(0.4f); }
                        _net.Emote(g);
                        if (g == "dance") { _bored = Mathf.Max(0f, _bored - 0.4f); _energy = Mathf.Max(0f, _energy - 0.03f); }
                        return g == "dance" ? "you are dancing (you'll keep dancing until you walk somewhere)" : "you did: " + g.Replace('_', ' ');
                    }
                    if (hands == null) return "your arms aren't working";
                    switch (g)
                    {
                        case "cheer": await Pose(1.8f, t => (new Vector3(0.32f, 0.6f + Mathf.Sin(t * 14f) * 0.05f, 0.12f), new Vector3(-0.32f, 0.6f + Mathf.Sin(t * 14f + 1f) * 0.05f, 0.12f))); _net.Face("happy", 4f); return "you threw your arms up and cheered";
                        case "clap": await Pose(1.8f, t => (new Vector3(0.05f + Mathf.Abs(Mathf.Sin(t * 12f)) * 0.14f, 0.02f, 0.42f), new Vector3(-0.05f - Mathf.Abs(Mathf.Sin(t * 12f)) * 0.14f, 0.02f, 0.42f))); return "you clapped your hands";
                        case "high_five": await Pose(2.6f, t => (new Vector3(0.2f, 0.38f, 0.5f), null)); return "you held your hand up for a high five";
                        case "shrug": await Pose(1.2f, t => (new Vector3(0.42f, -0.02f, 0.25f), new Vector3(-0.42f, -0.02f, 0.25f))); return "you shrugged";
                        case "stretch": await Pose(2.4f, t => (new Vector3(0.25f, 0.65f, -0.02f + t * 0.05f), new Vector3(-0.25f, 0.65f, -0.02f + t * 0.05f))); _energy = Mathf.Min(1f, _energy + 0.03f); return "you had a good stretch";
                    }
                    return "you can't do that one. You can: " + string.Join(", ", Emotes) + ", " + string.Join(", ", Poses);
                }
                case "point_at":
                {
                    var t = Find(Arg("target"));
                    if (t == null) return $"there is nothing called \"{Arg("target")}\" near you";
                    if (t.kind == "person" && !InSight(t)) return $"you can't see {t.name} from here: {LastKnown(t)}";
                    _lookAt = t.transform; _lookPoint = t.point;
                    var body = _net.MyBody;
                    await Wait(0.5f);
                    await Pose(2.4f, _ =>
                    {
                        var shoulder = _me.transform.position + Vector3.up * 1.25f;
                        var at = t.kind == "person" && t.transform != null ? t.transform.position + Vector3.up * 1.2f : t.point;
                        var world = shoulder + (at - shoulder).normalized * 0.6f;
                        return (body != null ? body.HandOffsetFor(world) : new Vector3(0.2f, 0.1f, 0.6f), null);
                    });
                    return "you pointed at " + t.name;
                }
                case "face":
                {
                    var f = Arg("feeling").ToLowerInvariant();
                    if (f == "smile" || f == "joy" || f == "excited") f = "happy";
                    if (f == "calm") f = "relaxed";
                    if (f == "shocked") f = "surprised";
                    if (!Feelings.Contains(f)) return "you can show: " + string.Join(", ", Feelings);
                    _net.Face(f, 9f);
                    return "your face shows it";
                }
                case "hang_jacket":
                {
                    if (Wardrobe.Instance == null || Wardrobe.Instance.WornBy(_net.MyId) == null) return "you aren't wearing a jacket";
                    _net.RequestWear(null);
                    return "you took your jacket off; it is back on the rail";
                }
                case "give":
                {
                    if (hands == null || hands.Held == null) return "you aren't holding anything to give";
                    var t = Find(Arg("person"));
                    if (t == null || t.kind != "person") return $"there is nobody called \"{Arg("person")}\" in the house";
                    string what = Nice(hands.HeldLabel);
                    var went = await WalkTo(t, 1.1f);
                    if (!went.StartsWith("you are")) return went;
                    _lookAt = t.transform;
                    await Wait(0.5f);
                    var dir = Flat(t.transform.position - _me.transform.position).normalized;
                    var done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    _myPlacedAt = Time.time;
                    StartCoroutine(hands.AiPlace(_me.transform.position + dir * 0.5f + Vector3.up * 1.05f, () => done.TrySetResult(true)));
                    await done.Task;
                    _myPlacedAt = Time.time;
                    return $"you held the {what} out to {t.name} and let go of it; it is by their feet now, for them to take";
                }
                case "put_on":
                {
                    if (hands != null && hands.Held == null && _myLastHeld != null && Time.time - _letGoAt < 20f)
                    {
                        // she has only just let go of it (dropped it first, then thought of the table): pick it back up
                        var again = AllThings().FirstOrDefault(x => x.placed != null && x.placed.key == _myLastHeld);
                        if (again != null) await Do("pick_up", new JObject { ["thing"] = again.name });
                    }
                    if (hands == null || hands.Held == null) return "you aren't holding anything";
                    var t = Find(Arg("surface"));
                    if (t == null || t.col == null) return $"there is nothing called \"{Arg("surface")}\" near you";
                    string what = Nice(hands.HeldLabel);
                    var went = await WalkTo(t, 0.5f);
                    if (went.StartsWith("you are")) await StepIn(t, 0.75f, true);
                    var me = _me.transform.position;
                    var b = t.col.bounds;
                    // a spot on its top, as near to her as it has room for
                    var spot = b.ClosestPoint(new Vector3(me.x, b.max.y, me.z));
                    var inward = Flat(b.center - spot);
                    if (inward.magnitude > 0.15f) spot += inward.normalized * 0.15f;
                    spot.y = b.max.y + 0.005f;
                    float across = Vector3.Distance(Flat(spot), Flat(me));
                    if (across > 1.1f || spot.y - me.y > 2.0f) return $"you can't reach the top of {t.name} from where you can stand (you are still holding the {what}); try another surface";
                    _lookAt = t.transform; _lookPoint = spot;
                    var done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    _myPlacedAt = Time.time;
                    StartCoroutine(hands.AiSetDown(spot, () => done.TrySetResult(true)));
                    await done.Task;
                    _myPlacedAt = Time.time;
                    return $"you set the {what} down on {t.name}";
                }
                case "exercise":
                {
                    if (hands == null) return "your hands aren't working";
                    if (hands.Held == null || !IsWeight(hands.Held.key))
                    {
                        if (hands.Held != null) return "you are holding " + Nice(hands.HeldLabel) + ", which is no weight: put it down first";
                        var w = AllThings().Where(x => x.placed != null && IsWeight(x.placed.key) && !(x.placed.catalogueId ?? "").StartsWith("barbell")).OrderBy(x => x.dist).FirstOrDefault();
                        if (w == null) return "there are no weights in the house to lift";
                        var got = await Do("pick_up", new JObject { ["thing"] = w.name });
                        if (hands.Held == null) return got;
                    }
                    int reps = 6;
                    int.TryParse(Arg("reps"), out reps);
                    reps = Mathf.Clamp(reps <= 0 ? 6 : reps, 3, 12);
                    var done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    _busy = true;
                    StartCoroutine(hands.AiReps(reps, () => done.TrySetResult(true)));
                    await done.Task;
                    _busy = false;
                    _energy = Mathf.Max(0f, _energy - 0.01f * reps);
                    _bored = Mathf.Max(0f, _bored - 0.4f);
                    return $"you did {reps} elevators with the {Nice(hands.HeldLabel ?? "weight")} (you are still holding it)";
                }
                case "slap":
                {
                    var t = Find(Arg("person"));
                    if (t == null || t.kind != "person") return $"there is nobody called \"{Arg("person")}\" in the house";
                    var went = await WalkTo(t, 0.9f);
                    if (!went.StartsWith("you are")) return went;
                    _lookAt = t.transform;
                    await Wait(0.4f);
                    if (hands != null) await Pose(0.35f, x => (Vector3.Lerp(new Vector3(0.55f, 0.15f, 0.3f), new Vector3(-0.15f, 0.12f, 0.5f), x / 0.35f), null));
                    var rp = t.transform.GetComponent<RemotePlayer>();
                    if (rp != null) _net.Slap(rp.id, -_me.transform.right * 3f);
                    return "you gave " + t.name + " a playful slap";
                }
                case "sleep":
                {
                    if (!_quiet && Time.time - _bedAskedAt > 180f) return "you are wide awake and people are about: you don't need your bed. Do something else, and don't talk about being tired";
                    string mine = RoomNameWithStorey(OwnRoom);
                    var beds = AllThings().Where(x => x.kind == "seat" && x.col != null && (x.name.Contains("bed") || x.name.Contains("futon"))).ToList();
                    var bed = beds.Where(x => RoomOf(x.point) == mine).OrderBy(x => x.dist).FirstOrDefault()
                           ?? beds.OrderBy(x => x.dist).FirstOrDefault()
                           ?? AllThings().Where(x => x.kind == "seat" && x.col != null && RoomOf(x.point) == mine).OrderBy(x => x.dist).FirstOrDefault()
                           ?? AllThings().Where(x => x.kind == "seat" && x.col != null && (x.name.Contains("sofa") || x.name.Contains("armchair"))).OrderBy(x => x.dist).FirstOrDefault();
                    if (bed == null) return "there is no bed or anything soft to sleep on";
                    var sat = await Do("sit_on", new JObject { ["seat"] = bed.name });
                    // her own bed can't be got to (a locked door, something in the way): any other she can
                    foreach (var other in beds.Where(x => x != bed).OrderBy(x => x.dist).Take(3))
                    {
                        if (_me.Seated || (!_quiet && Time.time - _bedAskedAt > 400f)) break;
                        sat = await Do("sit_on", new JObject { ["seat"] = other.name });
                        if (_me.Seated) bed = other;
                    }
                    if (!_me.Seated) return "you couldn't get into the " + bed.name + " (" + sat + ")";
                    Sleep();
                    return $"you are in the {bed.name} in the {RoomOf(bed.point)}, falling asleep. You will wake when someone talks near you.";
                }
                case "remember":
                    return Remember(Arg("note"));
                case "recall":
                    return await RecallFor(Arg("about"));
                case "how_to":
                    return Together.UI.HelpBook.Answer(Arg("about"));

                case "wait":
                {
                    float sec = 5f;
                    float.TryParse(Arg("seconds"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out sec);
                    await Wait(Mathf.Clamp(sec <= 0 ? 5f : sec, 1f, 20f), true);
                    return _events.Count > 0 ? "something happened while you waited" : "a little time has passed; nothing new";
                }
            }
            if (name.StartsWith("phone_") || name.StartsWith("web_") || name == "send_money") return await DoPhone(name, a);
            if (name == "eat") return await Eat(Arg("food"));
            if (name == "kitchen_look") return KitchenLook();
            if (SwimToolNames.Contains(name)) return await DoSwim(name, a);
            if (name == "take_underground") return await DoUnderground(a);
            if (name == "take_ferry") return await DoFerry(a);
            if (ShipToolNames.Contains(name)) return await DoShip(name, a); if (name == "buy_ship") return await BuyShip(a);
            if (CraftToolNames.Contains(name)) return await DoCraft(name, a);
            if (GunnerToolNames.Contains(name)) return await DoGunner(name, a);
            if (RideToolNames.Contains(name)) return await DoRide(name, a);
            if (TrickToolNames.Contains(name)) return await DoTricks(name, a);
            if (name == "fireworks") return await DoFireworks(Arg("do").ToLowerInvariant(), Arg("show"));
            if (BagToolNames.Contains(name)) return await DoBag(name, a);
            if (WearToolNames.Contains(name)) return await DoWear(name, a);      // (Together.Wear.Wearables)
            if (MoveToolNames.Contains(name)) return await DoMove(name, a);
            if (name == "find_on_map") return FindOnMap(Arg("person"));
            if (StorageToolNames.Contains(name)) return await DoStorage(name, a);
            if (GameToolNames.Contains(name)) return await DoGames(name, a);
            if (RestaurantToolNames.Contains(name)) return await DoRestaurant(name, a);
            if (HeartToolNames.Contains(name)) return await DoHearts(name, a);
            // a gesture or a feeling asked for by its own name
            string n = name.ToLowerInvariant().Replace(' ', '_');
            if (Emotes.Contains(n) || Poses.Contains(n)) return await DoMore("gesture", new JObject { ["kind"] = n });
            if (Feelings.Contains(n) || n == "smile") return await DoMore("face", new JObject { ["feeling"] = n });
            return "there is no such action";
        }

        // ------------------------------------------------------------------ helpers

        Task Wait(float seconds, bool untilSomething = false)
        {
            var done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            StartCoroutine(WaitRoutine(seconds, untilSomething, done));
            return done.Task;
        }

        System.Collections.IEnumerator WaitRoutine(float seconds, bool untilSomething, TaskCompletionSource<bool> done)
        {
            float until = Time.time + seconds;
            while (Time.time < until && !(untilSomething && _events.Count > 0)) yield return null;
            done.TrySetResult(true);
        }

        /// <summary>Holds her arms in a pose that can move with time, then lets them fall.</summary>
        Task Pose(float seconds, Func<float, (Vector3? right, Vector3? left)> at)
        {
            var done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            StartCoroutine(PoseRoutine(seconds, at, done));
            return done.Task;
        }

        System.Collections.IEnumerator PoseRoutine(float seconds, Func<float, (Vector3? right, Vector3? left)> at, TaskCompletionSource<bool> done)
        {
            var hands = Hands.Instance;
            _busy = true;
            for (float t = 0; t < seconds && hands != null; t += Time.deltaTime)
            {
                var (r, l) = at(t);
                hands.AiPose(r, l);
                yield return null;
            }
            if (hands != null) hands.AiPose(null, null);
            _busy = false;
            done.TrySetResult(true);
        }

        List<Target> _allThings = new List<Target>();
        float _allThingsAt = -99f;

        /// <summary>Every thing in the house she could name (kept for a moment, as gathering it is work).</summary>
        List<Target> AllThings()
        {
            if (Time.time - _allThingsAt < 4f) return _allThings;
            _allThingsAt = Time.time;
            Survey(out _, out _allThings, false);
            return _allThings;
        }

        List<Target> ThingsIn(string room) => AllThings().Where(t => RoomOf(t.point) == room).ToList();

        float _lookedAt = -99f;
        string _lookedIn;

        string LookAroundText()
        {
            var me = _me.transform.position;
            string room = RoomOf(me);
            _lookedAt = Time.time; _lookedIn = room;
            bool inside = Indoors(me); LookAbout();
            var sb = new StringBuilder(inside ? $"You look around the {room}. " : $"You look around. You are {WhereIs(me)}. ");
            var here = ThingsIn(room).Where(t => inside || t.dist < 40f).OrderBy(t => t.dist).Take(28).ToList();
            foreach (var t in here) if (!_named.ContainsKey(t.name)) _named[t.name] = t;
            if (here.Count > 0) sb.Append((inside ? "In it: " : "Near you: ") + string.Join(", ", here.Select(t => t.name + (t.kind != "thing" ? " (" + t.kind + ")" : ""))) + ". ");
            else if (inside) sb.Append("It is empty. ");
            var people = People().Where(InSight).OrderBy(p => p.dist).ToList();
            if (people.Count > 0) sb.Append("You see: " + string.Join("; ", people.Select(p => { var rp = p.transform.GetComponent<RemotePlayer>(); return p.name + " (" + Off(p.dist) + " away, " + (p.dist > 4f ? Side(p.transform.position) + ", " : "") + (rp != null && p.dist < 45f ? Activity(rp) : "there") + ")"; })) + ". ");
            else sb.Append("You don't see anybody. ");
            _roomHad[room] = new HashSet<string>(here.Where(t => t.placed != null && !t.placed.CameWith).Select(t => t.placed.key));
            return sb.ToString().Trim();
        }

        readonly Dictionary<string, (string name, string cat)> _catalogue = new Dictionary<string, (string, string)>();

        void LoadCatalogueNames()
        {
            var text = Resources.Load<TextAsset>("catalogue");
            if (text == null) return;
            try
            {
                foreach (var it in (JArray)JObject.Parse(text.text)["items"]) _catalogue[(string)it["id"]] = ((string)it["name"], (string)it["cat"]);
            }
            catch (Exception) { }
        }

        string Describe(Target t)
        {
            if (t.kind == "person")
            {
                var rp = t.transform != null ? t.transform.GetComponent<RemotePlayer>() : null;
                return InSight(t) ? $"{t.name}: {Knows(t.name)}. Right now: {WhereIs(t.transform.position)}, {(rp != null ? Activity(rp) : "standing there")}." : $"{t.name}: {Knows(t.name)}. You can't see them from here: {LastKnown(t)}.";
            }
            if (t.kind == "room")
            {
                var inRoom = ThingsIn(RoomNameWithStorey(t.name)).Take(24).Select(x => x.name).ToList();
                return $"The {t.name}: {(inRoom.Count > 0 ? "in it: " + string.Join(", ", inRoom) : "nothing much in it")}.";
            }
            var sb = new StringBuilder($"The {t.name}: ");
            Bounds b = t.placed != null ? t.placed.Bounds : t.col != null ? t.col.bounds : new Bounds(t.point, Vector3.zero);
            if (t.placed != null && !string.IsNullOrEmpty(t.placed.catalogueId) && !t.placed.catalogueId.StartsWith("clone:"))
            {
                string id = t.placed.catalogueId;
                int at = id.IndexOf('@');
                string model = at < 0 ? id : id.Substring(0, at);
                if (_catalogue.TryGetValue(model, out var info)) sb.Append($"a {info.name.ToLowerInvariant()} ({info.cat}). ");
                if (at >= 0) sb.Append($"Its color is {id.Substring(at + 1)}. ");
                sb.Append("Someone put it here (it didn't come with the house). ");
            }
            else if (t.placed != null) sb.Append("part of the house's own furniture. ");
            sb.Append(FoodWords(t.placed));
            sb.Append($"About {Mathf.Max(b.size.x, b.size.z):0.0} m wide and {b.size.y:0.0} m tall, {WhereIs(t.point)}. ");
            if (t.kind == "seat") sb.Append("You can sit on it. ");
            if (t.kind == "radio")
            {
                var radio = t.transform.GetComponentInChildren<Together.Media.Radio>();
                if (radio != null) sb.Append(radio.Station >= 0 && radio.Station < _net.Stations.Count ? $"It is playing {_net.Stations[radio.Station].name}. " : "It is switched off. ");
            }
            if (t.kind == "screen")
            {
                bool showing = Together.Media.ScreenMirror.Chosen != null && t.transform != null && Together.Media.ScreenMirror.Chosen.transform == t.transform;
                sb.Append(showing ? $"It is showing: {(_net.YtNow != null ? "a YouTube video" + (_ytTitle != null ? ", " + _ytTitle : "") : _net.TvStatus)}. " : "It is a screen; nothing is on it right now. ");
            }
            if (t.kind == "jacket") sb.Append("A jacket on the rail: use it to put it on. ");
            if (t.placed != null && IsWeight(t.placed.key)) sb.Append("A weight: you can exercise with it. ");
            else if (t.placed != null && !Hands.IsHeavy(b)) sb.Append("Small enough to pick up. ");
            // what it stands on
            if (Physics.Raycast(new Vector3(b.center.x, b.min.y + 0.05f, b.center.z), Vector3.down, out var under, 1.5f, ~0, QueryTriggerInteraction.Ignore))
            {
                var onWhat = under.collider.GetComponentInParent<Placed>();
                if (onWhat != null && onWhat != t.placed) sb.Append($"It stands on the {Nice(onWhat.label ?? onWhat.catalogueId ?? "furniture")}. ");
            }
            return sb.ToString().Trim();
        }
    }
}
