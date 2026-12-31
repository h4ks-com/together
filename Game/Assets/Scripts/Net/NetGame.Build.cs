using LiteNetLib;
using LiteNetLib.Utils;
using System.Linq;
using Together.Build;
using UnityEngine;

namespace Together.Net
{
    /// <summary>
    /// The house's arrangement, shared. Only the host changes it (build mode); each change goes to everyone as the new
    /// state of that one thing, and someone arriving gets the whole arrangement. A guest's own saved house comes back
    /// when they leave.
    /// </summary>
    public partial class NetGame
    {
        const byte MsgBuildState = 25;

        bool _showingHostsHouse;

        void BuildStart()
        {
            BuildMode.Ensure(); Together.Ships.ShipBook.Hub.Ensure();
            HouseLayout.SaveEnabled = !_settingsFromArgs;
            BalconyPieces.Make();
            { var rn = GameObject.Find("Roof_N"); if (rn != null) InsideOut.Fix(rn.transform.root.gameObject); }      // (the north roof was inside out: stood on, it held you as if under it)
            RoofTerraceEaves.Make();       // (no getting wedged under the roof's low edge over the terrace)          // the terrace set becomes movable pieces before the saved layout is applied
            HouseLayout.LoadMine();
            HouseLayout.Changed += s =>
            {
                if (InRoom && IsHost) SendBuild(s, RelayProtocol.Everyone);
            };
            // test: -tg-buildtest makes the host place a radio in the hall and move the sofa; everyone logs what they see
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-buildtest") >= 0) StartCoroutine(BuildTest());
            // test: -tg-cover "G_HallS_wall_N=hearts@red_on_cream;G_HallS_floor=checker@pink_and_white" dresses surfaces (never saved: tests don't save)
            {
                var ca = System.Environment.GetCommandLineArgs();
                int ci = System.Array.IndexOf(ca, "-tg-cover");
                if (ci >= 0 && ci + 1 < ca.Length) StartCoroutine(CoverArg(ca[ci + 1]));
            }
            // test: -tg-yourhouse shows the house built from its plan (unchanged), to compare with the built one
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-yourhouse") >= 0) StartCoroutine(YourHouseArg());
            // test: -tg-housetest: a minute in, the host rebuilds some of the house, repaints a room, then goes back to the built house
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-housetest") >= 0) StartCoroutine(HouseTest());
            // test: -tg-tubtest puts a hot tub in the hall and says where someone looking at its rim would sit
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-tubtest") >= 0) StartCoroutine(TubTest());
            // test: -tg-layoutcheck writes what this game shows (every placed or moved thing) to the log after 30 s
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-layoutcheck") >= 0) StartCoroutine(LayoutCheck());
        }

        System.Collections.IEnumerator CoverArg(string arg)
        {
            yield return new WaitForSeconds(6f);
            foreach (var part in arg.Split(';'))
            {
                var kv = part.Split('=');
                if (kv.Length == 2) Coverings.Set(kv[0], kv[1]);
            }
        }

