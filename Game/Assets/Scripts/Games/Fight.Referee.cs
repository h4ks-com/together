using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Net;
using UnityEngine;

namespace Together.Games
{
    /// <summary>The referee's side of a paint fight: only the host's game runs this (or mine, alone).</summary>
    public static partial class Fight
    {
        public static float OutFor = 3f, SafeFor = 2.5f, HillFor = 45f; const float HillRadius = 6f;
        /// <summary>Seconds: the count before it begins, the hiders' start in prop hunt, how long the result stands (tests shorten them).</summary>
        public static float CountFor = 5f, HideFor = 30f, OverFor = 12f;
        static readonly List<Vector3> _spots = new List<Vector3>();      // places somebody can be put down, all over the field
        static System.Random _rng = new System.Random();
        static double _overAt, _hillTick, _targetAt;
        static int _nextTarget;
        static readonly Dictionary<byte, Vector3> _lastSpawn = new Dictionary<byte, Vector3>();
        static int _lastHunter = -1;

        /// <summary>Somebody asks something of the referee.</summary>
        static void Asked(byte from, JObject h)
        {
            string op = (string)h["op"] ?? "";
            var f = Of(from);
            switch (op)
            {
                case "open":
                    if (Now != Phase.None && Now != Phase.Over) { Whisper(from, "A paint fight is open already."); return; }
                    ClearAll();
                    R = FightRules.From(h["r"]); Organizer = from; Now = Phase.Lobby; Result = "";
                    In.Add(NewFighter(from));
                    Log($"{GamesHub.NameOf(from)} opened a lobby: {ModeNow.name}, {ArenaOf(R.arena).name}");
                    Shout($"{GamesHub.NameOf(from)} opened a paint fight: {ModeNow.name}, {ArenaOf(R.arena).name.ToLowerInvariant()}. {Key()} joins.", from);
                    Changed();
                    break;
                case "join":
                    if (Now != Phase.Lobby) { Whisper(from, Now == Phase.None ? "No paint fight is open." : "That fight has begun: you can join the next one."); return; }
                    if (f != null) return;
                    In.Add(NewFighter(from));
                    Log($"{GamesHub.NameOf(from)} joined the lobby ({In.Count} in it)");
                    Changed();
                    break;
                case "leave":
                    if (f == null) return;
                    DropFlagOf(f);
                    In.Remove(f);
                    Log($"{f.name} left the fight ({In.Count} left)");
                    if (In.Count == 0 || (Now == Phase.Lobby && from == Organizer && In.Count == 0)) { Close(); return; }
                    if (from == Organizer) { Organizer = In[0].id; if (Now == Phase.Lobby) Shout($"{In[0].name} has the paint fight's lobby now.", 255); }
                    if (Running && In.Count < Mathf.Max(1, ModeNow.least)) { Finish("Not enough fighters left."); return; }
                    Changed();
                    break;
                case "rules":
                    if (Now != Phase.Lobby || from != Organizer) return;
                    R = FightRules.From(h["r"]);
                    foreach (var x in In) if (!GunsNow.choice.Contains(x.gun)) x.gun = GunsNow.choice[0];
                    Changed();
                    break;
                case "gun":
                    if (f == null || Now == Phase.None) return;
                    string want = (string)h["g"] ?? "";
                    if (!GunsNow.choice.Contains(want) || R.mode == "rack") return;
                    f.gun = want;      // (in a fight it is in their hands the next time they come back)
                    Changed();
                    break;
                case "start":
                    if (Now != Phase.Lobby || from != Organizer) return;
                    if (In.Count < ModeNow.least) { Whisper(from, $"{ModeNow.name} needs {ModeNow.least} or more."); return; }
                    Begin();
                    break;
                case "stop":
                    if (Now == Phase.None) return;
                    var net = NetGame.Instance;
                    if (from != Organizer && !(net != null && net.InRoom && from == RelayProtocol.HostId) && net != null && net.InRoom) return;
                    if (Now == Phase.Lobby) { Shout("The paint fight's lobby was closed.", 255); Close(); }
                    else Finish("Stopped.");
                    break;
                case "self":      // out of bounds, off the ground: they tag themselves out
                    if (f == null || Now != Phase.Playing || !f.Alive) return;
                    TagOut(f, null, (string)h["why"] ?? "", 0f);
                    break;
                case "target":
                {
                    if (f == null || Now != Phase.Playing || R.mode != "range") return;
                    int i = (int?)h["i"] ?? -1;
                    if (!Targets.TryGetValue(i, out var at)) return;
                    float far = Mathf.Clamp((float?)h["m"] ?? 0f, 0f, 3000f);
                    int worth = 1 + Mathf.FloorToInt(far / 50f);
                    f.points += worth; f.tags++;
                    if (far > f.best) f.best = far;
                    Targets.Remove(i);
                    Tell(new JObject { ["op"] = "hit", ["who"] = from, ["m"] = far, ["w"] = worth });
                    Changed();
                    break;
                }
                case "dry":
                    if (f == null || Now != Phase.Playing || R.mode != "props" || f.team != 1 || f.dry) return;
                    f.dry = true;
                    Changed();
                    break;
            }
        }

