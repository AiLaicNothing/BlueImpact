using System;
using System.Collections;
using UnityEngine;

public class GameModeManager : MonoBehaviour
{
    public static GameModeManager Instance { get; private set; }
    public GameMode CurrentMode { get; private set; } = GameMode.Gameplay;
    public event Action<GameMode> OnGameModeChanged;

    // Permite que otros scripts sepan si GameModeManager está listo
    public static bool IsInitialized { get; private set; } = false;

    // During cinematics and dialogues, all player inputs must be ignored
    public static bool IsCinematicMode =>
        Instance != null &&
        (Instance.CurrentMode == GameMode.Cutscene || Instance.CurrentMode == GameMode.Dialogue);

    private void Awake()
    {
        // Si ya existe una instancia
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        IsInitialized = true;

        // Opcional: hacer persistente entre escenas
        DontDestroyOnLoad(gameObject);

        Debug.Log("GameModeManager inicializado");
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            IsInitialized = false;
        }
    }

    public void SetMode(GameMode newMode)
    {
        if (CurrentMode == newMode)
            return;

        CurrentMode = newMode;
        Debug.Log($"Game Mode → {CurrentMode}");

        // CONTROLAR CURSOR AUTOMÁTICAMENTE
        UpdateCursorState(newMode);

        // Escape (en el Editor) libera el cursor despues de que lo bloqueamos.
        // Se vuelve a bloquear unos frames despues para que no quede visible.
        if (newMode == GameMode.Gameplay)
        {
            if (relockRoutine != null) StopCoroutine(relockRoutine);
            relockRoutine = StartCoroutine(RelockCursor());
        }

        OnGameModeChanged?.Invoke(CurrentMode);
    }

    private Coroutine relockRoutine;

    private IEnumerator RelockCursor()
    {
        // WaitForEndOfFrame / null no dependen de Time.timeScale
        for (int i = 0; i < 3; i++)
        {
            yield return null;

            if (CurrentMode != GameMode.Gameplay) break;
            UpdateCursorState(GameMode.Gameplay);
        }

        relockRoutine = null;
    }

    // Al volver a la ventana del juego (alt-tab, clic en Game view) se reaplica el estado del cursor
    private void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus) UpdateCursorState(CurrentMode);
    }

    /// <summary>
    /// Controla la visibilidad y bloqueo del cursor según el GameMode
    /// </summary>
    private void UpdateCursorState(GameMode mode)
    {
        switch (mode)
        {
            case GameMode.Gameplay:
                // Sin mouse, bloqueado al centro
                Cursor.visible = false;
                Cursor.lockState = CursorLockMode.Locked;
                break;

            case GameMode.Cutscene:
                // Cinematica: sin mouse. Los paneles que se abren dentro de una
                // cinematica (dialogo, eleccion del final) lo muestran ellos mismos.
                Cursor.visible = false;
                Cursor.lockState = CursorLockMode.Locked;
                break;

            case GameMode.UI:
            case GameMode.Puzzle:
            case GameMode.Dialogue:
                // Con mouse, visible
                Cursor.visible = true;
                Cursor.lockState = CursorLockMode.None;
                break;
        }
    }

    /// <summary>
    /// Método público para controlar el cursor manualmente si es necesario
    /// </summary>
    public void SetCursorState(bool visible, CursorLockMode lockMode)
    {
        Cursor.visible = visible;
        Cursor.lockState = lockMode;
    }

    public void RefreshCursor()
    {
        UpdateCursorState(CurrentMode);
    }

    public void ShowCursor()
    {
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
    }

    public void HideCursor()
    {
        Cursor.visible = false;
        Cursor.lockState = CursorLockMode.Locked;
    }

    public static void SafeSubscribe(Action<GameMode> callback)
    {
        if (Instance != null)
        {
            Instance.OnGameModeChanged += callback;
        }
        else
        {
            Debug.LogWarning("GameModeManager no existe aún. Reintentando...");
            // Esperar un frame y reintentar
            // Esta es una solución temporal
        }
    }
}