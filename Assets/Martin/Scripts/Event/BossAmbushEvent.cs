using System.Collections;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;

public class BossAmbushEvent : MonoBehaviour, ILevelSpawnSource
{
    [System.Serializable]
    public struct Door
    {
        [Tooltip("Door transform. Place it in its CLOSED position in the scene.")]
        public Transform transform;

        [Tooltip("If true, this door stays closed from the beginning and only opens " +
                 "when the event is completed (shortcut reward).")]
        public bool isClosed;
    }

    [Header("Save System")]
    [SerializeField] private WorldEvent_Data eventData;

    [Header("Event State")]
    [SerializeField] private bool hasStarted;
    [SerializeField] private bool hasFinished;

    [Header("Bosses")]
    [FormerlySerializedAs("bossEntries")]
    [SerializeField] private List<BossSpawnEntry> bossEntries = new();

    [Header("Spawn VFX")]
    [SerializeField] private GameObject spawnVfx;
    [SerializeField] private float vfxDuration = 1f;
    [SerializeField] private Vector3 vfxOffset = new Vector3(0, 0.5f, 0);

    [Header("Doors")]
    [SerializeField] private Door[] doors;
    [Header("Boxes")]
    [SerializeField] private GameObject[] boxes;
    private Vector3[] startBoxPosition;

    [Tooltip("Las puertas de esta emboscada son la salida del nivel: empiezan cerradas y solo se abren " +
             "al ganar la emboscada Y llegar al porcentaje de kills del nivel. Sustituye a la LevelGate en esta salida.")]
    [SerializeField] private bool doorsAreLevelExit;

    [SerializeField] private float posY = 4f;
    [SerializeField] private float doorSpeed = 2f;

    [Header("Audio de puertas")]
    [Tooltip("Suena en cada puerta al empezar a cerrarse.")]
    [SerializeField] private AudioClip doorCloseClip;
    [Tooltip("Suena en cada puerta al empezar a abrirse.")]
    [SerializeField] private AudioClip doorOpenClip;
    [Tooltip("Loop mientras se mueve. Solo suena si la puerta tiene un AudioSource.")]
    [SerializeField] private AudioClip doorMoveLoopClip;
    [Tooltip("Golpe al llegar a su posición.")]
    [SerializeField] private AudioClip doorStopClip;
    [SerializeField] private CinemachineImpulseSource doorImpulse;
    [SerializeField] private float doorCloseShake = 0.6f;
    [SerializeField] private float doorOpenShake = 0.25f;

    [Header("Música del boss")]
    [Tooltip("Suena desde que se cierran las puertas hasta vencer al último boss. " +
             "Al terminar vuelve la música de la zona.")]
    [SerializeField] private Soundtrack ambushTrack;

    [Header("Cámara lenta al vencer al último boss")]
    [SerializeField] private bool slowMotionOnClear = true;
    [Tooltip("Velocidad del juego (0.3 = 30%).")]
    [SerializeField, Range(0.05f, 1f)] private float slowMotionScale = 0.3f;
    [Tooltip("Segundos reales en cámara lenta (luego vuelve suave).")]
    [SerializeField] private float slowMotionDuration = 0.6f;

    [Header("Reward")]
    [SerializeField] private bool hasReward;
    [SerializeField] private GameObject reward;
    [Tooltip("How long the cutscene holds while the reward camera plays.")]
    [SerializeField] private float rewardShowDuration = 2f;

    [Header("Camera Events")]
    [Tooltip("Plays from the moment the doors start closing until the last boss has spawned. " +
             "Its Duration is ignored: the event releases it when the spawn finishes.")]
    [SerializeField] private CameraRequest cameraShowSpawn;
    [Tooltip("Extra seconds the spawn camera stays after the last boss appears.")]
    [SerializeField] private float spawnCameraHold = 0.5f;
    [SerializeField] private CameraRequest cameraShowReward;

    private Vector3[] closedLocalPositions;

    private readonly List<GameObject> bosses = new();

    private PlayerControl playerControl;
    private bool ambushMusicPlaying;

    public bool HasStarted => hasStarted;
    public bool HasFinished => hasFinished;

    // =========================
    // INITIALIZATION
    // =========================

