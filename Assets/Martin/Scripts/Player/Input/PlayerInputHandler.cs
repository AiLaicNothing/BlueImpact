using UnityEngine;
using UnityEngine.InputSystem;
using CMF;

public class PlayerInputHandler : CharacterInput
{
    public float attackBufferTime = 0.2f;
    private float attackBufferCounter;

    [Header("Aim")]
    [Tooltip("Name of the hold action used to aim (Right Mouse) in the PlayerInput actions asset.")]
    [SerializeField] private string aimActionName = "Aim";
    private InputAction aimAction;
    private bool aimFromEvent;

    // Se guarda siempre lo que marca el stick/teclas; mientras hay un panel abierto se devuelve cero.
    // Así, al cerrar el panel con una tecla de movimiento mantenida, el personaje sigue andando.
    private Vector2 rawMoveInput;
    public Vector2 moveInput => InputBlocked ? Vector2.zero : rawMoveInput;

    [Header("Paneles / menús")]
    [Tooltip("Tras cerrar un panel, ignorar pulsaciones durante este tiempo (s). " +
             "Evita que el botón que cerró el panel (X / clic) salte o ataque.")]
    [SerializeField] private float resumeInputDelay = 0.15f;
    private float unblockTime;

    // Sin GameModeManager (escena de prueba) se juega normal.
    private static bool IsGameplayMode => GameModeManager.Instance == null || 
        GameModeManager.Instance.CurrentMode == GameMode.Gameplay;

    public bool InputBlocked => GameModeManager.IsCinematicMode || 
        !IsGameplayMode || Time.unscaledTime < unblockTime;
    public bool hasJumped { get; private set; }
    public bool hasDashed { get; private set; }
    public bool isAiming { get; private set; }
    public Vector2 lookInput { get; private set; }
    public Vector2 gamepadLookInput { get; private set; }
    public bool onLockTarget { get; private set; }
    public Vector2 scrollInput { get; private set; }
    public AttackInputType bufferedAttackType { get; private set; }
    public bool AttackBuffered => attackBufferCounter > 0;
    public bool onMelee { get; private set; }
    public bool skill1Pressed { get; private set; }
    public bool skillCanceled { get; private set; }
    public int skillPressedIndex { get; private set; } = -1;

    public InputAction pauseAction { get; private set; }
    public InputAction journalAction { get; private set; }
    private InputActionAsset inputActions;

    private void Awake()
    {
        inputActions = Resources.Load<InputActionAsset>("InputSystem_Actions");

        if (inputActions == null)
        {
            Debug.LogError("❌ No se encontró InputSystem_Actions en Resources");
            return;
        }

        var playerActionMap = inputActions.FindActionMap("Player");

        if (playerActionMap == null)
        {
            Debug.LogError("❌ Action map 'Player' no encontrado");
            return;
        }

        pauseAction = playerActionMap.FindAction("Pause");

        if (pauseAction != null)
            pauseAction.Enable();
        else
            Debug.LogError("❌ Acción 'Pause' no encontrada");

        journalAction = playerActionMap.FindAction("Journal");

        if (journalAction != null)
            journalAction.Enable();
        else
            Debug.LogError("❌ Acción 'Journal' no encontrada");
    }

    private void Start()
    {
        //--> Read the aim action straight from the PlayerInput, so it works
        //    without having to wire a Unity Event in the inspector.
        var playerInput = GetComponent<PlayerInput>();
        if (playerInput != null && playerInput.actions != null)
        {
            aimAction = playerInput.actions.FindAction(aimActionName);
        }

        if (aimAction == null)
        {
            Debug.LogWarning($"[PlayerInputHandler] Aim action '{aimActionName}' not found. Add it to the input actions or wire OnAiming manually.", this);
        }
    }

    private void OnEnable()
    {
        if (GameModeManager.Instance != null)
            GameModeManager.Instance.OnGameModeChanged += HandleGameModeChanged;
    }

    private void OnDisable()
    {
        if (GameModeManager.Instance != null)
            GameModeManager.Instance.OnGameModeChanged -= HandleGameModeChanged;
    }

