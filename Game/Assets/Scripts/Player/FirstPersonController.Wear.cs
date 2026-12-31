using System.Collections.Generic;
using Together.Build;
using Together.Fly;
using Together.Net;
using Together.Wear;
using Together.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Together.Player
{
    /// <summary>The twenty things to wear (Wear/Wearables.cs) as they are on me: which I have on, the two keys their
    /// powers share, and what each does to how I move: falling like a feather, jumping high, jumping off the air, climbing
    /// walls, standing on water, blinking to where I look, going back to a marked spot, shouting people over.</summary>
    public partial class FirstPersonController
    {
        readonly List<Wearable> _wear = new List<Wearable>();      // (in the order they were put on)
        /// <summary>What of the twenty I have on, the last put on last.</summary>
        public IReadOnlyList<Wearable> Wearing => _wear;
        /// <summary>Counts up whenever what I wear changes (WearHub tells the others).</summary>
        public int WearChanges { get; private set; }

        public bool HasOn(string id) { if (id == Wearables.RedCap) return RedCap; for (int i = 0; i < _wear.Count; i++) if (_wear[i] != null && _wear[i].kind != null && _wear[i].kind.id == id) return true; return false; }
        public bool HasOn(Wearable w) => w != null && _wear.Contains(w);
        /// <summary>I have it on and its power may be used (not during a paint fight).</summary>
        public bool Wears(string id) => !Wearables.Banned && HasOn(id);
        public Wearable WornAt(string place) { for (int i = 0; i < _wear.Count; i++) if (_wear[i] != null && _wear[i].kind != null && _wear[i].kind.place == place) return _wear[i]; return null; }
        public void WearInto(List<Placed> l) { foreach (var w in _wear) if (w != null && w.placed != null) l.Add(w.placed); }

        public void WearOn(Wearable w)
        {
            if (w == null || w.kind == null || HasOn(w) || w.Taken) return;
            if (w.kind.place == "feet" && Feet != null) { if (Soaring && Feet.Gap > 1.2f) return; ShoesOff(); }      // (one thing on the feet, one on the hands)
            if (w.kind.place == "hands" && Gloved != null) GlovesOff();
            var there = WornAt(w.kind.place); if (there != null) WearOff(there);
            _wear.Add(w); WearChanges++; if (w.kind.keyed) _power = w.kind.id;
            w.Took(this); Debug.Log($"[Wear] {w.kind.id} on ({w.kind.place})");
        }
        public void WearOff(Wearable w)
        {
            if (w == null || !_wear.Remove(w)) return;
            WearChanges++; WearEnded(w.kind != null ? w.kind.id : null); w.PutDown(this); Debug.Log($"[Wear] {(w.kind != null ? w.kind.id : "?")} off at {w.transform.position}");
        }
        /// <summary>Off, if this is one of them. (The inventory takes things off by what they are in the house.)</summary>
        public bool WearOff(Placed p) { foreach (var w in _wear) if (w != null && w.placed == p) { TakeOff(w); return true; } return false; }
        /// <summary>It went away while on (the house changed, the game is closing): off, without putting it anywhere.</summary>
        public void WearGone(Wearable w)
        {
            if (!_wear.Remove(w)) return;
            WearChanges++; WearEnded(w != null && w.kind != null ? w.kind.id : null); Debug.Log($"[Wear] {(w != null && w.kind != null ? w.kind.id : "?")} gone from the house");
        }
        /// <summary>The key that takes shoes off takes the last of these off, one at each press.</summary>
        bool TakeWearOff()
        {
            if (RedCap) { Cap(false); return true; }
            if (_wear.Count == 0) return false; var last = _wear[_wear.Count - 1]; string why = TakeOff(last);
            // (taken off in deep water it would lie somewhere at the bottom of the sea: into the inventory with it)
            if (why == null && Swimming && !aiDriven && last != null && last.placed != null) { string name = last.kind != null ? Wearables.The(last.kind) : "it"; if (Inventory.PutIn(last.placed) == null) UI.Toasts.Say("hand", $"{Inventory.Cap(name)} is in your inventory.", "wear"); }
            if (why != null && Time.time > _wearToldAt) { _wearToldAt = Time.time + 3f; UI.Toasts.Say("star", "There isn't room here to be your own size. Step out into the open first.", "wear"); }
            return true;
        }
        /// <summary>Takes this one off, if it can come off here. Null: it is off; otherwise why not.</summary>
        public string TakeOff(Wearable w)
        {
            if (!HasOn(w)) return "it isn't on";
            if (w.kind != null && w.kind.id == Wearables.Brooch && Size < 0.99f && !RoomFor(1f)) return "there isn't room here to be your own size: step out into the open first";
            WearOff(w); return null;
        }
        void WearEnded(string id)
        {
            if (id == null) return;
            if (id == Wearables.Goggles) ZoomOff();
            if (id == Wearables.Gecko) GeckoOff();
            if (id == Wearables.Scarf && _scarfed) { _scarfed = false; if (Games.Disguise.On) Games.Disguise.Off(); }
            if (id == Wearables.Compass) { TrailTo = null; TrailName = null; TrailPlayer = null; }
            if (id == Wearables.Sandals) OnWater = false;
            if (id == Wearables.Cloak) Feathered = false;
            if (_power == id) _power = null;
        }
        float _wearToldAt;

        // ------------------------------------------------------------------ what they change in how I am

        /// <summary>The springheel boots: how many times as fast I leave the ground (as high: the square of it).</summary>
        float WearJump => Wears(Wearables.Boots) ? Mathf.Sqrt(Wearables.JumpTimes) : 1f;
        /// <summary>One of the tails from Undertow is on me.</summary>
        public bool Tailed => !Wearables.Banned && WornAt("legs") != null;
        /// <summary>The mermaid's pearl, a tail: how many times as fast I swim.</summary>
        float WearSwim { get { bool pearl = Wears(Wearables.Pearl); return Tailed ? pearl ? Wearables.TailPearlTimes : Wearables.TailTimes : pearl ? Wearables.SwimTimes : 1f; } }
        /// <summary>The pixie brooch: the size I am with no mushroom in me.</summary>
        float WearSize => Wears(Wearables.Brooch) ? Wearables.PixieSize : 1f;
        /// <summary>Looking through the hawk-eye goggles now (the wheel is theirs meanwhile), and how many times nearer.</summary>
        public bool WearZooming { get; private set; }
        public float ZoomTimes { get; private set; } = 4f;
        /// <summary>Coming down slowly under the featherfall cloak.</summary>
        public bool Feathered { get; private set; }
        /// <summary>On a wall in the gecko gloves.</summary>
        public bool WallClimbing => _gecko;
        /// <summary>Standing on water in the pond-skater sandals.</summary>
        public bool OnWater { get; private set; }
        /// <summary>How many jumps off the air I have made since I last stood on something.</summary>
        public int AirJumped { get; private set; }
        /// <summary>The spot the recall locket remembers.</summary>
        public Vector3? Marked => _marked ? _mark : (Vector3?)null;
        /// <summary>Where the pathfinder's trail leads (null: none), and what that place is called.</summary>
        public Vector3? TrailTo { get; private set; }
        public string TrailName { get; private set; }
        /// <summary>The power the POWER key uses now.</summary>
        public string Power => _power != null && HasOn(_power) ? _power : null;

        string _power; float _blinkNext = -9f, _recallNext = -9f, _thunderNext = -9f, _powerDownAt = -1f, _zoomFov, _pondSkip, _pondRing, _geckoPush, _geckoRest, _geckoOut, _trailAsked = -9f;
        bool _powerFired, _marked, _markRead, _scarfed, _gecko; Vector3 _mark, _geckoN; float _markYaw; int _trailNo = -1;
        static readonly Collider[] WearHits = new Collider[24];

        /// <summary>Seconds until this one's power can be used again (0: now).</summary>
        public float PowerRest(string id) => Mathf.Max(0f, (id == Wearables.Blink ? _blinkNext : id == Wearables.Locket ? _recallNext : id == Wearables.Torc ? _thunderNext : -9f) - Time.time);

        /// <summary>The small line about the chosen power: its name, and ready or how long yet. Null: nothing with a key is on.</summary>
        public string PowerLine()
        {
            var k = Wearables.KindOf(Power); if (k == null) return null;
            if (Wearables.Banned) return k.name + ": not during a paint fight";
            float rest = PowerRest(k.id); string key = Controls.Describe(Controls.Get("power")[0]);
            if (rest > 0f) return $"{k.name}: {Mathf.CeilToInt(rest)} s";
            if (k.id == Wearables.Goggles) return WearZooming ? $"{k.name}: {ZoomTimes:0.#} times nearer" : $"{k.name}: hold {key}";
            if (k.id == Wearables.Locket) return _marked ? $"{k.name}: {key} takes you back ({Vector3.Distance(transform.position, _mark):0} m)" : $"{k.name}: hold {key} to mark this spot";
            if (k.id == Wearables.Compass) return TrailTo.HasValue ? $"{k.name}: {TrailName}, {Vector3.Distance(transform.position, TrailTo.Value):0} m" : $"{k.name}: {key} chooses where to";
            if (k.id == Wearables.Scarf) return Games.Disguise.On ? $"{k.name}: {key} and you are yourself" : $"{k.name}: ready ({key})";
            return $"{k.name}: ready ({key})";
        }

        bool WearFree => !Seated && !OnRide && Aboard == null && !Down && !AtHelm && _faint <= 0f;

        /// <summary>Every frame, before anything moves me: the keys, and what the worn things do to my falling, jumping and climbing.</summary>
        void WearStep(bool active, ref Vector3 wish)
        {
            if (!_markRead) ReadMark();
            if (_wear.Count == 0) { if (WearZooming) ZoomOff(); if (_gecko) GeckoOff(); return; }
            for (int i = _wear.Count - 1; i >= 0; i--) if (_wear[i] == null) { _wear.RemoveAt(i); WearChanges++; }
            // shoes or the comet gloves put on since: they take the place
            if (Feet != null && WornAt("feet") is Wearable onFeet) WearOff(onFeet);
            if (Gloved != null && WornAt("hands") is Wearable onHands) WearOff(onHands);
            if (_scarfed && !Games.Disguise.On) _scarfed = false;
            if (Wearables.Banned)
            {
                if (WearZooming) ZoomOff(); if (_gecko) GeckoOff(); if (_scarfed) { _scarfed = false; Games.Disguise.Off(); }
                Feathered = OnWater = false; return;
            }
            PowerKeys(active && !aiDriven);
            if (TrailTo.HasValue && TrailPlayer != null) TrailTo = TrailPlayer.position;      // (a friend moves: the trail follows)
            if (TrailTo.HasValue && Flat(TrailTo.Value - transform.position).magnitude < 4f) { Say(TrailPlayer != null ? $"You've found {TrailName}." : $"You're at {TrailName}."); TrailTo = null; TrailName = null; TrailPlayer = null; }

            bool afoot = WearFree && !Soaring && !Winging && !Swimming && !Handstanding && OnToy == null && !Hurled && _hugFor <= 0f;
            if (!afoot) { Feathered = false; if (_gecko) GeckoOff(); if (!Swimming) OnWater = false; }
            if (afoot || Swimming && WearFree) Pond(active);
            if (!afoot) return;
            if (_cc.isGrounded || OnWater) AirJumped = 0;
            Gecko(active, ref wish);
            if (_gecko) { Feathered = false; return; }
            CloudJump();
            Feather(ref wish);
        }
        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);
        void Say(string line) { if (!aiDriven && !NetGame.Headless) Games.GamesHub.Hint(line, 2f); else if (NetGame.Headless) Debug.Log("[Wear] told: " + line); }

        // ------------------------------------------------------------------ the two keys

        void PowerKeys(bool mine)
        {
            if (!mine) { if (WearZooming && !_zoomTest) ZoomOff(); _powerDownAt = -1f; return; }
            Wearable first = null, chosen = null, next = null; bool after = false;
            foreach (var w in _wear)
            {
                if (w == null || w.kind == null || !w.kind.keyed) continue;
                if (first == null) first = w; if (after && next == null) next = w;
                if (w.kind.id == _power) { chosen = w; after = true; }
            }
            if (first == null) { _power = null; if (WearZooming) ZoomOff(); return; }
            if (chosen == null) { chosen = first; _power = first.kind.id; }
            bool busy = HandsHeld || BuildMode.Active || PointerMode || Aboard is Together.Ships.Ship && AtHelm;      // (the power key is the left hand's key while the hands are used)
            if (!busy && Controls.Down("next_power"))
            {
                chosen = next ?? first; _power = chosen.kind.id; if (WearZooming) ZoomOff(); _powerDownAt = -1f;
                Say(PowerLine());
            }
            string id = chosen.kind.id; bool down = !busy && Controls.Down("power"), held = !busy && Controls.Held("power");
            if (id == Wearables.Goggles) { GoggleZoom(held); return; }
            if (WearZooming) ZoomOff();
            if (id == Wearables.Locket || id == Wearables.Compass)      // a press, or held a moment: two things
            {
                if (down) { _powerDownAt = Time.time; _powerFired = false; }
                if (_powerDownAt < 0f) return;
                if (held && !_powerFired && Time.time - _powerDownAt >= 0.7f) { _powerFired = true; Told(id == Wearables.Locket ? MarkHere() : TrailOff()); }
                if (!held) { if (!_powerFired) Told(UsePower(id)); _powerDownAt = -1f; }
                return;
            }
            if (down) Told(UsePower(id));
        }
        void Told(string why) { if (!string.IsNullOrEmpty(why)) Say(char.ToUpperInvariant(why[0]) + why.Substring(1) + (why.EndsWith(".") || why.EndsWith("!") ? "" : ".")); }

        /// <summary>Uses the power of one I have on (the key, a companion, a test). at: where or at whom, for those that
        /// are aimed; what: a thing's catalogue id (the scarf) or a place's name (the compass). Null: done; otherwise why not.</summary>
        public string UsePower(string id, Vector3? at = null, string what = null)
        {
            var k = Wearables.KindOf(id); if (k == null) return "there is no such thing to wear";
            if (!HasOn(id)) return $"you don't have {Wearables.The(k)} on";
            if (Wearables.Banned) return "no powers during a paint fight";
            if (!k.keyed) return $"{Wearables.The(k)} {(Wearables.Plural(k) ? "work" : "works")} by {(Wearables.Plural(k) ? "themselves" : "itself")} while you have {(Wearables.Plural(k) ? "them" : "it")} on";
            if (id == Wearables.Goggles) return aiDriven ? "you see as far as you can already; the goggles are for eyes behind a screen" : "hold the key to look through them";
            if (id == Wearables.Blink) return DoBlink(at);
            if (id == Wearables.Locket) return _marked ? DoRecall() : MarkHere();
            if (id == Wearables.Magnet) return Hands.Instance != null ? Hands.Instance.MagnetTake(this, at) : "your hands aren't there";
            if (id == Wearables.Torc) return DoThunder(at);
            if (id == Wearables.Scarf) return DoScarf(what);
            if (id == Wearables.Compass) return DoTrail(what);
            return null;
        }

        // ------------------------------------------------------------------ hawk-eye goggles

        void GoggleZoom(bool held)
        {
            var cam = Camera.main; bool can = held && cam != null && !Drone.Full && _fov <= 0f && Games.Holder.Current == null && !Down && !Cine;
            if (!can) { if (WearZooming) ZoomOff(); return; }
            if (!WearZooming) { WearZooming = true; _zoomFov = cam.fieldOfView; }
            var mouse = Mouse.current; float wheel = mouse != null ? mouse.scroll.ReadValue().y : 0f;
            if (Mathf.Abs(wheel) > 0.01f) ZoomTimes = Mathf.Clamp(ZoomTimes * Mathf.Pow(1.25f, Mathf.Sign(wheel)), Wearables.ZoomLeast, Wearables.ZoomMost);
            float want = 2f * Mathf.Atan(Mathf.Tan(_zoomFov * 0.5f * Mathf.Deg2Rad) / ZoomTimes) * Mathf.Rad2Deg;
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, want, 1f - Mathf.Exp(-14f * Time.deltaTime));
            LookScale = 1f / ZoomTimes;      // (the mouse turns the view as far on the screen as it did)
        }
        void ZoomOff()
        {
            if (!WearZooming) return; WearZooming = false; LookScale = 1f;
            var cam = Camera.main; if (cam != null && _zoomFov > 1f) cam.fieldOfView = _zoomFov;
        }

        // ------------------------------------------------------------------ blink ring

        /// <summary>Whether I would fit standing with my feet there (nothing solid in the way but myself).</summary>
        bool FitsAt(Vector3 feet, float size)
        {
            float s = size, r = _cc.radius * s, h = Mathf.Max(_cc.height * s, 2 * r); var c = feet + Vector3.up * (h * 0.5f + 0.06f);
            int n = Physics.OverlapCapsuleNonAlloc(c - Vector3.up * (h * 0.5f - r), c + Vector3.up * (h * 0.5f - r), r * 0.95f, WearHits, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var col = WearHits[i]; if (col == null || col.transform.IsChildOf(transform)) continue;
                if (Hands.Instance != null && Hands.Instance.Held != null && col.transform.IsChildOf(Hands.Instance.Held.transform)) continue;
                var p = col.GetComponentInParent<Placed>(); if (p != null && p.GetComponent<Wearable>() != null) continue;
                return false;
            }
            return true;
        }
        /// <summary>Room to be this size where I stand.</summary>
        bool RoomFor(float size) => FitsAt(transform.position, size);

        /// <summary>The first solid thing along a line from my eyes (not me, not what I hold).</summary>
        bool WearCast(Vector3 from, Vector3 dir, float far, float radius, out RaycastHit hit)
        {
            hit = default; float nearest = float.MaxValue;
            foreach (var h in Physics.SphereCastAll(from, radius, dir, far, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.distance >= nearest || h.collider.transform.IsChildOf(transform)) continue;
                if (h.distance <= 0f && h.point == Vector3.zero) continue;      // (began inside it: no telling where)
                if (Hands.Instance != null && Hands.Instance.Held != null && h.collider.transform.IsChildOf(Hands.Instance.Held.transform)) continue;
                nearest = h.distance; hit = h;
            }
            return hit.collider != null;
        }

        string DoBlink(Vector3? at)
        {
            if (Time.time < _blinkNext) return $"the blink ring rests {Mathf.CeilToInt(_blinkNext - Time.time)} s more";
            if (!WearFree) return "you have to be on your feet, or in the air, to blink";
            float s = Size, r = _cc.radius * s + 0.06f; Vector3 eye = EyePoint, dir = head != null ? head.forward : transform.forward; float far = Wearables.BlinkFar;
            if (at.HasValue)
            {
                var to = at.Value + Vector3.up * (eyeHeight * s * 0.6f) - eye; if (to.magnitude < 0.8f) return "you are there already";
                if (to.magnitude > Wearables.BlinkFar + 0.5f) return $"that is {to.magnitude:0} m away: the ring reaches {Wearables.BlinkFar:0} m";
                far = to.magnitude; dir = to.normalized;
            }
            Vector3 feet; bool met = WearCast(eye, dir, far, 0.14f * Mathf.Min(s, 1f), out var hit);
            if (met && at.HasValue && hit.distance < far - 1.2f && hit.collider.GetComponentInParent<RemotePlayer>() == null) return "you can't see that spot from here: something is in the way";
            if (met && hit.normal.y > 0.6f && !at.HasValue) feet = hit.point + Vector3.up * 0.02f;      // a floor, the ground, a roof: stand on the spot looked at
            else
            {
                var spot = eye + dir * Mathf.Max(0f, (met ? hit.distance : far) - r - 0.1f);      // short of the wall, or as far as the ring reaches
                feet = Physics.Raycast(spot, Vector3.down, out var g, met ? 60f : eyeHeight * s + 2.5f, ~0, QueryTriggerInteraction.Ignore) && !g.collider.transform.IsChildOf(transform) ? g.point + Vector3.up * 0.02f : spot - Vector3.up * (eyeHeight * s);
            }
            // room to stand there? otherwise back along the way I came, a little at a time
            var back = Flat(eye - feet).sqrMagnitude > 0.01f ? Flat(eye - feet).normalized : -Flat(dir).normalized; bool fits = false;
            for (int i = 0; i < 12 && !fits; i++)
            {
                var tryAt = feet + back * (i * 0.25f); if (i > 0 && Physics.Raycast(tryAt + Vector3.up * 0.6f * s, Vector3.down, out var g2, 3f, ~0, QueryTriggerInteraction.Ignore)) tryAt.y = Mathf.Max(tryAt.y, g2.point.y + 0.02f);
                if (FitsAt(tryAt, s)) { feet = tryAt; fits = true; }
            }
            if (!fits) return "there is no room to stand there";
            if ((feet - transform.position).magnitude < 0.6f) return "you are there already";
            var from = transform.position; float yaw = _yaw, pitch = _pitch;
            Warp(feet); _yaw = yaw; _pitch = pitch; if (!_cc.isGrounded) { _fall = -0.5f; }
            _blinkNext = Time.time + Wearables.BlinkRest; LastBlink = feet;
            WearHub.Fx("blink", from + Vector3.up * 0.9f * s, feet + Vector3.up * 0.9f * s);
            Debug.Log($"[Wear] blinked {Vector3.Distance(from, feet):0.0} m, from {from} to {feet}");
            return null;
        }
        /// <summary>Where the ring last put me (tests read it).</summary>
        public Vector3 LastBlink { get; private set; }

        // ------------------------------------------------------------------ recall locket

        bool KeepsMark => HouseLayout.SaveEnabled && !NetGame.Headless && !aiDriven && !scripted;
        void ReadMark()
        {
            _markRead = true; if (!KeepsMark) return;
            var parts = PlayerPrefs.GetString("wear.mark", "").Split(';'); if (parts.Length != 4) return;
            var inv = System.Globalization.CultureInfo.InvariantCulture; var n = System.Globalization.NumberStyles.Float;
            if (float.TryParse(parts[0], n, inv, out float x) && float.TryParse(parts[1], n, inv, out float y) && float.TryParse(parts[2], n, inv, out float z) && float.TryParse(parts[3], n, inv, out float yaw)) { _mark = new Vector3(x, y, z); _markYaw = yaw; _marked = true; }
        }
        string MarkHere()
        {
            if (!HasOn(Wearables.Locket)) return "you don't have the recall locket on";
            if (!WearFree || Swimming) return "stand somewhere first";
            if (!_cc.isGrounded && !OnWater) return "stand on something first: the locket remembers where your feet are";
            _mark = transform.position; _markYaw = _yaw; _marked = true;
            if (KeepsMark) { var inv = System.Globalization.CultureInfo.InvariantCulture; PlayerPrefs.SetString("wear.mark", string.Format(inv, "{0:0.###};{1:0.###};{2:0.###};{3:0.#}", _mark.x, _mark.y, _mark.z, _markYaw)); }
            WearHub.Fx("mark", _mark + Vector3.up * 0.1f, _mark);
            Debug.Log($"[Wear] the locket marks {_mark}");
            if (!aiDriven) Say("The locket remembers this spot."); return null;
        }
        string DoRecall()
        {
            if (Time.time < _recallNext) return $"the recall locket rests {Mathf.CeilToInt(_recallNext - Time.time)} s more";
            if (!WearFree) return "you have to be on your feet, or in the air, or in the water";
            if ((_mark - transform.position).magnitude < 0.6f) return "you are on the spot it remembers";
            var from = transform.position; float s = Size; Warp(_mark + Vector3.up * 0.05f); _yaw = _markYaw; _pitch = 0f;
            _recallNext = Time.time + Wearables.RecallRest;
            WearHub.Fx("recall", from + Vector3.up * 0.9f * s, _mark + Vector3.up * 0.9f * s);
            Debug.Log($"[Wear] recalled {Vector3.Distance(from, _mark):0.0} m, to {_mark}");
            return null;
        }

        // ------------------------------------------------------------------ thunder torc

        string DoThunder(Vector3? at)
        {
            if (Time.time < _thunderNext) return $"the thunder torc rests {Mathf.CeilToInt(_thunderNext - Time.time)} s more";
            if (Down || _faint > 0f) return "not lying down";
            var from = EyePoint - Vector3.up * 0.2f * Size; var dir = at.HasValue ? (at.Value + Vector3.up * 0.9f - from) : head != null ? head.forward : transform.forward;
            if (dir.sqrMagnitude < 0.01f) dir = transform.forward; dir.Normalize();
            _thunderNext = Time.time + Wearables.ThunderRest;
            var net = NetGame.Instance; byte by = net != null ? (byte)net.MyId : (byte)0;
            int pushed = Hands.Instance != null ? Hands.Instance.ThunderPush(from, dir) : 0;
            WearHub.Thunder(by, from, dir, true);
            Debug.Log($"[Wear] thunder from {from} towards {dir}: {pushed} loose things pushed");
            return null;
        }

        // ------------------------------------------------------------------ chameleon scarf

        string DoScarf(string what)
        {
            if (Games.Disguise.On) { Games.Disguise.Off(); _scarfed = false; return null; }
            if (!WearFree || Swimming) return "you have to be on your feet for that";
            string id = !string.IsNullOrEmpty(what) ? what : Games.Disguise.LookedAtId(this);
            if (string.IsNullOrEmpty(id)) return "look at a thing first: you become one like it";
            if (Wearables.KindOf(id) != null) return "not one of these: pick something that stands about";
            if (!Games.Disguise.Become(id)) return "you can't become that";
            _scarfed = true; Debug.Log($"[Wear] the scarf: I am a {id}");
            return null;
        }

        // ------------------------------------------------------------------ pathfinder's compass

        struct Way { public string name; public Vector3 at; }
        List<Way> Ways()
        {
            var l = new List<Way>(); var me = transform.position;
            if (Cooking.Kitchen.FrontDoor(out var door, out var outward)) l.Add(new Way { name = "your front door", at = door + outward * 1.3f });
            var places = new List<Way>(); var town = Town.Town.One;
            if (town != null && town.Plan != null) foreach (var p in town.Plan.places) if (p != null && !string.IsNullOrEmpty(p.name)) places.Add(new Way { name = p.name, at = PlanDoc.World(p.at.x, p.at.y, 0) });
            places.Sort((a, b) => Flat(a.at - me).sqrMagnitude.CompareTo(Flat(b.at - me).sqrMagnitude)); l.AddRange(places);
            var net = NetGame.Instance; if (net != null) foreach (var o in net.Others) if (o != null && !Wearables.Unseen(o.id)) l.Add(new Way { name = net.NameOf(o.id) ?? o.playerName ?? "a friend", at = o.transform.position });
            return l;
        }
        string DoTrail(string what)
        {
            var ways = Ways(); if (ways.Count == 0) return "the compass knows nowhere to lead you";
            Way to;
            if (!string.IsNullOrEmpty(what))
            {
                string w = what.Trim().ToLowerInvariant(); if (w.StartsWith("the ")) w = w.Substring(4); int found = -1;
                if (w == "home" || w.Contains("my house") || w.Contains("front door")) found = ways.FindIndex(x => x.name == "your front door");
                if (found < 0) found = ways.FindIndex(x => x.name.ToLowerInvariant() == w || x.name.ToLowerInvariant() == "the " + w);
                if (found < 0) found = ways.FindIndex(x => x.name.ToLowerInvariant().Contains(w) || w.Contains(x.name.ToLowerInvariant().Replace("the ", "")));
                if (found < 0 && (w == "off" || w == "none" || w == "nowhere")) return TrailOff();
                if (found < 0) return $"the compass knows no place called {what}";
                to = ways[found]; _trailNo = found;
            }
            else
            {
                // each press: the next one along (home, then the places from the nearest, then whoever is here)
                _trailNo = Time.time - _trailAsked > 20f && !TrailTo.HasValue ? 0 : (_trailNo + 1) % ways.Count; to = ways[_trailNo];
            }
            _trailAsked = Time.time;
            if (Physics.Raycast(new Vector3(to.at.x, Mathf.Max(to.at.y, transform.position.y) + 220f, to.at.z), Vector3.down, out var g, 600f, ~0, QueryTriggerInteraction.Ignore) && to.name != "your front door" && Mathf.Abs(to.at.y) < 0.01f) to.at.y = g.point.y;
            TrailTo = to.at; TrailName = to.name; TrailPlayer = null;
            var net = NetGame.Instance; if (net != null) foreach (var o in net.Others) if (o != null && (net.NameOf(o.id) ?? o.playerName) == to.name) TrailPlayer = o.transform;
            Debug.Log($"[Wear] a trail to {to.name} at {to.at}, {Vector3.Distance(transform.position, to.at):0} m");
            if (!aiDriven) Say($"A trail to {to.name}, {Vector3.Distance(transform.position, to.at):0} m."); return null;
        }
        /// <summary>The friend the trail leads to, if it leads to somebody (it follows them).</summary>
        public Transform TrailPlayer { get; private set; }
        string TrailOff() { if (!TrailTo.HasValue) return "there is no trail"; TrailTo = null; TrailName = null; TrailPlayer = null; if (!aiDriven) Say("The trail goes out."); return null; }
        /// <summary>For checking: looks through the goggles as if the key were held (or lets go).</summary>
        public void TestZoom(bool on) { _zoomTest = on; GoggleZoom(on); }
        bool _zoomTest;

        // ------------------------------------------------------------------ featherfall cloak

        void Feather(ref Vector3 wish)
        {
            float dt = Time.deltaTime, slow = Wearables.FallSpeed * Mathf.Sqrt(Mathf.Max(Size, 0.05f));
            if (!Wears(Wearables.Cloak) || OnPogo || _cc.isGrounded || _fall > -slow + 0.01f) { Feathered = false; return; }
            // (gravity is taken off again just after this, in JumpStep: so I come down at exactly this speed)
            _fall = -slow + Gravity * dt; Feathered = true;
            // never head over heels: turned upright, and kept so
            _spin = Vector3.zero; _rollAt = -1f; Tuck = 0;
            if (Tumble != Quaternion.identity) { Tumble = Quaternion.RotateTowards(Tumble, Quaternion.identity, 420f * dt); if (Quaternion.Angle(Tumble, Quaternion.identity) < 1f) { Tumble = Quaternion.identity; _turned = Vector3.zero; } }
            // and steered: the air answers the walking keys nearly as the ground does
            _velocity = Vector3.Lerp(_velocity, Quaternion.Euler(0, MoveYaw, 0) * wish, 1f - Mathf.Exp(-3.2f * dt));
        }

        // ------------------------------------------------------------------ cloudstep anklets

        void CloudJump()
        {
            if (!Wears(Wearables.Anklets) || OwnWay || OnPogo || _cc.isGrounded || OnWater) return;
            if (Time.time - _jumpAsked > Mathf.Max(0.05f, Time.deltaTime * 1.5f) || Time.time - _groundAt < 0.12f || AirJumped >= Wearables.AirJumps) return;
            AirJumped++; _jumpAsked = -9f;
            _fall = JumpSpeed * Mathf.Sqrt(Size) * WearJump; _jumped = _boosting = true; Airborne = true; _airFor = 0; _lastFall = _fall;
            if (_stepOffset < 0) { _stepOffset = _cc.stepOffset; _cc.stepOffset = 0.03f; }
            NetGame.Instance?.Leapt();
            WearHub.Fx("step", transform.position, transform.position);
            Debug.Log($"[Wear] a jump off the air ({AirJumped} of {Wearables.AirJumps}) at {transform.position.y:0.0} m");
        }

        // ------------------------------------------------------------------ gecko gloves

        /// <summary>A wall I could be on: steep, standing still, not a door, not somebody, not a thing a hand could carry off.</summary>
        bool WallAt(Vector3 from, Vector3 dir, float far, out RaycastHit hit)
        {
            if (!WearCast(from, dir, far, 0.1f * Mathf.Min(Size, 1f), out hit)) return false;
            if (Mathf.Abs(hit.normal.y) > 0.42f) return false;
            var col = hit.collider; if (col is CharacterController || col.GetComponentInParent<Door>() != null || col.GetComponentInParent<RemotePlayer>() != null || col.GetComponentInParent<Avatars.AvatarBody>() != null || col.GetComponentInParent<Animals.Creature>() != null) return false;
            var rb = col.attachedRigidbody; if (rb != null && !rb.isKinematic) return false;
            var p = col.GetComponentInParent<Placed>(); if (p != null && !Hands.IsHeavy(p.Bounds)) return false;
            return true;
        }
        /// <summary>Would I be in something, standing there?</summary>
        bool Tight(Vector3 at)
        {
            float s = Size, r = _cc.radius * s, h = Mathf.Max(_cc.height * s, 2.2f * r); var c = at + _cc.center * s; var held = Hands.Instance != null ? Hands.Instance.Held : null;
            foreach (var q in Physics.OverlapCapsule(c + Vector3.up * (h / 2 - r), c - Vector3.up * (h / 2 - r - 0.08f * s), r * 0.92f, ~0, QueryTriggerInteraction.Ignore)) if (!q.transform.IsChildOf(transform) && (held == null || !q.transform.IsChildOf(held.transform))) return true;
            return false;
        }
        Vector3 _geckoAt; float _geckoDeep;
        /// <summary>On a wall by the gloves: where it is before my chest, which way it faces, and how much further in it is at my feet.</summary>
        internal bool OnWall(out Vector3 at, out Vector3 n, out float deeper) { at = _geckoAt; n = _geckoN; deeper = _geckoDeep; return _gecko && _geckoAt != Vector3.zero; }
        void GeckoOff()
        {
            _gecko = false; _geckoPush = 0; _geckoOut = 0; _geckoAt = Vector3.zero;
        }
        void Gecko(bool active, ref Vector3 wish)
        {
            float dt = Time.deltaTime, s = Size, r = _cc.radius * s;
            bool handsFree = Games.Holder.Current == null && (Hands.Instance == null || Hands.Instance.Held == null) && !HandsHeld && Charge <= 0f;
            if (!Wears(Wearables.Gecko) || !handsFree || OnPogo || OnLadder != null) { if (_gecko) GeckoOff(); return; }
            var t = transform; Vector3 chest = t.position + Vector3.up * 1.0f * s, feetUp = t.position + Vector3.up * 0.22f * s, brow = t.position + Vector3.up * 1.5f * s;
            float reach = r + 0.38f * s;
            if (!_gecko)
            {
                var go = wish.sqrMagnitude > 0.04f ? (Quaternion.Euler(0, MoveYaw, 0) * wish).normalized : Vector3.zero;
                bool into = Time.time > _geckoRest && go != Vector3.zero && WallAt(chest, go, reach, out var w) && Vector3.Dot(go, -Flat(w.normal).normalized) > 0.5f && WallAt(brow, -Flat(w.normal).normalized, reach + 0.15f * s, out _);
                _geckoPush = into ? _geckoPush + dt : 0f; if (!into || _geckoPush < 0.22f) return;
                WallAt(chest, go, reach, out var start); _geckoN = Flat(start.normal).normalized; _gecko = true; _geckoPush = 0;
                StopTumbling(); _fall = 0; _velocity = Vector3.zero; Debug.Log($"[Wear] onto a wall at {t.position}");
            }
            // still a wall in front of my chest or my feet?
            bool atChest = WallAt(chest, -_geckoN, reach + 0.2f * s + _geckoOut, out var hc), atFeet = WallAt(feetUp, -_geckoN, reach + 0.2f * s + _geckoOut, out var hf);
            float up = Mathf.Clamp(wish.z / Mathf.Max(walkSpeed * Pace, 0.01f), -1f, 1f), side = Mathf.Clamp(wish.x / Mathf.Max(walkSpeed * Pace, 0.01f), -1f, 1f);
            bool jump = Time.time - _jumpAsked < Mathf.Max(0.05f, dt * 1.5f), drop = aiDriven ? aiRise < -0.1f : active && Controls.Held("dive");
            if (jump)      // off the wall, backwards and up
            {
                GeckoOff(); _geckoRest = Time.time + 0.45f; Leap(_geckoN * 2.6f * Pace, JumpSpeed * 1.15f * Mathf.Sqrt(s) * WearJump); Debug.Log("[Wear] pushed off the wall"); return;
            }
            if (drop || !atChest && !atFeet && up <= 0.05f) { GeckoOff(); _geckoRest = Time.time + 0.5f; _fall = -0.5f; Debug.Log("[Wear] let go of the wall"); return; }
            if (!atChest && !atFeet)      // over the top: on, onto it
            {
                GeckoOff(); _geckoRest = Time.time + 0.6f; _velocity = -_geckoN * 2.2f * Pace; _fall = 0.6f; wish = Quaternion.Inverse(Quaternion.Euler(0, MoveYaw, 0)) * (-_geckoN * walkSpeed * Pace); Debug.Log($"[Wear] over the top at {t.position}"); return;
            }
            if (_cc.isGrounded && up < -0.05f) { GeckoOff(); _geckoRest = Time.time + 0.3f; return; }      // climbed down to the ground
            var hitNow = atChest ? hc : hf; var n = Flat(hitNow.normal); if (n.sqrMagnitude > 0.01f) _geckoN = Vector3.Slerp(_geckoN, n.normalized, 1f - Mathf.Exp(-10f * dt)).normalized;      // (round a bend in the wall)
            var along = Vector3.Cross(Vector3.up, -_geckoN);      // my right as I face the wall
            float speed = Wearables.ClimbSpeed * Pace;
            var want = along * side * speed * 0.8f - _geckoN * (Mathf.Max(0f, hitNow.distance - r * 0.2f) > 0.12f * s ? 1.2f : 0.25f);
            // a ledge over my head (a sill, a string of stones, a gutter): out along under it, up past its edge, and in again above it
            if (up > 0.05f)
            {
                var here = t.position + Vector3.up * 0.16f * s; float off = Mathf.Max(0, hitNow.distance + 0.1f * Mathf.Min(s, 1f) - r);      // (how far my front is from the wall)
                if (Tight(here)) { for (float d = 0.1f; d <= 1.2f - off / s; d += 0.1f) if (!Tight(t.position + _geckoN * (d * s)) && !Tight(here + _geckoN * (d * s))) { _geckoOut = 1.3f * s; want = along * side * speed * 0.8f + _geckoN * speed; up = 0; break; } }
                else if (_geckoOut > 0 && off > 0.04f * s && Tight(here - _geckoN * Mathf.Min(0.14f * s, off * 0.6f))) want = along * side * speed * 0.8f;
                else if (off < 0.12f * s) _geckoOut = 0;
            }
            wish = Quaternion.Inverse(Quaternion.Euler(0, MoveYaw, 0)) * want;
            _fall = up * speed + Gravity * dt;      // (JumpStep takes gravity off again: so this is the speed I go up the wall)
            if (_cc.isGrounded && up <= 0f) _fall = -1f;
            Airborne = false; _spin = Vector3.zero; AirJumped = 0;
            // hands and feet on the wall, one pair after the other (AvatarBody.Cling)
            _geckoAt = hitNow.point; _geckoDeep = atChest && atFeet ? Mathf.Clamp(Vector3.Dot(hc.point - hf.point, _geckoN), -0.25f, 0.25f) : 0f;
        }

        // ------------------------------------------------------------------ pond-skater sandals

        void Pond(bool active)
        {
            bool was = OnWater; OnWater = false;
            if (!Wears(Wearables.Sandals) || Time.time < _pondSkip) return;
            bool sink = aiDriven ? aiRise < -0.1f : active && Controls.Held("dive");
            var p = transform.position; float s = Size;
            if (sink) { if (was) _pondSkip = Time.time + 0.6f; return; }
            if (!Water.Over(p, out float top, out float bed) || top - bed < 0.15f) return;
            if (Swimming)      // in it already: Jump at the surface and I stand up on it
            {
                bool up = aiDriven ? aiRise > 0.1f : active && Controls.Held("jump");
                if (!up || top - (p.y + eyeHeight) > 0.3f) return;
                StopSwim(); _cc.enabled = false; transform.position = new Vector3(p.x, top + 0.01f, p.z); _cc.enabled = true;
                _fall = 0; _velocity = Vector3.zero; _jumpAsked = -9f; OnWater = true; _groundAt = Time.time; Water.Ring(new Vector3(p.x, top, p.z), 0.5f);
                Debug.Log($"[Wear] up out of the water onto it at {transform.position}"); return;
            }
            if (p.y > top + 0.03f || _fall > (was ? 1.0f : 0.05f)) return;      // over it, or on my way up (a jump off the water leaves it)
            if (p.y < top - 0.55f * s && !was) return;      // well in already (walked in along the bottom before they were on)
            if (Airborne)
            {
                if (-_fall > 9f) { _pondSkip = Time.time + 1.2f; return; }      // too hard: through the surface like anybody
                Water.Ring(new Vector3(p.x, top, p.z), Mathf.Clamp01(-_fall / 9f)); Land(-_lastFall); if (Down) return;
            }
            if (Mathf.Abs(p.y - top) > 0.002f) { _cc.enabled = false; transform.position = new Vector3(p.x, top, p.z); _cc.enabled = true; }
            if (_fall <= 0.05f) _fall = Gravity * Time.deltaTime;      // (taken off again in JumpStep: level)
            _groundAt = Time.time; OnWater = true; AirJumped = 0;
            if (!was) Debug.Log($"[Wear] standing on the water at {transform.position}");
            if (Flat(_velocity).sqrMagnitude > 0.3f && Time.time > _pondRing) { _pondRing = Time.time + 0.38f; Water.Ring(new Vector3(p.x, top, p.z), 0.22f); }
        }
    }
}
