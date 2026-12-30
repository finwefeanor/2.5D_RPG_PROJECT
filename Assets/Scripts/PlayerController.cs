using UnityEngine;

// ============================================================
//  PlayerController.cs  -  Player root
//  Movement for every class: walk / run (one ratio for all
//  classes), turning, falling, and the scripted paths of the
//  leap and the dash (no jump since Phase C - the DASH button
//  took its place).
//
//  Speeds:   moveSpeed is the RUN speed (set by PlayerClass from
//            the class). Walk = moveSpeed * walkSpeedRatio.
//            Caps Lock toggles walk / run. The joystick is analog
//            on top of that: a half tilt moves at half speed.
//  Animator: MoveSpeed (m/s) drives the Locomotion blend tree
//            (Idle 0 / Walk ~2.2 / Run ~5 / 6 / 7.5). IsGrounded
//            false (walking or dashing off a ledge) plays Jump_Idle
//            (falling), landing plays Jump_Land.
//  Slopes:   on the ground the body follows the surface (FollowGround)
//            instead of being thrown up by a rise and falling behind a
//            crest. Long climbs are slower (HillPace).
//  Paths:    BeginLeap / SetLeapProgress / FinishLeap / CancelLeap
//            move the body along a straight path whose progress
//            comes from an animation (leap: PlayerAttack, dash:
//            PlayerDash). Teleport = the Mage's blink.
//            No attacking in the air.
// ============================================================
[RequireComponent(typeof(Rigidbody))]
public class PlayerController : MonoBehaviour
{
    [Header("Movement")]
    [Tooltip("RUN speed in m/s. Overwritten by PlayerClass from the class definition.")]
    public float moveSpeed = 5f;

    [Tooltip("Walk speed as a fraction of run speed, the same for every class.")]
    [Range(0.1f, 1f)]
    public float walkSpeedRatio = 0.45f;

    [Tooltip("Start in run mode. Caps Lock toggles walk / run.")]
    public bool startRunning = true;

    public float turnSpeed = 1440f;   // degrees per second (snappy: a full turn-around in ~0.12 s)

    [Header("Falling")]
    [Tooltip("Gravity multiplier while airborne. >1 = snappier, less floaty fall.")]
    public float gravityMultiplier = 2f;

    [Tooltip("How fast you can change horizontal velocity in the air (m/s per second).")]
    public float airControl = 12f;

    [Tooltip("What counts as ground. Default excludes Player, Enemy, Ignore Raycast and UI.")]
    public LayerMask groundLayers = ~((1 << 2) | (1 << 5) | (1 << 6) | (1 << 7));

    [Tooltip("Radius of the ground probe at the feet.")]
    public float groundCheckRadius = 0.3f;

    [Tooltip("Walking off an edge only counts as falling after this many seconds (no anim flicker on bumps).")]
    public float coyoteTime = 0.12f;

    [Header("Slopes")]
    [Tooltip("The feet stay on ground that drops up to this far below them (metres). Deeper = falling.")]
    public float stickDistance = 0.4f;

    [Tooltip("Steepest rise it walks up like a slope, as height per metre (1.2 = 50 degrees). " +
             "Steeper, e.g. the edge of a step, is left to the physics.")]
    public float maxClimb = 1.2f;


    [Header("Leap (abilities with leapDistance > 0)")]
    [Tooltip("Height above the feet of the obstacle probe. Walls / rocks taller than this stop the leap.")]
    public float leapProbeHeight = 1f;

    [Tooltip("Radius of the obstacle probe.")]
    public float leapProbeRadius = 0.3f;

    [Tooltip("Safety cap on the horizontal speed while following the leap path (m/s).")]
    public float leapMaxSpeed = 30f;

    [Header("Animation (optional)")]
    public Animator animator;           // set by PlayerClass.BindVisual

    [Tooltip("Smoothing time (s) for the Animator's MoveSpeed float. 0 = instant.")]
    public float speedDampTime = 0.1f;

    [HideInInspector] public bool rootMotionActive = false; // set by CharacterMotor

    // --- state ---
    private Rigidbody rb;
    private PlayerAttack playerAttack;
    private PlayerApproach approach;     // walks to a clicked enemy when there is no stick input
    private VirtualJoystick joystick;
    private Vector3 movementDirection;   // magnitude 0..1

    private bool isRunning;
    private bool grounded = true;
    private float lastGroundedTime;
    private float footRadius = 0.45f;    // a bit thinner than the capsule, so walls beside it don't count
    private readonly HillPace hill = new HillPace();

