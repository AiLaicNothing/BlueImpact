using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Events;

public class ItemRequirementEvent : MonoBehaviour, IInteractable
{
    [Serializable]
    public class ItemLock
    {
        [Tooltip("Objeto que abre este candado.")]
        public Item_Data item;

        [Tooltip("SpriteRenderer hijo de este objeto que muestra el candado (su Transform es la posicion).")]
        public SpriteRenderer lockRenderer;
        [Tooltip("Opcional: sprites solo para este candado. Vacio = se usan los compartidos.")]
        public Sprite lockedSpriteOverride;
        public Sprite unlockedSpriteOverride;

        [NonSerialized] public bool unlocked;
        [NonSerialized] public Vector3 baseScale;
        [NonSerialized] public Coroutine visualRoutine;
    }

    [Header("Save System")]
    [SerializeField] private WorldEvent_Data eventData;

    [Header("Required Items (un candado por objeto)")]
    [SerializeField] private List<ItemLock> locks = new();

    // Campo antiguo: se migra solo a 'locks' al abrir el objeto en el editor.
    [SerializeField, HideInInspector] private List<Item_Data> requiredItems = new();

    [Header("Lock Sprite")]
    [SerializeField] private Sprite lockedSprite;
    [SerializeField] private Sprite unlockedSprite;
    [Tooltip("El sprite siempre mira a la camara.")]
    [SerializeField] private bool faceCamera = true;
    [Tooltip("Segundos que el candado abierto sigue visible antes de desvanecerse. Negativo = se queda visible.")]
    [SerializeField] private float hideUnlockedAfter = 1f;
    [SerializeField] private float fadeDuration = 0.35f;

    [Header("Unlock Feedback")]
    [Tooltip("PREFAB que se instancia en el candado al abrirse.")]
    [SerializeField] private GameObject unlockVfx;
    [SerializeField] private float vfxLifetime = 2f;
    [SerializeField] private float punchScale = 1.3f;
    [SerializeField] private float punchDuration = 0.25f;
    [SerializeField] private AudioSource audioSource;   // vacío = Audio_Manager en 3D
    [SerializeField] private AudioClip unlockSfx;       // por cada candado que se abre

    [Header("Feedback compartido (sacudida, vibración y avisos)")]
    [SerializeField] private CinemachineImpulseSource impulseSource;
    [SerializeField] private float unlockShake = 0.25f;
    [Tooltip("Sonido al abrir el ÚLTIMO candado. Déjalo vacío si el evento abre un Door_Event/PuzzleDoor: la puerta ya suena sola.")]
    [SerializeField] private AudioClip completedSfx;
    [SerializeField] private float completedShake = 0f;
    [SerializeField] private bool gamepadRumble = true;
    [SerializeField] private bool showToasts = true;
    [Tooltip("Aviso cuando se abren algunos candados. {0} = abiertos, {1} = total.")]
    [SerializeField] private string partialMessage = "Candados {0}/{1}";
    [SerializeField] private string completedMessage = "";

    [Header("Sequence (seconds)")]
    [Tooltip("Espera desde que entra la camara hasta que se abre el primer candado.")]
    [SerializeField] private float cameraLeadIn = 0.8f;
    [Tooltip("Tiempo entre candados cuando se abren varios seguidos.")]
    [SerializeField] private float unlockInterval = 0.6f;
    [Tooltip("Espera tras el ultimo candado antes de invocar los eventos (abrir la puerta).")]
    [SerializeField] private float pauseBeforeEvent = 0.5f;
    [Tooltip("Cuanto se queda la camara mostrando la puerta despues de invocar los eventos.")]
    [SerializeField] private float holdCameraAfterEvent = 2f;
    [Tooltip("Cuanto se queda la camara si solo se abrieron algunos candados.")]
    [SerializeField] private float pauseAfterPartial = 0.8f;

