using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Games;
using Together.Net;
using UnityEngine;

namespace Together.AI
{
    /// <summary>
    /// Her games: pool, giant chess, paint and confetti guns, washing paint off. She minds other people's games: she
    /// won't play a shot or move a piece in a game others are in the middle of unless they've asked her to join, and
    /// she won't shoot paint or confetti round a table or board where people are playing.
    /// </summary>
    public partial class AiAgent
    {
        static IEnumerable<JObject> GameTools() => new[]
        {
            Fn("pool_look", "See how the pool table stands: who has spots and stripes, what's down, whether people are playing."),
            Fn("pool_shot", "Play a shot at pool (you take a cue from the rack first). Only in a game you're part of, or at a free table, or when someone asked you to play.", ("ball", "the number of the ball to aim at (1-15), or 'break' after a rack"), ("invited", "yes if someone asked you to play with them, else no")),
            Fn("pool_rack", "Rack the balls up for a new game (not while others are playing one).", ("invited", "yes if the people playing asked you to")),
            Fn("chess_look", "See the giant chess board: where every piece stands, and whether people are playing."),
            Fn("chess_move", "Move a giant chess piece by pushing it from one square to another (a piece on the square you move to is pushed off the board). Only in a game you're part of, or when asked to play.", ("from", "its square, like e2"), ("to", "the square, like e4"), ("invited", "yes if someone asked you to play")),
            Fn("chess_reset", "Set all the chess pieces back on their squares (not while others are playing).", ("invited", "yes if the players asked you to")),
            Fn("mahjong_look", "See the mahjong table: who sits at which side, the score, whose turn, and your own tiles if you're playing."),
            Fn("mahjong_sit", "Sit in at the mahjong table to play (Hong Kong rules; you play your tiles yourself as the game goes, and the table plays any side nobody has). Not at a side someone else has.", ("invited", "yes if someone asked you to play")),
            Fn("mahjong_deal", "Deal the next hand of mahjong (you must be sitting in, and the last hand over)."),
            Fn("mahjong_leave", "Get up from the mahjong table (the table plays your side till the hand ends)."),
            Fn("paint_shoot", "Shoot someone with paint, for fun (it only paints: nobody is hurt or stopped, and it washes off in a bath or shower). You take a paint gun first.", ("person", "their name"), ("gun", "pistol, revolver, rifle, smg, shotgun, hose or grenades, or empty for any")),
            Fn("confetti", "Fire confetti into the air to celebrate (you take a confetti gun first).", ("gun", "popper, blaster or cannon, or empty for any")),
            Fn("put_back", "Hang the cue or gun you're holding back on its rack (a gun is filled again there)."),
            Fn("wash", "Go and have a bath or a shower to wash paint off yourself."),
            FightTool(),
        };

        static readonly HashSet<string> GameToolNames = new HashSet<string> { "pool_look", "pool_shot", "pool_rack", "chess_look", "chess_move", "chess_reset", "paint_shoot", "confetti", "put_back", "wash", "paint_fight", "mahjong_look", "mahjong_sit", "mahjong_deal", "mahjong_leave" };

        byte MyNetId => (byte)(_net != null && _net.InRoom ? _net.MyId : 0);

        // ------------------------------------------------------------------ whose game is it

        /// <summary>Others are in the middle of a game at this table (they've played in the last few minutes, and I'm not one of them).</summary>
        string PoolBusyFor(PoolTable t, bool invited)
        {
            var others = t.PlayedBy.Where(id => id != MyNetId).ToList();
            bool recent = Time.time - t.LastShotAt < 240f;
            bool imIn = t.PlayedBy.Contains(MyNetId);
            if (others.Count > 0 && recent && !imIn && !invited)
                return $"{string.Join(" and ", others.Select(GamesHub.NameOf))} {(others.Count == 1 ? "is" : "are")} in the middle of a game of pool. Don't spoil it: watch, or ask if you can play next.";
            if (t.Busy) return "the balls are still rolling: wait a moment";
            // someone lined up with a cue at it right now
            foreach (var p in _net.Others)
                if (p != null && p.carrying != null && Placed.All.TryGetValue(p.carrying, out var c) && c != null && c.catalogueId == "pool_cue" && (p.transform.position - t.transform.position).sqrMagnitude < 9f)
                    if (!imIn && !invited) return $"{GamesHub.NameOf(p.id)} is at the table with a cue: it's their turn";
            return null;
        }

