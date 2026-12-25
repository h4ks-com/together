using System;
using System.Collections;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Together.Net;
using UnityEngine;
using UnityEngine.Networking;
using Debug = UnityEngine.Debug;

namespace Together.UI
{
    /// <summary>
    /// New versions of the game: looks at the newest release on GitHub when the game starts, offers it, fetches it
    /// (which can be paused, carried on later, and survives the game being closed), checks what came against the
    /// release's own checksum, unpacks it beside the game and puts it in once the game has closed: when you quit, or
    /// at once with a restart. Nothing of the game is touched while it runs: a small script waits for it to close,
    /// moves each old file aside and the new one in, and puts every one back if any step fails. Files that are in the
    /// game's folder and not in the release (your avatars, things you added) are left where they are.
    ///
    /// Which version this is comes from Resources/build_stamp (written when the game is built: the release's tag,
    /// or none for a build made on this computer, and when). A release is newer when its tag is another one and it
    /// came out after this build was made, so a build made at home after the last release is never offered that
    /// release. Tests, a companion's copy of the game and the Editor never look by themselves.
    /// </summary>
    public class Updater : MonoBehaviour
    {
        public enum Step { None, Found, Getting, Paused, Checking, Unpacking, Ready, Failed }

        [Serializable] class GhAsset { public string name; public long size; public string digest; public string browser_download_url; }
        [Serializable] class GhRelease { public string tag_name, name, body, published_at, html_url; public bool draft, prerelease; public GhAsset[] assets; }

        /// <summary>One release, and the one file of it that is for this computer.</summary>
        [Serializable]
        public class Release
        {
            public string tag = "", name = "", notes = "", published = "", page = "", file = "", url = "", sha256 = "";
            public long size;
            /// <summary>Unpacked and whole, waiting to go in (kept between runs of the game).</summary>
            public bool ready;
            public DateTime When => DateTime.TryParse(published, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var d) ? d : default;
        }

        public static Updater Instance { get; private set; }
        /// <summary>Something changed that a page showing all this must be drawn again for.</summary>
        public static event Action Changed;

        // ---- where to look, and (for tests) stand-ins for this computer
        public static string Api = "https://api.github.com/repos/h4ks-com/together/releases/latest";
        public static string ReleasesPage = "https://github.com/h4ks-com/together/releases";
        public static string InstallOverride, RunOverride, KindOverride;
        public static bool RunHidden;
        static readonly bool Testing = Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-autotest") >= 0;
        /// <summary>A real game on a real screen: the only kind that looks by itself and keeps what is chosen.</summary>
        static bool Real => !Testing && !Application.isBatchMode && !Application.isEditor && !NetGame.Headless;

        // ---- which version this is
        public static string MyTag { get; private set; } = "";
        public static DateTime MyBuilt { get; private set; }
        static bool _stampRead;
        static void ReadStamp()
        {
            if (_stampRead) return; _stampRead = true;
            var t = Resources.Load<TextAsset>("build_stamp");
            if (t == null) return;
            foreach (var line in t.text.Split('\n'))
            {
                int i = line.IndexOf('='); if (i < 0) continue;
                string k = line.Substring(0, i).Trim(), v = line.Substring(i + 1).Trim();
                if (k == "tag") MyTag = v;
                else if (k == "built" && DateTime.TryParse(v, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var d)) MyBuilt = d;
            }
        }
        /// <summary>For tests: be another version.</summary>
        public static void Pretend(string tag, DateTime built) { _stampRead = true; MyTag = tag ?? ""; MyBuilt = built; }

        /// <summary>"v2026.12.18", or for a build that is no release, when it was made.</summary>
        public static string MineWords()
        {
            ReadStamp();
            if (MyTag != "") return MyTag;
            return MyBuilt == default ? "Made on this computer" : "Made on this computer, " + Day(MyBuilt);
        }

        // ---- what is chosen (kept on this computer; a test keeps nothing)
        static bool _auto = true; static string _skip = "";
        public static bool LookAtStart
        {
            get => Real ? PlayerPrefs.GetInt("tg.update.auto", 1) == 1 : _auto;
            set { _auto = value; if (Real) { PlayerPrefs.SetInt("tg.update.auto", value ? 1 : 0); PlayerPrefs.Save(); } }
        }
        public static string Skipped
        {
            get => Real ? PlayerPrefs.GetString("tg.update.skip", "") : _skip;
            set { _skip = value ?? ""; if (Real) { PlayerPrefs.SetString("tg.update.skip", _skip); PlayerPrefs.Save(); } }
        }

        // ---- how things stand
        public Step step { get; private set; } = Step.None;
        /// <summary>The newest release there is, once looked for (it may be this very version).</summary>
        public Release found { get; private set; }
        public bool looking { get; private set; }
        public DateTime lookedAt { get; private set; }
        /// <summary>Why the last look found nothing out (null: it went well).</summary>
        public string lookTrouble { get; private set; }
        /// <summary>Why it stopped, in a few words for a row and in full.</summary>
        public string troubleShort { get; private set; }
        public string trouble { get; private set; }
        public long have { get; private set; }
        public long size { get; private set; }
        public float speed { get; private set; }
        volatile float _frac;
        public float frac => _frac;
        /// <summary>The version put in when the game was last closed (said once), or why that didn't work.</summary>
        public string justInstalled { get; private set; }
        public string installTrouble { get; private set; }
        bool _pause, _busy, _applied, _offer;
        /// <summary>For tests: what was asked of the server last (so a test can see a download carried on, not begun again).</summary>
        public string lastRange { get; private set; } = "";
        public long lastCode { get; private set; }

