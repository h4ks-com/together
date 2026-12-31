using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Net;
using UnityEngine;

namespace Together.AI
{
    /// <summary>Bicycles, boards and scooters: she gets on one out of doors, rides where she would have walked (walking
    /// to a place, following someone), hops on behind someone, and gets off at a door or when she has arrived.</summary>
    public partial class AiAgent
    {
        static IEnumerable<JObject> RideTools() => new[]
        {
            Fn("ride", "Get on a bicycle, skateboard or scooter that is out of doors, or hop on with someone who is riding a tandem, a cargo bike or the flying bicycle (a seat behind and a basket in front). The flying bicycle you can ride yourself too: to anywhere far off it takes you through the air. Then walk_to and follow ride there instead of walking, much quicker.", ("thing", "which one (its name), or the person to hop on with; empty for the nearest")),
            Fn("wear_shoes", "Put on a pair of shoes that stands about, or take yours off. Flying shoes: nobody sees them, you fly very fast with a colored streak behind you; walk_to anywhere far off out of doors flies you there, and you fly along when you follow someone who flies. Running shoes: you run twice as fast.", ("which", "'flying', 'running', or 'off' to take yours off")),
            Fn("paint_streak", "Choose how the streak behind you looks when you fly in flying shoes. Yours to choose: any colors, any emoji on it.", ("colors", "one to seven colors as hex, with commas, e.g. ff8fb8,ffffff"), ("emoji", "one or more emoji to scatter on it, or empty for none"), ("way", "'side' for stripes side by side, 'along' for colors running into each other")),
            Fn("wear_wings", "Put on a pair of wings that stands about (angel, dark angel, dragon or fairy wings, plane wings, or the helicopter hat, which is worn on the head and flown the same way), or take off the ones you have on. With wings on, walk_to anywhere far off out of doors flies you there, and you fly along when you follow someone who is flying.", ("which", "the wings' name ('plane wings', 'helicopter hat'...), or 'off' to take yours off")),
            Fn("style_wings", "Design how your wings look, whichever pair you put on: yours to choose. Anything left empty stays as it is.", ("size", "how big: 0.3 (tiny) to 4 (huge), 1 as made"), ("colors", "one to five colors as hex, with commas, e.g. ffffff,8fd0ff; 'made' for the colors they were made in"), ("pattern", "how the colors lie: plain, fade (along each feather), span (body to tip), tips, bars, feathers, rows or speckle"), ("glow", "how bright they glow: 0 (not at all) to 3"), ("emoji", "emoji that drift off them, or 'none'"), ("ribbons", "'on' or 'off': a ribbon of light from each tip in flight")),
            Fn("skate_trick", "Riding a skateboard, a scooter or a BMX out of doors, with a few meters of open ground in front of you: roll forward, hop and do a trick. People near you see it. If you come down badly you fall off.", ("trick", "on a skateboard: ollie, kickflip, heelflip, shove-it, 360 flip, 180 or 360 (a spin); on a BMX or a scooter: hop, barspin, tailwhip, tabletop, 180 or 360")),
            Fn("get_off", "Get off what you are riding or balancing on (a bicycle, a board, a pogo stick, a unicycle), or come down from a handstand; it stays where you stop."),
        };
        static readonly HashSet<string> RideToolNames = new HashSet<string> { "ride", "skate_trick", "get_off", "wear_wings", "wear_shoes", "paint_streak", "style_wings" };

