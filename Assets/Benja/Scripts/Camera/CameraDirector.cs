using System.Collections;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;

public class CameraDirector : MonoBehaviour
{
    public static CameraDirector Instance;

    [Header("Gameplay")]
    [SerializeField]
    private int gameplayPriority = 10;

    [Header("Debug")]
    [SerializeField]
    private bool debug;

    private CinemachineCamera gameplayCamera;

    private CinemachineCamera currentCamera;

    private CameraRequest activeRequest;

    private Coroutine activeRoutine;

    private bool releaseRequested;

    private PlayerControl playerControl;

    // One-shot blend override: the next blend whose target is
    // `blendTarget` uses `pendingBlend` instead of the Brain's settings.
    private ICinemachineCamera blendTarget;

    private CinemachineBlendDefinition pendingBlend;

    // Backup for the override: the player's Brain (on Lune 2.0 / Solis 2.0) gets the requested
    // blend as its Default Blend for that one transition, then its own value is restored.
    private CinemachineBrain blendBrain;

    private CinemachineBlendDefinition brainDefaultBlend;

    private bool brainBlendPushed;

    private Coroutine brainRestoreRoutine;

    private static readonly Dictionary<int, CinemachineCamera> registry = new();

    public static void Register(int id, CinemachineCamera cam)
    {
        if (cam == null) return;

        if (registry.TryGetValue(id, out var existing) && existing != null &&
            existing != cam)
        {
            Debug.LogWarning($"[CameraDirector] Duplicate Camera ID {id}: " +
                $"'{existing.name}' and '{cam.name}'. Keeping the first one.", cam);

            return;
        }

        registry[id] = cam;
        EnsureImpulseListener(cam);
    }

    private static void EnsureImpulseListener(CinemachineCamera cam)
    {
        if (cam.GetComponent<CinemachineImpulseListener>() != null) return;

        var listener = cam.gameObject.AddComponent<CinemachineImpulseListener>();
        listener.ChannelMask = -1;
    }

    public static void Unregister(int id, CinemachineCamera cam)
    {
        if (registry.TryGetValue(id, out var existing) && existing == cam)
        {
            registry.Remove(id);
        }
    }

    // =========================
    // LIFECYCLE
    // =========================

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning($"[CameraDirector] Duplicate CameraDirector on '{name}' " +
                             $"(scene '{gameObject.scene.name}'), destroying it.", this);

            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    private void OnEnable()
    {
        // A duplicate (destroyed in Awake) must not take over the blend override:
        // its OnDisable would clear it for everyone and every blend would become a Cut.
        if (Instance != null && Instance != this) return;

        CinemachineCore.GetBlendOverride = OnBlendOverride;
    }

    private void OnDisable()
    {
        if (CinemachineCore.GetBlendOverride == OnBlendOverride)
        {
            CinemachineCore.GetBlendOverride = null;
        }

        if (brainRestoreRoutine != null)
        {
            StopCoroutine(brainRestoreRoutine);
            brainRestoreRoutine = null;
        }

        RestoreBrainBlend();
    }

    private void Start()
    {
        // The player does not exist yet (spawned after character select),
        // so wait for the spawn event.
        PlayerSpawn_Manager.OnPlayerSpawned += OnPlayerSpawned;

        if (CameraEventSystem.Instance != null)
        {
            CameraEventSystem.Instance.OnCameraRequest += HandleRequest;

            CameraEventSystem.Instance.OnCameraRelease += HandleRelease;
        }
    }

    private void OnDestroy()
    {
        if (CameraEventSystem.Instance != null)
        {
            CameraEventSystem.Instance.OnCameraRequest -= HandleRequest;

            CameraEventSystem.Instance.OnCameraRelease -= HandleRelease;
        }

        PlayerSpawn_Manager.OnPlayerSpawned -= OnPlayerSpawned;
    }

    private void OnPlayerSpawned(PlayerControl player)
    {
        playerControl = player;

        if (debug)
        {
            Debug.Log("[CameraDirector] PlayerControl received: " + player.gameObject.name);
        }
    }

