using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Congela la rotación de la cámara (CMF.CameraController) mientras hay un panel abierto
/// (pausa, journal, inspección, popups, skills, stats, checkpoint... todo lo que use GamepadCursor)
/// o durante cinemáticas. Se instala solo al iniciar el juego: no hace falta agregarlo a ningún prefab.
/// </summary>
public class CameraInputLock : MonoBehaviour
{
    private static CameraInputLock instance;

    // Controladores que este script apagó (para restaurar solo esos al cerrar el panel)
    private readonly HashSet<CMF.CameraController> disabledByLock = new HashSet<CMF.CameraController>();
    private float nextScan;
    private bool locked;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (instance != null) return;

        var go = new GameObject("CameraInputLock") { hideFlags = HideFlags.HideInHierarchy };
        DontDestroyOnLoad(go);
        instance = go.AddComponent<CameraInputLock>();
    }

    private void Update()
    {
        var gm = GameModeManager.Instance;
        bool shouldLock = gm != null && gm.CurrentMode != GameMode.Gameplay;

        if (shouldLock != locked)
        {
            locked = shouldLock;
            if (locked) LockAll(); else UnlockAll();
            return;
        }

        // Mientras está bloqueado, apagar también controladores nuevos (personaje recién instanciado)
        if (locked && Time.unscaledTime >= nextScan)
        {
            nextScan = Time.unscaledTime + 0.25f;
            LockAll();
        }
    }

    private void LockAll()
    {
        var all = FindObjectsByType<CMF.CameraController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (var c in all)
        {
            if (c != null && c.enabled)
            {
                c.enabled = false;
                disabledByLock.Add(c);
            }
        }
    }

    private void UnlockAll()
    {
        foreach (var c in disabledByLock)
            if (c != null) c.enabled = true;
        disabledByLock.Clear();
    }

    private void OnDestroy()
    {
        // Nunca dejar la cámara bloqueada al salir
        UnlockAll();

        if (instance == this) instance = null;
    }
}
