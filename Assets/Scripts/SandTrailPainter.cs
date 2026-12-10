using UnityEngine;


// On the sand ground (next to SandGround / the sand MeshRenderer). The ONE place that writes
// the trail map: every frame it collects the SandStampers standing on this sand and draws
// their movement into a render texture. The RPG/Sand shader reads it as global textures
// (_SandTrailMap, _SandTrailArea), so no material or prefab needs a reference to the painter.
//
// Trail map: R = groove, G = rim. It covers the sand renderer's bounds (square, the longer side).
// Only one painter should be active at a time (the globals are shared).
[DisallowMultipleComponent]
public class SandTrailPainter : MonoBehaviour
{
    private const int MaxStampsPerPass = 16;          // = MAX_STAMPS in SandStamp.shader
    private const float MinFadeStep = 2f / 255f;      // smaller steps would round to 0 in 8-bit maps
    private const float MinMoveSqr = 0.02f * 0.02f;   // re-stamp only after moving 2 cm
    private const float MaxSegmentSqr = 2f * 2f;      // longer jump (teleport) = start a new line

    [Tooltip("M_SandStamp (shader Hidden/RPG/SandStamp).")]
    [SerializeField] private Material stampMaterial;

    [Tooltip("The sand surface. The trail map covers its bounds. Empty = the Renderer on this object.")]
    [SerializeField] private Renderer sandRenderer;

    [Tooltip("Stamp only when a character stands on this collider (no trail mid-jump). " +
             "Empty = the Collider on this object. None at all = bounds test only.")]
    [SerializeField] private Collider sandCollider;

    [Tooltip("Trail map size in pixels. One pixel = area size / resolution (50 m / 1024 = 5 cm).")]
    [SerializeField] private int resolution = 1024;

    [Tooltip("Width of the pushed-up sand beside a groove, in metres.")]
    [SerializeField] private float rimWidth = 0.2f;

    [Tooltip("How fast trails fill in again (map units per second, 1 = a full groove). 0 = trails stay forever.")]
    [SerializeField] private float fadePerSecond = 0.01f;

    [Tooltip("A character higher than this above the sand leaves no trail (jumping).")]
    [SerializeField] private float maxStampHeight = 0.25f;

    private static readonly int TrailMapId  = Shader.PropertyToID("_SandTrailMap");
    private static readonly int TrailAreaId = Shader.PropertyToID("_SandTrailArea");
    private static readonly int SegmentId   = Shader.PropertyToID("_StampSegment");
    private static readonly int ShapeId     = Shader.PropertyToID("_StampShape");
    private static readonly int CountId     = Shader.PropertyToID("_StampCount");
    private static readonly int FadeId      = Shader.PropertyToID("_Fade");

    private readonly Vector4[] segments = new Vector4[MaxStampsPerPass];
    private readonly Vector4[] shapes = new Vector4[MaxStampsPerPass];

    private Material stampInstance;   // runtime copy, so the asset is never modified
    private RenderTexture trailA;     // current map (what the sand shows)
    private RenderTexture trailB;     // scratch for the next blit
    private Vector2 areaMin;
    private float areaSize;
    private float pendingFade;
    private bool started;

    // Set up in Start, not Awake/OnEnable: SandGround builds its mesh in OnEnable, and the
    // order of OnEnable calls between two components is not guaranteed.
    void Start()
    {
        started = true;
        Setup();
    }

    void OnEnable()
    {
        if (started) Setup();
    }

    void OnDisable()
    {
        Cleanup();
    }

    void Update()
    {
        if (trailA == null) return;

        pendingFade += fadePerSecond * Time.deltaTime;
        float fade = 0f;
        if (pendingFade >= MinFadeStep)
        {
            fade = pendingFade;
            pendingFade = 0f;
        }

        int count = 0;
        var stampers = SandStamper.Active;
        for (int i = 0; i < stampers.Count; i++)
        {
            SandStamper stamper = stampers[i];
            Vector3 position = stamper.transform.position;

            if (!IsOnSand(position))
            {
                stamper.HasLast = false;   // the next stamp on sand starts a new line
                continue;
            }

            Vector3 from = position;
            if (stamper.HasLast)
            {
                float movedSqr = (position - stamper.LastPosition).sqrMagnitude;
                if (movedSqr < MinMoveSqr) continue;            // standing still: nothing new
                if (movedSqr < MaxSegmentSqr) from = stamper.LastPosition;
            }

            float scale = stamper.transform.lossyScale.x;      // the scale-2 boss leaves a wider trail
            segments[count] = new Vector4(ToU(from.x), ToV(from.z), ToU(position.x), ToV(position.z));
            shapes[count] = new Vector4(stamper.Radius * scale / areaSize, rimWidth * scale / areaSize, stamper.Strength, 0f);
            stamper.LastPosition = position;
            stamper.HasLast = true;
            count++;

            if (count == MaxStampsPerPass)
            {
                Paint(count, fade);
                fade = 0f;
                count = 0;
            }
        }

        if (count > 0 || fade > 0f) Paint(count, fade);
    }

