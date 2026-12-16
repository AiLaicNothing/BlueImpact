using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Video;

/// <summary>
/// Knight statue cinematic.
/// Player enters the trigger ->
///   [HasInitialDialogue] dialogue ->
///   camera change (blend / cut, or fade to black) and wait until it arrives ->
///   VFX, wait until it ends ->
///   fade to black -> video clip -> fade to black when the clip ends ->
///   [HasEndDialogue] dialogue ->
///   back to gameplay (saved, plays once).
/// Needs a Collider (Is Trigger) on the same object.
/// </summary>
[RequireComponent(typeof(Collider))]
public class KnightStatue_CinematicEvent : MonoBehaviour
{
    public enum CameraTransition
    {
        [Tooltip("Uses the Camera Request's Blend In (Cut = instant). Waits for the blend time.")]
        Blend,
        [Tooltip("Fade to black, cut to the camera, fade back in.")]
        FadeToBlack
    }

    [Header("Activation")]
    [SerializeField] private string playerTag = "Player";
    [Tooltip("Unique event data. Once completed, the cinematic never plays again.")]
    [SerializeField] private WorldEvent_Data eventData;
    [SerializeField] private bool disableTriggerWhenCompleted = true;

    [Header("Initial Dialogue (before the camera change)")]
    [SerializeField] private bool HasInitialDialogue;
    [Tooltip("If assigned, used instead of the inline dialogue.")]
    [SerializeField] private Dialogue_Data initialDialogueAsset;
    [SerializeField] private DialogueContent initialInlineDialogue = new();
    [SerializeField, Min(0f)] private float delayAfterInitialDialogue = 0.3f;

    [Header("Camera")]
    [Tooltip("Camera that films the statue. Hold Until Released is forced on.")]
    [SerializeField] private CameraRequest statueCamera;
    [SerializeField] private CameraTransition cameraTransition = CameraTransition.Blend;
    [Tooltip("Only for FadeToBlack. 0 = FadeUI's default.")]
    [SerializeField, Min(0f)] private float cameraFadeDuration = 0.5f;
    [Tooltip("Extra wait once the camera has arrived, before the VFX.")]
    [SerializeField, Min(0f)] private float holdBeforeVfx = 0.3f;

    [Header("VFX")]
    [Tooltip("Object enabled when the VFX starts (e.g. a child with Particle Systems). Leave it disabled in the scene.")]
    [SerializeField] private GameObject vfxObject;
    [Tooltip("Optional. If set, waits until it (and its children) are no longer alive. " +
             "Its Stop Action / Looping must allow it to end.")]
    [SerializeField] private ParticleSystem vfxParticles;
    [Tooltip("Fixed VFX duration. Used when there is no Particle System, or as a max time (0 = no max).")]
    [SerializeField, Min(0f)] private float vfxDuration = 3f;
    [SerializeField] private AudioClip vfxSfx;
    [SerializeField, Range(0f, 1f)] private float vfxSfxVolume = 1f;
    [SerializeField] private bool disableVfxWhenDone = true;
    [SerializeField, Min(0f)] private float holdAfterVfx = 0.3f;

    [Header("Video (played by CinematicVideoUI in the Persistent scene)")]
    [Tooltip("The clip asset. Only the clip lives here; the player and canvas are in the Persistent scene.")]
    [SerializeField] private VideoClip videoClip;
    [Tooltip("Crossfade from the game into the video.")]
    [SerializeField, Min(0f)] private float videoCrossfadeIn = 1f;
    [Tooltip("Crossfade from the video back to the game when the clip ends.")]
    [SerializeField, Min(0f)] private float videoCrossfadeOut = 1f;
    [Tooltip("When the clip ends, cut back to the gameplay camera behind the video, so the crossfade " +
             "out reveals the player. Off = the end dialogue is shown with the statue camera.")]
    [SerializeField] private bool releaseCameraAfterVideo = true;

    [Header("End Dialogue (after the video)")]
    [SerializeField] private bool HasEndDialogue;
    [Tooltip("If assigned, used instead of the inline dialogue.")]
    [SerializeField] private Dialogue_Data endDialogueAsset;
    [SerializeField] private DialogueContent endInlineDialogue = new();
    [SerializeField, Min(0f)] private float delayAfterEndDialogue = 0.2f;

