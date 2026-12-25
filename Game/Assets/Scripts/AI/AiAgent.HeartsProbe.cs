using System.Collections;
using System.Linq;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Cooking;
using Together.Love;
using Together.Net;
using UnityEngine;

namespace Together.AI
{
    /// <summary>-tg-ai-heartsprobe: a companion's side of hearts through her own tool, with another game
    /// (-tg-heartsnet, Love/HeartsNetTest.cs) on the other side: asked and saying yes, her "I do", seeing the shared
    /// money, ending it, and asking in her turn.</summary>
    public partial class AiAgent
    {
        IEnumerator HeartsProbe()
        {
            if (_probing) yield break; _probing = true; HouseLayout.SaveEnabled = false; NetGame.AutoWalkPaused = true; _me.GetComponent<CharacterController>().enabled = true;
            int bad = 0; void Say(bool ok, string s) { if (!ok) bad++; Debug.Log("[HeartsNet] companion " + (ok ? "ok: " : "WRONG: ") + s); }
            float t0 = Time.time; while ((!_navBuilt || _navStale || !_net.Others.Any()) && Time.time - t0 < 90) yield return null;
            string said = "";
            IEnumerator Try(string name, JObject a, float limit) { var job = Do(name, a); float b = Time.time; while (!job.IsCompleted && Time.time - b < limit) yield return null; said = job.IsCompleted ? job.IsFaulted ? "FAULT " + job.Exception.InnerException : job.Result : "(still busy)"; }
            IEnumerator Until(System.Func<bool> so, float limit) { float b = Time.time; while (!so() && Time.time - b < limit) yield return null; }
            string heard = "", told = ""; HeartWords();
            Hearts.Happened += (what, who, more, s) => heard += what + " ";
            _net.EnvelopeReceived += (f, k, t, _) => { if (k == "heartstest") told += t + " "; };
            yield return new WaitForSeconds(3);
            string ann = _net.Others.FirstOrDefault(o => o != null)?.playerName ?? "Ann";
            Together.UI.Waypoints.Hook();      // (a person's game does this from its map on screen; a companion's has none)
            _net.SendEnvelope(NetGame.Everyone, "heartstest", "ready");

            // asked: she knows it, and answers with her own tool
            yield return Until(() => Hearts.AskedBy != null, 90);
            Say(Hearts.AskedBy == ann && heard.Contains("asked") && HeartWords().Contains("has asked you to marry them"), $"was asked, and knows it (close to {ann}: {Hearts.Close(Name, ann):0}%)");
            yield return Try("marriage", new JObject { ["action"] = "yes", ["person"] = "", ["words"] = "Yes. I will." }, 30);
            yield return Until(() => Hearts.Mine != null, 20);
            Say(Hearts.Mine != null && !Hearts.Mine.Married && Hearts.Mine.Other(Name) == ann && HeartWords().Contains("engaged to be married to " + ann), $"marriage yes: \"{said}\"; her game knows they are engaged");
            // the wedding: told of it; asked; her own "I do"
            yield return Until(() => Hearts.Mine != null && Hearts.Mine.wedding.set, 30);
            Say(Hearts.Mine != null && Hearts.Mine.wedding.set && heard.Contains("wedding"), $"told of the wedding: {Hearts.Mine?.wedding.place}");
            yield return Until(() => Wedding.AskedOfMe, 90);
            Say(Wedding.AskedOfMe && heard.Contains("vow") && HeartWords().Contains("you have just been asked"), "at the wedding she is asked, and knows it");
            yield return new WaitForSeconds(0.8f);
            // (when it is her turn to kneel she turns to the one she is marrying and looks down at their foot)
            int kneels0 = Hearts.RiteKneels, rises0 = Hearts.RiteRises; float faced = 999f, eyeOff = 999f;
            yield return Try("marriage", new JObject { ["action"] = "i_do", ["person"] = "", ["words"] = "" }, 30);
            for (float b = Time.time; Time.time - b < 30f && !(Hearts.Mine != null && Hearts.Mine.Married);)
            {
                var annAt = Hearts.At(ann);
                if (annAt != null && Hearts.RiteKneels > kneels0 && Hearts.RiteRises == rises0)
                {
                    Vector3 to = annAt.Value - _me.transform.position;
                    faced = Mathf.Min(faced, Mathf.Abs(Mathf.DeltaAngle(_me.transform.eulerAngles.y, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg)));
                    if (_lookAt == null) eyeOff = Mathf.Min(eyeOff, Vector3.Distance(_lookPoint, annAt.Value + Vector3.up * 0.1f));
                }
                yield return null;
            }
            Say(Hearts.RiteKneels == kneels0 + 1 && faced < 12f && eyeOff < 0.5f, $"kneeling to put the sock on, she turns to {ann} ({faced:0} degrees off them at the nearest) and looks at their foot ({eyeOff:0.0} m off; told to kneel {Hearts.RiteKneels - kneels0} time(s))");
            Say(Hearts.Mine != null && Hearts.Mine.Married && HeartWords().Contains("You are married to " + ann) && Hearts.Close(Name, ann) >= 85f, $"marriage i_do: \"{said}\"; married, and very dear to each other ({Hearts.Close(Name, ann):0}%)");
            // what her game sees of it all
            {
                yield return Until(() => told.Contains("sees "), 40);
                int want = -1; { var m = System.Text.RegularExpressions.Regex.Match(told, @"sees (\d+)"); if (m.Success) want = int.Parse(m.Groups[1].Value); }
                var annBody = _net.Others.FirstOrDefault(o => o != null && o.playerName == ann);
                bool Way() => Together.UI.Waypoints.All.Any(w => w.name != null && w.name.ToLowerInvariant().Contains("test spot"));
                bool Label() => annBody != null && annBody.GetComponentsInChildren<TextMesh>(true).Any(t => t.text != null && t.text.Contains("married to " + Name));
                int People() { Together.UI.MapMarks.Gather(); return Together.UI.MapMarks.Seen.Count(d => d.shape == "diamond"); }
                yield return Until(() => Way() && Label() && People() == want, 20);
                int people = People(); bool annDot = Together.UI.MapMarks.Seen.Any(d => d.name == ann);
                bool all = Way() && Label() && people == want && annDot;
                Say(all, $"her game sees it: \"married to {Name}\" under {ann}'s name {(Label() ? "yes" : "NO")}; the street's people on the map {people} (the host has {want}); {ann} on the map {(annDot ? "yes" : "NO")}; the shared waypoint {(Way() ? "yes" : "NO")}");
                _net.SendEnvelope(NetGame.Everyone, "heartstest", all ? "sawall" : "sawsome");
            }
            // the one account
            yield return Until(() => told.Contains("money "), 60);
            double sum = 0; { var m = System.Text.RegularExpressions.Regex.Match(told, @"money ([0-9.]+)"); if (m.Success) sum = double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture); }
            yield return Until(() => System.Math.Abs(Wallet.Mine - sum) < 0.001, 20);
            Say(sum > 0 && System.Math.Abs(Wallet.Mine - sum) < 0.001 && Hearts.Mine != null && Hearts.Mine.Money, $"the money is shared and her bank shows the one account ({Food.Money(Wallet.Mine)})");
            _net.SendEnvelope(NetGame.Everyone, "heartstest", "sawmoney");
            // she ends it
            yield return Until(() => told.Contains("end"), 60);
            yield return Try("marriage", new JObject { ["action"] = "end", ["person"] = "", ["words"] = "a test" }, 30);
            yield return Until(() => Hearts.Mine == null, 20);
            Say(Hearts.Mine == null && System.Math.Abs(Wallet.Mine - sum / 2) < 0.011, $"marriage end: \"{said}\"; her half is her own again ({Food.Money(Wallet.Mine)})");
            // she asks in her turn
            yield return Until(() => told.Contains("ask"), 60);
            yield return Until(() => Hearts.Close(Name, ann) >= Hearts.CloseEnough, 10);
            heard = "";
            yield return Try("marriage", new JObject { ["action"] = "ask", ["person"] = ann, ["words"] = "Will you marry me?" }, 40);
            Say(said.StartsWith("you asked"), $"marriage ask: \"{said}\"");
            yield return Until(() => heard.Contains("refused"), 40);
            Say(heard.Contains("refused") && Hearts.Mine == null, "and is told no");
            _net.SendEnvelope(NetGame.Everyone, "heartstest", "refused");
            Debug.Log("[HeartsNet] companion finished: " + (bad == 0 ? "everything right" : bad + " wrong"));
        }
    }
}
