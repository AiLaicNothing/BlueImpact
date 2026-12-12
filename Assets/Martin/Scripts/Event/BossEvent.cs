using System.Collections;
using UnityEngine;
using UnityEngine.Serialization;

public class BossEvent : MonoBehaviour
{
    [Header("Boss Related")]
    [SerializeField] private GameObject bossPrefab;
    [SerializeField] private Transform spawnPos;
    [SerializeField] private Transform desiredGroundPos;
    [SerializeField] private float fallSpeed = 6f;
    [SerializeField] private GameObject smokeVfx;
    private GameObject bossObject;
    private EnemyBoss boss;   // Cualquier boss (Morgana, Quimera, Lava Golem...)

    [Header("Arena del boss")]
    [SerializeField] private Transform center;
    [SerializeField] private Transform[] corners;

    // Oleadas que invoca Climax Serpentinus. Este WaveManager debe tener startOnPlayerEnter
    // en false: lo lanza el boss, no el trigger de la sala.
    [SerializeField] private WaveManager climaxWaveManager;

    // Respaldo: si no hay climaxWaveManager, el boss invoca golems con este spawner
    [SerializeField] private EnemySpawner bossSummonSpawner;

    [Header("Boss HUD")]
    [SerializeField] private BossHealthHUD bossHud;

    [Header("Boss Music")]
    [Tooltip("Musica que empieza cuando el boss toca el suelo.")]
    [SerializeField] private Soundtrack bossTrack;

    [Tooltip("Si esta marcado, al morir el boss vuelve la musica de la zona. " +
             "Desmarcalo si quieres que la musica del boss siga durante el evento final.")]
    [SerializeField] private bool endMusicOnBossDeath = true;

    private bool bossMusicActive;

    [Header("Ritmo de la intro (segundos)")]
    [SerializeField] private float pauseAfterDoor = 0.4f;
    [SerializeField] private float pauseAfterLanding = 0.5f;
    [SerializeField] private float pauseBeforeCombat = 0.8f;

    [Header("Cinematica de fase 2")]
    [SerializeField] private CameraRequest phaseTwoCamera;
    [SerializeField] private float pauseBeforePhaseTwo = 0.5f;
    [SerializeField] private float pauseAfterPhaseTwo = 0.6f;

    [Header("Door Event")]
    [Tooltip("Puerta de la sala. Colocala CERRADA en la escena: al empezar el juego se abre sola " +
             "para que el jugador pueda pasar, y se cierra cuando empieza el evento.")]
    [SerializeField] private Transform doorTransform;
    [Tooltip("Cuanto sube la puerta (en Y local) desde su posicion cerrada para quedar abierta.")]
    [SerializeField] private float posY = 4f;
    [FormerlySerializedAs("moveSpeed")]
    [SerializeField] private float doorSpeed = 2f;

    private Vector3 doorClosedLocalPos;

    [Header("Cámara lenta al morir el boss")]
    [SerializeField] private bool slowMotionOnDeath = true;
    [SerializeField, Range(0.05f, 1f)] private float slowMotionScale = 0.2f;
    [Tooltip("Segundos reales en cámara lenta (luego vuelve suave).")]
    [SerializeField] private float slowMotionDuration = 1.2f;

    [Header("End Event")]
    // Evento final: cadenas, descenso del cristal y los tres finales.
    // Si lo dejas vacio, al morir el boss se reproduce la cinematica generica y va al menu.
    [SerializeField] private BlueImpactEvent blueImpactEvent;
    [SerializeField] private float pauseAfterBossDeath = 2f;
    [SerializeField] private GameObject secretUI;
    [SerializeField] private GameObject continueUI;

    [Header("Cameras")]
    [SerializeField] private CameraRequest doorCamera;
    [SerializeField] private CameraRequest bossCamera;
    [SerializeField] private CameraRequest RewardCamera;

    private bool eventActive;
    private bool hasStarted;
    private bool eventComplete;

    private GameObject player;
    private PlayerControl playerControl;

