using System.Collections.Generic;
using System.Linq;
using Together.Avatars;
using Together.Build;
using Together.Cooking;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Fly
{
    /// <summary>
    /// Shoes to wear: the comet ones fly, the swift ones run twice as fast. Use puts them on, and then nobody sees them, only
    /// what they do; the key that hangs a jacket up takes them off again, onto the ground in front. Every game draws the
    /// streak, the rings of air and the way the body lies from how their wearer moves.
    /// </summary>
    [DefaultExecutionOrder(201)]      // (after the bodies have been posed: the streak starts at the feet)
    public class Shoes : MonoBehaviour, IUsable, IWorded
    {
        public class Kind { public string id, name; public bool flies; public float run = 1f; }
        static readonly Dictionary<string, Kind> Kinds = new[]
        {
            new Kind { id = "shoes_comet", name = "flying shoes", flies = true },
            new Kind { id = "shoes_swift", name = "running shoes", run = 2f },
        }.ToDictionary(k => k.id);
        public static Kind KindOf(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            int cut = id.IndexOfAny(new[] { '@', '#', '~' });
            return Kinds.TryGetValue(cut < 0 ? id : id.Substring(0, cut), out var k) ? k : null;
        }
        public static void Attach(GameObject go, string id) { var k = KindOf(id); if (k == null || go.GetComponent<Shoes>() != null) return; var s = go.AddComponent<Shoes>(); s.kind = k; s.placed = go.GetComponent<Placed>(); }
        public static readonly List<Shoes> All = new List<Shoes>();
        public static Shoes ByKey(string key) => key != null && Placed.All.TryGetValue(key, out var p) && p != null ? p.GetComponent<Shoes>() : null;

        public const float Cruise = 30f, Dash = 51f;      // (three times the wings' 10 and 17)
        public Kind kind { get; private set; }
        public Placed placed { get; private set; }
        public float Flat { get; private set; }
        public float Gap { get; private set; }
        /// <summary>How far over they fly into a bend (degrees, + to the right): for the view.</summary>
        public float Bank => _bank.x;
        Moving.Spring _bank;
        public float Speed => _v.magnitude;
        public Streak Trail { get; private set; }
        public int Rings { get; private set; }

        readonly List<Renderer> _hid = new List<Renderer>(); readonly List<Collider> _off = new List<Collider>();
        bool _worn, _flew, _burst; Vector3 _from, _lastAt, _v; float _alone, _lastYaw, _turn, _puffAt, _foot; AvatarBody _body; AudioSource _wind, _bang; static AudioClip _boom;

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); var me = Media.Radio.LocalPlayer(); if (me != null && me.Feet == this) me.ShoesGone(); Let(); }
        void OnDestroy() { if (Trail != null) Destroy(Trail.gameObject); }

        // ------------------------------------------------------------------ who has them on

        public bool Who(out Transform root, out AvatarBody body, out bool mine, out bool flying, out string look)
        {
            root = null; body = null; mine = flying = false; look = null; var net = NetGame.Instance; var me = Media.Radio.LocalPlayer();
            if (me != null && me.Feet == this) { root = me.transform; body = net != null ? net.MyBody : null; mine = true; flying = me.Soaring; look = StreakLook.Mine; return true; }
            if (net != null && placed != null) foreach (var o in net.Others) if (o != null && o.shoeKey == placed.key) { root = o.transform; body = o.body; flying = o.soaring; look = o.streak; return true; }
            return false;
        }
        public bool Taken => Who(out _, out _, out _, out _, out _);
        public string Word(FirstPersonController me) => kind == null || me == null || Taken ? null : "put on";
        public void Use(FirstPersonController by)
        {
            if (kind == null || by == null || Taken) return; var net = NetGame.Instance;
            if (net != null && placed != null && net.HeldByOther(placed.key)) return;
            by.ShoesOn(this);
        }

        static string Key(string action) => Controls.Describe(Controls.Get(action)[0]);
        public void Took(FirstPersonController me)
        {
            NetGame.Instance?.SendHandGrab(placed.key, true);
            if (me.aiDriven || WornSave.Quiet) return;
            UI.Toasts.Say("coin", kind.flies
                ? $"You're wearing the flying shoes. Jump, and press {Key("jump")} again in the air: {Key("forward")} flies where you look, let go and you hang still, {Key("run")} bursts away, {Key("jump")} rises and {Key("dive")} sinks. Your streak's colors are in the Streak app on your phone. {Key("hang")} takes them off."
                : $"You're wearing the running shoes: hold {Key("run")} and you run twice as fast. {Key("hang")} takes them off.", "shoes");
        }
        /// <summary>Taken off: side by side on the ground, a step in front of whoever wore them.</summary>
        public void PutDown(FirstPersonController me)
        {
            var rot = me.transform.rotation; var at = me.transform.position + rot * new Vector3(0, 0, 0.6f);
            if (Physics.SphereCast(me.transform.position + Vector3.up * 0.5f, 0.15f, rot * Vector3.forward, out var h, 0.8f, ~0, QueryTriggerInteraction.Ignore)) at = me.transform.position + rot * new Vector3(0, 0, Mathf.Max(0.05f, h.distance - 0.1f));
            Let();
            if (Physics.Raycast(at + Vector3.up * 0.9f, Vector3.down, out var g, 4f, ~0, QueryTriggerInteraction.Ignore)) at.y = g.point.y; else at.y = me.transform.position.y;
            var s = new HouseLayout.State { key = placed.key, id = placed.catalogueId, present = true, pos = at, rot = Quaternion.Euler(0, me.transform.eulerAngles.y, 0) };
            transform.SetPositionAndRotation(s.pos, s.rot); var net = NetGame.Instance; if (net != null) net.SendHandPlace(s); else HouseLayout.Apply(s, true);
        }

        void Let()      // nobody has them on
        {
            if (!_worn) return; _worn = false; Flat = Gap = 0; _v = Vector3.zero; _flew = _burst = false;
            foreach (var r in _hid) if (r != null) r.enabled = true; foreach (var c in _off) if (c != null) c.enabled = true; _hid.Clear(); _off.Clear();
            Free(); if (_wind != null) _wind.Stop();
        }
        void Free() { if (_body == null) return; if (kind.flies) { _body.flying = false; _body.flySoar = 0; } _body = null; }

        // ------------------------------------------------------------------ every frame

        void LateUpdate()
        {
            using var tookHere = Hitches.Took("worn things");
            if (kind == null || placed == null) return;
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            if (!Who(out var root, out var body, out bool mine, out bool flying, out string look))
            {
                if (Trail != null) Trail.Tick(Vector3.zero, false, Vector3.zero, Trail.Look.code);      // (it fades after they are off)
                if (!_worn) return;
                Free(); _alone += dt; var now = HouseLayout.Current(placed.key);
                if ((now.pos - _from).sqrMagnitude > 1e-6f || _alone > 1.5f) { Let(); transform.SetPositionAndRotation(now.pos, now.rot); }
                return;
            }
            _alone = 0;
            if (!_worn) { _worn = true; _from = HouseLayout.Current(placed.key).pos; _lastAt = root.position; _lastYaw = root.eulerAngles.y; WornThings.PutOn(placed); }
            WornThings.Keep(this, _hid, _off);
            if (_body != body) { Free(); _body = body; }
            var step = root.position - _lastAt; _lastAt = root.position; if (step.magnitude > Mathf.Max(6f, _v.magnitude * dt * 3f)) step = Vector3.zero;
            var was = _v; _v = Vector3.Lerp(_v, step / dt, 1f - Mathf.Exp(-(mine ? 16f : 9f) * dt));
            transform.position = root.position;
            if (!kind.flies) { Running(root, dt); return; }

            float yaw = root.eulerAngles.y; _turn = Mathf.Lerp(_turn, Mathf.DeltaAngle(_lastYaw, yaw) / dt, 1f - Mathf.Exp(-5f * dt)); _lastYaw = yaw; float speed = _v.magnitude;
            Gap = flying || mine ? Mathf.Max(0, root.position.y - Wings.Under(root.position, out _)) : 0;
            _bank.To(flying ? Moving.Springs.Soft(Mathf.Atan(_turn * Mathf.Deg2Rad * speed / 9.81f) * Mathf.Rad2Deg, 45f) : 0, 1.6f, 0.8f, dt);
            Flat = Mathf.Lerp(Flat, flying ? Mathf.SmoothStep(0, 1, Mathf.InverseLerp(5f, 15f, speed)) : 0f, 1f - Mathf.Exp(-5f * dt));
            if (body != null && (flying || _flew))
            {
                body.flying = flying; body.flyVelocity = _v; body.flyFlat = Flat; body.flyTurn = Mathf.Clamp(_turn, -130f, 130f); body.flyBeat = flying ? Mathf.Sin(Time.time * 2.1f) * 0.5f * (1f - Flat) : 0f;
                body.flySoar = flying ? 1f + Mathf.SmoothStep(0, 1, Mathf.InverseLerp(Cruise + 4f, Dash - 8f, speed)) : 0f;
            }
            var first = StreakLook.Of(look).colours[0];
            if (flying && !_flew) { Ring(root.position + Vector3.up * 0.1f, Vector3.up, first, 2.6f, 0.7f); }
            if (!flying && _flew && was.magnitude > 11f && was.y < -7f) { Ring(root.position + Vector3.up * 0.06f, Vector3.up, first, 4.5f, 1f); if (body != null) body.Hero(); }
            bool burst = flying && speed > Cruise + 8f; if (burst && !_burst) Ring(root.position + Vector3.up * 0.9f - _v * 0.04f, _v, first, 3.6f, 1f); _burst = burst || _burst && speed > Cruise + 2f; _flew = flying;

            if (Trail == null && flying) Trail = Streak.Make(kind.id);
            if (Trail != null) Trail.Tick(Feet(root, body), flying && speed > 5f, _v, look);
            if (flying && speed > 11f && Gap < 1.8f && Time.time > _puffAt && World.Water.Over(root.position, out float top, out _) && Mathf.Abs(root.position.y - Gap - top) < 0.4f) { _puffAt = Time.time + 0.09f; World.Water.Splash(new Vector3(root.position.x, top, root.position.z), 0.25f); }      // (low over water it throws up spray)
            Air(flying, speed, dt);
        }

        static Vector3 Feet(Transform root, AvatarBody body)
        {
            var an = body != null ? body.Animator : null; if (an == null || !an.isHuman) return root.position + Vector3.up * 0.5f;
            var l = an.GetBoneTransform(HumanBodyBones.LeftFoot); var r = an.GetBoneTransform(HumanBodyBones.RightFoot); return l != null && r != null ? (l.position + r.position) / 2 : root.position + Vector3.up * 0.5f;
        }

        /// <summary>Twice as fast on foot: a puff of dust off the heels at each stride.</summary>
        void Running(Transform root, float dt)
        {
            float across = new Vector2(_v.x, _v.z).magnitude; if (across < 5.2f || Mathf.Abs(_v.y) > 2.5f) { _foot = 0; return; }
            _foot += across * dt; if (_foot < 1.9f) return; _foot = 0; Rings++;
            if (!Application.isBatchMode && !NetGame.Headless) AirRing.Puff(root.position + Vector3.up * 0.05f - _v * 0.03f, Vector3.up, new Color(0.93f, 0.88f, 0.8f), 0.42f, 0.4f);
        }

        void Ring(Vector3 at, Vector3 way, Color c, float big, float loud) { Rings++; AirRing.Puff(at, way, c, big); Bang(loud); }

        void Air(bool flying, float speed, float dt)
        {
            if (NetGame.Headless || Application.isBatchMode) return;
            if (flying && _wind == null) { _wind = Source(70f); _wind.clip = Balloon.Hiss(0.5f); _wind.loop = true; }
            if (_wind == null) return;
            _wind.volume = Mathf.MoveTowards(_wind.volume, flying ? Mathf.Lerp(0.02f, 0.34f, Mathf.Clamp01(speed / Dash)) : 0f, dt * 0.8f); _wind.pitch = 0.75f + Mathf.Clamp01(speed / Dash) * 0.95f;
            if (_wind.volume > 0 && !_wind.isPlaying) _wind.Play(); else if (_wind.volume <= 0 && _wind.isPlaying) _wind.Stop();
        }
        AudioSource Source(float far) { var s = gameObject.AddComponent<AudioSource>(); s.spatialBlend = 1; s.minDistance = 3.5f; s.maxDistance = far; s.rolloffMode = AudioRolloffMode.Linear; s.dopplerLevel = 0; s.playOnAwake = false; s.volume = 0; return s; }
        void Bang(float loud)
        {
            if (NetGame.Headless || Application.isBatchMode) return;
            if (_bang == null) { _bang = Source(110f); _bang.volume = 1; }
            if (_boom == null)
            {      // a deep soft thump that the air closes behind
                const int rate = 22050; int n = rate * 9 / 10; var d = new float[n]; var rng = new System.Random(5); float a = 0, b = 0;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)rate; a += ((float)rng.NextDouble() * 2 - 1 - a) * Mathf.Lerp(0.3f, 0.03f, Mathf.Clamp01(t * 2.2f)); b += (a - b) * 0.5f;
                    d[i] = Mathf.Sin(2 * Mathf.PI * (46f * t + 34f * (1 - Mathf.Exp(-t * 9f)) / 9f)) * Mathf.Exp(-t * 6.5f) * 0.6f * Mathf.Clamp01(t * 180f) + b * Mathf.Exp(-t * 4.5f) * 1.5f * Mathf.Clamp01(t * 60f);
                }
                _boom = AudioClip.Create("boom", n, 1, rate, false); _boom.SetData(d, 0);
            }
            _bang.pitch = Random.Range(0.93f, 1.08f); _bang.PlayOneShot(_boom, 0.55f * loud);
        }

        /// <summary>For checking.</summary>
        public string Report() => $"{kind.id}: {_v.magnitude:0.0} m/s, {Gap:0.0} m up, flat {Flat:0.00}; streak {(Trail != null ? Trail.Long : 0):0} m with {(Trail != null ? Trail.Stickers : 0)} emoji ({(Trail != null ? Trail.Look.Words() : "none")}), {Rings} rings; {(_hid.Count > 0 ? "unseen" : "SEEN")}";
        public bool Unseen => _worn && _hid.Count > 0 && _hid.All(r => r == null || !r.enabled);
    }
}
