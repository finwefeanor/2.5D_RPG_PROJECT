using System;
using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Enemy AI: chase, attack, take damage, die.
///
/// Combat timing is animation-authoritative:
///   - Update() only REQUESTS an attack (sets the trigger).
///   - EnemyAttackState (StateMachineBehaviour) marks start/end via
///     OnAttackAnimationStart / OnAttackAnimationEnd.
///   - Damage and sound fire from Animation Events (contact frame 8),
///     relayed through AnimationEventRelay on Skeleton_Minion.
/// No clip lengths appear anywhere in this file.
/// </summary>
public class Enemy : MonoBehaviour, ICombatAnimationReceiver
{
    // ---------------------------------------------------------------------
    // Inspector
    // ---------------------------------------------------------------------

    [Header("Health")]
    public int maxHealth = 30;
    [System.NonSerialized] public int health;

    [Header("Combat")]
    public int attackDamage = 1;
    public float attackRange = 2f;
    [Tooltip("The attack to play when attackMoves is empty.")]
    public int attackIndex = 0;

    [Tooltip("Several attacks: every swing picks one at random, never the same twice in a row. " +
             "Empty = always attackIndex.")]
    public AttackMove[] attackMoves;

    [Serializable]
    public class AttackMove
    {
        [Tooltip("AttackIndex in this enemy's Animator Controller.")]
        public int index = 0;
        [Tooltip("How often it is picked compared to the others. 0 = never.")]
        [Min(0f)] public float weight = 1f;
        [Tooltip("Multiplies attackDamage.")]
        public float damage = 1f;
        [Tooltip("Hit arc of this attack in degrees (a stab is narrow). 0 = the enemy's hitAngle.")]
        [Range(0f, 360f)] public float hitAngle = 0f;
    }

    [Tooltip("After flinching, further hits still deal damage but don't restart Hit_A " +
             "for this long. Gives the enemy a window to fight back. 0 = flinch on every hit.")]
    public float flinchImmunity = 1.2f;

    [Tooltip("Heavy enemies / bosses: never play Hit_A at all, only take damage.")]
    public bool neverFlinch = false;

    private float nextFlinchTime = 0f;

    [Header("Knockback & stun (C3)")]
    [Tooltip("0 = full knockback / stun, 1 = immune. The Boss variant uses 0.8.")]
    [Range(0f, 1f)]
    public float knockbackResist = 0f;

    [Tooltip("Seconds a knockback slide takes (it slows down to a stop).")]
    public float knockbackTime = 0.25f;

    private float stunnedUntil;      // > Time.time = can't move or attack (stun, knockback slide)
    private Vector3 knockDirection;
    private float knockSpeed;        // start speed of the slide (m/s)
    private float knockDuration;
    private float knockTimeLeft;     // > 0 = sliding
    private float knockStartAt;      // the slide waits for the hit stop to end

    [Tooltip("Pause AFTER the swing finishes before the next one may start. " +
             "Pure design/balance value — has nothing to do with clip length. " +
             "0 = attack continuously, 1 = one second breather between swings.")]
    public float attackRecovery = 0.4f;

    [Tooltip("Only start a swing when the player is within this cone in front (degrees, full width). " +
             "360 = any direction.")]
    [Range(0f, 360f)]
    public float attackAngle = 60f;

    [Tooltip("Full width (degrees) of the swing's hit arc at the contact frame. " +
             "Player outside it when the hit lands = dodged. 360 = full circle (spin / boss sweep).")]
    [Range(0f, 360f)]
    public float hitAngle = 120f;

    [Tooltip("Extra distance (beyond attackRange) at which a committed swing still connects. " +
             "Smaller = easier to dodge by stepping back mid-swing.")]
    public float dodgeMargin = 0.5f;

    [Tooltip("How fast the enemy turns to face the player while in attack range (deg/sec).")]
    public float turnSpeed = 360f;

    [Tooltip("Playback speed of the attack clips (Animator float AttackSpeed). The contact-frame " +
             "events are in normalized time, so damage stays on the right frame. 1 = clip speed.")]
    public float attackAnimSpeed = 1f;

    [Header("Movement & Detection")]
    public float detectRange = 5f;
    public float moveSpeed = 3f;

    [Tooltip("Metres per second the move clip's feet cover at playback speed 1 (Walking_B ~1.1, " +
             "Running_A ~3.3). The move clip then plays at agent speed / this, so the feet match " +
             "the ground. 0 = off: the clip always plays at speed 1.")]
    public float moveClipSpeed = 0f;

    [Tooltip("Takes an own spot around the target when several enemies fight it, the rest wait in a second " +
             "ring (SurroundSpots). Off = walks straight at the target, for ranged enemies.")]
    public bool surround = true;

    [Header("Moving while attacking")]
    [Tooltip("Speed during a swing as a fraction of moveSpeed, when the target steps out of attack range. " +
             "The legs keep walking (Animator layer LegsWhileAttacking). 0 = rooted: the swing is done on " +
             "the spot, easier to dodge. 1 = full chase speed.")]
    [Range(0f, 1f)]
    public float attackMoveFactor = 0.6f;

    [Tooltip("Degrees per second the body may turn while it moves during a swing. Low = a dodge to the " +
             "side works, high = the swing follows the target.")]
    public float attackTurnSpeed = 90f;

    [Tooltip("What this enemy can attack: Player + Summon. Anything on these layers that has an " +
             "ICombatTarget component (PlayerHealth, Summon) is a possible target.")]
    public LayerMask playerLayer;

    [Tooltip("Seconds between target searches while the enemy has no target.")]
    public float retargetInterval = 0.3f;

    [Tooltip("A target this far BEYOND detectRange is dropped. Stops flip-flopping at the edge.")]
    public float loseTargetMargin = 2f;

