using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Together.Avatars;
using Together.Build;
using Together.Cooking;
using Together.Net;
using Together.World;
using UnityEngine;

namespace Together.Restaurant
{
    /// <summary>
    /// A customer. Nobody plays them and no language model thinks for them: they come in off the street, wait by the door
    /// if every seat is taken, sit at a free place, read the menu, order, wait (their patience shown over their head),
    /// eat what is put in front of them, pay and go. The host's game walks them and decides; everyone else's is told
    /// where they are and what they are doing.
    /// </summary>
    public class Diner : MonoBehaviour
    {
        public enum Phase { Arriving, Queueing, ToSeat, Reading, Waiting, Eating, Paying, Leaving }

        public int id;
        public string dinerName, look, dish;
        public Phase phase;
        public string seatKey;
        public int seatNumber, tableNumber;
        /// <summary>Seconds of patience left, and how many it started with (for this wait).</summary>
        public float patience, patienceFull;
        public string plateKey;
        public bool stormedOff, sentAway;
        public AvatarBody body;
        /// <summary>One of the street's people, here as a customer: this walks them through the meal, and they are
        /// themselves all the while (their own body, voice and mind; no body is made here).</summary>
        public Build.Npc person;
        public float scale = 1f;
        public int walkStyle;

        // the meal, once served
        public float price, tip, cost, quality;
        public string server, cook;
        public bool poor, paid;

        Vector3 _pos; float _yaw, _speed;
        bool _seated;
        List<Vector3> _route; int _routeAt;
        float _phaseAt, _nextBite, _bodyTry, _stuckAt, _toldAt;
        Vector3 _platePos;
        int _routeTries;
        Vector3 _goal;
        System.Action _arrived;
        readonly Dictionary<string, string> _refused = new Dictionary<string, string>();      // plates sent back, and what was on them
        GameObject _pill, _fill; TextMesh _label;
        Talk.SpeechText _speech;
        Transform _head, _mouth;

        public Vector3 Position => _pos;
        public bool Seated => _seated;
        public float Yaw => _yaw;
        public float Speed => _speed;
        public static int WallCrossings, Steps;

        public const float WalkSpeed = 1.3f;
        static readonly string[] Names =
        {
            "Alex", "Sam", "Jo", "Charlie", "Frankie", "Kit", "Jamie", "Rowan", "Ash", "Sky", "Remi", "Noor", "Ari", "Bo", "Dee", "Indy",
            "Lou", "Max", "Nico", "Pip", "Quinn", "Rae", "Sasha", "Tam", "Wren", "Yuki", "Zia", "Ellis", "Hari", "Jude", "Lee", "Mika",
        };

        public static Diner Make(int id, string look, string name)
        {
            var go = new GameObject($"Diner {id} ({name})");
            var d = go.AddComponent<Diner>();
            d.id = id; d.look = look; d.dinerName = name;
            var rnd = new System.Random(id * 7919 + (look ?? "").GetHashCode());
            d.scale = 0.93f + (float)rnd.NextDouble() * 0.12f;
            d.walkStyle = rnd.Next(4);
            return d;
        }

        public static string NameFor(System.Random rnd, IEnumerable<string> taken)
        {
            var free = Names.Except(taken).ToList();
            return free.Count > 0 ? free[rnd.Next(free.Count)] : Names[rnd.Next(Names.Length)];
        }

        void OnEnable() { Together.World.Door.Walkers.Add(transform); }
        void OnDisable() { Together.World.Door.Walkers.Remove(transform); }

        void OnDestroy()
        {
            if (body != null) Destroy(body.gameObject);
            if (_speech != null) Destroy(_speech.gameObject);
        }

        // ------------------------------------------------------------------ the body, the patience pill, the words

        void Dress()
        {
            if (person != null || string.IsNullOrEmpty(look)) return;
            if (body != null || !Looks.Shown || Time.time < _bodyTry) return;
            _bodyTry = Time.time + 1f;
            body = Looks.BodyFor(look, dinerName);
            if (body == null) { if (Looks.Coming(look)) _bodyTry = 0; return; }
            body.transform.SetParent(transform, false);
            body.transform.localPosition = Vector3.zero; body.transform.localRotation = Quaternion.identity;
            body.transform.localScale = Vector3.one * scale;
            body.walk = walkStyle;
            if (body.Animator != null) _head = body.Animator.GetBoneTransform(HumanBodyBones.Head);
        }

