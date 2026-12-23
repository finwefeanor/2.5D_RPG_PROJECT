// ============================================================
//  HitReaction.cs  -  Assets/Scripts/
//  Attach to the Enemy root (next to Enemy). Visual only - the
//  Enemy decides the hit, this shows it:
//    Flash - the body glows white for a moment (emission, through
//            a MaterialPropertyBlock: the shared materials stay
//            untouched, the SRP batcher comes back after the flash).
//    Lean  - the upper body tilts AWAY from the attacker and eases
//            back (procedural, on top of whatever clip plays, so
//            it works with Hit_A, walking, attacking...). A hit
//            from the left pushes the chest to the right.
//    Highlight - a steady glow while the enemy is under the cursor
//            or is the player's locked target (PlayerTargeting).
//  Enemy.TakeDamage calls Play(); a killing blow only Flash().
// ============================================================
using UnityEngine;

public class HitReaction : MonoBehaviour
{
    [Header("Flash")]
    [Tooltip("Emission colour at the peak of the flash (HDR: > 1 glows harder).")]
    [ColorUsage(false, true)]
    public Color flashColor = new Color(2.2f, 2.2f, 2.2f, 1f);
    [Tooltip("Same for fire / ice / poison hits.")]
    [ColorUsage(false, true)]
    public Color fireFlash = new Color(2.6f, 0.9f, 0.15f, 1f);
    [ColorUsage(false, true)]
    public Color iceFlash = new Color(0.3f, 1.3f, 2.6f, 1f);
    [ColorUsage(false, true)]
    public Color poisonFlash = new Color(0.5f, 2.2f, 0.3f, 1f);

    [Tooltip("Seconds the flash takes to fade back (real time, so it shows during the hit stop).")]
    public float flashTime = 0.12f;

    [Header("Highlight")]
    [Tooltip("Added to the body's emission while the enemy is under the cursor / targeted.")]
    [ColorUsage(false, true)]
    public Color highlightColor = new Color(0.45f, 0.36f, 0.15f, 1f);

    [Header("Lean")]
    [Tooltip("Degrees the upper body tilts away from the hit, for a normal hit. Heavy hits " +
             "(knockback) lean further, up to leanMax.")]
    public float leanAngle = 12f;
    public float leanMax = 28f;

    [Tooltip("Seconds to reach the full lean, then seconds to come back.")]
    public float leanIn = 0.05f;
    public float leanOut = 0.22f;

    [Tooltip("Share of the lean on the Spine bone; the rest goes to the Chest (smoother bend).")]
    [Range(0f, 1f)]
    public float spineShare = 0.6f;

    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    private Renderer[] renderers;
    private Color[] baseEmission;
    private MaterialPropertyBlock block;
    private Color currentFlash = Color.white;
    private float flashStartedAt = -1f;   // unscaled time, < 0 = no flash running
    private bool highlighted;

    private class LeanBone
    {
        public Transform bone;
        public float share;
        public Quaternion animLocal;      // the pose the Animator wrote, before our lean
        public Quaternion writtenLocal;   // what we wrote on top of it
        public bool hasWritten;
    }

    private LeanBone[] bones;
    private Vector3 leanAxis = Vector3.right;
    private float leanPeak;
    private float leanStartedAt = -1f;    // scaled time, < 0 = no lean running

    void Awake()
    {
        block = new MaterialPropertyBlock();

        // Body + weapon meshes. Particles, trails and UI are left alone.
        Renderer[] all = GetComponentsInChildren<Renderer>(true);
        int count = 0;
        foreach (Renderer r in all)
            if (r is SkinnedMeshRenderer || r is MeshRenderer) count++;
        renderers = new Renderer[count];
        baseEmission = new Color[count];
        int i = 0;
        foreach (Renderer r in all)
        {
            if (!(r is SkinnedMeshRenderer || r is MeshRenderer)) continue;
            renderers[i] = r;
            Material m = r.sharedMaterial;
            baseEmission[i] = m != null && m.HasProperty(EmissionColorId) ? m.GetColor(EmissionColorId) : Color.black;
            i++;
        }
    }