    private void Awake()
    {
        // Doors are already positioned CLOSED in the scene.
        // Remember their original local positions.
        if (doors == null) doors = new Door[0];

        closedLocalPositions = new Vector3[doors.Length];

        for (int i = 0; i < doors.Length; i++)
        {
            if (doors[i].transform != null)
            {
                closedLocalPositions[i] = doors[i].transform.localPosition;
            }
        }
        if (boxes == null) boxes = new GameObject[0];

        startBoxPosition = new Vector3[boxes.Length];

        for (int i = 0; i < boxes.Length; i++)
        {
            if (boxes[i].transform != null)
            {
                startBoxPosition[i] = boxes[i].transform.localPosition;
            }
        }
        // The spawn camera lasts as long as doors + spawn take,
        // so it is released manually instead of using its Duration.
        if (cameraShowSpawn != null)
        {
            cameraShowSpawn.holdUntilReleased = true;
        }

        // Reward stays hidden until the event is completed.
        if (reward != null)
        {
            reward.SetActive(false);
        }
    }

    private void OnEnable()
    {
        PlayerControl.OnPlayerDied += ResetEvent;
        PlayerSpawn_Manager.OnPlayerSpawned += OnPlayerSpawned;
    }

    private void Start()
    {
        if (playerControl == null)
        {
            playerControl = FindFirstObjectByType<PlayerControl>();
        }

        RestoreEventState();

        if (doorsAreLevelExit && LevelObjectiveManager.Instance != null)
            LevelObjectiveManager.Instance.OnThresholdReached += HandleThresholdReached;
    }

    private void OnDestroy()
    {
        if (LevelObjectiveManager.Instance != null)
            LevelObjectiveManager.Instance.OnThresholdReached -= HandleThresholdReached;
    }

    // =========================
    // SALIDA DEL NIVEL
    // =========================

    // true si las puertas "Is Closed" son la salida y el nivel aún no llega al porcentaje.
    private bool ExitLocked()
    {
        if (!doorsAreLevelExit) return false;
        if (LevelObjectiveManager.Instance == null) return false;
        if (!LevelZone.TryGetConfig(gameObject.scene, out LevelConfig config)) return false;

        return !LevelObjectiveManager.Instance.IsUnlocked(config.LevelId);
    }

    private void NotifyExitBlocked()
    {
        if (LevelZone.TryGetConfig(gameObject.scene, out LevelConfig config))
            LevelObjectiveManager.Instance?.NotifyExitBlocked(config.LevelId);
    }

    // Se llegó al porcentaje: si la emboscada ya se ganó, se abre la salida.
    // Si todavía no se gana, la abrirá Ambush() al terminar.
    private void HandleThresholdReached(string levelId)
    {
        if (!hasFinished) return;
        if (!LevelZone.TryGetConfig(gameObject.scene, out LevelConfig config) || config.LevelId != levelId) return;

        StartCoroutine(MoveDoors(true, includeLockedDoors: true));
    }

    private void OnDisable()
    {
        PlayerControl.OnPlayerDied -= ResetEvent;
        PlayerSpawn_Manager.OnPlayerSpawned -= OnPlayerSpawned;

        // If the zone unloads during the ambush,
        // cancel the unfinished encounter.
        if (hasStarted)
        {
            ResetEvent();
        }
    }

    private void OnPlayerSpawned(PlayerControl control)
    {
        playerControl = control;
    }

    // =========================
    // SAVE SYSTEM
    // =========================

    private void RestoreEventState()
    {
        hasStarted = false;
        hasFinished = false;

        if (Event_Manager.Instance != null && eventData != null)
        {
            hasFinished = Event_Manager.Instance.IsCompleted(eventData);
        }

        // Inactive event:
        // - Normal doors are OPEN.
        // - "isClosed" doors stay CLOSED until the event is completed.
        // Completed event: every door is OPEN.
        // No animation or camera event is played here.
        SetDoorsInstant(true, includeLockedDoors: hasFinished && !ExitLocked());
        SetBoxInstant();
        // Completed event: reward is already revealed.
        SetRewardActive(hasFinished);

        Debug.Log($"[BossAmbushEvent] State restored. Completed: {hasFinished}", this);
    }

    private void SaveEventState()
    {
        if (Event_Manager.Instance == null || eventData == null)
        {
            Debug.LogWarning("[BossAmbushEvent] Event could not be saved. " + "Missing Event_Manager or WorldEvent_Data.", this);

            return;
        }

        // This is a one-time event.
        // Once completed, it remains completed.
        Event_Manager.Instance.SaveState(eventData, true);

        Debug.Log("[BossAmbushEvent] Completion saved.");
    }

    // =========================
    // EVENT ACTIVATION
    // =========================

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;

        // Emboscada ganada pero la salida sigue bloqueada: aviso de cuántos enemigos faltan.
        if (hasFinished && ExitLocked())
        {
            NotifyExitBlocked();
            return;
        }

