using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Net;
using UnityEngine;

namespace Together.Cooking
{
    /// <summary>
    /// Everyone's money. A little pocket money arrives each day you play, and more is earned by doing things about the
    /// house: washing up, cooking something someone else eats, winning a game, tidying up. It is spent on groceries,
    /// ordered from the phone and brought to the door. The host's game keeps the books (by name, so your money is
    /// still yours next time) and tells each player how theirs stands.
    /// </summary>
    public static class Wallet
    {
        [System.Serializable] public class Entry { public string name, why; public float amount; public string when; }
        [System.Serializable] class Account { public string name; public float balance; public string lastAllowance; }
        [System.Serializable] class Saved { public List<Account> accounts = new List<Account>(); public List<Entry> log = new List<Entry>(); }

        public const float PocketMoney = 5f, StartingMoney = 20f;
        static Saved _books;
        // what the host last told me (when I am a guest)
        static float _mine;
        static List<Entry> _mineLog = new List<Entry>();
        /// <summary>Something changed (the phone's page is told).</summary>
        public static event System.Action Changed;

        static Wallet() { Changed += () => { var hub = Together.Phone.PhoneHub.Instance; if (hub != null) hub.Changed(); }; }

        static string FilePath => Path.Combine(Application.persistentDataPath, "wallet.json");
        static string Me => NetGame.Instance != null ? NetGame.Instance.playerName : "Player";

        static Saved Books
        {
            get
            {
                if (_books != null) return _books;
                _books = new Saved();
                try { if (HouseLayout.SaveEnabled && File.Exists(FilePath)) _books = JsonUtility.FromJson<Saved>(File.ReadAllText(FilePath)) ?? new Saved(); }
                catch (System.Exception e) { Debug.LogWarning("[Wallet] couldn't read the saved wallets: " + e.Message); }
                return _books;
            }
        }

        static void Save()
        {
            if (!HouseLayout.SaveEnabled) return;
            try { File.WriteAllText(FilePath, JsonUtility.ToJson(Books, true)); }
            catch (System.Exception e) { Debug.LogWarning("[Wallet] couldn't save the wallets: " + e.Message); }
        }

        static Account Of(string name)
        {
            var a = Books.accounts.Find(x => x.name == name);
            if (a == null) { a = new Account { name = name, balance = StartingMoney }; Books.accounts.Add(a); Note(name, StartingMoney, "a little to start with"); }
            return a;
        }

        static void Note(string name, float amount, string why)
        {
            Books.log.Add(new Entry { name = name, amount = amount, why = why, when = System.DateTime.Now.ToString("d MMM HH:mm", System.Globalization.CultureInfo.InvariantCulture) });
            if (Books.log.Count > 400) Books.log.RemoveRange(0, Books.log.Count - 400);
        }

        /// <summary>How much I have.</summary>
        public static float Mine => Kitchen.Decides ? Of(Me).balance : _mine;
        /// <summary>What came in and went out lately (newest first).</summary>
        public static List<Entry> MyLog => Kitchen.Decides ? Books.log.Where(e => e.name == Me).Reverse().Take(30).ToList() : _mineLog;

        /// <summary>The game that keeps the books: this person earned something.</summary>
        public static void Earn(string name, float pounds, string why)
        {
            if (!Kitchen.Decides || string.IsNullOrEmpty(name) || pounds <= 0) return;
            Of(name).balance += pounds;
            Note(name, pounds, why);
            Debug.Log($"[Wallet] {name} +{Food.Money(pounds)} for {why}; now {Food.Money(Of(name).balance)}");
            Save();
            TellName(name, "+" + Food.Money(pounds) + " for " + why);
        }

        /// <summary>The game that keeps the books: take this much if they have it.</summary>
        public static bool Spend(string name, float pounds, string why)
        {
            if (!Kitchen.Decides || string.IsNullOrEmpty(name)) return false;
            var a = Of(name);
            if (a.balance + 0.001f < pounds) return false;
            a.balance -= pounds;
            Note(name, -pounds, why);
            Save();
            TellName(name, null);
            return true;
        }

