using System.Collections;
using UnityEngine;
using UnityEngine.AI;

public class Miniboss_LavaGolem : EnemyBase
{
    protected override bool IsBoss => true;

    [Header("Targeting")]
    [SerializeField] private float detectionRange = 30f;
    [SerializeField] private float maxChaseDistance = 45f;
    [SerializeField] private float detectionDelay = 0.25f;
    [SerializeField] private LayerMask obstacleLayer;
    [SerializeField] private float targetRayHeight = 1.2f;
    [SerializeField] private float playerSearchInterval = 0.5f;

    [Header("Movement")]
    [SerializeField] private float chaseSpeed = 5f;
    [SerializeField] private float stopDistance = 0.5f;
    [SerializeField] private float turnSpeed = 10f;

    [Header("Flujo Cinético - Melee")]
    [SerializeField] private float flujoCineticoRange = 4f;
    [SerializeField] private Vector3 flujoHitBoxSize = new Vector3(3f, 3f, 3f);
    [SerializeField] private Vector3 flujoHitBoxPos = new Vector3(0f, 1f, 2.5f);
    [SerializeField] private int flujoMeleeDamage = 18;
    [SerializeField] private float flujoImpactRadius = 2.5f; // brazos tumbados contra el suelo: radio alrededor de los pies
    [SerializeField] private GameObject flujoVfx;
    [SerializeField] private float vfxLifetime = 3f;

    [Header("Flujo - Tackle (dash)")]
    [SerializeField] private float tackleSpeed = 12f;
    [SerializeField] private float tackleStopDistance = 1.0f;
    [Tooltip("Aviso en el suelo antes de embestir. Después la dirección queda FIJA (se puede esquivar).")]
    [SerializeField] private float tackleWindup = 0.45f;
    [SerializeField] private float tackleDistance = 9f;
    [SerializeField] private float tackleHitRadius = 1.6f;
    [SerializeField] private int tackleDamage = 12;
    [SerializeField] private float tackleKnockback = 10f;
    [Tooltip("Si la embestida falla, queda aturdido este tiempo (ventana para castigarlo).")]
    [SerializeField] private float tackleMissRecovery = 1.2f;
    [Tooltip("Distancia ideal para embestir desde lejos.")]
    [SerializeField] private Vector2 tackleRange = new Vector2(4f, 10f);

    [Header("Cuerpo pesado")]
    [Tooltip("El jugador no puede empujarlo al chocar con él (los golpes siguen haciendo daño y stagger).")]
    [SerializeField] private bool heavyBody = true;

    [Header("Tacleada: marca + rebote")]
    [Tooltip("Probabilidad de elegir la tacleada cuando el jugador está a su alcance.")]
    [SerializeField, Range(0f, 1f)] private float tackleChance = 0.55f;
    [Tooltip("Tiempo que 'marca' al jugador (círculo que lo sigue) antes de fijar la dirección.")]
    [SerializeField] private float markTime = 0.9f;
    [SerializeField] private float markRadius = 1.1f;
    [SerializeField] private Color markColor = new Color(1f, 0.15f, 0.05f, 0.95f);
    [Tooltip("Salto hacia atrás tras golpear.")]
    [SerializeField] private float backstepDistance = 5f;
    [SerializeField] private float backstepTime = 0.3f;
    [Tooltip("Carga de la bola de fuego cuando la encadena tras la tacleada (más rápida).")]
    [SerializeField] private float followUpChargeTime = 0.6f;

    [Header("Anillo ígneo (si el jugador se pega)")]
    [SerializeField] private float ringTriggerDistance = 3.5f;
    [SerializeField] private int ringGeysers = 6;
    [SerializeField] private float ringRadius = 3f;
    [SerializeField] private float ringGeyserRadius = 1.6f;

    [Header("Erupción (lava bajo el jugador)")]
    [SerializeField] private bool eruptionEnabled = true;
    [SerializeField] private float eruptionRange = 14f;
    [SerializeField, Range(0f, 1f)] private float eruptionChance = 0.35f;
    [SerializeField] private int eruptionCount = 3;
    [SerializeField] private float eruptionRadius = 2.2f;
    [Tooltip("Tiempo de aviso de cada erupción antes de quemar.")]
    [SerializeField] private float eruptionDelay = 1.1f;
    [SerializeField] private float eruptionInterval = 0.4f;
    [SerializeField] private int eruptionDamage = 20;
    [SerializeField] private float eruptionLift = 7f;
    [SerializeField] private float eruptionCooldown = 1.5f;
    [Tooltip("PREFAB opcional del géiser de lava (si está vacío usa flujoVfx).")]
    [SerializeField] private GameObject eruptionVfx;