    public void RegisterPlayerCamera(CinemachineCamera cam)
    {
        if (cam != null) EnsureImpulseListener(cam);
        gameplayCamera = cam;

        gameplayCamera.Priority = gameplayPriority;
    }

    // =========================
    // REQUESTS
    // =========================

    private CinemachineCamera ResolveCamera(CameraRequest request)
    {
        // 1) Direct reference (same scene as the event) — preferred.
        if (request.camera != null) return request.camera;

        // 2) Fallback: ID registered by a CameraID in any loaded scene.
        if (registry.TryGetValue(request.cameraID, out var cam) && cam != null)
            return cam;

        return null;
    }

    private void HandleRequest(
        CameraRequest request)
    {
        if (request == null) return;

        CinemachineCamera cam = ResolveCamera(request);

        if (cam == null)
        {
            Debug.LogError($"[CameraDirector] Camera not found. Assign 'Camera' in the request, " +
                $"or make sure a CameraID with ID {request.cameraID} is in a loaded scene.");

            return;
        }

        if (activeRoutine != null)
        {
            if (!request.interruptCurrent) return;

            StopCoroutine(activeRoutine);

            // Clean up the interrupted request (camera priority + player state),
            // but don't blend back to gameplay: the new camera takes over.
            if (currentCamera != null)
            {
                currentCamera.Priority = activeRequest.inactivePriority;
            }

            ApplyPlayerState(activeRequest, false);

            activeRoutine = null;
        }

        activeRoutine = StartCoroutine(PlayRoutine(cam, request));
    }

    private IEnumerator PlayRoutine(CinemachineCamera cam, CameraRequest request)
    {
        currentCamera = cam;
        activeRequest = request;

        ApplyPlayerState(request, true);

        Transform follow = ResolveTarget(request.followPlayer, request.followTarget);
        Transform lookAt = ResolveTarget(request.lookAtPlayer, request.lookAtTarget);

        if (follow != null)
        {
            cam.Follow = follow;
        }

        if (lookAt != null)
        {
            cam.LookAt = lookAt;
        }

        if (debug)
        {
            Debug.Log($"[CameraDirector] Play '{cam.name}' Follow: {(cam.Follow != null ? cam.Follow.name : "none")} " +
                      $"LookAt: {(cam.LookAt != null ? cam.LookAt.name : "none")}", cam);
        }

        // Transition IN
        SetNextBlend(cam, request.overrideBlendIn, request.blendIn);

        if (gameplayCamera != null)
        {
            gameplayCamera.Priority = request.inactivePriority;
        }

        cam.Priority = request.activePriority;

        releaseRequested = false;

        if (request.holdUntilReleased)
        {
            // Stays until the event calls Release.
            while (!releaseRequested) yield return null;
        }
        else if (request.duration > 0f)
        {
            // Fixed duration, but can still be ended early with Release.
            float elapsed = 0f;

            while (elapsed < request.duration && !releaseRequested)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }
        }

        // Transition OUT
        if (request.restoreGameplayCamera)
        {
            SetNextBlend(gameplayCamera, request.overrideBlendOut, request.blendOut);

            RestoreGameplayCamera();
        }

        // The camera may have been destroyed if its Zone scene unloaded.
        if (cam != null)
        {
            cam.Priority = request.inactivePriority;
        }

        ApplyPlayerState(request, false);

