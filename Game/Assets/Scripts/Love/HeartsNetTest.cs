using System;
using System.Collections;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Cooking;
using Together.Net;
using UnityEngine;

namespace Together.Love
{
    /// <summary>-tg-heartsnet: hearts between two games. The host (a person) and a companion in a game of her own
    /// (-tg-ai-heartsprobe, AiAgent.HeartsProbe.cs): she is asked across the network and answers with her own tool,
    /// they are married in a ceremony where she gives her own "I do", the money is shared and she sees it, she ends
    /// it, and she asks in her turn and is told no. Silent, nothing of hers read or saved.</summary>
    public class HeartsNetTest : MonoBehaviour
    {
        public static bool On => Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-heartsnet") >= 0;
        int _bad;
        void Say(bool ok, string s) { if (!ok) _bad++; Debug.Log($"[HeartsNet] host {(ok ? "ok" : "WRONG")}: {s}"); }
        static IEnumerator Until(Func<bool> so, float limit) { float b = Time.realtimeSinceStartup; while (!so() && Time.realtimeSinceStartup - b < limit) yield return null; }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; NetGame.AutoWalkPaused = true; Hearts.TestWipe(); Wedding.Hurry = 4f;
            Hearts.TestCompanions.Add("Bee");      // (a companion started by hand is in nobody's book as one)
            yield return Until(() => NetGame.Instance != null && NetGame.Instance.InRoom && Media.Radio.LocalPlayer() != null, 120f);
            var net = NetGame.Instance; var me = Media.Radio.LocalPlayer();
            if (net == null || me == null) { Debug.Log("[HeartsNet] done: no room"); yield break; }
            string heard = ""; net.EnvelopeReceived += (f, k, t, _) => { if (k == "heartstest") heard += t + " "; };
            string news = ""; Hearts.Happened += (what, who, more, said) => news += what + ":" + who + " ";
            yield return Until(() => heard.Contains("ready") && net.Others.Any(), 240f);
            string ann = net.playerName, bee = net.Others.FirstOrDefault(o => o != null)?.playerName;
            Say(bee != null && heard.Contains("ready"), $"the companion is here, in a game of her own ({bee}; the book has her as a {(bee != null ? Hearts.Kind(bee) : "?")})");
            if (bee == null) { Debug.Log($"[HeartsNet] done: {_bad + 1} wrong"); yield break; }
            yield return new WaitForSeconds(2f);
            // (face to face: I go to where she really is; her own game keeps her on floor it knows)
            void GoToHer() { var o = net.Others.FirstOrDefault(x => x != null && x.playerName == bee); if (o != null) me.Warp(o.transform.position + Vector3.right * 0.8f); }
            GoToHer();
            yield return new WaitForSeconds(1f);
            Say(Hearts.At(bee).HasValue && Vector3.Distance(Hearts.At(bee).Value, me.transform.position) < 3f, $"I stand by her ({(Hearts.At(bee).HasValue ? Vector3.Distance(Hearts.At(bee).Value, me.transform.position) : -1f):0.0} m)");

            // ---- asked across the network; her own tool answers
            bool companion = Hearts.Kind(bee) == "companion";
            string said = "";
            if (companion) { said = Hearts.Do(ann, new JObject { ["a"] = "ask", ["to"] = bee }); Say(said.StartsWith("It is too soon"), $"asked at once, a companion who hardly knows me: \"{said}\""); }
            Hearts.SetClose(ann, bee, 72f); Hearts.Share();
            yield return new WaitForSeconds(1.5f);
            said = Hearts.Do(ann, new JObject { ["a"] = "ask", ["to"] = bee });
            Say(said.StartsWith("You asked"), $"asked once close: \"{said}\"");
            yield return Until(() => Hearts.Mine != null, 40f);
            var c = Hearts.Mine;
            Say(c != null && c.Other(ann) == bee && !c.Married && news.Contains("engaged:" + bee), $"she said yes from her own game, and the two are engaged (heard here: {news.Trim()})");
            if (c == null) { Debug.Log($"[HeartsNet] done: {_bad + 1} wrong"); yield break; }