    [Header("Camera")]
    [Tooltip("Camara que enfoca los candados. Se mantiene hasta que termina la secuencia.")]
    [SerializeField] private CameraRequest lockCamera;
    [Tooltip("Si esta apagado, la camara solo se usa cuando se abre el ultimo candado.")]
    [SerializeField] private bool useCameraOnPartialUnlock = true;

    [Header("Interaction Text")]
    [SerializeField] private string eventName;
    [SerializeField] private string missingItem;
    [Tooltip("Agrega (abiertos/total) al texto cuando hay mas de un candado.")]
    [SerializeField] private bool showProgress = true;

    [Header("VFX")]
    [SerializeField] private GameObject _vfx;

    [Header("Events to Invoke")]
    [SerializeField] private List<UnityEvent> events = new();

    [Header("Restore Completed State")]
    [SerializeField] private UnityEvent onRestoreCompleted;

    private bool hasActivated;
    private bool isPlaying;

    // =========================
    // LIFECYCLE
    // =========================

    private void OnValidate()
    {
        // Migra la lista antigua de objetos a candados (una sola vez)
        if (requiredItems != null && requiredItems.Count > 0 && (locks == null || locks.Count == 0))
        {
            locks ??= new List<ItemLock>();

            foreach (Item_Data item in requiredItems)
            {
                locks.Add(new ItemLock { item = item });
            }

            requiredItems.Clear();
        }
    }

    private void Awake()
    {
        if (locks.Count > 31)
        {
            Debug.LogWarning("[ItemRequirementEvent] Mas de 31 candados: el progreso parcial solo guarda los 31 primeros.", this);
        }

        for (int i = 0; i < locks.Count; i++)
        {
            SetupLock(locks[i], i);
        }
    }

    private void Start()
    {
        RestoreEventState();
    }

    private void LateUpdate()
    {
        if (!faceCamera) return;

        Camera cam = Camera.main;
        if (cam == null) return;

        foreach (ItemLock l in locks)
        {
            if (l.lockRenderer != null && l.lockRenderer.enabled)
            {
                l.lockRenderer.transform.rotation = cam.transform.rotation;
            }
        }
    }

    private void SetupLock(ItemLock l, int index)
    {
        if (l.item == null)
        {
            Debug.LogWarning($"[ItemRequirementEvent] El candado {index} no tiene objeto asignado: nunca se va a abrir.", this);
        }

        if (l.lockRenderer == null)
        {
            Debug.LogWarning($"[ItemRequirementEvent] El candado {index} no tiene SpriteRenderer asignado.", this);
            return;
        }

        l.baseScale = l.lockRenderer.transform.localScale;

        // Si no hay sprite bloqueado asignado, se respeta el que ya tiene el SpriteRenderer
        Sprite locked = GetSprite(l, false);
        if (locked != null) l.lockRenderer.sprite = locked;

        l.lockRenderer.enabled = true;
    }

    // =========================
    // SAVE / RESTORE
    // =========================

    private void RestoreEventState()
    {
        if (Event_Manager.Instance == null || eventData == null)
        {
            Debug.LogWarning("[ItemRequirementEvent] Missing Event_Manager or WorldEvent_Data.", this);
            return;
        }

        if (Event_Manager.Instance.IsCompleted(eventData))
        {
            hasActivated = true;

            foreach (ItemLock l in locks)
            {
                l.unlocked = true;
                ApplyUnlockedInstant(l);
            }

            if (_vfx != null) _vfx.SetActive(false);

            // Restore the state of affected world objects.
            onRestoreCompleted?.Invoke();
            return;
        }

        // Progreso parcial: candados que ya se abrieron antes
        if (Event_Manager.Instance.TryGetState(eventData, out WorldEvent_State saved))
        {
            for (int i = 0; i < locks.Count && i < 31; i++)
            {
                if ((saved.state & (1 << i)) == 0) continue;

                locks[i].unlocked = true;
                ApplyUnlockedInstant(locks[i]);
            }
        }
    }

