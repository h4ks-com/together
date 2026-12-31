using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Together.Avatars;
using Together.Fly;
using Together.Net;
using UnityEngine;

namespace Together.Ships
{
    /// <summary>
    /// The people of a ship's crew, to be seen: they walk her decks and stairs, stand to the guns, work the pumps, kneel at a hole with planks, haul at halyards and braces, walk round
    /// the capstan, steer when nobody else does; and with nothing to do they lean on the rail, sit, stroll, talk, sleep in the hammocks at night. A ball that strikes near makes them
    /// stumble and get up again; when she goes down they jump over the side and swim.
    /// Only a picture: what the crew does is reckoned by the rules (Ship.Guns, Ship.Harm, Ship.Crew) whether anybody is drawn or not. Every game sees to its own by what it knows of the
    /// ship, so nothing goes over the net for them.
    /// </summary>
    public sealed class ShipFolk
    {
        public const int Most = 6, MostOfAll = 10; const float Seen = 130f, Gone = 190f;
        /// <summary>For a test, in a game that draws nothing: they walk all the same.</summary>
        public static bool ForTest, BodiesForTest; static int _bodies; public static int BodiesNow => _bodies;

        internal struct Job { public string kind, id; public Vector3 at, face; public int rank; public bool At(in Job o) => kind == o.kind && id == o.id; }
        public sealed class Hand
        {
            internal int i; internal System.Random rnd; public Vector3 at; public float yaw; internal List<Vector3> way; internal int leg; internal Task<List<Vector3>> asked; internal Job job; internal bool has, there; internal float till, go, down, lie, turn, retry; internal string doing;
            internal AvatarBody body; internal Transform holder; internal bool shown = true; internal string look; internal GameObject mop;
            /// <summary>What they are at, and whether they have come to it.</summary>
            public string Kind => has ? job.kind : null; public string Id => job.id; public bool There => there;
        }
        readonly Ship s; readonly List<Hand> _hands = new List<Hand>(); readonly List<Job> _jobs = new List<Job>(); readonly Dictionary<string, Vector3> _stands = new Dictionary<string, Vector3>(); List<int> _rail; float _deal, _look, _cap; string[] _faces; bool _leaving;
        public ShipFolk(Ship ship) { s = ship; } public IReadOnlyList<Hand> Hands => _hands;

        // ------------------------------------------------------------------ all of them

