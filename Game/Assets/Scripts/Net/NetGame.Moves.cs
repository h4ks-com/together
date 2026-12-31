using LiteNetLib;
using LiteNetLib.Utils;
using Together.Avatars;
using UnityEngine;

namespace Together.Net
{
    /// <summary>What bodies do to themselves and each other, for everyone to see: turning over in the air and kicking go
    /// with the movement updates; going down in a heap, getting up, a trick landed and hugs are sent once each.</summary>
    public partial class NetGame
    {
        const byte MsgMoves = 39;
        const byte MoveFlop = 1, MoveUp = 2, MoveLanded = 3, MoveHug = 4, MoveLeap = 5, MoveDrone = 6, MoveCraft = 7, MoveClock = 8, MoveHaul = 9, MoveThrow = 10, MoveShip = 40;

        // ------------------------------------------------------------------ in the movement update

        void PutMoves()
        {
            var h = Together.Player.Hands.Instance;
            var (lon, lswing, lside) = h != null ? h.FootNow(false) : default;
            var (ron, rswing, rside) = h != null ? h.FootNow(true) : default;
            bool turned = Quaternion.Angle(_me.Tumble, Quaternion.identity) > 0.2f;
            _w.Put((byte)((_me.Airborne ? 1 : 0) | (turned ? 2 : 0) | (lon ? 4 : 0) | (ron ? 8 : 0) | (_me.Down ? 16 : 0) | (_me.Swimming ? 32 : 0) | (_me.Aboard != null ? 64 : 0) | (_me.Carried ? 128 : 0)));
            if (_me.Airborne) _w.Put((byte)Mathf.RoundToInt(_me.Tuck * 255));
            if (turned) { var q = _me.Tumble; foreach (float f in new[] { q.x, q.y, q.z, q.w }) _w.Put((short)Mathf.RoundToInt(f * 32000)); }
            if (lon) { _w.Put((sbyte)Mathf.RoundToInt(lswing)); _w.Put((sbyte)Mathf.RoundToInt(lside)); }
            if (ron) { _w.Put((sbyte)Mathf.RoundToInt(rswing)); _w.Put((sbyte)Mathf.RoundToInt(rside)); }
            if (_me.Aboard != null) { _w.Put(_me.Aboard.key ?? ""); _w.Put((sbyte)_me.AboardSpot); PutLocal(_me.AboardAt); }
        }

        void ReadMoves(RemotePlayer p, NetDataReader r)
        {
            byte bits = r.AvailableBytes > 0 ? r.GetByte() : (byte)0;      // (nothing more: someone on an older version)
            p.airborne = (bits & 1) != 0;
            p.down = (bits & 16) != 0;
            p.swimming = (bits & 32) != 0;
            p.carried = (bits & 128) != 0;      // (by the air of the sky town)
            p.tuck = p.airborne ? r.GetByte() / 255f : 0f;
            p.tumble = Quaternion.identity;
            if ((bits & 2) != 0)
            {
                var q = new Quaternion(r.GetShort(), r.GetShort(), r.GetShort(), r.GetShort());
                if (q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w > 1f) p.tumble = q.normalized;
            }
            p.footL = (bits & 4) != 0; if (p.footL) p.footLAt = new Vector2(r.GetSByte(), r.GetSByte());
            p.footR = (bits & 8) != 0; if (p.footR) p.footRAt = new Vector2(r.GetSByte(), r.GetSByte());
            if ((bits & 64) != 0) { p.aboard = r.GetString(80); p.aboardSpot = r.GetSByte(); p.aboardTo = GetLocal(r); } else p.aboard = null;
        }

        // ------------------------------------------------------------------ things that happen once

        bool Begin(byte what)
        {
            if (!InRoom) return false;
            _w.Reset();
            _w.Put(MsgMoves);
            _w.Put(what);
            return true;
        }

        public void Leapt() { if (Begin(MoveLeap)) _client.SendToOthers(_w, DeliveryMethod.ReliableOrdered); }