        static string Key() => Together.Player.Controls.Name("fight");

        static Fighter NewFighter(byte id) => new Fighter { id = id, name = GamesHub.NameOf(id), gun = GunsNow.choice[0], colour = FreeColour() };

        static int FreeColour()
        {
            for (int c = 0; c < PaintGuns.Colours.Length; c++) if (!In.Any(f => f.colour == c)) return c;
            return _rng.Next(PaintGuns.Colours.Length);
        }

        /// <summary>A line for everyone (a small notice); skip: somebody who needn't be told.</summary>
        static void Shout(string line, byte skip) => Tell(new JObject { ["op"] = "say", ["t"] = line, ["skip"] = skip });

        /// <summary>A line for one person.</summary>
        static void Whisper(byte to, string line)
        {
            var net = NetGame.Instance;
            var h = new JObject { ["op"] = "say", ["t"] = line, ["skip"] = 255 };
            if (to == MyId) Heard((byte)MyId, h, true);
            else if (net != null && net.InRoom) net.SendEnvelope(to, "fight", Text(h));
        }

        static void ClearAll()
        {
            In.Clear(); Targets.Clear(); Crates.Clear(); _spots.Clear(); _lastSpawn.Clear();
            TeamPoints[0] = TeamPoints[1] = 0; Result = "";
            foreach (var g in Flags) { g.carrier = -1; g.downAt = 0; }
            HillUntil = 0; _nextTarget = 0;
        }

        static void Close()
        {
            Now = Phase.None; ClearAll();
            Tell(Snapshot()); _dirty = false;
            SweepGuns();
            _sweepAt = Time.unscaledTime + 2.5f;      // (and once more: a gun somebody was just putting down as it ended)
        }
        static float _sweepAt = -1f;

        // ------------------------------------------------------------------ beginning

