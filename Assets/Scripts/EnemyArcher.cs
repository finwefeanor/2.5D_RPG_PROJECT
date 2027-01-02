// ============================================================
//  EnemyArcher.cs  -  Assets/Scripts/
//  Optional, on the enemy root next to Enemy: fights with a bow or
//  a crossbow (Enemy_8_Skeleton_Archer, Enemy_9_Skeleton_Crossbow).
//
//  A shot has clear steps, so the player can answer each of them:
//    Aim    - stands and turns with the target, the aim line shows it
//    Lock   - stops turning just before the shot: step aside now
//    Shoot  - the arrow flies straight along the line, never follows
//    Reload - crossbow only: stands there, go and hit it
//  Too close: it walks backwards, then runs away. Running fast
//  needs stamina; without it it runs slowly and is easy to catch.
//  After running it stands and shoots once before it runs again.
//
//  Cleverness decides what it does about other enemies in the way.
//
//  This decides what to do next. Enemy stays the owner of health,
//  stun, target and movement (Stand, RunTo, StepBackTo, Swing).
//  Enemy.attackRange = how far it shoots, attackDamage = the arrow,
//  attackRecovery = pause after a shot.
//
//  The Animator needs: Aiming, Reloading, StepsBack (bool), AimSpeed,
//  ReloadSpeed (float) - ArcherAnimationController has them.
// ============================================================
using UnityEngine;
using UnityEngine.AI;

public class EnemyArcher : MonoBehaviour
{
    public enum Cleverness
    {
        Simple,    // shoots even with a friend in the way
        Careful,   // waits until no friend is in the way
        Clever,    // walks to a place with a free line
        Expert     // the same, and aims ahead of a running target
    }

    private enum Step { Free, Aim, Shoot, Reload, Run }

    [Header("Behaviour")]
    [Tooltip("Simple = shoots even if a friend stands in the way. Careful = waits until the line is free. " +
             "Clever = walks to a place with a free line. Expert = also aims ahead of you when you run.")]
    public Cleverness cleverness = Cleverness.Simple;

    [Header("Shot")]
    public ArrowProjectile projectilePrefab;
    [Tooltip("Metres per second.")]
    public float projectileSpeed = 14f;
    [Tooltip("Metres in front of the body and above the feet where the arrow starts (times its scale).")]
    public Vector2 muzzle = new Vector2(0.9f, 1.05f);
    [Tooltip("Armour points one point of damage costs. 1 = normal, 2 = crossbow: eats armour twice as fast.")]
    [Min(0f)] public float armourDamage = 1f;
    [Tooltip("Share of the damage for other enemies it hits. 0 = the arrow flies through them.")]
    [Range(0f, 1f)] public float friendDamage = 0.5f;
    [Tooltip("Seconds from raising the weapon to the shot. This is the warning for the player.")]
    public float aimTime = 1f;
    [Tooltip("The last part of it: it doesn't turn any more.")]
    public float lockTime = 0.2f;
    [Tooltip("Degrees per second while aiming. Low = running around it helps.")]
    public float aimTurnSpeed = 200f;

    [Header("Reload (crossbow)")]
    [Tooltip("Seconds after every shot. 0 = bow, no reload.")]
    public float reloadTime = 0f;
    public AudioClip[] reloadClips;
    [Tooltip("Bow: the string is drawn.")]
    public AudioClip[] aimClips;
    [Range(0f, 1f)] public float handlingVolume = 0.5f;

    [Header("Keeping its distance")]
    [Tooltip("Target closer than this (metres between the bodies): walks backwards between its shots.")]
    public float walkBackDistance = 6f;
    public float walkBackSpeed = 1.6f;
    [Tooltip("Target closer than this: turns around and runs away.")]
    public float runDistance = 3f;
    [Tooltip("Metres it runs before it stands again.")]
    public float runLength = 6f;
    [Tooltip("Speed with stamina. Without it runs at the enemy's moveSpeed. The Barbarian runs 6, the Rogue 7.")]
    public float sprintSpeed = 5.2f;
    [Tooltip("Seconds after a sprint until it can sprint again.")]
    public float staminaRefill = 8f;