    [Header("Events")]
    [SerializeField] private UnityEvent onCinematicStarted;
    [SerializeField] private UnityEvent onVfxStarted;
    [SerializeField] private UnityEvent onVideoFinished;
    [SerializeField] private UnityEvent onCinematicFinished;
    [Tooltip("Called on load when the cinematic was already completed (restore world state).")]
    [SerializeField] private UnityEvent onRestoreCompleted;

    [Header("Debug")]
    [SerializeField] private bool debug;

    private Collider trigger;
    private PlayerControl player;
    private CameraRequest activeCamera;
    private Coroutine routine;
    private bool isPlaying;
    private bool isCompleted;
    private bool screenBlack;

    public bool IsPlaying => isPlaying;

    // =========================
    // LIFECYCLE
    // =========================

    private void Reset()
    {
        Collider c = GetComponent<Collider>();
        if (c != null) c.isTrigger = true;
    }

    private void Awake()
    {
        trigger = GetComponent<Collider>();
        trigger.isTrigger = true;

        if (vfxObject != null) vfxObject.SetActive(false);
    }

    private void Start()
    {
        RestoreEventState();
    }

    private void OnDisable()
    {
        // Zone unloaded mid-cinematic: give control back, it can replay later.
        if (isPlaying) Abort();
    }

    // =========================
    // SAVE SYSTEM
    // =========================

    private void RestoreEventState()
    {
        isCompleted = Event_Manager.Instance != null && eventData != null &&
                      Event_Manager.Instance.IsCompleted(eventData);

        if (eventData == null)
        {
            Debug.LogWarning("[KnightStatueCinematic] No WorldEvent_Data: it will replay every time the scene loads.", this);
        }

        if (isCompleted)
        {
            if (disableTriggerWhenCompleted) trigger.enabled = false;
            onRestoreCompleted?.Invoke();
        }

        if (debug) Debug.Log($"[KnightStatueCinematic] Restored. Completed: {isCompleted}", this);
    }

    private void SaveEventState()
    {
        if (Event_Manager.Instance == null || eventData == null)
        {
            Debug.LogWarning("[KnightStatueCinematic] Could not save: missing Event_Manager or WorldEvent_Data.", this);
            return;
        }

        Event_Manager.Instance.SaveState(eventData, true);
    }

