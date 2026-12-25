using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Together.Cooking;
using Together.World;
using UnityEngine;
using UnityEngine.AI;

namespace Together.Build
{
    /// <summary>
    /// -tg-matetest (with -tg-keeperavatar and -tg-mateavatar): the shopkeeper and the co-worker through a day on the
    /// test clock, six times faster than life, with no sound and (unless -tg-realmind) a stand-in for the mind. Both
    /// come in from their own houses, share the jobs out at the start of the shift, fill every gap before opening a few
    /// at a time, keep the tills and the shelves, talk it over again for a queue and for the deli (and not again too
    /// soon for small things), fetch trolleys left out, cover each other's tea breaks, answer customers by name, go
    /// home, lock up, and the co-worker answers a knock at home.
    /// </summary>
    public partial class Npc
    {
        IEnumerator MateTest()
        {
            HouseLayout.SaveEnabled = false;
            NpcClock.Test = 7 * 60 + 50;
            int wrong = 0;
            void Check(bool ok, string what) { if (!ok) wrong++; Debug.Log($"[MateTest] {(ok ? "ok" : "WRONG")}: {what}"); }
            IEnumerator Until(Func<bool> ok, float seconds) { float end = Time.time + seconds; while (!ok() && Time.time < end) yield return null; }
            void Done() => Debug.Log($"[MateTest] done: {wrong} wrong; the jobs shared out {ShopBoard.Shares} times; calls to the mind: {string.Join(", ", All.Select(n => n.Name + " " + n.Thoughts))}");

            Npc Clerk() => All.FirstOrDefault(n => n != null && n.who != null && n.who.job == NpcDoc.Jobs.Clerk);
            yield return Until(() => Present && _body != null && Clerk() != null && Clerk().Present && Clerk()._body != null && ShopFloor.Current != null, 120f);
            var mate = Clerk();
            Check(Present && mate != null && mate.Present, $"both have bodies: {Name} and {(mate != null ? mate.Name : "nobody")} (pass -tg-keeperavatar and -tg-mateavatar)");
            if (mate == null || !mate.Present || !Present) { Done(); yield break; }
            string sam = mate.Name;
            var floor = ShopFloor.Current;
            Check(mate.HomePlot() != null && mate.HomePlot() != HomePlot(), $"each has a house of their own: {Name} at {HomeName()}, {sam} at {mate.HomeName()}");
            Check(IsStaff(mate._body.gameObject) && IsStaff(_body.gameObject), "the store's doors know both of them as staff");
            Check(!HandWorking && !mate.HandWorking && AmHome && mate.AtHome, $"07:50: both at home ({WhereAmI()}; {sam} {mate.WhereNow})");

            // ---- gaps on the shelves overnight
            var took = new List<ShopGood>();
            // (one in every so many, all over the shop)
            int step = Mathf.Max(1, floor.All.Count() / 26);
            foreach (var g in floor.All.Where((g, i) => i % step == 0).Take(24).ToList())
                if (g.Take()) took.Add(g);
            int gaps0 = floor.GapCount;
            Check(gaps0 >= 15, $"{gaps0} gaps left on the shelves overnight, in {floor.Gaps().Count} places");

            // ---- 08:31: in to work, and the jobs shared out (the gaps counted all the while, to see them go one by one)
            NpcClock.Test = 8 * 60 + 31;
            var counts = new List<int>();
            float began = Time.time, firstFill = -1f, lastFill = -1f;
            IEnumerator Count()
            {
                while (floor.GapCount > 0 && Time.time - began < 300f)
                {
                    int n = floor.GapCount;
                    if (counts.Count == 0 || counts[counts.Count - 1] != n) { counts.Add(n); if (n < gaps0) { if (firstFill < 0) firstFill = Time.time; lastFill = Time.time; } }
                    yield return new WaitForSeconds(0.1f);
                }
                lastFill = Time.time;
            }
            StartCoroutine(Count());
            yield return Until(() => HandWorking && mate.HandWorking, 150f);
            Check(HandWorking && mate.HandWorking, $"08:31: both walk in to work ({WhereAmI()}; {sam} {mate.WhereNow}); {sam}'s house locked behind them: {mate.HomeDoors.Count > 0 && mate.HomeDoors.All(d => d.locked)}");
            yield return Until(() => ShopBoard.Shares >= 1, 20f);
            Check(ShopBoard.Shares == 1 && Thoughts == 0 && mate.Thoughts == 0, $"the start of the shift: the jobs shared out by rule, with no call to anyone's mind: {ShopBoard.LastLine}");
            Check(ShopBoard.Has(sam, ShopJobs.Restock) && ShopBoard.Has(Name, ShopJobs.Till1) && ShopBoard.Who(ShopJobs.Till2) == null, $"{Name} has the register, {sam} the shelves, and nobody register 2 (it isn't wanted yet): {ShopBoard.Said()}");

            // ---- before opening: every gap filled, a few at a time, by both
            yield return Until(() => floor.GapCount == 0, 150f);
            yield return null;
            Check(counts.Count >= 6 && lastFill - firstFill > 3f, $"restocking is work, not magic: the gaps went {string.Join(", ", counts.Take(14))}{(counts.Count > 14 ? "..." : "")} over {lastFill - firstFill:0.0} s (x{Hurry}: {(lastFill - firstFill) * Hurry:0} s in life)");
            Check(floor.GapCount == 0 && Work.Filled > 0 && mate.Work.Filled > 0, $"before opening every gap is filled, by both ({Name} {Work.Filled}, {sam} {mate.Work.Filled})");

            // ---- opening: Robin on till 1, Sam on the shelves
            NpcClock.Test = 10 * 60;
            yield return Until(() => ShopOpen, 20f);
            var till1 = floor.tills.FirstOrDefault(t => !t.self && t.number == 1);
            var till2 = floor.tills.FirstOrDefault(t => !t.self && t.number == 2);
            Event("Val", 0, "came " + Food.All.First().id);
            yield return Until(() => till1 != null && till1.staffed == Name, 40f);
            Check(ShopOpen && till1 != null && till1.staffed == Name, $"10:00, open, a customer with shopping in: {Name} is on register 1 ({WhereAmI()})");
            int robinFilled = Work.Filled, samFilled = mate.Work.Filled;
            took.Clear();
            foreach (var g in floor.All.Where((g, i) => i % step == step / 2).Take(10).ToList()) if (g.Take()) took.Add(g);
            yield return Until(() => floor.GapCount == 0, 120f);
            Check(floor.GapCount == 0 && mate.Work.Filled > samFilled && Work.Filled == robinFilled && till1.staffed == Name, $"gaps in opening hours: {sam} fills them ({mate.Work.Filled - samFilled}) while {Name} stays on register 1");

            // ---- a queue: talked over again, Sam opens till 2
            int n0 = ShopBoard.Shares;
            ShopBoard.TestQueue = 3;
            yield return Until(() => ShopBoard.Shares > n0, 20f);
            Check(ShopBoard.Shares == n0 + 1 && ShopBoard.Has(sam, ShopJobs.Till2), $"a line at the registers: shared out again at once: {ShopBoard.LastLine}");
            yield return Until(() => till2 != null && till2.staffed == sam, 40f);
            Check(till2 != null && till2.staffed == sam && till1.staffed == Name, $"{sam} is on register 2 ({mate.WhereNow}), {Name} on register 1");
            ShopBoard.TestQueue = -1;

            // ---- the deli wanted, and nobody on it
            n0 = ShopBoard.Shares;
            yield return new WaitForSeconds(1.5f);
            HeardFrom("Val", 0, null, "Is anyone on the deli counter? I'd like some ham sliced");
            yield return Until(() => ShopBoard.Shares > n0, 20f);
            Check(ShopBoard.Who(ShopJobs.Deli) != null && ShopBoard.Who(ShopJobs.Deli) != ShopBoard.Who(ShopJobs.Till1), $"someone asks for the deli while {Name} is tied to the register: somebody else takes it: {ShopBoard.LastLine}");

            // ---- small things wait: trolleys left out are not worth talking over again so soon
            Event("Val", 0, "left");
            n0 = ShopBoard.Shares;
            var keys = new List<string>();
            var across = Vector3.Cross(Vector3.up, floor.inward).normalized;
            for (int i = 0; i < 2; i++)
            {
                var at = floor.door - floor.inward * (7f + i * 2f) + across * (2f - i * 3f);
                if (NavMesh.SamplePosition(at, out var hit, 3f, NavMesh.AllAreas)) at = hit.position;
                string key = HouseLayout.NewKey();
                HouseLayout.Apply(new HouseLayout.State { key = key, id = "sm_trolley", present = true, pos = at, rot = Quaternion.LookRotation(across, Vector3.up) }, false);
                keys.Add(key);
            }
            yield return null;
            Check(keys.All(k => Placed.All.TryGetValue(k, out var p) && p != null && p.GetComponent<ShopTrolley>() != null), "two carts left out on the sidewalk");
            yield return new WaitForSeconds(12f);
            Check(ShopBoard.Shares == n0, $"carts left out, a small thing: whoever has the carts sees to them, nothing shared out again ({ShopWork.TrolleysOut().Count} out)");
            yield return Until(() => keys.All(k => !Placed.All.TryGetValue(k, out var p) || p == null), 150f);
            Check(keys.All(k => !Placed.All.TryGetValue(k, out var p) || p == null), $"the carts are fetched back to the bay ({Work.Fetched} by {Name}, {mate.Work.Fetched} by {sam}); shared out {ShopBoard.Shares} times so far: {ShopBoard.LastLine}");

            // ---- tea breaks: each covers the other, no talk needed while one is alone
            NpcClock.Test = 11 * 60 + 1;
            yield return Until(() => !HandWorking && HandAway != null && HandAway.Contains("tea") && ShopBoard.JobsOf(sam).Count == ShopJobs.All.Length, 20f);
            Check(ShopBoard.JobsOf(sam).Count == ShopJobs.All.Length, $"11:01, {Name}'s tea break: {sam} has everything ({ShopBoard.LastLine})");
            yield return Until(() => InStockroomNow && !Walking, 60f);
            Check(InStockroomNow, $"{Name} takes the tea break in the stock room ({WhereAmI()})");
            n0 = ShopBoard.Shares;
            NpcClock.Test = 11 * 60 + 16;
            yield return Until(() => HandWorking && ShopBoard.Has(Name, ShopJobs.Till1) && ShopBoard.JobsOf(sam).Count < ShopJobs.All.Length, 40f);
            Check(HandWorking && ShopBoard.Has(Name, ShopJobs.Till1) && ShopBoard.JobsOf(sam).Count < ShopJobs.All.Length, $"11:16, {Name} back on the floor: each has their jobs again: {ShopBoard.LastLine}");
            NpcClock.Test = 15 * 60 + 31;
            yield return Until(() => !mate.HandWorking && mate.HandAway != null && mate.HandAway.Contains("tea") && ShopBoard.JobsOf(Name).Count == ShopJobs.All.Length, 20f);
            Check(ShopBoard.JobsOf(Name).Count == ShopJobs.All.Length, $"15:31, {sam}'s tea break: {Name} has everything ({ShopBoard.LastLine})");
            yield return Until(() => mate.InStockroomNow && !mate.HandWalking, 60f);
            Check(mate.InStockroomNow && !mate.HandWorking, $"{sam} takes the tea break in the stock room ({mate.WhereNow})");
            n0 = ShopBoard.Shares;
            NpcClock.Test = 15 * 60 + 47;
            yield return Until(() => mate.HandWorking && ShopBoard.Shares > n0, 40f);
            Check(mate.HandWorking && ShopBoard.Shares > n0, $"15:47, {sam} back on the floor: shared out again: {ShopBoard.LastLine}");
            // (the one thing said to anyone all day was the question about the deli, which was {Name}'s to answer)
            Check(Thoughts <= 1 && mate.Thoughts == 0, $"the whole working day so far with no call to anyone's mind but the one question a customer asked {Name} ({Name} {Thoughts}, {sam} {mate.Thoughts})");

            // ---- talking: by name, to whoever it was said to
            yield return new WaitForSeconds(2f);
            Event("Val", 0, "came");
            yield return null;
            yield return Until(() => !_thinking && !_go, 8f);
            yield return new WaitForSeconds(1f);
            string SamSaid() => mate._lastSaid.LastOrDefault() ?? "";
            int samSaid = mate._said, robinSaid = _said, robinThought = Thoughts;
            _quietUntil = 0; _spokeAt = -99f; _talkingUntil = 0; mate._quietUntil = 0;
            HeardFrom("Val", 0, null, $"{sam}, where are the black beans?");
            yield return Until(() => mate._said > samSaid && !mate._thinking, 20f);
            Check(mate._said == samSaid + 1 && _said == robinSaid && mate.Thoughts > 0 && Thoughts == robinThought && (SamSaid().Contains("aisle") || SamSaid().Contains("¢")), $"asked by name, {sam}'s mind wakes and answers (and {Name} leaves it, without a thought): \"{SamSaid()}\"");
            yield return new WaitForSeconds(2f);
            _quietUntil = 0;
            samSaid = mate._said;
            HeardFrom("Val", 0, null, $"{Name}, how much is the jasmine rice?");
            yield return Until(() => _said > robinSaid && !_thinking, 20f);
            Check(_said == robinSaid + 1 && mate._said == samSaid && _lastSaid.Last().Contains("¢"), $"asked by name, {Name} looks it up and answers: \"{(_lastSaid.Count > 0 ? _lastSaid.Last() : "")}\"");
            Event("Val", 0, "left");
            _engagedWith = null; mate._engagedWith = null;

            // ---- the end of the day: home, locked up; a knock at the co-worker's door
            NpcClock.Test = 18 * 60 + 1;
            yield return Until(() => AmHome && mate.AtHome && !Walking && !mate.HandWalking, 200f);
            yield return Until(() => mate.HomeDoors.Count > 0 && mate.HomeDoors.All(d => d.locked), 10f);
            Check(AmHome && mate.AtHome && mate.HomeDoors.Count > 0 && mate.HomeDoors.All(d => d.locked), $"18:01: both home ({WhereAmI()}; {sam} {mate.WhereNow}), {sam}'s {mate.HomeDoors.Count} outside door(s) locked");
            if (mate.HomeDoors.Count > 0)
            {
                var door = mate.HomeDoors[0];
                Check(IsHers(door), $"{sam}'s door is one you knock at");
                Knocked(0, door.Id);
                yield return Until(() => mate._held != null && mate._held.State != 0, 60f);
                Check(mate._held != null && !mate._held.locked && mate._held.State != 0, $"a knock at {sam}'s door: they come and open it ({mate.WhereNow})");
            }
            Done();
        }

        bool InStockroomNow => floor != null && _placed && !_offStreet && Vector3.Dot(_pos - floor.door, floor.inward) > Supermarket.Sales + 0.3f;
    }
}