    [Header("Aggro (getting hit)")]
    [Tooltip("Hit by something it isn't fighting (a summon, an arrow from far away): the enemy " +
             "turns on the attacker and chases it up to this far, even beyond detectRange. " +
             "Shot from further away: as far as the shot came from + 5 m.")]
    public float aggroChaseRange = 12f;

    [Tooltip("Seconds the enemy stays locked on its attacker. Each new hit from the same attacker " +
             "renews it. While locked, a hit from someone else does NOT steal the target - so a " +
             "player and a summon hitting in turns can't make it spin back and forth.")]
    public float aggroMemory = 4f;

    private ICombatTarget target;          // the player OR a summon - the enemy doesn't care which
    private float nextRetargetTime = 0f;
    private float aggroUntil = 0f;         // > Time.time = locked on the current target (it hit us)
    private float aggroReach;              // how far it follows that attacker, set by the hit
    private const float AggroSpare = 5f;   // metres further than the shot came from

    [Header("Rewards")]
    public int goldReward = 5;
    [Tooltip("XP every player gets when this enemy dies (whoever killed it). Phase B.")]
    public int xpReward = 10;
    public GameObject goldPickupPrefab;
    [Tooltip("Health potion it may leave behind. Empty = never.")]
    public GameObject potionPrefab;
    [Range(0f, 1f)]
    public float potionChance = 0f;

    [Header("Refs")]
    public Animator animator;

    [Header("Audio")]
    public AudioSource enemyGetHitSound;
    public AudioSource enemyAttackSound;
    public AudioSource enemyDieSound;

    [Tooltip("Swing (air) sounds, one per swing, hit or miss. Empty = silent.")]
    public AudioClip[] attackSwingClips;

    [Range(0f, 1f)]
    public float attackSwingVolume = 0.25f;

    [Tooltip("Impact sounds, only when the swing really hits. Empty = silent.")]
    public AudioClip[] attackHitClips;

    [Tooltip("Random pitch offset per swing (+/-).")]
    [Range(0f, 0.3f)]
    public float attackPitchVariation = 0.08f;

    [Tooltip("Hurt sounds, one picked at random per flinch and played through enemyGetHitSound. "
             + "Never the same one twice in a row. Empty = the AudioSource's own clip.")]
    public AudioClip[] getHitClips;

    [Tooltip("Random pitch offset per hurt sound (+/-). Stops a crowd sounding identical.")]
    [Range(0f, 0.3f)]
    public float getHitPitchVariation = 0.1f;

    [Tooltip("Hurt sounds for NON-physical hits (Fire, Ice, Poison). getHitClips is used for " +
             "Physical only. A type with no entry here (or an empty list) plays no hurt sound - " +
             "a burning skeleton has nothing to crack; the fireball's own impact sound still plays.")]
    public TypedHitClips[] elementalHitClips;

    [Serializable]
    public class TypedHitClips
    {
        public DamageType type;
        public AudioClip[] clips;
    }

    [Tooltip("Death sounds, one picked at random and played through enemyDieSound. "
             + "Empty = the AudioSource's own clip.")]
    public AudioClip[] dieClips;

    [Tooltip("Random pitch offset per death sound (+/-).")]
    [Range(0f, 0.3f)]
    public float diePitchVariation = 0.08f;

    // Shared by ALL enemies: two skeletons hit or killed back to back never play the
    // same clip. Just an index into the arrays above - RandomSound checks the range.
    private static int lastHitClip = -1;
    private static int lastDieClip = -1;
    private static int lastSwingClip = -1;
    private static int lastImpactClip = -1;

    private NavMeshAgent navMeshAgent;

    // ---------------------------------------------------------------------
    // Events
    // ---------------------------------------------------------------------


    public event Action<int, int> OnHealthChanged;

    // ---------------------------------------------------------------------
    // Runtime state
    // ---------------------------------------------------------------------

    private float bodyRadius;     // own capsule radius in world units - grows with scale
    private float bodyHeight;     // own capsule height in world units (damage numbers sit above it)
    private HitReaction hitReaction;
    private EnemyBlock block;            // optional shield (Knight)
    private EnemyArcher archer;          // optional bow / crossbow: then it decides what to do with a target
    private bool stepsBack;              // walks backwards (archer)
    private AttackMove move;             // the attack of the current swing, null = attackIndex
    private int lastMove = -1;
    private bool waiting;                // stands in the waiting ring
    private float staggeredUntil;
    private bool staggered;
    private float nextAttackTime = 0f;
    private bool isAttacking = false;    // set by EnemyAttackState, not by us
    private float swingPendingUntil;     // swing requested, its state hasn't started yet (blend from walking)
    private bool Swinging => isAttacking || Time.time < swingPendingUntil;
    private bool guardWalks;             // comes closer behind its shield
    private readonly HillPace hill = new HillPace();
    private float Pace => moveSpeed * hill.Factor;   // slower uphill
    private int legsLayer = -1;          // Animator layer LegsWhileAttacking, -1 = controller without it

    private const float SwingStartTimeout = 0.5f;   // safety net if the attack state never starts
    private const float WalkClipSpeed = 1.1f;       // Walking_B, for enemies with moveClipSpeed 0
    private float contactTime;                      // Time.time of this swing's hit frame, infinity before it
    private const float WalkOnAfterHit = 0.25f;     // a swing may end in a walk this long after its hit frame ...
    private const float WalkOnFrom = 0.6f;          // ... and not before this share of the clip
    private const float WalkOnBlend = 0.25f;        // seconds
    private bool isDead = false;
    public bool IsDead => isDead;        // summons skip corpses (collider lives 2.5 s)
    public float BodyRadius => bodyRadius;   // the player's leap lands this far from the centre
    public float BodyHeight => bodyHeight;
    public bool IsStunned => Time.time < stunnedUntil;
    public bool IsFrozen => !isDead && Time.time < FrozenUntil;   // solid ice: CombatFeedback / FrozenLook show it
    public float FrozenUntil { get; private set; }

