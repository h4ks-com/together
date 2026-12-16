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
            if (onto)
            {
                var on = at + dir * (d + 0.3f); if (!HopRay(new Vector3(on.x, top + 0.6f, on.z), Vector3.down, 1f, out var r) || r.normal.y < 0.8f || top - r.point.y > 0.35f) return null;
                on.y = r.point.y; return HopRoom(on + Vector3.up * 0.05f) ? new Hop { from = start, to = on, high = on.y - at.y, onto = true, name = name, thing = hit.collider } : null;
            }
            for (float s = d + 0.1f; s < d + 1.25f; s += 0.1f)
            {
                var p = at + dir * s; if (!HopRoom(new Vector3(p.x, top + 0.05f, p.z), 1.45f)) { _hopWhy += $" no room across at {s:0.0}: " + _hopIn[0]?.name; return null; }
                if (!HopRay(new Vector3(p.x, top + 0.5f, p.z), Vector3.down, 2.6f, out var r) || r.point.y > top - 0.25f) { if (r.collider != null && r.point.y > at.y + HopMost) return null; continue; }
                var to = at + dir * (s + 0.4f); if (!HopRay(new Vector3(to.x, top + 0.5f, to.z), Vector3.down, 2.6f, out r) || r.normal.y < 0.7f || r.point.y > top - 0.25f || r.point.y < at.y - 1.4f) { _hopWhy += " nowhere to land"; return null; }
                to.y = r.point.y; return HopRoom(to + Vector3.up * 0.08f) ? new Hop { from = start, to = to, high = high, name = name, thing = hit.collider } : null;
            }
            return null;
        }
        static string HopName(Collider c)
        {
            var p = c.GetComponentInParent<Placed>(); if (p != null && !string.IsNullOrEmpty(p.label)) return p.label.ToLowerInvariant();
            for (var t = c.transform; t != null && t.parent != null; t = t.parent)
            {
                var words = t.name.ToLowerInvariant().Replace("(clone)", "").Split(' ', '_', ':', '-').Where(w => w.Length > 2 && !w.Any(char.IsDigit) && w != "city" && w != "col" && w != "far" && w != "mesh" && w != "furn" && w != "default" && w != "group" && w != "street" && w != "collider").ToArray();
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
                { var h = HopFrom(me, Quaternion.Euler(0, k * 15, 0) * Vector3.forward, 4f, onto); if (h == null) continue; int i = _hopsNear.FindIndex(o => o.onto == onto && o.name == h.name); if (i < 0) _hopsNear.Add(h); else if ((h.to - me).sqrMagnitude < (_hopsNear[i].to - me).sqrMagnitude) _hopsNear[i] = h; }
            return _hopsNear;
        }
        /// <summary>" You could jump over: terrace railing; onto: bench." or nothing.</summary>
        string HopWords()
        {
            if (!Ride.Outside(_me.transform.position)) return "";
            string L(bool onto) => string.Join(", ", HopsNear().Where(h => h.onto == onto).OrderBy(h => (h.to - _me.transform.position).sqrMagnitude).Take(3).Select(h => h.name)); string over = L(false), on = L(true);
            return over.Length + on.Length == 0 ? "" : " Low enough to jump" + (over.Length > 0 ? " (or dive) over: " + over : "") + (on.Length > 0 ? (over.Length > 0 ? ";" : "") + " onto: " + on : "") + ".";
        }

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
            if (hop == null && thing.Length > 0)
            {
                var t = Find(thing); if (t == null || t.kind == "person") return $"there is nothing like that here low enough to jump {(onto ? "onto" : "over")}";
                var went = await WalkTo(t, 1f); if (!went.StartsWith("you are")) return went; _hopsAt = -9; hop = Pick();
                if (hop == null) { var d = Flat(t.point - _me.transform.position); hop = HopFrom(_me.transform.position, d, 2.5f, onto); }
            }
            if (hop == null) return $"there is nothing here you could jump {(onto ? "onto: too high, too narrow, or no room" : "over: too high, too wide, or nowhere to land")}";
            bool ok = await Leap(hop, dive);
            return ok && _hopFell ? $"you dived over the {hop.name}, came down wrong and landed in a heap on the other side, and got up again" : ok ? onto ? $"you jumped up onto the {hop.name} and are standing on it" : $"you {(dive ? "dived over" : "jumped over")} the {hop.name} and landed on your feet" : $"you tried to jump {(onto ? "onto" : "over")} the {hop.name} and didn't make it{(_hopFell ? ": you fell in a heap this side of it, and got up again" : "")}";
        }
        async Task<bool> Leap(Hop h, bool dive)
        {
            _hop = h; _hopDive = dive; _hopStep = 0; _hopTries = 0; _hopAt = Time.time; _hopDone = null; _hopFell = false; _hopRun = h.from;
            if (dive) for (float back = 1.2f; back > 0.2f; back -= 0.2f) { var p = h.from - Flat(h.to - h.from).normalized * back; if (HopRoom(p + Vector3.up * 0.06f) && HopRay(p + Vector3.up * 0.4f, Vector3.down, 0.6f, out _)) { _hopRun = p; break; } }      // (a run at it)
            float b = Time.time;
            while (_hop == h && Time.time - b < 20f) await Task.Yield();
            if (_hop == h) { _hop = null; _me.aiMove = Vector3.zero; } return _hopDone == true;
        }

        // ------------------------------------------------------------------ doing it

        Hop _hop; bool _hopDive, _hopFell; Vector3 _hopRun; bool? _hopDone; int _hopStep, _hopTries; float _hopAt;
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
                if (_hopDive && (_hopRun - h.from).sqrMagnitude > 0.01f) { _hopStep = 2; _hopAt = Time.time; return true; }
                _me.SetLook(_yaw, _pitch); if (_hopDive) _me.DiveNow(); else _me.JumpNow(0.28f); _hopStep = 1; _hopAt = Time.time; return true;
            }
            if (_hopStep == 2) { _me.aiMove = new Vector3(0, 0, 3.4f); if (Vector3.Dot(Flat(h.from - pos), dir) > 0 && age < 1.5f) return true; _me.DiveNow(); _hopStep = 1; _hopAt = Time.time; return true; }
            if (_me.Down) _hopFell = true;
            float left = Vector3.Dot(Flat(h.to - pos), dir); if (!_me.Down) { if (!_hopDive) Turn(dir, left > 0.05f ? Mathf.Min(2.8f, 1.2f + left * 2f) : 0); else _me.aiMove = new Vector3(0, 0, left > 0.05f ? 2.8f : 0); } else _me.aiMove = Vector3.zero;
            if (age < 0.35f || _me.Airborne) return age < 5f || Fail(); if (_hopDive) _yaw = _me.Yaw;
            if (_hopFell && (_me.Down || _me.GettingUp)) return age < 8f || Fail(); if (left < (_hopFell ? 0.6f : 0.35f) && Mathf.Abs(pos.y - h.to.y) < 0.4f) { End(true); return true; }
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
