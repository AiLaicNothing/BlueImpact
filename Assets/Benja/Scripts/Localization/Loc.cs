using System;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Localization.Settings;

public static class Loc
{
    public const string Table = "UI";

    public static bool IsReady
    {
        get
        {
            try { return LocalizationSettings.InitializationOperation.IsDone; }
            catch (Exception) { return false; }
        }
    }

    public static string Get(string key, string fallback)
    {
        if (string.IsNullOrEmpty(key) || !IsReady) return fallback;

        try
        {
            string value = LocalizationSettings.StringDatabase.GetLocalizedString(Table, key);
            return string.IsNullOrEmpty(value) ? fallback : value;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Loc] No se pudo leer '{key}': {e.Message}");
            return fallback;
        }
    }

    public static string T(string spanish) => string.IsNullOrEmpty(spanish) ? spanish : Get(KeyOf(spanish), spanish);

    public static string KeyOf(string text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;

        string plain = Regex.Replace(text, "<[^>]+>", "").Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(plain.Length);
        foreach (char c in plain)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            sb.Append(char.IsLetterOrDigit(c) ? c : '_');
        }

        string key = Regex.Replace(sb.ToString(), "_+", "_").Trim('_');
        if (key.Length > 40) key = key.Substring(0, 40).TrimEnd('_');
        return key;
    }

    public static string CurrentLanguageCode
    {
        get
        {
            try { return LocalizationSettings.SelectedLocale != null ? LocalizationSettings.SelectedLocale.Identifier.Code : "es"; }
            catch (Exception) { return "es"; }
        }
    }
}
