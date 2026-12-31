using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Net;
using Together.World;
using UnityEngine;

namespace Together.AI
{
    /// <summary>In the water: getting into a pool, swimming about in it, diving, and climbing out again.</summary>
    public partial class AiAgent
    {
        static IEnumerable<JObject> SwimTools() => new[]
        {
            Fn("swim", "Go for a swim: at home walk to the swimming pool, get in and swim; out in the town swim in the sea, the lagoon or a canal near you. Already in the water: swim some more, or dive.", ("how", "'get in' (swim a little, then float), 'lengths' (up and down), 'dive' (down to the bottom and up), 'jump in'")),
            Fn("get_out_of_water", "Climb out of the pool, or swim to the shore and get out."),
        };
        static readonly HashSet<string> SwimToolNames = new HashSet<string> { "swim", "get_out_of_water" };

        class Stroke { public Vector3 to; public bool dive, leap, climb; }
        Queue<Stroke> _strokes;      // where she is swimming to, one after another (null: not swimming anywhere)
        float _strokeFor;
        Pool _inPool;

        static Pool PoolOf(Vector3 at) => Pool.All.FirstOrDefault(p => p != null && p.spec != null && p.spec.Inside(p.Local(at)));

        async Task<string> DoSwim(string name, JObject a)
        {
            if (name == "get_out_of_water")
            {
                if (!_me.Swimming && !InWater) return "you aren't in the water";
                if (SeaTown.There && SeaTown.Holds(_me.transform.position)) return await WalkTo(new Target { name = "the beach", kind = "place", point = SeaBeach() }, 2.5f);
                return await OutOfWater() ? "you climbed out of the water, dripping" : "you couldn't find a way out of the water just then";
            }
            string how = ((string)a["how"] ?? "").ToLowerInvariant();
            var pool = PoolOf(_me.transform.position);
            if (pool == null && Isle != null && (how.Contains("sea") || how.Contains("lagoon") || how.Contains("canal") || AtSea || InTown(_me.transform.position))) return await SeaSwim(how);
            if (pool == null)
            {
                var me = _me.transform.position;
                pool = Pool.All.Where(p => p != null && p.spec != null && Mathf.Max(p.spec.shallow, p.spec.deep) > 0.9f).OrderBy(p => (p.transform.position - me).sqrMagnitude).FirstOrDefault();
                if (pool == null) return "there is no pool to swim in (one can be made in build mode, under Pools)";
                if (_me.OnRide) StopRiding();
                if (_me.Seated) _me.StandUp();
                bool leap = how.Contains("jump");
                var s = pool.spec; float end = leap ? 1f : 0f;
                var edge = pool.World(s.Along * (s.Reach(end) + (leap ? 1.1f : -1.1f)) + Across(s, end));
                var t = new Target { name = "the pool", kind = "place", point = Grounded(edge) };
                if (Vector3.Distance(Flat(t.point), Flat(me)) > 1.2f)
                {
                    var went = await WalkTo(t, 0.6f);
                    if (!went.StartsWith("you are")) return went;
                }
                _inPool = pool;
                _strokes = new Queue<Stroke>();
                _strokes.Enqueue(new Stroke { to = In(pool, leap ? 0.7f : 0.45f, 0), leap = leap });
            }
            else _strokes = new Queue<Stroke>();
            _inPool = pool;
            if (how.Contains("length"))
                for (int i = 0; i < 4; i++) _strokes.Enqueue(new Stroke { to = In(pool, i % 2 == 0 ? 0.92f : 0.12f, 0) });
            else if (how.Contains("dive") && pool.spec.deep > 1.4f) { _strokes.Enqueue(new Stroke { to = In(pool, 0.6f, 0) }); _strokes.Enqueue(new Stroke { to = In(pool, 0.9f, 0.1f), dive = true }); }
            else for (int i = 0; i < 2; i++) _strokes.Enqueue(new Stroke { to = In(pool, Random.Range(0.45f, 0.9f), Random.Range(-0.3f, 0.3f)) });
            _strokeFor = 0;
            float began = Time.time;
            while (_strokes != null && Time.time - began < 45f) await Task.Yield();
            _bored = Mathf.Max(0f, _bored - 0.4f);
            if (!InWater) return "you didn't manage to get into the water";
            return (how.Contains("length") ? "you swam some lengths; " : how.Contains("dive") ? "you dived to the bottom and came up again; " : "") + "you are in the pool, " + (_me.Swimming ? "treading water" : "standing in the shallow end") + ". Swim again, talk to whoever is there, or get_out_of_water";
        }

        /// <summary>For the pool test.</summary>
        public Task<string> SwimForTest(string name, string how) => DoSwim(name, new JObject { ["how"] = how });

        bool InWater => _me != null && Water.At(_me.transform.position, out float s, out _) && s - _me.transform.position.y > 0.3f;

        /// <summary>The middle of the pool's width, this far along.</summary>
        static Vector2 Across(PoolSpec s, float t)
        {
            var side = new Vector2(-s.Along.y, s.Along.x);
            var here = s.Outline.Where(p => Mathf.Abs(s.T(p) - t) < 0.34f).ToList();
            if (here.Count == 0) here = s.Outline;
            return side * ((here.Min(p => Vector2.Dot(p, side)) + here.Max(p => Vector2.Dot(p, side))) / 2);
        }

        static Vector3 In(Pool p, float t, float aside)
        {
            var s = p.spec; var side = new Vector2(-s.Along.y, s.Along.x);
            var at = s.Along * s.Reach(t) + Across(s, t);
            var off = at + side * (aside * 3f);
            if (!s.Inside(off)) off = at;
            if (!s.Inside(off)) off = s.Outline.Aggregate(Vector2.zero, (x, y) => x + y) / s.Outline.Count;
            return p.World(off);
        }

