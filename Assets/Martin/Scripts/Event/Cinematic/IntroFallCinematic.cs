using System.Collections;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Events;

public class IntroFallCinematic : MonoBehaviour
{
    [System.Serializable]
    public class CinematicFx
    {
        [Tooltip("Optional VFX prefab (Particle System) spawned for this moment.")]
        public GameObject vfxPrefab;
        [Tooltip("Where to spawn the VFX. Empty = the player's landing point.")]
        public Transform point;
        public Vector3 offset;
        [Tooltip("Destroy the spawned VFX after this many seconds (0 = never).")]
        [Min(0f)] public float vfxLifetime = 6f;

        [Space]
        public AudioClip sfx;
        [Range(0f, 1f)] public float volume = 1f;

        [Space]
        [Tooltip("Optional. Empty = uses the global shake (CombatFeedback).")]
        public CinemachineImpulseSource impulse;
        [Tooltip("0 = no shake.")]
        public float impulseForce = 1f;

        [Space]
        [Tooltip("Gamepad rumble (0 = off).")]
        [Range(0f, 1f)] public float gamepadLow;
        [Range(0f, 1f)] public float gamepadHigh;
        [Min(0f)] public float gamepadDuration;
    }

    [Header("Save")]
    [Tooltip("Unique event data. Once completed, the intro never plays again (e.g. loading a save).")]
    [SerializeField] private WorldEvent_Data eventData;

    [Header("Fade In")]
    [Tooltip("Start on a black screen and fade in once the intro camera is in place (uses FadeUI).")]
    [SerializeField] private bool fadeInFromBlack = true;
    [Tooltip("Fade duration. 0 = FadeUI's default.")]
    [SerializeField, Min(0f)] private float fadeInDuration = 1.5f;
    [Tooltip("Extra time on black after the camera is placed, before fading in.")]
    [SerializeField, Min(0f)] private float holdOnBlack = 0.5f;

    [Header("Camera (X Camera)")]
    [Tooltip("Cinemachine camera that films the fall. Hold Until Released is forced on.")]
    [SerializeField] private CameraRequest introCamera;
    [Tooltip("Make the intro camera look at the player while it falls " +
             "(only if the camera request doesn't set its own Look At Player).")]
    [SerializeField] private bool lookAtPlayer = true;
    [Tooltip("Wait for the camera to reach the gameplay camera before the dialogue.")]
    [SerializeField, Min(0f)] private float delayAfterCameraReturn = 0.6f;

    [Header("Timing")]
    [Tooltip("Wait after the intro camera blend before the rumble starts.")]
    [SerializeField, Min(0f)] private float delayBeforeRumble = 0.5f;
    [Tooltip("Time between the rumble and the player starting to fall.")]
    [SerializeField, Min(0f)] private float rumbleDuration = 2f;
    [Tooltip("Time watching the player on the ground before the camera returns.")]
    [SerializeField, Min(0f)] private float holdAfterLanding = 1.5f;
    [Tooltip("Wait after the dialogue before giving control back.")]
    [SerializeField, Min(0f)] private float delayAfterDialogue = 0.3f;

    [Header("Fall")]
    [Tooltip("How high above the spawn point the player starts falling.")]
    [SerializeField, Min(0.1f)] private float fallHeight = 25f;
    [Tooltip("Optional. Exact point the player falls from (e.g. a diagonal fall). " +
             "Empty = straight above the landing point at Fall Height.")]
    [SerializeField] private Transform fallFrom;
    [Tooltip("Layers the player can land on. Triggers are always ignored.")]
    [SerializeField] private LayerMask groundMask = ~0;
    [Tooltip("How far below the spawn point to look for the ground.")]
    [SerializeField, Min(1f)] private float groundSearchDistance = 50f;
    [Tooltip("Extra height of the player's pivot above the ground when landing. " +
             "0 = pivot on the ground (the player prefabs have the pivot at the feet).")]
    [SerializeField] private float landingHeightOffset = 0f;
    [SerializeField, Min(0.05f)] private float fallDuration = 1.2f;
    [Tooltip("0 = top, 1 = ground. Default eases in like gravity.")]
    [SerializeField]
    private AnimationCurve fallCurve = new(
        new Keyframe(0f, 0f, 0f, 0f),
        new Keyframe(1f, 1f, 2f, 2f));
    [Tooltip("Hide the player until the fall starts, so it is not visible in the sky during the rumble.")]
    [SerializeField] private bool hidePlayerUntilFall = true;
    [Tooltip("Animator Bool set while falling.")]
    [SerializeField] private string fallingBool = "Falling";
    [Tooltip("Optional Animator Trigger fired on impact (e.g. a landing / get-up animation). Ignored if missing.")]
    [SerializeField] private string landTrigger = "Land";