    [Header("Clips (to fit them to the times above)")]
    [Tooltip("Seconds the aim clip takes at speed 1. Bow: the arrow is on the string at its end. 0 = clip speed.")]
    public float aimClipLength = 0f;
    public float reloadClipLength = 1.6f;
    [Tooltip("Metres per second of the feet: walking backwards / running with the weapon.")]
    public float backClipSpeed = 0.9f;
    public float runClipSpeed = 4.8f;

    [Header("Aim line (Settings -> Aim line switches it)")]
    public Material lineMaterial;

    [Header("What stops an arrow")]
    public LayerMask walls = ~((1 << 2) | (1 << 5) | (1 << 6) | (1 << 7) | (1 << 9));

    private static readonly int AimingHash = Animator.StringToHash("Aiming");
    private static readonly int ReloadingHash = Animator.StringToHash("Reloading");
    private static readonly int AimSpeedHash = Animator.StringToHash("AimSpeed");
    private static readonly int ReloadSpeedHash = Animator.StringToHash("ReloadSpeed");

    private const float Chest = 1f;            // metres above the target's feet
    private const float FriendWidth = 0.35f;   // a friend this close to the line is in the way
    private const float AimedAngle = 2f;       // degrees: looks at the target well enough to shoot
    private const float BraveTime = 4f;        // after running: this long at most without running again
    private const float ThinkEvery = 0.5f;     // seconds between two searches for a better place

    private Enemy enemy;
    private BowString bow;             // null = crossbow
    private AimLine line;
    private Step step = Step.Free;
    private float stepTime;            // seconds in this step
    private bool loaded = true;
    private float reloadLeft;
    private bool shotOut;              // the arrow of this shot has left
    private bool locked;
    private float lockedAt;
    private float lockToShot = 0.4f;   // measured with every shot, for aiming ahead
    private Vector3 aimedWay = Vector3.forward;   // where the arrow goes, fixed by the lock
    private Vector3 runGoal;
    private float runSpeed;
    private float runUntil;
    private float staminaAt;           // Time.time when it can sprint again
    private float braveUntil;          // > Time.time = doesn't run away again yet
    private float nextThink;
    private bool hasPlace;             // Clever: on the way to a place with a free line
    private Vector3 place;
    private Transform followed;        // for aiming ahead
    private Vector3 followedAt;
    private Vector3 followedSpeed;
    private static int lastReload = -1;
    private static int lastAim = -1;

    private bool Tired => Time.time < staminaAt;
    private float Size => transform.lossyScale.y;
    private Vector3 Muzzle => transform.position + transform.forward * (muzzle.x * Size) + Vector3.up * (muzzle.y * Size);

    // Speed of the feet in the running clip at playback 1, for Enemy.
    public float ClipSpeed(bool stepsBack) => stepsBack ? backClipSpeed : runClipSpeed;

    void Awake()
    {
        enemy = GetComponent<Enemy>();
        line = new AimLine(transform, lineMaterial);
    }

    void Start()
    {
        bow = GetComponentInChildren<BowString>();
        if (bow == null) return;
        foreach (Transform t in GetComponentsInChildren<Transform>())
            if (t.name == "handslot.r") bow.Bind(transform, enemy.animator, t);
    }

    void OnDestroy() => line.Destroy();

    // --- Called by Enemy ---------------------------------------------------

    // Every frame it has a target and is free to act (not stunned, not in the shooting clip).
    public void Tick(ICombatTarget target, float distance)
    {
        float dt = Time.deltaTime;
        stepTime += dt;
        Follow(target, dt);

        // Hurt: whatever it did is over. A half loaded crossbow keeps its progress.
        if (FootSync.Flinches(enemy.animator))
        {
            Interrupt();
            enemy.Stand(Vector3.zero, 0f);
            return;
        }

        if (step == Step.Shoot) Enter(Step.Free);   // the clip is over, or never started

        if (step != Step.Run && distance < runDistance && MayRun() && TryRun(target)) return;

        switch (step)
        {
            case Step.Run: TickRun(distance); break;
            case Step.Aim: TickAim(target, distance); break;
            case Step.Reload: TickReload(target); break;
            default: TickFree(target, distance); break;
        }
    }

