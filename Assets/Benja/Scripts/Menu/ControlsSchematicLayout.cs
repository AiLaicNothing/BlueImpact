using System.Collections.Generic;
using UnityEngine;

public enum ControlScheme { KeyboardMouse, Xbox, PlayStation }

/// <summary>
/// Posición de cada botón/tecla en los dibujos del esquema de controles.
/// Coordenadas normalizadas (0-1) con origen ARRIBA a la izquierda.
/// Generado junto con SchematicKeyboardMouse.png, SchematicXbox.png y SchematicPlayStation.png:
/// si se reemplaza un dibujo por otro distinto, hay que ajustar estas posiciones.
/// </summary>
public static class ControlsSchematicLayout
{
    private static readonly Dictionary<string, Vector2> KeyboardMouse = new Dictionary<string, Vector2>
    {
        { "keyboard/0", new Vector2(0.5451f, 0.2635f) },
        { "keyboard/1", new Vector2(0.0880f, 0.2635f) },
        { "keyboard/2", new Vector2(0.1388f, 0.2635f) },
        { "keyboard/3", new Vector2(0.1896f, 0.2635f) },
        { "keyboard/4", new Vector2(0.2403f, 0.2635f) },
        { "keyboard/5", new Vector2(0.2911f, 0.2635f) },
        { "keyboard/6", new Vector2(0.3419f, 0.2635f) },
        { "keyboard/7", new Vector2(0.3927f, 0.2635f) },
        { "keyboard/8", new Vector2(0.4435f, 0.2635f) },
        { "keyboard/9", new Vector2(0.4943f, 0.2635f) },
        { "keyboard/a", new Vector2(0.1261f, 0.5747f) },
        { "keyboard/b", new Vector2(0.3546f, 0.7304f) },
        { "keyboard/backquote", new Vector2(0.0372f, 0.2635f) },
        { "keyboard/backslash", new Vector2(0.7355f, 0.4191f) },
        { "keyboard/backspace", new Vector2(0.7228f, 0.2635f) },
        { "keyboard/c", new Vector2(0.2530f, 0.7304f) },
        { "keyboard/capslock", new Vector2(0.0562f, 0.5747f) },
        { "keyboard/comma", new Vector2(0.5070f, 0.7304f) },
        { "keyboard/contextmenu", new Vector2(0.6149f, 0.8860f) },
        { "keyboard/d", new Vector2(0.2276f, 0.5747f) },
        { "keyboard/e", new Vector2(0.2149f, 0.4191f) },
        { "keyboard/enter", new Vector2(0.7165f, 0.5747f) },
        { "keyboard/equals", new Vector2(0.6466f, 0.2635f) },
        { "keyboard/escape", new Vector2(0.0372f, 0.1000f) },
        { "keyboard/f", new Vector2(0.2784f, 0.5747f) },
        { "keyboard/f1", new Vector2(0.1218f, 0.1000f) },
        { "keyboard/f10", new Vector2(0.6466f, 0.1000f) },
        { "keyboard/f11", new Vector2(0.6974f, 0.1000f) },
        { "keyboard/f12", new Vector2(0.7482f, 0.1000f) },
        { "keyboard/f2", new Vector2(0.1726f, 0.1000f) },
        { "keyboard/f3", new Vector2(0.2234f, 0.1000f) },
        { "keyboard/f4", new Vector2(0.2742f, 0.1000f) },
        { "keyboard/f5", new Vector2(0.3588f, 0.1000f) },
        { "keyboard/f6", new Vector2(0.4096f, 0.1000f) },
        { "keyboard/f7", new Vector2(0.4604f, 0.1000f) },
        { "keyboard/f8", new Vector2(0.5112f, 0.1000f) },
        { "keyboard/f9", new Vector2(0.5959f, 0.1000f) },
        { "keyboard/g", new Vector2(0.3292f, 0.5747f) },
        { "keyboard/h", new Vector2(0.3800f, 0.5747f) },
        { "keyboard/i", new Vector2(0.4689f, 0.4191f) },
        { "keyboard/j", new Vector2(0.4308f, 0.5747f) },
        { "keyboard/k", new Vector2(0.4816f, 0.5747f) },
        { "keyboard/l", new Vector2(0.5324f, 0.5747f) },
        { "keyboard/leftalt", new Vector2(0.1705f, 0.8860f) },
        { "keyboard/leftbracket", new Vector2(0.6212f, 0.4191f) },
        { "keyboard/leftctrl", new Vector2(0.0435f, 0.8860f) },
        { "keyboard/leftmeta", new Vector2(0.1070f, 0.8860f) },
        { "keyboard/leftshift", new Vector2(0.0689f, 0.7304f) },
        { "keyboard/m", new Vector2(0.4562f, 0.7304f) },
        { "keyboard/minus", new Vector2(0.5959f, 0.2635f) },
        { "keyboard/n", new Vector2(0.4054f, 0.7304f) },
        { "keyboard/o", new Vector2(0.5197f, 0.4191f) },
        { "keyboard/p", new Vector2(0.5705f, 0.4191f) },
        { "keyboard/period", new Vector2(0.5578f, 0.7304f) },
        { "keyboard/q", new Vector2(0.1134f, 0.4191f) },
        { "keyboard/quote", new Vector2(0.6339f, 0.5747f) },
        { "keyboard/r", new Vector2(0.2657f, 0.4191f) },
        { "keyboard/rightalt", new Vector2(0.5514f, 0.8860f) },
        { "keyboard/rightbracket", new Vector2(0.6720f, 0.4191f) },
        { "keyboard/rightctrl", new Vector2(0.7419f, 0.8860f) },
        { "keyboard/rightmeta", new Vector2(0.6784f, 0.8860f) },
        { "keyboard/rightshift", new Vector2(0.7038f, 0.7304f) },
        { "keyboard/s", new Vector2(0.1769f, 0.5747f) },
        { "keyboard/semicolon", new Vector2(0.5832f, 0.5747f) },
        { "keyboard/slash", new Vector2(0.6085f, 0.7304f) },
        { "keyboard/space", new Vector2(0.3610f, 0.8860f) },
        { "keyboard/t", new Vector2(0.3165f, 0.4191f) },
        { "keyboard/tab", new Vector2(0.0499f, 0.4191f) },
        { "keyboard/u", new Vector2(0.4181f, 0.4191f) },
        { "keyboard/v", new Vector2(0.3038f, 0.7304f) },
        { "keyboard/w", new Vector2(0.1642f, 0.4191f) },
        { "keyboard/x", new Vector2(0.2023f, 0.7304f) },
        { "keyboard/y", new Vector2(0.3673f, 0.4191f) },
        { "keyboard/z", new Vector2(0.1515f, 0.7304f) },
        { "mouse/backbutton", new Vector2(0.8197f, 0.6401f) },
        { "mouse/forwardbutton", new Vector2(0.8197f, 0.5370f) },
        { "mouse/leftbutton", new Vector2(0.8656f, 0.2959f) },
        { "mouse/middlebutton", new Vector2(0.9034f, 0.2762f) },
        { "mouse/rightbutton", new Vector2(0.9413f, 0.2959f) },
        { "mouse/scroll", new Vector2(0.9034f, 0.2762f) },
        { "mouse/scroll/down", new Vector2(0.9034f, 0.2762f) },
        { "mouse/scroll/up", new Vector2(0.9034f, 0.2762f) },
        { "mouse/scroll/y", new Vector2(0.9034f, 0.2762f) },
    };