        public void Tick(float dt, string[] faces)
        {
            float far = (Drone.Eye - s.transform.position).magnitude; bool may = ForTest || Restaurant.Looks.Shown && faces != null, on = may && s.state.crew > 0 && s.Going < 0.98f && (ForTest || far < Seen);
            if (!on) { if (_hands.Count > 0 && (!may || s.state.crew < 1 || far > Gone || s.Going >= 0.98f)) Away(); if (_hands.Count == 0) return; if (far > Seen) { foreach (var h in _hands) Show(h, false); return; } }
            var nav = ShipPath.Ready(s.plan); if (nav == null) return; _faces = faces; if (_rail == null) Rails(nav);
            if (!_leaving) { int n = Mathf.Min(Most, s.state.crew); while (_hands.Count > n) { Drop(_hands[_hands.Count - 1]); _hands.RemoveAt(_hands.Count - 1); } while (_hands.Count < n) Join(nav); }
            if (s.Sinking && s.Going > 0.06f) _leaving = true; else if (!s.Sinking) _leaving = false; _cap += 38f * dt; if (Time.time > _deal) { _deal = Time.time + 0.5f; if (!_leaving) Deal(nav); Doors(); }
            for (int i = _hands.Count - 1; i >= 0; i--) { var h = _hands[i]; if (_leaving) { if (Leave(h, nav, dt)) { _hands.RemoveAt(i); continue; } } else Step(h, nav, dt); Pose(h, dt); }
            if (Time.time > _look) { _look = Time.time + 0.25f; Bodies(far); }
        }
        public void Away() { foreach (var h in _hands) Drop(h); _hands.Clear(); _leaving = false; }
        static void Drop(Hand h) { if (h.body != null) _bodies--; if (h.holder != null) UnityEngine.Object.Destroy(h.holder.gameObject); h.body = null; h.holder = null; }
        void Join(ShipPath.Nav nav)
        {
            var h = new Hand { i = _hands.Count, rnd = new System.Random(s.key.GetHashCode() * 31 + _hands.Count) }; int c = Free(h, nav); if (c < 0) c = 0; h.at = nav.at[c]; h.yaw = h.rnd.Next(360); h.till = Time.time + 1 + 9 * (float)h.rnd.NextDouble(); _hands.Add(h);
        }
        // somewhere on the open deck to stroll to, out of the way of guns and gangways
        int Free(Hand h, ShipPath.Nav nav)
        {
            for (int k = 0; k < 40; k++) { int c = h.rnd.Next(nav.at.Length); if (!nav.main[c] || !nav.sky[c] || nav.edge[c] || !Clear(nav.at[c])) continue; return c; } for (int c = 0; c < nav.at.Length; c++) if (nav.main[c] && nav.sky[c]) return c; return -1;
        }
        bool Clear(Vector3 p)
        {
            foreach (var g in s.plan.cannons) if ((ShipPlan.V(g.at) - p).sqrMagnitude < 1.7f * 1.7f) return false; foreach (var q in s.plan.places) if ((q.kind == "gangway" || q.kind == "ladder" || q.kind == "plank" || q.kind == "helm") && (q.At - p).sqrMagnitude < 1.5f * 1.5f) return false;
            foreach (var o in _hands) if ((o.at - p).sqrMagnitude < 0.8f * 0.8f) return false; return true;
        }
        void Rails(ShipPath.Nav nav)
        {
            _rail = new List<int>(); for (int c = 0; c < nav.at.Length; c++) { var p = nav.at[c]; if (!nav.main[c] || !nav.sky[c] || Mathf.Abs(p.x) < s.plan.beam * 0.22f || nav.near[c * 8 + (p.x > 0 ? 0 : 1)] >= 0) continue; bool out_ = true; for (float o = 0.4f; o < 2f && out_; o += 0.2f) if (nav.Cell(p.x + Mathf.Sign(p.x) * o, p.y, p.z, 0.6f) >= 0) out_ = false; if (out_) _rail.Add(c); }
        }
        // doors give way before them as they do for anybody (Ship.Walk opens and shuts them)
        void Doors() { foreach (var h in _hands) if (h.way != null) s.DoorFor(h.at); }

        // ------------------------------------------------------------------ who does what

