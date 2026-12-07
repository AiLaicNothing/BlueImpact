using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class GamepadCursor : MonoBehaviour
{
    public static GamepadCursor Instance { get; private set; }

    [Header("Cursor")]
    [SerializeField] private EventSystem eventSystem;
    [SerializeField] private float joystickSensitivity = 1000f;
    [SerializeField] private float stickDeadzone = 0.15f;

    [Header("Valores (Slider / Scrollbar)")]
    [SerializeField] private float sliderStepPercent = 0.05f;
    [SerializeField] private float sliderRepeatDelay = 0.4f;
    [SerializeField] private float sliderRepeatRate = 0.08f;

    [Header("Comodidad con mando")]
    [Tooltip("El cursor va más lento sobre botones, sliders y toggles (más fácil de apuntar).")]
    [SerializeField, Range(0.2f, 1f)] private float hoverSlowdown = 0.45f;
    [Tooltip("D-pad arriba/abajo salta al siguiente elemento (y a izquierda/derecha si no hay slider).")]
    [SerializeField] private bool dpadSnap = true;
    [Tooltip("Velocidad del stick derecho para desplazar listas (píxeles por segundo).")]
    [SerializeField] private float rightStickScrollSpeed = 1400f;

    private struct Entry
    {
        public object owner;
        public Action onClose;
    }

    // La última entrada es la activa. Al liberarla, la de abajo recupera el control.
    private readonly List<Entry> stack = new List<Entry>();
    private readonly List<RaycastResult> results = new List<RaycastResult>();
    private float nextAdjustTime;

    // Slider que se esta arrastrando con A mantenido
    private Slider draggingSlider;
    private Camera draggingCamera;

    // ---------- Bootstrap ----------

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance != null) return;

        var go = new GameObject("GamepadCursor");
        go.AddComponent<GamepadCursor>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    // ---------- API pública de la pila ----------

    public bool HasOpenPanels => stack.Count > 0;

    public bool IsTop(object owner) =>
        stack.Count > 0 && stack[stack.Count - 1].owner == owner;

    // True si el panel activo se puede cerrar (tiene callback de cierre)
    public bool TopCanClose =>
        stack.Count > 0 && stack[stack.Count - 1].onClose != null;

    // Cierra el panel activo (Escape o B)
    public void CloseTop()
    {
        if (!TopCanClose) return;
        stack[stack.Count - 1].onClose.Invoke();
    }

    // Cierra todos los paneles con callback, de arriba hacia abajo, excepto 'keep'
    public void CloseAllExcept(object keep)
    {
        var snapshot = new List<Entry>(stack);

        for (int i = snapshot.Count - 1; i >= 0; i--)
        {
            Entry e = snapshot[i];

            if (e.owner == keep || e.onClose == null)
                continue;

            // Solo cierra si sigue en la pila (un cierre previo pudo haberlo quitado)
            if (stack.Exists(x => x.owner == e.owner))
                e.onClose.Invoke();
        }
    }

    // Un panel llama a Acquire al abrirse. onClose se ejecuta al pulsar B o Escape.
    public void Acquire(object owner, Action onClose = null)
    {
        stack.RemoveAll(e => e.owner == owner);
        stack.Add(new Entry { owner = owner, onClose = onClose });

        ClearEventSystemSelection();
        SyncGameMode();
    }

    // Un panel llama a Release al cerrarse
    public void Release(object owner)
    {
        if (stack.RemoveAll(e => e.owner == owner) > 0)
            SyncGameMode();
    }

    // El modo de juego depende solo de si hay paneles abiertos
    private void SyncGameMode()
    {
        if (GameModeManager.Instance == null) return;

        GameModeManager.Instance.SetMode(stack.Count > 0 ? GameMode.UI : GameMode.Gameplay);
    }

    // ---------- Update ----------

    private void Update()
    {
        if (eventSystem == null)
            eventSystem = FindFirstObjectByType<EventSystem>();

        PruneDeadOwners();

        if (stack.Count == 0)
        {
            cursorInitialized = false;
            draggingSlider = null;
            return;
        }
        if (eventSystem == null || Gamepad.current == null || Mouse.current == null) return;

        MoveCursor();
        ScrollWithRightStick();
        AdjustValueUnderCursor();

        if (Gamepad.current.aButton.wasPressedThisFrame)
            ClickAtCursor();
        else if (draggingSlider != null && Gamepad.current.aButton.isPressed)
            SetSliderFromCursor(draggingSlider, draggingCamera);

        if (Gamepad.current.aButton.wasReleasedThisFrame)
            draggingSlider = null;

        if (Gamepad.current.bButton.wasPressedThisFrame)
            CloseTop();
    }

    // Quita paneles ya destruidos (por ejemplo al cambiar de escena)
    private void PruneDeadOwners()
    {
        if (stack.RemoveAll(e => e.owner is UnityEngine.Object o && o == null) > 0)
            SyncGameMode();
    }

    // ---------- Cursor ----------

    private Vector2 virtualCursorPos;
    private bool cursorInitialized;

    private void MoveCursor()
    {
        if (!cursorInitialized)
        {
            virtualCursorPos = Mouse.current.position.ReadValue();
            cursorInitialized = true;
        }

        Vector2 stick = Gamepad.current.leftStick.ReadValue();

        if (stick.magnitude >= stickDeadzone)
        {
            // Más lento encima de algo interactuable: más fácil de apuntar.
            float speed = joystickSensitivity * (IsOverInteractable() ? hoverSlowdown : 1f);

            // El stick manda: mueve y fuerza la posición del cursor
            virtualCursorPos += stick * speed * Time.unscaledDeltaTime;
            virtualCursorPos.x = Mathf.Clamp(virtualCursorPos.x, 0f, Screen.width - 1);
            virtualCursorPos.y = Mathf.Clamp(virtualCursorPos.y, 0f, Screen.height - 1);
            Mouse.current.WarpCursorPosition(virtualCursorPos);
        }
        else if (Mouse.current.delta.ReadValue().sqrMagnitude > 0.01f)
        {
            // El mouse se movió: sincronizamos y no hacemos warp
            virtualCursorPos = Mouse.current.position.ReadValue();
        }
    }

    // ---------- Click ----------

    private void ClickAtCursor()
    {
        RaycastUnderCursor();

        foreach (RaycastResult hit in results)
        {
            hitCamera = hit.module != null ? hit.module.eventCamera : null;
            if (TryInvoke(hit.gameObject))
                break;
        }

        // Evita que Submit (A) dispare un botón que quedó seleccionado
        ClearEventSystemSelection();
    }

    private bool TryInvoke(GameObject go)
    {
        // Dropdown primero: sus items son Toggle y no deben caer en la rama genérica
        var dropdown = go.GetComponentInParent<TMP_Dropdown>();
        if (dropdown != null && dropdown.interactable)
        {
            if (dropdown.IsExpanded)
            {
                var item = go.GetComponentInParent<Toggle>();
                if (item != null && item.interactable)
                {
                    item.isOn = true;
                    return true;
                }

                dropdown.Hide();
                return true;
            }

            dropdown.Show();
            return true;
        }

        var button = go.GetComponentInParent<Button>();
        if (button != null && button.interactable)
        {
            button.onClick.Invoke();
            return true;
        }

        var toggle = go.GetComponentInParent<Toggle>();
        if (toggle != null && toggle.interactable)
        {
            toggle.isOn = !toggle.isOn;
            return true;
        }

        // A en cualquier parte de una fila de toggle (texto, fondo...)
        var settingToggle = go.GetComponentInParent<SettingToggle>();
        if (settingToggle != null && settingToggle.Toggle != null && settingToggle.Toggle.interactable)
        {
            settingToggle.Toggle.isOn = !settingToggle.Toggle.isOn;
            return true;
        }

        // Slider: A en cualquier parte de la barra salta a ese valor; mantener A arrastra
        var slider = go.GetComponentInParent<Slider>();
        if (slider != null && slider.interactable)
        {
            draggingSlider = slider;
            draggingCamera = hitCamera;
            SetSliderFromCursor(slider, hitCamera);
            return true;
        }

        // Scrollbar se sigue ajustando con el D-pad
        return false;
    }

    private Camera hitCamera;

    private void SetSliderFromCursor(Slider slider, Camera cam)
    {
        if (slider == null || Mouse.current == null) return;

        // Zona util de la barra: el padre del handle (o del fill), si no el propio slider
        RectTransform area = slider.handleRect != null ? slider.handleRect.parent as RectTransform
                           : slider.fillRect != null ? slider.fillRect.parent as RectTransform
                           : slider.transform as RectTransform;
        if (area == null) return;

        Vector2 screen = Mouse.current.position.ReadValue();
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(area, screen, cam, out Vector2 local))
            return;

        Rect r = area.rect;
        float t;
        switch (slider.direction)
        {
            case Slider.Direction.RightToLeft: t = 1f - Mathf.InverseLerp(r.xMin, r.xMax, local.x); break;
            case Slider.Direction.BottomToTop: t = Mathf.InverseLerp(r.yMin, r.yMax, local.y); break;
            case Slider.Direction.TopToBottom: t = 1f - Mathf.InverseLerp(r.yMin, r.yMax, local.y); break;
            default: t = Mathf.InverseLerp(r.xMin, r.xMax, local.x); break;
        }

        slider.normalizedValue = Mathf.Clamp01(t);
    }

    // ---------- Slider / Scrollbar con D-pad ----------

    private void AdjustValueUnderCursor()
    {
        var dpad = Gamepad.current.dpad;
        Vector2 pad = dpad.ReadValue();
        if (pad == Vector2.zero) return;

        bool pressedNow = dpad.left.wasPressedThisFrame || dpad.right.wasPressedThisFrame
                       || dpad.up.wasPressedThisFrame || dpad.down.wasPressedThisFrame;

        if (!pressedNow && Time.unscaledTime < nextAdjustTime)
            return;

        nextAdjustTime = Time.unscaledTime + (pressedNow ? sliderRepeatDelay : sliderRepeatRate);

        RaycastUnderCursor();

        bool horizontal = Mathf.Abs(pad.x) > Mathf.Abs(pad.y);

        foreach (RaycastResult hit in results)
        {
            // Selector con flechas ( ◀ valor ▶ ): izquierda/derecha cambian el valor
            SettingSelector selector = hit.gameObject.GetComponentInParent<SettingSelector>();
            if (selector != null && horizontal)
            {
                if (selector.IsInteractable())
                {
                    if (pad.x < 0f) selector.Previous();
                    else selector.Next();
                }
                return;
            }

            // Slider: vale el propio slider o cualquier parte de su fila (SettingSlider)
            Slider slider = hit.gameObject.GetComponentInParent<Slider>();
            if (slider == null)
            {
                SettingSlider row = hit.gameObject.GetComponentInParent<SettingSlider>();
                if (row != null) slider = row.Slider;
            }

            if (slider != null && (horizontal || !dpadSnap || IsVertical(slider.direction)))
            {
                if (!slider.interactable) return;

                int dir = SliderDirection(slider.direction, pad);
                if (dir != 0)
                {
                    float step = (slider.maxValue - slider.minValue) * sliderStepPercent * dir;
                    slider.value = Mathf.Clamp(slider.value + step, slider.minValue, slider.maxValue);
                }
                return;
            }

            Scrollbar scrollbar = hit.gameObject.GetComponentInParent<Scrollbar>();
            if (scrollbar != null)
            {
                if (!scrollbar.interactable) return;

                int dir = ScrollbarDirection(scrollbar.direction, pad);
                if (dir != 0)
                    scrollbar.value = Mathf.Clamp01(scrollbar.value + sliderStepPercent * dir);
                return;
            }
        }

        // Nada que ajustar bajo el cursor: saltar al siguiente elemento en esa dirección.
        if (dpadSnap)
        {
            Vector2 dir = horizontal ? new Vector2(Mathf.Sign(pad.x), 0f) : new Vector2(0f, Mathf.Sign(pad.y));
            SnapToNext(dir);

            // Al mantener, saltar más despacio que al ajustar un slider.
            if (!pressedNow) nextAdjustTime = Time.unscaledTime + 0.18f;
        }
    }

    private static bool IsVertical(Slider.Direction d) =>
        d == Slider.Direction.BottomToTop || d == Slider.Direction.TopToBottom;

    // ---------- Comodidad: frenado, scroll y salto con D-pad ----------

    private bool IsOverInteractable()
    {
        RaycastUnderCursor();
        foreach (RaycastResult hit in results)
        {
            Selectable s = hit.gameObject.GetComponentInParent<Selectable>();
            if (s != null && s.IsInteractable()) return true;
            if (hit.gameObject.GetComponentInParent<SettingSlider>() != null) return true;
            if (hit.gameObject.GetComponentInParent<SettingToggle>() != null) return true;
        }
        return false;
    }

    // Stick derecho: desplaza la lista (ScrollRect) que esté bajo el cursor.
    private void ScrollWithRightStick()
    {
        float y = Gamepad.current.rightStick.ReadValue().y;
        if (Mathf.Abs(y) < stickDeadzone) return;

        RaycastUnderCursor();
        foreach (RaycastResult hit in results)
        {
            ScrollRect sr = hit.gameObject.GetComponentInParent<ScrollRect>();
            if (sr == null || !sr.vertical || sr.content == null) continue;

            RectTransform viewport = sr.viewport != null ? sr.viewport : (RectTransform)sr.transform;
            float overflow = sr.content.rect.height - viewport.rect.height;
            if (overflow <= 0f) return;

            sr.StopMovement();
            sr.verticalNormalizedPosition = Mathf.Clamp01(
                sr.verticalNormalizedPosition + y * rightStickScrollSpeed * Time.unscaledDeltaTime / overflow);
            return;
        }
    }

    private readonly List<Selectable> snapCandidates = new List<Selectable>();

    // Mueve el cursor al elemento más cercano en la dirección del D-pad
    // (dentro del panel activo). Si está fuera de una lista, la desplaza para mostrarlo.
    private void SnapToNext(Vector2 direction)
    {
        if (stack.Count == 0 || Mouse.current == null) return;
        if (!(stack[stack.Count - 1].owner is Component panel) || panel == null) return;

        Vector2 from = Mouse.current.position.ReadValue();

        snapCandidates.Clear();
        panel.GetComponentsInChildren(false, snapCandidates);

        Selectable best = null;
        float bestScore = float.MaxValue;

        foreach (Selectable s in snapCandidates)
        {
            if (s == null || !s.IsInteractable() || !s.isActiveAndEnabled) continue;
            if (s is Scrollbar) continue;
            // Las flechas de un selector cuentan como el selector entero.
            if (s.transform.parent != null && s.transform.parent.GetComponentInParent<SettingSelector>() != null) continue;

            Vector2 to = ScreenCenter(s.transform as RectTransform);
            Vector2 delta = to - from;

            float along = Vector2.Dot(delta, direction);
            if (along < 12f) continue; // no está en esa dirección

            float perpendicular = Mathf.Abs(direction.x * delta.y - direction.y * delta.x);
            float score = along + perpendicular * 2.5f;

            if (score < bestScore)
            {
                bestScore = score;
                best = s;
            }
        }

        if (best == null) return;

        var rect = best.transform as RectTransform;
        ScrollIntoView(rect);

        Vector2 target = ScreenCenter(rect);
        virtualCursorPos = target;
        Mouse.current.WarpCursorPosition(target);
    }

    private static Vector2 ScreenCenter(RectTransform rt)
    {
        if (rt == null) return Vector2.zero;

        Canvas canvas = rt.GetComponentInParent<Canvas>();
        Canvas root = canvas != null ? canvas.rootCanvas : null;
        Camera cam = root == null || root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;

        Vector3 world = rt.TransformPoint(rt.rect.center);
        return RectTransformUtility.WorldToScreenPoint(cam, world);
    }

    // Si el elemento está dentro de una lista y queda fuera de la vista, mueve la lista.
    private static void ScrollIntoView(RectTransform target)
    {
        if (target == null) return;

        ScrollRect sr = target.GetComponentInParent<ScrollRect>();
        if (sr == null || sr.content == null || !sr.vertical) return;

        RectTransform viewport = sr.viewport != null ? sr.viewport : (RectTransform)sr.transform;
        Bounds b = RectTransformUtility.CalculateRelativeRectTransformBounds(viewport, target);
        Rect vr = viewport.rect;
        const float margin = 12f;

        float shift = 0f;
        if (b.max.y > vr.yMax) shift = -(b.max.y - vr.yMax + margin);      // está arriba: bajar el contenido
        else if (b.min.y < vr.yMin) shift = vr.yMin - b.min.y + margin;    // está abajo: subir el contenido

        if (Mathf.Approximately(shift, 0f)) return;

        sr.StopMovement();
        Vector2 pos = sr.content.anchoredPosition;
        pos.y += shift;
        sr.content.anchoredPosition = pos;

        // Respetar los límites de la lista y actualizar posiciones antes de mover el cursor.
        sr.verticalNormalizedPosition = Mathf.Clamp01(sr.verticalNormalizedPosition);
        Canvas.ForceUpdateCanvases();
    }

    private int SliderDirection(Slider.Direction direction, Vector2 pad)
    {
        switch (direction)
        {
            case Slider.Direction.LeftToRight: return Mathf.RoundToInt(pad.x);
            case Slider.Direction.RightToLeft: return -Mathf.RoundToInt(pad.x);
            case Slider.Direction.BottomToTop: return Mathf.RoundToInt(pad.y);
            case Slider.Direction.TopToBottom: return -Mathf.RoundToInt(pad.y);
        }
        return 0;
    }

    private int ScrollbarDirection(Scrollbar.Direction direction, Vector2 pad)
    {
        switch (direction)
        {
            case Scrollbar.Direction.LeftToRight: return Mathf.RoundToInt(pad.x);
            case Scrollbar.Direction.RightToLeft: return -Mathf.RoundToInt(pad.x);
            case Scrollbar.Direction.BottomToTop: return Mathf.RoundToInt(pad.y);
            case Scrollbar.Direction.TopToBottom: return -Mathf.RoundToInt(pad.y);
        }
        return 0;
    }

    // ---------- Helpers ----------

    private void RaycastUnderCursor()
    {
        results.Clear();

        if (eventSystem == null || Mouse.current == null) return;

        var pointer = new PointerEventData(eventSystem)
        {
            position = Mouse.current.position.ReadValue()
        };

        eventSystem.RaycastAll(pointer, results);
    }

    private void ClearEventSystemSelection()
    {
        if (eventSystem != null)
            eventSystem.SetSelectedGameObject(null);
    }
}