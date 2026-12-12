using System.Collections;
using Unity.Cinemachine;
using UnityEngine;
using GameJolt.API;

// Secuencia final del juego, despues de derrotar a Morgana:
//
//   1. Cinematica: se rompen las cadenas que sostienen el cristal
//   2. El Blue Impact desciende al centro de la sala
//   3. Vuelve el gameplay y el jugador puede interactuar con el
//   4. Elige destruirlo o usarlo
//        Usarlo     -> Final 1 (Ambicion)
//        Destruirlo -> tiene el objeto secreto? Final 3 (Curacion) : Final 2 (Destruccion)
//   5. Cinematica del final elegido y vuelta al menu
//
// Lo dispara BossEvent cuando el boss muere.
public class BlueImpactEvent : MonoBehaviour
{
    [Header("Blue Impact")]
    [SerializeField] private BlueImpact blueImpact;
    [Tooltip("Punto FIJO del centro de la sala (a la altura final). No debe ser el cristal ni un hijo del cristal.")]
    [SerializeField] private Transform descendTarget;      // centro de la sala, a la altura final
    [SerializeField] private float descendSpeed = 1.2f;
    [SerializeField] private float descendTimeout = 20f;   // red de seguridad por si no llega

    [Header("Cadenas")]
    [SerializeField] private GameObject[] chains;          // se desactivan al romperse
    [SerializeField] private GameObject[] brokenChains;    // version rota, se activa (opcional)
    [SerializeField] private Animator chainAnimator;       // opcional
    [SerializeField] private string chainBreakTrigger = "Break";
    [SerializeField] private GameObject chainBreakVfx;     // PREFAB
    [SerializeField] private Transform chainVfxPoint;

    [Header("Ritmo (segundos)")]
    [SerializeField] private float pauseBeforeChains = 1.5f;
    [SerializeField] private float pauseAfterChains = 1f;
    [SerializeField] private float pauseAfterDescend = 1f;
    [SerializeField] private float pauseBeforeEnding = 0.5f;
    [SerializeField] private float continueScreenDelay = 6f;

    [Header("Camaras")]
    // Las dos se mantienen activas por codigo (Hold Until Released) hasta que la
    // siguiente toma el control, asi nunca se vuelve a la camara del jugador entre medio.
    [Tooltip("Se mantiene hasta que entra la camara del descenso.")]
    [SerializeField] private CameraRequest chainCamera;
    [Tooltip("Se mantiene hasta que el cristal termina de bajar. " +
             "Si Follow/LookAt estan vacios (aqui y en la CinemachineCamera) se usa el cristal.")]
    [SerializeField] private CameraRequest descendCamera;

    [Header("UI de eleccion")]
    [SerializeField] private EndingChoiceUI choiceUI;

    [Header("Final secreto")]
    // Si el jugador tiene este objeto y elige destruir el cristal, sale el final 3
    [SerializeField] private Item_Data secretItem;

    [Header("Escena final")]
    [SerializeField] private string menuSceneName = "menu";

