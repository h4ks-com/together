using Newtonsoft.Json.Linq;
using Together.Avatars;
using Together.Build;
using Together.Net;
using UnityEngine;

namespace Together.Cooking
{
    /// <summary>Whose hands did it: each thing that happens in a kitchen is seen done by whoever did it, in every game. My own
    /// hands start at once, before the game that decides has answered.</summary>
    public partial class Kitchen
    {
        static bool _ahead;      // (being shown before the answer has come)

        /// <summary>The body of whoever did it: a player, a companion, one of the staff, the diner this plate stands before.</summary>
        static AvatarBody BodyOf(int by, bool mine, Vector3 at)
        {
            var net = NetGame.Instance; if (net == null || NetGame.Headless) return null;
            if (mine) return net.MyBody;
            if (Together.Build.NpcDoc.IsPerson(by)) { var n = Together.Build.Npc.ByNum(by); return n != null ? n.BodyNow : null; }
            if (by >= 0) { foreach (var o in net.Others) if (o != null && o.id == by) return o.body; return null; }
            return null;
        }

        /// <summary>The one sitting at this plate.</summary>
        static AvatarBody Sitting(Vector3 plate)
        {
            AvatarBody best = null; float least = 0.85f;
            foreach (var b in AvatarBody.All)
            {
                if (b == null || !b.seated || b.mine) continue;
                var d = plate - b.transform.position; if (Mathf.Abs(d.y) > 1.2f) continue; d.y = 0f;
                float far = d.magnitude; if (far < least && Vector3.Dot(b.Stands * Vector3.forward, d) > 0.4f * far) { least = far; best = b; }
            }
            return best;
        }

        /// <summary>The front of a thing as somebody standing there would touch it: a hand's breadth under its top edge.</summary>
        static Vector3 Front(Placed p, AvatarBody body)
        {
            var b = p.Bounds; var to = body.transform.position - b.center; to.y = 0f;
            float y = Mathf.Min(b.max.y - Mathf.Min(0.06f, b.extents.y * 0.6f), b.min.y + 0.87f);
            var on = b.ClosestPoint(new Vector3(body.transform.position.x, y, body.transform.position.z)); var mid = new Vector3(b.center.x, y, b.center.z);
            // (not right at its corner: some of the way in along its front)
            return on + Vector3.ProjectOnPlane(mid - on, to.sqrMagnitude > 1e-4f ? to.normalized : Vector3.forward) * 0.5f;
        }
        static Vector3 Over(Placed p, Vessel v) { var b = p.Bounds; var f = v != null ? v.FloorPoint : b.center; return new Vector3(f.x, v != null ? Mathf.Min(b.max.y, f.y + 0.12f) : b.max.y, f.z); }

