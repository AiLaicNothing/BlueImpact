using UnityEngine;
using UnityEngine.UI;

public class P_Stats_UI : MonoBehaviour
{
    [SerializeField] private Slider hpSlider;
    [SerializeField] private Slider staminaSlider;
    [SerializeField] private Slider manaSlider;

    private PlayerControl player;
    private CharacterStats stats;
    private bool hasFoundPlayer;

    private void Update()
    {
        UpdateSliders();
    }
    private void OnEnable()
    {
        PlayerSpawn_Manager.OnPlayerSpawned += SetPlayer;
    }

    private void OnDisable()
    {
        PlayerSpawn_Manager.OnPlayerSpawned -= SetPlayer;
    }

    private void SetPlayer(PlayerControl playerControl)
    {
        player = playerControl;
        stats = playerControl.GetComponent<CharacterStats>();
    }


    private void UpdateSliders()
    {
        if (player == null || stats == null) return;

        UpdateHp();
        UpdateStamina();
        UpdateMana();
    }

    private void UpdateHp()
    {
        if (hpSlider == null || stats.MaxHp <= 0) return;

        hpSlider.value = (float)stats.CurrentHp / stats.MaxHp;
    }

    private void UpdateStamina()
    {
        if (staminaSlider == null || stats.MaxStamina <= 0) return;

        staminaSlider.value = (float)stats.CurrentStamina / stats.MaxStamina;
    }

    private void UpdateMana()
    {
        if (manaSlider == null || stats.MaxMp <= 0) return;

        manaSlider.value = (float)stats.CurrentMp / stats.MaxMp;
    }

    public void ShowUI()
    {
        gameObject.SetActive(true);
    }

    public void HideUI()
    {
        gameObject.SetActive(false);
    }
}
