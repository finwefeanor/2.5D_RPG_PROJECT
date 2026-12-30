using UnityEngine;
using UnityEngine.AI;

// The Mage's summoned skeleton. Spawned by PlayerSummons; runs SummonAnimationController
// through the same AnimationEventRelay + EnemyAttackState as Enemy (ICombatAnimationReceiver).
//   awakening -> does nothing until the rise clip ends (SummonAwakenState on that state)
//   no target -> stand near the player; follow once the player walks away
//   target    -> nearest living Enemy near this summon AND near the player (leash)
//   in range  -> stop, face it, swing. Damage lands on the clip's contact event.
// Enemies can attack it (ICombatTarget). It leaves when killed or when its time is up.
public class Summon : MonoBehaviour, ICombatAnimationReceiver, ICombatTarget
{

    [Header("Follow")]
    [Tooltip("Start following when the player is further than this (metres).")]
    public float followDistance = 3f;

    [Tooltip("Radius of the ring around the player where idle summons stand. One slot each.")]
    public float followRadius = 1.8f;

    [Tooltip("Agent speed. The player runs at 5, so keep it close or summons fall behind.")]
    public float moveSpeed = 4.5f;

    public float turnSpeed = 360f;

    [Tooltip("Metres per second the move clip's feet cover at playback speed 1. Running_A: ~3.3, " +
             "Skeletons_Walking: ~0.7 (it limps, so it slides at any speed). The clip plays faster / " +
             "slower so the feet match the agent's real speed. Another clip = another value.")]
    public float walkAnimSpeed = 3.3f;

    [Header("Awaken")]
    [Tooltip("Safety net only. The AI waits for the rise clip to end (SummonAwakenState). If the " +
             "controller has no awaken state, the AI starts after this many seconds anyway.")]
    public float awakenTimeout = 4f;

    [Header("Targeting")]
    [Tooltip("Enemies further than this from the summon are not noticed.")]
    public float aggroRange = 8f;



    [Tooltip("Enemies further than this from the PLAYER are ignored or dropped, so summons stay close.")]
    public float leashRange = 12f;

    [Tooltip("Seconds between target searches while idle. Not every frame - cheaper on phones.")]
    public float retargetInterval = 0.3f;

    [Tooltip("Layer the enemies are on. Set to Enemy.")]
    public LayerMask enemyLayer;

    [Header("Combat")]
    [Tooltip("Edge-to-edge distance at which it starts swinging (same meaning as Enemy.attackRange).")]
    public float attackRange = 0.4f;
    public int attackIndex = 0;
    public float attackRecovery = 0.4f;
    [Range(0f, 360f)] public float attackAngle = 60f;
    [Range(0f, 360f)] public float hitAngle = 120f;
    public float dodgeMargin = 0.5f;

    [Header("Despawn")]
    [Tooltip("Seconds the death clip plays before the object is removed.")]
    public float despawnDelay = 2.5f;


    [Header("Health")]
    [Tooltip("Enemies hit for 1-2 (boss 2), so 15 survives roughly 8-15 swings.")]
    public int maxHealth = 15;

    [Tooltip("After a flinch, further hits still deal damage but don't restart Hit_A for this long. " +
             "Stops a crowd from stun-locking the summon. 0 = flinch on every hit.")]
    public float flinchImmunity = 1.2f;

    [Tooltip("Never play Hit_A, only take damage.")]
    public bool neverFlinch = false;

    [Header("Audio")]
    [Tooltip("Plays the hurt clips (Hit_A's PlayHitSound event).")]
    public AudioSource getHitSound;

    [Tooltip("One picked at random per flinch. Empty = getHitSound's own clip.")]
    public AudioClip[] getHitClips;

    [Range(0f, 0.3f)]
    public float getHitPitchVariation = 0.1f;

    [Tooltip("Played when the summon falls apart (killed, lifetime over, or pushed out by the cap).")]
    public AudioSource dieSound;

    [Tooltip("Death sounds, one picked at random and played through dieSound. "
             + "Empty = dieSound's own clip.")]
    public AudioClip[] dieClips;

    [Range(0f, 0.3f)]
    public float diePitchVariation = 0.08f;


    [Tooltip("Swing (air) sounds, one per swing, hit or miss. Empty = silent.")]
    public AudioClip[] attackSwingClips;

    [Range(0f, 1f)]
    public float attackSwingVolume = 0.25f;

