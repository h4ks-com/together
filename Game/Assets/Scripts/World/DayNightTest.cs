using System;
using System.Collections;
using System.Linq;
using Together.Animals;
using Together.Net;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Together.World
{
    /// <summary>-tg-daynighttest [alone|host|guest]: day and night. Alone: the hour's timetable (how much of each look at
    /// each minute, how long day, dusk, night and dawn last), the sun's road (through where the day and dusk looks had
    /// it, up on one side and down on the other, a summer's height); then in the game, with the minute set by hand, a
    /// whole hour gone through twenty times a minute: the sky, the fill light, the exposure, the lamps, the light that
    /// casts shadows, none of them jumping, the light never from below, the sun and moon never swapped in view; what
    /// goes by the time of day (animals, the flocks, the moon hood); a look held and let go, by key, console and
    /// setting. Host and guest (two games): a look the host holds reaches a guest who joins later, letting go does
    /// too, and both are at the same minute. Silent; nothing kept.</summary>
    public class DayNightTest : MonoBehaviour
    {
        public static string Role()
        {
            var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-tg-daynighttest");
            if (i < 0) return null;
            string next = i + 1 < a.Length ? a[i + 1] : "";
            return next == "host" || next == "guest" || next == "shots" ? next : "alone";
        }

        // (pictures: the player's camera held where the picture is taken from)
        Vector3? _hold; Quaternion _look;
        void LateUpdate()
        {
            if (_hold == null) return; var me = Together.Media.Radio.LocalPlayer(); var cam = Camera.main; if (me == null || cam == null) return;
            me.transform.position = _hold.Value - (cam.transform.position - me.transform.position); cam.transform.rotation = _look;
        }

        /// <summary>-tg-daynighttest shots (file): one sheet of small pictures from the street, toward where the sun sets
        /// (top row) and where it rises (bottom row), at eight minutes of the hour. For looking at, not measured.</summary>
        IEnumerator Shots(MoodController moods)
        {
            var a = Environment.GetCommandLineArgs(); int ai = Array.IndexOf(a, "shots"); string file = ai >= 0 && ai + 1 < a.Length ? a[ai + 1] : null;
            if (file == null) { Say(false, "no file named for the pictures"); yield break; }
            var lib = moods.library; DayCycle.Road(lib.Find("day").sunDir, lib.Find("dusk").sunDir, out Vector3 sets, out _);
            float[] mins = { 20f, 34f, 39.2f, 42f, 43.6f, 47f, 55.5f, 57.6f };
            const int TW = 480, TH = 270;
            DayCycle.TestMinute = mins[0]; DayCycle.On = true; moods.Set("auto");
            yield return Settle(moods);
            var sheet = new Texture2D(TW * mins.Length, TH * 2, TextureFormat.RGB24, false);
            Vector3 eye = Together.Build.PlanDoc.World(13, 30, 1.7f), west = new Vector3(sets.x, 0, sets.z).normalized;
            for (int i = 0; i < mins.Length; i++)
            {
                DayCycle.TestMinute = mins[i];
                for (int row = 0; row < 2; row++)
                {
                    var look = Quaternion.LookRotation(Vector3.Lerp(row == 0 ? west : -west, Vector3.up, 0.2f).normalized);
                    _hold = eye; _look = look;
                    yield return new WaitForSeconds(row == 0 && i == 0 ? 6f : 1.2f);
                    var cam = Camera.main; var was = cam.targetTexture; var rt = new RenderTexture(TW * 2, TH * 2, 24);
                    cam.transform.SetPositionAndRotation(eye, look); cam.targetTexture = rt; cam.Render(); cam.targetTexture = was;
                    RenderTexture.active = rt; var tx = new Texture2D(TW * 2, TH * 2, TextureFormat.RGB24, false); tx.ReadPixels(new Rect(0, 0, TW * 2, TH * 2), 0, 0); tx.Apply(); RenderTexture.active = null;
                    var big = tx.GetPixels(); var small = new Color[TW * TH];
                    for (int y = 0; y < TH; y++) for (int x = 0; x < TW; x++)
                        small[y * TW + x] = (big[(y * 2) * TW * 2 + x * 2] + big[(y * 2) * TW * 2 + x * 2 + 1] + big[(y * 2 + 1) * TW * 2 + x * 2] + big[(y * 2 + 1) * TW * 2 + x * 2 + 1]) * 0.25f;
                    sheet.SetPixels(i * TW, (1 - row) * TH, TW, TH, small);
                    Destroy(rt); Destroy(tx);
                }
                Debug.Log($"[DayNightTest] pictured {mins[i]:0.0} minutes past: {(DayCycle.DawnNow ? "dawn" : moods.Current)}, light {(moods.MoonLit ? "moon" : "sun")} {moods.LightPower:0.00}");
            }
            sheet.Apply();
            System.IO.File.WriteAllBytes(file, sheet.EncodeToPNG());
            Say(true, $"pictures at {string.Join(", ", mins.Select(m => m.ToString("0.0")))} minutes past written to {file}");
            _hold = null; DayCycle.TestMinute = -1f;
        }

        int _bad;
        void Say(bool ok, string s) { if (!ok) _bad++; Debug.Log($"[DayNightTest] {(ok ? "ok" : "WRONG")}: {s}"); }
        static float Dist(Color a, Color b) => Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Max(Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b)));
        IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
        IEnumerator Settle(MoodController m) { yield return new WaitForSeconds(m.fadeSeconds * 2f + 0.6f); }

        IEnumerator Start()
        {
            string role = Role();
            yield return new WaitForSeconds(10f);
            MoodController moods = null;
            for (float t = 0; t < 30f && moods == null; t += 0.5f) { moods = FindFirstObjectByType<MoodController>(); if (moods == null) yield return new WaitForSeconds(0.5f); }
            if (moods == null || moods.library == null) { Say(false, "there is no light to test here"); Debug.Log($"[DayNightTest] done: {_bad} wrong"); yield break; }
            if (role == "shots") yield return Shots(moods);
            else if (role == "host") yield return Host(moods);
            else if (role == "guest") yield return Guest(moods);
            else yield return Alone(moods);
            Debug.Log($"[DayNightTest] {(role == "guest" ? "guest done" : "done")}: {_bad} wrong");
        }

        IEnumerator Alone(MoodController moods)
        {
            var lib = moods.library; var day = lib.Find("day"); var dusk = lib.Find("dusk"); var night = lib.Find("night");

            // ---- the timetable
            float worstSum = 0, worstStep = 0, mDay = 0, mDusk = 0, mNight = 0, mDawn = 0; float pd = 1, pk = 0, pn = 0; bool inRange = true;
            const float step = 0.05f;
            for (float m = 0; m < 60f; m += step)
            {
                DayCycle.Weights(m, out float d, out float k, out float n);
                worstSum = Mathf.Max(worstSum, Mathf.Abs(d + k + n - 1f)); if (d < -1e-4f || k < -1e-4f || n < -1e-4f || d > 1.0001f || k > 1.0001f || n > 1.0001f) inRange = false;
                if (m > 0) worstStep = Mathf.Max(worstStep, Mathf.Max(Mathf.Abs(d - pd), Mathf.Max(Mathf.Abs(k - pk), Mathf.Abs(n - pn))));
                pd = d; pk = k; pn = n;
                string p = DayCycle.Phase(m);
                if (p == "day") mDay += step; else if (p == "night") mNight += step; else if (DayCycle.IsDawn(m)) mDawn += step; else mDusk += step;
            }
            DayCycle.Weights(59.999f, out float ed, out float ek, out float en); DayCycle.Weights(0f, out float sd, out float sk, out float sn);
            Say(inRange && worstSum < 1e-3f && worstStep < 0.06f && Mathf.Abs(ed - sd) < 0.01f && Mathf.Abs(ek - sk) < 0.01f, $"at every minute the looks add up to one (out by {worstSum:0.0000} at most), change by {worstStep * 100:0.0}% at most in three seconds, and the hour joins up with the next");
            Say(mDay > 37.5f && mDay < 41.5f && mDusk > 4f && mDusk < 6.5f && mNight > 9f && mNight < 11.5f && mDawn > 3.5f && mDawn < 6f, $"in an hour: {mDay:0.0} minutes of day, {mDusk:0.0} of dusk, {mNight:0.0} of night, {mDawn:0.0} of dawn");
            string said = DayCycle.Said(20f, out float left);
            Say(said == "day" && Mathf.Abs(left - 19f) < 0.6f && DayCycle.Said(50f, out _) == "night" && DayCycle.Said(57f, out _) == "dawn" && DayCycle.Said(42f, out _) == "dusk", $"at twenty past it is {said} for another {left:0.0} minutes; ten to is night, three minutes to is dawn, eighteen to is dusk");

            // ---- the sun's road
            DayCycle.Road(day.sunDir, dusk.sunDir, out Vector3 sets, out Vector3 peak);
            float top = 0, nearDay = 999, nearDusk = 999, atDay = 0, atDusk = 0, upMinutes = 0; bool upRight = true;
            for (float m = 0; m < 60f; m += 0.02f)
            {
                var s = DayCycle.Sun(m, sets, peak); float el = DayCycle.Elevation(s);
                top = Mathf.Max(top, el); if (el > 0) upMinutes += 0.02f;
                bool should = Mathf.Repeat(m - DayCycle.Sunrise, 60f) < Mathf.Repeat(DayCycle.Sunset - DayCycle.Sunrise, 60f);
                if (Mathf.Abs(el) > 0.5f && (el > 0) != should) upRight = false;
                float a = Vector3.Angle(s, day.sunDir), b = Vector3.Angle(s, dusk.sunDir);
                if (a < nearDay) { nearDay = a; atDay = m; }
                if (b < nearDusk) { nearDusk = b; atDusk = m; }
            }
            Vector3 rise = DayCycle.Sun(DayCycle.Sunrise, sets, peak), set = DayCycle.Sun(DayCycle.Sunset, sets, peak);
            Say(upRight && top > 58f && top < 75f && Mathf.Abs(upMinutes - 45.5f) < 0.3f && Vector3.Angle(rise, set) > 170f && Mathf.Abs(rise.y) < 0.02f && Mathf.Abs(set.y) < 0.02f,
                $"the sun is up for {upMinutes:0.0} minutes, {top:0}° high at its highest, and comes up opposite where it goes down ({Vector3.Angle(rise, set):0}° apart)");
            DayCycle.Weights(atDay, out float wdAtDay, out _, out _); DayCycle.Weights(atDusk, out _, out float wkAtDusk, out _);
            Say(nearDay < 1f && nearDusk < 1f && wdAtDay > 0.98f && wkAtDusk > 0.4f, $"its road passes where the day look always had the sun ({nearDay:0.00}° off, at {atDay:0.0} minutes past, all day then) and where the dusk look had it ({nearDusk:0.00}° off, at {atDusk:0.0} past, {wkAtDusk * 100:0}% dusk then)");
            float moonLow = 99, moonMove = Vector3.Angle(DayCycle.Moon(44f, night.sunDir, sets, peak), DayCycle.Moon(56f, night.sunDir, sets, peak));
            for (float m = 43f; m < 57f; m += 0.1f) moonLow = Mathf.Min(moonLow, DayCycle.Elevation(DayCycle.Moon(m, night.sunDir, sets, peak)));
            Say(moonLow > 15f && moonMove > 8f && moonMove < 20f, $"the moon stays up all night (never below {moonLow:0}°) and drifts {moonMove:0}° across it");

            // ---- a test's own game: the clock is off, the look is day and held
            Say(!DayCycle.On && moods.Held == "day" && moods.Current == "day" && !moods.Cycling && !DayCycle.DawnNow, $"a test's game keeps day and night off: the look is {moods.Current}, held");
            float wall = (float)(DateTime.UtcNow.Minute + DateTime.UtcNow.Second / 60.0);
            Say(Mathf.Abs(Mathf.DeltaAngle(DayCycle.Minute * 6f, wall * 6f)) < 2f, $"the room's clock says {DayCycle.Minute:0.00} minutes past the hour; the wall clock {wall:0.00}");

            // ---- switched on, with the minute set by hand
            var rig = LookRig.Instance; var L = Looks.Now; var sky = lib.sky != null ? lib.sky : RenderSettings.skybox;
            ColorAdjustments grade = null; if (moods.look != null) moods.look.profile.TryGet(out grade);
            DayCycle.TestMinute = 20f; DayCycle.On = true; moods.Set("auto");
            yield return Settle(moods);
            var sun = rig != null ? rig.Sun : RenderSettings.sun;
            Say(moods.Cycling && moods.Held == null && moods.Current == "day" && moods.Wire == "auto", $"switched on at twenty past: the clock turns the day ({moods.Current}, telling a room '{moods.Wire}')");
            Say(sky != null && Dist(sky.GetColor("_Zenith"), day.zenith) < 0.01f && Dist(RenderSettings.ambientLight, Looks.Fill(day.ambient)) < 0.01f && moods.LightPower > 0.99f && !moods.MoonLit,
                $"at twenty past everything is the day look's: the sky {Dist(sky.GetColor("_Zenith"), day.zenith):0.000} off, the fill light {Dist(RenderSettings.ambientLight, Looks.Fill(day.ambient)):0.000} off");
            if (sun != null && L.sun != null)
                Say(Vector3.Angle(-sun.transform.forward, DayCycle.Sun(20f, sets, peak)) < 0.5f && Mathf.Abs(sun.intensity - L.SunIn("day")) < 0.01f, $"the light that casts shadows comes from the sun, {DayCycle.Elevation(DayCycle.Sun(20f, sets, peak)):0}° up, at the day's strength ({sun.intensity:0.00})");

            // ---- a whole hour, twenty looks a minute
            Color pz = default, ph = default, pa = default, psun = default, plamp = default, pwin = default; Vector3 pdisc = default, plight = default; float pe = 0, pint = 0, pstars = 0;
            float jz = 0, jh = 0, ja = 0, je = 0, jint = 0, jstars = 0, jlamp = 0, jlight = 0, lowest = 99, swapGlow = 0, jdisc = 0; int swaps = 0; bool first = true; string phases = ""; string lastPhase = null;
            float flareNoSun = 0; float starsNight = 0, starsDay = 9, winNight = 0, winDay = 9, lampNight = 0, lampDay = 9, intNight = 0, intDusk = 0, dark50 = 0, dark20 = 9, darkDusk = 0;
            bool nightDark = false, dayNotDark = true, duskEvening = false, dawnMorning = false; float noLight = 0;
            var lamp = lib.lampMaterials != null && lib.lampMaterials.Length > 0 ? lib.lampMaterials[0] : null;
            var win = lib.windowMaterials != null && lib.windowMaterials.Length > 0 ? lib.windowMaterials[0] : null;
            for (float m = 20f; m < 80.001f; m += step)
            {
                DayCycle.TestMinute = Mathf.Repeat(m, 60f);
                yield return null; yield return null;
                float mm = Mathf.Repeat(m, 60f);
                Color z = sky.GetColor("_Zenith"), h = sky.GetColor("_Horizon"), a = RenderSettings.ambientLight, sc = sky.GetColor("_SunColor");
                Vector3 disc = ((Vector3)sky.GetVector("_SunDir")).normalized, light = sun != null ? -sun.transform.forward : Vector3.up;
                float e = grade != null ? grade.postExposure.value : 0, inten = sun != null ? sun.intensity : 0, stars = sky.GetFloat("_Stars");
                Color lc = lamp != null ? lamp.GetColor("_EmissionColor") : default, wc = win != null ? win.GetColor("_EmissionColor") : default;
                if (!first)
                {
                    jz = Mathf.Max(jz, Dist(z, pz)); jh = Mathf.Max(jh, Dist(h, ph)); ja = Mathf.Max(ja, Dist(a, pa)); je = Mathf.Max(je, Mathf.Abs(e - pe));
                    jint = Mathf.Max(jint, Mathf.Abs(inten - pint)); jstars = Mathf.Max(jstars, Mathf.Abs(stars - pstars)); jlamp = Mathf.Max(jlamp, Dist(lc, plamp) / Mathf.Max(1f, lc.maxColorComponent));
                    float turn = Vector3.Angle(light, plight);
                    if (Mathf.Min(inten, pint) > 0.02f) jlight = Mathf.Max(jlight, turn);
                    float discTurn = Vector3.Angle(disc, pdisc);
                    if (discTurn > 20f) { swaps++; swapGlow = Mathf.Max(swapGlow, Mathf.Max(sc.maxColorComponent, psun.maxColorComponent)); }
                    else jdisc = Mathf.Max(jdisc, discTurn);
                }
                if (inten > 0.02f) lowest = Mathf.Min(lowest, DayCycle.Elevation(light));
                if (inten < 0.005f) noLight += step;
                if (moods.SunInSky < 0.001f) flareNoSun = Mathf.Max(flareNoSun, Mathf.Max(SunRays.RaysNow, SunRays.FlareNow));
                if (moods.Current != lastPhase) { lastPhase = moods.Current; phases += $"{(phases == "" ? "" : ", ")}{(DayCycle.DawnNow ? "dawn" : lastPhase)} from {mm:0.0}"; }
                if (Mathf.Abs(mm - 50f) < 0.03f) { starsNight = stars; winNight = sky.GetFloat("_WindowLit"); lampNight = lc.maxColorComponent; intNight = inten; nightDark = Wildlife.Dark && moods.MoonLit && moods.Current == "night"; dark50 = Wear.Wearables.Darkness(); }
                if (Mathf.Abs(mm - 20f) < 0.03f) { starsDay = stars; winDay = sky.GetFloat("_WindowLit"); lampDay = lc.maxColorComponent; dayNotDark = !Wildlife.Dark; dark20 = Wear.Wearables.Darkness(); }
                if (Mathf.Abs(mm - 41.5f) < 0.03f) { intDusk = inten; darkDusk = Wear.Wearables.Darkness(); duskEvening = moods.Current == "dusk" && !DayCycle.DawnNow && Flocks.Kinds.Where(k => k.dusk && !k.day).All(k => Flocks.About(k, moods.Current)) && Flocks.Kinds.Any(k => k.dusk && !k.day); }
                if (Mathf.Abs(mm - 57f) < 0.03f) dawnMorning = moods.Current == "dusk" && DayCycle.DawnNow && Flocks.Kinds.Where(k => k.dusk && !k.day).All(k => !Flocks.About(k, moods.Current)) && Flocks.Kinds.Where(k => k.day).All(k => Flocks.About(k, moods.Current));
                pz = z; ph = h; pa = a; psun = sc; pe = e; pint = inten; pstars = stars; plamp = lc; pwin = wc; pdisc = disc; plight = light; first = false;
            }
            Say(jz < 0.04f && jh < 0.05f && ja < 0.04f && je < 0.08f && jstars < 0.08f && jlamp < 0.08f, $"through the whole hour nothing jumps: in three seconds the sky overhead changes by {jz:0.000} at most, the horizon {jh:0.000}, the fill light {ja:0.000}, the exposure {je:0.000}, the stars {jstars:0.000}, the lamps {jlamp * 100:0.0}%");
            Say(jint < 0.09f && jlight < 1.5f && lowest > 2.5f, $"the light that casts shadows changes strength by {jint:0.000} at most in three seconds, turns {jlight:0.00}° at most while it is shining, and never shines from lower than {lowest:0.0}° (there is none at all for {noLight:0.0} minutes, between sun and moon)");
            Say(flareNoSun == 0f, $"with no sun in the sky (the moon, or neither) there are no sun rays and no lens flare ({flareNoSun:0.000})");
            Say(swaps == 2 && swapGlow < 0.03f && jdisc < 1.2f, $"in the sky the sun gives way to the moon and the moon to the sun {swaps} times, each with nothing showing ({swapGlow:0.000} of its light at most), and otherwise moves {jdisc:0.00}° at most in three seconds");
            Say(phases.StartsWith("day from 20.0, dusk from 39.") && phases.Contains(", night from 44.") && phases.Contains(", dawn from 55.") && phases.Contains(", day from 59.") && phases.Split(',').Length == 5, $"what the game goes by: {phases}");
            Say(starsNight > 0.95f && starsDay < 0.02f && winNight > winDay * 2f + 0.05f && lampNight > lampDay && sun != null && Mathf.Abs(intNight - L.SunIn("night")) < 0.02f && intDusk < L.SunIn("dusk"),
                $"at ten to: stars ({starsNight:0.00}; by day {starsDay:0.00}), the far town's windows lit ({winNight:0.00} against {winDay:0.00}), lamps brighter ({lampNight:0.00} against {lampDay:0.00}), moonlight at the night look's strength ({intNight:0.00}); the sun low at 41½ past ({intDusk:0.00})");
            Say(nightDark && dayNotDark && duskEvening && dawnMorning && dark50 > 0.99f && dark20 < 0.01f && darkDusk > 0.2f && darkDusk < 0.8f, $"animals: dark at ten to ({nightDark}), not at twenty past ({dayNotDark}); the evening's gatherings fly at dusk ({duskEvening}) and at dawn only the day's birds ({dawnMorning}); the moon hood's darkness {dark20:0.00} by day, {darkDusk:0.00} at dusk, {dark50:0.00} by night");

            // ---- a look held, and let go
            DayCycle.TestMinute = 20f; yield return Frames(3);
            string heard = null; Action<string> hear = s => heard = s; MoodController.UserChanged += hear;
            moods.Pick("night", true);
            yield return Settle(moods);
            Color held = sky.GetColor("_Zenith");
            DayCycle.TestMinute = 41f; yield return Frames(5);
            Say(heard == "night" && moods.Held == "night" && moods.Current == "night" && !moods.Cycling && Dist(held, night.zenith) < 0.01f && Dist(sky.GetColor("_Zenith"), held) < 1e-4f && moods.Wire == "night", $"the night key holds night ('{heard}' told to the room): the clock goes on to dusk and the sky stays as it is");
            moods.Pick("night", true);
            yield return Settle(moods);
            Say(heard == "auto" && moods.Cycling && moods.Current == "dusk" && Dist(sky.GetColor("_Zenith"), held) > 0.05f, $"the same key again lets it go ('{heard}'): it is {moods.Current}, as the clock has it");
            Together.Console.Run("time eerie");
            yield return Settle(moods);
            bool eerie = moods.Held == "eerie" && moods.Current == "eerie" && heard == "eerie";
            Together.Console.Run("time auto");
            yield return Settle(moods);
            Together.Console.Run("time");
            Say(eerie && moods.Cycling && heard == "auto" && Together.Console.LastLine.StartsWith("It is dusk, for another"), $"the console: 'time eerie' holds it ({eerie}), 'time auto' lets go, 'time' says: {Together.Console.LastLine}");
            // (switched off in World settings: whatever it is stays, and a key no longer lets go)
            DayCycle.On = false; moods.Pick(moods.Current);
            yield return Settle(moods);
            bool stays = moods.Held == "dusk" && !moods.Cycling;
            moods.Pick("day", true); yield return Settle(moods);
            moods.Pick("day", true); yield return Settle(moods);
            Say(stays && moods.Held == "day" && moods.Current == "day" && Dist(sky.GetColor("_Zenith"), day.zenith) < 0.01f && !DayCycle.DawnNow, $"switched off, the light stays as it is ({stays}), and the day key twice is just day ({moods.Held})");
            MoodController.UserChanged -= hear;
            DayCycle.TestMinute = -1f;
        }

        // ------------------------------------------------------------------ two games

        IEnumerator Host(MoodController moods)
        {
            var net = NetGame.Instance;
            // before anybody comes: the clock turning, then dusk held
            DayCycle.On = true; moods.Pick("auto");
            yield return Settle(moods);
            moods.Pick("dusk");
            yield return Settle(moods);
            Say(moods.Held == "dusk", $"the host holds dusk before anyone comes ({moods.Wire})");
            for (float t = 0; t < 120f && net.Players.Count() < 2; t += 0.5f) yield return new WaitForSeconds(0.5f);
            yield return new WaitForSeconds(35f);      // (the guest's game takes its time to begin looking)
            moods.Pick("auto");
            yield return Settle(moods);
            Say(moods.Cycling, $"the host lets go: the clock turns the day, {DayCycle.Minute:0.00} minutes past the hour, {moods.Current}");
            Debug.Log($"[DayNightTest] host minute {DayCycle.Minute:0.000} at {DateTime.UtcNow:HH:mm:ss.fff}");
            yield return new WaitForSeconds(10f);
            moods.Pick("night");
            yield return Settle(moods);
            Say(moods.Held == "night", "the host holds night");
            yield return new WaitForSeconds(10f);
        }

        IEnumerator Guest(MoodController moods)
        {
            var net = NetGame.Instance;
            for (float t = 0; t < 60f && !net.InRoom; t += 0.5f) yield return new WaitForSeconds(0.5f);
            for (float t = 0; t < 20f && moods.Held != "dusk"; t += 0.25f) yield return new WaitForSeconds(0.25f);
            Say(net.InRoom && moods.Held == "dusk" && moods.Current == "dusk" && !moods.keysEnabled, $"a guest who joins while dusk is held has dusk ({moods.Wire}), and no keys for it");
            for (float t = 0; t < 40f && !moods.Cycling; t += 0.25f) yield return new WaitForSeconds(0.25f);
            yield return new WaitForSeconds(1f);
            float wall = (float)(DateTime.UtcNow.Minute + DateTime.UtcNow.Second / 60.0 + DateTime.UtcNow.Millisecond / 60000.0);
            Say(moods.Cycling && moods.Current == DayCycle.Phase(DayCycle.Minute) && Mathf.Abs(Mathf.DeltaAngle(DayCycle.Minute * 6f, wall * 6f)) < 0.6f, $"the host let go and the guest's day turns too: {DayCycle.Minute:0.00} minutes past by the room's clock (the host's computer says {wall:0.00}), {moods.Current}");
            Debug.Log($"[DayNightTest] guest minute {DayCycle.Minute:0.000} at {DateTime.UtcNow:HH:mm:ss.fff}");
            for (float t = 0; t < 40f && moods.Held != "night"; t += 0.25f) yield return new WaitForSeconds(0.25f);
            yield return new WaitForSeconds(3f);
            Say(moods.Held == "night" && moods.Current == "night" && !moods.Cycling, $"the host holds night and the guest has night ({moods.Wire})");
        }
    }
}
