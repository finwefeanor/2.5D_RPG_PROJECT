// ============================================================
//  HitImpact.cs  -  Assets/Scripts/
//
//  What a hit does BEYOND its damage (C3): hit stop, push, stun,
//  freeze (ice).
//  The numbers live on the AbilityDefinition (data); HitImpact
//  is just the bundle that travels with the hit:
//    PlayerAttack / ArrowProjectile -> Enemy.TakeDamage(.., impact)
//    PlayerDash (Barbarian shove)   -> Enemy.Shove(.., impact)
//  Enemy decides what it means for itself (knockback resist,
//  flinch) and reports every hit through GameEvents.OnEnemyDamaged
//  as an EnemyDamageReport, which CombatFeedback turns into
//  damage numbers, hit sparks and the hit stop.
// ============================================================
using System;
using UnityEngine;

[Serializable]
public struct HitImpact
{
    [Tooltip("Seconds the victim's animation freezes on the hit (hit stop).")]
    public float hitStop;

    [Tooltip("Metres the victim slides away from the attacker.")]
    public float knockback;

    [Tooltip("Seconds the victim can't move or attack.")]
    public float stun;

    [Tooltip("Seconds the victim is frozen solid (ice): a stun that also holds the pose.")]
    public float freeze;

    [Tooltip("A raised shield doesn't help against it (EnemyBlock).")]
    public bool ignoresBlock;

    [Tooltip("How much shield strength it costs to block it (EnemyBlock). 0 = a light hit.")]
    public float weight;

    public static HitImpact None => default;

    // Pushes, stuns or freezes: shown bigger; a push / stun plays Hit_A even inside the flinch immunity.
    public bool IsHeavy => knockback > 0f || stun > 0f || freeze > 0f;

    public static HitImpact From(AbilityDefinition a)
    {
        if (a == null) return default;
        return new HitImpact
        {
            hitStop = a.hitStop,
            knockback = a.knockback,
            stun = a.stunDuration,
            freeze = a.freezeDuration,
            ignoresBlock = a.ignoresBlock,
            weight = a.damageMultiplier * a.shieldDamage
        };
    }
}

// One hit on one enemy, for whoever shows it (CombatFeedback). damage 0 = a shove.
public struct EnemyDamageReport
{
    public Enemy enemy;
    public int damage;
    public DamageType type;
    public HitImpact impact;
    public Vector3 pushDirection;   // flat, unit length, away from the attacker
    public bool byPlayer;           // false = a summon / unknown source (smaller number)
    public bool killed;
    public bool blocked;            // caught by a shield; damage = what still got through
    public float stagger;           // seconds it staggers because of the block, 0 = not at all
}