    private void Awake()
    {
        // La puerta esta CERRADA en la escena: se guarda esa posicion
        // y se abre al instante para que el jugador pueda entrar.
        if (doorTransform != null)
        {
            doorClosedLocalPos = doorTransform.localPosition;
            SetDoorInstant(true);
        }
    }

    private void OnEnable()
    {
        PlayerControl.OnPlayerDied += ResetEvent;
        PlayerSpawn_Manager.OnPlayerSpawned += OnPlayerSpawned;
    }

    private void OnDisable()
    {
        PlayerControl.OnPlayerDied -= ResetEvent;
        PlayerSpawn_Manager.OnPlayerSpawned -= OnPlayerSpawned;

        // Si la zona se descarga en plena pelea, la musica vuelve a la de la zona
        EndBossMusic();
    }

    // =========================
    // MUSICA
    // =========================

    private void StartBossMusic()
    {
        if (bossMusicActive || bossTrack == null || !Soundtrack_Manager.IsAvailable) return;

        bossMusicActive = true;
        Soundtrack_Manager.Instance.StartBossMusic(bossTrack);
    }

    private void EndBossMusic()
    {
        if (!bossMusicActive) return;

        bossMusicActive = false;

        if (Soundtrack_Manager.IsAvailable)
        {
            Soundtrack_Manager.Instance.EndBossMusic();
        }
    }

    // Se ejecuta cuando el jugador es instanciado (despues de elegir personaje)
    private void OnPlayerSpawned(PlayerControl control)
    {
        playerControl = control;
    }

    private void StartBossEvent()
    {
        StartCoroutine(BossSequence());
    }

    // Secuencia completa, en el orden en que la ve el jugador
    private IEnumerator BossSequence()
    {
        hasStarted = true;

        // 1. Se bloquea al jugador. SetMode(Cutscene) ya llama a LockPlayerControl().
        GameModeManager.Instance.SetMode(GameMode.Cutscene);

        if (playerControl != null)
        {
            playerControl.MutePlayerAudio(true);
        }

        // 2. La puerta se cierra
        yield return MoveDoor(false);
        yield return new WaitForSeconds(pauseAfterDoor);

        // 3. Entrada del boss: aparece, cae al suelo (empieza su musica), grita y se muestran sus barras
        yield return SpawnBoss();

        if (boss == null)
        {
            Debug.LogError("[BossEvent] El prefab del boss no tiene un componente EnemyBoss (Boss_MedusaMorgana, Boss_ChimeraGolem...)");
            ResetEvent();
            yield break;
        }

        // 4. El jugador recupera el control y el boss empieza a atacar tras su delay inicial
        if (playerControl != null)
        {
            playerControl.MutePlayerAudio(false);
        }

        GameModeManager.Instance.SetMode(GameMode.Gameplay);
        boss.SetCinematic(false);

        Debug.Log("[BossEvent] Inicia el combate");

        // 5. Combate: se espera a que el boss sea destruido
        while (bossObject != null)
        {
            yield return null;
        }

        yield return OnDeathEvent();
    }

