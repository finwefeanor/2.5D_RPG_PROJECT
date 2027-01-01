// ============================================================
//  DashDefinition.cs  -  Assets/Scripts/
//
//  ScriptableObject: one class's DASH (the button that used to
//  be JUMP; Space on PC). Every class has one, each with its own
//  flavour:
//    Dash  - the body slides along the ground (Barbarian charge,
//            Rogue roll). The Animator "Dash" state is the clock:
//            the body moves between moveFrom and moveTo (normalized
//            clip time), invulnerable between invulnerableFrom/To.
//    Blink - instant teleport (Mage), no animation; invulnerable
//            for blinkInvulnerableTime seconds.
//  Charges: several dashes in a row, each charge refills after
//  rechargeTime seconds (zig-zag movement).
//
//  Create via: Create -> RPG -> Dash
// ============================================================
using UnityEngine;

public enum DashMode { Dash, Blink }

[CreateAssetMenu(fileName = "Dash", menuName = "RPG/Dash")]
public class DashDefinition : ScriptableObject
{
    public DashMode mode = DashMode.Dash;

    [Header("Distance")]
    [Tooltip("Metres. Shortened by walls; a drop deeper than maxDrop ends it at the edge.")]
    public float distance = 4.5f;
    [Tooltip("How far down the dash may carry you off a ledge (high ground -> lower ground). " +
             "Deeper drops (the island edge, a pit) stop the dash at the edge.")]
    public float maxDrop = 10f;

    [Header("Dash mode (animation clock)")]
    [Tooltip("Playback speed of the Dash state (Dodge_Forward, 12 frames = 0.4 s at 1).")]
    public float animationSpeed = 1.3f;
    [Range(0f, 1f)] public float moveFrom = 0f;
    [Range(0f, 1f)] public float moveTo = 0.85f;
    [Range(0f, 1f)] public float invulnerableFrom = 0f;
    [Range(0f, 1f)] public float invulnerableTo = 0.8f;

    [Header("Somersault leap (Dash mode)")]
    [Tooltip("The model jumps in an arc and flips forward once, knees tucked. The body follows the normal " +
             "dash path on the ground, so walls, edges and the dodge window work as for a dash.")]
    public bool somersault = false;
    [Tooltip("Top of the arc in metres.")]
    public float somersaultHeight = 2.2f;
    [Tooltip("Height of the point the model turns around, in metres.")]
    public float somersaultPivot = 0.9f;
    [Tooltip("How far knees and back curl up in the air. 0 = stiff, 1 = a tight ball.")]
    [Range(0f, 1f)] public float somersaultTuck = 0.85f;
    [Tooltip("On: the model flies in a curve past the side of a big enemy. Off: always straight over (or through) it. " +
             "Only the look: path, landing spot and dodge window are the same.")]
    public bool swingPastBigEnemies = true;
    [Tooltip("Enemies with a collider this tall (metres) or taller are flown around, smaller ones are jumped over. " +
             "Normal enemy 2, strong knight 2.5, elite 2.7, skeleton boss 4.")]
    public float bigEnemyHeight = 2.4f;

    [Header("Shove (Dash mode)")]
    [Tooltip("Barbarian charge: enemies the body runs through are knocked aside (and stunned) " +
             "instead of just passed. No damage.")]
    public bool shoveEnemies = false;
    [Tooltip("Metres from the player's centre that count as running into an enemy (its capsule edge).")]
    public float shoveRadius = 0.9f;
    [Tooltip("Metres each enemy is knocked aside.")]
    public float shoveDistance = 2.5f;
    [Tooltip("Seconds each shoved enemy can't act.")]
    public float shoveStun = 0.6f;
    [Tooltip("Camera shake on the first enemy hit per dash (0 = none).")]
    [Range(0f, 1f)] public float shoveShake = 0.2f;

    [Header("Blink mode")]
    public float blinkInvulnerableTime = 0.25f;

    [Header("Charges")]
    [Min(1)] public int charges = 2;
    [Tooltip("Seconds to refill ONE charge.")]
    public float rechargeTime = 1.5f;

    [Header("Feedback")]
    [Tooltip("Spawned where the dash starts, facing the dash direction.")]
    public GameObject vfx;
    [Tooltip("Blink: where the player appears (empty = the same as vfx). Somersault: on landing.")]
    public GameObject arriveVfx;
    public float vfxLifetime = 1f;
    public AudioClip[] sounds;
    [Range(0f, 1f)] public float volume = 0.7f;
}
