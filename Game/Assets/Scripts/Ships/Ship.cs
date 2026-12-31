using System;
using System.Collections.Generic;
using System.Linq;
using LiteNetLib.Utils;
using Together.Fly;
using Together.Net;
using UnityEngine;

namespace Together.Ships
{
    /// <summary>A sailing ship one walks about in while she sails. This file is the core the parts hang on: Ship.Sail (Ship.Sail.cs), guns and harm (Ship.Guns.cs,
    /// Ship.Harm.cs), looks and rooms (Ship.Look.cs, Ship.Rooms.cs). Each part has its own Made/Tick/Say here and writes only its own files.</summary>
    [DefaultExecutionOrder(-200)]
    public partial class Ship : Craft
    {
        public static readonly List<Ship> All = new List<Ship>();
        public static Ship Of(string key) => Find(key) as Ship;
        public static Ship Under => (Media.Radio.LocalPlayer()?.Aboard) as Ship;

        public ShipPlan plan; public ShipState state; public Transform model;
        /// <summary>A merchant that sails by herself (owner "").</summary>
        public bool Merchant => string.IsNullOrEmpty(state?.owner);
        /// <summary>The hull's own way: yaw, speed through the water (or air), heel and pitch in degrees; how high above the sea's level (0 afloat).</summary>
        public float Yaw, Speed, Heel, Pitch, High; public bool Flying;
        public readonly Dictionary<string, Transform> nodes = new Dictionary<string, Transform>();
        public Transform Node(string n) => n != null && nodes.TryGetValue(n, out var t) ? t : null;

        partial void SailMade(); partial void GunsMade(); partial void HarmMade(); partial void LookMade(); partial void RoomsMade(); partial void TradeMade();
        partial void SailTick(float dt); partial void GunsTick(float dt); partial void HarmTick(float dt); partial void LookTick(float dt); partial void RoomsTick(float dt); partial void TradeTick(float dt);
        partial void SailGone(); partial void GunsGone(); partial void HarmGone(); partial void LookGone(); partial void RoomsGone();

        public static Ship Make(ShipState s, Transform parent = null)
        {
            var plan = ShipPlan.Get(s.plan); if (plan == null || Find(s.key) != null) return null;
            var go = new GameObject("Ship " + s.key); if (parent != null) go.transform.SetParent(parent, false); go.transform.SetPositionAndRotation(new Vector3(s.x, World_Sea, s.z), Quaternion.Euler(0, s.yaw, 0));
            var ship = go.AddComponent<Ship>(); ship.Set(plan, s); return ship;
        }
        public static float World_Sea => Together.Town.TownPlan.Sea;
        void Set(ShipPlan p, ShipState s)
        {
            plan = p; state = s; Yaw = s.yaw; label = p.name; var pre = Resources.Load<GameObject>("Ships/" + p.id);
            if (pre != null) { model = Instantiate(pre, transform).transform; model.name = "model"; model.localPosition = Vector3.zero; model.localRotation = Quaternion.identity; foreach (var t in model.GetComponentsInChildren<Transform>(true)) nodes[t.name] = t; }
            else { model = new GameObject("model").transform; model.SetParent(transform, false); }
            foreach (var pl in p.places.Where(q => q.kind == "helm" || q.seat)) spots.Add(new Spot { at = pl.At, yaw = pl.yaw, seat = pl.seat, helm = pl.kind == "helm" });
            deck = new Rect(-p.beam / 2, -p.length / 2, p.beam, p.length);
            All.Add(this); Register(s.key); SailMade(); GunsMade(); HarmMade(); LookMade(); RoomsMade(); TradeMade();
        }
        protected override void OnDestroy() { SailGone(); GunsGone(); HarmGone(); LookGone(); RoomsGone(); All.Remove(this); base.OnDestroy(); }
        void Update() { if (plan == null) return; float dt = Mathf.Min(Time.deltaTime, 0.05f); using (Hitches.Took("ships: sailing")) SailTick(dt); using (Hitches.Took("ships: guns")) GunsTick(dt); using (Hitches.Took("ships: harm")) HarmTick(dt); using (Hitches.Took("ships: looks")) LookTick(dt); using (Hitches.Took("ships: rooms")) { RoomsTick(dt); TradeTick(dt); } }

        // ------------------------------------------------------------------ news between the games (reliable, in order)

        /// <summary>The kinds of news, a range for each part: 1-29 sailing, 30-69 guns and harm, 70-99 looks, trade and harbors, 100-119 treasure.</summary>
        public static readonly Dictionary<byte, Action<byte, string, NetDataReader>> Ears = new Dictionary<byte, Action<byte, string, NetDataReader>>();      // (what -> from whom, ship's key, the rest)
        public static void Say(byte what, string key, Action<NetDataWriter> write = null) => NetGame.Instance?.ShipNews(what, key ?? "", write);
        public static void Heard(byte from, NetDataReader r) { byte what = r.GetByte(); string key = r.GetString(80); if (Ears.TryGetValue(what, out var ear)) ear(from, key, r); }
    }
}
