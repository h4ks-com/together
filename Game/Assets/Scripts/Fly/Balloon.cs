using System.Collections.Generic;
using LiteNetLib.Utils;
using Together.Build;
using Together.Cooking;
using Together.Net;
using Together.Player;
using Together.World;
using UnityEngine;

namespace Together.Fly
{
    /// <summary>
    /// A hot air balloon. Whoever stands at the burner flies it: burn to rise, vent to come down, the walking keys to go
    /// where they look; let the burner be and it sinks very slowly. Nobody at the burner and it comes down by itself and
    /// lands where it is (on water it floats). It goes up past the clouds. There is room for five.
    /// </summary>
    public class Balloon : Craft
    {
        public const float Top = Heights.Top;
        static readonly (string a, string b, string c)[] Liveries = { (null, null, null), ("F6C945", "E4572E", "2E4057"), ("7FB7D9", "F5F0E6", "2F5D8A"), ("8CC084", "F3E9D2", "C1440E"), ("B57EDC", "FBE4F0", "5B3A8C") };

        Placed _placed; Vector3 _v; float _yaw; bool _burn, _vent, _down = true; Vector3 _set; float _still;
        Transform _burner, _flames; Light _light; AudioSource _roar, _wind; float _flame; Moving.Ease01 _flameUp;
        readonly List<Material> _skin = new List<Material>();
        Vector3 _wantPos, _wantV; float _wantYaw; bool _heard; Vector3 _lastV, _netV, _put, _was; Moving.Spring _swayX, _swayZ, _airy;
        /// <summary>It swings about a point this far up in its envelope: the basket goes out to the side under it, as on a rope.</summary>
        const float Hang = 6f;

        public bool Landed => _down;
        public bool Burning => _burn;

        public static void Attach(GameObject go, string id)
        {
            string m = id.Split('@', '#', '~')[0];
            if (m != "balloon_basket" || go.GetComponent<Balloon>() != null) return;
            go.AddComponent<Balloon>().Set(null, 0);
        }

        /// <summary>One that belongs to the island (not a thing somebody put down).</summary>
        public static Balloon Make(string key, Vector3 at, float yaw, int livery, Transform parent)
        {
            var p = StreetBuilder.Prefab("balloon_basket"); if (p == null) return null;
            var go = Instantiate(p, at, Quaternion.Euler(0, yaw, 0), parent); go.name = "Balloon " + key;
            var b = go.AddComponent<Balloon>(); b.Set(key, livery);
            return b;
        }