    [Header("Furia (segunda mitad del combate)")]
    [SerializeField] private bool enrageEnabled = true;
    [SerializeField, Range(0f, 1f)] private float enrageThreshold = 0.5f;
    [SerializeField] private float enrageSpeedMultiplier = 1.3f;
    [SerializeField] private float enrageCooldownMultiplier = 0.65f;
    [SerializeField] private int enrageExtraFireballs = 2;
    [SerializeField] private int enrageExtraEruptions = 2;
    [SerializeField] private Color enrageFlashColor = new Color(1f, 0.45f, 0.1f, 1f);

    [Header("Telegrafía")]
    [SerializeField] private Color telegraphColor = new Color(1f, 0.35f, 0.05f, 0.9f);

    [Header("Duraciones de animación (frames @ fps)")]
    [SerializeField] private int animFps = 24;
    [SerializeField] private int tackleFrames = 30;
    [SerializeField] private int punchFrames = 22;
    [SerializeField] private int fireBallFrames = 30;

    private float TackleDuration => tackleFrames / (float)animFps;
    private float PunchDuration => punchFrames / (float)animFps;
    private float FireBallDuration => fireBallFrames / (float)animFps;

    [Header("Ritmo de combate")]
    [SerializeField] private float flujoCooldown = 0.8f;
    [SerializeField] private float llamaradaCooldown = 1.5f;
    [SerializeField] private float cooldownVariance = 0.3f;
    [SerializeField] private float closeTurnSpeed = 18f;
    [SerializeField] private float meleeChanceWhenClose = 0.85f;

    [Header("Llamarada Densa - Projectile")]
    [SerializeField] private float llamaradaRange = 12f;      // solo dispara dentro de este rango; si está más lejos, se acerca
    [SerializeField] private float llamaradaChargeTime = 2.5f;
    [SerializeField] private GameObject fireballPrefab;
    [SerializeField] private Transform firePoint;
    [SerializeField] private int llamaradaDamage = 50;
    [SerializeField] private GameObject chargeVfx;
    [SerializeField] private GameObject castVfx;
    [Tooltip("Bolas por disparo (en abanico). En furia se suman enrageExtraFireballs.")]
    [SerializeField] private int fireballCount = 1;
    [SerializeField] private float fireballSpread = 14f;
    [Tooltip("Apunta a donde va a estar el jugador, no a donde está.")]
    [SerializeField] private bool leadTarget = true;

    [Header("Patrol")]
    [SerializeField] private float patrolStopDistance = 0.5f;

    [Header("Animation")]
    [SerializeField] private Animator golemAnim;
    [SerializeField] private float moveAnimThreshold = 0.1f;
    private static readonly int IsMovingHash = Animator.StringToHash("IsMoving");
    private static readonly int TackleHash = Animator.StringToHash("Tackle");
    private static readonly int PunchHash = Animator.StringToHash("Punch");
    private static readonly int FireBallHash = Animator.StringToHash("FireBall");
    private bool animIsMoving;

    [Header("Debug")]
    [SerializeField] private GameObject hitBoxPrefab;
    [SerializeField] private bool verboseLogs = false;

    private bool hasDetectedPlayer;
    private bool isFollowingPlayer;
    private bool returningHome;
    private bool isPerformingAction;
    private float detectionTimer;
    private float nextPlayerSearchTime;

    private int patrolIndex;
    private int patrolDir = 1;
    private float actionCooldown;

    private float baseAcceleration = 8f;
    private bool enraged;
    private float baseChaseSpeed;
    private Coroutine actionRoutine;
    private GameObject activeChargeVfx;
    private readonly Collider[] overlapBuffer = new Collider[16];