        public void Flopped(Vector3 v, Vector3 spin, string trick)
        {
            Heap(_me.transform.position, v.magnitude);
            if (_myBody != null) _myBody.SetFace("surprised", 2.5f);
            if (!Begin(MoveFlop)) return;
            _w.Put(v.x); _w.Put(v.y); _w.Put(v.z); _w.Put(spin.x); _w.Put(spin.y); _w.Put(spin.z);
            var at = _me.transform.position; _w.Put(at.x); _w.Put(at.y); _w.Put(at.z);
            trick = trick ?? ""; _w.Put(trick.Length > 58 ? trick.Substring(0, 58) : trick);
            _client.SendToOthers(_w, DeliveryMethod.ReliableOrdered);
        }

        /// <summary>Where my camera drone is (0: put away).</summary>
        public void DroneAt(byte state, Vector3 at, Quaternion q, float look, float yaw)
        {
            if (!Begin(MoveDrone)) return;
            _w.Put(state); _w.Put(at.x); _w.Put(at.y); _w.Put(at.z);
            foreach (float f in new[] { q.x, q.y, q.z, q.w }) _w.Put((short)Mathf.RoundToInt(f * 32000));
            _w.Put((sbyte)Mathf.RoundToInt(look)); _w.Put((short)Mathf.RoundToInt(Mathf.DeltaAngle(0, yaw) * 100));
            _client.SendToOthers(_w, state == 0 ? DeliveryMethod.ReliableOrdered : DeliveryMethod.Unreliable);
        }

        public void CraftAt(string key, System.Action<NetDataWriter> write)
        {
            if (!Begin(MoveCraft)) return;
            _w.Put(key); write(_w);
            _client.SendToOthers(_w, DeliveryMethod.Unreliable);
        }

        /// <summary>News of a ship (Ships/Ship.cs), to everybody else.</summary>
        public void ShipNews(byte what, string key, System.Action<NetDataWriter> write) { if (!Begin(MoveShip)) return; _w.Put(what); _w.Put(key); write?.Invoke(_w); _client.SendToOthers(_w, DeliveryMethod.ReliableOrdered); }
        public void ClockIs(double t) { if (!Begin(MoveClock)) return; _w.Put(t); _client.SendToOthers(_w, DeliveryMethod.Unreliable); }

        /// <summary>I pull myself up over an edge, that way.</summary>
        public void Hauled(Vector3 edge, Vector3 way, float takes)
        {
            if (_myBody != null) _myBody.Haul(edge, way, takes); if (!Begin(MoveHaul)) return;
            _w.Put(edge.x); _w.Put(edge.y); _w.Put(edge.z); _w.Put((short)Mathf.RoundToInt(Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg * 100)); _w.Put((byte)Mathf.Clamp(Mathf.RoundToInt(takes * 50), 1, 255));
            _client.SendToOthers(_w, DeliveryMethod.ReliableOrdered);
        }

        /// <summary>I have thrown something out of this hand, this fast: my arm goes on after it, in everybody's game.</summary>
        public void Threw(bool right, Vector3 v)
        {
            if (_myBody != null) _myBody.Threw(right, v); if (v.sqrMagnitude < 4f || !Begin(MoveThrow)) return;
            _w.Put(right); _w.Put(S8(v.x * 8f)); _w.Put(S8(v.y * 8f)); _w.Put(S8(v.z * 8f)); _client.SendToOthers(_w, DeliveryMethod.ReliableOrdered);
        }

        public void GotUp() { if (Begin(MoveUp)) _client.SendToOthers(_w, DeliveryMethod.ReliableOrdered); }

        public void LandedWell(float impact, string trick, bool barely)
        {
            Feet(_me.transform.position, impact);
            if (trick != null)
            {
                if (_myBody != null) _myBody.SetFace("happy", 4f);
                if (!Headless) Together.UI.Toasts.Say("star", char.ToUpper(trick[0]) + trick.Substring(1) + (barely ? ". Just about." : "!"), "flip");
            }
            if (!Begin(MoveLanded)) return;
            _w.Put(impact); _w.Put(trick ?? "");
            _client.SendToOthers(_w, DeliveryMethod.ReliableOrdered);
        }