        /// <summary>Pocket money, once on each day someone plays (the game that keeps the books checks as people arrive).</summary>
        public static void Daily(string name)
        {
            if (!Kitchen.Decides || string.IsNullOrEmpty(name)) return;
            var a = Of(name);
            string today = System.DateTime.Now.ToString("yyyy-MM-dd");
            if (a.lastAllowance == today) return;
            bool first = a.lastAllowance == null;
            a.lastAllowance = today;
            if (first) { Save(); TellName(name, null); return; }      // (the starting money is today's)
            Earn(name, PocketMoney, "pocket money");
        }

        static JObject About(string name, string toast)
        {
            var j = new JObject { ["n"] = name, ["bal"] = Of(name).balance, ["log"] = JArray.FromObject(Books.log.Where(e => e.name == name).Reverse().Take(30).ToList()) };
            if (toast != null) j["toast"] = toast;
            return j;
        }

        static void TellName(string name, string toast)
        {
            var net = NetGame.Instance;
            if (name == Me) { if (toast != null) Together.UI.Toasts.Say("coin", toast, "wallet"); Changed?.Invoke(); }
            else if (net != null && net.InRoom && net.IsHost) net.SendEnvelope(NetGame.Everyone, "wallet", About(name, toast).ToString(Formatting.None));
        }

        /// <summary>The host tells someone who has just arrived how their money stands (and gives today's pocket money).</summary>
        public static void Tell(byte id)
        {
            var net = NetGame.Instance;
            if (net == null || !net.IsHost) return;
            string name = net.NameOf(id);
            if (name == null) return;
            Daily(name);
            net.SendEnvelope(id, "wallet", About(name, null).ToString(Formatting.None));
        }

        /// <summary>From the host: how someone's money stands (mine, if it is my name). To the host: an order for groceries.</summary>
        public static void Heard(byte from, JObject h)
        {
            var net = NetGame.Instance;
            if (h["order"] is JArray order)
            {
                if (net != null && net.IsHost) Shop.Order(net.NameOf(from) ?? "Someone", order.Select(x => (string)x).ToList(), from);
                return;
            }
            if (h["buy"] is JArray buy && h["at"] is JArray ba && ba.Count == 3)
            {
                if (net != null && net.IsHost) Shop.Buy(net.NameOf(from) ?? "Someone", buy.Select(x => (string)x).ToList(), from, new Vector3((float)ba[0], (float)ba[1], (float)ba[2]), Quaternion.Euler(0, (float?)h["yaw"] ?? 0, 0));
                return;
            }
            if (h["trolley"] != null)
            {
                // a trolley brought back to the shop: it goes back in the row
                if (net != null && net.IsHost) HouseLayout.Apply(new HouseLayout.State { key = (string)h["trolley"], id = "sm_trolley", present = false }, true);
                return;
            }
            if (h["said"] != null) { Together.UI.Toasts.Say("coin", (string)h["said"], "wallet"); return; }
            if (from != RelayProtocol.HostId || (string)h["n"] != Me) return;
            _mine = (float?)h["bal"] ?? 0f;
            _mineLog = h["log"] is JArray log ? log.ToObject<List<Entry>>() : new List<Entry>();
            if (h["toast"] != null) Together.UI.Toasts.Say("coin", (string)h["toast"], "wallet");
            Changed?.Invoke();
        }
    }

    /// <summary>Groceries, ordered from the phone: paid for from the wallet, and a crate of them is at the front door a
    /// few moments later.</summary>
    public static class Shop
    {
        public const float Delivery = 1f;

        /// <summary>What an order would cost (with delivery).</summary>
        public static float Cost(IEnumerable<string> ids) => ids.Select(Food.Get).Where(i => i != null).Sum(i => i.price) + Delivery;

