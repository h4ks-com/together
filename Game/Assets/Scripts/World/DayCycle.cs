using System;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// Day and night: one whole day in each real hour, at the same moment in every game of a room (it is read off the
    /// room's clock, Fly.Craft.Now, so nothing is sent). By the minute past the hour: daylight from the hour to about
    /// twenty to; the sun sets at 42½; night from about a quarter to until five to; the sun is up again at three
    /// minutes to. Summer's share of light: some forty minutes of day, five of dusk, ten of night, five of dawn.
    ///
    /// The looks the house was made with (day, dusk, night) are the colours; this says how much of each there is at a
    /// minute, where the sun and the moon are, and which of them lights the world. The sun's road across the sky is the
    /// one great circle that passes through where the day look and the dusk look always had it, so twenty-six minutes
    /// to the hour looks as "day" always did, and twenty to as "dusk" did; it comes up opposite and stands 67° high
    /// at its highest, a summer sun.
    ///
    /// Tests keep it switched off (they set the look they need) unless one asks; the host's World settings switch it
    /// off for a room, and a look chosen with the host's keys is held until it is let go.
    /// </summary>
    public static class DayCycle
    {
        // minutes past the hour at which one look begins to give way to the next, and has
        public const float DuskFrom = 37.5f, DuskFull = 40.5f, NightFrom = 43.5f, NightFull = 45.5f, DawnFrom = 54f, DawnFull = 56f, DayFrom = 58.5f, DayFull = 61f;
        public const float Sunrise = 57f, Sunset = 42.5f;

        static readonly bool Testing = Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-autotest") >= 0;
        static bool Kept => !Testing && !Application.isBatchMode;
        static bool _on = !Testing, _read;
        /// <summary>The host's choice for their world: the clock turns the day (or the look stays as it is set).</summary>
        public static bool On
        {
            get { if (!_read) { _read = true; if (Kept) _on = PlayerPrefs.GetInt("tg.daynight", 1) == 1; } return _on; }
            set { _read = true; _on = value; if (Kept) { PlayerPrefs.SetInt("tg.daynight", value ? 1 : 0); PlayerPrefs.Save(); } }
        }

        /// <summary>For tests: the minute it is made to be (below 0: the clock's own).</summary>
        public static float TestMinute = -1f;
        /// <summary>Minutes past the hour by the room's clock, 0 to 60.</summary>
        public static float Minute
        {
            get
            {
                if (TestMinute >= 0) return Mathf.Repeat(TestMinute, 60f);
                Together.Fly.Craft.Tick();
                return Together.Fireworks.Display.Minute((float)(Together.Fly.Craft.Now % 3600.0 / 60.0));      // (night comes for a fireworks show)
            }
        }

        static float S(float a, float b, float x) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, x));

        /// <summary>How much of each look there is at a minute (they add up to one). Dawn has dusk's colours.</summary>
        public static void Weights(float minute, out float day, out float dusk, out float night)
        {
            float m = Mathf.Repeat(minute, 60f);
            if (m < 10f) m += 60f;      // (the dawn runs a minute past the hour)
            float evening = S(DuskFrom, DuskFull, m) * (1f - S(NightFrom, NightFull, m));
            night = S(NightFrom, NightFull, m) * (1f - S(DawnFrom, DawnFull, m));
            float dawn = S(DawnFrom, DawnFull, m) * (1f - S(DayFrom, DayFull, m));
            dusk = evening + dawn;
            day = Mathf.Clamp01(1f - dusk - night);
        }

        // ------------------------------------------------------------------ the hours in between

        /// <summary>How much of the morning's dusk there is at a minute (0 in the evening).</summary>
        public static float Dawn(float minute) { float m = Mathf.Repeat(minute, 60f); if (m < 10f) m += 60f; return S(DawnFrom, DawnFull, m) * (1f - S(DayFrom, DayFull, m)); }
        /// <summary>The golden light of the last of the afternoon: it comes over seven minutes and is gone when dusk is all there.</summary>
        public static float Golden(float minute) { float m = Mathf.Repeat(minute, 60f); return S(29f, 36f, m) * (1f - S(DuskFrom, 40f, m)); }
        /// <summary>The blue minutes after sunset, with the last rose low in the west.</summary>
        public static float Blue(float minute) { float m = Mathf.Repeat(minute, 60f); return S(42.6f, 44.4f, m) * (1f - S(46f, 49.5f, m)); }

        /// <summary>The mist that lies low (World/Wonder.cs): it lies in low ground as the evening cools, thinner through the night; it gathers before dawn, lies
        /// thickest as the sun comes up, and by a few minutes past the hour the sun has burned it off.</summary>
        public static float Mist(float minute)
        {
            float m = Mathf.Repeat(minute, 60f); if (m < 20f) m += 60f; float evening = 0.40f * S(37.5f, 41f, m), morning = S(49f, 55.5f, m) * (1f - S(60.5f, 67f, m)); return Mathf.Max(evening * (1f - S(60f, 65f, m)), morning);
        }

        // (as the sky's own colors are written: the way a screen shows them; a sun's is light)
        static readonly Color DawnSun = new Color(2.15f, 1.42f, 0.86f), GoldSun = new Color(2.3f, 1.5f, 0.74f);

        /// <summary>The house was made with three looks, day, dusk and night; this paints the hours between them into the mix: dawn (lilac
        /// overhead, rose and peach low down, a pale gold sun), the golden end of the afternoon, the blue of the evening, and a night whose
        /// far hills are blue. Each comes and goes over minutes. At the minutes the three looks were made for it changes nothing.</summary>
        public static void Tint(Mood m, float minute)
        {
            float dawn = Dawn(minute), gold = Golden(minute), blue = Blue(minute) * 0.8f; Weights(minute, out _, out _, out float night); night *= 1f - blue;
            void To(ref Color c, float k, float r, float g, float b) { if (k <= 0.001f) return; c = new Color(Mathf.Lerp(c.r, r, k), Mathf.Lerp(c.g, g, k), Mathf.Lerp(c.b, b, k), c.a); }
            To(ref m.zenith, dawn, 0.42f, 0.41f, 0.74f); To(ref m.horizon, dawn, 1.00f, 0.72f, 0.64f); To(ref m.ground, dawn, 0.60f, 0.50f, 0.62f);
            To(ref m.cloudColor, dawn, 1.00f, 0.82f, 0.77f); To(ref m.cloudShade, dawn, 0.64f, 0.53f, 0.78f); To(ref m.cityFar, dawn, 0.70f, 0.56f, 0.70f);
            To(ref m.ambient, dawn, 0.63f, 0.55f, 0.76f); To(ref m.flatLight, dawn, 0.26f, 0.19f, 0.41f);

            To(ref m.zenith, gold, 0.27f, 0.48f, 0.82f); To(ref m.horizon, gold, 1.00f, 0.86f, 0.64f); To(ref m.ground, gold, 0.80f, 0.68f, 0.64f);
            To(ref m.cloudColor, gold, 1.00f, 0.90f, 0.72f); To(ref m.cloudShade, gold, 0.74f, 0.62f, 0.82f); To(ref m.cityFar, gold, 0.80f, 0.68f, 0.70f);
            To(ref m.ambient, gold, 0.80f, 0.68f, 0.70f); To(ref m.flatLight, gold, 0.33f, 0.23f, 0.24f);

            To(ref m.zenith, blue, 0.10f, 0.14f, 0.42f); To(ref m.horizon, blue, 0.72f, 0.42f, 0.54f); To(ref m.cloudColor, blue, 0.58f, 0.40f, 0.60f); To(ref m.cloudShade, blue, 0.22f, 0.20f, 0.46f);

            To(ref m.horizon, night * 0.7f, 0.13f, 0.19f, 0.41f); To(ref m.zenith, night * 0.7f, 0.025f, 0.05f, 0.155f);
        }
        /// <summary>The color of the sun and its light, with the same hours in it.</summary>
        public static Color SunTint(Color sun, float minute)
        {
            var c = Color.Lerp(Color.Lerp(sun, DawnSun, Dawn(minute)), GoldSun, Golden(minute)); c.a = sun.a; return c;
        }

        /// <summary>The look there is most of: day, dusk (dawn too) or night. What animals, lamps and companions go by.</summary>
        public static string Phase(float minute)
        {
            Weights(minute, out float d, out float k, out float n);
            return n >= d && n >= k ? "night" : k > d ? "dusk" : "day";
        }
        public static string PhaseNow => Phase(Minute);
        /// <summary>It is the morning's dusk now, by the clock (never while a look is held): kept by the MoodController.</summary>
        public static bool DawnNow;
        /// <summary>The dusk that is the morning's.</summary>
        public static bool IsDawn(float minute) { float m = Mathf.Repeat(minute, 60f); return Phase(m) == "dusk" && (m > 50f || m < 10f); }

        /// <summary>For people: "day", "dusk", "night" or "dawn", and how many minutes until the next of them.</summary>
        public static string Said(float minute, out float minutesLeft)
        {
            string now = IsDawn(minute) ? "dawn" : Phase(minute);
            minutesLeft = 0;
            for (float t = 0.05f; t <= 60f; t += 0.05f)
            {
                string then = IsDawn(minute + t) ? "dawn" : Phase(minute + t);
                if (then != now) { minutesLeft = t; break; }
            }
            return now;
        }

        /// <summary>Where the sun is on its road, in degrees: 180 coming up, 90 at its highest, 0 going down, and on
        /// round underneath (below 0) through the night.</summary>
        public static float SunAngle(float minute)
        {
            float up = Mathf.Repeat(minute - Sunrise, 60f), span = Mathf.Repeat(Sunset - Sunrise, 60f);
            return up <= span ? 180f * (1f - up / span) : -180f * (up - span) / (60f - span);
        }

        /// <summary>The sun's road, from the two places the looks had it: towards where it sets, and towards its highest.</summary>
        public static void Road(Vector3 daySun, Vector3 duskSun, out Vector3 sets, out Vector3 peak)
        {
            Vector3 n = Vector3.Cross(duskSun.normalized, daySun.normalized);
            if (n.sqrMagnitude < 1e-4f) n = new Vector3(0.907f, -0.386f, 0.166f);      // (the looks as they were made, should a library have none)
            n.Normalize();
            sets = Vector3.Cross(n, Vector3.up);
            if (sets.sqrMagnitude < 1e-5f) sets = new Vector3(0.18f, 0, -0.98f);
            sets.Normalize();
            if (Vector3.Dot(sets, duskSun) < 0) sets = -sets;
            peak = Vector3.Cross(sets, n).normalized;
            if (peak.y < 0) peak = -peak;
        }

        public static Vector3 Sun(float minute, Vector3 sets, Vector3 peak)
        {
            float a = SunAngle(minute) * Mathf.Deg2Rad;
            return (Mathf.Cos(a) * sets + Mathf.Sin(a) * peak).normalized;
        }

        /// <summary>The moon: where the night look had it, drifting a few degrees across the night.</summary>
        public static Vector3 Moon(float minute, Vector3 nightMoon, Vector3 sets, Vector3 peak)
        {
            float m = Mathf.Repeat(minute, 60f);
            float along = Mathf.InverseLerp(NightFrom, DawnFull, m) * 2f - 1f;      // -1 as night falls, 1 as it lifts
            Vector3 axis = Vector3.Cross(sets, peak).normalized;
            return (Quaternion.AngleAxis(along * 7f, axis) * nightMoon.normalized).normalized;
        }

        public static float Elevation(Vector3 dir) => Mathf.Asin(Mathf.Clamp(dir.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;
    }
}
