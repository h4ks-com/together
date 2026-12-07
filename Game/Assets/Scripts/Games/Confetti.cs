using System.Collections.Generic;
using Together.Net;
using UnityEngine;

namespace Together.Games
{
    /// <summary>
    /// Confetti in the air: bursts out of the gun, slows almost at once, then flutters down, turning over and drifting
    /// from side to side, and stays where it lands (floors, tables, beds; not on people: it slides off them). Each game
    /// flies its own copy from the same shot, so it falls the same way for everyone.
    /// </summary>
    public static class Confetti
    {
        struct Flake { public Vector3 pos, vel; public int colour, seed; public float age, phase, spin; }
        static readonly List<Flake> _air = new List<Flake>();
        const int MaxAir = 2500;
        static Mesh[] _meshes;
        static readonly List<Vector3>[] _v = new List<Vector3>[8];
        static readonly List<Vector3>[] _n = new List<Vector3>[8];
        static readonly List<int>[] _t = new List<int>[8];

        public static int InAir => _air.Count;

        public static void Burst(Vector3 from, Vector3 dir, float cone, float speed, int count, System.Random rng)
        {
            for (int i = 0; i < count; i++)
            {
                if (_air.Count >= MaxAir) _air.RemoveAt(0);
                float a = (float)rng.NextDouble() * Mathf.PI * 2, r = Mathf.Sqrt((float)rng.NextDouble()) * cone;
                var side = Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.95f ? Vector3.right : Vector3.up).normalized;
                var up = Vector3.Cross(side, dir);
                var d = Quaternion.AngleAxis(r, side * Mathf.Cos(a) + up * Mathf.Sin(a)) * dir;
                _air.Add(new Flake
                {
                    pos = from, vel = d * speed * (0.45f + (float)rng.NextDouble() * 0.55f),
                    colour = rng.Next(PaintGuns.ConfettiColours.Length), seed = rng.Next(),
                    phase = (float)rng.NextDouble() * 6.28f, spin = 4f + (float)rng.NextDouble() * 9f,
                });
            }
        }

        public static void Clear() => _air.Clear();

        public static void Fly(float dt)
        {
            if (_air.Count == 0) { Draw(); return; }
            for (int i = _air.Count - 1; i >= 0; i--)
            {
                var f = _air[i];
                f.age += dt;
                // air: paper slows hard, then falls slowly, swaying
                float drag = 3.2f;
                f.vel += (Physics.gravity * 0.32f - f.vel * drag) * dt;
                var sway = new Vector3(Mathf.Sin(f.age * 2.3f + f.phase), 0, Mathf.Cos(f.age * 1.7f + f.phase * 1.3f)) * 0.35f;
                var step = (f.vel + sway) * dt;
                bool landed = false;
                if (step.sqrMagnitude > 1e-8f && Physics.Raycast(f.pos, step.normalized, out var hit, step.magnitude + 0.004f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (hit.collider.GetComponentInParent<CharacterController>() != null || hit.collider.GetComponentInParent<Together.Net.RemotePlayer>() != null)
                        f.pos += step;      // off people: it slides past
                    else if (hit.normal.y > 0.35f)
                    {
                        Mess.Flake(hit, f.colour, f.seed);
                        landed = true;
                    }
                    else
                    {
                        // a wall: it drops down the face of it
                        f.vel = Vector3.ProjectOnPlane(f.vel, hit.normal) * 0.3f;
                        f.pos = hit.point + hit.normal * 0.01f;
                    }
                }
                else f.pos += step;
                if (landed || f.age > 14f || f.pos.y < -20f) { _air.RemoveAt(i); continue; }
                _air[i] = f;
            }
            Draw();
        }

        static void Draw()
        {
            if (NetGame.Headless) return;
            if (_meshes == null)
            {
                _meshes = new Mesh[8];
                for (int c = 0; c < 8; c++) { _meshes[c] = new Mesh(); _meshes[c].MarkDynamic(); _v[c] = new List<Vector3>(); _n[c] = new List<Vector3>(); _t[c] = new List<int>(); }
            }
            for (int c = 0; c < 8; c++) { _v[c].Clear(); _n[c].Clear(); _t[c].Clear(); }
            float now = Time.time;
            foreach (var f in _air)
            {
                int c = f.colour & 7;
                // tumbling: the flake turns over as it falls
                var rot = Quaternion.Euler(f.phase * 57f + now * f.spin * 20f, f.phase * 90f, now * f.spin * 13f);
                var x = rot * new Vector3(0.007f, 0, 0);
                var y = rot * new Vector3(0, 0, 0.0042f);
                var n = rot * Vector3.up;
                int s = _v[c].Count;
                _v[c].Add(f.pos - x - y); _v[c].Add(f.pos + x - y); _v[c].Add(f.pos + x + y); _v[c].Add(f.pos - x + y);
                for (int k = 0; k < 4; k++) _n[c].Add(n);
                _t[c].Add(s); _t[c].Add(s + 2); _t[c].Add(s + 1); _t[c].Add(s); _t[c].Add(s + 3); _t[c].Add(s + 2);
            }
            for (int c = 0; c < 8; c++)
            {
                var m = _meshes[c];
                m.Clear();
                if (_v[c].Count == 0) continue;
                m.SetVertices(_v[c]); m.SetNormals(_n[c]); m.SetTriangles(_t[c], 0);
                m.RecalculateBounds();
                Graphics.DrawMesh(m, Matrix4x4.identity, Mess.PaintMaterial(100 + c), 0, null, 0, null, false, false);
            }
        }
    }
}
