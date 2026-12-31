using LiteNetLib;
using LiteNetLib.Utils;
using Together.World;
using UnityEngine;

namespace Together.Net
{
    /// <summary>
    /// Doors are shared: the host's game decides whether each is open, shut or locked, and tells everyone.
    /// Anyone can open and shut an unlocked door; only the host can lock and unlock (L).
    /// </summary>
    public partial class NetGame
    {
        const byte MsgDoorRequest = 12, MsgDoorState = 13, MsgDoorLock = 14;

        /// <summary>A line shown to this player only (bottom left, with the chat).</summary>
        public void Notice(string line)
        {
            string l = (line ?? "").ToLowerInvariant();
            Together.UI.Toasts.Say(l.Contains("lock") ? "door" : l.Contains("rack") || l.Contains("someone else has") ? "game" : l.Contains("tv") || l.Contains("computer") || l.Contains("web") ? "tv" : "sparkle", line);
        }

        /// <summary>The local player wants this door open (+1 or -1, the way it swings) or shut (0).</summary>
        /// <summary>Propped: held open on purpose (it stays until shut); otherwise it shuts by itself behind whoever went through.</summary>
        public void RequestDoor(Door door, int state, bool propped = false)
        {
            if (door == null || door.locked) return;
            door.askedAt = Time.time;
            if (!InRoom) { door.Set(state, propped); return; }
            if (IsHost) { door.Set(state, propped); BroadcastDoor(door, RelayProtocol.Everyone); return; }
            door.Set(state, propped);      // at once here; the host's word follows
            _w.Reset();
            _w.Put(MsgDoorRequest);
            PutDoor(door);
            _w.Put((sbyte)state);
            _w.Put(propped);
            _client.SendToHost(_w, DeliveryMethod.ReliableOrdered);
        }

        /// <summary>Use on a door: prop it open (it stays), or let a propped one shut.</summary>
        public void UseDoor(Door door, Vector3 from)
        {
            if (door == null || door.locked) return;
            if (door.State == 0) RequestDoor(door, door.StateWanted(from), true);
            else if (!door.Propped) RequestDoor(door, door.State, true);
            else RequestDoor(door, 0);
        }

        /// <summary>This player's body has run into a door's leaf, going this way: an unlocked one gives way.</summary>
        public void PushDoor(Door door, Vector3 feet, Vector3 moving)
        {
            if (door == null || door.State != 0 || !door.WalkThrough || Time.time - door.askedAt < 0.25f) return;
            if (door.Pushed(feet, moving)) RequestDoor(door, door.StateWanted(feet));
        }

        bool _doorTestStarted;

