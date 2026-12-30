// ============================================================
//  HillPace.cs  -  Assets/Scripts/
//  Slower uphill. Everything that walks owns one (PlayerController,
//  Enemy, Summon), tells it where it is, and multiplies its speed
//  by Factor.
//
//  It measures the climb over the last metre or so, so a small bump
//  changes nothing and only a real hill slows down. Flat and
//  downhill = 1. The animation follows by itself: every mover plays
//  its walk / run by the real speed.
// ============================================================
using UnityEngine;

public class HillPace
{
    private const float Window = 1.2f;        // metres of path the climb is averaged over
    private const float FreeGrade = 0.08f;    // rise per metre that costs nothing (about 5 degrees)
    private const float FullGrade = 0.45f;    // slowest from here on (about 24 degrees)
    private const float Slowest = 0.6f;       // share of the normal speed there
    private const float JumpSqr = 1f;         // moved further than 1 m at once = teleport

    private Vector3 last;
    private bool started;
    private float grade;

    public float Factor => Mathf.Lerp(1f, Slowest, Mathf.InverseLerp(FreeGrade, FullGrade, grade));

    // Once per frame / physics step.
    public void Track(Vector3 position)
    {
        Vector3 moved = position - last;
        if (!started || moved.sqrMagnitude > JumpSqr)
        {
            started = true;
            last = position;
            grade = 0f;
            return;
        }

        float way = new Vector2(moved.x, moved.z).magnitude;
        if (way < 0.02f) return;   // too short to tell: wait for more
        last = position;
        grade = Mathf.Lerp(grade, moved.y / way, Mathf.Min(1f, way / Window));
    }
}
