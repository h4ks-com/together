using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Cooking;
using Together.Fly;
using Together.Net;
using UnityEngine;

namespace Together.Player
{
    /// <summary>What I have with me: ten things, none of them seen on me. Putting one in takes it out of everybody's world;
    /// taking it out makes it again in front of me. Kept with my phone, so it is mine in every house (each companion's
    /// is its own).</summary>
    public static class Inventory
    {
        public const int Most = 10;
        const string Envelope = "bag.in";

        /// <summary>One thing: what it is, and (a piece of the house itself) which one.</summary>
        public class Entry
        {
            public string id = "", key = "", label = "";
            public bool wild;      // picked out in the land (it stays that when it is taken out again)
            public string Write() => id + "\t" + key + "\t" + label + (wild ? "\tw" : "");
            public static Entry Read(string s) { var p = (s ?? "").Split('\t'); return new Entry { id = p[0], key = p.Length > 1 ? p[1] : "", label = p.Length > 2 ? p[2] : "", wild = p.Length > 3 && p[3] == "w" }; }
            public bool OfTheHouse => key != "";
            public string Name => NameOf(id, label);
        }

        static List<string> _spare;      // (a game without a phone: for as long as it runs)
        static List<string> Raw
        {
            get
            {
                var d = Phone.PhoneHub.Instance?.Data;
                if (d == null) return _spare ?? (_spare = new List<string>());
                return d.S.settings.things ?? (d.S.settings.things = new List<string>());
            }
        }
        public static event Action Changed;
        static void Save()
        {
            var d = Phone.PhoneHub.Instance?.Data;
            if (d != null) { d.Dirty(); d.SaveIfDirty(true); }
            Changed?.Invoke();
        }

        /// <summary>Something about it has changed that isn't in the list (what is on the trading cloth).</summary>
        public static void Touch() => Changed?.Invoke();
        /// <summary>This one lies on the trading cloth.</summary>
        public static bool OnCloth(int i) => Trade.Holds(Raw, i);
        public static void RemoveRaw(string raw) { int i = Raw.LastIndexOf(raw); if (i >= 0) { Raw.RemoveAt(i); Save(); } }

        public static List<Entry> All => Raw.Select(Entry.Read).ToList();
        public static int Count => Raw.Count;
        public static bool Full => Raw.Count >= Most;

        public static string NameOf(string id, string label = null)
        {
            if (string.IsNullOrEmpty(id)) return string.IsNullOrEmpty(label) ? "thing" : label.Replace('_', ' ').Trim();
            if (Together.Ships.ShipSmall.Is(id)) return Together.Ships.ShipSmall.Label(id);
            var shoes = Shoes.KindOf(id); if (shoes != null) return shoes.name;
            var wings = Wings.KindOf(id); if (wings != null) return wings.name;
            if (Gloves.Is(id)) return Gloves.Name; if (Together.Wear.Wearables.KindOf(id) is Together.Wear.Wearables.Kind worn) return worn.name;
            if (Items.UserItems.Is(id)) return Items.UserItems.Label(id);
            if (id.Contains("#photo=")) return "framed photo";
            if (id.StartsWith("clone:")) return string.IsNullOrEmpty(label) ? "thing" : label.Replace('_', ' ');
            return Kitchen.Label(id) ?? Wares.NameOf(id.Split('@', '#', '~')[0]) ?? id.Replace('_', ' ');
        }

        // ------------------------------------------------------------------ putting things in

        /// <summary>Why this can't go in (null: it can).</summary>
        public static string WhyNot(Placed p, bool room = true)
        {
            if (p == null) return "there is nothing to put away";
            if (room && Full) return $"your inventory is full ({Most} things)";
            var net = NetGame.Instance;
            if (net != null && net.HeldByOther(p.key)) return "somebody has it";
            if (!Hands.CanTake(p) || (p.key != null && p.key.Contains("/")) || p.GetComponent<Games.ChessBoard>() != null) return "that belongs where it is";
            if (!Wearable(p.catalogueId) && (Hands.Fixed(p) || Hands.IsHeavy(p.Bounds))) return "that is too big to carry with you";
            var v = p.GetComponent<Vessel>();
            if (v != null && (v.S.bits.Count > 0 || v.S.water > 0.01f)) return "there is something in it: empty it first";
            if (v != null && v.S.dirty) return "it is dirty: wash it first";
            if (Hands.Inside(p).Count > 0) return "there are things in it: take them out first";
            if (Hands.Instance != null && Hands.Instance.Held == p && Hands.Instance.HasRiders) return "there are things on it: take them off first";
            return null;
        }

