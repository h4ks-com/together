using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Cooking;
using Together.Net;
using UnityEngine;

namespace Together.Restaurant
{
    /// <summary>
    /// Restaurants: any building on the street with an Open sign in it is one. Turning the sign to Rush or Relaxed opens a
    /// shift: customers come in off the street, sit, order, wait, eat what they are given, pay and go; the money is
    /// shared among those who worked when it closes. The host's game runs the customers and keeps the money; everyone
    /// else's is told (rest.* envelopes) and shows the same.
    /// </summary>
    public class Restaurants : MonoBehaviour
    {
        public static Restaurants Instance { get; private set; }
        NetGame _net;

        static bool Arg(string a) => Array.IndexOf(Environment.GetCommandLineArgs(), a) >= 0;
        public static bool Testing => Arg("-tg-restauranttest") || Arg("-tg-restaurantguest");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Early()
        {
            if (Testing) HouseLayout.SaveEnabled = false;      // a test never reads or writes anyone's street, house or bank
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] static void AheadOfBoot() => Together.GameScene.WhenIn(Boot);
        static void Boot()
        {
            if (Instance != null) return;
            var go = new GameObject("Restaurants");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<Restaurants>();
        }

        void Start()
        {
            HouseLayout.Applied += OnApplied;
            Kitchen.Happened += OnKitchen;
            gameObject.AddComponent<Tickets>();
            gameObject.AddComponent<Staff>();
            if (Arg("-tg-restauranttest")) gameObject.AddComponent<RestaurantTest>();
            if (Arg("-tg-restaurantguest")) gameObject.AddComponent<RestaurantGuestTest>();
        }

        static bool Decides => Kitchen.Decides;

        // ------------------------------------------------------------------ what everyone sees

        /// <summary>How the open restaurant stands (the host's own, or as the host last said). Null: none is open.</summary>
        public static JObject View { get; private set; }
        public static bool Open => View != null && ((bool?)View["open"] ?? false);
        public static string OpenSign => Open ? (string)View["sign"] : null;
        /// <summary>The restaurant that is open, as this game reads it (for guests too: tickets, the AI).</summary>
        public static Site OpenSite { get; private set; }
        float _siteReadAt;

        public readonly Dictionary<int, Diner> diners = new Dictionary<int, Diner>();

        // ------------------------------------------------------------------ the host's

        public Shift shift;
        public Site site;
        public readonly WalkMap map = new WalkMap();
        bool _siteDirty;
        float _siteDirtyAt, _sampleAt, _sendAt, _sendSureAt, _atAt, _atSureAt;
        string _sent;
        readonly System.Random _rnd = new System.Random();
        readonly Dictionary<string, (Vector3 pos, float since)> _still = new Dictionary<string, (Vector3, float)>();
        readonly Dictionary<string, string> _lastCarrier = new Dictionary<string, string>();
        int _washed;
        /// <summary>What the host said about the last try to open (for the sign, the test).</summary>
        public static string LastRefusal;
        public static readonly List<JObject> Results = new List<JObject>();

        void Update()
        {
            using var tookHere = Hitches.Took("restaurants");
            if (_net == null && NetGame.Instance != null)
            {
                _net = NetGame.Instance;
                _net.EnvelopeReceived += OnEnvelope;
                _net.PlayerJoined += (id, name) => { if (_net.IsHost && shift != null) _sendSureAt = 0; };
            }
            AttachThings();
            float dt = Time.deltaTime;
            bool host = Decides;
            if (host)
            {
                if (!_chose && Time.unscaledTime > 6f) { _chose = true; Looks.Choose(); }      // (this session's customers' looks, read once)
                if (shift != null) HostTick(dt);
                else if (View != null && Open) DropShift();      // (back from someone else's room: their customers go)
            }
            else
            {
                if (shift != null) { Debug.Log("[Restaurant] in someone else's room now: the shift here stops"); DropShift(); }
                foreach (var d in diners.Values) if (d != null) { d.Follow(dt); d.Show(dt, false); }
            }
            // the site as this game sees it (guests: for the tickets and the AI)
            if (Open && Time.time > _siteReadAt)
            {
                _siteReadAt = Time.time + 2f;
                if (host && site != null) OpenSite = site;
                else if (OpenSign != null && Placed.All.TryGetValue(OpenSign, out var sp) && sp != null) OpenSite = Site.Read(sp);
            }
            if (!Open) OpenSite = null;
        }
        bool _chose;

        void DropShift()
        {
            foreach (var n in _coming) if (n != null) n.EatOff();
            _coming.Clear();
            shift = null; site = null; map.Drop();
            foreach (var d in diners.Values) if (d != null) Destroy(d.gameObject);
            diners.Clear();
            View = null;
        }

        // ------------------------------------------------------------------ the sign, the rail and the name board come to life

        float _attachAt;
        void AttachThings()
        {
            if (Time.unscaledTime < _attachAt) return;
            _attachAt = Time.unscaledTime + 0.7f;
            foreach (var p in Placed.All.Values)
            {
                if (p == null || p.catalogueId == null) continue;
                if (p.catalogueId.StartsWith(Site.SignId) && p.GetComponent<OpenSign>() == null) p.gameObject.AddComponent<OpenSign>();
                else if (p.catalogueId.StartsWith(Site.RailId) && p.GetComponent<TicketRail>() == null) p.gameObject.AddComponent<TicketRail>();
                else if (p.catalogueId.StartsWith(Site.FasciaId) && p.GetComponent<Fascia>() == null) p.gameObject.AddComponent<Fascia>();
            }
        }

        // ------------------------------------------------------------------ opening and closing

