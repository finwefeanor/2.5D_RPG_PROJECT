using System;
using System.Collections.Generic;
using UnityEngine;

public class PlayerAttack : MonoBehaviour
{
    public int baseAttackDamage = 10;
    public Transform attackPoint;   // child empty GameObject placed in front of player

    public LayerMask enemyLayers;   // set on the Player prefab (Enemy layer) - never in code

    [Tooltip("Where projectiles spawn. Empty child of the Player root, in front at chest height.")]
    [SerializeField] private Transform firePoint;



    [Tooltip("Melee only: full arc in front of the player that can be hit. " +
             "120 = 60 deg left/right of forward. 360 = all around.")]
    [Range(0f, 360f)]
    public float meleeHitAngle = 120f;


    public enum AttackMovement { Free, RootThenCancel, RootUntilEnd }
    
    [Tooltip("Free = move during swings (feet slide). RootThenCancel = rooted until the hit, " +
             "then movement input cuts the follow-through. RootUntilEnd = Diablo 2: rooted " +
             "until the clip ends.")]
    public AttackMovement attackMovement = AttackMovement.RootThenCancel;

    private bool cutByMovement; // this swing was ended by movement input



    public AudioSource attackSound;


    [Tooltip("Random pitch offset per swing (±). 0.05 = ±5%. Stops repeated hits sounding robotic.")]
    [Range(0f, 0.2f)]
    public float pitchVariation = 0.05f;

    public ParticleSystem attackEffect;
    [SerializeField] private Animator animator;

    private EquipmentManager equipmentManager;
    private PlayerController controller;
    private PlayerDash dash;
    private PlayerTargeting targeting;   // which enemy is under the cursor / finger
    private PlayerApproach approach;     // walks to a clicked enemy that is out of reach
    private bool abortedByDash;   // a dash cut this swing: ignore its remaining updates / events
    private PlayerClass playerClass;
    private PlayerSummons playerSummons;

    private static readonly int AttackHash = Animator.StringToHash("Attack");
    private static readonly int AttackIndexHash = Animator.StringToHash("AttackIndex");
    private static readonly int AttackSpeedHash = Animator.StringToHash("AttackSpeed");
    private static readonly int ComboNextHash = Animator.StringToHash("ComboNext");

    [Header("Attack")]
    [Tooltip("Character-wide attack speed. Multiplies every ability's animationSpeed. " +
             "Later this comes from class stats / items (e.g. +10% attack speed ring).")]
    [Range(0.25f, 3f)]
    public float attackSpeed = 1f;

    [Tooltip("Pause AFTER the swing finishes before the next one may start. " +
             "Pure design/balance value - nothing to do with clip length. " +
             "0 = swing again immediately, 0.5 = half-second breather.")]
    public float attackRecovery = 0.15f;

    [Tooltip("Action queue: an attack / skill pressed while busy (swing, recovery, jump) plays as " +
             "soon as the player is free - if the press is at most this many seconds old. Long " +
             "enough to cover a whole swing (JumpChop 1.33 s), short enough that a forgotten press " +
             "doesn't fire much later. Only ONE action is queued: the newest press wins.")]
    public float queueTime = 2f;

    public enum HoldAttack { Off, StopOnKill, NextEnemy }

    [Header("Mouse targeting (21.4)")]
    [Tooltip("Hold the left mouse button to keep attacking. Off = one click, one attack. " +
             "StopOnKill = attacks the clicked enemy until it dies. NextEnemy = then goes on with the " +
             "enemy under the cursor. Pressed on the ground: keeps attacking toward the cursor.")]
    public HoldAttack holdAttack = HoldAttack.Off;

    private bool holding;            // the button is down since a press on an enemy / the ground
    private bool holdOnGround;
    private Enemy heldEnemy;

    // Metres the player walks past "just in reach", so a small step back doesn't dodge the swing.
    private const float WalkInMargin = 0.3f;

    private float bufferedPressTime = -1f;   // < 0 = nothing remembered

    // --- Class skill ---
    // Every skill has its own cooldown: when it can be used again (Time.time). Not listed = ready.
    private readonly Dictionary<AbilityDefinition, float> skillReadyAt = new Dictionary<AbilityDefinition, float>();
    private float bufferedSkillTime = -1f;   // skill pressed mid-swing / mid-jump

    // How many attack states are playing. Normally 0 or 1; it is 2 for a moment while one
    // combo step crossfades into the next (Unity enters the new state BEFORE exiting the old).
    private int attackStatesActive = 0;
    public bool IsAttacking => attackStatesActive > 0;   // read by PlayerHealth (no flinch mid-swing)
    public bool IsBeforeHit => IsAttacking && !contactDone && !abortedByDash;   // the bow's string is drawn

    // Read by WeaponSwitcher: the weapon in the hand stays until the running swing or shot is out.
    public bool CanSwitchWeapon => !IsAttacking || abortedByDash || (contactDone && !chainPending);

    // The player as a combat target (PlayerHealth). Passed with every hit so the enemy knows
    // who to turn on (aggro) - for melee AND for projectiles fired by this player.
    public ICombatTarget CombatSelf { get; private set; }
    private float nextAttackTime = 0f;

    // Snapshot taken when the swing starts. The contact-frame event reads this,
    // so equipping/unequipping mid-swing can't change which attack lands.
    private AbilityDefinition activeAttack;

    // --- Combo state ---
    private AbilityDefinition comboRoot;   // first attack of the current chain (weapon / unarmed head)
    private int currentSwingHash;          // the newest attack state - the one whose time counts
    private float swingTime;               // its normalized time (0-1), fed by PlayerAttackState
    private bool comboQueued;              // a press was remembered during this swing
    private bool chainPending;             // ComboNext sent, waiting for the next state to enter
    private bool contactDone;              // this swing's DealAttackDamage already fired (cancel guard)

    // --- Leap (abilities with leapDistance > 0) ---
    private enum LeapPhase { None, Flying, Done }
    private LeapPhase leapPhase = LeapPhase.None;
    private const float LeapGap = 0.1f;   // metres left between the two bodies on landing

    

