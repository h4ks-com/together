using Together.Build;
using Together.Fly;
using UnityEngine;

namespace Together.Player
{
    /// <summary>Flying in the flying shoes, which is nothing like flying on wings: no beat and no glide. I go exactly where I look,
    /// stop and hang still when I let go, burst away with Run, rise with Jump and sink with Swim down; into the ground at speed
    /// is a landing on one knee. Indoors they only float me about.</summary>
    public partial class FirstPersonController
    {
        /// <summary>The shoes I have on, and whether I am up in the air in them.</summary>
        public Shoes Feet { get; private set; }
        public bool Soaring { get; private set; }
        /// <summary>How fast I run, with what is on my feet.</summary>
        public float RunNow => runSpeed * (Feet != null && Feet.kind != null ? Feet.kind.run : 1f) * Pace;
        public float SoarSpeed => Soaring ? _soarV.magnitude : 0f;
        Vector3 _soarV; float _kneel, _swimTap, _fov, _fovWide; const float SoarCeiling = 260f;

        public void ShoesOn(Shoes s)
        {
            if (s == null || s.kind == null || s == Feet || s.Taken) return;
            if (Feet != null) ShoesOff();
            if (s.kind.flies && Worn != null) { if (Winging && Worn.Gap > 1.2f) return; WingsOff(); }      // (one way of flying at a time)
            Feet = s; s.Took(this); Debug.Log($"[Shoes] {s.kind.id} on");
        }
        public void ShoesOff()
        {
            if (Feet == null) return;
            var s = Feet; if (Soaring) Alight(); Feet = null; s.PutDown(this); Debug.Log($"[Shoes] {s.kind.id} off at {s.transform.position}");
        }
        /// <summary>The shoes went away while on (the house changed, the game is closing): off, without putting them
        /// anywhere; the house keeps them where they were put on (Player/WornSave.cs puts them back on later).</summary>
        public void ShoesGone() { if (Feet == null) return; var s = Feet; if (Soaring) Alight(); Feet = null; Debug.Log($"[Shoes] {(s.kind != null ? s.kind.id : "?")} gone from the house"); }
        bool TakeShoesOff()
        {
            if (Feet == null) return false;
            if (Soaring && Feet.Gap > 1.2f) { if (Time.time > _wingToldAt) { _wingToldAt = Time.time + 3f; UI.Toasts.Say("coin", $"Not {Feet.Gap:0} meters up! Land first.", "shoes"); } return true; }
            ShoesOff(); return true;
        }

        void Alight() { Soaring = false; aiFly = false; aiClimb = 0; _velocity = Vector3.ClampMagnitude(new Vector3(_soarV.x, 0, _soarV.z), RunNow); _fall = Mathf.Min(-1f, _soarV.y * 0.5f); _lastFall = 0; _soarV = Vector3.zero; }

        /// <summary>The view opens a little with speed.</summary>
        void Widen()
        {
            if (aiDriven || head == null || Cine) return; var cam = Camera.main; if (cam == null || Drone.Full) return;      // (the cinematic camera has its own lens)
            float want = Soaring ? 13f * Mathf.InverseLerp(12f, Shoes.Dash, _soarV.magnitude) : 0f; if (_fovWide < 0.01f && want < 0.01f) { if (_fov > 0) { cam.fieldOfView = _fov; _fov = 0; } return; }
            if (_fov <= 0) _fov = cam.fieldOfView; _fovWide = Mathf.Lerp(_fovWide, want, 1f - Mathf.Exp(-4f * Time.deltaTime)); cam.fieldOfView = _fov + _fovWide;
        }

        float _fitUntil;
        /// <summary>For checking: what last stood in the way of floating on, and what was done about it.</summary>
        public string FitWhy = "";
        static readonly RaycastHit[] FitHits = new RaycastHit[24];

