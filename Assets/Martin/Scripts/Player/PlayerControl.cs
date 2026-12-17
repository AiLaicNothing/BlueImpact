using CMF;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

public class PlayerControl : Controller, IDamageable
{
    #region Events

    // Evento global: cualquier sistema puede suscribirse para reaccionar a la muerte
    // (ej. DeathScreenUI, ElevatorEvent) sin acoplarse directamente.
    public static event System.Action OnPlayerDied;

    #endregion

    #region Inspector - Movement

    [Header("Movement")]
    public float moveSpeed = 7;
    public float jumpSpeed = 10;

    //Jump duration variables;
    public float jumpDuration = 0.2f;
    public float gravity = 10;
    public float slideGravity = 5f;

    //How fast the controller can change direction while in the air;
    //Higher values result in more air control;
    public float airControlRate = 2f;

    //'AirFriction' determines how fast the controller loses its momentum while in the air;
    //'GroundFriction' is used instead, if the controller is grounded;
    public float airFriction = 0.5f;
    public float groundFriction = 100f;
    public float slopeLimit = 80f;
    public bool useLocalMomentum;
    public Transform camTransform;

    [Header("Coyote Time")]
    [SerializeField, Min(0f)] private float coyoteTime = 0.15f;

    [Header("Rotation")]
    [SerializeField] private float rotSpeed = 10f;
    [SerializeField] private Transform playerModel;

    [Header("Lock")]
    [SerializeField] private LayerMask groundMask;
    [SerializeField] private float snapMaxDistance = 20f;

    #endregion

    #region Inspector - Dash

    [Header("Dash")]
    [SerializeField] private float dashDistance = 5f;
    [SerializeField] private float dashDuration = 0.3f;
    [SerializeField] private float dashCost = 20f;
    [Tooltip("Seconds after the dash starts when invulnerability begins.")]
    [SerializeField, Min(0f)] private float dashInvulnerableStart = 0f;
    [Tooltip("How long (seconds) the player can't be damaged during the dash. 0 = no i-frames.")]
    [SerializeField, Min(0f)] private float dashInvulnerableDuration = 0.25f;
    [SerializeField] GameObject dust;

    #endregion

    #region Inspector - Melee Combat

    [Header("Combat")]
    [SerializeField] private MeleeAttackCombo normalCombo;

    [Header("Attack Lunge Collision")]
    [Tooltip("Layers that stop the attack lunge (walls, props, enemies).")]
    [SerializeField] private LayerMask attackMoveBlockMask = ~0;
    [Tooltip("Also stop at enemy trigger hurtboxes (ex: Morgana's tail/arms), not only at their body collider.")]
    [SerializeField] private bool stopAtEnemyHurtboxes = true;
    [Tooltip("Stop the lunge instead of moving off a ledge.")]
    [SerializeField] private bool stopLungeAtLedges = true;
    [SerializeField] private float ledgeCheckDistance = 0.6f;
    [SerializeField] private float attackMoveSkin = 0.03f;

    #endregion

    #region Inspector - Range & Aim

    [Header("Range")]
    //--> A character is ranged when it has ShootData assigned
    [SerializeField] private Transform firePoint;
    [SerializeField] private ShootData shootData;
    [SerializeField] private LayerMask whatIsHitable;

    [Header("Aim")]
    [Tooltip("Move speed multiplier while aiming (ranged characters).")]
    [SerializeField, Range(0f, 1f)] private float aimMoveSpeedMultiplier = 0.6f;

    #endregion

    #region Inspector - Skills

    [Header("Skills")]
    [SerializeField] private int maxSkillSlot = 4;
    [SerializeField] private Skill[] skills = new Skill[4];

    #endregion

    #region Inspector - Audio

    [Header("Audios")]
    [SerializeField] public AudioSource audioLoopSource;
    [SerializeField] public AudioClip walk;
    [SerializeField] public AudioClip dash;
    [SerializeField] public AudioClip jump;
    [SerializeField] public AudioClip land;
    [SerializeField] public AudioClip onHit;
    [SerializeField] public AudioClip onDead;
    [SerializeField] public AudioClip meleeAttack;
    [SerializeField] public AudioClip shootSound;
    [SerializeField] private float sfxVolume = 0.8f;

    #endregion

    #region Inspector - Debug

    [Header("Debug")]
    [SerializeField] private bool showDebug;
    [SerializeField] private GameObject hitboxPrefab;

    #endregion

    #region Runtime State

    public bool canDash;
    public bool IsInputLocked { get; private set; }
    public bool isPerformingAct = false;
    public bool blockVelocity = false;

    //--> Set by the Skill state when the current skill allows moving while casting
    public bool canMoveWhileActing = false;
    //--> Set by a skill whose effect lasts longer than its actionTime (ex: Solar Descent).
    //    While true the Skill state doesn't end, so normal movement can't take over mid-skill.
    public bool skillHoldsControl = false;
    public bool isDead { get; set; }  // ✅ CAMBIO: private set → public set
    public CharacterInfo CurrentCharacterInfo { get; set; }

    ControllerState currentState = ControllerState.Falling;

    public enum ControllerState
    {
        Grounded,
        Sliding,
        Falling,
        Rising,
        Jumping,
    }

    //Current momentum;
    protected Vector3 momentum = Vector3.zero;

    //-->Saved from last frame
    Vector3 savedVel = Vector3.zero;
    Vector3 savedMoveVel = Vector3.zero;

    float currentJumpStartTime = 0f;
    private float coyoteExpireTime = float.NegativeInfinity;
    private float lastGroundedTime = float.NegativeInfinity;
    private bool hasJumpedSinceGrounded;

    //Jump key variables;
    bool jumpInputIsLocked = false;
    bool jumpKeyWasPressed = false;
    bool jumpKeyWasLetGo = false;
    bool jumpKeyIsPressed = false;

    private Coroutine attackMovementRoutine;
    private readonly HashSet<IDamageable> damagedThisSwing = new HashSet<IDamageable>();
    private List<Skill> unlockedSkills = new List<Skill>();
    private float[] skillsCD;

    // Multiplicador de velocidad de movimiento (1 = normal). Expira solo: quien lo aplica debe refrescarlo.
    private float slowMultiplier = 1f;
    private float slowUntil = -1f;
    private float invulnerableUntil = -1f;
    private bool isAudioMuted = false;
    private RigidbodyConstraints previousConstraints = RigidbodyConstraints.None;

    #endregion

    #region Components & References

    private Mover mover;
    private Transform tr;
    private Rigidbody rb;
    private Collider bodyCollider;
    private Animator anim;
    private Camera mainCam;
    private PlayerInputHandler input;
    public LockOnTarget lockOnTarget;
    private PlayerAim_Controller aimController;
    private P_Skill_UI skillUI;
    private CharacterStats stats;

    #endregion

    #region State Machines

    private PlayerStateMachine moveSM;
    public P_Iddle_State iddle_State;
    public P_Move_State move_State;
    public P_Jump_State jump_State;
    public P_Fall_State fall_State;

