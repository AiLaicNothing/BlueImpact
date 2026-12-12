using System;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.ResourceManagement.AsyncOperations;

[DisallowMultipleComponent]
[RequireComponent(typeof(TMP_Text))]
public class LocalizedText : MonoBehaviour
{
    [SerializeField] private string table = Loc.Table;
    [SerializeField] private string key;

    private TMP_Text text;
    private DynamicInputText dynamicText;
    private string fallback;

    public string Key => key;

    public void Setup(string tableName, string entryKey)
    {
        table = tableName;
        key = entryKey;
    }

    private bool codeDriven;

    private void Awake()
    {
        codeDriven = GetComponentInParent<KeybindButton>(true) != null
                     || GetComponentInParent<SettingSlider>(true) != null;
        if (codeDriven) { enabled = false; return; }

        text = GetComponent<TMP_Text>();
        dynamicText = GetComponent<DynamicInputText>();
        fallback = text != null ? text.text : string.Empty;
    }

    private void OnEnable()
    {
        if (codeDriven) return;
        LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
        Refresh();
    }

    private void OnDisable()
    {
        LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
    }

    private void OnLocaleChanged(Locale locale) => Refresh();

    public void Refresh()
    {
        if (codeDriven || string.IsNullOrEmpty(key)) return;

        try
        {
            AsyncOperationHandle<string> op = LocalizationSettings.StringDatabase.GetLocalizedStringAsync(table, key);
            if (op.IsDone) Apply(op.Status == AsyncOperationStatus.Succeeded ? op.Result : null);
            else op.Completed += handle => Apply(handle.Status == AsyncOperationStatus.Succeeded ? handle.Result : null);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[LocalizedText] {name}: no se pudo traducir '{key}': {e.Message}");
        }
    }

    private void Apply(string value)
    {
        if (this == null) return;

        if (string.IsNullOrEmpty(value)) value = fallback;

        if (dynamicText != null) dynamicText.SetTemplate(value);
        else if (text != null) text.text = value;
    }
}
