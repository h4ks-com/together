using System.Collections.Generic;
using Together.Animals;
using Together.Avatars;
using Together.Build;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;

namespace Together.World
{
    /// <summary>
    /// Where the lawns at home and along the home street lie open: the house there can be rebuilt, gardens laid and things stood out while one
    /// plays, so it is not taken from any plan but felt for, from a little over head height down, a spot every quarter of a meter. Where the first
    /// thing below is the lawn itself, grass may stand; under paving, a doorstep, a bed, a bench, a floor it may not. First what has newly come
    /// near, then all of it over and over, near by about every other second. What changes, changes slowly: the grass grows or goes down over a
    /// second. Grass.cs has one of these; GrassBlade.hlsl reads its picture.
    /// </summary>
    sealed class GrassLawn
    {
        const float S = 0.25f, Up = 2.2f, Down = 2.9f, Margin = 1.5f, Grows = 0.9f; const int N = 512, H = 240, Q = 8, Most = 1536, Inner = 128, Strips = 24, MostMoving = 8192;
        /// <summary>How many spots a frame are looked at again, near by and further off; and while somebody builds.</summary>
        const int Again = 176, Wide = 144, WideBuilding = 560;
        readonly byte[] _want = new byte[N * N], _is = new byte[N * N]; readonly bool[] _moves = new bool[N * N]; readonly int[] _moving = new int[MostMoving], _cells = new int[Most * 2]; readonly RectInt[] _strips = new RectInt[Strips]; readonly Dictionary<Collider, byte> _known = new Dictionary<Collider, byte>();
        readonly Texture2D _map; NativeArray<RaycastCommand> _rays; NativeArray<RaycastHit> _hits; JobHandle _job; bool _out, _has, _changed, _filled, _wasFresh;
        int _ci, _cj, _many, _nStrips, _done, _n, _inner, _outer; float _shown, _carry, _forget, _paint; readonly List<MeshRenderer> _own = new List<MeshRenderer>(); Vector4 _home, _at;
        static readonly int MapId = Shader.PropertyToID("_GrLawn"), AtId = Shader.PropertyToID("_GrLawnAt"), HomeId = Shader.PropertyToID("_GrHome");

        public GrassLawn()
        {
            _map = new Texture2D(N, N, TextureFormat.R8, false, true) { name = "grass: open lawn", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear }; _map.SetPixelData(_is, 0); _map.Apply(false);
            _rays = new NativeArray<RaycastCommand>(Most, Allocator.Persistent); _hits = new NativeArray<RaycastHit>(Most, Allocator.Persistent); Tell();
        }
        public void Drop() { if (_out) { _job.Complete(); _out = false; } _rays.Dispose(); _hits.Dispose(); _at = _home = Vector4.zero; Tell(); Object.Destroy(_map); }
        void Tell() { Shader.SetGlobalTexture(MapId, _map); Shader.SetGlobalVector(AtId, _at); Shader.SetGlobalVector(HomeId, _home); }
        public void On(ComputeShader c, int k) { c.SetTexture(k, MapId, _map); c.SetVector(AtId, _at); c.SetVector(HomeId, _home); }

        static int Slot(int i, int j) => (j & (N - 1)) * N + (i & (N - 1));
        bool Ours(float x, float z) => x > _home.x - Margin && x < _home.z + Margin && z > _home.y - Margin && z < _home.w + Margin;

        /// <summary>Is there open lawn at home there? (only near the eye; false wherever it isn't known)</summary>
        public bool Open(float x, float z)
        {
            if (!_filled || !Ours(x, z)) return false; int i = Mathf.RoundToInt(x / S), j = Mathf.RoundToInt(z / S); return Mathf.Abs(i - _ci) < H - Q * 4 && Mathf.Abs(j - _cj) < H - Q * 4 && _is[Slot(i, j)] > 230;
        }

        /// <summary>Is there any of it within so many meters?</summary>
        public bool Near(Vector3 eye, float r) => _at.w > 0 && Mathf.Max(Mathf.Max(_home.x - eye.x, eye.x - _home.z), Mathf.Max(_home.y - eye.z, eye.z - _home.w)) < r;

