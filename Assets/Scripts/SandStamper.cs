using System.Collections.Generic;
using UnityEngine;


// On the ROOT of anything that leaves a trail in sand (Player, enemies, summons). The pivot must be
// at the feet. It only registers itself; SandTrailPainter decides when and where to stamp.
// Same idea as GameEvents: the painter never holds a reference to a prefab (rule 1).
[DisallowMultipleComponent]
public class SandStamper : MonoBehaviour
{
    // Everything that can leave a trail right now. Read by SandTrailPainter every frame.
    public static readonly List<SandStamper> Active = new List<SandStamper>();

    [Tooltip("Half the trail width, in metres (scaled by the object's scale).")]
    [SerializeField] private float radius = 0.3f;

    [Tooltip("How deep the groove is, 0-1 (1 = the material's full Groove Depth).")]
    [Range(0f, 1f)]
    [SerializeField] private float strength = 1f;

    public float Radius => radius;
    public float Strength => strength;

    // Painter bookkeeping: where this stamper's last stamp ended, so the next one draws a line.
    public Vector3 LastPosition { get; set; }
    public bool HasLast { get; set; }

    void OnEnable()
    {
        HasLast = false;
        Active.Add(this);
    }

    void OnDisable()
    {
        Active.Remove(this);
    }
}
