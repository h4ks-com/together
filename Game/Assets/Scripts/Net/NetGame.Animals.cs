using System.Collections.Generic;
using LiteNetLib;
using LiteNetLib.Utils;
using Together.Animals;
using UnityEngine;

namespace Together.Net
{
    /// <summary>
    /// Animals between games. The wild ones are run by the host's game, which tells everyone where each is a few times a
    /// second; Use on one (feed, stroke) is asked of the host, which answers the asker with a line. Pets are run by
    /// their owner's game, which tells everyone who they are (now and then) and where they are (often).
    /// </summary>
    public partial class NetGame
    {
        const byte MsgAnimals = 42;
        const byte AnWild = 1, AnAsk = 2, AnTell = 3, AnAdopt = 4, AnHearts = 5, AnLetGo = 6, AnRoster = 7, AnPets = 8, AnPetHearts = 9;

        /// <summary>How many packets of wild animals have gone out (for checking).</summary>
        public int WildPackets { get; private set; }
        public void SendWild(IEnumerable<Wildlife.Wild> all)
        {
            if (!InRoom || !IsHost) return;
            // (20 bytes each, and a packet sent this way holds under a thousand: forty to a packet, as many packets as it takes)
            int at = 0, n = 0;
            void Open() { _w.Reset(); _w.Put(MsgAnimals); _w.Put(AnWild); at = _w.Length; _w.Put((ushort)0); n = 0; }
            void Close() { if (n == 0) return; var data = _w.Data; data[at] = (byte)(n & 255); data[at + 1] = (byte)(n >> 8); _client.SendToOthers(_w, DeliveryMethod.Unreliable); WildPackets++; }
            Open();
            foreach (var w in all)
            {
                if (n >= 40) { Close(); Open(); }
                _w.Put(w.handle); _w.Put(w.sp.code); _w.Put(w.pos.x); _w.Put(w.pos.y); _w.Put(w.pos.z); _w.Put((short)Mathf.RoundToInt(Mathf.DeltaAngle(0, w.yaw) * 100f)); _w.Put(w.shown);
                n++;
            }
            Close();
        }

        /// <summary>Use on a wild animal: the host's game decides what comes of it.</summary>
        public void AskAnimal(int handle, byte what, string key)
        {
            if (!InRoom || IsHost) { if (Wildlife.One != null) Wildlife.One.Asked((byte)MyId, handle, what, key); return; }
            _w.Reset(); _w.Put(MsgAnimals); _w.Put(AnAsk); _w.Put(handle); _w.Put(what); _w.Put(key ?? "");
            _client.SendToHost(_w, DeliveryMethod.ReliableOrdered);
        }
        public void TellAnimal(byte to, string line)
        {
            if (!InRoom || !IsHost) return;
            _w.Reset(); _w.Put(MsgAnimals); _w.Put(AnTell); _w.Put(line);
            _client.SendToPeer(to, _w, DeliveryMethod.ReliableOrdered);
        }
        public void AdoptTo(byte to, byte code, int seed, Vector3 at, float yaw, string line)
        {
            if (!InRoom || !IsHost) return;
            _w.Reset(); _w.Put(MsgAnimals); _w.Put(AnAdopt); _w.Put(code); _w.Put(seed); _w.Put(at.x); _w.Put(at.y); _w.Put(at.z); _w.Put(yaw); _w.Put(line);
            _client.SendToPeer(to, _w, DeliveryMethod.ReliableOrdered);
        }
        public void AnimalHearts(int handle)
        {
            if (!InRoom || !IsHost) return;
            _w.Reset(); _w.Put(MsgAnimals); _w.Put(AnHearts); _w.Put(handle);
            _client.SendToOthers(_w, DeliveryMethod.ReliableOrdered);
        }
        /// <summary>What they held has been eaten out of their hand: their hand lets go of it before it goes.</summary>
        public void LetGoOf(byte to, string key)
        {
            if (!InRoom || !IsHost) return;
            _w.Reset(); _w.Put(MsgAnimals); _w.Put(AnLetGo); _w.Put(key);
            _client.SendToPeer(to, _w, DeliveryMethod.ReliableOrdered);
        }

