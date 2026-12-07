#if UNITY_EDITOR
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Convierte el Dropdown seleccionado en un selector con flechas ( ◀ valor ▶ ).
/// Menú: BlueImpact/UI/Convertir Dropdown en Selector con flechas
/// Usa la misma fuente, color e imagen de fondo del Dropdown. El Dropdown queda desactivado.
/// Si encuentra un MenuSettingsUI en los padres, asigna el selector solo.
/// </summary>
public static class SettingSelectorBuilder
{
    private const string MenuPath = "BlueImpact/UI/Convertir Dropdown en Selector con flechas";

    [MenuItem(MenuPath)]
    private static void Build()
    {
        GameObject selected = Selection.activeGameObject;
        TMP_Dropdown dropdown = selected != null ? selected.GetComponent<TMP_Dropdown>() : null;
        if (dropdown == null)
        {
            EditorUtility.DisplayDialog("Selector", "Selecciona en la jerarquía el objeto que tiene el TMP_Dropdown.", "OK");
            return;
        }

        RectTransform dropRect = dropdown.GetComponent<RectTransform>();
        TextMeshProUGUI caption = dropdown.captionText as TextMeshProUGUI;
        Image dropImage = dropdown.GetComponent<Image>();

        // ---------- Raíz (misma posición y tamaño que el Dropdown) ----------
        var root = new GameObject("ResolutionSelector", typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(root, "Crear selector");
        root.layer = dropdown.gameObject.layer;

        var rootRect = root.GetComponent<RectTransform>();
        rootRect.SetParent(dropRect.parent, false);
        rootRect.SetSiblingIndex(dropRect.GetSiblingIndex() + 1);
        rootRect.anchorMin = dropRect.anchorMin;
        rootRect.anchorMax = dropRect.anchorMax;
        rootRect.pivot = dropRect.pivot;
        rootRect.anchoredPosition = dropRect.anchoredPosition;
        rootRect.sizeDelta = new Vector2(Mathf.Max(dropRect.sizeDelta.x, 260f), dropRect.sizeDelta.y);

        var bg = root.AddComponent<Image>();
        if (dropImage != null)
        {
            bg.sprite = dropImage.sprite;
            bg.type = dropImage.type;
            bg.color = dropImage.color;
        }

        float h = Mathf.Max(rootRect.sizeDelta.y, 30f);

        // ---------- Flechas y valor ----------
        Button prev = CreateArrow(root.transform, "Prev", "<", caption, h, true);
        Button next = CreateArrow(root.transform, "Next", ">", caption, h, false);

        var valueGO = new GameObject("Value", typeof(RectTransform));
        valueGO.layer = root.layer;
        var valueRect = valueGO.GetComponent<RectTransform>();
        valueRect.SetParent(root.transform, false);
        valueRect.anchorMin = new Vector2(0f, 0f);
        valueRect.anchorMax = new Vector2(1f, 1f);
        valueRect.offsetMin = new Vector2(h, 0f);
        valueRect.offsetMax = new Vector2(-h, 0f);

        var valueText = valueGO.AddComponent<TextMeshProUGUI>();
        CopyTextStyle(caption, valueText);
        valueText.alignment = TextAlignmentOptions.Center;
        valueText.text = "1920x1080";
        valueText.raycastTarget = false;

        // ---------- Componente ----------
        var selector = root.AddComponent<SettingSelector>();
        selector.targetGraphic = bg;

        var so = new SerializedObject(selector);
        so.FindProperty("valueText").objectReferenceValue = valueText;
        so.FindProperty("previousButton").objectReferenceValue = prev;
        so.FindProperty("nextButton").objectReferenceValue = next;
        so.ApplyModifiedPropertiesWithoutUndo();

        // Asignar en MenuSettingsUI si está en los padres.
        var menu = dropdown.GetComponentInParent<MenuSettingsUI>(true);
        if (menu != null)
        {
            var menuSO = new SerializedObject(menu);
            var prop = menuSO.FindProperty("resolutionSelector");
            if (prop != null)
            {
                prop.objectReferenceValue = selector;
                menuSO.ApplyModifiedProperties();
            }
        }

        Undo.RecordObject(dropdown.gameObject, "Ocultar dropdown");
        dropdown.gameObject.SetActive(false);

        Selection.activeGameObject = root;
        Debug.Log("[SettingSelectorBuilder] Selector creado" + (menu != null ? " y asignado en MenuSettingsUI." : ". Asígnalo en MenuSettingsUI → Resolution Selector."), root);
    }

    [MenuItem(MenuPath, true)]
    private static bool Validate() =>
        Selection.activeGameObject != null && Selection.activeGameObject.GetComponent<TMP_Dropdown>() != null;

    private static Button CreateArrow(Transform parent, string name, string symbol, TextMeshProUGUI style, float size, bool left)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        var rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(left ? 0f : 1f, 0f);
        rect.anchorMax = new Vector2(left ? 0f : 1f, 1f);
        rect.pivot = new Vector2(left ? 0f : 1f, 0.5f);
        rect.sizeDelta = new Vector2(size, 0f);
        rect.anchoredPosition = Vector2.zero;

        // Imagen transparente: área de clic grande.
        var img = go.AddComponent<Image>();
        img.color = new Color(1f, 1f, 1f, 0.001f);

        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        var nav = btn.navigation;
        nav.mode = Navigation.Mode.None; // que el mando no se "pierda" en las flechas
        btn.navigation = nav;

        var textGO = new GameObject("Text", typeof(RectTransform));
        textGO.layer = go.layer;
        var textRect = textGO.GetComponent<RectTransform>();
        textRect.SetParent(go.transform, false);
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = textRect.offsetMax = Vector2.zero;

        var text = textGO.AddComponent<TextMeshProUGUI>();
        CopyTextStyle(style, text);
        text.alignment = TextAlignmentOptions.Center;
        text.text = symbol;
        text.raycastTarget = false;

        // La flecha se oscurece cuando está en el extremo (botón no interactuable).
        var colors = btn.colors;
        colors.disabledColor = new Color(1f, 1f, 1f, 0.3f);
        btn.colors = colors;
        btn.targetGraphic = text;

        return btn;
    }

    private static void CopyTextStyle(TextMeshProUGUI from, TextMeshProUGUI to)
    {
        if (from == null) { to.fontSize = 24; return; }
        to.font = from.font;
        to.fontSharedMaterial = from.fontSharedMaterial;
        to.fontSize = from.fontSize;
        to.enableAutoSizing = from.enableAutoSizing;
        to.fontSizeMin = from.fontSizeMin;
        to.fontSizeMax = from.fontSizeMax;
        to.color = from.color;
        to.fontStyle = from.fontStyle;
    }
}
#endif
