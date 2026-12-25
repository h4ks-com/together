using LiteNetLib;
using LiteNetLib.Utils;
using Together.Build;
using UnityEngine;

namespace Together.Net
{
    /// <summary>
    /// Lifts are shared: the host's game runs each one (which storeys are wanted, when its doors open and shut, when it
    /// sets off and where to) and tells everyone; every game moves the car the same way from the room's shared clock.
    /// Anyone can press a lift's buttons or pull its gate; only the host can lock it (L).
    /// </summary>
    public partial class NetGame
    {
        const byte MsgLift = 41;
        const byte LiftAsk = 1, LiftIs = 2, LiftSong = 3;

        /// <summary>The local player (or the AI) asks something of a lift: the host's game does it.</summary>
        public void RequestLift(LiftCar car, byte act, int arg)
        {
            if (car == null) return;
            if (!InRoom || IsHost) { car.Do(act, arg); return; }
            _w.Reset();
            _w.Put(MsgLift);
            _w.Put(LiftAsk);
            _w.Put(car.Key);
            _w.Put(act);
            _w.Put((sbyte)arg);
            _client.SendToHost(_w, DeliveryMethod.ReliableOrdered);
        }

        /// <summary>The host's game has changed how a lift stands: everyone is told.</summary>
        public void LiftState(LiftCar car)
        {
            if (car == null || !InRoom || !IsHost) return;
            PutLift(car);
            _client.SendToPeer(RelayProtocol.Everyone, _w, DeliveryMethod.ReliableOrdered);
        }

        void PutLift(LiftCar car)
        {
            _w.Reset();
            _w.Put(MsgLift);
            _w.Put(LiftIs);
            _w.Put(car.Key);
            _w.Put((byte)car.At);
            _w.Put((sbyte)car.To);
            _w.Put(car.Off);
            _w.Put(car.Open);
            _w.Put(car.Locked);
            _w.Put(car.Wanted);
            _w.Put(car.AlarmAt);
        }

        /// <summary>Someone has just arrived: how every lift stands.</summary>
        void SendLifts(byte to)
        {
            foreach (var c in LiftCar.All)
            {
                if (c == null || c.plan == null) continue;
                PutLift(c);
                _client.SendToPeer(to, _w, DeliveryMethod.ReliableOrdered);
            }
        }

        static LiftCar LiftByKey(string key)
        {
            foreach (var c in LiftCar.All) if (c != null && c.plan != null && c.Key == key) return c;
            return null;
        }

        bool LiftData(byte type, byte from, NetDataReader r)
        {
            if (type != MsgLift) return false;
            byte sub = r.GetByte();
            string key = r.GetString();
            if (sub == LiftSong) { if (from == RelayProtocol.HostId) LiftMusic.Heard(key, r.GetRemainingBytes()); return true; }
            var car = LiftByKey(key);
            if (sub == LiftAsk)
            {
                byte act = r.GetByte();
                int arg = r.GetSByte();
                if (!IsHost || car == null) return true;
                if (act == LiftCar.ActLock) return true;      // (only the host's own L locks a lift)
                car.Do(act, arg);
            }
            else if (sub == LiftIs && from == RelayProtocol.HostId)
            {
                int at = r.GetByte();
                int to = r.GetSByte();
                double off = r.GetDouble();
                bool open = r.GetBool(), locked = r.GetBool();
                uint wanted = r.GetUInt();
                double alarm = r.GetDouble();
                if (car != null) car.Heard(at, to, off, open, locked, wanted, alarm);
                else LiftCar.Pending[key] = (at, to, off, open, locked, wanted, alarm);      // (its house isn't built here yet: it starts from this)
            }
            return true;
        }

        /// <summary>A piece of a lift's playlist, from the host's game to everyone's (LiftMusic).</summary>
        public void SendLiftSong(string key, byte[] data, int count)
        {
            if (!InRoom || !IsHost) return;
            _w.Reset();
            _w.Put(MsgLift);
            _w.Put(LiftSong);
            _w.Put(key);
            _w.Put(data, 0, count);
            _client.SendToOthers(_w, DeliveryMethod.ReliableOrdered);
        }
    }
}
