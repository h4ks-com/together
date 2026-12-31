using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Net;
using UnityEngine;

namespace Together.Town
{
    /// <summary>
    /// What has been changed on the island, and only that: buildings and things put up, altered, moved or taken away, and
    /// paving laid. Kept in town.json; in a room the host's island is everyone's. Something that came with the island is
    /// remembered by what it was and where it stood.
    /// </summary>
    public static class TownEdits
    {
        public class Was { public string kind; public float x, y; }
        /// <summary>One thing changed: what stands there now (both null: taken away), and, if it came with the island, what it was.</summary>
        public class Entry { public Was was; public TownPlan.Building b; public TownPlan.Prop p; }
        public class Doc { public Dictionary<string, Entry> things = new Dictionary<string, Entry>(); public List<TownPlan.Strip> paving = new List<TownPlan.Strip>(); }

        public static Doc Now = new Doc();
        static readonly Dictionary<string, TownPlan.Building> _b = new Dictionary<string, TownPlan.Building>(); static readonly Dictionary<string, TownPlan.Prop> _p = new Dictionary<string, TownPlan.Prop>();
        static string _path;
        public static void Path() { if (_path == null) _path = System.IO.Path.Combine(Application.persistentDataPath, "town.json"); }

        class Plain : Newtonsoft.Json.Serialization.DefaultContractResolver
        {
            protected override IList<Newtonsoft.Json.Serialization.JsonProperty> CreateProperties(Type t, MemberSerialization m) { var l = base.CreateProperties(t, m); return l.Where(q => q.Writable && !(t == typeof(TownPlan.Building) && q.PropertyName == "z")).ToList(); }
        }
        static readonly JsonSerializerSettings Set = new JsonSerializerSettings { ContractResolver = new Plain(), NullValueHandling = NullValueHandling.Ignore, Formatting = Formatting.None };
        public static string ToJson(Doc d) => JsonConvert.SerializeObject(d, Set);
        public static Doc FromJson(string s) { var d = JsonConvert.DeserializeObject<Doc>(s, Set) ?? new Doc(); d.things ??= new Dictionary<string, Entry>(); d.paving ??= new List<TownPlan.Strip>(); return d; }

        static Doc Mine()
        {
            try { if (HouseLayout.SaveEnabled && _path != null && File.Exists(_path)) return FromJson(File.ReadAllText(_path)); }
            catch (Exception e) { Debug.LogWarning("[Town] couldn't read what was changed on the island: " + e.Message); }
            return new Doc();
        }
        static void Save()
        {
            if (!HouseLayout.SaveEnabled || _path == null) return;
            using var savingHere = Hitches.Took("saving", "the island"); try { File.WriteAllText(_path + ".new", ToJson(Now)); if (File.Exists(_path)) File.Replace(_path + ".new", _path, _path + ".old"); else File.Move(_path + ".new", _path); }
            catch (Exception e) { Debug.LogWarning("[Town] couldn't save what was changed on the island: " + e.Message); }
        }

