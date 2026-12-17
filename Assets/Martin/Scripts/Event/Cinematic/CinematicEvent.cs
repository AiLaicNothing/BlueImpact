using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Serialization;

// One-time cinematic fired by a trigger zone:
//  1. Player enters -> GameMode.Cutscene (input locked)
//  2. Camera moves to the player's face
//  3. Player plays the cough animation
//  4. Dialogue plays
//  5. Back to gameplay, completion saved in WorldEvent_Data so it never fires again
public class CinematicEvent : MonoBehaviour
{
    [Header("Save")]
    [Tooltip("Unique event data. Once completed, the cinematic never plays again.")]
    [SerializeField] private WorldEvent_Data eventData;
    [Tooltip("Disable the trigger collider once the cinematic is completed.")]
    [SerializeField] private bool disableTriggerWhenCompleted = true;

    [Header("Trigger")]
    [SerializeField] private string playerTag = "Player";

    [Header("Timing")]
    [Tooltip("Small pause after locking input so the player settles into Idle.")]
    [SerializeField, Min(0f)] private float delayBeforeCamera = 0.25f;
    [Tooltip("Extra wait after the camera blend finished, before coughing / dialogue.")]
    [SerializeField, Min(0f)] private float holdBeforeCough = 0.2f;
    [Tooltip("Wait after the dialogue before returning control.")]
    [SerializeField, Min(0f)] private float delayAfterDialogue = 0.3f;

    [Header("Camera")]
    [Tooltip("ON: the camera frames the player's face (and the player coughs).\n" +
             "OFF: the camera is used exactly as set up in its CameraRequest, to show other things " +
             "(no auto placement, no head Follow/LookAt, no cough).")]
    [SerializeField] private bool facePlayer = true;
    [Tooltip("Camera used by the cinematic. Hold Until Released is forced on.")]
    [FormerlySerializedAs("faceCamera")]
    [SerializeField] private CameraRequest cinematicCamera;

    [Header("Face Camera (only when Face Player is ON)")]
    [Tooltip("Place the camera in front of the player's face by code. " +
             "Use a CinemachineCamera with Position/Rotation Control = None. " +
             "If off, Follow/LookAt are set to the head and the camera's own components frame it.")]
    [SerializeField] private bool autoPlaceFaceCamera = true;
    [SerializeField] private float faceDistance = 1.2f;
    [SerializeField] private float faceHeightOffset = 0.05f;
    [Tooltip("Positive = camera moves to the player's right (3/4 shot).")]
    [SerializeField] private float faceSideOffset = 0.3f;
    [Tooltip("Used when the rig is not Humanoid: first child whose name contains this.")]
    [SerializeField] private string headBoneName = "Head";

    [Header("Cough (only when Face Player is ON)")]
    [Tooltip("Trigger parameter in the player's Animator Controller.")]
    [SerializeField] private string coughTrigger = "Cough";
    [Tooltip("How long to wait for the cough animation before the dialogue starts.")]
    [SerializeField, Min(0f)] private float coughDuration = 1.8f;
    [SerializeField] private AudioClip coughSfx;
    [Tooltip("Optional. If empty the clip plays at the player's head position.")]
    [SerializeField] private AudioSource sfxSource;

    [Header("Dialogue")]
    [Tooltip("If assigned, used instead of the inline dialogue.")]
    [SerializeField] private Dialogue_Data dialogueAsset;
    [Tooltip("Inline dialogue: here you can drag scene cameras directly into each line.")]
    [SerializeField] private DialogueContent inlineDialogue = new();

    [Header("Events")]
    [SerializeField] private UnityEvent onCinematicStarted;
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

        if (trigger == null)
        {
            Debug.LogError("[CinematicEvent] Needs a Collider (Box Collider, Is Trigger) on the same object.", this);
            enabled = false;
            return;
        }

