using System;
using System.Collections.Generic;
using UnityEngine;

// A RECIPE for Tools -> RPG -> Clip Muscle Edit (ClipMuscleEditWindow):
// source clip + muscle edits + output settings. One preset = one generated clip,
// e.g. ZombieMuscles_Walk = Skeletons_Walking + zombie arms -> Zombie_Walk.anim.
// Picking the preset in the window fills in everything, so re-saving a clip later is one click.
// Editor-only: the game uses the generated .anim files, never this asset.
[CreateAssetMenu(menuName = "RPG/Clip Muscle Preset", fileName = "ClipMusclePreset")]
public class ClipMusclePreset : ScriptableObject
{
    public enum LoopMode
    {
        FromSource,   // the source clip's own setting (FBX import settings)
        Loop,         // always loop (e.g. an idle made from a non-looping clip)
        NoLoop        // never loop
    }

    [Serializable]
    public class MuscleEdit
    {
        [Tooltip("Humanoid muscle name, e.g. 'Left Arm Front-Back' (see HumanTrait.MuscleName).")]
        public string muscle = "Left Arm Front-Back";

        [Tooltip("Apply the same edit to the Left / Right counterpart too (arms, legs, shoulders...).")]
        public bool bothSides = true;

        [Tooltip("Added to the muscle on every frame. Muscles are normalized, about -1..1.")]
        public float offset = 0f;

        [Tooltip("Multiplies the clip's own motion of this muscle. 1 = unchanged, >1 = exaggerated.")]
        public float scale = 1f;
    }

    [Header("Recipe")]
    [Tooltip("The ORIGINAL clip (e.g. Skeletons_Walking inside its FBX). Never a clip made by this tool.")]
    public AnimationClip sourceClip;

    [Tooltip("File name of the generated clip, without .anim (e.g. Zombie_Walk).")]
    public string outputName = "";

    [Tooltip("FromSource = the FBX clip's Loop Time. Loop / NoLoop override it.")]
    public LoopMode loop = LoopMode.FromSource;

    [Tooltip("Replace PlayAttackSound + DealAttackDamage with one pair at contactTime.")]
    public bool writeAttackEvents;

    [Tooltip("Normalized time (0..1) of the hit, like the Attack Events tool.")]
    [Range(0f, 1f)]
    public float contactTime = 0.43f;

    [Header("Muscle edits")]
    public List<MuscleEdit> edits = new List<MuscleEdit>();

    // Unity calls Reset() when the asset is created (Create -> RPG -> Clip Muscle Preset)
    // and from the Inspector's Reset menu.
    public void Reset()
    {
        ResetEdits();
    }

    // Default zombie look (tuned on Zombie_Walk). The window's "Reset to defaults" button
    // calls this; it leaves the recipe (source / output / events) alone.
    public void ResetEdits()
    {
        edits = new List<MuscleEdit>
        {
            new MuscleEdit { muscle = "Left Arm Down-Up",     bothSides = true,  offset = 0.22f,  scale = 0.89f },
            new MuscleEdit { muscle = "Left Arm Front-Back",  bothSides = true,  offset = -0.88f, scale = 0.65f },
            new MuscleEdit { muscle = "Left Forearm Stretch", bothSides = true,  offset = 0.74f,  scale = 1f },
            new MuscleEdit { muscle = "Spine Front-Back",     bothSides = false, offset = 0.2f,   scale = 1f },
            new MuscleEdit { muscle = "Head Nod Down-Up",     bothSides = false, offset = 0f,     scale = 1f },
        };
    }
}
