using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

public class LanguageSelector : MonoBehaviour
{
    [SerializeField] private SettingSelector selector;
    [SerializeField] private TMP_Dropdown dropdown;
    [SerializeField] private string labelKey = "configuracion_idioma";
    [SerializeField] private string labelFallback = "Idioma";

    private List<Locale> locales = new List<Locale>();
    private bool ready;

    private void Awake()
    {
        if (selector == null) selector = GetComponentInChildren<SettingSelector>(true);
        if (dropdown == null && selector == null) dropdown = GetComponentInChildren<TMP_Dropdown>(true);
    }

    private IEnumerator Start()
    {
        yield return LocalizationSettings.InitializationOperation;

        try
        {
            locales = LocalizationSettings.AvailableLocales.Locales;
            ready = true;
            Rebuild();
            LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[LanguageSelector] No se pudieron leer los idiomas: {e.Message}");
        }
    }

    private void OnDestroy()
    {
        if (ready) LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
    }

    private void OnLocaleChanged(Locale locale) => Rebuild();

    private void Rebuild()
    {
        List<string> names = locales.ConvertAll(DisplayName);
        int current = Mathf.Max(0, locales.IndexOf(LocalizationSettings.SelectedLocale));

        if (selector != null)
        {
            selector.Initialize(Loc.Get(labelKey, labelFallback), names, current, Select);
        }
        else if (dropdown != null)
        {
            dropdown.onValueChanged.RemoveListener(Select);
            dropdown.ClearOptions();
            dropdown.AddOptions(names);
            dropdown.SetValueWithoutNotify(current);
            dropdown.onValueChanged.AddListener(Select);
        }
    }

    private void Select(int index)
    {
        if (index < 0 || index >= locales.Count) return;
        if (LocalizationSettings.SelectedLocale == locales[index]) return;
        LocalizationSettings.SelectedLocale = locales[index];
    }

    private static string DisplayName(Locale locale)
    {
        try
        {
            CultureInfo culture = locale.Identifier.CultureInfo;
            if (culture == null) return locale.LocaleName;
            string native = culture.NativeName;
            int paren = native.IndexOf('(');
            if (paren > 0) native = native.Substring(0, paren).Trim();
            return culture.TextInfo.ToTitleCase(native);
        }
        catch (Exception)
        {
            return locale.LocaleName;
        }
    }
}