        /// <summary>Sends the feelers out; Hear, later in the same frame, takes in what they found. plan: the street's own land, as TownGround has it.</summary>
        public void Feel(Vector3 eye, Vector4 plan, bool rest, float dt)
        {
            var home = new Vector4(-plan.z, -plan.w, -plan.x, -plan.y); if (home != _home) { _home = home; _has = false; }
            float off = Mathf.Max(Mathf.Max(home.x - eye.x, eye.x - home.z), Mathf.Max(home.y - eye.z, eye.z - home.w)); bool near = !rest && off < H * S && home.z - home.x > 1 && Ground.Field != null;
            if (!near) { _shown = Mathf.MoveTowards(_shown, 0, dt / 1.2f); if (_shown <= 0) _has = _filled = false; Place(); return; }
            Paint(); int i = Mathf.RoundToInt(eye.x / S / Q) * Q, j = Mathf.RoundToInt(eye.z / S / Q) * Q;
            if (_has && (i != _ci || j != _cj)) { int di = i - _ci, dj = j - _cj; if (Mathf.Abs(di) > H / 3 || Mathf.Abs(dj) > H / 3 || _nStrips > Strips - 2) _has = false; else { if (di != 0) Add(di > 0 ? _ci + H : i - H, j - H, Mathf.Abs(di), 2 * H); if (dj != 0) Add(i - H, dj > 0 ? _cj + H : j - H, 2 * H, Mathf.Abs(dj)); _ci = i; _cj = j; } }
            if (!_has) { _has = true; _filled = false; _shown = 0; _ci = i; _cj = j; _nStrips = 0; _done = 0; Still(); Add(i - H, j - H, 2 * H, 2 * H); }
            _shown = Mathf.MoveTowards(_shown, _filled ? 1 : 0, dt / 1.5f); Place(); _n = 0; _wasFresh = _nStrips > 0;
            if (_wasFresh) { for (int look = 0; look < Most * 6 && _n < Most && _nStrips > 0; look++) { ref var r = ref _strips[0]; Ray(r.x + _done % r.width, r.y + _done / r.width, true); if (++_done >= r.width * r.height) { _done = 0; _nStrips--; for (int q = 0; q < _nStrips; q++) _strips[q] = _strips[q + 1]; } } }
            else
            {
                // (in no order one could see)
                for (int q = 0; q < Again; q++) { int k = (int)((long)_inner * 5407 % (Inner * Inner)); if (++_inner >= Inner * Inner) _inner = 0; Ray(_ci - Inner / 2 + k % Inner, _cj - Inner / 2 + k / Inner, false); }
                for (int q = BuildMode.Active ? WideBuilding : Wide; q > 0; q--) { int k = (int)((long)_outer * 7919 % (4 * H * H)); if (++_outer >= 4 * H * H) _outer = 0; Ray(_ci - H + k % (2 * H), _cj - H + k / (2 * H), false); }
            }
            if (_n == 0) return; _job = RaycastCommand.ScheduleBatch(_rays.GetSubArray(0, _n), _hits.GetSubArray(0, _n), 32, 1); JobHandle.ScheduleBatchedJobs(); _out = true;
        }
        void Add(int i, int j, int w, int h) => _strips[_nStrips++] = new RectInt(i, j, w, h);
        void Place() { var at = new Vector4(_ci * S, _cj * S, (H - Q) * S, _has ? Mathf.SmoothStep(0, 1, _shown) : 0); _at = at; Shader.SetGlobalVector(AtId, at); Shader.SetGlobalVector(HomeId, _home); }
        void Ray(int i, int j, bool fresh)
        {
            float x = i * S, z = j * S; if (!Ours(x, z)) { if (fresh) Now(Slot(i, j), 0); return; }
            _rays[_n] = new RaycastCommand(new Vector3(x, Ground.Field.At(x, z) + Up, z), Vector3.down, new QueryParameters(Physics.DefaultRaycastLayers, false, QueryTriggerInteraction.Ignore, false), Down); _cells[_n * 2] = i; _cells[_n * 2 + 1] = j; _n++;
        }

