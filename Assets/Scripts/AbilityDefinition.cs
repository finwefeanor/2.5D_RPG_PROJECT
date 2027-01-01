// ============================================================
//  AbilityDefinition.cs  —  Assets/Scripts/
//
//  ScriptableObject describing ONE attack: which animation
//  plays, how hard it hits, how far it reaches, what it sounds
//  like. Weapons point at one; EquipmentManager falls back to
//  an unarmed one when the right hand is empty.
//
//  Create via: Right-click in Project → Create → RPG → Ability
//
//  Later (progression phase): cooldown, resource cost,
//  requiredLevel, summon prefab.
// ============================================================
using UnityEngine;

public enum AbilityDelivery {Melee, Projectile, Summon}

[CreateAssetMenu(fileName = "NewAbility", menuName = "RPG/Ability")]
public class AbilityDefinition : ScriptableObject
{    

    [Header("Delivery")]
    [Tooltip("What the clip's DealAttackDamage event does. Melee = hit sphere at attackPoint. " +
             "Projectile = spawns projectilePrefab at PlayerAttack.firePoint.")]
    public AbilityDelivery delivery = AbilityDelivery.Melee;


    [Header("Summon (delivery = Summon)")]
    [Tooltip("Prefab with a Summon component. Spawned by PlayerSummons on the contact event.")]
    public Summon summonPrefab;

    [Tooltip("How many appear per cast.")]
    public int summonCount = 2;

    [Tooltip("Seconds each summon stays before it falls apart.")]
    public float summonLifetime = 20f;

    [Tooltip("Cap on living summons. Casting past it removes the oldest first.")]
    public int maxActiveSummons = 4;

    [Tooltip("Metres between summons when they appear side by side in front of the player.")]
    public float summonSpacing = 1.5f;


    [Tooltip("Movement speed factor while this ability's swing is committed (before the hit). " +
             "0 = rooted (melee), 0.3 = slow walk while casting, 1 = free.")]
    [Range(0f, 1f)]
    public float moveWhileAttacking = 0f;


    [Header("Projectile (delivery = Projectile)")]
    public ArrowProjectile projectilePrefab;

        [Tooltip("Metres per second.")]
    public float projectileSpeed = 25f;

    [Tooltip("Metres the projectile flies before it is removed.")]
    public float projectileRange = 15f;

    [Header("Animation")]
    [Tooltip("Written to the Animator's AttackIndex parameter. Must match an Entry " +
                "transition inside Attacks_SubState. 0-9 = 1H / ranged, 10-19 = unarmed.")]
       public int animatorIndex = 0;

    [Tooltip("Playback speed of THIS attack's clip. 1 = as authored, 1.5 = 50% faster. " +
             "Animation Events are normalized, so contact frames scale with it.")]
    [Range(0.25f, 3f)]
    public float animationSpeed = 1f;

    [Tooltip("> 1: the clip loops this many times (whirlwind) and hits on every loop. The clip needs Loop " +
             "Time, and its state's exit time must be the same number. All 0-1 times below then mean the " +
             "whole attack, not one loop.")]
    [Min(1)] public int animationLoops = 1;

    [Tooltip("The clip also owns the legs: no running legs from LegsWhileAttacking while moving (whirlwind).")]
    public bool fullBodyClip = false;

    [Tooltip("Without WASD / stick the player walks toward the clicked enemy or the cursor during this " +
             "attack (whirlwind).")]
    public bool moveTowardAim = false;

    [Header("Hit")]
    [Tooltip("Multiplies PlayerAttack.baseAttackDamage. Unarmed < 1, heavy weapons > 1.")]
    public float damageMultiplier = 1f;

    [Tooltip("Against a shield with strength (strong knights): multiplies what blocking this hit costs it. " +
             "Crossbow 1.5, everything else 1.")]
    public float shieldDamage = 1f;

    [Tooltip("Physical, Fire, Ice, Poison. Decides the target's hurt sound (and later its hit " +
             "VFX / resistances). Fireball = Fire.")]
    public DamageType damageType = DamageType.Physical;

