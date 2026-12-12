// PressurePlate.cs

using UnityEngine;
using Unity.Cinemachine;

public class PressurePlate : MonoBehaviour, IActivator
{
    [Header("Configuración")]
    public PuzzleReceiver receiver;

    public LayerMask validLayers;

    public bool canDeactivate = true;

    [Header("Visual")]
    [Tooltip("Parte de la placa que se hunde al pisarla (no el objeto con el trigger).")]
    [SerializeField] private Transform plateVisual;
    [SerializeField] private float pressDepth = 0.08f;
    [SerializeField] private float pressSpeed = 10f;
    [Tooltip("Luz opcional que se enciende al pisar.")]
    [SerializeField] private Light statusLight;
    [SerializeField] private Color pressedColor = new Color(0.3f, 1f, 0.6f);
    [SerializeField] private float statusLightIntensity = 2f;

    [Header("Audio")]
    [SerializeField] private AudioSource audioSource;   // opcional: si no hay, usa Audio_Manager en 3D
    [SerializeField] private AudioClip pressClip;       // piedra que baja
    [SerializeField] private AudioClip releaseClip;     // piedra que sube

    [Header("Sacudida (más suave si la pisa una caja) y vibración (solo jugador)")]
    [SerializeField] private CinemachineImpulseSource impulseSource;
    [SerializeField] private float pressShake = 0.2f;
    [SerializeField] private bool gamepadRumble = true;
    [SerializeField] private string playerTag = "Player";

    private int _objectsOnPlate;
    private Vector3 _visualUpPos;

    public bool IsActive => _objectsOnPlate > 0;

    private void Start()
    {
        receiver?.RegisterActivator(this);

        if (plateVisual != null) _visualUpPos = plateVisual.localPosition;
        UpdateLight(false);
    }

    private void Update()
    {
        if (plateVisual == null) return;

        Vector3 target = _visualUpPos + Vector3.down * (IsActive ? pressDepth : 0f);
        plateVisual.localPosition = Vector3.Lerp(plateVisual.localPosition, target, Time.deltaTime * pressSpeed);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!IsInValidLayer(other.gameObject))
            return;

        bool wasActive = IsActive;
        _objectsOnPlate++;

        if (!wasActive)
        {
            PuzzleFeedback.Play(pressClip, transform.position, audioSource);
            UpdateLight(true);

            bool byPlayer = other.CompareTag(playerTag);
            PuzzleFeedback.Shake(impulseSource, byPlayer ? pressShake : pressShake * 0.6f);
            if (gamepadRumble && byPlayer) PuzzleFeedback.Rumble(0.4f, 0.1f, 0.12f);
        }

        receiver?.Evaluate();
    }

    private void OnTriggerExit(Collider other)
    {
        if (!IsInValidLayer(other.gameObject))
            return;

        if (!canDeactivate)
            return;

        _objectsOnPlate = Mathf.Max(0, _objectsOnPlate - 1);

        if (!IsActive)
        {
            PuzzleFeedback.Play(releaseClip, transform.position, audioSource);
            UpdateLight(false);
        }

        receiver?.Evaluate();
    }

    private void UpdateLight(bool pressed)
    {
        if (statusLight == null) return;

        statusLight.color = pressedColor;
        statusLight.intensity = pressed ? statusLightIntensity : 0f;
    }

    private bool IsInValidLayer(GameObject obj)
    {
        return (validLayers.value & (1 << obj.layer)) != 0;
    }

    public void RegisterReceiver(PuzzleReceiver r)
    {
        receiver = r;
    }
}
