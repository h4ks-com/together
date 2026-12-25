using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Together.Net;
using Together.Player;
using Together.Wear;
using UnityEngine;

namespace Together.AI
{
    /// <summary>The twenty things to wear, for a companion: putting one on, taking it off, using its power, and being told
    /// what she has on.</summary>
    public partial class AiAgent
    {
        static IEnumerable<JObject> WearTools() => new[]
        {
            Fn("wear_thing", "Put on, or take off, one of the things to wear that have a power: " + string.Join("; ", Wearables.All.Select(k => $"{k.name} ({k.place}: {k.about})")) + ". One for each place of the body. Nobody sees them once they are on, only what they do. From your inventory, or one lying about that nobody wears.",
                ("thing", "which, by its name"), ("which", "'on' or 'off'")),
            Fn("use_power", "Use the power of a thing you are wearing that needs using: the blink ring (you are at once where a person or thing you can see is, up to 40 m), the recall locket (what: 'mark' remembers where you stand; otherwise it takes you back there), the magnet bracelet (a small loose thing within 15 m flies to your hand), the thunder torc (a shout that knocks over whoever stands in front of you, within 9 m, and pushes loose things; nobody is hurt; for play, with people who are playing), the chameleon scarf (you become a thing like the one you name; again and you are yourself), the pathfinder's compass (a glowing trail on the ground to a place or a person; what: 'off' puts it out). The others work by themselves.",
                ("thing", "which thing you are wearing"), ("at", "the person or thing it is aimed at (blink, magnet, thunder, scarf), if any"), ("what", "for the compass: the place or person, or 'off'; for the locket: 'mark'")),
        };
        static readonly HashSet<string> WearToolNames = new HashSet<string> { "wear_thing", "use_power" };

        bool _wearHooked;
        void WearHook()
        {
            if (_wearHooked) return; _wearHooked = true;
            WearHub.Struck += who => { if (this == null || _me == null) return; Observe($"{who} shouted with the thunder torc and it knocked you off your feet. Your ears ring; you aren't hurt.", 3); };
        }

        string WearWords()
        {
            WearHook(); if (_me == null || _me.Wearing.Count == 0) return "";
            var sb = new StringBuilder(" You are wearing (nobody sees them): ");
            sb.Append(string.Join("; ", _me.Wearing.Where(w => w != null && w.kind != null).Select(w => $"{Wearables.The(w.kind)}: {w.kind.about}{(w.kind.keyed ? " (use_power)" : "")}")));
            sb.Append(".");
            if (Wearables.Banned) sb.Append(" None of their powers work during a paint fight.");
            if (_me.WallClimbing) sb.Append(" You are on a wall in the gecko gloves.");
            if (_me.OnWater) sb.Append(" You are standing on water in the pond-skater sandals.");
            if (Together.Games.Disguise.On) sb.Append(" You look like a thing now, not like yourself (the chameleon scarf: use_power again and you are yourself).");
            if (_me.TrailTo.HasValue) sb.Append($" The compass's trail leads to {_me.TrailName}, {Vector3.Distance(_me.transform.position, _me.TrailTo.Value):0} meters off.");
            return sb.ToString();
        }

