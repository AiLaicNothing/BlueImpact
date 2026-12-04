using Unity.Cinemachine;
using UnityEngine;

public class CameraID : MonoBehaviour
{
    [SerializeField] private int id;

    [SerializeField] private CinemachineCamera cameraReference;

    public int ID => id;

    public CinemachineCamera Camera => cameraReference;

    private void Reset()
    {
        cameraReference = GetComponent<CinemachineCamera>();
    }

    private void OnEnable()
    {
        if (cameraReference == null) cameraReference = GetComponent<CinemachineCamera>();

        // Lets CameraRequest.cameraID find this camera from any loaded scene
        // (needed for cameras used from ScriptableObjects, e.g. Dialogue_Data).
        CameraDirector.Register(id, cameraReference);
    }

    private void OnDisable()
    {
        CameraDirector.Unregister(id, cameraReference);
    }
}