        /// <summary>Someone used the sign: open a Rush or Relaxed shift, or close. Guests ask the host.</summary>
        public static void Ask(string act, string mode, string signKey)
        {
            var net = NetGame.Instance;
            string me = net != null ? net.playerName : "Player";
            if (Decides) { Instance?.Handle(act, mode, signKey, me, -1); return; }
            net.SendEnvelope(RelayProtocol.HostId, "rest.do", new JObject { ["a"] = act, ["mode"] = mode, ["sign"] = signKey }.ToString(Formatting.None));
        }

        void Handle(string act, string mode, string signKey, string who, int from)
        {
            string said;
            if (act == "open") said = OpenShift(signKey, mode, who);
            else if (act == "close") said = CloseShift(who + " closed up");
            else return;
            if (said == null) return;
            Tell(from, said);
        }

        void Tell(int to, string said)
        {
            if (to < 0 || _net == null || !_net.InRoom || to == _net.MyId) { Together.Games.GamesHub.Hint(said, 6f); if (!NetGame.Headless) Debug.Log("[Restaurant] told: " + said); }
            else _net.SendEnvelope((byte)to, "rest.said", said);
        }

        /// <summary>Opens a shift (the host). Null if all went well, else what is in the way.</summary>
        public string OpenShift(string signKey, string mode, string who)
        {
            LastRefusal = null;
            if (shift != null)
            {
                if (shift.signKey == signKey) return LastRefusal = $"{shift.place} is open already ({shift.Kind}). Point at the sign's board to close.";
                return LastRefusal = $"{shift.place} is open: one restaurant at a time. Close it first.";
            }
            if (!Placed.All.TryGetValue(signKey ?? "", out var sign) || sign == null) return LastRefusal = "That sign isn't anywhere.";
            var s = Site.Read(sign);
            if (s == null) return LastRefusal = "The Open sign needs to be in a restaurant: in a building on a plot of the street (or in its front yard), or at the big house.";
            if (s.seats.Count == 0) return LastRefusal = "There's nowhere for customers to sit: put tables in the building with chairs drawn up to them.";
            var menu = Menu.For(s);
            if (menu.Count == 0) return LastRefusal = "The kitchen can't cook anything on the menu: it needs a stove with a frying pan or a saucepan on it, a sink, and plates.";
            if (Testing && Looks.Pool.Count == 0)
            {
                Looks.Choose();
                return LastRefusal = $"No customers can come yet: they need avatars to wear, and there are none. Put some .vrm files in {Looks.Folder} (or the game's Avatars folder), then turn the sign again.";
            }
            shift = new Shift { mode = mode == Shift.Relaxed ? Shift.Relaxed : Shift.Rush, signKey = signKey, place = s.name, openedBy = who, started = Time.time };
            shift.length = shift.IsRush ? RushLength : 0f;
            shift.menu = menu;
            shift.nextDinerAt = Time.time + (shift.IsRush ? 8f : 30f) * FirstDinerScale;
            site = s;
            map.Drop();
            map.Dirty(0.1f);
            _washed = 0;
            int stocked = Larder.TopUp(site, menu, shift.Servings);
            shift.restockAt = Time.time + 15f;
            Debug.Log($"[Restaurant] {who} opened {site.name} for a {shift.Kind} shift: {site}; menu {string.Join(", ", menu.Select(d => d.name + " " + Food.Money(d.price)))}; {stocked} things put in the larder");
            _sendSureAt = 0;
            Together.Games.Sounds.Play("ding", sign.transform.position, 0.5f);
            // the customers are the street's own people: with nobody living on it, nobody comes
            if (!Testing && !Together.Build.Npc.All.Any(n => n != null && n.Here))
                return "Open. Your customers are the people of the street, and there are none with a body yet: make some under World settings, People.";
            return null;
        }

        /// <summary>How long a rush lasts (a test makes it shorter).</summary>
        public static float RushLength = 360f;
        public static float FirstDinerScale = 1f;

        /// <summary>Closing: nobody new comes, those still waiting are sent away, those eating finish; then the money is shared.</summary>
        public string CloseShift(string why)
        {
            if (shift == null) return "Nothing is open.";
            if (shift.closing) return null;
            shift.closing = true; shift.closingAt = Time.time; shift.closeWhy = why;
            foreach (var n in _coming) if (n != null) n.EatOff();
            _coming.Clear();
            foreach (var d in diners.Values.ToList())
            {
                if (d == null) continue;
                if (d.phase == Diner.Phase.Eating || d.phase == Diner.Phase.Paying || d.phase == Diner.Phase.Leaving) continue;
                d.sentAway = true; shift.sentAway++;
                d.Say(Pick("Oh, you're closing? Another time, then.", "Closing already? Never mind.", "Ah, shutting up shop. Bye!"));
                Leave(d);
            }
            Debug.Log($"[Restaurant] {site?.name} is closing ({why}): {diners.Values.Count(d => d != null && d.phase == Diner.Phase.Eating)} still eating");
            _sendSureAt = 0;
            return null;
        }

