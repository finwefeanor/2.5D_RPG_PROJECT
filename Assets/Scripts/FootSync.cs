// ============================================================
//  FootSync.cs  -  Assets/Scripts/
//  Keeps the feet on the ground for everything that walks with a
//  NavMeshAgent (Enemy, Summon): the body may only move as fast as
//  the legs show at this moment.
//
//  Standing -> running is a 0.25 s blend. The agent alone is at
//  full speed long before that, so the body slid ahead of the legs.
//  Here the speed grows with the blend, and a flinch holds it.
//
//  The Animator Controller needs these tags on its base layer:
//    Move   - the walk / run state
//    Flinch - hit states that must not slide
// ============================================================
using UnityEngine;
using UnityEngine.AI;

public static class FootSync
{
    private static readonly int MoveTag = Animator.StringToHash("Move");
    private static readonly int FlinchTag = Animator.StringToHash("Flinch");

    private const float StartSpeed = 0.35f;   // m/s while the legs still stand: enough to start the walk

    // 0 = the legs stand, 1 = the walk / run is fully there.
    public static float MoveWeight(Animator animator)
    {
        if (animator == null) return 1f;
        bool moves = animator.GetCurrentAnimatorStateInfo(0).tagHash == MoveTag;
        if (!animator.IsInTransition(0)) return moves ? 1f : 0f;

        float blend = Mathf.Clamp01(animator.GetAnimatorTransitionInfo(0).normalizedTime);
        bool willMove = animator.GetNextAnimatorStateInfo(0).tagHash == MoveTag;
        return (moves ? 1f - blend : 0f) + (willMove ? blend : 0f);
    }

    // Agent speed for this frame. The body also slows down while it turns, so it doesn't
    // drift sideways with the walk playing forward.
    public static float Speed(Animator animator, NavMeshAgent agent, float fullSpeed)
    {
        if (animator != null && Flinches(animator)) return 0f;

        Vector3 wanted = agent.desiredVelocity;
        wanted.y = 0f;
        float facing = wanted.sqrMagnitude > 0.01f
            ? Mathf.Clamp(Vector3.Dot(agent.transform.forward, wanted.normalized), 0.3f, 1f)
            : 1f;
        return Mathf.Max(fullSpeed * facing * MoveWeight(animator), Mathf.Min(StartSpeed, fullSpeed));
    }

    // Playback of the move clip. clipSpeed = m/s its feet cover at playback 1. During the blend
    // the legs show only part of the step, so the clip itself keeps its full pace.
    public static float Playback(Animator animator, float speed, float clipSpeed, float min, float max)
    {
        float weight = Mathf.Max(0.35f, MoveWeight(animator));
        return Mathf.Clamp(speed / (Mathf.Max(0.01f, clipSpeed) * weight), min, max);
    }

    // Real speed along the facing direction. Sideways drift and being pushed don't count.
    public static float ForwardSpeed(NavMeshAgent agent)
    {
        if (agent == null || !agent.enabled) return 0f;
        return Mathf.Max(0f, Vector3.Dot(agent.velocity, agent.transform.forward));
    }

    // Can it raise a shield now, or is a flinch / swing still showing?
    public static bool IsFree(Animator animator)
    {
        if (animator == null) return true;
        return !animator.IsInTransition(0) && !Flinches(animator);
    }

    private static bool Flinches(Animator animator)
    {
        return animator.GetCurrentAnimatorStateInfo(0).tagHash == FlinchTag
            || (animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).tagHash == FlinchTag);
    }
}