        static void Begin()
        {
            var mode = ModeNow;
            _rng = new System.Random();
            var arena = ArenaOf(R.arena);
            var centre = arena.centre;
            var town = Together.Town.Town.One;
            if (arena.place != null && town != null && town.Plan != null) { var pl = town.Plan.places.FirstOrDefault(p => p.name == arena.place); if (pl != null) centre = pl.at; }
            float reach = arena.radius * mode.wide;
            float gz = Together.World.Ground.Height(centre);
            FieldMid = PlanDoc.World(centre.x, centre.y, float.IsNaN(gz) ? 0f : gz); FieldReach = reach;
            FindSpots(FieldMid, reach, Mathf.Max(40, In.Count * 10));
            if (_spots.Count < In.Count) { Whisper(Organizer, arena.id != "home" && !Together.Town.Town.Ready ? "The island is still being put up. Try again in a moment, or fight around our street." : "There is no room to put everyone down there. Try another place."); Log("too few places to stand in " + arena.name); return; }

            foreach (var f in In) { f.tags = f.outs = f.points = f.rung = 0; f.gone = f.dry = false; f.outUntil = 0; f.team = -1; f.lives = R.lives; f.lastFar = 0; f.best = 0; f.lastGun = ""; }
            TeamPoints[0] = TeamPoints[1] = 0;
            var order = In.OrderBy(_ => _rng.Next()).ToList();
            if (mode.teams) for (int i = 0; i < order.Count; i++) { order[i].team = i % 2; order[i].colour = TeamColours[i % 2]; }
            else if (R.mode == "tag")
            {
                foreach (var f in In) f.team = 0;
                order[0].team = 1;
            }
            else if (R.mode == "props")
            {
                int hunters = Mathf.Max(1, In.Count / 3);
                // (a different hunter from last time, when the same people play again)
                int first = 0; for (int i = 0; i < In.Count; i++) if (In[i].id == _lastHunter) first = (i + 1) % In.Count;
                for (int i = 0; i < In.Count; i++) In[i].team = 0;
                for (int i = 0; i < hunters; i++) In[(first + i) % In.Count].team = 1;
                _lastHunter = In[first].id;
            }
            if (!mode.teams) { int c = 0; foreach (var f in In) f.colour = c++ % PaintGuns.Colours.Length; }
            foreach (var f in In)
            {
                if (R.mode == "rack") f.gun = Rack[0];
                else if (!GunsNow.choice.Contains(f.gun)) f.gun = GunsNow.choice[0];
            }

            // where everyone starts: as far from each other as the field allows; a team round its own base
            _lastSpawn.Clear();
            if (mode.teams)
            {
                var (a, b) = FarPair();
                Flags[0].home = Flags[0].at = a; Flags[1].home = Flags[1].at = b; Flags[0].carrier = Flags[1].carrier = -1; Flags[0].downAt = Flags[1].downAt = 0;
                foreach (var f in In) Put(f, NearFree(f.team == 0 ? a : b));
            }
            else foreach (var f in order) Put(f, FarFree(f));

            Crates.Clear();
            if (R.crates && R.mode != "props")
            {
                int want = Mathf.Clamp(In.Count * 2 + 2, 4, 24);
                foreach (var s in _spots.OrderBy(_ => _rng.Next()).Take(want)) Crates.Add(s);
            }
            Targets.Clear(); _nextTarget = 0; _targetAt = 0;
            HillUntil = 0;
            Now = Phase.Countdown;
            StartAt = Clock + CountFor; EndAt = StartAt + R.minutes * 60.0;
            SeekAt = R.mode == "props" ? StartAt + HideFor : StartAt;
            if (R.mode == "props") EndAt = SeekAt + R.minutes * 60.0;
            foreach (var f in In) f.safeUntil = StartAt + 1.0;
            Log($"begins: {mode.name}, {arena.name} (reach {reach:0} m, {_spots.Count} places to stand, {Crates.Count} crates), {In.Count} fighting");
            Changed();
        }

        /// <summary>Puts a fighter down at a spot (their own game takes them there when it hears).</summary>
        static void Put(Fighter f, Vector3 at)
        {
            f.spawn = at;
            var to = FieldMid - at; to.y = 0;
            f.spawnYaw = to.sqrMagnitude > 1f ? Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg : (float)_rng.NextDouble() * 360f;
            f.spawnSeq++;
            _lastSpawn[f.id] = at;
        }

        /// <summary>Finds places all over the field where somebody can stand: open ground, dry, nothing overhead, not steep.</summary>
        static void FindSpots(Vector3 mid, float reach, int want)
        {
            _spots.Clear();
            var plan = PlanDoc.Plan(mid);
            for (int tries = 0; tries < want * 40 && _spots.Count < want; tries++)
            {
                float a = (float)_rng.NextDouble() * Mathf.PI * 2f, r = Mathf.Sqrt((float)_rng.NextDouble()) * reach * 0.94f;
                var p = plan + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                if (!Standable(p, out var at)) continue;
                bool crowded = false;
                foreach (var s in _spots) if ((s - at).sqrMagnitude < 36f) { crowded = true; break; }
                if (!crowded) _spots.Add(at);
            }
        }