        /// <summary>Floating indoors towards a way through that I would fit if I were lower (a doorway, under its lintel) or
        /// higher (over a step or a sill): how far down (below 0) or up to go so I pass, never onto the floor or into the
        /// ceiling. 0: nothing in the way, or no height that would get me through.</summary>
        float FitThrough(Vector3 across)
        {
            if (across.sqrMagnitude < 0.04f) return 0f;
            var dir = across.normalized; float s = transform.lossyScale.y, r = _cc.radius * s, h = Mathf.Max(_cc.height * s, 2 * r);
            var c = transform.position + _cc.center * s; float ahead = 0.25f + across.magnitude * 0.3f;
            bool Blocked(float dy, out float hitY)
            {
                hitY = 0; var p0 = c + Vector3.up * (dy - (h / 2 - r)); var p1 = c + Vector3.up * (dy + (h / 2 - r));
                int n = Physics.CapsuleCastNonAlloc(p0, p1, r * 0.96f, dir, FitHits, ahead, ~0, QueryTriggerInteraction.Ignore);
                float best = float.MaxValue; bool any = false;
                for (int i = 0; i < n; i++)
                {
                    var hc = FitHits[i].collider; if (hc is CharacterController || hc.transform.IsChildOf(transform) || FitHits[i].distance <= 0f) continue;
                    if (Vector3.Dot(FitHits[i].normal, dir) > -0.2f) continue;      // (only what faces me: a wall alongside isn't in the way)
                    var door = hc.GetComponentInParent<Together.World.Door>(); if (door != null && door.Target.WalkThrough) continue;      // (a door that opens as I come: it is the frame round it that counts)
                    if (FitHits[i].distance < best) { best = FitHits[i].distance; hitY = FitHits[i].point.y; any = true; if (dy == 0) _fitHit = hc; }
                }
                return any;
            }
            if (!Blocked(0, out float y)) return 0f;
            float Told(float by) { FitWhy = $"{(_fitHit != null ? Path(_fitHit.transform) : "?")} at {y - (c.y - h / 2):0.00} m above my feet: {(by == 0 ? "no way past" : by.ToString("0.00"))}"; return by; }
            float feet = c.y - h / 2, floorGap = 3f, roofGap = 3f;
            if (Physics.Raycast(c, Vector3.down, out var fh, 4f, ~0, QueryTriggerInteraction.Ignore)) floorGap = feet - fh.point.y;
            if (Physics.Raycast(c, Vector3.up, out var uh, 4f, ~0, QueryTriggerInteraction.Ignore)) roofGap = uh.point.y - (c.y + h / 2);
            bool high = y > c.y;      // the head meets it (a lintel): lower; else the feet do (a sill, a step): higher
            float room = (high ? floorGap : roofGap) - _cc.skinWidth * s - 0.08f;      // (never down to touching it)
            for (float d = 0.08f; d <= room; d += 0.08f) if (!Blocked(high ? -d : d, out _)) return Told(high ? -d : d);
            if (room > 0.02f && !Blocked(high ? -room : room, out _)) return Told(high ? -room : room);
            return Told(0f);
        }
        Collider _fitHit;
        static string Path(Transform t) { string s = t.name; for (int i = 0; i < 3 && t.parent != null; i++) { t = t.parent; s = t.name + "/" + s; } return s; }