        string ChessBusyFor(ChessBoard b, bool invited)
        {
            var others = b.MovedBy.Where(id => id != MyNetId).ToList();
            if (others.Count > 0 && Time.time - b.LastMoveAt < 600f && !b.MovedBy.Contains(MyNetId) && !invited)
                return $"{string.Join(" and ", others.Select(GamesHub.NameOf))} {(others.Count == 1 ? "is" : "are")} playing chess on that board. Don't move their pieces: watch, or ask to play (if they have asked you to play, say invited: yes).";
            return null;
        }

        /// <summary>Is this spot in the middle of a game people are playing (where paint or confetti would spoil it)?</summary>
        string GameNear(Vector3 at)
        {
            foreach (var t in PoolTable.All)
                if ((t.transform.position - at).sqrMagnitude < 16f && Time.time - t.LastShotAt < 240f && t.PlayedBy.Any(id => id != MyNetId))
                    return "people are playing pool there";
            foreach (var b in ChessBoard.All)
                if (b.SquareAt(at) != null && Time.time - b.LastMoveAt < 600f && b.MovedBy.Any(id => id != MyNetId))
                    return "people are playing chess there";
            return null;
        }

        static bool Yes(string s) => s.StartsWith("y") || s == "true";

        // ------------------------------------------------------------------ the tools

