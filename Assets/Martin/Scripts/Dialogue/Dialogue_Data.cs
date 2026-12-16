using System;
using System.Collections.Generic;
using UnityEngine;


[CreateAssetMenu(fileName = "Dialogue", menuName = "World/Dialogue")]
public class Dialogue_Data : ScriptableObject
{
    public DialogueContent content = new();
}

[Serializable]
public class DialogueContent
{
    [Header("Panel")]
    [Tooltip("Background of the dialogue panel. Empty = keep the sprite already set on the UI.")]
    public Sprite background;

    [Header("Behaviour")]
    [Tooltip("When the dialogue ends, release the last camera a line played.")]
    public bool releaseCameraOnEnd = true;

    [Tooltip("Lets the Skip action end the whole dialogue.")]
    public bool allowSkip = true;

    [Header("Lines")]
    public List<DialogueLine> lines = new();

    public bool IsEmpty => lines == null || lines.Count == 0;
}

public enum PortraitSide
{
    Left,
    Right,
    None
}

public enum DialogueCameraAction
{
    [Tooltip("Keep whatever camera is active.")]
    None,
    [Tooltip("Play this line's camera. It stays until another line plays/releases a camera or the dialogue ends.")]
    Play,
    [Tooltip("Release the current dialogue camera (back to gameplay camera).")]
    Release
}

public enum DialogueCameraTarget
{
    [Tooltip("Use Follow/LookAt exactly as set in the request.")]
    AsConfigured,
    [Tooltip("Follow and look at the player's root (the player is spawned at runtime).")]
    Player,
    [Tooltip("Follow and look at the player's head.")]
    PlayerHead
}

[Serializable]
public class DialogueLine
{
    [Header("Speaker")]
    [Tooltip("The current playable character speaks (Lune / Solis, read from Player_Manager). " +
             "Portraits come from the Dialogue Character assigned in its CharacterInfo.")]
    public bool isPlayer;

    [Tooltip("NPC speaker. Ignored when Is Player is on.")]
    public DialogueCharacter speaker;

    [Tooltip("Shared reaction for this line. Used when the current character has no expression of its own below. " +
             "Falls back to the character's default portrait if the sprite is missing.")]
    public DialogueExpression expression = DialogueExpression.Default;

    [Tooltip("Use a different expression when playing as Lune.")]
    public bool overrideLuneExpression;
    [Tooltip("Expression when playing as Lune (only if the override above is on).")]
    public DialogueExpression luneExpression = DialogueExpression.Default;

    [Tooltip("Use a different expression when playing as Solis.")]
    public bool overrideSolisExpression;
    [Tooltip("Expression when playing as Solis (only if the override above is on).")]
    public DialogueExpression solisExpression = DialogueExpression.Default;

    [Header("Manual (optional)")]
    [Tooltip("Name for a quick NPC without a Dialogue Character asset. Overrides the speaker's name.")]
    public string speakerName;
    [Tooltip("Sprite for a quick NPC without a Dialogue Character asset. Overrides the speaker's portrait. " +
             "Ignored when Is Player is on.")]
    public Sprite portrait;

    public PortraitSide portraitSide = PortraitSide.Left;
    [Tooltip("Mirror the portrait horizontally.")]
    public bool flipPortrait;

    [Header("Text")]
    [TextArea(3, 6)]
    [Tooltip("Shared text. Used when the current character has no text of its own below.")]
    public string text;

    [Tooltip("What is said when playing as Lune. Empty = use the shared Text.")]
    [TextArea(3, 6)]
    public string luneText;

    [Tooltip("What is said when playing as Solis. Empty = use the shared Text.")]
    [TextArea(3, 6)]
    public string solisText;

    [Tooltip("0 = use the DialogueSystem default speed.")]
    [Min(0f)] public float charactersPerSecond;

    [Tooltip("0 = wait for the player to press Advance. Otherwise advance automatically after N seconds.")]
    [Min(0f)] public float autoAdvanceAfter;

    [Header("Panel")]
    [Tooltip("Empty = use the dialogue background.")]
    public Sprite backgroundOverride;

    [Header("Audio")]
    [Tooltip("Shared voice. Used when the current character has no voice of its own below.")]
    public AudioClip voice;

    [Tooltip("Voice when playing as Lune. Empty = use the shared Voice.")]
    public AudioClip luneVoice;

    [Tooltip("Voice when playing as Solis. Empty = use the shared Voice.")]
    public AudioClip solisVoice;

    [Tooltip("Go to the next line by itself when the voice line finishes (the player can still press to advance earlier).")]
    public bool advanceWhenVoiceEnds;

    [Header("Camera")]
    public DialogueCameraAction cameraAction = DialogueCameraAction.None;
    public DialogueCameraTarget cameraTarget = DialogueCameraTarget.AsConfigured;
    public CameraRequest camera;

    [Header("Hook")]
    [Tooltip("Optional. Raised through DialogueSystem.OnLineEvent when this line starts.")]
    public string lineEvent;

    // =========================
    // TEXT / VOICE RESOLUTION
    // =========================

    public string GetText()
    {
        string characterName = CinematicUtils.GetCurrentCharacterName();

        if (CinematicUtils.IsCharacter(characterName, "Lune") && !string.IsNullOrWhiteSpace(luneText)) return luneText;
        if (CinematicUtils.IsCharacter(characterName, "Solis") && !string.IsNullOrWhiteSpace(solisText)) return solisText;

        return text ?? string.Empty;
    }

    // Per-character expression if its override is on, otherwise the shared one.
    public DialogueExpression GetExpression()
    {
        string characterName = CinematicUtils.GetCurrentCharacterName();

        if (CinematicUtils.IsCharacter(characterName, "Lune") && overrideLuneExpression) return luneExpression;
        if (CinematicUtils.IsCharacter(characterName, "Solis") && overrideSolisExpression) return solisExpression;

        return expression;
    }

    public AudioClip GetVoice()
    {
        string characterName = CinematicUtils.GetCurrentCharacterName();

        if (CinematicUtils.IsCharacter(characterName, "Lune") && luneVoice != null) return luneVoice;
        if (CinematicUtils.IsCharacter(characterName, "Solis") && solisVoice != null) return solisVoice;

        return voice;
    }

    // =========================
    // SPEAKER RESOLUTION
    // =========================

    public string GetSpeakerName()
    {
        if (isPlayer)
        {
            CharacterInfo info = CinematicUtils.GetCurrentCharacter();
            if (info == null) return speakerName;

            if (info.dialogueCharacter != null && !string.IsNullOrWhiteSpace(info.dialogueCharacter.displayName))
                return info.dialogueCharacter.displayName;

            if (info.data != null && !string.IsNullOrWhiteSpace(info.data.characterName))
                return info.data.characterName;

            return info.name;
        }

        if (!string.IsNullOrWhiteSpace(speakerName)) return speakerName;

        return speaker != null ? speaker.displayName : string.Empty;
    }

    public Sprite GetPortrait()
    {
        if (isPlayer)
        {
            CharacterInfo info = CinematicUtils.GetCurrentCharacter();
            if (info == null) return portrait;

            Sprite sprite = info.dialogueCharacter != null ? info.dialogueCharacter.GetPortrait(GetExpression()) : null;
            if (sprite != null) return sprite;

            if (info.portrait != null) return info.portrait;
            if (info.data != null && info.data.characterImage != null) return info.data.characterImage;

            return portrait;
        }

        if (portrait != null) return portrait;

        return speaker != null ? speaker.GetPortrait(GetExpression()) : null;
    }
}
