// ============================================================
//  SlashVfx.cs  -  Assets/Scripts/
//  On the VFX_Slash_* prefabs (built by VfxBuilder). Draws the
//  blade's arc as a small mesh that sweeps and fades in a blink:
//    Arc    - from fromAngle to toAngle around the player
//             (degrees, 0 = forward, + = right). The prefab is
//             rolled by AbilityDefinition.contactVfxRoll, so one
//             prefab does horizontal, diagonal and vertical cuts.
//    Thrust - a tapered streak shooting forward (stab).
//  Pure visual: hits are decided by PlayerAttack.
// ============================================================
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class SlashVfx : MonoBehaviour
{
    public enum Shape { Arc, Thrust }
    public Shape shape = Shape.Arc;

    [Header("Look")]
    public Color edgeColor = new Color(1f, 1f, 1f, 1f);
    public Color bodyColor = new Color(0.65f, 0.8f, 1f, 0.45f);

    [Header("Time (seconds)")]
    public float sweepTime = 0.09f;
    public float fadeTime = 0.16f;

    [Header("Arc")]
    public float innerRadius = 0.7f;
    public float outerRadius = 1.75f;
    public float fromAngle = -85f;
    public float toAngle = 95f;
    [Tooltip("Degrees of tail behind the leading edge.")]
    public float tailAngle = 150f;

    [Header("Thrust")]
    public float startDistance = 0.4f;
    public float length = 2.2f;
    public float width = 0.4f;

    private const int Segments = 28;
    private Mesh mesh;
    private float age;
    private readonly List<Vector3> vertices = new List<Vector3>();
    private readonly List<Color> colors = new List<Color>();

    void Awake()
    {
        mesh = new Mesh { name = "Slash" };
        mesh.MarkDynamic();

        // Three rows of points along the arc / streak = two strips of quads.
        List<Vector2> uvs = new List<Vector2>();
        List<int> triangles = new List<int>();
        for (int i = 0; i <= Segments; i++)
        {
            for (int row = 0; row < 3; row++)
            {
                vertices.Add(Vector3.zero);
                colors.Add(Color.clear);
                uvs.Add(new Vector2(0.5f, 0.5f));
            }
            if (i == Segments) break;
            for (int row = 0; row < 2; row++)
            {
                int a = i * 3 + row;
                triangles.Add(a);     triangles.Add(a + 1); triangles.Add(a + 3);
                triangles.Add(a + 1); triangles.Add(a + 4); triangles.Add(a + 3);
            }
        }
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetColors(colors);
        mesh.SetTriangles(triangles, 0);
        GetComponent<MeshFilter>().sharedMesh = mesh;
        Rebuild();
    }

    void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
    }

    void Update()
    {
        age += Time.deltaTime;
        if (age >= sweepTime + fadeTime)
        {
            Destroy(gameObject);
            return;
        }
        Rebuild();
    }

    private void Rebuild()
    {
        float sweep = Mathf.Clamp01(age / Mathf.Max(0.001f, sweepTime));
        float fade = 1f - Mathf.Clamp01((age - sweepTime) / Mathf.Max(0.001f, fadeTime));
        fade *= fade;

        if (shape == Shape.Arc) BuildArc(sweep, fade);
        else BuildThrust(sweep, fade);

        mesh.SetVertices(vertices);
        mesh.SetColors(colors);
        mesh.RecalculateBounds();
    }

    private void BuildArc(float sweep, float fade)
    {
        // A little of the arc is there on the very first frame.
        float head = Mathf.Lerp(fromAngle, toAngle, Mathf.Max(0.15f, sweep));
        for (int i = 0; i <= Segments; i++)
        {
            float t = (float)i / Segments;
            float angle = Mathf.Lerp(fromAngle, head, t);
            float strength = Mathf.Clamp01(1f - (head - angle) / Mathf.Max(1f, tailAngle));
            strength = strength * strength * fade;

            float rad = angle * Mathf.Deg2Rad;
            Vector3 dir = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
            // The blade is thin where the cut starts and ends.
            float belly = Mathf.Sin(Mathf.Clamp01(t * 0.9f + 0.1f) * Mathf.PI * 0.85f);
            float inner = Mathf.Lerp(outerRadius, innerRadius, belly);

            Set(i, dir * inner, dir * Mathf.Lerp(inner, outerRadius, 0.75f), dir * outerRadius, strength, false);
        }
    }

    private void BuildThrust(float sweep, float fade)
    {
        float reach = length * Mathf.Max(0.2f, sweep);
        for (int i = 0; i <= Segments; i++)
        {
            float t = (float)i / Segments;
            float z = startDistance + reach * t;
            float half = 0.5f * width * (1f - t * t * t) * Mathf.Clamp01(t * 4f);
            Set(i, new Vector3(-half, 0f, z), new Vector3(0f, 0f, z), new Vector3(half, 0f, z), t * fade, true);
        }
    }

    // Arc: transparent inside, bright on the outer edge. Thrust: bright in the middle.
    private void Set(int i, Vector3 a, Vector3 b, Vector3 c, float strength, bool brightMiddle)
    {
        int k = i * 3;
        vertices[k] = a;
        vertices[k + 1] = b;
        vertices[k + 2] = c;

        Color edge = edgeColor;
        edge.a *= strength;
        Color body = bodyColor;
        body.a *= strength;
        Color none = bodyColor;
        none.a = 0f;

        colors[k] = none;
        colors[k + 1] = brightMiddle ? edge : body;
        colors[k + 2] = brightMiddle ? none : edge;
    }
}
