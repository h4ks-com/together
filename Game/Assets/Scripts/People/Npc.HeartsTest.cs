using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Cooking;
using Together.Love;
using Together.Net;
using UnityEngine;

namespace Together.Build
{
    public partial class Npc
    {
        // ------------------------------------------------------------------ test (-tg-heartstest: closeness, asking, the wedding, being married)

        /// <summary>Hearts from end to end with nobody at the keys: two grow closer by being near, talking, a hug and a
        /// gift, each up to its day's most; a player is asked and says no, then yes; one at a time; a wedding is set,
        /// the shopkeeper walks to it and says the words, both say "I do" and are married; money is shared and split
        /// again; the marriage is ended; one of the street's people can't be asked until the two are close, answers
        /// with their own mind, or with their heart when they have none; and is married in a ceremony read from the card.</summary>
        static IEnumerator HeartsTest()
        {
            int wrong = 0;
            void Check(bool ok, string what) { if (!ok) wrong++; Debug.Log($"[HeartsTest] {(ok ? "ok" : "WRONG")}: {what}"); }
            IEnumerator Until(Func<bool> ok, float seconds) { float end = Time.realtimeSinceStartup + seconds; while (!ok() && Time.realtimeSinceStartup < end) yield return null; }
            string Arg(string flag) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, flag); return i >= 0 && i + 1 < a.Length ? a[i + 1] : ""; }
            void Done() => Debug.Log($"[HeartsTest] done: {wrong} wrong");

            HouseLayout.SaveEnabled = false; NetGame.AutoWalkPaused = true;
            NpcClock.Test = 10 * 60;
            Hearts.TestWipe(); Wedding.Hurry = 5f;
            Hearts.TestNoBig = true;      // (here they keep their own house and it is mine too; moving into the big house is test_bighome.sh)
            var robin = Keeper;
            yield return Until(() => (robin = Keeper) != null && robin.Present && robin._body != null && MapReady && Media.Radio.LocalPlayer() != null, 150f);
            var me = Media.Radio.LocalPlayer(); var net = NetGame.Instance;
            Check(robin != null && me != null && net != null, "the street, its shopkeeper and the player are there");
            if (robin == null || me == null || net == null) { Done(); yield break; }
            string ann = net.playerName;
            var beeBody = net.TestPerson("Bee"); string bee = "Bee";
            Vector3 Beside(Vector3 p, float d) => p + new Vector3(d, 0, 0);

            // ---- closer by being together
            beeBody.transform.position = Beside(me.transform.position, 1.5f);
            float t0 = Hearts.Close(ann, bee);
            yield return new WaitForSeconds(13f);
            float t1 = Hearts.Close(ann, bee);
            Check(t0 == 0f && t1 > 0.02f && t1 < 1f, $"side by side for a quarter of a minute, two strangers are a little closer ({t0:0.00} to {t1:0.00})");
            beeBody.transform.position = Beside(me.transform.position, 40f);
            yield return new WaitForSeconds(9f);
            Check(Mathf.Approximately(Hearts.Close(ann, bee), t1) || Hearts.Close(ann, bee) - t1 < 0.03f, $"far apart, nothing is added ({Hearts.Close(ann, bee):0.00})");
            beeBody.transform.position = Beside(me.transform.position, 1.5f);
            float before = Hearts.Close(ann, bee);
            for (int i = 0; i < 4; i++) Hearts.Hugged(ann, bee);
            Check(Mathf.Abs(Hearts.Close(ann, bee) - before - 4f) < 0.05f, $"hugs bring them closer, up to the day's most for hugs (four hugs: +{Hearts.Close(ann, bee) - before:0.0}, the most is 4)");
            before = Hearts.Close(ann, bee);
            for (int i = 0; i < 30; i++) Hearts.Spoke(ann, "hello there");
            Check(Mathf.Abs(Hearts.Close(ann, bee) - before - 6f) < 0.05f, $"talking within earshot does too, up to its most (thirty lines: +{Hearts.Close(ann, bee) - before:0.0}, the most is 6)");
            before = Hearts.Close(ann, bee);
            var sent = Wallet.Send(ann, bee, 1.0, "for you");
            Check(sent.ok && Mathf.Abs(Hearts.Close(ann, bee) - before - 3f) < 0.05f, $"and a gift of money ({sent.said} +{Hearts.Close(ann, bee) - before:0.0})");
            Check(Hearts.Tier(10) != Hearts.Tier(40) && Hearts.Tier(40) != Hearts.Tier(70) && Hearts.Tier(70) != Hearts.Tier(90), $"closeness has its words: {Hearts.Tier(10)}; {Hearts.Tier(20)}; {Hearts.Tier(40)}; {Hearts.Tier(70)}; {Hearts.Tier(90)}");
            var known = Hearts.People;
            Check(known.Count > 0 && known[0].name == bee && known[0].here && known.Any(k => k.name == robin.Name && k.kind == "person"), $"the people I know, the closest first: {string.Join(", ", known.Select(k => $"{k.name} {k.close:0} ({k.kind})"))}");

