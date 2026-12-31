using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Love;
using UnityEngine;

namespace Together.Build
{
    /// <summary>
    /// One of the street's people and their heart (Love/Hearts.cs): being asked to marry somebody (their own mind
    /// answers, once the two are close; with no mind, how close they are answers for them), knowing that they are
    /// engaged or married and to whom, being glad to see the one they married, walking to a wedding they are part of
    /// and saying its words, and moving house when the two live together.
    /// </summary>
    public partial class Npc
    {
        string _proposedBy; float _proposedAt;

        /// <summary>Somebody has asked them to marry (Hearts.Ask, which has already seen that the two are close).</summary>
        public void Proposed(string from)
        {
            _proposedBy = from; _proposedAt = Time.time;
            float close = Hearts.Close(from, Name);
            Note($"[{from} has gone down on one knee in front of you, holding out a {SockLook.Word(Hearts.ColorOf(from))} sock, and asked you to marry them. You two are {Hearts.Tier(close)}. It is yours alone to decide; answer with answer_proposal.]");
            bool mind = who.talks && Time.time >= _mindDownUntil;
            if (mind)
            {
                if (!Engaged) Debug.Log($"[People] {Name}: {from} has asked them to marry: their mind wakes");
                _talkingWith = from; _talkingUntil = Time.time + 60f;
                _engagedWith = from; _engagedUntil = Time.time + EngagedFor;
                _answer = true; _go = true;
            }
            StartCoroutine(AnswerByHeart(from, mind ? 50f : 2.5f));
        }

        /// <summary>No mind, or a mind that hasn't answered in time: how close the two are answers.</summary>
        IEnumerator AnswerByHeart(string from, float after)
        {
            yield return new WaitForSeconds(after / Hurry);
            while (_thinking) yield return null;
            if (this == null || _proposedBy != from) yield break;
            bool yes = Hearts.Close(from, Name) >= 75f;
            GiveAnswer(yes, yes ? "Yes. Yes, I will." : "I'm fond of you, but I'm not ready for that. Ask me again another day.", true, null);
        }

        string GiveAnswer(bool yes, string words, bool stock, string color)
        {
            string from = _proposedBy;
            if (from == null) return "nobody is waiting for an answer from you";
            _proposedBy = null;
            words = Clean(words ?? "");
            if (words.Length > 0) Say(words, stock);
            if (_body != null) _body.SetFace(yes ? "happy" : "sad", 6f);
            if (Net.InRoom) Net.SendEnvelope(Together.Net.NetGame.Everyone, "npc.face", who.num + "|" + (yes ? "happy" : "sad"));
            Hearts.Answer(Name, yes, words, color);
            if (yes) Remember($"{from} asked me to marry them, and I said yes.");
            return yes ? $"you said yes: you and {from} are engaged to be married" : $"you said no to {from}";
        }

        /// <summary>The tools of the heart: one they have only while somebody waits for their answer, and one only
        /// while they are engaged or married (theirs to end, if their own mind chooses).</summary>
        System.Collections.Generic.IEnumerable<JObject> HeartTools()
        {
            if (_proposedBy != null)
                yield return Fn("answer_proposal", $"Give {_proposedBy} your answer to their proposal of marriage. It is yours alone to decide: say yes only if you want to be married to them.", ("answer", "'yes' or 'no'"), ("words", "what you say to them as you answer, one or two short sentences"), ("color", "with a yes: the color of the sock you give them in return, as a plain word such as green, pink or navy (leave empty to keep the color you have)"));
            var c = Hearts.Of(Name);
            if (c != null)
                yield return Fn("end_marriage", c.Married ? $"End your marriage to {c.Other(Name)}. A grave thing, and yours to choose: only if you truly no longer want to be married to them, never in a passing mood or as a joke." : $"Call off your engagement to {c.Other(Name)}. Only if you truly no longer want to marry them.", ("words", "what you say to them as you do it, one or two short sentences"));
        }