    // =========================
    // ACTIVATION
    // =========================

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag(playerTag)) return;
        if (isPlaying || isCompleted) return;

        // Double check against the save (another instance may have completed it).
        if (Event_Manager.Instance != null && eventData != null && Event_Manager.Instance.IsCompleted(eventData))
        {
            isCompleted = true;
            return;
        }

        player = other.GetComponentInParent<PlayerControl>();
        Play();
    }

    // Can also be called from a UnityEvent / other script.
    public void Play()
    {
        if (isPlaying || isCompleted) return;

        if (player == null) player = CinematicUtils.FindPlayer();

        if (player == null)
        {
            Debug.LogWarning("[KnightStatueCinematic] Cannot play: no player found.", this);
            return;
        }

        isPlaying = true;
        routine = StartCoroutine(Sequence());
    }

    // =========================
    // SEQUENCE
    // =========================

    private IEnumerator Sequence()
    {
        Log("Started.");

        // STEP 1: Cutscene mode -> the player locks itself.
        SetCutsceneMode(true);
        onCinematicStarted?.Invoke();

        // STEP 2: Initial dialogue (before the camera change).
        if (HasInitialDialogue)
        {
            Log("Initial dialogue.");
            yield return PlayDialogue(initialDialogueAsset, initialInlineDialogue);
            // DialogueSystem (Manage Game Mode) puts the game back in Gameplay when it ends:
            // lock the player again for the rest of the cinematic.
            SetCutsceneMode(true);

            if (delayAfterInitialDialogue > 0f) yield return new WaitForSeconds(delayAfterInitialDialogue);
        }

        // STEP 3: Camera change, wait until it has reached its position.
        Log($"Camera ({cameraTransition}).");
        yield return ChangeCamera();
        if (holdBeforeVfx > 0f) yield return new WaitForSeconds(holdBeforeVfx);

        // STEP 4: VFX, wait until it ends.
        Log("VFX.");
        yield return PlayVfx();
        if (holdAfterVfx > 0f) yield return new WaitForSeconds(holdAfterVfx);

        // STEP 5: Crossfade into the video -> play -> crossfade back out when it ends.
        Log("Video.");
        yield return PlayVideo();
        onVideoFinished?.Invoke();

        // STEP 6: End dialogue.
        if (HasEndDialogue)
        {
            Log("End dialogue.");
            yield return PlayDialogue(endDialogueAsset, endInlineDialogue);
            if (delayAfterEndDialogue > 0f) yield return new WaitForSeconds(delayAfterEndDialogue);
        }

        // STEP 7: Back to gameplay.
        ReleaseStatueCamera(cut: false);
        SetCutsceneMode(false);

        // STEP 8: Save so it never plays again.
        isCompleted = true;
        isPlaying = false;
        routine = null;
        SaveEventState();

        if (disableTriggerWhenCompleted) trigger.enabled = false;

        onCinematicFinished?.Invoke();
        Log("Finished and saved.");
    }

    // =========================
    // CAMERA
    // =========================

    private IEnumerator ChangeCamera()
    {
        activeCamera = CinematicUtils.CopyForCinematic(statueCamera);

        if (activeCamera == null)
        {
            Debug.LogWarning("[KnightStatueCinematic] No Statue Camera assigned, skipping camera change.", this);
            yield break;
        }

        if (cameraTransition == CameraTransition.FadeToBlack)
        {
            yield return FadeToBlack(cameraFadeDuration);

            // Cut while the screen is black.
            activeCamera.overrideBlendIn = true;
            activeCamera.blendIn = new Unity.Cinemachine.CinemachineBlendDefinition(
                Unity.Cinemachine.CinemachineBlendDefinition.Styles.Cut, 0f);

            CinematicUtils.PlayCamera(activeCamera);

            // Give Cinemachine a frame to switch before revealing.
            yield return null;
            yield return null;

            yield return FadeFromBlack(cameraFadeDuration);
        }
        else
        {
            CinematicUtils.PlayCamera(activeCamera);

            // 0 when the blend is a Cut.
            float blend = CinematicUtils.BlendInTime(activeCamera);

            if (blend > 0f) yield return new WaitForSeconds(blend);
            else yield return null;
        }
    }

    private void ReleaseStatueCamera(bool cut)
    {
        if (activeCamera == null) return;

        if (cut)
        {
            activeCamera.overrideBlendOut = true;
            activeCamera.blendOut = new Unity.Cinemachine.CinemachineBlendDefinition(
                Unity.Cinemachine.CinemachineBlendDefinition.Styles.Cut, 0f);
        }

        CinematicUtils.ReleaseCamera(activeCamera);
        activeCamera = null;
    }

    // =========================
    // VFX
    // =========================

    private IEnumerator PlayVfx()
    {
        if (vfxObject == null && vfxParticles == null) yield break;

        if (vfxObject != null) vfxObject.SetActive(true);

        if (vfxParticles != null)
        {
            vfxParticles.Clear(true);
            vfxParticles.Play(true);
        }

        if (vfxSfx != null)
        {
            Vector3 pos = vfxObject != null ? vfxObject.transform.position : transform.position;
            AudioSource.PlayClipAtPoint(vfxSfx, pos, vfxSfxVolume);
        }

        onVfxStarted?.Invoke();

        float elapsed = 0f;

        if (vfxParticles != null)
        {
            // Wait until every particle (children included) is dead, or the max time.
            yield return null;

            while (vfxParticles != null && vfxParticles.IsAlive(true))
            {
                elapsed += Time.deltaTime;
                if (vfxDuration > 0f && elapsed >= vfxDuration) break;
                yield return null;
            }
        }
        else if (vfxDuration > 0f)
        {
            yield return new WaitForSeconds(vfxDuration);
        }

        if (disableVfxWhenDone && vfxObject != null) vfxObject.SetActive(false);
    }

    // =========================
    // VIDEO
    // =========================

    private IEnumerator PlayVideo()
    {
        if (videoClip == null)
        {
            Debug.LogWarning("[KnightStatueCinematic] No VideoClip assigned, skipping video.", this);
            if (releaseCameraAfterVideo) ReleaseStatueCamera(cut: false);
            yield break;
        }

        if (CinematicVideo_UI.Instance == null)
        {
            Debug.LogError("[KnightStatueCinematic] No CinematicVideoUI in the Persistent scene.", this);
            if (releaseCameraAfterVideo) ReleaseStatueCamera(cut: false);
            yield break;
        }

        // The camera cut happens while the video still covers the screen,
        // so the crossfade out reveals the gameplay camera directly.
        yield return CinematicVideo_UI.Instance.Play(videoClip, videoCrossfadeIn, videoCrossfadeOut,
            onEnded: () =>
            {
                if (releaseCameraAfterVideo) ReleaseStatueCamera(cut: true);
            });
    }

    private void StopVideo()
    {
        if (CinematicVideo_UI.Instance != null && CinematicVideo_UI.Instance.IsPlaying)
        {
            CinematicVideo_UI.Instance.Stop();
        }
    }

    // =========================
    // FADES (FadeUI: FadeOut = to black, FadeIn = from black)
    // =========================

    private IEnumerator FadeToBlack(float duration)
    {
        if (screenBlack) yield break;
        screenBlack = true;

        if (FadeUI.Instance == null)
        {
            Debug.LogWarning("[KnightStatueCinematic] No FadeUI in the loaded scenes.", this);
            yield break;
        }

        // FadeUI has no FadeOut(duration), so the curve is done here.
        if (duration <= 0f)
        {
            yield return FadeUI.Instance.FadeOut();
            yield break;
        }

        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            FadeUI.Instance.SetAlpha(elapsed / duration);
            yield return null;
        }

        FadeUI.Instance.SetAlpha(1f);
    }

    private IEnumerator FadeFromBlack(float duration)
    {
        if (!screenBlack) yield break;
        screenBlack = false;

        if (FadeUI.Instance == null) yield break;

        if (duration > 0f) yield return FadeUI.Instance.FadeIn(duration);
        else yield return FadeUI.Instance.FadeIn();
    }

    // =========================
    // DIALOGUE
    // =========================

    private IEnumerator PlayDialogue(Dialogue_Data asset, DialogueContent inline)
    {
        DialogueContent content = asset != null ? asset.content : inline;

        if (content == null || content.IsEmpty)
        {
            Debug.LogWarning("[KnightStatueCinematic] Dialogue enabled but empty.", this);
            yield break;
        }

        if (DialogueSystem.Instance == null)
        {
            Debug.LogError("[KnightStatueCinematic] No DialogueSystem in the loaded scenes.", this);
            yield break;
        }

        bool done = false;

        if (!DialogueSystem.Instance.Play(content, () => done = true)) yield break;

        while (!done) yield return null;
    }

    // =========================
    // HELPERS
    // =========================

    private void SetCutsceneMode(bool cutscene)
    {
        if (GameModeManager.Instance != null)
        {
            GameModeManager.Instance.SetMode(cutscene ? GameMode.Cutscene : GameMode.Gameplay);
        }

        if (player != null) player.MutePlayerAudio(cutscene);
    }

    private void Abort()
    {
        if (routine != null) StopCoroutine(routine);
        routine = null;

        if (DialogueSystem.Instance != null && DialogueSystem.Instance.IsPlaying)
        {
            DialogueSystem.Instance.Stop();
        }

        StopVideo();
        if (vfxObject != null) vfxObject.SetActive(false);

        ReleaseStatueCamera(cut: true);
        SetCutsceneMode(false);

        if (screenBlack && FadeUI.Instance != null) FadeUI.Instance.SetAlpha(0f);
        screenBlack = false;

        isPlaying = false;
        // Not saved: an interrupted cinematic plays again next time.
    }

    private void Log(string msg)
    {
        if (debug) Debug.Log($"[KnightStatueCinematic] {msg}", this);
    }
}
