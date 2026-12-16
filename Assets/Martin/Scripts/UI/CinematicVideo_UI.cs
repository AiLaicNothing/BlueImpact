using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>
/// Full-screen cinematic video. Lives in the Persistent scene (like FadeUI / DialogueSystem),
/// so events in any level can play a clip through CinematicVideoUI.Instance.
/// The video crossfades over the game, plays, then crossfades back out.
/// Not skippable.
/// </summary>
public class CinematicVideo_UI : MonoBehaviour
{
    public static CinematicVideo_UI Instance { get; private set; }

    [Header("References")]
    [Tooltip("Its own VideoPlayer, NOT the one used by UIPopUp.")]
    [SerializeField] private VideoPlayer videoPlayer;
    [Tooltip("Full-screen RawImage that shows the video.")]
    [SerializeField] private RawImage screen;
    [Tooltip("CanvasGroup on the video panel, used for the crossfade.")]
    [SerializeField] private CanvasGroup canvasGroup;

    [Header("Defaults")]
    [SerializeField, Min(0f)] private float defaultFade = 0.8f;
    [Tooltip("Extra seconds over the clip length before giving up waiting for the end.")]
    [SerializeField, Min(0f)] private float endTimeoutMargin = 2f;

    [Header("Debug")]
    [SerializeField] private bool debug;

    private RenderTexture renderTexture;
    private bool ended;
    private bool isPlaying;

    public bool IsPlaying => isPlaying;

    // =========================
    // LIFECYCLE
    // =========================

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;
        }

        if (videoPlayer != null)
        {
            videoPlayer.playOnAwake = false;
            videoPlayer.isLooping = false;
            videoPlayer.renderMode = VideoRenderMode.RenderTexture;
        }

        if (screen != null) screen.enabled = false;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        ReleaseTexture();
    }

    // =========================
    // PLAY
    // =========================

    /// <param name="clip">Clip to play.</param>
    /// <param name="fadeIn">Crossfade from the game into the video. Negative = default.</param>
    /// <param name="fadeOut">Crossfade from the video back to the game. Negative = default.</param>
    /// <param name="onEnded">Called when the clip ends, while the video still covers the screen
    /// (e.g. to cut the camera back to gameplay without the player seeing it).</param>
    public IEnumerator Play(VideoClip clip, float fadeIn = -1f, float fadeOut = -1f, Action onEnded = null)
    {
        if (clip == null || videoPlayer == null || screen == null || canvasGroup == null)
        {
            Debug.LogWarning("[CinematicVideoUI] Missing clip or references, skipping video.", this);
            onEnded?.Invoke();
            yield break;
        }

        if (isPlaying) Stop();

        isPlaying = true;
        ended = false;

        // 1) Prepare off-screen.
        PrepareTexture(clip);
        videoPlayer.clip = clip;
        videoPlayer.loopPointReached += OnLoopPointReached;
        videoPlayer.Prepare();

        while (isPlaying && !videoPlayer.isPrepared) yield return null;
        if (!isPlaying) yield break;

        videoPlayer.Play();

        // 2) Wait for the first real frame so the crossfade doesn't show a black/old texture.
        float wait = 0f;
        while (isPlaying && videoPlayer.frame < 1 && wait < 1f)
        {
            wait += Time.unscaledDeltaTime;
            yield return null;
        }

        screen.enabled = true;

        // 3) Crossfade game -> video.
        yield return Fade(0f, 1f, fadeIn < 0f ? defaultFade : fadeIn);

        // 4) Wait for the clip to end (the last frame stays on the texture).
        float maxTime = (float)clip.length + endTimeoutMargin;
        float elapsed = 0f;

        while (isPlaying && !ended && elapsed < maxTime)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        if (!isPlaying) yield break;

        if (debug) Debug.Log($"[CinematicVideoUI] Clip '{clip.name}' ended.", this);

        // 5) Video still covers the screen: let the caller switch things behind it.
        onEnded?.Invoke();

        // Give Cinemachine a couple of frames to cut before revealing.
        yield return null;
        yield return null;

        // 6) Crossfade video -> game.
        yield return Fade(1f, 0f, fadeOut < 0f ? defaultFade : fadeOut);

        Cleanup();
    }

    /// <summary>Stops immediately and hides the video (used when an event aborts).</summary>
    public void Stop()
    {
        if (canvasGroup != null) canvasGroup.alpha = 0f;
        Cleanup();
    }

    // =========================
    // HELPERS
    // =========================

    private void OnLoopPointReached(VideoPlayer vp)
    {
        ended = true;
    }

    private IEnumerator Fade(float from, float to, float duration)
    {
        if (duration <= 0f)
        {
            canvasGroup.alpha = to;
            yield break;
        }

        float elapsed = 0f;

        while (elapsed < duration && isPlaying)
        {
            elapsed += Time.unscaledDeltaTime;
            canvasGroup.alpha = Mathf.Lerp(from, to, elapsed / duration);
            yield return null;
        }

        canvasGroup.alpha = to;
    }

    // A RenderTexture the size of the clip, created at runtime (no asset needed).
    private void PrepareTexture(VideoClip clip)
    {
        int w = Mathf.Max(1, (int)clip.width);
        int h = Mathf.Max(1, (int)clip.height);

        if (renderTexture == null || renderTexture.width != w || renderTexture.height != h)
        {
            ReleaseTexture();

            renderTexture = new RenderTexture(w, h, 0) { name = "CinematicVideo_RT" };
            renderTexture.Create();
        }

        videoPlayer.targetTexture = renderTexture;
        screen.texture = renderTexture;

        // Optional: keeps the clip's aspect ratio (letterbox) if the RawImage has one.
        AspectRatioFitter fitter = screen.GetComponent<AspectRatioFitter>();
        if (fitter != null) fitter.aspectRatio = (float)w / h;
    }

    private void ReleaseTexture()
    {
        if (renderTexture == null) return;

        if (videoPlayer != null && videoPlayer.targetTexture == renderTexture) videoPlayer.targetTexture = null;
        if (screen != null && screen.texture == renderTexture) screen.texture = null;

        renderTexture.Release();
        Destroy(renderTexture);
        renderTexture = null;
    }

    private void Cleanup()
    {
        if (videoPlayer != null)
        {
            videoPlayer.loopPointReached -= OnLoopPointReached;
            videoPlayer.Stop();
            videoPlayer.clip = null;
        }

        if (screen != null) screen.enabled = false;

        isPlaying = false;
        ended = false;
    }
}
