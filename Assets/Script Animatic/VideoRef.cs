using UnityEngine;
using UnityEngine.Video;

public class VideoRef : MonoBehaviour
{
    public static VideoRef Instance { get; private set; }

    public VideoPlayer videoPlayer;
    public CanvasGroup videoCanvas;

    void Awake() => Instance = this;
    void OnDestroy() { if (Instance == this) Instance = null; }
}
