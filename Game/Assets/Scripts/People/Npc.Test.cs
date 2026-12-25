using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Together.Cooking;
using Together.Net;
using Together.Talk;
using Together.World;
using UnityEngine;

namespace Together.Build
{
    public partial class Npc
    {

        // ------------------------------------------------------------------ test (-tg-keepertest: no sound, no real mind)

        /// <summary>Stands in for the mind: answers a line said to them, rings up when asked to pay, says nothing otherwise.</summary>
        JObject TestMind(string happened, int round)
        {
            var calls = new JArray();
            JObject Call(string n, JObject a) => new JObject { ["function"] = new JObject { ["name"] = n, ["arguments"] = a } };
            var m = Regex.Match(happened, @"(\S+) says to you: ""([^""]*)""");
            var last = _history.Count > 0 ? _history[_history.Count - 1] : null;
            bool found = last != null && (string)last["role"] == "tool" && (string)last["tool_name"] == "find";
            var ask = m.Success ? Regex.Match(m.Groups[2].Value, @"(?:where(?:'s| is| are)(?: the)?|how much (?:is|are)(?: the)?)\s+([^?]+)", RegexOptions.IgnoreCase) : Match.Empty;
            if (round == 0 && happened.Contains("asked you to marry them")) calls.Add(Call("answer_proposal", new JObject { ["answer"] = "yes", ["words"] = "Yes! Of course I will." }));
            else if (round == 0 && m.Success && m.Groups[2].Value.Contains("goodbye")) calls.Add(Call("back_to_my_day", new JObject { ["parting"] = "Well, I'd better get on. Bye!" }));
            else if (round == 0 && m.Success && m.Groups[2].Value.Contains("pay")) calls.Add(Call("ring_up", new JObject { ["customer"] = m.Groups[1].Value }));
            else if (round == 0 && ask.Success) calls.Add(Call("find", new JObject { ["thing"] = ask.Groups[1].Value.Trim() }));
            else if (round == 1 && found) calls.Add(Call("say", new JObject { ["text"] = ((string)last["content"]).Split('\n')[0] + ", " + m.Groups[1].Value + "." }));
            else if (round == 0 && m.Success) calls.Add(Call("say", new JObject { ["text"] = "Hello, " + m.Groups[1].Value + "." }));
            else if (round == 0 && happened.Contains("slapped you")) calls.Add(Call("say", new JObject { ["text"] = "Oi! Hands to yourself." }));
            else if (round == 0 && happened.Contains("knocking at")) calls.Add(Call("answer_door", new JObject()));
            else if (round == 0 && happened.Contains("has come into the store")) calls.Add(Call("say", new JObject { ["text"] = "Morning!" }));
            else if (round == 1 && !happened.Contains("knocking at")) calls.Add(Call("say", new JObject { ["text"] = "All paid." }));
            var msg = new JObject { ["role"] = "assistant", ["content"] = "" };
            if (calls.Count > 0) msg["tool_calls"] = calls;
            return msg;
        }

