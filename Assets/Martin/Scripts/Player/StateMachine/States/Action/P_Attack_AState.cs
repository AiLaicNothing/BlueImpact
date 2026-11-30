using UnityEngine;

public class P_Attack_AState : PlayerState
{
    public P_Attack_AState(PlayerControl player) : base(player) { }

    int comboIndex;
    float elapsed;
    bool hasHit;

    //--> A melee input pressed during this step, waiting for the combo window to open.
    //    Before, an input pressed earlier than (comboWindowStart - attackBufferTime) was lost,
    //    which made combos feel unresponsive / need mashing.
    bool nextQueued;

    public override void OnEnter()
    {
        comboIndex = 0;

        Debug.Log("Enter Basic Attack State");

        StartAttack();
    }

    public override void OnUpdate()
    {
        if (player.Input.hasDashed)
        {
            player.ChangeActionState(player.dash_AState);
            return;
        }

        var attackSteps = player.NormalCombo.attackSteps[comboIndex];

        elapsed += Time.deltaTime;

        //--> Steer toward the input until the hit lands (the lunge follows this rotation)
        if (elapsed < attackSteps.hitTime)
        {
            Vector2 inputDir = player.Input.moveInput.normalized;
            Vector3 moveDir = player.GetCameraRelativeDir(inputDir);

            if (moveDir.sqrMagnitude > 0.0001f)
            {
                player.RotatePlayerModelToward(moveDir, attackSteps.turnSpeed);
            }
        }

        if (elapsed >= attackSteps.hitTime && !hasHit)
        {
            player.DoHit(comboIndex);
            hasHit = true;
        }

        bool hasNextStep = comboIndex < player.NormalCombo.attackSteps.Length - 1;

        //--> Queue the next attack as soon as the player presses it during this step
        //    (A shoot input, aim + left click, is left buffered so it fires once the combo ends)
        if (hasNextStep && !nextQueued && player.Input.AttackBuffered && CheckMeleeInput(player.Input.bufferedAttackType))
        {
            player.Input.UseAttackBufer();
            nextQueued = true;
        }

        //--> Continue the combo once the window is open
        if (nextQueued && elapsed >= attackSteps.comboWindowStart && elapsed <= attackSteps.comboWindowEnd)
        {
            comboIndex++;
            StartAttack();
            return;
        }

        //--> The step ends after its duration AND after its combo window
        if (elapsed > Mathf.Max(attackSteps.duration, attackSteps.comboWindowEnd))
        {
            player.ChangeActionState(player.iddle_AState);
            return;
        }

        base.OnUpdate();
    }

    public override void OnExit()
    {
        player.StopAttackMove();
        player.isPerformingAct = false;
        player.blockVelocity = false;
        base.OnExit();
    }

    private void StartAttack()
    {
        var attackSteps = player.NormalCombo.attackSteps[comboIndex];

        elapsed = 0f;
        hasHit = false;
        nextQueued = false;

        if (player.Anim != null)
        {
            int attack = Animator.StringToHash($"{attackSteps.name}");

            if (player.Anim.HasState(0, attack))
            {
                player.Anim.SetTrigger("Punch");
            }
            else
            {
                Debug.Log("[PlayerAnimator] is missing attack_Animation State");
            }
        }
        player.isPerformingAct = true;
        player.blockVelocity = true;

        Vector3? lockTargetPos = null;

        if (player.LockOnTarget != null &&
            player.LockOnTarget.isTargeting &&
            player.LockOnTarget.CurrentTarget != null)
        {
            lockTargetPos = player.LockOnTarget.CurrentTarget.position;
        }

        player.StartAttackMove(attackSteps, lockTargetPos);

        Debug.Log($"Player attacked with {attackSteps.name}");
    }

    private bool CheckMeleeInput(AttackInputType type)
    {
        if (type == AttackInputType.Melee)
        {
            return true;
        }

        //--> Left click is melee unless a ranged character is aiming
        if (type == AttackInputType.Primary && !player.IsAiming)
        {
            return true;
        }

        return false;
    }
}
