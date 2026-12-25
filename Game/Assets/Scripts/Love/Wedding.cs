using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Cooking;
using Together.Net;
using UnityEngine;

namespace Together.Love
{
    /// <summary>
    /// The ceremony that turns two engaged people into two married ones. Either of them plans it from the phone: a
    /// place (where they stand, or a place with a name), a time, somebody to say the words, and guests. Everyone asked
    /// is told, and their map gets a waypoint on the spot; the street's people who are asked walk there by themselves.
    /// When the time has come and the two stand together at the spot it begins: the officiant says the words (one of
    /// the street's people in their own voice; a player or a companion is given each line to say; with nobody, the
    /// words are read from the wedding card), each of the two is asked and says "I do" (aloud, typed, or from the
    /// phone), the socks go on, and they are married. A "no", a silence or walking away stops it, and they stay
    /// engaged. The host's game runs it; one at a time.
    /// </summary>
    public static class Wedding
    {
        public const float Ring = 4f, Hear = 22f;
        /// <summary>Tests: the words go by this many times faster.</summary>
        public static float Hurry = 1f;

        class Rite
        {
            public Hearts.Couple c; public List<(string kind, string text)> script; public int at; public float next;
            public string asking; public float askedAt, vowAt; public bool reminded, read;
            public string waitLine; public float lineBy;
            public Vector3 spot;
        }
        class Before { public bool called; public float remindAt; public List<string> walking = new List<string>(); }

        static Rite _rite;
        static readonly Dictionary<string, Before> _before = new Dictionary<string, Before>();
        static string _asking, _riteA, _riteB; static float _tickAt;
        static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        static bool Same(string a, string b) => Hearts.Same(a, b);
        static string Key(Hearts.Couple c) => c.a + "|" + c.b;
        static Before Of(Hearts.Couple c) { if (!_before.TryGetValue(Key(c), out var b)) _before[Key(c)] = b = new Before(); return b; }

        /// <summary>A wedding is going on just now (in any game): whose.</summary>
        public static bool Going => Kitchen.Decides ? _rite != null : _riteA != null;
        public static string GoingA => Kitchen.Decides ? _rite?.c.a : _riteA;
        public static string GoingB => Kitchen.Decides ? _rite?.c.b : _riteB;
        /// <summary>Who is being asked for their "I do" just now.</summary>
        public static string Asking => Kitchen.Decides ? _rite?.asking : _asking;
        public static bool AskedOfMe => Asking != null && Same(Asking, Hearts.Me);

        // ------------------------------------------------------------------ the words

        /// <summary>What is said, in order. {a} asked, {b} said yes.</summary>
        static List<(string, string)> Script(Hearts.Couple c)
        {
            string T(string s) => s.Replace("{a}", c.a).Replace("{b}", c.b);
            return new List<(string, string)>
            {
                ("line", T("Friends and neighbors, thank you for coming. {a} and {b} have asked to be married today.")),
                ("line", Lore.Rite1),
                ("line", Lore.Rite2),
                ("vow:a", T("{a}, will you keep {b}'s feet warm, and walk beside them wherever the road goes?")),
                ("vow:b", T("{b}, will you keep {a}'s feet warm, and walk beside them wherever the road goes?")),
                ("line", Lore.RiteSocks),
                // each in turn goes down on one knee and puts the second sock on the other
                ("kneel:a", ""), ("on:b", ""), ("rise:a", ""),
                ("kneel:b", ""), ("on:a", ""), ("rise:b", ""),
                ("socks", ""),
                ("line", Lore.RiteEnd),
                ("end", ""),
            };
        }
        static float Read(string text) => (1.6f + 0.06f * (text ?? "").Length) / Mathf.Max(0.1f, Hurry);

        // ------------------------------------------------------------------ planning (the host's game)

