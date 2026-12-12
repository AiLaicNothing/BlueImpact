using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Unity.Cinemachine;

public enum PuzzleResult { None, Progress, Solved, Failed }

public class PuzzleReceiver : MonoBehaviour
{
    [System.Serializable]
    public class ActivatorRequirement
    {
        [Header("Activator")]
        public MonoBehaviour activatorObject;

        [Header("Required State")]
        public bool requiredState = true;
    }

    [Header("Save System")]
    [SerializeField] private WorldEvent_Data eventData;

    public enum LogicMode { AND, OR, TOGGLE }

    [Header("Legacy Logic")]
    public LogicMode logicMode = LogicMode.AND;

    [Header("Advanced Requirements")]
    [SerializeField] private List<ActivatorRequirement> requirements = new();

    [Header("Targets")]
    [SerializeField] private List<PuzzleBase> targets = new();

    [Header("Camera - On Activation")]
    [SerializeField] private bool useCameraOnActivation = true;
    [SerializeField] private CameraRequest activationCamera;

    [Header("Fallo y Cooldown")]
    [SerializeField] private float failCooldownDuration = 3f;

    [Header("Feedback del resultado (sirve para palancas y placas)")]
    [Tooltip("Desde donde suena 'resuelto'. Vacío = junto al jugador.")]
    [SerializeField] private Transform feedbackPoint;
    [Tooltip("Progreso y error suenan junto al jugador (útil si las palancas están separadas y el receiver lejos).")]
    [SerializeField] private bool progressAtPlayer = true;
    [SerializeField] private AudioClip progressClip;   // una parte correcta (engranaje)
    [SerializeField] private AudioClip solvedClip;     // mecanismo activado
    [SerializeField] private AudioClip failClip;       // combinación incorrecta
    [SerializeField] private CinemachineImpulseSource impulseSource;
    [SerializeField] private float solvedShake = 0.8f;
    [SerializeField] private float failShake = 0.5f;
    [SerializeField] private bool gamepadRumble = true;
    [SerializeField] private bool showToasts = true;
    [SerializeField] private string solvedMessage = "¡Mecanismo activado!";
    [SerializeField] private string failMessage = "Combinación incorrecta...";
    [SerializeField] private string progressFormat = "Mecanismo {0}/{1}";

    private int _lastProgress;

    private readonly List<IActivator> _activators = new();
    private readonly List<Lever> _levers = new();
    private bool _currentState = false;

    public bool IsActive => _currentState;

    // Resultado de la ultima evaluacion
    public PuzzleResult LastResult { get; private set; } = PuzzleResult.None;
    public float FailCooldown => failCooldownDuration;

    /// <summary>Cuantas condiciones "activar" se cumplen y cuantas hay en total (para el aviso "Mecanismo 2/3").</summary>
    public void GetProgress(out int done, out int total)
    {
        done = 0;
        total = 0;

        if (requirements.Count > 0)
        {
            foreach (var req in requirements)
            {
                if (req.activatorObject == null || !req.requiredState) continue;
                total++;
                var a = req.activatorObject.GetComponent<IActivator>();
                if (a != null && a.IsActive) done++;
            }
            return;
        }

        if (logicMode == LogicMode.AND)
        {
            total = _activators.Count;
            foreach (var a in _activators)
                if (a.IsActive) done++;
        }
        else
        {
            // OR / TOGGLE: basta con uno
            total = 1;
            done = _activators.Exists(a => a.IsActive) ? 1 : 0;
        }
    }

    private void Awake()
    {
        _currentState = false;
        Debug.Log($"[PuzzleReceiver] Requirements count = {requirements.Count}");
    }

    private void Start()
    {
        RestorePuzzleState();
    }

    private void RestorePuzzleState()
    {
        if (Event_Manager.Instance == null || eventData == null)
            return;

        if (!Event_Manager.Instance.TryGetState(eventData, out WorldEvent_State saved)) return;

        _currentState = saved.completed;

        if (!_currentState) return;

        // Lock levers because the puzzle has already been solved.
        foreach (Lever lever in _levers)
        {
            if (lever != null) lever.SetCooldown(true);
        }

        // Restore the doors without playing animation or audio.
        foreach (PuzzleDoor target in targets)
        {
            if (target != null) target.RestoreState(true);
        }

        Debug.Log("[PuzzleReceiver] Completed puzzle restored.");
    }

