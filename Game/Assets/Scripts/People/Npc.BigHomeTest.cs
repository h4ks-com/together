using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Love;
using Together.Net;
using Together.World;
using UnityEngine;
using UnityEngine.AI;

namespace Together.Build
{
    public partial class Npc
    {
        // ------------------------------------------------------------------ test (-tg-bighometest: one of the street's people living in the big house)

        /// <summary>The shopkeeper marries the player and they live together: the shopkeeper's home is the big house.
        /// The map takes the house in; there is a way on foot from the gate to its downstairs rooms and to the
        /// bedroom, through no wall; in the evening they walk home from the store and in at the front door with their
        /// own key (locked again behind them), at night they go up to bed, in the morning back to the store; and when
        /// the two live apart again they have their old home back. With -tg-yourhouse it is the house she really
        /// plays in (read from her plan, never written).</summary>
        static IEnumerator BigHomeTest()
        {
            int wrong = 0;
            void Check(bool ok, string what) { if (!ok) wrong++; Debug.Log($"[BigHomeTest] {(ok ? "ok" : "WRONG")}: {what}"); }
            void Say(string what) => Debug.Log("[BigHomeTest] " + what);
            IEnumerator Until(Func<bool> ok, float seconds) { float end = Time.realtimeSinceStartup + seconds; while (!ok() && Time.realtimeSinceStartup < end) yield return null; }
            void Done() => Debug.Log($"[BigHomeTest] done: {wrong} wrong");
            bool wantYours = Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-yourhouse") >= 0;

            HouseLayout.SaveEnabled = false; NetGame.AutoWalkPaused = true;
            NpcClock.Test = 10 * 60;
            Hearts.TestWipe();
            var robin = Keeper;
            yield return Until(() => (robin = Keeper) != null && robin.Present && MapReady && Media.Radio.LocalPlayer() != null && (!wantYours || HouseBuilder.Yours), 150f);
            var me = Media.Radio.LocalPlayer(); var net = NetGame.Instance;
            Check(robin != null && me != null && net != null && (!wantYours || HouseBuilder.Yours), $"the street, its shopkeeper and the player are there; the big house is {(HouseBuilder.Yours ? "her own, from her plan" : "the house as built")}");
            if (robin == null || me == null || net == null) { Done(); yield break; }
            yield return new WaitForSeconds(3f);
            string ann = net.playerName, rob = robin.Name;
            var plan = BigDoc;
            Say($"the big house: {plan.storeys.Count} floors, {plan.rooms.Count} rooms; floors: {string.Join(", ", plan.storeys.Select(s => $"{s.name} {s.z:0.0}"))}");
            // (me: out of everyone's way, in a corner of the yard)
            me.Warp(OnGround(new Vector2(StreetDoc.Home.x0 + 3f, StreetDoc.Home.y0 + 3f)) + Vector3.up * 0.2f);

            // ---- married, living together: their home is the big house
            string was = robin.who.home; var oldPlot = robin.HomePlot();
            Check(oldPlot != null && !IsBig(oldPlot) && !_mapHasBig, $"before: {rob} lives at {robin.HomeName()}, and the map they walk by stops at the big house's gate");
            int v0 = _mapVersion;
            var c = Hearts.TestMarry(ann, rob);
            string said = Hearts.Do(ann, new JObject { ["a"] = "home", ["on"] = true });
            Check(c != null && c.Home && robin.who.home == NpcDoc.Big && IsBig(robin.HomePlot()) && robin.HomeName() == "the big house", $"married, and my switch on (\"{said}\"): {rob} lives at {robin.HomeName()}");
            Check(robin.HeartWords().Contains("at the big house") && robin.SystemPrompt().Contains("at the big house, with " + ann), "their mind knows where they live now, and with whom");
            Check(!IsHomeDoor(Door.All.FirstOrDefault(d => d != null && d.name.StartsWith("Door_Front"))), "the front door stays the players' own (nobody knocks at it, and it is theirs to lock)");

            // ---- the map takes the house in
            yield return Until(() => MapReady && _mapHasBig && _mapVersion > v0, 90f);
            var mapped = BigMapped;
            var places = robin.HomePlaces();
            var rooms = places.Where(p => p.name.EndsWith(" at home", StringComparison.Ordinal)).ToList();
            var bed = rooms.FirstOrDefault(p => p.name.Contains("bedroom"));
            Check(_mapHasBig && mapped.sure >= 3, $"the map is drawn again with the house in it: a way on foot from the gate to {mapped.sure} of its rooms");
            Check(rooms.Count >= 2 && bed != null, $"the places they know at home: {string.Join("; ", places.Select(p => p.name))}");
            var upstairs = plan.storeys.Where(s => s.z > 1f).OrderBy(s => s.z).FirstOrDefault();
            if (bed != null) Check(upstairs == null || bed.at.y > 1.5f, $"the bedroom is up the stairs ({bed.name}, {bed.at.y:0.0} m up): the way to it climbs them");

            // ---- and through no wall: every step of every way, at knee and at chest height
            {
                int ways = 0, hits = 0; float length = 0; var what = new List<string>();
                NavMesh.SamplePosition(OnGround(StreetBuilder.HomeGate + Vector2.down * 1.0f), out var from, 3f, NavMesh.AllAreas);
                var path = new NavMeshPath();
                foreach (var p in rooms)
                {
                    if (!NavMesh.CalculatePath(from.position, p.at, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) { hits++; what.Add("no whole way to " + p.name); continue; }
                    ways++;
                    var k = path.corners;
                    for (int i = 1; i < k.Length; i++)
                    {
                        length += Vector3.Distance(k[i - 1], k[i]);
                        foreach (float up in new[] { 0.45f, 1.1f })
                            foreach (var h in Physics.RaycastAll(k[i - 1] + Vector3.up * up, (k[i] - k[i - 1]).normalized, Vector3.Distance(k[i - 1], k[i]), ~0, QueryTriggerInteraction.Ignore))
                            {
                                var col = h.collider;
                                if (col.GetComponentInParent<Door>() != null || col.GetComponentInParent<Animator>() != null || col.GetComponentInParent<CharacterController>() != null) continue;
                                if (col.attachedRigidbody != null && !col.attachedRigidbody.isKinematic) continue;
                                if (h.normal.y > 0.5f) continue;      // (a tread or a landing of the stairs they are climbing: underfoot, not in the way)
                                string cn = col.name.ToLowerInvariant();
                                if (cn.StartsWith("stair") || cn.StartsWith("ramp")) continue;
                                hits++; if (what.Count < 8) what.Add($"{col.name} on the way to {p.name} at {h.point.x:0.0},{h.point.y:0.0},{h.point.z:0.0}");
                            }
                    }
                }
                Check(ways == rooms.Count && hits == 0, $"{ways} ways from the gate, {length:0} m in all, through no wall and no furniture{(hits > 0 ? $": {hits} in the way ({string.Join("; ", what)})" : "")}");
            }

            // ---- the evening: home from the store, in at the front door with their own key
            var front = Door.All.FirstOrDefault(d => d != null && robin.HomeDoors.Contains(d));
            Check(front != null, $"they have a key to the big house's outside door{(front != null ? ": " + front.name : "")} ({robin.HomeDoors.Count})");
            if (front != null) net.SetDoorLock(front, true);
            int doors0 = robin._doorsOpened;
            NpcClock.Test = 18 * 60 + 5;
            yield return Until(() => robin.AmHome && !robin.Walking, 420f);
            Check(robin.AmHome, $"18:05: {rob} has walked home from the store and is {robin.WhereNow} ({robin._doorsOpened - doors0} doors opened on the way)");
            yield return Until(() => front == null || front.locked, 30f);
            Check(front == null || front.locked, "the front door, locked when they came to it, is locked again behind them");
            // (I come indoors too: nobody is a visitor here)
            var living = rooms.FirstOrDefault();
            if (living != null) me.Warp(living.at + new Vector3(0.8f, 0.2f, 0.8f));
            yield return new WaitForSeconds(3f);
            Check(robin._inHome.Count == 0 && !robin._welcome, "and with me indoors, I am no visitor of theirs: it is the players' house");

            // ---- the night: up to bed
            NpcClock.Test = 23 * 60 + 10;
            yield return Until(() => robin.WhereNow.Contains("bedroom") && !robin.Walking, 300f);
            Check(robin.WhereNow.Contains("bedroom") && (upstairs == null || robin.Position.y > 1.5f), $"23:10: to bed ({robin.WhereNow}, {robin.Position.y:0.0} m up)");

            // ---- the morning: back to the store
            me.Warp(OnGround(new Vector2(StreetDoc.Home.x0 + 3f, StreetDoc.Home.y0 + 3f)) + Vector3.up * 0.2f);
            NpcClock.Test = 8 * 60 + 31;
            yield return Until(() => robin.AmInShop, 420f);
            Check(robin.AmInShop, $"08:31: down the stairs, out at the front door and in to work ({robin.WhereNow})");
            yield return Until(() => front == null || front.locked, 30f);
            Check(front == null || front.locked, "and the front door is locked behind them again");

            // ---- living apart again: their old home back
            v0 = _mapVersion;
            said = Hearts.Do(ann, new JObject { ["a"] = "home", ["on"] = false });
            Check(robin.who.home == was && robin.HomePlot() == oldPlot, $"my switch off (\"{said}\"): {rob} lives at {robin.HomeName()} again");
            yield return Until(() => MapReady && !_mapHasBig && _mapVersion > v0, 90f);
            Check(!_mapHasBig, "and the map lets go of the big house");

            // ---- a lodger: the host has them live in (the People screen, Where they live), married to nobody there
            v0 = _mapVersion;
            robin.who.home = NpcDoc.Big; robin._homeAt = 0;
            yield return Until(() => MapReady && _mapHasBig && _mapVersion > v0, 90f);
            places = robin.HomePlaces();
            bed = places.FirstOrDefault(p => p.name.EndsWith(" at home", StringComparison.Ordinal) && p.name.Contains("bedroom"));
            Check(_mapHasBig && bed != null && !bed.name.Contains("main bedroom"), $"given the big house as their home with no marriage in it, they lodge: the map takes the house in by itself, and their room is a spare one ({(bed != null ? bed.name : "none")}), never the main bedroom");
            Check(robin.SystemPrompt().Contains("where you lodge with " + ann), "and their mind knows they lodge there");
            robin.who.home = was; robin._homeAt = 0;
            Done();
        }
    }
}
