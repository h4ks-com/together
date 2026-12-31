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
    /// still yours next time) and tells each player how theirs stands. Money can be sent to anyone the bank knows
    /// (friends who have been in the house, the AI companions), from the phone's Bank app or by a companion herself.
    /// </summary>
    public static class Wallet
    {
        [System.Serializable] public class Entry { public string name, why; public double amount; public string when; }
        // (a balance is kept in double precision and to the hundredth of a coin: a float can't count them past about ¢100,000)
        [System.Serializable] class Account { public string name; public double balance; public string lastAllowance; /// <summary>Who they share one account with (two who are married and have both said so: Love.Hearts).</summary>
        public string with; }
        [System.Serializable] class Saved { public List<Account> accounts = new List<Account>(); public List<Entry> log = new List<Entry>(); }

        public const float PocketMoney = 5f, StartingMoney = 20f;
        static Saved _books;
        // what the host last told me (when I am a guest)
        static double _mine;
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
            using var savingHere = Hitches.Took("saving", "the wallets"); try { File.WriteAllText(FilePath, JsonUtility.ToJson(Books, true)); }
            catch (System.Exception e) { Debug.LogWarning("[Wallet] couldn't save the wallets: " + e.Message); }
        }

        /// <summary>What somebody has (known only in the game that keeps the books).</summary>
        public static double Has(string name) => Of(name).balance;
        /// <summary>The account money comes out of and goes into for this name: their own, or the one they share.</summary>
        static Account Of(string name)
        {
            var a = Own(name);
            string with = Partner(name);
            return with == null || string.CompareOrdinal(name, with) <= 0 ? a : Own(with);
        }
        /// <summary>The account under this very name.</summary>
        static Account Own(string name)
        {
            var a = Books.accounts.Find(x => x.name == name);
            if (a == null) { a = new Account { name = name, balance = StartingMoney }; Books.accounts.Add(a); Note(name, StartingMoney, "a little to start with"); }
            return a;
        }
        public static string PartnerOf(string name) => Partner(name);
        /// <summary>Who shares one account with this name (null: nobody).</summary>
        static string Partner(string name)
        {
            var a = Books.accounts.Find(x => x.name == name);
            if (a == null || string.IsNullOrEmpty(a.with)) return null;
            var b = Books.accounts.Find(x => x.name == a.with);
            return b != null && b.with == name ? b.name : null;
        }
        const string SharedFrom = "one account with ";
        /// <summary>What came in and went out for this name, newest first: with a shared account, the other's too, from the day it was shared.</summary>
        static List<Entry> LogOf(string name)
        {
            string with = Partner(name);
            if (with == null) return Books.log.Where(e => e.name == name).Reverse().Take(30).ToList();
            int from = Books.log.FindLastIndex(e => e.name == with && e.why != null && e.why.StartsWith(SharedFrom, System.StringComparison.Ordinal));
            var list = new List<Entry>();
            for (int i = Books.log.Count - 1; i >= 0 && list.Count < 30; i--)
            {
                var e = Books.log[i];
                if (e.name == name) list.Add(e);
                else if (e.name == with && i > from) list.Add(new Entry { name = e.name, why = e.why + " (" + with + ")", amount = e.amount, when = e.when });
            }
            return list;
        }

        /// <summary>Two put their money together: one account from now on, whichever of them pays or is paid.</summary>
        public static void Share(string a, string b)
        {
            if (!Kitchen.Decides || string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b) || a == b) return;
            var A = Own(a); var B = Own(b);
            if (A.with == b && B.with == a) return;
            if (Partner(a) != null || Partner(b) != null) return;
            double sum = Pennies(A.balance + B.balance);
            Note(a, 0, SharedFrom + b + " from now on (" + Food.Money(A.balance) + " was yours)");
            Note(b, 0, SharedFrom + a + " from now on (" + Food.Money(B.balance) + " was yours)");
            A.with = b; B.with = a;
            var keep = Of(a); var other = keep == A ? B : A;
            keep.balance = sum; other.balance = 0;
            Debug.Log($"[Wallet] {a} and {b} share one account now: {Food.Money(sum)}");
            Save();
            TellName(a, null);
        }

        /// <summary>Two keep their money apart again: what there is is split evenly (an odd cent to the first).</summary>
        public static void Unshare(string a, string b)
        {
            if (!Kitchen.Decides || string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return;
            var A = Own(a); var B = Own(b);
            if (A.with != b || B.with != a) return;
            double sum = Of(a).balance, half = System.Math.Floor(sum * 100.0 / 2.0 + 0.0001) / 100.0;
            A.with = null; B.with = null;
            A.balance = Pennies(sum - half); B.balance = Pennies(half);
            Note(a, 0, "your own account again: " + Food.Money(A.balance) + " of the " + Food.Money(sum) + " you shared with " + b);
            Note(b, 0, "your own account again: " + Food.Money(B.balance) + " of the " + Food.Money(sum) + " you shared with " + a);
            Debug.Log($"[Wallet] {a} and {b} keep their money apart again: {Food.Money(A.balance)} and {Food.Money(B.balance)}");
            Save();
            TellJust(a, null); TellJust(b, null);
        }
        /// <summary>Money went from one person to another (the game that keeps the books).</summary>
        public static event System.Action<string, string> Sent;

        static void Note(string name, double amount, string why)
        {
            Books.log.Add(new Entry { name = name, amount = Pennies(amount), why = why, when = System.DateTime.Now.ToString("d MMM HH:mm", System.Globalization.CultureInfo.InvariantCulture) });
            if (Books.log.Count > 400) Books.log.RemoveRange(0, Books.log.Count - 400);
        }

        /// <summary>How much I have.</summary>
        public static double Mine => Kitchen.Decides ? Of(Me).balance : _mine;

        /// <summary>To the penny (prices are floats: 0.9 comes in as 0.89999998).</summary>
        static double Pennies(double pounds) => System.Math.Round(pounds, 2, System.MidpointRounding.AwayFromZero);
        /// <summary>What came in and went out lately (newest first).</summary>
        public static List<Entry> MyLog => Kitchen.Decides ? LogOf(Me) : _mineLog;

        /// <summary>The game that keeps the books: this person earned something.</summary>
        public static void Earn(string name, float pounds, string why)
        {
            if (!Kitchen.Decides || string.IsNullOrEmpty(name) || pounds <= 0) return;
            Of(name).balance = Pennies(Of(name).balance + pounds);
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
            if (a.balance + 0.001 < Pennies(pounds)) return false;
            a.balance = Pennies(a.balance - pounds);
            Note(name, -(double)pounds, why);
            Save();
            TellName(name, null);
            return true;
        }

        /// <summary>Pocket money, once on each day someone plays (the game that keeps the books checks as people arrive).</summary>
        public static void Daily(string name)
        {
            if (!Kitchen.Decides || string.IsNullOrEmpty(name)) return;
            var a = Own(name);      // (their own, even when the money is shared: each has their pocket money)
            string today = System.DateTime.Now.ToString("yyyy-MM-dd");
            if (a.lastAllowance == today) return;
            bool first = a.lastAllowance == null;
            a.lastAllowance = today;
            if (first) { Save(); TellName(name, null); return; }      // (the starting money is today's)
            Earn(name, PocketMoney, "pocket money");
        }

        static JObject About(string name, string toast)
        {
            var j = new JObject { ["n"] = name, ["bal"] = Of(name).balance, ["log"] = JArray.FromObject(LogOf(name)) };
            if (toast != null) j["toast"] = toast;
            j["people"] = new JArray(Books.accounts.Select(x => new JObject { ["n"] = x.name, ["ai"] = IsCompanion(x.name) }));
            return j;
        }

        static void TellName(string name, string toast)
        {
            TellJust(name, toast);
            string with = Partner(name);
            if (with != null) TellJust(with, null);      // (one account: theirs changed too)
        }
        static void TellJust(string name, string toast)
        {
            var net = NetGame.Instance;
            if (name == Me) { if (toast != null) Together.UI.Toasts.Say("coin", toast, "wallet"); Changed?.Invoke(); }
            else TellOnly(name, About(name, toast));
        }

        /// <summary>How someone's money stands goes to them alone (if they are here), never to the whole room.</summary>
        static void TellOnly(string name, JObject about)
        {
            var net = NetGame.Instance;
            if (net == null || !net.InRoom || !net.IsHost) return;
            byte id = net.IdOf(name);
            if (id != 0xFE && id != net.MyId) net.SendEnvelope(id, "wallet", about.ToString(Formatting.None));
        }

        /// <summary>The game that keeps the books: someone known by one name is now called another (the host's book of
        /// who is who saw the same computer come back with a new name). Their account and statement follow them; if
        /// they had an account under the new name already (it was theirs before), the two are put together.</summary>
        public static void Rename(string from, string to)
        {
            if (!Kitchen.Decides || string.IsNullOrEmpty(from) || string.IsNullOrEmpty(to) || from == to) return;
            Together.Ships.ShipBook.Rename(from, to);
            var a = Books.accounts.Find(x => x.name == from);
            if (a == null) return;
            var b = Books.accounts.Find(x => x.name == to);
            if (b == null) a.name = to;
            else
            {
                b.balance = Pennies(b.balance + a.balance);
                if (string.CompareOrdinal(a.lastAllowance ?? "", b.lastAllowance ?? "") > 0) b.lastAllowance = a.lastAllowance;
                Books.accounts.Remove(a);
            }
            foreach (var e in Books.log) if (e.name == from) e.name = to;
            foreach (var x in Books.accounts) if (x.with == from) x.with = to;
            Save();
            Debug.Log($"[Wallet] {from}'s account is now {to}'s: {Food.Money(Of(to).balance)}");
        }

        // ------------------------------------------------------------------ sending money to someone

        /// <summary>Money arrived from someone (in the game of the person it was sent to): who, how much, their note,
        /// and what I have now. The AI companions are told this way.</summary>
        public static event System.Action<string, double, string, double> Received;

        /// <summary>The most that can be sent at once.</summary>
        public const double MostAtOnce = 1000000000;

        static List<string> _known = new List<string>();
        static HashSet<string> _knownAi = new HashSet<string>();
        static readonly Dictionary<string, System.Threading.Tasks.TaskCompletionSource<(bool, string)>> _sending = new Dictionary<string, System.Threading.Tasks.TaskCompletionSource<(bool, string)>>();

        static bool IsCompanion(string name)
        {
            if (!Kitchen.Decides) return _knownAi.Contains(name);
            try { return Together.AI.AiSpawner.Names().Any(n => string.Equals((n ?? "").Trim(), name, System.StringComparison.OrdinalIgnoreCase)); }
            catch (System.Exception) { return false; }
        }

        public struct Payee { public string name; public bool here, ai; }

        /// <summary>Who I can send money to: everyone in the room, and everyone the bank knows (friends who have been in
        /// the house before, companions who have been here); not me. People here first, then by name.</summary>
        public static List<Payee> People()
        {
            var net = NetGame.Instance;
            var here = net != null && net.InRoom ? net.Players.Select(p => p.Value).ToList() : new List<string>();
            var names = new List<string>(here);
            names.AddRange(Kitchen.Decides ? Books.accounts.Select(a => a.name) : _known);
            return names.Where(n => !string.IsNullOrWhiteSpace(n) && n != Me).Distinct(System.StringComparer.OrdinalIgnoreCase)
                .Select(n => new Payee { name = n, here = here.Contains(n), ai = IsCompanion(n) })
                .OrderBy(p => p.here ? 0 : 1).ThenBy(p => p.name, System.StringComparer.OrdinalIgnoreCase).ToList();
        }

        /// <summary>The game that keeps the books: move money from one person to another. Whether it went, and what to
        /// tell the sender.</summary>
        public static (bool ok, string said) Send(string from, string to, double pounds, string note)
        {
            if (!Kitchen.Decides || string.IsNullOrEmpty(from)) return (false, "The bank isn't answering.");
            // who: anyone in the room or known to the bank (as the sender would see them)
            string who = (to ?? "").Trim();
            var net = NetGame.Instance;
            var known = Books.accounts.Select(a => a.name).ToList();
            if (net != null && net.InRoom) known.AddRange(net.Players.Select(p => p.Value));
            who = known.FirstOrDefault(n => string.Equals(n, who, System.StringComparison.OrdinalIgnoreCase))
                ?? known.FirstOrDefault(n => who.Length > 0 && n.StartsWith(who, System.StringComparison.OrdinalIgnoreCase));
            if (who == null) return (false, $"The bank doesn't know anyone called {(string.IsNullOrWhiteSpace(to) ? "that" : to.Trim())}.");
            if (string.Equals(who, from, System.StringComparison.OrdinalIgnoreCase)) return (false, "That's your own account.");
            pounds = Pennies(pounds);
            if (double.IsNaN(pounds) || pounds < 0.01) return (false, "Send at least ¢0.01.");
            if (pounds > MostAtOnce) return (false, "That's more than the bank sends at once (" + Food.Money(MostAtOnce) + ").");
            note = (note ?? "").Trim();
            if (note.Length > 80) note = note.Substring(0, 80).TrimEnd() + "…";
            var a = Of(from);
            if (a.balance + 0.001 < pounds) return (false, $"Not enough money: you have {Food.Money(a.balance)}.");
            var b = Of(who);
            if (a == b) return (false, $"You and {who} share one account already.");
            a.balance = Pennies(a.balance - pounds);
            b.balance = Pennies(b.balance + pounds);
            string with = note.Length > 0 ? ": " + note : "";
            Note(from, -pounds, "to " + who + with);
            Note(who, pounds, "from " + from + with);
            Save();
            Debug.Log($"[Wallet] {from} sent {who} {Food.Money(pounds)}{(note.Length > 0 ? " (\"" + note + "\")" : "")}; {from} has {Food.Money(a.balance)}, {who} has {Food.Money(b.balance)}");
            // both are told (the one it went to gets a note on screen, and companions hear of it)
            TellName(from, null);
            string toast = $"{from} sent you {Food.Money(pounds)}{(note.Length > 0 ? ": \"" + note + "\"" : "")}";
            if (who == Me)
            {
                Together.UI.Toasts.Say("coin", toast, "wallet");
                Received?.Invoke(from, pounds, note, b.balance);
                Changed?.Invoke();
            }
            else
            {
                var j = About(who, toast);
                j["got"] = new JObject { ["from"] = from, ["amount"] = pounds, ["note"] = note };
                TellOnly(who, j);
            }
            bool there = who == Me || (net != null && net.InRoom && net.Players.Any(p => p.Value == who));
            try { Sent?.Invoke(from, who); } catch (System.Exception e) { Debug.LogWarning("[Wallet] " + e.Message); }
            return (true, $"Sent {Food.Money(pounds)} to {who}." + (there ? "" : $" It's in {who}'s account for when they're next here."));
        }

        /// <summary>I send money to someone: on the game that keeps the books straight away, from a guest's game by
        /// asking the host (the answer comes back, or after a few seconds a word that the bank isn't answering).</summary>
        public static System.Threading.Tasks.Task<(bool ok, string said)> SendMine(string to, double pounds, string note)
        {
            if (Kitchen.Decides) return System.Threading.Tasks.Task.FromResult(Send(Me, to, pounds, note));
            var net = NetGame.Instance;
            if (net == null || !net.InRoom) return System.Threading.Tasks.Task.FromResult((false, "The bank isn't answering."));
            string rid = System.Guid.NewGuid().ToString("N").Substring(0, 12);
            var wait = new System.Threading.Tasks.TaskCompletionSource<(bool, string)>(System.Threading.Tasks.TaskCreationOptions.RunContinuationsAsynchronously);
            _sending[rid] = wait;
            net.SendEnvelope(RelayProtocol.HostId, "wallet", new JObject { ["send"] = new JObject { ["to"] = to, ["amount"] = pounds, ["note"] = note ?? "", ["rid"] = rid } }.ToString(Formatting.None));
            System.Threading.Tasks.Task.Delay(8000).ContinueWith(_ => { if (wait.TrySetResult((false, "The bank didn't answer: nothing was sent."))) Together.Phone.MainThread.Run(() => _sending.Remove(rid)); });
            return wait.Task;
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
            Together.Build.Property.Share(id);      // who owns which rooms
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
            if (h["boxes"] is JArray boxes)
            {
                if (net != null && net.IsHost) Flatpack.Order(net.NameOf(from) ?? "Someone", net.PrintOfPlayer(from), boxes.Select(x => (string)x).ToList(), from);
                return;
            }
            if (h["builddo"] is JObject bd) { Together.Build.Property.Request(from, bd); return; }
            if (h["paintdo"] is JObject pd) { Together.Build.Property.PaintRequest(from, pd); return; }
            if (h["property"] is JArray prop) { if (from == RelayProtocol.HostId) Together.Build.Property.Heard(prop); return; }
            if (h["street"] is JValue street && h["at"] is JArray sa && sa.Count == 3)
            {
                if (net != null && net.IsHost) Shop.Street(net.NameOf(from) ?? "Someone", (string)street, (int?)h["n"] ?? 0, from, new Vector3((float)sa[0], (float)sa[1], (float)sa[2]), Quaternion.Euler(0, (float?)h["yaw"] ?? 0, 0));
                return;
            }
            if (h["buy"] is JArray buy && h["at"] is JArray ba && ba.Count == 3)
            {
                Vector3? fl = h["fl"] is JArray fa && fa.Count == 3 ? new Vector3((float)fa[0], (float)fa[1], (float)fa[2]) : (Vector3?)null;
                if (net != null && net.IsHost) Shop.Buy(net.NameOf(from) ?? "Someone", buy.Select(x => (string)x).ToList(), from, new Vector3((float)ba[0], (float)ba[1], (float)ba[2]), Quaternion.Euler(0, (float?)h["yaw"] ?? 0, 0), fl);
                return;
            }
            if (h["bag"] is JValue bag) { if (net != null && net.IsHost) Shop.Bag(net.NameOf(from) ?? "Someone", (string)bag, (string)h["place"], from); return; }
            if (h["trolley"] != null)
            {
                // a trolley brought back to the shop: it goes back in the row
                if (net != null && net.IsHost) HouseLayout.Apply(new HouseLayout.State { key = (string)h["trolley"], id = "sm_trolley", present = false }, true);
                return;
            }
            if (h["send"] is JObject send)
            {
                // a guest sends money to someone: the host's books move it, and say back how it went
                if (net == null || !net.IsHost) return;
                var (ok, words) = Send(net.NameOf(from) ?? "Someone", (string)send["to"], (double?)send["amount"] ?? 0, (string)send["note"]);
                net.SendEnvelope(from, "wallet", new JObject { ["sent"] = (string)send["rid"], ["ok"] = ok, ["said"] = words }.ToString(Formatting.None));
                return;
            }
            if (h["sent"] != null)
            {
                // the host's answer to money I sent
                if (_sending.TryGetValue((string)h["sent"], out var wait)) { _sending.Remove((string)h["sent"]); wait.TrySetResult(((bool?)h["ok"] ?? false, (string)h["said"])); }
                return;
            }
            if (h["said"] != null) { Together.UI.Toasts.Say("coin", (string)h["said"], "wallet"); if (from == RelayProtocol.HostId && h["bagged"] != null && (string)h["bagged"] is string mine) Shop.Bagged(mine); return; }
            if (from != RelayProtocol.HostId) return;
            if (h["people"] is JArray people)
            {
                _known = people.Select(x => (string)x["n"]).Where(x => !string.IsNullOrEmpty(x)).ToList();
                _knownAi = new HashSet<string>(people.Where(x => (bool?)x["ai"] == true).Select(x => (string)x["n"]));
            }
            if ((string)h["n"] != Me) { Changed?.Invoke(); return; }
            _mine = (double?)h["bal"] ?? 0.0;
            _mineLog = h["log"] is JArray log ? log.ToObject<List<Entry>>() : new List<Entry>();
            if (h["toast"] != null) Together.UI.Toasts.Say("coin", (string)h["toast"], "wallet");
            if (h["got"] is JObject got)
            {
                // money from someone (a companion is told, as her phone would tell her)
                Debug.Log($"[Wallet] {(string)got["from"]} sent me {Food.Money((double?)got["amount"] ?? 0)}; I have {Food.Money(_mine)}");
                Received?.Invoke((string)got["from"], (double?)got["amount"] ?? 0, (string)got["note"], _mine);
            }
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
        /// the trolley I push; what is too big for a bag (a chair, a lamp) stands on the floor near `floor`.</summary>
        public static void BuyMine(List<string> ids, Vector3 at, Quaternion rot, Vector3? floor = null)
        {
            ids = ids.Where(i => Wares.Get(i) != null).Take(60).ToList();
            if (ids.Count == 0) return;
            var net = NetGame.Instance;
            if (Kitchen.Decides) { Buy(net != null ? net.playerName : "Player", ids, 255, at, rot, floor); return; }
            var j = new JObject { ["buy"] = new JArray(ids.ToArray()), ["at"] = new JArray(at.x, at.y, at.z), ["yaw"] = rot.eulerAngles.y };
            if (floor.HasValue) j["fl"] = new JArray(floor.Value.x, floor.Value.y, floor.Value.z);
            net.SendEnvelope(RelayProtocol.HostId, "wallet", j.ToString(Formatting.None));
        }

        /// <summary>I buy one thing where nothing can be set down (the market under the sea): paid, and into my inventory.</summary>
        public static void BagMine(string id, string place)
        {
            var net = NetGame.Instance; if (Kitchen.Decides) { Bag(net != null ? net.playerName : "Player", id, place, 255); return; }
            net.SendEnvelope(RelayProtocol.HostId, "wallet", new JObject { ["bag"] = id, ["place"] = place }.ToString(Formatting.None));
        }
        public static bool Bag(string name, string id, string place, byte from)
        {
            var w = Wares.Get(id); if (w == null) return false; bool ok = Wallet.Spend(name, w.price, string.IsNullOrEmpty(place) ? "a market" : place); string said = ok ? $"Paid {Food.Money(w.price)} for the {w.name}. It is in your inventory." : $"The {w.name} is {Food.Money(w.price)}, and that is more than you have.";
            if (from == 255) { Together.UI.Toasts.Say("coin", said, "wallet"); if (ok) Bagged(id); }
            else { var net = NetGame.Instance; var j = new JObject { ["said"] = said }; if (ok) j["bagged"] = id; if (net != null && net.InRoom) net.SendEnvelope(from, "wallet", j.ToString(Formatting.None)); }
            Debug.Log($"[Shop] {name}: {said}"); return ok;
        }
        /// <summary>In the buyer's own game: here it is. A tail goes straight on.</summary>
        public static void Bagged(string id)
        {
            var w = Wares.Get(id); var me = Together.Media.Radio.LocalPlayer(); if (w == null || me == null || !Together.Player.Inventory.Add(new Together.Player.Inventory.Entry { id = w.model, key = "", label = "" })) return;
            if (!Together.Wear.Wearables.IsTail(w.model)) return; string no = Together.Player.Inventory.Wear(Together.Player.Inventory.Count - 1, me); if (no != null) Debug.Log("[Shop] the tail is in the inventory: " + no);
        }

        /// <summary>One thing out of a machine or an honor box along a village's lanes (Town/StreetSeller.cs).</summary>
        public static void StreetMine(string kind, int n, Vector3 at, Quaternion rot)
        {
            var net = NetGame.Instance; if (Kitchen.Decides) { Street(net != null ? net.playerName : "Player", kind, n, 255, at, rot); return; }
            net.SendEnvelope(RelayProtocol.HostId, "wallet", new JObject { ["street"] = kind, ["n"] = n, ["at"] = new JArray(at.x, at.y, at.z), ["yaw"] = rot.eulerAngles.y }.ToString(Formatting.None));
        }
        public static string Street(string name, string kind, int n, byte from, Vector3 at, Quaternion rot)
        {
            var (w, price, place) = Together.Town.StreetSeller.Next(kind, n); if (w == null) return null; string said;
            if (!Wallet.Spend(name, price, place)) said = $"The {w.name} is {Food.Money(price)}, and that is more than you have.";
            else { said = $"Paid {Food.Money(price)} at {place}."; if (Kitchen.Instance != null) Kitchen.Instance.StartCoroutine(StandOut(new List<string> { w.id }, at, rot)); }
            var net = NetGame.Instance; if (from != 255 && net != null && net.InRoom) net.SendEnvelope(from, "wallet", new JObject { ["said"] = said }.ToString(Formatting.None)); else if (from == 255) Together.UI.Toasts.Say("coin", said, "wallet");
            Debug.Log($"[Shop] {name}: {said}"); return said;
        }

        public static string Buy(string name, List<string> ids, byte from, Vector3 at, Quaternion rot, Vector3? floor = null)
        {
            ids = ids.Where(i => Wares.Get(i) != null).Take(60).ToList();
            float cost = ids.Select(Wares.Get).Sum(i => i.price);
            var bagged = ids.Where(i => Wares.Get(i).Bagged).ToList();
            var loose = ids.Where(i => !Wares.Get(i).Bagged).ToList();
            string said;
            int bags = (bagged.Count + PerBag - 1) / PerBag;
            if (ids.Count == 0) said = "Nothing in the basket.";
            else if (!Wallet.Spend(name, cost, "the supermarket (" + ids.Count + " things)")) said = "Not enough money: that comes to " + Food.Money(cost) + ".";
            else
            {
                string packed = bags == 0 ? "" : $" Your shopping is packed in {(bags == 1 ? "a paper bag" : bags + " paper bags")}.";
                string carried = loose.Count == 0 ? "" : loose.Count == 1 ? $" The {Wares.Get(loose[0]).name} is beside you, to carry home." : $" The {Join(loose.Select(i => Wares.Get(i).name).ToList())} are beside you, to carry home.";
                said = "Paid " + Food.Money(cost) + "." + packed + carried;
                if (Kitchen.Instance != null)
                {
                    if (bagged.Count > 0) Kitchen.Instance.StartCoroutine(Deliver(bagged, at, rot));
                    if (loose.Count > 0) Kitchen.Instance.StartCoroutine(StandOut(loose, floor ?? at, rot));
                }
            }
            var net = NetGame.Instance;
            if (from != 255 && net != null && net.InRoom) net.SendEnvelope(from, "wallet", new JObject { ["said"] = said }.ToString(Formatting.None));
            else if (from == 255) Together.UI.Toasts.Say("coin", said, "wallet");
            Debug.Log($"[Shop] {name} at the supermarket: {said}");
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

        static string Join(List<string> l) => l.Count <= 1 ? string.Join("", l) : string.Join(", ", l.Take(l.Count - 1)) + " and " + l[l.Count - 1];

        /// <summary>Things too big for a bag, stood on free floor near a point (each where nothing else is), facing the way
        /// the customer faces.</summary>
        static System.Collections.IEnumerator StandOut(List<string> ids, Vector3 near, Quaternion rot)
        {
            var taken = new List<(Vector3 at, float r)>();
            foreach (var id in ids)
            {
                var w = Wares.Get(id);
                Physics.SyncTransforms();
                var spot = FreeFloor(near, w.size, taken);
                taken.Add((spot, Mathf.Max(w.size.x, w.size.z) * 0.5f + 0.1f));
                HouseLayout.Apply(new HouseLayout.State { key = HouseLayout.NewKey(), id = w.model, present = true, pos = spot, rot = rot }, true);
                yield return null;
            }
            Debug.Log($"[Shop] {ids.Count} thing{(ids.Count == 1 ? "" : "s")} too big for a bag stood out near {near}: {string.Join(", ", ids)}");
        }

        /// <summary>The nearest bit of floor (at `near`'s height) round a point with room for something this size: nothing
        /// solid there, and not where something just put down stands.</summary>
        public static Vector3 FreeFloor(Vector3 near, Vector3 size, List<(Vector3 at, float r)> taken = null)
        {
            float r0 = Mathf.Max(size.x, size.z) * 0.5f;
            var half = new Vector3(size.x * 0.5f + 0.06f, size.y * 0.5f, size.z * 0.5f + 0.06f);
            for (float ring = 0.7f; ring < 3.2f; ring += 0.3f)
                for (int k = 0; k < 16; k++)
                {
                    float a = k * Mathf.PI * 2f / 16f;
                    var p = near + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (ring + r0);
                    if (!Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, out var floor, 0.8f, ~0, QueryTriggerInteraction.Ignore) || Mathf.Abs(floor.point.y - near.y) > 0.08f) continue;
                    p.y = floor.point.y;
                    if (taken != null && taken.Any(t => (new Vector2(t.at.x - p.x, t.at.z - p.z)).magnitude < t.r + r0 + 0.1f)) continue;
                    if (Physics.CheckBox(p + Vector3.up * (half.y + 0.03f), half, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)) continue;
                    return p;
                }
            return near;
        }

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
                    HouseLayout.Apply(new HouseLayout.State { key = HouseLayout.NewKey(), id = Wares.Get(mine[i])?.model ?? "food_" + mine[i], present = true, pos = p, rot = bagRot * Quaternion.Euler(0, (i * 37) % 30 - 15, 0) }, true);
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