        System.Collections.IEnumerator YourHouseArg()
        {
            yield return new WaitForSeconds(5f);
            if (InRoom && !IsHost) yield break;
            var args = System.Environment.GetCommandLineArgs();
            bool secrets = System.Array.IndexOf(args, "-tg-secrets") >= 0, planTest = System.Array.IndexOf(args, "-tg-plantest") >= 0;
            // an automated run is already showing her own house, read from her plan: that is the house, and nothing is put
            // in its place (until 2026-12-22 the house as built took its place here five seconds in, and the tests that
            // said they were in her house weren't)
            bool hers = _autoTest && YourHouse.Doc != null && HouseBuilder.Yours;
            if (hers && !secrets && !planTest) yield break;
            var doc = hers ? PlanDoc.FromJson(YourHouse.Doc.ToJson()) : PlanDoc.Built();
            if (secrets)
            {
                // a bookcase door, a mirror door and a panel in the entrance hall's walls, wherever each fits
                var hall = doc.rooms.Find(r => r.id == "G_HallS") ?? doc.rooms.Find(r => !r.Outdoor);
                foreach (var (kind, first) in new[] { ("bookcase", 6.9f), ("mirror", 5.6f), ("panel", 1.2f) })
                {
                    PlanDoc.Opening fits = null;
                    foreach (char side in new[] { 'W', 'E', 'N', 'S' })
                    {
                        bool ew = side == 'E' || side == 'W'; float lo = ew ? hall.y0 : hall.x0, hi = ew ? hall.y1 : hall.x1;
                        for (float at = side == 'W' ? first : lo + 0.8f; at < hi - 0.7f && fits == null; at += 0.25f)
                        {
                            var o = PlanOps.Make(doc, kind, hall, side, at, true);
                            if (PlanOps.CantPlace(doc, o) == null) fits = o;
                        }
                        if (fits != null) break;
                    }
                    if (fits == null) { Debug.Log("[House] test: no room for a " + kind + " in " + hall.id); continue; }
                    fits.id = doc.NewId(kind + "_"); doc.openings.Add(fits);
                    Debug.Log($"[House] test: a {kind} in {hall.id} ({fits.axis} {fits.pos:0.0}, at {fits.at:0.0})");
                }
            }
            YourHouse.Commit(doc, true);
            if (System.Array.IndexOf(args, "-tg-plantest") >= 0)
            {
                yield return new WaitForSeconds(3f);
                BuildMode.Instance.TestPlan("move");
            }
        }

        System.Collections.IEnumerator HouseTest()
        {
            yield return new WaitForSeconds(60f);
            if (InRoom && !IsHost) yield break;
            var doc = PlanDoc.Built();
            var bed1 = doc.rooms.Find(r => r.id == "U_Bed1"); var bed3 = doc.rooms.Find(r => r.id == "U_Bed3"); var living = doc.rooms.Find(r => r.id == "G_Living");
            PlanOps.Move(doc, PlanOps.LineOf(doc, bed1, 'N'), 6f);
            var half = PlanOps.Divide(doc, bed3, false, 17.5f, out _);
            half.name = "Study";
            var study = PlanOps.Divide(doc, living, false, 15f, out _);      // the living room's north end becomes a library, with a door
            study.name = "Library";
            // (the library's only way in is its bookcase; -tg-hatchonly: the new storey's only way up is a hatch's ladder)
            bool hatchOnly = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-hatchonly") >= 0;
            foreach (var (kind, room, side, at) in new[] { ("door", half, 'S', 5f), ("bookcase", study, 'S', 23f), ("walkthrough", half, 'S', 8f) })
            {
                var o = PlanOps.Make(doc, kind, room, side, at, false);
                o.id = doc.NewId(kind + "_");
                if (PlanOps.CantPlace(doc, o) == null) doc.openings.Add(o);
            }
            PlanOps.AddStorey(doc);
            // a level dug underneath, with a storeroom that reaches out under the garden and stairs up into the laundry
            PlanOps.AddStoreyBelow(doc);
            PlanOps.NewRoom(doc, doc.storeys[0].id, 20f, 1f, 34f, 8f).name = "Storage";
            doc.stairs.Add(new PlanDoc.Stair { id = doc.NewId("stairs_"), storey = doc.storeys[0].id, x = 22f, y = 1.5f, dir = 0 });
            if (!hatchOnly) doc.stairs.Add(new PlanDoc.Stair { id = doc.NewId("stairs_"), storey = "A", x = 7f, y = 2f, dir = 0 });
            {
                // the two rooms of the new storey: only a bookcase joins them
                var top = doc.RoomsOn(doc.storeys[doc.storeys.Count - 1].id).ToList();
                if (top.Count == 2)
                {
                    char side = Mathf.Abs(top[0].x1 - top[1].x0) < 0.02f ? 'E' : Mathf.Abs(top[0].x0 - top[1].x1) < 0.02f ? 'W' : Mathf.Abs(top[0].y1 - top[1].y0) < 0.02f ? 'N' : 'S';
                    var o = PlanOps.Make(doc, "bookcase", top[0], side, side == 'E' || side == 'W' ? (top[0].y0 + top[0].y1) / 2 : (top[0].x0 + top[0].x1) / 2, false);
                    o.id = doc.NewId("bookcase_");
                    string cp = PlanOps.CantPlace(doc, o);
                    if (cp == null) doc.openings.Add(o); else Debug.Log("[House] test: no bookcase upstairs: " + cp);
                }
            }
            var hatch = new PlanDoc.Hatch { id = doc.NewId("hatch_"), storey = doc.storeys[doc.storeys.Count - 1].id, x = 9.5f, y = 4f };
            string hp = PlanOps.HatchProblem(doc, hatch);
            if (hp == null) doc.hatches.Add(hatch);
            Debug.Log($"[House] test: rebuilding ({PlanOps.Problem(doc) ?? "fine"}; hatch: {hp ?? "fine"})");
            YourHouse.Commit(doc, true);
            // the secret doors are opened where anyone watching can learn them, then shut again
            yield return new WaitForSeconds(10f);
            foreach (var d in Together.World.Door.All.ToArray()) if (d != null && d.secret) RequestDoor(d, d.kind == Together.World.Door.Kind.Slide ? 1 : d.StateWanted(d.transform.position));
            yield return new WaitForSeconds(4f);
            foreach (var d in Together.World.Door.All.ToArray()) if (d != null && d.secret) RequestDoor(d, 0);
            Debug.Log("[House] test: opened and shut the secret doors");
            yield return new WaitForSeconds(40f);
            Coverings.Paint(Coverings.RoomOf(Coverings.SurfaceNamed("G_Living_wall_S")), "hearts@pink_on_white");
            Coverings.Paint(new[] { Coverings.SurfaceNamed("G_Living_floor") }, "checker@pink_and_white");
            Debug.Log("[House] test: repainted the living room");
            yield return new WaitForSeconds(25f);
            YourHouse.Commit(null, false);
            Debug.Log("[House] test: back to the house as built");
        }