    protected override void Awake()
    {
        base.Awake();

        if (golemAnim == null)
            golemAnim = GetComponentInChildren<Animator>();

        if (agent != null)
        {
            agent.updateRotation = false;
            agent.speed = chaseSpeed;
            agent.stoppingDistance = stopDistance;
            baseAcceleration = agent.acceleration;
        }

        baseChaseSpeed = chaseSpeed;

        // Un golem de lava no se deja empujar por el jugador ni por golpes normales.
        if (heavyBody) immuneToMovement = true;

    }

    protected override void Update()
    {
        base.Update();

        if (isDead || isStunned || IsStaggered)
        {
            CancelAction();
            return;
        }

        if (agent == null || !agent.enabled) return;

        UpdateTarget();
        HandleDetection();
        UpdateAnimation();
        CheckEnrage();

        if (isPerformingAction) return;

        HandleActions();
        HandleMovement();
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        SetPlayerCollision(true);
        isPerformingAction = false;
        actionRoutine = null;
        ClearChargeVfx();
    }

    // ---------- Utilidades ----------

    private void Log(string message)
    {
        if (verboseLogs) Debug.Log("[LavaGolem] " + message);
    }

    private void SetTrigger(int hash)
    {
        if (golemAnim != null) golemAnim.SetTrigger(hash);
    }

    private void StopAgent()
    {
        if (agent == null || !agent.enabled) return;
        agent.isStopped = true;
        agent.ResetPath();
    }

    private void ResetAgentDefaults()
    {
        if (agent == null || !agent.enabled) return;
        agent.speed = chaseSpeed;
        agent.acceleration = baseAcceleration;
        agent.stoppingDistance = stopDistance;

        StopAgent();
    }

    private void ClearChargeVfx()
    {
        if (activeChargeVfx != null) Destroy(activeChargeVfx);
        activeChargeVfx = null;
    }

    // ---------- Control de acciones ----------

    private void StartAction(IEnumerator routine)
    {
        isPerformingAction = true;
        actionRoutine = StartCoroutine(routine);
    }

    private void FinishAction(float cooldown)
    {
        isPerformingAction = false;
        actionRoutine = null;
        actionCooldown = cooldown;
    }

    // Se llama si el golem muere o es aturdido a mitad de un ataque.
    private void CancelAction()
    {
        if (!isPerformingAction && actionRoutine == null) return;

        if (actionRoutine != null) StopCoroutine(actionRoutine);
        ClearChargeVfx();
        ResetAgentDefaults();
        SetPlayerCollision(true);
        SetVulnerableVisual(false);

        isPerformingAction = false;
        actionRoutine = null;
        actionCooldown = Mathf.Max(actionCooldown, 0.5f);
    }

    // ---------- Objetivo y detección ----------

    private void UpdateAnimation()
    {
        if (golemAnim == null || agent == null) return;

        bool moving = agent.enabled && !agent.isStopped &&
                      agent.velocity.sqrMagnitude > moveAnimThreshold * moveAnimThreshold;

        if (moving == animIsMoving) return;

        animIsMoving = moving;
        golemAnim.SetBool(IsMovingHash, moving);
    }

    private void UpdateTarget()
    {
        if (HasValidPlayer()) return;
        if (Time.time < nextPlayerSearchTime) return;

        nextPlayerSearchTime = Time.time + playerSearchInterval;
        player = FindFirstObjectByType<PlayerControl>();
    }

    private bool HasLineOfSight()
    {
        if (!HasValidPlayer()) return false;

        Vector3 origin = transform.position + Vector3.up * targetRayHeight;
        Vector3 targetPos = player.transform.position + Vector3.up * targetRayHeight;

        Vector3 dir = (targetPos - origin).normalized;
        float rayDistance = Vector3.Distance(origin, targetPos);

        if (Physics.Raycast(origin, dir, out RaycastHit hit, rayDistance, obstacleLayer))
        {
            if (hit.transform != player.transform && hit.transform.root != player.transform.root)
                return false;
        }

        return true;
    }

