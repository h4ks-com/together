using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using Together.Build;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Games
{
    /// <summary>
    /// Giant chess: a board you build (8 x 8 squares of 1.1 m) that comes with its 32 waist-high pieces. Walk into a
    /// piece to push it (or drag it with your hands); pieces nudge each other along, so a captured piece can be shoved
    /// off the board. The pieces are narrow enough to slide between two others, the way a knight has to at the start.
    /// No rules: you play it like a real board. E on the board, twice, sets every piece back on its square.
    /// Pieces are placed things of the house, so where they end up is saved and seen by everyone.
    /// </summary>
    public class ChessBoard : MonoBehaviour, IUsable
    {
        public static readonly List<ChessBoard> All = new List<ChessBoard>();
        public const float Square = 1.1f;
        static readonly string[] Back = { "rook", "knight", "bishop", "queen", "king", "bishop", "knight", "rook" };

        Placed _placed;
        float _confirmUntil;
        float _top;
        public float LastMoveAt = -999f;
        public readonly HashSet<byte> MovedBy = new HashSet<byte>();

        void Awake()
        {
            _placed = GetComponent<Placed>();
            All.Add(this);
            _top = Tool.LocalBounds(transform).max.y;
        }

        void OnDestroy() => All.Remove(this);

        public string Key => _placed.key;

        /// <summary>The 32 pieces: their codes ("w0".."w15", "b0".."b15"), ids and home squares (file, rank).</summary>
        public static IEnumerable<(string code, string id, int file, int rank, bool white)> Set()
        {
            for (int f = 0; f < 8; f++)
            {
                yield return ("w" + f, $"chess_{Back[f]}_white", f, 0, true);
                yield return ("w" + (8 + f), "chess_pawn_white", f, 1, true);
                yield return ("b" + f, $"chess_{Back[f]}_black", f, 7, false);
                yield return ("b" + (8 + f), "chess_pawn_black", f, 6, false);
            }
        }

        public (Vector3 pos, Quaternion rot) Home(int file, int rank, bool white)
        {
            var local = new Vector3((file - 3.5f) * Square, _top, (rank - 3.5f) * Square);
            return (transform.TransformPoint(local), transform.rotation * Quaternion.Euler(0, white ? 0 : 180, 0));
        }

        public IEnumerable<ChessPiece> Pieces()
        {
            foreach (var (code, _, _, _, _) in Set())
                if (Placed.All.TryGetValue(Key + "/" + code, out var p) && p != null && p.gameObject.activeInHierarchy)
                {
                    var cp = p.GetComponent<ChessPiece>();
                    if (cp != null) yield return cp;
                }
        }

        /// <summary>Just built: set the pieces out (the host's game; everyone is told).</summary>
        public void Stock() => SetUp(true);

        /// <summary>Every piece back on its square (spawning any that are missing).</summary>
        public void SetUp(bool asHost)
        {
            var net = NetGame.Instance;
            int moved = 0;
            foreach (var (code, id, f, r, white) in Set())
            {
                var (pos, rot) = Home(f, r, white);
                var key = Key + "/" + code;
                Placed.All.TryGetValue(key, out var p);
                if (p != null && (p.transform.position - pos).sqrMagnitude < 1e-4f && Quaternion.Angle(p.transform.rotation, rot) < 0.5f) continue;
                if (p == null && Resources.Load<GameObject>("Catalogue/" + id) == null) continue;
                var s = new HouseLayout.State { key = key, id = id, present = true, pos = pos, rot = rot };
                if (asHost || net == null || !net.InRoom) HouseLayout.Apply(s, true);
                else net.SendHandPlace(s);
                moved++;
            }
            Debug.Log($"[Chess] {Key}: set up ({moved} pieces put on their squares)");
        }

        public void Use(FirstPersonController by)
        {
            if (Time.time > _confirmUntil)
            {
                _confirmUntil = Time.time + 3f;
                GamesHub.Hint("Press E on the board again to set all the pieces back on their squares.", 3f);
                return;
            }
            _confirmUntil = 0;
            var net = NetGame.Instance;
            SetUp(net == null || !net.InRoom || net.IsHost);
            NewGame();
        }

        /// <summary>Set up afresh: nobody is playing, in anybody's game.</summary>
        public void NewGame()
        {
            MovedBy.Clear();
            var net = NetGame.Instance;
            if (net != null && net.InRoom) net.SendEnvelope(NetGame.Everyone, "chess", new JObject { ["reset"] = Key }.ToString(Newtonsoft.Json.Formatting.None));
        }

        /// <summary>This person moved a piece standing here: they are playing on that board.</summary>
        public static void Played(Vector3 at, byte who)
        {
            foreach (var b in All)
                if (b.SquareAt(at) != null || (b.transform.position - at).sqrMagnitude < 50f) { b.LastMoveAt = Time.time; b.MovedBy.Add(who); }
        }

        /// <summary>The way for a piece to slide to a spot without touching the others: straight there if it is clear,
        /// else out between the rows (two pieces on their squares leave room for a third between them). If there is no
        /// clear way, the one that touches fewest.</summary>
        public List<Vector3> Route(ChessPiece piece, Vector3 to)
        {
            Vector3 L(Vector3 w) { var l = transform.InverseTransformPoint(w); l.y = 0; return l; }
            var a = L(piece.transform.position); var z = L(to);
            var others = new List<(Vector3 at, float min)>();
            foreach (var p in Pieces()) if (p != piece) others.Add((L(p.transform.position), piece.radius + p.radius + 0.01f));
            int Touches(List<Vector3> way)
            {
                int n = 0;
                foreach (var (at, min) in others)
                {
                    float near = float.MaxValue;
                    for (int i = 1; i < way.Count; i++)
                    {
                        var d = way[i] - way[i - 1];
                        float t = d.sqrMagnitude < 1e-8f ? 0f : Mathf.Clamp01(Vector3.Dot(at - way[i - 1], d) / d.sqrMagnitude);
                        near = Mathf.Min(near, (way[i - 1] + d * t - at).magnitude);
                    }
                    if (near < min) n++;
                }
                return n;
            }
            float Length(List<Vector3> way) { float s = 0; for (int i = 1; i < way.Count; i++) s += (way[i] - way[i - 1]).magnitude; return s; }
            var best = new List<Vector3> { a, z };
            int least = Touches(best);
            if (least > 0)
            {
                // the corners where four squares meet, round a spot
                IEnumerable<Vector3> Corners(Vector3 s)
                {
                    float fx = Mathf.Floor(s.x / Square) * Square, fz = Mathf.Floor(s.z / Square) * Square;
                    foreach (float x in new[] { fx, fx + Square }) foreach (float y in new[] { fz, fz + Square }) yield return new Vector3(x, 0, y);
                }
                float length = float.MaxValue;
                foreach (var c in Corners(a))
                    foreach (var e in Corners(z))
                        foreach (var turn in new[] { new Vector3(c.x, 0, e.z), new Vector3(e.x, 0, c.z) })
                        {
                            var way = new List<Vector3> { a, c, turn, e, z };
                            int n = Touches(way); float len = Length(way);
                            if (n < least || (n == least && n == 0 && len < length)) { best = way; least = n; length = len; }
                        }
            }
            var world = new List<Vector3>();
            for (int i = 1; i < best.Count; i++)
                if (i == best.Count - 1 || (best[i] - best[i - 1]).sqrMagnitude > 1e-4f) world.Add(i == best.Count - 1 ? to : transform.TransformPoint(new Vector3(best[i].x, _top, best[i].z)));
            return world;
        }

        /// <summary>A clear spot beside the board for a captured piece, level with this rank (0 to 7).</summary>
        public Vector3 Beside(ChessPiece piece, int rank)
        {
            for (int k = 0; k < 16; k++)
            {
                var at = transform.TransformPoint(new Vector3(Square * (4.6f + 0.5f * (k / 2)) * (k % 2 == 0 ? 1 : -1), 0, (rank - 3.5f) * Square));
                bool free = true;
                foreach (var p in Pieces()) if (p != piece) { var d = p.transform.position - at; d.y = 0; if (d.magnitude < p.radius + piece.radius + 0.04f) { free = false; break; } }
                if (free) return at;
            }
            return transform.TransformPoint(new Vector3(Square * 4.6f, 0, (rank - 3.5f) * Square));
        }

        /// <summary>Which square (file a-h, rank 1-8) a point is on, or null if it's off the board.</summary>
        public string SquareAt(Vector3 world)
        {
            var l = transform.InverseTransformPoint(world);
            int f = Mathf.FloorToInt(l.x / Square + 4), r = Mathf.FloorToInt(l.z / Square + 4);
            if (f < 0 || f > 7 || r < 0 || r > 7) return null;
            return "" + (char)('a' + f) + (r + 1);
        }

        public Vector3 SquareCentre(string sq)
        {
            int f = sq[0] - 'a', r = sq[1] - '1';
            return transform.TransformPoint(new Vector3((f - 3.5f) * Square, _top, (r - 3.5f) * Square));
        }

        /// <summary>What stands where, for the AI: "white king e1, black pawn d5, ...".</summary>
        public string Describe()
        {
            var parts = new List<string>();
            foreach (var cp in Pieces())
            {
                var sq = SquareAt(cp.transform.position);
                parts.Add($"{cp.Name} {(sq ?? "off the board")}");
            }
            return string.Join(", ", parts);
        }
    }

    /// <summary>
    /// A giant chess piece. Pushed by whoever walks into it; slides on the board (and off it, onto the floor); nudges
    /// other pieces out of its way. The pusher's game moves it and tells everyone as it goes; when it stops, where it is
    /// is saved like anything moved by hand.
    /// </summary>
    public class ChessPiece : MonoBehaviour
    {
        public static readonly List<ChessPiece> All = new List<ChessPiece>();
        public Placed placed;
        public float radius;
        float _pushedAt = -1f, _sentAt;
        bool _moving;
        Vector3? _remoteTarget;
        float _remoteAt;

        public string Name
        {
            get
            {
                var id = GunSpec.BaseId(placed.catalogueId);        // chess_knight_white
                var parts = id.Split('_');
                return parts.Length == 3 ? parts[2] + " " + parts[1] : id;
            }
        }

        void Awake()
        {
            placed = GetComponent<Placed>();
            All.Add(this);
            var lb = Tool.LocalBounds(transform);
            radius = Mathf.Min(Mathf.Max(lb.extents.x, lb.extents.z), 0.24f);
            // a round base to push against (not the model's square box)
            foreach (var c in GetComponents<BoxCollider>()) Destroy(c);
            var cap = gameObject.AddComponent<CapsuleCollider>();
            cap.radius = radius;
            cap.height = Mathf.Max(lb.size.y, radius * 2);
            cap.center = new Vector3(lb.center.x, lb.center.y, lb.center.z);
        }

        void OnDestroy() => All.Remove(this);

        /// <summary>A player walked into me, moving this way (flat) this fast.</summary>
        public void Push(Vector3 dir, float speed, byte by)
        {
            var net = NetGame.Instance;
            if (net != null && net.HeldByOther(placed.key)) return;       // someone is dragging it by hand
            dir.y = 0;
            if (dir.sqrMagnitude < 1e-4f) return;
            dir.Normalize();
            var step = dir * Mathf.Clamp(speed, 0.4f, 2.6f) * 0.92f * Time.deltaTime;
            Move(step, 0);
            _pushedAt = Time.time;
            _moving = true;
            ChessBoard.Played(transform.position, by);
        }

        /// <summary>Slides by this much, pushing any piece in the way along too (a few deep at most), and settles on whatever is underneath.</summary>
        void Move(Vector3 step, int depth)
        {
            transform.position += step;
            foreach (var other in All)
            {
                if (other == this || !other.gameObject.activeInHierarchy) continue;
                var d = other.transform.position - transform.position;
                d.y = 0;
                float min = radius + other.radius + 0.005f;
                if (d.sqrMagnitude >= min * min) continue;
                float dist = d.magnitude;
                var away = dist > 1e-4f ? d / dist : step.normalized;
                if (depth < 3)
                {
                    other.Move(away * (min - dist), depth + 1);
                    other._pushedAt = Time.time;
                    other._moving = true;
                }
                else transform.position -= away * (min - dist);
            }
            Settle();
        }

        /// <summary>Stands on the board, or on the floor once it's off the edge.</summary>
        void Settle()
        {
            var top = transform.position + Vector3.up * 0.4f;
            foreach (var h in Physics.RaycastAll(top, Vector3.down, 1.0f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.transform.IsChildOf(transform) || h.collider.GetComponentInParent<ChessPiece>() != null || h.collider.GetComponentInParent<CharacterController>() != null) continue;
                if (h.point.y > transform.position.y + 0.3f) continue;
                var p = transform.position;
                p.y = h.point.y;
                transform.position = p;
                return;
            }
        }

        void Update()
        {
            using var tookHere = Hitches.Took("games");
            var net = NetGame.Instance;
            if (_moving)
            {
                // tell everyone where it is as it goes, and save where it stops
                if (net != null && net.InRoom && Time.time - _sentAt > 0.08f)
                {
                    _sentAt = Time.time;
                    var p = transform.position;
                    net.SendEnvelope(NetGame.Everyone, "chess", new JObject { ["k"] = placed.key, ["x"] = p.x, ["y"] = p.y, ["z"] = p.z, ["by"] = 1 }.ToString(Newtonsoft.Json.Formatting.None));
                }
                if (Time.time - _pushedAt > 0.4f)
                {
                    _moving = false;
                    var s = new HouseLayout.State { key = placed.key, id = placed.catalogueId, present = true, pos = transform.position, rot = transform.rotation };
                    if (net != null) net.SendHandPlace(s); else HouseLayout.Apply(s, true);
                }
            }
            else if (_remoteTarget.HasValue)
            {
                transform.position = Vector3.Lerp(transform.position, _remoteTarget.Value, 1f - Mathf.Exp(-14f * Time.deltaTime));
                if (Time.time - _remoteAt > 2f) _remoteTarget = null;
            }
        }

        /// <summary>Someone else is pushing it: where it is now.</summary>
        public void Remote(Vector3 at)
        {
            if (_moving) return;
            _remoteTarget = at;
            _remoteAt = Time.time;
        }

        public void Placed_() => _remoteTarget = null;
    }

    /// <summary>On the local player: walking into a chess piece pushes it.</summary>
    public class Pusher : MonoBehaviour
    {
        CharacterController _cc;
        void Awake() => _cc = GetComponent<CharacterController>();

        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            var piece = hit.collider.GetComponentInParent<ChessPiece>();
            if (piece == null || hit.moveDirection.y < -0.9f) return;      // (standing on top of it isn't pushing)
            if (Together.AI.AiAgent.Instance != null) return;      // a companion only moves a piece when she means to (AiAgent.Games.cs), never by walking past
            var v = _cc != null ? _cc.velocity : hit.moveDirection;
            v.y = 0;
            float speed = Mathf.Max(v.magnitude, 0.8f);
            var net = NetGame.Instance;
            piece.Push(hit.moveDirection, speed, (byte)(net != null && net.InRoom ? net.MyId : 0));
        }
    }
}
