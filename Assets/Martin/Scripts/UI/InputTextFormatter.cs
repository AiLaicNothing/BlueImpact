using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;
using UnityEngine.InputSystem.Utilities;

[Serializable]
public class InputTextToken
{
    public string token;
    public InputActionReference action;
}

public class InputTextFormatter : MonoBehaviour
{
    public static InputTextFormatter Instance {  get; private set; }

    [Header("Player Input")]
    [SerializeField] private PlayerControl _playerControl;
    [SerializeField] private PlayerInput _playerInput;

    [Header("Avaible Placeholders")]
    [SerializeField] private List<InputTextToken> _tokens = new();

    [Header("Iconos de mando (TMP Sprite Asset de 'controller icons.png')")]
    [Tooltip("Si está vacío, con mando se muestra texto como antes.")]
    [SerializeField] private TMP_SpriteAsset _gamepadIcons;
    [Tooltip("Tamaño del icono respecto al texto (100 = el que da el Sprite Asset).")]
    [SerializeField] private int _iconSizePercent = 100;
    [Tooltip("Mostrar el nombre del botón junto al icono. Ej: [icono] Cruz")]
    [SerializeField] private bool _showButtonName = true;
    [Tooltip("Formato del texto de teclado/mouse. {0} = tecla. Ej: <b>[{0}]</b>")]
    [SerializeField] private string _keyboardFormat = "<b>[{0}]</b>";

    public TMP_SpriteAsset GamepadIcons => _gamepadIcons;

    public event Action OnBindingChanged;

    private string lastControlScheme;
    private ControlScheme lastGamepadBrand;

    // Último dispositivo usado DE VERDAD (botones, teclas o sticks).
    // No usamos PlayerInput.currentControlScheme porque el cursor del mando mueve
    // el ratón y PlayerInput cambiaba a "teclado" a cada rato (parpadeo).
    private bool usingGamepad;
    private IDisposable anyButtonListener;

    private void OnEnable()
    {
        lastControlScheme = _playerInput != null? _playerInput.currentControlScheme : null;
        PlayerSpawn_Manager.OnPlayerSpawned += HandlePlayerSpawned;

        InputSystem.onActionChange += HandleActionChange;

        usingGamepad = ControlsSchematic.DetectScheme() != ControlScheme.KeyboardMouse;
        anyButtonListener = InputSystem.onAnyButtonPress.Call(OnAnyButtonPress);

        // ADDED: Retrieve the player if already spawned.
        if (PlayerSpawn_Manager.Instance != null)
        {
            PlayerControl existingPlayer = PlayerSpawn_Manager.Instance.CurrentPlayerControl;

            if (existingPlayer != null) SetPlayer(existingPlayer);
        }

        lastControlScheme = _playerInput != null? _playerInput.currentControlScheme : null;
    }

    private void OnDisable()
    {
        PlayerSpawn_Manager.OnPlayerSpawned -= HandlePlayerSpawned;

        InputSystem.onActionChange -= HandleActionChange;

        anyButtonListener?.Dispose();
        anyButtonListener = null;
    }

    private void OnAnyButtonPress(InputControl control)
    {
        if (control == null) return;

        if (control.device is Gamepad) SetUsingGamepad(true);
        else if (control.device is Keyboard || control.device is Mouse) SetUsingGamepad(false);
    }