    // --- leap (driven by PlayerAttack, see BeginLeap) ---
    private bool isLeaping;
    private bool leapFinishing;          // landed: one last step to the end point, then normal movement
    private Vector3 leapStart;
    private Vector3 leapDir;
    private float leapLength;
    private float leapProgress;          // 0..1 through the airborne window, fed by PlayerAttack
    private const float MinLeapDistance = 0.3f;   // shorter = chop in place, no travel

    public bool IsRunning => isRunning;
    public bool IsGrounded => grounded;
    // In the air (walked or dashed off a ledge). PlayerAttack / PlayerHealth read this.
    public bool IsAirborne => !grounded;

    public bool IsLeaping => isLeaping;
    // Current stick / WASD direction (length 0..1). PlayerAttack aims the leap with it.
    public Vector3 MoveInput => movementDirection;
    // Where the body really goes: the stick / WASD, else an attack that steers itself
    // (whirlwind), else the walk to a clicked enemy.
    private Vector3 WalkDirection
    {
        get
        {
            if (movementDirection.sqrMagnitude > 0.01f) return movementDirection;
            if (playerAttack != null && playerAttack.TryGetSwingMove(out Vector3 swingMove)) return swingMove;
            return approach != null ? approach.Direction : movementDirection;
        }
    }

    static readonly int MoveSpeedHash = Animator.StringToHash("MoveSpeed");
    static readonly int IsGroundedHash = Animator.StringToHash("IsGrounded");

