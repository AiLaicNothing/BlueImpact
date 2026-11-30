using System.Collections;
using UnityEngine;
using Unity.Cinemachine;

public class Lever : MonoBehaviour, IInteractable, IActivator
{
    [Header("Configuración")]
    public bool canToggleOff = true;

    public PuzzleReceiver receiver;

    [Header("Save")]
    [SerializeField] private bool persistent = false;
    [SerializeField] private string leverID;

    public bool Persistent => persistent;
    public string LeverID => leverID;

    [Header("Visual")]
    [Tooltip("Opcional. Si asignas un pivote, la palanca rota por código y no hace falta animación.")]
    public Animator animator;

    [Header("Rotación por código (en vez de Animator)")]
    [Tooltip("El objeto que gira (el pivote del brazo).")]
    [SerializeField] private Transform pivot;
    [Tooltip("Rotación local del pivote cuando la palanca está APAGADA.")]
    [SerializeField] private Vector3 offRotation = new Vector3(-133.281f, 0f, 0f);
    [Tooltip("Rotación local del pivote cuando la palanca está ACTIVADA.")]
    [SerializeField] private Vector3 onRotation = Vector3.zero;
    [Tooltip("Tiempo que tarda en volver a su posición al reiniciarse (fallo).")]
    [SerializeField] private float resetDuration = 0.35f;

    [Header("Indicador Visual")]
    [SerializeField] private bool useVisualIndicator = false;
    [SerializeField] private SpriteRenderer indicatorSprite;
    [SerializeField] private Color offColor = Color.gray;
    [SerializeField] private Color onColor = Color.green;
    [SerializeField] private Color failColor = new Color(1f, 0.25f, 0.2f);
    [Tooltip("Luz opcional en la palanca: se enciende con el color del indicador.")]
    [SerializeField] private Light statusLight;
    [SerializeField] private float statusLightIntensity = 2f;

    [Header("Tirar de la palanca")]
    [Tooltip("Tiempo que tarda en bajar la palanca antes de activar el mecanismo.")]
    [SerializeField] private float pullDuration = 0.45f;

    [Header("Audio (el resultado del puzzle suena desde el PuzzleReceiver)")]
    [SerializeField] private AudioSource audioSource;   // opcional: si no hay, usa Audio_Manager en 3D
    [SerializeField] private AudioClip pullClip;        // chirrido al empezar a tirar
    [SerializeField] private AudioClip clunkClip;       // golpe al llegar al tope

    [Header("Sacudida y vibración")]
    [Tooltip("Opcional. La cámara necesita CinemachineImpulseListener para sentirlo.")]
    [SerializeField] private CinemachineImpulseSource impulseSource;
    [SerializeField] private float clunkShake = 0.3f;
    [SerializeField] private bool gamepadRumble = true;

    private bool _isActive;
    private bool _onCooldown;
    private bool _isPulling;
    private Coroutine _flashRoutine;
    private Coroutine _rotateRoutine;

    public bool IsActive => _isActive;

    private void Start()
    {
        receiver?.RegisterActivator(this);
        ApplyIndicator(false);

        if (pivot != null) pivot.localRotation = Quaternion.Euler(offRotation);
    }

    // ---------- INTERACCIÓN ----------

    public void Interact()
    {
        if (_onCooldown || _isPulling) return;
        if (_isActive && !canToggleOff) return;

        StartCoroutine(PullRoutine(!_isActive));
    }

    private IEnumerator PullRoutine(bool newState)
    {
        _isPulling = true;

        // La animación empieza ya; el mecanismo responde al llegar al tope
        animator?.SetBool("IsActive", newState);
        PuzzleFeedback.Play(pullClip, transform.position, audioSource);
        if (gamepadRumble) PuzzleFeedback.Rumble(0.15f, 0.05f, pullDuration);

        if (pivot != null)
        {
            // Arranca lento y acelera hasta el tope, como al tirar con fuerza
            StopRotate();
            yield return RotateRoutine(newState ? onRotation : offRotation, pullDuration, true);
        }
        else
        {
            yield return new WaitForSeconds(pullDuration);
        }

        PuzzleFeedback.Play(clunkClip, transform.position, audioSource);
        PuzzleFeedback.Shake(impulseSource, clunkShake);
        if (gamepadRumble) PuzzleFeedback.Rumble(0.5f, 0.3f, 0.12f);

        _isPulling = false;
        SetStateInternal(newState);
    }