        static void Feet(Vector3 at, float impact) => Together.Games.Sounds.Play("soft", at, Mathf.Clamp01(impact / 9f) * 0.5f, 0.8f);
        static void Heap(Vector3 at, float speed)
        {
            Together.Games.Sounds.Play("thud", at, Mathf.Clamp01(0.35f + speed / 14f), 0.85f);
            Together.Games.Sounds.Play("soft", at, 0.5f, 0.6f);
        }

        // ------------------------------------------------------------------ hugs

        readonly System.Collections.Generic.Dictionary<byte, (byte who, float until)> _hugs = new System.Collections.Generic.Dictionary<byte, (byte, float)>();

        /// <summary>Is this person hugging me?</summary>
        public bool HuggingMe(byte id) => _hugs.TryGetValue(id, out var h) && h.who == MyId && Time.time < h.until;

        public void HugNow(byte who, bool on)
        {
            if (_myBody != null) _myBody.hugging = on ? BodyOfPlayer(who) : null;
            if (on) HugBoth((byte)MyId, who);
            if (!Begin(MoveHug)) return;
            _w.Put(who); _w.Put(on);
            _client.SendToOthers(_w, DeliveryMethod.ReliableOrdered);
        }

        // the second pair of arms closing: hearts
        void HugBoth(byte a, byte b)
        {
            _hugs[a] = (b, Time.time + 60f);
            if (_hugs.TryGetValue(b, out var both) && both.who == a && Time.time <= both.until) { string N(byte i) => i == MyId ? playerName : NameOf(i); Together.Love.Hearts.Hugged(N(a), N(b)); }      // (closer for it)
            if (!_hugs.TryGetValue(b, out var back) || back.who != a || Time.time > back.until || Headless) return;
            foreach (var id in new[] { a, b })
            {
                var body = BodyOfPlayer(id);
                var head = body != null && body.Animator != null ? body.Animator.GetBoneTransform(HumanBodyBones.Head) : null;
                if (head != null && HearingOf(head.position) > 0f) Together.Talk.EmojiBurst.Play(head, id == a ? "\U0001F495" : "\U0001F496", false, 0f, null);
            }
        }

        // ------------------------------------------------------------------ for the test

        public byte[] MyAvatarBytes => _myAvatar;
        public RemotePlayer TestPerson(string name) { _names[77] = name; return _players[77] = RemotePlayer.Create(77, name); }

        /// <summary>What is written into a movement update is what is read out of it.</summary>
        public bool TestMoves(out string note)
        {
            var p = _players[77];
            Together.Player.Hands.Instance.Kick(false, 0f);
            _w.Reset(); PutMoves();
            var r = new NetDataReader(_w.CopyData());
            ReadMoves(p, r);
            bool ok = p.footL && !p.footR && !p.airborne && r.AvailableBytes == 0;
            note = $"a kick goes over the network: left foot {p.footL} at {p.footLAt}, nothing left over";
            p.footL = false;
            return ok;
        }

        /// <summary>Being aboard goes out and comes in as it was, and the craft's own news can be read back.</summary>
        public bool TestAboard(out string note)
        {
            var p = TestPerson("Robin");
            _w.Reset(); PutMoves();
            var r = new NetDataReader(_w.CopyData()); ReadMoves(p, r);
            bool ok = p.aboard == _me.Aboard.key && p.aboardSpot == _me.AboardSpot && (p.aboardTo - _me.AboardAt).magnitude < 0.01f && r.AvailableBytes == 0;
            note = $"who is aboard goes over the network: {p.aboard}, place {p.aboardSpot}, {r.AvailableBytes} bytes over";
            _players.Remove(77); Destroy(p.gameObject);
            return ok;
        }

