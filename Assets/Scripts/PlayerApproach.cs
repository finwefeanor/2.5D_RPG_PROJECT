// ============================================================
//  PlayerApproach.cs  -  Assets/Scripts/
//  Attach to the Player root.
//
//  Walks the player to a clicked enemy that is out of reach
//  (Diablo 2 style). Only the WAY is decided here:
//    PlayerAttack     starts it, ticks it, cancels it, and swings
//                     on arrival
//    PlayerApproach   where to walk (this)
//    PlayerController moves the Rigidbody along Direction, like
//                     stick input
//
//  The path comes from the same NavMesh the enemies use, but
//  there is no NavMeshAgent on the player: the Rigidbody stays
//  in charge. The NavMesh doesn't know about standing enemies, so
//  those are sidestepped.
// ============================================================
using UnityEngine;
using UnityEngine.AI;

public class PlayerApproach : MonoBehaviour
{
    [Tooltip("Seconds between path updates (the target moves).")]
    public float repathInterval = 0.15f;

    [Tooltip("Give up after this many seconds without getting anywhere (blocked by a crowd).")]
    public float giveUpAfter = 0.7f;

    [Tooltip("Give up after this many seconds in total.")]
    public float maxTime = 6f;

    [Tooltip("Another enemy this close (m) in the way is walked around.")]
    public float sidestepDistance = 1.2f;

    [Tooltip("How far (degrees) the walk turns away from an enemy in the way.")]
    public float sidestepAngle = 55f;

    private const float CornerReached = 0.3f;    // metres
    private const float ProgressStep = 0.25f;    // moving less than this = stuck
    private const float NavMeshSnap = 2f;

    private PlayerController controller;
    private PlayerAttack playerAttack;
    private float selfRadius = 0.5f;

    private Enemy target;
    private float reach;               // edge to edge
    private Vector3 direction;

    private NavMeshPath path;
    private readonly Vector3[] corners = new Vector3[64];
    private int cornerCount;
    private int corner;
    private float nextPathAt;

    private Vector3 progressFrom;
    private float progressAt;
    private float walkedTime;

    public bool IsActive => target != null;
    public Enemy Target => target;

    // Flat, length 0 or 1. PlayerController uses it when the stick / WASD is idle.
    public Vector3 Direction => IsActive ? direction : Vector3.zero;

    void Awake()
    {
        controller = GetComponent<PlayerController>();
        playerAttack = GetComponent<PlayerAttack>();
        path = new NavMeshPath();
    }

    void Start()
    {
        ICombatTarget self = GetComponent<ICombatTarget>();
        if (self != null) selfRadius = self.Radius;
    }

    // reachEdge = stop when the gap between the two bodies is this small.
    // False = no way to it (no NavMesh here): the caller attacks from where it stands.
    public bool Begin(Enemy enemy, float reachEdge)
    {
        Cancel();
        if (enemy == null || enemy.IsDead || !FindPath(enemy)) return false;

        target = enemy;
        reach = reachEdge;
        nextPathAt = Time.time + repathInterval;
        walkedTime = 0f;
        ResetProgress();
        direction = PathDirection();
        return true;
    }

    public void Cancel()
    {
        target = null;
        direction = Vector3.zero;
    }

    // Close enough AND no wall in between.
    public bool InReach(Enemy enemy, float reachEdge)
    {
        if (enemy == null) return false;
        Vector3 to = Flat(enemy.transform.position - transform.position);
        if (to.magnitude - enemy.BodyRadius - selfRadius > reachEdge) return false;
        return controller == null || controller.HasClearLine(transform.position, enemy.transform.position);
    }

    // One step, called by PlayerAttack every frame. canMove = false while the body is busy
    // (dash, fall, a rooted swing), so that doesn't count as being stuck.
    // Returns true once the target is in reach (the player then stands still).
    public bool Tick(bool canMove)
    {
        if (!IsActive) return false;

        if (InReach(target, reach))
        {
            direction = Vector3.zero;
            ResetProgress();
            return true;
        }

        if (Time.time >= nextPathAt)
        {
            nextPathAt = Time.time + repathInterval;
            FindPath(target);   // failed: keep following the old path
        }

        if (!canMove) ResetProgress();
        else if (IsStuck())
        {
            Cancel();
            return false;
        }

        direction = AroundOthers(PathDirection());
        return false;
    }

    private bool FindPath(Enemy enemy)
    {
        if (!NavMesh.SamplePosition(transform.position, out NavMeshHit from, NavMeshSnap, NavMesh.AllAreas) ||
            !NavMesh.SamplePosition(enemy.transform.position, out NavMeshHit to, NavMeshSnap, NavMesh.AllAreas) ||
            !NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path))
            return false;

        int count = path.GetCornersNonAlloc(corners);
        if (count == 0) return false;
        cornerCount = count;
        corner = Mathf.Min(1, count - 1);   // corner 0 is where we stand
        return true;
    }

    private Vector3 PathDirection()
    {
        Vector3 to = Flat(corners[corner] - transform.position);
        while (corner < cornerCount - 1 && to.magnitude < CornerReached)
        {
            corner++;
            to = Flat(corners[corner] - transform.position);
        }
        // At the end of the path (it may stop short of the target): stand, IsStuck ends it.
        return to.magnitude < 0.05f ? Vector3.zero : to.normalized;
    }

    // Another enemy right in front: turn to the side it leaves free.
    private Vector3 AroundOthers(Vector3 dir)
    {
        if (dir == Vector3.zero || playerAttack == null) return dir;

        Vector3 chest = transform.position + Vector3.up;
        if (!Physics.SphereCast(chest, selfRadius * 0.8f, dir, out RaycastHit hit, sidestepDistance,
                                playerAttack.enemyLayers, QueryTriggerInteraction.Ignore)) return dir;

        Enemy other = hit.collider.GetComponentInParent<Enemy>();
        if (other == null || other == target || other.IsDead) return dir;

        Vector3 to = Flat(other.transform.position - transform.position);
        bool onTheRight = Vector3.Cross(dir, to).y > 0f;
        return Quaternion.Euler(0f, onTheRight ? -sidestepAngle : sidestepAngle, 0f) * dir;
    }

    private bool IsStuck()
    {
        walkedTime += Time.deltaTime;
        if (walkedTime > maxTime) return true;

        if (Flat(transform.position - progressFrom).magnitude > ProgressStep) ResetProgress();
        return Time.time - progressAt > giveUpAfter;
    }

    private void ResetProgress()
    {
        progressFrom = transform.position;
        progressAt = Time.time;
    }

    private static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v;
    }
}