        void Finish()
        {
            if (shift == null || shift.paidOut) return;
            shift.paidOut = true;
            foreach (var d in diners.Values.ToList())
                if (d != null && d.phase == Diner.Phase.Eating && !d.paid) Pay(d);      // (the last ones, hurried out)
            var workers = shift.Workers();
            // (the restaurant's own people are not paid from the pot: it is shared among the players who worked)
            workers.RemoveAll(w => Together.Build.Npc.All.Any(n => n != null && n.who != null && n.Name == w));
            // (a shift the restaurant's own people opened and worked by themselves is theirs: no card for the players, no pay)
            bool own = shift.byStaff && workers.Count == 0;
            if (workers.Count == 0 && !own && !string.IsNullOrEmpty(shift.openedBy)) workers.Add(shift.openedBy);
            float net = Mathf.Max(0f, Mathf.Round((shift.Pot - shift.costs) * 100f) / 100f);
            int pennies = Mathf.RoundToInt(net * 100f);
            int each = workers.Count > 0 ? pennies / workers.Count : 0, over = workers.Count > 0 ? pennies - each * workers.Count : 0;
            for (int i = 0; i < workers.Count; i++)
            {
                float share = (each + (i < over ? 1 : 0)) / 100f;
                shift.paid[workers[i]] = share;
                if (share > 0) Wallet.Earn(workers[i], share, $"a {shift.Kind.ToLowerInvariant()} shift at {shift.place}");
            }
            var card = new JObject
            {
                ["place"] = shift.place, ["mode"] = shift.Kind, ["served"] = shift.served, ["poor"] = shift.poor, ["walked"] = shift.walkedOut, ["back"] = shift.sentBack,
                ["away"] = shift.sentAway, ["best"] = shift.best, ["takings"] = shift.takings, ["tips"] = shift.tips, ["costs"] = shift.costs, ["net"] = net,
                ["minutes"] = Mathf.Round((Time.time - shift.started) / 6f) / 10f,
                ["workers"] = new JArray(workers.Select(w => new JObject { ["n"] = w, ["p"] = shift.paid.GetValueOrDefault(w) })),
            };
            Debug.Log($"[Restaurant] shift over at {shift.place} ({shift.Kind}, {shift.closeWhy}): served {shift.served} ({shift.poor} poor), {shift.walkedOut} walked out, {shift.sentBack} sent back, {shift.sentAway} sent away; takings {Food.Money(shift.takings)} + tips {Food.Money(shift.tips)} - ingredients {Food.Money(shift.costs)} = {Food.Money(net)}, shared among {workers.Count}: {string.Join(", ", workers.Select(w => w + " " + Food.Money(shift.paid.GetValueOrDefault(w))))}");
            Results.Add(card);
            if (!own)
            {
                if (_net != null && _net.InRoom) _net.SendEnvelope(NetGame.Everyone, "rest.end", card.ToString(Formatting.None));
                Tickets.Card(card);
            }
            foreach (var d in diners.Values) if (d != null) Destroy(d.gameObject);
            diners.Clear();
            shift = null; site = null; map.Drop();
            View = new JObject { ["open"] = false };
            SendState(true);
        }

        // ------------------------------------------------------------------ the host, every frame

        void HostTick(float dt)
        {
            if (!Placed.All.TryGetValue(shift.signKey, out var sign) || sign == null || !sign.gameObject.activeInHierarchy)
            {
                if (!shift.closing) CloseShift("the sign was taken away");
            }
            if (_siteDirty && Time.time > _siteDirtyAt && sign != null)
            {
                _siteDirty = false;
                var again = Site.Read(sign);
                if (again != null) { site = again; Reseat(); }
                else if (!shift.closing) CloseShift("the sign was moved out of the restaurant");
            }
            if (site == null) { Finish(); return; }
            map.Tick(site);
            if (shift.IsRush && !shift.closing)
                foreach (var c in site.cookers) if (c != null) c.Heat(dt * (shift.CookSpeed - 1f));      // the kitchen at three times the pace
            if (!shift.closing)
            {
                if (shift.length > 0 && shift.Left <= 0) CloseShift("time's up");
                else if (Time.time > shift.nextDinerAt && map.Ready)
                {
                    shift.nextDinerAt = Time.time + shift.Gap(Mathf.Max(1, shift.Workers().Count), _rnd);
                    if (diners.Count < site.seats.Count + 3) Spawn();
                    if (!Testing && _coming.Count == 0 && diners.Count == 0 && shift.arrived == 0) shift.nextDinerAt = Mathf.Min(shift.nextDinerAt, Time.time + 10f);
                }
                if (shift.IsRush && Time.time > shift.restockAt) { shift.restockAt = Time.time + 15f; Larder.TopUp(site, shift.menu, shift.Servings); }
            }
            else if (diners.Values.All(d => d == null) || Time.time - shift.closingAt > (shift.IsRush ? 90f : 240f)) { Finish(); return; }
            Carriers();
            foreach (var d in diners.Values.ToList())
            {
                if (d == null) continue;
                Think(d, dt);
                if (d == null) continue;
                d.Walk(dt, map);
                d.Show(dt, true);
            }
            foreach (var gone in diners.Where(kv => kv.Value == null).Select(kv => kv.Key).ToList()) diners.Remove(gone);
            if (Time.time > _sampleAt && !shift.closing) { _sampleAt = Time.time + 1f; Sample(); }
            SendState(false);
            SendWhere();
        }

        /// <summary>Who is in the restaurant, once a second (a fifth of the shift there makes a worker).</summary>
        void Sample()
        {
            shift.sampled += 1f;
            foreach (var (name, at) in People())
                if (site.Inside(at) || site.Inside(at + Vector3.up * 0.3f)) shift.present[name] = shift.present.GetValueOrDefault(name) + 1f;
        }

        /// <summary>Every player and companion: their name and where their feet are.</summary>
        public static IEnumerable<(string name, Vector3 at)> People()
        {
            var net = NetGame.Instance;
            var me = Media.Radio.LocalPlayer();
            if (me != null) yield return (net != null ? net.playerName : "Player", me.transform.position);
            if (net != null && net.InRoom) foreach (var rp in net.Others) if (rp != null) yield return (rp.playerName, rp.transform.position);
        }

        void Carriers()
        {
            var net = _net;
            var held = Player.Hands.Instance != null ? Player.Hands.Instance.Held : null;
            if (held != null && held.key != null) _lastCarrier[held.key] = net != null ? net.playerName : "Player";
            if (net != null && net.InRoom) foreach (var rp in net.Others) if (rp != null && rp.carrying != null) _lastCarrier[rp.carrying] = rp.playerName;
        }

