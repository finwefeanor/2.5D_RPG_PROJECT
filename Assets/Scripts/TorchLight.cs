// ============================================================
//  TorchLight.cs  -  Assets/Scripts/
//  Fire on a torch, lantern or candle: a small flame and a light that
//  flickers. On an empty child at the wick. Built in code; the light
//  has no shadows, so several of them stay cheap.
// ============================================================
using UnityEngine;

public class TorchLight : MonoBehaviour
{
    [Tooltip("Soft round glow, additive (Vfx_Glow_Add). Empty = light only (a lantern has its own flame).")]
    [SerializeField] private Material flame;
    [Tooltip("Width of the flame in metres.")]
    [SerializeField] private float flameSize = 0.45f;

    [SerializeField] private Color color = new Color(1f, 0.58f, 0.22f);
    [SerializeField] private float brightness = 6f;
    [SerializeField] private float range = 8f;
    [Tooltip("0 = steady, 1 = goes nearly out.")]
    [Range(0f, 1f)]
    [SerializeField] private float flicker = 0.25f;

    private Light fire;
    private float seed;

    void Start()
    {
        seed = Random.value * 100f;   // neighbours don't flicker together
        fire = gameObject.AddComponent<Light>();
        fire.type = LightType.Point;
        fire.color = color;
        fire.range = range;
        fire.shadows = LightShadows.None;
        if (flame != null) BuildFlame();
    }

    void Update()
    {
        float noise = Mathf.PerlinNoise(seed, Time.time * 5f);
        fire.intensity = brightness * (1f - flicker * noise);
    }

    private void BuildFlame()
    {
        var go = new GameObject("Flame");
        go.transform.SetParent(transform, false);
        ParticleSystem system = go.AddComponent<ParticleSystem>();
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = system.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.65f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(flameSize * 0.7f, flameSize);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 30;

        ParticleSystem.EmissionModule emission = system.emission;
        emission.rateOverTime = 20f;

        ParticleSystem.ShapeModule shape = system.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = flameSize * 0.12f;

        ParticleSystem.VelocityOverLifetimeModule velocity = system.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);
        velocity.y = new ParticleSystem.MinMaxCurve(flameSize * 1.4f, flameSize * 2.4f);
        velocity.z = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);

        ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;   // pointed at the top
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.15f));

        var fade = new Gradient();   // yellow core, red tip
        fade.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.75f, 0.3f), 0f), new GradientColorKey(new Color(1f, 0.3f, 0.06f), 1f) },
                     new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.8f, 0.15f), new GradientAlphaKey(0f, 1f) });
        ParticleSystem.ColorOverLifetimeModule colour = system.colorOverLifetime;
        colour.enabled = true;
        colour.color = new ParticleSystem.MinMaxGradient(fade);

        ParticleSystemRenderer look = go.GetComponent<ParticleSystemRenderer>();
        look.sharedMaterial = flame;
        look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        look.receiveShadows = false;
        system.Play();
    }
}
