using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
public class PickupPersistence : MonoBehaviour
{
    [Header("Persistence")]
    [SerializeField] private Pickup_Data pickupData;

    [Header("Desvanecer al recoger")]
    [Tooltip("Lo que se encoge y desaparece. Vacío = este objeto.")]
    [SerializeField] private Transform visual;
    [SerializeField] private float fadeDuration = 0.6f;
    [Tooltip("Cuánto sube mientras desaparece.")]
    [SerializeField] private float riseHeight = 0.4f;
    [Tooltip("Gira mientras desaparece (grados por segundo).")]
    [SerializeField] private float spinSpeed = 360f;

    private Log log;
    private bool consumed;

    public bool IsCollected => consumed || (Pickup_Manager.Instance != null && Pickup_Manager.Instance.IsCollected(pickupData));

    private void Awake()
    {
        log = GetComponent<Log>();
    }

    private void Start()
    {
        if (pickupData == null || string.IsNullOrWhiteSpace(pickupData.PickupID))
        {
            Debug.LogWarning("[PickupPersistence] Missing valid Pickup_Data.", this);
            return;
        }

        // Ya se recogió en otra visita: no mostrarlo.
        if (IsCollected)
        {
            if (log != null) log.enabled = false;
            gameObject.SetActive(false);
        }
    }

    public bool TryCollect()
    {
        if (consumed || Pickup_Manager.Instance == null || pickupData == null) return false;

        if (!Pickup_Manager.Instance.MarkCollected(pickupData)) return false;

        consumed = true;
        return true;
    }

    public void FinishCollect(float destroyDelay = 0f)
    {
        // Que no se pueda volver a interactuar mientras se desvanece.
        foreach (Collider col in GetComponentsInChildren<Collider>(true))
            col.enabled = false;

        InteractionUI.Instance?.Clear();

        if (log != null) log.enabled = false;

        StartCoroutine(FadeOut(destroyDelay));
    }

    private IEnumerator FadeOut(float audioDelay)
    {
        Transform t = visual != null ? visual : transform;
        Vector3 startScale = t.localScale;
        Vector3 startPos = t.localPosition;

        float elapsed = 0f;
        while (elapsed < fadeDuration)
        {
            elapsed += Time.deltaTime;
            float k = Mathf.Clamp01(elapsed / fadeDuration);
            float ease = k * k * (3f - 2f * k); // suave

            t.localScale = Vector3.LerpUnclamped(startScale, Vector3.zero, ease);
            t.localPosition = startPos + Vector3.up * (riseHeight * ease);
            t.Rotate(Vector3.up, spinSpeed * Time.deltaTime, Space.World);
            yield return null;
        }

        t.localScale = Vector3.zero;

        // Ocultar renderers por si algo quedó visible.
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            r.enabled = false;

        // Esperar a que termine el sonido antes de desactivar (si no, se corta).
        float remaining = audioDelay - fadeDuration;
        if (remaining > 0f) yield return new WaitForSeconds(remaining);

        gameObject.SetActive(false);
    }
}
