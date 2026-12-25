using System.Collections;
using System.Linq;
using Together.Animals;
using Together.Build;
using Together.Net;
using UnityEngine;

namespace Together.Tricks
{
    /// <summary>-tg-trickhost: the game that keeps the room and the animals while a companion (-tg-ai-trickprobe) tries
    /// her skills. It stands well away, and puts a wild pigeon where she asks for one. Silent; nothing read or saved.</summary>
    public class TrickHost : MonoBehaviour
    {
        public static string Role() => System.Environment.GetCommandLineArgs().Contains("-tg-trickhost") ? "host" : null;
        /// <summary>Open street in front of the house: where the companion does it all.</summary>
        public static Vector3 Spot()
        {
            var big = StreetDoc.Home; var p = PlanDoc.World((big.x0 + big.x1) / 2, Mathf.Min(big.y0, big.y1) - 4f, 0.05f);
            return Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out var h, 8f, ~0, QueryTriggerInteraction.Ignore) ? h.point : p;
        }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; Wildlife.TestQuick = true; yield return new WaitForSeconds(10f);
            var me = Media.Radio.LocalPlayer(); var net = NetGame.Instance; NetGame.AutoWalkPaused = true; me.scripted = true;
            Wildlife.Ensure(); Wildlife.OnlyPut = true; Wildlife.One.Clear();
            me.Warp(Spot() + Vector3.left * 45f + Vector3.up * 0.05f);
            bool done = false;
            net.EnvelopeReceived += (f, kind, header, _) =>
            {
                if (kind != "tricktest") return;
                if (header == "done") { done = true; return; }
                var a = header.Split('|'); if (a.Length < 4 || Species.Get(a[0]) == null) return;
                float F(string s) => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
                var w = Wildlife.One.Put(Species.Get(a[0]), new Vector3(F(a[1]), F(a[2]), F(a[3])));
                Debug.Log($"[TrickTest] host: put a wild {a[0]} at {w.pos}");
            };
            float until = Time.time + 900f, say = 0; while (!done && Time.time < until) { if (Wildlife.One.Count > 0 && Time.time > say) { say = Time.time + 6f; Debug.Log("[TrickTest] host sees: " + Wildlife.One.ReportWhere() + "; Bee at " + string.Join(" ", net.Others.Select(o => $"{o.transform.position.x:0.0},{o.transform.position.z:0.0}"))); } yield return null; }
            Debug.Log("[TrickTest] host: " + Wildlife.One.Report());
            Debug.Log("[TrickTest] done");
        }
    }
}
