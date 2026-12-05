using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Events;

public class PressurePlate_Event : MonoBehaviour
{
    [SerializeField] private List<UnityEvent> events = new();
    private bool isPressed;

    [Header("Visual (opcional)")]
    [Tooltip("Parte de la placa que se hunde al pisarla (no el objeto con el trigger).")]
    [SerializeField] private Transform plateVisual;
    [SerializeField] private float pressDepth = 0.08f;
    [SerializeField] private float pressSpeed = 10f;
    [SerializeField] private Light statusLight;
    [SerializeField] private float statusLightIntensity = 2f;

    [Header("Audio (opcional)")]
    [SerializeField] private AudioSource audioSource;   // vacío = Audio_Manager en 3D
    [SerializeField] private AudioClip pressClip;
    [SerializeField] private AudioClip releaseClip;

    [Header("Sacudida y vibración (opcional)")]
    [SerializeField] private CinemachineImpulseSource impulseSource;
    [SerializeField] private float pressShake = 0.2f;
    [SerializeField] private bool gamepadRumble = true;

    private Vector3 visualUpPos;

    private void Start()
    {
        if (plateVisual != null) visualUpPos = plateVisual.localPosition;
        if (statusLight != null) statusLight.intensity = 0f;
    }

    private void Update()
    {
        if (plateVisual == null) return;

        Vector3 target = visualUpPos + Vector3.down * (isPressed ? pressDepth : 0f);
        plateVisual.localPosition = Vector3.Lerp(plateVisual.localPosition, target, Time.deltaTime * pressSpeed);
    }

    private void DoEvent()
    {
        foreach (UnityEvent eventToInvoke in events)
        {
            eventToInvoke.Invoke();
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            if (!isPressed)
            {
                PuzzleFeedback.Play(pressClip, transform.position, audioSource);
                PuzzleFeedback.Shake(impulseSource, pressShake);
                if (gamepadRumble) PuzzleFeedback.Rumble(0.4f, 0.1f, 0.12f);
                if (statusLight != null) statusLight.intensity = statusLightIntensity;
            }

            isPressed = true;

            DoEvent();
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            if (isPressed)
            {
                PuzzleFeedback.Play(releaseClip, transform.position, audioSource);
                if (statusLight != null) statusLight.intensity = 0f;
            }

            isPressed = false;
        }
    }
}