        /// <summary>Before the ground is thought out (away from the main thread): the island as it was made, remembered; then what was changed on it.</summary>
        public static void Apply(TownPlan plan)
        {
            _b.Clear(); _p.Clear(); foreach (var b in plan.buildings) _b[b.id] = b; foreach (var p in plan.props) _p[p.id] = p;
            Now = Settle(Mine());
            foreach (var kv in Now.things)
            {
                plan.buildings.RemoveAll(b => b.id == kv.Key); int i = plan.props.FindIndex(p => p.id == kv.Key); if (i >= 0) { plan.Unbridge(plan.props[i]); plan.props.RemoveAt(i); }
                if (kv.Value.b != null) plan.buildings.Add(kv.Value.b.Copy()); if (kv.Value.p != null) { plan.props.Add(kv.Value.p.Copy()); plan.Bridged(kv.Value.p); }
            }
            plan.strips.AddRange(Now.paving); plan.Reindex();
        }
        // numbers may have shifted if the island was made anew by a later version: find each thing again by what it was and where
        static Doc Settle(Doc d)
        {
            var o = new Doc { paving = d.paving };
            foreach (var kv in d.things)
            {
                string id = kv.Key; var w = kv.Value.was; if (id.StartsWith("green-")) { o.things[id] = new Entry { was = w, b = kv.Value.b?.Copy(), p = kv.Value.p?.Copy() }; continue; }      // (known by its place, and put out later: Also)
                if (w != null)
                {
                    bool same = _b.TryGetValue(id, out var b) ? b.style.ToString() == w.kind && Mathf.Abs(b.x - w.x) + Mathf.Abs(b.y - w.y) < 0.5f : _p.TryGetValue(id, out var p) && p.kind == w.kind && Mathf.Abs(p.x - w.x) + Mathf.Abs(p.y - w.y) < 0.5f;
                    if (!same)
                    {
                        string at = null; float bd = 3f; foreach (var q in _b.Values) if (q.style.ToString() == w.kind) { float e = (q.Centre - new Vector2(w.x, w.y)).magnitude; if (e < bd) { bd = e; at = q.id; } }
                        foreach (var q in _p.Values) if (q.kind == w.kind) { float e = (q.P - new Vector2(w.x, w.y)).magnitude; if (e < bd) { bd = e; at = q.id; } }
                        if (at == null) { if (kv.Value.b == null && kv.Value.p == null) continue; at = "n" + id; w = null; }      // (what it stood for is gone; what was put there stays)
                        id = at;
                    }
                }
                var v = new Entry { was = w, b = kv.Value.b?.Copy(), p = kv.Value.p?.Copy() }; if (v.b != null) v.b.id = id; if (v.p != null) v.p.id = id; o.things[id] = v;
            }
            return o;
        }

        public static string NewId() { string s; do s = "new" + UnityEngine.Random.Range(100000, 999999); while (Now.things.ContainsKey(s)); return s; }
        public static bool MayI { get { var net = NetGame.Instance; return net == null || !net.InRoom || net.IsHost; } }

        /// <summary>What an entry is with this standing there instead.</summary>
        static Entry Make(string id, TownPlan.Building b, TownPlan.Prop p)
        {
            Was w = _b.TryGetValue(id, out var ob) ? new Was { kind = ob.style.ToString(), x = ob.x, y = ob.y } : _p.TryGetValue(id, out var op) ? new Was { kind = op.kind, x = op.x, y = op.y } : null;
            return w == null && b == null && p == null ? null : new Entry { was = w, b = b?.Copy(), p = p?.Copy() };
        }
        public static Doc Copy(Doc d) => new Doc { things = new Dictionary<string, Entry>(d.things), paving = new List<TownPlan.Strip>(d.paving) };
        /// <summary>The changes as they would be with one building (or thing) put up, altered, or taken away (null).</summary>
        public static Doc With(string id, TownPlan.Building b) { var d = Copy(Now); var e = Make(id, b, null); if (e == null) d.things.Remove(id); else d.things[id] = e; return d; }
        public static Doc With(string id, TownPlan.Prop p) { var d = Copy(Now); var e = Make(id, null, p); if (e == null) d.things.Remove(id); else d.things[id] = e; return d; }
        public static Doc With(TownPlan.Strip s) { var d = Copy(Now); d.paving.Add(s); return d; }

        /// <summary>The host (or someone alone) changes the island. Everyone is told; it is saved.</summary>
        public static bool Commit(Doc d)
        {
            if (!MayI || !Town.Ready) return false; Show(d); Save(); var net = NetGame.Instance; if (net != null && net.InRoom) SendTo(NetGame.Everyone); return true;
        }

