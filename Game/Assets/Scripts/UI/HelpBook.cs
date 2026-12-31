using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using Together.Player;
using UnityEngine;

namespace Together.UI
{
    /// <summary>The game's guide: one page for every thing there is to do, written from what the game really does.
    /// The pause menu's Help page, the phone's Guide app and the companions' "how_to" tool all read these same pages.
    /// A page's words are plain lines: "# " starts a heading, "- " a point, {k:use} is the key that action is on NOW
    /// (so a page is right after keys are changed), {animals} is the list of wild animals made from the animals themselves.</summary>
    public static class HelpBook
    {
        public class Topic
        {
            public string id, group, title, words, body;
            /// <summary>Other pages worth reading with this one.</summary>
            public string[] also = new string[0];
        }

        public static readonly string[] Groups = { "Start here", "People", "The house", "Food", "Money and stores", "Games", "Animals", "Getting around", "Building", "The phone" };

        static List<Topic> _all;
        public static IReadOnlyList<Topic> All { get { if (_all == null) Make(); Together.World.Telling.Keep(_all.FirstOrDefault(t => t.id == "telling")); return _all; } }
        public static Topic Get(string id) => All.FirstOrDefault(t => t.id == id);

        static void T(string id, string group, string title, string words, string body, params string[] also) =>
            _all.Add(new Topic { id = id, group = group, title = title, words = words, body = body.Trim().Replace("\r", ""), also = also });

        // ------------------------------------------------------------------ reading a page

        static string Key(string id) => id == "looks" ? "F5" : Controls.Name(id);

        static string Filled(string body, Func<string, string> key)
        {
            if (body.Contains("{animals}")) body = body.Replace("{animals}", Animals());
            body = Units.Text(body);      // (measurements as this player reads them: Player settings, Measurements)
            return Regex.Replace(body, @"\{k:([a-z_0-9]+)\}", m => key(Key(m.Groups[1].Value)));
        }

        static string Animals()
        {
            var sb = new StringBuilder();
            foreach (var s in Together.Animals.Species.All)
            {
                if (s.little) continue;      // (the young come under their mothers)
                sb.Append("- ").Append(char.ToUpperInvariant(s.plural[0])).Append(s.plural, 1, s.plural.Length - 1).Append(" (").Append(s.where).Append("): ");
                if (!s.Fed) { sb.Append("there to be seen; nothing you can give them.\n"); continue; }
                sb.Append(s.Eats).Append(". ").Append(s.Feeds).Append(" meals").Append(s.Days > 1 ? ", over at least " + s.Days + " days" : ", the same day if you like")
                  .Append(" (a meal counts every ").Append(Mathf.RoundToInt(s.gapMin)).Append(" minutes).");
                var young = s.young != null ? Together.Animals.Species.Get(s.young) : null;
                if (s.stays) sb.Append(" A friend for life, but never a pet: it won't leave where it lives.");
                else if (young != null) sb.Append(" A mother with ").Append(young.plural).Append(" behind her becomes a friend but stays with them.");
                sb.Append("\n");
            }
            return sb.ToString().TrimEnd('\n');
        }

        static string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);

        /// <summary>A page for the menu's writing: headings bigger and bright, keys in the warm colour.</summary>
        public static string Rich(Topic t)
        {
            var sb = new StringBuilder();
            foreach (var raw in Filled(t.body, k => "<color=" + Hex(Look.Warn) + "><b>" + k + "</b></color>").Split('\n'))
            {
                string l = raw.TrimEnd();
                if (l.StartsWith("# ")) sb.Append(sb.Length > 0 ? "\n" : "").Append("<size=31><color=").Append(Hex(Look.Bright)).Append("><b>").Append(l, 2, l.Length - 2).Append("</b></color></size>\n");
                else if (l.StartsWith("- ")) sb.Append("  •  ").Append(l, 2, l.Length - 2).Append('\n');
                else sb.Append(l).Append('\n');
            }
            return sb.ToString().TrimEnd('\n');
        }

        /// <summary>A page as plain words (what a companion reads out, and what search looks through).</summary>
        public static string Plain(Topic t) => Filled(t.body, k => k).Replace("# ", "").Replace("\n- ", "\n");

        /// <summary>Every page for the phone: its parts as headings (h), points (li) and paragraphs (p); keys stand in [[ ]].</summary>
        public static JArray ForPhone()
        {
            var all = new JArray();
            foreach (var t in All)
            {
                var parts = new JArray();
                foreach (var raw in Filled(t.body, k => "[[" + k + "]]").Split('\n'))
                {
                    string l = raw.Trim();
                    if (l.Length == 0) continue;
                    if (l.StartsWith("# ")) parts.Add(new JObject { ["h"] = l.Substring(2) });
                    else if (l.StartsWith("- ")) parts.Add(new JObject { ["li"] = l.Substring(2) });
                    else parts.Add(new JObject { ["p"] = l });
                }
                all.Add(new JObject { ["id"] = t.id, ["group"] = t.group, ["title"] = t.title, ["words"] = t.words, ["parts"] = parts, ["also"] = new JArray(t.also) });
            }
            return all;
        }

        // ------------------------------------------------------------------ search

        /// <summary>The pages that answer some words, best first (all of them, in their order, for no words).</summary>
        public static List<Topic> Find(string query)
        {
            var words = (query ?? "").ToLowerInvariant().Split(new[] { ' ', ',', '.', '?', '!', '\'', '"' }, StringSplitOptions.RemoveEmptyEntries)
                .Where(w => w.Length > 1 && !Small.Contains(w)).Select(Stem).Distinct().ToList();
            if (words.Count == 0) return All.ToList();
            var found = new List<(Topic t, int score)>();
            foreach (var t in All)
            {
                string title = t.title.ToLowerInvariant(), keys = t.words.ToLowerInvariant(), body = null;
                int score = 0, hit = 0;
                foreach (var w in words)
                {
                    int s = 0;
                    if (Count(title, w) > 0) s += 12;
                    if (Count(keys, w) > 0) s += 8;
                    if (Whole(title, w) || Whole(keys, w)) s += 8;      // (the very word, not only the start of one: 'bin' is the trash page's, not the console's 'bind')
                    if (s == 0 || words.Count == 1) { body = body ?? Plain(t).ToLowerInvariant(); int n = Count(body, w); if (n > 0) s += 2 + Math.Min(n, 4); }
                    if (s > 0) hit++;
                    score += s;
                }
                if (hit == 0) continue;
                if (hit == words.Count) score += 10;      // (every word asked for is on the page)
                found.Add((t, score));
            }
            return found.OrderByDescending(f => f.score).Select(f => f.t).ToList();
        }

        static readonly HashSet<string> Small = new HashSet<string> { "the", "an", "to", "do", "how", "can", "is", "it", "in", "on", "of", "my", "me", "and", "or", "what", "with", "for", "you", "does", "are", "get", "make", "use", "work", "works" };
        static string Stem(string w) => w.Length > 4 && w.EndsWith("ing") ? w.Substring(0, w.Length - 3) : w.Length > 3 && w.EndsWith("s") && !w.EndsWith("ss") ? w.Substring(0, w.Length - 1) : w;
        /// <summary>How many words of the text begin with this ("bin" is in "bins" and "bin day", not in "robin").</summary>
        static bool Whole(string hay, string w) { int at = 0; while ((at = hay.IndexOf(w, at, StringComparison.Ordinal)) >= 0) { int e = at + w.Length; if ((at == 0 || !char.IsLetter(hay[at - 1])) && (e >= hay.Length || !char.IsLetter(hay[e]))) return true; at = e; } return false; }
        static int Count(string hay, string w) { int n = 0, at = 0; while ((at = hay.IndexOf(w, at, StringComparison.Ordinal)) >= 0) { if (at == 0 || !char.IsLetter(hay[at - 1])) n++; at += w.Length; } return n; }

        /// <summary>For a companion asked how something is done: the best page's words (and the names of the next few).</summary>
        public static string Answer(string about)
        {
            var f = Find(about);
            if (string.IsNullOrWhiteSpace(about) || f.Count == 0) return "The guide has pages on: " + string.Join(", ", All.Select(t => t.title)) + ". Ask about one of those.";
            string s = f[0].title + ":\n" + Plain(f[0]);
            if (s.Length > 2600) s = s.Substring(0, 2600) + "…";
            if (f.Count > 1) s += "\n(Other pages that may help: " + string.Join(", ", f.Skip(1).Take(4).Select(t => t.title)) + ".)";
            return s + "\n(This is the game's own guide, in the pause menu under Help and on the phone as Guide. Say it in your own words, shortly; the keys named are the ones on the asker's keyboard only if they are playing on this computer.)";
        }

        // ------------------------------------------------------------------ the pages

