using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using Together.Animals;
using Together.Build;
using Together.Fly;
using Together.Net;
using Together.Wear;
using Together.World;
using UnityEngine;

namespace Together.AI
{
    /// <summary>
    /// Where she knows people to be, and how she knows it: what her own eyes show her (not through walls, hills and clouds,
    /// not from miles off, not behind her back), a voice she hears, where she last saw somebody, or the map on her phone, if
    /// she looks at it. (Before, she was simply told where everybody was, wherever that might be, and said she could see them.)
    /// </summary>
    public partial class AiAgent
    {
        sealed class Whereabouts
        {
            public bool sees;                                                          // she has them before her eyes
            public float lineAt = -1e6f, seenAt = -1e6f, knownAt = -1e6f, saidAt = -1e6f;
            public string how;                                                         // how she knows the place: saw, heard, map; null: she doesn't
            public Vector3 at;
        }
        readonly Dictionary<byte, Whereabouts> _whereabouts = new Dictionary<byte, Whereabouts>();
        Whereabouts Of(byte id) { if (!_whereabouts.TryGetValue(id, out var w)) _whereabouts[id] = w = new Whereabouts(); return w; }

        bool InSight(byte id) => _whereabouts.TryGetValue(id, out var w) && w.sees;
        bool InSight(Target t) => t != null && t.kind == "person" && InSight(t.id);

        // ------------------------------------------------------------------ her eyes

        /// <summary>How far off she makes out who somebody is: by day, at dusk, by night, and less in mist, snow or blown sand.</summary>
        float EyesReach()
        {
            var me = _me.transform.position; if (Indoors(me) || HousePlan.At(me) != null) return 110f;
            string m = _net.MoodNow; var s = Weather.At(me, m == "night" || m == "eerie" ? 1 : 0);
            return (m == "night" || m == "eerie" ? 38f : m == "dusk" ? 75f : 110f) * (1 - 0.7f * Mathf.Clamp01(Mathf.Max(s.mist, s.snow, s.sand)));
        }

        /// <summary>Does she see this person from where she stands, this moment?</summary>
        bool Sees(RemotePlayer rp, Whereabouts w)
        {
            if (_asleep || Wearables.Unseen(rp.id)) return false;      // (the fox ring)
            Vector3 eyes = _me.EyePoint, head = rp.HeadAnchor.position, feet = rp.transform.position; float far = Vector3.Distance(eyes, head);
            if (far < 0.9f) return true;
            if (far > EyesReach() * Mathf.Clamp(rp.size, 0.3f, 5f)) return false;
            // behind her: only somebody she has had before her eyes just now
            if (far > 5f && Time.time - w.seenAt > 10f && Vector3.Angle(Quaternion.Euler(0, _me.Yaw, 0) * Vector3.forward, Flat(head - eyes)) > 105f) return false;
            return Clear(eyes, head, rp) || Clear(eyes, Vector3.Lerp(feet, head, 0.62f), rp);
        }

        static readonly RaycastHit[] _inTheWay = new RaycastHit[64];

        /// <summary>Can one see from one spot to the other? Walls, shut doors, furniture, hills and thick cloud are in the way;
        /// glass, people and animals, what somebody carries, wears or rides, and trams with their windows all round are not.</summary>
        bool Clear(Vector3 a, Vector3 b, RemotePlayer them = null, Transform it = null)
        {
            var d = b - a; float far = d.magnitude; if (far < 0.35f) return true; d /= far;
            if (Stops(a, d, far - 0.08f, them, it) || Stops(b, -d, far - 0.08f, them, it)) return false;      // (a one-sided surface only stops a ray one way)
            return (far < 12f || !Hill(a, b)) && SkyTown.Through(a, b) > 0.2f;
        }

