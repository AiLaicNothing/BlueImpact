
using GameJolt.API;
using UnityEngine;

public class LogLeaderboard : MonoBehaviour
{
    public int tableID = 0;
    private bool scoreSent = false;

    public void SendScore()
    {
        if (scoreSent) return;

        int totalKills = EnemyKillCounter.Instance.enemiesKilled;

        string scoreText = totalKills + " Enemigos eliminados";

        Scores.Add(totalKills, scoreText, tableID, "", (bool success) =>
        {
            if (success)
            {
                scoreSent = true;
                Debug.Log("Ranking actualizado");
            }
            else
            {
                Debug.LogError("Error, no se actualizó");
            }
        });
    }
}