    // Read by SurroundSpots: whom it fights, and whether it is already close enough to hit.
    public Transform TargetRoot => target != null && (target as UnityEngine.Object) != null ? target.Root : null;
    public bool InContact => TargetRoot != null && (Swinging || EdgeDistanceToTarget() <= attackRange);

    private bool thawing;            // the ice is not off yet: Hit_A when it breaks
    private DamageType lastDamageType = DamageType.Physical;   // picks the hurt sound (Hit_A event)

    private bool playerDead = false;
    private const float HeavyPush = 0.8f;   // metres

    // ---------------------------------------------------------------------
    // Animator hashes
    // ---------------------------------------------------------------------

    private static readonly int StepsBackHash   = Animator.StringToHash("StepsBack");   // archers only
    private static readonly int isMovingHash    = Animator.StringToHash("isMoving");
    private static readonly int AttackSpeedHash = Animator.StringToHash("AttackSpeed");
    private static readonly int MoveAnimSpeedHash = Animator.StringToHash("MoveAnimSpeed");
    private static readonly int CombatIdleHash  = Animator.StringToHash("CombatIdle");
    private static readonly int AttackHash      = Animator.StringToHash("Attack");
    private static readonly int AttackIndexHash = Animator.StringToHash("AttackIndex");
    private static readonly int HitHash         = Animator.StringToHash("Hit");
    private static readonly int StaggeredHash   = Animator.StringToHash("Staggered");
    private static readonly int DeathHash       = Animator.StringToHash("Death");
    private static readonly int isDeadHash      = Animator.StringToHash("isDead");

    // ---------------------------------------------------------------------
    // Unity lifecycle
    // ---------------------------------------------------------------------

    void Start()
    {
        health = maxHealth;
        bodyRadius = WorldRadius(this);
        bodyHeight = WorldHeight(this);
        hitReaction = GetComponent<HitReaction>();
        block = GetComponent<EnemyBlock>();
        archer = GetComponent<EnemyArcher>();
        if (animator != null) legsLayer = animator.GetLayerIndex("LegsWhileAttacking");

        navMeshAgent = GetComponent<NavMeshAgent>();

        if (navMeshAgent != null)
        {
            navMeshAgent.speed        = moveSpeed;
            navMeshAgent.angularSpeed = turnSpeed;
            navMeshAgent.autoBraking  = true;

            navMeshAgent.stoppingDistance = SpotStop;   // WalkTo sets it for every goal
        }


        OnHealthChanged?.Invoke(health, maxHealth);
    }

    void Update()
    {
        UpdateKnockback();   // before the dead check: a killing blow slides the corpse too
        UpdateIdlePose();
        UpdateLegsLayer();
        UpdateStagger();

        if (isDead || playerDead)
        {
            if (archer != null) archer.Interrupt();
            StopMoving();   // otherwise the agent keeps walking to its last destination
            return;
        }

        // Stunned / sliding: no chasing, no new swing. (Hit_A interrupts a running swing;
        // a never-flinch enemy's swing plays on but DealAttackDamage misses.)
        if (IsStunned)
        {
            if (block != null) block.Drop();
            if (archer != null) archer.Interrupt();
            StopMoving();
            return;
        }

        if (thawing) BreakOutOfIce();
        hill.Track(transform.position);

        UpdateMoveAnimSpeed();

        // From the request to the end of the clip the swing is committed: no new target, no new
        // swing. Only the feet may follow a target that steps back.
        if (Swinging)
        {
            TickAttackMove();
            return;
        }

        // Sticky target: search only when there is none (cheap, and no flip-flopping).
        if (!IsValidTarget(target)) target = null;
        if (target == null && Time.time >= nextRetargetTime)
        {
            nextRetargetTime = Time.time + retargetInterval;
            FindTarget();
        }

        if (target == null)
        {
            if (archer != null) archer.Interrupt();
            StopMoving();
            return;
        }

        if (archer != null)
        {
            archer.Tick(target, EdgeDistanceToTarget());
            return;
        }

        // Behind the shield: no swing. It turns with the target and closes in on an archer.
        guardWalks = false;
        if (block != null && block.Tick(EdgeDistanceToTarget(), target))
        {
            if (animator != null) animator.ResetTrigger(AttackHash);
            TickGuard();
            return;
        }

        if (EdgeDistanceToTarget() <= attackRange) TickAttack();
        else                                       TickChase();

    }

    // Idle state = a blend of the calm idle and a combat idle. With a target the enemy stays
    // alert between swings and when it stops during a chase (Zombie_CombatIdle: head up, arms
    // out, like its walk); without one it relaxes.
    private void UpdateIdlePose()
    {
        if (animator == null || isDead || IsFrozen) return;
        bool alert = target != null && !playerDead;
        animator.SetFloat(CombatIdleHash, alert ? 1f : 0f, alert ? 0.05f : 0.4f, Time.deltaTime);
    }

    private float ForwardSpeed() => FootSync.ForwardSpeed(navMeshAgent);

    // ---------------------------------------------------------------------
    // Player death: stop attacking the corpse
    // ---------------------------------------------------------------------

    void OnEnable()
    {
        GameEvents.OnPlayerDied += HandlePlayerDied;
    }

    void OnDisable()
    {
        GameEvents.OnPlayerDied -= HandlePlayerDied;
    }

    private void HandlePlayerDied()
    {
        playerDead = true;
        SetMoving(false);
    }

