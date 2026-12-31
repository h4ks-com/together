using System.Collections.Generic;
using System.Threading.Tasks;
using Together.Avatars;
using Together.Build;
using Together.Net;
using UnityEngine;

namespace Together.Media
{
    /// <summary>
    /// Footsteps. Sits on a body and sounds a step each time one of its feet comes down, on whatever is under it: boards
    /// creak a little, carpet and rugs hush, tiles click, grass rustles, gravel crunches, snow creaks, sand and water give. Each
    /// surface has several steps of its own (never the same one twice running), louder for a run, softer for oneself.
    /// Walls dampen them as they do any other sound. Nothing plays in a game with no window.
    /// </summary>
    public class Footsteps : MonoBehaviour
    {
        public enum Under { Wood, Carpet, Stone, Tile, Grass, Gravel, Sand, Metal, Water, Snow }
        const int Variants = 6, Rate = 44100;

        AvatarBody _body;
        Transform _left, _right;
        readonly float[] _ahead = new float[2], _going = new float[2], _steppedAt = { -9f, -9f };
        int _last = -1;
        float _seen;

        /// <summary>For tests: every step as it would sound, whether or not it can be heard here.</summary>
        public static System.Action<string, Under, Vector3> Stepped;

        public static void On(AvatarBody body)
        {
            if (body == null || body.Animator == null || !body.Animator.isHuman || body.GetComponent<Footsteps>() != null) return;
            if (!NetGame.Headless && !Application.isBatchMode) Ahead();
            var f = body.gameObject.AddComponent<Footsteps>();
            f._body = body;
            f._left = body.Animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            f._right = body.Animator.GetBoneTransform(HumanBodyBones.RightFoot);
            if (f._left == null || f._right == null) Destroy(f);
        }

        void LateUpdate()
        {
            using var tookHere = Hitches.Took("sounds");
            if (_body == null || Time.deltaTime <= 0f) return;
            bool walking = _body.speed > 0.45f && !_body.seated && !_body.Flopped && !_body.swimming && _body.ClimbNow < 0.3f;
            for (int i = 0; i < 2; i++)
            {
                var foot = i == 0 ? _left : _right;
                // a foot comes down where it has swung furthest forward and starts going back under the body
                float ahead = Vector3.Dot(foot.position - transform.position, transform.forward);
                float going = Mathf.Lerp(_going[i], (ahead - _ahead[i]) / Time.deltaTime, 1f - Mathf.Exp(-40f * Time.deltaTime));
                bool down = walking && _seen > 0.25f && _going[i] > 0.15f && going <= 0.15f && ahead > 0.02f;
                _ahead[i] = ahead; _going[i] = going;
                float gap = _body.speed > 3f ? 0.2f : 0.3f;
                if (!down || Time.time - _steppedAt[i] < gap || Time.time - _steppedAt[1 - i] < 0.12f) continue;
                _steppedAt[i] = Time.time;
                Step(foot.position, Mathf.InverseLerp(0.5f, 4.5f, _body.speed));
            }
            _seen = walking ? _seen + Time.deltaTime : 0f;
        }

        /// <summary>A foot set down on a rung, there: wood under a shoe, softly.</summary>
        public static void Rung(AvatarBody body, Vector3 at)
        {
            if (NetGame.Headless || Application.isBatchMode || !body.TryGetComponent<Footsteps>(out var f)) return;
            bool mine = NetGame.Instance != null && NetGame.Instance.MyBody == body; Play(Under.Wood, at, mine ? 0.17f : 0.3f, 0.1f, ref f._last);
        }

        static readonly bool Testing = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tg-steptest") >= 0;

        void Step(Vector3 foot, float haste)
        {
            if (!Find(foot, out var under, out var at)) return;      // (in the air)
            if (Testing) Debug.Log($"[Step] {Time.time:0.00} {under} at {at.x:0.0},{at.y:0.0},{at.z:0.0} going {_body.speed:0.0} m/s");
            Stepped?.Invoke(name, under, at);
            if (NetGame.Headless || Application.isBatchMode) return;
            bool mine = NetGame.Instance != null && NetGame.Instance.MyBody == _body;
            Play(under, at, Mathf.Lerp(0.34f, 0.75f, haste) * (mine ? 0.55f : 1f), haste, ref _last);
            if (Big > 1.5f) Games.Sounds.Play("thud", at, Mathf.Clamp01(0.25f + 0.12f * Mathf.Log(Big, 2f)), Mathf.Lerp(0.8f, 0.38f, Mathf.Log(Big, 2f) / 6f));      // (a giant's tread)
        }

