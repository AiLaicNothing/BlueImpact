using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;

/// <summary>
/// KeybindButton - Botón individual de remapeo con manejo de timing
/// 
/// ✅ Espera a que InputRebindingManager esté disponible
/// ✅ Muestra feedback si hay conflicto
/// ✅ Botón de reset individual
/// </summary>
public class KeybindButton : MonoBehaviour
{
    [SerializeField] private Button button;
    [SerializeField] private TextMeshProUGUI labelText;
    [SerializeField] private TextMeshProUGUI keybindText;
    [SerializeField] private Button resetButton;

    private string actionName;
    private string rawLabel;
    private int bindingIndex;
    private bool isListening = false;

    // Avisa cuando se reasigna o resetea una tecla (el esquema de controles mueve sus líneas).
    public static event System.Action BindingsChanged;

    // Si se asigna, los nombres se muestran según el control (A / Cruz, LB / L1...).
    private bool useScheme;
    private ControlScheme scheme;

    public void SetScheme(ControlScheme newScheme)
    {
        useScheme = true;
        scheme = newScheme;
    }

    private Color normalColor = Color.black;
    private Color conflictColor = new Color(1f, 0.3f, 0.3f);

    private void Awake()
    {
        DisableLocalizedText(labelText);
        DisableLocalizedText(keybindText);

        if (button != null)
            button.onClick.AddListener(OnButtonClicked);

        if (resetButton != null)
            resetButton.onClick.AddListener(OnResetClicked);
    }

    /// <summary>
    /// Inicializa el botón y espera a que InputRebindingManager esté listo
    /// antes de mostrar el binding.
    /// </summary>
    public void Initialize(string label, string action, int binding = 0)
    {
        rawLabel = label;
        if (labelText != null)
            labelText.text = Loc.T(label);

        actionName = action;
        bindingIndex = binding;

        // Esperar a que InputRebindingManager exista antes de mostrar el texto
        // (puede no estar listo si se inicia desde escena GAMEPLAY).
        // Un objeto inactivo no puede iniciar corrutinas: se refresca al activarse.
        if (isActiveAndEnabled)
            StartCoroutine(WaitAndRefreshDisplay());
        else if (InputRebindingManager.Instance != null)
            RefreshDisplay();
    }

    private IEnumerator WaitAndRefreshDisplay()
    {
        // Esperar hasta que InputRebindingManager esté disponible (máx 10 frames)
        int attempts = 0;
        while (InputRebindingManager.Instance == null && attempts < 10)
        {
            yield return null;
            attempts++;
        }

        if (InputRebindingManager.Instance == null)
        {
            Debug.LogError($"❌ InputRebindingManager no encontrado después de 10 frames. KeybindButton {labelText?.text} quedará vacío.");
            yield break;
        }

        RefreshDisplay();
    }

    private void OnEnable()
    {
        UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;

        if (labelText != null && rawLabel != null) labelText.text = Loc.T(rawLabel);
        if (!string.IsNullOrEmpty(actionName) && InputRebindingManager.Instance != null)
            RefreshDisplay();
    }

    private void OnDisable()
    {
        UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
    }

    private void OnLocaleChanged(UnityEngine.Localization.Locale locale)
    {
        if (labelText != null && rawLabel != null) labelText.text = Loc.T(rawLabel);
        if (!isListening && !string.IsNullOrEmpty(actionName) && InputRebindingManager.Instance != null)
            RefreshDisplay();
    }

    private static void DisableLocalizedText(TextMeshProUGUI text)
    {
        if (text != null && text.TryGetComponent(out LocalizedText localized)) localized.enabled = false;
    }

    private void OnButtonClicked()
    {
        if (!isListening)
            StartListeningForInput();
    }

    private void OnResetClicked()
    {
        if (InputRebindingManager.Instance == null)
        {
            Debug.LogWarning("⚠️ InputRebindingManager no disponible para reset");
            return;
        }

        InputRebindingManager.Instance.ResetActionBinding(actionName);
        RefreshDisplay();
        BindingsChanged?.Invoke();
        Debug.Log($"✅ Binding reseteado: {actionName}");
    }

    private async void StartListeningForInput()
    {
        if (InputRebindingManager.Instance == null)
        {
            Debug.LogError("❌ No se puede reasignar — InputRebindingManager no encontrado");
            return;
        }

        isListening = true;
        button.interactable = false;

        if (keybindText != null)
        {
            keybindText.color = normalColor;
            keybindText.text = Loc.T("Presiona una tecla...");
        }

        var (success, conflictMessage) = await InputRebindingManager.Instance.RemapActionAsync(actionName, bindingIndex);

        if (success)
        {
            RefreshDisplay();
            BindingsChanged?.Invoke();
        }
        else if (conflictMessage != null)
        {
            StartCoroutine(ShowConflictFeedback(conflictMessage));
        }
        else
        {
            RefreshDisplay();
        }

        button.interactable = true;
        isListening = false;
    }

    private IEnumerator ShowConflictFeedback(string conflictActionName)
    {
        if (keybindText != null)
        {
            string shortName = conflictActionName.Contains("/")
                ? conflictActionName.Split('/')[1]
                : conflictActionName;

            keybindText.color = conflictColor;
            keybindText.text = $"{Loc.T("Ya usado")}: {shortName}";
        }

        yield return new WaitForSeconds(2f);
        RefreshDisplay();

        if (keybindText != null)
            keybindText.color = normalColor;
    }

    public void RefreshDisplay()
    {
        if (InputRebindingManager.Instance == null)
        {
            Debug.LogWarning($"⚠️ RefreshDisplay: InputRebindingManager aún no listo para '{actionName}'");
            return;
        }

        string path = InputRebindingManager.Instance.GetBindingPath(actionName, bindingIndex);
        string displayName = useScheme
            ? ControlsSchematicLayout.GetDisplayName(path, scheme)
            : InputRebindingManager.GetDisplayName(path);

        if (keybindText != null)
        {
            keybindText.color = normalColor;
            keybindText.text = displayName;
        }
    }
}