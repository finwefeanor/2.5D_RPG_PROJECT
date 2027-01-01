// ============================================================
//  PlayerDash.cs  -  Assets/Scripts/
//  Attach to the Player root.
//
//  The ONE place that decides dashing: charges, direction,
//  invulnerability. Input: GameEvents.OnDashPressed (HUD DASH
//  button) and Space. The dash itself comes from the class
//  (CharacterClassDefinition.dash):
//    Dash  - plays the Animator "Dash" state; PlayerDashState (its
//            StateMachineBehaviour) feeds the clip time, the body
//            follows PlayerController's scripted path (same path
//            as the leap: walls / edges safe). With somersault on,
//            the model also flies an arc and flips (Rogue), and
//            curves past the side of big enemies.
//    Blink - PlayerController.Teleport, VFX at both ends.
//  A Dash cancels a running attack (PlayerAttack.AbortForDash);
//  a Blink does not (a cast goes on from the new spot).
// ============================================================
using System.Collections.Generic;
using UnityEngine;

public class PlayerDash : MonoBehaviour
{
    [Tooltip("Safety: if the Dash state never reports back, the dash ends after this many seconds.")]
    public float timeout = 1.2f;

    static readonly int DashHash = Animator.StringToHash("Dash");
    static readonly int DashSpeedHash = Animator.StringToHash("DashSpeed");

    private PlayerClass playerClass;
    private PlayerController controller;
    private PlayerAttack playerAttack;
    private PlayerHealth health;

    private int charges;
    private float rechargeProgress;      // seconds into refilling the next charge
    private bool dashing;
    private float dashStartedAt;
    private float invulnerableUntil;     // blink
    private bool invulnerableInClip;     // dash, from the clip window
    private bool moving;                 // the body is on the dash path
    private Vector3 dashDirection;
    private readonly HashSet<Enemy> shoved = new HashSet<Enemy>();   // each enemy once per dash
    private bool shookThisDash;

    // Somersault: the model turns around its middle; the body (collider) stays upright.
    private Transform flipVisual;        // null = not flipping
    private Vector3 flipBasePosition;
    private Quaternion flipBaseRotation;
    private float flipProgress;
    private Transform flipSpine;         // curled up in the air (null = the model has no such bone)
    private readonly Transform[] flipThighs = new Transform[2];
    private readonly Transform[] flipShins = new Transform[2];

    // Side swing past big enemies, in metres along the dash path. Only the model, like the arc.
    private float swing;                 // how far out at most: + right, - left, 0 = straight
    private float swingFrom;             // all the way out between these two
    private float swingTo;
    private float swingPath;             // length of the whole path
    private const float SwingGap = 0.5f; // room for the player's own body beside the enemy

    public DashDefinition Definition =>
        playerClass != null && playerClass.Definition != null ? playerClass.Definition.dash : null;
    public bool IsDashing => dashing;
    // The body is still sliding. Attacks may start once it stops (the clip's tail can be cut).
    public bool IsDashMoving => dashing && moving;
    // A skill that dodges too (Shadow Step).
    public void MakeInvulnerable(float seconds) =>
        invulnerableUntil = Mathf.Max(invulnerableUntil, Time.time + seconds);

    public bool IsInvulnerable => invulnerableInClip || Time.time < invulnerableUntil;
    public int Charges => charges;
    public int MaxCharges => Definition != null ? Definition.charges : 0;
    // 0..1 progress of the charge being refilled (1 when full).
    public float Recharge01 => Definition == null || charges >= MaxCharges ? 1f
                               : Mathf.Clamp01(rechargeProgress / Mathf.Max(0.01f, Definition.rechargeTime));

    void Awake()
    {
        playerClass = GetComponent<PlayerClass>();
        controller = GetComponent<PlayerController>();
        playerAttack = GetComponent<PlayerAttack>();
        health = GetComponent<PlayerHealth>();
    }

    void OnEnable()
    {
        GameEvents.OnDashPressed += TryDash;
        GameEvents.OnPlayerClassChanged += HandleClassChanged;
    }

