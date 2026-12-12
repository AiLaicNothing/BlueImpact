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
    // SETTINGS / STATE
    // =========================


    // =========================
    // LIFECYCLE
    // =========================

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    private void OnEnable()
    {
        CinemachineCore.GetBlendOverride = OnBlendOverride;
    }

    private void OnDisable()
    {
        if (CinemachineCore.GetBlendOverride == OnBlendOverride)
        {
            CinemachineCore.GetBlendOverride = null;
        }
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
}
