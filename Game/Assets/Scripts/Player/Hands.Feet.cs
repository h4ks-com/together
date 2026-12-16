using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Net;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Together.Player
{
    /// <summary>
    /// Feet, as the hands: Z is the left, X the right. A tap kicks where you are looking; held, the mouse swings the leg.
    /// And what a moving hand or foot does to what it meets: things are knocked the way it was going, as hard as it was
    /// going, and people feel it.
    /// </summary>
    public partial class Hands
    {
        class FootDrive
        {
            public bool on, tapped;
            public float swing, side, held, moved, t = -1f, to;      // t: how far through a kick it is (-1 not kicking)
            public Vector3 last; public bool had; public Vector3 velocity;
        }
        readonly FootDrive _footL = new FootDrive(), _footR = new FootDrive();
        Vector3 _pushLastR, _pushLastL; bool _pushHadR, _pushHadL;
        float _kickTest;      // (a test holds the right foot's key this long)

        /// <summary>A foot is being moved: the mouse is its, not the view's.</summary>
        public bool FootHeld { get; private set; }
        public (bool on, float swing, float side) FootNow(bool right) { var f = right ? _footR : _footL; return (f.on, f.swing, f.side); }
        public int ShovedCount { get; private set; }

        /// <summary>Kicks with this foot, as a tap of its key does (companions and tests).</summary>
        public void Kick(bool right, float pitch = 0f)
        {
            var f = right ? _footR : _footL;
            if (f.t >= 0f) return;
            f.on = true; f.t = 0f; f.side = 0f; f.swing = -22f;
            f.to = Mathf.Clamp(88f - pitch, 35f, 105f);
            // something light on the ground just out of reach in front: a step into it
            float size = NetGame.Instance != null && NetGame.Instance.MyBody != null ? NetGame.Instance.MyBody.HipHeight / 0.85f : 1f, best = 1.35f;
            Vector3 fwd = transform.forward, step = Vector3.zero;
            int n = Physics.OverlapSphereNonAlloc(transform.position + fwd * 0.7f + Vector3.up * 0.2f, 0.65f, _met, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var p = _met[i] != null ? _met[i].GetComponentInParent<Placed>() : null;
                if (p == null || p == _held) continue;
                var b = p.Bounds;
                var to = b.center - transform.position; to.y = 0;
                if (IsHeavy(b) || b.min.y > transform.position.y + 0.25f || to.magnitude > best || Vector3.Angle(fwd, to) > 32f) continue;
                best = to.magnitude;
                // (the foot goes by the floor nearly under the hip: that is where a low thing has to be)
                float reach = Mathf.Lerp(0.24f, 0.5f, Mathf.InverseLerp(0.1f, 0.35f, b.size.y)) * size, beside = Vector3.Dot(to, transform.right) - (right ? 0.09f : -0.09f) * size;
                step = fwd * Mathf.Max(0f, Vector3.Dot(to, fwd) - reach) + transform.right * beside;
            }
            _me.StepIn(step);
        }

        void FeetUpdate(Together.Avatars.AvatarBody body)
        {
            bool can = !_me.Seated && _me.Aboard == null && !_me.OnRide && !_me.Down && _me.Riding == null;
            FootHeld = false;
            Foot(_footL, "foot_left", false, can);
            Foot(_footR, "foot_right", true, can);
            if (body == null) return;
            foreach (var (f, c, right) in new[] { (_footL, body.leftFoot, false), (_footR, body.rightFoot, true) })
            {
                c.on = f.on; c.swing = f.swing; c.side = f.side;
                var at = body.FootPosition(right);
                if (!at.HasValue || !f.on) { f.had = false; f.velocity = Vector3.zero; continue; }
                if (f.had)
                {
                    f.velocity = (at.Value - f.last) / Mathf.Max(Time.deltaTime, 1e-4f);
                    if (f.velocity.magnitude < 25f) Shove(f.last, at.Value, f.velocity, 0.1f, true);
                }
                f.last = at.Value; f.had = true;
            }
        }

        void Foot(FootDrive f, string key, bool right, bool can)
        {
            float dt = Time.deltaTime;
            bool down = can && !_me.aiDriven && Controls.Down(key), held = can && !_me.aiDriven && Controls.Held(key);
            if (!can) { f.on = false; f.t = -1f; return; }
            if (down && f.t < 0f) { f.on = true; f.held = 0f; f.moved = 0f; f.swing = 6f; f.side = 0f; f.tapped = true; }
            if (held && f.t < 0f && f.on)
            {
                FootHeld = true;
                f.held += dt;
                var mouse = Mouse.current;
                var d = mouse != null ? mouse.delta.ReadValue() : Vector2.zero;
                f.moved += d.magnitude;
                f.swing = Mathf.Clamp(f.swing + d.y * 0.26f, -50f, 118f);
                f.side = Mathf.Clamp(f.side + d.x * 0.2f * (right ? 1f : -1f), -38f, 75f);
                return;
            }
            if (f.tapped && !held)
            {
                f.tapped = false;
                if (f.held < 0.24f && f.moved < 30f) Kick(right, _me.Pitch);      // only a tap: a quick kick
            }
            if (f.t >= 0f)
            {
                f.t += dt;
                const float back = 0.09f, through = 0.13f, stay = 0.1f;
                if (f.t < back) f.swing = Mathf.Lerp(0f, -24f, Mathf.SmoothStep(0, 1, f.t / back));
                else if (f.t < back + through) { float k = (f.t - back) / through; f.swing = Mathf.Lerp(-24f, f.to, k * k * (3f - 2f * k)); }
                else if (f.t < back + through + stay) f.swing = f.to;
                else { f.t = -1f; f.on = false; }
                return;
            }
            f.on = false;
        }

        /// <summary>The open hands, while they are being waved about.</summary>
        void HandsPush(Together.Avatars.AvatarBody body, bool using_)
        {
            if (body == null) return;
            // only a wave swats: a hand just brought up, one reaching out or down to something, and one only carried
            // along by walking go by as they always did (else nothing could be picked up without knocking it away)
            var walked = (transform.position - _pushBody) / Mathf.Max(Time.deltaTime, 1e-4f);
            _pushBody = transform.position;
            _handsUpFor = using_ ? _handsUpFor + Time.deltaTime : 0f;
            bool Wave(Vector3 v)
            {
                var own = transform.InverseTransformDirection(v - walked);
                return new Vector2(own.x, own.y * (own.y < 0f ? 0.6f : 0.85f)).magnitude > 1.6f;
            }
            void One(bool right, bool on, ref Vector3 last, ref bool had)
            {
                var at = on ? body.HandPosition(right) : null;
                if (!at.HasValue || body.Flopped) { had = false; return; }
                var v = (at.Value - last) / Mathf.Max(Time.deltaTime, 1e-4f);
                if (had && v.magnitude < 25f && Wave(v)) Shove(last, at.Value, v, 0.085f, false);
                last = at.Value; had = true;
            }
            bool free = using_ && !_me.aiDriven && _aiWant == null && _handsUpFor > 0.35f && _held == null && grip < 0.5f;      // (a closing hand is taking hold, not swatting)
            One(true, free && rightOn, ref _pushLastR, ref _pushHadR);
            One(false, free && leftOn, ref _pushLastL, ref _pushHadL);
        }

        Vector3 _pushBody; float _handsUpFor;
        static readonly Collider[] _met = new Collider[48];

        /// <summary>A hand or foot has gone from here to there, this fast: what it met goes the same way.</summary>
        void Shove(Vector3 from, Vector3 to, Vector3 v, float radius, bool foot)
        {
            float speed = v.magnitude;
            if (speed < 1f) return;
            if (foot && _slapCooldown <= 0f && speed > 2.2f) TrySlap(to, v, true);
            int n = Physics.OverlapCapsuleNonAlloc(from, to, radius, _met, ~0, QueryTriggerInteraction.Ignore);
            var dir = v / speed;
            for (int i = 0; i < n; i++)
            {
                var col = _met[i];
                if (col == null || col.transform.IsChildOf(transform)) continue;
                var flying = col.GetComponentInParent<Knocker>();
                if (flying != null)
                {
                    var rb = flying.GetComponent<Rigidbody>();
                    if (rb != null && !rb.isKinematic) Push(rb, dir, speed, foot, col.ClosestPoint(to));
                    continue;
                }
                var door = foot && speed > 3f ? col.GetComponentInParent<World.Door>() : null;
                if (door != null)
                {
                    var d = door.Target;
                    if (Time.time < _doorKickAt || d.secret || d.State != 0) continue;
                    _doorKickAt = Time.time + 0.8f;
                    Together.Games.Sounds.Play("thud", to, 0.8f, 1.1f);
                    if (!d.locked && NetGame.Instance != null) NetGame.Instance.RequestDoor(d, d.StateWanted(_me.transform.position));
                    continue;
                }
                var p = col.GetComponentInParent<Placed>();
                if (p == null) continue;
                if (IsHeavy(p.Bounds))
                {
                    if (foot && speed > 3f && Time.time > _thudAt + 0.25f) { _thudAt = Time.time; Stuff.Thud(p, null, to, speed * 0.6f); }      // it stands firm, but it's heard
                    continue;
                }
                var k = Knock(p, Vector3.zero, foot ? "a foot" : "a hand");
                if (k == null) continue;
                ShovedCount++;
                if (Carried == null) Carried = p;      // (so everyone sees it go)
                Stuff.Thud(p, null, to, speed * 0.7f);
                Push(k.rb, dir, speed, foot, k.box.ClosestPoint(to));
            }
        }
        float _doorKickAt;

        /// <summary>Test: a thing on a stand in front, and the open right hand swept across it, left to right.</summary>
        public System.Collections.IEnumerator SwatTest(System.Action<bool, string> say)
        {
            var body = NetGame.Instance.MyBody;
            string id = new[] { "mug", "plush_bear" }.FirstOrDefault(x => Resources.Load<GameObject>("Catalogue/" + x) != null);
            if (id == null || body == null) { say(false, "nothing to swat"); yield break; }
            var stand = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var at = body.HandTargetWorld(new Vector3(0.15f, -0.22f, 0.42f));
            stand.transform.localScale = new Vector3(0.3f, 0.02f, 0.3f);
            stand.transform.position = at + Vector3.down * 0.09f;
            string key = HouseLayout.NewKey();
            HouseLayout.Apply(new HouseLayout.State { key = key, id = id, present = true, pos = at + Vector3.down * 0.08f, rot = Quaternion.identity }, true);
            var p = Placed.All[key];
            _testUsing = true; _useRight = true; _useLeft = false;
            _offset = new Vector3(-0.3f, -0.18f, 0.42f);
            yield return new WaitForSeconds(1f);
            var from = p.transform.position; int was = ShovedCount;
            for (float t = 0; t < 0.22f; t += Time.deltaTime) { _offset.x = Mathf.Lerp(-0.3f, 0.6f, t / 0.22f); yield return null; }
            yield return new WaitForSeconds(0.3f);
            _testUsing = false;
            for (float t = 0; t < 6.5f && p.GetComponent<Rigidbody>() != null; t += Time.deltaTime) yield return null;
            var went = p.transform.position - from;
            say(ShovedCount > was && Vector3.Dot(went, transform.right) > 0.15f, $"swatted the {id} to the right: it went {Vector3.Dot(went, transform.right):0.00} m that way, {-went.y:0.00} m down");
            Destroy(stand);
            HouseLayout.Apply(new HouseLayout.State { key = key, id = id, present = false }, true);
        }

        // brought up to the speed it was met at (less for a heavy thing), never slowed; turned by where it was met
        static void Push(Rigidbody rb, Vector3 dir, float speed, bool foot, Vector3 at)
        {
            float limb = foot ? 5f : 1.6f, want = Mathf.Min(speed * (foot ? 1.1f : 0.95f), 10f) * Mathf.Min(1f, 1.5f * limb / (limb + rb.mass));
            float has = Vector3.Dot(rb.linearVelocity, dir);
            if (has >= want) return;
            var more = dir * (want - has);
            rb.linearVelocity += more * 0.8f;
            rb.AddForceAtPosition(more * 0.2f * rb.mass, at, ForceMode.Impulse);
        }
    }
}