    public void RegisterActivator(IActivator activator)
    {
        if (!_activators.Contains(activator)) _activators.Add(activator);

        if (activator is Lever lever && !_levers.Contains(lever))
        {
            _levers.Add(lever);

            // If the puzzle has already been restored as completed,
            // prevent this lever from being used again.
            if (_currentState) lever.SetCooldown(true);
        }
    }

    public static event System.Action<PuzzleReceiver> AnyPuzzleSolved;

    public void Evaluate()
    {
        bool wasSolved = _currentState;

        EvaluateInternal();

        if (!wasSolved && _currentState) AnyPuzzleSolved?.Invoke(this);

        // Ya estaba resuelto: no repetir feedback (en el modo legacy puede desactivarse)
        if (wasSolved) return;

        PlayResultFeedback(LastResult);
    }

    private void EvaluateInternal()
    {
        LastResult = PuzzleResult.Progress;

        if (_currentState && requirements.Count > 0) return;
        // ── ADVANCED REQUIREMENTS ──────────────────────────────────────────
        if (requirements.Count > 0)
        {
            Debug.Log("[PuzzleReceiver] USING ADVANCED SYSTEM");

            bool puzzleSolved = true;

            foreach (var req in requirements)
            {
                if (req.activatorObject == null)
                {
                    Debug.LogWarning("[PuzzleReceiver] ActivatorObject NULL");
                    puzzleSolved = false;
                    break;
                }

                IActivator activator = req.activatorObject.GetComponent<IActivator>();
                if (activator == null)
                {
                    Debug.LogWarning($"[PuzzleReceiver] {req.activatorObject.name} NO implementa IActivator");
                    puzzleSolved = false;
                    break;
                }

                bool current = activator.IsActive;
                bool required = req.requiredState;

                Debug.Log($"[PuzzleReceiver] {req.activatorObject.name} -> Current={current} | Required={required}");

                if (current != required)
                {
                    // Solo falla si la palanca está ACTIVA y no debería
                    // (fallo inmediato al encender algo incorrecto)
                    if (current == true && required == false)
                    {
                        Debug.Log($"[PuzzleReceiver] FALLO INMEDIATO -> {req.activatorObject.name} activa sin ser requerida");
                        LastResult = PuzzleResult.Failed;
                        TriggerFail();
                        return;
                    }

                    puzzleSolved = false;
                    // No es fallo aún: simplemente el puzzle no está completo
                }
            }

            if (!puzzleSolved)
            {
                Debug.Log("[PuzzleReceiver] Puzzle incompleto (sin fallo)");
                return;
            }

            // Todas las condiciones se cumplen → resolver
            ResolvePuzzle();
        }

        // ── LEGACY SYSTEM ─────────────────────────────────────────────────
        else
        {
            Debug.Log("[PuzzleReceiver] USING LEGACY SYSTEM");
            if(logicMode == LogicMode.TOGGLE)
            {
                foreach(var target in targets)
                {
                    if(target is PuzzleDoor door)
                    {
                        door.Toggle();
                    }
                }
                LastResult = PuzzleResult.Solved;   // cada palanca mueve la puerta: feedback de mecanismo
                TriggerCamera();
                return;
            }
            bool shouldBeActive = logicMode switch
            {
                LogicMode.AND => _activators.TrueForAll(a => a.IsActive),
                LogicMode.OR => _activators.Exists(a => a.IsActive),
                _ => false
            };

            if (shouldBeActive == _currentState) return;

            _currentState = shouldBeActive;
            ApplyTargets();

            if (_currentState)
            {
                LastResult = PuzzleResult.Solved;
                TriggerCamera();
            }
        }
    }

    // ── RESOLVER PUZZLE ───────────────────────────────────────────────────

