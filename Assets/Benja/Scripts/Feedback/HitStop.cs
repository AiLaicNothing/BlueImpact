using System.Collections;
using UnityEngine;

/// <summary>
/// "Hit stop": congela (o casi) el juego unas centésimas de segundo al golpear,
/// para que cada impacto se sienta con peso.
///
/// Uso:  HitStop.Trigger(0.06f);
///
/// Seguro con los menús:
/// - No hace nada si el juego ya está en pausa (timeScale 0) o hay un panel / cinemática.
/// - Al terminar solo restaura el tiempo si nadie lo cambió mientras tanto
///   (si se abrió la pausa durante el hit stop, la pausa se respeta).
/// - Varios golpes a la vez (un área que pega a 5 enemigos) se juntan en uno solo.
/// - Golpes muy seguidos (daño por segundo) no encadenan congelones.
/// </summary>
public static class HitStop
{
    // Ajustes globales (se pueden cambiar desde otro script si hace falta).
    public static bool Enabled = true;
    /// <summary>Velocidad del juego durante el hit stop (0 = congelado total).</summary>
    public static float FrozenTimeScale = 0.02f;
    /// <summary>Tiempo mínimo entre dos hit stops (segundos reales).</summary>
    public static float MinInterval = 0.07f;
    /// <summary>Límite de seguridad para un solo hit stop.</summary>
    public static float MaxDuration = 0.3f;

    private static HitStopRunner runner;
    private static float endTime;          // tiempo real en que termina el actual
    private static float lastEndTime = -10f;
    private static float appliedScale = -1f;
    private static float previousScale = 1f;
    private static bool active;

    public static bool IsActive => active;

    /// <summary>
    /// Pide un hit stop. 'duration' en segundos reales (0.04 – 0.12 suele estar bien).
    /// 'force' ignora el intervalo mínimo (para golpes finales o de jefe).
    /// </summary>
    public static void Trigger(float duration, bool force = false)
    {
        if (!Enabled || duration <= 0f) return;
        if (!CanRun()) return;

        duration = Mathf.Min(duration, MaxDuration);
        float now = Time.unscaledTime;

        if (active)
        {
            // Ya hay uno en curso: alargarlo si este es más fuerte.
            endTime = Mathf.Max(endTime, now + duration);
            return;
        }

        if (!force && now - lastEndTime < MinInterval) return;

        EnsureRunner();

        previousScale = Time.timeScale;
        appliedScale = Mathf.Min(FrozenTimeScale, previousScale);
        Time.timeScale = appliedScale;

        endTime = now + duration;
        active = true;
        runner.Run();
    }

    private static bool CanRun()
    {
        // En pausa o en cámara lenta "de sistema" no tocamos el tiempo.
        if (Time.timeScale <= 0f) return false;

        var gm = GameModeManager.Instance;
        if (gm != null && gm.CurrentMode != GameMode.Gameplay) return false;

        if (DeathScreenUI.IsPlayerDead) return false;

        return true;
    }

    private static void EnsureRunner()
    {
        if (runner != null) return;

        var go = new GameObject("[HitStop]");
        Object.DontDestroyOnLoad(go);
        go.hideFlags = HideFlags.HideInHierarchy;
        runner = go.AddComponent<HitStopRunner>();
    }

    /// <summary>Termina el hit stop ya (por ejemplo, al abrir un menú o cambiar de escena).</summary>
    public static void Cancel()
    {
        if (!active) return;
        Finish();
    }

    private static void Finish()
    {
        // Solo restaurar si el tiempo sigue siendo el nuestro: si alguien pausó
        // (timeScale 0) o cambió la velocidad mientras tanto, no se lo pisamos.
        if (Mathf.Approximately(Time.timeScale, appliedScale))
            Time.timeScale = previousScale > 0f ? previousScale : 1f;

        active = false;
        appliedScale = -1f;
        lastEndTime = Time.unscaledTime;
    }

    private class HitStopRunner : MonoBehaviour
    {
        private Coroutine routine;

        public void Run()
        {
            if (routine != null) StopCoroutine(routine);
            routine = StartCoroutine(Wait());
        }

        private IEnumerator Wait()
        {
            while (active && Time.unscaledTime < endTime)
            {
                // Si se abre un panel o cinemática a mitad, cortar ya.
                var gm = GameModeManager.Instance;
                if (gm != null && gm.CurrentMode != GameMode.Gameplay) break;

                yield return null;
            }

            if (active) Finish();
            routine = null;
        }

        private void OnDisable()
        {
            if (active) Finish();
        }
    }
}
