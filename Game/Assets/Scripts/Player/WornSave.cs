using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Fly;
using Together.Net;
using Together.Phone;
using Together.World;
using UnityEngine;

namespace Together.Player
{
    /// <summary>What you have on stays on when you leave. The shoes, gloves, wings and jacket you wear are remembered in
    /// your phone data, for the house you wore them in ("mine", or the room of the host you were with), and put back on
    /// you when you come back to that house, if they are still lying free: nobody else wearing them, holding them or
    /// keeping them in their inventory. Companions and every other player work the same way, each in their own game.
    /// While you are away they lie where you put them on.</summary>
    public static class WornSave
    {
        /// <summary>True while things are being put back on: no how-to toasts for them.</summary>
        public static bool Quiet;
        public static string LastSaid = "";         // (for the test)

        const float Settle = 3f;
        public static float GiveUpAfter = 60f;      // (shorter in the test)
        /// <summary>For the test: act as if I had just arrived.</summary>
        public static void TestArrive() { _house = null; }
        static bool _hooked, _quitting, _restoring;
        static string _house; static object _data; static float _arrived, _next;
        static readonly HashSet<string> _done = new HashSet<string>(), _asked = new HashSet<string>();
        static readonly List<string> _back = new List<string>(), _untold = new List<string>(); static float _firstUntold;
        static readonly Dictionary<string, string> _why = new Dictionary<string, string>();

        struct Entry { public string house, kind, key, id; }
        static Entry Read(string line) { var p = (line ?? "").Split('\t'); return new Entry { house = p.Length > 0 ? p[0] : "", kind = p.Length > 1 ? p[1] : "", key = p.Length > 2 ? p[2] : "", id = p.Length > 3 ? p[3] : "" }; }
        static string Line(string house, string kind, string key, string id) => house + "\t" + kind + "\t" + key + "\t" + id;

        /// <summary>Which house I am in: my own (alone or hosting), or the room of the host I joined.</summary>
        public static string House
        {
            get { var n = NetGame.Instance; return n != null && n.InRoom && !n.IsHost ? "room:" + (n.HostName ?? "").Trim().ToLowerInvariant() : "mine"; }
        }

        static int MyWearerId { get { var n = NetGame.Instance; return n != null && n.InRoom ? n.MyId : 0; } }