    private void SetUsingGamepad(bool value)
    {
        if (usingGamepad == value) return;

        usingGamepad = value;
        OnBindingChanged?.Invoke();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    private void Update()
    {
        // Los sticks no son "botones": si se mueven, se está usando el mando.
        Gamepad pad = Gamepad.current;
        if (pad != null && (pad.leftStick.ReadValue().sqrMagnitude > 0.25f ||
                            pad.rightStick.ReadValue().sqrMagnitude > 0.25f ||
                            pad.dpad.ReadValue().sqrMagnitude > 0.25f))
            SetUsingGamepad(true);

        // Cambio de mando Xbox a PlayStation (o al revés).
        ControlScheme brand = GetGamepadBrand();
        if (brand != lastGamepadBrand)
        {
            lastGamepadBrand = brand;
            OnBindingChanged?.Invoke();
        }
    }

    private void HandleActionChange(object obj, InputActionChange change)
    {
        if (_playerInput == null) return;

        if (change == InputActionChange.BoundControlsChanged)
        {
            OnBindingChanged?.Invoke();
        }
    }

    public string Format(string originalText) => Format(originalText, false);

    /// <summary>
    /// compact = true: solo el icono (o el nombre corto si no hay icono) y la tecla sin corchetes.
    /// Para etiquetas pequeñas, como las de los slots de habilidad (Q / E / L1 / LB).
    /// </summary>
    public string Format(string originalText, bool compact)
    {
        if (string.IsNullOrEmpty(originalText)) return string.Empty;

        if (_playerInput == null || _playerInput.actions == null) return originalText;

        string result = originalText;
        string bindingGroup = GetBindingGroup(usingGamepad);

        foreach (InputTextToken token in _tokens)
        {
            if (token == null || string.IsNullOrEmpty(token.token) ||
                token.action == null || token.action.action == null)
                continue;

            InputAction action = _playerInput.actions.FindAction(token.action.action.id.ToString(), false);

            if (action == null) continue;

            string buttonName;

            if (UsingGamepad() && TryGetGamepadLabel(action, bindingGroup, compact, out string padLabel))
            {
                // Mando: icono (o nombre corto si no hay icono para ese botón).
                buttonName = padLabel;
            }
            else if (TryGetKeyboardComposite(action, bindingGroup, out string compositeName))
            {
                compositeName = FriendlyKeyName(compositeName, compact);
                buttonName = compact ? compositeName : FormatKey(compositeName);
            }
            else
            {
                buttonName = action.GetBindingDisplayString(options: 
                    InputBinding.DisplayStringOptions.DontIncludeInteractions,
                    group: bindingGroup);

                // Bindings sin grupo asignado en el Input Actions: buscar por dispositivo.
                if (string.IsNullOrWhiteSpace(buttonName))
                    buttonName = GetDisplayByDevice(action, UsingGamepad());

                if (!UsingGamepad()) buttonName = FriendlyKeyName(buttonName, compact);
                if (!UsingGamepad() && !compact) buttonName = FormatKey(buttonName);
            }

            if (string.IsNullOrWhiteSpace(buttonName)) continue;

            string placeholder = "{" + token.token + "}";

            result = result.Replace(placeholder, buttonName);
        }

        return result;
    }


    // =========================
    // MANDO: iconos
    // =========================

    // Nombres del Input System (LMB, RMB, Left Shift...) a texto que entienda cualquier jugador.
    // Valor: (normal, compacto para etiquetas pequeñas).
    private static readonly Dictionary<string, (string full, string shortName)> FriendlyKeys =
        new(StringComparer.OrdinalIgnoreCase)
    {
        { "LMB", ("Clic izquierdo", "Clic izq.") },
        { "Left Button", ("Clic izquierdo", "Clic izq.") },
        { "RMB", ("Clic derecho", "Clic der.") },
        { "Right Button", ("Clic derecho", "Clic der.") },
        { "MMB", ("Clic de la rueda", "Rueda") },
        { "Middle Button", ("Clic de la rueda", "Rueda") },
        { "Forward", ("Botón lateral del mouse (adelante)", "Lateral 2") },
        { "Back", ("Botón lateral del mouse (atrás)", "Lateral 1") },
        { "Scroll", ("Rueda del mouse", "Rueda") },
        { "Scroll Up", ("Rueda del mouse arriba", "Rueda arriba") },
        { "Scroll Down", ("Rueda del mouse abajo", "Rueda abajo") },
        { "Space", ("Espacio", "Espacio") },
        { "Left Shift", ("Shift", "Shift") },
        { "Right Shift", ("Shift", "Shift") },
        { "Left Ctrl", ("Ctrl", "Ctrl") },
        { "Right Ctrl", ("Ctrl", "Ctrl") },
        { "Control", ("Ctrl", "Ctrl") },
        { "Left Alt", ("Alt", "Alt") },
        { "Right Alt", ("Alt", "Alt") },
        { "Escape", ("Esc", "Esc") },
        { "Return", ("Enter", "Enter") },
        { "Backspace", ("Retroceso", "Retroceso") },
        { "Delete", ("Supr", "Supr") },
        { "Caps Lock", ("Bloq Mayús", "Mayús") },
        { "Up Arrow", ("Flecha arriba", "Arriba") },
        { "Down Arrow", ("Flecha abajo", "Abajo") },
        { "Left Arrow", ("Flecha izquierda", "Izq.") },
        { "Right Arrow", ("Flecha derecha", "Der.") },

        // Nombres que da Windows en español según la distribución del teclado.
        { "Barra espaciadora", ("Espacio", "Espacio") },
        { "Intro", ("Enter", "Enter") },
        { "Entrar", ("Enter", "Enter") },
        { "Tabulador", ("Tab", "Tab") },
        { "Control derecho", ("Ctrl", "Ctrl") },
        { "Control izquierdo", ("Ctrl", "Ctrl") },
        { "Alt Gr", ("Alt Gr", "Alt Gr") },
        { "Bloq Mayús", ("Bloq Mayús", "Mayús") },
        { "Bloq Mayus", ("Bloq Mayús", "Mayús") },
        { "Flecha arriba", ("Flecha arriba", "Arriba") },
        { "Flecha abajo", ("Flecha abajo", "Abajo") },
        { "Flecha izquierda", ("Flecha izquierda", "Izq.") },
        { "Flecha derecha", ("Flecha derecha", "Der.") },
    };

    // "Mayúsculas", "Mayusculas", "Mayús", "Mayúsculas derecha"... = Shift (no Bloq Mayús).
    private static bool IsShiftName(string key)
    {
        string k = key.ToLowerInvariant().Replace('ú', 'u');
        return k.StartsWith("mayus") || k.EndsWith("shift");
    }

    // Traduce cada parte ("LMB", "W/A/S/D", "Q | LMB") y deja igual lo que no conoce.
    private static string FriendlyKeyName(string display, bool compact)
    {
        if (string.IsNullOrWhiteSpace(display)) return display;

        string[] options = display.Split(new[] { " | " }, StringSplitOptions.None);

        for (int i = 0; i < options.Length; i++)
        {
            string[] parts = options[i].Split('/');

            for (int j = 0; j < parts.Length; j++)
            {
                string key = parts[j].Trim();
                if (FriendlyKeys.TryGetValue(key, out var names)) parts[j] = compact ? names.shortName : names.full;
                else if (IsShiftName(key)) parts[j] = "Shift";
            }

            options[i] = string.Join("/", parts);
        }

        return string.Join(" | ", options);
    }

    private string FormatKey(string key)
    {
        if (string.IsNullOrWhiteSpace(key) || string.IsNullOrEmpty(_keyboardFormat)) return key;
        return string.Format(_keyboardFormat, key);
    }

    private bool UsingGamepad() => usingGamepad;

    // Grupo de bindings del esquema (Gamepad o Keyboard&Mouse) según el dispositivo en uso.
    private string GetBindingGroup(bool gamepad)
    {
        if (_playerInput == null || _playerInput.actions == null) return null;

        string want = gamepad ? "<Gamepad>" : "<Keyboard>";

        foreach (InputControlScheme scheme in _playerInput.actions.controlSchemes)
            foreach (var req in scheme.deviceRequirements)
                if (!string.IsNullOrEmpty(req.controlPath) &&
                    req.controlPath.StartsWith(want, StringComparison.OrdinalIgnoreCase))
                    return scheme.bindingGroup;

        return null;
    }

    // Xbox o PlayStation según el mando que usa el jugador (KeyboardMouse si no hay mando).
    public ControlScheme GetGamepadBrand()
    {
        Gamepad pad = null;

        if (_playerInput != null)
            foreach (InputDevice device in _playerInput.devices)
                if (device is Gamepad g) { pad = g; break; }

        if (pad == null) pad = Gamepad.current;
        if (pad == null) return ControlScheme.KeyboardMouse;

        return pad is DualShockGamepad ? ControlScheme.PlayStation : ControlScheme.Xbox;
    }

    // Índice del sprite en 'controller icons.png' (controller icons_N).
    private static readonly Dictionary<string, int> SharedIcons = new()
    {
        { "leftstick", 18 }, { "rightstick", 17 }, { "rightstickpress", 16 },
        { "leftstick/right", 4 }, { "leftstick/up", 5 }, { "leftstick/down", 6 }, { "leftstick/left", 7 },
        { "rightstick/right", 0 }, { "rightstick/up", 1 }, { "rightstick/down", 2 }, { "rightstick/left", 3 },
    };

    private static readonly Dictionary<string, int> XboxIcons = new()
    {
        { "buttonwest", 8 }, { "buttonnorth", 9 }, { "buttonsouth", 10 }, { "buttoneast", 11 },
    };

    private static readonly Dictionary<string, int> PlayStationIcons = new()
    {
        { "buttonnorth", 20 }, { "buttoneast", 21 }, { "buttonwest", 22 }, { "buttonsouth", 23 },
        { "leftshoulder", 12 }, { "rightshoulder", 13 }, { "lefttrigger", 14 }, { "righttrigger", 15 },
        { "start", 19 }, { "touchpadbutton", 24 },
    };

    // Primer binding (no compuesto) del dispositivo pedido, sin depender de los grupos.
    private static string GetDisplayByDevice(InputAction action, bool gamepad)
    {
        for (int i = 0; i < action.bindings.Count; i++)
        {
            InputBinding b = action.bindings[i];
            if (b.isComposite || b.isPartOfComposite) continue;

            string p = (b.effectivePath ?? "").ToLowerInvariant();
            bool isKbm = p.StartsWith("<keyboard>") || p.StartsWith("<mouse>");
            bool isPad = p.StartsWith("<gamepad>") || p.Contains("dualshock") || p.Contains("xinput");

            if (gamepad ? isPad : isKbm)
                return action.GetBindingDisplayString(i, InputBinding.DisplayStringOptions.DontIncludeInteractions);
        }
        return null;
    }

    private bool TryGetGamepadLabel(InputAction action, string bindingGroup, bool compact, out string label)
    {
        label = null;

        ControlScheme brand = GetGamepadBrand();
        if (brand == ControlScheme.KeyboardMouse) brand = ControlScheme.Xbox;

        // Con PlayStation se prefieren los bindings propios de PS (ej. panel táctil);
        // con Xbox se ignoran.
        string path = null;
        string psPath = null;
        foreach (InputBinding b in action.bindings)
        {
            if (b.isComposite || b.isPartOfComposite) continue;

            string p = b.effectivePath;
            if (string.IsNullOrEmpty(p)) continue;

            // Un binding sin grupos (mal configurado en el Input Actions) se acepta igual:
            // el filtro por dispositivo de abajo decide si es de mando.
            bool groupOk = string.IsNullOrEmpty(bindingGroup) || string.IsNullOrEmpty(b.groups?.Trim(';')) ||
                           InputBinding.MaskByGroup(bindingGroup).Matches(b);
            if (!groupOk) continue;

            string lower = p.ToLowerInvariant();
            if (lower.StartsWith("<keyboard>") || lower.StartsWith("<mouse>") || lower.StartsWith("<pointer>") ||
                lower.StartsWith("<touchscreen>") || lower.StartsWith("<xr")) continue;

            bool psOnly = lower.StartsWith("<dualshock") || lower.StartsWith("<dualsense");
            if (psOnly)
            {
                if (psPath == null) psPath = p;
                continue;
            }

            if (path == null) path = p;
        }

        if (brand == ControlScheme.PlayStation && psPath != null) path = psPath;
        if (path == null) return false;

        string control = ControlsSchematicLayout.Normalize(path);
        control = control.Substring(control.IndexOf('/') + 1); // quitar "gamepad/"

        var brandIcons = brand == ControlScheme.PlayStation ? PlayStationIcons : XboxIcons;

        if (_gamepadIcons != null &&
            (brandIcons.TryGetValue(control, out int index) || SharedIcons.TryGetValue(control, out index)))
        {
            string sprite = $"<sprite name=\"controller icons_{index}\">";
            if (_iconSizePercent != 100) sprite = $"<size={_iconSizePercent}%>{sprite}</size>";

            label = _showButtonName && !compact
                ? $"{sprite} <b>{ControlsSchematicLayout.GetDisplayName(path, brand)}</b>"
                : sprite;
            return true;
        }

        // Sin icono (ej. LB/RB en Xbox, cruceta): nombre corto en negrita.
        label = "<b>" + ControlsSchematicLayout.GetDisplayName(path, brand) + "</b>";
        return true;
    }

    private bool TryGetKeyboardComposite(InputAction action, string bindingGroup, out string result)
    {
        result = null;

        var bindings = action.bindings;

        for (int i = 0; i < bindings.Count; i++)
        {
            InputBinding composite = bindings[i];

            if (!composite.isComposite) continue;

            bool parentMatches = string.IsNullOrEmpty(bindingGroup) ||
                InputBinding.MaskByGroup(bindingGroup).Matches(composite);

            string up = null;
            string left = null;
            string down = null;
            string right = null;

            for (int j = i + 1; j < bindings.Count; j++)
            {
                InputBinding part = bindings[j];

                if (!part.isPartOfComposite) break;

                bool partMatches = string.IsNullOrEmpty(bindingGroup) ||
                    parentMatches || InputBinding.MaskByGroup(bindingGroup).Matches(part);

                if (!partMatches) continue;

                string path = part.effectivePath;

                if (string.IsNullOrEmpty(path) ||!path.StartsWith("<Keyboard>/",StringComparison.OrdinalIgnoreCase))
                    continue;

                string keyName = action.GetBindingDisplayString(j,
                    InputBinding.DisplayStringOptions.DontIncludeInteractions);

                switch (part.name?.ToLowerInvariant())
                {
                    case "up":
                        up = keyName;
                        break;

                    case "left":
                        left = keyName;
                        break;

                    case "down":
                        down = keyName;
                        break;

                    case "right":
                        right = keyName;
                        break;
                }
            }

            if (up != null && left != null && down != null && right != null)
            {
                result = string.Join("/", new[] { up, left, down, right });

                return true;
            }
        }

        return false;
    }

    private void HandlePlayerSpawned(PlayerControl player)
    {
        SetPlayer(player);
    }

    private void SetPlayer(PlayerControl player)
    {
        _playerControl = player;
        _playerInput = null;

        if (_playerControl == null) return;

        _playerInput = _playerControl.GetComponentInChildren<PlayerInput>(true);

        if (_playerInput == null) _playerInput = _playerControl.GetComponentInParent<PlayerInput>();

        if (_playerInput == null)
        {
            Debug.LogWarning("[InputTextFormatter] PlayerInput not found.", _playerControl);

            return;
        }

        lastControlScheme = _playerInput.currentControlScheme;

        OnBindingChanged?.Invoke();
    }
}