        async Task<string> DoWear(string name, JObject a)
        {
            string Arg(string k) => ((string)a[k] ?? "").Trim();
            var kind = Wearables.Named(Arg("thing")); var mine = _me.Wearing.Where(w => w != null && w.kind != null).ToList();
            if (name == "wear_thing")
            {
                if (kind == null) return $"there is nothing to wear called \"{Arg("thing")}\"; there are: {string.Join(", ", Wearables.All.Select(k => k.name))}";
                string the = Wearables.The(kind); bool many = Wearables.Plural(kind);
                if (Arg("which").ToLowerInvariant().Contains("off"))
                {
                    var on = mine.FirstOrDefault(w => w.kind == kind); if (on == null) return $"you don't have {the} on";
                    string no = _me.TakeOff(on); return no ?? $"you took {the} off; {(many ? "they lie" : "it lies")} in front of you";
                }
                if (_me.HasOn(kind.id)) return $"you have {the} on already";
                int i = InBag(kind.name); if (i >= 0) return Inventory.Wear(i, _me) ?? $"you have {the} on: {kind.about}";
                var free = Wearables.Free(kind.id, _me.transform.position);
                if (free == null) return $"there {(many ? "are" : "is")} no {kind.name} about that nobody is wearing (the home store on the phone sells {(many ? "them" : "one")})";
                var tg = new Target { name = the, kind = "thing", transform = free.transform, point = free.transform.position, placed = free.placed, col = free.GetComponentInChildren<Collider>() };
                var me = _me.transform.position;
                if (Vector3.Distance(Flat(tg.point), Flat(me)) > 1.6f) { var went = await WalkTo(tg, 1.1f); if (!went.StartsWith("you are")) return went; }
                if (free.Taken) return "someone put " + (many ? "them" : "it") + " on before you"; if (_me.Seated) _me.StandUp();
                _me.WearOn(free);
                return _me.HasOn(free) ? $"you have {the} on (nobody can see {(many ? "them" : "it")}): {kind.about}" : $"you couldn't put {(many ? "them" : "it")} on";
            }

            // use_power
            if (kind == null)
            {
                var keyed = mine.Where(w => w.kind.keyed).ToList();
                if (keyed.Count == 1) kind = keyed[0].kind;
                else return keyed.Count == 0 ? "you are wearing nothing with a power to use (wear_thing)" : $"which? You are wearing: {string.Join(", ", keyed.Select(w => w.kind.name))}";
            }
            if (!_me.HasOn(kind.id)) return $"you don't have {Wearables.The(kind)} on (wear_thing)";
            string at = Arg("at"), what = Arg("what"); Target t = at.Length > 0 ? Find(at) : null;
            if (at.Length > 0 && t == null && kind.id != Wearables.Compass) return $"there is nothing and nobody called \"{at}\" here";
            if (t != null) { _lookAt = t.transform; _lookPoint = t.point; }
            if (kind.id == Wearables.Blink)
            {
                if (t == null) return "say at whom or at what: you blink to where they are";
                if (_me.Seated) _me.StandUp();
                var spot = t.transform != null && t.kind == "person" ? t.transform.position : t.point; var from = _me.transform.position;
                string no = _me.UsePower(kind.id, spot); return no ?? $"you blinked {Vector3.Distance(from, _me.transform.position):0} meters: you are by {t.name} now. The ring rests {Wearables.BlinkRest:0} seconds";
            }
            if (kind.id == Wearables.Locket)
            {
                bool mark = what.ToLowerInvariant().Contains("mark") || !_me.Marked.HasValue; if (_me.Seated) _me.StandUp();
                if (mark) { if (_me.Marked.HasValue) { /* a new mark over the old one */ } string no = _me.UsePower(kind.id); if (no != null) return no; if (!what.ToLowerInvariant().Contains("mark") ) return "the locket had no spot yet: it remembers this one now"; return "the locket remembers this spot: use it again anywhere and you are back here"; }
                var from = _me.transform.position; string why = _me.UsePower(kind.id); return why ?? $"you are back at the spot the locket remembers, {Vector3.Distance(from, _me.transform.position):0} meters from where you were";
            }
            if (kind.id == Wearables.Magnet)
            {
                if (t == null || t.placed == null) return "say which loose thing: it flies to your hand";
                string no = _me.UsePower(kind.id, t.placed.Bounds.center); return no ?? $"{t.name} flew to your hand: you are holding it";
            }
            if (kind.id == Wearables.Torc)
            {
                if (_me.Seated) _me.StandUp();
                Vector3? to = t != null ? (t.transform != null && t.kind == "person" ? t.transform.position : t.point) : (Vector3?)null;
                if (to.HasValue && Vector3.Distance(to.Value, _me.transform.position) > Wearables.ThunderFar) return $"{t.name} is {Vector3.Distance(to.Value, _me.transform.position):0} meters off: the shout reaches {Wearables.ThunderFar:0}";
                string no = _me.UsePower(kind.id, to); return no ?? $"you shouted with the thunder torc{(t != null ? " at " + t.name : "")}: whoever stood in front of you within {Wearables.ThunderFar:0} meters is off their feet (nobody is hurt). It rests {Wearables.ThunderRest:0} seconds";
            }
            if (kind.id == Wearables.Scarf)
            {
                if (Together.Games.Disguise.On) { string off = _me.UsePower(kind.id); return off ?? "you are yourself again"; }
                if (t == null || t.placed == null) return "say which thing here you want to look like";
                string no = _me.UsePower(kind.id, null, t.placed.catalogueId); return no ?? $"you look like {t.name} now, to everybody; use_power again and you are yourself";
            }
            if (kind.id == Wearables.Compass)
            {
                string where = what.Length > 0 ? what : at; if (where.Length == 0) return "say where to: home, a place on the island, or a person";
                string no = _me.UsePower(kind.id, null, where); if (no != null) return no;
                return _me.TrailTo.HasValue ? $"a glowing trail on the ground leads to {_me.TrailName}, {Vector3.Distance(_me.transform.position, _me.TrailTo.Value):0} meters off (only you see it)" : "the trail is out";
            }
            return _me.UsePower(kind.id) ?? "done";
        }
    }
}
