using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Together.UI
{
    /// <summary>-tg-updatetest first|after (address) (game folder) (served folder): the updater, against a release that a
    /// small server on this computer pretends to have, and a made-up "game folder" in a temp folder that it updates (the
    /// real game is never touched, nothing is asked of GitHub, nothing is kept). First: which version this is; GitHub's
    /// answer read for each kind of computer; what counts as newer; a release whose file would land outside its folder
    /// is refused; a download whose checksum is wrong is thrown away; a server that won't send the rest of a file is
    /// coped with; the offer on the start menu, skipping, the page's rows at each step; pausing (the file stops
    /// growing), what a closed game left being picked up again, carrying on from where it stopped (asked for by its
    /// byte), checked, unpacked the same as what was served; then Restart now, which closes this game. The script
    /// test_update.sh looks at the folder afterwards. After (a second game): the update that went in is known, and
    /// the updater's folder is cleared away.</summary>
    public class UpdateTest : MonoBehaviour
    {
        static string[] A()
        {
            var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-tg-updatetest");
            return i >= 0 && i + 4 < a.Length ? new[] { a[i + 1], a[i + 2], a[i + 3], a[i + 4] } : null;
        }
        public static bool Asked() => A() != null;

        int _bad;
        void Say(bool ok, string s) { if (!ok) _bad++; Debug.Log($"[UpdateTest] {(ok ? "ok" : "WRONG")}: {s}"); }

        const string Sample = @"{""url"":""https://api.github.com/repos/o/r/releases/1"",""html_url"":""https://github.com/o/r/releases/tag/v2026.12.25"",""id"":1,""author"":{""login"":""someone"",""id"":2},
""tag_name"":""v2026.12.25"",""name"":""Skate park"",""draft"":false,""prerelease"":false,""published_at"":""2026-12-25T10:00:00Z"",
""assets"":[{""name"":""Together-Linux-v2026.12.25.tar.gz"",""uploader"":{""login"":""bot""},""size"":928330350,""digest"":""sha256:AA11"",""browser_download_url"":""https://x/l.tar.gz""},
{""name"":""Together-Mac-AppleChip-v2026.12.25.zip"",""size"":674896653,""digest"":""sha256:bb22"",""browser_download_url"":""https://x/a.zip""},
{""name"":""Together-Mac-Intel-v2026.12.25.zip"",""size"":684632901,""digest"":null,""browser_download_url"":""https://x/i.zip""},
{""name"":""Together-Windows-v2026.12.25.zip"",""size"":900434870,""digest"":""sha256:cc33"",""browser_download_url"":""https://x/w.zip""}],
""body"":""**Full Changelog**: https://github.com/o/r/compare/a...b""}";

        static DateTime Utc(int y, int m, int d) => new DateTime(y, m, d, 12, 0, 0, DateTimeKind.Utc);
        static string Rows(string page) => string.Join(" | ", MainMenu.Instance.RowsOf(page));

        IEnumerator Until(Func<bool> done, float seconds)
        {
            for (float t = 0; t < seconds && !done(); t += Time.unscaledDeltaTime) yield return null;
        }

        IEnumerator Start()
        {
            var a = A(); string phase = a[0], url = a[1].TrimEnd('/'), dir = a[2], served = a[3];
            yield return new WaitForSeconds(4f);
            var u = Updater.Instance;
            if (u == null) { Say(false, "there is no updater"); Debug.Log($"[UpdateTest] {phase} done: {_bad} wrong"); yield break; }
            if (phase == "after") yield return After(u, dir);
            else if (phase == "live") yield return Live(u, dir);
            else yield return First(u, url, dir, served);
        }

        IEnumerator First(Updater u, string url, string dir, string served)
        {
            // ---- which version this is (the test copy was built on this computer: no tag, built lately)
            string mine = Updater.MineWords();
            Say(Updater.MyTag == "" && Updater.MyBuilt != default && (DateTime.UtcNow - Updater.MyBuilt).TotalDays < 3 && (DateTime.UtcNow - Updater.MyBuilt).TotalMinutes > -5,
                $"this game knows what it is: '{mine}' (tag '{Updater.MyTag}', built {Updater.MyBuilt:u})");
            Say(u.step == Updater.Step.None && !u.looking && u.lookedAt == default, "a test's game has asked nobody anything by itself");

            // ---- GitHub's answer, read for each kind of computer
            var w = Updater.Read(Sample, "windows"); var l = Updater.Read(Sample, "linux"); var ma = Updater.Read(Sample, "mac-apple"); var mi = Updater.Read(Sample, "mac-intel");
            Say(w != null && w.tag == "v2026.12.25" && w.name == "Skate park" && w.file == "Together-Windows-v2026.12.25.zip" && w.size == 900434870 && w.sha256 == "cc33" && w.url == "https://x/w.zip" && w.page.EndsWith("/v2026.12.25"),
                $"Windows: {w?.file}, {w?.size} bytes, checksum {w?.sha256}");
            Say(l != null && l.file.EndsWith(".tar.gz") && l.sha256 == "aa11" && ma != null && ma.file.Contains("AppleChip") && mi != null && mi.file.Contains("Intel") && mi.sha256 == "",
                $"Linux: {l?.file}; Mac: {ma?.file} and {mi?.file} (one with no checksum given: '{mi?.sha256}')");
            var none = Updater.Read(Sample.Replace("Together-Windows", "Together-Other"), "windows");
            Say(none != null && none.file == "" && Updater.Read("{\"message\":\"Not Found\"}", "windows") == null && Updater.Read("<html>", "windows") == null,
                "a release with nothing for this computer is known as that; an answer that is no release is nothing");

            // ---- what is newer
            Updater.Pretend("v2026.12.25", Utc(2026, 12, 25)); bool same = Updater.Newer(w);
            Updater.Pretend("v2026.12.18", Utc(2026, 12, 18)); bool later = Updater.Newer(w);
            Updater.Pretend("", Utc(2026, 12, 26)); bool homeAfter = Updater.Newer(w);
            Updater.Pretend("", Utc(2026, 12, 20)); bool homeBefore = Updater.Newer(w);
            Say(!same && later && !homeAfter && homeBefore, $"newer: the same version {same}, the one before it {later}, a build made here after it came out {homeAfter}, one made here before {homeBefore}");
            string words = "43% · 390 MB of 900 MB · 2 min left";
            Say(Updater.Big(900434870) == "900 MB" && Updater.Big(1500000000) == "1.5 GB" && Units.Text(words) == words, $"sizes are written '{Updater.Big(900434870)}' and '{Updater.Big(1500000000)}', and measurements leave them alone: '{Units.Text(words)}'");

            // ---- everything from here is in the made-up game folder
            Updater.InstallOverride = dir; Updater.KindOverride = "windows"; Updater.RunHidden = true;
            Updater.RunOverride = Path.Combine(Path.GetDirectoryName(served), "run_after.cmd");
            Updater.Pretend("v2026.12.18", Utc(2026, 12, 18));
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(served), "apply.sh"), Updater.UnixScriptText);      // (for test_update.sh to try)
            string work = Updater.Work, fresh = Path.Combine(work, "new"), tree = Path.Combine(served, "tree");

            // ---- a release with a file that would land outside its folder
            string slip = Path.Combine(work, "slip", "x"); string threw = null;
            try { Updater.Unpack(Path.Combine(served, "evil.zip"), slip, "windows", dir, null); } catch (Exception e) { threw = e.Message; }
            Say(threw != null && !File.Exists(Path.Combine(work, "escaped.txt")) && !File.Exists(Path.Combine(work, "slip", "escaped.txt")) && !File.Exists(Path.Combine(dir, "escaped.txt")), $"a release holding '../../escaped.txt' is refused and nothing lands outside: {threw}");
            try { Directory.Delete(Path.Combine(work, "slip"), true); } catch { }

            // ---- a folder that can't be written to
            Updater.InstallOverride = Path.Combine(dir, "Together.exe", "inside");      // (under a file: no folder can be made there)
            string cant = Updater.CantInstall(new Updater.Release { size = 1000 }, out string few);
            Updater.InstallOverride = dir;
            string fine = Updater.CantInstall(new Updater.Release { size = 1000 }, out _), full = Updater.CantInstall(new Updater.Release { size = 4000L * 1000 * 1000 * 1000 }, out string room);
            Say(cant != null && few == "Can't write to the game's folder" && fine == null && full != null && room == "Not enough room on the disk",
                $"a game folder that can't be written to is said so ('{few}'), and so is a disk with no room ('{room}')");

            // ---- a download that isn't what the release says
            Updater.Api = url + "/bad.json";
            yield return u.Look(true);
            Say(u.step == Updater.Step.Found && u.found.tag == "v2099.1.1" && u.lookTrouble == null, $"looked: {u.found?.tag} is out ({u.step}), {Updater.Big(u.found?.size ?? 0)}");
            u.Get();
            yield return Until(() => u.step == Updater.Step.Failed || u.step == Updater.Step.Ready, 60f);
            Say(u.step == Updater.Step.Failed && u.troubleShort == "The download came out wrong" && Directory.GetFiles(work, "*.part").Length == 0 && !Directory.Exists(fresh), $"a download with the wrong checksum: {u.step}, '{u.troubleShort}', thrown away; {u.PageWords()}");
            Say(Rows("update").Contains("IT DIDN'T WORK = The download came out wrong") && Rows("update").Contains("TRY AGAIN") && Rows("update").Contains("GET IT BY HAND"), $"the page then: {Rows("update")}");

            // ---- nobody there
            Updater.Api = "http://127.0.0.1:9/none.json";
            yield return u.Look(true);
            Say(u.lookTrouble == "Couldn't reach GitHub" && u.LookWords() == "Couldn't reach GitHub", $"with nobody answering: '{u.lookTrouble}'");
            Updater.Api = url + "/missing.json";
            yield return u.Look(true);
            Say(u.lookTrouble == "No releases yet", $"with no release there: '{u.lookTrouble}'");

            // ---- a server that sends the whole file again when asked for the rest of it
            Updater.Api = url + "/norange.json";
            yield return u.Look(true);
            Say(u.step == Updater.Step.Found && u.found.tag == "v2099.1.2", $"another release: {u.found?.tag} ({u.step})");
            u.Get();
            yield return Until(() => u.step == Updater.Step.Getting && u.size > 0 && u.have > u.size * 0.3f, 60f);
            u.Pause();
            yield return Until(() => u.step == Updater.Step.Paused, 10f);
            long had = u.have;
            u.Get();
            yield return Until(() => u.step == Updater.Step.Ready || u.step == Updater.Step.Failed, 90f);
            bool whole = Same(tree, fresh, out string diff0);
            Say(u.step == Updater.Step.Ready && had > 0 && u.lastRange == "bytes=" + had + "-" && u.lastCode == 200 && whole, $"paused at {had} bytes, asked for the rest ('{u.lastRange}'), given the whole file again (answer {u.lastCode}), and what was unpacked is right: {u.step} {u.troubleShort} {diff0}");

            // ---- the real one: offered on the start menu, skipped, paused, picked up again, carried on
            var menu = MainMenu.Instance;
            menu.Open(false);
            yield return null; yield return null;
            Updater.Api = url + "/latest.json";
            yield return u.Look(false);
            yield return null; yield return null; yield return null;
            Say(u.step == Updater.Step.Found && u.found.tag == "v2099.1.3" && !Directory.Exists(fresh), $"a newer release still ({u.found?.tag}): the one fetched before is thrown away");
            string rows = Rows("update");
            Say(menu.Page == "update" && rows.Contains("NEW VERSION = v2099.1.3 · The pretend one") && rows.Contains("GET IT = ") && rows.Contains("SKIP THIS VERSION") && rows.Contains("NOT NOW") && rows.Contains("THIS VERSION = v2026.12.18") && rows.Contains("LOOK WHEN THE GAME STARTS = "),
                $"found while the start menu is up, it is offered on its own page ('{menu.Page}'): {rows}");
            u.SkipThis(true); menu.TestShow("main");
            yield return u.Look(false);
            yield return null; yield return null; yield return null;
            Say(menu.Page == "main" && u.IsSkipped && Rows("update").Contains("OFFER IT AGAIN") && Rows("main").Contains("UPDATE = v2099.1.3 is out (skipped)"), $"skipped, it isn't offered again (page '{menu.Page}') and the menu still has it: {Rows("main").Split('|').FirstOrDefault(x => x.Contains("UPDATE"))}");
            u.SkipThis(false);
            menu.TestShow("update");
            u.Get();
            yield return Until(() => u.step == Updater.Step.Getting && u.size > 0 && u.have > u.size * 0.3f, 60f);
            rows = Rows("update");
            Say(u.step == Updater.Step.Getting && rows.Contains("DOWNLOADING v2099.1.3 = ") && rows.Contains("% · ") && rows.Contains("PAUSE") && rows.Contains("GIVE IT UP") && Rows("main").Contains("UPDATE = Downloading "), $"downloading: {rows}");
            u.Pause();
            yield return Until(() => u.step == Updater.Step.Paused, 10f);
            string part = Directory.GetFiles(work, "*.part").FirstOrDefault();
            long len1 = part != null ? new FileInfo(part).Length : -1;
            yield return new WaitForSecondsRealtime(1.5f);
            long len2 = part != null ? new FileInfo(part).Length : -1;
            rows = Rows("update");
            Say(u.step == Updater.Step.Paused && len1 > 0 && len1 == len2 && len1 < u.size && rows.Contains("PAUSED = v2099.1.3 · ") && rows.Contains("CARRY ON"), $"paused: the file stays at {len1} of {u.size} bytes; {rows}");
            // (as a game started afresh finds it)
            u.Blank(); u.Restore();
            Say(u.step == Updater.Step.Paused && u.found != null && u.found.tag == "v2099.1.3" && u.have == len1, $"a game started again finds it: {u.step}, {u.found?.tag}, {u.have} bytes");
            u.Get();
            yield return Until(() => u.step == Updater.Step.Ready || u.step == Updater.Step.Failed, 90f);
            Say(u.step == Updater.Step.Ready && u.lastRange == "bytes=" + len1 + "-" && u.lastCode == 206, $"carried on from byte {len1} ('{u.lastRange}', answer {u.lastCode}): {u.step} {u.troubleShort}");
            bool whole2 = Same(tree, fresh, out string diff);
            Say(whole2 && Directory.GetFiles(work, "*.part").Length == 0 && Updater.Payload() == fresh, $"checked and unpacked, every file as it was served, and the download itself cleared away {diff}");
            rows = Rows("update");
            Say(rows.Contains("READY = v2099.1.3 goes in when you close the game") && rows.Contains("RESTART NOW = Back in a moment") && rows.Contains("DON'T PUT IT IN") && Rows("main").Contains("UPDATE = v2099.1.3 is ready to go in"), $"ready: {rows}");
            u.Blank(); u.Restore();
            Say(u.step == Updater.Step.Ready && u.found != null && u.found.tag == "v2099.1.3", $"a game started again finds it ready: {u.step}");
            menu.Close();

            // ---- nothing of the game's folder has been touched yet
            Say(File.ReadAllText(Path.Combine(dir, "Together.exe")).StartsWith("old") && File.ReadAllText(Path.Combine(dir, "Avatars", "mine.vrm")).StartsWith("mine"), "until the game closes, the game's own files are as they were");
            Debug.Log($"[UpdateTest] first done: {_bad} wrong");
            yield return null;
            u.RestartNow();
        }

        /// <summary>Once, by hand (test_update.sh with LIVE=1): the real question put to GitHub, and a few megabytes of the
        /// real release fetched, paused and carried on, to see that its servers send the rest of a file when asked.
        /// Into the made-up game folder; thrown away after.</summary>
        IEnumerator Live(Updater u, string dir)
        {
            Updater.InstallOverride = dir; Updater.KindOverride = "windows";
            Updater.Pretend("v2000.1.1", Utc(2000, 1, 1));
            yield return u.Look(true);
            var r = u.found;
            Say(u.step == Updater.Step.Found && r != null && r.tag.StartsWith("v") && r.file.StartsWith("Together-Windows") && r.size > 100L * 1000 * 1000 && r.sha256.Length == 64 && r.page.Contains("/releases/tag/"),
                $"GitHub's own answer: {r?.tag} '{r?.name}', {r?.file}, {Updater.Big(r?.size ?? 0)}, checksum {r?.sha256}, out {r?.published}; {u.lookTrouble}");
            if (u.step != Updater.Step.Found) { Debug.Log($"[UpdateTest] live done: {_bad} wrong"); yield break; }
            u.Get();
            yield return Until(() => u.have > 3 * 1000 * 1000 || u.step == Updater.Step.Paused || u.step == Updater.Step.Failed, 90f);
            u.Pause();
            yield return Until(() => u.step == Updater.Step.Paused, 10f);
            long had = u.have; float fast = u.speed;
            Say(u.step == Updater.Step.Paused && had > 3 * 1000 * 1000 && u.troubleShort == null, $"the real download began: {had} bytes at {Updater.Big((long)fast)} a second, then paused ({u.step} {u.troubleShort})");
            u.Get();
            yield return Until(() => u.have > had + 3 * 1000 * 1000 || u.step == Updater.Step.Paused || u.step == Updater.Step.Failed, 90f);
            Say(u.step == Updater.Step.Getting && u.lastRange == "bytes=" + had + "-" && u.have > had, $"carried on from byte {had} ('{u.lastRange}'): now {u.have} bytes ({u.step} {u.troubleShort}); {u.Progress()}");
            u.Pause();
            yield return Until(() => u.step == Updater.Step.Paused, 10f);
            Say(u.lastCode == 206, $"GitHub's servers answered {u.lastCode} to being asked for the rest (206 is 'here is that part')");
            u.Cancel();
            Say(u.step == Updater.Step.Found && Directory.GetFiles(Updater.Work, "*.part").Length == 0, $"given up: what was fetched is thrown away ({u.step})");
            Debug.Log($"[UpdateTest] live done: {_bad} wrong");
        }

        IEnumerator After(Updater u, string dir)
        {
            Updater.InstallOverride = dir; Updater.KindOverride = "windows";
            Updater.Pretend("v2099.1.3", Utc(2099, 1, 3));
            u.Blank(); u.Restore();
            Say(u.justInstalled == "v2099.1.3" && u.step == Updater.Step.None && u.PageWords().Contains("v2099.1.3 went in"), $"the game started after it knows: '{u.PageWords()}'");
            yield return Until(() => !Directory.Exists(Updater.Work) && !Directory.Exists(Updater.Work + "_done"), 20f);
            Say(!Directory.Exists(Updater.Work) && !Directory.Exists(Updater.Work + "_done"), "the updater's folder (the old version's files, the script) is cleared away");
            Say(File.ReadAllText(Path.Combine(dir, "Together.exe")).StartsWith("new") && File.ReadAllText(Path.Combine(dir, "Avatars", "mine.vrm")).StartsWith("mine"), "the new game is there and what wasn't the release's is still there");
            Debug.Log($"[UpdateTest] after done: {_bad} wrong");
        }

        /// <summary>Two folders hold the same files with the same contents.</summary>
        static bool Same(string a, string b, out string why)
        {
            why = "";
            try
            {
                if (!Directory.Exists(a) || !Directory.Exists(b)) { why = "(a folder is missing)"; return false; }
                var fa = Directory.GetFiles(a, "*", SearchOption.AllDirectories).Select(f => f.Substring(a.Length).TrimStart('\\', '/').Replace('\\', '/')).OrderBy(x => x, StringComparer.Ordinal).ToList();
                var fb = Directory.GetFiles(b, "*", SearchOption.AllDirectories).Select(f => f.Substring(b.Length).TrimStart('\\', '/').Replace('\\', '/')).OrderBy(x => x, StringComparer.Ordinal).ToList();
                if (!fa.SequenceEqual(fb)) { why = $"({fa.Count} files served, {fb.Count} unpacked)"; return false; }
                foreach (var f in fa)
                    if (Updater.Sha256(Path.Combine(a, f), null) != Updater.Sha256(Path.Combine(b, f), null)) { why = "(" + f + " differs)"; return false; }
                why = $"({fa.Count} files)";
                return true;
            }
            catch (Exception e) { why = "(" + e.Message + ")"; return false; }
        }
    }
}
