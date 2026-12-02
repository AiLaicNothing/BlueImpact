using UnityEngine;
using System;
using System.Collections;
using Unity.Cinemachine;


public class Cinematics : MonoBehaviour
{
    [Serializable]
    public class Plano
    {
        public string nombre = "Plano";
        public CinemachineCamera camara;
        public Animator animador;
        [Tooltip("Nombre exacto del estado en el Animator Controller que contiene el clip.")]
        public string nombreEstado = "Plano1";
    }

    [Header("Planos en orden")]
    public Plano[] planos;

    [Header("Gameplay")]
    public CinemachineCamera camaraGameplay;
    //public PlayerMovement jugador;
    public string tagJugador = "Player";
    public bool soloUnaVez = true;

    [Header("Fade")]
    public CanvasGroup fadeCanvas;
    public float duracionFade = 0.8f;
    public float pausaEnNegro = 0.2f;

    private const int PrioridadActiva = 100;
    private const int PrioridadInactiva = -1;

    private bool yaReproducida;
    private bool reproduciendo;

    [Header("Cinemachine")]
    public CinemachineBrain brain;

    [Header("UI")]
    public CanvasGroup[] elementosUI;

    private void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag(tagJugador)) return;
        if (reproduciendo || (soloUnaVez && yaReproducida)) return;


        if (CinematicRef.Instance != null)
        {
            if (camaraGameplay == null) camaraGameplay = CinematicRef.Instance.camaraGameplay;
            if (brain == null) brain = CinematicRef.Instance.brain;
        }

        if (fadeCanvas == null && FadeRef.Instance != null)
            fadeCanvas = FadeRef.Instance.canvasGroup;

        if ((elementosUI == null || elementosUI.Length == 0) && UIRef.Instance != null)
            elementosUI = UIRef.Instance.elementosUI;

        if (brain == null)
        {
            Debug.LogError("Cinematics: no se encontró el CinemachineBrain.");
            return;
        }

        StartCoroutine(RutinaCinematica());
    }

    private IEnumerator RutinaCinematica()
    {
        reproduciendo = true;
        yaReproducida = true;

        // if (jugador != null) jugador.enabled = false;
        int prioridadGameplayOriginal = camaraGameplay != null ? camaraGameplay.Priority : 0;

        var blendOriginal = brain.DefaultBlend;

        try
        {
            brain.DefaultBlend = new CinemachineBlendDefinition(
                CinemachineBlendDefinition.Styles.Cut, 0f);

            //foreach (var p in planos) p.camara.Priority = PrioridadInactiva;

            foreach (var p in planos)
            {
                yield return Fade(0f, 1f);

                MostrarUI(false);
                p.camara.Priority = PrioridadActiva;
                if (camaraGameplay != null) camaraGameplay.Priority = PrioridadInactiva;

                p.animador.speed = 0f;
                p.animador.Play(p.nombreEstado, 0, 0f);
                p.animador.Update(0f);
                yield return new WaitForSeconds(pausaEnNegro);

                yield return Fade(1f, 0f);

                p.animador.speed = 1f;
                yield return null;
                yield return EsperarFinAnimacion(p);

                p.camara.Priority = PrioridadInactiva;
            }

            yield return Fade(0f, 1f);
            if (camaraGameplay != null) camaraGameplay.Priority = prioridadGameplayOriginal;
            yield return new WaitForSeconds(pausaEnNegro);
            yield return Fade(1f, 0f);
        }
        finally
        {
            brain.DefaultBlend = blendOriginal;
            //if (jugador != null) jugador.enabled = true;
            MostrarUI(true);
            reproduciendo = false;
        }
    }
    private void MostrarUI(bool mostrar)
    {
        if (elementosUI == null) return;

        foreach (var cg in elementosUI)
        {
            if (cg == null) continue;
            cg.alpha = mostrar ? 1f : 0f;
            cg.interactable = mostrar;
            cg.blocksRaycasts = mostrar;
        }
    }
    private IEnumerator EsperarFinAnimacion(Plano p)
    {
        while (true)
        {
            AnimatorStateInfo info = p.animador.GetCurrentAnimatorStateInfo(0);

            if (info.IsName(p.nombreEstado) && info.normalizedTime >= 1f)
                yield break;

            yield return null;
        }
    }

    private IEnumerator Fade(float desde, float hasta)
    {
        if (fadeCanvas == null) yield break;

        fadeCanvas.blocksRaycasts = true;
        float t = 0f;
        while (t < duracionFade)
        {
            t += Time.deltaTime;
            fadeCanvas.alpha = Mathf.Lerp(desde, hasta, t / duracionFade);
            yield return null;
        }
        fadeCanvas.alpha = hasta;
        fadeCanvas.blocksRaycasts = hasta > 0.5f;
    }
}