        public void Hear(float dt)
        {
            if (_out)
            {
                _out = false; _job.Complete(); if (Time.unscaledTime > _forget || _known.Count > 4000) { _forget = Time.unscaledTime + 60; _known.Clear(); }
                for (int q = 0; q < _n; q++)
                {
                    int k = Slot(_cells[q * 2], _cells[q * 2 + 1]); byte what = What(_hits[q].collider); if (_wasFresh) { Now(k, what == 1 ? (byte)255 : (byte)0); continue; } if (what == 2) continue;
                    byte to = what == 1 ? (byte)255 : (byte)0; if (_want[k] == to || !_moves[k] && _many >= MostMoving) continue; _want[k] = to; if (!_moves[k]) { _moves[k] = true; _moving[_many++] = k; }
                }
            }
            if (_has && _nStrips == 0) _filled = true;
            if (_many > 0)
            {
                _carry += 255 * dt / Grows; int d = Mathf.Min((int)_carry, 60); _carry = Mathf.Min(_carry - d, 1); if (d > 0) { for (int q = 0; q < _many; q++) { int k = _moving[q], v = _is[k], to = _want[k]; v = v < to ? Mathf.Min(v + d, to) : Mathf.Max(v - d, to); _is[k] = (byte)v; if (v == to) { _moves[k] = false; _moving[q--] = _moving[--_many]; } } _changed = true; }
            }
            if (_changed && _filled) { _changed = false; _map.SetPixelData(_is, 0); _map.Apply(false); }
        }
        // (a spot that has just come near, too far off yet to be seen: at once)
        void Now(int k, byte v) { _want[k] = v; if (_moves[k] || _is[k] == v) return; _is[k] = v; _changed = true; }
        void Still() { for (int q = 0; q < _many; q++) { int k = _moving[q]; _moves[k] = false; _is[k] = _want[k]; } _many = 0; _changed = true; }

        /// <summary>0: something lies or stands there, 1: open lawn, 2: only somebody passing.</summary>
        byte What(Collider c)
        {
            if (c is null) return 0; if (_known.TryGetValue(c, out byte k)) return k; if (c == null) return 0;
            k = Ground.Is(c) || c.name.StartsWith("Garden_Lawn", System.StringComparison.Ordinal) ? (byte)1 : c is CharacterController || c.GetComponentInParent<CharacterController>() != null || c.GetComponentInParent<AvatarBody>() != null || c.GetComponentInParent<Creature>() != null || c.GetComponentInParent<Npc>() != null ? (byte)2 : (byte)0; _known[c] = k; return k;
        }

        /// <summary>The first house's own lawn came with the house and was painted like its walls: it gets the ground's own paint, the very one of the street's lawns beside it, so that there is one green under the blades and beyond them.</summary>
        void Paint()
        {
            if (Time.unscaledTime < _paint) return; _paint = Time.unscaledTime + 5; var grass = StreetBuilder.Grass; if (grass == null) return; bool all_ = _own.Count > 0; for (int q = 0; q < _own.Count; q++) if (_own[q] == null) all_ = false; else if (_own[q].sharedMaterial != grass) _own[q].sharedMaterial = grass; if (all_) return;
            _own.Clear(); var one = GameObject.Find("Garden_Lawn"); if (one == null) return; var all = one.transform.parent;
            if (all == null) { Give(one.transform, grass); return; } for (int q = 0; q < all.childCount; q++) { var t = all.GetChild(q); if (t.name.StartsWith("Garden_Lawn", System.StringComparison.Ordinal)) Give(t, grass); }
        }
        void Give(Transform t, Material grass) { if (t.TryGetComponent<MeshRenderer>(out var r)) { r.sharedMaterial = grass; _own.Add(r); } for (int q = 0; q < t.childCount; q++) Give(t.GetChild(q), grass); }
    }
}
