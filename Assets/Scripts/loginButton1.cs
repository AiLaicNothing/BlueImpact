using UnityEngine;
using GameJolt.UI;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class loginButton1 : MonoBehaviour

{
    public void OpenMainMenu()
    {
        Debug.Log("¡BOTÓN PRESIONADO!");
        SceneManager.LoadScene("MainMenuScene");
    }

}