        trigger.isTrigger = true;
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
            Debug.LogWarning("[CinematicEvent] No WorldEvent_Data: it will replay every time the scene loads.", this);
        }

        if (isCompleted)
        {
            if (disableTriggerWhenCompleted && trigger != null) trigger.enabled = false;
            onRestoreCompleted?.Invoke();
        }

        if (debug) Debug.Log($"[CinematicEvent] Restored. Completed: {isCompleted}", this);
    }

    private void SaveEventState()
    {
        if (Event_Manager.Instance == null || eventData == null)
        {
            Debug.LogWarning("[CinematicEvent] Could not save: missing Event_Manager or WorldEvent_Data.", this);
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
        if (player == null) player = CinematicUtils.FindPlayer();

        if (player == null)
        {
            Debug.LogWarning("[CinematicEvent] Player tag entered but no PlayerControl was found.", this);
            return;
        }

        Play();
    }

    // Can also be called from a UnityEvent / other script.
    public void Play()
    {
        if (isPlaying || isCompleted) return;

        if (player == null) player = CinematicUtils.FindPlayer();

        if (player == null)
        {
            Debug.LogWarning("[CinematicEvent] Cannot play: no player found.", this);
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
        if (debug) Debug.Log($"[CinematicEvent] Started. Face Player: {facePlayer}", this);

        // STEP 1: Cutscene mode -> PlayerControl locks itself (input, rigidbody, idle).
        SetCutsceneMode(true);
        onCinematicStarted?.Invoke();

        if (delayBeforeCamera > 0f) yield return new WaitForSeconds(delayBeforeCamera);

        // STEP 2: Camera -> player's face, or whatever the CameraRequest shows.
        Transform head = facePlayer ? CinematicUtils.GetHead(player, headBoneName) : null;

        if (facePlayer) PlayFaceCamera(head);
        else PlayOtherCamera();

        float blend = CinematicUtils.BlendInTime(activeCamera);
        if (blend + holdBeforeCough > 0f) yield return new WaitForSeconds(blend + holdBeforeCough);

        // STEP 3: Cough (only when showing the player's face).
        if (facePlayer)
        {
            PlayCough(head);
            if (coughDuration > 0f) yield return new WaitForSeconds(coughDuration);
        }

        // STEP 4: Dialogue.
        yield return PlayDialogue();

        if (delayAfterDialogue > 0f) yield return new WaitForSeconds(delayAfterDialogue);

        // STEP 5: Back to gameplay.
        ReleaseCamera();
        SetCutsceneMode(false);

        // STEP 6: Save so it never plays again.
        isCompleted = true;
        isPlaying = false;
        routine = null;
        SaveEventState();

        if (disableTriggerWhenCompleted && trigger != null) trigger.enabled = false;

        onCinematicFinished?.Invoke();

        if (debug) Debug.Log("[CinematicEvent] Finished and saved.", this);
    }

    // =========================
    // CAMERA
    // =========================

    private void PlayFaceCamera(Transform head)
    {
        activeCamera = CinematicUtils.CopyForCinematic(cinematicCamera);
        if (activeCamera == null) return;

        if (activeCamera.camera == null && autoPlaceFaceCamera)
        {
            Debug.LogWarning("[CinematicEvent] Auto Place needs the Camera field assigned (not only Camera ID). " +
                             "Using Follow/LookAt instead.", this);
        }

        if (autoPlaceFaceCamera && activeCamera.camera != null && head != null)
        {
            Transform root = player.transform;

            Vector3 forward = Vector3.ProjectOnPlane(root.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < 0.01f) forward = root.forward;
            Vector3 right = Vector3.Cross(Vector3.up, forward);

            Vector3 focus = head.position + Vector3.up * faceHeightOffset;
            Vector3 position = focus + forward * faceDistance + right * faceSideOffset;

            activeCamera.camera.transform.SetPositionAndRotation(
                position, Quaternion.LookRotation(focus - position, Vector3.up));

            // Don't let the request override the placed transform.
            activeCamera.followTarget = null;
            activeCamera.lookAtTarget = null;
        }
        else if (head != null)
        {
            activeCamera.followTarget = head;
            activeCamera.lookAtTarget = head;
        }

        CinematicUtils.PlayCamera(activeCamera);
    }

    // Uses the CameraRequest exactly as configured (its own position, Follow and LookAt).
    private void PlayOtherCamera()
    {
        activeCamera = CinematicUtils.CopyForCinematic(cinematicCamera);

        if (activeCamera == null)
        {
            Debug.LogWarning("[CinematicEvent] Face Player is OFF but no Cinematic Camera is assigned: " +
                             "the gameplay camera stays active.", this);
            return;
        }

        CinematicUtils.PlayCamera(activeCamera);
    }

    private void ReleaseCamera()
    {
        if (activeCamera == null) return;

        CinematicUtils.ReleaseCamera(activeCamera);
        activeCamera = null;
    }

    // =========================
    // COUGH / DIALOGUE
    // =========================

    private void PlayCough(Transform head)
    {
        Animator anim = player != null ? player.Anim : null;

        if (CinematicUtils.HasParameter(anim, coughTrigger, AnimatorControllerParameterType.Trigger))
        {
            anim.SetTrigger(coughTrigger);
        }
        else if (!string.IsNullOrEmpty(coughTrigger))
        {
            Debug.LogWarning($"[CinematicEvent] Player Animator has no Trigger '{coughTrigger}'.", this);
        }

        if (coughSfx == null) return;

        if (sfxSource != null) sfxSource.PlayOneShot(coughSfx);
        else AudioSource.PlayClipAtPoint(coughSfx, head != null ? head.position : transform.position);
    }

    private IEnumerator PlayDialogue()
    {
        DialogueContent content = dialogueAsset != null ? dialogueAsset.content : inlineDialogue;

        if (content == null || content.IsEmpty) yield break;

        if (DialogueSystem.Instance == null)
        {
            Debug.LogError("[CinematicEvent] No DialogueSystem in the loaded scenes.", this);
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

        ReleaseCamera();
        SetCutsceneMode(false);

        isPlaying = false;

        // Not saved: an interrupted cinematic plays again next time.
    }
}