        void Add(string kind, string id, Vector3 at, Vector3 face, int rank) => _jobs.Add(new Job { kind = kind, id = id, at = at, face = face, rank = rank });
        /// <summary>The floor to stand on for something at that point (kept: it doesn't move).</summary>
        bool Stand(ShipPath.Nav nav, string id, Vector3 p, out Vector3 at)
        {
            if (_stands.TryGetValue(id, out at)) return !float.IsNaN(at.x); int c = -1; foreach (float reach in Reaches) for (int k = 0; k < 6 && c < 0; k++) c = nav.Near(p + Vector3.down * 0.5f * k, reach, 0.4f, true); at = c >= 0 ? nav.at[c] : new Vector3(float.NaN, 0, 0); _stands[id] = at; return c >= 0;
        }
        void Deal(ShipPath.Nav nav)
        {
            _jobs.Clear(); int n = _hands.Count; Vector3 a;
            int patch = Mathf.Min(s.HandsPatch, s.state.holes.Count); for (int i = 0; i < s.state.holes.Count && patch > 0; i++) { string id = s.state.holes[i]; var p = s.HoleIn(id); if (Stand(nav, "hole" + id, p, out a)) { Add("patch", id, a, p, 0); patch--; } }
            if (s.HandsPump > 0) { int left = s.HandsPump, k = 0; foreach (var p in s.plan.places) { if (p.kind != "pump" || left <= 0) continue; int at = k++; if (at < s.Pumps && s.Taken(s.PumpSpot(at)) || !Stand(nav, p.id, p.At, out a)) continue; Add("pump", p.id, a, a + Dir(p.yaw), 1); left--; } }
            if (!s.Tied && !s.Anchored && !s.Steered) { var p = First("helm"); if (p != null && Stand(nav, p.id, p.At, out a)) Add("helm", p.id, a, a + Dir(p.yaw), 2); }
            int teams = Mathf.Min(n, s.HandsGuns > 0 ? Mathf.Max(1, s.HandsGuns / 2) : 0); for (int i = 0; i < s.guns.Count && teams > 0; i++) { var g = s.guns[i]; if (g.None || g.manned || g.stage == 3 && !g.ports) continue; var p = ShipPlan.V(g.c.at); var f = Dir(g.c.yaw); if (!Stand(nav, "gun" + g.c.id, p + Dir(g.c.yaw + 90) * 0.8f - f * 0.05f, out a)) continue; Add("gun", g.c.id, a, p + f * 0.2f, 3); teams--; }
            foreach (var r in s.rigs) { if (r.m == null) continue; if (Mathf.Abs(r.set - r.want) > 0.04f) Ropes(nav, "halyard", r.m.id, 2); if (Mathf.Abs(Mathf.DeltaAngle(r.brace, r.braceWant)) > 5f) Ropes(nav, "brace", r.m.id, 1); }
            if (!s.state.anchored && s.Cable > 0.02f) { var p = First("capstan"); if (p != null) for (int k = 0; k < 4; k++) Add("capstan", "bar" + k, Ring(nav, p, k * 90 + _cap), Middle(p), 5); }

            foreach (var h in _hands) { if (!h.has || h.job.rank > 9) continue; int k = _jobs.FindIndex(j => j.At(h.job)); if (k < 0) Idle(h, nav, true); else { h.job.at = _jobs[k].at; _jobs.RemoveAt(k); } }
            _jobs.Sort((x, y) => x.rank.CompareTo(y.rank)); foreach (var j in _jobs)
            {
                Hand best = null; float bs = 1e9f; foreach (var h in _hands) { if (h.has && h.job.rank <= j.rank) continue; float d = Flat(h.at - j.at).magnitude + Mathf.Abs(h.at.y - j.at.y) * 5f + (h.has && h.job.rank < 9 ? 60 : 0) + (h.down > 0 ? 20 : 0); if (d < bs) { bs = d; best = h; } } if (best != null) Take(best, j);
            }
            foreach (var h in _hands) if (!h.has || h.job.rank > 9 && Time.time > h.till) Idle(h, nav, false);
        }
        void Ropes(ShipPath.Nav nav, string kind, string mast, int n) { foreach (var p in s.plan.places) if (p.kind == kind && p.mast == mast) { for (int k = 0; k < n; k++) if (Stand(nav, p.id + k, p.At - Dir(p.yaw) * 0.75f * k, out var a)) Add(kind, p.id + k, a, a + Dir(p.yaw), 4); return; } }
        ShipPlan.Place First(string kind) { foreach (var p in s.plan.places) if (p.kind == kind) return p; return null; }
        static Vector3 Dir(float yaw) => Quaternion.Euler(0, yaw, 0) * Vector3.forward; static Vector3 Flat(Vector3 v) { v.y = 0; return v; }
        static Vector3 Middle(ShipPlan.Place cap) => cap.At + Dir(cap.yaw) * Mathf.Abs(cap.At.x);      // (it stands on the ship's middle line)
        static Vector3 Ring(ShipPath.Nav nav, ShipPlan.Place cap, float a) { var m = Middle(cap); foreach (float r in Rounds) { var p = m + Dir(a) * r; int c = nav.Cell(p.x, m.y, p.z, 0.3f); if (c >= 0) { p.y = nav.at[c].y; return p; } } return m + Dir(a) * 1.2f; }
        static readonly float[] Reaches = { 1f, 1.9f, 3f };
        static readonly float[] Rounds = { 1.3f, 1.2f, 1.1f, 1.05f };
        void Take(Hand h, Job j) { h.job = j; h.has = true; h.there = false; h.way = null; h.asked = null; h.retry = 0; h.lie = 0; Do(h, null); }

