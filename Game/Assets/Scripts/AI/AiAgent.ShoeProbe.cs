using System.Collections;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Net;
using UnityEngine;

namespace Together.AI
{
    /// <summary>-tg-ai-shoeprobe: a companion in the flying shoes, through her own tools, with another game (-tg-shoetest lead)
    /// flying in a pair of its own. She puts hers on, follows them up, along, round a corner, through a burst and down again,
    /// then flies off somewhere far by herself and lands there.</summary>
    public partial class AiAgent
    {
        IEnumerator ShoeProbe()
        {
            if (_probing) yield break; _probing = true; HouseLayout.SaveEnabled = false; NetGame.AutoWalkPaused = true; _me.GetComponent<CharacterController>().enabled = true; int bad = 0;
            void Say(bool ok, string s) { if (!ok) bad++; Debug.Log("[Shoes] companion " + (ok ? "ok: " : "WRONG: ") + s); }
            float t0 = Time.time; while ((!Town.Town.Ready || !_navBuilt || _navStale || !_net.Others.Any()) && Time.time - t0 < 200) yield return null; yield return new WaitForSeconds(3); _named.Clear(); string said = "";
            IEnumerator Try(string name, JObject a, float limit) { var job = Do(name, a); float b = Time.time; while (!job.IsCompleted && Time.time - b < limit) yield return null; said = job.IsCompleted ? job.IsFaulted ? "FAULT " + job.Exception.InnerException : job.Result : "(still busy)"; }
            var lead = _net.Others.First(); var spot = Fly.ShoesTest.Spot(); _me.Warp(spot + Vector3.back * 3f + Vector3.up * 0.05f); yield return new WaitForSeconds(1);
            NetGame.Instance.SendHandPlace(new HouseLayout.State { key = HouseLayout.NewKey(), id = "shoes_comet", present = true, pos = _me.transform.position + Vector3.left * 1f, rot = Quaternion.identity }); yield return new WaitForSeconds(3);
            yield return Try("wear_shoes", new JObject { ["which"] = "flying" }, 40); Say(_me.Feet != null && _me.Feet.kind.flies, $"wear_shoes: \"{said}\"");
            _named.Clear(); string sees = Perception(); Say(sees.Contains("wearing the flying shoes"), "she knows she has them on");
            yield return Try("follow", new JObject { ["person"] = lead.playerName }, 10); Say(_follow != null, $"follow: \"{said}\"");

            // following: up when they go up, along at their speed, round the corner, through the burst, down when they come down
            float upAt = -1, herUp = -1, behind = 0, worst = 0, along = 0, top = 0, high = 0, hangAt = -1, downAt = -1; bool knew = false; Vector3 hung = lead.transform.position; float pace = 0;
            var log = new System.Text.StringBuilder(); float logAt = 0, end = Time.time + 200;
            while (Time.time < end)
            {
                yield return null; var me = _me.transform.position; var them = lead.transform.position; float d = Vector3.Distance(me, them), dt = Time.deltaTime;
                float theirGap = them.y - Fly.Wings.Under(them, out _);
                if (lead.soaring && theirGap > 2f && upAt < 0) upAt = Time.time;
                if (upAt > 0 && herUp < 0 && _me.Soaring) herUp = Time.time;
                if (_me.Soaring) { top = Mathf.Max(top, _me.SoarSpeed); high = Mathf.Max(high, _me.FlyGap); }
                if (_me.Soaring && !knew) { knew = true; _named.Clear(); Say(Perception().Contains("flying in your flying shoes"), "she knows she is flying in them"); }
                pace = Mathf.Lerp(pace, Vector3.Distance(them, hung) / Mathf.Max(dt, 1e-3f), 1f - Mathf.Exp(-4f * dt)); hung = them; bool moving = lead.soaring && pace > 3f;
                if (upAt > 0 && lead.soaring && Time.time - upAt > 13f && downAt < 0) { if (moving) { behind += d * dt; along += dt; worst = Mathf.Max(worst, d); } }
                if (upAt > 0 && lead.soaring && !moving && along > 15f && hangAt < 0) hangAt = Time.time;
                if (hangAt > 0 && downAt < 0 && Time.time - hangAt > 9f) { downAt = Time.time; Say(d < 9f && _me.Soaring, $"beside them while they hang in the air: {d:0.0} m off, {me.y - them.y:0.0} m higher"); }
                if (Time.time > logAt) { logAt = Time.time + 2f; log.Append($" {Time.time - t0:0}s:{d:0}m{(_me.Soaring ? "^" + _me.FlyGap.ToString("0") : "")}"); }
                if (downAt > 0 && !lead.soaring && Time.time - downAt > 18f) break;
            }
            Debug.Log("[Shoes] companion: how far off, every 2 s (^ = up, so high):" + log);
            Say(upAt > 0 && herUp > 0 && herUp - upAt < 5f, $"took off {(herUp > 0 && upAt > 0 ? (herUp - upAt).ToString("0.0") + " s" : "never")} after they went up");
            Say(along > 15f && behind / Mathf.Max(along, 1e-3f) < 45f && worst < 95f && top > 25f, $"kept up: {behind / Mathf.Max(along, 1e-3f):0} m behind on the way, {worst:0} m at worst, over {along:0} s; up to {top:0} m/s and {high:0} m high");
            yield return new WaitForSeconds(2); var flat = new Vector3(_me.transform.position.x - lead.transform.position.x, 0, _me.transform.position.z - lead.transform.position.z).magnitude;
            Say(!_me.Soaring && flat < 9f, $"down again beside them: {flat:0.0} m off, {(_me.Soaring ? "still flying" : "on her feet")}");

            // by herself to somewhere far off: up, there fast, and down by it
            yield return Try("stay", new JObject(), 10); _named.Clear();
            var far = Find("the old bridge");      // (as on the wings, in -tg-ai-swallow)
            if (far == null) Say(false, "nowhere far off to fly to");
            else
            {
                var from = _me.transform.position; float b = Time.time, hi = 0, fast = 0; bool went = false; var job = Do("walk_to", new JObject { ["target"] = far.name });
                while ((!job.IsCompleted || _corners != null) && Time.time - b < 150) { if (_me.Soaring) { went = true; hi = Mathf.Max(hi, _me.FlyGap); fast = Mathf.Max(fast, _me.SoarSpeed); } yield return null; }
                yield return new WaitForSeconds(2); float off = new Vector3(_me.transform.position.x - far.point.x, 0, _me.transform.position.z - far.point.z).magnitude;
                Say(went && off < 5f && hi > 12f && fast > 20f && !_me.Soaring, $"to {far.name}, {Vector3.Distance(from, far.point):0} m off, in {Time.time - b - 2:0} s: \"{(job.IsCompleted ? job.Result : "(still going)")}\", ended {off:0.0} m from it, up to {hi:0} m high and {fast:0} m/s");
            }
            yield return Try("wear_shoes", new JObject { ["which"] = "off" }, 80); Say(_me.Feet == null, $"wear_shoes off: \"{said}\"");
            Debug.Log("[Shoes] companion finished: " + (bad == 0 ? "everything right" : bad + " wrong"));
        }
    }
}
