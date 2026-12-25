using System.Collections.Generic;
using System.Linq;
using LiteNetLib;
using LiteNetLib.Utils;
using Together.Player;
using UnityEngine;

namespace Together.Net
{
    /// <summary>
    /// Custom actions (a player's own buttons: say a line, do an emote, press one of the game's actions, wait), emotes
    /// shown to everyone, and the microphone switch.
    /// </summary>
    public partial class NetGame
    {
        const byte MsgEmote = 15;

        class Running
        {
            public Controls.Custom action;
            public int step;
            public float waitUntil;
        }

        readonly List<Running> _running = new List<Running>();

        void ActionsUpdate()
        {
            if (Controls.Down("mic"))
            {
                openMic = !openMic;
                PlayerPrefs.SetInt("tg.openmic", openMic ? 1 : 0);
                Together.UI.Toasts.Say("voice", openMic ? "Microphone open: everyone hears you." : "Microphone: hold " + Controls.Describe(Controls.Get("talk")[0]) + " to talk.", "mic");
            }
            // the emotes' own keys (the number row, and Alt with it)
            foreach (var a in Controls.All) { var em = Controls.EmoteOf(a.id); if (em != null && Controls.Down(a.id)) Emote(em); }
            if (!Controls.Suspended)
                foreach (var c in Controls.CustomActions)
                    if (c.binds.Any(Controls.BindDown) && !_running.Any(r => r.action == c))
                        Run(c);
            for (int i = _running.Count - 1; i >= 0; i--)
            {
                var r = _running[i];
                while (r.step < r.action.steps.Count && Time.unscaledTime >= r.waitUntil)
                {
                    var s = r.action.steps[r.step++];
                    switch (s.kind)
                    {
                        case "say": if (!string.IsNullOrWhiteSpace(s.text)) SendTyped(s.text); break;
                        case "emote": Emote(s.text); break;
                        case "do": Controls.Press(s.text); r.waitUntil = Time.unscaledTime + 0.05f; break;
                        case "wait": r.waitUntil = Time.unscaledTime + Mathf.Max(0f, s.seconds); break;
                        case "mute": case "kick": case "ban": HostStep(s.kind, s.text); break;
                    }
                }
                if (r.step >= r.action.steps.Count && Time.unscaledTime >= r.waitUntil) _running.RemoveAt(i);
            }
        }

        /// <summary>A step of one of my own buttons that only a host can do: mute (and unmute), send out or ban the person
        /// named, or, with no name, the person I am looking at.</summary>
        void HostStep(string kind, string name)
        {
            if (!InRoom || !IsHost) { Together.UI.Toasts.Say("person", "Only the host of a room can do that.", "hoststep"); return; }
            byte id = 0xFE;
            if (!string.IsNullOrWhiteSpace(name)) id = IdOf(name.Trim());
            else { var me = Together.Media.Radio.LocalPlayer(); var p = me != null ? me.PersonAhead() : null; if (p != null) id = p.id; }
            if (id == 0xFE || id == MyId || !_names.ContainsKey(id)) { Together.UI.Toasts.Say("person", string.IsNullOrWhiteSpace(name) ? "Look at the person first." : name.Trim() + " isn't here.", "hoststep"); return; }
            if (kind == "mute") Mute(id, !IsMuted(id)); else Kick(id, kind == "ban");
        }

        /// <summary>Runs a custom action now (also used by the menu's "Try it").</summary>
        public void Run(Controls.Custom c)
        {
            if (c == null || c.steps.Count == 0) return;
            _running.Add(new Running { action = c, step = 0, waitUntil = 0 });
        }

        /// <summary>My avatar does an emote, and everyone sees it.</summary>
        public void Emote(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            if (id == "jump" && _me != null) { _me.JumpNow(); return; }      // a real one: everyone sees it because it happens
            if (_myBody != null) _myBody.PlayEmote(id);
            if (!InRoom) return;
            _w.Reset();
            _w.Put(MsgEmote);
            _w.Put(id);
            _client.SendToOthers(_w, DeliveryMethod.ReliableOrdered);
        }

        bool ActionData(byte type, byte from, NetDataReader r)
        {
            if (type != MsgEmote) return false;
            var id = r.GetString();
            if (_players.TryGetValue(from, out var p) && p != null && p.body != null) p.body.PlayEmote(id);
            if (id != "stand") AiSaw(from, "did this: " + id.Replace('_', ' '), id == "wave" ? 2 : 1);
            return true;
        }
    }
}