        /// <summary>For the restaurant's own people: is a thing in a player's hands, and who carried a plate to a table.</summary>
        public bool IsHeld(string key) => Held(key);
        public void Carried(string key, string by) { if (key != null) _lastCarrier[key] = by; }

        bool Held(string key)
        {
            var held = Player.Hands.Instance != null ? Player.Hands.Instance.Held : null;
            if (held != null && held.key == key) return true;
            if (_net != null && _net.InRoom) foreach (var rp in _net.Others) if (rp != null && rp.carrying == key) return true;
            return false;
        }

        void OnApplied(HouseLayout.State s)
        {
            if (shift == null || site == null || s == null || s.key == null) return;
            // a table, chair or anything big moved or taken away there: the restaurant is read again, its map drawn again
            if (Placed.All.TryGetValue(s.key, out var p) && p != null && (p.GetComponent<Vessel>() != null || p.GetComponent<FoodItem>() != null)) return;
            if (!site.OnLand(s.pos, 1f) && !(p != null && site.OnLand(p.transform.position, 1f)) && s.present) return;
            if (s.id != null && s.id.StartsWith("food_")) return;
            _siteDirty = true; _siteDirtyAt = Time.time + 0.3f;
            map.Dirty(1f);
        }

        void OnKitchen(string kind, string key, string words)
        {
            if (shift == null || site == null || words == null || key == null || !Placed.All.TryGetValue(key, out var p) || p == null || !site.OnLand(p.transform.position)) return;
            if (kind != "add" && kind != "serve" && kind != "chop") return;
            foreach (var (name, _) in People()) if (words.StartsWith(name + " ", StringComparison.Ordinal)) { shift.jobs.Add(name); break; }
        }

        // ------------------------------------------------------------------ a diner's life

        readonly List<Together.Build.Npc> _coming = new List<Together.Build.Npc>();

        /// <summary>The next customer: one of the street's people who is free walks over (their own way, by the street),
        /// and at the sidewalk outside the restaurant takes them in.</summary>
        void Invite()
        {
            _coming.RemoveAll(n => n == null || !n.GoingToEat);
            if (diners.Count + _coming.Count >= site.seats.Count + 3) return;
            var guest = Together.Build.Npc.FreeToEat(site.street, shift.IsRush ? 100f : 420f, shift.IsRush);
            if (guest == null) { shift.nextDinerAt = Mathf.Min(shift.nextDinerAt, Time.time + 12f); return; }
            var across = Vector3.Cross(Vector3.up, site.outward).normalized;
            var from = site.street + across * ((float)_rnd.NextDouble() * 2f - 1f) * 2f;
            if (!map.Snap(from, out var on, 3f)) { Debug.LogWarning("[Restaurant] no sidewalk to come in from"); return; }
            if (!guest.GoEat(on, site.name, Welcome)) { Debug.Log($"[Restaurant] {guest.Name} would come to eat, but there is no way for them to walk to {site.name}"); return; }
            _coming.Add(guest);
        }

        void Welcome(Together.Build.Npc guest)
        {
            _coming.Remove(guest);
            if (guest == null) return;
            if (shift == null || shift.closing || site == null) { guest.EatOff(); return; }
            int id = shift.nextId++;
            var d = Diner.Make(id, "", guest.Name);
            d.person = guest; d.scale = guest.who.size;
            if (!map.Snap(guest.Position, out var on, 3f)) on = guest.Position;
            d.Place(on, Quaternion.LookRotation(-site.outward).eulerAngles.y);
            if (!d.GoTo(map, Indoors, () => Inside(d))) { Destroy(d.gameObject); guest.EatOff(); Debug.LogWarning($"[Restaurant] no way in from the street to {site.name}'s door"); shift.nextDinerAt = Time.time + 10f; return; }
            guest.BeginDining(d);
            d.SetPhase(Diner.Phase.Arriving);
            diners[id] = d;
            shift.arrived++;
            Debug.Log($"[Restaurant] {d.dinerName} (diner {id}, one of the street's people) comes in from the street");
            _sendSureAt = 0;
        }

        void Spawn()
        {
            if (!Testing) { Invite(); return; }
            string look = Looks.Pick(_rnd);
            int id = shift.nextId++;
            var d = Diner.Make(id, look, Diner.NameFor(_rnd, diners.Values.Where(x => x != null).Select(x => x.dinerName)));
            var across = Vector3.Cross(Vector3.up, site.outward).normalized;
            var from = site.street + across * ((float)_rnd.NextDouble() * 2f - 1f) * 3f;
            if (!map.Snap(from, out var on, 3f)) { Destroy(d.gameObject); Debug.LogWarning("[Restaurant] no sidewalk to come in from"); return; }
            d.Place(on, Quaternion.LookRotation(-site.outward).eulerAngles.y);
            if (!d.GoTo(map, Indoors, () => Inside(d))) { Destroy(d.gameObject); Debug.LogWarning($"[Restaurant] no way in from the street to {site.name}'s door"); shift.nextDinerAt = Time.time + 10f; return; }
            d.SetPhase(Diner.Phase.Arriving);
            diners[id] = d;
            shift.arrived++;
            Debug.Log($"[Restaurant] {d.dinerName} (diner {id}) comes in from the street");
            _sendSureAt = 0;
        }

        Vector3 Indoors => site.door - site.outward * 1.0f + Vector3.up * 0.05f;

