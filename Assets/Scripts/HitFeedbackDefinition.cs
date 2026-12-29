// ============================================================
//  HitFeedbackDefinition.cs  -  Assets/Scripts/
//
//  ScriptableObject: how hits LOOK (C3) - the hit spark and the
//  damage number colour per DamageType, number size / motion,
//  the hit stop cap. Read by CombatFeedback (on the GameManager).
//  How hard each attack hits (freeze, push, stun, shake) is on
//  its AbilityDefinition, not here.
//
//  Create via: Create -> RPG -> Hit Feedback
// ============================================================
using TMPro;
using UnityEngine;

[CreateAssetMenu(fileName = "HitFeedback", menuName = "RPG/Hit Feedback")]
public class HitFeedbackDefinition : ScriptableObject
{
    [Header("Hit sparks (one per damage type; empty = no spark)")]
    public GameObject physicalSpark;
    public GameObject fireSpark;
    public GameObject iceSpark;
    public GameObject poisonSpark;
    [Tooltip("Safety: the spark is removed after this many seconds (the prefab normally removes itself).")]
    public float sparkLifetime = 1.5f;

    [Tooltip("Spark when a shield catches the hit. Empty = the normal spark of the damage type.")]
    public GameObject blockSpark;

    [Header("Stun")]
    [Tooltip("Looping effect over a stunned enemy's head, removed when the stun ends.")]
    public GameObject stunVfx;
    [Tooltip("Stuns (stars) and freezes (ice) shorter than this show nothing.")]
    public float minStunShown = 0.25f;

    [Header("Frozen (FrozenLook)")]
    [Tooltip("Ice over the enemy's body. Shader RPG/Frost Coat. Empty = no coat.")]
    public Material frostCoat;
    [Tooltip("Spikes around its feet. Shader RPG/Ice Crystal. Empty = no spikes.")]
    public Material iceSpikes;
    [Tooltip("Burst when the ice breaks.")]
    public GameObject thawVfx;

    [Header("Damage numbers")]
    [Tooltip("Empty = TextMeshPro's default font.")]
    public TMP_FontAsset numberFont;
    [Tooltip("Font size in HUD units (1920x1080 reference) for a normal hit.")]
    public float numberSize = 52f;
    [Tooltip("Font size for a heavy hit (one that pushes or stuns).")]
    public float heavyNumberSize = 70f;
    [Tooltip("Hits by summons / unknown sources: size and opacity multiplier.")]
    [Range(0.3f, 1f)]
    public float otherSourceScale = 0.75f;

    public Color physicalColor = Color.white;
    public Color fireColor = new Color(1f, 0.55f, 0.15f, 1f);
    public Color iceColor = new Color(0.5f, 0.85f, 1f, 1f);
    public Color poisonColor = new Color(0.55f, 1f, 0.35f, 1f);
    [Tooltip("A blocked hit: the word Block, or the damage that still got through.")]
    public Color blockColor = new Color(0.62f, 0.72f, 0.85f, 1f);

    [Tooltip("Seconds a number stays on screen.")]
    public float numberLifetime = 0.8f;
    [Tooltip("Metres a number rises while it fades.")]
    public float numberRise = 1.2f;
    [Tooltip("Random sideways offset (metres) so numbers from fast hits don't sit on top of each other.")]
    public float numberJitter = 0.35f;
    [Tooltip("Black outline thickness (TextMeshPro units, 0..0.5).")]
    [Range(0f, 0.5f)]
    public float outlineWidth = 0.25f;

    [Header("Hit stop")]
    [Tooltip("No freeze lasts longer than this, whatever an ability asks for.")]
    public float maxHitStop = 0.15f;

    public GameObject SparkFor(DamageType type)
    {
        switch (type)
        {
            case DamageType.Fire:   return fireSpark != null ? fireSpark : physicalSpark;
            case DamageType.Ice:    return iceSpark != null ? iceSpark : physicalSpark;
            case DamageType.Poison: return poisonSpark != null ? poisonSpark : physicalSpark;
            default:                return physicalSpark;
        }
    }

    public Color ColorFor(DamageType type)
    {
        switch (type)
        {
            case DamageType.Fire:   return fireColor;
            case DamageType.Ice:    return iceColor;
            case DamageType.Poison: return poisonColor;
            default:                return physicalColor;
        }
    }
}
