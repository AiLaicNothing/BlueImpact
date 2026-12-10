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
        [Tooltip("Optional camera shake (Cinemachine Impulse Source).")]
        public CinemachineImpulseSource impulse;
        public float impulseForce = 1f;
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
    [Tooltip("Make the intro camera look at the player while it falls.")]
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
    [SerializeField, Min(0.05f)] private float fallDuration = 1.2f;
    [Tooltip("0 = top, 1 = ground. Default eases in like gravity.")]
    [SerializeField]
    private AnimationCurve fallCurve = new(new Keyframe(0f, 0f, 0f, 0f), new Keyframe(1f, 1f, 2f, 2f));
    [Tooltip("Hide the player until the fall starts, so it is not visible in the sky during the rumble.")]
    [SerializeField] private bool hidePlayerUntilFall = true;
    [Tooltip("Animator Bool set while falling.")]
    [SerializeField] private string fallingBool = "Falling";
    [Tooltip("Optional Animator Trigger fired on impact (e.g. a landing / get-up animation). Ignored if missing.")]
    [SerializeField] private string landTrigger = "Land";

    [Header("FX")]
    [SerializeField] private CinematicFx rumble = new();
    [SerializeField] private CinematicFx impact = new();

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
    [SerializeField] private bool debug;

    private PlayerControl player;
    private Rigidbody playerRb;
    private RigidbodyInterpolation previousInterpolation;
    private readonly List<Renderer> hiddenRenderers = new();
    private CameraRequest activeCamera;
    private Coroutine routine;
    private Vector3 landingPosition;
    private bool isAirborne;
    private bool screenBlack;
    private bool isPlaying;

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

        landingPosition = player.transform.position;
        BeginScriptedMotion();
        isAirborne = true;
        SetPlayerPosition(landingPosition + Vector3.up * fallHeight);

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
        PlayFx(rumble);
        if (rumbleDuration > 0f) yield return new WaitForSeconds(rumbleDuration);

        // STEP 4: Fall.
        if (hidePlayerUntilFall) SetPlayerVisible(true);
        SetAnimatorBool(fallingBool, true);

        yield return Fall();

        // STEP 5: Impact.
        SetAnimatorBool(fallingBool, false);
        SetAnimatorTrigger(landTrigger);
        EndScriptedMotion();
        isAirborne = false;
        PlayFx(impact);
        onPlayerLanded?.Invoke();

        if (holdAfterLanding > 0f) yield return new WaitForSeconds(holdAfterLanding);

        // STEP 6: Camera back to gameplay.
        ReleaseIntroCamera();
        if (delayAfterCameraReturn > 0f) yield return new WaitForSeconds(delayAfterCameraReturn);

        // STEP 7: Dialogue (DialogueSystem keeps the Cutscene mode while it plays).
        yield return PlayDialogue();
        if (delayAfterDialogue > 0f) yield return new WaitForSeconds(delayAfterDialogue);

        // STEP 8: Gameplay, save, tutorial.
        SetCutsceneMode(false);

        isPlaying = false;
        routine = null;
        SaveEventState();

        onCinematicFinished?.Invoke();

        if (tutorialPopUp != null) tutorialPopUp.Show();

        if (debug) Debug.Log("[IntroFallCinematic] Finished and saved.", this);
    }

    private IEnumerator Fall()
    {
        Vector3 top = landingPosition + Vector3.up * fallHeight;
        float t = 0f;

        while (t < fallDuration)
        {
            t += Time.deltaTime;

            float k = fallCurve != null && fallCurve.length > 0
                ? fallCurve.Evaluate(Mathf.Clamp01(t / fallDuration))
                : Mathf.Clamp01(t / fallDuration);

            SetPlayerPosition(Vector3.LerpUnclamped(top, landingPosition, k));
            yield return null;
        }

        SetPlayerPosition(landingPosition);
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

        if (lookAtPlayer) activeCamera.lookAtTarget = player.transform;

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

    private void PlayFx(CinematicFx fx)
    {
        if (fx == null) return;

        Vector3 position = (fx.point != null ? fx.point.position : landingPosition) + fx.offset;
        Quaternion rotation = fx.point != null ? fx.point.rotation : Quaternion.identity;

        if (fx.vfxPrefab != null)
        {
            GameObject vfx = Instantiate(fx.vfxPrefab, position, rotation);
            if (fx.vfxLifetime > 0f) Destroy(vfx, fx.vfxLifetime);
        }

        if (fx.sfx != null) AudioSource.PlayClipAtPoint(fx.sfx, position, fx.volume);

        if (fx.impulse != null) fx.impulse.GenerateImpulse(fx.impulseForce);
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