        void Set(string k, int livery)
        {
            label = "balloon"; helmFirst = true; floor = 0.12f; deck = new Rect(-0.72f, -0.48f, 1.44f, 0.96f);
            spots.Add(new Spot { at = new Vector3(0, floor, -0.05f), helm = true });
            _placed = GetComponent<Placed>();
            if (k != null) Register(k);
            _yaw = transform.eulerAngles.y; _set = transform.position;
            Transform Part(string id)
            {
                var p = StreetBuilder.Prefab(id); if (p == null) return null;
                var t = Instantiate(p, transform).transform; t.localPosition = Vector3.zero; t.localRotation = Quaternion.identity; return t;
            }
            _burner = Part("balloon_burner");
            var env = Part("balloon_envelope"); var far = Part("balloon_envelope_far");
            foreach (var t in new[] { _burner, env, far }) if (t != null) foreach (var c in t.GetComponentsInChildren<Collider>()) Destroy(c);
            var lv = Liveries[Mathf.Abs(livery) % Liveries.Length];
            var mine = new Dictionary<Material, Material>();
            foreach (var t in new[] { env, far })
                if (t != null)
                    foreach (var r in t.GetComponentsInChildren<Renderer>())
                    {
                        var ms = r.sharedMaterials;
                        for (int i = 0; i < ms.Length; i++)
                        {
                            if (ms[i] == null) continue;
                            if (!mine.TryGetValue(ms[i], out var m))
                            {
                                mine[ms[i]] = m = new Material(ms[i]);
                                string hex = ms[i].name.Contains("balloon_a") ? lv.a : ms[i].name.Contains("balloon_b") ? lv.b : ms[i].name.Contains("balloon_c") ? lv.c : null;
                                if (hex != null && ColorUtility.TryParseHtmlString("#" + hex, out var col)) m.SetColor("_BaseColor", col);
                                if (ms[i].name.Contains("balloon_")) _skin.Add(m);
                            }
                            ms[i] = m;
                        }
                        r.sharedMaterials = ms;
                    }
            if (env != null && far != null)
            {
                var lod = gameObject.AddComponent<LODGroup>();
                var near = new List<Renderer>(); foreach (var r in GetComponentsInChildren<Renderer>()) if (!r.transform.IsChildOf(far)) near.Add(r);
                var all = new List<Renderer>(far.GetComponentsInChildren<Renderer>());
                lod.SetLODs(new[] { new LOD(0.12f, near.ToArray()), new LOD(0.002f, all.ToArray()) });
                lod.RecalculateBounds();
            }
            _flames = new GameObject("flames").transform; _flames.SetParent(transform, false); _flames.gameObject.SetActive(false);
            foreach (float x in new[] { -0.2f, 0.2f })
                for (int i = 0; i < 5; i++)
                {
                    var f = new GameObject("flame"); f.transform.SetParent(_flames, false);
                    float a = i * Mathf.PI * 2 / 5, r = i == 0 ? 0 : 0.05f;
                    f.transform.localPosition = new Vector3(x + Mathf.Cos(a) * r, 2.76f, Mathf.Sin(a) * r);
                    f.transform.localScale = new Vector3(8f, i == 0 ? 34f : 22f, 8f);
                    f.AddComponent<MeshFilter>().sharedMesh = Shapes.Mesh("flame");
                    var fr = f.AddComponent<MeshRenderer>(); fr.sharedMaterial = Shapes.Glow(i == 0 ? new Color(0.55f, 0.75f, 1f) : new Color(1f, 0.6f, 0.2f)); fr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            _light = new GameObject("burner light").AddComponent<Light>(); _light.transform.SetParent(transform, false); _light.transform.localPosition = new Vector3(0, 4.2f, 0);
            _light.type = LightType.Point; _light.range = 24f; _light.color = new Color(1f, 0.66f, 0.3f); _light.intensity = 0; _light.shadows = LightShadows.None; _light.enabled = false;
            if (!NetGame.Headless && !Application.isBatchMode) { _roar = Noise(0.9f, 0.5f, 160f, 5f); _wind = Noise(0.12f, 0.9f, 14f, 1.5f); }
        }

        AudioSource Noise(float bright, float pitch, float far, float near)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.clip = Hiss(bright); s.loop = true; s.spatialBlend = 1; s.minDistance = near; s.maxDistance = far; s.rolloffMode = AudioRolloffMode.Linear; s.dopplerLevel = 0; s.volume = 0; s.pitch = pitch;
            return s;
        }
        static readonly Dictionary<float, AudioClip> Clips = new Dictionary<float, AudioClip>();
        public static AudioClip Hiss(float bright)
        {
            if (Clips.TryGetValue(bright, out var c) && c != null) return c;
            const int Rate = 22050; int n = Rate * 3, lap = Rate / 2; var d = new float[n + lap]; var rnd = new System.Random(11); float lp = 0, lp2 = 0;
            for (int i = 0; i < d.Length; i++)
            {
                float w = (float)(rnd.NextDouble() * 2 - 1); lp += (w - lp) * bright * 0.6f; lp2 += (lp - lp2) * 0.35f;
                d[i] = (lp * 0.45f + lp2 * 0.9f) * (0.8f + 0.2f * Mathf.PerlinNoise(i * 0.0011f, 3f)) * Mathf.Lerp(1.8f, 0.8f, bright);
            }
            for (int i = 0; i < lap; i++) { float k = i / (float)lap; d[i] = d[i] * Mathf.Sqrt(k) + d[n + i] * Mathf.Sqrt(1 - k); }
            var o = new float[n]; System.Array.Copy(d, o, n);
            Clips[bright] = c = AudioClip.Create("hiss", n, 1, Rate, false); c.SetData(o, 0);
            return c;
        }

        void Start() { if (key == null && _placed == null) _placed = GetComponent<Placed>(); }

        // ------------------------------------------------------------------ flying

        public override string Wait() => !_down && Height() > 0.6f ? "It's too high up to climb in." : null;
        public override string NotOff() { float h = Height(); return h > 0.6f ? $"You're {h:0} m up. Come down first." : null; }
        public override string Help(bool helm)
        {
            string K(string a) => Controls.Describe(Controls.Get(a)[0]);
            return helm ? $"Hold {K("jump")} to burn and rise, {K("dive")} to let hot air out and sink. {K("forward")} {K("left")} {K("back")} {K("right")} go where you look, {K("run")} is quicker. {K("use")} lets go of the burner."
                : _down ? $"{K("use")} at the burner flies it; looking out, {K("use")} climbs out." : $"Nobody at the burner and it comes down by itself. Look up at the burner and press {K("use")} to fly it.";
        }

