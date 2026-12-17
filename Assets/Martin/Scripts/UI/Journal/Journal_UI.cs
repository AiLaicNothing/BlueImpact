using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class Journal_UI : MonoBehaviour
{
    [Header("Journal")]
    [SerializeField] private CanvasGroup journalCanvasGroup;

    [Header("Panels")]
    [SerializeField] private GameObject characterPanel;
    [SerializeField] private GameObject inventoryPanel;
    [SerializeField] private GameObject logPanel;
    [Tooltip("Opcional. Lo crea Blue Impact > Minimapa > Crear pestaña Mapa en el Journal.")]
    [SerializeField] private GameObject mapPanel;

    [Header("Buttons")]
    [SerializeField] private Button characterButton;
    [SerializeField] private Button inventoryButton;
    [SerializeField] private Button logButton;
    [SerializeField] private Button mapButton;
    [SerializeField] private Button closeButton;

    [Header("Pestañas")]
    [Tooltip("Tinte de las pestañas que no tienen versión apagada propia (p. ej. el mapa).")]
    [SerializeField] private Color inactiveTabTint = new(0.6f, 0.6f, 0.6f, 1f);

    private PlayerInputHandler playerInputHandler;

    // Pestaña: panel, botón y sus sprites encendido/apagado (la apagada es el Disabled Sprite del botón).
    private struct Tab
    {
        public GameObject panel;
        public Button button;
        public Image image;
        public Sprite on, off;
    }
    private Tab[] tabButtons;
    private GameObject[] tabs;
    private int currentTab;
    private bool inJournal;

    public bool IsOpen => inJournal;

    private void Awake()
    {
        if (journalCanvasGroup == null) journalCanvasGroup = GetComponent<CanvasGroup>();

        tabs = System.Array.FindAll(new[] { characterPanel, inventoryPanel, logPanel, mapPanel }, panel => panel != null);
        if (mapPanel != null) mapPanel.SetActive(false);
        BuildTabButtons();

        // Incluye botones de pestañas y cerrar, aunque sus paneles estén ocultos.
        UINavigation.DisableNavigation(transform);

        //ShowContentPanel(characterPanel);
        characterPanel.SetActive(false);
        SetJournalVisible(false);
    }

    private void OnEnable()
    {
        if (characterButton != null) characterButton.onClick.AddListener(OnCharacterButton);
        if (inventoryButton != null) inventoryButton.onClick.AddListener(OnInventoryButton);
        if (logButton != null) logButton.onClick.AddListener(OnLogButton);
        if (mapButton != null) mapButton.onClick.AddListener(OnMapButton);
        if (closeButton != null) closeButton.onClick.AddListener(CloseJournal);

        TrySubscribe();
    }

    private void OnDisable()
    {
        if (characterButton != null) characterButton.onClick.RemoveListener(OnCharacterButton);
        if (inventoryButton != null) inventoryButton.onClick.RemoveListener(OnInventoryButton);
        if (logButton != null) logButton.onClick.RemoveListener(OnLogButton);
        if (mapButton != null) mapButton.onClick.RemoveListener(OnMapButton);
        if (closeButton != null) closeButton.onClick.RemoveListener(CloseJournal);

        if (playerInputHandler != null && playerInputHandler.journalAction != null)
            playerInputHandler.journalAction.performed -= OnJournalInput;
    }

    private void Update()
    {
        // Reintenta si el PlayerInputHandler aún no existía.
        if (playerInputHandler == null) TrySubscribe();

        if (!inJournal || Gamepad.current == null) return;
        if (GamepadCursor.Instance == null || !GamepadCursor.Instance.IsTop(this)) return;

        if (Gamepad.current.rightShoulder.wasPressedThisFrame)
            CycleTab(1);
        else if (Gamepad.current.leftShoulder.wasPressedThisFrame)
            CycleTab(-1);
    }

    #region Input

    private void TrySubscribe()
    {
        if (playerInputHandler == null)
            playerInputHandler = FindFirstObjectByType<PlayerInputHandler>();

        if (playerInputHandler == null || playerInputHandler.journalAction == null) return;

        playerInputHandler.journalAction.performed -= OnJournalInput;
        playerInputHandler.journalAction.performed += OnJournalInput;
    }

    private void OnJournalInput(InputAction.CallbackContext context)
    {
        // Muerto: no se puede abrir el journal
        if (DeathScreenUI.IsPlayerDead) return;

        // Cinematica o dialogo: no se puede abrir el journal (si ya estaba abierto, si se puede cerrar)
        if (!inJournal && GameModeManager.IsCinematicMode) return;

        var gc = GamepadCursor.Instance;

        // Deja que un panel de mayor prioridad se cierre primero.
        if (gc != null && gc.HasOpenPanels && !gc.IsTop(this) && gc.TopCanClose)
        {
            gc.CloseTop();
            return;
        }

        if (inJournal) CloseJournal();
        else OpenJournal();
    }

    #endregion

    #region Open / Close

    public void OpenJournal()
    {
        if (inJournal) return;

        // Also covers buttons/other scripts that open it directly.
        if (GameModeManager.IsCinematicMode) return;

        ShowContentPanel(characterPanel);

        Time.timeScale = 0f;

        GamepadCursor.Instance?.CloseAllExcept(this);

        inJournal = true;
        SetJournalVisible(true);

        GamepadCursor.Instance?.Acquire(this, CloseJournal);
    }

    public void CloseJournal()
    {
        if (!inJournal) return;

        Time.timeScale = 1f;

        inJournal = false;
        SetJournalVisible(false);

        GamepadCursor.Instance?.Release(this);
    }

    private void SetJournalVisible(bool visible)
    {
        if (journalCanvasGroup == null) return;

        journalCanvasGroup.alpha = visible ? 1f : 0f;
        journalCanvasGroup.interactable = visible;
        journalCanvasGroup.blocksRaycasts = visible;
    }

    #endregion

    #region Navigation

    public void OnCharacterButton() => ShowContentPanel(characterPanel);
    public void OnInventoryButton() => ShowContentPanel(inventoryPanel);
    public void OnLogButton() => ShowContentPanel(logPanel);
    public void OnMapButton() => ShowContentPanel(mapPanel);

    private void CycleTab(int direction)
    {
        int next = (currentTab + direction + tabs.Length) % tabs.Length;
        ShowContentPanel(tabs[next]);
    }

    private void ShowContentPanel(GameObject selectedPanel)
    {
        int index = System.Array.IndexOf(tabs, selectedPanel);
        if (index >= 0) currentTab = index;

        if (characterPanel != null)
            characterPanel.SetActive(characterPanel == selectedPanel);

        if (inventoryPanel != null)
            inventoryPanel.SetActive(inventoryPanel == selectedPanel);

        if (logPanel != null)
            logPanel.SetActive(logPanel == selectedPanel);

        if (mapPanel != null)
            mapPanel.SetActive(mapPanel == selectedPanel);

        UpdateTabButtons(selectedPanel);
    }

    private void BuildTabButtons()
    {
        var list = new System.Collections.Generic.List<Tab>();
        AddTab(list, characterPanel, characterButton, true);
        AddTab(list, inventoryPanel, inventoryButton, true);
        AddTab(list, logPanel, logButton, true);
        AddTab(list, mapPanel, mapButton, true);
        tabButtons = list.ToArray();
    }

    private static void AddTab(System.Collections.Generic.List<Tab> list, GameObject panel, Button button, bool useSpriteStates)
    {
        if (panel == null || button == null) return;

        var image = button.targetGraphic as Image;
        if (image == null) return;

        Sprite on = image.sprite, off = image.sprite;
        if (useSpriteStates && button.transition == Selectable.Transition.SpriteSwap)
        {
            if (button.spriteState.selectedSprite != null) on = button.spriteState.selectedSprite;
            if (button.spriteState.disabledSprite != null) off = button.spriteState.disabledSprite;
        }

        list.Add(new Tab { panel = panel, button = button, image = image, on = on, off = off });
    }

    // Enciende solo la pestaña abierta. El resto se enciende al pasar el mouse, pero no se queda "seleccionado".
    private void UpdateTabButtons(GameObject selectedPanel)
    {
        if (tabButtons == null) return;

        foreach (Tab tab in tabButtons)
        {
            bool active = tab.panel == selectedPanel;
            bool hasOffSprite = tab.on != tab.off;

            tab.image.sprite = active ? tab.on : tab.off;
            tab.image.color = active || hasOffSprite ? Color.white : inactiveTabTint;

            SpriteState state = tab.button.spriteState;
            state.highlightedSprite = tab.on;
            state.pressedSprite = tab.on;
            state.selectedSprite = active ? tab.on : tab.off;
            state.disabledSprite = tab.off;
            tab.button.spriteState = state;
        }

        if (UnityEngine.EventSystems.EventSystem.current != null)
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
    }

    #endregion
}