        /// <summary>Every frame (Kitchen): remember what I have on; on arriving in a house, put back on what I had on there.</summary>
        public static void Tick()
        {
            if (!_hooked) { _hooked = true; Application.quitting += () => _quitting = true; }
            if (_quitting || Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.5f;
            var me = Media.Radio.LocalPlayer(); var data = PhoneHub.Instance != null ? PhoneHub.Instance.Data : null;
            if (me == null || data == null) return;
            var list = data.S.settings.worn ??= new List<string>();
            string h = House;
            if (h != _house || data != _data)      // arrived: a new house, or my own phone data has just been read
            {
                _house = h; _data = data; _arrived = Time.unscaledTime;
                _done.Clear(); _asked.Clear(); _back.Clear(); _why.Clear(); _untold.Clear();
                _restoring = list.Any(l => Read(l).house == h);
                if (_restoring) Debug.Log($"[Worn] arrived in {h}: putting back on {string.Join(", ", list.Select(Read).Where(e => e.house == h).Select(e => e.id))}");
                return;
            }
            if (_restoring) { Restore(me, list, h); return; }
            if (Time.unscaledTime - _arrived < Settle) return;      // (the last house may still be going away)
            Remember(me, list, h, data);
        }

        static void Remember(FirstPersonController me, List<string> list, string h, PhoneData data)
        {
            var now = list.Where(l => Read(l).house != h).ToList();
            foreach (var p in Inventory.Worn(me)) if (!string.IsNullOrEmpty(p.key)) now.Add(Line(h, "p", p.key, p.catalogueId));
            var j = Wardrobe.Instance != null ? Wardrobe.Instance.WornBy(MyWearerId) : null;
            if (j != null) now.Add(Line(h, "j", j.id, j.id));
            if (now.SequenceEqual(list)) return;
            list.Clear(); list.AddRange(now); data.Dirty(); data.SaveIfDirty(true);
            Debug.Log($"[Worn] remembered for {h}: {string.Join(", ", now.Select(Read).Where(e => e.house == h).Select(e => e.id))}");
        }

        static void Restore(FirstPersonController me, List<string> list, string h)
        {
            float since = Time.unscaledTime - _arrived;
            if (since < Settle) return;          // let the house and the others' news come in first
            var left = list.Select(Read).Where(e => e.house == h && !_done.Contains(e.key)).ToList();
            foreach (var e in left)
            {
                string r = e.kind == "j" ? TryJacket(me, e) : TryThing(me, e);
                if (r == null) { _done.Add(e.key); _back.Add(NameOf(e)); if (_untold.Count == 0) _firstUntold = Time.unscaledTime; _untold.Add(NameOf(e)); }
                else if (r == "skip") _done.Add(e.key);
                else _why[e.key] = r;        // (tried again until GiveUp; the last reason is the one told)
            }
            left = list.Select(Read).Where(e => e.house == h && !_done.Contains(e.key)).ToList();
            if (_untold.Count > 0 && (left.Count == 0 || Time.unscaledTime - _firstUntold > 2f))      // (one toast, even if the jacket comes a moment later)
            { Tell(me, "You still have on " + And(_untold.Select(The)) + ".", "coin"); _untold.Clear(); }
            if (left.Count > 0 && since < GiveUpAfter) return;
            if (_untold.Count > 0) { Tell(me, "You still have on " + And(_untold.Select(The)) + ".", "coin"); _untold.Clear(); }
            _restoring = false;
            var missed = left.Select(e => $"{The(NameOf(e))} {(_why.TryGetValue(e.key, out var w) ? w : "aren't in the house any more")}").ToList();
            Debug.Log($"[Worn] back on in {h}: {(_back.Count > 0 ? string.Join(", ", _back) : "nothing")}{(missed.Count > 0 ? "; not: " + string.Join("; ", missed) : "")}");
            if (missed.Count > 0) Tell(me, "Not put back on: " + string.Join("; ", missed) + ".", "info");
            Remember(me, list, h, PhoneHub.Instance.Data);
        }

        static void Tell(FirstPersonController me, string say, string icon)
        {
            LastSaid = (LastSaid == "" ? "" : LastSaid + " | ") + say; Debug.Log("[Worn] " + say);
            if (!me.aiDriven) UI.Toasts.Say(icon, say, "worn-back:" + say);
        }

        /// <summary>Shoes, gloves or wings. Null: on now. "skip": not wanted any more (the place is taken).
        /// Anything else: why not, for now (it is tried again for a while).</summary>
        static string TryThing(FirstPersonController me, Entry e)
        {
            if (!Placed.All.TryGetValue(e.key, out var p) || p == null) return "aren't in the house any more";
            if (!p.gameObject.activeInHierarchy) return "aren't lying free";
            var net = NetGame.Instance;
            if (net != null && net.HeldByOther(p.key)) return "are in someone's hands";
            if (me.Soaring || me.Winging) return "couldn't go on while you were in the air";
            var shoes = p.GetComponent<Shoes>(); var gloves = p.GetComponent<Gloves>(); var wings = p.GetComponent<Wings>();
            if (p.GetComponent<Together.Wear.Wearable>() is Together.Wear.Wearable wearable)
            {
                if (me.HasOn(wearable)) return null;
                if (wearable.kind == null || me.WornAt(wearable.kind.place) != null || wearable.kind.place == "feet" && me.Feet != null || wearable.kind.place == "hands" && me.Gloved != null) return "skip";   // you have put on others since
                if (wearable.Taken) return "are on someone else";
                Quiet = true; try { wearable.Use(me); } finally { Quiet = false; }
                return me.HasOn(wearable) ? null : "wouldn't go on";
            }
            if (shoes != null)
            {
                if (me.Feet == shoes) return null;
                if (me.Feet != null || shoes.kind != null && shoes.kind.flies && me.Worn != null) return "skip";   // you have put on others since
                if (shoes.Taken) return "are on someone else";
                Quiet = true; try { shoes.Use(me); } finally { Quiet = false; }
                return me.Feet == shoes ? null : "wouldn't go on";
            }
            if (gloves != null)
            {
                if (me.Gloved == gloves) return null;
                if (me.Gloved != null) return "skip";
                if (gloves.Taken) return "are on someone else";
                Quiet = true; try { gloves.Use(me); } finally { Quiet = false; }
                return me.Gloved == gloves ? null : "wouldn't go on";
            }
            if (wings != null)
            {
                if (me.Worn == wings) return null;
                if (me.Worn != null || me.Feet != null && me.Feet.kind != null && me.Feet.kind.flies) return "skip";
                if (wings.Taken) return "are on someone else";
                Quiet = true; try { wings.Use(me); } finally { Quiet = false; }
                return me.Worn == wings ? null : "wouldn't go on";
            }
            return "skip";
        }

        static string TryJacket(FirstPersonController me, Entry e)
        {
            var w = Wardrobe.Instance; if (w == null) return "isn't in the house";
            var j = w.jackets.Find(x => x != null && x.id == e.key); if (j == null) return "isn't in the house";
            var mine = w.WornBy(MyWearerId);
            if (mine == j) return null;
            if (mine != null) return "skip";
            if (!j.OnRail) return _asked.Contains(e.key) ? "didn't come back from the host" : "is on someone else";
            if (_asked.Add(e.key)) { var net = NetGame.Instance; if (net != null) net.RequestWear(j); else w.Wear(j, 0, me.GetComponentInChildren<Animator>()); }
            return w.WornBy(MyWearerId) == j ? null : "didn't come back from the host";     // (a guest's comes back from the host)
        }

        static string NameOf(Entry e)
        {
            if (e.kind != "j") return Inventory.NameOf(e.id);
            string n = e.id.Replace('_', ' ').Trim().ToLowerInvariant();      // Jacket_Coat: the coat; Jacket_Denim: the denim jacket
            if (n.StartsWith("jacket ")) n = n.Substring(7).Trim();
            return n.Contains("jacket") || n.Contains("coat") || n.Contains("hoodie") || n.Contains("cardigan") || n.Contains("blazer") ? n : n + " jacket";
        }
        static string The(string n) => n.StartsWith("the ") ? n : "the " + n;
        static string And(IEnumerable<string> l) { var a = l.ToList(); return a.Count < 2 ? string.Join("", a) : string.Join(", ", a.Take(a.Count - 1)) + " and " + a[a.Count - 1]; }
    }
}
