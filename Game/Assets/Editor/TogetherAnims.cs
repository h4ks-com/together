// Together: imports the humanoid animation library and builds the controller every avatar uses.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class TogetherAnims
{
    const string Fbx = "Assets/Art/Animations/AnimationLibrary_Unity_Standard.fbx";
    const string ControllerPath = "Assets/Resources/AvatarMotion.controller";

    /// <summary>Humanoid, axis baked, every clip played in place (the game moves the player, not the animation).</summary>
    public static void Import()
    {
        var imp = (ModelImporter)AssetImporter.GetAtPath(Fbx);
        imp.bakeAxisConversion = true;
        imp.animationType = ModelImporterAnimationType.Human;
        imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        imp.importAnimation = true;
        imp.materialImportMode = ModelImporterMaterialImportMode.None;
        imp.SaveAndReimport();

        var clips = imp.defaultClipAnimations;
        foreach (var c in clips)
        {
            c.loopTime = c.name.EndsWith("_Loop");
            c.lockRootRotation = true;
            c.lockRootHeightY = true;
            c.lockRootPositionXZ = true;
            c.keepOriginalOrientation = false;
            c.keepOriginalPositionY = false;
            c.keepOriginalPositionXZ = false;
            c.heightFromFeet = true;
        }
        imp.clipAnimations = clips;
        imp.SaveAndReimport();
        Debug.Log("[Together] animation clips: " + string.Join(", ", clips.Select(c => c.name)));

        // Some clips (the jog especially) are made with the body turned a little to one side. Measure which way the
        // hips and shoulders face through each moving clip and turn the clip back so the body faces straight ahead.
        clips = imp.clipAnimations;
        bool changed = false;
        foreach (var c in clips)
        {
            if (!(c.name.Contains("Idle_Loop") || c.name.Contains("Walk") || c.name.Contains("Jog") || c.name.Contains("Sprint") || c.name.Contains("Crouch_Fwd"))) continue;
            float yaw = MeasureYaw(c.name);
            float offset = Mathf.Repeat(c.rotationOffset + yaw + 180f, 360f) - 180f;
            Debug.Log($"[Together] {c.name}: body faces {yaw:+0.0;-0.0} degrees off straight; offset {c.rotationOffset:0.0} -> {offset:0.0}");
            if (Mathf.Abs(yaw) > 0.8f) { c.rotationOffset = offset; changed = true; }
        }
        if (changed)
        {
            imp.clipAnimations = clips;
            imp.SaveAndReimport();
            foreach (var c in clips.Where(x => x.name.Contains("Jog") || x.name.Contains("Walk")))
                Debug.Log($"[Together] after correction {c.name}: {MeasureYaw(c.name):+0.0;-0.0} degrees");
        }
    }

    /// <summary>Average direction the body faces (from the hips and the shoulders) through a clip, in degrees from
    /// straight ahead; + is turned to the right.</summary>
    static float MeasureYaw(string clipName)
    {
        var clip = AssetDatabase.LoadAllAssetsAtPath(Fbx).OfType<AnimationClip>().FirstOrDefault(x => x.name == clipName);
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
        if (clip == null || model == null) return 0;
        var go = (GameObject)Object.Instantiate(model);
        try
        {
            var anim = go.GetComponent<Animator>() ?? go.AddComponent<Animator>();
            float sum = 0;
            int n = 24;
            for (int i = 0; i < n; i++)
            {
                clip.SampleAnimation(go, clip.length * i / n);
                Vector3 hips = anim.GetBoneTransform(HumanBodyBones.RightUpperLeg).position - anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg).position;
                Vector3 shoulders = anim.GetBoneTransform(HumanBodyBones.RightUpperArm).position - anim.GetBoneTransform(HumanBodyBones.LeftUpperArm).position;
                Vector3 across = hips.normalized + shoulders.normalized;
                across.y = 0;
                Vector3 facing = Vector3.Cross(across, Vector3.up);
                facing = go.transform.InverseTransformDirection(facing);
                sum += Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg;
            }
            return sum / n;
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    static AnimationClip Clip(string want, params string[] alternatives)
    {
        var all = AssetDatabase.LoadAllAssetsAtPath(Fbx).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).ToList();
        foreach (var name in new[] { want }.Concat(alternatives))
        {
            var exact = all.FirstOrDefault(c => c.name == name || c.name == "Rig|" + name);
            if (exact != null) return exact;
        }
        foreach (var name in new[] { want }.Concat(alternatives))
        {
            var loose = all.FirstOrDefault(c => c.name.ToLowerInvariant().Contains(name.ToLowerInvariant()));
            if (loose != null) return loose;
        }
        Debug.LogWarning("[Together] no clip like " + want);
        return null;
    }

    /// <summary>One controller for every avatar: standing, walking and jogging blended by speed; sitting.</summary>
    public static void BuildController()
    {
        Directory.CreateDirectory("Assets/Resources");
        AssetDatabase.DeleteAsset(ControllerPath);
        var ctl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        ctl.AddParameter("Speed", AnimatorControllerParameterType.Float);
        ctl.AddParameter("Seated", AnimatorControllerParameterType.Bool);
        var sm = ctl.layers[0].stateMachine;

        var idle = Clip("Idle_Loop", "Idle");
        var walk = Clip("Walk_Loop", "Walk");
        var jog = Clip("Jog_Fwd_Loop", "Jog", "Run");
        var sitDown = Clip("Sitting_Enter", "Sit_Enter", "SitDown");
        var sitIdle = Clip("Sitting_Idle_Loop", "Sitting_Loop", "Sitting", "Sit");
        var sitUp = Clip("Sitting_Exit", "Sit_Exit", "StandUp");

        // walking speed (2.0 m/s) plays the walk exactly and running (Shift, 4.2 m/s) the jog: before, walking sat halfway
        // into the jog and looked like running in slow motion
        BlendTree Gait(string name, AnimationClip standing, AnimationClip walking, AnimationClip running, float pace)
        {
            var t = new BlendTree { name = name, blendParameter = "Speed", blendType = BlendTreeType.Simple1D, useAutomaticThresholds = false };
            AssetDatabase.AddObjectToAsset(t, ctl);
            if (standing) t.AddChild(standing, 0f);
            if (walking) t.AddChild(walking, 2.0f);
            if (running) t.AddChild(running, 4.2f);
            var ch = t.children;
            for (int i = 0; i < ch.Length; i++) if (ch[i].threshold > 0f) ch[i].timeScale = pace;      // shorter steps come quicker
            t.children = ch;
            return t;
        }
        // Style picks the way of walking: 0 the plain one, then the girly sets (TogetherWalks), each with its own
        // standing pose, walk and run
        ctl.AddParameter("Style", AnimatorControllerParameterType.Float);
        var tree = new BlendTree { name = "Move", blendParameter = "Style", blendType = BlendTreeType.Simple1D, useAutomaticThresholds = false };
        AssetDatabase.AddObjectToAsset(tree, ctl);
        tree.AddChild(Gait("Plain", idle, walk, jog, 1f), 0f);
        for (int k = 0; k < TogetherWalks.Sets.Length; k++)
        {
            string set = TogetherWalks.Sets[k];
            AnimationClip G(string part) => AssetDatabase.LoadAssetAtPath<AnimationClip>($"{TogetherWalks.Dir}/{set}_{part}.anim");
            if (G("walk") == null) { Debug.LogWarning("[Together] no girly walk " + set + " (run TogetherWalks.Build first)"); continue; }
            tree.AddChild(Gait(set, G("idle"), G("walk"), G("run"), TogetherWalks.TimeScale(set)), k + 1f);
        }
        var move = sm.AddState("Move");
        move.motion = tree;
        sm.defaultState = move;

        var seated = sm.AddState("Seated");
        seated.motion = sitIdle != null ? sitIdle : idle;
        AnimatorState down = null, up = null;
        if (sitDown != null) { down = sm.AddState("Sit down"); down.motion = sitDown; }
        if (sitUp != null) { up = sm.AddState("Stand up"); up.motion = sitUp; }

        AnimatorStateTransition T(AnimatorState from, AnimatorState to, bool seatedValue, bool onExit = false)
        {
            var t = from.AddTransition(to);
            t.duration = 0.2f;
            t.hasExitTime = onExit;
            if (onExit) t.exitTime = 0.9f;
            else t.AddCondition(seatedValue ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0, "Seated");
            return t;
        }

        if (down != null) { T(move, down, true); T(down, seated, true, onExit: true); }
        else T(move, seated, true);
        if (up != null) { T(seated, up, false); T(up, move, false, onExit: true); }
        else T(seated, move, false);

        // swimming: treading water, then the stroke, by how fast they go through it
        var tread = Clip("Swim_Idle_Loop"); var stroke = Clip("Swim_Fwd_Loop");
        if (tread != null && stroke != null)
        {
            ctl.AddParameter("SwimSpeed", AnimatorControllerParameterType.Float);
            var st = new BlendTree { name = "Swim", blendParameter = "SwimSpeed", blendType = BlendTreeType.Simple1D, useAutomaticThresholds = false };
            AssetDatabase.AddObjectToAsset(st, ctl);
            st.AddChild(tread, 0.15f); st.AddChild(stroke, 1.1f); st.AddChild(stroke, 2.7f);
            var sc = st.children; sc[2].timeScale = 1.6f; st.children = sc;
            sm.AddState("Swim").motion = st;
        }
        else Debug.LogWarning("[Together] no swimming clips in the library");

        // emotes: the game cross-fades straight into these by name. The ones that last (dancing, crouching, fainting)
        // stay until the player moves; the rest play once and go back to standing.
        (string id, string clip, bool lasts)[] emotes =
        {
            ("dance", "Dance_Loop", true), ("chat_away", "Idle_Talking_Loop", true), ("crouch", "Crouch_Idle_Loop", true),
            ("kneel", "Fixing_Kneeling", true), ("faint", "Death01", true), ("bonk", "Hit_Head", false), ("jump", "Jump_Start", false),
            ("roll", "Roll", false), ("playful_punch", "Punch_Jab", false), ("magic", "Spell_Simple_Shoot", false), ("pick_up", "PickUp_Table", false),
        };
        foreach (var (id, clipName, lasts) in emotes)
        {
            var clip = Clip(clipName);
            if (clip == null) continue;
            var st = sm.AddState("Emote_" + id);
            st.motion = clip;
            if (id == "jump")
            {
                var land = Clip("Jump_Land");
                if (land != null)
                {
                    var ls = sm.AddState("Emote_jump_land");
                    ls.motion = land;
                    var t1 = st.AddTransition(ls); t1.hasExitTime = true; t1.exitTime = 0.9f; t1.duration = 0.1f;
                    var t2 = ls.AddTransition(move); t2.hasExitTime = true; t2.exitTime = 0.85f; t2.duration = 0.25f;
                    continue;
                }
            }
            if (!lasts)
            {
                var back = st.AddTransition(move);
                back.hasExitTime = true;
                back.exitTime = 0.92f;
                back.duration = 0.25f;
            }
        }
        EditorUtility.SetDirty(ctl);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Together] avatar controller: idle={idle?.name} walk={walk?.name} jog={jog?.name} sit={sitIdle?.name} down={sitDown?.name} up={sitUp?.name}");
    }

    /// <summary>The girly walks, then the controller with them in (the library itself is left as imported).</summary>
    public static void Walks()
    {
        TogetherWalks.Build();
        try { BuildController(); }
        catch (System.Exception e) { Debug.LogError("[Together] anims FAILED: " + e); EditorApplication.Exit(1); }
    }

    public static void ImportAndBuild()
    {
        try
        {
            Import();
            BuildController();
        }
        catch (System.Exception e)
        {
            Debug.LogError("[Together] anims FAILED: " + e);
            EditorApplication.Exit(1);
        }
    }
}