        // Physics returns every collider on playerLayer (Player + Summon) inside detectRange.
    // Each one is asked "which component here is an ICombatTarget?" - PlayerHealth answers
    // for the player, Summon for a summon, anything else returns null.
    private void FindTarget()
    {
        Collider[] hits = Physics.OverlapSphere(transform.position, detectRange, playerLayer,
                                                QueryTriggerInteraction.Ignore);

        ICombatTarget best = null;
        float bestSqr = float.MaxValue;

        foreach (Collider c in hits)
        {
            ICombatTarget t = c.GetComponentInParent<ICombatTarget>();
            if (t == null || !t.IsAlive) continue;

            float sqr = (t.Root.position - transform.position).sqrMagnitude;
            if (sqr < bestSqr)
            {
                bestSqr = sqr;
                best = t;
            }
        }
        SetTarget(best);
    }

    // One place that changes the target.
    private void SetTarget(ICombatTarget t)
    {
        target = t;
        waiting = false;
    }

    // Keep the current target until it dies, is destroyed, or walks well out of range.
    private bool IsValidTarget(ICombatTarget t)
    {
        // An interface variable hides Unity's "destroyed object == null" check, so test the
        // real object. UnityEngine.Object, because this file also has "using System;".
        if (t == null || (t as UnityEngine.Object) == null || !t.IsAlive) return false;

        float keep = detectRange + loseTargetMargin;
        // Locked on an attacker: keep chasing it further (an archer kiting from range).
        if (ReferenceEquals(t, target) && Time.time < aggroUntil)
            keep = Mathf.Max(keep, aggroReach);
        return (t.Root.position - transform.position).sqrMagnitude <= keep * keep;
    }

    // Getting hit: turn on the attacker unless already locked on someone else.
    // The same attacker hitting again renews the lock.
    private void Aggro(ICombatTarget attacker)
    {
        if (attacker == null || (attacker as UnityEngine.Object) == null || !attacker.IsAlive) return;

        bool sameTarget = ReferenceEquals(attacker, target);
        bool lockedOnOther = !sameTarget && Time.time < aggroUntil && IsValidTarget(target);
        if (lockedOnOther) return;

        if (!sameTarget) SetTarget(attacker);
        aggroUntil = Time.time + aggroMemory;
        // An archer shoots further than aggroChaseRange: whoever can hit it is close enough to be chased.
        float away = Vector3.Distance(transform.position, attacker.Root.position);
        aggroReach = Mathf.Max(aggroChaseRange, away + AggroSpare);
    }

    
        
    

    // ---------------------------------------------------------------------
    // Behaviour ticks
    // ---------------------------------------------------------------------

    private void TickAttack()
    {
        waiting = false;
        SetAvoidance(PriorityFighting);   // the others walk around it, not through it
        StopMoving();
        FaceTarget(turnSpeed);   // keep turning toward the player while in range (not mid-swing:
                        // Update() returns early while isAttacking, so swings stay committed)

        if (Time.time < nextAttackTime || animator == null) return;

        // Only swing when roughly facing the player - e.g. right after a flinch,
        // or when the player has circled behind.
        Vector3 dirToPlayer = target.Root.position - transform.position;
        dirToPlayer.y = 0;
        if (Vector3.Angle(transform.forward, dirToPlayer) > attackAngle / 2f) return;

        Swing();
    }

    public void Swing()
    {
        animator.SetFloat(AttackSpeedHash, attackAnimSpeed);
        PickMove();
        animator.SetInteger(AttackIndexHash, move != null ? move.index : attackIndex);
        animator.SetTrigger(AttackHash);
        swingPendingUntil = Time.time + SwingStartTimeout;
        // NO damage, NO sound, NO timer here — the animation handles all three.
    }

    // ---------------------------------------------------------------------
    // Moves for EnemyArcher: it says what, the movement itself stays here
    // ---------------------------------------------------------------------

    public bool ReadyToSwing => Time.time >= nextAttackTime;

    // Stand and turn to a point. degreesPerSecond 0 = don't turn.
    public void Stand(Vector3 lookAt, float degreesPerSecond)
    {
        SetStepsBack(false);
        SetAvoidance(PriorityFighting);
        StopMoving();
        if (degreesPerSecond > 0f) TurnTo(lookAt, degreesPerSecond);
    }

    public void RunTo(Vector3 goal, float speed, float stop)
    {
        if (navMeshAgent == null || !navMeshAgent.isOnNavMesh) return;
        SetStepsBack(false);
        SetAvoidance(PriorityChasing);
        WalkTo(goal, stop, turnSpeed * 2f);
        navMeshAgent.speed = FootSync.Speed(animator, navMeshAgent, speed * hill.Factor);
        SetMoving(ForwardSpeed() > 0.15f);
    }

    // Backwards, with the face to lookAt.
    public void StepBackTo(Vector3 goal, float speed, Vector3 lookAt)
    {
        if (navMeshAgent == null || !navMeshAgent.isOnNavMesh) return;
        SetStepsBack(true);
        WalkTo(goal, 0.1f, turnSpeed);
        navMeshAgent.updateRotation = false;
        navMeshAgent.speed = Mathf.Max(0.35f, speed * FootSync.MoveWeight(animator));
        TurnTo(lookAt, turnSpeed);
        SetMoving(navMeshAgent.velocity.magnitude > 0.1f);
    }

    private void SetStepsBack(bool on)
    {
        if (stepsBack == on) return;
        stepsBack = on;
        animator.SetBool(StepsBackHash, on);
    }

    private void TickGuard()
    {
        if (!block.WalksBehindShield || navMeshAgent == null || !navMeshAgent.isOnNavMesh ||
            EdgeDistanceToTarget() <= attackRange)
        {
            StopMoving();
            FaceTarget(block.turnSpeed);
            return;
        }

        // The legs come from the layer LegsWhileAttacking, the arms keep the shield up.
        SetMoving(false);
        WalkTo(target.Root.position, DirectStop, block.turnSpeed);
        Vector3 way = navMeshAgent.steeringTarget - transform.position;
        way.y = 0f;
        float facing = way.sqrMagnitude > 0.01f ? Mathf.Max(0.2f, Vector3.Dot(transform.forward, way.normalized)) : 1f;
        navMeshAgent.speed = Pace * block.walkFactor * facing;
        guardWalks = true;
    }

