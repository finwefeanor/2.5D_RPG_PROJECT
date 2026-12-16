// ============================================================
//  PlayerDashState.cs  -  Assets/Scripts/
//  StateMachineBehaviour on the player Animator's "Dash" state
//  (added by RPG Scene Builder -> Set Up Dash Animations).
//  Reports the clip's normalized time to PlayerDash - the
//  animation is the clock of the dash movement.
// ============================================================
using UnityEngine;

public class PlayerDashState : StateMachineBehaviour
{
    private PlayerDash dash;

    public override void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        if (dash == null) dash = animator.GetComponentInParent<PlayerDash>();
        if (dash != null) dash.OnDashAnimationUpdate(0f);
    }

    public override void OnStateUpdate(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        if (dash != null) dash.OnDashAnimationUpdate(stateInfo.normalizedTime);
    }

    public override void OnStateExit(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        if (dash != null) dash.OnDashAnimationEnd();
    }
}
