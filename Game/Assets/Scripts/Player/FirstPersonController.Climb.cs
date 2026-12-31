using Together.Avatars;
using Together.Build;
using Together.Moving;
using Together.Net;
using UnityEngine;

namespace Together.Player
{
    /// <summary>
    /// Up and down a ladder, hand over hand. Use takes hold of it; forward climbs and back goes down again, running keys climb
    /// faster, and at either end one steps off by itself. Jump lets go. The view stays the mouse's all the while: it is the body
    /// that faces the rungs. A companion goes to the other end without being told more than that.
    /// </summary>
    public partial class FirstPersonController
    {
        enum OnIt { Taking, Climbing, Leaving }
        Ladder _lad; OnIt _ladIs; int _ladWay, _ladFrame = -9; float _ladY, _ladK, _ladYaw, _ladYawFrom, _ladYawNow, _ladShut = -9f, _ladAsked = -9f; Spring _ladV; Vector3 _ladFrom, _ladPut, _ladTo, _ladCame;

        /// <summary>The ladder I am on (null: none).</summary>
        public Ladder OnLadder => _lad != null && _ladFrame >= Time.frameCount - 1 ? _lad : null;
        /// <summary>My hands and feet are on its rungs (not just stepping onto it from above, or off it).</summary>
        internal bool OnItsRungs => OnLadder != null && (_ladIs == OnIt.Climbing || _ladIs == OnIt.Taking && (_ladWay > 0 || _ladK > 0.5f) || _ladIs == OnIt.Leaving && _ladK < 0.45f);

        /// <summary>Takes hold of a ladder, at the end where I am.</summary>
        public void TakeLadder(Ladder l)
        {
            if (l == null || Seated || OnLadder != null || Aboard != null || Down) return;
            bool below = l.Below(this);
            // (on something of my own, or with a trolley in my hands: put at the other end, as ever)
            if (OnRide || Swimming || Winging || Soaring || Handstanding || OnToy != null || OnPogo || l.Rungs == null) { Warp(below ? l.top : l.bottom); return; }
            StopTumbling(); if (_gecko) GeckoOff(); _climbT = 0; _velocity = Vector3.zero; _fall = 0; _swimV = Vector3.zero;
            _lad = l; _ladIs = OnIt.Taking; _ladWay = below ? 1 : -1; _ladK = 0; _ladV.Set(0); _ladFrame = Time.frameCount; _ladPut = _ladFrom = _ladTo = transform.position; if (!below) _ladCame = transform.position; else if ((_ladCame - l.top).sqrMagnitude > 9f) _ladCame = Vector3.zero; _ladShut = -9f;
            _ladY = below ? Mathf.Clamp(transform.position.y, l.bottom.y, Mathf.Max(l.bottom.y, l.top.y - 1f * Size)) : LadderEnd(l);
            var f = l.Rungs.face; _ladYaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg; _ladYawFrom = _ladYawNow = transform.eulerAngles.y;
            if (!aiDriven && !NetGame.Headless) Together.Games.GamesHub.Hint(LadderKeys, 4f);
        }
        /// <summary>What the keys do on a ladder.</summary>
        public static string LadderKeys => $"{Controls.Describe(Controls.Get("forward")[0])} climbs, {Controls.Describe(Controls.Get("back")[0])} goes down, {Controls.Describe(Controls.Get("jump")[0])} lets go.";

        // (the last of the way up is a step: the feet leave the rungs before they are level with the floor)
        float LadderEnd(Ladder l) => Mathf.Max(l.bottom.y, l.top.y - 0.32f * Size);
        /// <summary>Where I am with my feet at this height of it.</summary>
        Vector3 BesideLadder(float y) { var p = _lad.Line(y) - _lad.Rungs.face * (0.32f * Mathf.Clamp(Size, 0.6f, 1.6f)); p.y = y; return p; }

