using System.Collections;
using UnityEngine;
using Unity.Cinemachine;

public class PuzzleDoor : PuzzleBase
{
    public enum MoveAxis { X, Y, Z }

    [Header("Movimiento")]
    public MoveAxis axis = MoveAxis.Y;
    public float moveDistance = 3f;
    public float moveSpeed = 2f;
    public bool startsOpen = false;
    [Tooltip("Espera antes de moverse (da tiempo a que la cámara del evento llegue).")]
    [SerializeField] private float startDelay = 0.3f;
    [Tooltip("Arranca y frena suave en vez de moverse a velocidad constante.")]
    [SerializeField] private bool easeMovement = true;

    [Header("Audio")]
    public AudioSource audioSource;
    public AudioClip openClip;                          // al empezar a abrir
    public AudioClip closeClip;                         // al empezar a cerrar
    [Tooltip("Arrastre de piedra mientras se mueve. Usa el AudioSource (en loop).")]
    [SerializeField] private AudioClip moveLoopClip;
    [Tooltip("Golpe al llegar al final.")]
    [SerializeField] private AudioClip stopClip;

    [Header("Sacudida, vibración y polvo")]
    [SerializeField] private CinemachineImpulseSource impulseSource;
    [SerializeField] private float startShake = 0.3f;
    [SerializeField] private float stopShake = 0.6f;
    [SerializeField] private bool gamepadRumble = true;
    [Tooltip("Partículas de polvo opcionales (se reproducen al empezar y al terminar).")]
    [SerializeField] private ParticleSystem dustParticles;

    private Vector3 _closedPosition;
    private Vector3 _openPosition;
    private Coroutine _moveRoutine;
    private bool _isOpen;

    private void Awake()
    {
        Vector3 direction = axis switch
        {
            MoveAxis.X => Vector3.right,
            MoveAxis.Y => Vector3.up,
            MoveAxis.Z => Vector3.forward,
            _ => Vector3.up
        };

        if (startsOpen)
        {
            _openPosition = transform.position;
            _closedPosition = _openPosition - direction * moveDistance;
            _isOpen = true;
        }
        else
        {
            _closedPosition = transform.position;
            _openPosition = _closedPosition + direction * moveDistance;
            _isOpen = false;
        }
    }

    private void ApplyState(bool open, bool playFeedback)
    {
        if (_moveRoutine != null) StopCoroutine(_moveRoutine);
        _moveRoutine = StartCoroutine(MoveRoutine(open ? _openPosition : _closedPosition, open, playFeedback));
    }

    private IEnumerator MoveRoutine(Vector3 target, bool opening, bool playFeedback)
    {
        if (startDelay > 0f) yield return new WaitForSeconds(startDelay);

        Vector3 from = transform.position;
        float distance = Vector3.Distance(from, target);
        float duration = moveSpeed > 0f ? distance / moveSpeed : 0f;

        if (playFeedback)
        {
            PuzzleFeedback.Play(opening ? openClip : closeClip, transform.position, audioSource);
            PuzzleFeedback.Shake(impulseSource, startShake);
            if (gamepadRumble) PuzzleFeedback.Rumble(0.3f, 0.1f, Mathf.Min(duration, 1.5f));
            if (dustParticles != null) dustParticles.Play();
            StartMoveLoop();
        }

        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / duration);
            if (easeMovement) k = Mathf.SmoothStep(0f, 1f, k);
            transform.position = Vector3.LerpUnclamped(from, target, k);
            yield return null;
        }

        transform.position = target;

        if (playFeedback)
        {
            StopMoveLoop();
            PuzzleFeedback.Play(stopClip, transform.position, audioSource);
            PuzzleFeedback.Shake(impulseSource, stopShake);
            if (gamepadRumble) PuzzleFeedback.Rumble(0.7f, 0.4f, 0.2f);
            if (dustParticles != null) dustParticles.Play();
        }

        _moveRoutine = null;
    }

    private void StartMoveLoop()
    {
        if (audioSource == null || moveLoopClip == null) return;

        audioSource.clip = moveLoopClip;
        audioSource.loop = true;
        audioSource.Play();
    }

    private void StopMoveLoop()
    {
        if (audioSource == null || moveLoopClip == null) return;
        if (audioSource.clip == moveLoopClip) audioSource.Stop();
        audioSource.loop = false;
    }

    public void RestoreState(bool open)
    {
        _isOpen = open;

        if (_moveRoutine != null)
        {
            StopCoroutine(_moveRoutine);
            _moveRoutine = null;
        }
        StopMoveLoop();

        // Instantly restore the correct position.
        transform.position = open ? _openPosition : _closedPosition;
    }

    public void Toggle()
    {
        if (_isOpen) Deactivate();
        else Activate();
    }

    public override void Activate()
    {
        if (_isOpen) return;

        _isOpen = true;
        ApplyState(true, true);
    }

    public override void Deactivate()
    {
        if (!_isOpen) return;

        _isOpen = false;
        ApplyState(false, true);
    }
}
