using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Together.Net
{
    /// <summary>
    /// For checking (-tg-seentest host|guest, silent; test_seen.sh, over a slow line): how soon the people in a room see each
    /// other, and whether what is said and done still comes through while big files (what the neighbors look like) are sent.
    /// The host sends the guest forty megabytes of made-up file the moment they come in, and a word every half second.
    /// </summary>
    public class SeenTest : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] static void AheadOfBegin() => Together.GameScene.WhenIn(Begin);
        static void Begin() { if (Role() != null) new GameObject("Seen test").AddComponent<SeenTest>(); }
        static string Role() { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-tg-seentest"); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        static bool OneLane => Array.IndexOf(Environment.GetCommandLineArgs(), "-tg-onelane") >= 0;      // (as it was: everything in one line)

        const int Files = 3, FileSize = 14 * 1024 * 1024;
        int _bad; string _role;
        void Say(bool ok, string s) { if (!ok) _bad++; Debug.Log($"[SeenTest] {_role} {(ok ? "ok" : "WRONG")}: {s}"); }
        static double Now => (DateTime.UtcNow - DateTime.UnixEpoch).TotalSeconds;
        static byte[] File(int n) { var b = new byte[FileSize]; new System.Random(n + 1).NextBytes(b); return b; }

        IEnumerator Start()
        {
            _role = Role(); var net = NetGame.Instance; while (net == null) { yield return null; net = NetGame.Instance; }
            var late = new List<double>(); int came = 0, whole = 0; double firstBig = 0, lastBig = 0; bool over = false; double end = 0;
            net.EnvelopeReceived += (from, kind, header, data) =>
            {
                if (kind == "test.word") late.Add(Now - double.Parse(header, System.Globalization.CultureInfo.InvariantCulture));
                if (kind == "test.big") { came++; if (firstBig == 0) firstBig = Now; lastBig = Now; if (data.SequenceEqual(File(int.Parse(header)))) whole++; }
                if (kind == "test.over") over = true;
            };
            while (!net.InRoom) yield return null;
            double joined = Now;
            if (_role == "host")
            {
                RemotePlayer o = null; while ((o = net.Others.FirstOrDefault()) == null) yield return null;
                double t0 = Now; byte to = o.id; Debug.Log("[SeenTest] host: they are in");
                for (int i = 0; i < Files; i++) net.SendEnvelope(to, "test.big", i.ToString(), File(i), big: !OneLane);
                float next = 0; end = t0 + 240;
                end += 120;
                while (Now < end && !over)
                {
                    if (Time.unscaledTime >= next && o != null) { next = Time.unscaledTime + 0.5f; net.SendEnvelope(to, "test.word", Now.ToString("R", System.Globalization.CultureInfo.InvariantCulture)); }
                    if (o != null && o.body != null && !_saw) { _saw = true; Say(Now - t0 < 40, $"they have their body here {Now - t0:0.0} s after they came in"); }
                    yield return null;
                }
                Say(_saw, "their body came");
                Debug.Log(_bad == 0 ? "[SeenTest] host done: 0 wrong" : $"[SeenTest] host done: {_bad} wrong"); yield break;
            }
            // the guest: when the host's body stands here, how late the words are, and the files
            end = joined + 230;
            while (Now < end && came < Files)
            {
                var o = net.Others.FirstOrDefault();
                if (o != null && o.body != null && !_saw) { _saw = true; Say(Now - joined < 40, $"the host has their body here {Now - joined:0.0} s after I came in ({came} of the big files here by then)"); }
                yield return null;
            }
            yield return new WaitForSeconds(2f);
            var l = late.OrderBy(x => x).ToList();
            Say(_saw, "the host's body came");
            Say(l.Count > 5 && l[l.Count * 9 / 10] < 2.5, l.Count == 0 ? "not one word came" : $"{l.Count} words came; half of them within {l[l.Count / 2]:0.00} s, nine in ten within {l[l.Count * 9 / 10]:0.00} s, the latest {l[l.Count - 1]:0.0} s after it was said");
            Say(came == Files && whole == Files, $"{came} of {Files} big files came, {whole} of them whole and right, {lastBig - joined:0} s after I came in");
            // the line drops, for longer than the relay waits; my game goes back in by itself, and the host must have their body again
            Debug.Log("[SeenTest] guest: cut the line now");
            float tc = Time.unscaledTime + 60; while (net.InRoom && Time.unscaledTime < tc) yield return null;
            bool cut = !net.InRoom; tc = Time.unscaledTime + 90; while (!net.InRoom && Time.unscaledTime < tc) yield return null;
            double back = Now; RemotePlayer h = null; tc = Time.unscaledTime + 40;
            while (Time.unscaledTime < tc && ((h = net.Others.FirstOrDefault()) == null || h.body == null)) yield return null;
            Say(cut && net.InRoom && h != null && h.body != null, !cut ? "the line never dropped" : !net.InRoom ? "the line dropped, and I never got back in" : h == null || h.body == null ? "the line dropped, I came back in, and the host is a stand-in now" : $"the line dropped, I came back in, and the host has their body here again {Now - back:0.0} s later");
            net.SendEnvelope(RelayProtocol.HostId, "test.over", ""); yield return new WaitForSeconds(2f);
            Debug.Log(_bad == 0 ? "[SeenTest] guest done: 0 wrong" : $"[SeenTest] guest done: {_bad} wrong");
        }
        bool _saw;
    }
}
