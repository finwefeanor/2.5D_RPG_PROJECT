// ============================================================
//  GoalMarker.cs  -  Assets/Scripts/
//  On anything the player should find (treasure chest, portal).
//  It only says "I am a goal". GoalGuide shows the open goal with
//  the lowest order: text at the top of the screen and an arrow.
//
//  Whoever owns the thing changes Text and calls Complete
//  (TreasureChest). A goal nobody completes, like the portal, stays
//  as the last one.
// ============================================================
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class GoalMarker : MonoBehaviour
{
    public static readonly List<GoalMarker> Open = new List<GoalMarker>();

    [Tooltip("The goal with the lowest number comes first.")]
    [SerializeField] private int order = 10;

    [SerializeField] private string text = "Go there";

    [Tooltip("Height of the marker above this object, in metres.")]
    [SerializeField] private float height = 2.5f;

    public int Order => order;
    public string Text { get => text; set => text = value; }
    public Vector3 Point => transform.position + Vector3.up * height;

    private bool done;

    void OnEnable()
    {
        if (!done) Open.Add(this);
    }

    void OnDisable() => Open.Remove(this);

    public void Complete()
    {
        done = true;
        Open.Remove(this);
    }

    // The one to show now, null = nothing to do here.
    public static GoalMarker Current
    {
        get
        {
            GoalMarker first = null;
            foreach (GoalMarker goal in Open)
                if (first == null || goal.order < first.order) first = goal;
            return first;
        }
    }
}