        public bool IsNewer => found != null && Newer(found);
        public bool IsSkipped => found != null && found.tag != "" && Skipped == found.tag;

        // ------------------------------------------------------------------ this computer

        /// <summary>windows, linux, mac-apple or mac-intel.</summary>
        public static string Kind
        {
            get
            {
                if (KindOverride != null) return KindOverride;
                switch (Application.platform)
                {
                    case RuntimePlatform.OSXPlayer: case RuntimePlatform.OSXEditor:
                        return System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture == System.Runtime.InteropServices.Architecture.Arm64 ? "mac-apple" : "mac-intel";
                    case RuntimePlatform.LinuxPlayer: case RuntimePlatform.LinuxEditor: return "linux";
                    default: return "windows";
                }
            }
        }

        /// <summary>The folder the game is in (on a Mac, the folder the app is in).</summary>
        public static string InstallDir
        {
            get
            {
                if (InstallOverride != null) return InstallOverride;
                string up = Path.GetDirectoryName(Application.dataPath);      // (Windows, Linux: beside Together_Data; Mac: Together.app)
                if (Application.platform == RuntimePlatform.OSXPlayer) up = Path.GetDirectoryName(up);
                return up;
            }
        }
        /// <summary>The updater's own folder inside it: the download, the unpacked release, the old files moved aside.</summary>
        public static string Work => Path.Combine(InstallDir, "_update");
        static string Fresh => Path.Combine(Work, "new");
        static string StateFile => Path.Combine(Work, "state.json");
        static string ResultFile => Path.Combine(Work, "result.txt");

        /// <summary>What marks the game in an unpacked release, by computer.</summary>
        static string Marker => Kind == "windows" ? "Together.exe" : Kind == "linux" ? "Together.x86_64" : "Together.app";

        /// <summary>Which of a release's files is this computer's.</summary>
        public static bool Mine(string fileName, string kind)
        {
            string n = (fileName ?? "").ToLowerInvariant();
            switch (kind)
            {
                case "windows": return n.StartsWith("together-windows") && n.EndsWith(".zip");
                case "linux": return n.StartsWith("together-linux") && n.EndsWith(".tar.gz");
                case "mac-apple": return n.StartsWith("together-mac-applechip") && n.EndsWith(".zip");
                case "mac-intel": return n.StartsWith("together-mac-intel") && n.EndsWith(".zip");
            }
            return false;
        }

        /// <summary>GitHub's answer about a release, read for one kind of computer (null: not a release at all).</summary>
        public static Release Read(string json, string kind)
        {
            GhRelease g;
            try { g = JsonUtility.FromJson<GhRelease>(json); } catch { return null; }
            if (g == null || string.IsNullOrEmpty(g.tag_name)) return null;
            var r = new Release { tag = g.tag_name, name = g.name ?? "", notes = g.body ?? "", published = g.published_at ?? "", page = g.html_url ?? "" };
            var a = (g.assets ?? new GhAsset[0]).FirstOrDefault(x => Mine(x.name, kind));
            if (a != null)
            {
                r.file = Path.GetFileName(a.name); r.url = a.browser_download_url ?? ""; r.size = a.size;
                r.sha256 = (a.digest ?? "").StartsWith("sha256:", StringComparison.OrdinalIgnoreCase) ? a.digest.Substring(7).Trim().ToLowerInvariant() : "";
            }
            return r;
        }

        /// <summary>Another version than this one, and out since this one was built.</summary>
        public static bool Newer(Release r)
        {
            ReadStamp();
            if (r == null || r.tag == "" || r.tag == MyTag) return false;
            return MyBuilt == default || r.When == default || r.When > MyBuilt;
        }

        // ------------------------------------------------------------------ words

        static string Day(DateTime utc) => utc.ToLocalTime().ToString("MMM d", CultureInfo.InvariantCulture);
        public static string Big(long bytes) => bytes >= 1000L * 1000 * 1000 ? (bytes / 1e9).ToString("0.0", CultureInfo.InvariantCulture) + " GB" : Math.Max(1, (long)Math.Round(bytes / 1e6)) + " MB";
        static string Left(long bytes, float perSecond)
        {
            if (perSecond < 1000) return "";
            float s = bytes / perSecond;
            return s < 50 ? " · under a minute left" : s < 5400 ? " · " + Mathf.CeilToInt(s / 60f) + " min left" : " · " + (s / 3600f).ToString("0.0", CultureInfo.InvariantCulture) + " hours left";
        }
        public string Progress()
        {
            int pc = size > 0 ? (int)(have * 100 / size) : 0;
            string s = size > 0 ? $"{pc}% · {Big(have)} of {Big(size)}" : Big(have);
            return step == Step.Getting && size > have ? s + Left(size - have, speed) : s;
        }

