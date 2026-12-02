using Unity.Cinemachine;
using UnityEngine;

public class CinematicRef : MonoBehaviour
{
    public static CinematicRef Instance { get; private set; }

    public CinemachineCamera camaraGameplay;  // ThirdPerson_Camera
    public CinemachineBrain brain;            // el de Camera

    void Awake() => Instance = this;
    void OnDestroy() { if (Instance == this) Instance = null; }
}