        /// <summary>Places to stand in a field, found the way a fight finds them (tests look at them).</summary>
        public static List<Vector3> TestSpots(string arenaId, int want, out Vector3 mid, out float reach)
        {
            var arena = ArenaOf(arenaId); var centre = arena.centre;
            var town = Together.Town.Town.One;
            if (arena.place != null && town != null && town.Plan != null) { var pl = town.Plan.places.FirstOrDefault(p => p.name == arena.place); if (pl != null) centre = pl.at; }
            float gz = Together.World.Ground.Height(centre);
            mid = PlanDoc.World(centre.x, centre.y, float.IsNaN(gz) ? 0f : gz); reach = arena.radius;
            var keep = new List<Vector3>(_spots);
            FindSpots(mid, reach, want);
            var found = new List<Vector3>(_spots);
            _spots.Clear(); _spots.AddRange(keep);
            return found;
        }

        /// <summary>Can somebody stand here (a point on the plan)? Dry ground, fairly level, open to the sky, room for a body.</summary>
        public static bool Standable(Vector2 plan, out Vector3 at)
        {
            at = default;
            float z = Together.World.Ground.Height(plan);
            var top = PlanDoc.World(plan.x, plan.y, (float.IsNaN(z) ? 0f : z) + 90f);
            if (!Physics.Raycast(top, Vector3.down, out var hit, 200f, ~0, QueryTriggerInteraction.Ignore)) return false;
            if (!float.IsNaN(z) && Mathf.Abs(hit.point.y - z) > 0.6f) return false;      // (a roof, a tree, a bridge: not the ground)
            if (hit.point.y < Together.Town.TownPlan.Sea + 0.35f && Together.World.Ground.HasIsland) return false;      // under water
            if (hit.normal.y < 0.9f) return false;
            if (hit.collider.GetComponentInParent<Placed>() != null || hit.collider.GetComponentInParent<CharacterController>() != null) return false;
            var feet = hit.point + Vector3.up * 0.45f;
            if (Physics.CheckCapsule(feet, feet + Vector3.up * 1.2f, 0.38f, ~0, QueryTriggerInteraction.Ignore)) return false;
            at = hit.point + Vector3.up * 0.06f;
            return true;
        }

        static (Vector3 a, Vector3 b) FarPair()
        {
            Vector3 a = _spots[0], b = _spots[_spots.Count - 1]; float best = -1;
            for (int i = 0; i < _spots.Count; i++)
                for (int j = i + 1; j < _spots.Count; j++)
                {
                    float d = (_spots[i] - _spots[j]).sqrMagnitude;
                    if (d > best) { best = d; a = _spots[i]; b = _spots[j]; }
                }
            return (a, b);
        }

        /// <summary>The free spot nearest this place (a team's base).</summary>
        static Vector3 NearFree(Vector3 near)
        {
            Vector3 best = near; float bd = float.MaxValue;
            foreach (var s in _spots)
            {
                if (_lastSpawn.Values.Any(v => (v - s).sqrMagnitude < 9f)) continue;
                float d = (s - near).sqrMagnitude;
                if (d < bd) { bd = d; best = s; }
            }
            return best;
        }