        // Cannot activate while running or after completion.
        if (hasStarted || hasFinished) return;

        hasStarted = true;

        StartCoroutine(Ambush());
    }

    // =========================
    // MAIN AMBUSH
    // =========================

    private IEnumerator Ambush()
    {
        Debug.Log("[BossAmbushEvent] Ambush started.");

        // STEP 1: Enter cutscene mode and start the spawn camera.
        // It stays active through the door closing AND the boss spawn.
        SetCutsceneMode(true);

        PlayCamera(cameraShowSpawn);

        StartAmbushMusic();

        // STEP 2: Close all doors ("isClosed" doors are already closed).
        yield return MoveDoors(false, includeLockedDoors: true);

        // STEP 3: Spawn the boss(es).
        yield return StartCoroutine(StartWave());

        // Let the last spawn be seen, then end the spawn camera.
        if (spawnCameraHold > 0f)
        {
            yield return new WaitForSeconds(spawnCameraHold);
        }

        ReleaseCamera(cameraShowSpawn);

        // STEP 4: Return control to the player.
        SetCutsceneMode(false);

        // STEP 5: Wait for all bosses to be defeated.
        while (bosses.Count > 0)
        {
            bosses.RemoveAll(boss => boss == null || !boss.activeInHierarchy);

            yield return null;
        }

        Debug.Log("[BossAmbushEvent] All bosses defeated.");

        if (slowMotionOnClear) SlowMotion.Trigger(slowMotionScale, slowMotionDuration);

        EndAmbushMusic();

        // Encuentro completado: sus kills dejan de revertirse.
        LevelObjectiveManager.Instance?.CommitEncounter(LevelObjectiveManager.PathOf(transform));

        // STEP 6: Enter cutscene mode.
        SetCutsceneMode(true);

        // STEP 7: Open ALL doors, including the "isClosed" shortcut doors.
        // Si son la salida del nivel y falta porcentaje, las "isClosed" siguen cerradas.
        bool exitLocked = ExitLocked();
        if (doorsAreLevelExit)
            Debug.Log($"[BossAmbushEvent] Emboscada ganada. Salida del nivel {(exitLocked ? "BLOQUEADA (falta porcentaje)" : "desbloqueada")}." +
                      (LevelObjectiveManager.Instance == null ? " AVISO: no hay LevelObjectiveManager (¿probando sin Testing_Scene?)." : ""), this);
        yield return MoveDoors(true, includeLockedDoors: !exitLocked);

        // STEP 8: Reveal the reward.
        yield return ShowReward();

        // STEP 9: Return control to the player.
        SetCutsceneMode(false);

        // STEP 10: Mark the event as completed.
        hasFinished = true;
        hasStarted = false;

        // STEP 11: Save permanent completion.
        SaveEventState();

        if (exitLocked) NotifyExitBlocked();

        Debug.Log("[BossAmbushEvent] Event completed.");
    }

    // =========================
    // CAMERA
    // =========================

    private void PlayCamera(CameraRequest request)
    {
        if (request == null || CameraEventRelay.Instance == null) return;

        CameraEventRelay.Instance.Play(request);
    }

    private void ReleaseCamera(CameraRequest request)
    {
        if (request == null || CameraEventRelay.Instance == null) return;

        CameraEventRelay.Instance.Release(request);
    }

    // =========================
    // REWARD
    // =========================

    private IEnumerator ShowReward()
    {
        if (!hasReward || reward == null) yield break;

        SetRewardActive(true);

        if (cameraShowReward != null && CameraEventRelay.Instance != null)
        {
            CameraEventRelay.Instance.Play(cameraShowReward);

            yield return new WaitForSeconds(rewardShowDuration);
        }

        Debug.Log("[BossAmbushEvent] Reward revealed.");
    }

    private void SetRewardActive(bool active)
    {
        if (!hasReward || reward == null) return;

        reward.SetActive(active);
    }

    // =========================
    // DOOR MOVEMENT
    // =========================

    // Returns the local Y the door at index i should move to.
    // open = false            -> every door goes CLOSED.
    // open = true             -> normal doors go OPEN.
    // includeLockedDoors=true -> "isClosed" doors also go OPEN.
    private float GetTargetY(int i, bool open, bool includeLockedDoors)
    {
        float targetY = closedLocalPositions[i].y;

        // Con doorsAreLevelExit, todas las puertas se tratan como "isClosed":
        // no hace falta marcarlas una por una para que respeten el porcentaje del nivel.
        bool locked = doors[i].isClosed || doorsAreLevelExit;
        bool shouldOpen = open && (includeLockedDoors || !locked);

        if (shouldOpen) targetY += posY;

        return targetY;
    }

    private IEnumerator MoveDoors(bool open, bool includeLockedDoors)
    {
        if (doors == null || closedLocalPositions == null) yield break;

        // Qué puertas se van a mover de verdad (las que ya están en su sitio no suenan).
        bool[] doorMoving = new bool[doors.Length];
        bool anyMoving = false;

        for (int i = 0; i < doors.Length; i++)
        {
            Transform door = doors[i].transform;
            if (door == null) continue;

            float targetY = GetTargetY(i, open, includeLockedDoors);
            if (Mathf.Abs(door.localPosition.y - targetY) <= 0.001f) continue;

            doorMoving[i] = true;
            anyMoving = true;

            PuzzleFeedback.Play(open ? doorOpenClip : doorCloseClip, door.position);
            PuzzleFeedback.StartLoop(GetDoorSource(door), doorMoveLoopClip);
        }

        bool moving = anyMoving;

        while (moving)
        {
            moving = false;

            for (int i = 0; i < doors.Length; i++)
            {
                Transform door = doors[i].transform;

                if (door == null) continue;

                float targetY = GetTargetY(i, open, includeLockedDoors);

                Vector3 currentPosition = door.localPosition;

                float newY = Mathf.MoveTowards(currentPosition.y, targetY, Mathf.Max(0.01f, doorSpeed) * Time.deltaTime);

                door.localPosition = new Vector3(currentPosition.x, newY, currentPosition.z);

                if (Mathf.Abs(newY - targetY) > 0.001f)
                {
                    moving = true;
                }
                else if (doorMoving[i])
                {
                    // Esta puerta acaba de llegar.
                    doorMoving[i] = false;
                    PuzzleFeedback.StopLoop(GetDoorSource(door), doorMoveLoopClip);
                    PuzzleFeedback.Play(doorStopClip, door.position);
                }
            }

            yield return null;
        }

        if (anyMoving)
            PuzzleFeedback.Shake(doorImpulse, open ? doorOpenShake : doorCloseShake);

        // Ensure doors reach their exact destinations.
        SetDoorsInstant(open, includeLockedDoors);
    }

    private static AudioSource GetDoorSource(Transform door)
    {
        return door != null ? door.GetComponentInChildren<AudioSource>() : null;
    }

    private void StopAllDoorLoops()
    {
        if (doors == null) return;

        foreach (Door d in doors)
            PuzzleFeedback.StopLoop(GetDoorSource(d.transform), doorMoveLoopClip);
    }

    // =========================
    // MÚSICA DE TENSIÓN
    // =========================

    // Usa el canal de música de jefe: entra con crossfade y al terminar
    // vuelve sola la música de la zona.
    private void StartAmbushMusic()
    {
        if (ambushTrack == null || !Soundtrack_Manager.IsAvailable) return;

        Soundtrack_Manager.Instance.StartBossMusic(ambushTrack);
        ambushMusicPlaying = true;
    }

    private void EndAmbushMusic()
    {
        if (!ambushMusicPlaying) return;

        ambushMusicPlaying = false;
        if (Soundtrack_Manager.IsAvailable) Soundtrack_Manager.Instance.EndBossMusic();
    }

    private void SetDoorsInstant(bool open, bool includeLockedDoors)
    {
        if (doors == null || closedLocalPositions == null) return;

        for (int i = 0; i < doors.Length; i++)
        {
            Transform door = doors[i].transform;

            if (door == null) continue;

            Vector3 position = closedLocalPositions[i];
            position.y = GetTargetY(i, open, includeLockedDoors);

            door.localPosition = position;
        }

    }
    private void SetBoxInstant()
    {
        if (boxes == null || startBoxPosition == null) return;
        for (int i = 0; i < boxes.Length; i++)
        {
            Transform box = boxes[i].transform;

            if (box == null) continue;
            box.localPosition = startBoxPosition[i];
        }

    }
    // =========================
    // BOSS SPAWNING
    // =========================

    private IEnumerator StartWave()
    {
        // The spawn camera is already active (started in STEP 1).

        bosses.Clear();
        ResetSpawnEntries();

        for (int i = 0; i < bossEntries.Count; i++)
        {
            BossSpawnEntry entry = bossEntries[i];
            // Spawn visual effect.
            if (spawnVfx != null && entry.bossPrefab != null && entry.spawnPoint != null)
            {
                GameObject vfx = Instantiate(spawnVfx, entry.spawnPoint.position + vfxOffset, entry.spawnPoint.rotation);

                MoveSpawnedObjectToEventScene(vfx);

                Destroy(vfx, vfxDuration + 2);
            }
            yield return new WaitForSeconds(vfxDuration / 2);
            Spawn(i);
        }
    }

    // Para LevelObjectiveManager: bosses contables del encuentro (countsForLevel).
    public int CountLevelEnemies()
    {
        int n = 0;
        foreach (BossSpawnEntry e in bossEntries) if (e.bossPrefab != null && e.countsForLevel) n++;
        return n;
    }

    public void Spawn(int index)
    {
        if (index < 0 || index >= bossEntries.Count) return;

        BossSpawnEntry entry = bossEntries[index];

        if (entry.bossPrefab == null || entry.spawnPoint == null) return;

        GameObject bossObj = Instantiate(entry.bossPrefab, entry.spawnPoint.position, entry.spawnPoint.rotation);

        // Ensure the boss belongs to this streamed zone.
        MoveSpawnedObjectToEventScene(bossObj);

        EnemyBoss boss = bossObj.GetComponentInChildren<EnemyBoss>();

        if (boss != null)
        {
            // Kills de la emboscada se revierten si el jugador muere antes de completarla.
            LevelObjectiveManager.AssignObjective(boss, gameObject.scene,
                LevelObjectiveManager.PathOf(transform), index, entry.countsForLevel, true);

            boss.OnSpawn(entry.patrolPoints, entry.safePoint, entry.hasPatrol, entry.spawnPoint);
        }
        else
        {
            Debug.LogWarning("[BossAmbushEvent] Prefab missing EnemyBoss. Normal enemies go in AmbushEvent.", bossObj);
        }

        entry.hasSpawned = true;
        entry.spawnedBoss = boss;

        bosses.Add(bossObj);
    }

    private void MoveSpawnedObjectToEventScene(GameObject obj)
    {
        if (obj == null) return;

        Scene eventScene = gameObject.scene;

        if (!eventScene.IsValid() || !eventScene.isLoaded) return;

        if (obj.scene != eventScene)
        {
            SceneManager.MoveGameObjectToScene(obj, eventScene);
        }
    }

    private void ResetSpawnEntries()
    {
        foreach (BossSpawnEntry entry in bossEntries)
        {
            entry.hasSpawned = false;
            entry.spawnedBoss = null;
        }
    }

    // =========================
    // PLAYER CONTROL
    // =========================

    private void SetCutsceneMode(bool cutscene)
    {
        if (GameModeManager.Instance != null)
        {
            GameModeManager.Instance.SetMode(cutscene ? GameMode.Cutscene : GameMode.Gameplay);
        }

        if (playerControl != null)
        {
            playerControl.MutePlayerAudio(cutscene);
        }
    }

    // =========================
    // RESET EVENT
    // =========================

    public void ResetEvent()
    {
        // A completed event must never reset.
        if (hasFinished) return;

        // Only reset an encounter that was running.
        if (!hasStarted) return;

        Debug.Log("[BossAmbushEvent] Resetting unfinished encounter.");

        // Stop ongoing movement and combat sequence.
        StopAllCoroutines();

        StopAllDoorLoops();
        EndAmbushMusic();

        // The spawn camera waits to be released; if the sequence was
        // stopped mid-spawn, release it here so it doesn't stay stuck.
        ReleaseCamera(cameraShowSpawn);

        // Restore player control.
        SetCutsceneMode(false);

        // Destroy all spawned bosses.
        foreach (GameObject boss in bosses)
        {
            if (boss != null)
            {
                Destroy(boss);
            }
        }

        bosses.Clear();

        ResetSpawnEntries();

        // Normal doors return OPEN, "isClosed" doors stay CLOSED.
        SetDoorsInstant(true, includeLockedDoors: false);
        SetBoxInstant();
        // Reward stays hidden until completion.
        SetRewardActive(false);

        // Allow the player to retry.
        hasStarted = false;
        hasFinished = false;

        // No SaveState call here.
        // An unfinished event is not saved as completed.
    }
}

/// <summary>One boss of a BossAmbushEvent. Same field names as SpawnEntry (easy migration).</summary>
[System.Serializable]
public class BossSpawnEntry
{
    [FormerlySerializedAs("enemyPrefab")]
    public GameObject bossPrefab;
    public Transform spawnPoint;
    public Transform safePoint;
    public Transform[] patrolPoints;
    public bool hasPatrol;

    [Tooltip("Si este boss cuenta para el porcentaje del nivel.")]
    public bool countsForLevel = true;

    [HideInInspector] public bool hasSpawned;
    [HideInInspector] public EnemyBoss spawnedBoss;
}