        bool LadderStep(Vector3 wish, bool active)
        {
            if (_lad == null) { if (!ReferenceEquals(_lad, null)) { _lad = null; LadderFree(); } return false; }      // (the house was taken down with me on it)
            // something else has taken me from it: put elsewhere, on wings, in a seat
            if (_ladFrame < Time.frameCount - 1 || Seated || OnRide || Aboard != null || (transform.position - _ladPut).sqrMagnitude > 0.04f) { _lad = null; return false; }
            float dt = Time.deltaTime; _ladFrame = Time.frameCount; Vector3 at;
            if (_ladIs == OnIt.Taking)
            {
                _ladK = Mathf.Min(1f, _ladK + dt / (_ladWay > 0 ? 0.28f : 0.62f)); var to = BesideLadder(_ladY);
                float over = Mathf.SmoothStep(0, 1, _ladWay > 0 ? _ladK : _ladK / 0.75f), down = Mathf.SmoothStep(0, 1, _ladWay > 0 ? _ladK : (_ladK - 0.3f) / 0.7f);
                at = Vector3.Lerp(_ladFrom, to, over) + Sidestep(over, to); at.y = Mathf.Lerp(_ladFrom.y, to.y, down); _ladYawNow = Mathf.LerpAngle(_ladYawFrom, _ladYaw, over);
                if (_ladK >= 1f) _ladIs = OnIt.Climbing;
            }
            else if (_ladIs == OnIt.Climbing)
            {
                bool own = aiDriven && !scripted; float walk = Mathf.Max(0.01f, walkSpeed * Pace), want = own ? _ladWay : Mathf.Clamp(wish.z / walk, -1.7f, 1.7f), end = LadderEnd(_lad);
                if (_lad.lid != null && _lad.lid.State == 0) _ladShut = Time.time;
                if (Time.time - _ladShut < 0.7f)      // the hatch over my head is shut: up to it, and a push
                {
                    float head = Mathf.Max(_lad.bottom.y, _lad.top.y - (eyeHeight + 0.3f) * Size); if (_ladY <= head + 0.01f) end = head;
                    if (want > 0f && _ladY > head - 0.05f && _lad.lid.State == 0 && Time.time - _ladAsked > 1.5f) { _ladAsked = Time.time; if (NetGame.Instance != null) NetGame.Instance.RequestDoor(_lad.lid, 1); else _lad.lid.Set(1); }
                }
                _ladV.To(want * Mathf.Min(1.15f * Mathf.Sqrt(Size), _lad.Rungs.Pace(Size, 2.1f)), 4.5f, 1f, dt); _ladY += _ladV.x * dt;
                if (!own && Time.time - _jumpAsked < Mathf.Max(0.05f, dt * 1.5f)) { var off = _lad.Rungs.face * -1.5f; _lad = null; LadderFree(); Leap(off * Pace, 0.8f); return false; }
                bool aside = Mathf.Abs(wish.x) > 0.5f * walk && Mathf.Abs(want) < 0.1f && _ladY < _lad.bottom.y + 0.35f * Size;
                if (_ladY <= _lad.bottom.y && want < -0.05f || aside && !own) { transform.position = _ladPut = BesideLadder(_lad.bottom.y); _lad = null; LadderFree(); return false; }
                if (_ladY >= end) { _ladY = end; if (_ladV.x > 0) _ladV.Set(0); if (want > 0f && end >= LadderEnd(_lad) - 0.001f) { _ladIs = OnIt.Leaving; _ladK = 0; _ladTo = LadderOff(own); } }
                _ladY = Mathf.Max(_ladY, _lad.bottom.y); at = _ladFrom = BesideLadder(_ladY); _ladYawNow = _ladYaw;
            }
            else
            {
                _ladK = Mathf.Min(1f, _ladK + dt / 0.58f); var to = _ladTo; float over = Mathf.SmoothStep(0, 1, (_ladK - 0.28f) / 0.72f);
                at = Vector3.Lerp(_ladFrom, to, over) + Sidestep(over, to); at.y = Mathf.Lerp(_ladFrom.y, to.y, Mathf.SmoothStep(0, 1, _ladK / 0.55f)); _ladYawNow = Mathf.LerpAngle(_ladYaw, _yaw, over);
            }
            transform.position = _ladPut = at;
            // the body faces the rungs, the view is mine
            if (aiDriven && !scripted) _yaw = Mathf.MoveTowardsAngle(_yaw, _ladYaw, 300f * dt);
            float turn = Mathf.DeltaAngle(_ladYawNow, _yaw); if (!ThirdPerson && Mathf.Abs(turn) > 115f) { turn = Mathf.Clamp(turn, -115f, 115f); _yaw = _ladYawNow + turn; }
            transform.rotation = Quaternion.Euler(0, _ladYawNow, 0); _bodyYaw = _ladYawNow; _stepping = false;
            _eye = Mathf.Lerp(_eye, eyeHeight, 1f - Mathf.Exp(-9f * dt)); PlaceHead(turn);
            if (_ladIs == OnIt.Leaving && _ladK >= 1f) { _lad = null; LadderFree(); }
            return true;
        }

