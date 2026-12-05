using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Video;

public class TutorialPopUp : MonoBehaviour
{
    [Header("Save System")]
    [SerializeField] private WorldEvent_Data eventData;

    [Header("Shared (se usa si el personaje no tiene contenido propio)")]
    [SerializeField] private Log_Data logData;
    [SerializeField] private List<PopUpPage> pages = new();

    [Header("Lune")]
    [SerializeField] private CharacterPopUpContent lune = new();

    [Header("Solis")]
    [SerializeField] private CharacterPopUpContent solis = new();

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
    // TRIGGER
    // =========================

    private void OnTriggerEnter(Collider other)
    {
        if (hasActivated) return;

        if (!other.CompareTag("Player")) return;

        CharacterPopUpContent character = CharacterPopUpContent.ForCurrentCharacter(lune, solis);
        List<PopUpPage> pagesToShow = CharacterPopUpContent.ResolvePages(character, pages);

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

        Log_Data logToAdd = CharacterPopUpContent.ResolveLog(character, logData);

        if (Log_Manager.Instance != null && logToAdd != null)
        {
            Log_Manager.Instance.AddLogToDiscovered(logToAdd);
        }

        SaveEventState();
    }
}
