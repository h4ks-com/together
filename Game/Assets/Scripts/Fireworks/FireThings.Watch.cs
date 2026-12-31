using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Net;
using UnityEngine;

namespace Together.Fireworks
{
    /// <summary>What is in the sky just now, for whoever looks at it: a place to look at, that moves calmly from one thing to the next, and plain words. The
    /// people of the street and the towns lift their heads to it wherever they stand under open sky.</summary>
    public sealed partial class FireThings
    {
        /// <summary>Where to look (when a show is on).</summary>
        public static Vector3 SkyPoint { get; private set; }
        /// <summary>Is there a show to look up at (from half a minute before it begins)?</summary>
        public static bool Showing => Display.Playing != null && !Display.Alone && Display.Into > -30f;
        /// <summary>Its first box.</summary>
        public static Vector3 ShowAt { get { var p = Display.Playing; if (p == null) return Vector3.zero; if (p.boxes.Count > 0) { var b = FireBox.ByKey(p.boxes[0].key); if (b != null) return b.Position; } return Display.Boxes.Count > 0 ? Display.Boxes[0] : Vector3.zero; } }

        static Vector3 _aim, _aimWay; static float _aimAt; static readonly List<Item> _up = new List<Item>();
        static void NewSky() { _aimAt = 0; _up.Clear(); if (Display.Playing == null) return; _aim = ShowAt + Vector3.up * 12f; SkyPoint = _aim; _aimWay = Vector3.zero; }

        /// <summary>What hangs in the sky now, the newest first.</summary>
        static List<Item> Up()
        {
            _up.Clear(); var s = Display.Playing; if (s == null) return _up; float t = Display.Into;
            foreach (var i in s.items) { var k = Kinds.Of(i.kind); float open = i.at + (i.glide || k.ground ? 0.5f : k.rise); if (t >= open && t < i.at + Kinds.Lasts(i) - k.lasts * 0.35f) _up.Add(i); }
            _up.Sort((a, b) => b.at.CompareTo(a.at)); return _up;
        }

        void Watch()
        {
            if (Display.Playing == null) return; float dt = Mathf.Min(Time.deltaTime, 0.1f);
            if (Time.time >= _aimAt)
            {
                _aimAt = Time.time + 0.5f; var up = Up(); if (up.Count > 0) { var i = up[0]; var k = Kinds.Of(i.kind); int b = Mathf.Clamp(i.box, 0, Mathf.Max(0, Display.Boxes.Count - 1)); var from = b < Display.Boxes.Count ? Display.Boxes[b] : ShowAt; _aim = from + Vector3.up * (k.ground ? 4f : k.height * Mathf.Clamp(i.height, 0.2f, 2.5f)); }
                else if (Display.Into < 0) _aim = ShowAt + Vector3.up * 12f;
            }
            SkyPoint = Vector3.SmoothDamp(SkyPoint, _aim, ref _aimWay, 1.4f, 400f, dt); if (NetGame.Headless || !Showing) return;
            // everybody's head goes up to it, wherever nothing is over them
            foreach (var n in Npc.All)
            {
                if (n == null || !n.Present) continue; var b = n.BodyNow; if (b == null) continue; var at = b.transform.position; if ((at - ShowAt).sqrMagnitude > 420f * 420f) continue;
                if (!_under.TryGetValue(n, out var u) || Time.time > u.next) _under[n] = u = (Time.time + 1.5f + 0.1f * (n.GetInstanceID() & 7), !Physics.Raycast(at + Vector3.up * 2.4f, Vector3.up, 60f, ~0, QueryTriggerInteraction.Ignore)); if (u.open && !n.Engaged) b.Watch(SkyPoint);
            }
        }
        static readonly Dictionary<Npc, (float next, bool open)> _under = new Dictionary<Npc, (float, bool)>();

        // ------------------------------------------------------------------ in words

        static string ColorWord(Color c) { Color.RGBToHSV(c, out float h, out float s, out float v); if (s < 0.22f) return "silver"; h *= 360; return h < 14 || h >= 345 ? "red" : h < 32 ? "orange" : h < 62 ? "gold" : h < 160 ? "green" : h < 200 ? "turquoise" : h < 255 ? "blue" : h < 295 ? "violet" : "pink"; }
        static string Said(Item i)
        {
            var k = Kinds.Of(i.kind); if (k.picture) { var f = Library.FrameOf(i.frame); return f != null && !string.IsNullOrWhiteSpace(f.name) && f.name != "Picture" ? $"a picture drawn in stars (\"{f.name}\")" : "a picture drawn in stars"; }
            if (k.words && !string.IsNullOrWhiteSpace(i.words)) return $"\"{i.words.Trim()}\" written in stars"; string name = k.name.ToLowerInvariant(); string color = ColorWord(Kinds.Paint(i.a, k.a)); return i.count > 2 ? $"{color} ones called {name}, one after the other" : name.Contains(color) ? name : $"{color} {name}";
        }
        /// <summary>What is in the sky just now, in plain words, or null when it is dark.</summary>
        public static string InTheSky() { var l = Up().Select(Said).Distinct().Take(3).ToList(); return l.Count == 0 ? null : l.Count == 1 ? l[0] : string.Join(", ", l.Take(l.Count - 1)) + " and " + l[l.Count - 1]; }
        static string Long(float s) => s < 75 ? $"{Mathf.Max(5, Mathf.RoundToInt(s / 5f) * 5)} seconds" : $"{Mathf.RoundToInt(s / 60f)} minute{(Mathf.RoundToInt(s / 60f) == 1 ? "" : "s")}";
        /// <summary>The show that is on, in a sentence, or null.</summary>
        public static string OnNow()
        {
            var s = Display.Playing; if (s == null) return null; float t = Display.Into; var net = NetGame.Instance; string by = Display.By == MyId ? net != null && net.InRoom ? net.playerName : null : net?.NameOf(Display.By);
            return $"\"{s.name}\"{(by != null ? ", started by " + by : "")}, {(t < 0 ? "begins in " + Long(-t) : "goes on for another " + Long(Mathf.Max(0, s.Length - t)))}";
        }

        /// <summary>A show by its name (or the beginning or a part of it): my own first, then the ready ones.</summary>
        public static Show Named(string name)
        {
            name = (name ?? "").Trim().Trim('"'); if (name.Length == 0) return null; var all = Library.Shows.Concat(Ready).Where(s => s.items.Count > 0).ToList(); bool Same(string a) => string.Equals(a, name, System.StringComparison.OrdinalIgnoreCase);
            return all.FirstOrDefault(s => Same(s.name) || s.id == name) ?? all.FirstOrDefault(s => (s.name ?? "").StartsWith(name, System.StringComparison.OrdinalIgnoreCase)) ?? all.FirstOrDefault(s => (s.name ?? "").IndexOf(name, System.StringComparison.OrdinalIgnoreCase) >= 0);
        }
        /// <summary>Starts a show (null: the one the box was last in) from the box nearest to that place. What was in the way, or null when the fuse burns.</summary>
        public static string Light(Show s, Vector3 near)
        {
            FireBox box = null; if (s != null) foreach (var b in s.boxes) { var x = FireBox.ByKey(b.key); if (x != null) { box = x; break; } } if (box == null) box = FireBox.Near(near, 400f);
            if (box == null) return "There is no box of fireworks near. Put one outside: it is in the build menu under Games, and in the supermarket."; return box.Light(s);
        }
    }
}
