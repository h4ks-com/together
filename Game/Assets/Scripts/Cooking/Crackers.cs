using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Avatars;
using Together.Build;
using Together.Player;
using UnityEngine;

namespace Together.Cooking
{
    /// <summary>
    /// The kettle (and the samovar, a big one that is lit): Use fills it at the tap (it must be by a sink), Use again
    /// switches it on, and once it clicks off, Use pours just-boiled water into the mug, teapot, bowl or pot beside it
    /// (a mug first), or carry it and Use on the one you want. Tea bags, instant coffee and hot chocolate in a mug, tea
    /// in a teapot, coffee in the cloth filter brew in it; rice vermicelli, glass noodles and couscous soften in it. A
    /// kettle left boiled goes cold after ten minutes (the samovar keeps hot for half an hour).
    /// </summary>
    public class Kettle : MonoBehaviour, IUsable, IWorded
    {
        public const float BoilSeconds = 25f;
        Placed _p;
        float _puffOwed;
        string Key => _p != null ? _p.key : null;
        int State { get { Kitchen.Used.TryGetValue("kettle:" + Key, out int s); return s; } }
        bool Samovar => _p != null && _p.catalogueId == "samovar";
        int Left { get { Kitchen.Used.TryGetValue("kettlew:" + Key, out int n); return n; } }

        public static bool IsSamovar(string key) => Kitchen.Thing(key, out var p) && p.catalogueId == "samovar";
        /// <summary>How many mugs' worth it holds (a pot or a bowl takes two).</summary>
        public static int Measures(string key) => IsSamovar(key) ? 20 : 8;
        public static float BoilSecondsOf(string key) => IsSamovar(key) ? 50f : BoilSeconds;
        /// <summary>How long it stays just-boiled.</summary>
        public static float HotFor(string key) => IsSamovar(key) ? 1800f : 600f;

        void Start() { _p = GetComponent<Placed>(); if (_p != null) _p.label = Samovar ? "samovar" : "kettle"; }

        bool AtSink()
        {
            foreach (var s in Sink.All) if (s != null && s.isActiveAndEnabled && s.Near(transform.position)) return true;
            return false;
        }

        Vessel Target()
        {
            Vessel best = null; float bestD = 0.9f * 0.9f;
            foreach (var v in Vessel.All)
            {
                if (v == null || v.Key == null || !v.gameObject.activeInHierarchy || v.kind == Vessel.Kind.Plate) continue;
                var st = v.S;
                if (v.kind == Vessel.Kind.Cup && v.Id != Drinks.Gourd && (st.water > 0.9f || st.dirty || st.bits.Any(b => Food.Get(b.id)?.kind == "drink" && Food.Get(b.id)?.Brews != true))) continue;      // full, dirty, or juice in it
                if (v.kind == Vessel.Kind.Brewer && st.water > 0.95f) continue;
                Vector3 d = v.transform.position - transform.position;
                if (Mathf.Abs(d.y) > 0.5f) continue;
                d.y = 0;
                float score = d.sqrMagnitude - (st.bits.Any(b => Food.Get(b.id) is Ingredient i && (i.Soaks || i.Brews)) ? 0.3f : 0f) - (v.ForDrink ? 0.1f : 0f);
                if (score < bestD) { bestD = score; best = v; }
            }
            return best;
        }

        public string Word(FirstPersonController me)
        {
            if (State == 1 && AtSink() && Left < Measures(Key)) return "fill";      // cold and part used: topped up at the tap
            switch (State)
            {
                case 0: return AtSink() ? "fill" : null;
                case 1: return Samovar ? "light" : "boil";
                case 2: return null;
                default: return Target() != null ? "pour" : null;
            }
        }

        public void Use(FirstPersonController by)
        {
            if (Key == null) return;
            if (State == 1 && AtSink() && Left < Measures(Key)) { Kitchen.Do("kettle", new JObject { ["k"] = Key, ["do"] = "fill" }); return; }
            switch (State)
            {
                case 0:
                    if (AtSink()) Kitchen.Do("kettle", new JObject { ["k"] = Key, ["do"] = "fill" });
                    else Games.GamesHub.Hint("It's empty: take it to the sink to fill it.", 3f);
                    break;
                case 1: Kitchen.Do("kettle", new JObject { ["k"] = Key, ["do"] = "on" }); break;
                case 2: Games.GamesHub.Hint(Samovar ? "The samovar is heating up." : "It's coming to the boil.", 2f); break;
                default:
                    var t = Target();
                    if (t == null) { Games.GamesHub.Hint("Put a mug, a teapot, a bowl or a pot beside it to pour into.", 3f); return; }
                    Kitchen.Do("kettle", new JObject { ["k"] = Key, ["do"] = "pour", ["to"] = t.Key });
                    break;
            }
        }

