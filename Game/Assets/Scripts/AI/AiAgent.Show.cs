using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Together.Fireworks;
using UnityEngine;
using UnityEngine.AI;
using Display = Together.Fireworks.Display;

namespace Together.AI
{
    /// <summary>
    /// Fireworks, for a companion: she is told when a show begins and what is in the sky, can go out and watch, and lights or ends one when somebody asks.
    /// With nothing else to do she goes by herself; whatever she was asked to do comes first.
    /// </summary>
    public partial class AiAgent
    {
        static IEnumerable<JObject> FireTools() => new[]
        {
            Fn("fireworks", "Fireworks. watch: go out to a good spot and look up at the show that is on. light: walk to the nearest box of fireworks and light it (only when somebody asks you to, or everybody agrees). stop: end the show that is on (only when somebody asks). list: the names of the shows there are.",
                ("do", "watch, light, stop or list"), ("show", "for light: the show's name, or empty for the one the box was last used for")),
        };

        Show _fire; bool _skyWatch, _fireAsked; float _fireAt, _fireTold;

        /// <summary>For her own picture of what goes on.</summary>
        string FireWords()
        {
            if (Display.Playing != null) { string sky = FireThings.InTheSky(); bool inside = Indoors(_me.transform.position); return $" A fireworks show is on: {FireThings.OnNow()}.{(sky != null ? $" In the sky now: {sky}." : "")}{(_skyWatch ? " You are watching it." : inside ? " You are indoors and only hear it: fireworks (do: watch) takes you out to see it." : "")}"; }
            var box = FireBox.Near(_me.transform.position, 25f); return box != null ? $" A {box.Called} stands near you." : "";
        }

        void FireTick()
        {
            var s = Display.Playing;
            if (s != _fire)
            {
                bool saw = _skyWatch; if (_skyWatch) { _skyWatch = false; _lookPoint = Vector3.zero; } var was = _fire; _fire = s; _fireAt = Time.time; _fireAsked = false; _fireTold = Time.time + 60f;
                if (s == null) { if (saw && was != null) Observe($"The fireworks (\"{was.name}\") are over; the last stars fade", 1); }
                else if (Vector3.Distance(FireThings.ShowAt, _me.transform.position) < 700f) Observe($"A fireworks show: {FireThings.OnNow()}. If you are free, go out and watch it (fireworks, do: watch); what somebody asked you to do comes first", 2);
            }
            if (s == null) return;
            if (_skyWatch)
            {
                if (_corners != null || _follow != null || _asleep) { if (_corners != null && _walkTarget != null && _walkTarget.name != FireSpot) _skyWatch = false; return; }
                _lookAt = null; _lookPoint = FireThings.SkyPoint; if (Time.time > _fireTold) { _fireTold = Time.time + 80f; string sky = FireThings.InTheSky(); if (sky != null) Observe($"In the sky just now: {sky}", 1); } return;
            }
            // nobody wants anything of her and she has not made up her mind: she goes out by herself
            if (!_fireAsked && Time.time - _fireAt > 14f && !_asleep && !_thinking && !_busy && _corners == null && _follow == null && _events.Count == 0 && Time.time - _lastHeardAt > 25f && _me.Aboard == null && !_me.OnRide && !_me.InFlight && !_me.Swimming && Vector3.Distance(FireThings.ShowAt, _me.transform.position) < 160f && s.Length - Display.Into > 20f)
            { _fireAsked = true; Debug.Log("[AI] goes out to see the fireworks"); _ = GoWatch(); }
        }

