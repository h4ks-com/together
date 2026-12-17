using System.Collections;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Cooking;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.AI
{
    /// <summary>-tg-ai-tradeprobe: a companion uses her inventory, the comet gloves and the trading cloth through her own tools, with
    /// another game (-tg-tradetest) on the other side of it.</summary>
    public partial class AiAgent
    {
        IEnumerator TradeProbe()
        {
            if (_probing) yield break; _probing = true; HouseLayout.SaveEnabled = false; NetGame.AutoWalkPaused = true; _me.GetComponent<CharacterController>().enabled = true; int bad = 0; void Say(bool ok, string s) { if (!ok) bad++; Debug.Log("[TradeTest] companion " + (ok ? "ok: " : "WRONG: ") + s); }
            float t0 = Time.time; while ((!_navBuilt || _navStale || !_net.Others.Any()) && Time.time - t0 < 90) yield return null; while (Inventory.Count > 0) Inventory.Remove(0); _named.Clear(); string said = "";
            IEnumerator Try(string name, JObject a, float limit) { var job = Do(name, a); float b = Time.time; while (!job.IsCompleted && Time.time - b < limit) yield return null; said = job.IsCompleted ? job.IsFaulted ? "FAULT " + job.Exception.InnerException : job.Result : "(still busy)"; }
            IEnumerator Until(System.Func<bool> so, float limit) { float b = Time.time; while (!so() && Time.time - b < limit) yield return null; }
            string heard = ""; Trade.Happened += (w, who, more) => heard += w + " "; var spot = TradeTest.Spot; _me.Warp(spot + Vector3.right * 1.2f); yield return new WaitForSeconds(3);
            void Put(string id, Vector3 off) => NetGame.Instance.SendHandPlace(new HouseLayout.State { key = HouseLayout.NewKey(), id = id, present = true, pos = _me.transform.position + off, rot = Quaternion.identity });
            Put("food_apple", Vector3.right); Put("gloves_comet", new Vector3(0.8f, 0, 0.8f)); Put("food_lemon", new Vector3(0.9f, 0, -0.8f)); yield return new WaitForSeconds(3);
            yield return Try("put_away", new JObject { ["thing"] = "apple" }, 30); Say(Inventory.Count == 1, $"put_away: \"{said}\""); yield return Try("put_away", new JObject { ["thing"] = "lemon" }, 30); Say(Inventory.Count == 2, $"put_away: \"{said}\"");
            yield return Try("take_from_inventory", new JObject { ["thing"] = "lemon" }, 30); Say(Inventory.Count == 1 && Hands.Instance.Held != null, $"take_from_inventory: \"{said}\""); yield return Try("put_away", new JObject(), 30); Say(Inventory.Count == 2, $"put_away what is held: \"{said}\""); Say(BagWords().Contains("apple"), "she knows what she has: " + BagWords().Trim());
            yield return Try("wear_gloves", new JObject(), 30); Say(_me.Gloved != null, $"wear_gloves: \"{said}\"");
            // asked, agrees, sees an offer, makes hers, seals; they seal
            _net.SendEnvelope(NetGame.Everyone, "tradetest", "ready"); yield return Until(() => Trade.AskedBy != null, 60); Say(Trade.AskedBy != null && BagWords().Contains("asked to trade"), "was asked, and knows it"); yield return Try("trade", new JObject { ["action"] = "agree" }, 20); yield return Until(() => Trade.Mine != null, 8); Say(Trade.Mine != null, $"agree: \"{said}\"");
            yield return Until(() => Trade.Mine != null && Trade.Mine.Theirs.things.Count > 0, 30); yield return Try("trade", new JObject { ["action"] = "offer", ["things"] = "apple, a crown", ["coins"] = "1.50" }, 20); Say(Trade.Mine?.My.things.Count == 1 && Trade.Mine.My.pence == 150 && said.Contains("crown"), $"offer: \"{said}\"");
            yield return Try("trade", new JObject { ["action"] = "seal" }, 20); Say(Trade.Mine?.My.seal != null, $"seal: \"{said}\""); yield return Until(() => heard.Contains("broken") && Trade.Mine?.Theirs.seal != null, 40); yield return new WaitForSeconds(1); yield return Try("trade", new JObject { ["action"] = "seal" }, 20); Say(said.Contains("pressed"), $"seal again: \"{said}\""); yield return Until(() => Trade.Mine == null, 40); Say(heard.Contains("broken") && heard.Contains("done"), "what she was told: " + heard); Say(Inventory.Count == 2 && Inventory.All.Any(e => e.id == "shoes_comet"), "she has now: " + string.Join(", ", Inventory.All.Select(e => e.Name)) + ", " + Food.Money(Wallet.Mine));
            // asks; they agree; then calls it off
            yield return new WaitForSeconds(6); heard = ""; yield return Try("trade", new JObject { ["action"] = "ask", ["person"] = "Ann" }, 30); yield return Until(() => Trade.Mine != null, 15); Say(Trade.Mine != null, $"ask: \"{said}\""); int had = Inventory.Count; yield return Try("trade", new JObject { ["action"] = "offer", ["things"] = "lemon" }, 20); yield return new WaitForSeconds(2); yield return Try("trade", new JObject { ["action"] = "stop" }, 20); Say(Trade.Mine == null && Inventory.Count == had, $"stop: \"{said}\"");
            yield return Until(() => Trade.AskedBy != null, 30); yield return Try("trade", new JObject { ["action"] = "refuse", ["why"] = "I like my lemon" }, 20); Say(Trade.AskedBy == null && Trade.Mine == null, $"refuse: \"{said}\"");
            yield return new WaitForSeconds(3); yield return Try("throw_light", new JObject { ["person"] = "Ann", ["seconds"] = "3" }, 40); yield return new WaitForSeconds(4); Say(Fly.Orb.LastTold != null, $"throw_light: \"{said}\"; {Fly.Orb.LastTold}");
            while (Inventory.Count > 0) Inventory.Remove(0); Debug.Log("[TradeTest] companion finished: " + (bad == 0 ? "everything right" : bad + " wrong"));
        }
    }
}