        System.Collections.IEnumerator TubTest()
        {
            yield return new WaitForSeconds(8f);
            var key = HouseLayout.NewKey();
            var at = new Vector3(-13f, 0f, -6f);
            HouseLayout.Apply(new HouseLayout.State { key = key, id = "hot_tub", present = true, pos = at, rot = Quaternion.Euler(0, 30, 0) }, false);
            Together.Games.GamesHub.Attach(Placed.All[key].gameObject, "hot_tub");
            yield return new WaitForSeconds(1f);
            var tub = Placed.All[key];
            var bench = tub.transform.Find("HotTub_Bench");
            var tb = tub.Bounds;
            Debug.Log($"[Seats] tub test: tub {tb.size.x:0.00} x {tb.size.y:0.00} x {tb.size.z:0.00} at {tb.center}; bench {(bench != null ? "there, top at " + (bench.GetComponent<Renderer>().bounds.max.y - tb.min.y).ToString("0.00") + " m, " + bench.GetComponent<Renderer>().bounds.size.x.ToString("0.00") + " m across, of " + bench.GetComponent<Renderer>().sharedMaterial?.name : "MISSING")}");
            foreach (var off in new[] { new Vector3(0.98f, 0, 0), new Vector3(0, 0, -0.98f), new Vector3(-0.7f, 0, 0.7f) })
            {
                if (!Physics.Raycast(tb.center + off + Vector3.up * 2f, Vector3.down, out var hit, 4f, ~0, QueryTriggerInteraction.Ignore)) { Debug.Log("[Seats] tub test: nothing under " + off); continue; }
                bool ok = Together.World.Seats.TryFind(hit, at + off * 2f, 0f, out var p, out float yaw);
                var flat = new Vector3(p.x - tb.center.x, 0, p.z - tb.center.z);
                var face = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
                Debug.Log($"[Seats] tub test: looked at {hit.collider.name} {off}: sits {ok}, {p.y - tb.min.y:0.00} m above the tub's floor, {flat.magnitude:0.00} m from its middle, on the side looked at {Vector3.Dot(flat.normalized, off.normalized) > 0.9f}, facing the middle {Vector3.Dot(face, -flat.normalized) > 0.95f}");
            }
        }

