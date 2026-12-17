using System.Collections;
using System.Linq;
using Together.Build;
using Together.Fly;
using Together.Net;
using Together.Phone;
using Together.World;
using UnityEngine;

namespace Together.Player
{
    /// <summary>-tg-reweartest host|guest|guest2: what you have on stays on when you leave (Player/WornSave.cs); silent, the
    /// house is not saved. The host lays out running shoes, comet gloves and angel wings; the guest puts them on with a
    /// jacket, leaves the room and comes back (all four back on), then quits; the host puts the gloves on meanwhile;
    /// the guest starts again (guest2) and gets the other three back, told the gloves are on someone else. Last, the host's
    /// own house: the gloves go away and come back on when it "arrives" again.</summary>
    public class RewearTest : MonoBehaviour
    {
        public static string Role() { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-tg-reweartest"); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        int _bad; string _role, _told; FirstPersonController me; NetGame net;
        void Say(bool ok, string s) { if (!ok) _bad++; Debug.Log($"[Rewear] {_role} {(ok ? "ok" : "WRONG")}: {s}"); }
        static Placed P(string k) => k != null && Placed.All.TryGetValue(k, out var p) ? p : null;
        IEnumerator Until(System.Func<bool> so, float s) { float b = Time.time; while (!so() && Time.time - b < s) yield return null; }
        void Tell(string s) => net.SendEnvelope(NetGame.Everyone, "reweartest", s);
        static System.Collections.Generic.List<string> List => PhoneHub.Instance.Data.S.settings.worn;
        static int Saved(string house) => List.Count(l => l.StartsWith(house + "\t"));
        string Wearing() => $"shoes {(me.Feet != null ? me.Feet.placed.catalogueId : "none")}, gloves {(me.Gloved != null ? "on" : "none")}, wings {(me.Worn != null ? me.Worn.placed.catalogueId : "none")}, jacket {(Jacket() != null ? Jacket().id : "none")}";
        Jacket Jacket() => Wardrobe.Instance != null ? Wardrobe.Instance.WornBy(net.MyId) : null;

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; _role = Role(); if (_role == "guest2") WornSave.GiveUpAfter = 15f;
            yield return Until(() => PhoneHub.Instance != null && PhoneHub.Instance.Data != null, 20);
            if (_role != "guest2") { List.Clear(); PhoneHub.Instance.Data.Dirty(); WornSave.TestArrive(); }      // (test players' own phone data, before joining)
            yield return new WaitForSeconds(9f);
            me = Media.Radio.LocalPlayer(); net = NetGame.Instance; NetGame.AutoWalkPaused = true; me.GetComponent<CharacterController>().enabled = true; me.aiDriven = true;
            net.EnvelopeReceived += (f, k, t, _) => { if (k == "reweartest") _told = t; };
            yield return Until(() => net.InRoom && net.Others.Any(), 60);
            var h = StreetDoc.Home; var spot = PlanDoc.World((h.x0 + h.x1) / 2, Mathf.Min(h.y0, h.y1) - 9f, 0.4f);
            me.Warp(spot + (_role == "host" ? Vector3.zero : Vector3.left * 2f)); yield return new WaitForSeconds(2f);
            if (_role == "guest") Tell("ready");
            yield return _role == "host" ? Host(spot) : _role == "guest" ? Guest() : Guest2();
            Debug.Log($"[Rewear] {_role} finished: {(_bad == 0 ? "everything right" : _bad + " wrong")}");
            if (_role == "guest") { yield return new WaitForSeconds(1f); Application.Quit(); }
        }

        IEnumerator Next(float s) { _told = null; yield return Until(() => _told != null, s); }