    void Awake()
    {
        isRunning = startRunning;
    }

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        rb.constraints = RigidbodyConstraints.FreezeRotation; // the capsule must not tip over
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        playerAttack = GetComponent<PlayerAttack>();
        approach = GetComponent<PlayerApproach>();
        joystick = VirtualJoystick.Instance;
        lastGroundedTime = Time.time;
        CapsuleCollider capsule = GetComponent<CapsuleCollider>();
        if (capsule != null) footRadius = capsule.radius * transform.lossyScale.x * 0.9f;
    }

    void Update()
    {
        float h = Input.GetAxisRaw("Horizontal");
        float v = Input.GetAxisRaw("Vertical");

        if (joystick != null && Mathf.Abs(h) < 0.01f && Mathf.Abs(v) < 0.01f)
        {
            h = joystick.Horizontal;
            v = joystick.Vertical;
        }

        // Keyboard diagonals are 1.41 long, the joystick gives 0..1: clamp to 1 so diagonals
        // are not faster and stick tilt sets the speed.
        movementDirection = Vector3.ClampMagnitude(new Vector3(h, 0f, v), 1f);

        if (playerAttack != null && WalkDirection.sqrMagnitude > 0.01f)
            playerAttack.TryCancelIntoMovement();

        if (Input.GetKeyDown(KeyCode.CapsLock)) isRunning = !isRunning;
        // Space = DASH (PlayerDash).

        if (animator != null)
        {
            Vector3 vector3 = rb.linearVelocity;
            float realSpeed = new Vector3(vector3.x, 0f, vector3.z).magnitude;
            float speed = grounded ? realSpeed: 0f;
            //If the run/idle blend flickers when you stand against a wall (tiny physics jitter), cut out the noise:
            // float speed = grounded && realSpeed > 0.1f ? realSpeed : 0f; 
            animator.SetFloat(MoveSpeedHash, speed, speedDampTime, Time.deltaTime);
            // Free / slow-walk attacks: legs run from layer 1 while the upper body swings.
            // Standing still or not attacking: weight 0, the full-body clip plays as before.
            // A leap moves fast but the feet are in the air: the full-body clip plays, no running legs.
            bool legsRun = playerAttack != null && playerAttack.IsAttacking && realSpeed > 0.1f && !isLeaping &&
                           !playerAttack.IsFullBodySwing;
            float w = Mathf.MoveTowards(animator.GetLayerWeight(1), legsRun ? 1f : 0f, Time.deltaTime / 0.1f);
            animator.SetLayerWeight(1, w);
            // Coyote time: a short step off a ledge doesn't flash the falling pose.
            bool animGrounded = grounded || Time.time - lastGroundedTime < coyoteTime;
            animator.SetBool(IsGroundedHash, animGrounded);
        }
    }

    private float CurrentSpeed => moveSpeed * (isRunning ? 1f : walkSpeedRatio) * hill.Factor;

    // Called at the take-off of a leap (PlayerAttack) or a dash (PlayerDash). Turns to dir,
    // shortens the path for walls and missing ground, and returns the distance that will really
    // be travelled (0 = in place). maxDrop: how far below the start the end point may be
    // (leap 3 m; a dash may carry you down from high ground).
    public float BeginLeap(Vector3 dir, float wanted, float maxDrop = 3f)
    {
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) return 0f;
        dir.Normalize();

        rb.rotation = Quaternion.LookRotation(dir);   // face the leap (and the target) at take-off

        float distance = ClearLeapDistance(dir, wanted, maxDrop, out _);
        leapFinishing = false;
        if (distance < MinLeapDistance)
        {
            isLeaping = false;
            return 0f;
        }

        isLeaping = true;
        leapStart = rb.position;
        leapDir = dir;
        leapLength = distance;
        leapProgress = 0f;
        return distance;
    }

    // PlayerAttack, every animator update inside the window: 0 = take-off, 1 = landing.
    public void SetLeapProgress(float p)
    {
        leapProgress = Mathf.Clamp01(p);
    }

    // Landing: one more physics step onto the end point, then normal movement takes over.
    // (Stopping right here would lose the last frame's worth of distance.)
    public void FinishLeap()
    {
        if (!isLeaping) return;
        leapProgress = 1f;
        leapFinishing = true;
    }

    // Interrupted (class switch, swing ended early): stop where we are.
    public void CancelLeap()
    {
        if (!isLeaping) return;
        isLeaping = false;
        leapFinishing = false;
        if (rb != null)
        {
            Vector3 v = rb.linearVelocity;
            rb.linearVelocity = new Vector3(0f, v.y, 0f);
        }
    }

    // Mage blink: jump to the end of the cleared path at once (walls / edges as for a leap).
    // Returns the distance moved.
    public float Teleport(Vector3 dir, float wanted, float maxDrop)
    {
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) return 0f;
        dir.Normalize();

        CancelLeap();
        Quaternion face = Quaternion.LookRotation(dir);
        float distance = ClearLeapDistance(dir, wanted, maxDrop, out Vector3 landing);
        if (distance < MinLeapDistance)
        {
            rb.rotation = face;
            return 0f;
        }

        PlaceBody(landing, face);
        return distance;
    }

    // Rogue Shadow Step: appear at this exact spot, facing lookAt - if a body fits there.
    // False (nothing moved) when there is no ground, a wall is in the way, or, with
    // avoidLayers, somebody already stands there.
    public bool TryTeleportTo(Vector3 point, Vector3 lookAt, float maxDrop, LayerMask avoidLayers)
    {
        if (!Physics.Raycast(point + Vector3.up * 3f, Vector3.down, out RaycastHit ground, 3f + maxDrop,
                             groundLayers, QueryTriggerInteraction.Ignore)) return false;

        Vector3 chest = ground.point + Vector3.up * leapProbeHeight;
        if (Physics.CheckSphere(chest, leapProbeRadius, groundLayers, QueryTriggerInteraction.Ignore)) return false;
        if (!HasClearLine(lookAt, ground.point)) return false;   // the wrong side of a wall
        if (Physics.CheckSphere(chest, leapProbeRadius, avoidLayers, QueryTriggerInteraction.Ignore)) return false;

        Vector3 look = lookAt - ground.point;
        look.y = 0f;
        CancelLeap();
        PlaceBody(ground.point, look.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(look) : rb.rotation);
        return true;
    }

    // No wall between two ground points (checked at chest height).
    public bool HasClearLine(Vector3 a, Vector3 b)
    {
        Vector3 up = Vector3.up * leapProbeHeight;
        return !Physics.Linecast(a + up, b + up, groundLayers, QueryTriggerInteraction.Ignore);
    }

    private void PlaceBody(Vector3 position, Quaternion face)
    {
        // Set both, so interpolation doesn't smear the body across the gap for a frame.
        rb.position = position;
        rb.rotation = face;
        transform.SetPositionAndRotation(position, face);
        Vector3 v = rb.linearVelocity;
        rb.linearVelocity = new Vector3(0f, Mathf.Min(0f, v.y), 0f);
        GameEvents.PlayerTeleported();
    }

    // Dash: the body slips through enemies and summons (like the Mage's blink) instead of
    // stopping at them. Walls still block - only these layers are ignored, only while the dash moves.
    public void SetPassThroughEnemies(bool on)
    {
        if (rb == null) return;
        int enemies = LayerMask.GetMask("Enemy", "Summon");
        rb.excludeLayers = on ? (rb.excludeLayers | enemies) : (rb.excludeLayers & ~enemies);
    }

    // How far we can go along dir: stop before walls, and step back until the end point has
    // ground under it no deeper than maxDrop (no leaping / dashing off the island edge).
    // landing = the ground point at the end.
    private float ClearLeapDistance(Vector3 dir, float wanted, float maxDrop, out Vector3 landing)
    {
        landing = rb.position;
        Vector3 origin = rb.position + Vector3.up * leapProbeHeight;
        if (Physics.SphereCast(origin, leapProbeRadius, dir, out RaycastHit wall, wanted,
                               groundLayers, QueryTriggerInteraction.Ignore))
            wanted = Mathf.Max(0f, wall.distance - 0.1f);

        for (float d = wanted; d >= MinLeapDistance; d -= 0.5f)
        {
            Vector3 above = rb.position + dir * d + Vector3.up * 3f;
            if (Physics.Raycast(above, Vector3.down, out RaycastHit ground, 3f + maxDrop,
                                groundLayers, QueryTriggerInteraction.Ignore))
            {
                landing = ground.point;
                return d;
            }
        }
        return 0f;
    }

    void FixedUpdate()
    {
        UpdateGrounded();
        hill.Track(rb.position);
        if (rootMotionActive) return; // let CharacterMotor drive the Rigidbody instead

        if (isLeaping)
        {
            // Follow the leap path: the clip's progress says how far along we should be.
            // Velocity = what reaches that point in one step (capped), so the body arrives
            // exactly when the clip shows the landing, at any playback speed.
            Vector3 target = leapStart + leapDir * (leapLength * leapProgress);
            Vector3 toTarget = target - rb.position;
            toTarget.y = 0f;
            Vector3 h = Vector3.ClampMagnitude(toTarget / Time.fixedDeltaTime, leapMaxSpeed);

            Vector3 v = rb.linearVelocity;
            if (grounded) v.y = FollowGround(h, v.y);
            else v.y += Physics.gravity.y * (gravityMultiplier - 1f) * Time.fixedDeltaTime;
            rb.linearVelocity = new Vector3(h.x, v.y, h.z);

            if (leapFinishing) isLeaping = false;   // that was the step onto the end point
            return;
        }

        float moveFactor = playerAttack != null ? playerAttack.MoveFactor : 1f;
        Vector3 walk = WalkDirection;

        // A swing faces its aim until the hit; otherwise the body faces the movement.
        Vector3 face = Vector3.zero;
        if (playerAttack != null && playerAttack.TryGetAimFacing(out Vector3 aim)) face = aim;
        else if (moveFactor > 0f && walk.sqrMagnitude > 0.01f) face = walk;

        if (face != Vector3.zero)
        {
            Quaternion target = Quaternion.LookRotation(face);
            rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, target, turnSpeed * Time.fixedDeltaTime));
        }

        Vector3 desired = walk * CurrentSpeed * moveFactor;
        Vector3 vel = rb.linearVelocity;
        Vector3 horizontal = new Vector3(vel.x, 0f, vel.z);

        if (grounded)
        {
            horizontal = desired;   // full control on the ground
            vel.y = FollowGround(horizontal, vel.y);
        }
        else
        {
            horizontal = Vector3.MoveTowards(horizontal, desired, airControl * Time.fixedDeltaTime);
            vel.y += Physics.gravity.y * (gravityMultiplier - 1f) * Time.fixedDeltaTime;   // extra gravity
        }

        rb.linearVelocity = new Vector3(horizontal.x, vel.y, horizontal.z);
    }

    private void UpdateGrounded()
    {
        bool touching = Physics.CheckSphere(transform.position + Vector3.up * (groundCheckRadius - 0.1f),
                                            groundCheckRadius, groundLayers, QueryTriggerInteraction.Ignore);
        // Still rising = not landed yet, even if the probe brushes a ledge.
        bool landed = touching && rb.linearVelocity.y <= 0.5f;
        // Once on the ground it stays there while the ground is close: walking uphill rises too.
        bool nowGrounded = landed || (grounded && TryGetFootHeight(rb.position, out _));

        if (nowGrounded) lastGroundedTime = Time.time;
        grounded = nowGrounded;
    }

    // Height the feet rest at here: a ball the size of the capsule's end, lowered onto the ground.
    private bool TryGetFootHeight(Vector3 at, out float height)
    {
        const float above = 0.6f;
        Vector3 from = at + Vector3.up * (footRadius + above);
        bool hit = Physics.SphereCast(from, footRadius, Vector3.down, out RaycastHit ground, above + stickDistance,
                                      groundLayers, QueryTriggerInteraction.Ignore);
        height = hit ? from.y - ground.distance - footRadius : at.y;
        return hit;
    }

    // Vertical speed that puts the feet on the ground after this physics step.
    private float FollowGround(Vector3 horizontal, float current)
    {
        float step = Time.fixedDeltaTime;
        if (!TryGetFootHeight(rb.position + horizontal * step, out float height)) return current;

        float climb = height - rb.position.y;
        if (climb > horizontal.magnitude * step * maxClimb + 0.02f) return current;
        return climb / step - Physics.gravity.y * step;   // the physics takes one step of gravity off again
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = grounded ? Color.green : Color.red;
        Gizmos.DrawWireSphere(transform.position + Vector3.up * (groundCheckRadius - 0.1f), groundCheckRadius);
    }
}