    // Stunned, frozen, hurt, dead, nobody to shoot at.
    public void Interrupt()
    {
        if (step == Step.Free) return;
        Enter(Step.Free);
    }

    // The clip's contact event: the arrow leaves.
    public void Shoot()
    {
        if (step != Step.Shoot || shotOut) return;
        shotOut = true;
        lockToShot = Time.time - lockedAt;
        line.Hide();
        if (bow != null) bow.Release();
        braveUntil = 0f;
        if (reloadTime > 0f)
        {
            loaded = false;
            reloadLeft = reloadTime;
        }

        if (projectilePrefab == null) return;
        ArrowProjectile arrow = Instantiate(projectilePrefab, Muzzle, Quaternion.identity);
        arrow.LaunchFrom(enemy, this, aimedWay, enemy.attackRange + 6f);
    }

    // --- Steps ---------------------------------------------------------------

    private void Enter(Step next)
    {
        Animator a = enemy.animator;
        step = next;
        stepTime = 0f;
        locked = false;

        a.SetBool(AimingHash, next == Step.Aim);
        a.SetBool(ReloadingHash, next == Step.Reload);
        if (next != Step.Aim && next != Step.Shoot)
        {
            line.Hide();
            if (bow != null) bow.Release();
        }
    }

    private void TickFree(ICombatTarget target, float distance)
    {
        if (!loaded)
        {
            StartReload();
            return;
        }

        // Too far away, or a wall between them: get closer like everybody else.
        if (distance > enemy.attackRange || !WallFree(transform.position, target))
        {
            hasPlace = false;
            enemy.RunTo(target.Root.position, enemy.moveSpeed, 0.5f);
            return;
        }

        if (cleverness != Cleverness.Simple && FriendInWay(transform.position, target))
        {
            if (cleverness >= Cleverness.Clever && WalkToFreeLine(target)) return;
            KeepDistance(target, distance);   // wait for it
            return;
        }
        hasPlace = false;

        if (!enemy.ReadyToSwing)
        {
            KeepDistance(target, distance);
            return;
        }

        StartAim();
    }

    private void StartAim()
    {
        Enter(Step.Aim);
        shotOut = false;
        // The draw takes most of the aiming, then it holds the string for a moment.
        enemy.animator.SetFloat(AimSpeedHash,
            aimClipLength > 0f ? aimClipLength / Mathf.Max(0.05f, (aimTime - lockTime) * 0.85f) : 1f);
        lastAim = RandomSound.Layer(enemy.enemyAttackSound, aimClips, handlingVolume, lastAim);
    }

    private void TickAim(ICombatTarget target, float distance)
    {
        // Lost it behind a wall or far away. Once locked it shoots anyway.
        if (!locked && (distance > enemy.attackRange + 2f || !WallFree(transform.position, target)))
        {
            Interrupt();
            return;
        }

        Vector3 at = AimPoint(target);
        if (!locked)
        {
            enemy.Stand(at, aimTurnSpeed);
            Vector3 to = at - transform.position;
            to.y = 0f;
            bool aimed = Vector3.Angle(transform.forward, to) < AimedAngle;
            bool free = cleverness == Cleverness.Simple || !FriendInWay(transform.position, target);
            float lockAt = aimTime - lockTime;
            if (stepTime >= lockAt)
            {
                if (aimed && free) locked = true;
                else stepTime = lockAt;      // not yet: keeps aiming
                if (locked)
                {
                    lockedAt = Time.time;
                    aimedWay = WayTo(target);
                }
            }
        }
        else enemy.Stand(Vector3.zero, 0f);

        float drawn = Mathf.Clamp01(stepTime / Mathf.Max(0.05f, aimTime - lockTime));
        if (bow != null) bow.Nock(0.8f);
        Vector3 way = locked ? aimedWay : WayTo(target);
        line.Show(Muzzle, way, LineLength(way), drawn, locked);

        if (locked && stepTime >= aimTime)
        {
            step = Step.Shoot;
            stepTime = 0f;
            enemy.Swing();
            enemy.animator.SetBool(AimingHash, false);
        }
    }

