using System;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Together.Net;
using UnityEngine;

namespace Together.Love
{
    /// <summary>What the phone's Hearts page is shown, and what its buttons do (Phone/PhoneBridge.cs asks here).</summary>
    public static class HeartsPhone
    {
        public static JObject State()
        {
            string me = Hearts.Me; var c = Hearts.Mine; var people = Hearts.People;
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            JObject couple = null;
            if (c != null)
            {
                string o = c.Other(me); bool first = Hearts.Same(c.a, me);
                couple = new JObject
                {
                    ["with"] = o, ["state"] = c.state, ["since"] = c.since, ["call"] = c.Call(me), ["theirCall"] = c.Call(o),
                    ["money"] = first ? c.moneyA : c.moneyB, ["theirMoney"] = first ? c.moneyB : c.moneyA, ["shared"] = c.Money,
                    ["home"] = first ? c.homeA : c.homeB, ["theirHome"] = first ? c.homeB : c.homeA, ["together"] = c.Home,
                    ["wedding"] = c.wedding.set ? new JObject { ["place"] = c.wedding.place, ["seconds"] = c.wedding.at - now, ["officiant"] = c.wedding.officiant, ["guests"] = new JArray(c.wedding.guests) } : null,
                };
            }
            bool free = c == null;
            // the socks: what I wear (the other one's color, with my own as its second), and what I chose
            var worn = Socks.Of(me);
            var socks = new JObject { ["count"] = worn.count, ["pattern"] = worn.count > 0 ? worn.pattern : SockLook.First, ["mine"] = Hearts.ColorOf(me), ["theirs"] = worn.count > 0 ? worn.main : null, ["with"] = worn.with, ["words"] = Socks.Words(me), ["theirWords"] = worn.count > 0 ? Socks.Words(worn.with) : null, ["legs"] = worn.over ? "over" : "in" };
            string askedBy = Hearts.AskedBy;
            return new JObject
            {
                ["socks"] = socks, ["patterns"] = new JArray(SockLook.Patterns.Select(p => new JObject { ["id"] = p.id, ["name"] = p.name })),
                ["askedWith"] = askedBy != null ? Hearts.AskingWith(askedBy) : null,
                ["me"] = me, ["couple"] = couple, ["askedBy"] = askedBy, ["closeEnough"] = Hearts.CloseEnough,
                ["people"] = new JArray(people.Select(k =>
                {
                    var theirs = Hearts.Of(k.name);
                    string why = !free ? null : theirs != null ? (theirs.Married ? "Married to " : "Engaged to ") + theirs.Other(k.name) : !k.here ? "Not here just now" : k.kind != "player" && k.close < Hearts.CloseEnough ? $"Can be asked once you are close ({Hearts.CloseEnough:0}%)" : null;
                    return new JObject { ["name"] = k.name, ["close"] = Mathf.RoundToInt(k.close), ["tier"] = Hearts.Tier(k.close), ["kind"] = k.kind, ["here"] = k.here, ["can"] = free && why == null, ["why"] = why };
                })),
                ["others"] = new JArray(Hearts.Couples.Where(x => !x.Has(me)).Select(x => new JObject { ["a"] = x.a, ["b"] = x.b, ["state"] = x.state })),
                ["rite"] = Wedding.Going ? new JObject { ["a"] = Wedding.GoingA, ["b"] = Wedding.GoingB, ["asking"] = Wedding.Asking, ["me"] = Wedding.AskedOfMe } : null,
                ["places"] = new JArray(UI.MapMarks.Spots.Where(s => !s.small).Select(s => s.name).Distinct().Take(40)),
                ["story"] = Lore.Story,
            };
        }

        /// <summary>A button on the page. What to tell them (null: nothing).</summary>
        public static Task<string> Do(JObject a)
        {
            string what = (string)a["a"] ?? "";
            if (what == "ido")
            {
                bool yes = (bool?)a["yes"] ?? true;
                // said for everyone to hear, as if typed; and told to the host's game outright, in case nobody can hear me
                var net = NetGame.Instance;
                if (yes && net != null && Wedding.AskedOfMe) try { net.SpeakAloud("I do.", 0); } catch (Exception) { }
                return Hearts.Request(new JObject { ["a"] = "ido", ["yes"] = yes }).ContinueWith(t => yes ? null : t.Result);
            }
            return Hearts.Request(a);
        }
    }
}