    // By weight, but not the last one again while there is another choice.
    private void PickMove()
    {
        move = null;
        if (attackMoves == null || attackMoves.Length == 0) return;

        float total = 0f;
        for (int i = 0; i < attackMoves.Length; i++)
            if (i != lastMove) total += attackMoves[i].weight;

        int picked = Mathf.Clamp(lastMove, 0, attackMoves.Length - 1);   // only one usable attack: again
        float roll = UnityEngine.Random.value * total;
        for (int i = 0; i < attackMoves.Length; i++)
        {
            if (i == lastMove || attackMoves[i].weight <= 0f) continue;
            picked = i;
            roll -= attackMoves[i].weight;
            if (roll <= 0f) break;
        }
        lastMove = picked;
        move = attackMoves[picked];
    }

    // During a swing: stand while the target is in range, else follow it at attackMoveFactor.
    // The body turns slowly and slows down until it faces the way, so it walks forward and
    // never drifts sideways.
    private void TickAttackMove()
    {
        if (attackMoveFactor <= 0f || !IsValidTarget(target) || EdgeDistanceToTarget() <= attackRange ||
            navMeshAgent == null || !navMeshAgent.isOnNavMesh)
        {
            StopMoving();
            return;
        }

        WalkTo(target.Root.position, DirectStop, attackTurnSpeed);

        // Next corner of the path; no path yet = straight to the target.
        Vector3 way = navMeshAgent.steeringTarget - transform.position;
        way.y = 0f;
        if (way.sqrMagnitude < 0.01f) way = target.Root.position - transform.position;
        way.y = 0f;
        float facing = Mathf.Max(0f, Vector3.Dot(transform.forward, way.normalized));
        navMeshAgent.speed = Pace * attackMoveFactor * facing;

        // Not before the attack state runs: isMoving would pull the Animator into the walk first.
        bool walks = isAttacking && ForwardSpeed() > 0.15f;
        SetMoving(walks);
        if (walks) WalkOn();
    }

    // The hit is done and the target has walked off: the swing blends into the walk instead of
    // finishing on the spot. The walk starts at the step the legs layer is showing, so the feet
    // go on where they are. (A clip's recovery drags the feet: Melee_1H_Attack_Stab for 0.9 s.)
    private void WalkOn()
    {
        if (legsLayer < 0 || animator.GetLayerWeight(legsLayer) < 0.99f || animator.IsInTransition(0)) return;

        AnimatorStateInfo swing = animator.GetCurrentAnimatorStateInfo(0);
        if (Time.time < contactTime + WalkOnAfterHit || swing.normalizedTime < WalkOnFrom) return;

        AnimatorStateInfo legs = animator.GetCurrentAnimatorStateInfo(legsLayer);   // same state name on both layers
        animator.CrossFade(legs.shortNameHash, WalkOnBlend / Mathf.Max(0.1f, swing.length), 0,
                           Mathf.Repeat(legs.normalizedTime, 1f));
    }

    // Same idea as the player (PlayerController): the upper body plays the swing, the legs walk
    // from layer LegsWhileAttacking - only while the body really moves.
    private void UpdateLegsLayer()
    {
        if (legsLayer < 0 || IsFrozen) return;   // frozen: the whole pose stays
        bool legsWalk = !isDead && !IsStunned && (Swinging || guardWalks) && ForwardSpeed() > 0.1f;
        float weight = Mathf.MoveTowards(animator.GetLayerWeight(legsLayer), legsWalk ? 1f : 0f,
                                         Time.deltaTime / 0.1f);
        animator.SetLayerWeight(legsLayer, weight);
    }

    // Feet match the ground: move clip playback = real speed / clip speed. With moveClipSpeed 0
    // the walk plays at speed 1, except during a swing (WalkClipSpeed). Clamped so a nearly
    // stopped agent doesn't freeze the clip and a fast one doesn't look frantic.
    private void UpdateMoveAnimSpeed()
    {
        if (animator == null || navMeshAgent == null) return;

        if (archer != null)
        {
            float feet = archer.ClipSpeed(stepsBack) * Mathf.Max(0.01f, transform.lossyScale.y);
            float ground = stepsBack ? navMeshAgent.velocity.magnitude : ForwardSpeed();
            animator.SetFloat(MoveAnimSpeedHash, FootSync.Playback(animator, ground, feet, 0.4f, 2.5f));
            return;
        }

        float clipSpeed = moveClipSpeed;
        if (clipSpeed <= 0f)
        {
            if (!Swinging)
            {
                animator.SetFloat(MoveAnimSpeedHash, 1f);
                return;
            }
            clipSpeed = WalkClipSpeed * Mathf.Max(0.01f, transform.lossyScale.y);   // a bigger body takes bigger steps
        }

        // During a swing the legs layer shows the whole step; otherwise it may still blend in.
        float speed = Swinging || guardWalks ? Mathf.Clamp(ForwardSpeed() / clipSpeed, 0.5f, 2.5f)
                               : FootSync.Playback(animator, ForwardSpeed(), clipSpeed, 0.5f, 2.5f);
        animator.SetFloat(MoveAnimSpeedHash, speed);
    }