    private void HandleDetection()
    {
        Transform home = safeZone != null ? safeZone : spawnPos;
        if (home == null) return;

        if (!HasValidPlayer())
        {
            hasDetectedPlayer = false;
            isFollowingPlayer = false;
            detectionTimer = 0f;
            return;
        }

        float playerDistHome = Vector3.Distance(player.transform.position, home.position);
        float distPlayer = DistanceToPlayer();

        if (!hasDetectedPlayer)
        {
            if (distPlayer <= detectionRange && HasLineOfSight())
            {
                detectionTimer += Time.deltaTime;

                if (detectionTimer >= detectionDelay)
                {
                    hasDetectedPlayer = true;
                    isFollowingPlayer = true;
                    returningHome = false;
                    Log($"Jugador detectado a {distPlayer:F2}m");
                }
            }
            else
            {
                detectionTimer = 0f;
            }
        }
        else if (playerDistHome > maxChaseDistance)
        {
            hasDetectedPlayer = false;
            isFollowingPlayer = false;
            returningHome = true;
            detectionTimer = 0f;
            Log("Jugador perdido - retornando a spawn");
        }
    }

    // ---------- Movimiento ----------

    private void HandleMovement()
    {
        if (isFollowingPlayer && HasValidPlayer())
        {
            agent.isStopped = false;
            agent.SetDestination(player.transform.position);

            if (DistanceToPlayer() <= flujoCineticoRange)
                FacePlayerSmooth();
            else
                RotateToVelocity();
        }
        else if (returningHome && spawnPos != null)
        {
            agent.isStopped = false;
            agent.SetDestination(spawnPos.position);
            RotateToVelocity();

            if (!agent.pathPending && agent.remainingDistance <= patrolStopDistance)
            {
                returningHome = false;
                agent.ResetPath();
            }
        }
        else if (hasPatrol && patrolZones != null && patrolZones.Length > 0)
        {
            agent.isStopped = false;
            HandlePatrol();
            RotateToVelocity();
        }
        else
        {
            returningHome = false;
            agent.ResetPath();
        }
    }

    private void HandlePatrol()
    {
        if (patrolZones == null || patrolZones.Length == 0) return;

        if (patrolZones.Length == 1)
        {
            agent.SetDestination(patrolZones[0].position);
            return;
        }

        Transform posDesired = patrolZones[patrolIndex];
        agent.SetDestination(posDesired.position);

        float dist = Vector3.Distance(transform.position, posDesired.position);
        if (dist > patrolStopDistance) return;

        patrolIndex += patrolDir;

        if (patrolIndex >= patrolZones.Length)
        {
            patrolIndex = patrolZones.Length - 2;
            patrolDir = -1;
        }
        else if (patrolIndex < 0)
        {
            patrolIndex = 1;
            patrolDir = 1;
        }
    }

    // ---------- Selección de ataque ----------
    //
    // Ritmo del combate:
    //   - Ataque principal: TACLEADA. Te "marca" (aviso que te sigue), fija la dirección
    //     y se lanza en línea recta. Si te golpea, salta hacia atrás y encadena un ataque al azar.
    //     Si falla, queda expuesto un momento.
    //   - Si te pegas a él: ANILLO ÍGNEO (golpea el suelo e invoca lava a su alrededor).
    //   - A distancia: Erupción bajo tus pies o Llamarada.

    private void HandleActions()
    {
        if (!hasDetectedPlayer || !HasValidPlayer()) return;

        actionCooldown -= Time.deltaTime;
        if (actionCooldown > 0f) return;

        float dist = DistanceToPlayer();

        // Pegado a él: le estorba, invoca lava alrededor (castiga quedarse encima).
        if (dist <= ringTriggerDistance)
        {
            Log("ATAQUE: Anillo ígneo");
            StartAction(Finish(LavaRingCore(), Cooldown(eruptionCooldown)));
            return;
        }

        float roll = Random.value;

        if (dist <= tackleRange.y && roll < tackleChance)
        {
            Log("ATAQUE: Tacleada");
            StartAction(PerformTackle());
        }
        else if (eruptionEnabled && dist <= eruptionRange && roll < tackleChance + (1f - tackleChance) * 0.5f)
        {
            Log("ATAQUE: Erupción");
            StartAction(Finish(EruptionCore(), Cooldown(eruptionCooldown)));
        }
        else
        {
            Log("ATAQUE: Llamarada Densa");
            StartAction(Finish(LlamaradaCore(enraged ? llamaradaChargeTime * enrageCooldownMultiplier : llamaradaChargeTime),
                               Cooldown(llamaradaCooldown)));
        }
    }

    // Ejecuta un ataque y cierra la acción con el cooldown indicado.
    private IEnumerator Finish(IEnumerator attack, float cooldown)
    {
        yield return attack;
        FinishAction(cooldown);
    }