    private PlayerStateMachine actionSM;
    public P_Iddle_AState iddle_AState;
    public P_Attack_AState attack_AState;
    public P_Shoot_AState shoot_AState;
    public P_Skill_AState skill_AState;
    public P_Dash_AState dash_AState;

    #endregion

    #region Public Accessors

    public Rigidbody Rb => rb;
    public Animator Anim => anim;
    public CharacterStats _Stats => stats;
    public Camera MainCam => mainCam;
    public Transform Cam => camTransform;
    public Transform Model => playerModel;
    public PlayerInputHandler Input => input;
    public LockOnTarget LockOnTarget => lockOnTarget;
    public PlayerAim_Controller AimController => aimController;

    public float DashCost => dashCost;
    public float DashDuration => dashDuration;
    public float DashDistance => dashDistance;
    public float DashInvulnerableStart => dashInvulnerableStart;
    public float DashInvulnerableDuration => dashInvulnerableDuration;

    public MeleeAttackCombo NormalCombo => normalCombo;
    public bool IsRange => shootData != null;

    //--> True while a ranged character holds the aim button
    public bool IsAiming => IsRange && input != null && input.isAiming && !IsInputLocked && !isDead;
    public ShootData ShootData => shootData;
    public Transform FirePoint => firePoint;
    public int MaxSkillSlot => maxSkillSlot;

    #endregion

    #region Unity Lifecycle

    private void Awake()
    {
        RegisterComponents();
        RegisterStates();
        mainCam = Camera.main;

        // Si no se asignó la cámara en el inspector, usar la principal
        if (camTransform == null && mainCam != null) camTransform = mainCam.transform;

        //--> Ranged characters (with ShootData) get the aim mode automatically
        aimController = GetComponent<PlayerAim_Controller>();
        if (aimController == null && IsRange) aimController = gameObject.AddComponent<PlayerAim_Controller>();

        // Crear cooldowns aquí: IsSkillReady puede llamarse antes de Start
        skillsCD = new float[maxSkillSlot];
        bodyCollider = GetComponent<Collider>();
    }

    private void Start()
    {
        skillUI = FindAnyObjectByType<P_Skill_UI>();
        if (skillUI != null) skillUI.RefreshIcons();
        InitializeSkills();
        if (SaveLoadManager.canLoad)
        {
            if (skillUI != null) skillUI.RefreshIcons();
        }
        // ✅ ASIGNAR UI INPUT MODULE
        var playerInput = GetComponent<PlayerInput>();
        if (playerInput != null)
        {
            var uiInputModule = FindAnyObjectByType<InputSystemUIInputModule>();
            if (uiInputModule != null)
            {
                playerInput.uiInputModule = uiInputModule;
            }
            else
            {
                Debug.LogError("❌ InputSystemUIInputModule no encontrado");
            }
        }

        moveSM.Initialize(iddle_State);
        actionSM.Initialize(iddle_AState);

        if (GameModeManager.Instance != null)
        {
            GameModeManager.Instance.OnGameModeChanged += HandleGameModeChanged;
            Debug.Log("PlayerControl suscrito");
        }
        else
        {
            Debug.LogError("GameModeManager no encontrado");
        }

    }

    private void OnDisable()
    {
        if (GameModeManager.Instance != null)
        {
            GameModeManager.Instance.OnGameModeChanged -= HandleGameModeChanged;
        }
    }

    private void Update()
    {
        // Muerto: se corta el loop de pasos aquí, porque la máquina de estados ya no corre
        if (isDead)
        {
            StopFootsteps();
            return;
        }

        UpdateFootsteps();

        //CheckGround();

        if (IsInputLocked) return;

        moveSM.Update();
        HandleJumpKeyInput();
        actionSM.Update();
    }

    private void FixedUpdate()
    {
        if (isDead) return;

        //  Actualizar cooldowns
        for (int i = 0; i < skillsCD.Length; i++)
        {

            if (skillsCD[i] > 0)
            {
                skillsCD[i] -= Time.fixedDeltaTime;
            }
        }

        if (IsInputLocked)
        {
            rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);

            return;
        }

        if (!isPerformingAct || canMoveWhileActing) HandleMovement();

