using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public class GameJoltButton : MonoBehaviour
{
    public enum ButtonAction { SignIn, Trophies, Leaderboards, SignOut, SubmitScores }

    [SerializeField] private ButtonAction action = ButtonAction.Trophies;

    private Button button;

    private void Awake()
    {
        button = GetComponent<Button>();
        button.onClick.AddListener(() =>
        {
            GameJoltService service = GameJoltService.Instance;
            if (service == null) return;

            switch (action)
            {
                case ButtonAction.SignIn: service.ShowSignIn(); break;
                case ButtonAction.Trophies: service.ShowTrophies(); break;
                case ButtonAction.Leaderboards: service.ShowLeaderboards(); break;
                case ButtonAction.SignOut: service.SignOut(); break;
                case ButtonAction.SubmitScores: service.SubmitCurrentRun(); break;
            }
        });
    }

    private void Update()
    {
        if (action != ButtonAction.SubmitScores) return;
        GameJoltService service = GameJoltService.Instance;
        button.interactable = service != null && service.CanSubmitNow;
    }
}
