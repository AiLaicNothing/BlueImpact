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
    private const int PrioridadInactiva = -1;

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

        // Resolver referencias de la escena persistente
        if (CinematicRef.Instance != null && camaraGameplay == null)
            camaraGameplay = CinematicRef.Instance.camaraGameplay;

        if (fadeCanvas == null && FadeRef.Instance != null)
            fadeCanvas = FadeRef.Instance.canvasGroup;

        if ((videoPlayer == null || videoCanvas == null) && VideoRef.Instance != null)
        {
            if (videoPlayer == null) videoPlayer = VideoRef.Instance.videoPlayer;
            if (videoCanvas == null) videoCanvas = VideoRef.Instance.videoCanvas;
        }

        if (camaraGameplay == null)
        {
            Debug.LogError("CinematicVideos: no se encontró la cámara de gameplay.");
            return;
        }

        StartCoroutine(RutinaCinematica());
    }

    private IEnumerator RutinaCinematica()
    {
        reproduciendo = true;
        yaReproducida = true;

        int prioridadGameplayOriginal = camaraGameplay.Priority;

        // if (jugador != null) jugador.enabled = false;

        try
        {
            foreach (var p in planos)
            {
                p.camara.Priority = PrioridadActiva;
                camaraGameplay.Priority = PrioridadInactiva;

                p.animador.speed = 1f;
                p.animador.Play(p.nombreEstado, 0, 0f);

                yield return null;
                yield return EsperarFinAnimacion(p);

                p.camara.Priority = PrioridadInactiva;
            }

            yield return Fade(0f, 1f);

            yield return PrepararVideo();
            SetVideoVisible(true);
            if (videoPlayer != null) videoPlayer.Play();
            yield return null; 
            yield return Fade(1f, 0f);   

            yield return EsperarFinVideo();

            yield return Fade(0f, 1f);

            if (videoPlayer != null) videoPlayer.Stop();
            SetVideoVisible(false);
            camaraGameplay.Priority = prioridadGameplayOriginal;
            yield return new WaitForSeconds(pausaEnNegro);

            yield return Fade(1f, 0f);
        }
        finally
        {
            if (videoPlayer != null) videoPlayer.Stop();
            camaraGameplay.Priority = prioridadGameplayOriginal;
            foreach (var p in planos)
                if (p.camara != null) p.camara.Priority = PrioridadInactiva;
            SetVideoVisible(false);
            reproduciendo = false;
        }
    }
    private IEnumerator EsperarFinVideo()
    {
        if (videoPlayer == null) yield break;

        bool terminado = false;
        VideoPlayer.EventHandler alTerminar = _ => terminado = true;
        videoPlayer.loopPointReached += alTerminar;

        while (!terminado)
        {
            if (permitirSaltar && Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
                break;
            yield return null;
        }

        videoPlayer.loopPointReached -= alTerminar;
    }
    private IEnumerator PrepararVideo()
    {
        if (videoPlayer == null) yield break;

        bool error = false;
        VideoPlayer.ErrorEventHandler alError = (_, msg) =>
        {
            error = true;
            Debug.LogError("Video error: " + msg);
        };
        videoPlayer.errorReceived += alError;

        videoPlayer.Prepare();
        while (!videoPlayer.isPrepared && !error) yield return null;

        videoPlayer.errorReceived -= alError;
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
