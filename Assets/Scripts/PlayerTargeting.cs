// ============================================================
//  PlayerTargeting.cs  -  Assets/Scripts/
//  Attach to the Player root.
//
//  The ONE place that answers "which enemy is under the cursor /
//  finger?". PlayerAttack asks it on every click and tap.
//  It also lights up (HitReaction.SetHighlight):
//    - the enemy under the mouse cursor = who a click will hit,
//    - the enemy the player is locked on (walking to it, or
//      holding the button on it). On the phone that is the
//      feedback for a tap.
//  It decides nothing about attacks.
// ============================================================
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

public class PlayerTargeting : MonoBehaviour
{
    [Tooltip("Mouse: a click / hover this close (m) to an enemy still counts as on it.")]
    public float mouseRadius = 0.4f;

    [Tooltip("Touch: the same for a finger, which is less exact.")]
    public float tapRadius = 0.9f;

    [Tooltip("Light up the enemy under the cursor / the one the player is walking to. " +
             "Colour: HitReaction on the enemy.")]
    public bool highlight = true;

    private const float RayLength = 200f;

    private PlayerAttack playerAttack;
    private Enemy litHover;
    private Enemy litLocked;

    private static readonly RaycastHit[] hits = new RaycastHit[32];
    private static readonly List<RaycastResult> uiHits = new List<RaycastResult>();

    void Awake()
    {
        playerAttack = GetComponent<PlayerAttack>();
    }

    void OnDisable()
    {
        Light(null, null);
    }

    // After every Update, so a lock set or dropped this frame shows at once.
    void LateUpdate()
    {
        // Player dead (PlayerAttack off) or a menu open (time stopped): nothing is clickable.
        bool active = highlight && playerAttack != null && playerAttack.enabled && Time.timeScale > 0f;
        if (!active)
        {
            Light(null, null);
            return;
        }

        bool mouse = !Application.isMobilePlatform && !MouseOverUI();
        Light(mouse ? EnemyUnderMouse() : null, playerAttack.LockedTarget);
    }

    public Enemy EnemyUnderMouse() => EnemyAt(Input.mousePosition, mouseRadius);

    // Phone: did a finger go down on an enemy this frame? Fingers on the joystick or a button
    // don't count.
    public bool TryGetTap(out Enemy enemy)
    {
        enemy = null;
        if (!Application.isMobilePlatform) return false;   // on PC the mouse code handles it

        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch touch = Input.GetTouch(i);
            if (touch.phase != TouchPhase.Began || TouchOverUI(touch.position)) continue;

            enemy = EnemyAt(touch.position, tapRadius);
            if (enemy != null) return true;
        }
        return false;
    }

    // Exact ray first. A near miss takes the enemy closest to the cursor line (not the one
    // closest to the camera).
    private Enemy EnemyAt(Vector3 screenPoint, float radius)
    {
        Camera cam = Camera.main;
        if (cam == null || playerAttack == null) return null;

        Ray ray = cam.ScreenPointToRay(screenPoint);
        LayerMask layers = playerAttack.enemyLayers;

        if (Physics.Raycast(ray, out RaycastHit exact, RayLength, layers))
        {
            Enemy e = exact.collider.GetComponentInParent<Enemy>();
            if (e != null && !e.IsDead) return e;
        }

        Enemy best = null;
        float bestDistance = float.MaxValue;
        int count = Physics.SphereCastNonAlloc(ray, radius, hits, RayLength, layers);
        for (int i = 0; i < count; i++)
        {
            Enemy e = hits[i].collider.GetComponentInParent<Enemy>();
            if (e == null || e.IsDead) continue;

            Vector3 middle = e.transform.position + Vector3.up * (e.BodyHeight * 0.5f);
            float distance = Vector3.Cross(ray.direction, middle - ray.origin).magnitude;
            if (distance >= bestDistance) continue;
            best = e;
            bestDistance = distance;
        }
        return best;
    }

    public static bool MouseOverUI() =>
        EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

    // Asks the UI directly: on the frame a finger lands, IsPointerOverGameObject(fingerId) can
    // still be one frame behind.
    private static bool TouchOverUI(Vector2 position)
    {
        if (EventSystem.current == null) return false;
        PointerEventData data = new PointerEventData(EventSystem.current) { position = position };
        uiHits.Clear();
        EventSystem.current.RaycastAll(data, uiHits);
        return uiHits.Count > 0;
    }

    private void Light(Enemy hover, Enemy locked)
    {
        if (hover == litHover && locked == litLocked) return;

        SetHighlight(litHover, false);
        SetHighlight(litLocked, false);
        litHover = hover;
        litLocked = locked;
        SetHighlight(litHover, true);
        SetHighlight(litLocked, true);
    }

    private static void SetHighlight(Enemy enemy, bool on)
    {
        if (enemy == null) return;   // none, or already destroyed
        HitReaction reaction = enemy.GetComponent<HitReaction>();
        if (reaction != null) reaction.SetHighlight(on);
    }
}