        bool Doing(string kind, Hand but) { foreach (var o in _hands) if (o != but && o.has && o.job.kind == kind) return true; return false; }
        // nothing to do: something people do on a ship
        void Idle(Hand h, ShipPath.Nav nav, bool after)
        {
            h.till = Time.time + 18 + 50 * (float)h.rnd.NextDouble(); bool night = World.DayCycle.PhaseNow == "night"; double u = h.rnd.NextDouble(); Vector3 a; if (after && u < 0.5) { Take(h, new Job { kind = "stand", id = "", at = h.at, face = h.at + Dir(h.yaw), rank = 10 }); h.till = Time.time + 4; return; }
            if (night && h.i % 2 == 1) { int k = 0; foreach (var p in s.plan.places) if (p.kind == "hammock" && k++ == h.i / 2 && s.Stands("hammock", p.At) && Stand(nav, p.id, p.At + new Vector3(p.At.x > 0 ? -1.2f : 1.2f, -0.45f, 0), out a)) { Take(h, new Job { kind = "sleep", id = p.id, at = a, face = p.At, rank = 10 }); h.till = Time.time + 240; return; } }
            // one keeps a look out from the bow, one or two wash the deck by day
            if (u < 0.3 && !Doing("lookout", h) && _rail.Count > 0) { int best = _rail[0]; foreach (int c in _rail) if (nav.at[c].z > nav.at[best].z) best = c; a = nav.at[best]; if (Clear(a)) { Take(h, new Job { kind = "lookout", id = "", at = a, face = a + new Vector3(Mathf.Sign(a.x) * 0.8f, 0, 1f), rank = 10 }); h.till = Time.time + 60 + 60 * (float)h.rnd.NextDouble(); return; } }
            if (!night && !s.Flying && h.rnd.NextDouble() < 0.28 && !Doing("swab", h)) { int c = Free(h, nav); if (c >= 0) { a = nav.at[c]; Take(h, new Job { kind = "swab", id = "", at = a, face = a + Dir(h.rnd.Next(360)), rank = 10 }); h.till = Time.time + 25 + 25 * (float)h.rnd.NextDouble(); return; } }
            if (u < 0.42 && _rail.Count > 0) for (int k = 0; k < 12; k++) { int c = _rail[h.rnd.Next(_rail.Count)]; a = nav.at[c]; if (!Clear(a)) continue; Take(h, new Job { kind = "rail", id = "", at = a, face = a + new Vector3(Mathf.Sign(a.x), 0, 0), rank = 10 }); return; }
            if (u < 0.6) { int k = h.rnd.Next(12), i = 0; foreach (var p in s.plan.places) { if (p.kind != "seat" || p.room == "cabin" || i++ < k % 5) continue; bool used = false; foreach (var o in _hands) if (o != h && o.has && o.job.id == p.id) used = true; for (int q = 0; q < s.spots.Count && !used; q++) if (s.spots[q].seat && (s.spots[q].at - p.At).sqrMagnitude < 0.09f && s.Taken(q)) used = true; if (used || !Stand(nav, p.id, p.At + Vector3.down * 0.48f, out a)) continue; Take(h, new Job { kind = "seat", id = p.id, at = a, face = p.At, rank = 10 }); h.turn = p.yaw; return; } }
            if (u < 0.78) foreach (var o in _hands) { if (o == h || !o.has || !o.there || o.job.kind != "stand" && o.job.kind != "rail" || (o.at - h.at).sqrMagnitude > 300) continue; int c = nav.Near(o.at + Dir(o.yaw + (o.job.kind == "rail" ? 90 : 0)) * 1.1f, 0.7f, 0.4f, true); if (c < 0) continue; Take(h, new Job { kind = "talk", id = "", at = nav.at[c], face = o.at, rank = 10 }); if (o.job.kind == "stand") { o.job.face = nav.at[c]; o.till = Mathf.Max(o.till, Time.time + 15); } return; }
            int f = Free(h, nav); a = f < 0 ? h.at : nav.at[f]; Take(h, new Job { kind = "stand", id = "", at = a, face = a + Dir(h.rnd.Next(360)), rank = 10 }); h.till = Time.time + 12 + 20 * (float)h.rnd.NextDouble();
        }

        // ------------------------------------------------------------------ going there

