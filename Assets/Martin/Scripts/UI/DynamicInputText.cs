using TMPro;
using UnityEngine;

public class DynamicInputText : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI textComponent;
    [Tooltip("Solo icono o tecla, sin nombre ni corchetes. Para etiquetas pequeñas (slots de habilidad).")]
    [SerializeField] private bool compact;

    private string original_Text;
    private InputTextFormatter formatter;

    private void OnEnable()
    {
        TrySubscribe();
        RefreshText();
    }

    private void OnDisable()
    {
        if (formatter != null) formatter.OnBindingChanged -= RefreshText;

        formatter = null;
    }

    private void Awake()
    {
        if (textComponent == null) textComponent = GetComponent<TextMeshProUGUI>();

        original_Text = textComponent != null ? textComponent.text : "";
    }

    // Si el formateador aparece después (escenas que cargan en otro orden), engancharse entonces.
    private void Update()
    {
        if (formatter == null && InputTextFormatter.Instance != null)
        {
            TrySubscribe();
            RefreshText();
        }
    }

    private void TrySubscribe()
    {
        InputTextFormatter current = InputTextFormatter.Instance;

        if (formatter == current) return;

        if (formatter != null) formatter.OnBindingChanged -= RefreshText;

        formatter = current;

        if (formatter != null) formatter.OnBindingChanged += RefreshText;
    }

    public void SetTemplate(string text)
    {
        original_Text = text ?? "";

        if (isActiveAndEnabled) TrySubscribe();

        RefreshText();
    }

    public void RefreshText()
    {
        if (textComponent == null) return;

        InputTextFormatter current = InputTextFormatter.Instance;

        // Para que <sprite name="..."> encuentre los iconos del mando.
        if (current != null && current.GamepadIcons != null && textComponent.spriteAsset != current.GamepadIcons)
            textComponent.spriteAsset = current.GamepadIcons;

        textComponent.text = current != null? current.Format(original_Text, compact) : original_Text;
    }
}
