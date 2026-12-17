using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Net;
using UnityEngine;

namespace Together.Player
{
    /// <summary>A trade: one asks, the other agrees, and a round cloth unrolls on the ground between them, half each. Each lays
    /// out what they would give (things from their inventory, coins), either may look at all of it closely, and each presses
    /// their seal. Changing anything breaks both seals. With both pressed the cloth gathers into two tied bundles and each goes
    /// to the other. Nothing leaves an inventory before that moment. The one who asked says when it is done, once, so it is the
    /// same trade in both games. Everyone about sees it (TradeCloth.cs).</summary>
    public class Trade
    {
        const string Envelope = "trade"; const float AskFor = 30f, Reach = 4f, TooFar = 6f;
        public class Side { public byte id; public string name; public List<string> things = new List<string>(); public int pence, rev; public string seal; public bool Empty => things.Count == 0 && pence == 0; }

        public readonly Side[] sides = new Side[2]; public Vector3 at; public float yaw; public TradeCloth cloth; float _sealedAt; List<string> _gave, _got; int _gavePence, _gotPence; string _pressed; static Trade _last;
        public string Hash => sides[0].rev + ":" + sides[1].rev;
        public bool Sealed(int i) => sides[i].seal != null && sides[i].seal == Hash;

        static readonly List<Trade> All = new List<Trade>(); static NetGame _net; static byte _askedBy = 255, _iAsked = 255; static float _askedAt = -99f, _iAskedAt = -99f;
        /// <summary>The trade I am in, or null.</summary>
        public static Trade Mine { get; private set; }
        static byte Me => _net != null ? (byte)_net.MyId : (byte)0;
        public int MySide => sides[0].id == Me ? 0 : 1;
        public Side My => sides[MySide]; public Side Theirs => sides[1 - MySide];
        /// <summary>Who has asked me and waits for an answer (null: nobody).</summary>
        public static string AskedBy => _askedBy != 255 && Time.time - _askedAt < AskFor && _net != null ? _net.NameOf(_askedBy) : null;
        public static bool IAsked => _iAsked != 255 && Time.time - _iAskedAt < AskFor;
        /// <summary>(what happened: "asked", "agreed", "refused", "offer", "sealed", "broken", "done", "stopped"; who; more about it)</summary>
        public static event Action<string, string, string> Happened;

        // ------------------------------------------------------------------ asking

        /// <summary>The key: agree if somebody asked me, roll my cloth up if there is one, else ask whoever I look at.</summary>
        public static void Key(FirstPersonController me)
        {
            if (Mine != null) { Stop("you rolled the cloth up"); return; }
            if (AskedBy != null) { Say(Agree()); return; }
            var who = InView(me); if (who == null) { Say("Look at somebody near you to ask them to trade."); return; } Say(Ask(who.id));
        }
        static void Say(string s) { var me = Media.Radio.LocalPlayer(); if (s != null && me != null && !me.aiDriven && !NetGame.Headless) UI.Toasts.Say("hand", Inventory.Cap(s), "trade"); }
        static string K(string id) => Controls.Describe(Controls.Get(id)[0]);
        static RemotePlayer InView(FirstPersonController me)
        {
            if (me == null || me.head == null || _net == null) return null; RemotePlayer best = null; float most = 0.86f;
            foreach (var p in _net.Others) { if (p == null) continue; var d = p.transform.position + Vector3.up * 1.2f - me.EyePoint; if (d.magnitude > Reach + 0.5f) continue; float f = Vector3.Dot(d.normalized, me.head.forward); if (f > most) { most = f; best = p; } }
            return best;
        }
        static RemotePlayer Person(byte id) => _net?.Others.FirstOrDefault(p => p != null && p.id == id);

