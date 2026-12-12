using System.Collections;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;

public class Elevator_Event : MonoBehaviour
{
    [Header("Persistence")]
    [SerializeField] private WorldEvent_Data eventData;

    [Header("Platform")]
    [SerializeField] private Transform plattform;
    [SerializeField] private float moveSpeed = 2f;
    [SerializeField] private float reachThreshold = 0.05f;
    [Tooltip("Metros al inicio y al final del recorrido en los que acelera / frena.")]
    [SerializeField] private float easeDistance = 1.5f;
    [Range(0.05f, 1f)]
    [SerializeField] private float minSpeedFactor = 0.2f;
    [Tooltip("Distancia del rayo hacia abajo para saber si el jugador está parado en la plataforma.")]
    [SerializeField] private float riderCheckDistance = 1.5f;

    [Header("Trigger")]
    [Tooltip("Segundos tras llegar antes de que el trigger pueda volver a moverlo.")]
    [SerializeField] private float retriggerDelay = 1f;

    [Header("Inicio")]
    [Tooltip("Piso donde arranca la primera vez (sin emboscada). Con emboscada siempre arranca arriba.")]
    [SerializeField] private bool startAtTop = true;

    [Header("Floors (si están asignados, mandan sobre las distancias)")]
    [SerializeField] private Transform upperPos;
    [SerializeField] private Transform lowerPos;
    [Tooltip("Opcional. Si está vacío, la emboscada se hace en la proporción ambushPosY / bottomPosY del recorrido.")]
    [SerializeField] private Transform ambushPos;

    [Header("Downward Distance From Starting Position (si no hay floors)")]
    [SerializeField] private float ambushPosY = 30f;
    [SerializeField] private float bottomPosY = 60f;

    [Header("Ambush")]
    [Tooltip("Desmarcado: elevador normal desde el inicio (sin emboscada, sube y baja libre).")]
    [SerializeField] private bool useAmbush = true;
    [Tooltip("Música del combate. Vacío = música de combate por defecto del Soundtrack_Manager.")]
    [SerializeField] private Soundtrack ambushTrack;
    [SerializeField] private GameObject[] wave1_enemies;
    [SerializeField] private GameObject[] wave2_enemies;
    [SerializeField] private Transform[] spawnPoints;
    [SerializeField] private Transform safePoint;

    [Tooltip("Si los enemigos del elevador cuentan para el porcentaje del nivel. " +
             "Desmarcar si el evento está detrás de la compuerta del nivel: si no, el total incluye enemigos inalcanzables.")]
    [SerializeField] private bool countsForLevel = true;

    [Header("Free Movement Texts")]
    [SerializeField] private string goUpText = "Subir";
    [SerializeField] private string goDownText = "Bajar";
    [SerializeField] private string activateText = "Activar elevador";

    private Vector3 initialLocalPosition;

    private bool ambushCompleted;
    private bool eventRunning;
    private bool platformMoving;
    private bool isAtTop = true;

    private bool requestedTop;

    private bool ambushMusicPlaying;

    private int playersInside;
    private bool waitForExit;
    private float rearmTime;

    private Coroutine eventRoutine;
    private Coroutine freeMoveRoutine;

    private readonly List<GameObject> spawnedEnemies = new();

    public bool IsRunning => eventRunning;
    public bool IsMoving => platformMoving;
    public bool AmbushCompleted => ambushCompleted;
    public bool IsAtTop => isAtTop;

    // =========================
    // INITIALIZATION
    // =========================

    private void Awake()
    {
        // The elevator already starts at the TOP
        // position in the Unity Editor.
        if (plattform != null)
        {
            initialLocalPosition = plattform.localPosition;
        }
    }

    private void Start()
    {
        RestoreElevatorState();
    }

    private void OnEnable()
    {
        PlayerControl.OnPlayerDied += HandlePlayerDied;
    }

    private void OnDisable()
    {
        PlayerControl.OnPlayerDied -= HandlePlayerDied;

        if (eventRunning)
        {
            StopAllCoroutines();

            ClearSpawnedEnemies();
            EndAmbushMusic();

            eventRoutine = null;
            freeMoveRoutine = null;

            eventRunning = false;
            platformMoving = false;
        }
    }

