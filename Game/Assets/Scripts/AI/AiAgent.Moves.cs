using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.AI
{
    /// <summary>Hugging somebody (or hugging them back), a flip that may or may not come off, and kicking things.</summary>
    public partial class AiAgent
    {
        static IEnumerable<JObject> MoveTools() => new[]
        {
            Fn("hug", "Put your arms around someone near you (also how you hug someone back). Only if you want to: nobody has to hug anybody.", ("person", "who")),
            Fn("let_go", "Let go of the hug you are in."),
            Fn("flip", "Jump and turn over in the air. You may well not land it.", ("kind", "backflip, frontflip or sideways")),
            Fn("jump", "Jump: on the spot, over something low (railing, low wall, hedge, bench), up onto it, or dive over it, rolling head over heels. walk_to already jumps over what is in the way when it has to.", ("how", "up, over, onto or dive over"), ("thing", "what to jump over or onto, if anything")),
            Fn("kick", "Kick what is in front of you (look at it or walk up to it first); small things go flying.", ("thing", "what to kick")),
        };
        static readonly HashSet<string> MoveToolNames = new HashSet<string> { "hug", "let_go", "flip", "kick", "jump" };

        async Task<string> DoMove(string name, JObject a)
        {
            switch (name)
            {
                case "let_go":
                    if (_me.Hugging == null) return "you aren't hugging anyone";
                    _me.StopHugging();
                    return "you let go";
                case "hug":
                {
                    string want = ((string)a["person"] ?? "").Trim().ToLowerInvariant();
                    var people = People();
                    var t = people.Where(p => want.Length == 0 || p.name.ToLowerInvariant().Contains(want) || want.Contains(p.name.ToLowerInvariant())).OrderBy(p => p.dist).FirstOrDefault();
                    if (t == null) return $"{(want.Length > 0 ? (string)a["person"] : "nobody")} isn't here";
                    var rp = t.transform.GetComponent<RemotePlayer>();
                    if (rp == null) return $"you can't hug {t.name}";
                    if (rp.Seated) return $"{t.name} is sitting down: not till they stand up";
                    if (_me.OnRide) StopRiding();
                    if (_me.Seated) { _me.StandUp(); await Wait(0.5f); }
                    if (Vector3.Distance(Flat(rp.transform.position), Flat(_me.transform.position)) > 1.6f)
                    {
                        var went = await WalkTo(t, 1.1f);
                        if (!went.StartsWith("you are")) return went;
                    }
                    if (Walled(EyesAt(_me.transform.position), t)) return $"there is a wall between you and {t.name}";
                    bool back = _net.HuggingMe(rp.id);
                    if (!_me.HugSomeone(rp)) return $"you can't hug {t.name} just now";
                    _net.Face("happy", 5f);
                    return back ? $"you hugged {t.name} back: you are both hugging (let_go when you want to)" : $"you are hugging {t.name}";
                }
                case "jump": return await DoJump(a);
                case "flip":
                {
                    if (_me.Seated) { _me.StandUp(); await Wait(0.5f); }
                    if (_me.OnRide || _me.Down) return "you can't just now";
                    string kind = ((string)a["kind"] ?? "backflip").ToLowerInvariant();
                    float hard = Random.Range(900f, 1700f);      // (she judges it about as well as anyone)
                    _me.JumpNow(Random.Range(0.55f, 0.95f), kind.Contains("side") ? new Vector2(hard, 0) : new Vector2(0, kind.Contains("front") ? hard : -hard));
                    for (float t = 0; t < 2f; t += 0.1f) { await Wait(0.1f); if (t > 0.3f && !_me.Airborne) break; }
                    return _me.Down ? "you jumped, turned over, came down wrong and landed in a heap on the floor (you get up by yourself)" : "you did it, and landed on your feet";
                }
                case "kick":
                {
                    if (Hands.Instance == null) return "your legs aren't working";
                    if (_me.Seated) { _me.StandUp(); await Wait(0.5f); }
                    string want = ((string)a["thing"] ?? "").Trim();
                    var t = want.Length > 0 ? Find(want) : null;
                    if (want.Length > 0 && t == null) return $"you can't see {want}";
                    if (t != null && Vector3.Distance(Flat(t.point), Flat(_me.transform.position)) > 1f)
                    {
                        var went = await WalkTo(t, 0.75f);
                        if (!went.StartsWith("you are")) return went;
                    }
                    if (t != null) { var d = t.point - _me.transform.position; _yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; _me.SetLook(_yaw, 40f); await Wait(0.3f); }
                    int was = Hands.Instance.ShovedCount;
                    Hands.Instance.Kick(true, t != null && t.point.y - _me.transform.position.y < 0.35f ? 45f : 10f);
                    await Wait(0.5f);
                    return Hands.Instance.ShovedCount > was ? $"you kicked {(t != null ? t.name : "it")} and it went flying" : "you kicked, and nothing moved";
                }
            }
            return "you can't do that";
        }
    }
}
