using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Net;
using Together.Player;
using UnityEngine;
using static Together.Games.MahjongRules;

namespace Together.Games
{
    /// <summary>
    /// Test (-tg-mahjongtest, see test_mahjong.sh): the rules on their own (hands that win and what they score), then
    /// a host and a guest sit in at a mahjong table and let their games play their sides by themselves (as a
    /// companion's does), the table playing the other two, for a few hands. Every change is checked (no tile lost or
    /// doubled, every hand the right size) and at the end of each hand both games say how the table stands.
    /// </summary>
    public class MahjongTest : MonoBehaviour
    {
        float _dealAt;
        static void Log(string s) => Debug.Log("[MahjongTest] " + s);
        static void Check(string what, bool ok) => Debug.Log($"[MahjongTest] {(ok ? "PASS" : "FAIL")} {what}");

        static int[] Hand(string codes)
        {
            var c = new int[Kinds];
            foreach (var s in codes.Split(' ')) { int k = FromCode(s); if (k >= 0 && k < Kinds) c[k]++; }
            return c;
        }

        void RulesTests()
        {
            var ready = Hand("1C 2C 3C 4C 5C 6C 7C 8C 9C 1D 1D 2D 3D");
            Check("rules: a ready hand is 0 from ready", Shanten(ready, 0) == 0);
            var w = Waits(ready, 0);
            Check($"rules: 1-2-3 4-5-6 7-8-9 characters, a pair of 1 dots and 2-3 dots waits on 1 and 4 dots ({string.Join(",", w.Select(Code))})", w.Count == 2 && w.Contains(9) && w.Contains(12));
            var whole = Hand("1C 2C 3C 4C 5C 6C 7C 8C 9C 1D 1D 2D 3D 4D");
            Check("rules: a complete hand is -1 from ready", Shanten(whole, 0) == -1 && Complete(whole, 0));
            var pure = Hand("1C 1C 1C 2C 3C 4C 5C 6C 7C 8C 8C 8C 9C 9C");
            var sc = Faan(pure, new List<Meld>(), new WinContext { selfDrawn = true });
            Check($"rules: a pure one-suit concealed hand, self-drawn, no flowers: 10 faan ({sc})", sc != null && sc.faan == 10);
            var nine = Hand("1C 1C 1C 2C 3C 4C 5C 6C 7C 8C 9C 9C 9C 5C");
            sc = Faan(nine, new List<Meld>(), new WinContext { selfDrawn = true });
            Check($"rules: nine gates is the limit ({sc})", sc != null && sc.faan == Limit);
            var orphans = Hand("1C 9C 1D 9D 1B 9B E S W N RD GD WD WD");
            sc = Faan(orphans, new List<Meld>(), new WinContext());
            Check($"rules: thirteen orphans is the limit ({sc})", sc != null && sc.faan == Limit && Shanten(orphans, 0) == -1);
            var chicken = Hand("2C 3C 4C 5D 5D 5D 6B 7B 8B 9B 9B");
            var melds = new List<Meld> { new Meld { type = MeldType.Chow, kind = FromCode("3D"), tiles = new List<int> { 44, 48, 52 }, from = 1 } };
            sc = Faan(chicken, melds, new WinContext { flowers = new List<int> { 137 } });
            Check($"rules: a mixed hand with a chow out, won off a discard, with a flower that isn't mine: 0 faan, not enough ({sc})", sc != null && sc.faan == 0 && sc.faan < MinFaan);
            var dragons = Hand("RD RD RD GD GD GD WD WD WD 2C 3C 4C 5C 5C");
            sc = Faan(dragons, new List<Meld>(), new WinContext { selfDrawn = true });
            Check($"rules: great three dragons scores 8 and more ({sc})", sc != null && sc.faan >= 8 && sc.why.Contains("great three dragons"));
            var pungs = Hand("2C 2C 2C 5D 5D 5D 7B 7B 7B E E E 9C 9C");
            sc = Faan(pungs, new List<Meld>(), new WinContext { seatWind = 0, roundWind = 1 });
            Check($"rules: all pungs with my own wind: all pungs, seat wind, concealed, no flowers ({sc})", sc != null && sc.why.Contains("all pungs") && sc.why.Contains("seat wind") && sc.faan == 3 + 1 + 1 + 1);
            Check("rules: 144 tiles, 34 kinds four times and 8 bonus tiles", Enumerable.Range(0, 144).GroupBy(Kind).Count() == 42 && Enumerable.Range(0, 136).All(t => Kind(t) < 34));
            // a player that isn't a person: throws the lone honour, not a tile from a run
            var h = new List<int> { 0, 4, 8, 12, 16, 20, 24, 28, 32, 36, 40, 120, 128, 132 };      // 1C..9C, 1D 2D, wind N(120: kind 30), RD (128: 32), GD? (132: 33 white)
            int out1 = ChooseDiscard(h, 0, null, 0, 0);
            Check($"rules: a hand of runs throws a lone honour first (threw {Name(Kind(out1))})", IsHonour(Kind(out1)));
        }