        /// <summary>One line for the menu's UPDATE row.</summary>
        public string Summary()
        {
            switch (step)
            {
                case Step.Found: return IsSkipped ? found.tag + " is out (skipped)" : found.tag + " is out";
                case Step.Getting: return "Downloading " + (size > 0 ? (int)(have * 100 / size) + "%" : "");
                case Step.Paused: return troubleShort ?? "Paused at " + (size > 0 ? (int)(have * 100 / size) + "%" : Big(have));
                case Step.Checking: return "Checking the download";
                case Step.Unpacking: return "Unpacking " + (int)(_frac * 100) + "%";
                case Step.Ready: return found.tag + " is ready to go in";
                case Step.Failed: return troubleShort ?? "It didn't work";
            }
            if (looking) return "Looking…";
            if (installTrouble != null) return "The last one didn't go in";
            if (lookTrouble != null) return "";
            if (lookedAt != default) return "Up to date";
            return MineWords();
        }

        /// <summary>The line under the Update page: what went wrong in full, or what happens next.</summary>
        public string PageWords()
        {
            if (trouble != null && (step == Step.Failed || step == Step.Paused || step == Step.Ready)) return trouble;
            switch (step)
            {
                case Step.Found: return "It is fetched while you play and goes in when you close the game. Your house, your avatars and everything you saved stay as they are.";
                case Step.Getting: return "Keep playing if you like. Pausing keeps what was fetched, and so does closing the game: it carries on from where it stopped.";
                case Step.Paused: return "What was fetched is kept. Carry on whenever you like, now or the next time you play.";
                case Step.Checking: case Step.Unpacking: return "Checking that what came is what the release says it is, then unpacking it beside the game.";
                case Step.Ready: return "Close the game and it goes in, which takes a few seconds. Restart now does both at once.";
            }
            if (justInstalled != null) return $"{justInstalled} went in when the game was last closed.";
            if (installTrouble != null) return $"The last update could not be put in ({installTrouble}). Everything was put back as it was.";
            return "The game asks GitHub for the newest release when it starts. Nothing about you or this computer is sent.";
        }

        /// <summary>What the last look found, for the row that looks again.</summary>
        public string LookWords()
        {
            if (looking) return "Looking…";
            if (lookTrouble != null) return lookTrouble;
            if (lookedAt == default) return "";
            if (found != null && !IsNewer && found.tag != MyTag && MyTag == "") return "Newer than " + found.tag + " already";
            return "Up to date";
        }

        // ------------------------------------------------------------------ starting

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (NetGame.Headless || Instance != null) return;
            var go = new GameObject("Updater");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<Updater>();
        }

        void Start()
        {
            ReadStamp();
            if (!Real) return;
            Restore();
            if (LookAtStart && Application.internetReachability != NetworkReachability.NotReachable) StartCoroutine(Look(false));
        }

        /// <summary>What an earlier run of the game left: an update that went in (or didn't) when it closed, a download
        /// half fetched, a release unpacked and waiting.</summary>
        public void Restore()
        {
            try
            {
                // (an earlier clearing-up that the game was closed in the middle of)
                string stale = Work + "_done";
                if (Directory.Exists(stale)) Task.Run(() => { try { Directory.Delete(stale, true); } catch { } });
                if (!Directory.Exists(Work)) return;
                if (File.Exists(ResultFile))
                {
                    var lines = File.ReadAllText(ResultFile).Replace("\r", "").Split('\n');
                    string tag = lines.Length > 1 ? lines[1] : "";
                    if (lines[0] == "ok")
                    {
                        justInstalled = tag;
                        Debug.Log($"[Update] {tag} went in when the game was closed");
                        // the old version's files and everything else of the updater's are done with
                        // (moved out of the way under another name first, so a new download can begin at once)
                        string work = Work, gone = Work + "_done", keep = Path.Combine(Application.persistentDataPath, "update_log.txt");
                        try { if (Real && File.Exists(Path.Combine(work, "log.txt"))) File.Copy(Path.Combine(work, "log.txt"), keep, true); } catch { }
                        try { if (!Directory.Exists(gone)) Directory.Move(work, gone); } catch { gone = work; }
                        Task.Run(() => { try { Directory.Delete(gone, true); } catch (Exception e) { Debug.Log("[Update] the updater's folder is still there: " + e.Message); } });
                        if (Real) Toasts.Tell("sparkle", "Updated", $"This is {tag} now.", "update", 8f);
                        return;
                    }
                    installTrouble = lines.Length > 2 && lines[2] != "" ? lines[2] : "a file could not be moved";
                    Debug.Log($"[Update] {tag} did not go in: {installTrouble}");
                    File.Delete(ResultFile);
                }
                var kept = Kept();
                if (kept == null) return;
                found = kept; size = kept.size;
                string part = Path.Combine(Work, kept.file + ".part");
                if (kept.ready && Payload() != null) step = Step.Ready;
                else if (File.Exists(part)) { have = new FileInfo(part).Length; step = Step.Paused; }
                if (installTrouble != null && step == Step.Ready) { troubleShort = "It didn't go in"; trouble = "The update could not be put in when the game closed (" + installTrouble + "). Everything was put back as it was. It will be tried again the next time you close the game."; }
                Tell();
            }
            catch (Exception e) { Debug.Log("[Update] could not read what was left from before: " + e.Message); }
        }

        /// <summary>For tests: as a game just started knows it (then Restore reads what the last run left).</summary>
        public void Blank() { step = Step.None; found = null; have = 0; size = 0; trouble = troubleShort = null; justInstalled = installTrouble = null; }