        static AvatarBody Shown(string t, string k, string text, int by, bool mine, Vector3 at, Placed p, Vessel vessel)
        {
            // (mine were shown the moment I pressed)
            if (mine && !Decides && !_ahead && Foreseen(t)) return null;
            var body = by == -1 && p != null && (t == "bite" || t == "ate") ? Sitting(p.transform.position) : by >= 0 ? BodyOf(by, mine, at) : null;
            if (body == null) return null;
            switch (t)
            {
                case "add": case "serve": case "tipin": case "baste": if (p != null) Doing.Give(body, Over(p, vessel), p); break;
                case "binin": case "bag": Doing.Give(body, p != null ? Over(p, null) : at); break;
                case "pour": if (text != null || p != null) Doing.Give(body, at - Vector3.up * 0.12f); else Doing.Fill(body, at); break;
                case "kettle":
                    if (text == "pour") { if (p != null) Doing.Give(body, Over(p, vessel), p); }
                    else if (text == "on") { if (p != null) Doing.Press(body, Front(p, body)); }
                    else if (text == "fill") { var s = SinkBy(at); if (s != null) Doing.Fill(body, s.Spout); }
                    break;
                case "coffee": if (p != null) { if (text == "grounds") Doing.Give(body, Over(p, null)); else if (text != "done") Doing.Press(body, Front(p, body)); } break;
                case "toast": case "rice": case "mix": case "micro": if (p != null && text != "done" && text != "pop" && text != "spark" && text != "burning") Doing.Press(body, Front(p, body)); break;
                case "ringon": case "ringoff": Doing.Press(body, p != null ? Front(p, body) : Vector3.MoveTowards(at, new Vector3(body.transform.position.x, at.y, body.transform.position.z), 0.27f)); break;
                case "tap": Doing.Press(body, at + Vector3.up * 0.03f); break;
                case "chop": if (vessel != null && p != null) Doing.Scrub(body, p); break;      // (carving: a hand steadying the joint, one going to and fro)
                case "scrub": case "clean": Doing.Scrub(body, p); break;
                case "bite": case "ate": if (vessel != null) Doing.Eat(body, vessel, p); else Doing.Sip(body, p, true); break;
                case "sip": case "drank": Doing.Sip(body, p, false); break;
                case "built": Doing.Press(body, at); break;
                case "carry": Doing.Carry(body, p, true); break;
                case "carried": Doing.Carry(body, p, false); break;
                case "wash": Doing.Wash(body, p, SinkBy(body.transform.position), 2.5f); break;
            }
            return body;
        }

        static Sink SinkBy(Vector3 at)
        {
            Sink best = null; float least = 2f * 2f;
            foreach (var s in Sink.All) { if (s == null) continue; float d = (s.transform.position - at).sqrMagnitude; if (d < least) { least = d; best = s; } }
            return best;
        }

        /// <summary>What a guest's own hands do without waiting for the host.</summary>
        static bool Foreseen(string t) => t == "chop" || t == "stir" || t == "scrub" || t == "clean" || t == "pound" || t == "bite" || t == "ate" || t == "sip" || t == "drank" || t == "ringon" || t == "ringoff" || t == "tap";

        static void Ahead(string act, JObject a)
        {
            string k = (string)a["k"], t = null;
            switch (act)
            {
                case "chop": k = (string)a["f"]; t = act; break;
                case "eatraw": k = (string)a["f"]; t = "bite"; break;
                case "stir": case "scrub": case "pound": t = act; break;
                case "bite": t = Thing(k, out var cup) && cup.GetComponent<Vessel>() is Vessel v && v.ForDrink ? "sip" : "bite"; break;
                case "ring": k = (string)a["c"]; t = "ringon"; break;
                case "tap": k = (string)a["s"]; t = act; break;
            }
            if (t == null) return;
            _ahead = true;
            try { var p = Where(k, out var at); var vessel = p != null ? p.GetComponent<Vessel>() : null; Tools(t, at, p, vessel, Shown(t, k, null, 0, true, at, p, vessel)); }
            finally { _ahead = false; }
        }

        /// <summary>The knife, the spoon and the pestle go with the hands. False: there was no such tool (its sound is still to be made).</summary>
        static bool Tools(string t, Vector3 at, Placed p, Vessel vessel, AvatarBody body)
        {
            switch (t)
            {
                case "chop": { bool on = false; if (p != null) foreach (var b in ChopBoard.All) if (b != null && b.Holds(p)) { b.Stroke(at, body); on = true; } return on; }
                case "stir": if (vessel == null) return false; vessel.StirShow(body); return true;
                case "scrub": case "clean": if (vessel == null) return false; vessel.ScrubShow(); return true;
                case "pound": return vessel != null && vessel.PoundShow(body);
            }
            return false;
        }

        static Placed Where(string k, out Vector3 at)
        {
            at = Vector3.zero;
            if (k != null && Placed.All.TryGetValue(k, out var p) && p != null) { at = p.Bounds.center; return p; }
            foreach (var c in Cooker.All) if (c != null && c.Key == k) at = c.transform.position + Vector3.up * 0.9f;
            foreach (var s in Sink.All) if (s != null && s.Key == k) at = s.Spout;
            return null;
        }
    }
}