        /// <summary>Asks them. What to tell me about it.</summary>
        public static string Ask(byte id)
        {
            var me = Media.Radio.LocalPlayer(); var p = Person(id); if (me == null || p == null) return "they aren't here"; string name = _net.NameOf(id); if (Mine != null) return "you are trading already";
            if ((p.transform.position - me.transform.position).magnitude > Reach) return $"{name} is too far off: go up to them first"; if (All.Any(t => t.sides.Any(s => s.id == id))) return $"{name} is trading with somebody already";
            _iAsked = id; _iAskedAt = Time.time; Send(new JObject { ["a"] = "ask", ["to"] = id }); return $"you asked {name} to trade; it is up to them";
        }
        public static string Agree()
        {
            if (AskedBy == null) return "nobody has asked you"; byte id = _askedBy; var me = Media.Radio.LocalPlayer(); var p = Person(id); string name = _net.NameOf(id);
            if (p == null || (p.transform.position - me.transform.position).magnitude > Reach + 1.5f) return $"{name} is too far off now"; _askedBy = 255; Send(new JObject { ["a"] = "yes", ["to"] = id }); return $"you agreed to trade with {name}";
        }
        public static string Refuse(string why)
        {
            if (AskedBy == null) return "nobody has asked you"; byte id = _askedBy; _askedBy = 255; Send(new JObject { ["a"] = "no", ["to"] = id, ["why"] = why ?? "" }); return $"you said no to trading with {_net.NameOf(id)}";
        }

        // ------------------------------------------------------------------ laying things out

        /// <summary>How many of mine like this one are on the cloth.</summary>
        public static int OnCloth(string raw) => Mine == null ? 0 : Mine.My.things.Count(x => x == raw);
        /// <summary>This one (the last of several alike) is on the cloth, and can't be used for anything else meanwhile.</summary>
        public static bool Holds(IList<string> raw, int i)
        {
            if (Mine == null || i < 0 || i >= raw.Count) return false; int laid = OnCloth(raw[i]); if (laid == 0) return false; int after = 0; for (int k = i + 1; k < raw.Count; k++) if (raw[k] == raw[i]) after++; return after < laid;
        }
        public static string Lay(int i)
        {
            if (Mine == null) return "you aren't trading"; var all = Inventory.All; if (i < 0 || i >= all.Count) return "it isn't in your inventory"; if (Inventory.OnCloth(i)) return "that is on the cloth already"; if (all[i].OfTheHouse) return "that belongs to this house: it can't be traded";
            Mine.My.things.Add(all[i].Write()); Mine.Offer(); return null;
        }
        public static string TakeBack(int laid) { if (Mine == null || laid < 0 || laid >= Mine.My.things.Count) return "it isn't on the cloth"; Mine.My.things.RemoveAt(laid); Mine.Offer(); return null; }
        public static string Coins(int pence)
        {
            if (Mine == null) return "you aren't trading"; int most = (int)Math.Min(Cooking.Wallet.Mine * 100 + 0.5, 2000000000.0); pence = Mathf.Max(0, pence); if (pence > most) return $"you have {Cooking.Food.Money(most / 100f)} to give at most";
            if (pence == Mine.My.pence) return null; Mine.My.pence = pence; Mine.Offer(); return null;
        }
        void Offer() { My.rev++; Broken(); Send(new JObject { ["a"] = "lay", ["things"] = new JArray(My.things), ["pence"] = My.pence, ["rev"] = My.rev }); cloth?.Refresh(); Inventory.Touch(); }
        void Broken() { bool any = sides[0].seal != null || sides[1].seal != null; sides[0].seal = sides[1].seal = null; if (any) { cloth?.SealsBroke(); Happened?.Invoke("broken", null, null); } }

        /// <summary>Presses my seal, or lifts it again. Null: done; else why not.</summary>
        public static string Press()
        {
            var t = Mine; if (t == null) return "you aren't trading"; if (t.My.seal != null) { if (Time.time - t._sealedAt < 0.4f) return null; t.My.seal = null; Send(new JObject { ["a"] = "lift" }); t.cloth?.Refresh(); Inventory.Touch(); return null; }
            if (t.My.Empty && t.Theirs.Empty) return "there is nothing on the cloth yet"; int after = Inventory.Count - t.My.things.Count + t.Theirs.things.Count; if (after > Inventory.Most) return $"you would have {after} things, and your inventory holds {Inventory.Most}";
            if (t.My.pence > Cooking.Wallet.Mine * 100 + 0.5) return "you haven't that much money any more";
            t.My.seal = t._pressed = t.Hash; t._sealedAt = Time.time; t._gave = t.My.things.ToList(); t._got = t.Theirs.things.ToList(); t._gavePence = t.My.pence; t._gotPence = t.Theirs.pence;
            Send(new JObject { ["a"] = "seal", ["h"] = t.My.seal }); t.cloth?.Refresh(); t.cloth?.Stamp(t.MySide); Inventory.Touch(); t.TryFinish(); return null;
        }

