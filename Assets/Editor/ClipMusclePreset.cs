using System;
using System.Collections.Generic;
using UnityEngine;

// Muscle edits used by Tools -> RPG -> Clip Muscle Edit (ClipMuscleEditWindow).
// One preset can be applied to several clips (walk, idle, attack) so they share the same
// look - e.g. ZombieMuscles: arms forward + hunched back.
// Editor-only: the game uses the generated .anim files, never this asset.
[CreateAssetMenu(menuName = "RPG/Clip Muscle Preset", fileName = "ClipMusclePreset")]
public class ClipMusclePreset : ScriptableObject
{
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

    public List<MuscleEdit> edits = new List<MuscleEdit>();


    // Default zombie look (tuned on Zombie_Walk). Unity calls Reset() when the asset is created
    // (Create -> RPG -> Clip Muscle Preset) and from the Inspector's Reset menu; the
    // Clip Muscle Edit window calls it from its "Reset to defaults" button.
    public void Reset()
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
