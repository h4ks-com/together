using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using Together.Net;
using Together.World;
using UnityEngine;

namespace Together.Build
{
    /// <summary>
    /// The house. Until its floor plan is first changed in build mode it is the house as it was built; from then on it is
    /// "your house", made from that plan (kept on the host's computer, your_house.json), and there is no other: nothing
    /// switches between the two (there was a switch once, and it only confused). "Start again from as built" in the plan
    /// tools undoes every change, on asking. In a room the host's house is everyone's: each change is sent to all, someone
    /// arriving is handed it, and a guest's own house comes back when they leave.
    /// </summary>
    public static class YourHouse
    {
        /// <summary>The plan (null until the house is first changed).</summary>
        public static PlanDoc Doc => TownSite ? Together.Town.Opened.SiteDoc(Site) : Site != null ? Street.PlotDoc(Site) : _doc;
        static PlanDoc _doc;
        static bool _on;
        /// <summary>Has the house been changed from how it was built (so it is made from your plan)?</summary>
        public static bool On => Site != null ? Doc != null : _on;

        /// <summary>The plot of the street whose house the floor plan tools are working on (null: the first house).
        /// While it is set, "the plan" and "your house" here mean that plot's house.</summary>
        public static string Site { get; private set; }
        /// <summary>The site is a town building opened up ("town:b123", Town/Opened.cs): its plan stands turned along its street.</summary>
        public static bool TownSite => Site != null && Site.StartsWith("town:");
        /// <summary>Plan to world for the plan being worked on (identity but for a town building).</summary>
        public static Matrix4x4 Frame => TownSite ? Together.Town.Opened.SiteFrame(Site) : Matrix4x4.identity;

        /// <summary>Turns the floor plan tools to the house on a plot (null: back to the first house).</summary>
        public static void Work(string plotId)
        {
            if (plotId != null && plotId.StartsWith("town:"))
            {
                var inner = Together.Town.Opened.SiteLand(plotId);
                Site = inner != null ? plotId : null; PlanDoc.SiteLand = inner;
                return;
            }
            var p = plotId != null ? Street.Plot(plotId) : null;
            Site = p?.id;
            PlanDoc.SiteLand = p != null ? new PlanDoc.Rect4(p.x0 + 0.75f, p.y0 + 0.75f, p.x1 - 0.75f, p.y1 - 0.75f) : (PlanDoc.Rect4?)null;
        }

        /// <summary>A plan with one empty floor, for a plot with no house yet.</summary>
        static PlanDoc Empty(string plotId)
        {
            var d = new PlanDoc { shaftStoreys = 0, shaft = new float[] { 0, 0, 0, 0 }, tag = plotId + "_", next = 1 };
            d.storeys.Add(new PlanDoc.Storey { id = plotId + "_G", name = "Downstairs", z = 0, h = 2.6f });
            return d;
        }

        /// <summary>Things that were put away when the house could still be switched back to how it was built (they stood in
        /// rooms only your house has). They are owed back, where they were: BringBack does it.</summary>
        static readonly List<HouseLayout.State> _away = new List<HouseLayout.State>();
        public static int Away => _away.Count;

        /// <summary>The room of this plan that something stands in (by its middle), or null.</summary>
        public static PlanDoc.Room RoomHolding(PlanDoc d, Bounds b)
        {
            var c = d.frame.inverse.MultiplyPoint3x4(b.center);      // (a town building's plan stands turned: Town/Opened.cs)
            foreach (var s in d.storeys)
            {
                if (c.y < s.z - 0.1f || c.y >= s.z + s.h + 0.2f) continue;
                var r = d.RoomAt(s.id, -c.x, -c.z);
                if (r != null) return r;
            }
            return null;
        }

        /// <summary>The things that stand in a room of one plan and would be in no room of the other (their room, or
        /// their whole storey, is gone).</summary>
        public static List<Placed> ThingsLost(PlanDoc before, PlanDoc after)
        {
            var lost = new List<Placed>();
            foreach (var p in Placed.All.Values)
            {
                if (p == null || !p.gameObject.activeInHierarchy) continue;
                var b = p.Bounds;
                if (RoomHolding(before, b) != null && RoomHolding(after, b) == null) lost.Add(p);
            }
            return lost;
        }