    // --- Aim: who / where the swing goes (set in StartAttack) ---
    private bool pressWithMouse;     // the newest press came from the mouse
    private Enemy clickedEnemy;      // the enemy clicked / tapped with that press (may be null)
    private Enemy aimTarget;         // this swing's enemy (may be null)
    private Vector3 aimDirection;    // flat, used when there is no aimTarget; zero = no aim
    private Vector3 aimPoint;        // ground point under the cursor
    private bool hasAimPoint;
    private float aimStartedAt = -1f;


    
    void Start()
    {
        equipmentManager = GetComponent<EquipmentManager>();
        CombatSelf = GetComponent<ICombatTarget>();
        controller = GetComponent<PlayerController>();
        dash = GetComponent<PlayerDash>();
        targeting = GetComponent<PlayerTargeting>();
        approach = GetComponent<PlayerApproach>();
        playerClass = GetComponent<PlayerClass>();
        playerSummons = GetComponent<PlayerSummons>();
    }

    

    void Update()
    {
        // Space is jump now. Attack: J, or left mouse on PC (not on phones - a touch is also a
        // mouse click there - and not when the click lands on UI like the joystick or buttons).
        // Phone: a tap on an enemy does the same as a click on it.
        bool mouseAttack = !Application.isMobilePlatform && Input.GetMouseButtonDown(0) && !PlayerTargeting.MouseOverUI();
        if (mouseAttack)
        {
            Enemy clicked = EnemyUnderCursor();
            PressAttack(true, clicked);
            holding = true;
            holdOnGround = clicked == null;
            heldEnemy = clicked;
        }
        else if (Input.GetKeyDown(KeyCode.J))
            PressAttack(false, null);
        else if (targeting != null && targeting.TryGetTap(out Enemy tapped))
            PressAttack(false, tapped);
        else
        {
            TryBufferedAttack();
            UpdateHold();
        }

        // Class skill: Q, or right mouse on PC (same UI / phone rules as the attack).
        bool mouseSkill = !Application.isMobilePlatform && Input.GetMouseButtonDown(1) && !PlayerTargeting.MouseOverUI();
        if (Input.GetKeyDown(KeyCode.Q) || mouseSkill)
            PressSkill(mouseSkill);
        else
            TryBufferedSkill();

        UpdateApproach();
    }

    // No attacks in the air (falling off a ledge) or during a dash; the press is buffered
    // instead, so attacking just before landing / at the end of a dash swings right after.
    private bool JumpBlocksAttack => (controller != null && controller.IsAirborne) ||
                                     (dash != null && dash.IsDashMoving);

    // Fires a remembered press once attacking is allowed again - only if the press is
    // recent, so an old press can't fire a surprise shot seconds later.
    private void TryBufferedAttack()
    {
        if (bufferedPressTime < 0f || IsAttacking || Time.time < nextAttackTime || JumpBlocksAttack) return;

        bool fresh = Time.time - bufferedPressTime <= queueTime;
        bufferedPressTime = -1f;
        if (fresh) TryAttack();
    }

    // Wired to the on-screen AttackButton's OnClick()
    public void OnAttackButtonPressed()
    {
        PressAttack(false, null);
    }

    private void OnSkillButtonPressed()
    {
        PressSkill(false);
    }

    // Every basic-attack press ends up here. enemy = the clicked / tapped one, null = none.
    private void PressAttack(bool withMouse, Enemy enemy)
    {
        RememberPress(withMouse, enemy);
        if (!StartApproach()) TryAttack();
    }

    // Skills never walk: the leap and the Shadow Step cover the distance themselves.
    // On cooldown the press does nothing, so it doesn't stop a walk either.
    private void PressSkill(bool withMouse)
    {
        if (CurrentSkill == null || SkillCooldownLeft(CurrentSkill) > 0f) return;
        CancelApproach();
        RememberPress(withMouse, withMouse ? EnemyUnderCursor() : null);
        TrySkill();
    }

    // ---------------------------------------------------------------------
    // Walk to the clicked enemy, then attack. PlayerApproach finds the way,
    // PlayerController walks it.
    // ---------------------------------------------------------------------

    // The enemy the player is busy with: walking to it, or holding the button on it.
    public Enemy LockedTarget
    {
        get
        {
            if (approach != null && approach.IsActive) return approach.Target;
            return holding && holdAttack != HoldAttack.Off && heldEnemy != null && !heldEnemy.IsDead
                ? heldEnemy : null;
        }
    }

    public void CancelApproach()
    {
        if (approach != null) approach.Cancel();
    }

    // How far this attack reaches past the player's own edge.
    private float ReachOf(AbilityDefinition attack)
    {
        if (attack.delivery == AbilityDelivery.Projectile) return attack.projectileRange - 0.5f;
        float selfRadius = CombatSelf != null ? CombatSelf.Radius : 0.5f;
        float forward = attackPoint != null
            ? transform.InverseTransformPoint(attackPoint.position).z : 0f;
        return forward + attack.range - selfRadius;
    }

    // True = the clicked enemy is out of reach and the player is on the way; the attack comes
    // on arrival. Shift (stand still) and WASD mean "attack from here".
    private bool StartApproach()
    {
        CancelApproach();
        if (approach == null || clickedEnemy == null || clickedEnemy.IsDead) return false;
        if (StandStill || IsSteering) return false;

        AbilityDefinition attack = equipmentManager != null ? equipmentManager.CurrentAttack : null;
        if (attack == null || attack.delivery == AbilityDelivery.Summon) return false;

        float reach = ReachOf(attack);
        if (approach.InReach(clickedEnemy, reach)) return false;
        if (!approach.Begin(clickedEnemy, Mathf.Max(0.1f, reach - WalkInMargin))) return false;

        // Newest press wins: forget what was queued before it.
        bufferedPressTime = -1f;
        bufferedSkillTime = -1f;
        if (!chainPending) comboQueued = false;
        return true;
    }

    private bool IsSteering => controller != null && controller.MoveInput.sqrMagnitude > 0.01f;

    private void UpdateApproach()
    {
        if (approach == null || !approach.IsActive) return;

        if (approach.Target.IsDead || StandStill || IsSteering)
        {
            approach.Cancel();
            return;
        }

        bool arrived = approach.Tick(!JumpBlocksAttack && MoveFactor > 0f);
        if (!approach.IsActive)
        {
            holding = false;   // no way through: don't keep running into the crowd
            return;
        }

        // Still finishing an earlier swing: ask again until it takes the press (combo window).
        if (arrived && TryAttack()) approach.Cancel();
    }

