using System.Collections.Generic;
using UnityEngine;


// On the ROOT of anything that leaves footprints in sand (Player, enemies, summons). The pivot must be
// at the feet. It only registers itself; SandTrailPainter decides when and where to stamp.
// Same idea as GameEvents: the painter never holds a reference to a prefab (rule 1).
[DisallowMultipleComponent]
public class SandStamper : MonoBehaviour
{
    // Everything that can leave a trail right now. Read by SandTrailPainter every frame.
    public static readonly List<SandStamper> Active = new List<SandStamper>();

    [Tooltip("Size of the body in metres (scaled by the object's scale). A footprint is about half of it wide.")]
    [SerializeField] private float radius = 0.3f;

    [Tooltip("How deep the prints are, 0-1 (1 = the material's full Groove Depth).")]
    [Range(0f, 1f)]
    [SerializeField] private float strength = 1f;

    public float Radius => radius;
    public float Strength => strength;

    // Leap, dash, somersault, falling: the body moves over the sand, but the feet don't touch it.
    public bool InAir => player != null && (player.IsLeaping || player.IsAirborne);

    // Painter bookkeeping.
    public Vector3 LastPosition { get; set; }
    public bool HasLast { get; set; }
    public float SinceStep { get; set; }     // metres walked since the last print
    public bool LeftNext { get; set; }
    public bool WasInAir { get; set; }

    private PlayerController player;   // null on enemies and summons: they never leave the ground

    void Awake()
    {
        player = GetComponent<PlayerController>();
    }

    void OnEnable()
    {
        HasLast = false;
        WasInAir = false;
        Active.Add(this);
    }

    void OnDisable()
    {
        Active.Remove(this);
    }
}