        public void SendPetRoster(List<Pets.Pet> mine, string shoes, string wings, string gloves = "")
        {
            if (!InRoom) return;
            _w.Reset(); _w.Put(MsgAnimals); _w.Put(AnRoster); _w.Put(shoes ?? ""); _w.Put(wings ?? ""); _w.Put((byte)Mathf.Min(mine.Count, 40));
            for (int i = 0; i < mine.Count && i < 40; i++) { var sp = Species.Get(mine[i].species); _w.Put(sp != null ? sp.code : (byte)0); _w.Put(mine[i].seed); _w.Put(mine[i].name ?? ""); }
            _w.Put(gloves ?? "");
            _client.SendToOthers(_w, DeliveryMethod.ReliableOrdered);
        }
        public void SendPets(List<Pets.Pet> mine)
        {
            if (!InRoom) return;
            _w.Reset(); _w.Put(MsgAnimals); _w.Put(AnPets); _w.Put((byte)Mathf.Min(mine.Count, 40));
            for (int i = 0; i < mine.Count && i < 40; i++) { var p = mine[i]; _w.Put(p.pos.x); _w.Put(p.pos.y); _w.Put(p.pos.z); _w.Put((short)Mathf.RoundToInt(Mathf.DeltaAngle(0, p.yaw) * 100f)); _w.Put(p.state); }
            // (after them, a bit each: told to make all the noise it can. A game from before this reads the pets and no further)
            int n = Mathf.Min(mine.Count, 40);
            for (int k = 0; k < n; k += 8) { int bits = 0; for (int b = 0; b < 8 && k + b < n; b++) if (mine[k + b].rowdy) bits |= 1 << b; _w.Put((byte)bits); }
            // (and after those, while I am on a sailing ship: where each is in her own space, in centimeters. A game from before this reads no further)
            if (Media.Radio.LocalPlayer()?.Aboard is Ships.Ship)
            {
                _w.Put((byte)1);
                for (int i = 0; i < n; i++) { bool on = Pets.ShipPlace(mine[i], out var l); _w.Put(on ? (short)Mathf.RoundToInt(l.x * 100f) : short.MinValue); _w.Put((short)(on ? Mathf.RoundToInt(l.y * 100f) : 0)); _w.Put((short)(on ? Mathf.RoundToInt(l.z * 100f) : 0)); }
            }
            _client.SendToOthers(_w, DeliveryMethod.Unreliable);
        }
        public void PetHearts(int i)
        {
            if (!InRoom || i < 0) return;
            _w.Reset(); _w.Put(MsgAnimals); _w.Put(AnPetHearts); _w.Put((byte)i);
            _client.SendToOthers(_w, DeliveryMethod.ReliableOrdered);
        }

        bool AnimalData(byte type, byte from, NetDataReader r)
        {
            if (type != MsgAnimals) return false;
            byte sub = r.GetByte(); var wild = Wildlife.One; var pets = Pets.One;
            switch (sub)
            {
                case AnWild:
                    if (from != RelayProtocol.HostId || wild == null) break;
                    for (int n = r.GetUShort(); n > 0; n--)
                    {
                        int handle = r.GetInt(); byte code = r.GetByte(); var at = new Vector3(r.GetFloat(), r.GetFloat(), r.GetFloat()); float yaw = r.GetShort() / 100f; byte state = r.GetByte();
                        wild.Heard(handle, code, at, yaw, state);
                    }
                    break;
                case AnAsk: { int handle = r.GetInt(); byte what = r.GetByte(); string key = r.GetString(); if (IsHost && wild != null) wild.Asked(from, handle, what, key); break; }
                case AnTell: if (from == RelayProtocol.HostId) { string told = r.GetString(); Wildlife.Told(told); Together.UI.Toasts.Say("heart", told); } break;
                case AnAdopt:
                {
                    if (from != RelayProtocol.HostId || pets == null) break;
                    var sp = Species.ByCode(r.GetByte()); int seed = r.GetInt(); var at = new Vector3(r.GetFloat(), r.GetFloat(), r.GetFloat()); float yaw = r.GetFloat(); string line = r.GetString();
                    if (sp == null) break;
                    Wildlife.Told(line); pets.Adopt(sp, seed, at, yaw); Together.UI.Toasts.Tell("heart", "A friend for life", line, "pet:" + seed, 9f);
                    break;
                }
                case AnHearts: if (from == RelayProtocol.HostId && wild != null) wild.HeardHearts(r.GetInt()); break;
                case AnLetGo:
                {
                    string key = r.GetString();
                    if (from == RelayProtocol.HostId && Together.Build.Placed.All.TryGetValue(key, out var p) && p != null && Together.Player.Hands.Instance != null) Together.Player.Hands.Instance.LeaveBe(p);
                    break;
                }
                case AnRoster:
                {
                    string shoes = r.GetString(), wings = r.GetString(); var list = new List<(byte, int, string)>();
                    for (int n = r.GetByte(); n > 0; n--) list.Add((r.GetByte(), r.GetInt(), r.GetString()));
                    string gloves = r.AvailableBytes > 0 ? r.GetString() : "";
                    if (pets != null) pets.HeardRoster(from, list, shoes, wings, gloves);
                    break;
                }
                case AnPets:
                {
                    int n = r.GetByte();
                    for (int i = 0; i < n; i++) { var at = new Vector3(r.GetFloat(), r.GetFloat(), r.GetFloat()); float yaw = r.GetShort() / 100f; byte state = r.GetByte(); if (pets != null) pets.HeardPet(from, i, at, yaw, state); }
                    // (a bit each after them, from a game that sends it: which have been told to make all the noise they can)
                    bool flags = r.AvailableBytes >= (n + 7) / 8;
                    for (int k = 0; k < n; k += 8) { int bits = flags ? r.GetByte() : 0; for (int b = 0; b < 8 && k + b < n; b++) if (pets != null) pets.HeardPetFlags(from, k + b, (bits & (1 << b)) != 0); }
                    if (flags && r.AvailableBytes >= 1 + n * 6 && r.GetByte() == 1) for (int i = 0; i < n; i++) { short x = r.GetShort(), y = r.GetShort(), z = r.GetShort(); if (pets != null && x != short.MinValue) pets.HeardPetAboard(from, i, new Vector3(x, y, z) / 100f); }
                    break;
                }
                case AnPetHearts: { int i = r.GetByte(); if (pets != null) pets.HeardPetHearts(from, i); break; }
            }
            return true;
        }
    }
}