        bool Stops(Vector3 from, Vector3 way, float far, RemotePlayer them, Transform it)
        {
            int n = Physics.RaycastNonAlloc(from, way, _inTheWay, far, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = _inTheWay[i].collider;
                if (c is CharacterController || c.transform.IsChildOf(_me.transform) || c.GetComponentInParent<RemotePlayer>() != null || c.GetComponentInParent<Npc>() != null || c.GetComponentInParent<Creature>() != null || c.GetComponentInParent<Craft>() != null) continue;
                if (it != null && (c.transform.IsChildOf(it) || it.IsChildOf(c.transform))) continue;
                string s = c.name; if (Says(s, "glass") || Says(s, "window") || Says(s, "pane")) continue;
                var p = c.GetComponentInParent<Placed>(); if (p == null) return true;
                if (them != null && (p.key == them.carrying || p.key == them.rideKey || p.key == them.trickKey) || WornThings.On(p) || _me.Riding != null && _me.Riding.placed == p) continue;
                var z = p.Bounds.size; if (Mathf.Max(z.x, z.y, z.z) > 0.35f) return true;      // (a cup on a table hides nobody)
            }
            return false;
        }
        static bool Says(string s, string word) => s.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0;

        /// <summary>Does the land itself rise between two places? (Asked of its heights: far off there is nothing of it to bump into.)</summary>
        static bool Hill(Vector3 a, Vector3 b)
        {
            float Over(Vector3 p) { float g = Ground.Height(PlanDoc.Plan(p)); return float.IsNaN(g) ? 1e6f : p.y - g; }
            bool below = Over(a) < -1f; if (below != Over(b) < -1f) return true; if (below) return false;      // (one under the ground and one above it; both under it: walls see to that)
            int n = Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(a, b) / 4f), 2, 48);
            for (int i = 1; i < n; i++) if (Over(Vector3.Lerp(a, b, i / (float)n)) < 0f) return true;
            return false;
        }

        /// <summary>Twice a second: whom she sees, and who comes into her sight out of doors.</summary>
        void LookAbout()
        {
            foreach (var rp in _net.Others)
            {
                if (rp == null) continue; var w = Of(rp.id); bool was = w.sees; float now = Time.time, since = now - w.seenAt;
                if (Sees(rp, w)) w.lineAt = now; w.sees = now - w.lineAt < 1.6f && !_asleep;
                if (w.sees) { w.seenAt = w.knownAt = now; w.at = rp.transform.position; w.how = "saw"; }
                else if (_follow != null && _follow.id == rp.id && OnMap(rp.id)) { w.knownAt = now; w.at = rp.transform.position; w.how = "map"; }      // (going after somebody out of sight: by the map in her hand)
                if (!w.sees || was || since < 25f || now - w.saidAt < 90f || _follow != null && _follow.id == rp.id || Indoors(_me.transform.position)) continue;
                w.saidAt = now; Observe($"{_net.NameOf(rp.id) ?? rp.playerName} has come into sight, {Off(Vector3.Distance(rp.transform.position, _me.transform.position))} from you, {Side(rp.transform.position)}", since > 180f ? 2 : 1);
            }
        }

        // ------------------------------------------------------------------ what she makes of it

        bool Indoors(Vector3 w) => RoomStruct(w) != null;

        /// <summary>A spot in words with its own small word before it: "in the kitchen (ground floor)", "by the beach", "up on the moor".</summary>
        string WhereIs(Vector3 w)
        {
            var p = ToHouse(w);
            foreach (var r in _rooms) if (p.x >= r.x0 && p.x <= r.x1 && p.y >= r.y0 && p.y <= r.y1 && p.z >= r.z - 0.4f && p.z < r.z + r.h - 0.2f) return "in the " + RoomOf(w);
            return StreetWhere(w);
        }

        /// <summary>How far, as somebody says it who goes by eye: to the hand's breadth close by, in round numbers further off.</summary>
        static string Off(float d) => d < 10f ? $"{d:0.0} m" : d < 100f ? $"about {Mathf.Round(d / 5f) * 5f:0} m" : d < 1000f ? $"about {Mathf.Round(d / 50f) * 50f:0} m" : $"about {d / 1000f:0.0} km";

        string Side(Vector3 at)
        {
            var d = at - _me.transform.position; float a = Vector3.SignedAngle(Quaternion.Euler(0, _me.Yaw, 0) * Vector3.forward, Flat(d), Vector3.up), b = Mathf.Abs(a);
            return (b < 45f ? "in front of you" : b > 135f ? "behind you" : a > 0 ? "to your right" : "to your left") + (d.y > 5f ? $", {d.y:0} m higher up" : d.y < -5f ? $", {-d.y:0} m lower down" : "");
        }

        static string Ago(float s) => s < 20f ? "just now" : s < 90f ? "a minute ago" : s < 3300f ? $"{Mathf.RoundToInt(s / 60f)} minutes ago" : "over an hour ago";

        /// <summary>Where somebody is whom she doesn't see, as far as she knows.</summary>
        string LastKnown(Target t)
        {
            var w = Of(t.id); string ago = Ago(Time.time - w.knownAt);
            return w.how == null ? "you don't know where they are" : w.how == "saw" ? $"you last saw them {ago}, {WhereIs(w.at)}" : w.how == "heard" ? $"you heard their voice {ago}, {WhereIs(w.at)}" : $"the map on your phone showed them {ago}, {WhereIs(w.at)}";
        }

        /// <summary>The people part of what she is told: whom she sees, and who else is about.</summary>
        string PeopleLines(List<Target> people)
        {
            if (people.Count == 0) return "Nobody else is about.\n";
            var sb = new StringBuilder(); var seen = people.Where(InSight).OrderBy(p => p.dist).ToList(); var not = people.Where(p => !InSight(p)).ToList();
            sb.Append(seen.Count == 0 ? "You can't see anybody from here.\n" : "People you can see:\n");
            foreach (var p in seen)
            {
                var rp = p.transform.GetComponent<RemotePlayer>(); var at = p.transform.position;
                string doing = rp == null ? "there" : p.dist < 45f ? Activity(rp) : RidingWords(rp) ?? CraftWords(rp) ?? SwimmingWords(rp) ?? "too far off to make out what they are doing";
                sb.Append($"- {p.name} ({Knows(p.name)}): {WhereIs(at)}, {Off(p.dist)} from you{(p.dist > 4f ? ", " + Side(at) : "")}, {doing}\n");
            }
            if (not.Count > 0)
            {
                sb.Append("In this world too, but out of your sight (you don't see them, nor what they are doing: never say that you do):\n");
                foreach (var p in not) sb.Append($"- {p.name} ({Knows(p.name)}): {LastKnown(p)}{(Hiding(p.name) ? ". They are hiding from you: look for them, no map" : "")}\n");
            }
            return sb.ToString();
        }

        /// <summary>How far off a voice is, for the line that says who spoke.</summary>
        string VoiceOff(Transform from, float dist)
        {
            var rp = from != null ? from.GetComponent<RemotePlayer>() : null; if (rp == null || InSight(rp.id)) return $"{dist:0.0} m away";
            return dist < 5f ? "out of your sight, but close by" : dist < 16f ? "out of your sight, somewhere near" : "out of your sight, some way off";
        }

        /// <summary>A voice gives away where somebody is.</summary>
        void VoiceFrom(Transform from)
        {
            var rp = from != null ? from.GetComponent<RemotePlayer>() : null; if (rp == null) return; var w = Of(rp.id); if (w.sees) return;
            w.at = from.position; w.knownAt = Time.time; w.how = "heard";
        }

        // ------------------------------------------------------------------ going to somebody

        /// <summary>Where she takes a thing or a person to be: somebody she sees, where they are; anybody else, where she last knew them.</summary>
        Vector3 PlaceOf(Target t) => t.kind != "person" || t.transform == null ? t.point : !_whereabouts.TryGetValue(t.id, out var w) || w.sees || w.how == null ? t.transform.position : w.at;

        static bool OnMap(byte id) => !NameRule.Hidden(id) && !Wearables.Unseen(id);

        /// <summary>Can she set out for somebody? She sees them, or knows where they were a little while ago; or they have just
        /// asked her to come, and then she looks them up on her phone's map as anybody would. Else: why not.</summary>
        bool KnowsWay(Target t, out string no)
        {
            no = null; if (t.kind != "person" || t.transform == null) return true; var w = Of(t.id); if (w.sees) return true;
            if (string.Equals(_calledBy, t.name, StringComparison.OrdinalIgnoreCase) && Time.time - _calledAt < 180f && OnMap(t.id)) { LookUp(t); return true; }
            if (w.how != null && Time.time - w.knownAt < 300f) return true;
            no = $"you can't go to {t.name}: {LastKnown(t)}. " + (Hiding(t.name) ? "They are hiding from you: go to places, look around, call out, ask for a hint" : "Look for them, call out, text or call them, or look at the map on your phone (find_on_map)");
            return false;
        }
        void LookUp(Target t) { var w = Of(t.id); w.at = t.transform.position; w.knownAt = Time.time; w.how = "map"; }

        /// <summary>What she is told when a walk is over.</summary>
        string Arrived(Target t) { if (t.kind != "person" || t.transform == null) return "you are at " + t.name; LookAbout(); return InSight(t) ? "you are at " + t.name : NotThere(t); }
        /// <summary>She has come to where she took somebody to be, and doesn't see them there.</summary>
        string NotThere(Target t) { var w = Of(t.id); string where = WhereIs(w.at); w.how = null; return $"you got to where you last knew {t.name} to be ({where}), but you can't see them there"; }

        static IEnumerable<JObject> SightTools() => new[]
        {
            Fn("find_on_map", "Look on your phone's map for somebody who is out of your sight, because they want you to come or you want to meet them. (Not when they are hiding from you: that is cheating.)", ("person", "their name")),
        };

        string FindOnMap(string who)
        {
            string want = who.ToLowerInvariant(); var t = People().FirstOrDefault(p => want.Length > 0 && (p.name.ToLowerInvariant().Contains(want) || want.Contains(p.name.ToLowerInvariant())));
            if (t == null) return $"there is nobody called \"{who}\" on the map";
            if (InSight(t)) return $"you don't need the map: you can see {t.name}, {Off(t.dist)} from you, {Side(t.transform.position)}";
            if (Hiding(t.name)) return $"that would be cheating: {t.name} is hiding from you. Look for them yourself: go to places, look around, call out, ask for a hint";
            if (!OnMap(t.id)) return $"{t.name} isn't on the map just now";
            LookUp(t); return $"on the map {t.name} is {WhereIs(t.transform.position)}, {Off(t.dist)} from you. (That is only the map: you still can't see them. walk_to or follow takes you there.)";
        }

        // ------------------------------------------------------------------ being called, and hide and seek

        static readonly Regex CallsHer = new Regex(@"\b(come (here|over|to|up|down|back|along|with|and|join|meet|quick|now|on|see|visit)|come[,!.]|over here|follow me|meet me|join me|bring (me|it|that|us)|fetch|i need you|where are you|found me|i give up|you win|game over)\b", RegexOptions.IgnoreCase);
        static readonly Regex HidesFromHer = new Regex(@"\b(hide[ -]?(and|n|&)[ -]?(go[ -]?)?seek|hiding|i'?ve hidden|i hid|find me|can you see me|guess where|where am i|secret (place|spot|hide ?out|den|location)|no (cheating|peeking|peeping))\b", RegexOptions.IgnoreCase);
        string _calledBy; float _calledAt = -1e6f; readonly Dictionary<string, float> _hides = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Did they say they are hiding from her, not long ago? Then the map is no way to find them.</summary>
        bool Hiding(string who)
        {
            if (who == null || !_hides.TryGetValue(who, out var at) || Time.time - at > 2400f) return false;
            foreach (var rp in _net.Others) if (rp != null && string.Equals(_net.NameOf(rp.id) ?? rp.playerName, who, StringComparison.OrdinalIgnoreCase)) return Of(rp.id).seenAt < at + 60f;      // (found since then: the game is over)
            return true;
        }

        /// <summary>What somebody said or wrote to her, for this: do they want her to come, or are they hiding?</summary>
        void ToldBy(string who, string words)
        {
            if (string.IsNullOrEmpty(who) || IsCompanion(who)) return;
            if (HidesFromHer.IsMatch(words)) { _hides[who] = Time.time; if (_calledBy == who) _calledBy = null; }
            else if (CallsHer.IsMatch(words)) { _hides.Remove(who); _calledBy = who; _calledAt = Time.time; }
        }
        /// <summary>The same for a note on her phone ("Ann texted you: ...").</summary>
        void ToldInWriting(string note)
        {
            foreach (var rp in _net.Others) { string n = rp != null ? _net.NameOf(rp.id) ?? rp.playerName : null; if (n != null && note.StartsWith(n, StringComparison.OrdinalIgnoreCase)) { ToldBy(n, note.Substring(n.Length)); return; } }
        }
    }
}
