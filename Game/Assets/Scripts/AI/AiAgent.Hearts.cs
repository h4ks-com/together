using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Together.Love;
using UnityEngine;

namespace Together.AI
{
    /// <summary>A companion's heart (Love/Hearts.cs): she knows how close she is to the people about her, is told when
    /// somebody asks her to marry them and answers for herself, may ask somebody herself, is told of weddings (her own
    /// and ones she is asked to), says the officiant's words when she is asked to, and gives her own "I do".</summary>
    public partial class AiAgent
    {
        static IEnumerable<JObject> HeartTools() => new[]
        {
            Fn("marriage", "Matters of the heart. Two who are close may marry: one asks the other, face to face; a yes makes them engaged, and a wedding (set from a phone: a place, a time, someone to say the words) makes them married. It is always your own choice: say yes only if you truly want to be married to them, and it is fine to say no kindly. One at a time.",
                ("action", "'yes' or 'no' when somebody has asked you; 'ask' to ask somebody yourself (rare and serious: only someone you are close to and want beside you for good); 'i_do' or 'i_cannot' when you are asked at your own wedding; 'end' to call off your engagement or end your marriage (only for a grave reason)"),
                ("person", "for ask: who (otherwise leave empty)"), ("words", "what you say aloud as you do it, one or two short sentences (may be empty)"),
                ("color", "for ask or yes: the color of the sock you give, as a plain word such as green, pink or navy (leave empty to keep the color you have)")),
        };
        static readonly HashSet<string> HeartToolNames = new HashSet<string> { "marriage" };