    private void Setup()
    {
        Cleanup();

        if (sandRenderer == null) sandRenderer = GetComponent<Renderer>();
        if (sandCollider == null) sandCollider = GetComponent<Collider>();
        if (stampMaterial == null || sandRenderer == null)
        {
            Debug.LogWarning($"{name}: SandTrailPainter needs a stamp material and a sand Renderer.");
            return;
        }

        Bounds bounds = sandRenderer.bounds;
        areaSize = Mathf.Max(bounds.size.x, bounds.size.z);
        if (areaSize <= 0f)
        {
            Debug.LogWarning($"{name}: the sand Renderer has empty bounds (no mesh yet?).");
            return;
        }
        areaMin = new Vector2(bounds.center.x - areaSize * 0.5f, bounds.center.z - areaSize * 0.5f);

        // Half floats keep slow fading smooth; 8-bit is the fallback (fades in visible steps).
        RenderTextureFormat format = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RGHalf)
            ? RenderTextureFormat.RGHalf
            : RenderTextureFormat.ARGB32;
        trailA = CreateTrailTexture(format);
        trailB = CreateTrailTexture(format);
        stampInstance = new Material(stampMaterial);

        Shader.SetGlobalTexture(TrailMapId, trailA);
        Shader.SetGlobalVector(TrailAreaId, new Vector4(areaMin.x, areaMin.y, areaSize, areaSize / resolution));
    }

    private void Cleanup()
    {
        // z = 0 tells the sand shader "no trails" (it would otherwise read a released texture).
        Shader.SetGlobalVector(TrailAreaId, Vector4.zero);

        if (trailA != null) trailA.Release();
        if (trailB != null) trailB.Release();
        trailA = null;
        trailB = null;

        if (stampInstance != null) Destroy(stampInstance);
        stampInstance = null;
    }

    private RenderTexture CreateTrailTexture(RenderTextureFormat format)
    {
        var rt = new RenderTexture(resolution, resolution, 0, format, RenderTextureReadWrite.Linear);
        rt.name = "SandTrailMap";
        rt.wrapMode = TextureWrapMode.Clamp;
        rt.filterMode = FilterMode.Bilinear;
        rt.Create();

        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = rt;
        GL.Clear(false, true, Color.black);
        RenderTexture.active = previous;
        return rt;
    }

    // One blit draws up to MaxStampsPerPass segments and applies the fade.
    private void Paint(int count, float fade)
    {
        stampInstance.SetVectorArray(SegmentId, segments);
        stampInstance.SetVectorArray(ShapeId, shapes);
        stampInstance.SetFloat(CountId, count);
        stampInstance.SetFloat(FadeId, fade);
        Graphics.Blit(trailA, trailB, stampInstance);
        (trailA, trailB) = (trailB, trailA);
        Shader.SetGlobalTexture(TrailMapId, trailA);
    }

    private bool IsOnSand(Vector3 position)
    {
        if (position.x < areaMin.x || position.z < areaMin.y ||
            position.x > areaMin.x + areaSize || position.z > areaMin.y + areaSize) return false;
        if (sandCollider == null) return true;

        // Pivots are at the feet. Start a little above them so a foot sunk into the mesh still hits.
        var ray = new Ray(position + Vector3.up * 0.5f, Vector3.down);
        return sandCollider.Raycast(ray, out _, 0.5f + maxStampHeight);
    }

    private float ToU(float worldX) => (worldX - areaMin.x) / areaSize;
    private float ToV(float worldZ) => (worldZ - areaMin.y) / areaSize;
}
