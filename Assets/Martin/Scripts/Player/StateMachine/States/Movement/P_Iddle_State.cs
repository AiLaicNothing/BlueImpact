using UnityEngine;

public class P_Iddle_State : PlayerState
{
    public P_Iddle_State(PlayerControl player) : base(player) { }
    public override void OnEnter()
    {
        Debug.Log("Enter Iddle State");
        if (player.isPerformingAct)
        {
            return;
        }
        //--> Play the animation

        if (player.Anim != null)
        {
            int idle = Animator.StringToHash("Idle");

            if (player.Anim.HasState(0, idle))
            {
                player.Anim.SetBool("Idle", true);
            }
            else
            {
                Debug.Log("[PlayerAnimator] is missing idle State");
            }
        }
        timerIdle2 = 0;
        idle2Active = false;
        hasEnteredIdle2 = false;
    }

    public override void OnUpdate()
    {

        if (!player.IsGrounded())
        {
            player.ChangeState(player.fall_State);
            return;
        }

        if (player.Input.moveInput.magnitude > 0.1f)
        {
            player.ChangeState(player.move_State);
            return;
        }

        if (player.Input.hasJumped)
        {
            player.ChangeState(player.jump_State);
            return;
        }
        Idle2();

    }
    void Idle2()
    {
        int idle2 = Animator.StringToHash("Idle2");
        int idle = Animator.StringToHash("Idle");
        AnimatorStateInfo stateInfo = player.Anim.GetCurrentAnimatorStateInfo(0);
        if (idle2Active)
        {
            if (stateInfo.shortNameHash == idle2)
            {
                hasEnteredIdle2 = true;
            }
            if (hasEnteredIdle2 && stateInfo.shortNameHash == idle2 && !player.Anim.IsInTransition(0))
            {
                idle2Active = false;
                hasEnteredIdle2 = false;
                timerIdle2 = 0f; 
            }
            return;
        }
        if (stateInfo.shortNameHash == idle && !player.Anim.IsInTransition(0))
        {
            timerIdle2 += Time.deltaTime;
            Debug.Log(timerIdle2);
            if (timerIdle2 >= 8f)
            {
                if (player.Anim.HasState(0, idle2))
                {
                    player.Anim.SetTrigger("Idle2");
                    idle2Active = true;
                    hasEnteredIdle2 = false;
                    timerIdle2 = 0f;
                }
            }
        }
    }
    public override void OnExit()
    {
        timerIdle2 = 0;
        idle2Active = false;
        hasEnteredIdle2 = false;
        player.Anim.ResetTrigger("Idle2");
        player.Anim.SetBool("Idle", false);
    }
}
