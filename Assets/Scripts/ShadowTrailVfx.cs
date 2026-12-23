// ============================================================
//  ShadowTrailVfx.cs  -  Assets/Scripts/
//  On VFX_ShadowTrail (built by VfxBuilder). The Rogue's Shadow
//  Step: pale motes strung along the first and the last part of
//  the path, melting into dark smoke. No flash, no ring - that
//  is the Mage's blink. Visual only; PlayerAttack calls Play().
// ============================================================
using UnityEngine;

public class ShadowTrailVfx : MonoBehaviour
{
    public ParticleSystem motes;
    public ParticleSystem smoke;

    [Tooltip("Share of the path covered at each end; the middle stays empty.")]
    [Range(0.1f, 0.5f)]
    public float endShare = 0.38f;

    public int motesPerEnd = 12;
    public int smokePerEnd = 9;

    [Tooltip("Metres above the feet.")]
    public float height = 0.8f;

    [Tooltip("Random offset from the line.")]
    public float spread = 0.18f;

    [Tooltip("Extra smoke around the body where the player appears.")]
    public int arrivalSmoke = 5;

    public void Play(Vector3 from, Vector3 to)
    {
        Vector3 up = Vector3.up * height;
        Vector3 a = from + up;
        Vector3 b = to + up;

        // Everything drifts along the step for a moment, so the trail looks pulled.
        Vector3 pull = (b - a).normalized * 0.6f;

        Line(motes, a, b, 0f, endShare, motesPerEnd, spread, pull);
        Line(motes, a, b, 1f - endShare, 1f, motesPerEnd, spread, pull);
        Line(smoke, a, b, 0f, endShare, smokePerEnd, spread, pull * 0.5f);
        Line(smoke, a, b, 1f - endShare, 1f, smokePerEnd, spread, pull * 0.5f);
        Line(smoke, b, b, 0f, 1f, arrivalSmoke, 0.45f, Vector3.up * 0.3f);
    }

    private static void Line(ParticleSystem ps, Vector3 a, Vector3 b, float t0, float t1, int count,
                             float jitter, Vector3 velocity)
    {
        if (ps == null) return;
        for (int i = 0; i < count; i++)
        {
            float t = Mathf.Lerp(t0, t1, (i + 0.5f) / count);
            ParticleSystem.EmitParams p = new ParticleSystem.EmitParams();
            p.position = Vector3.Lerp(a, b, t) + Random.insideUnitSphere * jitter;
            p.velocity = velocity + Random.insideUnitSphere * 0.15f;
            ps.Emit(p, 1);   // size, colour and lifetime come from the particle system
        }
    }
}