        static HouseLayout.State Gone(HouseLayout.State s) => new HouseLayout.State { key = s.key, id = s.id, present = false, pos = s.pos, rot = s.rot };

        /// <summary>Takes things out of the house, and says how each was (to bring it back just as it stood).</summary>
        public static List<(HouseLayout.State was, HouseLayout.State now)> TakeOut(List<Placed> things)
        {
            var steps = new List<(HouseLayout.State, HouseLayout.State)>();
            if (things == null) return steps;
            // (all noted first: taking a chess board out takes its pieces with it)
            foreach (var p in things) if (p != null && p.key != null) { var was = HouseLayout.Current(p.key); steps.Add((was, Gone(was))); }
            foreach (var (_, now) in steps) HouseLayout.Apply(now, true);
            return steps;
        }

        static string FilePath => Path.Combine(Application.persistentDataPath, "your_house.json");

        /// <summary>The plan to edit: yours, or a fresh copy of the built house.</summary>
        public static PlanDoc Editable() => Site != null ? (Doc != null ? PlanDoc.FromJson(Doc.ToJson()) : Empty(Site)) : _doc != null ? PlanDoc.FromJson(_doc.ToJson()) : PlanDoc.Built();

        /// <summary>The host (or someone alone) sets the house: this plan, showing or not. Everyone is told; it is saved.</summary>
        public static void Commit(PlanDoc doc, bool on)
        {
            if (TownSite) { Together.Town.Opened.SetPlan(Site, doc); return; }
            if (Site != null) { Street.SetHouse(Site, doc); return; }
            var net = NetGame.Instance;
            if (net != null && net.InRoom && !net.IsHost) return;
            // (a plan is the house: "on" is kept only for what still calls with it. With no plan at all, the house as built stands)
            _doc = doc; _on = doc != null;
            HouseBuilder.Show(_doc, _on);
            BringBack();
            if (net != null && net.InRoom) SendTo(NetGame.Everyone);
            Save();
        }

        /// <summary>What was put away comes back, where it stood, once the house and its layout are both in place.</summary>
        public static void BringBack()
        {
            if (_away.Count == 0 || !_on || !HouseBuilder.Yours || !HouseLayout.Loaded || Site != null) return;
            var net = NetGame.Instance; if (net != null && net.InRoom && !net.IsHost) return;
            var back = _away.ToList(); _away.Clear();
            foreach (var s in back) HouseLayout.Apply(s, true);
            Debug.Log($"[House] {back.Count} things that had been put away are back in your house");
            Save();
        }

        static void Save()
        {
            if (!HouseLayout.SaveEnabled) return;
            using var savingHere = Hitches.Took("saving", "the house"); try
            {
                if (_doc == null) return;
                var away = new JArray(_away.Select(s => new JObject { ["key"] = s.key, ["id"] = s.id, ["pos"] = new JArray(s.pos.x, s.pos.y, s.pos.z), ["rot"] = new JArray(s.rot.x, s.rot.y, s.rot.z, s.rot.w) }).ToArray());
                File.WriteAllText(FilePath, new JObject { ["on"] = _on, ["plan"] = JObject.Parse(_doc.ToJson()), ["away"] = away }.ToString(Newtonsoft.Json.Formatting.None));
            }
            catch (Exception e) { Debug.LogWarning("[House] couldn't save your house: " + e.Message); }
        }

        /// <summary>My own house back (at the start, and after leaving someone else's room).</summary>
        public static void LoadMine()
        {
            if (_shownForTest) return;      // (an automated run in her house: tests read no saves, and "none" here used to put the house as built back)
            // an automated run in her house (-tg-yourhouse) shows it here, at the very moment her own game shows it: after
            // the scene's doors and things have started. (Until 2026-12-24 it was shown earlier, before they had, and a
            // test never met the house in the state she plays in: its put-away doors were unmeasured there.)
            if (TestInMine) { ShowMineForTest(); if (_shownForTest) return; }
            PlanDoc doc = null; bool on = false;
            _away.Clear();
            if (HouseLayout.SaveEnabled)
                try
                {
                    if (File.Exists(FilePath))
                    {
                        var j = JObject.Parse(File.ReadAllText(FilePath));
                        doc = PlanDoc.FromJson(j["plan"].ToString());
                        on = true;      // (a file from when the house could be switched says whether it was "on": no more, a plan is the house)
                        foreach (var a in j["away"] as JArray ?? new JArray())
                        {
                            var p = (JArray)a["pos"]; var r = (JArray)a["rot"];
                            _away.Add(new HouseLayout.State { key = (string)a["key"], id = (string)a["id"], present = true, pos = new Vector3((float)p[0], (float)p[1], (float)p[2]), rot = new Quaternion((float)r[0], (float)r[1], (float)r[2], (float)r[3]) });
                        }
                    }
                }
                catch (Exception e) { Debug.LogWarning("[House] couldn't read your house: " + e.Message); doc = null; on = false; }
            _doc = doc; _on = on && doc != null;
            if (_on || HouseBuilder.Yours) HouseBuilder.Show(_doc, _on);
            BringBack();
        }

