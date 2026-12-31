using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Together.World;
using UnityEngine;

namespace Together.Fireworks
{
    /// <summary>
    /// The whole way a person takes, without a sound and in the test's own folder (-tg-firemidnight 95: midnight is so many seconds off): a picture comes in, the show is changed, undone,
    /// kept, practiced, marked and left to begin by itself; the game is as good as closed and opened again; the mark falls on midnight. Then everything that can come between.
    /// </summary>
    public sealed partial class FireTest
    {
        int _wrong; void Say(bool good, string what) { if (!good) _wrong++; Debug.Log("[Fire] " + (good ? "" : "WRONG: ") + what); }
        static string Num(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);
        static bool Tapped(string name) { var t = FindObjectsByType<Tap>(FindObjectsSortMode.None).FirstOrDefault(x => x.isActiveAndEnabled && x.act != null && !x.Off && x.name == name) ?? FindObjectsByType<Tap>(FindObjectsSortMode.None).FirstOrDefault(x => x.isActiveAndEnabled && x.act != null && !x.Off && x.name.StartsWith(name)); if (t == null) { Debug.Log("[Fire]    there is no button \"" + name + "\""); return false; } t.act(); return true; }
        static IEnumerator Until_(Func<bool> done, float most) { float t = Time.realtimeSinceStartup; while (!done() && Time.realtimeSinceStartup - t < most) yield return null; }
        static WaitForSecondsRealtime Sec(float s) => new WaitForSecondsRealtime(s);

