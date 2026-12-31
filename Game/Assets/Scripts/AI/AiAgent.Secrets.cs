using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.World;
using UnityEngine;
using UnityEngine.AI;

namespace Together.AI
{
    /// <summary>
    /// The house's secret doors are secrets from her too, until she is shown. The first time she sees one open (or
    /// sees someone step through a wall that isn't there) she learns it: where it is, how it opens and what is behind
    /// it. From then on it is a doorway on her map, she opens it herself when her way goes through it, and she
    /// remembers it on her next visit. Until then a shut secret door is a wall to her.
    /// </summary>
    public partial class AiAgent
    {
        class Through { public PlanDoc.Opening o; public NavMeshObstacle wall; public string key; public readonly Dictionary<Transform, float> side = new Dictionary<Transform, float>(); }
        /// <summary>A ladder: under a hatch she has to know of (key), or in the open in a house of the towns (home: its building; no secret at all).</summary>
        class Rungs { public Ladder ladder; public string key, home; public NavMeshLinkInstance link; public bool linked; }

        readonly Dictionary<Door, int> _secretWas = new Dictionary<Door, int>();
        readonly List<Through> _throughs = new List<Through>();
        readonly List<Rungs> _rungs = new List<Rungs>();
        GameObject _throughRoot;
        float _secretsAt, _ladderTried;
        static readonly bool TestRun = Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-autotest") >= 0;

        JArray SecretsKnown => (JArray)(_memory["secrets"] ?? (_memory["secrets"] = new JArray()));

        /// <summary>The plan's name for the secret door this leaf (or hatch lid) belongs to, or null.</summary>
        static string SecretId(Door d)
        {
            if (d == null || !d.secret) return null;
            string n = d.name;
            if (!n.StartsWith("Secret_", StringComparison.Ordinal)) return null;
            int end = n.EndsWith("_Leaf", StringComparison.Ordinal) ? n.Length - 5 : n.EndsWith("_Lid", StringComparison.Ordinal) ? n.Length - 4 : -1;
            return end > 7 ? n.Substring(7, end - 7) : null;
        }

        /// <summary>What she remembers a secret by: which one, what kind and where (so another house's doors are not mistaken for it).</summary>
        static string SecretKey(string id)
        {
            var doc = HouseBuilder.Doc;
            if (doc == null || id == null) return null;
            var o = doc.openings.FirstOrDefault(x => x.id == id);
            if (o != null) return FormattableString.Invariant($"{o.id}:{o.kind}:{o.storey}:{o.pos:0.0}:{o.at:0.0}");
            var h = doc.hatches.FirstOrDefault(x => x.id == id);
            return h != null ? FormattableString.Invariant($"{h.id}:hatch:{h.storey}:{h.x:0.0}:{h.y:0.0}") : null;
        }

        bool KnowsKey(string key) => key != null && SecretsKnown.Any(t => (string)t == key);

        /// <summary>An ordinary door, or a secret one she has been shown.</summary>
        bool KnowsSecret(Door d) => d != null && (!d.secret || KnowsKey(SecretKey(SecretId(d))));

        static List<string> EitherSide(PlanDoc d, PlanDoc.Opening o)
        {
            var names = new List<string>();
            foreach (var r in d.RoomsOn(o.storey))
                foreach (char side in o.axis == 'x' ? "EW" : "NS")
                {
                    if (Mathf.Abs(r.Side(side) - o.pos) > 0.02f) continue;
                    var (a, b) = r.Span(side);
                    if (o.at > a && o.at < b && !names.Contains(r.name)) names.Add(r.name);
                }
            return names;
        }

