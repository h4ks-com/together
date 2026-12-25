using System;
using System.Collections.Generic;
using LiteNetLib;
using LiteNetLib.Utils;
using Together.Media;
using UnityEngine;

namespace Together.Net
{
    /// <summary>
    /// The radios, shared. The host keeps the list of stations (in the menu: Radio stations), anyone can switch any radio
    /// to the next station, and the host's game decides, so everyone hears the same station from each radio.
    /// Each player's game plays the stream itself (the relay carries only which station is on).
    /// </summary>
    public partial class NetGame
    {
        const byte MsgRadioStations = 22, MsgRadioState = 23, MsgRadioRequest = 24, MsgRadioLevel = 35;

        [Serializable] public class Station { public string name, url; }
        [Serializable] class StationList { public List<Station> stations = new List<Station>(); }

        /// <summary>The stations the radios can play: the host's list (while in someone else's room, theirs).</summary>
        public List<Station> Stations { get; private set; } = new List<Station>();
        List<Station> _myStations;      // my own saved list, kept while I'm a guest

        static readonly Station[] DefaultStations =
        {
            new Station { name = "Groove Salad (SomaFM)", url = "https://ice1.somafm.com/groovesalad-128-mp3" },
            new Station { name = "Lush (SomaFM)", url = "https://ice1.somafm.com/lush-128-mp3" },
            new Station { name = "Drone Zone (SomaFM)", url = "https://ice1.somafm.com/dronezone-128-mp3" },
        };

        void RadioStart()
        {
            var json = PlayerPrefs.GetString("tg.radio.stations", "");
            try { _myStations = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<StationList>(json).stations; } catch (Exception) { }
            if (_myStations == null) _myStations = new List<Station>(DefaultStations);
            Stations = _myStations;
            // test: -tg-radio <n> switches radio n to the first station once the house is ready
            var a = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(a, "-tg-radio");
            if (i >= 0 && i + 1 < a.Length && int.TryParse(a[i + 1], out int which)) StartCoroutine(TestRadio(which));
        }

        System.Collections.IEnumerator TestRadio(int which)
        {
            yield return new WaitForSeconds(5f);
            Debug.Log($"[Radio] test: {Radio.All.Count} radios in the house: {string.Join(", ", Radio.All.ConvertAll(r => r.label))}");
            if (which < Radio.All.Count) RequestNextStation(Radio.All[which]);
        }

        public bool CanEditStations => !InRoom || IsHost;

        /// <summary>My own stations (kept while I am in someone else's room, where the radios play theirs).</summary>
        public IReadOnlyList<Station> MyStations => _myStations;

        /// <summary>The stations the radio on my phone can play: mine, and in someone's room theirs as well.</summary>
        public List<Station> PocketStations()
        {
            var list = new List<Station>(_myStations ?? new List<Station>());
            if (Stations != _myStations) foreach (var s in Stations) if (!list.Exists(m => m.url == s.url)) list.Add(s);
            return list;
        }

        /// <summary>A station added from my phone: it joins my own list (the house's radios get it too, where the list is mine to change).</summary>
        public string AddMyStation(string name, string url)
        {
            name = (name ?? "").Trim(); url = (url ?? "").Trim();
            if (!url.StartsWith("http://") && !url.StartsWith("https://")) return "A station's address starts with https:// (or http://).";
            if (name.Length == 0) name = "My station";
            if (_myStations.Exists(s => s.url == url)) return "You already have that station.";
            if (_myStations.Count >= 40) return "That is as many stations as the list holds.";
            _myStations.Add(new Station { name = name.Length > 40 ? name.Substring(0, 40) : name, url = url });
            PlayerPrefs.SetString("tg.radio.stations", JsonUtility.ToJson(new StationList { stations = _myStations }));
            PlayerPrefs.Save();
            if (CanEditStations && InRoom) SendStations(RelayProtocol.Everyone);
            return null;
        }

        /// <summary>The host changed the list: save it and tell everyone.</summary>
        public void StationsChanged()
        {
            if (!CanEditStations) return;
            PlayerPrefs.SetString("tg.radio.stations", JsonUtility.ToJson(new StationList { stations = _myStations }));
            PlayerPrefs.Save();
            foreach (var r in Radio.All)       // a radio on a station that no longer exists goes off
                if (r.Station >= Stations.Count) SetRadio(r.Index, -1, false);
            if (InRoom) SendStations(RelayProtocol.Everyone);
        }

        public void RequestNextStation(Radio radio)
        {
            int next = radio.Station + 1;
            if (next >= Stations.Count) next = -1;
            RequestStation(radio, next);
        }

        /// <summary>Asks for this radio to play one particular station (-1: off).</summary>
        public void RequestStation(Radio radio, int next)
        {
            if (!InRoom || IsHost) { SetRadio(radio.Index, next, true); return; }
            _w.Reset();
            _w.Put(MsgRadioRequest);
            _w.Put((byte)radio.Index);
            _w.Put((short)next);
            _client.SendToHost(_w, DeliveryMethod.ReliableOrdered);
        }

