using LiteNetLib;
using LiteNetLib.Utils;
using Together.Games;
using UnityEngine;

namespace Together.Net
{
    /// <summary>Fishing between games: where my float is and what it is doing (a few times a second while the line is
    /// out), and what I landed. The rod itself travels as anything held does.</summary>
    public partial class NetGame
    {
        const byte MsgFishing = 43;
        const byte FiLine = 1, FiCaught = 2;

        public void SendFishing(byte state, Vector3 at, bool sure)
        {
            if (!InRoom) return;
            _w.Reset(); _w.Put(MsgFishing); _w.Put(FiLine); _w.Put(state); _w.Put(at.x); _w.Put(at.y); _w.Put(at.z);
            _client.SendToOthers(_w, sure ? DeliveryMethod.ReliableOrdered : DeliveryMethod.Unreliable);
        }

        public void SendCaught(byte code, int cm, string key, Vector3 at)
        {
            if (!InRoom) return;
            _w.Reset(); _w.Put(MsgFishing); _w.Put(FiCaught); _w.Put(code); _w.Put((ushort)Mathf.Clamp(cm, 0, 65535)); _w.Put(key ?? ""); _w.Put(at.x); _w.Put(at.y); _w.Put(at.z);
            _client.SendToOthers(_w, DeliveryMethod.ReliableOrdered);
        }

        bool FishingData(byte type, byte from, NetDataReader r)
        {
            if (type != MsgFishing) return false;
            byte sub = r.GetByte(); Fishing.Ensure();
            switch (sub)
            {
                case FiLine: { byte state = r.GetByte(); var at = new Vector3(r.GetFloat(), r.GetFloat(), r.GetFloat()); Fishing.One.Heard(from, state, at); break; }
                case FiCaught: { byte code = r.GetByte(); int cm = r.GetUShort(); string key = r.GetString(); var at = new Vector3(r.GetFloat(), r.GetFloat(), r.GetFloat()); Fishing.One.HeardCatch(from, code, cm, key, at); break; }
            }
            return true;
        }
    }
}
