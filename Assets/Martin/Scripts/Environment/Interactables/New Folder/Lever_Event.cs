using System.Collections;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Events;

public class Lever_Event : MonoBehaviour, IInteractable
{
    [Header("Events")]
    [SerializeField] private List<UnityEvent> events = new();
    [SerializeField] private string interactionText;
    [SerializeField] private bool oneTimeEvent;
    private bool hasActivated;

    [Header("Rotación de la palanca (opcional)")]
    [Tooltip("El objeto que gira (pivote del brazo). Vacío = no rota.")]
    [SerializeField] private Transform pivot;
    [SerializeField] private Vector3 offRotation = new Vector3(-133.281f, 0f, 0f);
    [SerializeField] private Vector3 onRotation = Vector3.zero;
    [Tooltip("Tiempo que tarda en bajar; los eventos se disparan al llegar al tope.")]
    [SerializeField] private float pullDuration = 0.45f;

    [Header("Audio (opcional)")]
    [SerializeField] private AudioSource audioSource;   // vacío = Audio_Manager en 3D
    [SerializeField] private AudioClip pullClip;
    [SerializeField] private AudioClip clunkClip;

    [Header("Sacudida, vibración y aviso (opcional)")]
    [SerializeField] private CinemachineImpulseSource impulseSource;
    [SerializeField] private float clunkShake = 0.3f;
    [SerializeField] private bool gamepadRumble = true;
    [Tooltip("Mensaje en pantalla al activar (vacío = ninguno).")]
    [SerializeField] private string activatedMessage = "";
    [Tooltip("Luz opcional que se enciende al activar.")]
    [SerializeField] private Light statusLight;
    [SerializeField] private float statusLightIntensity = 2f;

    private bool isOn;
    private bool isPulling;

    private void Start()
    {
        if (pivot != null) pivot.localRotation = Quaternion.Euler(offRotation);
        if (statusLight != null) statusLight.intensity = 0f;
    }

    private void DoEvent()
    {
        hasActivated = true;

        foreach (UnityEvent eventToInvoke in events)
        {
            eventToInvoke.Invoke();
        }
    }

    public void Interact()
    {
        if (oneTimeEvent)
        {
            if (hasActivated) return;
        }

        if (isPulling) return;

        StartCoroutine(PullRoutine());
    }

    private IEnumerator PullRoutine()
    {
        isPulling = true;
        isOn = !isOn;

        PuzzleFeedback.Play(pullClip, transform.position, audioSource);
        if (gamepadRumble) PuzzleFeedback.Rumble(0.15f, 0.05f, pullDuration);

        if (pivot != null)
        {
            // Acelera hasta el tope, igual que la palanca del PuzzleReceiver
            yield return PuzzleFeedback.RotatePivot(pivot, Quaternion.Euler(isOn ? onRotation : offRotation), pullDuration, true);
        }
        else if (pullDuration > 0f)
        {
            yield return new WaitForSeconds(pullDuration);
        }

        // Golpe al tope: el mecanismo responde aquí
        PuzzleFeedback.Play(clunkClip, transform.position, audioSource);
        PuzzleFeedback.Shake(impulseSource, clunkShake);
        if (gamepadRumble) PuzzleFeedback.Rumble(0.5f, 0.3f, 0.12f);
        if (statusLight != null) statusLight.intensity = isOn ? statusLightIntensity : 0f;
        PuzzleFeedback.Toast(activatedMessage);

        //Do all events
        DoEvent();

        isPulling = false;
    }
    public string GetInteractionText()
    {
        if (isPulling) return "";

        if (oneTimeEvent)
        {
            if (hasActivated) return "";
        }

        return $"{interactionText}";
    }
}