        void Step(Hand h, ShipPath.Nav nav, float dt)
        {
            float was = h.go; if (h.down > 0) { h.go = 0; h.down -= dt; if (h.down <= 0) { Do(h, "stand"); h.doing = null; } return; } if (!h.has) { h.go = 0; return; }
            if (h.job.kind == "capstan" && h.there) { var p = First("capstan"); int k = h.job.id[3] - '0'; var o = Flat(h.at - Middle(p)); float now = Mathf.Atan2(o.x, o.z) * Mathf.Rad2Deg; now = Mathf.MoveTowardsAngle(now, k * 90 + _cap, 72 * dt); var to = Ring(nav, p, now); float l = Flat(to - h.at).magnitude; h.go = dt > 0 ? Mathf.Lerp(h.go, Mathf.Min(1.8f, l / dt), 1 - Mathf.Exp(-6 * dt)) : 0; h.at = Vector3.MoveTowards(h.at, to, 2f * dt); Face(h, Middle(p) + Dir(now + 60) * 1.2f, dt * 2); return; }      // (each at a bar of their own; who comes late catches up with it round the edge)
            if (h.there)
            {
                h.go = Mathf.MoveTowards(was, 0, 6 * dt); if (Flat(h.job.at - h.at).sqrMagnitude > 0.5f * 0.5f && h.job.kind != "sleep" && h.job.kind != "seat") { h.there = false; return; } if (h.job.kind == "sleep" || h.job.kind == "seat") { h.lie = Mathf.MoveTowards(h.lie, 1, dt * 0.7f); if (h.job.kind == "seat") h.yaw = Mathf.MoveTowardsAngle(h.yaw, h.turn, 160 * dt); return; } Face(h, h.job.face, dt);
                if (h.job.rank > 9) { var me = Media.Radio.LocalPlayer(); if (me != null && me.Aboard == s && Mathf.Abs(me.AboardAt.y - h.at.y) < 1 && Flat(me.AboardAt - h.at).sqrMagnitude < 0.55f * 0.55f) h.till = Mathf.Min(h.till, Time.time); } return;      // (somebody wants to stand where they stand: they make room)
            }
            if (h.lie > 0) { h.lie = Mathf.MoveTowards(h.lie, 0, dt * (h.body != null && h.shown && h.body.Lying > 0.02f ? 0.55f : 0.9f)); h.go = 0; return; }
            if (h.way == null)
            {
                h.go = Mathf.MoveTowards(was, 0, 6 * dt); if (Flat(h.job.at - h.at).sqrMagnitude < 0.12f * 0.12f && Mathf.Abs(h.job.at.y - h.at.y) < 0.4f) { h.there = true; return; } if (Time.time < h.retry) return;
                if (h.asked == null) { h.asked = ShipPath.Ask(s, h.at, h.job.at); return; } if (!h.asked.IsCompleted) return; h.way = h.asked.IsFaulted ? null : h.asked.Result; h.asked = null; h.leg = 1; if (h.way == null) { h.retry = Time.time + 6; if (h.job.rank > 9) h.till = 0; } else if (h.way.Count < 2) { h.way = null; h.there = true; } return;
            }
            Walk(h, nav, h.job.rank < 9 ? 2.7f : 1.25f, dt); if (h.way == null) h.there = true;
        }
        void Walk(Hand h, ShipPath.Nav nav, float pace, float dt)
        {
            var to = h.way[h.leg]; var d = Flat(to - h.at); bool stairs = Mathf.Abs(to.y - h.at.y) > 0.35f; h.go = Mathf.MoveTowards(h.go, stairs ? Mathf.Min(pace, 1.5f) : pace, 5 * dt); float step = h.go * dt, l = d.magnitude; if (l > 0.02f) h.yaw = Mathf.MoveTowardsAngle(h.yaw, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 420 * dt);
            if (l <= step + 0.01f) { h.at = new Vector3(to.x, h.at.y, to.z); if (++h.leg >= h.way.Count) h.way = null; } else h.at += d * (step / l); int c = nav.Cell(h.at.x, h.at.y, h.at.z, 0.6f); if (c >= 0) h.at.y = Mathf.Lerp(h.at.y, nav.at[c].y, 1 - Mathf.Exp(-14 * dt)); else h.at.y = Mathf.MoveTowards(h.at.y, to.y, dt * 2);
        }
        static void Face(Hand h, Vector3 p, float dt) { var d = Flat(p - h.at); if (d.sqrMagnitude > 0.0004f) h.yaw = Mathf.MoveTowardsAngle(h.yaw, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 240 * dt); }