    private static readonly Dictionary<string, Vector2> Xbox = new Dictionary<string, Vector2>
    {
        { "gamepad/buttoneast", new Vector2(0.7870f, 0.4375f) },
        { "gamepad/buttonnorth", new Vector2(0.7250f, 0.3406f) },
        { "gamepad/buttonsouth", new Vector2(0.7250f, 0.5344f) },
        { "gamepad/buttonwest", new Vector2(0.6630f, 0.4375f) },
        { "gamepad/dpad", new Vector2(0.3750f, 0.5906f) },
        { "gamepad/dpad/down", new Vector2(0.3750f, 0.6594f) },
        { "gamepad/dpad/left", new Vector2(0.3310f, 0.5906f) },
        { "gamepad/dpad/right", new Vector2(0.4190f, 0.5906f) },
        { "gamepad/dpad/up", new Vector2(0.3750f, 0.5219f) },
        { "gamepad/leftshoulder", new Vector2(0.2520f, 0.2375f) },
        { "gamepad/leftstick", new Vector2(0.2750f, 0.4375f) },
        { "gamepad/leftstickpress", new Vector2(0.2750f, 0.4375f) },
        { "gamepad/lefttrigger", new Vector2(0.2500f, 0.1172f) },
        { "gamepad/rightshoulder", new Vector2(0.7470f, 0.2375f) },
        { "gamepad/rightstick", new Vector2(0.6250f, 0.5969f) },
        { "gamepad/rightstickpress", new Vector2(0.6250f, 0.5969f) },
        { "gamepad/righttrigger", new Vector2(0.7500f, 0.1172f) },
        { "gamepad/select", new Vector2(0.4400f, 0.4375f) },
        { "gamepad/start", new Vector2(0.5600f, 0.4375f) },
    };