        if (blockVelocity) rb.linearVelocity = Vector3.zero;
    }

    #endregion

    #region Initialization

    private void RegisterComponents()
    {
        rb = GetComponent<Rigidbody>();
        anim = GetComponentInChildren<Animator>();
        stats = GetComponent<CharacterStats>();
        input = GetComponent<PlayerInputHandler>();
        lockOnTarget = GetComponent<LockOnTarget>();

        mover = GetComponent<Mover>();
        tr = transform;

    }

    private void RegisterStates()
    {
        moveSM = new PlayerStateMachine();
        actionSM = new PlayerStateMachine();

        iddle_State = new P_Iddle_State(this);
        move_State = new P_Move_State(this);
        jump_State = new P_Jump_State(this);
        fall_State = new P_Fall_State(this);

        iddle_AState = new P_Iddle_AState(this);
        attack_AState = new P_Attack_AState(this);
        shoot_AState = new P_Shoot_AState(this);
        skill_AState = new P_Skill_AState(this);
        dash_AState = new P_Dash_AState(this);
    }

    #endregion

    #region State Machine Control

    public void ChangeState(PlayerState nextState)
    {
        moveSM.ChangeState(nextState);
    }

    public void ChangeActionState(PlayerState nextState)
    {
        actionSM.ChangeState(nextState);
    }

    #endregion

    #region Game Mode & Input Lock

    private void HandleGameModeChanged(GameMode mode)
    {
        switch (mode)
        {
            case GameMode.Gameplay:
                UnlockPlayerControl();
                break;

            case GameMode.UI:
            case GameMode.Puzzle:
            case GameMode.Dialogue:
            case GameMode.Cutscene:
                LockPlayerControl();
                break;
        }
    }

    public void LockPlayerControl()
    {
        // 🔒 IMPORTANTE: Si ya está bloqueado, NO sobrescribir previousConstraints
        if (IsInputLocked)
        {
            if (showDebug)
            {
                Debug.Log("[PlayerControl] ⚠️ Ya estaba bloqueado, ignorando segunda llamada");
            }
            return;
        }

        IsInputLocked = true;
        previousConstraints = rb.constraints;

        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;

        // NEW: if airborne (jump/dash), put the player on the floor first
        if (!IsGrounded())
            SnapToGround();

        // NEW: don't leave jump/fall/dash states running
        if (moveSM != null && !(moveSM.currentState is P_Iddle_State))
            moveSM.ChangeState(iddle_State);
        if (actionSM != null && actionSM.currentState == dash_AState)
            actionSM.ChangeState(iddle_AState);

        rb.constraints = RigidbodyConstraints.FreezeAll;
        input.ClearInputs();

        if (Anim != null)
        {
            Anim.SetBool("Walking", false);
            Anim.SetBool("Falling", false);
        }
    }

    private void SnapToGround()
    {
        Collider col = GetComponent<Collider>();
        Vector3 origin = col.bounds.center;
        float feetOffset = rb.position.y - col.bounds.min.y;   // distance from pivot to collider bottom

        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, snapMaxDistance,
            groundMask, QueryTriggerInteraction.Ignore))
        {
            Vector3 p = rb.position;
            p.y = hit.point.y + feetOffset;
            rb.position = p;
            transform.position = p;   // apply immediately, before FreezeAll
        }
    }

    public void UnlockPlayerControl()
    {
        IsInputLocked = false;

        // 🔓 Restaurar constraints previos
        rb.constraints = previousConstraints;

        input.ClearInputs();

        if (showDebug)
        {
            Debug.Log("[PlayerControl] 🔓 CONTROL DESBLOQUEADO");
        }
    }

    #endregion

    #region Movement

    private void HandleMovement()
    {
        mover.CheckForGround();

        currentState = DecideControllerState();

        // Remember the last moment the player was grounded.
        if (currentState == ControllerState.Grounded)
        {
            lastGroundedTime = Time.time;
            hasJumpedSinceGrounded = false;
        }

        HandleMomentum();
        HandleJump();

        Vector3 _velocity = Vector3.zero;

        if (currentState == ControllerState.Grounded) _velocity = CalculateMoveVel();

        Vector3 _worldMomentum = momentum;

        if (useLocalMomentum)
        {
            _worldMomentum = tr.localToWorldMatrix * momentum;
        }

        _velocity += _worldMomentum;

        mover.SetExtendSensorRange(IsGrounded());
        mover.SetVelocity(_velocity);

        savedVel = _velocity;
        savedMoveVel = CalculateMoveVel();

        jumpKeyWasPressed = false;
    }

    ControllerState DecideControllerState()
    {
        bool _isRising = IsRisingOrFalling() && (VectorMath.GetDotProduct(GetMomentum(), tr.up) > 0f);

        bool _isSliding = mover.IsGrounded() && IsGroundTooSteep();

        if (currentState == ControllerState.Grounded)
        {
            if (_isRising)
            {
                coyoteExpireTime = float.NegativeInfinity;
                OnGroundContactLost();
                return ControllerState.Rising;
            }
            if (!mover.IsGrounded())
            {
                coyoteExpireTime = float.NegativeInfinity;
                OnGroundContactLost();
                return ControllerState.Falling;
            }
            if (_isSliding)
            {
                coyoteExpireTime = float.NegativeInfinity;
                OnGroundContactLost();
                return ControllerState.Sliding;
            }

            coyoteExpireTime = float.NegativeInfinity;
            return ControllerState.Grounded;
        }

        if (currentState == ControllerState.Falling)
        {
            if (_isRising)
            {
                return ControllerState.Rising;
            }
            if (mover.IsGrounded() && !_isSliding)
            {
                OnGroundContactRegained();
                GameObject vfx = Instantiate(dust, new Vector3(Model.position.x, Model.position.y - 1f, Model.position.z), Model.rotation);
                Destroy(vfx, 3);
                PlayAudio(land, sfxVolume);
                return ControllerState.Grounded;
            }
            if (_isSliding)
            {
                return ControllerState.Sliding;
            }
            return ControllerState.Falling;
        }

        if (currentState == ControllerState.Sliding)
        {
            if (_isRising)
            {
                OnGroundContactLost();
                return ControllerState.Rising;
            }
            if (!mover.IsGrounded())
            {
                OnGroundContactLost();
                return ControllerState.Falling;
            }
            if (mover.IsGrounded() && !_isSliding)
            {
                OnGroundContactRegained();
                PlayAudio(land, sfxVolume);
                return ControllerState.Grounded;
            }
            return ControllerState.Sliding;
        }

        if (currentState == ControllerState.Rising)
        {
            if (!_isRising)
            {
                if (mover.IsGrounded() && !_isSliding)
                {
                    OnGroundContactRegained();
                    PlayAudio(land, sfxVolume);
                    return ControllerState.Grounded;
                }
                if (_isSliding)
                {
                    return ControllerState.Sliding;
                }
                if (!mover.IsGrounded())
                {
                    return ControllerState.Falling;
                }
            }
        }

        if (currentState == ControllerState.Jumping)
        {
            //Check for jump timeout;
            if ((Time.time - currentJumpStartTime) > jumpDuration) return ControllerState.Rising;

            //Check if jump key was let go;
            if (jumpKeyWasLetGo) return ControllerState.Rising;

            return ControllerState.Jumping;
        }

        return ControllerState.Falling;
    }

    private Vector3 CalculateMoveDir()
    {
        Vector3 _velocity = Vector3.zero;

        if (camTransform != null)
        {
            _velocity += Vector3.ProjectOnPlane(camTransform.right, tr.up).normalized * input.GetHorizontalMovementInput();
            _velocity += Vector3.ProjectOnPlane(camTransform.forward, tr.up).normalized * input.GetVerticalMovementInput();
        }
        else
        {
            Debug.LogError("Player: missing camera transform in PlayerController");
        }

        if (_velocity.magnitude > 1f) _velocity.Normalize();

        return _velocity;
    }

    private Vector3 CalculateMoveVel()
    {
        Vector3 _velocity = CalculateMoveDir();

        _velocity *= moveSpeed * CurrentSpeedMultiplier;

        if (IsAiming) _velocity *= aimMoveSpeedMultiplier;

        return _velocity;
    }

    private float CurrentSpeedMultiplier => Time.time < slowUntil ? slowMultiplier : 1f;

    // Si ya hay una ralentización activa, se queda la más fuerte. La duración siempre se extiende.
    public void ApplySlow(float multiplier, float duration)
    {
        float m = Mathf.Clamp01(multiplier);

        slowMultiplier = Time.time < slowUntil ? Mathf.Min(slowMultiplier, m) : m;
        slowUntil = Mathf.Max(slowUntil, Time.time + Mathf.Max(0f, duration));
    }

    private void HandleMomentum()
    {
        if (useLocalMomentum) momentum = tr.localToWorldMatrix * momentum;

        Vector3 _vecticalMomentum = Vector3.zero;
        Vector3 _horizontalMomentum = Vector3.zero;

        //Split momentum into vertical and horizontal components;
        if (momentum != Vector3.zero)
        {
            _vecticalMomentum = VectorMath.ExtractDotVector(momentum, tr.up);
            _horizontalMomentum = momentum - _vecticalMomentum;
        }

        //Add gravity to vertical momentum;
        _vecticalMomentum -= tr.up * gravity * Time.deltaTime;

        //Remove any downward force if the controller is grounded;
        if (currentState == ControllerState.Grounded && VectorMath.GetDotProduct(_vecticalMomentum, tr.up) < 0f)
        {
            _vecticalMomentum = Vector3.zero;
        }

        //Manipulate momentum to steer controller in the air (if controller is not grounded or sliding);
        if (!IsGrounded())
        {
            Vector3 _movementVel = CalculateMoveVel();

            if (_horizontalMomentum.magnitude > moveSpeed)
            {
                if (VectorMath.GetDotProduct(_movementVel, _horizontalMomentum.normalized) > 0f)
                {
                    _movementVel = VectorMath.RemoveDotVector(_movementVel, _horizontalMomentum.normalized);
                }

                float _airControlMult = 0.25f;
                _horizontalMomentum += _movementVel * Time.deltaTime * airControlRate * _airControlMult;
            }
            else
            {
                _horizontalMomentum += _movementVel * Time.deltaTime * airControlRate;
                _horizontalMomentum = Vector3.ClampMagnitude(_horizontalMomentum, moveSpeed);
            }
        }

        if (currentState == ControllerState.Sliding)
        {
            //Calculate vector pointing away from slope;
            Vector3 _pointDownVector = Vector3.ProjectOnPlane(mover.GetGroundNormal(), tr.up).normalized;

            //Calculate movement velocity;
            Vector3 _slopeMovementVelocity = CalculateMoveVel();
            //Remove all velocity that is pointing up the slope;
            _slopeMovementVelocity = VectorMath.RemoveDotVector(_slopeMovementVelocity, _pointDownVector);

            //Add movement velocity to momentum;
            _horizontalMomentum += _slopeMovementVelocity * Time.fixedDeltaTime;
        }

        //Apply friction to horizontal momentum based on whether the controller is grounded;
        if (currentState == ControllerState.Grounded)
        {
            _horizontalMomentum = VectorMath.IncrementVectorTowardTargetVector(_horizontalMomentum, groundFriction, Time.deltaTime, Vector3.zero);
        }
        else
        {
            _horizontalMomentum = VectorMath.IncrementVectorTowardTargetVector(_horizontalMomentum, airFriction, Time.deltaTime, Vector3.zero);
        }

        momentum = _horizontalMomentum + _vecticalMomentum;

        if (currentState == ControllerState.Sliding)
        {
            //Project the current momentum onto the current ground normal if the controller is sliding down a slope;
            momentum = Vector3.ProjectOnPlane(momentum, mover.GetGroundNormal());

            //Remove any upwards momentum when sliding;
            if (VectorMath.GetDotProduct(momentum, tr.up) > 0f)
                momentum = VectorMath.RemoveDotVector(momentum, tr.up);

            //Apply additional slide gravity;
            Vector3 _slideDirection = Vector3.ProjectOnPlane(-tr.up, mover.GetGroundNormal()).normalized;
            momentum += _slideDirection * slideGravity * Time.deltaTime;
        }

        if (currentState == ControllerState.Jumping)
        {
            momentum = VectorMath.RemoveDotVector(momentum, tr.up);
            momentum += tr.up * jumpSpeed;
        }

        if (useLocalMomentum)
        {
            momentum = tr.worldToLocalMatrix * momentum;
        }

    }

    #endregion

    #region Jump

    void HandleJumpKeyInput()
    {
        bool _newJumpKeyPressedState = IsJumpKeyPressed();

        if (jumpKeyIsPressed == false && _newJumpKeyPressedState == true)
            jumpKeyWasPressed = true;

        if (jumpKeyIsPressed == true && _newJumpKeyPressedState == false)
        {
            jumpKeyWasLetGo = true;
            jumpInputIsLocked = false;
        }

        jumpKeyIsPressed = _newJumpKeyPressedState;
    }

    private void HandleJump()
    {
        bool isGrounded = currentState == ControllerState.Grounded;

        // Allow jumping after walking off an edge.
        bool canCoyoteJump = currentState == ControllerState.Falling &&
            !hasJumpedSinceGrounded &&
            Time.time - lastGroundedTime <= coyoteTime;

        if (!isGrounded && !canCoyoteJump) return;

        //--> No jumping in the middle of an action (e.g. a skill that allows moving while casting)
        if (isPerformingAct) return;

        // Keep the existing jump input and input lock.
        if ((jumpKeyIsPressed || jumpKeyWasPressed) && !jumpInputIsLocked)
        {
            if (isGrounded)
            {
                OnGroundContactLost();
            }

            // Prevent another jump until landing.
            hasJumpedSinceGrounded = true;
            lastGroundedTime = float.NegativeInfinity;
            jumpInputIsLocked = true;

            OnJumpStart();
            PlayAudio(jump, sfxVolume);

            currentState = ControllerState.Jumping;
        }
    }

    private void OnJumpStart()
    {
        if (useLocalMomentum) momentum = tr.localToWorldMatrix * momentum;

        momentum = VectorMath.RemoveDotVector(momentum, tr.up);

        momentum += tr.up * jumpSpeed;

        if (OnJump != null) OnJump(momentum);

        if (useLocalMomentum) momentum = tr.worldToLocalMatrix * momentum;
    }

    public bool IsJumpKeyPressed()
    {
        if (input == null) return false;

        return input.IsJumpKeyPressed();
    }

    #endregion

    #region Ground Contact

    private void OnGroundContactLost()
    {
        //If local momentum is used, transform momentum into world coordinates first;
        if (useLocalMomentum) momentum = tr.localToWorldMatrix * momentum;
        Vector3 _velocity = GetMovementVelocity();

        //Check if the controller has both momentum and a current movement velocity;
        if (_velocity.sqrMagnitude >= 0f && momentum.sqrMagnitude > 0f)
        {
            //Project momentum onto movement direction;
            Vector3 _projectedMomentum = Vector3.Project(momentum, _velocity.normalized);

            //Calculate dot product to determine whether momentum and movement are aligned;
            float _dot = VectorMath.GetDotProduct(_projectedMomentum.normalized, _velocity.normalized);

            //If current momentum is already pointing in the same direction as movement velocity,
            //Don't add further momentum (or limit movement velocity) to prevent unwanted speed accumulation;
            if (_projectedMomentum.sqrMagnitude >= _velocity.sqrMagnitude && _dot > 0f)
            {
                _velocity = Vector3.zero;
            }
            else if (_dot > 0f)
            {
                _velocity -= _projectedMomentum;
            }
        }

        //Add movement velocity to momentum;
        momentum += _velocity;

        if (useLocalMomentum) momentum = tr.worldToLocalMatrix * momentum;

    }

    private void OnGroundContactRegained()
    {
        //Call 'OnLand' event;
        if (OnLand != null)
        {
            Vector3 _collisionVelocity = momentum;

            //If local momentum is used, transform momentum into world coordinates first;
            if (useLocalMomentum) _collisionVelocity = tr.localToWorldMatrix * _collisionVelocity;

            OnLand(_collisionVelocity);
        }
    }

    private bool IsRisingOrFalling()
    {
        Vector3 _verticalMomentum = VectorMath.ExtractDotVector(GetMomentum(), tr.up);

        float _limit = 0.001f;

        return (_verticalMomentum.magnitude > _limit);
    }

    private bool IsGroundTooSteep()
    {
        if (!mover.IsGrounded()) return true;

        return (Vector3.Angle(mover.GetGroundNormal(), tr.up) > slopeLimit);
    }

    #endregion

    #region Melee Combat

    public void DoHit(int comboIndex)
    {
        AttackStep attack = normalCombo.attackSteps[comboIndex];

        // 🔊 Sonido de ataque melee
        PlayAudio(meleeAttack, sfxVolume);

        Vector3 center = playerModel.transform.position + playerModel.transform.forward * attack.hitBoxOffSet.z + Vector3.up * attack.hitBoxOffSet.y;

        Collider[] hits = Physics.OverlapBox(center, attack.hitBoxSize * 0.5f, playerModel.transform.rotation);

        if (showDebug)
        {
            ShowHitbox(center, attack.hitBoxSize, playerModel.rotation);
        }

        if (attack.attackVfx != null)
        {
            StartCoroutine(SpawnVfxAttack(attack));
        }

        damagedThisSwing.Clear();

        foreach (var hit in hits)
        {
            if (hit.CompareTag("Enemy"))
            {
                IDamageable damageable = hit.GetComponentInParent<IDamageable>();

                // Un enemigo con varios colliders recibe un solo golpe por ataque
                if (damageable != null && damagedThisSwing.Add(damageable))
                {

                    Vector3 hitDir = playerModel.transform.forward;

                    DamageInfo info = new DamageInfo
                    {
                        damage = CalculateDamage(attack.hitData.physicalScale, attack.hitData.magicalScale),
                        hitDirection = hitDir,
                        throwType = attack.hitData.throwType,
                        stunDuration = attack.hitData.stunDuration,
                        keepInAir = attack.hitData.keepInAir,
                        airHangDuration = attack.hitData.airHangDuration,
                        airLiftForce = attack.hitData.airLiftForce,
                        pushForce = attack.hitData.pushForce,
                        knockDownForce = attack.hitData.knockDownForce,
                        knockDownForwardScale = attack.hitData.knockDownForwardScale,
                        staggerBuild = attack.hitData.staggerCharge
                    };

                    damageable.TakeDamage(in info);

                }
            }
        }
    }

    //--> Single place to calculate player damage from the CharacterStats system
    public float CalculateDamage(float physicalScale, float magicalScale)
    {
        if (CharacterStatsManager.Instance == null) return 0f;

        return (CharacterStatsManager.Instance.GetCurrentStat(StatsType.Physical_Damage) * physicalScale) +
               (CharacterStatsManager.Instance.GetCurrentStat(StatsType.Magical_Damage) * magicalScale);
    }

    private IEnumerator SpawnVfxAttack(AttackStep attack)
    {
        if (attack.vfxSpawnTime > 0f) yield return new WaitForSeconds(attack.vfxSpawnTime);

        Transform root = playerModel != null ? playerModel : transform;

        Vector3 spawnPos = root.TransformPoint(attack.vfxOffset);
        Quaternion spawnRot = root.rotation * Quaternion.Euler(attack.vfxRotOffset);

        GameObject vfx = Instantiate(attack.attackVfx, spawnPos, spawnRot);
        vfx.transform.localScale = attack.vfxScale;

        if (attack.vfxDuration > 0f) Destroy(vfx, attack.vfxDuration);
    }

    #endregion

    #region Attack Lunge

    public void StartAttackMove(AttackStep attack, Vector3? lockTargetPos = null)
    {
        StopAttackMove();

        if (attack == null) return;
        if (attack.moveDis <= 0f) return;
        if (attack.moveDuration <= 0f) return;

        attackMovementRoutine = StartCoroutine(AttackMoveRoutine(attack, lockTargetPos));
    }

    public void StopAttackMove()
    {
        if (attackMovementRoutine != null)
        {
            StopCoroutine(attackMovementRoutine);
            attackMovementRoutine = null;
        }
    }

    //--> Attack lunge. The direction follows the model's CURRENT forward every physics step,
    //    so turning during the wind-up (input / lock-on) also steers the lunge.
    private IEnumerator AttackMoveRoutine(AttackStep attack, Vector3? lockTargetPos)
    {
        if (attack.moveStartTime > 0f) yield return new WaitForSeconds(attack.moveStartTime);

        if (rb == null || playerModel == null) yield break;

        float elapsed = 0f;
        float travelled = 0f;

        while (elapsed < attack.moveDuration)
        {
            if (!isPerformingAct) break;

            yield return new WaitForFixedUpdate();

            elapsed += Time.fixedDeltaTime;

            float t = Mathf.Clamp01(elapsed / attack.moveDuration);
            float easeT = attack.moveCurve != null && attack.moveCurve.length > 0 ? attack.moveCurve.Evaluate(t) : t;

            float targetTravel = attack.moveDis * easeT;
            float step = targetTravel - travelled;
            travelled = targetTravel;

            if (step <= 0f) continue;

            Vector3 dir = playerModel.forward;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.001f) dir = transform.forward;
            dir.Normalize();

            //--> With lock-on, never go past the stop distance of the target
            if (lockOnTarget != null && lockOnTarget.isTargeting && lockOnTarget.CurrentTarget != null)
            {
                //--> lockOnStopDistance = gap between the player and the enemy SURFACE,
                //    so it behaves the same for a goblin or for Morgana
                float allowed = GetSurfaceDistanceToTarget(lockOnTarget.CurrentTarget) - attack.lockOnStopDistance;
                if (allowed <= 0f) break;

                step = Mathf.Min(step, allowed);
            }

            Vector3 safeMove = GetSafeAttackMove(dir * step);
            if (safeMove.sqrMagnitude < 0.000001f) break; // blocked by a wall / enemy

            rb.MovePosition(rb.position + safeMove);
        }

        attackMovementRoutine = null;
    }

    //  Attack lunge collision
    //  - Casts the player's WHOLE capsule (not a sphere at the center), so low walls,
    //    railings and enemies of any height are detected.
    //  - Enemy size doesn't need a fixed number: the cast stops on the enemy's real colliders.
    //    With stopAtEnemyHurtboxes it also stops on trigger hurtboxes tagged "Enemy"
    //    (big bosses like Morgana, whose body capsule is smaller than the model).
    //  - Walkable slopes: the move slides along the slope instead of stopping.
    //  - Ledges: optional, the lunge stops instead of walking off.
    private Vector3 GetSafeAttackMove(Vector3 delta)
    {
        float distance = delta.magnitude;
        if (distance <= 0.0001f) return Vector3.zero;

        Vector3 dir = delta / distance;

        if (!CastAttackMove(dir, distance, out RaycastHit hit, out bool overlapping))
        {
            return LedgeSafe(delta);
        }

        //--> Already touching an enemy in front: don't move into it
        if (overlapping) return Vector3.zero;

        float safe = Mathf.Max(hit.distance - attackMoveSkin, 0f);

        //--> Walkable ramp (not an enemy): slide along it with the remaining distance
        bool isWalkable = Vector3.Angle(hit.normal, tr.up) < slopeLimit && !IsEnemyCollider(hit.collider);
        if (isWalkable)
        {
            Vector3 moved = dir * safe;
            Vector3 slide = Vector3.ProjectOnPlane(dir * (distance - safe), hit.normal);

            if (slide.sqrMagnitude > 0.000001f &&
                !CastAttackMove(slide.normalized, slide.magnitude, out _, out _, moved))
            {
                moved += slide;
            }
            return LedgeSafe(moved);
        }

        return LedgeSafe(dir * safe);
    }

    //--> Casts the player capsule. Returns true if something blocks the move.
    private bool CastAttackMove(Vector3 dir, float distance, out RaycastHit closest, out bool overlapping, Vector3 offset = default)
    {
        closest = default;
        overlapping = false;

        GetPlayerCapsule(out Vector3 p1, out Vector3 p2, out float radius);
        p1 += offset;
        p2 += offset;

        var triggers = stopAtEnemyHurtboxes ? QueryTriggerInteraction.Collide : QueryTriggerInteraction.Ignore;
        RaycastHit[] hits = Physics.CapsuleCastAll(p1, p2, radius, dir, distance + attackMoveSkin, attackMoveBlockMask, triggers);

        bool found = false;
        float best = float.MaxValue;

        foreach (var h in hits)
        {
            if (h.collider == null) continue;

            //--> Ignore the player itself (body, weapons, vfx...)
            if (h.collider.transform.IsChildOf(transform)) continue;

            bool isEnemy = IsEnemyCollider(h.collider);

            //--> Triggers only block when they are enemy hurtboxes
            if (h.collider.isTrigger && !isEnemy) continue;

            //--> Started inside this collider (Unity reports distance 0 / point zero).
            //    Block only if it is an enemy in front of us; otherwise ignore it.
            if (h.distance <= 0f && h.point == Vector3.zero)
            {
                if (!isEnemy) continue;

                Vector3 toOther = Vector3.ProjectOnPlane(h.collider.bounds.center - (p1 + p2) * 0.5f, tr.up);
                if (Vector3.Dot(toOther, dir) > 0f)
                {
                    overlapping = true;
                    closest = h;
                    return true;
                }
                continue;
            }

            if (h.distance < best)
            {
                best = h.distance;
                closest = h;
                found = true;
            }
        }

        return found;
    }

    private void GetPlayerCapsule(out Vector3 p1, out Vector3 p2, out float radius)
    {
        Vector3 up = tr.up;

        if (bodyCollider is CapsuleCollider cap)
        {
            Vector3 lossy = cap.transform.lossyScale;
            radius = cap.radius * Mathf.Max(Mathf.Abs(lossy.x), Mathf.Abs(lossy.z));
            float half = Mathf.Max(cap.height * 0.5f * Mathf.Abs(lossy.y) - radius, 0f);
            Vector3 center = cap.transform.TransformPoint(cap.center);

            //--> Slightly thinner than the real capsule so it doesn't snag on the floor
            radius *= 0.95f;
            p1 = center + up * half;
            p2 = center - up * half;
            return;
        }

        //--> Fallback for other collider types
        Bounds b = bodyCollider != null ? bodyCollider.bounds : new Bounds(rb.position + up, Vector3.one);
        radius = Mathf.Min(b.extents.x, b.extents.z) * 0.9f;
        float h2 = Mathf.Max(b.extents.y - radius, 0f);
        p1 = b.center + up * h2;
        p2 = b.center - up * h2;
    }

    //--> Don't lunge off a ledge: check there is ground under the destination
    private Vector3 LedgeSafe(Vector3 move)
    {
        if (!stopLungeAtLedges || move.sqrMagnitude < 0.000001f) return move;

        //--> The player root is at the feet (CMF); the collider floats a bit above the ground
        const float rayLift = 0.5f;
        Vector3 origin = rb.position + move + tr.up * rayLift;
        float rayLength = rayLift + ledgeCheckDistance;

        foreach (var g in Physics.RaycastAll(origin, -tr.up, rayLength, attackMoveBlockMask, QueryTriggerInteraction.Ignore))
        {
            if (!g.collider.transform.IsChildOf(transform)) return move;
        }

        return Vector3.zero;
    }

    private static bool IsEnemyCollider(Collider col)
    {
        if (col == null) return false;
        if (col.CompareTag("Enemy")) return true;
        return col.attachedRigidbody != null && col.attachedRigidbody.CompareTag("Enemy");
    }

    //--> Distance from the player capsule surface to the closest point of the target
    //    (all its colliders, hurtboxes included). Works for any enemy size or shape.
    private float GetSurfaceDistanceToTarget(Transform target)
    {
        GetPlayerCapsule(out Vector3 p1, out Vector3 p2, out float radius);
        Vector3 center = (p1 + p2) * 0.5f;

        float best = float.MaxValue;
        foreach (var col in target.GetComponentsInChildren<Collider>())
        {
            if (!col.enabled) continue;
            if (col.isTrigger && !(stopAtEnemyHurtboxes && IsEnemyCollider(col))) continue;
            if (col is MeshCollider mc && !mc.convex) continue; // ClosestPoint needs convex

            Vector3 closestPoint = col.ClosestPoint(center);
            float flat = Vector3.ProjectOnPlane(closestPoint - center, tr.up).magnitude;
            best = Mathf.Min(best, flat);
        }

        //--> No usable collider: fall back to the pivot
        if (best == float.MaxValue)
        {
            best = Vector3.ProjectOnPlane(target.position - center, tr.up).magnitude;
        }

        return Mathf.Max(best - radius, 0f);
    }

    #endregion

    #region Range Combat

    public void Shoot(Vector3 targetPoint)
    {
        if (shootData == null) return;
        if (shootData.proyectilePrefab == null) return;
        if (firePoint == null) return;

        Vector3 spawnPosition = firePoint.position;
        Vector3 direction = (targetPoint - spawnPosition).normalized;

        if (direction.sqrMagnitude < 0.0001f) direction = playerModel != null ? playerModel.forward : transform.forward;

        GameObject projectile = Instantiate(shootData.proyectilePrefab, spawnPosition, Quaternion.LookRotation(direction));

        // 🔊 Sonido de disparo
        PlayAudio(shootSound, sfxVolume);

        P_Projectile proyectile = projectile.GetComponent<P_Projectile>();

        if (proyectile != null)
        {
            proyectile.Initialize(shootData.hitData, this, direction, shootData.proyectileSpeed, Vector3.zero);
        }
    }

    #endregion

    #region Skills - Casting & Cooldowns

    public void UseSkill(int skillIndex, Vector3 targetPoint)
    {
        if (skillIndex < 0 || skillIndex >= skills.Length) return;

        Skill skill = skills[skillIndex];
        if (skill == null) return;

        //--> Cost and cooldown are handled by P_Skill_AState when the cast starts.
        //    (The cooldown is already running at this point, so no IsSkillReady check here.)

        Vector3 lockTargetPos = Vector3.zero;
        if (lockOnTarget != null && lockOnTarget.isTargeting && lockOnTarget.CurrentTarget != null)
        {
            lockTargetPos = lockOnTarget.CurrentTarget.position;
        }

        // Línea 659, antes de ExecuteSkill:
        PlayAudio(skill.castSound, sfxVolume);
        skill.ExecuteSkill(this, targetPoint, lockTargetPos);
    }

    public Skill GetSkill(int index)
    {
        if (index < 0 || index >= skills.Length)
        {
            return null;
        }

        return skills[index];
    }

    public bool IsSkillReady(int index)
    {
        if (index < 0 || index >= skillsCD.Length)
        {
            return false;
        }

        return skillsCD[index] <= 0f;
    }

    public void TriggerCooldown(int index)
    {
        if (index < 0 || index >= skills.Length)
        {
            return;
        }

        if (skills[index] == null)
            return;

        skillsCD[index] = skills[index].cooldown;
    }

    public float GetSkillCooldownRemaining(int index)
    {
        if (index < 0 || index >= skillsCD.Length) return 0f;

        return Mathf.Max(0f, skillsCD[index]);
    }

    public float GetSkillCooldownDuration(int index)
    {
        Skill skill = GetSkill(index);

        if (skill == null) return 0f;

        return skill.cooldown;
    }

    #endregion

    #region Skills - Unlock & Equip

    private void InitializeSkills()
    {
        // Si tienes skills en el array, considéralas desbloqueadas
        if (SaveLoadManager.canLoad)
        {
            LoadSkills();
        }
        else
        {
            SaveLoadManager.Instance.SaveGame("unlockedSkills", unlockedSkills);
        }
        foreach (var skill in skills)
        {
            if (skill != null && !unlockedSkills.Contains(skill))
            {
                unlockedSkills.Add(skill);
                SaveLoadManager.Instance.SaveGame("unlockedSkills", unlockedSkills);
            }
        }
    }

    void LoadSkills()
    {
        SaveData loadedData = SaveLoadManager.Instance.LoadGame();
        if (loadedData != null)
        {
            foreach (string id in loadedData.unlockedSkillsIDs)
            {
                Skill found = GameDatabase.Instance.GetSkillByID(id);
                if (found != null) unlockedSkills.Add(found);
            }
            //unlockedSkills = loadedData.unlockedSkills ?? new List<Skill>();
            skills = new Skill[loadedData.equipedSkillsIDs.Length];
            if (loadedData.equipedSkillsIDs != null)
            {
                for (int i = 0; i < loadedData.equipedSkillsIDs.Length && i < skills.Length; i++)
                {
                    string id = loadedData.equipedSkillsIDs[i];
                    if (!string.IsNullOrEmpty(id))
                    {
                        skills[i] = GameDatabase.Instance.GetSkillByID(id);
                    }
                }
            }

            for (int i = 0; i < skills.Length; i++)
            {
                if (skills[i] != null) EquipSkill(i, skills[i]);
            }
        }
    }

    public void UnlockSkill(Skill skill)
    {
        if (skill == null || unlockedSkills.Contains(skill))
            return;

        unlockedSkills.Add(skill);
        SaveLoadManager.Instance.SaveGame("unlockedSkills", unlockedSkills);
        Debug.Log($"✅ Desbloqueada: {skill.skillName}");

        TryAutoEquipSkill(skill);
    }

    private bool TryAutoEquipSkill(Skill skill)
    {
        int slotCount = Mathf.Min(maxSkillSlot, skills.Length);

        for (int i = 0; i < slotCount; i++)
        {
            // Antes se añadía la habilidad a unlockedSkills en cada vuelta del bucle (duplicados)
            if (skills[i] == null)
            {
                EquipSkill(i, skill);

                if (skillUI != null)
                    skillUI.RefreshIcons();

                return true;
            }
        }

        return false;
    }

    public List<Skill> GetUnlockedSkills()
    {
        return unlockedSkills;
    }

    public void EquipSkill(int slot, Skill skill)
    {
        if (slot >= 0 && slot < skills.Length)
        {
            skills[slot] = skill;
            SaveLoadManager.Instance.SaveGame("equipedSkills", skills);
            Debug.Log($"⚡ Equipada en slot {slot}: {skill?.skillName}");
        }
    }

    public void UnequipSkill(int slot)
    {
        if (slot >= 0 && slot < skills.Length)
        {
            skills[slot] = null;
            SaveLoadManager.Instance.SaveGame("equipedSkills", skills);
        }
    }

    public Skill GetEquippedSkill(int slot)
    {
        if (slot >= 0 && slot < skills.Length)
            return skills[slot];
        return null;
    }

    #endregion

    #region Camera & Model

    public Vector3 GetCameraRelativeDir(Vector2 inputDir)
    {
        var cam = mainCam;
        if (cam == null) return Vector3.zero;

        Vector3 camForward = cam.transform.forward;
        camForward.y = 0f;
        camForward.Normalize();

        Vector3 camRight = cam.transform.right;
        camRight.y = 0f;
        camRight.Normalize();

        Vector3 moveDir = camForward * inputDir.y + camRight * inputDir.x;
        moveDir.y = 0f;

        return moveDir.normalized;
    }

    public Vector3 GetViewPoint()
    {
        var cam = mainCam;

        if (cam == null) return transform.position;

        Ray ray = cam.ScreenPointToRay(new Vector3(Screen.width / 2f, Screen.height / 2f));

        if (Physics.Raycast(ray, out RaycastHit hit, 100f, whatIsHitable))
        {
            return hit.point;
        }

        return ray.origin + ray.direction * 100f;
    }

    public void RotatePlayerModelToward(Vector3 dir, float rotateSpeed)
    {
        if (dir.sqrMagnitude < 0.0001f) return;

        Quaternion targetRotation = Quaternion.LookRotation(dir.normalized);
        playerModel.rotation = Quaternion.Slerp(playerModel.rotation, targetRotation, rotateSpeed * Time.deltaTime);
    }

    #endregion

    #region Health & Damage

    public bool IsInvulnerable => Time.time < invulnerableUntil;

    [Header("Hit Stop (congelar al recibir golpe)")]
    [Tooltip("Segundos reales que se congela el juego cuando el jugador recibe daño. 0 = desactivado.")]
    [SerializeField] private float hurtHitStopDuration = 0.08f;

    [Header("Hit Flash (destello al recibir daño)")]
    [SerializeField] private Color hurtFlashColor = new Color(1f, 0.35f, 0.35f, 1f);
    [Tooltip("Segundos reales. 0 = desactivado.")]
    [SerializeField] private float hurtFlashDuration = 0.1f;

    [Header("Sacudida y vibración al recibir daño")]
    [SerializeField] private float hurtShake = 0.6f;
    [Tooltip("Motor suave, motor fuerte, segundos.")]
    [SerializeField] private Vector3 hurtRumble = new Vector3(0.5f, 0.8f, 0.18f);

    [Header("Invulnerabilidad tras recibir daño")]
    [Tooltip("Segundos sin poder recibir otro golpe después de uno. 0 = desactivado.")]
    [SerializeField] private float hurtInvulnerability = 0.5f;
    [Tooltip("Parpadear mientras dura la invulnerabilidad.")]
    [SerializeField] private bool blinkWhileInvulnerable = true;

    //--> Never shortens an invulnerability that is already running
    public void GrantInvulnerability(float duration)
    {
        if (duration <= 0f) return;
        invulnerableUntil = Mathf.Max(invulnerableUntil, Time.time + duration);
    }

    public void TakeDamage(in DamageInfo info)
    {
        if (isDead) return;

        //--> Dash i-frames: the hit is ignored completely
        if (IsInvulnerable) return;

        stats.ConsumeStat(StatsType.Health, (int)info.damage);

        // Recibir daño siempre se nota (force: no lo salta el intervalo mínimo).
        if (info.damage > 0f)
        {
            HitStop.Trigger(hurtHitStopDuration, force: true);
            HitFlash.Flash(gameObject, hurtFlashColor, hurtFlashDuration);
            CombatFeedback.Shake(hurtShake);
            CombatFeedback.Rumble(hurtRumble.x, hurtRumble.y, hurtRumble.z);

            // Un respiro tras cada golpe: evita recibir varios seguidos (injusto).
            if (!stats.IsDead() && hurtInvulnerability > 0f)
            {
                GrantInvulnerability(hurtInvulnerability);
                if (blinkWhileInvulnerable) HurtBlink.Blink(gameObject, hurtInvulnerability);
            }
        }

        Anim.SetTrigger("Attacked");
        // 🔊 Sonido de recibir daño
        PlayAudio(onHit, sfxVolume);

        if (stats.IsDead())
        {
            OnDead();
        }

        //anim.SetTrigger("Hit");
    }

    public void Heal(int amount)
    {
        if (isDead) return;

        stats.RestoreCurrentStat(StatsType.Health, amount);
    }

    // Botón "Reaparecer" de la pausa: muere a propósito y sigue el mismo camino que una muerte normal.
    public void ForceDeath()
    {
        if (isDead) return;

        stats.ConsumeStat(StatsType.Health, 999999);
        OnDead();
    }

    private void OnDead()
    {
        isDead = true;  // ✅ SETEAR PRIMERO

        // Que no quede parpadeando (o invisible) durante la pantalla de muerte.
        if (TryGetComponent(out HurtBlink blink)) blink.Stop();

        Debug.Log("💀 Player muere");

        // 🔊 Sonido de muerte
        PlayAudio(onDead, sfxVolume);
        StopFootsteps();

        // 📢 Avisar a cualquier sistema suscrito (ej. DeathScreenUI, eventos de elevador)
        OnPlayerDied?.Invoke();

        // ✅ DeathScreenUI ahora controla el respawn después de la cuenta atrás
        // No llamar a Respawn() aquí - déjalo para el DeathScreenUI
    }

    #endregion

    #region Audio

    // Único control del loop de pasos. Solo suena al caminar en el suelo:
    // no en dash, ataque, aire, muerte, cinemática ni con el personaje bloqueado.
    [Tooltip("Segundos que los pasos siguen sonando si se pierde el suelo un instante (bordes de rampas, escalones).")]
    [SerializeField] private float footstepGroundGrace = 0.12f;
    private float footstepGroundTimer;

    private void UpdateFootsteps()
    {
        // Usa el estado del controlador en vez de la velocidad vertical:
        // en rampas la velocidad Y es alta aunque el jugador esté caminando.
        // Sliding (pendiente demasiado empinada) no cuenta como caminar.
        if (currentState == ControllerState.Grounded)
            footstepGroundTimer = footstepGroundGrace;
        else if (currentState == ControllerState.Jumping || currentState == ControllerState.Rising)
            footstepGroundTimer = 0f; // al saltar se corta al instante
        else
            footstepGroundTimer -= Time.deltaTime; // perdón breve al cambiar de pendiente

        bool canWalk =
            !isDead &&
            !IsInputLocked &&
            !blockVelocity &&
            (!isPerformingAct || canMoveWhileActing) &&
            footstepGroundTimer > 0f &&
            Input.moveInput.magnitude > 0.1f;

        // Velocidad a lo largo del suelo (sirve igual en plano y en rampa)
        Vector3 groundVelocity = mover.IsGrounded()
            ? Vector3.ProjectOnPlane(rb.linearVelocity, mover.GetGroundNormal())
            : Vector3.ProjectOnPlane(rb.linearVelocity, tr.up);

        if (canWalk && groundVelocity.magnitude > 0.1f)
            PlayFootstepLoop();
        else
            StopFootsteps();
    }

    private void PlayFootstepLoop()
    {
        if (isAudioMuted || walk == null || audioLoopSource == null) return;
        if (audioLoopSource.isPlaying && audioLoopSource.clip == walk) return;

        audioLoopSource.clip = walk;
        audioLoopSource.loop = true;
        audioLoopSource.volume = 1f;
        audioLoopSource.Play();
    }

    public void StopFootsteps()
    {
        if (audioLoopSource != null && audioLoopSource.isPlaying && audioLoopSource.clip == walk)
        {
            audioLoopSource.Stop();
        }
    }

    public void PlayAudio(AudioClip audio, float volume = 1)
    {
        // No reproducir si el audio del jugador está silenciado
        if (isAudioMuted) return;

        if (audio == null || Audio_Manager.Instance == null) return;
        Audio_Manager.Instance.PlaySFX(audio, volume);
    }

    public void PlayConstantAudio(AudioClip audio, float volume, bool ended)
    {
        if (!ended)
        {
            // No reproducir si el audio está silenciado
            if (isAudioMuted) return;

            if (rb.linearVelocity.magnitude < 0.01f) return;

            if (audioLoopSource == null || audioLoopSource.isPlaying) return;

            audioLoopSource.clip = audio;
            audioLoopSource.loop = true;
            audioLoopSource.volume = volume;
            audioLoopSource.Play();
        }
        else
        {
            if (audioLoopSource != null) audioLoopSource.Stop();
        }
    }

    /// <summary>
    /// Silencia o reactiva todos los sonidos del jugador (movimiento, ataque, habilidades, etc.)
    /// Útil para cinemáticas y eventos de cámara
    /// </summary>
    public void MutePlayerAudio(bool mute)
    {
        isAudioMuted = mute;

        if (mute)
        {
            // Detener audio de loop (caminar)
            if (audioLoopSource != null && audioLoopSource.isPlaying)
            {
                audioLoopSource.Stop();
            }

        }
    }

    #endregion

    #region Controller Overrides (CMF)

    public override Vector3 GetVelocity()
    {
        return savedVel;
    }

    public override Vector3 GetMovementVelocity()
    {
        return savedMoveVel;
    }

    public override bool IsGrounded()
    {
        return (currentState == ControllerState.Grounded || currentState == ControllerState.Sliding);
    }

    /// <summary>
    /// Empuje externo (onda de choque de un boss, explosiones...). En coordenadas de mundo.
    /// </summary>
    public void AddMomentum(Vector3 worldMomentum)
    {
        if (isDead) return;
        momentum += useLocalMomentum ? (Vector3)(tr.worldToLocalMatrix * worldMomentum) : worldMomentum;
    }

    public Vector3 GetMomentum()
    {
        Vector3 _worldMomentum = momentum;

        if (useLocalMomentum) _worldMomentum = tr.localToWorldMatrix * momentum;

        return _worldMomentum;
    }

    #endregion

    #region Debug

    public void ShowHitbox(Vector3 center, Vector3 size, Quaternion rot)
    {
        if (hitboxPrefab == null) return;

        GameObject box = Instantiate(hitboxPrefab, center, rot);

        box.transform.localScale = size;

        Destroy(box, 0.2f);
    }

    public GameObject ShowHitboxPersistent(Vector3 center, Vector3 size, Quaternion rot, GameObject debugBox)
    {
        if (hitboxPrefab == null) return null;

        if (debugBox == null)
        {
            debugBox = Instantiate(hitboxPrefab);
        }

        debugBox.transform.SetPositionAndRotation(center, rot);

        debugBox.transform.localScale = size;

        return debugBox;
    }

    #endregion
}