        Vector3 HeadPoint => _head != null ? _head.position : _pos + Vector3.up * (_seated ? 1.15f : 1.55f) * scale;

        public void Say(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            Debug.Log($"[Restaurant] {dinerName}: \"{text}\"");
            if (person != null) { person.SayAtTable(text); return; }
            if (NetGame.Headless || Application.isBatchMode) return;
            var me = Media.Radio.LocalPlayer();
            if (me == null || !Media.Hearing.Heard(HeadPoint, Media.Hearing.Head(me.transform))) return;
            if (_speech == null)
            {
                _mouth = new GameObject("Mouth").transform;
                _mouth.SetParent(transform, false);
                _mouth.position = HeadPoint;
                _speech = Talk.SpeechText.For(_mouth, dinerName, new Talk.SpeechText.Style { letter = new Color(1f, 0.95f, 0.88f), from = Color.white, to = new Color(0.78f, 0.6f, 0.95f) }, false);
            }
            _speech.Say(text, !Media.Hearing.HeardClearly(HeadPoint, Media.Hearing.Head(me.transform)));
        }

        void Feel(string face, float secs) { if (person != null) person.TableFace(face, secs); else if (body != null) body.SetFace(face, secs); }

        static Mesh _pillMesh;
        static Material _pillBack;
        static readonly Dictionary<int, Material> _fills = new Dictionary<int, Material>();

        /// <summary>A rounded bar over their head: how much patience is left, green going amber going red.</summary>
        void Pill(float frac, bool show)
        {
            if (NetGame.Headless || Application.isBatchMode) return;
            if (_pill == null)
            {
                if (_pillMesh == null) _pillMesh = RoundBar(0.34f, 0.07f);
                if (_pillBack == null) _pillBack = Shapes.Glow(new Color(0.16f, 0.12f, 0.2f));
                _pill = new GameObject("Patience");
                _pill.transform.SetParent(transform, false);
                _pill.AddComponent<MeshFilter>().sharedMesh = _pillMesh;
                var r = _pill.AddComponent<MeshRenderer>(); r.sharedMaterial = _pillBack; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _fill = new GameObject("Left");
                _fill.transform.SetParent(_pill.transform, false);
                _fill.AddComponent<MeshFilter>().sharedMesh = RoundBar(0.31f, 0.045f);
                var fr = _fill.AddComponent<MeshRenderer>(); fr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _fill.transform.localPosition = new Vector3(0, 0, -0.004f);
                _label = Supermarket.Words(_pill.transform, "", Vector3.zero, Quaternion.identity, 0.06f, new Color(1f, 0.96f, 0.9f), "Order");
                _label.transform.localPosition = new Vector3(0, 0.085f, 0); _label.transform.localRotation = Quaternion.identity;
            }
            _pill.SetActive(show);
            if (!show) return;
            frac = Mathf.Round(Mathf.Clamp01(frac) * 12f) / 12f;      // (in steps: a colour is a material)
            var col = frac > 0.5f ? Color.Lerp(new Color(1f, 0.78f, 0.3f), new Color(0.45f, 0.85f, 0.5f), (frac - 0.5f) * 2f) : Color.Lerp(new Color(0.95f, 0.35f, 0.35f), new Color(1f, 0.78f, 0.3f), frac * 2f);
            int step = Mathf.RoundToInt(frac * 12f);
            if (!_fills.TryGetValue(step, out var mat)) _fills[step] = mat = Shapes.Glow(col * 0.8f);
            _fill.GetComponent<MeshRenderer>().sharedMaterial = mat;
            _fill.transform.localScale = new Vector3(Mathf.Max(0.12f, frac), 1, 1);
            _fill.transform.localPosition = new Vector3(-0.155f * (1f - Mathf.Max(0.12f, frac)), 0, -0.004f);
            _label.text = phase == Phase.Waiting || phase == Phase.Eating ? Shorter(dish) : phase == Phase.Queueing ? "a table?" : "";
            var cam = Camera.main;
            _pill.transform.position = HeadPoint + Vector3.up * 0.32f;
            if (cam != null) _pill.transform.rotation = Quaternion.LookRotation(_pill.transform.position - cam.transform.position);
        }

        static string Shorter(string s) => s == null ? "" : s.Length > 22 ? s.Substring(0, 21) + "…" : s;

