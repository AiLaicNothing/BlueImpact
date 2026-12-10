using Unity.Cinemachine;
using UnityEngine;


[RequireComponent(typeof(CinemachineCamera))]
public class CameraBindToPlayer : MonoBehaviour
{
    [SerializeField] private Mode follow = Mode.PlayerRoot;
    [SerializeField] private Mode lookAt = Mode.PlayerRoot;
    [Tooltip("Used when the rig is not Humanoid: first child whose name contains this.")]
    [SerializeField] private string headBoneName = "Head";
    [SerializeField] private bool debug;

    public enum Mode
    {
        [Tooltip("Don't touch this target.")]
        Keep,
        PlayerRoot,
        PlayerHead
    }

    private CinemachineCamera cam;

    private void Awake()
    {
        cam = GetComponent<CinemachineCamera>();
    }

    private void OnEnable()
    {
        PlayerSpawn_Manager.OnPlayerSpawned += Bind;

        // Zone loaded after the player already spawned.
        PlayerControl player = CinematicUtils.FindPlayer();
        if (player != null) Bind(player);
    }

    private void OnDisable()
    {
        PlayerSpawn_Manager.OnPlayerSpawned -= Bind;
    }

    private void Bind(PlayerControl player)
    {
        if (player == null || cam == null) return;

        Transform f = Resolve(follow, player);
        Transform l = Resolve(lookAt, player);

        if (f != null) cam.Follow = f;
        if (l != null) cam.LookAt = l;

        if (debug)
        {
            Debug.Log($"[CameraBindToPlayer] '{cam.name}' Follow: {(cam.Follow != null ? cam.Follow.name : "none")} " +
                      $"LookAt: {(cam.LookAt != null ? cam.LookAt.name : "none")}", this);
        }
    }

    private Transform Resolve(Mode mode, PlayerControl player)
    {
        return mode switch
        {
            Mode.PlayerRoot => player.transform,
            Mode.PlayerHead => CinematicUtils.GetHead(player, headBoneName),
            _ => null
        };
    }
}
