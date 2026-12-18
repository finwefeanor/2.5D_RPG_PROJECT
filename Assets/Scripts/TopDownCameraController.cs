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
    public Vector3 offset = new Vector3(0, 22, -14);

    [Header("Dead zone (metres on the ground)")]
    [Tooltip("Half-size of the free box around the focus: x = left/right, y = up/down the screen (world Z). " +
             "The camera doesn't move while the player is inside it.")]
    public Vector2 deadZone = new Vector2(3.5f, 2f);

    [Tooltip("Seconds the camera takes to catch up once the player leaves the box. " +
             "Higher = slower, softer slide (also after a blink).")]
    public float slideTime = 0.45f;

    [Tooltip("Jump straight to the player on a blink instead of sliding.")]
    public bool snapOnBlink = false;

    [Header("Rotation")]
    public float pitchAngle = 58f; // degrees down from horizontal
    public bool lockRotation = true;

    private Transform target;
    private Vector3 focus;          // ground point the camera looks at (camera = focus + offset)
    private Vector3 slideVelocity;  // SmoothDamp state

    void Start()
    {
        ResolvePlayer();
    }

    void OnEnable()  => GameEvents.OnPlayerTeleported += OnPlayerTeleported;
    void OnDisable() => GameEvents.OnPlayerTeleported -= OnPlayerTeleported;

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
        transform.position = Vector3.SmoothDamp(transform.position, desired, ref slideVelocity,
                                                Mathf.Max(0.01f, slideTime));

        if (lockRotation)
            transform.rotation = Quaternion.Euler(pitchAngle, 0, 0);
    }

    private void OnPlayerTeleported()
    {
        if (!snapOnBlink || target == null) return;
        focus = target.position;
        slideVelocity = Vector3.zero;
        transform.position = focus + offset;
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
        transform.position = focus + offset;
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
