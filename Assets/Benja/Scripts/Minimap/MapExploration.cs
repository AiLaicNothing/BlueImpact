using System.Collections.Generic;
using UnityEngine;

// Descubre en el mapa las zonas marcadas "Reveal On Enter" cuando el jugador entra por primera vez. Se crea solo.
public class MapExploration : MonoBehaviour
{
    private const float CheckInterval = 0.5f;

    private static readonly HashSet<string> visited = new();
    private static readonly HashSet<string> pending = new();
    private static Object session;

    private MinimapPanel_UI panel;
    private float nextCheck;

    public static bool IsVisited(MapZoneData zone) => zone != null && zone.revealOnEnter && visited.Contains(zone.name);
    public static bool IsPending(MapZoneData zone) => IsVisited(zone) && pending.Contains(zone.name);
    public static void ClearPending(MapZoneData zone)
    {
        if (zone != null) pending.Remove(zone.name);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        var go = new GameObject("[MapExploration]");
        DontDestroyOnLoad(go);
        go.AddComponent<MapExploration>();
    }

    private void Update()
    {
        if (Time.unscaledTime < nextCheck) return;
        nextCheck = Time.unscaledTime + CheckInterval;

        // Cada partida (nueva o continuada) tiene su propio Checkpoints_Manager.
        if (Checkpoints_Manager.Instance == null) return;
        if (session != Checkpoints_Manager.Instance) StartSession();

        if (panel == null) panel = FindFirstObjectByType<MinimapPanel_UI>(FindObjectsInactive.Include);
        if (panel == null) return;

        PlayerControl player = PlayerSpawn_Manager.Instance != null ? PlayerSpawn_Manager.Instance.CurrentPlayerControl : null;
        if (player == null) return;

        Vector3 position = player.transform.position;

        foreach (MapZoneData zone in panel.Zones)
        {
            if (zone == null || !zone.revealOnEnter || visited.Contains(zone.name)) continue;
            if (!zone.Contains(position)) continue;

            visited.Add(zone.name);
            pending.Add(zone.name);
            Save();
            MapDiscoveryToast.NotifyArea(zone, panel);
        }
    }

    private static void StartSession()
    {
        session = Checkpoints_Manager.Instance;
        visited.Clear();
        pending.Clear();

        if (SaveLoadManager.canLoad && SaveLoadManager.Instance != null)
        {
            SaveData data = SaveLoadManager.Instance.LoadGame();
            if (data?.visitedMapAreas != null)
                foreach (string id in data.visitedMapAreas)
                    if (!string.IsNullOrEmpty(id)) visited.Add(id);
        }
        else Save();
    }

    private static void Save()
    {
        if (SaveLoadManager.Instance != null) SaveLoadManager.Instance.SaveGame("visitedMapAreas", visited);
    }
}
