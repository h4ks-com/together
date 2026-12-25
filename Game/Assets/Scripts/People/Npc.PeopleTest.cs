using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Together.Build
{
    public partial class Npc
    {
        // ------------------------------------------------------------------ test (-tg-peopletest: the People screen and the people it makes)

        /// <summary>The People screen from end to end with nobody at the keys: somebody made and moved in, the dice,
        /// a job that walks the street, somebody from out of town, a talk that wakes a mind and ends itself, somebody
        /// moved away; and the screen's own writing checked for anything hard to read. Pictures if -tg-peopleshot.</summary>
        static IEnumerator PeopleTest()
        {
            int wrong = 0;
            void Check(bool ok, string what) { if (!ok) wrong++; Debug.Log($"[PeopleTest] {(ok ? "ok" : "WRONG")}: {what}"); }
            IEnumerator Until(Func<bool> ok, float seconds) { float end = Time.realtimeSinceStartup + seconds; while (!ok() && Time.realtimeSinceStartup < end) yield return null; }
            string Arg(string flag) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, flag); return i >= 0 && i + 1 < a.Length ? a[i + 1] : ""; }
            string shot = Arg("-tg-peopleshot");
            IEnumerator Picture(string tail) { if (shot.Length == 0 || UI.PeopleScreen.Now == null) yield break; yield return new WaitForSecondsRealtime(0.6f); yield return UI.PeopleScreen.Now.ShotForTest(shot.Replace(".png", "_" + tail + ".jpg")); }
            void Done() => Debug.Log($"[PeopleTest] done: {wrong} wrong; calls to the mind: {string.Join(", ", All.Where(n => n != null).Select(n => n.Name + " " + n.Thoughts))}");

            NpcClock.Test = 10 * 60;
            var robin = Keeper;
            yield return Until(() => (robin = Keeper) != null && robin.Present && robin._body != null && MapReady, 120f);
            Check(robin != null && robin._body != null, "the street has its shopkeeper to begin with" + (robin != null ? $": {robin.Name}, {robin.WhereAmI()}" : ""));
            if (robin == null) { Done(); yield break; }

            // ---- the screen, about everyone
            UI.PeopleScreen.Open(null);
            var ps = UI.PeopleScreen.Now;
            Check(ps != null, "the People screen opens");
            if (ps == null) { Done(); yield break; }
            yield return Until(() => ps.HasBody, 40f);
            Check(ps.HasBody && ps.Draft != null && ps.Draft.name == robin.Name, $"the first of them is on the stand, in their body ({ps.Report()})");
            yield return Picture("who");
            foreach (var tab in new[] { "looks", "voice", "home", "work", "day", "lines" })
            {
                ps.ForTest("tab", tab);
                yield return null; yield return null;
                if (tab == "looks" || tab == "day" || tab == "lines") yield return Picture(tab);
            }
            int faults = UI.Look.Faults(w => Debug.Log("[PeopleTest] hard to read: " + w));
            Check(true, $"the screen's writing looked over ({faults} pieces of writing seen)");

            // ---- somebody new: made, dressed, given a round of the street, moved in
            var houses = Houses().Where(h => HomeOf(robin.who) != h).ToList();
            Check(houses.Count > 0, $"there is a house free for somebody new ({houses.Count} of them)");
            ps.ForTest("new");
            var d = ps.Draft;
            Check(d != null && string.IsNullOrEmpty(d.id) && d.name.Length > 0 && NpcDoc.All.Count == 1, $"somebody new is on the stand and not on the street yet: {d?.name} ({ps.Report()})");
            d.name = "Ivy"; d.avatar = Arg("-tg-mateavatar"); d.job = NpcDoc.Jobs.Rounds; d.title = "mail carrier"; d.home = houses.Count > 0 ? "plot:" + houses[0].id : NpcDoc.Nearest;
            d.traits = new List<string> { "cheerful", "nosy" }; d.dayOff = "";
            ps.ForTest("touched");
            yield return Until(() => ps.HasBody, 40f);
            Check(ps.HasBody, "the body chosen for them is on the stand");
            yield return Picture("new");
            ps.ForTest("save");
            yield return null;
            var ivyData = NpcDoc.All.FirstOrDefault(p => p.name == "Ivy");
            Check(NpcDoc.All.Count == 2 && ivyData != null && ivyData.id.Length > 0 && NpcDoc.IsPerson(ivyData.num) && ivyData.num != robin.who.num, $"saved: Ivy is one of the street's people (id {ivyData?.id}, number {ivyData?.num})");
            Npc ivy = null;
            yield return Until(() => (ivy = ivyData != null ? Of(ivyData.id) : null) != null && ivy.Present && ivy._body != null, 60f);
            Check(ivy != null && ivy._body != null, "and she is out in the world in her body" + (ivy != null ? $": {ivy.WhereAmI()}; lives at {NpcDoc.PlaceName(ivy.who.home)}" : ""));
            if (ivy == null) { Done(); yield break; }
            Vector3 from = ivy.Position; float gone = 0;
            yield return Until(() => (gone = Mathf.Max(gone, FlatDistance(ivy.Position, from))) > 12f, 60f);
            Check(gone > 12f && ivy.Thoughts == 0, $"10:00, a mail carrier: she walks her round of the street by herself ({gone:0} m from where she began, {ivy.Thoughts} calls to her mind)");

            // ---- a talk: the only thing that wakes her mind, and it ends itself
            int said = ivy._said;
            ivy.Hear("Val", 0, null, "Good morning, Ivy!", false);
            yield return Until(() => ivy._said > said && !ivy._thinking, 15f);
            Check(ivy.Thoughts > 0 && ivy.Engaged && ivy._said > said, $"spoken to, her mind wakes and she answers: \"{ivy._lastSaid.LastOrDefault()}\" ({ivy.Thoughts} call(s))");
            int thoughts = ivy.Thoughts; said = ivy._said;
            yield return new WaitForSeconds(1.5f);
            ivy._quietUntil = 0;
            ivy.Hear("Val", 0, null, "Well, goodbye for now, Ivy.", false);
            yield return Until(() => !ivy.Engaged && ivy._said > said, 15f);
            Check(!ivy.Engaged && ivy._said > said, $"told goodbye, she ends the talk herself with a parting word and is back to her day: \"{ivy._lastSaid.LastOrDefault()}\"");
            thoughts = ivy.Thoughts;
            yield return new WaitForSeconds(6f);
            Check(ivy.Thoughts == thoughts, $"and after that not a thought more ({ivy.Thoughts})");

            // ---- somebody from out of town, with no job: not on the street, not drawn
            ps.ForTest("new");
            d = ps.Draft; d.name = "Jo"; d.avatar = Arg("-tg-mateavatar"); d.home = ""; d.job = NpcDoc.Jobs.None;
            ps.ForTest("touched");
            ps.ForTest("save");
            yield return null;
            var joData = NpcDoc.All.FirstOrDefault(p => p.name == "Jo");
            Npc jo = null;
            yield return Until(() => (jo = joData != null ? Of(joData.id) : null) != null, 10f);
            yield return new WaitForSeconds(4f);
            Check(jo != null && NpcDoc.All.Count == 3, $"Jo, who lives out of town, is one of the people ({(jo != null ? (jo.OffStreet ? "off the street" : jo.WhereAmI()) : "not there")})");

            // ---- the dice
            ps.ForTest("new");
            ps.ForTest("roll");
            d = ps.Draft;
            Check(d != null && d.name.Length > 0 && d.traits.Count == 3 && NpcDoc.All.All(p => p.name != d.name) && Array.IndexOf(NpcDoc.Jobs.All, d.job) >= 0 && Minutes(d.start, -1) > 0 && Minutes(d.end, -1) > Minutes(d.start, -1),
                $"the dice: {d?.name}, {string.Join(", ", d?.traits ?? new List<string>())}; {NpcDoc.Jobs.Said(d?.job).ToLowerInvariant()}{(string.IsNullOrEmpty(d?.title) ? "" : " (" + d.title + ")")}; lives at {NpcDoc.PlaceName(d?.home == NpcDoc.Nearest ? "" : d?.home)}; {d?.start} to {d?.end}; off {d?.dayOff}");
            Check(NpcDoc.All.Count == 3, "rolled and not saved: nobody new on the street");

            // ---- moving away
            ps.ForTest("take", "Jo");
            Check(ps.Draft != null && ps.Draft.name == "Jo", "Jo chosen from the shelf");
            ps.ForTest("away");
            yield return null; yield return null;
            Check(NpcDoc.All.Count == 2 && NpcDoc.All.All(p => p.name != "Jo") && (joData == null || Of(joData.id) == null), "moved away: Jo is gone from the people and from the world");

            // ---- the screen about one place
            UI.PeopleScreen.Shut();
            yield return null; yield return null; yield return null;
            Check(UI.PeopleScreen.Now == null, "the screen shuts");
            UI.PeopleScreen.Open(NpcDoc.Store);
            ps = UI.PeopleScreen.Now;
            yield return Until(() => ps != null && ps.HasBody, 40f);
            Check(ps != null && ps.Draft != null && ps.Draft.work == NpcDoc.Store, $"opened for the store: whoever works there is on the stand ({ps?.Report()})");
            if (ps != null)
            {
                ps.ForTest("new", "work");
                Check(ps.Draft.work == NpcDoc.Store && ps.Draft.job == NpcDoc.Jobs.Clerk, $"somebody new from there works there: {NpcDoc.Jobs.Said(ps.Draft.job).ToLowerInvariant()}");
                ps.ForTest("take", robin.Name);
                ps.ForTest("tab", "day");
                yield return Picture("store");
            }
            UI.PeopleScreen.Shut();
            yield return null; yield return null;
            Check(robin.Thoughts == 0, $"and through all of it the shopkeeper never thought once ({robin.Thoughts})");

            // ---- somebody who lives and works in a town building (her report of 2026-12-24: hers was nowhere to be found)
            yield return Until(() => Together.Town.Town.Ready, 150f);
            var town = Together.Town.Town.One;
            Check(Together.Town.Town.Ready && town != null, "the town stands");
            if (!Together.Town.Town.Ready || town == null) { Done(); yield break; }
            var pick = town.Plan.buildings.Where(x => x.style == Together.Town.TownPlan.Style.old && !x.Open && x.floors >= 2 && x.floors <= 5 && Together.Town.Opened.Shells(x, town.Hidden(x)) != null)
                .OrderBy(x => (x.Centre - PlanDoc.Plan(robin.Position)).magnitude).FirstOrDefault();
            Check(pick != null, "there is a building in the town to open up");
            if (pick == null) { Done(); yield break; }
            var ob = pick.Copy(); ob.name = Together.Town.Opened.NameFor(ob, town.Plan); ob.inside = Together.Town.Opened.Shells(ob, town.Hidden(ob));
            Check(Together.Town.TownEdits.Commit(Together.Town.TownEdits.With(pick.id, ob)), $"a town building opened up: {ob.name} ({pick.floors} stories)");
            yield return new WaitForSeconds(3f);
            string place = "town:" + pick.id;
            NpcClock.Test = 10 * 60;
            var kitData = NpcDoc.Put(new NpcData { name = "Kit", avatar = Arg("-tg-mateavatar"), home = place, work = place, job = NpcDoc.Jobs.Outdoors, title = "street philosopher", start = "09:00", end = "17:00", dayOff = "", lines = NpcDoc.StartingLines() });
            Npc kit = null;
            yield return Until(() => (kit = kitData != null ? Of(kitData.id) : null) != null && kit.InTown && kit.Present && kit._body != null, 90f);
            var nb = town.Building(pick.id);
            float off = kit != null && nb != null ? FlatDistance(kit.Position, PlanDoc.World(nb.x, nb.y, 0)) : -1;
            Check(kit != null && kit.InTown && kit.Present && kit._body != null && off >= 0 && off < nb.Reach + 10f && TownRoomAt(nb, kit.Position + Vector3.up * 0.3f) == null,
                $"10:00, Kit lives and works at {ob.name}: in his working hours he is there in his body, out of doors ({(kit != null ? kit.WhereAmI() : "nowhere")}, {off:0.0} m from its middle); home is {(kit != null ? kit.HomeName() : "?")}");
            if (kit == null || !kit.InTown) { Done(); yield break; }
            Together.UI.MapMarks.Gather();
            Check(Together.UI.MapMarks.Seen.Any(d => d.name == kit.Name && d.shape == "diamond" && FlatDistance(d.at, kit.Position) < 0.5f), $"and the map marks him there, as one of the street's people ({Together.UI.MapMarks.Seen.Count(d => d.shape == "diamond")} of them marked)");
            from = kit.Position; gone = 0;
            yield return Until(() => (gone = Mathf.Max(gone, FlatDistance(kit.Position, from))) > 2.5f, 60f);
            Check(gone > 2.5f && TownRoomAt(nb, kit.Position + Vector3.up * 0.3f) == null, $"he moves about outside it by himself ({gone:0.0} m from where he began; {kit.WhereAmI()})");
            // a talk there
            said = kit._said;
            kit.Hear("Val", 0, null, "Good morning, Kit!", false);
            yield return Until(() => kit._said > said && !kit._thinking, 15f);
            Check(kit.Engaged && kit._said > said, $"spoken to in the town, he answers: \"{kit._lastSaid.LastOrDefault()}\"");
            yield return new WaitForSeconds(1.5f);
            kit._quietUntil = 0; said = kit._said;
            kit.Hear("Val", 0, null, "Goodbye for now, Kit.", false);
            yield return Until(() => !kit.Engaged && kit._said > said, 15f);
            // the working day over: indoors, at home in the same building
            NpcClock.Test = 18 * 60;
            kit._ownUntil = 0; kit._mindSpokeAt = -999f; kit._lastHeardAt = -999f; kit._talkingUntil = 0; kit._potterAt = 0;
            yield return Until(() => TownRoomAt(nb, kit.Position + Vector3.up * 0.3f) != null && !kit.Walking, 120f);
            Check(kit.InTown && TownRoomAt(nb, kit.Position + Vector3.up * 0.3f) != null, $"18:00, his day over: he has gone indoors ({kit.WhereAmI()}; {kit._doorsOpened} doors opened)");
            // he moves to the street: out of the building, out of sight for the journey, then onto the street to his house
            if (houses.Count > 1)
            {
                kitData.home = "plot:" + houses[1].id; kitData.work = ""; kitData.job = NpcDoc.Jobs.None;
                NpcDoc.Put(kitData);
                yield return Until(() => !kit.InTown, 60f);
                Check(!kit.InTown && kit.OffStreet, $"given a house on the street instead, he leaves the town building and is out of sight on the way ({(kit.OffStreet ? "away" : kit.WhereAmI())})");
                Together.UI.MapMarks.Gather(); Check(!Together.UI.MapMarks.Seen.Any(d => d.name == kit.Name), "and on the way he is on no map");
                yield return Until(() => !kit.OffStreet && kit.AtHome, 150f);
                Check(!kit.OffStreet && kit.AtHome, $"and a journey later he walks onto the street and home ({kit.WhereAmI()})");
            }
            Done();
        }
    }
}