        /// <summary>Where the ladder stands up past the floor and one goes on beyond it, one steps round it, not through it.</summary>
        Vector3 Sidestep(float k, Vector3 to)
        {
            if (_ladIs == OnIt.Taking && _ladWay > 0) return Vector3.zero; var f = _lad.Rungs.face; var far = _ladIs == OnIt.Taking ? _ladFrom : to; var line = _lad.Line(_lad.top.y);
            if (_lad.head.y < _lad.top.y + 0.2f || Vector3.Dot(far - line, f) < 0.05f) return Vector3.zero; var side = Vector3.Cross(Vector3.up, f);
            return side * ((Vector3.Dot(far - line, side) < -0.1f ? -0.46f : 0.46f) * 4f * k * (1f - k));
        }

        /// <summary>Where I step off up there: on the side I went down from if I did, else the nearest floor with room for me, straight on or to either side. (A companion's map knows the one place.)</summary>
        Vector3 LadderOff(bool own)
        {
            var best = _lad.top; if (own) return best; var f = _lad.Rungs.face; var side = Vector3.Cross(Vector3.up, f); var line = _lad.Line(best.y); line.y = best.y;
            bool came = _ladCame != Vector3.zero; var near = came ? _ladCame : _ladFrom; near.y = best.y; float least = (best - near).magnitude + (came ? 0f : 0.05f), reach = 0.5f * Mathf.Max(0.8f, Size) + 0.03f;
            for (int i = 0; i < 3; i++)
            {
                var at = i == 0 ? line + f * reach : line - f * 0.34f + side * ((i == 1 ? 1f : -1f) * (0.4f + reach)); float d = (at - near).magnitude; if (d >= least || !Standable(at, out var y)) continue;
                least = d; best = new Vector3(at.x, y + 0.03f, at.z);
            }
            return best;
        }
        /// <summary>A floor there, about level with this, and room to stand on it.</summary>
        bool Standable(Vector3 at, out float y)
        {
            y = 0; bool got = false; int n = Physics.RaycastNonAlloc(at + Vector3.up * 0.4f, Vector3.down, _ledges, 0.6f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (!_ledges[i].collider.transform.IsChildOf(transform) && _ledges[i].normal.y > 0.8f && (!got || _ledges[i].point.y > y)) { got = true; y = _ledges[i].point.y; }
            if (!got) return false; float r = _cc.radius * Size; var foot = new Vector3(at.x, y, at.z);
            foreach (var c in Physics.OverlapCapsule(foot + Vector3.up * (r + 0.08f), foot + Vector3.up * Mathf.Max(r + 0.1f, eyeHeight * Size - 0.1f), r * 0.85f, ~0, QueryTriggerInteraction.Ignore)) if (!c.transform.IsChildOf(transform)) return false;
            return true;
        }

        /// <summary>On my own feet again.</summary>
        void LadderFree() { _cc.enabled = false; _cc.enabled = true; _velocity = Vector3.zero; _fall = -1f; _lastFall = 0; _lastSafe = transform.position; }

        /// <summary>On a ship's ladder (Ship.Walk): the body comes round to the rungs and the view stays where it is.</summary>
        internal void FaceRungs(float yaw)
        {
            float was = _rungYawAt == Time.frameCount - 1 ? _rungYaw : _bodyYaw; _rungYawAt = Time.frameCount;
            _rungYaw = _bodyYaw = Mathf.MoveTowardsAngle(was, yaw, 480f * Time.deltaTime); _stepping = false;
            Vector3 p = head.position; var q = head.rotation; transform.rotation = Quaternion.Euler(0, _rungYaw, 0); head.SetPositionAndRotation(p, q); _lastHeadTurn = Mathf.DeltaAngle(_rungYaw, _yaw);
        }
        float _rungYaw; int _rungYawAt = -9;
    }

