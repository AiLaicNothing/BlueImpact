using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Cinemachine;

/// <summary>
/// Feedback compartido de los puzzles (palancas, placas, puertas, plataformas):
/// audio 3D, sacudida de cámara, vibración del mando y avisos en pantalla.
/// Todo es opcional: si falta el clip o la referencia, simplemente no hace nada.
/// </summary>
public static class PuzzleFeedback
{
    private static QuestPanelUI toastUI;
    private static PuzzleFeedbackRunner runner;

    public static void Play(AudioClip clip, Vector3 position, AudioSource source = null, float volume = 1f)
    {
        if (clip == null) return;

        if (source != null)
            source.PlayOneShot(clip, volume);
        else if (Audio_Manager.Instance != null)
            Audio_Manager.Instance.PlaySFX3D(clip, position, volume);
        else
            AudioSource.PlayClipAtPoint(clip, position, volume);
    }

    /// <summary>La cámara necesita la extensión CinemachineImpulseListener para sentirlo.</summary>
    public static void Shake(CinemachineImpulseSource source, float force)
    {
        if (source != null && force > 0f)
            source.GenerateImpulse(force);
    }

    public static void Rumble(float low, float high, float duration)
    {
        if (Gamepad.current == null || duration <= 0f) return;

        if (runner == null)
        {
            var go = new GameObject("PuzzleFeedbackRunner") { hideFlags = HideFlags.HideInHierarchy };
            Object.DontDestroyOnLoad(go);
            runner = go.AddComponent<PuzzleFeedbackRunner>();
        }

        runner.Rumble(low, high, duration);
    }

    // ---------- LOOPS DE MOVIMIENTO (puertas, plataformas, ascensores) ----------

    /// <summary>Reproduce un clip en loop en el AudioSource (arrastre de piedra, cadenas...).</summary>
    public static void StartLoop(AudioSource source, AudioClip clip)
    {
        if (source == null || clip == null) return;

        source.clip = clip;
        source.loop = true;
        source.Play();
    }

    /// <summary>Corta el loop solo si ese AudioSource está sonando ese clip.</summary>
    public static void StopLoop(AudioSource source, AudioClip clip)
    {
        if (source == null || clip == null) return;

        if (source.clip == clip) source.Stop();
        source.loop = false;
    }

    // ---------- PALANCAS ----------

    /// <summary>
    /// Gira un pivote hasta 'target'. accelerate = arranca lento y acelera (tirón de palanca);
    /// si no, entra y sale suave (vuelta a su lugar).
    /// </summary>
    public static IEnumerator RotatePivot(Transform pivot, Quaternion target, float duration, bool accelerate)
    {
        if (pivot == null) yield break;

        Quaternion from = pivot.localRotation;
        float t = 0f;

        while (t < duration)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / duration);
            k = accelerate ? k * k : Mathf.SmoothStep(0f, 1f, k);
            pivot.localRotation = Quaternion.Slerp(from, target, k);
            yield return null;
        }

        pivot.localRotation = target;
    }

    public static void Toast(string message)
    {
        if (string.IsNullOrEmpty(message)) return;

        if (toastUI == null)
            toastUI = Object.FindFirstObjectByType<QuestPanelUI>(FindObjectsInactive.Include);

        toastUI?.ShowToast(message);
    }
}

// Solo existe para correr la corrutina de vibración (lo crea PuzzleFeedback en runtime).
public class PuzzleFeedbackRunner : MonoBehaviour
{
    private Coroutine routine;

    public void Rumble(float low, float high, float duration)
    {
        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(RumbleRoutine(low, high, duration));
    }

    private IEnumerator RumbleRoutine(float low, float high, float duration)
    {
        Gamepad.current?.SetMotorSpeeds(low, high);
        yield return new WaitForSecondsRealtime(duration);
        Gamepad.current?.SetMotorSpeeds(0f, 0f);
        routine = null;
    }

    private void OnDisable()
    {
        Gamepad.current?.SetMotorSpeeds(0f, 0f);
    }
}