    [Tooltip("Melee only: radius of the hit sphere around PlayerAttack.attackPoint.")]
    public float range = 1.5f;

    [Tooltip("Melee only: full arc in front that is hit, in degrees. 0 = PlayerAttack.meleeHitAngle.")]
    [Range(0f, 360f)]
    public float hitAngle = 0f;

    [Header("Impact (hit feel)")]
    [Tooltip("Seconds the hit enemy's animation freezes (and the player's, for melee) - the " +
             "hit stop. 0.03-0.05 = light hit, 0.08-0.1 = heavy. 0 = none.")]
    [Range(0f, 0.2f)]
    public float hitStop = 0.04f;

    [Tooltip("Camera shake when this attack hits, once per swing (0 = none, 0.15 light, 0.5 heavy). " +
             "Attacks with aoeRadius shake on the contact frame even when nothing is hit (landing thump).")]
    [Range(0f, 1f)]
    public float shake = 0f;

    [Tooltip("Metres each hit enemy slides away from the player. 0 = no push.")]
    public float knockback = 0f;

    [Tooltip("Seconds each hit enemy can't move or attack. A push or stun plays the enemy's Hit_A " +
             "even inside its flinch immunity. 0 = none.")]
    public float stunDuration = 0f;

    [Tooltip("Seconds each hit enemy is frozen solid: can't move or attack, holds its pose under a coat " +
             "of ice. Use this OR stunDuration. Less on enemies with knockbackResist. 0 = none.")]
    public float freezeDuration = 0f;

    [Tooltip("An enemy's raised shield doesn't stop it: ice from the ground, gas... (EnemyBlock).")]
    public bool ignoresBlock = false;

    [Tooltip("Melee only: > 0 = hits every enemy within this radius around the PLAYER, in all " +
             "directions (leap landing), instead of the hit sphere in front. 0 = normal hit.")]
    public float aoeRadius = 0f;

    [Header("VFX (contact frame)")]
    [Tooltip("Spawned when the clip's hit event fires, hit or miss: the slash of a blade, the dust of " +
             "a leap landing, the flash of a cast. Projectiles: at the fire point. Empty = none.")]
    public GameObject contactVfx;

    [Tooltip("Metres above the player's feet (not used by projectiles).")]
    public float contactVfxHeight = 0.9f;

    [Tooltip("Tilt around the facing direction in degrees. 0 = flat cut, -35 = high left to low " +
             "right, -80 = overhead chop.")]
    [Range(-180f, 180f)]
    public float contactVfxRoll = 0f;

    [Tooltip("Turn around the up axis in degrees. 180 = behind the player.")]
    [Range(-180f, 180f)]
    public float contactVfxYaw = 0f;

    [Tooltip("Size of contactVfx. 1 = as built.")]
    public float contactVfxScale = 1f;

    [Tooltip("Ice that runs over the ground around the player (Frost Nova). Its size is aoeRadius, it stays " +
             "for freezeDuration. Empty = none.")]
    public GroundIce groundIce;

    [Tooltip("Projectiles only: size of the projectile (and its collider). 1 = as built.")]
    public float projectileScale = 1f;

    [Tooltip("Summon only: spawned under each creature as it appears.")]
    public GameObject summonVfx;

    [Header("Auto-aim (J / ATTACK button, not the mouse)")]
    [Tooltip("Full cone in degrees around the stick direction (or facing) where the nearest enemy " +
             "is picked. 0 = no auto-aim. Leaps use leapTargetAngle instead.")]
    [Range(0f, 360f)]
    public float aimAssistAngle = 120f;

    [Tooltip("Melee only: metres to the enemy's EDGE. Projectiles use projectileRange.")]
    public float aimAssistRange = 3f;

    [Header("Leap (skills that travel to the target)")]
    [Tooltip("Max leap distance in metres. 0 = not a leap. The leap lands next to the nearest " +
             "enemy inside leapTargetAngle, or goes the full distance when there is none.")]
    public float leapDistance = 0f;

    [Tooltip("Normalized time where the feet leave the ground (JumpChop: 0.14).")]
    [Range(0f, 1f)]
    public float leapFrom = 0.14f;