    // Button kept down: press again for the player whenever the next attack may start.
    private void UpdateHold()
    {
        if (!holding) return;
        if (holdAttack == HoldAttack.Off || !Input.GetMouseButton(0))
        {
            holding = false;
            return;
        }
        if ((approach != null && approach.IsActive) || !ReadyForHeldPress) return;

        if (holdOnGround)
        {
            if (!PlayerTargeting.MouseOverUI()) PressAttack(true, null);
            return;
        }

        if (heldEnemy == null || heldEnemy.IsDead)
        {
            if (holdAttack == HoldAttack.StopOnKill)
            {
                holding = false;
                return;
            }
            heldEnemy = PlayerTargeting.MouseOverUI() ? null : EnemyUnderCursor();
            if (heldEnemy == null) return;   // nobody there yet: wait
        }
        PressAttack(true, heldEnemy);
    }

    // Free to swing, or inside the combo window. Never earlier, so letting go of the button
    // leaves no extra attack in the queue.
    private bool ReadyForHeldPress
    {
        get
        {
            if (JumpBlocksAttack || abortedByDash || bufferedPressTime >= 0f || bufferedSkillTime >= 0f) return false;
            if (IsAttacking)
                return activeAttack != null && activeAttack.nextInCombo != null &&
                       !comboQueued && !chainPending && swingTime >= activeAttack.comboInputOpens;
            // The attack state starts a frame or two after the trigger: don't press twice.
            return Time.time >= nextAttackTime && Time.time > aimStartedAt + 0.25f;
        }
    }

    void OnEnable()
    {
        GameEvents.OnAttackPressed += OnAttackButtonPressed;
        GameEvents.OnSkillPressed += OnSkillButtonPressed;
    }

    void OnDisable()
    {
        GameEvents.OnAttackPressed -= OnAttackButtonPressed;
        GameEvents.OnSkillPressed -= OnSkillButtonPressed;
        CancelApproach();   // the player died
        holding = false;
    }

    // The skill comes from the CLASS (and its level), not the weapon - so it works with any weapon.
    private AbilityDefinition CurrentSkill => playerClass != null ? playerClass.CurrentSkill : null;

    // Q / right mouse / SKILL button. Same pipeline as a basic attack (animation is the clock,
    // contact-frame event, delivery branch) - only the ability's source and the cooldown differ.
    public void TrySkill()
    {
        AbilityDefinition skill = CurrentSkill;
        if (skill == null) return;
        if (SkillCooldownLeft(skill) > 0f) return;   // on cooldown: ignored (the button shows it)

        // Busy (swing, recovery, jump): remember it and cast as soon as it's allowed.
        if (IsAttacking || Time.time < nextAttackTime || JumpBlocksAttack)
        {
            bufferedSkillTime = Time.time;
            bufferedPressTime = -1f;   // newest press wins
            return;
        }

        bufferedSkillTime = -1f;
        bufferedPressTime = -1f;   // the skill replaces a remembered basic attack
        comboRoot = null;          // skills never chain (TryChainCombo drops the chain)
        skillReadyAt[skill] = Time.time + skill.cooldown;
        StartAttack(skill, AttackHash);
        GameEvents.SkillUsed(skill.cooldown);
    }

    // Seconds until this skill can be used again, 0 = ready. Also asked by SkillButtonUI.
    public float SkillCooldownLeft(AbilityDefinition skill) =>
        skill != null && skillReadyAt.TryGetValue(skill, out float ready) ? Mathf.Max(0f, ready - Time.time) : 0f;

    private void TryBufferedSkill()
    {
        if (bufferedSkillTime < 0f || IsAttacking || Time.time < nextAttackTime || JumpBlocksAttack) return;

        bool fresh = Time.time - bufferedSkillTime <= queueTime;
        bufferedSkillTime = -1f;
        if (fresh) TrySkill();
    }


    // True = the press was used (started, chained or remembered). False = ignored.
    private bool TryAttack()
    {

        // A dash just cut the swing: it is leaving, so remember the press for after the dash
        // (instead of queueing a combo step on a swing that will never chain).
        if (abortedByDash)
        {
            bufferedPressTime = Time.time;
            bufferedSkillTime = -1f;
            return true;
        }

        // Mid-swing the animation is in charge.
        if (IsAttacking)
        {
            // Attack with a combo: the press may chain (QueueComboInput's rules).
            // Attack without one (crossbow): remember it for when the swing is over.
            // Another weapon since then: the combo is over, remember it for the new weapon.
            bool sameWeapon = equipmentManager == null || equipmentManager.CurrentAttack == comboRoot;
            if (sameWeapon && activeAttack != null && activeAttack.nextInCombo != null) return QueueComboInput();
            bufferedPressTime = Time.time;
            bufferedSkillTime = -1f;   // newest press wins
            return true;
        }
        if (Time.time < nextAttackTime || JumpBlocksAttack)
        {
            bufferedPressTime = Time.time;   // recovery or mid-jump: fire when it's allowed
            bufferedSkillTime = -1f;         // newest press wins
            return true;
        }

        AbilityDefinition attack = equipmentManager != null ? equipmentManager.CurrentAttack : null;
        if (attack == null) return false;   // no weapon attack AND no unarmed default assigned

        bufferedPressTime = -1f;
        comboRoot = attack;           // a fresh press always starts at the head of the chain
        StartAttack(attack, AttackHash);
        return true;
    }

    // Shared by a fresh attack (Attack trigger) and a combo step (ComboNext trigger).
    private void StartAttack(AbilityDefinition attack, int triggerHash)
    {
        CancelLeap();          // a new swing never inherits a leap in flight
        abortedByDash = false;
        activeAttack = attack;
        comboQueued = false;
        contactDone = false;   // the new swing hasn't hit yet
        cutByMovement = false;
        ResolveAim(attack);  // who / where this swing goes
        if (attack.stepDistance > 0f) ShadowStep(attack);

        if (animator != null)
        {
            animator.SetFloat(AttackSpeedHash, attack.animationSpeed * attackSpeed);
            animator.SetInteger(AttackIndexHash, attack.animatorIndex);
            animator.SetTrigger(triggerHash);
        }

        if (attackEffect != null) attackEffect.Play();

        // NO damage, NO sound, NO timer here - the animation drives all three.
    }


