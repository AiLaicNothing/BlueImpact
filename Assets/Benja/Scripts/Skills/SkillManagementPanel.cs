using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

public class SkillManagementPanel : MonoBehaviour, IGamepadPanel
{
    [Header("Slots")]
    [SerializeField] private Button[] slotButtons = new Button[4];
    [SerializeField] private Image[] slotIcons = new Image[4];

    [Header("Available Skills")]
    [SerializeField] private Transform availableSkillsParent;
    [SerializeField] private GameObject skillButtonPrefab;

    [Header("Info")]
    [SerializeField] private TMP_Text skillNameText;
    [SerializeField] private TMP_Text skillInfoText;

    [Header("Detalle (video + icono)")]
    [SerializeField] private GameObject videoRoot;      // contenedor del video (se oculta si no hay nada que mostrar)
    [SerializeField] private RawImage videoScreen;      // donde se ve el video
    [SerializeField] private VideoPlayer videoPlayer;   // VideoPlayer propio del panel
    [SerializeField] private Image detailIcon;          // icono grande, si la skill no tiene video

    [Header("Buttons")]
    [SerializeField] private Button closeButton;
    [SerializeField] private Button unequipButton;

    public event Action OnSkillEquipped;
    public event Action OnSkillUnequipped;
    public event Action OnClosePressed;

    private P_Skill_UI skillUI;
    private PlayerControl player;
    private Skill selectedSkill;
    private int selectedSlotIndex = -1;
    private readonly List<SkillButton> skillButtons = new List<SkillButton>();
    private SkillButton lastSelectedSkillButton;
    private bool isOpen;
    private RenderTexture previewTexture;

    private void Awake()
    {
        for (int i = 0; i < slotButtons.Length; i++)
        {
            int index = i;
            slotButtons[i].onClick.AddListener(() => SelectSlot(index));
        }

        closeButton.onClick.AddListener(CloseByUser);
        unequipButton.onClick.AddListener(UnequipSelectedSlot);
        if (SaveLoadManager.canLoad)
        {
            if (skillUI != null)
                skillUI.RefreshIcons();
        }
    }

    private void OnDestroy()
    {
        if (previewTexture != null)
        {
            previewTexture.Release();
            Destroy(previewTexture);
        }
    }

    private void OnDisable()
    {
        StopPreview();
        if (isOpen)
        {
            isOpen = false;
            GamepadCursor.Instance?.Release(this);
        }
    }

    private void Update()
    {
        // X desequipa, solo si este panel es el activo
        if (!isOpen || Gamepad.current == null) return;
        if (GamepadCursor.Instance == null || !GamepadCursor.Instance.IsTop(this)) return;

        if (Gamepad.current.xButton.wasPressedThisFrame)
            UnequipSelectedSlot();
    }

    // ---------- OPEN / CLOSE ----------

    public void Open()
    {
        if (isOpen) return;

        player = GameObject.FindGameObjectWithTag("Player")?.GetComponent<PlayerControl>();
        if (player == null)
        {
            Debug.LogError("Player no encontrado");
            return;
        }

        if (skillUI == null)
            skillUI = FindAnyObjectByType<P_Skill_UI>();

        gameObject.SetActive(true);
        isOpen = true;

        selectedSkill = null;
        selectedSlotIndex = -1;

        Time.timeScale = 0f; // <-- agregar
        Refresh();

        GamepadCursor.Instance?.Acquire(this, CloseByUser);
    }

    // Botón cerrar, B o Escape
    private void CloseByUser()
    {
        OnClosePressed?.Invoke();
        Close();
    }

    public void Close()
    {
        if (!isOpen) return;

        isOpen = false;
        selectedSkill = null;
        selectedSlotIndex = -1;
        StopPreview();

        GamepadCursor.Instance?.Release(this);
        gameObject.SetActive(false);

        Checkpoint_Menu.Instance?.ReOpenMenu();
    }

    // ---------- REFRESH ----------

    private void Refresh()
    {
        RefreshSlots();
        RefreshAvailableSkills();
        RefreshInfo();
    }

