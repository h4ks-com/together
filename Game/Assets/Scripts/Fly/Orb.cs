using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Together.Build;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Fly
{
    /// <summary>A ball of light let go of: every game flies it the same way from the same news, and each game says for its own
    /// player whether it hit. It goes through whoever it throws, and bursts on the first wall or ground its middle meets.
    /// Buildings are not harmed; only people are thrown, the further the bigger it was.</summary>
    public class Orb : MonoBehaviour
    {
        public const float Longest = 10f, Biggest = 45f, Smallest = 0.25f, Rest = 10f, Speed = 46f; const string Envelope = "orb";
        public static readonly List<Orb> All = new List<Orb>();
        /// <summary>(who threw it, how wide it was, who was hit): somebody has been sent flying.</summary>
        public static event System.Action<byte, float, string> Hit;

        /// <summary>How wide it is after so long: each second the same share bigger, so it starts in the hands and ends as big as a house.</summary>
        public static float Across(float charge, bool outside) { float d = Smallest * Mathf.Pow(Biggest / Smallest, Mathf.Clamp01(charge / Longest)); return outside ? d : Mathf.Min(d, 1.1f); }
        /// <summary>0 for the smallest, 1 for the biggest.</summary>
        public static float Power(float across) => Mathf.Clamp01(Mathf.Log(Mathf.Max(across, Smallest) / Smallest) / Mathf.Log(Biggest / Smallest));
        /// <summary>Between the palms, before the chest: as high and as far out as this person's own body (eye: how high
        /// their eyes are at their own size), so a fairy holds it at a fairy's chest and throws it from there.</summary>
        public static Vector3 Palms(Transform root, float size, float eye) => root.position + (Vector3.up * 0.773f + root.forward * 0.24f) * (Mathf.Clamp(eye, 0.1f, 5f) * size);
        /// <summary>Its middle: between the palms, then (too big for them) up and ahead of them, the way ahead still clear to see.</summary>
        public static Vector3 Centre(Transform root, float size, float eye, float r) => Palms(root, size, eye) + root.forward * (r * 0.6f) + Vector3.up * (Mathf.Max(0, r - 0.1f) * 1.3f);

        byte _by; float _across, _t; Vector3 _way, _ahead; string _look; Starheart _light; bool _metMe, _done; readonly HashSet<Avatars.AvatarBody> _met = new HashSet<Avatars.AvatarBody>();
        public float Wide => _across; public byte By => _by; public Vector3 Way => _way;

        public static void Throw(FirstPersonController me, float charge, Vector3 toward)
        {
            float across = Across(charge, Ride.Outside(me.transform.position)); var at = Centre(me.transform, me.Size, me.eyeHeight, across / 2); var way = (toward - at).normalized; var net = NetGame.Instance; byte id = net != null ? (byte)net.MyId : (byte)0;
            var ahead = Vector3.ProjectOnPlane(toward - me.transform.position, Vector3.up); ahead = ahead.sqrMagnitude > 0.04f ? ahead.normalized : me.transform.forward; Fly(id, at, way, across, StreakLook.Mine, ahead); string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
            if (net != null && net.InRoom) net.SendEnvelope(NetGame.Everyone, Envelope, string.Join(" ", new[] { at.x, at.y, at.z, way.x, way.y, way.z, across, ahead.x, ahead.z }.Select(F)) + " " + StreakLook.Mine);
            Debug.Log($"[Orb] thrown after {charge:0.0} s: {across:0.00} m across, from {at}");
        }
        static NetGame _heard;
        public static void Listen()
        {
            var net = NetGame.Instance; if (net == null || net == _heard) return; _heard = net;
            net.EnvelopeReceived += (from, kind, text, _) =>
            {
                if (kind == "orb.hit") { if (text != null && net.MyId.ToString() == text.Split(' ')[0]) Told(net.NameOf(from)); return; }
                if (kind != Envelope || text == null) return; var p = text.Split(new[] { ' ' }, 10); if (p.Length < 10) return; var v = new float[9];
                for (int i = 0; i < 9; i++) if (!float.TryParse(p[i], NumberStyles.Float, CultureInfo.InvariantCulture, out v[i]) || float.IsNaN(v[i])) return;
                Fly(from, new Vector3(v[0], v[1], v[2]), new Vector3(v[3], v[4], v[5]).normalized, Mathf.Clamp(v[6], Smallest, Biggest), p[9], new Vector3(v[7], 0, v[8]).normalized);
            };
        }
        static void Told(string who) { var me = Media.Radio.LocalPlayer(); if (me != null && !me.aiDriven) UI.Toasts.Say("star", $"{who ?? "Somebody"} went flying!", "orb"); LastTold = who; ToldAt = Time.time; }
        public static string LastTold; public static float ToldAt = -99f;

        static void Fly(byte by, Vector3 at, Vector3 way, float across, string look, Vector3 ahead)
        {
            var o = new GameObject("ball of light").AddComponent<Orb>(); o.transform.position = at; o._by = by; o._across = across; o._way = way; o._ahead = ahead; o._look = look; o._light = Starheart.Make(true);
        }
        void OnEnable() => All.Add(this);
        void OnDisable() { All.Remove(this); if (_light != null) Destroy(_light.gameObject); }

        void Update()
        {
            using var tookHere = Hitches.Took("flying things");
            if (_done) return; float dt = Mathf.Min(Time.deltaTime, 0.1f), r = _across / 2, step = Speed * dt; var from = transform.position; bool stop = false; _t += dt;
            foreach (var h in Physics.RaycastAll(from, _way, step, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
            {
                if (h.collider is CharacterController || h.collider.GetComponentInParent<FirstPersonController>() != null || h.collider.GetComponentInParent<RemotePlayer>() != null || h.collider.GetComponentInParent<Avatars.AvatarBody>() != null) continue;
                if (_t < 0.12f && _across > 1.2f) continue; step = h.distance; stop = true; break;
            }
            var to = from + _way * step; transform.position = to; if (_t > 7f || to.y < -30f) stop = true;
            Meet(from, to, stop ? r * 1.2f + 0.5f : r);
            if (_light != null) _light.Show(to, _across, StreakLook.Of(_look), Power(_across), null, _way * Speed);
            if (!stop) return;
            _done = true; if (_light != null) { _light.Burst(to, _across, StreakLook.Of(_look)); _light = null; } StartCoroutine(Gone());
        }
        IEnumerator Gone() { yield return new WaitForSeconds(5f); Destroy(gameObject); }      // (whoever of the shop's it knocked over gets up first)

        static Vector3 Nearest(Vector3 a, Vector3 b, Vector3 p) { var d = b - a; float l = d.sqrMagnitude; return l < 1e-6f ? b : a + d * Mathf.Clamp01(Vector3.Dot(p - a, d) / l); }
        /// <summary>A wall between keeps you safe, unless you and it are both out of doors.</summary>
        static bool Safe(Vector3 orb, Vector3 body)
        {
            if (Ride.Outside(body)) return false;
            foreach (var h in Physics.RaycastAll(orb, body - orb, (body - orb).magnitude, ~0, QueryTriggerInteraction.Ignore))
                if (!(h.collider is CharacterController) && h.collider.GetComponentInParent<RemotePlayer>() == null && h.collider.GetComponentInParent<Avatars.AvatarBody>() == null && h.collider.GetComponentInParent<FirstPersonController>() == null && h.collider.GetComponentInParent<Placed>() == null) return true;
            return false;
        }
        /// <summary>Away from it and on with it, and always somewhat up.</summary>
        Vector3 Shove(Vector3 orb, Vector3 body, out float speed)
        {
            float s = Power(_across); speed = 5.5f + 56f * Mathf.Pow(s, 1.6f); var away = body - orb; away.y *= 0.4f; away = away.sqrMagnitude > 1e-4f ? away.normalized : _way; 
            var v = _way * 0.6f + _ahead * 0.5f + away * 0.45f; v.y = 0;      // (the biggest are let go of from high up: it is still away from who threw it that they go)
            if (Vector3.Dot(v, _ahead) < 0.2f) v = _ahead + v * 0.3f; v.y = 0; v = v.normalized; v.y = Mathf.Max(v.y, Mathf.Lerp(0.45f, 0.6f, s)); return v.normalized * speed;
        }

        void Meet(Vector3 a, Vector3 b, float r)
        {
            var net = NetGame.Instance; var me = Media.Radio.LocalPlayer();
            if (me != null && !_metMe && (net == null || _by != net.MyId))
            {
                var mid = me.transform.position + Vector3.up * 0.9f * me.Size; var near = Nearest(a, b, mid);
                if ((mid - near).magnitude < r + 0.45f * me.Size && !Safe(near, mid))
                {
                    _metMe = true; var v = Shove(near, mid, out _); string who = net != null ? net.NameOf(_by) ?? "Somebody" : "Somebody";
                    // a giant is not bowled over by a marble
                    if (me.Size > 1.5f && _across < me.Size * 0.6f) net?.MyBody?.Flinch(v);
                    else if (me.Hurl(v, $"was sent flying by {who}'s ball of light")) { if (net != null && net.InRoom) net.SendEnvelope(NetGame.Everyone, "orb.hit", _by.ToString()); Hit?.Invoke(_by, _across, who); }
                }
            }
            foreach (var person in Npc.Bodies)
            {
                var body = person.BodyNow;
                if (body == null || _met.Contains(body)) continue; var mid = body.transform.position + Vector3.up * 0.9f; var near = Nearest(a, b, mid); if ((mid - near).magnitude > r + 0.45f || Safe(near, mid)) continue;
                _met.Add(body); var v = Vector3.ClampMagnitude(Shove(near, mid, out _), 8f); if (body.Flop(v, Vector3.Cross(Vector3.up, v).normalized * 5f)) StartCoroutine(UpAgain(body)); else body.Flinch(v);
                person.KnockedOver(_by);
            }
        }
        static IEnumerator UpAgain(Avatars.AvatarBody body) { yield return new WaitForSeconds(3f); if (body != null) body.GetUp(); }
    }
}