        async Task<string> DoRide(string name, JObject a)
        {
            if (name == "wear_shoes") return await DoShoes(((string)a["which"] ?? "").Trim().ToLowerInvariant());
            if (name == "paint_streak")
            {
                var had = Together.Fly.StreakLook.Of(Together.Fly.StreakLook.Mine); string cols = ((string)a["colors"] ?? "").Trim(), way = (string)a["way"] ?? (had.along ? "along" : "side");
                Together.Fly.StreakLook.Mine = $"{(cols == "" ? had.code.Split('|')[0] : cols.Replace(" ", ""))}|{(way.Contains("along") ? "along" : "side")}|{((string)a["emoji"] ?? had.emoji).Replace("|", "")}|{had.width}|{had.seconds}|{had.many}";
                return "your streak is now " + Together.Fly.StreakLook.Of(Together.Fly.StreakLook.Mine).Words();
            }
            if (name == "style_wings")
            {
                var w = Together.Fly.WingLook.Read(Together.Fly.WingLook.Mine); string T(string k) => ((string)a[k] ?? "").Trim().ToLowerInvariant();
                if (float.TryParse(T("size"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float sz)) w.size = Mathf.Clamp(sz, 0.3f, 4f);
                if (T("colors") != "") { w.colours.Clear(); if (!T("colors").Contains("made")) foreach (var h in T("colors").Split(',', ' ')) if (w.colours.Count < 5 && ColorUtility.TryParseHtmlString("#" + h.Trim().TrimStart('#'), out var c)) w.colours.Add(c); }
                if (System.Array.IndexOf(Together.Fly.WingLook.Patterns, T("pattern")) >= 0) w.pattern = T("pattern");
                if (float.TryParse(T("glow"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float gl)) w.glow = Mathf.Clamp(gl, 0f, 3f);
                string em = ((string)a["emoji"] ?? "").Trim(); if (em != "") w.emoji = em.ToLowerInvariant() == "none" ? "" : em.Replace("|", "").Replace(":", "");
                if (T("ribbons") != "") w.trail = T("ribbons") == "on";
                Together.Fly.WingLook.Mine = w.Write(); string now = Together.Fly.WingLook.Of(Together.Fly.WingLook.Mine).Words();
                return (now == "" ? "your wings are as they were made" : "your wings are now " + now) + (_me.Worn == null ? " (you have none on: wear_wings puts a pair on)" : "");
            }
            if (name == "wear_wings") return await DoWings(((string)a["which"] ?? "").Trim().ToLowerInvariant());
            if (name == "skate_trick") return await DoSkateTrick(((string)a["trick"] ?? "").Trim().ToLowerInvariant());
            if (name == "get_off")
            {
                var offToy = await OffToy(); if (offToy != null) return offToy;
                if (_me.Riding == null) return "you aren't riding anything";
                string was = _me.Riding.kind.name;
                await Land(() => _me.Riding != null && _me.Riding.InAir && _me.Steering, 1.8f);      // (lands first)
                StopRiding();
                if (_me.Riding != null) return $"the {was} is {_me.Riding.Gap:0} meters up in the air: you can get off when it has landed";
                return $"you got off the {was}";
            }
            string want = ((string)a["thing"] ?? "").Trim().ToLowerInvariant();
            if (_me.OnRide) return $"you are already on the {_me.Riding.kind.name}: walk_to somewhere, or follow someone, and you ride there";
            // someone riding with room for one more
            var with = People().FirstOrDefault(p => want.Length > 0 && (p.name.ToLowerInvariant().Contains(want) || want.Contains(p.name.ToLowerInvariant())));
            Ride ride = null; int seat = Ride.Rider;
            if (with != null)
            {
                var rp = with.transform.GetComponent<RemotePlayer>();
                ride = rp != null ? Ride.ByKey(rp.rideKey) : null;
                if (ride == null) return $"{with.name} isn't riding anything";
                seat = ride.RoomFor(_me.transform.position);
                if (ride.Gap > 0.6f) return $"{with.name} is up in the air on the {ride.kind.name}: you can get on when they land";
                if (seat == 0) return $"there is no room for you on {with.name}'s {ride.kind.name}";
            }
            else
            {
                var me = _me.transform.position;
                var free = Ride.All.Where(r => r != null && r.kind != null && r.placed != null && !r.Taken(Ride.Rider) && !r.Taken(Ride.Wheeled) && Ride.Outside(r.transform.position) && !_net.HeldByOther(r.placed.key)).ToList();
                if (free.Count == 0) return Ride.All.Count > 0 ? "the ones there are are indoors or taken: they can only be ridden outside" : "there is no bicycle, board or scooter about";
                ride = free.Where(r => want.Length > 0 && (r.kind.name.Contains(want) || want.Contains(r.kind.name) || r.kind.id.Contains(want.Replace(' ', '_')) || (want.Contains("bike") || want.Contains("bicycle")) && !r.kind.Foot))
                    .OrderBy(r => (r.transform.position - me).sqrMagnitude).FirstOrDefault() ?? free.OrderBy(r => (r.transform.position - me).sqrMagnitude).First();
            }
            var t = new Target { name = "the " + ride.kind.name, kind = "thing", transform = ride.transform, point = ride.transform.position, placed = ride.placed, col = ride.GetComponentInChildren<Collider>() };
            var keep = _follow;
            Vector3 Near() { var b = ride.placed.Bounds; return Flat(b.ClosestPoint(new Vector3(_me.transform.position.x, b.min.y, _me.transform.position.z))); }      // (a long one is reached at its nearest side)
            if (ride.kind.fly) t.point = new Vector3(Near().x, ride.transform.position.y, Near().z);
            if (Vector3.Distance(Flat(t.point), Flat(_me.transform.position)) > (ride.kind.fly ? 1.3f : 2.2f))
            {
                var went = await WalkTo(t, 1.2f);
                if (!went.StartsWith("you are")) return went;
            }
            if (Vector3.Distance(Near(), Flat(_me.transform.position)) > 2.6f) return $"the {ride.kind.name} has gone off without you";
            if (ride.Taken(seat)) return $"someone got on the {ride.kind.name} before you";
            if (_me.Seated) _me.StandUp();
            _me.GetOn(ride, seat);
            if (!_me.OnRide) return $"you couldn't get on the {ride.kind.name}";
            _yaw = _me.Yaw; _follow = keep;
            return Ride.Carried(seat) ? $"you are {(seat == Ride.Third ? "in the basket in front" : "on the seat behind")} on the {ride.kind.name} with {with.name}, who is steering: you go where they go, until you get_off"
                : $"you are on the {ride.kind.name}: walk_to somewhere out of doors, or follow someone, and you ride there. get_off when you have had enough";
        }

        /// <summary>A hop and a trick on what she rides, where she is: she rolls forward a little first if there is room.</summary>
        async Task<string> DoSkateTrick(string want)
        {
            if (!_me.OnRide || !_me.Steering) return "you aren't riding anything: ride gets you on a skateboard, a scooter or a BMX first";
            var kind = _me.SkateKind; string on = _me.Riding.kind.name;
            if (kind == Together.Player.FirstPersonController.SkateSet.None || kind == Together.Player.FirstPersonController.SkateSet.Heavy || kind == Together.Player.FirstPersonController.SkateSet.Uni)
                return $"the {on} can't do tricks: a skateboard, a scooter or a BMX can";
            bool board = kind == Together.Player.FirstPersonController.SkateSet.Board;
            // which one (a spin is a turn in the air; the rest are the board's or the bike's own)
            string id = null, called = board ? "an ollie" : "a hop"; float spin = 0;
            if (want.Contains("360 flip") || want.Contains("tre")) { id = "treflip"; called = "a 360 flip"; }
            else if (want.Contains("kick")) { id = "kickflip"; called = "a kickflip"; }
            else if (want.Contains("heel")) { id = "heelflip"; called = "a heelflip"; }
            else if (want.Contains("shov")) { id = "shove"; called = "a shove-it"; }
            else if (want.Contains("bar")) { id = "barspin"; called = "a barspin"; }
            else if (want.Contains("whip")) { id = "tailwhip"; called = "a tailwhip"; }
            else if (want.Contains("table")) { id = "tabletop"; called = "a tabletop"; }
            else if (want.Contains("360")) { spin = 360; called = "a 360"; }
            else if (want.Contains("180") || want.Contains("spin")) { spin = 180; called = "a 180"; }
            bool boardOnly = id == "treflip" || id == "kickflip" || id == "heelflip" || id == "shove";
            if (id != null && boardOnly != board)
                return board ? $"a skateboard can't do {called}: it does an ollie, a kickflip, a heelflip, a shove-it, a 360 flip, or a 180 or 360 spin"
                    : $"the {on} can't do {called}: it does a hop, a barspin, a tailwhip, a tabletop, or a 180 or 360 spin";
            if (_me.Skating && !_me.OnRamp && _me.SkateAir) return "you are in the air already";
            // room: open ground ahead, out of doors
            var pos = _me.transform.position; var fwd = Quaternion.Euler(0, _me.transform.eulerAngles.y, 0) * Vector3.forward;
            bool room = Ride.Outside(pos) && Ride.Outside(pos + fwd * 6f) && !Physics.SphereCast(pos + Vector3.up * 0.6f, 0.3f, fwd, out _, 6f, ~0, QueryTriggerInteraction.Ignore);
            if (room) for (float t = 0; t < 1.2f && _me.OnRide && _me.RideSpeed < 3.5f; t += 0.1f) { _me.aiMove = new Vector3(0, 0, 4.5f); await Task.Delay(100); }
            if (!_me.OnRide) return $"you came off the {on}";
            int had = _me.SkateScore;
            _me.skHop = 0.6f;
            for (float t = 0; t < 1.2f && _me.OnRide && !_me.SkateAir; t += 0.02f) { if (room) _me.aiMove = new Vector3(0, 0, 4.5f); await Task.Delay(20); }
            _me.aiMove = Vector3.zero;
            if (!_me.SkateAir) { _me.skHop = -1f; return "you couldn't get it off the ground"; }
            bool began = id == null || _me.DoTrick(id);
            if (spin != 0) _me.skSpin = spin;
            for (float t = 0; t < 4f && _me.OnRide && _me.SkateAir; t += 0.02f) await Task.Delay(20);
            for (float t = 0; t < 1.6f && _me.OnRide && _me.SkateScore == had; t += 0.05f) await Task.Delay(50);      // (rolling on makes it count)
            _yaw = _me.Yaw;
            if (!_me.OnRide) return $"you tried {called} and fell off: {_me.LastSkate}. The {on} lies near you; ride gets you back on";
            if (!began) return $"you hopped, but {called} didn't come off";
            return $"you did {called} on the {on} and rode away from it{(_me.SkateScore > had ? $" ({_me.SkateLast} points)" : "")}{(room ? "" : " (on the spot: there was no room to roll)")}";
        }

        async Task<string> DoShoes(string want)
        {
            if (want.Contains("off"))
            {
                if (_me.Feet == null) return "you have no such shoes on"; string was = _me.Feet.kind.name;
                await Land(() => _me.Soaring, 5f);      // (lands first)
                _me.ShoesOff(); return $"you took the {was} off; they stand in front of you";
            }
            bool Fits(Together.Fly.Shoes x) => want == "" || x.kind.name.Contains(want) || want.Contains(x.kind.name) || want.Contains("fl") && x.kind.flies || want.Contains("run") && !x.kind.flies;
            if (_me.Feet != null && Fits(_me.Feet)) return $"you have the {_me.Feet.kind.name} on already";
            var me = _me.transform.position; var s = Together.Fly.Shoes.All.Where(x => x != null && x.kind != null && x.placed != null && !x.Taken && !_net.HeldByOther(x.placed.key) && Fits(x)).OrderBy(x => (x.transform.position - me).sqrMagnitude).FirstOrDefault();
            if (s == null) return "there are no such shoes about that nobody is wearing (the home store on the phone sells them)";
            var tg = new Target { name = "the " + s.kind.name, kind = "thing", transform = s.transform, point = s.transform.position, placed = s.placed, col = s.GetComponentInChildren<Collider>() };
            if (Vector3.Distance(Flat(tg.point), Flat(me)) > 1.6f) { var went = await WalkTo(tg, 1.1f); if (!went.StartsWith("you are")) return went; }
            if (s.Taken) return "someone put them on before you"; if (_me.Seated) _me.StandUp();
            await Land(() => _me.Winging, 2f);
            _me.ShoesOn(s); if (_me.Feet != s) return "you couldn't put them on";
            return s.kind.flies ? $"you have the flying shoes on (nobody can see them): out of doors, walk_to somewhere far off or follow someone who flies, and you fly there, very fast. The streak behind you is {Together.Fly.StreakLook.Of(Together.Fly.StreakLook.Mine).Words()}; paint_streak makes it yours. wear_shoes 'off' takes them off"
                : "you have the running shoes on (nobody can see them): when you run you are twice as fast. wear_shoes 'off' takes them off";
        }
        bool Swift => _me.Feet != null && _me.Feet.kind != null && _me.Feet.kind.flies && !_me.OnRide;

        async Task<string> DoWings(string want)
        {
            if (want.Contains("off") || want.Contains("take them"))
            {
                if (_me.Worn == null) return "you have no wings on";
                string was = _me.Worn.kind.name;
                await Land(() => _me.Winging, 2f);      // (lands first)
                _me.WingsOff(); return $"you took the {was} off; they are on their stand in front of you";
            }
            if (want.Contains("heli") || want.Contains("hat")) want = "helicopter hat"; else if (want.Contains("plane")) want = "plane wings";
            var me = _me.transform.position; if (_me.Worn != null && (want == "" || _me.Worn.kind.name.Contains(want))) return $"you have the {_me.Worn.kind.name} on already";
            var w = Together.Fly.Wings.All.Where(x => x != null && x.kind != null && x.placed != null && !x.Taken && !_net.HeldByOther(x.placed.key)).OrderBy(x => want != "" && (x.kind.name.Contains(want) || want.Contains(x.kind.name)) ? 0 : 1).ThenBy(x => (x.transform.position - me).sqrMagnitude).FirstOrDefault();
            if (w == null) return "there are no wings about that nobody is wearing (the home store on the phone sells them)";
            if (want != "" && want != "wings" && !w.kind.name.Contains(want) && !want.Contains(w.kind.name)) return $"there are no such wings; there are {w.kind.name}";
            var tg = new Target { name = "the " + w.kind.name, kind = "thing", transform = w.transform, point = w.transform.position, placed = w.placed, col = w.GetComponentInChildren<Collider>() };
            if (Vector3.Distance(Flat(tg.point), Flat(me)) > 1.6f) { var went = await WalkTo(tg, 1.2f); if (!went.StartsWith("you are")) return went; }
            if (w.Taken) return "someone put them on before you"; if (_me.Seated) _me.StandUp();
            _me.WingsOn(w); return _me.Worn == w ? $"you have the {w.kind.name} on: out of doors, walk_to somewhere far off or follow someone who flies, and you fly there. wear_wings 'off' takes them off" : "you couldn't put them on";
        }

        void StopRiding()
        {
            if (_me.Riding == null) return;
            _me.aiMove = Vector3.zero;
            if (_me.Riding.InAir && _me.Riding.Gap > 0.9f)
            {
                if (_me.Steering) _me.aiClimb = -Sinks(1.6f);      // (down first: the next try gets off)
                return;
            }
            _me.GetOff();
            _yaw = _me.Yaw;
            _navDirtyAt = Mathf.Max(_navDirtyAt, Time.time + 2f);
        }

        /// <summary>Steering along the way on wheels: as fast as the bend ahead allows, off at a doorway.</summary>
        float _bikeBackUntil, _bikeSide = 1; int _bikeBacks;
        bool RideSteer(Vector3 pos)
        {
            if (!_me.Steering) { if (_me.OnRide) { StopRiding(); } return false; }      // (a passenger who wants to go somewhere gets off)
            var ride = _me.Riding;
            if (ride.kind.fly && FlySteer(pos)) return true;
            while (_corner < _corners.Length - 1 && Vector3.Distance(Flat(_corners[_corner]), Flat(pos)) < 1.3f) _corner++;
            var to = Flat(_corners[Mathf.Min(_corner, _corners.Length - 1)] - pos);
            float rest = to.magnitude;
            for (int i = _corner + 1; i < _corners.Length; i++) rest += Vector3.Distance(_corners[i - 1], _corners[i]);
            float want = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            _yaw = Mathf.MoveTowardsAngle(_yaw, want, 260f * Time.deltaTime);
            float off = Mathf.Abs(Mathf.DeltaAngle(_me.transform.eulerAngles.y, want));
            float bend = 0;
            if (_corner < _corners.Length - 1) bend = Vector3.Angle(to, Flat(_corners[_corner + 1] - _corners[_corner]));
            float v = ride.kind.top * 0.85f;
            v = Mathf.Min(v, Mathf.Lerp(v, 1.5f, off / 60f));
            v = Mathf.Min(v, Mathf.Lerp(8f, 1.8f, bend / 80f) + to.magnitude * 0.6f);      // slower into a sharp corner
            v = Mathf.Min(v, 1.1f + rest * 0.7f);
            _me.aiMove = new Vector3(0, 0, v);
            _pitch = Mathf.MoveTowards(_pitch, 6f, 60f * Time.deltaTime);
            var fwd = Quaternion.Euler(0, _me.transform.eulerAngles.y, 0) * Vector3.forward;
            if (!Ride.Outside(pos + fwd * (ride.Front + 0.8f)) && off < 60f) { Debug.Log("[AI] gets off at the door"); StopRiding(); return false; }
            if ((pos - _lastPos).magnitude > 0.25f) { _lastPos = pos; _stuckFor = 0; }
            else _stuckFor += Time.deltaTime;
            // up against something (parked with its wheel to a fence): back a little, turned toward the side with room, and on again
            if (Time.time < _bikeBackUntil) { _yaw = _me.transform.eulerAngles.y + _bikeSide * 60f; _me.aiMove = new Vector3(0, 0, -1.3f); _stuckFor = 0; return true; }
            if (_stuckFor > 1f && _bikeBacks < 3 && _corners.Length > 1)
            {
                _bikeBacks++; float left = RoomTo(pos, Quaternion.Euler(0, _me.transform.eulerAngles.y - 60f, 0) * Vector3.forward, 2f), right = RoomTo(pos, Quaternion.Euler(0, _me.transform.eulerAngles.y + 60f, 0) * Vector3.forward, 2f);
                _bikeSide = _bikeBacks == 2 ? -_bikeSide : right >= left ? 1 : -1; _bikeBackUntil = Time.time + 1.1f; Debug.Log($"[AI] the bike is up against something at {pos}: back a little, and round"); return true;
            }
            if (_stuckFor > 2f) { _bikeBacks = 0; Debug.Log($"[AI] the bike is stuck at {pos}, facing {_me.transform.eulerAngles.y:0}, wanted {want:0}: on foot from here; beside " + string.Join(", ", Physics.OverlapSphere(pos + Vector3.up * 0.6f, 1.3f, ~0, QueryTriggerInteraction.Ignore).Where(c => !c.transform.IsChildOf(_me.transform)).Select(c => c.GetComponentInParent<Placed>() is Placed p ? p.label : c.name).Distinct().Take(8))); StopRiding(); _stuckFor = 0; return false; }
            if (Time.time - _walkStarted > 75f) Finish("it was taking too long, so you stopped");
            return true;
        }

        /// <summary>How fast to come down from here (m/s): gently near the ground, faster the further up, or it would take an hour from the clouds.</summary>
        float Sinks(float least) => Mathf.Max(least, Mathf.Min(16f, (_me.FlyGap - 25f) * 0.12f));
        /// <summary>Comes down where she is, from however high.</summary>
        async Task Land(System.Func<bool> up, float least)
        {
            for (float t = 0; t < 300f && this != null && up(); t += 0.2f) { _me.aiMove = Vector3.zero; _me.aiClimb = -Sinks(least); await Task.Delay(200); }
        }

        /// <summary>Up in the air with nowhere to go: stay by whoever she is flying with, or glide down.</summary>
        void FlyIdle()
        {
            var lead = _follow != null ? Aloft(_walkTarget) : null;
            _me.aiClimb = lead != null ? Mathf.Clamp((lead.position.y - _me.transform.position.y) * 0.6f, -2f, 2.5f) : -Sinks(Swift ? 4.5f : 1.5f);
        }

        static bool OpenSky(Vector3 at) => !Physics.SphereCast(at + Vector3.up * 1.5f, 1.2f, Vector3.up, out _, 24f, ~0, QueryTriggerInteraction.Ignore);
        /// <summary>Whoever she is going to is flying too.</summary>
        static Transform Aloft(Target t)
        {
            // (somebody in the air under a roof, hovering about indoors, is nobody to fly along with: she would go over the house to them)
            var up = AloftAnywhere(t); return up != null && OpenSky(up.position) ? up : null;
        }
        static Transform AloftAnywhere(Target t)
        {
            var rp = t != null && t.kind == "person" && t.transform != null ? t.transform.GetComponent<RemotePlayer>() : null;
            var r = rp != null && rp.rideKey != null ? Ride.ByKey(rp.rideKey) : null; var w = rp != null && rp.winging ? Together.Fly.Wings.ByKey(rp.wingKey) : null;
            if (rp != null && rp.soaring)      // (in the flying shoes: how high they are, from their pair if it is here, else from them)
            {
                var sh = Together.Fly.Shoes.ByKey(rp.shoeKey); var at = rp.transform.position;
                if ((sh != null && sh.Gap > 0.01f ? sh.Gap : at.y - Together.Fly.Wings.Under(at, out _)) > 2f) return rp.transform;
            }
            return r != null && r.InAir && r.Gap > 2f ? r.transform : w != null && w.Gap > 2f ? rp.transform : null;
        }
        /// <summary>Is this a way to go through the air: on the flying bicycle, under open sky, to somewhere far off in the open (or to somebody flying)?</summary>
        bool ByAir(Vector3 from, Vector3 dest, Target t) =>
            _me.CanFly && (_me.InFlight || OpenSky(from) && Ride.Outside(from)) && (Aloft(t) != null || Flat(dest - from).magnitude > (_me.OwnWay ? 40f : 70f) && Ride.Outside(dest) || _me.InFlight && Ride.Outside(dest));

        /// <summary>On the flying bicycle, to anywhere more than a few streets off: up over the roofs, straight there, and
        /// down beside it. False: ride along the ground as any bicycle.</summary>
        bool _flew; float _flyLog;
        bool FlySteer(Vector3 pos)
        {
            if (_corners == null || _corners.Length == 0) return false;
            var goal = _goal;
            for (int i = _corners.Length - 1; i >= 0 && !Ride.Outside(goal); i--) goal = _corners[i];
            var lead = Aloft(_walkTarget);
            if (lead != null) goal = lead.position; bool sky = lead == null && World.SkyTown.There && World.SkyTown.Holds(goal); if (sky) goal = SkyDoor(pos, goal);
            var to = Flat(goal - pos); float d = to.magnitude;
            if (!_me.InFlight && _flew)
            {
                _flew = false;                                          // just landed: the last of the way along the ground
                if (d > _arrive && _walkTarget != null && Plan(_walkTarget, _arrive) != null) { Finish($"you landed {d:0} meters from it and can't get any nearer"); return true; }
                return false;
            }
            if (!_me.InFlight)
            {
                // (it is how far she is really going that says whether it is worth flying: a way on foot that leads a
                // long way round to a door is no reason to fly to that door, when where she is going is a few steps off)
                float far = _me.OwnWay ? 40f : 70f;
                if (lead == null && (d < far || Flat(_goal - pos).magnitude < far) || !_me.CanFly || !Ride.Outside(goal) || !OpenSky(pos)) return false;
                _me.aiFly = true;
                // (why she left the ground, for whoever reads this after she has landed on a roof)
                var lp = lead != null ? lead.GetComponent<RemotePlayer>() : null; var ls = lp != null ? Together.Fly.Shoes.ByKey(lp.shoeKey) : null;
                Debug.Log($"[AI] takes off at {pos} for {(_walkTarget != null ? _walkTarget.name : "?")}: goal {goal}, {d:0.0} m off, {(Ride.Outside(_goal) ? "outdoors" : "indoors")}; " + (lead == null ? "nobody to fly along with: it is far enough to fly" : $"flying along with {lead.name} at {lead.position}, who counts as in the air (soaring {lp != null && lp.soaring}, their shoes' gap {(ls != null ? ls.Gap.ToString("0.00") : "unknown")}, ground under them {Together.Fly.Wings.Under(lead.position, out _):0.00})"));
            }
            _flew = true;
            float gap = _me.FlyGap, above = pos.y - goal.y;
            _yaw = d > 1.5f ? Mathf.MoveTowardsAngle(_yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 120f * Time.deltaTime) : _yaw;
            var fwd = Quaternion.Euler(0, _me.transform.eulerAngles.y, 0) * Vector3.forward;
            bool wall = Physics.SphereCast(pos + Vector3.up * 0.9f + fwd * 1.6f, 1.2f, fwd, out var ahead, Swift ? Mathf.Clamp(_me.SoarSpeed * 1.9f, 22f, 75f) : 22f, ~0, QueryTriggerInteraction.Ignore);
            float v, up, room = wall ? Mathf.Max(0f, (ahead.distance - 2f) * 0.6f) : 99f, lift = Swift ? 3.2f : 1f;      // (the shoes rise three times as fast, and go three times as fast)
            bool roof = pos.y - gap > goal.y + 1.5f;                    // over a house or a tree, not the ground she is going to
            if (lead != null)                                           // flying along with somebody: a little behind, as high as they are
            {
                up = wall ? 3f * lift : Mathf.Clamp((goal.y - pos.y) * (Swift ? 1.1f : 0.6f), -2.2f * lift * 1.5f, 3f * lift * 1.5f);
                v = wall ? Mathf.Min(0.5f * lift, room) : Mathf.Clamp((d - 5f) * (Swift ? 1.5f : 0.9f) + 3f, 0f, Swift ? Together.Fly.Shoes.Dash : _me.Winging ? 12f : 9.5f);
            }
            else if (sky && (d > 6f || above < -1f || above > 12f))         // up to the town in the clouds: as high as where she is going, not over what is under her
            {
                up = wall ? 3f * lift : Mathf.Clamp((goal.y + (d > 6f ? 3f : 1.5f) - pos.y) * 0.6f, -2.2f * lift, 3f * lift * (Swift ? 2f : 1f));
                v = wall ? Mathf.Min(0.5f * lift, room) : Mathf.Clamp(d * 0.5f, 1.5f, World.SkyTown.Holds(pos) ? 12f : Swift ? Together.Fly.Shoes.Cruise : 12f);
            }
            else if (d > 8f + above * 1.1f || above < -1f)                  // on the way
            {
                up = wall ? 3f * lift : Mathf.Clamp((26f - gap) * 0.5f, -Sinks(1.2f * lift), 3f * lift);
                v = wall ? Mathf.Min(0.5f * lift, room) : gap < 9f ? 2.5f : Swift ? Mathf.Clamp((d - above) * 0.7f, 5f, Together.Fly.Shoes.Cruise) : _me.OwnWay ? 12f : 9.5f;
            }
            else if (roof && d > 1.5f) { up = Mathf.Clamp((4f - gap) * 0.6f, -1.5f, 2.5f); v = Mathf.Min(3f, room); if (room < 1f) up = 2f; }
            else { up = -Mathf.Clamp(gap * 0.4f * (Swift ? 1.6f : 1f), 0.6f, Sinks(2.4f * lift)); v = Mathf.Min(Mathf.Clamp(d * 0.45f, 0f, 4.5f), room); if (room < 1f && d > 6f) up = 2f; }
            _me.aiMove = new Vector3(0, 0, v); _me.aiClimb = up;
            if (_probing && Time.time > _flyLog) { _flyLog = Time.time + 6f; Debug.Log($"[TownAi] flying at {pos}, {d:0} m from {goal}, gap {gap:0.0}, above {above:0.0}, wants {v:0.0} and up {up:0.0}{(wall ? ", " + ahead.collider.name + " ahead at " + ahead.distance.ToString("0.0") : "")}{(roof ? ", over a roof" : "")}"); }
            _pitch = Mathf.MoveTowards(_pitch, 10f, 60f * Time.deltaTime);
            if ((pos - _lastPos).magnitude > 0.25f) { _lastPos = pos; _stuckFor = 0; }
            else _stuckFor += Time.deltaTime;
            if (Time.time - _walkStarted > (sky ? 900f : 160f)) { _me.aiMove = Vector3.zero; _me.aiClimb = -Sinks(1.8f); if (gap < 1f) Finish("it was taking too long, so you landed"); }
            return true;
        }

        /// <summary>What they are riding, in words, or null.</summary>
        static string RidingWords(RemotePlayer rp)
        {
            var ride = rp != null ? Ride.ByKey(rp.rideKey) : null; var wings = rp != null ? Together.Fly.Wings.ByKey(rp.wingKey) : null;
            if (rp != null && rp.soaring && rp.shoeKey != null) return $"flying through the air, {Together.Fly.Shoes.ByKey(rp.shoeKey)?.Gap ?? 0:0} meters up, with a long streak behind them: {Together.Fly.StreakLook.Of(rp.streak).Words()}";      // (the shoes themselves can't be seen)
            if (wings != null && wings.kind != null && (ride == null || ride.kind == null)) { string how = wings.Look.Words(); how = how == "" ? "" : " (" + how + ")"; return rp.winging ? $"flying on {wings.kind.name}{how}, {wings.Gap:0} meters up in the air" : "wearing " + wings.kind.name + how; }
            if (ride == null || ride.kind == null) return null;
            string n = (ride.kind.id == "bike_bmx" ? "a BMX" : "a " + ride.kind.name);
            if (rp.rideSeat == Ride.Wheeled) return "wheeling " + n;
            if (Ride.Carried(rp.rideSeat)) return (rp.rideSeat == Ride.Third ? "sitting in the basket of " : "a passenger on ") + n + (ride.InAir ? $", {ride.Gap:0} meters up in the air" : "");
            if (ride.InAir) return $"flying {n}, {ride.Gap:0} meters up in the air";
            return "riding " + n + (ride.RoomFor(rp.transform.position) > 0 ? " (with room for you: ride, with their name)" : "");
        }

        string RideIdea(List<Target> people)
        {
            if (_me.OnRide) return $"you are on the {_me.Riding.kind.name}: ride somewhere, or get_off";
            if (people.Select(p => p.transform != null ? p.transform.GetComponent<RemotePlayer>() : null).Any(rp => rp != null && rp.rideKey != null && rp.rideSeat == Ride.Rider))
                return Ride.All.Any(r => r != null && r.placed != null && !r.Taken(Ride.Rider) && Ride.Outside(r.transform.position)) ? "someone is out riding: get on something yourself (ride) and go along with them" : null;
            if (UnityEngine.Random.value > 0.35f) return null;
            var near = Ride.All.FirstOrDefault(r => r != null && r.kind != null && r.placed != null && !r.Taken(Ride.Rider) && Ride.Outside(r.transform.position));
            return near != null ? $"go for a ride on the {near.kind.name} that is outside (ride, then walk_to the street or a place on it)" : null;
        }
    }
}