        const string FireSpot = "a good spot to see the fireworks";
        async Task<string> GoWatch()
        {
            if (Display.Playing == null) return "there are no fireworks just now"; _fireAsked = true; var c = FireThings.ShowAt; var me = _me.transform.position; float far = Vector3.Distance(me, c);
            if (far > 400f) return $"they are {far:0} meters away: go nearer first (walk_to), or look from out of doors"; var from = Flat(me - c); if (from.sqrMagnitude < 1f) from = Vector3.forward; Vector3? spot = null;
            if (!Indoors(me) && far > 9f && far < 60f && !Physics.Raycast(me + Vector3.up * 2.3f, Vector3.up, 60f, ~0, QueryTriggerInteraction.Ignore)) spot = me;      // (one sees well from here)
            for (int i = 0; i < 14 && spot == null; i++)
            {
                var p = c + Quaternion.Euler(0, Random.Range(-80f, 80f), 0) * from.normalized * Random.Range(12f, 24f); if (!NavMesh.SamplePosition(p, out var hit, 4f, NavMesh.AllAreas) || Physics.Raycast(hit.position + Vector3.up * 2.3f, Vector3.up, 60f, ~0, QueryTriggerInteraction.Ignore)) continue; spot = hit.position;
            }
            if (spot == null) return "you can't see a good spot to watch from; try walking outside";
            if (Vector3.Distance(spot.Value, me) > 1f) { _skyWatch = true; string went = await WalkTo(new Target { name = FireSpot, kind = "place", point = spot.Value }, 1.2f); if (this == null) return ""; if (!went.StartsWith("you are")) { _skyWatch = false; return went; } }
            if (Display.Playing == null) { _skyWatch = false; return "you are outside, but the fireworks are over"; }
            _skyWatch = true; _lookAt = null; _lookPoint = FireThings.SkyPoint; _fireTold = Time.time + 60f; string sky = FireThings.InTheSky(); return $"you stand outside and look up. {(sky != null ? "In the sky now: " + sky : Display.Into < 0 ? "The night comes, and the fuse burns" : "It is dark for a moment before the next one")}. You keep watching until you do something else.";
        }

        async Task<string> DoFireworks(string what, string show)
        {
            if (what.StartsWith("watch") || what.StartsWith("look")) return await GoWatch();
            if (what.StartsWith("stop") || what.StartsWith("end")) { if (Display.Playing == null) return "no show is on"; string n = Display.Playing.name; Display.Halt(); return $"you ended the show \"{n}\": what is up there fades, and nothing more goes up"; }
            Library.Fresh();
            if (what.StartsWith("list")) { var all = Library.Shows.Where(s => s.items.Count > 0).Concat(FireThings.Ready).Select(s => "\"" + s.name + "\"").Distinct().Take(30).ToList(); return all.Count == 0 ? "there are no saved shows; a box still has one of its own (light, without a name)" : "the shows there are: " + string.Join(", ", all); }
            if (!what.StartsWith("light") && !what.StartsWith("start") && !what.StartsWith("go")) return "do is one of: watch, light, stop, list";
            if (Display.Playing != null) return $"a show is on already: {FireThings.OnNow()}"; Show s1 = null; if (!string.IsNullOrWhiteSpace(show)) { s1 = FireThings.Named(show); if (s1 == null) return $"there is no show called \"{show}\" (do: list says which there are)"; }
            FireBox box = s1 != null ? s1.boxes.Select(b => FireBox.ByKey(b.key)).FirstOrDefault(b => b != null) : null; if (box == null) box = FireBox.Near(_me.transform.position, 300f); if (box == null) return "there is no box of fireworks anywhere near: somebody has to put one outside first (it is in the build menu and in the supermarket)";
            if (!box.Open(out string no)) return no;
            string walked = await WalkTo(new Target { name = "the " + box.Called, kind = "place", point = box.transform.position, transform = box.transform, placed = box.Placed }, 1.0f); if (this == null || box == null) return ""; if (!walked.StartsWith("you are")) return walked;
            string bad = box.Light(s1); if (bad != null) return bad; _fireAsked = true; return $"you lit the {box.Called}: {FireThings.OnNow()}. Step back and watch (fireworks, do: watch), and tell the others to look up";
        }
    }
}