    private void TickChase()
    {

        if (navMeshAgent == null || !navMeshAgent.isOnNavMesh) return;

        // An own spot around the target, or a place in the waiting ring (SurroundSpots).
        Vector3 goal = target.Root.position;
        float stop = DirectStop;
        bool waits = false;
        if (surround && SurroundSpots.TryGetGoal(this, target, out goal, out waits)) stop = SpotStop;

        // Arrived in the waiting ring: stand and watch until the spot has moved well away.
        Vector3 left = goal - transform.position;
        left.y = 0f;
        waiting = waits && left.magnitude < (waiting ? 1f : 0.3f);
        SetAvoidance(waits ? PriorityWaiting : PriorityChasing);
        if (waiting)
        {
            StopMoving();
            FaceTarget(turnSpeed);
            return;
        }

        WalkTo(goal, stop, turnSpeed);

        // Only as fast as the legs show: slower while turning and while the walk blends in.
        navMeshAgent.speed = FootSync.Speed(animator, navMeshAgent, Pace);

        // Walk animation only while the body really moves (not when blocked by another agent).
        SetMoving(ForwardSpeed() > 0.15f);
    }

    private const float SpotStop = 0.1f;       // an own spot: walk right onto it
    private const int PriorityFighting = 40;   // lower = the others make way for it
    private const int PriorityChasing = 50;
    private const int PriorityWaiting = 60;

    // Straight at the target. The agent measures centre-to-centre, our attackRange is
    // edge-to-edge. Mathf.Max keeps a gap even if attackRange is 0 or negative.
    private float DirectStop => Mathf.Max(attackRange, 0.05f) + bodyRadius + target.Radius;

    private void WalkTo(Vector3 goal, float stop, float turn)
    {
        navMeshAgent.isStopped = false;
        navMeshAgent.updateRotation = true;   // off while an archer steps back
        navMeshAgent.stoppingDistance = stop;
        navMeshAgent.angularSpeed = turn;   // a swing lowers it
        navMeshAgent.SetDestination(goal);
    }

    private void SetAvoidance(int priority)
    {
        if (navMeshAgent != null && navMeshAgent.avoidancePriority != priority)
            navMeshAgent.avoidancePriority = priority;
    }

    // Halts the agent in place and tells the Animator we're idle.
    private void StopMoving()
    {
        if (navMeshAgent != null && navMeshAgent.isOnNavMesh)
        {
            navMeshAgent.isStopped = true;
            navMeshAgent.ResetPath();
            navMeshAgent.velocity  = Vector3.zero;   // halt now - no sliding into the player
        }
        SetMoving(false);

    }

    private void SetMoving(bool moving)
    {
        if (animator != null) animator.SetBool(isMovingHash, moving);
    }

    // ---------------------------------------------------------------------
    // Animation callbacks — EnemyAttackState (StateMachineBehaviour)
    // ---------------------------------------------------------------------

    public void OnAttackAnimationStart()
    {
        isAttacking = true;
        swingPendingUntil = 0f;
        contactTime = float.PositiveInfinity;
    }

    public void OnAttackAnimationEnd()
    {
        isAttacking = false;
        nextAttackTime = Time.time + attackRecovery; // clock starts when the swing ENDS
        if (block != null && !isDead) block.OnSwingEnded();
    }

    // ---------------------------------------------------------------------
    // Animation callbacks — Animation Events via AnimationEventRelay
    // ---------------------------------------------------------------------

    /// <summary>Contact frame (frame 8 on Melee_1H_Attack_Slice_Horizontal).</summary>
    public void DealAttackDamage()
    {
        contactTime = Time.time;
        if (archer != null)
        {
            if (!isDead && !IsStunned) archer.Shoot();
            return;
        }
        if (isDead || IsStunned || target == null || !target.IsAlive) return;

        // Target stepped back out of the swing - a real miss.
        if (EdgeDistanceToTarget() > attackRange + dodgeMargin) return;


        // Player sidestepped / got behind the swing — also a miss. 360 = hits all around.
        Vector3 dirToPlayer = target.Root.position - transform.position;
        dirToPlayer.y = 0;
        float arc = move != null && move.hitAngle > 0f ? move.hitAngle : hitAngle;
        if (Vector3.Angle(transform.forward, dirToPlayer) > arc / 2f) return;

        // A dodge (dash window) avoids the hit too - then there is no impact to hear.
        int damage = move != null ? Mathf.RoundToInt(attackDamage * move.damage) : attackDamage;
        if (target.TakeDamage(damage)) PlayAttackHitSound();
    }

    // Gap between the two bodies' edges, not their centres.
    private float EdgeDistanceToTarget()
    {
        float centres = Vector3.Distance(transform.position, target.Root.position);
        return centres - bodyRadius - target.Radius;
    }

    private void FaceTarget(float speed) => TurnTo(target.Root.position, speed);

    private void TurnTo(Vector3 point, float speed)
    {
        Vector3 dir = point - transform.position;
        dir.y = 0;
        if (dir.sqrMagnitude < 0.0001f) return;

        transform.rotation = Quaternion.RotateTowards(
            transform.rotation, Quaternion.LookRotation(dir), speed * Time.deltaTime);
    }

    private static float WorldHeight(Component c)
    {
        CapsuleCollider capsule = c.GetComponent<CapsuleCollider>();
        if (capsule == null) return 0f;
        return capsule.height * Mathf.Abs(capsule.transform.lossyScale.y);
    }

