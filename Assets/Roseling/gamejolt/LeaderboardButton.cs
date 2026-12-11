
using UnityEngine;
using GameJolt.UI;
using UnityEngine.UI;

public class LeaderboardButton : MonoBehaviour
{
    void Start()
    {
        GetComponent<Button>().onClick.AddListener(() =>
        {
            GameJoltUI.Instance.ShowLeaderboards();
        });
    }
}
