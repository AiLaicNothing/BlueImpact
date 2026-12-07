using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Brillo, contraste y saturación elegidos por el jugador.
/// Crea su propio Volume global (prioridad alta, DontDestroyOnLoad) que funciona
/// en el menú y en el juego sin tocar el Volume de Persistent_Scene.
/// Contraste y saturación se SUMAN a los del Volume del juego (no los pisan).
/// </summary>
public class DisplaySettingsVolume : MonoBehaviour
{
    private const float Priority = 1000f;

    // Rango de cada ajuste con el slider al mínimo o al máximo.
    private const float ExposureRange = 1f;    // EV: brillo 50% = -1, 150% = +1
    private const float ContrastRange = 50f;   // contraste 50% = -50, 150% = +50
    private const float SaturationRange = 100f; // saturación 0% = -100 (gris), 200% = +100

    private static DisplaySettingsVolume instance;

    private Volume volume;
    private ColorAdjustments adjustments;

    private float brightness = 1f, contrast = 1f, saturation = 1f;

    public static void Apply(float brightness, float contrast, float saturation)
    {
        EnsureInstance();
        instance.brightness = brightness;
        instance.contrast = contrast;
        instance.saturation = saturation;
        instance.Refresh();
    }

    private static void EnsureInstance()
    {
        if (instance != null) return;

        var go = new GameObject("[Display Settings Volume]");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<DisplaySettingsVolume>();
        instance.Build();
    }

    private void Build()
    {
        volume = gameObject.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = Priority;
        volume.weight = 1f;

        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        profile.name = "Display Settings (runtime)";
        volume.sharedProfile = profile;

        // Solo se activan los 3 parámetros que controla el jugador;
        // el resto (Hue Shift, Color Filter) queda en manos del Volume del juego.
        adjustments = profile.Add<ColorAdjustments>(false);
        adjustments.postExposure.overrideState = true;
        adjustments.contrast.overrideState = true;
        adjustments.saturation.overrideState = true;
    }

    private void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
    private void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

    // Al cargar una escena puede aparecer otro Volume (Persistent, zonas): recalcular la base.
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Refresh();

    private void Refresh()
    {
        if (adjustments == null) return;

        GetBaseValues(out float baseExposure, out float baseContrast, out float baseSaturation);

        adjustments.postExposure.value = baseExposure + (brightness - 1f) * 2f * ExposureRange;
        adjustments.contrast.value = Mathf.Clamp(baseContrast + (contrast - 1f) * 2f * ContrastRange, -100f, 100f);
        adjustments.saturation.value = Mathf.Clamp(baseSaturation + (saturation - 1f) * SaturationRange, -100f, 100f);
    }

    // Valores del Volume global del juego con más prioridad (el de Persistent_Scene).
    private void GetBaseValues(out float exposure, out float contrastValue, out float saturationValue)
    {
        exposure = 0f;
        contrastValue = 0f;
        saturationValue = 0f;

        Volume best = null;
        ColorAdjustments bestCA = null;

        foreach (Volume v in FindObjectsByType<Volume>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (v == volume || !v.isGlobal || !v.enabled) continue;

            VolumeProfile p = v.sharedProfile;
            if (p == null || !p.TryGet(out ColorAdjustments ca) || !ca.active) continue;

            if (best == null || v.priority > best.priority)
            {
                best = v;
                bestCA = ca;
            }
        }

        if (bestCA == null) return;

        if (bestCA.postExposure.overrideState) exposure = bestCA.postExposure.value;
        if (bestCA.contrast.overrideState) contrastValue = bestCA.contrast.value;
        if (bestCA.saturation.overrideState) saturationValue = bestCA.saturation.value;
    }
}
