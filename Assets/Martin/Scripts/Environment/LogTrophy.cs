using GameJolt.API;
using UnityEngine;

public class LogTrophy : MonoBehaviour
{
    private PickupPersistence pickup;
    private bool trophyUnlocked;

    void Awake()
    {
        pickup = GetComponent<PickupPersistence>();
    }

    void Update()
    {
        if (trophyUnlocked) return;

        if (pickup != null && pickup.IsCollected)
        {
            trophyUnlocked = true;
            Trophies.Unlock(319087);

            Debug.Log("Trofeo del primer log desbloqueado.");
        }
    }
}