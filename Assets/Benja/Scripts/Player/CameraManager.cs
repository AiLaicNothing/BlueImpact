using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// Bloquea el movimiento de la cámara cuando el juego no está en Gameplay
/// (pausa, journal, inspección, popups, skills, stats, checkpoint... todo panel que use GamepadCursor).
/// </summary>
public class CameraManager : MonoBehaviour
{
    [SerializeField] private CinemachineInputAxisController inputAxisController;
    [SerializeField] private CinemachineOrbitalFollow orbitalFollow;

    private GameModeManager subscribedTo;
    private bool lastApplied = true;
    private bool hasApplied;

    private void Awake()
    {
        // Si no se asignaron en el inspector, buscarlos en este objeto o sus hijos
        if (inputAxisController == null) inputAxisController = GetComponentInChildren<CinemachineInputAxisController>(true);
        if (orbitalFollow == null) orbitalFollow = GetComponentInChildren<CinemachineOrbitalFollow>(true);
    }

    private void OnEnable()
    {
        TrySubscribe();
    }

    private void OnDisable()
    {
        if (subscribedTo != null)
        {
            subscribedTo.OnGameModeChanged -= HandleGameModeChanged;
            subscribedTo = null;
        }
    }

    private void LateUpdate()
    {
        // GameModeManager puede aparecer después (escena persistente) o cambiar de instancia
        if (subscribedTo == null || subscribedTo != GameModeManager.Instance)
            TrySubscribe();

        // Respaldo: si algún panel cambió el modo sin que nos llegara el evento, igual se respeta
        if (GameModeManager.Instance != null)
            Apply(GameModeManager.Instance.CurrentMode == GameMode.Gameplay);
    }

    private void TrySubscribe()
    {
        var gm = GameModeManager.Instance;
        if (gm == null || gm == subscribedTo) return;

        if (subscribedTo != null) subscribedTo.OnGameModeChanged -= HandleGameModeChanged;

        gm.OnGameModeChanged += HandleGameModeChanged;
        subscribedTo = gm;

        // Aplicar el modo actual al suscribirse (por si ya había un panel abierto)
        HandleGameModeChanged(gm.CurrentMode);
    }

    private void HandleGameModeChanged(GameMode mode)
    {
        Apply(mode == GameMode.Gameplay);
    }

    private void Apply(bool cameraFree)
    {
        if (hasApplied && cameraFree == lastApplied) return;
        hasApplied = true;
        lastApplied = cameraFree;

        // Deshabilitar solo el movimiento de la cámara
        if (inputAxisController != null) inputAxisController.enabled = cameraFree;
        if (orbitalFollow != null) orbitalFollow.enabled = cameraFree;
    }
}
