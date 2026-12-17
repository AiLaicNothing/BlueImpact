using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 🎵 UIAudioFeedback - Sonidos globales para botones (Persiste entre escenas)
/// 
/// ✅ Suena cuando seleccionas botones en Menu Y Game
/// ✅ Se adapta al EventSystem de cada escena automáticamente
/// </summary>
public class UIAudioFeedback : MonoBehaviour
{
    public static UIAudioFeedback Instance { get; private set; }

    [SerializeField] private AudioClip selectSound;
    [SerializeField] private AudioClip hoverSound;
    [Tooltip("Opcional: suena al hacer clic en cualquier botón.")]
    [SerializeField] private AudioClip clickSound;
    [SerializeField] private float soundVolume = 0.5f;

    private GameObject lastSelectedButton;
    private GameObject lastHovered;
    private readonly List<RaycastResult> hits = new();

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        Debug.Log("✅ UIAudioFeedback inicializado (persiste entre escenas)");
    }

    private void Update()
    {
        // ✅ OBTENER EventSystem ACTUAL (cambia por escena)
        EventSystem eventSystem = EventSystem.current;

        if (eventSystem == null || Audio_Manager.Instance == null)
            return;

        UpdatePointer(eventSystem);

        // ✅ DETECTAR CAMBIO DE SELECCIÓN
        GameObject currentSelected = eventSystem.currentSelectedGameObject;

        if (currentSelected != lastSelectedButton && currentSelected != null)
        {
            if (currentSelected.GetComponent<Button>() != null)
            {
                if (selectSound != null)
                {
                    Audio_Manager.Instance.PlaySFX(selectSound, soundVolume);
                    Debug.Log($"🔘 Botón seleccionado: {currentSelected.name}");
                }

                lastSelectedButton = currentSelected;
            }
        }

        if (currentSelected == null && lastSelectedButton != null)
        {
            lastSelectedButton = null;
        }
    }

    // Hover y clic con mouse (o el cursor del mando) sobre cualquier botón de cualquier escena.
    private void UpdatePointer(EventSystem eventSystem)
    {
        Pointer pointer = Pointer.current;
        if (pointer == null) return;

        var data = new PointerEventData(eventSystem) { position = pointer.position.ReadValue() };
        hits.Clear();
        eventSystem.RaycastAll(data, hits);

        GameObject hovered = null;
        if (hits.Count > 0)
        {
            Selectable selectable = hits[0].gameObject.GetComponentInParent<Selectable>();
            if (selectable != null && selectable.IsInteractable() && !IsWorldSpace(selectable)) hovered = selectable.gameObject;
        }

        if (hovered != lastHovered)
        {
            lastHovered = hovered;
            if (hovered != null && !HasOwnHoverSound(hovered)) Play(hoverSound);
        }

        if (hovered != null && pointer.press.wasPressedThisFrame) Play(clickSound);
    }

    // Las barras de vida de los enemigos son Sliders en un Canvas del mundo: no son botones.
    private static bool IsWorldSpace(Selectable selectable)
    {
        Canvas canvas = selectable.GetComponentInParent<Canvas>();
        return canvas != null && canvas.rootCanvas.renderMode == RenderMode.WorldSpace;
    }

    // Los botones que ya tienen un Event Trigger de "Pointer Enter" suenan solos; así no suena doble.
    private static bool HasOwnHoverSound(GameObject target)
    {
        EventTrigger trigger = target.GetComponent<EventTrigger>();
        if (trigger == null) return false;

        foreach (EventTrigger.Entry entry in trigger.triggers)
        {
            if (entry.eventID != EventTriggerType.PointerEnter) continue;

            // Un Event Trigger vacío ("No Function") no cuenta.
            for (int i = 0; i < entry.callback.GetPersistentEventCount(); i++)
                if (entry.callback.GetPersistentTarget(i) != null && !string.IsNullOrEmpty(entry.callback.GetPersistentMethodName(i)))
                    return true;
        }

        return false;
    }

    private void Play(AudioClip clip)
    {
        if (clip != null) Audio_Manager.Instance.PlaySFX(clip, soundVolume);
    }
}