    private void ResolvePuzzle()
    {
        if (_currentState) return;

        _currentState = true;
        LastResult = PuzzleResult.Solved;

        Debug.Log("[PuzzleReceiver] Puzzle solved!");

        // Lock all levers.
        foreach (Lever lever in _levers)
        {
            if (lever != null) lever.SetCooldown(true);
        }

        // Activate all targets normally.
        ApplyTargets();

        // Play the camera event.
        TriggerCamera();

        // Save completion in Event_Manager.
        if (Event_Manager.Instance != null && eventData != null)
        {
            Event_Manager.Instance.SaveState(eventData, true);
        }
    }

    // ── FALLO ─────────────────────────────────────────────────────────────

    private void TriggerFail()
    {
        Debug.Log($"[PuzzleReceiver] Fail → reseteando palancas. Cooldown: {failCooldownDuration}s");
        StartCoroutine(FailRoutine());
    }

    // ── FEEDBACK ──────────────────────────────────────────────────────────

    private Vector3 GetPlayerPosition()
    {
        var spawn = PlayerSpawn_Manager.Instance;
        if (spawn != null && spawn.CurrentPlayerControl != null)
            return spawn.CurrentPlayerControl.transform.position;
        if (Camera.main != null) return Camera.main.transform.position;
        return transform.position;
    }

    private void PlayResultFeedback(PuzzleResult result)
    {
        Vector3 playerPos = GetPlayerPosition();
        Vector3 solvedPos = feedbackPoint != null ? feedbackPoint.position : playerPos;
        Vector3 pos = progressAtPlayer ? playerPos : solvedPos;

        switch (result)
        {
            case PuzzleResult.Solved:
                _lastProgress = 0;
                PuzzleFeedback.Play(solvedClip, solvedPos);
                PuzzleFeedback.Shake(impulseSource, solvedShake);
                if (gamepadRumble) PuzzleFeedback.Rumble(0.8f, 0.6f, 0.4f);
                if (showToasts) PuzzleFeedback.Toast(solvedMessage);
                break;

            case PuzzleResult.Failed:
                _lastProgress = 0;
                PuzzleFeedback.Play(failClip, pos);
                PuzzleFeedback.Shake(impulseSource, failShake);
                if (gamepadRumble) PuzzleFeedback.Rumble(1f, 0.2f, 0.3f);
                if (showToasts) PuzzleFeedback.Toast(failMessage);
                break;

            case PuzzleResult.Progress:
                GetProgress(out int done, out int total);

                // Solo cuando avanza (no al quitar una placa o bajar una palanca)
                if (done > _lastProgress)
                {
                    PuzzleFeedback.Play(progressClip, pos);
                    if (showToasts && total > 1) PuzzleFeedback.Toast(string.Format(progressFormat, done, total));
                }
                _lastProgress = done;
                break;
        }
    }

    private IEnumerator FailRoutine()
    {
        // 1. Bloquear todas las palancas
        foreach (var lever in _levers)
            lever.SetCooldown(true);

        // 2. Resetear estado visual y lógico de cada palanca
        foreach (var lever in _levers)
        {
            lever.FlashFail(failCooldownDuration);
            lever.ResetState();
        }

        // 3. Esperar cooldown
        yield return new WaitForSeconds(failCooldownDuration);

        // 4. Desbloquear
        foreach (var lever in _levers)
            lever.SetCooldown(false);

        Debug.Log("[PuzzleReceiver] Cooldown terminado. Palancas disponibles.");
    }

    // ── HELPERS ───────────────────────────────────────────────────────────

    private void ApplyTargets()
    {
        foreach (var target in targets)
        {
            if (target == null) { Debug.LogWarning("[PuzzleReceiver] Target NULL"); continue; }

            if (_currentState) target.Activate();
            else target.Deactivate();
        }
    }

    private void TriggerCamera()
    {
        if (!useCameraOnActivation) return;

        if (activationCamera == null)
        {
            Debug.LogWarning("[PuzzleReceiver] Activation camera asignada pero NULL");
            return;
        }

        if (CameraEventRelay.Instance != null)
        {
            CameraEventRelay.Instance.Play(activationCamera);
            Debug.Log("[PuzzleReceiver] Camera played");
        }
    }

    public void SetStateDirectly(bool active)
    {
        _currentState = active;
        ApplyTargets();
        Debug.Log($"[PuzzleReceiver] Estado restaurado: {_currentState}");
    }
}