        static Vector3 Ground(Vector3 p)
        {
            if (Physics.Raycast(new Vector3(p.x, p.y + 2f, p.z), Vector3.down, out var near, 8f, ~0, QueryTriggerInteraction.Ignore)) return near.point;
            return Physics.Raycast(new Vector3(p.x, 600f, p.z), Vector3.down, out var hit, 1200f, ~0, QueryTriggerInteraction.Ignore) ? hit.point : p;
        }
        static float Flat(Vector3 a, Vector3 b) { a.y = 0; b.y = 0; return Vector3.Distance(a, b); }
        static bool AtSpot(string name, Vector3 spot, float within) { var at = Hearts.At(name); return at != null && Flat(at.Value, spot) <= within; }

        /// <summary>Minutes until the next sunset, sunrise or noon by the room's clock (a day is an hour).</summary>
        public static float MinutesTo(string when)
        {
            float m = World.DayCycle.Minute;
            float at = when == "sunset" ? World.DayCycle.Sunset - 2.5f : when == "sunrise" ? World.DayCycle.Sunrise : when == "noon" ? 20f : -1f;
            if (at < 0) return -1f;
            float left = Mathf.Repeat(at - m, 60f);
            return left < 2f ? left + 60f : left;
        }

        public static string When(Hearts.Couple c)
        {
            long left = c.wedding.at - Now;
            return left <= 20 ? "now" : left < 90 ? "in a minute" : $"in {Mathf.RoundToInt(left / 60f)} minutes";
        }

        /// <summary>One of the two sets the wedding. What they are told.</summary>
        public static string PlanIt(string me, JObject r)
        {
            if (!Kitchen.Decides) return "Only the host's game keeps this.";
            var c = Hearts.Of(me);
            if (c == null) return "You aren't engaged.";
            if (c.Married) return "You are married already.";
            if (_rite != null && _rite.c == c) return "The wedding is under way.";
            string place = ((string)r["place"] ?? "").Trim(); Vector3 spot; string name;
            if (place.Length == 0 || place == "here")
            {
                var at = Hearts.At(me);
                if (at == null) return "You aren't anywhere just now.";
                spot = at.Value; name = UI.Waypoints.Where(spot);      // (where their own feet are)
            }
            else
            {
                var s = UI.MapMarks.Spots.FirstOrDefault(x => Same(x.name, place));
                if (s.name == null) return "There is no place called that.";
                spot = Ground(new Vector3(s.xz.x, 0f, s.xz.y)); name = s.name;
            }
            string when = ((string)r["when"] ?? "").Trim().ToLowerInvariant();
            float minutes = when.Length > 0 ? MinutesTo(when) : (float?)r["minutes"] ?? 10f;
            if (minutes < 0) return "Sunset, sunrise, noon, or a number of minutes.";
            minutes = Mathf.Clamp(minutes, 1f, 240f);
            string officiant = ((string)r["officiant"] ?? "").Trim();
            if (officiant.Length > 0 && c.Has(officiant)) return "Somebody else has to say the words.";
            var guests = (r["guests"] as JArray ?? new JArray()).Select(g => ((string)g ?? "").Trim()).Where(g => g.Length > 0 && !c.Has(g) && !Same(g, officiant)).Distinct(StringComparer.OrdinalIgnoreCase).Take(24).ToList();

            Release(c);
            c.wedding = new Hearts.Plan { set = true, place = name, x = spot.x, y = spot.y, z = spot.z, at = Now + (long)(minutes * 60f), officiant = officiant, guests = guests };
            _before.Remove(Key(c));
            Hearts.Save();
            Hearts.Share();
            string other = c.Other(me), time = When(c);
            Debug.Log($"[Wedding] {c.a} and {c.b}: {name} {spot}, {time}; the words by {(officiant.Length > 0 ? officiant : "the card")}; {guests.Count} asked");
            Hearts.Tell(other, "wedding", me, name, $"{me} has set your wedding: {name}, {time}.{(officiant.Length > 0 ? " " + officiant + " says the words." : "")}");
            Hearts.Tell(me, "wedding", other, name, null);
            if (officiant.Length > 0) Hearts.Tell(officiant, "invited", c.a, c.b, $"{c.a} and {c.b} ask you to say the words at their wedding: {name}, {time}.");
            foreach (var g in guests) Hearts.Tell(g, "invited", c.a, c.b, $"You are invited to the wedding of {c.a} and {c.b}: {name}, {time}.");
            return $"The wedding is set: {name}, {time}.{(guests.Count > 0 ? $" {guests.Count} invited." : "")} Be there together when it is time.";
        }

