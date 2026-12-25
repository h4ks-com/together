using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Cooking;
using Together.Net;
using Together.Player;
using Together.Town;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// The eight Makers of the Seven Shares, the week that is named for them, and what each of them gives. (The lore she
    /// approved on 2026-12-25.) Leave the right thing at a Maker's shrine and you carry that Maker's gift for a day.
    /// </summary>
    public static class Makers
    {
        public sealed class Maker
        {
            public int index; public string id, name, day, likes, gift, does; public Color color;
            /// <summary>Is this what they like? (A catalogue id.)</summary>
            public Func<string, bool> takes;
            /// <summary>"Hoar's", "the Lamp's".</summary>
            public string Of => name.EndsWith("s") ? name + "'" : name + "'s";
        }
        public static readonly Maker Hoar, Lamp, Rain, Kiln, Tide, Root, Deep, Wanderer;
        public static readonly Maker[] All;

        static bool Any(string id, params string[] words) => words.Any(w => id == w || w.EndsWith("*") && id.StartsWith(w.Substring(0, w.Length - 1)));
        static readonly HashSet<string> Breads = new HashSet<string> { "bread", "rye_bread", "bread_rolls", "baguette", "pao_frances", "bagels", "croissants", "pao_de_queijo", "panettone", "bao_buns" };

        static Makers()
        {
            Maker M(string id, string name, string day, string likes, string gift, string does, string color, Func<string, bool> takes) { ColorUtility.TryParseHtmlString(color, out var c); return new Maker { id = id, name = name, day = day, likes = likes, gift = gift, does = does, color = c, takes = takes }; }
            Hoar = M("hoar", "Hoar", "Hoarday", "wool, or something knitted", "Warm feet", "Snow and ice don't slow you.", "#CFE6FF", id => Any(id, "pick_wool", "pick_sock", "wear_chameleon_scarf", "pouf_knitted"));
            Lamp = M("lamp", "the Lamp", "Lampday", "a glass bead or any pretty glass, or a lit lamp", "Lamp sight", "You see in the dark.", "#FFD27A", id => Any(id, "pick_bead", "pick_sea_glass", "pick_lightning_glass", "lamp_*", "lantern_*", "desk_lamp*", "vintage_oil_lamp", "wooden_lantern_01", "brass_diya_lantern", "lampiao", "pumpkin_lantern"));
            Rain = M("rain", "Rain", "Rainday", "fruit, or a song", "Full hands", "Whatever you pick in the wild comes double.", "#7FD8C0", id => Food.Get(id) is Ingredient i && i.kind == "fruit" && !Food.IsChopped(id));
            Kiln = M("kiln", "the Kiln", "Kilnday", "a loaf of bread, or a pot", "Quick fire", "What you cook is done in half the time.", "#FF8A4A", id => id.StartsWith("food_") && Breads.Contains(id.Substring(5)) || Any(id, "pick_clay", "ceramic_pot", "brass_pot*", "pot_enamel*", "cook_pot", "planter_pot_clay", "vase_ceramic", "ceramic_vase*", "vase_meiping", "teapot_set", "gzhel_teapot"));
            Tide = M("tide", "Tide", "Tideday", "a shell, or a fish given back", "The sea's favor", "Fish bite sooner.", "#6AB8F0", id => Any(id, "pick_shell*", "pick_sand_dollar", "food_cockles") || Games.Fish.OfItem(id) != null);
            Root = M("root", "the Root", "Rootday", "an acorn, or honey", "A quiet step", "Animals come to trust you twice as fast.", "#9BD070", id => Any(id, "pick_acorns", "food_honeycomb", "food_honey", "food_sweet_chestnuts"));
            Deep = M("deep", "the Deep", "Deepday", "a stopped watch, or a candle", "The hum", "Places you have not found yet hum when you pass near.", "#B79AF0", id => Any(id, "pick_watch", "candle*", "brass_candleholders", "wooden_candlestick"));
            Wanderer = M("wanderer", "the Wanderer", "Wanderday", "one odd sock", "A tail wind", "You run and fly a little faster.", "#F0B8D8", id => Any(id, "pick_sock"));
            All = new[] { Hoar, Lamp, Rain, Kiln, Tide, Root, Deep, Wanderer }; for (int k = 0; k < All.Length; k++) All[k].index = k;
        }
        public static Maker Called(string s) { s = (s ?? "").ToLowerInvariant().Replace("the ", "").Trim(); return s.Length < 3 ? null : All.FirstOrDefault(m => m.id == s || m.name.ToLowerInvariant().EndsWith(s) || s.Contains(m.id)); }

        // ------------------------------------------------------------------ the week

        /// <summary>For tests: the day of the week it is made to be (below 0: the clock's).</summary>
        public static int TestDay = -1;
        /// <summary>For tests: this many seconds on.</summary>
        public static double TestLater;
        /// <summary>How many days there have been: one an hour, by the room's clock, a new one at sunrise.</summary>
        public static int DayOf(double now) => (int)Math.Floor((now - DayCycle.Sunrise * 60.0) / 3600.0);
        public static int DayNow { get { Fly.Craft.Tick(); return DayOf(Fly.Craft.Now + TestLater); } }
        /// <summary>Whose day it is.</summary>
        public static Maker Of(double now) => All[TestDay >= 0 ? TestDay % 8 : ((DayOf(now) % 8) + 8) % 8];
        public static Maker Today { get { Fly.Craft.Tick(); return Of(Fly.Craft.Now + TestLater); } }
        public static Maker Tomorrow => All[(Today.index + 1) % 8];
        /// <summary>How much of a Maker's day it is, 0 to 1: it comes on with the sunrise and fades before the next.</summary>
        public static float Strength(double now) { if (TestDay >= 0) return 1f; double f = (now - DayCycle.Sunrise * 60.0) / 3600.0; f -= Math.Floor(f); return Mathf.SmoothStep(0, 1, (float)f / 0.06f) * Mathf.SmoothStep(0, 1, (1f - (float)f) / 0.06f); }
    }

    /// <summary>
    /// The Makers' gifts that people carry: one at a time, for a day (an hour). Everybody in the room knows who carries
    /// which, so whoever's game works a thing out (the host's animals, a pan on somebody's stove) can go by it.
    /// </summary>
    public static class Gifts
    {
        public const double Lasts = 3600;
        static readonly Dictionary<string, (Makers.Maker m, double till)> _of = new Dictionary<string, (Makers.Maker, double)>(); static bool _read, _testing, _warned; static NetGame _heard; static bool _in;
        static string FilePath => Path.Combine(Application.persistentDataPath, "gift.json"); static bool Kept => !_testing && !NetGame.Headless && !Application.isBatchMode && HouseLayout.SaveEnabled;
        public static void TestFresh() { _testing = true; _read = true; _of.Clear(); }
        static string Me => NetGame.Instance != null ? NetGame.Instance.playerName ?? "" : "";
        public static bool Has(string who, Makers.Maker m) => who != null && _of.TryGetValue(who, out var g) && g.m == m && Gather.Now < g.till;
        public static bool Mine(Makers.Maker m) => Has(Me, m);
        /// <summary>What I carry, and how many minutes more (null: nothing).</summary>
        public static Makers.Maker Carried(out float minutes) { minutes = 0; if (!_of.TryGetValue(Me, out var g) || Gather.Now >= g.till) return null; minutes = (float)((g.till - Gather.Now) / 60); return g.m; }

        /// <summary>It is mine for a day from now (two, from a Seat), in place of any other.</summary>
        public static void Give(Makers.Maker m, int days = 1)
        {
            _of[Me] = (m, Gather.Now + Lasts * days); _warned = false; Tell(NetGame.Everyone); Write();
        }
        /// <summary>Given up (what was left for it was taken back).</summary>
        public static void Drop() { if (!_of.TryGetValue(Me, out var g)) return; _of[Me] = (g.m, 0); NetGame.Instance?.SendEnvelope(NetGame.Everyone, Kind, g.m.id + " 0 " + Me); Write(); _of.Remove(Me); }
        static void Write() { if (Kept) try { var g = _of[Me]; File.WriteAllText(FilePath, new JObject { ["maker"] = g.m.id, ["till"] = Math.Round(g.till) }.ToString()); } catch (Exception e) { Debug.LogWarning("[Gifts] " + e.Message); } }
        const string Kind = "maker.gift", AskKind = "maker.gifts";
        static void Tell(byte to) { var net = NetGame.Instance; if (net == null || !net.InRoom || !_of.TryGetValue(Me, out var g) || Gather.Now >= g.till) return; net.SendEnvelope(to, Kind, g.m.id + " " + (int)(g.till - Gather.Now) + " " + Me); }

        /// <summary>Every frame (Shrines calls it).</summary>
        public static void Tick()
        {
            Eyes(); var net = NetGame.Instance; if (net != null && net != _heard)
            {
                _heard = net; _in = false;
                net.EnvelopeReceived += (from, kind, head, _) => { if (from == net.MyId) return; if (kind == AskKind) { Tell(from); return; } if (kind != Kind) return; var p = (head ?? "").Split(new[] { ' ' }, 3); if (p.Length < 3 || p[2] == Me || !int.TryParse(p[1], out int left)) return; var m = Makers.All.FirstOrDefault(x => x.id == p[0]); if (m != null) _of[p[2]] = (m, Gather.Now + Mathf.Clamp(left, 0, 2 * (int)Lasts)); };
            }
            // (somebody who has just come in asks once their game is ready to hear it)
            bool room = net != null && net.InRoom; if (room && !_in) net.SendEnvelope(NetGame.Everyone, AskKind, ""); _in = room;
            if (!_read && Me != "") { _read = true; if (Kept) try { if (File.Exists(FilePath)) { var o = JObject.Parse(File.ReadAllText(FilePath)); var m = Makers.All.FirstOrDefault(x => x.id == (string)o["maker"]); double till = (double)o["till"]; if (m != null && till > Gather.Now) { _of[Me] = (m, till); Tell(NetGame.Everyone); } } } catch (Exception e) { Debug.LogWarning("[Gifts] " + e.Message); } }
            if (_of.TryGetValue(Me, out var g))
            {
                double left = g.till - Gather.Now; if (left < 300 && left > 0 && !_warned) { _warned = true; UI.Toasts.Tell("star", $"{Cap(g.m.Of)} gift: five minutes more", "Leave something at a shrine again to carry one on.", "gift", 6f); }
                if (left <= 0) { _of.Remove(Me); UI.Toasts.Tell("star", $"{Cap(g.m.Of)} gift is over", $"{g.m.gift}: gone for now. Any shrine will do for the next.", "gift", 6f); }
            }
        }
        public static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        // ------------------------------------------------------------------ what they do

        static float[] _w; static float _snowAt, _snow;
        /// <summary>How deep in snow somebody's feet are, 0 to 1 (0 on a road, which is kept clear).</summary>
        public static float DeepSnow(Vector3 feet)
        {
            if (!BigLand.There || Ground.Field == null || BigLand.Own(feet.x, feet.z) > 0.3f || feet.y > Ground.Field.At(feet.x, feet.z) + 0.5f) return 0; if (BigLand.Lined(feet.x, feet.z) && BigLand.RoadOut(feet.x, feet.z) < 0.6f) return 0; return Mathf.Clamp01((BigLand.CoverAt(feet.x, feet.z).x - 0.5f) / 0.35f);
        }
        /// <summary>How fast somebody goes on their feet, against the usual: slower in deep snow unless their feet are warm, faster with the wind behind them.</summary>
        public static float Stride(Vector3 feet)
        {
            if (Time.time > _snowAt || Time.time < _snowAt - 1) { _snowAt = Time.time + 0.2f; _snow = DeepSnow(feet); } float s = 1f; if (_snow > 0 && !WarmFeet) { s *= Mathf.Lerp(1f, 0.74f, _snow); if (_snow > 0.6f && !NetGame.Headless && !Application.isBatchMode) UI.Hints.Once("deepsnow", "Deep snow", "It is slow going up here, off the roads. Warm feet would help: Hoar gives them to whoever leaves something of wool at one of the shrines, and a pair of wedding socks does as well.", "shrines"); }
            return s * Wind;
        }
        /// <summary>Hoar's gift, or a pair of wedding socks: that is what they are for.</summary>
        public static bool WarmFeet => Mine(Makers.Hoar) || Love.Socks.Wears(Me);
        /// <summary>The Wanderer behind you: running and flying. On the Wanderer's own day a little of it is everybody's.</summary>
        public static float Wind => (Mine(Makers.Wanderer) ? 1.15f : Makers.Today == Makers.Wanderer && BigLand.There ? 1.05f : 1f) * (Telling.Whole ? 1.04f : 1f);      // (whoever knows the eighth mark is known to the wind)
        /// <summary>How much more somebody sees by night (stops of exposure).</summary>
        public static float Sight { get; private set; }
        static float _nextSight;
        /// <summary>The eyes getting used to it, a little at a time (every frame): by night, out of doors most.</summary>
        static void Eyes()
        {
            float want = Mine(Makers.Lamp) && Weather.One != null ? 1.5f * Weather.One.Night * Mathf.Lerp(1f, 0.3f, Weather.One.Covered) : 0f; if (Mathf.Abs(want - Sight) < 0.004f) return; Sight = Mathf.MoveTowards(Sight, want, Time.unscaledDeltaTime * 0.6f); if (Time.unscaledTime > _nextSight) { _nextSight = Time.unscaledTime + 0.05f; Weather.One?.Regrade(); }
        }
        /// <summary>How fast a pan here cooks: twice as fast with the Kiln's gift at the stove.</summary>
        public static float Fire(Vector3 at)
        {
            if (_of.Count == 0) return 1f; foreach (var kv in _of) if (kv.Value.m == Makers.Kiln && Gather.Now < kv.Value.till && Whereabouts(kv.Key) is Vector3 p && (p - at).sqrMagnitude < 36f) return 2f; return 1f;
        }
        static Vector3? Whereabouts(string who)
        {
            if (who == Me) { var me = Media.Radio.LocalPlayer(); return me != null ? me.transform.position : (Vector3?)null; }
            var net = NetGame.Instance; if (net == null) return null; foreach (var o in net.Others) if (o != null && o.playerName == who) return o.transform.position; return null;
        }
    }
}
