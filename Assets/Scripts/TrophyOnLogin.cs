using GameJolt.API;
using UnityEngine;

public class TrophyOnLogin : MonoBehaviour
{
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        Trophies.Unlock(318536);
    }

    // Update is called once per frame
    void Update()
    {
        
    }
}
