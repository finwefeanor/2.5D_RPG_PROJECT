using System;
using UnityEngine;


// On the sand ground (next to SandGround / the sand MeshRenderer). The ONE place that writes
// the trail map: every frame it follows the SandStampers walking on this sand and stamps a
// footprint for every step into a render texture. The RPG/Sand shader reads it as global textures
// (_SandTrailMap, _SandTrailArea), so no material or prefab needs a reference to the painter.
//
// Trail map: R = groove, G = rim. It covers a square window around the player and moves along with
// him, so the prints stay sharp however big the sand is. Prints crumble away after fadeSeconds.
// Only one painter should be active at a time (the globals are shared).
[DisallowMultipleComponent]
public class SandTrailPainter : MonoBehaviour
{
    // A step on this sand: position, direction, size (1 = normal body). SandWind throws up some dust.
    public static event Action<Vector3, Vector3, float> Stepped;

    private const int MaxStampsPerPass = 16;          // = MAX_STAMPS in SandStamp.shader
    private const float MinFadeStep = 2f / 255f;      // smaller steps would round to 0 in 8-bit maps
    private const float MinMoveSqr = 0.02f * 0.02f;
    private const float MaxSegmentSqr = 2f * 2f;      // longer jump (teleport) = no steps in between
    private const float RecentreAfter = 3f;           // metres the player walks before the window follows

    // One footprint, for a body of size 1 with radius 0.3. Metres.
    private const float Stride = 0.72f;               // between two prints
    private const float FootSide = 0.17f;             // left / right of the line it walks
    private const float FootWidth = 0.45f;            // share of the stamper's radius
    private const float FootLength = 0.2f;

    [Tooltip("M_SandStamp (shader Hidden/RPG/SandStamp).")]
    [SerializeField] private Material stampMaterial;

    [Tooltip("The sand surface. Prints appear inside its bounds. Empty = the Renderer on this object.")]
    [SerializeField] private Renderer sandRenderer;

    [Tooltip("Stamp only when a character stands on this collider. " +
             "Empty = the Collider on this object. None at all = bounds test only.")]
    [SerializeField] private Collider sandCollider;

    [Tooltip("Trail map size in pixels. One pixel = window size / resolution (48 m / 1024 = 5 cm).")]
    [SerializeField] private int resolution = 1024;

    [Tooltip("Side of the square around the player that has prints, in metres. Smaller = sharper.")]
    [SerializeField] private float windowSize = 48f;

    [Tooltip("Width of the pushed-up sand around a print, in metres.")]
    [SerializeField] private float printRim = 0.08f;

    [Tooltip("Seconds until a full print is gone. 0 = prints stay.")]
    [SerializeField] private float fadeSeconds = 14f;

    [Tooltip("A character higher than this above the sand leaves no print.")]
    [SerializeField] private float maxStampHeight = 0.25f;

    private static readonly int TrailMapId  = Shader.PropertyToID("_SandTrailMap");
    private static readonly int TrailAreaId = Shader.PropertyToID("_SandTrailArea");
    private static readonly int SegmentId   = Shader.PropertyToID("_StampSegment");
    private static readonly int ShapeId     = Shader.PropertyToID("_StampShape");
    private static readonly int CountId     = Shader.PropertyToID("_StampCount");
    private static readonly int FadeId      = Shader.PropertyToID("_Fade");
    private static readonly int ShiftId     = Shader.PropertyToID("_Shift");
    private static readonly int WindowId    = Shader.PropertyToID("_Window");

    private readonly Vector4[] segments = new Vector4[MaxStampsPerPass];
    private readonly Vector4[] shapes = new Vector4[MaxStampsPerPass];
    private int count;                // stamps waiting for the next blit

