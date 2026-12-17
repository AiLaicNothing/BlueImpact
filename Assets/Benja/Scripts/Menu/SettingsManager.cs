using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

/// <summary>
/// SettingsManager - Gestor centralizado de configuración
/// DontDestroyOnLoad — colocar en escena MENU
/// </summary>
public class SettingsManager : MonoBehaviour
{
    public static SettingsManager Instance { get; private set; }

    private SettingsData currentSettings;
    private string settingsPath;
    private Audio_Manager audioManager;
    private Resolution[] cachedBestResolutions;

    [SerializeField] private bool autoSaveOnChange = true;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        // El Editor usa su propio archivo: si no, al probar en el Editor (que nunca está en pantalla completa)
        // se guardaba "fullscreen = false" y la build arrancaba en ventana.
        settingsPath = Path.Combine(Application.persistentDataPath, Application.isEditor ? "settings_editor.json" : "settings.json");

        // ✅ CACHEAR RESOLUCIONES ÚNICAS CON MEJOR REFRESH RATE (MÁXIMA PRIMERO)
        cachedBestResolutions = GetBestResolutionsInternal();

        // Algunas plataformas o el editor pueden no informar resoluciones: usar la actual.
        if (cachedBestResolutions == null || cachedBestResolutions.Length == 0)
            cachedBestResolutions = new[] { Screen.currentResolution };

        LoadSettings();
        ApplyAllSettings();

