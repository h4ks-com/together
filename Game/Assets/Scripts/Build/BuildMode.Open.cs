using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Together.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Together.Build
{
    /// <summary>Build mode in a home that is no house with a plan: a shell under the sea (World/SeaTown.cs), a house in the clouds (World/SkyTown.cs).
    /// What is between the camera and the room, from a hand's breadth over its floor upward, is neither drawn (Shaders/OpenHome.hlsl) nor felt by the
    /// pointer: one looks into the room and puts things down in it.</summary>
    public partial class BuildMode
    {
        static readonly int IdOpen = Shader.PropertyToID("_TgOpen"), IdOpenTo = Shader.PropertyToID("_TgOpenTo");
        static Vector4 _open, _openTo;

        /// <summary>Far from the house and its storeys: nothing there is hidden for being higher than a storey of the house.</summary>
        bool Elsewhere => Together.Ships.ShipRooms.Building || SeaTown.There && SeaTown.Away(_pivot) < 60f || SkyTown.There && (SkyTown.Middle - _pivot).sqrMagnitude < 160000f;

        /// <summary>On coming in there: the camera turns about the room's floor, and the tools are those for things.</summary>
        void ArriveElsewhere()
        {
            if (Together.Ships.ShipRooms.Open(_me, out var aboard)) { _mode = "things"; _pivot = aboard; _yaw = 180f; _dist = 9f; return; }
            if (!Elsewhere) return; if (_mode != "paint") _mode = "things"; if (_me != null) _pivot = _me.EyePoint;      // (whoever swims has their feet anywhere, in the wall below them too: from the eyes down)
            if (Physics.Raycast(_pivot, Vector3.down, out var floor, 9f, 1, QueryTriggerInteraction.Ignore)) _pivot.y = floor.point.y;
        }

        /// <summary>Page Up and Page Down: a storey of the house; elsewhere a meter.</summary>
        void StoreyKeys(Keyboard kb)
        {
            bool up = kb.pageUpKey.wasPressedThisFrame, down = kb.pageDownKey.wasPressedThisFrame; if (up == down) return; if (Together.Ships.ShipRooms.Building) { _pivot.y = Together.Ships.ShipRooms.Deck(_pivot, up ? 1 : -1); return; } if (Elsewhere) { _pivot.y += up ? 1f : -1f; return; }
            if (up && _storey < _storeys.Count - 1) _storey++; else if (down && _storey > 0) _storey--; else return; _pivot.y = _storeys[_storey].z; Cutaway();
        }

        /// <summary>The camera where it belongs, and the home it looks at open towards it.</summary>
        void Stand()
        {
            var rot = Quaternion.Euler(_pitch, _yaw, 0); _cam.transform.SetPositionAndRotation(_pivot + rot * new Vector3(0, 0, -_dist), rot); OpenUp();
        }
        /// <summary>For a test's picture: the camera where build mode has it.</summary>
        public void TestStand() { if (_active) Stand(); }
        void OpenUp()
        {
            float r = 0; if (_active && Elsewhere)
            {
                var at = _pivot + Vector3.up; var h = Together.Ships.ShipRooms.Building ? null : SeaTown.HomeAt(at); if (Together.Ships.ShipRooms.Building) r = Together.Ships.ShipRooms.Wide; else if (h != null) r = h.size * 0.55f + Vector3.Distance(h.place, at);
                else { int n = SkyTown.HomeAt(_pivot + Vector3.up * 0.1f); if (n > 0) foreach (var q in SkyTown.Homes()) if (q.n == n) { r = q.r * 1.7f + Vector3.Distance(q.at, _pivot); break; } }
            }
            var to = _cam != null ? -_cam.transform.forward : Vector3.up; _open = r > 0 ? new Vector4(_pivot.x, _pivot.y + 1.1f, _pivot.z, r) : Vector4.zero; _openTo = new Vector4(to.x, to.y, to.z, _pivot.y + 0.4f); Shader.SetGlobalVector(IdOpen, _open); Shader.SetGlobalVector(IdOpenTo, _openTo);
        }
        /// <summary>The pointer goes through here: it is what has been opened.</summary>
        static bool Gone(RaycastHit h)
        {
            if (_open.w <= 0 || h.collider.GetComponentInParent<Placed>() != null) return false; var d = h.point - (Vector3)_open; float t = Vector3.Dot(d, (Vector3)_openTo); return t > 0 && h.point.y > _openTo.w && d.sqrMagnitude - t * t < _open.w * _open.w;
        }
        /// <summary>All that lies under the pointer, the nearest first. The physics tells of each thing only where the ray meets it first; of a shell whose near wall has been
        /// opened that is the wall, so it is asked again from there on: its floor behind it counts.</summary>
        static IEnumerable<RaycastHit> Along(Ray ray)
        {
            var all = Physics.RaycastAll(ray, 200f, ~0, QueryTriggerInteraction.Ignore).ToList(); if (_open.w > 0) foreach (var first in all.ToArray())
            {
                var h = first; float d = h.distance; for (int i = 0; i < 24 && Gone(h); i++) { d += 0.003f; if (d >= 200f || !h.collider.Raycast(new Ray(ray.GetPoint(d), ray.direction), out h, 200f - d)) break; d += h.distance; h.distance = d; if (!Gone(h)) all.Add(h); }
            }
            return all.OrderBy(h => h.distance);
        }
        /// <summary>The floor of a shell is a bowl: what stands in it may sink into it with its feet, not with more.</summary>
        static bool OnlyFeet(Collider c, Bounds b)
        {
            if (_open.w <= 0 || c.GetComponentInParent<Placed>() != null) return false; float feet = Mathf.Min(0.35f, b.size.y * 0.4f); var half = b.extents * 0.9f; half.y = (b.size.y - feet) * 0.5f * 0.95f;
            foreach (var x in Physics.OverlapBox(b.center + Vector3.up * (feet * 0.5f), half, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)) if (x == c) return false; return true;
        }

        static IEnumerable<(Vector3 at, float turn)> Tries(Vector3 spot, float round)
        {
            for (float r = 0; r <= round; r += 0.3f) for (int a = 0; a < (r <= 0 ? 1 : 12); a++) for (int t = 0; t < (round <= 0 ? 1 : 4); t++) yield return (spot + Quaternion.Euler(0, a * 30, 0) * new Vector3(0, 0, r), t * 45f);
        }

        /// <summary>For the test: a thing from the catalog, put down where the pointer would be over this spot, or as near by as it goes, turned this way or that, as somebody would who tries.
        /// What was in the way (null: nothing), and the thing.</summary>
        public IEnumerator TestPlace(string id, Vector3 spot, Action<string, Placed> said, float round = 0, Func<Bounds, bool> good = null)
        {
            if (!_active) Enter(); Stand(); yield return null; float t0 = Time.realtimeSinceStartup; while (_carrying == null && Time.realtimeSinceStartup - t0 < 20) { StartPlacing(id); yield return null; }
            if (_carrying == null) { said("nothing came of " + id, null); yield break; }
            Stand(); var from = _cam.transform.position; string no = null; bool fits = false; foreach (var (at, turn) in Tries(spot, round))
            {
                _turn = turn; var on = at; if (round > 0) { if (!Physics.Raycast(at + Vector3.up * 1.2f, Vector3.down, out var under, 3f, 1, QueryTriggerInteraction.Ignore)) continue; on = under.point; } Carry(new Ray(from, on - from));
                if (!_valid) no = _blocker ?? "nothing under the pointer"; else if (good != null && !good(_carrying.Bounds)) no = "the pointer meets something outside"; else { fits = true; break; }
            }
            if (!fits) { CancelCarry(); said(no ?? "no floor", null); yield break; }
            string key = _carrying.key; SetDown(); CancelCarry(); _turn = 0; yield return null; Placed.All.TryGetValue(key, out var p); said(p == null ? "it isn't there afterwards" : null, p);
        }
    }
}