        /// <summary>A frame in the flying shoes. True if it has moved me.</summary>
        bool SoarStep(bool active)
        {
            Widen();
            if (Feet == null || Feet.kind == null) return false;
            if (!Feet.gameObject.activeInHierarchy) { ShoesOff(); return false; }
            if (!Feet.kind.flies) return false;
            float dt = Time.deltaTime; bool keys = active && !aiDriven;
            if (!Soaring)
            {
                if (_kneel > 0)      // down on one knee: the last of the speed runs out
                {
                    _kneel -= dt; if (Down || Seated || Swimming) { _kneel = 0; return false; }
                    _soarV *= Mathf.Exp(-5f * dt); transform.rotation = Quaternion.Euler(0, _yaw, 0); _eye = Mathf.Lerp(_eye, eyeHeight * (_kneel > 0.28f ? 0.62f : 1f), 1f - Mathf.Exp(-13f * dt)); PlaceHead(0);
                    _cc.Move(new Vector3(_soarV.x, -3f, _soarV.z) * dt); _velocity = Vector3.zero; _fall = -1f; return true;
                }
                if (Down || Seated || Aboard != null || OnRide || OnToy != null || Handstanding) return false;
                bool tap = keys && Controls.Down("jump"), twice = tap && Swimming && Time.time - _swimTap < 0.4f; if (tap && Swimming) _swimTap = Time.time;      // (out of the water: twice, quickly)
                bool again = tap && !Swimming && Airborne && _airFor > 0.1f, caught = !Swimming && Airborne && _fall < -8.5f && Feet.Gap > 2f;
                if (!again && !caught && !twice && !(aiDriven && aiFly && !Swimming)) return false;
                if (Swimming) StopSwim();
                _soarV = new Vector3(_velocity.x, caught ? _fall * 0.5f : 7.5f, _velocity.z); StopTumbling(); Soaring = true; _jumpAsked = -9f; Debug.Log($"[Shoes] up at {transform.position}");
            }
            if (Down || Seated || OnRide || Aboard != null) { Alight(); return false; }

            bool outside = Ride.Outside(transform.position), climb = keys && Controls.Held("jump"), sink = keys && Controls.Held("dive"), dash = keys && Controls.Held("run");
            float gap = Feet.Gap, top = !outside ? 3.2f : dash ? Shoes.Dash : Shoes.Cruise; Vector3 want = Vector3.zero; bool going = false;
            if (aiDriven) { want = Quaternion.Euler(0, _yaw, 0) * new Vector3(0, 0, Mathf.Clamp(aiMove.z, 0, outside ? Shoes.Dash : 3.2f)); want.y = aiClimb; going = want.sqrMagnitude > 0.01f; }
            else if (keys)
            {
                float x = (Controls.Held("right") ? 1 : 0) - (Controls.Held("left") ? 1 : 0), z = (Controls.Held("forward") ? 1 : 0) - (Controls.Held("back") ? 1 : 0);
                if (x != 0 || z != 0)
                {
                    float tilt = Mathf.Abs(_pitch) < 4f ? 0 : _pitch - Mathf.Sign(_pitch) * 4f;
                    want = Quaternion.Euler(tilt, _yaw, 0) * Vector3.ClampMagnitude(new Vector3(x * 0.6f, 0, z < 0 ? z * 0.5f : z), 1f) * top; going = true;
                }
                if (climb) { want.y = Mathf.Max(want.y, 0) + (outside ? 14f : 2f); going = true; }
                if (sink) { want.y = Mathf.Min(want.y, 0) - (outside ? 16f : 2f); going = true; }
            }
            if (outside && World.Gifts.Wind > 1f) { want.x *= World.Gifts.Wind; want.z *= World.Gifts.Wind; }      // (the Wanderer's wind behind me)
            if (AutoOn) { want = !outside ? Vector3.ClampMagnitude(_autoV, 3.2f) : _autoV; going = true; climb = sink = false; }      // (the autopilot holds what it was given)
            if (gap > SoarCeiling - 20f) want.y = Mathf.Min(want.y, (SoarCeiling - gap) * 0.6f);
            if (want.y < 0 && sink && want.sqrMagnitude < 400f) want.y = Mathf.Max(want.y, -(1.2f + gap * 1.6f));      // (sinking on purpose ends on my feet; flying into the ground is my own affair)
            if (aiDriven && want.y < 0 && aiClimb > -18f) want.y = Mathf.Max(want.y, -(0.8f + gap * 1.2f));
            bool water = World.Water.Over(transform.position, out float surface, out _) && transform.position.y < surface + 0.1f && _soarV.y <= 0.5f;
            if (water && (sink || _soarV.y < -6f)) { World.Water.Splash(new Vector3(transform.position.x, surface, transform.position.z), Mathf.Clamp01(_soarV.magnitude / 25f)); _velocity = Vector3.ClampMagnitude(_soarV, 4f); Alight(); return false; }
            if (water) want.y = Mathf.Max(want.y, 2f);
            bool faster = want.sqrMagnitude > _soarV.sqrMagnitude; float k = !going ? 4.4f : faster ? 2.3f : 4f;
            _soarV = Vector3.Lerp(_soarV, want, 1f - Mathf.Exp(-k * dt)); if (!outside && _soarV.magnitude > 4f) _soarV = Vector3.Lerp(_soarV, Vector3.ClampMagnitude(_soarV, 4f), 1f - Mathf.Exp(-14f * dt));

            if (!outside && going) { float fit = FitThrough(new Vector3(want.x, 0, want.z)); if (fit != 0) { _fitUntil = Time.time + 0.35f; _soarV.y = fit < 0 ? Mathf.Min(_soarV.y, Mathf.Max(fit * 5f, -3f)) : Mathf.Max(_soarV.y, Mathf.Min(fit * 5f, 3f)); } }
            float turned = FaceAir(dt); _eye = Mathf.Lerp(_eye, eyeHeight, 1f - Mathf.Exp(-9f * dt)); PlaceHead(turned);      // (my body the way I look; locked, with only the view turning, while the autopilot has it)
            var before = transform.position; var asked = _soarV; _cc.Move(_soarV * dt); var did = (transform.position - before) / Mathf.Max(dt, 1e-4f);
            if (FellOut(transform.position)) { _cc.enabled = false; transform.position = _lastSafe + Vector3.up * 0.1f; _cc.enabled = true; Alight(); return true; }
            _velocity = Vector3.zero; _fall = 0;
            if (_cc.isGrounded && asked.y <= 0.1f && !climb && !(aiDriven && aiClimb > 0.1f) && !(Time.time < _fitUntil && !sink))
            {
                _lastSafe = transform.position; float across = new Vector2(asked.x, asked.z).magnitude;
                if (asked.y < -9f) { Debug.Log($"[Shoes] down on one knee at {transform.position}, {asked.magnitude:0.0} m/s"); _soarV = new Vector3(asked.x, 0, asked.z) * 0.4f; var keep = _soarV; Alight(); _velocity = Vector3.zero; _soarV = keep; _kneel = 0.85f; _groundAt = Time.time; return true; }
                // indoors they only float me about: touching the floor while going along (under a doorway, say) isn't landing;
                // sinking on purpose, coming down, or hanging still on it is
                bool land = outside ? across < 6f || sink : sink || asked.y < -0.5f || across < 0.3f;
                if (land) { Debug.Log($"[Shoes] down at {transform.position}, {did.magnitude:0.0} m/s"); Alight(); _groundAt = Time.time; return true; }
                _soarV.y = 0f;      // (fast and nearly level: skims along it)
            }
            else if (did.magnitude < asked.magnitude * 0.6f) _soarV = Vector3.Lerp(_soarV, did, 1f - Mathf.Exp(-14f * dt));      // up against something
            return true;
        }
    }
}
