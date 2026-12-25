using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Together.Fly;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Build
{
    /// <summary>
    /// -tg-lifttest: each kind of lift put into a copy of the house's plan (never saved), built, and ridden by the test's
    /// own player: called, walked into, sent to another floor and ridden there; the car's start, travel and stop measured
    /// (speed, how gently it gathers and loses speed, how level it stops); the player kept on its floor all the way; doors
    /// that must not shut on somebody standing in them; a box and a loose thing carried along; the cage's gate, which
    /// must keep it from moving while open; the lock; the alarm. For the glass lift outside, that its doorway goes
    /// through the house's wall. Silent, nothing saved.
    /// </summary>
    public class LiftTest : MonoBehaviour
    {
        public static string Role() => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-lifttest") >= 0 ? "on" : null;
        static void Log(string s) => Debug.Log("[LiftTest] " + s);
        int _good, _bad;
        void Say(bool ok, string s) { if (ok) _good++; else _bad++; Log((ok ? "ok: " : "WRONG: ") + s); }

        FirstPersonController _me;
        CharacterController _cc;

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false;
            Application.targetFrameRate = 60;
            float t0 = Time.realtimeSinceStartup;
            while (!Together.Town.Town.Ready && Time.realtimeSinceStartup - t0 < 180) yield return null;
            yield return new WaitForSeconds(5f);
            _me = Media.Radio.LocalPlayer();
            NetGame.AutoWalkPaused = true;
            _me.aiDriven = true;
            _cc = _me.GetComponent<CharacterController>();
            FloorNames();
            string only = System.Environment.GetCommandLineArgs().SkipWhile(a => a != "-tg-liftkind").Skip(1).FirstOrDefault();
            foreach (var kind in new[] { "steel", "glass", "cage", "home", "glass-outside" })
            {
                if (only != null && only != kind) continue;
                yield return Kind(kind);
            }
            Log($"done: {_good} right, {_bad} wrong");
        }

        /// <summary>Somewhere this kind of lift can go in the plan, between two storeys or more.</summary>
        public static PlanDoc.Lift Find(PlanDoc d, string kind, bool outside)
        {
            string k = kind;
            var stOk = d.storeys.Where(s => !s.name.StartsWith("Attic")).ToList();
            float S = PlanDoc.Lift.Size(k);
            int n = 0;
            for (int a = 0; a + 1 < d.storeys.Count; a++)
            {
                var from = d.storeys[a];
                if (outside && d.Underground(from)) continue;
                // the most storeys it can serve from here, tried first
                for (int b = d.storeys.Count - 1; b > a; b--)
                {
                    var to = d.storeys[b];
                    foreach (var r in d.RoomsOn(from.id).Where(r => !r.Outdoor).OrderByDescending(r => r.W * r.D))
                    {
                        if (!outside)
                        {
                            for (float x = r.x0 + S / 2 + 0.1f; x <= r.x1 - S / 2 - 0.1f; x += 0.5f)
                                for (float y = r.y0 + S / 2 + 0.1f; y <= r.y1 - S / 2 - 0.1f; y += 0.5f)
                                    foreach (char c in "SNEW")
                                    {
                                        var l = new PlanDoc.Lift { id = "lift_test", from = from.id, to = to.id, x = x, y = y, kind = k, music = "off" };
                                        foreach (var s in d.Served(l)) l.doors[s.id] = c;
                                        d.lifts.Add(l);
                                        string p = PlanOps.LiftProblem(d, l);
                                        d.lifts.Remove(l);
                                        if (++n > 40000) return null;
                                        if (p == null && !BuildMode.InShaft(d, l).Any()) return l;      // (as the editor allows: nothing of hers where it goes)
                                    }
                        }
                        else
                            foreach (char side in "NSEW")
                                foreach (var (sa, sb) in d.OutsideStretches(r, side))
                                    for (float along = sa + 0.7f; along <= sb - 0.7f; along += 0.4f)
                                    {
                                        bool ns = side == 'N' || side == 'S';
                                        float line = r.Side(side), out1 = side == 'N' || side == 'E' ? 1f : -1f;
                                        float off = line + out1 * (PlanDoc.OutWall + S / 2 + 0.05f);
                                        var l = new PlanDoc.Lift { id = "lift_test", from = from.id, to = to.id, x = ns ? along : off, y = ns ? off : along, kind = "glass", music = "off" };
                                        BuildMode.SnapToWall(d, l, from.id);
                                        d.lifts.Add(l);
                                        string p = PlanOps.LiftProblem(d, l);
                                        d.lifts.Remove(l);
                                        if (++n > 40000) return null;
                                        if (p == null && !BuildMode.InShaft(d, l).Any()) return l;
                                    }
                    }
                }
            }
            return null;
        }

        /// <summary>Floors are counted from the street (First floor at street level), and a plan saved when they were
        /// counted from Ground is carried over when it is read, once, leaving the names somebody typed.</summary>
        void FloorNames()
        {
            Say(Floors.Name(0) == "First floor" && Floors.Name(1) == "Second floor" && Floors.Name(9) == "Tenth floor" && Floors.Name(12) == "13th floor", $"floors are counted from the street: {Floors.Name(0)}, {Floors.Name(1)}, {Floors.Name(9)}, {Floors.Name(12)}");
            string S(string n) => Floors.Short(new PlanDoc.Storey { name = n });
            string shorts = string.Join(" ", new[] { "First floor", "Second floor", "Eighth floor", "13th floor", "Basement", "Lower basement", "Basement level 3", "Attic", "Upstairs", "Ground floor" }.Select(S));
            Say(shorts == "1 2 8 13 B B2 B3 A U G", $"what the buttons say for First, Second, Eighth, 13th, Basement, Lower basement, Basement level 3, Attic, Upstairs and a floor somebody named Ground: {shorts}");
            // a house saved before: a basement, Ground, First, a floor somebody renamed, Third; rooms named after their floors and not
            string old = "{\"shaft\":[0,0,0,0],\"shaftStoreys\":0,\"next\":9,\"storeys\":[{\"id\":\"B\",\"name\":\"Basement\",\"z\":-3.1,\"h\":2.8},{\"id\":\"S0\",\"name\":\"Ground floor\",\"z\":0,\"h\":2.8},{\"id\":\"S1\",\"name\":\"First floor\",\"z\":3.1,\"h\":2.8},{\"id\":\"S2\",\"name\":\"Guests\",\"z\":6.2,\"h\":2.8},{\"id\":\"S3\",\"name\":\"Third floor\",\"z\":9.3,\"h\":2.8}],"
                + "\"rooms\":[{\"id\":\"R1\",\"name\":\"Ground floor\",\"storey\":\"S0\",\"rect\":[0,0,4,4]},{\"id\":\"R2\",\"name\":\"First floor\",\"storey\":\"S1\",\"rect\":[0,0,4,4]},{\"id\":\"R3\",\"name\":\"First floor\",\"storey\":\"S0\",\"rect\":[4,0,8,4]},{\"id\":\"R4\",\"name\":\"Kitchen\",\"storey\":\"S1\",\"rect\":[4,0,8,4]}],\"openings\":[],\"stairs\":[],\"hatches\":[]}";
            var d = PlanDoc.FromJson(old);
            string names = string.Join(", ", d.storeys.Select(s => s.name)), rooms = string.Join(", ", d.rooms.Select(r => r.name));
            Say(names == "Basement, First floor, Second floor, Guests, Fourth floor", $"a house saved with Ground, First, a renamed floor and Third above a basement reads as: {names}");
            Say(rooms == "First floor, Second floor, First floor, Kitchen", $"its rooms named after their floors go with them, and a room with another floor's name or its own is left: {rooms}");
            var again = PlanDoc.FromJson(d.ToJson());
            Say(string.Join(", ", again.storeys.Select(s => s.name)) == names && string.Join(", ", again.rooms.Select(r => r.name)) == rooms, "saved and read again nothing moves on a second time");
            again.storeys[1].name = "Ground floor"; var typed = PlanDoc.FromJson(again.ToJson());
            Say(typed.storeys[1].name == "Ground floor", $"a floor somebody names Ground floor themselves now keeps the name ({typed.storeys[1].name})");
            var grown = PlanDoc.FromJson(d.ToJson()); string no = PlanOps.AddStorey(grown);
            Say(no == null && grown.storeys[grown.storeys.Count - 1].name == "Fifth floor", $"a story added on top of the four at and above the street is the {grown.storeys[grown.storeys.Count - 1].name}{(no != null ? " (" + no + ")" : "")}");
            Say(Together.Town.Opened.StoreyName(0) == "First floor" && Together.Town.Opened.StoreyName(5) == "Sixth floor", $"a town building's floors: {Together.Town.Opened.StoreyName(0)} at the street, {Together.Town.Opened.StoreyName(5)} five up");
        }

        IEnumerator Kind(string kind)
        {
            bool outside = kind == "glass-outside";
            string k = outside ? "glass" : kind;
            var d = YourHouse.Editable();
            d.lifts.Clear();
            var l = Find(d, k, outside);
            if (l == null) { Say(false, $"{kind}: nowhere in this house's plan it can go"); yield break; }
            d.lifts.Add(l);
            Log($"{kind}: at ({l.x:0.00}, {l.y:0.00}), from the {d.StoreyOf(l.from).name} to the {d.StoreyOf(l.to).name}, doors {string.Join(" ", d.Served(l).Select(s => s.id + ":" + l.DoorOn(s.id)))}{(d.Outside(l) ? ", outside" : "")}; the plan says: {PlanOps.LiftProblem(d, l) ?? "fine"}");
            // saved and read back as the plan is
            var back = PlanDoc.FromJson(d.ToJson());
            var lb = back.lifts.FirstOrDefault();
            Say(lb != null && lb.kind == l.kind && lb.from == l.from && lb.to == l.to && Mathf.Abs(lb.x - l.x) < 0.01f && lb.doors.Count == l.doors.Count, $"{kind}: kept in the plan's file ({(lb != null ? lb.kind + " " + lb.from + "-" + lb.to : "missing")})");
            HouseBuilder.Show(d, true);
            yield return null; yield return null;
            var car = LiftCar.All.FirstOrDefault(c => c != null && c.plan != null && c.plan.id == l.id);
            if (car == null) { Say(false, $"{kind}: not built"); yield break; }
            var root = car.transform;
            int models = root.GetComponentsInChildren<Transform>(true).Count(t => t.name.StartsWith("lift_"));
            int cols = root.GetComponentsInChildren<Collider>(true).Length;
            Log($"{kind}: built: {car.Stops} stops, {car.Buttons.Count} buttons, {root.GetComponentsInChildren<LiftDisplay>(true).Length} displays, {cols} colliders, {models} modeled parts{(models == 0 ? " (all stand-ins)" : "")}");
            var spec = car.spec;
            if (models > 0)
            {
                // the models the right way up, round and out: the car's floor tops out at the floor; its front's door
                // sill and the door motor stand out of the car (+z); the home lift's motor is over the side its doors
                // slide to (+x), which a mirrored model would put the other side
                Bounds? Local(string id)
                {
                    var t = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == id);
                    if (t == null || t.parent == null) return null;
                    Bounds? b = null;
                    foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                    {
                        var w = r.bounds;
                        for (int i = 0; i < 8; i++)
                        {
                            var c = t.parent.InverseTransformPoint(new Vector3((i & 1) == 0 ? w.min.x : w.max.x, (i & 2) == 0 ? w.min.y : w.max.y, (i & 4) == 0 ? w.min.z : w.max.z));
                            if (b == null) b = new Bounds(c, Vector3.zero); else { var bb = b.Value; bb.Encapsulate(c); b = bb; }
                        }
                    }
                    return b;
                }
                string mk = spec.kind;
                var fl = Local($"lift_{mk}_floor");
                var fr = Local($"lift_{mk}_front");
                Say(fl != null && Mathf.Abs(fl.Value.max.y) < 0.006f && fl.Value.min.y < -0.12f, $"{kind}: the modeled floor's top is at the car's floor ({(fl != null ? $"{fl.Value.max.y * 100:0.0} cm, its underside {fl.Value.min.y * 100:0} cm" : "no model")})");
                // (out of the car: the door motor 7.5 cm, the cage's brass threshold 5 cm; inside: the panels and
                // handrail 5.4 cm, the home lift's skirting 6, the cage's wainscot rail 7.8)
                float outTo = mk == "cage" ? 0.05f : 0.075f, inTo = mk == "cage" ? -0.078f : mk == "home" ? -0.06f : -0.054f;
                Say(fr != null && Mathf.Abs(fr.Value.max.z - outTo) < 0.006f && Mathf.Abs(fr.Value.min.z - inTo) < 0.006f, $"{kind}: the modeled front's sill and door gear face out of the car ({(fr != null ? $"{fr.Value.min.z * 100:0.0} to {fr.Value.max.z * 100:0.0} cm; modeled {inTo * 100:0.0} to {outTo * 100:0.0}" : "no model")})");
                if (mk == "home")
                    Say(fr != null && fr.Value.max.x > -fr.Value.min.x + 0.1f, $"{kind}: the door motor is over the side the doors slide to, not mirrored ({(fr != null ? $"{fr.Value.min.x * 100:0} to {fr.Value.max.x * 100:0} cm" : "no model")})");
            }
            yield return new WaitForSeconds(1f);

            int top = car.Stops - 1;
            // ---- call it at the bottom (it starts there): its doors open
            Stand(car.WaitPoint(0));
            yield return new WaitForSeconds(0.6f);
            if (spec.gate)
            {
                Say(!car.Open, $"{kind}: the gate is shut to start with");
                car.PressGate(car.HallGate(0), _me);
                yield return new WaitForSeconds(spec.doorTime + 0.4f);
                Say(car.Open && car.DoorOpen > 0.97f, $"{kind}: pulled open from the landing ({car.DoorOpen:0.00})");
            }
            else
            {
                Press(car, LiftButton.Act.Call, 0);
                float tw = Time.time;
                while (Time.time - tw < spec.doorTime + 2f && car.DoorOpen < 0.99f) yield return null;
                Say(car.DoorOpen > 0.99f, $"{kind}: the call at its own floor opened the doors in {Time.time - tw:0.0} s");
            }
            // ---- walk in
            yield return WalkTo(car.InsidePoint(0), 6f);
            Say(car.InCar(_me.transform.position), $"{kind}: walked in ({Plan(_me.transform.position)})");
            // ---- things to carry: a loose box on the floor, and a placed one
            // (in the back corners, clear of the player)
            var outw = Dir(car, 0); var across = Vector3.Cross(Vector3.up, outw);
            float inner = spec.inner / 2f;
            var loose = GameObject.CreatePrimitive(PrimitiveType.Cube); loose.name = "LiftTest loose box"; loose.transform.localScale = Vector3.one * 0.2f;
            loose.transform.position = car.Car.position + across * (inner - 0.14f) - outw * (inner - 0.14f) + Vector3.up * 0.12f; var rb = loose.AddComponent<Rigidbody>(); rb.mass = 2f;
            var placed = GameObject.CreatePrimitive(PrimitiveType.Cube); placed.name = "LiftTest placed box"; placed.transform.localScale = Vector3.one * 0.2f;
            placed.transform.position = car.Car.position - across * (inner - 0.14f) - outw * (inner - 0.14f) + Vector3.up * 0.1f; var pl = placed.AddComponent<Placed>(); pl.Register("P:lifttest_" + kind); pl.catalogueId = "lifttest_box";
            yield return WalkTo(car.Car.position + outw * 0.1f, 3f);
            yield return new WaitForSeconds(1f);
            float looseUp = loose.transform.position.y - car.Car.position.y, placedUp = placed.transform.position.y - car.Car.position.y;

            // ---- the cage won't go with its gate open
            if (spec.gate)
            {
                Press(car, LiftButton.Act.Go, top);
                yield return new WaitForSeconds(4f);
                Say(!car.Moving && car.At == 0, $"{kind}: pressed {car.NameOf(top)} with the gate open: it stays ({(car.Moving ? "MOVING" : "still")})");
                car.PressGate(car.CarGate(0), _me);
            }
            else Press(car, LiftButton.Act.Go, top);
            // ---- the ride
            float pressedAt = Time.time, setOff = -1f, arrived = -1f;
            float y0 = car.Car.position.y, maxV = 0f, maxA = 0f, worstOff = 0f, firstA = 0f;
            string worstAt = "";
            bool stayedIn = true;
            // (speed and its change measured on the room's clock, a tenth of a second at a time)
            double lastT = Craft.Now; float lastY = y0, lastV = 0f; bool haveV = false;
            while (Time.time - pressedAt < 120f)
            {
                yield return null;
                float y = car.Car.position.y;
                if (setOff < 0 && Mathf.Abs(y - y0) > 0.002f) setOff = Time.time;
                if (setOff > 0)
                {
                    double now = Craft.Now;
                    if (now - lastT >= 0.1)
                    {
                        float v = (float)((y - lastY) / (now - lastT));
                        if (haveV) { float a = (float)((v - lastV) / (now - lastT)); if (firstA == 0f) firstA = Mathf.Abs(a); maxA = Mathf.Max(maxA, Mathf.Abs(a)); }
                        maxV = Mathf.Max(maxV, Mathf.Abs(v));
                        lastV = v; haveV = true; lastT = now; lastY = y;
                    }
                    float off = Mathf.Abs(_me.transform.position.y - y);
                    if (off > worstOff) { worstOff = off; worstAt = $"{y - y0:0.00} m up, player {_me.transform.position.y - y:+0.00;-0.00} m, {(_cc.isGrounded ? "on the ground" : "in the air")}, frame {Time.deltaTime * 1000f:0} ms"; }
                    if (!car.InCar(_me.transform.position)) stayedIn = false;
                }
                else { lastT = Craft.Now; lastY = y; }
                if (setOff > 0 && !car.Moving) { arrived = Time.time; break; }
            }
            float D = Mathf.Abs(car.Car.position.y - y0);
            Say(setOff > 0, $"{kind}: set off {(setOff > 0 ? (setOff - pressedAt).ToString("0.0") + " s after the button (the doors shutting first)" : "NEVER")}");
            Say(arrived > 0 && car.At == top, $"{kind}: arrived at the {car.NameOf(car.At)} after {(arrived > 0 ? (arrived - setOff).ToString("0.0") : "?")} s ({D:0.00} m; the plan for it {spec.Takes(D):0.0} s)");
            Say(maxV <= spec.speed * 1.08f + 0.02f && maxV > spec.speed * 0.5f, $"{kind}: top speed {maxV:0.00} m/s (its own {spec.speed:0.00})");
            float easeA = spec.speed * Mathf.PI / (2f * spec.ease);
            Say(maxA <= easeA * 1.3f + 0.05f, $"{kind}: gathered and lost speed gently: at most {maxA:0.00} m/s² (smooth ease {easeA:0.00}); the first moment {firstA:0.00}");
            Say(stayedIn && worstOff < 0.06f, $"{kind}: the player rode in it all the way{(stayedIn ? "" : " (NOT: got out)")}, {worstOff * 100f:0.0} cm off its floor at worst ({worstAt})");
            var stopSt = car.served[top];
            float level = car.Car.position.y - car.transform.TransformPoint(new Vector3(0, stopSt.z, 0)).y;
            Say(Mathf.Abs(level) < 0.005f, $"{kind}: stopped level with the {stopSt.name}'s floor ({level * 1000f:0} mm)");
            Say(Mathf.Abs(loose.transform.position.y - car.Car.position.y - looseUp) < 0.08f, $"{kind}: the loose box came too ({(loose.transform.position.y - car.Car.position.y - looseUp) * 100f:0} cm from where it sat)");
            Say(Mathf.Abs(placed.transform.position.y - car.Car.position.y - placedUp) < 0.02f, $"{kind}: the placed box came too ({(placed.transform.position.y - car.Car.position.y - placedUp) * 100f:0} cm)");
            var disp = root.GetComponentsInChildren<LiftDisplay>(true).Where(x => x.text != null).Select(x => x.text.text).Distinct().ToList();
            if (disp.Count > 0) Say(disp.All(t => t == HouseBuilder.ShortOf(stopSt)), $"{kind}: the displays say {string.Join(",", disp)} (here: {HouseBuilder.ShortOf(stopSt)})");

            // ---- out, through doors that are open (or a gate pulled open)
            if (spec.gate)
            {
                yield return new WaitForSeconds(1f);
                Say(!car.Open, $"{kind}: the gate stays shut till pulled");
                car.PressGate(car.CarGate(top), _me);
                yield return new WaitForSeconds(spec.doorTime + 0.3f);
            }
            else
            {
                float tw = Time.time;
                while (Time.time - tw < spec.doorTime + 1.5f && car.DoorOpen < 0.99f) yield return null;
            }
            Say(car.DoorOpen > 0.99f, $"{kind}: open at the {car.NameOf(top)}");

            // ---- the doors don't shut on somebody standing in them
            if (!spec.gate)
            {
                Stand(car.LandingPoint(top) - Dir(car, top) * 0.05f);
                yield return new WaitForSeconds(0.3f);
                Press(car, LiftButton.Act.Close, 0);
                yield return new WaitForSeconds(spec.dwell + spec.doorTime + 2f);
                Say(car.DoorOpen > 0.9f, $"{kind}: somebody in the doorway: close pressed and {spec.dwell + spec.doorTime + 2f:0} s gone, still open ({car.DoorOpen:0.00})");
                yield return WalkTo(car.WaitPoint(top) + Dir(car, top) * 0.6f, 5f);
                Log($"{kind}: stepped away to {Vector3.Distance(Flat(_me.transform.position), Flat(car.LandingPoint(top))):0.00} m from the doorway");
                float tc = Time.time;
                while (Time.time - tc < spec.dwell + spec.doorTime + 4f && car.DoorOpen > 0.001f) yield return null;
                Say(car.DoorOpen < 0.01f, $"{kind}: shut {Time.time - tc:0.0} s after they stepped away");
                // shutting, and somebody steps in: they open again
                Press(car, LiftButton.Act.Call, top);
                float to2 = Time.time;
                while (Time.time - to2 < spec.doorTime + 1f && car.DoorOpen < 0.99f) yield return null;
                Stand(car.WaitPoint(top) + Dir(car, top) * 0.6f);
                float tw2 = Time.time;
                while (Time.time - tw2 < spec.dwell + 3f && !(car.DoorOpen < 0.6f && !car.Open)) yield return null;
                Stand(car.LandingPoint(top) - Dir(car, top) * 0.05f);
                float low = car.DoorOpen;
                yield return new WaitForSeconds(spec.doorTime + 0.5f);
                Say(car.DoorOpen > low + 0.2f && car.Open, $"{kind}: stepped in while they were shutting ({low:0.00} open): they opened again ({car.DoorOpen:0.00})");
                Stand(car.WaitPoint(top) + Dir(car, top) * 0.6f);
            }
            else
            {
                // the gate won't be pulled shut on someone in the gateway
                Stand(car.LandingPoint(top) - Dir(car, top) * 0.05f);
                yield return new WaitForSeconds(0.3f);
                car.PressGate(car.HallGate(top), _me);
                yield return new WaitForSeconds(spec.doorTime + 0.5f);
                Say(car.Open, $"{kind}: the gate isn't pulled shut on somebody in the gateway");
                Stand(car.WaitPoint(top) + Dir(car, top) * 0.6f);
                yield return new WaitForSeconds(0.3f);
                car.PressGate(car.HallGate(top), _me);
                yield return new WaitForSeconds(spec.doorTime + 0.5f);
                Say(!car.Open, $"{kind}: pulled shut from the landing once clear");
            }

            // ---- the lock: calls go unanswered; then unlocked
            car.AskLock();
            Press(car, LiftButton.Act.Call, 0);
            yield return new WaitForSeconds(3f);
            Say(car.Locked && !car.Moving && car.At == top && car.Wanted == 0, $"{kind}: locked, a call from the {car.NameOf(0)} is not answered");
            car.AskLock();
            Press(car, LiftButton.Act.Call, 0);
            float tl = Time.time;
            while (Time.time - tl < 4f && !car.Moving) yield return null;
            Say(!car.Locked && (car.Moving || car.At == 0), $"{kind}: unlocked, it answers the call");
            float tb = Time.time;
            while (Time.time - tb < 90f && (car.Moving || car.At != 0)) yield return null;
            Say(car.At == 0 && !car.Moving, $"{kind}: went back down empty, {Time.time - tb:0.0} s");
            // ---- the alarm
            Press(car, LiftButton.Act.Alarm, 0);
            yield return null;
            Say(Craft.Now - car.AlarmAt < 2.0, $"{kind}: the alarm bell rang");
            // ---- the glass lift outside: its doorway is through the house's wall
            if (outside)
            {
                int stop = 0;
                if (car.spec.gate) { }
                else
                {
                    Press(car, LiftButton.Act.Call, stop);
                    float tw = Time.time;
                    while (Time.time - tw < 4f && car.DoorOpen < 0.99f) yield return null;
                }
                var from = car.WaitPoint(stop) + Dir(car, stop) * 0.8f + Vector3.up * 1.2f;
                var toward = (car.Car.position + Vector3.up * 1.2f - from);
                if (Physics.Raycast(from, toward.normalized, out var hit, toward.magnitude + 1.5f, ~0, QueryTriggerInteraction.Ignore))
                    Say(hit.collider.GetComponentInParent<LiftCar>() == car, $"{kind}: from the room, through the doorway, the first thing seen is {hit.collider.name} ({(hit.collider.GetComponentInParent<LiftCar>() == car ? "the elevator" : "NOT the elevator")}) at {hit.distance:0.00} m");
                else Say(false, $"{kind}: nothing seen through the doorway");
            }
            Destroy(loose); Destroy(placed);
            yield return new WaitForSeconds(0.5f);
        }

        /// <summary>The way out of the lift's doorway at a stop (towards the landing), in the world.</summary>
        static Vector3 Dir(LiftCar car, int stop)
        {
            var a = car.LandingPoint(stop); var b = car.WaitPoint(stop);
            var d = b - a; d.y = 0; return d.normalized;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);
        static string Plan(Vector3 p) { var q = PlanDoc.Plan(p); return $"{q.x:0.00},{q.y:0.00} at {p.y:0.00}"; }

        void Press(LiftCar car, LiftButton.Act act, int stop)
        {
            var b = car.Buttons.FirstOrDefault(x => x != null && x.action == act && (act == LiftButton.Act.Open || act == LiftButton.Act.Close || act == LiftButton.Act.Alarm || x.stop == stop));
            if (b == null) { Log($"no {act} button for stop {stop}"); return; }
            car.Press(b, _me);
        }

        void Stand(Vector3 at)
        {
            _me.aiMove = Vector3.zero;
            _me.Warp(at + Vector3.up * 0.05f);
        }

        IEnumerator WalkTo(Vector3 to, float within)
        {
            float t = Time.time;
            while (Time.time - t < within)
            {
                var d = to - _me.transform.position; d.y = 0;
                if (d.magnitude < 0.2f) break;
                _me.SetLook(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 0);
                _me.aiMove = new Vector3(0, 0, Mathf.Clamp(d.magnitude * 2f, 0.5f, 1.3f));
                yield return null;
            }
            _me.aiMove = Vector3.zero;
        }
    }
}