        /// <summary>I order these (ingredient ids): the game that keeps the books is asked.</summary>
        public static string OrderMine(List<string> ids)
        {
            ids = ids.Where(i => Food.Get(i) != null).Take(24).ToList();
            if (ids.Count == 0) return "Nothing in the basket.";
            var net = NetGame.Instance;
            if (Kitchen.Decides) return Order(net != null ? net.playerName : "Player", ids, 255);
            net.SendEnvelope(RelayProtocol.HostId, "wallet", new JObject { ["order"] = new JArray(ids.ToArray()) }.ToString(Formatting.None));
            return "Ordered.";
        }

        /// <summary>A trolley is back at the shop (the host takes it away; it stands in the row again).</summary>
        public static void TrolleyBack(string key)
        {
            var net = NetGame.Instance;
            if (net == null || !net.InRoom || net.IsHost) HouseLayout.Apply(new HouseLayout.State { key = key, id = "sm_trolley", present = false }, true);
            else net.SendEnvelope(RelayProtocol.HostId, "wallet", new JObject { ["trolley"] = key }.ToString(Formatting.None));
        }

        /// <summary>I pay for these at the shop (no delivery to pay): they are packed into paper bags at the till, or in
        /// the trolley I push.</summary>
        public static void BuyMine(List<string> ids, Vector3 at, Quaternion rot)
        {
            ids = ids.Where(i => Food.Get(i) != null).Take(60).ToList();
            if (ids.Count == 0) return;
            var net = NetGame.Instance;
            if (Kitchen.Decides) { Buy(net != null ? net.playerName : "Player", ids, 255, at, rot); return; }
            net.SendEnvelope(RelayProtocol.HostId, "wallet", new JObject { ["buy"] = new JArray(ids.ToArray()), ["at"] = new JArray(at.x, at.y, at.z), ["yaw"] = rot.eulerAngles.y }.ToString(Formatting.None));
        }

        public static string Buy(string name, List<string> ids, byte from, Vector3 at, Quaternion rot)
        {
            ids = ids.Where(i => Food.Get(i) != null).Take(60).ToList();
            float cost = ids.Select(Food.Get).Sum(i => i.price);
            string said;
            int bags = (ids.Count + PerBag - 1) / PerBag;
            if (ids.Count == 0) said = "Nothing in the basket.";
            else if (!Wallet.Spend(name, cost, "the supermarket (" + ids.Count + " things)")) said = "Not enough money: that comes to " + Food.Money(cost) + ".";
            else
            {
                said = "Paid " + Food.Money(cost) + $". Your shopping is packed in {(bags == 1 ? "a paper bag" : bags + " paper bags")}.";
                if (Kitchen.Instance != null) Kitchen.Instance.StartCoroutine(Deliver(ids, at, rot));
            }
            var net = NetGame.Instance;
            if (from != 255 && net != null && net.InRoom) net.SendEnvelope(from, "wallet", new JObject { ["said"] = said }.ToString(Formatting.None));
            else if (from == 255) Together.UI.Toasts.Say("coin", said, "wallet");
            Debug.Log($"[Shop] {name} at the corner shop: {said}");
            return said;
        }

        public static string Order(string name, List<string> ids, byte from)
        {
            ids = ids.Where(i => Food.Get(i) != null).Take(24).ToList();
            float cost = Cost(ids);
            string said;
            if (ids.Count == 0) said = "Nothing in the basket.";
            else if (!Wallet.Spend(name, cost, "groceries (" + ids.Count + " things)")) said = "Not enough money: that comes to " + Food.Money(cost) + ".";
            else
            {
                said = "Paid " + Food.Money(cost) + ". Your shopping will be at the front door in a moment.";
                if (Kitchen.Instance != null) Kitchen.Instance.StartCoroutine(Deliver(ids));
            }
            var net = NetGame.Instance;
            if (from != 255 && net != null && net.InRoom) net.SendEnvelope(from, "wallet", new JObject { ["said"] = said }.ToString(Formatting.None));
            return said;
        }

        public const int PerBag = 8;

