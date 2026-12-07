/// <summary>
/// 📊 SettingsData - Estructura serializable de configuración
///
/// Audio simplificado: Master, Music, SFX, Ambient
/// </summary>
[System.Serializable]
public class SettingsData
{
    [System.Serializable]
    public class VideoSettings
    {
        // Se guarda como ancho x alto (no depende del monitor).
        // resolutionIndex es la posición en la lista actual; se recalcula al cargar.
        public int width = 0;
        public int height = 0;
        public int resolutionIndex = 0;
        public bool fullscreen = true;
    }

    [System.Serializable]
    public class DisplaySettings
    {
        // 1 = sin cambios. Se aplican con un Volume propio (DisplaySettingsVolume).
        public float brightness = 1f;   // 0.5 - 1.5
        public float contrast = 1f;     // 0.5 - 1.5
        public float saturation = 1f;   // 0 - 2
    }

    [System.Serializable]
    public class AudioSettings
    {
        public float masterVolume = 1f;   // AudioMixer: "MasterVolume"
        public float musicVolume = 1f;   // AudioMixer: "MusicVolume"
        public float sfxVolume = 1f;   // AudioMixer: "SFXVolume"
        public float ambientVolume = 1f;   // AudioMixer: "AmbientVolume"
    }

    [System.Serializable]
    public class ControlsSettings
    {
        public float mouseSensitivity = 1f;
        public float gamepadSensitivity = 1f;
        public bool invertMouseY = false;
        // keyBindings se persiste en PlayerPrefs via InputRebindingManager
    }

    [System.Serializable]
    public class GameplaySettings
    {
        public bool screenShake = true;
        public float screenShakeIntensity = 1f;
        public bool autoSave = true;
        public float gameplayDifficulty = 1f;
    }

    public VideoSettings video = new();
    public DisplaySettings display = new();
    public AudioSettings audio = new();
    public ControlsSettings controls = new();
    public GameplaySettings gameplay = new();
}       