        /// <summary>An automated run (-tg-yourhouse): the house she really plays in, read from her plan and never written.</summary>
        static bool _shownForTest;
        static bool TestInMine { get { var a = Environment.GetCommandLineArgs(); return Array.IndexOf(a, "-tg-autotest") >= 0 && Array.IndexOf(a, "-tg-yourhouse") >= 0; } }
        public static void ShowMineForTest()
        {
            try
            {
                if (!File.Exists(FilePath)) return;
                var j = JObject.Parse(File.ReadAllText(FilePath));
                _doc = PlanDoc.FromJson(j["plan"].ToString()); _on = true; _away.Clear();
                foreach (var a in j["away"] as JArray ?? new JArray())
                {
                    var p = (JArray)a["pos"]; var r = (JArray)a["rot"];
                    _away.Add(new HouseLayout.State { key = (string)a["key"], id = (string)a["id"], present = true, pos = new Vector3((float)p[0], (float)p[1], (float)p[2]), rot = new Quaternion((float)r[0], (float)r[1], (float)r[2], (float)r[3]) });
                }
                HouseBuilder.Show(_doc, true); _shownForTest = true; BringBack();
                Debug.Log($"[House] test: her own house is showing (read only): {_doc.storeys.Count} stories, {_doc.rooms.Count} rooms");
            }
            catch (Exception e) { Debug.LogWarning("[House] test: couldn't show her house: " + e.Message); }
        }

        /// <summary>The host hands the house to someone (or everyone): the plan, and how its doors stand.</summary>
        public static void SendTo(byte to)
        {
            var net = NetGame.Instance;
            if (net == null || !net.InRoom || !net.IsHost) return;
            var doors = new JObject();
            if (_on) foreach (var d in Door.All) if (d != null && (d.State != 0 || d.locked)) doors[d.name] = new JArray(d.State, d.locked);
            var header = new JObject { ["on"] = _on, ["doors"] = doors };
            net.SendEnvelope(to, "plan", header.ToString(Newtonsoft.Json.Formatting.None), _on ? Encoding.UTF8.GetBytes(_doc.ToJson()) : null);
        }

        /// <summary>A guest hears what the host's house is.</summary>
        public static void Heard(string header, byte[] data)
        {
            var h = JObject.Parse(header);
            bool on = (bool?)h["on"] ?? false;
            if (BuildMode.Active) BuildMode.Instance.Toggle();
            if (!on) { if (HouseBuilder.Yours) HouseBuilder.Show(null, false); return; }
            var doc = PlanDoc.FromJson(Encoding.UTF8.GetString(data));
            HouseBuilder.Show(doc, true);
            if (h["doors"] is JObject doors)
                foreach (var d in Door.All)
                {
                    if (d == null || !(doors[d.name] is JArray a) || a.Count < 2) continue;
                    d.SetLocked((bool)a[1]);
                    d.Set((int)a[0]);
                }
            Debug.Log($"[House] the host's house: {doc.rooms.Count} rooms on {doc.storeys.Count} stories, {doc.openings.Count} doors and windows ({Fingerprint()})");
        }

        /// <summary>A short mark of the house that is standing, the same on every game that shows the same house.</summary>
        public static string Fingerprint()
        {
            if (!HouseBuilder.Yours || HouseBuilder.Doc == null) return "built";
            string json = HouseBuilder.Doc.ToJson();
            uint hash = 2166136261;
            foreach (char c in json) { hash ^= c; hash *= 16777619; }
            return hash.ToString("x8") + "/" + Door.All.Count(d => d != null);
        }
    }
}