        /// <summary>Into my inventory, out of everybody's world. Null if it went in, else why not.</summary>
        public static string PutIn(Placed p)
        {
            string no = WhyNot(p);
            if (no != null) return no;
            if (Hands.Instance != null && Hands.Instance.Held == p) Hands.Instance.Unhand();
            var e = new Entry { id = p.catalogueId ?? "", key = p.IsHouseFurniture ? p.key : "", label = p.label ?? "", wild = World.Gather.WildKey(p.key) };
            Raw.Add(e.Write());
            Vanish(p.key);
            Save();
            Debug.Log($"[Inventory] in: {e.Name} ({e.id}), {Count} of {Most}");
            return null;
        }

        /// <summary>Out of everybody's world without going into my inventory (left at a shrine): what it was, to bring back. Null: it can't.</summary>
        public static Entry Part(Placed p, out string no)
        {
            no = WhyNot(p, false); if (no != null) return null; if (Hands.Instance != null && Hands.Instance.Held == p) Hands.Instance.Unhand();
            var e = new Entry { id = p.catalogueId ?? "", key = p.IsHouseFurniture ? p.key : "", label = p.label ?? "", wild = World.Gather.WildKey(p.key) }; Vanish(p.key); return e;
        }

        static void Vanish(string key)
        {
            var net = NetGame.Instance;
            var s = HouseLayout.Current(key); s.present = false;
            HouseLayout.ApplyBy(net != null ? (byte)net.MyId : HouseLayout.Nobody, s, net == null || !net.InRoom || net.IsHost);
            if (net != null && net.InRoom) net.SendEnvelope(NetGame.Everyone, Envelope, key);
        }

        static NetGame _heard;
        /// <summary>Called every frame by the kitchen: listens for what others put away.</summary>
        public static void Listen()
        {
            var net = NetGame.Instance;
            if (net == null || net == _heard) return;
            _heard = net;
            net.EnvelopeReceived += (from, kind, key, _) =>
            {
                if (kind != Envelope || string.IsNullOrEmpty(key)) return;
                var now = HouseLayout.Current(key);
                if (!now.present) return;
                now.present = false;
                HouseLayout.ApplyBy(from, now, net.IsHost);
            };
        }