        string DoEndMarriage(JObject a)
        {
            var c = Hearts.Of(Name);
            if (c == null) return "you aren't engaged or married";
            string other = c.Other(Name); bool was = c.Married;
            string words = Clean((string)a["words"] ?? "");
            if (words.Length > 0) Say(words);
            if (_body != null) _body.SetFace("sad", 8f);
            Hearts.End(Name, words);
            return was ? $"you have ended your marriage to {other}" : $"you have called off your engagement to {other}";
        }

        string DoProposal(JObject a)
        {
            string ans = ((string)a["answer"] ?? "").Trim().ToLowerInvariant();
            if (!ans.StartsWith("y") && !ans.StartsWith("n")) return "answer 'yes' or 'no'";
            return GiveAnswer(ans.StartsWith("y"), (string)a["words"], false, (string)a["color"]);
        }

        /// <summary>News of their own heart from the book: kept for the next time they think.</summary>
        public void HeartNews(string what, string who, string more, string said)
        {
            switch (what)
            {
                case "kneel": if (!Walking) Emote("kneel"); return;
                case "ritekneel": if (!Walking) Emote("kneel"); return;
                case "riterise": Emote("stand"); return;
                case "refused": case "engaged": case "married": case "off": case "divorced": case "wedding": case "invited": case "said": case "home":
                    if (said != null) Note("[" + said + "]");
                    if (what == "married") Remember($"I married {who} today.");
                    if (what == "divorced") Remember($"{who} and I are no longer married.");
                    return;
            }
        }

        /// <summary>What their mind is told about their heart (part of who and where they are).</summary>
        string HeartWords()
        {
            var sb = new System.Text.StringBuilder();
            var c = Hearts.Of(Name);
            if (c != null)
            {
                string other = c.Other(Name);
                if (c.Married) sb.Append($"\n- You are married to {other} (since {c.since}); you are their {c.Call(Name)}, they are your {c.Call(other)}. You love them, and it shows in small ways: you are glad to see them, you ask after their day, you remember what matters to them.{(!c.Home ? "" : LivesBig ? $" You live together, at the big house: it is your home now as much as {other}'s." : $" You live together: your house is {other}'s too, and they come and go as they please.")}{(c.Money ? " You share your money." : "")}{Socks.ForMind(Name)}");
                else sb.Append($"\n- You are engaged to be married to {other} (since {c.since}). " + (c.wedding.set ? $"The wedding is {Wedding.When(c)}: {c.wedding.place}." : "The wedding isn't set yet.") + Socks.ForMind(Name).TrimEnd());
            }
            string with = _engagedWith ?? _talkingWith;
            if (with != null && (c == null || !c.Has(with))) sb.Append($"\n- You and {with} are {Hearts.Tier(Hearts.Close(with, Name))}.");
            if (_proposedBy != null) sb.Append($"\n- {_proposedBy} has just asked you to marry them and waits for your answer (answer_proposal). Say yes only if you truly want to.");
            if (c != null || _proposedBy != null) sb.Append("\n- " + Lore.ForMinds);
            return sb.ToString();
        }

        // ------------------------------------------------------------------ the one they live with

        /// <summary>The one they are married to and live with (null: nobody). Their house is that one's too: its doors
        /// open for them, and they come and go without being a visitor.</summary>
        string HouseMate { get { var c = Hearts.Of(Name); return c != null && c.Home ? c.Other(Name) : null; } }