    // ---------- Tacleada (ataque principal) ----------

    private IEnumerator PerformTackle()
    {
        StopAgent();

        if (DistanceToPlayer() > tackleRange.y)
        {
            Log("Demasiado lejos, acercándose...");
            yield return ApproachPlayer(tackleRange.y, 2f);
        }

        if (!HasValidPlayer())
        {
            FinishAction(0.5f);
            yield break;
        }

        // 1) MARCA: lo mira y le pone un círculo que lo sigue. El jugador sabe que va por él.
        GroundTelegraph.FollowCircle(player.transform, markRadius, markTime, markColor);

        float t = 0f;
        while (t < markTime)
        {
            if (HasValidPlayer()) FacePlayerSmooth();
            t += Time.deltaTime;
            yield return null;
        }

        if (!HasValidPlayer())
        {
            FinishAction(0.5f);
            yield break;
        }

        // 2) FIJA LA DIRECCIÓN: carril en el suelo y una pausa mínima para esquivar a un lado.
        FaceTargetInstant();
        float lane = Mathf.Min(tackleDistance, DistanceToPlayer() + 3f);
        GroundTelegraph.Rect(transform.position, transform.forward, lane, tackleHitRadius * 2f, tackleWindup, telegraphColor);
        yield return new WaitForSeconds(tackleWindup);

        // 3) TACLEADA en línea recta: el impacto es el daño.
        SetTrigger(TackleHash);
        bool hit = false;
        yield return TackleDash(lane, value => hit = value);

        if (!hit)
        {
            // Falló: se queda frenado y expuesto (momento para castigarlo).
            Log("Tacleada fallida: vulnerable");
            SetVulnerableVisual(true);
            yield return new WaitForSeconds(tackleMissRecovery);
            SetVulnerableVisual(false);
            FinishAction(Cooldown(flujoCooldown));
            yield break;
        }

        // 4) Rebote: salta rápido hacia atrás para tomar distancia...
        CombatFeedback.Shake(0.35f);
        yield return Backstep();

        // 5) ...y encadena otro ataque al azar.
        yield return RandomFollowUp();

        FinishAction(Cooldown(flujoCooldown));
    }

    private IEnumerator Backstep()
    {
        Vector3 back = -transform.forward;
        back.y = 0f;

        Vector3 target = transform.position + back.normalized * backstepDistance;
        if (NavMesh.SamplePosition(target, out NavMeshHit navHit, 2f, NavMesh.AllAreas))
            target = navHit.position;

        agent.isStopped = false;
        agent.speed = backstepDistance / Mathf.Max(0.05f, backstepTime);
        agent.acceleration = 200f;
        agent.stoppingDistance = 0.1f;
        agent.SetDestination(target);

        float t = 0f;
        while (t < backstepTime + 0.1f)
        {
            // Sigue mirando al jugador mientras retrocede
            if (HasValidPlayer()) FaceTargetInstant();
            KeepOnGround();

            t += Time.deltaTime;
            yield return null;

            if (!agent.pathPending && agent.hasPath && agent.remainingDistance <= 0.15f) break;
        }

        ResetAgentDefaults();
        StopBody();
    }

    private IEnumerator RandomFollowUp()
    {
        if (!HasValidPlayer()) yield break;

        // Bola de fuego rápida, erupción bajo sus pies o anillo de lava alrededor del golem.
        int pick = Random.Range(0, 3);
        switch (pick)
        {
            case 0:
                Log("Encadena: Llamarada rápida");
                yield return LlamaradaCore(followUpChargeTime);
                break;
            case 1:
                Log("Encadena: Erupción");
                yield return EruptionCore();
                break;
            default:
                Log("Encadena: Anillo ígneo");
                yield return LavaRingCore();
                break;
        }
    }

    private IEnumerator ApproachPlayer(float range, float timeout)
    {
        agent.isStopped = false;
        float elapsed = 0f;

        while (elapsed < timeout && HasValidPlayer() && DistanceToPlayer() > range)
        {
            agent.SetDestination(player.transform.position);
            RotateToVelocity();
            elapsed += Time.deltaTime;
            yield return null;
        }

        StopAgent();
    }

