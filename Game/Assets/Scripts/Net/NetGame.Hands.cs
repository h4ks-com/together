using System.Collections.Generic;
using System.Linq;
using LiteNetLib;
using LiteNetLib.Utils;
using Together.Avatars;
using Together.Build;
using Together.Player;
using UnityEngine;

namespace Together.Net
{
    /// <summary>
    /// Hands, shared. Where each player's hands are and how closed they are travels with their movement (20 times a
    /// second), and so does whatever they are carrying. Taking hold of something tells everyone (so two people can't
    /// grab the same thing, and things on top of a dragged table go with it for everyone); where it ends up is sent
    /// when it comes to rest, and the host saves it into the house's arrangement. A slap tells everyone to play the
    /// smack and the flinch.
    /// </summary>
    public partial class NetGame
    {
        const byte MsgSlap = 26, MsgHandGrab = 27, MsgHandPlace = 28;

        public AvatarBody MyBody => _myBody;
        public IEnumerable<RemotePlayer> Others => _players.Values;
        /// <summary>The same, for what goes through them every frame (this way it costs no memory).</summary>
        internal Dictionary<byte, RemotePlayer>.ValueCollection Fellows => _players.Values;

        readonly Dictionary<string, byte> _heldBy = new Dictionary<string, byte>();
        /// <summary>Something somebody else carries: where they say it is, and how it lies in their hand.</summary>
        sealed class Borne
        {
            public RemotePlayer by; public Vector3 pos; public Quaternion rot;
            public bool inHand, inHandBefore, right, seen; public Vector3 fromHand; public Quaternion turn = Quaternion.identity;      // (from the palm, in the space of whoever carries it)
            public Vector3 at; public Quaternion atRot; public Together.Moving.Spring3 off; public Quaternion turnNow; public float held;
        }
        readonly Dictionary<string, Borne> _carriedTo = new Dictionary<string, Borne>();
        readonly Dictionary<string, List<(Placed p, Transform parent)>> _remoteRiders = new Dictionary<string, List<(Placed, Transform)>>();
        static AudioClip _smack;

        void HandsStart()
        {
            if (_me != null && _me.GetComponent<Hands>() == null) _me.gameObject.AddComponent<Hands>();
        }

        public bool HeldByOther(string key) => key != null && _heldBy.ContainsKey(key);

        // ------------------------------------------------------------------ in the movement update

        void PutHands()
        {
            var h = Hands.Instance;
            byte mask = 0;
            if (h != null && h.rightOn) mask |= 1;
            if (h != null && h.leftOn) mask |= 2;
            _w.Put(mask);
            if ((mask & 1) != 0) PutLocal(h.rightLocal);
            if ((mask & 2) != 0) PutLocal(h.leftLocal);
            if (mask != 0) _w.Put((byte)Mathf.RoundToInt(Mathf.Clamp01(h.grip) * 255));
            var c = h != null ? (h.Carried != null ? h.Carried : Together.Games.Holder.CurrentPlaced) : null;      // (a cue or gun in the hand travels the same way)
            _w.Put(c != null ? c.key : "");
            if (c != null)
            {
                var t = c.transform;
                _w.Put(t.position.x); _w.Put(t.position.y); _w.Put(t.position.z);
                _w.Put(t.rotation.x); _w.Put(t.rotation.y); _w.Put(t.rotation.z); _w.Put(t.rotation.w);
            }
        }

        /// <summary>What I am riding, where on it, and how often I have rung its bell.</summary>
        void PutRide()
        {
            var ride = _me != null ? _me.Riding : null;
            _w.Put(ride != null && ride.placed != null ? ride.placed.key : "");
            if (ride == null || ride.placed == null) return;
            _w.Put((byte)_me.RideSeat);
            _w.Put(_me.BellCount);
        }