    private IEnumerator SpawnBoss()
    {
        if (bossPrefab == null) yield break;

        if (bossCamera != null)
        {
            CameraEventRelay.Instance.Play(bossCamera);
        }

        bossObject = Instantiate(bossPrefab, spawnPos.position, spawnPos.rotation);
        boss = bossObject.GetComponentInChildren<EnemyBoss>();

        if (boss == null) yield break;

        boss.SetCinematic(true);
        boss.SetArena(center, corners, bossSummonSpawner, climaxWaveManager);
        boss.OnSpawn(null, center, false, spawnPos);
        boss.OnPhaseTransitionStarted += OnBossPhaseTwo;

        // Entrada "Encuentro misterioso" del panel de Quest. El boss no cuenta para el porcentaje.
        if (LevelZone.TryGetConfig(gameObject.scene, out LevelConfig levelCfg) && LevelObjectiveManager.Instance != null)
        {
            string levelId = levelCfg.LevelId;
            LevelObjectiveManager.Instance.NotifyBossEncounterStarted(levelId);
            boss.OnDied += _ => LevelObjectiveManager.Instance?.NotifyBossDefeated(levelId);
        }

        // Entrada: baja desde el punto de spawn hasta el suelo
        if (desiredGroundPos != null && fallSpeed > 0f)
        {
            while (Vector3.Distance(bossObject.transform.position, desiredGroundPos.position) > 0.01f)
            {
                bossObject.transform.position = Vector3.MoveTowards(
                    bossObject.transform.position,
                    desiredGroundPos.position,
                    fallSpeed * Time.deltaTime);

                yield return null;
            }

            bossObject.transform.position = desiredGroundPos.position;

            // Toca el suelo: golpe de impacto
            boss.PlayLandingSound();
        }

        // El boss ya esta en el suelo: empieza su musica
        StartBossMusic();

        if (smokeVfx != null)
        {
            Vector3 vfxPos = desiredGroundPos != null ? desiredGroundPos.position : bossObject.transform.position;
            GameObject vfx = Instantiate(smokeVfx, vfxPos, Quaternion.identity);
            Destroy(vfx, 1.5f);
        }

        yield return new WaitForSeconds(pauseAfterLanding);

        // Mira al jugador, grita y mientras tanto aparecen sus barras (se llenan solas)
        boss.FacePlayerInstant();

        if (bossHud != null)
        {
            bossHud.Bind(boss);
            bossHud.Show();
        }

        yield return boss.PlayIntro();

        yield return new WaitForSeconds(pauseBeforeCombat);
    }

    // El boss avisa cuando quiere cambiar de fase (en Morgana: vida bajo el umbral de la fase 2).
    // Un boss sin fases nunca lo lanza.
    private void OnBossPhaseTwo()
    {
        StartCoroutine(PhaseTwoSequence());
    }

    // Interrumpe el juego, mueve la camara al boss y lo deja hacer su cambio de fase
    private IEnumerator PhaseTwoSequence()
    {
        if (boss == null) yield break;

        Debug.Log("[BossEvent] Cinematica de fase 2");

        // 1. Se bloquea al jugador. SetMode(Cutscene) ya llama a LockPlayerControl().
        GameModeManager.Instance.SetMode(GameMode.Cutscene);

        if (playerControl != null)
        {
            playerControl.MutePlayerAudio(true);
        }

        // 2. La camara pasa al boss
        if (phaseTwoCamera != null)
        {
            CameraEventRelay.Instance.Play(phaseTwoCamera);
        }

        yield return new WaitForSeconds(pauseBeforePhaseTwo);

        // 3. Grito, VFX, cambio de modelo y entrada de la fase 2
        if (boss == null) yield break;

        yield return boss.PlayPhaseTransition();

        // Si el boss murio durante la cinematica, el evento final toma el control
        if (boss == null) yield break;

        yield return new WaitForSeconds(pauseAfterPhaseTwo);

        // 4. El jugador recupera el control y el boss vuelve a atacar tras su delay inicial
        if (playerControl != null)
        {
            playerControl.MutePlayerAudio(false);
        }

        GameModeManager.Instance.SetMode(GameMode.Gameplay);

        if (boss != null)
        {
            boss.SetCinematic(false);
        }
    }

    // =========================
    // PUERTA
    // =========================

    // Y local de la puerta: cerrada = posicion de la escena, abierta = cerrada + posY
    private float GetDoorTargetY(bool open)
    {
        return doorClosedLocalPos.y + (open ? posY : 0f);
    }

    private IEnumerator MoveDoor(bool open, bool playCamera = true)
    {
        if (playCamera && doorCamera != null)
        {
            CameraEventRelay.Instance.Play(doorCamera);
        }

        if (doorTransform == null) yield break;

        float targetY = GetDoorTargetY(open);

        while (Mathf.Abs(doorTransform.localPosition.y - targetY) > 0.001f)
        {
            Vector3 p = doorTransform.localPosition;
            p.y = Mathf.MoveTowards(p.y, targetY, Mathf.Max(0.01f, doorSpeed) * Time.deltaTime);
            doorTransform.localPosition = p;

            yield return null;
        }

        SetDoorInstant(open);
    }

