using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Analytics.IAnalytic;

public class BloodMoon : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private float forwardSpeed = 15f;

    [Header("Targeting")]
    [SerializeField] private float maxRange = 25f;
    [SerializeField] private float spawnHeight = 20f;
    [SerializeField] private float firstSpeed = 15f;
    [SerializeField] private float fallSpeed = 35f;

    private Rigidbody rb;

    [Header("Ground Check")]
    [SerializeField] private float groundCheckDistance = 1f;
    [SerializeField] private LayerMask groundLayer;

    [Header("After Impact")]
    [SerializeField] private float duration = 5f;
    [SerializeField] private float tickRate = 0.5f;
    [SerializeField] private float radius = 5f;
    [SerializeField] private GameObject vfx;
    [SerializeField] private Vector3 vfxOffset;
    [SerializeField] private ParticleSystem starsVfx;
    [SerializeField] private TrailRenderer trailVfx;
    [SerializeField] private Vector3 landOffset;

    [SerializeField] private LayerMask enemyLayer;

    [Header("Impact Feedback")]
    [SerializeField] private float impactShake = 0.9f;
    [SerializeField] private float impactShakeDuration = 0.8f;
    [Tooltip("Vibración del mando: grave, aguda, duración.")]
    [SerializeField] private Vector3 impactRumble = new(0.7f, 1f, 0.35f);

    private HitData hitData;
    private PlayerControl player;
    private bool hasLanded;
    private float timer;
    [Header("Shader")]
    Material moonMat;
    [SerializeField] Renderer moonRenderer;
    [SerializeField] Vector3 circlePosition;
    [SerializeField] float timerSpeed;
    [SerializeField] float maxTimerSpeed;
    bool speedChange;
    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        moonMat = moonRenderer.GetComponent<Renderer>().material;
        starsVfx.Stop();
        trailVfx.enabled = false;
    }

    public void Initialize(PlayerControl player, HitData hitData, Vector3 targetPos, Vector3 circlePosition, float maxTimer)
    {
        this.hitData = hitData;
        this.player = player;
        this.circlePosition = circlePosition;
        moonMat.SetVector("_Sword_Pivot", this.circlePosition);
        maxTimerSpeed = maxTimer;
        Vector3 targetPoint = targetPos;
        Vector3 dir = targetPoint - player.transform.position;
        float dist = dir.magnitude;

        if (dist > maxRange)
        {
            dir = dir.normalized * maxRange;
            targetPoint = player.transform.position + dir;
        }

        if (!Physics.Raycast(targetPoint + Vector3.up * 5f, Vector3.down, out RaycastHit groundHit, 20f, groundLayer))
        {
            targetPoint = player.transform.position + player.Model.forward * maxRange;
        }
        else
        {
            targetPoint = groundHit.point;
        }

        //transform.position = targetPoint + Vector3.up * spawnHeight;

        rb.linearVelocity = Vector3.down * firstSpeed;
    }
    private void FixedUpdate()
    {
        if (hasLanded) return;
        ChangeSpped();
        RotateToVelocity();
        CheckGround();
    }
    void ChangeSpped()
    {
        timerSpeed += Time.fixedDeltaTime;
        if (timerSpeed >= maxTimerSpeed && !speedChange)
        {
            rb.linearVelocity = Vector3.down * fallSpeed;

            starsVfx.Play();
            trailVfx.enabled = true;
            speedChange = true;
        }

    }
    private void RotateToVelocity()
    {
        if (rb.linearVelocity.sqrMagnitude > 0.01f)
        {
            transform.rotation = Quaternion.LookRotation(rb.linearVelocity);
        }
    }

    void CheckGround()
    {
        if (Physics.Raycast(transform.position, Vector3.down, out RaycastHit hit, groundCheckDistance, groundLayer))
        {
            transform.position = hit.point + landOffset;
            Land();
        }
    }

    void Land()
    {
        hasLanded = true;
        CombatFeedback.Shake(impactShake, impactShakeDuration);
        CombatFeedback.Rumble(impactRumble.x, impactRumble.y, impactRumble.z);
        DealDamage();
        // stop movement
        rb.linearVelocity = Vector3.zero;
        rb.useGravity = false;
        starsVfx.Stop();
        StartCoroutine(DamageWaves());
    }

    private IEnumerator DamageWaves()
    {
        timer = 0f;

        var vfxPrefab = Instantiate(vfx, transform.position + vfxOffset, Quaternion.identity);

        Destroy(vfxPrefab, duration);
        while (timer < duration)
        {

            yield return new WaitForSeconds(tickRate);
            DealDamage();

            radius += 1;
            timer += tickRate;
        }

        Destroy(gameObject);
    }

    private void DealDamage()
    {
        Collider[] hits = Physics.OverlapSphere(transform.position, radius, enemyLayer);

        foreach (var hit in hits)
        {
            IDamageable dmg = hit.GetComponent<IDamageable>();

            if (dmg != null && hitData != null)
            {
                Vector3 dir = (hit.transform.position - transform.position).normalized;

                DamageInfo info = new DamageInfo
                {
                    damage = (CharacterStatsManager.Instance.GetCurrentStat(StatsType.Physical_Damage) * hitData.physicalScale) + (CharacterStatsManager.Instance.GetCurrentStat(StatsType.Magical_Damage) * hitData.magicalScale),
                    hitDirection = dir,
                    throwType = hitData.throwType,
                    stunDuration = hitData.stunDuration,
                    keepInAir = hitData.keepInAir,
                    airHangDuration = hitData.airHangDuration,
                    airLiftForce = hitData.airLiftForce,
                    pushForce = hitData.pushForce,
                    knockDownForce = hitData.knockDownForce,
                    knockDownForwardScale = hitData.knockDownForwardScale,
                    staggerBuild = hitData.staggerCharge
                };

                dmg.TakeDamage(info);
            }
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position + vfxOffset, radius);
    }
}
