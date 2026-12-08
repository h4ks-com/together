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
        public void RequestDoor(Door door, int state)
        {
            if (door == null || door.locked) return;
            if (!InRoom) { door.Set(state); return; }
            if (IsHost) { door.Set(state); BroadcastDoor(door, RelayProtocol.Everyone); return; }
            _w.Reset();
            _w.Put(MsgDoorRequest);
            _w.Put((byte)door.Id);
            _w.Put((sbyte)state);
            _client.SendToHost(_w, DeliveryMethod.ReliableOrdered);
        }

        /// <summary>The local player pressed L on a door. Only the host's game may lock or unlock.</summary>
        public void RequestLock(Door door)
        {
            if (door == null) return;
            if (InRoom && !IsHost) { Together.UI.Toasts.Say("door", "Only the host can lock and unlock doors."); return; }
            door.SetLocked(!door.locked);
            Together.UI.Toasts.Say("door", door.locked ? "Locked." : "Unlocked.", "lock");
            if (InRoom) BroadcastDoor(door, RelayProtocol.Everyone);
        }

        void BroadcastDoor(Door door, byte to)
        {
            _w.Reset();
            _w.Put(MsgDoorState);
            _w.Put((byte)door.Id);
            _w.Put((sbyte)door.State);
            _w.Put(door.locked);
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
            int id = r.GetByte();
            if (id >= Door.All.Count) return true;
            var door = Door.All[id];
            if (type == MsgDoorRequest)
            {
                int state = r.GetSByte();
                if (IsHost && !door.locked) { door.Set(state); BroadcastDoor(door, RelayProtocol.Everyone); }
            }
            else if (type == MsgDoorState && from == RelayProtocol.HostId)
            {
                int state = r.GetSByte();
                bool locked = r.GetBool();
                if (locked != door.locked) Together.UI.Toasts.Say("door", locked ? "The host locked a door." : "The host unlocked a door.", "lock");
                door.SetLocked(locked);
                door.Set(state);
            }
            return true;
        }
    }
}
