// ============================================================
//  TopDownCameraController.cs  -  place in Assets/Scripts/
//  Attach to Main Camera. Target resolves at runtime from
//  GameManager.Instance.Player - no Inspector wiring needed.
//
//  Dead-zone follow: while the player moves inside a box around
//  the camera's focus point, the camera stays still. When the
//  player pushes past the box edge, the focus is dragged along and
//  the camera slides after it (SmoothDamp). A blink therefore
//  becomes a slow slide instead of a jump.
// ============================================================
using UnityEngine;

public class TopDownCameraController : MonoBehaviour
{
    [Header("Position")]
    public Vector3 offset = new Vector3(0, 12, -14);

    [Header("Dead zone (metres on the ground)")]
    [Tooltip("Half-size of the free box around the focus: x = left/right, y = up/down the screen (world Z). " +
             "The camera doesn't move while the player is inside it.")]
    public Vector2 deadZone = new Vector2(3.5f, 2f);

    [Tooltip("Seconds the camera takes to catch up once the player leaves the box. " +
             "Higher = slower, softer slide (also after a blink).")]
    public float slideTime = 0.45f;

    [Tooltip("Jump straight to the player on a blink instead of sliding.")]
    public bool snapOnBlink = false;

    [Header("Shake (GameEvents.CameraShake)")]
    [Tooltip("Metres the camera moves at full shake (amount 1).")]
    public float shakeMaxOffset = 0.5f;
    [Tooltip("How fast the shake wobbles.")]
    public float shakeFrequency = 22f;
    [Tooltip("Shake amount lost per second (1.8 = a full shake dies in ~0.55 s).")]
    public float shakeDecay = 1.8f;

    [Header("Rotation")]
    public float pitchAngle = 42.6f; // degrees down from horizontal
    public bool lockRotation = true;

    private Transform target;
    private Vector3 focus;          // ground point the camera looks at (camera = focus + offset)
    private Vector3 slideVelocity;  // SmoothDamp state
    private Vector3 followPosition; // where the follow puts the camera; the shake is added on top
    private float trauma;           // 0..1 shake amount

    void Start()
    {
        ResolvePlayer();
    }

    void OnEnable()
    {
        GameEvents.OnPlayerTeleported += OnPlayerTeleported;
        GameEvents.OnCameraShake += AddShake;
    }

    void OnDisable()
    {
        GameEvents.OnPlayerTeleported -= OnPlayerTeleported;
        GameEvents.OnCameraShake -= AddShake;
    }

    private void AddShake(float amount) => trauma = Mathf.Clamp01(trauma + amount);

    void LateUpdate()
    {
        if (target == null) return;

        // Drag the focus only by how far the player is past the box edge.
        Vector3 p = target.position;
        float dx = p.x - focus.x;
        float dz = p.z - focus.z;
        if (dx >  deadZone.x) focus.x += dx - deadZone.x;
        if (dx < -deadZone.x) focus.x += dx + deadZone.x;
        if (dz >  deadZone.y) focus.z += dz - deadZone.y;
        if (dz < -deadZone.y) focus.z += dz + deadZone.y;
        focus.y = p.y;   // height follows directly (falls / ramps)

        Vector3 desired = focus + offset;
        followPosition = Vector3.SmoothDamp(followPosition, desired, ref slideVelocity,
                                            Mathf.Max(0.01f, slideTime));

        if (lockRotation)
            transform.rotation = Quaternion.Euler(pitchAngle, 0, 0);

        transform.position = followPosition + ShakeOffset();
    }

    // Smooth noise in the screen plane, strength = trauma squared (small shakes stay subtle).
    // Real time, so a shake still settles while the game is paused.
    private Vector3 ShakeOffset()
    {
        if (trauma <= 0f) return Vector3.zero;
        trauma = Mathf.Max(0f, trauma - shakeDecay * Time.unscaledDeltaTime);

        float t = Time.unscaledTime * shakeFrequency;
        float x = Mathf.PerlinNoise(t, 0.37f) * 2f - 1f;
        float y = Mathf.PerlinNoise(0.71f, t) * 2f - 1f;
        float amplitude = shakeMaxOffset * trauma * trauma;
        return (transform.right * x + transform.up * y) * amplitude;
    }

    private void OnPlayerTeleported()
    {
        if (!snapOnBlink || target == null) return;
        focus = target.position;
        slideVelocity = Vector3.zero;
        followPosition = focus + offset;
        transform.position = followPosition;
    }

    private void ResolvePlayer()
    {
        PlayerRefs refs = GameManager.Instance != null ? GameManager.Instance.Player : null;
        if (refs == null)
        {
            Debug.LogWarning($"{name}: no Player registered - camera will not follow.", this);
            return;
        }

        target = refs.transform;

        // Snap to position immediately so the camera doesn't glide in from
        // wherever it was left in the scene on the first few frames.
        focus = target.position;
        slideVelocity = Vector3.zero;
        followPosition = focus + offset;
        transform.position = followPosition;
        if (lockRotation)
            transform.rotation = Quaternion.Euler(pitchAngle, 0, 0);
    }

    // Scene view: the dead-zone box around the focus (yellow).
    void OnDrawGizmosSelected()
    {
        Vector3 c = Application.isPlaying ? focus : transform.position - offset;
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(c, new Vector3(deadZone.x * 2f, 0.05f, deadZone.y * 2f));
    }
}