        /// <summary>The key: what I hold goes in, or else what I look at.</summary>
        public static void PutAwayWhatIHave()
        {
            var h = Hands.Instance;
            var p = h == null ? null : h.Held != null ? h.Held : h.Aimed;
            if (p == null) { UI.Toasts.Say("hand", "Hold something, or look at it close by, to put it in your inventory.", "inventory"); return; }
            string name = NameOf(p.catalogueId, p.label), no = PutIn(p);
            UI.Toasts.Say("hand", no == null ? $"{Cap(name)}: in your inventory ({Count} of {Most}). {Controls.Describe(Controls.Get("inventory")[0])} opens it." : Cap(no) + ".", "inventory");
        }
        public static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0]) + s.Substring(1);

        // ------------------------------------------------------------------ taking things out

        /// <summary>Takes it out of the list only (a trade hands it over).</summary>
        public static Entry Remove(int i)
        {
            if (i < 0 || i >= Raw.Count) return null;
            var e = Entry.Read(Raw[i]); Raw.RemoveAt(i); Save(); return e;
        }
        /// <summary>Into the list only (from a trade). False: there is no room.</summary>
        public static bool Add(Entry e) { if (e == null || Full) return false; Raw.Add(e.Write()); Save(); return true; }

        static void Put(HouseLayout.State s) { var net = NetGame.Instance; if (net != null) net.SendHandPlace(s); else HouseLayout.Apply(s, true); }

        /// <summary>Made again in the world, for everybody. Null: it can't be here.</summary>
        static Placed Make(int i, Vector3 at, Quaternion rot)
        {
            if (i < 0 || i >= Raw.Count || OnCloth(i)) return null;
            var e = Entry.Read(Raw[i]);
            string key = e.OfTheHouse ? e.key : HouseLayout.NewKey(e.wild);
            if (e.OfTheHouse && !Placed.All.ContainsKey(key)) return null;      // (a piece of another house)
            Together.Ships.ShipRooms.ToHand = !e.OfTheHouse;
            try { var made = new HouseLayout.State { key = key, id = e.id, present = true, pos = at, rot = rot }; if (NetGame.Instance != null) NetGame.Instance.SendHandPlace(made, false); else HouseLayout.Apply(made, true); }
            finally { Together.Ships.ShipRooms.ToHand = false; }
            if (!Placed.All.TryGetValue(key, out var p) || p == null) return null;
            Raw.RemoveAt(i);
            Save();
            Debug.Log($"[Inventory] out: {e.Name}, {Count} of {Most}");
            return p;
        }

        /// <summary>Into my hand, or (my hand is full) down in front of me. Null: it can't be taken out here.</summary>
        public static Placed TakeOut(int i, FirstPersonController me)
        {
            if (me == null) return null;
            var h = Hands.Instance; var t = me.transform;
            bool hand = !me.aiDriven && h != null && h.Held == null && !me.Down && !me.OnRide && me.Size < 1.05f;      // (a companion picks it up off the ground in its own way)
            var at = hand ? me.EyePoint + t.forward * 0.42f + t.right * 0.14f - Vector3.up * 0.42f : Ground(me, 0.6f * me.Size);
            var p = Make(i, at, Quaternion.Euler(0, t.eulerAngles.y + 180f, 0));
            if (p == null) return null;
            var b = p.Bounds;
            p.transform.position += hand ? at - b.center : new Vector3(at.x - b.center.x, at.y - b.min.y, at.z - b.center.z);
            if (hand) h.ComeToHand(p);
            else Put(new HouseLayout.State { key = p.key, id = p.catalogueId, present = true, pos = p.transform.position, rot = p.transform.rotation });
            return p;
        }

        static Vector3 Ground(FirstPersonController me, float ahead)
        {
            var t = me.transform;
            if (Physics.SphereCast(t.position + Vector3.up * 0.9f, 0.15f, t.forward, out var h, ahead, ~0, QueryTriggerInteraction.Ignore)) ahead = Mathf.Max(0.1f, h.distance);
            var at = t.position + t.forward * ahead;
            if (Physics.Raycast(at + Vector3.up * 0.9f, Vector3.down, out var g, 4f, ~0, QueryTriggerInteraction.Ignore)) at.y = g.point.y;
            return at;
        }

        // ------------------------------------------------------------------ what else can be done with it

        public static bool Wearable(string id) => Shoes.KindOf(id) != null || Wings.KindOf(id) != null || Gloves.Is(id) || Together.Wear.Wearables.KindOf(id) != null;
        public static bool Edible(string id) { var f = string.IsNullOrEmpty(id) ? null : Food.Get(id); return f != null && f.rawOk; }

        /// <summary>What I have on that came from a shelf: shoes, gloves, wings.</summary>
        public static List<Placed> Worn(FirstPersonController me)
        {
            var l = new List<Placed>();
            if (me == null) return l;
            if (me.Feet != null && me.Feet.placed != null) l.Add(me.Feet.placed);
            if (me.Gloved != null && me.Gloved.placed != null) l.Add(me.Gloved.placed);
            if (me.Worn != null && me.Worn.placed != null) l.Add(me.Worn.placed); me.WearInto(l);
            return l;
        }

        static void Off(Placed p, FirstPersonController me)
        {
            if (me.WearOff(p)) { } else if (me.Feet != null && me.Feet.placed == p) me.ShoesOff();
            else if (me.Worn != null && me.Worn.placed == p) me.WingsOff();
            else if (me.Gloved != null && me.Gloved.placed == p) me.GlovesOff();
        }

        /// <summary>Put on straight from the inventory; what it takes the place of goes in. Null: it is on; else why not.</summary>
        public static string Wear(int i, FirstPersonController me)
        {
            var list = All;
            if (me == null || i < 0 || i >= list.Count) return "it isn't there";
            string id = list[i].id;
            if (!Wearable(id)) return "that isn't something to wear";
            if (me.Soaring || me.Winging) return "not while you are in the air";
            var shoe = Shoes.KindOf(id); bool wings = Wings.KindOf(id) != null;
            var off = Worn(me).Where(w => shoe != null && Shoes.KindOf(w.catalogueId) != null || wings && Wings.KindOf(w.catalogueId) != null || Gloves.Is(id) && Gloves.Is(w.catalogueId)
                || shoe != null && shoe.flies && Wings.KindOf(w.catalogueId) != null || wings && Shoes.KindOf(w.catalogueId) is Shoes.Kind k && k.flies || Together.Wear.Wearables.Clash(id, w.catalogueId)).ToList();
            var p = Make(i, me.transform.position, me.transform.rotation);
            if (p == null) return "it can't be put on here";
            foreach (var o in off) { Off(o, me); PutIn(o); }
            p.GetComponent<IUsable>()?.Use(me);
            return Worn(me).Contains(p) ? null : "it wouldn't go on";
        }

        /// <summary>Off, and into the inventory (on the ground if it is full).</summary>
        public static string TakeOff(Placed p, FirstPersonController me)
        {
            if (p == null || me == null) return "it isn't on";
            if (me.Soaring || me.Winging) return "not while you are in the air";
            Off(p, me);
            return PutIn(p);
        }

        /// <summary>Out of the inventory, into the hand, and eaten.</summary>
        public static string Eat(int i, FirstPersonController me)
        {
            var list = All;
            if (i < 0 || i >= list.Count || !Edible(list[i].id)) return "that can't be eaten as it is";
            var p = TakeOut(i, me);
            if (p == null) return "it can't be taken out here";
            me.StartCoroutine(Bites(p));
            return null;
        }
        static IEnumerator Bites(Placed p)
        {
            yield return new WaitForSeconds(0.9f);
            var ing = p != null ? Food.Get(p.catalogueId) : null;
            if (ing == null) yield break;
            int n = ing.uses > 1 && !Food.IsChopped(p.catalogueId) ? 1 : 3; string key = p.key;
            for (int b = 0; b < n && p != null; b++)
            {
                Kitchen.Do("eatraw", new Newtonsoft.Json.Linq.JObject { ["f"] = key });
                yield return new WaitForSeconds(0.75f);
            }
        }

        /// <summary>A line about it, for the menu and for companions.</summary>
        public static string About(string id)
        {
            var bits = new List<string>(); var shoes = Shoes.KindOf(id);
            if (id == "food_" + Kitchen.Grower) bits.Add("Four times your size for half a minute; each one more doubles it, up to five");
            else if (shoes != null) bits.Add(shoes.flies ? "To wear: you fly where you look" : "To wear: you run twice as fast");
            else if (Gloves.Is(id)) bits.Add("To wear: light gathers between your hands, to throw");
            else if (Wings.KindOf(id) != null) bits.Add("To wear: you fly");
            else if (Together.Wear.Wearables.KindOf(id) is Together.Wear.Wearables.Kind wk) bits.Add("To wear: " + wk.about);
            else if (Edible(id)) bits.Add("Can be eaten as it is");
            float worth = string.IsNullOrEmpty(id) ? 0 : Wares.PriceOf(id.Split('@', '#', '~')[0]);
            if (worth > 0) bits.Add("worth " + Food.Money(worth));
            return Cap(string.Join(", ", bits));
        }

        /// <summary>Its model alone, for looking at: nothing on it works.</summary>
        public static GameObject Model(Entry e)
        {
            GameObject go = null; string id = e.id ?? "";
            if (e.OfTheHouse || id.StartsWith("clone:"))
            {
                if (!Placed.All.TryGetValue(e.OfTheHouse ? e.key : id.Substring(6), out var from) || from == null) return null;
                bool on = from.gameObject.activeSelf;
                from.gameObject.SetActive(false);
                go = UnityEngine.Object.Instantiate(from.gameObject);
                from.gameObject.SetActive(on);
            }
            else if (Items.UserItems.Is(id)) go = Items.UserItems.Make(id);
            else if (Together.Ships.ShipSmall.Is(id)) go = Together.Ships.ShipSmall.Model(Together.Ships.ShipSmall.ModelOf(id));
            else
            {
                string bare = Phone.PhotoPrints.Split(id, out string photo); int at = bare.IndexOf('@');
                string model = (at < 0 ? bare : bare.Substring(0, at)).Split('~')[0];
                if (model == "") return null;
                if (model == Flatpack.Box) go = Flatpack.Make(id);
                else
                {
                    var prefab = Resources.Load<GameObject>("Catalogue/" + model);
                    if (prefab == null) return null;
                    go = UnityEngine.Object.Instantiate(prefab);
                }
                if (at >= 0) Colours.Apply(go, bare.Substring(at + 1));
                Phone.PhotoPrints.Apply(go, photo, bare);
            }
            if (go == null) return null;
            foreach (var m in go.GetComponentsInChildren<MonoBehaviour>(true)) if (m != null && !(m is Items.ItemState)) UnityEngine.Object.DestroyImmediate(m);
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            foreach (var a in go.GetComponentsInChildren<AudioSource>(true)) a.enabled = false;
            foreach (var l in go.GetComponentsInChildren<Light>(true)) l.enabled = false;
            go.SetActive(true);
            return go;
        }
    }

    public partial class Hands
    {
        public bool HasRiders => _riders.Count > 0;
        /// <summary>What the pointer is on that the hand would take.</summary>
        public Placed Aimed => _aimed != null && !_aimFar && !_aimHeavy ? _aimed : null;

        /// <summary>Gives up what is held, without its being put anywhere.</summary>
        public Placed Unhand()
        {
            var p = _held;
            if (p == null) return null;
            _held = null;
            QuickOver();
            _weight = _twoHands = false;
            foreach (var c in _offColliders) if (c != null) c.enabled = true;
            _offColliders.Clear();
            _testGrip = _testUsing = false;
            Carried = null;
            return p;
        }

        /// <summary>A thing that has just appeared before me: my hand takes it.</summary>
        public void ComeToHand(Placed p)
        {
            if (p == null || _held != null || _quick) return;
            Begin(p, p.Bounds.center);
            _quickKeyStill = false;
        }
    }
}
