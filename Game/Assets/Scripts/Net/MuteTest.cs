using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Together.Net
{
    /// <summary>Test (-tg-mutetest host|guest; test_mute.sh, two silent games): before muting the host reads the guest;
    /// muted, the guest is told, its own game sends nothing, and a line it sends all the same is dropped by the host;
    /// unmuted, the host reads the guest again.</summary>
    public class MuteTest : MonoBehaviour
    {
        public static string Role() { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-tg-mutetest"); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        int _bad; string _role; readonly List<string> _heard = new List<string>();
        void Say(bool ok, string s) { if (!ok) _bad++; Debug.Log($"[MuteTest] {_role} {(ok ? "ok" : "WRONG")}: {s}"); }
        IEnumerator Until(System.Func<bool> done, float most) { float t = Time.unscaledTime + most; while (!done() && Time.unscaledTime < t) yield return null; }
        bool Heard(string line) => _heard.Contains(line);

        IEnumerator Start()
        {
            _role = Role(); var net = NetGame.Instance; NetGame.AutoWalkPaused = true;
            NetGame.Spoke += (from, text, typed) => { if (from != net.MyId) _heard.Add(text); };
            yield return new WaitForSeconds(_role == "guest" ? 6f : 8f);
            if (_role == "guest")
            {
                net.TestType("one");
                yield return Until(() => Heard("muted now"), 60f);
                yield return Until(() => net.IAmMuted, 5f);
                Say(net.IAmMuted, "the guest's game knows it is muted");
                net.TestType("two");                              // (its own game refuses this one)
                yield return new WaitForSeconds(0.5f);
                net.TestIgnoreMute = true; net.TestType("three");  // (a game that sends all the same)
                net.TestIgnoreMute = false;
                yield return Until(() => Heard("unmuted now"), 30f);
                yield return Until(() => !net.IAmMuted, 5f);
                Say(!net.IAmMuted, "the guest's game knows it is unmuted");
                net.TestType("four");
                Debug.Log($"[MuteTest] guest done: {_bad} wrong");
                yield break;
            }
            yield return Until(() => net.Others.Any(p => p != null), 40f);
            var guest = net.Others.FirstOrDefault(p => p != null);
            if (guest == null) { Say(false, "no guest came"); Debug.Log($"[MuteTest] done: {_bad} wrong"); yield break; }
            yield return Until(() => Heard("one"), 30f);
            Say(Heard("one"), "before muting, the host reads what the guest types");
            Say(net.Mute(guest.id, true) && net.IsMuted(guest.id) && net.MutedNames.Contains("Bee"), "the host mutes the guest (muted: " + string.Join(", ", net.MutedNames) + ")");
            yield return new WaitForSeconds(1f);
            net.TestType("muted now");
            yield return new WaitForSeconds(7f);
            Say(!Heard("two"), "muted: a line the guest types is not read by the host");
            Say(!Heard("three"), "muted: a line sent by a game that ignores the mute is dropped by the host");
            Say(net.Mute(guest.id, false) && !net.IsMuted(guest.id), "the host unmutes the guest");
            yield return new WaitForSeconds(1f);
            net.TestType("unmuted now");
            yield return Until(() => Heard("four"), 20f);
            Say(Heard("four"), "unmuted: the host reads the guest again");
            Debug.Log($"[MuteTest] done: {_bad} wrong");
        }
    }
}