        void Update()
        {
            using var tookHere = Hitches.Took("kitchen");
            if (Net.NetGame.Headless || State != 2) return;
            // steam from the spout while it boils
            _puffOwed += Time.deltaTime * 3f;
            while (_puffOwed >= 1f)
            {
                _puffOwed -= 1f;
                var b = _p != null ? _p.Bounds : new Bounds(transform.position, Vector3.one * 0.2f);
                Steam.Puff(new Vector3(b.center.x, b.max.y, b.center.z) + transform.forward * b.extents.z * 0.6f, false);
            }
        }
    }

    /// <summary>
    /// A Christmas cracker (one from the box). Use it with somebody beside you (a friend, a companion, Robin) and you
    /// pull it between you: a bang, the two torn halves, and whoever gets the bigger end wears the paper crown and
    /// reads out the joke.
    /// </summary>
    public class Cracker : MonoBehaviour, IUsable, IWorded
    {
        Placed _p;
        void Start() { _p = GetComponent<Placed>(); if (_p != null) _p.label = "Christmas cracker"; }

        static readonly string[] Jokes =
        {
            "What do you call a man who claps at Christmas? Santa Claps.",
            "Why are Christmas trees bad at knitting? They keep dropping their needles.",
            "What do snowmen eat for breakfast? Frosties.",
            "Why did the turkey join the band? It had the drumsticks.",
            "What do you get if you cross a bell with a skunk? Jingle smells.",
            "How does a sheep say Merry Christmas? Fleece Navidad.",
            "What do you call a reindeer with no eyes? No idea.",
            "Why was the snowman looking through the carrots? He was picking his nose.",
            "What does Santa do in his garden? Hoe, hoe, hoe.",
            "What do you call a cat on the beach at Christmas? Sandy Claws.",
            "Why couldn't the Christmas tree stand up? It had no legs.",
            "What did one snowman say to the other? Can you smell carrots?",
            "How do you know Santa is good at karate? He has a black belt.",
            "What do elves learn at school? The elf-abet.",
            "Why does Santa have three gardens? So he can hoe, hoe, hoe.",
            "What's red and white and goes up and down? Santa stuck in an elevator.",
            "Who hides in the bakery at Christmas? A mince spy.",
            "What did the gingerbread man put on his bed? A cookie sheet.",
            "Why was the turkey not hungry? It was stuffed.",
            "What do angry mice send at Christmas? Cross-mouse cards.",
        };

        /// <summary>Who is near enough to take the other end: the nearest person's body, not mine.</summary>
        static AvatarBody Partner(Vector3 at, Vector3 me)
        {
            AvatarBody best = null; float bestD = 2.2f * 2.2f;
            foreach (var b in AvatarBody.All)
            {
                if (b == null || !b.gameObject.activeInHierarchy) continue;
                if ((b.transform.position - me).sqrMagnitude < 0.5f * 0.5f) continue;      // (my own body)
                float d = (b.transform.position - at).sqrMagnitude;
                if (d < bestD) { bestD = d; best = b; }
            }
            return best;
        }

        public string Word(FirstPersonController me) => "pull";

        public void Use(FirstPersonController by)
        {
            if (_p == null || _p.key == null || by == null) return;
            var partner = Partner(transform.position, by.transform.position);
            if (partner == null) { Games.GamesHub.Hint("It takes two to pull a cracker: stand beside someone with it.", 3.5f); return; }
            Vector3 mine = Head(by.transform.position), theirs = HeadOf(partner);
            Kitchen.Do("pull", new JObject { ["k"] = _p.key, ["me"] = V(mine), ["them"] = V(theirs), ["name"] = Clean(partner.gameObject.name) });
        }

        static string Clean(string n) { if (n == null) return "them"; int a = n.IndexOf('('), b = n.LastIndexOf(')'); return a >= 0 && b > a ? n.Substring(a + 1, b - a - 1) : n; }
        static string V(Vector3 v) => string.Format(CultureInfo.InvariantCulture, "{0:0.###},{1:0.###},{2:0.###}", v.x, v.y, v.z);
        static Vector3 P(string s)
        {
            var p = (s ?? "0,0,0").Split(',');
            return new Vector3(float.Parse(p[0], CultureInfo.InvariantCulture), float.Parse(p[1], CultureInfo.InvariantCulture), float.Parse(p[2], CultureInfo.InvariantCulture));
        }
        static Vector3 Head(Vector3 feet) => feet + Vector3.up * 1.6f;
        static Vector3 HeadOf(AvatarBody b)
        {
            var h = b.Animator != null ? b.Animator.GetBoneTransform(HumanBodyBones.Head) : null;
            return h != null ? h.position : b.transform.position + Vector3.up * 1.55f;
        }

