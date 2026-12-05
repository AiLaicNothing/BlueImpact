using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Video;

[System.Serializable]
public class PopUpPage
{
    public string title;

    [TextArea(5, 20)]
    public string description;

    public Texture texture;
    public VideoClip video;
}

// Pop up content for one character (Lune / Solis).
// Empty pages = use the shared pages. Empty log = use the shared log.
[Serializable]
public class CharacterPopUpContent
{
    public Log_Data log;
    public List<PopUpPage> pages = new();

    public bool HasPages => pages != null && pages.Count > 0;

    // Content of the character being played, or null if it isn't Lune or Solis.
    public static CharacterPopUpContent ForCurrentCharacter(CharacterPopUpContent lune, CharacterPopUpContent solis)
    {
        string characterName = CinematicUtils.GetCurrentCharacterName();

        if (CinematicUtils.IsCharacter(characterName, "Lune")) return lune;
        if (CinematicUtils.IsCharacter(characterName, "Solis")) return solis;

        return null;
    }

    public static List<PopUpPage> ResolvePages(CharacterPopUpContent character, List<PopUpPage> sharedPages)
    {
        return character != null && character.HasPages ? character.pages : sharedPages;
    }

    public static Log_Data ResolveLog(CharacterPopUpContent character, Log_Data sharedLog)
    {
        return character != null && character.log != null ? character.log : sharedLog;
    }
}