        /// <summary>The basket's bottom above what is under it.</summary>
        public float Height()
        {
            float best = 400f;
            for (int i = 0; i < 5; i++)
            {
                var p = transform.position + Quaternion.Euler(0, _yaw, 0) * new Vector3(i == 0 ? 0 : (i % 2 == 0 ? 0.9f : -0.9f), 0, i == 0 ? 0 : (i < 3 ? 0.65f : -0.65f));
                if (Ground(p + Vector3.up * 0.8f, 400f, out var g)) best = Mathf.Min(best, p.y - g.y);
                if (Water.Over(p + Vector3.up * 0.5f, out float top, out _)) best = Mathf.Min(best, p.y - (top - 0.1f));
            }
            return best;
        }

        static readonly RaycastHit[] Hits = new RaycastHit[24];
        bool Blocked(Vector3 c, float r, Vector3 dir, float far, out Vector3 n)
        {
            int k = Physics.SphereCastNonAlloc(c, r, dir, Hits, far, ~0, QueryTriggerInteraction.Ignore); float best = float.MaxValue; n = Vector3.zero;
            for (int i = 0; i < k; i++) if (Hits[i].distance > 0 && Hits[i].distance < best && !Own(Hits[i].collider)) { best = Hits[i].distance; n = Hits[i].normal; }
            return best < float.MaxValue;
        }

        void Fly(float dt)
        {
            bool manned = Steered; float h = Height();
            _burn = manned && Lift > 0.1f; _vent = manned && Lift < -0.1f;
            float want = _burn ? (Fast ? 10f : 5.5f) : _vent ? -5f : manned ? -0.25f : -1.6f;
            want = Heights.Climb(transform.position.y, want);
            if (want < 0) want = -Mathf.Min(-want, Mathf.Max(0.45f, h * 0.8f));      // (it settles, it doesn't drop)
            _v.y = Mathf.MoveTowards(_v.y, want, (_burn ? 2.2f : _v.y < want ? 4f : 1.5f) * dt);
            var across = manned && h > 0.25f ? Want * (Fast ? 16f : 8f) : Vector3.zero;
            var flat = Vector3.MoveTowards(new Vector3(_v.x, 0, _v.z), across, (h < 0.1f ? 6f : 2.6f) * dt);
            _v.x = flat.x; _v.z = flat.z;
            if (h <= 0.02f && _v.y <= 0.02f && !_burn) { _v = new Vector3(0, 0, 0); transform.position += Vector3.up * Mathf.Clamp(-h, 0, 0.5f); _down = true; }
            else
            {
                if (h > 0.1f) _down = false;
                if (_v.y < 0 && h + _v.y * dt < 0) _v.y = -h / Mathf.Max(dt, 1e-4f);
                float l = _v.magnitude;
                for (int k = 0; k < 3 && l > 0.02f; k++)
                {
                    var up = transform.position;
                    if (Blocked(up + Vector3.up * 12f, 7.4f, _v / l, l * dt + 0.6f, out var n) || Blocked(up + Vector3.up * 1.25f, 1.1f, _v / l, l * dt + 0.25f, out n))
                    { float into = -Vector3.Dot(_v, n); if (into > 0) _v += n * into * 1.05f; l = _v.magnitude; }
                    else break;
                }
                transform.position += _v * dt;
            }
        }

        protected override bool Changed => !_down || _burn;
        protected override void Write(NetDataWriter w)
        {
            var p = transform.position; w.Put(p.x); w.Put(p.y); w.Put(p.z); w.Put(_yaw); w.Put(_v.x); w.Put(_v.y); w.Put(_v.z);
            w.Put((byte)((_burn ? 1 : 0) | (_down ? 2 : 0)));
        }
        protected override void Read(NetDataReader r)
        {
            _wantPos = new Vector3(r.GetFloat(), r.GetFloat(), r.GetFloat()); _wantYaw = r.GetFloat(); _wantV = new Vector3(r.GetFloat(), r.GetFloat(), r.GetFloat());
            byte b = r.GetByte(); _burn = (b & 1) != 0; _down = (b & 2) != 0;
            if (!_heard) { _heard = true; _yaw = _wantYaw; if ((_wantPos - transform.position).magnitude > 0.05f) transform.position = _wantPos; }
        }