    private IEnumerator TackleDash(float distance, System.Action<bool> onResult)
    {
        // Destino fijo en línea recta (sobre la NavMesh)
        Vector3 target = transform.position + transform.forward * distance;
        if (NavMesh.SamplePosition(target, out NavMeshHit navHit, 2f, NavMesh.AllAreas))
            target = navHit.position;

        agent.isStopped = false;
        agent.speed = tackleSpeed * (enraged ? enrageSpeedMultiplier : 1f);
        agent.acceleration = 100f; // arranque casi instantáneo
        agent.stoppingDistance = tackleStopDistance;
        agent.SetDestination(target);

        bool hit = false;
        float t = 0f;
        float maxTime = Mathf.Max(TackleDuration, distance / Mathf.Max(1f, tackleSpeed) + 0.2f);

        // Durante la tacleada no choca físicamente con el jugador:
        // así no se le "sube encima" ni lo lanza por la física. El daño va por distancia.
        SetPlayerCollision(false);

        while (t < maxTime)
        {
            RotateToVelocity();
            KeepOnGround();

            // Impacto (una vez): daño, empuje y frena en seco.
            if (!hit && HasValidPlayer() && DistanceToPlayer() <= tackleHitRadius)
            {
                hit = true;
                Vector3 dir = player.transform.position - transform.position;
                dir.y = 0f;
                DamagePlayerAndPush(tackleDamage, dir.sqrMagnitude > 0.01f ? dir.normalized : transform.forward, tackleKnockback, 3f);
                break;
            }

            t += Time.deltaTime;
            yield return null;

            if (!agent.pathPending && agent.hasPath && agent.remainingDistance <= tackleStopDistance)
                break;
        }

        ResetAgentDefaults();
        StopBody();
        SetPlayerCollision(true);
        onResult?.Invoke(hit);
    }

    // El clip Punch ya no es un puñetazo cuerpo a cuerpo: ahora es "bajar la mano e invocar".
    // Su Animation Event ya no hace daño (lo hacen las erupciones con aviso). Se mantiene
    // el método para que el evento del clip no dé error.
    public void OnFlujoImpact()
    {
        CombatFeedback.Shake(0.2f);
    }

    // ---------- Llamarada Densa (proyectil) ----------

    private IEnumerator LlamaradaCore(float chargeTime)
    {
        StopAgent();
        FaceTargetInstant();

        // Si está lejos, se acerca primero: la bola solo sale dentro de llamaradaRange
        if (DistanceToPlayer() > llamaradaRange)
        {
            Log("Demasiado lejos para disparar, acercándose...");
            yield return ApproachPlayer(llamaradaRange, 3f);
        }

        if (!HasValidPlayer()) yield break;

        if (chargeVfx != null && firePoint != null)
            activeChargeVfx = Instantiate(chargeVfx, firePoint.position, Quaternion.identity, firePoint);

        // Carga
        float chargeTimer = 0f;
        while (chargeTimer < chargeTime)
        {
            if (HasValidPlayer()) FaceTargetInstant();

            chargeTimer += Time.deltaTime;
            yield return null;
        }

        ClearChargeVfx();
        SetTrigger(FireBallHash);

        if (castVfx != null && firePoint != null)
            Destroy(Instantiate(castVfx, firePoint.position, Quaternion.identity), vfxLifetime);

        if (!HasValidPlayer()) yield break;

        if (fireballPrefab == null || firePoint == null)
        {
            Debug.LogError("[LavaGolem] fireballPrefab o firePoint NO asignados en el Inspector");
            yield break;
        }

        Vector3 targetPos = player.transform.position + Vector3.up * 0.5f;

        // Apuntar adelantado: donde estará el jugador cuando llegue la bola
        if (leadTarget && fireballPrefab.TryGetComponent(out E_Projectile proto) && proto.Speed > 0.1f && player.Rb != null)
        {
            Vector3 vel = player.Rb.linearVelocity;
            vel.y = 0f;
            float travel = Vector3.Distance(firePoint.position, targetPos) / proto.Speed;
            targetPos += vel * travel;
        }

        Vector3 dir = (targetPos - firePoint.position).normalized;

        // Abanico: bola central + laterales (más en furia)
        int shots = Mathf.Max(1, fireballCount + (enraged ? enrageExtraFireballs : 0));
        for (int i = 0; i < shots; i++)
        {
            float angle = shots == 1 ? 0f : Mathf.Lerp(-fireballSpread, fireballSpread, i / (shots - 1f));
            Vector3 shotDir = Quaternion.AngleAxis(angle, Vector3.up) * dir;

            GameObject proj = Instantiate(fireballPrefab, firePoint.position, Quaternion.LookRotation(shotDir));

            if (proj.TryGetComponent(out E_Projectile projectile))
                projectile.InitProj(llamaradaDamage, shotDir);
            else
                Debug.LogError("[LavaGolem] El prefab de la fireball no tiene componente E_Projectile");
        }

        yield return new WaitForSeconds(FireBallDuration);
    }