        Debug.Log($"✅ SettingsManager — ruta: {settingsPath}");
    }

    private void Start()
    {
        audioManager = Audio_Manager.Instance;
        if (audioManager == null)
            Debug.LogError("❌ Audio_Manager no encontrado.");

        // Aplicar audio ahora que Audio_Manager ya existe
        ApplyAudioSettings();
    }

    // ==================== LOAD & SAVE ====================

    public void LoadSettings()
    {
        if (File.Exists(settingsPath))
        {
            try
            {
                string json = File.ReadAllText(settingsPath);
                currentSettings = JsonUtility.FromJson<SettingsData>(json);

                // ✅ CRÍTICO: JsonUtility deja en 0 los campos que no existían
                // en el JSON (ej. archivo guardado con versión anterior del juego).
                // SanitizeAfterLoad corrige esos 0s a valores válidos.
                SanitizeAfterLoad();

                Debug.Log("✅ Configuración cargada");
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"⚠️ Error al cargar: {ex.Message} — usando defaults.");
                ResetToDefaultsInternal();
            }
        }
        else
        {
            ResetToDefaultsInternal();
            SaveSettings();
            Debug.Log("✅ Primer arranque — settings.json creado");
        }
    }

    /// <summary>
    /// Corrige valores en 0 que JsonUtility deja cuando el campo no existía
    /// en el JSON guardado (versión anterior del juego, archivo corrupto, etc.)
    /// </summary>
    private void SanitizeAfterLoad()
    {
        ResolveSavedResolution();

        // Imagen: el brillo nunca es 0, así que 0 = archivo antiguo sin estos datos.
        if (currentSettings.display == null || currentSettings.display.brightness <= 0f)
            currentSettings.display = new SettingsData.DisplaySettings();

        var a = currentSettings.audio;

        // Si algún volumen está exactamente en 0 Y no hubo una sesión previa
        // donde el jugador lo bajó a 0 a propósito, lo restauramos al default.
        // Usamos -1 como centinela: si el valor es <= 0 lo tratamos como "nunca guardado".
        // Nota: el jugador SÍ puede querer 0, por eso solo lo corregimos si
        // todos los canales están en 0 al mismo tiempo (señal de JSON sin datos).
        bool allZero = a.masterVolume <= 0f && a.musicVolume <= 0f &&
                       a.sfxVolume <= 0f && a.ambientVolume <= 0f;

        if (allZero)
        {
            Debug.LogWarning("⚠️ Todos los volúmenes estaban en 0 — restaurando defaults de audio.");
            a.masterVolume = 1f;
            a.musicVolume = 1f;
            a.sfxVolume = 1f;
            a.ambientVolume = 1f;
        }

        // Sensibilidad nunca puede ser 0
        if (currentSettings.controls.mouseSensitivity <= 0f)
            currentSettings.controls.mouseSensitivity = 1f;
        if (currentSettings.controls.gamepadSensitivity <= 0f)
            currentSettings.controls.gamepadSensitivity = 1f;


    }

    private void ResetToDefaultsInternal()
    {
        currentSettings = new SettingsData();
        SetDefaultNativeResolution();
    }

    // Default = resolución nativa del monitor del jugador.
    private void SetDefaultNativeResolution()
    {
        int nativeW = Display.main.systemWidth;
        int nativeH = Display.main.systemHeight;

        // Por si el sistema no informa el tamaño (0), usar la del escritorio.
        if (nativeW <= 0 || nativeH <= 0)
        {
            nativeW = Screen.currentResolution.width;
            nativeH = Screen.currentResolution.height;
        }

        int index = FindBestResolutionIndex(nativeW, nativeH);
        if (index < 0)
        {
            index = 0;
            Debug.LogWarning($"Resolución nativa {nativeW}x{nativeH} no encontrada — usando la máxima disponible.");
        }

        SelectResolution(index);
    }

    // Busca ancho x alto en la lista: exacta, o la más grande que quepa. -1 si ninguna.
    private int FindBestResolutionIndex(int width, int height)
    {
        if (width <= 0 || height <= 0) return -1;

        for (int i = 0; i < cachedBestResolutions.Length; i++)
            if (cachedBestResolutions[i].width == width && cachedBestResolutions[i].height == height)
                return i;

        // La lista va de mayor a menor: la primera que quepa es la más grande.
        for (int i = 0; i < cachedBestResolutions.Length; i++)
            if (cachedBestResolutions[i].width <= width && cachedBestResolutions[i].height <= height)
                return i;

        return -1;
    }

    // Guarda índice y ancho x alto juntos para que nunca se desincronicen.
    private void SelectResolution(int index)
    {
        index = Mathf.Clamp(index, 0, cachedBestResolutions.Length - 1);
        var v = currentSettings.video;
        v.resolutionIndex = index;
        v.width = cachedBestResolutions[index].width;
        v.height = cachedBestResolutions[index].height;
    }

    // Al cargar: convierte lo guardado (ancho x alto, o índice de versiones antiguas)
    // en un índice válido para el monitor actual.
    private void ResolveSavedResolution()
    {
        var v = currentSettings.video;
        if (v == null)
        {
            currentSettings.video = new SettingsData.VideoSettings();
            SetDefaultNativeResolution();
            return;
        }

        // Versión nueva: ancho x alto guardado.
        int index = FindBestResolutionIndex(v.width, v.height);

        // Versión antigua: solo índice. Se acepta si es válido y lo migramos a ancho x alto.
        if (index < 0 && v.width <= 0 && v.resolutionIndex >= 0 && v.resolutionIndex < cachedBestResolutions.Length)
            index = v.resolutionIndex;

        if (index < 0)
        {
            // Lo guardado no existe en este monitor (o es más grande): usar la nativa.
            SetDefaultNativeResolution();
            return;
        }

        SelectResolution(index);
    }

    public void SaveSettings()
    {
        try
        {
            string json = JsonUtility.ToJson(currentSettings, true);
            File.WriteAllText(settingsPath, json);
            Debug.Log("✅ Configuración guardada");
        }
        catch (System.Exception ex)
        {
            Debug.LogError($"❌ Error al guardar: {ex.Message}");
        }
    }

    public void ResetToDefaults()
    {
        ResetToDefaultsInternal();
        ApplyAllSettings();
        SaveSettings();
        Debug.Log("✅ Settings reseteados a defaults");
    }

    // ==================== APPLY ====================

    private void ApplyAllSettings()
    {
        ApplyVideoSettings();
        ApplyDisplaySettings();
        ApplyAudioSettings();
    }

    private void ApplyDisplaySettings()
    {
        var d = currentSettings.display;
        DisplaySettingsVolume.Apply(d.brightness, d.contrast, d.saturation);
    }

    private void ApplyVideoSettings()
    {
        var v = currentSettings.video;

        // ✅ USAR RESOLUCIONES CACHEADAS (FILTRADAS)
        if (v.resolutionIndex < 0 || v.resolutionIndex >= cachedBestResolutions.Length)
            SetDefaultNativeResolution();

        var resolution = cachedBestResolutions[v.resolutionIndex];

        // Evita cambios innecesarios (en algunos equipos provocan un parpadeo).
        if (Screen.width == resolution.width && Screen.height == resolution.height && Screen.fullScreen == v.fullscreen)
            return;

        Screen.SetResolution(resolution.width, resolution.height,
            v.fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
    }


    private void ApplyAudioSettings()
    {
        if (audioManager == null) return;
        var a = currentSettings.audio;
        audioManager.SetMasterVolume(a.masterVolume);
        audioManager.SetMusicVolume(a.musicVolume);
        audioManager.SetSFXVolume(a.sfxVolume);
        audioManager.SetAmbientVolume(a.ambientVolume);
    }

    // ==================== GETTERS ====================

    public SettingsData GetSettings() => currentSettings;

    // ✅ OBTENER TODAS LAS RESOLUCIONES DEL SISTEMA
    public Resolution[] GetAvailableResolutions() => Screen.resolutions;

    // ✅ OBTENER RESOLUCIONES FILTRADAS (ÚNICAS + MEJOR REFRESH RATE, MÁXIMA PRIMERO)
    public Resolution[] GetBestResolutions() => cachedBestResolutions;

    // ✅ MÉTODO INTERNO PARA CACHEAR RESOLUCIONES
    private Resolution[] GetBestResolutionsInternal()
    {
        Resolution[] allResolutions = Screen.resolutions;
        var bestByResolution = new Dictionary<string, Resolution>();

        foreach (var res in allResolutions)
        {
            string key = $"{res.width}x{res.height}";

            if (!bestByResolution.ContainsKey(key) ||
                res.refreshRateRatio.numerator > bestByResolution[key].refreshRateRatio.numerator)
            {
                bestByResolution[key] = res;
            }
        }

        // ✅ ORDENAR DE MAYOR A MENOR (máxima primero)
        return bestByResolution.Values.OrderByDescending(r => r.width * r.height).ToArray();
    }

    // ✅ OBTENER STRING DE RESOLUCIÓN
    public string GetResolutionString(int index)
    {
        if (index >= 0 && index < cachedBestResolutions.Length)
        {
            var r = cachedBestResolutions[index];
            return $"{r.width}x{r.height}";
        }
        return "Default";
    }

    // ✅ OBTENER ÍNDICE DE RESOLUCIÓN MÁXIMA
    public int GetMaxResolutionIndex() => 0;

    // ✅ OBTENER ÍNDICE DE RESOLUCIÓN ACTUAL
    public int GetCurrentResolutionIndex()
    {
        for (int i = 0; i < cachedBestResolutions.Length; i++)
        {
            if (cachedBestResolutions[i].width == Screen.width &&
                cachedBestResolutions[i].height == Screen.height)
                return i;
        }
        return GetMaxResolutionIndex(); // Fallback a máxima
    }


    // ==================== VIDEO SETTERS ====================

    public void SetResolution(int index)
    {
        // ✅ VALIDAR CONTRA RESOLUCIONES FILTRADAS
        if (index >= 0 && index < cachedBestResolutions.Length)
        {
            SelectResolution(index);
            ApplyVideoSettings();
            if (autoSaveOnChange) SaveSettings();
            Debug.Log($"✅ Resolución cambiada a: {GetResolutionString(index)}");
        }
        else
        {
            Debug.LogWarning($"⚠️ Índice de resolución inválido: {index}");
        }
    }

    public void SetFullscreen(bool fullscreen)
    {
        currentSettings.video.fullscreen = fullscreen;
        ApplyVideoSettings();
        if (autoSaveOnChange) SaveSettings();
    }

    // ==================== AUDIO SETTERS ====================

    public void SetMasterVolume(float value)
    {
        currentSettings.audio.masterVolume = Mathf.Clamp01(value);
        if (audioManager != null) audioManager.SetMasterVolume(value);
        if (autoSaveOnChange) SaveSettings();
    }

    public void SetMusicVolume(float value)
    {
        currentSettings.audio.musicVolume = Mathf.Clamp01(value);
        if (audioManager != null) audioManager.SetMusicVolume(value);
        if (autoSaveOnChange) SaveSettings();
    }

    public void SetSFXVolume(float value)
    {
        currentSettings.audio.sfxVolume = Mathf.Clamp01(value);
        if (audioManager != null) audioManager.SetSFXVolume(value);
        if (autoSaveOnChange) SaveSettings();
    }

    public void SetAmbientVolume(float value)
    {
        currentSettings.audio.ambientVolume = Mathf.Clamp01(value);
        if (audioManager != null) audioManager.SetAmbientVolume(value);
        if (autoSaveOnChange) SaveSettings();
    }

    // ==================== CONTROLS SETTERS ====================

    public void SetMouseSensitivity(float value)
    {
        currentSettings.controls.mouseSensitivity = Mathf.Clamp(value, MinSensitivity, MaxSensitivity);
        if (autoSaveOnChange) SaveSettings();
    }

    // ==================== IMAGEN ====================

    /// <summary>
    /// Vuelve brillo, contraste y saturación a 100%.
    /// Con includeResolution también pone la resolución nativa y pantalla completa.
    /// </summary>
    public void ResetVideoToDefaults(bool includeResolution)
    {
        currentSettings.display = new SettingsData.DisplaySettings();
        ApplyDisplaySettings();

        if (includeResolution)
        {
            currentSettings.video.fullscreen = new SettingsData.VideoSettings().fullscreen;
            SetDefaultNativeResolution();
            ApplyVideoSettings();
        }

        SaveSettings();
    }

    public void SetBrightness(float value)
    {
        currentSettings.display.brightness = Mathf.Clamp(value, 0.5f, 1.5f);
        ApplyDisplaySettings();
        if (autoSaveOnChange) SaveSettings();
    }

    public void SetContrast(float value)
    {
        currentSettings.display.contrast = Mathf.Clamp(value, 0.5f, 1.5f);
        ApplyDisplaySettings();
        if (autoSaveOnChange) SaveSettings();
    }

    public void SetSaturation(float value)
    {
        currentSettings.display.saturation = Mathf.Clamp(value, 0f, 2f);
        ApplyDisplaySettings();
        if (autoSaveOnChange) SaveSettings();
    }

    public void SetGamepadSensitivity(float value)
    {
        currentSettings.controls.gamepadSensitivity = Mathf.Clamp(value, MinSensitivity, MaxSensitivity);
        if (autoSaveOnChange) SaveSettings();
    }

    // Rango de los sliders de sensibilidad (1 = velocidad original de la cámara).
    public const float MinSensitivity = 0.2f;
    public const float MaxSensitivity = 2f;

    // Lectura rápida para las cámaras (1 si todavía no hay SettingsManager).
    public static float MouseSensitivity =>
        Instance != null && Instance.currentSettings != null ? Instance.currentSettings.controls.mouseSensitivity : 1f;

    public static float GamepadSensitivity =>
        Instance != null && Instance.currentSettings != null ? Instance.currentSettings.controls.gamepadSensitivity : 1f;

    public void SetInvertMouseY(bool invert)
    {
        currentSettings.controls.invertMouseY = invert;
        if (autoSaveOnChange) SaveSettings();
    }

    // ==================== GAMEPLAY SETTERS ====================

    public void SetScreenShake(bool enabled)
    {
        currentSettings.gameplay.screenShake = enabled;
        if (autoSaveOnChange) SaveSettings();
    }

    public void SetScreenShakeIntensity(float value)
    {
        currentSettings.gameplay.screenShakeIntensity = Mathf.Clamp01(value);
        if (autoSaveOnChange) SaveSettings();
    }

    public void SetGameplayDifficulty(float value)
    {
        currentSettings.gameplay.gameplayDifficulty = Mathf.Clamp01(value);
        if (autoSaveOnChange) SaveSettings();
    }
}