        /// <summary>The spot furthest from everyone this fighter is against (where they stand now, and where anyone was
        /// last put down), not where they were themselves put last.</summary>
        static Vector3 FarFree(Fighter f)
        {
            var net = NetGame.Instance;
            var others = new List<Vector3>();
            foreach (var o in In)
            {
                if (o.id == f.id || o.gone) continue;
                if (TeamsNow && o.team == f.team) continue;
                var t = net != null ? net.TransformOfPlayer(o.id) : null;
                if (Now == Phase.Playing && t != null) others.Add(t.position);
                if (_lastSpawn.TryGetValue(o.id, out var ls) && (Now != Phase.Playing || o.outUntil > 0)) others.Add(ls);
            }
            _lastSpawn.TryGetValue(f.id, out var mine);
            Vector3 best = _spots[_rng.Next(_spots.Count)]; float bd = -1;
            // (among the few furthest, one by chance: nobody should know where a tagged fighter comes back)
            var ranked = new List<(float d, Vector3 s)>();
            foreach (var s in _spots)
            {
                if ((s - mine).sqrMagnitude < 100f && _spots.Count > 3) continue;
                float d = float.MaxValue;
                foreach (var o in others) d = Mathf.Min(d, (s - o).sqrMagnitude);
                ranked.Add((d, s));
                if (d > bd) { bd = d; best = s; }
            }
            if (others.Count == 0) return ranked.Count > 0 ? ranked[_rng.Next(ranked.Count)].s : best;
            ranked.Sort((x, y) => y.d.CompareTo(x.d));
            int among = Mathf.Min(ranked.Count, Now == Phase.Playing ? 4 : 1);
            return among > 0 ? ranked[_rng.Next(among)].s : best;
        }

        // ------------------------------------------------------------------ paint on somebody

        /// <summary>Paint has landed on someone (every game hears of every splash; only the referee judges it).
        /// True: these two are in a fight together, so it is the fight's business and not a mess to be washed off.</summary>
        public static bool Painted(byte who, byte by, string gun, float metres)
        {
            if (!Running) return false;
            var fw = Of(who); var fb = Of(by);
            if (fw == null || fb == null) return false;
            if (!Referee || Now != Phase.Playing) return true;
            if (!fw.Alive || !fb.Alive || Clock < fw.safeUntil || who == by) return true;
            switch (R.mode)
            {
                case "teams": case "flag": if (fw.team == fb.team) return true; break;
                case "tag": if (fb.team != 1 || fw.team != 0) return true; break;
                case "props": if (fb.team != 1 || fw.team != 0 || Clock < SeekAt) return true; break;
                case "range": return true;
            }
            TagOut(fw, fb, gun, metres);
            return true;
        }

        static void TagOut(Fighter fw, Fighter fb, string gun, float metres)
        {
            var mode = ModeNow;
            fw.outs++;
            fw.lastBy = fb != null ? fb.id : fw.id; fw.lastGun = gun ?? ""; fw.lastFar = metres;
            if (fb != null) { fb.tags++; if (metres > fb.best) fb.best = metres; if (fb.team >= 0 && mode.teams && R.mode == "teams") TeamPoints[fb.team & 1]++; }
            DropFlagOf(fw);
            switch (R.mode)
            {
                case "last":
                    fw.lives--;
                    if (fw.lives <= 0) fw.gone = true; else fw.outUntil = Clock + OutFor;
                    break;
                case "tag":
                    fw.team = 1; fw.safeUntil = Clock + 1.5;      // a painter now, where they stand
                    break;
                case "props":
                    fw.gone = true;
                    break;
                case "rack":
                    if (fb != null)
                    {
                        fb.rung++;
                        if (fb.rung < Rack.Length) fb.gun = Rack[fb.rung];
                    }
                    fw.outUntil = Clock + OutFor;
                    break;
                default:
                    fw.outUntil = Clock + OutFor;
                    break;
            }
            Log($"{(fb != null ? fb.name : "the field")} tagged {fw.name}" + (fb != null ? $" ({gun}, {metres:0} m)" : $" ({gun})"));
            Tell(new JObject { ["op"] = "tag", ["who"] = fw.id, ["by"] = fb != null ? fb.id : 255, ["g"] = gun ?? "", ["m"] = metres });
            Changed();
            CheckEnd();
        }

