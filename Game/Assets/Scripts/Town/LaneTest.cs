using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Together.Build;
using Together.Cooking;
using Together.Net;
using Together.Player;
using Together.World;
using UnityEngine;

namespace Together.Town
{
    /// <summary>-tg-lanetest: what stands along the lanes of the villages. On the ground and in nobody's way, no wire through a roof or low over a lane, and what sells something sells it.</summary>
    public class LaneTest : MonoBehaviour
    {
        int _bad; void Say(bool ok, string what) { if (!ok) _bad++; Debug.Log("[LaneTest] " + (ok ? "ok: " : "WRONG: ") + what); }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] static void AheadOfBegin() => Together.GameScene.WhenIn(Begin);
        static void Begin() { if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-lanetest") >= 0) new GameObject("Lane test").AddComponent<LaneTest>(); }

        /// <summary>Each village's ground as it stands in the game (its houses' and lanes' level places in it), over its water, every meter: for Art/world/towns/streets.py.
        /// Four whole numbers first (its first x and z in the town's own measures, how many across, how many up), then the heights, row by row.</summary>
        static void Dump(string to)
        {
            System.IO.Directory.CreateDirectory(to);
            foreach (var l in TownLays.All)
            {
                const int More = 60; int x0 = Mathf.FloorToInt(l.X0 - l.at.x) - More, z0 = Mathf.FloorToInt(l.Z0 - l.at.y) - More, w = Mathf.CeilToInt(l.W * TownLay.S) + 2 * More, h = Mathf.CeilToInt(l.H * TownLay.S) + 2 * More;
                using (var f = new System.IO.BinaryWriter(System.IO.File.Create(System.IO.Path.Combine(to, l.name.ToLowerInvariant().Replace(' ', '_') + "_high.bin")))) { f.Write(x0); f.Write(z0); f.Write(w); f.Write(h); for (int j = 0; j < h; j++) for (int i = 0; i < w; i++) f.Write(Ground.Field.At(l.at.x + x0 + i, l.at.y + z0 + j) - l.water); }
            }
        }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false; float t0 = Time.realtimeSinceStartup; while (!Town.Ready || Media.Radio.LocalPlayer() == null || Time.realtimeSinceStartup - t0 < 14) yield return null;
            var me = Media.Radio.LocalPlayer(); NetGame.AutoWalkPaused = true; me.GetComponent<CharacterController>().enabled = true; me.aiDriven = true; Physics.SyncTransforms(); var hit = new Collider[32]; var F = Ground.Field;
            { int di = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-lanedump"); if (di >= 0) { Dump(System.Environment.GetCommandLineArgs()[di + 1]); Debug.Log("[LaneTest] done: written"); yield break; } }
            foreach (var l in TownLays.All)
            {
                var mid = new Vector3(l.at.x, 0, l.at.y); mid.y = F.At(mid.x, mid.z) + 0.4f; Ground.FirmNow(mid); me.Warp(mid); yield return new WaitForSeconds(3); Physics.SyncTransforms();
                var all = FindObjectsByType<TownThing>(FindObjectsSortMode.None).Where(t => t.id.StartsWith("shore_") && t.p.id.StartsWith(l.name + "-t")).ToList(); int inWall = 0, afloat = 0, sunk = 0; var worst = new List<string>();
                foreach (var t in all)
                {
                    if (t.p.afloat || t.p.up > 0.05f) continue; var mf = t.GetComponentsInChildren<MeshFilter>().Where(m => m.sharedMesh != null).ToList(); if (mf.Count == 0) continue; var b = new Bounds(); bool first = true; foreach (var m in mf) { var q = m.sharedMesh.bounds; for (int i = 0; i < 8; i++) { var c = t.transform.InverseTransformPoint(m.transform.TransformPoint(q.center + Vector3.Scale(q.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2 & 1) * 2 - 1)))); if (first) { b = new Bounds(c, Vector3.zero); first = false; } else b.Encapsulate(c); } }
                    float up = -9, down = 9; for (int i = 0; i < 4; i++) { var c = t.transform.TransformPoint(new Vector3(b.center.x + b.extents.x * 0.85f * ((i & 1) * 2 - 1), Mathf.Max(b.min.y, 0), b.center.z + b.extents.z * 0.85f * ((i >> 1) * 2 - 1))); float g = c.y - F.At(c.x, c.z); up = Mathf.Max(up, g); down = Mathf.Min(down, g); }
                    if (up > 0.16f && !t.id.Contains("boat") && !t.id.Contains("sail")) { afloat++; worst.Add($"{t.id} {up:0.00} above the ground at ({t.transform.position.x - l.at.x:0.0}, {t.transform.position.z - l.at.y:0.0})"); } if (down < (t.id.Contains("haycock") ? -0.80f : t.id.Contains("windbreak") || t.id.Contains("churns") ? -0.55f : t.id.Contains("treebench") || t.id.Contains("shore_well") || t.id.Contains("henhouse") || t.id.Contains("hayrack") ? -0.50f : -0.30f) && !t.id.Contains("boat") && !t.id.Contains("sail")) { sunk++; worst.Add($"{t.id} {-down:0.00} in the ground at ({t.transform.position.x - l.at.x:0.0}, {t.transform.position.z - l.at.y:0.0})"); }
                    int n = Physics.OverlapBoxNonAlloc(t.transform.TransformPoint(b.center + Vector3.up * 0.15f), Vector3.Max(b.extents - new Vector3(0.09f, 0.2f, 0.09f), Vector3.one * 0.02f), hit, t.transform.rotation, ~0, QueryTriggerInteraction.Ignore); for (int i = 0; i < n; i++) if (hit[i].GetComponentInParent<TownThing>() == null && !Ground.Is(hit[i]) && hit[i].GetComponentInParent<FirstPersonController>() == null && hit[i].name.StartsWith(l.name.ToLowerInvariant().Replace(' ', '_'))) { inWall++; worst.Add($"{t.id} in {hit[i].name} at ({t.transform.position.x - l.at.x:0.0}, {t.transform.position.z - l.at.y:0.0})"); break; }
                }
                Say(inWall == 0 && afloat == 0 && sunk == 0, $"{l.name}: {all.Count} things along the lanes, {inWall} in a wall, {afloat} above the ground, {sunk} in it{(worst.Count > 0 ? ": " + string.Join("; ", worst.Take(30)) : "")}");
                // the wires: nothing in their way, high enough over a lane for a tall load; the poles in the ground
                int cut = 0, low = 0; string what = ""; foreach (var w in l.wires)
                {
                    Vector3 A(float t) { var q = Vector3.Lerp(w.a, w.b, t) - Vector3.forward * (w.sag * 4 * t * (1 - t)); return new Vector3(l.at.x + q.x, l.water + q.z, l.at.y + q.y); } float len = (w.b - w.a).magnitude, e = Mathf.Min(0.3f, 0.7f / Mathf.Max(len, 0.1f)); int k = Mathf.Max(6, Mathf.CeilToInt(len / 1.5f)); var last = A(e);
                    for (int i = 1; i <= k; i++) { var p = A(Mathf.Lerp(e, 1 - e, i / (float)k)); if (Physics.Linecast(last, p, out var h, ~0, QueryTriggerInteraction.Ignore)) { cut++; if (what.Length < 260) what += $" {h.collider.name} at ({p.x - l.at.x:0}, {p.z - l.at.y:0}, {p.y - F.At(p.x, p.z):0.0} up)"; break; } if (l.LaneOut(p.x, p.z) < -0.4f && p.y - F.At(p.x, p.z) < 3.7f) { low++; if (what.Length < 260) what += $" low at ({p.x - l.at.x:0}, {p.z - l.at.y:0}): {p.y - F.At(p.x, p.z):0.0}"; break; } last = p; }
                }
                float off = l.poles.Length == 0 ? 0 : l.poles.Max(p => Mathf.Abs(F.At(l.at.x + p.at.x, l.at.y + p.at.y) - l.water - p.at.z)); var stays = l.poles.Where(p => (p.hold - p.at).sqrMagnitude > 1).Select(p => Mathf.Abs(F.At(l.at.x + p.hold.x, l.at.y + p.hold.y) - l.water - p.hold.z)).ToList(); float held = stays.DefaultIfEmpty(0).Max(); Say(cut == 0 && low == 0 && off < 0.35f && held < 0.35f, $"{l.name}: {l.poles.Length} poles (at most {off:0.00} off the ground's height), {stays.Count} of them held by a wire to the ground (at most {held:0.00} off), {l.wires.Length} wires, {cut} with something in the way, {low} low over a lane;{what}");
            }
            // what sells something
            foreach (var kind in StreetSeller.Kinds)
            {
                var s = FindObjectsByType<StreetSeller>(FindObjectsSortMode.None).FirstOrDefault(x => x.kind == kind); if (s == null) { Say(false, $"no {kind} stands anywhere"); continue; }
                var b = s.GetComponentsInChildren<Collider>().Select(c => c.bounds).Aggregate((x, y) => { x.Encapsulate(y); return x; }); bool found = false; string word = null; var at = Vector3.zero;
                for (int i = 0; i < 12 && !found; i++) { var d = Quaternion.AngleAxis(i * 30, Vector3.up) * s.transform.forward; var p = s.transform.position + d * (Mathf.Max(0.35f, Vector3.Dot(b.extents, new Vector3(Mathf.Abs(d.x), 0, Mathf.Abs(d.z)))) + 0.65f); p.y = F.At(p.x, p.z) + 0.1f; Ground.FirmNow(p); me.Warp(p); yield return new WaitForSeconds(0.4f); var eye = me.transform.position + Vector3.up * 1.5f; foreach (float y in new[] { 0.5f, 0.35f, 0.75f }) if (Physics.Raycast(eye, (new Vector3(b.center.x, b.min.y + b.size.y * y, b.center.z) - eye).normalized, out var h, 2.2f, ~0, QueryTriggerInteraction.Ignore) && h.collider.GetComponentInParent<IUsable>() is StreetSeller q && q == s) { found = true; at = me.transform.position; break; } }
                word = s.Word(me); Wallet.Earn(NetGame.Instance != null ? NetGame.Instance.playerName : "Player", 20, "a test"); yield return new WaitForSeconds(0.3f); float had = (float)Wallet.Mine; var (w, price, place) = StreetSeller.Next(kind, 0); var before = new HashSet<string>(HouseLayout.All().Where(x => x.present).Select(x => x.key)); s.Use(me); yield return new WaitForSeconds(1.2f);
                var got = HouseLayout.All().Where(x => x.present && !before.Contains(x.key)).ToList(); Say(found && word != null && got.Count == 1 && got[0].id == w.model && Mathf.Abs(had - (float)Wallet.Mine - price) < 0.011f, $"{place} ({kind}): \"{word}\", {(found ? "in reach" : "NOT in reach")}, paid {had - (float)Wallet.Mine:0.00}, got {string.Join(", ", got.Select(g => g.id + $" {(g.pos - me.transform.position).magnitude:0.0} m off"))}");
            }
            Debug.Log($"[LaneTest] done: {_bad} wrong");
        }
    }
}