    // ---------- Erupción (bajo el jugador) ----------

    private IEnumerator EruptionCore()
    {
        StopAgent();
        FaceTargetInstant();

        // Baja la mano al suelo e "invoca" la lava (clip Punch)
        SetTrigger(PunchHash);
        yield return new WaitForSeconds(0.3f);

        int count = Mathf.Max(1, eruptionCount + (enraged ? enrageExtraEruptions : 0));

        for (int i = 0; i < count; i++)
        {
            if (!HasValidPlayer()) break;

            // La primera justo debajo del jugador; las demás donde va y alrededor.
            Vector3 p = player.transform.position;
            if (i > 0)
            {
                Vector3 vel = player.Rb != null ? player.Rb.linearVelocity : Vector3.zero;
                vel.y = 0f;
                Vector2 rnd = Random.insideUnitCircle * eruptionRadius * 1.2f;
                p += vel * 0.5f + new Vector3(rnd.x, 0f, rnd.y);
            }

            if (NavMesh.SamplePosition(p, out NavMeshHit hit, 2f, NavMesh.AllAreas)) p = hit.position;

            StartCoroutine(EruptionAt(p, eruptionRadius));
            yield return new WaitForSeconds(eruptionInterval);
        }

        yield return new WaitForSeconds(Mathf.Max(0f, PunchDuration - 0.3f));
    }

    // ---------- Anillo ígneo (alrededor del golem) ----------

    private IEnumerator LavaRingCore()
    {
        StopAgent();
        FaceTargetInstant();

        SetTrigger(PunchHash);
        CombatFeedback.Shake(0.25f);
        yield return new WaitForSeconds(0.25f);

        // Un anillo de géiseres alrededor del golem (más en furia)
        int count = Mathf.Max(3, ringGeysers + (enraged ? enrageExtraEruptions : 0));
        float offset = Random.Range(0f, 360f);
        for (int i = 0; i < count; i++)
        {
            float a = (offset + i * 360f / count) * Mathf.Deg2Rad;
            Vector3 p = transform.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * ringRadius;
            if (NavMesh.SamplePosition(p, out NavMeshHit hit, 2f, NavMesh.AllAreas)) p = hit.position;
            StartCoroutine(EruptionAt(p, ringGeyserRadius));
        }

        yield return new WaitForSeconds(Mathf.Max(0f, PunchDuration - 0.25f));
    }

    private IEnumerator EruptionAt(Vector3 point, float radius)
    {
        GroundTelegraph.Circle(point, radius, eruptionDelay, telegraphColor);
        yield return new WaitForSeconds(eruptionDelay);

        if (isDead) yield break;

        GameObject vfx = eruptionVfx != null ? eruptionVfx : flujoVfx;
        if (vfx != null) Destroy(Instantiate(vfx, point, Quaternion.identity), vfxLifetime);

        if (!HasValidPlayer()) yield break;

        Vector3 d = player.transform.position - point;
        d.y = 0f;
        if (d.magnitude <= radius)
            DamagePlayerAndPush(eruptionDamage, d.sqrMagnitude > 0.01f ? d.normalized : transform.forward, 2f, eruptionLift);
    }

    // ---------- Física de la embestida ----------

    private Collider[] ownColliders;
    private bool collisionIgnored;

    private void SetPlayerCollision(bool enabled)
    {
        if (!HasValidPlayer()) return;
        if (collisionIgnored == !enabled) return;

        if (ownColliders == null) ownColliders = GetComponentsInChildren<Collider>(true);
        Collider[] playerColliders = player.GetComponentsInChildren<Collider>(true);

        foreach (Collider mine in ownColliders)
        {
            if (mine == null || mine.isTrigger) continue;
            foreach (Collider theirs in playerColliders)
                if (theirs != null && !theirs.isTrigger) Physics.IgnoreCollision(mine, theirs, !enabled);
        }

        collisionIgnored = !enabled;
    }