        /// <summary>One secret in words: what it is, where, how it opens.</summary>
        static string SecretWords(string id)
        {
            var doc = HouseBuilder.Doc;
            if (doc == null || id == null) return null;
            var h = doc.hatches.FirstOrDefault(x => x.id == id);
            if (h != null)
            {
                int at = doc.IndexOf(h.storey);
                var up = doc.RoomAt(h.storey, h.x, h.y);
                var down = at > 0 ? doc.RoomAt(doc.storeys[at - 1].id, h.x, h.y) : null;
                return $"a hatch in the floor of the {(up != null ? up.name : "room above")}: lifting the brass ring in the boards slides it open, and a ladder goes down to the {(down != null ? down.name : "room below")}";
            }
            var o = doc.openings.FirstOrDefault(x => x.id == id);
            if (o == null) return null;
            var n = EitherSide(doc, o);
            string where = n.Count >= 2 ? $"between the {n[0]} and the {n[1]}" : n.Count == 1 ? $"in the {n[0]}" : "in a wall";
            switch (o.kind)
            {
                case "bookcase": return $"the bookcase {where} is a door: pulling its one red book swings it open";
                case "mirror": return $"the tall mirror {where} is a door: pressing the bottom corner of its frame swings it open";
                case "panel": return $"a piece of the wall {where} is a hidden door: pressing its top corner swings it open";
                case "walkthrough": return $"a piece of the wall {where} isn't really there: it looks like wall, and you can walk straight through it";
            }
            return null;
        }

        void LearnSecret(string id, string how)
        {
            string key = SecretKey(id), words = SecretWords(id);
            if (key == null || words == null || KnowsKey(key)) return;
            SecretsKnown.Add(key);
            if (!TestRun) SaveMemory();      // (a test's house is not hers to remember)
            Observe($"{how} You have found a secret of this house: {words}. You know it now, and can use it yourself. (It is a secret: whether you tell anyone is up to you.)", 2);
            foreach (var t in _throughs) if (t.key == key && t.wall != null) t.wall.enabled = false;
            LinkLadders();
            _doorsCheckedAt = 0;
            if (TestRun && !_secretTestOn && SecretsKnown.Count >= 2) { _secretTestOn = true; StartCoroutine(SecretTestWalk()); }
        }

        string NearestTo(Vector3 where, float within)
        {
            Target best = null;
            foreach (var p in People())
                if (p.transform != null && Vector3.Distance(p.transform.position, where) < within && (best == null || Vector3.Distance(p.transform.position, where) < Vector3.Distance(best.transform.position, where))) best = p;
            return best?.name;
        }