        /// <summary>A flat bar with round ends, in the XY plane, facing -z.</summary>
        static Mesh RoundBar(float w, float h)
        {
            var vs = new List<Vector3>(); var ts = new List<int>();
            float r = h / 2f, half = w / 2f - r;
            vs.Add(Vector3.zero);
            const int n = 12;
            for (int i = 0; i <= n; i++) { float a = -90f + 180f * i / n; vs.Add(new Vector3(half + Mathf.Cos(a * Mathf.Deg2Rad) * r, Mathf.Sin(a * Mathf.Deg2Rad) * r, 0)); }
            for (int i = 0; i <= n; i++) { float a = 90f + 180f * i / n; vs.Add(new Vector3(-half + Mathf.Cos(a * Mathf.Deg2Rad) * r, Mathf.Sin(a * Mathf.Deg2Rad) * r, 0)); }
            int count = vs.Count - 1;
            for (int i = 1; i <= count; i++) { int j = i == count ? 1 : i + 1; ts.Add(0); ts.Add(j); ts.Add(i); ts.Add(0); ts.Add(i); ts.Add(j); }      // (both faces)
            var m = new Mesh(); m.SetVertices(vs); m.SetTriangles(ts, 0); m.RecalculateBounds(); m.RecalculateNormals();
            return m;
        }

        // ------------------------------------------------------------------ the host: walking

        public void Place(Vector3 at, float yaw) { _pos = at; _yaw = yaw; transform.SetPositionAndRotation(_pos, Quaternion.Euler(0, _yaw, 0)); }

        /// <summary>Sets off for a spot by the restaurant's map. False if there is no way there.</summary>
        public bool GoTo(WalkMap map, Vector3 to, System.Action arrived)
        {
            var r = map.Route(_pos, to);
            if (r == null || r.Count == 0) return false;
            _route = r; _routeAt = 0; _goal = to; _arrived = arrived; _routeTries = 0; _stuckAt = Time.time;
            if (_seated) StandUp(null);
            return true;
        }

        public bool Walking => _route != null;
        public void StopWalking() { _route = null; _arrived = null; }

        public void SitAt(Site.Seat s)
        {
            _route = null;
            _seated = true;
            _pos = s.point; _yaw = s.yaw;
        }

        public void StandUp(Site.Seat s)
        {
            if (!_seated) return;
            _seated = false;
            if (s != null) _pos = s.stand;
            else _pos += Quaternion.Euler(0, _yaw, 0) * Vector3.back * 0.5f;
        }

        /// <summary>The host's game moves them along their way (doors opening ahead, as for the shopkeeper).</summary>
        public void Walk(float dt, WalkMap map)
        {
            float speed = 0;
            if (_route != null)
            {
                var target = _route[_routeAt];
                var flat = target - _pos; flat.y = 0;
                if (flat.magnitude < 0.06f)
                {
                    _pos.y = target.y;
                    if (++_routeAt >= _route.Count) { _route = null; var a = _arrived; _arrived = null; a?.Invoke(); }
                }
                else
                {
                    var dir = flat.normalized;
                    bool hold = false, back = false; Door by = null;
                    var net = NetGame.Instance;
                    foreach (var d in Door.All)
                    {
                        if (d == null || d.worksAnother != null || !d.InTheWay(_pos, dir * WalkSpeed)) continue;
                        if (d.State != 0) { if (d.WaitFor(_pos, out bool b)) { hold = true; back |= b; by = d; } continue; }
                        if (d.locked || !d.WalkThrough)
                        {
                            // a locked door: wait a little, then try another way round, then give up the trip
                            hold = true;
                            if (Time.time - _stuckAt > 6f) { _stuckAt = Time.time; Repath(map); }
                            continue;
                        }
                        if (Time.time - d.askedAt > 0.6f && net != null) { net.RequestDoor(d, d.StateWanted(_pos)); d.askedAt = Time.time; }
                        hold = true; by = d;
                    }
                    if (hold && by != null && Time.time - _stuckAt > 5f && Time.time - _toldAt > 10f) { _toldAt = Time.time; Debug.Log($"[Restaurant] {dinerName} has been held up for {Time.time - _stuckAt:0} s at {_pos} by {by.How()}"); }
                    if (hold && back) { var was = _pos; _pos -= dir * (WalkSpeed * 0.6f * dt); speed = WalkSpeed * 0.6f; CheckWall(was, _pos); }      // (a step back, out of the way of a door that opens towards them)
                    if (!hold)
                    {
                        var before = _pos;
                        float step = Mathf.Min(WalkSpeed * dt, flat.magnitude);
                        _pos += dir * step;
                        _pos.y = Mathf.MoveTowards(_pos.y, target.y, WalkSpeed * dt);
                        speed = WalkSpeed;
                        _yaw = Mathf.LerpAngle(_yaw, Quaternion.LookRotation(dir).eulerAngles.y, 1f - Mathf.Exp(-10f * dt));
                        _stuckAt = Time.time;
                        CheckWall(before, _pos);
                    }
                }
            }
            _speed = Mathf.Lerp(_speed, speed, 1f - Mathf.Exp(-12f * dt));
        }

