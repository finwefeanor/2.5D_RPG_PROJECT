using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// RPG Scene Builder -> Set Up Dash Animations
// One click, safe to run again. Prepares the player Animator for the DASH (Phase C):
//  1. Rig_Medium_MovementAdvanced.fbx -> Humanoid (avatar mapping copied from
//     Rig_Medium_CombatMelee, same rig), Dodge_* clips with root motion baked into the pose.
//  2. MageAnimationController (shared by all three player classes):
//     - parameters Dash (trigger) and DashSpeed (float, 1),
//     - a "Dash" state in the Base Layer playing Dodge_Forward at DashSpeed, with the
//       PlayerDashState behaviour (the animation is the dash's clock),
//     - Any State -> Dash on the Dash trigger (cuts attacks), Dash -> Locomotion at the end.
//  3. Faster running: the Locomotion blend trees (Base Layer + LegsWhileAttacking) get a
//     Running_A row at 7.5 m/s, so the faster classes (up to 7 m/s) don't slide their feet.
// Unity writes the FBX import settings and the controller (no hand-written YAML).
public static class DashAnimationSetup
{
    private const string AnimFolder = "Assets/KayKit_Assets/KayKit_Character_Animations_1.1/Animations/fbx/Rig_Medium/";
    private const string MovementFbx = AnimFolder + "Rig_Medium_MovementAdvanced.fbx";
    private const string MeleeFbx = AnimFolder + "Rig_Medium_CombatMelee.fbx";
    private const string ControllerPath = "Assets/Animators/MageAnimationController.controller";
    private const string DashClip = "Dodge_Forward";
    private const float FastRow = 7.5f;

    [MenuItem("RPG Scene Builder/Set Up Dash Animations", false, 30)]
    private static void Run()
    {
        if (!MakeHumanoid()) return;

        AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(MovementFbx).OfType<AnimationClip>()
            .FirstOrDefault(c => c.name == DashClip);
        if (clip == null || !clip.isHumanMotion)
        {
            Debug.LogError("Dash setup: " + DashClip + " not found as a Humanoid clip in " + MovementFbx);
            return;
        }

        AnimatorController ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (ac == null)
        {
            Debug.LogError("Dash setup: no controller at " + ControllerPath);
            return;
        }

        AddParameter(ac, "Dash", AnimatorControllerParameterType.Trigger);
        AddParameter(ac, "DashSpeed", AnimatorControllerParameterType.Float, 1f);
        AddDashState(ac, clip);
        int rows = AddFastRunRows(ac);

        EditorUtility.SetDirty(ac);
        AssetDatabase.SaveAssets();
        Debug.Log("Dash setup: done (Dash state ready, " + rows + " blend tree(s) got a " + FastRow + " m/s row).");
    }

    // -- 1. Humanoid import --------------------------------------------

    private static bool MakeHumanoid()
    {
        var mi = AssetImporter.GetAtPath(MovementFbx) as ModelImporter;
        var melee = AssetImporter.GetAtPath(MeleeFbx) as ModelImporter;
        if (mi == null || melee == null)
        {
            Debug.LogError("Dash setup: FBX not found (" + MovementFbx + " / " + MeleeFbx + ")");
            return false;
        }

        bool changed = false;
        if (mi.animationType != ModelImporterAnimationType.Human)
        {
            mi.animationType = ModelImporterAnimationType.Human;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.humanDescription = melee.humanDescription;   // same KayKit Rig_Medium skeleton
            changed = true;
        }

        // Dodge clips: the body must stay over the capsule (PlayerController moves it).
        ModelImporterClipAnimation[] clips = mi.clipAnimations;
        if (clips == null || clips.Length == 0) clips = mi.defaultClipAnimations;
        foreach (ModelImporterClipAnimation c in clips)
        {
            if (!c.name.StartsWith("Dodge_")) continue;
            if (c.lockRootRotation && c.lockRootHeightY && c.lockRootPositionXZ) continue;
            c.lockRootRotation = true;
            c.lockRootHeightY = true;
            c.lockRootPositionXZ = true;
            c.loopTime = false;
            changed = true;
        }
        mi.clipAnimations = clips;

        if (changed) mi.SaveAndReimport();
        return true;
    }

