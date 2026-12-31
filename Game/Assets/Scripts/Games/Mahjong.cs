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
    /// Mahjong at the mahjong table, Hong Kong rules, for four: anyone can take a side (E at that side of the table),
    /// companions sit in too and play their own hands, and any side nobody has is played by the table. The host's game
    /// keeps the truth (the wall, every hand, whose turn) and tells everyone; each player's game only asks.
    ///
    /// Playing: your tiles stand facing you. On your turn point at one and click (or press E) to throw it. When
    /// someone throws a tile you can use, little lacquer tokens rise over your tiles (Win, Kong, Pung, Chow, Pass):
    /// point and click one. A sign over the table says whose turn it is, what was thrown, how near your hand is to
    /// winning, and what you can do. When the hand is over every hand is laid down face up, the sign gives the score,
    /// and the Deal token starts the next. E on the table (twice) while playing gets up from it.
    /// </summary>
    public class MahjongTable : MonoBehaviour, IUsable
    {
        public static readonly List<MahjongTable> All = new List<MahjongTable>();
        public const byte Empty = 0xFF, TablePlays = 0xFE;

        public class Seat
        {
            public byte owner = Empty;
            public List<int> hand = new List<int>();
            public List<Meld> melds = new List<Meld>();
            public List<int> flowers = new List<int>();
            public List<int> discards = new List<int>();
            public int score;
        }

        // ---- the game (the host's truth; a copy everywhere else)
        public readonly Seat[] seats = { new Seat(), new Seat(), new Seat(), new Seat() };
        public string phase = "idle";          // idle, turn, claims, rob, over
        int[] _wall = Enumerable.Range(0, 144).ToArray();
        int _front, _back, _start;
        public int dealer, roundWind, turn, drawn = -1, lastDiscard = -1, discardSeat = -1, robTile = -1;
        int _discardsMade, _hands;
        bool _kongDraw;
        readonly string[] _responses = new string[4];
        float _claimUntil;
        public string result = "";
        public float LastPlayAt = -999f;

        Placed _placed;
        public string Key => _placed != null ? _placed.key : name;
        float _actAt, _confirmLeaveUntil;
        int _version, _shown = -1;
        static readonly System.Random _rng = new System.Random();

        void Awake()
        {
            _placed = GetComponent<Placed>();
            All.Add(this);
        }

        void Start()
        {
            if (Pending.TryGetValue(Key, out var h)) { Pending.Remove(Key); ReadState(h); }
        }

        void OnDestroy()
        {
            All.Remove(this);
            if (_root != null) Destroy(_root.gameObject);
        }

        static NetGame Net => NetGame.Instance;
        static bool IAmHost => Net == null || !Net.InRoom || Net.IsHost;
        static byte MyId => (byte)(Net != null && Net.InRoom ? Net.MyId : 0);
        public int MySeat => SeatOf(MyId);
        public int SeatOf(byte id) { for (int s = 0; s < 4; s++) if (seats[s].owner == id) return s; return -1; }
        public bool Playing => phase == "turn" || phase == "claims" || phase == "rob";
        /// <summary>Tiles still in the wall: those the front hasn't reached that the back hasn't taken.</summary>
        public int WallLeft
        {
            get
            {
                int left = 144 - _front;
                for (int j = 0; j < _back; j++) if (BackIndex(j) >= _front) left--;
                return Mathf.Max(0, left);
            }
        }

        bool TakenFromBack(int i) { for (int j = 0; j < _back; j++) if (BackIndex(j) == i) return true; return false; }
        public int SeatWind(int s) => (s - dealer + 4) % 4;
        bool AnyPeople => seats.Any(x => x.owner != Empty && x.owner != TablePlays);

        public string SeatName(int s)
        {
            byte o = seats[s].owner;
            if (o == Empty) return "nobody";
            if (o == TablePlays) return "the table";
            if (Net == null || !Net.InRoom) return o == MyId ? (Net != null ? Net.playerName : "you") : "someone";
            return GamesHub.NameOf(o);
        }

        // ------------------------------------------------------------------ what people do

        /// <summary>E on the table: take the side you're standing at; seated, deal the next hand; playing, get up (twice).</summary>
        public void Use(FirstPersonController by)
        {
            int mine = MySeat;
            if (mine < 0)
            {
                int side = SideNearest(by.transform.position);
                var o = seats[side].owner;
                if (o != Empty && o != TablePlays) { GamesHub.Hint($"{SeatName(side)} is sitting at that side. Go around to a free one.", 3f); return; }
                Ask(new JObject { ["op"] = "sit", ["seat"] = side });
                return;
            }
            if (!Playing) { Ask(new JObject { ["op"] = "deal" }); return; }
            if (Time.time > _confirmLeaveUntil)
            {
                _confirmLeaveUntil = Time.time + 3f;
                GamesHub.Hint("Press E on the table again to get up from the game (the table plays your hand for you).", 3f);
                return;
            }
            _confirmLeaveUntil = 0;
            Ask(new JObject { ["op"] = "leave" });
        }

        /// <summary>Which side of the table a spot is at (0 is the side at the table's front).</summary>
        public int SideNearest(Vector3 world)
        {
            var d = transform.InverseTransformPoint(world) - CentreLocal;
            d.y = 0;
            int best = 0; float bestDot = -9;
            for (int s = 0; s < 4; s++) { float dot = Vector3.Dot(d.normalized, SeatRot(s) * Vector3.back); if (dot > bestDot) { bestDot = dot; best = s; } }
            return best;
        }

        /// <summary>Where someone sitting at a side would be (on the floor, a little way back from the edge), and the way they'd face.</summary>
        public (Vector3 at, Quaternion facing) Place(int s)
        {
            var lb = Tool.LocalBounds(transform);
            var local = CentreLocal + SeatRot(s) * Vector3.back * (Mathf.Max(lb.extents.x, lb.extents.z) + 0.38f);
            local.y = lb.min.y;
            var at = transform.TransformPoint(local);
            var fwd = transform.TransformDirection(SeatRot(s) * Vector3.forward); fwd.y = 0;
            return (at, Quaternion.LookRotation(fwd.normalized, Vector3.up));
        }

        Vector3 CentreLocal { get { var lb = Tool.LocalBounds(transform); return new Vector3(lb.center.x, 0, lb.center.z); } }

        /// <summary>Asks the host's game to do something (does it at once if this is the host's game).</summary>
        public void Ask(JObject h)
        {
            h["t"] = Key;
            if (IAmHost) Act(MyId, h);
            else Net.SendEnvelope(RelayProtocol.HostId, "mahjong", h.ToString(Newtonsoft.Json.Formatting.None));
        }

        // ------------------------------------------------------------------ the host's side: the rules in play

        /// <summary>The host hears someone ask for something.</summary>
        public void Act(byte from, JObject h)
        {
            if (!IAmHost) return;
            string op = (string)h["op"];
            int seat = SeatOf(from);
            switch (op)
            {
                case "sit":
                {
                    int s = Mathf.Clamp((int?)h["seat"] ?? 0, 0, 3);
                    var o = seats[s].owner;
                    if (o != Empty && o != TablePlays) return;
                    if (seat >= 0) { if (Playing) return; seats[seat].owner = Empty; }
                    seats[s].owner = from;
                    Debug.Log($"[Mahjong] {Key}: {SeatName(s)} sits at the {WindNames[SeatWind(s)]} side");
                    break;
                }
                case "leave":
                    if (seat < 0) return;
                    seats[seat].owner = Playing ? TablePlays : Empty;
                    if (!AnyPeople) Stop();
                    break;
                case "deal":
                    if (seat < 0 || Playing) return;
                    Deal();
                    break;
                default:
                    if (seat < 0) return;
                    Play(seat, h);
                    break;
            }
            Changed();
        }

        /// <summary>A seated player's move (a person's, a companion's, or the table's for a side nobody has).</summary>
        void Play(int seat, JObject h)
        {
            var me = seats[seat];
            switch ((string)h["op"])
            {
                case "discard":
                {
                    int tile = (int?)h["tile"] ?? -1;
                    if (phase != "turn" || turn != seat || !me.hand.Contains(tile)) return;
                    Throw(seat, tile);
                    break;
                }
                case "tsumo":
                {
                    if (phase != "turn" || turn != seat) return;
                    var sc = WinScore(seat, -1, true, false);
                    if (sc == null || sc.faan < MinFaan) return;
                    Won(seat, -1, sc, drawn);
                    break;
                }
                case "kong":
                {
                    int kind = (int?)h["kind"] ?? -1;
                    if (phase != "turn" || turn != seat || !SelfKongs(seat).Contains(kind)) return;
                    SelfKong(seat, kind);
                    break;
                }
                case "claim":
                {
                    if ((phase != "claims" && phase != "rob") || _responses[seat] != null) return;
                    string c = (string)h["c"] ?? "pass";
                    if (c != "pass")
                    {
                        var ok = ClaimOptions(seat).Any(o => o.c == c && (c != "chow" || (h["a"] != null && o.a == (int)h["a"] && o.b == (int)h["b"])));
                        if (!ok) return;
                    }
                    _responses[seat] = c == "chow" ? $"chow:{(int)h["a"]}:{(int)h["b"]}" : c;
                    TryResolve();
                    break;
                }
            }
        }

        void Stop()
        {
            phase = "idle";
            foreach (var s in seats) { s.hand.Clear(); s.melds.Clear(); s.flowers.Clear(); s.discards.Clear(); s.score = 0; if (s.owner == TablePlays) s.owner = Empty; }
            _wall = Enumerable.Range(0, 144).ToArray();
            _front = _back = 0;
            result = "";
            dealer = 0; roundWind = 0; _hands = 0;
            Debug.Log($"[Mahjong] {Key}: everyone got up; the game is over");
        }

        void Deal()
        {
            if (_hands == 0) foreach (var s in seats) s.score = 0;
            foreach (var s in seats)
            {
                if (s.owner == Empty) s.owner = TablePlays;
                s.hand.Clear(); s.melds.Clear(); s.flowers.Clear(); s.discards.Clear();
            }
            // shuffle, and break the wall where the dice say, in front of the dealer
            for (int i = 143; i > 0; i--) { int j = _rng.Next(i + 1); (_wall[i], _wall[j]) = (_wall[j], _wall[i]); }
            int dice = _rng.Next(1, 7) + _rng.Next(1, 7) + _rng.Next(1, 7);
            _start = (dealer * 18 + dice) % 72;
            _front = _back = 0;
            result = "";
            _discardsMade = 0;
            _kongDraw = false;
            lastDiscard = discardSeat = robTile = -1;
            for (int round = 0; round < 13; round++)
                for (int k = 0; k < 4; k++) seats[(dealer + k) % 4].hand.Add(_wall[_front++]);
            seats[dealer].hand.Add(_wall[_front++]);
            drawn = seats[dealer].hand[13];
            // flowers and seasons are put aside and made up from the back of the wall, dealer first
            for (int k = 0; k < 4; k++)
            {
                var s = seats[(dealer + k) % 4];
                while (s.hand.Any(IsBonus))
                {
                    int b = s.hand.First(IsBonus);
                    s.hand.Remove(b); s.flowers.Add(b);
                    int got = FromBack();
                    if (got < 0) break;
                    s.hand.Add(got);
                    if ((dealer + k) % 4 == dealer) drawn = got;
                }
            }
            turn = dealer;
            phase = "turn";
            _hands++;
            Sounds.Play("rack", transform.position + Vector3.up * 0.8f, 0.7f, 1.25f);
            Debug.Log($"[Mahjong] {Key}: hand {_hands} dealt; {SeatName(dealer)} deals, round of the {WindNames[roundWind]} wind");
        }

        int BackIndex(int j) => 142 - 2 * (j / 2) + (j % 2);

        int FromBack()
        {
            if (WallLeft <= 0) return -1;
            while (BackIndex(_back) < _front) _back++;      // (the front has come round to here already)
            return _wall[BackIndex(_back++)];
        }

        /// <summary>A tile from the front of the wall into a hand (a flower or season is set aside and made up from the back). False if the wall is used up.</summary>
        bool Draw(int seat, bool fromBack)
        {
            var s = seats[seat];
            while (true)
            {
                if (WallLeft <= 0) return false;
                int t;
                if (fromBack) t = FromBack();
                else { while (TakenFromBack(_front)) _front++; t = _wall[_front++]; }
                if (IsBonus(t)) { s.flowers.Add(t); fromBack = true; _kongDraw = true; continue; }
                s.hand.Add(t);
                drawn = t;
                return true;
            }
        }

        void Throw(int seat, int tile)
        {
            var s = seats[seat];
            s.hand.Remove(tile);
            s.discards.Add(tile);
            lastDiscard = tile; discardSeat = seat; drawn = -1;
            _discardsMade++;
            _kongDraw = false;
            LastPlayAt = Time.time;
            Sounds.Play("click", transform.position + Vector3.up * 0.8f, 0.5f, 0.75f);
            OpenClaims("claims");
        }

        /// <summary>After a throw (or a kong someone might rob): who could use it is asked; the rest pass at once.</summary>
        void OpenClaims(string kind)
        {
            phase = kind;
            bool people = false;
            for (int s = 0; s < 4; s++)
            {
                _responses[s] = null;
                bool mine = s == (kind == "claims" ? discardSeat : turn);
                if (mine || ClaimOptions(s).Count == 0) { _responses[s] = "pass"; continue; }
                if (seats[s].owner == TablePlays) _responses[s] = BotClaim(s);
                else people = true;
            }
            _claimUntil = Time.time + (people ? 14f : 0f);
            TryResolve();
        }

        public struct Claim { public string c; public int a, b; public string label; }

        /// <summary>What a side can do with the tile just thrown (or the tile being added to a kong): win, kong, pung, chow.</summary>
        public List<Claim> ClaimOptions(int seat)
        {
            var list = new List<Claim>();
            if (phase == "claims")
            {
                if (seat == discardSeat || lastDiscard < 0) return list;
                int k = Kind(lastDiscard);
                var c = Counts(seats[seat].hand);
                var sc = WinScore(seat, lastDiscard, false, false);
                if (sc != null && sc.faan >= MinFaan) list.Add(new Claim { c = "win", label = "Win!" });
                if (c[k] >= 3 && WallLeft > 0) list.Add(new Claim { c = "kong", label = "Kong" });
                if (c[k] >= 2) list.Add(new Claim { c = "pung", label = "Pung" });
                if (seat == (discardSeat + 1) % 4)
                    foreach (var (a, b) in ChowOptions(seats[seat].hand, k))
                    {
                        var ks = new[] { Kind(a), Kind(b), k }.OrderBy(x => x).ToArray();
                        list.Add(new Claim { c = "chow", a = a, b = b, label = $"Chow {ks[0] % 9 + 1}-{ks[1] % 9 + 1}-{ks[2] % 9 + 1}" });
                    }
            }
            else if (phase == "rob")
            {
                if (seat == turn || robTile < 0) return list;
                var sc = WinScore(seat, robTile, false, true);
                if (sc != null && sc.faan >= MinFaan) list.Add(new Claim { c = "win", label = "Rob the kong!" });
            }
            return list;
        }

        /// <summary>Kongs a side can make on its own turn: four alike in the hand, or the fourth to a pung it has out.</summary>
        public List<int> SelfKongs(int seat)
        {
            var list = new List<int>();
            if (WallLeft <= 0) return list;
            var s = seats[seat];
            var c = Counts(s.hand);
            for (int k = 0; k < Kinds; k++) if (c[k] == 4) list.Add(k);
            foreach (var m in s.melds) if (m.type == MeldType.Pung && c[m.kind] >= 1) list.Add(m.kind);
            return list;
        }

        WinContext Context(int seat, bool selfDrawn, bool robbing)
        {
            return new WinContext
            {
                seatWind = SeatWind(seat), roundWind = roundWind, selfDrawn = selfDrawn, flowers = seats[seat].flowers,
                lastTile = WallLeft <= 0, kongReplacement = selfDrawn && _kongDraw, robbedKong = robbing,
                heavenly = selfDrawn && seat == dealer && _discardsMade == 0 && seats.All(x => x.melds.Count == 0),
                earthly = !selfDrawn && !robbing && _discardsMade == 1 && discardSeat == dealer && seats.All(x => x.melds.Count == 0),
            };
        }

        /// <summary>The score this side's hand would make with this tile (-1: as it stands, having drawn), or null if it doesn't win.</summary>
        public Score WinScore(int seat, int tile, bool selfDrawn, bool robbing)
        {
            var s = seats[seat];
            var c = Counts(s.hand);
            if (tile >= 0) { int k = Kind(tile); if (k >= Kinds) return null; c[k]++; }
            return Faan(c, s.melds, Context(seat, selfDrawn, robbing));
        }

        void TryResolve()
        {
            if (phase != "claims" && phase != "rob") return;
            bool timeUp = Time.time >= _claimUntil;
            if (!timeUp && _responses.Any(r => r == null)) return;
            for (int s = 0; s < 4; s++) if (_responses[s] == null) _responses[s] = "pass";
            int from = phase == "claims" ? discardSeat : turn;
            // a win first (the nearest to the thrower's right if two can), then a pung or kong, then a chow
            for (int i = 1; i < 4; i++)
            {
                int s = (from + i) % 4;
                if (_responses[s] != "win") continue;
                int tile = phase == "claims" ? lastDiscard : robTile;
                var sc = WinScore(s, tile, false, phase == "rob");
                if (phase == "claims") seats[from].discards.Remove(tile);
                else seats[from].hand.Remove(tile);
                seats[s].hand.Add(tile);
                Won(s, from, sc, tile);
                return;
            }
            if (phase == "rob")
            {
                // nobody robbed it: the kong is made, and a tile comes from the back of the wall
                var m = seats[turn].melds.First(x => x.type == MeldType.Pung && x.kind == Kind(robTile));
                seats[turn].hand.Remove(robTile);
                m.type = MeldType.Kong; m.tiles.Add(robTile);
                robTile = -1;
                phase = "turn";
                if (!Draw(turn, true)) { Drawn(); return; }
                _kongDraw = true;
                return;
            }
            for (int i = 1; i < 4; i++)
            {
                int s = (from + i) % 4;
                var r = _responses[s];
                if (r != "pung" && r != "kong") continue;
                int k = Kind(lastDiscard);
                var hand = seats[s].hand;
                var meld = new Meld { type = r == "kong" ? MeldType.Kong : MeldType.Pung, kind = k, from = from };
                foreach (var t in hand.Where(t => Kind(t) == k).Take(r == "kong" ? 3 : 2).ToList()) { hand.Remove(t); meld.tiles.Add(t); }
                meld.tiles.Insert(1, lastDiscard);
                seats[from].discards.Remove(lastDiscard);
                seats[s].melds.Add(meld);
                Claimed(s);
                if (r == "kong") { if (!Draw(s, true)) { Drawn(); return; } _kongDraw = true; }
                return;
            }
            {
                int s = (from + 1) % 4;
                var r = _responses[s];
                if (r != null && r.StartsWith("chow:"))
                {
                    var p = r.Split(':');
                    int a = int.Parse(p[1]), b = int.Parse(p[2]);
                    var hand = seats[s].hand;
                    if (hand.Contains(a) && hand.Contains(b))
                    {
                        hand.Remove(a); hand.Remove(b);
                        var tiles = new List<int> { a, b, lastDiscard }.OrderBy(Kind).ToList();
                        seats[s].melds.Add(new Meld { type = MeldType.Chow, kind = Kind(tiles[0]), tiles = tiles, from = from });
                        seats[from].discards.Remove(lastDiscard);
                        Claimed(s);
                        return;
                    }
                }
            }
            // nobody wants it: the next side draws
            turn = (from + 1) % 4;
            phase = "turn";
            lastDiscard = -1;
            if (!Draw(turn, false)) Drawn();
        }

        void Claimed(int seat)
        {
            Sounds.Play("click", transform.position + Vector3.up * 0.8f, 0.6f, 0.9f);
            Debug.Log($"[Mahjong] {Key}: {SeatName(seat)} claims the {Name(Kind(lastDiscard))}");
            turn = seat; phase = "turn"; drawn = -1; lastDiscard = -1;
        }

        void SelfKong(int seat, int kind)
        {
            var s = seats[seat];
            var c = Counts(s.hand);
            if (c[kind] == 4)
            {
                var m = new Meld { type = MeldType.ConcealedKong, kind = kind };
                foreach (var t in s.hand.Where(t => Kind(t) == kind).ToList()) { s.hand.Remove(t); m.tiles.Add(t); }
                s.melds.Add(m);
                if (!Draw(seat, true)) { Drawn(); return; }
                _kongDraw = true;
                return;
            }
            // the fourth to a pung that's out: anyone who could win with it may rob it first
            robTile = s.hand.First(t => Kind(t) == kind);
            drawn = -1;
            OpenClaims("rob");
        }

        void Won(int seat, int payer, Score sc, int tile)
        {
            int pts = Points(sc.faan);
            var w = seats[seat];
            string how;
            if (payer < 0)
            {
                for (int s = 0; s < 4; s++) if (s != seat) { seats[s].score -= pts; w.score += pts; }
                how = "drawing the winning tile";
            }
            else
            {
                seats[payer].score -= pts; w.score += pts;
                for (int s = 0; s < 4; s++) if (s != seat && s != payer) { seats[s].score -= pts / 2; w.score += pts / 2; }
                how = $"{SeatName(payer)}'s {Name(Kind(tile))}";
            }
            result = $"{SeatName(seat)} won with {how}: {sc.faan} faan ({string.Join(", ", sc.why)}), {(payer < 0 ? pts * 3 : pts * 2)} points.";
            phase = "over";
            drawn = tile;
            if (seat != dealer) NextDealer();
            Sounds.Play("rack", transform.position + Vector3.up * 0.8f, 0.6f, 1.5f);
            Debug.Log($"[Mahjong] {Key}: {result}");
        }

        void Drawn()
        {
            result = $"The wall ran out and nobody won. {SeatName(dealer)} deals again.";
            phase = "over";
            drawn = -1;
            Debug.Log($"[Mahjong] {Key}: {result} ({string.Join("; ", Enumerable.Range(0, 4).Select(s => { var c = Counts(seats[s].hand); int sh = Shanten(c, seats[s].melds.Count); var best = sh == 0 ? Waits(c, seats[s].melds.Count).Select(k => { c[k]++; var f = Faan(c, seats[s].melds, Context(s, true, false)); c[k]--; return f != null ? f.faan : -1; }).DefaultIfEmpty(-1).Max() : -1; return $"{SeatName(s)} {sh} from ready{(best >= 0 ? $", would have made {best} faan" : "")}"; }))})");
        }

        void NextDealer()
        {
            dealer = (dealer + 1) % 4;
            if (dealer == 0) roundWind = (roundWind + 1) % 4;
        }

        // ------------------------------------------------------------------ players who aren't people

        /// <summary>The tiles everyone can see (thrown, and laid out in sets), by kind: what a careful player counts.</summary>
        int[] Seen()
        {
            var c = new int[Kinds];
            foreach (var s in seats)
            {
                foreach (var t in s.discards) if (Kind(t) < Kinds) c[Kind(t)]++;
                foreach (var m in s.melds) foreach (var t in m.tiles) if (Kind(t) < Kinds) c[Kind(t)]++;
            }
            return c;
        }

        string BotClaim(int seat)
        {
            var opts = ClaimOptions(seat);
            if (opts.Any(o => o.c == "win")) return "win";
            if (phase != "claims") return "pass";
            var s = seats[seat];
            int k = Kind(lastDiscard);
            if (opts.Any(o => o.c == "kong") && WantsPung(s.hand, s.melds.Count, k, SeatWind(seat), roundWind)) return "kong";
            if (opts.Any(o => o.c == "pung") && WantsPung(s.hand, s.melds.Count, k, SeatWind(seat), roundWind)) return "pung";
            if (opts.Any(o => o.c == "chow"))
            {
                var ch = WantsChow(s.hand, s.melds.Count, k);
                if (ch != null) return $"chow:{ch[0]}:{ch[1]}";
            }
            return "pass";
        }

        /// <summary>What a side that isn't a person would do now (null: nothing to do).</summary>
        JObject BotMove(int seat)
        {
            var s = seats[seat];
            if (phase == "turn" && turn == seat)
            {
                var sc = WinScore(seat, -1, true, false);
                if (sc != null && sc.faan >= MinFaan) return new JObject { ["op"] = "tsumo" };
                foreach (var k in SelfKongs(seat))
                {
                    // a kong only if it doesn't spoil the hand
                    var c = Counts(s.hand);
                    int before = Shanten(c, s.melds.Count);
                    int n = c[k];
                    c[k] = 0;
                    int after = Shanten(c, s.melds.Count + (n == 4 ? 1 : 0));
                    if (after <= before) return new JObject { ["op"] = "kong", ["kind"] = k };
                }
                return new JObject { ["op"] = "discard", ["tile"] = ChooseDiscard(s.hand, s.melds.Count, Seen(), SeatWind(seat), roundWind) };
            }
            if ((phase == "claims" || phase == "rob") && _responses[seat] == null)
            {
                var r = BotClaim(seat);
                var h = new JObject { ["op"] = "claim", ["c"] = r.StartsWith("chow") ? "chow" : r };
                if (r.StartsWith("chow:")) { var p = r.Split(':'); h["a"] = int.Parse(p[1]); h["b"] = int.Parse(p[2]); }
                return h;
            }
            return null;
        }

        /// <summary>The host plays the sides the table has; a companion's game plays her own side (she sat down to play).</summary>
        void DriveBots()
        {
            if (!Playing || Time.time < _actAt) return;
            if (IAmHost)
            {
                if ((phase == "claims" || phase == "rob") && Time.time >= _claimUntil && _responses.Any(r => r == null)) { TryResolve(); Changed(); return; }
                if (phase == "turn" && seats[turn].owner == TablePlays)
                {
                    var m = BotMove(turn);
                    if (m != null) { _actAt = Time.time + 0.9f; Play(turn, m); Changed(); }
                    return;
                }
            }
            if (NetGame.Headless || AutoPlayMine)
            {
                int me = MySeat;
                if (me < 0) return;
                var m = BotMove(me);
                if (m == null) return;
                _actAt = Time.time + 2.5f;      // (asked: wait for the host's answer before asking again)
                Ask(m);
            }
        }

        // ------------------------------------------------------------------ telling everyone

        void Changed()
        {
            _version++;
            _actAt = Mathf.Max(_actAt, Time.time + (phase == "turn" && seats[turn].owner == TablePlays ? 0.9f : 0.1f));
            if (Net != null && Net.InRoom && Net.IsHost) Net.SendEnvelope(NetGame.Everyone, "mahjong", StateJson().ToString(Newtonsoft.Json.Formatting.None));
        }

        public void SendStateTo(byte id)
        {
            if (Net != null && Net.InRoom && Net.IsHost) Net.SendEnvelope(id, "mahjong", StateJson().ToString(Newtonsoft.Json.Formatting.None));
        }

        JObject StateJson()
        {
            var ss = new JArray();
            foreach (var s in seats)
            {
                var melds = new JArray();
                foreach (var m in s.melds) melds.Add(new JArray((int)m.type, m.kind, m.from, new JArray(m.tiles)));
                ss.Add(new JObject { ["o"] = s.owner, ["h"] = new JArray(s.hand), ["m"] = melds, ["f"] = new JArray(s.flowers), ["x"] = new JArray(s.discards), ["s"] = s.score });
            }
            return new JObject
            {
                ["t"] = Key, ["op"] = "state", ["ph"] = phase, ["w"] = new JArray(_wall), ["fr"] = _front, ["bk"] = _back, ["st"] = _start,
                ["d"] = dealer, ["rw"] = roundWind, ["tu"] = turn, ["dr"] = drawn, ["ld"] = lastDiscard, ["ls"] = discardSeat, ["rb"] = robTile,
                ["dm"] = _discardsMade, ["hn"] = _hands, ["kd"] = _kongDraw, ["rs"] = new JArray(_responses.Select(r => (JToken)r)),
                ["cu"] = Mathf.Max(0, _claimUntil - Time.time), ["res"] = result, ["seats"] = ss,
            };
        }

        public static readonly Dictionary<string, JObject> Pending = new Dictionary<string, JObject>();

        /// <summary>Test: this game plays its own side by itself, as a companion's does.</summary>
        public static bool AutoPlayMine;
        public int HandsDealt => _hands;

        /// <summary>Test: what's wrong with the table as it stands (a tile lost or doubled, a hand the wrong size), or null.</summary>
        public string Problem()
        {
            if (phase == "idle") return null;
            var gone = new HashSet<int>();
            for (int i = 0; i < _front; i++) gone.Add(i);
            for (int j = 0; j < _back; j++) gone.Add(BackIndex(j));
            var seen = new HashSet<int>();
            string dup = null;
            void Add(int t, string where) { if (t < 0 || t > 143) dup = $"tile {t} in {where}"; else if (!seen.Add(t)) dup = $"tile {t} twice ({where})"; }
            for (int i = 0; i < 144; i++) if (!gone.Contains(i)) Add(_wall[i], "the wall");
            for (int s = 0; s < 4; s++)
            {
                foreach (var t in seats[s].hand) Add(t, $"hand {s}");
                foreach (var m in seats[s].melds) foreach (var t in m.tiles) Add(t, $"sets {s}");
                foreach (var t in seats[s].flowers) Add(t, $"flowers {s}");
                foreach (var t in seats[s].discards) Add(t, $"thrown {s}");
                int size = seats[s].hand.Count + 3 * seats[s].melds.Count;
                bool fourteen = (phase == "turn" && turn == s) || (phase == "rob" && turn == s) || (phase == "over" && size == 14);
                if (size != (fourteen ? 14 : 13)) return $"side {s} has {seats[s].hand.Count} tiles in hand and {seats[s].melds.Count} sets in phase {phase} (turn {turn})";
                if (seats[s].hand.Any(IsBonus)) return $"side {s} kept a flower in hand";
            }
            if (phase == "claims" && lastDiscard >= 0 && !seats[discardSeat].discards.Contains(lastDiscard)) return "the tile thrown isn't among the thrown";
            if (dup != null) return dup;
            if (seen.Count != 144) return $"{144 - seen.Count} tiles lost";
            return null;
        }

        /// <summary>Test: a fingerprint of the table, the same in every game that agrees.</summary>
        public string Hash()
        {
            var j = StateJson(); j.Remove("cu"); j.Remove("rs");
            uint h = 2166136261;
            foreach (char ch in j.ToString(Newtonsoft.Json.Formatting.None)) { h ^= ch; h *= 16777619; }
            return h.ToString("x8");
        }

        /// <summary>A message for a mahjong table (the host's state, or, at the host, someone asking).</summary>
        public static void OnMessage(byte from, JObject h)
        {
            string key = (string)h["t"] ?? "";
            var t = All.FirstOrDefault(x => x.Key == key);
            if ((string)h["op"] == "state")
            {
                if (from != RelayProtocol.HostId) return;
                if (t == null) { Pending[key] = h; return; }
                t.ReadState(h);
                return;
            }
            if (t != null) t.Act(from, h);
        }

        void ReadState(JObject h)
        {
            string was = phase; int wasDiscards = _discardsMade;
            phase = (string)h["ph"] ?? "idle";
            var w = (JArray)h["w"];
            if (w != null && w.Count == 144) _wall = w.Select(x => Mathf.Clamp((int)x, 0, 143)).ToArray();
            _front = (int?)h["fr"] ?? 0; _back = (int?)h["bk"] ?? 0; _start = (int?)h["st"] ?? 0;
            dealer = (int?)h["d"] ?? 0; roundWind = (int?)h["rw"] ?? 0; turn = (int?)h["tu"] ?? 0;
            drawn = (int?)h["dr"] ?? -1; lastDiscard = (int?)h["ld"] ?? -1; discardSeat = (int?)h["ls"] ?? -1; robTile = (int?)h["rb"] ?? -1;
            _discardsMade = (int?)h["dm"] ?? 0; _hands = (int?)h["hn"] ?? 0; _kongDraw = (bool?)h["kd"] ?? false;
            if (h["rs"] is JArray rs) for (int i = 0; i < 4 && i < rs.Count; i++) _responses[i] = rs[i].Type == JTokenType.Null ? null : (string)rs[i];
            _claimUntil = Time.time + ((float?)h["cu"] ?? 0f);
            string res = (string)h["res"] ?? "";
            var ss = (JArray)h["seats"];
            for (int i = 0; i < 4 && ss != null && i < ss.Count; i++)
            {
                var j = (JObject)ss[i];
                var s = seats[i];
                s.owner = (byte)((int?)j["o"] ?? Empty);
                s.hand = ((JArray)j["h"]).Select(x => (int)x).ToList();
                s.flowers = ((JArray)j["f"]).Select(x => (int)x).ToList();
                s.discards = ((JArray)j["x"]).Select(x => (int)x).ToList();
                s.score = (int?)j["s"] ?? 0;
                s.melds = ((JArray)j["m"]).Select(x => { var a = (JArray)x; return new Meld { type = (MeldType)(int)a[0], kind = (int)a[1], from = (int)a[2], tiles = ((JArray)a[3]).Select(y => (int)y).ToList() }; }).ToList();
            }
            if (_discardsMade != wasDiscards) LastPlayAt = Time.time;
            if (res != result && res != "") { result = res; TellCompanion(); }
            result = res;
            _actAt = Time.time + 1.0f;      // (a companion takes a moment over her move)
            _version++;
        }

        /// <summary>A companion playing at the table hears how the hand ended.</summary>
        void TellCompanion()
        {
            if (!NetGame.Headless || MySeat < 0) return;
            var ai = FindFirstObjectByType<Together.AI.AiAgent>();
            if (ai != null) ai.Notice($"mahjong: {result} Points now: {string.Join(", ", Enumerable.Range(0, 4).Select(s => $"{SeatName(s)} {seats[s].score}"))}");
        }

        /// <summary>Someone left the room: their side is played by the table till the hand ends.</summary>
        public void Forget(byte id)
        {
            if (!IAmHost) return;
            int s = SeatOf(id);
            if (s < 0) return;
            seats[s].owner = Playing ? TablePlays : Empty;
            if (!AnyPeople) Stop();
            Changed();
        }

        // ------------------------------------------------------------------ every frame

        void Update()
        {
            using var tookHere = Hitches.Took("games");
            DriveBots();
            if (NetGame.Headless) return;
            Render();
            Pointing();
            UpdateSign();
        }

        // ------------------------------------------------------------------ the tiles on the table

        Transform _root;
        Transform[] _tiles;
        readonly Vector3[] _toPos = new Vector3[144];
        readonly Quaternion[] _toRot = new Quaternion[144];
        readonly bool[] _on = new bool[144];
        float _w = 0.0297f, _h = 0.04f, _d = 0.025f;      // a tile's width, height, depth (measured from the set)
        float _baize = -1;
        int _hover = -1;

        static Quaternion SeatRot(int s) => Quaternion.Euler(0, -90f * s, 0);

        void Build()
        {
            _root = new GameObject($"Mahjong tiles ({Key})").transform;
            _tiles = new Transform[144];
            var prefab = Resources.Load<GameObject>("Catalogue/mahjong_tiles");
            GameObject template = prefab != null ? Instantiate(prefab) : null;
            var byKind = new Dictionary<int, (GameObject go, Vector3 off, Quaternion rot, Vector3 scale)>();
            if (template != null)
            {
                template.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                foreach (var mr in template.GetComponentsInChildren<MeshRenderer>(true))
                {
                    int cut = mr.name.IndexOf("__", System.StringComparison.Ordinal);
                    if (cut < 0) continue;
                    string n = mr.name.Substring(cut + 2);
                    for (int k = 0; k < 42; k++)
                        if (MeshName(k) == n)
                        {
                            var b = mr.bounds;
                            var bottom = new Vector3(b.center.x, b.min.y, b.center.z);
                            byKind[k] = (mr.gameObject, mr.transform.position - bottom, mr.transform.rotation, mr.transform.lossyScale);
                            if (k == 0) { _w = b.size.x; _h = b.size.y; _d = b.size.z; }
                        }
                }
            }
            if (byKind.Count < 42) Debug.LogWarning($"[Mahjong] the set of tiles isn't all in the catalog ({byKind.Count} of 42 kinds): plain tiles stand in");
            for (int t = 0; t < 144; t++)
            {
                var wrap = new GameObject("tile " + t).transform;
                wrap.SetParent(_root, false);
                int k = Kind(t);
                if (byKind.TryGetValue(k, out var src))
                {
                    var g = Instantiate(src.go, wrap);
                    foreach (var c in g.GetComponentsInChildren<Collider>()) Destroy(c);
                    g.transform.localPosition = src.off;
                    g.transform.localRotation = src.rot;
                    g.transform.localScale = src.scale;
                }
                else
                {
                    var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(g.GetComponent<Collider>());
                    g.transform.SetParent(wrap, false);
                    g.transform.localScale = new Vector3(_w, _h, _d);
                    g.transform.localPosition = new Vector3(0, _h / 2, 0);
                }
                var box = wrap.gameObject.AddComponent<BoxCollider>();
                box.size = new Vector3(_w, _h, _d);
                box.center = new Vector3(0, _h / 2, 0);
                box.enabled = false;
                wrap.gameObject.AddComponent<MahjongTile>().Init(this, t);
                wrap.gameObject.SetActive(false);
                _tiles[t] = wrap;
            }
            if (template != null) Destroy(template);
        }

        void PlaceRoot()
        {
            var lb = Tool.LocalBounds(transform);
            if (_baize < 0)
            {
                _baize = lb.max.y - 0.035f;
                var top = transform.TransformPoint(new Vector3(lb.center.x, lb.max.y + 0.2f, lb.center.z));
                foreach (var hit in Physics.RaycastAll(top, Vector3.down, 1.0f, ~0, QueryTriggerInteraction.Ignore).OrderBy(x => x.distance))
                    if (hit.collider.transform.IsChildOf(transform)) { _baize = transform.InverseTransformPoint(hit.point).y; break; }
            }
            _root.position = transform.TransformPoint(new Vector3(lb.center.x, _baize, lb.center.z));
            _root.rotation = transform.rotation;
        }

        // poses in a side's own frame (x to the player's right, z away from them, y up from the cloth)
        void Standing(int t, int seat, float x, float z, bool towardsPlayer)
        {
            var q = SeatRot(seat);
            _toPos[t] = q * new Vector3(x, 0, z);
            _toRot[t] = q * Quaternion.LookRotation(towardsPlayer ? Vector3.back : Vector3.forward, Vector3.up);
            _on[t] = true;
        }

        void Lying(int t, int seat, float x, float z, bool faceUp, float y = 0, bool sideways = false)
        {
            var q = SeatRot(seat);
            var top = sideways ? Vector3.left : Vector3.forward;
            var face = faceUp ? Vector3.up : Vector3.down;
            var centre = new Vector3(x, y + _d / 2, z);
            _toPos[t] = q * (centre - top * _h / 2);
            _toRot[t] = q * Quaternion.LookRotation(face, top);
            _on[t] = true;
        }

        void Layout()
        {
            for (int t = 0; t < 144; t++) _on[t] = false;
            float W = _w + 0.0008f, H = _h;
            // the wall: 18 stacks of two in front of each side, ends tucked in like a pinwheel
            var gone = new HashSet<int>();
            if (phase != "idle")
            {
                for (int i = 0; i < _front; i++) gone.Add(i);
                for (int j = 0; j < _back; j++) gone.Add(BackIndex(j));
            }
            for (int i = 0; i < 144; i++)
            {
                if (gone.Contains(i)) continue;
                int stack = (_start + i / 2) % 72, seat = stack / 18, k = stack % 18;
                float x = -0.2875f + W / 2 + k * W;
                Lying(_wall[i], seat, x, -0.2675f, false, i % 2 == 0 ? _d : 0);
            }
            if (phase == "idle") return;
            bool over = phase == "over";
            int mine = MySeat;
            for (int s = 0; s < 4; s++)
            {
                var seat = seats[s];
                // the hand: sorted, the tile just drawn a little apart at the right
                bool withDrawn = drawn >= 0 && seat.hand.Contains(drawn) && (turn == s || over);
                var hand = seat.hand.Where(t => !(withDrawn && t == drawn)).OrderBy(Kind).ThenBy(t => t).ToList();
                int n = hand.Count + (withDrawn ? 1 : 0);
                float x0 = -(n - 1) * W / 2 - (withDrawn ? 0.006f : 0);
                for (int i = 0; i < hand.Count; i++)
                {
                    if (over) Lying(hand[i], s, x0 + i * W, -0.355f, true);
                    else Standing(hand[i], s, x0 + i * W, -0.37f, true);
                }
                if (withDrawn)
                {
                    float x = x0 + hand.Count * W + 0.012f;
                    if (over) Lying(drawn, s, x, -0.355f, true); else Standing(drawn, s, x, -0.37f, true);
                }
                // sets laid out from the right, flowers from the left
                float mx = 0.29f;
                foreach (var m in seat.melds)
                {
                    for (int i = m.tiles.Count - 1; i >= 0; i--)
                    {
                        mx -= W / 2;
                        bool down = m.type == MeldType.ConcealedKong && (i == 0 || i == 3) && !over;
                        Lying(m.tiles[i], s, mx, -0.315f, !down);
                        mx -= W / 2;
                    }
                    mx -= 0.008f;
                }
                float fx = -0.29f;
                foreach (var f in seat.flowers) { Lying(f, s, fx + W / 2, -0.315f, true); fx += W; }
                // what it has thrown, in rows of nine in front of its wall
                for (int i = 0; i < seat.discards.Count; i++)
                {
                    int t = seat.discards[i];
                    float x = -0.24f + W / 2 + (i % 9) * (W + 0.002f);
                    float z = -0.24f + H / 2 + (i / 9) * (H + 0.003f);
                    Lying(t, s, x, z, true, t == lastDiscard && phase == "claims" ? 0.004f : 0);
                }
            }
            if (phase == "rob" && robTile >= 0)
            {
                // the tile being added, held up over the pung
                Standing(robTile, turn, 0.2f, -0.29f, true);
                _toPos[robTile] += Vector3.up * 0.03f;
            }
            // my own tile under the pointer stands up a little
            if (_hover >= 0 && mine >= 0 && seats[mine].hand.Contains(_hover) && !over) _toPos[_hover] += Vector3.up * 0.008f;
        }

        int _laidHover = -2;

        void Render()
        {
            if (_tiles == null) { Build(); _shown = -1; }
            PlaceRoot();
            bool snap = _shown < 0;
            if (_shown != _version || _laidHover != _hover) { Layout(); _laidHover = _hover; }
            _shown = _version;
            int mine = MySeat;
            float a = 1f - Mathf.Exp(-12f * Time.deltaTime);
            for (int t = 0; t < 144; t++)
            {
                var tr = _tiles[t];
                if (!_on[t]) { if (tr.gameObject.activeSelf) tr.gameObject.SetActive(false); continue; }
                if (!tr.gameObject.activeSelf) { tr.gameObject.SetActive(true); snap = true; tr.localPosition = _toPos[t]; tr.localRotation = _toRot[t]; }
                if (snap) { tr.localPosition = _toPos[t]; tr.localRotation = _toRot[t]; }
                else
                {
                    tr.localPosition = Vector3.Lerp(tr.localPosition, _toPos[t], a);
                    tr.localRotation = Quaternion.Slerp(tr.localRotation, _toRot[t], a);
                }
                var box = tr.GetComponent<BoxCollider>();
                bool pointable = mine >= 0 && seats[mine].hand.Contains(t) && phase == "turn" && turn == mine;
                if (box.enabled != pointable) box.enabled = pointable;
            }
            Tokens();
        }

        // ------------------------------------------------------------------ the tokens to click, and pointing

        readonly List<(GameObject go, JObject ask)> _tokens = new List<(GameObject, JObject)>();
        string _tokenKey = "";
        static Material _lacquer, _lacquerLit;

        /// <summary>What I can do now, as tokens over my tiles.</summary>
        List<(string label, JObject ask)> MyChoices()
        {
            var list = new List<(string, JObject)>();
            int me = MySeat;
            if (me < 0) return list;
            if (phase == "idle" || phase == "over") { list.Add((phase == "idle" ? "Deal" : "Next hand", new JObject { ["op"] = "deal" })); list.Add(("Get up", new JObject { ["op"] = "leave" })); return list; }
            if ((phase == "claims" || phase == "rob") && _responses[me] == null)
            {
                foreach (var o in ClaimOptions(me))
                {
                    var h = new JObject { ["op"] = "claim", ["c"] = o.c };
                    if (o.c == "chow") { h["a"] = o.a; h["b"] = o.b; }
                    list.Add((o.label, h));
                }
                if (list.Count > 0) list.Add(("Pass", new JObject { ["op"] = "claim", ["c"] = "pass" }));
            }
            if (phase == "turn" && turn == me)
            {
                var sc = WinScore(me, -1, true, false);
                if (sc != null && sc.faan >= MinFaan) list.Add(("Win!", new JObject { ["op"] = "tsumo" }));
                foreach (var k in SelfKongs(me)) list.Add(($"Kong {Code(k)}", new JObject { ["op"] = "kong", ["kind"] = k }));
            }
            return list;
        }

        List<(string label, JObject ask)> _choices = new List<(string, JObject)>();
        int _choicesFor = -1;

        void Tokens()
        {
            if (_choicesFor != _version) { _choicesFor = _version; _choices = MyChoices(); }
            var choices = _choices;
            string key = MySeat + "|" + string.Join("|", choices.Select(c => c.label));
            if (key != _tokenKey)
            {
                _tokenKey = key;
                foreach (var (go, _) in _tokens) Destroy(go);
                _tokens.Clear();
                if (_lacquer == null)
                {
                    var sh = Shader.Find("Universal Render Pipeline/Lit");
                    _lacquer = new Material(sh) { color = new Color(0.55f, 0.06f, 0.05f) };
                    _lacquer.SetFloat("_Smoothness", 0.85f);
                    _lacquerLit = new Material(sh) { color = new Color(0.85f, 0.18f, 0.08f) };
                    _lacquerLit.SetFloat("_Smoothness", 0.85f);
                }
                var font = Resources.Load<Font>("Fredoka") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                int me = MySeat;
                for (int i = 0; i < choices.Count; i++)
                {
                    var (label, ask) = choices[i];
                    var go = new GameObject("Mahjong token: " + label);
                    go.transform.SetParent(_root, false);
                    float wdt = 0.03f + 0.0115f * label.Length;
                    var plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    plate.name = "lacquer";
                    plate.transform.SetParent(go.transform, false);
                    plate.transform.localScale = new Vector3(wdt, 0.032f, 0.006f);
                    plate.GetComponent<MeshRenderer>().sharedMaterial = _lacquer;
                    plate.AddComponent<MahjongToken>().Init(this, ask);
                    var txt = new GameObject("label");
                    txt.transform.SetParent(go.transform, false);
                    txt.transform.localPosition = new Vector3(0, 0, -0.0035f);
                    var tm = txt.AddComponent<TextMesh>();
                    tm.text = label; tm.font = font; tm.fontSize = 48; tm.characterSize = 0.0038f;
                    tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center;
                    tm.color = new Color(1f, 0.84f, 0.45f);
                    txt.GetComponent<MeshRenderer>().sharedMaterial = font.material;
                    _tokens.Add((go, ask));
                }
                // spread along my side, over my tiles, facing me
                float Wid(GameObject g) => g.transform.GetChild(0).localScale.x;
                float total = _tokens.Sum(t => Wid(t.go)) + 0.012f * (_tokens.Count - 1), at = -total / 2;
                foreach (var (go, _) in _tokens)
                {
                    float wdt = Wid(go);
                    var q = SeatRot(Mathf.Max(0, me));
                    go.transform.localPosition = q * new Vector3(at + wdt / 2, 0.095f, -0.33f);
                    go.transform.localRotation = q * Quaternion.Euler(25f, 0, 0);
                    at += wdt + 0.012f;
                }
            }
        }

        void Pointing()
        {
            _hover = -1;
            var me = Together.Media.Radio.LocalPlayer();
            if (me == null || MySeat < 0 || Holder.Current != null) return;
            if (!me.LookingAt(out var hit, 2.8f)) { Lit(null); return; }
            var tile = hit.collider.GetComponent<MahjongTile>();
            var token = hit.collider.GetComponent<MahjongToken>();
            Lit(token);
            if (tile != null && tile.table == this) _hover = tile.tile;
            if (!Controls.Down("mahjong")) return;
            if (tile != null && tile.table == this) tile.Use(me);
            else if (token != null && token.table == this) token.Use(me);
        }

        MahjongToken _lit;
        void Lit(MahjongToken t)
        {
            if (_lit == t) return;
            if (_lit != null) _lit.GetComponent<MeshRenderer>().sharedMaterial = _lacquer;
            _lit = t;
            if (_lit != null) _lit.GetComponent<MeshRenderer>().sharedMaterial = _lacquerLit;
        }

        public void ThrowTile(int t)
        {
            int me = MySeat;
            if (me < 0 || phase != "turn" || turn != me || !seats[me].hand.Contains(t)) return;
            Ask(new JObject { ["op"] = "discard", ["tile"] = t });
        }

        // ------------------------------------------------------------------ the sign over the table

        TextMesh _sign;
        int _signFor = -1;
        float _signAt;

        void UpdateSign()
        {
            var cam = Camera.main;
            if (_sign == null)
            {
                var go = new GameObject("Mahjong sign");
                go.transform.SetParent(_root, false);
                go.transform.localPosition = new Vector3(0, 0.72f, 0);
                _sign = go.AddComponent<TextMesh>();
                _sign.anchor = TextAnchor.MiddleCenter; _sign.alignment = TextAlignment.Center;
                _sign.fontSize = 48; _sign.characterSize = 0.0085f;
                var font = Resources.Load<Font>("Fredoka") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                _sign.font = font;
                go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
                _sign.color = new Color(1f, 0.95f, 0.85f, 0.95f);
            }
            bool show = cam != null && (cam.transform.position - _root.position).sqrMagnitude < 36f;
            _sign.gameObject.SetActive(show);
            if (!show) return;
            if (_signFor != _version || Time.time > _signAt) { _signFor = _version; _signAt = Time.time + 0.5f; _sign.text = SignText(); }
            _sign.transform.rotation = Quaternion.LookRotation(_sign.transform.position - cam.transform.position);
        }

        string Sides() => string.Join("   ", Enumerable.Range(0, 4).Select(s => $"{WindNames[SeatWind(s)]}: {SeatName(s)}{(Playing || phase == "over" ? $" ({seats[s].score})" : "")}"));

        string SignText()
        {
            int me = MySeat;
            var lines = new List<string>();
            if (phase == "idle")
            {
                lines.Add("Mahjong (Hong Kong rules)");
                lines.Add(me < 0 ? "Press E at a side of the table to sit there" : "Click Deal when everyone is sitting (the table plays any empty side)");
                lines.Add(Sides());
                return string.Join("\n", lines);
            }
            lines.Add($"Round of the {WindNames[roundWind]} wind   ·   {SeatName(dealer)} deals   ·   {WallLeft} tiles in the wall");
            lines.Add(Sides());
            if (phase == "over")
            {
                lines.Add(Wrap(result));
                lines.Add(me >= 0 ? "Click Next hand to deal again" : "");
                return string.Join("\n", lines);
            }
            if (phase == "claims" && lastDiscard >= 0)
            {
                lines.Add($"{SeatName(discardSeat)} threw the {Name(Kind(lastDiscard))}");
                if (me >= 0 && _responses[me] == null && ClaimOptions(me).Count > 0)
                    lines.Add($"You can take it: click a token over your tiles ({Mathf.CeilToInt(Mathf.Max(0, _claimUntil - Time.time))} s)");
                else lines.Add("Waiting to see if anyone takes it...");
            }
            else if (phase == "rob") lines.Add($"{SeatName(turn)} is making a kong of {Name(Kind(robTile))}s: anyone who wins with it can rob it");
            else if (phase == "turn")
                lines.Add(turn == me ? "Your turn: point at a tile and click to throw it" : $"{SeatName(turn)}'s turn");
            if (me >= 0 && phase != "over")
            {
                var s = seats[me];
                var c = Counts(s.hand);
                int handSize = s.hand.Count;
                if (handSize % 3 == 1)
                {
                    int sh = Shanten(c, s.melds.Count);
                    if (sh == 0)
                    {
                        var waits = Waits(c, s.melds.Count);
                        lines.Add("Ready! Waiting on: " + string.Join(", ", waits.Select(Name)) + $" (a hand needs {MinFaan} faan)");
                    }
                    else lines.Add($"Your hand is {sh} tile{(sh == 1 ? "" : "s")} from ready");
                }
                else if (turn == me)
                {
                    var sc = WinScore(me, -1, true, false);
                    if (sc != null && sc.faan >= MinFaan) lines.Add($"You've won! Click Win: {sc}");
                    else if (sc != null) lines.Add($"That's a full hand but only {sc.faan} faan: it needs {MinFaan}");
                    else
                    {
                        // which throw keeps the hand nearest to winning
                        int best = ChooseDiscard(s.hand, s.melds.Count, Seen(), SeatWind(me), roundWind);
                        c[Kind(best)]--;
                        int sh = Shanten(c, s.melds.Count);
                        lines.Add($"Tip: throwing the {Name(Kind(best))} leaves you {(sh == 0 ? "ready" : sh + " from ready")}");
                    }
                }
            }
            return string.Join("\n", lines);
        }

        static string Wrap(string s, int width = 64)
        {
            var words = s.Split(' ');
            var lines = new List<string>(); var line = "";
            foreach (var w in words) { if (line.Length + w.Length + 1 > width && line.Length > 0) { lines.Add(line); line = w; } else line = line.Length == 0 ? w : line + " " + w; }
            if (line.Length > 0) lines.Add(line);
            return string.Join("\n", lines);
        }

        // ------------------------------------------------------------------ what a companion is told

        /// <summary>How the table stands, for a companion (her own tiles in full; nobody else's).</summary>
        public string Describe(byte forId)
        {
            int me = SeatOf(forId);
            var sb = new System.Text.StringBuilder();
            sb.Append($"The mahjong table (Hong Kong rules, a hand needs {MinFaan} faan). Sides: {Sides()}. ");
            if (phase == "idle") { sb.Append("No game yet: sit at a side, and deal when everyone is sitting (the table plays any side nobody has)."); return sb.ToString(); }
            sb.Append($"Round of the {WindNames[roundWind]} wind, {SeatName(dealer)} deals, {WallLeft} tiles left in the wall. ");
            if (phase == "over") sb.Append("The hand is over: " + result + " ");
            else if (phase == "claims" && lastDiscard >= 0) sb.Append($"{SeatName(discardSeat)} just threw the {Name(Kind(lastDiscard))}. ");
            else if (phase == "turn") sb.Append($"It's {SeatName(turn)}'s turn. ");
            if (me >= 0 && phase != "idle")
            {
                var s = seats[me];
                sb.Append($"You are the {WindNames[SeatWind(me)]} side. Your tiles: {string.Join(", ", s.hand.OrderBy(Kind).Select(t => Name(Kind(t))))}. ");
                if (s.melds.Count > 0) sb.Append("Your sets out: " + string.Join("; ", s.melds.Select(m => string.Join(" ", m.tiles.Select(t => Code(Kind(t))))) ) + ". ");
                if (s.flowers.Count > 0) sb.Append("Your flowers: " + string.Join(", ", s.flowers.Select(t => Name(Kind(t)))) + ". ");
                if (s.hand.Count % 3 == 1) { int sh = Shanten(Counts(s.hand), s.melds.Count); sb.Append(sh == 0 ? "You're ready to win. " : $"You're {sh} tile{(sh == 1 ? "" : "s")} from ready. "); }
                sb.Append("You play your tiles yourself as the game goes (your hands know the game).");
            }
            return sb.ToString();
        }
    }

    /// <summary>One of my own tiles: point and click (or E) to throw it on my turn.</summary>
    public class MahjongTile : MonoBehaviour, IUsable
    {
        public MahjongTable table;
        public int tile;
        public void Init(MahjongTable t, int i) { table = t; tile = i; }
        public void Use(FirstPersonController by) => table.ThrowTile(tile);
    }

    /// <summary>A lacquer token over my tiles: Win, Kong, Pung, Chow, Pass, Deal, Get up.</summary>
    public class MahjongToken : MonoBehaviour, IUsable
    {
        public MahjongTable table;
        JObject _ask;
        public void Init(MahjongTable t, JObject ask) { table = t; _ask = ask; }
        public void Use(FirstPersonController by) => table.Ask((JObject)_ask.DeepClone());
    }
}