        void Repath(WalkMap map)
        {
            if (_route == null) return;
            if (++_routeTries > 3) { _route = null; var a = _arrived; _arrived = null; a?.Invoke(); return; }
            var r = map.Route(_pos, _goal);
            if (r != null) { _route = r; _routeAt = 0; }
        }

        /// <summary>Counts a step that went through something solid that isn't a door or furniture (a wall): the test reads it.</summary>
        void CheckWall(Vector3 a, Vector3 b)
        {
            Steps++;
            var up = Vector3.up * 0.9f;
            if (!Physics.Linecast(a + up, b + up, out var hit, ~0, QueryTriggerInteraction.Ignore)) return;
            var c = hit.collider;
            if (c == null || c is CharacterController || c.GetComponentInParent<Door>() != null || c.GetComponentInParent<Placed>() != null || c.GetComponentInParent<Diner>() != null
                || c.GetComponentInParent<AvatarBody>() != null || c.GetComponentInParent<Net.RemotePlayer>() != null || c.GetComponentInParent<Player.FirstPersonController>() != null) return;
            WallCrossings++;
            if (WallCrossings <= 5) Debug.LogWarning($"[Restaurant] {dinerName} stepped through {c.name} ({c.transform.parent?.name}) at {b}");
        }

        // ------------------------------------------------------------------ every frame, everyone

        public void Show(float dt, bool host)
        {
            Dress();
            transform.SetPositionAndRotation(_pos, Quaternion.Euler(0, _yaw, 0));
            if (body != null)
            {
                body.seated = _seated;
                body.speed = _seated ? 0 : _speed;
                body.walk = walkStyle;
            }
            if (_mouth != null) _mouth.position = HeadPoint;
            bool showPill = phase == Phase.Queueing || phase == Phase.Waiting;
            Pill(patienceFull > 0 ? patience / patienceFull : 1f, showPill);
        }

        // ------------------------------------------------------------------ guests: told where they are

        Vector3 _tPos; float _tYaw, _tSpeed; bool _tHave;

        public void Heard(Vector3 pos, float yaw, float speed, bool seated)
        {
            _tPos = pos; _tYaw = yaw; _tSpeed = speed; _seated = seated;
            if (!_tHave) { _tHave = true; _pos = pos; _yaw = yaw; }
        }

        public void Follow(float dt)
        {
            if (!_tHave) return;
            _pos = (_tPos - _pos).sqrMagnitude > 9f || _seated ? _tPos : Vector3.Lerp(_pos, _tPos, 1f - Mathf.Exp(-10f * dt));
            _yaw = Mathf.LerpAngle(_yaw, _tYaw, 1f - Mathf.Exp(-10f * dt));
            _speed = Mathf.Lerp(_speed, _tSpeed, 1f - Mathf.Exp(-12f * dt));
        }

        public string At()
        {
            var c = CultureInfo.InvariantCulture;
            return string.Join(",", id.ToString(c), _pos.x.ToString("0.00", c), _pos.y.ToString("0.00", c), _pos.z.ToString("0.00", c), _yaw.ToString("0", c), _speed.ToString("0.0", c), _seated ? "1" : "0");
        }

        // ------------------------------------------------------------------ the host: plates sent back

        public bool Refused(string key, string what) => _refused.TryGetValue(key, out var w) && w == what;
        public void Refuse(string key, string what) { _refused[key] = what; }

        public float PhaseTime => Time.time - _phaseAt;
        public void SetPhase(Phase p) { phase = p; _phaseAt = Time.time; }
        public bool BiteDue(float every) { if (Time.time < _nextBite) return false; _nextBite = Time.time + every; return true; }
        public Vector3 PlateWas { get => _platePos; set => _platePos = value; }
        public void FaceAngry() => Feel("angry", 4f);
        public void FaceHappy() => Feel("happy", 3f);
        public void FaceSad() => Feel("sad", 3f);
    }
}
