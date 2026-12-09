using UnityEngine;

public class SandTrailPainter : MonoBehaviour
{
    [SerializeField] private Material stampMaterial;
    [SerializeField] private Transform[] stampers;
    [SerializeField] private Vector2 worldMin = new Vector2(-50f, -50f);
    [SerializeField] private float worldSize = 100f;
    [SerializeField] private float brushRadius = 0.4f;

    private RenderTexture trailA;
    private RenderTexture trailB;

    private void Awake()
    {
        this.trailA = CreateTrailTexture();
        this.trailB = CreateTrailTexture();
        Shader.SetGlobalVector("_SandTrailArea", new Vector4(worldMin.x, worldMin.y, worldSize, 0f));
    }

private RenderTexture CreateTrailTexture()
{
    RenderTexture rt = new RenderTexture(1024, 1024, 0, RenderTextureFormat.R8);
    rt.wrapMode = TextureWrapMode.Clamp;
    rt.filterMode = FilterMode.Bilinear;
    rt.Create();

    RenderTexture previous = RenderTexture.active;
    RenderTexture.active = rt;
    GL.Clear(false, true, Color.black);
    RenderTexture.active = previous;
    return rt;
}
    private void Update()
    {
        foreach (Transform t in stampers)
        {
            Vector2 uv = new Vector2(
                (t.position.x - worldMin.x) / worldSize,
                (t.position.z - worldMin.y) / worldSize);
            stampMaterial.SetVector("_StampUV", new Vector4(uv.x, uv.y, brushRadius / worldSize, 0f));
            Graphics.Blit(trailA, trailB, stampMaterial);
            (trailA, trailB) = (trailB, trailA);
        }
        Shader.SetGlobalTexture("_SandTrailMap", trailA);
    }


    private void OnDestroy()
    {
        this.trailA.Release();
        this.trailB.Release();
    }
    
}