    private static readonly Dictionary<string, Vector2> PlayStation = new Dictionary<string, Vector2>
    {
        { "gamepad/buttoneast", new Vector2(0.8030f, 0.4453f) },
        { "gamepad/buttonnorth", new Vector2(0.7450f, 0.3547f) },
        { "gamepad/buttonsouth", new Vector2(0.7450f, 0.5359f) },
        { "gamepad/buttonwest", new Vector2(0.6870f, 0.4453f) },
        { "gamepad/dpad", new Vector2(0.2550f, 0.4453f) },
        { "gamepad/dpad/down", new Vector2(0.2550f, 0.5109f) },
        { "gamepad/dpad/left", new Vector2(0.2130f, 0.4453f) },
        { "gamepad/dpad/right", new Vector2(0.2970f, 0.4453f) },
        { "gamepad/dpad/up", new Vector2(0.2550f, 0.3797f) },
        { "gamepad/leftshoulder", new Vector2(0.2450f, 0.2313f) },
        { "gamepad/leftstick", new Vector2(0.3850f, 0.6484f) },
        { "gamepad/leftstickpress", new Vector2(0.3850f, 0.6484f) },
        { "gamepad/lefttrigger", new Vector2(0.2450f, 0.1219f) },
        { "gamepad/rightshoulder", new Vector2(0.7550f, 0.2313f) },
        { "gamepad/rightstick", new Vector2(0.6150f, 0.6484f) },
        { "gamepad/rightstickpress", new Vector2(0.6150f, 0.6484f) },
        { "gamepad/righttrigger", new Vector2(0.7550f, 0.1219f) },
        { "gamepad/select", new Vector2(0.3350f, 0.3359f) },
        { "gamepad/start", new Vector2(0.6650f, 0.3359f) },
        { "gamepad/touchpad", new Vector2(0.5000f, 0.3984f) },
        { "gamepad/touchpadbutton", new Vector2(0.5000f, 0.3984f) },
    };

    /// <summary>
    /// Convierte un path del Input System ("&lt;Keyboard&gt;/w", "&lt;Gamepad&gt;/buttonSouth",
    /// "&lt;XInputController&gt;/leftStick/up"...) en una posición del dibujo.
    /// </summary>
    public static bool TryGetPosition(string path, ControlScheme scheme, out Vector2 normalized)
    {
        normalized = default;
        if (string.IsNullOrEmpty(path)) return false;

        string key = Normalize(path);
        var map = scheme == ControlScheme.Xbox ? Xbox
                : scheme == ControlScheme.PlayStation ? PlayStation
                : KeyboardMouse;

        // Si no existe tal cual, probar quitando partes del final ("leftStick/up" -> "leftStick").
        while (!string.IsNullOrEmpty(key))
        {
            if (map.TryGetValue(key, out normalized)) return true;
            int slash = key.LastIndexOf('/');
            if (slash <= 0) break;
            key = key.Substring(0, slash);
        }
        return false;
    }

    public static string Normalize(string path)
    {
        path = path.Trim();
        string device = "";
        string rest = path;

        if (path.StartsWith("<"))
        {
            int close = path.IndexOf('>');
            if (close > 0)
            {
                device = path.Substring(1, close - 1).ToLowerInvariant();
                rest = path.Substring(close + 1).TrimStart('/');
            }
        }

        rest = rest.ToLowerInvariant();

        if (device.Contains("mouse")) return "mouse/" + rest;
        if (device.Contains("keyboard")) return "keyboard/" + rest;
        // Cualquier mando (Gamepad, XInputController, DualShockGamepad, DualSense...) usa el mismo mapa.
        return "gamepad/" + rest;
    }

    // ---------- Nombres para mostrar ----------

