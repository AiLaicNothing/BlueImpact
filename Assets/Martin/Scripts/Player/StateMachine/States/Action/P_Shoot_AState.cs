using UnityEngine;

public class P_Shoot_AState : PlayerState
{
    public P_Shoot_AState(PlayerControl player) : base(player) { }

    //--> Small recovery after the projectile is fired before going back to idle
    const float recoveryTime = 0.1f;

    float timer;
    bool hasShoot;

    //--> Time.time when the next shot is allowed (timeBtwShot). Kept between entries,
    //    so leaving to idle and clicking again can't skip the fire rate.
    float nextShotTime;

    public bool IsReady => Time.time >= nextShotTime;

    public override void OnEnter()
    {
        if (!StartShot())
        {
            player.ChangeActionState(player.iddle_AState);
        }
    }

    public override void OnUpdate()
    {
        //--> Dash cancels the shot
        if (player.Input.hasDashed && player.canDash)
        {
            player.ChangeActionState(player.dash_AState);
            return;
        }

        //--> Releasing aim before the projectile is out cancels the shot (nothing is consumed)
        if (!hasShoot && !player.IsAiming)
        {
            player.ChangeActionState(player.iddle_AState);
            return;
        }

        timer += Time.deltaTime;

        if (!hasShoot && timer >= player.ShootData.shootTime)
        {
            hasShoot = true;
            if (!Shoot())
            {
                player.ChangeActionState(player.iddle_AState);
                return;
            }
        }

        if (hasShoot)
        {
            //--> Chain the next shot (still aiming, grounded and fire rate ready)
            if (player.Input.AttackBuffered &&
                player.Input.bufferedAttackType == AttackInputType.Primary &&
                player.IsAiming && player.IsGrounded() && IsReady)
            {
                player.Input.UseAttackBufer();
                if (!StartShot())
                {
                    player.ChangeActionState(player.iddle_AState);
                }
                return;
            }

            if (timer >= player.ShootData.shootTime + recoveryTime)
            {
                player.ChangeActionState(player.iddle_AState);
                return;
            }
        }

        base.OnUpdate();
    }

    private bool StartShot()
    {
        timer = 0f;
        hasShoot = false;

        if (player.ShootData == null) return false;

        // Only CHECK here, don't consume yet
        if (!player._Stats.CanConsume(player.ShootData.statsType, player.ShootData.cost))
        {
            Debug.Log($"No hay {player.ShootData.statsType} para {player.ShootData.name} [Shoot]");
            return false;
        }

        Debug.Log("Shoot State");
        player.Anim.SetTrigger("Shoot");
        return true;
    }

    private bool Shoot()
    {
        // Re-check in case the resource was spent during the wind-up
        if (!player._Stats.CanConsume(player.ShootData.statsType, player.ShootData.cost))
            return false;

        player._Stats.ConsumeStat(player.ShootData.statsType, player.ShootData.cost);

        nextShotTime = Time.time + player.ShootData.timeBtwShot;

        //--> Target is taken at the moment of firing so it matches the crosshair
        Vector3 targetPoint;
        if (player.LockOnTarget != null && player.LockOnTarget.isTargeting && player.LockOnTarget.CurrentTarget != null)
            targetPoint = player.LockOnTarget.CurrentTarget.position;
        else
            targetPoint = player.GetViewPoint();

        player.Shoot(targetPoint);
        return true;
    }
}