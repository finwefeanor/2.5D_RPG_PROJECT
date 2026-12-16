// ============================================================
//  ProgressionDefinition.cs  -  Assets/Scripts/
//
//  ScriptableObject: the XP curve, the level cap and the
//  level-up feedback, shared by every class. Per-class growth
//  (HP / damage per level, skill upgrades) lives on
//  CharacterClassDefinition.
//
//  Create via: Create -> RPG -> Progression
// ============================================================
using UnityEngine;

[CreateAssetMenu(fileName = "Progression", menuName = "RPG/Progression")]
public class ProgressionDefinition : ScriptableObject
{
    [Header("XP curve: XP needed to go from level L to L+1 = xpBase * L ^ xpExponent")]
    public int maxLevel = 10;
    public float xpBase = 100f;
    public float xpExponent = 1.5f;

    [Header("Level-up feedback")]
    [Tooltip("Spawned on the player at level-up and destroyed after vfxLifetime.")]
    public GameObject levelUpVfx;
    public float vfxLifetime = 2.5f;
    public AudioClip levelUpSound;
    [Range(0f, 1f)] public float levelUpVolume = 0.8f;

    // 100, 283, 520, 800, 1118, ... with the defaults. 0 at the level cap.
    public int XpToNext(int level)
    {
        if (level >= maxLevel) return 0;
        return Mathf.Max(1, Mathf.RoundToInt(xpBase * Mathf.Pow(Mathf.Max(1, level), xpExponent)));
    }
}
