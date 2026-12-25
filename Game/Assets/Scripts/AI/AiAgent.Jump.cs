using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Fly;
using Together.Net;
using Together.Player;
using Together.World;
using UnityEngine;
using UnityEngine.AI;

namespace Together.AI
{
    /// <summary>
    /// Railings, low walls, hedges, benches: things got over (or onto) with a jump, the same jump anybody has. Her map knows
    /// the places outdoors where that can be done, and goes that way when it is the only one or saves a long way round;
    /// she is told what near her could be jumped; and she can jump or dive over a thing because she feels like it.
    /// </summary>
    public partial class AiAgent
    {
        const float HopMost = 1.09f;      // how high a held jump clears with a little to spare
        class Hop { public Vector3 from, to; public float high; public bool onto; public string name; public Collider thing; }

        static bool HopSolid(Collider c) => c != null && !c.isTrigger && !(c is CharacterController) && c.GetComponentInParent<CharacterController>() == null && c.GetComponentInParent<Door>() == null && c.GetComponentInParent<Craft>() == null && c.GetComponentInParent<Ride>() == null && (c.attachedRigidbody == null || c.attachedRigidbody.isKinematic);
        static readonly RaycastHit[] _hopHits = new RaycastHit[24];
        static bool HopRay(Vector3 from, Vector3 dir, float far, out RaycastHit best)
        {
            best = default; float d = float.MaxValue; int n = Physics.RaycastNonAlloc(from, dir, _hopHits, far, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (_hopHits[i].distance < d && HopSolid(_hopHits[i].collider)) { d = _hopHits[i].distance; best = _hopHits[i]; }
            return d < float.MaxValue;
        }
        /// <summary>What is under a spot. Felt for with a little ball, not a ray: a deck is boards with gaps between them and a
        /// bench is slats, and a ray goes straight through a gap to the lawn below.</summary>
        static bool HopUnder(Vector3 from, float far, out RaycastHit best)
        {
            best = default; float d = float.MaxValue; int n = Physics.SphereCastNonAlloc(from, 0.05f, Vector3.down, _hopHits, far, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (_hopHits[i].distance > 0 && _hopHits[i].distance < d && HopSolid(_hopHits[i].collider)) { d = _hopHits[i].distance; best = _hopHits[i]; }      // (0: something the ball began inside of, with no place on it given)
            return d < float.MaxValue;
        }
        static readonly Collider[] _hopIn = new Collider[16];
        static bool HopRoom(Vector3 feet, float tall = 1.5f)
        {
            int n = Physics.OverlapCapsuleNonAlloc(feet + Vector3.up * 0.3f, feet + Vector3.up * (tall - 0.2f), 0.19f, _hopIn, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (!(_hopIn[i] is CharacterController) && !_hopIn[i].name.StartsWith("Balcony_Lights") && _hopIn[i].GetComponentInParent<CharacterController>() == null) return false;
            return true;
        }

        /// <summary>What a jump this way from this spot would do: over the first low thing met, or up onto it. Null if nothing.</summary>
        static string _hopWhy;
        static Hop HopFrom(Vector3 at, Vector3 dir, float far, bool onto)
        {
            if (onto) return HopOnto(at, dir, far);
            _hopWhy = "nothing";
            dir.y = 0; dir.Normalize(); RaycastHit hit = default; float d = float.MaxValue;
            var side = new Vector3(dir.z, 0, -dir.x); foreach (float h in new[] { 0.3f, 0.55f, 0.85f }) for (int k = -2; k <= 2; k++) if (HopRay(at + Vector3.up * h + side * (k * 0.07f), dir, far, out var r) && r.distance < d) { d = r.distance; hit = r; }      // (as wide as she is: a railing is mostly gaps)
            if (d > far) return null;
            float top = float.MinValue;
            foreach (float in_ in new[] { 0.015f, 0.04f, 0.1f, 0.2f }) if (HopRay(at + dir * (d + in_) + Vector3.up * 2.1f, Vector3.down, 2.2f, out var r)) top = Mathf.Max(top, r.point.y);
            float high = top - at.y; _hopWhy = $"{hit.collider.name} at {d:0.00} high {high:0.00}"; if (high < 0.3f || high > HopMost) return null;
            var start = at + dir * Mathf.Max(0, d - 0.45f);
            if (!HopRoom(new Vector3(start.x, top + 0.05f, start.z), 1.45f)) { _hopWhy += " no room above: " + _hopIn[0]?.name; return null; }      // (head room to go up in)
            var name = HopName(hit.collider);
            for (float s = d + 0.1f; s < d + 1.25f; s += 0.1f)
            {
                var p = at + dir * s; if (!HopRoom(new Vector3(p.x, top + 0.05f, p.z), 1.45f)) { _hopWhy += $" no room across at {s:0.0}: " + _hopIn[0]?.name; return null; }
                if (!HopRay(new Vector3(p.x, top + 0.5f, p.z), Vector3.down, 2.6f, out var r) || r.point.y > top - 0.25f) { if (r.collider != null && r.point.y > at.y + HopMost) return null; continue; }
                var to = at + dir * (s + 0.4f); if (!HopRay(new Vector3(to.x, top + 0.5f, to.z), Vector3.down, 2.6f, out r) || r.normal.y < 0.7f || r.point.y > top - 0.25f || r.point.y < at.y - 1.4f) { _hopWhy += " nowhere to land"; return null; }
                to.y = r.point.y; return HopRoom(to + Vector3.up * 0.08f) ? new Hop { from = start, to = to, high = high, name = name, thing = hit.collider } : null;
            }
            return null;
        }
        /// <summary>A jump up onto the first thing this way that she could stand on: a low wall, a planter, a bench, a table.
        /// Tops are felt for from above, a hand's width at a time, so a seat or a table top with nothing under its edge is
        /// found as well as a solid block. Null if there is nothing, if something too high to jump comes first, or if the
        /// first raised thing is too narrow to stand on (a railing's bar). With "only", nothing but that thing will do.</summary>
        static Hop HopOnto(Vector3 at, Vector3 dir, float far, Transform only = null)
        {
            _hopWhy = "nothing"; dir.y = 0; dir.Normalize();
            float reach = far; if (HopRay(at + Vector3.up * (HopMost + 0.3f), dir, far, out var wall)) reach = Mathf.Min(far, wall.distance - 0.15f);      // (taller than a jump: nothing beyond it)
            // The ground she walks on may rise on the way (a step, a curb, a slope). A thing is raised when it stands 0.3 m over
            // the lowest ground of the last half metre and comes up all at once: measured from the last sample alone, a seat on
            // a low plinth (two rises of a quarter metre, a hand apart) was taken for two steps of ground and never seen; and a
            // steep bank, which rises as much in half a metre, comes up little by little and is ground.
            System.Span<float> lately = stackalloc float[6]; int seen = 0; float before = at.y;
            float ground = at.y, edge = -1, first = -1, last = -1, top = 0; Collider thing = null;
            for (float s = 0.16f; s <= reach; s += 0.08f)
            {
                var p = at + dir * s;
                if (!HopUnder(new Vector3(p.x, at.y + HopMost + 0.3f, p.z), HopMost + 1.3f, out var r)) { if (edge >= 0) break; continue; }      // (a drop)
                if (edge < 0)
                {
                    if (r.point.y - at.y > HopMost) { _hopWhy = $"{r.collider.name} at {s:0.00} is too high"; return null; }
                    ground = seen < lately.Length ? at.y : float.MaxValue; for (int i = 0; i < Mathf.Min(seen, lately.Length); i++) ground = Mathf.Min(ground, lately[i]);      // (where she stands is part of it until she is half a metre on)
                    if (r.point.y - ground < 0.3f || r.point.y - before < 0.12f) { if (Mathf.Abs(r.point.y - at.y) > 0.45f) { _hopWhy = "the ground goes up or down"; return null; } lately[seen++ % lately.Length] = before = r.point.y; continue; }      // (ground she walks on: a step, a curb, a bank)
                    edge = s; top = r.point.y; thing = r.collider;
                    if (only != null && !thing.transform.IsChildOf(only)) { _hopWhy = $"{thing.name} comes first"; return null; }
                }
                else if (r.point.y - ground < 0.3f || r.point.y - at.y > HopMost) break;      // (the end of it, or more of it that is too high)
                if (s - edge > 0.45f && first < 0) break;      // (she lands near its edge, not a stride across it)
                if (HopStands(new Vector3(p.x, r.point.y, p.z), dir)) { if (first < 0) { first = s; top = r.point.y; } last = s; if (s - first > 0.5f) break; }
                else if (first >= 0) break;
            }
            if (first < 0) { if (edge >= 0) _hopWhy = $"{thing.name} at {edge:0.00}: no room to stand near its edge" + (_hopTrace ? " (" + _hopStandWhy + ")" : ""); return null; }
            var on = at + dir * ((first + last) * 0.5f); if (HopUnder(new Vector3(on.x, top + 0.3f, on.z), 0.5f, out var onto)) { top = onto.point.y; thing = onto.collider; } on.y = top;
            // (how high it is: over the ground she takes off from)
            var start = at + dir * Mathf.Max(0, edge - 0.45f); start.y = edge > 0.45f && HopUnder(new Vector3(start.x, at.y + 0.6f, start.z), 1.3f, out var off) && off.point.y - at.y < 0.3f ? off.point.y : at.y; ground = start.y;
            float high = top - ground; if (high > HopMost - 0.12f) { _hopWhy = $"{thing.name} at {edge:0.00} high {high:0.00}"; return null; }      // (to land on a top her feet have to come down onto it: a hand's width lower than what she can just clear)
            if (high < 0.25f) { _hopWhy = $"{thing.name} at {edge:0.00} is a step up, not a jump"; return null; }
            if (!HopRoom(new Vector3(start.x, top + 0.05f, start.z), 1.45f)) { _hopWhy = $"{thing.name} at {edge:0.00}: no room above: " + _hopIn[0]?.name; return null; }      // (head room to go up in)
            return new Hop { from = start, to = on, high = high, onto = true, name = HopName(thing), thing = thing };
        }
        /// <summary>Is there enough of a top here to stand on (her feet a little apart, all at one height), and room for her above it?</summary>
        static bool _hopTrace; static string _hopStandWhy;
        static bool HopStands(Vector3 on, Vector3 dir)
        {
            var side = new Vector3(dir.z, 0, -dir.x);
            for (int k = 0; k < 4; k++)
            {
                var o = (k < 2 ? dir : side) * (k % 2 == 0 ? 0.16f : -0.16f);
                if (!HopUnder(on + o + Vector3.up * 0.3f, 0.4f, out var r) || Mathf.Abs(r.point.y - on.y) > 0.1f)      // (a top a good foot wide each way: a wall, a seat, a table; not the bar of a railing)
                { if (_hopTrace) _hopStandWhy = r.collider == null ? $"nothing under her {(k < 2 ? k == 0 ? "front" : "back" : "side")} foot" : $"{r.collider.name} under her {(k < 2 ? k == 0 ? "front" : "back" : "side")} foot is {r.point.y - on.y:+0.00;-0.00} off"; return false; }
            }
            if (HopRoom(on + Vector3.up * 0.05f)) return true;
            if (_hopTrace) _hopStandWhy = "no room over it: " + _hopIn[0]?.name; return false;
        }
        /// <summary>A thing named to her that she is not standing at a good side of: the spot that is nearest by her map from
        /// which it can be jumped onto (or over), and that jump. Null if there is none; "any" then says whether it could be
        /// done from some spot she has no way to.</summary>
        Hop HopAt(Target t, bool onto, out bool any)
        {
            any = false; var own = HopOwn(t); if (own == null) return null;
            HopParts(t, own, out var root, out var mine, out var kin, out bool cushions); if (mine.Count == 0) return null;
            // where to try from: round each cushion of a sofa (each is a place to land), round the whole of anything else
            var seats = new List<Bounds>();
            if (cushions) { foreach (var c in mine) if (!c.name.Contains("_piping")) seats.Add(c.bounds); if (seats.Count == 0) foreach (var c in mine) seats.Add(c.bounds); }
            else { Bounds all = default; bool one = false; foreach (var c in mine) { if (!one) { all = c.bounds; one = true; } else all.Encapsulate(c.bounds); } seats.Add(all); }
            var me = _me.transform.position; var path = new NavMeshPath(); NavMeshHit a = default; bool mapped = _navBuilt && !InTown(me) && NavMesh.SamplePosition(me, out a, 2f, NavMesh.AllAreas);
            Hop best = null; float least = float.MaxValue;
            _hopTrace = _probing; Dictionary<string, int> tally = _probing ? new Dictionary<string, int>() : null; void Count(string why) { if (tally != null) { tally.TryGetValue(why, out int n); tally[why] = n + 1; } }
            foreach (var b in seats.OrderBy(q => Flat(q.center - me).sqrMagnitude).Take(12))
                for (int k = 0; k < 16; k++)
                    foreach (float off in HopOffs)
                    {
                        var u = Quaternion.Euler(0, k * 22.5f, 0) * Vector3.forward; float half = Mathf.Abs(u.x) * b.extents.x + Mathf.Abs(u.z) * b.extents.z; var o = b.center + u * (half + off);
                        if (!HopUnder(new Vector3(o.x, b.max.y + 0.5f, o.z), b.size.y + 2.4f, out var g)) { Count("no ground"); continue; }
                        if (g.collider.transform.IsChildOf(root) && g.point.y > b.min.y - 0.1f) { Count("the spot is on the thing itself"); continue; }      // (not standing on the thing itself, or on the seat beside it; the rug under it is floor)
                        var stand = g.point; if (mapped) { if (!NavMesh.SamplePosition(stand, out var z, 0.3f, NavMesh.AllAreas)) { Count("the spot is not on her map"); continue; } stand = new Vector3(z.position.x, g.point.y, z.position.z); }
                        if (!HopRoom(stand + Vector3.up * 0.06f)) { Count("no room to stand at the spot"); continue; }
                        var h = onto ? HopOnto(stand, -u, half + off + 0.4f, root) : HopFrom(stand, -u, off + 0.6f, false);
                        if (h == null) { Count("no jump: " + System.Text.RegularExpressions.Regex.Replace(_hopWhy ?? "", @"[\d.]+", "#")); continue; }
                        if (!kin.Contains(h.thing)) { Count("would land on its " + h.thing.name); continue; }      // (the coffee table in front of the sofa is not the sofa)
                        any = true; float len = Flat(stand - me).magnitude;
                        if (len > 0.5f)
                        {
                            if (!mapped) { if (len > 8f) { Count("too far, with no map"); continue; } }      // (out in the town there is no map of the floor: only what is close by)
                            else { if (!NavMesh.CalculatePath(a.position, stand, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) { Count("no way to the spot"); continue; } len = 0; for (int i = 1; i < path.corners.Length; i++) len += Vector3.Distance(path.corners[i - 1], path.corners[i]); }
                        }
                        len += Flat(h.to - h.from).magnitude * 2f;      // (of two sides about as near, the one with the shorter jump)
                        if (!mine.Contains(h.thing)) { len += 1000f; Count("could land on its " + h.thing.name); } else Count("could land on it");      // (a seat before its arm or its back)
                        if (len < least) { least = len; best = h; }
                    }
            if (tally != null) Debug.Log($"[TownAi] spots tried to jump {(onto ? "onto" : "over")} the {t.name} ({root.name}: {mine.Count} to land on{(cushions ? ", cushions" : "")}, {kin.Count} parts of it): " + string.Join("; ", tally.OrderByDescending(q => q.Value).Take(24).Select(q => q.Value + " " + q.Key)));
            _hopTrace = false; if (best != null) best.name = t.name;
            return best;
        }
        static Transform HopOwn(Target t) => t.transform != null ? t.transform : t.col != null ? t.col.transform : null;
        static readonly float[] HopOffs = { 0.5f, 0.8f, 1.3f };      // how far from its side she might stand (the nearest: between a sofa and its coffee table)
        /// <summary>Which parts of a named thing she is to land on (mine) and which else are part of it (kin: its arms, its back).
        /// A piece of the house's own furniture is a group under one parent: the sofa's frame, its cushions and backs, and with
        /// them the rug under it, the coffee table in front of it and what lies on them. "The sofa" is whatever in the group is
        /// named after the same thing as the piece asked for (Sofa_U, Sofa_Seat_3, Sofa_Back_1), and what she lands on is its
        /// seats, every cushion of them, whether she was told of the one cushion she sits on ("sofa") or of the piece itself
        /// ("corner sofa"). The bar counter has no seats of its own (the stools at it are stools), so that is the counter top.</summary>
        void HopParts(Target t, Transform own, out Transform root, out HashSet<Collider> mine, out HashSet<Collider> kin, out bool cushions)
        {
            mine = new HashSet<Collider>(); kin = new HashSet<Collider>(); cushions = false;
            root = t.placed != null ? t.placed.transform : own.parent != null && own.parent.name.StartsWith("Furn_", System.StringComparison.Ordinal) ? own.parent : own;
            var solid = root.GetComponentsInChildren<Collider>().Where(HopSolid).ToList(); if (solid.Count == 0) return;
            string word = null; Transform anchor = null;
            if (t.placed == null) { if (root != own) word = HopWord(own.name); }
            else
            {
                // the piece a group has its name from: "Sofa U" is the Sofa_U in it, "F:Balcony_Bench" the Balcony_Bench
                string byLabel = (t.placed.label ?? "").Replace(' ', '_'), byKey = t.placed.key != null && t.placed.key.Length > 2 ? t.placed.key.Substring(2) : "";
                foreach (var c in solid) if (string.Equals(c.name, byLabel, System.StringComparison.OrdinalIgnoreCase) || c.name == byKey) { anchor = c.transform; break; }
                if (anchor != null) word = HopWord(anchor.name);
                else { var words = solid.Where(c => HouseSeat(HopWhole(c.name), out _)).Select(c => HopWord(c.name)).Distinct().ToList(); if (words.Count == 1) word = words[0]; }      // (a copy of a piece, under another name: the one kind of seat in it)
            }
            if (word == null) { foreach (var c in solid) { mine.Add(c); kin.Add(c); } return; }      // (one thing, all of it)
            foreach (var c in solid) if (HopWord(c.name) == word) kin.Add(c);
            if (t.placed == null)
            {
                bool many = false; HouseSeat(own.name, out many); string stem = HopStem(own.name);
                foreach (var c in kin) if (c.transform == own || c.transform.IsChildOf(own) || HopWhole(c.name) == own.name || many && HopStem(HopWhole(c.name)) == stem) mine.Add(c);
                cushions = mine.Count > 0;
            }
            else
            {
                foreach (var c in kin) if (HouseSeat(HopWhole(c.name), out _)) mine.Add(c);
                cushions = mine.Count > 0;
                if (mine.Count == 0 && anchor != null) foreach (var c in kin) if (c.transform == anchor || c.transform.IsChildOf(anchor)) mine.Add(c);
            }
            if (mine.Count == 0) foreach (var c in kin) mine.Add(c);
            if (mine.Count == 0) foreach (var c in solid) { mine.Add(c); kin.Add(c); }
        }
        /// <summary>The cord along a cushion's seams is a part of its own ("Sofa_Seat_3_piping_0"): the cushion it is on.</summary>
        static string HopWhole(string n) { int i = n.IndexOf("_piping", System.StringComparison.Ordinal); return i < 0 ? n : n.Substring(0, i); }
        /// <summary>What a part is named after: "Sofa_Seat_3" is part of the "Sofa", "DeskChair" is its own thing, not part of the "Desk".</summary>
        static string HopWord(string n) { int i = n.IndexOfAny(new[] { '_', '.', ' ' }); return i <= 0 ? n : n.Substring(0, i); }
        /// <summary>A name without the number on its end: "Sofa_Seat_3" is one of the "Sofa_Seat"s.</summary>
        static string HopStem(string n) { int i = n.Length; while (i > 0 && (char.IsDigit(n[i - 1]) || n[i - 1] == '_' || n[i - 1] == '.')) i--; return n.Substring(0, i); }
        static string HopName(Collider c)
        {
            var p = c.GetComponentInParent<Placed>(); if (p != null && !string.IsNullOrEmpty(p.label)) return p.label.ToLowerInvariant();
            for (var t = c.transform; t != null && t.parent != null; t = t.parent)
            {
                var words = System.Text.RegularExpressions.Regex.Replace(t.name, @"(?<=[a-z])(?=[A-Z])", " ").ToLowerInvariant().Replace("(clone)", "").Split(' ', '_', ':', '-').Where(w => w.Length > 2 && !w.Any(char.IsDigit) && w != "city" && w != "col" && w != "far" && w != "mesh" && w != "furn" && w != "default" && w != "group" && w != "street" && w != "collider").ToArray();
                if (words.Length > 0) return string.Join(" ", words).Replace("balcony", "terrace");
            }
            return "low wall";
        }

        // ------------------------------------------------------------------ what she knows of it

        readonly List<Hop> _hopsNear = new List<Hop>(); float _hopsAt = -9; Vector3 _hopsFrom;
        List<Hop> HopsNear()
        {
            var me = _me.transform.position; if (Time.time - _hopsAt < 1f && (me - _hopsFrom).sqrMagnitude < 0.1f) return _hopsNear;
            _hopsAt = Time.time; _hopsFrom = me; _hopsNear.Clear(); if (_me.Seated || _me.OnRide || _me.Aboard != null || InWater) return _hopsNear;
            for (int k = 0; k < 24; k++)
                foreach (bool onto in new[] { false, true })
                { var h = HopFrom(me, Quaternion.Euler(0, k * 15, 0) * Vector3.forward, 4f, onto); if (h == null) continue; h.name = HopKnown(h); int i = _hopsNear.FindIndex(o => o.onto == onto && o.name == h.name); if (i < 0) _hopsNear.Add(h); else if ((h.to - me).sqrMagnitude < (_hopsNear[i].to - me).sqrMagnitude) _hopsNear[i] = h; }
            return _hopsNear;
        }
        /// <summary>What she already calls the thing a jump is over or onto (the seat she could sit on, the table she knows), else a name made from the thing's own.</summary>
        string HopKnown(Hop h)
        {
            var t = HopTarget(h.thing); return t != null ? t.name.ToLowerInvariant() : h.name;
        }
        /// <summary>The thing she has a name for that this is, or is a part of.</summary>
        Target HopTarget(Collider c)
        {
            foreach (var t in _named.Values) if (t.kind != "person" && t.kind != "room" && t.kind != "place" && (t.col == c || t.transform != null && c.transform.IsChildOf(t.transform))) return t;
            return null;
        }
        /// <summary>" You could jump over: terrace railing; onto: bench." or nothing.</summary>
        string HopWords()
        {
            if (!Ride.Outside(_me.transform.position)) return "";
            string L(bool onto) => string.Join(", ", HopsNear().Where(h => h.onto == onto).OrderBy(h => (h.to - _me.transform.position).sqrMagnitude).Take(3).Select(h => h.name)); string over = L(false), on = L(true);
            return over.Length + on.Length == 0 ? "" : " Low enough to jump" + (over.Length > 0 ? " (or dive) over: " + over : "") + (on.Length > 0 ? (over.Length > 0 ? ";" : "") + " onto: " + on : "") + ".";
        }

        Hop _hopLast;      // (the last jump she set about: the silent test reads where it began)
        async Task<string> DoJump(JObject a)
        {
            if (_me.Seated) { _me.StandUp(); await Wait(0.5f); } if (_me.OnRide) StopRiding(); if (_me.Aboard != null || InWater || _me.Down) return "you can't just now";
            string how = ((string)a["how"] ?? "").ToLowerInvariant(), thing = ((string)a["thing"] ?? "").Trim().ToLowerInvariant(); bool dive = how.Contains("dive"), onto = !dive && how.Contains("on");
            if (thing.Length == 0 && !dive && !onto && !how.Contains("over")) { _me.JumpNow(0.25f); await Wait(1.1f); return "you jumped on the spot"; }
            Hop Pick()
            {
                var l = HopsNear().Where(h => h.onto == onto).OrderBy(h => (h.to - _me.transform.position).sqrMagnitude).ToList(); if (thing.Length == 0) return l.FirstOrDefault();
                var w = thing.Split(' ').Where(x => x.Length > 2 && x != "the").ToArray(); return l.FirstOrDefault(h => thing.Contains(h.name) || h.name.Contains(thing)) ?? l.FirstOrDefault(h => w.Any(h.name.Contains));
            }
            var hop = Pick();
            if (thing.Length > 0)
            {
                // A thing she has a name for is looked at as a whole, from every side she can get to. Nothing near to jump: that is
                // how one is found at all. Something near to jump onto: if that is a part of it she was not asked for (the sofa's
                // arm beside her, where its seats are a step further round), the whole is looked at too, and its seats come first.
                Target t = null; HashSet<Collider> seats = null;
                if (hop == null) { t = Find(thing); if (t == null || t.kind == "person") return $"there is nothing like that here low enough to jump {(onto ? "onto" : "over")}"; }
                else if (onto) { t = HopTarget(hop.thing); var own = t != null ? HopOwn(t) : null; if (own != null) { HopParts(t, own, out _, out seats, out _, out _); if (seats.Contains(hop.thing)) t = null; } else t = null; }
                if (t != null)
                {
                    var at = HopAt(t, onto, out bool any);
                    if (_probing) Debug.Log($"[TownAi] to jump {(onto ? "onto" : "over")} \"{thing}\": found {t.name} ({t.kind}) at {t.point}; she is at {_me.transform.position}{(hop != null ? $", beside its {hop.thing.name}" : "")}; {(at != null ? $"from {at.from} to {at.to} ({at.thing.name}), {at.high:0.00} m up" : any ? "it could be done, but from no spot she has a way to" : "no spot beside it to do it from (" + _hopWhy + ")")}");
                    if (at == null && hop == null) return any ? $"you can't get to a side of the {t.name} that you could jump {(onto ? "onto" : "over")} it from: there is no way there from where you are" : $"the {t.name} is not something you could jump {(onto ? "onto: too high, too narrow, or no room to stand on it" : "over: too high, too wide, or nowhere to land")}";
                    if (at != null && (hop == null || seats == null || seats.Contains(at.thing)))      // (at its arm already, and no seat to be had: the arm she is at)
                    {
                        hop = at;
                        if (Flat(hop.from - _me.transform.position).magnitude > 0.6f) { var went = await WalkTo(new Target { name = t.name, kind = "thing", point = hop.from }, 0.3f); if (!went.StartsWith("you are")) return went; }
                    }
                }
            }
            if (hop == null) return $"there is nothing here you could jump {(onto ? "onto: too high, too narrow, or no room" : "over: too high, too wide, or nowhere to land")}";
            _hopLast = hop; bool ok = await Leap(hop, dive);
            return ok && _hopFell ? $"you dived over the {hop.name}, came down wrong and landed in a heap on the other side, and got up again" : ok ? onto ? $"you jumped up onto the {hop.name} and are standing on it" : $"you {(dive ? "dived over" : "jumped over")} the {hop.name} and landed on your feet" : $"you tried to jump {(onto ? "onto" : "over")} the {hop.name} and didn't make it{(_hopFell ? ": you fell in a heap this side of it, and got up again" : "")}";
        }
        async Task<bool> Leap(Hop h, bool dive)
        {
            _hop = h; _hopDive = dive; _hopStep = 0; _hopTries = 0; _hopAt = Time.time; _hopDone = null; _hopFell = false; _hopRun = h.from;
            if (dive) for (float back = 1.2f; back > 0.2f; back -= 0.2f) { var p = h.from - Flat(h.to - h.from).normalized * back; if (HopRoom(p + Vector3.up * 0.06f) && HopRay(p + Vector3.up * 0.4f, Vector3.down, 0.6f, out _)) { _hopRun = p; break; } }      // (a run at it)
            if (_probing) Debug.Log($"[TownAi] leap ({(dive ? "dive" : "jump")}) {(h.onto ? "onto" : "over")} the {h.name}: from {h.from} to {h.to}, the run at it from {_hopRun}; she is at {_me.transform.position}");
            float b = Time.time;
            while (_hop == h && Time.time - b < 20f) await Task.Yield();
            if (_hop == h) { _hop = null; _me.aiMove = Vector3.zero; } return _hopDone == true;
        }

        // ------------------------------------------------------------------ doing it

        Hop _hop; bool _hopDive, _hopFell; Vector3 _hopRun; bool? _hopDone; int _hopStep, _hopTries; float _hopAt, _traceAt;
        /// <summary>In the middle of a jump over something: true while it is being done.</summary>
        bool HopSteer()
        {
            var h = _hop; if (h == null) return false; var pos = _me.transform.position; var dir = Flat(h.to - h.from).normalized; float age = Time.time - _hopAt; _stuckFor = 0; _lastPos = pos;
            void End(bool ok) { _hop = null; _hopDone = ok; _me.aiMove = Vector3.zero; }
            if (_me.Seated || _me.Aboard != null || InWater) { End(false); return false; }
            void Turn(Vector3 to, float v) { float want = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg; _yaw = Mathf.MoveTowardsAngle(_yaw, want, 360f * Time.deltaTime); _me.aiMove = new Vector3(0, 0, Mathf.Abs(Mathf.DeltaAngle(_yaw, want)) < 25f ? v : 0); }
            if (_hopStep == 0)      // up to it
            {
                if (_me.Down || _me.GettingUp) { _hopAt = Time.time; _me.aiMove = Vector3.zero; return true; }
                var to = Flat((_hopDive ? _hopRun : h.from) - pos); if (to.magnitude > 0.18f && age < 6f) { Turn(to, Mathf.Clamp(to.magnitude * 3f, 0.5f, _me.walkSpeed)); return true; }
                Turn(dir, 0); if (Mathf.Abs(Mathf.DeltaAngle(_yaw, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg)) > 4f || _me.Airborne) return true;
                if (_hopDive && (_hopRun - h.from).sqrMagnitude > 0.01f) { if (_probing) Debug.Log($"[TownAi]   running at it from {pos}, facing {_yaw:0}, after {age:0.0} s"); _hopStep = 2; _hopAt = Time.time; return true; }
                _me.SetLook(_yaw, _pitch); if (_hopDive) _me.DiveNow(); else _me.JumpNow(0.28f); _hopStep = 1; _hopAt = Time.time; return true;
            }
            if (_hopStep == 2) { _yaw = Mathf.MoveTowardsAngle(_yaw, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, 360f * Time.deltaTime); _me.aiMove = new Vector3(0, 0, 3.4f); if (Vector3.Dot(Flat(h.from - pos), dir) > 0 && age < 1.5f) return true; if (_probing) Debug.Log($"[TownAi]   dives at {pos}, facing {_yaw:0} (her body {_me.Yaw:0}), after {age:0.0} s of running"); _me.DiveNow(); _hopStep = 1; _hopAt = Time.time; _traceAt = 0; return true; }
            if (_probing && Time.time > _traceAt) { _traceAt = Time.time + 0.15f; Debug.Log($"[TownAi]   {age:0.00} s: at {pos}, {(_me.Airborne ? "in the air" : "on something")}{(_me.Down ? ", down" : "")}{(_me.GettingUp ? ", getting up" : "")}"); }
            if (_me.Down) _hopFell = true;
            float left = Vector3.Dot(Flat(h.to - pos), dir); if (!_me.Down) { if (!_hopDive) Turn(dir, left > 0.05f ? Mathf.Min(2.8f, 1.2f + left * 2f) : 0); else _me.aiMove = new Vector3(0, 0, left > 0.05f ? 2.8f : 0); } else _me.aiMove = Vector3.zero;
            if (age < 0.35f || _me.Airborne) return age < 5f || Fail(); if (_hopDive) _yaw = _me.Yaw;
            if (_hopFell && (_me.Down || _me.GettingUp)) return age < 8f || Fail(); if (left < (_hopFell ? 0.6f : 0.35f) && Mathf.Abs(pos.y - h.to.y) < (h.onto ? 0.22f : 0.4f)) { End(true); return true; }
            if (age < 2.2f && pos.y > h.from.y + 0.25f) return true;      // (standing on top of it: on over)
            return Fail();
            bool Fail() { if (_probing) Debug.Log($"[TownAi] missed the {h.name}: at {pos}, from {h.from} to {h.to}, {left:0.00} to go, {age:0.0} s, last landing {_me.LastLanding}"); if (++_hopTries > 2) { End(false); return true; } _hopStep = 0; _hopAt = Time.time; return true; }
        }

        // ------------------------------------------------------------------ in her map

        readonly List<(NavMeshLinkInstance link, Hop hop)> _hopLinks = new List<(NavMeshLinkInstance, Hop)>(); Coroutine _hopFinding;
        void FindHops() { if (_hopFinding != null) StopCoroutine(_hopFinding); foreach (var l in _hopLinks) if (NavMesh.IsLinkValid(l.link)) NavMesh.RemoveLink(l.link); _hopLinks.Clear(); _hopFinding = StartCoroutine(FindHopsNow()); }
        IEnumerator FindHopsNow()
        {
            yield return new WaitForSeconds(2f);      // (the furniture is cut out of the map by then)
            var tri = NavMesh.CalculateTriangulation(); var v = tri.vertices; var ix = tri.indices; var sw = System.Diagnostics.Stopwatch.StartNew(); float ms = 0; int looked = 0;
            (Vector3Int, Vector3Int) Key(Vector3 a, Vector3 b) { var p = Vector3Int.RoundToInt(a * 50); var q = Vector3Int.RoundToInt(b * 50); return p.x != q.x ? p.x < q.x ? (p, q) : (q, p) : p.z < q.z ? (p, q) : (q, p); }
            var edges = new Dictionary<(Vector3Int, Vector3Int), int>(); for (int i = 0; i + 2 < ix.Length; i += 3) for (int e = 0; e < 3; e++) { var k = Key(v[ix[i + e]], v[ix[i + (e + 1) % 3]]); edges.TryGetValue(k, out int n); edges[k] = n + 1; }
            var done = new HashSet<(int, int, int, int)>();
            bool Broad(Vector3 p, int need) { int n = 0; for (int k = 0; k < 8; k++) if (!NavMesh.Raycast(p, p + Quaternion.Euler(0, k * 45, 0) * Vector3.forward * 1.5f, out _, NavMesh.AllAreas)) n++; return n >= need; }
            for (int i = 0; i + 2 < ix.Length; i += 3)
                for (int e = 0; e < 3; e++)
                {
                    Vector3 a = v[ix[i + e]], b = v[ix[i + (e + 1) % 3]], c = v[ix[i + (e + 2) % 3]]; if (edges[Key(a, b)] != 1) continue;
                    var along = Flat(b - a); float len = along.magnitude; if (len < 0.3f) continue; var out_ = new Vector3(along.z, 0, -along.x) / len; if (Vector3.Dot(out_, Flat(c - a)) > 0) out_ = -out_;
                    int parts = Mathf.Max(1, Mathf.RoundToInt(len / 2f));
                    for (int k = 0; k < parts; k++)
                    {
                        if (sw.Elapsed.TotalMilliseconds > 1.5) { ms += (float)sw.Elapsed.TotalMilliseconds; yield return null; sw.Restart(); }
                        var p = Vector3.Lerp(a, b, (k + 0.5f) / parts); var cell = (Mathf.FloorToInt(p.x / 1.5f), Mathf.FloorToInt(p.y / 1.5f), Mathf.FloorToInt(p.z / 1.5f), Mathf.RoundToInt(Mathf.Atan2(out_.x, out_.z) * 2 / Mathf.PI)); if (done.Contains(cell)) continue;
                        if (!Ride.Outside(p)) continue; looked++; bool roofed = Physics.Raycast(p + Vector3.up * 1.6f, Vector3.up, 20f, ~0, QueryTriggerInteraction.Ignore); if (!HopRay(p + Vector3.up * 0.4f, Vector3.down, 0.9f, out var g)) continue;
                        var h = HopFrom(g.point, out_, 0.9f, false); if (h == null || roofed && h.thing.GetComponentInParent<Placed>() != null || h.thing.GetComponentInParent<Placed>() is Placed pl && pl.catalogueId != null && !pl.IsHouseFurniture && h.high < 0.35f) continue;
                        if (!NavMesh.SamplePosition(h.to, out var z, 0.45f, NavMesh.AllAreas) || !NavMesh.SamplePosition(g.point, out var s, 0.3f, NavMesh.AllAreas)) continue;
                        if (!Broad(z.position, Mathf.Abs(z.position.y - s.position.y) < 0.4f ? 2 : 5)) continue;      // (not up onto a table)
                        var link = NavMesh.AddLink(new NavMeshLinkData { startPosition = s.position, endPosition = z.position, width = 0, costModifier = 12, bidirectional = false, area = 0, agentTypeID = 0 });
                        if (!NavMesh.IsLinkValid(link)) continue; done.Add(cell); h.from = s.position; h.to = z.position; _hopLinks.Add((link, h));
                    }
                }
            ms += (float)sw.Elapsed.TotalMilliseconds; _hopFinding = null;
            Debug.Log($"[AI] {_hopLinks.Count} places to jump over something, of {looked} looked at ({ms:0} ms, a little each frame): " + string.Join(", ", _hopLinks.GroupBy(l => l.hop.name).OrderByDescending(q => q.Count()).Take(12).Select(q => q.Key + " " + q.Count())));
        }

        Vector3[] _hopWay; readonly Dictionary<int, Hop> _hopAhead = new Dictionary<int, Hop>(); bool _hopGoing;
        /// <summary>Walking along: is the next stretch one that is jumped? Starts it, and carries on after it.</summary>
        bool HopWalk(Vector3 pos)
        {
            if (_hopWay != _corners) { _hopWay = _corners; _hopAhead.Clear(); _hopGoing = false; for (int i = 1; i < _corners.Length; i++) foreach (var l in _hopLinks) if ((l.hop.from - _corners[i - 1]).sqrMagnitude < 0.04f && (l.hop.to - _corners[i]).sqrMagnitude < 0.04f) { _hopAhead[i] = l.hop; break; } }
            if (_hopGoing) { _hopGoing = false; if (_hopDone == true) { _corner = Mathf.Min(_corner + 1, _corners.Length - 1); return false; } if (_probing) Debug.Log("[TownAi] gave up on it"); Finish("you tried to jump over something on the way to " + (_walkTarget != null ? _walkTarget.name : "it") + " and couldn't get over"); return true; }
            if (!_hopAhead.TryGetValue(_corner, out var h)) return false;
            if (_me.OnRide) { StopRiding(); return true; }
            _hopGoing = true; _hop = h; _hopDive = false; _hopStep = 0; _hopTries = 0; _hopAt = Time.time; _hopDone = null; _hopFell = false; if (_probing) Debug.Log($"[TownAi] jumping over: {h.name}, {h.high:0.00} m"); return HopSteer();
        }
        /// <summary>Held up by something low with room beyond it: over it.</summary>
        bool HopOut(Vector3 pos, Vector3 to)
        {
            var h = HopFrom(pos, to, 0.8f, false); if (h == null || !Ride.Outside(pos)) return false;
            _hop = h; _hopDive = false; _hopStep = 0; _hopTries = 1; _hopAt = Time.time; _hopDone = null; _hopFell = false; if (_probing) Debug.Log($"[TownAi] in the way, jumping over: {h.name}, {h.high:0.00} m"); return true;
        }
    }
}