    private void RefreshSlots()
    {
        for (int i = 0; i < slotIcons.Length; i++)
        {
            var skill = player.GetEquippedSkill(i);

            if (skill != null && skill.skillSprite != null)
            {
                slotIcons[i].sprite = skill.skillSprite;
                slotIcons[i].enabled = true;
            }
            else
            {
                slotIcons[i].sprite = null;
                slotIcons[i].enabled = false;
            }
        }
    }

    private void RefreshAvailableSkills()
    {
        if (player == null) return;

        foreach (Transform child in availableSkillsParent)
            Destroy(child.gameObject);

        skillButtons.Clear();

        foreach (var skill in player.GetUnlockedSkills())
        {
            bool equipped = false;
            for (int i = 0; i < slotIcons.Length; i++)
            {
                if (player.GetEquippedSkill(i) == skill)
                {
                    equipped = true;
                    break;
                }
            }

            if (equipped) continue;

            var buttonObj = Instantiate(skillButtonPrefab, availableSkillsParent);
            var skillButton = buttonObj.GetComponent<SkillButton>();

            if (skillButton != null)
            {
                skillButton.Initialize(skill, this);
                skillButtons.Add(skillButton);
            }
        }
    }

    private void RefreshInfo()
    {
        if (selectedSkill != null)
        {
            ShowDetail(selectedSkill);
            return;
        }

        if (selectedSlotIndex >= 0)
        {
            var skill = player.GetEquippedSkill(selectedSlotIndex);
            if (skill != null)
                ShowDetail(skill);
            else
                ShowEmpty($"Slot {selectedSlotIndex + 1}", "Vacío");
            return;
        }

        ShowEmpty("Skills", "Selecciona una habilidad o slot");
    }

    private void ShowDetail(Skill skill)
    {
        skillNameText.text = skill.skillName;

        string desc = string.IsNullOrWhiteSpace(skill.description) ? "" : skill.description.Trim() + "\n\n";
        skillInfoText.text = desc + BuildSkillDescription(skill);

        PlayPreview(skill);
    }

    private void ShowEmpty(string title, string text)
    {
        skillNameText.text = title;
        skillInfoText.text = text;
        StopPreview();
        if (videoRoot != null) videoRoot.SetActive(false);
    }

    // ---------- VIDEO ----------

    private void PlayPreview(Skill skill)
    {
        bool hasVideo = skill.previewVideo != null && videoPlayer != null && videoScreen != null;
        bool hasIcon = skill.skillSprite != null && detailIcon != null;

        if (videoRoot != null) videoRoot.SetActive(hasVideo || hasIcon);
        if (videoScreen != null) videoScreen.gameObject.SetActive(hasVideo);

        if (detailIcon != null)
        {
            detailIcon.sprite = skill.skillSprite;
            detailIcon.gameObject.SetActive(!hasVideo && hasIcon);
        }

        if (!hasVideo)
        {
            StopPreview();
            return;
        }

        EnsureRenderTexture();

        // Misma skill ya reproduciendose: no reiniciar
        if (videoPlayer.clip == skill.previewVideo && videoPlayer.isPlaying) return;

        videoPlayer.Stop();
        videoPlayer.clip = skill.previewVideo;
        videoPlayer.isLooping = true;
        videoPlayer.Play();
    }

    private void StopPreview()
    {
        if (videoPlayer == null) return;

        videoPlayer.Stop();
        videoPlayer.clip = null;
    }

    private void EnsureRenderTexture()
    {
        if (previewTexture == null)
        {
            previewTexture = new RenderTexture(960, 540, 0);
            previewTexture.Create();
        }

        videoPlayer.playOnAwake = false;
        videoPlayer.renderMode = VideoRenderMode.RenderTexture;
        videoPlayer.targetTexture = previewTexture;
        videoPlayer.audioOutputMode = VideoAudioOutputMode.None;
        videoScreen.texture = previewTexture;
    }