    // ---------------------------------------------------------------------
    // Aim. Mouse / tap: the clicked enemy, else (mouse) toward the cursor.
    // J / Q / touch buttons: the nearest enemy in the ability's cone.
    // ---------------------------------------------------------------------

    // Shift on PC = stand still (D2): attack without walking.
    public bool StandStill => !Application.isMobilePlatform &&
        (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));


    private void RememberPress(bool withMouse, Enemy enemy)
    {
        pressWithMouse = withMouse;
        clickedEnemy = enemy;
    }

    private void ResolveAim(AbilityDefinition attack)
    {
        aimTarget = null;
        aimDirection = Vector3.zero;
        hasAimPoint = false;
        aimStartedAt = Time.time;

        if (clickedEnemy != null && !clickedEnemy.IsDead)
        {
            aimTarget = clickedEnemy;
            return;
        }

        if (pressWithMouse)
        {
            if (CursorGroundPoint(out aimPoint))
            {
                hasAimPoint = true;
                aimDirection = FlatDirectionTo(aimPoint);
            }
            return;            

        }

        //The leap picks its own target at takeoff and a summon doesnt need one.
        if(attack.leapDistance <= 0f && attack.delivery != AbilityDelivery.Summon)
        {
            aimTarget = FindAimTarget(attack);
        }
    }

    // PlayerController turns the body this way until the contact frame.
    public bool TryGetAimFacing(out Vector3 direction)
    {
        direction = Vector3.zero;
        if (activeAttack == null || abortedByDash || contactDone) return false;

        // The attack state starts a frame or two after the trigger: cover that gap.
        if (!IsAttacking && Time.time > aimStartedAt + 0.25f) return false;

        bool hasTarget = aimTarget != null && !aimTarget.IsDead;
        direction = hasTarget ? FlatDirectionTo(aimTarget.transform.position) : aimDirection;
        return direction.sqrMagnitude > 0.0001f;
    }

    private Vector3 FlatDirectionTo(Vector3 point)
    {
        Vector3 d = point - transform.position;
        d.y = 0f;
        return d.sqrMagnitude > 0.0001f ? d.normalized : Vector3.zero;
    }

    private Enemy FindAimTarget(AbilityDefinition attack)
    {
        if (attack.aimAssistAngle <= 0f) return null;

        float reach = attack.delivery == AbilityDelivery.Projectile ? attack.projectileRange
                                                                   : attack.aimAssistRange;
        float selfRadius = CombatSelf != null ? CombatSelf.Radius : 0.5f;

        Vector3 aim = controller != null ? controller.MoveInput : Vector3.zero;
        aim.y = 0f;
        if (aim.sqrMagnitude < 0.01f) aim = transform.forward;
        aim.y = 0f;

        Enemy best = null;
        float bestEdge = float.MaxValue;
        Collider[] hits = Physics.OverlapSphere(transform.position, reach + selfRadius, enemyLayers);
        foreach (Collider c in hits)
        {
            Enemy e = c.GetComponentInParent<Enemy>();
            if (e == null || e.IsDead) continue;

            Vector3 to = e.transform.position - transform.position;
            to.y = 0f;
            float edge = to.magnitude - e.BodyRadius - selfRadius;
            if (edge > reach || edge >= bestEdge) continue;
            if (to.sqrMagnitude > 0.0001f && Vector3.Angle(aim, to) > attack.aimAssistAngle / 2f) continue;

            best = e;
            bestEdge = edge;
        }
        return best;
    }

    private Enemy EnemyUnderCursor() => targeting != null ? targeting.EnemyUnderMouse() : null;

    // Where the cursor points on a flat plane at the player's feet.
    private bool CursorGroundPoint(out Vector3 point)
    {
        point = Vector3.zero;
        Camera cam = Camera.main;
        if (cam == null) return false;

        Ray ray = cam.ScreenPointToRay(Input.mousePosition);
        Plane ground = new Plane(Vector3.up, transform.position);
        if (!ground.Raycast(ray, out float distance)) return false;
        point = ray.GetPoint(distance);
        return true;
    }

    // ---------------------------------------------------------------------
    // Step (Rogue): appear behind the target, then the clip's hit lands as usual.
    // ---------------------------------------------------------------------

    private static readonly float[] StepAngles = { 0f, 40f, -40f, 80f, -80f, 120f, -120f, 180f };
    private const float StepGap = 0.15f;    // metres between the two bodies
    private const float StepMaxDrop = 3f;

    private void ShadowStep(AbilityDefinition attack)
    {
        if (controller == null) return;
        Vector3 from = transform.position;

        if (!StepBehindTarget(attack))
        {
            // Nobody in reach (or no room around them): step toward the aim, like the leap.
            Vector3 dir = controller.MoveInput;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = transform.forward;
            float wanted = attack.stepDistance;

            if (aimTarget != null)
            {
                dir = FlatDirectionTo(aimTarget.transform.position);
                wanted = Mathf.Min(wanted, EdgeDistanceTo(aimTarget) - StepGap);
            }
            else if (hasAimPoint)
            {
                Vector3 to = aimPoint - transform.position;
                to.y = 0f;
                dir = aimDirection;
                wanted = Mathf.Min(wanted, to.magnitude);
            }
            controller.Teleport(dir, Mathf.Max(0f, wanted), StepMaxDrop);
        }

        if (dash != null) dash.MakeInvulnerable(attack.stepInvulnerableTime);

        if (attack.stepVfx != null)
        {
            ShadowTrailVfx trail = Instantiate(attack.stepVfx, from, Quaternion.identity);
            trail.Play(from, transform.position);
            Destroy(trail.gameObject, 2.5f);
        }

        AudioClip sound = AbilityDefinition.Pick(attack.stepSounds);
        if (sound != null && attackSound != null) attackSound.PlayOneShot(sound);
    }

    private float EdgeDistanceTo(Enemy e)
    {
        Vector3 to = e.transform.position - transform.position;
        to.y = 0f;
        return Mathf.Max(0f, to.magnitude - e.BodyRadius - (CombatSelf != null ? CombatSelf.Radius : 0.5f));
    }

    // Its back first, then around it. First a spot where nobody stands; in a tight crowd any
    // spot without a wall (physics pushes the bodies apart).
    private bool StepBehindTarget(AbilityDefinition attack)
    {
        if (aimTarget == null || aimTarget.IsDead) return false;
        if (EdgeDistanceTo(aimTarget) > attack.stepDistance) return false;

        Vector3 centre = aimTarget.transform.position;
        if (!controller.HasClearLine(transform.position, centre)) return false;   // not through walls

        Vector3 back = -aimTarget.transform.forward;
        back.y = 0f;
        if (back.sqrMagnitude < 0.0001f) back = FlatDirectionTo(centre);
        back.Normalize();
        float distance = aimTarget.BodyRadius + (CombatSelf != null ? CombatSelf.Radius : 0.5f) + StepGap;

        for (int pass = 0; pass < 2; pass++)
        {
            LayerMask avoid = pass == 0 ? enemyLayers : (LayerMask)0;
            foreach (float angle in StepAngles)
            {
                Vector3 spot = centre + Quaternion.Euler(0f, angle, 0f) * back * distance;
                if (controller.TryTeleportTo(spot, centre, StepMaxDrop, avoid)) return true;
            }
        }
        return false;
    }

    // The ability being performed right now, null = none. Read by CharacterVisualController.
    public AbilityDefinition CurrentSwing =>
        activeAttack != null && !abortedByDash && (IsAttacking || Time.time < aimStartedAt + 0.1f)
            ? activeAttack : null;

    // The clip owns the legs too (whirlwind). Read by PlayerController for the legs layer.
    public bool IsFullBodySwing => CurrentSwing != null && CurrentSwing.fullBodyClip;

    // Attacks with moveTowardAim (whirlwind): where the body walks when there is no stick input.
    // False = this swing doesn't steer. True with a zero direction = arrived, stand.
    public bool TryGetSwingMove(out Vector3 direction)
    {
        direction = Vector3.zero;
        AbilityDefinition swing = CurrentSwing;
        if (swing == null || !swing.moveTowardAim) return false;

        const float close = 0.3f;
        if (aimTarget != null && !aimTarget.IsDead)
        {
            if (EdgeDistanceTo(aimTarget) > close) direction = FlatDirectionTo(aimTarget.transform.position);
        }
        else if (hasAimPoint)
        {
            Vector3 to = aimPoint - transform.position;
            to.y = 0f;
            if (to.magnitude > close) direction = to.normalized;
        }
        return true;
    }

    // True = the press became the next combo step.
    private bool QueueComboInput()
    {
        if (chainPending || activeAttack == null || activeAttack.nextInCombo == null) return false;
        if (swingTime < activeAttack.comboInputOpens) return false;   // too early: mashing, ignored

        comboQueued = true;
        TryChainCombo();   // already past comboChainAt? chain right now
        return comboQueued || chainPending;
    }

    // Runs on a press and every frame of the swing: fires the queued step once the swing
    // reaches comboChainAt (always after the contact frame, so this swing's hit still lands).
    private void TryChainCombo()
    {
        if (!comboQueued || chainPending || activeAttack == null) return;
        if (swingTime < activeAttack.comboChainAt) return;

        // Weapon swapped mid-combo: the chain belongs to the old weapon, drop it.
        AbilityDefinition head = equipmentManager != null ? equipmentManager.CurrentAttack : null;
        if (head != comboRoot)
        {
            comboQueued = false;
            return;
        }

        chainPending = true;
        StartAttack(activeAttack.nextInCombo, ComboNextHash);
    }

    // How much the player may move right now (0-1). Read by PlayerController every
    // FixedUpdate. Only reads what the swing already tracks - no new timing.
    public float MoveFactor
    {
        get
        {
            if (StandStill) return 0f;
            if (attackMovement == AttackMovement.Free || !IsAttacking || activeAttack == null) return 1f;
            if (cutByMovement) return 1f; // already walking out of it
            return activeAttack.moveWhileAttacking; //committed /rooted part
        }
    }

    public void TryCancelIntoMovement()
    {
        if (StandStill) return;   // not walking, so nothing to cut the swing for
        if (attackMovement != AttackMovement.RootThenCancel || cutByMovement) return;
        if (!IsAttacking || chainPending || !contactDone || activeAttack == null) return;
        if (swingTime < activeAttack.moveCancelFrom) return;

        cutByMovement = true;
        if(animator != null) animator.CrossFade(LocomotionHash, 0.1f);
    }

    private static readonly int LocomotionHash = Animator.StringToHash("Base Layer.Locomotion");

    // Called by PlayerClass after it spawns the class's visual.
    public void SetAnimator(Animator a) => animator = a;

    // Called by PlayerClass on a runtime class switch: the old Animator is destroyed,
    // so its OnStateExit never arrives. Clear everything a swing could have left behind.
    public void ResetAttackState()
    {
        attackStatesActive = 0;
        comboQueued        = false;
        chainPending       = false;
        swingTime          = 0f;
        activeAttack       = null;
        nextAttackTime     = 0f;
        bufferedPressTime  = -1f;   // a press made before a class switch must not fire after it
        bufferedSkillTime  = -1f;
        skillReadyAt.Clear();       // new class, new skills: start ready
        contactDone        = false;
        cutByMovement = false;
        CancelApproach();
        holding = false;
        CancelLeap();               // the old animator is gone - its landing will never come
    }

    // A dash cuts the swing (PlayerDash). The Animator leaves the attack state through the
    // Dash transition; until it is gone, its updates and contact events are ignored. The leap
    // path is NOT cancelled here - the dash has just taken it over.
    public void AbortForDash()
    {
        if (!IsAttacking) return;
        abortedByDash = true;
        leapPhase = LeapPhase.None;   // forget the leap without touching the controller
        comboQueued = false;
        chainPending = false;
        bufferedPressTime = -1f;
        if (animator != null) animator.ResetTrigger(ComboNextHash);
    }

    // --- called by PlayerAttackState (the StateMachineBehaviour) ---
    public void OnAttackAnimationStart(int stateHash)
    {
        attackStatesActive++;
        currentSwingHash = stateHash;
        swingTime = 0f;
        chainPending = false;
    }

    public void OnAttackAnimationUpdate(int stateHash, float normalizedTime)
    {
        // During a combo crossfade BOTH attack states update; only the newest one counts.
        if (abortedByDash || stateHash != currentSwingHash || chainPending) return;

        // A looping clip counts 0, 1, 2...: spread over all its loops, so 0-1 is the whole attack.
        int loops = activeAttack != null ? Mathf.Max(1, activeAttack.animationLoops) : 1;
        swingTime = normalizedTime / loops;
        UpdateLeap();
        TryChainCombo();
        TryCancelIntoQueued();
    }

    // Cancel window: a queued skill / attack cuts this swing's follow-through instead of
    // waiting for the clip's end. Never before the hit (contactDone), never before cancelFrom,
    // and never into the SAME clip (a state crossfading into itself would make swingTime
    // jump between the old and new copy) - repeating an attack waits for the normal end.
    private void TryCancelIntoQueued()
    {
        if (chainPending || !contactDone || activeAttack == null) return;
        if (swingTime < activeAttack.cancelFrom) return;

        AbilityDefinition next = null;
        bool isSkill = false;
        if (bufferedSkillTime >= 0f && Time.time - bufferedSkillTime <= queueTime &&
            CurrentSkill != null && SkillCooldownLeft(CurrentSkill) <= 0f)
        {
            next = CurrentSkill;
            isSkill = true;
        }
        else if (bufferedPressTime >= 0f && Time.time - bufferedPressTime <= queueTime)
        {
            next = equipmentManager != null ? equipmentManager.CurrentAttack : null;
        }
        if (next == null || next.animatorIndex == activeAttack.animatorIndex) return;

        bufferedPressTime = -1f;
        bufferedSkillTime = -1f;
        chainPending = true;   // same handshake as a combo step
        if (isSkill)
        {
            comboRoot = null;
            skillReadyAt[next] = Time.time + next.cooldown;
            StartAttack(next, ComboNextHash);
            GameEvents.SkillUsed(next.cooldown);
        }
        else
        {
            comboRoot = next;      // a fresh basic attack starts its own chain
            StartAttack(next, ComboNextHash);
        }
    }

    public void OnAttackAnimationEnd()
    {
        attackStatesActive = Mathf.Max(0, attackStatesActive - 1);
        if (attackStatesActive > 0) return;   // old half of a combo crossfade - the chain goes on

        // The chain is over: finished normally, or interrupted (Hit_A, death, a dash).
        CancelLeap();          // interrupted mid-air: stop; landed normally: nothing to stop
        abortedByDash = false;
        comboQueued = false;
        chainPending = false;
        if (animator != null) animator.ResetTrigger(ComboNextHash);   // never let it fire later
        nextAttackTime = Time.time + attackRecovery; // clock starts when the LAST swing ends
    }

    // Runs every animator update of the swing. The clip's normalized time is the clock:
    // leapFrom = take-off, leapTo = landing. No seconds, no clip lengths.
    private void UpdateLeap()
    {
        if (activeAttack == null || activeAttack.leapDistance <= 0f) return;

        if (leapPhase == LeapPhase.None && swingTime >= activeAttack.leapFrom)
            StartLeap();

        if (leapPhase != LeapPhase.Flying) return;

        float p = Mathf.InverseLerp(activeAttack.leapFrom, activeAttack.leapTo, swingTime);
        if (controller != null) controller.SetLeapProgress(p);
        if (swingTime >= activeAttack.leapTo) LandLeap();
    }

    // Take-off: pick where to land, hand the path to the controller, and speed up the airborne
    // part for a short leap so the airtime follows the distance (D2 style: near = quick chop).
        private void StartLeap()
    {
        leapPhase = LeapPhase.Flying;

        // Aim: stick / WASD direction, else where the player faces.
        Vector3 aim = controller != null ? controller.MoveInput : Vector3.zero;
        aim.y = 0f;
        if (aim.sqrMagnitude < 0.01f) aim = transform.forward;
        aim.y = 0f;
        aim.Normalize();

        float wanted = activeAttack.leapDistance;   // no target: the full distance (escape)
        Vector3 dir = aim;

        if (aimTarget != null && !aimTarget.IsDead)
        {
            // Mouse on an enemy: land in front of it (or as close as the leap reaches).
            Vector3 to = aimTarget.transform.position - transform.position;
            to.y = 0f;
            float selfRadius = CombatSelf != null ? CombatSelf.Radius : 0.5f;
            if (to.sqrMagnitude > 0.0001f) dir = to.normalized;
            wanted = Mathf.Min(wanted, Mathf.Max(0f, to.magnitude - aimTarget.BodyRadius - selfRadius - LeapGap));
        }
        else if (hasAimPoint)
        {
            // Mouse on the ground: land on that point (or the full distance toward it).
            Vector3 to = aimPoint - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.0001f) dir = to.normalized;
            wanted = Mathf.Min(wanted, to.magnitude);
        }
        else
        {
            // Q / SKILL button: the nearest enemy in the leap cone.
            Enemy target = FindLeapTarget(aim, out float edgeDistance);
            if (target != null)
            {
                Vector3 toTarget = target.transform.position - transform.position;
                toTarget.y = 0f;
                if (toTarget.sqrMagnitude > 0.0001f) dir = toTarget.normalized;
                wanted = Mathf.Min(wanted, edgeDistance);
            }
        }

        float distance = controller != null ? controller.BeginLeap(dir, wanted) : 0f;

        // Full distance = the ability's own speed; half the distance = twice as fast, and so on.
        // 0 (enemy already in reach, or a wall) = the cap: a quick hop in place, then the chop.
        float speedUp = Mathf.Clamp(activeAttack.leapDistance / Mathf.Max(distance, 0.01f),
                                    1f, Mathf.Max(1f, activeAttack.leapMaxSpeedUp));
        if (animator != null)
            animator.SetFloat(AttackSpeedHash, activeAttack.animationSpeed * attackSpeed * speedUp);
    }

    // Landing: the chop plays at the ability's normal speed again, so it always hits after touchdown.
    private void LandLeap()
    {
        if (leapPhase != LeapPhase.Flying) return;
        leapPhase = LeapPhase.Done;
        if (controller != null) controller.FinishLeap();
        if (animator != null && activeAttack != null)
            animator.SetFloat(AttackSpeedHash, activeAttack.animationSpeed * attackSpeed);
    }

    // Interruption / new swing / class switch. Leaves the Animator alone (the new swing sets its own speed).
    private void CancelLeap()
    {
        if (leapPhase == LeapPhase.Flying && controller != null) controller.CancelLeap();
        leapPhase = LeapPhase.None;
    }

    // Nearest living enemy inside the aim cone whose EDGE is within leapDistance.
    // edgeDistance = how far to travel to stand right in front of it.
    // Later, mouse targeting replaces this with the clicked enemy / ground point.
    private Enemy FindLeapTarget(Vector3 aim, out float edgeDistance)
    {
        edgeDistance = 0f;
        float selfRadius = CombatSelf != null ? CombatSelf.Radius : 0.5f;
        float maxDistance = activeAttack.leapDistance;

        Enemy best = null;
        float bestCentre = float.MaxValue;
        Collider[] hits = Physics.OverlapSphere(transform.position, maxDistance + selfRadius + 3f, enemyLayers);
        foreach (Collider c in hits)
        {
            Enemy e = c.GetComponent<Enemy>();
            if (e == null || e.IsDead) continue;

            Vector3 to = e.transform.position - transform.position;
            to.y = 0f;
            float centre = to.magnitude;
            if (centre - e.BodyRadius - selfRadius > maxDistance) continue;   // out of reach
            if (centre > 0.0001f && Vector3.Angle(aim, to) > activeAttack.leapTargetAngle / 2f) continue;

            if (centre < bestCentre)
            {
                best = e;
                bestCentre = centre;
            }
        }

        if (best != null)
            edgeDistance = Mathf.Max(0f, bestCentre - best.BodyRadius - selfRadius - LeapGap);
        return best;
    }

     // --- called by an Animation Event on the contact frame ---
    // The clip decides WHEN, the ability's delivery decides HOW.
    public void DealAttackDamage()
    {
        if (activeAttack == null || abortedByDash) return;
        contactDone = true;   // the hit is out - the cancel window may open now
        SpawnContactVfx();
        SpawnGroundIce();

        if (activeAttack.delivery == AbilityDelivery.Summon)
        {
            // Summons scale with the character, not the weapon: no item damageBonus
            // (the Axe's +25 on every skeleton hit would be absurd).
            int summonDamage = Mathf.Max(1, Mathf.RoundToInt(baseAttackDamage * activeAttack.damageMultiplier));
            if (playerSummons != null) playerSummons.Spawn(activeAttack, summonDamage);
            else Debug.LogWarning("PlayerAttack: Summon ability but no PlayerSummons on the Player.");
            return;
        }

        int bonus = equipmentManager != null ? equipmentManager.GetTotalDamageBonus() : 0;
        int totalDamage = Mathf.RoundToInt(baseAttackDamage * activeAttack.damageMultiplier) + bonus;

        if (activeAttack.delivery == AbilityDelivery.Projectile)
        {
            FireProjectile(activeAttack, totalDamage);
            return;   // the arrow plays the hit sound when (if) it lands
        }

        // Area attack (leap landing): everything around the player. Else the hit sphere in front.
        bool area = activeAttack.aoeRadius > 0f;
        if (!area && attackPoint == null) return;
        Vector3 centre = area ? transform.position : attackPoint.position;
        float radius = area ? activeAttack.aoeRadius : activeAttack.range;

        Collider[] hitEnemies = Physics.OverlapSphere(centre, radius, enemyLayers);
        HitImpact impact = HitImpact.From(activeAttack);
        float arc = activeAttack.hitAngle > 0f ? activeAttack.hitAngle : meleeHitAngle;

        bool hitSomething = false;
        bool hitBody = false;   // not only shields: they have their own sound

        foreach (Collider enemy in hitEnemies)
        {
            // Front arc only (not for an area attack). Flat direction + Vector3.Angle = a real
            // angle, independent of distance. An enemy standing inside the player always counts.
            Vector3 toEnemy = enemy.transform.position - transform.position;
            toEnemy.y = 0f;
            if (!area && toEnemy.sqrMagnitude > 0.0001f &&
                Vector3.Angle(transform.forward, toEnemy) > arc / 2f)
                continue;

            Enemy enemyComponent = enemy.GetComponent<Enemy>();
            if (enemyComponent != null && !enemyComponent.IsDead)
            {
                if (enemyComponent.TakeDamage(totalDamage, activeAttack.damageType, CombatSelf, impact)) hitBody = true;
                hitSomething = true;
            }
        }

        // Once per swing, not once per enemy - a cleave through 3 skeletons is one impact.
        if (hitSomething)
        {
            if (hitBody) PlayHitSound(activeAttack);
            GameEvents.HitStop(animator, activeAttack.hitStop);   // the attacker's side of the hit stop
        }
        if (activeAttack.shake > 0f && (hitSomething || area))
            GameEvents.CameraShake(activeAttack.shake);
    }

    // Slash / landing dust / cast flash, from the ability. Visual only.
    private void SpawnContactVfx()
    {
        if (activeAttack.contactVfx == null) return;

        bool projectile = activeAttack.delivery == AbilityDelivery.Projectile;
        Vector3 at = projectile && firePoint != null
            ? firePoint.position
            : transform.position + Vector3.up * activeAttack.contactVfxHeight;
        Quaternion rotation = transform.rotation * Quaternion.Euler(0f, activeAttack.contactVfxYaw, 0f)
                                                 * Quaternion.Euler(0f, 0f, activeAttack.contactVfxRoll);

        GameObject vfx = Instantiate(activeAttack.contactVfx, at, rotation);
        ScaleEffect(vfx, activeAttack.contactVfxScale);
        // A slash travels with the player; dust stays where it was kicked up.
        if (vfx.GetComponent<SlashVfx>() != null) vfx.transform.SetParent(transform, true);
        Destroy(vfx, 3f);
    }

    // Size and time come from the hit itself, so the ice shows exactly who is in reach.
    private void SpawnGroundIce()
    {
        if (activeAttack.groundIce == null || controller == null) return;
        float radius = activeAttack.aoeRadius > 0f ? activeAttack.aoeRadius : activeAttack.range;
        GroundIce ice = Instantiate(activeAttack.groundIce, transform.position, Quaternion.identity);
        ice.Play(radius, activeAttack.freezeDuration, controller.groundLayers);   // removes itself
    }

    // Particle systems ignore their parent's scale unless told otherwise.
    private static void ScaleEffect(GameObject effect, float scale)
    {
        if (Mathf.Approximately(scale, 1f) || scale <= 0f) return;
        effect.transform.localScale *= scale;
        foreach (ParticleSystem ps in effect.GetComponentsInChildren<ParticleSystem>(true))
        {
            ParticleSystem.MainModule main = ps.main;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        }
    }

    private void FireProjectile(AbilityDefinition ability, int damage)
    {
        if (ability.projectilePrefab == null)
        {
            Debug.LogWarning($"{ability.name}: delivery is Projectile but projectilePrefab is empty.");
            return;
        }

        Transform origin = firePoint != null ? firePoint : transform;

        // Flat: the arrow flies parallel to the ground at fire-point height.
        // Direction: the target's position right now, else the cursor, else facing.
        Vector3 forward = transform.forward;
        if (aimTarget != null && !aimTarget.IsDead)
        {
            Vector3 fromHand = aimTarget.transform.position - origin.position;
            fromHand.y = 0f;
            Vector3 fromBody = FlatDirectionTo(aimTarget.transform.position);
            // Target closer than the fire point: aim from the body, or it would fly backwards.
            if (Vector3.Dot(fromHand, fromBody) > 0.1f) forward = fromHand.normalized;
            else if (fromBody != Vector3.zero) forward = fromBody;
        }
        else if (aimDirection != Vector3.zero)
        {
            forward = aimDirection;
        }
        forward.y = 0f;

        // Rotation is set by Launch (direction + the prefab's model offset).
        ArrowProjectile arrow = Instantiate(ability.projectilePrefab, origin.position, Quaternion.identity);
        ScaleEffect(arrow.gameObject, ability.projectileScale);
        arrow.Launch(this, ability, damage, forward);
    }

    // Called by ArrowProjectile on an enemy hit. The arrow may land after the next swing
    // started, so it passes its own ability instead of us reading activeAttack.
    // (No hit stop for the shooter: the bolt lands long after the cast.)
    // hitBody false = a shield caught it, which has its own sound.
    public void OnProjectileHit(AbilityDefinition ability, bool hitBody)
    {
        if (hitBody) PlayHitSound(ability);
        if (ability != null && ability.shake > 0f) GameEvents.CameraShake(ability.shake);
    }

    // Contact-frame event: the SWING sound, hit or miss.
    // The AudioSource's own clip is an impact sound, so no fallback here.
    public void PlayAttackSound()
    {
        if (attackSound == null || activeAttack == null) return;

        // One random pitch per swing. The hit sound fires on the same frame and shares it,
        // so changing pitch here can't bend a sound that's already playing.
        attackSound.pitch = 1f + UnityEngine.Random.Range(-pitchVariation, pitchVariation);

        AudioClip swing = AbilityDefinition.Pick(activeAttack.swingSounds);
        if (swing != null) attackSound.PlayOneShot(swing);
    }

    // Called from DealAttackDamage only when something was hit.
    private void PlayHitSound(AbilityDefinition ability)
    {
        if (attackSound == null) return;

        AudioClip hit = ability != null ? AbilityDefinition.Pick(ability.hitSounds) : null;
        if (hit != null) attackSound.PlayOneShot(hit);
        else attackSound.Play();   // fallback: AudioSource's own clip (sword-slice)
    }

    void OnDrawGizmosSelected()
    {
        if (attackPoint != null)
        {
            // equipmentManager is only cached in Start(), so resolve it here for edit mode.
            EquipmentManager eq = equipmentManager != null ? equipmentManager : GetComponent<EquipmentManager>();
            AbilityDefinition a = eq != null ? eq.CurrentAttack : null;

            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(attackPoint.position, a != null ? a.range : 1.5f);
        }

        DrawLeapGizmo();

        
    }


    // Leap reach + target cone of the class skill (only if it is a leap).
    // Circle = an enemy whose EDGE touches it is in reach. Cone = where a target is picked from.
    private void DrawLeapGizmo()
    {
        PlayerClass pc = playerClass != null ? playerClass : GetComponent<PlayerClass>();
        AbilityDefinition skill = pc != null ? pc.CurrentSkill : null;
        if (skill == null || skill.leapDistance <= 0f) return;

        float selfRadius = CombatSelf != null ? CombatSelf.Radius : 0.5f;
        float reach = skill.leapDistance + selfRadius;
        Vector3 centre = transform.position + Vector3.up * 0.05f;

        // Aim like StartLeap: stick / WASD in Play mode, else facing.
        Vector3 aim = controller != null ? controller.MoveInput : Vector3.zero;
        aim.y = 0f;
        if (aim.sqrMagnitude < 0.01f) aim = transform.forward;
        aim.y = 0f;
        if (aim.sqrMagnitude < 0.0001f) return;
        aim.Normalize();

        // Reach circle (Gizmos has no flat circle, so 48 line segments).
        Gizmos.color = new Color(0f, 1f, 1f, 0.5f);
        const int segments = 48;
        Vector3 prev = centre + Vector3.forward * reach;
        for (int i = 1; i <= segments; i++)
        {
            float rad = i * Mathf.PI * 2f / segments;
            Vector3 next = centre + new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad)) * reach;
            Gizmos.DrawLine(prev, next);
            prev = next;
        }

        // Cone edges + aim line.
        Gizmos.color = Color.cyan;
        float half = skill.leapTargetAngle / 2f;
        Gizmos.DrawLine(centre, centre + Quaternion.Euler(0f, -half, 0f) * aim * reach);
        Gizmos.DrawLine(centre, centre + Quaternion.Euler(0f,  half, 0f) * aim * reach);
        Gizmos.DrawLine(centre, centre + aim * reach);
    }



    
}