    private void RestoreElevatorState()
    {
        if (plattform == null) return;

        // Default state for the first visit.
        ambushCompleted = !useAmbush;
        isAtTop = StartsAtTop;

        if (Event_Manager.Instance != null &&
            eventData != null &&
            Event_Manager.Instance.TryGetState(
                eventData,
                out WorldEvent_State saved))
        {
            ambushCompleted = saved.completed || !useAmbush;

            // 0 = Top
            // 1 = Bottom
            if (ambushCompleted)
            {
                isAtTop = saved.state == 0;
            }
        }

        // An unfinished ambush always restarts at the top.
        // A completed ambush restores its last saved floor.
        SetPlatformY(isAtTop ? TopY() : BottomY());

        eventRunning = false;
        platformMoving = false;

        Debug.Log(
            $"[ElevetorEvent] Restored. " +
            $"Ambush completed: {ambushCompleted}, " +
            $"At top: {isAtTop}", this);
    }

    private void SaveElevatorState()
    {
        if (Event_Manager.Instance == null || eventData == null)
        {
            Debug.LogWarning("[ElevetorEvent] Missing Event_Manager or WorldEvent_Data.", this);
            return;
        }

        // completed = whether the ambush was defeated
        // state 0 = top, 1 = bottom
        Event_Manager.Instance.SaveState(eventData, ambushCompleted, isAtTop ? 0 : 1);
    }

    private void EndAmbushMusic()
    {
        if (!ambushMusicPlaying) return;

        ambushMusicPlaying = false;
        if (Soundtrack_Manager.IsAvailable) Soundtrack_Manager.Instance.EndBossMusic();
    }

    private void HandlePlayerDied()
    {
        if (ambushCompleted) return;

        // Reset only an unfinished, running encounter.
        if (eventRunning)
        {
            Debug.Log("[ElevetorEvent] Player died. Restarting ambush.");

            ReStart();
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;

        playersInside++;

        // Evita que el elevador se devuelva solo al llegar (el jugador sigue dentro o rebota).
        if (waitForExit || Time.time < rearmTime) return;

        ToggleElevator();
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag("Player")) return;

        playersInside = Mathf.Max(0, playersInside - 1);
        if (playersInside == 0) waitForExit = false;
    }

    private void ArmTriggerAfterArrival()
    {
        waitForExit = playersInside > 0;
        rearmTime = Time.time + retriggerDelay;
    }

    public void ActivateElevator()
    {
        ToggleElevator();
    }

    public void ToggleElevator()
    {
        if (eventRunning || plattform == null)
            return;

        // First activation starts the scripted encounter.
        if (!ambushCompleted)
        {
            eventRunning = true;

            eventRoutine = StartCoroutine(RunElevatorEvent());

            return;
        }

        // After completion, the elevator works normally.
        if (isAtTop)
        {
            GoDown();
        }
        else
        {
            GoUp();
        }
    }

    public string GetNextActionText()
    {
        if (eventRunning) return null;

        if (!ambushCompleted) return activateText;

        return isAtTop ? goDownText : goUpText;
    }

    // =========================
    // PUBLIC MOVEMENT COMMANDS
    // =========================

    public void GoUp()
    {
        StartFreeMovement(true);
    }

    public void GoDown()
    {
        StartFreeMovement(false);
    }

    private void StartFreeMovement(bool goToTop)
    {
        if (plattform == null) return;

        if (eventRoutine != null) return;

        // Antes de completar la emboscada, llamarlo hacia abajo arranca el evento.
        if (!ambushCompleted)
        {
            if (!goToTop) ToggleElevator();
            return;
        }

        float targetY = goToTop ? TopY() : BottomY();

        // If already moving toward the same destination,
        // ignore the repeated command.
        if (freeMoveRoutine != null)
        {
            if (requestedTop == goToTop)
                return;

            // Allow another lever to reverse the elevator
            // during normal travel after the ambush.
            StopCoroutine(freeMoveRoutine);
            freeMoveRoutine = null;
        }
        else if (Mathf.Abs(plattform.localPosition.y - targetY) <= reachThreshold)
        {
            return;
        }

        requestedTop = goToTop;
        eventRunning = true;

        freeMoveRoutine = StartCoroutine(FreeMove(goToTop));
    }

