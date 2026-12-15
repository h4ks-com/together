using Together.Net;
using UnityEngine;

namespace Together.Player
{
    /// <summary>Hugs. Use on somebody puts your arms round them; if they do the same it is a hug from both, and it lasts
    /// until somebody lets go. Walking away, or Use again, lets go.</summary>
    public partial class FirstPersonController
    {
        RemotePlayer _hugWho;
        float _hugFor, _hugAge;
        public RemotePlayer Hugging => _hugFor > 0f ? _hugWho : null;

        RemotePlayer _ahead; int _aheadFrame = -1;
        /// <summary>The person the pointer is on, near enough to touch, with nothing in between (null: nobody).</summary>
        public RemotePlayer PersonAhead()
        {
            if (_aheadFrame == Time.frameCount) return _ahead;
            _aheadFrame = Time.frameCount;
            _ahead = null;
            var net = NetGame.Instance;
            if (net == null || head == null || Seated || OnRide || Down || Airborne) return null;
            float skip = ThirdPerson ? _camDist : 0f, best = 1.7f + skip;
            var ray = new Ray(head.position, head.forward);
            foreach (var p in net.Others)
            {
                if (p == null || p.rideKey != null || p.Seated || (p.body != null && (p.body.Flopped || p.airborne))) continue;
                var feet = p.transform.position;
                var top = p.HeadAnchor.position + Vector3.up * 0.12f;
                // how near the pointer passes to the line of their body
                Vector3 up = top - feet, w0 = ray.origin - feet;
                float b = Vector3.Dot(ray.direction, up), c = Vector3.Dot(up, up), d = Vector3.Dot(ray.direction, w0), e = Vector3.Dot(up, w0), den = c - b * b;
                if (Mathf.Abs(den) < 1e-5f) continue;
                float along = (b * e - c * d) / den, high = Mathf.Clamp01((e + b * along) / c);
                if (along < skip * 0.8f || along > best) continue;
                if ((ray.GetPoint(along) - (feet + up * high)).magnitude > 0.24f) continue;
                best = along; _ahead = p;
            }
            if (_ahead != null && LookedAt(out var hit, best) && hit.distance < best - 0.3f && !hit.collider.transform.IsChildOf(_ahead.transform)) _ahead = null;
            return _ahead;
        }

        public bool HugSomeone(RemotePlayer p)
        {
            if (p == null || Seated || OnRide || Down || Airborne) return false;
            if (Hands.Instance != null && Hands.Instance.Held != null) { NetGame.Instance?.Notice("Your hands are full."); return false; }
            _hugWho = p; _hugFor = 4f; _hugAge = 0f;
            NetGame.Instance?.HugNow(p.id, true);
            return true;
        }

        public void StopHugging()
        {
            if (_hugFor <= 0f) return;
            _hugFor = 0f;
            NetGame.Instance?.HugNow(_hugWho != null ? _hugWho.id : (byte)0xFE, false);
            _hugWho = null;
        }

        /// <summary>In a hug: up close, facing them. True: nothing else moves me.</summary>
        bool HugStep(Vector3 wish)
        {
            if (_hugFor <= 0f) return false;
            float dt = Time.deltaTime;
            _hugAge += dt; _hugFor -= dt;
            var net = NetGame.Instance;
            // a hug from both goes on until somebody lets go
            bool both = _hugWho != null && net != null && net.HuggingMe(_hugWho.id);
            if (both) _hugFor = Mathf.Max(_hugFor, 1.2f);
            var to = _hugWho != null ? _hugWho.transform.position - transform.position : Vector3.one * 9f;
            float high = Mathf.Abs(to.y); to.y = 0;
            if (_hugWho == null || _hugWho.rideKey != null || high > 0.9f || to.magnitude > 2.2f || Airborne || (_hugAge > 0.5f && wish.sqrMagnitude > 0.05f) || Time.time - _jumpAsked < 0.1f || _hugFor <= 0f)
            {
                _hugFor = Mathf.Max(_hugFor, 0.01f);
                StopHugging();
                return false;
            }
            float size = net.MyBody != null ? net.MyBody.HipHeight / 0.85f : 1f;
            float near = 0.27f * size, d = to.magnitude;
            if (d > 0.02f)
            {
                _yaw = Mathf.LerpAngle(_yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 1f - Mathf.Exp(-10f * dt));
                // (nearer only: if both step in, the one who is close enough already stays put)
                if (d > near) _cc.Move(to / d * Mathf.Min(d - near, 1.6f * dt));
                else if (d < near * 0.75f) _cc.Move(-to / d * Mathf.Min(near - d, 0.6f * dt));
            }
            _cc.Move(Vector3.down * dt);
            _velocity = Vector3.zero;
            transform.rotation = Quaternion.Euler(0, _yaw, 0);
            _eye = Mathf.Lerp(_eye, eyeHeight, 1f - Mathf.Exp(-9f * dt));
            PlaceHead(0);
            return true;
        }
    }
}