    private int BuildMask()
    {
        int mask = 0;

        for (int i = 0; i < locks.Count && i < 31; i++)
        {
            if (locks[i].unlocked) mask |= 1 << i;
        }

        return mask;
    }

    private void SaveProgress()
    {
        Event_Manager.Instance.SaveState(eventData, AllUnlocked(), BuildMask());
    }

    // =========================
    // ITEMS
    // =========================

    // Candados cerrados que el jugador puede abrir con lo que lleva.
    // Si dos candados piden el mismo objeto, hacen falta dos unidades.
    private List<ItemLock> GetUnlockableLocks()
    {
        var result = new List<ItemLock>();

        if (Inventory_Manager.Instance == null) return result;

        var available = new Dictionary<Item_Data, int>();

        foreach (Item_Data it in Inventory_Manager.Instance.listOfItemInInventory)
        {
            if (it == null) continue;

            available[it] = available.TryGetValue(it, out int c) ? c + 1 : 1;
        }

        foreach (ItemLock l in locks)
        {
            if (l.unlocked || l.item == null) continue;

            if (available.TryGetValue(l.item, out int count) && count > 0)
            {
                available[l.item] = count - 1;
                result.Add(l);
            }
        }

        return result;
    }

    private bool AllUnlocked()
    {
        foreach (ItemLock l in locks)
        {
            if (!l.unlocked) return false;
        }

        return true;
    }

    private int UnlockedCount()
    {
        int n = 0;

        foreach (ItemLock l in locks)
        {
            if (l.unlocked) n++;
        }

        return n;
    }

    // =========================
    // INTERACTION
    // =========================

    public void Interact()
    {
        if (hasActivated || isPlaying) return;

        // Don't activate an event that cannot be saved.
        if (Event_Manager.Instance == null || eventData == null) return;

        List<ItemLock> toOpen = GetUnlockableLocks();

        if (toOpen.Count == 0) return;

        // Consume the items and mark their locks open
        foreach (ItemLock l in toOpen)
        {
            Inventory_Manager.Instance.RemoveItem(l.item);
            l.unlocked = true;
        }

        bool completesEvent = AllUnlocked();

        if (completesEvent) hasActivated = true;

        // Save before playing anything, same as before
        SaveProgress();

        InteractionUI.Instance?.Clear();

        StartCoroutine(UnlockSequence(toOpen, completesEvent));
    }

    private IEnumerator UnlockSequence(List<ItemLock> toOpen, bool completesEvent)
    {
        isPlaying = true;

        bool useCamera = IsConfigured(lockCamera) && CameraEventRelay.Instance != null &&
                         (completesEvent || useCameraOnPartialUnlock);

        if (useCamera)
        {
            // Se queda hasta que la liberamos al final de la secuencia
            lockCamera.holdUntilReleased = true;
            CameraEventRelay.Instance.Play(lockCamera);

            yield return new WaitForSeconds(cameraLeadIn);
        }

        // Los candados se abren en sucesion
        for (int i = 0; i < toOpen.Count; i++)
        {
            PlayUnlock(toOpen[i]);

            if (i < toOpen.Count - 1)
            {
                yield return new WaitForSeconds(unlockInterval);
            }
        }

        if (completesEvent)
        {
            yield return new WaitForSeconds(pauseBeforeEvent);

            PuzzleFeedback.Play(completedSfx, transform.position, audioSource);
            PuzzleFeedback.Shake(impulseSource, completedShake);
            if (showToasts) PuzzleFeedback.Toast(completedMessage);

            DoEvent();

            if (useCamera) yield return new WaitForSeconds(holdCameraAfterEvent);
        }
        else
        {
            if (showToasts && locks.Count > 1)
                PuzzleFeedback.Toast(string.Format(partialMessage, UnlockedCount(), locks.Count));

            yield return new WaitForSeconds(pauseAfterPartial);
        }

        if (useCamera) CameraEventRelay.Instance.Release(lockCamera);

        isPlaying = false;
    }