        /// <summary>A ball has struck her there (her own space): whoever is near loses their footing, and gets up again.</summary>
        public void Shake(Vector3 at)
        {
            foreach (var h in _hands)
            {
                float d = (h.at + Vector3.up - at).magnitude; if (d > 6.5f || h.lie > 0 || h.down > 0) continue; if (h.shown && h.body != null) h.body.Flinch(s.transform.TransformDirection(h.at - at)); if (d > 3.2f || h.job.kind == "patch" && h.there) continue; h.go = 0; h.down = 2.4f + 0.8f * (float)h.rnd.NextDouble(); h.doing = null; Do(h, "faint");
            }
        }

        // ------------------------------------------------------------------ how it looks

        static void Do(Hand h, string emote)
        {
            if (h.body == null || !h.shown) { h.doing = null; return; } if (emote == null) { if (h.doing != null) h.body.PlayEmote("stand"); h.doing = null; return; } if (h.doing == emote) return; h.doing = emote; h.body.PlayEmote(emote);
        }
        void Pose(Hand h, float dt)
        {
            if (h.body == null || !h.shown) return; var b = h.body; float tall = Mathf.Clamp(b.EyeHeight / 1.45f, 0.4f, 1.6f); Vector3 at = h.at; var q = Quaternion.Euler(0, h.yaw, 0);
            bool abed = false; if (h.there && h.lie > 0.02f && h.job.kind == "sleep") { var p = Find(h.job.id); if (p != null) { abed = true; at = p.At + new Vector3(0, -0.015f * tall, 0.03f * tall); q = Quaternion.Euler(0, 180, 0); b.hammock = 0.42f; if (h.lie >= 1 && b.Lying > 0.95f) b.SetFace("sleep", 1f); } }      // (their hips there, their feet toward the stern; the body gets itself in and out: Avatar/AvatarBody.Sit.cs)
            else if (h.lie > 0 && h.job.kind == "seat") at = Vector3.Lerp(at, h.job.face, Mathf.SmoothStep(0, 1, h.lie));
            if (!abed) b.hammock = null; b.seated = abed || h.job.kind == "seat" && h.there && h.lie > 0.15f; h.holder.localPosition = at; h.holder.localRotation = q; b.ground = s.transform; b.stepTurns = h.lie <= 0f; b.speed = h.go; if (h.job.kind != "lookout") b.headYaw = Mathf.MoveTowards(b.headYaw, 0, 90 * dt); bool swabs = false;      // (what their hands and backs do: Ship.Toil.cs, Avatar/AvatarBody.Deck.cs)
            if (h.there && h.down <= 0) switch (h.job.kind)
            {
                case "patch": Do(h, "kneel"); s.AtHole(b, h.job.face, true); break;
                case "pump": { var p = Find(h.job.id); if (p != null) s.AtPump(b, s.Node(p.node), p.yaw); break; }
                case "helm": { var p = Find(h.job.id); s.AtWheel(b, Dir(p != null ? p.yaw : h.yaw)); break; }
                case "gun": { var g = s.guns.Find(k => k.c.id == h.job.id); if (g != null) s.AtGun(b, g, g.stage < 3, -1); break; }
                case "halyard": case "brace": s.AtRope(b, h.job.kind, s.transform.TransformPoint(h.at + Dir(h.yaw) * 0.37f), false); break;
                case "capstan": s.Winch(b); break;
                case "rail": { var f = h.job.face - h.job.at; f = Flat(f).normalized * 0.36f + Vector3.up * 1.0f; var x = Dir(h.yaw + 90) * 0.22f; b.LeanOn(s.transform.TransformPoint(h.at + f - x), s.transform.TransformPoint(h.at + f + x)); break; }
                case "lookout": { var f = Flat(h.job.face - h.job.at).normalized * 0.36f + Vector3.up * 1.0f - Dir(h.yaw + 90) * 0.2f; b.LookOut(s.transform.TransformPoint(h.at + f)); break; }
                case "swab": { swabs = true; b.Swab(out var top, out var foot); Mop(h, top, foot); break; }
                case "talk": if (h.go < 0.05f) Do(h, "chat_away"); break;
            }
            if (h.mop != null && h.mop.activeSelf != swabs) h.mop.SetActive(swabs);
        }
        // a mop: a shaft and a head of rags, made here
        void Mop(Hand h, Vector3 top, Vector3 foot)
        {
            if (h.mop == null)
            {
                h.mop = new GameObject("mop"); h.mop.transform.SetParent(h.holder, false); void Piece(PrimitiveType kind, Vector3 at, Vector3 size, string mat) { var g = GameObject.CreatePrimitive(kind); UnityEngine.Object.Destroy(g.GetComponent<Collider>()); g.transform.SetParent(h.mop.transform, false); g.transform.localPosition = at; g.transform.localScale = size; g.GetComponent<Renderer>().sharedMaterial = ShipDress.Mat(mat, s.state.look); }
                Piece(PrimitiveType.Cylinder, new Vector3(0, 0.74f, 0), new Vector3(0.028f, 0.68f, 0.028f), "wood"); Piece(PrimitiveType.Sphere, new Vector3(0, 0.05f, 0), new Vector3(0.26f, 0.11f, 0.2f), "rope");
            }
            var way = top - foot; h.mop.transform.SetPositionAndRotation(foot, Quaternion.FromToRotation(Vector3.up, way.normalized)); h.mop.transform.localScale = Vector3.one * (way.magnitude / 1.42f);
        }
        ShipPlan.Place Find(string id) { foreach (var p in s.plan.places) if (p.id == id) return p; return null; }