        /// <summary>The game that decides: the cracker goes, two halves and a crown appear, and everyone hears the bang.</summary>
        public static void Pull(JObject a, int by, string who)
        {
            string k = (string)a["k"];
            if (!Kitchen.Thing(k, out var p)) return;
            Vector3 at = p.Bounds.center, floor = new Vector3(at.x, p.Bounds.min.y, at.z);
            var rot = p.transform.rotation;
            Kitchen.Remove(p);
            bool iWin = Random.value < 0.5f;
            string them = (string)a["name"] ?? "them";
            Vector3 head = P((string)(iWin ? a["me"] : a["them"]));
            foreach (int side in new[] { -1, 1 })
                HouseLayout.Apply(new HouseLayout.State { key = HouseLayout.NewKey(), id = "cracker_half", present = true, pos = floor + rot * Vector3.right * side * 0.11f, rot = rot * Quaternion.Euler(0, side < 0 ? 180f : 0f, 0) }, true);
            string crown = HouseLayout.NewKey();
            HouseLayout.Apply(new HouseLayout.State { key = crown, id = "paper_crown", present = true, pos = floor + rot * Vector3.forward * 0.15f, rot = rot }, true);
            string joke = Jokes[Random.Range(0, Jokes.Length)];
            string line = (iWin ? who + " got the bigger end!" : them + " got the bigger end!") + " " + joke;
            Kitchen.Fx("bang", crown, V(head) + ";" + line, by);
        }

        /// <summary>Everyone: the bang, and the crown goes on the winner's head.</summary>
        public static void Heard(string crownKey, string text)
        {
            if (text == null) return;
            int cut = text.IndexOf(';');
            if (cut < 0) return;
            Crown.WearAt[crownKey] = P(text.Substring(0, cut));
            Together.UI.Toasts.Say("home", text.Substring(cut + 1), "cracker");
        }
    }

    /// <summary>The tissue-paper crown from a cracker. Fresh out of one it sits on the winner's head (following it about,
    /// for a quarter of an hour, then it is back on the table); Use on one lying about puts it on your own head.</summary>
    public class Crown : MonoBehaviour, IUsable, IWorded
    {
        /// <summary>Where the head was that each new crown goes on (from the bang).</summary>
        public static readonly Dictionary<string, Vector3> WearAt = new Dictionary<string, Vector3>();
        Placed _p;
        Transform _head;
        bool _mine;
        Vector3 _restPos; Quaternion _restRot;
        float _since;

        void Start() { _p = GetComponent<Placed>(); if (_p != null) _p.label = "paper crown"; }

        public string Word(FirstPersonController me) => _head == null ? "wear" : null;

        public void Use(FirstPersonController by)
        {
            if (by == null || _p == null) return;
            var me = Nearest(by.transform.position + Vector3.up * 1.6f, 0.9f);
            if (me == null) return;
            WearAt[_p.key] = me.position;
        }

        static Transform Nearest(Vector3 at, float within)
        {
            Transform best = null; float bestD = within * within;
            foreach (var b in AvatarBody.All)
            {
                if (b == null || !b.gameObject.activeInHierarchy) continue;
                var h = b.Animator != null ? b.Animator.GetBoneTransform(HumanBodyBones.Head) : null;
                var pos = h != null ? h.position : b.transform.position + Vector3.up * 1.55f;
                float d = (pos - at).sqrMagnitude;
                if (d < bestD) { bestD = d; best = h != null ? h : b.transform; }
            }
            return best;
        }

        void LateUpdate()
        {
            using var tookHere = Hitches.Took("kitchen");
            if (_p == null) return;
            if (_head == null && WearAt.TryGetValue(_p.key, out var at))
            {
                WearAt.Remove(_p.key);
                _head = Nearest(at, 1.2f);
                if (_head != null)
                {
                    _restPos = transform.position; _restRot = transform.rotation; _since = Time.time;
                    var me = Together.Media.Radio.LocalPlayer();
                    _mine = me != null && (me.transform.position + Vector3.up * 1.5f - _head.position).sqrMagnitude < 0.6f * 0.6f;
                    foreach (var r in GetComponentsInChildren<Renderer>()) r.shadowCastingMode = _mine ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On;
                    foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
                }
            }
            if (_head == null) return;
            if (!_head.gameObject.activeInHierarchy) { TakeOff(); return; }
            // on top of the head, level with it, tipped a little back
            transform.SetPositionAndRotation(_head.position + _head.up * 0.1f, Quaternion.LookRotation(Vector3.ProjectOnPlane(_head.forward, Vector3.up).normalized + Vector3.up * 0.0001f, Vector3.up) * Quaternion.Euler(-8f, 0, 0));
            if (Time.time - _since > 900f) TakeOff();      // (worn a quarter of an hour, it is put down where it was)
        }

        void TakeOff()
        {
            _head = null;
            transform.SetPositionAndRotation(_restPos, _restRot);
            foreach (var r in GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = true;
        }
    }
}
