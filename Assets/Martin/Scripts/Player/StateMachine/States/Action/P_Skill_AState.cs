using UnityEngine;

public class P_Skill_AState : PlayerState
{
    public P_Skill_AState(PlayerControl player) : base(player) { }
    Skill currentSkill;
    int skillIndex;

    float timer;
    bool isCasting;
    Vector3 saveTargetPoint;

    public override void OnEnter()
    {
        isCasting = false;
        timer = 0f;

        //--> Check that skill is not null
        if (currentSkill == null)
        {
            player.ChangeActionState(player.iddle_AState);
            return;
        }

        //--> Long casting skills (ex: Final Sword) force the player back into this state
        //    while their prefab is alive. That re-entry must NOT cast or consume again.
        if (currentSkill.longCasting && !player.IsSkillReady(skillIndex))
        {
            ApplyMovementRules();
            return;
        }

        //--> Skills require the player to be grounded
        if (!player.IsGrounded())
        {
            player.ChangeActionState(player.iddle_AState);
            return;
        }

        //--> Check that the skill is not in cooldown
        if (!player.IsSkillReady(skillIndex))
        {
            player.ChangeActionState(player.iddle_AState);
            return;
        }

        //--> Check if the player has enough resources to cast
        if (!player._Stats.CanConsume(currentSkill.statsType, currentSkill.cost))
        {
            Debug.Log($"No hay {currentSkill.statsType} para {currentSkill.name} [Skill]");
            player.ChangeActionState(player.iddle_AState);
            return;
        }

        //--> COMMIT: pay the cost AND start the cooldown at the same moment.
        //    Before, the cost was paid here but the cooldown only started after castTime,
        //    so during the whole cast the skill still counted as "ready" and could be
        //    cast (and paid) again: cancelling with dash, or re-entering the state,
        //    drained the resource with no cooldown.
        player._Stats.ConsumeStat(currentSkill.statsType, currentSkill.cost);
        player.TriggerCooldown(skillIndex);

        player.isPerformingAct = true;

        isCasting = true;
        timer = currentSkill.castTime;

        ApplyMovementRules();

        saveTargetPoint = player.GetViewPoint();

        //--> call animator and play the animation name of casting
        if (player.Anim != null)
        {
            int skill = Animator.StringToHash($"{currentSkill.castAnimation}");

            if (player.Anim.HasState(0, skill))
            {
                player.Anim.CrossFade(skill, 0.2f, 0);
            }
            else
            {
                Debug.Log("[PlayerAnimator] is missing castAnimation State");
            }
        }
    }

    public override void OnUpdate()
    {
        if (currentSkill == null)
        {
            player.ChangeActionState(player.iddle_AState);
            return;
        }

        //--> If casting
        if (isCasting)
        {
            //--> If player dash interrupt and cancel the skill casting
            //    (cost and cooldown are already spent, so this can't be abused)
            if (player.Input.hasDashed)
            {
                player.ChangeActionState(player.dash_AState);
                return;
            }
        }

        ApplyMovementRules();

        timer -= Time.deltaTime;

        if (timer <= 0)
        {
            if (isCasting)
            {
                isCasting = false;

                //--> Release the "stand still" lock BEFORE executing: skills that move the
                //    player (Solar Descent launch, Bash Shield dash...) set the velocity here,
                //    and blockVelocity would zero it on the next physics step.
                player.blockVelocity = false;

                // Execute skill logic
                player.UseSkill(skillIndex, saveTargetPoint);

                // Restart the cooldown from the execution moment (keeps the old cooldown timing)
                player.TriggerCooldown(skillIndex);

                // Short action duration after the skill is executed
                timer = currentSkill.actionTime;
            }
            else if (!player.skillHoldsControl)
            {
                //--> Stay in the state while the skill still controls the player
                player.ChangeActionState(player.iddle_AState);
                return;
            }
        }

        base.OnUpdate();
    }

    public override void OnExit()
    {
        isCasting = false;
        player.isPerformingAct = false;
        player.blockVelocity = false;
        player.canMoveWhileActing = false;
        player.skillHoldsControl = false;
        base.OnExit();
    }

    public void SetSkill(Skill desiredSkill, int index)
    {
        currentSkill = desiredSkill;
        skillIndex = index;
    }

    //--> canMoveWhileCasting = true  -> normal movement keeps running during the whole state
    //    canMoveWhileCasting = false -> the player stays still while casting. After the skill
    //                                   executes the skill itself controls the velocity
    //                                   (dashes, jumps, etc. still work).
    private void ApplyMovementRules()
    {
        if (currentSkill != null && currentSkill.canMoveWhileCasting)
        {
            player.canMoveWhileActing = true;
            player.blockVelocity = false;
        }
        else
        {
            player.canMoveWhileActing = false;
            if (isCasting) player.blockVelocity = true;
        }
    }
}