    [Header("FX")]
    [SerializeField] private CinematicFx rumble = new();
    [SerializeField] private CinematicFx impact = new();
    [Tooltip("Keep shaking the camera during the whole Rumble Duration (instead of a single impulse).")]
    [SerializeField] private bool sustainRumbleShake = true;
    [SerializeField, Min(0.05f)] private float rumbleShakeInterval = 0.15f;
    [Tooltip("Used when the FX gamepad values are 0. X = low, Y = high, Z = duration (rumble: Z is ignored, it lasts the Rumble Duration).")]
    [SerializeField] private Vector3 defaultRumbleGamepad = new(0.25f, 0.15f, 0f);
    [SerializeField] private Vector3 defaultImpactGamepad = new(0.8f, 0.6f, 0.35f);

    [Header("Dialogue")]
    [Tooltip("If assigned, used instead of the inline dialogue.")]
    [SerializeField] private Dialogue_Data dialogueAsset;
    [SerializeField] private DialogueContent inlineDialogue = new();

    [Header("Tutorial PopUp")]
    [Tooltip("Shown when the cinematic ends. Set its 'Wait For Event' to this same WorldEvent_Data " +
             "so it doesn't open when the player spawns inside its trigger.")]
    [SerializeField] private TutorialPopUp tutorialPopUp;

    [Header("Events")]
    [SerializeField] private UnityEvent onCinematicStarted;
    [SerializeField] private UnityEvent onPlayerLanded;
    [SerializeField] private UnityEvent onCinematicFinished;

    [Header("Debug")]
    [Tooltip("Logs every step, plus the fall start / landing positions, distance and speed.")]
    [SerializeField] private bool debug;
    [Tooltip("Draw the fall path in the Scene view (green = start, red = landing).")]
    [SerializeField] private bool drawFallGizmos = true;
    [Tooltip("Edit-mode preview: put this where the player spawns (same position as the spawn point). " +
             "The landing point is found by a raycast down to the ground.")]
    [SerializeField] private Transform previewSpawnPoint;
    [Tooltip("Marks on the path every N seconds of the fall, to see the speed along the curve.")]
    [SerializeField, Min(0.02f)] private float gizmoTimeStep = 0.1f;

    private PlayerControl player;
    private Rigidbody playerRb;
    private RigidbodyInterpolation previousInterpolation;
    private readonly List<Renderer> hiddenRenderers = new();
    private CameraRequest activeCamera;
    private Coroutine routine;
    private Vector3 landingPosition;
    private bool isAirborne;
    private bool screenBlack;
    private Vector3 fallStartPosition;
    private bool hasFallPath;
    private bool isPlaying;
    private Coroutine shakeRoutine;

    public bool IsPlaying => isPlaying;

    // =========================
    // LIFECYCLE
    // =========================

    private void OnEnable()
    {
        PlayerSpawn_Manager.OnPlayerSpawned += OnPlayerSpawned;
    }

    private void OnDisable()
    {
        PlayerSpawn_Manager.OnPlayerSpawned -= OnPlayerSpawned;

        // Zone unloaded mid-cinematic: give control back, it can replay later.
        if (isPlaying) Abort();
    }

    private bool IsCompleted()
    {
        return Event_Manager.Instance != null && eventData != null &&
               Event_Manager.Instance.IsCompleted(eventData);
    }

    private void OnPlayerSpawned(PlayerControl spawned)
    {
        if (isPlaying || spawned == null) return;

        if (eventData == null)
        {
            Debug.LogWarning("[IntroFallCinematic] No WorldEvent_Data: it will play on every spawn.", this);
        }

        if (IsCompleted())
        {
            if (debug) Debug.Log("[IntroFallCinematic] Already completed, skipping.", this);
            return;
        }

        Play(spawned);
    }

