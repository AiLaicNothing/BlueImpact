using UnityEngine;
using GameJolt.UI;
using UnityEngine.UI;

public class TrophiesButton : MonoBehaviour
{
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        GetComponent<Button>().onClick.AddListener(() =>
       {
           GameJoltUI.Instance.ShowTrophies();
       });
    }

    // Update is called once per frame
    void Update()
    {
        
    }
}
