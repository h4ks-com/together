using System.Collections;
using System.Linq;
using Together.Avatars;
using Together.Build;
using Together.Net;
using UnityEngine;

namespace Together.Fly
{
    /// <summary>-tg-wingtest host|guest: all four pairs of wings, silent. The host puts each on, leaps, spreads them, climbs, flies
    /// fast, glides down, lands and takes them off; a guest says what it sees of it.</summary>
    public class WingsTest : MonoBehaviour
    {
        public static string Role() { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-tg-wingtest"); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        int _bad; string _role;
        void Say(bool ok, string s) { if (!ok) _bad++; Debug.Log($"[Wings] {_role} {(ok ? "ok" : "WRONG")}: {s}"); }

        static string Body(AvatarBody b, Wings w)
        {
            if (b == null || b.Animator == null || !b.Animator.isHuman) return "no body";
            Vector3 P(HumanBodyBones x) => b.Animator.GetBoneTransform(x).position; var root = b.transform.parent != null ? b.transform.parent : b.transform;
            var spine = P(HumanBodyBones.Head) - P(HumanBodyBones.Hips); var feet = (P(HumanBodyBones.LeftFoot) + P(HumanBodyBones.RightFoot)) / 2 - P(HumanBodyBones.Hips);
            return $"back {Vector3.Angle(spine, Vector3.up):0} degrees from upright, legs {Vector3.Angle(feet, -spine):0} off straight behind it, head {(P(HumanBodyBones.Head) - root.position).y:0.00} m up";
        }

        /// <summary>Wings as their wearer designs them (the phone's Wings app): size, reach, feathers, paint, light, ribbons, what drifts
        /// off, the way they beat; and as made again afterwards. One game, about half a minute.</summary>
        IEnumerator Looks(Together.Player.FirstPersonController me, NetGame net)
        {
            string had = WingLook.Mine; var big = StreetDoc.Home; var spot = PlanDoc.World((big.x0 + big.x1) / 2, Mathf.Min(big.y0, big.y1) - 4f, 0.05f);
            if (Physics.Raycast(spot + Vector3.up * 4, Vector3.down, out var gh, 9f, ~0, QueryTriggerInteraction.Ignore)) spot = gh.point;
            const string all = "sz:1.5|sp:1.2|fl:1.3|tp:0.5|up:1.2|lo:0.8|li:10|sw:-5|c:ff0000,00ff00,0000ff|p:bars|f:2|g:1.5|gc:ffee88|pu:twinkle|t:1|tw:0.8|ts:3|e:✨|m:2|d:swirl|w:fly|b:1.5|s:0.8|v:0.5|r:0.6|st:grand";
            var read = WingLook.Read(all); Say(read.code == all && WingLook.Read(read.code).code == all && WingLook.Read("").code == "" && WingLook.Read("sz:99|c:zz|p:nonsense|st:").code == "sz:4", $"written and read back the same: {read.code}; in words: {read.Words()}");
            foreach (var id in new[] { "wings_angel", "wings_fairy" })
            {
                WingLook.Mine = "r:1"; me.Warp(spot + Vector3.up * 0.05f); me.SetLook(90, 0); yield return null; string key = HouseLayout.NewKey();
                net.SendHandPlace(new HouseLayout.State { key = key, id = id, present = true, pos = spot + Vector3.right * 1.2f, rot = Quaternion.identity }); yield return new WaitForSeconds(0.8f);
                var w = Wings.ByKey(key); if (w == null || w.kind == null) { Say(false, id + ": can't be worn"); continue; }
                w.Use(me); yield return new WaitForSeconds(1.6f); yield return new WaitForEndOfFrame();
                float tip0 = w.TipOut, reach0 = w.Reach; Say(me.Worn == w && !w.Own && tip0 > 0.5f * w.BodyScale, $"{id} held spread on the ground, as made: tip to tip {tip0:0.00} m, root to tip {reach0:0.00} m; {w.Paint}");
                IEnumerator Now(string code) { WingLook.Mine = code; yield return new WaitForSeconds(0.25f); yield return new WaitForEndOfFrame(); }
                yield return Now("r:1|sz:2"); Say(Mathf.Abs(w.TipOut / tip0 - 2f) < 0.2f, $"twice the size: tip to tip {w.TipOut:0.00} m ({w.TipOut / tip0:0.00} times)");
                yield return Now("r:1|sp:1.5"); Say(w.TipOut / tip0 > 1.2f && w.TipOut / tip0 < 1.6f, $"half as wide again: tip to tip {w.TipOut:0.00} m ({w.TipOut / tip0:0.00} times)");
                yield return Now("r:1|fl:1.5"); float longer = w.Reach / reach0; yield return Now("r:1|fl:0.6"); Say(longer > 1.12f && w.Reach / reach0 < 0.92f && w.Off < 0.02f, $"feathers half as long again: root to tip {longer:0.00} times; at six tenths: {w.Reach / reach0:0.00} times");
                yield return Now("r:1|c:ff0000,0000ff|p:span"); int two = w.Colours; bool own = w.Own; yield return Now("r:1|c:ff0000"); Say(own && two > 4 && w.Colours >= 1 && w.Colours < two, $"painted red to blue from the body to the tips: {two} colors on its points, own materials {own}; all red: {w.Colours}");
                yield return Now("r:1|g:2"); float lit = w.Lit; bool plain = w.Colours <= 1; yield return Now("r:1"); Say(lit > 0.3f && plain && !w.Own && w.Lit == 0, $"glowing, unpainted: light {lit:0.00}; then as made again: {w.Paint}");
                if (id == "wings_angel")
                {
                    yield return Now("t:1|e:✨|st:flutter|b:1.2"); me.aiFly = true; me.aiClimb = 2f; me.aiMove = new Vector3(0, 0, 8f); yield return new WaitForSeconds(3.5f); yield return new WaitForEndOfFrame();
                    Say(me.Winging && w.Flutters && w.TipTrail != null && w.TipTrail.Long > 3f && w.Look.bits.Count == 1 && w.Flurry != null && w.Flurry.Count > 3, $"flying, fluttering at {w.BeatRate:0.0} beats a second: a ribbon {(w.TipTrail != null ? w.TipTrail.Long : 0):0.0} m long from each tip, {(w.Flurry != null ? w.Flurry.Count : 0)} emoji in the air");
                    yield return Now(""); Say(!w.Flutters && Mathf.Abs(w.BeatRate - w.kind.beat) < 0.01f, $"as made again in the air: {w.BeatRate:0.0} beats a second");
                    me.aiMove = Vector3.zero; me.aiClimb = -3f; float t0 = Time.time; while (me.Winging && Time.time - t0 < 20) yield return null; yield return new WaitForSeconds(0.5f);
                }
                me.aiFly = false; me.aiClimb = 0; me.WingsOff(); yield return new WaitForSeconds(0.6f);
                net.SendHandPlace(new HouseLayout.State { key = key, id = id, present = false }); yield return null;
            }
            WingLook.Mine = had;
            Debug.Log(_bad == 0 ? "[Wings] done: everything right" : $"[Wings] done: {_bad} wrong");
        }

        // A table with a mug on it, right where the wings stand: whoever puts them on leaves both where they are, for everybody.
        // (A friend's game used to work out by itself what goes along with a big thing somebody has hold of, and hung a whole
        // kitchen on the wings.) And dragged off by hand, the table does take its mug along, for everybody.
        const string TableKey = "P:990001_1001", MugKey = "P:990002_1002";
        static Transform Of(string key) => Placed.All.TryGetValue(key, out var p) && p != null ? p.transform : null;
        Vector3 _table0, _mug0, _on0; bool _known, _dragged, _over; float _still, _far, _slip, _letAt;
        void Beside(NetGame net)
        {
            Transform t = Of(TableKey), m = Of(MugKey); if (t == null || m == null || _over) return;
            if (!_known) { if ((m.position - t.position).magnitude > 1.5f) return; _known = true; _table0 = t.position; _mug0 = m.position; _on0 = t.InverseTransformPoint(m.position); return; }
            if (net.HeldByOther(TableKey)) { if (!_dragged) { _dragged = true; Say(_still < 0.01f, $"while they put on and flew all their wings, the table and the mug where those stood moved {_still:0.000} m at most"); } _far = Mathf.Max(_far, (t.position - _table0).magnitude); _slip = Mathf.Max(_slip, (t.InverseTransformPoint(m.position) - _on0).magnitude); _letAt = Time.time; }
            else if (!_dragged) _still = Mathf.Max(_still, (t.position - _table0).magnitude, (m.position - _mug0).magnitude);
            else if (Time.time > _letAt + 0.7f) { _over = true; float end = (t.InverseTransformPoint(m.position) - _on0).magnitude; Say(_far > 0.8f && _slip < 0.02f && end < 0.02f && m.parent == t.parent, $"they dragged the table {_far:0.00} m: the mug on it went along ({_slip:0.000} m off its place at most, {end:0.000} m when it was let go of) and is its own again"); }
        }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; _role = Role(); yield return new WaitForSeconds(9f);
            var me = Media.Radio.LocalPlayer(); var net = NetGame.Instance; NetGame.AutoWalkPaused = true; me.GetComponent<CharacterController>().enabled = true; me.aiDriven = true;
            if (_role == "guest")
            {
                float until = Time.time + 260f, told = 0; string seen = ""; bool flew = false, put = false;
                while (Time.time < until)
                {
                    yield return new WaitForEndOfFrame(); Beside(net); var o = net.Others.FirstOrDefault(); if (o == null) continue;
                    var w = Wings.ByKey(o.wingKey); if (w == null) { if (seen != "" && !put) { put = true; var last = Wings.All.FirstOrDefault(); Say(last == null || !last.Taken, $"they took them off ({seen})"); seen = ""; } continue; }
                    put = false; if (seen != w.kind.id) { seen = w.kind.id; flew = false; }
                    if (o.winging && w.Out >= 1f && w.Flat > 0.8f && !flew && Time.time > told) { flew = true; told = Time.time + 2f; Say(w.TipOut > 1.8f * w.BodyScale && w.Off < 0.02f && (seen != "wings_angel" || w.Look.code == "c:ff8fb8,ffffff|p:tips|g:0.5"), w.Report() + "; " + Body(o.body, w) + "; designed: " + (w.Look.code == "" ? "as made" : w.Look.code)); }
                }
                yield break;
            }
            if (_role == "look") { yield return Looks(me, net); yield break; }
            float wait = Time.time + 45f; while (net.Others.Count() < 1 && Time.time < wait) yield return null; yield return new WaitForSeconds(2f);
            var big = StreetDoc.Home; var spot = PlanDoc.World((big.x0 + big.x1) / 2, Mathf.Min(big.y0, big.y1) - 4f, 0.05f);
            if (Physics.Raycast(spot + Vector3.up * 4, Vector3.down, out var gh, 9f, ~0, QueryTriggerInteraction.Ignore)) spot = gh.point;
            string mine = WingLook.Mine; var stand = spot + Vector3.right * 1.2f; int guessed = 0;
            net.SendHandPlace(new HouseLayout.State { key = TableKey, id = "coffee_table_round", present = true, pos = stand, rot = Quaternion.identity }); yield return new WaitForSeconds(0.5f);
            if (Of(TableKey) != null) net.SendHandPlace(new HouseLayout.State { key = MugKey, id = "mug", present = true, pos = new Vector3(stand.x, Placed.All[TableKey].Bounds.max.y + 0.002f, stand.z), rot = Quaternion.identity }); yield return new WaitForSeconds(0.5f);
            Say(Of(TableKey) != null && Of(MugKey) != null && Player.Hands.IsHeavy(Placed.All[TableKey].Bounds), "a table with a mug on it stands where the wings will");
            foreach (var id in new[] { "wings_angel", "wings_dark", "wings_dragon", "wings_fairy" })
            {
                WingLook.Mine = id == "wings_angel" ? "c:ff8fb8,ffffff|p:tips|g:0.5" : "";      // (the one watching must see the first pair as designed)
                me.Warp(spot + Vector3.up * 0.05f); me.SetLook(90, 0); yield return null; string key = HouseLayout.NewKey(); var ware = Cooking.Wares.Get(Cooking.Wares.Home + id);
                net.SendHandPlace(new HouseLayout.State { key = key, id = id, present = true, pos = spot + Vector3.right * 1.2f, rot = Quaternion.identity }); yield return new WaitForSeconds(0.8f);
                var w = Wings.ByKey(key); if (w == null || w.kind == null) { Say(false, id + ": can't be worn"); continue; }
                { var over = new System.Collections.Generic.List<(Placed p, Transform parent)>(); Player.Hands.TakeRiders(w.placed, over); foreach (var (p, parent) in over) { p.transform.SetParent(parent, true); if (p.key == MugKey) guessed++; } }
                var b = w.placed.Bounds; string word = w.Word(me); w.Use(me); yield return new WaitForSeconds(0.8f); yield return new WaitForEndOfFrame();
                Say(me.Worn == w && word == "put on" && w.Off < 0.02f, $"{ware?.name} at {Cooking.Food.Money(ware?.price ?? 0)}, {b.size.y:0.00} m high on their stand; \"{word}\": {w.Report()}");
                // up
                me.aiFly = true; me.aiClimb = 3f; me.aiMove = Vector3.zero; float wide = 0, small = 9, lo = 9, hi = -9, y0 = me.transform.position.y; float t0 = Time.time; var sw = new System.Diagnostics.Stopwatch();
                while (Time.time - t0 < 6f) { yield return new WaitForEndOfFrame(); if (Time.time - t0 > 1.5f) { if (w.Going < -0.7f) wide = Mathf.Max(wide, w.Reach); if (w.Going > 0.7f) small = Mathf.Min(small, w.Reach); var m = System.Text.RegularExpressions.Regex.Match(w.Report(), @"out, (-?[\d.]+) up"); if (m.Success) { float h = float.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture); lo = Mathf.Min(lo, h); hi = Mathf.Max(hi, h); } } }
                Say(me.Winging && me.transform.position.y - y0 > 10f && w.TipOut > (w.kind.flutter ? 1.2f : 1.5f) * w.BodyScale, $"hovering up {me.transform.position.y - y0:0.0} m in 6 s; wearer {w.BodyScale:0.00} of a grown-up; {w.Report()}; its tip beats between {lo:0.00} and {hi:0.00} m; {Body(net.MyBody, w)}");
                float part = small / Mathf.Max(wide, 0.01f); Say(w.kind.flutter ? part > 0.9f : part > 0.5f && part < 0.75f, $"a beat: {wide:0.00} m from root to tip pushing down, {small:0.00} m coming up ({part * 100:0} %)");
                // fast, round and round
                me.aiClimb = 0; me.aiMove = new Vector3(0, 0, 12f); t0 = Time.time; lo = 9; hi = -9;
                while (Time.time - t0 < 6f) { me.SetLook(me.transform.eulerAngles.y + 25f * Time.deltaTime * 2, 0); yield return new WaitForEndOfFrame(); if (Time.time - t0 > 3f) { var m = System.Text.RegularExpressions.Regex.Match(w.Report(), @"up, (-?[\d.]+) back"); if (m.Success) { float h = float.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture); lo = Mathf.Min(lo, h); hi = Mathf.Max(hi, h); } } }
                string body = Body(net.MyBody, w); Say(w.Flat > 0.9f && (net.MyBody == null || net.MyBody.FlyTilt > 60f), $"fast: {w.Report()}; its tip beats between {lo:0.00} and {hi:0.00} m; {body}");
                // down
                me.aiMove = Vector3.zero; me.aiClimb = -2.5f; t0 = Time.time; while (me.Winging && Time.time - t0 < 60) yield return null; yield return new WaitForSeconds(1.5f); yield return new WaitForEndOfFrame();
                Say(!me.Winging && w.Out == 0 && me.transform.position.y - y0 < 8f, $"down on their feet in {Time.time - t0 - 1.5f:0} s at {me.transform.position}; {Body(net.MyBody, w)}");
                me.WingsOff(); yield return new WaitForSeconds(1.2f);
                Say(me.Worn == null && !w.Taken && (HouseLayout.Current(key).pos - w.transform.position).magnitude < 0.02f && Vector3.Angle(w.transform.up, Vector3.up) < 1f, "off again, on their stand");
                net.SendHandPlace(new HouseLayout.State { key = key, id = id, present = false }); yield return null;
            }
            WingLook.Mine = mine;
            Say(guessed > 0, $"the mug was within the wings as they stood, {guessed} of 4 times (so a game that guesses would have taken it)");
            if (Of(TableKey) != null && Of(MugKey) != null)
            {
                var from = Of(TableKey).position; me.Warp(stand + Vector3.left * 1.1f + Vector3.up * 0.05f); me.SetLook(90, 0); yield return new WaitForSeconds(0.6f); Player.Hands.Instance.TestHold(Placed.All[TableKey]); yield return new WaitForSeconds(0.5f);
                me.aiMove = new Vector3(0, 0, -1.4f); yield return new WaitForSeconds(3f); me.aiMove = Vector3.zero; yield return new WaitForSeconds(0.8f); Player.Hands.Instance.TestLet(); yield return new WaitForSeconds(2.5f);
                Say((Of(TableKey).position - from).magnitude > 0.8f, $"dragged the table {(Of(TableKey).position - from).magnitude:0.00} m");
            }
            Debug.Log(_bad == 0 ? "[Wings] done: everything right" : $"[Wings] done: {_bad} wrong");
        }
    }
}