    // Can also be called manually (e.g. for testing from a context menu / UnityEvent).
    public void Play(PlayerControl target)
    {
        if (isPlaying) return;

        player = target != null ? target : CinematicUtils.FindPlayer();

        if (player == null)
        {
            Debug.LogWarning("[IntroFallCinematic] Cannot play: no player found.", this);
            return;
        }

        playerRb = player.GetComponent<Rigidbody>();

        // Hide right now (same frame as the spawn) so the player never pops on screen.
        if (hidePlayerUntilFall) SetPlayerVisible(false);

        if (fadeInFromBlack) SetBlack(true);

        isPlaying = true;
        routine = StartCoroutine(Sequence());
    }

    // =========================
    // SEQUENCE
    // =========================

    private IEnumerator Sequence()
    {
        if (debug) Debug.Log("[IntroFallCinematic] Started.", this);

        // PlayerSpawn_Manager sets GameMode.Gameplay after raising OnPlayerSpawned,
        // and PlayerControl subscribes to mode changes in Start(): wait one frame
        // so the Cutscene mode actually locks the new player.
        yield return null;

        // STEP 1: Cutscene mode -> PlayerControl locks itself and snaps to the ground.
        SetCutsceneMode(true);
        onCinematicStarted?.Invoke();

        // Don't trust the spawn height: the spawn point can be above the floor and
        // PlayerControl only snaps to the ground when it thinks it's airborne.
        landingPosition = FindLandingPosition(player.transform.position);
        fallStartPosition = GetFallStart(landingPosition);
        hasFallPath = true;

        LogFallPath();

        BeginScriptedMotion();
        isAirborne = true;
        SetPlayerPosition(fallStartPosition);

        // STEP 2: Intro camera.
        PlayIntroCamera();

        float blend = CinematicUtils.BlendInTime(activeCamera);

        if (screenBlack)
        {
            // Camera moves into place while black, then the scene fades in.
            if (blend + holdOnBlack > 0f) yield return new WaitForSeconds(blend + holdOnBlack);
            yield return FadeIn();
            blend = 0f;
        }

        if (blend + delayBeforeRumble > 0f) yield return new WaitForSeconds(blend + delayBeforeRumble);

        // STEP 3: Rumble + smoke.
        PlayFx(rumble, rumbleDuration, defaultRumbleGamepad, sustainRumbleShake);
        if (rumbleDuration > 0f) yield return new WaitForSeconds(rumbleDuration);
        StopSustainedShake();

        // STEP 4: Fall.
        if (debug) Debug.Log($"[IntroFallCinematic] Falling from {fallStartPosition} to {landingPosition}.", this);
        if (hidePlayerUntilFall) SetPlayerVisible(true);
        SetAnimatorBool(fallingBool, true);

        yield return Fall();

        // STEP 5: Impact.
        SetAnimatorBool(fallingBool, false);
        SetAnimatorTrigger(landTrigger);
        EndScriptedMotion();
        isAirborne = false;
        PlayFx(impact, 0f, defaultImpactGamepad, false);
        onPlayerLanded?.Invoke();

        if (debug)
        {
            Debug.Log($"[IntroFallCinematic] Landed at {player.transform.position} " +
                      $"(target {landingPosition}, error {Vector3.Distance(player.transform.position, landingPosition):0.###} m).", this);
        }

        if (holdAfterLanding > 0f) yield return new WaitForSeconds(holdAfterLanding);

        // STEP 6: Camera back to gameplay.
        ReleaseIntroCamera();
        if (delayAfterCameraReturn > 0f) yield return new WaitForSeconds(delayAfterCameraReturn);

        // STEP 7: Dialogue (DialogueSystem keeps the Cutscene mode while it plays).
        yield return PlayDialogue();
        if (delayAfterDialogue > 0f) yield return new WaitForSeconds(delayAfterDialogue);

        // STEP 8: Save, tutorial, gameplay.
        SaveEventState();

        // Open the popup while still in the cutscene, so Gameplay never re-locks
        // the mouse under it. Gameplay comes back once it is closed.
        if (tutorialPopUp != null)
        {
            tutorialPopUp.Show();

            if (UIPopUp.Instance != null)
            {
                while (UIPopUp.Instance != null && UIPopUp.Instance.IsOpen) yield return null;
            }
        }

        SetCutsceneMode(false);

        isPlaying = false;
        routine = null;

        onCinematicFinished?.Invoke();

        if (debug) Debug.Log("[IntroFallCinematic] Finished and saved.", this);
    }

