// Together: the girly walks. Three sets (soft and feminine, cute and bouncy, catwalk strut), each a standing pose, a
// walk and a run, made from the library's own idle, walk and jog by reshaping the motion in the humanoid's muscle
// terms: feet on a narrower line (crossing, for the strut), hips swaying over the standing leg, the shoulders
// answering, softer arms with the wrists turned out, more or less bounce, shorter or longer steps.
// Which way each muscle turns is measured on the model first, so nothing here depends on guessing a sign.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class TogetherWalks
{
    const string Fbx = "Assets/Art/Animations/AnimationLibrary_Unity_Standard.fbx";
    public const string Dir = "Assets/Art/Animations/Girly";
    public static readonly string[] Sets = { "soft", "bouncy", "strut" };

    class Look
    {
        public float stride = 1, legIn, cross, sway, roll, twist, bounce, armSwing = 1, armUp, elbow, wrist, headTilt, toesIn, chin, hips = 6f;      // (hips: how far they go from side to side in all, cm)
    }

    static readonly Dictionary<string, Look> Walks = new Dictionary<string, Look>
    {
        ["soft"] = new Look { stride = 0.92f, legIn = 4f, cross = 2f, sway = 0.018f, roll = 4f, twist = 3f, bounce = 0.004f, armSwing = 0.7f, armUp = -2f, elbow = 12f, wrist = 18f },
        ["bouncy"] = new Look { stride = 0.85f, legIn = 3f, sway = 0.012f, roll = 3f, twist = 2f, bounce = 0.02f, armSwing = 0.45f, armUp = 14f, elbow = 28f, wrist = 45f, headTilt = 5f, toesIn = 8f },
        ["strut"] = new Look { stride = 1.08f, legIn = 4f, cross = 2.5f, sway = 0.03f, roll = 8f, twist = 9f, armSwing = 1f, armUp = -3f, elbow = 4f, wrist = 8f, chin = 4f, hips = 9f },
    };
    /// <summary>How fast each set's walk plays, so shorter steps come quicker and the feet still match the ground.</summary>
    public static float TimeScale(string set) => set == "soft" ? 1.08f : set == "bouncy" ? 1.17f : set == "strut" ? 0.93f : 1f;

    static GameObject _model;
    static Animator _anim;
    static HumanPoseHandler _poser;
    static readonly Dictionary<string, float> Sign = new Dictionary<string, float>();
    static readonly StringBuilder Report = new StringBuilder();

    public static void Build()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            Open();
            Measure();
            var idle = Base("Idle_Loop"); var walk = Base("Walk_Loop"); var jog = Base("Jog_Fwd_Loop");
            foreach (var set in Sets)
            {
                var w = Walks[set];
                Moving(walk, set + "_walk", w, 1f);
                Moving(jog, set + "_run", w, 0.6f);
                Standing(idle, set + "_idle", set);
            }
            AssetDatabase.SaveAssets();
            File.WriteAllText("../walks_check.txt", Report.ToString());
            Debug.Log("[Together] girly walks built");
        }
        catch (System.Exception e)
        {
            Debug.LogError("[Together] walks FAILED: " + e);
            EditorApplication.Exit(1);
        }
        finally { if (_model != null) Object.DestroyImmediate(_model); _poser?.Dispose(); }
    }

    static AnimationClip Base(string name) =>
        AssetDatabase.LoadAllAssetsAtPath(Fbx).OfType<AnimationClip>().First(c => c.name == name || c.name == "Rig|" + name);

    static void Open()
    {
        _model = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Fbx));
        _model.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        _anim = _model.GetComponent<Animator>() ?? _model.AddComponent<Animator>();
        _poser = new HumanPoseHandler(_anim.avatar, _model.transform);
    }

    // ------------------------------------------------------------------ which way each muscle turns

    static int Muscle(string name)
    {
        int i = System.Array.IndexOf(HumanTrait.MuscleName, name);
        if (i < 0) throw new System.Exception("no muscle called " + name);
        return i;
    }

    static readonly Dictionary<HumanBodyBones, Vector3> Stand = new Dictionary<HumanBodyBones, Vector3>();

    /// <summary>Where a bone is. A skeleton without toes, eyes or finger bones gets a point standing in for each:
    /// in front of the foot, at the left of the face, beyond the wrist.</summary>
    static Vector3 At(HumanBodyBones b)
    {
        var t = _anim.GetBoneTransform(b);
        if (t != null) return t.position;
        Transform on; Vector3 off;
        switch (b)
        {
            case HumanBodyBones.LeftToes: on = _anim.GetBoneTransform(HumanBodyBones.LeftFoot); off = Vector3.forward * 0.15f; break;
            case HumanBodyBones.RightToes: on = _anim.GetBoneTransform(HumanBodyBones.RightFoot); off = Vector3.forward * 0.15f; break;
            case HumanBodyBones.LeftEye: on = _anim.GetBoneTransform(HumanBodyBones.Head); off = new Vector3(-0.04f, 0.06f, 0.09f); break;
            case HumanBodyBones.LeftMiddleProximal:
                on = _anim.GetBoneTransform(HumanBodyBones.LeftHand);
                off = (on.position - _anim.GetBoneTransform(HumanBodyBones.LeftLowerArm).position).normalized * 0.09f; break;
            case HumanBodyBones.RightMiddleProximal:
                on = _anim.GetBoneTransform(HumanBodyBones.RightHand);
                off = (on.position - _anim.GetBoneTransform(HumanBodyBones.RightLowerArm).position).normalized * 0.09f; break;
            default: throw new System.Exception("the skeleton has no " + b);
        }
        // (fixed to its bone as that bone stood when first asked for)
        if (!Stand.TryGetValue(b, out var local)) Stand[b] = local = on.InverseTransformPoint(on.position + off);
        return on.TransformPoint(local);
    }

    static void Pose(Dictionary<string, float> muscles)
    {
        var p = new HumanPose { bodyPosition = new Vector3(0, 1, 0), bodyRotation = Quaternion.identity, muscles = new float[HumanTrait.MuscleCount] };
        foreach (var kv in muscles) p.muscles[Muscle(kv.Key)] = kv.Value;
        _poser.SetHumanPose(ref p);
    }

    /// <summary>Sets one muscle a little way and sees where a bone goes: Sign[muscle] is then +1 if a positive value
    /// moves that bone the way named (its meaning below), -1 if the other way.</summary>
    static void Way(string muscle, HumanBodyBones probe, Vector3 dir, string meaning, Dictionary<string, float> from = null)
    {
        var start = from != null ? new Dictionary<string, float>(from) : new Dictionary<string, float>();
        // (measured from the hips, as they stand at the start: the pose is set by the body's middle of mass, so
        // bending the spine one way swings the hips the other, and the head hardly seems to move)
        var hips = _anim.GetBoneTransform(HumanBodyBones.Hips);
        Pose(start);
        var frame = hips.rotation;
        var a = Quaternion.Inverse(hips.rotation) * (At(probe) - hips.position);
        start[muscle] = (start.TryGetValue(muscle, out var v0) ? v0 : 0) + 0.3f;
        Pose(start);
        var d = frame * (Quaternion.Inverse(hips.rotation) * (At(probe) - hips.position) - a);
        float along = Vector3.Dot(d, dir);
        Sign[muscle] = along >= 0 ? 1f : -1f;
        Report.AppendLine($"muscle {muscle}: +0.3 moves {probe} by ({d.x:0.000}, {d.y:0.000}, {d.z:0.000}); positive = {(along >= 0 ? "" : "NOT ")}{meaning}{(Mathf.Abs(along) < 0.004f ? "   (BARELY MOVES: unsure)" : "")}");
    }

    static void Measure()
    {
        Sign.Clear();
        // (x is the body's right, z its front)
        Way("Left Upper Leg In-Out", HumanBodyBones.LeftFoot, Vector3.right, "inward");
        Way("Right Upper Leg In-Out", HumanBodyBones.RightFoot, Vector3.left, "inward");
        Way("Left Upper Leg Front-Back", HumanBodyBones.LeftFoot, Vector3.forward, "forward");
        Way("Right Upper Leg Front-Back", HumanBodyBones.RightFoot, Vector3.forward, "forward");
        Way("Left Upper Leg Twist In-Out", HumanBodyBones.LeftToes, Vector3.right, "toes in");
        Way("Right Upper Leg Twist In-Out", HumanBodyBones.RightToes, Vector3.left, "toes in");
        Way("Spine Left-Right", HumanBodyBones.Head, Vector3.right, "leans right");
        Way("Chest Left-Right", HumanBodyBones.Head, Vector3.right, "leans right");
        Way("Spine Twist Left-Right", HumanBodyBones.RightUpperArm, Vector3.forward, "turns left (right shoulder forward)");
        Way("Chest Twist Left-Right", HumanBodyBones.RightUpperArm, Vector3.forward, "turns left (right shoulder forward)");
        Way("Spine Front-Back", HumanBodyBones.Head, Vector3.forward, "bends forward");
        Way("Head Nod Down-Up", HumanBodyBones.LeftEye, Vector3.up, "chin up");
        Way("Head Tilt Left-Right", HumanBodyBones.LeftEye, Vector3.up, "tilts to the right (left eye rises)");
        foreach (var side in new[] { "Left", "Right" })
        {
            bool left = side == "Left";
            var hand = left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand;
            var lower = left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm;
            var tip = left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal;
            Way(side + " Arm Down-Up", lower, Vector3.up, "arm up");
            // with the arm hanging at the side:
            var hang = new Dictionary<string, float> { [side + " Arm Down-Up"] = -0.75f * Sign[side + " Arm Down-Up"] };
            Way(side + " Arm Front-Back", lower, Vector3.forward, "arm forward", hang);
            Way(side + " Forearm Stretch", hand, Vector3.down, "arm straighter (hand lower)", new Dictionary<string, float>(hang) { [side + " Forearm Stretch"] = -0.3f });
            Way(side + " Hand Down-Up", tip, left ? Vector3.left : Vector3.right, "hand turned out from the body", hang);
        }
        Way("Left Lower Leg Stretch", HumanBodyBones.LeftFoot, Vector3.down, "knee straighter", new Dictionary<string, float> { ["Left Lower Leg Stretch"] = -0.3f });
        Sign["Right Lower Leg Stretch"] = Sign["Left Lower Leg Stretch"];
    }

    // ------------------------------------------------------------------ curves

    /// <summary>How far one way a muscle goes, in degrees, so "4 degrees inward" can be written as a muscle value.</summary>
    static float Range(string muscle, float value)
    {
        int i = Muscle(muscle);
        return value >= 0 ? HumanTrait.GetMuscleDefaultMax(i) : -HumanTrait.GetMuscleDefaultMin(i);
    }

    class Clip
    {
        public AnimationClip source;
        public float length;
        public int frames;
        public Dictionary<string, float[]> v = new Dictionary<string, float[]>();      // only what is changed
        public float T(int i) => length * i / frames;

        public float[] Get(string prop)
        {
            if (v.TryGetValue(prop, out var a)) return a;
            a = new float[frames + 1];
            var b = AnimationUtility.GetCurveBindings(source).FirstOrDefault(x => x.propertyName == prop && x.type == typeof(Animator));
            var c = b.propertyName == prop ? AnimationUtility.GetEditorCurve(source, b) : null;
            for (int i = 0; i <= frames; i++) a[i] = c != null ? c.Evaluate(T(i)) : (prop == "RootQ.w" ? 1f : 0f);
            return v[prop] = a;
        }

        /// <summary>Turns a muscle by so many degrees the named way (see Measure) at one frame.</summary>
        public void Turn(string muscle, int i, float degrees)
        {
            if (Mathf.Abs(degrees) < 1e-5f) return;
            float way = degrees * (Sign.TryGetValue(muscle, out var s) ? s : 1f);
            Get(muscle)[i] += way / Range(muscle, way);
        }

        /// <summary>Makes a muscle swing more or less about its own middle.</summary>
        public void Scale(string muscle, float k)
        {
            var a = Get(muscle);
            float mean = 0; for (int i = 0; i < frames; i++) mean += a[i]; mean /= frames;
            for (int i = 0; i <= frames; i++) a[i] = mean + (a[i] - mean) * k;
        }

        /// <summary>Leans the whole body to its right by so many degrees at one frame (the hips tip; the legs and spine are set against it by the caller).</summary>
        public void Lean(int i, float degreesRight)
        {
            float[] x = Get("RootQ.x"), y = Get("RootQ.y"), z = Get("RootQ.z"), w = Get("RootQ.w");
            var q = new Quaternion(x[i], y[i], z[i], w[i]).normalized;
            q = q * Quaternion.AngleAxis(-degreesRight, Vector3.forward);
            x[i] = q.x; y[i] = q.y; z[i] = q.z; w[i] = q.w;
        }
    }

    static Clip Read(AnimationClip source)
    {
        var c = new Clip { source = source, length = source.length };
        c.frames = Mathf.Max(8, Mathf.RoundToInt(source.length * 30f));
        return c;
    }

    static AnimationClip Save(Clip c, string name)
    {
        string path = $"{Dir}/{name}.anim";
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip == null) { clip = new AnimationClip(); AssetDatabase.CreateAsset(clip, path); }
        clip.ClearCurves();
        clip.frameRate = 30;
        foreach (var b in AnimationUtility.GetCurveBindings(c.source))
        {
            if (b.type != typeof(Animator)) continue;
            AnimationCurve curve;
            if (c.v.TryGetValue(b.propertyName, out var a)) curve = Curve(c, a);
            else curve = AnimationUtility.GetEditorCurve(c.source, b);
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), b.propertyName), curve);
        }
        var have = new HashSet<string>(AnimationUtility.GetCurveBindings(c.source).Select(b => b.propertyName));
        foreach (var kv in c.v)
            if (!have.Contains(kv.Key)) AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), kv.Key), Curve(c, kv.Value));
        var settings = AnimationUtility.GetAnimationClipSettings(c.source);
        settings.loopTime = true;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        EditorUtility.SetDirty(clip);
        return clip;
    }

    static AnimationCurve Curve(Clip c, float[] a)
    {
        var keys = new Keyframe[c.frames + 1];
        for (int i = 0; i <= c.frames; i++) keys[i] = new Keyframe(c.T(i), i == c.frames ? a[0] : a[i]);
        var curve = new AnimationCurve(keys);
        for (int i = 0; i <= c.frames; i++) curve.SmoothTangents(i, 0f);
        return curve;
    }

    // ------------------------------------------------------------------ walking and running

    /// <summary>Where in the step each frame is: 0 when the left leg is furthest forward (its heel comes down), a
    /// quarter turn on when the weight is over the left leg, half a turn when the right heel comes down.</summary>
    static float[] Phase(Clip c)
    {
        var a = c.Get("Left Upper Leg Front-Back");
        float s = Sign["Left Upper Leg Front-Back"], re = 0, im = 0;
        for (int i = 0; i < c.frames; i++)
        {
            float t = 2 * Mathf.PI * i / c.frames;
            re += a[i] * s * Mathf.Cos(t); im += a[i] * s * Mathf.Sin(t);
        }
        float at = Mathf.Atan2(im, re);
        var ph = new float[c.frames + 1];
        for (int i = 0; i <= c.frames; i++) ph[i] = 2 * Mathf.PI * i / c.frames - at;
        return ph;
    }

    static void Moving(AnimationClip source, string name, Look w, float running)
    {
        var c = Read(source);
        var ph = Phase(c);
        foreach (var side in new[] { "Left", "Right" })
        {
            c.Scale(side + " Upper Leg Front-Back", w.stride);
            c.Scale(side + " Lower Leg Stretch", Mathf.Lerp(1f, w.stride, 0.5f));
            c.Scale(side + " Arm Front-Back", Mathf.Lerp(1f, w.armSwing, running < 1f ? 0.5f : 1f));
            c.Scale(side + " Forearm Stretch", Mathf.Lerp(1f, w.armSwing, 0.5f));
        }
        float sway = w.sway * running, roll = w.roll * running, cross = w.cross * (running < 1f ? 0.3f : 1f), legIn = w.legIn * (running < 1f ? 0.4f : 1f);
        float[] rx = c.Get("RootT.x"), ry = c.Get("RootT.y");
        for (int i = 0; i <= c.frames; i++)
        {
            float f = ph[i], overLeft = Mathf.Sin(f);
            // the hips go out over the standing leg and that hip rides up; the spine leans back the other way so the
            // shoulders stay level, and both legs stay upright under the tipped hips
            rx[i] += -sway * overLeft;
            c.Lean(i, roll * overLeft);
            c.Turn("Spine Left-Right", i, -roll * 0.55f * overLeft);
            c.Turn("Chest Left-Right", i, -roll * 0.45f * overLeft);
            c.Turn("Left Upper Leg In-Out", i, roll * overLeft + legIn + cross * Mathf.Max(0f, Mathf.Cos(f)));
            c.Turn("Right Upper Leg In-Out", i, -roll * overLeft + legIn + cross * Mathf.Max(0f, -Mathf.Cos(f)));
            c.Turn("Left Upper Leg Twist In-Out", i, w.toesIn);
            c.Turn("Right Upper Leg Twist In-Out", i, w.toesIn);
            // the shoulders answer the hips: the right one comes forward with the left leg
            c.Turn("Chest Twist Left-Right", i, w.twist * Mathf.Cos(f));
            c.Turn("Spine Twist Left-Right", i, w.twist * 0.4f * Mathf.Cos(f));
            ry[i] += -w.bounce * Mathf.Cos(2 * f);
            c.Turn("Head Tilt Left-Right", i, w.headTilt * overLeft);
            c.Turn("Head Nod Down-Up", i, w.chin);
            foreach (var side in new[] { "Left", "Right" })
            {
                c.Turn(side + " Arm Down-Up", i, w.armUp);
                c.Turn(side + " Forearm Stretch", i, -w.elbow * (running < 1f ? 0.3f : 1f));
                c.Turn(side + " Hand Down-Up", i, w.wrist);
            }
        }
        Plant(c, name, w.hips * (running < 1f ? 0.7f : 1f), 0f);
        var clip = Save(c, name);
        Ground(c, clip, name);
    }

    /// <summary>Feet that stay on their lines. The sway and the tipped hips used to carry the feet along: they slid 12 to
    /// 25 cm from side to side under a still head, and the whole body looked hung from the top and swinging. Here the
    /// hips go from side to side by so many centimetres in all, about the middle, and each leg is turned at the hip
    /// until its foot is on its own line all the way through (half apart: 0 keeps the distance the clip had).</summary>
    static void Plant(Clip c, string name, float hipsSwing, float half)
    {
        float[] hips = null, left = null, right = null, head = null;
        void Look()
        {
            var clip = Save(c, name);
            hips = new float[c.frames]; left = new float[c.frames]; right = new float[c.frames]; head = new float[c.frames];
            for (int i = 0; i < c.frames; i++)
            {
                Still(); clip.SampleAnimation(_model, Mathf.Min(c.T(i), c.length - 0.0005f));
                float X(HumanBodyBones b) => _model.transform.InverseTransformPoint(At(b)).x;
                hips[i] = X(HumanBodyBones.Hips); left[i] = X(HumanBodyBones.LeftFoot); right[i] = X(HumanBodyBones.RightFoot); head[i] = X(HumanBodyBones.Head);
            }
        }
        Look();
        var rx = c.Get("RootT.x");
        float mean = hips.Average(), swing = hips.Max() - hips.Min();
        float k = hipsSwing > 0f && swing > 1e-4f ? Mathf.Min(1f, hipsSwing / 100f / swing) : 1f;
        for (int i = 0; i <= c.frames; i++) rx[i] += (mean + (hips[i % c.frames] - mean) * k - hips[i % c.frames] - mean) / _anim.humanScale;
        if (half <= 0f) half = Mathf.Max(0.015f, (right.Average() - left.Average()) / 2f);
        float leg = (At(HumanBodyBones.LeftUpperLeg) - At(HumanBodyBones.LeftFoot)).magnitude, off = 0f;
        for (int pass = 0; pass < 7; pass++)
        {
            Look();
            // (the middle between the feet is under the head, on the whole)
            float mid = head.Average(); off = 0f;
            for (int i = 0; i <= c.frames; i++)
            {
                float l = mid - half - left[i % c.frames], rr = mid + half - right[i % c.frames];
                off = Mathf.Max(off, Mathf.Abs(l), Mathf.Abs(rr));
                c.Turn("Left Upper Leg In-Out", i, l / leg * Mathf.Rad2Deg * 0.9f);
                c.Turn("Right Upper Leg In-Out", i, -rr / leg * Mathf.Rad2Deg * 0.9f);
            }
        }
        Report.AppendLine($"clip {name}: feet planted {half * 200:0.0} cm apart, off their lines by {off * 100:0.0} cm at most; hips swing {swing * k * 100:0.0} cm");
    }

    /// <summary>Keeps the feet on the floor: wherever the reshaped body's lower foot ends up higher or lower than it
    /// was in the original at that moment, the whole body is moved by the difference.</summary>
    static void Ground(Clip c, AnimationClip clip, string name)
    {
        float scale = _anim.humanScale;
        var ry = c.Get("RootT.y");
        float worst = 0, narrow = float.MaxValue;
        var diff = new float[c.frames + 1];
        for (int i = 0; i <= c.frames; i++)
        {
            float t = Mathf.Min(c.T(i), c.length - 0.0005f);
            Still(); c.source.SampleAnimation(_model, t);
            float was = Mathf.Min(At(HumanBodyBones.LeftFoot).y, At(HumanBodyBones.RightFoot).y) - _model.transform.position.y;
            Still(); clip.SampleAnimation(_model, t);
            float now = Mathf.Min(At(HumanBodyBones.LeftFoot).y, At(HumanBodyBones.RightFoot).y) - _model.transform.position.y;
            diff[i] = now - was;
            worst = Mathf.Max(worst, Mathf.Abs(diff[i]));
            var across = _model.transform.right;
            narrow = Mathf.Min(narrow, Vector3.Dot(At(HumanBodyBones.RightFoot) - At(HumanBodyBones.LeftFoot), across));
        }
        for (int i = 0; i <= c.frames; i++) ry[i] -= diff[i] / scale;
        Save(c, name);
        Report.AppendLine($"clip {name}: {c.length:0.00} s, {c.frames} frames; feet moved off the floor by up to {worst * 100:0.0} cm before correction; right foot at its nearest is {narrow * 100:0.0} cm to the right of the left (below 0 = crossed over)");
    }

    static void Still()
    {
        _model.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
    }

    // ------------------------------------------------------------------ standing

    static void Standing(AnimationClip source, string name, string set)
    {
        var c = Read(source);
        float[] rx = c.Get("RootT.x"), ry = c.Get("RootT.y");
        Dictionary<string, float> hand = null;
        if (set == "strut") hand = HandOnHip(c);
        for (int i = 0; i <= c.frames; i++)
        {
            float slow = Mathf.Sin(2 * Mathf.PI * i / c.frames);
            if (set == "soft")
            {
                // weight on the right leg, that hip out; the left knee soft and turned in; head a little to one side
                float pop = 5f + 0.6f * slow;
                rx[i] += 0.03f;
                Hip(c, i, pop);
                c.Turn("Left Lower Leg Stretch", i, -20f);
                c.Turn("Left Upper Leg Front-Back", i, 9f);
                c.Turn("Left Upper Leg In-Out", i, 11f);
                c.Turn("Right Upper Leg In-Out", i, 6f);
                c.Turn("Head Tilt Left-Right", i, -4f);
                foreach (var side in new[] { "Left", "Right" })
                {
                    c.Turn(side + " Forearm Stretch", i, -14f);
                    c.Turn(side + " Hand Down-Up", i, 16f);
                }
            }
            else if (set == "bouncy")
            {
                // knees together and toes in, hands flicked out, rocking a little from side to side with a small bob
                rx[i] += 0.012f * slow;
                Hip(c, i, 2.5f * slow);
                ry[i] += 0.006f * Mathf.Cos(4 * Mathf.PI * i / c.frames);
                c.Turn("Head Tilt Left-Right", i, 5f * slow);
                foreach (var side in new[] { "Left", "Right" })
                {
                    c.Turn(side + " Upper Leg In-Out", i, 7.5f);
                    c.Turn(side + " Upper Leg Twist In-Out", i, 10f);
                    c.Turn(side + " Arm Down-Up", i, 10f);
                    c.Turn(side + " Forearm Stretch", i, -22f);
                    c.Turn(side + " Hand Down-Up", i, 42f);
                }
            }
            else
            {
                // one hip thrown out, the other leg forward and across, a hand on the hip, chin up
                float pop = 8f + 0.5f * slow;
                rx[i] += 0.04f;
                Hip(c, i, pop);
                c.Turn("Left Lower Leg Stretch", i, -14f);
                c.Turn("Left Upper Leg Front-Back", i, 12f);
                c.Turn("Left Upper Leg In-Out", i, 12f);
                c.Turn("Right Upper Leg In-Out", i, 4f);
                c.Turn("Head Nod Down-Up", i, 4f);
                c.Turn("Chest Twist Left-Right", i, 5f);
                c.Turn("Right Forearm Stretch", i, -6f);
                c.Turn("Right Hand Down-Up", i, 10f);
                if (hand != null) foreach (var kv in hand) c.Get(kv.Key)[i] = kv.Value;
            }
        }
        Level(c, name, set == "strut" ? 8f : 0f);      // (soft stood with its hips tipped 5 degrees: on Cappie, who always walks this way, it read as leaning)
        // the feet stand still, either side of the head: nobody leans
        Plant(c, name, 0f, set == "soft" ? 0.085f : set == "bouncy" ? 0.075f : 0.08f);
        var clip = Save(c, name);
        Ground(c, clip, name);
    }

    /// <summary>A hip thrown out must not take the rest of the body over with it: the spine bends back until the
    /// shoulders are as level as they were in the plain standing pose, and the neck until the head is as upright. (The
    /// degrees asked of the spine above are only roughly what the skeleton gives, and left the whole top half leaning.)
    /// Measured on the pose's first frame and applied to all of it, so any rocking the pose has is kept.</summary>
    static void Level(Clip c, string name, float pop)
    {
        var hips = _anim.GetBoneTransform(HumanBodyBones.Hips);
        var head = _anim.GetBoneTransform(HumanBodyBones.Head);
        Still(); c.source.SampleAnimation(_model, 0f);
        float Shoulders() { Vector3 l = At(HumanBodyBones.LeftUpperArm), r = At(HumanBodyBones.RightUpperArm); return Mathf.Atan2(r.y - l.y, r.x - l.x) * Mathf.Rad2Deg; }
        float shouldersWere = Shoulders();
        var headWas = head.rotation; var hipsWere = hips.rotation;
        // (+ tips to the body's right, as Lean counts it)
        float HipsTip() { var up = hips.rotation * Quaternion.Inverse(hipsWere) * Vector3.up; return Mathf.Atan2(up.x, up.y) * Mathf.Rad2Deg; }
        float HeadTilt() { var up = head.rotation * Quaternion.Inverse(headWas) * Vector3.up; return Mathf.Atan2(up.x, up.y) * Mathf.Rad2Deg; }
        float Now(System.Func<float> measure) { var clip = Save(c, name); Still(); clip.SampleAnimation(_model, 0f); return measure(); }
        void Solve(string what, System.Action<float> turn, System.Func<float> measure, float want)
        {
            float first = Now(measure) - want, off = first;
            for (int round = 0; round < 8 && Mathf.Abs(off) > 0.2f; round++)
            {
                turn(1f);
                float slope = Now(measure) - want - off;      // what one more degree does
                if (Mathf.Abs(slope) < 0.02f) throw new System.Exception("levelling " + name + ": " + what + " doesn't answer");
                turn(Mathf.Clamp(-off / slope, -25f, 25f) - 1f);
                off = Now(measure) - want;
            }
            Report.AppendLine($"clip {name}: {what} off by {first:0.0} degrees, now {off:0.0}");
        }
        System.Action<float> Muscles(params string[] muscles) => d => { foreach (var m in muscles) for (int i = 0; i <= c.frames; i++) c.Turn(m, i, d); };
        // the whole body leans, and the legs open and close against it so they stay where they stood
        System.Action<float> lean = d => { for (int i = 0; i <= c.frames; i++) { c.Lean(i, d); c.Turn("Left Upper Leg In-Out", i, d); c.Turn("Right Upper Leg In-Out", i, -d); } };
        // The body's lean is counted about its middle of mass, so bending the spine back tips the hips further: the
        // hips are brought to the tip the pose is meant to have (the hip out by 'pop' degrees) and the shoulders
        // levelled, in turns, until both hold.
        Dictionary<string, float[]> Keep() => c.v.ToDictionary(kv => kv.Key, kv => (float[])kv.Value.Clone());
        void Back(Dictionary<string, float[]> kept) { c.v.Clear(); foreach (var kv in kept) c.v[kv.Key] = (float[])kv.Value.Clone(); }
        var spine = Muscles("Spine Left-Right", "Chest Left-Right", "UpperChest Left-Right");
        float h0 = Now(HipsTip) + pop, s0 = Now(Shoulders) - shouldersWere, h = h0, sh = s0;
        for (int round = 0; round < 12 && (Mathf.Abs(h) > 0.15f || Mathf.Abs(sh) > 0.15f); round++)
        {
            var kept = Keep();
            // (each is tried the way it will probably have to go: a muscle's reach differs either side of its middle)
            float tl = h > 0 ? -1f : 1f, ts = sh > 0 ? 1f : -1f;
            lean(tl); float hl = (Now(HipsTip) + pop - h) / tl, sl = (Now(Shoulders) - shouldersWere - sh) / tl; Back(kept);
            spine(ts); float hs = (Now(HipsTip) + pop - h) / ts, ss = (Now(Shoulders) - shouldersWere - sh) / ts; Back(kept);
            float det = hl * ss - hs * sl;
            if (Mathf.Abs(det) < 1e-4f) throw new System.Exception("levelling " + name + ": the hips and shoulders don't answer separately");
            float dl = Mathf.Clamp((-h * ss + sh * hs) / det, -12f, 12f), ds = Mathf.Clamp((-sh * hl + h * sl) / det, -12f, 12f);
            lean(dl); spine(ds);
            h = Now(HipsTip) + pop; sh = Now(Shoulders) - shouldersWere;
        }
        Report.AppendLine($"clip {name}: the hips' tip (wanted {-pop}) was off by {h0:0.0} degrees, now {h:0.0}; the shoulders were {s0:0.0} off level, now {sh:0.0}");
        if (Mathf.Abs(h) > 0.5f || Mathf.Abs(sh) > 0.5f) throw new System.Exception($"levelling {name} did not settle: hips off {h:0.0}, shoulders off {sh:0.0}");
        Solve("the head, from upright,", Muscles("Neck Tilt Left-Right", "Head Tilt Left-Right"), HeadTilt, 0f);
    }

    /// <summary>The right hip out and up by so many degrees: the hips tip (leaning left), the spine leans back right,
    /// and the legs stay upright beneath.</summary>
    static void Hip(Clip c, int i, float pop)
    {
        c.Lean(i, -pop);
        c.Turn("Spine Left-Right", i, pop * 0.55f);
        c.Turn("Chest Left-Right", i, pop * 0.45f);
        c.Turn("Left Upper Leg In-Out", i, -pop);
        c.Turn("Right Upper Leg In-Out", i, pop);
    }

    /// <summary>Finds the left arm's muscles that put the hand on the left hip with the elbow out to the side, by
    /// trying and keeping whatever gets nearer (the body is held in the strut's standing pose while it tries).</summary>
    static Dictionary<string, float> HandOnHip(Clip c)
    {
        string[] names = { "Left Arm Down-Up", "Left Arm Front-Back", "Left Arm Twist In-Out", "Left Forearm Stretch", "Left Forearm Twist In-Out", "Left Shoulder Down-Up" };
        var ids = names.Select(Muscle).ToArray();
        // the idle's own pose at its start, as muscles
        Still(); c.source.SampleAnimation(_model, 0f);
        var p = new HumanPose();
        _poser.GetHumanPose(ref p);
        float Score(float[] m)
        {
            var q = new HumanPose { bodyPosition = p.bodyPosition, bodyRotation = p.bodyRotation, muscles = m };
            _poser.SetHumanPose(ref q);
            Vector3 hip = At(HumanBodyBones.LeftUpperLeg), hips = At(HumanBodyBones.Hips), handAt = At(HumanBodyBones.LeftHand), elbow = At(HumanBodyBones.LeftLowerArm);
            float size = _anim.humanScale;
            // the heel of the hand on the side of the hip, just above the leg's joint and a little out from it
            Vector3 want = hip + new Vector3(-0.075f, 0.10f, 0.0f) * size;
            float cost = (handAt - want).sqrMagnitude * 40f;
            // the elbow out to the side and a little back, never in front
            cost += Mathf.Max(0f, (elbow.x - (hip.x - 0.20f * size))) * 0.8f;
            cost += Mathf.Max(0f, elbow.z - hips.z + 0.02f) * 1.2f;
            // the arm really bent
            cost += Mathf.Max(0f, 0.2f - Vector3.Distance(handAt, elbow) * 0 - (hip.x - elbow.x)) * 0.2f;
            return cost;
        }
        var best = (float[])p.muscles.Clone();
        float bestCost = Score(best);
        var rng = new System.Random(7);
        float step = 0.5f;
        for (int round = 0; round < 2400; round++)
        {
            var tryM = (float[])best.Clone();
            int k = ids[rng.Next(ids.Length)];
            tryM[k] = Mathf.Clamp(tryM[k] + (float)(rng.NextDouble() * 2 - 1) * step, -1f, 1f);
            if (rng.Next(3) == 0) { int k2 = ids[rng.Next(ids.Length)]; tryM[k2] = Mathf.Clamp(tryM[k2] + (float)(rng.NextDouble() * 2 - 1) * step, -1f, 1f); }
            float cost = Score(tryM);
            if (cost < bestCost) { bestCost = cost; best = tryM; }
            if (round % 400 == 399) step *= 0.6f;
        }
        Score(best);
        Vector3 h = At(HumanBodyBones.LeftHand), e = At(HumanBodyBones.LeftLowerArm), j = At(HumanBodyBones.LeftUpperLeg);
        Report.AppendLine($"hand on hip: score {bestCost:0.0000}; hand is ({(h.x - j.x) * 100:0.0}, {(h.y - j.y) * 100:0.0}, {(h.z - j.z) * 100:0.0}) cm from the hip joint, elbow ({(e.x - j.x) * 100:0.0}, {(e.y - j.y) * 100:0.0}, {(e.z - j.z) * 100:0.0}) cm; muscles " + string.Join(", ", names.Select((n, i) => $"{n} {best[ids[i]]:0.00}")));
        var result = new Dictionary<string, float>();
        for (int i = 0; i < names.Length; i++) result[names[i]] = best[ids[i]];
        return result;
    }
}