    private void StartReload()
    {
        Enter(Step.Reload);
        enemy.animator.SetFloat(ReloadSpeedHash, reloadClipLength / Mathf.Max(0.1f, reloadTime));
        lastReload = RandomSound.Layer(enemy.enemyAttackSound, reloadClips, handlingVolume, lastReload);
    }

    private void TickReload(ICombatTarget target)
    {
        enemy.Stand(target.Root.position, aimTurnSpeed * 0.5f);
        reloadLeft -= Time.deltaTime;
        if (reloadLeft > 0f) return;
        loaded = true;
        Enter(Step.Free);
    }

    // Between two shots: backwards, with the face to the target, if it is near and there is room.
    private void KeepDistance(ICombatTarget target, float distance)
    {
        Vector3 away = transform.position - target.Root.position;
        away.y = 0f;
        bool near = distance < walkBackDistance && away.sqrMagnitude > 0.01f;
        Vector3 goal = transform.position + away.normalized * 1.5f;
        bool room = near && NavMesh.SamplePosition(goal, out NavMeshHit hit, 0.5f, NavMesh.AllAreas) &&
                    !NavMesh.Raycast(transform.position, hit.position, out _, NavMesh.AllAreas);

        if (room) enemy.StepBackTo(goal, walkBackSpeed, target.Root.position);
        else enemy.Stand(target.Root.position, enemy.turnSpeed);
    }

    // --- Running away ----------------------------------------------------------

    private bool MayRun()
    {
        if (Time.time < braveUntil || locked) return false;
        return step != Step.Reload || !Tired;   // too tired to sprint: it finishes loading first
    }

    private bool TryRun(ICombatTarget target)
    {
        Vector3 away = transform.position - target.Root.position;
        away.y = 0f;
        if (away.sqrMagnitude < 0.01f) away = -transform.forward;
        away.Normalize();
        float now = Vector3.Distance(transform.position, target.Root.position);

        // Straight away first, then more and more to the side.
        for (int i = 0; i < 7; i++)
        {
            float angle = (i + 1) / 2 * 35f * (i % 2 == 0 ? 1f : -1f);
            Vector3 goal = transform.position + Quaternion.Euler(0f, angle, 0f) * away * runLength;
            if (!NavMesh.SamplePosition(goal, out NavMeshHit hit, 1f, NavMesh.AllAreas)) continue;
            if (NavMesh.Raycast(transform.position, hit.position, out _, NavMesh.AllAreas)) continue;
            if (Vector3.Distance(hit.position, target.Root.position) < now + 1f) continue;

            bool sprints = !Tired;
            runSpeed = sprints ? sprintSpeed : enemy.moveSpeed;
            if (sprints) staminaAt = Time.time + runLength / sprintSpeed + staminaRefill;
            runGoal = hit.position;
            runUntil = Time.time + runLength / Mathf.Max(0.5f, runSpeed) + 1f;
            Enter(Step.Run);
            TickRun(0f);
            return true;
        }

        braveUntil = Time.time + 1f;   // in a corner: fights, looks again in a second
        return false;
    }

    private void TickRun(float distance)
    {
        Vector3 left = runGoal - transform.position;
        left.y = 0f;
        if (left.magnitude < 0.6f || Time.time >= runUntil)
        {
            braveUntil = Time.time + BraveTime;   // ends with its next shot
            Enter(Step.Free);
            return;
        }
        enemy.RunTo(runGoal, runSpeed, 0.1f);
    }