    private void SetStateInternal(bool state)
    {
        _isActive = state;

        animator?.SetBool("IsActive", state);
        ApplyIndicator(state);

        receiver?.Evaluate();
    }

    // ---------- LLAMADAS DEL RECEIVER ----------

    // Llamado por PuzzleReceiver para forzar reset
    public void ResetState()
    {
        _isActive = false;
        animator?.SetBool("IsActive", false);

        if (pivot != null)
        {
            StopRotate();
            _rotateRoutine = StartCoroutine(RotateRoutine(offRotation, resetDuration, false));
        }

        // Si está parpadeando en rojo por un fallo, el parpadeo vuelve a "off" al terminar
        if (_flashRoutine == null) ApplyIndicator(false);
    }

    // Llamado por PuzzleReceiver para bloquear/desbloquear
    public void SetCooldown(bool active)
    {
        _onCooldown = active;
    }

    // Llamado por PuzzleReceiver al fallar: parpadea en rojo durante el cooldown
    public void FlashFail(float duration)
    {
        if (_flashRoutine != null) StopCoroutine(_flashRoutine);
        _flashRoutine = StartCoroutine(FlashRoutine(duration));
    }

    // ---------- ROTACIÓN ----------

    private IEnumerator RotateRoutine(Vector3 targetEuler, float duration, bool accelerate)
    {
        Quaternion from = pivot.localRotation;
        Quaternion to = Quaternion.Euler(targetEuler);

        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / duration);
            k = accelerate ? k * k : Mathf.SmoothStep(0f, 1f, k);
            pivot.localRotation = Quaternion.Slerp(from, to, k);
            yield return null;
        }

        pivot.localRotation = to;
        _rotateRoutine = null;
    }

    private void StopRotate()
    {
        if (_rotateRoutine != null)
        {
            StopCoroutine(_rotateRoutine);
            _rotateRoutine = null;
        }
    }

    // Clic derecho en el componente: guarda la rotación actual del pivote
    [ContextMenu("Guardar rotación actual como APAGADA")]
    private void SaveOffRotation()
    {
        if (pivot != null) offRotation = pivot.localEulerAngles;
    }

    [ContextMenu("Guardar rotación actual como ACTIVADA")]
    private void SaveOnRotation()
    {
        if (pivot != null) onRotation = pivot.localEulerAngles;
    }

    // ---------- VISUAL ----------

    private void ApplyIndicator(bool state) => SetIndicatorColor(state ? onColor : offColor, state);

    private void SetIndicatorColor(Color color, bool lit)
    {
        if (useVisualIndicator && indicatorSprite != null)
            indicatorSprite.color = color;

        if (statusLight != null)
        {
            statusLight.color = color;
            statusLight.intensity = lit ? statusLightIntensity : 0f;
        }
    }

    private IEnumerator FlashRoutine(float duration)
    {
        float t = 0f;
        while (t < duration)
        {
            bool on = Mathf.Repeat(t, 0.4f) < 0.2f;
            SetIndicatorColor(on ? failColor : offColor, on);
            t += Time.deltaTime;
            yield return null;
        }

        _flashRoutine = null;
        ApplyIndicator(_isActive);
    }

    // ---------- IInteractable ----------

    public string GetInteractionText()
    {
        if (_onCooldown || _isPulling) return null;
        return _isActive ? "Subir palanca" : "Tirar de la palanca";
    }

    public bool CanInteract() => !_onCooldown && !_isPulling;

    public void RegisterReceiver(PuzzleReceiver r)
    {
        receiver = r;
    }
}
