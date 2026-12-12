using System;
using System.Collections;
using Unity.VisualScripting.Antlr3.Runtime.Misc;
using UnityEngine;
using UnityEngine.AI;

public class EnemyBoss : EnemyBase
{
    // Bosses push the player away when they recover from a stagger (staggerBreakout = Auto).
    protected sealed override bool IsBoss => true;

    // ================================================================
    // INSPECTOR
    // ================================================================

    [Header("Boss Info")]
    [Tooltip("Name shown in the boss HUD. Empty = GameObject name.")]
    [SerializeField] private string bossDisplayName = "";

    [Tooltip("While true the boss does not start attacks (intro, phase change, cutscenes).")]
    public bool inCinematic;

    [Header("Patrol (optional)")]
    [SerializeField] protected Transform safeZone;
    [SerializeField] protected Transform[] patrolZones;
    [SerializeField] protected bool hasPatrol;
    protected Transform spawnPos;

    [Header("NavMeshAgent (optional)")]
    [Tooltip("Only used if the boss has a NavMeshAgent. Radius used to put the agent back on the NavMesh after a reaction.")]
    [Min(0.1f)][SerializeField] protected float navMeshReconnectRadius = 1.2f;

    // ================================================================
    // RUNTIME
    // ================================================================

    /// <summary>Null when the boss has no NavMeshAgent (it then moves on its own).</summary>
    protected NavMeshAgent agent;

    private bool agentDisabledByReaction;
    private bool hadDestination;
    private bool agentWasStopped;
    private Vector3 previousDestination;

    protected Transform HomePoint => safeZone != null ? safeZone : spawnPos;

    // ================================================================
    // HUD INFO (read by BossHealthHUD)
    // ================================================================

    public string DisplayName => string.IsNullOrEmpty(bossDisplayName) ? name : bossDisplayName;
    public float MaxHp => stats != null ? stats.maxHp : 1f;
    public bool HasStagger => stats != null && stats.hasStagger;
    public float StaggerBuild => currentStaggerBuild;
    public float StaggerThreshold => stats != null ? stats.staggerThreshold : 1f;

    /// <summary>True while stagger can't build up (during the stagger and its cooldown).</summary>
    public virtual bool IsStaggerImmune => IsStaggered || isInStaggerCooldown;

    // Cast bar. Default: this boss has no breakable casts, so the HUD hides the bar.
    public virtual bool CastBreakEnabled => false;
    public virtual bool IsCasting => false;
    public virtual string CurrentAttackName => "";
    /// <summary>0..1: how close the attack is to going off.</summary>
    public virtual float CastTimeProgress => 0f;
    /// <summary>0..1: how close the player is to breaking the cast.</summary>
    public virtual float CastBreakProgress => 0f;
    public virtual bool IsCastBroken => false;

    // ================================================================
    // CINEMATIC / EVENT API (used by BossEvent and BossAmbushEvent)
    // ================================================================

    /// <summary>
    /// Raised when the boss wants to change phase. The event that spawned it plays the
    /// camera and then calls PlayPhaseTransition(). If nobody listens, the boss
    /// plays the transition by itself (see TryRaisePhaseTransitionStarted).
    /// </summary>
    public event Action OnPhaseTransitionStarted;

    /// <summary>Pauses / resumes the boss AI during cutscenes.</summary>
    public virtual void SetCinematic(bool value)
    {
        inCinematic = value;
    }

    /// <summary>
    /// Scene references a prefab can't store. Called right after instantiating the boss.
    /// Default: ignored. Override to keep the ones the boss needs.
    /// </summary>
    public virtual void SetArena(Transform center, Transform[] points, EnemySpawner spawner, WaveManager waves = null) { }

    /// <summary>Called by spawners / events right after instantiating the boss.</summary>
    public void OnSpawn(Transform[] PatrolPoints, Transform safePoint, bool hasPatrol, Transform spawnPos)
    {
        patrolZones = PatrolPoints;
        safeZone = safePoint;
        this.hasPatrol = hasPatrol;
        this.spawnPos = spawnPos;
    }

    /// <summary>Turns the boss to face the player instantly (intro, cutscenes).</summary>
    public virtual void FacePlayerInstant()
    {
        if (!HasValidPlayer()) return;

        Vector3 dir = player.transform.position - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) return;

        transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
    }

    /// <summary>The boss touched the ground during its entrance.</summary>
    public virtual void PlayLandingSound() { }

    /// <summary>Entrance animation (scream, pose...). Default: nothing.</summary>
    public virtual IEnumerator PlayIntro()
    {
        yield break;
    }

    /// <summary>Phase change animation (model swap, VFX...). Default: nothing.</summary>
    public virtual IEnumerator PlayPhaseTransition()
    {
        yield break;
    }

    /// <summary>
    /// Call it when the boss starts a phase change. Returns false if no event is
    /// listening; then the boss should play PlayPhaseTransition() by itself.
    /// </summary>
    protected bool TryRaisePhaseTransitionStarted()
    {
        if (OnPhaseTransitionStarted == null) return false;

        OnPhaseTransitionStarted.Invoke();
        return true;
    }

    // ================================================================
    // OPTIONAL NAVMESHAGENT MOVEMENT
    // ================================================================

    protected override void Awake()
    {
        base.Awake();

        agent = GetComponentInParent<NavMeshAgent>();

        if (agent != null)
        {
            // Keep only one movement authority: the dynamic Rigidbody.
            agent.updatePosition = false;
            agent.updateRotation = false;

            if (rb != null && agent.transform != rb.transform)
                Debug.LogWarning($"[EnemyBoss] {name}: Rigidbody and NavMeshAgent should be on the same root object for this movement setup.", this);
        }
    }

    protected override Vector3 GetDesiredVelocity()
    {
        if (agent == null || !agent.enabled || !agent.isOnNavMesh || agent.isStopped) return Vector3.zero;

        Vector3 desired = agent.desiredVelocity;
        desired.y = 0f;
        return Vector3.ClampMagnitude(desired, agent.speed);
    }

    protected override float MovementTurnSpeed => agent != null ? agent.angularSpeed : 0f;

    protected override void UpdateNavigation()
    {
        if (agent == null) return;

        // Sync the NavMesh simulation to physics, never the reverse.
        if (agent.enabled && agent.isOnNavMesh && rb != null) agent.nextPosition = rb.position;

        if (isGrounded || !isGroundEnemy) ResumeNavigationIfNeeded();
    }

    protected override void PauseNavigation()
    {
        if (agent == null || !agent.enabled) return;

        if (agent.isOnNavMesh)
        {
            hadDestination = agent.hasPath;
            if (hadDestination) previousDestination = agent.destination;
            agentWasStopped = agent.isStopped;
        }
        else
        {
            hadDestination = false;
            agentWasStopped = false;
        }

        agent.enabled = false;
        agentDisabledByReaction = true;
    }

    protected override void ResumeNavigationIfNeeded()
    {
        if (agent == null || !agentDisabledByReaction) return;
        if (isDead || isInReaction || isStunned || isStaggered || isAirHung ||
            (isGroundEnemy && !isGrounded))
            return;

        if (!NavMesh.SamplePosition(rb.position, out NavMeshHit hit,
                navMeshReconnectRadius, agent.areaMask))
            return;

        agent.enabled = true;
        agent.updatePosition = false;
        agent.updateRotation = false;
        agent.Warp(hit.position);
        agentDisabledByReaction = false;

        if (hadDestination && agent.isOnNavMesh) agent.SetDestination(previousDestination);

        agent.isStopped = agentWasStopped;
        hadDestination = false;
    }
}