        static Release Kept()
        {
            try { return File.Exists(StateFile) ? JsonUtility.FromJson<Release>(File.ReadAllText(StateFile)) : null; } catch { return null; }
        }
        static void Keep(Release r) { Directory.CreateDirectory(Work); File.WriteAllText(StateFile, JsonUtility.ToJson(r)); }

        void Tell() { try { Changed?.Invoke(); } catch (Exception e) { Debug.LogException(e); } }

        /// <summary>The start menu asks once whether there is something to offer (a newer version that wasn't skipped).</summary>
        public bool TakeOffer()
        {
            if (!_offer) return false;
            _offer = false; return true;
        }

        // ------------------------------------------------------------------ looking

        public void LookNow() { if (!looking && !_busy) StartCoroutine(Look(true)); }

        public IEnumerator Look(bool asked)
        {
            if (looking) yield break;
            looking = true; lookTrouble = null; Tell();
            string body = null; long code = 0; string err = null;
            using (var rq = UnityWebRequest.Get(Api))
            {
                rq.timeout = 20; rq.SetRequestHeader("Accept", "application/vnd.github+json");
                yield return rq.SendWebRequest();
                code = rq.responseCode;
                if (rq.result == UnityWebRequest.Result.Success) body = rq.downloadHandler.text; else err = rq.error;
            }
            looking = false; lookedAt = DateTime.UtcNow;
            var r = body != null ? Read(body, Kind) : null;
            if (r == null)
            {
                lookTrouble = code == 403 || code == 429 ? "GitHub says try again later" : code == 404 ? "No releases yet" : body != null ? "GitHub's answer made no sense" : "Couldn't reach GitHub";
                Debug.Log($"[Update] looked and learned nothing: {lookTrouble} ({code} {err})");
                Tell(); yield break;
            }
            Debug.Log($"[Update] the newest release is {r.tag} ({r.published}); this is {MineWords()}; newer: {Newer(r)}; its file for this computer: {(r.file == "" ? "none" : r.file + ", " + Big(r.size))}");
            bool same = found != null && found.tag == r.tag && found.file == r.file && found.sha256 == r.sha256;
            if (same && (step == Step.Paused || step == Step.Ready || step == Step.Getting || step == Step.Checking || step == Step.Unpacking)) { Tell(); yield break; }
            if (_busy) { Tell(); yield break; }      // (something is on its way in; what is newer still can wait for the next look)
            if (!same && (step == Step.Paused || step == Step.Ready)) Forget();      // (what was fetched is an older release now)
            found = r; trouble = troubleShort = null;
            if (!Newer(r)) step = Step.None;
            else if (r.file == "")
            {
                step = Step.Failed; troubleShort = "Nothing for this computer yet";
                trouble = $"{r.tag} is out, but it has no version for this kind of computer yet. Look again later, or see the release's page.";
            }
            else
            {
                step = Step.Found; size = r.size; have = 0;
                if (!asked && !IsSkipped)
                {
                    var menu = MainMenu.Instance;
                    if (menu != null && menu.AtStart) _offer = true;
                    else Toasts.Show(new Toasts.Toast { icon = "sparkle", title = "A new version is out", body = $"{r.tag}. The menu has it under Update.", group = "update", seconds = 9f, open = () => MainMenu.Instance?.OpenUpdate(), openWords = "Show me" });
                }
            }
            Tell();
        }

        public void SkipThis(bool skip) { if (found != null) Skipped = skip ? found.tag : ""; Tell(); }

        // ------------------------------------------------------------------ fetching