        /// <summary>Test (-tg-doortest): the player walks through the nearest ordinary door and back; what the door did is logged.</summary>
        System.Collections.IEnumerator DoorTest()
        {
            yield return new WaitForSeconds(6f);
            Door door = null; float best = float.MaxValue;
            foreach (var d in Door.All)
            {
                if (d == null || !d.WalkThrough || d.kind != Door.Kind.Swing || d.Width < 0.6f) continue;
                // a door with clear floor on both sides, so the walk is a fair one
                Vector3 n = Vector3.Cross(Vector3.up, d.Along), f0 = d.Doorway; f0.y -= 1f;
                bool clear = true;
                foreach (float side in new[] { 1f, -1f })
                {
                    Vector3 from = f0 + n * side * 1.9f;
                    if (Physics.CheckCapsule(from + Vector3.up * 0.45f, from + Vector3.up * 1.5f, 0.32f, ~0, QueryTriggerInteraction.Ignore)
                        || Physics.CapsuleCast(from + Vector3.up * 0.45f, from + Vector3.up * 1.5f, 0.3f, -n * side, 1.3f, ~0, QueryTriggerInteraction.Ignore)
                        || !Physics.Raycast(from + Vector3.up * 0.5f, Vector3.down, 0.8f, ~0, QueryTriggerInteraction.Ignore)) { clear = false; break; }
                }
                if (!clear) continue;
                float dist = (d.Doorway - _me.transform.position).sqrMagnitude;
                if (dist < best) { best = dist; door = d; }
            }
            if (door == null) { Debug.Log("[DoorTest] no ordinary door found"); yield break; }
            var cc = _me.GetComponent<CharacterController>();
            AutoWalkPaused = true;
            cc.enabled = true;
            Vector3 normal = Vector3.Cross(Vector3.up, door.Along);
            Vector3 feet = door.Doorway; feet.y -= 1f;
            for (int pass = 0; pass < 2; pass++)
            {
                Vector3 dir = pass == 0 ? normal : -normal;
                _me.Warp(feet - dir * 1.9f + Vector3.up * 0.05f);
                yield return new WaitForSeconds(1.2f);
                Debug.Log($"[DoorTest] {door.name}, {door.Width:0.00} m wide: starting 1.9 m from it; it is {(door.State == 0 ? "shut" : "OPEN (wrong)")}");
                float t0 = Time.time, openedAt = -1f, step = 0f, swung = 0f; float startAcross = Vector3.Dot(_me.transform.position - feet, dir);
                while (Time.time - t0 < 2.6f)
                {
                    step += Time.deltaTime;
                    if (step >= 0.02f) { cc.Move(dir * 1.6f * step + Vector3.down * 0.02f); step = 0f; }      // (a test copy runs thousands of frames a second: steps that small don't move a body)
                    if (openedAt < 0f && door.State != 0) openedAt = Time.time - t0;
                    if (door.State != 0 && !door.Moving) { var lr = door.GetComponentInChildren<Renderer>(); if (lr != null) swung = Vector3.Dot(lr.bounds.center - door.Doorway, dir); }
                    yield return null;
                }
                float across = Vector3.Dot(_me.transform.position - feet, dir);
                Debug.Log($"[DoorTest] walked at it: it opened by itself {(openedAt >= 0 ? "after " + openedAt.ToString("0.00") + " s" : "NEVER")}, swinging {(swung == 0f ? "?" : swung > 0 ? "away from the walker" : "TOWARDS the walker (wrong)")} (its middle {swung:0.00} m beyond the doorway); the walker went from {startAcross:0.00} m to {across:0.00} m ({(across > 0.9f ? "through" : "NOT through")}); propped: {door.Propped}");
                float t1 = Time.time;
                while (Time.time - t1 < 5f && (door.State != 0 || door.Moving)) yield return null;
                Debug.Log($"[DoorTest] behind the walker it {(door.State == 0 ? "shut by itself after " + (Time.time - t1).ToString("0.0") + " s" : "STAYED OPEN (wrong)")}");
            }
            // Use props it open; it stays; Use again lets it shut
            _me.Warp(feet - normal * 1.6f + Vector3.up * 0.05f);
            yield return new WaitForSeconds(1.5f);
            UseDoor(door, _me.transform.position);
            yield return new WaitForSeconds(4f);
            Debug.Log($"[DoorTest] Use on it: {(door.State != 0 && door.Propped ? "propped open, still open after 4 s" : "NOT propped (wrong): state " + door.State)}");
            UseDoor(door, _me.transform.position);
            yield return new WaitForSeconds(1.5f);
            Debug.Log($"[DoorTest] Use again: {(door.State == 0 ? "shut" : "STILL OPEN (wrong)")}");
            // a locked door stays shut when walked into
            door.SetLocked(true);
            _me.Warp(feet - normal * 1.9f + Vector3.up * 0.05f);
            yield return new WaitForSeconds(0.8f);
            float t2 = Time.time;
            float step2 = 0f;
            while (Time.time - t2 < 2f) { step2 += Time.deltaTime; if (step2 >= 0.02f) { cc.Move(normal * 1.6f * step2 + Vector3.down * 0.02f); step2 = 0f; } yield return null; }
            Debug.Log($"[DoorTest] locked and walked into: {(door.State == 0 ? "stays shut" : "OPENED (wrong)")}; the walker stopped {Vector3.Dot(_me.transform.position - feet, normal):0.00} m from it (negative is before the door)");
            door.SetLocked(false);
            Debug.Log("[DoorTest] done");
        }

        Vector3 _doorLastPos, _doorVel;
        float _doorDt;
        readonly System.Collections.Generic.List<Collider> _doorCols = new System.Collections.Generic.List<Collider>();