    private IEnumerator Fall()
    {
        float t = 0f;

        while (t < fallDuration)
        {
            t += Time.deltaTime;

            SetPlayerPosition(EvaluateFall(fallStartPosition, landingPosition, t / fallDuration));

            if (debug) Debug.DrawLine(fallStartPosition, landingPosition, Color.yellow);

            yield return null;
        }

        SetPlayerPosition(landingPosition);
    }

    // Ground under `from` (nearest non-trigger collider that isn't the player),
    // with the player's pivot (at the feet) placed on it.
    private Vector3 FindLandingPosition(Vector3 from)
    {
        Vector3 origin = from + Vector3.up * 1f;
        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, groundSearchDistance + 1f,
            groundMask, QueryTriggerInteraction.Ignore);

        bool found = false;
        RaycastHit ground = default;

        foreach (RaycastHit hit in hits)
        {
            if (player != null && hit.collider.transform.IsChildOf(player.transform)) continue;
            if (found && hit.distance >= ground.distance) continue;

            ground = hit;
            found = true;
        }

        if (!found)
        {
            Debug.LogWarning($"[IntroFallCinematic] No ground found under {from} " +
                             $"(Ground Mask / Ground Search Distance). Landing at the spawn position.", this);
            return from;
        }

        Vector3 landing = new(from.x, ground.point.y + landingHeightOffset, from.z);

        if (debug)
        {
            Debug.Log($"[IntroFallCinematic] Spawn {from} -> ground '{ground.collider.name}' at {ground.point} " +
                      $"(spawn was {from.y - landing.y:0.###} m above the landing height).", this);
        }

        return landing;
    }

    private Vector3 GetFallStart(Vector3 landing)
    {
        return fallFrom != null ? fallFrom.position : landing + Vector3.up * fallHeight;
    }

    // Position along the fall for a normalized time (0 = start, 1 = landing).
    private Vector3 EvaluateFall(Vector3 start, Vector3 end, float normalizedTime)
    {
        float n = Mathf.Clamp01(normalizedTime);
        float k = fallCurve != null && fallCurve.length > 0 ? fallCurve.Evaluate(n) : n;

        return Vector3.LerpUnclamped(start, end, k);
    }

    private void LogFallPath()
    {
        if (!debug) return;

        float distance = Vector3.Distance(fallStartPosition, landingPosition);
        float drop = fallStartPosition.y - landingPosition.y;

        Debug.Log("[IntroFallCinematic] Fall path\n" +
                  $"  From:    {fallStartPosition} ({(fallFrom != null ? "Fall From: " + fallFrom.name : $"{fallHeight} m above landing")})\n" +
                  $"  To:      {landingPosition} (player spawn, snapped to ground)\n" +
                  $"  Distance {distance:0.##} m (drop {drop:0.##} m) in {fallDuration:0.##} s " +
                  $"-> avg {distance / Mathf.Max(0.0001f, fallDuration):0.##} m/s", this);

        if (drop < 0f)
        {
            Debug.LogWarning("[IntroFallCinematic] The fall start is BELOW the landing point: the player will go up.", this);
        }
    }

    // =========================
    // GIZMOS
    // =========================

    private void OnDrawGizmos()
    {
        if (!drawFallGizmos) return;

        Vector3 start;
        Vector3 end;
        string source;

        if (Application.isPlaying && hasFallPath)
        {
            start = fallStartPosition;
            end = landingPosition;
            source = "runtime";
        }
        else if (previewSpawnPoint != null)
        {
            end = previewSpawnPoint.position;

            // Same idea as the player snapping to the ground when locked.
            if (Physics.Raycast(end + Vector3.up * 1f, Vector3.down, out RaycastHit hit, groundSearchDistance + 1f,
                    groundMask, QueryTriggerInteraction.Ignore))
            {
                end = new Vector3(end.x, hit.point.y + landingHeightOffset, end.z);
            }

            start = GetFallStart(end);
            source = "preview";
        }
        else
        {
            return;
        }

        // Path
        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(start, end);

        // Time marks: close together = slow, far apart = fast.
        Gizmos.color = new Color(1f, 0.6f, 0f);
        for (float t = gizmoTimeStep; t < fallDuration; t += gizmoTimeStep)
        {
            Gizmos.DrawWireSphere(EvaluateFall(start, end, t / fallDuration), 0.12f);
        }

        // Start / landing
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(start, 0.5f);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(end, 0.5f);
        Gizmos.DrawLine(end + Vector3.left * 0.7f, end + Vector3.right * 0.7f);
        Gizmos.DrawLine(end + Vector3.forward * 0.7f, end + Vector3.back * 0.7f);

        // Player while falling
        if (Application.isPlaying && isAirborne && player != null)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(player.transform.position, 0.6f);
        }