    [Tooltip("Impact sounds, only when the swing really hits. Empty = silent.")]
    public AudioClip[] attackHitClips;

    [Tooltip("Random pitch offset per swing (+/-).")]
    [Range(0f, 0.3f)]
    public float attackPitchVariation = 0.08f;

    [Header("Refs (inside this prefab)")]
    public Animator animator;
    public AudioSource attackSound;

    public int Slot { get; private set; }   // follow position around the player, from PlayerSummons

    private PlayerSummons owner;
    private Transform playerTransform;
    private NavMeshAgent agent;
    private readonly HillPace hill = new HillPace();   // slower uphill
    private int damage;
    private float despawnTime;
    private float bodyRadius;

    private int health;
    private float nextFlinchTime;

    // Shared by all summons: no clip twice in a row across the whole group.
    private static int lastHitClip = -1;
    private static int lastDieClip = -1;
    private static int lastSwingClip = -1;
    private static int lastImpactClip = -1;

    private Enemy target;
    private float targetRadius;
    private float nextRetargetTime;
    private float nextAttackTime;
    private bool isAttacking;        // set by EnemyAttackState, not by us
    private bool following;
    private bool leaving;            // lifetime over or despawned: playing the death clip
    private bool hasDestination;
    private Vector3 lastDestination;
    private bool awake;              // false while the rise clip plays - set by SummonAwakenState
    private float awakenDeadline;    // safety net, see awakenTimeout


