
using UnityEngine;

public class PlayerDeathCounter : MonoBehaviour
{
    public static PlayerDeathCounter Instance;

    public int deaths = 0;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public void AddDeath()
    {
        deaths++;

        Debug.Log("Muertes del jugador: " + deaths);
    }
}
