// ============================================================
//  AimLine.cs  -  Assets/Scripts/
//  The thin line along which an archer will shoot. It gets stronger
//  while he aims and turns bright when he doesn't turn any more:
//  that is the moment to step aside.
//  Made and used by EnemyArcher. Players can switch it off:
//  Settings -> Aim line (GameSettings.AimLine).
// ============================================================
using UnityEngine;

public class AimLine
{
    private static readonly Color Aiming = new Color(1f, 0.35f, 0.2f);
    private static readonly Color Locked = new Color(1f, 0.85f, 0.45f);
    private const float Width = 0.06f;

    private readonly Transform owner;
    private readonly Material material;    // one that shows the line's own colours
    private LineRenderer line;

    public AimLine(Transform owner, Material material)
    {
        this.owner = owner;
        this.material = material;
    }

    // strength 0..1 = how far the shot is.
    public void Show(Vector3 from, Vector3 way, float length, float strength, bool locked)
    {
        if (!GameSettings.AimLine || material == null)
        {
            Hide();
            return;
        }
        if (line == null) Build();

        line.enabled = true;
        line.SetPosition(0, from);
        line.SetPosition(1, from + way * length);
        Color c = locked ? Locked : Aiming;
        c.a = locked ? 0.95f : Mathf.Lerp(0.15f, 0.6f, strength);
        line.startColor = c;
        c.a *= 0.35f;
        line.endColor = c;
        line.widthMultiplier = Width * (locked ? 1.6f : 1f);
    }

    public void Hide()
    {
        if (line != null) line.enabled = false;
    }

    public void Destroy()
    {
        if (line != null) Object.Destroy(line.gameObject);
    }

    private void Build()
    {
        line = new GameObject("AimLine").AddComponent<LineRenderer>();
        line.transform.SetParent(owner, false);
        line.useWorldSpace = true;
        line.sharedMaterial = material;
        line.positionCount = 2;
        line.numCapVertices = 2;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
    }
}