    private void SetDoorInstant(bool open)
    {
        if (doorTransform == null) return;

        Vector3 p = doorClosedLocalPos;
        p.y = GetDoorTargetY(open);
        doorTransform.localPosition = p;
    }

    // Destruye a los enemigos que invoco el boss y los meteoritos que siguen cayendo,
    // y deja las oleadas listas para el proximo intento
    private void ClearBossLeftovers()
    {
        if (climaxWaveManager != null) climaxWaveManager.ClearWaves();
        if (bossSummonSpawner != null) bossSummonSpawner.DespawnAll();

        BossMeteor.ClearAll();
    }

    public void ResetEvent()
    {
        if (!hasStarted || eventComplete) return;

        StopAllCoroutines();

        GameModeManager.Instance.SetMode(GameMode.Gameplay);

        if (playerControl != null)
        {
            playerControl.MutePlayerAudio(false);
        }

        if (bossHud != null)
        {
            bossHud.HideImmediate();
        }

        if (bossObject != null)
        {
            Destroy(bossObject);
        }

        boss = null;

        // Lo que Morgana dejo en la sala (invocados de Climax, meteoritos) se va con ella
        ClearBossLeftovers();

        // La puerta vuelve a quedar abierta para el siguiente intento
        SetDoorInstant(true);

        // Vuelve la musica normal de la zona
        EndBossMusic();

        hasStarted = false;
        eventActive = false;
    }

    private IEnumerator OnDeathEvent()
    {
        // A partir de aqui ya no se debe poder resetear el evento
        eventComplete = true;

        if (slowMotionOnDeath) SlowMotion.Trigger(slowMotionScale, slowMotionDuration, 0.5f);

        // Si muere en pleno Climax, sus invocados no deben atacar durante el final
        ClearBossLeftovers();

        if (bossHud != null)
        {
            bossHud.Hide();
        }

        if (endMusicOnBossDeath)
        {
            EndBossMusic();
        }

        // La puerta se abre mientras sigue el resto del evento (sin camara propia:
        // las camaras del Blue Impact son las que mandan a partir de aqui)
        StartCoroutine(MoveDoor(true, playCamera: false));

        yield return new WaitForSeconds(pauseAfterBossDeath);

        // Camino normal: el evento del Blue Impact toma el control desde aqui
        if (blueImpactEvent != null)
        {
            Debug.Log("[BossEvent] Boss derrotado, pasa al evento del Blue Impact");

            blueImpactEvent.StartSequence(playerControl);
            yield break;
        }

        // Respaldo: sin evento final, se usa la cinematica generica y al menu
        Debug.LogWarning("[BossEvent] blueImpactEvent sin asignar, se usa la cinematica generica");

        var ending = Ending_Cinematic.Instance;

        GameModeManager.Instance.SetMode(GameMode.Cutscene);

        if (playerControl != null)
        {
            playerControl.MutePlayerAudio(true);
            Debug.Log("[BossEvent] Jugador pausado para el evento de muerte");
        }

        if (ending == null)
        {
            SceneLoaderManager.Instance.LoadSceneNormal("menu");
            yield break;
        }

        Debug.Log("[BossEvent] Mostrando cinematica final");
        ending.ShowCutscene();

        float wait = ending.CurrentClipLength;
        if (wait <= 0f) wait = 8.5f;

        yield return new WaitForSeconds(wait);

        ending.activeVideo(false);
        ending.ContinueVideo(true);

        yield return new WaitForSeconds(6f);

        Debug.Log("[BossEvent] Volviendo al menu");
        SceneLoaderManager.Instance.LoadSceneNormal("menu");
    }

    private void OnTriggerEnter(Collider other)
    {
        if (eventActive) return;

        if (!other.gameObject.CompareTag("Player")) return;

        player = other.gameObject;

        PlayerControl control = player.GetComponent<PlayerControl>();

        if (control == null)
        {
            Debug.LogError("Boss event didnt get [PlayerControl] component");
            return;
        }

        playerControl = control;
        eventActive = true;

        StartBossEvent();
    }
}
