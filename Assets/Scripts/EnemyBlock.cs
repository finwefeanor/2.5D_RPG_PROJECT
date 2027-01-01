// ============================================================
//  EnemyBlock.cs  -  Assets/Scripts/
//  Optional, on the enemy root next to Enemy (Enemy_3_Knight).
//
//  The enemy raises its shield for a moment and blocks hits from
//  the front. When the block fails it has an OPENING: the shield is
//  down, it can't move, attack or block - time to punish it.
//    Weak knight (Strength 0) - every blocked melee hit opens it: it
//      takes part of the damage and flinches. Against an archer the
//      shield stays up and it comes closer behind it.
//    Strong (Strength > 0) - takes no damage and keeps the shield up
//      until its STRENGTH is used up, then it staggers for longer.
//      A heavy hit costs more (HitImpact.weight = the ability's damage
//      multiplier), a shot from a distance only a part of it. In between
//      it may strike back.
//
//  This decides WHEN the shield is up and what a block does to a
//  hit. Enemy asks it (TakeDamage, Update) and stays the owner of
//  health, stun and movement.
//
//  The Animator needs: Guard (bool), BlockHit (trigger) and
//  Staggered (bool) - KnightAnimationController has them.
// ============================================================
using UnityEngine;

public class EnemyBlock : MonoBehaviour
{
    public enum Opening
    {
        None,      // keeps the shield up
        Flinch,    // short: shield knocked down, back in the fight at once
        Stagger    // long: reels, head down, stars
    }

    [Header("What a block does")]
    [Tooltip("1 = the shield stops the whole hit, 0.5 = half the damage still gets through.")]
    [Range(0f, 1f)]
    public float damageReduction = 0.5f;

    [Tooltip("Width of the protected side in front, in degrees. Hits from outside it land normally.")]
    [Range(0f, 360f)]
    public float frontAngle = 140f;

    [Header("Shield strength")]
    [Tooltip("What the shield can take before it breaks. Light dagger hit 0.5, sword 1, two-handed chop 1.8. " +
             "0 = no strength: every blocked melee hit is an opening.")]
    [Min(0f)]
    public float strength = 0f;
    [Tooltip("Part of that cost for a shot from a distance.")]
    [Range(0f, 1f)]
    public float shotShare = 0.5f;
    [Tooltip("Seconds without a blocked hit until the shield is as strong as new.")]
    public float strengthRefill = 6f;
    [Tooltip("Chance to strike back at once after a blocked melee hit that didn't break the shield.")]
    [Range(0f, 1f)]
    public float counterChance = 0.35f;

    [Header("Opening after a block (punish time)")]
    public Opening opening = Opening.Flinch;
    [Tooltip("Seconds it can't move, attack or block after a blocked hit.")]
    public float openingTime = 0.5f;

    [Header("When it blocks")]
    [Tooltip("Chance to raise the shield after each of its own swings.")]
    [Range(0f, 1f)]
    public float chance = 0.5f;
    [Tooltip("Chance to raise it right after a hit from the front. This is what catches the second hit of a " +
             "fast combo. 0 = it never reacts to being hit.")]
    [Range(0f, 1f)]
    public float chanceWhenHit = 0.5f;
    [Tooltip("Chance to raise it against an arrow or spell that flies at it. Rolled once per shot.")]
    [Range(0f, 1f)]
    public float chanceProjectile = 0.7f;
    [Tooltip("Seconds the shield stays up when nobody hits it.")]
    public float guardTime = 1.2f;
    [Tooltip("Speed while it walks behind the shield towards a target further away than Guard Distance, " +
             "as a share of moveSpeed. 0 = stands.")]
    [Range(0f, 1f)]
    public float walkFactor = 0.7f;
    [Tooltip("Shots it catches keep the shield up, but never longer than this (seconds).")]
    public float longestGuard = 5f;
    [Tooltip("Seconds between two guards.")]
    public float cooldown = 4f;
    [Tooltip("After its own swing it only guards with the target this close (metres, edge to edge).")]
    public float guardDistance = 2f;
    [Tooltip("Seconds until the raised shield really protects (the arm has to come up first).")]
    public float raiseTime = 0.2f;
    [Tooltip("Degrees per second it turns behind the shield. Low = you can run around it.")]
    public float turnSpeed = 150f;

