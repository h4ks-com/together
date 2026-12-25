using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Together.Restaurant;
using UnityEngine;

namespace Together.Build
{
    public partial class Npc
    {
        // ------------------------------------------------------------------ test (-tg-stafftest: a restaurant run and eaten at by the street's own people)

        /// <summary>A starter restaurant is put on the street and given a cook and a waiter; two neighbors with no job
        /// live nearby. Nobody plays: the cook opens up in its hours, a neighbor walks in, orders, is cooked for with
        /// the kitchen's real steps, served, eats, pays and goes back to their day; at closing time it shuts. And
        /// nobody's mind is asked anything, except the one who is spoken to at the table.</summary>
        static IEnumerator StaffTest()
        {
            int wrong = 0;
            void Check(bool ok, string what) { if (!ok) wrong++; Debug.Log($"[StaffTest] {(ok ? "ok" : "WRONG")}: {what}"); }
            IEnumerator Until(Func<bool> ok, float seconds) { float end = Time.realtimeSinceStartup + seconds; while (!ok() && Time.realtimeSinceStartup < end) yield return null; }
            string Arg(string flag) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, flag); return i >= 0 && i + 1 < a.Length ? a[i + 1] : ""; }
            void Done() => Debug.Log($"[StaffTest] done: {wrong} wrong; cooked {Together.Restaurant.Staff.Cooked}, served {Together.Restaurant.Staff.Served}, washed {Together.Restaurant.Staff.Washed}; calls to the mind: {string.Join(", ", All.Where(n => n != null).Select(n => n.Name + " " + n.Thoughts))}");
            UI.Toasts.Quiet = true;
            NpcClock.Test = 9 * 60;
            var robin = Keeper;
            yield return Until(() => (robin = Keeper) != null && robin.Present && MapReady, 120f);
            Check(robin != null, "the street and its shopkeeper are there");
            if (robin == null) { Done(); yield break; }

            // ---- a starter restaurant on a plot nobody lives on
            var doc = Street.Doc;
            var robinHome = HomeOf(robin.who);
            var plot = doc.plots.FirstOrDefault(p => Starter.Fits(p) == null);
            if (plot == null)
            {
                var e = Street.Editable();
                var c = e.plots.First(p => !p.shop && p.house != null && (robinHome == null || p.id != robinHome.id) && Starter.Fits(new StreetDoc.Plot { face = p.face, x0 = p.x0, y0 = p.y0, x1 = p.x1, y1 = p.y1 }) == null);
                BuildMode.Instance.TestHouseOut(c.id);      // (the house and what is in it; only in this test's own game)
                yield return new WaitForSeconds(1.5f);
                plot = Street.Doc.plots.First(p => p.id == c.id);
                foreach (var t in Starter.InTheWay(plot)) HouseLayout.Apply(new HouseLayout.State { key = t.key, id = t.catalogueId, present = false }, true);
                yield return new WaitForSeconds(0.5f);
            }
            string said = Starter.Put(plot.id);
            for (float t = 0; t < 40f && !Starter.Furnished; t += 0.5f) yield return new WaitForSeconds(0.5f);
            plot = Street.Doc.plots.First(p => p.id == plot.id);
            var sign = Placed.All.Values.FirstOrDefault(p => p != null && p.catalogueId == Site.SignId && Street.PlotAt(p.transform.position) == plot);
            var site = sign != null ? Site.Read(sign) : null;
            Check(said == null && site != null && site.seats.Count > 0, $"a starter restaurant stands on {plot.name}: {site}");
            if (site == null) { Done(); yield break; }
            yield return new WaitForSeconds(2f);
            yield return Until(() => MapReady, 60f);

            // ---- its people, as the People screen would make them
            string place = "plot:" + plot.id, body = Arg("-tg-mateavatar"), body2 = Arg("-tg-keeperavatar");
            NpcData Person(string name, string job, string work, string home) => NpcDoc.Put(new NpcData { name = name, avatar = name == "Bo" || name == "Di" ? body : body2, job = job, work = work, home = home, lines = NpcDoc.StartingLines() });
            var freeHomes = Houses().Where(h => h != robinHome && h.id != plot.id).Select(h => "plot:" + h.id).ToList();
            string HomeFor(int i) => freeHomes.Count > 0 ? freeHomes[i % freeHomes.Count] : "";
            Person("Bo", NpcDoc.Jobs.Cook, place, HomeFor(0));
            Person("Cy", NpcDoc.Jobs.Waiter, place, HomeFor(0));
            Person("Di", NpcDoc.Jobs.None, "", HomeFor(1));
            Person("Ed", NpcDoc.Jobs.None, "", HomeFor(1));
            Npc Who(string name) => All.FirstOrDefault(n => n != null && n.who != null && n.who.name == name);
            yield return Until(() => new[] { "Bo", "Cy", "Di", "Ed" }.All(n => Who(n) != null && Who(n).Present), 90f);
            var bo = Who("Bo"); var cy = Who("Cy"); var di = Who("Di"); var ed = Who("Ed");
            Check(bo != null && cy != null && di != null && ed != null && bo.Present && cy.Present && di.Present && ed.Present, $"a cook, a waiter and two neighbors live on the street ({string.Join("; ", new[] { bo, cy, di, ed }.Where(n => n != null).Select(n => n.Name + " " + n.WhereAmI()))})");
            if (bo == null || cy == null || di == null || ed == null) { Done(); yield break; }
            Check(Restaurants.Instance.shift == null, "09:00: the restaurant is shut (it opens at 11:30)");

