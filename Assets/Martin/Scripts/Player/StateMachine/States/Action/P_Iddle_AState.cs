using UnityEngine;

public class P_Iddle_AState : PlayerState
{
    public P_Iddle_AState(PlayerControl player) : base(player) { }
    public override void OnEnter()
    {
        Debug.Log("Enter Iddle Action State");
        timerIdle2 = 0;
        if (player.Anim != null)
        {
            int idle = Animator.StringToHash("Idle");

            if (player.Anim.HasState(0, idle) && player.IsGrounded())
            {
                player.Anim.SetBool("Idle2", false);
                player.Anim.SetBool("Idle", true);
            }
            else
            {
                Debug.Log("[PlayerAnimator] is missing idle State");
            }
        }
    }
    bool isProjecting;
    int trueIndex = -1;
    public override void OnUpdate()
    {

        if (player.IsGrounded())
        {
            player.canDash = true;
        }

        if (player.Input.moveInput.magnitude > 0.1f && player.IsGrounded())
        {
            player.Anim.SetBool("Walking", true);
        }
        else
        {
            player.Anim.SetBool("Walking", false);
            player.Anim.SetBool("Idle", true);
        }
        Idle2();

        if (player.canDash)
        {
            if (player.Input.hasDashed)
            {
                player.ChangeActionState(player.dash_AState);
                return;
            }
        }

        //===================== ATTACKS =====================
        //--> Attacks require the player to be grounded. If pressed in the air the input
        //    stays buffered, so it still triggers if the player lands inside the buffer window.
        if (player.Input.AttackBuffered && player.IsGrounded())
        {
            var type = player.Input.bufferedAttackType;

            //--> Ranged character holding aim + left click = shoot
            if (type == AttackInputType.Primary && player.IsAiming)
            {
                //--> Respect the fire rate (timeBtwShot); keep the input buffered until ready
                if (player.shoot_AState.IsReady)
                {
                    player.Input.UseAttackBufer();
                    player.ChangeActionState(player.shoot_AState);
                    return;
                }
            }
            //--> Left click (not aiming) or [F]: melee attack, for both melee and ranged characters
            else if (type == AttackInputType.Primary || type == AttackInputType.Melee)
            {
                player.Input.UseAttackBufer();
                player.ChangeActionState(player.attack_AState);
                return;
            }
        }

        //===================== SKILLS =====================
        int index = player.Input.skillPressedIndex;

        if (isProjecting)
        {
            var skill = player.GetSkill(trueIndex);

            //--> Skills require the player to be grounded: cancel the projection if we left the ground
            if (skill == null || !player.IsGrounded())
            {
                if (skill != null) skill.DestroyProjectionObject();
                trueIndex = -1;
                isProjecting = false;
                return;
            }

            if (player.Input.skillCanceled)
            {
                skill.DestroyProjectionObject();
                player.skill_AState.SetSkill(skill, trueIndex);
                trueIndex = -1;
                isProjecting = false;
                player.ChangeActionState(player.skill_AState);
            }
            else
            {
                skill.UpdateProjectionPosition(player, player.GetViewPoint(), GetLockTargetPos());
            }
            return;
        }

        //--> Skills require the player to be grounded (the press stays until the key is released)
        if (index != -1 && player.IsGrounded())
        {
            var skill = player.GetSkill(index);

            if (skill != null && player.IsSkillReady(index))
            {
                Debug.Log($"Player: Try change to skill state {index}");

                //--> One press = one cast
                player.Input.UseSkillPress();
                trueIndex = index;

                if (skill.haveProjection)
                {
                    skill.CreateProjection(player);
                    skill.UpdateProjectionPosition(player, player.GetViewPoint(), GetLockTargetPos());
                    isProjecting = true;
                    return;
                }

                player.skill_AState.SetSkill(skill, index);
                player.ChangeActionState(player.skill_AState);
                return;
            }
        }

        base.OnUpdate();
    }

    Vector3 GetLockTargetPos()
    {
        if (player.lockOnTarget != null && player.lockOnTarget.isTargeting && player.lockOnTarget.CurrentTarget != null)
        {
            return player.lockOnTarget.CurrentTarget.position;
        }
        return Vector3.zero;
    }

    void Idle2()
    {
        int idle2 = Animator.StringToHash("Idle2");
        if (timerIdle2 < 5f && !idle2Active)
        {
            timerIdle2 += Time.deltaTime;
        }
        if (player.Anim.IsInTransition(0) && player.Anim.GetBool(idle2))
        {
            idle2Active = false;
            player.Anim.SetBool("Idle2", false);
        }
        if (timerIdle2 >= 5f && !player.Anim.GetBool(idle2))
        {
            if (player.Anim != null)
            {
                if (player.Anim.HasState(0, idle2))
                {
                    player.Anim.SetBool("Idle2", true);
                    idle2Active = true;
                    timerIdle2 = 0;
                }
                else
                {
                    Debug.Log("[PlayerAnimator] is missing idle2 State");
                }
            }
        }
    }
    public override void OnExit()
    {
        timerIdle2 = 0;
        player.Anim.SetBool("Idle2", false);
        player.Anim.SetBool("Walking", false);
        player.Anim.SetBool("Idle", false);
    }
}
