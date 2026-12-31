using System.Collections;
using Together.Build;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Fly
{
    /// <summary>-tg-balloontest: a balloon, silent: climb in, burn, steer, through the clouds, let go and it lands by itself, climb out.</summary>
    public class BalloonTest : MonoBehaviour
    {
        int _bad;
        void Say(bool ok, string what) { if (!ok) _bad++; Debug.Log("[BalloonTest] " + (ok ? "ok: " : "WRONG: ") + what); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] static void AheadOfBegin() => Together.GameScene.WhenIn(Begin);
        static void Begin()
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-balloontest") >= 0) new GameObject("Balloon test").AddComponent<BalloonTest>();
        }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false;
            yield return new WaitForSeconds(12f);
            var me = Media.Radio.LocalPlayer(); NetGame.AutoWalkPaused = true;
            me.GetComponent<CharacterController>().enabled = true; me.aiDriven = true;
            var big = StreetDoc.Home;
            var spot = PlanDoc.World(big.x0 - 30f, Mathf.Min(big.y0, big.y1) - 30f, 0.2f);
            if (Physics.Raycast(spot + Vector3.up * 30, Vector3.down, out var gh, 60f)) spot = gh.point;
            var b = Balloon.Make("test:balloon", spot + Vector3.up * 0.02f, 30, 1, null);
            me.Warp(spot + new Vector3(2.2f, 0.3f, 0)); yield return new WaitForSeconds(1f);
            Say(b.Landed && b.Height() < 0.1f, $"it stands on the ground ({b.Height() * 100:0} cm)");
            b.Use(me);
            Say(me.Aboard == b && me.AtHelm, "climbed in, at the burner"); if (me.Aboard != b) yield break;
            var r0 = NetGame.Instance; Say(r0.TestAboard(out var note), note);
            me.aiHelm = Vector3.up; yield return new WaitForSeconds(10f);
            float h = b.Height(); Say(h > 30f, $"ten seconds of burning: {h:0} m up");
            Say((me.transform.position - b.transform.TransformPoint(me.AboardAt)).magnitude < 0.05f, "and I am still in it");
            Say(!me.Disembark(out var why), "can't climb out up here: " + why);
            var from = b.transform.position; me.aiHelm = new Vector3(1, 0.0f, 0); yield return new WaitForSeconds(10f);
            var went = b.transform.position - from; Say(went.x > 45f && Mathf.Abs(went.z) < 8f, $"steered: {went.x:0} m that way in ten seconds, {went.y:0.0} m lower");
            me.LeaveSpot(); Say(!me.AtHelm, "let go of the burner"); me.aiMove = new Vector3(0, 0, 1.5f); yield return new WaitForSeconds(1.2f); me.aiMove = Vector3.zero;
            Say(Mathf.Abs(me.AboardAt.x) < 0.75f && Mathf.Abs(me.AboardAt.z) < 0.5f, $"walked about inside the basket ({me.AboardAt.x:0.00}, {me.AboardAt.z:0.00})");
            me.TakeSpot(b.HelmSpot); me.aiHelmFast = true; me.aiHelm = Vector3.up; bool white = false;
            for (float t = 0; t < 60f && b.transform.position.y < World.Clouds.Top + 60; t += Time.deltaTime) { white |= World.Clouds.Thick(b.transform.position) > 0.3f; yield return null; }
            Say(b.transform.position.y > World.Clouds.Top, $"above the clouds: {b.transform.position.y:0} m" + (white ? ", through one on the way" : ", between them on the way"));
            int cloudy = 0; for (int i = 0; i < 2500; i++) if (World.Clouds.Thick(new Vector3((i % 50) * 70, World.Clouds.Base + 20, i / 50 * 70)) > 0.3f) cloudy++;
            Say(cloudy > 200 && cloudy < 1900, $"cloud over {cloudy / 25f:0}% of the sky");
            me.aiHelmFast = false; me.aiHelm = Vector3.zero; Say(World.Clouds.Thick(Vector3.zero) < 0, "no cloud on the ground");
            b.transform.position += Vector3.down * (b.Height() - 25f); yield return null;
            me.LeaveSpot(); float t0 = Time.time, worst = 0; while (!b.Landed && Time.time - t0 < 90f) { worst = Mathf.Min(worst, b.Velocity.y); yield return null; }
            Say(b.Landed, $"nobody at the burner: down by itself from 25 m in {Time.time - t0:0} s, {-worst:0.0} m/s at the fastest");
            Say(me.Disembark(out why), "climbed out" + (why != null ? ": " + why : "")); yield return new WaitForSeconds(0.8f);
            Say(me.Aboard == null && (me.transform.position - b.transform.position).magnitude < 4f, $"standing {(me.transform.position - b.transform.position).magnitude:0.0} m from it");
            Debug.Log(_bad == 0 ? "[BalloonTest] done: everything as it should be" : $"[BalloonTest] done: {_bad} wrong");
        }
    }
}
