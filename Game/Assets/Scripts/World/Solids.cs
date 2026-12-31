using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// Shapes made ready to be bumped into, on other threads, so that nothing stutters when a house, its furniture or a station comes near.
    /// One shape must never be worked on by two threads at a time, nor be put to use while another thread is still at it: the physics dies of
    /// that, and the game with it. So whoever wants shapes ready asks here: what somebody else already has in hand is waited for and not begun
    /// again. Whoever needs one this very moment calls Now() before a collider gets it. All of this is called on the main thread only.
    /// </summary>
    public static class Solids
    {
        static readonly Dictionary<int, Task> _busy = new Dictionary<int, Task>();
        static readonly Dictionary<int, Mesh> _held = new Dictionary<int, Mesh>();      // (held on to meanwhile: a scene that ends would unload them under the other thread)
        /// <summary>For the test: how often somebody asked for a shape that was in hand already, and how often one was needed before it was ready.</summary>
        public static int Shared, Hurried;

        /// <summary>Done when all of these are ready.</summary>
        public static Task Ready(IEnumerable<Mesh> shapes)
        {
            Sweep(); List<Task> others = null; List<int> mine = null;
            foreach (var m in shapes)
            {
                if (m == null) continue; int id = m.GetInstanceID(); if (_busy.TryGetValue(id, out var t)) { (others ??= new List<Task>()).Add(t); Shared++; continue; }
                if (_held.ContainsKey(id)) continue; _held[id] = m; (mine ??= new List<int>()).Add(id);
            }
            if (mine == null) return others == null ? Task.CompletedTask : Task.WhenAll(others);
            var work = Task.Run(() => { foreach (int id in mine) try { Physics.BakeMesh(id, false); } catch (Exception e) { Debug.LogException(e); } });
            foreach (int id in mine) _busy[id] = work; if (others == null) return work; others.Add(work); return Task.WhenAll(others);
        }
        public static Task Ready(Mesh one) => Ready(new[] { one });

        /// <summary>A collider is about to get this shape: if another thread is still at it, wait till it is done.</summary>
        public static void Now(Mesh one)
        {
            if (one == null || _busy.Count == 0 || !_busy.TryGetValue(one.GetInstanceID(), out var t) || t.IsCompleted) return; Hurried++; using (Hitches.Took("waiting for a shape", one.name)) t.Wait();
        }

        static readonly List<int> _done = new List<int>();
        static void Sweep()
        {
            if (_busy.Count == 0) return; _done.Clear(); foreach (var q in _busy) if (q.Value.IsCompleted) _done.Add(q.Key); foreach (int id in _done) { _busy.Remove(id); _held.Remove(id); }
        }
        /// <summary>The game is not taken down while another thread is in the middle of a shape.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void AtTheEnd() { Application.quitting += () => { foreach (var t in _busy.Values) if (!t.IsCompleted) t.Wait(3000); }; }
    }
}