    [Header("Sound")]
    [Tooltip("Shield hit, one at random, through Enemy's get-hit AudioSource.")]
    public AudioClip[] blockClips;
    [Range(0f, 1f)]
    public float blockVolume = 0.8f;

    private static readonly int GuardHash = Animator.StringToHash("Guard");
    private static readonly int BlockHitHash = Animator.StringToHash("BlockHit");

    private const float WishTime = 1f;   // a wish to guard is forgotten after this long
    private const float ReactTime = 0.45f;   // sees a shot this many seconds before it arrives
    private const float ShotWidth = 0.4f;    // metres a shot may pass beside its body and still count
    private static int lastClip = -1;    // shared: a row of knights doesn't sound like one sample

    private Enemy enemy;
    private bool guarding;
    private float raisedAt;       // from here on the shield protects
    private float guardUntil;
    private float lowersAt;       // latest end of this guard
    private float readyAt;        // cooldown over
    private float wishUntil;      // > Time.time = wants to guard as soon as it can
    private bool wishFromHit;     // then the distance doesn't matter (arrows, spells)
    private int lastShot;         // Id of the newest shot it has decided about
    private float used;           // strength lost so far
    private float refillAt;       // from here on none of it is lost any more

    private const float LightHit = 0.5f;   // cost of a hit without a weight (summons)

    // For the bar over its head. 1 = as new.
    public bool HasStrength => strength > 0f;
    public float Strength01 => HasStrength ? Mathf.Clamp01(1f - Used / strength) : 0f;
    private float Used => Time.time < refillAt ? used : 0f;

    void Awake()
    {
        enemy = GetComponent<Enemy>();
    }

    // --- Asked by Enemy ----------------------------------------------------

    // Every frame it is free to act. True = behind the shield: stand still and face the target.
    public bool Tick(float distanceToTarget, ICombatTarget target)
    {
        if (guarding)
        {
            if (Time.time >= guardUntil) Lower(0f);
            return guarding;
        }

        // Not out of a flinch: the arm couldn't follow, and an unseen shield would block.
        if (Time.time < readyAt || !FootSync.IsFree(enemy.animator)) return false;

        if (Time.time < wishUntil && (wishFromHit || distanceToTarget <= guardDistance)) Raise();
        else if (ShotComing(target) && Random.value < chanceProjectile) Raise();
        return guarding;
    }

    // An arrow or spell of its target that will hit it from the front in a moment. Every shot
    // counts once, so the chance isn't rolled again each frame.
    private bool ShotComing(ICombatTarget target)
    {
        bool coming = false;
        int newest = lastShot;
        foreach (ArrowProjectile shot in ArrowProjectile.InFlight)
        {
            if (shot.Id <= lastShot || !ReferenceEquals(shot.Shooter, target)) continue;

            Vector3 way = transform.position - shot.transform.position;
            way.y = 0f;
            Vector3 velocity = shot.Velocity;
            velocity.y = 0f;
            float speed = velocity.magnitude;
            if (speed < 0.1f) continue;

            float ahead = Vector3.Dot(way, velocity / speed);
            if (ahead <= 0f || ahead - enemy.BodyRadius > speed * ReactTime) continue;   // passed / still far away
            newest = Mathf.Max(newest, shot.Id);

            float beside = Mathf.Sqrt(Mathf.Max(0f, way.sqrMagnitude - ahead * ahead));
            if (beside <= enemy.BodyRadius + ShotWidth && InFront(target)) coming = true;
        }
        lastShot = newest;
        return coming;
    }

    // Does the shield catch this hit?
    public bool Catches(ICombatTarget attacker, HitImpact impact)
    {
        return guarding && Time.time >= raisedAt && !impact.ignoresBlock && !enemy.IsStunned && InFront(attacker);
    }

    public int Reduce(int damage) => Mathf.RoundToInt(damage * (1f - damageReduction));