            // ---- asking a player
            beeBody.transform.position = Beside(me.transform.position, 30f);
            string said = Hearts.Do(ann, new JObject { ["a"] = "ask", ["to"] = bee });
            Check(said.Contains("face to face") && Hearts.Mine == null, $"asked from far off: \"{said}\"");
            beeBody.transform.position = Beside(me.transform.position, 1.6f);
            said = Hearts.Do(ann, new JObject { ["a"] = "ask", ["to"] = bee });
            Check(said.StartsWith("You asked Bee") && Hearts.Mine == null, $"asked face to face, with no closeness needed of a player: \"{said}\"");
            said = Hearts.Do(bee, new JObject { ["a"] = "no", ["words"] = "not yet" });
            Check(said.StartsWith("You said no") && Hearts.Mine == null && Hearts.Of(bee) == null, $"she says no, and nothing has changed: \"{said}\"");
            said = Hearts.Do(bee, new JObject { ["a"] = "yes" });
            Check(said.StartsWith("Nobody is waiting"), $"a yes with nobody asking: \"{said}\"");
            Hearts.Do(ann, new JObject { ["a"] = "ask", ["to"] = bee });
            said = Hearts.Do(bee, new JObject { ["a"] = "yes", ["words"] = "yes, of course" });
            var c = Hearts.Mine;
            Check(c != null && !c.Married && c.state == "engaged" && c.Other(ann) == bee && c.asked == ann, $"asked again she says yes, and the two are engaged: \"{said}\"");
            if (c == null) { Done(); yield break; }
            said = Hearts.Do(ann, new JObject { ["a"] = "ask", ["to"] = robin.Name });
            Check(said.Contains("One at a time"), $"one at a time: \"{said}\"");
            said = Hearts.Do(ann, new JObject { ["a"] = "money", ["on"] = true });
            Check(said.Contains("when you are married"), $"sharing money is for the married: \"{said}\"");
            var ph = HeartsPhone.State();
            Check((string)ph["couple"]?["with"] == bee && (string)ph["couple"]?["state"] == "engaged" && ph["couple"]["wedding"].Type == JTokenType.Null && ((JArray)ph["people"]).Count >= 2 && ((string)ph["story"]).Contains("socks"),
                $"the phone's Hearts page has it: engaged to {ph["couple"]?["with"]}, no wedding set, {((JArray)ph["people"]).Count} people, the custom told");

