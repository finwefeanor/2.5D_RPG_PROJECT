// ============================================================
//  GroundIce.cs  -  Assets/Scripts/
//  On the VFX_GroundIce prefab (AbilityDefinition.groundIce).
//
//  Ice that runs over the ground around the caster (Frost Nova):
//    - a disc laid over the real ground (rays, so it follows
//      dunes and slopes), drawn by the shader RPG/Ground Ice
//    - a ring of spikes that grows with it (IceMesh)
//  It spreads, stays as long as the enemies are frozen, melts and
//  removes itself. Visual only: PlayerAttack decides who is hit,
//  and gives the radius and the time from the ability.
// ============================================================
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class GroundIce : MonoBehaviour
{
    [Header("Time (seconds)")]
    public float spreadTime = 0.3f;
    public float meltTime = 0.9f;

    [Header("Spikes")]
    [Tooltip("Material with the shader RPG/Ice Crystal.")]
    public Material spikeMaterial;
    [Tooltip("Number of spikes for a 4 m nova; a bigger circle gets more.")]
    public int spikes = 42;
    [Tooltip("Metres, longest spike at the border. The inner ones are about half.")]
    public float spikeLength = 1.15f;

    [Header("Ground")]
    [Tooltip("Metres the ice lies above the ground.")]
    public float lift = 0.03f;
    [Tooltip("A step higher than this (a crate, a wall top) is not covered.")]
    public float maxStep = 0.5f;

    private const int Rings = 10;
    private const int Segments = 36;
    private const float Overhang = 1.12f;   // the shader's ragged border reaches this far past the radius

    private static readonly int RadiusId = Shader.PropertyToID("_Radius");
    private static readonly int SpreadId = Shader.PropertyToID("_Spread");
    private static readonly int MeltId = Shader.PropertyToID("_Melt");
    private static readonly int GrowId = Shader.PropertyToID("_Grow");
    private static readonly int FadeId = Shader.PropertyToID("_Fade");

    private MeshRenderer discRenderer;
    private MeshRenderer spikeRenderer;
    private Mesh discMesh;
    private Mesh spikeMesh;
    private MaterialPropertyBlock block;
    private float radius;
    private float holdTime;
    private float age;
    private bool playing;

    // radius = the ability's hit radius, hold = seconds the ice stays before it melts.
    public void Play(float radius, float hold, LayerMask ground)
    {
        this.radius = Mathf.Max(0.5f, radius);
        this.holdTime = Mathf.Max(0f, hold);
        this.block = new MaterialPropertyBlock();
        this.discRenderer = GetComponent<MeshRenderer>();

        float[,] heights = SampleGround(ground);
        discMesh = BuildDisc(heights);
        GetComponent<MeshFilter>().sharedMesh = discMesh;
        BuildSpikes(heights);

        playing = true;
        Show();
    }

    void Update()
    {
        if (!playing) return;
        age += Time.deltaTime;
        if (age >= spreadTime + holdTime + meltTime)
        {
            Destroy(gameObject);
            return;
        }
        Show();
    }

    void OnDestroy()
    {
        if (discMesh != null) Destroy(discMesh);
        if (spikeMesh != null) Destroy(spikeMesh);
    }

    private void Show()
    {
        float spread = Mathf.Clamp01(age / Mathf.Max(0.01f, spreadTime));
        spread = 1f - (1f - spread) * (1f - spread);   // shoots out, then slows down
        float melt = Mathf.Clamp01((age - spreadTime - holdTime) / Mathf.Max(0.01f, meltTime));

        block.Clear();
        block.SetFloat(RadiusId, radius);
        block.SetFloat(SpreadId, spread);
        block.SetFloat(MeltId, melt);
        discRenderer.SetPropertyBlock(block);

        if (spikeRenderer == null) return;
        block.Clear();
        block.SetFloat(GrowId, spread);
        block.SetFloat(FadeId, melt);
        spikeRenderer.SetPropertyBlock(block);
    }

    // Height of the ground, relative to this object, for every point of the disc.
    // Ring by ring outward: a point without ground takes the height of its inner neighbour.
    private float[,] SampleGround(LayerMask ground)
    {
        float[,] heights = new float[Rings + 1, Segments];
        float centre = GroundHeight(0f, 0f, 0f, ground);
        for (int s = 0; s < Segments; s++) heights[0, s] = centre;

        for (int r = 1; r <= Rings; r++)
        {
            for (int s = 0; s < Segments; s++)
            {
                Vector2 p = Point(r, s);
                heights[r, s] = GroundHeight(p.x, p.y, heights[r - 1, s], ground);
            }
        }
        return heights;
    }

    private float GroundHeight(float x, float z, float near, LayerMask ground)
    {
        const float up = 1f, down = 1.5f;
        Vector3 from = transform.position + new Vector3(x, near + up, z);
        if (!Physics.Raycast(from, Vector3.down, out RaycastHit hit, up + down, ground, QueryTriggerInteraction.Ignore))
            return near;
        float height = hit.point.y - transform.position.y;
        return Mathf.Abs(height - near) > maxStep ? near : height;
    }

    private Vector2 Point(int ring, int segment)
    {
        float angle = segment * Mathf.PI * 2f / Segments;
        float distance = radius * Overhang * ring / Rings;
        return new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * distance;
    }

    private Mesh BuildDisc(float[,] heights)
    {
        List<Vector3> vertices = new List<Vector3>();
        List<Vector2> metres = new List<Vector2>();
        List<int> triangles = new List<int>();

        for (int r = 0; r <= Rings; r++)
        {
            for (int s = 0; s < Segments; s++)
            {
                Vector2 p = Point(r, s);
                vertices.Add(new Vector3(p.x, heights[r, s] + lift, p.y));
                metres.Add(p);
            }
        }

        for (int r = 0; r < Rings; r++)
        {
            for (int s = 0; s < Segments; s++)
            {
                int next = (s + 1) % Segments;
                int inner1 = r * Segments + s, inner2 = r * Segments + next;
                int outer1 = inner1 + Segments, outer2 = inner2 + Segments;
                triangles.Add(inner1); triangles.Add(outer1); triangles.Add(outer2);
                if (r == 0) continue;   // the first ring is one point: no second triangle
                triangles.Add(inner1); triangles.Add(outer2); triangles.Add(inner2);
            }
        }

        Mesh mesh = new Mesh { name = "GroundIce" };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, metres);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    // Two of three spikes stand in the border, leaning outward; the rest are small ones inside.
    private void BuildSpikes(float[,] heights)
    {
        int count = Mathf.RoundToInt(spikes * radius / 4f);
        if (spikeMaterial == null || count <= 0) return;

        IceMesh ice = new IceMesh();
        for (int i = 0; i < count; i++)
        {
            bool border = i % 3 != 0;
            float angle = (i + Random.Range(-0.4f, 0.4f)) / count * Mathf.PI * 2f;
            float share = border ? Random.Range(0.72f, 0.92f) : Random.Range(0.45f, 0.7f);
            float length = spikeLength * (border ? Random.Range(0.55f, 1f) : Random.Range(0.3f, 0.5f));

            Vector3 outward = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            Vector3 foot = outward * (share * radius);
            foot.y = HeightAt(heights, angle, share);

            Vector3 lean = outward * Random.Range(0.25f, 0.75f)
                         + new Vector3(Random.Range(-0.2f, 0.2f), 0f, Random.Range(-0.2f, 0.2f));
            ice.AddSpike(foot, Vector3.up + lean, length, length * Random.Range(0.14f, 0.2f), share);
        }
        spikeMesh = ice.Build("GroundIceSpikes");

        GameObject child = new GameObject("Spikes", typeof(MeshFilter), typeof(MeshRenderer));
        child.transform.SetParent(transform, false);
        child.GetComponent<MeshFilter>().sharedMesh = spikeMesh;
        spikeRenderer = child.GetComponent<MeshRenderer>();
        spikeRenderer.sharedMaterial = spikeMaterial;
        spikeRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    // Nearest sampled height: a spike is buried a little, so it needs no more.
    private static float HeightAt(float[,] heights, float angle, float share)
    {
        int ring = Mathf.Clamp(Mathf.RoundToInt(share / Overhang * Rings), 0, Rings);
        int segment = Mathf.RoundToInt(angle / (Mathf.PI * 2f) * Segments);
        return heights[ring, (segment % Segments + Segments) % Segments];
    }
}
