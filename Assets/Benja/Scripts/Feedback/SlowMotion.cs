using System.Collections;
using UnityEngine;

/// <summary>
/// Cámara lenta breve para momentos importantes (último enemigo de una emboscada, muerte de un jefe).
///
/// Uso:  SlowMotion.Trigger(0.3f, 0.6f);   // 30% de velocidad, 0.6 s reales, vuelve suave a 1.
///
/// Seguro con el resto del juego:
/// - Si hay un hit stop en curso, espera a que termine y luego empieza.
/// - Si alguien pausa (timeScale 0) o cambia el tiempo, no se lo pisa: se detiene sin tocar nada.
/// - Ajusta el paso de física mientras dura para que no se vea a saltos, y lo devuelve al final.
/// </summary>
public static class SlowMotion
{
    public static bool Enabled = true;

    private static Runner runner;

    public static bool IsActive => runner != null && runner.Active;

    /// <param name="scale">Velocidad del juego (0.3 = 30%).</param>
    /// <param name="duration">Segundos reales en cámara lenta.</param>
    /// <param name="recover">Segundos reales para volver suave a velocidad normal.</param>
    public static void Trigger(float scale, float duration, float recover = 0.25f)
    {
        if (!Enabled || duration <= 0f) return;

        // En menús no (en cinemática sí: el último golpe puede dar paso a una).
        var gm = GameModeManager.Instance;
        if (gm != null && gm.CurrentMode == GameMode.UI) return;

        if (runner == null)
        {
            var go = new GameObject("[SlowMotion]");
            Object.DontDestroyOnLoad(go);
            go.hideFlags = HideFlags.HideInHierarchy;
            runner = go.AddComponent<Runner>();
        }

        runner.Play(Mathf.Clamp(scale, 0.05f, 1f), duration, Mathf.Max(0f, recover));
    }

    private class Runner : MonoBehaviour
    {
        public bool Active { get; private set; }

        private Coroutine routine;
        private float lastSet = -1f;
        private float baseFixedDelta = -1f;

        public void Play(float scale, float duration, float recover)
        {
            if (routine != null) StopCoroutine(routine);
            routine = StartCoroutine(Run(scale, duration, recover));
        }

        private IEnumerator Run(float scale, float duration, float recover)
        {
            Active = true;

            // Esperar a que termine un hit stop (máx. 0.5 s por seguridad).
            float waitLimit = Time.unscaledTime + 0.5f;
            while (HitStop.IsActive && Time.unscaledTime < waitLimit) yield return null;

            // En pausa no se empieza.
            if (Time.timeScale <= 0f) { End(false); yield break; }

            if (baseFixedDelta < 0f) baseFixedDelta = Time.fixedDeltaTime;

            Set(scale);

            float elapsed = 0f;
            float total = duration + recover;

            while (elapsed < total)
            {
                yield return null;

                // Un hit stop a mitad: él devuelve después nuestro valor; mientras tanto, esperar.
                if (HitStop.IsActive) continue;

                // Alguien cambió el tiempo (pausa, otro efecto): no pelear, solo salir.
                if (!Mathf.Approximately(Time.timeScale, lastSet))
                {
                    End(false);
                    yield break;
                }

                elapsed += Time.unscaledDeltaTime;

                float k = elapsed <= duration ? 0f : Mathf.Clamp01((elapsed - duration) / Mathf.Max(0.0001f, recover));
                Set(Mathf.Lerp(scale, 1f, k * k * (3f - 2f * k)));
            }

            End(true);
        }

        private void Set(float value)
        {
            Time.timeScale = value;
            Time.fixedDeltaTime = baseFixedDelta * value;
            lastSet = value;
        }

        private void End(bool restoreTime)
        {
            if (restoreTime && Mathf.Approximately(Time.timeScale, lastSet))
                Time.timeScale = 1f;

            // El paso de física siempre vuelve a su valor original.
            if (baseFixedDelta > 0f) Time.fixedDeltaTime = baseFixedDelta;

            lastSet = -1f;
            Active = false;
            routine = null;
        }

        private void OnDisable()
        {
            if (Active) End(true);
        }
    }
}