        public static string Unplan(string me)
        {
            if (!Kitchen.Decides) return "Only the host's game keeps this.";
            var c = Hearts.Of(me);
            if (c == null || !c.wedding.set) return "No wedding is set.";
            if (_rite != null && _rite.c == c) { Stop(c, $"{me} stopped it"); return "You stopped the wedding."; }
            var asked = c.wedding.guests.ToList(); if (c.wedding.officiant.Length > 0) asked.Add(c.wedding.officiant);
            Stop(c, null);
            Hearts.Tell(c.Other(me), "said", me, "", $"{me} has put the wedding off for now. You are still engaged.");
            foreach (var g in asked) Hearts.Tell(g, "said", c.a, c.b, $"The wedding of {c.a} and {c.b} is put off for now.");
            return "The wedding is put off. You are still engaged.";
        }

        /// <summary>Ends a plan or a ceremony without a marriage (said aloud to everyone there if there is a why).</summary>
        public static void Stop(Hearts.Couple c, string why)
        {
            if (c == null) return;
            if (_rite != null && _rite.c == c)
            {
                if (why != null) Card(_rite.spot, $"The wedding has stopped: {why}. {c.a} and {c.b} are still engaged.");
                Debug.Log($"[Wedding] stopped: {why}");
                // (one sock each again; whoever was kneeling gets up)
                Hearts.SecondsOff(c);
                foreach (var n in new[] { c.a, c.b }) Hearts.Tell(n, "riterise", c.Other(n), "", null);
                _rite = null;
            }
            Release(c);
            c.wedding.set = false;
            _before.Remove(Key(c));
            Hearts.Save();
            Hearts.Share();
        }

        /// <summary>The street's people who came go back to their day.</summary>
        static void Release(Hearts.Couple c, float after = 0f)
        {
            if (!_before.TryGetValue(Key(c), out var b)) return;
            foreach (var n in b.walking) Npc.Named(n)?.AttendOver(after);
            b.walking.Clear();
        }

        // ------------------------------------------------------------------ the day itself (the host's game)

        public static void Tick()
        {
            if (!Kitchen.Decides || Time.time < _tickAt) return;
            _tickAt = Time.time + 0.4f;
            foreach (var c in Hearts.Couples.ToList()) if (c.wedding.set && !c.Married && (_rite == null || _rite.c != c)) Wait(c);
            if (_rite != null) Go();
        }

        static void Wait(Hearts.Couple c)
        {
            var b = Of(c); long left = c.wedding.at - Now; var spot = c.wedding.Spot;
            if (left <= 240 && !b.called) { b.called = true; Call(c, b, left); }
            if (left > 0 || _rite != null) return;
            if (AtSpot(c.a, spot, Ring) && AtSpot(c.b, spot, Ring)) { Begin(c); return; }
            if (left < -900)
            {
                Stop(c, null);
                foreach (var n in new[] { c.a, c.b }) Hearts.Tell(n, "said", c.Other(n), "", "The wedding didn't happen today. You are still engaged: set it again when you are both ready.");
                return;
            }
            if (Time.time < b.remindAt) return;
            b.remindAt = Time.time + 60f;
            foreach (var n in new[] { c.a, c.b })
                if (!AtSpot(n, spot, Ring)) Hearts.Tell(n, "wedding", c.Other(n), c.wedding.place, $"It is time for your wedding: {c.wedding.place}. Stand there together and it begins.");
        }

