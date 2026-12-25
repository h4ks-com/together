using Together.Player;
using UnityEngine;

namespace Together.Games
{
    /// <summary>
    /// Aiming a paint gun (hold the Aim button). Any gun: it comes up under the eye, the view closes in a little and
    /// the paint flies truer. A gun with a scope (the rifle, the sniper rifle): the scope comes to the eye and the view
    /// is what the scope sees, as many times nearer as it is set to (the wheel changes that); the mouse turns the view
    /// as much slower; the view drifts a little with your breathing, less while you stand still, and holding Run holds
    /// your breath for a few seconds. The scope measures how far away what its middle is on is, and its marks under
    /// the middle are where the paint comes down at each distance.
    /// </summary>
    public static class Aim
    {
        /// <summary>The Aim button is held, with a gun that can be aimed.</summary>
        public static bool On { get; private set; }
        /// <summary>0 from the hip, 1 fully up.</summary>
        public static float Part { get; private set; }
        /// <summary>Looking through a scope right now (its picture fills the screen).</summary>
        public static bool ScopeUp => Part > 0.8f && _gun != null && _gun.Scoped;
        /// <summary>How many times nearer the view is now (1: as usual).</summary>
        public static float Power { get; private set; } = 1f;
        /// <summary>Which of the scope's settings is chosen (kept for each gun while the game runs).</summary>
        public static int Notch { get => _gun != null && _notches.TryGetValue(_gun.id, out int n) ? n : 0; private set { if (_gun != null) _notches[_gun.id] = value; } }
        /// <summary>How far off what the middle of the view is on is, in metres (under 0: nothing there, the sky).</summary>
        public static float Range { get; private set; } = -1f;
        /// <summary>Breath left to hold: 1 a full breath, 0 none.</summary>
        public static float Breath { get; private set; } = 1f;
        public static bool Holding { get; private set; }
        /// <summary>Aim as if the button were held (tests).</summary>
        public static bool Force;
        /// <summary>The view's angle up and down right now and as it is when not aiming (degrees).</summary>
        public static float Fov { get; private set; } = 60f;
        public static float BaseFov => _baseFov > 0 ? _baseFov : Fov;

        static readonly System.Collections.Generic.Dictionary<string, int> _notches = new System.Collections.Generic.Dictionary<string, int>();
        static GunSpec _gun;
        static Camera _cam;
        static float _baseFov = -1f, _baseNear, _rangeAt, _kickLeft, _kickSide, _kickBack;
        static Vector2 _sway;
        static FirstPersonController _me;

        /// <summary>The scope's settings for this gun, the one chosen now.</summary>
        public static float Setting(GunSpec g) => g == null || !g.Scoped ? 1f : g.scope[Mathf.Clamp(_notches.TryGetValue(g.id, out int n) ? n : 0, 0, g.scope.Length - 1)];

        /// <summary>The wheel, while looking through a scope: further in or out.</summary>
        public static void Step(int dir)
        {
            if (_gun == null || !_gun.Scoped) return;
            int was = Notch;
            Notch = Mathf.Clamp(was + (dir > 0 ? 1 : -1), 0, _gun.scope.Length - 1);
            if (Notch != was) Sounds.Play("tock", _me != null ? _me.EyePoint : Vector3.zero, 0.25f, 1.6f);
        }

        /// <summary>A shot was fired: the view jumps up by this much (degrees) and comes most of the way back.</summary>
        public static void Kick(float degrees)
        {
            _kickLeft += degrees;
            _kickSide = Random.Range(-0.35f, 0.35f);
        }