            // ---- the wedding: out on the street, the shopkeeper says the words
            Vector3 spot = robin.Position + new Vector3(2.5f, 0, 0);
            if (UnityEngine.AI.NavMesh.SamplePosition(robin.Position + (robin.Position - me.transform.position).normalized * -3f, out var nh, 6f, UnityEngine.AI.NavMesh.AllAreas)) spot = nh.position;
            me.Warp(spot + Vector3.up * 0.1f);
            yield return new WaitForSeconds(1.5f);
            beeBody.transform.position = Beside(me.transform.position, 0.9f);
            int saidBefore = robin._said;
            var plan = HeartsPhone.Do(new JObject { ["a"] = "plan", ["place"] = "here", ["minutes"] = 1, ["officiant"] = robin.Name, ["guests"] = new JArray() });
            yield return Until(() => plan.IsCompleted, 5f);
            c = Hearts.Mine;
            Check(plan.IsCompleted && c != null && c.wedding.set && c.wedding.officiant == robin.Name && plan.Result.StartsWith("The wedding is set"), $"the wedding is set from the phone: \"{(plan.IsCompleted ? plan.Result : "no answer")}\" ({c?.wedding.place})");
            Check(UI.Waypoints.All.Any(w => w.name == "Your wedding"), "and there is a waypoint on it");
            // (a line of socks is strung up at the spot, in the two's colors)
            WeddingLine.Linger = 3f;
            yield return Until(() => WeddingLine.SocksOn(ann, bee) >= 2 && WeddingLine.Painted(ann, bee), 8f);
            {
                var mid = WeddingLine.MiddleOf(ann, bee); float off = mid != null ? Vector3.Distance(mid.Value, c.wedding.Spot) : -1f;
                Check(WeddingLine.SocksOn(ann, bee) >= 2 && WeddingLine.Painted(ann, bee) && off > 0.4f && off < 3.3f, $"a line of socks is strung up at the spot: {WeddingLine.SocksOn(ann, bee)} socks, painted, its middle {off:0.0} m from where the two will stand{(WeddingLine.WhyNot(ann, bee) is string no ? " (no room: " + no + ")" : "")}");
            }
            // (and when something comes to be in its way, it is put up again where there is room: once, not over and over)
            {
                int socks0 = WeddingLine.SocksOn(ann, bee), hung0 = WeddingLine.Rehung; var mid0 = WeddingLine.MiddleOf(ann, bee); var on = WeddingLine.CordAt(ann, bee, 0.75f);
                GameObject block = null;
                if (on != null)
                {
                    block = new GameObject("test: something across the sock line");      // (a small thing, up where the cord is)
                    block.transform.position = on.Value - Vector3.up * 0.15f;
                    block.AddComponent<BoxCollider>().size = new Vector3(0.3f, 0.3f, 0.6f);
                    Physics.SyncTransforms();
                }
                yield return Until(() => WeddingLine.Rehung > hung0 && (WeddingLine.Painted(ann, bee) || WeddingLine.WhyNot(ann, bee) != null), 9f);
                int socks1 = WeddingLine.SocksOn(ann, bee); var mid1 = WeddingLine.MiddleOf(ann, bee);
                float moved = mid0 != null && mid1 != null ? Vector3.Distance(mid0.Value, mid1.Value) : -1f;
                // (shorter where it was, or somewhere else behind the spot: either way not through the thing; or, in a place with no other room, not there at all)
                bool clear = socks1 >= 2 ? socks1 < socks0 || moved > 0.2f : WeddingLine.WhyNot(ann, bee) != null;
                Check(on != null && WeddingLine.Rehung == hung0 + 1 && clear, $"with something put across its cord, the line is put up again clear of it ({socks0} socks, then {socks1}, its middle {moved:0.0} m from where it was; put up again {WeddingLine.Rehung - hung0} time(s){(WeddingLine.WhyNot(ann, bee) is string no ? "; no room: " + no : "")})");
                if (block != null) UnityEngine.Object.Destroy(block);
                yield return new WaitForSeconds(6f);
                Check(WeddingLine.Rehung == hung0 + 1 && WeddingLine.SocksOn(ann, bee) == socks1, $"and it is left as it is once it has its room (put up again {WeddingLine.Rehung - hung0} time(s) in all, {WeddingLine.SocksOn(ann, bee)} socks)");
            }
            yield return Until(() => robin.RiteHolds, 8f);
            Check(robin.RiteHolds, $"the shopkeeper, asked to say the words, sets off for it ({FlatDistance(robin.Position, spot):0.0} m away)");
            yield return Until(() => robin.AtRite, 120f);
            Check(robin.AtRite, $"and stands at it ({FlatDistance(robin.Position, me.transform.position):0.0} m from the two)");
            Wedding.TestSoon(c, 2);
            yield return Until(() => Wedding.Going, 20f);
            Check(Wedding.Going && Wedding.GoingA == ann, "when it is time and the two stand there, it begins");
            yield return Until(() => Wedding.AskedOfMe, 60f);
            Check(Wedding.AskedOfMe && robin._said > saidBefore, $"the shopkeeper says the words in their own voice ({robin._said - saidBefore} lines so far; the last: \"{robin._lastSaid.LastOrDefault()}\") and I am asked");
            Check((bool?)HeartsPhone.State()["rite"]?["me"] == true, "the phone shows that I am being asked");
            Hearts.Spoke(ann, "hmm, let me think");
            yield return new WaitForSeconds(0.5f);
            Check(Wedding.AskedOfMe, "other words are not an answer");
            yield return new WaitForSeconds(0.6f);
            Hearts.Spoke(ann, "I do!");
            yield return Until(() => Wedding.Asking == bee, 30f);
            Check(Wedding.Asking == bee && !Hearts.Mine.Married, "\"I do\", said aloud, is; then the other is asked");
            yield return new WaitForSeconds(0.7f);
            var vow = Wedding.Vow(bee, true);
            // (each in turn kneels and puts the second sock on the other: for a moment one has the pair and the other not yet, before they are married)
            int kneels0 = Hearts.RiteKneels, rises0 = Hearts.RiteRises, turns0 = Hearts.RiteTurns; bool oneFirst = false, bothBefore = false;
            // (I am looking a little to one side of the one I marry: kneeling, my body turns to them and my view stays where I have it)
            Vector3 toBee = beeBody.transform.position - me.transform.position; float beeYaw = Mathf.Atan2(toBee.x, toBee.z) * Mathf.Rad2Deg, viewYaw = beeYaw + 30f;
            // (a game with no mouse leaves my body alone altogether, and a test has none: it is given one for as long as this takes)
            var mouse = UnityEngine.InputSystem.Mouse.current == null ? UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Mouse>() : null;
            me.SetLook(viewYaw, 0f);
            float faced = 999f, viewOff = 0f;
            for (float riteFrom = Time.realtimeSinceStartup; Time.realtimeSinceStartup - riteFrom < 30f && !(Hearts.Mine != null && Hearts.Mine.Married);)
            {
                var m = Hearts.Mine;
                if (m != null && !m.Married) { int na = Socks.Of(ann).count, nb = Socks.Of(bee).count; if (na + nb == 3) oneFirst = true; if (na == 2 && nb == 2) bothBefore = true; }
                if (Hearts.RiteKneels > kneels0 && Hearts.RiteRises == rises0)
                {
                    faced = Mathf.Min(faced, Mathf.Abs(Mathf.DeltaAngle(me.transform.eulerAngles.y, beeYaw)));
                    viewOff = Mathf.Max(viewOff, Mathf.Abs(Mathf.DeltaAngle(me.Yaw, viewYaw)));
                }
                yield return null;
            }
            c = Hearts.Mine;
            if (mouse != null) UnityEngine.InputSystem.InputSystem.RemoveDevice(mouse);
            Check(Hearts.RiteTurns == turns0 + 1 && faced < 6f && viewOff < 1f, $"kneeling, my body turns to the one I marry ({faced:0} degrees off them at the nearest) and my view is left where I had it ({viewOff:0.0} degrees moved; turned {Hearts.RiteTurns - turns0} time(s))");
            Check(oneFirst && bothBefore && Hearts.RiteKneels == kneels0 + 1 && Hearts.RiteRises == rises0 + 1, $"the second sock goes on one at a time, each kneeling to the other (one had the pair first: {oneFirst}; then both, before they were married: {bothBefore}; I was told to kneel {Hearts.RiteKneels - kneels0} time(s) and to get up {Hearts.RiteRises - rises0})");
            Check(c != null && c.Married && Hearts.SpouseOf(ann) == bee && Hearts.Close(ann, bee) >= 85f && Socks.Wears(ann) && Socks.Wears(bee), $"both have said it: they are married, very dear to each other ({Hearts.Close(ann, bee):0}%), and both wear the pair (\"{vow}\")");
            yield return Until(() => !Wedding.Going, 30f);
            Check(!Wedding.Going && !UI.Waypoints.All.Any(w => w.name == "Your wedding"), "the ceremony is over and its waypoint is gone");
            {
                bool still = WeddingLine.SocksOn(ann, bee) >= 2;
                yield return Until(() => WeddingLine.Count == 0, 9f);
                Check(still && WeddingLine.Count == 0, $"the line of socks was still up when it ended ({still}) and is taken down a little after");
            }
            yield return Until(() => !robin.RiteHolds, 60f);
            Check(!robin.RiteHolds, "and the shopkeeper is back to their day");

