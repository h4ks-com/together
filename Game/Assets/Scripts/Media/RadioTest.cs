using System.Collections;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Net;
using Together.Phone;
using UnityEngine;

namespace Together.Media
{
    /// <summary>-tg-radiotest: the radio on my phone, asked for as the phone's Radio app asks. A radio in the house is put on;
    /// mine is tuned: the house's falls silent for me and is still on for everyone; mine is turned down, then off, and the
    /// house's comes back. Silent (the game's sound is off in a test), nothing of hers saved (no station is added: the list
    /// of stations is kept with the game's settings).</summary>
    public class RadioTest : MonoBehaviour
    {
        public static string Role() => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-radiotest") >= 0 ? "on" : null;
        static void Log(string s) => Debug.Log("[RadioTest] " + s);
        int _wrong;
        void Check(bool ok, string what) { if (!ok) _wrong++; Log((ok ? "ok: " : "WRONG: ") + what); }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false;
            yield return new WaitForSeconds(12f);
            var net = NetGame.Instance; NetGame.AutoWalkPaused = true;
            for (int i = 0; i < 100 && PhoneHub.Instance == null; i++) yield return new WaitForSeconds(0.1f);
            if (net == null || PhoneHub.Instance == null) { Log("done: 1 wrong (the game or the phone isn't up)"); yield break; }
            JObject Mine() => (JObject)PhoneBridge.TestState()["myradio"];
            var st = Mine();
            int stations = ((JArray)st["stations"]).Count;
            Check(stations >= 1 && (int)st["on"] == -1 && (string)st["status"] == "Off", $"the Radio app starts off, with {stations} stations to choose from ({string.Join(", ", ((JArray)st["stations"]).Take(4).Select(s => (string)s))})");
            // a radio in the house, on, next to me
            var house = Radio.All.FirstOrDefault(); var me = Radio.LocalPlayer();
            if (house != null)
            {
                var cc = me.GetComponent<CharacterController>(); cc.enabled = false; me.transform.position = house.transform.position + Vector3.up * 0.3f; cc.enabled = true;
                net.RequestStation(house, 0);
                yield return new WaitForSeconds(2.5f);
            }
            float before = house != null ? house.HeardLevel : 0;
            if (house != null) Check(house.Station == 0 && before > 0.01f, $"a radio in the house is on beside me ({house.label}): {before:0.00} in my ears");
            else Log("there is no radio in the house: the silencing can't be checked");

            PhoneBridge.TestDo("myradio", new JObject { ["station"] = Mathf.Min(1, stations - 1) });
            yield return new WaitForSeconds(1.5f);
            st = Mine();
            Check(PocketRadio.On && (int)st["on"] == Mathf.Min(1, stations - 1) && (string)st["status"] != "Off", $"tuned from the app: my own radio is on {PocketRadio.Station} (\"{(string)st["status"]}\")");
            if (house != null) Check(house.HeardLevel < 0.001f && house.Station == 0, $"the house's radio is silent for me ({house.HeardLevel:0.00}) and still on for everyone (station {house.Station})");
            float until = Time.time + 14f; while (Time.time < until && PocketRadio.Received < 1.0) yield return null;
            if (PocketRadio.Received >= 1.0) Log($"ok: sound is coming in from the station ({PocketRadio.Received:0.0} s of it; \"{PocketRadio.Status}\")");
            else Log($"not checked: no sound came in from the station in 14 s (is this computer on the internet, with a player for streams: {Ffmpeg.Available}?)");

            PhoneBridge.TestDo("myradio", new JObject { ["volume"] = 0.3f });
            yield return null;
            Check(Mathf.Abs(PocketRadio.Level - 0.3f) < 0.001f && Mathf.Abs((float)Mine()["volume"] - 0.3f) < 0.01f, $"turned down from the app: {PocketRadio.Level:0.00}");
            var no = PhoneBridge.TestDo("myradio", new JObject { ["add"] = "Not a station", ["url"] = "ftp://nowhere" });
            Check(((string)no["said"] ?? "").StartsWith("A station's address") && ((JArray)Mine()["stations"]).Count == stations, $"an address that isn't one isn't added (\"{(string)no["said"]}\")");

            PhoneBridge.TestDo("myradio", new JObject { ["station"] = -1 });
            yield return new WaitForSeconds(1.2f);
            Check(!PocketRadio.On && (int)Mine()["on"] == -1, "switched off from the app");
            if (house != null) Check(house.HeardLevel > before * 0.9f, $"and the house's radio is back in my ears ({house.HeardLevel:0.00})");
            if (house != null) net.RequestStation(house, -1);
            Log($"done: {_wrong} wrong");
        }
    }
}