        /// <summary>Every frame for my own player (from PaintGuns.Tick): t is the gun in my hand (or null), want: the button is held and I may aim.</summary>
        public static void Tick(FirstPersonController me, Tool t, bool want)
        {
            var g = t != null ? t.gun : null;
            if (g != _gun) { _gun = g; Part = Mathf.Min(Part, 0.3f); }
            _me = me;
            On = (want || Force) && g != null && me != null && !me.Soaring && !me.Winging && !me.Swimming && !me.Cine;
            float took = g != null && g.Scoped ? 0.2f : 0.13f;
            Part = Mathf.MoveTowards(Part, On ? 1f : 0f, Time.deltaTime / took);
            var cam = Camera.main;
            if (cam == null || me == null || g == null || (Part <= 0f && _kickLeft <= 0f && _kickBack <= 0f)) { Restore(); return; }

            // the kick of a shot: up over a twentieth of a second, then most of it back down over a third
            if (_kickLeft > 0f)
            {
                float step = Mathf.Min(_kickLeft, Mathf.Max(_kickLeft, 0.4f) * Time.deltaTime / 0.05f);
                _kickLeft -= step; _kickBack += step * 0.65f;
                me.Nudge(_kickSide * step, step);
            }
            else if (_kickBack > 0f)
            {
                float step = Mathf.Min(_kickBack, Mathf.Max(_kickBack, 0.2f) * Time.deltaTime / 0.3f);
                _kickBack -= step;
                me.Nudge(0, -step);
            }
            if (Part <= 0f) { Restore(); return; }

            if (_baseFov < 0f || cam != _cam) { _cam = cam; _baseFov = cam.fieldOfView; _baseNear = cam.nearClipPlane; }
            me.AimView(true);
            float goal = g.Scoped ? Setting(g) : g.aimZoom;
            float ease = Mathf.SmoothStep(0f, 1f, Part);
            Power = Mathf.Lerp(Power, Mathf.Lerp(1f, goal, ease), 1f - Mathf.Exp(-18f * Time.deltaTime));
            float half = Mathf.Tan(_baseFov * 0.5f * Mathf.Deg2Rad) / Mathf.Max(1f, Power);
            Fov = 2f * Mathf.Atan(half) * Mathf.Rad2Deg;
            cam.fieldOfView = Fov;
            cam.nearClipPlane = ScopeUp ? Mathf.Max(_baseNear, 1.1f) : _baseNear;      // (through the scope my own arms and the gun are not in the picture)
            FirstPersonController.LookScale = 1f / Mathf.Max(1f, Power); _scaled = true;

            // breathing: the view drifts; holding Run holds the breath
            if (g.Scoped && Part >= 1f)
            {
                bool wantHold = Controls.Held("run");
                if (wantHold && Breath > 0.02f && (Holding || Breath > 0.25f)) { Holding = true; Breath = Mathf.Max(0f, Breath - Time.deltaTime / 4.5f); }
                else { Holding = false; Breath = Mathf.Min(1f, Breath + Time.deltaTime / 6f); }
                float moving = Mathf.Clamp01(me.GroundSpeed / 2f);
                float amp = 0.10f * (1f + 2.5f * moving) * (Holding ? 0.08f : 1f) * (Breath < 0.2f && !Holding ? 1.8f : 1f);
                float tt = Time.time;
                var now = new Vector2((Mathf.PerlinNoise(tt * 0.55f, 3.1f) - 0.5f) * 2f, (Mathf.PerlinNoise(7.7f, tt * 0.7f) - 0.5f) * 2f + 0.35f * Mathf.Sin(tt * 1.9f)) * amp;
                var d = now - _sway; _sway = now;
                me.Nudge(d.x, d.y);
            }
            else { Holding = false; Breath = Mathf.Min(1f, Breath + Time.deltaTime / 6f); _sway = Vector2.zero; }

            if (Time.time >= _rangeAt)
            {
                _rangeAt = Time.time + 0.12f;
                var p = PaintGuns.AimPoint(me, out bool hit);
                Range = hit ? Vector3.Distance(cam.transform.position, p) : -1f;
            }
        }

        static bool _scaled;
        static void Restore()
        {
            Part = 0f; On = false; Holding = false;
            Power = 1f; Range = -1f; _sway = Vector2.zero;
            Breath = Mathf.Min(1f, Breath + Time.deltaTime / 6f);
            if (_baseFov > 0f && _cam != null) { _cam.fieldOfView = _baseFov; _cam.nearClipPlane = _baseNear; Fov = _baseFov; }
            _baseFov = -1f;
            if (_scaled) { _scaled = false; FirstPersonController.LookScale = 1f; }      // (only what aiming slowed: the hawk-eye goggles slow the mouse too)
            if (_me != null) _me.AimView(false);
        }

        /// <summary>How far below the line of sight this gun's paint is after flying this far (metres), aimed level.</summary>
        public static float Fall(GunSpec g, float range)
        {
            float t = range / Mathf.Max(1f, g.speed);
            return 0.5f * Mathf.Abs(Physics.gravity.y) * g.drop * t * t;
        }

        /// <summary>The same as an angle under the middle of the view (degrees): where a scope's mark for that distance goes.</summary>
        public static float FallAngle(GunSpec g, float range) => Mathf.Atan2(Fall(g, range), range) * Mathf.Rad2Deg;
    }
}