        IEnumerator WholeWay()
        {
            float off = float.TryParse(Arg("-tg-firemidnight"), NumberStyles.Float, CultureInfo.InvariantCulture, out var n) && n >= 30 ? n : 95f; Library.TestFolder = Path.Combine(Application.temporaryCachePath, "firetest_midnight_" + DateTime.Now.Ticks); Library.Fresh(); Display.TestNow = null; DayCycle.TestMinute = -1; StudioRunner.TestAgain();
            var faults = new Dictionary<string, int>(); void Heard(string what, string where, LogType t) { if (t == LogType.Exception || t == LogType.Error && what.Contains("irework")) { var k = what + " | " + (where ?? "").Split('\n').FirstOrDefault(); faults[k] = faults.TryGetValue(k, out var c) ? c + 1 : 1; } } Application.logMessageReceived += Heard;
            yield return Until_(() => !UI.LoadingScreen.Up, 60); if (_hold == null) { var eye = new Vector3(0, 0, -150); eye.y = Mathf.Max(BigLand.At(eye.x, eye.z), -1f) + 1.7f; _hold = eye; _look = Quaternion.LookRotation(new Vector3(-60, 135, -230)); yield return Sec(8); }      // (out in the open: under a roof nothing may be let off)
            const string key = "firetest_box"; var me = Media.Radio.LocalPlayer(); Build.Placed box = null; try { box = Build.HouseLayout.Spawn("fireworks_box", key); if (box != null) box.transform.position = _hold.Value + new Vector3(0, -1.6f, 2.5f); } catch (Exception e) { Debug.LogException(e); }
            yield return null; yield return null; var fb = box != null ? box.GetComponent<FireBox>() : null; if (fb == null) { Say(false, "no box of fireworks came"); Finish(null, key, Heard); yield break; }

            // ---- the studio: a picture comes in as a pasted one does, becomes stars, and lies on the line
            Fireworks.Studio.Open(box); yield return Sec(1); var st = Fireworks.Studio.Shown; if (st == null) { Say(false, "the studio did not open"); Finish(box, key, Heard); yield break; }
            st.TestTake(Heart(new Color32(255, 90, 120, 255)), "Test heart"); yield return Until_(() => !st.Busy && st.TestShow.items.Count == 1, 30); st.TestTake(Heart(new Color32(120, 200, 255, 255)), "Test blue heart"); yield return Until_(() => !st.Busy && st.TestShow.items.Count == 2, 30);
            var show = st.TestShow; string id = show.id; int[] stars = show.items.Select(i => Library.FrameOf(i.frame)?.Stars.Count ?? 0).ToArray(); Say(show.items.Count == 2 && stars.All(c => c > 500), $"two pictures came in as {string.Join(" and ", stars)} stars, the second lit {Num(show.items.Count == 2 ? show.items[1].at - show.items[0].at : -1)} s after the first");
            string no = st.TestSteps(); Say(no == null, no ?? "changes, back and forth, keeping and opening again: all as it was"); yield return null; show = st.TestShow;

            // ---- practice: for me alone, and back
            st.TestPage(1); yield return Sec(0.5f); bool pressed = Tapped("Practice"); yield return null; Say(pressed && Display.Playing != null && Display.Alone && Fireworks.Studio.Shown == null, "Practice " + (Display.Alone ? "began for me alone" : "did not begin")); yield return Sec(1); Display.Halt(false); yield return Sec(1);

            // ---- the mark and the switch, as pressed on the card
            Fireworks.Studio.Open(box); yield return Sec(0.5f); st = Fireworks.Studio.Shown; st.TestPage(1); yield return Sec(0.3f); show = st.TestShow; Say(show.id == id, "the box opens on the show it was in"); IEnumerator Switch(bool on) { Tapped("Midnight"); yield return null; var f = FindObjectsByType<Flip>(FindObjectsSortMode.None).FirstOrDefault(x => x.name == "Start by itself at midnight"); if (f != null) f.Set(on, true); yield return null; }
            yield return Switch(true); Say(StudioRunner.Armed == null, "without a mark it " + (StudioRunner.Armed == null ? "is not set, and the studio says: set the mark first" : "was set all the same")); const float mark = 8f; st.TestCursor(mark); Tapped("Mark at the cursor"); yield return null; DateTime mid = DateTime.Now.AddSeconds(off); StudioRunner.TestMidnight = mid; yield return Switch(true); Tapped("Done"); yield return null;
            Say(StudioRunner.Armed == id && Mathf.Abs(show.midnight - mark) < 0.06f, $"set: {StudioRunner.Waits ?? "nothing waits"}; midnight is taken to be {StudioRunner.Clock(mid)}"); Tapped("Close"); yield return null; yield return null; Say(!me.inputCaptured && Fireworks.Studio.Shown == null, "the studio is closed and the keys are given back");

            // ---- the game closed and opened again, as far as the fireworks know; and somebody drawing in the studio while it waits
            StudioRunner.TestAgain(); Library.Fresh(); Say(StudioRunner.Armed == id && Library.ShowOf(id) != null, "opened again: the show still waits"); yield return Sec(1);
            if (StudioRunner.Until > 82) { Say(Display.Playing == null, "it does not begin before its time"); } Fireworks.Studio.Open(box); yield return Sec(2); Fireworks.Studio.Shut(); float real = DayCycle.Minute; bool first = false; double began = 0; yield return Until_(() => { if (Display.Playing != null && !first) { first = true; began = (mid - DateTime.Now).TotalSeconds; } return Display.Playing != null && Display.Into >= mark; }, off + 30);
            if (Display.Playing == null || Display.Into < mark) Say(false, "midnight came and the show did not"); else { double miss = (DateTime.Now - mid).TotalSeconds - (Display.Into - mark); Say(Math.Abs(miss) < 0.25, $"MIDNIGHT: the mark missed it by {Num(miss)} s; the show was made ready {Num(began)} s before; the hour of the day went from minute {Num(real)} to {Num(DayCycle.Minute)} of 60 (night is about 49.5)"); Say(Display.Playing.id == id && Sky.Count > 0, $"{Sky.Count} bursts in the sky at midnight"); }

            // ---- the same show as a friend's game gets it
            if (Display.Playing != null) { double s0 = Display.Start; int items = Display.Playing.items.Count, had = Display.Pictures.Sum(p => p.Value.Count); int bytes = Display.TestHear(); Say(bytes > 0 && Display.Playing != null && Display.Playing.items.Count == items && Display.Pictures.Sum(p => p.Value.Count) == had && Math.Abs(Display.Start - s0) < 0.001, $"a friend's game gets the same show, begun at the same moment ({bytes / 1024} KB, {had} stars), also in the middle of it"); }
            Display.Halt(false); yield return Sec(3); Say(Display.Playing == null && Sky.Count == 0, $"stopped: {Sky.Count} bursts left after 3 s"); yield return Sec(1); Say(StudioRunner.Armed == null, "after it nothing waits any more");

            // ---- Go right now from the studio, and another one after it, while the first still plays
            StudioRunner.TestMidnight = null; Fireworks.Studio.Open(box); yield return Sec(0.5f); Tapped("Go"); yield return null; Say(Display.Playing != null && !Display.Alone && Fireworks.Studio.Shown == null, $"Go: it begins in {Num(-Display.Into)} s"); yield return Until_(() => Display.Into > 4, 60); Say(Sky.Count > 0, $"{Sky.Count} bursts up 4 s into it");
            var second = Library.ShowOf(id).Copy(); second.name = "Second"; Library.Keep(second); Display.Go(second, fb.Position, fb.Yaw); Say(Display.Playing == second, $"a second show in place of the first: in {Num(-Display.Into)} s"); yield return Until_(() => Display.Into > 4, 60); Say(Sky.Count > 0, $"{Sky.Count} bursts up 4 s into the second"); Display.Halt(false); yield return Sec(3);

            // ---- a show whose mark was taken away, one found in the middle, one that was missed
            IEnumerator Waits(string what, float left, float at, Func<string> then, float wait) { var s = Library.ShowOf(id); s.midnight = at; Library.Keep(s); StudioRunner.TestMidnight = DateTime.Now.AddSeconds(left); StudioRunner.Arm(s, fb.Position, fb.Yaw); yield return Sec(wait); string bad = then(); Say(bad == null, what + (bad != null ? ": " + bad : "")); Display.Halt(false); StudioRunner.Disarm(); yield return Sec(2.5f); }
            yield return Waits("without a mark its beginning falls on midnight", 6, -1, () => Display.Playing == null ? "it did not begin" : Math.Abs((DateTime.Now - StudioRunner.TestMidnight.Value).TotalSeconds - Display.Into) < 0.25 ? null : "off by " + Num((DateTime.Now - StudioRunner.TestMidnight.Value).TotalSeconds - Display.Into) + " s", 8);
            yield return Waits("the game opened 3 s after midnight: the show goes on from there", -3, 5, () => Display.Playing == null ? "it did not begin" : Math.Abs((DateTime.Now - StudioRunner.TestMidnight.Value).TotalSeconds - (Display.Into - 5)) < 0.25 ? null : "at the wrong place, " + Num(Display.Into), 1.5f);
            yield return Waits("the game opened an hour after: nothing begins, and it is said", -3600, 5, () => Display.Playing != null ? "it began" : StudioRunner.Armed != null ? "it still waits" : null, 1.5f);

            // ---- a show with very many pictures, to a friend
            { var s = new Show { name = "Many" }; s.items.Clear(); var rng = new System.Random(5); for (int i = 0; i < 150; i++) { var p = new Stars { at = new Vector2[Stars.Most], color = new Color32[Stars.Most], size = new float[Stars.Most] }; for (int k = 0; k < Stars.Most; k++) { p.at[k] = new Vector2((float)rng.NextDouble() * 2 - 1, (float)rng.NextDouble() * 2 - 1); p.color[k] = new Color32((byte)rng.Next(256), (byte)rng.Next(256), (byte)rng.Next(256), 255); p.size[k] = 1; } var f = new Frame { name = "m" + i }; Library.Keep(f, null, p); s.items.Add(new Item { kind = "picture", frame = f.id, at = 5 + i * 5 }); }
                Display.Go(s, fb.Position, fb.Yaw); var was = Display.Playing; int bytes = Display.TestHear(); Say(Display.Playing != null && Display.Playing != was && Display.Pictures.Count == 150, $"150 pictures of {Stars.Most} stars reach a friend too ({bytes / 1048576f:0.0} MB)"); Display.Halt(false); }
            yield return Sec(1); Application.logMessageReceived -= Heard; Say(faults.Count == 0, $"{faults.Count} faults on the way"); foreach (var f in faults) Debug.Log($"[Fire]    {f.Value} times: {f.Key}"); Finish(box, key, Heard);
        }

