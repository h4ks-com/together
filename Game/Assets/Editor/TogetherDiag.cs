// Together: measurements of the built scene, written to the log (no changes made).
using System.Linq;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class TogetherDiag
{
    static string V(Vector3 v) => $"({v.x:0.00},{v.y:0.00},{v.z:0.00})";

    /// <summary>Walks the route down the stairs (Blender coordinates) and reports, at each step, what the floor is and
    /// whatever a standing player would be stuck inside.</summary>
    public static void Stairs()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Apartment.unity");
        Physics.SyncTransforms();
        // down: ground foyer, east lane north to the landing, west lane south to the basement foyer; then the same from upstairs
        var route = new System.Collections.Generic.List<(string, float, float, float)>();
        foreach (var (top, name) in new[] { (0f, "G->B"), (3.3f, "U->G") })
        {
            for (float y = 8.6f; y <= 13.6f; y += 0.2f) route.Add((name + " east lane", 13.62f, y, top + 1.0f));
            for (float x = 13.6f; x >= 12.4f; x -= 0.3f) route.Add((name + " landing", x, 13.3f, top + 1.0f));
            for (float y = 13.4f; y >= 8.4f; y -= 0.2f) route.Add((name + " west lane", 12.38f, y, top + 1.0f));
        }
        foreach (var (label, x, y, z) in route)
        {
            var p = TogetherBuild.B(x, y, z);
            var hits = Physics.RaycastAll(p + Vector3.up * 0.4f, Vector3.down, 6f).OrderBy(h => h.distance).ToArray();
            var floor = hits.FirstOrDefault(h => h.point.y < p.y + 0.4f);
            string f = floor.collider != null ? $"{floor.collider.name}@{floor.point.y:0.00}" : "NO FLOOR";
            float fy = floor.collider != null ? floor.point.y : p.y - 1f;
            var inside = Physics.OverlapCapsule(new Vector3(p.x, fy + 0.3f, p.z), new Vector3(p.x, fy + 1.55f, p.z), 0.2f)
                .Where(c => c != floor.collider).Select(c => c.name).Distinct().ToArray();
            Debug.Log($"[Diag] {label} y={y:0.0} x={x:0.0} floor {f}  stuck in: {(inside.Length == 0 ? "-" : string.Join(", ", inside))}");
        }
        Debug.Log("[Diag] done");
    }

    /// <summary>A stand-in player (same size of capsule as the real one) walks from the entrance hall down to the
    /// basement corridor, waypoint by waypoint, with gravity, logging where it is stuck.</summary>
    public static void WalkDown()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Apartment.unity");
        var real = Object.FindFirstObjectByType<CharacterController>();
        var go = new GameObject("Walker");
        var cc = go.AddComponent<CharacterController>();
        cc.height = real.height; cc.radius = real.radius; cc.center = real.center; cc.stepOffset = real.stepOffset;
        cc.skinWidth = real.skinWidth; cc.slopeLimit = real.slopeLimit;
        real.gameObject.SetActive(false);
        Debug.Log($"[Diag] capsule h={cc.height} r={cc.radius} step={cc.stepOffset} slope={cc.slopeLimit}");
        Physics.SyncTransforms();
        go.transform.position = TogetherBuild.B(13f, 6f, 0.05f);
        Physics.SyncTransforms();
        (float x, float y)[] way = { (13f, 9.4f), (13.62f, 10.0f), (13.62f, 13.3f), (12.38f, 13.3f), (12.38f, 8.6f), (13f, 6f), (13f, 3f) };
        float fall = 0;
        const float dt = 1f / 60f;
        foreach (var (x, y) in way)
        {
            var target = TogetherBuild.B(x, y, 0);
            int frames = 0;
            float lastDist = float.MaxValue;
            int stuck = 0;
            while (frames++ < 60 * 20)
            {
                var p = go.transform.position;
                var flat = new Vector3(target.x - p.x, 0, target.z - p.z);
                if (flat.magnitude < 0.12f) break;
                fall = cc.isGrounded ? -1f : fall - 9.81f * dt;
                cc.Move((flat.normalized * 2.4f + Vector3.up * fall) * dt);
                Physics.SyncTransforms();
                if (frames % 30 == 0)
                {
                    float d = flat.magnitude;
                    if (d > lastDist - 0.05f) stuck++; else stuck = 0;
                    lastDist = d;
                    if (stuck >= 3)
                    {
                        var hitsAround = Physics.OverlapCapsule(p + Vector3.up * 0.25f, p + Vector3.up * 1.6f, 0.3f).Where(c => c != cc).Select(c => c.name).Distinct();
                        Debug.Log($"[Diag] STUCK heading to ({x},{y}) at {V(p)} grounded={cc.isGrounded} touching: {string.Join(", ", hitsAround)}");
                        var ahead = Physics.CapsuleCastAll(p + Vector3.up * 0.3f, p + Vector3.up * 1.5f, 0.22f, flat.normalized, 0.6f);
                        foreach (var h in ahead) Debug.Log($"[Diag]    in the way: {h.collider.name} at {V(h.point)} normal {V(h.normal)}");
                        break;
                    }
                }
            }
            Debug.Log($"[Diag] reached ({x},{y})? at {V(go.transform.position)} after {frames} frames");
        }
        Debug.Log("[Diag] walk done");
    }

    public static void Clips()
    {
        var all = UnityEditor.AssetDatabase.LoadAllAssetsAtPath("Assets/Art/Animations/AnimationLibrary_Unity_Standard.fbx").OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).Select(c => c.name + "(" + c.length.ToString("0.0") + ")");
        Debug.Log("[Diag] clips: " + string.Join(" ", all));
    }
}
