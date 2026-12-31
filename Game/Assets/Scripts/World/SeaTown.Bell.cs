using LiteNetLib.Utils;
using Together.Fly;
using Together.Player;
using UnityEngine;

namespace Together.World
{
    /// <summary>The Bell: a moon jelly as big as a house. It goes up at dusk and comes down at dawn, by the same clock for everybody, and the air
    /// under it is dry: who has no fins rides down in it, standing up.</summary>
    public sealed partial class SeaTown
    {
        /// <summary>When it starts up and is there, when it starts down and is there (minutes of the hour a day lasts).</summary>
        public const float UpFrom = 37.2f, UpAt = 39.8f, DownFrom = 53.8f, DownAt = 56.4f;
        /// <summary>The middle of its floor now, and how it is turned.</summary>
        public static Vector3 BellNow { get; private set; } public static Quaternion BellTurn { get; private set; } = Quaternion.identity;
        /// <summary>How far up it is (0 down in the town, 1 under the surface).</summary>
        public static float BellHigh(float minute) { float m = Mathf.Repeat(minute, 60f); return m < UpFrom || m > DownAt ? 0 : m < UpAt ? Ease(UpFrom, UpAt, m) : m < DownFrom ? 1 : 1 - Ease(DownFrom, DownAt, m); }
        /// <summary>In the dry air under it.</summary>
        public static bool InBell(Vector3 p) { if (!There || _bell == null) return false; var q = p - BellNow; if (q.y < -0.42f || q.y > 10.4f) return false; float r2 = q.x * q.x + q.z * q.z; return r2 < 11.6f * 11.6f && r2 / 169f + q.y * q.y / 110f < 1f; }

        static SeaBell _bell; public static SeaBell Bell => _bell; float _boardNext;
        void BellStart() { BellStep(); var g = new GameObject("The Bell"); g.transform.SetParent(transform, false); g.transform.position = BellNow; _bell = g.AddComponent<SeaBell>(); Wear.CapHook.Hang(_bell.transform);
            // (what it is made of has its light in its own paint; whoever stands in it, and the caps, are lit by these)
            if (Draws) foreach (var (high, color, power, far) in new[] { (5.6f, new Color(1f, 0.80f, 0.90f), 15f, 19f), (2.1f, new Color(0.80f, 0.94f, 1f), 3.4f, 12f) }) { var l = new GameObject("its light").AddComponent<Light>(); l.transform.SetParent(_bell.transform, false); l.transform.localPosition = Vector3.up * high; l.type = LightType.Point; l.color = color; l.intensity = power; l.range = far; l.shadows = LightShadows.None; }
        }
        void BellStep()
        {
            float t = Time.time; var was = BellNow; BellNow = Vector3.Lerp(BellDown, BellUp, BellHigh(DayCycle.Minute)) + new Vector3(0, Mathf.Sin(t * 0.42f) * 0.10f, 0); BellTurn = Quaternion.Euler(0, 20f + Mathf.Sin(t * 0.021f) * 14f, 0); if (_bell == null) return; _bell.transform.SetPositionAndRotation(BellNow, BellTurn); if (Time.deltaTime > 0) _bell.Velocity = Vector3.Lerp(_bell.Velocity, (BellNow - was) / Time.deltaTime, 1 - Mathf.Exp(-6f * Time.deltaTime));
            Shader.SetGlobalVector("_SeaBell", new Vector4(BellNow.x, BellNow.y + 5.4f, BellNow.z, 1)); Shader.SetGlobalVector("_SeaBellLight", new Vector4(26f, 7.4f, 15.5f, 0) * (0.92f + 0.08f * Mathf.Sin(t * 0.62f)));
            // whoever comes up inside it, from under its rim, stands on its floor
            var me = Media.Radio.LocalPlayer(); if (me != null) _bell.Told(me); if (me == null || me.Aboard != null || me.Seated || me.SlippingOut || Time.time < _boardNext) return; if (InBell(me.transform.position + Vector3.up * (me.eyeHeight - 0.25f))) { _boardNext = Time.time + 1f; me.Board(_bell, -1); }
        }
        // (a string of lamp jellies hangs from its rim down to where the ways to the market begin: it shows the way down, and the way back up)
        static Vector3? _foot;
        /// <summary>Where that string ends: the beginning of a way of the current nearest to where the Bell stands by day.</summary>
        public static Vector3 StringFoot { get { if (_foot == null) { var best = BellDown + Vector3.down * 5f; float near = float.MaxValue; foreach (var w in _told["ways"]) { var l = (Newtonsoft.Json.Linq.JArray)w["line"]; foreach (var q in new[] { l[0], l[l.Count - 1] }) { var p = At + V(q); float d = (p - BellDown).sqrMagnitude; if (d < near) { near = d; best = p; } } } _foot = best + Vector3.up * 0.8f; } return _foot.Value; } }
        /// <summary>Where it begins, at the Bell's rim.</summary>
        public static Vector3 StringTop { get { var d = StringFoot - BellNow; d.y = 0; return BellNow + (d.sqrMagnitude > 1 ? d.normalized : Vector3.forward) * 12.9f + Vector3.down * 1.6f; } }

