using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

// Plays a DialogueContent line by line:
// panel background, speaker portrait + name, typewriter text, voice, and camera events.
//
// Usage:
//   DialogueSystem.Instance.Play(dialogueAsset, () => Debug.Log("done"));
//   DialogueSystem.Instance.Play(inlineContent, onFinished);
public class DialogueSystem : MonoBehaviour
{
    public static DialogueSystem Instance { get; private set; }

    public static event Action OnDialogueStarted;
    public static event Action OnDialogueEnded;
    // Raised with DialogueLine.lineEvent when a line that has one starts.
    public static event Action<string> OnLineEvent;

    [Header("References")]
    [SerializeField] private DialogueUI ui;
    [SerializeField] private AudioSource voiceSource;

    [Header("Typing")]
    [SerializeField, Min(0f)] private float defaultCharactersPerSecond = 40f;

    [Header("Voice")]
    [Tooltip("Cut the voice line when the player advances to the next line. " +
             "If off, it keeps playing until the next line's voice starts or the dialogue ends.")]
    [SerializeField] private bool stopVoiceOnAdvance = true;
    [Tooltip("Pause after a voice line ends before a line set to 'Advance When Voice Ends' moves on.")]
    [SerializeField, Min(0f)] private float delayAfterVoice = 0.3f;

    [Header("Input")]
    [Tooltip("Optional. Completes the line / goes to the next one.")]
    [SerializeField] private InputActionReference advanceAction;
    [Tooltip("Optional. Ends the whole dialogue (if the content allows it).")]
    [SerializeField] private InputActionReference skipAction;
    [Tooltip("Also accept Space / Enter / Left Click / Gamepad South to advance.")]
    [SerializeField] private bool useFallbackKeys = true;

    [Header("Game Mode")]
    [Tooltip("Switch to GameMode.Dialogue while playing and restore the previous mode after.")]
    [SerializeField] private bool manageGameMode = true;
    [Tooltip("Show and free the mouse while a dialogue plays (also inside a cutscene).")]
    [SerializeField] private bool showCursor = true;

    [Header("Debug")]
    [SerializeField] private bool debug;

    public bool IsPlaying { get; private set; }