        /// <summary>Makes the standing island the one these changes say: only what differs is touched.</summary>
        public static void Show(Doc d)
        {
            var t = Town.One; if (t == null || !Town.Ready) { Now = d; return; }
            string J(Entry e) => e == null ? "" : JsonConvert.SerializeObject(e, Set); var ids = new HashSet<string>(Now.things.Keys); ids.UnionWith(d.things.Keys); bool many = false; var bs = new List<(string, TownPlan.Building)>();
            foreach (var id in ids)
            {
                Now.things.TryGetValue(id, out var a); d.things.TryGetValue(id, out var b); if (ReferenceEquals(a, b) || J(a) == J(b)) continue;
                bool house = a?.b != null || b?.b != null || _b.ContainsKey(id), prop = a?.p != null || b?.p != null || _p.ContainsKey(id);
                if (house) bs.Add((id, b != null ? b.b?.Copy() : _b.TryGetValue(id, out var ob) ? ob.Copy() : null));
                if (prop) { var was = t.Plan.props.Find(x => x.id == id); if (was != null) t.Plan.Unbridge(was); var to = b != null ? b.p?.Copy() : _p.TryGetValue(id, out var op) ? op.Copy() : null; t.things.Set(id, to); if (to != null) t.Plan.Bridged(to); many = true; }
            }
            if (bs.Count > 0) t.SetBuildings(bs); else if (many) t.WalksChanged();
            bool paved = d.paving.Count != Now.paving.Count || d.paving.Where((s, i) => !s.Same(Now.paving[i])).Any();
            if (paved) { t.Plan.strips.RemoveAll(s => s.top); t.Plan.strips.AddRange(d.paving); t.Pave(d.paving.Count == Now.paving.Count + 1 && d.paving.Take(Now.paving.Count).Zip(Now.paving, (x, y) => x.Same(y)).All(x => x) ? d.paving.Last() : (TownPlan.Strip?)null); }
            Now = d; Together.World.Vistas.CityEdited();
        }
        /// <summary>The city's buildings (its things) as they came, whatever was made of them since.</summary>
        public static List<TownPlan.Building> Came(List<TownPlan.Building> now) { var l = new List<TownPlan.Building>(now.Count); foreach (var b in now) if (!Now.things.ContainsKey(b.id)) l.Add(b); foreach (var id in Now.things.Keys) if (_b.TryGetValue(id, out var b)) l.Add(b); return l; }
        public static List<TownPlan.Prop> Came(List<TownPlan.Prop> now) { var l = new List<TownPlan.Prop>(now.Count); foreach (var p in now) if (!Now.things.ContainsKey(p.id)) l.Add(p); foreach (var id in Now.things.Keys) if (_p.TryGetValue(id, out var p)) l.Add(p); return l; }
        /// <summary>Another thing that came with the city (a bench of its gardens, put out later than the rest). True: it stands there still as it came.</summary>
        public static bool Also(TownPlan.Prop p) { _p[p.id] = p; return !Now.things.ContainsKey(p.id); }

        // ------------------------------------------------------------------ in a room

        public static void SendTo(byte to)
        {
            var net = NetGame.Instance; if (net == null || !net.InRoom || !net.IsHost || Town.One == null) return;
            net.SendEnvelope(to, "town", "{}", Encoding.UTF8.GetBytes(ToJson(Now)));
        }
        static Doc _waiting;
        public static void Heard(byte[] data)
        {
            if (data == null) return; if (BuildMode.Active) BuildMode.Instance.Toggle(); _waiting = FromJson(Encoding.UTF8.GetString(data)); Ready();
        }
        /// <summary>The island has just been put up: what the host said about it meanwhile.</summary>
        public static void Ready() { if (_waiting == null || !Town.Ready) return; Show(Settle(_waiting)); _waiting = null; Debug.Log($"[Town] the host's island: {Print()}"); }
        /// <summary>My own island back, after somebody else's room.</summary>
        public static void LoadMine() { _waiting = null; if (Town.Ready) Show(Settle(Mine())); }
        public static string Print() { uint h = 2166136261; foreach (char c in ToJson(Now)) { h ^= c; h *= 16777619; } return $"{h:x8}, {Now.things.Count} things changed, {Now.paving.Count} pieces of paving"; }
    }
}
