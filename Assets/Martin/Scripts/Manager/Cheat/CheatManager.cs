using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class CheatManager : MonoBehaviour
{
    public static CheatManager Instance { get; private set; }

    [System.Serializable]
    public class CheatDestination
    {
        [Header("Destination")]
        public string destinationName;
        public CheckpointData checkpointData;

        [Header("Input Combination")]
        public Key key = Key.Digit1;
        public bool requireCtrl = true;
        public bool requireShift = true;
        public bool requireAlt = false;
    }

    [System.Serializable]
    public class CheatKeyBinding
    {
        public Key key = Key.None;
        public bool requireCtrl = true;
        public bool requireShift = true;
        public bool requireAlt = false;

        public CheatKeyBinding() { }

        public CheatKeyBinding(Key key)
        {
            this.key = key;
        }
    }

    [Header("Settings")]
    [SerializeField] private bool enableCheats = true;

    [Header("Cheat Destinations")]
    [SerializeField] private List<CheatDestination> destinations = new();

    [Header("Give Stat Points")]
    [SerializeField] private CheatKeyBinding giveStatPointsKey = new(Key.P);
    [Min(1)][SerializeField] private int statPointsAmount = 5;

    [Header("Unlock All Skills")]
    [SerializeField] private CheatKeyBinding unlockAllSkillsKey = new(Key.K);
    [Tooltip("Skills to unlock for each character. Character Name must match CharacterData.characterName (same as SkillPickup).")]
    [SerializeField] private SkillEntry[] skillsByCharacter;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void Update()
    {
        if (!enableCheats || Keyboard.current == null)
            return;

        Keyboard keyboard = Keyboard.current;

        if (IsCombinationPressed(keyboard, giveStatPointsKey))
        {
            GiveStatPoints();
            return;
        }

        if (IsCombinationPressed(keyboard, unlockAllSkillsKey))
        {
            UnlockAllSkills();
            return;
        }

        foreach (CheatDestination destination in destinations)
        {
            if (destination == null || destination.checkpointData == null)
                continue;

            if (IsCombinationPressed(keyboard, destination))
            {
                TeleportToDestination(destination);
                break;
            }
        }
    }

    private static bool IsCombinationPressed(Keyboard keyboard, CheatDestination destination)
    {
        return IsCombinationPressed(keyboard, destination.key,
            destination.requireCtrl, destination.requireShift, destination.requireAlt);
    }

    private static bool IsCombinationPressed(Keyboard keyboard, CheatKeyBinding binding)
    {
        return binding != null && IsCombinationPressed(keyboard, binding.key,
            binding.requireCtrl, binding.requireShift, binding.requireAlt);
    }

    private static bool IsCombinationPressed(Keyboard keyboard, Key key,
        bool requireCtrl, bool requireShift, bool requireAlt)
    {
        if (key == Key.None)
            return false;

        var keyControl = keyboard[key];
        if (keyControl == null || !keyControl.wasPressedThisFrame)
            return false;

        bool ctrl = keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed;
        bool shift = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
        bool alt = keyboard.leftAltKey.isPressed || keyboard.rightAltKey.isPressed;

        // The modifier combination must match exactly.
        return ctrl == requireCtrl &&
               shift == requireShift &&
               alt == requireAlt;
    }

    // Also callable from a debug UI Button or the Inspector through a UnityEvent.
    public void TeleportToDestination(int index)
    {
        if (!enableCheats)
            return;

        if (index < 0 || index >= destinations.Count)
        {
            Debug.LogWarning("[Cheat] Invalid destination index.");
            return;
        }

        TeleportToDestination(destinations[index]);
    }

    private void TeleportToDestination(CheatDestination destination)
    {
        if (!enableCheats || destination == null)
            return;

        if (destination.checkpointData == null)
        {
            Debug.LogError("[Cheat] CheckpointData is missing.");
            return;
        }

        if (Teleport_Manager.Instance == null)
        {
            Debug.LogError("[Cheat] Teleport_Manager is missing.");
            return;
        }

        if (Teleport_Manager.Instance.IsTeleporting)
            return;

        Debug.Log($"[Cheat] Teleporting to '{destination.destinationName}'.");

        // CheckpointData overload: no DiscoveredCheckpoint constructor change required.
        // isCheat=true means the active respawn checkpoint is NOT saved/changed.
        Teleport_Manager.Instance.Teleport(destination.checkpointData, isCheat: true);
    }

    // ==================== STAT POINTS ====================

    // Also callable from a debug UI Button / UnityEvent.
    public void GiveStatPoints()
    {
        GiveStatPoints(statPointsAmount);
    }

    public void GiveStatPoints(int amount)
    {
        if (!enableCheats)
            return;

        if (CharacterStatsManager.Instance == null)
        {
            Debug.LogError("[Cheat] CharacterStatsManager is missing.");
            return;
        }

        CharacterStatsManager.Instance.AddStatPoints(amount);
        Debug.Log($"[Cheat] Gave {amount} stat points. Available: {CharacterStatsManager.Instance.AvailablePoints}");
    }

    // ==================== SKILLS ====================

    // Also callable from a debug UI Button / UnityEvent.
    public void UnlockAllSkills()
    {
        if (!enableCheats)
            return;

        PlayerControl player = PlayerSpawn_Manager.Instance != null
            ? PlayerSpawn_Manager.Instance.CurrentPlayerControl
            : null;

        if (player == null)
        {
            Debug.LogError("[Cheat] No player spawned.");
            return;
        }

        if (player.CurrentCharacterInfo == null || player.CurrentCharacterInfo.data == null)
        {
            Debug.LogError("[Cheat] Player has no CharacterInfo/CharacterData.");
            return;
        }

        string characterName = player.CurrentCharacterInfo.data.characterName;
        int unlocked = 0;

        if (skillsByCharacter != null)
        {
            foreach (SkillEntry entry in skillsByCharacter)
            {
                if (entry == null || entry.skill == null || entry.characterName != characterName)
                    continue;

                if (player.GetUnlockedSkills().Contains(entry.skill))
                    continue;

                player.UnlockSkill(entry.skill);
                unlocked++;
            }
        }

        if (unlocked == 0)
            Debug.LogWarning($"[Cheat] No new skills unlocked for '{characterName}'. Check 'Skills By Character' on the CheatManager.");
        else
            Debug.Log($"[Cheat] Unlocked {unlocked} skills for '{characterName}'.");
    }
}