        static void DropFlagOf(Fighter f)
        {
            if (R.mode != "flag") return;
            var net = NetGame.Instance;
            for (int i = 0; i < 2; i++)
                if (Flags[i].carrier == f.id)
                {
                    var t = net != null ? net.TransformOfPlayer(f.id) : null;
                    Flags[i].carrier = -1; Flags[i].downAt = Clock;
                    if (t != null) Flags[i].at = Grounded(t.position);
                    Shout($"The {TeamNames[i].ToLowerInvariant()} flag is down.", 255);
                }
        }

        static Vector3 Grounded(Vector3 p) => Physics.Raycast(p + Vector3.up * 1.5f, Vector3.down, out var hit, 60f, ~0, QueryTriggerInteraction.Ignore) ? hit.point : p;

        // ------------------------------------------------------------------ every frame

        static void RefereeTick()
        {
            if (!Referee) { _dirty = false; return; }
            if (_sweepAt > 0 && Time.unscaledTime > _sweepAt && Now == Phase.None) { _sweepAt = -1f; SweepGuns(); }
            double now = Clock;
            if (Now == Phase.Countdown && now >= StartAt) { Now = Phase.Playing; _hillTick = now; Changed(); Log("go"); }
            if (Now == Phase.Playing)
            {
                var net = NetGame.Instance;
                // tagged fighters come back
                foreach (var f in In)
                    if (!f.gone && f.outUntil > 0 && now >= f.outUntil)
                    {
                        f.outUntil = 0; f.safeUntil = now + SafeFor;
                        if (_spots.Count > 0) Put(f, TeamsNow && R.mode == "flag" ? NearFree(Flags[f.team & 1].home) : FarFree(f));
                        Changed();
                    }
                if (R.mode == "hill") HillTick(now, net);
                if (R.mode == "flag") FlagTick(now, net);
                if (R.mode == "range") RangeTick(now, net);
                if (now >= EndAt) Finish(null);
                else CheckEnd();
            }
            if (Now == Phase.Over && now >= _overAt) Close();
            if (_dirty && Now != Phase.None) { _dirty = false; Tell(Snapshot()); }
        }

        static void HillTick(double now, NetGame net)
        {
            if (now >= HillUntil && _spots.Count > 0)
            {
                // a new hill: somewhere in the inner half of the field, not where it just was
                var inner = _spots.Where(s => (s - FieldMid).magnitude < FieldReach * 0.6f && (s - Hill).sqrMagnitude > 400f).ToList();
                if (inner.Count == 0) inner = _spots;
                // and not where somebody already stands (a hill put down under a fighter's feet was theirs from the start)
                var feet = new List<Vector3>();
                foreach (var f in In) { var ft = net != null ? net.TransformOfPlayer(f.id) : null; if (ft != null) feet.Add(ft.position); }
                var free = inner.Where(s => feet.All(p => (p - s).sqrMagnitude > 20f * 20f)).ToList();
                if (free.Count > 0) inner = free;
                Hill = inner[_rng.Next(inner.Count)]; HillUntil = now + HillFor;
                Shout("The hill has moved.", 255);
                Changed();
            }
            if (now - _hillTick < 1.0) return;
            _hillTick = now;
            var on = new List<Fighter>();
            foreach (var f in In)
            {
                if (!f.Alive) continue;
                var t = net != null ? net.TransformOfPlayer(f.id) : null;
                if (t == null) continue;
                var d = t.position - Hill;
                if (d.x * d.x + d.z * d.z < HillRadius * HillRadius && Mathf.Abs(d.y) < 4f) on.Add(f);
            }
            if (on.Count == 1) { on[0].points++; Changed(); }
        }