    private DialogueContent current;
    private Action onFinished;
    private Coroutine routine;
    private CameraRequest activeCamera;
    private GameMode previousMode;
    private bool changedMode;
    private bool skipRequested;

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
        if (advanceAction != null && advanceAction.action != null) advanceAction.action.Enable();
        if (skipAction != null && skipAction.action != null) skipAction.action.Enable();
    }

    private void OnDisable()
    {
        if (IsPlaying) Finish();
    }

    // Mouse visible while a dialogue plays, also inside a Cutscene
    // (where GameModeManager hides it).
    private void Update()
    {
        if (!IsPlaying || !showCursor) return;

        if (!Cursor.visible || Cursor.lockState != CursorLockMode.None)
        {
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
        }
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // =========================
    // PUBLIC API
    // =========================

    public bool Play(Dialogue_Data data, Action onFinished = null)
    {
        return Play(data != null ? data.content : null, onFinished);
    }

    public bool Play(DialogueContent content, Action onFinished = null)
    {
        if (IsPlaying)
        {
            Debug.LogWarning("[DialogueSystem] A dialogue is already playing.", this);
            return false;
        }

        if (content == null || content.IsEmpty)
        {
            Debug.LogWarning("[DialogueSystem] Empty dialogue.", this);
            onFinished?.Invoke();
            return false;
        }

        if (ui == null)
        {
            Debug.LogError("[DialogueSystem] DialogueUI is not assigned.", this);
            onFinished?.Invoke();
            return false;
        }

        current = content;
        this.onFinished = onFinished;
        skipRequested = false;

        routine = StartCoroutine(Run());
        return true;
    }

    // Ends the dialogue now (still calls onFinished).
    public void Stop()
    {
        if (!IsPlaying) return;

        if (routine != null) StopCoroutine(routine);
        Finish();
    }

    // =========================
    // MAIN LOOP
    // =========================

    private IEnumerator Run()
    {
        IsPlaying = true;

        EnterDialogueMode();

        ui.Show();
        OnDialogueStarted?.Invoke();

        for (int i = 0; i < current.lines.Count; i++)
        {
            DialogueLine line = current.lines[i];
            if (line == null) continue;

            if (debug) Debug.Log($"[DialogueSystem] Line {i}: {line.GetSpeakerName()}: {line.GetText()}", this);

            ApplyCamera(line);

            ui.SetLine(line, current.background);

            if (!string.IsNullOrEmpty(line.lineEvent)) OnLineEvent?.Invoke(line.lineEvent);

            AudioClip voice = line.GetVoice();
            PlayVoice(voice);

            yield return TypeLine(line);
            if (skipRequested) break;

            // Don't let the press that completed the text also skip the line.
            yield return null;

            yield return WaitForNext(line, voice);
            if (skipRequested) break;

            if (stopVoiceOnAdvance && voiceSource != null) voiceSource.Stop();
        }

        routine = null;
        Finish();
    }

    private IEnumerator TypeLine(DialogueLine line)
    {
        int total = ui.CharacterCount;
        float cps = line.charactersPerSecond > 0f ? line.charactersPerSecond : defaultCharactersPerSecond;

        if (cps <= 0f || total == 0)
        {
            ui.RevealAll();
            yield break;
        }

        float shown = 0f;
        int visible = 0;

        // Skip the frame the line was opened on (that press advanced the previous line).
        yield return null;

        while (visible < total)
        {
            if (CheckSkip()) yield break;
            if (AdvancePressed()) break;

            shown += Time.deltaTime * cps;
            int next = Mathf.Min(total, Mathf.FloorToInt(shown));

            if (next != visible)
            {
                visible = next;
                ui.SetVisibleCharacters(visible);
            }

            yield return null;
        }

        ui.RevealAll();
    }

    private IEnumerator WaitForNext(DialogueLine line, AudioClip voice)
    {
        bool waitVoice = line.advanceWhenVoiceEnds && voice != null && voiceSource != null;
        bool autoTimer = line.autoAdvanceAfter > 0f;
        ui.SetContinueVisible(!waitVoice && !autoTimer);

        float timer = 0f;
        float afterVoice = 0f;

        while (true)
        {
            if (CheckSkip()) break;
            if (AdvancePressed()) break;

            // The voice line finished (don't count while the game is paused).
            if (waitVoice && Time.timeScale > 0f && !voiceSource.isPlaying)
            {
                afterVoice += Time.deltaTime;
                if (afterVoice >= delayAfterVoice) break;
            }

            if (autoTimer)
            {
                timer += Time.deltaTime;
                if (timer >= line.autoAdvanceAfter) break;
            }

            yield return null;
        }

        ui.SetContinueVisible(false);
    }

    private void Finish()
    {
        if (voiceSource != null) voiceSource.Stop();

        if (ui != null) ui.Hide();

        if (activeCamera != null && (current == null || current.releaseCameraOnEnd))
        {
            CinematicUtils.ReleaseCamera(activeCamera);
        }

        activeCamera = null;

        ExitDialogueMode();

        // Back to the current mode's cursor (hidden again if still in a cutscene).
        if (showCursor && GameModeManager.Instance != null) GameModeManager.Instance.RefreshCursor();

        IsPlaying = false;
        routine = null;
        current = null;

        OnDialogueEnded?.Invoke();

        Action callback = onFinished;
        onFinished = null;
        callback?.Invoke();
    }

    // =========================
    // CAMERA
    // =========================

    private void ApplyCamera(DialogueLine line)
    {
        switch (line.cameraAction)
        {
            case DialogueCameraAction.Play:
                {
                    CameraRequest request = CinematicUtils.CopyForCinematic(line.camera);
                    if (request == null) return;

                    ApplyTargets(request, line.cameraTarget);

                    // A new camera interrupts the previous one (cut/blend directly between them).
                    activeCamera = request;
                    CinematicUtils.PlayCamera(request);
                    break;
                }

            case DialogueCameraAction.Release:
                if (activeCamera != null)
                {
                    CinematicUtils.ReleaseCamera(activeCamera);
                    activeCamera = null;
                }
                break;
        }
    }

    private static void ApplyTargets(CameraRequest request, DialogueCameraTarget target)
    {
        if (target == DialogueCameraTarget.AsConfigured) return;

        PlayerControl player = CinematicUtils.FindPlayer();
        if (player == null)
        {
            Debug.LogWarning("[DialogueSystem] Camera wants the player as target but no player was found.");
            return;
        }

        Transform t = target == DialogueCameraTarget.PlayerHead
            ? CinematicUtils.GetHead(player) : player.transform;

        request.followTarget = t;
        request.lookAtTarget = t;

        // The line's choice wins over the request's own player targets.
        request.followPlayer = CameraPlayerTarget.None;
        request.lookAtPlayer = CameraPlayerTarget.None;
    }

    // =========================
    // AUDIO
    // =========================

    private void PlayVoice(AudioClip clip)
    {
        if (voiceSource == null) return;

        voiceSource.Stop();

        if (clip == null) return;

        voiceSource.clip = clip;
        voiceSource.Play();
    }

    // =========================
    // GAME MODE
    // =========================

    private void EnterDialogueMode()
    {
        changedMode = false;

        if (!manageGameMode || GameModeManager.Instance == null) return;

        previousMode = GameModeManager.Instance.CurrentMode;

        // Inside a cutscene the player is already locked: keep the Cutscene mode.
        if (previousMode == GameMode.Cutscene || previousMode == GameMode.Dialogue) return;

        GameModeManager.Instance.SetMode(GameMode.Dialogue);
        changedMode = true;
    }

    private void ExitDialogueMode()
    {
        if (!changedMode || GameModeManager.Instance == null) return;

        changedMode = false;

        // Only restore if nobody else changed the mode meanwhile.
        if (GameModeManager.Instance.CurrentMode == GameMode.Dialogue)
        {
            GameModeManager.Instance.SetMode(previousMode);
        }
    }

    // =========================
    // INPUT
    // =========================

    private bool AdvancePressed()
    {
        // Paused game (pause menu open): ignore input.
        if (Time.timeScale == 0f) return false;

        if (advanceAction != null && advanceAction.action != null && advanceAction.action.WasPressedThisFrame())
            return true;

        if (!useFallbackKeys) return false;

        Keyboard kb = Keyboard.current;
        if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
            return true;

        Mouse mouse = Mouse.current;
        if (mouse != null && mouse.leftButton.wasPressedThisFrame) return true;

        Gamepad pad = Gamepad.current;
        if (pad != null && pad.buttonSouth.wasPressedThisFrame) return true;

        return false;
    }

    private bool CheckSkip()
    {
        if (skipRequested) return true;
        if (current == null || !current.allowSkip) return false;
        if (Time.timeScale == 0f) return false;

        if (skipAction != null && skipAction.action != null && skipAction.action.WasPressedThisFrame())
        {
            skipRequested = true;
        }

        return skipRequested;
    }
}