    // Entering a cinematic/dialogue: forget anything pressed or held before it
    // (a held move key, a buffered attack, a lock-on press...).
    // Abrir o cerrar un panel: olvidar pulsaciones pendientes (ataque en buffer, salto...)
    // y, al volver al juego, ignorar un instante las pulsaciones del botón que cerró el panel.
    private void HandleGameModeChanged(GameMode mode)
    {
        if (mode == GameMode.Cutscene || mode == GameMode.Dialogue)
        {
            ClearInputs();
            return;
        }

        ClearPressedInputs();

        if (mode == GameMode.Gameplay)
            unblockTime = Time.unscaledTime + resumeInputDelay;
    }

    private void OnDestroy()
    {
        // Las acciones vienen del asset compartido de Resources: si otro jugador sigue vivo
        // (cambio de personaje, respawn), apagarlas aquí le quitaría Pausa y Journal.
        foreach (var other in FindObjectsByType<PlayerInputHandler>(FindObjectsSortMode.None))
            if (other != null && other != this) return;

        pauseAction?.Disable();
        journalAction?.Disable();
    }

    public override float GetHorizontalMovementInput()
    {
        return moveInput.x;
    }

    public override float GetVerticalMovementInput()
    {
        return moveInput.y;
    }

    public override bool IsJumpKeyPressed()
    {
        return hasJumped;
    }

    public void OnMove(InputAction.CallbackContext context)
    {
        // Siempre se guarda (también al soltar en un menú); moveInput ya devuelve cero si está bloqueado.
        rawMoveInput = context.ReadValue<Vector2>();
    }

    public void OnJump(InputAction.CallbackContext context)
    {
        if (InputBlocked) return;

        hasJumped = true;
    }

    public void OnDash(InputAction.CallbackContext context)
    {
        if (InputBlocked) return;

        if (context.started)
        {
            hasDashed = true;
        }
    }

    //--> Optional: can still be wired as a Unity Event
    public void OnAiming(InputAction.CallbackContext context)
    {
        if (InputBlocked) return;

        aimFromEvent = context.ReadValueAsButton();
    }

    public void OnLook(InputAction.CallbackContext context)
    {
        if (GameModeManager.IsCinematicMode) return;

        lookInput = context.ReadValue<Vector2>();
    }

    // En mando el lock va en el gatillo izquierdo (analógico). "started" salta con cualquier
    // roce del gatillo, y un dedo apoyado o una pulsación a medias generaba varios "started"
    // seguidos: fijaba y desfijaba solo. "performed" solo salta al pasar el punto de pulsación
    // y no vuelve a saltar hasta soltar el gatillo (histéresis del Input System).
    // En ratón (botón digital) el comportamiento es el mismo que antes.
    public void OnLockTarget(InputAction.CallbackContext context)
    {
        if (InputBlocked) return;

        if (context.performed)
        {
            onLockTarget = true;
        }
    }

    [Header("Lock-on: cambio de objetivo con stick")]
    [Tooltip("Inclinación horizontal del stick necesaria para cambiar de objetivo.")]
    [SerializeField] private float stickSwitchThreshold = 0.7f;
    [Tooltip("El stick debe volver por debajo de este valor antes de poder cambiar otra vez.")]
    [SerializeField] private float stickSwitchResetThreshold = 0.3f;
    private bool stickSwitchArmed = true;

    public void OnScrollWheel(InputAction.CallbackContext context)
    {
        if (InputBlocked) return;

        Vector2 value = context.ReadValue<Vector2>();

        // ScrollTarget también está en el stick derecho del mando. Antes, cualquier movimiento
        // del stick cambiaba de objetivo casi cada frame (el lock "saltaba" o parecía soltarse).
        // Ahora: un toque claro a izquierda/derecha = un cambio; hay que soltar el stick para el siguiente.
        if (context.control != null && context.control.device is Gamepad)
        {
            if (value.magnitude <= stickSwitchResetThreshold)
            {
                stickSwitchArmed = true;
                return;
            }

            if (stickSwitchArmed &&
                Mathf.Abs(value.x) >= stickSwitchThreshold &&
                Mathf.Abs(value.x) > Mathf.Abs(value.y))
            {
                // LockOnTarget usa scroll.y: positivo = derecha, negativo = izquierda.
                scrollInput = new Vector2(0f, Mathf.Sign(value.x));
                stickSwitchArmed = false;
            }

            return;
        }

        scrollInput = value;
    }