        /// <summary>A few times a second: did she just see a secret door standing open, or someone go through a wall?</summary>
        void SecretsTick()
        {
            if (Time.time < _secretsAt) return;
            _secretsAt = Time.time + 0.25f;
            if (!_arrived || _asleep || !HouseBuilder.Yours) { _secretWas.Clear(); return; }
            foreach (var d in Door.All)
            {
                if (d == null || !d.secret) continue;
                bool had = _secretWas.TryGetValue(d, out int was);
                _secretWas[d] = d.State;
                if (d.State == 0 && !(had && was != 0)) continue;      // shut, and it didn't just shut in front of her
                string id = SecretId(d);
                if (id == null || KnowsKey(SecretKey(id))) continue;
                var c = d.GetComponent<Collider>();
                var at = c != null ? c.bounds.center : d.transform.position;
                if (!CanSee(at, d.transform) && !(TestRun && Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-seeall") >= 0)) continue;
                string who = NearestTo(at, 3f);
                bool opened = had && was == 0 && d.State != 0;
                LearnSecret(id, opened ? (who != null ? $"You just saw {who} open a hidden door." : "You just saw a hidden door swing open.") : d.State != 0 ? "You can see a hidden door standing open." : (who != null ? $"You just saw {who} shut a hidden door." : "You just saw a hidden door shut."));
            }
            if (_throughs.Count > 0)
            {
                var people = People();
                foreach (var t in _throughs)
                {
                    if (t.wall == null || !t.wall.enabled) continue;
                    var mid = t.wall.transform.position;
                    foreach (var p in people)
                    {
                        if (p.transform == null) continue;
                        var pp = PlanDoc.Plan(p.transform.position);
                        float along = t.o.axis == 'x' ? pp.y : pp.x, across = t.o.axis == 'x' ? pp.x : pp.y;
                        // seen to go through only when they cross from one side of the wall to the other within the
                        // opening (standing beside it, or walking along it, is not going through it)
                        float off = across - t.o.pos;
                        bool within = Mathf.Abs(along - t.o.at) <= t.o.w / 2 && Mathf.Abs(p.transform.position.y - mid.y) <= 1.6f && Mathf.Abs(off) < 1.2f;
                        bool had = t.side.TryGetValue(p.transform, out float before);
                        if (!within) { t.side.Remove(p.transform); continue; }
                        if (Mathf.Abs(off) > 0.12f) t.side[p.transform] = Mathf.Sign(off);
                        if (!had || Mathf.Abs(off) <= 0.12f || Mathf.Sign(off) == before) continue;
                        if (!InSight(p)) continue;
                        LearnSecret(t.o.id, $"You just saw {p.name} walk straight through a wall.");
                        break;
                    }
                }
            }
            if (_secretWas.Count > Door.All.Count + 8)
                foreach (var gone in _secretWas.Keys.Where(k => k == null).ToList()) _secretWas.Remove(gone);
        }

        /// <summary>Test (-tg-autotest): once shown a secret she goes through it, to the library and then to the top of the house.</summary>
        System.Collections.IEnumerator SecretTestWalk()
        {
            yield return new WaitForSeconds(7f);
            // (a test copy is held still by the test: let her feet go)
            Together.Net.NetGame.AutoWalkPaused = true;
            var cc = _me.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = true;
            StartCoroutine(ReachableRooms());
            var doc = HouseBuilder.Doc;
            if (doc == null) yield break;
            var goals = new List<string> { "Library" };      // then the room upstairs that only a bookcase leads into
            goals.AddRange(doc.rooms.Where(r => r.storey == doc.storeys[doc.storeys.Count - 1].id).Select(r => r.id));
            foreach (var g in goals)
            {
                int at = _rooms.FindIndex(r => r.name == g || r.id == g);
                if (at < 0) { Debug.Log($"[AI] secret test: no room {g}"); continue; }
                var r = _rooms[at];
                var walk = WalkTo(new Target { name = r.name, kind = "room", point = ToWorld((r.x0 + r.x1) / 2, (r.y0 + r.y1) / 2, r.z + 0.1f) }, 1.2f);
                while (!walk.IsCompleted) yield return null;
                Debug.Log($"[AI] secret test: walk to {g}: {walk.Result}; she is in {RoomStruct(_me.transform.position)?.id ?? "no room"}");
            }
        }
        bool _secretTestOn;

        /// <summary>After her map is drawn: a wall that isn't there is still a wall to her until she has seen someone go
        /// through it, and a hatch's ladder joins two floors once she knows the hatch.</summary>
        void SecretsRemap()
        {
            if (_throughRoot != null) Destroy(_throughRoot);
            _throughs.Clear();
            foreach (var r in _rungs) if (r.linked && r.home == null) NavMesh.RemoveLink(r.link);
            _rungs.RemoveAll(r => r.home == null);
            var doc = HouseBuilder.Doc;
            if (!HouseBuilder.Yours || doc == null) return;
            _throughRoot = new GameObject("Walls she takes for walls");
            foreach (var o in doc.openings)
            {
                if (o.kind != "walkthrough") continue;
                var st = doc.StoreyOf(o.storey);
                if (st == null) continue;
                var go = new GameObject("Through_" + o.id);
                go.transform.SetParent(_throughRoot.transform, false);
                go.transform.position = o.axis == 'x' ? PlanDoc.World(o.pos, o.at, st.z + 1f) : PlanDoc.World(o.at, o.pos, st.z + 1f);
                var wall = go.AddComponent<NavMeshObstacle>();
                wall.shape = NavMeshObstacleShape.Box;
                wall.size = o.axis == 'x' ? new Vector3(0.6f, 2f, o.w + 0.5f) : new Vector3(o.w + 0.5f, 2f, 0.6f);
                wall.carving = true;
                string key = SecretKey(o.id);
                wall.enabled = !KnowsKey(key);
                _throughs.Add(new Through { o = o, wall = wall, key = key });
            }
            foreach (var l in FindObjectsByType<Ladder>(FindObjectsSortMode.None))
            {
                string id = SecretId(l.lid);
                if (id != null) _rungs.Add(new Rungs { ladder = l, key = SecretKey(id) });
            }
            LinkLadders();
        }

        void LinkLadders()
        {
            foreach (var r in _rungs)
            {
                if (r.linked || r.ladder == null || r.home == null && !KnowsKey(r.key)) continue;
                r.link = NavMesh.AddLink(new NavMeshLinkData { startPosition = r.ladder.bottom, endPosition = r.ladder.top, width = 0.3f, bidirectional = true, area = 0, agentTypeID = 0, costModifier = -1 });
                r.linked = NavMesh.IsLinkValid(r.link);
                if (r.home == null) Debug.Log($"[AI] the ladder under a hatch she knows is {(r.linked ? "on" : "not on")} her map");
            }
        }

        /// <summary>On her way: at the foot (or head) of a ladder she knows, with the way going up (or down) it, she
        /// opens the hatch and climbs. True while she is busy with it.</summary>
        bool ClimbLadder(Vector3 pos)
        {
            // on one already: her hands and feet do the rest; off it, on along her way from there
            if (_me.OnLadder != null) { _me.aiMove = Vector3.zero; _stuckFor = 0; _lastPos = pos; return true; }
            if (_rungs.Count == 0 || _corners == null || _corner >= _corners.Length) return false;
            var next = _corners[_corner];
            foreach (var r in _rungs)
            {
                if (!r.linked || r.ladder == null) continue;
                foreach (bool up in new[] { true, false })
                {
                    Vector3 from = up ? r.ladder.bottom : r.ladder.top, to = up ? r.ladder.top : r.ladder.bottom;
                    if (Vector3.Distance(Flat(pos), Flat(from)) > 0.5f || Mathf.Abs(pos.y - from.y) > 0.7f) continue;
                    if (Vector3.Distance(Flat(next), Flat(to)) > 0.5f || Mathf.Abs(next.y - to.y) > 0.7f) continue;
                    _me.aiMove = Vector3.zero;
                    var lid = r.ladder.lid;
                    if (lid != null && lid.State == 0)
                    {
                        if (Time.time - _ladderTried > 1.5f) { _ladderTried = Time.time; _net.RequestDoor(lid, 1); }
                        _stuckFor = 0;
                        return true;
                    }
                    if (Time.time - _ladderTried < 0.7f) return true;      // (the lid is still sliding)
                    _me.TakeLadder(r.ladder);
                    _corner = Mathf.Min(_corner + 1, _corners.Length - 1);
                    _lastPos = to; _stuckFor = 0;
                    Debug.Log($"[AI] climbed {(up ? "up" : "down")} a {(r.home == null ? "hatch " : "")}ladder");
                    return true;
                }
            }
            return false;
        }

        /// <summary>For what she knows of the house: the secrets she has been shown.</summary>
        string SecretsLine()
        {
            if (!HouseBuilder.Yours || HouseBuilder.Doc == null) return "";
            var doc = HouseBuilder.Doc;
            var said = new List<string>();
            foreach (var o in doc.openings) if (o.Secret && KnowsKey(SecretKey(o.id))) said.Add(SecretWords(o.id));
            foreach (var h in doc.hatches) if (KnowsKey(SecretKey(h.id))) said.Add(SecretWords(h.id));
            said.RemoveAll(s => s == null);
            return said.Count == 0 ? "" : "Secrets of the house you have been shown (you can use them): " + string.Join("; ", said) + ".\n";
        }
    }
}
