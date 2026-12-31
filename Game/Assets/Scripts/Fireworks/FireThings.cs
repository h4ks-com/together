using System;
using System.Collections.Generic;
using Together.Build;
using Together.Games;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Fireworks
{
    /// <summary>What the things of the fireworks share: how a catalogue thing comes to be one (GamesHub.Attach), the shoot button on a thing with a second
    /// use, who may do what, and a word to everybody when a show begins.</summary>
    public sealed partial class FireThings : MonoBehaviour
    {
        static FireThings _me;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] static void AheadOfBoot() => Together.GameScene.WhenIn(() => { if (_me != null) return; var g = new GameObject("Fireworks things"); DontDestroyOnLoad(g); _me = g.AddComponent<FireThings>(); });

        /// <summary>From GamesHub.Attach: true when it was one of ours.</summary>
        public static bool Attach(GameObject go, string id)
        {
            if (FireBox.Names.ContainsKey(id)) { if (go.GetComponent<FireBox>() == null) go.AddComponent<FireBox>().Init(id); return true; }
            if (id == "sparkler") { if (go.GetComponent<Tool>() == null) { go.AddComponent<Tool>().wand = true; go.AddComponent<Sparkler>(); } return true; }
            if (id == "sky_lantern") { if (go.GetComponent<SkyLantern>() == null) go.AddComponent<SkyLantern>(); return true; }
            return id == "long_match";
        }

        static readonly RaycastHit[] _hits = new RaycastHit[24];
        /// <summary>Is there nothing but sky above this spot? What to say when there is something.</summary>
        public static bool OpenSky(Vector3 from, Transform self, bool aboard, string called, out string no)
        {
            no = null; if (Together.World.Water.Over(from, out float surface, out _) && surface > from.y) { no = "It is under water. Put it on the shore or on a deck: it likes to be dry."; return false; }
            int n = Physics.RaycastNonAlloc(new Ray(from, Vector3.up), _hits, 260f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = _hits[i].collider; if (c == null || self != null && c.transform.IsChildOf(self) || c is CharacterController || c.GetComponentInParent<FirstPersonController>() != null || c.GetComponentInParent<Together.Animals.Creature>() != null || c.GetComponentInParent<Together.Fly.Craft>() != null) continue;
                if (aboard && _hits[i].distance > 3.5f && c.GetComponentInParent<Together.Ships.Ship>() != null) continue;      // (yards and sails: what goes up finds its way between them)
                no = aboard ? "It needs open sky above it. Take it up on deck." : $"There is a roof over it. Take the {called} outside, where everybody can see it."; return false;
            }
            return true;
        }

        // ------------------------------------------------------------------ word from and to the others

        NetGame _net;
        internal static void Send(string kind, string header) { var n = NetGame.Instance; if (n != null && n.InRoom) n.SendEnvelope(RelayProtocol.Everyone, kind, header); }
        void Got(byte from, string kind, string header, byte[] data)
        {
            if (_net.InRoom && from == _net.MyId) return; if (kind == "sparkler") Sparkler.Heard(header); else if (kind == "skylantern") SkyLantern.Sky.Take(SkyLantern.Flight.Read(header), from);
        }
        /// <summary>Somebody new: the host says what burns and what flies.</summary>
        void Came(byte id, string name)
        {
            if (!_net.IsHost) return; foreach (var kv in Sparkler.Lit) _net.SendEnvelope(id, "sparkler", $"{kv.Key}\n{kv.Value.ToString("R", System.Globalization.CultureInfo.InvariantCulture)}"); foreach (var f in SkyLantern.Sky.Up) _net.SendEnvelope(id, "skylantern", f.Say());
        }

        // ------------------------------------------------------------------ Use, with one of them in the hand

        static bool OtherUse(FirstPersonController me) => me.LookingAt(out var hit) && (hit.collider.GetComponentInParent<IUsable>() != null || hit.collider.GetComponentInParent<Together.World.Door>() != null);
        static Placed LanternHeld { get { var h = Hands.Instance; var p = h != null ? h.Held : null; return p != null && p.GetComponent<SkyLantern>() != null ? p : null; } }
        /// <summary>From the player's Use: lights the sparkler in my hand, lets the lantern I carry rise. False when it is neither.</summary>
        public static bool UseHeld(FirstPersonController me)
        {
            var s = Sparkler.Mine; if (s != null && s.Unlit && !OtherUse(me)) { Sparkler.Light(s); return true; }
            var l = LanternHeld; if (l != null && !OtherUse(me)) { l.GetComponent<SkyLantern>().Use(me); return true; } return false;
        }
        public static string WordHeld(FirstPersonController me) { var s = Sparkler.Mine; if (s != null && s.Unlit) return OtherUse(me) ? null : "light it"; return LanternHeld != null && !OtherUse(me) ? "let it rise" : null; }

        public static byte MyId { get { var n = NetGame.Instance; return (byte)(n != null && n.InRoom ? n.MyId : 0); } }
        /// <summary>Who may end a show: whoever started it, and the host.</summary>
        public static bool MayStop(byte who) { var n = NetGame.Instance; return n == null || !n.InRoom || who == Display.By || who == RelayProtocol.HostId; }

        /// <summary>The shows that come with the game.</summary>
        public static IReadOnlyList<Show> Ready => Together.Fireworks.Ready.All;

        // ------------------------------------------------------------------ the second use

        static ISecond Pointed(FirstPersonController me) { if (me == null || me.Seated || me.HandsHeld || Holder.Current != null || !me.LookingToUse(out var hit)) return null; return hit.collider.GetComponentInParent<ISecond>(); }
        /// <summary>The word for the shoot button on what I point at (Reticle), or null.</summary>
        public static string SecondWord(FirstPersonController me) => Pointed(me)?.Second(me);

        void Awake() { Display.Changed += Changed; Display.Changed += NewSky; }
        void OnDestroy() { Display.Changed -= Changed; Display.Changed -= NewSky; }
        void Update()
        {
            if (_net == null && NetGame.Instance != null) { _net = NetGame.Instance; _net.EnvelopeReceived += Got; _net.PlayerJoined += Came; }
            Watch(); if (NetGame.Headless) return; var me = Media.Radio.LocalPlayer();
            if (me != null && !me.aiDriven && Cursor.lockState == CursorLockMode.Locked && !me.inputCaptured && !FirstPersonController.PointerMode && !BuildMode.Active && Controls.Down("fire")) { var s = Sparkler.Mine; if (s != null) { if (s.Unlit) Sparkler.Light(s); } else Pointed(me)?.DoSecond(me); }
        }

        static Show _told;
        static void Changed()
        {
            var hub = Phone.PhoneHub.Instance; if (hub != null) hub.Changed();
            var s = Display.Playing; if (s == null || s == _told) return; _told = s; if (NetGame.Headless || Display.By == MyId) return; var net = NetGame.Instance;
            UI.Toasts.Say("star", $"{(net != null ? net.NameOf(Display.By) : "Somebody")} lit the fireworks: \"{s.name}\". Come outside and look up!", "fireworks");
        }
    }
}
