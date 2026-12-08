using System;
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
    /// Whose walls are standing: the house as it was built, or "your house", made from the floor plan you changed in
    /// build mode. The plan is kept on the host's computer (your_house.json) even while the built house is showing, so
    /// you can go back and forth. In a room the host's house is everyone's: each change is sent to all, someone
    /// arriving is handed it, and a guest's own house comes back when they leave.
    /// </summary>
    public static class YourHouse
    {
        /// <summary>The plan (null until the house is first changed).</summary>
        public static PlanDoc Doc { get; private set; }
        /// <summary>Is your house showing (rather than the house as built)?</summary>
        public static bool On { get; private set; }

        static string FilePath => Path.Combine(Application.persistentDataPath, "your_house.json");

        /// <summary>The plan to edit: yours, or a fresh copy of the built house.</summary>
        public static PlanDoc Editable() => Doc != null ? PlanDoc.FromJson(Doc.ToJson()) : PlanDoc.Built();

        /// <summary>The host (or someone alone) sets the house: this plan, showing or not. Everyone is told; it is saved.</summary>
        public static void Commit(PlanDoc doc, bool on)
        {
            var net = NetGame.Instance;
            if (net != null && net.InRoom && !net.IsHost) return;
            Doc = doc;
            On = on && doc != null;
            HouseBuilder.Show(Doc, On);
            if (net != null && net.InRoom) SendTo(NetGame.Everyone);
            Save();
        }

        static void Save()
        {
            if (!HouseLayout.SaveEnabled) return;
            try
            {
                if (Doc == null) return;
                File.WriteAllText(FilePath, new JObject { ["on"] = On, ["plan"] = JObject.Parse(Doc.ToJson()) }.ToString(Newtonsoft.Json.Formatting.None));
            }
            catch (Exception e) { Debug.LogWarning("[House] couldn't save your house: " + e.Message); }
        }

        /// <summary>My own house back (at the start, and after leaving someone else's room).</summary>
        public static void LoadMine()
        {
            PlanDoc doc = null; bool on = false;
            if (HouseLayout.SaveEnabled)
                try
                {
                    if (File.Exists(FilePath))
                    {
                        var j = JObject.Parse(File.ReadAllText(FilePath));
                        doc = PlanDoc.FromJson(j["plan"].ToString());
                        on = (bool?)j["on"] ?? false;
                    }
                }
                catch (Exception e) { Debug.LogWarning("[House] couldn't read your house: " + e.Message); doc = null; on = false; }
            Doc = doc; On = on && doc != null;
            if (On || HouseBuilder.Yours) HouseBuilder.Show(Doc, On);
        }

        /// <summary>The host hands the house to someone (or everyone): the plan, and how its doors stand.</summary>
        public static void SendTo(byte to)
        {
            var net = NetGame.Instance;
            if (net == null || !net.InRoom || !net.IsHost) return;
            var doors = new JObject();
            if (On) foreach (var d in Door.All) if (d != null && d.gameObject.activeInHierarchy && (d.State != 0 || d.locked)) doors[d.name] = new JArray(d.State, d.locked);
            var header = new JObject { ["on"] = On, ["doors"] = doors };
            net.SendEnvelope(to, "plan", header.ToString(Newtonsoft.Json.Formatting.None), On ? Encoding.UTF8.GetBytes(Doc.ToJson()) : null);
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
            Debug.Log($"[House] the host's house: {doc.rooms.Count} rooms on {doc.storeys.Count} storeys, {doc.openings.Count} doors and windows ({Fingerprint()})");
        }

        /// <summary>A short mark of the house that is standing, the same on every game that shows the same house.</summary>
        public static string Fingerprint()
        {
            if (!HouseBuilder.Yours || HouseBuilder.Doc == null) return "built";
            string json = HouseBuilder.Doc.ToJson();
            uint hash = 2166136261;
            foreach (char c in json) { hash ^= c; hash *= 16777619; }
            return hash.ToString("x8") + "/" + Door.All.Count(d => d != null && d.gameObject.activeInHierarchy);
        }
    }
}