        currentCamera = null;
        activeRequest = null;
        activeRoutine = null;
    }

    // Player targets are resolved now, because the player lives in another scene
    // and only exists after spawning.
    private Transform ResolveTarget(CameraPlayerTarget playerTarget, Transform fallback)
    {
        if (playerTarget == CameraPlayerTarget.None) return fallback;

        PlayerControl player = playerControl != null ? playerControl : CinematicUtils.FindPlayer();

        if (player == null)
        {
            Debug.LogWarning("[CameraDirector] The request targets the player, but no player is spawned.");
            return fallback;
        }

        return playerTarget == CameraPlayerTarget.PlayerHead
            ? CinematicUtils.GetHead(player)
            : player.transform;
    }

    private void HandleRelease(CameraRequest request)
    {
        // Only release if that request is the one currently playing.
        // If another request already interrupted it, there's nothing to do.
        if (request != null && request == activeRequest)
        {
            releaseRequested = true;
        }
    }

    private void ApplyPlayerState(CameraRequest request, bool cinematic)
    {
        if (request == null) return;

        if (playerControl == null)
        {
            if (cinematic && (request.pausePlayer || request.mutePlayerAudio))
            {
                Debug.LogWarning("[CameraDirector] PlayerControl is null. Was the player spawned?");
            }

            return;
        }

        if (request.pausePlayer)
        {
            if (cinematic) playerControl.LockPlayerControl();
            else playerControl.UnlockPlayerControl();
        }

        if (request.mutePlayerAudio)
        {
            playerControl.MutePlayerAudio(cinematic);
        }
    }

    private void RestoreGameplayCamera()
    {
        if (gameplayCamera == null) return;

        gameplayCamera.Priority = gameplayPriority;
    }

    // =========================
    // BLENDS
    // =========================

    private void SetNextBlend(CinemachineCamera target, bool useOverride, CinemachineBlendDefinition blend)
    {
        if (!useOverride || target == null)
        {
            blendTarget = null;
            return;
        }

        blendTarget = target;
        pendingBlend = blend;

        // If something replaced or cleared the global override, take it back.
        if (CinemachineCore.GetBlendOverride != OnBlendOverride)
        {
            Debug.LogWarning("[CameraDirector] Blend override was lost (another CameraDirector?), re-assigning it.", this);
            CinemachineCore.GetBlendOverride = OnBlendOverride;
        }

        // Backup: the player's Brain uses this blend for this transition too,
        // so it never falls back to the prefab's Default Blend (Cut on Lune 2.0).
        PushBrainBlend(blend);
    }

    private CinemachineBlendDefinition OnBlendOverride(ICinemachineCamera fromCam, ICinemachineCamera toCam,
        CinemachineBlendDefinition defaultBlend, Object owner)
    {
        if (blendTarget != null && toCam == blendTarget)
        {
            blendTarget = null; // one-shot

            if (debug)
            {
                Debug.Log($"[CameraDirector] Blend {fromCam?.Name} -> {toCam?.Name}: " +
                          $"{pendingBlend.Style} {pendingBlend.Time}s");
            }

            return pendingBlend;
        }

        // Everything else uses the Brain's Default Blend / Custom Blends asset.
        return defaultBlend;
    }

    // =========================
    // BRAIN BACKUP
    // =========================

    private static CinemachineBrain FindBrain()
    {
        // The Brain lives on the player prefab (Lune 2.0 / Solis 2.0), so look it up each time
        // (it changes when the character is swapped or respawned).
        Camera main = Camera.main;
        if (main != null && main.TryGetComponent(out CinemachineBrain brain)) return brain;

        return FindAnyObjectByType<CinemachineBrain>();
    }

    private void PushBrainBlend(CinemachineBlendDefinition blend)
    {
        CinemachineBrain brain = FindBrain();

        if (brain == null)
        {
            if (debug) Debug.LogWarning("[CameraDirector] No CinemachineBrain found for the blend backup.", this);
            return;
        }

        if (!brainBlendPushed || blendBrain != brain)
        {
            RestoreBrainBlend();

            blendBrain = brain;
            brainDefaultBlend = brain.DefaultBlend;
            brainBlendPushed = true;
        }

        brain.DefaultBlend = blend;

        if (brainRestoreRoutine != null) StopCoroutine(brainRestoreRoutine);
        brainRestoreRoutine = StartCoroutine(RestoreBrainBlendLater());
    }

    private IEnumerator RestoreBrainBlendLater()
    {
        // The Brain reads the blend in LateUpdate, the frame the live camera changes.
        yield return null;
        yield return null;
        yield return null;

        brainRestoreRoutine = null;
        RestoreBrainBlend();
    }

    private void RestoreBrainBlend()
    {
        if (brainBlendPushed && blendBrain != null) blendBrain.DefaultBlend = brainDefaultBlend;

        brainBlendPushed = false;
        blendBrain = null;
    }
}