        /// <summary>Both pressed, for exactly what lies there: the one who asked says it is done.</summary>
        void TryFinish() { if (MySide != 0 || Mine != this || !Sealed(0) || !Sealed(1)) return; Send(new JObject { ["a"] = "done", ["h"] = Hash }); Finish(); }
        void Finish()
        {
            var other = Theirs; foreach (var raw in _gave) Inventory.RemoveRaw(raw); foreach (var raw in _got) Inventory.Add(Inventory.Entry.Read(raw));
            if (_gavePence > 0) { var pay = Cooking.Wallet.SendMine(other.name, _gavePence / 100.0, "a trade"); pay.ContinueWith(x => { if (!x.Result.ok) Debug.LogWarning("[Trade] the bank: " + x.Result.said); }); }
            string got = List(_got, _gotPence), gave = List(_gave, _gavePence); Debug.Log($"[Trade] done with {other.name}: gave {gave}, got {got}"); Say($"Traded with {other.name}: you have {got}."); if (Mine == this) Mine = null; _last = null; All.Remove(this); if (cloth != null) cloth.Gather(); Inventory.Touch(); Happened?.Invoke("done", other.name, $"you gave {gave} and got {got}");
        }
        public static string List(IEnumerable<string> raw, int pence) { var l = raw.Select(r => Inventory.Entry.Read(r).Name).ToList(); if (pence > 0) l.Add(Cooking.Food.Money(pence / 100f)); return l.Count == 0 ? "nothing" : l.Count == 1 ? l[0] : string.Join(", ", l.Take(l.Count - 1)) + " and " + l[l.Count - 1]; }

        public static void Stop(string why) { var t = Mine; if (t == null) return; Send(new JObject { ["a"] = "stop" }); t.End(why, null); }
        void End(string why, string who) { if (Mine == this) { Mine = null; _last = this; Say(why); Happened?.Invoke("stopped", who, why); } All.Remove(this); cloth?.RollUp(); Inventory.Touch(); }

        // ------------------------------------------------------------------ between the games

        static void Send(JObject j) { if (_net != null && _net.InRoom) _net.SendEnvelope(NetGame.Everyone, Envelope, j.ToString(Formatting.None)); }

        /// <summary>Called every frame by the kitchen.</summary>
        public static void Tick()
        {
            var net = NetGame.Instance; if (net == null) return; if (net != _net) { _net = net; net.EnvelopeReceived += Heard; }
            if (Mine != null)
            {
                var me = Media.Radio.LocalPlayer(); var p = Person(Mine.Theirs.id); if (p == null) Mine.End($"{Mine.Theirs.name} has gone: the trade is off", Mine.Theirs.name); else if (me != null && ((me.transform.position - Mine.at).magnitude > TooFar || me.Hurled)) Stop("you went away from the cloth, and it rolled itself up");
            }
            for (int i = All.Count - 1; i >= 0; i--) if (All[i] != Mine && All[i].sides.Any(s => s.id != Me && Person(s.id) == null)) All[i].End(null, null);
        }