        /// <summary>A few minutes before: the street's people who are part of it set off, and the guests are reminded.</summary>
        static void Call(Hearts.Couple c, Before b, long left)
        {
            var spot = c.wedding.Spot; var fwd = Vector3.forward; var right = Vector3.right;
            float stay = Mathf.Max(0, left) + 1100f;
            var cant = new List<string>();
            void Go(string name, Vector3 at)
            {
                var n = Npc.Named(name);
                if (n == null) return;
                if (n.Attend(Ground(at), spot + Vector3.up * 1.4f, stay)) b.walking.Add(n.Name); else cant.Add(n.Name);
            }
            Go(c.a, spot - right * 0.55f); Go(c.b, spot + right * 0.55f);
            if (c.wedding.officiant.Length > 0) Go(c.wedding.officiant, spot + fwd * 1.8f);
            int count = c.wedding.guests.Count;
            for (int i = 0; i < count; i++)
            {
                float a = (i - (count - 1) / 2f) * Mathf.Min(24f, 150f / Mathf.Max(1, count)) * Mathf.Deg2Rad;
                Go(c.wedding.guests[i], spot - fwd * (4.2f + (i % 2) * 1.1f) * Mathf.Cos(a) + right * 4.6f * Mathf.Sin(a));
            }
            if (left > 45) foreach (var g in c.wedding.guests.Concat(new[] { c.wedding.officiant }).Where(g => g.Length > 0 && Npc.Named(g) == null)) Hearts.Tell(g, "invited", c.a, c.b, $"The wedding of {c.a} and {c.b} begins {When(c)}: {c.wedding.place}.");
            if (cant.Count > 0) foreach (var n in new[] { c.a, c.b }) Hearts.Tell(n, "said", "", "", $"{string.Join(" and ", cant)} can't get to {c.wedding.place} on foot from where they are, and won't be there.");
        }

        static void Begin(Hearts.Couple c)
        {
            var spot = c.wedding.Spot; string o = c.wedding.officiant;
            _rite = new Rite { c = c, script = Script(c), next = Time.time + 2f / Hurry, spot = spot, read = o.Length == 0 || !AtSpot(o, spot, 14f) };
            Debug.Log($"[Wedding] begins: {c.a} and {c.b} at {c.wedding.place}; the words by {(_rite.read ? "the card" : o)}");
            if (o.Length > 0 && _rite.read) Card(spot, $"{o} isn't here, so the words are read from the wedding card.");
            Hearts.Share();
        }

