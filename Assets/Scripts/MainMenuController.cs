using UnityEngine;
using GameJolt.UI;
using UnityEngine.SceneManagement;

public class MainMenuController : MonoBehaviour
{
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        GameJoltUI.Instance.ShowSignIn((success)=>
        {
            if(success)
            {
                SceneManager.LoadScene("Menu");
            }
            else
            {
                Debug.Log("Error, jalarás");
            }
        });       
    }

    // Update is called once per frame
    void Update()
    {
        
    }
}