        static void FlagTick(double now, NetGame net)
        {
            for (int i = 0; i < 2; i++)
            {
                var flag = Flags[i];
                if (flag.carrier >= 0)
                {
                    var c = Of(flag.carrier);
                    var ct = c != null && net != null ? net.TransformOfPlayer(c.id) : null;
                    if (c == null || ct == null || !c.Alive) { flag.carrier = -1; flag.downAt = now; if (ct != null) flag.at = Grounded(ct.position); Changed(); continue; }
                    flag.at = ct.position;
                    // home with it, and our own flag is standing there: a capture
                    var mine = Flags[c.team & 1];
                    if ((ct.position - mine.home).sqrMagnitude < 2.5f * 2.5f && mine.carrier < 0 && (mine.at - mine.home).sqrMagnitude < 0.01f)
                    {
                        c.points++; TeamPoints[c.team & 1]++;
                        flag.carrier = -1; flag.at = flag.home; flag.downAt = 0;
                        Shout($"{c.name} captured the {TeamNames[i].ToLowerInvariant()} flag!", 255);
                        Changed();
                    }
                    continue;
                }
                bool away = (flag.at - flag.home).sqrMagnitude > 0.01f;
                if (away && now - flag.downAt > 25.0) { flag.at = flag.home; flag.downAt = 0; Shout($"The {TeamNames[i].ToLowerInvariant()} flag is back at its base.", 255); Changed(); continue; }
                foreach (var f in In)
                {
                    if (!f.Alive || now < f.safeUntil - SafeFor + 0.5) continue;
                    var t = net != null ? net.TransformOfPlayer(f.id) : null;
                    if (t == null || (t.position - flag.at).sqrMagnitude > 1.6f * 1.6f) continue;
                    if (f.team == i) { if (away) { flag.at = flag.home; flag.downAt = 0; Shout($"{f.name} sent the {TeamNames[i].ToLowerInvariant()} flag home.", 255); Changed(); } }
                    else if (Flags[0].carrier != f.id && Flags[1].carrier != f.id) { flag.carrier = f.id; Shout($"{f.name} has the {TeamNames[i].ToLowerInvariant()} flag!", 255); Changed(); }
                    break;
                }
            }
        }

        static void RangeTick(double now, NetGame net)
        {
            if (now < _targetAt || Targets.Count >= 6 || _spots.Count == 0) return;
            _targetAt = now + 1.6;
            // somewhere a fighter can see from where they stand, nearer ones more often than far ones
            var shooter = In[_rng.Next(In.Count)];
            var st = net != null ? net.TransformOfPlayer(shooter.id) : null;
            var eye = (st != null ? st.position : FieldMid) + Vector3.up * 1.5f;
            for (int tries = 0; tries < 30; tries++)
            {
                var s = _spots[_rng.Next(_spots.Count)];
                float d = Vector3.Distance(s, eye);
                if (d < 12f) continue;
                if (Targets.Values.Any(v => (v - s).sqrMagnitude < 25f)) continue;
                var mid = s + Vector3.up * 1.2f;
                if (Physics.Linecast(eye, mid, ~0, QueryTriggerInteraction.Ignore)) continue;
                Targets[_nextTarget++] = s;
                Changed();
                return;
            }
        }

        static void CheckEnd()
        {
            if (Now != Phase.Playing) return;
            var mode = ModeNow;
            switch (R.mode)
            {
                case "ffa": case "sharp": case "hill":
                    if (R.goal > 0 && In.Any(f => ScoreOf(f) >= R.goal)) Finish(null);
                    break;
                case "teams": case "flag":
                    if (R.goal > 0 && (TeamPoints[0] >= R.goal || TeamPoints[1] >= R.goal)) Finish(null);
                    break;
                case "last":
                    if (In.Count(f => !f.gone) <= (In.Count > 1 ? 1 : 0)) Finish(null);
                    break;
                case "tag":
                    if (In.Count(f => f.team == 0) <= (In.Count > 2 ? 1 : 0)) Finish(null);
                    break;
                case "rack":
                    if (In.Any(f => f.rung >= Rack.Length)) Finish(null);
                    break;
                case "props":
                    if (!In.Any(f => f.team == 0 && !f.gone)) Finish(null);
                    else if (In.Where(f => f.team == 1).All(f => f.dry)) Finish(null);
                    break;
            }
        }

        static string Names(IEnumerable<Fighter> fs)
        {
            var n = fs.Select(f => f.name).ToList();
            return n.Count == 0 ? "nobody" : n.Count == 1 ? n[0] : string.Join(", ", n.Take(n.Count - 1)) + " and " + n[n.Count - 1];
        }