        void Update()
        {
            using var tookHere = Hitches.Took("flying things");
            if (_placed != null && _placed.key != null && key != _placed.key) Register(_placed.key);
            if (key == null) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (transform.position == _put) transform.position = _was;      // (where it is, without its swing)
            if ((transform.position - _set).sqrMagnitude > 0.01f && _down) { _v = Vector3.zero; _yaw = transform.eulerAngles.y; _wantPos = transform.position; _wantYaw = _yaw; _wantV = Vector3.zero; }      // (put somewhere else by hand)
            if (Mine)
            {
                bool was = _down;
                if (!_down || Steered) Fly(dt);
                Share();
                if (_down && !was) _still = 0.001f;
                if (_still > 0 && (_still += dt) > 1.6f) { _still = 0; if (Kitchen.Decides || Steered) Commit(); }
                _heard = false;
            }
            else if (_heard)
            {
                _wantPos += _wantV * dt; _v = Vector3.Lerp(_v, _wantV, 1 - Mathf.Exp(-6 * dt));
                transform.position = Moving.Follow.To(transform.position, _wantPos, _wantV, ref _netV, 1.1f, 1f, dt); _yaw = Mathf.LerpAngle(_yaw, _wantYaw, 1 - Mathf.Exp(-6 * dt));
                if ((transform.position - _wantPos).magnitude > 40f) transform.position = _wantPos;
            }
            Velocity = _v; _set = transform.position;
            // it hangs under its envelope like a bob: it swings a little when it sets off and stops
            var acc = (_v - _lastV) / Mathf.Max(dt, 1e-4f); _lastV = _v;
            float t = Time.time; bool air = !_down;
            float loose = Mathf.Clamp01(_airy.To(air ? 1 : 0, 0.8f, 1f, dt));
            _swayX.To(air ? Moving.Springs.Soft(Mathf.Clamp(acc.z, -4, 4) * 1.5f, 5f) + Mathf.Sin(t * 0.7f) * 0.35f : 0, air ? 0.3f : 0.7f, 0.55f, dt); _swayZ.To(air ? -Moving.Springs.Soft(Mathf.Clamp(acc.x, -4, 4) * 1.5f, 5f) + Mathf.Sin(t * 0.53f + 1) * 0.35f : 0, air ? 0.3f : 0.7f, 0.55f, dt);
            if (!air && Mathf.Abs(_swayX.x) + Mathf.Abs(_swayZ.x) < 0.02f && Mathf.Abs(_swayX.v) + Mathf.Abs(_swayZ.v) < 0.05f) { _swayX.Set(0); _swayZ.Set(0); }
            var swung = Quaternion.Euler(_swayX.x, 0, _swayZ.x); _was = transform.position;
            transform.SetPositionAndRotation(_was + (Vector3.up - swung * Vector3.up) * (Hang * loose), swung * Quaternion.Euler(0, _yaw, 0)); _put = transform.position;
            Show(dt);
        }

        /// <summary>Where it has landed is where it stands from now on (a thing somebody put down).</summary>
        void Commit()
        {
            if (_placed == null) return;
            var s = new HouseLayout.State { key = _placed.key, id = _placed.catalogueId, present = true, pos = transform.position, rot = Quaternion.Euler(0, _yaw, 0) };
            var net = NetGame.Instance; if (net != null) net.SendHandPlace(s); else HouseLayout.Apply(s, true);
        }

        void Show(float dt)
        {
            _flameUp.To(_burn ? 1 : 0, _burn ? 0.55f : 0.8f, dt); _flame = _flameUp.x;      // (it swells up and dies down, and is never seen to waver: light that shakes is hard on the eyes)
            bool on = _flame > 0.01f;
            if (_flames.gameObject.activeSelf != on) _flames.gameObject.SetActive(on);
            if (_light.enabled != on) _light.enabled = on;
            if (on)
            {
                float f = _flame * (0.97f + 0.06f * Mathf.PerlinNoise(Time.time * 0.5f, 2f));
                _flames.localScale = new Vector3(1, f, 1); _flames.localPosition = new Vector3(0, 2.76f * (1 - f), 0);
                _light.intensity = 3.2f * f;
            }
            foreach (var m in _skin) m.SetColor("_EmissionColor", m.GetColor("_BaseColor") * new Color(1f, 0.7f, 0.4f) * (_flame * 0.28f));
            if (_roar == null) return;
            Sound(_roar, _flame * 0.8f); Sound(_wind, _down ? 0 : Mathf.Clamp01(0.06f + _v.magnitude * 0.03f));
        }
        static void Sound(AudioSource s, float v) { v *= UI.Settings.Volume; s.volume = v; if (v > 0.004f && !s.isPlaying) s.Play(); else if (v <= 0.004f && s.isPlaying) s.Stop(); }
    }
}