    // -- 2. Dash state -------------------------------------------------

    private static void AddParameter(AnimatorController ac, string name, AnimatorControllerParameterType type,
                                     float defaultFloat = 0f)
    {
        if (ac.parameters.Any(p => p.name == name)) return;
        ac.AddParameter(new AnimatorControllerParameter { name = name, type = type, defaultFloat = defaultFloat });
    }

    private static void AddDashState(AnimatorController ac, AnimationClip clip)
    {
        AnimatorStateMachine sm = ac.layers[0].stateMachine;

        AnimatorState dash = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == "Dash");
        if (dash == null) dash = sm.AddState("Dash", new Vector3(520f, 360f, 0f));
        dash.motion = clip;
        dash.speedParameterActive = true;
        dash.speedParameter = "DashSpeed";
        dash.writeDefaultValues = true;
        if (!dash.behaviours.OfType<PlayerDashState>().Any()) dash.AddStateMachineBehaviour<PlayerDashState>();

        // Any State -> Dash (cuts attacks; never blocked by an exit time).
        AnimatorStateTransition enter = sm.anyStateTransitions.FirstOrDefault(t => t.destinationState == dash);
        if (enter == null) enter = sm.AddAnyStateTransition(dash);
        enter.conditions = new AnimatorCondition[0];
        enter.AddCondition(AnimatorConditionMode.If, 0f, "Dash");
        enter.hasExitTime = false;
        enter.duration = 0.05f;
        enter.canTransitionToSelf = false;

        // Dash -> Locomotion when the clip is done.
        AnimatorState loco = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == "Locomotion");
        if (loco == null)
        {
            Debug.LogWarning("Dash setup: no 'Locomotion' state in the Base Layer - add Dash -> Locomotion by hand.");
            return;
        }
        AnimatorStateTransition exit = dash.transitions.FirstOrDefault(t => t.destinationState == loco);
        if (exit == null) exit = dash.AddTransition(loco);
        exit.hasExitTime = true;
        exit.exitTime = 0.9f;
        exit.duration = 0.1f;
    }

    // -- 3. Faster running row ------------------------------------------

    private static int AddFastRunRows(AnimatorController ac)
    {
        int changed = 0;
        foreach (BlendTree tree in AllBlendTrees(ac))
        {
            ChildMotion[] children = tree.children;
            if (children.Length == 0 || children.Any(c => c.threshold >= FastRow - 0.1f)) continue;

            // The fastest existing row (Running_A at 6) sets the clip and its speed per m/s.
            ChildMotion fastest = children.OrderBy(c => c.threshold).Last();
            if (fastest.threshold < 4f || fastest.motion == null) continue;   // not a run tree

            var list = new List<ChildMotion>(children)
            {
                new ChildMotion
                {
                    motion = fastest.motion,
                    threshold = FastRow,
                    timeScale = fastest.timeScale * FastRow / fastest.threshold,
                    directBlendParameter = fastest.directBlendParameter,
                    position = fastest.position
                }
            };
            tree.children = list.ToArray();
            EditorUtility.SetDirty(tree);
            changed++;
        }
        return changed;
    }

    private static IEnumerable<BlendTree> AllBlendTrees(AnimatorController ac)
    {
        foreach (AnimatorControllerLayer layer in ac.layers)
            foreach (BlendTree t in TreesIn(layer.stateMachine))
                yield return t;
    }

    private static IEnumerable<BlendTree> TreesIn(AnimatorStateMachine sm)
    {
        foreach (ChildAnimatorState s in sm.states)
            if (s.state.motion is BlendTree bt) yield return bt;
        foreach (ChildAnimatorStateMachine sub in sm.stateMachines)
            foreach (BlendTree bt in TreesIn(sub.stateMachine))
                yield return bt;
    }
}