    private static readonly int IsMovingHash    = Animator.StringToHash("isMoving");
    private static readonly int AttackHash      = Animator.StringToHash("Attack");
    private static readonly int AttackIndexHash = Animator.StringToHash("AttackIndex");
    private static readonly int DeathHash       = Animator.StringToHash("Death");
    private static readonly int IsDeadHash      = Animator.StringToHash("isDead");
    private static readonly int HitHash         = Animator.StringToHash("Hit");
    private static readonly int WalkSpeedHash   = Animator.StringToHash("WalkSpeed");

    

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        bodyRadius = WorldRadius(this);
        if (animator == null) animator = GetComponentInChildren<Animator>();
        health = maxHealth;
        awakenDeadline = Time.time + awakenTimeout;
    }

    void Start()
    {
        if (agent != null)
        {
            agent.speed        = moveSpeed;
            agent.angularSpeed = turnSpeed;
            agent.autoBraking  = true;
            agent.stoppingDistance = 0.1f;   // Update stops it at attackRange (edge distance) itself
        }
    }

      // Called by PlayerSummons right after Instantiate (after Awake, before Start).
    public void Init(PlayerSummons owner, int damage, float lifetime, int slot)
    {
        this.owner = owner;
        this.damage = damage;
        this.despawnTime = Time.time + lifetime;
        this.Slot = slot;
        this.playerTransform = owner.transform;
    }

    void Update()
    {
        if (leaving) return;
        if (Time.time >= despawnTime || playerTransform == null)
        {
            Despawn();   // lifetime over (or the player is gone)
            return;
        }

        // Still getting up from the floor: no moving, no targeting. The rise clip is the clock.
        if (!awake)
        {
            if (Time.time < awakenDeadline) return;
            awake = true;   // controller without an awaken state - start anyway
        }

        UpdateWalkAnimSpeed();
        hill.Track(transform.position);

        // While the swing is playing, the animation is in charge.
        if (isAttacking) return;

        // Keep the current target until it dies or leaves the leash; search only when idle.
        if (target != null && !IsValidTarget(target)) target = null;
        if (target == null && Time.time >= nextRetargetTime)
        {
            nextRetargetTime = Time.time + retargetInterval;
            FindTarget();
        }


        if (target != null)
        {
            following = false;
            if (EdgeDistanceTo(target.transform, targetRadius) <= attackRange) TickAttack();
            else MoveTo(target.transform.position);
        }
        else
        {
            TickFollow();
        }
    }

    // ---------------------------------------------------------------------
    // Targeting
    // ---------------------------------------------------------------------

    private bool IsValidTarget(Enemy e)
    {
        if (e == null || e.IsDead) return false;
        return FlatSqrDistance(e.transform.position, playerTransform.position) <= leashRange * leashRange;
    }

    private void FindTarget()
    {
        Collider[] hits = Physics.OverlapSphere(transform.position, aggroRange, enemyLayer,
        QueryTriggerInteraction.Ignore);
        Enemy best = null;
        float bestSqr = float.MaxValue;

        foreach (Collider c in hits)
        {
            Enemy e = c.GetComponentInParent<Enemy>();
            if (!IsValidTarget(e)) continue;

            float sqr = FlatSqrDistance(e.transform.position, transform.position);
            if (sqr < bestSqr)
            {
                bestSqr = sqr;
                best = e;
            }
        }

        target = best;
        targetRadius = best != null ? WorldRadius(best) : 0f;
    }

    // ---------------------------------------------------------------------
    // Behaviour ticks
    // ---------------------------------------------------------------------

    private void TickAttack()
    {
        StopMoving();
        Vector3 dir = Flat(target.transform.position - transform.position);
        FaceDirection(dir);

        if (Time.time < nextAttackTime || animator == null) return;
        if (dir.sqrMagnitude > 0.0001f && Vector3.Angle(transform.forward, dir) > attackAngle / 2f) return;

        animator.SetInteger(AttackIndexHash, attackIndex);
        animator.SetTrigger(AttackHash);
        // NO damage, NO sound, NO timer here - the animation handles all three.
    }

    // Stand still until the player is followDistance away, then walk to this summon's slot.
    private void TickFollow()
    {
        float toPlayer = Mathf.Sqrt(FlatSqrDistance(transform.position, playerTransform.position));
        if (!following && toPlayer > followDistance) following = true;
        if (!following)
        {
            StopMoving();
            return;
        }

        Vector3 slot = SlotPosition();
        MoveTo(slot);

        if (ArrivedAt(slot))
        {
            following = false;
            StopMoving();
        }
    }

    // 4 slots on the diagonals around the player; slots 4+ go on a wider, rotated ring.
    // World-fixed angles: summons don't reshuffle every time the player turns.
    private Vector3 SlotPosition()
    {
        int ring = Slot / 4;
        float angle = 45f + Slot * 90f + ring * 45f;
        float radius = followRadius * (1f + ring * 0.6f);
        return playerTransform.position + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * radius;
    }

    // Close to the slot, or as close as the NavMesh allows (slot inside a wall).
    private bool ArrivedAt(Vector3 point)
    {
        if (FlatSqrDistance(transform.position, point) <= 0.3f * 0.3f) return true;
        return agent != null && agent.isOnNavMesh && hasDestination && !agent.pathPending &&
               agent.remainingDistance <= agent.stoppingDistance + 0.2f;
    }

    // ---------------------------------------------------------------------
    // Movement
    // ---------------------------------------------------------------------

    private void MoveTo(Vector3 destination)
    {
        if (agent == null || !agent.isOnNavMesh) return;

        agent.isStopped = false;
        // Re-path only when the goal moved noticeably: cheaper, and pathPending can settle.
        if (!hasDestination || (destination - lastDestination).sqrMagnitude > 0.25f)
        {
            agent.SetDestination(destination);
            lastDestination = destination;
            hasDestination = true;
        }
        // Only as fast as the legs show, like Enemy: slower while turning and while the run blends in.
        agent.speed = FootSync.Speed(animator, agent, moveSpeed * hill.Factor);
        SetMoving(FootSync.ForwardSpeed(agent) > 0.15f);
    }

    private void StopMoving()
    {
        if (agent != null && agent.isOnNavMesh)
        {
            agent.isStopped = true;
            agent.ResetPath();
            agent.velocity  = Vector3.zero;   // halt now - no sliding into the player
        }
        hasDestination = false;
        SetMoving(false);

    }

    private void SetMoving(bool moving)
    {
        if (animator != null) animator.SetBool(IsMovingHash, moving);
    }

    // Feet match the ground: walk playback speed = real speed / clip speed. Uses the
    // agent's actual velocity, so acceleration and braking match too. Clamped so a
    // nearly stopped agent doesn't freeze the clip and a fast one doesn't look frantic.
    private void UpdateWalkAnimSpeed()
    {
        if (animator == null || agent == null || !agent.enabled) return;

        animator.SetFloat(WalkSpeedHash,
                          FootSync.Playback(animator, FootSync.ForwardSpeed(agent), walkAnimSpeed, 0.5f, 3f));
    }

    // Called by SummonAwakenState when the rise clip's state is left (normally into Idle;
    // a hit that interrupts the rise also ends it).
    public void OnAwakened()
    {
        awake = true;
    }

    private void FaceDirection(Vector3 dir)
    {
        if (dir.sqrMagnitude < 0.0001f) return;
        transform.rotation = Quaternion.RotateTowards(
            transform.rotation, Quaternion.LookRotation(dir), turnSpeed * Time.deltaTime);
    }

    // ---------------------------------------------------------------------
    // ICombatAnimationReceiver (EnemyAttackState + AnimationEventRelay)
    // ---------------------------------------------------------------------

    public Transform Root => transform;
    public float Radius => bodyRadius;   // computed once in Awake
    public bool IsAlive => !leaving;     // dying / despawning: enemies drop it at once

        // Same rules as Enemy.TakeDamage: damage always lands, the FLINCH is rate-limited.
    // No armour and no UI event. At 0 the summon falls apart through the normal Despawn.
    public bool TakeDamage(int damage)
    {
        if (leaving) return false;

        health -= damage;
        if (health <= 0)
        {
            Despawn();
            return true;
        }

        // Hit_A interrupts a swing: EnemyAttackState's OnStateExit clears isAttacking.
        if (!neverFlinch && Time.time >= nextFlinchTime && animator != null)
        {
            animator.SetTrigger(HitHash);
            nextFlinchTime = Time.time + flinchImmunity;
        }
        return true;
    }

    

    public void OnAttackAnimationStart()
    {
        isAttacking = true;
    }

    public void OnAttackAnimationEnd()
    {
        isAttacking = false;
        nextAttackTime = Time.time + attackRecovery;   // clock starts when the swing ENDS
    }

    // Contact frame. Same miss rules as Enemy: the target can step out of a committed swing.
    public void DealAttackDamage()
    {
        if (leaving || target == null || target.IsDead) return;
        if (EdgeDistanceTo(target.transform, targetRadius) > attackRange + dodgeMargin) return;

        Vector3 dir = Flat(target.transform.position - transform.position);
        if (dir.sqrMagnitude > 0.0001f && Vector3.Angle(transform.forward, dir) > hitAngle / 2f) return;

        target.TakeDamage(damage, DamageType.Physical, this);   // "this" = the enemy turns on the summon
        PlayAttackHitSound();
    }

    // Contact frame: the air sound only, hit or miss.
    public void PlayAttackSound()
    {
        if (attackSound == null) return;
        attackSound.pitch = 1f + UnityEngine.Random.Range(-attackPitchVariation, attackPitchVariation);
        lastSwingClip = RandomSound.Layer(attackSound, attackSwingClips, attackSwingVolume, lastSwingClip);
    }

    // Impact, from DealAttackDamage when the hit landed. Same frame as the swing, same pitch.
    private void PlayAttackHitSound()
    {
        lastImpactClip = RandomSound.Layer(attackSound, attackHitClips, 1f, lastImpactClip);
    }

    // Hit_A's flinch frame (shared clip), relayed by AnimationEventRelay.
    public void PlayHitSound()
    {
        lastHitClip = RandomSound.Play(getHitSound, getHitClips, getHitPitchVariation, lastHitClip);
    }

    // ---------------------------------------------------------------------
    // Leaving
    // ---------------------------------------------------------------------

    // Lifetime over, cap pushed it out, or the player died. Plays the death clip, then removed.
    public void Despawn()
    {
        if (leaving) return;
        leaving = true;

        if (owner != null) owner.Remove(this);   // frees its slot and cap place right away
        lastDieClip = RandomSound.Play(dieSound, dieClips, diePitchVariation, lastDieClip);
        StopMoving();
        if (agent != null) agent.enabled = false;
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;

        if (animator != null)
        {
            animator.SetBool(IsDeadHash, true);
            animator.SetTrigger(DeathHash);
        }
        Destroy(gameObject, despawnDelay);
    }

    // ---------------------------------------------------------------------
    // Helpers
    // ---------------------------------------------------------------------
    private float EdgeDistanceTo(Transform other, float otherRadius)
    {
        return Mathf.Sqrt(FlatSqrDistance(transform.position, other.position)) - bodyRadius - otherRadius;
    }


    private static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v;
    }

    private static float FlatSqrDistance(Vector3 a, Vector3 b) => Flat(a - b).sqrMagnitude;

    private static float WorldRadius(Component c)
    {
        CapsuleCollider capsule = c.GetComponent<CapsuleCollider>();
        if (capsule == null) return 0f;
        Vector3 s = capsule.transform.lossyScale;
        return capsule.radius * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.z));
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.magenta;
        Gizmos.DrawWireSphere(transform.position, aggroRange);
    }


}
