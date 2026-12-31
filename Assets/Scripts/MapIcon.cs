// ============================================================
//  MapIcon.cs  -  Assets/Scripts/
//  On anything the map should show (MiniMap). It only says how it
//  looks there. Disable the component to take it off the map.
// ============================================================
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class MapIcon : MonoBehaviour
{
    public static readonly List<MapIcon> All = new List<MapIcon>();

    [SerializeField] private Color color = Color.red;

    [Tooltip("Size on the map in canvas units (the map is 260 wide).")]
    [SerializeField] private float size = 14f;

    [Tooltip("A place to go to (chest, portal, merchant): a diamond that waits at the edge of the map while it is " +
             "far away. Off = a dot that is only there when it is near.")]
    [SerializeField] private bool place;

    private Enemy enemy;

    public Color Color => color;
    public float Size => size;
    public bool Place => place;
    public bool Visible => enemy == null || !enemy.IsDead;   // a corpse lies around for a moment

    void Awake() => enemy = GetComponent<Enemy>();
    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);
}