        /// <summary>Is the one they live with at one of their doors (so it opens for them)?</summary>
        bool MateAtDoor(List<Body> people)
        {
            string mate = HouseMate;
            if (mate == null) return false;
            foreach (var b in people)
            {
                if (b.at == null || !Hearts.Same(b.name, mate)) continue;
                foreach (var d in HomeDoors) if (d != null && FlatDistance(b.at.position, d.Doorway) < 3.5f) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ glad to see the one they married

        float _spouseSeenAt = -999f, _spouseHelloAt = -999f, _heartAt;

        void HeartTick()
        {
            if (!Decides || Time.time < _heartAt) return;
            _heartAt = Time.time + 1.5f;
            if (!Present) return;
            string spouse = Hearts.SpouseOf(Name);
            if (spouse == null) return;
            var at = Hearts.At(spouse);
            bool near = at != null && Mathf.Abs(at.Value.y - _pos.y) < 2f && FlatDistance(at.Value, _pos) < 6f;
            if (!near) return;
            bool apart = Time.time - _spouseSeenAt > 300f;
            _spouseSeenAt = Time.time;
            if (!apart || Time.time - _spouseHelloAt < 600f || Engaged || _thinking || _riteAt != null || Time.time - _spokeAt < 12f) return;
            _spouseHelloAt = Time.time;
            _lookAfter = at.Value + Vector3.up * 1.4f;
            if (!Walking) Emote("wave");
            Say(Lore.Hello[UnityEngine.Random.Range(0, Lore.Hello.Length)].Replace("{name}", spouse), true);
        }

        // ------------------------------------------------------------------ a wedding they are part of

        Vector3? _riteAt; float _riteUntil;

        /// <summary>Their day waits: they are at a wedding (or on the way to one).</summary>
        bool RiteHolds => _riteAt != null && Time.time < _riteUntil;
        /// <summary>Standing where they were asked to stand.</summary>
        public bool AtRite => _riteAt != null && !Walking && FlatDistance(_pos, _riteAt.Value) < 3f;

        /// <summary>Sets off for their place at a wedding and stays there. False: there is no way there on foot.</summary>
        public bool Attend(Vector3 at, Vector3 look, float seconds)
        {
            if (!Present || _atTable || OutThere || _far != null) return false;
            if (UnityEngine.AI.NavMesh.SamplePosition(at, out var floor, 3f, UnityEngine.AI.NavMesh.AllAreas)) at = floor.position;      // (where they can really stand)
            if (FlatDistance(_pos, at) > 0.6f && !HandGo(at, look, false, "a wedding")) return false;
            _riteAt = at; _riteUntil = Time.time + seconds; _quietArrival = true; _lookAfter = look;
            Debug.Log($"[People] {Name} sets off for a wedding: {FlatDistance(_pos, at):0.0} m");
            return true;
        }
        /// <summary>The wedding is over (or off): back to their day, after a moment.</summary>
        public void AttendOver(float after = 0f)
        {
            if (_riteAt == null) return;
            if (after > 0f) { _riteUntil = Mathf.Min(_riteUntil, Time.time + after); return; }
            _riteAt = null; _routineAt = Time.time + 1f;
        }

        /// <summary>A line of the ceremony, aloud in their own voice.</summary>
        public void SayRite(string text) { if (Present) Say(text, true); }

        /// <summary>Glad for the two who have just married.</summary>
        public void Cheer(string words, float after) => StartCoroutine(Cheering(words, after));
        IEnumerator Cheering(string words, float after)
        {
            yield return new WaitForSeconds(after / Hurry);
            if (this == null || !Present) yield break;
            if (_body != null) _body.SetFace("happy", 8f);
            if (!Walking) Emote(UnityEngine.Random.value < 0.5f ? "jump" : "wave");
            if (words != null) Say(words, true);
        }

        // ------------------------------------------------------------------ living together

        /// <summary>They live somewhere else from now on (the host's own record of them is kept, as the People screen keeps it).</summary>
        public void MoveHome(string place)
        {
            if (!Decides || who == null || who.home == (place ?? "")) return;
            who.home = place ?? "";
            NpcDoc.Commit();
            _homeAt = 0;
            MapDirty();      // (the big house is in the map only while somebody lives there)
            Note($"[You live at {NpcDoc.PlaceName(who.home)} now.]");
            Debug.Log($"[People] {Name} lives at {NpcDoc.PlaceName(who.home)} now");
        }
    }
}