        bool _heartHooked;
        void HeartHook()
        {
            if (_heartHooked) return; _heartHooked = true;
            Hearts.Happened += (what, who, more, said) =>
            {
                if (this == null || _me == null) return;
                var c = Hearts.Mine;
                switch (what)
                {
                    case "asked": Observe($"{who} has gone down on one knee in front of you{(Hearts.AskingWith(who) != null ? $", holding out a {SockLook.Word(Hearts.AskingWith(who))} sock," : "")} and asked you to marry them. You two are {Hearts.Tier(Hearts.Close(Name, who))}. It is yours alone to decide (marriage: yes or no)", 3); break;
                    case "refused": Observe($"{who} said no to marrying you{(string.IsNullOrEmpty(more) ? "" : ": \"" + more + "\"")}", 3); break;
                    case "engaged": Observe($"you and {who} are engaged to be married{(string.IsNullOrEmpty(more) ? "" : " (they said: \"" + more + "\")")}. {(Hearts.KindSeen(who) == "player" ? who + " sets the place and the time of the wedding, from their phone" : "The wedding is being set for you both: you will be told where and when")}. You each wear one wedding sock now, in the other's color", 3); break;
                    case "married": Observe($"you and {who} are married now: the wedding socks are on your feet, a matched pair", 3); break;
                    case "off": Observe($"{who} has called off your engagement{(string.IsNullOrEmpty(more) ? "" : ": \"" + more + "\"")}", 3); break;
                    case "divorced": Observe($"{who} has ended your marriage{(string.IsNullOrEmpty(more) ? "" : ": \"" + more + "\"")}", 3); break;
                    case "wedding": Observe(c != null && c.wedding.set ? $"your wedding with {who} is set: {c.wedding.place}, {Wedding.When(c)}. Be there together with {who} when it is time (follow them, or walk there)" : said ?? "your wedding is set", 3); break;
                    case "invited": Observe(said ?? $"you are invited to the wedding of {who} and {more}", 2); break;
                    case "read": Observe($"you are saying the words at the wedding. Say this aloud now, just as it is written: \"{more}\"", 3); break;
                    case "vow": Observe($"at your wedding you are asked: \"{more}\" Everyone is waiting for your answer (marriage: i_do, or i_cannot)", 3); break;
                    case "news": { var p = (more ?? "").Split('|'); if (p.Length == 2) Observe($"{who} and {p[0]} are {(p[1] == "married" ? "married now" : "engaged to be married")}", 2); break; }
                    case "home": Observe(more == "on" ? $"you and {who} live together now: your homes are each other's" : $"you and {who} live apart again", 2); break;
                    case "card": if (!string.IsNullOrEmpty(said)) Observe($"read out at the wedding: \"{said}\"", 1); break;
                    default: if (!string.IsNullOrEmpty(said)) Observe(said, 2); break;
                }
            };
        }

        string HeartWords()
        {
            HeartHook();
            var sb = new StringBuilder(); var c = Hearts.Mine; bool custom = false;
            if (c != null)
            {
                string other = c.Other(Name); custom = true;
                if (c.Married) sb.Append($" You are married to {other} (since {c.since}): you are their {c.Call(Name)}, they are your {c.Call(other)}. You love them, and it shows in small ways: you are glad to see them, you ask after their day, you remember what matters to them.{(c.Home ? $" You live together: {other}'s room is yours too now, and you come and go there as in your own (being asked in no longer applies between you two); you may sleep there." : "")}{(c.Money ? " You share your money: one account between you." : "")}{Socks.ForMind(Name)}");
                else sb.Append($" You are engaged to be married to {other} (since {c.since}). " + (c.wedding.set ? $"The wedding is {Wedding.When(c)}: {c.wedding.place}." : "The wedding isn't set yet.") + Socks.ForMind(Name).TrimEnd());
            }
            var near = Hearts.People.Where(k => k.here && (c == null || !c.Has(k.name)) && k.close >= 1f).Take(6).ToList();
            if (near.Count > 0) sb.Append(" How close you are: " + string.Join("; ", near.Select(k => $"{k.name}, {Hearts.Tier(k.close)}")) + ".");
            if (Hearts.AskedBy != null) { custom = true; sb.Append($" {Hearts.AskedBy} has asked you to marry them and waits for your answer (marriage: yes or no). Say yes only if you truly want to."); }
            if (Wedding.AskedOfMe) sb.Append(" At your wedding you have just been asked, and everyone is waiting: answer now (marriage: i_do, or i_cannot).");
            if (custom) sb.Append(" " + Lore.ForMinds);
            return sb.ToString();
        }

        async Task<string> DoHearts(string name, JObject a)
        {
            string Arg(string k) => ((string)a[k] ?? "").Trim();
            string act = Arg("action").ToLowerInvariant().Replace(' ', '_').Replace("'", ""), words = Arg("words");
            if (act == "yes" || act == "no" || act == "agree" || act == "refuse")
            {
                bool yes = act == "yes" || act == "agree";
                if (Hearts.AskedBy == null) return "nobody has asked you to marry them";
                if (words.Length > 0) SayTool(words);
                var answer = new JObject { ["a"] = yes ? "yes" : "no", ["words"] = words };
                if (yes && SockLook.Tidy(Arg("color")) != null) answer["color"] = SockLook.Tidy(Arg("color"));
                return Lower(await Hearts.Request(answer));
            }
            if (act.StartsWith("i_do") || act == "ido" || act.StartsWith("i_can") || act == "i_cant")
            {
                bool yes = act.StartsWith("i_do") || act == "ido";
                if (!Wedding.AskedOfMe) return "nobody is asking you that just now";
                SayTool(yes ? (words.Length > 0 && words.ToLowerInvariant().Contains("i do") ? words : "I do.") : (words.Length > 0 ? words : "I can't. I'm sorry."));
                return Lower(await Hearts.Request(new JObject { ["a"] = "ido", ["yes"] = yes }));
            }
            if (act == "ask" || act == "propose")
            {
                string want = Arg("person").ToLowerInvariant();
                var p = People().Where(x => want.Length > 0 && (x.name.ToLowerInvariant().Contains(want) || want.Contains(x.name.ToLowerInvariant()))).OrderBy(x => x.dist).FirstOrDefault();
                if (p == null) return $"{(want.Length > 0 ? Arg("person") : "nobody")} isn't here";
                if (Hearts.Mine != null) return $"you are {(Hearts.Mine.Married ? "married" : "engaged")} to {Hearts.Mine.Other(Name)}: one at a time";
                if (Hearts.Close(Name, p.name) < Hearts.CloseEnough && !Hearts.Same(Hearts.AskedBy, p.name)) return $"it is too soon: you and {p.name} are {Hearts.Tier(Hearts.Close(Name, p.name))}. Spend more time together first";
                if (p.dist > 2.6f) { var went = await WalkTo(p, 1.8f); if (!went.StartsWith("you are")) return went; }
                try { _net.Emote("kneel"); } catch (Exception) { }
                if (words.Length > 0) SayTool(words);
                var ask = new JObject { ["a"] = "ask", ["to"] = p.name };
                if (SockLook.Tidy(Arg("color")) != null) ask["color"] = SockLook.Tidy(Arg("color"));
                return Lower(await Hearts.Request(ask));
            }
            if (act == "end" || act == "divorce" || act == "call_off")
            {
                if (Hearts.Mine == null) return "you aren't engaged or married";
                if (words.Length > 0) SayTool(words);
                return Lower(await Hearts.Request(new JObject { ["a"] = "end", ["why"] = words }));
            }
            return "marriage: yes, no, ask, i_do, i_cannot or end";
        }
        static string Lower(string s) => string.IsNullOrEmpty(s) ? "done" : char.ToLowerInvariant(s[0]) + s.Substring(1).TrimEnd('.');

        /// <summary>In the wedding, kneeling to put the sock on and getting up again: she turns to a place and looks at it
        /// (the other's foot, then their face), until something else has her eye.</summary>
        public void RiteLook(Vector3 at) { _lookAt = null; _lookPoint = at; }
    }
}