        static void Make()
        {
            _all = new List<Topic>();

            // ============================================================== Start here
            T("start", "Start here", "What is there to do?", "begin beginning new goal point aim supposed first tutorial help guide",
@"There is no score and nothing you must do. This is a house, a street, a city and a great wild land to live in with friends and companions: cook, play games, keep animals, build, shop, ride and fly about.

# Good first things
- Walk around the house. Look at a thing and the word by the dot says what {k:use} will do with it.
- Pick something up with {k:take}. Sit on a chair with {k:use}.
- Raise your phone with {k:phone}: its apps are the stores, the bank, your pets, the lights and more.
- Go out of the front door to the street. The supermarket is there, and past it the island town.
- Leave food out for a wild animal and make a friend of it (see Wild animals).
- Press {k:build} to change the house (the host can; friends can in rooms given to them).

# Finding out how
Every page here is about one thing. Type a word in the search box (fish, lift, paint, trade) and the pages that answer it come up. The same pages are on your phone as the Guide app, and a companion can be asked how something is done.",
                "moving", "hands", "phone");
            T("moving", "Start here", "Walking, jumping and swimming", "walk run sprint jump flip somersault kick swim dive water move movement wasd fall heap",
@"# On your feet
- {k:forward} {k:left} {k:back} {k:right} walk. The mouse looks.
- Hold {k:run} to run.
- {k:jump} jumps. Hold it in the air and the mouse turns you over: forwards, backwards, sideways. Land near your feet, or you go down in a heap and get up by yourself.
- {k:foot_left} and {k:foot_right} kick where you look. Hold one and the mouse swings that foot.
- {k:handstand} kicks you up onto your hands (see Pogo stick, unicycle and handstands).

# In water
Pools, ponds, canals and the sea can be swum in. Walk in. {k:jump} rises, {k:dive} sinks, and looking down while you swim dives too. Walk out at a shallow edge or the steps.

# Getting through the house
Unlocked doors push open as you walk or run into them, from any angle. Stairs are walked up. Elevators are called with {k:use} (see Elevators).",
                "camera", "doors", "toys");
            T("camera", "Start here", "The camera and how the game looks", "camera view first third person behind zoom wheel lean tilt level bank look around shoulder looks painted realistic stylized anime day night dusk eerie mood time cinematic cinema film movie filmed racetrack race bars letterbox shot cut",
@"# Your view
- {k:camera} switches between your own eyes and a camera behind your head. The mouse wheel does it too: nearer and further, all the way in to your eyes.
- Hold {k:look} to look over your shoulder while your body walks on the way it faces.
- The camera is only where you look from. Your pets gather round you and look at you, people take you to be looking the way your face is turned, and you hear from your own head, however far out or round you the camera is.
- Pause, Player settings: which view you start in, and whether the view turns with you when you flip.
- On a bike, with wings or in flying shoes, your view tips a little as you lean into a turn, and dips a little when you land hard. Pause, Player settings, Camera lean: set it to Off and your view stays level. Aim and steering are the same either way.

# The cinematic camera
{k:cine} has you filmed the way a race is. Cameras stand at fixed spots along your way: each one stands still and only turns to keep you in its picture, and when you are past it the next one ahead takes over. Indoors they are in the room with you; when you fly they stand in the air beside your flight, and on the ground and the roofs under it.
- Black bars come in at the top and bottom, and the map, the pointer, the hints and everything else on the screen is put away. Chat lines still come up, and what people say still floats beside their heads (your own words beside yours).
- You go on walking, riding and flying as you were. The moving keys go by your own view, which stays as you left it. You can type a line and talk while it films you.
- Your own camera comes straight back, just as it was, when you move the mouse, press a mouse button, turn the wheel, press {k:cine} again, or press any key that is not for moving, flying, talking, typing a line or an emote. That key then does what it always does.
- It can't be on while your phone is up, while you look through a scope or goggles, build, fly your drone or sit at the computer.
- On autopilot it comes on by itself, once {k:autopilot} has held your course for twelve seconds and the mouse has been left alone for eight. Take your camera back with the mouse and it comes on again when the mouse has been left alone for 25 seconds; press {k:cine} and it stays off until you set the autopilot again. Pause, Player settings, Cinematic camera on autopilot: set to ""Only with {k:cine}"", it never comes on by itself.

# How the world is drawn
{k:looks} changes the look: Painted, Realistic or Stylized (the anime look). It is yours alone; nobody else's game changes.

# Time of day
The day turns by itself: see Day and night. The host can hold a look for everyone: {k:mood_day} day, {k:mood_dusk} dusk, {k:mood_night} night, {k:mood_eerie} eerie.",
                "moving", "settings", "daynight");
            T("daynight", "Start here", "Day and night", "day night dusk dawn sunset sunrise sun moon stars dark light evening morning time clock hour cycle lamps mood hold eerie",
@"A whole day goes by in each real hour, at the same moment for everyone in a room.

# By the clock
- From the hour until about twenty to: daylight. The sun comes up on one side, stands high over the island and goes down on the other.
- About twenty to: dusk. The sun goes down a couple of minutes later.
- From about a quarter to until five to: night, with the moon and the stars.
- The last five minutes: dawn. The sun is up again three minutes before the hour.
- In the console, time says what it is now and for how long.

# What goes with it
- Street lamps and windows light at dusk and go out in the morning.
- Animals keep to it. The day's birds sleep through the night and the owls, foxes and badgers come out; robins and blackbirds sing most as the light goes and as it comes back; starlings gather at dusk.
- Companions know whether it is morning, day, evening or night.
- The store's opening hours and trash day go by the real clock, not this one.

# Holding the light
The host's keys hold one look for everyone: {k:mood_day} day, {k:mood_dusk} dusk, {k:mood_night} night, {k:mood_eerie} eerie. Press the same key again and the clock takes over once more. In the console, time night holds it and time auto lets go.

# Switching it off
World settings, Day and night. Off, the light stays as it is set, the way it always was.",
                "camera", "host", "wild", "flocks");
            T("hands", "Start here", "Using, picking up, carrying and throwing", "use pick up put down carry hold throw drop hands grab turn rotate heavy hug slap reach take",
@"# Use
Look at something close by. The word beside the dot says what will happen (sit, open, light, eat, get on). Press {k:use}.

# Pick up and put down
- Look at a thing and press {k:take}: it is in your hand and follows where you look.
- Press {k:take} again to set it down where you are looking. Or hold the key and let go to put it down.
- Hold {k:turn_held} and move the mouse to turn what you carry.
- {k:grab} throws it.
- Big furniture is too heavy for one hand: it is dragged along the floor, or moved in build mode.

# With a thing in your hand
{k:use} on something else puts the two together: an onion on the chopping board, coffee in the machine, a fish in a tank, food held out to an animal.

# Your own two hands
Hold {k:hands}: the mouse moves your hand and the wheel reaches further. {k:hand_left} and {k:hand_right} choose the hand (both keys: both hands). {k:grab} closes it: grab, carry, throw as you let go. This is how you push, poke and slap.

# People
{k:use} on a person hugs them.",
                "inventory", "cooking");
            T("inventory", "Start here", "Inventory: things you keep on you", "inventory bag pocket stow keep ten items carry wear eat take out",
@"You can keep up to ten things on you.
- {k:stow} puts away what you are holding, or what you look at close by.
- {k:inventory} opens the inventory. Click a thing to look at it, take it out, eat it or put it on.
- Things too big to carry, things with something in them, and dirty dishes won't go in: empty or wash them first.

Shoes, wings and gloves kept there are put on from the inventory. A fish, food or a tool comes back out into your hand.",
                "trading", "hands");
            T("settings", "Start here", "The menu and the settings", "menu pause settings options volume sound mouse speed fullscreen keys controls rebind binding own actions macro reset quit measurements units metric imperial us feet miles pounds ounces fahrenheit celsius meters",
@"{k:menu} opens the menu (Esc always does). The game carries on behind it.

# Three kinds of settings
- Player settings: your name, your avatar (a VRM file), how you walk, your camera, your microphone, measurements, accessibility.
- World settings (the host's): AI companions, the store and who keeps it, the TV, radio stations, trash day.
- Game settings: volume, voices, footsteps, mouse speed, fullscreen, hints, controls, the relay.

# Measurements
Player settings, Measurements: Metric (meters, grams, °C) or US (feet, pounds, °F). It starts on what this computer's region uses, and each player has their own: sizes, distances, speeds and temperatures in everything the game writes follow it, this guide too. The numbers printed on a pack in the store are part of its picture and stay as printed.

# Keys
Game settings, Controls lists every action. Click a row and press the new key; right-click gives it a second key; Delete clears the second key. Reset to defaults puts all of them back. Every key named in this guide is the one you have now.

# Your own buttons
Controls, My own actions: make a button that says a line, does an emote, presses other controls, or several in turn. A host can also put mute, send out and ban on a button.",
                "camera", "talking", "update");
            T("update", "Start here", "New versions of the game", "update updates updater version release new newer download install upgrade patch github restart pause resume skip latest",
@"When the game starts it asks GitHub for the newest release. If there is one newer than yours, the start menu offers it.

# Getting it
- Get it fetches it while you play. The menu's Update row shows how far it is.
- Pause keeps what was fetched. So does closing the game: it carries on from where it stopped.
- When it is all there it is checked against the release's own checksum and unpacked beside the game.

# Putting it in
It goes in when you close the game, in a few seconds. Restart now (the menu, Update) closes the game, puts it in and starts the game again. In a room that takes you out of it, and a host's room closes.

# What it leaves alone
Your house, your money, your settings and everything else you saved are kept elsewhere on the computer and aren't touched. Files in the game's own folder that aren't part of the release (avatars you put there) stay where they are. If a file can't be moved, everything is put back as it was, and it is tried again the next time you close the game.

# Not now
- Not now leaves it for later: the Update row keeps it.
- Skip this version stops it being offered at the start. The version after it is offered again.
- Look when the game starts can be switched off. Look for a new version asks at any time.

# If it can't
A game kept somewhere it can't write to (or on a Mac, run straight from where it was downloaded) can't update itself. The page says so, and Get it by hand opens the release's page.",
                "settings", "multiplayer");
            // ============================================================== People
            T("multiplayer", "People", "Playing with friends", "multiplayer host join room invite code friend online relay server connect leave guest name",
@"# Have friends over
Menu, Host a room. Menu, Invite code copies the code: send it to your friends. They come into your house as it is, with everything in it.

# Go to a friend's
Menu, Join a room, type their invite code, Join. You are a guest in their house. Leave room takes you home.

# Good to know
- The host's game keeps the house, the money and the animals. If the host leaves, the room closes.
- Your name is tied to your computer, so nobody can come in under your name from another one.
- If the connection drops, the game opens the room again by itself (a host gets a new code).
- Game settings, Relay: the address of the server rooms are found through. Leave it as it is unless you run your own.",
                "talking", "host", "property");
            T("talking", "People", "Talking, typing and captions", "talk voice microphone mic chat type text message emoji captions subtitles deaf hearing speak tts accessibility hear distance whisper",
@"# Voice
Player settings, Microphone: Open (always on) or Hold. With Hold, hold {k:talk} to talk. Controls has a 'Microphone open / hold' action: give it a key to switch between the two as you play.

# Typing
{k:chat} opens the line; type; {k:chat} again sends it. Type a colon and a few letters (:cat) to pick an emoji.

# Words go as far as sound
You hear, and read, only people near enough to be heard. Walls and floors muffle. Someone in the next street is neither heard nor shown. A phone call reaches anyone anywhere (see The phone).

# Accessibility (Player settings)
- Captions: other people's voices are written on your screen as they speak.
- Speak my typing: what you type is spoken to the others in a voice you choose.",
                "phonecalls", "emotes");
            T("emotes", "People", "Emotes", "emote wave nod dance crouch kneel faint bonk roll punch magic gesture",
@"Each emote has a key of its own, shown here as you have them set:
- {k:emote_0} wave, {k:emote_1} nod, {k:emote_2} shake head, {k:emote_3} dance, {k:emote_4} chat away
- Crouch, then walk: you stay crouched until you run, jump, sit or crouch again. {k:use} on a bed's pillow end, or on a hammock, lies you down; on the edge of the bed you sit.
- {k:emote_5} crouch, {k:emote_6} kneel, {k:emote_7} faint, {k:emote_8} bonk, {k:emote_9} jump
- {k:emote_10} roll, {k:emote_11} playful punch, {k:emote_12} magic, {k:emote_13} pick up

Everyone near you sees them. Change the keys under Game settings, Controls.",
                "talking", "settings");
            T("companions", "People", "AI companions", "ai companion cappie npc friend bring her in mind ollama claude voice personality memory sleep bed see eyes find hide seek hiding map where come here",
@"A companion is a person in the house who thinks for herself: she walks about, talks, cooks, plays games, rides, flies and remembers.

# Bringing one in (the host)
Menu, World settings, AI companions. Up to three, each with her own name, avatar, voice, personality (a text file you can edit) and mind (Ollama on your computer, Claude with your own Anthropic API key, or Claude Code with your login). With an API key you also choose the model and how hard she thinks; lighter is quicker and costs less. Bring her in starts her; Send her away stops her.

# Living with her
- Talk to her by voice or by typing. She hears as far as sound goes, like anyone.
- She only knows what she sees and hears. Show her things; hand her things.
- Her eyes are like yours: walls, hills, thick cloud, the dark and distance hide you from her. When she can't see you, she only knows where she last saw or heard you.
- Ask her to come to you, and she looks you up on the map and comes, wherever you are.
- Tell her you are hiding and she has to find you without the map: hide and seek. Say ""I give up"" or ""come here"" and she may look again.
- She remembers people and what happened, from day to day.
- She goes to bed only when every player has been away a while.
- Ask her how something is done: she can look it up in this guide.

# What she can join in with
Ask her, or just start and she may join in by herself.
- A pogo stick or a unicycle: she gets on one that stands free, and goes along with you on it. Her balance is real, like yours: now and then she comes off.
- Handstands: she kicks up and holds it as long as she can. With both of you up, it is a contest.
- Fishing: she takes a rod, casts at water near her, waits for the bite and reels it in. Her catch lies at her feet.
- Wild animals: she can feed them (she needs food they like in her hand) and stroke the ones that trust her. One she has fed often enough becomes her own pet, with a name she can change.
- Wings of every kind, the helicopter hat, flying and running shoes, bicycles, boards and boats.
- Jumping: outdoors she jumps a low railing, wall or hedge by herself when that is the short way. Ask, and she jumps or dives over something low, or up onto a bench, a low wall or a sofa (onto a seat where she can get at one, else onto its arm). If she can't get to a side of it to jump from, she says so.
- The radio on her own phone, which only she hears.",
                "talking", "shopkeeper", "toys", "wild", "fishing");
            T("trading", "People", "Trading and giving money", "trade swap give exchange cloth seal offer money send pay friend",
@"# Trading things
- Look at somebody near you and press {k:trade} to ask. They press {k:trade} to agree.
- A cloth is laid on the ground between you. Open your inventory ({k:inventory}) and lay out the things, and the money, you offer.
- When it looks fair, press your seal. When both seals are pressed, it is done. Any change lifts both seals.
- {k:trade} again rolls the cloth up: no trade, and everybody keeps their own.

# Sending money
The Bank app on your phone sends money to anyone by name. If they are away it waits in their account.",
                "inventory", "money");
            T("marriage", "People", "Closeness, weddings and marriage", "marry marriage married wedding engaged engagement propose proposal ask spouse wife husband partner love heart hearts close closeness socks sock ring pattern color stripes dots hearts cuff divorce ceremony officiant vow i do guests invite share money live together",
@"Anybody can marry anybody who says yes: another player, a companion, one of the street's people. One at a time.

# Growing close
- Being near each other, talking, a hug that is given back, a gift of money and a meal you cooked all bring two people closer.
- Each has its most for a day (a day is an hour, as the sky has it), so it takes a few days.
- The Hearts app on your phone shows how close you are to everyone you know.

# Asking
- Go up to them, open Hearts and choose Ask to marry. You go down on one knee, one sock held out.
- Another player answers for themselves, on their phone.
- A companion or one of the street's people can only be asked once you two are close. Then their own mind decides, and it may say no.
- A yes makes you engaged: each of you wears one sock in the other's color.

# The wedding
- Either of you sets it in Hearts: where (the spot you are standing on, or a place with a name), when, who says the words, and the guests.
- Everyone asked is told and gets a waypoint on their map. The street's people who are asked walk there by themselves.
- A line of little socks in your two colors is strung up at the spot, where there is room for one, so everyone can see where it will be. It comes down a few minutes after the wedding.
- When it is time, stand at the spot together and it begins.
- Whoever says the words asks each of you. Say ""I do"" aloud or in the chat, or answer on your phone.
- With nobody to say the words, they are read from the wedding card.
- When both have said it, each of you in turn goes down on one knee and puts the second sock on the other, and you are married. If you are looking their way, your body turns to them as you kneel; your view is never turned for you.
- A no, no answer, or walking away stops it. You stay engaged and can set it again.

# Socks, not rings
" + Together.Love.Lore.Story + @"

# Your wedding socks
- The sock you ask with is your own color. Choose it in Hearts, under Your sock: twelve colors to press, or any color at all from the field under them.
- Engaged, you each wear one sock, on the left foot. Married, the pair.
- Your sock is the color of the one you are with. Your own color is its second: the cuff, the heel, the toe and the pattern.
- In Hearts, under Wedding socks, either of you can change the pattern (plain, stripes, dots, hearts, diamonds, zigzag, stars, checks) and each of you your own color, whenever you like. The other one is told.
- They are calf-high and go on under your shoes. Over a boot they reach higher, so they always show; only a boot that comes over the knee hides them.
- Pant legs are tucked into them. If you would rather yours hung over your socks, say so under Pant legs on the same page: it changes only how you wear yours.
- They come off if the engagement or the marriage ends.

# Being married
- I am their: wife, husband or spouse. Each chooses their own word.
- Share our money: with both switches on, what you both have goes into one account. Turned off, it is split evenly.
- Live together: with both switches on, your rooms and houses are each other's. One of the street's people moves in with you, with a key of their own: into your house on the street if you own one, otherwise into the house itself, the one everyone shares (the one married to the host sleeps in the main bedroom; one married to a guest, in the room that guest was given). They walk home there after work, go up to bed at night and off to work in the morning. If there is nowhere for them to move to, they stay in their own house and it is yours too: its door opens for you.
- A companion or one of the street's people leaves both switches to you.
- The one you married is glad to see you, in their own way.
- Either of you can end it in Hearts. An engagement can be called off the same way.",
                "trading", "companions", "people", "map", "money");
            T("host", "People", "What only the host can do", "host admin owner lock kick ban remove mood day night build permission power room",
@"The host is whoever opened the room. Only the host can:
- Change the house and the street in build mode ({k:build}). Friends can build in rooms the host gives them.
- Lock and unlock doors and lifts: look at one and press {k:lock}.
- Hold the time of day ({k:mood_day} {k:mood_dusk} {k:mood_night} {k:mood_eerie}; the same key again gives it back to the clock), or switch day and night off (World settings).
- Switch the disco ball, the laser and the smoke machine, and wipe paint off the house (the phone's Smart home app).
- Change the radio stations, the companions and the store (World settings).
- Mute someone (nobody hears their voice or reads what they type, and their messages and calls don't arrive), ask them to leave, or ban their computer from the room: the phone's Room app, People in the room.
- Put mute, send out or ban on a key of your own: Controls, My own actions. Leave the name empty and it acts on the person you are looking at.
- Give a friend rooms or a building of their own: the Room app, Rooms.
- Open the console ({k:console}): a line to type commands on. It moves people, changes sizes and speeds, gives money and things, and sets the game's own numbers.",
                "property", "multiplayer", "building", "console");
            T("console", "People", "The host's console", "console command commands cheat cheats admin teleport tp size scale fly noclip gravity speed variable set give spawn money kick op bind alias exec tilde backquote",
                Together.Console.HelpPage(), "host", "multiplayer", "settings");
            // ============================================================== The house
            T("doors", "The house", "Doors, locks and secret doors", "door open close lock unlock key secret hidden bookcase mirror panel hatch ladder wall knock prop",
@"# Doors
Walk or run into an unlocked door, straight on or at any angle, and it gives way: it swings open ahead of you, is pushed further round if you cut close to its hinge, and closes behind you. You never have to stop or step back for one. {k:use} on a door props it open until you press {k:use} on it again; a locked door stays shut. The host locks and unlocks with {k:lock}.

# Secret doors
They are put in from the floor plan in build mode. In the house:
- Bookcase door: look right at the one red book and press {k:use}.
- Hidden panel (it wears whatever the wall wears): look right at its top corner, the far one from the hinge, and press {k:use}.
- Mirror or picture door: look right at the bottom corner of its frame and press {k:use}.
- Floor hatch: lift the brass ring in the boards with {k:use}; a ladder goes down ({k:use} takes hold of the ladder; {k:forward} climbs, {k:back} goes down, {k:jump} lets go). To shut it: from above, {k:use} on the rim where the ring was; from underneath, {k:use} on the ladder's top rungs.
- From the room behind, a bookcase or mirror door is plainly a door: {k:use} on its back pushes it open and pulls it shut.
- Walk-through wall: it looks like wall, and you walk straight through.

# Other people's houses
The people of the street live in its houses. Their doors are locked when they are out: knock with {k:use} and wait.",
                "plan", "lifts", "people");
            T("lifts", "The house", "Elevators", "elevator elevators lift lifts floor story button call gate cage glass music ride up down",
@"- Look at the call button by an elevator's door and press {k:use}. It comes.
- Step in, look at the button for your floor and press {k:use}. Floors are counted from the street: the one you walk in on is 1 (the First floor), the one above it 2. B is a basement, A the attic.
- A cage elevator has a gate: pull it shut with {k:use} and off it goes. Left open, the elevator can't answer anyone else.
- A glass elevator can stand outside against a wall.
- The host can lock an elevator ({k:lock}): it stops answering calls.

Elevators are put in from the floor plan in build mode, with a choice of four kinds and the music each plays.",
                "plan", "doors");
            T("comfort", "The house", "Sitting, sleeping, washing and jackets", "sit chair sofa stand bed sleep lie bath shower wash clean jacket coat wear hang rail mirror weights",
@"- Sit: {k:use} on a chair, sofa, bench or bed. {k:use} again stands up.
- Bath and shower: {k:use} gets in. It washes paint off you.
- Jackets hang on the rail in the hall: {k:use} on one puts it on. {k:hang} hangs it back.
- {k:hang} takes off what you wear, one thing each press: wings first, then shoes, then gloves, then the jacket.
- Weights can be picked up and lifted like anything else.",
                "hands", "paintguns");
            T("media", "The house", "Radio, TV and music", "radio station music tv television video youtube film stream cast screen slideshow volume pocket",
@"# Radios
Look at a radio and press {k:use}: each press changes its station. The host keeps the list of stations under World settings, Radio stations (paste a stream's address to add one). The phone's Radio app is a radio in your pocket.

# The TV
- Menu, World settings, TV (the host): choose a video file, or paste a link to a video or stream, and Play on the TV. Everyone in the room sees it.
- From the phone: a photo slideshow from Photos, your phone camera live, or your drone's picture live.
- A house app or a web page can be put on the TV from the phone too.
- Walk over to the TV to turn it up or down. Sound is heard only as far as it carries.",
                "phone", "lights");
            T("lights", "The house", "Lights and party machines", "light lamp switch smart home disco ball laser smoke fog haze party color dim",
@"The phone's Smart home app lists the house by room.
- Switch one light, or everything in a room, on and off.
- The disco ball, the laser machine and the smoke machine are set up there (the host): on and off, colors, shapes, spin, beams, how dim the room goes, bursts of smoke.
- Wipe the whole house clean of paint and confetti.

The machines themselves are furniture: put them in from build mode under Lights.",
                "media", "paintguns", "building");
            T("rubbish", "The house", "Trash and trash day", "trash garbage can trash can trash day bin bins kitchen bin wheelie bin bin day bin bag rubbish waste bag wheeled wheelie day collect empty throw away",
@"- Food and paper trash go in the kitchen trash can: hold it and press {k:use} on the trash can.
- When the kitchen trash can is full, {k:use} on it takes the bag out, tied. Carry the bag to the wheeled trash can and press {k:use} on that.
- The wheeled trash can is emptied on trash day, if it is standing out by the front gate. Carry or drag it there.
- The day and the hour are the host's to set: World settings, Trash day.
- Drinks and water go down the sink, not in the trash can.",
                "cooking", "hands");
            T("storage", "The house", "Cupboards, fridges and shelves", "cupboard fridge drawer wardrobe shelf store open put away inside storage",
@"Every cupboard, drawer, wardrobe and fridge really opens: look at its door or drawer and press {k:use}.
Carry a thing to it and set it down inside with {k:take}. Things stay where you put them, and are there for everyone.
Food keeps the same anywhere; the fridge is simply where people look for it.",
                "hands", "cooking");
            // ============================================================== Food
            T("cooking", "Food", "Cooking", "cook cooking food kitchen stovetop oven pan pot fry boil bake roast chop stir burn recipe dish ingredient serve plate meal",
@"There are no recipes to unlock. What you put together decides the dish, and how well you cook it decides how good it is.

# Step by step
- Get the ingredients out (the fridge, the cupboards, or shopping).
- Chop: put a thing on the chopping board, then {k:use} on the board.
- Put a pan or pot on a ring of the stovetop. Look at the ring and press {k:use} to light it; again to turn it off.
- Add: hold an ingredient and press {k:use} on the pan. Or set it down beside the pan and use it there.
- Water: carry the pot to the sink and press {k:use} to run the faucet into it.
- Stir a hot pan with {k:use}. Food cooks over time and burns if left.
- Oven: put a dish or tin inside and shut the door. A joint can be basted while hot, and carved once cooked (rested a little first is juicier).
- Serve: put a plate or bowl beside the pan and press {k:use} on the pan.

# Things that need a first step
- Rice and dried noodles are boiled first, drained at the sink, and then fried.
- Dirty pans and plates are scrubbed at the sink before they are used again.

# From America
- Hot dog: fry or boil a hot dog, then put it in a bun (in the pan together, or on a plate). Mustard, ketchup, onion or cheese go on top.
- PB&J: bread, peanut butter and grape jelly on a plate.
- Mac and cheese: boil the box in a pot of water. Grilled cheese: bread and cheese in the frying pan.
- Pancakes: pancake mix in the frying pan, maple syrup on top. Cornbread: the mix in the oven dish.
- S'mores: graham crackers, marshmallows and chocolate, in the oven or the pan.
- Also: grits, tater tots, bagels with cream cheese, pumpkin pie, BBQ sauce on meat, a root beer float (root beer and ice cream in a glass), and a Thanksgiving plate.

Any sensible combination makes something. Cook for other people and you are paid a little when they eat it.",
                "eating", "appliances", "drinks", "supermarket");
            T("eating", "Food", "Eating and washing dishes", "eat bite plate bowl cutlery wash up washing sink scrub dirty drain pour raw",
@"- {k:use} on a served plate eats a bite. Fruit, bread, cheese and chocolate can be eaten as they are, from your hand.
- Raw things that need cooking can't be eaten.
- Nobody gets hungry: food is for the pleasure of it. Companions say what they thought of a dish and remember it.
- An empty plate is dirty. Carry it to the sink and press {k:use} to scrub it. Washing dishes earns a little money.
- Water in a pot is poured away at the sink; leftover food is tipped into the trash can.",
                "cooking", "rubbish", "money");
            T("drinks", "Food", "Tea, coffee and other drinks", "tea coffee drink kettle mug cup teapot chimarrao mate erva gourd thermos samovar hot chocolate brew pour",
@"# The kettle
Fill it at the sink, switch it on with {k:use}, and wait for it to boil. Cold water won't brew.

# Tea
- Tea bag: hold the box and press {k:use} on a mug, then pour on hot water from the kettle.
- Loose tea: put it in a teapot (hold it, {k:use} on the pot), pour on hot water, then pour from the pot into a cup set beside it.
- Milk and sugar go in the cup.

# Coffee
- Instant: a spoonful in a mug, then hot water.
- Ground coffee: the coffee machine (fill its tank at the sink, put coffee in, a mug beside it, {k:use}), or the cloth filter with hot water poured through.

# Chimarrão
Fill the gourd with erva-mate, fill its thermos with hot water from the kettle, drink with {k:use} and pass it round.

# Also
Hot chocolate is a spoonful in a mug with hot water or warm milk. A dirty cup is washed at the sink.",
                "cooking", "appliances");
            T("appliances", "Food", "Kitchen machines", "toaster microwave rice cooker mixer stand mixer pilao mortar coffee machine samovar appliance",
@"- Toaster: hold the loaf and press {k:use} on the toaster for a slice. It pops when done; twice through burns it.
- Microwave: put a plate, bowl or mug in (look at the door to open it), shut it, {k:use}. Each press is 30 seconds. No metal.
- Rice cooker: rice, then about as much water from the faucet, shut the lid, {k:use}. It clicks over to keep warm.
- Stand mixer: put flour, eggs, sugar, butter or cream in its bowl and press {k:use} to run it. Pour the batter into a tin set beside it.
- Pilão (mortar): put in what you want pounded and press {k:use} to pound it.
- Samovar: fill it at the sink; it heats itself. Put a mug or pot beside it to pour.",
                "cooking", "drinks");
            // ============================================================== Money and shops
            T("money", "Money and stores", "Money and the bank", "money bank wallet coins coin cents cent earn pay allowance pocket cash balance rich poor price",
@"The Bank app on your phone shows what you have and everything that came in and went out.

# Where it comes from
- ¢20 to start, and ¢5 pocket money on each day you play. Money is counted in coins and written with a ¢ in front: ¢1.49.
- Washing dishes, tidying the house, cooking and making drinks for other people.
- Winning a frame of pool.
- A shift at a restaurant: the takings are shared among those who worked.
- A friend can send you money from their Bank app, and you can trade.

# Where it goes
The supermarket, and the Home store on your phone. Building in the host's own house is free for the host.",
                "supermarket", "homestore", "trading", "restaurant");
            T("supermarket", "Money and stores", "The supermarket", "shop supermarket store buy basket cart register checkout self pay groceries food aisle shelf hours closed open delivery",
@"The supermarket is on your street: out of the front gate and along.

# Shopping
- Take a basket or a cart by the door (a cart holds up to 60 things).
- Look at something on a shelf and press {k:use}: it goes in your basket.
- Pay at a self-checkout with {k:use}, or at a register when someone is serving.
- Your shopping is packed in paper bags to carry home. Furniture is stood beside you to carry as it is.
- Not enough money: put something back (the baskets by the door).

# Hours
The store keeps hours by the real clock, with a break. The sign on the door says when it opens. The host sets the hours under World settings, The store.

# Without walking there
The phone's Groceries app brings an order to your front door in a crate a few moments later.",
                "money", "shopkeeper", "homestore", "cooking");
            T("homestore", "Money and stores", "The Home store and flatpack boxes", "home store furniture buy order delivery flatpack box build unpack assemble decorate",
@"The Home store app on your phone sells furniture, lamps, rugs, games, tools, shoes, wings, fish tanks and the rest of the builder's catalog.

- Order and pay. The order arrives as boxes at your door.
- Carry each box ({k:take}) to where the thing should stand.
- Look at the box and press {k:use}: it is put together, or unpacked, on that spot.
- If there isn't room, move the box somewhere clearer.

This is how a guest furnishes a room of their own. The host can also place anything for free in build mode.",
                "money", "property", "building");
            T("shopkeeper", "Money and stores", "The shopkeeper and the store's people", "shopkeeper robin sam keeper staff neighbor worker clerk register knock house hours",
@"The shopkeeper is a person, not a machine. She lives in a house on the street, walks to work, opens up, serves at the register, fills shelves, takes her break and goes home.

- Talk to her as you would to anyone. Ask where something is, or ask her to ring up your basket.
- When she is out, the self-checkouts still work.
- At her house: knock and wait. She may ask you in.
- The host sets the store's hours under World settings, The store, and chooses who works there with Who works there. Whoever is in shares out the register, the shelves, the deli counter and the carts between them.",
                "supermarket", "people", "companions");
            T("people", "People", "The people of the street", "people person npc neighbor neighbour create creator make character sims shopkeeper clerk mail carrier gardener job home work voice lines traits dice random move in move away",
@"The street has people of its own: the shopkeeper, and anyone else the host makes. They live in the houses, go to work, take their breaks, stroll, go home and go to bed, all by themselves.

# Talking with them
- Speak to one, by name or face to face, and their mind wakes for that talk. They answer as themselves and remember you.
- When the talk is over they say so and go back to their day. Leave them a while and it ends by itself.
- The rest of the time they say short lines of their own (a hello, a goodbye, ""next, please"") with no mind running at all.
- They are the customers of any restaurant that is open: they walk over, order, eat, pay and go back to their day.

# Making and changing them (the host)
World settings, People opens the People screen. The one you are working on stands on a turntable: drag to turn them, the wheel comes closer. The pictures down the left choose what is on the right:
- Who: their name, up to five words for what they are like, and who they are in your own words.
- Looks: their body (a .vrm file), a wash of color and how tall they stand.
- Voice: a recording to copy their voice from, and whether they can be talked with at all.
- Home: a house on the street, the free house nearest the store, a building in the town that you have opened up, or out of town.
- Work: what they do, what they call it and where. A cook or a waiter at a restaurant really cooks and serves (see Running a restaurant).
- Day: when they start and finish, breaks, days off. A store or restaurant has hours of its own, set here for everyone who works there.
- Lines: what they say by themselves at each moment. Write their lines asks the AI once for a set in their own way of talking.

In build mode, a house, the store or an opened town building has a People button: it opens the same screen about that place, with Lives here and Works here under their name.

# People in the town
Somebody who lives or works in an opened town building is really there: in its rooms at home, in the bedroom at night, about its rooms at work, or out on the ground round it if their work is out of doors. They have a key to its doors and lock up behind them. Between the street and the town they are out of sight for the journey, and walk up to the door at the other end.
To find somebody, open the map with {k:map}: everyone who is around is named down its left side, and a click on a name shows where they are (see The map and waypoints).

The dice makes somebody at random. Nothing changes on the street until you press Save (or Move them in for somebody new). The people are along the bottom; the plus makes a new one. Move away for good, under Who, takes somebody off the street together with what they remember.

# What it costs
Nothing, until somebody talks to one of them. Only a talk, and the Write their lines button, ever ask the AI anything.",
                "shopkeeper", "companions", "talking", "host", "map");
            T("restaurant", "Money and stores", "Running a restaurant", "restaurant cafe customers diners orders tickets pass serve shift rush relaxed open sign chef waiter",
@"# Setting one up (the host)
In build mode, Street, put the restaurant's sign on a plot or in a building, then build it a kitchen and tables.

# A shift
- Look at Rush or Relaxed under the Open board and press {k:use}. Rush is against the clock; Relaxed runs at real cooking pace until you close.
- The customers are the people of the street: whoever is free and awake walks over, comes in and sits. A street with nobody on it is a restaurant with nobody in it. By night they only come out for a Rush.
- Their orders go up on the ticket rail: who, which table, which dish.
- Cook the dish, serve it onto a plate, and take the plate to their table.
- They pay by how good it was and how long they waited.
- {k:use} on the board closes up: those eating finish first, then the money is shared among everyone who worked.
- Somebody eating is still themselves: speak to them at their table and they answer, then go back to their meal.

# Staff of its own (the host)
On the People screen, give somebody the work of cook or waiter at the restaurant's plot, and set the restaurant's hours under Day.
- When its hours begin and the cook is in, the restaurant opens by itself, Relaxed, and closes by itself at the end of the day.
- The cook reads the tickets and really cooks: fills the pot, chops, puts the pans on, stirs, plates up and sets the plate on the pass.
- The waiter carries plates from the pass to the tables, and washes up what comes back. With no waiter the cook does both.
- You can work beside them: cook or carry anything yourself, and you are paid your share. With only its own staff working, nobody is paid.
- None of this asks the AI anything.",
                "cooking", "money", "street", "people");
            // ============================================================== Games
            T("pool", "Games", "Pool", "pool billiards snooker cue ball table rack pot spots stripes black break",
@"- Take a cue from the cue rack with {k:use}.
- Stand at the table and look along the shot. Hold {k:fire}, pull the mouse back, then push it forward: how fast you push is how hard you hit.
- The sign shows who has spots or stripes and what is down. Nobody is stopped from playing out of turn.
- If the cue ball goes in, it waits on the rail by the pocket: {k:use} picks it up, {k:use} on the cloth puts it down.
- {k:use} on the table, then again, racks the balls for a new game.
- {k:use} on the rack with the cue in your hand hangs it back.

Winning a frame pays a little.",
                "chess", "mahjong", "money");
            T("chess", "Games", "Giant chess", "chess board pieces king queen pawn push reset garden",
@"The chess set has pieces up to your waist on a board you walk on.
- Push a piece by walking into it. Push a taken piece off the board.
- There are no rules kept: play as you both agree.
- {k:use} on the board, then again, sets every piece back on its square.",
                "pool", "mahjong");
            T("fireworks", "Games", "Fireworks", "firework fireworks rocket box crate show display night sky stars picture draw frame new year sparkler sky lantern fuse fountain wheel studio timeline finale midnight",
@"Fireworks come in boxes. They are in the build menu under Games, and the smaller ones are on the shelves of the supermarket. Put one outside: it needs open sky above it.

# Light one
- Look at a box and press {k:fire}. Its fuse burns down, night comes for everybody, and it plays the show it was last in. A new box plays one of the ready shows.
- Whoever started a show can end it, and so can the host: {k:fire} at the box twice, or the Fireworks app on your phone.
- Everybody in the world sees the same show at the same moment. People come out to watch, and so do your companions when they are free.

# Make a show
{k:use} on a box opens the studio.
- Pictures: draw them, paste them or pick them from your computer. Stack them up and press Go: each one goes up and opens as stars, in its own colors.
- The timeline: put any firework at any second, from any box, with music of your own.
- What you make is kept on your computer. You can use it again in anybody's world.
- Several boxes can play one show together. Put them well apart.

# Smaller things
- A sparkler: {k:use} takes it, {k:use} again lights it. Look about to write in the air: the line stays for some four seconds, and your friends can read it. It burns a minute and a half; then it is a wire.
- A sky lantern: {k:use} lets it rise. It drifts off with the wind, glowing, for about five minutes.
- A single tube, a wheel on a post and a fountain play one small thing each. They can stand in a bigger show too.

# On your phone
The Fireworks app starts and ends shows, makes the sky calmer (softer and dimmer, only for you), and sets how loud it is.

# On a ship
Stand boxes on the deck, not below it. If the ship sails, the fireworks go up from where she is.",
                "lights", "phone", "building", "companions");
            T("mahjong", "Games", "Mahjong", "mahjong tiles table hong kong wind pung chow kong deal discard hand",
@"Hong Kong mahjong, for one to four people; the table plays any empty side.
- {k:use} at a free side of the table sits you there.
- Click Deal when everyone is sitting.
- On your turn, point at one of your tiles and press {k:mahjong} to throw it.
- When you can claim a tile (pung, chow, kong, or win), tokens appear over your tiles: click the one you want.
- Click Next hand to deal again. Points are kept at the table.
- {k:use} on the table again gets you up; the table plays your hand on.",
                "pool", "chess");
            T("paintguns", "Games", "Paint guns and confetti", "paint gun shoot pistol revolver rifle sniper smg shotgun hose confetti cannon popper grenade color rack refill reload load pouch crate splat wash ammo",
@"- Take a gun from the gun rack with {k:use}, or pick up one that is lying about. The store on your phone sells them, the paint sniper rifle and the paint crate too.
- {k:fire} shoots. With a paint gun, {k:paint_colour} changes your color.
- {k:aim} held brings the gun up to your eye: it shoots much truer, and a rifle's scope fills the view.
- {k:reload} loads the gun again from the pouch of paint you carry. An empty gun loads itself when you pull the trigger. You never have to hang it back up.
- The panel at the bottom right shows what is in the gun and what it is.
- A gun hung on the rack ({k:use} on the rack) is full again at once. Standing at a paint crate fills the gun in your hand.
- Paint stays on people until they have a bath or a shower, and on the house until the host wipes it from the phone's Smart home app.
- Confetti flutters down and sticks to nobody. Nobody is ever hurt or stopped.

# The guns
- Paint pistol and revolver: one hand, close work.
- Paint rifle: 20 shots, a scope of 2.5 and 5 times.
- Paint sniper rifle: 5 heavy shots that fly fast and flat, a scope of 4, 8 and 16 times. From the hip it is wild; through the scope it is the truest gun there is.
- Paint SMG: 50 shots, very fast, scatters.
- Paint shotgun: six balls at once, close up.
- Paint hose and grenades: a soaking, and a big splash.

Christmas crackers: hold one end out to someone beside you and pull.",
                "scopes", "paintfight", "lights");
            T("scopes", "Games", "Scopes and far shots", "scope sniper zoom aim far distance range drop fall breath hold steady marks lines wheel rifle shoot long",
@"The paint rifle and the paint sniper rifle have scopes. Paint falls as it flies, so a far shot is aimed high.
- Hold {k:aim}: the scope fills the view.
- {k:paint_colour} while you look through it changes how much it magnifies. The mouse turns slower the closer you look.
- The numbers at the bottom say how much it magnifies and how far off the thing under the cross is.
- The short lines under the cross are where the paint comes down at each distance written beside them. Put the line for the distance on what you want to hit.
- The view drifts as you breathe. Hold {k:run} to hold your breath for a few seconds: it goes still. Then you must breathe again.
- Each shot kicks the view up a little.
- A sniper's paint reaches something 600 m off in a little over two seconds: aim ahead of anyone who is moving.",
                "paintguns", "paintfight");
            T("paintfight", "Games", "Paint fights", "paint fight gun battle lobby join start game mode match deathmatch team score respawn nametag name hidden field arena crate pouch tagged out shoot friends multiplayer",
@"A paint fight is a game with rules, for everyone in the house who wants in. Nobody is hurt: a tagged player is out for three seconds and comes back somewhere else.

# Opening one
- {k:fight} opens the panel. Choose the game, where it is played, how long, what wins, the guns, and whether paint runs out. Up and down pick a line, left and right change it.
- Open the lobby: everyone is told. They press {k:fight} to join and wait in the lobby; they can pick their gun there.
- Whoever opened it presses Start when enough have joined. Alone, only Target practice can start.

# Playing
- After a count of five everyone is put down in a different part of the field, far apart, with a gun and a color of their own.
- No names show over anyone's head. You have to find each other. (Team mates keep theirs, in the team's color.)
- Tagged, you are out for three seconds, then you come back somewhere else, far from whoever tagged you. For a moment after that paint does nothing to you.
- Hold {k:scores} for the scores. The top of the screen shows the time left and how you stand.
- Paint crates stand about the field under a beam of light: stand at one and your gun and pouch are filled. Each again after twenty seconds.
- Leave the field and you are warned; six seconds out there and you are tagged out. Flying is the same unless the rules allow it.
- {k:fight} again: leave the fight, or stop it if you opened it (the host can always stop it).

# Afterwards
Everyone is put back where they were, the fight's guns are taken away, and names show again.

# Where
Around our street, the canals, the beach, the old town, the towers, the harbor, or the whole island.",
                "fightgames", "prophunt", "paintguns", "scopes");
            T("fightgames", "Games", "The paint fight games", "free for all sharpshooters team fight capture flag last one standing paint tag hold hill king up rack gun game target practice range mode deathmatch",
@"Ten games, chosen on the first line of the paint fight panel ({k:fight}).
- Free for all: everyone against everyone. First to the goal, or the most tags when time is up.
- Sharpshooters: sniper rifles only, on a field twice as wide. Find them through the scope before they find you.
- Team fight: pink against teal. Your own team's paint does nothing to you.
- Capture the flag: carry the other team's flag home while yours stands there. Tag whoever carries your flag and it drops; touch it to send it home.
- Last one standing: everyone has a few lives. Tagged with none left, you are out.
- Paint tag: one painter has a gun, everyone else runs. Whoever is painted becomes a painter. The last clean one wins.
- Hold the hill: a ring of light marks the hill and moves now and then. Stand in it with nobody against you and you score every second.
- Up the rack: everyone starts with the sniper rifle; each tag gives you the next gun, down to the grenades. First to tag with every gun wins.
- Prop hunt: hiders turn into things; hunters look for them. It has a page of its own.
- Target practice: targets stand up near and far, alone or together. The further off, the more a hit is worth.",
                "paintfight", "prophunt", "scopes");
            T("prophunt", "Games", "Prop hunt", "prop hunt hide seek disguise thing object turn into hunter hider find gnome trash can bench hidden peep",
@"A paint fight game of hide and seek. Some are hunters, the rest hide as things.

# Hiding
- You have no gun. You see yourself from behind.
- Look at a thing (a trash can, a bench, a bush, a gnome) and press {k:fire}: you turn into it. Pointing at nothing, {k:fire} goes through a list of things.
- Hold {k:aim} to stay perfectly still: a thing that moves gives itself away.
- Every half minute you make a little noise, so nobody can hide forever in silence.
- Painted, you are found and out of the game.

# Hunting
- For the first half minute your screen is dark while the others hide.
- You have a pistol and only two more loads of paint. Paint wasted on real things is gone. A hunter with none left is done.
- The hunters win by finding everyone. The hiders win if any of them is still hidden when time is up, or when every hunter is out of paint.",
                "paintfight", "fightgames");
            // ============================================================== Animals
            T("wild", "Animals", "Wild animals: making friends", "animal wild befriend friend tame feed food trust pigeon crow raven hedgehog fox dog chihuahua stroke pet bird duck duckling swan cygnet goose geese heron frog turtle kingfisher robin blackbird blue tit starling sparrow rabbit squirrel cat deer fawn stag badger owl gull seagull crab seal pond canal beach night farm village sheep lamb ewe cow calf donkey pig piglet hen chicken rooster cock chick sheepdog flock herd",
@"Wild animals live on the street and all over the island, each kind where it belongs: ducks, swans and geese on the ponds and canals (a mother with her young in a line behind her), herons, frogs and pond turtles at the water's edge, robins, blackbirds and rabbits in the yards, sparrows and cats in the town, deer and squirrels out in the wild country, gulls, crabs and seals on the beach. Badgers and owls only come out after dark, and the small birds sleep then. Nearly all of them can become your friend, and most of them your pet. It takes food and patience.

# How
- Find one outdoors. Don't walk at it: it runs or flies off.
- Put food it likes on the ground ({k:take} sets down what you hold) and step well back.
- It comes and eats. Each meal it trusts you a little more; a card tells you how far along you are.
- Meals only count some minutes apart, and some animals need several days.

# What trust brings
- 30%: it knows you and comes to meet you.
- 50%: it eats from your hand. Hold the food and press {k:use} on the animal.
- 70%: it lets you stroke it ({k:use} with empty hands).
- 100%: it is your pet and comes home with you. (Swans, herons, deer and seals, and any mother with young, become friends for life instead: they won't leave where they live.)

# Animals people keep
- Sheep, cows, pigs, a donkey, hens and the village's own dogs and cats live in the towns of the big land, each in its field or yard. You needn't win their trust first: {k:use} with empty hands strokes one.
- Fed often enough, one of them knows you for life and comes to its fence to meet you, but it stays with the people it belongs to.

# On the water
- Ducks, swans and geese swim, and tip up to feed off the bottom. Food put at the water's edge, or dropped in, they find.
- Walk at one on the water and it paddles away; it only flies if it has no young with it.

# Who eats what
{animals}

Never bread, rice, noodles, chips or dairy, and nothing salted, cured, smoked or breaded: they won't take it.

The Wild page of the phone's Pets app shows each animal that is getting to know you and how far along it is. Other animals that find food left out will eat it too.",
                "pets", "flocks", "calls", "fishing", "supermarket");
            T("flocks", "Animals", "Birds in the sky", "bird birds flock flocks sky fly flying starling starlings murmuration geese goose gull gulls seagull swallow swallows pigeon pigeons crow crows buzzard roost dusk wings",
@"Look up, or better, go up: there are flocks to fly past all over the island. Everyone playing sees the same birds in the same place.

# Who flies where
- Starlings in bands of twenty or thirty over the fields and the town.
- Pigeons circling over the roofs.
- Gulls wheeling over the beach and the sea.
- Swallows darting low over every pond.
- Crows crossing in threes and fours.
- A buzzard turning high over the hills and the fields.
- Geese in a V, high up, going the round of the island.

# At dusk
The starlings gather in their hundreds and turn as one before they roost: over the fields by the street, over the lagoon and over the town. The crows stream home to the hills. By night the sky is empty. (The host sets the time of day: {k:mood_day} day, {k:mood_dusk} dusk, {k:mood_night} night.)

# Flying among them
Fly into a flock (wings, the flying bicycle, a balloon, the drone) and the birds part around you and close again behind. They can't be fed or caught: they are there to be flown with.",
                "wild", "calls", "wings", "balloon", "drone", "camera");
            T("calls", "Animals", "Animal sounds", "sound sounds noise call calls quack honk coo caw hoot song sing birdsong meow purr bark woof croak peep hear listen quiet loud volume night dusk wings",
@"Every animal has its voice. They are kept quiet: each calls only now and then, softly, and you hear it only from close by (a robin from about 15 m, geese overhead from 60 m at the most, a hedgehog only from beside it). Through a wall it is fainter and duller.

# Who says what
- On the water: ducks quack (a hen in a run of quacks, the first the loudest), ducklings and cygnets peep, geese honk, swans grunt and hiss, a heron gives one harsh cry, frogs croak, a kingfisher whistles.
- In the yards and the town: robins and blackbirds sing, blue tits and sparrows chirp, starlings chatter, pigeons coo, crows caw, cats meow, dogs bark.
- In the wild country: an owl hoots after dark, a fox barks, a badger grunts, a hedgehog snuffles, a squirrel scolds, a fawn bleats.
- On the shore: gulls cry, seals bark, crabs tick.
- The pond turtle makes no sound at all.

# When
- Nothing calls asleep or with its mouth full (the young peep on regardless).
- Robins, blackbirds and frogs are at their loudest as the light goes.
- After dark the day's birds sleep: it is owls, foxes, frogs, hedgehogs and badgers you hear.
- A bird getting up clatters its wings, and a startled one cries out as it goes. A rabbit that takes fright thumps the ground; a deer barks. An owl's wings are silent.
- An animal that is glad to see you says so, and a cat you stroke purrs.

# Flocks
Geese honk to each other all the way across the sky. Gulls cry, swallows twitter, crows caw, a buzzard mews high up. Fly close to a flock and you hear its wings. Hundreds of starlings at dusk make a soft roar.

Everyone playing hears the same animal call at the same moment. How loud it all is goes by the volume in the menu's Game settings.",
                "wild", "flocks", "pets", "settings");
            T("pets", "Animals", "Pets", "pet keep name rename follow stay wait free release stroke mine own find send search look watch stalk scout waypoint call back home order come pick select all dogs birds noise loud caw bark tile",
@"A wild animal that trusts you all the way is your pet.
- It follows you everywhere, indoors and out.
- It goes with you in whatever you ride: a bicycle's basket or second seat, the deck of a board or scooter, a balloon's basket, trams, boats, cable cars, the big wheel and lifts. It bounces along beside a pogo stick and paddles after you when you swim.
- It wears what you wear: your flying or running shoes, your wings or helicopter hat, your comet gloves (on its front paws). In flying shoes or wings it flies with you.
- A bird flies with you on its own wings: a pigeon, a crow or a raven wears none of the flying gear (no wings, no helicopter hat, no flying shoes).
- Aboard a sailing ship, crows, ravens and pigeons circle the whole ship, each on its own path. Go into a cabin or below, and they come down on the railings, the yards and the mast tops until you are back on deck.
- A bird of yours is never down on the floor. While you go somewhere it flies round you; when you stand still it picks something high near you to sit on (a roof, a fence, a lamp post, a wire over a village lane, the top of a wardrobe, a chair's back), and after a while flaps on to another. Asked to wait, it waits up on the nearest high thing. On your bike it sits on the handlebars.
- {k:use} on it strokes it, and it tells you it is glad (a cat purrs).
- Other people can stroke your pet, and it looks around for you.

# The Pets app
The phone's Pets app has three pages: Pets, Out and Wild.

On Pets every pet has a tile with its picture, its name and where it is. Press a tile to pick that pet; press it again to unpick it. The buttons above the tiles pick many at once: All, one for each kind you have (Dogs, Crows), and one for each place they are (With you, At home, Waiting, Out, On the way). The three dots on a tile are for one pet: a new name, or setting it free (for good).

With some picked, a bar of orders comes up:
- Come to me: they come from wherever they are, off a search, from home, from where they wait.
- Go home: they go to your own house and live there as they please until you call them. The ones that walk wander its rooms and its garden, stand about, sit, and lie down for a sleep; the birds keep to the garden, up on the roof's edge, the fences and the lamps. They look up when you come by, and they do not follow you. They are at home when you open the game again.
- Wait here: the ones with you wait where they are; the others come to where you stand and wait there. One told to wait is still waiting in that spot when you open the game again.
- Find someone: see below.

Every order is a real journey, on their own feet or wings: out by the doors that open, along the streets, in at the gate. A locked door stops an animal; a door that is only shut it pushes open, and if one will not open it goes another way. One with no way out waits where it is, the app says ""Shut in"", and it sets off by itself as soon as a door is unlocked or opened.

Home is your own house in your own world. In a friend's world, a pet you send home leaves that world, and one that is at home, or waiting in another world, can't hear you from there: the app says where it is.

# Sending them to find someone
Pick the pets, press Find someone, and choose the person (a player, a companion, or someone who lives around here). Then choose what they do when they have found them:
- Follow: they keep right beside them, in plain view.
- Stalk: they hang back, up high and out of the way.
- Come back: they come back to you, and a waypoint marks where the person was seen.

Two switches go with Follow and Stalk. Keep the waypoint updated: on, the waypoint stays on the person for as long as a pet can see them; off, it stays where they were found. Make noise around them: they caw, bark and call around the person without stopping, as loud as they get, until you switch it off or call them back.

They go and look for real, at their own speed: birds over the roofs, the others on foot. Someone is found only when one of your pets can actually see them, so it can take a while, and after ten minutes of looking they give up and come back. They can find people whose names are hidden too (in a paint fight, or wearing the fox ring). When one of them sees the person you are told (""Inky found Robin""), and the person is told they are being watched. Out of sight (indoors, say) the waypoint stays where they were last seen, two pets keep watch there and the rest look around nearby.

The Out page shows every search: who they are after, how it is going, and which pets are on it. You can change what they do, and both switches, at any time. Call back brings them all back to you and takes the waypoint away; Call back some brings back only the ones you choose.

Fish you keep are on the Wild page, by tank and pond, with the wild animals that are getting to know you.",
                "wild", "calls", "fishkeeping");
            T("fishing", "Animals", "Fishing", "fish fishing rod cast float bite hook reel line catch sea canal lagoon pond sardine trout carp koi",
@"You need a fishing rod (the Home store on your phone). Pick it up with {k:use}; {k:use} again puts it down.

- Cast: look at water up to 25 m away and press {k:fire}. The water must be deep enough.
- Wait and watch the float. A small dip is only a nibble: pull then and you are too early.
- A bite takes the float right under, with a splash and words on the screen. Press {k:fire} within about a second to hook it.
- Reel: hold {k:fire}. The line's strain shows as ten bars. When the fish runs, ease off, or the line snaps. When it tires, reel.
- Leave the line slack too long and the fish gets off.
- At the bank it is landed at your feet.

# Where
Sardines, mackerel and sea bass in the sea. Perch, trout and carp in the canals and the lagoon. Goldfish, koi and carp in ponds. Nothing lives in a swimming pool.

# Then
Cook it (it is an ingredient like any other), or keep it alive: see Fish tanks and ponds.",
                "fishkeeping", "cooking", "homestore");
            T("fishkeeping", "Animals", "Fish tanks and ponds", "fish tank bowl jar aquarium pond keep koi goldfish lily water release",
@"A whole fish from your rod can be kept alive.
- With the fish in your hand, press {k:use} on a fish tank, a goldfish bowl or a lotus fish jar: it goes in.
- Look at a pool's or pond's water and press {k:use}: it goes in there.
- Look at open water (the sea, a canal) and press {k:use}: you let it go.
- Each home has room by the size of the fish: a bowl takes two small ones, a big tank many. It tells you when a fish is too big.
- {k:use} on a tank with empty hands lifts the last fish out again. From a pond, fish it out with the rod.

# Ponds
A garden pond is made in build mode under Pools (Kind: pond, or one of the ready-made ponds). Fish come to live in a pond by themselves. There are eight ponds on the island too.

Tanks and bowls come from the Home store. The Wild page of the Pets app lists your fish by where they live.",
                "fishing", "pools", "pets");
            // ============================================================== Getting around
            T("town", "Getting around", "The street and the island town", "street town island city outside map tram boat ferry gondola wheel cable car lighthouse beach harbor canal walk far",
@"Out of the front gate is your street, with the supermarket and the neighbors. Beyond it is a whole island town with no cars: canals, a beach, a big wheel, towers, an old town on the hill, a harbor, a lighthouse and a balloon field.

# Rides in the town
- Trams, boats and cable cars go around by themselves and stop at their stops. Walk on; {k:use} takes a seat.
- At the driver's place, {k:use} takes the controls: {k:forward} goes, {k:back} brakes and backs up, {k:run} is quicker, {k:jump} rings the bell, and a boat is steered with {k:left} and {k:right}. {k:use} lets go and it finds its own way again.
- The big wheel: wait for a cabin to come down to the platform and get in with {k:use}, or fly up to one.
- Boats, trams, trains and balloons: if you can reach it, you can get in with {k:use}, even while it is moving.
- Rowing boats are for taking out yourself.

- Sea ferries leave from the piers at Harbor Mouth, just outside the channel bridge, and from the Beach: see Sea ferries.
- The underground has three stations in the city, Canalside, Leftover Central and Old Town: see The underground.

Town buildings can be opened up and lived in (see Town buildings). It is a long walk: a bicycle, wings or flying shoes make it short.",
                "bikes", "wings", "balloon", "townbuildings", "map", "ferries", "underground", "bigland");
            T("bigland", "Getting around", "The land beyond the city", "big land world wild country mountains snow desert dunes jungle volcano forest woods moor marsh fen canyon river lake road explore far hike climb weather snow rain kiln teeth downs isles town towns village stillmere lake market inn windmill",
@"The city stands on one corner of a great land: about ten kilometers from end to end, all of it open from the start and all of it one ground. You can walk from your front door to the top of the highest mountain, and nothing loads on the way.

# What lies where
- East of the city are the Downs, green and rolling, and past them the High Moor with its heather.
- Northeast stand the Teeth, the snow mountains. The highest top is Hoar's Tooth, about a thousand meters up.
- Far to the east is the Red Land with its banded cliffs, and south of it the Singing Sands.
- South of the city is the Great Wood, and past it the Steam, where the jungle is.
- In the far southeast smokes the Kiln, the fire mountain, with black land all around it.
- In the middle lies the Fen, around the lake called Still Water. Out at sea to the west are the Out Isles.

# Finding it
- The map shows the whole land from the start, but nothing out there has its name on it until you have been. Come to a new land, a river, a lake or a mountain top and it is yours: its name is told and stays on your map.

# Getting there
- Roads run from the city to every part of it. Two kilometers are about fourteen minutes at a walk and four at a run; a bicycle or wings are much quicker.
- Rivers and lakes can be swum in, and they carry you along.
- Bridges carry the roads over every brook, river and gorge.
- Sea ferries go around the coast and out to the isles (see Sea ferries).
- The underground goes out under all of it, from Canalside to Dornhal (see The underground).
- Steep rock is too steep to walk up: go around, or fly.

# Towns
- Five towns and villages of the Shorefolk stand out in the land, each with a shape of its own, and each living in a time of its own. The underground stops at two of them; roads lead to all.
- Stillmere, about 1995: a lakeside town people go to on vacation. A market with its hall, an inn, a repair shop, a windmill, a landing with boats.
- Halfway, today: the market town where the roads meet. Brick and tile, a long crooked market, an inn, a bike shop and more shops than anywhere else out there.
- Mill Hollow, about 1905: it lies out of the wind in a bowl, with its three windmills up on the hill, and a bowling green behind the bakehouse.
- Goosegreen, about 1975: a few white cottages round a common that geese keep short, at the end of its road, on top of a cliff.
- Orchard Rise, about 1955: fruit trees with a village among them, a cider house, a press barn, and a brook with a bridge.
- Every one of them has its orchards: apple, pear and plum trees full of fruit, and cherries in blossom. Where a bough hangs low, point at it and {k:take} picks from it. Nobody minds, and it is full again in a day or two.
- None of them has a wall or a gate: walk, ride or fly in from any side. Once you have been to one, its houses and its name are on your map.
- In build mode they can be changed like the city: houses, stalls, carts and boats can be moved, altered and taken away, and Lakeside house puts up a new one. Each has a button under Sights once you have found it.
- Every house can be gone into, and there is no loading: open the door and walk in. Upstairs is by the stairs, or by a ladder through the hole in the floor: walk up to it. The fires are lit.
- What stands in the houses is like everything else: sit on it, open it, cook on it, carry it off. What nobody has touched is there again the next time; what somebody moved stays where it was put. Some houses stand empty.
- The windmills are open too. The stair winds up along the wall to the floor where the millstones turn; a ladder goes on up into the cap, among the wheels that the sails drive. A door by the stones leads out onto the gallery. While anybody is out there the sails wait.
- The round barns stand open: stalls and mangers around a threshing floor, and a ladder up into the hay. Each keeps something of its own, like the press in Orchard Rise and the nests in Goosegreen.
- In build mode a house of the town has Design inside, for its rooms and doors, and its furniture can be moved, added to and taken away. (Mills and round barns keep the rooms they have; what stands in them can be moved.)
- What stands along the lanes is from that town's year as well: iron lamps and hand carts in Mill Hollow, a phone booth in Orchard Rise, a playground in Goosegreen, pay phones in Stillmere, scooters and parcel lockers in Halfway. The wires for all that light run over the lanes from pole to pole; only Halfway has them in the ground.
- Some of it sells something. Point at a chocolate machine, a soda chest or soda machine, an ice cream freezer, an egg stall or a fruit stand, and {k:use} buys one of what is in it.
- The village keeps animals: sheep and lambs, cows and calves, pigs, a donkey, hens with their chicks, geese on Goose Green, and its own cats and dogs. They are used to people, so any of them lets you stroke it ({k:use} with empty hands), and you can feed them. They belong to the village and stay on their own ground. At dusk the hens go up into their hen houses, and in the morning they come out again.
- The chimneys smoke when somebody would be up and cooking: most in the morning and the evening, hardly any at night.
- Nobody lives in them yet. The towns of the other peoples are still to come, all but two, and neither of those stands on the ground (see The town in the clouds and The town under the sea).

# The weather
- Every land has its own, and it is the same for everybody in the room: snow in the Teeth, now and then so thick that you can't see the mountains; warm rain and mist in the Steam; blowing sand in the Singing Sands; embers over the Kiln; showers on the High Moor, in the Great Wood and on the Fen, and fireflies there at night.
- The land has its own sounds: a brook where it runs, a waterfall long before you see it, waves along the shore, leaves in the wood, crickets on a warm night, the fire mountain grumbling. A roof over your head makes them softer.
- How loud all of that is, with the wind and the rain, is in Settings, under Sounds of the land.
- {k:map} shows all of it.

Different animals live in different country: deer in the woods and on the moor, seals off the cold coasts, ravens in the mountains.",
                "map", "ferries", "underground", "wings", "bikes", "wild", "moving", "gather", "shrines", "skytown", "seatown");
            T("seatown", "Getting around", "The town under the sea", "undertow sea town under water underwater mermaid mermaids merfolk merrow shell shells bell jelly jellyfish red cap breathe breath air bubbles tail tails swim dive deep market clam clams leaf sheep lamp",
@"Out in a bay the sea floor breaks off, and a town has grown on the edge. Nothing in it was built: its homes are giant living shells, so thin that the light inside shines through them. It is called Undertow. Once you have been there it is on your map.

# Getting down there
- Swim out and dive: {k:dive}, or look down and swim. Down there you hold your breath, for about half a minute; the row of bubbles is what is left of it. When it is gone nothing bad happens: the water carries you up.
- Or ride the Bell, a moon jelly as big as a house. At dusk it comes up, and its light lies on the water; at dawn it sinks back down in front of the town. The air under it is dry. Dive under its rim, come up inside it, and you stand on its floor.
- Out of the Bell: walk on over the edge of its floor. {k:jump} takes you out and up, {k:dive} out and down.
- From its rim a string of lamp jellies hangs down to the market. It shows the way, by night all the way from under the surface.
- Red caps hang round the pillar in the middle of the Bell. Look at one, and {k:use} borrows it: with a red cap on you breathe under water, see further, and stay where you stop. It goes back to its hook by itself when you have swum away from the town. {k:hang} takes it off sooner.

# About in the town
- There are no streets and no stairs. Up and down are as easy as left and right, and a door is a round hole on any side of a house.
- Little lamp jellies mark the ways the current runs.
- The market is five open clams, each with a light in it. Look at what lies in them: {k:use} buys it, and it goes into your inventory.
- The clam in the middle sells tails. The one you buy is on you at once: in the water it takes the place of your legs, and you swim more than three times as fast. On dry ground you have your own legs again. {k:hang} takes it off.
- What grazes on the ledge are leaf sheep. They are sea slugs, really, and they light up when you stroke them.
- Five homes have nobody in them. Go inside one and press {k:build}: the side of the shell that is toward you opens, and you put your own things in. Page Up and Page Down raise and lower the view. You can give one to a friend like any other house.
- Where somebody swims, the water lights up: down there always, and at night all over the bay.

- Your companions swim down with you. They borrow a red cap by themselves, and they know the market, the Bell and the homes by name.");
            T("skytown", "Getting around", "The town in the clouds", "sky town cloud clouds overmorrow martlet martlets bird people stream streams wind carried carry fall falling hall sock socks landing egg eggs wanderday high fly up float",
@"Of all the clouds over the land one never moves. Fly into it: its wall is thick and white, and then it opens. What hangs in there is Overmorrow, the town of the bird people. Once you have been there it is on your map.

# Getting up there
- With anything that flies: flying shoes, wings, the helicopter hat, the plane wings, the flying bicycle.
- On Wanderday the wind goes up to it by itself from the highest top of the land. Stand in the light up there and it takes you along. Which day it is stands over the small map.

# Streams of air
- Fine lines of light, all going one way, are air that carries. Step in where one begins: by the Landing for the way round the homes, at the end of the market for the far ones.
- The mouse looks round, your movement keys shift you about in the stream.
- {k:use} steps out at the next door; you are told whose turn it is. {k:jump} lets go.
- One stream leaves from the Landing's other side and sets you down on the mountain.

# What blows up there
- Everything anybody ever let go of ends up in Overmorrow: umbrellas, balloons, hats, letters. Umbrella Lane goes down from the Landing under hundreds of them, past eight shops you can walk into, to the market.
- The counter by the Landing asks what you have lost. What you left lying out in the land, and what tidied itself away there, waits for you at it: {k:use} brings back one thing at a time.
- At night the paper lanterns are the street lights. What is written on them are wishes.
- The shops sell what lies on their counters and stands on their floors: look at it, and {k:use} buys it.
- The bank of cloud beside the garden holds you, and throws you back up. {k:jump} on it goes higher.
- The ball of water holds together by itself: swim in it. {k:jump} at its skin throws you out again.
- A home there washes under a rain cloud and keeps its milk in a drawer of snow. {k:use} on that cloud has it breathe on the window: it mists over, and nobody sees in. Five have nobody in them: put your own things in with build mode, or give one to a friend like any other house.
- Now and then one single sock slips off a washing line in a village, and floats up. It knows the way.

# On foot
- Footways join the Landing, the market, the Hall, the garden and the nearest home, so nobody needs wings.
- If you fall, the cloud catches you and brings you back to the Landing. With wings or flying shoes on you are left to catch yourself.

# The Hall
- The glass tower in the middle is full of lost socks. This is where they go.
- Its air rises along the glass and sinks in the middle. Step off the floor's edge to go up, drift to the middle to come down.

- Your companions find their own way about up there: on foot, by the streams, through the Hall. To come up from the ground they need something to fly with, flying shoes for one.

The bird people are not home yet, the market's stalls don't sell anything so far, and apart from what you put into a home of your own nothing up there can be changed in build mode.",
                "bigland", "shoes", "wings", "shrines", "map");
            T("ships", "Getting around", "Sailing a ship", "ship ships sail sails sailing wheel helm steer wind tack anchor gangway plank rope yard yards brace capstan crow nest overboard swim galleon brig captain deck tie berth aground heel crew order orders buy shipyard dock where",
@"# Where to get a ship
- Leftover Dock has a shipyard. It lies on the north shore, northeast of your own street: go over the channel bridge, then north, past the last houses and under the high railway bridge. An anchor marks it on the map, and the phone's Ships app shows the way.
- {k:use} at the shipyard's board by the shore. The new ship lies at the end of the pier; a ramp comes down to it.

# Aboard
- Walk up the ramp where a ship lies at a pier. All her decks are yours to walk around while she sails, the stairs below and the ladder to the crow's nest too. Doors open by themselves.
- {k:jump} at the rail jumps overboard. To get back aboard, swim to her side and keep holding {k:forward}: you climb up. Landing on her out of the air works on any deck.

# At the wheel
- {k:use} at the wheel takes it, and lets it go again.
- {k:forward} opens the sails and {k:back} closes them, in steps: closed, half open, fully open. {k:left} and {k:right} turn the wheel; she needs some speed before she answers.
- {k:power} opens the orders: every mast by itself, the anchor, the plank, tying her to the pier and untying her, and more. A hired crew carries them out quicker; without one it takes a little longer.
- The small panel shows where the wind comes from, how the sails are turned, your speed and your direction.
- The camera follows the whole ship from behind. The mouse looks around, the mouse wheel goes closer or farther, and all the way in is through your own eyes.

# The wind
- Straight into it no ship can sail. Turn until it comes from the side or from behind, and she goes. She is fastest with it from the side and a little behind.
- To get to a place the wind comes from, go zigzag: first with the wind on one side, then turn through it with some speed on and take it on the other.
- If she points into the wind and stops, hold {k:left} or {k:right} until it comes from the side again.
- The sails are turned to the wind for you. To do it yourself, hold {k:run} with {k:left} or {k:right} at the wheel. They then stay that way until you pick 'Turn the sails for me' in the orders.
- She leans over, slides a little sideways, and takes her time to stop: close the sails early.

# Anchor and harbor
- The anchor holds where the water isn't too deep. In very shallow water she touches the bottom: turn her toward deeper water. If she stays stuck, your crew or the rising tide gets her loose within a minute or so.
- In a harbor, close the sails and pick 'Tie to the pier' in the orders: she is pulled in to her place, and a ramp goes down to the pier.

# By hand
You never have to, but everything on deck works: the big winch pulls up the anchor, some ropes at each mast open and close its sails, others turn the sails left and right, and there is a bell to ring. {k:use} at any of them. The beds and hammocks below are furniture: sit on them, move them, or swap them for others with the house builder. Companions can do these too, and take the wheel when you ask.",
                "shippilot", "shipfly", "shipboat", "cannons");
            T("shippilot", "Getting around", "A ship that sails by herself", "ship autopilot pilot course heading hold harbor waypoint by herself automatic sail steer route north south east west compass tack",
@"# Holding a course
- At the wheel, {k:autopilot} makes her hold the heading she is on. Once more, or a turn of the wheel, and she is yours again.
- In the orders ({k:power}) you can give her a heading, from N round to NW.

# Going somewhere
- In the orders, pick a harbor under 'Autopilot: sail to', or 'To my waypoint' when you have one on the map.
- She finds her way around the land and through water that is deep enough, zigzags when the wind is against her, lets her own boats tow her where it is too narrow to sail, keeps clear of ferries and other ships, and ties up or anchors when she gets there.
- You don't have to stay at the wheel. Walk about, go below, or go below.
- A mast more or less, or a hold full of crates, only changes how long it takes.

In the air she holds her course and her height the same way, and comes down on open water before the harbor you picked.",
                "ships", "shipfly", "map");
            T("shipfly", "Getting around", "Flying a ship with Fairy Dust", "ship fly flying fairy dust canister socket sockets air sky take off lift land landing glide height canisters pirate altitude stall",
@"# Fairy Dust
- A canister goes into one of the three sockets on the deck near the wheel: {k:use} at a socket. One canister is five minutes in the air, three are fifteen. On the water nothing of it is used up.
- Crook Harbor, the pirate harbor on Nobody's Isle far to the west, sells it. It is also in many treasure chests, and about one merchant ship in three carries a canister.

# Up
- Find open water ahead of you, untie her, get the anchor up and hold {k:jump} at the wheel. She gathers speed and lifts after about ten seconds.
- {k:jump} climbs and {k:dive} goes down. {k:left} and {k:right} turn her. {k:forward} keeps her going, {k:run} with it is full speed, and {k:back} slows her.
- She flies as the plane wings do, only bigger: speed carries her, climbing costs it, and coming down gives it back. Too slow, and she sinks until she has speed again.
- {k:autopilot} holds her course.

# Down
- Go down over open water, as steeply as you like: close to the surface she slows her fall and settles softly.
- Over land she keeps above the trees and the roofs. She never comes down there.
- You are told when a minute of dust is left, and again at the end. With none left she glides on, and always reaches water.",
                "ships", "shippilot", "wings");
            T("shipboat", "Getting around", "The boat pool", "ship boat pool gate speedboat waterbike motor boat pedal small craft stern lever dock yard buy",
@"At the back every ship has a pool the sea comes into, with a gate. A small boat lies in it and goes wherever she goes.
- A shipyard sells them: tie up at its berth, take the wheel, and they stand in the orders ({k:power}). One fits in the pool; the yard takes an old one back for half its price.
- The speedboat takes four. The waterbike takes one, and you pedal.
- Or set the swan pedal boat from the house builder down in the empty pool: two sit in it.

# Out
- Go down to the pool and press {k:use} at the boat. In the driver's seat, {k:forward} opens the gate and takes you out.
- The ship has to lie still or go slowly for that. The lever beside the pool, or the orders, work the gate too.

# On the water
- {k:forward} goes, {k:run} with it goes faster, {k:left} and {k:right} steer, {k:back} slows and then backs.
- Both need only a little water under them, so they get to beaches a ship can't.

# Back in
Come up to the back of the ship slowly while she lies still. The gate opens, and the boat goes in and lies where it was. Left far behind with nobody in it, it is brought back to her pool.",
                "ships", "shippilot", "moving");
            T("ferries", "Getting around", "Sea ferries", "ferry ferries sea boat ship pier board clock harbor isles island out isles timetable coast sail deck captain helm corrie rock isel low marlo gull stack suvi pepa otter cove dornhal cinder tessel",
@"Four lines of sea ferries go around the coast of the big land and out to its isles, all day and all night, by themselves.
- The Out Isles boat: Harbor Mouth, Corrie Rock, Isel, Low Marlo, the Beach, and back the same way.
- The North boat: Harbor Mouth, Gull Stack, Suvi.
- The Wood coast boat: Pepa Landing, Pepa Keys, Otter Cove.
- The Fire boat: Dornhal, the Cinder, Tessel.

# On board
- At the shore end of every pier stands a board with a clock and the next ferries: when they leave and where they go. {k:use} reads it.
- Wait on the pier; a ferry comes about every ten minutes or sooner and lies there for a minute or so. Walk up to it and press {k:use}.
- The deck is yours to walk around while it goes, and {k:use} at a bench sits down. A line of text tells you the next stop, and you are told when you are there.
- It sails faster than anybody runs, with a view of the coast all the way.
- At the wheel, {k:use} takes the helm, as on the canal boats: {k:forward} goes, {k:back} brakes, {k:left} and {k:right} steer, {k:jump} sounds the horn. Let go and it finds its own way again.
- You can't step off at sea, but you can jump: {k:jump} at the rail, and then it is a swim.
- Pets and companions come along. Ask a companion to take the ferry somewhere and they find the pier, wait and sail by themselves; one who follows you comes after you by ferry when you are over the sea.

The map shows the ferries' ways as dotted lines over the sea. Where they lead has no name on it until you have been there.",
                "bigland", "town", "moving", "map");
            T("railway", "Getting around", "The railway", "railway rail train trains conductor ticket tickets crossing level crossing barrier timetable departures board seven stations station walk steam engine locomotive valeyard swift bullet express fast station stations platform great station valeyard cross long circle island circle viaduct coach coaches carriage whistle footbridge",
@"Two tracks side by side run all the way around the coast of the island, city and all: The Valeyard's on the ocean's side, The Swift's on the land's.
- The Valeyard is a steam train with four coaches. It goes one way around the circle and stops at every station. Three of them are out at a time, a third of the way apart.
- The Swift goes the other way around, through the same stations, at up to 375 miles an hour (603 km/h). There are two, half the circle apart. No train comes close behind another: one that catches up slows down and waits.
- Both run all day and all night by themselves, on the room's clock: the same trains for everybody.

# Stations
- A station has two platforms, one for each way around, a station house, and a footbridge to cross the tracks. The name is on boards along the platforms.
- There are seven: Valeyard Cross, Otter Cove, Pepa Landing, Simmer, Tessel, Suvi and Goosegreen. From each of them a path leads on to its village.
- A board on every platform says which trains come next, where they go and in how many minutes.
- Valeyard Cross, in the city west of Canalside, is the great station, with a lobby at either side and three platforms. From the main hall you come to platform 1, for the underground. A bridge leads to platform 2, for The Swift, and another from there to platform 3, for The Valeyard. Beyond it is the second lobby.
- The Station Walk leads there from your own street: a lantern-lit path with benches, about a mile long.

# Crossings
- Where a road in the city meets the tracks there is a crossing for people on foot, with an arm on either side. The arms come down before a train and go up when it has passed. While the lamp is red, wait.
- Everybody waits there, neighbors and companions too. If the arms come down while you are between them, walk on out.

# On the train
- When the doors are open, walk in. {k:use} at a seat sits down. You can walk through the coaches.
- The doors open at every stop, on the platform's side: walk out.
- In the cab, {k:use} takes the controls: {k:forward} goes, {k:back} brakes, {k:jump} blows the whistle on The Valeyard and sounds the horn on The Swift. Let go and the train finds its own time again.
- A neighbor can work on the trains: choose ""Works on the trains"" for them in the People screen, and The Valeyard or The Swift. They check tickets, call out the stops and see to the doors.
- Neighbors with a long way to work take the underground there, and on a day off somebody may ride around the coast on The Swift.
- Mind the tracks: trains come from both ways, and The Swift comes quickly.",
                "underground", "map", "bigland", "ferries");
            T("underground", "Getting around", "The underground", "underground deep road train trains subway metro tube railway rail line station stations platform stairs lift hood canalside leftover central halfway kello mirra dornhal tolo alderhall old town stillmere tockhollow driver cab",
@"The Deep Road is an underground line with twelve stations, from the city out under the whole land. One stop, Valeyard Cross, is in the open: beyond Canalside the line climbs out of the ground into the railway's great station (see The railway), and goes down again on the other side. Its trains go all day and all night, by themselves, on the room's clock: the same trains for everybody.
- The outer line goes around, both ways: Canalside, Leftover Central, Halfway, Kello, Mirra, Dornhal, Tolo, Alderhall, Old Town, back to Leftover Central and Canalside, and around by Valeyard Cross to Canalside again.
- The cross line: Halfway, Stillmere, Tockhollow, Mirra, Kello, both ways.
- Change at Halfway, Kello or Mirra.

# Down
- A station is two round hoods beside the road. Under the big one are the stairs, under the small one the lift. Some stations lie deep: at Kello, Dornhal and Tockhollow the lift saves you a long climb.
- Have a look around while you wait. Every station was built by other hands, and not every door in them has a sign.
- One long platform has a track on each side. The boards over it tell which trains come next, from which side, and where they go. A train comes about every four minutes each way.

# On the train
- When the doors are open, walk in. {k:use} at a seat sits down. You can walk from car to car and look out of the round windows.
- The board in the car says the next stop. The doors open at every stop, on the platform's side (at Valeyard Cross on both sides): walk out.
- The train really goes from one place to the other, so a long way takes a few minutes.
- In the cab at the front, {k:use} takes the controls: {k:forward} goes, {k:back} brakes, {k:jump} sounds the horn. Let go and the train finds its own time again.
- Fell off the platform? Trains stop for you. Walk against the platform's edge to climb back up.

# Finding your way
- When the way to a waypoint is much quicker by train, the line on the map goes by underground. Down there the words over the small map say which side your train comes in, when, and where to get off.
- Stations are on the map once you have been to them; those in the city are there from the start. Dashes show the line between two stations you know.
- Companions, neighbors and pets take the train too. Ask a companion to take the underground somewhere, or to come along. A pet you call or send a long way comes by train when that is quicker.",
                "map", "bigland", "ferries", "town", "companions", "pets");
            T("gather", "Getting around", "Things to pick", "gather pick forage forest berry berries mushroom mushrooms nut nuts fruit herb herbs flower flowers posy shell shells beach stone stones crystal amber feather honey wild grow grows back regrow respawn",
@"Out in the land beyond the city there are things to pick: point at one and it lights up a little, and {k:take} takes it into your hand. From then on it is a thing like any other: eat it, cook with it, put it in your inventory, give it to somebody, take it home.

# What grows where
- In the orchards of the towns, and from a tree here and there on the Downs that has gone wild: apples, pears and plums, from a low bough.
- On the Downs: blackberries, hazelnuts, wild strawberries, field mushrooms, wild thyme, poppies and daisies; watercress in the brooks.
- In the Great Wood: chanterelles, penny buns, sweet chestnuts, wild garlic, bluebells, acorns, owl feathers, now and then wild honeycomb or a shed antler.
- On the High Moor: wild blueberries, cloudberries, heather, tufts of wool.
- In the Teeth: cloudberries, juniper lower down, snowbells, quartz by the rocks.
- In the Red Land and the savanna: prickly pears, juniper berries, wild sage, rock salt, baobab fruit, desert marigolds, geodes.
- In the Singing Sands: dates under the palms, desert roses, and very seldom lightning glass.
- In the Steam: bananas, mangoes, papayas, pineapples, cocoa pods, coconuts, orchids, macaw feathers.
- Around the Kiln: morels in the ash, ember peppers, emberflowers, obsidian, red clay (in the Red Land too).
- On the Fen: wild cranberries, marsh irises, samphire where it meets the sea.
- On every beach, the city's too: shells, sea glass, driftwood, kelp and cockles. Amber on the cold coasts.
- Beside the roads: what people lose. One odd sock here and there, and glass beads along the desert roads. Very seldom, out on the Moor, a stopped watch.

# It grows back
- What you pick is gone for everybody in that world, and comes back by itself: flowers and shells in about a day, berries and mushrooms in a day or two, nuts in three, stones and crystals in most of a week. (A day here is an hour.) It goes on growing while the game is closed.
- You can see it coming: first the bare plant, then small fruit, then ripe.

# Left lying about
- Something you picked and then left lying out in the open tidies itself away after about a quarter of an hour, when nobody is near. What is in a house, on somebody's own ground, under a roof, or on or in something stays. Nothing you bought, made or were given is ever tidied away.

# In the kitchen
- Wild food cooks like the shop's: wild blueberries make blueberry pancakes, penny buns do for mushrooms. Some dishes only come from the wild: cockle chowder, wild mushroom pie, cloudberry jam, ember stew.
- Many animals like it too.",
                "bigland", "shrines", "cooking", "wild", "inventory");
            T("shrines", "Getting around", "The Makers and their shrines", "sock tree trees warm way border stone stones watchtower tower signpost sign maker makers shrine shrines seat seats offering gift gifts god gods lore week day hoar lamp rain kiln tide root deep wanderer hoarday lampday rainday kilnday tideday rootday deepday wanderday song snow feet",
@"The land has eight Makers, and the people out there still leave them things. Their wayside shrines stand by the roads; seven of the Makers have a Seat as well, a great place of their own. Each one you come to goes on your map. A trodden trail leaves the road for every Seat but one: it isn't on the map, but follow it and you get there. The Seat without a trail lies under the ground, at the end of a way that is older than the trains.

# Leaving something
- Hold something that Maker likes, look at the shrine and press {k:use}. It lies on the shelf for everybody to see until the day turns, and you carry that Maker's gift for an hour (two hours from a Seat). You carry one gift at a time: a new one takes the place of the old.
- With empty hands {k:use} reads what is cut into the stone, a line of the land's story, and tells you what is liked there. What you have read is kept in its place on the page The Telling.
- What you left you can take back the same day in the same way, and the gift goes with it.

# The Seats
- A Seat is a place to walk about in, as big as a house or bigger, and each is the only one of its kind. Its shelf is where you leave things and read; the rest is there to look at.
- One of them lies lower than the ground round it. There are steps down along its wall, and you come up again the same way.
- Come back at another hour of the day, and stay a while: some of them do things by daylight, some at night, and some you hear before you see them.

# What they like, and what they give
- Hoar likes wool, or something knitted: warm feet. Deep snow doesn't slow you. (A pair of wedding socks does the same.)
- The Lamp likes a glass bead or any pretty glass, or a lamp: you see in the dark.
- Rain likes fruit, or a song: sing at the shrine for a few seconds, or type a line with a ♪ or some la la in it. What you pick in the wild comes double.
- The Kiln likes bread, or a pot: what you cook is done in half the time.
- Tide likes a shell, or a caught fish, left there or let go into the water beside it: fish bite sooner.
- The Root likes acorns, chestnuts or honey: animals come to trust you twice as fast.
- The Deep likes a stopped watch, or a candle: places you have not found yet hum when you are near, and a mark on the edge of the small map shows which way.
- The Wanderer likes one odd sock: you run and fly a little faster.

# The Warm Way
- The way Ilva and Tarin walked, from Kello down to the city and on to Mirra, goes by the roads, and sock trees stand along it. Hold an odd sock, look at a tree and press {k:use}: it hangs there for everybody to see for a whole week, for luck in love, and you carry the Wanderer's gift as well.

# What is left of the Long Apart
- Border stones stand where one people's land met the next. Each has eight marks, one for each Maker, and one of the eight has been cut out of every single stone. {k:use} reads a stone. Try it in different light.
- Watchtowers stand on the high places behind them, open to the sky, with a stair up the inside. From the top you are told what lies round about, and which way.
- Signposts at the forks of the roads give the next town each way and how far it is; {k:use} reads one out.

# The week
- A week has eight days, each an hour long, one for each Maker: Hoarday, Lampday, Rainday, Kilnday, Tideday, Rootday, Deepday and Wanderday. Out in the land the day's name stands over the small map, beside the gift you carry.
- You can see whose day it is: the snow comes lower down the mountains on Hoarday, the sky clears on Lampday, it rains more on Rainday, embers drift further on Kilnday, the sea sends mist on Tideday, the woods glow on Rootday, the Fen lies in mist on Deepday, and on Wanderday the wind helps everybody a little, and on the highest top of the land it does more than that.",
                "telling", "bigland", "gather", "marriage", "map", "skytown");
            T("telling", "Getting around", "The Telling", "telling story lore legend history makers shrine read verse verses line lines words ilva tarin lumi zerda ara brasa cerva lutra talpa shorefolk wanderer long apart mending leftover", "The land's story is cut into the wayside shrines, a line or two at each.",
                "shrines", "bigland");
            T("map", "Getting around", "The map and waypoints", "map minimap mini radar compass north waypoint way point marker mark pin find where lost locate person people friend npc route path direction beam far distance share",
@"# The small map
The small map at the bottom left of the screen shows the ground around you, with north marked N on its rim. It draws back to show more as you go faster.
- You are the arrow.
- A round mark is a friend, a heart is a companion of yours, a diamond is one of the street's people, a paw is one of your pets.
- A pin is a waypoint; one that is off the edge waits on the rim, the way it lies.
- Menu, Player has it turn with you or keep north up, be round or a rounded rectangle, or be off.

# The big map
{k:map} opens the whole land, north up. The game carries on behind it.
- Drag to move it; the wheel comes nearer and goes further; {k:forward} {k:left} {k:back} {k:right} slide it; Space comes back to you.
- Down the left are your waypoints, everybody who is on the map, and the places. Click a name and the map shows where it is. So if you can't find somebody, look for them in that list.
- {k:map} again, or Esc, closes it.

# Waypoints
A waypoint is a mark to go to. You can have six at once, each a color of its own.
- On the big map: click a spot for a waypoint there; click somebody's mark, or Mark beside their name, for one that follows them wherever they go; click a waypoint to take it away.
- Out in the world: look at a person, an animal, a thing or a spot of ground and press {k:waypoint}. Press it on the same thing again to take the waypoint away. {k:waypoint_clear} clears them all.
- Each one stands in the world as a beam of light, with a pin on your screen that says how far it is. The small map draws the way on foot to the newest one: on your own street it goes round the houses, fences and hedges and through the gates, and out in the town it keeps to the streets and bridges. In the air the line goes straight.
- A waypoint on a spot goes when you get there. One on a person or a thing stays until you take it away.
- Share, beside a waypoint on the big map, gives it to everyone playing with you.

# When somebody can't be found
Whoever's name is hidden from you is not on either map: everyone against you in a paint fight, and anyone wearing the fox ring. They can't be marked, and a waypoint already on them goes quiet: no pin, no beam, no distance. It comes back by itself when their name does.
One of the street's people who is away between the street and the town is on no map until they arrive.",
                "town", "people", "paintfight");
            T("bikes", "Getting around", "Bicycles, boards and scooters", "bike bicycle cycle ride skateboard longboard penny board scooter bell pedal brake passenger basket swallow flying",
@"Rides are for outdoors.
- {k:use} on one outside gets on. Indoors, {k:use} takes it by the bars to wheel it out.
- {k:forward} goes, {k:back} brakes, and you turn by looking. {k:fire} rings a bicycle's bell.
- A hoverboard has no wheels. It rides and does tricks like a skateboard, and it goes over water as well. Only one shop in the whole land has them.
- {k:use} gets off. {k:jump} hops a board, a scooter or a bicycle (see Skate park and tricks); on a tandem or a cargo bike it jumps you off.
- A bicycle with a second seat takes a friend: they press {k:use} on it while you are on. They go where you go.

# The Swallow (the flying bicycle)
{k:forward} pedals and you steer by looking. {k:jump} spreads the wings and takes off. In the air, pedal and look up to climb; stop pedalling to glide down. Get off on the ground. It has a seat behind and a basket (pets ride in it).
In the air, {k:autopilot} is its autopilot: it pedals on the way it was going while your hands are free for the phone (see Flying shoes).",
                "town", "wings", "homestore", "skate");
            T("skate", "Getting around", "Skate park and tricks", "skate skateboard park ramp ramps quarter pipe half pipe halfpipe rail grind ollie kickflip heelflip trick tricks bmx scooter unicycle manual wheelie loop bowl combo points stall deck spin grab",
@"Boards, scooters, bicycles (the BMX is the one made for it) and the unicycle all ride the skate park's ramps. The pieces are in build mode and the Home store under Skate park: set them down anywhere outdoors. A ramp carried up to another closes against it (G turns that off, with the grid).

# Riding
- {k:forward} pushes. In a curve it pumps: you come out faster than you went in. {k:back} brakes. You steer by looking.
- Roll up a ramp and you roll back down, turned around. Faster, and you fly out over the lip and drop back in.
- Hold {k:back} as you reach the lip to roll over it onto the deck. On a spine (two ramps back to back) the same takes you over the top and down the other side.
- {k:use} gets off.

# Tricks
- {k:jump} hops (on a board, an ollie). Hold it a moment first to go higher.
- In the air on a skateboard: {k:left} kickflip, {k:right} heelflip, {k:back} shove-it, {k:forward} 360 flip. {k:left} or {k:right} with {k:back}: a varial flip.
- On a BMX or a scooter: {k:left} and {k:right} spin the bars, {k:back} is a tailwhip, {k:forward} a tabletop.
- Turn with the mouse in the air to spin. Every half turn counts.
- {k:fire} and {k:aim} grab the board for as long as you hold them.
- Come down before a flip is finished, or sideways, and you fall off.

# Grinds, stalls and manuals
- Hold {k:run} in the air over a rail, a ledge or the steel pipe on a ramp's lip, and you land on it. {k:left} and {k:right} keep your balance. Let go of {k:run} to come off.
- Stopped on a lip: let go to drop back in, or {k:forward} to step onto the deck.
- Hold {k:run} while rolling on the level: a manual (on a bike, a wheelie). Anywhere, not only in the park.

# Points
Tricks done one after another, without plain rolling between them, add up, and the total is multiplied by how many there were. Roll on and it is yours.

# Two parks ready to ride
- The skate park: beside the path that leaves the east end of the street, a short walk north along it. Quarter pipes at both ends, a fun box down the middle, a kicker with a landing ramp and a pyramid, rails, a ledge and a manual pad by the way in.
- The beach skate park: on the sand in front of the promenade, a little north of the beach. A deep bowl, a roll-in with the loop in front of it, a half pipe, a spine and a corner of quarter pipes.
- Companions know both by those names. Their pieces are the same ones as in the store.
- A companion on a board, a scooter or a BMX can do tricks too: ask for a kickflip.

# The pieces
Quarter pipes and their corners, a half pipe, a spine, bowl ends, banks, kickers and a landing ramp, a fun box, a pyramid, a hip, a roll-in, rails, a ledge, a grind box, a curb, a manual pad, stairs, decks with steps up, a wall ride, a loop, and a smooth floor to stand them on. The loop wants speed: stand the roll-in in front of it.

The host's console has skate.falls (no falling off), skate.pop (higher hops) and skate.hud (what is shown).",
                "bikes", "toys", "homestore", "building", "console");
            T("shoes", "Getting around", "Flying shoes and running shoes", "shoes fly flying running fast sprint streak trail color boots",
@"Both come from the Home store. {k:use} on a pair, or Put on in your inventory, wears them. {k:hang} takes them off. Nobody sees them on your feet.

# Running shoes
Hold {k:run}: you run twice as fast.

# Flying shoes
- Outdoors, jump, and press {k:jump} again in the air.
- {k:forward} flies where you look. Let go and you hang still.
- {k:run} bursts away. {k:jump} rises, {k:dive} sinks.
- They leave a streak of light behind you: choose its colors and emoji in the Streak app on your phone.

# Autopilot
In the air, {k:autopilot} holds the speed and direction you have at that moment: let go of everything, take your phone out, type on it. {k:autopilot} again, or any flying key, takes it back; so does landing, or flying into something. It levels off a flight that was nearly level. While it holds, you stay facing the way you were and the mouse turns only your view: all the way round you with the camera behind your head, as far as over your shoulder through your own eyes. After twelve seconds of it, with the mouse left alone, the cinematic camera films your flight from fixed spots along the way; the mouse gives your own camera back (see The camera and how the game looks).",
                "wings", "homestore", "inventory", "phone");
            T("wings", "Getting around", "Wings, plane wings and the helicopter hat", "wings fly flying feather angel plane glider helicopter hat propeller beanie stall hover glide design",
@"All are worn: {k:use} on them, or Put on from your inventory. {k:hang} takes them off.

# Wings (four kinds)
Outdoors, jump and press {k:jump} again in the air to spread them. {k:forward} flies where you look, {k:jump} climbs, {k:run} is faster, and letting go glides you down. How high you can go doesn't depend on the ground under you: wings, flying shoes, the helicopter hat and the flying bicycle all go as high as a balloon does, 2,400 meters above the sea. Too wide for indoors. The Wings app on your phone sets their size, colors and pattern.

# Plane wings
They fly as a plane does: they need speed. Run, jump, and press {k:jump} again in the air, or step off somewhere high. You fly where you look, banking round. {k:forward} is the engines, {k:run} full power, {k:back} the air brake. Climb too slowly and you stall and drop: nose down and power until the speed is back. Come down gently to land.

# Helicopter hat
Jump and press {k:jump} again in the air to start it. {k:jump} goes straight up, {k:dive} straight down; with nothing held it hovers. {k:forward} and the keys beside it tilt you along; {k:run} is faster. It flies indoors too, gently.

# Autopilot
In the air, {k:autopilot} holds the speed and direction you have at that moment: let go of everything, take your phone out, type on it. {k:autopilot} again, or any flying key, takes it back; so does landing, or flying into something. It levels off a flight that was nearly level. While it holds, you stay facing the way you were and the mouse turns only your view: all the way round you with the camera behind your head, as far as over your shoulder through your own eyes. After twelve seconds of it, with the mouse left alone, the cinematic camera films your flight from fixed spots along the way; the mouse gives your own camera back (see The camera and how the game looks).
Plane wings keep their heading, their climb and their engines as they were; how fast that is, the air decides.",
                "shoes", "bikes", "balloon");
            T("toys", "Getting around", "Pogo stick, unicycle and handstands", "pogo stick bounce unicycle balance wheel handstand hands trick flip toy",
@"# Pogo stick
{k:use} gets on. It bounces by itself. Press {k:jump} just as it lands to go higher; right on the landing, higher still. Miss and it settles. Hold {k:jump} in the air and the mouse flips you: land upright or you are off. {k:dive} calms it. {k:use} gets off.

# Unicycle
{k:use} gets on. Balance with the mouse: move it against the lean. {k:forward} pedals (lean forward a little first); {k:left} and {k:right} twist it round. Rolling is steadier than standing still. {k:jump} hops it (hold it a moment to go higher), and it rides the skate park's ramps: see Skate park and tricks. Hold {k:look} to look about. {k:use} gets off. The top of the screen shows how long and how far you have gone.

# Handstand
With empty hands, {k:handstand} kicks you up. Balance with the mouse, against the lean. The walking keys walk you on your hands, which is harder. {k:handstand} again brings your feet down.",
                "moving", "bikes", "skate");
            T("balloon", "Getting around", "Hot-air balloons", "balloon hot air burner basket fly float field",
@"Balloons wait on the balloon field in the town.
- Climb into the basket with {k:use} while it is on the ground.
- Look up at the burner and press {k:use} to fly it: it rises while you burn and drifts where you look.
- Leave the burner alone and it sinks slowly. With nobody at the burner it comes down by itself.
- Looking out of the basket, {k:use} climbs out, once you are down.
- Friends, companions and pets can ride with you.",
                "town", "wings");
            T("drone", "Getting around", "The camera drone", "drone camera fly film photo video record follow sport aerial",
@"The Drone app on your phone sends your camera drone up from where you stand.
- {k:forward} {k:left} {k:back} {k:right} fly it; {k:jump} and {k:dive} go up and down.
- {k:drone_view} fills the screen with its picture, and goes back to the phone.
- The app takes photos and films (they go to your Photos), tells it to follow you or someone else, calls it back, or lands it.
- It stops before walls. Sport mode turns that off: nothing stops it then, and it can crash.
- Its picture can go live on the TV.",
                "phone", "photos", "media");
            T("gloves", "Getting around", "Comet gloves and moonring mushrooms", "comet gloves light ball orb throw magic moonring mushroom grow giant big size faint",
@"# Comet gloves
From the Home store. Wear them ({k:use}, or from your inventory). Hold {k:orb}: light gathers between your hands, bigger the longer you hold. Let go and it flies where you look. Someone it hits is sent flying, unhurt. The gloves rest a few seconds between throws. You need both hands free. {k:hang} takes them off.

# Moonring mushrooms
Eat one and you grow, out of doors (indoors there is no room: go outside). Each one more makes you bigger. One too many and you faint and are your own size again. It wears off by itself.",
                "inventory", "homestore", "wearables");
            T("wearables", "Getting around", "Twenty things to wear, each with a power", "wear wearable power ring cloak boots anklets gloves sandals pearl circlet goggles locket bracelet torc scarf charm monocle brooch belt hood compass fox featherfall springheel cloudstep gecko pond skater mermaid lantern hawk blink recall magnet thunder chameleon beastfriend seer pixie titan moon pathfinder invisible unseen climb wall water jump teleport zoom night dark trail small strong",
@"From the Home store on the phone. Look at one and press {k:use} to put it on, or wear it from your inventory. Nobody sees them once they are on, only what they do. One for each place of the body: a second ring swaps with the first. {k:hang} takes off the one you put on last.

# The two keys
Some work by themselves while worn. The others are used with {k:power}; {k:next_power} chooses which, when you wear more than one. A small line at the bottom right says which is chosen, and how long until it is ready again. No power works during a paint fight.

# Getting around
- Springheel boots (feet): you jump about five times as high.
- Cloudstep anklets (ankle): {k:jump} again in the air, twice over.
- Featherfall cloak (back): you come down slowly from any height, steer as you fall, and land on your feet.
- Gecko gloves (hands): walk into a wall and keep {k:forward} held to climb it. {k:back} goes down, {k:left} and {k:right} sideways, {k:jump} pushes off, {k:dive} lets go. Window sills and gutters are no trouble, you lean out and go over them; only a whole roof over your head stops you. Your hands must be empty.
- Pond-skater sandals (feet): water holds you up. Hold {k:dive} to sink in; {k:jump} at the surface stands you up on it again.
- Mermaid's pearl (neck): you swim three times as fast and the water is clear to your eyes.
- Blink ring (ring): {k:power} and you are where you look, up to 40 m. Never through a wall or a window. It rests 4 seconds.
- Recall locket (neck): hold {k:power} to mark where you stand; press {k:power} later, anywhere, and you are back there. It rests 6 seconds.
- Pathfinder's compass (waist): {k:power} chooses where to (your front door, the places of the island from the nearest, a friend) and a glowing trail on the ground leads there. Hold {k:power} to put it out. Only you see it.

# Seeing
- Lantern circlet (head): a warm light goes with you, and everyone sees by it.
- Moon hood (head): the dark is light, to your eyes only.
- Hawk-eye goggles (face): hold {k:power} to look far; the mouse wheel looks nearer and further.
- Seer's monocle (face): people and animals within 60 m show as glowing shapes, through walls too.

# Other people, animals and things
- Fox ring (ring): nobody sees you or your name. Standing still there is nothing at all; moving, a faint stir of air where you step. You still see yourself, your voice is heard as ever, and what you carry is still seen.
- Chameleon scarf (neck): look at a thing and press {k:power}: you become one like it. {k:power} again and you are yourself.
- Pixie brooch (chest): a quarter of your size for as long as it is on.
- Beastfriend charm (chest): no animal runs from you, and wild ones come up to you and follow.
- Magnet bracelet (wrist): look at a loose thing up to 15 m away and press {k:power}: it flies to your hand.
- Titan belt (waist): what you would drag you lift, and what you throw goes about four times as far.
- Thunder torc (neck): {k:power} is a shout that knocks whoever stands in front of you, within 9 m, off their feet, and pushes loose things away. Nobody is hurt. It rests 12 seconds.",
                "shoes", "gloves", "wings", "homestore", "inventory");      // (Together.Wear.Wearables)
            T("cannons", "Getting around", "Cannons, holes and merchants", "ship cannon gun fire broadside black flag pirate fight harm hole leak patch plank pump sink mast merchant grapple board loot strongbox crew powder ball chain salute",
@"# Who may be fired on
- Friends only when both ships fly the black flag. It hangs at the foremast: going up takes a few seconds, and it comes down slowly. As long as you can see any of it up there, it counts.
- Merchant ships only from a ship that flies the black flag. Nobody ever comes after you by themselves.
- Never in or near a harbor. A shot that isn't fair does nothing at all, and houses, animals and people are never harmed.

# At a cannon
- Step up to it and press {k:use}. Where you look is where it aims, as far as its port allows. Hold {k:aim} to look along the barrel.
- Hold {k:fire} for the powder, let go, hold it for the ball, let go, hold it to ram. She runs out, and {k:fire} fires. A second pair of hands, or your crew, makes it quicker.
- The mouse wheel changes the shot before the ball is in. Round shot goes far and makes holes, chain shot is for sails and masts up close, and a salute is only smoke and thunder: that one is fine in a harbor.
- The ball drops on its way and your own ship moves, so aim high and a little ahead.

# A hired crew
They do what you say from the wheel: fire left side, fire right side, stop firing, load round, chain or salute, patch, pump, black flag up or down, grapple. The guns of a side go one after another.

# When she is hit
- Holes low in her side let the sea in: she lies deeper and goes slower. Go down to a hole and hold {k:use} to nail planks over it.
- At a pump, {k:use}, then hold {k:forward}.
- Torn sails and a lost mast cost speed. A shipyard mends everything.
- With too much water in her she goes down, slowly, with plenty of time to jump. Everybody swims, her small boat stays behind, and she lies in the harbor again as she was, with your things in her. Only the cargo is gone, and some of its crates float: fish them out.

# Merchants
They sail from harbor to harbor with goods. Fired on, one turns away and answers a little; hurt enough, she gives up. Lay your ship alongside, grapple, and step across the planks: her hold and her strongbox are yours. She sails on afterwards, and keeps clear of you for a while.",
                "map", "money");
            // ============================================================== Building
            T("building", "Building", "Build mode: furniture and things", "build mode furniture place move rotate delete copy undo grid catalog item decorate arrange house editor",
@"{k:build} opens build mode (the host, or a friend in rooms given to them). The tabs along the top are its parts: Things, Decorate, Floor plan, Street, Pools.

# Things
- Pick something from the drawer below (search by name) and click where it goes.
- Click anything in the house to pick it up and move it.
- While carrying: Q and E turn it (Shift: finer), G switches the grid, right-click or Esc puts it back.
- Delete removes what you point at. C copies it. Ctrl+Z undoes, Ctrl+Y redoes.

{k:build} again leaves build mode. Everything is saved as you go, and friends see each change as you make it.",
                "decorate", "plan", "pools", "street", "ownmodels");
            T("decorate", "Building", "Paint, wallpaper and floors", "paint wallpaper floor ceiling wall color covering carpet tiles decorate",
@"Build mode, Decorate.
- Pick a covering from the drawer: a paint, a paper, a floor.
- Pick its colors.
- Click a wall, floor or ceiling to cover it. Shift+click covers every wall of the room.
- Delete on a surface puts it back as it was built.",
                "building", "plan");
            T("plan", "Building", "Floor plan: rooms, walls, doors, stairs and stories", "floor plan room wall door window stairs story level basement attic roof lift hatch secret extend house layout architect",
@"Build mode, Floor plan shows the house from above. The house is rebuilt from your plan as you change it. Page Up and Page Down change floor.

# Move and change
- Drag a wall to move it. Hold Alt to take just the stretch under the pointer.
- Point at a door or window: drag slides it along; [ and ] make it narrower and wider; U and J taller and shorter; F hinges it on the other side.
- Point at a room: N names it, O makes it outdoors (a terrace), Delete takes it out (it asks first).

# Add
- Room: drag out a rectangle of at least 1 m each way. Then give it a door.
- Wall: drag across a room to divide it in two.
- Door, Window: click a wall.
- Stairs: click where they start; R turns them. They need a story above.
- Elevator: click where it stands. + and - give it more or fewer stories, R turns its door, K changes its kind.
- Secret doors: bookcase, hidden panel, mirror door, walk-through wall, and a hatch in the floor.
- Stories: add one on top or dig one underneath (eight at most). A flat or a pitched roof (a pitched one is tiled, with gutters and a chimney). A new one is named by its number from the street (First floor at street level, Second floor above it); N on a room renames the room.

Take a stretch of wall out between two rooms and they become one. Ctrl+Z brings anything back. Start again from as built undoes every change to the plan.",
                "building", "doors", "lifts");
            T("pools", "Building", "Swimming pools and ponds", "pool swimming pond dig water tiles deep shallow steps garden lily",
@"Build mode, Pools.
- Choose a ready-made pool or pond and click where to dig it. R turns it, G snaps it or not.
- Or Draw your own: click each corner in turn (Shift keeps a side straight), Enter finishes.
- A pool needs level ground under it, not a room.
- Choose its tiles and edging, and how deep each end is.
- Kind switches it between a swimming pool (tiles, an edge, steps) and a garden pond (an earth bed, stones, bulrushes, irises, lilies; fish come to live in it).",
                "fishkeeping", "building", "moving");
            T("street", "Building", "The street: roads, plots, hedges and mazes", "street road plot land house lamp hedge maze gate arch garden neighbor lane sidewalk",
@"Build mode, Street shows your street from above (the host).

- Road: click where it starts, then on. Click a road's end to carry it on, or its side to branch off. Curbs, sidewalks, lamps and drains follow by themselves.
- Plot: drag out a piece of land (at least 6 m each way). A plot can have a house: design it with the same floor plan tools.
- Click a road or plot to choose it; drag to move it; R turns a chosen plot.
- Lamps: choose the style for the whole street.

# How the houses look outside
The houses are built in brick: a darker plinth at the ground, stone sills and lintels at the windows, corner stones, a stone surround at the front door, a paneled front door in a paint of its own with a brass knob, mail slot, knocker and kick plate, tiled roofs with ridge tiles, gutters, downpipes and a chimney. A lantern hangs by each front door and lights at dusk with the street's lamps. Each numbered house (Number 6) has its number on an enamel plate by the door. All of it follows the floor plan, whatever shape you give the house.
- With a plot chosen, Walls: next color goes through twelve painted bricks and then six bare ones (red, orange, buff, dark red, brown, blue-gray). Roof: next color changes the tiles. Front door: next color repaints the front door (twelve paints, from navy to duck-egg blue); until somebody chooses, each house has one of its own.

# Hedges and mazes
- Lay hedge along the street's open land, at one of three heights.
- Click a length of hedge to put a gate in it, or cut an arch through it.
- Drag out an area and let go to fill it with a maze. Change how twisty it is, or put a clearing with a bench in the middle.",
                "townbuildings", "plan", "restaurant");
            T("townbuildings", "Building", "Town buildings you can go into", "town building open enter inside house flat stories design give store copy tall",
@"In build mode, Street, the island's own buildings can be worked on (the host).
- Click a building to choose it; drag to move it, with all that is in it.
- Open it up: it gets a real inside to walk into, with as many stories as it has.
- Design inside takes you to its floor plan: rooms, stairs, elevators, the same tools as your house.
- Give it a name, change its style, make it a storefront, turn it, or build a copy elsewhere.
- Its doors can be locked, and it can be given to a friend from the phone's Room app.

A very tall building takes a moment to rebuild after each change.",
                "street", "plan", "property");
            T("property", "Building", "Rooms and buildings of your own in a friend's world", "property own room give friend guest bedroom building access permission share decorate",
@"The host can give a friend rooms of their own, or a whole building.
- Host: the phone's Room app, Rooms. Choose the person and the rooms or building.
- The friend then has full say inside: {k:build} lets them move, add and paint what is in their rooms. They can't change the size of the property.
- What a guest adds is bought: from the supermarket's Home aisle, or the Home store on the phone, arriving as boxes to put together.",
                "host", "homestore", "building");
            T("ownmodels", "Building", "Your own models", "own model import blender plugin custom item glb mesh make create",
@"Things you have modeled yourself can stand in the house. The Together plugin for Blender sends a model across with its name, size and how it is used (a seat, a table, something for a wall). In build mode it appears in the drawer under Your own: click to set it down.

Your friends see your own models too: they are sent to everyone in the room.",
                "building");
            // ============================================================== The phone
            T("phone", "The phone", "Your phone and its apps", "phone mobile apps home screen settings theme wallpaper widget app store guide",
@"{k:phone} raises your phone, and lowers it; so does Tab. While it is up, the mouse works its screen.
While you type on it the letters go to the phone, so Tab is the key that puts it away. In a paint fight Tab shows the scores instead.
Flying, {k:autopilot} holds your speed and direction, so both hands are free for it.

# Its apps
- Messages, Phone: write to and call the people in the room, wherever they are.
- Camera, Photos, Voice notes.
- Bank, Groceries (delivered to the door), Home store (furniture and things, as boxes).
- Smart home: lights and party machines. Radio: a radio in your pocket. Music.
- Pets: your animals and fish, and the wild ones getting to know you.
- Hearts: how close you are to everyone, asking somebody to marry you, the wedding, being married.
- Drone, Wings, Streak: your camera drone, your wings' design, the trail your flying shoes leave.
- Room (the host): the people here, and who has which rooms.
- Guide: these pages.
- App Store: apps the house has, made by the host.
- Profile and Settings: your profile, and the phone's own look, sounds and widgets.

A card that slides in about the phone opens it at the right place: press {k:phone} or click the card.",
                "phonecalls", "photos", "drone");
            T("phonecalls", "The phone", "Messages and calls", "message text call video ring answer voice note photo send react",
@"- Messages: write to one person; they get a card and can read it on their phone. Photos and voice notes can be sent, and messages reacted to.
- Phone: call someone. A call is heard wherever they are, however far. A video call shows what your phone's camera sees.
- A ringing call shows as a card until you answer or decline it on the phone.
- Companions have phones too: message or call them.
- Phone settings can silence it: no sounds or banners, and calls go to missed.",
                "phone", "talking");
            T("photos", "The phone", "Camera, photos and picture frames", "camera photo picture selfie film gallery print frame hang wall slideshow glimpse",
@"- The Camera app takes photos and films with the phone's back or front camera. They are kept in Photos.
- Print a photo from Photos: look at a wall (or a free spot), choose a frame, and it hangs where you are looking.
- A picture frame already on the wall: {k:use} on it chooses the photo it shows.
- Photos can go on the TV as a slideshow, and be sent in Messages.",
                "phone", "media", "drone");
        }
    }
}
