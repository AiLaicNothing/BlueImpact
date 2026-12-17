using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class PauseManager : MonoBehaviour
{
    public static PauseManager Instance { get; private set; }

    [Header("Canvas")]
    [SerializeField] private CanvasGroup pausePanelCanvasGroup;

    [Header("Buttons")]
    [SerializeField] private Button resumeButton;
    [SerializeField] private Button settingsButton;
    [SerializeField] private Button exitMenuButton;
    [Tooltip("Muere a propósito para reaparecer en el último checkpoint (o en el spawn si no hay). Si está vacío se crea copiando el botón Salir.")]
    [SerializeField] private Button respawnButton;
    [SerializeField] private string respawnButtonText = "REAPARECER";

    [Header("Settings")]
    [SerializeField] private MenuSettingsUI gameplaySettingsUI;

    private bool isPaused = false;
    private PlayerInputHandler playerInputHandler;

    public bool IsPaused => isPaused;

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
        PlayerSpawn_Manager.OnPlayerSpawned += HandlePlayerSpawned;
    }

    // Si quedó una pausa abierta de antes (por ejemplo, Escape en la selección de personaje),
    // al aparecer el jugador se cierra para empezar a jugar normal.
    private void HandlePlayerSpawned(PlayerControl player)
    {
        if (isPaused) Resume();
        else if (Time.timeScale == 0f && (GamepadCursor.Instance == null || !GamepadCursor.Instance.HasOpenPanels))
            Time.timeScale = 1f;
    }

    private void Start()
    {
        if (pausePanelCanvasGroup == null)
            pausePanelCanvasGroup = GetComponent<CanvasGroup>();

        if (resumeButton != null)
            resumeButton.onClick.AddListener(Resume);

        if (settingsButton != null)
            settingsButton.onClick.AddListener(OpenSettings);

        if (exitMenuButton != null)
            exitMenuButton.onClick.AddListener(ExitToMenu);

        if (respawnButton == null) respawnButton = CreateRespawnButton();
        if (respawnButton != null)
            respawnButton.onClick.AddListener(RespawnFromPause);

        SetPanelVisible(false);

        TrySubscribe();
    }

    private void Update()
    {
        if (playerInputHandler == null)
            TrySubscribe();

        // Respaldo: si algo apagó la acción compartida de Pausa, volver a encenderla
        if (playerInputHandler != null && playerInputHandler.pauseAction != null && !playerInputHandler.pauseAction.enabled)
            playerInputHandler.pauseAction.Enable();
    }

    private void OnDisable()
    {
        PlayerSpawn_Manager.OnPlayerSpawned -= HandlePlayerSpawned;

        if (playerInputHandler != null && playerInputHandler.pauseAction != null)
            playerInputHandler.pauseAction.performed -= OnPauseInput;
    }

    // ---------- INPUT ----------

    private void TrySubscribe()
    {
        if (playerInputHandler == null)
            playerInputHandler = FindFirstObjectByType<PlayerInputHandler>();

        if (playerInputHandler == null || playerInputHandler.pauseAction == null)
            return;

        playerInputHandler.pauseAction.performed -= OnPauseInput;
        playerInputHandler.pauseAction.performed += OnPauseInput;
    }

    private void OnPauseInput(InputAction.CallbackContext context)
    {
        // Muerto: no se puede pausar
        if (DeathScreenUI.IsPlayerDead) return;

        // Todavía no hay jugador (menú o selección de personaje): Escape no pausa
        if (!isPaused && !HasPlayer()) return;

        var gc = GamepadCursor.Instance;

        // Escape cierra primero el panel activo (ajustes, popup, etc.)
        if (gc != null && gc.HasOpenPanels && !gc.IsTop(this) && gc.TopCanClose)
        {
            gc.CloseTop();
            return;
        }

        // Sin paneles encima: alterna la pausa
        if (isPaused)
            Resume();
        else
            Pause();
    }

    // ---------- PAUSE / RESUME ----------

    public void Pause()
    {
        if (isPaused || DeathScreenUI.IsPlayerDead || !HasPlayer()) return;

        // Al abrir la pausa, se cierran los demás paneles (popups, etc.)
        GamepadCursor.Instance?.CloseAllExcept(this);

        isPaused = true;
        Time.timeScale = 0f;

        SetPanelVisible(true);

        // Base de la pausa: B o Escape la reanudan si no hay nada encima
        GamepadCursor.Instance?.Acquire(this, Resume);
    }

    public void Resume()
    {
        if (!isPaused) return;

        isPaused = false;
        Time.timeScale = 1f;

        SetPanelVisible(false);

        // Release sincroniza el modo: si no quedan paneles, vuelve a Gameplay
        GamepadCursor.Instance?.Release(this);
    }

    // ---------- BUTTONS ----------

    public void OpenSettings()
    {
        if (gameplaySettingsUI != null)
            gameplaySettingsUI.Open();
    }

    // Para cuando el jugador se queda atrapado: funciona como morir.
    public void RespawnFromPause()
    {
        PlayerControl player = PlayerSpawn_Manager.Instance != null ? PlayerSpawn_Manager.Instance.CurrentPlayerControl : null;
        if (player == null || player.isDead) return;

        Resume();
        player.ForceDeath();
    }

    // Copia el botón Salir justo encima de él y baja Salir un puesto.
    private Button CreateRespawnButton()
    {
        if (exitMenuButton == null) return null;

        var exitRect = (RectTransform)exitMenuButton.transform;
        GameObject copy = Instantiate(exitMenuButton.gameObject, exitRect.parent);
        copy.name = "Respawn_Button";
        copy.transform.SetSiblingIndex(exitRect.GetSiblingIndex());

        var button = copy.GetComponent<Button>();
        button.onClick = new Button.ButtonClickedEvent();

        foreach (TMP_Text text in copy.GetComponentsInChildren<TMP_Text>(true))
            text.text = respawnButtonText;

        // El icono de Salir (la puerta) no corresponde.
        foreach (Image image in copy.GetComponentsInChildren<Image>(true))
            if (image != button.targetGraphic) image.enabled = false;

        if (exitRect.parent.GetComponent<LayoutGroup>() == null && settingsButton != null)
        {
            float step = ((RectTransform)settingsButton.transform).anchoredPosition.y - exitRect.anchoredPosition.y;
            exitRect.anchoredPosition -= new Vector2(0f, step);
        }

        return button;
    }

    public void ExitToMenu()
    {
        GamepadCursor.Instance?.CloseAllExcept(null);
        Time.timeScale = 1f;
        SceneManager.LoadScene("Menu");
    }

    // ---------- HELPERS ----------

    // Hay un jugador en juego (no estamos en el menú ni en la selección de personaje)
    private static bool HasPlayer()
    {

        return PlayerSpawn_Manager.Instance == null || PlayerSpawn_Manager.Instance.CurrentPlayerControl != null;
    }

    private void SetPanelVisible(bool visible)
    {
        if (pausePanelCanvasGroup == null) return;

        pausePanelCanvasGroup.alpha = visible ? 1f : 0f;
        pausePanelCanvasGroup.interactable = visible;
        pausePanelCanvasGroup.blocksRaycasts = visible;
    }
}