        void Inside(Diner d)
        {
            if (d == null) return;
            if (shift == null || shift.closing) { Leave(d); return; }
            if (!TrySeat(d))
            {
                d.SetPhase(Diner.Phase.Queueing);
                d.patience = d.patienceFull = shift.SeatPatience;
                int place = diners.Values.Count(x => x != null && x != d && x.phase == Diner.Phase.Queueing);
                var across = Vector3.Cross(Vector3.up, site.outward).normalized;
                var spot = Indoors + across * (0.75f * (place + 1)) * (place % 2 == 0 ? 1 : -1);
                if (map.Snap(spot, out var on, 1f)) d.GoTo(map, on, null);
                d.Say(Pick("Busy tonight! I'll wait.", "Is there a table free? I'll wait.", "Ooh, full. I don't mind waiting."));
            }
        }

        bool TrySeat(Diner d)
        {
            var seat = FreeSeat();
            if (seat == null) return false;
            d.seatKey = seat.Key; d.seatNumber = seat.number; d.tableNumber = seat.table.number;
            var keep = d.dish != null ? Diner.Phase.Waiting : Diner.Phase.Reading;
            d.SetPhase(Diner.Phase.ToSeat);
            if (!d.GoTo(map, seat.stand, () => Sit(d, keep))) { d.seatKey = null; return false; }
            return true;
        }

        void Sit(Diner d, Diner.Phase then)
        {
            if (d == null || shift == null) return;
            var s = site.SeatOf(d.seatKey);
            if (s == null) { d.seatKey = null; Inside(d); return; }
            d.SitAt(s);
            d.SetPhase(then);
            if (then == Diner.Phase.Waiting && d.patience <= 0) d.patience = d.patienceFull = shift.FoodPatience;
            _sendSureAt = 0;
        }

        /// <summary>A seat nobody has, at a place that is clear (a plate left there has to be taken away first).</summary>
        Site.Seat FreeSeat()
        {
            var taken = new HashSet<string>(diners.Values.Where(x => x != null && x.seatKey != null).Select(x => x.seatKey));
            var free = site.seats.Where(s => !taken.Contains(s.Key) && Clear(s)).ToList();
            if (free.Count == 0) return null;
            // an empty table first, so strangers don't sit together while there's room
            var emptyTables = free.Where(s => !s.table.seats.Any(o => taken.Contains(o.Key))).ToList();
            var from = emptyTables.Count > 0 ? emptyTables : free;
            return from[_rnd.Next(from.Count)];
        }

        static bool Clear(Site.Seat s)
        {
            foreach (var v in Vessel.All)
            {
                if (v == null || !v.gameObject.activeInHierarchy || !v.Dishware) continue;
                var f = v.transform.position - s.place; f.y = 0;
                if (f.magnitude < 0.2f && Mathf.Abs(v.transform.position.y - s.table.topY) < 0.1f) return false;
            }
            return true;
        }

        void Think(Diner d, float dt)
        {
            switch (d.phase)
            {
                case Diner.Phase.Queueing:
                    d.patience -= dt;
                    if (Time.frameCount % 20 == d.id % 20 && !d.Walking && TrySeat(d)) break;
                    if (d.patience <= 0) StormOff(d, Pick("I've been standing here for ages. Forget it.", "No table, no dinner. I'm off.", "Right, I'm going somewhere else."));
                    break;
                case Diner.Phase.Reading:
                    if (d.PhaseTime > shift.Reading) Order(d);
                    break;
                case Diner.Phase.Waiting:
                {
                    d.patience -= dt;
                    var s = site.SeatOf(d.seatKey);
                    if (s != null && d.Seated)
                    {
                        var plate = PlateFor(d, s);
                        if (plate != null) Judge(d, s, plate);
                    }
                    if (d.phase == Diner.Phase.Waiting && d.patience <= 0) StormOff(d, Pick("I've waited long enough. Goodbye!", "Still nothing? I'm leaving.", "This is taking forever. I'm off."));
                    break;
                }
                case Diner.Phase.Eating:
                {
                    if (!PlateStill(d))
                    {
                        Debug.Log($"[Restaurant] {d.dinerName}'s plate left the table mid-meal");
                        d.Say(Pick("Hey! That was my dinner!", "Oi, I was eating that!", "Where's my plate gone?"));
                        d.FaceAngry();
                        Unserve(d);
                        break;
                    }
                    if (d.BiteDue(shift.BiteEvery) && Kitchen.Dine(d.plateKey, -1, d.dinerName))
                    {
                        Pay(d);
                        Leave(d);
                    }
                    break;
                }
            }
        }

        void Order(Diner d)
        {
            var now = Menu.For(site);
            var choose = shift.menu.Where(m => now.Any(n => n.name == m.name)).ToList();
            if (choose.Count == 0) choose = shift.menu;
            var dish = choose[_rnd.Next(choose.Count)];
            d.dish = dish.name;
            d.SetPhase(Diner.Phase.Waiting);
            d.patience = d.patienceFull = shift.FoodPatience;
            if (d.person == null || !d.person.TableLine("order", dish.name))
                d.Say(Pick($"Could I have the {dish.name}, please?", $"The {dish.name} for me, please.", $"I'll go for the {dish.name}.", $"{Cap(dish.name)}, please!"));
            if (d.person != null) d.person.AtTable($"You are at a table at {site.name} and have ordered the {dish.name}.");
            Debug.Log($"[Restaurant] {d.dinerName} at table {d.tableNumber} (seat {d.seatNumber}) orders the {dish.name} ({Food.Money(dish.price)})");
            Together.Games.Sounds.Play("ring", site.PassPoint, 0.35f, 1.4f);
            _sendSureAt = 0;
        }

