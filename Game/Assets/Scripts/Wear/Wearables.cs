using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Wear
{
    /// <summary>
    /// Twenty things to wear, each with a power of its own (asked for on 2026-12-23: "think of skyrim, and then think of 20
    /// extra wearables that all have some different power"). One is worn in each place of the body (one ring, one thing
    /// round the neck...). Like the shoes and the gloves, nobody sees them once they are on, only what they do. Use puts
    /// one on, the key that takes shoes off takes the last one off, and they go in and out of the inventory.
    /// Powers that need a key share two: POWER uses the chosen one, NEXT POWER chooses among those worn.
    /// </summary>
    public static class Wearables
    {
        public class Kind
        {
            public string id, name, place, about;
            public float price;
            /// <summary>Its power is used with the POWER key (the others just work while worn).</summary>
            public bool keyed;
            /// <summary>A line for whoever has just put it on ({power}, {next}, {hang}, {jump}... are keys).</summary>
            public string how;
        }

        public const string Fox = "wear_fox_ring", Cloak = "wear_feather_cloak", Boots = "wear_spring_boots", Anklets = "wear_cloud_anklets",
            Gecko = "wear_gecko_gloves", Sandals = "wear_pond_sandals", Pearl = "wear_mermaid_pearl", Circlet = "wear_lantern_circlet",
            Goggles = "wear_hawk_goggles", Blink = "wear_blink_ring", Locket = "wear_recall_locket", Magnet = "wear_magnet_bracelet",
            Torc = "wear_thunder_torc", Scarf = "wear_chameleon_scarf", Charm = "wear_beast_charm", Monocle = "wear_seer_monocle",
            Brooch = "wear_pixie_brooch", Belt = "wear_titan_belt", Hood = "wear_moon_hood", Compass = "wear_path_compass";
        public const string RedCap = "wear_red_cap", TailTeal = "wear_tail_teal", TailCoral = "wear_tail_coral", TailViolet = "wear_tail_violet", TailGold = "wear_tail_gold";

        // numbers of the powers (the test measures against these)
        public const float JumpTimes = 5f, FallSpeed = 2.2f, SwimTimes = 3f, BlinkFar = 40f, BlinkRest = 4f, RecallRest = 6f, MagnetFar = 15f,
            ThunderFar = 9f, ThunderRest = 12f, ThunderHalfAngle = 35f, SeerFar = 60f, PixieSize = 0.25f, ThrowTimes = 4f, ClimbSpeed = 2.2f,
            LanternFar = 9f, ZoomLeast = 2f, ZoomMost = 12f;
        public const float TailTimes = 3.4f, TailPearlTimes = 4.2f;
        public const int AirJumps = 2;

        /// <summary>The twenty, in the order the Home store and Help list them.</summary>
        public static readonly Kind[] All =
        {
            new Kind { id = Fox, name = "fox ring", place = "ring", price = 899f, about = "nobody sees you: not at all while you stand still, a faint stir of air where you step while you move",
                how = "You're wearing the fox ring. Nobody else sees you: stand still and there is nothing at all, move and a faint stir of air shows where you step. You still see yourself. {hang} takes it off." },
            new Kind { id = Cloak, name = "featherfall cloak", place = "back", price = 449f, about = "you fall slowly from any height, steer as you come down, and always land on your feet",
                how = "You're wearing the featherfall cloak. From any height you drift down slowly, steer with the walking keys, and land on your feet. {hang} takes it off." },
            new Kind { id = Boots, name = "springheel boots", place = "feet", price = 349f, about = "you jump about five times as high",
                how = "You're wearing the springheel boots: {jump} jumps about five times as high. {hang} takes them off." },
            new Kind { id = Anklets, name = "cloudstep anklets", place = "ankle", price = 399f, about = "two more jumps in mid-air",
                how = "You're wearing the cloudstep anklets: press {jump} again in the air, twice over, and you jump off nothing. {hang} takes them off." },
            new Kind { id = Gecko, name = "gecko gloves", place = "hands", price = 499f, about = "you climb walls",
                how = "You're wearing the gecko gloves. Walk into a wall and keep {forward} held: you climb it. {back} climbs down, {left} and {right} go sideways, let go and you hang there, {jump} pushes off. {hang} takes them off." },
            new Kind { id = Sandals, name = "pond-skater sandals", place = "feet", price = 299f, about = "you walk on water",
                how = "You're wearing the pond-skater sandals: water holds you up like a floor. Hold {dive} to sink in and swim. {hang} takes them off." },
            new Kind { id = Pearl, name = "mermaid's pearl", place = "neck", price = 449f, about = "you swim three times as fast and see clearly under water",
                how = "You're wearing the mermaid's pearl: you swim three times as fast, and the water is clear to your eyes. {hang} takes it off." },
            new Kind { id = Circlet, name = "lantern circlet", place = "head", price = 199f, about = "a warm light goes with you",
                how = "You're wearing the lantern circlet: a warm light goes wherever you go, and everyone sees by it. {hang} takes it off." },
            new Kind { id = Goggles, name = "hawk-eye goggles", place = "face", price = 249f, keyed = true, about = "hold the power key to look far; the wheel looks nearer and further",
                how = "You're wearing the hawk-eye goggles. Hold {power} to look far away; the mouse wheel looks nearer and further. {hang} takes them off." },
            new Kind { id = Blink, name = "blink ring", place = "ring", price = 949f, keyed = true, about = "you jump at once to where you look, up to 40 m, never through a wall",
                how = "You're wearing the blink ring. Look at a spot you can see and press {power}: you are there. Up to 40 m, never through a wall, and it rests 4 seconds. {hang} takes it off." },
            new Kind { id = Locket, name = "recall locket", place = "neck", price = 599f, keyed = true, about = "it remembers a spot and brings you back to it",
                how = "You're wearing the recall locket. Hold {power} a moment to mark where you stand; press {power} anywhere later and you are back there. {hang} takes it off." },
            new Kind { id = Magnet, name = "magnet bracelet", place = "wrist", price = 399f, keyed = true, about = "a loose thing you look at, up to 15 m away, flies to your hand",
                how = "You're wearing the magnet bracelet. Look at a loose thing up to 15 m away and press {power}: it flies to your hand. {hang} takes it off." },
            new Kind { id = Torc, name = "thunder torc", place = "neck", price = 749f, keyed = true, about = "a shout that knocks over whoever stands in front of you and pushes loose things away; nobody is hurt",
                how = "You're wearing the thunder torc. {power} is a shout that knocks whoever is in front of you off their feet and pushes loose things away. Nobody is hurt. It rests 12 seconds. {hang} takes it off." },
            new Kind { id = Scarf, name = "chameleon scarf", place = "neck", price = 699f, keyed = true, about = "you become the thing you look at; again and you are yourself",
                how = "You're wearing the chameleon scarf. Look at a thing and press {power}: you become one like it. {power} again and you are yourself. {hang} takes it off." },
            new Kind { id = Charm, name = "beastfriend charm", place = "chest", price = 249f, about = "animals don't run from you; wild ones come up to you and follow",
                how = "You're wearing the beastfriend charm: no animal runs from you, and wild ones come up to you and follow you about. {hang} takes it off." },
            new Kind { id = Monocle, name = "seer's monocle", place = "face", price = 799f, about = "people and animals within 60 m show through walls as glowing shapes",
                how = "You're wearing the seer's monocle: people and animals within 60 m show as glowing shapes, through walls too. {hang} takes it off." },
            new Kind { id = Brooch, name = "pixie brooch", place = "chest", price = 549f, about = "you are a quarter of your size",
                how = "You're wearing the pixie brooch: you are a quarter of your size for as long as it is on. {hang} takes it off." },
            new Kind { id = Belt, name = "titan belt", place = "waist", price = 649f, about = "you lift furniture that is otherwise dragged, and throw things about four times as far",
                how = "You're wearing the titan belt: what you would drag you now lift, and what you throw goes about four times as far. {hang} takes it off." },
            new Kind { id = Hood, name = "moon hood", place = "head", price = 229f, about = "you see in the dark",
                how = "You're wearing the moon hood: the dark is light to your eyes (only to yours). {hang} takes it off." },
            new Kind { id = Compass, name = "pathfinder's compass", place = "waist", price = 179f, keyed = true, about = "a glowing trail on the ground to a place you choose",
                how = "You're wearing the pathfinder's compass. {power} chooses where to: home, a place on the island, a friend; a glowing trail on the ground leads there. Hold {power} to put the trail out. {hang} takes it off." },
        };

        /// <summary>From Undertow, the town under the sea (World/SeaTown.cs), and to be had nowhere else: four tails out of its market, and the red cap that is
        /// only ever borrowed (it hangs in the Bell). Not of the twenty.</summary>
        public static readonly Kind[] Sea =
        {
            new Kind { id = TailTeal, name = "teal tail", place = "legs", price = 549f, about = "in the water you have a fish's tail and swim more than three times as fast; on dry ground your own legs",
                how = "You're wearing the teal tail. In the water it takes the place of your legs, and you swim more than three times as fast; on dry ground you have your own legs again. {hang} takes it off." },
            new Kind { id = TailCoral, name = "coral tail", place = "legs", price = 549f, about = "in the water you have a fish's tail and swim more than three times as fast; on dry ground your own legs",
                how = "You're wearing the coral tail. In the water it takes the place of your legs, and you swim more than three times as fast; on dry ground you have your own legs again. {hang} takes it off." },
            new Kind { id = TailViolet, name = "violet tail", place = "legs", price = 599f, about = "in the water you have a fish's tail and swim more than three times as fast; on dry ground your own legs",
                how = "You're wearing the violet tail. In the water it takes the place of your legs, and you swim more than three times as fast; on dry ground you have your own legs again. {hang} takes it off." },
            new Kind { id = TailGold, name = "golden tail", place = "legs", price = 649f, about = "in the water you have a fish's tail and swim more than three times as fast; on dry ground your own legs",
                how = "You're wearing the golden tail. In the water it takes the place of your legs, and you swim more than three times as fast; on dry ground you have your own legs again. {hang} takes it off." },
            new Kind { id = RedCap, name = "red cap", place = "head", price = 0f, about = "borrowed in the Bell of Undertow: you breathe under water",
                how = "You've borrowed a red cap: you breathe under water with it, see further down here, and stay where you stop. It goes back to its hook by itself when you have swum away from Undertow; {hang} takes it off sooner." },
        };
        public static bool IsTail(string id) => id != null && id.StartsWith("wear_tail_");
        static readonly Kind[] Had = All.Concat(Sea.Where(k => k.id != RedCap)).ToArray();

        static readonly Dictionary<string, Kind> ById = All.Concat(Sea).ToDictionary(k => k.id);
        /// <summary>The catalogue ids of all twenty.</summary>
        public static readonly string[] Ids = All.Select(k => k.id).ToArray();
        public static IEnumerable<KeyValuePair<string, float>> Prices => Had.Select(k => new KeyValuePair<string, float>(k.id, k.price));

        public static Kind KindOf(string catalogueId)
        {
            if (string.IsNullOrEmpty(catalogueId)) return null;
            int cut = catalogueId.IndexOfAny(new[] { '@', '#', '~' });
            return ById.TryGetValue(cut < 0 ? catalogueId : catalogueId.Substring(0, cut), out var k) ? k : null;
        }
        /// <summary>By what somebody calls it ("blink ring", "the cloak", "wear_blink_ring").</summary>
        public static Kind Named(string words)
        {
            string w = (words ?? "").Trim().ToLowerInvariant(); if (w.StartsWith("the ")) w = w.Substring(4); if (w.Length == 0) return null;
            return Had.FirstOrDefault(k => k.id == w || k.name == w) ?? Had.FirstOrDefault(k => k.name.Contains(w) || w.Contains(k.name))
                ?? Had.FirstOrDefault(k => w.Split(' ').Any(x => x.Length > 3 && k.name.Split(' ', '-', '\'').Contains(x)));
        }
        public static string The(Kind k) => "the " + k.name;
        public static bool Plural(Kind k) => k.name.EndsWith("s") && k.id != Compass;

        /// <summary>While this is set no power does anything (a paint fight sets it); things stay on.</summary>
        public static bool Banned;

        /// <summary>Putting the first on means the second, which is on, comes off: they go on the same place of the body
        /// (shoes share the feet with the boots and the sandals, the comet gloves share the hands with the gecko gloves).</summary>
        public static bool Clash(string putOn, string worn)
        {
            var a = KindOf(putOn); var b = KindOf(worn);
            if (a != null && b != null) return a.place == b.place;
            if (a != null) return a.place == "feet" && Together.Fly.Shoes.KindOf(worn) != null || a.place == "hands" && Together.Fly.Gloves.Is(worn);
            if (b != null) return b.place == "feet" && Together.Fly.Shoes.KindOf(putOn) != null || b.place == "hands" && Together.Fly.Gloves.Is(putOn);
            return false;
        }

        // ------------------------------------------------------------------ me

        static FirstPersonController Me => Media.Radio.LocalPlayer();
        /// <summary>I have this one on, and powers are allowed.</summary>
        public static bool Mine(string id) { var me = Me; return me != null && me.Wears(id); }
        /// <summary>The titan belt is on me: what is dragged is lifted.</summary>
        public static bool Strong => Mine(Belt);
        /// <summary>How many times as fast what I throw leaves my hand (twice the speed is four times as far).</summary>
        public static float Throw => Strong ? Mathf.Sqrt(ThrowTimes) : 1f;

        // ------------------------------------------------------------------ everybody else (told by WearHub's messages)

        public class Other { public readonly HashSet<string> keys = new HashSet<string>(), ids = new HashSet<string>(); public float heard; }
        public static readonly Dictionary<byte, Other> Others = new Dictionary<byte, Other>();

        /// <summary>This player (not me) has the thing with this key on.</summary>
        public static bool OtherHasKey(byte id, string key) => key != null && Others.TryGetValue(id, out var o) && o.keys.Contains(key);
        /// <summary>This player (me or another) wears one of this kind.</summary>
        public static bool Wears(byte player, string id)
        {
            var net = NetGame.Instance;
            if (net != null && player == net.MyId || net == null) { var me = Me; return me != null && me.HasOn(id); }
            return Others.TryGetValue(player, out var o) && o.ids.Contains(id);
        }
        /// <summary>The one who goes by this name wears the beastfriend charm (wild animals are thought by the host).</summary>
        public static bool Beastfriend(string playerName)
        {
            if (Banned || string.IsNullOrEmpty(playerName)) return false;
            var net = NetGame.Instance; if (net == null) return false;
            if (playerName == net.playerName) { var me = Me; return me != null && me.HasOn(Charm); }
            foreach (var o in net.Others) if (o != null && o.playerName == playerName) return Wears(o.id, Charm);
            return false;
        }
        /// <summary>Nobody can see this other player now (the fox ring, and standing still or moving alike).</summary>
        public static bool Unseen(byte player) => !Banned && WearHub.One != null && WearHub.One.Hidden(player);

        // ------------------------------------------------------------------ getting one (the console, tests, companions)

        /// <summary>Puts a new one down at this spot (as buying it would). Its key, or null if the catalogue has no such model.</summary>
        public static string Give(string id, Vector3 at)
        {
            var k = KindOf(id) ?? Named(id); if (k == null) return null;
            if (Resources.Load<GameObject>("Catalogue/" + k.id) == null) { Debug.LogWarning("[Wear] no model in the catalogue for " + k.id); return null; }
            if (Physics.Raycast(at + Vector3.up * 0.9f, Vector3.down, out var g, 6f, ~0, QueryTriggerInteraction.Ignore)) at = g.point;
            var s = new HouseLayout.State { key = HouseLayout.NewKey(), id = k.id, present = true, pos = at, rot = Quaternion.identity };
            var net = NetGame.Instance; if (net != null) net.SendHandPlace(s); else HouseLayout.Apply(s, true);
            Debug.Log($"[Wear] a new {k.name} at {at} ({s.key})");
            return s.key;
        }
        /// <summary>A new one for this player (me: 0 or my id): at their feet. Its key.</summary>
        public static string Give(byte player, string id)
        {
            var net = NetGame.Instance; var t = net != null ? net.TransformOfPlayer(player) : null; if (t == null) t = Me != null ? Me.transform : null;
            return t == null ? null : Give(id, t.position + t.forward * 0.6f);
        }
        /// <summary>The one with this key, once it is there.</summary>
        public static Wearable ByKey(string key) => key != null && Placed.All.TryGetValue(key, out var p) && p != null ? p.GetComponent<Wearable>() : null;
        /// <summary>One of this kind lying free, the nearest to here.</summary>
        public static Wearable Free(string id, Vector3 near)
        {
            var net = NetGame.Instance;
            return Wearable.All.Where(w => w != null && w.kind != null && w.kind.id == id && w.placed != null && !w.Taken && (net == null || !net.HeldByOther(w.placed.key)))
                .OrderBy(w => (w.transform.position - near).sqrMagnitude).FirstOrDefault();
        }

        /// <summary>How dark it is, 0 (day) to 1 (night): the moon hood sees by it. From the mood now; whatever makes day and
        /// night later may put its own measure here.</summary>
        public static System.Func<float> Darkness = () =>
        {
            var net = NetGame.Instance; string m = net != null ? net.MoodNow : null;
            return m == "night" ? 1f : m == "eerie" ? 0.85f : m == "dusk" ? 0.45f : 0f;
        };

        /// <summary>The keys in a how-to line.</summary>
        public static string Keys(string line)
        {
            foreach (var a in new[] { "power", "next_power", "hang", "jump", "forward", "back", "left", "right", "dive" })
                if (line.Contains("{" + a + "}")) line = line.Replace("{" + a + "}", Controls.Describe(Controls.Get(a)[0]));
            return line;
        }
    }
}