        System.Collections.IEnumerator Test()
        {
            int wrong = 0;
            void Check(bool ok, string what) { if (!ok) wrong++; Debug.Log($"[KeeperTest] {(ok ? "ok" : "WRONG")}: {what}"); }
            float until = Time.time + 90f;
            while (!(Present && _body != null && floor != null) && Time.time < until) yield return null;
            bool there = Present && _body != null && floor != null;
            Check(there, "the shopkeeper stands behind the counter" + (there ? $" at {_body.transform.position}, {Vector3.Distance(_body.transform.position, floor.keeperAt) * 100f:0} cm from their place" : " (pass -tg-keeperavatar a .vrm)"));
            if (!there) { Debug.Log($"[KeeperTest] done: {wrong} wrong"); yield break; }
            System.Collections.IEnumerator Settle() { float t = Time.time + 6f; yield return null; while ((_thinking || _go || Time.time < _quietUntil) && Time.time < t) yield return null; }
            System.Collections.IEnumerator Until(Func<bool> ok, float seconds) { float end = Time.time + seconds; while (!ok() && Time.time < end) yield return null; }
            yield return Until(() => HandWorking, 8f);
            Check(HandWorking && Thoughts == 0, $"at work with nobody about, and not a thought spent ({Thoughts} calls to the mind so far)");

            int said = _said;
            string thing = Food.All.First().id;
            Event("Val", 0, "came " + thing);
            yield return Until(() => _said > said, 4f);
            Check(_said == said + 1 && Thoughts == 0, "greets a customer who comes in, in a line of their own with no thought needed: " + (_lastSaid.Count > 0 ? _lastSaid.Last() : "(nothing)"));

            said = _said; _quietUntil = 0;
            HeardFrom("Val", 0, null, "how much are the tomatoes?");
            yield return Settle();
            Check(_said == said + 1 && Thoughts > 0 && Engaged, $"spoken to, their mind wakes and answers ({Thoughts} thought): " + _lastSaid.Last());
            Check(Net.LastChatLine == Name + ": " + _lastSaid.Last(), "what they say is in the chat feed: " + Net.LastChatLine);

            said = _said; _quietUntil = 0;
            // how far any bone turns in a third of a second: standing as they were, and then slapped
            float turned = 0;
            System.Collections.IEnumerator Turning()
            {
                var bones = _body.transform.GetComponentsInChildren<Transform>();
                var from = bones.Select(t => t.rotation).ToArray();
                turned = 0;
                for (float until2 = Time.time + 0.35f; Time.time < until2;)
                {
                    yield return new WaitForEndOfFrame();
                    for (int i = 0; i < bones.Length; i++) if (bones[i] != null) turned = Mathf.Max(turned, Quaternion.Angle(from[i], bones[i].rotation));
                }
            }
            yield return Turning();
            float still = turned;
            Net.Slap(Id, new Vector3(3f, 0, 1f));
            yield return Turning();
            Check(turned > still + 3f, $"flinches when slapped (a bone turned {turned:0.0} degrees; standing still, {still:0.0})");
            yield return Settle();
            Check(_said == said + 1 && _lastSaid.Last().StartsWith("Oi"), "knows they were slapped, and by whom, and says something: " + _lastSaid.Last());
            Check(Net.BodyOfPlayer(Id) == _body && Games.PaintGuns.Players().Any(p => p.id == Id), "paintballs find them too");
            Games.Mess.PaintPlayer(Id, _head.position, Vector3.forward, 0.1f, 0, 7, 0, false);
            Check(Games.Mess.OnPerson(Id) == 1 && _events.Any(e => e.Contains("paint")), "paint lands on them and they notice");
            Games.Mess.Wash(Id, false);

            Event("Bob", 1, "came");
            yield return Settle();
            said = _said; _quietUntil = 0; _spokeAt = -99f; _talkingUntil = 0;
            HeardFrom("Val", 0, null, "Bob, what shall we have for dinner?");
            yield return Settle();
            Check(_said == said, "keeps out of it when one customer talks to another by name");

            HeardFrom("Bob", 1, null, "pasta maybe");
            yield return Settle();
            Check(_said == said, "and when the other answers");

            _quietUntil = 0;
            HeardFrom("Val", 0, null, "excuse me, can I pay?");
            yield return Settle();
            Check(_said == said + 1 && _lastSaid.Last() == "All paid." && _customers["Val"].basket.Count == 0, "rings up a basket when asked across the counter, and says so after: " + _lastSaid.Last());

            Event("Val", 0, "left"); Event("Bob", 1, "left");
            yield return Settle();
            Check(!_customers.Values.Any(c => c.inside), "knows when the store is empty again");

            // ---- the talk lapses when nobody says more, and the mind sleeps again
            yield return Until(() => !Engaged, EngagedFor + 3f);
            int thoughts = Thoughts;
            Event("Cy", 2, "came"); Event("Cy", 2, "left");
            yield return new WaitForSeconds(1.5f);
            Check(!Engaged && Thoughts == thoughts, $"left alone a while, the talk is over; a customer coming and going costs no thought ({Thoughts} in all)");

            // ---- the day: hours, keys, the walk home and back, a knock at the door
            bool Locked(List<Door> doors) => doors.Count > 0 && doors.All(d => d != null && d.locked);
            bool Unlocked(List<Door> doors) => doors.Count > 0 && doors.All(d => d != null && !d.locked);
            Check(_mapReady, "has a map of the street to walk by");
            Check(HomePlot() != null, "lives in a house on the street: " + HomeName());
            thoughts = Thoughts;
            yield return Until(() => _shopDoors.Count > 0 && HomeDoors.Count > 0, 10f);
            Check(_shopDoors.Count > 0 && HomeDoors.Count > 0, $"has the keys to {_shopDoors.Count} store door(s) and {HomeDoors.Count} outside door(s) of the house");
            if (HomePlot() == null || _shopDoors.Count == 0 || HomeDoors.Count == 0) { Debug.Log($"[KeeperTest] done: {wrong} wrong"); yield break; }
            yield return Until(() => _shopOpen && Unlocked(_shopDoors) && Locked(HomeDoors), 6f);
            Check(_shopOpen && Unlocked(_shopDoors) && Locked(HomeDoors), "10:00: the store is open and unlocked, the house locked while they are at work (" + HoursSaid() + ")");
            Debug.Log("[KeeperTest] shelf: " + GoToPlace("the " + Food.All.First().name));
            yield return Until(() => !Walking, 30f);
            Check(!AtCounter && AmInShop && !Walking, "comes out from behind the counter to a shelf: now " + WhereAmI());

            NpcClock.Test = 13 * 60 + 1;
            yield return Until(() => AmHome && !Walking, 150f);
            Check(AmHome, $"13:01, the break: walks home (now {WhereAmI()}; the walk is {_commute:0} s at a real pace; {_doorsOpened} doors opened on the way)");
            yield return Until(() => Locked(_shopDoors) && Locked(HomeDoors), 10f);
            Check(!_shopOpen && Locked(_shopDoors) && Locked(HomeDoors), "the store is locked for the break and the house locked behind them; the store door says: " + DoorWord(_shopDoors[0]));

            _quietUntil = 0;
            Knocked(0, HomeDoors[0].Id);
            yield return Until(() => _held != null, 60f);
            yield return Until(() => _held != null && _held.State != 0, 3f);
            Check(_held != null && !_held.locked && _held.State != 0, "a knock at the door while they are in: comes to it and opens it (now " + WhereAmI() + ")");
            Debug.Log("[KeeperTest] shut_door: " + ShutDoor());
            yield return Until(() => Locked(HomeDoors), 10f);
            Check(Locked(HomeDoors), "shuts and locks it again");

            NpcClock.Test = 13 * 60 + 44;
            yield return Until(() => AmInShop && !Walking, 150f);
            NpcClock.Test = 13 * 60 + 46;
            yield return Until(() => _shopOpen && Unlocked(_shopDoors) && AtCounter, 30f);
            Check(_shopOpen && Unlocked(_shopDoors) && AtCounter && Locked(HomeDoors), "13:46: back behind the counter, the store open again, the house locked (now " + WhereAmI() + ")");
            Knocked(0, HomeDoors[0].Id);
            yield return null;
            Check(_knockDoor == null && _held == null, "a knock at the house while they are at work: nobody answers");

            NpcClock.Test = 18 * 60 + 1;
            yield return Until(() => AmHome && !Walking, 150f);
            yield return Until(() => Locked(_shopDoors) && Locked(HomeDoors), 10f);
            Check(AmHome && !_shopOpen && Locked(_shopDoors) && Locked(HomeDoors), "18:01: home for the day, store and house locked; the store door says: " + DoorWord(_shopDoors[0]));
            NpcClock.Test = 23 * 60 + 30;
            yield return Until(() => WhereAmI().Contains("bedroom"), 60f);
            Check(WhereAmI().Contains("bedroom") || HomeRoom(true) == null || !HomeRoom(true).Contains("bedroom"), "23:30: gone to bed (now " + WhereAmI() + ")");
            Check(Thoughts == thoughts, $"the whole day (work, the break at home, a knock answered, home, bed) without a single thought ({Thoughts - thoughts} calls to the mind)");
            // ---- words go as far as sound does
            {
                Vector3 Ear(string place) { var p = Places().FirstOrDefault(x => x.name == place); return (p != null ? p.at : Vector3.zero) + Vector3.up * 1.5f; }
                Vector3 counter = floor.keeperAt + Vector3.up * 1.5f, shopFloor = Ear("the store floor"), living = Ear("your living room at home"), bedroom = Ear("your bedroom at home"), kitchen = Ear("your kitchen at home");
                float a = Media.Hearing.Level(shopFloor, counter), b = Media.Hearing.Level(counter, living), c = Media.Hearing.Level(living + Vector3.right * 1.2f, living - Vector3.right * 1.2f);
                float d = Media.Hearing.Level(living, bedroom), e = Media.Hearing.Level(living, kitchen), f = Media.Hearing.Level(floor.door - floor.inward * 2f + Vector3.up * 0.5f, counter);
                Check(a >= Media.Hearing.Clear, $"across the store floor to the counter: heard plainly ({a:0.00})");
                Check(c >= Media.Hearing.Clear, $"across a room at home: heard plainly ({c:0.00})");
                Check(b < Media.Hearing.Faint, $"from the store to the house ({Vector3.Distance(counter, living):0} m, other buildings): not heard, so not shown ({b:0.00})");
                Check(d < Media.Hearing.Clear, $"living room to bedroom, walls between: {(d < Media.Hearing.Faint ? "not heard" : "only just heard, shown small")} ({d:0.00}, {Media.Hearing.Walls(living, bedroom)} walls)");
                Debug.Log($"[KeeperTest] for the record: living room to kitchen through the open arch {e:0.00} ({Media.Hearing.Walls(living, kitchen)} walls); just outside the store door to the register {f:0.00} ({Media.Hearing.Walls(floor.door - floor.inward * 2f + Vector3.up * 0.5f, counter)} walls)");
            }
            Remember("Val asked whether the tomatoes are fresh.");
            Knows("Val");
            Check(_store != null && _store.Count > 0 && ((JObject)_memory["people"]).Count > 0, $"has memories to lose: {_store?.Count} kept, {((JObject)_memory["people"]).Count} people known, {_history.Count} turns of talk");
            ForgetEverything();
            Check(_store.Count == 0 && ((JObject)_memory["people"]).Count == 0 && ((JArray)_memory["notes"]).Count == 0 && _history.Count == 0 && _events.Count == 0 && !File.ReadAllText(MemoryPath).Contains("tomatoes") && MemoryText().Contains("Nothing written down"),
                "wiped: no memories, no people, no notes, no talk so far, and the files say the same");
            Remember("Val asked whether the tomatoes are fresh.");
            Check(File.Exists(MemoryPath) && File.ReadAllText(MemoryPath).Contains("tomatoes"), "what they choose to remember is written down for other days");
            Debug.Log($"[KeeperTest] done: {wrong} wrong");
        }
    }
}