        /// <summary>Why this computer can't take an update by itself, or null.</summary>
        public static string CantInstall(Release r, out string few)
        {
            few = null;
            string dir = InstallDir;
            if (Application.isEditor && InstallOverride == null) { few = "Not from the Editor"; return "A game run from the Unity Editor has nothing to update."; }
            if (dir.Contains("/AppTranslocation/")) { few = "Move the app first"; return "macOS is running the game from a locked copy of itself. Move Together into Applications (or any other folder), open it from there, and updating will work."; }
            try
            {
                Directory.CreateDirectory(Work);
                string probe = Path.Combine(Work, "probe.tmp");
                File.WriteAllText(probe, "x"); File.Delete(probe);
            }
            catch (Exception)
            {
                few = "Can't write to the game's folder";
                return $"The game's folder can't be written to ({dir}). Move the game somewhere of your own, like Documents, or get the new version by hand from the release's page.";
            }
            try
            {
                long need = r.size * 4 + 200L * 1000 * 1000;      // (the download, the same unpacked at about twice the size, and room to breathe)
                var drive = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(dir)));
                if (drive.AvailableFreeSpace < need) { few = "Not enough room on the disk"; return $"There isn't room on the disk for it: {Big(need)} is needed and {Big(drive.AvailableFreeSpace)} is free."; }
            }
            catch { }
            return null;
        }

        /// <summary>Fetch the release found (or carry on with it), check it, unpack it.</summary>
        public void Get()
        {
            if (_busy || found == null || found.file == "") return;
            if (step != Step.Found && step != Step.Paused && step != Step.Failed) return;
            StartCoroutine(Getting());
        }
        public void Pause() { if (step == Step.Getting) _pause = true; }

        /// <summary>Stop, and throw away what was fetched (the updater's own files, nothing of the game's).</summary>
        public void Cancel()
        {
            if (step == Step.Getting) { _pause = true; _cancel = true; return; }
            if (_busy) return;
            Forget();
            step = found != null && Newer(found) && found.file != "" ? Step.Found : Step.None; have = 0; trouble = troubleShort = null;
            Tell();
        }
        bool _cancel;

        /// <summary>The download and the unpacked release are thrown away (they are the updater's own).</summary>
        void Forget()
        {
            try
            {
                if (!Directory.Exists(Work)) return;
                foreach (var f in Directory.GetFiles(Work, "*.part")) File.Delete(f);
                if (File.Exists(StateFile)) File.Delete(StateFile);
                if (Directory.Exists(Fresh)) Directory.Delete(Fresh, true);
            }
            catch (Exception e) { Debug.Log("[Update] could not clear the updater's folder: " + e.Message); }
        }

        void Fail(string few, string full, Step to = Step.Failed)
        {
            step = to; troubleShort = few; trouble = full; _busy = false;
            Debug.Log($"[Update] stopped: {full}");
            Tell();
        }

        /// <summary>Writes what arrives onto the end of a file. Asked for the rest of a file and given the whole of it
        /// from the start (a server that doesn't do parts), it starts the file again and loses nothing.</summary>
        class ToFile : DownloadHandlerScript
        {
            public UnityWebRequest rq; public string refused; public long got;
            readonly string _path; FileStream _f; long _had; bool _first = true;
            public long Total => _had + got;
            public ToFile(string path, long had) : base(new byte[1 << 18]) { _path = path; _had = had; }
            protected override bool ReceiveData(byte[] data, int n)
            {
                if (data == null || n <= 0) return true;
                if (_first)
                {
                    _first = false;
                    long code = rq != null ? rq.responseCode : 0;
                    if (code == 200) _had = 0;
                    else if (code == 206)
                    {
                        // "bytes 1000-1999/2000": it must start where the file on disk ends
                        string cr = rq.GetResponseHeader("Content-Range") ?? "";
                        int sp = cr.IndexOf(' '), dash = cr.IndexOf('-');
                        if (sp >= 0 && dash > sp && long.TryParse(cr.Substring(sp + 1, dash - sp - 1), out long from) && from != _had) { refused = "the server sent another part of the file than was asked for"; return false; }
                    }
                    else { refused = "the server answered " + code; return false; }
                    _f = new FileStream(_path, _had > 0 ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.Read, 1 << 16);
                }
                _f.Write(data, 0, n); got += n;
                return true;
            }
            protected override void CompleteContent() => Close();
            public void Close() { try { _f?.Dispose(); } catch { } _f = null; }
        }

        IEnumerator Getting()
        {
            var r = found; _busy = true; _pause = _cancel = false; trouble = troubleShort = null; installTrouble = null;
            string why = CantInstall(r, out string few);
            if (why != null) { Fail(few, why); yield break; }
            string part = Path.Combine(Work, r.file + ".part");
            // what is half fetched belongs to one file of one release: anything else is begun again
            var kept = Kept();
            if (kept == null || kept.tag != r.tag || kept.file != r.file || kept.size != r.size || kept.sha256 != r.sha256) Forget();
            r.ready = false; Keep(r);
            size = r.size;
            int tries = 0;
            while (true)
            {
                have = File.Exists(part) ? new FileInfo(part).Length : 0;
                if (r.size > 0 && have > r.size) { File.Delete(part); have = 0; }
                if (r.size > 0 && have == r.size) break;
                step = Step.Getting; Tell();
                var to = new ToFile(part, have);
                bool done = false, lasting = false; string err = null;
                using (var rq = new UnityWebRequest(r.url, "GET", to, null))
                {
                    to.rq = rq; lastRange = have > 0 ? "bytes=" + have + "-" : "";
                    if (have > 0) rq.SetRequestHeader("Range", lastRange);
                    rq.SendWebRequest();
                    float t0 = Time.realtimeSinceStartup; long b0 = have; speed = 0;
                    while (!rq.isDone)
                    {
                        have = to.Total;
                        float dt = Time.realtimeSinceStartup - t0;
                        if (dt >= 0.5f) { float now = (have - b0) / dt; speed = speed <= 0 ? now : Mathf.Lerp(speed, now, 0.4f); t0 = Time.realtimeSinceStartup; b0 = have; }
                        if (_pause) { rq.Abort(); break; }
                        yield return null;
                    }
                    to.Close(); have = File.Exists(part) ? new FileInfo(part).Length : 0; lastCode = rq.responseCode;
                    done = !_pause && rq.result == UnityWebRequest.Result.Success && to.refused == null;
                    err = to.refused ?? rq.error;
                    lasting = to.refused != null || rq.responseCode == 404 || rq.responseCode == 403 || rq.responseCode == 410;
                }
                if (_cancel)
                {
                    _busy = false; _cancel = _pause = false; Forget(); have = 0;
                    step = Step.Found; Debug.Log("[Update] the download was given up and thrown away"); Tell(); yield break;
                }
                if (_pause) { _pause = false; _busy = false; step = Step.Paused; Debug.Log($"[Update] paused at {Progress()}"); Tell(); yield break; }
                if (done && (r.size <= 0 || have == r.size)) break;
                if (done && have < r.size) { err = "it ended early"; }
                tries = to.got > 0 ? 0 : tries + 1;
                if (lasting || tries >= 5)
                {
                    Fail("The download stopped", $"The download stopped ({err}). What was fetched is kept: carry on when the connection is back.", Step.Paused);
                    yield break;
                }
                Debug.Log($"[Update] the download broke off at {Progress()} ({err}); trying again");
                for (float w = 0; w < 1.5f * (tries + 1) && !_pause; w += Time.unscaledDeltaTime) yield return null;
            }

            // ---- is it what the release says it is
            step = Step.Checking; _frac = 0; Tell();
            var sum = Task.Run(() => Sha256(part, p => _frac = p));
            while (!sum.IsCompleted) yield return null;
            if (sum.IsFaulted) { Fail("The download can't be read", "The download can't be read back from the disk (" + sum.Exception.GetBaseException().Message + ")."); yield break; }
            if (r.sha256 != "" && !string.Equals(sum.Result, r.sha256, StringComparison.OrdinalIgnoreCase))
            {
                Debug.Log($"[Update] the download's checksum is {sum.Result}, the release says {r.sha256}");
                Forget(); have = 0;
                Fail("The download came out wrong", "What was fetched isn't what the release says it should be (its checksum is different), so it was thrown away. Try again.");
                yield break;
            }

            // ---- unpack it beside the game
            step = Step.Unpacking; _frac = 0; Tell();
            string fresh = Fresh, kind = Kind, install = InstallDir;
            var un = Task.Run(() => Unpack(part, fresh, kind, install, p => _frac = p));
            while (!un.IsCompleted) yield return null;
            if (un.IsFaulted)
            {
                string m = un.Exception.GetBaseException().Message;
                try { if (Directory.Exists(fresh)) Directory.Delete(fresh, true); } catch { }
                Fail("It couldn't be unpacked", "The download couldn't be unpacked (" + m + ").");
                yield break;
            }
            if (Payload() == null)
            {
                Forget(); have = 0;
                Fail("Not the game for this computer", "That release doesn't hold the game for this kind of computer.");
                yield break;
            }
            r.ready = true; Keep(r);
            try { File.Delete(part); } catch { }      // (the download itself isn't needed again)
            _busy = false; step = Step.Ready;
            Debug.Log($"[Update] {r.tag} is unpacked and ready to go in");
            Toasts.Tell("sparkle", "The update is ready", $"{r.tag} goes in when you close the game. To have it now: the menu, Update, Restart now.", "update", 9f);
            Tell();
        }

        public static string Sha256(string path, Action<float> prog)
        {
            using (var sha = SHA256.Create())
            using (var f = File.OpenRead(path))
            {
                var buf = new byte[1 << 20]; long all = Math.Max(1, f.Length), done = 0; int n;
                while ((n = f.Read(buf, 0, buf.Length)) > 0) { sha.TransformBlock(buf, 0, n, null, 0); done += n; prog?.Invoke(done / (float)all); }
                sha.TransformFinalBlock(buf, 0, 0);
                return string.Concat(sha.Hash.Select(b => b.ToString("x2")));
            }
        }

        /// <summary>A release's file unpacked into a folder of the updater's own. A Windows release is a zip read here
        /// (no file of it may land outside that folder); a Mac's zip and a Linux tarball are unpacked by the computer's
        /// own tools, which keep which files are programs.</summary>
        public static void Unpack(string file, string to, string kind, string install, Action<float> prog)
        {
            if (Directory.Exists(to)) Directory.Delete(to, true);      // (an earlier try's, the updater's own)
            Directory.CreateDirectory(to);
            if (kind == "linux") { Run("tar", $"-xzf {Q(file)} -C {Q(to)}"); prog?.Invoke(1); return; }
            if (kind != "windows") { Run("/usr/bin/ditto", $"-x -k {Q(file)} {Q(to)}"); prog?.Invoke(1); return; }
            string root = Path.GetFullPath(to).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            int spare = 259 - (Path.GetFullPath(install).Length + "/_update/old/".Length);      // (the longest name a file may have and still be moved aside)
            using (var z = ZipFile.OpenRead(file))
            {
                long all = Math.Max(1, z.Entries.Sum(e => e.Length)), done = 0;
                var buf = new byte[1 << 20];
                foreach (var e in z.Entries)
                {
                    string dst = Path.GetFullPath(Path.Combine(to, e.FullName));
                    if (!dst.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new IOException("the release holds a file that would land outside its own folder: " + e.FullName);
                    if (e.FullName.EndsWith("/") || e.FullName.EndsWith("\\")) { Directory.CreateDirectory(dst); continue; }
                    if (dst.Length - root.Length > spare) throw new IOException("the game's folder has too long a path for one of the release's files; move the game to a folder with a shorter path");
                    Directory.CreateDirectory(Path.GetDirectoryName(dst));
                    using (var s = e.Open())
                    using (var f = File.Create(dst))
                    {
                        int n;
                        while ((n = s.Read(buf, 0, buf.Length)) > 0) { f.Write(buf, 0, n); done += n; prog?.Invoke(done / (float)all); }
                    }
                }
            }
        }

        static string Q(string s) => "\"" + s.Replace("\"", "\\\"") + "\"";
        static void Run(string exe, string args)
        {
            using (var p = Process.Start(new ProcessStartInfo { FileName = exe, Arguments = args, UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true }))
            {
                string err = p.StandardError.ReadToEnd(); p.WaitForExit();
                if (p.ExitCode != 0) throw new IOException(exe + " said: " + err.Trim());
            }
        }

        /// <summary>The folder inside the unpacked release that holds the game itself (null: it isn't there).</summary>
        public static string Payload()
        {
            try
            {
                string fresh = Fresh, m = Marker;
                if (!Directory.Exists(fresh)) return null;
                bool Has(string d) => m.EndsWith(".app") ? Directory.Exists(Path.Combine(d, m)) : File.Exists(Path.Combine(d, m));
                if (Has(fresh)) return fresh;
                foreach (var d in Directory.GetDirectories(fresh)) if (Has(d)) return d;
            }
            catch { }
            return null;
        }

        // ------------------------------------------------------------------ putting it in

        /// <summary>Closing the game with an update waiting: it goes in.</summary>
        void OnApplicationQuit()
        {
            if (Real && step == Step.Ready && !_applied) Apply(false);
        }

        /// <summary>Restart now: the game closes, the update goes in, the game starts again.</summary>
        public void RestartNow()
        {
            string why = Apply(true);
            if (why != null) { Fail("It couldn't be started", why, Step.Ready); return; }
            Debug.Log("[Update] closing the game for the update");
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        /// <summary>Starts the script that waits for this game to close and then moves the new files in (null: started).</summary>
        public string Apply(bool restart)
        {
            if (step != Step.Ready || found == null) return "There is nothing ready to put in.";
            string payload = Payload();
            if (payload == null) return "The unpacked release has gone.";
            try
            {
                string install = InstallDir.TrimEnd('\\', '/'), work = Work, tag = found.tag;
                payload = payload.TrimEnd('\\', '/');
                int pid = Process.GetCurrentProcess().Id;
                bool win = Kind == "windows";
                string run = !restart ? "" : RunOverride ?? (win ? Path.Combine(install, "Together.exe") : Kind == "linux" ? Path.Combine(install, File.Exists(Path.Combine(install, "play.sh")) ? "play.sh" : "Together.x86_64") : Path.Combine(install, "Together.app"));
                if (File.Exists(ResultFile)) File.Delete(ResultFile);
                ProcessStartInfo psi;
                if (win)
                {
                    string script = Path.Combine(work, "apply.ps1");
                    File.WriteAllText(script, WindowsScript.Replace("\r", "").Replace("\n", "\r\n"));
                    psi = new ProcessStartInfo
                    {
                        FileName = "powershell.exe",
                        Arguments = $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -File {Q(script)} -GamePid {pid} -New {Q(payload)} -Install {Q(install)} -Work {Q(work)}{(run == "" ? "" : " -Run " + Q(run))} -Tag {Q(tag)} -Kill {(restart ? 1 : 0)} -Hidden {(RunHidden ? 1 : 0)}",
                        UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetTempPath(),
                    };
                }
                else
                {
                    string script = Path.Combine(work, "apply.sh");
                    File.WriteAllText(script, UnixScript.Replace("\r", ""));
                    string S(string s) => "'" + s.Replace("'", "'\\''") + "'";
                    string line = $"nohup /bin/sh {S(script)} {pid} {S(payload)} {S(install)} {S(work)} {S(run)} {S(tag)} >/dev/null 2>&1 &";
                    psi = new ProcessStartInfo { FileName = "/bin/sh", Arguments = "-c " + Q(line.Replace("\\", "\\\\")), UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetTempPath() };
                }
                Process.Start(psi);
                _applied = true;
                Debug.Log($"[Update] {tag} goes in once the game has closed{(restart ? ", and the game starts again" : "")}");
                return null;
            }
            catch (Exception e) { return "The update could not be started (" + e.Message + ")."; }
        }

        // Each file of the release: the game's own one of that name is moved aside (into _update/old), the new one
        // moved in. Moves inside one folder tree are renames, so it takes moments. If any move fails, every file
        // already done is put back the way it was and the release is left whole, to be tried again.
        const string WindowsScript = @"param([int]$GamePid = 0, [string]$New = '', [string]$Install = '', [string]$Work = '', [string]$Run = '', [string]$Tag = '', [int]$Kill = 0, [int]$Hidden = 0)
$ErrorActionPreference = 'Stop'
$log = [IO.Path]::Combine($Work, 'log.txt')
function Say([string]$s) { try { [IO.File]::AppendAllText($log, (Get-Date -Format s) + ' ' + $s + ""`r`n"") } catch {} }
function Move-It([string]$from, [string]$to) {
  for ($i = 0; ; $i++) {
    try { [IO.File]::Move($from, $to); return }
    catch { if ($i -ge 9) { throw }; Start-Sleep -Milliseconds 300 }
  }
}
Say ""putting in $Tag from $New into $Install""
if ($GamePid -gt 0) { try { Wait-Process -Id $GamePid -Timeout 90 -ErrorAction SilentlyContinue } catch {} }
# anything else still running from the game's folder (a companion's copy of the game, the phone's browser) holds files
$root = $Install.TrimEnd('\') + '\'
for ($i = 0; $i -lt 60; $i++) {
  $left = @()
  try { $left = @(Get-Process | Where-Object { $_.Id -ne $PID -and $_.Path -and $_.Path.StartsWith($root, [StringComparison]::OrdinalIgnoreCase) }) } catch {}
  if ($left.Count -eq 0) { break }
  if ($Kill -eq 1 -and $i -ge 20) { foreach ($p in $left) { Say ('stopping ' + $p.Path); try { $p.Kill() } catch {} } }
  Start-Sleep -Milliseconds 500
}
$old = [IO.Path]::Combine($Work, 'old')
$done = New-Object System.Collections.ArrayList
$why = ''
$n = 0
$at = ''
try {
  $src = $New.TrimEnd('\')
  $files = [IO.Directory]::GetFiles($src, '*', [IO.SearchOption]::AllDirectories)
  foreach ($f in $files) {
    $rel = $f.Substring($src.Length + 1)
    $at = $rel
    $dst = [IO.Path]::Combine($Install, $rel)
    [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($dst))
    $bak = ''
    if ([IO.File]::Exists($dst)) {
      $bak = [IO.Path]::Combine($old, $rel)
      [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($bak))
      if ([IO.File]::Exists($bak)) { [IO.File]::Delete($bak) }
      Move-It $dst $bak
    }
    [void]$done.Add(@($f, $dst, $bak))
    Move-It $f $dst
    $n++
  }
} catch {
  $why = $_.Exception.Message
  if ($_.Exception.InnerException) { $why = $_.Exception.InnerException.Message }
  $why = ($at + ': ' + $why) -replace '[\r\n]+', ' '
  Say ""failed after $n files: $why; putting everything back""
  for ($i = $done.Count - 1; $i -ge 0; $i--) {
    $e = $done[$i]
    try {
      if ([IO.File]::Exists($e[1]) -and -not [IO.File]::Exists($e[0])) { Move-It $e[1] $e[0] }
      if ($e[2] -ne '' -and [IO.File]::Exists($e[2]) -and -not [IO.File]::Exists($e[1])) { Move-It $e[2] $e[1] }
    } catch { Say ('could not put back ' + $e[1] + ': ' + $_.Exception.Message) }
  }
}
$res = [IO.Path]::Combine($Work, 'result.txt')
if ($why -eq '') { [IO.File]::WriteAllText($res, ""ok`n$Tag`n""); Say ""done: $n files"" }
else { [IO.File]::WriteAllText($res, ""failed`n$Tag`n$why`n"") }
if ($Run -ne '') {
  try { if ($Hidden -eq 1) { Start-Process -FilePath $Run -WorkingDirectory $Install -WindowStyle Hidden } else { Start-Process -FilePath $Run -WorkingDirectory $Install } }
  catch { Say ('could not start the game again: ' + $_.Exception.Message) }
}
";

        /// <summary>For tests: the Mac's and Linux's script, to be tried where there is neither.</summary>
        public static string UnixScriptText => UnixScript.Replace("\r", "");

        const string UnixScript = @"#!/bin/sh
# the game's process, the unpacked release, the game's folder, the updater's folder, what to start after, the version
GP=""$1""; NEW=""$2""; INST=""$3""; WORK=""$4""; RUN=""$5""; TAG=""$6""
LOG=""$WORK/log.txt""
say() { echo ""$(date '+%Y-%m-%dT%H:%M:%S') $*"" >> ""$LOG"" 2>/dev/null; }
say ""putting in $TAG from $NEW into $INST""
i=0
while [ ""$GP"" -gt 0 ] && kill -0 ""$GP"" 2>/dev/null && [ $i -lt 180 ]; do sleep 0.5; i=$((i+1)); done
OLD=""$WORK/old""; LIST=""$WORK/files.txt""; DONE=""$WORK/done.txt""
: > ""$DONE""
why=""""
cd ""$NEW"" || why=""the unpacked release has gone""
if [ -z ""$why"" ]; then
  find . \( -type f -o -type l \) > ""$LIST""
  while IFS= read -r f; do
    f=""${f#./}""; d=$(dirname ""$f"")
    mkdir -p ""$INST/$d"" ""$OLD/$d"" || { why=""could not make the folder $d""; break; }
    if [ -e ""$INST/$f"" ] || [ -L ""$INST/$f"" ]; then
      rm -f ""$OLD/$f""
      mv -f ""$INST/$f"" ""$OLD/$f"" || { why=""could not move $f aside""; break; }
    fi
    echo ""$f"" >> ""$DONE""
    mv -f ""$NEW/$f"" ""$INST/$f"" || { why=""could not put $f in""; break; }
  done < ""$LIST""
fi
if [ -n ""$why"" ]; then
  say ""failed: $why; putting everything back""
  while IFS= read -r f; do
    if { [ -e ""$INST/$f"" ] || [ -L ""$INST/$f"" ]; } && [ ! -e ""$NEW/$f"" ] && [ ! -L ""$NEW/$f"" ]; then mv -f ""$INST/$f"" ""$NEW/$f""; fi
    if { [ -e ""$OLD/$f"" ] || [ -L ""$OLD/$f"" ]; } && [ ! -e ""$INST/$f"" ] && [ ! -L ""$INST/$f"" ]; then mv -f ""$OLD/$f"" ""$INST/$f""; fi
  done < ""$DONE""
  printf 'failed\n%s\n%s\n' ""$TAG"" ""$why"" > ""$WORK/result.txt""
else
  printf 'ok\n%s\n' ""$TAG"" > ""$WORK/result.txt""
  say done
fi
if [ -n ""$RUN"" ]; then
  case ""$RUN"" in
    *.app) open ""$RUN"" ;;
    *) (cd ""$INST"" && nohup ""$RUN"" >/dev/null 2>&1 &) ;;
  esac
fi
";
    }
}