    private static float WorldRadius(Component c)
    {
        CapsuleCollider capsule = c.GetComponent<CapsuleCollider>();
        if (capsule == null) return 0f;
        Vector3 s = capsule.transform.lossyScale;
        return capsule.radius * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.z));
    }

    /// <summary>Shared Hit_A clip — flinch frame.</summary>
    public void PlayHitSound()
    {
        AudioClip[] clips = HitClipsFor(lastDamageType);
        if (clips == null) return;   // e.g. Fire on a skeleton: no bone crack
        lastHitClip = RandomSound.Play(enemyGetHitSound, clips, getHitPitchVariation, lastHitClip);
    }

    // Physical -> getHitClips (empty = the AudioSource's own clip, as before).
    // Other types -> their elementalHitClips entry; missing or empty = silent.
    private AudioClip[] HitClipsFor(DamageType type)
    {
        if (type == DamageType.Physical) return getHitClips;
        if (elementalHitClips == null) return null;
        foreach (TypedHitClips entry in elementalHitClips)
        {
            if (entry != null && entry.type == type)
                return entry.clips != null && entry.clips.Length > 0 ? entry.clips : null;
        }
        return null;
    }

    /// <summary>Swing contact frame: the air sound only, hit or miss.</summary>
    public void PlayAttackSound()
    {
        if (enemyAttackSound == null) return;
        enemyAttackSound.pitch = 1f + UnityEngine.Random.Range(-attackPitchVariation, attackPitchVariation);
        lastSwingClip = RandomSound.Layer(enemyAttackSound, attackSwingClips, attackSwingVolume, lastSwingClip);
    }

    // Impact, from DealAttackDamage when the hit landed. Same frame as the swing, same pitch.
    private void PlayAttackHitSound()
    {
        lastImpactClip = RandomSound.Layer(enemyAttackSound, attackHitClips, 1f, lastImpactClip);
    }

    // ---------------------------------------------------------------------
    // Damage & death
    // ---------------------------------------------------------------------

    // Old callers / tests: a physical hit from nobody in particular.
    public bool TakeDamage(int damage) => TakeDamage(damage, DamageType.Physical, null);

    // Summons and other callers without an ability: no freeze / push / stun.
    public bool TakeDamage(int damage, DamageType type, ICombatTarget attacker) =>
        TakeDamage(damage, type, attacker, HitImpact.None);

    // type picks the hurt sound; attacker (player or summon, may be null) gets the aggro and
    // decides the push direction; impact = freeze / knockback / stun from the ability.
    // True = it hit the body (the weapon's hit sound fits), false = the shield caught it.
    public bool TakeDamage(int damage, DamageType type, ICombatTarget attacker, HitImpact impact)
    {
        if (isDead) return false; // already dead, ignore further damage entirely

        bool blocked = block != null && block.Catches(attacker, impact);
        if (blocked)
        {
            damage = block.Reduce(damage);
            impact = block.Soften(impact);
        }

        lastDamageType = type;
        health -= damage;
        OnHealthChanged?.Invoke(health, maxHealth);

        Vector3 push = PushDirectionFrom(attacker);
        bool killed = health <= 0;
        Report(damage, type, impact, push, attacker, killed, blocked);

        if (killed)
        {
            if (hitReaction != null) hitReaction.Flash(type);
            StartKnockback(push, impact);   // the corpse slides with the blow
            Die();
            return !blocked;
        }

        Aggro(attacker);
        if (blocked)
        {
            // A push would stun it for a moment and with that drop the shield: not from an arrow.
            if (!block.IsFar(attacker)) StartKnockback(push, impact);
            block.OnBlocked(attacker, impact);
            return false;
        }

        React(push, impact);
        if (block != null) block.OnHitTaken(attacker);
        return true;
    }

    // The opening after a block (EnemyBlock): helpless for a while. stagger = it also reels,
    // otherwise only the shield is down.
    public void OpenUp(float seconds, bool stagger)
    {
        stunnedUntil = Mathf.Max(stunnedUntil, Time.time + seconds);
        if (!stagger || animator == null) return;
        staggeredUntil = Time.time + seconds;
        staggered = true;
        animator.SetBool(StaggeredHash, true);
    }

    // From behind the shield (EnemyBlock): the next swing doesn't wait for the recovery.
    public void StrikeBack() => nextAttackTime = 0f;

    private void UpdateStagger()
    {
        if (!staggered || (!isDead && Time.time < staggeredUntil)) return;
        staggered = false;
        animator.SetBool(StaggeredHash, false);
    }

    // Barbarian charge: no damage, just knocked aside (and stunned) like a heavy hit.
    public void Shove(Vector3 push, HitImpact impact, ICombatTarget attacker)
    {
        if (isDead) return;
        push.y = 0f;
        if (push.sqrMagnitude < 0.0001f) push = -transform.forward;
        push.y = 0f;
        push.Normalize();

        lastDamageType = DamageType.Physical;
        Report(0, DamageType.Physical, impact, push, attacker, false, false);
        Aggro(attacker);
        React(push, impact);
    }

    private void Report(int damage, DamageType type, HitImpact impact, Vector3 push,
                        ICombatTarget attacker, bool killed, bool blocked)
    {
        GameEvents.EnemyDamaged(new EnemyDamageReport
        {
            enemy = this,
            damage = damage,
            type = type,
            impact = impact,
            pushDirection = push,
            byPlayer = attacker is PlayerHealth,
            killed = killed,
            blocked = blocked,
            stagger = blocked && !killed ? block.StaggerTime(attacker, impact) : 0f
        });
    }

    // Flash + lean always. A heavy hit (stun, or a push of HeavyPush and more) also slides, stuns
    // and plays Hit_A even inside the flinch immunity. A normal hit: damage always lands, the
    // FLINCH is rate-limited, so a combo can't lock the enemy in Hit_A forever. The small push of
    // an arrow or a light swing belongs to the flinch: none while the immunity lasts.
    // Hit sound fires via the Hit_A clip's Animation Event, so no flinch = no hurt sound
    // (the player's weapon hitSound still plays from PlayerAttack).
    private void React(Vector3 push, HitImpact impact)
    {
        float keep = 1f - Mathf.Clamp01(knockbackResist);
        if (impact.freeze > 0f && keep > 0f) Freeze(impact.hitStop + impact.freeze * keep);

        // A block of ice: it flashes and can be pushed, but doesn't bend or flinch.
        if (IsFrozen)
        {
            if (hitReaction != null) hitReaction.Flash(lastDamageType);
            StartKnockback(push, impact);
            if (impact.stun > 0f) stunnedUntil = Mathf.Max(stunnedUntil, Time.time + impact.stun * keep);
            return;
        }

        if (hitReaction != null) hitReaction.Play(push, 1f + impact.knockback * 0.5f, lastDamageType);

        bool heavy = impact.stun > 0f || impact.knockback >= HeavyPush;
        if (!heavy && Time.time < nextFlinchTime) return;

        if ((impact.knockback > 0f || impact.stun > 0f) && keep > 0f)
        {
            StartKnockback(push, impact);
            if (impact.stun > 0f)
                stunnedUntil = Mathf.Max(stunnedUntil, Time.time + impact.hitStop + impact.stun * keep);

            if (!neverFlinch && animator != null)
            {
                animator.SetTrigger(HitHash);
                nextFlinchTime = Time.time + flinchImmunity;
            }
            return;
        }

        if (!neverFlinch && Time.time >= nextFlinchTime && animator != null)
        {
            animator.SetTrigger(HitHash);
            nextFlinchTime = Time.time + flinchImmunity;
        }
    }

    // Frozen = stunned, plus the held pose. A second freeze extends it, never shortens it.
    private void Freeze(float seconds)
    {
        FrozenUntil = Mathf.Max(FrozenUntil, Time.time + seconds);
        stunnedUntil = Mathf.Max(stunnedUntil, FrozenUntil);
        thawing = true;
    }

    // The ice breaks: a flinch, so a swing that was frozen half-way doesn't go on.
    private void BreakOutOfIce()
    {
        thawing = false;
        if (neverFlinch || animator == null) return;
        animator.SetTrigger(HitHash);
        nextFlinchTime = Time.time + flinchImmunity;
    }

    // Flat, away from the attacker. Unknown attacker: pushed backwards.
    private Vector3 PushDirectionFrom(ICombatTarget attacker)
    {
        Vector3 d = Vector3.zero;
        if (attacker != null && (attacker as UnityEngine.Object) != null && attacker.Root != null)
            d = transform.position - attacker.Root.position;
        d.y = 0f;
        if (d.sqrMagnitude < 0.0001f) d = -transform.forward;
        d.y = 0f;
        return d.normalized;
    }

    // ---------------------------------------------------------------------
    // Knockback: a short slide through NavMeshAgent.Move (stays on the NavMesh, stops at
    // its edges), starting after the hit stop and slowing down to a stop.
    // ---------------------------------------------------------------------

    private void StartKnockback(Vector3 push, HitImpact impact)
    {
        float distance = impact.knockback * (1f - Mathf.Clamp01(knockbackResist));
        if (distance <= 0.01f || push.sqrMagnitude < 0.0001f) return;

        knockDirection = push;
        knockDuration = Mathf.Max(0.05f, knockbackTime);
        knockSpeed = 2f * distance / knockDuration;   // linear slow-down covers exactly 'distance'
        knockTimeLeft = knockDuration;
        knockStartAt = Time.time + impact.hitStop;
        stunnedUntil = Mathf.Max(stunnedUntil, knockStartAt + knockDuration);   // no chasing mid-slide
    }

    private void UpdateKnockback()
    {
        if (knockTimeLeft <= 0f || Time.time < knockStartAt) return;

        float dt = Mathf.Min(Time.deltaTime, knockTimeLeft);
        float v0 = knockSpeed * (knockTimeLeft / knockDuration);
        knockTimeLeft -= dt;
        float v1 = knockSpeed * (Mathf.Max(0f, knockTimeLeft) / knockDuration);

        if (navMeshAgent != null && navMeshAgent.enabled && navMeshAgent.isOnNavMesh)
            navMeshAgent.Move(knockDirection * (0.5f * (v0 + v1) * dt));
    }

    private void Die()
    {
        // Guard stays even though TakeDamage checks too: future AoE / instant-kill /
        // companion-AI paths may call Die() directly, skipping TakeDamage().
        if (isDead) return;
        isDead = true;
        StopMoving();

        DropGold();
        DropPotion();
        GameEvents.EnemyKilled(this, xpReward);   // PlayerProgression takes the XP

        lastDieClip = RandomSound.Play(enemyDieSound, dieClips, diePitchVariation, lastDieClip);

        if (animator != null)
        {
            animator.SetBool(isDeadHash, true);
            animator.SetTrigger(DeathHash);
        }

        StartCoroutine(HandleEnemyDeath());
    }

    private void DropGold()
    {
        if (goldPickupPrefab == null) return;

        GameObject pickup = Instantiate(goldPickupPrefab, transform.position, Quaternion.identity);
        GoldPickup gp = pickup.GetComponent<GoldPickup>();
        if (gp != null) gp.amount = goldReward;
    }

    // A step beside the gold, so both can be seen.
    private void DropPotion()
    {
        if (potionPrefab == null || UnityEngine.Random.value >= potionChance) return;
        Instantiate(potionPrefab, transform.position + transform.right * 0.7f, Quaternion.identity);
    }

    private IEnumerator HandleEnemyDeath()
    {
        // The corpse blocks nobody: not the player, not arrows / fireballs.
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;

        // The killing blow still slides the body through the agent. Once that is done,
        // switch the agent off so other enemies stop walking around the corpse.
        while (knockTimeLeft > 0f) yield return null;
        if (navMeshAgent != null) navMeshAgent.enabled = false;

        yield return new WaitForSeconds(2.5f); // wait for death animation to finish
        Destroy(gameObject);
    }

    // ---------------------------------------------------------------------
    // Gizmos
    // ---------------------------------------------------------------------

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;                                    // attack range
        Gizmos.DrawWireSphere(transform.position, attackRange);

        Gizmos.color = Color.cyan;                                   // detect/chase range
        Gizmos.DrawWireSphere(transform.position, detectRange);
    }
}