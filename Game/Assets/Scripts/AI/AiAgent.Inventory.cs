using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Fly;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.AI
{
    /// <summary>What she has with her, and the comet gloves: putting things in her inventory, taking them out to hold, eat or
    /// wear, and gathering a ball of light to throw at somebody.</summary>
    public partial class AiAgent
    {
        static IEnumerable<JObject> BagTools() => new[]
        {
            Fn("put_away", "Put something in your inventory: what you are holding, or a thing near you that can be carried. It holds ten things, goes everywhere with you, and nobody sees it.", ("thing", "what, or empty for what you are holding")),
            Fn("take_from_inventory", "Take something out of your inventory.", ("thing", "which"), ("then", "'hold' it, 'eat' it, or 'wear' it")),
            Fn("wear_gloves", "Put on the comet gloves if a pair stands about, or take yours off. With them on you can gather a ball of light and throw it (throw_light).", ("which", "'on' or 'off'")),
            Fn("throw_light", "With the comet gloves on: gather a crackling ball of light between your hands and throw it at somebody. It knocks them off their feet, and a big one sends them flying far through the air, limp; nobody is hurt, and whoever can fly catches themselves and may throw one back. For play, with people who are playing. Then you rest ten seconds.", ("person", "at whom"), ("seconds", "how long to gather it: 1 is a marble that topples them, 5 is as wide as a car is long, 10 is as big as a block of flats and throws them across the city")),
            Fn("trade", "Trade with somebody: a cloth unrolls between you, each lays out what they would give from their inventory (and coins), and each presses a seal; with both pressed the things change hands. Any change lifts both seals. You may say no, ask for more, or stop: only trade what you would really part with, and look at what they offer before you seal.",
                ("action", "'ask' (who: the person), 'agree' or 'refuse' when you are asked, 'offer' (things and coins: all that you lay out now, instead of what was there), 'seal', 'lift' your seal, or 'stop'"), ("person", "for ask: who"), ("things", "for offer: names from your inventory, with commas"), ("coins", "for offer: how many coins, e.g. 2.50 (shown as ¢2.50)"), ("why", "for refuse: a few words, if you like")),
        };
        static readonly HashSet<string> BagToolNames = new HashSet<string> { "trade", "put_away", "take_from_inventory", "wear_gloves", "throw_light" };

        bool _orbHooked;
        void OrbHook()
        {
            if (_orbHooked) return; _orbHooked = true;
            Trade.Happened += (what, who, more) =>
            {
                if (this == null || _me == null) return; var t = Trade.Mine;
                switch (what)
                {
                    case "asked": Observe($"{who} would like to trade with you (trade: agree or refuse). In your inventory: {(Inventory.Count == 0 ? "nothing" : string.Join(", ", Inventory.All.Select(e => e.Name)))}", 3); break;
                    case "agreed": Observe($"the trading cloth is down between you and {who}: lay out what you would give (trade: offer), or see what they lay out", 3); break;
                    case "refused": Observe($"{who} doesn't want to trade now{(string.IsNullOrEmpty(more) ? "" : ": " + more)}", 2); break;
                    case "offer": Observe($"{who} has laid out: {more}. You have laid out: {(t != null ? Trade.List(t.My.things, t.My.pence) : "nothing")}. If that is fair to you, trade: seal; otherwise say what you would want", 3); break;
                    case "sealed": if (t != null && t.My.seal == null) Observe($"{who} pressed their seal: they give {more}, for your {Trade.List(t.My.things, t.My.pence)}. trade: seal if you want it, or say no", 3); break;
                    case "done": Observe($"the trade with {who} is done: {more}", 3); break;
                    case "stopped": if (who != null) Observe(more, 2); break;
                }
            };
            Orb.Hit += (by, across, who) =>
            {
                if (this == null || _me == null) return;
                Observe($"{who} hit you with a crackling ball of light {(across < 1f ? "no bigger than a melon" : $"{across:0} meters across")}, and you {(across < 1.5f ? "were knocked off your feet" : "went flying through the air")}. It tingles; you aren't hurt.{(_me.Gloved != null ? " You have comet gloves on too: you could throw one back (throw_light)." : "")}", 3);
            };
        }

        string BagWords()
        {
            OrbHook(); var sb = new StringBuilder(); var all = Inventory.All;
            if (all.Count > 0) sb.Append($" In your inventory ({all.Count} of {Inventory.Most}): {string.Join(", ", all.Select(e => e.Name))}.");
            if (_me.Gloved != null) sb.Append(" You have the comet gloves on: throw_light gathers a ball of light and throws it at somebody.");
            if (Trade.AskedBy != null) sb.Append($" {Trade.AskedBy} has asked to trade with you and waits for your answer.");
            if (Trade.Mine is Trade t) sb.Append($" You are trading with {t.Theirs.name}, the cloth on the ground between you. You have laid out {Trade.List(t.My.things, t.My.pence)}{(t.My.seal != null ? " and pressed your seal" : "")}; they have laid out {Trade.List(t.Theirs.things, t.Theirs.pence)}{(t.Theirs.seal != null ? " and pressed their seal" : "")}. Stay by it.");
            return sb.ToString();
        }

        async Task<string> DoTrade(JObject a)
        {
            string Arg(string k) => ((string)a[k] ?? "").Trim(); string act = Arg("action").ToLowerInvariant(); var t = Trade.Mine;
            if (act.Contains("refuse") || act == "no") return Trade.Refuse(Arg("why"));
            if (act.Contains("agree") || act == "yes" || act == "accept") return Trade.Agree();
            if (act.Contains("ask"))
            {
                string want = Arg("person").ToLowerInvariant(); var p = People().Where(x => want.Length > 0 && (x.name.ToLowerInvariant().Contains(want) || want.Contains(x.name.ToLowerInvariant()))).OrderBy(x => x.dist).FirstOrDefault(); if (p == null) return $"{(want.Length > 0 ? Arg("person") : "nobody")} isn't here";
                if (Trade.AskedBy == p.name) return Trade.Agree(); if (p.dist > 2.6f) { var went = await WalkTo(p, 1.8f); if (!went.StartsWith("you are")) return went; } var rp = p.transform != null ? p.transform.GetComponent<RemotePlayer>() : null; return rp == null ? $"you can't trade with {p.name}: they deal only in the store" : Trade.Ask(rp.id);
            }
            if (t == null) return "you aren't trading with anybody (trade: ask)"; _lookPoint = t.at;
            if (act.Contains("stop")) { Trade.Stop("you rolled the cloth up"); return "you rolled the cloth up: no trade, and everybody keeps their own things"; }
            if (act.Contains("lift")) { if (t.My.seal == null) return "your seal isn't pressed"; Trade.Press(); return "you lifted your seal"; }
            if (act.Contains("seal")) { if (t.My.seal != null) return "you have pressed it already; it waits for theirs"; string deal = $"you give {Trade.List(t.My.things, t.My.pence)} and get {Trade.List(t.Theirs.things, t.Theirs.pence)}", no = Trade.Press(); return no ?? (Trade.Mine == null ? $"both seals are pressed and it is done: {deal}" : $"you pressed your seal: {deal}, when {t.Theirs.name} presses theirs"); }
            if (act.Contains("offer") || act.Contains("lay"))
            {
                while (t.My.things.Count > 0) Trade.TakeBack(0); var not = new List<string>(); foreach (var want in Arg("things").Split(',').Select(x => x.Trim()).Where(x => x.Length > 0)) { var all = Inventory.All; string w = want.ToLowerInvariant(); int i = all.FindIndex(e => e.Name.ToLowerInvariant() == w); if (i < 0 || Inventory.OnCloth(i)) i = Enumerable.Range(0, all.Count).Where(k => !Inventory.OnCloth(k) && (all[k].Name.ToLowerInvariant().Contains(w) || w.Contains(all[k].Name.ToLowerInvariant()))).DefaultIfEmpty(-1).First(); string no = i < 0 ? "it isn't in your inventory" : Trade.Lay(i); if (no != null) not.Add($"{want} ({no})"); }
                float.TryParse(Arg("coins").Replace("¢", "").Replace("£", "").Replace("$", ""), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float pounds); string money = Trade.Coins(Mathf.RoundToInt(pounds * 100)); if (money != null) not.Add(money); _lookAt = null;
                return $"you have laid out {Trade.List(t.My.things, t.My.pence)}; {t.Theirs.name} has laid out {Trade.List(t.Theirs.things, t.Theirs.pence)}{(not.Count > 0 ? ". Not laid: " + string.Join("; ", not) : "")}. Press your seal (trade: seal) when it is fair to you";
            }
            return "ask, agree, refuse, offer, seal, lift or stop";
        }

        int InBag(string want)
        {
            var all = Inventory.All; want = (want ?? "").Trim().ToLowerInvariant(); if (want.StartsWith("the ")) want = want.Substring(4); if (want == "") return all.Count == 1 ? 0 : -1;
            int i = all.FindIndex(e => e.Name.ToLowerInvariant() == want); return i >= 0 ? i : all.FindIndex(e => e.Name.ToLowerInvariant().Contains(want) || want.Contains(e.Name.ToLowerInvariant()));
        }

        async Task<string> DoBag(string name, JObject a)
        {
            string Arg(string k) => ((string)a[k] ?? "").Trim(); var hands = Hands.Instance;
            if (name == "trade") return await DoTrade(a);
            if (name == "put_away")
            {
                if (hands == null) return "your hands aren't working"; string want = Arg("thing");
                if (hands.Held == null || want.Length > 0 && !Nice(hands.HeldLabel).ToLowerInvariant().Contains(want.ToLowerInvariant()) && !want.ToLowerInvariant().Contains(Nice(hands.HeldLabel).ToLowerInvariant()))
                {
                    if (want.Length == 0) return "you aren't holding anything: say what to put away"; if (hands.Held != null) return $"you are holding the {Nice(hands.HeldLabel)}: put that away or down first";
                    if (Inventory.Full) return "your inventory is full"; string got = await Do("pick_up", new JObject { ["thing"] = want }); if (hands.Held == null) return got;
                }
                var p = hands.Held; string what = Inventory.NameOf(p.catalogueId, p.label), no = Inventory.PutIn(p); _myPlacedAt = Time.time;
                return no == null ? $"the {what} is in your inventory now ({Inventory.Count} of {Inventory.Most})" : no;
            }
            if (name == "take_from_inventory")
            {
                int i = InBag(Arg("thing")); var all = Inventory.All; if (i < 0) return all.Count == 0 ? "your inventory is empty" : $"that isn't in it; there is: {string.Join(", ", all.Select(e => e.Name))}";
                string what = all[i].Name, then = Arg("then").ToLowerInvariant(); if (_me.Seated) _me.StandUp();
                if (then.Contains("wear") || then.Contains("put on")) { string no = Inventory.Wear(i, _me); return no == null ? $"you have the {what} on" : no; }
                if (hands != null && hands.Held != null) return $"your hands are full: you are holding the {Nice(hands.HeldLabel)}";
                _myPlacedAt = Time.time; var p = Inventory.TakeOut(i, _me); if (p == null) return $"the {what} can't be taken out here"; _myPlacedAt = Time.time; await Wait(0.3f);
                var done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously); StartCoroutine(hands.AiGrab(p, ok => done.TrySetResult(ok))); bool held = await done.Task;
                if (then.Contains("eat")) { if (!Inventory.Edible(all[i].id)) return $"you took the {what} out, but it can't be eaten as it is"; return await Eat(Nice(p != null ? p.label : what)); }
                return held ? $"you are holding the {what}" : $"you took the {what} out; it is on the ground in front of you";
            }
            if (name == "wear_gloves")
            {
                if (Arg("which").ToLowerInvariant().Contains("off")) { if (_me.Gloved == null) return "you have no gloves on"; _me.GlovesOff(); return "you took the comet gloves off; they lie in front of you"; }
                if (_me.Gloved != null) return "you have them on already"; int i = InBag(Gloves.Name); if (i >= 0) return Inventory.Wear(i, _me) ?? "you have the comet gloves on: throw_light";
                var me = _me.transform.position; var g = Gloves.All.Where(x => x != null && x.placed != null && !x.Taken && !_net.HeldByOther(x.placed.key)).OrderBy(x => (x.transform.position - me).sqrMagnitude).FirstOrDefault();
                if (g == null) return "there are no comet gloves about that nobody is wearing (the home store on the phone sells them)";
                var tg = new Target { name = "the comet gloves", kind = "thing", transform = g.transform, point = g.transform.position, placed = g.placed, col = g.GetComponentInChildren<Collider>() };
                if (Vector3.Distance(Flat(tg.point), Flat(me)) > 1.6f) { var went = await WalkTo(tg, 1.1f); if (!went.StartsWith("you are")) return went; }
                if (g.Taken) return "someone put them on before you"; if (_me.Seated) _me.StandUp(); _me.GlovesOn(g);
                return _me.Gloved == g ? "you have the comet gloves on (nobody can see them): throw_light gathers a ball of light and throws it" : "you couldn't put them on";
            }
            // throw_light
            if (_me.Gloved == null) return "you need the comet gloves on for that (wear_gloves)"; if (_me.OrbRest > 0f) return $"the gloves need {Mathf.CeilToInt(_me.OrbRest)} more seconds first";
            string at = Arg("person").ToLowerInvariant(); var who = People().Where(p => at.Length == 0 || p.name.ToLowerInvariant().Contains(at) || at.Contains(p.name.ToLowerInvariant())).OrderBy(p => p.dist).FirstOrDefault(); if (who == null || who.transform == null) return $"{(at.Length > 0 ? Arg("person") : "nobody")} isn't here";
            float.TryParse(Arg("seconds"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float secs); secs = Mathf.Clamp(secs <= 0 ? 3f : secs, 0.5f, Orb.Longest);
            if (hands != null && hands.Held != null) return $"you need both hands free: you are holding the {Nice(hands.HeldLabel)}"; if (_me.Seated) _me.StandUp(); if (_me.OnRide) return "not while you are riding"; if (_me.Hugging != null) _me.StopHugging();
            bool sees = !Physics.Linecast(_me.EyePoint, who.transform.position + Vector3.up * 1.2f, out var between, ~0, QueryTriggerInteraction.Ignore) || between.collider is CharacterController || between.collider.GetComponentInParent<RemotePlayer>() != null;
            if (!sees && !(Ride.Outside(_me.transform.position) && Ride.Outside(who.transform.position))) return $"there is a wall between you and {who.name}";
            Vector3 last = who.transform.position, v = Vector3.zero; float t0 = Time.time, lastT = Time.time; _me.aiCharge = true;
            try
            {
                while (Time.time - t0 < secs + 0.1f)
                {
                    await Task.Delay(60); if (this == null || _me == null) return "stopped"; if (who.transform == null) return "they have gone";
                    if (Time.time - t0 > 0.4f && _me.Charge <= 0f) return "the light went out: something put you off";
                    var now = who.transform.position; float dt = Time.time - lastT; if (dt > 0.15f) { v = Vector3.Lerp(v, (now - last) / dt, 0.6f); last = now; lastT = Time.time; }
                    var d = now - _me.transform.position; _yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; _lookAt = who.transform;
                    // where they will be when it gets there
                    float far = (now - Orb.Centre(_me.transform, _me.Size, _me.eyeHeight, Orb.Across(_me.Charge, true) / 2)).magnitude; _me.aiOrbAt = now + Vector3.up * 1.0f + Vector3.ClampMagnitude(v, 50f) * (far / Orb.Speed);
                }
            }
            finally { if (_me != null) _me.aiCharge = false; }
            float wide = Orb.Across(_me.Charge, Ride.Outside(_me.transform.position)); float told = Time.time; await Task.Delay(2500);
            return Orb.ToldAt > told - 0.5f ? $"you threw a ball of light {wide:0.0} meters across at {who.name}, and it hit: {Orb.LastTold} went flying" : $"you threw a ball of light {wide:0.0} meters across at {who.name}; it missed";
        }
    }
}
