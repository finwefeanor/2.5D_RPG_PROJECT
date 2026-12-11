using UnityEngine;

// ============================================================
//  PlayerController.cs  -  Player root
//  Movement for every class: walk / run (one ratio for all
//  classes), turning, and a physics jump.
//
//  Speeds:   moveSpeed is the RUN speed (set by PlayerClass from
//            the class). Walk = moveSpeed * walkSpeedRatio.
//            Caps Lock toggles walk / run. The joystick is analog
//            on top of that: a half tilt moves at half speed.
//  Animator: MoveSpeed (m/s) drives the Locomotion blend tree
//            (Idle 0 / Walk ~2.2 / Run ~5). IsGrounded + Jump
//            drive Jump_Start -> Jump_Idle -> Jump_Land.
//  Jump:     the animation is the clock. RequestJump() only plays
//            Jump_Start (crouch); its JumpTakeoff event (frame 9)
//            calls JumpTakeoff(), which launches the Rigidbody.
//            No jumping while attacking, no attacking in the air.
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

    public float turnSpeed = 720f;   // degrees per second

    [Header("Jump")]
    [Tooltip("Peak height of a jump in metres.")]
    public float jumpHeight = 1.2f;

    [Tooltip("Gravity multiplier while airborne. >1 = snappier, less floaty jump.")]
    public float gravityMultiplier = 2f;

    [Tooltip("How fast you can change horizontal velocity in the air (m/s per second).")]
    public float airControl = 12f;

    [Tooltip("What counts as ground. Default excludes Player, Enemy, Ignore Raycast and UI.")]
    public LayerMask groundLayers = ~((1 << 2) | (1 << 5) | (1 << 6) | (1 << 7));

    [Tooltip("Radius of the ground probe at the feet.")]
    public float groundCheckRadius = 0.3f;

    [Tooltip("Walking off an edge only counts as falling after this many seconds (no anim flicker on bumps).")]
    public float coyoteTime = 0.12f;

    [Tooltip("If Jump_Start's JumpTakeoff event never arrives (e.g. a flinch cut the crouch), the jump " +
             "request is dropped after this long.")]
    public float takeoffTimeout = 0.6f;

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
    private VirtualJoystick joystick;
    private Vector3 movementDirection;   // magnitude 0..1

    private bool isRunning;
    private bool grounded = true;
    private float lastGroundedTime;
    private bool jumpPending;            // Jump_Start playing, waiting for JumpTakeoff
    private float jumpPendingSince;
    private bool leftGroundByJump;       // airborne because of a jump (not a fall)
    private float ignoreGroundUntil;     // right after takeoff the probe still touches the floor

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
    // True from the jump press until landing. PlayerAttack / PlayerHealth read this.
    public bool IsBusyJumping => jumpPending || !grounded;

    public bool IsLeaping => isLeaping;
    // Current stick / WASD direction (length 0..1). PlayerAttack aims the leap with it.
    public Vector3 MoveInput => movementDirection;

    static readonly int MoveSpeedHash = Animator.StringToHash("MoveSpeed");
    static readonly int JumpHash = Animator.StringToHash("Jump");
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
        joystick = VirtualJoystick.Instance;
        lastGroundedTime = Time.time;
    }

    void OnEnable()  { GameEvents.OnJumpPressed += RequestJump; }
    void OnDisable() { GameEvents.OnJumpPressed -= RequestJump; }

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

        if (playerAttack != null && movementDirection.sqrMagnitude > 0.01f)
            playerAttack.TryCancelIntoMovement();

        if (Input.GetKeyDown(KeyCode.CapsLock)) isRunning = !isRunning;
        if (Input.GetKeyDown(KeyCode.Space)) RequestJump();

        // Crouch was interrupted (flinch, death...) and the takeoff event never came.
        if (jumpPending && Time.time - jumpPendingSince > takeoffTimeout)
        {
            jumpPending = false;
            if (animator != null) animator.ResetTrigger(JumpHash);
        }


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
            bool legsRun = playerAttack != null && playerAttack.IsAttacking && realSpeed > 0.1f && !isLeaping;
            float w = Mathf.MoveTowards(animator.GetLayerWeight(1), legsRun ? 1f : 0f, Time.deltaTime / 0.1f);
            animator.SetLayerWeight(1, w);
            // Coyote time: a short step off a ledge doesn't flash the falling pose.
            bool animGrounded = grounded ||
                                (!leftGroundByJump && Time.time - lastGroundedTime < coyoteTime);
            animator.SetBool(IsGroundedHash, animGrounded);
        }
    }

    private float CurrentSpeed => moveSpeed * (isRunning ? 1f : walkSpeedRatio);

    // Space / JUMP button. Only starts the crouch; JumpTakeoff (animation event) launches.
    public void RequestJump()
    {
        if (!enabled || !grounded || jumpPending || rootMotionActive) return;
        if (playerAttack != null && playerAttack.IsAttacking) return;   // finish the swing first

        jumpPending = true;
        jumpPendingSince = Time.time;
        if (animator != null) animator.SetTrigger(JumpHash);
        else JumpTakeoff();   // no animator: jump right away
    }

    // Jump_Start clip, frame 9 (end of the crouch) - through PlayerAnimationEventRelay.
    public void JumpTakeoff()
    {
        if (!jumpPending) return;
        jumpPending = false;

        float g = -Physics.gravity.y * gravityMultiplier;
        Vector3 vel = rb.linearVelocity;
        vel.y = Mathf.Sqrt(2f * g * jumpHeight);   // v0 that reaches jumpHeight under gravity g
        rb.linearVelocity = vel;

        grounded = false;
        leftGroundByJump = true;
        ignoreGroundUntil = Time.time + 0.15f;
    }

    // Called by PlayerAttack at the leap's take-off. Turns to dir, shortens the leap for walls
    // and missing ground, and returns the distance that will really be travelled (0 = in place).
    public float BeginLeap(Vector3 dir, float wanted)
    {
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) return 0f;
        dir.Normalize();

        rb.rotation = Quaternion.LookRotation(dir);   // face the leap (and the target) at take-off

        float distance = ClearLeapDistance(dir, wanted);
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

    // How far we can leap along dir: stop before walls, and step back until the landing
    // spot has ground under it (no leaping off the island edge).
    private float ClearLeapDistance(Vector3 dir, float wanted)
    {
        Vector3 origin = rb.position + Vector3.up * leapProbeHeight;
        if (Physics.SphereCast(origin, leapProbeRadius, dir, out RaycastHit wall, wanted,
                               groundLayers, QueryTriggerInteraction.Ignore))
            wanted = Mathf.Max(0f, wall.distance - 0.1f);

        for (float d = wanted; d >= MinLeapDistance; d -= 0.5f)
        {
            Vector3 above = rb.position + dir * d + Vector3.up * 3f;
            if (Physics.Raycast(above, Vector3.down, 6f, groundLayers, QueryTriggerInteraction.Ignore))
                return d;
        }
        return 0f;
    }

    void FixedUpdate()
    {
        UpdateGrounded();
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
            if (!grounded) v.y += Physics.gravity.y * (gravityMultiplier - 1f) * Time.fixedDeltaTime;
            rb.linearVelocity = new Vector3(h.x, v.y, h.z);

            if (leapFinishing) isLeaping = false;   // that was the step onto the end point
            return;
        }

        float moveFactor = playerAttack != null ? playerAttack.MoveFactor : 1f;

        if (moveFactor > 0f && movementDirection.sqrMagnitude > 0.01f)
        {
            Quaternion target = Quaternion.LookRotation(movementDirection);
            rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, target, turnSpeed * Time.fixedDeltaTime));
        }

        Vector3 desired = movementDirection * CurrentSpeed * moveFactor;
        Vector3 vel = rb.linearVelocity;
        Vector3 horizontal = new Vector3(vel.x, 0f, vel.z);

        if (grounded)
            horizontal = desired;   // full control on the ground
        else
        {
            horizontal = Vector3.MoveTowards(horizontal, desired, airControl * Time.fixedDeltaTime);
            vel.y += Physics.gravity.y * (gravityMultiplier - 1f) * Time.fixedDeltaTime;   // extra gravity
        }

        rb.linearVelocity = new Vector3(horizontal.x, vel.y, horizontal.z);
    }

    private void UpdateGrounded()
    {
        bool touching = Time.time >= ignoreGroundUntil &&
                        Physics.CheckSphere(transform.position + Vector3.up * (groundCheckRadius - 0.1f),
                                            groundCheckRadius, groundLayers, QueryTriggerInteraction.Ignore);
        // Still rising = not landed yet, even if the probe brushes a ledge.
        bool nowGrounded = touching && rb.linearVelocity.y <= 0.5f;

        if (nowGrounded)
        {
            lastGroundedTime = Time.time;
            leftGroundByJump = false;
        }
        grounded = nowGrounded;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = grounded ? Color.green : Color.red;
        Gizmos.DrawWireSphere(transform.position + Vector3.up * (groundCheckRadius - 0.1f), groundCheckRadius);
    }
}