            // ---- opening time: the cook is in, and it opens by itself
            Restaurants.FirstDinerScale = 0.3f;
            NpcClock.Test = 12 * 60;
            yield return Until(() => Restaurants.Instance.shift != null, 180f);
            var r = Restaurants.Instance;
            Check(r.shift != null && r.shift.byStaff && Together.Restaurant.Staff.Opened == 1, $"12:00: the cook is in and the restaurant opens with nobody at the sign ({(r.shift != null ? r.shift.openedBy + " opened " + r.shift.place : "not open")}; {bo.Name} {bo.WhereAmI()})");
            if (r.shift == null) { Done(); yield break; }

            // ---- a neighbor comes to eat
            Diner d = null;
            yield return Until(() => (d = r.diners.Values.FirstOrDefault(x => x != null && x.person != null)) != null, 240f);
            Check(d != null && (d.person == di || d.person == ed) && d.person.Dining, $"a neighbor walks over and comes in to eat: {d?.dinerName}");
            if (d == null) { Done(); yield break; }
            var guest = d.person;
            yield return Until(() => d == null || d.phase == Diner.Phase.Waiting, 120f);
            Check(d != null && d.phase == Diner.Phase.Waiting && d.dish != null && guest.Present && guest._seated, $"sits down in their own body and orders: the {d?.dish} (said: \"{guest._lastSaid.LastOrDefault()}\")");

            // ---- spoken to at the table: their mind wakes there, and they stay a customer
            int said0 = guest._said;
            guest._quietUntil = 0;
            guest.Hear("Val", 0, null, $"Hello, {guest.Name}! Enjoying your evening?", false);
            yield return Until(() => guest._said > said0 && !guest._thinking, 15f);
            Check(guest.Thoughts > 0 && guest._said > said0 && guest.Dining, $"spoken to at the table, they answer as themselves and stay at it: \"{guest._lastSaid.LastOrDefault()}\"");

            // ---- cooked for, served, eaten, paid
            yield return Until(() => Together.Restaurant.Staff.Cooked >= 1, 420f);
            Check(Together.Restaurant.Staff.Cooked >= 1, $"the cook cooks the order with the kitchen's own steps and plates it ({Together.Restaurant.Staff.LastJob})");
            yield return Until(() => Together.Restaurant.Staff.Served >= 1 || (d != null && d.phase == Diner.Phase.Eating), 120f);
            yield return Until(() => d == null || d.phase == Diner.Phase.Eating || d.paid, 30f);
            Check(Together.Restaurant.Staff.Served >= 1 && d != null && (d.phase == Diner.Phase.Eating || d.paid), $"the waiter carries it to the table and it is the right dish: {d?.dinerName} is {(d != null ? d.phase.ToString().ToLowerInvariant() : "gone")} (served by {d?.server}, cooked by {d?.cook})");
            yield return Until(() => d == null || d.paid, 240f);
            bool paid = d != null ? d.paid : r.shift != null && r.shift.served >= 1;
            Check(paid && r.shift != null && r.shift.takings > 0, $"they eat it and pay ({(r.shift != null ? Cooking.Food.Money(r.shift.takings) + " taken" : "the shift has gone")})");
            yield return Until(() => !guest.Dining, 120f);
            yield return new WaitForSeconds(1f);
            Check(!guest.Dining && guest.Present && !guest._seated, $"and they are back out on the street, on with their day ({guest.WhereAmI()})");
            yield return Until(() => Together.Restaurant.Staff.Washed >= 1, 90f);
            Check(Together.Restaurant.Staff.Washed >= 1, "the plate is washed up and put back");
            Check(bo.Thoughts == 0 && cy.Thoughts == 0 && robin.Thoughts == 0, $"none of the work cost a thought (cook {bo.Thoughts}, waiter {cy.Thoughts}, shopkeeper {robin.Thoughts})");

            // ---- closing time
            NpcClock.Test = 21 * 60 + 5;
            yield return Until(() => r.shift == null || r.shift.closing, 60f);
            Check(r.shift == null || r.shift.closing, "21:05: closing time, and it shuts by itself");
            Done();
        }
    }
}