        /// <summary>The wings I have on (last of all: an older version stops reading before it).</summary>
        void PutWings()
        {
            var w = _me != null ? _me.Worn : null;
            _w.Put(w != null && w.placed != null ? w.placed.key : ""); if (w != null && w.placed != null) _w.Put(_me.Winging);
            var s = _me != null ? _me.Feet : null; bool on = s != null && s.placed != null;      // what is on my feet, and how my streak looks
            _w.Put(on ? s.placed.key : ""); if (on) { _w.Put(_me.Soaring); _w.Put(s.kind.flies ? Together.Fly.StreakLook.Mine : ""); }
            _w.Put(_me != null ? _me.Size : 1f);
            var g = _me != null ? _me.Gloved : null; bool gloved = g != null && g.placed != null;      // the gloves, and the light between them
            _w.Put(gloved ? g.placed.key : ""); if (gloved) { _w.Put((ushort)Mathf.RoundToInt(_me.Charge * 100f)); if (_me.Charge > 0f) _w.Put(Together.Fly.StreakLook.Mine); }
            _w.Put(w != null && w.placed != null ? Together.Fly.WingLook.Mine : "");      // how I have designed my wings (after everything an older version reads)
            _w.Put((sbyte)Mathf.Clamp(Mathf.RoundToInt(_me != null ? _me.HeadTurn : 0f), -127, 127));      // how far my head is turned from my body
            // on a pogo stick, a unicycle, my hands (after everything an older version reads): which, on what, and the spring or the lean
            byte trick = _me != null ? _me.TrickCode : (byte)0; _w.Put(trick);
            if (trick != 0)
            {
                _w.Put(_me.TrickKey);
                float a = trick == 1 ? _me.ToyA * 100f : trick == 2 ? _me.ToyA * 3f : _me.HandUp ? 100f : 0f, b = trick == 2 ? _me.ToyB * 3f : trick == Together.Tricks.Toy.Handstand ? _me.HandWeight * 100f : 0f;      // (on my hands: how far over I am)
                _w.Put((sbyte)Mathf.Clamp(Mathf.RoundToInt(a), -127, 127)); _w.Put((sbyte)Mathf.Clamp(Mathf.RoundToInt(b), -127, 127));
            }
            // on a ramp, in the air off one, on a rail, crouched to hop (after everything an older version reads)
            var sk = _me != null ? _me.Skate : default; bool any = sk.on || sk.crouch > 0.01f;
            _w.Put(any ? (byte)(0x80 | (sk.on ? 1 : 0) | (sk.air ? 2 : 0) | (sk.grind ? 4 : 0) | ((sk.grab & 3) << 3)) : (byte)0);
            if (any)
            {
                PutDir(sk.up); PutDir(sk.fwd);
                _w.Put((short)Mathf.RoundToInt(sk.flip)); _w.Put((short)Mathf.RoundToInt(sk.shove)); _w.Put((short)Mathf.RoundToInt(sk.bar)); _w.Put((short)Mathf.RoundToInt(sk.whip));
                _w.Put(S8(sk.lean)); _w.Put(S8(sk.nose * 2f)); _w.Put(S8(sk.crouch * 100f)); _w.Put(S8(sk.roll * 2f)); _w.Put(S8(sk.turn));
            }
        }
        static sbyte S8(float v) => (sbyte)Mathf.Clamp(Mathf.RoundToInt(v), -127, 127);
        void PutDir(Vector3 d) { _w.Put(S8(d.x * 127f)); _w.Put(S8(d.y * 127f)); _w.Put(S8(d.z * 127f)); }
        static Vector3 GetDir(NetDataReader r) { var v = new Vector3(r.GetSByte(), r.GetSByte(), r.GetSByte()); return v.sqrMagnitude > 1f ? v.normalized : Vector3.up; }
        static void ReadShoes(RemotePlayer p, NetDataReader r)
        {
            string key = r.AvailableBytes > 0 ? r.GetString(64) : ""; if (string.IsNullOrEmpty(key)) { p.shoeKey = null; p.soaring = false; }
            else { p.shoeKey = key; p.soaring = r.GetBool(); p.streak = r.GetString(160); }
            p.size = r.AvailableBytes >= 4 ? Mathf.Clamp(r.GetFloat(), 0.1f, 64f) : 1f;
            key = r.AvailableBytes > 0 ? r.GetString(64) : ""; p.gloveKey = string.IsNullOrEmpty(key) ? null : key; p.charge = 0f;
            if (p.gloveKey != null) { p.charge = Mathf.Min(r.GetUShort() / 100f, Together.Fly.Orb.Longest); if (p.charge > 0f) p.orbLook = r.GetString(160); }
        }
        void ReadWings(RemotePlayer p, NetDataReader r)
        {
            string key = r.AvailableBytes > 0 ? r.GetString() : "";
            if (string.IsNullOrEmpty(key)) { p.wingKey = null; p.winging = false; } else { p.wingKey = key; p.winging = r.GetBool(); }
            ReadShoes(p, r);
            p.wingLook = r.AvailableBytes > 0 ? r.GetString(400) : "";
            p.headTurn = r.AvailableBytes > 0 ? r.GetSByte() : 0;
            p.trick = r.AvailableBytes > 0 ? r.GetByte() : (byte)0;
            if (p.trick != 0) { p.trickKey = r.GetString(64); float a = r.GetSByte(), b = r.GetSByte(); p.trickA = p.trick == 2 ? a / 3f : a / 100f; p.trickB = p.trick == 2 ? b / 3f : p.trick == Together.Tricks.Toy.Handstand ? b / 100f : 0f; }
            else { p.trickKey = null; p.trickA = p.trickB = 0; }
            byte fl = r.AvailableBytes > 0 ? r.GetByte() : (byte)0;
            if ((fl & 0x80) == 0) { p.skate = default; return; }
            var sk = new Together.Player.SkateShow { on = (fl & 1) != 0, air = (fl & 2) != 0, grind = (fl & 4) != 0, grab = (byte)((fl >> 3) & 3) };
            sk.up = GetDir(r); sk.fwd = GetDir(r);
            sk.flip = r.GetShort(); sk.shove = r.GetShort(); sk.bar = r.GetShort(); sk.whip = r.GetShort();
            sk.lean = r.GetSByte(); sk.nose = r.GetSByte() / 2f; sk.crouch = r.GetSByte() / 100f; sk.roll = r.GetSByte() / 2f; sk.turn = r.GetSByte();
            p.skate = sk;
        }

