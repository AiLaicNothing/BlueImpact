using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Aviso en pantalla cuando un checkpoint revela una parte nueva del mapa. Se crea solo, no necesita nada en la escena.
public class MapDiscoveryToast : MonoBehaviour
{
    private const string IconResource = "Minimap/MapToastIcon";
    private const float Delay = 0.4f;
    private const float SlideTime = 0.3f;
    private const float HoldTime = 4f;

    private static MapDiscoveryToast instance;

    private RectTransform box;
    private CanvasGroup group;
    private TextMeshProUGUI title;
    private TextMeshProUGUI subtitle;
    private Coroutine routine;

    // Llamar al descubrir un checkpoint por primera vez.
    public static void Notify(CheckpointData checkpoint)
    {
        if (checkpoint == null) return;

        MinimapPanel_UI panel = FindFirstObjectByType<MinimapPanel_UI>(FindObjectsInactive.Include);
        if (panel == null) return;

        MapZoneData zone = panel.FindZone(checkpoint, out bool firstInZone);
        if (zone == null) return;

        MinimapPanel_UI.MarkPendingReveal(checkpoint.checkpointID);

        string zoneName = string.IsNullOrEmpty(zone.displayName) ? zone.sceneName : zone.displayName;
        ShowToast(panel, firstInZone ? $"¡Nueva zona en el mapa: {zoneName}!" : "¡El mapa se actualizó!");
    }

    // Llamar cuando el jugador entra por primera vez a una zona que se descubre al entrar.
    public static void NotifyArea(MapZoneData zone, MinimapPanel_UI panel)
    {
        if (zone == null || panel == null) return;

        string zoneName = string.IsNullOrEmpty(zone.displayName) ? zone.sceneName : zone.displayName;
        ShowToast(panel, $"¡Nueva zona en el mapa: {zoneName}!");
    }

    private static void ShowToast(MinimapPanel_UI panel, string header)
    {
        string hint = "Abre el Journal con {Journal} y revisa el Mapa";

        if (InputTextFormatter.Instance != null) hint = InputTextFormatter.Instance.Format(hint);
        if (hint.Contains("{Journal}")) hint = hint.Replace("{Journal}", "<b>[Tab]</b>");

        GetInstance(panel.TitleFont).Show(header, hint);
    }

    private static MapDiscoveryToast GetInstance(TMP_FontAsset font)
    {
        if (instance != null) return instance;

        var go = new GameObject("[MapDiscoveryToast]");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<MapDiscoveryToast>();
        instance.Build(font);
        return instance;
    }

    private void Build(TMP_FontAsset font)
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 900;

        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        box = NewRect("Toast", transform);
        box.anchorMin = box.anchorMax = new Vector2(0.5f, 1f);
        box.pivot = new Vector2(0.5f, 1f);
        box.sizeDelta = new Vector2(720f, 130f);
        group = box.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        var background = box.gameObject.AddComponent<Image>();
        background.color = new Color(0.93f, 0.86f, 0.72f, 0.97f);
        background.raycastTarget = false;
        var outline = box.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.17f, 0.12f, 0.24f, 1f);
        outline.effectDistance = new Vector2(4f, -4f);

        RectTransform icon = NewRect("Icon", box);
        icon.anchorMin = new Vector2(0f, 0.5f);
        icon.anchorMax = new Vector2(0f, 0.5f);
        icon.pivot = new Vector2(0f, 0.5f);
        icon.anchoredPosition = new Vector2(20f, 0f);
        icon.sizeDelta = new Vector2(110f, 100f);
        var iconImage = icon.gameObject.AddComponent<Image>();
        iconImage.preserveAspect = true;
        iconImage.raycastTarget = false;
        Texture2D iconTexture = Resources.Load<Texture2D>(IconResource);
        if (iconTexture != null)
            iconImage.sprite = Sprite.Create(iconTexture, new Rect(0, 0, iconTexture.width, iconTexture.height), new Vector2(0.5f, 0.5f));
        else
            icon.gameObject.SetActive(false);

        title = NewText("Title", font, 34f, FontStyles.Bold, new Vector2(0.52f, 1f));
        subtitle = NewText("Hint", font, 26f, FontStyles.Normal, new Vector2(0.08f, 0.5f));
        if (InputTextFormatter.Instance != null && InputTextFormatter.Instance.GamepadIcons != null)
            subtitle.spriteAsset = InputTextFormatter.Instance.GamepadIcons;
    }

    private TextMeshProUGUI NewText(string name, TMP_FontAsset font, float size, FontStyles style, Vector2 verticalRange)
    {
        RectTransform rect = NewRect(name, box);
        rect.anchorMin = new Vector2(0f, verticalRange.x);
        rect.anchorMax = new Vector2(1f, verticalRange.y);
        rect.offsetMin = new Vector2(145f, 0f);
        rect.offsetMax = new Vector2(-20f, -8f);

        var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        text.fontSize = size;
        text.fontStyle = style;
        text.color = new Color(0.12f, 0.08f, 0.16f);
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.raycastTarget = false;
        return text;
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform)) { layer = 5 };
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private void Show(string header, string hint)
    {
        title.text = header;
        subtitle.text = hint;

        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(ShowRoutine());
    }

    private IEnumerator ShowRoutine()
    {
        yield return new WaitForSecondsRealtime(Delay);

        yield return Slide(0f, 1f);
        yield return new WaitForSecondsRealtime(HoldTime);
        yield return Slide(1f, 0f);

        routine = null;
    }

    private IEnumerator Slide(float from, float to)
    {
        float elapsed = 0f;

        while (elapsed < SlideTime)
        {
            elapsed += Time.unscaledDeltaTime;
            SetVisible(Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, elapsed / SlideTime)));
            yield return null;
        }

        SetVisible(to);
    }

    private void SetVisible(float t)
    {
        group.alpha = t;
        box.anchoredPosition = new Vector2(0f, Mathf.Lerp(80f, -40f, t));
    }
}