    public void OnAttack(InputAction.CallbackContext context)
    {
        if (InputBlocked) return;

        if (context.started)
        {
            BufferAttack(AttackInputType.Primary);
        }
    }

    public void OnMelee(InputAction.CallbackContext context)
    {
        if (InputBlocked) return;

        if (context.started)
        {
            BufferAttack(AttackInputType.Melee);
        }
    }

    public void OnSkill1Pressed(InputAction.CallbackContext context)
    {
        if (InputBlocked) return;

        if (context.started)
        {
            skill1Pressed = true;
        }
    }

    public void OnSkill1(InputAction.CallbackContext context)
    {
        HandleSkillInput(context, 0);
    }

    public void OnSkill2(InputAction.CallbackContext context)
    {
        HandleSkillInput(context, 1);
    }

    public void OnSkill3(InputAction.CallbackContext context)
    {
        HandleSkillInput(context, 2);
    }

    public void OnSkill4(InputAction.CallbackContext context)
    {
        HandleSkillInput(context, 3);
    }

    // Antes cada habilidad tenía el mismo bloque copiado con Debug.Log
    private void HandleSkillInput(InputAction.CallbackContext context, int index)
    {
        if (InputBlocked) return;

        if (context.started)
        {
            skillPressedIndex = index;
            skillCanceled = false;
        }

        if (context.canceled)
        {
            skillCanceled = true;
            skillPressedIndex = -1;
        }
    }

    private void Update()
    {
        if (attackBufferCounter > 0)
        {
            attackBufferCounter -= Time.deltaTime;
        }

        // Cinematic / dialogue / panel abierto: no camera look and no aiming.
        if (InputBlocked)
        {
            gamepadLookInput = Vector2.zero;
            isAiming = false;
            return;
        }

        var pad = Gamepad.current;
        gamepadLookInput = pad != null ? pad.rightStick.ReadValue() : Vector2.zero;

        //--> Aiming is a hold input: true only while the button is held
        bool actionHeld = aimAction != null && aimAction.enabled && aimAction.IsPressed();
        isAiming = actionHeld || aimFromEvent;
    }

    public void LateUpdate()
    {
        hasJumped = false;
        hasDashed = false;
        skill1Pressed = false;
        onLockTarget = false;

        scrollInput = Vector2.zero;
    }

    private void BufferAttack(AttackInputType type)
    {
        attackBufferCounter = attackBufferTime;
        bufferedAttackType = type;
    }

    public void UseAttackBufer()
    {
        attackBufferCounter = 0f;
        bufferedAttackType = AttackInputType.None;
    }

    //--> One press = one cast. Holding the key no longer recasts the skill every time the cooldown ends.
    public void UseSkillPress()
    {
        skillPressedIndex = -1;
    }

    // Solo lo "pulsado" (no el movimiento mantenido): saltos, dash, ataques en buffer, habilidades.
    private void ClearPressedInputs()
    {
        hasJumped = false;
        hasDashed = false;
        onLockTarget = false;
        scrollInput = Vector2.zero;
        skill1Pressed = false;
        skillPressedIndex = -1;
        attackBufferCounter = 0f;
        bufferedAttackType = AttackInputType.None;
        onMelee = false;
        aimFromEvent = false;
        isAiming = false;
    }

    public void ClearInputs()
    {
        rawMoveInput = Vector2.zero;

        hasJumped = false;
        hasDashed = false;

        isAiming = false;
        aimFromEvent = false;
        lookInput = Vector2.zero;
        gamepadLookInput = Vector2.zero;
        onLockTarget = false;

        scrollInput = Vector2.zero;

        skill1Pressed = false;
        skillPressedIndex = -1;

        attackBufferCounter = 0f;
        bufferedAttackType = AttackInputType.None;

        onMelee = false;
    }
}