            // ---- money, home, what they call each other
            double a0 = Wallet.Has(ann), b0 = Wallet.Has(bee);
            said = Hearts.Do(ann, new JObject { ["a"] = "money", ["on"] = true });
            Check(!c.Money && Math.Abs(Wallet.Has(ann) - a0) < 0.001, $"my switch alone shares nothing: \"{said}\"");
            said = Hearts.Do(bee, new JObject { ["a"] = "money", ["on"] = true });
            Check(c.Money && Math.Abs(Wallet.Has(ann) - (a0 + b0)) < 0.001 && Math.Abs(Wallet.Has(bee) - (a0 + b0)) < 0.001, $"with both on, one account: {Food.Money(a0)} + {Food.Money(b0)} = {Food.Money(Wallet.Has(ann))} for either (\"{said}\")");
            bool spent = Wallet.Spend(bee, 2.5f, "a test");
            Check(spent && Math.Abs(Wallet.Has(ann) - (a0 + b0 - 2.5)) < 0.001, $"what one spends is gone for both ({Food.Money(Wallet.Has(ann))})");
            var again = Wallet.Send(ann, bee, 1.0, "");
            Check(!again.ok && again.said.Contains("share one account"), $"sending to each other: \"{again.said}\"");
            said = Hearts.Do(ann, new JObject { ["a"] = "money", ["on"] = false });
            double half = (a0 + b0 - 2.5) / 2;
            Check(!c.Money && Math.Abs(Wallet.Has(ann) - half) < 0.011 && Math.Abs(Wallet.Has(bee) - half) < 0.011 && Math.Abs(Wallet.Has(ann) + Wallet.Has(bee) - (a0 + b0 - 2.5)) < 0.001, $"turned off, it is split evenly: {Food.Money(Wallet.Has(ann))} and {Food.Money(Wallet.Has(bee))} (\"{said}\")");
            Hearts.Do(ann, new JObject { ["a"] = "home", ["on"] = true }); said = Hearts.Do(bee, new JObject { ["a"] = "home", ["on"] = true });
            Check(c.Home && Hearts.LiveTogether(ann, bee), $"living together, the same way: \"{said}\"");
            said = Hearts.Do(ann, new JObject { ["a"] = "call", ["word"] = "wife" });
            Check(c.Call(ann) == "wife" && c.Call(bee) == "spouse", $"what I am to her is my own word: \"{said}\"");
            Hearts.Do(ann, new JObject { ["a"] = "money", ["on"] = true });
            Check(c.Money, "(money shared again, to see the ending undo it)");
            double sum = Wallet.Has(ann);

