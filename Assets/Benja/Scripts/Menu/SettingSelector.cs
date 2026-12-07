using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Selector con flechas:  ◀  1920x1080  ▶
/// Pensado para mando: sin listas desplegables.
/// - Ratón / cursor del mando: clic en las flechas.
/// - Mando: con el cursor encima de la fila, D-pad izquierda/derecha (lo maneja GamepadCursor).
/// - Navegación por EventSystem: izquierda/derecha cuando está seleccionado.
/// </summary>
public class SettingSelector : Selectable, IPointerEnterHandler, IPointerExitHandler
{
    [Header("Referencias")]
    [SerializeField] private TextMeshProUGUI labelText;
    [SerializeField] private TextMeshProUGUI valueText;
    [SerializeField] private Button previousButton;
    [SerializeField] private Button nextButton;

    [Header("Opciones")]
    [Tooltip("Al llegar al final vuelve al principio.")]
    [SerializeField] private bool wrapAround = false;

    private readonly List<string> options = new();
    private int index;
    private System.Action<int> onValueChanged;

    private bool hovered;

    public int Index => index;

    protected override void Awake()
    {
        base.Awake();
        if (previousButton != null) previousButton.onClick.AddListener(Previous);
        if (nextButton != null) nextButton.onClick.AddListener(Next);
    }

    public void Initialize(string label, IList<string> newOptions, int currentIndex, System.Action<int> callback)
    {
        if (labelText != null && !string.IsNullOrEmpty(label)) labelText.text = label;

        options.Clear();
        if (newOptions != null) options.AddRange(newOptions);

        onValueChanged = callback;
        SetIndexWithoutNotify(currentIndex);
    }

    public void SetIndexWithoutNotify(int newIndex)
    {
        index = options.Count == 0 ? 0 : Mathf.Clamp(newIndex, 0, options.Count - 1);
        RefreshVisuals();
    }

    public void Previous() => Step(-1);
    public void Next() => Step(+1);

    private void Step(int direction)
    {
        if (options.Count == 0) return;

        int newIndex = index + direction;

        if (wrapAround) newIndex = (newIndex + options.Count) % options.Count;
        else newIndex = Mathf.Clamp(newIndex, 0, options.Count - 1);

        if (newIndex == index) return;

        index = newIndex;
        RefreshVisuals();
        onValueChanged?.Invoke(index);

        // Sonido opcional (si la fila tiene UIButtonSound).
        if (TryGetComponent(out UIButtonSound sound)) sound.PlayClick();
    }

    private void RefreshVisuals()
    {
        if (valueText != null)
            valueText.text = options.Count > 0 ? options[index] : "-";

        // Sin wrap, se apagan las flechas en los extremos para que se note el límite.
        if (previousButton != null) previousButton.interactable = options.Count > 1 && (wrapAround || index > 0);
        if (nextButton != null) nextButton.interactable = options.Count > 1 && (wrapAround || index < options.Count - 1);
    }

    // ---------- MANDO ----------
    // El D-pad con el cursor encima lo maneja GamepadCursor (llama a Previous/Next).

    public override void OnPointerEnter(PointerEventData eventData)
    {
        base.OnPointerEnter(eventData);
        hovered = true;
    }

    public override void OnPointerExit(PointerEventData eventData)
    {
        base.OnPointerExit(eventData);
        hovered = false;
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        hovered = false;
    }

    // ---------- NAVEGACIÓN POR EVENTSYSTEM ----------

    public override void OnMove(AxisEventData eventData)
    {
        // Con el cursor encima ya lo maneja Update (evita doble paso).
        if (hovered && (eventData.moveDir == MoveDirection.Left || eventData.moveDir == MoveDirection.Right))
            return;

        switch (eventData.moveDir)
        {
            case MoveDirection.Left: Previous(); break;
            case MoveDirection.Right: Next(); break;
            default: base.OnMove(eventData); break; // arriba/abajo cambian de fila
        }
    }
}
