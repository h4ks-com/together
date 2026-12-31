using System;
using System.Collections.Generic;
using System.Linq;
using Together.Cooking;
using Together.Fly;
using Together.Games;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Build
{
    /// <summary>What each kind of lift is like: its sizes, how fast it goes and how gently it starts and stops, how its
    /// doors work.</summary>
    public class LiftSpec
    {
        public string kind;
        /// <summary>The shaft's walls; the car inside (square), its walls, its height; the doorway.</summary>
        public float wall, inner, carWall, height, doorW, doorH;
        /// <summary>Metres a second at full speed; seconds to reach it (and to stop); seconds for the doors; seconds
        /// they stand open.</summary>
        public float speed, ease, doorTime, dwell;
        /// <summary>A folding gate pulled by hand (the cage) rather than doors that work themselves.</summary>
        public bool gate;
        /// <summary>Doors that part in the middle (rather than both sliding to one side).</summary>
        public bool centre;

        public static LiftSpec Of(string kind)
        {
            switch (kind)
            {
                case "glass": return new LiftSpec { kind = kind, wall = 0.1f, inner = 1.5f, carWall = 0.05f, height = 2.2f, doorW = 0.9f, doorH = 2.05f, speed = 0.9f, ease = 2.0f, doorTime = 1.6f, dwell = 4f, centre = true };
                case "cage": return new LiftSpec { kind = kind, wall = 0.06f, inner = 1.5f, carWall = 0.05f, height = 2.15f, doorW = 0.9f, doorH = 2.05f, speed = 0.45f, ease = 2.4f, doorTime = 0.9f, dwell = 0f, gate = true };
                case "home": return new LiftSpec { kind = kind, wall = 0.05f, inner = 1.0f, carWall = 0.05f, height = 2.05f, doorW = 0.7f, doorH = 2.0f, speed = 0.3f, ease = 1.2f, doorTime = 2.2f, dwell = 6f };
                default: return new LiftSpec { kind = "steel", wall = 0.1f, inner = 1.5f, carWall = 0.05f, height = 2.2f, doorW = 0.9f, doorH = 2.05f, speed = 1.0f, ease = 1.8f, doorTime = 1.4f, dwell = 4f, centre = true };
            }
        }

        /// <summary>How far along a run of D metres the car is t seconds after setting off: it gathers speed smoothly (no
        /// jolt), runs at full speed, and slows the same way to stop level with the floor. A short hop never reaches
        /// full speed.</summary>
        public float Along(float D, float t)
        {
            if (D <= 0.0001f || t <= 0f) return t <= 0f ? 0f : D;
            float v = speed, ta = ease;
            if (D < v * ta) v = D / ta;
            float tc = Mathf.Max(0f, (D - v * ta) / v), T = 2f * ta + tc;
            if (t >= T) return D;
            float Acc(float x) => v / 2f * (x - ta / Mathf.PI * Mathf.Sin(Mathf.PI * x / ta));
            if (t < ta) return Acc(t);
            if (t < ta + tc) return v * ta / 2f + v * (t - ta);
            return D - Acc(T - t);
        }

        /// <summary>Seconds a run of D metres takes.</summary>
        public float Takes(float D)
        {
            if (D <= 0.0001f) return 0f;
            float v = speed, ta = ease;
            if (D < v * ta) v = D / ta;
            return 2f * ta + Mathf.Max(0f, (D - v * ta) / v);
        }
    }

    /// <summary>One doorway's doors (sliding leaves or a folding gate), from shut (0) to open (1).</summary>
    public class LiftDoors
    {
        public readonly List<Transform> leaves = new List<Transform>();
        public readonly List<Vector3> shut = new List<Vector3>();
        public readonly List<Vector3> by = new List<Vector3>();
        /// <summary>Folding leaves (the underground's): each folds back to its post, along its own line.</summary>
        public readonly List<(Transform t, int axis)> folds = new List<(Transform, int)>();
        public LiftGate gate;
        float _f = -1f;

        /// <summary>A leaf that came later: as far open as the rest.</summary>
        public void Fold(Transform t, int axis) { folds.Add((t, axis)); float f = Mathf.Max(0, _f); _f = -1; Set(f); }

        public void Set(float f)
        {
            if (Mathf.Abs(f - _f) < 0.0001f) return;
            _f = f;
            float e = f * f * (3f - 2f * f);
            for (int i = 0; i < leaves.Count; i++) if (leaves[i] != null) leaves[i].localPosition = shut[i] + by[i] * e;
            foreach (var (t, axis) in folds) if (t != null) { var s = t.localScale; s[axis] = Mathf.Lerp(1f, 0.2f, e); t.localScale = s; }
            if (gate != null) gate.Set(e);
        }
    }

    /// <summary>A folding iron gate (the old cage lift's): flat upright bars joined by a lattice of crossed straps, that
    /// concertinas to one side when pulled open, with a brass handle on its leading bar. Pulled by hand (Use).</summary>
    public class LiftGate : MonoBehaviour, IUsable, IWorded
    {
        [NonSerialized] public LiftCar car;
        [NonSerialized] public bool onCar;
        [NonSerialized] public int stop = -1;

        const int Tiers = 4;
        float _w, _h, _x0;
        Transform[] _bars;
        Transform[,] _links;
        Transform _handle;
        BoxCollider _col;
        static Mesh _cube;

        static Mesh Cube()
        {
            if (_cube != null) return _cube;
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _cube = g.GetComponent<MeshFilter>().sharedMesh;
            Destroy(g);
            return _cube;
        }

        Transform Piece(string name, Material m, Vector3 scale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = Cube();
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            go.transform.localScale = scale;
            return go.transform;
        }

        public void Build(float w, float h, Material iron, Material brass)
        {
            _w = w; _h = h; _x0 = -w / 2f + 0.012f;
            int n = Mathf.Max(6, Mathf.RoundToInt(w / 0.11f)) + 1;
            _bars = new Transform[n];
            for (int i = 0; i < n; i++)
            {
                // a flat strap on edge, with a little cap top and bottom where it runs in its track
                _bars[i] = Piece("Lift_gate_bar", iron, new Vector3(0.016f, h - 0.04f, 0.022f));
            }
            _links = new Transform[n - 1, Tiers * 2];
            for (int i = 0; i < n - 1; i++)
                for (int k = 0; k < Tiers * 2; k++)
                    _links[i, k] = Piece("Lift_gate_strap", iron, new Vector3(0.1f, 0.012f, 0.004f));
            // the tracks it runs in, along the top and the floor
            var top = Piece("Lift_gate_track", iron, new Vector3(w, 0.035f, 0.04f));
            top.localPosition = new Vector3(0, h - 0.0175f, 0);
            var foot = Piece("Lift_gate_sill", iron, new Vector3(w, 0.012f, 0.03f));
            foot.localPosition = new Vector3(0, 0.006f, 0);
            // the handle: a brass grip on both faces of the leading bar
            _handle = new GameObject("Lift_gate_handle").transform;
            _handle.SetParent(transform, false);
            foreach (float side in new[] { 1f, -1f })
            {
                var grip = Piece("Lift_gate_grip", brass, new Vector3(0.022f, 0.16f, 0.022f));
                grip.SetParent(_handle, false);
                grip.localPosition = new Vector3(0, 0, side * 0.055f);
                foreach (float end in new[] { 1f, -1f })
                {
                    var arm = Piece("Lift_gate_grip_arm", brass, new Vector3(0.014f, 0.014f, 0.045f));
                    arm.SetParent(_handle, false);
                    arm.localPosition = new Vector3(0, end * 0.065f, side * 0.032f);
                }
            }
            _col = gameObject.AddComponent<BoxCollider>();
            Set(0f);
        }

        /// <summary>0 drawn across the doorway, 1 folded away to the side.</summary>
        public void Set(float f)
        {
            if (_bars == null) return;
            int n = _bars.Length;
            float span = _w - 0.024f, gap = Mathf.Lerp(span / (n - 1), 0.027f, f);
            float y0 = 0.02f, y1 = _h - 0.035f, tier = (y1 - y0) / Tiers;
            for (int i = 0; i < n; i++) _bars[i].localPosition = new Vector3(_x0 + i * gap, _h / 2f, 0);
            for (int i = 0; i < n - 1; i++)
            {
                float xa = _x0 + i * gap, xb = xa + gap;
                for (int k = 0; k < Tiers; k++)
                {
                    float ya = y0 + k * tier, yb = ya + tier;
                    for (int s = 0; s < 2; s++)
                    {
                        var a = new Vector2(xa, s == 0 ? ya : yb);
                        var b = new Vector2(xb, s == 0 ? yb : ya);
                        var d = b - a;
                        var t = _links[i, k * 2 + s];
                        t.localPosition = new Vector3((a.x + b.x) / 2f, (a.y + b.y) / 2f, s == 0 ? 0.0135f : -0.0135f);
                        t.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
                        t.localScale = new Vector3(d.magnitude + 0.01f, 0.012f, 0.004f);
                    }
                }
            }
            float lead = _x0 + (n - 1) * gap;
            _handle.localPosition = new Vector3(lead, 1.05f, 0);
            _col.center = new Vector3((_x0 + lead) / 2f, _h / 2f, 0);
            _col.size = new Vector3(lead - _x0 + 0.03f, _h, 0.06f);
        }

        public void Use(FirstPersonController by) { if (car != null) car.PressGate(this, by); }
        public string Word(FirstPersonController me) => car != null ? car.GateWord(this) : null;
    }

    /// <summary>A push button on a lift: a call button by a landing door, or one on the panel in the car.</summary>
    public class LiftButton : MonoBehaviour, IUsable, IWorded
    {
        public enum Act { Call, Go, Open, Close, Alarm }
        public Act action;
        /// <summary>The storey it calls to or sends the car to (counted from the lowest the lift serves).</summary>
        public int stop;
        /// <summary>The part that lights up.</summary>
        public new Renderer light;
        public TextMesh label;

        LiftCar _car;
        /// <summary>A button that is not part of the lift itself, but in the room before it.</summary>
        public void Of(LiftCar car) => _car = car;
        MaterialPropertyBlock _mpb;
        int _index = -1;
        bool _lit;
        public LiftCar Car => _car != null ? _car : (_car = GetComponentInParent<LiftCar>());

        public void Use(FirstPersonController by) { if (Car != null) Car.Press(this, by); }
        public string Word(FirstPersonController me) => Car != null ? Car.ButtonWord(this) : null;

        /// <summary>Lit (the storey is wanted, the bell has just rung) or not.</summary>
        public void Lit(bool on, Color c)
        {
            if (on == _lit || light == null) return;
            _lit = on;
            if (_mpb == null)
            {
                _mpb = new MaterialPropertyBlock();
                var mats = light.sharedMaterials;
                _index = mats.Length - 1;
                for (int i = 0; i < mats.Length; i++) if (mats[i] != null && mats[i].name.Contains("glow")) _index = i;
            }
            light.GetPropertyBlock(_mpb, _index);
            _mpb.SetColor("_EmissionColor", on ? c.linear * 2.2f : Color.black);
            light.SetPropertyBlock(_mpb, _index);
            if (label != null) label.color = on ? Color.Lerp(c, Color.white, 0.35f) : action == Act.Alarm ? label.color : (Car != null && Car.spec != null && Car.spec.kind == "cage" ? new Color(0.18f, 0.12f, 0.08f) : new Color(0.92f, 0.93f, 0.96f));
        }
    }

    /// <summary>Where the car is and which way it is going: a lit number and arrow, or (the cage) a needle on a dial.</summary>
    public class LiftDisplay : MonoBehaviour
    {
        public TextMesh text;
        public Transform arrow;
        public Transform needle;
        public float sweep = 70f;
        string _shown;
        int _dir = 99;
        float _frac = -1f;

        public void Show(string name, int dir, float frac)
        {
            if (text != null && _shown != name) { text.text = name; _shown = name; }
            if (arrow != null && dir != _dir)
            {
                _dir = dir;
                arrow.gameObject.SetActive(dir != 0);
                arrow.localRotation = Quaternion.Euler(0, 0, dir < 0 ? 180f : 0f);
            }
            if (needle != null && Mathf.Abs(frac - _frac) > 0.0005f)
            {
                _frac = frac;
                needle.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(-sweep, sweep, frac));
            }
        }
    }

    /// <summary>
    /// One lift at work. The host's game (or a lone player's) decides: which storeys are wanted, when the doors open and
    /// shut, when the car sets off and where to; everyone's game is told (NetGame.Lifts) and runs the car the same way
    /// from the room's shared clock, so it is in the same place in every game. The doors never shut on anybody: while
    /// someone (or something) is in the doorway they wait, and if they had begun to shut they open again. The cage's
    /// gate is pulled by hand, and the car won't go while it is open. Whoever and whatever is in the car goes with it.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public class LiftCar : MonoBehaviour
    {
        public static readonly List<LiftCar> All = new List<LiftCar>();
        /// <summary>Where each lift stood when its house was last built (the house is rebuilt when its plan changes).</summary>
        static readonly Dictionary<string, int> _lastAt = new Dictionary<string, int>();
        /// <summary>What the host's game said about lifts not yet built here.</summary>
        public static readonly Dictionary<string, (int at, int to, double off, bool open, bool locked, uint wanted, double alarm)> Pending = new Dictionary<string, (int, int, double, bool, bool, uint, double)>();

        public const byte ActCall = 0, ActGo = 1, ActOpen = 2, ActClose = 3, ActAlarm = 4, ActGate = 5, ActLock = 6;

        public PlanDoc.Lift plan { get; private set; }
        public LiftSpec spec { get; private set; }
        public List<PlanDoc.Storey> served { get; private set; }
        public Transform Car => _car;
        public int Stops => _y.Length;
        string _key;
        /// <summary>The same in every game: the house it is in and its own name in the plan.</summary>
        public string Key => _key ?? (_key = (transform.parent != null ? transform.parent.name : "") + "/" + plan.id);

        Transform _car;
        float[] _y;
        char[] _side;
        LiftDoors[] _hall;
        Dictionary<char, LiftDoors> _carDoors;
        List<LiftButton> _buttons;
        List<LiftDisplay> _displays;
        float _half, _H;

        // ---- as the host's game decided
        public int At { get; private set; }
        public int To { get; private set; } = -1;
        public double Off { get; private set; }
        /// <summary>The doors (or the gate) are wanted open.</summary>
        public bool Open { get; private set; }
        public bool Locked { get; private set; }
        /// <summary>One bit per storey: the car is wanted there.</summary>
        public uint Wanted { get; private set; }
        public double AlarmAt { get; private set; } = -99;

        int _dir = 1;
        float _door;
        double _openedAt, _idleSince = -1;
        bool _started;

        public void Setup(PlanDoc d, PlanDoc.Lift l, LiftSpec spec, List<PlanDoc.Storey> served, Transform car, LiftDoors[] hall, Dictionary<char, LiftDoors> carDoors, List<LiftButton> buttons, List<LiftDisplay> displays)
        {
            plan = l; this.spec = spec; this.served = served;
            _car = car; _hall = hall; _carDoors = carDoors; _buttons = buttons; _displays = displays;
            _y = served.Select(s => s.z).ToArray();
            _side = served.Select(s => l.DoorOn(s.id)).ToArray();
            _half = spec.inner / 2f + spec.carWall;
            _H = spec.height;
            for (int i = 0; i < hall.Length; i++) if (hall[i].gate != null) { hall[i].gate.car = this; hall[i].gate.stop = i; }
            foreach (var kv in carDoors) if (kv.Value.gate != null) { kv.Value.gate.car = this; kv.Value.gate.onCar = true; }
            foreach (var b in buttons) b.Lit(false, Glow);
            All.Add(this);
            SetDoors();
        }

        void OnDestroy()
        {
            All.Remove(this);
            if (plan != null && _y != null) _lastAt[Key] = To >= 0 ? To : At;
        }

        void Start()
        {
            _started = true;
            if (_lastAt.TryGetValue(Key, out int was) && was >= 0 && was < _y.Length) At = was;
            // somebody standing in the shaft (the house was rebuilt around them): the car comes to rest at their floor
            foreach (var p in Players())
            {
                var lp = transform.InverseTransformPoint(p.transform.position) - _car.localPosition;
                if (Mathf.Abs(lp.x) < _half + 0.1f && Mathf.Abs(lp.z) < _half + 0.1f)
                {
                    float y = transform.InverseTransformPoint(p.transform.position).y;
                    int best = 0;
                    for (int i = 1; i < _y.Length; i++) if (Mathf.Abs(_y[i] - y) < Mathf.Abs(_y[best] - y)) best = i;
                    if (Mathf.Abs(_y[best] - y) < 1.6f) At = best;
                }
            }
            if (!Kitchen.Decides && Pending.TryGetValue(Key, out var h)) { Pending.Remove(Key); Heard(h.at, h.to, h.off, h.open, h.locked, h.wanted, h.alarm); }
            var lp0 = _car.localPosition;
            _car.localPosition = new Vector3(lp0.x, CarY(Craft.Now), lp0.z);
            if (Kitchen.Decides) Tell();
            MakeHum();
            LiftMusic.Attach(this);
            Debug.Log($"[Lift] {Key}: {PlanDoc.Lift.ANameOf(spec.kind)},{_y.Length} stories ({string.Join(", ", served.Select(s => s.name))}), standing at the {served[At].name}");
        }

        static uint Bit(int i) => 1u << i;
        public string NameOf(int stop) => stop >= 0 && stop < served.Count ? served[stop].name : "?";
        public Color Glow => spec.kind == "glass" ? new Color(0.62f, 0.85f, 1f) : spec.kind == "cage" ? new Color(1f, 0.74f, 0.38f) : spec.kind == "home" ? new Color(0.5f, 1f, 0.62f) : new Color(1f, 0.6f, 0.26f);

        /// <summary>The car's floor, in the house's own measures, at this moment.</summary>
        public float CarY(double now)
        {
            if (To < 0 || To >= _y.Length) return _y[At];
            float D = Mathf.Abs(_y[To] - _y[At]);
            return _y[At] + Mathf.Sign(_y[To] - _y[At]) * spec.Along(D, (float)(now - Off));
        }

        /// <summary>Is the car on its way (or just about to set off)?</summary>
        public bool Moving => To >= 0;
        public float Speed { get; private set; }

        // ------------------------------------------------------------------ the host's decisions

        void Decide(double now)
        {
            bool changed = false;
            if (To >= 0)
            {
                if (now >= Off + spec.Takes(Mathf.Abs(_y[To] - _y[At])))
                {
                    At = To; To = -1; Wanted &= ~Bit(At); changed = true;
                    if (!spec.gate) { Open = true; _openedAt = now; }
                }
            }
            else
            {
                if (Locked && Wanted != 0) { Wanted = 0; changed = true; }
                if ((Wanted & Bit(At)) != 0)
                {
                    Wanted &= ~Bit(At); changed = true;
                    if (!spec.gate) { Open = true; _openedAt = now; }
                }
                if (!spec.gate)
                {
                    if (Open)
                    {
                        // somebody in the doorway: wait for them, and give them a moment once they're through
                        if (Blocked()) _openedAt = Math.Max(_openedAt, now - spec.dwell + 1.5);
                        else if (now - _openedAt > spec.dwell) { Open = false; changed = true; }
                    }
                    else if (_door > 0.001f && Blocked()) { Open = true; _openedAt = now - spec.dwell + 2.0; changed = true; }      // shutting on someone: open again
                }
                else if (Open && Wanted != 0 && !SomeoneNear(2.5f))
                {
                    // a gate left open with nobody about, while the lift is wanted elsewhere: its spring pulls it to
                    if (_idleSince < 0) _idleSince = now;
                    else if (now - _idleSince > 20) { Open = false; _idleSince = -1; changed = true; }
                }
                else _idleSince = -1;
                if (!Open && _door <= 0.0001f && Wanted != 0)
                {
                    int next = Next();
                    if (next >= 0) { To = next; Off = now + 0.35; changed = true; }
                }
            }
            if (changed) Tell();
        }

        /// <summary>Where to next: the nearest wanted storey the way it was going, else the nearest the other way.</summary>
        int Next()
        {
            for (int pass = 0; pass < 2; pass++)
            {
                if (_dir > 0) { for (int i = At + 1; i < _y.Length; i++) if ((Wanted & Bit(i)) != 0) return i; }
                else for (int i = At - 1; i >= 0; i--) if ((Wanted & Bit(i)) != 0) return i;
                _dir = -_dir;
            }
            return -1;
        }

        /// <summary>Something asked of the lift (a button, the gate, the alarm, a lock), in the game that decides.</summary>
        public void Do(byte act, int arg)
        {
            double now = Craft.Now;
            switch (act)
            {
                case ActCall:
                case ActGo:
                    if (Locked || arg < 0 || arg >= _y.Length) return;
                    if (To < 0 && arg == At) { if (!spec.gate) { Open = true; _openedAt = now; } }
                    else if (To != arg) Wanted |= Bit(arg);
                    break;
                case ActOpen:
                    if (To < 0 && !spec.gate) { Open = true; _openedAt = Math.Max(_openedAt, now - spec.dwell + 2.5); }
                    break;
                case ActClose:
                    if (To < 0 && !spec.gate && Open && !Blocked()) Open = false;
                    break;
                case ActAlarm:
                    AlarmAt = now;
                    break;
                case ActGate:
                    if (To >= 0 || !spec.gate) return;
                    if (Open && Blocked()) return;
                    Open = !Open;
                    if (Open) _openedAt = now;
                    break;
                case ActLock:
                    Locked = !Locked;
                    if (Locked) Wanted = 0;
                    break;
            }
            Tell();
        }

        /// <summary>The host's game tells everyone how the lift stands.</summary>
        void Tell() { var net = NetGame.Instance; if (net != null) net.LiftState(this); }

        /// <summary>How the host's game says it stands (in every other game).</summary>
        public void Heard(int at, int to, double off, bool open, bool locked, uint wanted, double alarmAt)
        {
            if (at < 0 || at >= _y.Length) return;
            if (locked != Locked && _started) Together.UI.Toasts.Say("door", locked ? "The host locked an elevator." : "The host unlocked an elevator.", "lock");
            At = at; To = to >= 0 && to < _y.Length ? to : -1; Off = off; Open = open; Locked = locked; Wanted = wanted; AlarmAt = alarmAt;
        }

        // ------------------------------------------------------------------ people pressing things

        void Request(byte act, int arg)
        {
            var net = NetGame.Instance;
            if (net != null) net.RequestLift(this, act, arg);
            else Do(act, arg);
        }

        static void Say(FirstPersonController by, string line)
        {
            if (by != null && by.aiDriven) { Debug.Log("[Lift] (to the AI) " + line); return; }
            Together.UI.Toasts.Say("door", line, "lift");
        }

        public void Press(LiftButton b, FirstPersonController by)
        {
            Sounds.Play("press", b.transform.position, 0.4f);
            switch (b.action)
            {
                case LiftButton.Act.Call:
                case LiftButton.Act.Go:
                    if (Locked) { Say(by, "The elevator is locked."); return; }
                    if (spec.gate && Open && To < 0 && b.stop != At)
                        Say(by, b.action == LiftButton.Act.Go ? "Pull the gate shut, and off it goes." : $"The elevator's gate is open on the {NameOf(At)}: it can't come until somebody shuts it.");
                    Request(b.action == LiftButton.Act.Call ? ActCall : ActGo, b.stop);
                    break;
                case LiftButton.Act.Open: Request(ActOpen, 0); break;
                case LiftButton.Act.Close: Request(ActClose, 0); break;
                case LiftButton.Act.Alarm: Request(ActAlarm, 0); break;
            }
        }

        public void PressGate(LiftGate g, FirstPersonController by)
        {
            if (g == null) return;
            if (To >= 0) { Say(by, "Not while it's moving."); return; }
            if (!g.onCar && g.stop != At) { Say(by, "The elevator isn't here: press the button to call it."); return; }
            if (Open && LocalInDoorway()) { Say(by, "Somebody's in the gateway."); return; }
            Sounds.Play("gate", g.transform.position + Vector3.up, 0.7f);
            Request(ActGate, 0);
        }

        /// <summary>L on any part of the lift. Only the host's game locks and unlocks.</summary>
        public void AskLock()
        {
            var net = NetGame.Instance;
            if (net != null && net.InRoom && !net.IsHost) { Together.UI.Toasts.Say("door", "Only the host can lock and unlock elevators.", "lock"); return; }
            Do(ActLock, 0);
            Together.UI.Toasts.Say("door", Locked ? "The elevator is locked: it won't answer calls (open still works inside)." : "The elevator is unlocked.", "lock");
        }

        public string ButtonWord(LiftButton b)
        {
            switch (b.action)
            {
                case LiftButton.Act.Call:
                    if (Locked) return "The elevator is locked";
                    if (To == b.stop || (Wanted & Bit(b.stop)) != 0) return "Coming";
                    return To < 0 && At == b.stop ? (spec.gate ? "The elevator is here" : "Open the elevator") : "Call the elevator";
                case LiftButton.Act.Go:
                    if (Locked) return "The elevator is locked";
                    if (To == b.stop || (Wanted & Bit(b.stop)) != 0) return NameOf(b.stop) + ": on its way";
                    return To < 0 && At == b.stop ? NameOf(b.stop) + " (here)" : "Go to the " + NameOf(b.stop);
                case LiftButton.Act.Open: return "Open the doors";
                case LiftButton.Act.Close: return "Close the doors";
                default: return "Ring the alarm bell";
            }
        }

        public string GateWord(LiftGate g)
        {
            if (To >= 0) return "The gate (it's moving)";
            if (!g.onCar && g.stop != At) return "The gate (the elevator isn't here)";
            return Open ? "Pull the gate shut" : "Pull the gate open";
        }

        // ------------------------------------------------------------------ who is where

        static readonly List<FirstPersonController> _fpcs = new List<FirstPersonController>();
        static float _fpcsAt = -99f;
        static List<FirstPersonController> Players()
        {
            if (Time.unscaledTime - _fpcsAt > 2f || _fpcs.Any(p => p == null))
            {
                _fpcsAt = Time.unscaledTime;
                _fpcs.Clear();
                _fpcs.AddRange(FindObjectsByType<FirstPersonController>(FindObjectsSortMode.None));
            }
            return _fpcs;
        }

        /// <summary>The doorway at a storey, as a box: from a little inside the car to a little out on the landing.</summary>
        void Zone(int stop, out Vector3 centre, out Quaternion turn, out Vector3 size)
        {
            float S = plan.S, inner = _half - S / 2f - 0.28f, outer = 0.32f;
            var at = PlanDoc.InFront(plan, _side[stop], (inner + outer) / 2f);
            centre = transform.TransformPoint(PlanDoc.World(at.x, at.y, _y[stop]));
            turn = transform.rotation * Quaternion.Euler(0, HouseBuilder.Yaw(_side[stop]), 0);
            size = new Vector3(spec.doorW + 0.4f, 2.0f, outer - inner);
        }

        bool InZone(Vector3 p, Vector3 centre, Quaternion turn, Vector3 size)
        {
            var v = Quaternion.Inverse(turn) * (p - centre);
            return Mathf.Abs(v.x) < size.x / 2f && Mathf.Abs(v.z) < size.z / 2f && v.y > -0.4f && v.y < size.y;
        }

        /// <summary>Is one of this game's own players in the doorway where the car stands?</summary>
        bool LocalInDoorway()
        {
            Zone(At, out var c, out var q, out var s);
            foreach (var p in Players()) if (p != null && InZone(p.transform.position, c, q, s)) return true;
            return false;
        }

        static readonly Collider[] _hits = new Collider[256];      // (the car's own parts are many: room for them and what is in it)
        /// <summary>Is anyone (or anything) in the doorway where the car stands?</summary>
        bool Blocked()
        {
            Zone(At, out var c, out var q, out var s);
            foreach (var p in Players()) if (p != null && InZone(p.transform.position, c, q, s)) return true;
            var net = NetGame.Instance;
            if (net != null) foreach (var o in net.Others) if (o != null && InZone(o.transform.position, c, q, s)) return true;
            // a thing left in the doorway itself (a box, a bike, a dropped cup): between the car and the landing's face,
            // not furniture standing in front of the lift
            var mid = PlanDoc.InFront(plan, _side[At], (_half - plan.S / 2f) / 2f);
            var door = transform.TransformPoint(PlanDoc.World(mid.x, mid.y, _y[At]));
            int n = Physics.OverlapBoxNonAlloc(door + Vector3.up * 0.6f, new Vector3(spec.doorW / 2f - 0.03f, 0.55f, (plan.S / 2f - _half) / 2f + 0.03f), _hits, q, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var h = _hits[i];
                if (h == null || h.transform.IsChildOf(transform)) continue;
                if (h is CharacterController || (h.attachedRigidbody != null && !h.attachedRigidbody.isKinematic) || h.GetComponentInParent<Placed>() != null)
                {
                    if (Time.unscaledTime > _blockLogAt) { _blockLogAt = Time.unscaledTime + 5f; Debug.Log($"[Lift] {Key}: {h.name} is in the doorway at the {NameOf(At)}"); }
                    return true;
                }
            }
            return false;
        }
        float _blockLogAt;

        bool SomeoneNear(float within)
        {
            Zone(At, out var c, out _, out _);
            foreach (var p in Players()) if (p != null && (p.transform.position - c).sqrMagnitude < within * within) return true;
            var net = NetGame.Instance;
            if (net != null) foreach (var o in net.Others) if (o != null && (o.transform.position - c).sqrMagnitude < within * within) return true;
            return false;
        }

        /// <summary>Is this point in the car (standing in it, or jumping)?</summary>
        public bool InCar(Vector3 world, float below = 0.35f)
        {
            var v = _car.InverseTransformPoint(world);
            return Mathf.Abs(v.x) < _half + 0.04f && Mathf.Abs(v.z) < _half + 0.04f && v.y > -below && v.y < _H + 0.5f;
        }

        // ------------------------------------------------------------------ every game: the car, its doors, its lights

        readonly List<FirstPersonController> _riders = new List<FirstPersonController>();
        readonly List<Placed> _things = new List<Placed>();
        readonly List<Rigidbody> _loose = new List<Rigidbody>();
        bool _run;
        int _runTo = -1;
        double _runOff;
        double _alarmHeard = -99;
        float _askedAt = -99f;

        void Update()
        {
            using var tookHere = Hitches.Took("elevators");
            if (plan == null || _y == null) return;
            double now = Craft.Now;
            float dt = Time.deltaTime;
            if (Kitchen.Decides) Decide(now);

            // a run begins (or is seen for the first time): what stands in the car goes with it
            if (To >= 0 && (!_run || _runTo != To || _runOff != Off)) { _run = true; _runTo = To; _runOff = Off; GatherThings(); }
            bool moved = false;
            float y = CarY(now);
            var lp = _car.localPosition;
            Speed = Mathf.Abs(y - lp.y) / Mathf.Max(dt, 0.0001f);
            if (Mathf.Abs(lp.y - y) > 0.00001f)
            {
                Vector3 before = _car.position;
                _riders.Clear();
                foreach (var p in Players()) if (p != null && InCar(p.transform.position)) _riders.Add(p);
                _car.localPosition = new Vector3(lp.x, y, lp.z);
                Vector3 by = _car.position - before;
                foreach (var p in _riders) p.Carry(by);
                foreach (var t in _things) if (t != null) t.transform.position += by;
                foreach (var r in _loose) if (r != null) { r.position += by; r.transform.position += by; }
                moved = true;
            }
            if (To < 0 && _run)
            {
                // arrived
                _run = false;
                Sounds.Play(spec.gate ? "ding" : "chime", LandingPoint(At) + Vector3.up * 2.3f, spec.gate ? 0.5f : 0.6f, spec.kind == "home" ? 1.25f : 1f);
                if (Kitchen.Decides) foreach (var t in _things)
                        if (t != null && t.key != null) HouseLayout.Apply(new HouseLayout.State { key = t.key, id = t.catalogueId, present = true, pos = t.transform.position, rot = t.transform.rotation }, true);
                _things.Clear(); _loose.Clear();
            }

            // the doors: open while wanted; never shut on this game's own player (the host's word follows)
            float want = To < 0 && Open ? 1f : 0f;
            if (want < _door && LocalInDoorway())
            {
                want = _door;
                if (!Kitchen.Decides && Time.unscaledTime - _askedAt > 0.5f && !spec.gate) { _askedAt = Time.unscaledTime; Request(ActOpen, 0); }
            }
            float was = _door;
            _door = Mathf.MoveTowards(_door, want, dt / spec.doorTime);
            if (_door != was)
            {
                if ((was <= 0f || was >= 1f) && !spec.gate) Sounds.Play("slide", LandingPoint(At) + Vector3.up * 1.1f, 0.35f, spec.kind == "home" ? 0.8f : 1f);
                SetDoors();
                moved = true;
            }
            if (moved) Physics.SyncTransforms();

            // the bell
            if (AlarmAt > _alarmHeard + 0.5 && now - AlarmAt < 2.0) { _alarmHeard = AlarmAt; Sounds.Play("alarm", _car.position + Vector3.up * 1.6f, 1f); }
            Show(now, y);
            Hum();
        }

        /// <summary>Remote people in the car are drawn standing on its floor (what they send comes a moment late).</summary>
        void LateUpdate()
        {
            using var tookHere = Hitches.Took("elevators");
            if (!_run) return;
            var net = NetGame.Instance;
            if (net == null) return;
            foreach (var o in net.Others)
            {
                if (o == null) continue;
                var v = _car.InverseTransformPoint(o.transform.position);
                if (Mathf.Abs(v.x) < _half && Mathf.Abs(v.z) < _half && v.y > -0.7f && v.y < 1.2f)
                {
                    var p = o.transform.position;
                    o.transform.position = new Vector3(p.x, _car.position.y, p.z);
                }
            }
        }

        void GatherThings()
        {
            _things.Clear(); _loose.Clear();
            foreach (var p in Placed.All.Values)
                if (p != null && p.gameObject.activeInHierarchy && InCar(p.transform.position, 0.1f) && !p.transform.IsChildOf(transform)) _things.Add(p);
            var c = _car.TransformPoint(new Vector3(0, _H / 2f, 0));
            int n = Physics.OverlapBoxNonAlloc(c, new Vector3(_half, _H / 2f, _half), _hits, _car.rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var rb = _hits[i] != null ? _hits[i].attachedRigidbody : null;
                if (rb == null || rb.isKinematic || rb.transform.IsChildOf(transform) || _loose.Contains(rb)) continue;
                if (rb.GetComponentInParent<Placed>() is Placed pl && _things.Contains(pl)) continue;
                _loose.Add(rb);
            }
        }

        /// <summary>The middle of the landing doorway at a storey, on the floor.</summary>
        public Vector3 LandingPoint(int stop)
        {
            var at = PlanDoc.InFront(plan, _side[stop], 0);
            return transform.TransformPoint(PlanDoc.World(at.x, at.y, _y[stop]));
        }

        /// <summary>Where to stand to wait at a storey (out on the landing, clear of the doors), and where to stand in the car.</summary>
        public Vector3 WaitPoint(int stop) { var at = PlanDoc.InFront(plan, _side[stop], 0.7f); return transform.TransformPoint(PlanDoc.World(at.x, at.y, _y[stop])); }
        public Vector3 InsidePoint(int stop) { var at = PlanDoc.InFront(plan, _side[stop], -plan.S / 2f - 0.15f); return transform.TransformPoint(PlanDoc.World(at.x, at.y, CarY(Craft.Now))); }
        /// <summary>The storey nearest this height (in the world), or -1 if none is near.</summary>
        public int StopAt(float worldY)
        {
            float y = transform.InverseTransformPoint(new Vector3(0, worldY, 0)).y;
            int best = -1;
            for (int i = 0; i < _y.Length; i++) if (Mathf.Abs(_y[i] - y) < 1.2f && (best < 0 || Mathf.Abs(_y[i] - y) < Mathf.Abs(_y[best] - y))) best = i;
            return best;
        }
        public float DoorOpen => _door;
        public IReadOnlyList<LiftButton> Buttons => _buttons;
        /// <summary>One more button (the underground's come with the rooms they are in).</summary>
        public void Add(LiftButton b) { _buttons.RemoveAll(q => q == null); _buttons.Add(b); b.Lit(false, Glow); }
        public LiftGate HallGate(int stop) => stop >= 0 && stop < _hall.Length ? _hall[stop].gate : null;
        public LiftGate CarGate(int stop) => stop >= 0 && stop < _side.Length && _carDoors.TryGetValue(_side[stop], out var d) ? d.gate : null;
        public bool StandingOpenAt(int stop) => To < 0 && At == stop && _door > 0.97f;

        void SetDoors()
        {
            float e = _door;
            for (int i = 0; i < _hall.Length; i++) _hall[i].Set(To < 0 && i == At ? e : 0f);
            foreach (var kv in _carDoors) kv.Value.Set(kv.Key == _side[At] && To < 0 ? e : 0f);
        }

        void Show(double now, float y)
        {
            // the storey it is at or passing, and which way it is going
            int near = 0;
            for (int i = 1; i < _y.Length; i++) if (Mathf.Abs(_y[i] - y) < Mathf.Abs(_y[near] - y)) near = i;
            int dir = To < 0 ? 0 : _y[To] > _y[At] ? 1 : -1;
            float frac = 0;
            if (_y.Length > 1)
            {
                int k = 0;
                while (k < _y.Length - 2 && y > _y[k + 1]) k++;
                float u = Mathf.InverseLerp(_y[k], _y[k + 1], y);
                frac = (k + u) / (_y.Length - 1);
            }
            string name = HouseBuilder.ShortOf(served[near]);
            foreach (var d in _displays) if (d != null) d.Show(name, dir, frac);
            var glow = Glow;
            bool bell = now - AlarmAt < 3.0;
            foreach (var b in _buttons)
            {
                if (b == null) continue;
                bool lit = b.action == LiftButton.Act.Call || b.action == LiftButton.Act.Go ? (Wanted & Bit(b.stop)) != 0 || To == b.stop
                    : b.action == LiftButton.Act.Alarm ? bell
                    : b.action == LiftButton.Act.Open ? To < 0 && Open && _door < 0.99f
                    : false;
                b.Lit(lit, b.action == LiftButton.Act.Alarm ? new Color(1f, 0.82f, 0.2f) : glow);
            }
        }

        // ------------------------------------------------------------------ the motor

        AudioSource _hum;
        void MakeHum()
        {
            var clip = Sounds.Clip(spec.kind == "cage" ? "hum_old" : "hum");
            if (clip == null) return;
            _hum = new GameObject("Lift_motor").AddComponent<AudioSource>();
            _hum.transform.SetParent(_car, false);
            _hum.transform.localPosition = new Vector3(0, _H + 0.3f, 0);
            _hum.clip = clip; _hum.loop = true; _hum.spatialBlend = 1f;
            _hum.minDistance = 1.5f; _hum.maxDistance = 14f; _hum.rolloffMode = AudioRolloffMode.Linear; _hum.dopplerLevel = 0f;
            _hum.volume = 0f; _hum.playOnAwake = false;
            _humMuffle = _hum.gameObject.AddComponent<Together.Media.Muffle>();
        }
        Together.Media.Muffle _humMuffle;

        void Hum()
        {
            if (_hum == null) return;
            float k = Mathf.Clamp01(Speed / Mathf.Max(0.05f, spec.speed));
            float want = (To >= 0 ? 0.08f + 0.22f * k : 0f) * Together.UI.Settings.Volume * (_humMuffle != null ? _humMuffle.Gain : 1f);
            _hum.volume = Mathf.MoveTowards(_hum.volume, want, Time.deltaTime * 0.6f);
            _hum.pitch = 0.85f + 0.25f * k;
            if (_hum.volume > 0.001f && !_hum.isPlaying) _hum.Play();
            else if (_hum.volume <= 0.001f && _hum.isPlaying) _hum.Stop();
        }
    }
}
