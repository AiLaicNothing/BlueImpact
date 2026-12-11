using GameJolt.UI;
using UnityEngine;
using UnityEngine.UI;

public class RankingButton : MonoBehaviour
{
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        GetComponent<Button>().onClick.AddListener(() =>
        {
            GameJoltUI.Instance.ShowLeaderboards();
        });
    }

    // Update is called once per frame
    void Update()
    {
        
    }
}
