using UnityEngine;
using UnityEngine.InputSystem;
using static UnityEngine.UI.Image;

public class PlayerInteraction : MonoBehaviour
{
    [SerializeField] private float interactionRadius = 2f;
    [SerializeField] private float raycastHeight;

    [Header("Layers")]
    [SerializeField] private LayerMask interactableLayer;
    [SerializeField] private LayerMask obstacleLayer;

    private IInteractable currentInteractable;

    private IInteractable previousInteractable;

    private bool interactionLocked;

    private void Start()
    {
        // ✅ CAMBIO: Suscribirse en Start() en lugar de OnEnable()
        // En Start(), GameModeManager ya está inicializado
        if (GameModeManager.Instance != null)
        {
            GameModeManager.Instance.OnGameModeChanged += HandleGameModeChanged;
            Debug.Log("PlayerInteraction suscrito a GameModeManager");
        }
        else
        {
            Debug.LogError("GameModeManager no encontrado");
        }
    }

    private void Update()
    {
        if (interactionLocked) return;

        FindClosestInteractable();
    }

    public void OnInteract(InputAction.CallbackContext context)
    {
        if (!context.performed) return;

        if (interactionLocked || DeathScreenUI.IsPlayerDead) return;

        currentInteractable?.Interact();
    }

    private void FindClosestInteractable()
    {
        currentInteractable = null;

        Vector3 origin = transform.position + Vector3.up * raycastHeight;

        Collider[] hits =Physics.OverlapSphere(transform.position, interactionRadius, interactableLayer);

        float closestDistance = float.MaxValue;

        foreach (Collider hit in hits)
        {
            IInteractable interactable = hit.GetComponent<IInteractable>();

            if (interactable == null) continue;

            Vector3 targetPosition = hit.ClosestPoint(origin);

            Vector3 direction = targetPosition - origin;
            float distance = direction.magnitude;

            if (Physics.Raycast(origin, direction.normalized, distance, obstacleLayer, QueryTriggerInteraction.Ignore))
                continue;
     
            if (distance < closestDistance)
            {
                closestDistance = distance;
                currentInteractable = interactable;
            }
        }

        if (previousInteractable != currentInteractable)
        {
            previousInteractable = currentInteractable;

            InteractionUI.Instance?.SetInteractable(currentInteractable);
        }
    }

    // ✅ CAMBIO: Desuscribirse en OnDisable()
    private void OnDisable()
    {
        if (GameModeManager.Instance != null)
        {
            GameModeManager.Instance.OnGameModeChanged -= HandleGameModeChanged;
        }
    }

    private void HandleGameModeChanged(GameMode mode)
    {
        switch (mode)
        {
            case GameMode.Gameplay:
                UnlockInteraction();
                break;

            default:
                LockInteraction();
                break;
        }
    }

    public void LockInteraction()
    {
        interactionLocked = true;

        currentInteractable = null;
        previousInteractable = null;

        InteractionUI.Instance?.Clear();
    }

    public void UnlockInteraction()
    {
        interactionLocked = false;

        FindClosestInteractable();
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;

        Gizmos.DrawWireSphere(transform.position, interactionRadius);
    }
#endif
}