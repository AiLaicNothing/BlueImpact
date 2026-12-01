using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Video;
using System;
using System.Collections;
using Unity.Cinemachine;

public class CinematicVideos : MonoBehaviour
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

    [Header("Fade (solo al terminar el recorrido)")]
    public CanvasGroup fadeCanvas;
    public float duracionFade = 0.8f;
    public float pausaEnNegro = 0.2f;

    [Header("Video")]
    public VideoPlayer videoPlayer;
    public CanvasGroup videoCanvas;     
    public bool permitirSaltar = true;  

    private const int PrioridadActiva = 100;
    private const int PrioridadInactiva = 0;

    private bool yaReproducida;
    private bool reproduciendo;

    private void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    private void Start()
    {
        SetVideoVisible(false);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag(tagJugador)) return;
        if (reproduciendo || (soloUnaVez && yaReproducida)) return;

        StartCoroutine(RutinaCinematica());
    }

    private IEnumerator RutinaCinematica()
    {
        reproduciendo = true;
        yaReproducida = true;

       // if (jugador != null) jugador.enabled = false;

        foreach (var p in planos) p.camara.Priority = PrioridadInactiva;

        foreach (var p in planos)
        {
            p.camara.Priority = PrioridadActiva;
            if (camaraGameplay != null) camaraGameplay.Priority = PrioridadInactiva;

            p.animador.speed = 1f;
            p.animador.Play(p.nombreEstado, 0, 0f);

            yield return null;
            yield return EsperarFinAnimacion(p);

            p.camara.Priority = PrioridadInactiva;
        }

        yield return Fade(0f, 1f);
        SetVideoVisible(true);
        if (camaraGameplay != null) camaraGameplay.Priority = PrioridadActiva; 
        yield return new WaitForSeconds(pausaEnNegro);
        yield return Fade(1f, 0f);

        yield return ReproducirVideo();

        yield return Fade(0f, 1f);
        SetVideoVisible(false);
        yield return new WaitForSeconds(pausaEnNegro);
        yield return Fade(1f, 0f);

       // if (jugador != null) jugador.enabled = true;
        reproduciendo = false;
    }

    private IEnumerator ReproducirVideo()
    {
        if (videoPlayer == null) yield break;

        bool terminado = false;
        VideoPlayer.EventHandler alTerminar = _ => terminado = true;
        videoPlayer.loopPointReached += alTerminar;

        videoPlayer.Prepare();
        while (!videoPlayer.isPrepared) yield return null;

        videoPlayer.Play();

        while (!terminado)
        {
            if (permitirSaltar && Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
                break;
            yield return null;
        }

        videoPlayer.Stop();
        videoPlayer.loopPointReached -= alTerminar;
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

    private void SetVideoVisible(bool visible)
    {
        if (videoCanvas == null) return;

        videoCanvas.alpha = visible ? 1f : 0f;
        videoCanvas.blocksRaycasts = visible;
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