    private void DoEvent()
    {
        hasActivated = true;

        if (_vfx != null) _vfx.SetActive(false);

        InteractionUI.Instance?.Clear();

        foreach (UnityEvent eventToInvoke in events)
        {
            eventToInvoke?.Invoke();
        }
    }

    public string GetInteractionText()
    {
        if (hasActivated || isPlaying) return "";

        string text = GetUnlockableLocks().Count > 0 ? eventName : missingItem;

        if (showProgress && locks.Count > 1)
        {
            text += $" ({UnlockedCount()}/{locks.Count})";
        }

        return text;
    }

    // =========================
    // VISUALS
    // =========================

    private Sprite GetSprite(ItemLock l, bool unlocked)
    {
        if (unlocked) return l.unlockedSpriteOverride != null ? l.unlockedSpriteOverride : unlockedSprite;

        return l.lockedSpriteOverride != null ? l.lockedSpriteOverride : lockedSprite;
    }

    private Vector3 GetLockPosition(ItemLock l)
    {
        return l.lockRenderer != null ? l.lockRenderer.transform.position : transform.position;
    }

    private void PlayUnlock(ItemLock l)
    {
        if (l.lockRenderer != null)
        {
            Sprite open = GetSprite(l, true);
            if (open != null) l.lockRenderer.sprite = open;


            if (l.visualRoutine != null) StopCoroutine(l.visualRoutine);
            l.visualRoutine = StartCoroutine(UnlockVisualRoutine(l));
        }

        if (unlockVfx != null)
        {
            GameObject vfx = Instantiate(unlockVfx, GetLockPosition(l), Quaternion.identity);
            Destroy(vfx, vfxLifetime);
        }

        PuzzleFeedback.Play(unlockSfx, GetLockPosition(l), audioSource);
        PuzzleFeedback.Shake(impulseSource, unlockShake);
        if (gamepadRumble) PuzzleFeedback.Rumble(0.5f, 0.25f, 0.15f);
    }

    private IEnumerator UnlockVisualRoutine(ItemLock l)
    {
        SpriteRenderer r = l.lockRenderer;
        Transform t = r.transform;

        // Pequeno "golpe" de escala
        float half = Mathf.Max(0.01f, punchDuration * 0.5f);
        Vector3 big = l.baseScale * punchScale;

        for (float e = 0f; e < half; e += Time.deltaTime)
        {
            t.localScale = Vector3.Lerp(l.baseScale, big, e / half);
            yield return null;
        }

        for (float e = 0f; e < half; e += Time.deltaTime)
        {
            t.localScale = Vector3.Lerp(big, l.baseScale, e / half);
            yield return null;
        }

        t.localScale = l.baseScale;

        if (hideUnlockedAfter < 0f) yield break;

        yield return new WaitForSeconds(hideUnlockedAfter);

        // Desvanecer y ocultar
        Color c = r.color;
        float startAlpha = c.a;

        for (float e = 0f; e < fadeDuration; e += Time.deltaTime)
        {
            c.a = Mathf.Lerp(startAlpha, 0f, e / fadeDuration);
            r.color = c;
            yield return null;
        }

        r.enabled = false;

        c.a = startAlpha;
        r.color = c;

        l.visualRoutine = null;
    }

    private void ApplyUnlockedInstant(ItemLock l)
    {
        if (l.lockRenderer == null) return;

        Sprite open = GetSprite(l, true);
        if (open != null) l.lockRenderer.sprite = open;

        l.lockRenderer.enabled = hideUnlockedAfter < 0f;
    }

    private static bool IsConfigured(CameraRequest request)
    {
        return request != null && (request.camera != null || request.cameraID != 0);
    }

    // =========================
    // GIZMOS
    // =========================

    private void OnDrawGizmosSelected()
    {
        if (locks == null) return;

        Gizmos.color = Color.yellow;

        foreach (ItemLock l in locks)
        {
            if (l.lockRenderer == null) continue;

            Gizmos.DrawLine(transform.position, l.lockRenderer.transform.position);
        }
    }
}