        static void Go()
        {
            var r = _rite; var c = r.c;
            if (!AtSpot(c.a, r.spot, Ring * 2.5f) || !AtSpot(c.b, r.spot, Ring * 2.5f)) { Stop(c, $"{(AtSpot(c.a, r.spot, Ring * 2.5f) ? c.b : c.a)} has left"); return; }
            if (r.asking != null)
            {
                // one of the street's people answers for themselves, in their own voice
                var person = Npc.Named(r.asking);
                if (person != null) { if (Time.time >= r.vowAt) { person.SayRite("I do."); Vow(r.asking, true); } return; }
                float waited = Time.time - r.askedAt;
                if (waited > 45f / Hurry && !r.reminded) { r.reminded = true; Hearts.Tell(r.asking, "vow", c.Other(r.asking), "", "Everyone is waiting for your answer: say \"I do\", or answer on your phone."); }
                if (waited > 100f / Hurry) Stop(c, $"{r.asking} gave no answer");
                return;
            }
            if (r.waitLine != null)
            {
                if (Time.time < r.lineBy) return;
                // (whoever was to say it hasn't: the card has it)
                string line = r.waitLine; r.waitLine = null;
                Card(r.spot, line); r.next = Time.time + Read(line);
                return;
            }
            if (Time.time < r.next || r.at >= r.script.Count) return;
            var (kind, text) = r.script[r.at++];
            switch (kind)
            {
                case "line": Speak(r, text); break;
                case "vow:a": case "vow:b":
                {
                    Speak(r, text);
                    r.asking = kind == "vow:a" ? c.a : c.b; r.reminded = false;
                    r.askedAt = Time.time; r.vowAt = Time.time + Read(text) + 1.2f / Hurry;
                    if (Npc.Named(r.asking) == null) Hearts.Tell(r.asking, "vow", c.Other(r.asking), text, "Say \"I do\" (aloud or typed), or answer on your phone.");
                    Hearts.Share();
                    break;
                }
                case "kneel:a": case "kneel:b":
                    Hearts.Tell(kind == "kneel:a" ? c.a : c.b, "ritekneel", kind == "kneel:a" ? c.b : c.a, "", null);
                    r.next = Time.time + 1.7f / Hurry;
                    break;
                case "on:a": case "on:b":
                    Hearts.SecondOn(c, kind == "on:a" ? c.a : c.b);
                    r.next = Time.time + 1.3f / Hurry;
                    break;
                case "rise:a": case "rise:b":
                    Hearts.Tell(kind == "rise:a" ? c.a : c.b, "riterise", kind == "rise:a" ? c.b : c.a, "", null);
                    r.next = Time.time + 0.9f / Hurry;
                    break;
                case "socks":
                    Hearts.Marry(c);
                    foreach (var p in Hearing(r.spot)) Hearts.Tell(p, "cheer", c.a, string.Format(CultureInfo.InvariantCulture, "{0:0.00},{1:0.00},{2:0.00}", r.spot.x, r.spot.y, r.spot.z), null);
                    r.next = Time.time + 2.5f / Hurry;
                    break;
                case "end":
                {
                    int said = 0;
                    foreach (var g in c.wedding.guests.Concat(new[] { c.wedding.officiant }))
                    {
                        var n = Npc.Named(g);
                        if (n == null || !n.AtRite) continue;
                        n.Cheer(said < 3 ? Lore.Cheers[said % Lore.Cheers.Length].Replace("{a}", c.a).Replace("{b}", c.b) : null, 0.6f + said * 1.7f);
                        said++;
                    }
                    Debug.Log($"[Wedding] done: {c.a} and {c.b} are married");
                    Release(c, 25f);
                    _before.Remove(Key(c));
                    _rite = null;
                    Hearts.Share();
                    break;
                }
            }
        }

        /// <summary>The officiant says a line: one of the street's people aloud; a player or companion is handed it to
        /// say (and if they don't, the card has it); with nobody, the card.</summary>
        static void Speak(Rite r, string text)
        {
            string o = r.c.wedding.officiant; var person = r.read ? null : Npc.Named(o);
            if (r.read || !AtSpot(o, r.spot, 16f)) { Card(r.spot, text); r.next = Time.time + Read(text); return; }
            if (person != null) { person.SayRite(text); r.next = Time.time + Read(text) + 0.4f / Hurry; return; }
            Hearts.Tell(o, "read", r.c.a, text, $"Your line: \"{text}\"");
            r.waitLine = text; r.lineBy = Time.time + (Hearts.Kind(o) == "companion" ? 45f : 18f) / Hurry;
        }

        /// <summary>Words that everybody near the spot reads (the wedding card; what stopped it).</summary>
        static void Card(Vector3 spot, string text) { foreach (var p in Hearing(spot)) Hearts.Tell(p, "card", "", "", text); }
        static List<string> Hearing(Vector3 spot)
        {
            var l = new List<string>(); var net = NetGame.Instance;
            if (net == null) return l;
            if (AtSpot(net.playerName, spot, Hear)) l.Add(net.playerName);
            foreach (var o in net.Others) if (o != null && !string.IsNullOrEmpty(o.playerName) && Flat(o.transform.position, spot) <= Hear) l.Add(o.playerName);
            return l;
        }