        /// <summary>Shopping paid for at the shop: in paper bags side by side (three to a row), up to eight things in each.</summary>
        static System.Collections.IEnumerator Bag(List<string> ids, Vector3 at, Quaternion rot)
        {
            var prefab = Resources.Load<GameObject>("Catalogue/paper_bag");
            var box = prefab != null ? prefab.GetComponent<BoxCollider>() : null;
            Vector3 size = box != null ? box.size : new Vector3(0.3f, 0.36f, 0.17f);
            Vector3 right = rot * Vector3.right, fwd = rot * Vector3.forward;
            int bags = (ids.Count + PerBag - 1) / PerBag;
            int across = Mathf.Min(3, bags);
            for (int b = 0; b < bags; b++)
            {
                int col = b % across, row = b / across;
                Vector3 c = at + right * ((col - (across - 1) / 2f) * (size.x + 0.03f)) - fwd * (row * (size.z + 0.03f));
                var bagRot = rot * Quaternion.Euler(0, (b % 2 == 0 ? 1 : -1) * 3f, 0);
                HouseLayout.Apply(new HouseLayout.State { key = HouseLayout.NewKey(), id = "paper_bag", present = true, pos = c, rot = bagRot }, true);
                // in it: two by two, then a second layer (tall things stand up out of the top)
                var mine = ids.Skip(b * PerBag).Take(PerBag).ToList();
                for (int i = 0; i < mine.Count; i++)
                {
                    int layer = i / 4, cell = i % 4;
                    Vector3 p = c + right * ((cell % 2) - 0.5f) * size.x * 0.45f + fwd * ((cell / 2) - 0.5f) * size.z * 0.4f + Vector3.up * (0.012f + layer * size.y * 0.35f);
                    HouseLayout.Apply(new HouseLayout.State { key = HouseLayout.NewKey(), id = "food_" + mine[i], present = true, pos = p, rot = bagRot * Quaternion.Euler(0, (i * 37) % 30 - 15, 0) }, true);
                }
                yield return null;
            }
            Debug.Log($"[Shop] packed {ids.Count} things in {bags} paper bag{(bags == 1 ? "" : "s")} at {at}");
        }

        static System.Collections.IEnumerator Deliver(List<string> ids, Vector3? spot = null, Quaternion? turned = null)
        {
            if (spot != null) { yield return Bag(ids, spot.Value, turned ?? Quaternion.identity); yield break; }
            if (spot == null) yield return new WaitForSeconds(Application.isBatchMode ? 0.5f : 8f);
            Vector3 at; Quaternion rot;
            if (spot != null) { at = spot.Value; rot = turned ?? Quaternion.identity; }
            else Stock.DoorSpot(out at, out rot);
            string crateKey = HouseLayout.NewKey();
            HouseLayout.Apply(new HouseLayout.State { key = crateKey, id = "delivery_crate", present = true, pos = at, rot = rot }, true);
            yield return null;
            // the shopping, in rows in the crate (more than fills it goes on top)
            Vector3 right = rot * Vector3.right, fwd = rot * Vector3.forward;
            const int perRow = 4, rows = 3;
            for (int i = 0; i < ids.Count; i++)
            {
                int layer = i / (perRow * rows), cell = i % (perRow * rows);
                Vector3 p = at + right * ((cell % perRow) - (perRow - 1) / 2f) * 0.12f + fwd * ((cell / perRow) - (rows - 1) / 2f) * 0.1f + Vector3.up * (0.07f + layer * 0.12f);
                HouseLayout.Apply(new HouseLayout.State { key = HouseLayout.NewKey(), id = "food_" + ids[i], present = true, pos = p, rot = rot }, true);
            }
            if (spot != null) { Debug.Log($"[Shop] bagged {ids.Count} things at {at}"); yield break; }
            Games.Sounds.Play("ding", at, 0.7f, 0.8f);
            var net = NetGame.Instance;
            string words = "Your shopping is at the front door.";
            Together.UI.Toasts.Say("home", words, "wallet");
            if (net != null && net.InRoom) net.SendEnvelope(NetGame.Everyone, "wallet", new JObject { ["said"] = words }.ToString(Formatting.None));
            Debug.Log($"[Shop] delivered {ids.Count} things to {at}");
        }
    }
}
