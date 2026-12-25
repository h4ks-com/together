using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Games;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.AI
{
    /// <summary>
    /// Paint fights. A companion joins a lobby when she is asked in (the lobby's "Ask the companions in", or anyone saying
    /// so: her tool paint_fight), and may open one when asked to. Once a fight begins she plays it herself, frame by frame,
    /// with no thinking in between (her mind is told when it begins and how it ended, and she can talk all through it):
    /// she looks for whoever is against her, closes to where her gun is good, steps from side to side and shoots; carries
    /// flags home, stands on the hill, runs from the painters in paint tag, hides as a thing in prop hunt and keeps still,
    /// fetches paint from a crate when she is out, shoots targets. Her aim is a person's: a moment to react, a miss that
    /// grows with distance, with her own moving and with theirs; she sees no further than a person would, and a hider
    /// that keeps still is only found from close by.
    /// </summary>
    public partial class AiAgent
    {
        bool _fightHooked, _fightIn;
        Fight.Phase _fightWas = Fight.Phase.None;
        int _fightSeq = -1;
        float _fightReactAt = -1f, _fightNextShot, _fightGoalAt, _fightStrafe, _fightStrafeUntil, _fightPropAt, _fightStuckAt, _fightWetAt, _fightLogAt;
        Vector3 _fightGoal, _fightStuckPos, _fightHide;
        bool _fightHidden;
        readonly Dictionary<int, (Vector3 at, float t, Vector3 v)> _fightSeen = new Dictionary<int, (Vector3, float, Vector3)>();
        static readonly RaycastHit[] FightHits = new RaycastHit[12];

        static JObject FightTool() => Fn("paint_fight",
            "A paint fight is a game with rules that everyone can join: free for all, teams, capture the flag, hold the hill, paint tag, prop hunt (hiding as things) and more. Nobody is hurt: someone tagged with paint comes back a moment later. " +
            "look: how things stand. join: join the lobby that is open (when it starts you are put down on the field with a paint gun, and you play by yourself until it is over; you can still talk). leave: leave it. " +
            "open: open a lobby yourself, only when someone asks you to. start: start the lobby you opened, once the others have joined.",
            ("do", "look, join, leave, open or start"), ("game", "for open: free for all, sharpshooters, team fight, capture the flag, last one standing, paint tag, hold the hill, up the rack, prop hunt, or target practice"));

        static string FightPlace() { string n = Fight.ArenaOf(Fight.R.arena).name; return char.ToLowerInvariant(n[0]) + n.Substring(1); }

        /// <summary>How the paint fight stands, in words for her.</summary>
        string FightWords()
        {
            if (Fight.Now == Fight.Phase.None) return "No paint fight is open.";
            var mode = Fight.ModeNow; var me = Fight.Me;
            string who = Fight.In.Count == 0 ? "nobody yet" : string.Join(", ", Fight.In.Select(f => f.id == Fight.MyId ? "you" : f.name));
            if (Fight.Now == Fight.Phase.Lobby)
                return $"A lobby is open for {mode.name} ({mode.about}), to be played {FightPlace()}. Waiting in it: {who}." + (me == null ? " You are not in it." : "");
            if (Fight.Now == Fight.Phase.Over) return "The paint fight is over. " + Fight.Result;
            string scores = string.Join("; ", Fight.In.Select(f => (f.id == Fight.MyId ? "you" : f.name) + ": " + Fight.ScoreWords(f)));
            return $"A paint fight is going on {FightPlace()}: {mode.name} ({mode.about}). {scores}." + (me == null ? " You are not in it." : "");
        }

        string DoFight(string what, string game)
        {
            var me = Fight.Me;
            bool none = Fight.Now == Fight.Phase.None || Fight.Now == Fight.Phase.Over;
            switch (what)
            {
                case "join":
                    if (none) return "no paint fight is open. People open one themselves; you can open one (do: open) if someone asks you to.";
                    if (me != null) return "you are already in it. " + FightWords();
                    if (Fight.Now != Fight.Phase.Lobby) return "the fight has already begun: you can join the next one";
                    Fight.Join();
                    return $"you joined the lobby for {Fight.ModeNow.name}. When it starts you are put down on the field with a paint gun and you play by yourself until it is over. You can still talk.";
                case "leave":
                    if (me == null || none) return "you aren't in a paint fight";
                    Fight.Leave();
                    return "you left the paint fight";
                case "open":
                {
                    if (!none) return "a paint fight is already open. " + FightWords();
                    string g = (game ?? "").Trim().ToLowerInvariant();
                    var mode = Fight.Modes.FirstOrDefault(m => g.Length > 2 && (m.id == g || m.name.ToLowerInvariant().Contains(g) || g.Contains(m.name.ToLowerInvariant()))) ?? Fight.Modes[0];
                    Fight.Open(new FightRules { mode = mode.id, minutes = mode.minutes, goal = mode.goal });
                    return $"you opened a lobby for {mode.name} ({mode.about}) Everyone has been told and can join. When they have, start it (do: start).";
                }
                case "start":
                    if (Fight.Now != Fight.Phase.Lobby) return none ? "no lobby is open" : "it has already begun";
                    if (Fight.Organizer != Fight.MyId) return "only whoever opened the lobby can start it";
                    if (Fight.In.Count < Fight.ModeNow.least) return $"{Fight.ModeNow.name} needs {Fight.ModeNow.least} or more to play; {Fight.In.Count} so far";
                    Fight.Start();
                    return "it starts after a count of five";
                default:
                    return FightWords();
            }
        }

        /// <summary>Her mind is told when a lobby opens, when the fight she is in begins, and how it ended.</summary>
        void FightNews()
        {
            if (!_fightHooked)
            {
                _fightHooked = true;
                if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-fightbot") >= 0)      // (the fight test: nothing else walks her about)
                { NetGame.AutoWalkPaused = true; HouseLayout.SaveEnabled = false; var cc = _me.GetComponent<CharacterController>(); if (cc != null) cc.enabled = true; }
                Fight.Called += by =>
                {
                    if (this == null || Fight.Now != Fight.Phase.Lobby || Fight.Me != null || _asleep) return;
                    Fight.Join();
                    Observe($"{GamesHub.NameOf(by)} asked you into a paint fight ({Fight.ModeNow.name}: {Fight.ModeNow.about}) and you have joined the lobby. When it starts you are put down on the field with a paint gun and you play by yourself; nobody is hurt. Say something about it if you like.", 2);
                };
            }
            var now = Fight.Now; bool inIt = Fight.Me != null;
            if (now == _fightWas && inIt == _fightIn) return;
            var mode = Fight.ModeNow;
            if (now == Fight.Phase.Lobby && _fightWas != Fight.Phase.Lobby && !inIt)
                Observe($"{GamesHub.NameOf((byte)Fight.Organizer)} has opened a paint fight for everyone: {mode.name} ({mode.about}) You can join the lobby with paint_fight if you would like to play.", 1);
            else if (now == Fight.Phase.Playing && _fightWas != Fight.Phase.Playing && inIt)
            {
                var me = Fight.Me;
                string role = mode.id == "props" ? (me.team == 1 ? " You are a hunter." : " You are hiding, as a thing.") : mode.id == "tag" ? (me.team == 1 ? " You are the painter." : " You are clean: keep away from the painter.")
                    : mode.teams ? $" You are on the {Fight.TeamNames[me.team & 1].ToLowerInvariant()} team." : "";
                Observe($"The paint fight has begun: {mode.name}. {mode.about}{role} You are out on the field {FightPlace()}, and you play by yourself now. You can talk while you play.", 1);
            }
            else if (now == Fight.Phase.Over && _fightWas != Fight.Phase.Over && (inIt || _fightIn))
                Observe("The paint fight is over. " + Fight.Result + (inIt ? $" You: {Fight.ScoreWords(Fight.Me)}." : "") + " You are back where you were before it.", 2);
            _fightWas = now; _fightIn = inIt;
        }

        static bool FightAgainst(Fighter me, Fighter f)
        {
            switch (Fight.R.mode)
            {
                case "teams": case "flag": case "tag": case "props": return f.team != me.team;
                default: return true;
            }
        }

        /// <summary>How far off this gun is worth shooting from, in her hands.</summary>
        static float FightReach(GunSpec g) =>
            g == null ? 0f : g.grenade ? 13f : g.pellets > 1 ? 16f : g.id == "paint_sniper" ? 240f : g.id == "paint_rifle" ? 110f : g.id == "paint_hose" ? 9f : g.auto ? 40f : 32f;

        Vector3 FightInField(Vector3 p)
        {
            var d = Flat(p - Fight.FieldMid); float most = Fight.FieldReach * 0.9f;
            if (d.magnitude > most) { d = d.normalized * most; p = new Vector3(Fight.FieldMid.x + d.x, p.y, Fight.FieldMid.z + d.z); }
            return p;
        }

        int _fightSide, _fightStuck; float _fightSideUntil, _fightSideFrom;

        /// <summary>Is the way shut this far ahead in this direction: something solid at chest height, or water or a drop under where her feet would be?</summary>
        bool FightBlocked(Vector3 pos, Vector3 d, float far)
        {
            var chest = pos + Vector3.up * 0.75f;
            int n = Physics.SphereCastNonAlloc(chest, 0.26f, d, FightHits, far, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var h = FightHits[i];
                if (h.distance <= 0 || h.collider.transform.IsChildOf(_me.transform) || h.collider.GetComponentInParent<Tool>() != null) continue;
                if (h.normal.y > 0.75f) continue;      // (ground rising ahead: she walks up it)
                return true;
            }
            if (Together.World.Ground.HasIsland && !_me.Swimming)
            {
                var ahead = pos + d * Mathf.Min(far, 1.6f) + Vector3.up * 1.0f;
                if (!Physics.Raycast(ahead, Vector3.down, out var under, 3.4f, ~0, QueryTriggerInteraction.Ignore) || under.point.y < Together.Town.TownPlan.Sea + 0.3f) return true;      // (a canal, the sea, a quay's edge)
            }
            return false;
        }

        /// <summary>A way round what is in front of her. Meeting something, she picks the side with the nearer way past and keeps
        /// to that side, going along the thing (the first open heading from the way she wants to go, turning to her side),
        /// until the straight way is open again and she is nearer than when she met it. No way found for a while: the other side.</summary>
        Vector3 FightDodge(Vector3 pos, Vector3 wish, Vector3 goal)
        {
            var dir = wish.normalized; float speed = wish.magnitude;
            float left = Flat(goal - pos).magnitude;
            if (_fightSide != 0)
            {
                if (!FightBlocked(pos, dir, 3.5f) && left < _fightSideFrom - 0.5f) _fightSide = 0;
                else if (Time.time > _fightSideUntil) { _fightSide = -_fightSide; _fightSideUntil = Time.time + 16f; _fightSideFrom = left; }
            }
            if (_fightSide == 0)
            {
                if (!FightBlocked(pos, dir, 1.6f)) return wish;
                int side = 0;
                for (float k = 30f; k <= 150f && side == 0; k += 30f)
                {
                    bool l = !FightBlocked(pos, Quaternion.Euler(0, -k, 0) * dir, 1.6f), r = !FightBlocked(pos, Quaternion.Euler(0, k, 0) * dir, 1.6f);
                    side = l && r ? (Random.value < 0.5f ? -1 : 1) : l ? -1 : r ? 1 : 0;
                }
                _fightSide = side != 0 ? side : Random.value < 0.5f ? -1 : 1; _fightSideUntil = Time.time + 12f; _fightSideFrom = left;
            }
            for (float k = 0f; k <= 180f; k += 20f)
            {
                var d = Quaternion.Euler(0, k * _fightSide, 0) * dir;
                if (!FightBlocked(pos, d, 1.4f)) return d * speed;
            }
            return -dir * speed;
        }

        /// <summary>In a fight that is going, her legs, her eyes and her trigger finger are the fight's. True when it has them.</summary>
        bool FightSteer()
        {
            FightNews();
            var me = Fight.Me;
            if (me == null || !Fight.Running) { _fightSeq = -1; return false; }
            if (_corners != null || _walk != null) { _corners = null; var w = _walk; _walk = null; w?.TrySetResult("the paint fight has begun: you are in it"); }
            _lookAt = null; _lookPoint = Vector3.zero;
            var pos = _me.transform.position;
            if (Fight.Now != Fight.Phase.Playing || !me.Alive || _me.Seated || Fight.Mine.Blind) { _me.aiMove = Vector3.zero; _fightReactAt = -1f; return true; }      // (a hunter waits in the dark while the others hide)
            if (me.spawnSeq != _fightSeq)
            {
                _fightSeq = me.spawnSeq; _fightGoalAt = 0; _fightReactAt = -1f; _fightHidden = false; _fightSeen.Clear();
                _fightPropAt = Time.time + Random.Range(1.5f, 4f); _fightStuckAt = Time.time + 3f; _fightStuckPos = pos; _yaw = _me.Yaw; _fightSide = 0;
                _fightHide = FightInField(pos + Quaternion.Euler(0, Random.Range(0f, 360f), 0) * Vector3.forward * Random.Range(8f, 26f));
            }
            // fallen in the water (a canal, the sea): six seconds of it and she is back where she was put down
            if (!_me.Swimming) _fightWetAt = Time.time + 6f;
            else if (Time.time > _fightWetAt) { _fightWetAt = Time.time + 6f; _me.Warp(me.spawn + Vector3.up * 0.1f); _fightGoalAt = 0; return true; }
            string mode = Fight.R.mode;
            var tool = Holder.Current; var gun = tool != null ? tool.gun : null;
            var eye = pos + Vector3.up * 1.45f;

            // ---- who is against me: the nearest one I can see, and the nearest at all
            Fighter seen = null, near = null; float seenD = 1e9f, nearD = 1e9f; Vector3 seenAt = default, seenV = default, nearAt = default;
            foreach (var f in Fight.In)
            {
                if (f.id == me.id || !f.Alive || f.gone || !FightAgainst(me, f)) continue;
                var tr = _net != null ? _net.TransformOfPlayer(f.id) : null; if (tr == null) continue;
                bool thing = Disguise.Of(f.id, out var size);
                var mid = tr.position + Vector3.up * (thing ? Mathf.Max(0.12f, size.y * 0.5f) : 1.0f);
                float d = Vector3.Distance(eye, mid);
                _fightSeen.TryGetValue(f.id, out var was);
                var v = was.t > 0 && Time.time - was.t > 0.05f ? Vector3.Lerp(was.v, (tr.position - was.at) / (Time.time - was.t), 0.5f) : was.v;
                if (was.t == 0 || Time.time - was.t > 0.25f) _fightSeen[f.id] = (tr.position, Time.time, v);
                if (d < nearD) { nearD = d; near = f; nearAt = tr.position; }
                // (a hider that keeps still is a thing among things: only from close by does she take it for one)
                float sight = thing ? (v.magnitude > 0.4f ? 30f : 4.5f) : gun != null && gun.Scoped ? 260f : 110f;
                if (d > sight || d >= seenD) continue;
                var from = eye + (mid - eye).normalized * 0.7f;
                if (Physics.Linecast(from, mid, out var hit, ~0, QueryTriggerInteraction.Ignore) && !hit.collider.transform.IsChildOf(tr) && Vector3.Distance(hit.point, mid) > 0.7f) continue;
                seenD = d; seen = f; seenAt = mid; seenV = v;
            }

            // ---- where to
            Vector3 goal = pos; bool hold = false, hunting = true;
            switch (mode)
            {
                case "range": hold = true; hunting = false; break;
                case "hill":
                    goal = Fight.Hill; hold = Flat(goal - pos).magnitude < 1.4f; hunting = false;
                    break;
                case "flag":
                {
                    var mine = Fight.Flags[me.team & 1]; var theirs = Fight.Flags[1 - (me.team & 1)];
                    Vector3 Where(Fight.Flag fl) { var c = fl.carrier >= 0 && _net != null ? _net.TransformOfPlayer((byte)fl.carrier) : null; return c != null ? c.position : fl.at; }
                    goal = theirs.carrier == me.id ? mine.home                      // I have theirs: home with it
                        : mine.carrier >= 0 || (mine.at - mine.home).sqrMagnitude > 4f ? Where(mine)      // ours is gone: after it
                        : Where(theirs);
                    hunting = false;
                    break;
                }
                case "tag":
                    if (me.team == 0)
                    {
                        hunting = false;
                        if (near != null && nearD < 45f) { var away = Flat(pos - nearAt); goal = pos + (away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward) * 14f; }
                        else hold = true;
                    }
                    break;
                case "props":
                    if (me.team == 0)
                    {
                        hunting = false;
                        if (!Disguise.On && Time.time > _fightPropAt) Disguise.Become(Fight.Props[Random.Range(0, Fight.Props.Length)]);      // (if the fight has not made her a thing already)
                        if (Disguise.On && !_fightHidden)
                        {
                            goal = _fightHide;
                            // there, or the hunters are coming: stand where I am and be a thing
                            if (Flat(goal - pos).magnitude < 1.2f || Fight.Clock > Fight.SeekAt - 2.0) { _fightHidden = true; Disguise.Still = true; }
                        }
                        else hold = true;
                        // found out and somebody is right on me: run for it
                        if (_fightHidden && near != null && nearD < 3.5f && seen != null) { Disguise.Still = false; var away = Flat(pos - nearAt); goal = pos + (away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward) * 10f; hold = false; }
                    }
                    break;
            }
            bool armed = gun != null && !PaintGuns.Locked;
            float reach = FightReach(gun);
            if (hunting)
            {
                if (seen != null && armed) { if (seenD > reach * 0.6f) goal = seenAt; else hold = true; }
                else
                {
                    if (Time.time > _fightGoalAt || Flat(_fightGoal - pos).magnitude < 3f)
                    {
                        _fightGoalAt = Time.time + Random.Range(6f, 12f);
                        var round = Quaternion.Euler(0, Random.Range(0f, 360f), 0) * Vector3.forward;
                        // towards where somebody is, roughly (paint flying, footsteps, a hider's little noise), or anywhere on the field
                        _fightGoal = near != null ? nearAt + round * Mathf.Min(mode == "props" ? 14f : 35f, nearD * 0.5f) : Fight.FieldMid + round * Random.Range(0f, Fight.FieldReach * 0.7f);
                    }
                    goal = _fightGoal;
                }
            }
            // out of paint altogether: to the nearest crate
            if (gun != null && PaintGuns.Limited && PaintGuns.Left(tool) == 0 && PaintGuns.Pods(gun) <= 0 && Fight.Crates.Count > 0 && mode != "props")
            {
                goal = Fight.Crates.OrderBy(c => (c - pos).sqrMagnitude).First(); hold = Flat(goal - pos).magnitude < 1.0f;
            }
            goal = FightInField(goal);

            // ---- legs
            var to = Flat(goal - pos);
            Vector3 wish = Vector3.zero;
            if (!hold && to.magnitude > 0.7f) wish = to.normalized * (seen != null && seenD < 20f ? _me.walkSpeed : _me.RunNow);
            if (seen != null && armed && seenD < reach && mode != "props")
            {
                // from side to side while she shoots, so she is not a standing mark
                if (Time.time > _fightStrafeUntil) { _fightStrafeUntil = Time.time + Random.Range(0.8f, 2.2f); _fightStrafe = Random.value < 0.3f ? 0 : Random.value < 0.5f ? -1 : 1; }
                var side = Vector3.Cross(Vector3.up, Flat(seenAt - pos).normalized);
                wish += side * _fightStrafe * _me.walkSpeed * 0.8f;
            }
            if (wish.sqrMagnitude > 0.01f)
            {
                wish = FightDodge(pos, wish, goal);
                // not getting anywhere: somewhere else, round the other way
                if (Time.time > _fightStuckAt)
                {
                    if (Flat(pos - _fightStuckPos).magnitude >= 0.6f) _fightStuck = 0;
                    else if (++_fightStuck >= 4) { _fightStuck = 0; Debug.Log($"[FightAi] stuck at {pos}: back to where she was put down"); _me.Warp(me.spawn + Vector3.up * 0.1f); _fightGoalAt = 0; _fightSide = 0; }
                    else if (_fightStuck >= 2) _me.JumpNow();      // (a kerb, a dip, a low thing: over it)
                    if (Flat(pos - _fightStuckPos).magnitude < 0.6f) { _fightGoalAt = 0; _fightSide = _fightSide != 0 ? -_fightSide : (Random.value < 0.5f ? -1 : 1); _fightSideUntil = Time.time + 12f; _fightSideFrom = Flat(goal - pos).magnitude + 3f; _fightHide = pos; }
                    _fightStuckAt = Time.time + 2.5f; _fightStuckPos = pos;
                }
            }
            else { _fightStuckAt = Time.time + 2.5f; _fightStuckPos = pos; }

            // ---- eyes and trigger
            bool shot = false;
            if (seen != null && armed)
            {
                if (_fightReactAt < 0) _fightReactAt = Time.time + Random.Range(0.45f, 0.9f);
                float flight = seenD / Mathf.Max(1f, gun.speed);
                var aim = seenAt + seenV * flight * 0.8f;
                aim += Vector3.up * Aim.Fall(gun, Vector3.Distance(eye, aim));
                _lookPoint = aim;
                var flat = Flat(aim - pos);
                float off = Mathf.Abs(Mathf.DeltaAngle(_yaw, Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg));
                if (Time.time > _fightReactAt && Time.time > _fightNextShot && seenD <= reach && off < 14f)
                {
                    float err = (gun.Scoped ? 0.45f : 1.2f) + (wish.sqrMagnitude > 0.3f ? 0.7f : 0f) + Mathf.Min(1.5f, seenV.magnitude * 0.22f);      // degrees
                    var miss = Random.insideUnitSphere * Mathf.Tan(err * Mathf.Deg2Rad) * seenD;
                    PaintGuns.Fire(_me, aim + miss);
                    _fightNextShot = Time.time + (gun.auto ? 1f / gun.rate : Mathf.Max(1f / gun.rate, 0.45f) + Random.Range(0.1f, 0.6f));
                    shot = true;
                }
            }
            else _fightReactAt = -1f;
            // target practice: the nearest target she has a clear line to
            if (mode == "range" && armed && !shot && Time.time > _fightNextShot && Fight.Targets.Count > 0)
            {
                Vector3? best = null; float bd = 1e9f;
                foreach (var kv in Fight.Targets)
                {
                    var bull = kv.Value + Vector3.up * 1.3f; float d = Vector3.Distance(eye, bull);
                    if (d >= bd || d > reach * 1.5f) continue;
                    var from = eye + (bull - eye).normalized * 0.7f;
                    if (Physics.Linecast(from, bull, out var hit, ~0, QueryTriggerInteraction.Ignore) && Vector3.Distance(hit.point, bull) > 0.6f) continue;
                    bd = d; best = bull;
                }
                if (best.HasValue)
                {
                    var aim = best.Value + Vector3.up * Aim.Fall(gun, bd);
                    _lookPoint = aim;
                    var flat = Flat(aim - pos);
                    if (Mathf.Abs(Mathf.DeltaAngle(_yaw, Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg)) < 8f)
                    {
                        PaintGuns.Fire(_me, aim + Random.insideUnitSphere * Mathf.Tan((gun.Scoped ? 0.2f : 0.6f) * Mathf.Deg2Rad) * bd);
                        _fightNextShot = Time.time + Random.Range(1.4f, 3f);
                    }
                }
            }
            if (_lookPoint == Vector3.zero && wish.sqrMagnitude > 0.01f) _yaw = Mathf.MoveTowardsAngle(_yaw, Mathf.Atan2(wish.x, wish.z) * Mathf.Rad2Deg, 360f * Time.deltaTime);
            _me.aiMove = Quaternion.Euler(0, -_yaw, 0) * wish;
            if (Time.time > _fightLogAt)
            {
                _fightLogAt = Time.time + 10f;
                Debug.Log($"[FightAi] {mode}: at {pos}, going {Flat(goal - pos).magnitude:0} m{(hold ? " (holding)" : "")}, {(seen != null ? $"sees {seen.name} {seenD:0} m off" : near != null ? $"nobody in sight, {near.name} {nearD:0} m off" : "nobody against her")}, {(gun != null ? $"{gun.name} {PaintGuns.Left(tool)}/{gun.shots}" : "no gun")}{(PaintGuns.Locked ? " (locked)" : "")}, {me.tags} tags {me.outs} outs {me.points} points; moving {_me.aiMove}{(_me.Swimming ? ", swimming" : "")}{(InWater ? ", in water" : "")}{(_me.Down ? ", lying down" : "")}{(_me.Airborne ? ", in the air" : "")}{(_fightSide != 0 ? ", going round something on her " + (_fightSide < 0 ? "left" : "right") : "")}, shut ahead: {Enumerable.Range(0, 8).Count(k => FightBlocked(pos, Quaternion.Euler(0, k * 45f, 0) * Vector3.forward, 1.5f))} of 8 ways");
            }
            return true;
        }
    }
}