        /// <summary>The fight is over: who won.</summary>
        static void Finish(string why)
        {
            if (Now != Phase.Playing && Now != Phase.Countdown) return;
            string res;
            switch (R.mode)
            {
                case "teams": case "flag":
                    res = TeamPoints[0] == TeamPoints[1] ? $"A draw, {TeamPoints[0]} each." : $"{TeamNames[TeamPoints[0] > TeamPoints[1] ? 0 : 1]} wins, {Mathf.Max(TeamPoints[0], TeamPoints[1])} to {Mathf.Min(TeamPoints[0], TeamPoints[1])}.";
                    break;
                case "last":
                {
                    var left = In.Where(f => !f.gone).OrderByDescending(f => f.lives).ToList();
                    res = left.Count == 0 ? "Nobody is left standing." : left.Count == 1 || left[0].lives > left[1].lives ? $"{left[0].name} is the last one standing." : $"Time is up: {Names(left.Where(f => f.lives == left[0].lives))} have the most lives left.";
                    break;
                }
                case "tag":
                {
                    var clean = In.Where(f => f.team == 0).ToList();
                    res = clean.Count == 0 ? "Everyone was painted." : $"{Names(clean)} stayed clean.";
                    break;
                }
                case "props":
                {
                    var hid = In.Where(f => f.team == 0 && !f.gone).ToList();
                    var hunters = In.Where(f => f.team == 1).ToList();
                    res = !In.Any(f => f.team == 0) ? "Nobody is left hiding." : hid.Count == 0 ? $"The hunters found everyone: {Names(hunters)} {(hunters.Count == 1 ? "wins" : "win")}." : $"{Names(hid)} {(hid.Count == 1 ? "was" : "were")} never found: the hiders win.";
                    break;
                }
                case "range":
                {
                    int total = In.Sum(f => f.points); float far = In.Count > 0 ? In.Max(f => f.best) : 0;
                    var top = In.OrderByDescending(f => f.points).First();
                    res = In.Count == 1 ? $"{total} points from {top.tags} target{(top.tags == 1 ? "" : "s")}. Longest shot: {far:0} m." : $"{top.name} leads with {top.points} points; {total} together. Longest shot: {far:0} m.";
                    break;
                }
                default:
                {
                    var best = In.OrderByDescending(ScoreOf).ToList();
                    int top = best.Count > 0 ? ScoreOf(best[0]) : 0;
                    var winners = best.Where(f => ScoreOf(f) == top).ToList();
                    res = top == 0 ? "Nobody scored." : winners.Count > 1 ? $"A draw between {Names(winners)}."
                        : R.mode == "hill" ? $"{winners[0].name} wins, with {winners[0].points} seconds on the hill."
                        : R.mode == "rack" ? (winners[0].rung >= Rack.Length ? $"{winners[0].name} wins: all the way up the rack." : $"{winners[0].name} wins, furthest up the rack (gun {winners[0].rung + 1} of {Rack.Length}).")
                        : $"{winners[0].name} wins with {ScoreWords(winners[0])}.";
                    break;
                }
            }
            Result = (string.IsNullOrEmpty(why) ? "" : why + " ") + res;
            Now = Phase.Over; _overAt = Clock + OverFor;
            Targets.Clear();
            Log("over: " + Result);
            Tell(Snapshot()); _dirty = false;
        }

        /// <summary>The fight's own guns are taken away again (the referee's game does it for everyone).</summary>
        static void SweepGuns()
        {
            if (!Referee) return;
            var keys = Placed.All.Keys.Where(k => k != null && k.StartsWith(GunKey)).ToList();
            foreach (var k in keys)
            {
                var s = HouseLayout.Current(k); s.present = false;
                HouseLayout.Apply(s, true);
            }
            if (keys.Count > 0) Log($"took away {keys.Count} of the fight's guns");
        }
    }
}
