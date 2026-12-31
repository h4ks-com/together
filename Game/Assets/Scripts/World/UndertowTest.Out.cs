using System.Collections;
using System.Linq;
using Together.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Together.World
{
    /// <summary>Out of the Bell the way somebody would try it who has been told nothing: with the keys themselves (walk on, Jump, Dive, Use), by day and by night, from any side of it; then
    /// down along the string of lamps to the market, and up to the surface again, swimming and in flying shoes.</summary>
    public sealed partial class UndertowTest
    {
        IEnumerator Keys(float seconds, params string[] keys) { float t = Time.time; while (Time.time - t < seconds) { foreach (var k in keys) Controls.Press(k); yield return null; } }
        /// <summary>Into the Bell, on my own feet, with a player's keys.</summary>
        IEnumerator Into(float yaw, bool cap)
        {
            _me.aiDriven = true; _me.aiMove = Vector3.zero; _me.aiRise = 0; _me.Cap(cap); _me.Warp(SeaTown.BellNow + Quaternion.Euler(0, yaw + 40, 0) * new Vector3(0, 0.2f, 4.5f)); _me.Board(SeaTown.Bell, -1); yield return new WaitForSeconds(0.8f); _me.SetLook(yaw, 0); yield return null; _me.aiDriven = false; yield return null;
        }
        bool Well(out string how) { bool stuck = Physics.OverlapSphere(_me.EyePoint, 0.12f, 1, QueryTriggerInteraction.Ignore).Any(c => !c.transform.IsChildOf(T)), body = _me.GetComponent<CharacterController>().enabled; how = $"{(_me.Aboard != null ? "STILL IN IT, " : "")}{(_me.SlippingOut ? "STILL ON THE WAY, " : "")}{(_me.Swimming ? "swimming" : "NOT SWIMMING")}{(stuck ? ", IN SOMETHING" : "")}{(body ? "" : ", NO BODY")} at {S(T.position)}"; return _me.Aboard == null && !_me.SlippingOut && _me.Swimming && !stuck && body && !SeaTown.InBell(_me.EyePoint); }

        IEnumerator Out()
        {
            if (Mouse.current == null) InputSystem.AddDevice<Mouse>(); FirstPersonController.TestBreath = true;
            foreach (float minute in new[] { 24f, 45f })
            {
                DayCycle.TestMinute = minute; yield return null; yield return null; string when = minute > 40 ? "by night" : "by day"; Vector3 top = SeaTown.StringTop, foot = SeaTown.StringFoot; bool way = !Physics.SphereCast(top, 0.45f, (foot - top).normalized, out var inWay, (foot - top).magnitude - 0.5f, 1, QueryTriggerInteraction.Ignore); Say(way, $"{when} the string of lamps from {S(top)} to {S(foot)} hangs free{(way ? "" : $": {inWay.collider.name} in its way at {S(inWay.point)}")}");
                int good = 0; for (int side = 0; side < 12; side++)
                {
                    yield return Into(side * 30, side % 2 == 0); float t = Time.time; while (_me.Aboard != null && Time.time - t < 9) { Controls.Press("forward"); yield return null; } float took = Time.time - t; yield return Keys(3.5f, "forward"); if (Well(out var how)) good++; else Say(false, $"{when}, walking on toward {side * 30} degrees: {how} after {took:0.0} s");
                }
                Say(good == 12, $"{when} walking on takes one out of it on {good} of 12 sides");
                foreach (var key in new[] { "jump", "dive", "use" }) foreach (float yaw in new[] { 70f, 215f })
                {
                    yield return Into(yaw, true); if (key == "use") _me.SetLook(yaw, 35); yield return null; Controls.Press(key); yield return null; yield return null; bool began = _me.SlippingOut; float t = Time.time; while (_me.SlippingOut && Time.time - t < 6) yield return null; float y = T.position.y; bool fine = Well(out var how); if (key != "use") yield return Keys(3f, key); else yield return new WaitForSeconds(3); float d = T.position.y - y; Say(began && fine && _me.Aboard == null && (key == "jump" ? d > 3.5f : key == "dive" ? d < -2f || minute < 40 : Mathf.Abs(d) < 1.5f), $"{when} {key} once (looking {yaw:0}): {how}, then {d:+0.0;-0.0} m in 3 s");
                }
            }
            // by night: down along the string, and up again with Jump alone (through the Bell: it hangs over the way)
            yield return Into(70, true); Controls.Press("dive"); yield return null; yield return null; while (_me.SlippingOut) yield return null; _me.aiDriven = true; yield return Go("back in to where the string begins", SeaTown.StringTop + Vector3.down * 2f, 1.5f, 30); yield return Go("down the string of lamps", SeaTown.StringFoot, 1.6f, 60); Say(Vector3.Distance(T.position, SeaTown.At + new Vector3(-25.4f, -59.2f, 11.6f)) < 22f, $"that is {Vector3.Distance(T.position, SeaTown.At + new Vector3(-25.4f, -59.2f, 11.6f)):0} m from the middle of the market");
            _me.aiDriven = false; float t0 = Time.time, from = T.position.y; int through = 0; while (T.position.y + _me.eyeHeight < -1.25f && Time.time - t0 < 60) { if (_me.Aboard != null) { through++; yield return new WaitForSeconds(0.6f); } Controls.Press("jump"); yield return null; } Say(T.position.y + _me.eyeHeight > -1.3f && _me.Swimming, $"up from the market with Jump alone: from {from:0.0} m to {T.position.y:0.0} m in {Time.time - t0:0} s{(through > 0 ? ", through the Bell" : "")}");
            // in flying shoes: Jump twice, quickly, and one flies up out of the water
            Inventory.Add(new Inventory.Entry { id = "shoes_comet", key = "", label = "" }); string no = Inventory.Wear(Inventory.Count - 1, _me); yield return new WaitForSeconds(1f); if (_me.Feet == null) Say(false, "no flying shoes on me: " + no); else
            {
                yield return Into(215, true); Controls.Press("jump"); yield return null; yield return null; while (_me.SlippingOut) yield return null; _me.Warp(SeaTown.BellNow + new Vector3(0, -22, 26)); yield return new WaitForSeconds(0.8f); from = T.position.y; Controls.Press("jump"); yield return null; yield return null; yield return null; Controls.Press("jump"); yield return null; yield return null; bool up = _me.Soaring; t0 = Time.time; while (T.position.y < 6 && Time.time - t0 < 15) { Controls.Press("jump"); yield return null; } Say(up && T.position.y >= 6, $"in flying shoes, Jump twice: {(up ? "" : "NOT ")}up, from {from:0.0} m to {T.position.y:0.0} m in {Time.time - t0:0.0} s");
            }
            // (they come off on the ground only: on the beach)
            _me.aiDriven = true; _me.aiMove = Vector3.zero; _me.Warp(new Vector3(2625.87f, 1.6f, 424.13f)); yield return new WaitForSeconds(0.5f); t0 = Time.time; _me.aiFly = true; _me.aiClimb = -40f; while (_me.Soaring && Time.time - t0 < 15f) yield return null; _me.aiFly = false; _me.aiClimb = 0; yield return new WaitForSeconds(1f);
            string off = _me.Feet == null ? "none on" : Inventory.TakeOff(_me.Feet.GetComponentInParent<Together.Build.Placed>(), _me); _me.Cap(false); _me.aiDriven = true; _me.aiMove = Vector3.zero; DayCycle.TestMinute = 24; FirstPersonController.TestBreath = false; yield return null; yield return null; Say(_me.Feet == null && !_me.Soaring, $"the shoes are off again ({off ?? "yes"}; at {T.position})");
        }
    }
}