        /// <summary>Not at once back in for whoever has just stepped out.</summary>
        public static void LeftBell() { if (_one != null) _one._boardNext = Time.time + 2.5f; }
    }

    /// <summary>The Bell as something one stands in while it moves (the clock moves it, nobody steers).</summary>
    public sealed class SeaBell : Craft
    {
        void Awake()
        {
            Register("sea-bell"); label = "Bell"; floor = 0.09f; deck = new Rect(-7.4f, -7.4f, 14.8f, 14.8f); var b = gameObject.AddComponent<Rigidbody>(); b.isKinematic = true; b.useGravity = false; b.interpolation = RigidbodyInterpolation.None;
            var m = new Mesh { name = "the Bell's floor" }; const int n = 20; var v = new Vector3[n * 2]; for (int i = 0; i < n; i++) { float a = i * Mathf.PI * 2 / n; v[i] = new Vector3(Mathf.Cos(a) * 8.2f, 0.08f, Mathf.Sin(a) * 8.2f); v[n + i] = new Vector3(Mathf.Cos(a) * 7.4f, -0.16f, Mathf.Sin(a) * 7.4f); } var t = new System.Collections.Generic.List<int>(); for (int i = 1; i < n - 1; i++) { t.AddRange(new[] { 0, i + 1, i, n, n + i, n + i + 1 }); } for (int i = 0; i < n; i++) { int j = (i + 1) % n; t.AddRange(new[] { i, j, n + i, j, n + j, n + i }); } m.vertices = v; m.triangles = t.ToArray(); var c = gameObject.AddComponent<MeshCollider>(); c.convex = true; c.sharedMesh = m;
        }
        public override Vector3 Walkable(Vector3 p, bool me) { p = base.Walkable(p, me); var q = new Vector2(p.x, p.z); float r = q.magnitude; if (r < 1.3f) q = (r > 0.01f ? q / r : Vector2.up) * 1.3f; else if (r > 7.4f) q *= 7.4f / r; return new Vector3(q.x, floor, q.y); }
        public override bool Leapable => false;
        public override string NotIn() => null; public override string Wait() => null; public override string NotOff() => null;
        /// <summary>The way out of it, in its own space, from where somebody stands: over the edge of its floor the way they look, down under its rim, out into open water. (Round the pillar in the
        /// middle; and where rock or a shell is in the way outside, a little further round.)</summary>
        public Vector3[] WayOut(Vector3 local, float yaw)
        {
            var at = new Vector3(local.x, 0, local.z); var look = Quaternion.Euler(0, yaw - transform.eulerAngles.y, 0) * Vector3.forward; float b = Vector3.Dot(at, look), edge = -b + Mathf.Sqrt(Mathf.Max(0, b * b - at.sqrMagnitude + 8.6f * 8.6f)); var ahead = (at + look * edge).normalized; Vector3[] way = null;
            for (int k = 0; k < 24; k++)
            {
                var d = Quaternion.Euler(0, (k + 1) / 2 * (k % 2 == 0 ? 15f : -15f), 0) * ahead; Vector3 over = d * 8.6f, under = d * 10.7f + Vector3.down * 2.7f, outside = d * 13.7f + Vector3.down * 3.0f; var l = new System.Collections.Generic.List<Vector3> { new Vector3(at.x, floor, at.z) };
                var line = over - at; float s = Mathf.Clamp01(-Vector3.Dot(at, line) / Mathf.Max(0.01f, line.sqrMagnitude)); var near = at + line * s; if (near.magnitude < 2.2f && s > 0.02f) l.Add((near.sqrMagnitude > 0.01f ? near.normalized : new Vector3(d.z, 0, -d.x)) * 2.3f + Vector3.up * floor); l.Add(over + Vector3.up * floor); l.Add(under); l.Add(outside); way ??= l.ToArray();
                Vector3 a = ToWorld(under) + Vector3.up * 1.2f, z = ToWorld(outside) + Vector3.up * 1.2f; if (!Physics.CheckSphere(a, 0.45f, 1, QueryTriggerInteraction.Ignore) && !Physics.CheckSphere(z, 0.45f, 1, QueryTriggerInteraction.Ignore) && !Physics.SphereCast(a, 0.4f, (z - a).normalized, out _, (z - a).magnitude + 0.8f, 1, QueryTriggerInteraction.Ignore)) return l.ToArray();
            }
            return way;
        }
        public override Vector3? Off(Vector3 local, float yaw) { var w = WayOut(local, yaw); return ToWorld(w[w.Length - 1]); }
        public override string Help(bool helm) => null;      // (it says it on a card that stays: Told)