    /// <summary>Whoever is on a ladder holds on to its rungs: me, and everybody I see. (Nobody needs telling: it shows from where they are.)</summary>
    [DefaultExecutionOrder(-20)]
    public class Climbers : MonoBehaviour
    {
        void LateUpdate()
        {
            using var tookHere = Hitches.Took("moving about");
            var net = NetGame.Instance; if (net == null) return;
            var me = GetComponent<FirstPersonController>();
            if (me != null && net.MyBody != null)
            {
                if (me.OnItsRungs) On(net.MyBody, me.OnLadder.Rungs);
                else if (me.Aboard is Together.Ships.Ship mine && mine.OnLadder(me.AboardAt, out var r)) { me.FaceRungs(mine.Yaw); On(net.MyBody, r); }
                else if (me.SlideRungs != null) On(net.MyBody, me.SlideRungs);
                else if (me.OnWall(out var wall, out var n, out float deeper)) { me.FaceRungs(Mathf.Atan2(-n.x, -n.z) * Mathf.Rad2Deg); net.MyBody.Cling(wall, n, deeper); }
            }
            foreach (var p in net.Fellows)
            {
                if (p == null || p.body == null || p.airborne || p.swimming || p.Seated) continue;
                if (p.aboard != null) { if (Together.Fly.Craft.Find(p.aboard) is Together.Ships.Ship ship && ship.OnLadder(p.aboardAt, out var r)) On(p.body, r); continue; }
                var at = p.transform.position;
                foreach (var l in Ladder.All) if (l.Holds(at) && Vector3.Dot(p.transform.forward, l.Rungs.face) > 0.3f) { On(p.body, l.Rungs); break; }
                foreach (var l in PoolSlide.All) if (l.Holds(at)) { On(p.body, l.Steps); break; }
                if (Together.Wear.Wearables.Wears(p.id, Together.Wear.Wearables.Gecko)) OnWall(p, at);
            }
        }
        static readonly RaycastHit[] Hits = new RaycastHit[8];
        /// <summary>Somebody with the gecko gloves on, off the ground and close before a wall, is on it.</summary>
        static void OnWall(RemotePlayer p, Vector3 at)
        {
            float s = p.body.Grown; var fwd = p.transform.forward; if (First(p, at + Vector3.up * 0.3f * s, Vector3.down, 0.42f * s, out _)) return;
            bool chest = First(p, at + Vector3.up * 1.0f * s, fwd, 0.85f * s, out var a), feet = First(p, at + Vector3.up * 0.22f * s, fwd, 0.85f * s, out var b); if (!chest && !feet) return;
            var h = chest ? a : b; var n = h.normal; n.y = 0; if (n.sqrMagnitude < 0.5f) return; n.Normalize(); p.body.Cling(h.point, n, chest && feet ? Mathf.Clamp(Vector3.Dot(a.point - b.point, n), -0.25f, 0.25f) : 0f);
        }
        static bool First(RemotePlayer p, Vector3 from, Vector3 way, float far, out RaycastHit hit)
        {
            hit = default; float best = far + 1f; int n = Physics.RaycastNonAlloc(from, way, Hits, far, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (Hits[i].distance < best && !Hits[i].collider.transform.IsChildOf(p.transform) && !(Hits[i].collider is CharacterController)) { best = Hits[i].distance; hit = Hits[i]; }
            return best <= far;
        }
        static void On(AvatarBody b, Rungs r) { if (b.rungTrod == null) { var f = b; b.rungTrod = at => Together.Media.Footsteps.Rung(f, at); } b.Climb(r); }
    }
}
