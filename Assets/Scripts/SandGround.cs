using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;


// A generated sand ground: a grid mesh with optional dunes. Use it as a SEPARATE ground object for
// sand areas (the normal floor stays a flat plane).
//
// The mesh is rebuilt from the numbers below whenever the object is enabled (edit mode too) and is
// never saved into the scene (HideFlags.DontSave), so the .unity file stays small - unlike a
// ProBuilder plane, whose vertices are stored in the scene.
// The dunes are real geometry: the MeshCollider, the player capsule and the NavMesh bake all follow them.
[ExecuteAlways]
[DefaultExecutionOrder(-50)]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class SandGround : MonoBehaviour
{
    [Tooltip("Width (X) and length (Z) in metres. The pivot is the centre.")]
    [SerializeField] private Vector2 size = new Vector2(50f, 50f);

    [Tooltip("Grid cells per metre. 2 = 0.5 m cells (50 x 50 m = about 10k vertices).")]
    [Range(0.5f, 4f)]
    [SerializeField] private float cellsPerMetre = 2f;

    [Header("Dunes (height 0 = flat)")]
    [Tooltip("Highest crest above the pivot, in metres. The lowest valley sits at the pivot.")]
    [SerializeField] private float duneHeight = 2.5f;

    [Tooltip("Metres between dune crests, measured along the wind.")]
    [SerializeField] private float duneSpacing = 20f;

    [Tooltip("0 = round hills, 1 = sharp crests.")]
    [Range(0f, 1f)]
    [SerializeField] private float crestSharpness = 0.4f;

    [Tooltip("Wind direction in degrees (0 = +X). Crests run across it. Use the same value as the " +
             "sand material's Wind Angle so ripples and dunes agree.")]
    [Range(0f, 180f)]
    [SerializeField] private float windAngle = 35f;

    [Tooltip("Flat strip along the edges, in metres, so the border meets the floor around it at the pivot height.")]
    [SerializeField] private float flatBorder = 5f;

    [SerializeField] private int seed = 1;

    private Mesh mesh;
    private bool rebuildRequested;

    public float WindAngle => windAngle;   // SandWind blows the same way as the dunes run

    void OnEnable()
    {
        Build();
    }

    void Start()
    {
        if (Application.isPlaying) EnsureNavMesh();
    }

    // Nobody baked this sand: without a NavMesh no enemy can walk here, so it is made now. That costs
    // a moment at every start - RPG Scene Builder -> Bake Sand NavMesh saves it with the scene.
    private void EnsureNavMesh()
    {
        NavMeshSurface surface = GetComponent<NavMeshSurface>();
        if (surface == null || surface.navMeshData != null) return;

        surface.BuildNavMesh();
        Debug.LogWarning($"{name}: the NavMesh was not baked, it was made at start. " +
                         "To save it: RPG Scene Builder -> Bake Sand NavMesh.", this);

        // Agents that woke up without a NavMesh stay dead until they are switched on again.
        foreach (NavMeshAgent agent in FindObjectsByType<NavMeshAgent>())
        {
            if (!agent.enabled || agent.isOnNavMesh) continue;
            agent.enabled = false;
            agent.enabled = true;
        }
    }

    // OnValidate may not touch the MeshCollider, so the rebuild happens in the next Update.
    void OnValidate()
    {
        rebuildRequested = true;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.QueuePlayerLoopUpdate();   // make edit-mode Update run soon
#endif
    }

    void Update()
    {
        if (!rebuildRequested) return;
        rebuildRequested = false;
        Build();
    }

    void OnDestroy()
    {
        if (mesh == null) return;
        if (Application.isPlaying) Destroy(mesh);
        else DestroyImmediate(mesh);
    }

    [ContextMenu("Rebuild Mesh")]
    public void Build()
    {
        if (mesh == null)
        {
            mesh = new Mesh { name = "SandGround (generated)", hideFlags = HideFlags.DontSave };
        }

        int cellsX = Mathf.Max(1, Mathf.RoundToInt(size.x * cellsPerMetre));
        int cellsZ = Mathf.Max(1, Mathf.RoundToInt(size.y * cellsPerMetre));
        int rowLength = cellsX + 1;
        int vertexCount = rowLength * (cellsZ + 1);

        var vertices = new Vector3[vertexCount];
        var uvs = new Vector2[vertexCount];
        var triangles = new int[cellsX * cellsZ * 6];

        // Pass 1: raw dune shape, remember the lowest and highest point.
        float lowest = float.MaxValue;
        float highest = float.MinValue;
        for (int z = 0; z <= cellsZ; z++)
        {
            for (int x = 0; x <= cellsX; x++)
            {
                float px = -size.x * 0.5f + size.x * x / cellsX;
                float pz = -size.y * 0.5f + size.y * z / cellsZ;
                int i = z * rowLength + x;
                float shape = DuneShape(px, pz);
                vertices[i] = new Vector3(px, shape, pz);
                uvs[i] = new Vector2(px, pz);   // metres; the sand shader works in world space anyway
                lowest = Mathf.Min(lowest, shape);
                highest = Mathf.Max(highest, shape);
            }
        }

        // Pass 2: lowest valley = pivot height, highest crest = duneHeight, edges flattened to the pivot.
        float range = Mathf.Max(highest - lowest, 1e-4f);
        for (int i = 0; i < vertexCount; i++)
        {
            Vector3 v = vertices[i];
            v.y = duneHeight > 0f ? (v.y - lowest) / range * duneHeight * BorderFade(v.x, v.z) : 0f;
            vertices[i] = v;
        }

        int t = 0;
        for (int z = 0; z < cellsZ; z++)
        {
            for (int x = 0; x < cellsX; x++)
            {
                int bottomLeft = z * rowLength + x;
                int topLeft = bottomLeft + rowLength;
                // Clockwise seen from above = facing up in Unity.
                triangles[t++] = bottomLeft;
                triangles[t++] = topLeft;
                triangles[t++] = topLeft + 1;
                triangles[t++] = bottomLeft;
                triangles[t++] = topLeft + 1;
                triangles[t++] = bottomLeft + 1;
            }
        }

        mesh.Clear();
        mesh.indexFormat = vertexCount > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        mesh.vertices = vertices;
        mesh.uv = uvs;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        GetComponent<MeshFilter>().sharedMesh = mesh;

        var meshCollider = GetComponent<MeshCollider>();
        if (meshCollider != null)
        {
            meshCollider.sharedMesh = null;   // force the collider to re-cook the changed mesh
            meshCollider.sharedMesh = mesh;
        }
    }

    // Raw dune shape (unitless, roughly 0-1). Build() remaps it so valleys sit at the pivot.
    private float DuneShape(float x, float z)
    {
        float wind = windAngle * Mathf.Deg2Rad;
        Vector2 along = new Vector2(Mathf.Cos(wind), Mathf.Sin(wind));
        Vector2 across = new Vector2(-along.y, along.x);
        // Perlin noise looks mirrored around 0, so keep the inputs positive.
        float offsetA = 1000f + seed * 17.31f;
        float offsetB = 1000f + seed * 7.77f;

        // Crests repeat every duneSpacing along the wind and stretch 3x longer across it.
        float u = (x * along.x + z * along.y) / Mathf.Max(duneSpacing, 0.1f);
        float v = (x * across.x + z * across.y) / Mathf.Max(duneSpacing * 3f, 0.1f);
        float n = Mathf.PerlinNoise(u + offsetA, v + offsetB);
        float ridged = 1f - Mathf.Abs(n * 2f - 1f);
        float shape = Mathf.Lerp(n, ridged, crestSharpness);

        float detailScale = Mathf.Max(duneSpacing * 0.35f, 0.1f);
        float detail = Mathf.PerlinNoise(x / detailScale + offsetB, z / detailScale + offsetA) - 0.5f;
        return shape + detail * 0.25f;
    }

    // 1 inside, 0 at the edge: the border meets the surrounding floor at the pivot height.
    private float BorderFade(float x, float z)
    {
        if (flatBorder <= 0f) return 1f;
        float edge = Mathf.Min(size.x * 0.5f - Mathf.Abs(x), size.y * 0.5f - Mathf.Abs(z));
        return Mathf.SmoothStep(0f, 1f, edge / flatBorder);
    }

    
}