        /// <summary>A plate with food on it, set down at their place and left there (not in a hand, not flying).</summary>
        Vessel PlateFor(Diner d, Site.Seat s)
        {
            foreach (var v in Vessel.All)
            {
                if (v == null || !v.Dishware || v.Key == null || !v.gameObject.activeInHierarchy) continue;
                var st = v.S;
                if (st.bits.Count == 0) continue;
                var pos = v.transform.position;
                var f = pos - s.place; f.y = 0;
                if (f.magnitude > 0.36f) continue;
                if (Mathf.Abs(v.FloorPoint.y - s.table.topY) > 0.08f) continue;
                // (nearer this place than any other)
                bool nearer = true;
                foreach (var o in site.seats) { if (o == s) continue; var g = pos - o.place; g.y = 0; if (g.magnitude < f.magnitude - 0.01f) { nearer = false; break; } }
                if (!nearer) continue;
                if (Held(v.Key) || Flying(v)) { _still.Remove(v.Key); continue; }
                if (!_still.TryGetValue(v.Key, out var was) || (was.pos - pos).sqrMagnitude > 0.0001f) { _still[v.Key] = (pos, Time.time); continue; }
                if (Time.time - was.since < 0.7f) continue;
                if (d.Refused(v.Key, Sig(st))) continue;
                if (diners.Values.Any(o => o != null && o != d && o.plateKey == v.Key)) continue;
                return v;
            }
            return null;
        }

        static bool Flying(Vessel v)
        {
            var rb = v.GetComponent<Rigidbody>();
            return rb != null && !rb.isKinematic && rb.linearVelocity.sqrMagnitude > 0.0025f;
        }

        static string Sig(VesselState s) => (s.dish ?? "") + "|" + string.Join(",", s.bits.Select(b => b.id + (b.cook > 0.9f ? "c" : "r")));

        void Judge(Diner d, Site.Seat s, Vessel plate)
        {
            var st = plate.S;
            var verdict = Menu.Judge(st, d.dish, out float q, out string named);
            Debug.Log($"[Restaurant] judged a plate for {d.dinerName} (ordered the {d.dish}): it is {named}, quality {q:0.00}: {verdict}");
            float frac = d.patienceFull > 0 ? d.patience / d.patienceFull : 0;
            switch (verdict)
            {
                case Menu.Verdict.Right:
                case Menu.Verdict.Poor:
                {
                    var dish = Menu.Get(d.dish);
                    d.plateKey = plate.Key; d.PlateWas = plate.transform.position;
                    d.poor = verdict == Menu.Verdict.Poor;
                    d.quality = q;
                    d.price = dish != null ? (d.poor ? Mathf.Round(dish.price * 0.5f * 10f) / 10f : dish.price) : 0f;
                    d.cost = st.bits.Sum(b => { var i = Food.Get(b.id); return i != null ? i.price / Mathf.Max(1, i.uses) : 0f; });
                    if (d.poor) { shift.streak = 0; shift.poor++; d.tip = 0; }
                    else { d.tip = shift.Tip(d.price, frac, q); shift.streak++; shift.best = Mathf.Max(shift.best, shift.streak); }
                    d.server = _lastCarrier.GetValueOrDefault(plate.Key) ?? Nearest(plate.transform.position);
                    d.cook = st.cookName;
                    shift.served++;
                    d.SetPhase(Diner.Phase.Eating);
                    d.BiteDue(0);
                    if (d.poor) d.Say(Pick(st.bits.Any(b => b.cook < 0.6f) ? "Hmm, this isn't quite cooked... I'll eat it." : "It's a bit so-so, but thanks.", "Not your best, is it? Still, thank you."));
                    else { d.Say(Pick("Oh, lovely!", "That looks wonderful, thank you!", "Ooh, perfect.", "Smells amazing!")); d.FaceHappy(); }
                    Debug.Log($"[Restaurant] {d.dinerName} is served the {d.dish} by {d.server ?? "someone"} (cooked by {d.cook ?? "someone"}): {Food.Money(d.price)}{(d.tip > 0 ? " + tip " + Food.Money(d.tip) : "")}; streak {shift.streak}");
                    break;
                }
                case Menu.Verdict.Burnt:
                    d.Refuse(plate.Key, Sig(st));
                    shift.sentBack++; shift.streak = 0;
                    d.patience = Mathf.Max(1f, d.patience - d.patienceFull * 0.2f);
                    d.Say(Pick("It's burnt! I can't eat that.", "Oh dear, this is burnt to a crisp. Could I have another?"));
                    d.FaceSad();
                    break;
                case Menu.Verdict.Wrong:
                    d.Refuse(plate.Key, Sig(st));
                    shift.sentBack++;
                    d.patience = Mathf.Max(1f, d.patience - d.patienceFull * 0.15f);
                    d.Say($"That's {Article(named)}. I asked for the {d.dish}.");
                    break;
            }
            _sendSureAt = 0;
        }

        bool PlateStill(Diner d)
        {
            if (d.plateKey == null || !Placed.All.TryGetValue(d.plateKey, out var p) || p == null || !p.gameObject.activeInHierarchy) return false;
            var v = p.GetComponent<Vessel>();
            if (v == null || v.S.bits.Count == 0) return false;
            var f = p.transform.position - d.PlateWas; f.y = 0;
            var s = site.SeatOf(d.seatKey);
            float top = s != null ? s.table.topY : d.PlateWas.y;
            if (f.magnitude > 0.2f || Mathf.Abs(p.transform.position.y - d.PlateWas.y) > 0.08f) return false;
            if (Held(d.plateKey) || Flying(v)) return false;
            return true;
        }

        /// <summary>Their plate went (knocked off, kicked, taken back): they wait again, with half their patience.</summary>
        void Unserve(Diner d)
        {
            shift.served--; if (d.poor) shift.poor--;
            shift.streak = 0;
            d.plateKey = null; d.price = d.tip = d.cost = 0; d.poor = false;
            d.SetPhase(Diner.Phase.Waiting);
            d.patience = d.patienceFull * 0.5f;
            _sendSureAt = 0;
        }