        System.Collections.IEnumerator LayoutCheck()
        {
            yield return new WaitForSeconds(30f);
            var lines = new System.Collections.Generic.List<string>();
            foreach (var p in Placed.All.Values)
            {
                if (p == null) continue;
                bool shown = p.gameObject.activeInHierarchy;
                if (!p.IsHouseFurniture || !shown || p.transform.position != p.homePosition)
                    lines.Add($"{p.key} {(shown ? "shown" : "hidden")} {p.transform.position.x:0.00},{p.transform.position.y:0.00},{p.transform.position.z:0.00}");
            }
            lines.Sort(System.StringComparer.Ordinal);
            Debug.Log($"[Build] check ({(InRoom ? (IsHost ? "host" : "guest") : "alone")}): {lines.Count} things placed, moved or removed");
            foreach (var l in lines) Debug.Log("[Build] check: " + l);
        }

        System.Collections.IEnumerator BuildTest()
        {
            yield return new WaitForSeconds(20f);
            if (!InRoom || IsHost)
            {
                HouseLayout.Do(new HouseLayout.State { key = HouseLayout.NewKey(), id = "radio_retro", present = true, pos = new Vector3(-12f, 0f, -3f), rot = Quaternion.identity });
                foreach (var p in Placed.All.Values)
                    if (p.label != null && p.label.StartsWith("Sofa")) { var st = HouseLayout.Current(p.key); st.pos += new Vector3(0.5f, 0, 0); HouseLayout.Do(st); break; }
            }
            yield return new WaitForSeconds(6f);
            foreach (var p in Placed.All.Values)
                if (!p.IsHouseFurniture || p.transform.position != p.homePosition)
                    Debug.Log($"[Build] test sees {p.key} ({p.label}) at {p.transform.position}{(p.IsHouseFurniture ? " moved from " + p.homePosition : "")}, radios in house {Together.Media.Radio.All.Count}");
        }

        public void SendBuildTo(HouseLayout.State s, byte to) => SendBuild(s, to);

        void SendBuild(HouseLayout.State s, byte to)
        {
            _w.Reset();
            _w.Put(MsgBuildState);
            _w.Put(s.key);
            _w.Put(s.id ?? "");
            _w.Put(s.present);
            _w.Put(s.pos.x); _w.Put(s.pos.y); _w.Put(s.pos.z);
            _w.Put(s.rot.x); _w.Put(s.rot.y); _w.Put(s.rot.z); _w.Put(s.rot.w);
            // whose doing it is (the host's, when they are building: undoing, or moving a whole room's worth)
            _w.Put(HouseLayout.By != HouseLayout.Nobody || !BuildMode.Active ? HouseLayout.By : (byte)MyId);
            _client.SendToPeer(to, _w, DeliveryMethod.ReliableOrdered);
        }

        /// <summary>The host tells someone who has just arrived how the house is arranged.</summary>
        void SendHouse(byte to)
        {
            var all = HouseLayout.All();
            _w.Reset();
            _w.Put(MsgBuildState);
            _w.Put("RESET");
            _w.Put(all.Count);      // (how many follow, so they know when it has all come; an older game reads no further than RESET)
            _client.SendToPeer(to, _w, DeliveryMethod.ReliableOrdered);
            foreach (var s in all) SendBuild(s, to);
        }

        /// <summary>Leaving a room as a guest: back to my own house.</summary>
        void BuildLeftRoom()
        {
            if (!_showingHostsHouse) return;
            _showingHostsHouse = false;
            HouseLayout.LoadMine();
        }

        bool BuildData(byte type, byte from, NetDataReader r)
        {
            if (type != MsgBuildState) return false;
            if (from != RelayProtocol.HostId) return true;
            string key = r.GetString(); _layoutAt = Time.unscaledTime;
            if (key == "RESET")
            {
                LayoutResets++; _layoutComing = r.AvailableBytes >= 4 ? r.GetInt() : -1; _layoutGot = 0;
                if (BuildMode.Active) BuildMode.Instance.Toggle();
                HouseLayout.ResetToBuilt();
                _showingHostsHouse = true;
                return true;
            }
            var s = new HouseLayout.State
            {
                key = key, id = r.GetString(), present = r.GetBool(),
                pos = new Vector3(r.GetFloat(), r.GetFloat(), r.GetFloat()),
                rot = new Quaternion(r.GetFloat(), r.GetFloat(), r.GetFloat(), r.GetFloat()),
            };
            HouseLayout.ApplyBy(r.AvailableBytes > 0 ? r.GetByte() : HouseLayout.Nobody, s, false);
            _layoutGot++;
            return true;
        }
    }
}
