using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// View only: the panel, background, portraits and text.
// DialogueSystem decides what to show and when.
public class DialogueUI : MonoBehaviour
{
    [Header("Root")]
    [SerializeField] private CanvasGroup root;
    [SerializeField] private float fadeDuration = 0.2f;

    [Header("Panel")]
    [SerializeField] private Image background;

    [Header("Portraits")]
    [SerializeField] private Image portraitLeft;
    [SerializeField] private Image portraitRight;

    [Header("Text")]
    [SerializeField] private TMP_Text speakerName;
    [Tooltip("Optional box behind the name. Hidden when the line has no speaker name.")]
    [SerializeField] private GameObject speakerNameBox;
    [SerializeField] private TMP_Text body;

    [Header("Continue")]
    [Tooltip("Arrow/icon shown when the line is waiting for the player.")]
    [SerializeField] private GameObject continueIndicator;

    private Sprite defaultBackground;
    private Coroutine fadeRoutine;

    public int CharacterCount => body != null ? body.textInfo.characterCount : 0;

    private void Awake()
    {
        if (background != null) defaultBackground = background.sprite;

        HideInstant();
    }

    // =========================
    // SHOW / HIDE
    // =========================

    public void Show()
    {
        if (root == null) return;

        root.gameObject.SetActive(true);
        root.blocksRaycasts = true;
        root.interactable = true;

        Fade(1f);
    }

    public void Hide()
    {
        if (root == null) return;

        root.blocksRaycasts = false;
        root.interactable = false;

        Fade(0f, deactivateAtEnd: true);
    }

    public void HideInstant()
    {
        if (root == null) return;

        if (fadeRoutine != null) StopCoroutine(fadeRoutine);
        fadeRoutine = null;

        root.alpha = 0f;
        root.blocksRaycasts = false;
        root.interactable = false;
        root.gameObject.SetActive(false);

        ClearLine();
    }

    private void Fade(float target, bool deactivateAtEnd = false)
    {
        if (fadeRoutine != null) StopCoroutine(fadeRoutine);

        // The UI may be inactive (can't run coroutines): snap.
        if (!isActiveAndEnabled || fadeDuration <= 0f)
        {
            root.alpha = target;
            if (deactivateAtEnd) root.gameObject.SetActive(false);
            return;
        }

        fadeRoutine = StartCoroutine(FadeRoutine(target, deactivateAtEnd));
    }

    private IEnumerator FadeRoutine(float target, bool deactivateAtEnd)
    {
        float start = root.alpha;
        float t = 0f;

        while (t < fadeDuration)
        {
            t += Time.unscaledDeltaTime;
            root.alpha = Mathf.Lerp(start, target, t / fadeDuration);
            yield return null;
        }

        root.alpha = target;

        if (deactivateAtEnd)
        {
            root.gameObject.SetActive(false);
            ClearLine();
        }

        fadeRoutine = null;
    }

    // =========================
    // LINE
    // =========================

    public void SetLine(DialogueLine line, Sprite dialogueBackground)
    {
        // Background: line override > dialogue background > sprite set on the prefab
        if (background != null)
        {
            Sprite bg = line.backgroundOverride != null ? line.backgroundOverride : dialogueBackground;
            background.sprite = bg != null ? bg : defaultBackground;
        }

        // Speaker name
        string displayName = line.GetSpeakerName();
        bool hasName = !string.IsNullOrWhiteSpace(displayName);
        if (speakerName != null) speakerName.text = hasName ? displayName : string.Empty;
        if (speakerNameBox != null) speakerNameBox.SetActive(hasName);

        // Portrait
        Sprite portrait = line.GetPortrait();
        SetPortrait(portraitLeft, line.portraitSide == PortraitSide.Left ? portrait : null, line.flipPortrait);
        SetPortrait(portraitRight, line.portraitSide == PortraitSide.Right ? portrait : null, line.flipPortrait);

        // Text (hidden until the typewriter reveals it)
        if (body != null)
        {
            body.text = line.text ?? string.Empty;
            body.maxVisibleCharacters = 0;
            body.ForceMeshUpdate();
        }

        SetContinueVisible(false);
    }

    private static void SetPortrait(Image image, Sprite sprite, bool flip)
    {
        if (image == null) return;

        bool show = sprite != null;
        image.gameObject.SetActive(show);

        if (!show) return;

        image.sprite = sprite;
        image.preserveAspect = true;

        Vector3 scale = image.rectTransform.localScale;
        scale.x = Mathf.Abs(scale.x) * (flip ? -1f : 1f);
        image.rectTransform.localScale = scale;
    }

    public void SetVisibleCharacters(int count)
    {
        if (body != null) body.maxVisibleCharacters = count;
    }

    public void RevealAll()
    {
        if (body != null) body.maxVisibleCharacters = int.MaxValue;
    }

    public void SetContinueVisible(bool visible)
    {
        if (continueIndicator != null) continueIndicator.SetActive(visible);
    }

    private void ClearLine()
    {
        if (body != null) body.text = string.Empty;
        if (speakerName != null) speakerName.text = string.Empty;
        if (speakerNameBox != null) speakerNameBox.SetActive(false);
        if (portraitLeft != null) portraitLeft.gameObject.SetActive(false);
        if (portraitRight != null) portraitRight.gameObject.SetActive(false);
        SetContinueVisible(false);
    }
}