        void Finish(Build.Placed box, string key, Application.LogCallback heard)
        {
            Application.logMessageReceived -= heard; Fireworks.Studio.Shut(); if (Display.Playing != null) Display.Halt(false); StudioRunner.Disarm(); StudioRunner.TestMidnight = null; PlayerPrefs.DeleteKey("tg.fireworks.box." + key); PlayerPrefs.Save(); if (box != null) Destroy(box.gameObject);
            Debug.Log($"[Fire] done: {_wrong} wrong"); Application.Quit(_wrong > 0 ? 1 : 0);
        }

        /// <summary>A picture as somebody might paste it: a heart on black.</summary>
        static Sheet Heart(Color32 c)
        {
            const int n = 400; var px = new Color32[n * n]; for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { float u = (x - n / 2f) / (n * 0.36f), v = (y - n * 0.47f) / (n * 0.36f), k = u * u + v * v - 1; px[y * n + x] = k * k * k - u * u * v * v * v < 0 ? c : new Color32(0, 0, 0, 255); } return new Sheet { px = px, w = n, h = n };
        }
    }

    // what the test needs to reach in the studio
    public sealed partial class Studio
    {
        internal static Studio Shown => _open; internal bool Busy => _pending > 0 || _turning.Count > 0; internal Show TestShow => _show;
        internal void TestTake(Sheet s, string name) => Take(s, name);
        internal void TestPage(int i) => Turn(i);
        internal void TestCursor(float t) => Cursor_(t);
        /// <summary>Two changes, both undone, both done again, kept, read again from the folder and opened. What went wrong, or null.</summary>
        internal string TestSteps()
        {
            string J(Show s) => JsonConvert.SerializeObject(s); string a = J(_show); Edit(() => _show.name = "Test night"); Edit(() => _show.items.Add(new Item { kind = "peony", at = 2, seed = 5 })); string b = J(_show); if (a == b) return "a change changed nothing";
            Back(_steps, _ahead); Back(_steps, _ahead); if (J(_show) != a) return "undone twice, it is not as it was"; Back(_ahead, _steps); Back(_ahead, _steps); if (J(_show) != b) return "done again, it is not as it was";
            _dirty = true; Save(); int stars = _show.items.Sum(i => Library.FrameOf(i.frame)?.Stars.Count ?? 0); Library.Fresh(); var r = Library.ShowOf(_show.id); if (r == null) return "it was not kept"; if (J(r) != b) return "kept and read again, it is another"; if (r.items.Sum(i => Library.FrameOf(i.frame)?.Stars.Count ?? 0) != stars) return "its pictures were not kept whole"; Load(r); return J(_show) == b ? null : "opened again, it is another";
        }
    }
}
