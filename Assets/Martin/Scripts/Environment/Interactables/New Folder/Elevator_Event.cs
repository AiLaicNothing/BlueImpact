using System.Collections;
using Unity.Cinemachine;
using UnityEngine;

public class Elevator_Event : MonoBehaviour
{
    [Header("Persistence")]
    [SerializeField] private WorldEvent_Data eventData;

    [Header("Elevator")]
    [SerializeField] private Transform plattform;
    [SerializeField] private float posY = 10f;
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float reachThreshold = 0.01f;

    [Header("Initial Position")]
    [Tooltip("In base of its starting point")]
    [SerializeField] private bool isUp = true;

    [Header("Activation")]
    [Tooltip("If false, the elevator ignores any new request until it reaches its destination.")]
    [SerializeField] private bool allowReverseMidPath = false;

    [Tooltip("Seconds after arriving before the trigger can activate the elevator again.")]
    [SerializeField] private float reactivationCooldown = 0.5f;

    [Header("Audio (opcional)")]
    [SerializeField] private AudioSource audioSource;   // necesario para el loop
    [SerializeField] private AudioClip startClip;
    [SerializeField] private AudioClip moveLoopClip;
    [SerializeField] private AudioClip stopClip;

    [Header("Sacudida y vibración (opcional)")]
    [SerializeField] private CinemachineImpulseSource impulseSource;
    [SerializeField] private float startShake = 0.2f;
    [SerializeField] private float stopShake = 0.4f;
    [SerializeField] private bool gamepadRumble = true;

    private float upperY;
    private float lowerY;

    private Coroutine moveRoutine;
    private float nextAllowedActivation;

    public bool IsUp => isUp;
    public bool IsMoving => moveRoutine != null;

    private void Awake()
    {
        if (plattform == null)
        {
            Debug.LogError(
                "[Elevator_Event] No platform assigned.",
                this
            );
            return;
        }

        float initialY = plattform.localPosition.y;
        float distance = Mathf.Abs(posY);

        if (isUp)
        {
            upperY = initialY;
            lowerY = initialY - distance;
        }
        else
        {
            lowerY = initialY;
            upperY = initialY + distance;
        }

        RestoreElevatorState();
    }

    private void RestoreElevatorState()
    {
        if (plattform == null) return;

        if (Event_Manager.Instance != null && eventData != null &&
            Event_Manager.Instance.TryGetState(eventData, out WorldEvent_State saved))
        {
            // 0 = Top
            // 1 = Bottom
            if (saved.state == 0 || saved.state == 1)
            {
                isUp = saved.state == 0;
            }
        }

        // Restore the elevator immediately,
        SetPlatformY(isUp ? upperY : lowerY);
    }

    private void SaveElevatorState()
    {
        if (Event_Manager.Instance == null || eventData == null)
        {
            Debug.LogWarning(
                "[Elevator_Event] Missing Event_Manager or eventData.", this);
            return;
        }

        Event_Manager.Instance.SaveState(eventData, false, isUp ? 0 : 1);
    }

    public void ToggleElevator()
    {
        // Ignore activations while travelling or right after arriving.
        if (IsMoving || Time.time < nextAllowedActivation) return;

        if (isUp)
        {
            GoDown();
        }
        else
        {
            GoUp();
        }
    }

    public void GoUp()
    {
        MoveTo(true);
    }

    public void GoDown()
    {
        MoveTo(false);
    }

    private void MoveTo(bool goingUp)
    {
        if (plattform == null) return;

        // Already travelling: only allow a direction change if explicitly enabled.
        if (IsMoving && (!allowReverseMidPath || isUp == goingUp)) return;

        float targetY = goingUp ? upperY : lowerY;

        if (!IsMoving && Mathf.Abs(plattform.localPosition.y - targetY) <= reachThreshold)
        {
            isUp = goingUp;
            return;
        }

        // Change the current destination.
        isUp = goingUp;

        // Only reached when allowReverseMidPath is true.
        if (moveRoutine != null)
        {
            StopCoroutine(moveRoutine);
            moveRoutine = null;
        }

        SaveElevatorState();

        // Arranque (solo si no venía moviéndose ya)
        if (!IsMoving)
        {
            PuzzleFeedback.Play(startClip, plattform.position, audioSource);
            PuzzleFeedback.Shake(impulseSource, startShake);
            if (gamepadRumble) PuzzleFeedback.Rumble(0.3f, 0.1f, 0.25f);
            PuzzleFeedback.StartLoop(audioSource, moveLoopClip);
        }

        moveRoutine = StartCoroutine(MovePlatformTo(targetY));
    }

    private IEnumerator MovePlatformTo(float targetY)
    {
        while (Mathf.Abs(plattform.localPosition.y - targetY) > reachThreshold)
        {
            Vector3 currentPosition = plattform.localPosition;

            float newY = Mathf.MoveTowards(currentPosition.y, targetY, Mathf.Max(0.01f, moveSpeed) * Time.deltaTime);

            plattform.localPosition = new Vector3(currentPosition.x, newY, currentPosition.z);

            yield return null;
        }

        SetPlatformY(targetY);

        // Llegada: cortar el loop, golpe y sacudida
        PuzzleFeedback.StopLoop(audioSource, moveLoopClip);
        PuzzleFeedback.Play(stopClip, plattform.position, audioSource);
        PuzzleFeedback.Shake(impulseSource, stopShake);
        if (gamepadRumble) PuzzleFeedback.Rumble(0.6f, 0.3f, 0.2f);

        moveRoutine = null;
        nextAllowedActivation = Time.time + reactivationCooldown;
    }

    private void SetPlatformY(float targetY)
    {
        if (plattform == null) return;

        Vector3 position = plattform.localPosition;
        position.y = targetY;

        plattform.localPosition = position;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            ToggleElevator();
        }
    }
}
