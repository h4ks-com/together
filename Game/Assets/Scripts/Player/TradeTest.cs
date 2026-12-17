using System.Collections;
using System.Linq;
using Together.Build;
using Together.Cooking;
using Together.Net;
using UnityEngine;

namespace Together.Player
{
    /// <summary>-tg-tradetest: the person's side of a trade, with a companion (-tg-ai-tradeprobe) on the other; silent.</summary>
    public class TradeTest : MonoBehaviour
    {
        public static string Role() => System.Environment.GetCommandLineArgs().Contains("-tg-tradetest") ? "host" : null;
        public static Vector3 Spot { get { var h = StreetDoc.Home; return PlanDoc.World((h.x0 + h.x1) / 2, Mathf.Min(h.y0, h.y1) - 9f, 0.4f); } }
        int _bad; void Say(bool ok, string s) { if (!ok) _bad++; Debug.Log($"[TradeTest] person {(ok ? "ok" : "WRONG")}: {s}"); }
        static IEnumerator Until(System.Func<bool> so, float limit) { float b = Time.time; while (!so() && Time.time - b < limit) yield return null; }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; while (Inventory.Count > 0) Inventory.Remove(0); yield return new WaitForSeconds(6f); var me = Media.Radio.LocalPlayer(); var net = NetGame.Instance; NetGame.AutoWalkPaused = true; me.GetComponent<CharacterController>().enabled = true; me.aiDriven = true;
            bool ready = false; string heard = ""; net.EnvelopeReceived += (f, k, t, _) => { if (k == "tradetest") ready = true; }; Trade.Happened += (w, who, more) => heard += w + " "; me.Warp(Spot + Vector3.left * 0.6f); me.SetLook(90, 10); yield return Until(() => ready, 280);
            Say(ready, "the companion is ready"); var o = net.Others.FirstOrDefault(); if (o == null) { Say(false, "nobody there"); yield break; } me.Warp(o.transform.position + Vector3.left * 1.9f); me.SetLook(90, 10); yield return new WaitForSeconds(1.5f);
            Inventory.Add(new Inventory.Entry { id = "shoes_comet", label = "comet shoes" }); Inventory.Add(new Inventory.Entry { id = "food_lemon", label = "lemon" }); double money = Wallet.Mine, theirs = Wallet.Has(net.NameOf(o.id));
            Trade.Key(me); yield return Until(() => Trade.Mine != null, 15); var t = Trade.Mine; Say(t != null, "asked by the key, they agreed"); if (t == null) yield break; yield return new WaitForSeconds(1.3f); var c = t.cloth; Say(c != null && c.Out, $"the cloth is out at {c?.transform.position}, the ground is {me.transform.position.y:0.00}");
            string no = Trade.Lay(0); yield return null; Say(no == null && Inventory.OnCloth(0) && !Inventory.OnCloth(1) && Inventory.TakeOut(0, me) == null, "shoes laid, and can't be used meanwhile"); yield return Until(() => t.Theirs.things.Count > 0 && t.Theirs.pence > 0, 25);
            Say(t.Theirs.things.Count == 1 && t.Theirs.pence == 150 && c.Laid(0) == 1 && c.Laid(1) == 2, $"they laid {Trade.List(t.Theirs.things, t.Theirs.pence)}; on the cloth {c.Laid(0)} and {c.Laid(1)}"); yield return new WaitForSeconds(0.8f); Say(c.FaceUp(0) > 0.9f && c.FaceUp(1) > 0.9f, $"the cloth faces up ({c.FaceUp(0):0.00}, {c.FaceUp(1):0.00}); {c.Lying()}");
            yield return Until(() => t.Theirs.seal != null, 20); Say(t.Sealed(1), "their seal is pressed"); me.aiDriven = false; UI.InventoryMenu.Open(); yield return null; yield return null; var m = UI.InventoryMenu.Now; Say(m != null && m.Rows == 6, $"the menu: {m?.Rows} rows; {m?.Report()}"); m?.ChooseTheirs(0); yield return null; Say(m != null && m.HasModel && m.Report().ToLowerInvariant().Contains("apple"), "their apple close up: " + m?.Report()); UI.InventoryMenu.Shut(); me.aiDriven = true;
            no = Trade.Coins(100000000); Say(no != null && t.Sealed(1), $"more than I have: \"{no}\""); Trade.Coins(200); Say(!t.Sealed(0) && !t.Sealed(1), "a change lifts the seals"); yield return new WaitForSeconds(0.7f); Trade.Press(); yield return new WaitForSeconds(0.5f); Say(Trade.Mine == t && t.Sealed(0) && !t.Sealed(1), "mine pressed, theirs lifted: nothing goes"); net.SendEnvelope(NetGame.Everyone, "tradetest", "again");
            yield return Until(() => Trade.Mine == null, 30); yield return new WaitForSeconds(0.5f); Say(heard.Contains("done"), "what I was told: " + heard); Say(Inventory.Count == 2 && Inventory.All.Any(e => e.id == "food_apple") && Inventory.All.All(e => e.id != "shoes_comet"), "I have now: " + string.Join(", ", Inventory.All.Select(e => e.Name)));
            yield return new WaitForSeconds(1); double mine = Wallet.Mine - money, their = Wallet.Has(net.NameOf(o.id)) - theirs; Say(System.Math.Abs(mine + 0.5) < 0.005 && System.Math.Abs(their - 0.5) < 0.005, $"money: me {mine:0.00}, them {their:0.00}"); yield return new WaitForSeconds(3); Say(c == null, "the bundles have gone to us");
            heard = ""; yield return Until(() => Trade.AskedBy != null, 60); Say(Trade.AskedBy != null, "they asked me"); Trade.Key(me); yield return Until(() => Trade.Mine != null, 8); Say(Trade.Mine != null && Trade.Mine.MySide == 1, "agreed by the key"); yield return Until(() => heard.Contains("stopped"), 30); Say(Trade.Mine == null && Inventory.Count == 2, "they rolled it up: " + heard);
            yield return new WaitForSeconds(2); heard = ""; Trade.Ask(o.id); yield return Until(() => heard.Contains("refused"), 20); Say(heard.Contains("refused"), "they said no: " + heard); bool hit = false; var was = me.transform.position; float far = 0; Fly.Orb.Hit += (by, across, who) => hit = true; yield return Until(() => hit, 40); float t1 = Time.time; while (Time.time - t1 < 4) { far = Mathf.Max(far, (me.transform.position - was).magnitude); yield return null; } Say(hit && far > 1.5f, $"their light hit me and I went {far:0.0} m"); yield return new WaitForSeconds(3);
            while (Inventory.Count > 0) Inventory.Remove(0); Debug.Log("[TradeTest] done: " + (_bad == 0 ? "everything right" : _bad + " wrong"));
        }
    }
}
