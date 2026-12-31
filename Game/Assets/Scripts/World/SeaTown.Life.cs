using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Cooking;
using Together.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.World
{
    /// <summary>What lives there: the look of its water, the lamps that light whoever is near them, the leaf sheep on their ledge, the plankton that
    /// drifts along the ways and lights where somebody swims.</summary>
    public sealed partial class SeaTown
    {
        // ------------------------------------------------------------------ its water

        static readonly string[] RampHex = { "#04141C", "#0A2E3A", "#174C5C", "#1E7288", "#2590AA", "#33AAC2", "#5CC6D6", "#B4ECEC" };
        static Vector4[] _ramp; readonly Vector4[] _rampNow = new Vector4[8]; float _shown, _day = 1;
        /// <summary>How much of its water is round my eyes: 0 elsewhere, 1 in the middle of it.</summary>
        public static float Shown => _one != null ? _one._shown : 0;
        /// <summary>How much night it is (0 by day, 1 when the lamps are on).</summary>
        public static float Night => _one != null ? 1 - _one._day : 0;
        /// <summary>How clear it is to my eyes: somebody who wears the red cap or the pearl sees further in it.</summary>
        public static bool Clear;
        static float Ease(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }

        void Look(Vector3 eye)
        {
            var lamp = Shader.GetGlobalColor("_TgTownGlow"); _day = 1 - Mathf.Clamp01(Mathf.Max(lamp.r, lamp.g, lamp.b) * 0.85f);             bool dry = InBell(eye); float d = Mathf.Min(Away(eye), Vector3.Distance(eye, BellNow) - 6f); _shown = WaterEyes.Under || dry ? Ease(250f, 120f, d) * (dry ? 1 : Ease(-4f, -13f, eye.y)) : 0; WaterEyes.InDry = dry; WaterEyes.Deepen(_shown); Shader.SetGlobalVector("_TgSea", new Vector4(_shown, Clear ? 24f : 15f, Clear ? 140f : 105f, 0.97f)); if (_shown <= 0) return;
            if (_ramp == null) _ramp = RampHex.Select(h => { ColorUtility.TryParseHtmlString(h, out var c); return (Vector4)c.linear; }).ToArray(); var tint = Vector4.Lerp(new Vector4(0.16f, 0.20f, 0.27f, 1), Vector4.one, _day);
            for (int i = 0; i < 8; i++) _rampNow[i] = Vector4.Scale(_ramp[i], tint); Shader.SetGlobalVectorArray("_TgSeaRamp", _rampNow); Shader.SetGlobalVector("_TgSeaLevel", new Vector4(-44f, 95f, _day, 1 - _day)); float deep = Mathf.Clamp(Mathf.Exp((eye.y + 24f) / 80f), 0.45f, 1.5f);
            Shader.SetGlobalVector("_SeaUp", Vector4.Scale(new Vector4(0.115f, 0.300f, 0.390f, 1), tint) * deep); Shader.SetGlobalVector("_SeaLow", Vector4.Scale(new Vector4(0.012f, 0.040f, 0.080f, 1), tint) * deep); Shader.SetGlobalFloat("_SeaClock", Time.time % 7200f);
        }

        // ------------------------------------------------------------------ what moves

        struct Mover { public int model; public Stand stand; }
        Mover[] _moved = System.Array.Empty<Mover>(); int _stringFrom, _stringLamp = -1; float[] _stringSize = System.Array.Empty<float>(); Vector3[] _stringLine; int _bellFrom; readonly List<Sheep> _sheep = new List<Sheep>();
        sealed class Sheep { public Vector3 home, at, to, up = Vector3.up; public float size, yaw, wait, lit; public int stand; public Transform body; }

        Mover[] Movers(Whole w)
        {
            var l = new List<Mover>(); _sheep.Clear(); int Find(string n) => System.Array.FindIndex(w.models, m => m.name == n);
            foreach (var s in _told["sheep"]) { int m = Find((string)s["model"]); if (m < 0) continue; var q = Q(s["q"]); _sheep.Add(new Sheep { home = At + V(s["p"]), at = At + V(s["p"]), to = At + V(s["p"]), size = (float)s["s"], yaw = q.eulerAngles.y, wait = 2 + 3 * _sheep.Count, stand = l.Count }); l.Add(new Mover { model = m, stand = new Stand { at = (Vector4)(At + V(s["p"])) + new Vector4(0, 0, 0, (float)s["s"]), turn = new Vector4(q.x, q.y, q.z, q.w), light = new Vector4(0.30f, 0.34f, 0.36f, l.Count * 0.31f % 1f) } }); }
            // (the string of lamp jellies from the Bell down to the market: like ones that hang elsewhere along the ways)
            _stringFrom = l.Count; var jellies = Enumerable.Range(0, w.models.Length).Where(m => w.models[m].name.StartsWith("jelly") && w.which.Contains((ushort)m)).ToArray(); _stringSize = new float[jellies.Length == 0 ? 0 : 18];
            for (int i = 0; i < _stringSize.Length; i++) { int m = jellies[i % jellies.Length]; var like = w.stands[System.Array.FindIndex(w.which, q => q == m)]; _stringSize[i] = Mathf.Clamp(w.models[m].box.extents.magnitude * like.at.w, 0.42f, 0.62f) / Mathf.Max(0.01f, w.models[m].box.extents.magnitude) * (i % 3 == 0 ? 1.25f : 0.95f); like.light = new Vector4(0.20f, 0.26f, 0.32f, i * 0.37f % 1f); l.Add(new Mover { model = m, stand = like }); }
            _bellFrom = l.Count; for (int m = 0; m < w.models.Length; m++) if (w.models[m].name.StartsWith("the Bell")) l.Add(new Mover { model = m, stand = new Stand { at = new Vector4(BellNow.x, BellNow.y, BellNow.z, 1), turn = new Vector4(0, 0, 0, 1), light = new Vector4(0.10f, 0.12f, 0.16f, 0.5f) } });
            return l.ToArray();
        }
        /// <summary>Puts what moves where it is now; gives the first of them in the long list.</summary>
        int Movings()
        {
            foreach (var s in _sheep) { ref var o = ref _stands[_still + s.stand]; var q = Quaternion.LookRotation(Vector3.ProjectOnPlane(Quaternion.Euler(0, s.yaw, 0) * Vector3.forward, s.up).normalized, s.up); o.at = new Vector4(s.at.x, s.at.y, s.at.z, s.size); o.turn = new Vector4(q.x, q.y, q.z, q.w); o.lamp.w = s.lit; Measure(_still + s.stand); }
            Vector3 foot = StringFoot, along = StringTop - foot; float far = along.magnitude; along /= Mathf.Max(0.01f, far);
            for (int k = 0; k < _stringSize.Length; k++)      // (as many as fit between the two ends: the others are drawn up under the rim)
            {
                float a = 0.6f + k * 2.6f, show = Mathf.Clamp01((far - a) / 1.6f); show = show * show * (3 - 2 * show); ref var o = ref _stands[_still + _stringFrom + k]; float t = Time.time; var p = foot + along * Mathf.Min(a, far) + new Vector3(Mathf.Sin(t * 0.31f + k * 0.7f) * 0.28f, Mathf.Sin(t * 0.83f + k) * 0.10f, Mathf.Cos(t * 0.27f + k * 0.9f) * 0.28f); var q = Quaternion.Euler(Mathf.Sin(t * 0.4f + k) * 6f, k * 67f, Mathf.Cos(t * 0.37f + k) * 6f);
                o.at = new Vector4(p.x, p.y, p.z, Mathf.Max(0.0005f, _stringSize[k] * show)); o.turn = new Vector4(q.x, q.y, q.z, q.w); Measure(_still + _stringFrom + k); if (_stringLamp >= 0 && _stringLamp + k < _lampAt.Length) _lampAt[_stringLamp + k] = show > 0.5f ? p : new Vector3(0, -9999, 0);
            }
            if (_stringLine != null) for (int k = 0; k < _stringLine.Length; k++) _stringLine[k] = foot + along * (far * (1 - k / (_stringLine.Length - 1f)));
            var b = BellTurn; for (int i = _bellFrom; i < _moved.Length; i++) { ref var o = ref _stands[_still + i]; o.at = new Vector4(BellNow.x, BellNow.y, BellNow.z, 1); o.turn = new Vector4(b.x, b.y, b.z, b.w); Measure(_still + i); }
            return _still;
        }

        // ------------------------------------------------------------------ lamps for whoever comes near them (what stands still has their light in its own paint)

        sealed class Lit { public Light light; public int of = -1; public float now; }
        Vector3[] _lampAt; float[] _lampPower; Color[] _lampColor; readonly List<Lit> _lights = new List<Lit>(); float _lampsNext; Transform _under;

        IEnumerator LifeStart(Whole w, Transform under)
        {
            _under = under; var l = (Newtonsoft.Json.Linq.JArray)_told["lamps"]; _lampAt = l.Select(q => At + V(q["p"])).ToArray(); _lampPower = l.Select(q => (float)q["power"]).ToArray(); _lampColor = l.Select(q => { var c = V(q["color"]); return new Color(c.x, c.y, c.z).gamma; }).ToArray(); { int n = _stringSize.Length; _stringLamp = _lampAt.Length; _lampAt = _lampAt.Concat(Enumerable.Repeat(new Vector3(0, -9999, 0), n)).ToArray(); _lampPower = _lampPower.Concat(Enumerable.Repeat(150f, n)).ToArray(); _lampColor = _lampColor.Concat(Enumerable.Repeat(new Color(0.55f, 0.94f, 1f), n)).ToArray(); } yield return null;
            if (Draws) for (int i = 0; i < 8; i++) { var g = new GameObject("a lamp near by"); g.transform.SetParent(under, false); var u = g.AddComponent<Light>(); u.type = LightType.Point; u.shadows = LightShadows.None; u.intensity = 0; u.enabled = false; _lights.Add(new Lit { light = u }); }
            foreach (var s in _sheep)
            {
                var g = new GameObject("leaf sheep"); g.transform.SetParent(under, false); g.transform.position = s.at + Vector3.up * 0.3f * s.size; var c = g.AddComponent<CapsuleCollider>(); c.direction = 2; c.radius = 0.32f * s.size; c.height = 1.1f * s.size; g.AddComponent<SeaSheep>().Is(this, _sheep.IndexOf(s)); s.body = g.transform;
            }
            yield return Stalls(w, under);
        }
        void LifeEnd() { _stringLamp = -1; _stringLine = null; _lines = null; _lights.Clear(); _sheep.Clear(); if (_speck != null) _speck.Clear(); }

        void LifeStep(Vector3 eye)
        {
            float dt = Time.deltaTime; SheepStep(dt); if (_shown < 0.01f) { foreach (var q in _lights) if (q.light.enabled) q.light.enabled = false; return; } Specks(eye, dt);
            if (Time.time > _lampsNext && _lights.Count > 0)
            {
                _lampsNext = Time.time + 0.25f; var best = new (float s, int i)[_lights.Count]; int n = 0; for (int i = 0; i < _lampAt.Length; i++) { float s = _lampPower[i] / ((_lampAt[i] - eye).sqrMagnitude + 5f); if (n < best.Length) best[n++] = (s, i); else { int low = 0; for (int k = 1; k < n; k++) if (best[k].s < best[low].s) low = k; if (s > best[low].s) best[low] = (s, i); } }
                var want = new HashSet<int>(best.Take(n).Select(q => q.i)); foreach (var q in _lights) if (want.Contains(q.of)) want.Remove(q.of); else if (q.of >= 0) q.of = -2 - q.of; foreach (var q in _lights) if (q.of < 0 && q.now < 0.02f && want.Count > 0) { q.of = want.First(); want.Remove(q.of); }
            }
            foreach (var q in _lights)
            {
                q.now = Mathf.MoveTowards(q.now, q.of >= 0 ? 1 : 0, dt * 2.2f); int i = q.of >= 0 ? q.of : -2 - q.of; bool on = q.now > 0.01f && i >= 0 && i < _lampAt.Length && q.of != -1; if (q.light.enabled != on) q.light.enabled = on; if (!on) continue;
                float p = Mathf.Min(_lampPower[i] * 0.0253f, 9f); q.light.transform.position = _lampAt[i]; q.light.color = _lampColor[i]; q.light.range = Mathf.Clamp(Mathf.Sqrt(p / 0.02f), 4f, 20f); q.light.intensity = p * q.now * _shown;
            }
        }

        // ------------------------------------------------------------------ the leaf sheep: they creep about their ledge, stop to graze, and light up when they are stroked

        void SheepStep(float dt)
        {
            foreach (var s in _sheep)
            {
                s.lit = Mathf.MoveTowards(s.lit, 0, dt * 0.22f); s.wait -= dt; var d = s.to - s.at; d.y = 0; if (d.magnitude < 0.04f || s.wait < -40f) { if (s.wait < 0) { var o = Random.insideUnitCircle * 1.5f; s.to = s.home + new Vector3(o.x, 0, o.y); s.wait = Random.Range(6f, 22f); } else s.to = s.at; } else if (s.wait < 0)
                {
                    s.yaw = Mathf.MoveTowardsAngle(s.yaw, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 24f * dt); var step = Quaternion.Euler(0, s.yaw, 0) * Vector3.forward * (0.075f * s.size * dt); bool free = true; foreach (var o in _sheep) if (o != s) { var e = o.at - s.at - step * 8f; e.y = 0; if (e.magnitude < 0.75f * (o.size + s.size) * 0.7f) free = false; }
                    if (!free) { s.to = s.at; s.wait = Random.Range(3f, 9f); } else if (Physics.Raycast(s.at + step + Vector3.up * 0.9f, Vector3.down, out var h, 2.2f, 1, QueryTriggerInteraction.Ignore) && h.collider.name == "rock" && h.normal.y > 0.6f) { s.at = h.point; s.up = Vector3.Slerp(s.up, h.normal, dt * 2f).normalized; } else { s.to = s.at; s.wait = 3f; }
                }
                if (s.body != null) s.body.SetPositionAndRotation(s.at + s.up * 0.3f * s.size, Quaternion.Euler(0, s.yaw, 0));
            }
        }
        public static void Stroke(int i) { if (_one != null && i < _one._sheep.Count) { var s = _one._sheep[i]; s.lit = 1.6f; s.wait = Mathf.Max(s.wait, 6f); s.to = s.at; Games.Sounds.Play("ding", s.at, 0.25f, 1.9f); } }

        // ------------------------------------------------------------------ plankton: along the ways the current carries it, and it lights where somebody stirs the water

        ParticleSystem _speck; List<(Vector3[] line, float[] len, Color[] col)> _lines; float _speckDue, _moteDue; readonly Dictionary<Transform, (Vector3 at, float due)> _stirred = new Dictionary<Transform, (Vector3, float)>();
        void Specks(Vector3 eye, float dt)
        {
            if (_speck == null) _speck = Plankton(transform); if (_lines == null) _lines = _told["ways"].Select(q => { var p = q["line"].Select(e => At + V(e)).ToArray(); var len = new float[p.Length]; for (int i = 1; i < p.Length; i++) len[i] = len[i - 1] + (p[i] - p[i - 1]).magnitude; return (p, len, q["colors"].Select(c => { ColorUtility.TryParseHtmlString((string)c, out var k); return k; }).ToArray()); }).ToList(); if (_stringLine == null) { _stringLine = Enumerable.Range(0, 24).Select(k => Vector3.Lerp(StringTop, StringFoot, k / 23f)).ToArray(); for (int k = 0; k < 2; k++) _lines.Add((_stringLine, new float[24], new[] { new Color(0.55f, 0.95f, 1f), new Color(0.85f, 0.98f, 1f), new Color(1f, 0.72f, 0.88f) })); }      // (and down the string from the Bell)
            _speckDue += dt * 150f * _shown; int tries = 0; while (_speckDue > 1 && tries++ < 60)      // (the ways near by: a band of it, going with the current)
            {
                var (p, len, col) = _lines[Random.Range(0, _lines.Count)]; int i = Random.Range(0, p.Length - 1); if ((p[i] - eye).sqrMagnitude > 45f * 45f) { _speckDue -= 0.12f; continue; } _speckDue -= 1; var way = (p[i + 1] - p[i]).normalized; var at = Vector3.Lerp(p[i], p[i + 1], Random.value) + Random.insideUnitSphere * 0.75f;
                _speck.Emit(new ParticleSystem.EmitParams { position = at, velocity = way * Random.Range(0.45f, 0.9f), startColor = col[Random.Range(0, col.Length)], startSize = Random.Range(0.022f, 0.05f), startLifetime = Random.Range(3f, 6f) }, 1);
            }
            _moteDue += dt * 34f * _shown; while (_moteDue > 1) { _moteDue -= 1; _speck.Emit(new ParticleSystem.EmitParams { position = eye + Random.insideUnitSphere * 14f, velocity = new Vector3(0.05f, -0.035f, 0.03f), startColor = new Color(0.45f, 0.65f, 0.75f, 0.35f), startSize = Random.Range(0.008f, 0.02f), startLifetime = Random.Range(4f, 8f) }, 1); }
        }
        /// <summary>Somebody moves through the water here: it lights where they stir it. (Called for everybody who swims, by night in any water, down here always.)</summary>
        public static void Stirred(Vector3 at, Vector3 v, float strength)
        {
            if (_one == null || !Draws) return; if (_one._speck == null) _one._speck = Plankton(_one.transform); int n = Mathf.Clamp(Mathf.RoundToInt(strength * 5), 1, 9); for (int i = 0; i < n; i++) { bool green = Random.value < 0.2f; _one._speck.Emit(new ParticleSystem.EmitParams { position = at + Random.insideUnitSphere * 0.4f, velocity = v * Random.Range(0.05f, 0.3f) + Random.insideUnitSphere * 0.22f, startColor = green ? new Color(0.45f, 1f, 0.68f, 1f) : new Color(0.30f, 0.92f, 1f, 1f), startSize = Random.Range(0.014f, 0.042f), startLifetime = Random.Range(0.8f, 2.4f) }, 1); }
        }
        static ParticleSystem Plankton(Transform under)
        {
            var g = new GameObject("Plankton"); g.transform.SetParent(under, false); g.SetActive(false); var ps = g.AddComponent<ParticleSystem>(); var m = ps.main; m.loop = false; m.playOnAwake = false; m.maxParticles = 2200; m.simulationSpace = ParticleSystemSimulationSpace.World; var e = ps.emission; e.enabled = false; var s = ps.shape; s.enabled = false; var c = ps.colorOverLifetime; c.enabled = true;
            var k = new Gradient(); k.SetKeys(new[] { new GradientColorKey(Color.white, 0) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.16f), new GradientAlphaKey(0.8f, 0.55f), new GradientAlphaKey(0, 1) }); c.color = k; var z = ps.noise; z.enabled = true; z.strength = 0.10f; z.frequency = 0.35f; z.quality = ParticleSystemNoiseQuality.Low;
            var r = g.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = new Material(Resources.Load<Shader>("Shaders/SeaSpeck")); r.renderMode = ParticleSystemRenderMode.Billboard; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.maxParticleSize = 0.02f; g.SetActive(true); return ps;
        }

    }

    /// <summary>One of the leaf sheep, for whoever wants to stroke it.</summary>
    public class SeaSheep : MonoBehaviour, IUsable, IWorded
    {
        int _i; public void Is(SeaTown t, int i) => _i = i;
        public string Word(FirstPersonController me) => "stroke the leaf sheep";
        public void Use(FirstPersonController me) => SeaTown.Stroke(_i);
    }
}