    [Header("Audio")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip chainBreakSfx;
    [SerializeField] private AudioClip descendLoopSfx;
    [SerializeField] private AudioClip destroySfx;
    [SerializeField] private AudioClip absorbSfx;

    // gamejolt
    [Header("Game Jolt Ranking")]
    [SerializeField] private int leaderboardTableID = 1140498;
    [SerializeField] private float scoreSendTimeout = 10f;
    [SerializeField] private int deathLeaderboardTableID = 1143263;
    // gamejolt

    private PlayerControl playerControl;
    private bool sequenceStarted;
    private bool endingStarted;

    private void OnEnable()
    {
        PlayerSpawn_Manager.OnPlayerSpawned += OnPlayerSpawned;
    }

    private void OnDisable()
    {
        PlayerSpawn_Manager.OnPlayerSpawned -= OnPlayerSpawned;
    }

    private void OnPlayerSpawned(PlayerControl control)
    {
        playerControl = control;
    }

    private void Start()
    {
        // El cristal no se toca hasta que termine de bajar
        if (blueImpact != null)
        {
            blueImpact.Bind(this);
            blueImpact.SetInteractable(false);
        }
        else
        {
            Debug.LogWarning("[BlueImpact] Falta asignar el cristal, el evento final no va a funcionar", this);
        }

        SetChainsBroken(false);

        if (secretItem == null)
        {
            Debug.LogWarning("[BlueImpact] secretItem sin asignar: el final 3 nunca va a salir", this);
        }
    }

    // La llama BossEvent al morir el boss
    public void StartSequence(PlayerControl control)
    {
        if (sequenceStarted) return;

        sequenceStarted = true;

        if (control != null) playerControl = control;

        StartCoroutine(Sequence());
    }

    private IEnumerator Sequence()
    {
        Debug.Log("[BlueImpact] Inicia el evento final");

        PrepareCameras();

        bool hasChainCam = IsConfigured(chainCamera);
        bool hasDescendCam = IsConfigured(descendCamera);

        // 1. Se bloquea al jugador para la cinematica de las cadenas
        GameModeManager.Instance.SetMode(GameMode.Cutscene);

        if (playerControl != null) playerControl.MutePlayerAudio(true);

        if (hasChainCam) PlayCamera(chainCamera);

        yield return new WaitForSeconds(pauseBeforeChains);

        // 2. Se rompen las cadenas
        BreakChains();

        yield return new WaitForSeconds(pauseAfterChains);

        // 3. El cristal desciende al centro.
        // La camara del descenso INTERRUMPE a la de las cadenas: CameraDirector pasa
        // directo de una a otra sin devolver la camara del jugador.
        if (hasDescendCam)
        {
            PlayCamera(descendCamera);
        }
        else if (hasChainCam)
        {
            ReleaseCamera(chainCamera);
        }

        yield return DescendCrystal();

        yield return new WaitForSeconds(pauseAfterDescend);

        // 4. Ahora si vuelve la camara del jugador
        if (hasDescendCam) ReleaseCamera(descendCamera);
        else if (hasChainCam) ReleaseCamera(chainCamera);

        // Vuelve el control y el cristal queda disponible
        if (playerControl != null) playerControl.MutePlayerAudio(false);

        GameModeManager.Instance.SetMode(GameMode.Gameplay);

        if (blueImpact != null) blueImpact.SetInteractable(true);

        Debug.Log("[BlueImpact] El jugador ya puede interactuar con el cristal");
    }

    // ---------- CAMARAS ----------

    private void PrepareCameras()
    {
        // Sin esto, si la Duration de la camara se acaba antes de tiempo,
        // CameraDirector devuelve la camara del jugador por un momento.
        if (chainCamera != null)
        {
            chainCamera.holdUntilReleased = true;
        }

        if (descendCamera == null) return;

        descendCamera.holdUntilReleased = true;
        descendCamera.interruptCurrent = true;   // tiene que poder reemplazar a la de las cadenas

        if (blueImpact == null) return;

        Transform crystal = blueImpact.transform;

        if (descendTarget != null && (descendTarget == crystal || descendTarget.IsChildOf(crystal)))
        {
            Debug.LogError("[BlueImpact] 'Descend Target' es el cristal (o un hijo suyo). Tiene que ser un punto " +
                           "FIJO en el centro de la sala; si no, el cristal no baja o se persigue a si mismo.", this);
        }

        CinemachineCamera cam = descendCamera.camera;

        // Follow: el cristal que se mueve, nunca el punto fijo de destino
        bool camHasOwnFollow = cam != null && cam.Follow != null && cam.Follow != descendTarget;

        if (descendCamera.followTarget == descendTarget ||
            (descendCamera.followTarget == null && !camHasOwnFollow))
        {
            descendCamera.followTarget = crystal;
        }

        bool camHasOwnLookAt = cam != null && cam.LookAt != null && cam.LookAt != descendTarget;

        if (descendCamera.lookAtTarget == descendTarget ||
            (descendCamera.lookAtTarget == null && !camHasOwnLookAt))
        {
            descendCamera.lookAtTarget = crystal;
        }

        // Cinemachine ignora Follow/LookAt si la camara no tiene Position/Rotation Control
        if (cam != null)
        {
            if (cam.GetCinemachineComponent(CinemachineCore.Stage.Body) == null)
            {
                Debug.LogWarning($"[BlueImpact] '{cam.name}' no tiene Position Control (ej. Follow / Orbital Follow): " +
                                 "no va a seguir al cristal.", cam);
            }

            if (cam.GetCinemachineComponent(CinemachineCore.Stage.Aim) == null)
            {
                Debug.LogWarning($"[BlueImpact] '{cam.name}' no tiene Rotation Control (ej. Rotation Composer / Hard Look At): " +
                                 "no va a mirar al cristal.", cam);
            }
        }
    }

    private static bool IsConfigured(CameraRequest request)
    {
        return request != null && (request.camera != null || request.cameraID != 0);
    }

    private static void PlayCamera(CameraRequest request)
    {
        if (CameraEventRelay.Instance != null) CameraEventRelay.Instance.Play(request);
    }

    private static void ReleaseCamera(CameraRequest request)
    {
        if (CameraEventRelay.Instance != null) CameraEventRelay.Instance.Release(request);
    }

    // ---------- CADENAS ----------

    private void BreakChains()
    {
        Debug.Log("[BlueImpact] Se rompen las cadenas");

        if (chainAnimator != null && !string.IsNullOrEmpty(chainBreakTrigger))
        {
            chainAnimator.SetTrigger(chainBreakTrigger);
        }

        SetChainsBroken(true);

        if (chainBreakVfx != null)
        {
            Vector3 pos = chainVfxPoint != null ? chainVfxPoint.position : transform.position;
            GameObject vfx = Instantiate(chainBreakVfx, pos, Quaternion.identity);
            Destroy(vfx, 4f);
        }

        PlaySfx(chainBreakSfx);
    }

    private void SetChainsBroken(bool broken)
    {
        if (chains != null)
        {
            foreach (GameObject c in chains)
            {
                if (c != null) c.SetActive(!broken);
            }
        }

        if (brokenChains != null)
        {
            foreach (GameObject c in brokenChains)
            {
                if (c != null) c.SetActive(broken);
            }
        }
    }

    // ---------- DESCENSO ----------

    private IEnumerator DescendCrystal()
    {
        if (blueImpact == null || descendTarget == null)
        {
            Debug.LogWarning("[BlueImpact] Sin cristal o sin destino, se salta el descenso");
            yield break;
        }

        Transform crystal = blueImpact.transform;

        PlayLoop(descendLoopSfx);

        float timer = 0f;

        while (timer < descendTimeout &&
               Vector3.Distance(crystal.position, descendTarget.position) > 0.01f)
        {
            crystal.position = Vector3.MoveTowards(
                crystal.position,
                descendTarget.position,
                descendSpeed * Time.deltaTime);

            timer += Time.deltaTime;
            yield return null;
        }

        crystal.position = descendTarget.position;

        StopLoop();
    }

    // ---------- ELECCION ----------

    // La llama BlueImpact cuando el jugador interactua
    public void OpenChoice()
    {
        if (endingStarted) return;

        Debug.Log("[BlueImpact] El jugador interactuo, se abre la eleccion");

        // Cutscene detiene al jugador y muestra el cursor (lo hace GameModeManager)
        GameModeManager.Instance.SetMode(GameMode.Cutscene);

        if (choiceUI == null)
        {
            Debug.LogError("[BlueImpact] Falta choiceUI: no hay como elegir, se va al final de destruccion", this);
            OnChoice(true);
            return;
        }

        choiceUI.Open(OnChoice);
    }

    // destroyed = true si eligio destruirlo, false si eligio usarlo
    private void OnChoice(bool destroyed)
    {
        if (endingStarted) return;

        endingStarted = true;

        EndingType ending = ResolveEnding(destroyed);

        PlaySfx(destroyed ? destroySfx : absorbSfx);

        StartCoroutine(PlayEnding(ending));
    }

    // Aqui se decide el final secreto
    private EndingType ResolveEnding(bool destroyed)
    {
        if (!destroyed)
        {
            Debug.Log("[BlueImpact] Eligio usarlo: Final 1 (Ambicion)");
            return EndingType.Ambicion;
        }

        if (HasSecretItem())
        {
            Debug.Log("[BlueImpact] Eligio destruirlo con el objeto secreto: Final 3 (Curacion)");
            return EndingType.Curacion;
        }

        Debug.Log("[BlueImpact] Eligio destruirlo sin el objeto: Final 2 (Destruccion)");
        return EndingType.Destruccion;
    }

    private bool HasSecretItem()
    {
        if (secretItem == null) return false;

        if (Inventory_Manager.Instance == null)
        {
            Debug.LogWarning("[BlueImpact] No hay Inventory_Manager en la escena");
            return false;
        }

        return Inventory_Manager.Instance.HasItem(secretItem);
    }

    // ---------- CINEMATICA FINAL ----------

    private IEnumerator PlayEnding(EndingType ending)
    {
        yield return new WaitForSecondsRealtime(pauseBeforeEnding);

        GameModeManager.Instance.SetMode(GameMode.Cutscene);

        if (playerControl != null) playerControl.MutePlayerAudio(true);

        Ending_Cinematic cinematic = Ending_Cinematic.Instance;

        if (cinematic == null)
        {
            Debug.LogError("[BlueImpact] No hay Ending_Cinematic, se vuelve al menu directo");
            SceneLoaderManager.Instance.LoadSceneNormal(menuSceneName);
            yield break;
        }

        cinematic.ShowEnding(ending);

        // Se espera lo que dura el video, no un numero fijo
        float wait = cinematic.CurrentClipLength;
        if (wait <= 0f) wait = 8.5f;

        yield return new WaitForSecondsRealtime(wait);

        cinematic.activeVideo(false);
        cinematic.ContinueVideo(true);

        yield return new WaitForSecondsRealtime(continueScreenDelay);

        Debug.Log("[BlueImpact] Final terminado, volviendo al menu");

        yield return SendLeaderboardScore();//gamejolt
        yield return SendDeathLeaderboardScore();//gamejolt


        SceneLoaderManager.Instance.LoadSceneNormal(menuSceneName);
    }
    //---------GAMEJOLT-----------

    private IEnumerator SendLeaderboardScore() //KILLS
    {
        if (EnemyKillCounter.Instance == null)
        {
            Debug.LogError("[Game Jolt] No se encontró EnemyKillCounter.");
            yield break;
        }

        int totalKills = EnemyKillCounter.Instance.enemiesKilled;

        string scoreText = totalKills + " enemigos eliminados";

        bool completed = false;
        bool success = false;

        Debug.Log("[Game Jolt] Enviando puntuación: " + totalKills);

        Scores.Add(totalKills, scoreText, leaderboardTableID, "", (bool result) =>
        {
            success = result;
            completed = true;
        });

        float timer = 0f;

        while (!completed && timer < scoreSendTimeout)
        {
            timer += Time.unscaledDeltaTime;
            yield return null;
        }

        if (completed && success)
        {
            Debug.Log("[Game Jolt] ¡Ranking actualizado correctamente!");
        }
        else if (completed)
        {
            Debug.LogError("[Game Jolt] No se pudo enviar la puntuación.");
        }
        else
        {
            Debug.LogWarning("[Game Jolt] Tiempo de espera agotado al enviar la puntuación.");
        }
    }

    private IEnumerator SendDeathLeaderboardScore()  // MUERTES
    {
        if (PlayerDeathCounter.Instance == null)
        {
            Debug.LogError("[Game Jolt] No se encontró PlayerDeathCounter.");
            yield break;
        }

        int totalDeaths = PlayerDeathCounter.Instance.deaths;

        string scoreText = totalDeaths + " muertes";

        bool completed = false;
        bool success = false;

        Debug.Log("[Game Jolt] Enviando muertes: " + totalDeaths);

        Scores.Add(totalDeaths, scoreText, deathLeaderboardTableID, "", (bool result) =>
        {
            success = result;
            completed = true;
        });

        float timer = 0f;

        while (!completed && timer < scoreSendTimeout)
        {
            timer += Time.unscaledDeltaTime;
            yield return null;
        }

        if (completed && success)
        {
            Debug.Log("[Game Jolt] Ranking de muertes actualizado correctamente.");
        }
        else if (completed)
        {
            Debug.LogError("[Game Jolt] No se pudo enviar el ranking de muertes.");
        }
        else
        {
            Debug.LogWarning("[Game Jolt] Tiempo de espera agotado al enviar las muertes.");
        }
    }


    // ---------- AUDIO ----------

    private void PlaySfx(AudioClip clip)
    {
        if (audioSource == null || clip == null) return;

        audioSource.PlayOneShot(clip);
    }

    private void PlayLoop(AudioClip clip)
    {
        if (audioSource == null || clip == null) return;

        audioSource.clip = clip;
        audioSource.loop = true;
        audioSource.Play();
    }

    private void StopLoop()
    {
        if (audioSource == null || !audioSource.loop) return;

        audioSource.Stop();
        audioSource.loop = false;
        audioSource.clip = null;
    }

    // ---------- GIZMOS ----------

    private void OnDrawGizmosSelected()
    {
        if (descendTarget == null) return;

        Gizmos.color = new Color(0.3f, 0.6f, 1f);
        Gizmos.DrawWireSphere(descendTarget.position, 0.6f);

        if (blueImpact != null)
        {
            Gizmos.DrawLine(blueImpact.transform.position, descendTarget.position);
        }
    }
}