    [Tooltip("Normalized time where the feet land (JumpChop: 0.52). Keep it before the contact event.")]
    [Range(0f, 1f)]
    public float leapTo = 0.52f;

    [Tooltip("The airborne part plays at animationSpeed for a full-distance leap and faster for a " +
             "shorter one (airtime follows distance). This caps the speed-up, e.g. 3 = at most 3x.")]
    public float leapMaxSpeedUp = 3f;

    [Tooltip("Full cone (degrees) around the input direction (or facing) in which an enemy " +
             "becomes the leap target. 90 = 45 deg left / right.")]
    [Range(0f, 360f)]
    public float leapTargetAngle = 90f;



    [Header("Step (skills that teleport behind the target)")]
    [Tooltip("Max metres to the enemy's EDGE. 0 = not a step. Appears behind the target when the " +
             "swing starts; without a target in reach it steps this far toward the aim. " +
             "Set aimAssistRange to the same value.")]
    public float stepDistance = 0f;

    [Tooltip("Seconds without damage after the step.")]
    public float stepInvulnerableTime = 0.3f;

    [Tooltip("Trail between start and end. Needs a ShadowTrailVfx component.")]
    public ShadowTrailVfx stepVfx;

    [Tooltip("Played on the step. One picked at random.")]
    public AudioClip[] stepSounds;

    [Header("Weapon shown (visual only)")]
    [Tooltip("Model held during this ability when the equipped weapon is not a melee one, e.g. a dagger " +
             "instead of the crossbow. Empty = keep the equipped weapon.")]
    public GameObject swapWeapon;
    public Vector3 swapWeaponRotation;
    public float swapWeaponScale = 1f;

    [Header("Combo")]
    [Tooltip("Attack that follows if the player presses again during this swing. " +
             "Null = no combo. Must use a DIFFERENT clip than this one.")]
    public AbilityDefinition nextInCombo;

    [Tooltip("Normalized time (0-1) from which a press during this swing is remembered. " +
             "Earlier presses are ignored, so mashing from the first frame doesn't chain.")]
    [Range(0f, 1f)]
    public float comboInputOpens = 0.2f;

    [Tooltip("Normalized time (0-1) at which a remembered press starts the next attack. " +
             "Keep it AFTER this clip's contact frame, or this swing's hit is skipped.")]
    [Range(0f, 1f)]
    public float comboChainAt = 0.5f;

    [Header("Cancel window")]
    [Tooltip("Normalized time (0-1) from which a QUEUED attack or skill may cut this clip's " +
             "follow-through. Only after the contact event has fired (the hit always lands). " +
             "1 = never cut, the clip plays to its normal end.")]
    [Range(0f, 1f)]
    public float cancelFrom = 1f;

    [Tooltip("Movement input may cut the swing from here (normalized time, after the hit). " +
         "Usually right after the contact frame. Attacks still use cancelFrom.")]
    [Range(0f, 1f)]
    public float moveCancelFrom = 0.7f;

    [Header("Skill (only used when this ability sits in a class skill slot)")]
    [Tooltip("Name shown on the SKILL button. Empty = \"SKILL\".")]
    public string displayName = "";

    [Tooltip("One or two short sentences for the skill screen.")]
    [TextArea(2, 3)]
    public string description = "";

    [Tooltip("Seconds before the skill can be used again, counted from the press. " +
             "Ignored for weapon / unarmed attacks.")]
    public float cooldown = 0f;

    [Header("Audio")]
    [Tooltip("Played on every swing, hit or miss. One picked at random. Empty = silent swing.")]
    public AudioClip[] swingSounds;

    [Tooltip("Played only when the swing hits something. One picked at random. " +
             "Empty = the attack AudioSource's own clip (currently sword-slice).")]
    public AudioClip[] hitSounds;

    // Random clip from a set, or null if the set is empty.
    public static AudioClip Pick(AudioClip[] clips)
    {
        if (clips == null || clips.Length == 0) return null;
        return clips[Random.Range(0, clips.Length)];
    }

}