    private IEnumerator RunElevatorEvent()
    {
        Debug.Log("[ElevetorEvent] Event started.");

        // Descend to the ambush area.
        yield return MovePlatformTo(AmbushY());

        Debug.Log("[ElevetorEvent] Starting ambush.");

        if (Soundtrack_Manager.IsAvailable)
            ambushMusicPlaying = Soundtrack_Manager.Instance.StartCombatMusic(ambushTrack);

        // Wait until all enemy waves are cleared.
        yield return Ambush();

        EndAmbushMusic();

        // Encuentro completado: sus kills dejan de revertirse.
        LevelObjectiveManager.Instance?.CommitEncounter(LevelObjectiveManager.PathOf(transform));

        Debug.Log("[ElevetorEvent] Ambush cleared. Moving to bottom.");

        //Continue to the bottom.
        yield return MovePlatformTo(BottomY());

        //Permanently complete the encounter.
        ambushCompleted = true;
        isAtTop = false;

        // Save BOTH completion and final elevator position.
        SaveElevatorState();

        eventRunning = false;
        eventRoutine = null;
        ArmTriggerAfterArrival();

        Debug.Log("[ElevetorEvent] Event completed.");
    }


    private IEnumerator FreeMove(bool goToTop)
    {
        Debug.Log(goToTop ? "[ElevetorEvent] Going up." : "[ElevetorEvent] Going down.");

        yield return MovePlatformTo(goToTop ? TopY() : BottomY());

        // Update state only after reaching the destination.
        isAtTop = goToTop;

        // Save the floor where the elevator was left.
        SaveElevatorState();

        eventRunning = false;
        freeMoveRoutine = null;
        ArmTriggerAfterArrival();
    }

    // =========================
    // MOVEMENT
    // =========================

    private IEnumerator MovePlatformTo(float targetY)
    {
        if (plattform == null) yield break;

        platformMoving = true;

        float startY = plattform.localPosition.y;

        // Se mueve en el paso de física para ir sincronizado con el Rigidbody del jugador.
        while (Mathf.Abs(plattform.localPosition.y - targetY) > reachThreshold)
        {
            yield return new WaitForFixedUpdate();

            float y = plattform.localPosition.y;
            float edge = Mathf.Min(Mathf.Abs(y - startY), Mathf.Abs(targetY - y));
            float ease = easeDistance > 0f ? Mathf.Clamp(edge / easeDistance, minSpeedFactor, 1f) : 1f;

            float newY = Mathf.MoveTowards(y, targetY, Mathf.Max(0.01f, moveSpeed) * ease * Time.fixedDeltaTime);

            MovePlatformAndRider(newY);
        }

        MovePlatformAndRider(targetY);

        platformMoving = false;
    }

    // El jugador sobrescribe su velocidad cada FixedUpdate, así que hay que llevarlo con la plataforma.
    private void MovePlatformAndRider(float newLocalY)
    {
        Rigidbody rider = GetRider();
        Vector3 before = plattform.position;

        SetPlatformY(newLocalY);

        if (rider != null) rider.position += plattform.position - before;
    }