            // ---- the wedding: read from the card; she gives her own "I do"
            GoToHer();
            yield return new WaitForSeconds(0.5f);
            var plan = HeartsPhone.Do(new JObject { ["a"] = "plan", ["place"] = "here", ["minutes"] = 1 });
            yield return Until(() => plan.IsCompleted, 5f);
            Say(c.wedding.set, $"the wedding is set: \"{(plan.IsCompleted ? plan.Result : "no answer")}\"");
            yield return new WaitForSeconds(2f);
            Wedding.TestSoon(c, 2);
            yield return Until(() => Wedding.AskedOfMe, 60f);
            Say(Wedding.AskedOfMe, "it begins, and I am asked");
            yield return new WaitForSeconds(0.8f);
            HeartsPhone.Do(new JObject { ["a"] = "ido", ["yes"] = true });
            yield return Until(() => Wedding.Asking == bee, 20f);
            Say(Wedding.Asking == bee, "my \"I do\" from the phone; now she is asked");
            yield return Until(() => Hearts.Mine != null && Hearts.Mine.Married, 60f);
            c = Hearts.Mine;
            Say(c != null && c.Married, "she gave her own \"I do\" from her own game: married");
            if (c == null || !c.Married) { Debug.Log($"[HeartsNet] done: {_bad + 1} wrong"); yield break; }

            // ---- what the other game sees: "married to" under the names, the street's people on the map, a waypoint I share
            {
                var other = net.Others.FirstOrDefault(o => o != null && o.playerName == bee);
                bool Label() => other != null && other.GetComponentsInChildren<TextMesh>(true).Any(t => t.text != null && t.text.Contains("married to " + ann));
                yield return Until(Label, 10f);
                Say(Label(), "under her name, in my game: married to me");
                UI.MapMarks.Gather(); int people = UI.MapMarks.Seen.Count(d => d.shape == "diamond");
                bool herDot = UI.MapMarks.Seen.Any(d => d.name == bee);
                var wp = UI.Waypoints.OnSpot(me.transform.position + new Vector3(6f, 0, 0), "the test spot", false);
                bool shared = UI.Waypoints.Share(wp);
                net.SendEnvelope(NetGame.Everyone, "heartstest", "sees " + people);
                yield return Until(() => heard.Contains("saw"), 40f);
                Say(herDot && shared && heard.Contains("sawall"), $"she is on my map, with the street's {people} people; and her game sees what mine does: \"married to\" under my name, the same people on the map, me on it, and the waypoint I shared{(heard.Contains("sawall") ? "" : " (not all of it: see her side)")}");
                UI.Waypoints.Remove(wp, null);
            }

            // ---- shared money, seen from both games
            double a0 = Wallet.Has(ann), b0 = Wallet.Has(bee);
            said = Hearts.Do(ann, new JObject { ["a"] = "money", ["on"] = true });
            if (!c.Money) said = Hearts.Do(bee, new JObject { ["a"] = "money", ["on"] = true });
            Say(c.Money && Math.Abs(Wallet.Has(bee) - (a0 + b0)) < 0.001, $"one account: {Food.Money(a0)} + {Food.Money(b0)} = {Food.Money(Wallet.Has(bee))} (\"{said}\")");
            net.SendEnvelope(NetGame.Everyone, "heartstest", "money " + (a0 + b0).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
            yield return Until(() => heard.Contains("sawmoney"), 30f);
            Say(heard.Contains("sawmoney"), "and her own game shows her the one account");

            // ---- she ends it
            net.SendEnvelope(NetGame.Everyone, "heartstest", "end");
            yield return Until(() => Hearts.Mine == null, 40f);
            Say(Hearts.Mine == null && news.Contains("divorced:" + bee) && Math.Abs(Wallet.Has(ann) + Wallet.Has(bee) - (a0 + b0)) < 0.001 && Math.Abs(Wallet.Has(ann) - Wallet.Has(bee)) < 0.011, $"she ended it from her own game: no longer married, the money split ({Food.Money(Wallet.Has(ann))} and {Food.Money(Wallet.Has(bee))})");

            // ---- she asks; told no
            Hearts.SetClose(ann, bee, 72f); Hearts.Share();
            yield return new WaitForSeconds(1.5f);
            net.SendEnvelope(NetGame.Everyone, "heartstest", "ask");
            yield return Until(() => Hearts.AskedBy == bee, 40f);
            Say(Hearts.AskedBy == bee && news.Contains("asked:" + bee), "she asks me in her turn, and I am told");
            said = Hearts.Do(ann, new JObject { ["a"] = "no", ["words"] = "not today" });
            yield return Until(() => heard.Contains("refused"), 30f);
            Say(heard.Contains("refused") && Hearts.Mine == null, $"my no reaches her (\"{said}\")");
            yield return new WaitForSeconds(2f);
            Debug.Log($"[HeartsNet] done: {(_bad == 0 ? "everything right" : _bad + " wrong")}");
        }
    }
}
