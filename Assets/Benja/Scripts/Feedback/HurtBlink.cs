using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Parpadeo mientras el personaje es invulnerable tras recibir daño.
/// Usa renderer.forceRenderingOff (no toca 'enabled'), así no interfiere con scripts
/// que muestran u ocultan partes del modelo (armas, efectos...).
///
/// Uso:  HurtBlink.Blink(gameObject, 0.5f);
/// </summary>
[DisallowMultipleComponent]
public class HurtBlink : MonoBehaviour
{
    [Tooltip("Segundos entre encendido y apagado.")]
    [SerializeField] private float interval = 0.07f;

    private Renderer[] renderers;
    private Coroutine routine;

    public static void Blink(GameObject target, float duration)
    {
        if (target == null || duration <= 0f) return;

        HurtBlink blink = target.GetComponent<HurtBlink>();
        if (blink == null) blink = target.AddComponent<HurtBlink>();

        blink.Play(duration);
    }

    public void Play(float duration)
    {
        if (!isActiveAndEnabled) return;

        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(BlinkRoutine(duration));
    }

    public void Stop()
    {
        if (routine != null) StopCoroutine(routine);
        routine = null;
        SetVisible(true);
    }

    private IEnumerator BlinkRoutine(float duration)
    {
        CacheRenderers();

        // Tiempo de juego: en pausa no avanza (igual que la invulnerabilidad).
        float end = Time.time + duration;
        bool visible = true;
        float next = Time.time + interval;

        while (Time.time < end)
        {
            if (Time.time >= next)
            {
                visible = !visible;
                SetVisible(visible);
                next = Time.time + interval;
            }
            yield return null;
        }

        SetVisible(true);
        routine = null;
    }

    private void CacheRenderers()
    {
        var list = new List<Renderer>();
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            if (r is MeshRenderer || r is SkinnedMeshRenderer) list.Add(r);
        renderers = list.ToArray();
    }

    private void SetVisible(bool visible)
    {
        if (renderers == null) return;
        foreach (Renderer r in renderers)
            if (r != null) r.forceRenderingOff = !visible;
    }

    private void OnDisable() => Stop();
}