#if UNITY_EDITOR
        UnityEditor.Handles.Label(start + Vector3.up * 0.8f,
            $"Fall start ({source})\n{start}");
        UnityEditor.Handles.Label(end + Vector3.up * 0.8f,
            $"Landing ({source})\n{end}\n{Vector3.Distance(start, end):0.#} m in {fallDuration:0.##} s");
#endif
    }

    // =========================
    // PLAYER
    // =========================

    // The player is locked with FreezeAll; interpolation would overwrite the
    // transform we set every frame, so it is turned off during the fall.
    private void BeginScriptedMotion()
    {
        if (playerRb == null) return;

        previousInterpolation = playerRb.interpolation;
        playerRb.interpolation = RigidbodyInterpolation.None;
    }

    private void EndScriptedMotion()
    {
        if (playerRb == null) return;

        playerRb.interpolation = previousInterpolation;
        playerRb.linearVelocity = Vector3.zero;
    }

    private void SetPlayerPosition(Vector3 position)
    {
        if (player == null) return;

        if (playerRb != null) playerRb.position = position;
        player.transform.position = position;
    }

    private void SetPlayerVisible(bool visible)
    {
        if (player == null) return;

        if (!visible)
        {
            hiddenRenderers.Clear();

            foreach (Renderer r in player.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled) continue;

                r.enabled = false;
                hiddenRenderers.Add(r);
            }

            return;
        }

        foreach (Renderer r in hiddenRenderers)
        {
            if (r != null) r.enabled = true;
        }

        hiddenRenderers.Clear();
    }

    private void SetAnimatorBool(string param, bool value)
    {
        Animator anim = player != null ? player.Anim : null;

        if (CinematicUtils.HasParameter(anim, param, AnimatorControllerParameterType.Bool))
        {
            anim.SetBool(param, value);
        }
    }

    private void SetAnimatorTrigger(string param)
    {
        Animator anim = player != null ? player.Anim : null;

        if (CinematicUtils.HasParameter(anim, param, AnimatorControllerParameterType.Trigger))
        {
            anim.SetTrigger(param);
        }
    }

    private void SetCutsceneMode(bool cutscene)
    {
        if (GameModeManager.Instance != null)
        {
            GameModeManager.Instance.SetMode(cutscene ? GameMode.Cutscene : GameMode.Gameplay);
        }

        if (player != null) player.MutePlayerAudio(cutscene);
    }

    // =========================
    // FADE
    // =========================

    private void SetBlack(bool black)
    {
        if (FadeUI.Instance == null)
        {
            if (black) Debug.LogWarning("[IntroFallCinematic] No FadeUI in the loaded scenes: no fade in.", this);
            screenBlack = false;
            return;
        }

        FadeUI.Instance.SetAlpha(black ? 1f : 0f);
        screenBlack = black;
    }

    private IEnumerator FadeIn()
    {
        if (FadeUI.Instance != null) yield return FadeUI.Instance.FadeIn(fadeInDuration);
        screenBlack = false;
    }

    // =========================
    // CAMERA
    // =========================

    private void PlayIntroCamera()
    {
        activeCamera = CinematicUtils.CopyForCinematic(introCamera);

        if (activeCamera == null)
        {
            Debug.LogWarning("[IntroFallCinematic] No intro camera assigned: the fall is seen from the gameplay camera.", this);
            return;
        }

        if (lookAtPlayer && activeCamera.lookAtPlayer == CameraPlayerTarget.None)
        {
            activeCamera.lookAtTarget = player.transform;
        }

        CinematicUtils.PlayCamera(activeCamera);
    }

    private void ReleaseIntroCamera()
    {
        if (activeCamera == null) return;

        CinematicUtils.ReleaseCamera(activeCamera);
        activeCamera = null;
    }

    // =========================
    // FX
    // =========================

    private void PlayFx(CinematicFx fx, float sustainTime, Vector3 defaultGamepad, bool sustain)
    {
        if (fx == null) return;

        Vector3 position = (fx.point != null ? fx.point.position : landingPosition) + fx.offset;
        Quaternion rotation = fx.point != null ? fx.point.rotation : Quaternion.identity;

        if (fx.vfxPrefab != null)
        {
            GameObject vfx = Instantiate(fx.vfxPrefab, position, rotation);
            if (fx.vfxLifetime > 0f) Destroy(vfx, fx.vfxLifetime);
        }

        // Goes through the SFX mixer group, so it follows the effects volume.
        if (fx.sfx != null) PuzzleFeedback.Play(fx.sfx, position, null, fx.volume);

        if (fx.impulseForce > 0f)
        {
            Shake(fx);

            if (sustain && sustainTime > 0f)
            {
                StopSustainedShake();
                shakeRoutine = StartCoroutine(SustainShake(fx, sustainTime));
            }
        }

        bool customPad = fx.gamepadLow > 0f || fx.gamepadHigh > 0f;
        float low = customPad ? fx.gamepadLow : defaultGamepad.x;
        float high = customPad ? fx.gamepadHigh : defaultGamepad.y;
        float padTime = sustain && sustainTime > 0f ? sustainTime : (customPad ? fx.gamepadDuration : defaultGamepad.z);

        if ((low > 0f || high > 0f) && padTime > 0f) PuzzleFeedback.Rumble(low, high, padTime);
    }

    private static void Shake(CinematicFx fx)
    {
        if (fx.impulse != null) fx.impulse.GenerateImpulse(fx.impulseForce);
        else CombatFeedback.ShakeAnyMode(fx.impulseForce);
    }

    private IEnumerator SustainShake(CinematicFx fx, float duration)
    {
        float elapsed = 0f;

        while (elapsed < duration)
        {
            yield return new WaitForSeconds(rumbleShakeInterval);
            elapsed += rumbleShakeInterval;
            Shake(fx);
        }

        shakeRoutine = null;
    }

    private void StopSustainedShake()
    {
        if (shakeRoutine != null) StopCoroutine(shakeRoutine);
        shakeRoutine = null;
    }

    // =========================
    // DIALOGUE
    // =========================

    private IEnumerator PlayDialogue()
    {
        DialogueContent content = dialogueAsset != null ? dialogueAsset.content : inlineDialogue;

        if (content == null || content.IsEmpty) yield break;

        if (DialogueSystem.Instance == null)
        {
            Debug.LogError("[IntroFallCinematic] No DialogueSystem in the loaded scenes.", this);
            yield break;
        }

        bool done = false;

        if (!DialogueSystem.Instance.Play(content, () => done = true)) yield break;

        while (!done) yield return null;
    }

    // =========================
    // SAVE
    // =========================

    private void SaveEventState()
    {
        if (Event_Manager.Instance == null || eventData == null)
        {
            Debug.LogWarning("[IntroFallCinematic] Could not save: missing Event_Manager or WorldEvent_Data.", this);
            return;
        }

        Event_Manager.Instance.SaveState(eventData, true);
    }

    private void Abort()
    {
        if (routine != null) StopCoroutine(routine);
        routine = null;
        StopSustainedShake();

        if (DialogueSystem.Instance != null && DialogueSystem.Instance.IsPlaying)
        {
            DialogueSystem.Instance.Stop();
        }

        if (player != null)
        {
            SetPlayerVisible(true);
            SetAnimatorBool(fallingBool, false);

            if (isAirborne)
            {
                SetPlayerPosition(landingPosition);
                EndScriptedMotion();
                isAirborne = false;
            }
        }

        ReleaseIntroCamera();
        SetCutsceneMode(false);

        if (screenBlack) SetBlack(false);

        isPlaying = false;
        // Not saved: an interrupted intro plays again next time.
    }
}