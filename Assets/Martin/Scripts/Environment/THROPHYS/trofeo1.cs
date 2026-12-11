using GameJolt.API;
using UnityEngine;

public class trofeo1 : MonoBehaviour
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
            Trophies.Unlock(319088);

            Debug.Log("Trofeo del primer item desbloqueado.");
        }
    }
}