        static void Heard(byte from, string kind, string text, byte[] _)
        {
            if (kind != Envelope) return; JObject j; try { j = JObject.Parse(text); } catch (Exception) { return; }
            string a = (string)j["a"], name = _net.NameOf(from) ?? "Somebody"; bool toMe = j["to"] != null && (int)j["to"] == Me; var me = Media.Radio.LocalPlayer(); var t = All.FirstOrDefault(x => x.sides.Any(s => s.id == from));
            switch (a)
            {
                case "ask": if (!toMe) return; if (Mine != null) { Send(new JObject { ["a"] = "no", ["to"] = from, ["why"] = "they are trading with somebody" }); return; } _askedBy = from; _askedAt = Time.time; Say($"{name} would like to trade with you. {K("trade")} to agree."); Happened?.Invoke("asked", name, null); return;
                case "no": if (!toMe || _iAsked != from) return; _iAsked = 255; { string why = (string)j["why"]; Say($"{name} doesn't want to trade now{(string.IsNullOrEmpty(why) ? "" : ": " + why)}."); Happened?.Invoke("refused", name, why); } return;
                case "yes":
                {
                    if (!toMe || _iAsked != from || Mine != null || me == null) return; _iAsked = 255; var p = Person(from); if (p == null) return; Vector3 A = me.transform.position, B = p.transform.position, mid = (A + B) / 2; var d = B - A; d.y = 0; if (d.sqrMagnitude < 0.01f) d = me.transform.forward;
                    float y = Mathf.Min(A.y, B.y); if (Physics.Raycast(mid + Vector3.up * 1f, Vector3.down, out var g, 3f, ~0, QueryTriggerInteraction.Ignore)) y = g.point.y; mid.y = y; float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                    Send(new JObject { ["a"] = "open", ["b"] = from, ["x"] = mid.x, ["y"] = mid.y, ["z"] = mid.z, ["yaw"] = yaw }); Open(Me, from, mid, yaw); return;
                }
                case "open": Open(from, (byte)(int)j["b"], new Vector3((float)j["x"], (float)j["y"], (float)j["z"]), (float)j["yaw"]); return;
            }
            // (both were pressed, and I lifted mine or rolled the cloth up before I could hear of it: it was done, in their game already)
            if (a == "done" && t != Mine && _last != null && _last.sides[0].id == from && _last._pressed == (string)j["h"]) { var l = _last; _last = null; l.Finish(); return; }
            if (t == null) return; var side = t.sides[0].id == from ? t.sides[0] : t.sides[1]; bool mine = t == Mine;
            switch (a)
            {
                case "lay":
                    side.things = ((JArray)j["things"]).Select(x => (string)x).Where(x => !string.IsNullOrEmpty(x)).Take(Inventory.Most).ToList(); side.pence = Mathf.Max(0, (int)j["pence"]); side.rev = (int)j["rev"]; t.Broken(); t.cloth?.Refresh();
                    if (mine) { Inventory.Touch(); Happened?.Invoke("offer", name, List(side.things, side.pence)); } return;
                case "seal": side.seal = (string)j["h"]; t.cloth?.Refresh(); if (side.seal == t.Hash) t.cloth?.Stamp(t.sides[0] == side ? 0 : 1); else side.seal = null; if (mine) { Inventory.Touch(); if (side.seal != null) { if (t.My.seal == null) Say($"{name} has pressed their seal. Press yours if it's fair."); Happened?.Invoke("sealed", name, List(side.things, side.pence)); } t.TryFinish(); } return;
                case "lift": side.seal = null; t.cloth?.Refresh(); if (mine) { Inventory.Touch(); Happened?.Invoke("broken", name, null); } return;
                case "done": if (from != t.sides[0].id) return; if (mine) { if (t._pressed == (string)j["h"]) t.Finish(); } else { All.Remove(t); t.cloth?.Gather(); } return;
                case "stop": t.End(mine ? $"{name} rolled the cloth up: no trade" : null, name); return;
            }
        }
        static void Open(byte a, byte b, Vector3 at, float yaw)
        {
            foreach (var old in All.Where(x => x.sides.Any(s => s.id == a || s.id == b)).ToList()) old.End(null, null); string N(byte i) => i == Me ? _net.playerName : _net.NameOf(i) ?? "somebody";
            var t = new Trade { at = at, yaw = yaw }; t.sides[0] = new Side { id = a, name = N(a) }; t.sides[1] = new Side { id = b, name = N(b) }; All.Add(t); t.cloth = TradeCloth.Make(t);
            if (a != Me && b != Me) return; Mine = t; _last = null; _askedBy = 255; Debug.Log($"[Trade] with {t.Theirs.name}, at {at}"); Say($"The cloth is down. {K("inventory")} opens your inventory to lay things on your half; press your seal when it looks fair."); Happened?.Invoke("agreed", t.Theirs.name, null);
        }
    }
}
