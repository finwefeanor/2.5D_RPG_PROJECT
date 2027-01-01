// ============================================================
//  BowString.cs  -  Assets/Scripts/
//  On the Bow prefab. While an arrow is on the string, the string
//  follows the right hand: the clip decides how far it is drawn.
//    - the string is pulled as far as the hand is away (the model's
//      blend shape "Draw"), with an arrow on it
//    - the upper body turns a little, so that the line from the hand
//      to the bow points where the archer faces. In the KayKit clips
//      it points about 17 degrees to the left.
//    - the bow leans to the side, or its tip would be in the head
//  Who holds the bow says when: EnemyArcher, or for the player
//  CharacterVisualController. Visual only.
// ============================================================
using UnityEngine;

[DefaultExecutionOrder(100)]   // after everybody who says Nock / Release this frame
public class BowString : MonoBehaviour
{
    public SkinnedMeshRenderer bow;
    [Tooltip("Arrow on the string, hidden while the string is loose.")]
    public Transform arrow;
    [Tooltip("Metres from the grip to the loose string.")]
    public float stringRest = 0.33f;
    [Tooltip("Metres the string moves back when it is fully drawn.")]
    public float drawLength = 0.5f;
    [Tooltip("The way the arrow flies, in the bow's own axes.")]
    public Vector3 forward = Vector3.left;
    [Tooltip("Degrees the bow leans to the right while it is drawn.")]
    [Range(0f, 90f)] public float lean = 45f;

    private const float TurnTime = 0.1f;    // seconds to turn in and out
    private const float MaxTwist = 35f;     // degrees
    private const float Reach = 0.35f;      // metres beside the string: the hand is close enough to take it

    private Transform body;        // faces the target
    private Transform hand;        // draws the string
    private Transform spine;
    private Quaternion held;       // how the hand holds the bow otherwise
    private Vector3 arrowRest;
    private bool wanted;           // an arrow should be on the string
    private bool nocked;           // the hand has reached it
    private float weight;          // 0 = just held, 1 = drawn: turned and leaned
    private float twist;
    private Quaternion spinePose;
    private Quaternion spineTurned;

    void Awake()
    {
        if (arrow != null) arrowRest = arrow.localPosition;
        ShowString(0f, false);
    }

    // Once, when the bow sits in the hand. Without it the string stays loose.
    public void Bind(Transform body, Animator animator, Transform hand)
    {
        this.body = body;
        this.hand = hand;
        spine = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Spine) : null;
        held = transform.localRotation;
    }

    public void Nock() => wanted = true;

    // The shot, or put down without one: the string is loose at once.
    public void Release()
    {
        wanted = false;
        if (!nocked) return;
        nocked = false;
        ShowString(0f, false);
    }

    // After the Animator.
    void LateUpdate()
    {
        if (body == null || hand == null) return;
        transform.localRotation = held;

        if (wanted && !nocked) nocked = HandAtString();
        weight = Mathf.MoveTowards(weight, nocked ? 1f : 0f, Time.deltaTime / TurnTime);
        if (weight <= 0f || (bow != null && !bow.isVisible)) return;

        Vector3 aim = Flat(body.forward);
        if (nocked)
        {
            Vector3 line = Flat(transform.position - hand.position);
            if (line.sqrMagnitude > 0.01f)
                twist = Mathf.Clamp(Vector3.SignedAngle(line, aim, Vector3.up), -MaxTwist, MaxTwist);
        }
        TurnSpine(twist * weight);

        // Its own forward onto the aim, then the lean around the arrow.
        Quaternion now = transform.rotation;
        Quaternion aimed = Quaternion.AngleAxis(-lean, aim)
                         * Quaternion.FromToRotation(transform.TransformDirection(forward), aim) * now;
        transform.rotation = Quaternion.Slerp(now, aimed, weight);

        if (!nocked) return;
        float away = Flat(transform.position - hand.position).magnitude / Mathf.Max(0.01f, transform.lossyScale.y);
        ShowString(Mathf.Clamp01((away - stringRest) / drawLength), true);
    }

    // The Animator normally writes the spine anew every frame. If it didn't, start from the same pose
    // as last time, so the turn never adds up.
    private void TurnSpine(float degrees)
    {
        if (spine == null) return;
        if (spine.localRotation == spineTurned) spine.localRotation = spinePose;
        else spinePose = spine.localRotation;
        spine.rotation = Quaternion.AngleAxis(degrees, Vector3.up) * spine.rotation;
        spineTurned = spine.localRotation;
    }

    private bool HandAtString()
    {
        Vector3 at = transform.InverseTransformPoint(hand.position);
        float behind = Vector3.Dot(at, -forward);
        return behind > 0.1f && (at + forward * behind).magnitude < Reach;
    }

    private void ShowString(float pull, bool withArrow)
    {
        if (bow != null && bow.sharedMesh != null && bow.sharedMesh.blendShapeCount > 0)
            bow.SetBlendShapeWeight(0, pull * 100f);
        if (arrow == null) return;
        if (arrow.gameObject.activeSelf != withArrow) arrow.gameObject.SetActive(withArrow);
        arrow.localPosition = arrowRest - forward * (pull * drawLength);
    }

    private static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v;
    }
}