        void Pay(Diner d)
        {
            if (d.paid) return;
            d.paid = true;
            shift.takings += d.price; shift.tips += d.tip; shift.costs += d.cost;
            if (!string.IsNullOrEmpty(d.server)) shift.jobs.Add(d.server);
            if (!string.IsNullOrEmpty(d.cook) && People().Any(x => x.name == d.cook)) shift.jobs.Add(d.cook);
            if (d.poor || d.person == null || !d.person.TableLine("thanks", d.dish))
                d.Say(d.poor ? Pick("Thanks. Here you are.", "There you go.") : Pick("That was delicious. Thank you!", "Lovely meal. Keep the change!", "Wonderful, thank you. I'll be back!"));
            if (d.person != null) d.person.AtTable($"You ate the {d.dish} at {site?.name}{(d.poor ? " (it wasn't good)" : " and enjoyed it")}{(string.IsNullOrEmpty(d.cook) ? "" : "; " + d.cook + " cooked it")}{(string.IsNullOrEmpty(d.server) ? "" : ", " + d.server + " brought it")}. You paid and are on your way.");
            Debug.Log($"[Restaurant] {d.dinerName} paid {Food.Money(d.price)}{(d.tip > 0 ? " and a tip of " + Food.Money(d.tip) : "")} for the {d.dish} (ingredients {Food.Money(d.cost)}); the pot is {Food.Money(shift.Pot)}");
            if (site != null) Together.Games.Sounds.Play("clink", d.Position + Vector3.up, 0.4f, 1.2f);
            // the dirty plate goes back to the sink to be washed
            if (d.plateKey != null && Placed.All.TryGetValue(d.plateKey, out var p) && p != null && site != null)
            {
                var to = site.WashSpot(_washed++ % 6);
                HouseLayout.Apply(new HouseLayout.State { key = p.key, id = p.catalogueId, present = true, pos = to, rot = p.transform.rotation }, true);
            }
        }

        void StormOff(Diner d, string words)
        {
            d.stormedOff = true;
            shift.walkedOut++; shift.streak = 0;
            d.Say(words);
            if (d.person != null) d.person.AtTable($"You gave up waiting at {site?.name} and walked out without eating.");
            d.FaceAngry();
            Debug.Log($"[Restaurant] {d.dinerName} walked out ({d.phase}{(d.dish != null ? ", waiting for the " + d.dish : "")})");
            Leave(d);
        }

        void Leave(Diner d)
        {
            var s = d.seatKey != null && site != null ? site.SeatOf(d.seatKey) : null;
            d.StandUp(s);
            d.seatKey = null;
            d.SetPhase(Diner.Phase.Leaving);
            var across = Vector3.Cross(Vector3.up, site.outward).normalized;
            var away = site.street + across * (_rnd.Next(2) == 0 ? 7f : -7f);
            if (!map.Snap(away, out var on, 3f)) on = site.street;
            if (!d.GoTo(map, on, () => Gone(d))) Gone(d);
            _sendSureAt = 0;
        }

        void Gone(Diner d)
        {
            if (d == null) return;
            Debug.Log($"[Restaurant] {d.dinerName} has gone");
            diners.Remove(d.id);
            Destroy(d.gameObject);
            _sendSureAt = 0;
        }

        /// <summary>Something there moved: anyone whose seat went (or moved away) stands up and finds another.</summary>
        void Reseat()
        {
            foreach (var d in diners.Values.ToList())
            {
                if (d == null || d.seatKey == null) continue;
                var s = site.SeatOf(d.seatKey);
                bool moved = s == null || (d.Seated && (s.point - d.Position).magnitude > 0.3f);
                if (!moved) continue;
                Debug.Log($"[Restaurant] {d.dinerName}'s seat {(s == null ? "was taken away" : "was moved")} ({d.phase})");
                if (d.phase == Diner.Phase.Eating) { d.StandUp(null); continue; }      // (they finish standing, plate and all)
                d.StandUp(null);
                d.seatKey = null;
                if (d.phase == Diner.Phase.Reading || d.phase == Diner.Phase.Waiting || d.phase == Diner.Phase.ToSeat)
                {
                    d.Say(Pick("Oh! Where's my chair gone?", "Hey, I was sitting there!", "Right... I'll find another seat."));
                    float keep = d.patience, full = d.patienceFull;
                    if (!TrySeat(d))
                    {
                        d.SetPhase(Diner.Phase.Queueing);
                        d.patience = d.patienceFull = shift.SeatPatience;
                    }
                    if (d.dish != null) { d.patience = keep; d.patienceFull = full; }
                }
            }
            _sendSureAt = 0;
        }

        string Nearest(Vector3 at)
        {
            string best = null; float bd = 3f;
            foreach (var (name, pos) in People()) { float d = Vector3.Distance(pos, at); if (d < bd) { bd = d; best = name; } }
            return best;
        }

        string Pick(params string[] lines) => lines[_rnd.Next(lines.Length)];
        static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);
        static string Article(string s) => string.IsNullOrEmpty(s) ? "nothing" : s.EndsWith("s") || s.StartsWith("chips") || s.StartsWith("fries") ? s : ("aeiou".IndexOf(char.ToLowerInvariant(s[0])) >= 0 ? "an " : "a ") + s;

        // ------------------------------------------------------------------ telling everyone

        JObject Build()
        {
            var j = new JObject
            {
                ["open"] = true, ["sign"] = shift.signKey, ["place"] = shift.place, ["mode"] = shift.mode, ["left"] = Mathf.Round(shift.Left), ["closing"] = shift.closing,
                ["streak"] = shift.streak, ["served"] = shift.served, ["walked"] = shift.walkedOut, ["pot"] = Mathf.Round(shift.Pot * 100f) / 100f,
                ["menu"] = new JArray(shift.menu.Select(m => new JObject { ["n"] = m.name, ["p"] = m.price })),
                ["d"] = new JArray(diners.Values.Where(x => x != null).OrderBy(x => x.id).Select(x => new JObject
                {
                    ["i"] = x.id, ["n"] = x.dinerName, ["l"] = x.look, ["ph"] = (int)x.phase, ["dish"] = x.dish, ["t"] = x.tableNumber, ["s"] = x.seatNumber, ["seat"] = x.seatKey,
                    ["pat"] = x.patienceFull > 0 ? Mathf.Round(x.patience / x.patienceFull * 100f) / 100f : 1f, ["plate"] = x.plateKey,
                })),
            };
            return j;
        }

        void SendState(bool now)
        {
            var j = shift != null ? Build() : new JObject { ["open"] = false };
            View = j;
            if (_net == null || !_net.InRoom || !_net.IsHost) return;
            string text = j.ToString(Formatting.None);
            bool sure = Time.time > _sendSureAt;
            if (!now && !sure && (text == _sent || Time.time < _sendAt)) return;
            _sent = text; _sendAt = Time.time + 0.5f;
            if (sure) _sendSureAt = Time.time + 2f;
            _net.SendEnvelope(NetGame.Everyone, "rest.state", text);
        }

        void SendWhere()
        {
            if (_net == null || !_net.InRoom || !_net.IsHost || diners.Count == 0) return;
            bool sure = Time.time > _atSureAt;
            if (!sure && Time.time < _atAt) return;
            _atAt = Time.time + 0.12f;
            if (sure) _atSureAt = Time.time + 1f;
            _net.SendEnvelope(NetGame.Everyone, "rest.at", string.Join(";", diners.Values.Where(x => x != null).Select(x => x.At())), null, !sure);
        }

        // ------------------------------------------------------------------ messages

        void OnEnvelope(byte from, string kind, string header, byte[] data)
        {
            if (kind == null || !kind.StartsWith("rest.")) return;
            if (_net != null && _net.InRoom && from == _net.MyId) return;
            try { Handle(from, kind, header, data); }
            catch (Exception e) { Debug.LogWarning($"[Restaurant] bad '{kind}' message from {from}: {e.Message}"); }
        }

        void Handle(byte from, string kind, string header, byte[] data)
        {
            switch (kind)
            {
                case "rest.do":
                    if (!_net.IsHost) break;
                    var a = JObject.Parse(header);
                    Handle((string)a["a"], (string)a["mode"], (string)a["sign"], _net.NameOf(from) ?? "Someone", from);
                    break;
                case "rest.said":
                    Together.Games.GamesHub.Hint(header, 6f);
                    Debug.Log("[Restaurant] the host says: " + header);
                    break;
                case "rest.state":
                    if (_net.IsHost || from != RelayProtocol.HostId) break;
                    Heard(JObject.Parse(header));
                    break;
                case "rest.at":
                    if (_net.IsHost || from != RelayProtocol.HostId) break;
                    HeardWhere(header);
                    break;
                case "rest.end":
                    if (_net.IsHost || from != RelayProtocol.HostId) break;
                    var card = JObject.Parse(header);
                    Results.Add(card);
                    Tickets.Card(card);
                    break;
                case "rest.want":
                    Looks.Wanted(from, header);
                    break;
                case "rest.look":
                    if (from != RelayProtocol.HostId) break;
                    Looks.Arrived(header, data);
                    break;
            }
        }

        /// <summary>A guest: how the restaurant stands, as the host says.</summary>
        void Heard(JObject j)
        {
            View = j;
            var seen = new HashSet<int>();
            foreach (var x in j["d"] as JArray ?? new JArray())
            {
                int id = (int)x["i"];
                seen.Add(id);
                if (!diners.TryGetValue(id, out var d) || d == null) diners[id] = d = Diner.Make(id, (string)x["l"], (string)x["n"]);
                d.phase = (Diner.Phase)(int)x["ph"];
                d.dish = (string)x["dish"];
                d.tableNumber = (int?)x["t"] ?? 0; d.seatNumber = (int?)x["s"] ?? 0; d.seatKey = (string)x["seat"]; d.plateKey = (string)x["plate"];
                d.patienceFull = 1f; d.patience = (float?)x["pat"] ?? 1f;
            }
            foreach (var id in diners.Keys.Where(k => !seen.Contains(k)).ToList())
            {
                if (diners[id] != null) Destroy(diners[id].gameObject);
                diners.Remove(id);
            }
        }

        void HeardWhere(string header)
        {
            var c = CultureInfo.InvariantCulture;
            foreach (var one in (header ?? "").Split(';'))
            {
                var p = one.Split(',');
                if (p.Length < 7 || !int.TryParse(p[0], out int id) || !diners.TryGetValue(id, out var d) || d == null) continue;
                if (!float.TryParse(p[1], NumberStyles.Float, c, out float x) || !float.TryParse(p[2], NumberStyles.Float, c, out float y) || !float.TryParse(p[3], NumberStyles.Float, c, out float z)
                    || !float.TryParse(p[4], NumberStyles.Float, c, out float yaw) || !float.TryParse(p[5], NumberStyles.Float, c, out float speed)) continue;
                d.Heard(new Vector3(x, y, z), yaw, Mathf.Clamp(speed, 0, 3), p[6] == "1");
            }
        }

        // ------------------------------------------------------------------ for the test and the AI

        public Diner DinerAt(int id) => diners.TryGetValue(id, out var d) ? d : null;
        public void SpawnNow() { if (shift != null && site != null && map.Ready) Spawn(); }
    }
}
