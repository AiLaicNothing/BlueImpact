using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Video;

public class TutorialPopUp : MonoBehaviour
{
    [Serializable]
    public class CharacterTutorial
    {
        public Log_Data log;
        public List<PopUpPage> pages = new();

        public bool HasPages => pages != null && pages.Count > 0;
    }

    [Header("Save System")]
    [SerializeField] private WorldEvent_Data eventData;

    [Header("Shared"), Tooltip("Page for both need to empty")]
    [SerializeField] private Log_Data logData;
    [SerializeField] private List<PopUpPage> pages = new();

    [Header("Lune")]
    [SerializeField] private CharacterTutorial lune = new();

    [Header("Solis")]
    [SerializeField] private CharacterTutorial solis = new();

    private bool hasActivated;
    private UIPopUp ui;

    private void Awake()
    {
        ui = FindAnyObjectByType<UIPopUp>();
    }

    private void Start()
    {
        RestoreEventState();
    }

    private void RestoreEventState()
    {
        if (Event_Manager.Instance == null || eventData == null)
        {
            Debug.LogWarning("[TutorialPopUp] Missing Event_Manager or WorldEvent_Data.", this);

            return;
        }

        hasActivated = Event_Manager.Instance.IsCompleted(eventData);
    }

    private void SaveEventState()
    {
        if (Event_Manager.Instance == null || eventData == null) return;

        Event_Manager.Instance.SaveState(eventData, true);
    }

    // =========================
    // CHARACTER CONTENT
    // =========================

    // Contenido del personaje que se esta usando (Lune / Solis), o null si no se reconoce
    private CharacterTutorial GetCharacterTutorial()
    {
        CharacterInfo info = CinematicUtils.GetCurrentCharacter();

        string characterName = info != null && info.data != null ? info.data.characterName : null;

        if (string.IsNullOrEmpty(characterName)) return null;

        if (string.Equals(characterName, "Lune", StringComparison.OrdinalIgnoreCase)) return lune;
        if (string.Equals(characterName, "Solis", StringComparison.OrdinalIgnoreCase)) return solis;

        return null;
    }

    private List<PopUpPage> GetPages(CharacterTutorial character)
    {
        if (character != null && character.HasPages) return character.pages;

        return pages;
    }

    private Log_Data GetLog(CharacterTutorial character)
    {
        if (character != null && character.log != null) return character.log;

        return logData;
    }

    // =========================
    // TRIGGER
    // =========================

    private void OnTriggerEnter(Collider other)
    {
        if (hasActivated) return;

        if (!other.CompareTag("Player")) return;

        CharacterTutorial character = GetCharacterTutorial();
        List<PopUpPage> pagesToShow = GetPages(character);

        if (pagesToShow == null || pagesToShow.Count == 0)
        {
            Debug.LogWarning("[TutorialPopUp] No pages for the current character and no shared pages.", this);

            return;
        }

        if (ui == null) ui = FindAnyObjectByType<UIPopUp>();

        if (ui == null)
        {
            Debug.LogWarning("[TutorialPopUp] UIPopUp not found.", this);

            return;
        }

        ui.ShowPopUp(pagesToShow);

        hasActivated = true;

        Log_Data logToAdd = GetLog(character);

        if (Log_Manager.Instance != null && logToAdd != null)
        {
            Log_Manager.Instance.AddLogToDiscovered(logToAdd);
        }

        SaveEventState();
    }
}