        void ReadRide(RemotePlayer p, NetDataReader r)
        {
            string key = r.AvailableBytes > 0 ? r.GetString() : "";      // (nothing more: someone on an older version)
            if (string.IsNullOrEmpty(key)) { p.rideKey = null; return; }
            byte seat = r.GetByte(), bell = r.GetByte();
            if (p.rideKey == key && p.rideBell != bell) Ride.ByKey(key)?.Bell();
            p.rideKey = key; p.rideSeat = seat; p.rideBell = bell;
        }

        void PutLocal(Vector3 v)
        {
            _w.Put((short)Mathf.Clamp(Mathf.RoundToInt(v.x * 1000), short.MinValue, short.MaxValue));
            _w.Put((short)Mathf.Clamp(Mathf.RoundToInt(v.y * 1000), short.MinValue, short.MaxValue));
            _w.Put((short)Mathf.Clamp(Mathf.RoundToInt(v.z * 1000), short.MinValue, short.MaxValue));
        }

        static Vector3 GetLocal(NetDataReader r) => new Vector3(r.GetShort() / 1000f, r.GetShort() / 1000f, r.GetShort() / 1000f);

        /// <param name="yaw">Which way they face, as just said (not a number: as they are seen to).</param>
        void ReadHands(RemotePlayer p, NetDataReader r, float yaw = float.NaN)
        {
            if (r.AvailableBytes < 1) return;      // someone on an older version
            byte mask = r.GetByte();
            Vector3 right = default, left = default;
            float grip = 0;
            if ((mask & 1) != 0) right = GetLocal(r);
            if ((mask & 2) != 0) left = GetLocal(r);
            if (mask != 0) grip = r.GetByte() / 255f;
            p.SetHands((mask & 1) != 0, right, (mask & 2) != 0, left, grip);
            p.carrying = null;
            if (r.AvailableBytes < 1) return;
            string key = r.GetString();
            if (string.IsNullOrEmpty(key)) return;
            p.carrying = key;
            var pos = new Vector3(r.GetFloat(), r.GetFloat(), r.GetFloat());
            var rot = new Quaternion(r.GetFloat(), r.GetFloat(), r.GetFloat(), r.GetFloat());
            if (!_carriedTo.TryGetValue(key, out var b)) _carriedTo[key] = b = new Borne();
            b.by = p; b.pos = pos; b.rot = rot; b.right = (mask & 1) != 0; b.inHand = false;
            var body = p.body;
            if (mask == 0 || body == null || body.Flopped || !Placed.All.TryGetValue(key, out var thing) || thing == null) return;
            if (!b.seen) b.held = 0f;
            if (b.seen && b.inHandBefore && body.Working(b.right)) { b.inHand = true; return; }      // (their hand is pouring or drinking with it: it is so here too, and how it lay in the hand before still holds)
            var facing = Quaternion.Euler(0, float.IsNaN(yaw) ? p.transform.eulerAngles.y : yaw, 0);
            var hand = Quaternion.Inverse(p.transform.rotation) * (body.HandTargetWorld(b.right ? right : left) - p.transform.position);
            b.fromHand = Quaternion.Inverse(facing) * (pos - p.HeardAt) - hand; b.turn = Quaternion.Inverse(facing) * rot;
            // (a table dragged over the floor, or a thing still flying from the hand, isn't in it)
            b.inHand = b.inHandBefore = b.fromHand.sqrMagnitude < 0.8f * 0.8f && !Hands.IsHeavy(thing.Bounds);
        }