    void Start()
    {
        // The Animator (and its Humanoid bones) lives on the model child.
        Enemy enemy = GetComponent<Enemy>();
        Animator anim = enemy != null && enemy.animator != null ? enemy.animator : GetComponentInChildren<Animator>();
        if (anim == null || !anim.isHuman) { bones = new LeanBone[0]; return; }

        Transform spine = anim.GetBoneTransform(HumanBodyBones.Spine);
        Transform chest = anim.GetBoneTransform(HumanBodyBones.Chest);
        if (spine != null && chest != null)
            bones = new[] { new LeanBone { bone = spine, share = spineShare },
                            new LeanBone { bone = chest, share = 1f - spineShare } };
        else if (spine != null)
            bones = new[] { new LeanBone { bone = spine, share = 1f } };
        else
            bones = new LeanBone[0];
    }

    // A hit that lands and the enemy lives: flash + lean away along push.
    // strength 1 = normal hit; more for knockback hits.
    public void Play(Vector3 push, float strength, DamageType type)
    {
        Flash(type);

        push.y = 0f;
        if (push.sqrMagnitude < 0.0001f) return;
        push.Normalize();

        leanAxis = Vector3.Cross(Vector3.up, push);   // rotating "up" about this moves the head along push
        leanPeak = Mathf.Min(leanMax, leanAngle * Mathf.Max(0f, strength));
        leanStartedAt = Time.time;
    }

    public void Flash(DamageType type)
    {
        if (renderers == null || renderers.Length == 0 || flashTime <= 0f) return;
        currentFlash = ColorFor(type);
        flashStartedAt = Time.unscaledTime;
        ApplyFlash(1f);
    }

    void Update()
    {
        if (flashStartedAt < 0f) return;

        float t = (Time.unscaledTime - flashStartedAt) / flashTime;
        if (t >= 1f)
        {
            flashStartedAt = -1f;
            ShowRest();
            return;
        }
        ApplyFlash(1f - t);
    }

    private Color ColorFor(DamageType type)
    {
        switch (type)
        {
            case DamageType.Fire:   return fireFlash;
            case DamageType.Ice:    return iceFlash;
            case DamageType.Poison: return poisonFlash;
            default:                return flashColor;
        }
    }

    public void SetHighlight(bool on)
    {
        if (highlighted == on) return;
        highlighted = on;
        if (flashStartedAt < 0f && renderers != null) ShowRest();   // a running flash ends in the new state
    }

    // No flash: the plain shared material, or the highlight.
    private void ShowRest()
    {
        if (highlighted)
        {
            ApplyFlash(0f);
            return;
        }
        foreach (Renderer r in renderers)
            if (r != null) r.SetPropertyBlock(null);
    }

    private void ApplyFlash(float k)
    {
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null) continue;
            block.Clear();
            Color rest = highlighted ? baseEmission[i] + highlightColor : baseEmission[i];
            block.SetColor(EmissionColorId, Color.Lerp(rest, currentFlash, k));
            r.SetPropertyBlock(block);
        }
    }

    // After the Animator wrote this frame's pose. If the Animator did NOT write since our last
    // lean (frozen by the hit stop, culled, physics-rate update), our old lean is still on the
    // bone - take it off first, so the lean never piles up.
    void LateUpdate()
    {
        if (bones == null || bones.Length == 0) return;

        foreach (LeanBone b in bones)
        {
            if (b.hasWritten && b.bone.localRotation == b.writtenLocal)
                b.bone.localRotation = b.animLocal;
            b.hasWritten = false;
        }

        float angle = CurrentLean();
        if (angle <= 0.01f) return;

        foreach (LeanBone b in bones)
        {
            b.animLocal = b.bone.localRotation;
            b.bone.rotation = Quaternion.AngleAxis(angle * b.share, leanAxis) * b.bone.rotation;
            b.writtenLocal = b.bone.localRotation;
            b.hasWritten = true;
        }
    }

    // Quick ease in, slower ease out.
    private float CurrentLean()
    {
        if (leanStartedAt < 0f) return 0f;
        float t = Time.time - leanStartedAt;
        if (t < leanIn) return leanPeak * Mathf.SmoothStep(0f, 1f, t / Mathf.Max(0.001f, leanIn));
        t -= leanIn;
        if (t < leanOut) return leanPeak * (1f - Mathf.SmoothStep(0f, 1f, t / Mathf.Max(0.001f, leanOut)));
        leanStartedAt = -1f;
        return 0f;
    }
}