    // Nunca sube por la velocidad de la embestida (no trepa obstáculos ni al jugador).
    private void KeepOnGround()
    {
        if (rb == null || rb.isKinematic) return;

        Vector3 v = rb.linearVelocity;
        if (v.y > 0.1f) rb.linearVelocity = new Vector3(v.x, 0f, v.z);
    }

    private void StopBody()
    {
        if (rb == null || rb.isKinematic) return;

        Vector3 v = rb.linearVelocity;
        rb.linearVelocity = new Vector3(0f, Mathf.Min(0f, v.y), 0f);
    }

    // ---------- Furia ----------

    private void CheckEnrage()
    {
        if (!enrageEnabled || enraged || stats == null || stats.maxHp <= 0f) return;
        if (currentHp / stats.maxHp > enrageThreshold) return;

        enraged = true;
        chaseSpeed = baseChaseSpeed * enrageSpeedMultiplier;
        if (agent != null && agent.enabled && !isPerformingAction) agent.speed = chaseSpeed;

        HitFlash.Flash(gameObject, enrageFlashColor, 0.35f);
        CombatFeedback.Shake(0.5f);
        Log("¡FURIA!");
    }

    private float Cooldown(float baseCooldown)
    {
        float c = baseCooldown + Random.Range(0f, cooldownVariance);
        return enraged ? c * enrageCooldownMultiplier : c;
    }

    private void DamagePlayerAndPush(float damage, Vector3 dir, float push, float lift)
    {
        if (!HasValidPlayer()) return;

        IDamageable damageable = player.GetComponentInParent<IDamageable>();
        if (damageable == null) return;

        DamageInfo info = new DamageInfo { damage = damage, hitDirection = dir };
        damageable.TakeDamage(in info);

        player.AddMomentum(dir * push + Vector3.up * lift);
    }

    // ---------- Rotación y utilidades de posición ----------

    private void RotateToVelocity()
    {
        Vector3 vel = agent.velocity;
        vel.y = 0f;

        if (vel.sqrMagnitude < 0.01f) return;

        Quaternion rot = Quaternion.LookRotation(vel.normalized);
        transform.rotation = Quaternion.Slerp(transform.rotation, rot, Time.deltaTime * turnSpeed);
    }

    private void FaceTargetInstant()
    {
        if (!HasValidPlayer()) return;

        Vector3 dir = player.transform.position - transform.position;
        dir.y = 0f;

        if (dir.sqrMagnitude < 0.01f) return;

        transform.rotation = Quaternion.LookRotation(dir.normalized);
    }

    private void FacePlayerSmooth()
    {
        Vector3 dir = player.transform.position - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f) return;

        Quaternion target = Quaternion.LookRotation(dir.normalized);
        transform.rotation = Quaternion.Slerp(transform.rotation, target, Time.deltaTime * closeTurnSpeed);
    }

    // Centro de la hitbox del Punch en coordenadas del mundo
    private Vector3 GetFlujoHitCenter()
    {
        return transform.TransformPoint(flujoHitBoxPos);
    }

    private float DistanceToPlayer()
    {
        if (!HasValidPlayer()) return Mathf.Infinity;
        return Vector3.Distance(transform.position, player.transform.position);
    }

    public void ShowHitbox(Vector3 center, Vector3 size, Quaternion rot)
    {
        if (hitBoxPrefab == null || !debug) return;

        GameObject box = Instantiate(hitBoxPrefab, center, rot);
        box.transform.localScale = size;
        Destroy(box, 0.2f);
    }

    // ---------- Gizmos ----------

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.4f, 0f, 1f);
        Gizmos.DrawWireSphere(transform.position, flujoImpactRadius);
    }

    private void OnDrawGizmos()
    {
        if (!debug) return;

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, detectionRange);

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, flujoCineticoRange);

        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, llamaradaRange);

        if (safeZone != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(safeZone.position, 1f);

            Gizmos.color = Color.blue;
            Gizmos.DrawWireSphere(safeZone.position, maxChaseDistance);
        }
    }
}