        /// <summary>What somebody else's body has in its hand, and in which (null: nothing).</summary>
        public Placed CarriedBy(AvatarBody body, out bool right)
        {
            right = true;
            foreach (var kv in _carriedTo)
                if (kv.Value.inHand && kv.Value.by != null && kv.Value.by.body == body && kv.Value.by.carrying == kv.Key && Placed.All.TryGetValue(kv.Key, out var p) && p != null) { right = kv.Value.right; return p; }
            return null;
        }

        /// <summary>It is on somebody now: it goes where they go.</summary>
        public void CarriedNoMore(string key) { if (key != null) _carriedTo.Remove(key); }

        void HandsUpdate() { }      // (what others carry is placed once their arms are: CarriedLate, from Player/Hands.Late.cs)

        /// <summary>Every frame, once everybody's arms are where they go: what others carry is in the palm it is seen in; what
        /// they drag or have just thrown glides to where they last said.</summary>
        public void CarriedLate()
        {
            if (_carriedTo.Count == 0) return;
            float dt = Time.deltaTime, k = 1f - Mathf.Exp(-14f * dt);
            foreach (var kv in _carriedTo)
            {
                if (!Placed.All.TryGetValue(kv.Key, out var p) || p == null) continue;
                var t = p.transform; var b = kv.Value;
                if (!b.seen) { b.seen = true; b.at = t.position; b.atRot = t.rotation; b.off.Set(b.fromHand); b.turnNow = b.turn; }
                b.at = Vector3.Lerp(b.at, b.pos, k); b.atRot = Quaternion.Slerp(b.atRot, b.rot, k);
                var palm = b.inHand && b.by != null && b.by.body != null ? b.by.body.HandPosition(b.right) : null;
                b.held = Mathf.MoveTowards(b.held, palm.HasValue ? 1f : 0f, dt * 4f);
                b.off.To(b.fromHand, 5f, 1f, dt); b.turnNow = Quaternion.Slerp(b.turnNow, b.turn, k);
                if (!palm.HasValue || b.held <= 0f) { t.SetPositionAndRotation(b.at, b.atRot); continue; }
                float w = Mathf.SmoothStep(0f, 1f, b.held); var q = b.by.transform.rotation;
                if (b.by.body.Working(b.right)) q = b.by.body.HeldTurn(b.right) * q;      // (poured, drunk from)
                var inPalm = palm.Value + q * b.off.x; var turned = q * b.turnNow;
                if (b.held >= 1f) { b.at = inPalm; b.atRot = turned; }      // (let go, it goes on from there)
                t.SetPositionAndRotation(Vector3.Lerp(b.at, inPalm, w), Quaternion.Slerp(b.atRot, turned, w));
            }
        }

        // ------------------------------------------------------------------ taking hold and letting go

        /// <summary>I have hold of this, or it is on me. riders: what goes along with it (the lamp on a table that is being
        /// dragged, the shopping in a bag). Only the game it happens in knows that: the others are told, and never work it
        /// out themselves. (They used to, from its size: wings somebody put on in a kitchen took the kitchen with them.)</summary>
        public void SendHandGrab(string key, bool holding, List<(Placed p, Transform parent)> riders = null)
        {
            if (!InRoom) return;
            _w.Reset();
            _w.Put(MsgHandGrab);
            _w.Put(key);
            _w.Put(holding);
            var with = riders == null ? new List<string>() : riders.Where(q => q.p != null).Select(q => q.p.key).Take(2000).ToList();
            _w.Put((ushort)with.Count);
            foreach (var k in with) _w.Put(k);
            _client.SendToOthers(_w, DeliveryMethod.ReliableOrdered);
        }