        string _said; int _saidFor;
        /// <summary>What the card says to somebody who stands in it, for as long as they do: how to breathe out there, how to get out, where the town is.</summary>
        public void Told(FirstPersonController me)
        {
            if (me.aiDriven && !me.scripted || me.Aboard != this) { _said = null; return; } if (Time.frameCount % 15 != 0 && _said != null) return; string K(string a) => Controls.Name(a);
            float m = Mathf.Repeat(DayCycle.Minute, 60f); int deep = Mathf.RoundToInt((SeaTown.StringTop.y - SeaTown.StringFoot.y) / 5f) * 5; string moves = m > SeaTown.UpFrom && m < SeaTown.UpAt ? "It's dusk: the Bell is on its way up. " : m > SeaTown.DownFrom && m < SeaTown.DownAt ? "It's dawn: the Bell is on its way down. " : "";
            string there = deep > 8 ? $"The town is about {deep} m below you: follow the string of lamps down, it ends at the market." : "The town is right beside you: follow the string of lamps, it ends at the market.";
            string s = moves + (me.RedCap ? $"With the red cap on you can breathe under water. Walk over the edge and you're out in the sea. {there} {K("jump")} takes you out and up, {K("dive")} out and down."
                                          : $"It's dry in here; the town is under water. Look at one of the red caps in the middle and press {K("use")}: with it on you can breathe out there. To get out, walk over the edge. {K("jump")} takes you out and up, {K("dive")} out and down.");
            if (s == _said) return; _said = s; UI.Toasts.Show(new UI.Toasts.Toast { icon = "star", title = "In the Bell", body = s, group = "bell", again = true, stay = () => me != null && me.Aboard == this });
        }
        public override string Word(FirstPersonController me) => me.Aboard != null ? null : "step into the Bell";
        public override string Whereabouts() => $"in the Bell, the great jelly that rises and sinks before {SeaTown.Name}";
        protected override bool Changed => false; protected override void Write(NetDataWriter w) { } protected override void Read(NetDataReader r) { }
    }
}