            // ---- ending it
            said = Hearts.Do(bee, new JObject { ["a"] = "end", ["why"] = "a test" });
            Check(Hearts.Mine == null && Hearts.Of(bee) == null && Hearts.Close(ann, bee) <= 40f && !Socks.Wears(ann) && Math.Abs(Wallet.Has(ann) + Wallet.Has(bee) - sum) < 0.001 && Math.Abs(Wallet.Has(ann) - Wallet.Has(bee)) < 0.011,
                $"either may end it: no longer married, the money split ({Food.Money(Wallet.Has(ann))} each), the socks off, less close ({Hearts.Close(ann, bee):0}%) (\"{said}\")");
            beeBody.transform.position = Beside(me.transform.position, 60f);

            // ---- one of the street's people: only when close, and their own mind answers
            Hearts.TestQuick = true;
            said = Hearts.Do(ann, new JObject { ["a"] = "ask", ["to"] = robin.Name });
            Check(said.StartsWith("It is too soon") && robin._proposedBy == null, $"the shopkeeper hardly knows me: \"{said}\"");
            Hearts.SetClose(ann, robin.Name, 66f);
            me.Warp(robin.Position + new Vector3(30f, 0.1f, 0));
            said = Hearts.Do(ann, new JObject { ["a"] = "ask", ["to"] = robin.Name });
            Check(said.StartsWith("Go up to"), $"close enough, but from across the street: \"{said}\"");
            Hearts.SetClose(ann, robin.Name, 66f);
            robin.who.talks = false;
            me.Warp(robin.Position + (me.transform.position - robin.Position).normalized * 1.6f + Vector3.up * 0.1f);
            saidBefore = robin._said; int thoughts = robin.Thoughts;
            said = Hearts.Do(ann, new JObject { ["a"] = "ask", ["to"] = robin.Name });
            yield return Until(() => robin._proposedBy == null && robin._said > saidBefore, 10f);
            Check(said.StartsWith("You asked") && Hearts.Mine == null && robin._said > saidBefore && robin.Thoughts == thoughts, $"close, but not close enough for someone with no mind of their own to say yes: \"{robin._lastSaid.LastOrDefault()}\"");
            robin.who.talks = true; robin._quietUntil = 0; robin._mindDownUntil = 0;
            me.Warp(robin.Position + (me.transform.position - robin.Position).normalized * 1.6f + Vector3.up * 0.1f);
            saidBefore = robin._said;
            said = Hearts.Do(ann, new JObject { ["a"] = "ask", ["to"] = robin.Name });
            yield return Until(() => Hearts.Mine != null, 20f);
            c = Hearts.Mine;
            Check(c != null && c.Other(ann) == robin.Name && robin.Thoughts > thoughts && robin._said > saidBefore, $"with a mind, it is the mind that answers ({robin.Thoughts - thoughts} thought(s)): \"{robin._lastSaid.LastOrDefault()}\"; engaged to {c?.Other(ann)}");
            if (c == null) { Done(); yield break; }
            Check(robin.HeartWords().Contains("engaged to be married to " + ann) && robin.HeartWords().Contains("socks"), "their mind is told they are engaged, and the custom");