        /// <summary>Where something I moved by hand came to rest. Alone, it is saved straight away; in a room it goes to
        /// everyone, and the host's game saves it into the arrangement (and tells anyone who arrives later).</summary>
        /// <summary>byMe: false when it is the game's doing, not the person's (so nobody is told they moved it).</summary>
        public void SendHandPlace(HouseLayout.State s, bool byMe = true)
        {
            if (Together.Ships.ShipRooms.SetDown(s)) return;      // (set down aboard a ship: it stays aboard)
            HouseLayout.ApplyBy(byMe ? (byte)MyId : HouseLayout.Nobody, s, !InRoom || IsHost);
            if (!InRoom) return;
            _w.Reset();
            _w.Put(MsgHandPlace);
            _w.Put(s.key);
            _w.Put(s.id ?? "");
            _w.Put(s.pos.x); _w.Put(s.pos.y); _w.Put(s.pos.z);
            _w.Put(s.rot.x); _w.Put(s.rot.y); _w.Put(s.rot.z); _w.Put(s.rot.w);
            _w.Put(byMe);
            _client.SendToOthers(_w, DeliveryMethod.ReliableOrdered);
        }

        /// <summary>Nobody has hold of this any longer (it was set down aboard a ship).</summary>
        public void HandLet(string key) { _carriedTo.Remove(key); Unride(key); FreeRiders(key); _heldBy.Remove(key); }

        // ------------------------------------------------------------------ slaps

        public void Slap(byte target, Vector3 handVelocity, bool foot = false)
        {
            SlapHere(target, handVelocity);
            Together.Build.Npc.ByNum(target)?.Slapped((byte)MyId, handVelocity.magnitude);
            if (!InRoom) return;
            _w.Reset();
            _w.Put(MsgSlap);
            _w.Put(target);
            _w.Put(handVelocity.x); _w.Put(handVelocity.z);
            _w.Put(foot);
            _client.SendToOthers(_w, DeliveryMethod.ReliableOrdered);
            Debug.Log($"[Hands] {(foot ? "kicked" : "slapped")} {target}");
        }

        void SlapHere(byte target, Vector3 dir)
        {
            AvatarBody body = null;
            Vector3 at;
            if (target == MyId)
            {
                body = _myBody;
                at = _me != null ? _me.transform.position + Vector3.up * 1.4f : Vector3.zero;
            }
            else if (Together.Build.NpcDoc.IsPerson(target))
            {
                var person = Together.Build.Npc.ByNum(target);
                body = person != null ? person.BodyNow : null;
                var head = body != null ? person.Head : null;
                if (body == null || head == null) return;
                at = head.position;
            }
            else if (_players.TryGetValue(target, out var p) && p != null)
            {
                body = p.body;
                at = p.HeadAnchor.position;
            }
            else return;
            if (body != null) body.Flinch(dir);
            if (_smack == null) _smack = MakeSmack();
            var go = new GameObject("Smack");
            go.transform.position = at;
            var src = go.AddComponent<AudioSource>();
            src.clip = _smack;
            src.spatialBlend = 1f;
            src.minDistance = 1.5f;
            src.maxDistance = 18f;
            src.pitch = Random.Range(0.9f, 1.12f);
            src.volume = Mathf.Clamp01(0.5f + dir.magnitude * 0.08f);
            src.Play();
            Destroy(go, 1f);
        }

