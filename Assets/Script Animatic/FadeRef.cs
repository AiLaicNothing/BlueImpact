using UnityEngine;

public class FadeRef : MonoBehaviour
{
    public static FadeRef Instance { get; private set; }
    public CanvasGroup canvasGroup;
    void Awake() => Instance = this;
}
