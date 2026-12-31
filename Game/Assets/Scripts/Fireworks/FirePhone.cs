using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Net;
using UnityEngine;

namespace Together.Fireworks
{
    /// <summary>The phone's Fireworks app and the console's word: what there is to play, what is on, and starting and ending it.</summary>
    public static class FirePhone
    {
        static bool Host { get { var n = NetGame.Instance; return n == null || !n.InRoom || n.IsHost; } }

        public static JObject State()
        {
            var on = Display.Playing; var me = Media.Radio.LocalPlayer(); var box = me != null ? FireBox.Near(me.transform.position, 400f) : null; JObject One(Show s, bool ready) => new JObject { ["id"] = s.id, ["name"] = s.name, ["length"] = Mathf.RoundToInt(s.Length), ["ready"] = ready };
            return new JObject
            {
                ["on"] = on == null ? null : new JObject { ["name"] = on.name, ["by"] = Display.By == FireThings.MyId ? "you" : NetGame.Instance?.NameOf(Display.By), ["into"] = Mathf.Round(Display.Into), ["length"] = Mathf.RoundToInt(on.Length), ["stop"] = FireThings.MayStop(FireThings.MyId) },
                ["shows"] = new JArray(Library.Shows.Where(s => s.items.Count > 0).Take(60).Select(s => One(s, false)).Concat(FireThings.Ready.Select(s => One(s, true)))),
                ["box"] = box != null ? box.Called : null, ["far"] = box != null ? Mathf.RoundToInt(Vector3.Distance(box.Position, me.transform.position)) : 0, ["calm"] = Mathf.Round(Sky.Calm * 100f) / 100f, ["loud"] = Mathf.Round(FireSounds.Loud * 100f) / 100f, ["night"] = Display.Held, ["host"] = Host,
            };
        }

        /// <summary>What the app asks for; what to say about it, or null.</summary>
        public static string Do(JObject a)
        {
            if (a["calm"] != null) { Sky.Calm = (float)a["calm"]; return null; } if (a["loud"] != null) { FireSounds.Loud = (float)a["loud"]; return null; }
            if (a["night"] != null) return Night((bool)a["night"]); if (a["stop"] != null) return Stop();
            if (a["play"] != null) { var s = FireThings.Named((string)a["play"]); return s == null ? "That show isn't here any more." : Go(s); } if (a["go"] != null) return Go(null); return null;
        }
        public static string Go(Show s) { var me = Media.Radio.LocalPlayer(); if (me == null) return "The game isn't up yet."; string no = FireThings.Light(s, me.transform.position); return no ?? (Display.Into < -20 ? "Night is coming. Go outside and look up!" : "The fuse is burning. Look up!"); }
        public static string Stop() { if (Display.Playing == null) return "No show is on."; if (!FireThings.MayStop(FireThings.MyId)) return "Whoever started it can end it, and so can the host."; string n = Display.Playing.name; Display.Halt(); return $"\"{n}\" is ending."; }
        public static string Night(bool on) { if (!Host) return "Only the host can bring the night."; Display.Night(on); return on ? "Night is coming, for everybody." : "The day goes on as it was."; }

        // ------------------------------------------------------------------ the console

        [RuntimeInitializeOnLoadMethod] static void Commands()
        {
            Console.Register("fireworks", "fireworks [list | go [name] | stop | night [on|off] | calm [on|off|0 to 100]]",
                "Fireworks. Alone it says what is on. list: the shows there are, yours and the ready ones. go: starts one from the box nearest to you (without a name: the one the box was last in). stop: ends it for everybody. night: brings the night without a show, and lets it go again. calm: a gentler, dimmer sky, on this computer only.", c =>
            {
                string what = c.Count > 0 ? c.Arg(0).ToLowerInvariant() : "", more = c.Count > 1 ? c.Arg(1).ToLowerInvariant() : "";
                switch (what)
                {
                    case "": case "status": c.Say(Display.Playing == null ? "No show is on. 'fireworks list' says what there is, 'fireworks go' starts one." : FireThings.OnNow() + "." + (FireThings.InTheSky() is string sky ? " In the sky now: " + sky + "." : "")); if (StudioRunner.Waits is string w) c.Say(w + "."); break;
                    case "list": foreach (var s in Library.Shows.Where(s => s.items.Count > 0)) c.Say($"{s.name}: {Time(s)}, yours"); foreach (var s in FireThings.Ready) c.Say($"{s.name}: {Time(s)}, ready to play"); if (Library.Shows.Count + FireThings.Ready.Count == 0) c.Say("There are no shows yet: Use on a box of fireworks makes one."); break;
                    case "go": case "start": { Show s = null; if (c.Count > 1) { string name = c.Rest(1); s = FireThings.Named(name); if (s == null) { c.Fail($"There is no show called '{name}'. 'fireworks list' says which there are."); break; } } var me = Media.Radio.LocalPlayer(); if (me == null) { c.Fail("Nobody is in the world yet."); break; } string no = FireThings.Light(s, me.transform.position); if (no != null) c.Fail(no); else c.Say(FireThings.OnNow() + "."); break; }
                    case "stop": case "end": if (Display.Playing == null) c.Fail("No show is on."); else c.Say(Stop()); break;
                    case "night": c.Say(Night(more == "" ? !Display.Held : more != "off")); break;
                    case "calm": Sky.Calm = more == "" ? Sky.Calm > 0.01f ? 0f : 1f : more == "off" ? 0f : c.Float(1, out float v) ? v / 100f : 1f; c.Say(Sky.Calm > 0.01f ? $"The sky is calmer now ({Sky.Calm * 100f:0}%)." : "The sky is as it was made."); break;
                    default: c.Fail("fireworks list|go|stop|night|calm"); break;
                }
            }, Console.Where.Host, (a, t) => a == 0 ? new[] { "list", "go", "stop", "night", "calm" } : a == 1 ? Library.Shows.Concat(FireThings.Ready).Select(s => s.name).Concat(new[] { "on", "off" }) : null).In("Fireworks");
        }
        static string Time(Show s) { int t = Mathf.RoundToInt(s.Length); return $"{t / 60}:{t % 60:00}"; }
    }
}