        bool MovesData(byte type, byte from, NetDataReader r)
        {
            if (type != MsgMoves) return false;
            byte what = r.GetByte();
            _players.TryGetValue(from, out var p);
            var body = p != null ? p.body : null;
            switch (what)
            {
                case MoveFlop:
                {
                    var v = new Vector3(r.GetFloat(), r.GetFloat(), r.GetFloat());
                    var spin = new Vector3(r.GetFloat(), r.GetFloat(), r.GetFloat());
                    var at = new Vector3(r.GetFloat(), r.GetFloat(), r.GetFloat());
                    string trick = r.GetString(60);
                    if (p == null) break;
                    if ((p.transform.position - at).magnitude < 4f) p.transform.position = at;
                    if (body != null) { body.Flop(Vector3.ClampMagnitude(v, trick.StartsWith("!") ? 70f : 15f), Vector3.ClampMagnitude(spin, 20f)); body.SetFace("surprised", 2.5f); }
                    Heap(at, v.magnitude);
                    AiSaw(from, trick.StartsWith("!") ? trick.Substring(1) : trick.Length > 0 ? $"tried a {trick} and went down in a heap" : "jumped about, came down badly and went down in a heap", 2);
                    break;
                }
                case MoveDrone:
                {
                    byte state = r.GetByte();
                    var at = new Vector3(r.GetFloat(), r.GetFloat(), r.GetFloat());
                    var q = new Quaternion(r.GetShort(), r.GetShort(), r.GetShort(), r.GetShort());
                    if (q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w < 1f) q = Quaternion.identity;
                    float look = r.GetSByte(), yaw = r.GetShort() / 100f;
                    Together.Fly.Drone.Hear(from, _names.TryGetValue(from, out var whose) ? whose : "somebody", state, at, q.normalized, look, yaw);
                    break;
                }
                case MoveHaul:
                {
                    var edge = new Vector3(r.GetFloat(), r.GetFloat(), r.GetFloat()); float yaw = r.GetShort() / 100f, takes = r.GetByte() / 50f;
                    if (body != null) body.Haul(edge, Quaternion.Euler(0, yaw, 0) * Vector3.forward, takes);
                    break;
                }
                case MoveThrow: { bool right = r.GetBool(); var v = new Vector3(r.GetSByte(), r.GetSByte(), r.GetSByte()) / 8f; if (body != null) body.Threw(right, v); break; }
                case MoveShip: Together.Ships.Ship.Heard(from, r); break;
                case MoveCraft: Together.Fly.Craft.Heard(r.GetString(80), r); break;
                case MoveClock: if (from == RelayProtocol.HostId) Together.Fly.Craft.ClockHeard(r.GetDouble()); break;
                case MoveUp:
                    if (p != null && body != null && body.Flopped) { p.HereNow(); body.GetUp(p.soaring || p.winging || p.airborne || p.swimming); }
                    break;
                case MoveLanded:
                {
                    float impact = r.GetFloat();
                    string trick = r.GetString(60);
                    if (p != null) Feet(p.transform.position, impact);
                    if (trick.Length > 0) { if (body != null) body.SetFace("happy", 4f); AiSaw(from, $"did a {trick} and landed on their feet", 2); }
                    break;
                }
                case MoveHug:
                {
                    byte who = r.GetByte(); bool on = r.GetBool();
                    if (body != null) body.hugging = on ? BodyOfPlayer(who) : null;
                    if (!on) { _hugs.Remove(from); break; }
                    bool mine = who == MyId && _me != null && _me.Hugging != null && _me.Hugging.id == from;
                    HugBoth(from, who);
                    if (who == MyId)
                    {
                        AiSaw(from, mine ? "hugged you back" : "put their arms around you and is hugging you", 3);
                        if (!mine && !Headless) Together.UI.Toasts.Tell("heart", _names.TryGetValue(from, out var n) ? n : "Someone", $"is hugging you. Look at them and press {Together.Player.Controls.Describe(Together.Player.Controls.Get("use")[0])} to hug back.", "hug");
                    }
                    break;
                }
            }
            return true;
        }
    }
}
