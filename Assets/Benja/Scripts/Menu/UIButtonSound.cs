using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Sonido al pasar por encima y al pulsar un botón, toggle o selector.
/// Reemplaza al EventTrigger: no necesita referencias a la escena, así que
/// se puede poner dentro de prefabs.
/// - Funciona con mouse, con el cursor del mando (A) y con navegación por teclado.
/// - Suena aunque el juego esté en pausa.
/// - Respeta el volumen de SFX (usa el grupo SFX del Audio_Manager).
/// </summary>
[DisallowMultipleComponent]
public class UIButtonSound : MonoBehaviour, IPointerEnterHandler, ISelectHandler
{
    [SerializeField] private AudioClip hoverClip;
    [SerializeField] private AudioClip clickClip;
    [SerializeField, Range(0f, 1f)] private float volume = 0.7f;

    private Selectable selectable;
    private Button button;
    private Toggle toggle;
    private SettingSelector selector;

    private void Awake()
    {
        selectable = GetComponent<Selectable>();
        button = GetComponent<Button>();
        toggle = GetComponent<Toggle>();
        selector = GetComponent<SettingSelector>();
    }

    private void OnEnable()
    {
        if (button != null) button.onClick.AddListener(PlayClick);
        if (toggle != null) toggle.onValueChanged.AddListener(OnToggle);
    }

    private void OnDisable()
    {
        if (button != null) button.onClick.RemoveListener(PlayClick);
        if (toggle != null) toggle.onValueChanged.RemoveListener(OnToggle);
    }

    private bool CanPlay => selectable == null || selectable.IsInteractable();

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (CanPlay) UISoundPlayer.Play(hoverClip, volume, isHover: true);
    }

    // Navegación con teclado / EventSystem (el cursor del mando usa PointerEnter).
    public void OnSelect(BaseEventData eventData)
    {
        if (eventData is PointerEventData) return;
        if (CanPlay) UISoundPlayer.Play(hoverClip, volume, isHover: true);
    }

    private void OnToggle(bool _) => PlayClick();

    // También se puede llamar desde otro script (por ejemplo, el selector con flechas).
    public void PlayClick()
    {
        UISoundPlayer.Play(clickClip, volume, isHover: false);
    }
}

/// <summary>
/// Reproduce los sonidos de UI con una fuente propia que ignora la pausa.
/// </summary>
public static class UISoundPlayer
{
    private const float MinHoverInterval = 0.05f; // evita "ametralladora" al mover rápido

    private static AudioSource source;
    private static float lastHoverTime = -1f;

    public static void Play(AudioClip clip, float volume, bool isHover)
    {
        if (clip == null) return;

        if (isHover)
        {
            if (Time.unscaledTime - lastHoverTime < MinHoverInterval) return;
            lastHoverTime = Time.unscaledTime;
        }

        EnsureSource();
        source.PlayOneShot(clip, volume);
    }

    private static void EnsureSource()
    {
        if (source == null)
        {
            var go = new GameObject("[UI Sound Player]");
            Object.DontDestroyOnLoad(go);
            source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.ignoreListenerPause = true; // suena en el menú de pausa
        }

        // Asignar el grupo SFX cuando el Audio_Manager exista (puede aparecer después).
        if (source.outputAudioMixerGroup == null && Audio_Manager.Instance != null)
            source.outputAudioMixerGroup = Audio_Manager.Instance.SFXGroup;
    }
}
