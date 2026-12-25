using System.Collections;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Animals;
using Together.Build;
using Together.Games;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.AI
{
    /// <summary>-tg-ai-trickprobe: a companion does, through her own tools, what a person does with keys and a mouse: a
    /// handstand (and a walk on her hands), the pogo stick, the unicycle, fishing, feeding a wild pigeon until it is her
    /// pet, stroking and naming it, the helicopter hat and the plane wings, her own radio. The other game (-tg-trickhost)
    /// keeps the animals. Silent; nothing of anyone's read or saved.</summary>
    public partial class AiAgent
    {
        IEnumerator TrickProbe()
        {
            if (_probing) yield break; _probing = true; HouseLayout.SaveEnabled = false; NetGame.AutoWalkPaused = true; _me.GetComponent<CharacterController>().enabled = true; int bad = 0;
            void Say(bool ok, string s) { if (!ok) bad++; Debug.Log("[TrickTest] companion " + (ok ? "ok: " : "WRONG: ") + s); }
            float t0 = Time.time; while ((!Town.Town.Ready || !_navBuilt || _navStale || !_net.Others.Any()) && Time.time - t0 < 200) yield return null; yield return new WaitForSeconds(3); _named.Clear(); string said = "";
            IEnumerator Try(string name, JObject a, float limit) { var job = Do(name, a); float b = Time.time; while (!job.IsCompleted && Time.time - b < limit) yield return null; said = job.IsCompleted ? job.IsFaulted ? "FAULT " + job.Exception.InnerException : job.Result : "(still busy)"; }
            Vector3 Floor(Vector3 p) => Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out var h, 8f, ~0, QueryTriggerInteraction.Ignore) ? h.point : p;
            void Put(string id, Vector3 at) => NetGame.Instance.SendHandPlace(new HouseLayout.State { key = HouseLayout.NewKey(), id = id, present = true, pos = at, rot = Quaternion.identity });
            var spot = Tricks.TrickHost.Spot(); Vector3 P(float along, float side = 0) => Floor(spot + Vector3.right * along + Vector3.forward * side);
            _me.Warp(spot + Vector3.up * 0.05f); yield return new WaitForSeconds(2);
            // (-tg-trick-animals: only the animal part, with a pogo stick and a unicycle standing between her and the pigeon,
            // as they lay in a full run when the pigeon stopped dead against one)
            bool only = System.Environment.GetCommandLineArgs().Contains("-tg-trick-animals");
            if (only) { Put("pogo_stick", P(7.5f, 0f)); Put("unicycle", P(7.5f, 0.5f)); Put("pogo_stick", P(7.5f, -0.5f)); yield return new WaitForSeconds(3); goto animals; }
            Put("pogo_stick", P(1.2f, 1f)); Put("unicycle", P(1.2f, -1f)); yield return new WaitForSeconds(3);
            Say(Tricks.Toy.All.Count(t => t != null && t.kind != null) >= 2, $"a pogo stick and a unicycle stand by her ({Tricks.Toy.All.Count})");

            // ---- on her hands
            yield return Try("handstand", new JObject { ["seconds"] = "7" }, 40);
            Say(_me.HandBest >= 5f && !_me.Handstanding && said.Contains(" after "), $"handstand, 7 s asked: \"{said}\" (best {_me.HandBest:0.0} s)");
            yield return new WaitForSeconds(1.5f); var from = _me.transform.position;
            yield return Try("handstand", new JObject { ["seconds"] = "30", ["walk"] = "2" }, 60);
            Say(!_me.Handstanding && (Vector3.Distance(from, _me.transform.position) > 1.2f || said.Contains("fell")), $"a walk on her hands, 2 m asked: \"{said}\" ({Vector3.Distance(from, _me.transform.position):0.0} m from where she began)");
            yield return new WaitForSeconds(3f);

            // ---- the pogo stick
            yield return Try("get_on_toy", new JObject { ["thing"] = "pogo stick", ["height"] = "4" }, 40); bool on = _me.OnPogo; string got = said;
            int top = 0; float high = 0, end = Time.time + 14f; while (Time.time < end && _me.OnPogo) { top = Mathf.Max(top, _me.PogoLevel); high = Mathf.Max(high, _me.PogoBest); yield return null; }
            Say(on && _me.OnPogo && top >= 2 && top <= 4 && high > 0.9f, $"get_on_toy pogo stick, bounce 4 asked: \"{got}\"; in 14 s she got to bounce {top + 1}, {high:0.0} m up, over {_me.PogoBounces} bounces (last landing: {_me.LastPogo})");
            _named.Clear(); Say(Perception().Contains("bouncing on the pogo stick"), "she knows she is on it");
            from = _me.transform.position; { var job = WalkTo(new Target { name = "a place along the street", kind = "thing", point = P(9f) }, 1.2f); float b = Time.time; while (!job.IsCompleted && Time.time - b < 40) yield return null; said = job.IsCompleted ? job.Result : "(still going)"; }
            Say(_me.OnPogo && Vector3.Distance(Flat(_me.transform.position), Flat(P(9f))) < 2.5f, $"hopped along on it: \"{said}\", {Vector3.Distance(Flat(from), Flat(_me.transform.position)):0.0} m gone, {Vector3.Distance(Flat(_me.transform.position), Flat(P(9f))):0.0} m from where she meant to be, {(_me.OnPogo ? "still on it" : "off it")}");
            yield return Try("get_off", new JObject(), 20); Say(_me.OnToy == null && said.Contains("pogo"), $"get_off: \"{said}\""); yield return new WaitForSeconds(2.5f);

            // ---- the unicycle
            yield return Try("get_on_toy", new JObject { ["thing"] = "unicycle" }, 60); on = _me.OnUni; got = said;
            end = Time.time + 8f; while (Time.time < end && _me.OnUni) yield return null;
            Say(on && _me.OnUni && _me.UniTime > 4f, $"get_on_toy unicycle: \"{got}\"; {(_me.OnUni ? $"still up after 8 s on the spot (leaning {_me.UniPitch:0.0} forward, {_me.UniRoll:0.0} to the side)" : "off it: " + _me.LastUni)}");
            if (!_me.OnUni) { yield return new WaitForSeconds(4); yield return Try("get_on_toy", new JObject { ["thing"] = "unicycle" }, 60); }
            from = _me.transform.position; var there = P(-6f, 5f); { var job = WalkTo(new Target { name = "a place along the street", kind = "thing", point = there }, 1.5f); float b = Time.time; while (!job.IsCompleted && Time.time - b < 60) yield return null; said = job.IsCompleted ? job.Result : "(still going)"; }
            float went = Vector3.Distance(Flat(from), Flat(_me.transform.position)), off = Vector3.Distance(Flat(_me.transform.position), Flat(there));
            Say(_me.OnUni ? off < 3f : _me.LastUni.Contains("fell") && went > 1f, $"pedalled along on it: \"{said}\", {went:0.0} m gone, {off:0.0} m from where she meant to be, {(_me.OnUni ? $"still up ({_me.UniTime:0} s, {_me.UniFar:0} m in all)" : "came off: " + _me.LastUni)}");
            yield return new WaitForSeconds(_me.OnUni ? 0.5f : 4f); if (_me.OnUni) { yield return Try("get_off", new JObject(), 20); Say(_me.OnToy == null, $"get_off: \"{said}\""); }
            yield return new WaitForSeconds(2f);

            // ---- a skateboard: on it, a kickflip where she is, and a trick only a bike can do
            Put("skateboard", P(-6f, 3f)); yield return new WaitForSeconds(2.5f);
            yield return Try("ride", new JObject { ["thing"] = "skateboard" }, 60); got = said; bool onBoard = _me.OnRide && _me.Riding.kind.board;
            yield return Try("skate_trick", new JObject { ["trick"] = "tailwhip" }, 20);
            Say(onBoard && said.Contains("can't do a tailwhip"), $"on a skateboard (\"{got}\"), a tailwhip asked: \"{said}\"");
            int scoreWas = _me.SkateScore;
            yield return Try("skate_trick", new JObject { ["trick"] = "kickflip" }, 30);
            Say(onBoard && (said.Contains("you did a kickflip") && _me.OnRide && _me.SkateScore > scoreWas || said.Contains("fell off") && !_me.OnRide), $"skate_trick kickflip: \"{said}\" (still on: {_me.OnRide}, {_me.SkateScore - scoreWas} points)");
            if (_me.OnRide) { yield return Try("get_off", new JObject(), 20); Say(!_me.OnRide, $"get_off: \"{said}\""); }
            yield return new WaitForSeconds(2f);

            // ---- the helicopter hat and the plane wings, by name
            Put("hat_heli", P(-6f, 6.5f)); Put("wings_plane", P(-7.5f, 5f)); yield return new WaitForSeconds(3);
            yield return Try("wear_wings", new JObject { ["which"] = "helicopter hat" }, 40); Say(_me.Worn != null && _me.Worn.kind.heli, $"wear_wings helicopter hat: \"{said}\"");
            yield return Try("wear_wings", new JObject { ["which"] = "off" }, 40); yield return new WaitForSeconds(1.5f);
            yield return Try("wear_wings", new JObject { ["which"] = "plane wings" }, 40); Say(_me.Worn != null && _me.Worn.kind.plane, $"wear_wings plane wings: \"{said}\"");
            yield return Try("wear_wings", new JObject { ["which"] = "off" }, 40); Say(_me.Worn == null, $"wear_wings off: \"{said}\""); yield return new WaitForSeconds(1.5f);

            // ---- her own radio
            yield return Try("pocket_radio", new JObject { ["station"] = "" }, 10); bool any = _net.PocketStations().Count > 0;
            Say(any ? Media.PocketRadio.On && Perception().Contains("Your own radio is on") : said.Contains("no stations"), $"pocket_radio: \"{said}\"");
            yield return Try("pocket_radio", new JObject { ["station"] = "off" }, 10); Say(!Media.PocketRadio.On, $"pocket_radio off: \"{said}\"");

            // ---- a wild pigeon: fed from the ground, then from her hand, until it is hers
        animals:
            _me.Warp(spot + Vector3.up * 0.05f); yield return new WaitForSeconds(1.5f);
            var at = P(11f); _net.SendEnvelope(NetGame.Everyone, "tricktest", $"pigeon|{at.x.ToString(System.Globalization.CultureInfo.InvariantCulture)}|{at.y.ToString(System.Globalization.CultureInfo.InvariantCulture)}|{at.z.ToString(System.Globalization.CultureInfo.InvariantCulture)}");
            t0 = Time.time; while (!Creature.All.Any(c => c != null && c.species != null && c.species.id == "pigeon" && c.petName == null) && Time.time - t0 < 20) yield return null; yield return new WaitForSeconds(1);
            _named.Clear(); Say(Perception().Contains("a pigeon"), "she sees the wild pigeon");
            yield return Try("feed_animal", new JObject { ["animal"] = "pigeon" }, 20); Say(said.Contains("holding no food") && said.Contains("sweetcorn"), $"feed_animal with empty hands: \"{said}\"");
            for (int i = 1; i <= 4 && Pets.Mine.Count == 0; i++)
            {
                if (Hands.Instance.Held == null) { Put("food_sweetcorn", Floor(_me.transform.position + Vector3.forward * 0.8f) + Vector3.up * 0.02f); yield return new WaitForSeconds(2.5f); } _named.Clear(); Perception();
                string took = "(already in her hand)"; if (Hands.Instance.Held == null) { yield return Try("pick_up", new JObject { ["thing"] = "sweetcorn" }, 30); took = said; } bool has = Hands.Instance.Held != null;
                yield return Try("feed_animal", new JObject { ["animal"] = "pigeon" }, 110);
                Say(has && (said.Contains(" ate the ") || said.Contains("your pet now")), $"feed {i}: pick_up \"{took}\"; feed_animal \"{said}\"");
                yield return new WaitForSeconds(2f);
            }
            Say(Pets.Mine.Count == 1, $"the pigeon is her pet ({Pets.Mine.Count} pet{(Pets.Mine.Count == 1 ? ": " + Pets.Mine[0].name : "s")})");
            if (Pets.Mine.Count == 1)
            {
                yield return new WaitForSeconds(3); string was = Pets.Mine[0].name;
                yield return Try("stroke_animal", new JObject { ["animal"] = was }, 40); Say(said.Contains("stroked"), $"stroke_animal: \"{said}\"");
                yield return Try("name_pet", new JObject { ["pet"] = was, ["name"] = "Biscuit" }, 10); Say(Pets.Mine[0].name == "Biscuit", $"name_pet: \"{said}\"");
                _named.Clear(); Say(Perception().Contains("Biscuit the pigeon"), "she knows her pet by its name");
            }

            // ---- fishing
            if (only) goto finish;
            Fishing.TestQuick = true;
            if (!FishingTest.Bank(spot, out var stand, out var water)) Say(false, "no bank to fish from anywhere near");
            else
            {
                _me.Warp(stand + Vector3.up * 0.05f); yield return new WaitForSeconds(2.5f);
                Put("fishing_rod", Floor(_me.transform.position + (stand - water).normalized * 0.7f) + Vector3.up * 0.03f); yield return new WaitForSeconds(3);
                string all = "";
                for (int i = 0; i < 3 && Fishing.One.Caught == 0; i++) { yield return Try("fish", new JObject(), 200); all += (i > 0 ? " | " : "") + said; yield return new WaitForSeconds(2); }
                Say(Fishing.One.Caught >= 1 && said.Contains("caught"), $"fish ({Vector3.Distance(stand, water):0} m from the water): \"{all}\"");
                _named.Clear(); Say(Perception().Contains("holding a fishing rod"), "she knows she has a rod in her hand");
            }
        finish:
            _net.SendEnvelope(NetGame.Everyone, "tricktest", "done");
            Debug.Log("[TrickTest] companion finished: " + (bad == 0 ? "everything right" : bad + " wrong"));
        }
    }
}