    // --- Lines -----------------------------------------------------------------

    private static Vector3 ChestOf(ICombatTarget target) => target.Root.position + Vector3.up * Chest;

    private bool WallFree(Vector3 from, ICombatTarget target) =>
        !Physics.Linecast(from + Vector3.up * (muzzle.y * Size), ChestOf(target), walls, QueryTriggerInteraction.Ignore);

    private bool FriendInWay(Vector3 from, ICombatTarget target)
    {
        Vector3 eye = from + Vector3.up * (muzzle.y * Size);
        Vector3 way = ChestOf(target) - eye;
        float length = way.magnitude - target.Radius;
        if (length <= 0.1f) return false;
        way /= way.magnitude;
        // All of them: the first one may be this archer itself.
        foreach (RaycastHit hit in Physics.SphereCastAll(eye, FriendWidth, way, length, 1 << gameObject.layer,
                                                         QueryTriggerInteraction.Ignore))
        {
            Enemy other = hit.collider.GetComponentInParent<Enemy>();
            if (other != null && other != enemy && !other.IsDead) return true;
        }
        return false;
    }

    // Clever: around the target to the nearest place nobody blocks. False = there is none.
    private bool WalkToFreeLine(ICombatTarget target)
    {
        if (Time.time >= nextThink)
        {
            nextThink = Time.time + ThinkEvery;
            hasPlace = false;
            Vector3 from = transform.position - target.Root.position;
            from.y = 0f;
            float radius = Mathf.Clamp(from.magnitude, runDistance + 2f, enemy.attackRange);
            for (int i = 1; i <= 10 && !hasPlace; i++)
            {
                float angle = (i + 1) / 2 * 15f * (i % 2 == 0 ? 1f : -1f);
                Vector3 spot = target.Root.position + Quaternion.Euler(0f, angle, 0f) * from.normalized * radius;
                if (!NavMesh.SamplePosition(spot, out NavMeshHit hit, 1f, NavMesh.AllAreas)) continue;
                if (!WallFree(hit.position, target) || FriendInWay(hit.position, target)) continue;
                place = hit.position;
                hasPlace = true;
            }
        }
        if (!hasPlace) return false;
        enemy.RunTo(place, enemy.moveSpeed, 0.1f);
        return true;
    }

    // Where to aim. Expert: where the target will be when the arrow arrives.
    private Vector3 AimPoint(ICombatTarget target)
    {
        Vector3 at = ChestOf(target);
        if (cleverness != Cleverness.Expert) return at;
        Vector3 then = at;
        for (int i = 0; i < 3; i++)   // the further he gets, the longer the arrow flies
        {
            float flight = Vector3.Distance(Muzzle, then) / Mathf.Max(1f, projectileSpeed);
            then = at + followedSpeed * (flight + lockToShot);
        }
        return then;
    }

    // The body only turns; up and down comes from the target's height.
    private Vector3 WayTo(ICombatTarget target)
    {
        Vector3 to = AimPoint(target) - Muzzle;
        float flat = Mathf.Max(1f, new Vector2(to.x, to.z).magnitude);
        return (transform.forward + Vector3.up * Mathf.Clamp(to.y / flat, -0.6f, 0.6f)).normalized;
    }

    private void Follow(ICombatTarget target, float dt)
    {
        Vector3 at = target.Root.position;
        if (followed != target.Root || dt <= 0f) followedSpeed = Vector3.zero;
        else
        {
            Vector3 speed = Vector3.ClampMagnitude((at - followedAt) / dt, 8f);   // a dash or blink doesn't count in full
            speed.y = 0f;
            followedSpeed = Vector3.Lerp(followedSpeed, speed, dt * 8f);
        }
        followed = target.Root;
        followedAt = at;
    }

    private float LineLength(Vector3 way)
    {
        float length = enemy.attackRange + 2f;
        return Physics.Raycast(Muzzle, way, out RaycastHit hit, length, walls, QueryTriggerInteraction.Ignore)
            ? hit.distance : length;
    }
}
