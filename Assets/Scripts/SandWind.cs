// ============================================================
//  SandWind.cs  -  Assets/Scripts/
//  Sand in the air, on the SandGround object:
//    grains - small specks the wind carries past, close to the ground
//    dust   - a few large, faint clouds that drift slowly
//    kicks  - a little puff at every step (SandTrailPainter.Stepped)
//  Blows along SandGround's wind angle, in gusts, and only around the
//  player while he is on the sand. Fewer particles on Low graphics.
//  Builds its particle systems in code; the material is the soft
//  smoke blob the other effects use.
// ============================================================
using UnityEngine;

[RequireComponent(typeof(SandGround))]
public class SandWind : MonoBehaviour
{
    [Tooltip("Soft round blob, alpha blended (Vfx_Smoke_Blend).")]
    [SerializeField] private Material material;

    [SerializeField] private Color sandColor = new Color(0.93f, 0.81f, 0.62f);

    [Header("Amount")]
    [Tooltip("Specks per second. 0 = none.")]
    [SerializeField] private float grainsPerSecond = 110f;
    [Tooltip("Large faint clouds per second. 0 = none.")]
    [SerializeField] private float dustPerSecond = 4f;
    [Tooltip("Specks of dust per step. 0 = none.")]
    [SerializeField] private int kickPerStep = 3;

    [Header("Wind")]
    [Tooltip("Speed of the specks in metres per second. The clouds go at half of it.")]
    [SerializeField] private float windSpeed = 6f;
    [Tooltip("0 = steady wind, 1 = it dies down completely between two gusts.")]
    [Range(0f, 1f)]
    [SerializeField] private float gusts = 0.6f;

    // Around the player: as wide as the camera sees, a bit further up the map.
    private static readonly Vector3 AirSize = new Vector3(42f, 1.4f, 30f);
    private static readonly Vector3 AirOffset = new Vector3(0f, 0.8f, 6f);

    private ParticleSystem grains;
    private ParticleSystem dust;
    private ParticleSystem kicks;
    private Bounds sand;

    void OnEnable() => SandTrailPainter.Stepped += Kick;
    void OnDisable() => SandTrailPainter.Stepped -= Kick;

    void Start()
    {
        sand = GetComponent<Renderer>().bounds;
        if (material == null)
        {
            Debug.LogWarning($"{name}: SandWind has no material.", this);
            enabled = false;
            return;
        }

        float angle = GetComponent<SandGround>().WindAngle * Mathf.Deg2Rad;
        Vector3 wind = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * windSpeed;

        grains = Air("Sand grains", wind, new Vector2(0.03f, 0.075f), new Vector2(1.5f, 2.6f), 0.85f, 600);
        var streaks = grains.GetComponent<ParticleSystemRenderer>();
        streaks.renderMode = ParticleSystemRenderMode.Stretch;   // short streaks along the wind
        streaks.velocityScale = 0.03f;
        streaks.lengthScale = 1.5f;

        dust = Air("Sand dust", wind * 0.5f, new Vector2(3f, 6f), new Vector2(4f, 6.5f), 0.13f, 60);
        kicks = Make("Sand kicks", 0.4f, 200);
    }

    void LateUpdate()
    {
        PlayerRefs player = GameManager.Instance != null ? GameManager.Instance.Player : null;
        Vector3 at = player != null ? player.transform.position : Vector3.zero;
        bool onSand = player != null && at.x > sand.min.x && at.x < sand.max.x && at.z > sand.min.z && at.z < sand.max.z;

        float gust = Mathf.Lerp(1f, Mathf.PerlinNoise(Time.time * 0.18f, 3.7f) * 1.6f, gusts);
        float amount = onSand ? gust * Quality : 0f;
        Blow(grains, at, grainsPerSecond * amount);
        Blow(dust, at, dustPerSecond * amount);
    }

    private static float Quality => GameSettings.Graphics == 0 ? 0.4f : 1f;

    private static void Blow(ParticleSystem air, Vector3 player, float perSecond)
    {
        air.transform.position = player + AirOffset;
        ParticleSystem.EmissionModule emission = air.emission;
        emission.rateOverTime = perSecond;
    }

    private void Kick(Vector3 position, Vector3 direction, float size)
    {
        if (kicks == null) return;
        int amount = Mathf.RoundToInt(kickPerStep * Quality);
        for (int i = 0; i < amount; i++)
        {
            Vector2 side = Random.insideUnitCircle;
            kicks.Emit(new ParticleSystem.EmitParams
            {
                position = position + new Vector3(side.x * 0.12f, 0.06f, side.y * 0.12f) * size,
                velocity = (-direction * 0.5f + Vector3.up * Random.Range(0.4f, 0.9f) +
                            new Vector3(side.x, 0f, side.y) * 0.5f) * size,
                startSize = Random.Range(0.18f, 0.4f) * size,
                startLifetime = Random.Range(0.35f, 0.7f)
            }, 1);
        }
    }

    // -----------------------------------------------------------------------

    // A box of air that keeps filling with particles moving along the wind.
    private ParticleSystem Air(string label, Vector3 wind, Vector2 size, Vector2 life, float alpha, int most)
    {
        ParticleSystem air = Make(label, alpha, most);

        ParticleSystem.MainModule main = air.main;
        main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
        main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);

        ParticleSystem.ShapeModule shape = air.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = AirSize;

        ParticleSystem.VelocityOverLifetimeModule velocity = air.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(wind.x * 0.8f, wind.x * 1.2f);
        velocity.y = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
        velocity.z = new ParticleSystem.MinMaxCurve(wind.z * 0.8f, wind.z * 1.2f);

        ParticleSystem.NoiseModule noise = air.noise;   // swirls a little
        noise.enabled = true;
        noise.strength = 0.5f;
        noise.frequency = 0.35f;

        return air;
    }

    private ParticleSystem Make(string label, float alpha, int most)
    {
        var go = new GameObject(label);
        go.transform.SetParent(transform, false);
        ParticleSystem system = go.AddComponent<ParticleSystem>();
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = system.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;   // stays behind when the player moves on
        main.startSpeed = 0f;
        main.startColor = sandColor;
        main.maxParticles = most;

        ParticleSystem.EmissionModule emission = system.emission;
        emission.rateOverTime = 0f;
        ParticleSystem.ShapeModule shape = system.shape;
        shape.enabled = false;

        // In and out softly.
        var fade = new Gradient();
        fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                     new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(alpha, 0.2f),
                             new GradientAlphaKey(alpha, 0.6f), new GradientAlphaKey(0f, 1f) });
        ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
        color.enabled = true;
        color.color = new ParticleSystem.MinMaxGradient(fade);

        ParticleSystemRenderer look = go.GetComponent<ParticleSystemRenderer>();
        look.sharedMaterial = material;
        look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        look.receiveShadows = false;
        system.Play();
        return system;
    }
}
