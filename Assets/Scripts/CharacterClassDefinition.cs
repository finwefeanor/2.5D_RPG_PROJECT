// ============================================================
//  CharacterClassDefinition.cs  —  Assets/Scripts/
//
//  ScriptableObject describing ONE playable class: what it
//  looks like, its level-1 stats, and its unarmed attack.
//  Mage / Barbarian / Rogue are just different assets of this
//  type — no "if (class == Mage)" anywhere in code.
//
//  Create via: Right-click in Project → Create → RPG → Character Class
//
//  Phase B: per-level growth (healthPerLevel / damagePerLevel)
//  and skill upgrades unlocked by level (skillUpgrades).
//  PlayerClass reads all of it; the level itself comes from
//  PlayerProgression. Later: resource type (mana / rage / energy),
//  several skills to choose from (skill slots).
// ============================================================
using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "NewClass", menuName = "RPG/Character Class")]
public class CharacterClassDefinition : ScriptableObject
{
    [Header("Identity")]
    public string className = "New Class";
    [TextArea(2, 4)]
    public string description = "";
    public Sprite icon;   // for a future class-select screen

    [Header("Visual")]
    [Tooltip("Visual prefab spawned as the Player's child. Its root needs CharacterVisual, " +
             "Animator, CharacterMotor and PlayerAnimationEventRelay. " +
             "Null = keep whatever visual is already inside the Player prefab.")]
    public CharacterVisual visualPrefab;

    [Header("Base stats (level 1)")]
    public int maxHealth = 30;
    public int baseAttackDamage = 10;

    [Tooltip("Multiplies every ability's animationSpeed. 1 = normal.")]
    [Range(0.25f, 3f)]
    public float attackSpeed = 1f;

    public float moveSpeed = 5f;

    [Header("Combat")]
    [Tooltip("Attack used when the right hand is empty.")]
    public AbilityDefinition unarmedAttack;

    [Tooltip("Class skill at level 1 (right mouse / Q / SKILL button). Works with any weapon. " +
             "Uses the ability's cooldown and displayName. Null = this class has no skill yet.")]
    public AbilityDefinition skill;

    [Tooltip("DASH button (Space on PC): Barbarian charge, Rogue roll, Mage blink. Null = no dash.")]
    public DashDefinition dash;

    [Header("Growth per level (Phase B)")]
    [Tooltip("Max health added per level above 1.")]
    public int healthPerLevel = 3;
    [Tooltip("Attack damage added per level above 1 (rounded to a whole number).")]
    public float damagePerLevel = 1f;

    [Serializable]
    public class SkillUpgrade
    {
        [Min(2)] public int level = 3;
        [Tooltip("Replaces the skill from this level on, e.g. Skill_Leap_2.")]
        public AbilityDefinition ability;
    }

    [Tooltip("Stronger versions of the skill, unlocked by level. The highest unlocked one is used.")]
    public List<SkillUpgrade> skillUpgrades = new List<SkillUpgrade>();

    public int MaxHealthAt(int level) => maxHealth + healthPerLevel * Mathf.Max(0, level - 1);

    public int DamageAt(int level) =>
        baseAttackDamage + Mathf.RoundToInt(damagePerLevel * Mathf.Max(0, level - 1));

    // The skill for this level: the highest unlocked upgrade, else the base skill.
    public AbilityDefinition SkillAt(int level)
    {
        AbilityDefinition best = skill;
        int bestLevel = 1;
        foreach (SkillUpgrade u in skillUpgrades)
        {
            if (u == null || u.ability == null) continue;
            if (u.level <= level && u.level >= bestLevel)
            {
                best = u.ability;
                bestLevel = u.level;
            }
        }
        return best;
    }
}