    private Material stampInstance;   // runtime copy, so the asset is never modified
    private RenderTexture trailA;     // current map (what the sand shows)
    private RenderTexture trailB;     // scratch for the next blit
    private Bounds sand;
    private float texel;              // metres per pixel
    private Vector2Int corner;        // window corner in whole pixels, so a shift never blurs the prints
    private float pendingFade;
    private float emptyAt;            // from here on nothing is left to fade
    private bool started;

    private Vector2 AreaMin => (Vector2)corner * texel;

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

        FollowPlayer();

        if (fadeSeconds > 0f && Time.time < emptyAt) pendingFade += Time.deltaTime / fadeSeconds;
        var stampers = SandStamper.Active;
        for (int i = 0; i < stampers.Count; i++) Track(stampers[i]);

        if (count > 0 || pendingFade >= MinFadeStep) Paint(Vector2Int.zero);
    }

    // -----------------------------------------------------------------------
    // Steps
    // -----------------------------------------------------------------------

    private void Track(SandStamper stamper)
    {
        Vector3 position = stamper.transform.position;

        if (stamper.InAir || !IsOnSand(position))
        {
            stamper.WasInAir = stamper.InAir;
            stamper.HasLast = false;
            return;
        }

        float size = stamper.transform.lossyScale.x;      // the scale-2 boss takes bigger steps
        Vector3 moved = position - stamper.LastPosition;
        moved.y = 0f;
        if (!stamper.HasLast || moved.sqrMagnitude > MaxSegmentSqr)
        {
            // Arrived: both feet at once, deeper after a leap.
            if (stamper.WasInAir)
            {
                Print(stamper, position, stamper.transform.forward, size, true, 1.4f);
                Print(stamper, position, stamper.transform.forward, size, false, 1.4f);
                Stepped?.Invoke(position, stamper.transform.forward, size * 1.6f);
            }
            stamper.WasInAir = false;
            stamper.HasLast = true;
            stamper.LastPosition = position;
            stamper.SinceStep = 0f;
            return;
        }
        if (moved.sqrMagnitude < MinMoveSqr) return;      // standing still: nothing new

        float way = moved.magnitude;
        Vector3 direction = moved / way;
        float stride = Stride * size;
        for (float at = stride - stamper.SinceStep; at <= way; at += stride)
        {
            Vector3 point = stamper.LastPosition + direction * at;
            point.y = position.y;
            Print(stamper, point, direction, size, stamper.LeftNext, 1f);
            stamper.LeftNext = !stamper.LeftNext;
            Stepped?.Invoke(point, direction, size);
        }
        stamper.SinceStep = (stamper.SinceStep + way) % stride;
        stamper.LastPosition = position;
    }

    // A short oval beside the line of walking, never twice the same.
    private void Print(SandStamper stamper, Vector3 position, Vector3 direction, float size, bool left, float deeper)
    {
        if (count == MaxStampsPerPass) Paint(Vector2Int.zero);

        Vector2 point = new Vector2(position.x, position.z);
        if (!InWindow(point)) return;

        Vector2 forward = new Vector2(direction.x, direction.z).normalized;
        Vector2 side = new Vector2(-forward.y, forward.x) * (left ? 1f : -1f);
        point += side * (FootSide * size * UnityEngine.Random.Range(0.8f, 1.2f));
        point += forward * (UnityEngine.Random.Range(-0.06f, 0.06f) * size);
        // Toes a little outwards.
        Vector2 foot = (forward + side * UnityEngine.Random.Range(0.02f, 0.25f)).normalized;
        Vector2 half = foot * (FootLength * 0.5f * size * UnityEngine.Random.Range(0.85f, 1.15f));

        Vector2 a = (point - half - AreaMin) / windowSize;
        Vector2 b = (point + half - AreaMin) / windowSize;
        segments[count] = new Vector4(a.x, a.y, b.x, b.y);
        shapes[count] = new Vector4(stamper.Radius * FootWidth * size * Mathf.Sqrt(deeper) / windowSize,
                                    printRim * size * deeper / windowSize,
                                    Mathf.Clamp01(stamper.Strength * deeper * UnityEngine.Random.Range(0.75f, 1f)), 0f);
        count++;
        emptyAt = Time.time + fadeSeconds * 1.8f;   // the slowest grains (SandStamp.shader) need a bit longer
    }

    // -----------------------------------------------------------------------
    // The window
    // -----------------------------------------------------------------------

    // A bit ahead of the player: the camera looks up the map (+Z).
    private Vector2Int CornerFor(Vector3 player)
    {
        return new Vector2Int(Mathf.RoundToInt((player.x - windowSize * 0.5f) / texel),
                              Mathf.RoundToInt((player.z + 5f - windowSize * 0.5f) / texel));
    }

    private void FollowPlayer()
    {
        PlayerRefs player = GameManager.Instance != null ? GameManager.Instance.Player : null;
        if (player == null) return;

        Vector2Int wanted = CornerFor(player.transform.position);
        Vector2Int shift = wanted - corner;
        float limit = RecentreAfter / texel;
        if (Mathf.Abs(shift.x) < limit && Mathf.Abs(shift.y) < limit) return;

        if (count > 0) Paint(Vector2Int.zero);   // the waiting stamps belong to the old window
        corner = wanted;
        Paint(shift);
    }

    private bool InWindow(Vector2 point)
    {
        Vector2 at = point - AreaMin;
        return at.x > 0f && at.y > 0f && at.x < windowSize && at.y < windowSize;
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

        sand = sandRenderer.bounds;
        if (sand.size.x <= 0f)
        {
            Debug.LogWarning($"{name}: the sand Renderer has empty bounds (no mesh yet?).");
            return;
        }
        texel = windowSize / resolution;
        corner = CornerFor(sand.center);

        // Half floats keep slow fading smooth; 8-bit is the fallback (fades in visible steps).
        RenderTextureFormat format = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RGHalf)
            ? RenderTextureFormat.RGHalf
            : RenderTextureFormat.ARGB32;
        trailA = CreateTrailTexture(format);
        trailB = CreateTrailTexture(format);
        stampInstance = new Material(stampMaterial);
        count = 0;
        pendingFade = 0f;
        Publish();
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

    // One blit: moves the old map by shift pixels, crumbles it, draws the waiting stamps.
    private void Paint(Vector2Int shift)
    {
        float fade = pendingFade >= MinFadeStep ? pendingFade : 0f;
        pendingFade -= fade;

        Vector2 min = AreaMin;
        stampInstance.SetVectorArray(SegmentId, segments);
        stampInstance.SetVectorArray(ShapeId, shapes);
        stampInstance.SetFloat(CountId, count);
        stampInstance.SetFloat(FadeId, fade);
        stampInstance.SetVector(ShiftId, new Vector4((float)shift.x / resolution, (float)shift.y / resolution, 0f, 0f));
        stampInstance.SetVector(WindowId, new Vector4(min.x, min.y, windowSize, 0f));
        Graphics.Blit(trailA, trailB, stampInstance);
        (trailA, trailB) = (trailB, trailA);
        count = 0;
        Publish();
    }

    private void Publish()
    {
        Vector2 min = AreaMin;
        Shader.SetGlobalTexture(TrailMapId, trailA);
        Shader.SetGlobalVector(TrailAreaId, new Vector4(min.x, min.y, windowSize, texel));
    }

    private bool IsOnSand(Vector3 position)
    {
        if (position.x < sand.min.x || position.z < sand.min.z ||
            position.x > sand.max.x || position.z > sand.max.z) return false;
        if (sandCollider == null) return true;

        // Pivots are at the feet. Start a little above them so a foot sunk into the mesh still hits.
        var ray = new Ray(position + Vector3.up * 0.5f, Vector3.down);
        return sandCollider.Raycast(ray, out _, 0.5f + maxStampHeight);
    }
}