    // No stun and no ice through the shield; the push gets weaker like the damage.
    public HitImpact Soften(HitImpact impact)
    {
        impact.stun = 0f;
        impact.freeze = 0f;
        impact.knockback *= 1f - damageReduction;
        return impact;
    }

    public bool WalksBehindShield => walkFactor > 0f && Time.time >= raisedAt;

    // Does this blocked hit open it?
    private bool Opens(ICombatTarget attacker, HitImpact impact) =>
        HasStrength ? Used + Cost(attacker, impact) >= strength - 0.001f : !IsFar(attacker);

    private float Cost(ICombatTarget attacker, HitImpact impact) =>
        (impact.weight > 0f ? impact.weight : LightHit) * (IsFar(attacker) ? shotShare : 1f);

    // Seconds of stagger this block will cost it (0 = no stagger), for the hit report.
    public float StaggerTime(ICombatTarget attacker, HitImpact impact) =>
        opening == Opening.Stagger && Opens(attacker, impact) ? openingTime : 0f;

    // The shield caught a hit and the enemy lives: recoil, clank, then the opening.
    public void OnBlocked(ICombatTarget attacker, HitImpact impact)
    {
        bool opens = Opens(attacker, impact);
        used = opens ? 0f : Used + Cost(attacker, impact);   // broken = the next one is a new shield
        refillAt = Time.time + strengthRefill;

        if (enemy.animator != null) enemy.animator.SetTrigger(BlockHitHash);
        lastClip = RandomSound.Layer(enemy.enemyGetHitSound, blockClips, blockVolume, lastClip);

        // It holds: the shield stays up for the next hit, or the enemy strikes back.
        if (!opens)
        {
            guardUntil = Mathf.Min(Time.time + guardTime, lowersAt);
            if (!IsFar(attacker) && Random.value < counterChance)
            {
                Lower(-cooldown);   // may come up again right after the swing
                enemy.StrikeBack();
            }
            return;
        }

        if (opening == Opening.None) return;
        Lower(openingTime);
        enemy.OpenUp(openingTime, opening == Opening.Stagger);
    }

    // A swing ended / a hit got through: maybe the shield comes up next.
    public void OnSwingEnded() => Wish(false, chance);

    public void OnHitTaken(ICombatTarget attacker)
    {
        if (InFront(attacker)) Wish(true, chanceWhenHit);
    }

    // Stunned, frozen, shoved, dead: the shield is down, whatever it was doing.
    public void Drop()
    {
        wishUntil = 0f;
        if (guarding) Lower(0f);
    }

    // -----------------------------------------------------------------------

    private void Wish(bool fromHit, float odds)
    {
        if (guarding || Time.time < readyAt || Random.value >= odds) return;
        wishUntil = Time.time + WishTime;
        wishFromHit = fromHit;
    }

    private void Raise()
    {
        guarding = true;
        wishUntil = 0f;
        raisedAt = Time.time + raiseTime;
        guardUntil = Time.time + guardTime;
        lowersAt = Time.time + Mathf.Max(guardTime, longestGuard);
        if (enemy.animator != null) enemy.animator.SetBool(GuardHash, true);
    }

    private void Lower(float extraWait)
    {
        guarding = false;
        readyAt = Time.time + extraWait + cooldown;
        if (enemy.animator != null) enemy.animator.SetBool(GuardHash, false);
    }

    // Shot from a distance, not hit by somebody in front of it.
    public bool IsFar(ICombatTarget attacker)
    {
        if (attacker == null || (attacker as Object) == null || attacker.Root == null) return false;
        Vector3 to = attacker.Root.position - transform.position;
        to.y = 0f;
        return to.magnitude - enemy.BodyRadius - attacker.Radius > guardDistance;
    }

    private bool InFront(ICombatTarget attacker)
    {
        if (attacker == null || (attacker as Object) == null || attacker.Root == null) return false;
        Vector3 to = attacker.Root.position - transform.position;
        to.y = 0f;
        return to.sqrMagnitude < 0.0001f || Vector3.Angle(transform.forward, to) <= frontAngle / 2f;
    }
}
