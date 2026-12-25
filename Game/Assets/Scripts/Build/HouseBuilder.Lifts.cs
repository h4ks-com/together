using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Together.Build
{
    /// <summary>
    /// The lifts of a house, built from its plan: the shaft (plastered walls in the room's own finish for the steel and
    /// home lifts, a steel frame and glass for the glass lift, an iron grille for the cage), on each storey it serves a
    /// doorway with its frame, landing doors, a call button and a display over the door (a dial for the cage), and the
    /// car: floor, walls, roof and light, its own doors on every side that has a landing, and a panel with a button for
    /// each storey, open, close and an alarm bell. The parts come from the models (Art/catalogue_gen/liftkit.py) when
    /// the game has them; the same shapes in plain boxes stand in for any that are missing. LiftCar runs it.
    /// </summary>
    public static partial class HouseBuilder
    {
        /// <summary>The doorways through this side of a room that a glass lift standing outside against it opens through.</summary>
        static IEnumerable<PlanDoc.Opening> LiftHolesIn(PlanDoc d, PlanDoc.Room r, char side)
        {
            if (d.lifts.Count == 0) yield break;
            char axis = side == 'E' || side == 'W' ? 'x' : 'y';
            float pos = r.Side(side);
            var (a, b) = r.Span(side);
            foreach (var o in d.LiftDoorways(r.storey))
                if (o.axis == axis && Mathf.Abs(o.pos - pos) < 0.02f && o.at > a && o.at < b) yield return o;
        }

        /// <summary>The turn that makes a part (built facing south, its front out of the shaft) face out on side c.</summary>
        public static float Yaw(char c) => c == 'S' ? 0f : c == 'W' ? 90f : c == 'N' ? 180f : -90f;

        static Vector3 PlanDir(char c) => c == 'N' ? new Vector3(0, 0, -1) : c == 'S' ? new Vector3(0, 0, 1) : c == 'E' ? new Vector3(-1, 0, 0) : new Vector3(1, 0, 0);      // (out of the shaft on side c, in the game's axes)

        /// <summary>A modelled lift part (Resources/Catalogue/&lt;id&gt;), its own collider taken away (the builder
        /// gives each part the colliders it needs). Null if the game hasn't the model.</summary>
        static GameObject LiftModel(string id, Transform parent, Vector3 at, Quaternion turn)
        {
            var p = Resources.Load<GameObject>("Catalogue/" + id);
            if (p == null) return null;
            var go = Object.Instantiate(p, parent, false);
            go.name = id;
            // (catalogue models come in turned half round from how liftkit.py models the parts: turned back, so
            // the part's 'out' is +z and its +x is +x, as LiftTest measures)
            go.transform.localPosition = at; go.transform.localRotation = turn * Quaternion.Euler(0f, 180f, 0f);
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;
            return go;
        }

        /// <summary>A box in a part's own space (x along, y up, z out).</summary>
        static void LB(Boxes b, float x0, float x1, float y0, float y1, float z0, float z1, int sub = 0) =>
            b.AddWorld(new Vector3(Mathf.Min(x0, x1), Mathf.Min(y0, y1), Mathf.Min(z0, z1)), new Vector3(Mathf.Max(x0, x1), Mathf.Max(y0, y1), Mathf.Max(z0, z1)), sub);

        static BoxCollider Solid(GameObject go, Vector3 centre, Vector3 size)
        {
            var c = go.AddComponent<BoxCollider>();
            c.center = centre; c.size = size;
            return c;
        }

        static Material _liftLit;
        /// <summary>The glow of a lit button or display.</summary>
        public static Material LiftGlow(Color c)
        {
            var m = new Material(Mat("lift_glow_" + ColorUtility.ToHtmlStringRGB(c), ColorUtility.ToHtmlStringRGB(c))) { name = "lift_glow" };
            m.SetColor("_BaseColor", c);
            m.SetColor("_EmissionColor", c.linear * 1.6f);
            return m;
        }

        static void BuildLift(PlanDoc d, PlanDoc.Lift l, Transform parent)
        {
            var spec = LiftSpec.Of(l.kind);
            var served = d.Served(l);
            if (served.Count < 2) return;
            bool outside = d.Outside(l);
            float h = l.S / 2, tw = spec.wall, dw = spec.doorW, dh = spec.doorH;
            var root = new GameObject("Lift_" + l.id);
            root.transform.SetParent(parent, false);
            var shaft = new GameObject("Elevator shaft").transform;
            shaft.SetParent(root.transform, false);
            string k = l.kind;

            var grey = Mat("lift_shaft", "8E8A84");
            var steel = Mat("metal_lift_steel", "B9BFC7");
            var dark = Mat("metal_lift_dark", "34373D");
            var iron = Mat("metal_lift_iron", "2F2B28");
            var brass = Mat("metal_brass", "D9B36A");
            var wood = Mat("wood_walnut", "7B5540");
            if (_glass == null)
            {
                _mats.TryGetValue("glass_window", out _glass);
                if (_glass == null) _mats.TryGetValue("glass_clear", out _glass);
                if (_glass == null) _glass = new Material(Shader.Find("Together/Glass"));
            }

            float zLow = served[0].z;
            var topSt = served[served.Count - 1];
            var topRoom = d.RoomAt(topSt.id, l.x, l.y);
            float zBase = outside ? -0.6f : zLow - 0.2f;
            float zTop = outside ? topSt.z + spec.height + 0.75f : topSt.z + (topRoom != null ? d.HeightOf(topRoom) : topSt.h) + 0.1f;

            // ---- the shaft, storey by storey (each in the finish of the room it stands in)
            var segs = new List<(float z0, float z1, PlanDoc.Storey st, PlanDoc.Room room)>();
            for (int i = 0; i < served.Count; i++)
            {
                var st = served[i];
                bool last = i == served.Count - 1;
                if (outside)
                {
                    // a tower from the lawn, in one stretch per storey (each with its own doorway), band to band
                    segs.Add((i == 0 ? zBase : st.z - 0.24f, last ? zTop : served[i + 1].z - 0.24f, st, null));
                    continue;
                }
                var room = d.RoomAt(st.id, l.x, l.y);
                float z0 = i == 0 ? zBase : st.z - 0.2f, z1 = last ? zTop : st.z + st.h + 0.1f;
                segs.Add((z0, z1, st, room));
            }
            // where the doorways are, side by side: (the storey's floor, its side)
            var doors = served.Select(s => (z: s.z, side: l.DoorOn(s.id))).ToList();
            foreach (var (z0, z1, st, room) in segs)
            {
                bool topSeg = !outside || st == topSt;      // (a band along the top of each stretch indoors; outdoors only at the very top)
                var floorsHere = served.Where(s => s.z - 0.24f >= z0 - 0.05f && s.z < z1).ToList();
                var sb = new Boxes();
                foreach (char c in "NSEW")
                {
                    bool ns = c == 'N' || c == 'S';
                    // (north and south walls run the whole width; east and west fit between them)
                    float a0 = ns ? l.x - h : l.y - h + tw, a1 = ns ? l.x + h : l.y + h - tw;
                    float mid = ns ? l.x : l.y;
                    var holes = doors.Where(dd => dd.side == c && dd.z >= z0 - 0.01f && dd.z < z1).Select(dd => (mid - dw / 2 - (k == "glass" ? 0.0f : 0f), mid + dw / 2, dd.z, dd.z + dh)).ToList();
                    float line = c == 'N' ? l.y + h : c == 'S' ? l.y - h : c == 'E' ? l.x + h : l.x - h;
                    float inward = c == 'N' || c == 'E' ? -1f : 1f;      // from the outer face towards the middle
                    void Piece(float pa, float pb, float pz0, float pz1, float d0, float d1, int sub)
                    {
                        float u0 = line + inward * d0, u1 = line + inward * d1;
                        if (ns) sb.Add(pa, Mathf.Min(u0, u1), pz0, pb, Mathf.Max(u0, u1), pz1, sub);
                        else sb.Add(Mathf.Min(u0, u1), pa, pz0, Mathf.Max(u0, u1), pb, pz1, sub);
                    }
                    if (k == "glass")
                    {
                        // a steel frame: a post either side of each doorway and at every corner, a band at each floor
                        // (over the cut edge of the floor) and over each doorway; glass in between
                        float post = 0.08f;
                        Piece(a0, a0 + post, z0, z1, 0, tw, 1); Piece(a1 - post, a1, z0, z1, 0, tw, 1);
                        foreach (var s in floorsHere) Piece(a0, a1, s.z - 0.24f, s.z, -0.004f, tw + 0.004f, 1);
                        if (outside && st == served[0]) for (float fz = zLow - 3.3f; fz > zBase + 0.5f; fz -= 3.3f) Piece(a0, a1, fz - 0.1f, fz + 0.02f, -0.004f, tw + 0.004f, 1);
                        if (topSeg) Piece(a0, a1, z1 - 0.14f, z1, -0.004f, tw + 0.004f, 1);
                        foreach (var (hz0, hz1, hs, he) in holes.Select(x => (x.Item1, x.Item2, x.Item3, x.Item4)))
                        {
                            Piece(hz0 - post, hz0, hs, he + 0.1f, -0.006f, tw + 0.006f, 1);
                            Piece(hz1, hz1 + post, hs, he + 0.1f, -0.006f, tw + 0.006f, 1);
                            Piece(hz0 - post, hz1 + post, he, he + 0.1f, -0.006f, tw + 0.006f, 1);
                        }
                        foreach (var p in Solid(a0 + post, a1 - post, z0, z1 - (topSeg ? 0.14f : 0f), holes.Select(x => (x.Item1 - post, x.Item2 + post, x.Item3 - 0.24f, x.Item4 + 0.1f)).ToList()))
                            Piece(p.a, p.b, p.z0, p.z1, tw * 0.45f, tw * 0.55f, 2);
                    }
                    else if (k == "cage")
                    {
                        // an iron grille: a post at each end, flat bands at each floor, at the middle and over the
                        // doorways, and square bars a hand's width apart
                        Piece(a0, a0 + 0.06f, z0, z1, 0, tw, 1); Piece(a1 - 0.06f, a1, z0, z1, 0, tw, 1);
                        foreach (var s in floorsHere)
                        {
                            Piece(a0, a1, s.z - 0.24f, s.z, -0.004f, tw + 0.004f, 1);
                            Piece(a0, a1, s.z + dh + 0.02f, s.z + dh + 0.1f, 0, tw, 1);
                            foreach (var p in Solid(a0, a1, s.z + 1.05f, s.z + 1.1f, holes.Select(x => (x.Item1 - 0.05f, x.Item2 + 0.05f, x.Item3, x.Item4 + 0.02f)).ToList()))
                                Piece(p.a, p.b, p.z0, p.z1, 0.01f, tw - 0.01f, 1);      // (a rail at hand height, broken by the doorways)
                        }
                        if (topSeg) Piece(a0, a1, z1 - 0.1f, z1, 0, tw, 1);
                        foreach (var (hz0, hz1, hs, he) in holes.Select(x => (x.Item1, x.Item2, x.Item3, x.Item4)))
                        {
                            Piece(hz0 - 0.05f, hz0, hs, he + 0.02f, -0.004f, tw + 0.004f, 1);
                            Piece(hz1, hz1 + 0.05f, hs, he + 0.02f, -0.004f, tw + 0.004f, 1);
                        }
                        for (float u = a0 + 0.11f; u < a1 - 0.08f; u += 0.1f)
                            foreach (var p in Solid(u - 0.007f, u + 0.007f, z0, z1, holes.Select(x => (x.Item1 - 0.05f, x.Item2 + 0.05f, x.Item3, x.Item4 + 0.02f)).ToList()))
                                Piece(p.a, p.b, p.z0, p.z1, tw * 0.5f - 0.007f, tw * 0.5f + 0.007f, 1);
                    }
                    else
                    {
                        // a plastered wall: the room's own finish outside (with its skirting and cornice), bare inside
                        foreach (var p in Solid(a0, a1, z0, z1, holes))
                        {
                            Piece(p.a, p.b, p.z0, p.z1, 0, 0.014f, 0);
                            Piece(p.a, p.b, p.z0, p.z1, 0.014f, tw, 3);
                        }
                        if (room != null && room.trim && st != null)
                        {
                            float ex = ns ? 0.022f : 0f;      // (the north and south skirting runs round the corners)
                            foreach (var p in Solid(a0 - ex, a1 + ex, st.z, st.z + 0.11f, holes)) Piece(p.a, p.b, st.z, st.z + 0.11f, -0.02f, 0, 4);
                            float top = st.z + d.HeightOf(room);
                            foreach (var p in Solid(a0 - ex - 0.01f, a1 + ex + 0.01f, top - 0.07f, top, holes)) Piece(p.a, p.b, top - 0.07f, top, -0.03f, 0, 5);
                        }
                    }
                }
                var wallMat = room != null ? Mat(room.wall, "EEE0C9") : Mat("wall_cream", "EEE0C9");
                var made = sb.Make("Lift_shaft_wall_" + (st != null ? st.id : "tower"), shaft, true, wallMat, k == "cage" ? iron : steel, _glass, grey, Mat("trim_wood", "DEAC79"), Mat("trim_white", "F6F0E8"));
            }
            // the floor of the pit, and outside a plinth and a cap
            {
                var pb = new Boxes();
                float ih = h - tw;
                if (outside)
                {
                    pb.Add(l.x - h - 0.06f, l.y - h - 0.06f, zBase, l.x + h + 0.06f, l.y + h + 0.06f, zLow - 0.2f, 0);
                    pb.Add(l.x - h - 0.05f, l.y - h - 0.05f, zTop, l.x + h + 0.05f, l.y + h + 0.05f, zTop + 0.16f, 1);
                }
                else pb.Add(l.x - ih, l.y - ih, zLow - 0.2f, l.x + ih, l.y + ih, zLow - 0.19f, 0);
                var pit = pb.Make("Lift_pit", shaft, true, Mat("stone_plinth", "B7AFA4"), steel);
            }

            // ---- the car
            var carT = new GameObject("Elevator car").transform;
            carT.SetParent(root.transform, false);
            carT.position = PlanDoc.World(l.x, l.y, zLow);
            var body = carT.gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true; body.interpolation = RigidbodyInterpolation.None;
            float W = spec.inner, cw = spec.carWall, H = spec.height, half = W / 2 + cw;
            var carSides = doors.Select(x => x.side).Distinct().ToList();
            // floor
            {
                var model = LiftModel($"lift_{k}_floor", carT, Vector3.zero, Quaternion.identity);
                var fb = new Boxes();
                if (model == null)
                {
                    LB(fb, -half, half, -0.16f, -0.02f, -half, half, 1);
                    LB(fb, -W / 2, W / 2, -0.02f, 0f, -W / 2, W / 2, 0);
                }
                // (the sill each door side steps over, out to the landing's)
                foreach (char c in carSides)
                {
                    var o = PlanDir(c) * half; var along = Vector3.Cross(Vector3.up, PlanDir(c)).normalized;
                    Vector3 lo = o - along * (dw / 2 + 0.05f) + Vector3.up * -0.02f, hi = o + along * (dw / 2 + 0.05f) + PlanDir(c) * 0.06f;
                    if (model == null) fb.AddWorld(Vector3.Min(lo, hi), Vector3.Max(lo, hi) + Vector3.up * 0.022f, 2);
                }
                var fgo = fb.Make("Lift_car_floor", carT, false, k == "cage" ? wood : Mat("floor_lift_" + k, k == "home" ? "C9B49A" : "5B5E66"), k == "cage" ? iron : dark, steel) ?? new GameObject("Lift_car_floor");
                fgo.transform.SetParent(carT, false);
                Solid(fgo, new Vector3(0, -0.08f, 0), new Vector3(half * 2 + 0.12f, 0.16f, half * 2 + 0.12f));
            }
            // walls: a front with a doorway on every side that has a landing, else a solid wall
            var carDoors = new Dictionary<char, LiftDoors>();
            foreach (char c in "NSEW")
            {
                var frame = new GameObject("Lift_car_side_" + c).transform;
                frame.SetParent(carT, false);
                frame.localPosition = PlanDir(c) * half;
                frame.localRotation = Quaternion.Euler(0, Yaw(c), 0);
                bool front = carSides.Contains(c);
                var model = LiftModel(front ? $"lift_{k}_front" : $"lift_{k}_wall", frame, Vector3.zero, Quaternion.identity);
                var wb = new Boxes();
                float jamb = (W - dw) / 2;
                if (model == null)
                {
                    if (front)
                    {
                        LB(wb, -half, -dw / 2, 0, H, -cw, 0, 0); LB(wb, dw / 2, half, 0, H, -cw, 0, 0);
                        LB(wb, -half, half, dh, H, -cw, 0, 0);
                        LB(wb, -dw / 2 - 0.03f, -dw / 2, 0, dh, -cw - 0.01f, 0.01f, 1); LB(wb, dw / 2, dw / 2 + 0.03f, 0, dh, -cw - 0.01f, 0.01f, 1);
                    }
                    else if (k == "cage")
                    {
                        LB(wb, -half, half, 0, 1.0f, -cw, 0, 0);
                        for (float u = -half + 0.1f; u < half - 0.05f; u += 0.1f) LB(wb, u - 0.007f, u + 0.007f, 1.0f, H, -cw * 0.6f, -cw * 0.4f, 1);
                        LB(wb, -half, half, H - 0.08f, H, -cw, 0, 0);
                        LB(wb, -half, -half + 0.05f, 1.0f, H, -cw, 0, 1); LB(wb, half - 0.05f, half, 1.0f, H, -cw, 0, 1);
                    }
                    else if (k == "glass")
                    {
                        LB(wb, -half, -half + 0.05f, 0, H, -cw, 0, 1); LB(wb, half - 0.05f, half, 0, H, -cw, 0, 1);
                        LB(wb, -half, half, 0, 0.12f, -cw, 0, 1); LB(wb, -half, half, H - 0.1f, H, -cw, 0, 1);
                        LB(wb, -half + 0.05f, half - 0.05f, 0.12f, H - 0.1f, -cw * 0.55f, -cw * 0.45f, 2);
                        LB(wb, -W / 2, W / 2, 0.92f, 0.96f, -cw - 0.06f, -cw - 0.02f, 1);      // a handrail
                    }
                    else
                    {
                        LB(wb, -half, half, 0, H, -cw, 0, 0);
                        LB(wb, -W / 2 + 0.05f, W / 2 - 0.05f, 0.9f, 0.94f, -cw - 0.06f, -cw - 0.02f, 1);      // a handrail
                    }
                }
                var mats = k == "cage" ? new[] { wood, brass } : k == "glass" ? new[] { steel, steel, _glass } : k == "home" ? new[] { Mat("wood_lift_home", "E7D8C0"), brass } : new[] { steel, Mat("metal_lift_rail", "DADDE2") };
                var wgo = wb.Make(front ? "Lift_car_front" : "Lift_car_wall", frame, false, mats);
                // its colliders: a solid wall, or the two sides of a doorway and the lintel
                var holder = wgo ?? new GameObject(front ? "Lift_car_front" : "Lift_car_wall");
                if (wgo == null) holder.transform.SetParent(frame, false);
                if (front)
                {
                    Solid(holder, new Vector3(-(half + dw / 2) / 2, H / 2, -cw / 2), new Vector3(half - dw / 2, H, cw));
                    Solid(holder, new Vector3((half + dw / 2) / 2, H / 2, -cw / 2), new Vector3(half - dw / 2, H, cw));
                    Solid(holder, new Vector3(0, (dh + H) / 2, -cw / 2), new Vector3(half * 2, H - dh, cw));
                    // its doors, just outside it
                    carDoors[c] = MakeLeaves(spec, k, frame, 0.006f, true, steel, dark, brass, iron);
                }
                else Solid(holder, new Vector3(0, H / 2, -cw / 2), new Vector3(half * 2, H, cw));
            }
            // the roof, with the light
            {
                var model = LiftModel($"lift_{k}_roof", carT, new Vector3(0, H, 0), Quaternion.identity);
                var rb = new Boxes();
                if (model == null)
                {
                    LB(rb, -half, half, H, H + 0.1f, -half, half, 0);
                    LB(rb, -W / 2 + 0.2f, W / 2 - 0.2f, H - 0.012f, H, -W / 2 + 0.2f, W / 2 - 0.2f, 1);
                }
                var rgo = rb.Make("Lift_car_roof", carT, false, k == "cage" ? wood : k == "home" ? Mat("wood_lift_home", "E7D8C0") : steel, LiftGlow(new Color(1f, 0.96f, 0.88f))) ?? new GameObject("Lift_car_roof");
                rgo.transform.SetParent(carT, false);
                Solid(rgo, new Vector3(0, H + 0.08f, 0), new Vector3(half * 2, 0.16f, half * 2));
                var lamp = new GameObject("Lift_car_light").AddComponent<Light>();
                lamp.transform.SetParent(carT, false);
                lamp.transform.localPosition = new Vector3(0, H - 0.25f, 0);
                lamp.type = LightType.Point; lamp.range = 3.2f; lamp.intensity = k == "cage" ? 0.9f : 0.75f;
                lamp.color = k == "cage" || k == "home" ? new Color(1f, 0.84f, 0.62f) : new Color(1f, 0.95f, 0.88f);
                lamp.shadows = LightShadows.None;
            }

            // the panel inside: on a solid wall beside the first door, near the front
            var buttons = new List<LiftButton>();
            char door0 = doors[0].side;
            char[] tryWalls = { Right(door0), Left(door0), Opposite(door0) };
            char panelWall = tryWalls.FirstOrDefault(c => !carSides.Contains(c));
            Transform panel;
            {
                panel = new GameObject("Lift_car_panel").transform;
                panel.SetParent(carT, false);
                if (panelWall != '\0')
                {
                    // on that wall's inside face, 0.3 m from the door's corner, facing into the car
                    var outward = PlanDir(panelWall);
                    var toDoor = PlanDir(door0);
                    float along = W / 2 - (k == "home" ? 0.2f : 0.32f);
                    panel.localPosition = outward * (W / 2 - 0.004f) + toDoor * along + Vector3.up * 1.12f;
                    panel.localRotation = Quaternion.Euler(0, Yaw(panelWall) + 180f, 0);
                }
                else
                {
                    // every wall has a door: on the inside of the first door's right-hand return
                    panel.localPosition = PlanDir(door0) * (W / 2 - 0.004f) + Vector3.Cross(Vector3.up, PlanDir(door0)).normalized * -((dw / 2 + W / 2) / 2) + Vector3.up * 1.12f;
                    panel.localRotation = Quaternion.Euler(0, Yaw(door0) + 180f, 0);
                }
                MakePanel(spec, k, panel, served, buttons, steel, dark, brass, iron);
            }
            // a display over the first door, inside
            var displays = new List<LiftDisplay>();
            {
                var inside = new GameObject("Lift_car_display").transform;
                inside.SetParent(carT, false);
                inside.localPosition = PlanDir(door0) * (W / 2 - 0.004f) + Vector3.up * (dh + (H - dh) / 2);
                inside.localRotation = Quaternion.Euler(0, Yaw(door0) + 180f, 0);
                displays.Add(MakeDisplay(spec, k, inside, served, dark, brass, true));
            }

            // ---- the landings
            var hall = new LiftDoors[served.Count];
            for (int i = 0; i < served.Count; i++)
            {
                var st = served[i];
                char c = l.DoorOn(st.id);
                var at = PlanDoc.InFront(l, c, 0);
                var frame = new GameObject("Lift_landing_" + st.id).transform;
                frame.SetParent(root.transform, false);
                frame.position = PlanDoc.World(at.x, at.y, st.z);
                frame.rotation = Quaternion.Euler(0, Yaw(c), 0);
                var model = LiftModel($"lift_{k}_portal", frame, Vector3.zero, Quaternion.identity);
                var fb = new Boxes();
                if (model == null)
                {
                    float jw = k == "glass" ? 0.0f : 0.07f;
                    if (jw > 0)
                    {
                        LB(fb, -dw / 2 - jw, -dw / 2, 0, dh + jw, 0, 0.022f, 0); LB(fb, dw / 2, dw / 2 + jw, 0, dh + jw, 0, 0.022f, 0);
                        LB(fb, -dw / 2 - jw, dw / 2 + jw, dh, dh + jw, 0, 0.022f, 0);
                        // lining the reveal
                        LB(fb, -dw / 2 - 0.006f, -dw / 2, 0, dh, -tw, 0, 0); LB(fb, dw / 2, dw / 2 + 0.006f, 0, dh, -tw, 0, 0);
                        LB(fb, -dw / 2, dw / 2, dh - 0.006f, dh, -tw, 0, 0);
                    }
                }
                // the sill, out to the car's (and, for a lift outside, a threshold through the house's own wall)
                LB(fb, -dw / 2 - 0.02f, dw / 2 + 0.02f, -0.012f, 0.004f, -tw - 0.05f, 0.03f, 1);
                Solid(frame.gameObject, new Vector3(0, -0.054f, (-tw - 0.05f + 0.03f) / 2f), new Vector3(dw + 0.04f, 0.116f, tw + 0.08f));
                if (outside)
                {
                    LB(fb, -dw / 2 - 0.06f, dw / 2 + 0.06f, -0.2f, 0.0f, 0.03f, PlanDoc.OutWall + 0.03f, 1);
                    Solid(frame.gameObject, new Vector3(0, -0.1f, (0.03f + PlanDoc.OutWall + 0.03f) / 2f), new Vector3(dw + 0.12f, 0.2f, PlanDoc.OutWall));
                }
                fb.Make("Lift_landing_frame", frame, false, k == "cage" ? brass : steel, Mat("metal_lift_sill", "A9ADB3"));
                hall[i] = MakeLeaves(spec, k, frame, -tw - 0.006f, false, steel, dark, brass, iron);
                // the call button, on the right as you face the door
                var callAt = new Vector3(k == "glass" ? -(dw / 2 + 0.07f) : k == "cage" ? -(dw / 2 + 0.16f) : -(dw / 2 + 0.3f), 1.05f, k == "glass" ? 0.012f : 0.002f);
                var callT = new GameObject("Lift_call_" + st.id).transform;
                callT.SetParent(frame, false);
                callT.localPosition = callAt;
                var call = MakeCall(spec, k, callT, steel, dark, brass);
                call.action = LiftButton.Act.Call; call.stop = i;
                buttons.Add(call);
                // the display (or dial) over the door
                var dispT = new GameObject("Lift_display_" + st.id).transform;
                dispT.SetParent(frame, false);
                dispT.localPosition = new Vector3(0, dh + (k == "cage" ? 0.27f : k == "glass" ? 0.2f : 0.2f), k == "glass" ? 0.012f : 0.002f);
                displays.Add(MakeDisplay(spec, k, dispT, served, dark, brass, false));
            }

            var car = root.AddComponent<LiftCar>();
            car.Setup(d, l, spec, served, carT, hall, carDoors, buttons, displays);
        }

        static char Right(char c) => c == 'N' ? 'E' : c == 'E' ? 'S' : c == 'S' ? 'W' : 'N';      // (looking out of the door on side c from inside the car, this side is on the right... or left: either serves)
        static char Left(char c) => c == 'N' ? 'W' : c == 'W' ? 'S' : c == 'S' ? 'E' : 'N';
        static char Opposite(char c) => c == 'N' ? 'S' : c == 'S' ? 'N' : c == 'E' ? 'W' : 'E';

        /// <summary>A doorway's doors, made in a part's own space (x along, z out) at depth z: sliding leaves that part
        /// in the middle (steel, glass), slide both to one side (home), or a folding iron gate (cage).</summary>
        static LiftDoors MakeLeaves(LiftSpec spec, string k, Transform frame, float z, bool onCar, Material steel, Material dark, Material brass, Material iron)
        {
            var doors = new LiftDoors();
            float dw = spec.doorW, dh = spec.doorH;
            if (spec.gate)
            {
                var g = new GameObject(onCar ? "Lift_car_gate" : "Lift_hall_gate").AddComponent<LiftGate>();
                g.transform.SetParent(frame, false);
                g.transform.localPosition = new Vector3(0, 0, z + (onCar ? 0.015f : -0.015f));
                g.Build(dw, dh - 0.02f, iron, brass);
                doors.gate = g;
                return doors;
            }
            int n = 2;
            for (int i = 0; i < n; i++)
            {
                float lw = dw / 2 + 0.02f;
                float shutX = spec.centre ? (i == 0 ? -dw / 4 : dw / 4) : (i == 0 ? -dw / 4 : dw / 4);
                float depth = spec.centre ? 0.012f : (i == 0 ? 0.03f : 0.008f);
                var leafT = new GameObject(onCar ? "Lift_car_door" : "Lift_hall_door").transform;
                leafT.SetParent(frame, false);
                leafT.localPosition = new Vector3(shutX, 0, z + (onCar ? depth : -depth));
                var model = LiftModel(onCar ? $"lift_{k}_leaf" : $"lift_{k}_hall_leaf", leafT, Vector3.zero, Quaternion.Euler(0, i == 1 && spec.centre ? 0 : 0, 0));
                if (model == null && !onCar) model = LiftModel($"lift_{k}_leaf", leafT, Vector3.zero, Quaternion.identity);
                if (model == null)
                {
                    var lb = new Boxes();
                    LB(lb, -lw / 2, lw / 2, 0.004f, dh - 0.004f, -0.012f, 0.012f, 0);
                    if (k == "glass")
                    {
                        lb = new Boxes();
                        LB(lb, -lw / 2, -lw / 2 + 0.05f, 0.004f, dh - 0.004f, -0.012f, 0.012f, 0); LB(lb, lw / 2 - 0.05f, lw / 2, 0.004f, dh - 0.004f, -0.012f, 0.012f, 0);
                        LB(lb, -lw / 2, lw / 2, 0.004f, 0.1f, -0.012f, 0.012f, 0); LB(lb, -lw / 2, lw / 2, dh - 0.07f, dh - 0.004f, -0.012f, 0.012f, 0);
                        LB(lb, -lw / 2 + 0.05f, lw / 2 - 0.05f, 0.1f, dh - 0.07f, -0.004f, 0.004f, 1);
                    }
                    else if (k == "home")
                    {
                        LB(lb, -0.04f, 0.04f, 1.0f, 1.7f, -0.0135f, 0.0135f, 1);      // a narrow window
                    }
                    lb.Make("Lift_leaf", leafT, false, k == "home" ? Mat("paint_lift_home", "F1E8DA") : steel, k == "glass" ? _glass : k == "home" ? _glass : dark);
                }
                Solid(leafT.gameObject, new Vector3(0, dh / 2, 0), new Vector3(lw, dh, 0.03f));
                float by = spec.centre ? (i == 0 ? -dw / 2 : dw / 2) : (i == 0 ? dw : dw / 2);
                doors.leaves.Add(leafT);
                doors.shut.Add(leafT.localPosition);
                doors.by.Add(new Vector3(by, 0, 0));
            }
            return doors;
        }

        static LiftButton MakeCall(LiftSpec spec, string k, Transform at, Material steel, Material dark, Material brass)
        {
            var model = LiftModel($"lift_{k}_call", at, Vector3.zero, Quaternion.identity);
            if (model == null)
            {
                var pb = new Boxes();
                if (k == "cage") LB(pb, -0.045f, 0.045f, -0.06f, 0.06f, 0, 0.008f, 0);
                else LB(pb, -0.04f, 0.04f, -0.09f, 0.09f, 0, 0.008f, 0);
                pb.Make("Lift_call_plate", at, false, k == "cage" ? brass : steel);
            }
            return MakeButton(k, at, new Vector3(0, 0, 0.008f), k == "cage" ? 0.022f : 0.019f, "", steel, dark, brass, model != null);
        }

        /// <summary>One push button (round, with its lit ring), at this spot of a panel, facing out (+z).</summary>
        static LiftButton MakeButton(string k, Transform panel, Vector3 at, float r, string label, Material steel, Material dark, Material brass, bool modelled)
        {
            var go = new GameObject("Lift_button");
            go.transform.SetParent(panel, false);
            go.transform.localPosition = at;
            var model = LiftModel($"lift_{k}_btn", go.transform, Vector3.zero, Quaternion.identity);
            Renderer ring = null;
            if (model != null)
            {
                model.transform.localScale = new Vector3(r / 0.02f, r / 0.02f, 1f);      // (modelled 2 cm across the middle; as deep whatever its size, so labels sit on its face)
                foreach (var rr in model.GetComponentsInChildren<Renderer>()) if (rr.sharedMaterials.Any(m => m != null && m.name.Contains("glow"))) ring = rr;
                if (ring == null) ring = model.GetComponentInChildren<Renderer>();
            }
            else
            {
                var bb = new Boxes();
                LB(bb, -r, r, -r, r, 0, 0.012f, 0);
                LB(bb, -r * 0.72f, r * 0.72f, -r * 0.72f, r * 0.72f, 0.012f, 0.016f, 1);
                var b = bb.Make("Lift_button_face", go.transform, false, k == "cage" ? brass : steel, k == "cage" ? Mat("ivory_lift", "F3EAD3") : dark);
                ring = b.GetComponent<Renderer>();
            }
            Solid(go, new Vector3(0, 0, 0.01f), new Vector3(r * 2.4f, r * 2.4f, 0.03f));
            var button = go.AddComponent<LiftButton>();
            button.light = ring;
            if (!string.IsNullOrEmpty(label))
            {
                var t = new GameObject("Lift_button_label").AddComponent<TextMesh>();
                t.transform.SetParent(go.transform, false);
                t.transform.localPosition = new Vector3(0, 0, 0.0175f);
                t.transform.localRotation = Quaternion.Euler(0, 180f, 0);      // (TextMesh reads towards -z: turned, it reads from in front)
                t.text = label; t.anchor = TextAnchor.MiddleCenter; t.alignment = TextAlignment.Center;
                t.fontSize = 64; t.characterSize = r * (label.Length > 2 ? 0.012f : 0.02f);
                var font = Resources.Load<Font>("Oswald") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                t.font = font; t.GetComponent<MeshRenderer>().sharedMaterial = font.material;
                t.color = k == "cage" ? new Color(0.18f, 0.12f, 0.08f) : new Color(0.92f, 0.93f, 0.96f);
                button.label = t;
            }
            return button;
        }

        /// <summary>The panel in the car: a button for each storey (lowest at the bottom), then open, close and the alarm bell.</summary>
        static void MakePanel(LiftSpec spec, string k, Transform panel, List<PlanDoc.Storey> served, List<LiftButton> buttons, Material steel, Material dark, Material brass, Material iron)
        {
            int n = served.Count;
            int cols = n > 5 ? 2 : 1;
            int rows = Mathf.CeilToInt(n / (float)cols);
            float step = k == "home" ? 0.062f : 0.072f, r = k == "home" ? 0.018f : 0.02f;
            float pw = cols == 2 ? 0.2f : 0.13f, ph = (rows + 1.6f) * step + 0.08f;
            var model = LiftModel($"lift_{k}_cop", panel, Vector3.zero, Quaternion.identity);
            if (model == null)
            {
                var pb = new Boxes();
                LB(pb, -pw / 2, pw / 2, -ph / 2, ph / 2, 0, 0.01f, 0);
                pb.Make("Lift_panel_plate", panel, false, k == "cage" ? brass : k == "home" ? Mat("wood_lift_home", "E7D8C0") : steel);
            }
            else model.transform.localScale = new Vector3(cols == 2 ? 1.5f : 1f, ph / 0.62f, 1f);      // (the modelled plate is 0.62 tall for one column)
            float top = ph / 2 - 0.06f;
            for (int i = 0; i < n; i++)
            {
                int row = rows - 1 - i / cols, col = i % cols;
                float x = cols == 2 ? (col == 0 ? -0.045f : 0.045f) : 0f;
                float y = top - row * step;
                var b = MakeButton(k, panel, new Vector3(x, y, 0.01f), r, ShortOf(served[i]), steel, dark, brass, model != null);
                b.action = LiftButton.Act.Go; b.stop = i;
                buttons.Add(b);
            }
            float yb = top - rows * step - 0.03f;
            var open = MakeButton(k, panel, new Vector3(cols == 2 ? -0.06f : -0.035f, yb, 0.01f), r * 0.8f, "<>", steel, dark, brass, model != null); open.action = LiftButton.Act.Open; buttons.Add(open);
            var shut = MakeButton(k, panel, new Vector3(cols == 2 ? 0.0f : 0.035f, yb, 0.01f), r * 0.8f, "><", steel, dark, brass, model != null); shut.action = LiftButton.Act.Close; buttons.Add(shut);
            var bell = MakeButton(k, panel, new Vector3(cols == 2 ? 0.06f : 0f, yb - (cols == 2 ? 0 : step * 0.85f), 0.01f), r * 0.8f, "", steel, dark, brass, model != null); bell.action = LiftButton.Act.Alarm; buttons.Add(bell);
            // the bell's face yellow (a modelled button's 'face' material; a stand-in's last)
            foreach (var rr in bell.GetComponentsInChildren<Renderer>()) if (rr.GetComponent<TextMesh>() == null)
                {
                    var mats = rr.sharedMaterials;
                    int f = mats.Length - 1;
                    for (int i = 0; i < mats.Length; i++) if (mats[i] != null && mats[i].name.Contains("face")) f = i;
                    mats[f] = Mat("lift_alarm_yellow", "F2C230");
                    rr.sharedMaterials = mats;
                }
            if (spec.gate) { open.gameObject.SetActive(false); shut.gameObject.SetActive(false); }      // (the gate is worked by hand)
        }

        /// <summary>A storey's short name for a button or display: 1, 2, 3..., B, A for the attic (Floors.Short).</summary>
        public static string ShortOf(PlanDoc.Storey s) => Floors.Short(s);

        /// <summary>The display over a door (or inside the car): where the car is, and which way it is going. The cage has
        /// a brass dial whose needle sweeps from the lowest storey to the highest.</summary>
        static LiftDisplay MakeDisplay(LiftSpec spec, string k, Transform at, List<PlanDoc.Storey> served, Material dark, Material brass, bool inCar)
        {
            var disp = at.gameObject.AddComponent<LiftDisplay>();
            var font = Resources.Load<Font>("Oswald") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (k == "cage")
            {
                // a half-round dial: the storeys round its edge, a needle from its foot
                var model = LiftModel("lift_cage_dial", at, Vector3.zero, Quaternion.identity);
                if (model == null)
                {
                    var db = new Boxes();
                    LB(db, -0.2f, 0.2f, -0.02f, 0.18f, 0, 0.012f, 0);
                    LB(db, -0.18f, 0.18f, 0f, 0.165f, 0.012f, 0.014f, 1);
                    db.Make("Lift_dial", at, false, brass, Mat("ivory_lift", "F3EAD3"));
                }
                var pivot = new GameObject("Lift_needle").transform;
                pivot.SetParent(at, false);
                pivot.localPosition = new Vector3(0, 0, 0.018f);
                var needle = LiftModel("lift_cage_needle", pivot, Vector3.zero, Quaternion.identity);
                if (needle == null)
                {
                    var nb = new Boxes();
                    LB(nb, -0.004f, 0.004f, 0, 0.14f, 0, 0.004f, 0);
                    nb.Make("Lift_needle_bar", pivot, false, Mat("metal_lift_iron", "2F2B28"));
                }
                disp.needle = pivot;
                for (int i = 0; i < served.Count; i++)
                {
                    float a = Mathf.Lerp(-70f, 70f, served.Count == 1 ? 0.5f : i / (float)(served.Count - 1));
                    var t = new GameObject("Lift_dial_mark").AddComponent<TextMesh>();
                    t.transform.SetParent(at, false);
                    t.transform.localPosition = new Vector3(-Mathf.Sin(a * Mathf.Deg2Rad) * 0.15f, Mathf.Cos(a * Mathf.Deg2Rad) * 0.15f, 0.0155f);
                    t.transform.localRotation = Quaternion.Euler(0, 180f, 0);
                    t.text = ShortOf(served[i]); t.anchor = TextAnchor.MiddleCenter; t.alignment = TextAlignment.Center;
                    t.fontSize = 64; t.characterSize = 0.0042f; t.font = font; t.GetComponent<MeshRenderer>().sharedMaterial = font.material;
                    t.color = new Color(0.2f, 0.13f, 0.08f);
                }
                disp.sweep = 70f;
                return disp;
            }
            var housing = LiftModel($"lift_{k}_ind", at, Vector3.zero, Quaternion.identity);
            if (housing == null)
            {
                var hb = new Boxes();
                LB(hb, -0.13f, 0.13f, -0.055f, 0.055f, 0, 0.014f, 0);
                LB(hb, -0.11f, 0.11f, -0.04f, 0.04f, 0.014f, 0.016f, 1);
                hb.Make("Lift_display_box", at, false, k == "home" ? Mat("wood_lift_home", "E7D8C0") : Mat("metal_lift_steel", "B9BFC7"), dark);
            }
            var tm = new GameObject("Lift_display_text").AddComponent<TextMesh>();
            tm.transform.SetParent(at, false);
            tm.transform.localPosition = new Vector3(0.02f, 0, 0.0175f);
            tm.transform.localRotation = Quaternion.Euler(0, 180f, 0);
            tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center;
            tm.fontSize = 96; tm.characterSize = 0.0065f; tm.font = font; tm.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            tm.color = k == "home" ? new Color(0.55f, 1f, 0.6f) : k == "glass" ? new Color(0.85f, 0.95f, 1f) : new Color(1f, 0.55f, 0.25f);
            disp.text = tm;
            // the arrow: a little triangle beside the number
            var arrow = new GameObject("Lift_display_arrow");
            arrow.transform.SetParent(at, false);
            arrow.transform.localPosition = new Vector3(-0.07f, 0, 0.0172f);
            var mf = arrow.AddComponent<MeshFilter>();
            mf.sharedMesh = new Mesh { name = "arrow", vertices = new[] { new Vector3(-0.018f, -0.015f, 0), new Vector3(0.018f, -0.015f, 0), new Vector3(0, 0.017f, 0) }, triangles = new[] { 0, 2, 1, 0, 1, 2 } };
            mf.sharedMesh.RecalculateNormals();
            arrow.AddComponent<MeshRenderer>().sharedMaterial = LiftGlow(tm.color);
            disp.arrow = arrow.transform;
            return disp;
        }
    }
}
