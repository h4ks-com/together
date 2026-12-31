using System;
using System.Collections;
using System.Globalization;
using System.Linq;
using Together.Build;
using Together.Net;
using Together.World;
using UnityEngine;

namespace Together.AI
{
    /// <summary>-tg-sighthost: the person in the test of a companion's eyes (AiAgent.SightProbe.cs): she stands wherever the
    /// companion's game asks her to, and makes it the hour it asks for. Silent; nothing of anyone's read or saved.</summary>
    public class SightTest : MonoBehaviour
    {
        public static bool Asked => Environment.GetCommandLineArgs().Contains("-tg-sighthost");
        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; yield return new WaitForSeconds(6f); var me = Media.Radio.LocalPlayer(); var net = NetGame.Instance; NetGame.AutoWalkPaused = true; me.scripted = true; Vector3? spot = null; bool done = false;
            net.EnvelopeReceived += (from, kind, header, _) =>
            {
                if (kind != "sighttest") return; if (header == "done") { done = true; return; } var a = header.Split('|').Select(q => float.Parse(q, CultureInfo.InvariantCulture)).ToArray();
                if (a.Length == 1) { DayCycle.On = true; DayCycle.TestMinute = a[0]; FindFirstObjectByType<MoodController>()?.Set("auto"); } else spot = new Vector3(a[0], a[1], a[2]);
            };
            for (float t = 0; !done && t < 900f; t += 0.1f) { if (spot.HasValue && Vector3.Distance(me.transform.position, spot.Value) > 0.12f) me.Warp(spot.Value); yield return new WaitForSeconds(0.1f); }
            Debug.Log("[SightTest] host finished"); Application.Quit();
        }
    }
}
