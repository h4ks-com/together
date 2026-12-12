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
    public partial class Shopkeeper
    {
        IEnumerator MateTest()
        {
            HouseLayout.SaveEnabled = false;
            _testClock = 7 * 60 + 50;
            int wrong = 0;
            void Check(bool ok, string what) { if (!ok) wrong++; Debug.Log($"[MateTest] {(ok ? "ok" : "WRONG")}: {what}"); }
            IEnumerator Until(Func<bool> ok, float seconds) { float end = Time.time + seconds; while (!ok() && Time.time < end) yield return null; }
            void Done() => Debug.Log($"[MateTest] done: {wrong} wrong; {ShopBoard.Negotiations} talks over the jobs");

            yield return Until(() => Present && _placed && ShopMate.Here && ShopMate.Instance.HandHere, 120f);
            var mate = ShopMate.Instance;
            Check(Present && mate != null && mate.Present, $"both have bodies: {Name} and {(mate != null ? mate.Name : "nobody")} (pass -tg-keeperavatar and -tg-mateavatar)");
            if (mate == null || !mate.Present || !Present) { Done(); yield break; }
            string sam = mate.Name;
            var floor = ShopFloor.Current;
            Check(ShopMate.HomePlot() != null && ShopMate.HomePlot() != HomePlot(), $"each has a house of their own: {Name} at {HomeName()}, {sam} at {ShopMate.HomeName()}");
            Check(IsStaff(ShopMate.BodyNow.gameObject) && IsStaff(_body.gameObject), "the shop's doors know both of them as staff");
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
            _testClock = 8 * 60 + 31;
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
            yield return Until(() => ShopBoard.Negotiations >= 1 && !ShopBoard.Busy, 20f);
            Check(ShopBoard.Negotiations == 1 && ShopBoard.LastCalls == 2, $"the start of the shift: talked over in {ShopBoard.LastCalls} calls: {ShopBoard.LastLine}");
            Check(ShopBoard.Has(sam, ShopJobs.Restock) && ShopBoard.Has(Name, ShopJobs.Till1) && !ShopBoard.Has(sam, ShopJobs.Till2), $"{sam} said otherwise (till 2 isn't wanted yet) and that is the board: {ShopBoard.Said()}");

            // ---- before opening: every gap filled, a few at a time, by both
            yield return Until(() => floor.GapCount == 0, 150f);
            yield return null;
            Check(counts.Count >= 6 && lastFill - firstFill > 3f, $"restocking is work, not magic: the gaps went {string.Join(", ", counts.Take(14))}{(counts.Count > 14 ? "..." : "")} over {lastFill - firstFill:0.0} s (x{Hurry}: {(lastFill - firstFill) * Hurry:0} s in life)");
            Check(floor.GapCount == 0 && Work.Filled > 0 && mate.Work.Filled > 0, $"before opening every gap is filled, by both ({Name} {Work.Filled}, {sam} {mate.Work.Filled})");

            // ---- opening: Robin on till 1, Sam on the shelves
            _testClock = 10 * 60;
            yield return Until(() => ShopOpen, 20f);
            var till1 = floor.tills.FirstOrDefault(t => !t.self && t.number == 1);
            var till2 = floor.tills.FirstOrDefault(t => !t.self && t.number == 2);
            Event("Val", 0, "came " + Food.All.First().id);
            yield return Until(() => till1 != null && till1.staffed == Name, 40f);
            Check(ShopOpen && till1 != null && till1.staffed == Name, $"10:00, open, a customer with shopping in: {Name} is on till 1 ({WhereAmI()})");
            int robinFilled = Work.Filled, samFilled = mate.Work.Filled;
            took.Clear();
            foreach (var g in floor.All.Where((g, i) => i % step == step / 2).Take(10).ToList()) if (g.Take()) took.Add(g);
            yield return Until(() => floor.GapCount == 0, 120f);
            Check(floor.GapCount == 0 && mate.Work.Filled > samFilled && Work.Filled == robinFilled && till1.staffed == Name, $"gaps in opening hours: {sam} fills them ({mate.Work.Filled - samFilled}) while {Name} stays on till 1");

            // ---- a queue: talked over again, Sam opens till 2
            int n0 = ShopBoard.Negotiations;
            ShopBoard.TestQueue = 3;
            yield return Until(() => ShopBoard.Negotiations > n0 && !ShopBoard.Busy, 20f);
            Check(ShopBoard.Negotiations == n0 + 1 && ShopBoard.Has(sam, ShopJobs.Till2), $"a queue at the tills: talked over at once: {ShopBoard.LastLine}");
            yield return Until(() => till2 != null && till2.staffed == sam, 40f);
            Check(till2 != null && till2.staffed == sam && till1.staffed == Name, $"{sam} is on till 2 ({mate.WhereNow}), {Name} on till 1");
            ShopBoard.TestQueue = -1;

            // ---- the deli wanted, and nobody on it
            n0 = ShopBoard.Negotiations;
            HeardFrom("Val", 0, null, "Is anyone on the deli counter? I'd like some ham sliced");
            yield return Until(() => ShopBoard.Negotiations > n0 && !ShopBoard.Busy, 20f);
            Check(ShopBoard.Who(ShopJobs.Deli) != null, $"someone asks for the deli: talked over: {ShopBoard.LastLine}");

            // ---- small things wait: trolleys left out are not worth talking over again so soon
            Event("Val", 0, "left");
            n0 = ShopBoard.Negotiations;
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
            Check(keys.All(k => Placed.All.TryGetValue(k, out var p) && p != null && p.GetComponent<ShopTrolley>() != null), "two trolleys left out on the pavement");
            yield return new WaitForSeconds(12f);
            Check(ShopBoard.Negotiations == n0, $"trolleys left out, a small thing, just after a talk: not talked over again yet ({ShopWork.TrolleysOut().Count} out)");
            yield return Until(() => keys.All(k => !Placed.All.TryGetValue(k, out var p) || p == null), 150f);
            Check(keys.All(k => !Placed.All.TryGetValue(k, out var p) || p == null), $"the trolleys are fetched back to the bay ({Work.Fetched} by {Name}, {mate.Work.Fetched} by {sam}); talks so far {ShopBoard.Negotiations}: {ShopBoard.LastLine}");

            // ---- tea breaks: each covers the other, no talk needed while one is alone
            _testClock = 11 * 60 + 1;
            yield return Until(() => !HandWorking && HandAway != null && HandAway.Contains("tea") && ShopBoard.JobsOf(sam).Count == ShopJobs.All.Length, 20f);
            Check(ShopBoard.LastCalls == 0 && ShopBoard.JobsOf(sam).Count == ShopJobs.All.Length, $"11:01, {Name}'s tea break: {sam} has everything, with no call to the mind ({ShopBoard.LastLine})");
            yield return Until(() => InStockroomNow && !Walking, 60f);
            Check(InStockroomNow, $"{Name} takes the tea break in the stock room ({WhereAmI()})");
            n0 = ShopBoard.Negotiations;
            _testClock = 11 * 60 + 16;
            yield return Until(() => ShopBoard.Negotiations > n0 && !ShopBoard.Busy, 40f);
            Check(ShopBoard.Negotiations > n0, $"11:16, {Name} back on the floor: talked over: {ShopBoard.LastLine}");
            _testClock = 15 * 60 + 31;
            yield return Until(() => !mate.HandWorking && mate.HandAway != null && mate.HandAway.Contains("tea") && ShopBoard.JobsOf(Name).Count == ShopJobs.All.Length, 20f);
            Check(ShopBoard.LastCalls == 0 && ShopBoard.JobsOf(Name).Count == ShopJobs.All.Length, $"15:31, {sam}'s tea break: {Name} has everything, with no call to the mind ({ShopBoard.LastLine})");
            yield return Until(() => mate.InStockroom && !mate.HandWalking, 60f);
            Check(mate.InStockroom && !mate.HandWorking, $"{sam} takes the tea break in the stock room ({mate.WhereNow})");
            n0 = ShopBoard.Negotiations;
            _testClock = 15 * 60 + 47;
            yield return Until(() => mate.HandWorking && ShopBoard.Negotiations > n0 && !ShopBoard.Busy, 40f);
            Check(mate.HandWorking && ShopBoard.Negotiations > n0, $"15:47, {sam} back on the floor: talked over: {ShopBoard.LastLine}");

            // ---- talking: by name, to whoever it was said to
            yield return new WaitForSeconds(2f);
            Event("Val", 0, "came");
            yield return null;
            yield return Until(() => !_thinking && !_go, 8f);
            yield return new WaitForSeconds(0.5f);
            int samSaid = mate.SaidCount, robinSaid = _lastSaid.Count;
            _quietUntil = 0; _spokeAt = -99f; _talkingUntil = 0;
            HeardFrom("Val", 0, null, $"{sam}, where are the black beans?");
            yield return Until(() => mate.SaidCount > samSaid, 20f);
            Check(mate.SaidCount == samSaid + 1 && _lastSaid.Count == robinSaid && (mate.LastSaid.Contains("aisle") || mate.LastSaid.Contains("£")), $"asked by name, {sam} answers (and {Name} leaves it): \"{mate.LastSaid}\"");
            yield return new WaitForSeconds(2f);
            _quietUntil = 0;
            samSaid = mate.SaidCount;
            HeardFrom("Val", 0, null, $"{Name}, how much is the jasmine rice?");
            yield return Until(() => _lastSaid.Count > robinSaid, 20f);
            Check(_lastSaid.Count == robinSaid + 1 && mate.SaidCount == samSaid && _lastSaid.Last().Contains("£"), $"asked by name, {Name} looks it up and answers: \"{(_lastSaid.Count > 0 ? _lastSaid.Last() : "")}\"");
            Event("Val", 0, "left");

            // ---- the end of the day: home, locked up; a knock at the co-worker's door
            _testClock = 18 * 60 + 1;
            yield return Until(() => AmHome && mate.AtHome && !Walking && !mate.HandWalking, 200f);
            yield return Until(() => mate.HomeDoors.Count > 0 && mate.HomeDoors.All(d => d.locked), 10f);
            Check(AmHome && mate.AtHome && mate.HomeDoors.Count > 0 && mate.HomeDoors.All(d => d.locked), $"18:01: both home ({WhereAmI()}; {sam} {mate.WhereNow}), {sam}'s {mate.HomeDoors.Count} outside door(s) locked");
            if (mate.HomeDoors.Count > 0)
            {
                var door = mate.HomeDoors[0];
                Check(IsHers(door), $"{sam}'s door is one you knock at");
                Knocked(0, door.Id);
                yield return Until(() => mate.HeldDoor != null && mate.HeldDoor.State != 0, 60f);
                Check(mate.HeldDoor != null && !mate.HeldDoor.locked && mate.HeldDoor.State != 0, $"a knock at {sam}'s door: they come and open it ({mate.WhereNow})");
            }
            Done();
        }

        bool InStockroomNow => floor != null && _placed && Vector3.Dot(_pos - floor.door, floor.inward) > CornerShop.Sales + 0.3f;
    }
}