    private Rigidbody GetRider()
    {
        PlayerControl player = PlayerSpawn_Manager.Instance != null ? PlayerSpawn_Manager.Instance.CurrentPlayerControl : null;
        if (player == null || player.Rb == null) return null;

        Vector3 origin = player.Rb.position + Vector3.up * 0.5f;

        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, riderCheckDistance, ~0, QueryTriggerInteraction.Ignore) &&
            hit.collider.transform.IsChildOf(plattform))
        {
            return player.Rb;
        }

        return null;
    }

    // Alturas en el espacio local del padre de la plataforma.
    private bool StartsAtTop => useAmbush || startAtTop;

    // Sin floors asignados, la posición del editor es el piso de inicio.
    private float ReferenceTopY => initialLocalPosition.y + (StartsAtTop ? 0f : bottomPosY);

    private float TopY() => upperPos != null ? LocalY(upperPos) : ReferenceTopY;

    private float BottomY() => lowerPos != null ? LocalY(lowerPos) : ReferenceTopY - bottomPosY;

    private float AmbushY()
    {
        if (ambushPos != null) return LocalY(ambushPos);

        if (upperPos != null || lowerPos != null)
        {
            float t = bottomPosY > 0f ? Mathf.Clamp01(ambushPosY / bottomPosY) : 0.5f;
            return Mathf.Lerp(TopY(), BottomY(), t);
        }

        return ReferenceTopY - ambushPosY;
    }

    private float LocalY(Transform point)
    {
        Transform parent = plattform.parent;
        return parent != null ? parent.InverseTransformPoint(point.position).y : point.position.y;
    }

    private void SetPlatformY(float targetY)
    {
        if (plattform == null) return;

        Vector3 position = plattform.localPosition;

        position.y = targetY;

        plattform.localPosition = position;
    }

    // Para LevelObjectiveManager: enemigos contables de ambas oleadas.
    public int CountLevelEnemies()
    {
        if (!countsForLevel || !useAmbush) return 0;

        int n = 0;
        foreach (GameObject g in wave1_enemies) if (g != null) n++;
        foreach (GameObject g in wave2_enemies) if (g != null) n++;
        return n;
    }

    private IEnumerator Ambush()
    {
        yield return SpawnWaveAndWait(wave1_enemies, "Wave 1");

        yield return new WaitForSeconds(1.5f);

        yield return SpawnWaveAndWait(wave2_enemies, "Wave 2");
    }

    private IEnumerator SpawnWaveAndWait(GameObject[] wave, string waveName)
    {
        spawnedEnemies.Clear();

        SpawnWave(wave);

        Debug.Log($"[ElevetorEvent] {waveName} spawned. " +
            $"Count: {spawnedEnemies.Count}");

        yield return null;

        yield return new WaitUntil(() => AreAllSpawnedEnemiesCleared());

        Debug.Log($"[ElevetorEvent] {waveName} cleared.");
    }

    private void SpawnWave(GameObject[] wave)
    {
        if (wave == null || wave.Length == 0)
        {
            Debug.LogWarning("[ElevetorEvent] Wave is empty.", this);
            return;
        }

        for (int i = 0; i < wave.Length; i++)
        {
            GameObject enemyPrefab = wave[i];

            if (enemyPrefab == null) continue;

            Transform spawnPoint = GetSpawnPoint(i);

            Vector3 spawnPos = spawnPoint != null ? spawnPoint.position : transform.position;

            GameObject enemyObj = Instantiate(enemyPrefab, spawnPos, Quaternion.identity);

            // Ensure enemies belong to this streamed zone.
            MoveSpawnedObjectToEventScene(enemyObj);

            Enemy enemy = enemyObj.GetComponent<Enemy>();

            if (enemy != null)
            {
                // Oleada 1 usa índices 0..99; oleada 2 usa 100..199. Kills revertibles hasta completar.
                LevelObjectiveManager.AssignObjective(enemy, gameObject.scene,
                    LevelObjectiveManager.PathOf(transform),
                    (wave == wave1_enemies ? 0 : 100) + i, countsForLevel, true);

                enemy.OnSpawn(spawnPoints, safePoint, false, spawnPoint);
            }
            else
            {
                Debug.LogWarning("[ElevetorEvent] Spawned enemy missing Enemy (normal enemy). Bosses use BossEvent / BossAmbushEvent.", enemyObj);
            }

            spawnedEnemies.Add(enemyObj);
        }
    }

    private void MoveSpawnedObjectToEventScene(GameObject obj)
    {
        if (obj == null) return;

        Scene eventScene = gameObject.scene;

        if (!eventScene.IsValid() || !eventScene.isLoaded) return;

        if (obj.scene != eventScene)
        {
            SceneManager.MoveGameObjectToScene(obj, eventScene
            );
        }
    }

    private Transform GetSpawnPoint(int index)
    {
        if (spawnPoints == null || spawnPoints.Length == 0) return null;

        return spawnPoints[index % spawnPoints.Length];
    }

    private bool AreAllSpawnedEnemiesCleared()
    {
        for (int i = spawnedEnemies.Count - 1; i >= 0; i--)
        {
            GameObject enemy = spawnedEnemies[i];

            if (enemy == null || !enemy.activeInHierarchy)
            {
                spawnedEnemies.RemoveAt(i);
            }
        }

        return spawnedEnemies.Count == 0;
    }

    private void ClearSpawnedEnemies()
    {
        foreach (GameObject enemy in spawnedEnemies)
        {
            if (enemy != null) Destroy(enemy);
        }

        spawnedEnemies.Clear();
    }

    public void ReStart()
    {
        // Never reset permanently completed progress.
        if (ambushCompleted) return;

        StopAllCoroutines();

        eventRoutine = null;
        freeMoveRoutine = null;

        eventRunning = false;
        platformMoving = false;

        ClearSpawnedEnemies();
        EndAmbushMusic();

        // Restore the original state for a new attempt.
        ambushCompleted = false;
        isAtTop = true;

        if (plattform != null)
        {
            plattform.localPosition = initialLocalPosition;
            SetPlatformY(TopY());
        }

        // Do not save completion here.
        // The encounter must be completed successfully.

        Debug.Log("[ElevetorEvent] Event reset.");
    }
}