        // ------------------------------------------------------------------ what is underfoot

        static readonly RaycastHit[] Hits = new RaycastHit[12];

        float Big => Mathf.Max(1f, transform.lossyScale.x);
        bool Find(Vector3 foot, out Under under, out Vector3 at)
        {
            under = Under.Wood; at = foot;
            if (Wet != null && Wet(foot)) { under = Under.Water; return true; }
            int n = Physics.RaycastNonAlloc(foot + Vector3.up * (0.25f * Big), Vector3.down, Hits, 0.75f * Big, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue; RaycastHit hit = default;
            for (int i = 0; i < n; i++)
            {
                if (Hits[i].distance >= best || Hits[i].normal.y < 0.5f) continue;
                var t = Hits[i].transform;
                if (t == transform || t.IsChildOf(transform) || (transform.parent != null && t.IsChildOf(transform.parent)) || t.GetComponentInParent<CharacterController>() != null) continue;
                best = Hits[i].distance; hit = Hits[i];
            }
            if (best == float.MaxValue) return false;
            at = hit.point;
            var placed = hit.collider.GetComponentInParent<Placed>();
            if (placed != null)
            {
                string id = (placed.catalogueId ?? "") + " " + (placed.label ?? "");
                if (id.IndexOf("rug", System.StringComparison.OrdinalIgnoreCase) >= 0 || id.IndexOf("mat", System.StringComparison.OrdinalIgnoreCase) >= 0 && id.IndexOf("_mat", System.StringComparison.OrdinalIgnoreCase) >= 0) { under = Under.Carpet; return true; }
            }
            var m = MaterialAt(hit);
            under = m != null ? KindOf(m) : Under.Wood;
            return true;
        }

        /// <summary>Is this point in shallow water (the sea's edge, a pool's steps)? Set by whatever has water.</summary>
        public static System.Func<Vector3, bool> Wet;

        public static Material MaterialAt(RaycastHit hit)
        {
            if (Together.World.Ground.Is(hit.collider)) return Together.World.Ground.MaterialAt(hit.point);      // (the ground: grass, sand or paving, by what covers it there)
            var r = hit.collider.GetComponent<Renderer>();
            if (r == null) r = hit.collider.GetComponentInChildren<Renderer>();
            if (r == null && hit.collider.transform.parent != null) r = hit.collider.transform.parent.GetComponent<Renderer>();
            if (r == null) return null;
            var mats = r.sharedMaterials;
            if (mats.Length == 0) return null;
            if (mats.Length > 1 && hit.collider is MeshCollider mc && mc.sharedMesh != null && hit.triangleIndex >= 0)
            {
                int first = hit.triangleIndex * 3, sub = 0;
                for (int s = 0; s < mc.sharedMesh.subMeshCount; s++) { var d = mc.sharedMesh.GetSubMesh(s); if (first >= d.indexStart && first < d.indexStart + d.indexCount) { sub = s; break; } }
                return mats[Mathf.Min(sub, mats.Length - 1)];
            }
            return mats[0];
        }

        static readonly Dictionary<Material, Under> Known = new Dictionary<Material, Under>();
        static readonly (string word, Under kind)[] Words =
        {
            ("carpet", Under.Carpet), ("rug", Under.Carpet), ("fabric", Under.Carpet), ("cloth", Under.Carpet), ("felt", Under.Carpet),
            ("grass", Under.Grass), ("lawn", Under.Grass), ("hedge", Under.Grass), ("leaf", Under.Grass), ("moss", Under.Grass), ("hill", Under.Grass), ("soil", Under.Grass), ("earth", Under.Grass),
            ("floor_tiles", Under.Tile), ("hex", Under.Tile), ("penny", Under.Tile), ("checker", Under.Tile), ("marble", Under.Tile), ("terrazzo", Under.Tile), ("mosaic", Under.Tile), ("tile", Under.Tile), ("ceramic", Under.Tile), ("boards", Under.Wood), ("herringbone", Under.Wood), ("chevron", Under.Wood), ("basket", Under.Wood),
            ("flag", Under.Stone), ("stone", Under.Stone), ("pav", Under.Stone), ("tarmac", Under.Stone), ("road", Under.Stone), ("kerb", Under.Stone), ("walk", Under.Stone), ("concrete", Under.Stone), ("brick", Under.Stone), ("plaster", Under.Stone), ("gutter", Under.Stone), ("asphalt", Under.Stone), ("cobble", Under.Stone),
            ("snow", Under.Snow), ("gravel", Under.Gravel), ("pebble", Under.Gravel), ("sand", Under.Sand), ("water", Under.Water),
            ("metal", Under.Metal), ("steel", Under.Metal), ("iron", Under.Metal), ("grate", Under.Metal),
        };

        public static Under KindOf(Material m)
        {
            if (Known.TryGetValue(m, out var k)) return k;
            string n = m.name.ToLowerInvariant();
            k = Under.Wood;
            foreach (var (word, kind) in Words) if (n.Contains(word)) { k = kind; break; }
            return Known[m] = k;
        }

        // ------------------------------------------------------------------ the sounds

        static readonly Dictionary<Under, AudioClip[]> Clips = new Dictionary<Under, AudioClip[]>();
        static readonly List<(AudioSource s, AudioLowPassFilter dull)> Pool = new List<(AudioSource, AudioLowPassFilter)>();
        static int _next;

        /// <summary>One step's sound at a place (also a landing: haste 1).</summary>
        public static void Play(Under under, Vector3 at, float volume, float haste, ref int last)
        {
            float loud = UI.Settings.Footsteps;
            if (loud <= 0.001f || NetGame.Headless || Application.isBatchMode) return;
            if (!Clips.TryGetValue(under, out var clips))
                Clips[under] = clips = new AudioClip[Variants];
            int pick = Random.Range(0, Variants);
            if (pick == last) pick = (pick + 1) % Variants;
            last = pick; if (clips[pick] == null) clips[pick] = Make(under, pick);
            if (Pool.Count < 20)
            {
                var go = new GameObject("Footstep");
                DontDestroyOnLoad(go);
                var a = go.AddComponent<AudioSource>();
                a.spatialBlend = 1f; a.minDistance = 1f; a.maxDistance = 16f; a.rolloffMode = AudioRolloffMode.Linear; a.dopplerLevel = 0; a.playOnAwake = false;
                Pool.Add((a, go.AddComponent<AudioLowPassFilter>()));
                _next = Pool.Count - 1;
            }
            else _next = (_next + 1) % Pool.Count;
            var src = Pool[_next].s;
            src.transform.position = at + Vector3.up * 0.05f;
            src.Stop();
            src.clip = clips[pick];
            src.pitch = Random.Range(0.93f, 1.07f) * Mathf.Lerp(1f, 1.06f, haste);
            // (the walls in the way are counted by the sound and the words alike)
            var ears = FindEars();
            int between = ears != null ? Hearing.Walls(ears.position, at + Vector3.up * 0.2f, null) : 0;
            float walls = Hearing.WallGain(between);
            Pool[_next].dull.enabled = between > 0;
            Pool[_next].dull.cutoffFrequency = between == 1 ? 450f : 220f;
            src.volume = Mathf.Clamp01(volume * Random.Range(0.85f, 1.1f) * loud * walls);
            src.Play();
        }

        static Transform _ears;
        static Transform FindEars()
        {
            if (_ears != null && _ears.gameObject.activeInHierarchy) return _ears;
            var l = FindFirstObjectByType<AudioListener>();
            return _ears = l != null ? l.transform : null;
        }

        /// <summary>A step on one kind of floor: the heel, then the rest of the foot a moment later, each a knock of the
        /// floor's own notes with the scuff of the sole over it.</summary>
        static AudioClip Make(Under under, int variant)
        {
            float[] d; if (_worked != null && _worked.IsCompleted && !_worked.IsFaulted) d = _worked.Result[(int)under][variant]; else d = Sound(under, variant);
            var clip = AudioClip.Create("step " + under + variant, d.Length, 1, Rate, false); clip.SetData(d, 0); return clip;
        }
        static Task<float[][][]> _worked;
        /// <summary>Every step there is, worked out on another thread before the first foot comes down.</summary>
        static void Ahead() { if (_worked == null) _worked = Task.Run(() => { var o = new float[System.Enum.GetValues(typeof(Under)).Length][][]; for (int u = 0; u < o.Length; u++) { o[u] = new float[Variants][]; for (int i = 0; i < Variants; i++) o[u][i] = Sound((Under)u, i); } return o; }); }
        static float[] Sound(Under under, int variant)
        {
            var rng = new System.Random(((int)under + 1) * 7919 + variant * 104729);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            // knock: how hard the floor rings; notes: what it rings at; ring: how fast that dies; scuff: the sole; low and
            // high: between which the scuff sits; grains: little crunches; length
            float knock = 0.5f, ring = 60f, scuff = 0.25f, low = 200f, high = 2500f, length = 0.22f, toe = 0.07f, grains = 0f;
            float[] notes = { 120f, 240f };
            switch (under)
            {
                case Under.Wood: notes = new[] { 92f, 171f, 318f, 540f }; knock = 0.75f; ring = 42f; scuff = 0.16f; low = 150f; high = 1900f; break;
                case Under.Carpet: notes = new[] { 70f, 115f }; knock = 0.4f; ring = 60f; scuff = 0.16f; low = 120f; high = 750f; break;
                case Under.Stone: notes = new[] { 145f, 410f, 980f }; knock = 0.42f; ring = 95f; scuff = 0.34f; low = 500f; high = 4200f; break;
                case Under.Tile: notes = new[] { 190f, 720f, 1650f, 2600f }; knock = 0.5f; ring = 88f; scuff = 0.22f; low = 900f; high = 6000f; break;
                case Under.Grass: notes = new[] { 75f }; knock = 0.3f; ring = 70f; scuff = 0.42f; low = 900f; high = 5200f; length = 0.28f; toe = 0.09f; grains = 0.25f; break;
                case Under.Gravel: notes = new[] { 110f }; knock = 0.25f; ring = 80f; scuff = 0.3f; low = 900f; high = 6500f; length = 0.3f; toe = 0.1f; grains = 1f; break;
                case Under.Sand: notes = new[] { 62f }; knock = 0.28f; ring = 55f; scuff = 0.4f; low = 350f; high = 2600f; length = 0.3f; toe = 0.1f; grains = 0.12f; break;
                case Under.Snow: notes = new[] { 58f, 88f }; knock = 0.24f; ring = 48f; scuff = 0.46f; low = 420f; high = 2100f; length = 0.36f; toe = 0.13f; grains = 0.6f; break;
                case Under.Metal: notes = new[] { 210f, 530f, 890f, 1430f }; knock = 0.6f; ring = 20f; scuff = 0.12f; low = 700f; high = 5000f; length = 0.35f; break;
                case Under.Water: notes = new[] { 95f, 160f }; knock = 0.25f; ring = 35f; scuff = 0.6f; low = 350f; high = 3800f; length = 0.42f; toe = 0.12f; grains = 0.2f; break;
            }
            int n = (int)(Rate * length);
            var d = new float[n];
            toe *= R(0.85f, 1.2f);
            float toeLoud = R(0.45f, 0.75f);
            var tune = new float[notes.Length]; var phase = new float[notes.Length]; var share = new float[notes.Length];
            for (int i = 0; i < notes.Length; i++) { tune[i] = notes[i] * R(0.93f, 1.08f); phase[i] = R(0f, 0.6f); share[i] = R(0.6f, 1f) / (1f + i * 0.75f); }
            float aLow = 1f - Mathf.Exp(-2f * Mathf.PI * low / Rate), aHigh = 1f - Mathf.Exp(-2f * Mathf.PI * high / Rate);
            float h = 0, h2 = 0, l = 0, crunch = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, v = 0;
                for (int part = 0; part < 2; part++)
                {
                    float at = part == 0 ? 0f : toe, u = t - at;
                    if (u < 0) continue;
                    float amp = part == 0 ? 1f : toeLoud, hit = 0;
                    for (int k = 0; k < notes.Length; k++) hit += Mathf.Sin(2f * Mathf.PI * tune[k] * (part == 0 ? 1f : 1.12f) * u + phase[k]) * share[k] * Mathf.Exp(-u * ring * (1f + k * 0.45f));
                    v += hit * knock * amp * Mathf.Min(1f, u * 900f);
                }
                // the sole: noise between low and high, swelling between heel and toe
                float white = (float)(rng.NextDouble() * 2 - 1);
                h += (white - h) * aHigh; h2 += (h - h2) * aHigh; l += (h2 - l) * aLow;
                float brush = h2 - l, swell = Mathf.Exp(-t * 26f) + 0.8f * Mathf.Exp(-Mathf.Pow((t - toe) / (length * 0.16f), 2f));
                if (grains > 0f && rng.NextDouble() < grains * 420f / Rate) crunch = R(0.5f, 1.4f);
                crunch *= Mathf.Exp(-1f / (Rate * 0.0035f));
                v += brush * scuff * swell * (2.2f + crunch * 5f);
                float end = Mathf.Clamp01((length - t) / (length * 0.25f));
                d[i] = v * end;
            }
            float peak = 1e-4f; foreach (var x in d) peak = Mathf.Max(peak, Mathf.Abs(x));
            float level = under == Under.Carpet ? 0.4f : under == Under.Grass || under == Under.Sand || under == Under.Snow ? 0.5f : under == Under.Wood ? 0.8f : 0.7f;
            for (int i = 0; i < n; i++) d[i] *= level / peak;
            return d;
        }
    }
}
