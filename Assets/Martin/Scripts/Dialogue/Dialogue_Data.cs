using System;
using System.Collections.Generic;
using UnityEngine;

// =========================
// DIALOGUE DATA
// =========================
// A dialogue can live in two places:
//  - A Dialogue_Data asset (Create > World/Dialogue). Reusable, but it can't reference
//    scene objects, so cameras must use the CameraRequest "Camera ID".
//  - An inline DialogueContent on a scene component (e.g. CinematicEvent). There you can
//    drag the CinemachineCamera directly.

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

    [Tooltip("Reaction for this line. Falls back to the character's default portrait if missing.")]
    public DialogueExpression expression = DialogueExpression.Default;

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
    public string text;

    [Tooltip("0 = use the DialogueSystem default speed.")]
    [Min(0f)] public float charactersPerSecond;

    [Tooltip("0 = wait for the player to press Advance. Otherwise advance automatically after N seconds.")]
    [Min(0f)] public float autoAdvanceAfter;

    [Header("Panel")]
    [Tooltip("Empty = use the dialogue background.")]
    public Sprite backgroundOverride;

    [Header("Audio")]
    public AudioClip voice;

    [Header("Camera")]
    public DialogueCameraAction cameraAction = DialogueCameraAction.None;
    public DialogueCameraTarget cameraTarget = DialogueCameraTarget.AsConfigured;
    public CameraRequest camera;

    [Header("Hook")]
    [Tooltip("Optional. Raised through DialogueSystem.OnLineEvent when this line starts.")]
    public string lineEvent;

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

            // 1) Expression (or default) from the character's Dialogue Character
            Sprite sprite = info.dialogueCharacter != null ? info.dialogueCharacter.GetPortrait(expression) : null;
            if (sprite != null) return sprite;

            // 2) The character's representative sprite
            if (info.portrait != null) return info.portrait;
            if (info.data != null && info.data.characterImage != null) return info.data.characterImage;

            return portrait;
        }

        // NPC: manual sprite > speaker expression > speaker default
        if (portrait != null) return portrait;

        return speaker != null ? speaker.GetPortrait(expression) : null;
    }
}
