using CMF;
using System;
using Unity.Cinemachine;
using UnityEngine;

public class PlayerAim_Controller : MonoBehaviour
{
    [Header("Cameras")]
    [Tooltip("Aim camera. If empty, one is created at runtime as a child of the CMF camera pivot using the offset below.")]
    [SerializeField] private CinemachineCamera aimCamera;
    [Tooltip("Normal third person camera. Auto found under the camera pivot if empty (its lens is copied to the auto aim camera).")]
    [SerializeField] private CinemachineCamera normalCamera;
    [Tooltip("CMF CameraController (CameraControls). Auto found if empty.")]
    [SerializeField] private CameraController cameraController;

    [Header("Auto Aim Camera")]
    [Tooltip("Local position relative to the camera pivot. X = shoulder side, Z = distance behind.")]
    [SerializeField] private Vector3 aimCameraOffset = new Vector3(0.6f, -0.4f, -1.6f);
    [SerializeField] private float aimFieldOfView = 55f;

    [Header("Aim Camera Collision")]
    [SerializeField] private bool avoidObstacles = true;
    [SerializeField] private LayerMask collisionMask = ~0;
    [SerializeField] private float collisionRadius = 0.2f;
    [SerializeField] private float minDistanceFromObstacles = 0.1f;

    [Header("Model")]
    [Tooltip("Degrees per second the model turns to face the aim direction.")]
    [SerializeField] private float modelTurnSpeed = 900f;

    [Header("UI (optional)")]
    [SerializeField] private GameObject crosshair;

    public event Action<bool> OnAimChanged;
    public bool IsAiming { get; private set; }

    private PlayerControl player;
    private TurnTowardControllerVelocity modelRotation;
    private bool ownsModelRotation;

    private void Awake()
    {
        player = GetComponent<PlayerControl>();

        if (cameraController == null)
        {
            if (player != null && player.Cam != null) cameraController = player.Cam.GetComponentInParent<CameraController>();
            if (cameraController == null) cameraController = GetComponentInChildren<CameraController>(true);
        }

        if (normalCamera == null && cameraController != null)
        {
            foreach (var cam in cameraController.GetComponentsInChildren<CinemachineCamera>(true))
            {
                if (cam != aimCamera) { normalCamera = cam; break; }
            }
        }

        if (player != null && player.Model != null)
        {
            modelRotation = player.Model.GetComponent<TurnTowardControllerVelocity>();
        }

        if (aimCamera == null) CreateAimCamera();

        if (aimCamera != null) aimCamera.gameObject.SetActive(false);
        if (crosshair != null) crosshair.SetActive(false);
    }

    private void CreateAimCamera()
    {
        if (cameraController == null)
        {
            Debug.LogWarning("[PlayerAimController] No CameraController found, can't create the aim camera.", this);
            return;
        }

        var go = new GameObject("AimCinemachineCamera");
        go.SetActive(false);
        go.transform.SetParent(cameraController.transform, false);
        go.transform.localPosition = aimCameraOffset;
        go.transform.localRotation = Quaternion.identity;

        aimCamera = go.AddComponent<CinemachineCamera>();
        if (normalCamera != null) aimCamera.Lens = normalCamera.Lens;
        aimCamera.Lens.FieldOfView = aimFieldOfView;
    }

    private void LateUpdate()
    {
        bool wantsAim = player != null && player.IsAiming;

        if (wantsAim != IsAiming) SetAiming(wantsAim);

        if (IsAiming)
        {
            PlaceAimCamera();
            FaceAimDirection();
        }
        else if (ownsModelRotation && !IsLockedOn())
        {
            //--> Give the movement based rotation back once nothing else needs it
            if (modelRotation != null) modelRotation.enabled = true;
            ownsModelRotation = false;
        }
    }

    private void SetAiming(bool aiming)
    {
        IsAiming = aiming;

        //--> The Cinemachine brain picks the most recently activated camera
        if (aimCamera != null) aimCamera.gameObject.SetActive(aiming);
        if (crosshair != null) crosshair.SetActive(aiming);

        OnAimChanged?.Invoke(aiming);
    }

    private void FaceAimDirection()
    {
        if (player == null || player.Model == null) return;

        //--> Movement based rotation is off while aiming
        if (modelRotation != null && modelRotation.enabled)
        {
            modelRotation.enabled = false;
            ownsModelRotation = true;
        }

        //--> While locked on, LockOnTarget already turns the model toward the target
        if (IsLockedOn()) return;

        Transform model = player.Model;
        Vector3 up = model.parent != null ? model.parent.up : Vector3.up;

        Vector3 forward = cameraController != null ? cameraController.transform.forward
                        : (player.MainCam != null ? player.MainCam.transform.forward : model.forward);

        forward = Vector3.ProjectOnPlane(forward, up);
        if (forward.sqrMagnitude < 0.0001f) return;

        Quaternion target = Quaternion.LookRotation(forward.normalized, up);
        model.rotation = Quaternion.RotateTowards(model.rotation, target, modelTurnSpeed * Time.deltaTime);
    }

    private void PlaceAimCamera()
    {
        if (!avoidObstacles || aimCamera == null || cameraController == null) return;

        Transform pivot = cameraController.transform;
        Vector3 origin = pivot.position;
        Vector3 desired = pivot.TransformPoint(aimCameraOffset);
        Vector3 toCam = desired - origin;
        float distance = toCam.magnitude;

        if (distance < 0.001f)
        {
            aimCamera.transform.position = desired;
            return;
        }

        Vector3 dir = toCam / distance;
        float allowed = distance;

        var hits = Physics.SphereCastAll(origin, collisionRadius, dir, distance, collisionMask, QueryTriggerInteraction.Ignore);
        foreach (var hit in hits)
        {
            //--> Ignore the player's own colliders
            if (hit.transform.IsChildOf(transform)) continue;
            if (hit.distance <= 0f) continue;

            allowed = Mathf.Min(allowed, Mathf.Max(hit.distance - minDistanceFromObstacles, 0f));
        }

        aimCamera.transform.position = origin + dir * allowed;
    }

    private bool IsLockedOn()
    {
        return player != null && player.LockOnTarget != null && player.LockOnTarget.isTargeting;
    }

    private void OnDisable()
    {
        if (IsAiming) SetAiming(false);

        if (ownsModelRotation && modelRotation != null)
        {
            modelRotation.enabled = true;
            ownsModelRotation = false;
        }
    }
}
