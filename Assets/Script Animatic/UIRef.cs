using UnityEngine;

public class UIRef : MonoBehaviour
{
    public static UIRef Instance { get; private set; }

    public CanvasGroup[] elementosUI;

    void Awake() => Instance = this;
    void OnDestroy() { if (Instance == this) Instance = null; }


}