        /// <summary>Turns a radio up or down for everyone (anyone may; the host's game passes it on).</summary>
        public void RequestRadioLevel(Radio radio, float level)
        {
            level = Mathf.Clamp01(Mathf.Round(level * 20f) / 20f);
            if (!InRoom || IsHost) { SetRadioLevel(radio.Index, level, true); return; }
            _w.Reset();
            _w.Put(MsgRadioLevel);
            _w.Put((byte)radio.Index);
            _w.Put(level);
            _w.Put(true);
            _client.SendToHost(_w, DeliveryMethod.ReliableOrdered);
        }

        void SetRadioLevel(int index, float level, bool show)
        {
            if (index < 0 || index >= Radio.All.Count) return;
            Radio.All[index].SetLevel(level, show);
            Debug.Log($"[Radio] {Radio.All[index].label}: volume {Mathf.RoundToInt(level * 100)}%");
            if (InRoom && IsHost) SendRadioLevel(RelayProtocol.Everyone, index, show);
        }

        void SendRadioLevel(byte to, int index, bool show)
        {
            _w.Reset();
            _w.Put(MsgRadioLevel);
            _w.Put((byte)index);
            _w.Put(Radio.All[index].Level);
            _w.Put(show);
            _client.SendToPeer(to, _w, DeliveryMethod.ReliableOrdered);
        }

        void SetRadio(int index, int station, bool announce)
        {
            if (index < 0 || index >= Radio.All.Count) return;
            var s = station >= 0 && station < Stations.Count ? Stations[station] : null;
            Radio.All[index].Tune(s != null ? station : -1, s?.name, s?.url, announce);
            if (InRoom && IsHost)
            {
                _w.Reset();
                _w.Put(MsgRadioState);
                _w.Put((byte)index);
                _w.Put((short)(s != null ? station : -1));
                _w.Put(announce);
                _client.SendToPeer(RelayProtocol.Everyone, _w, DeliveryMethod.ReliableOrdered);
            }
        }

        void SendStations(byte to)
        {
            _w.Reset();
            _w.Put(MsgRadioStations);
            _w.Put((byte)Stations.Count);
            foreach (var s in Stations) { _w.Put(s.name ?? ""); _w.Put(s.url ?? ""); }
            _client.SendToPeer(to, _w, DeliveryMethod.ReliableOrdered);
        }

        /// <summary>Someone has just arrived: the host tells them the stations and what every radio is playing.</summary>
        void SendRadios(byte to)
        {
            SendStations(to);
            foreach (var r in Radio.All)
            {
                _w.Reset();
                _w.Put(MsgRadioState);
                _w.Put((byte)r.Index);
                _w.Put((short)r.Station);
                _w.Put(false);
                _client.SendToPeer(to, _w, DeliveryMethod.ReliableOrdered);
                SendRadioLevel(to, r.Index, false);
            }
        }

        /// <summary>Back to my own station list when I leave someone's room.</summary>
        void RadioLeftRoom()
        {
            Stations = _myStations;
            foreach (var r in Radio.All) r.Tune(-1, null, null, false);
        }

        bool RadioData(byte type, byte from, NetDataReader r)
        {
            switch (type)
            {
                case MsgRadioStations:
                {
                    if (from != RelayProtocol.HostId) return true;
                    var list = new List<Station>();
                    for (int n = r.GetByte(); n > 0; n--) list.Add(new Station { name = r.GetString(), url = r.GetString() });
                    Stations = list;
                    return true;
                }
                case MsgRadioState:
                {
                    if (from != RelayProtocol.HostId) return true;
                    int index = r.GetByte();
                    int station = r.GetShort();
                    bool announce = r.GetBool();
                    if (index < Radio.All.Count)
                    {
                        var s = station >= 0 && station < Stations.Count ? Stations[station] : null;
                        Radio.All[index].Tune(s != null ? station : -1, s?.name, s?.url, announce);
                    }
                    return true;
                }
                case MsgRadioLevel:
                {
                    if (from == MyId) return true;      // my own, passed back round
                    int index = r.GetByte();
                    float level = Mathf.Clamp01(r.GetFloat());
                    bool show = r.GetBool();
                    if (from == RelayProtocol.HostId && !IsHost) { if (index < Radio.All.Count) Radio.All[index].SetLevel(level, show); }
                    else if (IsHost) SetRadioLevel(index, level, show);      // someone asking to turn it
                    return true;
                }
                case MsgRadioRequest:
                {
                    int index = r.GetByte();
                    int station = r.GetShort();
                    if (IsHost) SetRadio(index, station, true);
                    return true;
                }
            }
            return false;
        }
    }
}
