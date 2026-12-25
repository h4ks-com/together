using System.Collections.Generic;
using Together.World;
using UnityEngine;

namespace Together.Net
{
    /// <summary>Test (-tg-doorpush): the player goes at an ordinary door every way a person does (walking and running
    /// straight, running in at an angle, already leaning on it, along the wall) and what the door did is logged: did it
    /// open, did they get through, how long it held them up, and was its leaf ever inside their body.</summary>
    public partial class NetGame
    {
        bool _doorPushStarted;

        System.Collections.IEnumerator DoorPushTest()
        {
            yield return new WaitForSeconds(6f);
            var cc = _me.GetComponent<CharacterController>(); float rad = cc.radius;
            AutoWalkPaused = true; cc.enabled = true;
            int wrong = 0; Door.Tell = true;
            // (a test copy runs thousands of frames a second, and a door that is looked at that often never misses anyone:
            // the game as it is played shows 30 to 144 frames a second)
            int fps = 60; { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-tg-doorfps"); if (i >= 0 && i + 1 < a.Length) int.TryParse(a[i + 1], out fps); }
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = fps; yield return new WaitForSeconds(0.5f);
            { var seen = new List<string>(); foreach (var d in Door.All) if (d != null && d.WalkThrough) { Door near = null; foreach (var o in Door.All) if (o != null && o != d && o.WalkThrough && (o.Doorway - d.Doorway).magnitude < (o.Width + d.Width) * 0.5f + 0.25f) near = o; seen.Add($"{d.name} {(d.kind == Door.Kind.Swing ? "swings" : "slides")} {d.Width:0.00} m{(near != null ? " (one of a pair with " + near.name + ")" : "")}"); }
              Debug.Log($"[DoorPush] at {fps} frames a second ({1f / Mathf.Max(1e-4f, Time.smoothDeltaTime):0} measured); doors people walk through here: {string.Join("; ", seen)}"); }
            void Say(bool ok, string line) { if (!ok) wrong++; Debug.Log($"[DoorPush] {(ok ? "ok" : "WRONG")}: {line}"); }

            // every way of coming at it, as (name, degrees off straight, metres a second, metres away to start)
            var ways = new (string name, float off, float speed, float from)[]
            {
                ("walking straight at it", 0f, 1.6f, 1.9f), ("running straight at it", 0f, 8.4f, 2.6f), ("running at it 30 degrees off", 30f, 8.4f, 2.2f),
                ("running at it 45 degrees off", 45f, 8.4f, 2.2f), ("running at it 60 degrees off", 60f, 8.4f, 2.0f), ("running at it 60 degrees off from close by", 60f, 8.4f, 1.1f), ("walking at it 60 degrees off", 60f, 2.4f, 1.6f), ("running at it 72 degrees off", 72f, 8.4f, 1.3f),
            };
            // a door with clear floor on both sides for all of them
            bool Clear(Door d, Vector3 feet, Vector3 from, Vector3 dir, float len)
            {
                if (Physics.CheckCapsule(from + Vector3.up * 0.45f, from + Vector3.up * 1.5f, rad + 0.02f, ~0, QueryTriggerInteraction.Ignore)) return false;
                if (!Physics.Raycast(from + Vector3.up * 0.5f, Vector3.down, 0.8f, ~0, QueryTriggerInteraction.Ignore)) return false;
                foreach (var h in Physics.CapsuleCastAll(from + Vector3.up * 0.45f, from + Vector3.up * 1.5f, rad, dir, len, ~0, QueryTriggerInteraction.Ignore))
                    if (h.collider.GetComponentInParent<Door>() != d) return false;
                return true;
            }
            Vector3 Dir(Vector3 normal, Vector3 along, float off, float side, float turn) => (Quaternion.AngleAxis(off * turn, Vector3.up) * (normal * side)).normalized;
            Door door = null; Vector3 normal = Vector3.zero, feet = Vector3.zero; var home = _me.transform.position;
            void Take(Door d) { door = d; normal = Vector3.Cross(Vector3.up, d.Along); feet = d.Doorway; feet.y -= 1f; }
            // the nearest door with room to come at it this way
            bool Find(float off, float from, out float side0, out float turn0)
            {
                side0 = turn0 = 1; Door got = null; float best = float.MaxValue;
                foreach (var d in Door.All)
                {
                    if (d == null || !d.WalkThrough || d.kind != Door.Kind.Swing || d.Width < 0.6f) continue;
                    Vector3 n = Vector3.Cross(Vector3.up, d.Along), f0 = d.Doorway; f0.y -= 1f;
                    float dist = (d.Doorway - home).sqrMagnitude; if (dist >= best) continue;
                    foreach (float side in new[] { 1f, -1f }) foreach (float turn in new[] { 1f, -1f })
                    { var dir = Dir(n, d.Along, off, side, turn); if (got != d && Clear(d, f0, f0 - dir * from, dir, from - 0.3f)) { got = d; best = dist; side0 = side; turn0 = turn; } }
                }
                if (got != null) Take(got);
                return got != null;
            }
            Debug.Log($"[DoorPush] my body {rad:0.00} m round");

            // where the leaf is now, as a line on the floor from its hinge; how far my middle is from it
            float LeafGap(Vector3 me)
            {
                Vector3 a = door.hinge, b = door.hinge + Quaternion.AngleAxis(door.Swung, Vector3.up) * door.Along * door.Width; a.y = b.y = me.y = 0;
                float t = Mathf.Clamp01(Vector3.Dot(me - a, b - a) / Mathf.Max(1e-4f, (b - a).sqrMagnitude));
                return (me - (a + (b - a) * t)).magnitude;
            }
            System.Collections.IEnumerator Shut()
            {
                _me.Warp(feet + normal * 0.01f + Vector3.up * 30f); cc.enabled = false;      // (out of every door's way while it shuts)
                float t = Time.time; while (Time.time - t < 6f && (door.State != 0 || door.Moving)) yield return null;
                yield return new WaitForSeconds(0.7f); cc.enabled = true;
            }
            // one go at it: from here, this way, this fast, for so long
            float _open = -1, _held = 0, _inside = 0, _across = 0, _crossed = -1, _deep = 0, _most = 0; int _state = 0;
            System.Collections.IEnumerator Go(Vector3 from, Vector3 dir, float speed, float secs, float side)
            {
                _me.Warp(from + Vector3.up * 0.05f); yield return new WaitForSeconds(0.5f);
                _open = -1; _inside = 0; _crossed = -1; _deep = 0; _most = 0; _state = door.State;
                float t0 = Time.time, step = 0, start = Vector3.Dot(_me.transform.position - feet, normal * side);
                while (Time.time - t0 < secs)
                {
                    // (as the last frame left it, which is what was drawn: the leaf goes round a body after everything has moved)
                    if (door.Ajar && Mathf.Abs(_across) < 1.5f && LeafGap(_me.transform.position) < rad - 0.06f) { _inside += Time.deltaTime; _deep = Mathf.Max(_deep, rad - LeafGap(_me.transform.position)); }
                    _most = Mathf.Max(_most, Mathf.Abs(door.Swung));
                    step += Time.deltaTime;
                    if (step > 0f) { cc.Move(dir * speed * step + Vector3.down * 0.02f); step = 0f; }
                    if (_open < 0 && door.State != 0) _open = Time.time - t0;
                    _across = Vector3.Dot(_me.transform.position - feet, normal * side);
                    if (_crossed < 0 && _across > 0.4f) _crossed = Time.time - t0;
                    yield return null;
                }
                float fair = (0.4f - start) / Mathf.Max(0.05f, speed * Vector3.Dot(dir, normal * side));
                _held = _crossed < 0 ? -1 : _crossed - fair;
            }

            foreach (var w in ways)
            {
                bool done = false;
                if (!Find(w.off, w.from, out float side, out float turn)) { Debug.Log($"[DoorPush] no door here has room for: {w.name}"); continue; }
                {
                    {
                        var dir = Dir(normal, door.Along, w.off, side, turn); var from = feet - dir * w.from;
                        yield return Shut();
                        yield return Go(from, dir, w.speed, Mathf.Max(1.2f, (w.from + 1.2f) / (w.speed * Mathf.Cos(w.off * Mathf.Deg2Rad)) + 0.5f), side);
                        Say(_open >= 0 && _crossed >= 0 && _held < 0.12f && _inside < 0.05f,
                            $"{w.name} ({w.speed:0.0} m/s from {w.from:0.0} m, {door.name}): the door {(_open >= 0 ? $"opened after {_open:0.00} s" : "NEVER opened")}; I {(_crossed >= 0 ? $"was through it, held up {Mathf.Max(0, _held):0.00} s" : $"did NOT get through (stopped {-_across:0.00} m before the doorway's middle)")}; its leaf was inside my body for {_inside:0.00} s{(_inside > 0 ? $" ({_deep * 100f:0} cm in at the worst)" : "")}; it swung {_most:0} degrees round");
                        done = true;
                    }
                }
            }
            // into the wall beside it first, then along the wall onto the door
            foreach (var w in new (string name, float off, float speed)[] { ("running into the wall beside it 45 degrees off and sliding onto it", 45f, 8.4f), ("the same 60 degrees off", 60f, 8.4f), ("the same 75 degrees off", 75f, 8.4f), ("walking along the wall onto it, 75 degrees off", 75f, 2.4f) })
            {
                bool done = false;
                foreach (var d in Door.All)
                {
                    if (done || d == null || !d.WalkThrough || d.kind != Door.Kind.Swing || d.Width < 0.6f) continue;
                    Take(d);
                    foreach (float side in new[] { 1f, -1f }) foreach (float turn in new[] { 1f, -1f })
                    {
                        if (done) continue;
                        // (aimed at the wall 35 cm outside the doorway: the body meets the wall, then the door)
                        var dir = Dir(normal, door.Along, w.off, side, turn); var along = dir - normal * side * Vector3.Dot(dir, normal * side); along.Normalize();
                        var aim = feet - along * (door.Width * 0.5f + 0.35f); var from = aim - dir * 1.5f;
                        if (!Clear(door, feet, from, dir, 0.9f)) continue;
                        if (!Physics.Raycast(aim - normal * side * 0.6f + Vector3.up, normal * side, 0.9f, ~0, QueryTriggerInteraction.Ignore)) continue;      // (there is a wall there)
                        yield return Shut();
                        yield return Go(from, dir, w.speed, 1.5f / w.speed + 0.9f, side);
                        Say(_open >= 0 && (w.off > 62f || _crossed >= 0), $"{w.name} ({w.speed:0.0} m/s, {door.name}): the door {(_open >= 0 ? $"opened after {_open:0.00} s" : "NEVER opened")}; I {(_crossed >= 0 ? "was through it" : $"was NOT through (stopped {-_across:0.00} m before the doorway's middle)")}; its leaf was inside my body for {_inside:0.00} s");
                        done = true;
                    }
                }
                if (!done) Debug.Log($"[DoorPush] no door here has a wall and room for: {w.name}");
            }
            Find(0f, 1.9f, out _, out _);

            // already against it: standing there doesn't open it, leaning on it does
            foreach (float side in new[] { 1f, -1f })
            {
                var dir = normal * side; var back = feet - dir * 1.2f;
                if (!Clear(door, feet, back, dir, 0.5f)) continue;
                yield return Shut();
                _me.Warp(back + Vector3.up * 0.05f); yield return new WaitForSeconds(0.4f);
                // (up to it slowly enough that it isn't seen coming)
                float t0 = Time.time, step = 0; while (Time.time - t0 < 8f && Vector3.Dot(feet - _me.transform.position, dir) > rad + 0.12f && door.State == 0) { step += Time.deltaTime; if (step >= 0.016f) { cc.Move(dir * 0.2f * step + Vector3.down * 0.02f); step = 0; } yield return null; }
                yield return new WaitForSeconds(1.2f);
                float gap = Vector3.Dot(feet - _me.transform.position, dir); bool stayed = door.State == 0;
                yield return Go(_me.transform.position, dir, 1.6f, 1.6f, side);
                Say(stayed && _open >= 0 && _crossed >= 0 && _inside < 0.05f, $"standing {gap:0.00} m from its middle, touching it: it {(stayed ? "stays shut" : "OPENED by itself")}; then leaning into it: {(_open >= 0 ? $"it opened after {_open:0.00} s" : "it NEVER opened")} and I {(_crossed >= 0 ? "went through" : $"did NOT get through ({-_across:0.00} m before the doorway's middle)")}; leaf inside my body {_inside:0.00} s");
                // and sideways on: leaning on it at a slant from where I stand
                yield return Shut();
                _me.Warp(back + Vector3.up * 0.05f); yield return new WaitForSeconds(0.4f);
                t0 = Time.time; step = 0; while (Time.time - t0 < 8f && Vector3.Dot(feet - _me.transform.position, dir) > rad + 0.12f && door.State == 0) { step += Time.deltaTime; if (step >= 0.016f) { cc.Move(dir * 0.2f * step + Vector3.down * 0.02f); step = 0; } yield return null; }
                yield return new WaitForSeconds(1.0f);
                var slant = (Quaternion.AngleAxis(70f, Vector3.up) * dir).normalized;
                yield return Go(_me.transform.position, slant, 8.4f, 0.8f, side);
                Say(_open >= 0, $"touching it and running 70 degrees off (almost along it): {(_open >= 0 ? $"it opened after {_open:0.00} s" : "it NEVER opened")}");
                break;
            }

            // locked: it stays shut whatever I do
            yield return Shut();
            door.SetLocked(true);
            { var dir = normal; var from = feet - dir * 1.9f; if (!Clear(door, feet, from, dir, 1.0f)) { dir = -normal; from = feet - dir * 1.9f; }
              yield return Go(from, dir, 8.4f, 1.2f, Vector3.Dot(dir, normal) > 0 ? 1f : -1f);
              Say(door.State == 0 && _across < 0, $"locked, and run into: {(door.State == 0 ? "stays shut" : "OPENED")}; I stopped {-_across:0.00} m before the doorway's middle"); }
            door.SetLocked(false);
            Debug.Log($"[DoorPush] done: {wrong} wrong");
        }
    }
}
