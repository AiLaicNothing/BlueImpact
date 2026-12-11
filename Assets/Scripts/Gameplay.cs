using GameJolt.API;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.SocialPlatforms.Impl;

public class Gameplay : MonoBehaviour
{
    private TextMeshProUGUI scoreText;
    private int score;
    [SerializeField] private float timer;
    private bool sending;
    void Start()
    {
        scoreText=GetComponent<TextMeshProUGUI>();
        scoreText.text = $"Score {score}";
    }
    
    void Update()
    {
        timer -= Time.deltaTime;
        if (timer <= 0 && !sending)
        {
            sending = true;

            Scores.Add(score, $"Puntaje {score}", 1140499, "", (success) =>
            {
                if (success)
                {
                    SceneManager.LoadScene("LevelSelectorScene");
                    Debug.Log("Enviado correctamente");
                }
                else
                {
                    Debug.Log("Error");
                }
            });
        }   
        if(Keyboard.current.spaceKey.wasPressedThisFrame && !sending)
        {
            score++;
            scoreText.text = $"Score {score}";

        }
    }
}