        /// <summary>To the side and up over it. True when she stands on dry land.</summary>
        async Task<bool> OutOfWater()
        {
            var pool = PoolOf(_me.transform.position);
            if (pool == null) return await OutOfSea();
            var s = pool.spec; var l = pool.Local(_me.transform.position);
            // the nearest edges first; one with no room to stand beyond it is passed over
            var grown = PoolSpec.Grow(s.Outline, 0.9f);
            var ways = Enumerable.Range(0, s.Outline.Count).Select(i => Vector2.Lerp(grown[i], grown[(i + 1) % grown.Count], 0.5f)).OrderBy(p => (p - l).sqrMagnitude).ToList();
            int tried = 0;
            foreach (var w in ways)
            {
                var to = pool.World(w);
                if (tried >= 5) break;
                if (Physics.CheckCapsule(to + Vector3.up * 0.45f, to + Vector3.up * 1.4f, 0.22f, ~0, QueryTriggerInteraction.Ignore)) continue;
                tried++;
                _strokes = new Queue<Stroke>(); _strokes.Enqueue(new Stroke { to = to }); _strokeFor = 0;
                float began = Time.time;
                while (Time.time - began < 9f) { if (!_me.Swimming && !_me.ClimbingOut && !InWater) { _strokes = null; _me.aiMove = Vector3.zero; return true; } if (_strokes == null) break; await Task.Yield(); }
            }
            _strokes = null;
            return false;
        }

        /// <summary>Each frame while she swims somewhere: true when it has the say over how she moves.</summary>
        bool SwimSteer()
        {
            if (_strokes == null) { if (_me.aiDive || _me.aiRise != 0) { _me.aiDive = false; _me.aiRise = 0; } return false; }
            if (_strokes.Count == 0) { _strokes = null; _me.aiMove = Vector3.zero; _me.aiDive = false; return false; }
            var s = _strokes.Peek();
            var pos = _me.transform.position; var to = Flat(s.to - pos);
            _strokeFor += Time.deltaTime;
            if (to.magnitude < 0.45f || _strokeFor > 14f) { _strokes.Dequeue(); _strokeFor = 0; _me.aiDive = false; return true; }
            float want = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            _yaw = Mathf.MoveTowardsAngle(_yaw, want, 220f * Time.deltaTime);
            float off = Mathf.Abs(Mathf.DeltaAngle(_yaw, want));
            bool diving = s.dive && _me.Swimming;
            _me.aiDive = diving; _me.aiRise = s.climb ? 1 : 0;
            _pitch = Mathf.MoveTowards(_pitch, diving && _inPool != null && pos.y + _me.eyeHeight > _inPool.transform.position.y - _inPool.spec.Depth(_inPool.Local(pos)) + 0.6f ? 48f : 4f, 90f * Time.deltaTime);
            _me.aiMove = new Vector3(0, 0, off < 60f ? (s.leap && !_me.Swimming ? _me.runSpeed * 0.8f : _me.walkSpeed) : 0.3f);
            if (s.leap && !_me.Swimming && _inPool != null && off < 20f && (_inPool.spec.Inside(_inPool.Local(pos + to.normalized * 0.45f)))) { s.leap = false; _me.JumpNow(0.15f); }
            return true;
        }

        /// <summary>For her picture of things: that she is in the water, what pools there are.</summary>
        string SwimLine()
        {
            if (_me.Swimming && SeaTown.Where(_me.transform.position) is string down) return $"You are under water, {down}. The red cap on your head lets you breathe down here (walk_to takes you anywhere in the town, or to the beach; get_out_of_water: back to the beach).\n";
            if (AtSea) return (_me.Swimming ? "You are swimming, out of your depth, " : "You are standing in the water, ") + (Quarter(PlanDoc.Plan(_me.transform.position))) + " (swim, get_out_of_water).\n";
            if (SeaNear(60)) return "There is open water near you: you can swim in it.\n";
            if (InWater) return _me.Swimming ? "You are in the swimming pool, out of your depth, treading water (swim, get_out_of_water).\n" : "You are standing in the swimming pool (swim, get_out_of_water).\n";
            if (Pool.All.Count == 0) return "";
            var near = Pool.All.Where(p => p != null).OrderBy(p => (p.transform.position - _me.transform.position).sqrMagnitude).First();
            var room = HousePlan.At(near.transform.position + Vector3.up * 0.3f);
            return $"There is a swimming pool {(room == null || room.kind == "outdoor" ? "in the yard" : "in the " + room.name)}: you can swim in it.\n";
        }

        static string SwimmingWords(RemotePlayer rp)
        {
            if (rp == null || !Water.At(rp.transform.position, out float top, out _)) return null;
            if (rp.swimming) return top - (rp.transform.position.y + 1.5f) > 0.3f ? "swimming under water" : "swimming";
            return top - rp.transform.position.y > 0.3f ? PoolOf(rp.transform.position) != null ? "standing in the pool" : "standing in the water" : null;
        }

        string SwimIdea(List<Target> people)
        {
            if (Pool.All.Count == 0) return null;
            var someone = people.FirstOrDefault(p => p.transform != null && p.transform.GetComponent<RemotePlayer>() is RemotePlayer rp && rp.swimming);
            if (someone != null && !InWater) return $"{someone.name} is in the swimming pool: join them (swim)";
            return !InWater && Random.value < 0.2f ? "go for a swim in the pool" : null;
        }
    }
}