        /// <summary>A short, bright smack: a burst of noise, a little low thump under it, gone in a tenth of a second.</summary>
        static AudioClip MakeSmack()
        {
            const int rate = 48000;
            int n = rate / 7;
            var data = new float[n];
            var rng = new System.Random(7);
            float low = 0, high = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float noise = (float)(rng.NextDouble() * 2 - 1);
                low += (noise - low) * 0.08f;                   // a body to the sound
                high = noise - low;                             // the crack
                float env = Mathf.Exp(-t * 55f) * Mathf.Clamp01(t * 2000f);
                float thump = Mathf.Sin(2 * Mathf.PI * 140f * t) * Mathf.Exp(-t * 40f);
                data[i] = Mathf.Clamp((high * 0.75f + low * 1.6f) * env + thump * 0.35f, -1f, 1f);
            }
            var clip = AudioClip.Create("smack", n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // ------------------------------------------------------------------ messages

        bool HandsData(byte type, byte from, NetDataReader r)
        {
            switch (type)
            {
                case MsgSlap:
                {
                    byte target = r.GetByte();
                    var dir = new Vector3(r.GetFloat(), 0, r.GetFloat());
                    SlapHere(target, dir);
                    bool kick = r.AvailableBytes > 0 && r.GetBool();
                    if (target == MyId) AiSaw(from, kick ? "kicked you" : "slapped you", 3);
                    Together.Build.Npc.ByNum(target)?.Slapped(from, dir.magnitude);
                    return true;
                }
                case MsgHandGrab:
                {
                    string key = r.GetString();
                    bool holding = r.GetBool();
                    if (holding)
                    {
                        _heldBy[key] = from;
                        FreeRiders(key);
                        // (nothing said of what goes along, by a game from before this: then nothing does)
                        int n = r.AvailableBytes >= 2 ? r.GetUShort() : 0;
                        Placed.All.TryGetValue(key, out var p);
                        for (; n > 0 && r.AvailableBytes > 0; n--)
                        {
                            string with = r.GetString();
                            if (p == null || with == key || !Placed.All.TryGetValue(with, out var rider) || rider == null) continue;
                            if (_heldBy.ContainsKey(with) || p.transform.IsChildOf(rider.transform) || Hands.Instance != null && Hands.Instance.Carried == rider) continue;
                            Unride(with);
                            if (!_remoteRiders.TryGetValue(key, out var riders)) _remoteRiders[key] = riders = new List<(Placed, Transform)>();
                            riders.Add((rider, rider.transform.parent));
                            rider.transform.SetParent(p.transform, true);
                        }
                    }
                    return true;
                }
                case MsgHandPlace:
                {
                    var s = new HouseLayout.State
                    {
                        key = r.GetString(), id = r.GetString(), present = true,
                        pos = new Vector3(r.GetFloat(), r.GetFloat(), r.GetFloat()),
                        rot = new Quaternion(r.GetFloat(), r.GetFloat(), r.GetFloat(), r.GetFloat()),
                    };
                    if (string.IsNullOrEmpty(s.id)) s.id = null;
                    _carriedTo.Remove(s.key);
                    Unride(s.key); FreeRiders(s.key);
                    _heldBy.Remove(s.key);
                    bool theirs = r.AvailableBytes < 1 || r.GetBool();
                    Together.Ships.ShipRooms.ToHand = !theirs;      // (somebody took it out of their inventory: it is on its way to their hand)
                    try { HouseLayout.ApplyBy(theirs ? from : HouseLayout.Nobody, s, IsHost); }      // the host keeps it in the arrangement and passes it on
                    finally { Together.Ships.ShipRooms.ToHand = false; }
                    return true;
                }
            }
            return false;
        }

        /// <summary>Someone left: whatever they were holding stays where it is now.</summary>
        void HandsForget(byte id)
        {
            var keys = new List<string>();
            foreach (var kv in _heldBy) if (kv.Value == id) keys.Add(kv.Key);
            foreach (var k in keys)
            {
                _heldBy.Remove(k);
                _carriedTo.Remove(k);
                FreeRiders(k);
            }
        }

        /// <summary>What goes along with this thing somebody else has hold of stays where it now is.</summary>
        public void FreeRiders(string key)
        {
            if (key == null || !_remoteRiders.TryGetValue(key, out var riders)) return;
            foreach (var (p, parent) in riders) if (p != null) p.transform.SetParent(parent, true);
            _remoteRiders.Remove(key);
        }
        /// <summary>This one goes along with nothing anymore (it has been put somewhere itself).</summary>
        void Unride(string key)
        {
            foreach (var riders in _remoteRiders.Values)
                for (int i = riders.Count - 1; i >= 0; i--)
                    if (riders[i].p != null && riders[i].p.key == key) { riders[i].p.transform.SetParent(riders[i].parent, true); riders.RemoveAt(i); }
        }
    }
}