        async Task<string> DoGames(string name, JObject a)
        {
            string Arg(string k) => ((string)a[k] ?? "").Trim().ToLowerInvariant();
            bool invited = Yes(Arg("invited"));
            switch (name)
            {
                case "pool_look":
                {
                    var t = NearestTable();
                    if (t == null) return "there is no pool table in the house";
                    var playing = t.PlayedBy.Where(id => Time.time - t.LastShotAt < 240f).Select(GamesHub.NameOf).ToList();
                    return $"The pool table ({RoomOf(t.transform.position)}): {t.Summary()}. {(playing.Count > 0 ? "Playing: " + string.Join(", ", playing) + "." : "Nobody is playing right now.")}";
                }
                case "pool_rack":
                {
                    var t = NearestTable();
                    if (t == null) return "there is no pool table in the house";
                    var busy = PoolBusyFor(t, invited);
                    if (busy != null) return busy;
                    var went = await WalkTo(new Target { name = "the pool table", kind = "thing", transform = t.transform, point = t.transform.position }, 1.4f);
                    if (!went.StartsWith("you are")) return went;
                    t.Rack();
                    return "you racked the balls up: a new game. The cue ball is on its spot.";
                }
                case "pool_shot":
                {
                    var t = NearestTable();
                    if (t == null) return "there is no pool table in the house";
                    var busy = PoolBusyFor(t, invited);
                    if (busy != null) return busy;
                    var got = await TakeTool(x => x.IsCue, "a cue");
                    if (got != null) return got;
                    // the cue ball first: if it went in, put it on the head spot
                    if (t.WhiteNeedsPlacing)
                    {
                        var w0 = await WalkTo(new Target { name = "the pool table", kind = "thing", transform = t.transform, point = t.transform.position }, 1.4f);
                        if (!w0.StartsWith("you are")) return w0;
                        t.PickWhite();
                        await Wait(0.8f);
                        bool put = false;
                        for (int i = 0; i < 12 && !put; i++) put = t.Holding && t.sim.FreeSpot(-PoolSim.L / 4 + i * 0.03, i * 0.02) && t.PlaceWhite((float)(-PoolSim.L / 4 + i * 0.03), i * 0.02f);
                        if (!put) return "you couldn't find room for the cue ball";
                        await Wait(0.6f);
                    }
                    var white = t.WhiteOnCloth;
                    if (white == null) return "someone has the cue ball";
                    // aim: the ball asked for, at the pocket it has the straightest way into
                    Vector2 w = white.Value, aim;
                    float speed;
                    string ball = Arg("ball");
                    if (ball == "break" || ball == "")
                    {
                        aim = new Vector2((float)(PoolSim.L / 4), 0.002f);
                        speed = ball == "break" ? 6.5f : 3f;
                    }
                    else
                    {
                        if (!int.TryParse(ball, out int n) || n < 1 || n > 15) return "say which ball: a number from 1 to 15, or break";
                        var ob = t.sim.balls[n];
                        if (ob.down) return $"the {n} is already down";
                        var o = new Vector2((float)ob.x, (float)ob.z);
                        Vector2 bestGhost = o; float bestCut = -2;
                        foreach (var pk in PoolSim.Pockets)
                        {
                            var toPocket = (new Vector2((float)pk.x, (float)pk.z) - o).normalized;
                            var ghost = o - toPocket * (float)(2 * PoolSim.R);
                            float cut = Vector2.Dot((ghost - w).normalized, toPocket);
                            if (cut > bestCut) { bestCut = cut; bestGhost = ghost; }
                        }
                        aim = bestGhost;
                        speed = Mathf.Clamp(1.4f + Vector2.Distance(w, o) * 1.3f, 1.4f, 4.5f);
                    }
                    var dirLocal = new Vector3(aim.x - w.x, 0, aim.y - w.y).normalized;
                    var tt = t.transform;
                    var whiteW = tt.TransformPoint(new Vector3(w.x, (float)(PoolSim.BED + PoolSim.R), w.y));
                    var dirW = tt.TransformDirection(dirLocal);
                    var stand = whiteW - dirW * 0.85f; stand.y = tt.position.y;
                    var walked = await WalkTo(new Target { name = "behind the cue ball", kind = "thing", point = stand }, 0.25f);
                    if (!walked.StartsWith("you are")) return walked;
                    _lookAt = null; _lookPoint = whiteW;
                    await Wait(1.2f);       // lines up (the cue comes into line once she's at the table)
                    if (!t.Strike(dirW, speed)) return "you couldn't play the shot just now";
                    for (float s = 0; s < 40 && t.Busy; s += 0.5f) await Wait(0.5f);
                    return $"you played the shot. Now: {t.Summary()}";
                }
                case "chess_look":
                {
                    var b = ChessBoard.All.OrderBy(x => (x.transform.position - _me.transform.position).sqrMagnitude).FirstOrDefault();
                    if (b == null) return "there is no chess board in the house";
                    var playing = b.MovedBy.Where(id => Time.time - b.LastMoveAt < 600f).Select(GamesHub.NameOf).ToList();
                    return $"The giant chess board ({RoomOf(b.transform.position)}): white starts on ranks 1-2, black on 7-8. {b.Describe()}. {(playing.Count > 0 ? "Playing: " + string.Join(", ", playing) + "." : "Nobody is playing right now.")}";
                }
                case "chess_reset":
                {
                    var b = ChessBoard.All.OrderBy(x => (x.transform.position - _me.transform.position).sqrMagnitude).FirstOrDefault();
                    if (b == null) return "there is no chess board in the house";
                    var busy = ChessBusyFor(b, invited);
                    if (busy != null) return busy;
                    b.SetUp(_net == null || !_net.InRoom || _net.IsHost);
                    b.NewGame();
                    return "every piece is back on its square";
                }
                case "chess_move":
                {
                    var b = ChessBoard.All.OrderBy(x => (x.transform.position - _me.transform.position).sqrMagnitude).FirstOrDefault();
                    if (b == null) return "there is no chess board in the house";
                    var busy = ChessBusyFor(b, invited);
                    if (busy != null) return busy;
                    string from = Arg("from"), to = Arg("to");
                    if (from.Length != 2 || to.Length != 2 || from[0] < 'a' || from[0] > 'h' || to[0] < 'a' || to[0] > 'h' || from[1] < '1' || from[1] > '8' || to[1] < '1' || to[1] > '8') return "squares are a letter a-h and a number 1-8, like e2";
                    var piece = b.Pieces().FirstOrDefault(p => b.SquareAt(p.transform.position) == from);
                    if (piece == null) return $"there's no piece on {from}";
                    var taken = b.Pieces().FirstOrDefault(p => b.SquareAt(p.transform.position) == to);
                    var start = piece.transform.position;
                    var went = await WalkTo(new Target { name = piece.Name, kind = "thing", point = start }, 0.9f);
                    if (!went.StartsWith("you are")) return went;
                    if (taken != null)
                    {
                        // the captured piece goes off the board, beside it
                        await PushPiece(b, taken, b.Beside(taken, to[1] - '1'));
                    }
                    await PushPiece(b, piece, b.SquareCentre(to));
                    return $"you pushed the {piece.Name} from {from} to {to}{(taken != null ? $", and the {taken.Name} that was there off the board" : "")}";
                }
                case "mahjong_look":
                {
                    var m = NearestMahjong();
                    if (m == null) return "there is no mahjong table in the house";
                    return $"({RoomOf(m.transform.position)}) " + m.Describe(MyNetId);
                }
                case "mahjong_sit":
                {
                    var m = NearestMahjong();
                    if (m == null) return "there is no mahjong table in the house";
                    if (m.MySeat >= 0) return "you're already sitting in at the " + MahjongRules.WindNames[m.SeatWind(m.MySeat)] + " side. " + m.Describe(MyNetId);
                    int side = -1;
                    for (int i = 0; i < 4; i++)
                    {
                        int s = (m.SideNearest(_me.transform.position) + i) % 4;
                        var o = m.seats[s].owner;
                        if (o == MahjongTable.Empty || o == MahjongTable.TablePlays) { side = s; break; }
                    }
                    if (side < 0) return "every side of the mahjong table has someone at it";
                    if (m.Playing && !invited && m.seats.Any(x => x.owner != MahjongTable.Empty && x.owner != MahjongTable.TablePlays))
                        return "a hand is being played: ask the players if you can join (the table is playing the empty sides), or wait for the hand to end";
                    var (at, facing) = m.Place(side);
                    var went = await WalkTo(new Target { name = "the mahjong table", kind = "thing", point = at }, 0.35f);
                    if (!went.StartsWith("you are")) return went;
                    _lookAt = null; _lookPoint = m.transform.position + Vector3.up * 0.8f;
                    // a chair at that side to sit on, if there is one
                    foreach (var c in Physics.OverlapSphere(at + Vector3.up * 0.4f, 0.6f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        var p = c.GetComponentInParent<Placed>();
                        if (p == null || !Together.World.Seats.CanSitOn(p.catalogueId)) continue;
                        var top = new Vector3(c.bounds.center.x, c.bounds.max.y + 0.4f, c.bounds.center.z);
                        if (c.Raycast(new Ray(top, Vector3.down), out var hit, 2f) && _me.UseHit(hit) && _me.Seated) break;
                    }
                    m.Ask(new JObject { ["op"] = "sit", ["seat"] = side });
                    await Wait(1.5f);
                    return m.MySeat >= 0 ? $"you sat in at the {MahjongRules.WindNames[m.SeatWind(m.MySeat)]} side. " + (m.Playing ? "You take over that side's tiles; you play them yourself as it goes." : "Deal when everyone is ready (mahjong_deal).") : "you couldn't sit in just now (someone may have taken that side)";
                }
                case "mahjong_deal":
                {
                    var m = NearestMahjong();
                    if (m == null) return "there is no mahjong table in the house";
                    if (m.MySeat < 0) return "sit in at the table first";
                    if (m.Playing) return "a hand is being played already";
                    m.Ask(new JObject { ["op"] = "deal" });
                    await Wait(1.5f);
                    return m.Playing ? "you dealt; the hand has begun. " + m.Describe(MyNetId) : "it wasn't dealt";
                }
                case "mahjong_leave":
                {
                    var m = NearestMahjong();
                    if (m == null || m.MySeat < 0) return "you aren't sitting in at mahjong";
                    m.Ask(new JObject { ["op"] = "leave" });
                    if (_me.Seated) _me.StandUp();
                    return "you got up from the mahjong table";
                }
                case "paint_fight": return DoFight(Arg("do"), Arg("game"));
                case "paint_shoot":
                {
                    if (Fight.Fighting) return "you are in a paint fight: you are shooting by yourself already";
                    var who = Find(Arg("person"));
                    if (who == null || who.kind != "person") return $"there is nobody called \"{Arg("person")}\" in the house";
                    var near = GameNear(who.transform.position);
                    if (near != null) return $"{who.name} is where {near}: paint would spoil their game. Wait till they've finished.";
                    string want = Arg("gun");
                    var got = await TakeTool(x => x.gun != null && !x.gun.confetti && (want == "" || x.gun.id.Contains(want)) && PaintGuns.Left(x) > 0, "a paint gun");
                    if (got != null) return got;
                    var went = await WalkTo(who, 5f);
                    if (!went.StartsWith("you are") && !went.Contains("at ")) return went;
                    _lookAt = who.transform;
                    await Wait(0.8f);
                    int shots = Holder.Current.gun.auto ? 5 : Holder.Current.gun.grenade ? 1 : 2;
                    int fired = 0;
                    for (int i = 0; i < shots; i++)
                    {
                        if (PaintGuns.Fire(_me, who.transform.position + Vector3.up * 1.1f)) fired++;
                        await Wait(1f / Holder.Current.gun.rate + 0.05f);
                    }
                    return fired > 0 ? $"you shot {who.name} with {PaintGuns.ColourNames[PaintGuns.MyColour]} paint ({fired} shot{(fired == 1 ? "" : "s")}, {PaintGuns.Left(Holder.Current)} left in your {Holder.Current.gun.name})" : "your gun was empty: you are loading it again from your pouch (it takes a moment; then shoot again)";
                }
                case "confetti":
                {
                    var near = GameNear(_me.transform.position);
                    if (near != null) return $"{near}: confetti would land on their game. Celebrate somewhere else.";
                    string want = Arg("gun");
                    var got = await TakeTool(x => x.gun != null && x.gun.confetti && (want == "" || x.gun.id.Contains(want)) && PaintGuns.Left(x) > 0, "a confetti gun");
                    if (got != null) return got;
                    var up = _me.transform.position + _me.transform.forward * 3f + Vector3.up * 3f;
                    bool ok = PaintGuns.Fire(_me, up);
                    return ok ? "you fired confetti into the air; it's fluttering down all around" : "it was empty: you are loading it again (try once more in a moment)";
                }
                case "put_back":
                {
                    var t = Holder.Current;
                    if (t == null) return "you aren't holding a cue or a gun";
                    var rack = Placed.All.Values.Select(p => p != null ? p.GetComponent<Rack>() : null).Where(r => r != null && r.forGuns == !t.IsCue)
                        .OrderBy(r => (r.transform.position - _me.transform.position).sqrMagnitude).FirstOrDefault();
                    if (rack == null) { Holder.PutDownAhead(_me, null); return "there's no rack for it, so you put it down"; }
                    var went = await WalkTo(new Target { name = "the rack", kind = "thing", transform = rack.transform, point = rack.transform.position }, 0.9f);
                    if (!went.StartsWith("you are")) return went;
                    rack.Use(_me);
                    return Holder.Current == null ? "you hung it back on the rack" + (t.gun != null ? " (it's full again)" : "") : "the rack is full; you're still holding it";
                }
                case "wash":
                {
                    var washer = Placed.All.Values.Select(p => p != null ? p.GetComponent<Washer>() : null).Where(x => x != null)
                        .OrderBy(x => (x.transform.position - _me.transform.position).sqrMagnitude).FirstOrDefault();
                    if (washer == null) return "there's no bath or shower in the house";
                    if (Mess.OnPerson(MyNetId) == 0) return "you're clean already";
                    var went = await WalkTo(new Target { name = "the bath", kind = "thing", transform = washer.transform, point = washer.transform.position }, 1.0f);
                    if (!went.StartsWith("you are")) return went;
                    washer.Use(_me);
                    await Wait(1.2f);
                    return "you washed all the paint off; you're clean";
                }
            }
            return "there is no such action";
        }

        MahjongTable NearestMahjong() => MahjongTable.All.OrderBy(t => (t.transform.position - _me.transform.position).sqrMagnitude).FirstOrDefault();

        PoolTable NearestTable() => PoolTable.All.OrderBy(t => (t.transform.position - _me.transform.position).sqrMagnitude).FirstOrDefault();

        /// <summary>Gets a tool into her hand: keeps the one she holds if it fits, else walks to the nearest free one and takes it.</summary>
        async Task<string> TakeTool(System.Func<Tool, bool> fits, string what)
        {
            if (Holder.Current != null && fits(Holder.Current)) return null;
            if (Holder.Current != null) Holder.PutDownAhead(_me, null);
            var tool = Placed.All.Values.Select(p => p != null && p.gameObject.activeInHierarchy ? p.GetComponent<Tool>() : null)
                .Where(x => x != null && fits(x) && !_net.HeldByOther(x.placed.key))
                // (one she can get to before one shut away in a locked room)
                .OrderBy(x => InShutRoom(x.placed.Bounds.center) ? 1 : 0).ThenBy(x => (x.transform.position - _me.transform.position).sqrMagnitude).FirstOrDefault();
            if (tool == null) return $"there's no {what} free in the house";
            var it = new Target { name = tool.placed.label ?? what, kind = "thing", transform = tool.transform, point = tool.placed.Bounds.center, placed = tool.placed };
            var went = await WalkTo(it, 0.9f);
            if (!went.StartsWith("you are")) return went;
            if (Walled(EyesAt(_me.transform.position), it)) return OutOfReach(it);
            Holder.Take(tool);
            await Wait(0.4f);
            return Holder.Current == tool ? null : $"you couldn't take the {what}";
        }

        /// <summary>Slides a chess piece to a spot, round the other pieces (so a captured one leaves the board without
        /// sweeping its whole row along).</summary>
        async Task PushPiece(ChessBoard b, ChessPiece p, Vector3 to)
        {
            var way = b.Route(p, to);
            for (int i = 0; i < way.Count; i++)
            {
                bool last = i == way.Count - 1;
                for (float s = 0; s < 12f; s += Time.deltaTime)
                {
                    var d = way[i] - p.transform.position; d.y = 0;
                    if (d.magnitude < 0.04f) break;
                    p.Push(d, Mathf.Min(last ? 1.2f : 1.6f, Mathf.Max(d.magnitude * 5f, 0.4f)), MyNetId);
                    if (_corners == null) _me.aiMove = Vector3.zero;
                    _lookPoint = p.transform.position;
                    await Wait(0f);
                }
            }
            await Wait(0.6f);
        }

        /// <summary>What a person is doing with the games (for what she sees of them).</summary>
        string GamesActivity(RemotePlayer rp)
        {
            if (rp.carrying != null && Placed.All.TryGetValue(rp.carrying, out var c) && c != null)
            {
                var id = GunSpec.BaseId(c.catalogueId);
                if (id == "pool_cue") return PoolTable.All.Any(t => (t.transform.position - rp.transform.position).sqrMagnitude < 9f) ? "playing pool (holding a cue at the table)" : "carrying a pool cue";
                var g = GunSpec.For(id);
                if (g != null) return "holding a " + g.name;
            }
            foreach (var m in MahjongTable.All) if (m.SeatOf(rp.id) >= 0 && (m.Playing || m.phase == "over")) return "playing mahjong";
            foreach (var b in ChessBoard.All) if (b.SquareAt(rp.transform.position) != null && b.MovedBy.Contains(rp.id) && Time.time - b.LastMoveAt < 600f) return "playing giant chess";
            int paint = Mess.OnPerson(rp.id);
            return paint > 0 ? $"splattered with paint ({paint} splashes)" : null;
        }
    }
}
