using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// Sacudida de cámara y vibración del mando para el combate.
/// No necesita referencias: crea su propia fuente de impulso "uniforme"
/// (la sienten todas las cámaras con CinemachineImpulseListener, estén donde estén).
///
/// Uso:
///   CombatFeedback.Shake(0.3f);
///   CombatFeedback.Rumble(0.3f, 0.5f, 0.12f);
/// </summary>
public static class CombatFeedback
{
    public static bool ShakeEnabled = true;
    public static bool RumbleEnabled = true;

    private static CinemachineImpulseSource impulse;

    public static void Shake(float force)
    {
        if (!ShakeEnabled || force <= 0f || !InGameplay()) return;

        EnsureImpulse();
        impulse.GenerateImpulse(force);
    }

    // Sacudida larga (impactos de habilidades): tiembla durante 'duration' y se va apagando.
    public static void Shake(float force, float duration)
    {
        if (!ShakeEnabled || force <= 0f || !InGameplay()) return;

        EnsureImpulse();
        var def = impulse.ImpulseDefinition;
        float oldDuration = def.ImpulseDuration;
        var oldShape = def.ImpulseShape;

        def.ImpulseDuration = Mathf.Max(0.05f, duration);
        def.ImpulseShape = duration > 0.3f ? CinemachineImpulseDefinition.ImpulseShapes.Rumble : CinemachineImpulseDefinition.ImpulseShapes.Bump;
        impulse.GenerateImpulse(force);

        def.ImpulseDuration = oldDuration;
        def.ImpulseShape = oldShape;
    }

    public static void ShakeAnyMode(float force)
    {
        if (!ShakeEnabled || force <= 0f) return;

        EnsureImpulse();
        impulse.GenerateImpulse(force);
    }

    public static void Rumble(float low, float high, float duration)
    {
        if (!RumbleEnabled || !InGameplay()) return;
        PuzzleFeedback.Rumble(low, high, duration);
    }

    private static bool InGameplay()
    {
        var gm = GameModeManager.Instance;
        return gm == null || gm.CurrentMode == GameMode.Gameplay;
    }

    private static void EnsureImpulse()
    {
        if (impulse != null) return;

        var go = new GameObject("[CombatFeedback Impulse]");
        Object.DontDestroyOnLoad(go);
        go.hideFlags = HideFlags.HideInHierarchy;

        impulse = go.AddComponent<CinemachineImpulseSource>();
        var def = impulse.ImpulseDefinition;
        def.ImpulseChannel = 1;                                           // canal por defecto de los listeners
        def.ImpulseType = CinemachineImpulseDefinition.ImpulseTypes.Uniform; // sin atenuación por distancia
        def.ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Bump;
        def.ImpulseDuration = 0.18f;
        impulse.DefaultVelocity = new Vector3(0.6f, -1f, 0f);             // golpe hacia abajo con algo de lado
    }
}