        // bodies for those who can be seen: near enough, and on the open deck or on the deck one is on oneself. The others walk on unseen and unmoved
        void Bodies(float far)
        {
            var eye = s.transform.InverseTransformPoint(Drone.Eye); var nav = ShipPath.Ready(s.plan); bool inside = Mathf.Abs(eye.x) < s.plan.beam * 0.6f && Mathf.Abs(eye.z) < s.plan.length * 0.6f, made = false; foreach (var h in _hands)
            {
                int c = nav.Cell(h.at.x, h.at.y, h.at.z, 0.7f); bool sky = c < 0 || nav.sky[c], see = far < Seen && (sky || inside && Mathf.Abs(eye.y - 1.4f - h.at.y) < 3.4f && (eye - h.at).sqrMagnitude < 32 * 32); if (h.body == null) { if (see && !made && _bodies < MostOfAll && (!ForTest || BodiesForTest)) made = Dress(h); } else Show(h, see);
            }
        }
        bool Dress(Hand h)
        {
            if (_faces == null || _faces.Length == 0) return false; string look = _faces[h.i % _faces.Length]; var b = Restaurant.Looks.BodyFor(look, "one of the crew", BodiesForTest); if (b == null) return false; _bodies++; h.look = look; h.body = b; h.shown = true; h.doing = null; b.walk = h.i % 3 == 2 ? 1 : 0; h.holder = new GameObject("hand " + h.i).transform; h.holder.SetParent(s.transform, false); h.holder.localPosition = h.at; b.transform.SetParent(h.holder, false); b.transform.localPosition = Vector3.zero; b.transform.localRotation = Quaternion.identity; return true;
        }
        static void Show(Hand h, bool on) { if (h.holder == null || h.shown == on) return; h.shown = on; h.doing = null; h.holder.gameObject.SetActive(on); }

        // ------------------------------------------------------------------ over the side

        // to the nearest rail that is still above the sea, and over it. True: gone from the ship
        bool Leave(Hand h, ShipPath.Nav nav, float dt)
        {
            if (h.lie > 0) { h.lie = Mathf.MoveTowards(h.lie, 0, dt * 1.4f); return false; } if (h.down > 0) { Step(h, nav, dt); return false; }
            if (!h.has || h.job.kind != "leave") { int best = -1; float bd = 1e9f; foreach (int c in _rail) { var p = nav.at[c]; float d = (p - h.at).sqrMagnitude + (p.z * 7 % 3 + h.i) * 2; if (d < bd && Clear(p)) { bd = d; best = c; } } var a = best < 0 ? h.at : nav.at[best]; Take(h, new Job { kind = "leave", id = "", at = a, face = a + new Vector3(a.x < 0 ? -1 : 1, 0, 0), rank = 0 }); h.till = Time.time + 1.5f + h.i * 1.1f; }
            if (!h.there) Step(h, nav, dt); var w = s.transform.TransformPoint(h.at); if (w.y > Ship.World_Sea + 0.5f && (!h.there || Time.time < h.till)) return false;
            var side = s.transform.TransformDirection(new Vector3(h.at.x < 0 ? -1 : 1, 0, 0)); side.y = 0; Swimmers.Over(h, w, side.normalized, s); return true;
        }

