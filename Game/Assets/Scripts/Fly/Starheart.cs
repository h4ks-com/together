using System.Collections.Generic;
using Together.Net;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Together.Fly
{
    /// <summary>How a ball of light looks and sounds, in the colours of its maker's streak: the ball, the glow round it, arcs that
    /// crawl over it and leap to the ground and to the palms, sparks drawn in as it gathers and shed as it flies, its light on
    /// what is near, a throbbing hum and crackling. It throbs slowly (never a strobe: once in a second at the most), and its arcs drift; nothing in it jumps.</summary>
    public class Starheart : MonoBehaviour
    {
        class Arc { public Vector3 a, axis; public float span, born, lasts, seed; public bool leap; public Vector3 to; }
        class Spark { public Vector3 at, v; public float born, lasts; public int c; }
        readonly List<Arc> _arcs = new List<Arc>(); readonly List<Spark> _sparks = new List<Spark>();
        readonly List<Vector3> _v = new List<Vector3>(), _n = new List<Vector3>(); readonly List<Vector2> _uv = new List<Vector2>(), _off = new List<Vector2>(); readonly List<Color> _c = new List<Color>(); readonly List<int> _t = new List<int>();
        Transform _ball, _halo; Material _skin, _ring; Mesh _bolts; Light _lamp; AudioSource _hum, _crackle; StreakLook _look; float _across, _power, _throb, _phase, _sparkOwed, _born, _burst = -1f; Vector3 _at, _was; bool _flying, _quiet;
        static Mesh _sphere, _quad; static Material _bolt; static AudioClip _humClip, _crackleClip, _boomClip, _whooshClip;
        public int Arcs => _arcs.Count; public int Sparks => _sparks.Count; public float Across => _across;

        public static Starheart Make(bool flying)
        {
            var s = new GameObject("light").AddComponent<Starheart>(); s._flying = flying; s._born = Time.time; s._quiet = NetGame.Headless || Application.isBatchMode; if (!s._quiet) s.Build(); return s;
        }
        void Build()
        {
            MeshRenderer Part(string n, Mesh m, Material mat, out Transform t) { var g = new GameObject(n); g.transform.SetParent(transform, false); g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; t = g.transform; return r; }
            _skin = new Material(Resources.Load<Shader>("Shaders/Heart")); _ring = new Material(Resources.Load<Shader>("Shaders/Halo")); if (_bolt == null) _bolt = new Material(Resources.Load<Shader>("Shaders/Bolt"));
            Part("glow", Quad(), _ring, out _halo); Part("ball", Sphere(), _skin, out _ball); _bolts = new Mesh(); _bolts.MarkDynamic(); _bolts.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32; Part("electricity", _bolts, _bolt, out _);
            _lamp = new GameObject("lamp").AddComponent<Light>(); _lamp.transform.SetParent(transform, false); _lamp.type = LightType.Point; _lamp.shadows = LightShadows.None;
            Sounds(); _hum = Source(_humClip); _crackle = Source(_crackleClip); if (_flying) { var w = Source(null); w.loop = false; w.maxDistance = 160f; w.PlayOneShot(_whooshClip, 0.7f); }
        }
        AudioSource Source(AudioClip c) { var s = gameObject.AddComponent<AudioSource>(); s.clip = c; s.loop = true; s.spatialBlend = 1; s.rolloffMode = AudioRolloffMode.Linear; s.minDistance = 1.5f; s.maxDistance = 30f; s.dopplerLevel = 0; s.playOnAwake = false; s.volume = 0; if (c != null) { s.time = Random.Range(0, c.length * 0.9f); s.Play(); } return s; }
        void OnDestroy() { foreach (var o in new Object[] { _skin, _ring, _bolts }) if (o != null) Destroy(o); }

        Color Col(int i) => _look.colours[((i % _look.colours.Count) + _look.colours.Count) % _look.colours.Count];

        /// <summary>Every frame: where its middle is, how wide, whose colours, how far along (0 to 1), the palms it hangs between.</summary>
        public void Show(Vector3 at, float across, StreakLook look, float power, Vector3? palms, Vector3 v)
        {
            _look = look; _power = Mathf.Clamp01(power); _across = across; _was = _at; _at = at; float dt = Time.deltaTime, r = across / 2, now = Time.time; if (_quiet) { Think(r, palms, v, dt, now); return; }
            transform.position = at; _phase += dt * Mathf.Lerp(0.5f, 0.9f, _power) * 2 * Mathf.PI; float beat = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(_phase), 2f); _throb = beat;
            _ball.localScale = Vector3.one * (across * (1f + 0.07f * beat)); Dress(_skin, 1f); _skin.SetFloat("_Throb", 0.85f + 0.35f * beat); _skin.SetFloat("_Fine", 1f + Mathf.Log(1 + across, 2) * 0.35f); _skin.SetFloat("_Heave", 0.10f);
            _ring.SetColor("_Color", Col(0)); _ring.SetColor("_Second", Color.Lerp(Col(1), Color.white, 0.35f)); _ring.SetFloat("_Size", r * (2.5f + 0.35f * beat) + 0.12f); _ring.SetFloat("_Strength", 0.75f + 0.35f * beat); _ring.SetFloat("_Rays", 1f);
            _lamp.color = Color.Lerp(Col(0), Color.white, 0.25f); _lamp.range = 3f + across * 2.6f; _lamp.intensity = (1.6f + 1.5f * r * r) * (0.94f + 0.12f * beat);
            float far = 24f + across * 7f; _hum.maxDistance = _crackle.maxDistance = far; _hum.minDistance = _crackle.minDistance = 1.5f + r; _hum.volume = Mathf.Lerp(0.10f, 0.5f, _power) * (0.7f + 0.3f * beat); _hum.pitch = Mathf.Lerp(0.8f, 1.5f, _flying ? 1f : _power); _crackle.volume = Mathf.Lerp(0.16f, 0.6f, _power); _crackle.pitch = Mathf.Lerp(1.25f, 0.8f, _power);
            Think(r, palms, v, dt, now); Draw(r, palms, now);
        }
        void Dress(Material m, float fade) { m.SetColor("_A", Col(0)); m.SetColor("_B", _look.colours.Count > 1 ? Col(1) : Color.Lerp(Col(0), Color.white, 0.45f)); m.SetColor("_C", _look.colours.Count > 2 ? Col(2) : Color.Lerp(Col(0), new Color(0.55f, 0.6f, 1f), 0.4f)); m.SetFloat("_Fade", fade); }

        // arcs and sparks come and go
        void Think(float r, Vector3? palms, Vector3 v, float dt, float now)
        {
            _arcs.RemoveAll(a => now - a.born > a.lasts); bool first = _arcs.Count == 0; _sparks.RemoveAll(s => now - s.born > s.lasts); int want = Mathf.RoundToInt(Mathf.Lerp(5, 16, _power));
            while (_arcs.Count < want)
            {
                var a = new Arc { a = Random.onUnitSphere, axis = Random.onUnitSphere, span = Random.Range(0.5f, 1.7f), lasts = Random.Range(1.6f, 3.4f), seed = Random.value * 99f };
                a.born = first ? now - Random.Range(0, 0.4f) * a.lasts : now; a.axis = Vector3.Cross(a.a, a.axis).normalized;
                if (_arcs.Count % 4 == 0)
                {      // one that leaps from its skin to whatever is near
                    var d = (Random.onUnitSphere + Vector3.down * 0.9f).normalized; if (Physics.Raycast(_at, d, out var h, r * 2.1f + 1.4f, ~0, QueryTriggerInteraction.Ignore) && h.distance > r) { a.leap = true; a.a = d; a.to = h.point; a.lasts = Random.Range(1.2f, 2.2f); }
                }
                _arcs.Add(a);
            }
            _sparkOwed += dt * Mathf.Lerp(26f, 110f, _power);
            while (_sparkOwed > 1f)
            {
                _sparkOwed -= 1f; if (_sparks.Count > 130) continue; var d = Random.onUnitSphere; var s = new Spark { born = now, c = Random.Range(0, 7) };
                if (!_flying) { float far = r * 1.5f + Random.Range(0.35f, 0.9f) * (1f + r * 0.4f); s.at = d * far; s.lasts = Random.Range(0.4f, 0.8f); s.v = -d * (far - r * 0.7f) / s.lasts + Vector3.Cross(d, Vector3.up) * far * 1.1f; }
                else { s.at = d * r; s.lasts = Random.Range(0.25f, 0.8f); s.v = d * (1.5f + r * 0.8f) - v * Random.Range(0.25f, 0.6f); }
                _sparks.Add(s);
            }
        }

        // ------------------------------------------------------------------ drawing the electricity

        void Draw(float r, Vector3? palms, float now)
        {
            _v.Clear(); _n.Clear(); _uv.Clear(); _off.Clear(); _c.Clear(); _t.Clear(); float thick = 0.012f + r * 0.034f;
            foreach (var a in _arcs)
            {
                float u = (now - a.born) / a.lasts, lit = Mathf.Clamp01(Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI)); var c = Col((int)(a.seed * 7)); if (a.leap && _burst < 0) lit *= Mathf.InverseLerp(r * 2.6f + 2.6f, r * 1.9f + 1.2f, (a.to - _at).magnitude); if (_burst >= 0) lit *= Mathf.Clamp01(1.4f - _burst); c.a = lit;      // (each comes and goes slowly; one that is left behind fades)
                if (a.leap) { Bolt(a.a * r * 0.98f, a.to - _at, thick * 1.5f, c, a.seed, 18); continue; }
                int k = 15; Vector3 last = default; float drift = u * 0.5f;
                for (int i = 0; i < k; i++)
                {      // crawls over the skin, in and out of it
                    float f = i / (k - 1f), ang = (f - 0.5f) * a.span + drift; var d = Quaternion.AngleAxis(ang * Mathf.Rad2Deg, a.axis) * a.a; d = (d + Jag(a.seed, i) * 0.13f).normalized; var p = d * r * (1.02f + 0.13f * Mathf.Sin(f * Mathf.PI) * Mathf.Abs(Mathf.Sin(a.seed)));
                    if (i > 0) Piece(last, p, thick * Mathf.Sin(Mathf.Max(0.15f, f) * Mathf.PI * 0.95f), c); last = p;
                }
            }
            if (palms.HasValue && r > 0.16f) for (int i = 0; i < 2; i++) { var c = Col(i); c.a = 0.9f; var p = palms.Value - _at + (i == 0 ? 1 : -1) * 0.12f * Vector3.Cross(Vector3.up, (_at - palms.Value).normalized + Vector3.forward * 0.01f); Bolt(p, p.normalized * r * 0.97f, Mathf.Min(thick, 0.05f), c, 31f + i, 12); }
            foreach (var s in _sparks)
            {
                float t = now - s.born, u = t / s.lasts; var p = s.at + s.v * t; var c = Col(s.c); c.a = Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI) * 1.4f; float len = Mathf.Min(0.05f + r * 0.1f, s.v.magnitude * 0.05f); Piece(p, p + s.v.normalized * Mathf.Max(len, 0.02f), 0.011f + r * 0.013f, c);
            }
            _bolts.Clear(); if (_v.Count == 0) return; _bolts.SetVertices(_v); _bolts.SetNormals(_n); _bolts.SetUVs(0, _uv); _bolts.SetUVs(1, _off); _bolts.SetColors(_c); _bolts.SetTriangles(_t, 0, false); _bolts.bounds = new Bounds(Vector3.zero, Vector3.one * (r * 9f + 8f));
        }
        /// <summary>How far out of the straight a bolt is at this joint: it drifts from one shape to another, slowly and always, and never jumps.</summary>
        static Vector3 Jag(float seed, int i) { float q = seed * 13.7f + i * 7.31f, t = Time.time * 0.55f; return new Vector3(Mathf.PerlinNoise(q, 0.3f + t) - 0.5f, Mathf.PerlinNoise(q, 9.1f + t) - 0.5f, Mathf.PerlinNoise(q, 23.7f + t) - 0.5f) * 2f; }
        void Bolt(Vector3 a, Vector3 b, float w, Color c, float seed, int k)
        {
            float len = (b - a).magnitude; var last = a; for (int i = 1; i <= k; i++) { float f = i / (float)k; var p = Vector3.Lerp(a, b, f) + Jag(seed, i) * len * 0.17f * Mathf.Sin(f * Mathf.PI); Piece(last, p, w * Mathf.Lerp(1f, 0.55f, f), c); if (i == k / 2 && len > 0.5f) { var side = (b - a) * 0.3f + Jag(seed + 5, 3) * len * 0.4f; Piece(p, p + side * 0.5f, w * 0.5f, c); Piece(p + side * 0.5f, p + side + Jag(seed + 7, 4) * len * 0.1f, w * 0.35f, c); } last = p; }
        }
        void Piece(Vector3 a, Vector3 b, float w, Color c)
        {
            var d = b - a; if (d.sqrMagnitude < 1e-10f) return; d.Normalize(); int k = _v.Count; var over = d * w * 0.4f; _v.Add(a - over); _v.Add(a - over); _v.Add(b + over); _v.Add(b + over); for (int i = 0; i < 4; i++) { _n.Add(d); _c.Add(c); }
            _off.Add(new Vector2(-w * 2, 0)); _off.Add(new Vector2(w * 2, 0)); _off.Add(new Vector2(-w * 2, 0)); _off.Add(new Vector2(w * 2, 0)); _uv.Add(new Vector2(0, 0)); _uv.Add(new Vector2(1, 0)); _uv.Add(new Vector2(0, 1)); _uv.Add(new Vector2(1, 1));
            _t.Add(k); _t.Add(k + 1); _t.Add(k + 2); _t.Add(k + 2); _t.Add(k + 1); _t.Add(k + 3);
        }

        // ------------------------------------------------------------------ the end of it

        /// <summary>Bursts here: the ball swells and thins to nothing, rings of air run out, bolts and sparks fly.</summary>
        public void Burst(Vector3 at, float across, StreakLook look)
        {
            _look = look; _across = across; _at = at; if (_quiet) { Destroy(gameObject); return; } transform.position = at; _burst = 0; _flying = true; _sparks.Clear(); float r = across / 2;
            AirRing.Puff(at, Vector3.up, Col(0), r * 2.2f + 0.8f, 0.8f); AirRing.Puff(at, Random.onUnitSphere, Col(1), r * 1.7f + 0.6f, 0.65f);
            for (int i = 0; i < 90; i++) { var d = Random.onUnitSphere; _sparks.Add(new Spark { at = d * r * 0.5f, v = d * (3f + r * Random.Range(1.2f, 3.2f)), born = Time.time, lasts = Random.Range(0.5f, 1.3f), c = i }); }
            for (int i = 0; i < 18; i++) { var d = Random.onUnitSphere; _arcs.Add(new Arc { leap = true, a = d * 0.2f, to = at + d * r * Random.Range(1.2f, 2f), born = Time.time, lasts = Random.Range(0.8f, 1.3f), seed = Random.value * 99f }); }
            var s = Source(null); s.loop = false; s.volume = 1; s.minDistance = 4f + across; s.maxDistance = 60f + across * 12f; s.pitch = Mathf.Lerp(1.5f, 0.75f, Orb.Power(across)); s.PlayOneShot(_boomClip, Mathf.Lerp(0.35f, 0.95f, Orb.Power(across)));
        }
        void Update()
        {
            using var tookHere = Hitches.Took("flying things");
            if (_burst < 0 || _quiet) return; _burst += Time.deltaTime; float u = _burst / 0.75f, r = _across / 2, left = Mathf.Clamp01(1 - u), now = Time.time;
            _ball.localScale = Vector3.one * (_across * (1f + 0.75f * (1f - left * left * left))); Dress(_skin, left * left); _skin.SetFloat("_Throb", 1.2f); _ring.SetFloat("_Size", r * 3.4f + 0.3f); _ring.SetFloat("_Strength", 1.1f * left * left); _lamp.intensity = (2f + 2f * r * r) * left * left; _hum.volume = _crackle.volume = Mathf.Min(_hum.volume, 0.5f * left);
            _arcs.RemoveAll(a => now - a.born > a.lasts); _sparks.RemoveAll(s => now - s.born > s.lasts); Draw(r, null, now); if (_burst > 4f) Destroy(gameObject);
        }

        // ------------------------------------------------------------------ shapes and sounds, made once

        static Mesh Quad() { if (_quad != null) return _quad; _quad = new Mesh { vertices = new[] { new Vector3(-.5f, -.5f), new Vector3(.5f, -.5f), new Vector3(-.5f, .5f), new Vector3(.5f, .5f) }, triangles = new[] { 0, 2, 1, 1, 2, 3 } }; _quad.bounds = new Bounds(Vector3.zero, Vector3.one * 140f); return _quad; }
        static Mesh Sphere()
        {
            if (_sphere != null) return _sphere; const int A = 96, B = 48; var v = new Vector3[(A + 1) * (B + 1)]; var t = new int[A * B * 6]; int q = 0;
            for (int j = 0; j <= B; j++) for (int i = 0; i <= A; i++) { float th = Mathf.PI * j / B, ph = 2 * Mathf.PI * i / A; v[j * (A + 1) + i] = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph)) * 0.5f; }
            for (int j = 0; j < B; j++) for (int i = 0; i < A; i++) { int k = j * (A + 1) + i; t[q++] = k; t[q++] = k + 1; t[q++] = k + A + 1; t[q++] = k + A + 1; t[q++] = k + 1; t[q++] = k + A + 2; }
            _sphere = new Mesh { vertices = v, triangles = t }; _sphere.bounds = new Bounds(Vector3.zero, Vector3.one * 1.3f); return _sphere;
        }
        static void Sounds()
        {
            if (_humClip != null) return; const int rate = 22050; var rng = new System.Random(11); AudioClip Clip(string n, float[] d) { var c = AudioClip.Create(n, d.Length, 1, rate, false); c.SetData(d, 0); return c; }
            var h = new float[rate * 2];      // (whole turns of every tone in two seconds, so it loops without a click)
            for (int i = 0; i < h.Length; i++) { float t = i / (float)rate, w = 2 * Mathf.PI * t; h[i] = 0.30f * Mathf.Sin(w * 60) + 0.20f * Mathf.Sin(w * 120.5f + 0.6f) + 0.14f * Mathf.Sin(w * 180 + Mathf.Sin(w * 1.5f)) + 0.08f * Mathf.Sin(w * 301) * (0.6f + 0.4f * Mathf.Sin(w * 7)) + 0.05f * Mathf.Sin(w * 482.5f) * (0.5f + 0.5f * Mathf.Sin(w * 11)); }
            _humClip = Clip("orb hum", h);
            var k = new float[rate * 3];
            for (int n = 0; n < 150; n++)
            {      // snaps: each a few thousandths of a second of noise dying away, a few in a burst
                int at = rng.Next(k.Length); float loud = Mathf.Pow((float)rng.NextDouble(), 2.2f) * 0.8f + 0.08f; int more = rng.Next(1, 6);
                for (int b = 0; b < more; b++) { float die = 250f + (float)rng.NextDouble() * 900f, low = 0; for (int i = 0; i < 420; i++) { float x = (float)rng.NextDouble() * 2 - 1; low += (x - low) * 0.75f; k[(at + i) % k.Length] += low * loud * Mathf.Exp(-i / (float)rate * die * 3f); } at += rng.Next(120, 900); loud *= 0.7f; }
            }
            for (int i = 0; i < k.Length; i++) k[i] = Mathf.Clamp(k[i], -0.95f, 0.95f); _crackleClip = Clip("orb crackle", k);
            var m = new float[rate * 5 / 2]; float a1 = 0, b1 = 0;
            for (int i = 0; i < m.Length; i++) { float t = i / (float)rate; a1 += ((float)rng.NextDouble() * 2 - 1 - a1) * Mathf.Lerp(0.5f, 0.03f, Mathf.Clamp01(t * 1.6f)); b1 += (a1 - b1) * 0.5f; m[i] = Mathf.Clamp((Mathf.Sin(2 * Mathf.PI * (38f * t + 60f * (1 - Mathf.Exp(-t * 7f)) / 7f)) * Mathf.Exp(-t * 2.4f) * 0.65f + b1 * Mathf.Exp(-t * 2f) * 1.6f) * Mathf.Clamp01(t * 200f) * Mathf.Clamp01((2.5f - t) * 4f), -0.95f, 0.95f); }
            _boomClip = Clip("orb burst", m);
            var w2 = new float[rate]; float lp = 0; for (int i = 0; i < w2.Length; i++) { float t = i / (float)rate; lp += ((float)rng.NextDouble() * 2 - 1 - lp) * Mathf.Lerp(0.08f, 0.45f, Mathf.Sin(Mathf.Clamp01(t * 1.6f) * Mathf.PI)); w2[i] = (lp * 1.1f + 0.25f * Mathf.Sin(2 * Mathf.PI * (180f * t + 320f * t * t))) * Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI) * 0.7f; } _whooshClip = Clip("orb let go", w2);
        }
    }
}