            // ---- married to one of the street's people, the words read from the card
            robin._engagedWith = null; robin._engagedUntil = 0; robin._ownUntil = 0;
            spot = me.transform.position;
            plan = HeartsPhone.Do(new JObject { ["a"] = "plan", ["place"] = "here", ["minutes"] = 1 });
            yield return Until(() => plan.IsCompleted, 5f);
            Check(c.wedding.set && c.wedding.officiant == "", $"a wedding with nobody to say the words: \"{(plan.IsCompleted ? plan.Result : "no answer")}\"");
            yield return Until(() => robin.AtRite, 60f);
            Check(robin.AtRite, $"the one I am marrying comes to stand at the spot by themselves ({FlatDistance(robin.Position, me.transform.position):0.0} m from me)");
            Wedding.TestSoon(c, 2);
            yield return Until(() => Wedding.AskedOfMe, 60f);
            Check(Wedding.AskedOfMe, "the words are read from the card, and I am asked first (I asked)");
            yield return new WaitForSeconds(0.7f);
            saidBefore = robin._said;
            var ido = HeartsPhone.Do(new JObject { ["a"] = "ido", ["yes"] = true });
            yield return Until(() => Hearts.Mine != null && Hearts.Mine.Married, 60f);
            c = Hearts.Mine;
            Check(c != null && c.Married && robin._lastSaid.Contains("I do."), $"\"I do\" from the phone; they say theirs by themselves (\"{robin._lastSaid.LastOrDefault()}\"); married to {Hearts.SpouseOf(ann)}");
            Check(c != null && (Hearts.Same(c.a, robin.Name) ? c.moneyA && c.homeA : c.moneyB && c.homeB), "one of the street's people leaves the money and the home to the one they married (their switches are on)");
            Check(robin.HeartWords().Contains("You are married to " + ann), "their mind is told they are married");
            yield return Until(() => !Wedding.Going && !robin.RiteHolds, 60f);
            // glad to see the one they married
            me.Warp(robin.Position + new Vector3(60f, 0.1f, 0));
            yield return new WaitForSeconds(2.5f);
            robin._spouseSeenAt = -999f; robin._spouseHelloAt = -999f; robin._spokeAt = -99f; robin._engagedWith = null; robin._engagedUntil = 0;
            saidBefore = robin._said; thoughts = robin.Thoughts;
            me.Warp(robin.Position + new Vector3(1.8f, 0.1f, 0));
            yield return Until(() => robin._said > saidBefore, 12f);
            Check(robin._said > saidBefore && robin.Thoughts == thoughts && Lore.Hello.Any(l => l.Replace("{name}", ann) == robin._lastSaid.LastOrDefault()), $"coming across me again, they are glad, in words kept for me, with no thought needed: \"{robin._lastSaid.LastOrDefault()}\"");
            // ---- living together with one of the street's people: their house is mine too
            {
                var home = robin.HomePlot(); var fd = home?.Front(); var doors = robin.HomeDoors;
                me.Warp(robin.Position + new Vector3(60f, 0.1f, 0));
                yield return Until(() => doors.Count > 0 && doors.All(d => d.locked), 8f);
                bool lockedBefore = doors.Count > 0 && doors.All(d => d.locked);
                said = Hearts.Do(ann, new JObject { ["a"] = "home", ["on"] = true });
                Check(c.Home && robin.HouseMate == ann && robin.HeartWords().Contains("You live together"), $"my switch on, and we live together: \"{said}\"; their mind knows");
                yield return new WaitForSeconds(1.5f);
                bool stillLocked = doors.Count > 0 && doors.All(d => d.locked);
                if (fd.HasValue) me.Warp(OnGround(fd.Value + home.Out * 1.5f) + Vector3.up * 0.1f);
                yield return Until(() => doors.Any(d => !d.locked), 8f);
                Check(lockedBefore && stillLocked && fd.HasValue && doors.Any(d => !d.locked), $"their door ({doors.Count} outside door(s), locked while I was away) opens for me when I come to it");
                me.Warp(robin.Position + new Vector3(60f, 0.1f, 0));
                yield return Until(() => doors.All(d => d.locked), 12f);
                Check(doors.All(d => d.locked), "and is locked again once I have gone");
            }
            said = Hearts.Do(ann, new JObject { ["a"] = "end" });
            Check(Hearts.Mine == null, $"and that can be ended too: \"{said}\"");
            Done();
        }
    }
}
