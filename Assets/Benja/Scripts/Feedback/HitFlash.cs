using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Destello al recibir un golpe: el modelo se ve de un color sólido unas centésimas de segundo.
///
/// Usa MaterialPropertyBlock: NO cambia los materiales del renderer. Así no choca con otros
/// sistemas que guardan y restauran materiales (stagger, disolución al morir, escudos...),
/// que antes podían "guardar" el material del destello y dejar al enemigo en blanco.
///
/// Uso:  HitFlash.Flash(gameObject, Color.white, 0.08f);
/// No hace falta añadir el componente a mano: se añade solo la primera vez.
/// </summary>
[DisallowMultipleComponent]
public class HitFlash : MonoBehaviour
{
    [Tooltip("Brillo del destello. Más de 1 lo hace más intenso en zonas oscuras.")]
    [SerializeField] private float intensity = 2.5f;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
    private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    private Renderer[] renderers;
    private MaterialPropertyBlock[] previousBlocks;
    private MaterialPropertyBlock flashBlock;
    private Coroutine routine;
    private bool flashing;

    /// <summary>Hace destellar a 'target' (y sus hijos) con 'color' durante 'duration' segundos reales.</summary>
    public static void Flash(GameObject target, Color color, float duration)
    {
        if (target == null || duration <= 0f) return;

        HitFlash flash = target.GetComponent<HitFlash>();
        if (flash == null) flash = target.AddComponent<HitFlash>();

        flash.Play(color, duration);
    }

    public void Play(Color color, float duration)
    {
        if (!isActiveAndEnabled) return;

        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(FlashRoutine(color, duration));
    }

    private IEnumerator FlashRoutine(Color color, float duration)
    {
        if (!flashing) CacheRenderers();
        Apply(color);

        // Tiempo real: el hit stop casi congela el tiempo del juego.
        float end = Time.unscaledTime + duration;
        while (Time.unscaledTime < end) yield return null;

        Restore();
        routine = null;
    }

    private void CacheRenderers()
    {
        // Solo mallas (no partículas, estelas ni barras de vida con sprite).
        var list = new List<Renderer>();
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            if (r is MeshRenderer || r is SkinnedMeshRenderer) list.Add(r);

        renderers = list.ToArray();
        previousBlocks = new MaterialPropertyBlock[renderers.Length];
    }

    private void Apply(Color color)
    {
        if (renderers == null) return;
        if (flashBlock == null) flashBlock = new MaterialPropertyBlock();

        Color bright = color * intensity;
        bright.a = 1f;

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null) continue;

            // Guardar el bloque que tuviera antes (solo la primera vez).
            if (!flashing)
            {
                previousBlocks[i] = new MaterialPropertyBlock();
                r.GetPropertyBlock(previousBlocks[i]);
            }

            flashBlock.Clear();
            Material m = r.sharedMaterial;

            // Textura blanca + color plano = silueta del color del destello (URP Lit, Toon o estándar).
            if (m == null || m.HasProperty(BaseMapId)) flashBlock.SetTexture(BaseMapId, Texture2D.whiteTexture);
            if (m == null || m.HasProperty(MainTexId)) flashBlock.SetTexture(MainTexId, Texture2D.whiteTexture);
            if (m == null || m.HasProperty(BaseColorId)) flashBlock.SetColor(BaseColorId, bright);
            if (m == null || m.HasProperty(ColorId)) flashBlock.SetColor(ColorId, bright);
            if (m == null || m.HasProperty(EmissionId)) flashBlock.SetColor(EmissionId, bright);

            r.SetPropertyBlock(flashBlock);
        }

        flashing = true;
    }

    private void Restore()
    {
        if (!flashing || renderers == null) return;

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null) continue;

            MaterialPropertyBlock prev = previousBlocks[i];
            if (prev == null || prev.isEmpty) r.SetPropertyBlock(null);
            else r.SetPropertyBlock(prev);
        }

        flashing = false;
    }

    // Si se desactiva o destruye a mitad del destello, quitarlo.
    private void OnDisable()
    {
        if (routine != null) StopCoroutine(routine);
        routine = null;
        Restore();
    }

    private void OnDestroy() => Restore();
}
