using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using UnityEngine;

namespace Together.Fireworks
{
    /// <summary>A show worked out for the screen: everything it sends up, as Display would have it, and how much light there is from second to second. Done on another
    /// thread, and only for what has changed.</summary>
    sealed class Making
    {
        sealed class One { public string key; public List<Shot> shots; }
        struct Job { public string id, key; public Item item; public Vector3 at; public float yaw; public Stars pic, was; }
        readonly Dictionary<string, One> _kept = new Dictionary<string, One>(); Task _work; List<Job> _next; List<Burst> _made; float[] _light; readonly object _lock = new object();

        public List<Burst> bursts = new List<Burst>(); public List<Noise> noises = new List<Noise>();
        /// <summary>The light there would be, ten times a second (2.4 is all there is at once: Sky holds it there).</summary>
        public float[] light = new float[1]; public const float Full = 2.4f;
        List<Noise> _sounds;

        /// <summary>On the main thread, after a change.</summary>
        public void Ask(Show s, (Vector3 at, float yaw)[] stand)
        {
            var jobs = new List<Job>(); foreach (var i in s.items)
            {
                int b = Mathf.Clamp(i.box, 0, stand.Length - 1); Stars pic = null, was = null; var told = s.Told(i); if (!string.IsNullOrEmpty(i.frame)) { pic = Library.FrameOf(i.frame)?.Stars; if (told.from != null) was = Library.FrameOf(told.from.frame)?.Stars; }
                string key = JsonConvert.SerializeObject(i) + told.until + "," + told.from?.size + "," + told.from?.height + stand[b].at.ToString("0.0") + stand[b].yaw.ToString("0") + (pic != null ? System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(pic) : 0) + "," + (was != null ? System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(was) : 0);
                var j = new Job { id = i.id, key = key, at = stand[b].at, yaw = stand[b].yaw, pic = pic, was = was }; bool had; lock (_lock) had = _kept.TryGetValue(i.id, out var o) && o.key == key; if (!had) j.item = told == i ? i.Copy() : told; jobs.Add(j);
            }
            lock (_lock) { _next = jobs; if (_work != null) return; _work = Task.Run(Work); }
        }
        /// <summary>The picture a gliding one comes out of.</summary>
        public static Item Before(Show s, Item i) => s.Before(i);

        void Work()
        {
            while (true)
            {
                List<Job> jobs; lock (_lock) { jobs = _next; _next = null; if (jobs == null) { _work = null; return; } }
                try
                {
                    var all = new List<Burst>(); var sounds = new List<Noise>(); var seen = new HashSet<string>(); foreach (var j in jobs)
                    {
                        One o; lock (_lock) _kept.TryGetValue(j.id, out o); if (o == null || o.key != j.key) { if (j.item == null) continue; o = new One { key = j.key, shots = Kinds.Make(j.item, j.at, j.yaw, j.pic, j.was) }; lock (_lock) _kept[j.id] = o; } seen.Add(j.id); foreach (var s in o.shots) { all.AddRange(s.bursts); sounds.AddRange(s.noises); }
                    }
                    lock (_lock) foreach (var k in _kept.Keys.Where(k => !seen.Contains(k)).ToList()) _kept.Remove(k);
                    all.Sort((x, y) => x.start.CompareTo(y.start)); Settle(all, new Vector3(0, 30, -330)); float end = 1; foreach (var b in all) end = Mathf.Max(end, b.start + SkyPainter.LifeOf(b)); var l = new float[Mathf.Min(36000, (int)(end * 10) + 2)]; foreach (var b in all) { if (b.light <= 0) continue; int i0 = Mathf.Max(0, (int)(b.start * 10)), i1 = Mathf.Min(l.Length - 1, (int)((b.start + SkyPainter.LifeOf(b)) * 10)); for (int i = i0; i <= i1; i++) l[i] += SkyPainter.Light(b, i * 0.1f); }
                    sounds.Sort((x, y) => x.start.CompareTo(y.start)); lock (_lock) { _made = all; _light = l; _sounds = sounds; }
                }
                catch (Exception e) { Debug.LogWarning("[Fireworks] preview: " + e.Message); }
            }
        }
        /// <summary>Every burst of a show (sorted by when they begin) takes its measure from those before it, as in the sky (Burst.Settle).</summary>
        public static void Settle(List<Burst> all, Vector3 eye) 
        {
            var there = new List<Burst>(); var ago = new List<(Burst, float)>(); int next = 0; foreach (var b in all)
            {
                while (next < all.Count && all[next].start <= b.start + Burst.Near) there.Add(all[next++]); there.RemoveAll(o => b.start - o.start > SkyPainter.LifeOf(o)); ago.Clear(); foreach (var o in there) ago.Add((o, b.start - o.start)); b.Settle(ago, eye);
            }
        }
        /// <summary>Every frame: true when there is something new to show.</summary>
        public bool Take() { lock (_lock) { if (_made == null) return false; bursts = _made; light = _light; noises = _sounds; _made = null; return true; } }
        public bool Busy { get { lock (_lock) return _work != null; } }
    }
}
