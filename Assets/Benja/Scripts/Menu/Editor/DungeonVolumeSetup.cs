#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Configura el perfil del Volume seleccionado con el look "mazmorra medieval mágica".
/// Menú: BlueImpact/Post-Process/Configurar Volume seleccionado (Mazmorra)
/// Se puede deshacer con Ctrl+Z.
/// </summary>
public static class DungeonVolumeSetup
{
    private const string MenuPath = "BlueImpact/Post-Process/Configurar Volume seleccionado (Mazmorra)";

    [MenuItem(MenuPath)]
    private static void Configure()
    {
        Volume volume = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponent<Volume>() : null;
        if (volume == null || volume.sharedProfile == null)
        {
            EditorUtility.DisplayDialog("Post-Process", "Selecciona en la jerarquía un objeto con Volume y un perfil asignado (por ejemplo Global Volume).", "OK");
            return;
        }

        VolumeProfile profile = volume.sharedProfile;
        Undo.RegisterCompleteObjectUndo(profile, "Configurar Volume Mazmorra");

        // ---------- TONEMAPPING ----------
        var tone = Get<Tonemapping>(profile);
        Set(tone.mode, TonemappingMode.Neutral);

        // ---------- BLOOM ----------
        // Solo brilla lo que tenga emisión HDR (magia, cristales, antorchas).
        var bloom = Get<Bloom>(profile);
        Set(bloom.threshold, 1f);
        Set(bloom.intensity, 1f);
        Set(bloom.scatter, 0.7f);
        Set(bloom.tint, new Color(1f, 0.95f, 0.88f));   // un poco cálido
        Set(bloom.highQualityFiltering, true);

        // ---------- COLOR ADJUSTMENTS ----------
        // Post Exposure lo maneja el slider de brillo del jugador.
        var ca = Get<ColorAdjustments>(profile);
        Set(ca.contrast, 15f);
        Set(ca.saturation, 10f);

        // ---------- VIGNETTE ----------
        var vig = Get<Vignette>(profile);
        Set(vig.color, new Color(0.04f, 0.03f, 0.08f)); // negro con un toque morado
        Set(vig.intensity, 0.3f);
        Set(vig.smoothness, 0.4f);
        Set(vig.rounded, false);

        // ---------- SPLIT TONING ----------
        // Sombras frías (piedra, magia) y luces cálidas (antorchas).
        var split = Get<SplitToning>(profile);
        Set(split.shadows, new Color(0.42f, 0.40f, 0.62f));
        Set(split.highlights, new Color(0.80f, 0.66f, 0.50f));
        Set(split.balance, -20f);

        // ---------- SHADOWS / MIDTONES / HIGHLIGHTS ----------
        // Sombras con tinte azul en vez de negro puro (se leen mejor).
        var smh = Get<ShadowsMidtonesHighlights>(profile);
        Set(smh.shadows, new Vector4(0.95f, 0.97f, 1.08f, 0f));

        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();

        Debug.Log($"[DungeonVolumeSetup] Perfil '{profile.name}' configurado.", profile);
    }

    [MenuItem(MenuPath, true)]
    private static bool Validate() =>
        Selection.activeGameObject != null && Selection.activeGameObject.GetComponent<Volume>() != null;

    // Devuelve el override del perfil o lo agrega como sub-asset si no existe.
    private static T Get<T>(VolumeProfile profile) where T : VolumeComponent
    {
        if (!profile.TryGet(out T component))
        {
            component = profile.Add<T>(false);
            component.name = typeof(T).Name;
            if (EditorUtility.IsPersistent(profile))
                AssetDatabase.AddObjectToAsset(component, profile);
        }

        component.active = true;
        Undo.RecordObject(component, "Configurar Volume Mazmorra");
        EditorUtility.SetDirty(component);
        return component;
    }

    private static void Set<T>(VolumeParameter<T> parameter, T value)
    {
        parameter.overrideState = true;
        parameter.value = value;
    }
}
#endif