    // Colores del texto de stats (marron/morado sobre el papel)
    private const string LabelColor = "#4B2E83";
    private const string MutedColor = "#7A6650";
    private const string ManaColor = "#2F6FD6";      // azul
    private const string CooldownColor = "#C98A00";  // amarillo (oscuro para leerse sobre el papel)
    private const string DamageColor = "#C0392B";    // rojo

    private string BuildSkillDescription(Skill skill)
    {
        var sb = new System.Text.StringBuilder();

        // Costo y cooldown en una sola linea
        sb.Append($"<color={LabelColor}><b>Costo</b></color> {skill.cost} <color={ResourceColor(skill.statsType)}><b>{ResourceName(skill.statsType)}</b></color>");
        sb.Append($"    <color={CooldownColor}><b>Enfriamiento</b></color> {skill.cooldown:0.#}s\n");

        // Daño actual (o el texto especial de la skill, p. ej. Heal)
        string extra = skill.GetDamageDescription();
        if (!string.IsNullOrEmpty(extra))
        {
            foreach (string raw in extra.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0) continue;

                bool isScaling = line.Contains("Escalado");
                string color = line.StartsWith("<b>Daño") ? DamageColor : LabelColor;
                line = line.Replace("<b>", $"<color={color}><b>").Replace("</b>", "</b></color>").Replace(":</b></color>", "</b></color>");

                if (isScaling)
                    sb.Append($"<size=85%><color={MutedColor}>{line}</color></size>\n");
                else
                    sb.Append(line).Append('\n');
            }
        }

        return sb.ToString().TrimEnd('\n');
    }

    private static string ResourceName(StatsType type)
    {
        switch (type)
        {
            case StatsType.Mana: return "Maná";
            case StatsType.Stamina: return "Resistencia";
            case StatsType.Health: return "Vida";
            default: return "";
        }
    }

    private static string ResourceColor(StatsType type)
    {
        switch (type)
        {
            case StatsType.Mana: return ManaColor;
            case StatsType.Stamina: return "#2E8B57";  // verde
            case StatsType.Health: return DamageColor;
            default: return LabelColor;
        }
    }

    // ---------- SELECTION / EQUIP ----------

    // Llamado por SkillButton al hacer click
    public void SelectSkill(Skill skill, SkillButton skillButton = null)
    {
        if (lastSelectedSkillButton != null)
            lastSelectedSkillButton.DeselectVisually();

        if (skillButton != null)
            skillButton.SelectVisually();

        lastSelectedSkillButton = skillButton;
        selectedSkill = skill;

        if (selectedSlotIndex >= 0)
        {
            EquipSelectedSkill();
            return;
        }

        RefreshInfo();
    }

    private void SelectSlot(int slot)
    {
        if (selectedSkill != null)
        {
            selectedSlotIndex = slot;
            EquipSelectedSkill();
            return;
        }

        if (selectedSlotIndex == slot)
        {
            selectedSlotIndex = -1;
            Refresh();
            return;
        }

        selectedSlotIndex = slot;
        RefreshInfo();
    }

    private void UnequipSelectedSlot()
    {
        if (selectedSlotIndex < 0) return;

        player.UnequipSkill(selectedSlotIndex);
        selectedSlotIndex = -1;
        Refresh();

        if (skillUI != null)
            skillUI.RefreshIcons();

        OnSkillUnequipped?.Invoke();
    }

    private void EquipSelectedSkill()
    {
        if (selectedSkill == null || selectedSlotIndex < 0) return;

        player.EquipSkill(selectedSlotIndex, selectedSkill);
        selectedSkill = null;
        selectedSlotIndex = -1;
        Refresh();

        if (skillUI != null)
            skillUI.RefreshIcons();

        OnSkillEquipped?.Invoke();
    }

    // ---------- IGamepadPanel ----------

    public void SetInputEnabled(bool enabled) { }

    public void SetInteractable(bool interactable)
    {
        foreach (var btn in slotButtons)
            btn.interactable = interactable;

        closeButton.interactable = interactable;
        unequipButton.interactable = interactable && selectedSlotIndex >= 0;

        foreach (var btn in skillButtons)
            btn.SetButtonInteractable(interactable);
    }

    public string GetPanelName() => "SkillManagementPanel";
}