        /// <summary>Doors people walk through: this player's own steps open the door ahead (it swings away from them), the
        /// leaf of a door that is open that way doesn't stand in their way, and the game that decides for the room shuts
        /// each one once nobody is at it.</summary>
        void DoorsUpdate()
        {
            float dt = Time.deltaTime;
            if (_me == null || dt <= 0f) return;
            if (_doorTestStarted && AutoWalkPaused && !_me.GetComponent<CharacterController>().enabled) _me.GetComponent<CharacterController>().enabled = true;
            if (!_doorTestStarted && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-doortest") >= 0) { _doorTestStarted = true; StartCoroutine(DoorTest()); }
            if (!_doorPushStarted && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-doorpush") >= 0) { _doorPushStarted = true; StartCoroutine(DoorPushTest()); }
            if (_doorPushStarted && AutoWalkPaused && !_me.GetComponent<CharacterController>().enabled && _me.transform.position.y < 20f) _me.GetComponent<CharacterController>().enabled = true;
            Vector3 pos = _me.transform.position;
            // which way this player is going, measured over a twentieth of a second (not frame to frame)
            _doorDt += dt;
            if (_doorDt >= 0.05f)
            {
                _doorVel = (pos - _doorLastPos) / _doorDt;
                if (_doorVel.sqrMagnitude > 400f) _doorVel = Vector3.zero;      // a jump from one place to another isn't walking
                _doorLastPos = pos;
                _doorDt = 0f;
            }
            Vector3 vel = _doorVel;
            var mine = _me.GetComponent<CharacterController>();
            // everybody a leaf has to go round
            Door.Bodies.Clear();
            Door.Bodies.Add((_me.transform, mine != null ? mine.radius * _me.transform.lossyScale.x : 0.25f));
            foreach (var p in _players.Values) if (p != null) Door.Bodies.Add((p.transform, 0.25f));
            foreach (var n in Together.Build.Npc.All) if (n != null && n.Present) Door.Bodies.Add((n.transform, 0.25f));
            bool decides = !InRoom || IsHost;
            foreach (var d in Door.All)
            {
                if (d == null || d.secret || d.worksAnother != null) continue;
                // the shop's door, locked: whoever walks into it is told when it opens
                if (d.locked && d.State == 0 && Time.time - _closedToldAt > 8f && Together.Build.Npc.IsShopDoor(d) && d.InTheWay(pos, vel))
                {
                    _closedToldAt = Time.time;
                    Together.UI.Toasts.Say("door", Together.Build.Npc.ClosedLine() + " Use on the door knocks.", "shop");
                }
                // walking into a shut one opens it away from the walker
                if (d.State == 0 && d.WalkThrough && Time.time - d.askedAt > 0.6f && d.InTheWay(pos, vel))
                    RequestDoor(d, d.StateWanted(pos));
                // a door open that way, or on its way open or shut, lets this player's body through its leaf (it swings
                // ahead of them; only one propped open and standing still is solid)
                bool pass = d.Ajar && (!d.Propped || d.Moving);
                if (pass != d.passable && mine != null)
                {
                    d.passable = pass;
                    d.GetComponentsInChildren(_doorCols);
                    foreach (var c in _doorCols) if (c != null && !c.isTrigger) Physics.IgnoreCollision(c, mine, pass);
                }
                // shut again once nobody is at it
                if (!decides || d.State == 0 || d.Propped || d.locked) continue;
                bool someone = d.SomeoneAt(pos);
                if (!someone) foreach (var n in Together.Build.Npc.All) if (n != null && n.Present && d.SomeoneAt(n.Position)) { someone = true; break; }
                if (!someone) foreach (var p in _players.Values) if (p != null && d.SomeoneAt(p.transform.position)) { someone = true; break; }
                if (!someone) foreach (var t in Door.Walkers) if (t != null && d.SomeoneAt(t.position)) { someone = true; break; }      // (a restaurant's customers)
                if (someone) { d.clearSince = -1f; continue; }
                if (d.clearSince < 0f) d.clearSince = Time.time;
                if (d.Moving || Time.time - d.clearSince < 0.9f) continue;
                d.Set(0);
                if (InRoom) BroadcastDoor(d, RelayProtocol.Everyone);
            }
        }

        /// <summary>The local player pressed L on a door. Only the host's game may lock or unlock.</summary>
        public void RequestLock(Door door)
        {
            if (door == null) return;
            if (Together.Build.Npc.IsHers(door))
            {
                string line = Together.Build.Npc.KeyLine(door);
                Together.UI.Toasts.Say("door", line, "lock");
                return;
            }
            if (InRoom && !IsHost) { Together.UI.Toasts.Say("door", "Only the host can lock and unlock doors."); return; }
            door.SetLocked(!door.locked);
            Together.UI.Toasts.Say("door", door.locked ? "Locked." : "Unlocked.", "lock");
            if (InRoom) BroadcastDoor(door, RelayProtocol.Everyone);
        }

        /// <summary>The game that decides locks or unlocks a door without anyone pressing anything (the shopkeeper's own doors).</summary>
        public void SetDoorLock(Door door, bool locked)
        {
            if (door == null || door.locked == locked || (InRoom && !IsHost)) return;
            door.SetLocked(locked);
            if (InRoom) BroadcastDoor(door, RelayProtocol.Everyone);
        }

        float _closedToldAt = -99f;

        // The doors of houses that stand only while somebody is near go by name, not by number: one game may have such a house
        // up a moment before another does. What was said about a door that isn't here yet waits for it.
        const byte FarDoor = 255;
        readonly System.Collections.Generic.Dictionary<int, (int state, bool locked, bool propped)> _doorSaid = new System.Collections.Generic.Dictionary<int, (int, bool, bool)>();
        void PutDoor(Door door) { if (door.streamed) { _w.Put(FarDoor); _w.Put(door.Far); } else _w.Put((byte)door.Id); }
        static Door FarOne(int far) { foreach (var d in Door.All) if (d != null && d.streamed && d.Far == far) return d; return null; }
        /// <summary>A house has just been put up here: its doors stand as they were last said to.</summary>
        public void DoorsCame(System.Collections.Generic.IEnumerable<Door> came)
        {
            if (_doorSaid.Count == 0) return; foreach (var d in came) if (d != null && _doorSaid.TryGetValue(d.Far, out var s)) { d.SetLocked(s.locked); if (s.state != d.State || s.propped != d.Propped) d.Set(s.state, s.propped); }
        }
        /// <summary>A house is about to be taken down here, nobody near it: the game that decides shuts its doors for everyone.</summary>
        public void DoorsGo(System.Collections.Generic.IEnumerable<Door> gone)
        {
            foreach (var d in gone) { if (d == null || !d.streamed) continue; if (InRoom && !IsHost) continue; if (d.State != 0) { d.Set(0); if (InRoom) BroadcastDoor(d, RelayProtocol.Everyone); } if (!d.locked) _doorSaid.Remove(d.Far); }
        }

        void BroadcastDoor(Door door, byte to)
        {
            _w.Reset();
            _w.Put(MsgDoorState);
            PutDoor(door);
            _w.Put((sbyte)door.State);
            _w.Put(door.locked);
            _w.Put(door.Propped);
            _client.SendToPeer(to, _w, DeliveryMethod.ReliableOrdered);
        }

        /// <summary>Someone has just arrived: tell them how every door stands.</summary>
        void SendDoors(byte to)
        {
            foreach (var d in Door.All) BroadcastDoor(d, to);
        }

        bool DoorData(byte type, byte from, NetDataReader r)
        {
            if (type != MsgDoorRequest && type != MsgDoorState && type != MsgDoorLock) return false;
            int id = r.GetByte(); Door door;
            if (id == FarDoor)
            {
                int far = r.GetInt(); door = FarOne(far);
                if (type == MsgDoorState && from == RelayProtocol.HostId) { int at = r.GetSByte(); bool shutIn = r.GetBool(), held = r.GetBool(); if (at == 0 && !shutIn) _doorSaid.Remove(far); else _doorSaid[far] = (at, shutIn, held); if (door == null) return true; door.SetLocked(shutIn); if (at != door.State || held != door.Propped) door.Set(at, held); return true; }
                if (door == null)
                {
                    // (whoever asks stands at it; here its house is a moment behind)
                    if (type == MsgDoorRequest && IsHost) { int at = r.GetSByte(); bool held = r.AvailableBytes > 0 && r.GetBool(); if (_doorSaid.TryGetValue(far, out var was) && was.locked) return true; _doorSaid[far] = (at, false, held); }
                    return true;
                }
            }
            else { if (id >= Door.All.Count) return true; door = Door.All[id]; if (door.streamed) return true; }
            if (type == MsgDoorRequest)
            {
                int state = r.GetSByte();
                bool propped = r.AvailableBytes > 0 && r.GetBool();
                if (IsHost && !door.locked) { door.Set(state, propped); BroadcastDoor(door, RelayProtocol.Everyone); }
            }
            else if (type == MsgDoorState && from == RelayProtocol.HostId)
            {
                int state = r.GetSByte();
                bool locked = r.GetBool();
                bool propped = r.AvailableBytes > 0 ? r.GetBool() : state != 0;
                if (locked != door.locked && !Together.Build.Npc.IsHers(door)) Together.UI.Toasts.Say("door", locked ? "The host locked a door." : "The host unlocked a door.", "lock");
                door.SetLocked(locked);
                if (state != door.State || propped != door.Propped) door.Set(state, propped);
            }
            return true;
        }
    }
}