        IEnumerator Host(Vector3 spot)
        {
            yield return Until(() => _told == "ready", 60);
            string[] ids = { "shoes_swift", "gloves_comet", "wings_angel" }; var keys = new string[3]; var at = new Vector3[3];
            for (int i = 0; i < 3; i++)
            {
                keys[i] = HouseLayout.NewKey(); at[i] = spot + Vector3.right * (2f + i * 1.2f);
                net.SendHandPlace(new HouseLayout.State { key = keys[i], id = ids[i], present = true, pos = at[i], rot = Quaternion.identity });
            }
            yield return new WaitForSeconds(2f); _told = null; Tell("keys|" + string.Join("|", keys));
            bool Free(int i) { var p = P(keys[i]); var u = p != null ? p.GetComponent<IUsable>() : null;
                bool taken = u is Shoes s ? s.Taken : u is Gloves g ? g.Taken : u is Wings w && w.Taken;
                return p != null && !taken && (HouseLayout.Current(keys[i]).pos - at[i]).magnitude < 0.3f && p.GetComponentsInChildren<Collider>().Any(c => c.enabled); }
            bool OnThem(int i) { var u = P(keys[i])?.GetComponent<IUsable>(); return u is Shoes s ? s.Taken && me.Feet != s : u is Gloves g ? g.Taken && me.Gloved != g : u is Wings w && w.Taken && me.Worn != w; }
            string All(System.Func<int, bool> f) => string.Join(", ", Enumerable.Range(0, 3).Select(i => $"{ids[i]} {(f(i) ? "yes" : "NO")}"));

            yield return Until(() => _told == "wearing", 40); yield return new WaitForSeconds(1.5f);
            Say(Enumerable.Range(0, 3).All(OnThem), "the guest has them on: " + All(OnThem));
            yield return Next(30); Say(_told == "leaving", "the guest leaves the room: " + _told);
            yield return Until(() => !net.Others.Any(), 15); yield return new WaitForSeconds(3f);
            Say(Enumerable.Range(0, 3).All(Free), "while they are away the things lie free where they were put on: " + All(Free));
            yield return Until(() => net.Others.Any(), 40); yield return Until(() => _told == "back", 40); yield return new WaitForSeconds(1.5f);
            Say(Enumerable.Range(0, 3).All(OnThem), "the guest came back wearing them again: " + All(OnThem));
            yield return Until(() => _told == "quitting", 30);
            yield return Until(() => !net.Others.Any(), 20); yield return new WaitForSeconds(3f);
            Say(Enumerable.Range(0, 3).All(Free), "after the guest quit the things lie free where they were put on: " + All(Free));
            var gloves = P(keys[1]).GetComponent<Gloves>(); me.GlovesOn(gloves); yield return new WaitForSeconds(1f);
            Say(me.Gloved == gloves, "I put the gloves on while they are away");
            yield return Until(() => net.Others.Any(), 90); yield return Until(() => _told == "back2", 60); yield return new WaitForSeconds(1.5f);
            Say(OnThem(0) && OnThem(2) && me.Gloved == gloves, $"the guest started again and has the shoes and wings back; I still have the gloves: shoes {OnThem(0)}, wings {OnThem(2)}, gloves on me {me.Gloved == gloves}");
            Say(List.Any(l => l == $"mine\tp\t{keys[1]}\tgloves_comet"), "my own house remembers my gloves: " + string.Join(" / ", List.Select(l => l.Replace("\t", " "))));
            WornSave.LastSaid = ""; me.GlovesGone(); WornSave.TestArrive(); yield return new WaitForSeconds(1f);      // (as when the game closes and starts again)
            Say(me.Gloved == null && !gloves.Taken && List.Any(l => l.Contains(keys[1])), "the gloves went away from me, still remembered");
            yield return Until(() => me.Gloved == gloves, 12); yield return new WaitForSeconds(0.6f);
            Say(me.Gloved == gloves && WornSave.LastSaid.Contains("comet gloves"), $"arriving in my own house again, the gloves are back on: {me.Gloved == gloves}; told \"{WornSave.LastSaid}\"");
            Tell("end");
        }

        IEnumerator Guest()
        {
            yield return Until(() => _told != null && _told.StartsWith("keys|"), 40); if (_told == null) { Say(false, "the host sent nothing"); yield break; } var keys = _told.Split('|').Skip(1).ToArray(); yield return new WaitForSeconds(1f);
            foreach (var k in keys) P(k)?.GetComponent<IUsable>()?.Use(me);
            var j = Wardrobe.Instance != null ? Wardrobe.Instance.jackets.FirstOrDefault(x => x != null && x.OnRail) : null;
            if (j != null) net.RequestWear(j);
            yield return new WaitForSeconds(3f);
            string house = WornSave.House;
            Say(me.Feet != null && me.Gloved != null && me.Worn != null && (j == null || Jacket() == j), "I put on " + Wearing());
            Say(house == "room:ann" && Saved(house) == (j != null ? 4 : 3), $"remembered for {house}: {Saved(house)}");
            Tell("wearing"); yield return new WaitForSeconds(3f);
            Tell("leaving"); yield return new WaitForSeconds(0.8f); net.Leave(); yield return new WaitForSeconds(5f);
            Say(me.Feet == null && me.Gloved == null && me.Worn == null, "out of the room, in my own house, nothing of theirs on me: " + Wearing());
            Say(Saved("room:ann") == (j != null ? 4 : 3) && Saved("mine") == 0, $"still remembered: {Saved("room:ann")} for their house, {Saved("mine")} for mine");
            WornSave.LastSaid = ""; net.Join(); yield return Until(() => net.InRoom && net.Others.Any(), 40);
            yield return Until(() => me.Feet != null && me.Gloved != null && me.Worn != null && (j == null || Jacket() == j), 25); yield return new WaitForSeconds(0.6f);
            Say(me.Feet != null && me.Gloved != null && me.Worn != null && (j == null || Jacket() == j), "back in the room, all on again: " + Wearing());
            Say(WornSave.LastSaid.Contains("You still have on"), $"told \"{WornSave.LastSaid}\"");
            Tell("back"); yield return new WaitForSeconds(4f); Tell("quitting"); yield return new WaitForSeconds(1f);
        }

        IEnumerator Guest2()
        {
            Say(Saved("room:ann") >= 3, "started again; my phone remembers " + Saved("room:ann") + " things for their house");
            yield return Until(() => WornSave.LastSaid.Contains("Not put back on"), 30); yield return new WaitForSeconds(0.5f);
            bool jacketBack = Jacket() != null;
            Say(me.Feet != null && me.Worn != null && me.Gloved == null, "the shoes and wings are back on, not the gloves: " + Wearing() + $" (jacket {(jacketBack ? "back" : "NOT back")})");
            Say(jacketBack, "the jacket is back on");
            Say(WornSave.LastSaid.Contains("comet gloves are on someone else"), $"told \"{WornSave.LastSaid}\"");
            yield return new WaitForSeconds(1f);
            Say(Saved("room:ann") == 3 && !List.Any(l => l.Contains("gloves")), "now it remembers what is really on: " + string.Join(" / ", List.Select(l => l.Replace("\t", " "))));
            Tell("back2"); yield return Until(() => _told == "end", 40); Say(_told == "end", "the host finished");
        }
    }
}