        /// <summary>Those who have jumped: down into the sea, a little way off, and there they tread water till somebody has surely come for them.</summary>
        public static class Swimmers
        {
            sealed class One { public Hand h; public Vector3 at, v, from; public float yaw, since; public bool wet; } static readonly List<One> _all = new List<One>(); public static int Count => _all.Count;
            internal static void Over(Hand h, Vector3 w, Vector3 side, Ship s)
            {
                var o = new One { h = h, at = w, from = s.transform.position, since = Time.time, yaw = Mathf.Atan2(side.x, side.z) * Mathf.Rad2Deg, v = side * 2.6f + Vector3.up * 3.1f + Flat(s.Velocity) }; _all.Add(o); if (h.holder == null) return; if (!h.shown) Show(h, true); h.holder.SetParent(null, true); h.holder.localScale = Vector3.one; Put0(h.body.rightHand); Put0(h.body.leftHand); h.body.seated = false; h.body.speed = 0; h.body.airborne = true;
            }
            static void Put0(AvatarBody.HandControl c) { c.on = false; c.worldTarget = null; }
            public static void Tick(float dt)
            {
                for (int i = _all.Count - 1; i >= 0; i--)
                {
                    var o = _all[i]; var h = o.h; float age = Time.time - o.since, far = (Drone.Eye - o.at).magnitude; float tall = h.body != null ? h.body.EyeHeight : 1.45f, lies = Ship.World_Sea - tall + 0.16f;
                    if (!o.wet) { o.v += Vector3.down * 9.8f * dt; o.at += o.v * dt; if (o.at.y < lies + tall * 0.35f) { o.wet = true; o.v = new Vector3(o.v.x * 0.3f, o.v.y * 0.25f, o.v.z * 0.3f); if (!NetGame.Headless) ShipSmoke.Spray(new Vector3(o.at.x, Ship.World_Sea, o.at.z), 0.5f); if (h.body != null) { h.body.airborne = false; h.body.swimming = true; } } }
                    else
                    {
                        var away = Flat(o.at - o.from); float go = away.magnitude < 34 ? 0.95f : 0; float to = go > 0 ? Mathf.Atan2(away.x, away.z) * Mathf.Rad2Deg : Mathf.Atan2(-away.x, -away.z) * Mathf.Rad2Deg; o.yaw = Mathf.MoveTowardsAngle(o.yaw, to, 60 * dt); o.v = Vector3.MoveTowards(o.v, Quaternion.Euler(0, o.yaw, 0) * Vector3.forward * go + Vector3.up * (lies + 0.04f * Mathf.Sin(Time.time * 1.7f + h.i) - o.at.y) * 1.8f, 3 * dt); o.at += o.v * dt;
                        if (h.body != null) { h.body.swimSpeed = Flat(o.v).magnitude; h.body.speed = 0; }
                    }
                    if (h.holder != null) h.holder.SetPositionAndRotation(o.at, Quaternion.Euler(0, o.yaw, 0)); var cam = Camera.main; bool looked = far < 90 && cam != null && Vector3.Dot(cam.transform.forward, (o.at - cam.transform.position).normalized) > 0.5f;
                    if (h.body == null && age > 40 || far > 170 || age > 100 && !looked || age > 300) { Drop(h); _all.RemoveAt(i); }
                }
            }
        }
    }

    public partial class Ship
    {
        ShipFolk _folk; /// <summary>Her crew as they are seen (null: none yet).</summary>
        public ShipFolk Folk => _folk;
        /// <summary>One of her crew comes to a door: it gives way.</summary>
        internal void DoorFor(Vector3 p) { foreach (var d in _doorNodes) { var at = ShipPlan.V(d.d.at); if (Mathf.Abs(p.y - at.y) < 2.4f && Flat2(p - at) < 1.7f * 1.7f) d.held = Mathf.Max(d.held, Time.time + 1.2f); } }
        static float Flat2(Vector3 v) => v.x * v.x + v.z * v.z;
    }
}
