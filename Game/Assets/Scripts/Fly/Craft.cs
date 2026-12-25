using System;
using System.Collections.Generic;
using LiteNetLib.Utils;
using Together.Cooking;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Fly
{
    /// <summary>
    /// Something that carries people: a balloon, a tram, a canal boat, a cable car, a rowing boat. Whoever is aboard
    /// stands or sits in its own space (they can walk about in it while it goes), so they go exactly where it goes on
    /// everybody's screen. One place may be the one that steers. With nobody steering, the host's game (or my own, when
    /// I am alone) looks after it.
    /// </summary>
    [DefaultExecutionOrder(-200)]      // (it moves first, then the people in it)
    public abstract class Craft : MonoBehaviour, IUsable, IWorded
    {
        public class Spot { public Vector3 at; public float yaw; public bool seat, helm; }

        public static readonly Dictionary<string, Craft> ByKey = new Dictionary<string, Craft>();
        public static Craft Find(string key) => !string.IsNullOrEmpty(key) && ByKey.TryGetValue(key, out var c) && c != null ? c : null;

        public string key { get; private set; }
        public string label = "craft";
        public readonly List<Spot> spots = new List<Spot>();
        /// <summary>Where people can walk about aboard (across and along, in its own space) and the height of the floor.</summary>
        public Rect deck; public float floor;
        /// <summary>Whoever gets in first has the steering.</summary>
        public bool helmFirst;
        public Vector3 Velocity;
        public float FullEyes = 0f;

        protected void Register(string k) { key = k; ByKey[k] = this; }
        protected virtual void OnDestroy() { if (key != null && ByKey.TryGetValue(key, out var c) && c == this) ByKey.Remove(key); }

        // ------------------------------------------------------------------ who is aboard

        static FirstPersonController Me => Media.Radio.LocalPlayer();

        /// <summary>Everybody aboard: which place (-1 walking about), where, their name (null: me).</summary>
        public IEnumerable<(int spot, Vector3 local, string name)> Aboard()
        {
            var me = Me;
            if (me != null && me.Aboard == this) yield return (me.AboardSpot, me.AboardAt, null);
            var net = NetGame.Instance;
            if (net != null) foreach (var o in net.Others) if (o != null && o.aboard == key) yield return (o.aboardSpot, o.aboardAt, o.playerName ?? "somebody");
        }
        public bool Taken(int spot) { foreach (var a in Aboard()) if (a.spot == spot) return true; return Together.Build.Npc.Sits(this, spot); }
        public int HelmSpot => spots.FindIndex(s => s.helm);
        public bool Steered { get { int h = HelmSpot; return h >= 0 && Taken(h); } }
        /// <summary>It is mine to move: I steer it, or nobody does and mine is the game that decides.</summary>
        public bool Mine { get { var me = Me; if (me != null && me.Aboard == this && me.AtHelm) return true; return !Steered && Kitchen.Decides; } }

        /// <summary>The nearest place to stand, aboard. People give each other room.</summary>
        public virtual Vector3 Walkable(Vector3 p, bool me)
        {
            p.x = Mathf.Clamp(p.x, deck.xMin, deck.xMax); p.z = Mathf.Clamp(p.z, deck.yMin, deck.yMax); p.y = floor;
            if (me)
                foreach (var a in Aboard())
                {
                    if (a.name == null) continue;
                    var d = p - a.local; d.y = 0; float l = d.magnitude;
                    if (l < 0.42f) p += (l > 0.01f ? d / l : Vector3.right) * (0.42f - l) * 0.3f;
                }
            p.x = Mathf.Clamp(p.x, deck.xMin, deck.xMax); p.z = Mathf.Clamp(p.z, deck.yMin, deck.yMax);
            return p;
        }

        // ------------------------------------------------------------------ its own space (a train bends: each of its cars has its own)

        /// <summary>A spot of its own space (across, up, along) in the world, and the other way round.</summary>
        public virtual Vector3 ToWorld(Vector3 local) => transform.TransformPoint(local);
        public virtual Vector3 ToLocal(Vector3 world) => transform.InverseTransformPoint(world);
        /// <summary>Which way it looks at a spot of it (degrees).</summary>
        public virtual float TurnAt(Vector3 local) => transform.eulerAngles.y;
        /// <summary>Where somebody who uses it from outside comes in.</summary>
        public virtual Vector3 Enter(Vector3 local) => Walkable(local, true);
        /// <summary>Has whoever walks about in it walked out of it (by an open door)?</summary>
        public virtual bool WalkedOut(Vector3 local) => false;
        /// <summary>One can jump out over its side.</summary>
        public virtual bool Leapable => true;

        /// <summary>Can I step in, or off, now? Null: yes; else why not.</summary>
        public virtual string NotIn() => Velocity.magnitude > 1.5f ? $"The {label} is moving." : null;
        public virtual string NotOff() => Velocity.magnitude > 1.5f ? $"The {label} is moving." : null;

        static readonly RaycastHit[] Rays = new RaycastHit[16];
        /// <summary>The ground (or the water's top) under a point, not counting myself.</summary>
        public bool Ground(Vector3 from, float far, out Vector3 at)
        {
            int n = Physics.RaycastNonAlloc(from, Vector3.down, Rays, far, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue; at = from + Vector3.down * far;
            for (int i = 0; i < n; i++) if (Rays[i].distance < best && !Own(Rays[i].collider)) { best = Rays[i].distance; at = Rays[i].point; }
            return best < float.MaxValue;
        }
        protected bool Own(Collider c) => c.transform.IsChildOf(transform) || c is CharacterController || c.GetComponentInParent<RemotePlayer>() != null;

        /// <summary>How far past where one can walk aboard the ground outside begins.</summary>
        protected virtual float Reach => 0.75f;
        /// <summary>Somewhere to step off to, nearest where I stand and look.</summary>
        public virtual Vector3? Off(Vector3 local, float yaw)
        {
            var fwd = Quaternion.Euler(0, yaw, 0) * Vector3.forward; var here = ToWorld(local);
            Vector3? best = null; float score = float.MaxValue;
            float hx = deck.width / 2 + Reach, hz = deck.height / 2 + Reach;
            for (int k = 0; k < 16; k++)
            {
                var d = new Vector3(Mathf.Cos(k * Mathf.PI / 8), 0, Mathf.Sin(k * Mathf.PI / 8));
                float s = Mathf.Min(Mathf.Abs(d.x) > 0.01f ? hx / Mathf.Abs(d.x) : 99, Mathf.Abs(d.z) > 0.01f ? hz / Mathf.Abs(d.z) : 99);
                var w = transform.TransformPoint(new Vector3(deck.center.x, floor, deck.center.y) + d * s);
                bool dry = Ground(w + Vector3.up * 1.2f, 2.6f, out var g); if (!dry && World.Water.Over(w, out float deep, out _)) { g.y = deep - 1.1f; dry = true; }      // (over the side, and swim)
                if (!dry) continue;
                bool wet = World.Water.Over(g + Vector3.up * 0.3f, out float top, out _) && top > g.y + 0.9f;
                bool free = true;
                foreach (var c in Physics.OverlapCapsule(g + Vector3.up * 0.45f, g + Vector3.up * 1.4f, 0.24f, ~0, QueryTriggerInteraction.Ignore)) if (!Own(c)) { free = false; break; }
                if (!free) continue;
                float sc = (g - here).magnitude - Vector3.Dot((g - here).normalized, fwd) * 1.2f + (wet ? 6f : 0);
                if (sc < score) { score = sc; best = g + Vector3.up * 0.04f; }
            }
            return best;
        }

        /// <summary>Where someone jumping out lands just past the side (in the air if it is up there): the nearest way
        /// out from where they stand that nothing of it is in the way of, leaning towards where they look.</summary>
        public Vector3 Over(Vector3 from, float yaw)
        {
            var fwd = Quaternion.Euler(0, yaw, 0) * Vector3.forward; var chest = from + Vector3.up * 1.0f;
            Vector3 best = from; float score = float.MaxValue;
            foreach (float past in new[] { 0.5f, 0.9f, 1.4f })      // (how far past the deck's edge: its sides may stand out beyond it)
            for (int k = 0; k < 32; k++)
            {
                float hx = deck.width / 2 + past, hz = deck.height / 2 + past;
                var d = new Vector3(Mathf.Cos(k * Mathf.PI / 16), 0, Mathf.Sin(k * Mathf.PI / 16));
                float s = Mathf.Min(Mathf.Abs(d.x) > 0.01f ? hx / Mathf.Abs(d.x) : 99, Mathf.Abs(d.z) > 0.01f ? hz / Mathf.Abs(d.z) : 99);
                var w = transform.TransformPoint(new Vector3(deck.center.x, floor, deck.center.y) + d * s) + Vector3.up * 0.05f;
                bool free = true;
                foreach (var c in Physics.OverlapCapsule(w + Vector3.up * 0.3f, w + Vector3.up * 1.6f, 0.3f, ~0, QueryTriggerInteraction.Ignore))
                    if (!(c is CharacterController) && c.GetComponentInParent<RemotePlayer>() == null) { free = false; break; }
                bool clear = true; var to = w + Vector3.up * 1.0f;
                foreach (var h in Physics.RaycastAll(chest, to - chest, (to - chest).magnitude, ~0, QueryTriggerInteraction.Ignore))
                    if (!(h.collider is CharacterController) && h.collider.GetComponentInParent<RemotePlayer>() == null && h.collider.GetComponentInParent<FirstPersonController>() == null) { clear = false; break; }
                var off = w - from; off.y = 0;
                float sc = off.magnitude - Vector3.Dot(off.normalized, fwd) * 1.2f + (clear ? 0 : 8) + (free ? 0 : 30);
                if (sc < score) { score = sc; best = w; }
            }
            return best;
        }

        // ------------------------------------------------------------------ using it

        /// <summary>The place somebody gets in at (-1: just standing in it).</summary>
        public virtual int First(Vector3 from) => -1;
        /// <summary>Where it is on its way and where it goes next, in words (null: nothing to say).</summary>
        public virtual string Whereabouts() => null;

        protected static string Key(string a) => Controls.Describe(Controls.Get(a)[0]);
        public virtual string Word(FirstPersonController me) => me.Aboard != null ? null : "get in";
        public virtual void Use(FirstPersonController by)
        {
            if (by.Aboard != null) return;
            string no = NotIn();
            if (no != null) { Tell(by, no); return; }
            by.Board(this, helmFirst && !Steered ? HelmSpot : First(by.transform.position));
        }
        public static void Tell(FirstPersonController me, string s) { if (me != null && !me.aiDriven && !NetGame.Headless) UI.Toasts.Say("star", s, "craft"); }
        /// <summary>What the keys do, told to whoever takes this place.</summary>
        public virtual string Help(bool helm) => helm ? null : $"{Key("use")} gets off.";

        // ------------------------------------------------------------------ steering

        /// <summary>What the one who steers asks of it this frame: keys turned the way they look (world, across the ground), up and down.</summary>
        public Vector3 Want; public float Lift; public bool Fast; public Vector2 Keys;

        // ------------------------------------------------------------------ the others' games

        float _sendAt;
        protected float SendEvery = 0.1f;
        protected virtual bool Changed => true;
        protected abstract void Write(NetDataWriter w);
        protected abstract void Read(NetDataReader r);

        protected void Share()
        {
            var net = NetGame.Instance;
            if (net == null || !net.InRoom || Time.unscaledTime < _sendAt) return;
            _sendAt = Time.unscaledTime + (Changed ? SendEvery : 2f);
            net.CraftAt(key, Write);
        }

        public static void Heard(string key, NetDataReader r)
        {
            var c = Find(key);
            if (c != null && !c.Mine) c.Read(r);
        }

        // ------------------------------------------------------------------ one clock for everybody

        static double _off; static bool _set; static float _tickAt;
        /// <summary>The room's time in seconds, the same in every game in it (the host's clock).</summary>
        public static double Now => Time.unscaledTimeAsDouble + _off;
        static double Utc => (DateTime.UtcNow - new DateTime(2026, 1, 1)).TotalSeconds;
        public static void Tick()
        {
            if (!_set) { _set = true; _off = Utc - Time.unscaledTimeAsDouble; }
            var net = NetGame.Instance;
            if (net == null || !net.InRoom || !net.IsHost || Time.unscaledTime < _tickAt) return;
            _tickAt = Time.unscaledTime + 3f;
            net.ClockIs(Now);
        }
        public static void ClockHeard(double t)
        {
            double d = t + 0.04 - Now; _set = true;
            if (Math.Abs(d) > 1.0) _off += d; else _off += d * 0.2;
        }
    }
}
