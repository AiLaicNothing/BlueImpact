using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class StatRow : MonoBehaviour
{
    [System.Serializable]
    public struct StatIcon
    {
        public StatsType type;
        public Sprite icon;
        [Tooltip("Color del icono. Con Alpha en 0 no se tiñe.")]
        public Color color;
    }

    [Header("Image")]
    [SerializeField] private Image statIcon;
    [Tooltip("Icono para cada tipo de stat. Se llena una vez en el prefab StatRow_UI.")]
    [SerializeField] private StatIcon[] statIcons =
    {
        new StatIcon { type = StatsType.Health,          color = new Color32(0xC0, 0x39, 0x2B, 0xFF) }, // rojo
        new StatIcon { type = StatsType.Stamina,         color = new Color32(0x3F, 0xA3, 0x4D, 0xFF) }, // verde
        new StatIcon { type = StatsType.Mana,            color = new Color32(0x2F, 0x6F, 0xD6, 0xFF) }, // azul
        new StatIcon { type = StatsType.Physical_Damage, color = new Color32(0xD9, 0x82, 0x2B, 0xFF) }, // naranja
        new StatIcon { type = StatsType.Magical_Damage,  color = new Color32(0x8E, 0x44, 0xAD, 0xFF) }, // morado
    };

    [Header("Text References")]
    [SerializeField] private TextMeshProUGUI statsText;
    [SerializeField] private TextMeshProUGUI currentValueText;
    [SerializeField] private TextMeshProUGUI changeValueText;
    [SerializeField] private TextMeshProUGUI finalValueText;

    [Header("Buttons")]
    [SerializeField] private Button increaseButton;
    [SerializeField] private Button decreaseButton;

    private StatsType _statType;
    private EventSystem _eventSystem;

    private bool wasIncreaseButtonInteractable = true;

    public void Initialize(StatsType statType)
    {
        _statType = statType;
        _eventSystem = EventSystem.current;

        statsText.text = statType.ToDisplayName();
        ApplyIcon(statType);

        CharacterStatsManager.Instance.OnStatsChanged += Refresh;

        increaseButton.onClick.RemoveAllListeners();
        increaseButton.onClick.AddListener(() => OnIncrease());

        decreaseButton.onClick.RemoveAllListeners();
        decreaseButton.onClick.AddListener(() => OnDecrease());

        Refresh();
    }

    private void OnDestroy()
    {
        if (CharacterStatsManager.Instance != null)
            CharacterStatsManager.Instance.OnStatsChanged -= Refresh;
    }

    // Pone el icono y el color del tipo de stat.
    // Sin sprite deja el del prefab; con Alpha 0 no cambia el color.
    private void ApplyIcon(StatsType statType)
    {
        if (statIcon == null || statIcons == null) return;

        foreach (StatIcon entry in statIcons)
        {
            if (entry.type != statType) continue;

            if (entry.icon != null)
            {
                statIcon.sprite = entry.icon;
                statIcon.preserveAspect = true;
            }

            if (entry.color.a > 0f) statIcon.color = entry.color;
            return;
        }
    }

    public void Refresh()
    {
        var statsManager = CharacterStatsManager.Instance;

        if (statsManager == null) return;

        int currentValue = statsManager.GetCurrentStat(_statType);

        int pendingValue = statsManager.GetPendingPoints(_statType);
        int allocatedValue = statsManager.GetAllocatedPoints(_statType);
        int changeValue = pendingValue;

        int resultValue = statsManager.GetDisplayedStat(_statType);

        currentValueText.text = currentValue.ToString();

        changeValueText.text = changeValue > 0? $"+{changeValue}" : changeValue.ToString();
        finalValueText.text = resultValue.ToString();

        bool canIncrease = statsManager.AvailablePoints > 0;
        bool wasInteractable = increaseButton.interactable;

        increaseButton.interactable = canIncrease;
        decreaseButton.interactable = pendingValue > 0;

        //This is call when the button can be interacted but it cant increase more
        if (wasInteractable && !canIncrease && _eventSystem != null) CheckIfSelectedAndSwitchFocus();
    }

    private void CheckIfSelectedAndSwitchFocus()
    {
        GameObject selectedObj = _eventSystem.currentSelectedGameObject;

        //If button is selected
        if (selectedObj == increaseButton.gameObject)
        {
            //Chabge to deacrease button, else disable both of them
            if (decreaseButton.interactable)
            {
                _eventSystem.SetSelectedGameObject(null);
                _eventSystem.SetSelectedGameObject(decreaseButton.gameObject);
            }
            else
            {
                _eventSystem.SetSelectedGameObject(null);
            }
        }
    }

    private void OnIncrease()
    {
        CharacterStatsManager.Instance.AddPoint(_statType);
    }

    private void OnDecrease()
    {
        CharacterStatsManager.Instance.RemovePoint(_statType);
    }

    #region Gamepad
    public StatsType GetStatDefinition() => _statType;
    public Button GetDecreaseButton() => decreaseButton;
    public Button GetIncreaseButton() => increaseButton;

    #endregion
}