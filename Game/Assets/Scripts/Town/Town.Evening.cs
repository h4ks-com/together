using System.Collections.Generic;
using Together.Build;
using Together.World;
using UnityEngine;

namespace Together.Town
{
    /// <summary>
    /// The villages after sunset. Every floor of a house has its own bedtime: its windows are lit at dusk, go dark one house after another as
    /// the night goes on, and the baker's light is the first to be seen again. A house in a village where nobody lives stays dark, unless somebody is in it; the
    /// city's houses, whose people nobody has written down, are lived in all the same.
    /// The order is written into the windows themselves (their number, which the shader holds against how many are lit just now), so that a
    /// window far off, the same window close by and the lamp in the room behind it always say the same thing.
    /// What burns outside throws its light where it hangs: the lanterns by the doors, the shops' windows, and a glow on the ground before a lit window.
    /// </summary>
    public static class HomeLights
    {
        const float Share = 0.33f;      // (the share of windows lit at the height of the evening: MoodLibrary's night, in Town.Air)
        static readonly byte[] _ids = Make();
        static byte[] Make()
        {
            var o = new byte[101]; for (int k = 0; k <= 100; k++) { float want = k == 0 ? 0f : 1f - Share * (1f - (k - 1) / 99f), best = 9; for (int i = 1; i <= 250; i++) { float e = Mathf.Abs(Hash((byte)i) - want); if (e < best) { best = e; o[k] = (byte)i; } } } return o;
        }
        static float Hash(byte id) { float f = id * 0.6180339f; return f - Mathf.Floor(f); }
        /// <summary>Does this house stand empty, to look at? (cold: nothing is written down of who lives there and with what. In the villages that means nobody; of the city's houses, b and a number, it is true of every one.)</summary>
        public static bool Empty(TownPlan.Building b) => b.cold && !City(b);
        /// <summary>One of the city's own houses.</summary>
        public static bool City(TownPlan.Building b) => b.style == TownPlan.Style.shore && b.id != null && b.id.Length > 1 && b.id[0] == 'b' && char.IsDigit(b.id[1]);
        /// <summary>What color a home's light has: mostly the warm one, here and there a cooler or a pink one (homeHue in TownGlass.hlsl, the same sum).</summary>
        public static Color Hue(byte id) { float h = id * 0.7548777f; h -= Mathf.Floor(h); return h < 0.80f ? Color.white : h < 0.91f ? new Color(0.86f, 1.02f, 1.65f) : new Color(1f, 0.74f, 1.45f); }
        /// <summary>The number of the windows on one floor of a house: how late its light burns.</summary>
        public static byte Id(TownPlan.Building b, bool up)
        {
            if (Empty(b) || b.cold && !b.shop && (b.seed * 31 + 17) % 100 < 8) return _ids[0]; /* (and of the city's homes one in twelve is out tonight) */ float r = (b.seed * 53 + (up ? 41 : 7)) % 97 / 96f;
            float late = b.kind switch { "bakehouse" => up ? 0.3f : 1f, "inn" => up ? 0.75f : 0.97f, "long" => 0.85f, "hall" => 0.8f, "smithy" => 0.25f, "windmill" => up ? 0.5f : 0.7f, "roundbarn" => 0.2f, _ => up ? 0.12f + 0.86f * r : b.shop ? /* (a shop leaves its window and its sign on longer than people sit up) */ 0.45f + 0.50f * r : 0.02f + 0.86f * r };
            return _ids[1 + Mathf.RoundToInt(late * 99)];
        }
        /// <summary>The number of a window in a house of many homes: f (0 to 1) is how late its light burns.</summary>
        public static byte Late(float f) => _ids[1 + Mathf.RoundToInt(Mathf.Clamp01(0.05f + 0.93f * f) * 99)];
        /// <summary>Is a window with this number lit now? (The shaders' own sum.)</summary>
        public static bool Lit(byte id) => Now > 0.001f && Hash(id) >= 1 - Now;
        /// <summary>What share of all windows is lit just now.</summary>
        public static float Now;
        /// <summary>How that share goes through the night, by the minute of the hour (a day an hour).</summary>
        public static float Through(float minute)
        {
            float m = Mathf.Repeat(minute, 60f); float L(float a, float b, float x, float y) => Mathf.Lerp(x, y, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, m)));
            // the share itself: up through dusk over minutes, nearly every home until late, a good third still in the dead of night, and up again before dawn (Share is all of them)
            float want = Share * (m < 30f ? 0f : m < 50f ? L(37.6f, 42.4f, 0f, 0.97f) : m < 54f ? L(50f, 53.6f, 0.97f, 0.37f) : m < 56f ? L(54f, 55.6f, 0.37f, 0.62f) : L(56f, 59.5f, 0.62f, 0f));
            // (Town.Air holds this against how lit the sky's look has windows, 0.02 by day, 0.42 at dusk, 0.22 at night, and three quarters of that: taken out again here, for it halved the lights just as night fell)
            DayCycle.Weights(minute, out float day, out float dusk, out float night); return want / (0.75f * Mathf.Max(0.02f, day * 0.02f + dusk * 0.42f + night * 0.22f));
        }
    }

    public partial class Town
    {
        const int Lamps = 22; const float LampsTo = 46f;
        sealed class Lamplight { public Light l; public House h; public int i; public float on, want, bright, seed; }
        readonly List<Lamplight> _glows = new List<Lamplight>(); readonly List<(House h, int i, float d)> _burning = new List<(House, int, float)>(); float _glowAt;
        /// <summary>For the tests: how many lights burn outside round about, and how many rooms are lit of those that stand.</summary>
        public (int outside, int rooms, int of) Evening { get { int a = 0, r = 0, n = 0; foreach (var g in _glows) if (g.on > 0.05f) a++; foreach (var h in _list) if (h.indoor != null) foreach (var l in h.indoor.lamps) { n++; if (l.lamp != null && l.lamp.share > 0.5f) r++; } return (a, r, n); } }

        /// <summary>Is somebody in this house just now (a player, a companion)?</summary>
        static bool SomebodyIn(House h) { foreach (var p in Door.Bodies) if (p.at != null) { var q = h.go.transform.InverseTransformPoint(p.at.position); if (Mathf.Abs(q.x) < h.b.W / 2 && Mathf.Abs(q.z) < h.b.D / 2 && q.y > -1.5f && q.y < h.b.Eaves + 5f) return true; } return false; }

        /// <summary>The light of the room this point is in, in a house that stands open (null: in none): a light on its wall goes on and out with it.</summary>
        public static RoomLamp LampOver(Vector3 at)
        {
            RoomLamp best = null; float least = 1e9f; if (One == null) return null;
            foreach (var h in One._list) { if (h.indoor == null || h.go == null) continue; var q = h.go.transform.InverseTransformPoint(at); if (Mathf.Abs(q.x) > h.b.W / 2 + 0.2f || Mathf.Abs(q.z) > h.b.D / 2 + 0.2f) continue; foreach (var l in h.indoor.lamps) { if (l.lamp == null) continue; var o = l.lamp.transform.position - at; if (o.y < -0.6f || o.y > 2.6f) continue; float d = o.x * o.x + o.z * o.z; if (d < least) { least = d; best = l.lamp; } } }
            return best;
        }

        void Lights(Vector3 eye)
        {
            float now = HomeLights.Now;
            if (Time.unscaledTime > _glowAt)
            {
                _glowAt = Time.unscaledTime + 0.25f; _burning.Clear();
                foreach (var h in _list)
                {
                    if (h.indoor == null && (now <= 0.02f || h.spots == null)) { h.home = false; continue; } if (h.go == null) continue; bool shore = h.b.style == TownPlan.Style.shore; float d = shore && h.indoor != null || now > 0.02f && h.spots != null ? Distance(h, eye) : 1e9f;
                    if (h.indoor != null && shore)
                    {
                        bool dark = now > 0.02f, home = dark && SomebodyIn(h), eyeIn = dark && d < 0.5f; h.home = home;
                        foreach (var l in h.indoor.lamps) if (l.lamp != null) { l.lamp.share = !dark || home || HomeLights.Lit(HomeLights.Id(h.b, l.up)) ? 1f : 0f; l.lamp.boost = dark && !eyeIn ? 2.4f : 1f; }
                        float warm = home ? 1f : h.b.cold ? 0f : Mathf.Clamp01(0.18f + TownSmoke.Much(h.b, 0.5f, 0, NpcClock.NowMin)); foreach (var f in h.indoor.fires) if (f != null) f.Burn = warm;
                    }
                    else h.home = false;
                    if (now <= 0.02f || h.spots == null || d > LampsTo) continue;
                    for (int i = 0; i < h.spots.Count; i++)
                    {
                        var s = h.spots[i]; if (s.what != Spot.Is.Light || HomeLights.Empty(h.b) && !h.home) continue; if (s.n >= 4 && shore && !h.home && !HomeLights.Lit(HomeLights.Id(h.b, false))) continue;
                        float e = (h.go.transform.TransformPoint(s.at) - eye).magnitude; if (e < LampsTo) _burning.Add((h, i, e * (s.n == 4 ? 1.35f : 1f)));
                    }
                }
                _burning.Sort((a, b) => a.d.CompareTo(b.d)); int keep = Mathf.Min(Lamps, _burning.Count);
                foreach (var g in _glows) g.want = 0;
                for (int k = 0; k < keep; k++) { Lamplight g = null; foreach (var q in _glows) if (q.h == _burning[k].h && q.i == _burning[k].i) { g = q; break; } if (g != null) { g.want = 1; _burning[k] = (null, 0, 0); } }
                for (int k = 0; k < keep; k++)
                {
                    var (h, i, _) = _burning[k]; if (h == null) continue; Lamplight g = null; foreach (var q in _glows) if (q.want == 0 && q.on <= 0.01f) { g = q; break; }
                    if (g == null) { if (_glows.Count >= Lamps + 8) break; g = new Lamplight { l = new GameObject("Lamplight").AddComponent<Light>() }; g.l.transform.SetParent(transform, false); g.l.shadows = LightShadows.None; g.l.enabled = false; _glows.Add(g); }
                    g.h = h; g.i = i; g.want = 1; g.on = 0; Hang(g, h.spots[i]);
                }
            }
            foreach (var g in _glows)
            {
                if (g.on == 0 && g.want == 0) continue; g.on = Mathf.MoveTowards(g.on, g.want, Time.deltaTime * 0.45f); bool lit = g.on > 0.001f; if (g.l.enabled != lit) g.l.enabled = lit; if (!lit) { g.h = null; continue; }
                float t = Time.time; g.l.intensity = g.bright * g.on * Mathf.Clamp01(now * 6f) * (g.seed < 0 ? 1f : 0.97f + 0.03f * Mathf.Sin(t * 0.7f + g.seed));
            }
        }
        /// <summary>One light where a spot of a house is: a lantern's all round, a window's outward and down.</summary>
        static void Hang(Lamplight g, Spot s)
        {
            var t = g.h.go.transform; var l = g.l; var c = (Color)s.c; g.seed = s.n == 1 || s.n == 3 ? (g.h.b.seed * 13 + g.i) % 31 * 0.21f : -1f;
            if (s.n == 2 || s.n >= 4)
            {
                l.type = LightType.Spot; var o = t.TransformDirection(Quaternion.Euler(0, s.yaw, 0) * Vector3.forward); l.transform.SetPositionAndRotation(t.TransformPoint(s.at), Quaternion.LookRotation((o + Vector3.down * 0.62f).normalized, Vector3.up));
                l.spotAngle = 118f; l.innerSpotAngle = 36f; l.range = 7.5f; Wonder.Hung.Remove(l); l.color = s.n == 5 ? /* (a later shop's: lit the way shops were then) */ c : s.n == 4 ? new Color(1f, 0.68f, 0.34f) * HomeLights.Hue(HomeLights.Id(g.h.b, false)) : new Color(1f, 0.74f, 0.44f); g.bright = s.n == 4 ? 5.5f : 3.4f;
            }
            else
            {
                // (a wall lamp's light is reckoned from a good step before the wall: from the lamp itself it burned the plaster white round it and reached nothing else. Its glow in the air stays at the lamp)
                l.type = LightType.Point; l.transform.position = t.TransformPoint(s.at + Quaternion.Euler(0, s.yaw, 0) * Vector3.forward * (s.n == 1 ? 1.0f : 0f)); if (s.n == 1) Wonder.Hung[l] = t.TransformPoint(s.at + Quaternion.Euler(0, s.yaw, 0) * Vector3.forward * 0.12f); else Wonder.Hung.Remove(l);
                l.range = s.n == 3 ? 7f : 8.5f; l.color = s.n == 3 ? Color.Lerp(c, new Color(1f, 0.62f, 0.32f), 0.5f) : new Color(1f, 0.72f, 0.42f); g.bright = s.n == 3 ? 1.6f : 1.35f;
            }
        }
        void LightsGone(House h) { foreach (var g in _glows) if (g.h == h) { g.h = null; g.want = g.on = 0; if (g.l != null) g.l.enabled = false; } }
    }
}
