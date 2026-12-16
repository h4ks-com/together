// Together: how far the body goes from side to side in each standing and moving clip, measured as the game plays them
// (the pose only, without moving the model). Centimetres; + is the body's right. Written to the log folder: walks_check_sway.txt.
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class TogetherSway
{
    const string Fbx = "Assets/Art/Animations/AnimationLibrary_Unity_Standard.fbx";

    public static void Measure()
    {
        var clips = AssetDatabase.LoadAllAssetsAtPath(Fbx).OfType<AnimationClip>().Where(c => c.name.Contains("Idle_Loop") && !c.name.Contains("_Idle") || c.name.EndsWith("Walk_Loop") || c.name.EndsWith("Jog_Fwd_Loop")).ToList();
        foreach (var g in AssetDatabase.FindAssets("t:AnimationClip", new[] { TogetherWalks.Dir })) clips.Add(AssetDatabase.LoadAssetAtPath<AnimationClip>(AssetDatabase.GUIDToAssetPath(g)));
        var go = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Fbx));
        var anim = go.GetComponent<Animator>() ?? go.AddComponent<Animator>();
        var sb = new StringBuilder();
        foreach (var c in clips.Where(c => !c.name.StartsWith("__")))
        {
            const int n = 32;
            var v = new float[6][]; for (int k = 0; k < 6; k++) v[k] = new float[n];
            float lean = 0;
            for (int i = 0; i < n; i++)
            {
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                c.SampleAnimation(go, c.length * i / n);
                float X(HumanBodyBones b) => go.transform.InverseTransformPoint(anim.GetBoneTransform(b).position).x * 100f;
                float Y(HumanBodyBones b) => go.transform.InverseTransformPoint(anim.GetBoneTransform(b).position).y * 100f;
                float lf = X(HumanBodyBones.LeftFoot), rf = X(HumanBodyBones.RightFoot);
                bool leftDown = Y(HumanBodyBones.LeftFoot) < Y(HumanBodyBones.RightFoot);
                v[0][i] = X(HumanBodyBones.Head); v[1][i] = X(HumanBodyBones.Hips); v[2][i] = lf; v[3][i] = rf; v[4][i] = (lf + rf) / 2; v[5][i] = leftDown ? lf : rf;
                lean += Mathf.Atan2(v[0][i] - v[4][i], Y(HumanBodyBones.Head)) * Mathf.Rad2Deg / n;
            }
            string S(int k) => $"mean {v[k].Average(),5:0.0} swing {v[k].Max() - v[k].Min(),4:0.0}";
            sb.AppendLine($"{c.name,-18} head {S(0)} | hips {S(1)} | left foot {S(2)} | right foot {S(3)} | feet middle {S(4)} | whole body leans {lean:+0.0;-0.0} deg");
        }
        Object.DestroyImmediate(go);
        File.WriteAllText("../Logs_walks_sway.txt", sb.ToString());
        Debug.Log("[Together] sway measured, finished OK");
    }
}
