using GameJolt.API;
using UnityEngine;

public class trofeo2 : MonoBehaviour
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
            Trophies.Unlock(319225);

            Debug.Log("Trofeo del primer item desbloqueado.");
        }
    }
}