        /// <summary>Somebody said something (aloud and written down, or typed): the officiant's line, or an answer.</summary>
        public static void Said(string who, string text)
        {
            var r = _rite;
            if (r == null || !Kitchen.Decides) return;
            if (r.waitLine != null && Same(who, r.c.wedding.officiant)) { r.waitLine = null; r.next = Time.time + 1.2f / Hurry; return; }
            if (r.asking == null || !Same(who, r.asking) || Time.time < r.askedAt + 0.5f) return;
            string low = " " + Regex.Replace(text.ToLowerInvariant(), @"[^\p{L}' ]+", " ") + " ";
            if (Regex.IsMatch(low, @"\b(i do not|i don't|i dont|i can't|i cannot|i won't|i will not|no)\b")) Vow(who, false);
            else if (Regex.IsMatch(low, @"\b(i do|i will|yes|of course|always|with all my heart)\b")) Vow(who, true);
        }

        /// <summary>The one being asked answers. What they are told.</summary>
        public static string Vow(string me, bool yes)
        {
            var r = _rite;
            if (!Kitchen.Decides || r == null || r.asking == null || !Same(r.asking, me)) return "Nobody is asking you that just now.";
            if (!yes) { Stop(r.c, $"{me} said no"); return "You stopped the wedding."; }
            Debug.Log($"[Wedding] {me}: I do");
            r.asking = null; r.next = Time.time + 1.4f / Hurry;
            Hearts.Share();
            return "You said: I do.";
        }

        /// <summary>For tests: the time is nearly here.</summary>
        public static void TestSoon(Hearts.Couple c, int seconds) { if (c != null) c.wedding.at = Now + seconds; }

        // ------------------------------------------------------------------ in every game

        public static JObject ToJson() => _rite == null ? null : new JObject { ["a"] = _rite.c.a, ["b"] = _rite.c.b, ["asking"] = _rite.asking };
        public static void FromJson(JObject j) { _riteA = (string)j?["a"]; _riteB = (string)j?["b"]; _asking = (string)j?["asking"]; }

        /// <summary>Something I was told of (Hearts.Local): a waypoint on a wedding I am part of; confetti.</summary>
        public static void Event(string what, string who, string more)
        {
            var me = Media.Radio.LocalPlayer();
            if (NetGame.Headless || me == null || me.aiDriven) return;
            if (what == "invited" || what == "wedding")
            {
                var c = Hearts.Of(who);
                if (c == null || !c.wedding.set) return;
                string name = Same(who, Hearts.Me) || c.Has(Hearts.Me) ? "Your wedding" : $"The wedding of {c.a} and {c.b}";
                foreach (var old in UI.Waypoints.All.Where(w => w.name == name).ToList()) UI.Waypoints.Remove(old, null);
                UI.Waypoints.OnSpot(c.wedding.Spot, name, false);
            }
            else if (what == "cheer")
            {
                var p = (more ?? "").Split(',');
                if (p.Length != 3) return;
                var spot = new Vector3(float.Parse(p[0], CultureInfo.InvariantCulture), float.Parse(p[1], CultureInfo.InvariantCulture), float.Parse(p[2], CultureInfo.InvariantCulture));
                var rng = new System.Random(Mathf.RoundToInt(spot.x * 31f + spot.z * 17f));
                for (int i = 0; i < 4; i++)
                {
                    float a = i * Mathf.PI / 2f + 0.6f;
                    Games.Confetti.Burst(spot + new Vector3(Mathf.Cos(a) * 2.2f, 0.4f, Mathf.Sin(a) * 2.2f), (Vector3.up * 3f - new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a))).normalized, 24f, 9f, 90, rng);
                }
                foreach (var w in UI.Waypoints.All.Where(w => w.name == "Your wedding" || (w.name ?? "").StartsWith("The wedding of ", StringComparison.Ordinal)).ToList()) UI.Waypoints.Remove(w, null);
            }
        }
    }
}
