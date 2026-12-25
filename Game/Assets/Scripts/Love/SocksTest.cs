using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Avatars;
using Together.Build;
using Together.Net;
using UnityEngine;

namespace Together.Love
{
    /// <summary>
    /// -tg-sockstest fit -tg-socks-files "a.vrm|b.vrm|…" [-tg-socks-out folder] [-tg-socks-way tucked|over|under]:
    /// stands each body in an empty place, puts both wedding socks on it and measures, from the front, the back and
    /// both sides, how much of the leg between the top of the shoe and the top of the sock really shows sock
    /// (standing, and in the middle of a walk); with a folder, a picture of each is kept.
    /// -tg-sockstest host|guest: two games; one asks the other with a sock held out, they are engaged (one sock each,
    /// each in the other's color), choose a pattern and a color, are married (the pair), and part (none, and their
    /// own clothes as they were). Silent; nothing of hers read or saved.
    /// </summary>
    public class SocksTest : MonoBehaviour
    {
        public static string Role() => Arg("-tg-sockstest");
        static string Arg(string key) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, key); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        int _bad; string _role;
        void Say(bool ok, string s) { if (!ok) _bad++; Debug.Log($"[SocksTest] {_role} {(ok ? "ok" : "WRONG")}: {s}"); }
        static IEnumerator Until(Func<bool> so, float limit) { float b = Time.realtimeSinceStartup; while (!so() && Time.realtimeSinceStartup - b < limit) yield return null; }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; AudioListener.volume = 0f; _role = Role();
            string way = (Arg("-tg-socks-way") ?? "").ToLowerInvariant();
            if (way == "over") SockFit.Way = SockFit.Trousers.Over; else if (way == "under") SockFit.Way = SockFit.Trousers.Under;
            if (_role == "fit") yield return Fit();
            else if (_role == "guest") yield return Guest();
            else yield return Host();
        }

        // ------------------------------------------------------------------ the fit, body by body

        const int PW = 512, PH = 512;
        static Material _flat;

        static Color[] Shot(Camera cam, RenderTexture rt)
        {
            var was = cam.targetTexture; cam.targetTexture = rt; cam.Render(); cam.targetTexture = was;
            RenderTexture.active = rt; var tx = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false); tx.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tx.Apply(); RenderTexture.active = null;
            var px = tx.GetPixels(); Destroy(tx);
            return px;
        }
        static float Apart(Color a, Color b) => Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Max(Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b)));

        // each leg by itself: the body with nothing drawn but what hangs on that one lower leg (the other leg, hair to the
        // floor, a skirt from the hips: gone), so a sock is judged on its own leg however the body stands
        readonly Dictionary<SkinnedMeshRenderer, Mesh>[] _legOnly = { new Dictionary<SkinnedMeshRenderer, Mesh>(), new Dictionary<SkinnedMeshRenderer, Mesh>() };
        void LegOnly(SockWearer w)
        {
            foreach (var d in _legOnly) { foreach (var m in d.Values) if (m != null) Destroy(m); d.Clear(); }
            if (w == null) return;
            for (int leg = 0; leg < 2; leg++)
            {
                var f = w.Fit(leg); if (f == null) continue;
                foreach (var group in f.used.Where(u => u.smr != null && u.smr.sharedMesh != null).GroupBy(u => u.smr))
                {
                    var m = Instantiate(group.Key.sharedMesh);
                    var keep = new Dictionary<int, int[]>(); foreach (var u in group) keep[u.sub] = u.tris;
                    for (int sub = 0; sub < m.subMeshCount; sub++) m.SetTriangles(keep.TryGetValue(sub, out var tris) ? tris : Array.Empty<int>(), sub);
                    _legOnly[leg][group.Key] = m;
                }
            }
        }

        /// <summary>From one side, between two heights up the shin: of the leg's outline, how much shows sock as the body is
        /// (seen: the other leg, a skirt or long hair may be in front), and how much with nothing drawn but what is on
        /// this one lower leg (whole: there a hole in the sock, or a sock inside the leg, is a fault); how many of
        /// the outline's points there were; and at what share of the heights no leg was drawn at all (empty).</summary>
        (float seen, float whole, int px, float empty) Band(Camera cam, RenderTexture rt, AvatarBody body, SockWearer w, int leg, Vector3 dir, float from, float to, string dump = null)
        {
            var anim = body.Animator;
            Transform knee = anim.GetBoneTransform(leg == 0 ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg), ankle = anim.GetBoneTransform(leg == 0 ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
            float L = Vector3.Distance(knee.position, ankle.position);
            Vector3 P(float t) => Vector3.LerpUnclamped(ankle.position, knee.position, t);
            Vector3 mid = P((from + to) * 0.5f);
            float ts = Time.timeScale; Time.timeScale = 0f;
            cam.fieldOfView = 8f; cam.nearClipPlane = L * 0.5f; cam.farClipPlane = L * 60f;
            // (looked at square on to the shin, the shin upright in the picture: a line across the picture is then one height up
            // the leg all the way round it, however the leg leans)
            Vector3 axis = (knee.position - ankle.position).normalized, square = dir - axis * Vector3.Dot(dir, axis);
            if (square.sqrMagnitude < 1e-4f) square = dir;
            cam.transform.position = mid + square.normalized * (10f * L); cam.transform.LookAt(mid, axis);
            int reach = Mathf.RoundToInt(0.17f * PH / (2f * 10f * Mathf.Tan(4f * Mathf.Deg2Rad)));      // (a calf is never wider than this each way)
            var socks = new[] { w.Renderer(0), w.Renderer(1) }.Where(s => s != null).ToArray();
            var real = socks.Select(s => s.sharedMaterial).ToArray();
            if (_flat == null) { _flat = new Material(Shader.Find("Together/Painted")); _flat.SetColor("_BaseColor", Color.black); _flat.SetFloat("_Paint", 0f); }
            foreach (var s in socks) s.sharedMaterial = _flat;
            _flat.SetColor("_EmissionColor", new Color(1f, 0f, 1f)); var a = Shot(cam, rt);
            _flat.SetColor("_EmissionColor", new Color(0f, 1f, 0f)); var b = Shot(cam, rt);
            var all = body.GetComponentsInChildren<Renderer>(true); var off = all.Select(r => r.forceRenderingOff).ToArray();
            foreach (var r in all) r.forceRenderingOff = true;
            var none = Shot(cam, rt);
            // this leg alone, with its own sock
            var mySock = w.Renderer(leg); if (mySock != null) mySock.forceRenderingOff = false;
            var swapped = new List<(SkinnedMeshRenderer smr, Mesh was)>();
            foreach (var r in all) if (r is SkinnedMeshRenderer smr && _legOnly[leg].TryGetValue(smr, out var lm) && lm != null) { swapped.Add((smr, smr.sharedMesh)); smr.sharedMesh = lm; smr.forceRenderingOff = false; }
            _flat.SetColor("_EmissionColor", new Color(1f, 0f, 1f)); var la = swapped.Count > 0 ? Shot(cam, rt) : a;
            _flat.SetColor("_EmissionColor", new Color(0f, 1f, 0f)); var lb = swapped.Count > 0 ? Shot(cam, rt) : b;
            foreach (var (smr, was) in swapped) smr.sharedMesh = was;
            for (int i = 0; i < all.Length; i++) all[i].forceRenderingOff = off[i];
            for (int i = 0; i < socks.Length; i++) socks[i].sharedMaterial = real[i];
            // Each height up the shin is a line across the picture. On it, this leg is wherever the picture of the leg
            // alone shows anything (found by its own outline, not by where its bones are: a body may have been made with
            // its legs somewhere else than its bones). Of that outline: how much is sock on the leg alone (whole), and
            // how much still shows sock as the body stands, dressed (seen).
            // (under a long skirt a body may have no leg at all: at a height where neither leg nor sock is drawn there is nothing to judge)
            bool legless = w.Fit(leg) != null && w.Fit(leg).hangs.Count > 0;
            int total = 0, sock = 0, full = 0, rows = 0, emptyRows = 0;
            var widths = new List<int>();
            var seen = new HashSet<int>();
            for (int k = 0; k <= 80; k++)
            {
                Vector3 v = cam.WorldToViewportPoint(P(Mathf.Lerp(from, to, k / 80f)));
                int y = Mathf.RoundToInt(v.y * PH);
                if (y < 0 || y >= PH || !seen.Add(y)) continue;
                rows++;
                int wide = 0;
                for (int c = 0; c < PW; c++)
                {
                    int at = y * PW + c;
                    bool isSock = Apart(la[at], lb[at]) > 0.2f;
                    if (!isSock && Apart(la[at], none[at]) <= 0.04f) continue;
                    wide++; total++;
                    if (isSock) full++;
                    if (Apart(a[at], b[at]) > 0.2f) sock++;
                }
                if (wide == 0) emptyRows++; else widths.Add(wide);
            }
            if (dump != null)
            {
                // the leg alone as it was judged (the sock magenta), the heights that were judged marked down the left edge
                var px = (Color[])la.Clone();
                foreach (int y in seen) for (int c = 0; c < 6; c++) px[y * PW + c] = Color.yellow;
                var tx = new Texture2D(PW, PH, TextureFormat.RGB24, false); tx.SetPixels(px); tx.Apply();
                File.WriteAllBytes(dump, tx.EncodeToPNG()); Destroy(tx);
            }
            // (a height with no leg at it counts as a leg's width of no sock, unless this body has no leg there to begin with)
            widths.Sort();
            int typical = widths.Count > 0 ? widths[widths.Count / 2] : reach;
            int legTotal = total + (legless ? 0 : emptyRows * typical);
            Time.timeScale = ts;
            return (legTotal > 0 ? sock / (float)legTotal : 0f, legTotal > 0 ? full / (float)legTotal : (legless && emptyRows == rows ? 1f : 0f), total, rows > 0 ? emptyRows / (float)rows : 0f);
        }

        IEnumerator Fit()
        {
            yield return new WaitForSeconds(8f);
            var files = (Arg("-tg-socks-files") ?? "").Split('|').Where(f => f.Length > 0).ToArray();
            string outDir = Arg("-tg-socks-out");
            var cam = Camera.main;
            foreach (var c in Camera.allCameras) if (c != cam) c.enabled = false;
            var me = FindFirstObjectByType<Player.FirstPersonController>();
            if (me != null) me.enabled = false;
            NetGame.AutoWalkPaused = true;
            cam.transform.SetParent(null);
            Application.targetFrameRate = 20;
            var rt = new RenderTexture(PW, PH, 24);
            // (measured with no glow and no softening: the sock is found by a bright color, and bloom spreads that onto what is beside it)
            var lens = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            bool lensWas = lens != null && lens.renderPostProcessing; var softWas = lens != null ? lens.antialiasing : default;
            void Plain(bool plain) { if (lens == null) return; lens.renderPostProcessing = !plain && lensWas; lens.antialiasing = plain ? UnityEngine.Rendering.Universal.AntialiasingMode.None : softWas; }
            Plain(true);
            Vector3 origin = new Vector3(0f, 700f, 0f);
            string[] patterns = SockLook.Patterns.Select(p => p.id).ToArray();
            Debug.Log($"[SocksTest] fit: {files.Length} bodies, trouser legs {SockFit.Way}");
            for (int i = 0; i < files.Length; i++)
            {
                string label = Path.GetFileNameWithoutExtension(files[i]); if (label.Length > 10) label = label.Substring(0, 10);
                if (!File.Exists(files[i])) { Say(false, $"{label}: no such file"); continue; }
                var task = AvatarBody.LoadAsync(File.ReadAllBytes(files[i]), label);
                while (!task.IsCompleted) yield return null;
                var body = task.Result;
                if (body == null) { Say(false, $"{label}: not a body the game can load"); continue; }
                body.transform.position = origin; body.transform.rotation = Quaternion.identity;
                yield return new WaitForSeconds(1.2f);
                var w = body.gameObject.AddComponent<SockWearer>();
                var worn = new Socks.Worn { count = 2, pattern = patterns[i % patterns.Length], main = SockLook.Palette[(i * 5) % SockLook.Palette.Length], trim = SockLook.Palette[(i * 5 + 4) % SockLook.Palette.Length], with = "test" };
                // (cut and painted on other threads: asked until all of it is on)
                for (float t0 = Time.realtimeSinceStartup; Time.realtimeSinceStartup - t0 < 20f;) { w.Wear(worn); yield return null; if (w.Settled) break; }
                var f0 = w.Fit(0); var f1 = w.Fit(1);
                if (f0 == null || f1 == null) { Say(false, $"{label}: no sock ({w.Why})"); Destroy(body.gameObject); yield return null; continue; }
                LegOnly(w);
                Debug.Log($"[SocksTest] fit {label} left: {f0.note}");
                Debug.Log($"[SocksTest] fit {label} right: {f1.note}");
                yield return new WaitForSeconds(0.4f);
                Vector3 fwd = body.transform.forward, right = body.transform.right;
                float lo = Mathf.Max(Mathf.Max(float.IsNaN(f0.shoeTop) ? -1f : f0.shoeTop, f0.foot ? -0.02f : 0.02f) + 0.04f, float.IsNaN(f0.shoeHigh) ? -1f : Mathf.Min(f0.shoeHigh + 0.015f, f0.top - 0.08f)), hi = f0.top - 0.03f;
                var views = new (string name, Vector3 dir, int leg)[] { ("front", fwd, 0), ("front", fwd, 1), ("back", -fwd, 0), ("back", -fwd, 1), ("left side", -right, 0), ("right side", right, 1) };
                float least = 1f, emptiest = 0f; string parts = ""; int clear = 0;
                foreach (var v in views)
                {
                    var (share, whole, px, empty) = Band(cam, rt, body, w, v.leg, v.dir, lo, hi);
                    least = Mathf.Min(least, whole); emptiest = Mathf.Max(emptiest, empty); if (share >= 0.93f) clear++;
                    if (whole < 0.93f && outDir != null) { Directory.CreateDirectory(outDir); Band(cam, rt, body, w, v.leg, v.dir, lo, hi, Path.Combine(outDir, $"{i:00}_{label}_{v.name.Replace(' ', '_')}_{(v.leg == 0 ? "L" : "R")}_alone.png")); }
                    parts += $"{v.name} {(v.leg == 0 ? "L" : "R")} {whole * 100f:0}%{(empty > 0.02f ? $" [no leg at {empty * 100f:0}% of the heights]" : "")}{(whole - share > 0.03f ? $" ({share * 100f:0}% as it stands, dressed)" : "")}, ";
                }
                // (judged on each leg alone: the sock must go all the way round. What is in front as the body stands, dressed, is said beside it: the other leg, a skirt, hair to the floor)
                Say(least >= 0.93f, $"{label}: of the leg between {lo:0.00} and {hi:0.00} of the shin, sock shows: {parts.TrimEnd(',', ' ')}{(clear < 4 ? "; as it stands, dressed, the sock is seen whole from " + clear + " of 6 sides" : "")}{(SockFit.Way == SockFit.Trousers.Under && f0.loose.Count > 0 ? $"; the trouser leg [{string.Join(", ", f0.loose)}] hangs over it" : "")}{(f0.hangs.Count > 0 ? $"; under what hangs round both legs [{string.Join(", ", f0.hangs)}]{(emptiest > 0.02f ? $", where this body has no leg drawn at up to {emptiest * 100f:0}% of these heights" : "")}" : "")} (cut in {f0.ms:0} + {f1.ms:0} ms, painted in {w.PaintMs:0} ms, neither in the game's own thread)");
                // what is on the foot: how much of it is sock (none of a shut shoe; an open one shows the sock in it)
                if (!float.IsNaN(f0.shoeTop) && f0.shoeTop > -0.12f)
                {
                    var (s1, _, p1, _) = Band(cam, rt, body, w, 0, -right, -0.16f, Mathf.Max(-0.1f, f0.shoeTop - 0.07f));
                    Debug.Log($"[SocksTest] fit {label}: of what is on the left foot, seen from the side, {s1 * 100f:0}% is sock ({p1} px){(f0.clear > 0.02f ? $"; {f0.clear * 100f:0}% of the footwear above the ankle is cut out, so a sock shows through it" : "")}");
                }
                // walking: four moments of a stride, each leg from its own side. (The other leg, a skirt or long hair pass in
                // front, so what counts is each leg's best moment; and it must never come away from the leg.)
                body.speed = 1.2f;
                yield return new WaitForSeconds(0.9f);
                var best = new float[2]; var worst = new[] { 1f, 1f }; string walk = "";
                for (int k = 0; k < 4; k++)
                {
                    for (int leg = 0; leg < 2; leg++)
                    {
                        var (seenNow, wholeNow, _, _) = Band(cam, rt, body, w, leg, leg == 0 ? -right : right, lo, hi);
                        best[leg] = Mathf.Max(best[leg], wholeNow); worst[leg] = Mathf.Min(worst[leg], wholeNow);
                        walk += $"{(leg == 0 ? (k == 0 ? "L " : "; L ") : " R ")}{wholeNow * 100f:0}%";
                    }
                    yield return new WaitForSeconds(0.17f);
                }
                Say(Mathf.Min(worst[0], worst[1]) >= 0.9f, $"{label}: walking, each leg alone from its own side at four moments, sock shows: {walk}");
                body.speed = 0f;
                yield return new WaitForSeconds(0.8f);
                if (outDir != null)
                {
                    Directory.CreateDirectory(outDir);
                    var anim = body.Animator; Transform knee = anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg), ankle = anim.GetBoneTransform(HumanBodyBones.LeftFoot), other = anim.GetBoneTransform(HumanBodyBones.RightFoot);
                    float L = Vector3.Distance(knee.position, ankle.position);
                    Vector3 mid = (ankle.position + other.position) * 0.5f + Vector3.up * (0.35f * L);
                    cam.fieldOfView = 16f; cam.nearClipPlane = L * 0.3f; cam.farClipPlane = L * 80f;
                    var big = new RenderTexture(360, 360, 24);
                    Plain(false);      // (the pictures to look at are as the game draws)
                    foreach (var (tag, dir) in new[] { ("a", (fwd * 0.8f - right * 0.6f + Vector3.up * 0.25f)), ("b", (-fwd * 0.75f + right * 0.65f + Vector3.up * 0.2f)) })
                    {
                        cam.transform.position = mid + dir.normalized * (7.5f * L); cam.transform.LookAt(mid, Vector3.up);
                        var was = cam.targetTexture; cam.targetTexture = big; cam.Render(); cam.targetTexture = was;
                        RenderTexture.active = big; var tx = new Texture2D(360, 360, TextureFormat.RGB24, false); tx.ReadPixels(new Rect(0, 0, 360, 360), 0, 0); tx.Apply(); RenderTexture.active = null;
                        File.WriteAllBytes(Path.Combine(outDir, $"{i:00}_{label}_{tag}.png"), tx.EncodeToPNG()); Destroy(tx);
                    }
                    Destroy(big);
                    Plain(true);
                }
                // off again: the body's own clothes are as they were made
                int tucked = w.Tucked;
                LegOnly(null);
                w.Wear(default); yield return null;
                Say(w.Tucked == 0 && (w.Renderer(0) == null || !w.Renderer(0).gameObject.activeSelf), $"{label}: socks off again{(tucked > 0 ? $", and {tucked} mesh(es) with a trouser leg tucked in are as they were made" : "")}");
                Destroy(body.gameObject);
                yield return null;
            }
            Debug.Log(_bad == 0 ? "[SocksTest] done: everything right" : $"[SocksTest] done: {_bad} wrong");
        }

        // ------------------------------------------------------------------ two games

        static string Seen(string name)
        {
            var body = Socks.Bodies().FirstOrDefault(b => Hearts.Same(b.name, name)).body;
            if (body == null) return "no body";
            var w = body.GetComponent<SockWearer>(); var held = body.GetComponent<HeldSock>();
            string s = w == null || w.Count == 0 ? "no socks" : $"{w.Count} sock(s) {w.Worn.pattern} {w.Worn.main} with {w.Worn.trim}";
            if (w != null && w.Count > 0)
            {
                int shown = 0; for (int leg = 0; leg < 2; leg++) { var r = w.Renderer(leg); if (r != null && r.gameObject.activeInHierarchy && r.enabled && r.sharedMesh != null && r.sharedMesh.triangles.Length > 300 && r.sharedMaterial != null) shown++; }
                s += $", {shown} on the legs" + (w.Tucked > 0 ? $", {w.Tucked} tucked" : "");
            }
            if (held != null && held.Thing != null) s += $", holding out a {held.Color} sock";
            return s;
        }

        IEnumerator Host()
        {
            NetGame.AutoWalkPaused = true; Hearts.TestWipe();
            yield return Until(() => NetGame.Instance != null && NetGame.Instance.InRoom && Media.Radio.LocalPlayer() != null, 120f);
            var net = NetGame.Instance; var me = Media.Radio.LocalPlayer();
            if (net == null || me == null) { Debug.Log("[SocksTest] done: no room"); yield break; }
            string heard = ""; net.EnvelopeReceived += (f, k, t, _) => { if (k == "sockstest") heard += t + " "; };
            yield return Until(() => heard.Contains("ready") && net.Others.Any(o => o != null && o.body != null) && net.MyBody != null, 240f);
            string ann = net.playerName, bee = net.Others.FirstOrDefault(o => o != null)?.playerName;
            if (bee == null || net.MyBody == null) { Say(false, "nobody else, or no body"); Debug.Log($"[SocksTest] done: {_bad} wrong"); yield break; }
            byte beeId = net.IdOf(bee);
            void Tell(string step) => net.SendEnvelope(beeId, "sockstest", step);
            IEnumerator Step(string step) { Tell(step); yield return Until(() => heard.Contains("did:" + step), 20f); }
            yield return new WaitForSeconds(2f);
            Say(Seen(ann) == "no socks" && Seen(bee) == "no socks", $"before anything: Ann {Seen(ann)}, Bee {Seen(bee)}");

            // ---- asking, with one sock held out
            var o = net.Others.First(x => x != null && x.playerName == bee);
            me.Warp(o.transform.position + Vector3.right * 0.9f);
            yield return new WaitForSeconds(1f);
            var ask = HeartsPhone.Do(new JObject { ["a"] = "ask", ["to"] = bee, ["color"] = "#3FA34D" });
            yield return Until(() => ask.IsCompleted, 8f);
            Say(ask.IsCompleted && ask.Result != null && ask.Result.StartsWith("You asked") && ask.Result.Contains("green"), $"asked with a color: \"{(ask.IsCompleted ? ask.Result : "no answer")}\"");
            yield return new WaitForSeconds(1.2f);
            Say(Hearts.AskingWith(ann) == "#3FA34D" && Seen(ann).Contains("holding out a #3FA34D sock"), $"while I wait for the answer: Ann {Seen(ann)}");
            yield return Step("asking");
            yield return Until(() => Hearts.Mine != null, 30f);
            yield return new WaitForSeconds(2f);
            var c = Hearts.Mine;
            if (c == null) { Say(false, "Bee never said yes"); Debug.Log($"[SocksTest] done: {_bad} wrong"); yield break; }
            var wa = Socks.Of(ann); var wb = Socks.Of(bee);
            Say(wa.count == 1 && wb.count == 1 && wa.main == "#F26D9C" && wa.trim == "#3FA34D" && wb.main == "#3FA34D" && wb.trim == "#F26D9C", $"engaged: one sock each, each in the other's color (Ann wears {wa.main} with {wa.trim}; Bee wears {wb.main} with {wb.trim}); in words: \"{Socks.Words(ann)}\"");
            Say(Seen(ann).StartsWith("1 sock(s) plain #F26D9C with #3FA34D, 1 on the legs") && !Seen(ann).Contains("holding") && Seen(bee).StartsWith("1 sock(s) plain #3FA34D with #F26D9C, 1 on the legs"), $"on the bodies: Ann {Seen(ann)}; Bee {Seen(bee)}");
            var mine = net.MyBody.GetComponent<SockWearer>();
            if (mine != null && mine.Fit(0) != null) Debug.Log($"[SocksTest] host: my left sock: {mine.Fit(0).note}");
            yield return Step("engaged");

            // ---- the pattern and the colors, from the phone's page
            var before = mine != null ? mine.Picture : null;
            var pat = HeartsPhone.Do(new JObject { ["a"] = "sock", ["pattern"] = "hearts" });
            yield return Until(() => pat.IsCompleted, 8f); yield return new WaitForSeconds(1.2f);
            Say(pat.Result.Contains("Hearts") && Socks.Of(bee).pattern == "hearts" && mine != null && mine.Worn.pattern == "hearts" && mine.Picture != before, $"a pattern chosen: \"{pat.Result}\"; Ann {Seen(ann)}");
            var col = HeartsPhone.Do(new JObject { ["a"] = "sock", ["color"] = "#2F7BE8" });
            yield return Until(() => col.IsCompleted, 8f); yield return new WaitForSeconds(1.2f);
            Say(Socks.Of(bee).main == "#2F7BE8" && Socks.Of(ann).trim == "#2F7BE8" && Seen(bee).Contains("hearts #2F7BE8 with #F26D9C"), $"my color changed: \"{col.Result}\"; Bee {Seen(bee)}");
            string no1 = Hearts.Do(ann, new JObject { ["a"] = "sock", ["color"] = "notacolor" }), no2 = Hearts.Do(ann, new JObject { ["a"] = "sock", ["pattern"] = "tartan" }), named = Hearts.Do(ann, new JObject { ["a"] = "sock", ["color"] = "blue" });
            Say(no1 == "That isn't a color." && no2 == "There is no such pattern." && Socks.Of(bee).main == "#2F7BE8", $"what isn't a color or a pattern is refused (\"{no1}\" \"{no2}\"), and a color by its name is understood (\"{named}\")");
            var page = HeartsPhone.State();
            Say((string)page["socks"]?["pattern"] == "hearts" && (string)page["socks"]?["mine"] == "#2F7BE8" && (string)page["socks"]?["theirs"] == "#F26D9C" && (int?)page["socks"]?["count"] == 1 && (page["patterns"] as JArray)?.Count == SockLook.Patterns.Length, $"the phone's page is given: {page["socks"]?.ToString(Newtonsoft.Json.Formatting.None)}");
            // ---- how I wear mine with pants is my own: over the sock (nothing tucked), and back
            int tuckedIn = mine != null ? mine.Tucked : 0;
            var legs = HeartsPhone.Do(new JObject { ["a"] = "sock", ["legs"] = "over" });
            yield return Until(() => legs.IsCompleted, 8f); yield return new WaitForSeconds(1.5f);
            yield return Until(() => mine != null && mine.Settled, 10f);
            bool overOk = Socks.Of(ann).over && !Socks.Of(bee).over && mine != null && mine.Tucked == 0 && mine.Fit(0) != null && mine.Fit(0).way == SockFit.Trousers.Under && Seen(ann).StartsWith("1 sock(s) hearts") && Seen(ann).Contains("1 on the legs");
            string overSaid = legs.Result, overSeen = Seen(ann), pageLegs = (string)HeartsPhone.State()["socks"]?["legs"];
            string bad = Hearts.Do(ann, new JObject { ["a"] = "sock", ["legs"] = "sideways" });
            legs = HeartsPhone.Do(new JObject { ["a"] = "sock", ["legs"] = "in" });
            yield return Until(() => legs.IsCompleted, 8f); yield return new WaitForSeconds(1.5f);
            yield return Until(() => mine != null && mine.Settled, 10f);
            Say(overOk && pageLegs == "over" && bad == "Tucked in, or over the socks." && !Socks.Of(ann).over && mine.Tucked == tuckedIn && mine.Fit(0) != null && mine.Fit(0).way == SockFit.Trousers.Tucked && Seen(ann).Contains("1 on the legs"),
                $"my pant legs over my sock: \"{overSaid}\" (Ann {overSeen}; the page says {pageLegs}); and in again: \"{legs.Result}\" (Ann {Seen(ann)}){(tuckedIn > 0 ? $"; {tuckedIn} mesh(es) tucked before and after, none between" : "; this body has no pant legs to tuck")}");
            yield return Step("chosen");

            // ---- married: the second sock goes on
            Hearts.Marry(c);
            yield return new WaitForSeconds(2.5f);
            Say(Seen(ann).StartsWith("2 sock(s) hearts #F26D9C with #2F7BE8, 2 on the legs") && Seen(bee).StartsWith("2 sock(s) hearts #2F7BE8 with #F26D9C, 2 on the legs"), $"married: Ann {Seen(ann)}; Bee {Seen(bee)}; in words: \"{Socks.Words(ann)}\"");
            yield return Step("married");

            // ---- a body that isn't drawn has no socks floating where it was
            if (mine != null && mine.Fit(0) != null)
            {
                var like = mine.Fit(0).like; bool was = like.enabled;
                like.enabled = false; yield return null; yield return null;
                bool hidden = !mine.Renderer(0).enabled;
                like.enabled = was; yield return null; yield return null;
                Say(hidden && mine.Renderer(0).enabled == was, "the leg not drawn, its sock isn't either; drawn again, so is the sock");
            }

            // ---- parted: no socks, and their own clothes as they were made
            int tucked = mine != null ? mine.Tucked : 0;
            var end = HeartsPhone.Do(new JObject { ["a"] = "end" });
            yield return Until(() => end.IsCompleted, 8f); yield return new WaitForSeconds(1.5f);
            Say(Seen(ann) == "no socks" && Seen(bee) == "no socks" && (mine == null || mine.Tucked == 0), $"parted: Ann {Seen(ann)}, Bee {Seen(bee)}{(tucked > 0 ? $" ({tucked} mesh(es) had a trouser leg tucked in; none now)" : "")}");
            yield return Step("parted");
            Debug.Log(_bad == 0 ? "[SocksTest] done: everything right" : $"[SocksTest] done: {_bad} wrong");
        }

        IEnumerator Guest()
        {
            NetGame.AutoWalkPaused = true;
            yield return Until(() => NetGame.Instance != null && NetGame.Instance.InRoom && Media.Radio.LocalPlayer() != null && NetGame.Instance.MyBody != null, 180f);
            var net = NetGame.Instance;
            if (net == null) yield break;
            var steps = new Queue<string>(); net.EnvelopeReceived += (f, k, t, _) => { if (k == "sockstest" && f == RelayProtocol.HostId) steps.Enqueue(t); };
            yield return Until(() => net.Others.Any(o => o != null && o.body != null), 120f);
            yield return new WaitForSeconds(3f);
            string bee = net.playerName, ann = net.Others.FirstOrDefault(o => o != null)?.playerName ?? "?";
            net.SendEnvelope(RelayProtocol.HostId, "sockstest", "ready");
            float until = Time.realtimeSinceStartup + 300f;
            while (Time.realtimeSinceStartup < until)
            {
                if (steps.Count == 0) { yield return null; continue; }
                string step = steps.Dequeue();
                yield return new WaitForSeconds(1.2f);
                switch (step)
                {
                    case "asking":
                    {
                        Say(Hearts.AskedBy == ann && Seen(ann).Contains("holding out a #3FA34D sock"), $"I am asked by {Hearts.AskedBy}, and see: Ann {Seen(ann)}");
                        var yes = HeartsPhone.Do(new JObject { ["a"] = "yes", ["color"] = "#F26D9C" });
                        yield return Until(() => yes.IsCompleted, 8f);
                        Say(yes.IsCompleted && yes.Result != null && yes.Result.StartsWith("You said yes") && yes.Result.Contains("green") && yes.Result.Contains("pink"), $"I said yes with my own color: \"{(yes.IsCompleted ? yes.Result : "no answer")}\"");
                        break;
                    }
                    case "engaged": Say(Seen(ann).StartsWith("1 sock(s) plain #F26D9C with #3FA34D, 1 on the legs") && !Seen(ann).Contains("holding") && Seen(bee).StartsWith("1 sock(s) plain #3FA34D with #F26D9C, 1 on the legs"), $"engaged, in my game: Ann {Seen(ann)}; Bee {Seen(bee)}"); break;
                    case "chosen": Say(Seen(ann).StartsWith("1 sock(s) hearts #F26D9C with #2F7BE8") && Seen(bee).StartsWith("1 sock(s) hearts #2F7BE8 with #F26D9C") && (string)HeartsPhone.State()["socks"]?["mine"] == "#F26D9C", $"the pattern and Ann's new color, in my game: Ann {Seen(ann)}; Bee {Seen(bee)}; my page: {HeartsPhone.State()["socks"]?.ToString(Newtonsoft.Json.Formatting.None)}"); break;
                    case "married": Say(Seen(ann).StartsWith("2 sock(s) hearts #F26D9C with #2F7BE8, 2 on the legs") && Seen(bee).StartsWith("2 sock(s) hearts #2F7BE8 with #F26D9C, 2 on the legs"), $"married, in my game: Ann {Seen(ann)}; Bee {Seen(bee)}"); break;
                    case "parted": Say(Seen(ann) == "no socks" && Seen(bee) == "no socks", $"parted, in my game: Ann {Seen(ann)}, Bee {Seen(bee)}"); break;
                }
                net.SendEnvelope(RelayProtocol.HostId, "sockstest", "did:" + step);
                if (step == "parted") break;
            }
            Debug.Log(_bad == 0 ? "[SocksTest] guest finished: everything right" : $"[SocksTest] guest finished: {_bad} wrong");
        }
    }
}
