using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Video;
using System.Collections;

public class IntroVideo : MonoBehaviour
{
    [Header("Fade")]
    public CanvasGroup fadeCanvas;
    public float duracionFade = 0.8f;
    public float pausaEnNegro = 0.2f;

    [Header("Video")]
    public VideoPlayer videoPlayer;
    public CanvasGroup videoCanvas;
    public bool permitirSaltar = true;

    [Header("Opciones")]
    public bool soloUnaVez = true;
    [Tooltip("Segundos máximos esperando que cargue la escena persistente.")]
    public float tiempoMaxEspera = 3f;

    private static bool yaReproducida;

    private IEnumerator Start()
    {
        if (soloUnaVez && yaReproducida) yield break;
        yaReproducida = true;

        float espera = 0f;
        while ((FadeRef.Instance == null || VideoRef.Instance == null) && espera < tiempoMaxEspera)
        {
            espera += Time.unscaledDeltaTime;
            yield return null;
        }

        if (fadeCanvas == null && FadeRef.Instance != null)
            fadeCanvas = FadeRef.Instance.canvasGroup;

        if (VideoRef.Instance != null)
        {
            if (videoPlayer == null) videoPlayer = VideoRef.Instance.videoPlayer;
            if (videoCanvas == null) videoCanvas = VideoRef.Instance.videoCanvas;
        }

        if (videoPlayer == null)
        {
            Debug.LogError("IntroVideo: videoPlayer es NULL. Falta VideoRef o sus campos.");
            yield break;
        }

        yield return RutinaIntro();
    }

    private IEnumerator RutinaIntro()
    {
        try
        {
            if (fadeCanvas != null)
            {
                fadeCanvas.alpha = 1f;
                fadeCanvas.blocksRaycasts = true;
            }

            yield return PrepararVideo();
            SetVideoVisible(true);
            videoPlayer.Play();
            yield return null;

            yield return Fade(1f, 0f);

            yield return EsperarFinVideo();

            yield return Fade(0f, 1f);

            videoPlayer.Stop();
            SetVideoVisible(false);
            yield return new WaitForSeconds(pausaEnNegro);

            yield return Fade(1f, 0f);
        }
        finally
        {
            if (videoPlayer != null) videoPlayer.Stop();
            SetVideoVisible(false);
            if (fadeCanvas != null)
            {
                fadeCanvas.alpha = 0f;
                fadeCanvas.blocksRaycasts = false;
            }
        }
    }

    private IEnumerator PrepararVideo()
    {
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

    private IEnumerator EsperarFinVideo()
    {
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
