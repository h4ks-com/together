using System.Collections.Generic;
using System.Threading.Tasks;
using Together.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.Town
{
    /// <summary>The houses of the big land's towns (ShoreHouse) as things in the world: solid in their own shape, so that one walks under
    /// an arch and between the posts of a shed and may come down on a roof; the mill's sails go round; the hall's clock goes.</summary>
    public partial class Town
    {
        int _shaping; public int Shaping => _shaping;
        async void Shape(House h, GameObject go)
        {
            // (its plainest version that still has its posts and arches)
            var b = h.b; _shaping++; var me = await Bump(() => { var m = new Mason(); ShoreHouse.Make(b, 1, null, m, false); return m; }); _shaping--;
            if (me == null) return; if (go == null) { Destroy(me); return; } go.AddComponent<MeshCollider>().sharedMesh = me; go.GetComponent<TownHouse>().shape = me;
        }
        /// <summary>A shape as something one bumps into, made ready on other threads: only its places and faces, corners that share a place made one.</summary>
        internal static async Task<Mesh> Bump(System.Func<Mason> make)
        {
            Vector3[] v = null; int[] t = null; try
            {
                await Task.Run(() =>
                {
                    var m = make(); var at = new Dictionary<(int, int, int), int>(m.nv); var p = new List<Vector3>(m.nv); var to = new int[m.nv];
                    for (int i = 0; i < m.nv; i++) { var q = m.v[i].p; var k = (Mathf.RoundToInt(q.x * 400), Mathf.RoundToInt(q.y * 400), Mathf.RoundToInt(q.z * 400)); if (!at.TryGetValue(k, out int n)) { at[k] = n = p.Count; p.Add(q); } to[i] = n; }
                    var l = new List<int>(m.nt); for (int i = 0; i + 2 < m.nt; i += 3) { int x = to[m.t[i]], y = to[m.t[i + 1]], z = to[m.t[i + 2]]; if (x != y && y != z && x != z) { l.Add(x); l.Add(y); l.Add(z); } } v = p.ToArray(); t = l.ToArray();
                });
                if (t.Length == 0) return null; var me = new Mesh { name = "what one bumps into", indexFormat = v.Length > 65500 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; me.SetVertices(v); me.SetTriangles(t, 0); await Together.World.Solids.Ready(me); return me;
            }
            catch (System.Exception e) { Debug.LogError("[Town] what one bumps into: " + e); return null; }
        }
        void Shore(House h, GameObject go)
        {
            Shape(h, go); if (h.b.kind == "windmill" && (!Blind || InsideTest.Asked)) MillSails.Begin(h.b, go.transform, _house); if (Blind) return;
            if (h.b.kind == "hall") { var spots = ShoreHouse.Make(h.b, 2, null, new Mason { dry = true }, false).spots; go.AddComponent<ChurchBells>().Begin(spots, _house, false); }
        }
    }

    /// <summary>A windmill's sails: they turn with the wind, a little faster in a gust, and creak and swish for whoever is near.</summary>
    public sealed class MillSails : MonoBehaviour
    {
        TownPlan.Building _b; MeshFilter _f; MeshRenderer _r; readonly Mesh[] _m = new Mesh[2]; float _a, _v; Quaternion _face; int _shown = -1; AudioSource _s; static AudioClip _swish; static readonly int Blow = Shader.PropertyToID("_TgBlow");
        /// <summary>For the test: the sails of one mill.</summary>
        public static MillSails Of(string id) { foreach (var q in FindObjectsByType<MillSails>(FindObjectsSortMode.None)) if (q._b != null && q._b.id == id) return q; return null; }
        /// <summary>How far round they have gone since they came (degrees; the wheels inside follow it).</summary>
        public double Gone { get; private set; }
        /// <summary>How fast they go round just now (turns a minute).</summary>
        public float Rpm => _v / 6f;
        public static void Begin(TownPlan.Building b, Transform house, Material mat)
        {
            var g = new GameObject("Sails"); g.transform.SetParent(house, false); var me = g.AddComponent<MillSails>(); me._b = b; me._f = g.AddComponent<MeshFilter>(); me._r = g.AddComponent<MeshRenderer>(); me._r.sharedMaterial = mat;
            float t = ShoreHouse.CapTurn(b); me._face = Quaternion.Euler(0, t, 0); g.transform.localPosition = ShoreHouse.Hub(b); me._a = b.seed * 37 % 360; me.Gone = me._a; g.transform.localRotation = me._face; me._v = 18;
        }
        void Update()
        {
            using var tookHere = Hitches.Took("towns");
            float d = Vector3.Distance(Together.Fly.Drone.Eye, transform.position); int want = d < 160 ? 1 : 0; _r.enabled = d < Town.LandFar; if (!_r.enabled) return;
            if (want != _shown) { if (_m[want] == null) _m[want] = ShoreHouse.Sails(_b, want == 1 ? 3 : 1).Pack().Make("sails"); _f.sharedMesh = _m[want]; _r.shadowCastingMode = ShadowCastingMode.On; _shown = want; }
            float now = Time.time, go = 24f * (0.8f + 0.25f * Mathf.Sin(now * 0.21f) + 0.12f * Mathf.Sin(now * 0.57f + 2)) * (1 + 1.2f * Shader.GetGlobalFloat(Blow)); if (now > _look) { _look = now + 0.2f; Resting = d < 90 && Below(); }
            // (with somebody out on the walk the miller's brake goes on: they come round to where all four arms are clear of it, and wait)
            if (Resting) { float left = Mathf.Repeat(ShoreHouse.SailsClear - _a, 90); go = left < 0.4f || left > 89.2f ? 0 : Mathf.Min(34, 5 + left * 1.6f); _v = go == 0 ? 0 : Mathf.MoveTowards(_v, go, Time.deltaTime * 40f); if (go > 0 && _v * Time.deltaTime > left) _v = left / Mathf.Max(1e-4f, Time.deltaTime); }
            else _v = Mathf.MoveTowards(_v, go, Time.deltaTime * 3f); float was = _a; Gone += _v * Time.deltaTime; _a = (float)(Gone % 360); transform.localRotation = _face * Quaternion.Euler(0, 0, _a);
            // (each arm that comes down past the walk sighs)
            if (d < 70 && !Application.isBatchMode && Mathf.Floor(was / 90) != Mathf.Floor(_a / 90)) { if (_s == null) { _s = gameObject.AddComponent<AudioSource>(); _s.playOnAwake = false; _s.spatialBlend = 1; _s.dopplerLevel = 0; _s.rolloffMode = AudioRolloffMode.Linear; _s.minDistance = 5; _s.maxDistance = 60; _swish ??= Swish(); } _s.pitch = 0.9f + 0.06f * Mathf.Sin(now * 3.1f); _s.volume = 0.16f * UI.Settings.Volume; _s.PlayOneShot(_swish); }
        }
        float _look; /// <summary>They stand still, somebody being out on the walk under them.</summary>
        public bool Resting { get; private set; }
        /// <summary>Is anybody on the walk round the mill, or about to step out on it?</summary>
        bool Below()
        {
            var house = transform.parent; bool At(Vector3 p) { var q = house.InverseTransformPoint(p); if (q.y < ShoreHouse.WalkAt - 0.6f || q.y > ShoreHouse.WalkAt + 1.4f) return false; float r = Mathf.Sqrt(q.x * q.x + q.z * q.z); return r < _b.W / 2 + 1.1f && r > 2.35f || ShoreHouse.ByStageDoor(q); }
            var me = Media.Radio.LocalPlayer(); if (me != null && At(me.transform.position)) return true; var net = Together.Net.NetGame.Instance; if (net != null) foreach (var p in net.Others) if (p != null && p.gameObject.activeInHierarchy && At(p.transform.position)) return true;
            foreach (var n in Together.Build.Npc.All) if (n != null && n.Present && At(n.transform.position)) return true; return false;
        }
        static AudioClip Swish()
        {
            const int R = 24000; int n = (int)(R * 1.5f); var a = new float[n]; var r = new System.Random(5); float l1 = 0, l2 = 0, c = 0; for (int i = 0; i < n; i++) { float t = i / (float)n, w = (float)r.NextDouble() * 2 - 1, k = 0.04f + 0.09f * Mathf.Sin(t * Mathf.PI); l1 += (w - l1) * k; l2 += (l1 - l2) * k; float env = Mathf.Pow(Mathf.Sin(t * Mathf.PI), 2.2f); c += (142 + 26 * Mathf.Sin(t * 9)) / R; float creak = Mathf.Sin(c * 6.2832f) * Mathf.Max(0, Mathf.Sin(t * 60f)) * Mathf.Exp(-Mathf.Pow((t - 0.62f) * 11, 2)) * 0.05f; a[i] = l2 * env * 1.9f + creak; }
            var q = AudioClip.Create("sail", n, 1, R, false); q.SetData(a, 0); return q;
        }
        void OnDestroy() { foreach (var m in _m) if (m != null) Destroy(m); }
    }

    /// <summary>A windmill's wheels: the wind shaft turns with the sails, and by their cogs the upright shaft, and the stones on their spindle.
    /// They rumble low for whoever is in there with them, with a knock for every cog.</summary>
    public sealed class MillWorks : MonoBehaviour
    {
        MillSails _sails; Transform _wind, _upright, _spindle; float _turn; AudioSource _s; static AudioClip _rumble; const float Up = ShoreHouse.BrakeCogs / (float)ShoreHouse.Staves, Out = ShoreHouse.SpurCogs / (float)ShoreHouse.NutCogs;
        /// <summary>For the test: the angles of the three.</summary>
        public Vector3 Angles => new Vector3(_wind.localEulerAngles.z, _upright.localEulerAngles.y, _spindle.localEulerAngles.y);
        public static void Begin(TownPlan.Building b, Transform inside, MillSails sails, Material mat, List<Mesh> made)
        {
            var g = new GameObject("Wheels"); g.transform.SetParent(inside, false); var me = g.AddComponent<MillWorks>(); me._sails = sails; me._turn = ShoreHouse.CapTurn(b);
            Transform One(int i, string name, Vector3 at) { var o = new GameObject(name); o.transform.SetParent(g.transform, false); o.transform.localPosition = at; var mesh = ShoreHouse.Wheels(b, i).Pack().Make(name); made.Add(mesh); o.AddComponent<MeshFilter>().sharedMesh = mesh; var r = o.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; return o.transform; }
            me._wind = One(0, "Wind shaft", ShoreHouse.ShaftAt(b)); me._upright = One(1, "Upright shaft", Vector3.zero); me._spindle = One(2, "Spindle", ShoreHouse.SpindleAt); me.Set();
        }
        void Set()
        {
            double a = _sails != null ? _sails.Gone : 0; _wind.localRotation = Quaternion.Euler(0, _turn, 0) * Quaternion.Euler(0, 0, (float)(a % 360)); _upright.localRotation = Quaternion.Euler(0, (float)((_turn + a * Up) % 360), 0); _spindle.localRotation = Quaternion.Euler(0, (float)((ShoreHouse.SpindleTurn - a * Up * Out) % 360), 0);
        }
        void LateUpdate()
        {
            using var tookHere = Hitches.Took("towns");
            Set(); if (Application.isBatchMode) return; float d = (Together.Fly.Drone.Eye - (_spindle.position + Vector3.up * 4.5f)).magnitude;
            if (d < 9f) { if (_s == null) { var g = new GameObject("Its rumble"); g.transform.SetParent(transform, false); g.transform.localPosition = _spindle.localPosition + Vector3.up * 4.5f; _s = g.AddComponent<AudioSource>(); _s.playOnAwake = false; _s.loop = true; _s.spatialBlend = 1; _s.dopplerLevel = 0; _s.rolloffMode = AudioRolloffMode.Linear; _s.minDistance = 1; _s.maxDistance = 8.5f; _s.clip = _rumble != null ? _rumble : _rumble = Rumble(); } if (!_s.isPlaying) _s.Play(); _s.pitch = Mathf.Clamp((_sails != null ? _sails.Rpm : 3) / 4f, 0.5f, 1.6f); _s.volume = 0.17f * UI.Settings.Volume; }
            else if (_s != null && _s.isPlaying) _s.Stop();
        }
        /// <summary>Stone going round on stone, and wood knocking on wood, eight cogs to a turn of the loop.</summary>
        static AudioClip Rumble()
        {
            const int R = 24000; int n = R * 6; var a = new float[n]; var r = new System.Random(31); float l1 = 0, l2 = 0, l3 = 0; for (int i = 0; i < n; i++) { float t = i / (float)n, w = (float)r.NextDouble() * 2 - 1; l1 += (w - l1) * 0.05f; l2 += (l1 - l2) * 0.05f; l3 += (l2 - l3) * 0.02f; float turn = 0.75f + 0.25f * Mathf.Sin(t * Mathf.PI * 2 * 4); a[i] = (l2 * 1.5f + l3 * 2.4f) * turn; }
            for (int c = 0; c < 16; c++) { int at = (int)((c + 0.10f * ((float)r.NextDouble() - 0.5f)) * n / 16f); float f = 190 + 40 * (float)r.NextDouble(), v = 0.10f + 0.05f * (float)r.NextDouble(); for (int i = 0; i < 3000; i++) { float t = i / (float)R; a[((at + i) % n + n) % n] += v * Mathf.Exp(-t * 60) * Mathf.Sin(t * f * 6.2832f) + v * 0.4f * Mathf.Exp(-t * 130) * Mathf.Sin(t * f * 2.7f * 6.2832f); } }
            int x = 3000; for (int i = 0; i < x; i++) { float t = i / (float)x; a[i] = Mathf.Lerp(a[n - x + i], a[i], t); } var cut = new float[n - x]; System.Array.Copy(a, cut, cut.Length); var q = AudioClip.Create("mill", cut.Length, 1, R, false); q.SetData(cut, 0); return q;
        }
    }
}