    private static readonly Dictionary<string, string> XboxNames = new Dictionary<string, string>
    {
        { "buttonsouth", "A" }, { "buttoneast", "B" }, { "buttonwest", "X" }, { "buttonnorth", "Y" },
        { "leftshoulder", "LB" }, { "rightshoulder", "RB" }, { "lefttrigger", "LT" }, { "righttrigger", "RT" },
        { "leftstick", "Stick izquierdo" }, { "rightstick", "Stick derecho" },
        { "leftstickpress", "LS (presionar)" }, { "rightstickpress", "RS (presionar)" },
        { "start", "Menú" }, { "select", "Vista" },
        { "dpad", "Cruceta" }, { "dpad/up", "Cruceta arriba" }, { "dpad/down", "Cruceta abajo" },
        { "dpad/left", "Cruceta izquierda" }, { "dpad/right", "Cruceta derecha" },
    };

    // Nombres oficiales de PlayStation en español.
    private static readonly Dictionary<string, string> PlayStationNames = new Dictionary<string, string>
    {
        { "buttonsouth", "Equis" }, { "buttoneast", "Círculo" }, { "buttonwest", "Cuadrado" }, { "buttonnorth", "Triángulo" },
        { "leftshoulder", "L1" }, { "rightshoulder", "R1" }, { "lefttrigger", "L2" }, { "righttrigger", "R2" },
        { "leftstick", "Joystick izquierdo" }, { "rightstick", "Joystick derecho" },
        { "leftstickpress", "L3" }, { "rightstickpress", "R3" },
        { "touchpadbutton", "Panel táctil" },
        { "dpad", "Botones de dirección" }, { "dpad/up", "Arriba" }, { "dpad/down", "Abajo" },
        { "dpad/left", "Izquierda" }, { "dpad/right", "Derecha" },
        // start / select dependen del modelo: ver PlayStationSystemName.
    };

    // PS5 (DualSense): Opciones / Crear. PS4 (DualShock 4): OPTIONS / SHARE.
    private static string PlayStationSystemName(string control)
    {
        var pad = UnityEngine.InputSystem.Gamepad.current;
        bool ps5 = pad != null && pad.GetType().Name.Contains("DualSense");

        if (control == "start") return ps5 ? "Opciones" : "OPTIONS";
        if (control == "select") return ps5 ? "Crear" : "SHARE";
        return null;
    }

    private static readonly Dictionary<string, string> KeyboardNames = new Dictionary<string, string>
    {
        { "space", "Espacio" }, { "leftshift", "Shift" }, { "rightshift", "Shift Der" },
        { "leftctrl", "Ctrl" }, { "rightctrl", "Ctrl Der" }, { "leftalt", "Alt" }, { "rightalt", "AltGr" },
        { "enter", "Enter" }, { "escape", "Esc" }, { "tab", "Tab" }, { "backspace", "Borrar" }, { "capslock", "Bloq Mayús" },
        { "leftbutton", "Clic Izq" }, { "rightbutton", "Clic Der" }, { "middlebutton", "Rueda (clic)" },
        { "scroll", "Rueda" }, { "scroll/y", "Rueda" }, { "scroll/up", "Rueda Arriba" }, { "scroll/down", "Rueda Abajo" },
        { "forwardbutton", "Lateral 2" }, { "backbutton", "Lateral 1" },
        { "semicolon", "Ñ" }, { "uparrow", "Flecha Arriba" }, { "downarrow", "Flecha Abajo" }, { "leftarrow", "Flecha Izq" }, { "rightarrow", "Flecha Der" },
    };

    /// <summary>Nombre corto de un binding según el tipo de control.</summary>
    public static string GetDisplayName(string path, ControlScheme scheme)
    {
        if (string.IsNullOrEmpty(path)) return Loc.T("Sin asignar");

        string key = Normalize(path);
        int slash = key.IndexOf('/');
        string control = slash >= 0 ? key.Substring(slash + 1) : key;

        var names = key.StartsWith("gamepad/")
            ? (scheme == ControlScheme.PlayStation ? PlayStationNames : XboxNames)
            : KeyboardNames;

        if (names.TryGetValue(control, out string name)) return Loc.T(name);

        if (scheme == ControlScheme.PlayStation && key.StartsWith("gamepad/"))
        {
            string system = PlayStationSystemName(control);
            if (system != null) return Loc.T(system);
        }
        if (control.Length == 1) return control.ToUpperInvariant();   // letras y números
        if (control.StartsWith("f") && int.TryParse(control.Substring(1), out _)) return control.ToUpperInvariant(); // F1..F12
        return char.ToUpperInvariant(control[0]) + control.Substring(1);
    }
}