        IEnumerator Start()
        {
            RulesTests();
            while (NetGame.Instance == null || Hands.Instance == null) yield return null;
            var net = NetGame.Instance;
            for (float t = 0; t < 60 && !net.InRoom; t += Time.unscaledDeltaTime) yield return null;
            if (!net.InRoom) { Log("never got into a room"); Log("finished"); yield break; }
            NetGame.AutoWalkPaused = true;
            MahjongTable.AutoPlayMine = true;
            MahjongTable table = null;
            if (net.IsHost)
            {
                yield return new WaitForSecondsRealtime(3f);
                var me = Hands.Instance.transform.position;
                Vector3? spot = null;
                for (float r = 2.5f; r < 16f && spot == null; r += 0.75f)
                    for (int k = 0; k < 16 && spot == null; k++)
                    {
                        float a = k * Mathf.PI * 2 / 16;
                        var p = me + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r;
                        if (!Physics.Raycast(p + Vector3.up * 1.2f, Vector3.down, out var floor, 3f, ~0, QueryTriggerInteraction.Ignore) || Mathf.Abs(floor.point.y - me.y) > 0.3f) continue;
                        if (Physics.CheckBox(floor.point + Vector3.up * 0.5f, new Vector3(1.1f, 0.4f, 1.1f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)) continue;
                        spot = floor.point;
                    }
                if (spot == null) { Check("a free spot for the mahjong table", false); Log("finished"); yield break; }
                var key = HouseLayout.NewKey();
                HouseLayout.Do(new HouseLayout.State { key = key, id = "mahjong_table", present = true, pos = spot.Value, rot = Quaternion.Euler(0, 30, 0) });
                Placed.All.TryGetValue(key, out var placed);
                table = placed != null ? placed.GetComponent<MahjongTable>() : null;
                Check("the mahjong table is built and comes to life", table != null);
                if (table == null) { Log("finished"); yield break; }
            }
            for (float t = 0; t < 60 && table == null; t += Time.unscaledDeltaTime) { table = MahjongTable.All.FirstOrDefault(); yield return null; }
            if (table == null) { Check("the guest sees the mahjong table", false); Log("finished"); yield break; }
            yield return new WaitForSecondsRealtime(1f);
            int mySide = net.IsHost ? 0 : 2;
            table.Ask(new JObject { ["op"] = "sit", ["seat"] = mySide });
            for (float t = 0; t < 20 && table.MySeat != mySide; t += Time.unscaledDeltaTime) yield return null;
            Check($"{net.playerName} sits in at side {mySide}", table.MySeat == mySide);
            if (net.IsHost)
            {
                for (float t = 0; t < 30 && table.seats[2].owner == MahjongTable.Empty; t += Time.unscaledDeltaTime) yield return null;
                Check("the guest's side is taken by the guest", table.seats[2].owner != MahjongTable.Empty && table.seats[2].owner != MahjongTable.TablePlays);
            }
            Time.timeScale = 6f;
            const int hands = 8;
            int reported = 0;
            string lastProblem = null;
            int problems = 0;
            for (float t = 0; t < 600 && reported < hands; t += Time.unscaledDeltaTime)
            {
                var pr = table.Problem();
                if (pr != null && pr != lastProblem) { problems++; Log("problem: " + pr); }
                lastProblem = pr;
                if (net.IsHost && (table.phase == "idle" || table.phase == "over") && table.HandsDealt < hands + 1 && reported == table.HandsDealt && Time.unscaledTime > _dealAt)
                    table.Ask(new JObject { ["op"] = "deal" });
                if (table.phase == "over" && table.HandsDealt > reported)
                {
                    reported = table.HandsDealt;
                    _dealAt = Time.unscaledTime + 3f;      // (time for the guest to see the hand over)
                    Log($"hand {reported}: {table.result}");
                    Log($"table after hand {reported}: {table.Hash()}");
                    Log($"scores after hand {reported}: {string.Join(" ", table.seats.Select(s => s.score))} (sum {table.seats.Sum(s => s.score)})");
                    Check($"hand {reported}: the points add up to nothing (what one wins the others pay)", table.seats.Sum(s => s.score) == 0);
                }
                yield return null;
            }
            Time.timeScale = 1f;
            Check($"{hands} hands played to the end", reported >= hands);
            Check($"no tile ever lost or doubled, every hand always the right size ({problems} problems)", problems == 0);
            yield return new WaitForSecondsRealtime(4f);
            Log("finished");
        }
    }
}
