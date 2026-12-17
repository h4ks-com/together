using System.Collections;
using System.Linq;
using Together.Build;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Fly
{
    /// <summary>-tg-worntest host|guest: what is worn stays unseen and out of everybody's hands, whatever was going on when it was put
    /// on (just dropped, hidden by build mode, in somebody's hand), for shoes, gloves and wings; silent. The host wears, the guest watches.</summary>
    public class WornTest : MonoBehaviour
    {
        public static string Role() { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-tg-worntest"); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        int _bad; string _role, _told; void Say(bool ok, string s) { if (!ok) _bad++; Debug.Log($"[Worn] {_role} {(ok ? "ok" : "WRONG")}: {s}"); }
        static Placed P(string k) => k != null && Placed.All.TryGetValue(k, out var p) ? p : null;
        static string State(Placed p) => p == null ? "gone" : $"{(p.GetComponentsInChildren<Renderer>().Any(r => r.enabled) ? "SEEN" : "unseen")}, {(p.GetComponentsInChildren<Collider>().Any(c => c.enabled) ? "SOLID" : "not solid")}, {(p.GetComponent<Rigidbody>() != null ? "FALLING" : "still")}, {(Hands.CanTake(p) ? "CAN BE TAKEN" : "can't be taken")}";
        static bool Right(Placed p) => State(p) == "unseen, not solid, still, can't be taken";
        IEnumerator Until(System.Func<bool> so, float s) { float b = Time.time; while (!so() && Time.time - b < s) yield return null; }
        void Tell(string s) => NetGame.Instance.SendEnvelope(NetGame.Everyone, "worntest", s);

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; _role = Role(); yield return new WaitForSeconds(9f); var me = Media.Radio.LocalPlayer(); var net = NetGame.Instance; NetGame.AutoWalkPaused = true; me.GetComponent<CharacterController>().enabled = true; me.aiDriven = true;
            net.EnvelopeReceived += (f, k, t, _) => { if (k == "worntest") _told = t; }; yield return Until(() => net.Others.Any(), 60); var h = StreetDoc.Home; var spot = PlanDoc.World((h.x0 + h.x1) / 2, Mathf.Min(h.y0, h.y1) - 9f, 0.4f);
            if (_role == "guest") { me.Warp(spot + Vector3.right * 2.5f); yield return Guest(); Debug.Log("[Worn] guest finished: " + (_bad == 0 ? "everything right" : _bad + " wrong")); yield break; }
            me.Warp(spot); yield return new WaitForSeconds(4f);
            foreach (string id in new[] { "shoes_comet", "gloves_comet", "wings_dark" })
            {
                void Off() { if (id.StartsWith("shoes")) me.ShoesOff(); else if (id.StartsWith("gloves")) me.GlovesOff(); else me.WingsOff(); } bool On() => me.Feet != null || me.Gloved != null || me.Worn != null;
                bool wings = id.StartsWith("wings"); string Not(Placed p) { var s = State(p); return wings ? s.Replace("SEEN", "unseen") : s; }      // (wings are seen on a back)
                string key = HouseLayout.NewKey(); var at = me.transform.position + Vector3.right * 0.9f; net.SendHandPlace(new HouseLayout.State { key = key, id = id, present = true, pos = at, rot = Quaternion.identity }); yield return new WaitForSeconds(1f); var p = P(key);
                // put on while it is still falling from my hand
                Hands.Instance.TestDrop(p); yield return null; p.GetComponent<IUsable>().Use(me); yield return new WaitForSeconds(1f); Tell(id + "|dropped|" + key); yield return new WaitForSeconds(7f);
                Say(On() && Not(p) == "unseen, not solid, still, can't be taken", $"{id}, put on as it fell: {State(p)}"); yield return new WaitForSeconds(2f); Off(); yield return new WaitForSeconds(1f);
                Say(!On() && State(p) == "SEEN, SOLID, still, CAN BE TAKEN", $"{id}, off again: {State(p)}"); Tell(id + "|off|" + key); yield return new WaitForSeconds(1.5f);
                // put on while the other one's build mode has it hidden
                net.SendHandPlace(new HouseLayout.State { key = key, id = id, present = true, pos = me.transform.position + Vector3.up * 14f, rot = Quaternion.identity }); yield return new WaitForSeconds(0.5f); _told = null; Tell(id + "|build|" + key); yield return Until(() => _told == "hidden", 8f);
                p.GetComponent<IUsable>().Use(me); yield return new WaitForSeconds(1f); _told = null; Tell(id + "|wear|" + key); yield return Until(() => _told == "shown", 10f); yield return new WaitForSeconds(1f); Off(); yield return new WaitForSeconds(1f); Tell(id + "|off|" + key); yield return new WaitForSeconds(1.5f);
                // put on out of the other one's hand
                _told = null; Tell(id + "|hold|" + key); yield return Until(() => _told == "held", 8f); Say(!On(), "in their hand"); p.GetComponent<IUsable>().Use(me); yield return new WaitForSeconds(0.5f); Say(!On(), $"{id} can't be put on while they hold it"); Tell(id + "|let|" + key); yield return new WaitForSeconds(0.6f);
                p.GetComponent<IUsable>().Use(me); yield return new WaitForSeconds(0.8f); bool on = On(); if (on) Tell(id + "|dropped|" + key); yield return new WaitForSeconds(9f); Say(!on || Not(p) == "unseen, not solid, still, can't be taken", $"{id}, as they let it fall ({(on ? "put on" : "not yet free")}): {State(p)}"); if (On()) Off(); yield return new WaitForSeconds(1f);
                var gone = HouseLayout.Current(key); gone.present = false; HouseLayout.Apply(gone, true); yield return new WaitForSeconds(0.5f);
            }
            Tell("end"); Debug.Log("[Worn] done: " + (_bad == 0 ? "everything right" : _bad + " wrong"));
        }

        IEnumerator Guest()
        {
            float until = Time.time + 260f; while (Time.time < until)
            {
                yield return null; if (_told == null) continue; var t = _told.Split('|'); _told = null; if (t[0] == "end") yield break; if (t.Length < 3) continue; string id = t[0]; var p = P(t[2]); bool wings = id.StartsWith("wings");
                const string want = "unseen, not solid, still, can't be taken"; string Now() { var s = State(p); return wings ? s.Replace("SEEN", "unseen") : s; }
                switch (t[1])
                {
                    case "dropped": { float b = Time.time; string worst = null; int n = 0; while (Time.time - b < 7.5f) { if (Now() != want) { n++; worst = State(p); } yield return null; } Say(n < 3, $"{id} on them, put on as it fell: {(n < 3 ? State(p) : worst + $" for {n} frames")}"); break; }
                    case "off": Say(State(p) == "SEEN, SOLID, still, CAN BE TAKEN", $"{id}, they took it off: {State(p)}"); break;
                    case "build": BuildMode.Instance.TestCutaway(true); yield return null; Debug.Log("[Worn] guest: with build mode on: " + State(p)); Tell("hidden"); break;
                    case "wear": BuildMode.Instance.TestCutaway(false); yield return new WaitForSeconds(0.5f); Say(Now() == want, $"{id} on them, and I leave build mode: {State(p)}"); Tell("shown"); break;
                    case "hold": Hands.Instance.TestHold(p); yield return new WaitForSeconds(0.5f); Tell("held"); break;
                    case "let": Hands.Instance.TestLet(); break;
                }
            }
        }
    }
}