    void OnDisable()
    {
        GameEvents.OnDashPressed -= TryDash;
        GameEvents.OnPlayerClassChanged -= HandleClassChanged;
    }

    void Start()
    {
        lastClass = playerClass != null ? playerClass.Definition : null;
        charges = MaxCharges;
        GameEvents.DashChanged(this);
    }

    // New class = its own dash, full charges. A level-up (same class) keeps the count.
    private CharacterClassDefinition lastClass;
    private void HandleClassChanged(CharacterClassDefinition c)
    {
        if (c == lastClass) return;
        lastClass = c;
        EndDash();
        charges = MaxCharges;
        rechargeProgress = 0f;
        GameEvents.DashChanged(this);
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Space)) TryDash();

        DashDefinition def = Definition;
        if (def != null && charges < def.charges)
        {
            rechargeProgress += Time.deltaTime;
            if (rechargeProgress >= def.rechargeTime)
            {
                rechargeProgress = 0f;
                charges++;
                GameEvents.DashChanged(this);
            }
        }

        if (dashing && Time.time - dashStartedAt > timeout) EndDash();
    }

    public void TryDash()
    {
        DashDefinition def = Definition;
        if (!enabled || def == null || charges <= 0 || dashing || controller == null) return;
        if (health != null && !health.IsAlive) return;
        if (controller.rootMotionActive) return;

        // Direction: stick / WASD, else facing.
        Vector3 dir = controller.MoveInput;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f) dir = transform.forward;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) return;
        dir.Normalize();

        if (playerAttack != null) playerAttack.CancelApproach();   // dash or blink: no more walking to a click

        charges--;
        if (charges == def.charges - 1) rechargeProgress = 0f;   // the refill clock starts with the first use
        PlayFeedback(def, def.vfx, transform.position, dir);

        if (def.mode == DashMode.Blink) Blink(def, dir);
        else StartDash(def, dir);

        GameEvents.DashChanged(this);
    }

    private void Blink(DashDefinition def, Vector3 dir)
    {
        controller.Teleport(dir, def.distance, def.maxDrop);
        MakeInvulnerable(def.blinkInvulnerableTime);
        // VFX where we appear (no second sound).
        PlayFeedback(def, def.arriveVfx != null ? def.arriveVfx : def.vfx, transform.position, dir, false);
    }

    private void StartDash(DashDefinition def, Vector3 dir)
    {
        if (playerAttack != null) playerAttack.AbortForDash();   // a dash cancels the swing
        controller.CancelLeap();                                // and any leap path in flight

        float path = controller.BeginLeap(dir, def.distance, def.maxDrop);   // turns to dir; 0 = blocked, dodge in place
        controller.SetPassThroughEnemies(true);
        dashDirection = dir;
        shoved.Clear();
        shookThisDash = false;
        moving = true;
        dashing = true;
        dashStartedAt = Time.time;
        invulnerableInClip = def.invulnerableFrom <= 0f;

        Animator anim = controller.animator;
        if (anim != null)
        {
            anim.SetFloat(DashSpeedHash, def.animationSpeed);
            anim.SetTrigger(DashHash);
            if (def.somersault)
            {
                StartFlip(anim);
                PlanSwing(def, dir, path);
            }
        }
        else
        {
            controller.FinishLeap();   // no animator: jump to the end
            EndDash();
        }
    }

    // --- called by PlayerDashState (the StateMachineBehaviour on the Dash state) ---
    public void OnDashAnimationUpdate(float normalizedTime)
    {
        DashDefinition def = Definition;
        if (!dashing || def == null) return;

        invulnerableInClip = normalizedTime >= def.invulnerableFrom && normalizedTime < def.invulnerableTo;

        flipProgress = Mathf.InverseLerp(def.moveFrom, def.moveTo, normalizedTime);

        if (moving)
        {
            if (def.shoveEnemies) ShoveEnemies(def);
            controller.SetLeapProgress(Mathf.InverseLerp(def.moveFrom, def.moveTo, normalizedTime));
            if (normalizedTime >= def.moveTo)
            {
                controller.FinishLeap();
                controller.SetPassThroughEnemies(false);
                moving = false;
                if (def.somersault && def.arriveVfx != null)   // touchdown
                    PlayFeedback(def, def.arriveVfx, transform.position, dashDirection, false);
            }
        }
    }

    public void OnDashAnimationEnd()
    {
        if (moving) controller.FinishLeap();
        EndDash();
    }

    private void StartFlip(Animator anim)
    {
        Transform visual = anim.transform;
        if (visual == transform) return;   // never turn the body itself
        flipVisual = visual;
        flipBasePosition = visual.localPosition;
        flipBaseRotation = visual.localRotation;
        flipProgress = 0f;

        bool human = anim.isHuman;
        flipSpine     = human ? anim.GetBoneTransform(HumanBodyBones.Spine) : null;
        flipThighs[0] = human ? anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg) : null;
        flipThighs[1] = human ? anim.GetBoneTransform(HumanBodyBones.RightUpperLeg) : null;
        flipShins[0]  = human ? anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg) : null;
        flipShins[1]  = human ? anim.GetBoneTransform(HumanBodyBones.RightLowerLeg) : null;
    }

    private void StopFlip()
    {
        if (flipVisual != null)
        {
            flipVisual.localPosition = flipBasePosition;
            flipVisual.localRotation = flipBaseRotation;
        }
        flipVisual = null;
    }

    // Big enemies in the way? Then the model goes around them on the shorter side.
    private void PlanSwing(DashDefinition def, Vector3 dir, float path)
    {
        swing = 0f;
        swingPath = path;
        if (!def.swingPastBigEnemies || path <= 0f || playerAttack == null) return;

        Vector3 start = transform.position;
        Vector3 right = Vector3.Cross(Vector3.up, dir);
        float toRight = 0f;      // metres it takes to get past all of them on this side
        float toLeft = 0f;
        swingFrom = path;
        swingTo = 0f;

        Collider[] hits = Physics.OverlapCapsule(start, start + dir * path, 2f, playerAttack.enemyLayers,
                                                 QueryTriggerInteraction.Ignore);
        foreach (Collider c in hits)
        {
            Enemy e = c.GetComponentInParent<Enemy>();
            if (e == null || e.IsDead) continue;
            Bounds box = c.bounds;
            if (box.size.y < def.bigEnemyHeight) continue;

            Vector3 to = box.center - start;
            float along = Vector3.Dot(to, dir);
            float side = Vector3.Dot(to, right);
            float clear = box.extents.x * 1.2f + SwingGap;   // arms and shoulders stick out of the capsule
            if (along <= 0f || along >= path || Mathf.Abs(side) >= clear) continue;

            toRight = Mathf.Max(toRight, clear + side);
            toLeft = Mathf.Max(toLeft, clear - side);
            swingFrom = Mathf.Min(swingFrom, along);
            swingTo = Mathf.Max(swingTo, along);
        }
        if (toRight <= 0f) return;   // nobody big

        Vector3 beside = start + dir * swingFrom;
        float first = toRight < toLeft ? toRight : -toLeft;
        float second = toRight < toLeft ? -toLeft : toRight;
        if (SwingIsFree(beside, right, first)) swing = first;
        else if (SwingIsFree(beside, right, second)) swing = second;
        // walls on both sides: straight on, as without the swing
    }

    private bool SwingIsFree(Vector3 from, Vector3 right, float metres) =>
        !Physics.Raycast(from + Vector3.up, right * Mathf.Sign(metres), Mathf.Abs(metres) + SwingGap,
                         controller.groundLayers, QueryTriggerInteraction.Ignore);

    // Sideways metres at dash progress p: out, past the enemy, back on the path for the landing.
    private float SwingAt(float p)
    {
        if (swing == 0f) return 0f;
        float at = p * swingPath;
        if (at >= swingFrom && at <= swingTo) return swing;

        float room = at < swingFrom ? swingFrom : swingPath - swingTo;
        float x = (at < swingFrom ? at : swingPath - at) / Mathf.Max(0.01f, room);
        // Much room: a soft curve. Enemy right in front: out at once.
        float soft = Mathf.Clamp01(room / Mathf.Abs(swing) - 1f);
        return swing * Mathf.Lerp(Mathf.Sin(x * Mathf.PI * 0.5f), Mathf.SmoothStep(0f, 1f, x), soft);
    }

    // After the Animator wrote the pose: arc, one full turn forward, knees to the chest.
    void LateUpdate()
    {
        DashDefinition def = Definition;
        if (flipVisual == null || def == null) return;

        float p = flipProgress;
        float arc = 4f * p * (1f - p);   // 0 at take-off and landing, 1 at the top

        // The turn happens in the air: feet first on take-off and on landing.
        float turned = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, 0.88f, p));
        Quaternion turn = Quaternion.Euler(360f * turned, 0f, 0f);
        Vector3 pivot = Vector3.up * def.somersaultPivot;
        flipVisual.localPosition = pivot + Vector3.up * (arc * def.somersaultHeight) + Vector3.right * SwingAt(p)
                                 + turn * (flipBasePosition - pivot);
        flipVisual.localRotation = turn * flipBaseRotation;

        // Curl quickly, stay curled, open up for the landing.
        float tuck = def.somersaultTuck * Mathf.Clamp01(arc * 1.6f);
        if (tuck <= 0f) return;
        Vector3 axis = flipVisual.right;
        Bend(flipSpine, axis, 35f * tuck);
        for (int i = 0; i < 2; i++)
        {
            Bend(flipThighs[i], axis, -100f * tuck);   // thighs forward and up
            Bend(flipShins[i], axis, 110f * tuck);     // heels back under the body
        }
    }

    private static void Bend(Transform bone, Vector3 axis, float degrees)
    {
        if (bone != null) bone.rotation = Quaternion.AngleAxis(degrees, axis) * bone.rotation;
    }

    private void EndDash()
    {
        StopFlip();
        if (moving && controller != null) controller.CancelLeap();
        if (controller != null) controller.SetPassThroughEnemies(false);
        moving = false;
        dashing = false;
        invulnerableInClip = false;
    }

    // Barbarian charge: every enemy the body touches is knocked aside - mostly sideways off
    // the dash line, a bit forward - and stunned for a moment.
    private void ShoveEnemies(DashDefinition def)
    {
        if (playerAttack == null) return;
        Collider[] hits = Physics.OverlapSphere(transform.position, def.shoveRadius, playerAttack.enemyLayers,
                                                QueryTriggerInteraction.Ignore);
        foreach (Collider c in hits)
        {
            Enemy e = c.GetComponentInParent<Enemy>();
            if (e == null || e.IsDead || !shoved.Add(e)) continue;

            Vector3 to = e.transform.position - transform.position;
            to.y = 0f;
            Vector3 side = to - Vector3.Project(to, dashDirection);
            if (side.sqrMagnitude < 0.01f)   // dead ahead: pick a side
                side = Vector3.Cross(Vector3.up, dashDirection) * (Random.value < 0.5f ? -1f : 1f);
            Vector3 push = (side.normalized + dashDirection * 0.6f).normalized;

            HitImpact impact = new HitImpact { hitStop = 0.03f, knockback = def.shoveDistance, stun = def.shoveStun };
            e.Shove(push, impact, playerAttack.CombatSelf);

            if (!shookThisDash && def.shoveShake > 0f)
            {
                shookThisDash = true;
                GameEvents.CameraShake(def.shoveShake);
            }
        }
    }

    private void PlayFeedback(DashDefinition def, GameObject vfx, Vector3 at, Vector3 dir, bool withSound = true)
    {
        if (vfx != null)
        {
            GameObject v = Instantiate(vfx, at + Vector3.up * 0.1f, Quaternion.LookRotation(dir));
            Destroy(v, def.vfxLifetime);
        }
        if (withSound && def.sounds != null && def.sounds.Length > 0)
        {
            AudioClip clip = def.sounds[Random.Range(0, def.sounds.Length)];
            Vector3 ear = Camera.main != null ? Camera.main.transform.position : at;   // top-down camera is far away
            if (clip != null) AudioSource.PlayClipAtPoint(clip, ear, def.volume);
        }
    }
}
